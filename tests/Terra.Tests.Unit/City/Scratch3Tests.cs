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
