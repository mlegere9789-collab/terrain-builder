using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

internal sealed class Mesh
{
	public readonly List<double> Xyz = new List<double>();

	public readonly List<int> Tri = new List<int>();

	public int V(double x, double y, double z)
	{
		Xyz.Add(x);
		Xyz.Add(y);
		Xyz.Add(z);
		return Xyz.Count / 3 - 1;
	}

	public void Quad(double[] a, double[] b, double[] c, double[] d)
	{
		int i = V(a[0], a[1], a[2]);
		int j = V(b[0], b[1], b[2]);
		int k = V(c[0], c[1], c[2]);
		int l = V(d[0], d[1], d[2]);
		Tri.AddRange(new[] { i, j, k, i, k, l });
	}

	public double[] P
	{
		get
		{
			return Xyz.ToArray();
		}
	}

	public int[] T
	{
		get
		{
			return Tri.ToArray();
		}
	}

	/// <summary>A vertical wall from (x0,y0) to (x1,y1), height h, whose outward normal is to the right of the walking direction.</summary>
	public static Mesh Wall(double x0, double y0, double x1, double y1, double z0, double h)
	{
		Mesh m = new Mesh();
		m.Quad(new[] { x0, y0, z0 }, new[] { x1, y1, z0 }, new[] { x1, y1, z0 + h }, new[] { x0, y0, z0 + h });
		return m;
	}

	public static Mesh Floor(double w, double d, double z = 0.0)
	{
		Mesh m = new Mesh();
		m.Quad(new[] { 0.0, 0.0, z }, new[] { w, 0.0, z }, new[] { w, d, z }, new[] { 0.0, d, z });
		return m;
	}

	/// <summary>A closed box (walls, flat roof, floor) rotated by yaw degrees about the vertical axis.</summary>
	public static Mesh Box(double w, double d, double h, double yawDeg)
	{
		double c = Math.Cos(yawDeg * Math.PI / 180.0);
		double s = Math.Sin(yawDeg * Math.PI / 180.0);
		Func<double, double, double, double[]> p = (x, y, z) => new[] { x * c - y * s, x * s + y * c, z };
		Mesh m = new Mesh();
		m.Quad(p(0, 0, 0), p(w, 0, 0), p(w, 0, h), p(0, 0, h));
		m.Quad(p(w, 0, 0), p(w, d, 0), p(w, d, h), p(w, 0, h));
		m.Quad(p(w, d, 0), p(0, d, 0), p(0, d, h), p(w, d, h));
		m.Quad(p(0, d, 0), p(0, 0, 0), p(0, 0, h), p(0, d, h));
		m.Quad(p(0, 0, h), p(w, 0, h), p(w, d, h), p(0, d, h));
		m.Quad(p(0, d, 0), p(w, d, 0), p(w, 0, 0), p(0, 0, 0));
		return m;
	}
}

public class SurfaceAnalysisTests
{
	[Theory]
	[InlineData(1.0, SurfaceOrientation.Floor)]
	[InlineData(0.99, SurfaceOrientation.Floor)]
	[InlineData(0.9, SurfaceOrientation.Slope)]
	[InlineData(0.5, SurfaceOrientation.Slope)]
	[InlineData(0.2, SurfaceOrientation.Wall)]
	[InlineData(0.0, SurfaceOrientation.Wall)]
	[InlineData(-0.2, SurfaceOrientation.Wall)]
	[InlineData(-0.5, SurfaceOrientation.Ceiling)]
	[InlineData(-1.0, SurfaceOrientation.Ceiling)]
	public void ClassifyByNormal(double nz, SurfaceOrientation expected)
	{
		Assert.Equal(expected, SurfaceAnalysis.Classify(nz));
	}

