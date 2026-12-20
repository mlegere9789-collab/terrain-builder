using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m5: the city model, and its geometry hash, do not depend on the order in which the point files are named, nor on how the points are shared out between the files.</summary>
[Collection("CitySerial")]
public sealed class CityOrderTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-co-" + Guid.NewGuid().ToString("N"));

	public CityOrderTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private static PointSet Part(PointSet ps, Func<int, bool> take)
	{
		PointSet o = new PointSet();
		for (int i = 0; i < ps.Count; i++)
		{
			if (take(i))
			{
				o.Add(ps.X[i], ps.Y[i], ps.Z[i], ps.Class[i], ps.ReturnNumber[i], ps.NumberOfReturns[i], ps.Intensity[i]);
			}
		}
		return o;
	}

	private static string Hash(string output)
	{
		Match m = Regex.Match(output, "Geometry hash: ([0-9a-f]{32,64})", RegexOptions.CultureInvariant);
		Assert.True(m.Success, output);
		return m.Groups[1].Value;
	}

	[Theory]
	[InlineData("nl-utrecht", "EPSG:28992")]
	[InlineData("ch-bern", "EPSG:2056")]
	public void TheHashIsTheSameInEveryOrderAndForEverySplitOfThePoints(string placeId, string crs)
	{
		PlaceFixture place = CityFixtures.Places.First(p => p.Id == placeId);
		PointSet all = CityFixtures.ToFilePoints(CityFixtures.PlaceCloud(place, out SynthScene _), place);
		int epsg = int.Parse(crs.Substring(5));
		int half = all.Count / 2;
		string full = Path.Combine(_dir, "full.las");
		string h0 = Path.Combine(_dir, "half0.las");
		string h1 = Path.Combine(_dir, "half1.las");
		string ev = Path.Combine(_dir, "even.las");
		string od = Path.Combine(_dir, "odd.las");
		LasTestWriter.Write(full, all, epsg);
		LasTestWriter.Write(h0, Part(all, i => i < half), epsg);
		LasTestWriter.Write(h1, Part(all, i => i >= half), epsg);
		LasTestWriter.Write(ev, Part(all, i => i % 2 == 0), epsg);
		LasTestWriter.Write(od, Part(all, i => i % 2 == 1), epsg);
		string Run(params string[] files)
		{
			(int code, string output, string error) = TestKit.RunTerra(new[] { "city" }.Concat(files).ToArray());
			Assert.True(code == 0, output + error);
			return Hash(output);
		}
		string whole = Run(full);
		Assert.Equal(whole, Run(h0, h1));
		Assert.Equal(whole, Run(h1, h0));
		Assert.Equal(whole, Run(ev, od));
		Assert.Equal(whole, Run(od, ev));
	}

	[Fact]
	public void ThePointsEnterTheCloudInOneCanonicalOrder()
	{
		PlaceFixture place = CityFixtures.Places.First(p => p.Id == "nl-utrecht");
		PointSet all = CityFixtures.ToFilePoints(CityFixtures.PlaceCloud(place, out SynthScene _), place);
		PointSet rev = Part(all, i => true);
		Array.Reverse(rev.X, 0, rev.Count);
		Array.Reverse(rev.Y, 0, rev.Count);
		Array.Reverse(rev.Z, 0, rev.Count);
		Array.Reverse(rev.Class, 0, rev.Count);
		Array.Reverse(rev.ReturnNumber, 0, rev.Count);
		Array.Reverse(rev.NumberOfReturns, 0, rev.Count);
		Array.Reverse(rev.Intensity, 0, rev.Count);
		CityCloud a = CityCloud.FromPointSet(all, 1.0, 1.0, place.Crs);
		CityCloud b = CityCloud.FromPointSet(rev, 1.0, 1.0, place.Crs);
		Assert.Equal(a.Count, b.Count);
		for (int i = 0; i < a.Count; i++)
		{
			Assert.Equal(a.X[i], b.X[i]);
			Assert.Equal(a.Y[i], b.Y[i]);
			Assert.Equal(a.Z[i], b.Z[i]);
		}
		for (int i = 1; i < a.Count; i++)
		{
			Assert.True(a.X[i - 1] <= a.X[i], "not sorted at " + i);
		}
	}
}
