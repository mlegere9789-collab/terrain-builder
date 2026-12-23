using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixAD;

/// <summary>
/// AD-2: the populated place nearest to a point, offline (Data/placegrid.bin made from places.bin by tools/gazetteer/build_placegrid.py), as the status line of the place box, the line of TerrainLocate and
/// <c>terra place --near "lat, lon"</c>. The answer is checked against a brute-force search over every row of places.bin (the whole list is read once for 45 points, among them points near the antimeridian,
/// the poles, the sea and the desert) and the index against the list it was made from.
/// </summary>
[Collection("Localization")]
public sealed class FixADNearestTests
{
	private const string Kinds = "ctvhl";

	private static readonly double[][] Points =
	{
		new[] { 42.3700, -71.9500 }, new[] { 42.40, -71.99 }, new[] { 52.0907, 5.1214 }, new[] { -33.0472, -71.6127 }, new[] { -1.2864, 36.8172 }, new[] { 35.0116, 135.7681 }, new[] { 46.9480, 7.4474 }, new[] { 30.2672, -97.7431 },
		new[] { 23.0, 12.0 }, new[] { 0.0, 0.0 }, new[] { 0.0, -140.0 }, new[] { 0.5, 179.99 }, new[] { -17.7, -179.99 }, new[] { 64.7, -170.1 }, new[] { 66.0, 180.0 }, new[] { 66.0, -180.0 },
		new[] { 78.2232, 15.6267 }, new[] { 89.9, 0.0 }, new[] { 90.0, 45.0 }, new[] { -90.0, 0.0 }, new[] { -77.85, 166.67 }, new[] { -64.0, -60.0 }, new[] { 21.3, -157.85 }, new[] { 1.0, 103.8 },
		new[] { 47.2, 8.3 }, new[] { 51.5, -0.12 }, new[] { 64.14, -21.9 }, new[] { 69.65, 18.96 }, new[] { -54.8, -68.3 }, new[] { -41.3, 174.78 }, new[] { 28.6, 77.2 }, new[] { 31.0, 121.5 },
		new[] { 19.4, -99.1 }, new[] { 45.5, -73.6 }, new[] { 55.75, 37.6 }, new[] { -26.2, 28.05 }, new[] { 10.0, 20.0 }, new[] { -20.0, 130.0 }, new[] { 60.0, 100.0 }, new[] { 40.0, -40.0 },
		new[] { 25.0, 90.0 }, new[] { -10.0, -60.0 }, new[] { 72.0, -40.0 }, new[] { 37.77, -122.42 }, new[] { 34.7, 137.9 },
	};

	[Fact]
	public void TheIndexIsMadeFromTheListThatIsBundled()
	{
		Assert.Equal(Gazetteer.Count, NearestPlace.IndexedRows);
		Assert.Equal(Gazetteer.Count, Gazetteer.EnumeratedRows);
		Assert.InRange(NearestPlace.IndexedPlaces, 3_000_000, Gazetteer.Count);
		IReadOnlyList<int> tiles = NearestPlace.TileIds;
		Assert.InRange(tiles.Count, 3000, 16200);
		// 25 tiles spread over the file, 40 places of each: the row the ordinal names sits where the index says, and is a populated place
		int checkedRows = 0;
		for (int t = 0; t < 25; t++)
		{
			int tile = tiles[(int)((long)t * (tiles.Count - 1) / 24)];
			IReadOnlyList<KeyValuePair<int, double[]>> recs = NearestPlace.RecordsOfTile(tile);
			Assert.NotEmpty(recs);
			double latLo = (tile / 180) * 2.0 - 90.0, lonLo = (tile % 180) * 2.0 - 180.0;
			for (int k = 0; k < 40 && k < recs.Count; k++)
			{
				KeyValuePair<int, double[]> rec = recs[(int)((long)k * (recs.Count - 1) / Math.Max(1, Math.Min(39, recs.Count - 1)))];
				Assert.InRange(rec.Value[0], latLo - 1e-9, latLo + 2.0 + 1e-9);
				Assert.InRange(rec.Value[1], lonLo - 1e-9, lonLo + 2.0 + 1e-9);
				GazetteerPlace p = Gazetteer.PlaceAtOrdinal(rec.Key);
				Assert.Contains(p.Kind, Kinds);
				double m = NearestPlace.DistanceM(p.Lat, p.Lon, rec.Value[0], rec.Value[1]);
				Assert.True(m < 5.0, p + " (ordinal " + rec.Key + ") is " + m.ToString("0.0", CultureInfo.InvariantCulture) + " m from its record in tile " + tile);
				checkedRows++;
			}
		}
		Assert.True(checkedRows >= 600, "checked " + checkedRows);
	}

