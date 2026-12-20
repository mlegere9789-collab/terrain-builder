using System.Collections.Generic;

namespace Terra.Style;

public sealed class AtlasResult
{
	public TextureSet Set { get; init; }

	public long PaintedTexels { get; init; }

	public long CoveredTexels { get; init; }

	public double RequestedPixelSize { get; init; }

	public List<string> Notes { get; init; } = new List<string>();


	public double Coverage
	{
		get
		{
			if (PaintedTexels != 0L)
			{
				return (double)CoveredTexels / (double)PaintedTexels;
			}
			return 0.0;
		}
	}
}
