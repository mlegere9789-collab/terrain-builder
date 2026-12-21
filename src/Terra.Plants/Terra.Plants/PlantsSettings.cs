using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Flora;

namespace Terra.Plants;

public enum PlantsOptionType
{
	Number,
	Integer,
	Bool,
	Choice,
	Text
}

/// <summary>The page of the garden dialog that shows a setting.</summary>
public enum PlantsPage
{
	Site,
	Plants,
	Layout,
	Calendar
}

/// <summary>One adjustable setting of the garden tools.</summary>
public sealed class PlantsOption
{
	public string Path;

	public PlantsOptionType Type;

	public PlantsPage Page;

	public double Min;

	public double Max;

	public string Default;

	public string[] Choices;

	/// <summary>True for the few settings a beginner needs; the rest sit under "More settings".</summary>
	public bool Common;

	public string Unit = "";
}

/// <summary>All garden settings with their ranges, defaults and validation.</summary>
public sealed class PlantsSettings
{
	public static readonly string[] Lights = { "shade", "part", "full" };

	public static readonly string[] Moistures = { "dry", "moderate", "wet" };

	public static readonly string[] Soils = { "acid", "neutral", "alkaline" };

	public static readonly string[] Styles = { "drifts", "rows", "grid", "scatter" };

	public static readonly string[] Views = { "front", "island" };

	public static readonly string[] Stocks = { "seed", "plug", "pot", "large" };

	public static readonly string[] Details = { "high", "medium", "low", "proxy" };

	public static readonly string[] SaveChoices = { "none", "csv", "ics", "both" };

	public static readonly string[] GoalNames = { "Pollinators", "Wildlife", "Food", "Fragrance", "Colour", "Screening", "Shade", "LowWater", "CutFlowers", "Groundcover" };

	public static readonly string[] FilterChoices = new string[] { "any" }.Concat(Enum.GetNames(typeof(PlantForm)).Select((string n) => n.ToLowerInvariant())).ToArray();

	public static readonly string[] ClimateChoices = new string[] { "auto" }.Concat(Koppen.Known).ToArray();

	public static readonly string[] RegionChoices = new string[] { "auto" }.Concat(PlantRegions.All.Select((PlantRegions.Region r) => r.Code)).ToArray();

	public static readonly IReadOnlyList<PlantsOption> Options = Build();

	private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