	[Fact]
	public void TheNearestPlaceOf45PointsIsTheNearestOfEveryRowOfTheList()
	{
		int n = Points.Length;
		double[] best = Enumerable.Repeat(double.MaxValue, n).ToArray();
		long populated = 0;
		foreach (GazetteerPlace p in Gazetteer.Enumerate())
		{
			if (Kinds.IndexOf(p.Kind) < 0)
			{
				continue;
			}
			populated++;
			for (int i = 0; i < n; i++)
			{
				// 1 degree of latitude is more than 111 km: a row more than the best distance away in latitude cannot be nearer
				if (Math.Abs(p.Lat - Points[i][0]) * 111000.0 > best[i])
				{
					continue;
				}
				double d = NearestPlace.DistanceM(Points[i][0], Points[i][1], p.Lat, p.Lon);
				if (d < best[i])
				{
					best[i] = d;
				}
			}
		}
		Assert.True(NearestPlace.IndexedPlaces <= populated);
		Assert.True(NearestPlace.IndexedPlaces >= populated * 0.5, "the index keeps one row of the rows that sit on one spot; " + NearestPlace.IndexedPlaces + " of " + populated);
		int found = 0, none = 0;
		for (int i = 0; i < n; i++)
		{
			string at = Points[i][0].ToString(CultureInfo.InvariantCulture) + ", " + Points[i][1].ToString(CultureInfo.InvariantCulture);
			NearestPlaceResult r = NearestPlace.Find(Points[i][0], Points[i][1]);
			if (best[i] > 500000.0)
			{
				Assert.True(r == null, at + ": nothing within 500 km, but " + (r == null ? "" : r.Place + " at " + r.DistanceM));
				none++;
				continue;
			}
			Assert.True(r != null, at + ": the nearest row is " + best[i].ToString("0", CultureInfo.InvariantCulture) + " m away, the search found nothing");
			Assert.True(Math.Abs(r.DistanceM - best[i]) < 6.0, at + ": " + r.Place + " is " + r.DistanceM.ToString("0.0", CultureInfo.InvariantCulture) + " m away, the nearest row of the list is " + best[i].ToString("0.0", CultureInfo.InvariantCulture) + " m");
			// the place that is named is where the distance says
			Assert.True(Math.Abs(NearestPlace.DistanceM(Points[i][0], Points[i][1], r.Place.Lat, r.Place.Lon) - r.DistanceM) < 6.0, at + ": " + r.Place + " is not where the distance says");
			Assert.Contains(r.Place.Kind, Kinds);
			found++;
		}
		Assert.True(found >= 30 && none >= 3, "found " + found + ", none " + none);
	}

	[Fact]
	public void ALongerReachFindsAPlaceWhereTheDefaultOneFindsNone_AndLongitudeWrapsAround()
	{
		Assert.Null(NearestPlace.Find(0.0, -140.0));
		NearestPlaceResult far = NearestPlace.Find(0.0, -140.0, 5000.0);
		Assert.NotNull(far);
		Assert.InRange(far.DistanceM, 500000.0, 5000000.0);
		NearestPlaceResult a = NearestPlace.Find(-17.7, -179.99);
		NearestPlaceResult b = NearestPlace.Find(-17.7, 180.01);
		Assert.NotNull(a);
		Assert.NotNull(b);
		Assert.Equal(a.Place, b.Place);
		Assert.Null(NearestPlace.Find(double.NaN, 10.0));
		Assert.Null(NearestPlace.Find(91.0, 10.0));
		Assert.Null(NearestPlace.Find(10.0, double.PositiveInfinity));
	}

	[Fact]
	public void APlaceIsItsOwnNearestPlace()
	{
		foreach (string typed in new[] { "Utrecht, Netherlands", "Kyoto, Japan", "Bern, Switzerland", "Nairobi, Kenya", "Rutland, MA", "Valparaiso, Chile" })
		{
			PlaceFix fix;
			Msg error;
			Assert.True(PlaceParser.TryParse(typed, out fix, out error), typed + ": " + (error == null ? "" : error.ToString()));
			NearestPlaceResult r = NearestPlace.Find(fix.Lat, fix.Lon);
			Assert.NotNull(r);
			Assert.True(r.DistanceM < 100.0, typed + ": the nearest place is " + r.Place + " at " + r.DistanceM.ToString("0", CultureInfo.InvariantCulture) + " m");
			Assert.StartsWith("at ", NearestPlace.Describe(r, false));
			Assert.StartsWith("à ", NearestPlace.Describe(r, true));
		}
	}

