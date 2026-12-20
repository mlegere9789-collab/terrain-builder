using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record MosaicSelection
{
	public Aoi? Aoi { get; init; }

	public GridWindow? Window { get; init; }

	public IReadOnlyList<string> Tiles { get; init; } = Array.Empty<string>();


	public bool WholeMosaic { get; init; }

	public bool MaskOutsideAoi { get; init; }
}
