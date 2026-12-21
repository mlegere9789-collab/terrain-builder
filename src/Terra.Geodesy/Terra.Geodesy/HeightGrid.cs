using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class HeightGrid : IHeightModel
{
	private readonly float[] _v;

	private readonly float _noData;

	public static readonly IReadOnlyDictionary<string, (string Resource, string VerticalCrs)> Embedded = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
	{
		["RAF20"] = ("fr_ign_RAF20.tif", "EPSG:5720"),
		["RAC23"] = ("fr_ign_RAC23.tif", "EPSG:5721"),
		// the world model: NGA EGM96 on its 15' grid (public domain), embedded so that no place needs a file (G-03)
		["EGM96"] = ("world_nga_EGM96_15.tif", "EPSG:5773")
	};

	/// <summary>True for the name of a grid that comes with Terra (RAF20, RAC23); any other name is a grid file the person gave.</summary>
	public static bool IsShipped(string? name)
	{
		return !string.IsNullOrEmpty(name) && Embedded.ContainsKey(name);
	}

	public string Name { get; }

	public string VerticalCrsId { get; }

	public string Description { get; }

	public double Lon0 { get; }

	public double Lat0 { get; }

	public double DLon { get; }

	public double DLat { get; }

	public int Cols { get; }

	public int Rows { get; }

	public GridInterpolation Interpolation { get; set; }

	public string Sha256 { get; init; } = "";


	public double LonMax => Lon0 + (double)(Cols - 1) * DLon;

	/// <summary>True when the nodes go round the whole Earth in longitude (a world grid whose last column is one step short of 360 degrees), so a point between the last and the first column is interpolated, not refused.</summary>
	public bool WrapsLongitude => Math.Abs((double)Cols * DLon - 360.0) < 1E-6;

	public double LatMax => Lat0 + (double)(Rows - 1) * DLat;

	public HeightGrid(string name, string verticalCrsId, string description, double lon0, double lat0, double dLon, double dLat, int cols, int rows, float[] values, float noData = -9999f)
	{
		if (values.Length != (long)cols * (long)rows)
		{
			throw new CrsException("Grid size does not match its dimensions.");
		}
		if (cols < 2 || rows < 2 || dLon <= 0.0 || dLat <= 0.0)
		{
			throw new CrsException("A height grid needs at least 2 x 2 nodes and positive steps.");
		}
		Name = name;
		VerticalCrsId = verticalCrsId;
		Description = description;
		Lon0 = lon0;
		Lat0 = lat0;
		DLon = dLon;
		DLat = dLat;
		Cols = cols;
		Rows = rows;
		_v = values;
		_noData = noData;
	}

	public float NodeValue(int col, int row)
	{
		return _v[(long)row * (long)Cols + col];
	}

	private bool Bad(float v)
	{
		if (!float.IsNaN(v) && v != _noData && !(v < -9000f))
		{
			return v > 9000f;
		}
		return true;
	}

	public bool TryGetSeparation(double lonDeg, double latDeg, out double n)
	{
		n = 0.0;
		if (WrapsLongitude)
		{
			return TryGetWrapped(lonDeg, latDeg, out n);
		}
		double num = (lonDeg - Lon0) / DLon;
		double num2 = (latDeg - Lat0) / DLat;
		if (num < 0.0 || num > (double)(Cols - 1) + 1E-09)
		{
			num = (lonDeg + 360.0 - Lon0) / DLon;
			if (num < 0.0 || num > (double)(Cols - 1) + 1E-09)
			{
				num = (lonDeg - 360.0 - Lon0) / DLon;
			}
		}
		if (!(num >= -1E-09) || !(num <= (double)(Cols - 1) + 1E-09) || !(num2 >= -1E-09) || !(num2 <= (double)(Rows - 1) + 1E-09))
		{
			return false;
		}
		num = Compat.Clamp(num, 0.0, Cols - 1);
		num2 = Compat.Clamp(num2, 0.0, Rows - 1);
		int num3 = Math.Min((int)Math.Floor(num), Cols - 2);
		int num4 = Math.Min((int)Math.Floor(num2), Rows - 2);
		double num5 = num - (double)num3;
		double num6 = num2 - (double)num4;
		float num7 = NodeValue(num3, num4);
		float num8 = NodeValue(num3 + 1, num4);
		float num9 = NodeValue(num3, num4 + 1);
		float num10 = NodeValue(num3 + 1, num4 + 1);
		if (Bad(num7) || Bad(num8) || Bad(num9) || Bad(num10))
		{
			return false;
		}
		if (Interpolation == GridInterpolation.Bicubic && num3 >= 1 && num4 >= 1 && num3 + 2 < Cols && num4 + 2 < Rows)
		{
			Span<double> span = stackalloc double[4];
			Span<double> span2 = stackalloc double[4];
			int num11 = 0;
			while (true)
			{
				if (num11 < 4)
				{
					bool flag = true;
					for (int i = 0; i < 4; i++)
					{
						float num12 = NodeValue(num3 - 1 + i, num4 - 1 + num11);
						if (Bad(num12))
						{
							flag = false;
							break;
						}
						span2[i] = num12;
					}
					if (!flag)
					{
						break;
					}
					span[num11] = Cubic(span2[0], span2[1], span2[2], span2[3], num5);
					num11++;
					continue;
				}
				n = Cubic(span[0], span[1], span[2], span[3], num6);
				return true;
			}
		}
		n = (1.0 - num5) * (1.0 - num6) * (double)num7 + num5 * (1.0 - num6) * (double)num8 + (1.0 - num5) * num6 * (double)num9 + num5 * num6 * (double)num10;
		return true;
	}

	/// <summary>The same interpolation for a grid that goes round the Earth: columns wrap (the column after the last is the first), rows do not (the first and last rows are the poles).</summary>
	private bool TryGetWrapped(double lonDeg, double latDeg, out double n)
	{
		n = 0.0;
		if (double.IsNaN(lonDeg) || double.IsNaN(latDeg) || double.IsInfinity(lonDeg) || double.IsInfinity(latDeg))
		{
			return false;
		}
		double x = (lonDeg - Lon0) / DLon;
		x -= Math.Floor(x / Cols) * Cols;
		double y = (latDeg - Lat0) / DLat;
		if (y < -1E-9 || y > (double)(Rows - 1) + 1E-9)
		{
			return false;
		}
		y = Compat.Clamp(y, 0.0, Rows - 1);
		int c0 = (int)Math.Floor(x);
		if (c0 >= Cols)
		{
			c0 = 0;
			x = 0.0;
		}
		int r0 = Math.Min((int)Math.Floor(y), Rows - 2);
		double fx = x - c0;
		double fy = y - r0;
		int c1 = (c0 + 1) % Cols;
		float a = NodeValue(c0, r0);
		float b = NodeValue(c1, r0);
		float c = NodeValue(c0, r0 + 1);
		float d = NodeValue(c1, r0 + 1);
		if (Bad(a) || Bad(b) || Bad(c) || Bad(d))
		{
			return false;
		}
		if (Interpolation == GridInterpolation.Bicubic && r0 >= 1 && r0 + 2 < Rows)
		{
			Span<double> rows = stackalloc double[4];
			for (int j = 0; j < 4; j++)
			{
				double v0 = NodeValue((c0 - 1 + Cols) % Cols, r0 - 1 + j);
				double v1 = NodeValue(c0, r0 - 1 + j);
				double v2 = NodeValue(c1, r0 - 1 + j);
				double v3 = NodeValue((c0 + 2) % Cols, r0 - 1 + j);
				rows[j] = Cubic(v0, v1, v2, v3, fx);
			}
			n = Cubic(rows[0], rows[1], rows[2], rows[3], fy);
			return true;
		}
		n = (1.0 - fx) * (1.0 - fy) * (double)a + fx * (1.0 - fy) * (double)b + (1.0 - fx) * fy * (double)c + fx * fy * (double)d;
		return true;
	}

	private static double Cubic(double p0, double p1, double p2, double p3, double t)
	{
		return p1 + 0.5 * t * (p2 - p0 + t * (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3 + t * (3.0 * (p1 - p2) + p3 - p0)));
	}

	/// <summary>The vertical system of a grid that does not state one: no country's system is ever assumed (QC10-04).</summary>
	public const string UnknownVertical = "";

	/// <summary>True when the grid's height system is not known (a grid file of the person's own that states none).</summary>
	public bool VerticalIsUnknown => string.IsNullOrEmpty(VerticalCrsId);

	/// <summary>The same grid under another vertical CRS id (the values are shared, not copied).</summary>
	internal HeightGrid WithVertical(string verticalCrsId)
	{
		return new HeightGrid(Name, verticalCrsId, Description, Lon0, Lat0, DLon, DLat, Cols, Rows, _v, _noData)
		{
			Sha256 = Sha256,
			Interpolation = Interpolation
		};
	}

	/// <summary>
	/// Reads a grid file. <paramref name="verticalCrsId"/> is the height system the grid gives when the caller knows it; when it is empty the grid's own metadata is read
	/// (the "target_crs_epsg_code" item of the GDAL metadata of a PROJ-data GeoTIFF) and, when the file states nothing, the system stays unknown (<see cref="UnknownVertical"/>).
	/// </summary>
	public static HeightGrid FromFile(string path, string verticalCrsId = UnknownVertical, string? name = null)
	{
		string text = Path.GetExtension(path).ToLowerInvariant();
		string sha = Compat.ToHexString(Compat.Sha256(File.ReadAllBytes(path))).ToLowerInvariant();
		if (name == null)
		{
			name = Path.GetFileNameWithoutExtension(path);
		}
		HeightGrid heightGrid;
		switch (text)
		{
		case ".tif":
		case ".tiff":
			heightGrid = FromGeoTiff(path, verticalCrsId, name);
			break;
		case ".gtx":
			heightGrid = FromGtx(path, verticalCrsId, name);
			break;
		default:
			heightGrid = FromIgnText(path, verticalCrsId, name);
			break;
		}
		HeightGrid heightGrid2 = heightGrid;
		return new HeightGrid(heightGrid2.Name, heightGrid2.VerticalCrsId, heightGrid2.Description, heightGrid2.Lon0, heightGrid2.Lat0, heightGrid2.DLon, heightGrid2.DLat, heightGrid2.Cols, heightGrid2.Rows, heightGrid2._v, heightGrid2._noData)
		{
			Sha256 = sha
		};
	}

	public static HeightGrid FromGeoTiff(Stream s, string verticalCrsId, string name, string sha = "")
	{
		return FromRaster(GridTiff.Read(s), verticalCrsId, name, sha);
	}

	public static HeightGrid FromGeoTiff(string path, string verticalCrsId, string name)
	{
		using FileStream s = File.OpenRead(path);
		return FromGeoTiff(s, verticalCrsId, name);
	}

	private static HeightGrid FromRaster(GridRaster r, string verticalCrsId, string name, string sha)
	{
		if (r.Bands < 1)
		{
			throw new CrsException("Grid has no bands.");
		}
		double num = r.X0;
		double num2 = r.Y0;
		if (!r.PixelIsPoint)
		{
			num += r.Dx / 2.0;
			num2 += r.Dy / 2.0;
		}
		// grids stored as integers (the Canadian ones, in millimetres) carry SCALE and OFFSET in the GDAL metadata: value = stored * scale + offset
		if (string.IsNullOrEmpty(verticalCrsId))
		{
			verticalCrsId = MetadataVertical(r.Metadata);
		}
		double scale = MetadataNumber(r.Metadata, "scale", 1.0);
		double offset = MetadataNumber(r.Metadata, "offset", 0.0);
		bool scaled = scale != 1.0 || offset != 0.0;
		float[] array = new float[(long)r.Cols * (long)r.Rows];
		bool flag = r.Dy < 0.0;
		for (int i = 0; i < r.Rows; i++)
		{
			for (int j = 0; j < r.Cols; j++)
			{
				int num3 = (flag ? (r.Rows - 1 - i) : i);
				float stored = r.Data[((long)num3 * (long)r.Cols + j) * r.Bands];
				array[(long)i * (long)r.Cols + j] = scaled ? (float)((double)stored * scale + offset) : stored;
			}
		}
		double dLat = Math.Abs(r.Dy);
		double lat = (flag ? (num2 + (double)(r.Rows - 1) * r.Dy) : num2);
		string text = string.Join(" ", new string[2] { r.Description, r.Copyright }.Where((string x) => x.Length > 0));
		return new HeightGrid(name, verticalCrsId, (text.Length > 0) ? text : name, num, lat, r.Dx, dLat, r.Cols, r.Rows, array, r.NoData.HasValue ? (scaled ? (float)((double)r.NoData.Value * scale + offset) : r.NoData.Value) : (-9999f))
		{
			Sha256 = sha
		};
	}

	/// <summary>The height system a grid states about itself: "EPSG:n" from the GDAL metadata item "target_crs_epsg_code" (PROJ-data grids), or "" when it states none.</summary>
	internal static string MetadataVertical(string metadata)
	{
		if (string.IsNullOrEmpty(metadata))
		{
			return UnknownVertical;
		}
		System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(metadata, "<Item[^>]*name=\"target_crs_epsg_code\"[^>]*>\\s*([0-9]{3,6})\\s*</Item>", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		return m.Success ? "EPSG:" + m.Groups[1].Value : UnknownVertical;
	}

	/// <summary>The number of the GDAL metadata item with this role ("scale", "offset") for sample 0, or the default when there is none.</summary>
	internal static double MetadataNumber(string metadata, string role, double fallback)
	{
		if (string.IsNullOrEmpty(metadata))
		{
			return fallback;
		}
		System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(metadata, "<Item[^>]*role=\"" + role + "\"[^>]*>([^<]*)</Item>", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		double v;
		return m.Success && double.TryParse(m.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}

	public static HeightGrid FromGtx(string path, string verticalCrsId, string name)
	{
		byte[] array = File.ReadAllBytes(path);
		if (array.Length < 40)
		{
			throw new CrsException("GTX file too short.");
		}
		double lat = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(array));
		double num = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(array.AsSpan(8)));
		double dLat = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(array.AsSpan(16)));
		double dLon = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(array.AsSpan(24)));
		int num2 = BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(32));
		int num3 = BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(36));
		if ((long)num2 * (long)num3 * 4 + 40 > array.Length)
		{
			throw new CrsException($"GTX file is truncated: {num2} x {num3} nodes need {(long)num2 * (long)num3 * 4 + 40} bytes, found {array.Length}.");
		}
		float[] array2 = new float[num2 * num3];
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i] = Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(40 + 4 * i)));
		}
		if (num > 180.0)
		{
			num -= 360.0;
		}
		return new HeightGrid(name, verticalCrsId, "GTX grid " + Path.GetFileName(path), num, lat, dLon, dLat, num3, num2, array2, -88.8888f);
	}

	public static HeightGrid FromIgnText(string path, string verticalCrsId, string name)
	{
		return ParseIgnText(File.ReadAllText(path), verticalCrsId, name, Path.GetFileName(path));
	}

	public static HeightGrid ParseIgnText(string text, string verticalCrsId, string name, string source = "IGN text grid")
	{
		List<string> list = (from l in text.Split('\n')
			select l.Trim() into l
			where l.Length > 0 && !l.StartsWith('#')
			select l).ToList();
		double[] array = null;
		int i;
		for (i = 0; i < list.Count; i++)
		{
			double[] array2 = Tokens(list[i]);
			if (array2 != null && array2.Length >= 6)
			{
				array = array2;
				i++;
				break;
			}
		}
		if (array == null)
		{
			throw new CrsException("IGN text grid: no header line with lonMin lonMax latMin latMax dLon dLat found.");
		}
		double num = array[0];
		double num2 = array[1];
		double num3 = array[2];
		double num4 = array[3];
		double num5 = array[4];
		double num6 = array[5];
		int num7 = (int)Math.Round((num2 - num) / num5) + 1;
		int num8 = (int)Math.Round((num4 - num3) / num6) + 1;
		List<double> list2 = new List<double>();
		for (; i < list.Count; i++)
		{
			double[] array3 = Tokens(list[i]);
			if (array3 == null)
			{
				throw new CrsException("IGN text grid: unreadable record '" + list[i] + "'.");
			}
			list2.AddRange(array3);
		}
		long num9 = (long)num7 * (long)num8;
		float[] array4 = new float[num9];
		Compat.Fill(array4, -9999f);
		int num10 = (int)((num9 != 0L) ? (list2.Count / num9) : 0);
		bool flag = list2.Count % num9 != 0;
		if (!flag)
		{
			bool flag2 = ((num10 < 1 || num10 > 4) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new CrsException($"IGN text grid: {list2.Count} numbers do not fit {num7} x {num8} nodes with 1-4 fields per node.");
		}
		for (long num11 = 0L; num11 < num9; num11++)
		{
			double num14;
			long num15;
			long num16;
			if (num10 >= 3)
			{
				double num12 = list2[(int)(num11 * num10)];
				double num13 = list2[(int)(num11 * num10 + 1)];
				num14 = list2[(int)(num11 * num10 + 2)];
				num15 = (long)Math.Round((num12 - num) / num5);
				num16 = (long)Math.Round((num13 - num3) / num6);
				if (num15 < 0 || num15 >= num7 || num16 < 0 || num16 >= num8)
				{
					throw new CrsException($"IGN text grid: node ({num12}, {num13}) is outside the header's extent.");
				}
			}
			else
			{
				num14 = list2[(int)(num11 * num10)];
				num15 = num11 % num7;
				num16 = num11 / num7;
			}
			long num17 = num16 * num7 + num15;
			flag = Math.Abs(num14) >= 999.99;
			if (flag)
			{
				double num18 = Math.Abs(num14);
				bool flag2 = ((num18 == 9999.0 || num18 == 999.999 || num18 == 99999.0) ? true : false);
				flag = flag2;
			}
			array4[num17] = (flag ? (-9999f) : ((float)num14));
		}
		return new HeightGrid(name, verticalCrsId, $"{source} ({num7} x {num8} nodes)", num, num3, num5, num6, num7, num8, array4);
	}

	private static double[]? Tokens(string line)
	{
		string[] array = line.Split(new char[3] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries);
		double[] array2 = new double[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			if (!double.TryParse(array[i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out array2[i]))
			{
				return null;
			}
		}
		return array2;
	}

	public static IEnumerable<string> SearchFolders()
	{
		string environmentVariable = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
		if (!string.IsNullOrEmpty(environmentVariable))
		{
			yield return environmentVariable;
		}
		yield return Path.Combine(AppContext.BaseDirectory, "Data");
		yield return AppContext.BaseDirectory;
		yield return Path.Combine(Directory.GetCurrentDirectory(), "Data");
	}

	/// <summary>
	/// A grid by name. The names of the grids that come with Terra (RAF20, RAC23, EGM96) are always served from the program itself (hash-checked at build time), never from a file that happens to
	/// carry the name in a data folder. Any other name is looked up in the grid folders; the height system of such a grid is the one of the catalogue when the file IS the catalogue's file
	/// (same SHA-256), otherwise the one the file states itself, otherwise unknown (never a country's: QC10-04, QC10-15).
	/// </summary>
	public static HeightGrid? TryLoadDefault(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		if (Embedded.TryGetValue(name, out (string, string) value2))
		{
			return LoadEmbedded(name, value2);
		}
		foreach (string item in SearchFolders())
		{
			if (!Directory.Exists(item))
			{
				continue;
			}
			string[] array = new string[4]
			{
				name + ".tif",
				name + ".gtx",
				name + ".mnt",
				name + ".txt"
			};
			foreach (string path in array)
			{
				string path2 = Path.Combine(item, path);
				if (File.Exists(path2))
				{
					HeightGrid found = FromFile(path2, UnknownVertical, name);
					GeoidGrid listed = GeoidCatalog.ByFile(Path.GetFileName(path2)) ?? GeoidCatalog.ByFile(name);
					if (listed != null && listed.VerticalCrs.Length > 0 && string.Equals(listed.Sha256, found.Sha256, StringComparison.OrdinalIgnoreCase))
					{
						return found.WithVertical(listed.VerticalCrs);
					}
					return found;
				}
			}
		}
		return null;
	}

	private static HeightGrid? LoadEmbedded(string name, (string Resource, string VerticalCrs) value)
	{
		using (Stream stream = typeof(HeightGrid).Assembly.GetManifestResourceStream(value.Resource))
		{
			if (stream == null)
			{
				return null;
			}
			MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			memoryStream.Position = 0L;
			string sha = Compat.ToHexString(Compat.Sha256(memoryStream.ToArray())).ToLowerInvariant();
			memoryStream.Position = 0L;
			return FromGeoTiff(memoryStream, value.VerticalCrs, name, sha);
		}
	}
}
