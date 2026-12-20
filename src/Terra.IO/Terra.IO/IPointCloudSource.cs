using System;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public interface IPointCloudSource : IDisposable
{
	string Path { get; }

	string FormatName { get; }

	long PointCount { get; }

	PointBounds Bounds { get; }

	string Crs { get; }

	string Vertical { get; }

	string CrsBasis { get; }

	bool HasClassification { get; }

	bool HasIntensity { get; }

	bool HasRgb { get; }

	PointSet Read(PointQuery? q = null, CancellationToken ct = default(CancellationToken));

	PointCensus Census(PointQuery? q = null, CancellationToken ct = default(CancellationToken));
}
