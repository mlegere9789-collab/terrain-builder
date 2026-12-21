using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class HeightOptions
{
	[JsonConverter(typeof(HeightModeJsonConverter))]
	public HeightMode Mode { get; set; }

	public double Offset { get; set; }

	[JobPath(NameOrPath = true)]
	public string Grid { get; set; } = "";


	public bool Bicubic { get; set; }
}
