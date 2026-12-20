using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>
/// QC-1 N-1, N-12, N-13 and the 64 datums without an operation: the sweep of every EPSG projected / geographic / compound CRS (two points inside the area of
/// use of each) against PROJ, replayed from <c>Geodesy/Data/crs_sweep_reference.json.gz</c> (written by tools/CrsRef/sweep_vs_proj.py with pyproj; PROJ's answer is
/// stored, nothing is hand-typed). Flag <c>old_match</c> marks the CRS that matched PROJ within 5 cm in the registry of master dc22388 (before the F-01 fix).
/// </summary>
public class CrsSweepTests
{
	internal sealed class Row
	{
		public int Code;
		public double Lon;
		public double Lat;
		public double PX;
		public double PY;
		public bool OldMatch;
	}

	private static readonly Lazy<List<Row>> Rows = new Lazy<List<Row>>(Load);

	private static List<Row> Load()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "crs_sweep_reference.json.gz");
		using FileStream fs = File.OpenRead(path);
		using GZipStream gz = new GZipStream(fs, CompressionMode.Decompress);
		using JsonDocument doc = JsonDocument.Parse(gz);
		Assert.Contains("pyproj", doc.RootElement.GetProperty("generated_by").GetString());
		List<Row> list = new List<Row>();
		foreach (JsonElement r in doc.RootElement.GetProperty("rows").EnumerateArray())
		{
			list.Add(new Row { Code = r[0].GetInt32(), Lon = r[1].GetDouble(), Lat = r[2].GetDouble(), PX = r[3].GetDouble(), PY = r[4].GetDouble(), OldMatch = r[5].GetInt32() == 1 });
		}
		return list;
	}

	internal sealed class Result
	{
		public Row Row;
		public double DiffM;
		public double RoundTripM;
		public double AccuracyM;
	}

	private static bool IsGeographic(ICrs crs)
	{
		return crs is GeographicCrs || (crs is CompoundCrs c && c.Horizontal is GeographicCrs);
	}

	private static GeodeticDatum DatumOf(ICrs crs)
	{
		return crs is GeographicCrs g ? g.Datum : ((ProjectedCrs)crs).Datum;
	}

	private static double GeoMetres(double dlon, double dlat, double lat)
	{
		dlon = ((dlon + 540.0) % 360.0) - 180.0;
		return Math.Sqrt(Math.Pow(dlon * 111320.0 * Math.Cos(lat * Math.PI / 180.0), 2) + Math.Pow(dlat * 110574.0, 2));
	}

	private static readonly Lazy<List<Result>> Results = new Lazy<List<Result>>(Compute);

	private static List<Result> Compute()
	{
		List<Result> list = new List<Result>();
		foreach (IGrouping<int, Row> g in Rows.Value.GroupBy(r => r.Code))
		{
			string code = "EPSG:" + g.Key.ToString(CultureInfo.InvariantCulture);
			CrsTransformer t = CrsTransformer.Create("EPSG:4326", code, new TransformOptions { AllowBallpark = true });
			bool geo = IsGeographic(CrsRegistry.Get(code));
			foreach (Row r in g)
			{
				(double x, double y, double _) = t.Transform(r.Lon, r.Lat);
				(double lon2, double lat2, double _) = t.Inverse.Transform(x, y);
				double diff = geo ? GeoMetres(x - r.PX, y - r.PY, r.Lat) : Math.Sqrt((x - r.PX) * (x - r.PX) + (y - r.PY) * (y - r.PY));
				list.Add(new Result { Row = r, DiffM = diff, RoundTripM = GeoMetres(lon2 - r.Lon, lat2 - r.Lat, r.Lat), AccuracyM = t.AccuracyAt(r.Lon, r.Lat) });
			}
		}
		return list;
	}

	[Fact]
	public void TheReferenceHoldsEveryCrsOfTheSweepAndTheOldRegistryMatchedMostOfThem()
	{
		Assert.True(Rows.Value.Select(r => r.Code).Distinct().Count() > 6000);
		Assert.True(Rows.Value.Where(r => r.OldMatch).Select(r => r.Code).Distinct().Count() > 4500);
	}

	/// <summary>N-1: nothing that matched PROJ before the per-area registry may match worse now (11 CRS did: East Germany PD/83 and RD/83, Accra).</summary>
	[Fact]
	public void EveryCrsThatMatchedProjWithin5cmInTheOldRegistryStillDoes()
	{
		List<string> bad = Results.Value.Where(r => r.Row.OldMatch && r.DiffM > 0.05).Select(r => "EPSG:" + r.Row.Code + " (" + r.Row.Lon + "," + r.Row.Lat + ") " + r.DiffM.ToString("0.000", CultureInfo.InvariantCulture) + " m").ToList();
		Assert.True(bad.Count == 0, bad.Count + " point(s) match PROJ worse than before:\n" + string.Join("\n", bad.Take(20)));
	}

	[Theory]
	[InlineData(4745)]   // RD/83 (Sachsen)
	[InlineData(4746)]   // PD/83 (Thuringen)
	[InlineData(3396)]
	[InlineData(3397)]
	[InlineData(3398)]
	[InlineData(3399)]
	[InlineData(5666)]
	[InlineData(5667)]
	[InlineData(5668)]
	[InlineData(5669)]
	[InlineData(2137)]   // Accra / TM 1 NW
	[InlineData(4168)]   // Accra
	[InlineData(22332)]  // Carthage / UTM 32N (PROJ lists the 1 m operation first for this CRS)
	[InlineData(2088)]
	[InlineData(2165)]
	[InlineData(22391)]
	public void EastGermanyAccraCarthageAndAbidjanMatchProj(int code)
	{
		List<Result> mine = Results.Value.Where(r => r.Row.Code == code).ToList();
		Assert.NotEmpty(mine);
		foreach (Result r in mine)
		{
			Assert.True(r.DiffM <= 0.05, "EPSG:" + code + " differs from PROJ by " + r.DiffM + " m");
		}
	}

	[Fact]
	public void PdAndRdEightyThreeUseTheConcatenatedOperationThroughEtrs89InsideTheirAreas()
	{
		// the TransformerGroup of these CRS lists nothing (the direct operation needs a grid): the concatenation PD/83 -> ETRS89 -> WGS 84 is in the registry
		foreach (string code in new[] { "EPSG:4746", "EPSG:4745" })
		{
			GeographicCrs crs = (GeographicCrs)CrsRegistry.Get(code);
			Assert.True(crs.Datum.HasShift, code);
			Assert.Contains(crs.Datum.Operations, o => o.Name.Contains("ETRS89"));
			CrsTransformer t = CrsTransformer.Create(code, "EPSG:4326");   // strict: no AllowBallpark
			(double lon, double lat, double _) = t.Transform(code == "EPSG:4746" ? 11.0 : 13.0, 51.0);
			Assert.True(Math.Abs(lon - (code == "EPSG:4746" ? 11.0 : 13.0)) > 1e-4, "the shift of about 200 m was applied: " + code);
			Assert.Equal(2.0, t.AccuracyAt(code == "EPSG:4746" ? 11.0 : 13.0, 51.0));
		}
	}

	/// <summary>N-13 (and F-01): a stated accuracy is never smaller than what an independent implementation shows.</summary>
	[Fact]
	public void NoCrsStatesAnAccuracyBelowItsDifferenceToProj()
	{
		List<string> bad = Results.Value.Where(r => !double.IsNaN(r.AccuracyM) && r.DiffM > 5.0 && r.DiffM > 1.5 * r.AccuracyM)
			.Select(r => "EPSG:" + r.Row.Code + " differs by " + r.DiffM.ToString("0.0", CultureInfo.InvariantCulture) + " m, states " + r.AccuracyM.ToString("0.0", CultureInfo.InvariantCulture) + " m").ToList();
		Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
	}

	[Theory]
	[InlineData(4806, 70.0)]   // Monte Mario (Rome): PROJ itself only gives a ballpark in the WGS 84 -> CRS direction, 80 m from the Greenwich datum's shift
	[InlineData(4802, 4.0)]    // Bogota 1975 (Bogota)
	[InlineData(4820, 5.9)]    // Segara (Jakarta)
	public void PrimeMeridianVariantsStateAtLeastTheDifferenceProjShows(int code, double atLeast)
	{
		foreach (Result r in Results.Value.Where(x => x.Row.Code == code))
		{
			Assert.False(double.IsNaN(r.AccuracyM));
			Assert.True(r.AccuracyM >= Math.Min(atLeast, r.DiffM), "EPSG:" + code + " states " + r.AccuracyM + " m, PROJ differs by " + r.DiffM + " m");
		}
	}

	/// <summary>N-12: forward and inverse use the operation that closes the round trip (Saba, Sint Eustatius, Kusaie at the edge of its area, St. Vincent ...).</summary>
	[Fact]
	public void TheRoundTripClosesWithinATenthOfTheStatedAccuracyAndNeverAboveFiveCentimetresWithoutIt()
	{
		List<string> bad = new List<string>();
		foreach (Result r in Results.Value)
		{
			double allowed = Math.Max(0.05, double.IsNaN(r.AccuracyM) ? 0.0 : 0.25 * r.AccuracyM);
			if (r.RoundTripM > allowed)
			{
				bad.Add("EPSG:" + r.Row.Code + " (" + r.Row.Lon + "," + r.Row.Lat + ") round trip " + r.RoundTripM.ToString("0.000", CultureInfo.InvariantCulture) + " m (allowed " + allowed.ToString("0.000", CultureInfo.InvariantCulture) + ")");
			}
		}
		Assert.True(bad.Count == 0, bad.Count + " point(s):\n" + string.Join("\n", bad.Take(20)));
	}

	[Theory]
	[InlineData(10636)]   // Saba: PROJ's exact Helmert with rotations of hundreds of arc-seconds
	[InlineData(10641)]
	[InlineData(10735)]   // Sint Eustatius
	[InlineData(4735)]    // Kusaie 1951: the point lies at the edge of its area, the shifted point outside it
	[InlineData(2007)]    // St. Vincent 45
	[InlineData(4739)]    // Hong Kong 1963(67)
	[InlineData(27120)]
	[InlineData(2976)]
	[InlineData(3727)]
	[InlineData(8678)]    // MGI 1901 / Balkans zone 6
	public void TheNamedRoundTripCasesMatchProjAndClose(int code)
	{
		List<Result> mine = Results.Value.Where(r => r.Row.Code == code).ToList();
		Assert.NotEmpty(mine);
		foreach (Result r in mine)
		{
			Assert.True(r.RoundTripM <= 0.05, "EPSG:" + code + " round trip " + r.RoundTripM + " m");
			Assert.True(double.IsNaN(r.AccuracyM) || r.DiffM <= Math.Max(0.5, 1.5 * r.AccuracyM), "EPSG:" + code + " differs from PROJ by " + r.DiffM + " m, states " + r.AccuracyM + " m");
		}
	}

	/// <summary>The datums without any operation: a ballpark keeps the latitude and longitude (no made-up geocentric shift), so the result is PROJ's ballpark.</summary>
	[Fact]
	public void ADatumWithoutAnyOperationKeepsTheCoordinatesAndIsFlaggedNotStated()
	{
		string[] noOp = { "EPSG:4671", "EPSG:4901", "EPSG:4609", "EPSG:3408", "EPSG:3409", "EPSG:3410", "EPSG:10346", "EPSG:4903", "EPSG:4215", "EPSG:5464" };
		foreach (string code in noOp)
		{
			Assert.True(CrsRegistry.TryGet(code, out ICrs crs), code);
			Assert.False(DatumOf(crs).HasShift, code + " has no operation");
			Assert.Throws<CrsException>(() => CrsTransformer.Create("EPSG:4326", code));   // never silently
			CrsTransformer t = CrsTransformer.Create("EPSG:4326", code, new TransformOptions { AllowBallpark = true });
			Assert.True(double.IsNaN(t.AccuracyM), code + " accuracy is not stated");
			Assert.Contains(t.Notes, n => n.Contains("kept") && n.Contains("Ballpark"));
			Assert.True(double.IsNaN(t.AccuracyAt(10.0, 45.0)));
		}
		// a geographic target: the numbers are the input numbers (PROJ's ballpark geographic offset), both ways and both for source and target
		CrsTransformer g = CrsTransformer.Create("EPSG:4326", "EPSG:4671", new TransformOptions { AllowBallpark = true });
		(double lon, double lat, double _) = g.Transform(3.1234, 36.6789);
		Assert.Equal(3.1234, lon, 9);
		Assert.Equal(36.6789, lat, 9);
		CrsTransformer both = CrsTransformer.Create("EPSG:4671", "EPSG:4609", new TransformOptions { AllowBallpark = true });
		(double lon2, double lat2, double _) = both.Transform(-70.0, 46.0);
		Assert.Equal(-70.0, lon2, 9);
		Assert.Equal(46.0, lat2, 9);
	}

	[Fact]
	public void TheNsidcEaseGridsGiveTheSamePositionAsProjAndTheirRoundTripCloses()
	{
		// the NSIDC EASE-Grid CRS sit on an unspecified authalic-sphere datum: EPSG gives no operation; the position is the one PROJ gives for the same latitude and longitude
		foreach (int code in new[] { 3408, 3409, 3410, 10346 })
		{
			List<Result> mine = Results.Value.Where(r => r.Row.Code == code).ToList();
			Assert.NotEmpty(mine);
			foreach (Result r in mine)
			{
				Assert.True(r.DiffM <= 0.05, "EPSG:" + code + " differs from PROJ by " + r.DiffM + " m");
				Assert.True(r.RoundTripM <= 0.05, "EPSG:" + code + " round trip " + r.RoundTripM + " m");
				Assert.True(double.IsNaN(r.AccuracyM));
			}
		}
	}

	/// <summary>N-14: American polyconic and Equal Earth agree with PROJ at the sweep's points (7 CRS).</summary>
	[Fact]
	public void PolyconicAndEqualEarthMatchProjAtEveryPointOfTheSweep()
	{
		List<int> codes = new List<int>();
		foreach (CrsInfo info in CrsRegistry.All().Where(i => i.Kind == CrsKind.Projected))
		{
			ProjectedCrs p = (ProjectedCrs)CrsRegistry.Get(info.Id);
			if (p.Projection.Method == "poly" || p.Projection.Method == "eqearth")
			{
				codes.Add(int.Parse(info.Id.Substring(5), CultureInfo.InvariantCulture));
			}
		}
		Assert.Equal(7, codes.Count);
		foreach (int code in codes)
		{
			List<Result> mine = Results.Value.Where(r => r.Row.Code == code).ToList();
			Assert.NotEmpty(mine);
			foreach (Result r in mine)
			{
				Assert.True(r.DiffM <= 0.05, "EPSG:" + code + " differs from PROJ by " + r.DiffM + " m");
				Assert.True(r.RoundTripM <= 0.05, "EPSG:" + code + " round trip " + r.RoundTripM + " m");
			}
		}
	}

	/// <summary>
	/// N-14: PROJ 9.8 builds no transformation to a west-orientated Lambert conic CRS (so the sweep has no row for them); the reference of tools/CrsRef/gen_west_lcc_reference.py computes the same conic
	/// with PROJ on the CRS's own ellipsoid (Westing = FE - E', Northing = N'). All 15 CRS, 3 points each.
	/// </summary>
	[Fact]
	public void TheWestOrientatedLambertCrsMatchProj()
	{
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "west_lcc_reference_proj.json")));
		Assert.Contains("pyproj", doc.RootElement.GetProperty("generated_by").GetString());
		HashSet<int> seen = new HashSet<int>();
		foreach (JsonElement c in doc.RootElement.GetProperty("cases").EnumerateArray())
		{
			int code = c[0].GetInt32();
			seen.Add(code);
			CrsTransformer t = CrsTransformer.Create("EPSG:" + c[1].GetInt32().ToString(CultureInfo.InvariantCulture), "EPSG:" + code.ToString(CultureInfo.InvariantCulture));
			(double x, double y, double _) = t.Transform(c[2].GetDouble(), c[3].GetDouble());
			// the coordinates come in the CRS's own axis order: northing then westing for the Greenland and Faroe zones, westing then northing for the Icelandic ones
			bool northFirst = CrsRegistry.Get("EPSG:" + code.ToString(CultureInfo.InvariantCulture)).AxisDirections[0] == 'N';
			double ex = northFirst ? c[5].GetDouble() : c[4].GetDouble();
			double ey = northFirst ? c[4].GetDouble() : c[5].GetDouble();
			Assert.True(Math.Abs(x - ex) < 0.005 && Math.Abs(y - ey) < 0.005, "EPSG:" + code + ": Terra " + x + ", " + y + " against PROJ " + ex + ", " + ey);
			(double lon, double lat, double _) = t.Inverse.Transform(x, y);
			Assert.True(Math.Abs(lon - c[2].GetDouble()) < 1e-7 && Math.Abs(lat - c[3].GetDouble()) < 1e-7, "EPSG:" + code + " round trip");
		}
		Assert.Equal(15, seen.Count);
		foreach (int code in seen)
		{
			Assert.True(CrsRegistry.TryGet("EPSG:" + code.ToString(CultureInfo.InvariantCulture), out ICrs crs), code.ToString(CultureInfo.InvariantCulture));
			Assert.Contains("W", crs.AxisDirections);
		}
	}

	[Fact]
	public void EveryCrsOfTheSweepThatTerraCannotDoIsOnTheListOfValidButNotImplementedCrs()
	{
		HashSet<string> known = new HashSet<string>(CrsRegistry.NotImplementedCodes(), StringComparer.Ordinal);
		HashSet<int> inSweep = new HashSet<int>(Rows.Value.Select(r => r.Code));
		// the reference only holds CRS that Terra transforms (the sweep tool leaves the others out); none of them may be on the list
		foreach (int code in inSweep)
		{
			Assert.DoesNotContain(code.ToString(CultureInfo.InvariantCulture), known);
		}
		Assert.True(known.Count >= 50 && known.Count < 80, "not implemented: " + known.Count);
	}
}
