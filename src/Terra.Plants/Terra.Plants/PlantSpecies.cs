using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>One row of the curated plant table. Every value is a class or a range written by the authors from general horticultural and botanical knowledge; none is a measurement. The Confidence field says how much the traits of the row can be trusted, and a horticulturist should check the table before it is relied on.</summary>
public sealed class PlantSpecies
{
	public string Id { get; internal set; }

	public string Latin { get; internal set; }

	public string Genus { get; internal set; }

	public string Family { get; internal set; }

	public string NameEn { get; internal set; }

	/// <summary>French common name; empty when the authors do not know a reliable one (the Latin name is shown then).</summary>
	public string NameFr { get; internal set; }

	public PlantForm Form { get; internal set; }

	/// <summary>Adult height class 1 to 8 (see <see cref="PlantTraits.HeightRange"/>).</summary>
	public int HeightClass { get; internal set; }

	/// <summary>Coldest and warmest USDA-style hardiness zone (1 to 13) in which the plant is normally grown outdoors.</summary>
	public int ZoneMin { get; internal set; }

	public int ZoneMax { get; internal set; }

	public IReadOnlyList<string> Koppen { get; internal set; }

	public IReadOnlyList<string> Native { get; internal set; }

	public IReadOnlyList<string> Invasive { get; internal set; }

	public WaterNeed Water { get; internal set; }

	public SunNeed Sun { get; internal set; }

	public GrowthRate Growth { get; internal set; }

	/// <summary>0 = none, 1 = low, 2 = good, 3 = very good value for pollinating insects.</summary>
	public int Pollinator { get; internal set; }

	/// <summary>0 to 3 value as food, nesting or shelter for wildlife.</summary>
	public int Habitat { get; internal set; }

	/// <summary>Seasons of bloom in local terms: sp, su, au, wi, yr (all year), wet, dry.</summary>
	public IReadOnlyList<string> Bloom { get; internal set; }

	/// <summary>Flower colour class: white, yellow, orange, red, pink, purple, blue, green, brown, mixed or empty.</summary>
	public string FlowerColour { get; internal set; }

	public IReadOnlyList<string> Tags { get; internal set; }

	public CropInfo Crop { get; internal set; }

	/// <summary>Id of the same species in Terra.Flora (3D tree generator); empty when it is not a Flora species.</summary>
	public string FloraId { get; internal set; }

	public Confidence Confidence { get; internal set; }

	public string Name(bool french)
	{
		return french && NameFr.Length > 0 ? NameFr : NameEn;
	}

	public bool HasTag(string tag)
	{
		return Tags.Contains(tag);
	}

	public bool IsWoody => Form == PlantForm.Tree || Form == PlantForm.Conifer || Form == PlantForm.Palm || Form == PlantForm.Shrub || Form == PlantForm.Bamboo || (Form == PlantForm.Climber && HasTag("woody"));

	public bool IsTreeLike => Form == PlantForm.Tree || Form == PlantForm.Conifer || Form == PlantForm.Palm;

	public bool IsAnnualLike => Form == PlantForm.Annual || Form == PlantForm.Biennial;

	public bool IsEvergreen => HasTag("evergreen") || Form == PlantForm.Conifer && !HasTag("deciduous");

	public bool IsNativeTo(string region)
	{
		return region != null && (Native.Contains(region) || Native.Contains("COS"));
	}

	public bool IsInvasiveIn(string region)
	{
		return region != null && Invasive.Contains(region);
	}

	public override string ToString()
	{
		return Id;
	}
}

/// <summary>Sizes and spacings that follow from the classes of a row.</summary>
public static class PlantTraits
{
	private static readonly double[] Lo = { 0, 0.05, 0.15, 0.5, 1.5, 4, 10, 20, 40 };

	private static readonly double[] Hi = { 0, 0.15, 0.5, 1.5, 4, 10, 20, 40, 100 };

	/// <summary>Adult height range in metres for the class of the plant.</summary>
	public static void HeightRange(PlantSpecies s, out double lo, out double hi)
	{
		if (s.FloraId.Length > 0)
		{
			TreeSpecies t = SpeciesLibrary.Find(s.FloraId);
			if (t != null)
			{
				lo = t.HeightMin;
				hi = t.HeightMax;
				return;
			}
		}
		int c = Math.Max(1, Math.Min(8, s.HeightClass));
		lo = Lo[c];
		hi = Hi[c];
	}

	/// <summary>Typical adult height in metres: the geometric middle of the class, or the typical height of the Terra.Flora species when the plant is one of them (so both modules draw the same tree).</summary>
	public static double HeightTypical(PlantSpecies s)
	{
		if (s.FloraId.Length > 0)
		{
			TreeSpecies t = SpeciesLibrary.Find(s.FloraId);
			if (t != null)
			{
				return t.HeightTypical;
			}
		}
		double lo;
		double hi;
		HeightRange(s, out lo, out hi);
		return Math.Round(Math.Sqrt(lo * hi), 2);
	}

