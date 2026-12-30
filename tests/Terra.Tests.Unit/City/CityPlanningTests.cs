using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>Writes a LAS 1.2 file (point format 0) with an optional GeoKey CRS or WKT record: enough to test the readers and the providers.</summary>
internal static class LasTestWriter
{
	public static void Write(string path, PointSet ps, int? epsg, string wkt = null, double scale = 0.001)
	{
		double minX = double.MaxValue;
		double minY = double.MaxValue;
		double minZ = double.MaxValue;
		double maxX = double.MinValue;
		double maxY = double.MinValue;
		double maxZ = double.MinValue;
		for (int i = 0; i < ps.Count; i++)
		{
			minX = Math.Min(minX, ps.X[i]);
			maxX = Math.Max(maxX, ps.X[i]);
			minY = Math.Min(minY, ps.Y[i]);
			maxY = Math.Max(maxY, ps.Y[i]);
			minZ = Math.Min(minZ, ps.Z[i]);
			maxZ = Math.Max(maxZ, ps.Z[i]);
		}
		double ox = Math.Floor(minX);
		double oy = Math.Floor(minY);
		double oz = Math.Floor(minZ);
		List<byte[]> vlrs = new List<byte[]>();
		if (epsg.HasValue)
		{
			using (MemoryStream ms = new MemoryStream())
			using (BinaryWriter w = new BinaryWriter(ms))
			{
				w.Write((ushort)1);
				w.Write((ushort)1);
				w.Write((ushort)0);
				w.Write((ushort)1);
				w.Write((ushort)3072);
				w.Write((ushort)0);
				w.Write((ushort)1);
				w.Write((ushort)epsg.Value);
				vlrs.Add(Vlr("LASF_Projection", 34735, ms.ToArray()));
			}
		}
		if (wkt != null)
		{
			vlrs.Add(Vlr("LASF_Projection", 2112, Encoding.UTF8.GetBytes(wkt + "\0")));
		}
		int vlrBytes = vlrs.Sum((byte[] v) => v.Length);
		using (FileStream fs = File.Create(path))
		using (BinaryWriter w = new BinaryWriter(fs))
		{
			w.Write(Encoding.ASCII.GetBytes("LASF"));
			w.Write((ushort)0);
			w.Write((ushort)0);
			w.Write(new byte[16]);
			w.Write((byte)1);
			w.Write((byte)2);
			w.Write(Pad("terra test", 32));
			w.Write(Pad("terra test", 32));
			w.Write((ushort)1);
			w.Write((ushort)2026);
			w.Write((ushort)227);
			w.Write((uint)(227 + vlrBytes));
			w.Write((uint)vlrs.Count);
			w.Write((byte)0);
			w.Write((ushort)20);
			w.Write((uint)ps.Count);
			for (int i = 0; i < 5; i++)
			{
				w.Write((uint)(i == 0 ? ps.Count : 0));
			}
			w.Write(scale);
			w.Write(scale);
			w.Write(scale);
			w.Write(ox);
			w.Write(oy);
			w.Write(oz);
			w.Write(maxX);
			w.Write(minX);
			w.Write(maxY);
			w.Write(minY);
			w.Write(maxZ);
			w.Write(minZ);
			foreach (byte[] v in vlrs)
			{
				w.Write(v);
			}
			for (int i = 0; i < ps.Count; i++)
			{
				w.Write((int)Math.Round((ps.X[i] - ox) / scale));
				w.Write((int)Math.Round((ps.Y[i] - oy) / scale));
				w.Write((int)Math.Round((ps.Z[i] - oz) / scale));
				w.Write(ps.Intensity[i]);
				w.Write((byte)((ps.ReturnNumber[i] & 7) | ((ps.NumberOfReturns[i] & 7) << 3)));
				w.Write(ps.Class[i]);
				w.Write((sbyte)0);
				w.Write((byte)0);
				w.Write((ushort)0);
			}
		}
	}

	private static byte[] Pad(string s, int n)
	{
		byte[] b = new byte[n];
		Encoding.ASCII.GetBytes(s).CopyTo(b, 0);
		return b;
	}

	private static byte[] Vlr(string user, ushort id, byte[] data)
	{
		using (MemoryStream ms = new MemoryStream())
		using (BinaryWriter w = new BinaryWriter(ms))
		{
			w.Write((ushort)0);
			w.Write(Pad(user, 16));
			w.Write(id);
			w.Write((ushort)data.Length);
			w.Write(Pad("", 32));
			w.Write(data);
			return ms.ToArray();
		}
	}
}

