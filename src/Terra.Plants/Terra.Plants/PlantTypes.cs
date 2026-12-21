using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>Growth form of a plant. The form decides how the plant is drawn, how wide it grows and how it is planted and tended.</summary>
public enum PlantForm
{
	Tree,
	Conifer,
	Palm,
	Shrub,
	Climber,
	Perennial,
	Annual,
	Biennial,
	Bulb,
	Grass,
	Fern,
	Succulent,
	Groundcover,
	Bamboo,
	Aquatic
}

/// <summary>How much sun the plant needs, as the set of conditions it thrives in.</summary>
[Flags]
public enum SunNeed
{
	None = 0,
	Shade = 1,
	Part = 2,
	Full = 4
}

/// <summary>Water class: how much moisture the plant wants once established.</summary>
public enum WaterNeed
{
	Dry,
	Moderate,
	Wet
}

public enum GrowthRate
{
	Slow,
	Medium,
	Fast
}

/// <summary>How sure the author of the table is about the traits of a row. High: a common, well known plant whose classes are standard. Medium: the identity is certain, the classes come from the genus and what is generally known of the species. Low: traits are mostly inferred from the genus; check before relying on them.</summary>
public enum Confidence
{
	High,
	Medium,
	Low
}

/// <summary>The kind of food or use a plant has, when it is a crop.</summary>
public enum CropKind
{
	None,
	Vegetable,
	Herb,
	Fruit,
	Nut,
	Grain,
	Pulse
}

/// <summary>Season of the year in which a crop grows best.</summary>
public enum CropSeason
{
	Any,
	Cool,
	Warm
}

/// <summary>How a crop reacts to frost: Tender (killed by a light frost), Half (damaged by hard frost) or Hardy (survives frost).</summary>
public enum FrostHardiness
{
	Tender,
	Half,
	Hardy
}

/// <summary>How a crop is started.</summary>
public enum SowMethod
{
	Direct,
	Transplant,
	Either,
	Plant
}

/// <summary>Crop description of a plant (null for ornamental plants).</summary>
public sealed class CropInfo
{
	public CropKind Kind;

	public CropSeason Season;

	public FrostHardiness Frost;

	public SowMethod Method;

	/// <summary>Days from sowing or planting to harvest as a class: 1 = under 60, 2 = 60 to 90, 3 = 90 to 120, 4 = over 120 days; 0 = perennial crop (harvested year after year).</summary>
	public int DaysClass;

	public int DaysMin
	{
		get
		{
			switch (DaysClass)
			{
				case 1:
					return 25;
				case 2:
					return 60;
				case 3:
					return 90;
				case 4:
					return 120;
				default:
					return 0;
			}
		}
	}

	public int DaysTypical
	{
		get
		{
			switch (DaysClass)
			{
				case 1:
					return 45;
				case 2:
					return 75;
				case 3:
					return 105;
				case 4:
					return 150;
				default:
					return 0;
			}
		}
	}

	public int DaysMax
	{
		get
		{
			switch (DaysClass)
			{
				case 1:
					return 60;
				case 2:
					return 90;
				case 3:
					return 120;
				case 4:
					return 220;
				default:
					return 0;
			}
		}
	}

	public string ToText()
	{
		return Kind.ToString().ToLowerInvariant() + ":" + Season.ToString().ToLowerInvariant() + ":" + Frost.ToString().ToLowerInvariant() + ":" + Method.ToString().ToLowerInvariant() + ":" + DaysClass.ToString(CultureInfo.InvariantCulture);
	}

	public static CropInfo Parse(string text)
	{
		if (string.IsNullOrEmpty(text) || text == "-")
		{
			return null;
		}
		string[] p = text.Split(':');
		if (p.Length != 5)
		{
			throw new FormatException("crop field needs 5 parts: " + text);
		}
		CropInfo c = new CropInfo();
		c.Kind = (CropKind)Enum.Parse(typeof(CropKind), p[0], true);
		c.Season = (CropSeason)Enum.Parse(typeof(CropSeason), p[1], true);
		c.Frost = (FrostHardiness)Enum.Parse(typeof(FrostHardiness), p[2], true);
		c.Method = (SowMethod)Enum.Parse(typeof(SowMethod), p[3], true);
		c.DaysClass = int.Parse(p[4], CultureInfo.InvariantCulture);
		return c;
	}
}

