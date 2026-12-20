using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Style;

public sealed class LayerTree
{
	public const int SchemaVersion = 1;

	public const int MaxJsonBytes = 65536;

	public const double MaxPlotWidth = 2.0;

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


	[JsonPropertyName("layers")]
	public List<LayerSpec> Layers { get; init; } = new List<LayerSpec>();


	public static LayerTree Standard { get; } = new LayerTree
	{
		Name = "Standard",
		Layers = 
		{
			L(LayerRole.Terrain, "Terrain", "#789678", 0.25, "The terrain model; each part's layer name carries the mode, e, exaggeration and verification status."),
			L(LayerRole.Base, "Terrain::Base", "#C9C9C9", 0.25, "Base and walls of the solid."),
			L(LayerRole.ContoursRegular, "Terrain::Contours::Regular", "#8B5A2B", 0.1, "Contours at the contour interval."),
			L(LayerRole.ContoursIndex, "Terrain::Contours::Index", "#5C3A1A", 0.35, "Index contours (every fifth)."),
			L(LayerRole.ContourLabels, "Terrain::Contours::Labels", "#000000", 0.18, "Contour elevations."),
			L(LayerRole.SpotHeights, "Terrain::Spot heights", "#B22222", 0.18, "Peaks, pits and user points with elevation text."),
			L(LayerRole.Grid, "Terrain::Grid", "#808080", 0.13, "Coordinate grid lines and labels."),
			L(LayerRole.Footprints, "Terrain::Footprints", "#2E8B57", 0.35, "Building footprints with ground references."),
			L(LayerRole.Sections, "Terrain::Sections", "#8B0000", 0.5, "Sections and profiles."),
			L(LayerRole.Annotations, "Terrain::Annotations", "#696969", 0.18, "Legend, scale bar, north arrow, title block."),
			L(LayerRole.Water, "Terrain::Water", "#4F86B5", 0.25, "Detected water areas."),
			L(LayerRole.Filled, "Terrain::Filled (not data)", "#E000E0", 0.25, "Nodes that were filled, not measured."),
			L(LayerRole.NoSupport, "Terrain::No ground points", "#C07000", 0.25, "Areas without ground points in the data: terrain under buildings (DG-07)."),
			L(LayerRole.Context, "Terrain::CONTEXT (not terrain)", "#A0A0A0", 0.18, "Surrounding context that is not verified terrain."),
			L(LayerRole.ControlSurface, "Terrain::Control surface (APPROXIMATING)", "#4682B4", 0.25, "Control-point surface that approximates the terrain."),
			L(LayerRole.QuadMesh, "Terrain::Quad mesh", "#6B8E23", 0.18, "Quad mesh of the terrain."),
			L(LayerRole.CutFill, "Terrain::Cut and fill", "#CD853F", 0.25, "Cut and fill volumes."),
			L(LayerRole.Stack, "Terrain::Stack", "#B0B0B0", 0.18, "Stacked contour sheets for laser cutting."),
			L(LayerRole.BaseLabels, "Terrain::Labels", "#696969", 0.18, "Labels engraved or embossed on the base."),
			L(LayerRole.NurbsPatches, "Terrain::NURBS patches", "#4682B4", 0.25, "NURBS patch surfaces."),
			L(LayerRole.Credit, "Terrain::Credit", "#808080", 0.13, "The source credit written into the files Rhino exports (a text object added for the export and removed afterwards).")
		}
	};


	public LayerSpec Get(LayerRole role)
	{
		return Layers.FirstOrDefault((LayerSpec l) => l.Role == role.ToString()) ?? Standard.Layers.First((LayerSpec l) => l.Role == role.ToString());
	}

	private static LayerSpec L(LayerRole r, string path, string color, double width, string desc)
	{
		return new LayerSpec
		{
			Role = r.ToString(),
			Path = path,
			Color = color,
			PlotWidth = width,
			Description = desc
		};
	}

	public static LayerTree For(StyleOptions style)
	{
		if (!string.IsNullOrWhiteSpace(style.LayersJson))
		{
			return FromJson(style.LayersJson);
		}
		return Standard;
	}

	public static bool Wanted(LayerRole role, StyleOptions style)
	{
		if (role == LayerRole.Filled)
		{
			return style.Masks.Layer;
		}
		return true;
	}

	public string PathOf(LayerRole role)
	{
		return Get(role).Path;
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
			list.Add("the tree name must be 1 to 80 characters");
		}
		if (Layers == null || Layers.Count == 0 || Layers.Count > 64)
		{
			list.Add("a tree holds 1 to 64 layers");
			return list;
		}
		foreach (LayerSpec layer in Layers)
		{
			if (!Enum.TryParse<LayerRole>(layer.Role, ignoreCase: false, out var result) || !Compat.EnumIsDefined(result) || int.TryParse(layer.Role, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var _))
			{
				list.Add("'" + layer.Role + "' is not a layer role");
			}
			if (string.IsNullOrWhiteSpace(layer.Path) || layer.Path.Length > 200 || layer.Path.Any(char.IsControl) || layer.Path.StartsWith("::") || layer.Path.EndsWith("::") || layer.Path.Contains(":::") || layer.Path.Split(new string[1] { "::" }, StringSplitOptions.None).Any((string p) => p.Trim().Length == 0))
			{
				list.Add($"layer {layer.Role}: the path '{layer.Path}' is not valid (levels separated by ::, none empty)");
			}
			if (!RampDefinition.TryParseColor(layer.Color, out var _))
			{
				list.Add($"layer {layer.Role}: colour '{layer.Color}' is not #RRGGBB");
			}
			if (!Compat.IsFinite(layer.PlotWidth) || layer.PlotWidth < 0.0 || layer.PlotWidth > 2.0)
			{
				list.Add($"layer {layer.Role}: plot width {layer.PlotWidth} is outside 0 to {2.0} mm");
			}
		}
		IGrouping<string, LayerSpec> grouping = (from l in Layers
			group l by l.Role).FirstOrDefault((IGrouping<string, LayerSpec> g) => g.Count() > 1);
		if (grouping != null)
		{
			list.Add("the role " + grouping.Key + " appears twice");
		}
		IGrouping<string, LayerSpec> grouping2 = Layers.GroupBy<LayerSpec, string>((LayerSpec l) => l.Path, StringComparer.OrdinalIgnoreCase).FirstOrDefault((IGrouping<string, LayerSpec> g) => g.Count() > 1);
		if (grouping2 != null)
		{
			list.Add("the path '" + grouping2.Key + "' is used twice");
		}
		return list;
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Opts);
	}

	public static LayerTree FromJson(string json)
	{
		if (json == null || Encoding.UTF8.GetByteCount(json) > 65536)
		{
			throw new TerraException(StyleMessages.E706($"larger than {64} KB"));
		}
		LayerTree layerTree;
		try
		{
			layerTree = JsonSerializer.Deserialize<LayerTree>(json, Opts);
		}
		catch (Exception ex) when (((ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			throw new TerraException(StyleMessages.E706("not valid JSON: " + ex.Message));
		}
		if (layerTree == null)
		{
			throw new TerraException(StyleMessages.E706("empty document"));
		}
		List<string> list = layerTree.Validate();
		if (list.Count > 0)
		{
			throw new TerraException(StyleMessages.E706(string.Join("; ", list)));
		}
		return layerTree;
	}

	public IReadOnlyList<(LayerSpec Layer, MaterialSpec? Material)> WithMaterials(MaterialScheme m)
	{
		MaterialScheme i = m;
		return Layers.Select((LayerSpec l) => (l: l, i.For(l.RoleEnum))).ToList();
	}
}
