using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Xunit;

namespace Terra.Tests.City;

public class CityGeometryTests
{
	private static Pt[] Rect(double x0, double y0, double x1, double y1)
	{
		return new Pt[4] { new Pt(x0, y0), new Pt(x1, y0), new Pt(x1, y1), new Pt(x0, y1) };
	}

	[Fact]
	public void SignedAreaOfCcwSquareIsPositive()
	{
		Assert.Equal(100.0, Poly.SignedArea(Rect(0, 0, 10, 10)), 12);
		Assert.Equal(-100.0, Poly.SignedArea(Rect(0, 0, 10, 10).Reverse().ToArray()), 12);
	}

	[Fact]
	public void PolygonNormalizeOrientsOuterCcwAndHolesCw()
	{
		Polygon p = new Polygon(Rect(0, 0, 10, 10).Reverse().ToArray(), new List<Pt[]> { Rect(3, 3, 6, 6) });
		Assert.True(Poly.SignedArea(p.Outer) > 0.0);
		Assert.True(Poly.SignedArea(p.Holes[0]) < 0.0);
		Assert.Equal(91.0, p.Area, 9);
	}

	[Fact]
	public void PolygonContainsRespectsHoles()
	{
		Polygon p = new Polygon(Rect(0, 0, 10, 10), new List<Pt[]> { Rect(3, 3, 6, 6) });
		Assert.True(p.Contains(1, 1));
		Assert.False(p.Contains(4, 4));
		Assert.False(p.Contains(11, 5));
	}

	[Fact]
	public void CentroidOfRectangle()
	{
		Pt c = Poly.Centroid(Rect(2, 4, 10, 8));
		Assert.Equal(6.0, c.X, 9);
		Assert.Equal(6.0, c.Y, 9);
	}

	[Fact]
	public void ConvexHullDropsInteriorPoints()
	{
		List<Pt> pts = Rect(0, 0, 10, 10).ToList();
		pts.Add(new Pt(5, 5));
		pts.Add(new Pt(2, 7));
		Assert.Equal(4, Poly.ConvexHull(pts).Length);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(17.0)]
	[InlineData(45.0)]
	[InlineData(-63.0)]
	[InlineData(91.0)]
	public void MinAreaRectRecoversRotatedRectangle(double deg)
	{
		double a = deg * Math.PI / 180.0;
		Pt u = new Pt(Math.Cos(a), Math.Sin(a));
		Pt v = new Pt(-u.Y, u.X);
		Pt c = new Pt(100, 200);
		Pt[] r = new Pt[4];
		double[,] k = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
		for (int i = 0; i < 4; i++)
		{
			r[i] = new Pt(c.X + u.X * 12 * k[i, 0] + v.X * 5 * k[i, 1], c.Y + u.Y * 12 * k[i, 0] + v.Y * 5 * k[i, 1]);
		}
		OrientedRect m = Poly.MinAreaRect(r);
		Assert.Equal(24.0, m.Length, 6);
		Assert.Equal(10.0, m.Width, 6);
		Assert.Equal(100.0, m.Center.X, 6);
		Assert.Equal(200.0, m.Center.Y, 6);
		double d = Math.Abs(m.U.Dot(u));
		Assert.Equal(1.0, d, 6);
	}

	[Fact]
	public void SimplifyKeepsCornersOfAStaircasedSquare()
	{
		List<Pt> ring = new List<Pt>();
		for (int i = 0; i <= 20; i++)
		{
			ring.Add(new Pt(i, i % 2 == 0 ? 0.0 : 0.05));
		}
		for (int i = 1; i <= 20; i++)
		{
			ring.Add(new Pt(20 + (i % 2 == 0 ? 0.0 : -0.05), i));
		}
		for (int i = 1; i <= 20; i++)
		{
			ring.Add(new Pt(20 - i, 20 - (i % 2 == 0 ? 0.0 : 0.05)));
		}
		for (int i = 1; i < 20; i++)
		{
			ring.Add(new Pt(i % 2 == 0 ? 0.0 : 0.05, 20 - i));
		}
		Pt[] s = Poly.Simplify(ring.ToArray(), 0.2);
		Assert.Equal(4, s.Length);
	}

	[Fact]
	public void IsSimpleDetectsABowTie()
	{
		Assert.True(Poly.IsSimple(Rect(0, 0, 4, 4)));
		Assert.False(Poly.IsSimple(new Pt[4] { new Pt(0, 0), new Pt(4, 4), new Pt(4, 0), new Pt(0, 4) }));
	}

