using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Terra.Geodesy;

/// <summary>
/// One coordinate system the numbers of a file might be in (FixZ). It is a SUGGESTION: the wizard shows it, says so, and applies nothing until the person confirms it.
/// </summary>
/// <param name="Id">"EPSG:2249".</param>
/// <param name="Name">"NAD83 / Massachusetts Mainland (ftUS)".</param>
/// <param name="UnitId">The unit of the plan coordinates: "m", "usft", "ft" or "other".</param>
/// <param name="CentreLon">Longitude of the middle of the data if the numbers are in this system.</param>
/// <param name="CentreLat">Latitude of the middle of the data if the numbers are in this system.</param>
/// <param name="DistanceKm">Distance from the place that was given to that middle (NaN without a place).</param>
/// <param name="AreaDegrees2">Size of the area of use in square degrees (smaller = a more specific system).</param>
/// <param name="PlaceMatched">True when a place was given and the middle of the data lies within the radius of it.</param>
/// <param name="Alternatives">The systems of the same projection on another datum (they put the data within about a kilometre of this one, so they are one answer for the person): "EPSG:6492  NAD83(2011) / Massachusetts Mainland (ftUS)".</param>
public sealed record CrsSuggestion(string Id, string Name, string UnitId, double CentreLon, double CentreLat, double DistanceKm, double AreaDegrees2, bool PlaceMatched, IReadOnlyList<string>? Alternatives = null)
{
	/// <summary>"EPSG:2249  NAD83 / Massachusetts Mainland (ftUS)  (US survey feet)".</summary>
	public string Label(bool french)
	{
		return Id + "  " + Name + "  (" + UnitWords(UnitId, french) + ")";
	}

	/// <summary>The unit in words, in the language asked.</summary>
	public static string UnitWords(string unitId, bool french)
	{
		switch (unitId)
		{
		case "m":
			return french ? "mètres" : "metres";
		case "usft":
			return french ? "pieds US" : "US survey feet";
		case "ft":
			return french ? "pieds" : "feet";
		default:
			return french ? "autre unité" : "other unit";
		}
	}
}

/// <summary>
/// "Suggest from the data" (FixZ): a point cloud or raster that states no coordinate system is a normal delivery, and the person usually knows only where it is. From the extent of the numbers, the place named in the
/// Where? box when there is one, and the whole registry, this proposes the coordinate systems in which those numbers would land where the data should be. Nothing here decides: the answer is a short list to confirm.
/// The rule: a projected system is a candidate when the middle of the data, turned into longitude and latitude by that system, lies inside the system's own area of use and (when a place is given) within
/// <see cref="DefaultRadiusKm"/> of the place; the nearest come first, ties go to the more specific (smaller) area of use. No country, state or datum is built in.
/// </summary>
public static class CrsSuggest
{
	/// <summary>How far from the place the middle of the data may land (kilometres).</summary>
	public const double DefaultRadiusKm = 100.0;

	private static readonly object CacheLock = new object();

	private static List<CrsInfo>? _projected;

	private static List<CrsInfo> Projected()
	{
		lock (CacheLock)
		{
			if (_projected == null)
			{
				_projected = CrsRegistry.All().Where(i => i.Kind == CrsKind.Projected && i.AreaOfUse != null && i.AreaOfUse.Length >= 4 && !double.IsNaN(i.AreaOfUse[0])).ToList();
			}
			return _projected;
		}
	}

