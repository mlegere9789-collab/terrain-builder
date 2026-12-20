using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.City;

public class Scratch2Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch2Tests(ITestOutputHelper o) { _o = o; }

	[Fact]
	public void Rows()
	{
		SynthScene s = CityFixtures.BuildScene("rows", 5);
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 10, Classified = true });
		double cell = 0.8;
		GridSpec spec = new GridSpec(0, 0, cell, 190, 165);
		int[] cnt = new int[spec.Nx * spec.Ny];
		for (int i = 0; i < c.Count; i++) if (c.Class[i] == LasClass.Building) { int ix = spec.Index(spec.Col(c.X[i]), spec.Row(c.Y[i])); if (spec.In(spec.Col(c.X[i]), spec.Row(c.Y[i]))) cnt[ix]++; }
		var t0 = s.Truth[0];
		_o.WriteLine("house0 " + string.Join(" ", t0.Footprint.Outer.Select(p => p.ToString())));
		c.Bounds(out double x0, out double y0, out _, out double x1, out double y1, out _);
		GridSpec sp2 = GridSpec.Cover(x0, y0, x1, y1, 0.8);
		GroundModel gm = GroundModel.Build(c, sp2, i => c.Class[i] == LasClass.Ground);
		BlockFinder.Find(c, sp2, gm, i => c.Class[i] == LasClass.Building, new BlockFinderOptions { Cell = 0.8 });
		var sb = new System.Text.StringBuilder();

		for (int r = 40; r < 80; r++) { for (int cc = 20; cc < 100; cc++) sb.Append(cnt[spec.Index(cc, r)] > 0 ? '#' : '.'); sb.AppendLine(); }
		_o.WriteLine(sb.ToString());
	}

	[Fact]
	public void Reg()
	{
		double cell = 0.8;
		double ang = 23 * Math.PI / 180;
		Pt u = new Pt(Math.Cos(ang), Math.Sin(ang)); Pt v = new Pt(-u.Y, u.X);
		double L = 11, W = 8.5;
		Func<double, double, bool> inside = (x, y) => { double dx = x - 20, dy = y - 20; double a = dx * u.X + dy * u.Y, b = dx * v.X + dy * v.Y; return Math.Abs(a) <= L / 2 && Math.Abs(b) <= W / 2; };
		GridSpec spec = new GridSpec(0, 0, cell, 60, 60);
		List<int> cells = new List<int>();
		for (int r = 0; r < 60; r++) for (int c = 0; c < 60; c++) if (inside(spec.CenterX(c), spec.CenterY(r))) cells.Add(spec.Index(c, r));
		var polys = FootprintTracer.Trace(cells, spec);
		_o.WriteLine("polys " + polys.Count + " verts " + polys[0].Outer.Length + " area " + polys[0].Area);
		Pt[] s = Poly.RemoveCollinear(Poly.Simplify(polys[0].Outer, 0.75 * cell), 0.05 * cell);
		_o.WriteLine("simplified verts " + s.Length + " area " + Math.Abs(Poly.SignedArea(s)) + " simple " + Poly.IsSimple(s));
		double alpha = FootprintRegularizer.DominantAngle(polys[0].Outer.ToList()); _o.WriteLine("alpha " + alpha);
		Pt[] simp = Poly.RemoveCollinear(Poly.Simplify(polys[0].Outer, cell), 0.05 * cell); _o.WriteLine("simp " + simp.Length + " simple " + Poly.IsSimple(simp));
		Pt[] ax = FootprintRegularizer.Axis(simp, cell, 15, alpha); _o.WriteLine("axis " + (ax == null ? "null" : ax.Length + " simple " + Poly.IsSimple(ax) + " area ratio " + Math.Abs(Poly.SignedArea(ax)) / Math.Abs(Poly.SignedArea(simp))));
		Pt[] r2 = FootprintRegularizer.Regularize(polys[0].Outer, cell, 15, alpha, true);
		_o.WriteLine("regularized verts " + r2.Length + " area " + Math.Abs(Poly.SignedArea(r2)));
		foreach (var p in r2) _o.WriteLine(p.ToString());
	}
}
