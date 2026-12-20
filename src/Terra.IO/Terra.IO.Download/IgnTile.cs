using System.Collections.Generic;

namespace Terra.IO.Download;

public sealed record IgnTile(string Name, string Url, string? Sha256, string? Md5, long? Size, double XMin, double YMin, double XMax, double YMax, IgnProduct Product, IReadOnlyDictionary<string, string> Properties);
