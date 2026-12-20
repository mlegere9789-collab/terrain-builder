using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.City;

public class ScratchTests
{
	private readonly ITestOutputHelper _o;
	public ScratchTests(ITestOutputHelper o) { _o = o; }

	[Theory]
	[InlineData("rows", true)]
	[InlineData("courtyard", true)]
	[InlineData("detached", true)]
	[InlineData("highrise", true)]
	[InlineData("mansard", true)]
	[InlineData("village", true)]
	[InlineData("hillside", true)]
	[InlineData("canal", true)]
	[InlineData("detached", false)]
	[InlineData("canal", false)]
	[InlineData("village", false)]
	public void Full(string style, bool classified)
	{
		CityClassifier.DebugNotes = true;
		SynthScene s = CityFixtures.BuildScene(style, 5, 0.02, 0.01);
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 10, Classified = classified, GroundOnly = !classified });
		var sw = System.Diagnostics.Stopwatch.StartNew();
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new Terra.Core.CityOptions() });
		_o.WriteLine($"{style} classified={classified} {sw.ElapsedMilliseconds} ms objects {r.Report.Objects} b{r.Report.Buildings} s{r.Report.Sheds} t{r.Report.Towers} w{r.Report.Walls} f{r.Report.Fences} br{r.Report.Bridges} class mode {r.Classes.Mode} lod1fb {r.Report.Lod1Fallbacks}");
		foreach (var m in CityEval.Compare(s, r.Model).Matches)
			_o.WriteLine($"{m.Truth.Name,-14} {m.Truth.Kind,-8} {m.Truth.Roof,-8} -> {(m.Found == null ? "MISSING" : m.Found.Id + " " + m.Found.Kind + " " + m.Found.Roof.Type)} iou {m.Iou:F3} top {m.TopError:F2} base {m.BaseError:F2}");
		foreach (var n in r.Classes.Notes) _o.WriteLine("NOTE " + n);
		foreach (var o in r.Model.Objects.Where(o => o.Warnings.Count > 0)) _o.WriteLine("WARN " + o.Id + " " + string.Join(";", o.Warnings) + " planes " + o.Roof.Planes.Count + " " + (o.Attributes.TryGetValue("facets", out var fct) ? fct : ""));
		foreach (var o in r.Model.Objects.Where(o => o.Kind == CityKind.Wall || o.Kind == CityKind.Fence)) _o.WriteLine("LINE " + o.Id + " " + o.Kind + " len " + o.Footprint.Outer[0].Dist(o.Footprint.Outer[1]) + " th " + o.Thickness + " " + string.Join(",", o.Attributes.Select(kv => kv.Key + "=" + kv.Value)) + " pts " + o.PointCount);
		foreach (var e in CityEval.Compare(s, r.Model).Extra) _o.WriteLine("EXTRA " + e.Id + " " + e.Kind + " area " + e.Area);
	}

	[Theory]
	[InlineData("rows")]
	[InlineData("courtyard")]
	[InlineData("detached")]
	[InlineData("highrise")]
	[InlineData("mansard")]
	public void Blocks(string style)
	{
		SynthScene s = CityFixtures.BuildScene(style, 5);
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 10, Classified = true });
		double cell = CityClassifier.AutoCell(c, 0);
		c.Bounds(out double x0, out double y0, out _, out double x1, out double y1, out _);
		GridSpec spec = GridSpec.Cover(x0, y0, x1, y1, cell);
		GroundModel gm = GroundModel.Build(c, spec, i => c.Class[i] == LasClass.Ground);
		var sw = System.Diagnostics.Stopwatch.StartNew();
		List<BuildingBlock> blocks = BlockFinder.Find(c, spec, gm, i => c.Class[i] == LasClass.Building, new BlockFinderOptions { Cell = cell });
		_o.WriteLine($"cell {cell} pts {c.Count} blocks {blocks.Count} in {sw.ElapsedMilliseconds} ms");
		foreach (TruthObject t in s.Truth.Where(t => t.Footprint != null))
		{
			double best = 0; BuildingBlock bb = null;
			foreach (var b in blocks) { double iou = Poly.RasterIou(t.Footprint, b.Footprint, 0.1); if (iou > best) { best = iou; bb = b; } }
			if (t.Name == "house-1") { _o.WriteLine("truth " + string.Join(" ", t.Footprint.Outer.Select(p => p.ToString()))); _o.WriteLine("got   " + string.Join(" ", bb.Footprint.Outer.Select(p => p.ToString()))); _o.WriteLine("cells " + string.Join(" ", bb.CellOutline.Outer.Select(p => p.ToString()))); }
			_o.WriteLine($"{t.Name,-14} {t.Kind,-8} truth area {t.Footprint.Area,7:F1} iou {best:F3} verts {bb?.Footprint.Outer.Length} area {bb?.Footprint.Area:F1} holes {bb?.Footprint.Holes.Count}");
		}
	}
}
