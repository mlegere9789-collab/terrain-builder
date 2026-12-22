namespace Terra.IO;

public enum InputKind
{
	Elevation,
	Photo,
	Sidecar,
	WorldFile,
	PointCloud,
	Other,
	/// <summary>A map of outlines (tile index: polygons in a DXF, shapefile, GeoJSON or KML file): useful to find the tile names to download, never data (FixZ).</summary>
	TileIndex,
	/// <summary>A file that is known not to be elevation data: part of a shapefile, a README, metadata, a report, a spreadsheet, a system file (FixZ): skipped quietly with a one-line reason.</summary>
	Document
}