	[Theory]
	[InlineData(0.0, "N")]
	[InlineData(22.4, "N")]
	[InlineData(22.5, "NE")]
	[InlineData(45.0, "NE")]
	[InlineData(67.4, "NE")]
	[InlineData(67.5, "E")]
	[InlineData(90.0, "E")]
	[InlineData(135.0, "SE")]
	[InlineData(180.0, "S")]
	[InlineData(225.0, "SW")]
	[InlineData(270.0, "W")]
	[InlineData(315.0, "NW")]
	[InlineData(337.4, "NW")]
	[InlineData(337.5, "N")]
	[InlineData(359.9, "N")]
	[InlineData(-45.0, "NW")]
	[InlineData(405.0, "NE")]
	public void TheCompassPointIsTheNearestOfEight(double bearing, string expected)
	{
		Assert.Equal(expected, NearestPlace.CompassPoint(bearing));
	}

	[Theory]
	[InlineData(0.0, 0.0, 2000.0, 0.0, 0.0)]       // point north of the place: the bearing of the point seen from the place is 0
	[InlineData(0.0, 0.0, 0.0, 2000.0, 90.0)]
	[InlineData(0.0, 0.0, -2000.0, 0.0, 180.0)]
	[InlineData(0.0, 0.0, 0.0, -2000.0, 270.0)]
	[InlineData(0.0, 0.0, -1414.2, -1414.2, 225.0)]
	[InlineData(0.0, 0.0, 1414.2, 1414.2, 45.0)]
	public void TheDirectionIsThatOfThePointSeenFromThePlace(double lat, double lon, double northM, double eastM, double expected)
	{
		double plat = lat + northM / 111194.9, plon = lon + eastM / 111194.9;
		Assert.InRange(NearestPlace.BearingDeg(lat, lon, plat, plon), expected - 0.5, expected + 0.5 + (expected == 0.0 ? 360.0 : 0.0));
	}

	[Theory]
	[InlineData(0.0, "0 m")]
	[InlineData(94.0, "90 m")]
	[InlineData(640.0, "640 m")]
	[InlineData(996.0, "1.0 km")]
	[InlineData(1000.0, "1.0 km")]
	[InlineData(2100.0, "2.1 km")]
	[InlineData(2149.0, "2.1 km")]
	[InlineData(9949.0, "9.9 km")]
	[InlineData(9951.0, "10 km")]
	[InlineData(12400.0, "12 km")]
	[InlineData(152000.0, "152 km")]
	public void TheDistanceIsSaidTheWayAPersonSaysIt(double metres, string expected)
	{
		Assert.Equal(expected, NearestPlace.DistanceText(metres));
	}

	[Fact]
	public void TheLineSaysTheDistanceTheDirectionAndThePlace_InEnglishAndInFrench()
	{
		GazetteerPlace rutland = new GazetteerPlace("Rutland", "US", 42.3704, -71.9484, 2, new string[0], "MA", 0, 't');
		NearestPlaceResult r = new NearestPlaceResult(rutland, 2100.0, 225.0, "SW");
		Assert.Equal("2.1 km SW of Rutland, Massachusetts", NearestPlace.Describe(r, false));
		Assert.Equal("à 2,1 km au SO de Rutland, Massachusetts", NearestPlace.Describe(r, true));
		Assert.Equal("640 m N of Rutland, Massachusetts", NearestPlace.Describe(new NearestPlaceResult(rutland, 640.0, 3.0, "N"), false));
		Assert.Equal("à 640 m au N de Rutland, Massachusetts", NearestPlace.Describe(new NearestPlaceResult(rutland, 640.0, 3.0, "N"), true));
		Assert.Equal("at Rutland, Massachusetts", NearestPlace.Describe(new NearestPlaceResult(rutland, 40.0, 3.0, "N"), false));
		GazetteerPlace utrecht = new GazetteerPlace("Utrecht", "NL", 52.0907, 5.1214, 4, new string[0], "", 0, 'c');
		Assert.Equal("14 km E of Utrecht, Netherlands", NearestPlace.Describe(new NearestPlaceResult(utrecht, 14000.0, 88.0, "E"), false));
	}