	[Fact]
	public void FloorWallAndRoofAreRecognised()
	{
		Assert.Equal(SurfaceOrientation.Floor, SurfaceAnalysis.From(Mesh.Floor(10, 5).P, Mesh.Floor(10, 5).T).Orientation);
		Mesh w = Mesh.Wall(0, 0, 10, 0, 0, 3);
		SurfaceAnalysis a = SurfaceAnalysis.From(w.P, w.T);
		Assert.Equal(SurfaceOrientation.Wall, a.Orientation);
		Assert.Equal(SurfaceUse.Wall, a.SuggestedUse);
		Assert.Equal(30.0, a.Area, 9);
		// eaves at y = 0 (height 3), ridge at y = 3 (height 5); walking along the eaves then up the slope gives an upward normal
		Mesh up = new Mesh();
		up.Quad(new[] { 0.0, 0.0, 3.0 }, new[] { 10.0, 0.0, 3.0 }, new[] { 10.0, 3.0, 5.0 }, new[] { 0.0, 3.0, 5.0 });
		SurfaceAnalysis ra = SurfaceAnalysis.From(up.P, up.T);
		Assert.True(ra.MeanNormal.Z > 0, "faces up");
		Assert.Equal(SurfaceOrientation.Slope, ra.Orientation);
		Assert.Equal(SurfaceUse.Roof, ra.SuggestedUse);
	}

	[Fact]
	public void ABoxIsMixedWithItsWallYaw()
	{
		foreach (double yaw in new[] { 0.0, 20.0, -35.0, 44.0 })
		{
			Mesh b = Mesh.Box(8, 5, 6, yaw);
			SurfaceAnalysis a = SurfaceAnalysis.From(b.P, b.T);
			Assert.Equal(SurfaceOrientation.Mixed, a.Orientation);
			Assert.Equal(yaw, a.DominantYawDeg, 6);
			Assert.Equal(2 * (8 * 5 + 8 * 6 + 5 * 6), a.Area, 8);
		}
	}

	[Fact]
	public void DegenerateAndInvalidTrianglesAreSkippedAndCounted()
	{
		Mesh m = Mesh.Wall(0, 0, 4, 0, 0, 2);
		m.Xyz.AddRange(new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 });
		m.Xyz.AddRange(new[] { double.NaN, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0, 0.0 });
		int a = m.Xyz.Count / 3 - 6;
		m.Tri.AddRange(new[] { a, a + 1, a + 2 });
		m.Tri.AddRange(new[] { a + 3, a + 4, a + 5 });
		m.Tri.AddRange(new[] { 0, 1, 9999 });
		SurfaceAnalysis s = SurfaceAnalysis.From(m.P, m.T);
		Assert.Equal(2, s.Triangles);
		Assert.Equal(3, s.Skipped);
		Assert.Equal(8.0, s.Area, 9);
		Assert.Equal(0, SurfaceAnalysis.From(new double[0], new int[0]).Triangles);
		Assert.Throws<ArgumentNullException>(() => SurfaceAnalysis.From(null, new int[0]));
	}

	[Fact]
	public void BoundsAndCentroid()
	{
		Mesh w = Mesh.Wall(2, 3, 12, 3, 1, 4);
		SurfaceAnalysis a = SurfaceAnalysis.From(w.P, w.T);
		Assert.Equal(2.0, a.Min.X, 9);
		Assert.Equal(12.0, a.Max.X, 9);
		Assert.Equal(1.0, a.Min.Z, 9);
		Assert.Equal(5.0, a.Max.Z, 9);
		Assert.Equal(7.0, a.Centroid.X, 6);
		Assert.Equal(3.0, a.Centroid.Y, 6);
		Assert.Equal(3.0, a.Centroid.Z, 6);
	}

	[Fact]
	public void LayerNamesGuessTheKindOfSurface()
	{
		Assert.Equal(SurfaceUse.Roof, MaterialSearch.UseFromName("Roof"));
		Assert.Equal(SurfaceUse.Roof, MaterialSearch.UseFromName("Toitures nord"));
		Assert.Equal(SurfaceUse.Wall, MaterialSearch.UseFromName("Murs"));
		Assert.Equal(SurfaceUse.Wall, MaterialSearch.UseFromName("facade_sud"));
		Assert.Equal(SurfaceUse.Water, MaterialSearch.UseFromName("Lake"));
		Assert.Equal(SurfaceUse.Water, MaterialSearch.UseFromName("Eau"));
		Assert.Equal(SurfaceUse.Glass, MaterialSearch.UseFromName("Windows"));
		Assert.Equal(SurfaceUse.Ground, MaterialSearch.UseFromName("Terrain mesh"));
		Assert.Equal(SurfaceUse.None, MaterialSearch.UseFromName("Layer 01"));
		Assert.Equal(SurfaceUse.None, MaterialSearch.UseFromName(null));
		Assert.Equal(SurfaceUse.None, MaterialSearch.UseFromName("roofing contractor"));
	}
}

