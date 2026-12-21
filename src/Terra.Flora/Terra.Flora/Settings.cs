using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.Flora;

public enum OptionType
{
	Number,
	Integer,
	Bool,
	Choice,
	Text
}

/// <summary>Where an option shows in the tree/lawn dialogs.</summary>
public enum OptionGroup
{
	TreeBasic,
	TreeAdvanced,
	LawnBasic,
	LawnCare,
	LawnAdvanced
}

/// <summary>One adjustable setting of the module.</summary>
public sealed class FloraOption
{
	public string Path;

	public OptionType Type;

	public OptionGroup Group;

	public double Min;

	public double Max;

	public string Default;

	public string[] Choices;

	/// <summary>True for the few settings a beginner needs; the rest sit under "More settings".</summary>
	public bool Common;

	public string Unit = "";
}

/// <summary>All tree and lawn settings with their ranges, defaults and validation.</summary>
public sealed class FloraSettings
{
	public static readonly string[] Seasons = new string[] { "auto", "spring", "summer", "autumn", "winter" };

	public static readonly string[] Lods = new string[] { "high", "medium", "low", "proxy" };

	public static readonly string[] Patterns = new string[] { "random", "row", "grid" };

	public static readonly string[] IrrigationChoices = new string[] { "none", "hose", "sprinkler", "drip", "smart" };

	public static readonly IReadOnlyList<FloraOption> Options = Build();

	private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

	private static List<FloraOption> Build()
	{
		List<FloraOption> o = new List<FloraOption>();
		Action<string, OptionType, OptionGroup, double, double, string, bool, string, string[]> add = delegate(string path, OptionType t, OptionGroup g, double min, double max, string def, bool common, string unit, string[] choices)
		{
			FloraOption x = new FloraOption();
			x.Path = path;
			x.Type = t;
			x.Group = g;
			x.Min = min;
			x.Max = max;
			x.Default = def;
			x.Common = common;
			x.Unit = unit;
			x.Choices = choices;
			o.Add(x);
		};
		add("Tree.Species", OptionType.Choice, OptionGroup.TreeBasic, 0, 0, "quercus-robur", true, "", SpeciesLibrary.All.Select((TreeSpecies s) => s.Id).ToArray());
		add("Tree.Height", OptionType.Number, OptionGroup.TreeBasic, 0.5, 120, "10", true, "m", null);
		add("Tree.Season", OptionType.Choice, OptionGroup.TreeBasic, 0, 0, "auto", true, "", Seasons);
		add("Tree.Detail", OptionType.Choice, OptionGroup.TreeBasic, 0, 0, "medium", true, "", Lods);
		add("Tree.Count", OptionType.Integer, OptionGroup.TreeBasic, 1, 5000, "1", true, "", null);
		add("Tree.Pattern", OptionType.Choice, OptionGroup.TreeBasic, 0, 0, "random", false, "", Patterns);
		add("Tree.Spacing", OptionType.Number, OptionGroup.TreeAdvanced, 0.5, 1000, "8", false, "m", null);
		add("Tree.MinSpacingFactor", OptionType.Number, OptionGroup.TreeAdvanced, 0, 1.5, "0.5", false, "", null);
		add("Tree.Variants", OptionType.Integer, OptionGroup.TreeAdvanced, 1, 16, "4", false, "", null);
		add("Tree.HeightTolerance", OptionType.Number, OptionGroup.TreeAdvanced, 0.5, 40, "5", false, "%", null);
		add("Tree.CrownScale", OptionType.Number, OptionGroup.TreeAdvanced, 0.5, 1.5, "1", false, "", null);
		add("Tree.Vigour", OptionType.Number, OptionGroup.TreeAdvanced, 0.3, 1, "1", false, "", null);
		add("Tree.MaxTriangles", OptionType.Integer, OptionGroup.TreeAdvanced, 0, 400000, "0", false, "", null);
		add("Tree.MaxInstances", OptionType.Integer, OptionGroup.TreeAdvanced, 10, 100000, "5000", false, "", null);
		add("Tree.Date", OptionType.Text, OptionGroup.TreeAdvanced, 0, 0, "", false, "", null);
		add("Tree.Latitude", OptionType.Number, OptionGroup.TreeAdvanced, -90, 90, "", false, "deg", null);
		add("Tree.ClimateCheck", OptionType.Bool, OptionGroup.TreeAdvanced, 0, 0, "true", false, "", null);
		add("Lawn.Mix", OptionType.Text, OptionGroup.LawnBasic, 0, 0, "", true, "", null);
		add("Lawn.MowHeight", OptionType.Number, OptionGroup.LawnCare, 10, 150, "40", true, "mm", null);
		add("Lawn.Irrigation", OptionType.Choice, OptionGroup.LawnCare, 0, 0, "none", true, "", IrrigationChoices);
		add("Lawn.IrrigationTarget", OptionType.Number, OptionGroup.LawnCare, 0, 1, "0.8", false, "", null);
		add("Lawn.StripeStrength", OptionType.Number, OptionGroup.LawnCare, 0, 1, "0.5", true, "", null);
		add("Lawn.StripeAngle", OptionType.Number, OptionGroup.LawnCare, 0, 180, "0", false, "deg", null);
		add("Lawn.StripeWidth", OptionType.Number, OptionGroup.LawnCare, 0.1, 5, "1", false, "m", null);
		add("Lawn.Detail", OptionType.Choice, OptionGroup.LawnBasic, 0, 0, "normal", true, "", new string[] { "coarse", "normal", "fine" });
		add("Lawn.MaxEdge", OptionType.Number, OptionGroup.LawnAdvanced, 0.05, 20, "1", false, "m", null);
		add("Lawn.MaxTriangles", OptionType.Integer, OptionGroup.LawnAdvanced, 1000, 500000, "150000", false, "", null);
		add("Lawn.Lift", OptionType.Number, OptionGroup.LawnAdvanced, 0, 0.2, "0.01", false, "m", null);
		add("Lawn.Blades", OptionType.Bool, OptionGroup.LawnAdvanced, 0, 0, "false", false, "", null);
		add("Lawn.BladesDensity", OptionType.Number, OptionGroup.LawnAdvanced, 0, 400, "30", false, "/m2", null);
		add("Lawn.MaxBlades", OptionType.Integer, OptionGroup.LawnAdvanced, 0, 100000, "20000", false, "", null);
		add("Lawn.SteepDegrees", OptionType.Number, OptionGroup.LawnAdvanced, 10, 60, "30", false, "deg", null);
		add("Lawn.ClimateZone", OptionType.Text, OptionGroup.LawnAdvanced, 0, 0, "", false, "", null);
		return o;
	}

