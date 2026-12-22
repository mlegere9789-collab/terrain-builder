using System.Collections.Generic;

namespace Terra.Core;

public static class WizardFileFilters
{
	public const string AllFiles = ".*";

	public static readonly string[] LidarDem = new string[26]
	{
		".tif", ".tiff", ".las", ".laz", ".ply", ".pcd", ".e57", ".xyz", ".csv", ".txt",
		".pts", ".asc", ".grd", ".hgt", ".img", ".flt", ".bil", ".bip", ".bsq", ".dat",
		".hdr", ".zip", ".jp2", ".j2k", ".j2c", ".jpc"
	};

	public static readonly string[] Photos = new string[9] { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp", ".gif", ".jp2", ".j2k" };

	public static readonly string[] Archives = new string[1] { ".zip" };

	private static readonly FileFilterSpec All = new FileFilterSpec("filter.all", new string[1] { ".*" });

	private static readonly FileFilterSpec Lidar = new FileFilterSpec("filter.lidar", LidarDem);

	private static readonly FileFilterSpec Photo = new FileFilterSpec("filter.photos", Photos);

	private static readonly FileFilterSpec Zip = new FileFilterSpec("filter.zip", Archives);

	public static IReadOnlyList<FileFilterSpec> ForData()
	{
		return new FileFilterSpec[4] { All, Lidar, Photo, Zip };
	}

	public static IReadOnlyList<FileFilterSpec> ForPhotos()
	{
		return new FileFilterSpec[2] { Photo, All };
	}

	public static IReadOnlyList<FileFilterSpec> ForArchives()
	{
		return new FileFilterSpec[2] { Zip, All };
	}
}
