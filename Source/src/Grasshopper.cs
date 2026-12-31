/* SPDX-License-Identifier: GPL-3.0-only */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Rhino;
using Rhino.Geometry;
using BlackFox.ProfileRhino;

[assembly: AssemblyVersion("1.0.2.0")]
[assembly: Guid("b50ad410-cd3e-4dcf-aa72-fbe57ec1d469")]

namespace BlackFox.ProfileGrasshopper
{
    public sealed class ProfileInfo : GH_AssemblyInfo
    {
        public override string Name { get { return "BlackFox Profile Builder"; } }
        public override Guid Id { get { return new Guid("b50ad410-cd3e-4dcf-aa72-fbe57ec1d469"); } }
        public override string AuthorName { get { return "David Mavrov"; } }
        public override string Description { get { return "Native solid profile members and assemblies."; } }
        public override string AuthorContact { get { return "https://github.com/davidsmavrov-debug/blackfox-rhino-profile-builder"; } }
        public override Bitmap Icon { get { return ProfileIcons.Draw(24,""); } }
    }
    public sealed class ProfileCategory : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            global::Grasshopper.Instances.ComponentServer.AddCategoryIcon("BlackFox",ProfileIcons.Draw(16,""));
            global::Grasshopper.Instances.ComponentServer.AddCategoryShortName("BlackFox","BFX");
            Application.Idle += AddLauncher;
            return GH_LoadingInstruction.Proceed;
        }
        static void AddLauncher(object sender,EventArgs args)
        {
            if(!global::Grasshopper.Instances.IsDocumentEditor) return;
            var editor=global::Grasshopper.Instances.DocumentEditor;
            var menu=editor.MainMenuStrip ?? editor.Controls.OfType<MenuStrip>().FirstOrDefault();
            if(menu==null) return;
            Application.Idle -= AddLauncher;
            var launch=new ToolStripMenuItem("Profile Builder",ProfileIcons.Draw(16,""));
            launch.ToolTipText="Open BlackFox Profile Builder";
            launch.Click += (source,eventArgs)=>OpenBuilder();
            menu.Items.Add(launch);
            var tutorials=new ToolStripMenuItem("Profile Builder Tutorials");
            tutorials.ToolTipText="Open the BlackFox video tutorials in your browser";
            tutorials.DropDownItems.Add("Rhino tutorial (YouTube)", null,
                (source,eventArgs)=>OpenTutorial(TutorialLinks.OpenRhino));
            tutorials.DropDownItems.Add("Grasshopper tutorial (YouTube)", null,
                (source,eventArgs)=>OpenTutorial(TutorialLinks.OpenGrasshopper));
            menu.Items.Add(tutorials);
        }
        internal static void OpenTutorial(Action open)
        {
            try { open(); }
            catch(Exception error) { MessageBox.Show(error.Message,"Profile Builder"); }
        }
        internal static void OpenBuilder()
        {
            var editor=global::Grasshopper.Instances.IsDocumentEditor ? global::Grasshopper.Instances.DocumentEditor : null;
            if(editor!=null && editor.Visible) editor.Hide();
            RhinoApp.RunScript("_BlackFoxProfileBuilder",false);
        }
    }

    public abstract class ProfileComponent : GH_Component
    {
        protected ProfileComponent(string name,string nick,string description,string section) :
            base(name,nick,description,"BlackFox",section) {}
        protected override Bitmap Icon { get { return ProfileIcons.Draw(24,NickName); } }
        protected double Tolerance { get { return RhinoDoc.ActiveDoc==null ? .001 : RhinoDoc.ActiveDoc.ModelAbsoluteTolerance; } }
        protected double Units { get { return ModelUnits.ForDocument(RhinoDoc.ActiveDoc); } }
        double lastScale=double.NaN;
        public override void AddedToDocument(GH_Document document)
        {
            base.AddedToDocument(document);
            try { lastScale=Units; } catch(ArgumentException) { lastScale=double.NaN; }
            RhinoDoc.DocumentPropertiesChanged += ModelChanged;
            RhinoDoc.ActiveDocumentChanged += ModelChanged;
        }
        public override void RemovedFromDocument(GH_Document document)
        {
            RhinoDoc.DocumentPropertiesChanged -= ModelChanged;
            RhinoDoc.ActiveDocumentChanged -= ModelChanged;
            base.RemovedFromDocument(document);
        }
        void ModelChanged(object sender,DocumentEventArgs args)
        {
            double scale;
            try { scale=Units; } catch(ArgumentException) { scale=double.NaN; }
            if(scale.Equals(lastScale)) return;
            lastScale=scale;
            var document=OnPingDocument();
            if(document!=null) document.ScheduleSolution(5,d=>ExpireSolution(false));
        }
        protected void Error(Exception e) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message); }
    }

    public sealed class CatalogComponent : ProfileComponent
    {
        public CatalogComponent():base("Profile Catalog","Catalog","Filter and list section names, including registered 3DM libraries.","Profiles"){}
        public override Guid ComponentGuid { get { return new Guid("ca1f6061-c4a0-4b2b-879f-098ece58482c"); } }
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddTextParameter("Filter","F","Search by name, family or standard",GH_ParamAccess.item,"");
            p.AddTextParameter("Library","L","Select a family or registered local library by name",GH_ParamAccess.item,"");
            p[1].Optional=true;
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p)
        {
            p.AddTextParameter("Sections","S","Matching sections accepted by the BlackFox components",GH_ParamAccess.list);
            p.AddTextParameter("Libraries","L","European families and registered local library names",GH_ParamAccess.list);
        }
        protected override void SolveInstance(IGH_DataAccess da)
        {
            string filter="",family="";
            da.GetData(0,ref filter);
            da.GetData(1,ref family);
            var terms=filter.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            try
            {
                da.SetDataList(1,Library.Names());
                da.SetDataList(0,Library.Labels().Where(label=>
                    (family.Length==0 || family.Equals(Library.LabelFamily(label),StringComparison.OrdinalIgnoreCase)) &&
                    terms.All(term=>(label+" "+Library.Standard(label)).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)));
            }
            catch(Exception e) { Error(e); }
        }
        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            base.AppendAdditionalComponentMenuItems(menu);
            var item=Menu_AppendItem(menu,"Open Profile Builder panel",
                (sender,args)=>ProfileCategory.OpenBuilder());
            item.Image=ProfileIcons.Draw(16,"Catalog");
            Menu_AppendItem(menu,"Rhino tutorial (YouTube)",
                (sender,args)=>ProfileCategory.OpenTutorial(TutorialLinks.OpenRhino));
            Menu_AppendItem(menu,"Grasshopper tutorial (YouTube)",
                (sender,args)=>ProfileCategory.OpenTutorial(TutorialLinks.OpenGrasshopper));
        }
    }

    public sealed class SectionComponent : ProfileComponent
    {
        public SectionComponent():base("Profile Section","Section","Read a section from the shared catalog or a native profile 3DM.","Profiles"){}
        public override Guid ComponentGuid { get { return new Guid("1b0b3854-b422-49b0-92be-3102b4a1ba02"); } }
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddTextParameter("Section","S","Catalog name or full path to a profile 3DM",GH_ParamAccess.item,"IPE / IPE 200");
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p)
        {
            p.AddCurveParameter("Outlines","O","Closed outer and inner outlines",GH_ParamAccess.list);
            p.AddTextParameter("Standard","EN","Catalog standard",GH_ParamAccess.item);
        }
        protected override void SolveInstance(IGH_DataAccess da)
        {
            string text=""; if(!da.GetData(0,ref text)) return;
            try
            {
                var section=text.EndsWith(".3dm",StringComparison.OrdinalIgnoreCase)?Library.Read(text,Tolerance/Units):Library.Find(text,Tolerance/Units);
                da.SetDataList(0,Engine.ProfileCurves(section,new Options(),Units));
                da.SetData(1,section.Standard??"");
            }
            catch(Exception e){Error(e);}
        }
    }

    public sealed class SweepComponent : ProfileComponent
    {
        public SweepComponent():base("Solid Profile Member","Member","Sweep one catalog or custom section along a curve as a closed solid.","Profiles"){}
        public override Guid ComponentGuid { get { return new Guid("84919e39-1903-4555-913d-fef2d4d65701"); } }
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddTextParameter("Section","S","Catalog name or full path to a profile 3DM",GH_ParamAccess.item,"IPE / IPE 200");
            p.AddCurveParameter("Path","P","Curve or polyline route",GH_ParamAccess.item);
            p.AddNumberParameter("Width Scale","X","Width multiplier",GH_ParamAccess.item,1);
            p.AddNumberParameter("Height Scale","Y","Height multiplier",GH_ParamAccess.item,1);
            p.AddNumberParameter("Rotation","A","Degrees",GH_ParamAccess.item,0);
            p.AddNumberParameter("X Offset","OX","Millimetres",GH_ParamAccess.item,0);
            p.AddNumberParameter("Y Offset","OY","Millimetres",GH_ParamAccess.item,0);
            p.AddBooleanParameter("Mirror","M","Mirror horizontally",GH_ParamAccess.item,false);
            p.AddTextParameter("Anchor","Anchor","Source origin, Center, Bottom left, Top center, etc.",GH_ParamAccess.item,"Source origin");
            p.AddCurveParameter("Custom Outlines","O","Optional closed coplanar loops overriding the catalog section",GH_ParamAccess.list);
            p[9].Optional=true;
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p) {p.AddBrepParameter("Solid","B","Closed Rhino Brep",GH_ParamAccess.item);}
        protected override void SolveInstance(IGH_DataAccess da)
        {
            string text=""; Curve path=null; var o=new Options(); var outlines=new List<Curve>();
            if(!da.GetData(0,ref text)||!da.GetData(1,ref path)||!da.GetData(2,ref o.WidthScale)
                ||!da.GetData(3,ref o.HeightScale)||!da.GetData(4,ref o.Angle)||!da.GetData(5,ref o.X)
                ||!da.GetData(6,ref o.Y)||!da.GetData(7,ref o.Mirror)||!da.GetData(8,ref o.Anchor)) return;
            da.GetDataList(9,outlines);
            try
            {
                var section=outlines.Count>0 ? Library.FromCurves(outlines,"Custom",1/Units,Tolerance)
                    : text.EndsWith(".3dm",StringComparison.OrdinalIgnoreCase)?Library.Read(text,Tolerance/Units):Library.Find(text,Tolerance/Units);
                da.SetData(0,Engine.Sweep(section,path,o,Units,Tolerance));
            }
            catch(Exception e){Error(e);}
        }
    }

    public sealed class RevolveComponent : ProfileComponent
    {
        public RevolveComponent():base("Revolve Solid Profile","Revolve","Revolve a section around an axis to produce a solid.","Profiles"){}
        public override Guid ComponentGuid { get { return new Guid("c3e9336e-d1cc-4442-88ce-f90dc3217802"); } }
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddTextParameter("Section","S","Catalog name",GH_ParamAccess.item,"IPE / IPE 200");
            p.AddLineParameter("Axis","L","Revolve axis",GH_ParamAccess.item);
            p.AddNumberParameter("Sweep","A","Degrees",GH_ParamAccess.item,360);
            p.AddIntegerParameter("Segments","N","Legacy segment count (native revolutions are smooth)",GH_ParamAccess.item,48);
            p.AddNumberParameter("Axis clearance","C","Nonnegative gap from the nearest section boundary to the axis, in model units. Zero retains original placement.",GH_ParamAccess.item,0);
            p[4].Optional=true;
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p) {p.AddBrepParameter("Solid","B","Closed Rhino Brep",GH_ParamAccess.item);}
        protected override void SolveInstance(IGH_DataAccess da)
        {
            string s=""; Line axis=Line.Unset; double a=360; int n=48; double clearance=0;
            if(!da.GetData(0,ref s)||!da.GetData(1,ref axis)||!da.GetData(2,ref a)||!da.GetData(3,ref n)) return;
            if(Params.Input.Count>4) da.GetData(4,ref clearance);
            try {da.SetData(0,Engine.Revolve(Library.Find(s,Tolerance/Units),axis,a,n,Units,Tolerance,clearance));}
            catch(Exception e){Error(e);}
        }
    }

    public sealed class AssemblyComponent : ProfileComponent
    {
        const string DefaultRail = "RHS-CF / RHS 100x50x4";
        public AssemblyComponent():base("Solid Profile Assembly","Assembly","Generate swept rails and repeating native 3DM parts along one path. Connect standard Value Lists to Library and Rail Profile for dependent catalog choices.","Assemblies"){}
        public override Guid ComponentGuid {get{return new Guid("c1c81cab-cbb1-49f6-b832-3c3b0fa64ca3");}}
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddCurveParameter("Path","P","Assembly path",GH_ParamAccess.item);
            p.AddTextParameter("Library","L","Connect a Grasshopper Value List to populate available libraries. Optional for existing full section designations.",GH_ParamAccess.item,"");
            p[1].Optional=true;
            p.AddTextParameter("Rail Profile","R","Connect a second Value List; it will show the profiles in the selected library, smallest to largest. Full catalog names are also accepted.",GH_ParamAccess.item,DefaultRail);
            p.AddIntegerParameter("Rail Count","N","Number of rails",GH_ParamAccess.item,2);
            p.AddNumberParameter("Elevation","Z","First rail elevation in mm",GH_ParamAccess.item,450);
            p.AddNumberParameter("Rail Gap","G","Vertical separation in mm",GH_ParamAccess.item,400);
            p.AddTextParameter("Component 3DM","C","Optional file containing native solids oriented along positive X",GH_ParamAccess.item);
            p[6].Optional=true;
            p.AddNumberParameter("Spacing","S","Maximum spacing in mm",GH_ParamAccess.item,1000);
            p.AddNumberParameter("Start Setback","SS","Millimetres",GH_ParamAccess.item,0);
            p.AddNumberParameter("End Setback","ES","Millimetres",GH_ParamAccess.item,0);
            p.AddNumberParameter("Rotation","RZ","Component rotation in degrees",GH_ParamAccess.item,0);
            p.AddBooleanParameter("Even Spacing","E","Distribute parts between endpoints",GH_ParamAccess.item,true);
            p.AddBooleanParameter("Junctions","J","Place components at junctions",GH_ParamAccess.item,false);
        }

        // Old .gh definitions contain 12 inputs. Read them against the original
        // ordering, then insert the new optional Library before Rail.
        public override bool Write(GH_IO.Serialization.GH_IWriter writer)
        {
            writer.SetBoolean("BlackFoxLibraryInput",true);
            return base.Write(writer);
        }
        public override bool Read(GH_IO.Serialization.GH_IReader reader)
        {
            if(reader.ItemExists("BlackFoxLibraryInput")) return base.Read(reader);
            var library = Params.Input[1];
            Params.UnregisterInputParameter(library,false);
            try { return base.Read(reader); }
            finally
            {
                Params.RegisterInputParam(library,1);
                Params.OnParametersChanged();
            }
        }

        public override void AddedToDocument(GH_Document document)
        {
            base.AddedToDocument(document);
            document.SolutionStart += OnSolutionStart;
        }
        public override void RemovedFromDocument(GH_Document document)
        {
            document.SolutionStart -= OnSolutionStart;
            base.RemovedFromDocument(document);
        }
        void OnSolutionStart(object sender, GH_SolutionEventArgs args)
        {
            try { SynchronizeValueLists(); }
            catch(Exception e) { AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Catalog choices: "+e.Message); }
        }
        GH_ValueList ConnectedList(int index)
        {
            var parameter=Params.Input[index];
            if(parameter.SourceCount!=1) return null;
            var list=parameter.Sources[0] as GH_ValueList;
            // Do not repurpose Value Lists shared with unrelated components.
            if(list==null || list.Recipients.Count!=1 || list.Recipients[0]!=parameter) return null;
            return list;
        }
        static string Quoted(string text) { return "\""+text.Replace("\"","\\\"")+"\""; }
        static string SelectedExpression(GH_ValueList list)
        {
            var item=list==null ? null : list.FirstSelectedItem;
            return item==null ? null : item.Expression;
        }
        static bool Populate(GH_ValueList list, IList<KeyValuePair<string,string>> choices, string defaultExpression, string title)
        {
            if(list==null) return false;
            string selected=SelectedExpression(list);
            bool same=list.ListMode==GH_ValueListMode.DropDown && list.ListItems.Count==choices.Count;
            if(same)
                for(int i=0;i<choices.Count;i++)
                    if(list.ListItems[i].Name!=choices[i].Key || list.ListItems[i].Expression!=choices[i].Value) { same=false;break; }
            if(same) return false;
            int index=-1;
            for(int i=0;i<choices.Count;i++)
                if(choices[i].Value==selected) { index=i;break; }
            if(index<0)
                for(int i=0;i<choices.Count;i++)
                    if(choices[i].Value==defaultExpression) { index=i;break; }
            if(index<0 && choices.Count>0) index=0;
            list.ListMode=GH_ValueListMode.DropDown;
            list.NickName=title;
            list.ListItems.Clear();
            for(int i=0;i<choices.Count;i++)
                list.ListItems.Add(new GH_ValueListItem(choices[i].Key,choices[i].Value) { Selected=i==index });
            list.Attributes.ExpireLayout();
            // The document is about to solve, so invalidate the upstream data
            // without nesting a second solution.
            list.ExpireSolution(false);
            return true;
        }
        internal void SynchronizeValueLists()
        {
            var libraryList=ConnectedList(1);
            var railList=ConnectedList(2);
            if(libraryList==null && railList==null) return;
            var names=Library.Names().ToList();
            if(libraryList!=null)
                Populate(libraryList,names.Select(name=>new KeyValuePair<string,string>(Library.DisplayFamily(name),Quoted(name))).ToList(),
                    Quoted(Library.LabelFamily(DefaultRail)),"Library");
            string family=names.FirstOrDefault(name=>Quoted(name)==SelectedExpression(libraryList));
            if(family==null)
            {
                // A disconnected Library input still permits a default rail list.
                var previous=SelectedExpression(railList);
                family=names.FirstOrDefault(name=>previous!=null && previous.StartsWith("\""+name+" / ",StringComparison.OrdinalIgnoreCase))
                    ?? Library.LabelFamily(DefaultRail);
            }
            if(railList!=null)
            {
                var labels=Library.LabelsForFamily(family).ToList();
                Populate(railList,labels.Select(label=>new KeyValuePair<string,string>(Library.LabelName(label),Quoted(label))).ToList(),
                    libraryList==null ? Quoted(DefaultRail) : null,"Rail Profile");
            }
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p) {p.AddBrepParameter("Solids","B","Native rail and component solids",GH_ParamAccess.list);}
        protected override void SolveInstance(IGH_DataAccess da)
        {
            Curve path=null; var s=new AssemblySpec(); string family="";
            da.GetData(1,ref family);
            if(!da.GetData(0,ref path)||!da.GetData(2,ref s.Rail)||!da.GetData(3,ref s.RailCount)||
               !da.GetData(4,ref s.Elevation)||!da.GetData(5,ref s.RailGap)||!da.GetData(7,ref s.Spacing)||
               !da.GetData(8,ref s.Start)||!da.GetData(9,ref s.End)||!da.GetData(10,ref s.Rotation)||
               !da.GetData(11,ref s.Even)||!da.GetData(12,ref s.Junctions)) return;
            da.GetData(6,ref s.Component);
            try
            {
                if(!string.IsNullOrWhiteSpace(family) && !s.Rail.Contains(" / "))
                    s.Rail=family+" / "+s.Rail;
                da.SetDataList(0,Routes.Assembly(s,path,Units,Tolerance));
            }
            catch(Exception e){Error(e);}
        }
    }
    public sealed class QuantityComponent : ProfileComponent
    {
        public QuantityComponent():base("Solid Quantities","Quantities","Calculate surface, volume, mass and volume-based cost for a solid.","Quantities"){}
        public override Guid ComponentGuid {get{return new Guid("dcbd5877-825f-4859-8c48-148a62211f7a");}}
        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            p.AddBrepParameter("Solid","B","Closed Rhino Brep",GH_ParamAccess.item);
            p.AddNumberParameter("Density","D","kg/m³",GH_ParamAccess.item,0);
            p.AddNumberParameter("Unit Cost","C","Cost per m³",GH_ParamAccess.item,0);
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p)
        {
            p.AddNumberParameter("Surface","A","m²",GH_ParamAccess.item);
            p.AddNumberParameter("Volume","V","m³",GH_ParamAccess.item);
            p.AddNumberParameter("Mass","M","kg",GH_ParamAccess.item);
            p.AddNumberParameter("Cost","C","Calculated cost",GH_ParamAccess.item);
        }
        protected override void SolveInstance(IGH_DataAccess da)
        {
            Brep b=null;double density=0,cost=0;
            if(!da.GetData(0,ref b)||!da.GetData(1,ref density)||!da.GetData(2,ref cost))return;
            try
            {
                if(density<0 || cost<0) throw new ArgumentException("Enter nonnegative rates.");
                var u=1/(1000*Units);
                var volume=Quantities.Volume(b)*u*u*u;
                da.SetData(0,Quantities.Area(b)*u*u);
                da.SetData(1,volume);da.SetData(2,volume*density);da.SetData(3,volume*cost);
            }
            catch(Exception e){Error(e);}
        }
    }
}
