using System.Collections.Generic;

namespace Terra.Audit;

public sealed record FlatArea(long Nodes, double AreaM2, double XMin, double YMin, double XMax, double YMax, IReadOnlyList<string> Tiles);
