using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Style;

public sealed class StylePreset
{
	public sealed record ImportResult(StylePreset Preset, IReadOnlyList<string> UnknownMembers)
	{
		public Msg? Warning
		{
			get
			{
				if (UnknownMembers.Count != 0)
				{
					return StyleMessages.W701(string.Join(", ", UnknownMembers));
				}
				return null;
			}
		}
	}

	public const string FormatId = "terra-style-preset";

	public const int SchemaVersion = 1;

	public const int MaxBytes = 131072;

	public const string Extension = ".terrastyle";

	internal static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		Converters = { (JsonConverter)new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		NumberHandling = JsonNumberHandling.Strict,
		MaxDepth = 16
	};

	private static readonly string[] CvdNames = new string[6] { "off", "protanopia", "deuteranopia", "tritanopia", "achromatopsia", "grayscale" };

	private static readonly Dictionary<string, string[]?> Known = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["format"] = null,
		["schema"] = null,
		["name"] = null,
		["description"] = null,
		["author"] = null,
		["colorMode"] = null,
		["style"] = new string[21]
		{
			"ramp", "bandInterval", "sunAzimuth", "sunAltitude", "hillshadeStrength", "slopeThresholds", "slopeUnit", "slopeThresholdsPercent", "slopeRampJson", "hillshadeMulti",
			"bakeTexture", "colorVisionApplyToModel", "materials", "materialsJson", "layersJson", "contourInterval", "indexInterval", "colorVision", "water", "customRampJson",
			"masks"
		},
		["ramp"] = new string[5] { "schema", "name", "interpolation", "mode", "stops" },
		["derived"] = new string[8] { "contours", "labels", "spot", "grid", "curvature", "footprints", "underBuilding", "sections" }
	};

	public string Format { get; set; } = "terra-style-preset";


	public int Schema { get; set; } = 1;


	public string Name { get; set; } = "Preset";


	public string Description { get; set; } = "";


	public string Author { get; set; } = "";


	public string ColorMode { get; set; } = "HypsoHillshade";


	public StyleOptions Style { get; set; } = new StyleOptions();


	public RampDefinition? Ramp { get; set; }

	public DerivedOptions Derived { get; set; } = new DerivedOptions();


	public string ToJson()
	{
		StylePreset? stylePreset = JsonSerializer.Deserialize<StylePreset>(JsonSerializer.Serialize(this, Opts), Opts);
		stylePreset.Derived.Footprints = new List<string>();
		stylePreset.Derived.Sections = new List<SectionSpec>();
		stylePreset.Style.CustomRampJson = null;
		return JsonSerializer.Serialize(stylePreset, Opts);
	}

	public static StylePreset FromJob(Job job, string name, string description = "", string author = "")
	{
		StylePreset stylePreset = new StylePreset
		{
			Name = name,
			Description = description,
			Author = author,
			ColorMode = job.ColorMode
		};
		stylePreset.Style = JsonSerializer.Deserialize<StyleOptions>(JsonSerializer.Serialize(job.Style, Opts), Opts);
		stylePreset.Derived = JsonSerializer.Deserialize<DerivedOptions>(JsonSerializer.Serialize(job.Derived, Opts), Opts);
		stylePreset.Derived.Sections = new List<SectionSpec>();
		if (!string.IsNullOrEmpty(job.Style.CustomRampJson))
		{
			stylePreset.Ramp = RampDefinition.FromJson(job.Style.CustomRampJson);
		}
		stylePreset.Style.CustomRampJson = null;
		return stylePreset;
	}

	public void ApplyTo(Job job)
	{
		List<string> list = Validate();
		if (list.Count > 0)
		{
			throw new TerraException(StyleMessages.E702(string.Join("; ", list)));
		}
		List<string> footprints = job.Derived.Footprints;
		List<SectionSpec> sections = job.Derived.Sections;
		job.Style = JsonSerializer.Deserialize<StyleOptions>(JsonSerializer.Serialize(Style, Opts), Opts);
		job.Derived = JsonSerializer.Deserialize<DerivedOptions>(JsonSerializer.Serialize(Derived, Opts), Opts);
		job.Derived.Footprints = footprints;
		job.Derived.Sections = sections;
		job.ColorMode = ColorMode;
		job.Style.CustomRampJson = Ramp?.ToJson();
	}

	public List<string> Validate()
	{
		List<string> e = new List<string>();
		if (Format != "terra-style-preset")
		{
			e.Add($"format is '{Format}', expected '{"terra-style-preset"}'");
		}
		if (Schema < 1)
		{
			e.Add("schema must be 1 or more");
		}
		if (Schema > 1)
		{
			e.Add($"schema {Schema} is newer than this version understands ({1})");
		}
		Text("name", Name, 1, 80, e);
		Text("description", Description, 0, 500, e);
		Text("author", Author, 0, 80, e);
		if (!Enum.TryParse<ColorMode>(ColorMode, ignoreCase: true, out var result) || !Compat.EnumIsDefined(result) || int.TryParse(ColorMode, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var _))
		{
			e.Add("colorMode '" + ColorMode + "' is not a colour mode");
		}
		if (Style == null || Derived == null)
		{
			e.Add("style and derived sections are required");
			return e;
		}
		StyleOptions style = Style;
		Text("style.ramp", style.Ramp, 1, 80, e);
		if (Ramp != null)
		{
			RampValidation rampValidation = Ramp.Validate();
			e.AddRange(rampValidation.Errors.Select((string x) => "ramp: " + x));
		}
		else if (style.Ramp != null && !RampLibrary.Names.Concat(new string[6] { "soft", "hypsometric-soft", "reference", "classic", "grey", "colour-blind-safe" }).Contains<string>(style.Ramp, StringComparer.OrdinalIgnoreCase))
		{
			e.Add("style.ramp '" + style.Ramp + "' is not a preset name and no custom ramp is given");
		}
		Range("style.bandInterval", style.BandInterval, 0.0, 1000000.0);
		if (style.BandInterval != 0.0 && style.BandInterval < 0.001)
		{
			e.Add("style.bandInterval must be 0 (off) or at least 0.001");
		}
		Range("style.sunAzimuth", style.SunAzimuth, 0.0, 360.0);
		Range("style.sunAltitude", style.SunAltitude, 5.0, 90.0);
		Range("style.hillshadeStrength", style.HillshadeStrength, 0.0, 1.0);
		if (style.SlopeThresholds == null || style.SlopeThresholds.Length > 12)
		{
			e.Add("style.slopeThresholds needs 0 to 12 values");
		}
		else
		{
			double[] slopeThresholds = style.SlopeThresholds;
			foreach (double v2 in slopeThresholds)
			{
				Range("style.slopeThresholds[]", v2, 0.0, 90.0);
			}
		}
		if (!Compat.EnumIsDefined(style.SlopeUnit))
		{
			e.Add("style.slopeUnit is unknown");
		}
		if (style.SlopeThresholdsPercent == null || style.SlopeThresholdsPercent.Length > 12)
		{
			e.Add("style.slopeThresholdsPercent needs 0 to 12 values");
		}
		else
		{
			double[] slopeThresholds = style.SlopeThresholdsPercent;
			foreach (double v3 in slopeThresholds)
			{
				Range("style.slopeThresholdsPercent[]", v3, 0.0, 100000.0);
			}
		}
		if (!string.IsNullOrWhiteSpace(style.SlopeRampJson))
		{
			try
			{
				RampDefinition.FromJson(style.SlopeRampJson);
			}
			catch (TerraException ex)
			{
				e.Add("style.slopeRampJson: " + ex.Msg.Evidence);
			}
		}
		Text("style.materials", style.Materials, 1, 80, e);
		if (!string.IsNullOrWhiteSpace(style.MaterialsJson))
		{
			try
			{
				MaterialScheme.FromJson(style.MaterialsJson);
			}
			catch (TerraException ex2)
			{
				e.Add("style.materialsJson: " + ex2.Msg.Evidence);
			}
		}
		if (!string.IsNullOrWhiteSpace(style.LayersJson))
		{
			try
			{
				LayerTree.FromJson(style.LayersJson);
			}
			catch (TerraException ex3)
			{
				e.Add("style.layersJson: " + ex3.Msg.Evidence);
			}
		}
		Range("style.contourInterval", style.ContourInterval, 0.0, 100.0);
		if (style.ContourInterval != 0.0 && style.ContourInterval < 0.01)
		{
			e.Add("style.contourInterval must be 0 (off) or 0.01 to 100 m");
		}
		if (style.IndexInterval != 0 && (style.IndexInterval < 2 || style.IndexInterval > 20))
		{
			e.Add("style.indexInterval must be 0 (off) or 2 to 20");
		}
		if (!CvdNames.Contains((style.ColorVision ?? "").ToLowerInvariant()))
		{
			e.Add("style.colorVision '" + style.ColorVision + "' is not one of " + string.Join(", ", CvdNames));
		}
		WaterStyleOptions water = style.Water;
		if (water == null)
		{
			e.Add("style.water is required");
		}
		else
		{
			if (!Compat.EnumIsDefined(water.Source))
			{
				e.Add("style.water.source is unknown");
			}
			if (!RampDefinition.TryParseColor(water.Color, out var _))
			{
				e.Add("style.water.color '" + water.Color + "' is not #RRGGBB");
			}
			Text("style.water.materialName", water.MaterialName, 1, 80, e);
			Range("style.water.transparency", water.Transparency, 0.0, 1.0);
			Range("style.water.shine", water.Shine, 0.0, 1.0);
			Range("style.water.opacity", water.Opacity, 0.0, 1.0);
			Range("style.water.shadeStrength", water.ShadeStrength, 0.0, 1.0);
			Range("style.water.level", water.Level, -1000.0, 10000.0);
			Range("style.water.tolerance", water.Tolerance, 0.0, 100.0);
			Range("style.water.minArea", water.MinArea, 0.0, 1000000000.0);
		}
		DerivedOptions derived = Derived;
		if (derived.UnderBuilding == null)
		{
			e.Add("derived.underBuilding is required");
			return e;
		}
		if (derived.Contours == null || derived.Labels == null || derived.Spot == null || derived.Grid == null || derived.Curvature == null)
		{
			e.Add("derived sections are incomplete");
			return e;
		}
		if (derived.Contours.Start.HasValue)
		{
			Range("derived.contours.start", derived.Contours.Start.Value, -1000.0, 10000.0);
		}
		if (!Compat.EnumIsDefined(derived.Contours.Smoothing) || !Compat.EnumIsDefined(derived.Contours.SmoothingMethod))
		{
			e.Add("derived.contours smoothing is unknown");
		}
		Range("derived.labels.spacing", derived.Labels.Spacing, 10.0, 1000.0);
		Range("derived.labels.textHeight", derived.Labels.TextHeight, 0.001, 1000.0);
		Range("derived.labels.decimals", derived.Labels.Decimals, -1.0, 6.0);
		Range("derived.labels.maxBendDegrees", derived.Labels.MaxBendDegrees, 0.0, 180.0);
		Range("derived.labels.clearance", derived.Labels.Clearance, 0.0, 10.0);
		if (!Compat.EnumIsDefined(derived.Labels.Orientation))
		{
			e.Add("derived.labels.orientation is unknown");
		}
		Range("derived.spot.minPeakProminence", derived.Spot.MinPeakProminence, 0.0, 10000.0);
		Range("derived.spot.minPitProminence", derived.Spot.MinPitProminence, 0.0, 10000.0);
		Range("derived.spot.minSeparation", derived.Spot.MinSeparation, 0.0, 1000000.0);
		Range("derived.spot.maxPerKind", derived.Spot.MaxPerKind, 0.0, 100000.0);
		Range("derived.spot.decimals", derived.Spot.Decimals, 0.0, 6.0);
		if (derived.Spot.UserPointsXY != null && (derived.Spot.UserPointsXY.Length > 20000 || derived.Spot.UserPointsXY.Length % 2 != 0 || derived.Spot.UserPointsXY.Any((double v) => !Compat.IsFinite(v))))
		{
			e.Add("derived.spot.userPointsXY must be at most 10000 finite x,y pairs");
		}
		Range("derived.grid.interval", derived.Grid.Interval, 0.0, 1000000.0);
		Range("derived.grid.targetLines", derived.Grid.TargetLines, 1.0, 100.0);
		Range("derived.grid.tickFraction", derived.Grid.TickFraction, 0.001, 1.0);
		if (!Compat.EnumIsDefined(derived.Grid.LabelStyle))
		{
			e.Add("derived.grid.labelStyle is unknown");
		}
		if (!Compat.EnumIsDefined(derived.Curvature.Kind) || !Compat.EnumIsDefined(derived.Curvature.Method))
		{
			e.Add("derived.curvature kind/method is unknown");
		}
		Range("derived.curvature.clipPercentile", derived.Curvature.ClipPercentile, 50.0, 100.0);
		return e;
		void Range(string what, double v, double lo, double hi)
		{
			if (!Compat.IsFinite(v) || v < lo || v > hi)
			{
				e.Add(System.FormattableString.Invariant($"{what} = {v:G6} is outside {lo:G6} to {hi:G6}"));
			}
		}
	}

	private static void Text(string what, string? v, int min, int max, List<string> e)
	{
		if (v == null)
		{
			e.Add(what + " is missing");
			return;
		}
		if (v.Length < min || v.Length > max)
		{
			e.Add($"{what} must be {min} to {max} characters");
		}
		if (v.Any((char c) => char.IsControl(c)))
		{
			e.Add(what + " contains control characters");
		}
	}

	public static ImportResult Import(string json)
	{
		if (json == null || Encoding.UTF8.GetByteCount(json) > 131072)
		{
			throw new TerraException(StyleMessages.E702($"larger than {128} KB"));
		}
		List<string> list = new List<string>();
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
			{
				MaxDepth = 16,
				CommentHandling = JsonCommentHandling.Disallow
			});
			JsonElement value = jsonDocument.RootElement;
			if (value.ValueKind != JsonValueKind.Object)
			{
				throw new TerraException(StyleMessages.E702("the file is not a JSON object"));
			}
			string[] array = new string[3] { "format", "schema", "name" };
			foreach (string text in array)
			{
				if (!jsonDocument.RootElement.TryGetProperty(text, out value))
				{
					throw new TerraException(StyleMessages.E702("the member '" + text + "' is missing"));
				}
			}
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				if (!Known.TryGetValue(item.Name, out string[] value2))
				{
					list.Add(item.Name);
				}
				else
				{
					if (value2 == null || item.Value.ValueKind != JsonValueKind.Object)
					{
						continue;
					}
					foreach (JsonProperty item2 in item.Value.EnumerateObject())
					{
						if (!value2.Contains<string>(item2.Name, StringComparer.OrdinalIgnoreCase))
						{
							list.Add(item.Name + "." + item2.Name);
						}
					}
				}
			}
			StylePreset stylePreset = JsonSerializer.Deserialize<StylePreset>(json, Opts);
			if (stylePreset == null)
			{
				throw new TerraException(StyleMessages.E702("empty document"));
			}
			if (stylePreset.Style == null || stylePreset.Derived == null)
			{
				throw new TerraException(StyleMessages.E702("the style and derived sections must be objects"));
			}
			stylePreset.Style.CustomRampJson = null;
			stylePreset.Derived.Footprints = new List<string>();
			List<string> list2 = stylePreset.Validate();
			if (list2.Count > 0)
			{
				throw new TerraException(StyleMessages.E702(string.Join("; ", list2)));
			}
			return new ImportResult(stylePreset, list);
		}
		catch (JsonException ex)
		{
			throw new TerraException(StyleMessages.E702("not valid JSON: " + ex.Message));
		}
		catch (Exception ex2) when (((ex2 is NotSupportedException || ex2 is InvalidOperationException || ex2 is FormatException) ? 1 : 0) != 0)
		{
			throw new TerraException(StyleMessages.E702(ex2.Message));
		}
	}

	public void Save(string path)
	{
		List<string> list = Validate();
		if (list.Count > 0)
		{
			throw new TerraException(StyleMessages.E702(string.Join("; ", list)));
		}
		File.WriteAllText(path, ToJson(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	public static ImportResult Load(string path)
	{
		FileInfo fileInfo = new FileInfo(path);
		if (!fileInfo.Exists)
		{
			throw new TerraException(StyleMessages.E702(path + " does not exist"));
		}
		if (fileInfo.Length > 131072)
		{
			throw new TerraException(StyleMessages.E702($"larger than {128} KB"));
		}
		return Import(File.ReadAllText(path, Encoding.UTF8));
	}
}
