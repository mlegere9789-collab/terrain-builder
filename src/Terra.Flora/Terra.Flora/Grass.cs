using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Flora;

public enum GrassSeason
{
	Cool,
	Warm
}

public sealed class GrassSpecies
{
	public string Id { get; internal set; }

	public string Latin { get; internal set; }

	public string NameEn { get; internal set; }

	public string NameFr { get; internal set; }

	public GrassSeason Season { get; internal set; }

	public Rgb Colour { get; internal set; }

	public double MowMinMm { get; internal set; }

	public double MowMaxMm { get; internal set; }

	/// <summary>Lower and upper air temperature (deg C) of the optimum growth band.</summary>
	public double OptLow { get; internal set; }

	public double OptHigh { get; internal set; }

	/// <summary>0..1 (1 = survives long dry spells).</summary>
	public double Drought { get; internal set; }

	public double Shade { get; internal set; }

	public double Traffic { get; internal set; }

	public double SeedGramsPerM2 { get; internal set; }

	/// <summary>Crop coefficient applied to reference evapotranspiration.</summary>
	public double Kc { get; internal set; }

	/// <summary>Leaf growth in mm per week at the optimum temperature with enough water.</summary>
	public double PeakGrowthMmWeek { get; internal set; }

	public IReadOnlyList<string> Zones { get; internal set; }

	public string Name(bool french)
	{
		return french ? NameFr : NameEn;
	}
}

public static class GrassLibrary
{
	private static readonly Lazy<IReadOnlyList<GrassSpecies>> Table = new Lazy<IReadOnlyList<GrassSpecies>>(Load);

	public static IReadOnlyList<GrassSpecies> All => Table.Value;

	public static GrassSpecies Find(string id)
	{
		if (id == null)
		{
			return null;
		}
		string k = id.Trim();
		return All.FirstOrDefault((GrassSpecies g) => string.Equals(g.Id, k, StringComparison.OrdinalIgnoreCase) || string.Equals(g.Latin, k, StringComparison.OrdinalIgnoreCase));
	}

	public static GrassSpecies Get(string id)
	{
		return Find(id) ?? throw new KeyNotFoundException("unknown grass species: " + id);
	}

	private static IReadOnlyList<GrassSpecies> Load()
	{
		using (Stream st = typeof(GrassLibrary).Assembly.GetManifestResourceStream("Terra.Flora.grass.psv"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Flora.grass.psv");
			}
			using (StreamReader rd = new StreamReader(st, new UTF8Encoding(false)))
			{
				List<GrassSpecies> list = new List<GrassSpecies>();
				foreach (string raw in rd.ReadToEnd().Split('\n'))
				{
					string row = raw.TrimEnd('\r');
					if (row.Length == 0 || row[0] == '#')
					{
						continue;
					}
					string[] c = row.Split('|');
					if (c.Length != 17)
					{
						throw new FormatException("grass table: expected 17 columns, found " + c.Length.ToString(CultureInfo.InvariantCulture) + " in " + c[0]);
					}
					GrassSpecies g = new GrassSpecies();
					g.Id = c[0];
					g.Latin = c[1];
					g.NameEn = c[2];
					g.NameFr = c[3];
					g.Season = (GrassSeason)Enum.Parse(typeof(GrassSeason), c[4]);
					g.Colour = Rgb.FromHex(c[5]);
					g.MowMinMm = FM.ParseInv(c[6]);
					g.MowMaxMm = FM.ParseInv(c[7]);
					g.OptLow = FM.ParseInv(c[8]);
					g.OptHigh = FM.ParseInv(c[9]);
					g.Drought = FM.ParseInv(c[10]);
					g.Shade = FM.ParseInv(c[11]);
					g.Traffic = FM.ParseInv(c[12]);
					g.SeedGramsPerM2 = FM.ParseInv(c[13]);
					g.Kc = FM.ParseInv(c[14]);
					g.PeakGrowthMmWeek = FM.ParseInv(c[15]);
					g.Zones = c[16].Split(',').Select((string z) => z.Trim()).ToList();
					list.Add(g);
				}
				return list;
			}
		}
	}

	/// <summary>Grasses suited to a climate zone, best first (exact zone, then same family); an empty zone returns all.</summary>
	public static List<GrassSpecies> ForZone(string zone)
	{
		if (string.IsNullOrEmpty(zone))
		{
			return All.ToList();
		}
		string fam = zone.Length >= 2 ? zone.Substring(0, 2) : zone;
		return All.Where((GrassSpecies g) => g.Zones.Contains(zone) || g.Zones.Any((string z) => z.StartsWith(fam, StringComparison.Ordinal))).OrderByDescending((GrassSpecies g) => g.Zones.Contains(zone) ? 1 : 0).ThenBy((GrassSpecies g) => g.Id, StringComparer.Ordinal).ToList();
	}
}

