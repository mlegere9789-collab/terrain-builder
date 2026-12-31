using System.IO;

namespace Terra.Core;

public sealed record DataFileInfo
{
	public string Path { get; init; } = "";

	/// <summary>True when the check of this file was stopped (Esc, Cancel) before it finished: the line says so instead of "Checking..." for ever (fix round AF).</summary>
	public bool NotChecked { get; init; }

	/// <summary>The name of a .prj file beside this file whose coordinate system differs from the one the file states itself ("" when none or when they agree; fix round AF).</summary>
	public string PrjFile { get; init; } = "";

	/// <summary>The name of the coordinate system the .prj file of <see cref="PrjFile"/> names.</summary>
	public string PrjCrsName { get; init; } = "";


	/// <summary>True for a text point cloud, ASCII grid or XYZ lattice: the file itself states no coordinate system (fix round AH).</summary>
	public bool CrsFromSideOnly { get; init; }

	/// <summary>The side file the coordinate system was read from, and its kind (".prj" or ".aux.xml"); "" when none.</summary>
	public string SideFile { get; init; } = "";

	public string SideKind { get; init; } = "";

	/// <summary>A side file that is there and names no system the library knows ("" when none).</summary>
	public string SideUnreadable { get; init; } = "";

	/// <summary>The system the person chose when the side file names a different one (the side file is used); "" when they agree.</summary>
	public string ChosenOver { get; init; } = "";

	public DataKind Kind { get; init; }

	public string Level { get; init; } = "";


	public string Problem { get; init; } = "";


	public string Detail { get; init; } = "";


	public string Origin { get; init; } = "";


	public string Product { get; init; } = "";


	public double? StepMeters { get; init; }

	public string Crs { get; init; } = "";


	public string NameTileKey { get; init; } = "";


	public long Points { get; init; }

	public SidecarFacts? Sidecar { get; init; }

	public bool SidecarUnreadable { get; init; }

	/// <summary>The stable code of why a skipped file is skipped ("tileindex.dxf", "shapefile.part", "document.readme" ...), empty otherwise (FixZ).</summary>
	public string Reason { get; init; } = "";

	/// <summary>"LAZ 1.4 point cloud", "GeoTIFF grid" ...: what the file is, in English words (FixZ).</summary>
	public string Format { get; init; } = "";

	/// <summary>The name of the file's own coordinate system, or of the one the person named ("WGS 84 / UTM zone 31N").</summary>
	public string CrsName { get; init; } = "";

	/// <summary>True when the file states no coordinate system and none was named: it cannot be used until one is (FixZ).</summary>
	public bool CrsMissing { get; init; }

	/// <summary>True when the coordinate system shown is the one the person named, not one the file states.</summary>
	public bool CrsNamed { get; init; }

	/// <summary>True when the file's coordinate system is written in it but is not one the library knows.</summary>
	public bool CrsUnknown { get; init; }

	/// <summary>The unit of the plan coordinates of the system: "m", "usft", "ft" or "" when unknown.</summary>
	public string UnitId { get; init; } = "";

	/// <summary>The extent of the numbers of the file: minX, maxX, minY, maxY, minZ, maxZ (null when not known). Used to suggest a coordinate system.</summary>
	public double[]? Extent { get; init; }

	/// <summary>True when the file has a class field and every point is class 0 (never classified): the ground cannot be told from the rest.</summary>
	public bool AllUnclassified { get; init; }

	/// <summary>The layer name of an outline map (a DXF layer such as "GISDATA.LIDARINDEX_POLY_CURRENT_BEST", else the file name).</summary>
	public string MapLayer { get; init; } = "";

	/// <summary>How many outline shapes (polygons) the outline map holds.</summary>
	public int MapShapes { get; init; }

	/// <summary>True when the outline map is the index of LiDAR tiles: the one map layer that points to data worth getting.</summary>
	public bool LidarIndex { get; init; }

	/// <summary>One sentence that says why the file cannot be read ("The file ends before its last point."), empty when it can.</summary>
	public string ReadError { get; init; } = "";

	public string FileName => System.IO.Path.GetFileName(Path.TrimEnd(System.IO.Path.DirectorySeparatorChar, '/'));
}