	[Fact]
	public void TriangulatePreservesAreaOfAConcavePolygon()
	{
		Pt[] l = { new Pt(0, 0), new Pt(10, 0), new Pt(10, 4), new Pt(4, 4), new Pt(4, 12), new Pt(0, 12) };
		Poly.Triangulate(new Polygon(l), out Pt[] v, out int[] t);
		double a = 0.0;
		for (int i = 0; i < t.Length; i += 3)
		{
			a += Poly.TriangleArea(v[t[i]], v[t[i + 1]], v[t[i + 2]]);
		}
		Assert.Equal(40.0 + 32.0, a, 9);
		Assert.Equal(4, t.Length / 3);
	}

	[Fact]
	public void TriangulateHandlesAHole()
	{
		Polygon p = new Polygon(Rect(0, 0, 40, 36), new List<Pt[]> { Rect(12, 11, 28, 25) });
		Poly.Triangulate(p, out Pt[] v, out int[] t);
		double a = 0.0;
		for (int i = 0; i < t.Length; i += 3)
		{
			a += Poly.TriangleArea(v[t[i]], v[t[i + 1]], v[t[i + 2]]);
			Assert.True((v[t[i + 1]] - v[t[i]]).Cross(v[t[i + 2]] - v[t[i]]) > 0.0, "triangle must be counter-clockwise");
		}
		Assert.Equal(40.0 * 36.0 - 16.0 * 14.0, a, 7);
	}

	[Fact]
	public void TriangulateHandlesTwoHoles()
	{
		Polygon p = new Polygon(Rect(0, 0, 60, 30), new List<Pt[]> { Rect(8, 8, 20, 22), Rect(34, 6, 52, 24) });
		Poly.Triangulate(p, out Pt[] v, out int[] t);
		double a = 0.0;
		for (int i = 0; i < t.Length; i += 3)
		{
			a += Poly.TriangleArea(v[t[i]], v[t[i + 1]], v[t[i + 2]]);
		}
		Assert.Equal(1800.0 - 12 * 14 - 18 * 18, a, 7);
	}

	[Fact]
	public void TriangulateRandomStarPolygonsPreservesArea()
	{
		CityRng rng = new CityRng(5);
		for (int n = 0; n < 40; n++)
		{
			int k = 5 + rng.Int(20);
			Pt[] ring = new Pt[k];
			for (int i = 0; i < k; i++)
			{
				double ang = 2 * Math.PI * i / k;
				double r = 5 + rng.Double() * 10;
				ring[i] = new Pt(r * Math.Cos(ang), r * Math.Sin(ang));
			}
			Polygon p = new Polygon(ring);
			Poly.Triangulate(p, out Pt[] v, out int[] t);
			double a = 0.0;
			for (int i = 0; i < t.Length; i += 3)
			{
				a += Poly.TriangleArea(v[t[i]], v[t[i + 1]], v[t[i + 2]]);
			}
			Assert.Equal(p.Area, a, 6);
			Assert.Equal(k - 2, t.Length / 3);
		}
	}

	[Fact]
	public void ClipLinearGivesIdenticalVerticesOnASharedEdge()
	{
		Pt a = new Pt(0.3, 0.1);
		Pt b = new Pt(7.7, 5.3);
		Pt c = new Pt(2.2, 9.9);
		Pt d = new Pt(9.1, 8.7);
		List<Pt> t1 = Poly.ClipLinear(new List<Pt> { a, b, c }, 0.7, -0.4, -1.1, 1E-9);
		List<Pt> t2 = Poly.ClipLinear(new List<Pt> { b, d, c }, 0.7, -0.4, -1.1, 1E-9);
		Pt[] on1 = t1.Where((Pt p) => Poly.DistToSegment(p, b, c) < 1E-9).OrderBy((Pt p) => p.Y).ToArray();
		Pt[] on2 = t2.Where((Pt p) => Poly.DistToSegment(p, b, c) < 1E-9).OrderBy((Pt p) => p.Y).ToArray();
		Assert.Equal(on1.Length, on2.Length);
		for (int i = 0; i < on1.Length; i++)
		{
			Assert.Equal(on1[i].X, on2[i].X);
			Assert.Equal(on1[i].Y, on2[i].Y);
		}
	}

	[Fact]
	public void RasterIouOfIdenticalAndDisjointPolygons()
	{
		Polygon a = new Polygon(Rect(0, 0, 10, 10));
		Polygon b = new Polygon(Rect(0, 0, 10, 10));
		Polygon c = new Polygon(Rect(20, 0, 30, 10));
		Assert.Equal(1.0, Poly.RasterIou(a, b, 0.25), 6);
		Assert.Equal(0.0, Poly.RasterIou(a, c, 0.25), 6);
		Polygon d = new Polygon(Rect(5, 0, 15, 10));
		Assert.Equal(1.0 / 3.0, Poly.RasterIou(a, d, 0.1), 2);
	}

