using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Rhino;
using Rhino.Geometry;
using Rhino.Runtime.InProcess;
using BlackFox.ProfileRhino;
class RevolveRegression {
 static string sys, gh;
 [STAThread] static int Main(string[] args){sys=Path.Combine(args[0],"System");gh=Path.Combine(args[0],"Plug-ins","Grasshopper"); Environment.SetEnvironmentVariable("PATH",sys+";"+Environment.GetEnvironmentVariable("PATH"));AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{var n=new AssemblyName(e.Name).Name;foreach(var d in new[]{sys,gh}){var p=Path.Combine(d,n+".dll");if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};try{return Run(args);}catch(Exception e){Console.WriteLine(e);return 1;}}
 static void Check(bool v,string m){if(!v)throw new Exception(m);}
 static Point3d P(double x,double y,double z){return new Point3d(x,y,z);}
 static int Run(string[] args){using(var core=new RhinoCore(new[]{"/nosplash","/notemplate"},WindowStyle.NoWindow)){
 Console.WriteLine("Host: "+RhinoApp.Version+"; catalog count="+Library.Labels().Count());
 var method=typeof(Engine).GetMethod("Revolve",new[]{typeof(Section),typeof(Line),typeof(double),typeof(int),typeof(double),typeof(double),typeof(double)});
 var opts=new Options(); int count=0;
 foreach(var label in new[]{"CHS-CF / CHS 48.3x3","RHS-CF / RHS 100x50x4","SHS-CF / SHS 100x100x4","IPE / IPE 200","FLAT / FLAT 160x5"}){
 var section=Library.Find(label,.001);var axis=new Line(P(0,0,0),P(0,0,1000));
 foreach(var angle in new[]{90.0,360.0}){try{using(var b=Engine.Revolve(section,axis,angle,48,1,.001)){Check(b.IsSolid&&b.IsValid,"zero clearance invalid"); Console.WriteLine("zero gap "+label+" "+angle+" PASS");}}catch(Exception e){Console.WriteLine("zero gap "+label+" "+angle+" rejected: "+e.Message);if(method!=null)Check(e.Message.ToLower().Contains("clearance"),"Nonactionable zero gap message");}}
 if(method==null) continue;
 foreach(var scale in new[]{1.0,.001,1/25.4}){
 var tol=.001*scale;double gap=12.5*scale; var scaledAxis=new Line(P(0,0,0),P(0,0,1000*scale));var rings=Engine.ProfileCurves(section,opts,scale);var bb=BoundingBox.Empty;foreach(var r in rings)bb.Union(r.GetBoundingBox(true));var cap=Brep.CreatePlanarBreps(rings,tol);Check(cap!=null&&cap.Length==1,"cap failure");var mass=AreaMassProperties.Compute(cap[0]);double radial=mass.Centroid.X-bb.Min.X+gap;
 foreach(var a in new[]{90.0,-90.0,360.0,-360.0}){
 using(var b=(Brep)method.Invoke(null,new object[]{section,scaledAxis,a,48,scale,tol,gap})){
 Check(b.IsSolid&&b.IsValid,label+" not valid closed solid "+a);Check(b.Edges.Cast<BrepEdge>().All(e=>e.Valence==EdgeAdjacency.Interior),label+" nonmanifold/naked edge "+a);
 var volume=VolumeMassProperties.Compute(b).Volume; var expected=mass.Area*radial*Math.Abs(a)*Math.PI/180;Check(Math.Abs(volume-expected)/expected<.002,label+" gap/volume incorrect "+a+": "+volume+" vs "+expected);count++;
 }
 }
 foreach(var gapBad in new[]{-1.0,double.NaN,double.PositiveInfinity,tol*.5}){bool rejected=false;try{var b=(Brep)method.Invoke(null,new object[]{section,scaledAxis,90.0,48,scale,tol,gapBad});b.Dispose();}catch(TargetInvocationException ex){rejected=ex.InnerException is ArgumentException;}Check(rejected,"Invalid gap accepted");count++;}
 }}
 if(method==null){Console.WriteLine("FAIL: existing engine does not expose axis-clearance overload or signed negative sweeps"); return 2;}
 var asm=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BlackFox.ProfileGrasshopper.gha"));var type=asm.GetType("BlackFox.ProfileGrasshopper.RevolveComponent",true);dynamic c=Activator.CreateInstance(type);Check(c.Params.Input.Count==5,"Grasshopper missing clearance input");Check(c.Params.Input[4].Name=="Axis clearance"&&c.Params.Input[4].Optional,"Clearance input not optional");Console.WriteLine("GH Revolve exposes fifth optional input, original GUID "+c.ComponentGuid);
 if(args.Length>1&&args[1]=="all"){int ok=0,bad=0;var path=new LineCurve(P(0,0,0),P(0,0,1000));foreach(var label in Library.Labels()){try{using(var b=Engine.Sweep(Library.Find(label,.001),path,opts,1,.001)){Check(b.IsSolid&&b.IsValid,"Sweep invalid");ok++;}}catch(Exception e){bad++;Console.WriteLine(label+": "+e.Message);}}Console.WriteLine("Catalog straight PASS="+ok+" FAIL="+bad);Check(bad==0,"Catalog regression");}
 Console.WriteLine("PASS: "+count+" offset/signed-rotation/invalid-gap cases, physical dimensions and manifold edges verified");return 0;}}
}