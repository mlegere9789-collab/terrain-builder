namespace Terra.Core;

public sealed record DatumContext(string Horizontal = "EPSG:2154", string Vertical = "EPSG:5720", HeightMode Mode = HeightMode.Ign69AsSupplied, double Offset = 0.0, string? Model = null, double? SeparationMin = null, double? SeparationMax = null, string? ModelSha256 = null, double OriginZ = 0.0);
