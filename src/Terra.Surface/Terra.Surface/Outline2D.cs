using System.Collections.Generic;

namespace Terra.Surface;

public sealed record Outline2D(IReadOnlyList<(double x, double y)> Points, double SignedArea)
{
	public bool IsHole => SignedArea < 0.0;
}
