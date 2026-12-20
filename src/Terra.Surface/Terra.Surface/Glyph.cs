using System.Collections.Generic;

namespace Terra.Surface;

public sealed record Glyph(double Width, IReadOnlyList<IReadOnlyList<(double x, double y)>> Strokes);