	/// <summary>Great-circle distance in kilometres.</summary>
	public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
	{
		double r = 6371.0088;
		double p1 = lat1 * Math.PI / 180.0;
		double p2 = lat2 * Math.PI / 180.0;
		double dp = p2 - p1;
		double dl = (lon2 - lon1) * Math.PI / 180.0;
		double a = Math.Sin(dp / 2.0) * Math.Sin(dp / 2.0) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2.0) * Math.Sin(dl / 2.0);
		return 2.0 * r * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
	}

	private static double AreaSize(double[] b)
	{
		double w = b[2] - b[0];
		if (w < 0.0)
		{
			w += 360.0;
		}
		return Math.Max(0.0, w) * Math.Max(0.0, b[3] - b[1]);
	}

	private static string UnitOf(double metresPerUnit)
	{
		if (Math.Abs(metresPerUnit - 1.0) < 1E-12)
		{
			return "m";
		}
		if (Math.Abs(metresPerUnit - VerticalUnitChoice.UsSurveyFoot) < 1E-9)
		{
			return "usft";
		}
		if (Math.Abs(metresPerUnit - VerticalUnitChoice.InternationalFoot) < 1E-9)
		{
			return "ft";
		}
		return "other";
	}

	/// <summary>
	/// The coordinate systems in which the box <paramref name="minX"/>..<paramref name="maxX"/> by <paramref name="minY"/>..<paramref name="maxY"/> (the numbers of the file, east and north) lies where it should.
	/// </summary>
	/// <param name="placeLat">Latitude of the place in degrees, or NaN when there is none.</param>
	/// <param name="placeLon">Longitude of the place in degrees, or NaN.</param>
	/// <param name="max">How many to return (the wizard shows 5).</param>
	/// <param name="radiusKm">How far from the place the data may land.</param>
	public static IReadOnlyList<CrsSuggestion> Suggest(double minX, double maxX, double minY, double maxY, double placeLat, double placeLon, int max = 5, double radiusKm = DefaultRadiusKm, CancellationToken ct = default(CancellationToken))
	{
		List<CrsSuggestion> found = new List<CrsSuggestion>();
		if (!(IsFinite(minX) && IsFinite(maxX) && IsFinite(minY) && IsFinite(maxY)) || maxX < minX || maxY < minY || max <= 0)
		{
			return found;
		}
		bool hasPlace = IsFinite(placeLat) && IsFinite(placeLon) && Math.Abs(placeLat) <= 90.0 && Math.Abs(placeLon) <= 180.0;
		double cx = (minX + maxX) / 2.0;
		double cy = (minY + maxY) / 2.0;
		double[][] probes = { new[] { cx, cy }, new[] { minX, minY }, new[] { maxX, minY }, new[] { minX, maxY }, new[] { maxX, maxY } };
		ICrs wgs84 = CrsRegistry.Get("EPSG:4326");
		foreach (CrsInfo info in Projected())
		{
			ct.ThrowIfCancellationRequested();
			double[] area = info.AreaOfUse!;
			if (hasPlace && !DatumOperation.AreaContains(Grow(area, 0.25), placeLon, placeLat))
			{
				continue;
			}
			if (!CrsRegistry.TryGet(info.Id, out ICrs crs) || !(crs is ProjectedCrs projected))
			{
				continue;
			}
			// only the systems whose first axis is east or north (the others count in directions no delivery uses)
			string axes = projected.AxisDirections ?? "EN";
			bool swapped = axes.Length >= 1 && (axes[0] == 'N' || axes[0] == 'S') && axes.Length >= 2 && (axes[1] == 'E' || axes[1] == 'W');
			if (!swapped && !(axes.Length >= 2 && axes[0] == 'E' && axes[1] == 'N'))
			{
				continue;
			}
			double[]? centre = null;
			bool ok = true;
			try
			{
				CrsTransformer t = CrsTransformer.Create(crs, wgs84, new TransformOptions { AllowBallpark = true });
				for (int i = 0; i < probes.Length && ok; i++)
				{
					double px = probes[i][0];
					double py = probes[i][1];
					(double X, double Y, double Z) ll = swapped ? t.Transform(py, px) : t.Transform(px, py);
					if (!IsFinite(ll.X) || !IsFinite(ll.Y) || Math.Abs(ll.Y) > 90.0 || Math.Abs(ll.X) > 360.0)
					{
						ok = false;
					}
					else if (i == 0)
					{
						centre = new[] { ll.X, ll.Y };
						ok = DatumOperation.AreaContains(area, ll.X, ll.Y);
					}
					else
					{
						// the corners may reach a little beyond the published area of use (its box is rough), never far
						ok = DatumOperation.AreaContains(Grow(area, 0.6), ll.X, ll.Y);
					}
				}
			}
			catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is InvalidOperationException || ex is NotSupportedException || ex is ArithmeticException || ex is KeyNotFoundException || ex is FormatException)
			{
				ok = false;
			}
			if (!ok || centre == null)
			{
				continue;
			}
			double dist = hasPlace ? DistanceKm(placeLat, placeLon, centre[1], centre[0]) : double.NaN;
			if (hasPlace && dist > radiusKm)
			{
				continue;
			}
			found.Add(new CrsSuggestion(info.Id, info.Name, UnitOf(projected.UnitToMetre), centre[0], centre[1], dist, AreaSize(area), hasPlace));
		}
		// the same projection on several datums (WGS 84, SIRGAS, PSAD56 ... of one UTM zone) is one answer, not five: the systems that put the data at the same spot are grouped under the nearest of them
		IEnumerable<CrsSuggestion> sorted = hasPlace
			? found.OrderBy(s => Math.Round(s.DistanceKm * 2.0)).ThenByDescending(s => s.AreaDegrees2).ThenBy(s => CodeNumber(s.Id))
			: found.OrderBy(s => s.AreaDegrees2).ThenBy(s => CodeNumber(s.Id));
		List<CrsSuggestion> leaders = new List<CrsSuggestion>();
		List<List<CrsSuggestion>> members = new List<List<CrsSuggestion>>();
		foreach (CrsSuggestion s in sorted)
		{
			int at = -1;
			for (int i = 0; i < leaders.Count; i++)
			{
				if (leaders[i].UnitId == s.UnitId && DistanceKm(leaders[i].CentreLat, leaders[i].CentreLon, s.CentreLat, s.CentreLon) < 1.5)
				{
					at = i;
					break;
				}
			}
			if (at < 0)
			{
				leaders.Add(s);
				members.Add(new List<CrsSuggestion>());
			}
			else
			{
				members[at].Add(s);
			}
		}
		List<CrsSuggestion> grouped = new List<CrsSuggestion>();
		for (int i = 0; i < leaders.Count; i++)
		{
			grouped.Add(members[i].Count == 0 ? leaders[i] : leaders[i] with { Alternatives = members[i].OrderBy(m => CodeNumber(m.Id)).Select(m => m.Id + "  " + m.Name).ToList() });
		}
		return grouped.Take(max).ToList();
	}

	private static long CodeNumber(string id)
	{
		string digits = new string(id.Where(char.IsDigit).ToArray());
		return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : long.MaxValue;
	}

	private static bool IsFinite(double v)
	{
		return !double.IsNaN(v) && !double.IsInfinity(v);
	}

	private static double[] Grow(double[] a, double by)
	{
		return new[] { a[0] - by, a[1] - by, a[2] + by, a[3] + by };
	}
}