	private static List<PlantsOption> Build()
	{
		List<PlantsOption> o = new List<PlantsOption>();
		Action<string, PlantsOptionType, PlantsPage, double, double, string, bool, string, string[]> add = delegate(string path, PlantsOptionType t, PlantsPage pg, double min, double max, string def, bool common, string unit, string[] choices)
		{
			PlantsOption x = new PlantsOption();
			x.Path = path;
			x.Type = t;
			x.Page = pg;
			x.Min = min;
			x.Max = max;
			x.Default = def;
			x.Common = common;
			x.Unit = unit;
			x.Choices = choices;
			o.Add(x);
		};
		add("Site.Climate", PlantsOptionType.Choice, PlantsPage.Site, 0, 0, "auto", true, "", ClimateChoices);
		add("Site.Region", PlantsOptionType.Choice, PlantsPage.Site, 0, 0, "auto", true, "", RegionChoices);
		add("Site.Light", PlantsOptionType.Choice, PlantsPage.Site, 0, 0, "full", true, "", Lights);
		add("Site.Moisture", PlantsOptionType.Choice, PlantsPage.Site, 0, 0, "moderate", true, "", Moistures);
		add("Site.Soil", PlantsOptionType.Choice, PlantsPage.Site, 0, 0, "neutral", true, "", Soils);
		add("Site.Irrigated", PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "false", true, "", null);
		add("Site.NativeOnly", PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "false", true, "", null);
		add("Site.AvoidInvasive", PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "true", true, "", null);
		add("Site.AvoidToxic", PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "false", true, "", null);
		add("Site.Hardiness", PlantsOptionType.Integer, PlantsPage.Site, 0, 13, "0", false, "", null);
		add("Site.Latitude", PlantsOptionType.Number, PlantsPage.Site, -90, 90, "", false, "deg", null);
		add("Site.Longitude", PlantsOptionType.Number, PlantsPage.Site, -180, 180, "", false, "deg", null);
		add("Site.Salty", PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "false", false, "", null);
		add("Site.MaxHeight", PlantsOptionType.Number, PlantsPage.Site, 0, 60, "0", false, "m", null);
		foreach (string g in GoalNames)
		{
			bool common = g == "Pollinators" || g == "Wildlife" || g == "Food" || g == "LowWater";
			add("Goals." + g, PlantsOptionType.Bool, PlantsPage.Site, 0, 0, "false", common, "", null);
		}
		add("Plants.List", PlantsOptionType.Text, PlantsPage.Plants, 0, 0, "", true, "", null);
		add("Plants.Filter", PlantsOptionType.Choice, PlantsPage.Plants, 0, 0, "any", true, "", FilterChoices);
		add("Plants.Count", PlantsOptionType.Integer, PlantsPage.Plants, 1, 40, "10", true, "", null);
		add("Layout.Style", PlantsOptionType.Choice, PlantsPage.Layout, 0, 0, "drifts", true, "", Styles);
		add("Layout.View", PlantsOptionType.Choice, PlantsPage.Layout, 0, 0, "front", true, "", Views);
		add("Layout.Density", PlantsOptionType.Number, PlantsPage.Layout, 0.4, 1.6, "0.8", true, "", null);
		add("Layout.Stock", PlantsOptionType.Choice, PlantsPage.Layout, 0, 0, "pot", true, "", Stocks);
		add("Layout.Age", PlantsOptionType.Number, PlantsPage.Layout, -1, 100, "0", true, "years", null);
		add("Layout.Detail", PlantsOptionType.Choice, PlantsPage.Layout, 0, 0, "medium", true, "", Details);
		add("Layout.Date", PlantsOptionType.Text, PlantsPage.Layout, 0, 0, "", false, "", null);
		add("Layout.EdgeBuffer", PlantsOptionType.Number, PlantsPage.Layout, 0, 2, "0.15", false, "m", null);
		add("Layout.FrontEdge", PlantsOptionType.Integer, PlantsPage.Layout, -1, 999, "-1", false, "", null);
		add("Layout.Variants", PlantsOptionType.Integer, PlantsPage.Layout, 1, 16, "3", false, "", null);
		add("Layout.HeightTolerance", PlantsOptionType.Number, PlantsPage.Layout, 0.5, 40, "8", false, "%", null);
		add("Layout.MaxPlants", PlantsOptionType.Integer, PlantsPage.Layout, 10, 100000, "5000", false, "", null);
		add("Layout.Seed", PlantsOptionType.Integer, PlantsPage.Layout, 0, 2147483647, "0", false, "", null);
		add("Layout.Check", PlantsOptionType.Bool, PlantsPage.Layout, 0, 0, "true", false, "", null);
		add("Calendar.Save", PlantsOptionType.Choice, PlantsPage.Calendar, 0, 0, "none", true, "", SaveChoices);
		add("Calendar.Year", PlantsOptionType.Integer, PlantsPage.Calendar, 0, 2200, "0", true, "", null);
		add("Calendar.Efficiency", PlantsOptionType.Number, PlantsPage.Calendar, 0.3, 1, "0.75", false, "", null);
		add("Calendar.Watering", PlantsOptionType.Bool, PlantsPage.Calendar, 0, 0, "true", false, "", null);
		return o;
	}

