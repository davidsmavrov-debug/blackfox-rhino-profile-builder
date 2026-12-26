using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
using Rhino;
using Rhino.Geometry;
using Rhino.Runtime.InProcess;
class GhRoundtrip {
 static string sys,gh;[STAThread] static int Main(string[] args){sys=Path.Combine(args[0],"System");gh=Path.Combine(args[0],"Plug-ins","Grasshopper");Environment.SetEnvironmentVariable("PATH",sys+";"+Environment.GetEnvironmentVariable("PATH"));AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{var n=new AssemblyName(e.Name).Name;foreach(var d in new[]{sys,gh}){var p=Path.Combine(d,n+".dll");if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};try{return Run(args);}catch(Exception e){Console.WriteLine(e);return 1;}}
 static int Run(string[] args){using(var core=new RhinoCore(new[]{"/nosplash","/notemplate"},WindowStyle.NoWindow)){
 var asm=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BlackFox.ProfileGrasshopper.gha"));var c=(GH_Component)Activator.CreateInstance(asm.GetType("BlackFox.ProfileGrasshopper.RevolveComponent",true));var archive=new GH_Archive();
 if(args[1]=="write"){archive.AppendObject(c,"component");archive.WriteToFile(args[2],false,false);Console.WriteLine("old component written: "+c.Params.Input.Count);return 0;}
 if(!archive.ReadFromFile(args[2])||!archive.ExtractObject(c,"component"))throw new Exception("Archive read failed"); Console.WriteLine("loaded old component: "+c.Params.Input.Count+" params"); if(c.Params.Input.Count!=5)return 2;
 ((GH_PersistentParam<GH_String>)c.Params.Input[0]).PersistentData.Clear();((GH_PersistentParam<GH_String>)c.Params.Input[0]).PersistentData.Append(new GH_String("CHS-CF / CHS 48.3x3"));
 ((GH_PersistentParam<GH_Line>)c.Params.Input[1]).PersistentData.Clear();((GH_PersistentParam<GH_Line>)c.Params.Input[1]).PersistentData.Append(new GH_Line(new Line(Point3d.Origin,new Point3d(0,0,1000))));
 ((GH_PersistentParam<GH_Number>)c.Params.Input[2]).PersistentData.Clear();((GH_PersistentParam<GH_Number>)c.Params.Input[2]).PersistentData.Append(new GH_Number(90));
 ((GH_PersistentParam<GH_Integer>)c.Params.Input[3]).PersistentData.Clear();((GH_PersistentParam<GH_Integer>)c.Params.Input[3]).PersistentData.Append(new GH_Integer(48));
 ((GH_PersistentParam<GH_Number>)c.Params.Input[4]).PersistentData.Clear();((GH_PersistentParam<GH_Number>)c.Params.Input[4]).PersistentData.Append(new GH_Number(12.5));
 var doc=new GH_Document();doc.AddObject(c,false);doc.Enabled=true;doc.NewSolution(false);foreach(var err in c.RuntimeMessages(GH_RuntimeMessageLevel.Error))Console.WriteLine("GH error: "+err);foreach(var w in c.RuntimeMessages(GH_RuntimeMessageLevel.Warning))Console.WriteLine("GH warning: "+w);Console.WriteLine("GH outputs: "+c.Params.Output[0].VolatileDataCount);if(c.Params.Output[0].VolatileDataCount!=1)return 3;var brep=((GH_Brep)c.Params.Output[0].VolatileData.AllData(true).First()).Value;double area=Math.PI*(24.15*24.15-21.15*21.15);double expected=area*(24.15+12.5)*Math.PI/2;double actual=VolumeMassProperties.Compute(brep).Volume;Console.WriteLine("GH result valid="+brep.IsValid+" solid="+brep.IsSolid+" volume="+actual+" expected="+expected);return brep.IsValid&&brep.IsSolid&&Math.Abs(actual-expected)/expected<.002?0:4;
 }}
}