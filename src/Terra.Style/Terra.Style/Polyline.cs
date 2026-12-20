using System.Collections.Generic;

namespace Terra.Style;

public sealed record Polyline(double Level, bool IsIndex, List<(double x, double y, double z)> Points, bool Closed);
