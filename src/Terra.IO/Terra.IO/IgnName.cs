using System.Collections.Generic;

namespace Terra.IO;

public sealed record IgnName(string Zone, int XKm, int YKm, string Product, string Srs, string Vertical, IReadOnlyList<string> Extra);