	public static PlantsOption Find(string path)
	{
		return Options.FirstOrDefault((PlantsOption x) => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
	}

	public PlantsSettings()
	{
		foreach (PlantsOption x in Options)
		{
			_values[x.Path] = x.Default;
		}
	}

	public string Get(string path)
	{
		PlantsOption o = Find(path) ?? throw new KeyNotFoundException("unknown setting " + path);
		return _values[o.Path];
	}

	public double Num(string path)
	{
		string v = Get(path);
		return v.Length == 0 ? double.NaN : FM.ParseInv(v);
	}

	public int Int(string path)
	{
		return (int)Math.Round(Num(path));
	}

	public bool Bool(string path)
	{
		return string.Equals(Get(path), "true", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Sets a value given as text (invariant culture). Throws a TerraException (E1065 / E1060) when it is out of range or not valid.</summary>
	public void Set(string path, string value)
	{
		PlantsOption o = Find(path) ?? throw new KeyNotFoundException("unknown setting " + path);
		string v = (value ?? "").Trim();
		switch (o.Type)
		{
			case PlantsOptionType.Number:
			case PlantsOptionType.Integer:
				{
					if (v.Length == 0 && o.Default.Length == 0)
					{
						_values[o.Path] = "";
						return;
					}
					double d;
					if (!FM.TryParseInv(v, out d) || !FM.Finite(d) || d < o.Min || d > o.Max || (o.Type == PlantsOptionType.Integer && Math.Abs(d - Math.Round(d)) > 1e-9))
					{
						throw PlantsErrors.Of(PlantsMessages.BadSetting(o.Path, FM.TryParseInv(v, out d) ? d : double.NaN, o.Min, o.Max));
					}
					_values[o.Path] = o.Type == PlantsOptionType.Integer ? Math.Round(d).ToString("0", CultureInfo.InvariantCulture) : FM.Inv(d);
					return;
				}
			case PlantsOptionType.Bool:
				if (!string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) && !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase))
				{
					throw PlantsErrors.Of(PlantsMessages.BadSetting(o.Path, double.NaN, 0, 1));
				}
				_values[o.Path] = v.ToLowerInvariant();
				return;
			case PlantsOptionType.Choice:
				{
					string hit = o.Choices.FirstOrDefault((string c) => string.Equals(c, v, StringComparison.OrdinalIgnoreCase));
					if (hit == null)
					{
						throw PlantsErrors.Of(PlantsMessages.BadSetting(o.Path, double.NaN, 0, o.Choices.Length - 1));
					}
					_values[o.Path] = hit;
					return;
				}
			default:
				if (o.Path == "Plants.List" && v.Length > 0)
				{
					PlantPalette.Parse(v);
				}
				if (o.Path == "Layout.Date" && v.Length > 0)
				{
					DateTime dt;
					if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
					{
						throw PlantsErrors.Of(PlantsMessages.BadSetting(o.Path, double.NaN, 0, 0));
					}
				}
				_values[o.Path] = v;
				return;
		}
	}

	public string ToJson()
	{
		using (MemoryStream ms = new MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
			{
				w.WriteStartObject();
				w.WriteNumber("version", 1);
				foreach (PlantsOption o in Options.OrderBy((PlantsOption x) => x.Path, StringComparer.Ordinal))
				{
					w.WriteString(o.Path, _values[o.Path]);
				}
				w.WriteEndObject();
			}
			return Encoding.UTF8.GetString(ms.ToArray());
		}
	}

	public static PlantsSettings FromJson(string json)
	{
		PlantsSettings s = new PlantsSettings();
		if (string.IsNullOrWhiteSpace(json))
		{
			return s;
		}
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			foreach (JsonProperty p in doc.RootElement.EnumerateObject())
			{
				if (p.Name == "version")
				{
					continue;
				}
				if (Find(p.Name) != null && p.Value.ValueKind == JsonValueKind.String)
				{
					s.Set(p.Name, p.Value.GetString());
				}
			}
		}
		return s;
	}

	public PlantsSettings Clone()
	{
		return FromJson(ToJson());
	}

	public GardenGoals Goals
	{
		get
		{
			GardenGoals g = GardenGoals.None;
			foreach (string n in GoalNames)
			{
				if (Bool("Goals." + n))
				{
					g |= (GardenGoals)Enum.Parse(typeof(GardenGoals), n);
				}
			}
			return g;
		}
	}

	public LayoutStyle Style => (LayoutStyle)Array.IndexOf(Styles, Get("Layout.Style"));

	public ViewMode View => (ViewMode)Array.IndexOf(Views, Get("Layout.View"));

	public StockSize Stock => (StockSize)Array.IndexOf(Stocks, Get("Layout.Stock"));

	public TreeLod Detail => (TreeLod)Array.IndexOf(Details, Get("Layout.Detail"));

	public SiteLight Light => (SiteLight)Array.IndexOf(Lights, Get("Site.Light"));

	public WaterNeed Moisture => (WaterNeed)Array.IndexOf(Moistures, Get("Site.Moisture"));

	public SoilReaction Soil => (SoilReaction)Array.IndexOf(Soils, Get("Site.Soil"));

