using System.Collections.Generic;

namespace Terra.IO;

public sealed record GisLine(double Elevation, bool IsIndex, IReadOnlyList<(double x, double y, double z)> Points, bool Closed);
