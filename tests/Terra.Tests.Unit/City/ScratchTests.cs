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