	/// <summary>The date the garden is drawn on: the setting, else the fallback (today).</summary>
	public DateTime DrawDate(DateTime fallback)
	{
		string t = Get("Layout.Date");
		if (t.Length == 0)
		{
			return fallback;
		}
		DateTime dt;
		return DateTime.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt) ? dt : fallback;
	}
}

/// <summary>The list of chosen plants as stored in a setting: id:weight:count entries separated by commas.</summary>
public static class PlantPalette
{
	public static List<BedEntry> Parse(string text)
	{
		List<BedEntry> list = new List<BedEntry>();
		foreach (string raw in (text ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string[] p = raw.Trim().Split(':');
			if (PlantLibrary.Find(p[0]) == null)
			{
				throw PlantsErrors.Of(PlantsMessages.UnknownPlant(p[0]));
			}
			BedEntry e = new BedEntry();
			e.SpeciesId = PlantLibrary.Find(p[0]).Id;
			double w = 1.0;
			int n = 0;
			if (p.Length > 1 && p[1].Length > 0)
			{
				if (!FM.TryParseInv(p[1], out w) || w < 0 || w > 1000)
				{
					throw PlantsErrors.Of(PlantsMessages.BadSetting("Plants.List", w, 0, 1000));
				}
			}
			if (p.Length > 2 && p[2].Length > 0)
			{
				double dn;
				if (!FM.TryParseInv(p[2], out dn) || dn < 0 || dn > 100000)
				{
					throw PlantsErrors.Of(PlantsMessages.BadSetting("Plants.List", dn, 0, 100000));
				}
				n = (int)Math.Round(dn);
			}
			e.Weight = w;
			e.Count = n;
			list.Add(e);
		}
		return list;
	}

	public static string ToText(IEnumerable<BedEntry> entries)
	{
		return string.Join(",", entries.Select((BedEntry e) => e.SpeciesId + ":" + FM.Inv(e.Weight) + ":" + e.Count.ToString(CultureInfo.InvariantCulture)));
	}
}

/// <summary>Where on Earth a model is: decides the climate, the hemisphere and the region of the garden.</summary>
public static class PlantsSite
{
	public sealed class Resolved
	{
		public ISiteClimate Climate;

		public string Region;

		public double Latitude;

		public double Longitude;

		/// <summary>True when the climate class or region had to be taken from the position (a message tells the person).</summary>
		public bool Assumed;
	}

	/// <summary>Chooses the climate, region and position from the settings and the model's own position (terrain coordinate system or the document's earth anchor). Returns null when no latitude is known at all; the dialog then asks.</summary>
	public static Resolved Resolve(PlantsSettings s, double modelLatitude, double modelLongitude, MonthlyClimate measured = null, double measuredExtremeMinC = double.NaN)
	{
		double lat = s.Num("Site.Latitude");
		double lon = s.Num("Site.Longitude");
		if (!FM.Finite(lat) || Math.Abs(lat) > 90)
		{
			lat = modelLatitude;
			if (!FM.Finite(lon))
			{
				lon = modelLongitude;
			}
		}
		if (!FM.Finite(lat) || Math.Abs(lat) > 90)
		{
			return null;
		}
		if (!FM.Finite(lon))
		{
			lon = modelLongitude;
		}
		Resolved r = new Resolved();
		r.Latitude = lat;
		r.Longitude = FM.Finite(lon) ? lon : double.NaN;
		string cls = s.Get("Site.Climate");
		int hardy = s.Int("Site.Hardiness");
		bool classGiven = cls != "auto";
		r.Climate = SiteClimates.Resolve(classGiven ? cls : null, hardy, lat, r.Longitude, measured, measuredExtremeMinC);
		string region = s.Get("Site.Region");
		r.Region = region != "auto" ? region : PlantRegions.Of(lat, r.Longitude);
		r.Assumed = (!classGiven && measured == null) || (region == "auto" && measured == null);
		return r;
	}

