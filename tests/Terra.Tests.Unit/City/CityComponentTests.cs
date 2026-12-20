using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

public class CityMorphologyTests
{
	[Fact]
	public void LabelFindsSeparateRegionsAndTheFourWayOptionSplitsDiagonals()
	{
		bool[] m = new bool[25];
		foreach (int i in new int[6] { 0, 1, 5, 6, 18, 24 })
		{
			m[i] = true;
		}
		int[] eight = Morph.Label(m, 5, 5, out int n8);
		Assert.Equal(2, n8 - 0 == 2 ? 2 : n8);
		bool[] diag = new bool[9];
		diag[0] = diag[4] = true;
		Morph.Label(diag, 3, 3, out int e);
		Morph.Label(diag, 3, 3, out int f, null, false);
		Assert.Equal(1, e);
		Assert.Equal(2, f);
		Assert.NotEmpty(eight);
	}

	[Fact]
	public void FillHolesFillsSmallEnclosedGapsOnly()
	{
		int nx = 12;
		bool[] m = new bool[nx * nx];
		for (int r = 1; r < 11; r++)
		{
			for (int c = 1; c < 11; c++)
			{
				m[r * nx + c] = true;
			}
		}
		m[5 * nx + 5] = false;
		m[7 * nx + 7] = m[7 * nx + 8] = m[8 * nx + 7] = m[8 * nx + 8] = false;
		bool[] a = Morph.FillHoles(m, nx, nx, 1);
		Assert.True(a[5 * nx + 5]);
		Assert.False(a[7 * nx + 7]);
		bool[] b = Morph.FillHoles(m, nx, nx, 10);
		Assert.True(b[7 * nx + 7]);
		Assert.False(b[0]);
	}

	[Fact]
	public void FillHolesLeavesAGapOpenToTheOutside()
	{
		int nx = 9;
		bool[] m = new bool[nx * nx];
		for (int r = 1; r < 8; r++)
		{
			m[r * nx + 2] = true;
			m[r * nx + 4] = true;
		}
		bool[] f = Morph.FillHoles(m, nx, nx, 100);
		Assert.False(f[3 * nx + 3]);
	}

	[Fact]
	public void DilateAndErodeAreSquareWindows()
	{
		bool[] m = new bool[49];
		m[24] = true;
		Assert.Equal(9, Morph.Dilate(m, 7, 7, 1).Count((bool b) => b));
		Assert.Equal(0, Morph.Erode(m, 7, 7, 1).Count((bool b) => b));
		Assert.Equal(1, Morph.Open(Morph.Dilate(m, 7, 7, 1), 7, 7, 1).Count((bool b) => b) > 0 ? 1 : 0);
	}
}

public class CityGridTests
{
	[Fact]
	public void GridSpecMapsCoordinatesToCells()
	{
		GridSpec s = new GridSpec(10.0, 20.0, 0.5, 8, 6);
		Assert.Equal(0, s.Col(10.1));
		Assert.Equal(2, s.Col(11.1));
		Assert.Equal(1, s.Row(20.6));
		Assert.Equal(10.25, s.CenterX(0), 12);
		Assert.True(s.In(7, 5));
		Assert.False(s.In(8, 0));
		Assert.Equal(13, s.Index(5, 1));
		GridSpec c = GridSpec.Cover(0, 0, 10, 4, 1.0, 1);
		Assert.True(c.Nx >= 13 && c.Ny >= 7);
		Assert.True(c.X0 < 0.0);
	}

	[Fact]
	public void PointGridFindsPointsWithinARadius()
	{
		CityCloud c = new CityCloud();
		for (int i = 0; i < 20; i++)
		{
			c.Add(i * 0.5, 0.0, 0.0);
		}
		GridSpec s = GridSpec.Cover(0, -1, 10, 1, 1.0);
		PointGrid g = new PointGrid(c, s);
		List<int> found = new List<int>();
		g.Radius(c, 5.0, 0.0, 1.0, found.Add);
		Assert.Equal(new int[5] { 8, 9, 10, 11, 12 }, found.OrderBy((int i) => i).ToArray());
		PointGrid only = new PointGrid(c, s, (int i) => i % 2 == 0);
		Assert.Equal(10, only.Order.Length);
	}