/// <summary>Biogeographic regions used for the native and invasive fields. They are coarse on purpose: a plant native to a region is not native to every place in it, and an invasive plant is not a problem everywhere in the regions named. Always check the local lists.</summary>
public static class PlantRegions
{
	public sealed class Region
	{
		public string Code;

		public string En;

		public string Fr;
	}

	public static readonly IReadOnlyList<Region> All = new Region[]
	{
		R("EUR", "Europe (temperate and northern)", "Europe (tempérée et nordique)"),
		R("MED", "Mediterranean Basin", "Bassin méditerranéen"),
		R("WAS", "West and Central Asia", "Asie occidentale et centrale"),
		R("SAS", "South Asia", "Asie du Sud"),
		R("EAS", "East Asia", "Asie de l'Est"),
		R("SEA", "Southeast Asia and New Guinea", "Asie du Sud-Est et Nouvelle-Guinée"),
		R("AFN", "Sahara and Sahel", "Sahara et Sahel"),
		R("AFW", "West and Central Africa", "Afrique de l'Ouest et centrale"),
		R("AFE", "East Africa and the Horn", "Afrique de l'Est et Corne de l'Afrique"),
		R("AFS", "Southern Africa", "Afrique australe"),
		R("MAD", "Madagascar and Indian Ocean islands", "Madagascar et îles de l'océan Indien"),
		R("NAM", "North America (temperate and boreal)", "Amérique du Nord (tempérée et boréale)"),
		R("CAM", "Mexico, Central America and the Caribbean", "Mexique, Amérique centrale et Caraïbes"),
		R("SAT", "Tropical South America", "Amérique du Sud tropicale"),
		R("SAN", "Temperate South America and the southern Andes", "Amérique du Sud tempérée et Andes australes"),
		R("AUS", "Australia", "Australie"),
		R("NZL", "New Zealand", "Nouvelle-Zélande"),
		R("PAC", "Pacific islands", "Îles du Pacifique"),
		R("BOR", "Boreal and Arctic (circumpolar)", "Zone boréale et arctique (circumpolaire)"),
		R("COS", "Cosmopolitan or pantropical", "Cosmopolite ou pantropicale")
	};

	private static Region R(string code, string en, string fr)
	{
		Region r = new Region();
		r.Code = code;
		r.En = en;
		r.Fr = fr;
		return r;
	}

	public static bool IsKnown(string code)
	{
		return code != null && All.Any((Region r) => r.Code == code);
	}

	public static Region Find(string code)
	{
		return All.FirstOrDefault((Region r) => r.Code == code);
	}

	public static string Name(string code, bool french)
	{
		Region r = Find(code);
		return r == null ? code : (french ? r.Fr : r.En);
	}

