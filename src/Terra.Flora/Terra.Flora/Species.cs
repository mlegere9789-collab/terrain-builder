using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Flora;

public enum GrowthForm
{
	Round,
	Oval,
	Spreading,
	Vase,
	Columnar,
	Conical,
	Weeping,
	Umbrella,
	Palm,
	Multistem,
	Irregular
}

public enum LeafKind
{
	Broad,
	Compound,
	Needle,
	Scale,
	Frond
}

public enum Phenology
{
	Evergreen,
	Deciduous,
	SemiEvergreen,
	DryDeciduous
}

public enum GenMethod
{
	LSystem,
	Colonisation
}

/// <summary>An RGB colour 0..255.</summary>
public readonly struct Rgb
{
	public readonly byte R;

	public readonly byte G;

	public readonly byte B;

	public Rgb(byte r, byte g, byte b)
	{
		R = r;
		G = g;
		B = b;
	}

	public int Packed => (R << 16) | (G << 8) | B;

	public static Rgb FromHex(string hex)
	{
		if (hex == null || hex.Length != 6)
		{
			throw new FormatException("colour must be 6 hex digits: " + hex);
		}
		return new Rgb(byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture), byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture), byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
	}

	public string Hex => R.ToString("X2", CultureInfo.InvariantCulture) + G.ToString("X2", CultureInfo.InvariantCulture) + B.ToString("X2", CultureInfo.InvariantCulture);

	public static Rgb Lerp(Rgb a, Rgb b, double t)
	{
		t = FM.Clamp01(t);
		return new Rgb((byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
	}

	public Rgb Scale(double f)
	{
		return new Rgb((byte)FM.Clamp(Math.Round(R * f), 0, 255), (byte)FM.Clamp(Math.Round(G * f), 0, 255), (byte)FM.Clamp(Math.Round(B * f), 0, 255));
	}

	public override string ToString()
	{
		return "#" + Hex;
	}
}

/// <summary>One tree species of the curated table (embedded resource Terra.Flora.species.psv).</summary>
public sealed class TreeSpecies
{
	public string Id { get; internal set; }

	public string Latin { get; internal set; }

	public string NameEn { get; internal set; }

	public string NameFr { get; internal set; }

	public GrowthForm Form { get; internal set; }

	public LeafKind Leaf { get; internal set; }

	public Phenology Phen { get; internal set; }

	public GenMethod Method { get; internal set; }

	public double HeightMin { get; internal set; }

	public double HeightTypical { get; internal set; }

	public double HeightMax { get; internal set; }

	/// <summary>Crown diameter divided by height.</summary>
	public double CrownRatio { get; internal set; }

	/// <summary>Fraction of the height that is clear trunk below the crown.</summary>
	public double ClearTrunk { get; internal set; }

	/// <summary>Trunk diameter at breast height divided by total height.</summary>
	public double DbhRatio { get; internal set; }

	/// <summary>Leaf length in metres (frond length for palms).</summary>
	public double LeafSize { get; internal set; }

	public Rgb Spring { get; internal set; }

	public Rgb Summer { get; internal set; }

	public Rgb Autumn { get; internal set; }

	public Rgb Bark { get; internal set; }

	public bool HasFlower { get; internal set; }

	public Rgb FlowerColour { get; internal set; }

	/// <summary>Day of year (northern hemisphere reference) when flowering starts.</summary>
	public int FlowerDoy { get; internal set; }

	public int FlowerDays { get; internal set; }

	public bool HasFruit { get; internal set; }

	public Rgb FruitColour { get; internal set; }

	public IReadOnlyList<string> Zones { get; internal set; }

	public double BranchAngle { get; internal set; }

	/// <summary>0 = branches straight, 1 = strongly drooping.</summary>
	public double Droop { get; internal set; }

	/// <summary>Years to reach the typical height (about 90 percent).</summary>
	public int MatureAge { get; internal set; }

	public string Origin { get; internal set; }

	public string Name(bool french)
	{
		return french ? NameFr : NameEn;
	}

	public bool SuitableFor(string zone)
	{
		return Zones.Contains(zone, StringComparer.Ordinal);
	}

	public override string ToString()
	{
		return Id;
	}
}

/// <summary>Lookup and search over the embedded species table.</summary>
public static class SpeciesLibrary
{
	private static readonly Lazy<IReadOnlyList<TreeSpecies>> Table = new Lazy<IReadOnlyList<TreeSpecies>>(Load);

	public static IReadOnlyList<TreeSpecies> All => Table.Value;

	public static IEnumerable<string> Ids => All.Select((TreeSpecies s) => s.Id);

	public static TreeSpecies Find(string id)
	{
		if (id == null)
		{
			return null;
		}
		string k = id.Trim();
		foreach (TreeSpecies s in All)
		{
			if (string.Equals(s.Id, k, StringComparison.OrdinalIgnoreCase) || string.Equals(s.Latin, k, StringComparison.OrdinalIgnoreCase))
			{
				return s;
			}
		}
		return null;
	}

	public static TreeSpecies Get(string id)
	{
		return Find(id) ?? throw new KeyNotFoundException("unknown tree species: " + id);
	}

	/// <summary>Accent- and case-insensitive search over id, Latin, English and French names. Best hits first.</summary>
	public static List<TreeSpecies> Search(string query)
	{
		string q = Fold(query ?? "");
		if (q.Length == 0)
		{
			return All.OrderBy((TreeSpecies s) => s.NameEn, StringComparer.Ordinal).ToList();
		}
		List<KeyValuePair<double, TreeSpecies>> hits = new List<KeyValuePair<double, TreeSpecies>>();
		foreach (TreeSpecies s in All)
		{
			double best = 0;
			foreach (string field in new string[] { s.Latin, s.NameEn, s.NameFr, s.Id.Replace('-', ' ') })
			{
				string f = Fold(field);
				if (f == q)
				{
					best = Math.Max(best, 100);
				}
				else if (f.StartsWith(q, StringComparison.Ordinal))
				{
					best = Math.Max(best, 80);
				}
				else if (f.Split(' ').Any((string w) => w.StartsWith(q, StringComparison.Ordinal)))
				{
					best = Math.Max(best, 60);
				}
				else if (f.Contains(q))
				{
					best = Math.Max(best, 30);
				}
			}
			if (best > 0)
			{
				hits.Add(new KeyValuePair<double, TreeSpecies>(best, s));
			}
		}
		return hits.OrderByDescending((KeyValuePair<double, TreeSpecies> h) => h.Key).ThenBy((KeyValuePair<double, TreeSpecies> h) => h.Value.Id, StringComparer.Ordinal).Select((KeyValuePair<double, TreeSpecies> h) => h.Value).ToList();
	}

	public static string Fold(string s)
	{
		string d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
		StringBuilder sb = new StringBuilder();
		foreach (char c in d)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
			{
				sb.Append(c == '\'' ? ' ' : c);
			}
		}
		return sb.ToString().Trim();
	}

	private static IReadOnlyList<TreeSpecies> Load()
	{
		using (Stream st = typeof(SpeciesLibrary).Assembly.GetManifestResourceStream("Terra.Flora.species.psv"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Flora.species.psv");
			}
			using (StreamReader rd = new StreamReader(st, new UTF8Encoding(false)))
			{
				return Parse(rd.ReadToEnd());
			}
		}
	}

	internal static IReadOnlyList<TreeSpecies> Parse(string text)
	{
		List<TreeSpecies> list = new List<TreeSpecies>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		int line = 0;
		foreach (string raw in text.Split('\n'))
		{
			line++;
			string row = raw.TrimEnd('\r');
			if (row.Length == 0 || row[0] == '#')
			{
				continue;
			}
			string[] c = row.Split('|');
			if (c.Length != 28)
			{
				throw new FormatException("species table line " + line.ToString(CultureInfo.InvariantCulture) + ": expected 28 columns, found " + c.Length.ToString(CultureInfo.InvariantCulture));
			}
			TreeSpecies s = new TreeSpecies();
			s.Id = c[0];
			s.Latin = c[1];
			s.NameEn = c[2];
			s.NameFr = c[3];
			s.Form = (GrowthForm)Enum.Parse(typeof(GrowthForm), c[4]);
			s.Leaf = (LeafKind)Enum.Parse(typeof(LeafKind), c[5]);
			s.Phen = (Phenology)Enum.Parse(typeof(Phenology), c[6]);
			s.Method = (GenMethod)Enum.Parse(typeof(GenMethod), c[7]);
			s.HeightMin = FM.ParseInv(c[8]);
			s.HeightTypical = FM.ParseInv(c[9]);
			s.HeightMax = FM.ParseInv(c[10]);
			s.CrownRatio = FM.ParseInv(c[11]);
			s.ClearTrunk = FM.ParseInv(c[12]);
			s.DbhRatio = FM.ParseInv(c[13]);
			s.LeafSize = FM.ParseInv(c[14]);
			s.Spring = Rgb.FromHex(c[15]);
			s.Summer = Rgb.FromHex(c[16]);
			s.Autumn = Rgb.FromHex(c[17]);
			s.Bark = Rgb.FromHex(c[18]);
			s.HasFlower = c[19] != "-";
			s.FlowerColour = s.HasFlower ? Rgb.FromHex(c[19]) : new Rgb(0, 0, 0);
			s.FlowerDoy = int.Parse(c[20], CultureInfo.InvariantCulture);
			s.FlowerDays = int.Parse(c[21], CultureInfo.InvariantCulture);
			s.HasFruit = c[22] != "-";
			s.FruitColour = s.HasFruit ? Rgb.FromHex(c[22]) : new Rgb(0, 0, 0);
			s.Zones = c[23].Split(',').Select((string z) => z.Trim()).ToList();
			s.BranchAngle = FM.ParseInv(c[24]);
			s.Droop = FM.ParseInv(c[25]);
			s.MatureAge = int.Parse(c[26], CultureInfo.InvariantCulture);
			s.Origin = c[27];
			if (!seen.Add(s.Id))
			{
				throw new FormatException("duplicate species id " + s.Id);
			}
			list.Add(s);
		}
		return list;
	}
}
