using System.Text.Json.Serialization;

namespace Terra.Style;

public sealed record MaterialSpec
{
	[JsonPropertyName("name")]
	public string Name { get; init; } = "";


	[JsonPropertyName("description")]
	public string Description { get; init; } = "";


	[JsonPropertyName("color")]
	public string Color { get; init; } = "#B0B0B0";


	[JsonPropertyName("transparency")]
	public double Transparency { get; init; }

	[JsonPropertyName("shine")]
	public double Shine { get; init; }

	[JsonPropertyName("reflectivity")]
	public double Reflectivity { get; init; }

	[JsonPropertyName("vertexColors")]
	public bool UseVertexColors { get; init; }
}