	[Fact]
	public void ATypedPositionGetsTheNearestPlaceInTheStatusLines_ANameDoesNot()
	{
		Localization.French = false;
		PlacePlan typed = PlacePlan.For(PlaceParser.Parse("42.37, -71.95"), 500.0);
		string line = typed.NearestLine(false);
		Assert.Matches(@"^Nearest place: (at .+|\d+(\.\d)? (m|km) (N|NE|E|SE|S|SW|W|NW) of .+)$", line);
		Assert.Contains("Massachusetts", line);
		Assert.Matches(@"^Lieu habité le plus proche : (à .+|à \d+(,\d)? (m|km) au (N|NE|E|SE|S|SO|O|NO) de .+)$", typed.NearestLine(true));
		Assert.Equal(typed.NearestLine(false).Replace("Nearest place: ", ""), typed.AreaNearestLine(false).Replace("Nearest place: ", ""));
		foreach (string text in new[] { "UTM 19T 270000 4690000", "87JC9VQ5+WQ", "42°22'12\"N 71°57'00\"W" })
		{
			PlacePlan p = PlacePlan.For(PlaceParser.Parse(text), 500.0);
			Assert.StartsWith("Nearest place: ", p.NearestLine(false));
		}
		Assert.Equal("", PlacePlan.For(PlaceParser.Parse("Rutland, MA"), 500.0).NearestLine(false));
		Assert.Equal("", PlacePlan.For(PlaceParser.Parse("01543 us"), 500.0).NearestLine(false));
		Assert.Equal("Nearest place: none within 500 km", PlacePlan.For(PlaceParser.Parse("0, -140"), 500.0).NearestLine(false));
		Assert.Equal("Lieu habité le plus proche : aucun à moins de 500 km", PlacePlan.For(PlaceParser.Parse("0, -140"), 500.0).NearestLine(true));
	}

	private static (int code, string output, string error) Cli(params string[] args)
	{
		StringWriter so = new StringWriter();
		StringWriter se = new StringWriter();
		TextWriter oo = Console.Out, oe = Console.Error;
		Console.SetOut(so);
		Console.SetError(se);
		try
		{
			return (global::Cli.Run(args), so.ToString(), se.ToString());
		}
		finally
		{
			Console.SetOut(oo);
			Console.SetError(oe);
			Localization.French = false;
		}
	}

	[Fact]
	public void TheCommandLineNamesTheNearestPlaceOfAPosition()
	{
		var ok = Cli("place", "--near", "42.37, -71.95");
		Assert.Equal(0, ok.code);
		Assert.Matches(@"^42\.37000, -71\.95000 - nearest place: (at .+|\d+(\.\d)? (m|km) (N|NE|E|SE|S|SW|W|NW) of .+)\r?\n$", ok.output);
		Assert.Contains("Massachusetts", ok.output);
		var fr = Cli("place", "--near", "42.37, -71.95", "--lang", "fr");
		Assert.Equal(0, fr.code);
		Assert.Contains("lieu habité le plus proche : ", fr.output);
		var none = Cli("place", "--near", "0, -140");
		Assert.Equal(1, none.code);
		Assert.Contains("no populated place within 500 km", none.output);
		var wide = Cli("place", "--near", "0, -140", "--within", "5000");
		Assert.Equal(0, wide.code);
		Assert.Contains("nearest place: ", wide.output);
		var bad = Cli("place", "--near", "42.37, -71.95", "--within", "-3");
		Assert.Equal(2, bad.code);
		// a typed position in the ordinary command shows the line too, a name does not
		Assert.Contains("Nearest place: ", Cli("place", "42.37, -71.95").output);
		Assert.DoesNotContain("Nearest place: ", Cli("place", "Rutland, MA").output);
	}

	[Fact]
	public void TheBoxTheLocateCommandAndTheCommandLineUseTheLine()
	{
		string root = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src");
		string box = File.ReadAllText(Path.Combine(root, "Terra.UI", "Terra.UI", "PlaceBox.cs"));
		Assert.Contains("_current.NearestLine(Loc.French)", box);
		Assert.Contains("_current.AreaNearestLine(Loc.French)", box);
		string locate = File.ReadAllText(Path.Combine(root, "Terra.Plugin", "Terra.Plugin", "TerrainLocate.cs"));
		Assert.Contains("recorded.NearestLine(french)", locate);
		string cli = File.ReadAllText(Path.Combine(root, "Terra.Cli", "AnyPlaceCli.cs"));
		Assert.Contains("NearestPlace.Find(fix.Lat, fix.Lon, within)", cli);
	}

	[Fact]
	public void TheFirstAnswerIsQuickAndTheNextOnesAreFaster()
	{
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		Assert.NotNull(NearestPlace.Find(40.7128, -74.0060));
		long first = sw.ElapsedMilliseconds;
		sw.Restart();
		for (int i = 0; i < 20; i++)
		{
			Assert.NotNull(NearestPlace.Find(40.7128 + i * 0.001, -74.0060));
		}
		long next = sw.ElapsedMilliseconds / 20;
		Assert.True(first < 5000, "first answer " + first + " ms");
		Assert.True(next < 500, "next answers " + next + " ms each");
	}
}
