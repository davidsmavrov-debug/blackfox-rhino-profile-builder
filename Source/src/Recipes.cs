/* SPDX-License-Identifier: GPL-3.0-only */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace BlackFox.ProfileRhino
{
    public sealed class MemberRecipe
    {
        public const string Key = "BlackFox.ProfileMember";
        public Section Section;
        public Options Options;
        public List<Point3d> Stations;
        public bool Closed;
        public double Density, Rate;
        public string Basis="Length";
        public string Encode()
        {
            using(var buffer=new MemoryStream())
            using(var w=new BinaryWriter(buffer))
            {
                w.Write(2); w.Write(Section.Name); w.Write(Section.Family??"");
                w.Write(Options.WidthScale);w.Write(Options.HeightScale);w.Write(Options.Angle);
                w.Write(Options.X);w.Write(Options.Y);w.Write(Options.Anchor);w.Write(Options.Mirror);
                w.Write(Density);w.Write(Rate);w.Write(Basis);w.Write(Closed);
                w.Write(Section.Rings.Count);
                foreach(var ring in Section.Rings) WritePoints(w,ring);
                WritePoints(w,Stations);
                w.Write(Section.RawLoops.Count);foreach(var loop in Section.RawLoops) w.Write(loop);
                w.Write(Section.NativeLoops.Count);foreach(var loop in Section.NativeLoops) w.Write(loop.ToJSON(new SerializationOptions()));
                w.Flush();
                return Convert.ToBase64String(buffer.ToArray());
            }
        }
        public static MemberRecipe Decode(string encoded)
        {
            if(string.IsNullOrEmpty(encoded) || encoded.Length>8000000)
                throw new ArgumentException("Select a BlackFox profile member.");
            using(var buffer=new MemoryStream(Convert.FromBase64String(encoded),false))
            using(var r=new BinaryReader(buffer))
            {
                int version=r.ReadInt32();if(version!=1&&version!=2) throw new ArgumentException("Unsupported BlackFox member metadata.");
                var data=new MemberRecipe {
                    Section=new Section {Name=r.ReadString(),Family=r.ReadString()},
                    Options=new Options {WidthScale=r.ReadDouble(),HeightScale=r.ReadDouble(),Angle=r.ReadDouble(),
                    X=r.ReadDouble(),Y=r.ReadDouble(),Anchor=r.ReadString(),Mirror=r.ReadBoolean()},
                    Density=r.ReadDouble(),Rate=r.ReadDouble(),Basis=r.ReadString(),Closed=r.ReadBoolean()
                };
                var rings=r.ReadInt32();
                if(rings<1 || rings>128) throw new ArgumentException("Invalid section metadata.");
                for(var i=0;i<rings;i++) data.Section.Rings.Add(ReadPoints(r));
                data.Stations=ReadPoints(r);
                if(version>=2)
                {
                    int raw=r.ReadInt32();if(raw<0||raw>rings) throw new ArgumentException("Invalid curve metadata.");
                    for(int i=0;i<raw;i++) data.Section.RawLoops.Add(r.ReadString());
                    int native=r.ReadInt32();if(native<0||native>rings) throw new ArgumentException("Invalid curve metadata.");
                    for(int i=0;i<native;i++)
                    {
                        var c=Rhino.Runtime.CommonObject.FromJSON(r.ReadString()) as Curve;
                        if(c==null||!c.IsClosed) throw new ArgumentException("Invalid native profile curve.");
                        data.Section.NativeLoops.Add(c);
                    }
                }
                else
                {
                    // Existing members can recover the exact catalog outline if
                    // their stored section still matches the catalog entry.
                    try
                    {
                        var source=Library.Find(data.Section.Label,.001);
                        if(source.Rings.Count==data.Section.Rings.Count &&
                           source.Rings.Zip(data.Section.Rings,(a,b)=>a.Count==b.Count&&a.Zip(b,(x,y)=>x.DistanceTo(y)<1e-6).All(v=>v)).All(v=>v))
                            data.Section.RawLoops=source.RawLoops;
                    }
                    catch(ArgumentException) {}
                }
                return data;
            }
        }
        static void WritePoints(BinaryWriter w, IList<Point3d> points)
        {
            w.Write(points.Count);
            foreach(var p in points) {w.Write(p.X);w.Write(p.Y);w.Write(p.Z);}
        }
        static List<Point3d> ReadPoints(BinaryReader r)
        {
            int n=r.ReadInt32();
            if(n<2 || n>4000) throw new ArgumentException("Invalid station count.");
            var points=new List<Point3d>();
            for(var i=0;i<n;i++)
            {
                var p=new Point3d(r.ReadDouble(),r.ReadDouble(),r.ReadDouble());
                if(!p.IsValid) throw new ArgumentException("Invalid station coordinates.");
                points.Add(p);
            }
            return points;
        }
    }

    public sealed class AssemblySpec
    {
        public string Name = "Assembly", Rail = "IPE / IPE 200", Component = "";
        public double Elevation, Spacing = 1000, Start, End, Rotation, Side, Up;
        public bool Even = true, PlaceStart = true, PlaceEnd = true, Junctions, Mirror, Upright = true;
        public int RailCount = 1;
        public double RailGap = 350;
    }

    public static class Routes
    {
        public static double[] Stations(IList<Point3d> points)
        {
            var distances=new double[points.Count];
            for(int i=1;i<points.Count;i++) distances[i]=distances[i-1]+points[i].DistanceTo(points[i-1]);
            return distances;
        }
        public static Point3d PointAt(IList<Point3d> points,double[] stations,double distance,out Vector3d tangent)
        {
            int i=Array.BinarySearch(stations,distance);
            if(i<0) i=~i-1;
            i=Math.Max(0,Math.Min(points.Count-2,i));
            tangent=Engine.Direction(points[i],points[i+1],1e-8);
            return points[i]+tangent*(distance-stations[i]);
        }
        public static List<Point3d> Slice(IList<Point3d> points,double start,double end, double tolerance)
        {
            var stations=Stations(points);
            if(end-start<=tolerance || end<=0 || start>=stations.Last())
                throw new ArgumentException("The resulting path has no usable length.");
            Vector3d tangent;
            var result=new List<Point3d>{PointAt(points,stations,start,out tangent)};
            for(int i=1;i<points.Count-1;i++)
                if(stations[i]>start+tolerance*.01 && stations[i]<end-tolerance*.01) result.Add(points[i]);
            result.Add(PointAt(points,stations,end,out tangent));
            return result;
        }
        public static List<Brep> Assembly(AssemblySpec spec, Curve path,double units,double tolerance)
        {
            var route=Engine.Points(path,tolerance);
            var rail=Library.Find(spec.Rail,tolerance/units);
            if(spec.RailCount<1 || spec.RailCount>32 || spec.Start<0 || spec.End<0)
                throw new ArgumentException("Use 1–32 rails and nonnegative setbacks.");
            if(path.IsClosed && (spec.Start>0 || spec.End>0))
                throw new ArgumentException("Setbacks require an open path.");
            var result=new List<Brep>();
            var length=Stations(route).Last();
            var railRoute=path.IsClosed || (spec.Start==0 && spec.End==0) ? route :
                Slice(route,spec.Start*units,length-spec.End*units,tolerance);
            for(int i=0;i<spec.RailCount;i++)
            {
                double height=(spec.Elevation+i*spec.RailGap)*units;
                var lifted=railRoute.Select(p=>p+Vector3d.ZAxis*height).ToList();
                result.Add(Engine.Sweep(rail,lifted,path.IsClosed,new Options(),units,tolerance));
            }
            if(string.IsNullOrWhiteSpace(spec.Component)) return result;
            if(path.IsClosed) route.Add(route[0]);
            var stations=Stations(route);
            double start=spec.Start*units,end=stations.Last()-spec.End*units,step=spec.Spacing*units;
            if(step<=tolerance || end<start || (end-start)/step>2000)
                throw new ArgumentException("Increase spacing or reduce setbacks. Limit is 2,000 placements.");
            var distance=new SortedSet<double>();
            int count=(int)(spec.Even?Math.Ceiling((end-start)/step):Math.Floor((end-start)/step));
            if(spec.Even && count>0) step=(end-start)/count;
            for(int i=0;i<=count;i++) distance.Add(Math.Round(start+i*step,8));
            if(spec.PlaceStart) distance.Add(Math.Round(start,8)); else distance.Remove(Math.Round(start,8));
            if(spec.PlaceEnd && !path.IsClosed) distance.Add(Math.Round(end,8)); else distance.Remove(Math.Round(end,8));
            if(spec.Junctions)
                foreach(double d in stations.Skip(1).Take(stations.Length-2).Where(d=>d>start && d<end)) distance.Add(Math.Round(d,8));
            using(var file=File3dm.Read(spec.Component))
            {
                if(file==null) throw new IOException("Could not read the component 3DM.");
                double scale=units/ModelUnits.FromMillimeters(file.Settings.ModelUnitSystem);
                var solids=new List<Brep>();
                foreach(var item in file.Objects)
                {
                    var b=item.Geometry as Brep;
                    var extrusion=item.Geometry as Extrusion;
                    if(b==null && extrusion!=null) b=extrusion.ToBrep();
                    if(b==null || !b.IsSolid) throw new ArgumentException("The component 3DM must contain closed Breps or solid extrusions only.");
                    solids.Add(b);
                }
                if(solids.Count==0) throw new ArgumentException("The component file contains no solids.");
                if(distance.Count*solids.Count>4000) throw new ArgumentException("This recipe generates too many solids.");
                foreach(double d in distance)
                {
                    Vector3d forward;
                    var point=PointAt(route,stations,d,out forward);
                    if(spec.Upright)
                    {
                        forward.Z=0;
                        if(!forward.Unitize()) forward=Vector3d.XAxis;
                    }
                    var side=Vector3d.CrossProduct(Math.Abs(forward.Z)>.999?Vector3d.YAxis:Vector3d.ZAxis,forward);
                    side.Unitize();
                    var up=Vector3d.CrossProduct(forward,side);
                    point+=side*(spec.Side*units)+up*(spec.Up*units);
                    var plane=new Plane(point,forward,side);
                    plane.Rotate(RhinoMath.ToRadians(spec.Rotation),up);
                    var transform=Transform.PlaneToPlane(Plane.WorldXY,plane)*
                        Transform.Scale(Plane.WorldXY,scale,spec.Mirror?-scale:scale,scale);
                    foreach(var solid in solids)
                    {
                        var part=solid.DuplicateBrep();
                        if(!part.Transform(transform)) throw new ArgumentException("A component transform failed.");
                        result.Add(Engine.Solid(part));
                    }
                }
            }
            return result;
        }
    }

    public static class Quantities
    {
        public static double Area(Brep solid)
        {
            using(var properties=AreaMassProperties.Compute(solid))
            {
                if(properties==null) throw new ArgumentException("Rhino could not compute surface area.");
                return properties.Area;
            }
        }
        public static double Volume(Brep solid)
        {
            Engine.Solid(solid);
            using(var properties=VolumeMassProperties.Compute(solid))
            {
                if(properties==null || !(Math.Abs(properties.Volume)>0))
                    throw new ArgumentException("Rhino could not compute a positive solid volume.");
                return Math.Abs(properties.Volume);
            }
        }
        public static string Csv(string s)
        {
            s=s??"";
            if(s.Length>0 && "=+-@\t\r".IndexOf(s[0])>=0) s="'"+s;
            return "\"" + s.Replace("\"","\"\"") + "\"";
        }
    }
}