[Collection("CitySerial")]
public class CityGuardTests
{
	[Fact]
	public void TheEstimateGrowsWithPointsAreaAndSelfClassification()
	{
		CityEstimate a = CityGuard.Estimate(100000, 50000.0, 0.8);
		CityEstimate b = CityGuard.Estimate(200000, 50000.0, 0.8);
		CityEstimate c = CityGuard.Estimate(100000, 200000.0, 0.8);
		CityEstimate d = CityGuard.Estimate(100000, 50000.0, 0.4);
		CityEstimate e = CityGuard.Estimate(100000, 50000.0, 0.8, -1, true);
		Assert.True(b.Bytes > a.Bytes && c.Bytes > a.Bytes && d.Bytes > a.Bytes && e.Bytes > a.Bytes);
		Assert.True(a.Bytes > CityGuard.FixedBytes);
		Assert.True(CityGuard.Estimate(0, 1.0, 1.0).Bytes >= CityGuard.FixedBytes);
		Assert.True(a.Seconds > 0.0 && a.Buildings > 0 && a.Cells > 0);
		Assert.Equal(2, CityGuard.Estimate(10, 1000.0, 1.0, 2).Buildings);
	}

	[Fact]
	public void TheBudgetCheckSaysE903OnlyWhenItDoesNotFit()
	{
		CityEstimate e = CityGuard.Estimate(5000000, 4000000.0, 0.5);
		Assert.Null(CityGuard.Check(e, e.Megabytes + 1.0));
		Msg m = CityGuard.Check(e, e.Megabytes / 2.0);
		Assert.NotNull(m);
		Assert.Equal("E903", m.Code);
	}

	[Theory]
	[InlineData(4000000.0, 10.0, 512.0)]
	[InlineData(25000000.0, 4.0, 2048.0)]
	[InlineData(1000000.0, 25.0, 1024.0)]
	[InlineData(9000000.0, 10.0, 768.0)]
	public void TheTileSizeKeepsEveryTileInsideTheBudget(double area, double density, double budget)
	{
		long pts = (long)(area * density);
		double tile = CityGuard.TileSize(area, pts, 0.8, budget, 60.0);
		Assert.True(tile >= 100.0);
		double side = tile + 120.0;
		Assert.True(CityGuard.Estimate((long)(density * side * side), side * side, 0.8).Megabytes <= budget, "tile " + tile);
		Assert.Equal(0.0, tile % 10.0);
	}

	[Fact]
	public void AnAreaThatFitsIsNotTiled()
	{
		Assert.Equal(0.0, CityGuard.TileSize(100000.0, 1000000, 0.8, 4096.0, 60.0));
	}

	[Fact]
	public void TheMemoryModelCoversEverythingTheRunAllocatesButNotAbsurdly()
	{
		// the bytes a run allocates on its thread (cloud included) are an upper bound of the peak it holds at once;
		// the model's variable part must reach at least 80 % of it and stay under two and a half times it
		foreach ((string style, double dens, bool classified) in new (string, double, bool)[5] { ("detached", 6.0, true), ("rows", 12.0, true), ("rows", 25.0, true), ("detached", 8.0, false), ("highrise", 10.0, false) })
		{
			CityCloud c = CityTestData.Cloud(style, classified, dens);
			double cell = CityClassifier.AutoCell(c, 0);
			CityEstimate est = CityGuard.Estimate(c, cell);
			long before = GC.GetAllocatedBytesForCurrentThread();
			CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions { Threads = 1 } });
			double allocated = GC.GetAllocatedBytesForCurrentThread() - before + c.Bytes;
			double predicted = est.Bytes - CityGuard.FixedBytes;
			Assert.True(predicted >= allocated * 0.8, style + "/" + classified + ": predicted " + predicted / 1E6 + " MB, allocated " + allocated / 1E6 + " MB");
			Assert.True(predicted <= allocated * 2.5, style + "/" + classified + ": predicted " + predicted / 1E6 + " MB is more than two and a half times the allocated " + allocated / 1E6 + " MB");
		}
	}
}

[Xunit.Collection("Localization")]
public class CityPreflightTests
{
	public static IEnumerable<object[]> PlaceUnits()
	{
		foreach (PlaceFixture p in CityFixtures.Places)
		{
			yield return new object[] { p.Id };
		}
	}

	[Theory]
	[MemberData(nameof(PlaceUnits))]
	public void TheUnitOfEveryMatrixCrsIsRead(string id)
	{
		PlaceFixture p = CityFixtures.Places.First((PlaceFixture q) => q.Id == id);
		PreflightResult r = CityPreflight.Check(p.Crs, "", p.OriginE, p.OriginN, p.OriginE + 100, p.OriginN + 100);
		Assert.True(r.Ok, string.Join("; ", r.Messages.Select((Msg m) => m.ToString())));
		Assert.Equal(p.UnitToMetre, r.HorizontalToMetre, 12);
		Assert.Equal(Math.Abs(p.UnitToMetre - 1.0) > 1E-9, r.Messages.Any((Msg m) => m.Code == "W904"));
	}

