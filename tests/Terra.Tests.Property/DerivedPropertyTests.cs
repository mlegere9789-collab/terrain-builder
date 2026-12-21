using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.Property;

/// <summary>Properties of the derived products (contours, sections, spot heights, the coordinate grid), the gap fills and the colour ramps.</summary>
public class DerivedPropertyTests
{
	[Fact]
	public void RaisingTheSurfaceByWholeIntervals_RaisesEveryContourByThatAmount_AndMovesNoPoint()
	{
		Property.Cases(20, g =>
		{
			GeometryPropertyTests.Scene s = GeometryPropertyTests.RandomScene(g);
			double interval = g.Pick(new[] { 0.5, 1.0, 2.0 });
			int k = g.Int(1, 7);
			SurfaceResult a = MKit.Exact(MKit.Grid(s.Cols, s.Rows, s.Step, s.F)), b = MKit.Exact(MKit.Grid(s.Cols, s.Rows, s.Step, (p, q) => s.F(p, q) + k * interval));
			// (heights are dyadic-ish: 1/16 steps keep the raised surface exact in float32 for these magnitudes; the comparison below still allows float rounding)
			ContourSet ca = ContourBuilder.Build(a.Vertices, a.Triangles, interval, 5), cb = ContourBuilder.Build(b.Vertices, b.Triangles, interval, 5);
			Assert.Equal(ca.Count, cb.Count);
			var la = ca.Lines.OrderBy(l => l.Level).ThenBy(l => l.Points[0].x).ThenBy(l => l.Points[0].y).ToList();
			var lb = cb.Lines.OrderBy(l => l.Level).ThenBy(l => l.Points[0].x).ThenBy(l => l.Points[0].y).ToList();
			for (int i = 0; i < la.Count; i++)
			{
				Assert.InRange(Math.Abs(lb[i].Level - la[i].Level - k * interval), 0.0, 1e-6);
				Assert.Equal(la[i].Points.Count, lb[i].Points.Count);
				Assert.Equal(la[i].Closed, lb[i].Closed);
				for (int j = 0; j < la[i].Points.Count; j++)
				{
					Assert.InRange(Math.Abs(la[i].Points[j].x - lb[i].Points[j].x), 0.0, 1e-3);
					Assert.InRange(Math.Abs(la[i].Points[j].y - lb[i].Points[j].y), 0.0, 1e-3);
				}
			}
		});
	}

	[Fact]
	public void EveryContourPointLiesOnTheSurfaceAtItsLevel_ForAnySceneAndInterval()
	{
		Property.Cases(25, g =>
		{
			GeometryPropertyTests.Scene s = GeometryPropertyTests.RandomScene(g);
			SurfaceResult top = MKit.Exact(MKit.Grid(s.Cols, s.Rows, s.Step, s.F), g.Pick(new[] { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.BestFit }));
			double interval = g.Pick(new[] { 0.25, 0.5, 1.0, 3.0 });
			ContourSet set = ContourBuilder.Build(top.Vertices, top.Triangles, interval, 5);
			TerrainSampler sampler = new TerrainSampler(top.Vertices, top.Triangles);
			Assert.True(ContourBuilder.MaxDeviationFromSurface(set.Lines, sampler) < 1e-6, s.Name);
			Assert.All(set.Lines, l => Assert.InRange(Math.Abs(Math.Round(l.Level / interval) * interval - l.Level), 0.0, 1e-9));   // every level is a multiple of the interval
			double zmin = top.Vertices.Where((v, i) => i % 3 == 2).Min(), zmax = top.Vertices.Where((v, i) => i % 3 == 2).Max();
			Assert.All(set.Lines, l => Assert.InRange(l.Level, zmin, zmax));
		});
	}

