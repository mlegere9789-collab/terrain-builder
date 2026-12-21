using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed record DatumContext(string Horizontal = "", string Vertical = "", [property: JsonConverter(typeof(HeightModeJsonConverter))] HeightMode Mode = HeightMode.AsSupplied, double Offset = 0.0, string? Model = null, double? SeparationMin = null, double? SeparationMax = null, string? ModelSha256 = null, double OriginZ = 0.0);