	/// <summary>Adult spread (diameter) in metres: the typical height times a ratio that depends on the growth form and on the tags columnar, spreading and weeping.</summary>
	public static double SpreadTypical(PlantSpecies s)
	{
		double h = HeightTypical(s);
		double ratio;
		switch (s.Form)
		{
			case PlantForm.Tree:
				ratio = 0.7;
				break;
			case PlantForm.Conifer:
				ratio = 0.4;
				break;
			case PlantForm.Palm:
				ratio = 0.35;
				break;
			case PlantForm.Shrub:
				ratio = 1.0;
				break;
			case PlantForm.Climber:
				ratio = 0.5;
				break;
			case PlantForm.Perennial:
				ratio = 0.8;
				break;
			case PlantForm.Annual:
			case PlantForm.Biennial:
				ratio = 0.6;
				break;
			case PlantForm.Bulb:
				ratio = 0.4;
				break;
			case PlantForm.Grass:
				ratio = 1.0;
				break;
			case PlantForm.Fern:
				ratio = 1.3;
				break;
			case PlantForm.Succulent:
				ratio = 1.2;
				break;
			case PlantForm.Groundcover:
				ratio = 5.0;
				break;
			case PlantForm.Bamboo:
				ratio = 0.5;
				break;
			default:
				ratio = 1.5;
				break;
		}
		if (s.HasTag("columnar"))
		{
			ratio *= 0.4;
		}
		else if (s.HasTag("spreading"))
		{
			ratio *= 1.4;
		}
		return Math.Round(Math.Max(0.05, h * ratio), 2);
	}

	/// <summary>Distance between plants of this kind in a bed, in metres: the adult spread times the density factor (1.0 = plants just touch when grown).</summary>
	public static double Spacing(PlantSpecies s, double densityFactor)
	{
		double sp = SpreadTypical(s);
		return Math.Round(Math.Max(0.08, sp * Math.Max(0.3, densityFactor)), 3);
	}
}

/// <summary>The curated plant table (embedded resource Terra.Plants.species.psv) with lookup, search and filters.</summary>
public static class PlantLibrary
{
	public const int Columns = 24;

	private static readonly Lazy<IReadOnlyList<PlantSpecies>> Table = new Lazy<IReadOnlyList<PlantSpecies>>(Load);

	private static readonly Lazy<Dictionary<string, PlantSpecies>> ById = new Lazy<Dictionary<string, PlantSpecies>>(() => Table.Value.ToDictionary((PlantSpecies s) => s.Id, StringComparer.Ordinal));

	private static readonly Lazy<Dictionary<string, PlantSpecies>> ByFlora = new Lazy<Dictionary<string, PlantSpecies>>(() => Table.Value.Where((PlantSpecies s) => s.FloraId.Length > 0).ToDictionary((PlantSpecies s) => s.FloraId, StringComparer.Ordinal));

	public static IReadOnlyList<PlantSpecies> All => Table.Value;

	public static int Count => Table.Value.Count;

	public static PlantSpecies Find(string idOrName)
	{
		if (idOrName == null)
		{
			return null;
		}
		string k = idOrName.Trim();
		PlantSpecies s;
		if (ById.Value.TryGetValue(k, out s))
		{
			return s;
		}
		string low = k.ToLowerInvariant();
		foreach (PlantSpecies x in All)
		{
			if (string.Equals(x.Latin, k, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, low, StringComparison.Ordinal))
			{
				return x;
			}
		}
		return null;
	}

	public static PlantSpecies Get(string id)
	{
		return Find(id) ?? throw new KeyNotFoundException("unknown plant: " + id);
	}

	/// <summary>The plant row that stands for a Terra.Flora tree species, or null.</summary>
	public static PlantSpecies ForFlora(string floraId)
	{
		PlantSpecies s;
		return floraId != null && ByFlora.Value.TryGetValue(floraId, out s) ? s : null;
	}

	public static IEnumerable<PlantSpecies> OfGenus(string genus)
	{
		return All.Where((PlantSpecies s) => string.Equals(s.Genus, genus, StringComparison.OrdinalIgnoreCase));
	}

	public static IEnumerable<string> Genera => All.Select((PlantSpecies s) => s.Genus).Distinct(StringComparer.Ordinal).OrderBy((string g) => g, StringComparer.Ordinal);