	public static SiteBrief ToBrief(PlantsSettings s, Resolved site)
	{
		SiteBrief b = new SiteBrief();
		b.Climate = site.Climate;
		b.Region = site.Region;
		b.Light = s.Light;
		b.SoilMoisture = s.Moisture;
		b.Soil = s.Soil;
		b.Irrigated = s.Bool("Site.Irrigated");
		b.Salty = s.Bool("Site.Salty");
		b.NativeOnly = s.Bool("Site.NativeOnly");
		b.AvoidInvasive = s.Bool("Site.AvoidInvasive");
		b.AvoidToxic = s.Bool("Site.AvoidToxic");
		b.MaxHeight = s.Num("Site.MaxHeight");
		b.Goals = s.Goals;
		return b;
	}

	public static PlantFilter ToFilter(PlantsSettings s)
	{
		PlantFilter f = new PlantFilter();
		string form = s.Get("Plants.Filter");
		if (form != "any")
		{
			f.Forms.Add((PlantForm)Enum.Parse(typeof(PlantForm), form, true));
		}
		return f;
	}

	public static GardenInput ToInput(PlantsSettings s, Resolved site, DateTime today)
	{
		GardenInput g = new GardenInput();
		g.Brief = ToBrief(s, site);
		g.Palette = PlantPalette.Parse(s.Get("Plants.List"));
		g.Style = s.Style;
		g.View = s.View;
		g.Density = s.Num("Layout.Density");
		g.EdgeBuffer = s.Num("Layout.EdgeBuffer");
		g.FrontEdge = s.Int("Layout.FrontEdge");
		g.Stock = s.Stock;
		g.AgeYears = s.Num("Layout.Age");
		g.Date = s.DrawDate(today);
		g.MaxPlants = s.Int("Layout.MaxPlants");
		g.Lod = s.Detail;
		g.Variants = s.Int("Layout.Variants");
		g.HeightTolerancePercent = s.Num("Layout.HeightTolerance");
		g.Check = s.Bool("Layout.Check");
		g.ScheduleOptions = new ScheduleOptions { Irrigated = g.Brief.Irrigated, IncludeWatering = s.Bool("Calendar.Watering"), Efficiency = s.Num("Calendar.Efficiency") };
		int seed = s.Int("Layout.Seed");
		g.Seed = seed > 0 ? (ulong)seed : 1UL;
		return g;
	}
}

/// <summary>Searchable settings catalogue (EN/FR labels, tips and keywords) of the garden settings; mirrors the shape of the main SettingsCatalog.json.</summary>
public static class PlantsSettingsCatalog
{
	public sealed class Entry
	{
		public string Path;

		public bool Common;

		public string LabelEn;

		public string TipEn;

		public string LabelFr;

		public string TipFr;

		public string[] KwEn;

		public string[] KwFr;
	}

	private static readonly Lazy<IReadOnlyList<Entry>> Table = new Lazy<IReadOnlyList<Entry>>(Load);

	public static IReadOnlyList<Entry> All => Table.Value;

