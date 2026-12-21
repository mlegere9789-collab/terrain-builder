namespace Terra.Install;

/// <summary>The package manifest of Terrain Builder.</summary>
public static class TerrainManifest
{
	public const string PackageName = "terrain-builder";

	/// <summary>The manifest for a version. The address stays a placeholder (and a warning) until the owner names the real project page.</summary>
	public static YakManifest For(string version, string url = "https://example.invalid/terrain-builder")
	{
		YakManifest m = new YakManifest
		{
			Name = PackageName,
			Version = version,
			Url = url,
			Icon = "icon.png",
			License = "All rights reserved; the licence is not chosen yet, so until the owner chooses one this copy may not be redistributed (see the LICENSE file in this package); the libraries and data keep their own licences (THIRD-PARTY-NOTICES.md)",
			Description = "Audited, verified LiDAR terrain for Rhino 8, for any place on Earth. Type a place or coordinates, see the elevation, LiDAR, building and image data published there, "
				+ "audit it, place the tiles by exact integer arithmetic, and build an exact-grid or error-bounded mesh or a closed solid, then re-measure the model against the source (ten guarantees). "
				+ "Reads GeoTIFF and other elevation rasters, LAS/LAZ/COPC point clouds and photos in any coordinate system; the credit and licence of the data are written into every report and export. "
				+ "English and French. Nothing is sent over the internet unless you switch online access on."
		};
		m.Authors.Add("Terrain Builder");
		foreach (string k in new[] { "terrain", "lidar", "dem", "contours", "geotiff", "gis", "topography", "elevation", "point-cloud" })
		{
			m.Keywords.Add(k);
		}
		return m;
	}
}