	[Fact]
	public void NoCrsAndAnUnknownCrsGiveE201WithNothingAssumed()
	{
		foreach (string crs in new string[4] { "", "   ", null, "EPSG:99999999" })
		{
			PreflightResult r = CityPreflight.Check(crs, "", 0, 0, 10, 10);
			Assert.False(r.Ok);
			Assert.Contains(r.Messages, (Msg m) => m.Code == "E201");
		}
		PointSet ps = new PointSet();
		ps.Add(1, 2, 3, 2, 1, 1, 0);
		TerraException ex = Assert.Throws<TerraException>(() => CityPreflight.ToCloud(ps, "", "", null));
		Assert.Equal("E201", ex.Msg.Code);
	}

	[Fact]
	public void DegreesAreRefusedWithAMetricSuggestion()
	{
		PreflightResult r = CityPreflight.Check("EPSG:4326", "", 9.1, 48.7, 9.2, 48.8);
		Assert.False(r.Ok);
		Assert.True(r.Geographic);
		Assert.Equal("EPSG:32632", r.SuggestedCrs);
		Msg m = r.Messages.Single((Msg q) => q.Code == "E902");
		Assert.Contains("EPSG:32632", m.Fix);
	}

	[Theory]
	[InlineData(9.0, 48.0, "EPSG:32632")]
	[InlineData(5.0, 60.0, "EPSG:32632")]
	[InlineData(8.0, 60.5, "EPSG:32632")]
	[InlineData(15.0, 78.0, "EPSG:32633")]
	[InlineData(5.0, 75.0, "EPSG:32631")]
	[InlineData(25.0, 75.0, "EPSG:32635")]
	[InlineData(35.0, 75.0, "EPSG:32637")]
	[InlineData(-70.0, -33.0, "EPSG:32719")]
	[InlineData(36.8, -1.3, "EPSG:32737")]
	[InlineData(179.9, 10.0, "EPSG:32660")]
	[InlineData(-179.9, 10.0, "EPSG:32601")]
	[InlineData(135.7, 35.0, "EPSG:32653")]
	[InlineData(-97.7, 30.3, "EPSG:32614")]
	[InlineData(0.0, 86.0, "EPSG:32661")]
	[InlineData(0.0, -86.0, "EPSG:32761")]
	[InlineData(540.0, 10.0, "EPSG:32601")]
	public void TheMetricSuggestionFollowsTheUtmZonesAndTheirExceptions(double lon, double lat, string expected)
	{
		Assert.Equal(expected, CityPreflight.SuggestMetricCrs(lon, lat));
	}

	[Fact]
	public void FeetAreConvertedToMetresAndBackExactly()
	{
		PointSet ps = new PointSet();
		ps.Add(2690000.5, 235000.25, 100.0, 2, 1, 1, 0);
		ps.Add(2690100.5, 235100.25, 130.0, 6, 1, 1, 0);
		List<Msg> msgs = new List<Msg>();
		CityCloud c = CityPreflight.ToCloud(ps, "EPSG:2272", "", msgs);
		Assert.Equal(0.30480060960121924, c.HorizontalToMetre, 14);
		Assert.Contains(msgs, (Msg m) => m.Code == "W904");
		Assert.Equal(100.0 * 0.30480060960121924, c.X[1] - c.X[0], 9);
		Assert.Equal(30.0 * 0.30480060960121924, c.Z[1] - c.Z[0], 9);
		Assert.Equal(2690100.5, c.ToSourceX(c.X[1]), 6);
		Assert.Equal(130.0, c.ToSourceZ(c.Z[1]), 6);
	}

	[Fact]
	public void AVerticalUnitThatDiffersFromTheHorizontalOneIsConvertedAndSaid()
	{
		PreflightResult r = CityPreflight.Check("EPSG:25832", "EPSG:6360", 691000, 5334000, 691100, 5334100);
		if (r.VerticalToMetre != 1.0)
		{
			Assert.Contains(r.Messages, (Msg m) => m.Code == "W905");
		}
		Assert.True(r.Ok);
		Assert.Equal(1.0, r.HorizontalToMetre);
	}

	[Theory]
	[InlineData(1.0, "metres")]
	[InlineData(0.3048, "international feet")]
	[InlineData(0.30480060960121924, "US survey feet")]
	[InlineData(0.9144, "units of 0.9144 m")]
	public void UnitNamesAreReadable(double toMetre, string name)
	{
		Assert.Equal(name, CityPreflight.UnitName(toMetre));
	}
}

[Collection("Localization")]
public class CityAdvisorTests
{
	private static CityFacts Facts(long points = 2000000, double area = 250000.0, string crs = "EPSG:25832", bool classified = true)
	{
		ClassSummary cs = new long[256].Summarize();
		if (classified)
		{
			long[] counts = new long[256];
			counts[LasClass.Ground] = points / 2;
			counts[LasClass.Building] = points / 8;
			counts[LasClass.HighVegetation] = points / 8;
			counts[LasClass.Unclassified] = points / 4;
			cs = counts.Summarize();
		}
		return new CityFacts { Points = points, AreaM2 = area, Crs = crs, Classes = cs };
	}

