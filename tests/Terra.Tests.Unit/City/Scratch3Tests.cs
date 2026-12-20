using System;
using System.Linq;
using Terra.City;
using Xunit;
using Xunit.Abstractions;
namespace Terra.Tests.City;
public class Scratch3Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch3Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void ShedDebug()
	{
		SynthScene s = CityFixtures.BuildScene("detached", 5, 0.02, 0.01);
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 10, Classified = false, GroundOnly = true });
		var opt = new Terra.Core.CityOptions();
		double cell = CityClassifier.AutoCell(c, 0);
		var rep = CityClassifier.Run(c, opt, cell);
		var shed = s.Truth.First(t => t.Name == "shed-a");
		shed.Footprint.Bounds(out double x0, out double y0, out double x1, out double y1);
		var counts = new int[256];
		for (int i = 0; i < c.Count; i++) if (c.X[i] >= x0 - 1 && c.X[i] <= x1 + 1 && c.Y[i] >= y0 - 1 && c.Y[i] <= y1 + 1) counts[c.Class[i]]++;
		_o.WriteLine("around shed: " + string.Join(" ", Enumerable.Range(0, 256).Where(k => counts[k] > 0).Select(k => k + ":" + counts[k])));
		SynthScene sv = CityFixtures.BuildScene("village", 5, 0.02, 0.01);
		CityCloud cv = CityFixtures.ToCloud(sv, new SynthOptions { Density = 10, Classified = false, GroundOnly = true });
		CityClassifier.DebugNotes = true;
		var repv = CityClassifier.Run(cv, opt, CityClassifier.AutoCell(cv, 0));
		foreach (var n in repv.Notes) _o.WriteLine("N " + n);
		var wall = sv.Truth.First(t => t.Name == "wall-a");
		var cnt2 = new int[256];
		for (int i = 0; i < cv.Count; i++) if (Poly.DistToSegment(new Pt(cv.X[i], cv.Y[i]), wall.Line[0], wall.Line[1]) < 0.6) cnt2[cv.Class[i]]++;
		_o.WriteLine("around wall: " + string.Join(" ", Enumerable.Range(0, 256).Where(k => cnt2[k] > 0).Select(k => k + ":" + cnt2[k])));
		var bridge = CityFixtures.BuildScene("canal", 5, 0.02, 0.01);
		CityCloud c2 = CityFixtures.ToCloud(bridge, new SynthOptions { Density = 10, Classified = false, GroundOnly = true });
		var r2 = CityBuilder.Build(new CityRequest { Cloud = c2, Options = opt });
		var b = r2.Model.Objects.First(o => o.Footprint.Area > 200 && o.Footprint.Area < 400 && o.Roof.Type == RoofType.Flat);
		OrientedRect rect = Poly.MinAreaRect(b.Footprint.Outer);
		_o.WriteLine("deck candidate " + b.Id + " rect " + rect.Length + "x" + rect.Width + " planes " + b.Roof.Planes.Count + " slope " + b.Roof.Planes[0].SlopeDeg + " looks " + StructureFinder.LooksLikeBridge(b.Footprint, b.Roof, r2.Ground));
		Pt u = rect.U; Pt v = new Pt(-u.Y, u.X);
		foreach (var (name, p) in new[] { ("end1", new Pt(rect.Center.X + u.X * (rect.Length / 2 + 2), rect.Center.Y + u.Y * (rect.Length / 2 + 2))), ("end2", new Pt(rect.Center.X - u.X * (rect.Length / 2 + 2), rect.Center.Y - u.Y * (rect.Length / 2 + 2))), ("side1", new Pt(rect.Center.X + v.X * (rect.Width / 2 + 2), rect.Center.Y + v.Y * (rect.Width / 2 + 2))), ("side2", new Pt(rect.Center.X - v.X * (rect.Width / 2 + 2), rect.Center.Y - v.Y * (rect.Width / 2 + 2))), ("centre", rect.Center) })
			_o.WriteLine(name + " roof-ground " + (b.Roof.ZAt(p.X, p.Y) - r2.Ground.ZAt(p.X, p.Y)));
	}
}
public class Scratch4Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch4Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void WriteAll()
	{
		var p = CityFixtures.Places.First(q => q.Id == "us-austin");
		CityCloud c = CityFixtures.PlaceCloud(p, out SynthScene s);
		PointSet_ ps = null; _ = ps;
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new Terra.Core.CityOptions(), Name = "export-test", Credit = "synthetic" });
		r.Model.Crs = p.Crs; r.Model.HorizontalToMetre = p.UnitToMetre; r.Model.VerticalToMetre = p.UnitToMetre; r.Model.OriginX = p.OriginE * p.UnitToMetre; r.Model.OriginY = p.OriginN * p.UnitToMetre;
		string dir = "/tmp/cityout"; System.IO.Directory.CreateDirectory(dir);
		foreach (string f in CityExporter.Formats)
		{
			var files = CityExporter.Write(r.Model, f, System.IO.Path.Combine(dir, "city" + CityExporter.Extension(f)));
			_o.WriteLine(f + " -> " + string.Join(",", files.Select(System.IO.Path.GetFileName)) + " " + files.Sum(x => new System.IO.FileInfo(x).Length) + " bytes");
		}
		System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "city.json"), CityModelIo.ToJson(r.Model));
	}
}
class PointSet_ {}
public class Scratch5Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch5Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void Autzen()
	{
		string path = "/home/user/agents/city/tests/data/autzen_trim.las";
		using var f = Terra.IO.PointCloudFile.Open(path);
		_o.WriteLine("crs [" + f.Crs + "] vertical [" + f.Vertical + "] basis " + f.CrsBasis + " pts " + f.PointCount + " class " + f.HasClassification);
		var prov = new FilePointProvider(new[] { path });
		var batch = prov.Fetch(new CityArea(-1e12, -1e12, 1e12, 1e12, ""), null, System.Threading.CancellationToken.None);
		_o.WriteLine("batch crs [" + batch.Crs.Substring(0, Math.Min(60, batch.Crs.Length)) + "] class " + batch.Classified);
		var msgs = new System.Collections.Generic.List<Terra.Core.Msg>();
		var cloud = CityPreflight.ToCloud(batch.Points, batch.Crs, batch.VerticalCrs, msgs);
		foreach (var m in msgs) _o.WriteLine(m.ToString());
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var r = CityBuilder.Build(new CityRequest { Cloud = cloud, Options = new Terra.Core.CityOptions() });
		_o.WriteLine("ms " + sw.ElapsedMilliseconds + " classes " + r.Classes + " cell " + r.Report.CellSize + " dens " + r.Report.PointsPerM2);
		foreach (var o in r.Model.Objects) _o.WriteLine(o.Id + " " + o.Kind + " area " + o.Area.ToString("F0") + " h " + o.Height.ToString("F1") + " roof " + o.Roof.Type + " cov " + o.Roof.Coverage.ToString("F2") + " pts " + o.PointCount);
		foreach (var m in r.Messages) _o.WriteLine(m.ToString());
	}
}
public class Scratch6Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch6Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void ShedFootprint()
	{
		var s = CityTestData.Scene("detached");
		var c = CityTestData.Cloud("detached", false);
		var r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new Terra.Core.CityOptions() });
		var t = s.Truth.First(q => q.Name == "shed-b");
		_o.WriteLine("truth " + string.Join(" ", t.Footprint.Outer.Select(p => p.ToString())));
		t.Footprint.Bounds(out double x0, out double y0, out double x1, out double y1);
		var o = r.Model.Objects.First(q => q.Kind == CityKind.Shed && q.Footprint.Contains((x0 + x1) / 2, (y0 + y1) / 2));
		_o.WriteLine("found area " + o.Footprint.Area + " verts " + o.Footprint.Outer.Length + " : " + string.Join(" ", o.Footprint.Outer.Select(p => p.ToString())));
		var cnt = new int[256];
		for (int i = 0; i < c.Count; i++) if (c.X[i] >= x0 - 1.5 && c.X[i] <= x1 + 1.5 && c.Y[i] >= y0 - 1.5 && c.Y[i] <= y1 + 1.5) cnt[c.Class[i]]++;
		_o.WriteLine("classes " + string.Join(" ", Enumerable.Range(0, 256).Where(k => cnt[k] > 0).Select(k => k + ":" + cnt[k])));
		double minx = 1e9, maxx = -1e9; int n6 = 0;
		for (int i = 0; i < c.Count; i++) if (c.Class[i] == 6 && c.X[i] >= x0 - 1.5 && c.X[i] <= x1 + 1.5 && c.Y[i] >= y0 - 1.5 && c.Y[i] <= y1 + 1.5) { n6++; minx = Math.Min(minx, c.X[i]); maxx = Math.Max(maxx, c.X[i]); }
		_o.WriteLine("class6 n " + n6 + " x range " + minx + " .. " + maxx + " truth x " + x0 + " .. " + x1);
	}
}
public class Scratch7Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch7Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void Dup()
	{
		var r = CityMatrixTests.Get("ch-bern").Result.Model;
		foreach (var o in r.Objects)
		{
			var it = new ExportItem(o);
			var faces = it.Faces();
			var seen = new System.Collections.Generic.Dictionary<(int,int), string>();
			foreach (var f in faces)
				foreach (var ring in f.Rings)
					for (int i = 0; i < ring.Length; i++) { var e = (ring[i], ring[(i+1)%ring.Length]); string tag = f.Surface + ":" + f.Id; if (seen.ContainsKey(e)) _o.WriteLine(o.Id + " " + o.Roof.Type + " dup edge " + e + " in " + seen[e] + " and " + tag + " ringlens " + string.Join(",", f.Rings.Select(q => q.Length))); else seen[e] = tag; }
		}
	}
}
public class Scratch8Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch8Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void Eugene()
	{
		var r = CityMatrixTests.Get("us-eugene");
		foreach (var id2 in new[] { "ke-nairobi", "cl-valparaiso", "no-oslo" }) { var rr = CityMatrixTests.Get(id2); foreach (var m in rr.Eval.Matches.Where(q => q.Truth.Kind == CityKind.Shed)) _o.WriteLine("SHED " + id2 + " " + m.Truth.Name + " truth area " + m.Truth.Footprint.Area.ToString("F1") + " found " + (m.Found == null ? "none" : m.Found.Footprint.Area.ToString("F1") + " verts " + m.Found.Footprint.Outer.Length + " pts " + m.Found.PointCount) + " iou " + m.Iou.ToString("F2")); }
		foreach (var m in r.Eval.Matches) _o.WriteLine(m.Truth.Name + " " + m.Truth.Kind + " -> " + (m.Found == null ? "MISSING" : m.Found.Id + " " + m.Found.Kind + " iou " + m.Iou.ToString("F2")));
		foreach (var e in r.Eval.Extra) _o.WriteLine("EXTRA " + e.Id + " " + e.Kind + " " + e.Area + " at " + e.Footprint.Centroid);
		foreach (var m in r.Result.Messages) _o.WriteLine(m.ToString());
		foreach (var o in CityMatrixTests.Get("ch-bern").Result.Model.Objects)
		{
			var it = new ExportItem(o); var faces = it.Faces();
			var edges = new System.Collections.Generic.Dictionary<(int,int), string>();
			foreach (var f in faces) foreach (var ring in f.Rings) for (int i = 0; i < ring.Length; i++) edges[(ring[i], ring[(i+1)%ring.Length])] = f.Surface + ":" + f.Id + " ring" + ring.Length;
			foreach (var e in edges) if (!edges.ContainsKey((e.Key.Item2, e.Key.Item1))) _o.WriteLine(o.Id + " " + o.Roof.Type + " unmatched " + e.Key + " in " + e.Value + " mesh closed " + it.Mesh.IsClosedManifold(out var why) + " " + why);
		}
		foreach (var id in new[] { "fr-paris", "ch-bern", "us-eugene" }) { var json = CityJsonWriter.ToCityJson(CityMatrixTests.Get(id).Result.Model); _o.WriteLine(id + " cityjson check: " + ExportChecks.CityJson(json)); }
	}
}
public class Scratch9Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch9Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void BankA()
	{
		var p = CityFixtures.Places.First(q => q.Id == "us-eugene");
		var c = CityFixtures.PlaceCloud(p, out SynthScene s);
		var t = s.Truth.First(q => q.Name == "bank-a");
		t.Footprint.Bounds(out double x0, out double y0, out double x1, out double y1);
		var opt = new Terra.Core.CityOptions();
		var rep = CityClassifier.Run(c, opt, CityClassifier.AutoCell(c, 0));
		var cnt = new int[256];
		for (int i = 0; i < c.Count; i++) if (c.X[i] >= x0 && c.X[i] <= x1 && c.Y[i] >= y0 && c.Y[i] <= y1) cnt[c.Class[i]]++;
		_o.WriteLine("mode " + rep.Mode + " around bank-a: " + string.Join(" ", Enumerable.Range(0, 256).Where(k => cnt[k] > 0).Select(k => k + ":" + cnt[k])) + " bbox " + x0 + "," + y0 + " " + x1 + "," + y1 + " roof top " + t.TopZ + " ground " + s.Ground((x0 + x1) / 2, (y0 + y1) / 2));
	}
}
