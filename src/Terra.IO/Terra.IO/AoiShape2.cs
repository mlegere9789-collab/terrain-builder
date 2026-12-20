using System.Collections.Generic;

namespace Terra.IO;

public sealed record AoiShape2(string Name, IReadOnlyList<AoiRing> Rings, string Kind);
