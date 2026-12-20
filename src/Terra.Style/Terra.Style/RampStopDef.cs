using System.Text.Json.Serialization;

namespace Terra.Style;

public sealed record RampStopDef([property: JsonPropertyName("at")] double At, [property: JsonPropertyName("color")] string Color, [property: JsonPropertyName("label")] string? Label = null);