	[Fact]
	public void ASectionAlongAnyLineOfAPlane_IsExactlyThePlane()
	{
		Property.Cases(40, g =>
		{
			int n = g.Int(8, 24);
			double step = g.Pick(new[] { 0.5, 1.0 }), a = g.Dyadic(-1, 1), b = g.Dyadic(-1, 1), z0 = g.Dyadic(50, 150);
			ArraySource src = MKit.Plane(n + 1, n + 1, step, a, b, z0);
			SurfaceResult top = MKit.Exact(src, g.Pick(new[] { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.Alternating }));
			double L = n * step, south = src.Info.Y(n);
			double x0 = g.Real(0.1, L - 0.1), y0 = g.Real(0.1, L - 0.1), x1 = g.Real(0.1, L - 0.1), y1 = g.Real(0.1, L - 0.1);
			if (Math.Abs(x1 - x0) + Math.Abs(y1 - y0) < 0.5) return;
			// the path is given in absolute coordinates (5e5 and 4.1e6 m): they are rounded to about a nanometre before the section sees them, so the expected values use the rounded ones
			double ax0 = MKit.X0 + x0, ay0 = south + y0, ax1 = MKit.X0 + x1, ay1 = south + y1;
			SectionResult sec = SectionBuilder.CutPlane(top.Vertices, top.Triangles, (ax0, ay0), (ax1, ay1));
			double len = Math.Sqrt((ax1 - ax0) * (ax1 - ax0) + (ay1 - ay0) * (ay1 - ay0));
			Assert.InRange(Math.Abs(sec.PathLength - len), 0.0, 1e-9);
			Assert.Single(sec.Runs);
			Assert.False(sec.HasGaps);
			double dz = a * (ax1 - ax0) + b * (ay1 - ay0);
			Assert.InRange(Math.Abs(sec.TotalAscent - Math.Max(0, dz)), 0.0, 1e-6);
			Assert.InRange(Math.Abs(sec.TotalDescent - Math.Max(0, -dz)), 0.0, 1e-6);
			for (int i = 0; i <= 8; i++)
			{
				double d = len * i / 8;
				double x = ax0 + (ax1 - ax0) * i / 8 - MKit.X0, y = ay0 + (ay1 - ay0) * i / 8 - south;
				double got = sec.ZAt(i == 8 ? sec.PathLength : d);
				Assert.InRange(Math.Abs(got - (z0 + a * x + b * y)), 0.0, 1e-6);
			}
		});
	}

	[Fact]
	public void SummitsOfARandomBumpyField_AreTheLocalMaxima_WithProminenceAtMostTheirHeightAboveTheLowest()
	{
		Property.Cases(30, g =>
		{
			int cols = g.Int(8, 20), rows = g.Int(8, 20);
			double[] z = new double[cols * rows];
			for (int i = 0; i < z.Length; i++) z[i] = g.Dyadic(0, 50);
			var summits = SpotHeightFinder.Summits(z, cols, rows);
			double lo = z.Min();
			foreach ((int node, double prominence) in summits)
			{
				int c = node % cols, r = node / cols;
				// every summit is a weak local maximum among its eight neighbours
				for (int dr = -1; dr <= 1; dr++)
				{
					for (int dc = -1; dc <= 1; dc++)
					{
						int cc = c + dc, rr = r + dr;
						if ((dr == 0 && dc == 0) || cc < 0 || rr < 0 || cc >= cols || rr >= rows) continue;
						Assert.True(z[rr * cols + cc] <= z[node] + 1e-12, "summit at " + c + "," + r + " has a higher neighbour");
					}
				}
				Assert.InRange(prominence, 0.0, z[node] - lo + 1e-9);
				Assert.True(prominence > 0.0);
			}
			Assert.Equal(z.Max(), z[summits.OrderByDescending(x => x.prominence).First().node]);   // the most prominent summit is a global maximum
			Assert.Equal(z.Max() - lo, summits.Max(x => x.prominence), 9);
		});
	}

	[Fact]
	public void GridIntervals_AreOneTwoFiveTenTimesAPowerOfTen_AndGridLinesAreWholeMultiples()
	{
		Property.Cases(60, g =>
		{
			double range = Math.Pow(10, g.Real(-2, 6)) * g.Real(1, 9.99), target = g.Int(2, 12);
			double interval = GridOverlay.NiceInterval(range, (int)target);
			double mantissa = interval / Math.Pow(10, Math.Floor(Math.Log10(interval) + 1e-9));
			Assert.Contains(Math.Round(mantissa, 6), new[] { 1.0, 2.0, 5.0, 10.0 });
			Assert.InRange(interval / (range / target), 4.0 / 7.0 - 1e-9, 1.5 + 1e-9);   // the thresholds 1.5 / 3.5 / 7.5 keep the choice between 4/7 (2 chosen for 3.5) and 3/2 of the ask
			double lo = g.Real(-5000, 5000), hi = lo + range;
			List<double> lines = GridOverlay.Multiples(lo, hi, interval);
			Assert.All(lines, v => { Assert.InRange(v, lo - 1e-6, hi + 1e-6); Assert.InRange(Math.Abs(v / interval - Math.Round(v / interval)), 0.0, 1e-6); });
			Assert.Equal(lines.Count, lines.Distinct().Count());
			if (lines.Count > 1) Assert.All(lines.Zip(lines.Skip(1), (p, q) => q - p), d => Assert.InRange(Math.Abs(d - interval), 0.0, 1e-6 * Math.Max(1, interval)));
		});
	}

