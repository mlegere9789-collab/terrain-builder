using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Terra.AnyPlace;

/// <summary>
/// Which region of a country a point is in: the 50 states and the District of Columbia of the United States, from simplified outlines (Natural Earth 1:50m Admin 1, public domain,
/// quantised to about 1 km; tools/anyplace/make_region_outlines.py), and the five inhabited territories, which the country outlines already know (Puerto Rico, Guam, the U.S. Virgin Islands,
/// American Samoa, the Northern Mariana Islands). Region codes are ISO 3166-2 ("US-MA", "US-PR"). Used to list a state's data portals first for a place inside the state; it is not a border survey.
/// A point in the sea within about 20 km of a coast belongs to the nearest region of the country the coast belongs to.
/// </summary>
public static class RegionLocator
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
		public string Code;
		public string Name = "";
		public List<Poly> Polys = new List<Poly>();
	}

	private static readonly Lazy<List<Entry>> Data = new Lazy<List<Entry>>(Load);

	/// <summary>Countries whose territories are regions of the United States (ISO 3166-1 alpha-2 of the territory; the region code is "US-" plus it).</summary>
	private static readonly string[] Territories = { "PR", "GU", "VI", "AS", "MP" };

	private static List<Entry> Load()
	{
		List<Entry> list = new List<Entry>();
		using (Stream raw = typeof(RegionLocator).Assembly.GetManifestResourceStream("Terra.AnyPlace.region_outlines.json.gz"))
		{
			if (raw == null)
			{
				throw new InvalidOperationException("Missing embedded resource region_outlines.json.gz");
			}
			using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
			using (JsonDocument doc = JsonDocument.Parse(gz))
			{
				double q = doc.RootElement.GetProperty("q").GetDouble();
				foreach (JsonElement c in doc.RootElement.GetProperty("r").EnumerateArray())
				{
					Entry e = new Entry { Code = c.GetProperty("i").GetString() };
					JsonElement nm;
					if (c.TryGetProperty("n", out nm))
					{
						e.Name = nm.GetString();
					}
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

	/// <summary>Every region code that has an outline or is a territory, sorted.</summary>
	public static IReadOnlyList<string> Known => Data.Value.Select(e => e.Code).Concat(Territories.Select(t => "US-" + t)).OrderBy(c => c, StringComparer.Ordinal).ToList();

	/// <summary>The name of a region ("Massachusetts" for "US-MA"; the territory's name for "US-PR"); the code itself when unknown.</summary>
	public static string Name(string code, bool french = false)
	{
		Entry e = Data.Value.FirstOrDefault(x => x.Code == code);
		if (e != null && e.Name.Length > 0)
		{
			return e.Name;
		}
		if (code != null && code.StartsWith("US-", StringComparison.Ordinal) && Array.IndexOf(Territories, code.Substring(3)) >= 0)
		{
			Country c = Countries.ByIso2(code.Substring(3));
			return c == null ? code : c.Name(french);
		}
		return code ?? "";
	}

	/// <summary>The region code of the point ("US-MA"), or "" when the point is in no known region (another country, open sea).</summary>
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
				if (InsidePoly(p, lon, lat))
				{
					return e.Code;
				}
			}
		}
		string country = CountryLocator.Locate(lat, lon);
		if (Array.IndexOf(Territories, country) >= 0)
		{
			return "US-" + country;
		}
		if (country != "US")
		{
			return "";
		}
		// on the coast or in a gap between two simplified outlines: the nearest state within the coast tolerance
		string best = "";
		double bestD = CountryLocator.CoastToleranceDeg;
		foreach (Entry e in Data.Value)
		{
			foreach (Poly p in e.Polys)
			{
				if (lon < p.MinX - CountryLocator.CoastToleranceDeg || lon > p.MaxX + CountryLocator.CoastToleranceDeg || lat < p.MinY - CountryLocator.CoastToleranceDeg || lat > p.MaxY + CountryLocator.CoastToleranceDeg)
				{
					continue;
				}
				double d = CountryLocator.EdgeDistance(p.Rings[0], lon, lat);
				if (d < bestD)
				{
					bestD = d;
					best = e.Code;
				}
			}
		}
		return best;
	}

	/// <summary>The regions an area touches (sampled on a 9 x 9 grid, plus the centre), sorted.</summary>
	public static IReadOnlyList<string> RegionsIn(GeoBox box)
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

	private static bool InsidePoly(Poly p, double x, double y)
	{
		if (!CountryLocator.Ring(p.Rings[0], x, y))
		{
			return false;
		}
		for (int i = 1; i < p.Rings.Length; i++)
		{
			if (CountryLocator.Ring(p.Rings[i], x, y))
			{
				return false;
			}
		}
		return true;
	}
}