	public static FloraOption Find(string path)
	{
		return Options.FirstOrDefault((FloraOption x) => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
	}

	public FloraSettings()
	{
		foreach (FloraOption x in Options)
		{
			_values[x.Path] = x.Default;
		}
	}

	public string Get(string path)
	{
		FloraOption o = Find(path) ?? throw new KeyNotFoundException("unknown setting " + path);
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

	/// <summary>Sets a value given as text (invariant culture). Throws a TerraException (E1388 / E1380 / E1383) when it is out of range or not valid.</summary>
	public void Set(string path, string value)
	{
		FloraOption o = Find(path) ?? throw new KeyNotFoundException("unknown setting " + path);
		string v = (value ?? "").Trim();
		switch (o.Type)
		{
			case OptionType.Number:
			case OptionType.Integer:
				{
					if (v.Length == 0 && o.Default.Length == 0)
					{
						_values[o.Path] = "";
						return;
					}
					double d;
					if (!FM.TryParseInv(v, out d) || !FM.Finite(d) || d < o.Min || d > o.Max || (o.Type == OptionType.Integer && Math.Abs(d - Math.Round(d)) > 1e-9))
					{
						throw FloraErrors.Of(FloraMessages.BadSetting(o.Path, FM.TryParseInv(v, out d) ? d : double.NaN, o.Min, o.Max));
					}
					_values[o.Path] = (o.Type == OptionType.Integer) ? Math.Round(d).ToString("0", CultureInfo.InvariantCulture) : FM.Inv(d);
					return;
				}
			case OptionType.Bool:
				if (!string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) && !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase))
				{
					throw FloraErrors.Of(FloraMessages.BadSetting(o.Path, double.NaN, 0, 1));
				}
				_values[o.Path] = v.ToLowerInvariant();
				return;
			case OptionType.Choice:
				{
					string hit = o.Choices.FirstOrDefault((string c) => string.Equals(c, v, StringComparison.OrdinalIgnoreCase));
					if (hit == null)
					{
						if (o.Path == "Tree.Species")
						{
							throw FloraErrors.Of(FloraMessages.UnknownSpecies(v));
						}
						throw FloraErrors.Of(FloraMessages.BadSetting(o.Path, double.NaN, 0, o.Choices.Length - 1));
					}
					_values[o.Path] = hit;
					return;
				}
			default:
				if (o.Path == "Lawn.Mix" && v.Length > 0)
				{
					string why = LawnMix.FromText(v).Validate();
					if (why != null)
					{
						throw FloraErrors.Of(FloraMessages.BadMix(why));
					}
				}
				if (o.Path == "Tree.Date" && v.Length > 0)
				{
					DateTime dt;
					if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
					{
						throw FloraErrors.Of(FloraMessages.BadSetting(o.Path, double.NaN, 0, 0));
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
				foreach (FloraOption o in Options.OrderBy((FloraOption x) => x.Path, StringComparer.Ordinal))
				{
					w.WriteString(o.Path, _values[o.Path]);
				}
				w.WriteEndObject();
			}
			return Encoding.UTF8.GetString(ms.ToArray());
		}
	}

	public static FloraSettings FromJson(string json)
	{
		FloraSettings s = new FloraSettings();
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

	// ---- derived objects

	public TreeLod Lod
	{
		get
		{
			switch (Get("Tree.Detail"))
			{
				case "high":
					return TreeLod.High;
				case "low":
					return TreeLod.Low;
				case "proxy":
					return TreeLod.Proxy;
				default:
					return TreeLod.Medium;
			}
		}
	}

	public IrrigationSystem Irrigation
	{
		get
		{
			switch (Get("Lawn.Irrigation"))
			{
				case "hose":
					return IrrigationSystem.Hose;
				case "sprinkler":
					return IrrigationSystem.Sprinkler;
				case "drip":
					return IrrigationSystem.Drip;
				case "smart":
					return IrrigationSystem.Smart;
				default:
					return IrrigationSystem.None;
			}
		}
	}

	/// <summary>Lawn mesh edge length in metres for the simple detail setting (coarse 2 m, normal 1 m, fine 0.4 m) unless MaxEdge was changed from its default.</summary>
	public double LawnEdge
	{
		get
		{
			double edge = Num("Lawn.MaxEdge");
			if (Math.Abs(edge - 1.0) > 1e-12)
			{
				return edge;
			}
			switch (Get("Lawn.Detail"))
			{
				case "coarse":
					return 2.0;
				case "fine":
					return 0.4;
				default:
					return 1.0;
			}
		}
	}

	/// <summary>Date to draw the season for: the explicit date, else the representative date of the chosen season at the latitude, else the supplied fallback.</summary>
	public DateTime SeasonDate(double latitude, DateTime fallback)
	{
		string d = Get("Tree.Date");
		if (d.Length > 0)
		{
			return DateTime.ParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture);
		}
		string s = Get("Tree.Season");
		if (s == "auto")
		{
			return fallback;
		}
		Season se = (Season)Enum.Parse(typeof(Season), char.ToUpperInvariant(s[0]) + s.Substring(1));
		return Terra.Flora.Seasons.RepresentativeDate(se, latitude, fallback.Year);
	}

	public BlockSettings ToBlockSettings(double latitude, DateTime fallbackDate)
	{
		BlockSettings b = new BlockSettings();
		b.Variants = Int("Tree.Variants");
		b.HeightTolerancePercent = Num("Tree.HeightTolerance");
		b.Lod = Lod;
		b.Date = SeasonDate(latitude, fallbackDate);
		b.Latitude = latitude;
		b.CrownScale = Num("Tree.CrownScale");
		b.Vigour = Num("Tree.Vigour");
		b.MaxInstances = Int("Tree.MaxInstances");
		b.MaxTriangles = Int("Tree.MaxTriangles");
		return b;
	}

	public LawnSpec ToLawnSpec(double latitude, DateTime fallbackDate, IEnumerable<Vec2> outline, IEnumerable<IEnumerable<Vec2>> holes, Func<double, double, double> ground, double longitude = double.NaN)
	{
		LawnSpec l = ToLawnSpec(latitude, fallbackDate, longitude);
		l.Outer = outline.ToList();
		l.Holes = holes.Select((IEnumerable<Vec2> h) => h.ToList()).ToList();
		l.Ground = ground;
		return l;
	}

	/// <summary>
	/// The lawn of these settings at a place. The climate zone is the setting Lawn.ClimateZone, else the class of the place from the world map (latitude and longitude); with neither the zone stays unknown, and
	/// building the lawn asks for one (E1211): the latitude alone never gives a climate (fix round Q).
	/// </summary>
	public LawnSpec ToLawnSpec(double latitude, DateTime fallbackDate, double longitude = double.NaN)
	{
		LawnSpec l = new LawnSpec();
		string zone = Get("Lawn.ClimateZone");
		l.Zone = zone;
		l.Latitude = latitude;
		l.Longitude = longitude;
		l.Date = SeasonDate(latitude, fallbackDate);
		string mix = Get("Lawn.Mix");
		l.Mix = mix.Length == 0 ? LawnMix.DefaultFor(FloraSite.Zone(zone, latitude, longitude)) : LawnMix.FromText(mix);
		l.Care.MowHeightMm = Num("Lawn.MowHeight");
		l.Care.Irrigation = Irrigation;
		l.Care.IrrigationTarget = Num("Lawn.IrrigationTarget");
		l.StripeStrength = Num("Lawn.StripeStrength");
		l.StripeAngleDeg = Num("Lawn.StripeAngle");
		l.StripeWidth = Num("Lawn.StripeWidth");
		l.MaxEdge = LawnEdge;
		l.MaxTriangles = Int("Lawn.MaxTriangles");
		l.Lift = Num("Lawn.Lift");
		l.TuftsPerArea = Bool("Lawn.Blades") ? Num("Lawn.BladesDensity") : 0.0;
		l.MaxTufts = Int("Lawn.MaxBlades");
		l.SteepDegrees = Num("Lawn.SteepDegrees");
		return l;
	}
}

/// <summary>Searchable settings catalogue (EN/FR labels, tips and keywords) for the flora settings; mirrors the shape of the main SettingsCatalog.json.</summary>
public static class FloraSettingsCatalog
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
			if (FloraSettings.Find(e.Path) == null)
			{
				m.Add("orphan:" + e.Path);
			}
		}
		foreach (FloraOption o in FloraSettings.Options)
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
		using (Stream st = typeof(FloraSettingsCatalog).Assembly.GetManifestResourceStream("Terra.Flora.SettingsCatalog.json"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Flora.SettingsCatalog.json");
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