	[Fact]
	public void LineIntersectParallelReturnsFalse()
	{
		Assert.False(Poly.LineIntersect(new Pt(0, 0), new Pt(1, 0), new Pt(0, 1), new Pt(1, 0), out Pt _));
		Assert.True(Poly.LineIntersect(new Pt(0, 0), new Pt(1, 0), new Pt(3, -2), new Pt(0, 1), out Pt r));
		Assert.Equal(3.0, r.X, 12);
		Assert.Equal(0.0, r.Y, 12);
	}

	[Fact]
	public void RngIsDeterministicAndSeedSensitive()
	{
		CityRng a = new CityRng(3);
		CityRng b = new CityRng(3);
		CityRng c = new CityRng(4);
		for (int i = 0; i < 100; i++)
		{
			Assert.Equal(a.Next(), b.Next());
		}
		Assert.NotEqual(new CityRng(3).Next(), c.Next());
	}

	[Fact]
	public void Eigen3FindsPrincipalAxes()
	{
		CityMath.Eigen3(4, 0, 0, 2, 0, 0, out double[] val, out double[][] vec);
		Assert.Equal(4.0, val[0], 12);
		Assert.Equal(2.0, val[1], 12);
		Assert.Equal(0.0, val[2], 12);
		Assert.Equal(1.0, Math.Abs(vec[0][0]), 12);
		Assert.Equal(1.0, Math.Abs(vec[2][2]), 12);
	}

	[Fact]
	public void PlaneFitRecoversAPlane()
	{
		List<double> x = new List<double>();
		List<double> y = new List<double>();
		List<double> z = new List<double>();
		CityRng rng = new CityRng(1);
		for (int i = 0; i < 200; i++)
		{
			double px = rng.Double() * 10;
			double py = rng.Double() * 10;
			x.Add(px);
			y.Add(py);
			z.Add(0.3 * px - 0.2 * py + 5.0);
		}
		Assert.True(CityMath.FitPlane(x, y, z, Enumerable.Range(0, 200).ToList(), out Plane3 p, out double rms));
		Assert.Equal(0.3, p.A, 9);
		Assert.Equal(-0.2, p.B, 9);
		Assert.Equal(5.0, p.C, 9);
		Assert.True(rms < 1E-9);
	}

	[Fact]
	public void PlaneAspectAndSlope()
	{
		Plane3 north = new Plane3(0, -Math.Tan(30 * Math.PI / 180), 0);
		Assert.Equal(30.0, north.SlopeDeg, 9);
		Assert.Equal(0.0, north.AspectDeg, 9);
		Plane3 east = new Plane3(-0.5, 0, 0);
		Assert.Equal(90.0, east.AspectDeg, 9);
		Assert.True(double.IsNaN(new Plane3(0, 0, 3).AspectDeg));
	}

	[Fact]
	public void GridFiltersErodeAndDilate()
	{
		float[] g = new float[25];
		g[12] = 5f;
		float[] d = GridFilters.Dilate(g, 5, 5, 1);
		Assert.Equal(5f, d[6]);
		Assert.Equal(5f, d[18]);
		Assert.Equal(0f, d[0]);
		float[] e = GridFilters.Erode(d, 5, 5, 1);
		Assert.Equal(5f, e[12]);
		Assert.Equal(0f, e[6]);
	}

	[Fact]
	public void FillVoidsKeepsAPlaneAPlane()
	{
		int nx = 30;
		int ny = 30;
		float[] z = new float[nx * ny];
		bool[] known = new bool[nx * ny];
		for (int r = 0; r < ny; r++)
		{
			for (int c = 0; c < nx; c++)
			{
				z[r * nx + c] = (float)(10 + 0.1 * c + 0.05 * r);
				known[r * nx + c] = !(c >= 10 && c < 20 && r >= 10 && r < 20);
				if (!known[r * nx + c])
				{
					z[r * nx + c] = 0f;
				}
			}
		}
		GroundModel.FillVoids(z, known, nx, ny, 400);
		for (int r = 10; r < 20; r++)
		{
			for (int c = 10; c < 20; c++)
			{
				Assert.InRange(z[r * nx + c], 10 + 0.1 * c + 0.05 * r - 0.08, 10 + 0.1 * c + 0.05 * r + 0.08);
			}
		}
	}
}
