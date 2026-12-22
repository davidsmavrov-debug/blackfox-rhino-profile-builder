// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Rhino;
using Rhino.Commands;
using Rhino.PlugIns;

namespace BlackFox.ProfileBuilder
{
    internal static class ToolbarPlacement
    {
        const string Prefix="Rhino.UI.Internal.TabPanels.";
        const string SetupKey="PlacedStandardToolbarLauncher";
        static readonly Guid StandardFile=new Guid("c7da84fc-2991-4824-832a-4f2509bd0ede");
        static readonly Guid StandardToolbar=new Guid("4bb9c817-d19f-45fd-8af2-39e9805f3e9f");
        static readonly Guid ProfileFile=new Guid("47b3a5cc-8a68-44c0-85c1-a582f47105b6");
        static readonly BindingFlags Members=BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static readonly Regex GrasshopperCommand=new Regex(@"(?:^|\s)[_.'-]*Grasshopper(?:\s|$)",RegexOptions.IgnoreCase);
        static readonly Regex ProfileCommand=new Regex(@"(?:^|\s)[_.'-]*BlackFoxProfileBuilder(?:\s|$)",RegexOptions.IgnoreCase);

        internal static void Schedule(PlugIn plugin)
        {
            if(plugin.Settings.GetBool(SetupKey,false)) return;
            EventHandler onIdle=null;
            onIdle=(sender,args)=> {
                RhinoApp.Idle-=onIdle;
                string message;
                if(TryPlace(out message)) plugin.Settings.SetBool(SetupKey,true);
                else RhinoApp.WriteLine("Profile Builder toolbar: "+message+" Run BlackFoxRestoreProfileBuilderIcon to retry.");
            };
            RhinoApp.Idle+=onIdle;
        }

        static object Get(object target,string property)
        {
            return target==null?null:target.GetType().GetProperty(property,Members).GetValue(target,null);
        }

        static object Call(Type type,object target,string method,Type[] signature,params object[] values)
        {
            var member=type.GetMethod(method,Members,null,signature,null);
            if(member==null) throw new MissingMethodException(type.FullName,method);
            return member.Invoke(target,values);
        }

        static string Script(object button)
        {
            return Get(Get(Get(button,"LeftMacro"),"Macro"),"Script") as string ?? "";
        }

        internal static bool TryPlace(out string message)
        {
            try
            {
                if(RhinoApp.Version.Major!=8) throw new InvalidOperationException("This toolbar integration requires Rhino 8.");
                var assembly=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(item=>item.GetName().Name=="Rhino.UI");
                if(assembly==null) throw new InvalidOperationException("Rhino’s toolbars have not loaded yet.");
                var fileType=assembly.GetType(Prefix+"ToolBarFileController",true);
                var toolbarType=assembly.GetType(Prefix+"ToolBarController",true);
                var itemType=assembly.GetType(Prefix+"ToolBarItemController",true);
                var defaultFile=Call(fileType,null,"FromFileId",new[]{typeof(Guid)},StandardFile);
                if(defaultFile==null) throw new InvalidOperationException("The default Rhino toolbar library is unavailable.");
                var controllers=Get(defaultFile,"ToolBars");
                var candidates=(IEnumerable)Call(controllers.GetType(),controllers,"ChildToolbars",Type.EmptyTypes);
                var toolbar=candidates.Cast<object>().FirstOrDefault(t=>(Guid)Get(t,"Id")==StandardToolbar)
                    ?? Call(fileType,defaultFile,"ToolBarFromName",new[]{typeof(string)},"Standard");
                if(toolbar==null) throw new InvalidOperationException("Rhino’s Standard toolbar is unavailable.");
                var buttons=(IList)Get(toolbar,"Collection");
                var anchor=buttons.Cast<object>().FirstOrDefault(b=>GrasshopperCommand.IsMatch(Script(b)));
                if(anchor==null) throw new InvalidOperationException("The Grasshopper launcher is missing from the Standard toolbar.");

                var existing=buttons.Cast<object>().FirstOrDefault(b=>ProfileCommand.IsMatch(Script(b)));
                if(existing!=null && buttons.IndexOf(existing)==buttons.IndexOf(anchor)+1)
                {
                    message="Profile Builder is already next to Grasshopper.";
                    return true;
                }

                if(existing==null)
                {
                    var profile=Call(fileType,null,"FromFileId",new[]{typeof(Guid)},ProfileFile);
                    if(profile==null)
                    {
                        var rui=Path.Combine(Path.GetDirectoryName(typeof(ToolbarPlacement).Assembly.Location),"BlackFox.ProfileRhino.rui");
                        profile=Call(fileType,null,"LinkToFile",new[]{typeof(Guid),typeof(string)},ProfileFile,rui);
                    }
                    if(profile==null) throw new InvalidOperationException("The packaged Profile Builder toolbar could not be loaded.");
                    var sourceToolbar=Call(fileType,profile,"ToolBarFromIndex",new[]{typeof(int)},0);
                    var items=(IList)Get(sourceToolbar,"Collection");
                    var source=items==null?null:items.Cast<object>().FirstOrDefault(b=>ProfileCommand.IsMatch(Script(b)));
                    if(source==null) throw new InvalidOperationException("The packaged launcher was not found.");
                    Call(toolbarType,toolbar,"DragCopyItem",new[]{itemType,itemType},source,anchor);
                    existing=buttons.Cast<object>().FirstOrDefault(b=>ProfileCommand.IsMatch(Script(b)));
                    if(existing==null) throw new InvalidOperationException("Rhino did not create the toolbar button.");
                }

                if(buttons.IndexOf(existing)!=buttons.IndexOf(anchor)+1)
                {
                    buttons.Remove(existing);
                    buttons.Insert(buttons.IndexOf(anchor)+1,existing);
                    Call(toolbarType,toolbar,"SetModified",Type.EmptyTypes);
                    Call(toolbarType,toolbar,"RaiseChangedEvent",Type.EmptyTypes);
                }
                Call(fileType,defaultFile,"WriteXmlDiffFile",Type.EmptyTypes);
                message="Profile Builder was placed immediately after Grasshopper on the Standard toolbar.";
                return true;
            }
            catch(Exception error)
            {
                message=error.GetBaseException().Message;
                return false;
            }
        }

        internal static Result Restore()
        {
            string message;
            bool placed=TryPlace(out message);
            RhinoApp.WriteLine(message);
            if(placed)
            {
                var plugin=PlugIn.Find(new Guid("D8887BD8-0921-47DA-92B3-EB35BD9A1230"));
                if(plugin!=null) plugin.Settings.SetBool(SetupKey,true);
            }
            return placed?Result.Success:Result.Failure;
        }
    }

    public sealed class RestoreProfileBuilderIcon : Command
    {
        public override string EnglishName { get { return "BlackFoxRestoreProfileBuilderIcon"; } }
        protected override Result RunCommand(RhinoDoc doc,RunMode mode) { return ToolbarPlacement.Restore(); }
    }
}
