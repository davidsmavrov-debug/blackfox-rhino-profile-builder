// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Serialization;
using BlackFox.ProfileRhino;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.PlugIns;

[assembly: AssemblyTitle("BlackFox Profile Builder")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: System.Runtime.InteropServices.Guid("D8887BD8-0921-47DA-92B3-EB35BD9A1230")]

namespace BlackFox.ProfileBuilder
{
    public sealed class ProfilePlugin : PlugIn
    {
        public override PlugInLoadTime LoadTime { get { return PlugInLoadTime.AtStartup; } }
        protected override LoadReturnCode OnLoad(ref string errorMessage)
        {
            ToolbarPlacement.Schedule(this);
            return LoadReturnCode.Success;
        }
    }

    public sealed class ProfileCommand : Command
    {
        static Form window;
        public override string EnglishName { get { return "BlackFoxProfileBuilder"; } }
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if (window == null || window.IsDisposed)
            {
                window = new Form { Text="Profile Builder", Size=new Size(845,650),
                    MinimumSize=new Size(820,630), Icon=ProfileIcons.CreateIcon(), ShowInTaskbar=false };
                window.Controls.Add(new ProfilePanel { Dock=DockStyle.Fill });
                window.Activated += (sender,args) => window.Text="Profile Builder - model: "+ModelUnits.Description(RhinoDoc.ActiveDoc);
            }
            window.Text="Profile Builder - model: "+ModelUnits.Description(doc);
            if (!window.Visible) window.Show(RhinoApp.MainWindow());
            window.Activate();
            return Result.Success;
        }
    }

    public sealed class ProfileAction : Command
    {
        internal static Action<RhinoDoc> Pending;
        internal static Action Complete;
        public override string EnglishName { get { return "BlackFoxProfileApply"; } }
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            var action = Pending;
            Pending = null;
            if (action == null) return Result.Nothing;
            try { action(doc); return Result.Success; }
            catch (Exception e) { RhinoApp.WriteLine(e.Message); MessageBox.Show(e.Message, "Profile Builder"); return Result.Failure; }
            finally { doc.Views.Redraw(); var complete=Complete; Complete=null; if(complete!=null) complete(); }
        }
    }

    internal sealed class ProfilePanel : UserControl
    {
        sealed class LibraryItem
        {
            internal string Family, Display;
            public override string ToString() { return Display; }
        }
        sealed class LayerChoice
        {
            public Guid Id; public string Name;
            public override string ToString(){return Name;}
        }
        readonly ComboBox targetLayer = new ComboBox { Width=230, DropDownStyle=ComboBoxStyle.DropDownList };
        readonly ComboBox libraries = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill };
        readonly ListBox results = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
        readonly Label count = new Label { AutoSize = true };
        readonly Label title = new Label { AutoSize = true, Text = "Section", Font = new System.Drawing.Font(SystemFonts.MessageBoxFont.FontFamily, 15, FontStyle.Bold) };
        readonly Label info = new Label { AutoEllipsis = true, Dock = DockStyle.Fill, Height = 22 };
        readonly SplitContainer split = new SplitContainer { Dock = DockStyle.Fill };
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        string[] labels = new string[0];
        string selected;
        bool updating;
        Section displayed;
        readonly ComboBox anchor = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox sx = Box("1"), sy = Box("1"), angle = Box("0"), x = Box("0"), y = Box("0"), mark = Box(""), density = Box("7850"), rate = Box("0");
        readonly CheckBox mirror = Tick("Mirror", false);
        readonly TextBox spacing = Box("1000"), gap = Box("350"), height = Box("0"), rails = Box("1"), part = Box(""), start = Box("0"), end = Box("0"), side = Box("0"), up = Box("0"), rotation = Box("0");
        readonly CheckBox even = Tick("Even spacing", true), first = Tick("At start", true), last = Tick("At end", true), junctions = Tick("At corners", false), upright = Tick("Keep upright", true), flip = Tick("Mirror parts", false);
        readonly ListBox folders = new ListBox { Width = 460, Height = 145 };
        readonly TextBox report = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Width = 480, Height = 250 };
        readonly Panel preview = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        string csv = "";
        public ProfilePanel()
        {
            Font = SystemFonts.MessageBoxFont;
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 2 };
            shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var header=new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, WrapContents=false, Margin=new Padding(0,0,0,9) };
            header.Controls.Add(new Label { Text="Profile Builder",AutoSize=true,
                Font=new System.Drawing.Font(SystemFonts.MessageBoxFont.FontFamily,20,FontStyle.Bold),Margin=new Padding(0,0,15,0) });
            header.Controls.Add(new Label { Text="Build on layer",AutoSize=true,Margin=new Padding(0,8,3,0) });
            header.Controls.Add(targetLayer);
            targetLayer.Margin=new Padding(3,5,0,0);
            targetLayer.DropDown+=(sender,args)=>RefreshLayers();
            VisibleChanged+=(sender,args)=>{if(Visible) RefreshLayers();};
            shell.Controls.Add(header,0,0);
            shell.Controls.Add(split,0,1);
            Controls.Add(shell);
            var browser = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(0,0,5,0) };
            browser.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            browser.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            browser.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            browser.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            browser.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            libraries.AccessibleName = "Library";
            search.AccessibleName = "Search profiles";
            search.HandleCreated += (sender,args) => SendMessage(search.Handle, 0x1501, IntPtr.Zero, "Search by name, family or standard");
            results.AccessibleName = "Profiles";
            count.Margin = new Padding(3,5,3,5);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            actions.Controls.Add(Button("Add folder…", Register));
            actions.Controls.Add(Button("Manage libraries", () => tabs.SelectedTab = tabs.TabPages["Libraries"]));
            browser.Controls.Add(libraries,0,0);
            browser.Controls.Add(search,0,1);
            browser.Controls.Add(results,0,2);
            browser.Controls.Add(count,0,3);
            browser.Controls.Add(actions,0,4);
            var details = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(6,0,0,0) };
            details.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute,112));
            details.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            details.Controls.Add(title,0,0);
            details.Controls.Add(info,0,1);
            details.Controls.Add(preview,0,2);
            details.Controls.Add(tabs,0,3);
            split.Panel1.Controls.Add(browser);
            split.Panel2.Controls.Add(details);
            Resize += (sender,args) => Arrange();
            libraries.SelectedIndexChanged += (sender,args) => Filter();
            search.TextChanged += (sender,args) => Filter();
            results.SelectedIndexChanged += (sender,args) => Choose();
            preview.Paint += Preview;
            preview.Resize += (sender,args) => preview.Invalidate();
            anchor.Items.AddRange(new object[] { "Source origin", "Center", "Top left", "Top center", "Top right", "Middle left", "Middle right", "Bottom left", "Bottom center", "Bottom right" });
            anchor.SelectedIndex = 0;
            anchor.SelectedIndexChanged += (sender,args) => preview.Invalidate();
            mirror.CheckedChanged += (sender,args) => preview.Invalidate();
            foreach(var input in new[] { sx, sy, angle, x, y })
                input.TextChanged += (sender,args) => preview.Invalidate();
            var build = Page(tabs, "Build");
            Row(build, "Anchor", anchor, mirror);
            Row(build, "Width scale", sx, "Height scale", sy, "Rotation °", angle);
            Row(build, "Offset X (mm)", x, "Offset Y (mm)", y);
            Row(build, "Mark", mark, "Density kg/m³", density, "Rate per m", rate);
            Row(build, Button("Pick two points", d=>Build(d, Draw(false))), Button("Draw path", d=>Build(d, Draw(true))), Button("Use selected path", d=>Build(d, PickPath())));
            Row(build, Button("Stamp section", Stamp), Button("Revolve solid", Revolve));

            var edit = Page(tabs, "Members");
            Row(edit, "Use the section and placement settings from Build when replacing a profile.");
            Row(edit, Button("Replace profile", d=>Edit(d, "profile")), Button("Replace path", d=>Edit(d, "path")), Button("Match settings", Match));
            Row(edit, Button("Split at distance", d=>Edit(d, "split")), Button("Extend start", d=>Edit(d, "start")), Button("Extend end", d=>Edit(d, "end")));
            Row(edit, Button("Trim to plane", d=>Trim(d, false)), Button("Cut with solid", d=>Trim(d, true)));

            var assembly = Page(tabs, "Assemblies");
            Row(assembly, "Rail profile follows the active selection on Build.");
            Row(assembly, "Rails", rails, "Vertical gap (mm)", gap, "Elevation (mm)", height);
            part.Width = 350;
            Row(assembly, "Part 3DM", part, Button("Browse", ()=> { using(var f=new OpenFileDialog{Filter="Rhino model|*.3dm"}) if(f.ShowDialog(RhinoApp.MainWindow())==DialogResult.OK) part.Text=f.FileName; }));
            Row(assembly, "Spacing (mm)", spacing, "Start (mm)", start, "End (mm)", end);
            Row(assembly, "Side (mm)", side, "Up (mm)", up, "Rotation °", rotation);
            Row(assembly, even, first, last, junctions);
            Row(assembly, upright, flip);
            Row(assembly, Button("Build along path", Assemble), Button("Save recipe", ()=>Recipe(true)), Button("Load recipe", ()=>Recipe(false)));

            var quantities = Page(tabs, "Quantities");
            Row(quantities, Button("Measure solids", Measure), Button("Export CSV", Export));
            quantities.Controls.Add(report);
            var libraryPage = Page(tabs, "Libraries");
            Row(libraryPage, "Add a local folder once. Its name appears in the shared catalog.");
            libraryPage.Controls.Add(folders);
            Row(libraryPage, Button("Add library folder", Register), Button("Save profile as 3DM", SaveProfile));
            var help = Page(tabs, "Help");
            Row(help, TutorialLink("Watch the Rhino tutorial (YouTube)", TutorialLinks.OpenRhino));
            Row(help, TutorialLink("Watch the Grasshopper tutorial (YouTube)", TutorialLinks.OpenGrasshopper));
            help.Controls.Add(new TextBox { ReadOnly=true, WordWrap=true, Multiline=true, ScrollBars=ScrollBars.Vertical, Width=475, Height=405, Text=
                "BUILD\r\nChoose a catalog section, set its anchor, rotation, scale and offsets, then build from points or a Rhino curve. Press Enter to finish a drawn path. Stamp adds flat reference curves. Revolve uses a two-point axis in the XY plane.\r\n\r\n" +
                "MEMBERS\r\nReplace a generated member’s profile or path, copy placement settings, split by distance, extend either end, trim with a plane or subtract a solid cutter. Distances follow Rhino document units.\r\n\r\n" +
                "ASSEMBLIES\r\nChoose the rail section in Build. Set the number of rails and optional spacing for repeated parts. A repeating part file contains closed solids with its local X axis along the path and its insertion point at the origin. Save or load a recipe to reuse the settings.\r\n\r\n" +
                "QUANTITIES\r\nSelect solids for area and volume, with path length, mass and cost when member data is available. Export the results as CSV.\r\n\r\n" +
                "LIBRARIES\r\nRegister a folder of .3dm sections, or save selected closed planar curves into a registered folder. Include one outer outline and optional inner loops. The folder supplies the library name and the file supplies the profile name.\r\n\r\n" +
                "GRASSHOPPER\r\nFind catalog, section, sweep, revolve, assembly and quantity components on the BlackFox tab." });
            var about = Page(tabs, "About");
            Row(about, "BlackFox Profile Builder");
            Row(about, "Version 1.0.2  ·  Rhino 8 and Grasshopper  ·  GPL-3.0-only");
            Row(about, Button("Restore toolbar icon", () => { string message; ToolbarPlacement.TryPlace(out message); MessageBox.Show(this,message,"Profile Builder"); }));
            Row(about, "Free, open source. 10,531 sections in 83 documented libraries.");
            RefreshLayers();
            RefreshCatalog("IPE / IPE 200");
        }

        static TextBox Box(string text) { return new TextBox { Text=text, Width=58 }; }
        static CheckBox Tick(string text,bool check) { return new CheckBox { Text=text, Checked=check, AutoSize=true }; }
        static FlowLayoutPanel Page(TabControl tabs,string title)
        {
            var page=new TabPage(title) { Name=title }; tabs.TabPages.Add(page);
            var stack=new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.TopDown, WrapContents=false, AutoScroll=true, Padding=new Padding(10) };
            page.Controls.Add(stack); return stack;
        }
        static void Row(FlowLayoutPanel page, params object[] controls)
        {
            var row=new FlowLayoutPanel { AutoSize=true, WrapContents=false };
            foreach(var value in controls)
                row.Controls.Add(value as Control ?? new Label { Text=value.ToString(), AutoSize=true, Margin=new Padding(3,8,3,3) });
            page.Controls.Add(row);
        }
        LinkLabel TutorialLink(string text, Action open)
        {
            var link=new LinkLabel { Text=text, AutoSize=true, TabStop=true, AccessibleName=text };
            link.LinkClicked+=(sender,args)=> {
                try { open(); }
                catch(Exception error) { MessageBox.Show(this,error.Message,"Profile Builder"); }
            };
            return link;
        }
        Button Button(string text,Action action)
        {
            var button=new Button { Text=text, AutoSize=true };
            button.Click+=(s,e)=> { try { action(); } catch(Exception error) { MessageBox.Show(this,error.Message,"Profile Builder"); } };
            return button;
        }
        Button Button(string text,Action<RhinoDoc> action)
        {
            return Button(text,()=> {
                if (ProfileAction.Pending != null) return;
                var shell=FindForm();
                if(shell!=null) shell.Hide();
                ProfileAction.Pending=action;
                ProfileAction.Complete=()=> {
                    if(shell!=null && !shell.IsDisposed) { shell.Show(RhinoApp.MainWindow()); shell.Activate(); }
                };
                RhinoApp.SetFocusToMainWindow();
                try
                {
                    if(!RhinoApp.RunScript("_BlackFoxProfileApply",false))
                        throw new InvalidOperationException("Rhino could not start the profile command.");
                }
                catch
                {
                    ProfileAction.Pending=null;
                    var complete=ProfileAction.Complete; ProfileAction.Complete=null;
                    if(complete!=null) complete();
                    throw;
                }
            });
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr parameter,string text);

        void Arrange()
        {
            if (split.Width < 30 || split.Height < 30) return;
            var orientation = Width < 640 ? Orientation.Horizontal : Orientation.Vertical;
            if (split.Orientation != orientation) split.Orientation = orientation;
            var dimension = orientation == Orientation.Vertical ? split.Width : split.Height;
            var distance = orientation == Orientation.Vertical ? Math.Min(320, dimension / 3) : Math.Min(255, dimension * 2 / 5);
            if (distance >= split.Panel1MinSize && distance <= dimension - split.Panel2MinSize - split.SplitterWidth)
                split.SplitterDistance = distance;
        }

        void RefreshCatalog(string label)
        {
            updating=true;
            try
            {
                labels=Library.Labels().ToArray();
                var family=string.IsNullOrEmpty(label) ? (libraries.SelectedItem as LibraryItem ?? new LibraryItem()).Family : Library.LabelFamily(label);
                libraries.Items.Clear();
                libraries.Items.Add(new LibraryItem { Display="All libraries" });
                foreach(var name in Library.Names())
                    libraries.Items.Add(new LibraryItem { Family=name, Display=Library.DisplayFamily(name) });
                libraries.SelectedItem=libraries.Items.Cast<LibraryItem>().FirstOrDefault(item=>item.Family==family) ?? libraries.Items[0];
                folders.Items.Clear();
                folders.Items.AddRange(Library.Folders().Cast<object>().ToArray());
                selected=label;
                if(!string.IsNullOrEmpty(label)) search.Clear();
            }
            finally { updating=false; }
            Filter();
            Arrange();
        }

        void Filter()
        {
            if(updating) return;
            var family=(libraries.SelectedItem as LibraryItem ?? new LibraryItem()).Family;
            var terms=search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            var hits=labels.Where(label => (family==null || Library.LabelFamily(label).Equals(family,StringComparison.OrdinalIgnoreCase)) &&
                terms.All(term => (label+" "+Library.Standard(label)).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
            updating=true;
            results.BeginUpdate();
            try
            {
                results.Items.Clear();
                results.DisplayMember="Display";
                results.Items.AddRange(hits.Select(label=>new LibraryItem { Family=label,
                    Display=family==null ? Library.LabelName(label)+"   ·   "+Library.LabelFamily(label) : Library.LabelName(label) }).Cast<object>().ToArray());
                int index=Array.IndexOf(hits,selected);
                if(hits.Length>0) results.SelectedIndex=Math.Max(0,index);
            }
            finally { results.EndUpdate(); updating=false; }
            count.Text=hits.Length.ToString("N0")+" profiles";
            Choose();
        }

        void Choose()
        {
            if(updating) return;
            var item=results.SelectedItem as LibraryItem;
            selected=item==null?null:item.Family;
            title.Text=selected==null?"Section":Library.LabelName(selected);
            displayed=null;
            info.Text="";
            if(selected!=null)
            {
                try
                {
                    displayed=Library.Find(selected,.05);
                    var bounds=new BoundingBox(displayed.Rings.SelectMany(r=>r));
                    info.Text=string.Format("{0} × {1} mm{2}", (bounds.Max.X-bounds.Min.X).ToString("0.##"),
                        (bounds.Max.Y-bounds.Min.Y).ToString("0.##"),
                        string.IsNullOrEmpty(displayed.Standard) ? "" : "   ·   "+displayed.Standard);
                }
                catch(Exception error) { info.Text=error.Message; }
            }
            preview.Invalidate();
        }

        void Preview(object sender,PaintEventArgs e)
        {
            if(displayed==null || preview.Width<=24 || preview.Height<=24) return;
            List<List<Point3d>> rings;
            try { rings=Engine.TransformSection(displayed,Settings(),1); }
            catch(ArgumentException error)
            {
                TextRenderer.DrawText(e.Graphics,error.Message,Font,preview.ClientRectangle,Color.Firebrick,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            var pts=rings.SelectMany(r=>r).Concat(new[] { Point3d.Origin }).ToArray();
            double left=pts.Min(p=>p.X), right=pts.Max(p=>p.X), low=pts.Min(p=>p.Y), high=pts.Max(p=>p.Y);
            double scale=Math.Min((preview.Width-24)/Math.Max(.001,right-left),(preview.Height-24)/Math.Max(.001,high-low));
            Func<Point3d,PointF> map=p=>new PointF((float)(preview.Width/2.0+(p.X-(left+right)/2)*scale),
                (float)(preview.Height/2.0-(p.Y-(low+high)/2)*scale));
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=new GraphicsPath(FillMode.Alternate))
            using(var line=new Pen(Color.FromArgb(25,70,111),1.5f))
            using(var fill=new SolidBrush(Color.FromArgb(214,231,247)))
            {
                foreach(var ring in rings) shape.AddPolygon(ring.Select(map).ToArray());
                e.Graphics.FillPath(fill,shape);
                e.Graphics.DrawPath(line,shape);
            }
            var origin=map(Point3d.Origin);
            e.Graphics.DrawLine(Pens.DarkOrange,origin.X-4,origin.Y,origin.X+4,origin.Y);
            e.Graphics.DrawLine(Pens.DarkOrange,origin.X,origin.Y-4,origin.X,origin.Y+4);
        }
        void RefreshLayers()
        {
            var previous=targetLayer.SelectedItem as LayerChoice;
            Guid wanted=previous==null?Guid.Empty:previous.Id;
            targetLayer.BeginUpdate();
            try
            {
                targetLayer.Items.Clear();
                targetLayer.Items.Add(new LayerChoice { Id=Guid.Empty,Name="Current layer (automatic)" });
                var doc=RhinoDoc.ActiveDoc;
                if(doc!=null)
                    foreach(var layer in doc.Layers.Where(l=>!l.IsDeleted&&!l.IsReference&&!l.IsLocked).OrderBy(l=>l.FullPath,StringComparer.OrdinalIgnoreCase))
                        targetLayer.Items.Add(new LayerChoice { Id=layer.Id,Name=layer.FullPath });
                targetLayer.SelectedItem=targetLayer.Items.Cast<LayerChoice>().FirstOrDefault(l=>l.Id==wanted) ?? targetLayer.Items[0];
            }
            finally{targetLayer.EndUpdate();}
        }
        ObjectAttributes BuildAttributes(RhinoDoc doc,string name)
        {
            var choice=targetLayer.SelectedItem as LayerChoice;
            int index=doc.Layers.CurrentLayerIndex;
            if(choice!=null && choice.Id!=Guid.Empty)
            {
                var layer=doc.Layers.FindId(choice.Id);
                if(layer==null||layer.IsDeleted||layer.IsReference||layer.IsLocked)
                    throw new ArgumentException("The selected build layer is not available or is locked. Choose another layer.");
                index=layer.Index;
            }
            return new ObjectAttributes { Name=name,LayerIndex=index };
        }
        static double Num(TextBox box)
        {
            double value;
            if(!double.TryParse(box.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out value) || double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentException("Enter a finite number in each numeric field.");
            return value;
        }
        static double Units(RhinoDoc d) { return ModelUnits.ForDocument(d); }
        Section Active(RhinoDoc d) { return Library.Find(SelectedLabel(),d.ModelAbsoluteTolerance/Units(d)); }
        string SelectedLabel()
        {
            if(selected==null) throw new ArgumentException("Select a profile in the catalog.");
            return selected;
        }
        Options Settings() { return new Options { WidthScale=Num(sx),HeightScale=Num(sy),Angle=Num(angle),X=Num(x),Y=Num(y),Anchor=anchor.Text,Mirror=mirror.Checked }; }
        static Curve PickPath()
        {
            ObjRef obj;
            return RhinoGet.GetOneObject("Select a route curve",false,ObjectType.Curve,out obj)==Result.Success ? obj.Curve().DuplicateCurve() : null;
        }
        static Curve Draw(bool many)
        {
            var points=new List<Point3d>();
            do
            {
                using(var get=new GetPoint())
                {
                    get.SetCommandPrompt(points.Count==0?"Start point":points.Count>1?"Next point or Enter to finish":"Next point");
                    if(points.Count>0) get.DrawLineFromPoint(points.Last(),true);
                    get.AcceptNothing(many&&points.Count>1);
                    var answer=get.Get();
                    if(answer==GetResult.Nothing) break;
                    if(answer!=GetResult.Point) return null;
                    points.Add(get.Point());
                }
            } while(many||points.Count<2);
            return new PolylineCurve(points);
        }
        void Build(RhinoDoc d,Curve path)
        {
            if(path==null) return;
            var recipe=new MemberRecipe { Section=Active(d),Options=Settings(),Stations=Engine.Points(path,d.ModelAbsoluteTolerance),Closed=path.IsClosed,Density=Num(density),Rate=Num(rate) };
            Add(d,recipe,BuildAttributes(d,mark.Text));
        }
        static Brep GeometryFor(RhinoDoc d,MemberRecipe m) { return Engine.Sweep(m.Section,m.Stations,m.Closed,m.Options,Units(d),d.ModelAbsoluteTolerance); }
        static Guid Add(RhinoDoc d,MemberRecipe m,ObjectAttributes attrs)
        {
            attrs.SetUserString(MemberRecipe.Key,m.Encode());
            var id=d.Objects.AddBrep(GeometryFor(d,m),attrs);
            if(id==Guid.Empty) throw new InvalidOperationException("The solid could not be added.");
            return id;
        }
        void Stamp(RhinoDoc d)
        {
            Point3d point;
            if(RhinoGet.GetPoint("Section insertion point",false,out point)!=Result.Success) return;
            foreach(var ring in Engine.ProfileCurves(Active(d),Settings(),Units(d))) { ring.Translate(point-Point3d.Origin); d.Objects.AddCurve(ring,BuildAttributes(d,mark.Text)); }
        }
        void Revolve(RhinoDoc d)
        {
            var axis=Draw(false); if(axis==null) return;
            double turn=360;
            if(RhinoGet.GetNumber("Angle in degrees (-360 to 360, nonzero)",false,ref turn)!=Result.Success) return;
            double clearance=0;
            if(RhinoGet.GetNumber("Axis clearance (model units; 0 = original placement)",false,ref clearance)!=Result.Success) return;
            var section=Active(d);
            var transformed=new Section { Family=section.Family,Name=section.Name,Rings=Engine.TransformSection(section,Settings(),1), NativeLoops=Engine.ProfileCurves(section,Settings(),1) };
            d.Objects.AddBrep(Engine.Revolve(transformed,new Line(axis.PointAtStart,axis.PointAtEnd),turn,Math.Max(12,(int)Math.Ceiling(Math.Abs(turn)/5)),Units(d),d.ModelAbsoluteTolerance,clearance),BuildAttributes(d,mark.Text));
        }
        static ObjRef PickSolid(string prompt)
        {
            ObjRef obj;
            return RhinoGet.GetOneObject(prompt,false,ObjectType.Brep|ObjectType.Extrusion,out obj)==Result.Success ? obj:null;
        }
        static MemberRecipe Read(ObjRef obj)
        {
            var value=obj.Object().Attributes.GetUserString(MemberRecipe.Key);
            if(string.IsNullOrEmpty(value)) throw new ArgumentException("Select a solid created by Profile Builder.");
            return MemberRecipe.Decode(value);
        }
        static ObjRef PickDistinctSolid(RhinoDoc d,string prompt,Guid exclude)
        {
            d.Objects.UnselectAll();
            using(var get=new GetObject())
            {
                get.SetCommandPrompt(prompt);
                get.GeometryFilter=ObjectType.Brep|ObjectType.Extrusion;
                get.SubObjectSelect=false;
                get.GroupSelect=false;
                get.EnablePreSelect(false,true);
                get.SetCustomGeometryFilter((rhObj,geometry,componentIndex)=>rhObj!=null && rhObj.Id!=exclude);
                return get.Get()==GetResult.Object ? get.Object(0):null;
            }
        }
        static string StoredRecipe(RhinoDoc d,Guid id)
        {
            var current=d.Objects.FindId(id);
            return current==null ? null:current.Attributes.GetUserString(MemberRecipe.Key);
        }
        static bool ApplyRecipeAttributes(RhinoDoc d,Guid id,ObjectAttributes attributes,string expected)
        {
            var current=d.Objects.FindId(id);
            if(current==null) return false;
            // Rhino does not always detect user-data-only attribute changes.
            // Touch a native attribute on the independent copy before committing.
            attributes.LayerIndex=attributes.LayerIndex;
            d.Objects.ModifyAttributes(current,attributes,true);
            return StoredRecipe(d,id)==expected;
        }
        static void Replace(RhinoDoc d,ObjRef obj,MemberRecipe recipe)
        {
            var id=obj.ObjectId;
            var current=d.Objects.FindId(id);
            if(current==null) throw new InvalidOperationException("The member no longer exists.");
            var original=current.Attributes.Duplicate();
            var before=original.GetUserString(MemberRecipe.Key);
            var encoded=recipe.Encode();
            var attributes=original.Duplicate();
            if(!attributes.SetUserString(MemberRecipe.Key,encoded) && attributes.GetUserString(MemberRecipe.Key)!=encoded)
                throw new InvalidOperationException("Could not prepare member metadata.");
            using(var geometry=GeometryFor(d,recipe))
            using(var oldGeometry=obj.Brep().DuplicateBrep())
            {
                if(!d.Objects.Replace(id,geometry)) throw new InvalidOperationException("Could not replace the member.");
                try
                {
                    if(!ApplyRecipeAttributes(d,id,attributes,encoded))
                        throw new InvalidOperationException("Could not persist updated member metadata.");
                }
                catch(Exception error)
                {
                    bool restoredGeometry=d.Objects.Replace(id,oldGeometry);
                    bool restoredAttributes=ApplyRecipeAttributes(d,id,original,before);
                    if(!restoredGeometry || !restoredAttributes)
                        throw new InvalidOperationException("Could not restore the original member after a metadata update failed; use Undo.",error);
                    throw;
                }
            }
        }
        static void MatchMembers(RhinoDoc d,Guid sourceId,MemberRecipe recipe,ObjRef target)
        {
            if(target.ObjectId==sourceId) throw new ArgumentException("Select a different target member.");
            var changed=Read(target);
            changed.Section=recipe.Section; changed.Options=recipe.Options; changed.Density=recipe.Density; changed.Rate=recipe.Rate;
            Replace(d,target,changed);
        }
        void Match(RhinoDoc d)
        {
            var source=PickSolid("Source member"); if(source==null) return;
            var sourceId=source.ObjectId;
            var recipe=Read(source);
            var target=PickDistinctSolid(d,"Target member",sourceId); if(target==null) return;
            MatchMembers(d,sourceId,recipe,target);
        }
        void Edit(RhinoDoc d,string action)
        {
            var obj=PickSolid("Select a profile member"); if(obj==null) return;
            var recipe=Read(obj);
            if(action=="profile") { recipe.Section=Active(d); recipe.Options=Settings(); recipe.Density=Num(density); recipe.Rate=Num(rate); }
            else if(action=="path")
            {
                var path=PickPath(); if(path==null) return;
                recipe.Stations=Engine.Points(path,d.ModelAbsoluteTolerance); recipe.Closed=path.IsClosed;
            }
            else
            {
                if(recipe.Closed) throw new ArgumentException("Select a member with an open route.");
                double distance=0;
                if(RhinoGet.GetNumber("Distance in document units",false,ref distance)!=Result.Success) return;
                EditDistance(d,obj,recipe,action,distance);
                return;
            }
            Replace(d,obj,recipe);
        }
        static void EditDistance(RhinoDoc d,ObjRef obj,MemberRecipe recipe,string action,double distance)
        {
            if(recipe.Closed) throw new ArgumentException("Select a member with an open route.");
            if(distance<=0) throw new ArgumentException("Enter a positive distance.");
            var total=Routes.Stations(recipe.Stations).Last();
            var tol=d.ModelAbsoluteTolerance;
            if(action=="split")
            {
                var second=MemberRecipe.Decode(recipe.Encode());
                second.Stations=Routes.Slice(recipe.Stations,distance,total,tol);
                recipe.Stations=Routes.Slice(recipe.Stations,0,distance,tol);
                using(GeometryFor(d,recipe)) { }
                var id=Add(d,second,obj.Object().Attributes.Duplicate());
                try { Replace(d,obj,recipe); } catch { d.Objects.Delete(id,true); throw; }
                return;
            }
            recipe.Stations=Routes.Slice(recipe.Stations,action=="start"?-distance:0,action=="end"?total+distance:total,tol);
            Replace(d,obj,recipe);
        }
        static void Trim(RhinoDoc d,bool solid)
        {
            var target=PickSolid("Select solid to trim"); if(target==null) return;
            Brep[] result;
            if(solid)
            {
                var cutter=PickDistinctSolid(d,"Select cutter solid",target.ObjectId); if(cutter==null) return;
                CutWithSolid(d,target,cutter);
                return;
            }
            else
            {
                Point3d a,c,n;
                if(RhinoGet.GetPoint("Point on trim plane",false,out a)!=Result.Success || RhinoGet.GetPoint("Point in the plane normal direction",false,out n)!=Result.Success ||
                   RhinoGet.GetPoint("Point on side to keep",false,out c)!=Result.Success) return;
                var normal=Engine.Direction(a,n,d.ModelAbsoluteTolerance);
                if((c-a)*normal>0) normal=-normal;
                using(var b=Engine.Solid(target.Brep().DuplicateBrep()))
                    result=b.Trim(new Plane(a,normal),d.ModelAbsoluteTolerance);
                if(result!=null) result=result.Select(piece=>piece.IsSolid?piece:piece.CapPlanarHoles(d.ModelAbsoluteTolerance)).ToArray();
            }
            CommitCut(d,target,result);
        }
        static void CutWithSolid(RhinoDoc d,ObjRef target,ObjRef cutter)
        {
            if(cutter.ObjectId==target.ObjectId) throw new ArgumentException("Select a different cutter.");
            using(var b=Engine.Solid(target.Brep().DuplicateBrep()))
            using(var c=Engine.Solid(cutter.Brep().DuplicateBrep()))
                CommitCut(d,target,Brep.CreateBooleanDifference(b,c,d.ModelAbsoluteTolerance));
        }
        static void CommitCut(RhinoDoc d,ObjRef target,Brep[] result)
        {
            if(result==null || result.Length==0) throw new ArgumentException("The cut did not leave a usable solid.");
            var pieces=result.Select(Engine.Solid).ToList();
            var attributes=target.Object().Attributes.Duplicate();
            attributes.DeleteUserString(MemberRecipe.Key);
            var ids=new List<Guid>();
            try
            {
                foreach(var piece in pieces)
                {
                    var id=d.Objects.AddBrep(piece,attributes);
                    if(id==Guid.Empty) throw new InvalidOperationException("The cut solid could not be added.");
                    ids.Add(id);
                }
                if(!d.Objects.Delete(target.ObjectId,true)) throw new InvalidOperationException("The original solid could not be replaced.");
            }
            catch { foreach(var id in ids) d.Objects.Delete(id,true); throw; }
        }
        AssemblySpec Spec()
        {
            return new AssemblySpec { Rail=SelectedLabel(),Component=part.Text,Spacing=Num(spacing),RailCount=(int)Num(rails),RailGap=Num(gap),Elevation=Num(height),Start=Num(start),End=Num(end),Side=Num(side),Up=Num(up),Rotation=Num(rotation),Even=even.Checked,PlaceStart=first.Checked,PlaceEnd=last.Checked,Junctions=junctions.Checked,Upright=upright.Checked,Mirror=flip.Checked };
        }
        static void Put(TextBox box,double value) { box.Text=value.ToString(CultureInfo.CurrentCulture); }
        void Recipe(bool save)
        {
            using(FileDialog f=save?(FileDialog)new SaveFileDialog():new OpenFileDialog())
            {
                f.Filter="BlackFox assembly recipe|*.xml";
                if(f.ShowDialog(RhinoApp.MainWindow())!=DialogResult.OK) return;
                var codec=new XmlSerializer(typeof(AssemblySpec));
                if(save) { using(var stream=File.Create(f.FileName)) codec.Serialize(stream,Spec()); return; }
                AssemblySpec s;
                using(var stream=File.OpenRead(f.FileName))
                using(var reader=System.Xml.XmlReader.Create(stream,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=65536}))
                    s=(AssemblySpec)codec.Deserialize(reader);
                RefreshCatalog(s.Rail); part.Text=s.Component;
                Put(spacing,s.Spacing); Put(rails,s.RailCount); Put(gap,s.RailGap); Put(height,s.Elevation); Put(start,s.Start); Put(end,s.End); Put(side,s.Side); Put(up,s.Up); Put(rotation,s.Rotation);
                even.Checked=s.Even; first.Checked=s.PlaceStart; last.Checked=s.PlaceEnd; junctions.Checked=s.Junctions; upright.Checked=s.Upright; flip.Checked=s.Mirror;
            }
        }
        void Assemble(RhinoDoc d)
        {
            var path=PickPath(); if(path==null) return;
            var spec=Spec();
            var solids=Routes.Assembly(spec,path,Units(d),d.ModelAbsoluteTolerance);
            var ids=new List<Guid>();
            try
            {
                foreach(var solid in solids)
                {
                    var id=d.Objects.AddBrep(solid,BuildAttributes(d,spec.Name));
                    if(id==Guid.Empty) throw new InvalidOperationException("The assembly solid could not be added.");
                    ids.Add(id);
                }
                if(d.Groups.Add(ids)<0) throw new InvalidOperationException("Could not group the assembly.");
            }
            catch { foreach(var id in ids) d.Objects.Delete(id,true); throw; }
        }
        void Measure(RhinoDoc d)
        {
            ObjRef[] objects;
            if(RhinoGet.GetMultipleObjects("Select solids to measure",false,ObjectType.Brep|ObjectType.Extrusion,out objects)!=Result.Success) return;
            var rows=new List<string>{"Mark,Length (m),Area (m2),Volume (m3),Mass (kg),Cost"};
            var scale=.001/Units(d);
            foreach(var obj in objects)
            {
                var b=obj.Brep(); if(b==null || !b.IsSolid) continue;
                var attrs=obj.Object().Attributes;
                var value=attrs.GetUserString(MemberRecipe.Key);
                var m=string.IsNullOrEmpty(value)?null:MemberRecipe.Decode(value);
                var volume=Quantities.Volume(b)*Math.Pow(scale,3);
                var length=m==null?0:Routes.Stations(m.Stations).Last()*scale;
                if(m!=null&&m.Closed) length+=m.Stations.First().DistanceTo(m.Stations.Last())*scale;
                rows.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5}",Quantities.Csv(attrs.Name),m==null?"":length.ToString("G10",CultureInfo.InvariantCulture),
                    Quantities.Area(b)*scale*scale,volume,m==null?"":(volume*m.Density).ToString("G10",CultureInfo.InvariantCulture),m==null?"":(length*m.Rate).ToString("G10",CultureInfo.InvariantCulture)));
            }
            csv=string.Join(System.Environment.NewLine,rows); report.Text=csv;
        }
        void Export()
        {
            if(string.IsNullOrEmpty(csv)) throw new InvalidOperationException("Measure solids before exporting.");
            using(var f=new SaveFileDialog{Filter="CSV report|*.csv"}) if(f.ShowDialog(RhinoApp.MainWindow())==DialogResult.OK) File.WriteAllText(f.FileName,csv);
        }
        void Register()
        {
            using(var f=new FolderBrowserDialog{Description="Choose a local folder containing profile .3dm files"})
                if(f.ShowDialog(RhinoApp.MainWindow())==DialogResult.OK) { Library.Register(f.SelectedPath); RefreshCatalog(selected); }
        }
        void SaveProfile(RhinoDoc d)
        {
            var folder=folders.SelectedItem as string;
            if(folder==null) throw new ArgumentException("Select a registered library folder.");
            ObjRef[] curves;
            if(RhinoGet.GetMultipleObjects("Select closed planar profile loops",false,ObjectType.Curve,out curves)!=Result.Success) return;
            using(var f=new SaveFileDialog { Filter="Rhino profile|*.3dm", InitialDirectory=folder })
            {
                if(f.ShowDialog()!=DialogResult.OK) return;
                if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(f.FileName)),Path.GetFullPath(folder),StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Save the profile directly in the registered folder.");
                var name=Path.GetFileNameWithoutExtension(f.FileName);
                var section=Library.FromCurves(curves.Select(c=>c.Curve()),name,1/Units(d),d.ModelAbsoluteTolerance);
                Library.Write(section,f.FileName);
                RefreshCatalog(Library.LabelForFile(f.FileName));
            }
        }
    }
}