	public static Entry Find(string path)
	{
		return All.FirstOrDefault((Entry e) => string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Settings in the catalogue that no option uses, and options without a catalogue entry (both must be empty).</summary>
	public static IReadOnlyList<string> Mismatches()
	{
		List<string> m = new List<string>();
		foreach (Entry e in All)
		{
			if (PlantsSettings.Find(e.Path) == null)
			{
				m.Add("orphan:" + e.Path);
			}
		}
		foreach (PlantsOption o in PlantsSettings.Options)
		{
			if (Find(o.Path) == null)
			{
				m.Add("missing:" + o.Path);
			}
		}
		return m;
	}

	private static IReadOnlyList<Entry> Load()
	{
		using (Stream st = typeof(PlantsSettingsCatalog).Assembly.GetManifestResourceStream("Terra.Plants.SettingsCatalog.json"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Plants.SettingsCatalog.json");
			}
			using (JsonDocument doc = JsonDocument.Parse(st))
			{
				List<Entry> list = new List<Entry>();
				foreach (JsonElement e in doc.RootElement.GetProperty("settings").EnumerateArray())
				{
					JsonElement en = e.GetProperty("en");
					JsonElement fr = e.GetProperty("fr");
					Entry x = new Entry();
					x.Path = e.GetProperty("path").GetString();
					x.Common = e.GetProperty("tier").GetString() == "common";
					x.LabelEn = en.GetProperty("label").GetString();
					x.TipEn = en.GetProperty("tip").GetString();
					x.LabelFr = fr.GetProperty("label").GetString();
					x.TipFr = fr.GetProperty("tip").GetString();
					x.KwEn = en.GetProperty("keywords").EnumerateArray().Select((JsonElement k) => k.GetString()).ToArray();
					x.KwFr = fr.GetProperty("keywords").EnumerateArray().Select((JsonElement k) => k.GetString()).ToArray();
					list.Add(x);
				}
				return list;
			}
		}
	}

	/// <summary>Search over labels, tips and keywords in both languages (accent- and case-insensitive); best match first. An empty query returns everything in catalogue order.</summary>
	public static List<Entry> Search(string query)
	{
		string q = SpeciesLibrary.Fold(query ?? "");
		if (q.Length == 0)
		{
			return All.ToList();
		}
		string[] words = q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		List<KeyValuePair<double, Entry>> hits = new List<KeyValuePair<double, Entry>>();
		foreach (Entry e in All)
		{
			double score = 0;
			string pathFold = SpeciesLibrary.Fold(e.Path.Replace('.', ' '));
			string labels = SpeciesLibrary.Fold(e.LabelEn + " " + e.LabelFr);
			string kws = SpeciesLibrary.Fold(string.Join(" ", e.KwEn) + " " + string.Join(" ", e.KwFr));
			string tips = SpeciesLibrary.Fold(e.TipEn + " " + e.TipFr);
			bool all = true;
			foreach (string w in words)
			{
				double s = 0;
				if (SpeciesLibrary.Fold(e.LabelEn) == w || SpeciesLibrary.Fold(e.LabelFr) == w)
				{
					s = 100;
				}
				else if (labels.Split(' ').Any((string t) => t.StartsWith(w, StringComparison.Ordinal)))
				{
					s = 80;
				}
				else if (kws.Split(' ').Any((string t) => t.StartsWith(w, StringComparison.Ordinal)))
				{
					s = 70;
				}
				else if (pathFold.Contains(w))
				{
					s = 50;
				}
				else if (labels.Contains(w) || kws.Contains(w))
				{
					s = 40;
				}
				else if (tips.Contains(w))
				{
					s = 15;
				}
				if (s == 0)
				{
					all = false;
					break;
				}
				score += s;
			}
			if (all)
			{
				hits.Add(new KeyValuePair<double, Entry>(score + (e.Common ? 5 : 0), e));
			}
		}
		return hits.OrderByDescending((KeyValuePair<double, Entry> h) => h.Key).ThenBy((KeyValuePair<double, Entry> h) => h.Value.Path, StringComparer.Ordinal).Select((KeyValuePair<double, Entry> h) => h.Value).ToList();
	}
}

public enum PlantsControl
{
	PlantPicker,
	Slider,
	Stepper,
	Check,
	Dropdown,
	Text
}

/// <summary>A row of the garden dialog, described without any UI toolkit so its rules can be tested.</summary>
public sealed class PlantsRow
{
	public PlantsOption Option;

	public PlantsControl Control;

	public string Label;

	public string Tip;

	public double Min;

	public double Max;

	public double Step;

	public int Decimals;

	/// <summary>Dropdown items: stored value and displayed label in the current language.</summary>
	public List<KeyValuePair<string, string>> Items = new List<KeyValuePair<string, string>>();

	public bool Common => Option.Common;
}

public static class PlantsForm
{
	public static string ChoiceKey(string path, string value)
	{
		return "plants.choice." + path + "." + value;
	}

	public static double StepFor(PlantsOption o)
	{
		double r = o.Max - o.Min;
		if (o.Type == PlantsOptionType.Integer)
		{
			return 1;
		}
		if (r <= 2.01)
		{
			return 0.05;
		}
		if (r <= 25)
		{
			return 0.1;
		}
		if (r <= 200)
		{
			return 0.5;
		}
		return 1;
	}

	private static string TextOf(string key, bool french)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		string v;
		if (french && fr.TryGetValue(key, out v) && v.Length > 0)
		{
			return v;
		}
		return en.TryGetValue(key, out v) ? v : key;
	}

	public static PlantsRow Row(PlantsOption o, bool french)
	{
		PlantsRow r = new PlantsRow();
		r.Option = o;
		PlantsSettingsCatalog.Entry e = PlantsSettingsCatalog.Find(o.Path);
		r.Label = french ? e.LabelFr : e.LabelEn;
		r.Tip = french ? e.TipFr : e.TipEn;
		r.Min = o.Min;
		r.Max = o.Max;
		r.Step = StepFor(o);
		r.Decimals = o.Type == PlantsOptionType.Integer ? 0 : (r.Step < 0.1 ? 2 : (r.Step < 1 ? 1 : 0));
		switch (o.Type)
		{
			case PlantsOptionType.Bool:
				r.Control = PlantsControl.Check;
				break;
			case PlantsOptionType.Choice:
				r.Control = PlantsControl.Dropdown;
				foreach (string c in o.Choices)
				{
					string label;
					if (o.Path == "Site.Region" && c != "auto")
					{
						label = c + " - " + PlantRegions.Name(c, french);
					}
					else
					{
						label = TextOf(ChoiceKey(o.Path, c), french);
					}
					r.Items.Add(new KeyValuePair<string, string>(c, label));
				}
				break;
			case PlantsOptionType.Integer:
				r.Control = PlantsControl.Stepper;
				break;
			case PlantsOptionType.Number:
				r.Control = (o.Max - o.Min) <= 1000 ? PlantsControl.Slider : PlantsControl.Stepper;
				break;
			default:
				r.Control = o.Path == "Plants.List" ? PlantsControl.PlantPicker : PlantsControl.Text;
				break;
		}
		return r;
	}

	/// <summary>Rows of a page: the common ones always, the others only through "More settings" and filtered by the search text.</summary>
	public static List<PlantsRow> Rows(PlantsPage page, bool french, bool commonOnly, string query = null)
	{
		IEnumerable<PlantsOption> opts = PlantsSettings.Options.Where((PlantsOption o) => o.Page == page);
		if (commonOnly)
		{
			opts = opts.Where((PlantsOption o) => o.Common);
		}
		else
		{
			opts = opts.Where((PlantsOption o) => !o.Common);
			if (!string.IsNullOrWhiteSpace(query))
			{
				HashSet<string> hits = new HashSet<string>(PlantsSettingsCatalog.Search(query).Select((PlantsSettingsCatalog.Entry h) => h.Path), StringComparer.OrdinalIgnoreCase);
				opts = opts.Where((PlantsOption o) => hits.Contains(o.Path));
			}
		}
		return opts.Select((PlantsOption o) => Row(o, french)).ToList();
	}

	/// <summary>Plant list entries for the picker: display name in the language, the Latin name, and a suitability mark for the site when known.</summary>
	public static List<KeyValuePair<PlantSpecies, string>> PlantItems(string query, PlantFilter filter, SiteBrief site, bool french, int max)
	{
		List<PlantSpecies> pool = filter == null ? PlantLibrary.Search(query).ToList() : PlantLibrary.Search(query, filter.Apply(PlantLibrary.All));
		if (site != null && string.IsNullOrWhiteSpace(query))
		{
			Dictionary<string, PlantFit> fits = new Dictionary<string, PlantFit>(StringComparer.Ordinal);
			foreach (PlantSpecies s in pool.Take(5000))
			{
				fits[s.Id] = PlantAdvisor.Rate(s, site);
			}
			pool = pool.OrderBy((PlantSpecies s) => fits[s.Id].Excluded ? 1 : 0).ThenByDescending((PlantSpecies s) => fits[s.Id].Rank).ThenBy((PlantSpecies s) => s.Id, StringComparer.Ordinal).ToList();
		}
		return pool.Take(Math.Max(1, max)).Select((PlantSpecies s) => new KeyValuePair<PlantSpecies, string>(s, s.Name(french) + " \u2014 " + s.Latin)).ToList();
	}
}

/// <summary>Sizes of the garden dialog, clamped to the screen so it fits a 1366x768 laptop at 150 percent scaling.</summary>
public static class PlantsDialogLayout
{
	public const int MinWidth = 560;