	[Fact]
	public void GroundModelIsExactOnAPlaneAndFillsVoids()
	{
		CityCloud c = new CityCloud();
		CityRng rng = new CityRng(2);
		for (int i = 0; i < 30000; i++)
		{
			double x = rng.Double() * 100.0;
			double y = rng.Double() * 100.0;
			if (x > 40 && x < 60 && y > 40 && y < 60)
			{
				continue;
			}
			c.Add(x, y, 5.0 + 0.1 * x - 0.05 * y, LasClass.Ground);
		}
		GridSpec s = GridSpec.Cover(0, 0, 100, 100, 1.0);
		GroundModel g = GroundModel.Build(c, s, (int i) => c.Class[i] == LasClass.Ground, 600);
		foreach ((double x, double y) p in new (double, double)[4] { (10.0, 10.0), (50.0, 50.0), (45.5, 55.5), (90.0, 20.0) })
		{
			Assert.Equal(5.0 + 0.1 * p.x - 0.05 * p.y, g.ZAt(p.x, p.y), 1);
		}
		Assert.False(g.Empty);
		Assert.True(g.Measured.Count((bool b) => b) > 8000);
	}

	[Fact]
	public void GroundModelWithoutGroundFallsBack()
	{
		CityCloud c = new CityCloud();
		c.Add(1, 1, 7.0, LasClass.Unclassified);
		GroundModel g = GroundModel.Build(c, GridSpec.Cover(0, 0, 4, 4, 1.0), (int i) => false);
		Assert.True(g.Empty);
		Assert.Equal(0.0, g.ZAt(2, 2));
	}

	[Fact]
	public void TracerGivesRectangleLShapeHoleAndSeparatesDiagonals()
	{
		GridSpec s = new GridSpec(0, 0, 1.0, 20, 20);
		Func<int, int, int> ix = (int c, int r) => s.Index(c, r);
		List<int> rect = new List<int>();
		for (int r = 2; r < 6; r++)
		{
			for (int c = 3; c < 9; c++)
			{
				rect.Add(ix(c, r));
			}
		}
		List<Polygon> p = FootprintTracer.Trace(rect, s);
		Assert.Single(p);
		Assert.Equal(4, p[0].Outer.Length);
		Assert.Equal(24.0, p[0].Area, 9);
		List<int> l = new List<int>(rect);
		for (int r = 6; r < 12; r++)
		{
			for (int c = 3; c < 5; c++)
			{
				l.Add(ix(c, r));
			}
		}
		Polygon pl = FootprintTracer.Trace(l, s)[0];
		Assert.Equal(6, pl.Outer.Length);
		Assert.Equal(36.0, pl.Area, 9);
		List<int> ring = new List<int>();
		for (int r = 0; r < 7; r++)
		{
			for (int c = 0; c < 7; c++)
			{
				if (r == 0 || c == 0 || r == 6 || c == 6 || r == 1 || c == 1 || r == 5 || c == 5)
				{
					ring.Add(ix(c + 10, r + 10));
				}
			}
		}
		Polygon ph = FootprintTracer.Trace(ring, s)[0];
		Assert.Single(ph.Holes);
		Assert.Equal(9.0, Math.Abs(Poly.SignedArea(ph.Holes[0])), 9);
		List<int> diag = new List<int> { ix(1, 1), ix(2, 2) };
		Assert.Equal(2, FootprintTracer.Trace(diag, s).Count);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(20.0)]
	[InlineData(45.0)]
	[InlineData(70.0)]
	public void DominantAngleOfPointsOfARotatedRectangle(double deg)
	{
		CityRng rng = new CityRng(4);
		List<Pt> pts = new List<Pt>();
		double a = deg * Math.PI / 180.0;
		for (int i = 0; i < 3000; i++)
		{
			double u = (rng.Double() - 0.5) * 20.0;
			double v = (rng.Double() - 0.5) * 9.0;
			pts.Add(new Pt(u * Math.Cos(a) - v * Math.Sin(a), u * Math.Sin(a) + v * Math.Cos(a)));
		}
		double got = FootprintRegularizer.DominantAngle(pts);
		double d = ((got - deg) % 90.0 + 90.0) % 90.0;
		Assert.True(Math.Min(d, 90.0 - d) < 1.5, "angle " + got + " expected " + deg);
	}

	[Fact]
	public void RegularizerTurnsAStaircaseIntoACleanRectangle()
	{
		double cell = 0.8;
		double ang = 23.0 * Math.PI / 180.0;
		Pt u = new Pt(Math.Cos(ang), Math.Sin(ang));
		Pt v = new Pt(-u.Y, u.X);
		GridSpec spec = new GridSpec(0, 0, cell, 60, 60);
		List<int> cells = new List<int>();
		for (int r = 0; r < 60; r++)
		{
			for (int c = 0; c < 60; c++)
			{
				double dx = spec.CenterX(c) - 20;
				double dy = spec.CenterY(r) - 20;
				if (Math.Abs(dx * u.X + dy * u.Y) <= 5.5 && Math.Abs(dx * v.X + dy * v.Y) <= 4.25)
				{
					cells.Add(spec.Index(c, r));
				}
			}
		}
		Polygon raw = FootprintTracer.Trace(cells, spec)[0];
		Assert.True(raw.Outer.Length > 20);
		List<Pt> sample = raw.Outer.ToList();
		double alpha = FootprintRegularizer.DominantAngle(sample);
		Pt[] reg = FootprintRegularizer.Regularize(raw.Outer, cell, 15.0, alpha, true);
		Assert.True(reg.Length <= 6, "vertices " + reg.Length);
		Assert.True(Poly.IsSimple(reg));
		Assert.InRange(Math.Abs(Poly.SignedArea(reg)), 80.0, 105.0);
	}