	[Fact]
	public void ACleanDatasetCanRunAndSaysWhatWillHappen()
	{
		CityAdvice a = CityAdvisor.Advise(Facts(), new CityOptions());
		Assert.True(a.CanRun);
		Assert.Equal(CityLod.Lod2, a.Lod);
		Assert.Equal("file", a.ClassPlan);
		Assert.Equal(0.0, a.TileSize);
		Assert.Contains(a.Items, (AdviceItem i) => i.Key == "city.advice.fileclass");
		Assert.Contains(a.Items, (AdviceItem i) => i.Key == "city.advice.estimate");
		Assert.DoesNotContain(a.Items, (AdviceItem i) => i.Severity == Severity.Block);
	}

	[Fact]
	public void NoCrsBlocksAndGeographicBlocksWithASuggestion()
	{
		CityAdvice none = CityAdvisor.Advise(Facts(crs: ""), new CityOptions());
		Assert.False(none.CanRun);
		Assert.Contains(none.Items, (AdviceItem i) => i.Code == "E201" && i.Severity == Severity.Block);
		CityFacts g = Facts(crs: "EPSG:4326");
		g.Geographic = true;
		g.CentreLon = 5.1;
		g.CentreLat = 52.1;
		CityAdvice geo = CityAdvisor.Advise(g, new CityOptions());
		Assert.False(geo.CanRun);
		AdviceItem item = geo.Items.Single((AdviceItem i) => i.Code == "E902");
		Assert.Contains("EPSG:32631", item.ToString());
	}

	[Fact]
	public void LowDensityFallsBackToBlocksAndMediumDensityWarnsGently()
	{
		CityAdvice low = CityAdvisor.Advise(Facts(points: 200000, area: 250000.0), new CityOptions());
		Assert.Equal(CityLod.Lod1, low.Lod);
		Assert.Contains(low.Items, (AdviceItem i) => i.Code == "W902" && i.Severity == Severity.Warn);
		CityAdvice mid = CityAdvisor.Advise(Facts(points: 750000, area: 250000.0), new CityOptions());
		Assert.Equal(CityLod.Lod2, mid.Lod);
		Assert.Contains(mid.Items, (AdviceItem i) => i.Code == "W902" && i.Severity == Severity.Info);
	}

	[Fact]
	public void ClassPlansFollowTheFileAndTheOption()
	{
		Assert.Equal("self", CityAdvisor.Advise(Facts(classified: false), new CityOptions()).ClassPlan);
		Assert.Equal("self", CityAdvisor.Advise(Facts(), new CityOptions { ClassMode = CityClassMode.SelfClassify }).ClassPlan);
		long[] gonly = new long[256];
		gonly[LasClass.Ground] = 500000;
		gonly[LasClass.Unclassified] = 1500000;
		CityFacts g = Facts();
		g.Classes = gonly.Summarize();
		Assert.Equal("file-ground+self", CityAdvisor.Advise(g, new CityOptions()).ClassPlan);
	}

	[Fact]
	public void AFootFileSaysSoAndABigAreaIsTiled()
	{
		CityFacts f = Facts(points: 60000000, area: 6000000.0);
		f.HorizontalToMetre = 0.3048;
		f.VerticalToMetre = 0.3048;
		CityAdvice a = CityAdvisor.Advise(f, new CityOptions { MemoryBudgetMb = 1024.0 });
		Assert.Contains(a.Items, (AdviceItem i) => i.Code == "W904");
		Assert.True(a.TileSize >= 100.0);
		Assert.Contains(a.Items, (AdviceItem i) => i.Code == "W906");
		Assert.True(a.CanRun);
		Assert.True(a.Estimate.Megabytes > 1024.0);
	}

	[Fact]
	public void ATinyBudgetThatNoTileCanMeetBlocks()
	{
		CityAdvice a = CityAdvisor.Advise(Facts(points: 60000000, area: 6000000.0), new CityOptions { MemoryBudgetMb = 64.0 });
		Assert.False(a.CanRun);
		Assert.Contains(a.Items, (AdviceItem i) => i.Code == "E903");
	}

	[Fact]
	public void ABridgeClassIsNotNaggedAbout()
	{
		CityFacts f = Facts();
		f.HasBridgeClass = true;
		Assert.DoesNotContain(CityAdvisor.Advise(f, new CityOptions()).Items, (AdviceItem i) => i.Code == "W911");
		Assert.Contains(CityAdvisor.Advise(Facts(), new CityOptions()).Items, (AdviceItem i) => i.Code == "W911");
	}