	public const int MinHeight = 420;

	public const int DefaultWidth = 900;

	public const int DefaultHeight = 720;

	public static WindowPlacement.Rect Compute(double screenWidthPx, double screenHeightPx, double scale)
	{
		double s = scale <= 0 ? 1.0 : scale;
		double w = screenWidthPx / s;
		double h = screenHeightPx / s;
		return WindowPlacement.Compute(null, 0, 0, w, h, MinWidth, MinHeight, DefaultWidth, DefaultHeight);
	}
}

/// <summary>Text shown for plants and plans, built from the language tables so the French and English dialogs agree.</summary>
public static class PlantsText
{
	public static string T(string key)
	{
		return Localization.T(key);
	}

	public static string F(string key, params object[] args)
	{
		string[] a = args.Select((object o) => o is double ? ((double)o).ToString("0.##", CultureInfo.InvariantCulture) : Convert.ToString(o, CultureInfo.InvariantCulture)).ToArray();
		return string.Format(CultureInfo.InvariantCulture, Localization.T(key), a.Cast<object>().ToArray());
	}

	public static string MonthName(int month1to12)
	{
		return T("plants.month." + month1to12.ToString(CultureInfo.InvariantCulture));
	}

	public static string FormName(PlantForm f)
	{
		return T("plants.form." + f.ToString().ToLowerInvariant());
	}

