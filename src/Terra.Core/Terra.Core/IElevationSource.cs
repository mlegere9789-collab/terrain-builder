using System;

namespace Terra.Core;

public interface IElevationSource
{
	GridInfo Info { get; }

	SourceProvenance Provenance { get; }

	void Read(GridWindow window, Span<float> destination);
}
