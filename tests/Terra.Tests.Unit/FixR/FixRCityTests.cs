using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.City;
using Terra.Core;
using Terra.Tests.City;
using Terra.Tests.FixG;
using Terra.Tests.FixL;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M8 (round buildings become boxes) and M9 (--crs is ignored when the file has a coordinate system).</summary>
[Collection("CitySerial")]
public class FixRCityTests
{
	private static CityCloud Discs(IEnumerable<(double cx, double cy, double rx, double ry, double h)> shapes, double w, double d, int seed = 7)
	{
		Random rng = new Random(seed);
		CityCloud c = new CityCloud(200000);
		for (double x = 0.0; x <= w; x += 0.5)
		{
			for (double y = 0.0; y <= d; y += 0.5)
			{
				c.Add(x + (rng.NextDouble() - 0.5) * 0.04, y + (rng.NextDouble() - 0.5) * 0.04, 30.0 + (rng.NextDouble() - 0.5) * 0.06, LasClass.Ground);
			}
		}
		foreach ((double cx, double cy, double rx, double ry, double h) s in shapes)
		{
			int n = (int)(Math.PI * s.rx * s.ry * 6.0);
			for (int i = 0; i < n; i++)
			{
				double rr = Math.Sqrt(rng.NextDouble());
				double t = rng.NextDouble() * 2.0 * Math.PI;
				c.Add(s.cx + s.rx * rr * Math.Cos(t) + (rng.NextDouble() - 0.5) * 0.04, s.cy + s.ry * rr * Math.Sin(t) + (rng.NextDouble() - 0.5) * 0.04, 30.0 + s.h + (rng.NextDouble() - 0.5) * 0.06, LasClass.Building);
			}
		}
		c.Crs = "EPSG:32633";
		return c;
	}

	private static CityObject Nearest(CityResult r, double x, double y)
	{
		return r.Model.Objects.Where(o => o.Kind == CityKind.Building).OrderBy(o => Math.Abs(o.Footprint.Centroid.X + r.Model.OriginX - x) + Math.Abs(o.Footprint.Centroid.Y + r.Model.OriginY - y)).First();
	}

	[Theory]
	[InlineData(4.0)]
	[InlineData(6.0)]
	[InlineData(8.0)]
	[InlineData(10.0)]
	[InlineData(15.0)]
	[InlineData(25.0)]
	public void ARoundBuildingKeepsItsAreaWithin5PercentAndIsNotABox(double radius)
	{
		double cx = radius + 10.0, cy = radius + 10.0;
		CityCloud c = Discs(new[] { (cx, cy, radius, radius, 12.0) }, 2 * radius + 20.0, 2 * radius + 20.0);
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject b = Nearest(r, cx, cy);
		double truth = Math.PI * radius * radius;
		double area = Math.Abs(b.Footprint.Area);
		Assert.True(Math.Abs(area - truth) / truth < 0.05, "radius " + radius + ": area " + area.ToString("0.0") + " vs " + truth.ToString("0.0"));
		Assert.True(b.Footprint.Outer.Length >= 8, "radius " + radius + ": " + b.Footprint.Outer.Length + " corners, a round plan stays round");
	}

	[Fact]
	public void AnEllipseKeepsItsAreaAndSeveralCorners()
	{
		CityCloud c = Discs(new[] { (30.0, 18.0, 20.0, 8.0, 10.0) }, 60.0, 36.0);
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject b = Nearest(r, 30.0, 18.0);
		double truth = Math.PI * 20.0 * 8.0;
		Assert.True(Math.Abs(Math.Abs(b.Footprint.Area) - truth) / truth < 0.06, "ellipse area " + b.Footprint.Area);
		Assert.True(b.Footprint.Outer.Length >= 8);
	}