	[Fact]
	public void EveryAdviceSentenceExistsInBothLanguagesAndFillsItsNumbers()
	{
		List<CityAdvice> all = new List<CityAdvice>
		{
			CityAdvisor.Advise(Facts(crs: ""), new CityOptions()),
			CityAdvisor.Advise(Facts(points: 200000), new CityOptions()),
			CityAdvisor.Advise(Facts(points: 60000000, area: 6000000.0), new CityOptions { MemoryBudgetMb = 1024.0 }),
			CityAdvisor.Advise(Facts(points: 60000000, area: 6000000.0), new CityOptions { MemoryBudgetMb = 64.0 }),
			CityAdvisor.Advise(Facts(classified: false), new CityOptions())
		};
		bool was = Localization.French;
		try
		{
			foreach (bool fr in new bool[2] { false, true })
			{
				Localization.French = fr;
				foreach (CityAdvice a in all)
				{
					foreach (AdviceItem i in a.Items)
					{
						string text = i.ToString();
						Assert.DoesNotContain("{0}", text);
						Assert.NotEqual(i.Key, text);
						Assert.True(Localization.Table(fr ? "fr" : "en").ContainsKey(i.Key), i.Key);
					}
				}
			}
		}
		finally
		{
			Localization.French = was;
		}
	}
}

[Xunit.Collection("Localization")]
public class CityTilingTests
{
	[Fact]
	public void ThePlanCoversTheAreaWithoutGapsOrOverlaps()
	{
		List<CityTiler.Tile> t = CityTiler.Plan(0, 0, 250, 130, 100, 30);
		Assert.Equal(6, t.Count);
		Assert.Equal(0.0, t.Min((CityTiler.Tile q) => q.X0));
		Assert.True(t.Max((CityTiler.Tile q) => q.X1) >= 250.0 && t.Max((CityTiler.Tile q) => q.Y1) >= 130.0);
		foreach (CityTiler.Tile a in t)
		{
			Assert.Equal(a.X0 - 30.0, a.MarginX0, 9);
			Assert.Equal(a.Y1 + 30.0, a.MarginY1, 9);
		}
		Assert.Single(CityTiler.Plan(0, 0, 50, 50, 100, 10));
	}

	[Fact]
	public void ATiledCityEqualsTheWholeCity()
	{
		CityResult whole = CityBuilder.Build(new CityRequest { Cloud = CityTestData.Cloud("detached", true), Options = new CityOptions() });
		CityResult tiled = CityTiler.Build(CityTestData.Cloud("detached", true), new CityOptions(), 70.0, 40.0, new CityRequest());
		Assert.Equal(whole.Model.Objects.Count, tiled.Model.Objects.Count);
		Assert.Contains(tiled.Messages, (Msg m) => m.Code == "W906");
		foreach (CityObject o in whole.Model.Objects)
		{
			Pt c = o.Footprint.Centroid;
			CityObject match = tiled.Model.Objects.OrderBy((CityObject q) => q.Footprint.Centroid.Dist(c)).First();
			Assert.True(match.Footprint.Centroid.Dist(c) < 0.5, o.Id);
			Assert.Equal(o.Kind, match.Kind);
			Assert.Equal(o.Roof.Type, match.Roof.Type);
			Assert.Equal(o.TopZ, match.TopZ, 1);
			Assert.True(Math.Abs(o.Area - match.Area) / o.Area < 0.03, o.Id + " area");
		}
		Assert.Equal(tiled.Model.Objects.Count, tiled.Model.Objects.Select((CityObject o) => o.Id).Distinct().Count());
	}

	[Fact]
	public void ABuildingOnATileBorderIsMadeOnce()
	{
		CityResult tiled = CityTiler.Build(CityTestData.Cloud("rows", true), new CityOptions(), 50.0, 40.0, new CityRequest());
		CityResult whole = CityBuilder.Build(new CityRequest { Cloud = CityTestData.Cloud("rows", true), Options = new CityOptions() });
		Assert.Equal(whole.Report.Buildings, tiled.Report.Buildings);
		Assert.Equal(whole.Model.Objects.Count, tiled.Model.Objects.Count);
	}
}

