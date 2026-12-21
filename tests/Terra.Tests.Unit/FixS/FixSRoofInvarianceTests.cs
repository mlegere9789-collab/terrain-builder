using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>
/// QC-11 M-1: the same building gave a gable roof (LOD 2) or a flat block labelled "cross or curved roof" (LOD 1) depending only on where it stood: a 0.1 m shift of the whole cloud flipped it, because the grids
/// of the roof fitter were anchored at the coordinates of the data and a facet of wall returns survived for some alignments. The cloud here is the audit's: a 24 x 16 m building, ground 2 points per square metre with
/// 2 cm of noise, roof 8 per square metre, 1,200 wall returns, three trees and 20 noise points; only the position changes, 50 random shifts (and 20 for each other form).
/// </summary>
[Collection("CitySerial")]
public sealed class FixSRoofInvarianceTests
{
	private sealed record Outcome(RoofType Type, int Lod, double Ridge, double Eave, double Area, string Note, string Facets);

	/// <summary>One scene in metres of its own frame, placed at (ox, oy) of a metric CRS. Identical for every placement apart from the translation.</summary>
	private static PointSet Scene(string roof, double rotDeg, double ox, double oy)
	{
		var rng = new Random(777);
		Func<double> u01 = () => rng.NextDouble();
		Func<double> gauss = () => Math.Sqrt(-2.0 * Math.Log(1.0 - u01())) * Math.Cos(2.0 * Math.PI * u01());
		const double half = 80.0;
		double h0 = 50.0;
		Func<double, double, double> ground = (dx, dy) => h0 + 0.04 * dx + 0.025 * dy + 1.5 * Math.Sin(dx / 12.0) * Math.Cos(dy / 17.0);
		double ang = rotDeg * Math.PI / 180.0, ca = Math.Cos(ang), sa = Math.Sin(ang);
		double bcx = 12.0, bcy = -8.0, bl = 24.0, bw = 16.0;
		Func<double, double, double, bool> inb = (x, y, m) =>
		{
			double u = (x - bcx) * ca + (y - bcy) * sa, w = -(x - bcx) * sa + (y - bcy) * ca;
			return Math.Abs(u) <= bl / 2 + m && Math.Abs(w) <= bw / 2 + m;
		};
		var trees = new[] { (-40.0, 30.0), (-30.0, -45.0), (45.0, 40.0) };
		var ps = new PointSet();
		int nGround = (int)((2 * half) * (2 * half) * 2.0);
		for (int i = 0; i < nGround; i++)
		{
			double dx = (u01() * 2 - 1) * half, dy = (u01() * 2 - 1) * half;
			if (inb(dx, dy, 0.3) || trees.Any(t => (dx - t.Item1) * (dx - t.Item1) + (dy - t.Item2) * (dy - t.Item2) <= 9.0)) { continue; }
			ps.Add(ox + dx, oy + dy, ground(dx, dy) + 0.02 * gauss(), 2, 1, 1, 0);
		}
		double hg = ground(bcx, bcy), eave = hg + 8.0, ridge = eave + (roof == "gable" ? 3.0 : 0.0);
		int nr = (int)(bl * bw * 8);
		for (int i = 0; i < nr; i++)
		{
			double u = (u01() - 0.5) * bl, w = (u01() - 0.5) * bw;
			double rx = bcx + u * ca - w * sa, ry = bcy + u * sa + w * ca;
			double rz = ridge - Math.Abs(w) / (bw / 2) * (ridge - eave) + 0.02 * gauss();
			ps.Add(ox + rx, oy + ry, rz, 6, 1, 1, 0);
		}
		for (int i = 0; i < 1200; i++)
		{
			int side = rng.Next(0, 4);
			double t = u01() - 0.5, hh = u01();
			double uu = side < 2 ? (side * 2 - 1) * bl / 2 : t * bl, ww = side < 2 ? t * bw : ((side - 2) * 2 - 1) * bw / 2;
			double wx = bcx + uu * ca - ww * sa, wy = bcy + uu * sa + ww * ca;
			double g = ground(wx, wy);
			ps.Add(ox + wx, oy + wy, g + hh * (eave - g), 6, 1, 1, 0);
		}
		foreach (var tr in trees)
		{
			for (int i = 0; i < 400; i++)
			{
				double r = Math.Sqrt(u01()) * 3.0, a = u01() * 2 * Math.PI;
				double px = tr.Item1 + r * Math.Cos(a), py = tr.Item2 + r * Math.Sin(a);
				ps.Add(ox + px, oy + py, ground(px, py) + 8.0 * (1 - r / 3.0) + 1.0, 5, 1, 1, 0);
			}
		}
		for (int i = 0; i < 20; i++)
		{
			ps.Add(ox + (u01() * 2 - 1) * half, oy + (u01() * 2 - 1) * half, h0 + 60 + u01() * 30, 7, 1, 1, 0);
		}
		return ps;
	}

