using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Terra.AnyPlace;

/// <summary>
/// Which country a point is in, from simplified outlines (Natural Earth 1:50m, public domain, quantised to about 1 km).
/// Good enough to choose a country's data and credit; it is not a border survey. Points in the sea within about 20 km of a coast
/// belong to the nearest country.
/// </summary>
public static class CountryLocator
{
	private sealed class Poly
	{
		public double[][] Rings;
		public double MinX;
		public double MinY;
		public double MaxX;
		public double MaxY;
	}

	private sealed class Entry
	{
		public string Iso2;
		public List<Poly> Polys = new List<Poly>();
	}

	private static readonly Lazy<List<Entry>> Data = new Lazy<List<Entry>>(Load);

	/// <summary>Tolerance for points just off the coast, in degrees (about 20 km).</summary>
	public const double CoastToleranceDeg = 0.18;

	private static List<Entry> Load()
	{
		List<Entry> list = new List<Entry>();
		using (Stream raw = typeof(CountryLocator).Assembly.GetManifestResourceStream("Terra.AnyPlace.country_outlines.json.gz"))
		{
			if (raw == null)
			{
				throw new InvalidOperationException("Missing embedded resource country_outlines.json.gz");
			}
			using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
			using (JsonDocument doc = JsonDocument.Parse(gz))
			{
				double q = doc.RootElement.GetProperty("q").GetDouble();
				foreach (JsonElement c in doc.RootElement.GetProperty("c").EnumerateArray())
				{
					Entry e = new Entry { Iso2 = c.GetProperty("i").GetString() };
					foreach (JsonElement poly in c.GetProperty("p").EnumerateArray())
					{
						List<double[]> rings = new List<double[]>();
						foreach (JsonElement ring in poly.EnumerateArray())
						{
							double[] pts = new double[ring.GetArrayLength()];
							int k = 0;
							foreach (JsonElement v in ring.EnumerateArray())
							{
								pts[k++] = v.GetInt32() / q;
							}
							rings.Add(pts);
						}
						Poly p = new Poly { Rings = rings.ToArray() };
						p.MinX = p.MinY = double.MaxValue;
						p.MaxX = p.MaxY = double.MinValue;
						double[] outer = p.Rings[0];
						for (int i = 0; i < outer.Length; i += 2)
						{
							p.MinX = Math.Min(p.MinX, outer[i]);
							p.MaxX = Math.Max(p.MaxX, outer[i]);
							p.MinY = Math.Min(p.MinY, outer[i + 1]);
							p.MaxY = Math.Max(p.MaxY, outer[i + 1]);
						}
						e.Polys.Add(p);
					}
					list.Add(e);
				}
			}
		}
		return list;
	}

	public static IReadOnlyList<string> Known => Data.Value.Select(e => e.Iso2).Distinct(StringComparer.Ordinal).ToList();

	/// <summary>ISO 3166 alpha-2 of the country containing the point (or the nearest coast within 20 km); "" in open sea, polar ice outside any country.</summary>
	public static string Locate(double lat, double lon)
	{
		lon = Num.WrapLon(lon);
		foreach (Entry e in Data.Value)
		{
			foreach (Poly p in e.Polys)
			{
				if (lon < p.MinX || lon > p.MaxX || lat < p.MinY || lat > p.MaxY)
				{
					continue;
				}
				if (Inside(p, lon, lat))
				{
					return e.Iso2;
				}
			}
		}
		string best = "";
		double bestD = CoastToleranceDeg;
		foreach (Entry e in Data.Value)
		{
			foreach (Poly p in e.Polys)
			{
				if (lon < p.MinX - CoastToleranceDeg || lon > p.MaxX + CoastToleranceDeg || lat < p.MinY - CoastToleranceDeg || lat > p.MaxY + CoastToleranceDeg)
				{
					continue;
				}
				double d = EdgeDistance(p.Rings[0], lon, lat);
				if (d < bestD)
				{
					bestD = d;
					best = e.Iso2;
				}
			}
		}
		return best;
	}

	/// <summary>Points that lie inside a country (a 10 x 10 grid over each outline's box, the points that locate in the country, at most <paramref name="max"/>): lat, lon pairs. Used to tell which coordinate systems cover the country (FixZ).</summary>
	public static IReadOnlyList<(double Lat, double Lon)> InteriorPoints(string iso2, int max = 40)
	{
		List<(double, double)> points = new List<(double, double)>();
		foreach (Entry e in Data.Value.Where(x => string.Equals(x.Iso2, iso2, StringComparison.OrdinalIgnoreCase)))
		{
			foreach (Poly p in e.Polys)
			{
				int n = 10;
				for (int i = 0; i < n && points.Count < max; i++)
				{
					for (int j = 0; j < n && points.Count < max; j++)
					{
						double lon = p.MinX + (p.MaxX - p.MinX) * (i + 0.5) / n;
						double lat = p.MinY + (p.MaxY - p.MinY) * (j + 0.5) / n;
						if (Inside(p, lon, lat))
						{
							points.Add((lat, lon));
						}
					}
				}
			}
		}
		return points;
	}

	/// <summary>Countries touched by an area (sampled on a 9 x 9 grid, plus the centre).</summary>
	public static IReadOnlyList<string> CountriesIn(GeoBox box)
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		int n = 8;
		foreach (GeoBox part in box.Parts())
		{
			for (int i = 0; i <= n; i++)
			{
				for (int j = 0; j <= n; j++)
				{
					string c = Locate(part.South + (part.North - part.South) * j / n, part.West + (part.East - part.West) * i / n);
					if (c.Length > 0)
					{
						set.Add(c);
					}
				}
			}
		}
		string cc = Locate(box.CenterLat, box.CenterLon);
		if (cc.Length > 0)
		{
			set.Add(cc);
		}
		return set.ToList();
	}

	private static bool Inside(Poly p, double x, double y)
	{
		if (!Ring(p.Rings[0], x, y))
		{
			return false;
		}
		for (int i = 1; i < p.Rings.Length; i++)
		{
			if (Ring(p.Rings[i], x, y))
			{
				return false;
			}
		}
		return true;
	}

	internal static bool Ring(double[] r, double x, double y)
	{
		bool inside = false;
		int n = r.Length / 2;
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			double xi = r[2 * i];
			double yi = r[2 * i + 1];
			double xj = r[2 * j];
			double yj = r[2 * j + 1];
			if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi)
			{
				inside = !inside;
			}
		}
		return inside;
	}

	internal static double EdgeDistance(double[] r, double x, double y)
	{
		double best = double.MaxValue;
		int n = r.Length / 2;
		double cosLat = Math.Max(0.05, Math.Cos(Num.Rad(y)));
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			double ax = r[2 * j] * cosLat;
			double ay = r[2 * j + 1];
			double bx = r[2 * i] * cosLat;
			double by = r[2 * i + 1];
			double px = x * cosLat;
			double dx = bx - ax;
			double dy = by - ay;
			double l2 = dx * dx + dy * dy;
			double t = l2 == 0 ? 0 : Num.Clamp(((px - ax) * dx + (y - ay) * dy) / l2, 0.0, 1.0);
			double d = Math.Sqrt(Math.Pow(px - (ax + t * dx), 2) + Math.Pow(y - (ay + t * dy), 2));
			best = Math.Min(best, d);
		}
		return best;
	}
}
