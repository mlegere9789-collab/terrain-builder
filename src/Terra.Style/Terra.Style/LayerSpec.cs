using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Style;

public sealed record LayerSpec
{
	[JsonPropertyName("role")]
	public string Role { get; init; } = "Terrain";


	[JsonPropertyName("path")]
	public string Path { get; init; } = "Terrain";


	[JsonPropertyName("color")]
	public string Color { get; init; } = "#808080";


	[JsonPropertyName("plotWidth")]
	public double PlotWidth { get; init; }

	[JsonPropertyName("description")]
	public string Description { get; init; } = "";


	[JsonIgnore]
	public LayerRole RoleEnum => Compat.EnumParse<LayerRole>(Role);
}
