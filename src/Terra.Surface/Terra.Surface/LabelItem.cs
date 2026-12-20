using System.Collections.Generic;

namespace Terra.Surface;

public sealed record LabelItem(string Kind, string Text, double TextHeight, IReadOnlyList<IReadOnlyList<(double x, double y, double z)>> Polylines);