	/// <summary>The coarse region a place belongs to, or null for open ocean and places the rules do not cover. The rules are rectangles and are meant to be overridden by the person when the place is near a border.</summary>
	public static string Of(double latitude, double longitude)
	{
		if (!FM.Finite(latitude) || !FM.Finite(longitude) || Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180)
		{
			return null;
		}
		double la = latitude;
		double lo = longitude;
		// islands first
		if (la >= 18 && la <= 23 && lo >= -161 && lo <= -154)
		{
			return "PAC";
		}
		if (la >= -48 && la <= -34 && lo >= 166 && lo <= 179.9)
		{
			return "NZL";
		}
		if (la >= -44 && la <= -10 && lo >= 112 && lo <= 154)
		{
			return "AUS";
		}
		if (la >= -26 && la <= -11 && lo >= 43 && lo <= 51)
		{
			return "MAD";
		}
		if (la >= -12 && la <= 1 && lo >= 131 && lo <= 151)
		{
			return "SEA";
		}
		if (la >= -12 && la <= 30 && (lo >= 160 || lo <= -140))
		{
			return "PAC";
		}
		if (la >= -12 && la <= 22 && lo >= 92 && lo <= 131)
		{
			return "SEA";
		}
		if (la > 22 && la <= 28 && lo >= 92 && lo < 100)
		{
			return "SEA";
		}
		if (la >= 22 && la <= 56 && lo >= 100 && lo <= 146)
		{
			return "EAS";
		}
		if (la >= 41 && la <= 52 && lo >= 87 && lo < 100)
		{
			return "EAS";
		}
		if (la >= 5 && la <= 37 && lo >= 60 && lo < 92)
		{
			return "SAS";
		}
		if (la >= 66.5)
		{
			return "BOR";
		}
		// the north Atlantic islands are not Europe for plants (QC-8 m5: Silver fir was shown as native in Iceland): Iceland, the Faroes and Greenland are boreal
		if (la >= 62.8 && la <= 66.6 && lo >= -25 && lo <= -12 || la >= 61.2 && la <= 62.5 && lo >= -8 && lo <= -6 || la >= 59.5 && lo >= -60 && lo <= -10)
		{
			return "BOR";
		}
		if (la >= 29 && la <= 46 && lo >= -10 && lo <= 36)
		{
			return "MED";
		}
		if (la >= 30 && la <= 38 && lo >= 36 && lo <= 44)
		{
			return "MED";
		}
		if (la >= 12 && la <= 56 && lo >= 25 && lo <= 88)
		{
			return la >= 46 && lo <= 65 ? "EUR" : "WAS";
		}
		if (la >= 35 && la <= 72 && lo >= -25 && lo <= 65)
		{
			return "EUR";
		}
		if (la > 56 && la < 66.5 && lo > 65 && lo < 100)
		{
			return "BOR";
		}
		if (la >= -36 && la <= 37 && lo >= -20 && lo <= 52)
		{
			if (la <= -12)
			{
				return "AFS";
			}
			if (la >= 14)
			{
				return "AFN";
			}
			if (lo >= 29)
			{
				return "AFE";
			}
			return "AFW";
		}
		if (la >= 7 && la < 22 && lo >= -118 && lo <= -60)
		{
			return "CAM";
		}
		if (la >= 22 && la <= 72 && lo >= -170 && lo <= -50)
		{
			return "NAM";
		}
		if (la >= -20 && la < 13 && lo >= -82 && lo <= -34)
		{
			return "SAT";
		}
		if (la >= -56 && la < -20 && lo >= -80 && lo <= -34)
		{
			return "SAN";
		}
		if (la >= 56 && la < 66.5)
		{
			return "BOR";
		}
		return null;
	}
}

/// <summary>Climate sets used by the table to say where a plant grows: groups of Koppen classes.</summary>
public static class KoppenSets
{
	public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>(StringComparer.Ordinal)
	{
		["TR"] = new string[] { "Af", "Am", "Aw" },
		["AR"] = new string[] { "BWh", "BWk", "BSh", "BSk" },
		["MD"] = new string[] { "Csa", "Csb", "Csc" },
		["ST"] = new string[] { "Cfa", "Cwa", "Cwb", "Cwc" },
		["OC"] = new string[] { "Cfb", "Cfc" },
		["CC"] = new string[] { "Dfa", "Dfb", "Dwa", "Dwb", "Dsa", "Dsb" },
		["SA"] = new string[] { "Dfc", "Dfd", "Dwc", "Dwd", "Dsc", "Dsd" },
		["PO"] = new string[] { "ET", "EF" }
	};

	/// <summary>Expands a "+" separated list of group codes and explicit Koppen classes into the sorted list of classes.</summary>
	public static List<string> Expand(string spec)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		foreach (string raw in (spec ?? "").Split(new char[] { '+', ',' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string t = raw.Trim();
			string[] g;
			if (Groups.TryGetValue(t, out g))
			{
				foreach (string z in g)
				{
					set.Add(z);
				}
			}
			else if (Koppen.IsValid(t))
			{
				set.Add(t);
			}
			else
			{
				throw new FormatException("unknown climate group or class: " + t);
			}
		}
		return Koppen.Known.Where((string z) => set.Contains(z)).ToList();
	}

	/// <summary>The group code a Koppen class belongs to.</summary>
	public static string GroupOf(string zone)
	{
		foreach (KeyValuePair<string, string[]> kv in Groups)
		{
			if (kv.Value.Contains(zone))
			{
				return kv.Key;
			}
		}
		return null;
	}
}