	private static Outcome Run(string roof, double rot, double ox, double oy)
	{
		PointSet ps = Scene(roof, rot, ox, oy);
		var messages = new List<Msg>();
		CityCloud c = CityPreflight.ToCloud(ps, "EPSG:32632", "", messages);
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions { Lod = CityLod.Lod2 } });
		CityObject o = r.Model.Objects.First(x => x.Kind == CityKind.Building);
		string facets = o.Attributes.TryGetValue("facets", out string f) ? f : "";
		return new Outcome(o.Roof.Type, o.Lod, o.TopZ - o.BaseZ, o.EaveHeight, o.Footprint.Area, string.Join("|", o.Warnings), facets);
	}

	public static IEnumerable<object[]> Forms()
	{
		yield return new object[] { "gable", 25.0, 50 };
		yield return new object[] { "flat", 25.0, 50 };
		yield return new object[] { "gable", 0.0, 20 };
		yield return new object[] { "gable", 45.0, 20 };
		yield return new object[] { "flat", 0.0, 20 };
	}

	[Theory]
	[MemberData(nameof(Forms))]
	public void TheSameBuildingGivesTheSameRoofAtEveryPlace(string roof, double rot, int shifts)
	{
		var rng = new Random(2026 + (int)rot + roof.Length);
		var all = new List<(double X, double Y, Outcome O)>();
		for (int i = 0; i < shifts; i++)
		{
			double ox = 500000.0 + rng.NextDouble() * 200.0, oy = 5500000.0 + rng.NextDouble() * 200.0;
			all.Add((ox, oy, Run(roof, rot, ox, oy)));
		}
		RoofType want = roof == "gable" ? RoofType.Gable : RoofType.Flat;
		var bad = all.Where(a => a.O.Type != want || a.O.Lod != 2).Select(a => $"shift ({a.X:F2},{a.Y:F2}): {a.O.Type} LOD {a.O.Lod}, height {a.O.Ridge:F2}, eave {a.O.Eave:F2}; {a.O.Note}").ToList();
		Assert.True(bad.Count == 0, bad.Count + " of " + shifts + " placements of the same " + roof + " roof (" + rot + " degrees) are not a " + want + " with LOD 2:\n" + string.Join("\n", bad.Take(12)));
		double spreadRidge = all.Max(a => a.O.Ridge) - all.Min(a => a.O.Ridge);
		double spreadEave = all.Max(a => a.O.Eave) - all.Min(a => a.O.Eave);
		Assert.True(spreadRidge < 0.05 && spreadEave < 0.05, $"the heights depend on the place: ridge spread {spreadRidge:F3} m, eave spread {spreadEave:F3} m");
		double drop = all[0].O.Ridge - all[0].O.Eave;
		Assert.InRange(drop, roof == "gable" ? 2.9 : -0.05, roof == "gable" ? 3.1 : 0.05);
		Assert.All(all, a => Assert.InRange(a.O.Area, 383.0, 385.5));
	}
}