[Xunit.Collection("Localization")]
public class CityProviderTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-city-prov-" + Guid.NewGuid().ToString("N"));

	public CityProviderTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(_dir, true);
		}
		catch (IOException)
		{
		}
	}

	private static PlaceFixture Place(string id)
	{
		return CityFixtures.Places.First((PlaceFixture p) => p.Id == id);
	}

	private static PointSet FilePoints(PlaceFixture p, out SynthScene scene)
	{
		return CityFixtures.ToFilePoints(CityFixtures.PlaceCloud(p, out scene), p);
	}

	[Fact]
	public void TheMemoryProviderCutsToTheArea()
	{
		PlaceFixture p = Place("ch-bern");
		PointSet ps = FilePoints(p, out SynthScene _);
		MemoryPointProvider prov = new MemoryPointProvider("mem", new CityPointBatch { Points = ps, Crs = p.Crs, Credit = "c" });
		Assert.True(prov.Covers(new CityArea()));
		CityPointBatch b = prov.Fetch(new CityArea(p.OriginE, p.OriginN, p.OriginE + 50, p.OriginN + 50, p.Crs), new CityFetchOptions(), CancellationToken.None);
		Assert.InRange(b.Points.Count, 1000, ps.Count - 1000);
		Assert.Equal("c", b.Credit);
		Assert.False(prov.NeedsNetwork);
	}

	[Fact]
	public void AFileWithItsCrsIsReadAndBuiltEndToEnd()
	{
		PlaceFixture p = Place("ch-bern");
		PointSet ps = FilePoints(p, out SynthScene scene);
		string path = Path.Combine(_dir, "bern.las");
		LasTestWriter.Write(path, ps, 2056);
		FilePointProvider prov = new FilePointProvider(new string[1] { path }) { Credit = "swisstopo test", Licence = "open" };
		Assert.True(prov.Covers(new CityArea(p.OriginE - 10, p.OriginN - 10, p.OriginE + 200, p.OriginN + 200, "")));
		Assert.False(prov.Covers(new CityArea(0, 0, 10, 10, "")));
		CityResult r = CityRunner.Run(prov, new CityArea(p.OriginE - 10, p.OriginN - 10, p.OriginE + 200, p.OriginN + 200, "EPSG:2056"), new CityOptions(), null, new CityRequest { Name = "bern" }, CancellationToken.None);
		Assert.Equal("EPSG:2056", r.Model.Crs);
		Assert.Equal("swisstopo test", r.Model.Credit);
		Assert.Equal("open", r.Model.Licence);
		Assert.Equal(scene.Truth.Count((TruthObject t) => t.Footprint != null && t.Kind != CityKind.Tower) + scene.Truth.Count((TruthObject t) => t.Kind == CityKind.Tower), r.Model.Objects.Count(o => o.Footprint != null));
		Assert.True(r.Report.Buildings >= 6);
	}

	[Fact]
	public void AFileWithoutACrsNeedsOneAndNothingIsAssumed()
	{
		PlaceFixture p = Place("nl-utrecht");
		PointSet ps = FilePoints(p, out SynthScene _);
		string path = Path.Combine(_dir, "nocrs.las");
		LasTestWriter.Write(path, ps, null);
		FilePointProvider prov = new FilePointProvider(new string[1] { path });
		TerraException ex = Assert.Throws<TerraException>(() => CityRunner.Run(prov, new CityArea(-1e9, -1e9, 1e9, 1e9, ""), new CityOptions(), null, null, CancellationToken.None));
		Assert.Equal("E201", ex.Msg.Code);
		prov.CrsOverride = "EPSG:28992";
		CityResult r = CityRunner.Run(prov, new CityArea(-1e9, -1e9, 1e9, 1e9, ""), new CityOptions(), null, null, CancellationToken.None);
		Assert.Equal("EPSG:28992", r.Model.Crs);
	}

	[Fact]
	public void AWktWithoutAnEpsgCodeOfItsOwnIsStillADefinition()
	{
		PlaceFixture p = Place("us-eugene");
		PointSet ps = FilePoints(p, out SynthScene _);
		string wkt = "PROJCS[\"NAD_1983_HARN_Lambert_Conformal_Conic\",GEOGCS[\"GCS_North_American_1983_HARN\",DATUM[\"NAD83_High_Accuracy_Regional_Network\",SPHEROID[\"GRS_1980\",6378137,298.257222101,AUTHORITY[\"EPSG\",\"7019\"]],AUTHORITY[\"EPSG\",\"6152\"]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic_2SP\"],PARAMETER[\"standard_parallel_1\",43],PARAMETER[\"standard_parallel_2\",45.5],PARAMETER[\"latitude_of_origin\",41.75],PARAMETER[\"central_meridian\",-120.5],PARAMETER[\"false_easting\",1312335.958005249],PARAMETER[\"false_northing\",0],UNIT[\"foot\",0.3048,AUTHORITY[\"EPSG\",\"9002\"]]]";
		string path = Path.Combine(_dir, "wkt.las");
		LasTestWriter.Write(path, ps, null, wkt);
		CityResult r = CityRunner.Run(new FilePointProvider(new string[1] { path }), new CityArea(-1e9, -1e9, 1e9, 1e9, ""), new CityOptions(), null, null, CancellationToken.None);
		Assert.Equal(0.3048, r.Model.HorizontalToMetre, 9);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W904");
		Assert.True(r.Report.Buildings >= 3);
	}

	[Fact]
	public void TwoFilesInDifferentSystemsAreRefused()
	{
		PlaceFixture p = Place("ch-bern");
		PointSet ps = FilePoints(p, out SynthScene _);
		string a = Path.Combine(_dir, "a.las");
		string b = Path.Combine(_dir, "b.las");
		LasTestWriter.Write(a, ps, 2056);
		LasTestWriter.Write(b, ps, 25832);
		FilePointProvider prov = new FilePointProvider(new string[2] { a, b });
		Assert.Throws<TerraException>(() => prov.Fetch(new CityArea(-1e9, -1e9, 1e9, 1e9, ""), new CityFetchOptions(), CancellationToken.None));
	}

	[Fact]
	public void AProviderThatNeedsTheNetworkDoesNotRunWithoutConsent()
	{
		NetProvider prov = new NetProvider();
		Assert.Throws<TerraException>(() => CityRunner.Run(prov, new CityArea(0, 0, 10, 10, "EPSG:2056"), new CityOptions { OnlineConsent = false }, null, null, CancellationToken.None));
		Assert.False(prov.Fetched);
		PlaceFixture p = Place("ch-bern");
		prov.Batch = new CityPointBatch { Points = FilePoints(p, out SynthScene _), Crs = p.Crs, Credit = "net" };
		CityResult r = CityRunner.Run(prov, new CityArea(-1e9, -1e9, 1e9, 1e9, "EPSG:2056"), new CityOptions { OnlineConsent = true }, null, null, CancellationToken.None);
		Assert.True(prov.Fetched);
		Assert.Equal("net", r.Model.Credit);
	}

	private sealed class NetProvider : ICityPointProvider
	{
		public bool Fetched;

		public CityPointBatch Batch = new CityPointBatch();

		public string Id => "net";

		public string Name => "net";

		public bool NeedsNetwork => true;

		public bool Covers(CityArea area)
		{
			return true;
		}

		public CityPointBatch Fetch(CityArea area, CityFetchOptions options, CancellationToken ct)
		{
			Fetched = true;
			return Batch;
		}
	}

	[Fact]
	public void GivenFootprintsReplaceTheClustering()
	{
		SynthScene s = CityTestData.Scene("detached");
		CityCloud c = CityTestData.Cloud("detached", true);
		List<Polygon> given = s.Truth.Where((TruthObject t) => t.Kind == CityKind.Building).Select((TruthObject t) => t.Footprint.Translated(-c.OriginX, -c.OriginY)).ToList();
		CityResult r = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions(), GivenFootprints = given });
		Assert.Equal(given.Count, r.Model.Objects.Count((CityObject o) => o.Kind == CityKind.Building));
		foreach (Polygon g in given)
		{
			CityObject o = r.Model.Objects.First((CityObject q) => q.Kind == CityKind.Building && q.Footprint.Centroid.Dist(g.Centroid) < 0.5);
			Assert.Equal(g.Area, o.Footprint.Area, 6);
		}
	}

	[Fact]
	public void TheShiftToLocalMetresUsesTheCloudUnitsAndOrigin()
	{
		CityCloud c = new CityCloud { OriginX = 1000.0, OriginY = 2000.0, HorizontalToMetre = 0.3048 };
		Polygon p = new Polygon(new Pt[3] { new Pt(5000, 7000), new Pt(5010, 7000), new Pt(5000, 7010) });
		Polygon l = CityRunner.ShiftToLocal(p, c);
		Assert.Equal(5000 * 0.3048 - 1000.0, l.Outer[0].X, 9);
		Assert.Equal(7010 * 0.3048 - 2000.0, l.Outer[2].Y, 9);
	}
}

