using System.Collections.Generic;

namespace Terra.Style;

public sealed record PhotoBake(int[] Colors, double[]? Uv, long CoveredVertices, long TopVertices, string? SingleImage, IReadOnlyList<string> Notes)
{
	public TextureSet? Atlas { get; init; }

	public PhotoReport? Report { get; init; }
}
