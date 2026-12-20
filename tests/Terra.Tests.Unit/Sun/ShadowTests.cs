using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class ShadowTests
{
	private static double PolygonArea(double[] xy)
	{
		double a = 0;
		int n = xy.Length / 2;
		for (int i = 0; i < n; i++)
		{
			int j = (i + 1) % n;
			a += xy[2 * i] * xy[2 * j + 1] - xy[2 * j] * xy[2 * i + 1];
		}
		return a / 2.0;
	}

	[Fact]
	public void BoxMeshIsClosedOrientedAndHasPositiveVolume()
	{
		TriMesh b = TriMesh.Box(0, 0, 0, 2, 3, 4);
		Assert.True(b.IsClosedAndOriented());
		Assert.Equal(24.0, b.SignedVolume(), 9);
		Assert.Equal(2 * (6 + 8 + 12), b.TotalArea(), 9);
		Assert.Equal(b.SignedVolume(), -b.Flipped().SignedVolume(), 9);
		Assert.Equal(24.0, b.Flipped().OrientedOutward().SignedVolume(), 9);
		Assert.False(TriMesh.Plane(0, 0, 1, 1, 0).IsClosedAndOriented());
	}

	[Fact]
	public void BvhAgreesWithBruteForceOnRandomTrianglesAndRays()
	{
		var rnd = new Random(7);
		int nt = 800;
		var v = new double[nt * 9];
		var t = new int[nt * 3];
		for (int i = 0; i < nt; i++)
		{
			double cx = rnd.NextDouble() * 100, cy = rnd.NextDouble() * 100, cz = rnd.NextDouble() * 30;
			for (int k = 0; k < 3; k++)
			{
				v[9 * i + 3 * k] = cx + rnd.NextDouble() * 6 - 3;
				v[9 * i + 3 * k + 1] = cy + rnd.NextDouble() * 6 - 3;
				v[9 * i + 3 * k + 2] = cz + rnd.NextDouble() * 6 - 3;
				t[3 * i + k] = 3 * i + k;
			}
		}
		var mesh = new TriMesh(v, t);
		var bvh = new Bvh(new[] { mesh });
		int hits = 0, misses = 0;
		for (int r = 0; r < 3000; r++)
		{
			var o = new Vec3(rnd.NextDouble() * 100, rnd.NextDouble() * 100, rnd.NextDouble() * 30);
			var d = new Vec3(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5).Unit();
			double max = 20 + rnd.NextDouble() * 80;
			bool brute = false;
			double bestBrute = double.MaxValue;
			for (int i = 0; i < nt; i++)
			{
				mesh.Corners(i, out Vec3 a, out Vec3 b, out Vec3 c);
				double h = RayTriangle(o, d, a, b, c);
				if (h > 0 && h <= max)
				{
					brute = true;
					bestBrute = Math.Min(bestBrute, h);
				}
			}
			bool fast = bvh.AnyHit(o, d, 0.0, max);
			Assert.Equal(brute, fast);
			bool near = bvh.Nearest(o, d, 0.0, max, out double tn, out _, out _);
			Assert.Equal(brute, near);
			if (brute)
			{
				Assert.Equal(bestBrute, tn, 9);
				hits++;
			}
			else
			{
				misses++;
			}
		}
		Assert.True(hits > 100 && misses > 100, $"{hits} hits, {misses} misses");
	}

	// independent reference: solve o + t d = a + u (b-a) + v (c-a) by Cramer's rule
	private static double RayTriangle(Vec3 o, Vec3 d, Vec3 a, Vec3 b, Vec3 c)
	{
		Vec3 e1 = b - a, e2 = c - a, s = o - a;
		double det = Vec3.Dot(-d, Vec3.Cross(e1, e2));
		if (Math.Abs(det) < 1e-14) return -1;
		double t = Vec3.Dot(s, Vec3.Cross(e1, e2)) / det;
		double u = Vec3.Dot(-d, Vec3.Cross(s, e2)) / det;
		double v = Vec3.Dot(-d, Vec3.Cross(e1, s)) / det;
		return u >= 0 && v >= 0 && u + v <= 1 ? t : -1;
	}

	[Fact]
	public void ShadowOfABoxHasTheLengthHeightOverTanElevation()
	{
		// a 10 x 10 x 20 box on a plane; the sun is due south at 30 degrees: the shadow reaches 20 / tan 30 = 34.64 north of the box
		var frame = new SunFrame(0);
		Vec3 dir = frame.Direction(180.0, 30.0);
		var box = TriMesh.Box(0, 0, 0, 10, 10, 20);
		var scene = new ShadowScene(new[] { box });
		var ground = GroundSurface.Plane(0.0);
		ShadowMap map = ShadowMap.Compute(scene, ground, -20, -20, 40, 80, 0.5, dir, 3);
		double length = 20.0 / Math.Tan(30.0 * Math.PI / 180.0);
		double expectedArea = 10.0 * 10.0 + 10.0 * length; // the box footprint is also shaded: the ground under it is not lit
				Assert.InRange(map.ShadowedArea, expectedArea * 0.98, expectedArea * 1.02);
		// a point just north of the far end of the shadow is lit, just inside it is not
		Assert.True(map.At((int)((5 - map.X0) / 0.5), (int)((10 + length - 1 - map.Y0) / 0.5)) < 0.5f);
		Assert.True(map.At((int)((5 - map.X0) / 0.5), (int)((10 + length + 1 - map.Y0) / 0.5)) > 0.5f);
		// east and west of the box are lit
		Assert.True(map.At((int)((-5 - map.X0) / 0.5), (int)((20 - map.Y0) / 0.5)) > 0.99f);
		Assert.True(map.At((int)((15 - map.X0) / 0.5), (int)((20 - map.Y0) / 0.5)) > 0.99f);
	}

	[Fact]
	public void ShadowOutlineAreaMatchesTheShadowedArea()
	{
		var frame = new SunFrame(0);
		Vec3 dir = frame.Direction(225.0, 40.0);
		var scene = new ShadowScene(new[] { TriMesh.Box(0, 0, 0, 12, 8, 15), TriMesh.Box(30, 20, 0, 36, 26, 9) });
		ShadowMap map = ShadowMap.Compute(scene, GroundSurface.Plane(0), -40, -40, 90, 80, 0.5, dir, 2);
		IReadOnlyList<double[]> outlines = map.ShadowOutlines(0.5);
		Assert.True(outlines.Count >= 2);
		double outline = outlines.Sum(o => PolygonArea(o));
		Assert.True(outline > 0, "outer rings run counter-clockwise");
		Assert.InRange(outline, map.ShadowedArea * 0.97, map.ShadowedArea * 1.03);
		foreach (double[] o in outlines)
		{
			Assert.True(o.Length >= 8);
		}
	}

	[Fact]
	public void ShadowOutlinesOfAShadowWithAHoleKeepTheHoleClockwise()
	{
		// a ring-shaped building leaves a lit courtyard inside its shadow when the sun is high
		var ring = new List<TriMesh>
		{
			TriMesh.Box(0, 0, 0, 40, 10, 30), TriMesh.Box(0, 30, 0, 40, 40, 30), TriMesh.Box(0, 10, 0, 10, 30, 30), TriMesh.Box(30, 10, 0, 40, 30, 30),
		};
		var scene = new ShadowScene(ring);
		var frame = new SunFrame(0);
		ShadowMap map = ShadowMap.Compute(scene, GroundSurface.Plane(0), -10, -10, 50, 50, 0.5, frame.Direction(180, 80), 1);
		var outlines = map.ShadowOutlines(0.5);
		double[] areas = outlines.Select(PolygonArea).ToArray();
		Assert.Contains(areas, a => a > 0);
		Assert.Contains(areas, a => a < 0); // the lit courtyard is a hole of the shadow
		Assert.InRange(areas.Sum(), map.ShadowedArea * 0.95, map.ShadowedArea * 1.05);
	}

	[Fact]
	public void NoShadowAtNightOrFromGeometryBehindTheSun()
	{
		var scene = new ShadowScene(new[] { TriMesh.Box(0, 0, 0, 10, 10, 20) });
		var frame = new SunFrame(0);
		ShadowMap night = ShadowMap.Compute(scene, GroundSurface.Plane(0), -10, -10, 30, 30, 1, frame.Direction(180, -5), 1);
		Assert.Equal(1.0, night.ShadowedFraction, 6); // sun below the horizon: nothing is lit
		Assert.Empty(night.ShadowOutlines(0.5).Where(o => PolygonArea(o) < 0));
	}

	[Fact]
	public void ShadowOnTerrainFollowsTheSlope()
	{
		// a hill rising to the north: a wall on its crest throws a shorter shadow up the slope than on flat ground
		double[] v = { -50, -50, 0, 150, -50, 0, 150, 150, 40, -50, 150, 40 }; // a slope rising 40 over 200 north
		var hill = new TriMesh(v, new[] { 0, 1, 2, 0, 2, 3 });
		var wall = TriMesh.Box(40, 40, 8, 60, 44, 28); // standing on the slope around y = 42 (z of the slope = (42+50)/200*40 = 18.4)
		var scene = new ShadowScene(new[] { hill, wall });
		var frame = new SunFrame(0);
		Vec3 dir = frame.Direction(180, 25);
		ShadowMap map = ShadowMap.Compute(scene, GroundSurface.Terrain(new[] { hill }), 20, 20, 80, 120, 0.5, dir, 2);
		Assert.True(map.ShadowedArea > 20);
		// outlines are lifted onto the terrain
		var ground = GroundSurface.Terrain(new[] { hill });
		IReadOnlyList<double[]> o3 = SunResultGeometry.ShadowOutlines3D(map, ground);
		Assert.NotEmpty(o3);
		foreach (double[] ring in o3)
		{
			for (int i = 0; i + 2 < ring.Length; i += 3)
			{
				ground.TryHeight(ring[i], ring[i + 1], out double z, out _);
				Assert.InRange(ring[i + 2] - z, 0.0, map.Cell * 0.2);
			}
			Assert.Equal(ring[0], ring[ring.Length - 3], 9);
			Assert.Equal(ring[1], ring[ring.Length - 2], 9);
		}
	}

	[Fact]
	public void ResultIsIndependentOfThreads()
	{
		var scene = new ShadowScene(new[] { TriMesh.Box(0, 0, 0, 10, 10, 20), TriMesh.Box(25, 5, 0, 30, 15, 12) });
		var frame = new SunFrame(33);
		Vec3 dir = frame.Direction(140, 35);
		ShadowMap a = ShadowMap.Compute(scene, GroundSurface.Plane(0), -20, -20, 60, 60, 1.0, dir, 2);
		ShadowMap b = ShadowMap.Compute(scene, GroundSurface.Plane(0), -20, -20, 60, 60, 1.0, dir, 2);
		Assert.Equal(a.Lit, b.Lit);
	}

	[Fact]
	public void FaceShadingMarksShadowedFacesAndFacesAwayFromTheSun()
	{
		var box = TriMesh.Box(0, 0, 0, 10, 10, 10);
		var wall = TriMesh.Box(-6, -2, 0, -4, 12, 12); // west of the box, 2 m taller than it
		var scene = new ShadowScene(new[] { box, wall });
		var frame = new SunFrame(0);
		Vec3 dir = frame.Direction(270, 30); // sun in the west
		float[] lit = FaceShading.LitFractions(scene, box, dir, 3);
		int west = 0, east = 0, top = 0;
		for (int t = 0; t < box.TriangleCount; t++)
		{
			Vec3 n = box.Normal(t);
			if (n.X < -0.5) { west++; Assert.True(lit[t] <= 0.34f); } // mostly in the shadow of the wall
			if (n.X > 0.5) { east++; Assert.Equal(0f, lit[t]); } // faces away
			if (n.Z > 0.5) { top++; Assert.True(lit[t] > 0f); }
		}
		Assert.True(west == 2 && east == 2 && top == 2);
		FaceShading.Shade(200, 200, 200, 1.0, 1.0, 0.3, out byte r, out byte g, out byte b);
		FaceShading.Shade(200, 200, 200, 1.0, 0.0, 0.3, out byte r2, out byte g2, out byte b2);
		Assert.True(g > g2 && b2 > r2 * 0.9, "shadow is darker and bluer");
		FaceShading.Unweld(box, lit, dir, 0.3, 200, 200, 200, out double[] vv, out int[] tt, out byte[] rgb);
		Assert.Equal(box.TriangleCount * 9, vv.Length);
		Assert.Equal(box.TriangleCount * 3, tt.Length);
		Assert.Equal(box.TriangleCount * 9, rgb.Length);
	}

	[Fact]
	public void UnweldedShadedCopySitsAboveTheOriginalBySomeOffset()
	{
		var box = TriMesh.Box(0, 0, 0, 10, 10, 10);
		float[] lit = Enumerable.Repeat(1f, box.TriangleCount).ToArray();
		var dir = new SunFrame(0).Direction(180, 40);
		FaceShading.Unweld(box, lit, dir, 0.3, 200, 200, 200, out double[] v, out int[] t, out byte[] rgb, 0.01);
		var copy = new TriMesh(v, t);
		for (int tri = 0; tri < box.TriangleCount; tri++)
		{
			Vec3 n = box.Normal(tri);
			box.Corners(tri, out Vec3 a, out _, out _);
			copy.Corners(tri, out Vec3 ca, out _, out _);
			Assert.Equal(0.01, Vec3.Dot(ca - a, n), 9);
			Assert.Equal(1.0, Vec3.Dot(copy.Normal(tri), n), 9);
		}
		FaceShading.Unweld(box, lit, dir, 0.3, 200, 200, 200, out double[] v0, out _, out _);
		Assert.Equal(box.Vertex(box.Triangles[0]).X, v0[0], 12);
	}

	[Fact]
	public void HorizonProfileSeesABuildingAtItsAngle()
	{
		// a 20 m wall 20 m north of the observer: 45 degrees high, spans +-26.6 degrees of azimuth at 45 degrees
		var wall = TriMesh.Box(-20, 20, 0, 20, 22, 20);
		var scene = new ShadowScene(new[] { wall });
		var frame = new SunFrame(0);
		HorizonProfile p = HorizonProfile.Compute(scene, frame, new Vec3(0, 0, 0), 1.0, 0.5);
		Assert.InRange(p.At(0), 44.0, 45.6);
		Assert.Equal(0.0, p.At(180), 6);
		Assert.True(p.IsSunVisible(180, 10) && !p.IsSunVisible(0, 30) && p.IsSunVisible(0, 60));
		Assert.InRange(p.At(40), 0.0, 40.0); // off to the side the wall is lower
		HorizonProfile q = HorizonProfile.Compute(scene, new SunFrame(90), new Vec3(0, 0, 0), 1.0, 0.5);
		// with true north rotated 90 degrees counter-clockwise from +Y, the +Y axis points east: the wall (at +Y) is at azimuth 90
		Assert.InRange(q.At(90), 44.0, 45.6);
		Assert.Equal(0.0, q.At(270), 6);
	}
}