public class UvPlannerTests
{
	private static MappingPlan PlanFor(Mesh m, string id, double upm, MaterialStyle st = null, string key = "")
	{
		SurfaceAnalysis a = SurfaceAnalysis.From(m.P, m.T);
		return UvPlanner.Plan(a, MaterialLibrary.Get(id), upm, st ?? new MaterialStyle { VaryPerObject = false }, key);
	}

	private static double[] UvOf(MappingPlan p, double x, double y, double z)
	{
		double u, v;
		p.Uv(x, y, z, 0, 0, 1, out u, out v);
		return new[] { u, v };
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(1000.0)]
	[InlineData(100.0)]
	[InlineData(3.280839895)]
	[InlineData(39.37007874)]
	public void ABrickWallHasRealBricksInAnyModelUnit(double unitsPerMetre)
	{
		// a 10 m by 3 m wall, built in the model's unit
		Mesh w = Mesh.Wall(0, 0, 10 * unitsPerMetre, 0, 0, 3 * unitsPerMetre);
		MappingPlan p = PlanFor(w, "brick-red", unitsPerMetre);
		Assert.Equal(MappingKind.Planar, p.Kind);
		double[] end = UvOf(p, 10 * unitsPerMetre, 0, 0);
		double[] top = UvOf(p, 0, 0, 3 * unitsPerMetre);
		// the tile is 1.8 m by 1.2 m: the wall is 10/1.8 tiles long and 3/1.2 tiles high, in the direction of increasing u (to the viewer's right)
		Assert.Equal(10.0 / 1.8, Math.Abs(end[0]), 9);
		Assert.Equal(3.0 / 1.2, Math.Abs(top[1]), 9);
		Assert.Equal(0.0, end[1], 9);
		Assert.Equal(0.0, top[0], 9);
	}

	[Fact]
	public void WallFrameIsRightHandedWithVUp()
	{
		foreach (double deg in new[] { 0.0, 33.0, 90.0, 137.0, 180.0, 250.0, 359.0 })
		{
			double a = deg * Math.PI / 180.0;
			Mesh w = Mesh.Wall(0, 0, 6 * Math.Cos(a), 6 * Math.Sin(a), 0, 3);
			SurfaceAnalysis an = SurfaceAnalysis.From(w.P, w.T);
			MappingPlan p = UvPlanner.Plan(an, MaterialLibrary.Get("brick-red"), 1.0, new MaterialStyle { VaryPerObject = false }, "");
			Assert.Equal(0.0, p.V.X, 9);
			Assert.Equal(0.0, p.V.Y, 9);
			Assert.Equal(1.0, p.V.Z, 9);
			Vec3 cross = p.U.Cross(p.V);
			Assert.Equal(p.Normal.X, cross.X, 9);
			Assert.Equal(p.Normal.Y, cross.Y, 9);
			Assert.Equal(0.0, p.U.Z, 9);
			// the normal of a quad walked from (0,0) to (cos,sin) points to the right of the walking direction
			Assert.Equal(Math.Sin(a), p.Normal.X, 9);
			Assert.Equal(-Math.Cos(a), p.Normal.Y, 9);
		}
	}

	[Fact]
	public void WallTextureStartsWithAWholeBrickAtTheLowerLeft()
	{
		Mesh w = Mesh.Wall(5, 7, 15, 7, 2, 3);
		MappingPlan p = PlanFor(w, "brick-red", 1.0);
		double lo = double.MaxValue;
		double lv = double.MaxValue;
		for (int i = 0; i < w.Xyz.Count / 3; i++)
		{
			double[] uv = UvOf(p, w.Xyz[3 * i], w.Xyz[3 * i + 1], w.Xyz[3 * i + 2]);
			lo = Math.Min(lo, uv[0]);
			lv = Math.Min(lv, uv[1]);
		}
		Assert.Equal(0.0, lo, 9);
		Assert.Equal(0.0, lv, 9);
	}

