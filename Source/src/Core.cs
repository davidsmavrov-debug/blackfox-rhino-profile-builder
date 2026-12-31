/* SPDX-License-Identifier: GPL-3.0-only */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Rhino;
using Rhino.FileIO;
using Rhino.Geometry;

namespace BlackFox.ProfileRhino
{
    // Fixed public tutorial URLs, shared by the Rhino help and Grasshopper menus.
    public static class TutorialLinks
    {
        public const string RhinoUrl = "https://youtu.be/F2wWInqTHY8";
        public const string GrasshopperUrl = "https://youtu.be/BLYa10ZxqOE";

        public static void OpenRhino() { Open(RhinoUrl); }
        public static void OpenGrasshopper() { Open(GrasshopperUrl); }
        static void Open(string url)
        {
            // Use the system's default browser only in response to a user click.
            using (var process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })) { }
        }
    }

    // Catalog geometry and the explicitly labelled mm placement parameters stay
    // canonical in millimetres. Rhino paths and solids use the actual document units.
    public static class ModelUnits
    {
        public static double FromMillimeters(UnitSystem system, double metersPerCustomUnit = 0)
        {
            double scale;
            switch(system)
            {
                case UnitSystem.None:
                case UnitSystem.Millimeters: scale=1;break;
                case UnitSystem.Microns: scale=1000;break;
                case UnitSystem.Nanometers: scale=1000000;break;
                case UnitSystem.Centimeters: scale=.1;break;
                case UnitSystem.Decimeters: scale=.01;break;
                case UnitSystem.Meters: scale=.001;break;
                case UnitSystem.Kilometers: scale=.000001;break;
                case UnitSystem.Inches: scale=1/25.4;break;
                case UnitSystem.Feet: scale=1/304.8;break;
                case UnitSystem.Yards: scale=1/914.4;break;
                case UnitSystem.Miles: scale=1/1609344.0;break;
                case UnitSystem.Mils: scale=1/.0254;break;
                case UnitSystem.CustomUnits:
                    scale=.001/metersPerCustomUnit;break;
                case UnitSystem.Unset:
                    throw new ArgumentException("Set a recognized model unit system in Rhino.");
                default:
                    scale=RhinoMath.UnitScale(UnitSystem.Millimeters,system);break;
            }
            if(!(scale>0) || double.IsInfinity(scale) || double.IsNaN(scale))
                throw new ArgumentException("The model needs a recognized unit scale.");
            return scale;
        }
        public static double ForDocument(RhinoDoc doc)
        {
            if(doc==null) return 1;
            double m=0; string name;
            if(doc.ModelUnitSystem==UnitSystem.CustomUnits && !doc.GetCustomUnitSystem(true,out name,out m))
                throw new ArgumentException("Rhino could not identify the custom model units.");
            return FromMillimeters(doc.ModelUnitSystem,m);
        }
        public static string Description(RhinoDoc doc)
        {
            if(doc==null || doc.ModelUnitSystem==UnitSystem.None) return "unitless (mm assumed)";
            if(doc.ModelUnitSystem==UnitSystem.CustomUnits)
            {
                string name;double scale;
                if(doc.GetCustomUnitSystem(true,out name,out scale)) return name;
            }
            return doc.ModelUnitSystem.ToString();
        }
    }
    public sealed class Section
    {
        public string Name, Family, Standard;
        public List<List<Point3d>> Rings = new List<List<Point3d>>();
        public List<string> RawLoops = new List<string>();
        public List<Curve> NativeLoops = new List<Curve>();
        public string Label { get { return Family + " / " + Name; } }
    }

    public static class Library
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BlackFox", "Rhino Profile Builder Public");
        static string Config { get { return Path.Combine(Root, "libraries.txt"); } }
        static readonly Lazy<string[]> Rows = new Lazy<string[]>(delegate {
            using (var stream = typeof(Library).Assembly.GetManifestResourceStream("European.tsv"))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        });
        static readonly Lazy<Dictionary<string, string>> Index = new Lazy<Dictionary<string, string>>(delegate {
            var results = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in CatalogRows())
            {
                var fields = row.Split(new[] { '\t' }, 4);
                string key=fields[0]+" / "+fields[2];
                if(!results.ContainsKey(key)) results.Add(key,row);
            }
            return results;
        });
        static readonly Lazy<List<string>> StandardizedRows = new Lazy<List<string>>(delegate {
            var rows = new List<string>();
            using(var stream=typeof(Library).Assembly.GetManifestResourceStream("Standardized.tsv"))
            if(stream!=null)
            using(var reader=new StreamReader(stream)) {
                string row; while((row=reader.ReadLine())!=null) if(row.Split('\t').Length>=5) rows.Add(row);
            }
            return rows;
        });
        static readonly Lazy<HashSet<string>> StandardizedFamilies = new Lazy<HashSet<string>>(
            () => new HashSet<string>(StandardizedRows.Value.Select(row=>row.Split('\t')[0]), StringComparer.OrdinalIgnoreCase));
        static IEnumerable<string> CatalogRows()
        {
            foreach(var row in Rows.Value) yield return row;
            foreach(var row in StandardizedRows.Value) yield return row;
        }

        public static IEnumerable<string> Folders()
        {
            return File.Exists(Config) ? File.ReadAllLines(Config).Where(Directory.Exists) : Enumerable.Empty<string>();
        }
        public static void Register(string folder)
        {
            folder = Path.GetFullPath(folder);
            if (!Directory.Exists(folder)) throw new ArgumentException("Choose an existing folder.");
            var previous = Folders().ToList();
            if (previous.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
            previous.Add(folder);
            Directory.CreateDirectory(Root);
            var temp = Path.Combine(Root, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllLines(temp, previous);
                if (File.Exists(Config)) File.Replace(temp, Config, null);
                else File.Move(temp, Config);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        static readonly Lazy<HashSet<string>> EuropeanFamilies = new Lazy<HashSet<string>>(
            () => new HashSet<string>(Rows.Value.Select(row=>row.Split('\t')[0]), StringComparer.OrdinalIgnoreCase));
        static readonly Lazy<HashSet<string>> BuiltInFamilies = new Lazy<HashSet<string>>(
            () => new HashSet<string>(Index.Value.Keys.Select(LabelFamily), StringComparer.OrdinalIgnoreCase));

        static IEnumerable<KeyValuePair<string,DirectoryInfo>> LocalLibraries()
        {
            foreach(var group in Folders().Select(path=>new DirectoryInfo(path)).GroupBy(dir=>dir.Name,StringComparer.OrdinalIgnoreCase))
            foreach(var dir in group)
            {
                string name=dir.Name;
                if(group.Count()>1 || BuiltInFamilies.Value.Contains(name))
                    name+=" · "+(dir.Parent==null ? dir.FullName : dir.Parent.FullName).Replace('/', '\\');
                yield return new KeyValuePair<string,DirectoryInfo>(name,dir);
            }
        }

        static IEnumerable<KeyValuePair<string,string>> Files()
        {
            foreach(var library in LocalLibraries())
            foreach(var file in Directory.EnumerateFiles(library.Value.FullName,"*.3dm"))
                yield return new KeyValuePair<string,string>(library.Key+" / "+Path.GetFileNameWithoutExtension(file),file);
        }

        public static IEnumerable<string> Labels() { return LabelsForFamily(null); }
        public static IEnumerable<string> LabelsForFamily(string family)
        {
            Func<string,bool> inFamily = label => string.IsNullOrEmpty(family) || LabelFamily(label).Equals(family,StringComparison.OrdinalIgnoreCase);
            var entries = Index.Value.Where(pair => inFamily(pair.Key)).Select(pair => SizedLabel(pair.Key, delegate { return Decode(pair.Value); }, pair.Value))
                .Concat(Files().Where(pair => inFamily(pair.Key)).Select(pair => SizedLabel(pair.Key, delegate { return Read(pair.Value, .001); }, null)));
            return entries.OrderBy(entry => FamilyRank(LabelFamily(entry.Label))).ThenBy(entry => LabelFamily(entry.Label), StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Major).ThenBy(entry => entry.Minor).ThenBy(entry => entry.Area)
                .ThenBy(entry => entry.Label, StringComparer.OrdinalIgnoreCase).Select(entry => entry.Label);
        }
        // Designation strings are not reliable measurements (e.g. HSS fractions and
        // legacy tube names without separators). Measure the outer envelope in mm.
        // For equal envelopes, thinner/lighter sections precede heavier sections.
        sealed class CatalogSize
        {
            public string Label;
            public double Major = double.PositiveInfinity, Minor = double.PositiveInfinity, Area = double.PositiveInfinity;
        }
        static CatalogSize SizedLabel(string label, Func<Section> load, string row)
        {
            var result = new CatalogSize { Label = label };
            try
            {
                var section = load();
                var points = section.Rings.SelectMany(ring => ring).ToList();
                // Include true extrema of arcs, not just polygonal display samples.
                if (row != null)
                {
                    foreach (var item in row.Split('\t').Skip(4))
                    foreach (var chunk in item.Split(';'))
                    {
                        var values = chunk.Split(',');
                        if (values.Length != 5) continue;
                        var p = values.Select(value => double.Parse(value, Inv)).ToArray();
                        double start = p[3], sweep = p[4];
                        foreach (double angle in new[] { start, start + sweep, 0, 90, 180, 270 })
                        {
                            double travel = sweep < 0 ? start - angle : angle - start;
                            travel = (travel % 360 + 360) % 360;
                            if (travel > Math.Abs(sweep) + 1e-8 && angle != start && angle != start + sweep) continue;
                            double radians = angle * Math.PI / 180;
                            points.Add(new Point3d(p[0] + p[2] * Math.Cos(radians), p[1] + p[2] * Math.Sin(radians), 0));
                        }
                    }
                }
                if (points.Count == 0) return result;
                double width = points.Max(p => p.X) - points.Min(p => p.X);
                double height = points.Max(p => p.Y) - points.Min(p => p.Y);
                var areas = section.Rings.Select(ring => Math.Abs(Engine.SignedArea(ring))).OrderByDescending(a => a).ToArray();
                double area = areas.Length == 0 ? 0 : areas[0] - areas.Skip(1).Sum();
                // Round sub-micron noise so equal nominal envelopes group together.
                if (double.IsNaN(width) || double.IsInfinity(width) || double.IsNaN(height) || double.IsInfinity(height) ||
                    double.IsNaN(area) || double.IsInfinity(area)) return result;
                result.Major = Math.Round(Math.Max(width, height), 3);
                result.Minor = Math.Round(Math.Min(width, height), 3);
                result.Area = Math.Round(Math.Max(0, area), 3);
                ApplyNominalDesignation(result);
            }
            catch (Exception)
            {
                // Keep unreadable/custom entries visible instead of breaking the catalog.
                // They sort last and retain the existing selection/validation behavior.
            }
            return result;
        }
        // Standard imperial designations use nominal depth/weight or encoded
        // fractions, not exact measured dimensions. Keep these groups in the
        // familiar engineering catalog order even when actual geometry varies.
        static void ApplyNominalDesignation(CatalogSize size)
        {
            string family = LabelFamily(size.Label);
            string name = LabelName(size.Label);
            if (family == "AISC W Shapes" || family == "AISC C Shapes" || family == "AISC S Shapes" || family == "USA · AISC 16 W" || family == "USA · AISC 16 C" || family == "USA · AISC 16 S")
            {
                var m = System.Text.RegularExpressions.Regex.Match(name, @"^[WCS](\d+(?:\.\d+)?)[xX](\d+(?:\.\d+)?)$");
                if (!m.Success) return;
                size.Major = double.Parse(m.Groups[1].Value, Inv) * 25.4;
                size.Minor = double.Parse(m.Groups[2].Value, Inv);
                return;
            }
            if (family == "AISC HSS Rect" || family == "AISC L Shapes")
            {
                string prefix = family == "AISC HSS Rect" ? "HSS" : "L";
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
                var parts = name.Substring(prefix.Length).Split('x','X');
                double a, b, t;
                if (parts.Length != 3 || !InchToken(parts[0], false, out a) ||
                    !InchToken(parts[1], false, out b) || !InchToken(parts[2], true, out t)) return;
                size.Major = Math.Max(a,b)*25.4;
                size.Minor = Math.Min(a,b)*25.4;
                size.Area = t*25.4;
            }
        }
        static bool InchToken(string token, bool thickness, out double value)
        {
            value = 0;
            double whole = 0;
            var parts = token.Split('-');
            if (parts.Length > 2) return false;
            if (parts.Length == 2 && !double.TryParse(parts[0], NumberStyles.Integer, Inv, out whole)) return false;
            string tail = parts[parts.Length-1];
            if (thickness || parts.Length == 2)
            {
                var fractions = new Dictionary<string,double> {
                    {"12", .5}, {"14", .25}, {"18", .125}, {"34", .75}, {"38", .375}, {"58", .625},
                    {"78", .875}, {"316", 3.0/16}, {"516", 5.0/16}, {"716", 7.0/16}, {"916", 9.0/16}
                };
                double f;
                if (fractions.TryGetValue(tail,out f)) { value = whole + f; return true; }
                if (parts.Length == 2) return false;
            }
            return double.TryParse(tail, NumberStyles.AllowDecimalPoint, Inv, out value);
        }
        public static IEnumerable<string> Names()
        {
            return EuropeanFamilies.Value.OrderBy(name=>name,StringComparer.OrdinalIgnoreCase)
                .Concat(StandardizedFamilies.Value.OrderBy(name=>name,StringComparer.OrdinalIgnoreCase))
                .Concat(BuiltInFamilies.Value.Except(EuropeanFamilies.Value,StringComparer.OrdinalIgnoreCase).Except(StandardizedFamilies.Value,StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name=>name,StringComparer.OrdinalIgnoreCase))
                .Concat(LocalLibraries().Select(pair=>pair.Key));
        }
        public static bool IsEuropean(string family) { return EuropeanFamilies.Value.Contains(family); }
        static int FamilyRank(string family) { return IsEuropean(family) ? 0 : StandardizedFamilies.Value.Contains(family) ? 1 : BuiltInFamilies.Value.Contains(family) ? 2 : 3; }
        public static string DisplayFamily(string family) { return IsEuropean(family) ? "Europe · "+family : FamilyRank(family)==2 ? "Legacy · "+family : family; }

        public static string LabelFamily(string label)
        {
            var separator = label.IndexOf(" / ", StringComparison.Ordinal);
            return separator < 0 ? label : label.Substring(0, separator);
        }
        public static string LabelName(string label)
        {
            var separator = label.IndexOf(" / ", StringComparison.Ordinal);
            return separator < 0 ? label : label.Substring(separator + 3);
        }
        public static string LabelForFile(string path)
        {
            return Files().Where(pair => string.Equals(pair.Value, path, StringComparison.OrdinalIgnoreCase)).Select(pair => pair.Key).FirstOrDefault();
        }

        public static string Standard(string label)
        {
            string row;
            return Index.Value.TryGetValue(label, out row) ? row.Split(new[] { '\t' }, 3)[1] : "";
        }

        public static Section Find(string label, double tolerance)
        {
            string row;
            if (Index.Value.TryGetValue(label, out row)) return Decode(row);
            var matches = Index.Value.Where(x => x.Key.EndsWith(" / " + label, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 1) return Decode(matches[0].Value);
            var files = Files().Where(x => string.Equals(x.Key, label, StringComparison.OrdinalIgnoreCase)).ToList();
            if (files.Count == 1) return Read(files[0].Value, tolerance);
            throw new ArgumentException("Choose an unambiguous section, such as IPE / IPE 200 or CHS-CF / CHS 48.3x3.");
        }
        static Section Decode(string row)
        {
            var fields = row.Split('\t');
            var section = new Section { Family = fields[0], Standard = fields[1], Name = fields[2], RawLoops = fields.Skip(4).ToList() };
            foreach (var item in fields.Skip(4))
            {
                var ring = new List<Point3d>();
                foreach (var chunk in item.Split(';'))
                {
                    var p = chunk.Split(',').Select(x => double.Parse(x, Inv)).ToArray();
                    if (p.Length == 2) ring.Add(new Point3d(p[0], p[1], 0));
                    else
                    {
                        var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(p[4]) / 7.5));
                        for (var i = 0; i < steps; i++)
                        {
                            double angle = (p[3] + p[4] * i / steps) * Math.PI / 180;
                            ring.Add(new Point3d(p[0] + p[2] * Math.Cos(angle), p[1] + p[2] * Math.Sin(angle), 0));
                        }
                    }
                }
                section.Rings.Add(ring);
            }
            return section;
        }
        public static Section Read(string path, double tolerance)
        {
            using (var model = File3dm.Read(path))
            {
                if (model == null) throw new IOException("The 3DM profile could not be opened.");
                var sections = new List<Curve>();
                foreach (var item in model.Objects)
                {
                    var curve = item.Geometry as Curve;
                    if (curve != null) sections.Add(curve);
                    else
                    {
                        var brep = item.Geometry as Brep;
                        if (brep == null || brep.Faces.Count != 1)
                            throw new ArgumentException("A profile 3DM must contain closed curves or one planar face.");
                        foreach (var loop in brep.Loops) sections.Add(loop.To3dCurve());
                    }
                }
                double toMm = 1/ModelUnits.FromMillimeters(model.Settings.ModelUnitSystem);
                if (!(toMm > 0) || double.IsInfinity(toMm)) throw new ArgumentException("The profile 3DM needs recognized model units.");
                var section = FromCurves(sections, Path.GetFileNameWithoutExtension(path), toMm, tolerance / toMm);
                section.Family = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))).Name;
                return section;
            }
        }
        public static Section FromCurves(IEnumerable<Curve> source, string name, double toMm, double tolerance)
        {
            var curves = source.ToList();
            if (curves.Count == 0 || curves.Any(c => !c.IsClosed))
                throw new ArgumentException("Select closed planar curves for the section and any holes.");
            Plane plane;
            if (!curves[0].TryGetPlane(out plane, tolerance))
                throw new ArgumentException("The profile must be planar.");
            if (curves.All(c => Math.Abs(c.GetBoundingBox(true).Max.Z - c.GetBoundingBox(true).Min.Z) <= tolerance) &&
                Math.Abs(Vector3d.Multiply(plane.Normal, Vector3d.ZAxis)) > .99999)
                plane = new Plane(new Point3d(0, 0, curves[0].PointAtStart.Z), Vector3d.XAxis, Vector3d.YAxis);
            var section = new Section { Family="Custom", Name=name };
            var nativeByRing = new Dictionary<List<Point3d>,Curve>();
            foreach (var curve in curves)
            {
                var ring = Engine.Points(curve, tolerance);
                var coordinates = new List<Point3d>();
                foreach (var p in ring)
                {
                    if (Math.Abs(plane.DistanceTo(p)) > tolerance)
                        throw new ArgumentException("All profile loops must occupy one plane.");
                    double x, y;
                    plane.ClosestParameter(p, out x, out y);
                    coordinates.Add(new Point3d(x * toMm, y * toMm, 0));
                }
                section.Rings.Add(coordinates);
                var exact=curve.DuplicateCurve();
                if(!exact.Transform(Transform.PlaneToPlane(plane,Plane.WorldXY)) || !exact.Transform(Transform.Scale(Point3d.Origin,toMm)))
                    throw new ArgumentException("Could not normalize the native profile curve.");
                nativeByRing.Add(coordinates,exact);
            }
            section.Rings = section.Rings.OrderByDescending(x => Math.Abs(Engine.SignedArea(x))).ToList();
            section.NativeLoops=section.Rings.Select(r=>nativeByRing[r]).ToList();
            if (Engine.Profile(section, new Options(), 1, Math.Max(.000001, tolerance * toMm)).Length != 1)
                throw new ArgumentException("Use one outer outline and optional interior holes.");
            return section;
        }
        public static void Write(Section section, string path)
        {
            using (var model = new File3dm())
            {
                model.Settings.ModelUnitSystem = UnitSystem.Millimeters;
                foreach (var ring in Engine.ProfileCurves(section,new Options(),1)) model.Objects.AddCurve(ring);
                if (!model.Write(path, 8)) throw new IOException("The profile could not be saved.");
            }
        }
    }

    public sealed class Options
    {
        public double WidthScale = 1, HeightScale = 1, Angle, X, Y;
        public string Anchor = "Source origin";
        public bool Mirror;
    }

    public static class Engine
    {
        public static PolylineCurve Closed(IEnumerable<Point3d> input)
        {
            var pts = input.ToList();
            pts.Add(pts[0]);
            return new PolylineCurve(pts);
        }
        public static List<Point3d> Points(Curve curve, double tolerance)
        {
            Polyline p;
            if (!curve.TryGetPolyline(out p))
            {
                var poly = curve.ToPolyline(tolerance, .07, 0, 0);
                if (poly == null || !poly.TryGetPolyline(out p))
                    throw new ArgumentException("Could not sample this curve.");
            }
            var points = new List<Point3d>();
            foreach (var point in p)
                if (points.Count == 0 || points.Last().DistanceTo(point) > tolerance * .1)
                    points.Add(point);
            if (curve.IsClosed && points.Count > 1 && points[0].DistanceTo(points.Last()) < tolerance)
                points.RemoveAt(points.Count - 1);
            if (points.Count < (curve.IsClosed ? 3 : 2) || points.Count > 4000)
                throw new ArgumentException("Use a path or section with 2–4,000 usable stations.");
            return points;
        }
        public static double SignedArea(IList<Point3d> ring)
        {
            double area = 0;
            for (var i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i+1)%ring.Count];
                area += a.X*b.Y - a.Y*b.X;
            }
            return area * .5;
        }
        public static List<List<Point3d>> TransformSection(Section section, Options o, double units)
        {
            if (!(o.WidthScale > 0 && o.HeightScale > 0 && units > 0))
                throw new ArgumentException("Profile scales and unit conversion must be positive.");
            var bounds = new BoundingBox(section.Rings.SelectMany(r => r));
            double x = 0, y = 0;
            if (o.Anchor != "Source origin")
            {
                x = o.Anchor.EndsWith("left", StringComparison.OrdinalIgnoreCase) ? bounds.Min.X :
                    o.Anchor.EndsWith("right", StringComparison.OrdinalIgnoreCase) ? bounds.Max.X : bounds.Center.X;
                y = o.Anchor.StartsWith("Top", StringComparison.OrdinalIgnoreCase) ? bounds.Max.Y :
                    o.Anchor.StartsWith("Bottom", StringComparison.OrdinalIgnoreCase) ? bounds.Min.Y : bounds.Center.Y;
            }
            double a = RhinoMath.ToRadians(o.Angle), c = Math.Cos(a), s = Math.Sin(a);
            var rings = new List<List<Point3d>>();
            for(var i=0; i<section.Rings.Count; i++)
            {
                var ring = new List<Point3d>();
                foreach (var p in section.Rings[i])
                {
                    double u = (p.X - x)*o.WidthScale*(o.Mirror ? -1 : 1), v = (p.Y - y)*o.HeightScale;
                    ring.Add(new Point3d((u*c-v*s+o.X)*units, (u*s+v*c+o.Y)*units, 0));
                }
                if ((SignedArea(ring) > 0) != (i == 0)) ring.Reverse();
                rings.Add(ring);
            }
            return rings;
        }
        // Fit a circle only when the entire source ring is circular and the
        // designation identifies a round section. Never turn arbitrary polygons into circles.
        public static bool TryRoundRing(IList<Point3d> ring,out Point3d center,out double radius)
        {
            center=Point3d.Origin;radius=0;
            if(ring.Count<12) return false;
            var a=ring[0];
            var b=ring.OrderByDescending(p=>(p.X-a.X)*(p.X-a.X)+(p.Y-a.Y)*(p.Y-a.Y)).First();
            var c=ring.OrderByDescending(p=>Math.Abs((b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X))).First();
            double bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y;
            double det=2*(bx*cy-by*cx);
            if(Math.Abs(det)<1e-12) return false;
            double bb=bx*bx+by*by,cc=cx*cx+cy*cy;
            center=new Point3d(a.X+(bb*cy-cc*by)/det,a.Y+(bx*cc-cx*bb)/det,0);
            var mid=center;
            var distances=ring.Select(p=>Math.Sqrt((p.X-mid.X)*(p.X-mid.X)+(p.Y-mid.Y)*(p.Y-mid.Y))).ToArray();
            radius=distances.Average();
            double r=radius;
            return r>0 && distances.All(d=>Math.Abs(d-r)<=Math.Max(.00001,r*.00002)) &&
                Math.Abs(SignedArea(ring))>=.95*Math.PI*r*r;
        }
        static bool RoundDesignation(Section section)
        {
            string f=(section.Family??"").ToUpperInvariant(), n=(section.Name??"").ToUpperInvariant();
            return f.Contains("CHS") || f.Contains("PIPE") || f.Contains("CIRCLES") || f.Contains("HSS ROUND") ||
                n.StartsWith("DIA") || n.StartsWith("CHS") || n.StartsWith("PIP");
        }
        static Curve ExactRawLoop(string raw)
        {
            var tokens=raw.Split(';').Select(chunk=>chunk.Split(',').Select(v=>double.Parse(v,CultureInfo.InvariantCulture)).ToArray()).ToArray();
            var segments=new List<Curve>();
            Point3d first=Point3d.Unset,last=Point3d.Unset;
            foreach(var p in tokens)
            {
                Point3d start,end;
                Curve arc=null;
                if(p.Length==2) start=end=new Point3d(p[0],p[1],0);
                else if(p.Length==5)
                {
                    Func<double,Point3d> at=deg=>new Point3d(p[0]+p[2]*Math.Cos(deg*Math.PI/180),p[1]+p[2]*Math.Sin(deg*Math.PI/180),0);
                    start=at(p[3]);end=at(p[3]+p[4]);
                    if(Math.Abs(p[4])>=359.999999)
                    {
                        arc=new Circle(new Point3d(p[0],p[1],0),p[2]).ToNurbsCurve();
                        if(p[4]<0) arc.Reverse();
                        return arc;
                    }
                    arc=new ArcCurve(new Arc(start,at(p[3]+p[4]/2),end));
                }
                else throw new ArgumentException("Invalid section outline record.");
                if(!first.IsValid) first=start;
                if(last.IsValid && last.DistanceTo(start)>1e-7) segments.Add(new LineCurve(last,start));
                if(arc!=null) segments.Add(arc);
                last=end;
            }
            if(last.DistanceTo(first)>1e-7) segments.Add(new LineCurve(last,first));
            var joined=Curve.JoinCurves(segments,1e-5);
            if(joined==null || joined.Length!=1 || !joined[0].IsClosed)
                throw new ArgumentException("The section's native line/arc outline did not close.");
            return joined[0];
        }
        static bool LegacySteel(Section section)
        {
            string f=section.Family??"";
            return f.StartsWith("AISC ",StringComparison.OrdinalIgnoreCase) || f.StartsWith("AU-Steel-",StringComparison.OrdinalIgnoreCase) ||
                f.StartsWith("British ",StringComparison.OrdinalIgnoreCase) || f.StartsWith("German ",StringComparison.OrdinalIgnoreCase);
        }
        // Reconstruct well-sampled legacy fillets only when four or more adjacent
        // vertices fit one circle within source precision and the arc is smooth.
        static Curve RebuildLegacyFillets(IList<Point3d> ring)
        {
            if(ring.Count<5) return Closed(ring);
            int start=0;
            double longest=0;
            for(int i=0;i<ring.Count;i++)
            {
                double d=ring[i].DistanceTo(ring[(i+1)%ring.Count]);
                if(d>longest){longest=d;start=(i+1)%ring.Count;}
            }
            var p=Enumerable.Range(0,ring.Count+1).Select(i=>ring[(start+i)%ring.Count]).ToList();
            var segments=new List<Curve>();
            int k=0;
            while(k<p.Count-1)
            {
                int best=k+1;Arc bestArc=default(Arc);
                if(k+3<p.Count)
                {
                    var initial=new Arc(p[k],p[k+1],p[k+2]);
                    double d1=p[k].DistanceTo(p[k+1]), d2=p[k+1].DistanceTo(p[k+2]);
                    if(initial.IsValid && initial.AngleDegrees>=1 && initial.AngleDegrees<85 && d1>0 && d2/d1>=.4 && d2/d1<=2.5)
                    {
                        double r=initial.Radius;
                        double allowed=Math.Max(.0001,r*.00005);
                        double prev=d2;
                        for(int j=k+3;j<p.Count;j++)
                        {
                            double chord=p[j-1].DistanceTo(p[j]);
                            if(chord>prev*2.5 || chord<prev*.4) break;
                            prev=chord;
                            var fit=new Arc(p[k],p[(k+j)/2],p[j]);
                            if(!fit.IsValid || fit.AngleDegrees>181 || fit.AngleDegrees<6) break;
                            double chordLength=0;for(int z=k+1;z<=j;z++) chordLength+=p[z-1].DistanceTo(p[z]);
                            if(fit.Length>chordLength*1.04 || fit.Length<chordLength*.99999) break;
                            if(!Enumerable.Range(k,j-k+1).All(i=>Math.Abs(fit.Center.DistanceTo(p[i])-fit.Radius)<=Math.Max(.0001,fit.Radius*.00005))) break;
                            best=j;bestArc=fit;
                        }
                    }
                }
                if(best>k+1) segments.Add(new ArcCurve(bestArc));
                else segments.Add(new LineCurve(p[k],p[k+1]));
                k=best;
            }
            var joined=Curve.JoinCurves(segments,1e-5);
            return joined!=null && joined.Length==1 && joined[0].IsClosed ? joined[0] : Closed(ring);
        }
        static List<Curve> RawProfileCurves(Section section)
        {
            if(section.NativeLoops.Count==section.Rings.Count && section.NativeLoops.Count>0)
                return section.NativeLoops.Select(c=>c.DuplicateCurve()).ToList();
            var result=new List<Curve>();
            bool round=RoundDesignation(section);
            var fitted=new List<int>();
            for(int i=0;i<section.Rings.Count;i++)
            {
                Point3d center;double radius;
                if(round && TryRoundRing(section.Rings[i],out center,out radius))
                {
                    var c=new Circle(center,radius).ToNurbsCurve();
                    if(i>0) c.Reverse();
                    result.Add(c);
                }
                else if(section.RawLoops.Count==section.Rings.Count && section.RawLoops[i].Split(';').Any(v=>v.Split(',').Length==5))
                    result.Add(ExactRawLoop(section.RawLoops[i]));
                else if(LegacySteel(section)) { result.Add(RebuildLegacyFillets(section.Rings[i])); fitted.Add(i); }
                else result.Add(Closed(section.Rings[i]));
            }
            if(fitted.Count>0)
            {
                var check=Brep.CreatePlanarBreps(result,.0001);
                if(check==null || check.Length!=1)
                    foreach(int i in fitted) result[i]=Closed(section.Rings[i]);
            }
            return result;
        }
        static Curve[] Segments(Curve curve)
        {
            if(curve is PolyCurve)
            {
                var parts=curve.DuplicateSegments();
                if(parts!=null && parts.Length>0) return parts;
            }
            Polyline polyline;
            if(curve.TryGetPolyline(out polyline) && polyline.Count>2)
            {
                var lines=new List<Curve>();
                for(int i=1;i<polyline.Count;i++) if(polyline[i-1].DistanceTo(polyline[i])>1e-10)
                    lines.Add(new LineCurve(polyline[i-1],polyline[i]));
                if(lines.Count>0) return lines.ToArray();
            }
            return new[]{curve.DuplicateCurve()};
        }
        static Curve Xform(Curve curve,Transform transform)
        {
            // NURBS retain circular/elliptical arcs under affine transformations.
            // Retain lines as lines and split composite outlines to keep clean faces.
            var parts=Segments(curve);
            var changed=new List<Curve>();
            foreach(var part in parts)
            {
                Curve c=part.IsLinear(1e-8) ? (Curve)new LineCurve(part.PointAtStart,part.PointAtEnd) : part.ToNurbsCurve();
                if(!c.Transform(transform)) throw new ArgumentException("Could not transform the native section curve.");
                changed.Add(c);
            }
            if(changed.Count==1) return changed[0];
            var joined=Curve.JoinCurves(changed,1e-6);
            if(joined==null || joined.Length!=1) throw new ArgumentException("The transformed section is not continuous.");
            return joined[0];
        }
        public static List<Curve> ProfileCurves(Section section,Options o,double units)
        {
            if(!(o.WidthScale>0 && o.HeightScale>0 && units>0)) throw new ArgumentException("Profile scales must be positive.");
            var curves=RawProfileCurves(section);
            var bounds=BoundingBox.Empty;
            foreach(var c in curves) bounds.Union(c.GetBoundingBox(true));
            double x=0,y=0;
            if(o.Anchor!="Source origin")
            {
                x=o.Anchor.EndsWith("left",StringComparison.OrdinalIgnoreCase)?bounds.Min.X:o.Anchor.EndsWith("right",StringComparison.OrdinalIgnoreCase)?bounds.Max.X:bounds.Center.X;
                y=o.Anchor.StartsWith("Top",StringComparison.OrdinalIgnoreCase)?bounds.Max.Y:o.Anchor.StartsWith("Bottom",StringComparison.OrdinalIgnoreCase)?bounds.Min.Y:bounds.Center.Y;
            }
            double a=RhinoMath.ToRadians(o.Angle),cos=Math.Cos(a),sin=Math.Sin(a);
            double sx=o.WidthScale*(o.Mirror?-1:1)*units,sy=o.HeightScale*units;
            var t=Transform.Identity;
            t.M00=sx*cos;t.M01=-sy*sin;t.M10=sx*sin;t.M11=sy*cos;t.M22=units;
            t.M03=o.X*units-t.M00*x-t.M01*y;t.M13=o.Y*units-t.M10*x-t.M11*y;
            var result=curves.Select(c=>Xform(c,t)).ToList();
            for(int i=0;i<result.Count;i++)
            {
                var orient=result[i].ClosedCurveOrientation(Plane.WorldXY);
                if((orient==CurveOrientation.CounterClockwise)!=(i==0)) result[i].Reverse();
            }
            return result;
        }
        static Transform ProjectAlong(Vector3d along, Vector3d normal, Point3d joint, double denom)
        {
            var t=Transform.Identity;
            t.M00-=along.X*normal.X/denom;t.M01-=along.X*normal.Y/denom;t.M02-=along.X*normal.Z/denom;
            t.M10-=along.Y*normal.X/denom;t.M11-=along.Y*normal.Y/denom;t.M12-=along.Y*normal.Z/denom;
            t.M20-=along.Z*normal.X/denom;t.M21-=along.Z*normal.Y/denom;t.M22-=along.Z*normal.Z/denom;
            double d=(joint.X*normal.X+joint.Y*normal.Y+joint.Z*normal.Z)/denom;
            t.M03=along.X*d;t.M13=along.Y*d;t.M23=along.Z*d;
            return t;
        }
        public static Brep[] Profile(Section section, Options o, double units, double tol)
        {
            return Brep.CreatePlanarBreps(ProfileCurves(section,o,units),tol) ?? new Brep[0];
        }
        public static Plane Frame(Point3d p, Vector3d dir)
        {
            dir.Unitize();
            var x = Vector3d.CrossProduct(Math.Abs(dir.Z) > .999 ? Vector3d.YAxis : Vector3d.ZAxis, dir);
            x.Unitize();
            return new Plane(p, x, Vector3d.CrossProduct(dir,x));
        }
        public static Vector3d Direction(Point3d a, Point3d b, double tol)
        {
            var d = b-a;
            if (d.Length <= tol*.1 || !d.Unitize()) throw new ArgumentException("The path has a zero-length segment.");
            return d;
        }
        public static Brep Sweep(Section section, Curve path, Options o, double units, double tol)
        {
            return Sweep(section, Points(path, tol), path.IsClosed, o, units, tol);
        }
        public static Brep Sweep(Section section, IList<Point3d> path, bool closed, Options o, double units, double tol)
        {
            if (path.Count < (closed ? 3 : 2)) throw new ArgumentException("Choose a valid path.");
            var rings = TransformSection(section, o, units);
            int spans = closed ? path.Count : path.Count - 1;
            var dirs = new List<Vector3d>();
            for(var i=0; i<spans; i++) dirs.Add(Direction(path[i], path[(i+1)%path.Count], tol));
            var frame = Frame(path[0], dirs[0]);
            var first = rings.Select(r => r.Select(p => frame.PointAt(p.X,p.Y)).ToList()).ToList();
            var exactFirst=ProfileCurves(section,o,units).Select(c=>Xform(c,Transform.PlaneToPlane(Plane.WorldXY,frame))).ToList();
            if (spans == 1)
            {
                var face = Brep.CreatePlanarBreps(exactFirst, tol);
                if (face == null || face.Length != 1) throw new ArgumentException("The cross-section must define one planar region.");
                return Solid(face[0].Faces[0].CreateExtrusion(new LineCurve(path[0],path[1]), true));
            }
            var stations = new List<List<List<Point3d>>>();
            for (var i=0; i<path.Count; i++)
            {
                var incoming = dirs[(i+spans-1)%spans];
                var outgoing = dirs[i%spans];
                var normal = !closed && i==0 ? outgoing : !closed && i==path.Count-1 ? incoming : incoming + outgoing;
                if (!normal.Unitize()) throw new ArgumentException("A miter cannot reverse direction.");
                var along = i==0 ? outgoing : incoming;
                var denom = normal * along;
                if (Math.Abs(denom) < 1e-8) throw new ArgumentException("This turn cannot form a miter.");
                var source = i==0 ? first : stations[i-1];
                var joint = path[i];
                stations.Add(source.Select(r => r.Select(p => p+along*((joint-p)*normal/denom)).ToList()).ToList());
            }
            for (var i=0; i<spans; i++)
            for (var j=0; j<rings.Count; j++)
            for (var k=0; k<rings[j].Count; k++)
                if ((stations[(i+1)%stations.Count][j][k]-stations[i][j][k])*dirs[i] <= tol*.01)
                    throw new ArgumentException("The section is too wide for an inside corner on this path.");
            return exactFirst.Any(c=>!c.IsPolyline()) ? StitchCurves(exactFirst,path,dirs,closed,tol) : Stitch(stations, closed, tol);
        }
        static Brep StitchCurves(List<Curve> first,IList<Point3d> path,List<Vector3d> dirs,bool closed,double tol)
        {
            int spans=closed?path.Count:path.Count-1;
            var stations=new List<List<Curve[]>>();
            var source=first.Select(c=>Segments(c)).ToList();
            for(int i=0;i<path.Count;i++)
            {
                var incoming=dirs[(i+spans-1)%spans];var outgoing=dirs[i%spans];
                var normal=!closed&&i==0?outgoing:!closed&&i==path.Count-1?incoming:incoming+outgoing;
                if(!normal.Unitize()) throw new ArgumentException("A miter cannot reverse direction.");
                var along=i==0?outgoing:incoming;
                double denom=normal*along;
                if(Math.Abs(denom)<1e-8) throw new ArgumentException("This turn cannot form a miter.");
                var t=ProjectAlong(along,normal,path[i],denom);
                source=source.Select(r=>r.Select(c=>Xform(c,t)).ToArray()).ToList();
                stations.Add(source);
            }
            var outer=new List<Brep>();var inner=new List<Brep>();
            for(int i=0;i<spans;i++)
            {
                var start=stations[i];var end=stations[(i+1)%stations.Count];
                for(int j=0;j<start.Count;j++)
                for(int k=0;k<start[j].Length;k++)
                {
                    var a=start[j][k];var b=end[j][k]; Brep wall;
                    if(a.IsLinear(tol*.01)&&b.IsLinear(tol*.01))
                        wall=Brep.CreateFromCornerPoints(a.PointAtStart,a.PointAtEnd,b.PointAtEnd,b.PointAtStart,tol*.01);
                    else
                    {
                        var surface=NurbsSurface.CreateRuledSurface(a,b);
                        wall=surface==null?null:surface.ToBrep();
                    }
                    if(wall==null) throw new ArgumentException("Could not build a native curved section wall.");
                    (closed&&j>0?inner:outer).Add(wall);
                }
            }
            if(!closed)
            {
                foreach(var station in new[]{stations[0],stations[stations.Count-1]})
                {
                    var cap=Brep.CreatePlanarBreps(station.SelectMany(r=>r),tol);
                    if(cap==null || cap.Length!=1) throw new ArgumentException("Could not close the native section end.");
                    outer.Add(cap[0]);
                }
            }
            var joined=Brep.JoinBreps(outer,tol);
            if(joined==null || joined.Length!=1) throw new ArgumentException("The native curved walls did not join.");
            var solid=Solid(joined[0]);
            if(inner.Count>0)
            {
                var voids=Brep.JoinBreps(inner,tol);
                if(voids==null) throw new ArgumentException("Could not form curved cavities.");
                foreach(var cavity in voids){var shell=Solid(cavity);shell.Flip();solid.Append(shell);}
                solid=Solid(solid);
            }
            return solid;
        }
        static Brep Stitch(List<List<List<Point3d>>> stations, bool closed, double tol)
        {
            var outer = new List<Brep>();
            var inner = new List<Brep>();
            int spans = closed ? stations.Count : stations.Count-1;
            for(var i=0; i<spans; i++)
            {
                var start = stations[i]; var end = stations[(i+1)%stations.Count];
                for(var j=0;j<start.Count;j++)
                {
                    var walls = closed && j>0 ? inner : outer;
                    for(var k=0;k<start[j].Count;k++)
                    {
                        int n=(k+1)%start[j].Count;
                        var raw = new[] {start[j][k],start[j][n],end[j][n],end[j][k]};
                        var corners = new List<Point3d>();
                        foreach(var p in raw)
                            if (corners.All(q => p.DistanceTo(q)>tol*.01)) corners.Add(p);
                        if(corners.Count<3) continue;
                        var face = corners.Count==3
                            ? Brep.CreateFromCornerPoints(corners[0],corners[1],corners[2],tol*.01)
                            : Brep.CreateFromCornerPoints(corners[0],corners[1],corners[2],corners[3],tol*.01);
                        if(face==null) throw new ArgumentException("A section wall could not be built.");
                        walls.Add(face);
                    }
                }
            }
            if (!closed)
            {
                var a = Brep.CreatePlanarBreps(stations[0].Select(r => Closed(r)),tol);
                var b = Brep.CreatePlanarBreps(stations.Last().Select(r => Closed(r)),tol);
                if (a == null || b == null || a.Length != 1 || b.Length != 1)
                    throw new ArgumentException("The two end caps must be planar regions.");
                outer.Add(a[0]); outer.Add(b[0]);
            }
            var joined = Brep.JoinBreps(outer,tol);
            if (joined==null || joined.Length!=1) throw new ArgumentException("The sweep did not join into one solid.");
            var solid=Solid(joined[0]);
            if (inner.Count>0)
            {
                var voids=Brep.JoinBreps(inner,tol);
                if(voids==null) throw new ArgumentException("Could not form the enclosed cavities.");
                foreach(var cavity in voids)
                {
                    var shell=Solid(cavity);
                    shell.Flip();
                    solid.Append(shell);
                }
                solid=Solid(solid);
            }
            return solid;
        }
        public static Brep Solid(Brep b)
        {
            if (b==null || !b.IsValid || !b.IsSolid)
                throw new ArgumentException("This operation did not produce a valid closed Brep solid.");
            if(b.SolidOrientation==BrepSolidOrientation.Inward) b.Flip();
            return b;
        }
        public static Brep Revolve(Section section, Line axis, double angle, int segments, double units, double tol)
        {
            return Revolve(section,axis,angle,segments,units,tol,0);
        }
        // Axis clearance is a radial distance in the current Rhino model units,
        // measured from the nearest section boundary to the axis.
        public static Brep Revolve(Section section, Line axis, double angle, int segments, double units, double tol, double axisClearance)
        {
            if (!(Math.Abs(angle)>0 && Math.Abs(angle)<=360)) throw new ArgumentException("Use a nonzero sweep between -360 and 360 degrees.");
            if (double.IsNaN(axisClearance) || double.IsInfinity(axisClearance) || axisClearance<0)
                throw new ArgumentException("Axis clearance must be a finite nonnegative model-unit distance.");
            if (axisClearance>0 && axisClearance<=tol)
                throw new ArgumentException("Positive axis clearance must exceed the model absolute tolerance.");
            var direction=Direction(axis.From,axis.To,tol);
            var radial=Frame(axis.From,direction).XAxis;
            var curves=ProfileCurves(section,new Options(),units);
            var bounds=BoundingBox.Empty;
            foreach(var c in curves) bounds.Union(c.GetBoundingBox(true));
            var position=Transform.PlaneToPlane(Plane.WorldXY,new Plane(axis.From,radial,direction)) *
                Transform.Translation(axisClearance-bounds.Min.X,-bounds.Min.Y,0);
            var first=curves.Select(c=>Xform(c,position)).ToList();
            double radians=RhinoMath.ToRadians(Math.Abs(angle));
            var rotationDirection=angle<0 ? -direction : direction;
            var revolveAxis=new Line(axis.From,axis.From+rotationDirection*axis.Length);
            bool closed=Math.Abs(Math.Abs(angle)-360)<1e-8;
            var outer=new List<Brep>();var inner=new List<Brep>();
            for(int j=0;j<first.Count;j++)
            foreach(var c in Segments(first[j]))
            {
                if(c.IsLinear(tol*.01) && axis.DistanceTo(c.PointAtStart,false)<=tol*.01 && axis.DistanceTo(c.PointAtEnd,false)<=tol*.01) continue;
                var surface=RevSurface.Create(c,revolveAxis,0,radians);
                var b=surface==null?null:Brep.CreateFromRevSurface(surface,false,false);
                if(b==null) throw new ArgumentException("Could not construct a native revolve surface."+(axisClearance==0 ? " If the profile touches the axis, enter a positive clearance greater than the model absolute tolerance." : ""));
                (closed&&j>0?inner:outer).Add(b);
            }
            if(!closed)
            {
                var last=first.Select(c=>Xform(c,Transform.Rotation(radians,rotationDirection,axis.From))).ToList();
                foreach(var ringSet in new[]{first,last})
                {
                    var cap=Brep.CreatePlanarBreps(ringSet,tol);
                    if(cap==null||cap.Length!=1) throw new ArgumentException("Could not cap the native revolution."+(axisClearance==0 ? " If the profile touches the axis, enter a positive clearance greater than the model absolute tolerance." : ""));
                    outer.Add(cap[0]);
                }
            }
            var joined=Brep.JoinBreps(outer,tol);
            if(joined==null || joined.Length==0) throw new ArgumentException("The native revolution did not join."+(axisClearance==0 ? " If the profile touches the axis, enter a positive clearance greater than the model absolute tolerance." : ""));
            if (axisClearance==0 && joined.Any(b=>b==null || !b.IsValid || !b.IsSolid))
                throw new ArgumentException("The section touches the axis and did not form a closed solid. Enter a positive axis clearance greater than the model absolute tolerance.");
            var shells=joined.Select(b=>Solid(b)).OrderByDescending(b=>Quantities.Volume(b)).ToList();
            var solid=shells[0];
            // A profile may meet the axis at multiple separate edges (e.g. IPE).
            // A full revolution can then contain a disconnected, enclosed cavity shell.
            foreach(var shell in shells.Skip(1))
            {
                if(!closed || !shell.Vertices.Cast<BrepVertex>().All(v=>solid.IsPointInside(v.Location,tol,false)))
                    throw new ArgumentException("The native revolution produced disconnected solids."+(axisClearance==0 ? " If the profile touches the axis, enter a positive clearance greater than the model absolute tolerance." : ""));
                shell.Flip();solid.Append(shell);
            }
            solid=Solid(solid);
            if(inner.Count>0)
            {
                var voids=Brep.JoinBreps(inner,tol);
                if(voids==null) throw new ArgumentException("Could not form revolution cavities."+(axisClearance==0 ? " If the profile touches the axis, enter a positive clearance greater than the model absolute tolerance." : ""));
                foreach(var cavity in voids){var shell=Solid(cavity);shell.Flip();solid.Append(shell);}
                solid=Solid(solid);
            }
            return solid;
        }
    }
}