	// ---- gap fills -------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void FillingGaps_NeverChangesAValidNode_FillsEveryHoleWithinTheGap_AndASecondFillDoesNothing()
	{
		Property.Cases(30, g =>
		{
			int w = g.Int(10, 24), h = g.Int(10, 24);
			double a = g.Dyadic(-0.5, 0.5), b = g.Dyadic(-0.5, 0.5);
			float nd = -9999f;
			float[] z = new float[w * h];
			for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) z[r * w + c] = (float)(100 + a * c + b * r);
			int holes = g.Int(1, 3);
			bool[] hole = new bool[w * h];
			for (int k = 0; k < holes; k++)
			{
				int c0 = g.Int(2, w - 5), r0 = g.Int(2, h - 5), cw = g.Int(1, 3), rh = g.Int(1, 3);
				for (int r = r0; r < Math.Min(h - 1, r0 + rh); r++) for (int c = c0; c < Math.Min(w - 1, c0 + cw); c++) hole[r * w + c] = true;
			}
			float[] original = (float[])z.Clone();
			for (int i = 0; i < z.Length; i++) if (hole[i]) z[i] = nd;
			NodataPolicy method = g.Pick(new[] { NodataPolicy.Idw, NodataPolicy.Tin, NodataPolicy.MinCurvature });
			(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, nd, method, new FillOptions(), 50, null);
			for (int i = 0; i < z.Length; i++)
			{
				if (!hole[i]) Assert.Equal(original[i], z[i]);          // a valid node is never touched
				else
				{
					Assert.True(filled[i], method + " left a hole node void");
					Assert.NotEqual(nd, z[i]);
					Assert.InRange(Math.Abs(z[i] - original[i]), 0.0, 1.0);   // the surface is a gentle plane: any sensible fill is within a metre of it
				}
			}
			Assert.Equal(hole.Count(x => x), rep.HoleNodes);
			Assert.Equal(rep.HoleNodes, rep.Filled);
			Assert.Equal(0, rep.Remaining);
			float[] again = (float[])z.Clone();
			(bool[] filled2, FillReport rep2) = GapFill.Fill(again, w, h, nd, method, new FillOptions(), 50, null);
			Assert.Equal(0, rep2.HoleNodes);
			Assert.DoesNotContain(true, filled2);
			Assert.Equal(z, again);
		});
	}

	// ---- colour ramps ----------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ARampColourIsAlwaysBetweenTheColoursOfItsTwoNeighbouringStops_AndIsContinuousAtEveryStop()
	{
		Property.Cases(40, g =>
		{
			int n = g.Int(2, 8);
			List<RampStop> stops = new List<RampStop>();
			double z = g.Real(-100, 100);
			for (int i = 0; i < n; i++)
			{
				z += g.Real(1, 50);
				stops.Add(new RampStop(z, new Rgb((byte)g.Int(0, 255), (byte)g.Int(0, 255), (byte)g.Int(0, 255))));
			}
			ColorRamp ramp = new ColorRamp("random", stops);
			for (int t = 0; t < 20; t++)
			{
				double q = g.Real(stops[0].Elevation - 10, stops[n - 1].Elevation + 10);
				Rgb c = ramp.At(q);
				int hi = stops.FindIndex(s => s.Elevation >= q);
				if (hi <= 0)
				{
					Assert.Equal(hi < 0 ? stops[n - 1].Color : stops[0].Color, c);
					continue;
				}
				Rgb lo = stops[hi - 1].Color, up = stops[hi].Color;
				Assert.InRange(c.R, Math.Min(lo.R, up.R), Math.Max(lo.R, up.R));
				Assert.InRange(c.G, Math.Min(lo.G, up.G), Math.Max(lo.G, up.G));
				Assert.InRange(c.B, Math.Min(lo.B, up.B), Math.Max(lo.B, up.B));
			}
			foreach (RampStop s in stops) Assert.Equal(s.Color, ramp.At(s.Elevation));
		});
	}
}