	[Fact]
	public void RegularizerKeepsNonRectilinearShapes()
	{
		Pt[] hex = Enumerable.Range(0, 6).Select((int i) => new Pt(10 * Math.Cos(i * Math.PI / 3), 10 * Math.Sin(i * Math.PI / 3))).ToArray();
		Pt[] reg = FootprintRegularizer.Regularize(hex, 0.5, 5.0, 0.0, true);
		Assert.True(reg.Length >= 6);
		Assert.InRange(Math.Abs(Poly.SignedArea(reg)) / Math.Abs(Poly.SignedArea(hex)), 0.9, 1.1);
	}

	[Fact]
	public void RoofFactoryEavesAndRidgesFollowTheirParameters()
	{
		Polygon fp = new Polygon(new Pt[4] { new Pt(0, 0), new Pt(12, 0), new Pt(12, 8), new Pt(0, 8) });
		RoofSpec hip = RoofFactory.Make(RoofType.Hip, fp, 4.0, 30.0, 0.0);
		Assert.Equal(4, hip.Planes.Count);
		Assert.Equal(4.0, hip.ZAt(6, 0), 9);
		Assert.Equal(4.0 + 4.0 * Math.Tan(Math.PI / 6.0), hip.ZAt(6, 4), 9);
		RoofSpec man = RoofFactory.Make(RoofType.Mansard, fp, 4.0, 25.0, 0.0);
		Assert.Equal(8, man.Planes.Count);
		Assert.Equal(RoofType.Mansard, man.Type);
		Assert.Equal("parametric", man.Source);
		RoofSpec flat = RoofFactory.Make(RoofType.Flat, fp, 9.0, 30.0);
		Assert.Single(flat.Planes);
		Assert.Equal(9.0, flat.ZAt(3, 3));
		RoofSpec tilted = RoofFactory.Make(RoofType.Gable, fp, 4.0, 30.0, 90.0);
		Assert.Equal(4.0 + 6.0 * Math.Tan(Math.PI / 6.0), tilted.ZAt(6, 4), 9);
	}
}

public class CityClassifierTests
{
	[Fact]
	public void FileClassesAreUsedAsTheyAre()
	{
		CityCloud c = CityTestData.Cloud("detached", true);
		byte[] before = (byte[])c.Class.Clone();
		ClassifyReport r = CityClassifier.Run(c, new CityOptions(), CityClassifier.AutoCell(c, 0));
		Assert.Equal("file", r.Mode);
		Assert.Equal(before, c.Class);
		Assert.True(r.Building > 1000 && r.Ground > 10000);
	}

	[Fact]
	public void AGroundOnlyFileKeepsItsGroundAndSortsTheRest()
	{
		CityCloud c = CityTestData.Cloud("detached", false);
		long ground = c.ClassCounts()[LasClass.Ground];
		Assert.True(ground > 1000);
		ClassifyReport r = CityClassifier.Run(c, new CityOptions(), CityClassifier.AutoCell(c, 0));
		Assert.Equal("file-ground+self", r.Mode);
		Assert.True(c.ClassCounts()[LasClass.Ground] >= ground);
		Assert.True(r.Building > 1000);
	}