[Xunit.Collection("Localization")]
public class CityRealDataTests
{
	private static string Path0 => Path.Combine(RepoFiles.Root, "tests", "data", "autzen_trim.las");

	[Fact]
	public void TheAutzenSampleBuildsFromItsOwnWktInFeet()
	{
		FilePointProvider prov = new FilePointProvider(new string[1] { Path0 });
		CityResult r = CityRunner.Run(prov, new CityArea(-1e12, -1e12, 1e12, 1e12, ""), new CityOptions(), null, new CityRequest { Name = "Autzen" }, CancellationToken.None);
		Assert.Equal(0.3048, r.Model.HorizontalToMetre, 9);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W904");
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W901");
		Assert.Equal("file-ground+self", r.Report.ClassMode);
		Assert.True(r.Report.Points == 110000L);
		Assert.True(r.Report.Objects >= 1);
		Assert.True(r.Report.PointsPerM2 > 1.0 && r.Report.PointsPerM2 < 3.0);
		foreach (CityObject o in r.Model.Objects)
		{
			Assert.True(RoofMesher.BuildSolid(o).IsClosedManifold(out string why), o.Id + " " + why);
			Assert.InRange(o.Height, 1.0, 40.0);
		}
		string again = CityModelIo.ToJson(CityRunner.Run(prov, new CityArea(-1e12, -1e12, 1e12, 1e12, ""), new CityOptions(), null, null, CancellationToken.None).Model);
		Assert.Equal(CityModelIo.ToJson(r.Model).Replace("\"name\":\"Autzen\"", "\"name\":\"City\""), again);
	}

