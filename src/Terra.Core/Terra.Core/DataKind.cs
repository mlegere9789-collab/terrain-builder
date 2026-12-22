namespace Terra.Core;

public enum DataKind
{
	Elevation,
	PointCloud,
	Photo,
	Sidecar,
	Other,
	/// <summary>A file that is known not to be elevation data (an outline map of tiles, part of a shapefile, a README, metadata ...): skipped quietly with a one-line reason (FixZ).</summary>
	Skipped
}