	public static string ClassName(FitClass c)
	{
		return T("plants.class." + c.ToString().ToLowerInvariant());
	}

	public static string ConfidenceName(Confidence c)
	{
		return T("plants.confidence." + c.ToString().ToLowerInvariant());
	}

	public static string StatusName(NativeStatus s)
	{
		return T("plants.status." + s.ToString().ToLowerInvariant());
	}

	/// <summary>One-line description of a plant: form, adult height range, hardiness and light.</summary>
	public static string PlantInfo(PlantSpecies s)
	{
		double lo;
		double hi;
		PlantTraits.HeightRange(s, out lo, out hi);
		return F("plants.info.line", FormName(s.Form), Math.Round(lo, 2), Math.Round(hi, 1), s.ZoneMin, s.ZoneMax, LightText(s.Sun), WaterText(s.Water));
	}

	public static string LightText(SunNeed s)
	{
		List<string> parts = new List<string>();
		if ((s & SunNeed.Full) != 0)
		{
			parts.Add(T("plants.light.full"));
		}
		if ((s & SunNeed.Part) != 0)
		{
			parts.Add(T("plants.light.part"));
		}
		if ((s & SunNeed.Shade) != 0)
		{
			parts.Add(T("plants.light.shade"));
		}
		return string.Join(" / ", parts);
	}

	public static string WaterText(WaterNeed w)
	{
		return T("plants.water." + w.ToString().ToLowerInvariant());
	}

	/// <summary>The reasons behind a rating, one per line, in the current language.</summary>
	public static List<string> FitLines(PlantFit f)
	{
		List<string> lines = new List<string>();
		foreach (FitNote n in f.Notes)
		{
			object[] args = n.Args.Select((object a) => a is string && ((string)a).StartsWith("plants.", StringComparison.Ordinal) ? (object)T((string)a) : a).ToArray();
			if (n.Key == "plants.fit.light" && args.Length == 2)
			{
				args[1] = string.Join(" / ", Convert.ToString(n.Args[1], CultureInfo.InvariantCulture).Split(',').Select((string k) => T(k)));
			}
			lines.Add(F(n.Key, args));
		}
		return lines;
	}

	/// <summary>Month by month calendar table: month name, then the tasks of the month as text.</summary>
	public static List<string[]> CalendarRows(IEnumerable<ScheduleItem> items)
	{
		List<ScheduleItem> list = items.ToList();
		List<string[]> rows = new List<string[]>();
		for (int m = 1; m <= 12; m++)
		{
			List<ScheduleItem> inMonth = GardenSchedule.InMonth(list, m);
			string text = string.Join("; ", inMonth.GroupBy((ScheduleItem i) => i.Kind).OrderBy((IGrouping<TaskKind, ScheduleItem> g) => (int)g.Key).Select((IGrouping<TaskKind, ScheduleItem> g) => GardenSchedule.TaskName(g.Key) + " (" + g.Select((ScheduleItem i) => i.SpeciesId).Distinct().Count().ToString(CultureInfo.InvariantCulture) + ")"));
			rows.Add(new string[] { MonthName(m), text });
		}
		return rows;
	}
}