/// <summary>A lawn seed mixture: grass ids with percentages that add up to 100.</summary>
public sealed class LawnMix
{
	public sealed class Part
	{
		public string GrassId;

		public double Percent;

		public Part(string id, double percent)
		{
			GrassId = id;
			Percent = percent;
		}
	}

	public readonly List<Part> Parts = new List<Part>();

	public LawnMix Add(string id, double percent)
	{
		Parts.Add(new Part(id, percent));
		return this;
	}

	public static LawnMix Single(string id)
	{
		return new LawnMix().Add(id, 100.0);
	}

	/// <summary>Null when valid, else a short English reason: unknown grass, duplicate, negative share, or shares not adding up to 100 (+/- 0.01).</summary>
	public string Validate()
	{
		if (Parts.Count == 0)
		{
			return "the mixture is empty";
		}
		double sum = 0;
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (Part p in Parts)
		{
			if (GrassLibrary.Find(p.GrassId) == null)
			{
				return "unknown grass " + p.GrassId;
			}
			if (!seen.Add(GrassLibrary.Get(p.GrassId).Id))
			{
				return "grass " + p.GrassId + " is listed twice";
			}
			if (!(p.Percent >= 0) || !FM.Finite(p.Percent))
			{
				return "a share is negative or not a number";
			}
			sum += p.Percent;
		}
		if (Math.Abs(sum - 100.0) > 0.01)
		{
			return "the shares add up to " + FM.Inv(Math.Round(sum, 4)) + " instead of 100";
		}
		return null;
	}

	/// <summary>Scales the shares so they add up to exactly 100 (all-zero becomes an equal split).</summary>
	public LawnMix Normalised()
	{
		LawnMix m = new LawnMix();
		double sum = Parts.Sum((Part p) => Math.Max(0, p.Percent));
		foreach (Part p in Parts)
		{
			m.Add(p.GrassId, sum <= 0 ? 100.0 / Parts.Count : 100.0 * Math.Max(0, p.Percent) / sum);
		}
		return m;
	}

	/// <summary>Share-weighted mean of a per-grass quantity.</summary>
	public double Weighted(Func<GrassSpecies, double> f)
	{
		double s = 0;
		double w = 0;
		foreach (Part p in Parts)
		{
			s += f(GrassLibrary.Get(p.GrassId)) * p.Percent;
			w += p.Percent;
		}
		return w <= 0 ? 0 : s / w;
	}

	public Rgb MeanColour()
	{
		double r = Weighted((GrassSpecies g) => g.Colour.R);
		double gg = Weighted((GrassSpecies g) => g.Colour.G);
		double b = Weighted((GrassSpecies g) => g.Colour.B);
		return new Rgb((byte)Math.Round(r), (byte)Math.Round(gg), (byte)Math.Round(b));
	}

	/// <summary>Seed to buy in kilograms per grass for an area in square metres (rate x area x share).</summary>
	public List<KeyValuePair<string, double>> SeedKg(double areaM2)
	{
		List<KeyValuePair<string, double>> o = new List<KeyValuePair<string, double>>();
		foreach (Part p in Parts)
		{
			GrassSpecies g = GrassLibrary.Get(p.GrassId);
			o.Add(new KeyValuePair<string, double>(g.Id, g.SeedGramsPerM2 * areaM2 * p.Percent / 100.0 / 1000.0));
		}
		return o;
	}

	public string ToText()
	{
		return string.Join(";", Parts.Select((Part p) => p.GrassId + ":" + FM.Inv(p.Percent)));
	}

	public static LawnMix FromText(string s)
	{
		LawnMix m = new LawnMix();
		if (string.IsNullOrWhiteSpace(s))
		{
			return m;
		}
		foreach (string part in s.Split(';'))
		{
			string[] kv = part.Split(':');
			if (kv.Length != 2)
			{
				throw new FormatException("bad lawn mix: " + s);
			}
			m.Add(kv[0], FM.ParseInv(kv[1]));
		}
		return m;
	}

	/// <summary>A sensible default mixture for a climate zone: cool-season blend for cool and temperate zones, warm-season grass for hot ones.</summary>
	public static LawnMix DefaultFor(string zone)
	{
		List<GrassSpecies> ok = GrassLibrary.ForZone(zone);
		if (ok.Count == 0)
		{
			ok = GrassLibrary.All.ToList();
		}
		GrassSeason lead = ok[0].Season;
		List<GrassSpecies> same = ok.Where((GrassSpecies g) => g.Season == lead).Take(3).ToList();
		LawnMix m = new LawnMix();
		double[] shares = same.Count == 1 ? new double[] { 100 } : (same.Count == 2 ? new double[] { 60, 40 } : new double[] { 50, 30, 20 });
		for (int i = 0; i < same.Count; i++)
		{
			m.Add(same[i].Id, shares[i]);
		}
		return m;
	}
}