	[Fact]
	public void ARectangularBuildingStillSnapsToFourCornersAndItsRealArea()
	{
		CityCloud c = new CityCloud(100000);
		Random rng = new Random(3);
		for (double x = 0.0; x <= 60.0; x += 0.5)
		{
			for (double y = 0.0; y <= 40.0; y += 0.5)
			{
				c.Add(x, y, 30.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Ground);
			}
		}
		for (double x = 20.0; x < 36.0; x += 0.4)
		{
			for (double y = 12.0; y < 24.0; y += 0.4)
			{
				c.Add(x, y, 42.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Building);
			}
		}
		c.Crs = "EPSG:32633";
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject b = Nearest(r, 28.0, 18.0);
		Assert.Equal(4, b.Footprint.Outer.Length);
		Assert.True(Math.Abs(Math.Abs(b.Footprint.Area) - 192.0) / 192.0 < 0.03, b.Footprint.Area.ToString());
	}

	[Fact]
	public void AnLShapedAndAUShapedBuildingAreNotTakenForRoundOnes()
	{
		CityCloud c = new CityCloud(100000);
		Random rng = new Random(11);
		for (double x = 0.0; x <= 100.0; x += 0.5)
		{
			for (double y = 0.0; y <= 60.0; y += 0.5)
			{
				c.Add(x, y, 30.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Ground);
			}
		}
		void Box(double x0, double x1, double y0, double y1)
		{
			for (double x = x0; x < x1; x += 0.4)
			{
				for (double y = y0; y < y1; y += 0.4)
				{
					c.Add(x, y, 38.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Building);
				}
			}
		}
		Box(10.0, 30.0, 10.0, 20.0);
		Box(10.0, 20.0, 20.0, 40.0);
		Box(60.0, 72.0, 10.0, 40.0);
		Box(72.0, 80.0, 10.0, 18.0);
		Box(80.0, 92.0, 10.0, 40.0);
		c.Crs = "EPSG:32633";
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject l = Nearest(r, 17.0, 20.0);
		Assert.Equal(6, l.Footprint.Outer.Length);
		Assert.True(Math.Abs(Math.Abs(l.Footprint.Area) - 400.0) / 400.0 < 0.05, l.Footprint.Area.ToString());
		CityObject u = Nearest(r, 76.0, 27.0);
		Assert.True(u.Footprint.Outer.Length == 8, u.Footprint.Outer.Length + " corners: " + string.Join(" ", u.Footprint.Outer.Select(p => "(" + p.X.ToString("0.0") + "," + p.Y.ToString("0.0") + ")")) + " of " + r.Model.Objects.Count + " objects");
		Assert.True(Math.Abs(Math.Abs(u.Footprint.Area) - 784.0) / 784.0 < 0.06, u.Footprint.Area.ToString());
	}

	[Fact]
	public void AFlatRoofWhoseWallsGaveTwentyTimesMoreReturnsThanItsRoofIsStillAFlatRoof()
	{
		CityCloud c = new CityCloud(200000);
		Random rng = new Random(23);
		for (double x = 0.0; x <= 60.0; x += 0.5)
		{
			for (double y = 0.0; y <= 50.0; y += 0.5)
			{
				c.Add(x, y, 30.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Ground);
			}
		}
		int roof = 0, wall = 0;
		for (double x = 20.0; x <= 35.0; x += 0.4)
		{
			for (double y = 15.0; y <= 30.0; y += 0.4)
			{
				c.Add(x, y, 42.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Building);
				roof++;
			}
		}
		for (double t = 0.0; t <= 15.0; t += 0.25)
		{
			foreach ((double wx, double wy) in new[] { (20.0 + t, 15.0), (20.0 + t, 30.0), (20.0, 15.0 + t), (35.0, 15.0 + t) })
			{
				for (double z = 30.0; z < 42.0; z += 0.1)
				{
					c.Add(wx + (rng.NextDouble() - 0.5) * 0.04, wy + (rng.NextDouble() - 0.5) * 0.04, z, LasClass.Building);
					wall++;
				}
			}
		}
		Assert.True(wall > 15 * roof, wall + " wall returns, " + roof + " roof returns");
		c.Crs = "EPSG:32633";
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject b = Nearest(r, 27.5, 22.5);
		Assert.Equal(RoofType.Flat, b.Roof.Type);
		Assert.DoesNotContain(r.Messages, m => m.Code == "W903");
		Assert.True(Math.Abs(b.Height - 12.0) < 0.6, "height " + b.Height);
	}