	/// <summary>Accent- and case-insensitive search over id, Latin, English and French names (and tags). Best hits first; an empty query returns everything sorted by English name.</summary>
	public static List<PlantSpecies> Search(string query, IEnumerable<PlantSpecies> within = null)
	{
		IEnumerable<PlantSpecies> pool = within ?? All;
		string q = SpeciesLibrary.Fold(query ?? "");
		if (q.Length == 0)
		{
			return pool.OrderBy((PlantSpecies s) => s.NameEn, StringComparer.Ordinal).ThenBy((PlantSpecies s) => s.Id, StringComparer.Ordinal).ToList();
		}
		string[] words = q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		List<KeyValuePair<double, PlantSpecies>> hits = new List<KeyValuePair<double, PlantSpecies>>();
		foreach (PlantSpecies s in pool)
		{
			string[] fields = new string[] { SpeciesLibrary.Fold(s.Latin), SpeciesLibrary.Fold(s.NameEn), SpeciesLibrary.Fold(s.NameFr), SpeciesLibrary.Fold(s.Id.Replace('-', ' ')), SpeciesLibrary.Fold(string.Join(" ", s.Tags)), SpeciesLibrary.Fold(s.Family) };
			double total = 0;
			bool all = true;
			foreach (string w in words)
			{
				double best = 0;
				for (int i = 0; i < fields.Length; i++)
				{
					string f = fields[i];
					double weight = i >= 4 ? 0.3 : 1.0;
					double sc = 0;
					if (f.Length == 0)
					{
						continue;
					}
					if (f == w)
					{
						sc = 100;
					}
					else if (f.StartsWith(w, StringComparison.Ordinal))
					{
						sc = 80;
					}
					else if (f.Split(' ').Any((string t) => t.StartsWith(w, StringComparison.Ordinal)))
					{
						sc = 60;
					}
					else if (f.Contains(w))
					{
						sc = 25;
					}
					best = Math.Max(best, sc * weight);
				}
				if (best == 0)
				{
					all = false;
					break;
				}
				total += best;
			}
			if (all)
			{
				hits.Add(new KeyValuePair<double, PlantSpecies>(total, s));
			}
		}
		return hits.OrderByDescending((KeyValuePair<double, PlantSpecies> h) => h.Key).ThenBy((KeyValuePair<double, PlantSpecies> h) => h.Value.Id, StringComparer.Ordinal).Select((KeyValuePair<double, PlantSpecies> h) => h.Value).ToList();
	}

	private static IReadOnlyList<PlantSpecies> Load()
	{
		using (Stream st = typeof(PlantLibrary).Assembly.GetManifestResourceStream("Terra.Plants.species.psv"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Plants.species.psv");
			}
			using (StreamReader rd = new StreamReader(st, new UTF8Encoding(false)))
			{
				return Parse(rd.ReadToEnd());
			}
		}
	}

	private static List<string> List(string c)
	{
		return c == "-" || c.Length == 0 ? new List<string>() : c.Split(',').Select((string x) => x.Trim()).Where((string x) => x.Length > 0).ToList();
	}

	internal static IReadOnlyList<PlantSpecies> Parse(string text)
	{
		List<PlantSpecies> list = new List<PlantSpecies>();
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
			if (c.Length != Columns)
			{
				throw new FormatException("plant table line " + line.ToString(CultureInfo.InvariantCulture) + ": expected " + Columns.ToString(CultureInfo.InvariantCulture) + " columns, found " + c.Length.ToString(CultureInfo.InvariantCulture));
			}
			PlantSpecies s = new PlantSpecies();
			s.Id = c[0];
			s.Latin = c[1];
			s.Genus = c[2];
			s.Family = c[3];
			s.NameEn = c[4];
			s.NameFr = c[5];
			s.Form = (PlantForm)Enum.Parse(typeof(PlantForm), c[6], true);
			s.HeightClass = int.Parse(c[7], CultureInfo.InvariantCulture);
			s.ZoneMin = int.Parse(c[8], CultureInfo.InvariantCulture);
			s.ZoneMax = int.Parse(c[9], CultureInfo.InvariantCulture);
			s.Koppen = List(c[10]);
			s.Native = List(c[11]);
			s.Invasive = List(c[12]);
			s.Water = c[13] == "D" ? WaterNeed.Dry : (c[13] == "W" ? WaterNeed.Wet : WaterNeed.Moderate);
			SunNeed sun = SunNeed.None;
			foreach (char ch in c[14])
			{
				sun |= ch == 'F' ? SunNeed.Full : (ch == 'P' ? SunNeed.Part : SunNeed.Shade);
			}
			s.Sun = sun;
			s.Growth = c[15] == "S" ? GrowthRate.Slow : (c[15] == "F" ? GrowthRate.Fast : GrowthRate.Medium);
			s.Pollinator = int.Parse(c[16], CultureInfo.InvariantCulture);
			s.Habitat = int.Parse(c[17], CultureInfo.InvariantCulture);
			s.Bloom = List(c[18]);
			s.FlowerColour = c[19] == "-" ? "" : c[19];
			s.Tags = List(c[20]);
			s.Crop = CropInfo.Parse(c[21]);
			s.FloraId = c[22] == "-" ? "" : c[22];
			s.Confidence = c[23] == "H" ? Confidence.High : (c[23] == "L" ? Confidence.Low : Confidence.Medium);
			if (!seen.Add(s.Id))
			{
				throw new FormatException("duplicate plant id " + s.Id);
			}
			list.Add(s);
		}
		return list;
	}
}
