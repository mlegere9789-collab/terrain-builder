using Terra.Core;

namespace Terra.IO;

public interface IRawRaster : IElevationSource
{
	string FormatName { get; }

	bool CrsAssumed { get; }

	string CrsBasis { get; }
}
