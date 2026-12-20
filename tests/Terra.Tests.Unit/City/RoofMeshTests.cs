using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Xunit;

namespace Terra.Tests.City;

public class RoofMeshTests
{
	private static CityObject Obj(Polygon fp, RoofSpec roof, double baseZ)
	{
		return new CityObject { Id = "T", Kind = CityKind.Building, Footprint = fp, Roof = roof, BaseZ = baseZ };
	}

	private static Polygon Box(double cx, double cy, double len, double wid, double deg)
	{
		double a = deg * Math.PI / 180.0;
		Pt u = new Pt(Math.Cos(a), Math.Sin(a));
		Pt v = new Pt(-u.Y, u.X);
		return new Polygon(new Pt[4]
		{
			new Pt(cx - u.X * len / 2 - v.X * wid / 2, cy - u.Y * len / 2 - v.Y * wid / 2),
			new Pt(cx + u.X * len / 2 - v.X * wid / 2, cy + u.Y * len / 2 - v.Y * wid / 2),
			new Pt(cx + u.X * len / 2 + v.X * wid / 2, cy + u.Y * len / 2 + v.Y * wid / 2),
			new Pt(cx - u.X * len / 2 + v.X * wid / 2, cy - u.Y * len / 2 + v.Y * wid / 2)
		});
	}

	public static IEnumerable<object[]> Types()
	{
		foreach (RoofType t in new[] { RoofType.Flat, RoofType.Shed, RoofType.Gable, RoofType.Hip, RoofType.Mansard })
		{
			foreach (double ang in new[] { 0.0, 23.0, 90.0, -57.0 })
			{
				yield return new object[] { t, ang };
			}
		}
	}

	[Theory]
	[MemberData(nameof(Types))]
	public void EveryRoofTypeMakesAClosedManifoldSolid(RoofType type, double angle)
	{
		Polygon fp = Box(50, 60, 14, 9, angle);
		RoofSpec roof = RoofFactory.Make(type, fp, 106.0, 33.0, angle);
		CityMesh m = RoofMesher.BuildSolid(Obj(fp, roof, 100.0));
		Assert.True(m.IsClosedManifold(out string why), why);
		Assert.Equal(2, m.EulerCharacteristic());
		Assert.True(m.Volume() > 0.0);
	}

	[Theory]
	[MemberData(nameof(Types))]
	public void VolumeMatchesTheAnalyticRoof(RoofType type, double angle)
	{
		double len = 14.0;
		double wid = 9.0;
		double slope = 33.0;
		Polygon fp = Box(50, 60, len, wid, angle);
		RoofSpec roof = RoofFactory.Make(type, fp, 106.0, slope, angle);
		CityMesh m = RoofMesher.BuildSolid(Obj(fp, roof, 100.0));
		double expect = len * wid * 6.0;
		int n = 400;
		double s = 0.0;
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				double u = -len / 2 + (i + 0.5) * len / n;
				double v = -wid / 2 + (j + 0.5) * wid / n;
				s += CityFixtures.RoofRise(type, u, v, len / 2, wid / 2, slope);
			}
		}
		expect += s * (len / n) * (wid / n);
		Assert.Equal(expect, m.Volume(), 0);
		Assert.True(Math.Abs(m.Volume() - expect) / expect < 0.002, "volume " + m.Volume() + " vs " + expect);
	}

	[Fact]
	public void LShapedFlatBuildingIsClosedManifold()
	{
		Polygon fp = new Polygon(new Pt[6] { new Pt(0, 0), new Pt(12, 0), new Pt(12, 5), new Pt(5, 5), new Pt(5, 14), new Pt(0, 14) });
		CityMesh m = RoofMesher.BuildSolid(Obj(fp, RoofSpec.Flat(110.0), 100.0));
		Assert.True(m.IsClosedManifold(out string why), why);
		Assert.Equal(2, m.EulerCharacteristic());
		Assert.Equal(fp.Area * 10.0, m.Volume(), 6);
	}

	[Fact]
	public void CourtyardBuildingHasGenusOne()
	{
		Polygon fp = new Polygon(Box(0, 0, 40, 36, 12).Outer, new List<Pt[]> { Box(0, 0, 16, 14, 12).Outer });
		CityMesh m = RoofMesher.BuildSolid(Obj(fp, RoofSpec.Flat(116.0), 100.0));
		Assert.True(m.IsClosedManifold(out string why), why);
		Assert.Equal(0, m.EulerCharacteristic());
		Assert.Equal(fp.Area * 16.0, m.Volume(), 5);
	}

	[Fact]
	public void GableRoofRidgeIsHigherThanEaveByTheSlope()
	{
		Polygon fp = Box(0, 0, 12, 8, 0);
		RoofSpec roof = RoofFactory.Make(RoofType.Gable, fp, 5.0, 30.0, 0.0);
		Assert.Equal(5.0, roof.ZAt(0, 4), 9);
		Assert.Equal(5.0 + 4.0 * Math.Tan(30 * Math.PI / 180), roof.ZAt(0, 0), 9);
		CityObject o = Obj(fp, roof, 0.0);
		Assert.Equal(5.0, o.EaveZ, 9);
		Assert.Equal(5.0 + 4.0 * Math.Tan(30 * Math.PI / 180), o.TopZ, 9);
	}

	[Fact]
	public void ShedRoofRisesOverTheWholeWidth()
	{
		Polygon fp = Box(0, 0, 12, 8, 0);
		RoofSpec roof = RoofFactory.Make(RoofType.Shed, fp, 3.0, 10.0, 0.0);
		double lo = Math.Min(roof.ZAt(0, -4), roof.ZAt(0, 4));
		double hi = Math.Max(roof.ZAt(0, -4), roof.ZAt(0, 4));
		Assert.Equal(3.0, lo, 9);
		Assert.Equal(3.0 + 8.0 * Math.Tan(10 * Math.PI / 180), hi, 9);
	}

	[Fact]
	public void MeshWeldsVerticesWithinTolerance()
	{
		CityMesh m = new CityMesh();
		int a = m.AddVertex(1.0, 2.0, 3.0);
		int b = m.AddVertex(1.0 + 4E-7, 2.0, 3.0);
		int c = m.AddVertex(1.0 + 3E-6, 2.0, 3.0);
		Assert.Equal(a, b);
		Assert.NotEqual(a, c);
	}

	[Fact]
	public void OpenMeshIsNotClosed()
	{
		CityMesh m = new CityMesh();
		int a = m.AddVertex(0, 0, 0);
		int b = m.AddVertex(1, 0, 0);
		int c = m.AddVertex(0, 1, 0);
		m.AddTriangle(a, b, c, Sem.Roof, 0);
		Assert.False(m.IsClosedManifold(out string why));
		Assert.NotEmpty(why);
	}

	[Fact]
	public void HipRoofHasFourFacetsAndFourWallsPlusFloor()
	{
		Polygon fp = Box(0, 0, 14, 9, 0);
		CityMesh m = RoofMesher.BuildSolid(Obj(fp, RoofFactory.Make(RoofType.Hip, fp, 4.0, 30.0, 0.0), 0.0));
		Assert.Equal(4, m.Face.Where((int f, int i) => m.Surface[i] == Sem.Roof).Distinct().Count());
		Assert.Equal(4, m.Face.Where((int f, int i) => m.Surface[i] == Sem.Wall).Distinct().Count());
		Assert.Equal(1, m.Face.Where((int f, int i) => m.Surface[i] == Sem.Floor).Distinct().Count());
	}
}