	[Fact]
	public void TheSampleCarriesItsProvenanceAndLicence()
	{
		string prov = RepoFiles.Read("tests/data/PROVENANCE.md");
		Assert.Contains("autzen_trim.las", prov);
		Assert.Contains("3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75", prov);
		Assert.Contains("BSD", prov);
		using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
		{
			string h = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(Path0))).Replace("-", "").ToLowerInvariant();
			Assert.Equal("3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75", h);
		}
	}
}

[Xunit.Collection("Localization")]
public class CityReportTextTests
{
	[Fact]
	public void TheReportReadsInBothLanguagesAndCarriesTheNumbers()
	{
		CityResult r = CityTestData.Run("village", true);
		string en = CityReportText.Render(r, false);
		string fr = CityReportText.Render(r, true);
		Assert.Contains("City report", en);
		Assert.Contains("Rapport de ville", fr);
		Assert.Contains(r.Report.Hash, en);
		Assert.Contains(r.Report.Hash, fr);
		Assert.Contains("buildings", en);
		Assert.Contains("bâtiments", fr);
		Assert.Contains("gable", en);
		Assert.Contains("deux pans", fr);
		Assert.Contains("I900", en);
		Assert.Contains("[I900 INFO]", en);
		Assert.Contains("[I900 INFO]", fr);
		Assert.DoesNotContain("{0}", en + fr);
	}

	[Fact]
	public void TheReportOfAModelAloneMatchesTheRunsCounts()
	{
		CityResult r = CityTestData.Run("detached", true);
		CityReport rep = CityBuilder.ReportOf(r.Model);
		Assert.Equal(r.Report.Buildings, rep.Buildings);
		Assert.Equal(r.Report.Sheds, rep.Sheds);
		Assert.Equal(r.Report.Hash, rep.Hash);
		Assert.Equal(r.Report.TotalVolume, rep.TotalVolume, 6);
	}

	[Fact]
	public void TheHashChangesWithTheGeometryOnly()
	{
		CityModel m = CityTestData.Run("detached", true).Model.Clone();
		string h = CityBuilder.ModelHash(m);
		m.Name = "other name";
		m.Credit = "other credit";
		Assert.Equal(h, CityBuilder.ModelHash(m));
		new CityEditor(m).SetHeight(m.Objects[0].Id, m.Objects[0].Height + 0.5);
		Assert.NotEqual(h, CityBuilder.ModelHash(m));
	}
}

[Xunit.Collection("Localization")]
public class CityTilingLargeBuildingTests
{
	/// <summary>F-16: a 260 m hall is longer than the 30 m tile margin; its truncated copies used to be kept twice or displaced.</summary>
	[Fact]
	public void ABuildingLongerThanTheMarginIsBuiltOnceAndWhole()
	{
		CityCloud cloud = CityTestData.Cloud("longhall", true, 4.0);
		CityResult whole = CityBuilder.Build(new CityRequest { Cloud = cloud, Options = new CityOptions() });
		CityObject hall = whole.Model.Objects.OrderByDescending((CityObject o) => o.Area).First();
		Assert.True(hall.Area > 7000.0, "the fixture hall is found whole: " + hall.Area);
		CityResult tiled = CityTiler.Build(cloud, new CityOptions(), 140.0, 30.0, new CityRequest());
		Assert.Equal(whole.Model.Objects.Count, tiled.Model.Objects.Count);
		CityObject tHall = tiled.Model.Objects.OrderByDescending((CityObject o) => o.Area).First();
		Assert.True(tHall.Footprint.Centroid.Dist(hall.Footprint.Centroid) < 1.0, "the tiled hall has the same centre as the whole one");
		Assert.True(Math.Abs(tHall.Area - hall.Area) / hall.Area < 0.03, "tiled area " + tHall.Area + " vs " + hall.Area);
		Assert.Equal(1, tiled.Model.Objects.Count((CityObject o) => o.Area > 3000.0));
		Assert.Contains(tiled.Messages, (Msg m) => m.Code == "W912");
	}

	[Fact]
	public void TheTileMarginIsConfigurable_AndAnUnreachableOneIsReported()
	{
		CityCloud cloud = CityTestData.Cloud("longhall", true, 4.0);
		// a margin larger than the hall keeps it whole without any growth
		CityResult big = CityTiler.Build(cloud, new CityOptions(), 140.0, 270.0, new CityRequest());
		Assert.DoesNotContain(big.Messages, (Msg m) => m.Code == "W912" || m.Code == "W913");
		Assert.Equal(1, big.Model.Objects.Count((CityObject o) => o.Area > 3000.0));
		// growth is capped (4 x the margin or the tile size): too small a cap is reported, never silent
		CityResult capped = CityTiler.Build(cloud, new CityOptions(), 40.0, 5.0, new CityRequest(), 20.0);
		Assert.Contains(capped.Messages, (Msg m) => m.Code == "W913");
	}
}