	[Fact]
	public void ATShapedBuildingKeepsItsCorners()
	{
		CityCloud c = new CityCloud(100000);
		Random rng = new Random(5);
		for (double x = 0.0; x <= 70.0; x += 0.5)
		{
			for (double y = 0.0; y <= 50.0; y += 0.5)
			{
				c.Add(x, y, 30.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Ground);
			}
		}
		void Box(double x0, double x1, double y0, double y1)
		{
			for (double x = x0; x < x1; x += 0.4)
			{
				for (double y = y0; y < y1; y += 0.4)
				{
					c.Add(x, y, 38.0 + (rng.NextDouble() - 0.5) * 0.04, LasClass.Building);
				}
			}
		}
		Box(10.0, 40.0, 30.0, 38.0);
		Box(21.0, 29.0, 8.0, 30.0);
		c.Crs = "EPSG:32633";
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions() });
		CityObject b = Nearest(r, 25.0, 30.0);
		Assert.Equal(8, b.Footprint.Outer.Length);
		Assert.True(Math.Abs(Math.Abs(b.Footprint.Area) - 416.0) / 416.0 < 0.04, b.Footprint.Area.ToString());
	}

	// ---------------- M9
	private static string WriteFile(string dir, string name, int? epsg)
	{
		PlaceFixture place = CityFixtures.Places.First(p => p.Id == "nl-utrecht");
		PointSet all = CityFixtures.ToFilePoints(CityFixtures.PlaceCloud(place, out SynthScene _), place);
		string path = Path.Combine(dir, name);
		LasTestWriter.Write(path, all, epsg);
		return path;
	}

	[Fact]
	public void ATypedCrsIsHonouredOverTheFilesAndSaysWhichWonAndWhy()
	{
		string dir = FixLKit.NewFolder("fixr-m9");
		try
		{
			string las = WriteFile(dir, "tile.las", 28992);
			var same = FixLKit.Run(dir, "city", las, "--crs", "EPSG:28992", "--out", "same.json");
			Assert.True(same.Code == 0, same.Out + same.Err);
			Assert.DoesNotContain("W1221", same.Out + same.Err);
			var other = FixLKit.Run(dir, "city", las, "--crs", "EPSG:32631", "--out", "other.json");
			Assert.True(other.Code == 0, other.Out + other.Err);
			string text = other.Out + other.Err;
			Assert.Contains("W1221", text);
			Assert.Contains("28992", text);
			Assert.Contains("32631", text);
			Assert.Contains("\"crs\": \"EPSG:32631\"", File.ReadAllText(Path.Combine(dir, "other.json")).Replace("\"crs\":\"", "\"crs\": \""));
			Assert.Contains("\"crs\": \"EPSG:28992\"", File.ReadAllText(Path.Combine(dir, "same.json")).Replace("\"crs\":\"", "\"crs\": \""));
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Theory]
	[InlineData("EPSG:99999")]
	[InlineData("foo")]
	[InlineData("EPSG:abc")]
	public void AnUnknownCrsIsNamedAsUnknownWhetherOrNotTheFileHasOne(string crs)
	{
		string dir = FixLKit.NewFolder("fixr-m9b");
		try
		{
			foreach (int? epsg in new int?[] { 28992, null })
			{
				string las = WriteFile(dir, "t" + (epsg.HasValue ? "crs" : "nocrs") + ".las", epsg);
				var r = FixLKit.Run(dir, "city", las, "--crs", crs);
				Assert.NotEqual(0, r.Code);
				string text = r.Out + r.Err;
				Assert.Contains("E1222", text);
				Assert.Contains(crs, text);
				Assert.DoesNotContain("E201", text);
			}
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void AFileWithoutACrsStillTakesTheTypedOneWithoutAWarning()
	{
		string dir = FixLKit.NewFolder("fixr-m9c");
		try
		{
			string las = WriteFile(dir, "plain.las", null);
			var r = FixLKit.Run(dir, "city", las, "--crs", "EPSG:28992");
			Assert.True(r.Code == 0, r.Out + r.Err);
			Assert.DoesNotContain("W1221", r.Out + r.Err);
			var none = FixLKit.Run(dir, "city", las);
			Assert.NotEqual(0, none.Code);
			Assert.Contains("E201", none.Out + none.Err);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}
}
