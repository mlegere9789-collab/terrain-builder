using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.IO;

/// <summary>
/// What a file that is NOT elevation data is, decided by its content first and its name second (FixZ). A folder of a LiDAR delivery holds many such files (the outline map of the tiles in four formats, the parts of a
/// shapefile, a README, metadata, a report, a table of tiles ...); they used to be counted as "cannot be used" and hid the data that sat beside them. Each answer carries a stable <see cref="Reasons"/> code so that the
/// list of the wizard can say it in plain words in either language, and a note for <c>terra ingest</c>.
/// </summary>
public static class FileSniff
{
	/// <summary>The answer: the kind (TileIndex, Document, Other), the stable reason code and the English note.</summary>
	public sealed record Answer(InputKind Kind, string Reason, string Note, string Info = "");

	/// <summary>The stable reason codes (also the key of the plain-words text, "data.skip.&lt;code&gt;").</summary>
	public static class Reasons
	{
		public const string TileIndexDxf = "tileindex.dxf";
		public const string TileIndexShp = "tileindex.shp";
		public const string TileIndexGeoJson = "tileindex.geojson";
		public const string TileIndexKml = "tileindex.kml";
		public const string ShapefilePart = "shapefile.part";
		public const string MapFeatures = "map.features";
		public const string Readme = "document.readme";
		public const string Metadata = "document.metadata";
		public const string Report = "document.report";
		public const string Table = "document.table";
		public const string Html = "document.html";
		public const string SystemFile = "document.system";
		public const string CadSurface = "cad.surface";
		public const string CadBinary = "cad.binary";
		public const string PointShapefile = "shapefile.points";
		public const string Archive = "archive.unopened";
		public const string GisProject = "document.project";
		public const string CadContours = "cad.contours";
		public const string Lines3dShapefile = "shapefile.lines3d";
		public const string Elevation3dGeoJson = "geojson.elevation";
	}

