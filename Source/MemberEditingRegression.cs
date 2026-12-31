// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Runtime.InProcess;
using BlackFox.ProfileRhino;

class MemberEditingRegression
{
    static string system, build;
    static RhinoDoc doc;
    static Type panel;
    [STAThread] static int Main(string[] args)
    {
        system=Path.Combine(args[0],"System");build=args[1];
        System.Environment.SetEnvironmentVariable("PATH",system+";"+System.Environment.GetEnvironmentVariable("PATH"));
        AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{
            var name=new AssemblyName(e.Name).Name;
            foreach(var dir in new[]{system,build}){
                var path=Path.Combine(dir,name+".dll");
                if(File.Exists(path))return Assembly.LoadFrom(path);
            }
            return null;
        };
        try{return Run();}catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Near(double got,double want,string message){Check(Math.Abs(got-want)<.00001,message+" ("+got+" vs "+want+")");}
    static object Call(string name,params object[] args){return panel.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);}
    static ObjRef Ref(Guid id){return new ObjRef(doc.Objects.FindId(id));}
    static MemberRecipe Read(Guid id){using(var obj=Ref(id))return (MemberRecipe)Call("Read",obj);}
    static string UserText(Guid id){return doc.Objects.FindId(id).Attributes.GetUserString(MemberRecipe.Key);}
    static Guid Add(string label,double y)
    {
        var r=new MemberRecipe { Section=Library.Find(label,.001),Options=new Options(),Stations=new List<Point3d>{new Point3d(0,y,0),new Point3d(2,y,0)},Density=7850,Rate=15 };
        var a=new ObjectAttributes{Name="Preserve name",LayerIndex=doc.Layers.CurrentLayerIndex};
        a.SetUserString("test-key","Preserve user text");
        return (Guid)Call("Add",doc,r,a);
    }
    static void AssertMember(Guid id,double start,double end)
    {
        var o=doc.Objects.FindId(id);Check(o!=null,"Missing member ID");
        var b=o.Geometry as Brep;Check(b!=null && b.IsValid && b.IsSolid,"Not a valid closed solid");
        var box=b.GetBoundingBox(true);Near(box.Min.X,start,"Geometry start");Near(box.Max.X,end,"Geometry end");
        var r=Read(id);Near(r.Stations.First().X,start,"Stored route start");Near(r.Stations.Last().X,end,"Stored route end");
        Check(o.Attributes.Name=="Preserve name","Object name lost");
        Check(o.Attributes.GetUserString("test-key")=="Preserve user text","Unrelated user text lost");
    }
    static double Volume(Guid id){return VolumeMassProperties.Compute((Brep)doc.Objects.FindId(id).Geometry).Volume;}
    static void Edit(Guid id,string action,double distance){using(var obj=Ref(id))Call("EditDistance",doc,obj,Read(id),action,distance);}
    static RhinoObject[] Breps(){return doc.Objects.GetObjectList(ObjectType.Brep).ToArray();}
    static int Run()
    {
        using(var core=new RhinoCore(new[]{"/nosplash","/notemplate"},WindowStyle.NoWindow))
        using(doc=RhinoDoc.CreateHeadless(null))
        {
            panel=Assembly.LoadFrom(Path.Combine(build,"BlackFox.ProfileRhino.rhp")).GetType("BlackFox.ProfileBuilder.ProfilePanel",true);
            doc.ModelUnitSystem=UnitSystem.Meters;doc.ModelAbsoluteTolerance=.000001;
            Console.WriteLine("Host: "+RhinoApp.Version);
            var id=Add("IPE / IPE 80",0);AssertMember(id,0,2);
            Edit(id,"end",.5);AssertMember(id,0,2.5);
            Edit(id,"start",.25);AssertMember(id,-.25,2.5);
            var originalVol=Volume(id);
            Edit(id,"split",1);AssertMember(id,-.25,.75);
            var other=Breps().Where(o=>o.Id!=id).ToArray();Check(other.Length==1,"Split did not create exactly one distinct object");
            AssertMember(other[0].Id,.75,2.5);
            Near((Volume(id)+Volume(other[0].Id))/originalVol,1,"Split volume conservation");
            Near(Volume(id)/originalVol,1/2.75,"Split volume ratio");
            Console.WriteLine("PASS: cumulative extensions and split persisted live metadata, GUID, attributes and geometry");
            var target=Add("SHS-CF / SHS 100x100x4",1);var sourceText=UserText(id);
            var targetRecipe=Read(target);targetRecipe.Density=1000;targetRecipe.Rate=2;
            using(var targetRef=Ref(target))Call("Replace",doc,targetRef,targetRecipe);
            using(var targetRef=Ref(target))Call("MatchMembers",doc,id,Read(id),targetRef);
            Check(Read(target).Section.Name=="IPE 80","Target section did not change");AssertMember(target,0,2);
            Check(UserText(id)==sourceText,"Match changed source");
            Near(Read(target).Density,7850,"Matched density");Near(Read(target).Rate,15,"Matched rate");
            Console.WriteLine("PASS: matched section on independent target, retained its route and source recipe");
            var box=new BoundingBox(new Point3d(.9,.8,-.2),new Point3d(1.1,1.2,.2)).ToBrep();
            var cutter=doc.Objects.AddBrep(box);var before=new HashSet<Guid>(Breps().Select(o=>o.Id));
            using(var targetRef=Ref(target))using(var cutterRef=Ref(cutter))Call("CutWithSolid",doc,targetRef,cutterRef);
            var pieces=Breps().Where(o=>!before.Contains(o.Id)).ToArray();Check(pieces.Length==2,"Expected two new cut solids");
            Check(doc.Objects.FindId(target)==null,"Original uncut target still exists");Check(doc.Objects.FindId(cutter)!=null,"Independent cutter was deleted");
            foreach(var piece in pieces){var b=(Brep)piece.Geometry;Check(b.IsSolid&&b.IsValid,"Invalid cut piece");Check(string.IsNullOrEmpty(piece.Attributes.GetUserString(MemberRecipe.Key)),"Cut retained misleading editable recipe");}
            Console.WriteLine("PASS: independent solid cutter produced two valid cut solids and preserved cutter");
            var path=Path.Combine(build,"MemberEditingRegression-roundtrip.3dm");
            Check(doc.WriteFile(path,new Rhino.FileIO.FileWriteOptions()),"Could not save regression document");
            using(var roundtrip=Rhino.FileIO.File3dm.Read(path))
            {
                Check(roundtrip!=null,"Could not reopen regression file");
                var first=roundtrip.Objects.FindId(id);var second=roundtrip.Objects.FindId(other[0].Id);
                Check(first!=null&&second!=null,"Roundtrip missing split member IDs");
                var one=MemberRecipe.Decode(first.Attributes.GetUserString(MemberRecipe.Key));var two=MemberRecipe.Decode(second.Attributes.GetUserString(MemberRecipe.Key));
                Near(Routes.Stations(one.Stations).Last(),1,"Reopened first length");Near(Routes.Stations(two.Stations).Last(),1.75,"Reopened second length");
            }
            Console.WriteLine("PASS: saved and reopened .3dm retains split IDs and updated lengths");
            return 0;
        }
    }
}