	[Fact]
	public void ScaleHalvesOrDoublesTheCoordinates()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		double[] one = UvOf(PlanFor(w, "brick-red", 1.0), 9, 0, 3);
		double[] two = UvOf(PlanFor(w, "brick-red", 1.0, new MaterialStyle { Scale = 2.0, VaryPerObject = false }), 9, 0, 3);
		double[] half = UvOf(PlanFor(w, "brick-red", 1.0, new MaterialStyle { Scale = 0.5, VaryPerObject = false }), 9, 0, 3);
		Assert.Equal(one[0] / 2.0, Math.Abs(two[0]), 9);
		Assert.Equal(one[1] / 2.0, Math.Abs(two[1]), 9);
		Assert.Equal(one[0] * 2.0, Math.Abs(half[0]), 9);
	}

	[Fact]
	public void RotationTurnsTheFrameAboutTheNormal()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		MappingPlan p0 = PlanFor(w, "wood-cladding", 1.0);
		MappingPlan p90 = PlanFor(w, "wood-cladding", 1.0, new MaterialStyle { RotationDeg = 90, VaryPerObject = false });
		Assert.Equal(p0.Normal.X, p90.Normal.X, 9);
		Assert.Equal(p0.Normal.Y, p90.Normal.Y, 9);
		Assert.Equal(p0.U.Dot(p90.V), 1.0 * Math.Sign(p0.U.Dot(p90.V)), 9);
		Assert.Equal(0.0, p0.U.Dot(p90.U), 9);
		Assert.Equal(0.0, p90.U.Dot(p90.V), 9);
		Assert.Equal(1.0, p90.U.Length, 9);
		Vec3 c = p90.U.Cross(p90.V);
		Assert.Equal(p90.Normal.Y, c.Y, 9);
	}

	[Fact]
	public void RoofRowsRunAlongTheEavesAndCoursesClimbTheSlope()
	{
		Mesh roof = new Mesh();
		roof.Quad(new[] { 0.0, 0.0, 3.0 }, new[] { 12.0, 0.0, 3.0 }, new[] { 12.0, 6.0, 5.0 }, new[] { 0.0, 6.0, 5.0 });
		SurfaceAnalysis a = SurfaceAnalysis.From(roof.P, roof.T);
		Assert.Equal(SurfaceOrientation.Slope, a.Orientation);
		MappingPlan p = UvPlanner.Plan(a, MaterialLibrary.Get("roof-slate"), 1.0, new MaterialStyle { VaryPerObject = false }, "");
		Assert.Equal(0.0, p.U.Z, 9);
		Assert.True(p.V.Z > 0.3, "V climbs the slope");
		Assert.Equal(0.0, p.U.Dot(p.V), 9);
		Assert.Equal(1.0, Math.Abs(p.U.X), 9);
		// slope length: sqrt(6^2 + 2^2); the tile is 1.2 by 2.0 m
		double slope = Math.Sqrt(36 + 4);
		double[] top = UvOf(p, 0, 6, 5);
		double[] bottom = UvOf(p, 0, 0, 3);
		Assert.Equal(slope / 2.0, Math.Abs(top[1] - bottom[1]), 9);
	}

	[Fact]
	public void GroundIsAnchoredOnTheModelOrigin()
	{
		Mesh a = Mesh.Floor(10, 10);
		Mesh b = new Mesh();
		b.Quad(new[] { 10.0, 0.0, 0.0 }, new[] { 20.0, 0.0, 0.0 }, new[] { 20.0, 10.0, 0.0 }, new[] { 10.0, 10.0, 0.0 });
		MappingPlan pa = PlanFor(a, "grass-lawn", 1.0, new MaterialStyle { VaryPerObject = true }, "A");
		MappingPlan pb = PlanFor(b, "grass-lawn", 1.0, new MaterialStyle { VaryPerObject = true }, "B");
		Assert.Equal(0.0, pa.Origin.X, 9);
		Assert.Equal(0.0, pb.Origin.X, 9);
		// the shared edge x = 10 has the same texture coordinate from both sides
		Assert.Equal(UvOf(pa, 10, 4, 0)[0], UvOf(pb, 10, 4, 0)[0], 12);
		Assert.Equal(UvOf(pa, 10, 4, 0)[1], UvOf(pb, 10, 4, 0)[1], 12);
	}

	[Fact]
	public void HillyGroundIsAnchoredOnTheOriginToo()
	{
		// two neighbouring pieces of a hillside: ridges of up-facing slopes of several angles, no walls
		Func<double, Mesh> hill = x0 =>
		{
			Mesh m = new Mesh();
			m.Quad(new[] { x0, 0.0, 0.0 }, new[] { x0 + 5, 0.0, 0.0 }, new[] { x0 + 5, 5.0, 1.0 }, new[] { x0, 5.0, 1.0 });
			m.Quad(new[] { x0, 5.0, 1.0 }, new[] { x0 + 5, 5.0, 1.0 }, new[] { x0 + 5, 10.0, 6.0 }, new[] { x0, 10.0, 6.0 });
			m.Quad(new[] { x0, 10.0, 6.0 }, new[] { x0 + 5, 10.0, 6.0 }, new[] { x0 + 5, 15.0, 6.5 }, new[] { x0, 15.0, 6.5 });
			return m;
		};
		Mesh a = hill(0);
		Mesh b = hill(5);
		SurfaceAnalysis sa = SurfaceAnalysis.From(a.P, a.T);
		Assert.Equal(SurfaceOrientation.Mixed, sa.Orientation);
		Assert.Equal(SurfaceUse.Ground, sa.SuggestedUse);
		Assert.True(sa.SlopeResultant < SurfaceAnalysis.RoofResultant);
		MappingPlan pa = PlanFor(a, "grass-lawn", 1.0, new MaterialStyle { VaryPerObject = true }, "A");
		MappingPlan pb = PlanFor(b, "grass-lawn", 1.0, new MaterialStyle { VaryPerObject = true }, "B");
		Assert.Equal(0.0, pa.Origin.X, 9);
		Assert.Equal(0.0, pb.Origin.Y, 9);
		double ua, va, ub, vb;
		pa.Uv(5, 7, 3.5, 0, -0.7, 0.7, out ua, out va);
		pb.Uv(5, 7, 3.5, 0, -0.7, 0.7, out ub, out vb);
		Assert.Equal(ua, ub, 12);
		Assert.Equal(va, vb, 12);
	}

	[Fact]
	public void BoxMappingPicksTheProjectionByNormal()
	{
		Mesh b = Mesh.Box(8, 5, 6, 30);
		SurfaceAnalysis a = SurfaceAnalysis.From(b.P, b.T);
		MappingPlan p = UvPlanner.Plan(a, MaterialLibrary.Get("brick-red"), 1.0, new MaterialStyle { VaryPerObject = false }, "");
		Assert.Equal(MappingKind.Box, p.Kind);
		// top face: u,v from the in-plane axes, in units of the tile width
		double u1, v1, u2, v2;
		p.Uv(p.Origin.X, p.Origin.Y, 6, 0, 0, 1, out u1, out v1);
		p.Uv(p.Origin.X + p.U.X * 1.8, p.Origin.Y + p.U.Y * 1.8, 6, 0, 0, 1, out u2, out v2);
		Assert.Equal(1.0, u2 - u1, 9);
		Assert.Equal(0.0, v2 - v1, 9);
		// side face whose normal is along -V: u along U, v = height
		p.Uv(p.Origin.X, p.Origin.Y, 0, -p.V.X, -p.V.Y, 0, out u1, out v1);
		p.Uv(p.Origin.X, p.Origin.Y, 1.2, -p.V.X, -p.V.Y, 0, out u2, out v2);
		Assert.Equal(1.0, v2 - v1, 9);
		Assert.Equal(0.0, u2 - u1, 9);
	}

	[Fact]
	public void EachObjectStartsItsPatternSomewhereElseButStably()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		MaterialStyle vary = new MaterialStyle { VaryPerObject = true };
		MappingPlan a1 = PlanFor(w, "brick-red", 1.0, vary, "object-A");
		MappingPlan a2 = PlanFor(w, "brick-red", 1.0, vary, "object-A");
		MappingPlan b = PlanFor(w, "brick-red", 1.0, vary, "object-B");
		Assert.Equal(a1.Origin.X, a2.Origin.X, 12);
		Assert.NotEqual(a1.Origin.X, b.Origin.X);
		Assert.Equal(0.0, UvPlanner.Plan(SurfaceAnalysis.From(w.P, w.T), MaterialLibrary.Get("brick-red"), 1.0, vary, "").Origin.X - PlanFor(w, "brick-red", 1.0, new MaterialStyle { VaryPerObject = false }).Origin.X, 9);
		for (int i = 0; i < 200; i++)
		{
			double u, v;
			UvPlanner.Offset("key" + i, out u, out v);
			Assert.InRange(u, 0.0, 1.0);
			Assert.InRange(v, 0.0, 1.0);
			Assert.True(u < 1.0 && v < 1.0);
		}
	}

	[Fact]
	public void BadUnitsAreRejected()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		SurfaceAnalysis a = SurfaceAnalysis.From(w.P, w.T);
		Assert.Throws<ArgumentOutOfRangeException>(() => UvPlanner.Plan(a, MaterialLibrary.Get("brick-red"), 0.0, null, ""));
		Assert.Throws<ArgumentOutOfRangeException>(() => UvPlanner.Plan(a, MaterialLibrary.Get("brick-red"), double.NaN, null, ""));
		Assert.Throws<ArgumentNullException>(() => UvPlanner.Plan(null, MaterialLibrary.Get("brick-red"), 1.0, null, ""));
	}

	[Fact]
	public void VertexUvsMatchPointwiseUv()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		MappingPlan p = PlanFor(w, "brick-red", 1.0);
		double[] uv = p.VertexUvs(w.P, null);
		Assert.Equal(w.Xyz.Count / 3 * 2, uv.Length);
		for (int i = 0; i < w.Xyz.Count / 3; i++)
		{
			double[] one = UvOf(p, w.Xyz[3 * i], w.Xyz[3 * i + 1], w.Xyz[3 * i + 2]);
			Assert.Equal(one[0], uv[2 * i], 12);
			Assert.Equal(one[1], uv[2 * i + 1], 12);
		}
	}

	[Fact]
	public void ServicePreparesTheWholeDecision()
	{
		Mesh w = Mesh.Wall(0, 0, 9000, 0, 0, 3000);
		MaterialPlacement pl = MaterialService.Prepare(w.P, w.T, new MaterialRequest { MaterialId = "brick-red", UnitsPerMetre = 1000.0, ObjectKey = "x", Style = new MaterialStyle { Scale = 1.5 } });
		Assert.Equal("brick-red", pl.Material.Id);
		Assert.Equal(1.8 * 1000.0 * 1.5, pl.Plan.WidthUnits, 9);
		Assert.Equal("brick-red", pl.Stamp[MaterialStamp.KeyId]);
		Assert.Equal("chosen", pl.Reason);
		// automatic choice from orientation and from the layer name
		MaterialPlacement auto = MaterialService.Prepare(w.P, w.T, new MaterialRequest { AutoPick = true, UnitsPerMetre = 1000.0 });
		Assert.StartsWith("brick", auto.Material.Id);
		MaterialPlacement hint = MaterialService.Prepare(w.P, w.T, new MaterialRequest { AutoPick = true, UnitsPerMetre = 1000.0, NameHint = "Water body" });
		Assert.StartsWith("water", hint.Material.Id);
		Mesh floor = Mesh.Floor(10, 10);
		Assert.StartsWith("grass", MaterialService.Prepare(floor.P, floor.T, new MaterialRequest { AutoPick = true }).Material.Id);
		// bad input
		TerraException e1 = Assert.Throws<TerraException>(() => MaterialService.Prepare(w.P, w.T, new MaterialRequest { MaterialId = "brik-red" }));
		Assert.Equal("E1300", e1.Msg.Code);
		Assert.Contains("brick", e1.Msg.Evidence);
		TerraException e2 = Assert.Throws<TerraException>(() => MaterialService.Prepare(new double[0], new int[0], new MaterialRequest { MaterialId = "brick-red" }));
		Assert.Equal("E1301", e2.Msg.Code);
		MaterialPlacement noUnits = MaterialService.Prepare(w.P, w.T, new MaterialRequest { MaterialId = "brick-red", UnitsPerMetre = 0.0 });
		Assert.Contains(noUnits.Messages, m => m.Code == "W1307");
		Assert.Equal(1.8, noUnits.Plan.WidthUnits, 9);
	}
}
