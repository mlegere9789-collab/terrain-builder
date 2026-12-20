using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Style;

public sealed class MaterialScheme
{
	public const int SchemaVersion = 1;

	public const int MaxJsonBytes = 65536;

	public const string MatteTerrain = "Terrain matte";

	public const string SatinBase = "Terrain base satin";

	public const string Printed = "Terrain printed";

	public const string GlassWater = "Water (glass-like)";

	public const string FilledData = "Filled data";

	public static readonly string[] PresetNames = new string[3] { "Standard", "Print", "Presentation" };

	private static readonly LayerRole[] AnalysisLayers = new LayerRole[3]
	{
		LayerRole.Water,
		LayerRole.Filled,
		LayerRole.NoSupport
	};

	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		NumberHandling = JsonNumberHandling.Strict,
		MaxDepth = 8
	};

	[JsonPropertyName("schema")]
	public int Schema { get; init; } = 1;


	[JsonPropertyName("name")]
	public string Name { get; init; } = "Standard";


	[JsonPropertyName("materials")]
	public List<MaterialSpec> Materials { get; init; } = new List<MaterialSpec>();


	[JsonPropertyName("layers")]
	public Dictionary<string, string> Layers { get; init; } = new Dictionary<string, string>();


	private static MaterialSpec Terrain => new MaterialSpec
	{
		Name = "Terrain matte",
		Description = "Matte finish for the terrain surface; the colours come from the ramp, hillshade or photo.",
		Color = "#B8B8B8",
		Shine = 0.0,
		Reflectivity = 0.0,
		UseVertexColors = true
	};

	private static MaterialSpec Satin => new MaterialSpec
	{
		Name = "Terrain base satin",
		Description = "Satin finish for the base and walls of the solid.",
		Color = "#C9C9C9",
		Shine = 0.4,
		Reflectivity = 0.05
	};

	private static MaterialSpec PrintedMat => new MaterialSpec
	{
		Name = "Terrain printed",
		Description = "Approximates a 3D-printed part (light, slightly waxy filament) to judge a model before printing; one uniform colour.",
		Color = "#E6E2D6",
		Shine = 0.15,
		Reflectivity = 0.02
	};

	public MaterialSpec? Find(string name)
	{
		string name2 = name;
		return Materials.FirstOrDefault((MaterialSpec m) => string.Equals(m.Name, name2, StringComparison.OrdinalIgnoreCase));
	}

	public MaterialSpec? For(LayerRole role)
	{
		if (!Layers.TryGetValue(role.ToString(), out string value))
		{
			return null;
		}
		return Find(value);
	}

	private static MaterialSpec Water(WaterStyleOptions? w = null)
	{
		return new MaterialSpec
		{
			Name = (w?.MaterialName ?? "Water (glass-like)"),
			Description = "Clear, glossy water.",
			Color = (w?.Color ?? "#4F86B5"),
			Transparency = (w?.Transparency ?? 0.55),
			Shine = (w?.Shine ?? 0.8),
			Reflectivity = 0.2
		};
	}

	public static MaterialScheme Preset(string name, StyleOptions? style = null)
	{
		MaterialSpec materialSpec = Water(style?.Water);
		MaterialSpec materialSpec2 = new MaterialSpec
		{
			Name = (style?.Masks.FilledMaterial ?? "Filled data"),
			Description = "Nodes that were filled, not measured.",
			Color = (style?.Masks.FilledColor ?? "#E000E0"),
			Shine = 0.0,
			UseVertexColors = false
		};
		MaterialSpec materialSpec3 = new MaterialSpec
		{
			Name = "No ground points",
			Description = "Areas without ground points in the data (terrain under buildings).",
			Color = "#C07000",
			Transparency = 0.35,
			Shine = 0.1
		};
		MaterialScheme materialScheme = new MaterialScheme
		{
			Name = Canonical(name)
		};
		string name2 = materialScheme.Name;
		if (!(name2 == "Print"))
		{
			if (name2 == "Presentation")
			{
				materialScheme.Materials.AddRange(new MaterialSpec[6]
				{
					Terrain with
					{
						Name = "Terrain satin colour",
						Description = "Satin finish keeping the terrain colours.",
						Shine = 0.3,
						Reflectivity = 0.03
					},
					Satin,
					PrintedMat,
					materialSpec,
					materialSpec2,
					materialSpec3
				});
				materialScheme.Layers[LayerRole.Terrain.ToString()] = "Terrain satin colour";
				materialScheme.Layers[LayerRole.Base.ToString()] = "Terrain base satin";
			}
			else
			{
				materialScheme.Materials.AddRange(new MaterialSpec[6] { Terrain, Satin, PrintedMat, materialSpec, materialSpec2, materialSpec3 });
				materialScheme.Layers[LayerRole.Terrain.ToString()] = "Terrain matte";
				materialScheme.Layers[LayerRole.Base.ToString()] = "Terrain base satin";
				LayerRole[] array = new LayerRole[6]
				{
					LayerRole.NurbsPatches,
					LayerRole.ControlSurface,
					LayerRole.QuadMesh,
					LayerRole.Context,
					LayerRole.Stack,
					LayerRole.CutFill
				};
				for (int i = 0; i < array.Length; i++)
				{
					LayerRole layerRole = array[i];
					materialScheme.Layers[layerRole.ToString()] = "Terrain matte";
				}
			}
		}
		else
		{
			materialScheme.Materials.AddRange(new MaterialSpec[6] { Terrain, Satin, PrintedMat, materialSpec, materialSpec2, materialSpec3 });
			LayerRole[] array = new LayerRole[8]
			{
				LayerRole.Terrain,
				LayerRole.Base,
				LayerRole.NurbsPatches,
				LayerRole.ControlSurface,
				LayerRole.QuadMesh,
				LayerRole.Context,
				LayerRole.Stack,
				LayerRole.CutFill
			};
			for (int i = 0; i < array.Length; i++)
			{
				LayerRole layerRole2 = array[i];
				materialScheme.Layers[layerRole2.ToString()] = "Terrain printed";
			}
		}
		materialScheme.Layers[LayerRole.Water.ToString()] = materialSpec.Name;
		materialScheme.Layers[LayerRole.Filled.ToString()] = materialSpec2.Name;
		materialScheme.Layers[LayerRole.NoSupport.ToString()] = materialSpec3.Name;
		return materialScheme;
	}

	private static string Canonical(string? n)
	{
		string i = n;
		return PresetNames.FirstOrDefault((string p) => string.Equals(p, i?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Standard";
	}

	public static MaterialScheme For(StyleOptions style)
	{
		if (!string.IsNullOrWhiteSpace(style.MaterialsJson))
		{
			return FromJson(style.MaterialsJson);
		}
		return Preset(style.Materials, style);
	}

	public List<string> Validate()
	{
		List<string> list = new List<string>();
		if (Schema != 1)
		{
			list.Add($"schema {Schema} is not supported (this version reads schema {1})");
		}
		if (string.IsNullOrWhiteSpace(Name) || Name.Length > 80)
		{
			list.Add("the scheme name must be 1 to 80 characters");
		}
		int i;
		if (Materials == null || Materials.Count == 0 || Materials.Count > 64)
		{
			list.Add("a scheme holds 1 to 64 materials");
		}
		else
		{
			foreach (MaterialSpec material in Materials)
			{
				if (string.IsNullOrWhiteSpace(material.Name) || material.Name.Length > 80 || material.Name.Any(char.IsControl))
				{
					list.Add("material '" + material.Name + "': the name must be 1 to 80 printable characters");
				}
				if (!RampDefinition.TryParseColor(material.Color, out var _))
				{
					list.Add($"material '{material.Name}': colour '{material.Color}' is not #RRGGBB");
				}
				(string, double)[] array = new(string, double)[3]
				{
					("transparency", material.Transparency),
					("shine", material.Shine),
					("reflectivity", material.Reflectivity)
				};
				for (i = 0; i < array.Length; i++)
				{
					var (value, num) = array[i];
					if (!Compat.IsFinite(num) || num < 0.0 || num > 1.0)
					{
						list.Add($"material '{material.Name}': {value} {num} is outside 0 to 1");
					}
				}
				if ((material.Description?.Length ?? 0) > 300)
				{
					list.Add("material '" + material.Name + "': description longer than 300 characters");
				}
			}
			IGrouping<string, MaterialSpec> grouping = Materials.GroupBy<MaterialSpec, string>((MaterialSpec m) => m.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault((IGrouping<string, MaterialSpec> g) => g.Count() > 1);
			if (grouping != null)
			{
				list.Add("two materials are called '" + grouping.Key + "'");
			}
		}
		foreach (var (text3, text4) in Layers ?? new Dictionary<string, string>())
		{
			if (!Enum.TryParse<LayerRole>(text3, ignoreCase: false, out var result) || !Compat.EnumIsDefined(result) || int.TryParse(text3, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out i))
			{
				list.Add($"'{text3}' is not a layer role ({string.Join(", ", Compat.EnumGetNames<LayerRole>())})");
			}
			else if (Find(text4) == null)
			{
				list.Add($"layer {text3}: the material '{text4}' is not defined");
			}
		}
		return list;
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Opts);
	}

	public static MaterialScheme FromJson(string json)
	{
		if (json == null || Encoding.UTF8.GetByteCount(json) > 65536)
		{
			throw new TerraException(StyleMessages.E705($"larger than {64} KB"));
		}
		MaterialScheme materialScheme;
		try
		{
			materialScheme = JsonSerializer.Deserialize<MaterialScheme>(json, Opts);
		}
		catch (Exception ex) when (((ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			throw new TerraException(StyleMessages.E705("not valid JSON: " + ex.Message));
		}
		if (materialScheme == null)
		{
			throw new TerraException(StyleMessages.E705("empty document"));
		}
		List<string> list = materialScheme.Validate();
		if (list.Count > 0)
		{
			throw new TerraException(StyleMessages.E705(string.Join("; ", list)));
		}
		return materialScheme;
	}
}