	private static readonly Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		[Reasons.TileIndexDxf] = "tile index (DXF): a map of tile outlines, not data",
		[Reasons.TileIndexShp] = "tile index (shapefile): a map of tile outlines, not data",
		[Reasons.TileIndexGeoJson] = "tile index (GeoJSON): a map of tile outlines, not data",
		[Reasons.TileIndexKml] = "tile index (KML): a map of tile outlines, not data",
		[Reasons.ShapefilePart] = "part of a shapefile (outline map), not data",
		[Reasons.MapFeatures] = "map features (lines or points), not elevation data",
		[Reasons.Readme] = "text notes, not data",
		[Reasons.Metadata] = "metadata (XML), not data",
		[Reasons.Report] = "document or report, not data",
		[Reasons.Table] = "table of values that is not a point cloud, not data",
		[Reasons.Html] = "web page, not data",
		[Reasons.SystemFile] = "system file, not data",
		[Reasons.CadSurface] = "CAD drawing with 3D surfaces or points that cannot be used as is",
		[Reasons.CadBinary] = "binary CAD drawing that cannot be used as is",
		[Reasons.PointShapefile] = "shapefile of points that cannot be used as is",
		[Reasons.Archive] = "archive that was not opened",
		[Reasons.GisProject] = "map project file, not data",
		[Reasons.CadContours] = "CAD drawing with contour lines or 3D lines that cannot be used as terrain",
		[Reasons.Lines3dShapefile] = "shapefile of 3D lines (contours) that can only be break lines",
		[Reasons.Elevation3dGeoJson] = "GeoJSON lines or points with heights that cannot be used as terrain"
	};

	private static readonly Dictionary<string, string> NotesFr = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		[Reasons.TileIndexDxf] = "index de dalles (DXF) : une carte de contours de dalles, pas des données",
		[Reasons.TileIndexShp] = "index de dalles (shapefile) : une carte de contours de dalles, pas des données",
		[Reasons.TileIndexGeoJson] = "index de dalles (GeoJSON) : une carte de contours de dalles, pas des données",
		[Reasons.TileIndexKml] = "index de dalles (KML) : une carte de contours de dalles, pas des données",
		[Reasons.ShapefilePart] = "élément d'un shapefile (carte de contours), pas des données",
		[Reasons.MapFeatures] = "objets de carte (lignes ou points), pas des altitudes",
		[Reasons.Readme] = "notes texte, pas des données",
		[Reasons.Metadata] = "métadonnées (XML), pas des données",
		[Reasons.Report] = "document ou rapport, pas des données",
		[Reasons.Table] = "tableau de valeurs qui n'est pas un nuage de points, pas des données",
		[Reasons.Html] = "page web, pas des données",
		[Reasons.SystemFile] = "fichier système, pas des données",
		[Reasons.CadSurface] = "dessin de CAO avec des surfaces ou des points 3D inutilisable tel quel",
		[Reasons.CadBinary] = "dessin de CAO binaire inutilisable tel quel",
		[Reasons.PointShapefile] = "shapefile de points inutilisable tel quel",
		[Reasons.Archive] = "archive qui n'a pas été ouverte",
		[Reasons.GisProject] = "fichier de projet cartographique, pas des données",
		[Reasons.CadContours] = "dessin de CAO avec des courbes de niveau ou des lignes 3D inutilisable comme terrain",
		[Reasons.Lines3dShapefile] = "shapefile de lignes 3D (courbes de niveau) utilisable seulement comme lignes de rupture",
		[Reasons.Elevation3dGeoJson] = "lignes ou points GeoJSON avec altitudes inutilisables comme terrain"
	};

	/// <summary>The French note that goes with an English one of this class, or the English note itself when it is not one of them.</summary>
	public static string NoteFr(string note)
	{
		string reason = ReasonOf(note);
		return reason.Length > 0 && NotesFr.TryGetValue(reason, out string fr) ? fr : note;
	}

	/// <summary>The English note of a reason code, or "" for an unknown code.</summary>
	public static string NoteOf(string reason)
	{
		return Notes.TryGetValue(reason ?? "", out string n) ? n : "";
	}

	/// <summary>The reason code that goes with an ingest note, or "" when the note is not one of this class's (so the note of a damaged TIFF, for example, is not mistaken for a skipped file).</summary>
	public static string ReasonOf(string note)
	{
		foreach (KeyValuePair<string, string> kv in Notes)
		{
			if (string.Equals(kv.Value, note, StringComparison.Ordinal))
			{
				return kv.Key;
			}
		}
		return "";
	}

	/// <summary>The codes that are skipped quietly: the file is simply not data, nothing is wrong and nothing has to be done.</summary>
	public static bool IsQuietSkip(string reason)
	{
		switch (reason)
		{
		case Reasons.CadSurface:
		case Reasons.CadContours:
		case Reasons.Lines3dShapefile:
		case Reasons.Elevation3dGeoJson:
		case Reasons.CadBinary:
		case Reasons.PointShapefile:
		case Reasons.Archive:
		case "":
			return false;
		default:
			return Notes.ContainsKey(reason);
		}
	}

	private static readonly HashSet<string> ShapefileParts = new HashSet<string>(StringComparer.Ordinal)
	{
		".shx", ".dbf", ".cpg", ".sbn", ".sbx", ".qix", ".qpj", ".atx", ".fbn", ".fbx", ".ain", ".aih", ".ixs", ".mxs", ".qmd"
	};

	private static readonly HashSet<string> TextNotes = new HashSet<string>(StringComparer.Ordinal) { ".txt", ".md", ".rtf", ".log", ".lst", ".nfo", ".url" };

	private static readonly HashSet<string> Reports = new HashSet<string>(StringComparer.Ordinal) { ".pdf", ".doc", ".docx", ".odt", ".ppt", ".pptx", ".odp" };

	private static readonly HashSet<string> Tables = new HashSet<string>(StringComparer.Ordinal) { ".csv", ".tsv", ".xls", ".xlsx", ".ods", ".dbase", ".mdb", ".accdb" };

	private static readonly HashSet<string> Projects = new HashSet<string>(StringComparer.Ordinal) { ".mxd", ".aprx", ".lyr", ".lyrx", ".qgs", ".qgz", ".sld", ".mapx", ".gdb", ".gpkg", ".sqlite" };

	private static readonly HashSet<string> Archives = new HashSet<string>(StringComparer.Ordinal) { ".7z", ".rar", ".gz", ".tgz", ".tar", ".bz2", ".xz", ".lz", ".zst" };

	/// <summary>The kind of a file that is none of the elevation, point, photo or sidecar kinds; null when nothing is known about it (it stays "not recognised").</summary>
	/// <param name="path">The file.</param>
	/// <param name="head">The first bytes of the file (at least those that were read, up to 512).</param>
	public static Answer Of(string path, ReadOnlySpan<byte> head)
	{
		string name = Path.GetFileName(path).ToLowerInvariant();
		string ext = Path.GetExtension(path).ToLowerInvariant();
		if (name == "thumbs.db" || name == ".ds_store" || name == "desktop.ini" || name.StartsWith("~$", StringComparison.Ordinal) || name.StartsWith("._", StringComparison.Ordinal))
		{
			return Make(InputKind.Document, Reasons.SystemFile);
		}
		if (name.EndsWith(".aux.xml", StringComparison.Ordinal))
		{
			return null;
		}
		if (name.EndsWith(".shp.xml", StringComparison.Ordinal))
		{
			return Make(InputKind.Document, Reasons.ShapefilePart);
		}
		if (ext == ".shp" && head.Length >= 36 && head[0] == 0 && head[1] == 0 && head[2] == 0x27 && head[3] == 0x0A)
		{
			int type = BitConverter.ToInt32(head.Slice(32, 4).ToArray(), 0);
			if (!BitConverter.IsLittleEndian)
			{
				type = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(type);
			}
			switch (type)
			{
			case 13: case 23:
				return Make(InputKind.Other, Reasons.Lines3dShapefile);
			case 3: case 5: case 15: case 25:
			{
				long shx = 0;
				try
				{
					string idx = Path.ChangeExtension(path, ".shx");
					shx = File.Exists(idx) ? Math.Max(0L, (new FileInfo(idx).Length - 100L) / 8L) : 0L;
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
				}
				return Make(InputKind.TileIndex, type == 5 || type == 15 || type == 25 ? Reasons.TileIndexShp : Reasons.MapFeatures, Path.GetFileNameWithoutExtension(path), (int)shx);
			}
			default:
				return Make(InputKind.Other, Reasons.PointShapefile);
			}
		}
		if (ShapefileParts.Contains(ext))
		{
			return Make(InputKind.Document, Reasons.ShapefilePart);
		}
		if (ext == ".dxf")
		{
			return SniffDxf(path, head);
		}
		if (ext == ".kml")
		{
			string text = ReadText(path, 262144);
			if (text.IndexOf("<kml", StringComparison.OrdinalIgnoreCase) >= 0 && text.IndexOf("<Polygon", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				int marks = System.Text.RegularExpressions.Regex.Matches(text, "<Placemark", System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count;
				return Make(InputKind.TileIndex, Reasons.TileIndexKml, Path.GetFileNameWithoutExtension(path), marks);
			}
			return Make(InputKind.Document, Reasons.MapFeatures);
		}
		if (ext == ".geojson" || (ext == ".json" && LooksLikeGeoJson(head)))
		{
			string text = ReadText(path, 8 * 1024 * 1024);
			int features = System.Text.RegularExpressions.Regex.Matches(text, "\"type\"\\s*:\\s*\"Feature\"(?!Collection)", System.Text.RegularExpressions.RegexOptions.CultureInvariant).Count;
			bool lineOrPoint = text.IndexOf("\"LineString\"", StringComparison.Ordinal) >= 0 || text.IndexOf("\"Point\"", StringComparison.Ordinal) >= 0 || text.IndexOf("\"MultiPoint\"", StringComparison.Ordinal) >= 0;
			if (lineOrPoint && System.Text.RegularExpressions.Regex.IsMatch(text, "\\[\\s*-?[0-9.eE+-]+\\s*,\\s*-?[0-9.eE+-]+\\s*,\\s*-?[0-9.eE+-]+\\s*\\]", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
			{
				return Make(InputKind.Other, Reasons.Elevation3dGeoJson);
			}
			if (text.IndexOf("\"Polygon\"", StringComparison.Ordinal) >= 0 || text.IndexOf("\"MultiPolygon\"", StringComparison.Ordinal) >= 0)
			{
				return Make(InputKind.TileIndex, Reasons.TileIndexGeoJson, Path.GetFileNameWithoutExtension(path), features);
			}
			return Make(InputKind.Document, Reasons.MapFeatures);
		}
		if (name.StartsWith("readme", StringComparison.Ordinal) || name.StartsWith("lisez", StringComparison.Ordinal) || TextNotes.Contains(ext))
		{
			return Make(InputKind.Document, Reasons.Readme);
		}
		if (ext == ".xml" || ext == ".xsd")
		{
			return Make(InputKind.Document, Reasons.Metadata);
		}
		if (ext == ".htm" || ext == ".html")
		{
			return Make(InputKind.Document, Reasons.Html);
		}
		if (Reports.Contains(ext) || (head.Length >= 4 && head[0] == '%' && head[1] == 'P' && head[2] == 'D' && head[3] == 'F'))
		{
			return Make(InputKind.Document, Reasons.Report);
		}
		if (Tables.Contains(ext))
		{
			return Make(InputKind.Document, Reasons.Table);
		}
		if (Projects.Contains(ext))
		{
			return Make(InputKind.Document, Reasons.GisProject);
		}
		if (Archives.Contains(ext))
		{
			return Make(InputKind.Other, Reasons.Archive);
		}
		return null;
	}

	private static Answer Make(InputKind kind, string reason)
	{
		return new Answer(kind, reason, Notes[reason]);
	}

	private static Answer Make(InputKind kind, string reason, string layer, int shapes)
	{
		return new Answer(kind, reason, Notes[reason], "layer=" + (layer ?? "").Replace(';', ',') + ";shapes=" + shapes.ToString(System.Globalization.CultureInfo.InvariantCulture));
	}

	/// <summary>The layer name and the number of shapes that the info of a tile-index item carries ("layer=GISDATA.X;shapes=3"); false when it carries none.</summary>
	public static bool TryMapInfo(string info, out string layer, out int shapes)
	{
		layer = "";
		shapes = 0;
		if (string.IsNullOrEmpty(info))
		{
			return false;
		}
		foreach (string part in info.Split(';'))
		{
			if (part.StartsWith("layer=", StringComparison.Ordinal))
			{
				layer = part.Substring(6);
			}
			else if (part.StartsWith("shapes=", StringComparison.Ordinal))
			{
				int.TryParse(part.Substring(7), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out shapes);
			}
		}
		return true;
	}

	/// <summary>True when the name of the layer or file says it is the index of LiDAR tiles ("LIDARINDEX_POLY_CURRENT_BEST", "Lidar_Index_Tiles"): the one map layer that points to data worth getting.</summary>
	public static bool LooksLikeLidarIndex(string layerOrFileName)
	{
		string t = (layerOrFileName ?? "").ToUpperInvariant().Replace("_", "").Replace(" ", "").Replace("-", "").Replace(".", "");
		return t.Contains("LIDAR") && (t.Contains("INDEX") || t.Contains("TILE") || t.Contains("FOOTPRINT") || t.Contains("COVERAGE"));
	}

	private static bool LooksLikeGeoJson(ReadOnlySpan<byte> head)
	{
		string text = Encoding.UTF8.GetString(head.ToArray());
		return text.IndexOf("FeatureCollection", StringComparison.Ordinal) >= 0 || text.IndexOf("\"Feature\"", StringComparison.Ordinal) >= 0 || text.IndexOf("GeometryCollection", StringComparison.Ordinal) >= 0;
	}

	private static string ReadText(string path, int max)
	{
		try
		{
			using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			byte[] buf = new byte[(int)Math.Min(max, fs.Length)];
			int n = 0;
			while (n < buf.Length)
			{
				int r = fs.Read(buf, n, buf.Length - n);
				if (r <= 0)
				{
					break;
				}
				n += r;
			}
			return Encoding.UTF8.GetString(buf, 0, n);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return "";
		}
	}

	/// <summary>What an ASCII DXF file draws: the entity types (the values that follow the group code 0 inside the ENTITIES section), the layers the entities are on, how many outline shapes (polylines, hatches) there are, and whether any vertex has a height.</summary>
	public sealed record DxfFacts(IReadOnlyList<string> Types, IReadOnlyList<string> Layers, int Shapes, bool HasHeights);

	public static IReadOnlyList<string> DxfEntityTypes(string text)
	{
		return AnalyseDxf(text).Types;
	}

	public static DxfFacts AnalyseDxf(string text)
	{
		List<string> found = new List<string>();
		List<string> layers = new List<string>();
		int shapes = 0;
		bool heights = false;
		string[] lines = text.Split('\n');
		bool inEntities = false;
		string current = "";
		for (int i = 0; i + 1 < lines.Length; i += 2)
		{
			string code = lines[i].Trim();
			string value = lines[i + 1].Trim();
			if (code == "0" && value == "SECTION" && i + 3 < lines.Length)
			{
				inEntities = lines[i + 3].Trim() == "ENTITIES";
				current = "";
			}
			else if (code == "0" && value == "ENDSEC")
			{
				inEntities = false;
			}
			else if (code == "0" && inEntities)
			{
				current = value;
				if (!found.Contains(value))
				{
					found.Add(value);
				}
				if (value == "LWPOLYLINE" || value == "POLYLINE" || value == "HATCH")
				{
					shapes++;
				}
			}
			else if (inEntities && code == "8" && current.Length > 0 && value != "0" && !layers.Contains(value))
			{
				layers.Add(value);
			}
			else if (inEntities && !heights && ((code == "38" && current == "LWPOLYLINE") || (code == "30" && (current == "VERTEX" || current == "LINE" || current == "POINT"))) && double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double z) && Math.Abs(z) > 1E-9)
			{
				heights = true;
			}
		}
		return new DxfFacts(found, layers, shapes, heights);
	}

	private static Answer SniffDxf(string path, ReadOnlySpan<byte> head)
	{
		if (head.Length >= 18 && Encoding.ASCII.GetString(head.Slice(0, 18).ToArray()) == "AutoCAD Binary DXF")
		{
			return Make(InputKind.Other, Reasons.CadBinary);
		}
		DxfFacts f = AnalyseDxf(ReadText(path, 8 * 1024 * 1024));
		if (f.Types.Any(t => t == "3DFACE" || t == "MESH" || t == "3DSOLID" || t == "SOLID" || t == "POINT" || t == "POLYFACE"))
		{
			return Make(InputKind.Other, Reasons.CadSurface);
		}
		if (f.HasHeights)
		{
			return Make(InputKind.Other, Reasons.CadContours);
		}
		string layer = f.Layers.Count > 0 ? f.Layers[0] : Path.GetFileNameWithoutExtension(path);
		return Make(InputKind.TileIndex, Reasons.TileIndexDxf, layer, f.Shapes);
	}
}
