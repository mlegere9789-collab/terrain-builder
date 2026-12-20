using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m3: which EPSG coordinate systems differ from PROJ by more than 5 cm, and why. The sweep is made by <c>tools/CrsRef/sweep_vs_proj.py run work --seed 4242 --random 3 --corners --list --emit ...</c> (3 random points and the
/// four corners of the area of use, inset 4 %, of every one of 6 585 CRS; PROJ 9.8.1 without grids is the reference, its answers are stored, nothing is typed by hand). The list below is the WHOLE list: a CRS that differs and is
/// not in it fails this test, and so does one in it that no longer differs (the list and <c>docs/QC5_FIXI.md</c> are then to be updated).
/// </summary>
public sealed class CrsAboveFiveCentimetresTests
{
	private enum Kind
	{
		/// <summary>The accuracy is stated at every point and covers the difference (within 1.5 times).</summary>
		Stated,
		/// <summary>At the points where the difference is large the answer is a ballpark (accuracy not stated, AllowBallpark needed); where an accuracy is stated it covers the difference.</summary>
		BallparkOutsideTheOperationsAreas
	}

	private static readonly Dictionary<int, (Kind Kind, double MaxM, string Why)> Expected = Build();

	private static Dictionary<int, (Kind, double, string)> Build()
	{
		var d = new Dictionary<int, (Kind, double, string)>();
		void Add(string why, Kind kind, double max, params int[] codes)
		{
			foreach (int c in codes)
			{
				d.Add(c, (kind, max, why));
			}
		}
		Add("Greek datum: PROJ's operation (a geographic offset on the Bessel latitude and longitude read on GRS 80, then a translation) is not a 7-parameter shift; the registry keeps its best fit (residual 9 m) with the accuracy 10.8 m (QC-5 m2)", Kind.Stated, 10.0, 4120, 4815);
		Add("Anguilla 1957: EPSG states 10 m for its only operation; PROJ's operation for the other direction differs by 0.66 m (both valid)", Kind.Stated, 0.7, 2000, 4600);
		Add("S-JTSK (Ferro): the Ferro prime meridian: PROJ's WGS 84 to Ferro list holds another operation; the registry raises the stated accuracy to the largest difference PROJ shows (169 m)", Kind.Stated, 171.0, 2065, 4818, 5221);
		Add("MGI (Ferro): outside the two Austrian areas of its operations PROJ has a 6 m operation of its own for the Ferro datum that the registry (which takes the operations of the Greenwich datum MGI) does not: Terra answers with a flagged ballpark (accuracy not stated, AllowBallpark required) there", Kind.BallparkOutsideTheOperationsAreas, 140.0, 4805);
		Add("Monte Mario (Rome) and the other prime-meridian variants: PROJ gives only a ballpark in the WGS 84 to variant direction; the registry states the largest difference PROJ shows (QC-1 N-13)", Kind.BallparkOutsideTheOperationsAreas, 85.0, 4806, 4820, 5329);
		Add("ONGD14 (Oman): EPSG lists two valid operations (0.1 m and one 1.3 m away); the registry applies the first, PROJ's WGS 84 to ONGD14 list holds the other: the stated accuracy is the difference, 1.36 m (QC-5 m3)", Kind.Stated, 1.4, 7372, 7373, 7374, 7375, 7376);
		Add("MGI (Ferro) Austria zones: the Ferro variant of MGI to WGS 84 (8): PROJ differs by 0.2 to 0.75 m from the Greenwich operation; the stated accuracy is 0.877 m", Kind.Stated, 0.8, 31253, 31283, 31289, 31290);
		return d;
	}

	private sealed class Point
	{
		public int Code;
		public double Lon;
		public double Lat;
		public double Px;
		public double Py;
	}

	private static readonly Lazy<List<Point>> Rows = new Lazy<List<Point>>(Load);

	private static List<Point> Load()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "crs_sweep_corners_reference.json.gz");
		using FileStream fs = File.OpenRead(path);
		using GZipStream gz = new GZipStream(fs, CompressionMode.Decompress);
		using JsonDocument doc = JsonDocument.Parse(gz);
		Assert.Contains("pyproj", doc.RootElement.GetProperty("generated_by").GetString());
		return doc.RootElement.GetProperty("rows").EnumerateArray().Select(r => new Point { Code = r[0].GetInt32(), Lon = r[1].GetDouble(), Lat = r[2].GetDouble(), Px = r[3].GetDouble(), Py = r[4].GetDouble() }).ToList();
	}

	private sealed class Outcome
	{
		public int Code;
		public double WorstM;
		public double WorstAccuracyAtWorst = double.NaN;
		public bool AnyNaNWhereItDiffers;
		public double AccuracyWhereStatedWorst;
	}

	private static double GeoMetres(double dlon, double dlat, double lat)
	{
		dlon = ((dlon + 540.0) % 360.0) - 180.0;
		return Math.Sqrt(Math.Pow(dlon * 111320.0 * Math.Cos(lat * Math.PI / 180.0), 2) + Math.Pow(dlat * 110574.0, 2));
	}

	private static readonly Lazy<Dictionary<int, Outcome>> Outcomes = new Lazy<Dictionary<int, Outcome>>(Compute);

	private static Dictionary<int, Outcome> Compute()
	{
		var result = new Dictionary<int, Outcome>();
		foreach (IGrouping<int, Point> g in Rows.Value.GroupBy(r => r.Code))
		{
			string code = "EPSG:" + g.Key.ToString(CultureInfo.InvariantCulture);
			CrsTransformer t = CrsTransformer.Create("EPSG:4326", code, new TransformOptions { AllowBallpark = true });
			ICrs crs = CrsRegistry.Get(code);
			bool geo = crs is GeographicCrs || (crs is CompoundCrs c && c.Horizontal is GeographicCrs);
			var o = new Outcome { Code = g.Key };
			foreach (Point p in g)
			{
				(double x, double y, double _) = t.Transform(p.Lon, p.Lat);
				double diff = geo ? GeoMetres(x - p.Px, y - p.Py, p.Lat) : Math.Sqrt((x - p.Px) * (x - p.Px) + (y - p.Py) * (y - p.Py));
				double acc = t.AccuracyAt(p.Lon, p.Lat);
				if (diff > o.WorstM)
				{
					o.WorstM = diff;
					o.WorstAccuracyAtWorst = acc;
				}
				if (diff > 0.05 && double.IsNaN(acc))
				{
					o.AnyNaNWhereItDiffers = true;
				}
				if (diff > 0.05 && !double.IsNaN(acc) && diff > 1.5 * acc && diff > 5.0)
				{
					o.AccuracyWhereStatedWorst = Math.Max(o.AccuracyWhereStatedWorst, diff - acc);
				}
			}
			result[g.Key] = o;
		}
		return result;
	}

	[Fact]
	public void TheReferenceHoldsEveryCrsWithThreeRandomPointsAndTheFourCornersOfItsArea()
	{
		Assert.True(Rows.Value.Select(r => r.Code).Distinct().Count() > 6000);
		Assert.True(Rows.Value.Count > 40000, "rows: " + Rows.Value.Count);
	}

	[Fact]
	public void EveryCrsMoreThanFiveCentimetresFromProjIsOnTheListAndNoneOnTheListHasHealed()
	{
		HashSet<int> over = new HashSet<int>(Outcomes.Value.Values.Where(o => o.WorstM > 0.05).Select(o => o.Code));
		List<string> problems = new List<string>();
		foreach (int c in over.Where(c => !Expected.ContainsKey(c)))
		{
			problems.Add("EPSG:" + c + " differs from PROJ by " + Outcomes.Value[c].WorstM.ToString("0.000", CultureInfo.InvariantCulture) + " m and is not on the list (fix it or document it)");
		}
		foreach (int c in Expected.Keys.Where(c => !over.Contains(c)))
		{
			problems.Add("EPSG:" + c + " is on the list but no longer differs from PROJ: remove it from the list and from docs/QC5_FIXI.md");
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
		Assert.Equal(20, over.Count);
	}

	[Fact]
	public void TheDifferenceOfEachListedCrsIsWithinItsDocumentedBoundAndItsAccuracyIsHonest()
	{
		List<string> problems = new List<string>();
		foreach (var (code, (kind, max, why)) in Expected)
		{
			Outcome o = Outcomes.Value[code];
			if (o.WorstM > max)
			{
				problems.Add("EPSG:" + code + " differs by " + o.WorstM.ToString("0.000", CultureInfo.InvariantCulture) + " m, above its documented " + max + " m (" + why.Substring(0, 30) + "...)");
			}
			if (kind == Kind.Stated && o.AnyNaNWhereItDiffers)
			{
				problems.Add("EPSG:" + code + " states no accuracy at a point where it differs from PROJ");
			}
			if (o.AccuracyWhereStatedWorst > 0.0)
			{
				problems.Add("EPSG:" + code + " states an accuracy below the difference by " + o.AccuracyWhereStatedWorst + " m");
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void TheOngdFourteenFamilyNowStatesWhatPersistsBetweenTheTwoValidOperations()
	{
		// before QC-5 the registry stated 0.1 m for a result that PROJ puts 1.1 to 1.4 m away
		foreach (int code in new[] { 7372, 7373, 7374, 7375, 7376 })
		{
			CrsTransformer t = CrsTransformer.Create("EPSG:4326", "EPSG:" + code.ToString(CultureInfo.InvariantCulture));
			Assert.InRange(t.AccuracyAt(57.0, 21.0), 1.3, 1.5);
			Assert.True(Outcomes.Value[code].WorstM <= t.AccuracyAt(57.0, 21.0), "EPSG:" + code);
		}
	}

	[Fact]
	public void AGreekCrsIsNoLongerABallparkAndItsStatedAccuracyCoversProj()
	{
		foreach (int code in new[] { 4120, 4815 })
		{
			Outcome o = Outcomes.Value[code];
			Assert.False(o.AnyNaNWhereItDiffers, "EPSG:" + code);
			Assert.True(o.WorstM <= o.WorstAccuracyAtWorst, "EPSG:" + code + " differs by " + o.WorstM + " m, states " + o.WorstAccuracyAtWorst + " m");
		}
	}
}