	[Fact]
	public void AFileWithoutAnyClassesIsClassifiedCompletely()
	{
		SynthScene s = CityTestData.Scene("detached");
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 10, Classified = false, GroundOnly = false, Seed = 66 });
		Assert.Equal(0L, c.ClassCounts()[LasClass.Ground]);
		ClassifyReport r = CityClassifier.Run(c, new CityOptions(), CityClassifier.AutoCell(c, 0));
		Assert.Equal("self", r.Mode);
		Assert.True(r.Ground > 10000 && r.Building > 1000 && r.Vegetation > 100);
	}

	[Theory]
	[InlineData("detached")]
	[InlineData("rows")]
	[InlineData("highrise")]
	[InlineData("hillside")]
	public void SelfClassificationAgreesWithTheTruthClasses(string style)
	{
		CityCloud truth = CityTestData.Cloud(style, true);
		CityCloud c = CityTestData.Cloud(style, false);
		// the same points in the same order: only the classes differ
		for (int i = 0; i < c.Count; i++)
		{
			if (c.Class[i] == LasClass.Ground)
			{
				c.Class[i] = LasClass.Unclassified;
			}
		}
		CityClassifier.Run(c, new CityOptions { ClassMode = CityClassMode.SelfClassify }, CityClassifier.AutoCell(c, 0));
		long bTruth = 0L;
		long bFound = 0L;
		long bBoth = 0L;
		long gTruth = 0L;
		long gHit = 0L;
		for (int i = 0; i < c.Count; i++)
		{
			bool t = truth.Class[i] == LasClass.Building;
			bool f = c.Class[i] == LasClass.Building;
			bTruth += t ? 1 : 0;
			bFound += f ? 1 : 0;
			bBoth += t && f ? 1 : 0;
			if (truth.Class[i] == LasClass.Ground)
			{
				gTruth++;
				gHit += c.Class[i] == LasClass.Ground ? 1 : 0;
			}
		}
		Assert.True((double)bBoth / bTruth >= 0.8, style + " building recall " + (double)bBoth / bTruth);
		Assert.True((double)bBoth / bFound >= 0.9, style + " building precision " + (double)bBoth / bFound);
		Assert.True((double)gHit / gTruth >= 0.95, style + " ground recall " + (double)gHit / gTruth);
	}

	[Fact]
	public void UseFileTrustsAFileWithoutClassesAndSaysSo()
	{
		CityCloud c = CityTestData.Cloud("detached", false);
		for (int i = 0; i < c.Count; i++)
		{
			c.Class[i] = LasClass.Unclassified;
		}
		ClassifyReport r = CityClassifier.Run(c, new CityOptions { ClassMode = CityClassMode.UseFile }, 0.8);
		Assert.Equal("file", r.Mode);
		Assert.NotEmpty(r.Notes);
	}

	[Theory]
	[InlineData(1.0, 2.0)]
	[InlineData(4.0, 1.25)]
	[InlineData(10.0, 0.8)]
	[InlineData(25.0, 0.5)]
	[InlineData(400.0, 0.25)]
	public void TheAutomaticCellFollowsThePointSpacing(double density, double expected)
	{
		CityCloud c = new CityCloud();
		CityRng rng = new CityRng(1);
		int n = (int)(density * 10000.0);
		for (int i = 0; i < n; i++)
		{
			c.Add(rng.Double() * 100.0, rng.Double() * 100.0, 0.0);
		}
		Assert.Equal(expected, CityClassifier.AutoCell(c, 0.0), 1);
		Assert.Equal(0.9, CityClassifier.AutoCell(c, 0.9), 12);
	}

	[Fact]
	public void NoisePointsAreDroppedAtLoadAndVirtualPointsAreNotRoofs()
	{
		PointSet ps = new PointSet();
		ps.Add(10, 10, 5, LasClass.Ground, 1, 1, 0);
		ps.Add(10, 11, 50, LasClass.HighNoise, 1, 1, 0);
		ps.Add(10, 12, -9, LasClass.LowPoint, 1, 1, 0);
		ps.Add(11, 11, 6, LasClass.Virtual, 1, 1, 0);
		CityCloud c = CityCloud.FromPointSet(ps);
		Assert.Equal(2, c.Count);
		Assert.True(LasClass.IsGroundLike(LasClass.Virtual));
		Assert.True(LasClass.IsSynthetic(LasClass.Virtual));
		Assert.False(LasClass.IsGroundLike(LasClass.Building));
	}

	[Fact]
	public void LocalCoordinatesKeepTheWorldPosition()
	{
		PointSet ps = new PointSet();
		ps.Add(2600500.25, 1199800.5, 540.0, 2, 1, 1, 0);
		ps.Add(2600600.75, 1199900.25, 560.0, 6, 1, 1, 0);
		CityCloud c = CityCloud.FromPointSet(ps, 1.0, 1.0, "EPSG:2056");
		Assert.True(Math.Abs(c.X[0]) < 1000.0);
		Assert.Equal(2600600.75, c.ToSourceX(c.X[1]), 6);
		Assert.Equal(1199900.25, c.ToSourceY(c.Y[1]), 6);
		Assert.Equal(560.0, c.ToSourceZ(c.Z[1]), 6);
		CityCloud f = CityCloud.FromPointSet(ps, 0.3048, 0.3048, "EPSG:2992");
		Assert.Equal(2600600.75, f.ToSourceX(f.X[1]), 6);
		Assert.Equal(560.0, f.ToSourceZ(f.Z[1]), 6);
		Assert.Equal(20.0 * 0.3048, f.Z[1] - f.Z[0], 6);
	}
}
