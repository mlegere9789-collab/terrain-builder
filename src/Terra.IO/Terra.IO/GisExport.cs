using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public static class GisExport
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public const string PrjLambert93 = "PROJCS[\"RGF93_v1_Lambert_93\",GEOGCS[\"GCS_RGF_1993_v1\",DATUM[\"D_RGF_1993_v1\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic\"],PARAMETER[\"false_easting\",700000.0],PARAMETER[\"false_northing\",6600000.0],PARAMETER[\"central_meridian\",3.0],PARAMETER[\"standard_parallel_1\",49.0],PARAMETER[\"standard_parallel_2\",44.0],PARAMETER[\"latitude_of_origin\",46.5],UNIT[\"Meter\",1.0]]";

	private static string R(double d)
	{
		return d.ToString("R", Inv);
	}

	private static bool ModelCrsIsL93(string? crs)
	{
		if (!string.IsNullOrWhiteSpace(crs))
		{
			return ModelCrs.IsLambert93(crs);
		}
		return true;
	}

	public static List<string> WriteShapefile(string path, IReadOnlyList<GisLine> lines, string crs = "", string? credit = null, Action<string>? note = null)
	{
		string text = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".", Path.GetFileNameWithoutExtension(path));
		List<GisLine> list = lines.Where((GisLine l) => l.Points.Count >= 2).ToList();
		foreach (GisLine item in list)
		{
			foreach (var point in item.Points)
			{
				if (!Compat.IsFinite(point.x) || !Compat.IsFinite(point.y) || !Compat.IsFinite(point.z))
				{
					throw new TerraException(new Msg("E610", Severity.Block, "A contour vertex is not a finite number; the shapefile was not written.", "", "Check the surface for invalid heights."));
				}
			}
		}
		double xmin = double.MaxValue;
		double ymin = double.MaxValue;
		double xmax = double.MinValue;
		double ymax = double.MinValue;
		double zmin = double.MaxValue;
		double zmax = double.MinValue;
		foreach (GisLine item2 in list)
		{
			foreach (var point2 in item2.Points)
			{
				xmin = Math.Min(xmin, point2.x);
				xmax = Math.Max(xmax, point2.x);
				ymin = Math.Min(ymin, point2.y);
				ymax = Math.Max(ymax, point2.y);
				zmin = Math.Min(zmin, point2.z);
				zmax = Math.Max(zmax, point2.z);
			}
		}
		if (list.Count == 0)
		{
			xmin = (ymin = (xmax = (ymax = (zmin = (zmax = 0.0)))));
		}
		List<byte[]> list2 = new List<byte[]>();
		foreach (GisLine item3 in list)
		{
			int count = item3.Points.Count;
			double v2 = item3.Points.Min(((double x, double y, double z) p) => p.x);
			double v3 = item3.Points.Max(((double x, double y, double z) p) => p.x);
			double v4 = item3.Points.Min(((double x, double y, double z) p) => p.y);
			double v5 = item3.Points.Max(((double x, double y, double z) p) => p.y);
			double v6 = item3.Points.Min(((double x, double y, double z) p) => p.z);
			double v7 = item3.Points.Max(((double x, double y, double z) p) => p.z);
			byte[] b = new byte[48 + 16 * count + 16 + 8 * count];
			int o = 0;
			I(13);
			Dd(v2);
			Dd(v4);
			Dd(v3);
			Dd(v5);
			I(1);
			I(count);
			I(0);
			foreach (var point3 in item3.Points)
			{
				Dd(point3.x);
				Dd(point3.y);
			}
			Dd(v6);
			Dd(v7);
			foreach (var point4 in item3.Points)
			{
				Dd(point4.z);
			}
			list2.Add(b);
			void Dd(double v)
			{
				Compat.WriteDoubleLittleEndian(b.AsSpan(o), v);
				o += 8;
			}
			void I(int v)
			{
				BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(o), v);
				o += 4;
			}
		}
		long num = 100 + list2.Sum((byte[] c) => 8L + (long)c.Length);
		long totalBytes2 = 100 + 8L * (long)list2.Count;
		if (num > int.MaxValue)
		{
			throw new TerraException(new Msg("E611", Severity.Block, "The shapefile would exceed 2 GB.", "", "Use a larger contour interval or a smaller area."));
		}
		using (FileStream fileStream = new FileStream(text + ".shp", FileMode.Create))
		{
			using FileStream fileStream2 = new FileStream(text + ".shx", FileMode.Create);
			fileStream.Write(Header(num));
			fileStream2.Write(Header(totalBytes2));
			long num2 = 100L;
			byte[] array = new byte[8];
			for (int i = 0; i < list2.Count; i++)
			{
				BinaryPrimitives.WriteInt32BigEndian(array, i + 1);
				BinaryPrimitives.WriteInt32BigEndian(array.AsSpan(4), list2[i].Length / 2);
				fileStream.Write(array);
				fileStream.Write(list2[i]);
				byte[] array2 = new byte[8];
				BinaryPrimitives.WriteInt32BigEndian(array2, (int)(num2 / 2));
				BinaryPrimitives.WriteInt32BigEndian(array2.AsSpan(4), list2[i].Length / 2);
				fileStream2.Write(array2);
				num2 += 8 + list2[i].Length;
			}
		}
		WriteDbf(text + ".dbf", list, (credit == null) ? null : Credit.Ascii(credit));
		if (!ModelCrsIsL93(crs) && !CrsWkt.IsResolvable(crs))
		{
			note?.Invoke($"the coordinate system '{crs}' is not in the CRS library: {Path.GetFileName(text)}.prj is a local (unnamed) system, which GIS software reads as unknown; give the file a coordinate system there");
		}
		File.WriteAllText(text + ".prj", ModelCrsIsL93(crs) ? "PROJCS[\"RGF93_v1_Lambert_93\",GEOGCS[\"GCS_RGF_1993_v1\",DATUM[\"D_RGF_1993_v1\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic\"],PARAMETER[\"false_easting\",700000.0],PARAMETER[\"false_northing\",6600000.0],PARAMETER[\"central_meridian\",3.0],PARAMETER[\"standard_parallel_1\",49.0],PARAMETER[\"standard_parallel_2\",44.0],PARAMETER[\"latitude_of_origin\",46.5],UNIT[\"Meter\",1.0]]" : CrsWkt.ToEsriWkt(crs), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.WriteAllText(text + ".cpg", "UTF-8", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return new List<string>
		{
			text + ".shp",
			text + ".shx",
			text + ".dbf",
			text + ".prj",
			text + ".cpg"
		};
		byte[] Header(long totalBytes)
		{
			byte[] array3 = new byte[100];
			BinaryPrimitives.WriteInt32BigEndian(array3, 9994);
			BinaryPrimitives.WriteInt32BigEndian(array3.AsSpan(24), (int)(totalBytes / 2));
			BinaryPrimitives.WriteInt32LittleEndian(array3.AsSpan(28), 1000);
			BinaryPrimitives.WriteInt32LittleEndian(array3.AsSpan(32), 13);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(36), xmin);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(44), ymin);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(52), xmax);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(60), ymax);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(68), zmin);
			Compat.WriteDoubleLittleEndian(array3.AsSpan(76), zmax);
			return array3;
		}
	}

	private static void WriteDbf(string path, List<GisLine> lines, string? credit = null)
	{
		if (credit != null && credit.Length > 254)
		{
			credit = credit.Substring(0, 254);
		}
		(string, int, int)[] array = ((credit != null) ? new(string, int, int)[4]
		{
			("ID", 9, 0),
			("ELEV", 14, 4),
			("INDEX", 1, 0),
			("SOURCE", credit.Length, 0)
		} : new(string, int, int)[3]
		{
			("ID", 9, 0),
			("ELEV", 14, 4),
			("INDEX", 1, 0)
		});
		int num = 1 + array.Sum(((string name, int len, int dec) f) => f.len);
		int num2 = 32 + 32 * array.Length + 1;
		using FileStream fileStream = new FileStream(path, FileMode.Create);
		byte[] array2 = new byte[32];
		array2[0] = 3;
		array2[1] = 126;
		array2[2] = 1;
		array2[3] = 1;
		BinaryPrimitives.WriteUInt32LittleEndian(array2.AsSpan(4), (uint)lines.Count);
		BinaryPrimitives.WriteUInt16LittleEndian(array2.AsSpan(8), (ushort)num2);
		BinaryPrimitives.WriteUInt16LittleEndian(array2.AsSpan(10), (ushort)num);
		fileStream.Write(array2);
		(string, int, int)[] array3 = array;
		for (int i = 0; i < array3.Length; i++)
		{
			(string, int, int) tuple = array3[i];
			byte[] array4 = new byte[32];
			Encoding.ASCII.GetBytes(tuple.Item1).CopyTo(array4, 0);
			array4[11] = (byte)((tuple.Item1 == "SOURCE") ? 67u : 78u);
			array4[16] = (byte)tuple.Item2;
			array4[17] = (byte)tuple.Item3;
			fileStream.Write(array4);
		}
		fileStream.WriteByte(13);
		for (int j = 0; j < lines.Count; j++)
		{
			fileStream.WriteByte(32);
			fileStream.Write(Encoding.ASCII.GetBytes((j + 1).ToString(Inv).PadLeft(9)));
			string text = lines[j].Elevation.ToString("F4", Inv).PadLeft(14);
			if (text.Length > 14)
			{
				throw new TerraException(new Msg("E612", Severity.Block, "An elevation does not fit the attribute table.", text, "Check the surface heights."));
			}
			fileStream.Write(Encoding.ASCII.GetBytes(text));
			fileStream.Write(Encoding.ASCII.GetBytes(lines[j].IsIndex ? "1" : "0"));
			if (credit != null)
			{
				fileStream.Write(Encoding.ASCII.GetBytes(credit));
			}
		}
		fileStream.WriteByte(26);
	}

	public static List<GisLine> ReadShapefile(string shpPath)
	{
		byte[] array = File.ReadAllBytes(shpPath);
		List<(double, bool)> list = new List<(double, bool)>();
		string path = Path.ChangeExtension(shpPath, ".dbf");
		if (File.Exists(path))
		{
			byte[] array2 = File.ReadAllBytes(path);
			int num = (int)BinaryPrimitives.ReadUInt32LittleEndian(array2.AsSpan(4));
			int num2 = BinaryPrimitives.ReadUInt16LittleEndian(array2.AsSpan(8));
			int num3 = BinaryPrimitives.ReadUInt16LittleEndian(array2.AsSpan(10));
			for (int i = 0; i < num; i++)
			{
				int num4 = num2 + i * num3 + 1 + 9;
				list.Add((double.Parse(Encoding.ASCII.GetString(array2, num4, 14).Trim(), Inv), array2[num4 + 14] == 49));
			}
		}
		List<GisLine> list2 = new List<GisLine>();
		int num5 = 100;
		int num6 = 0;
		while (num5 + 8 <= array.Length)
		{
			int num7 = BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(num5 + 4)) * 2;
			int num8 = num5 + 8;
			int num9 = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num8 + 40));
			int num10 = num8 + 44 + 4;
			int num11 = num10 + 16 * num9 + 16;
			List<(double, double, double)> list3 = new List<(double, double, double)>();
			for (int j = 0; j < num9; j++)
			{
				list3.Add((BitConverter.ToDouble(array, num10 + 16 * j), BitConverter.ToDouble(array, num10 + 16 * j + 8), BitConverter.ToDouble(array, num11 + 8 * j)));
			}
			double num12;
			bool flag;
			if (num6 < list.Count)
			{
				(num12, flag) = list[num6];
			}
			else
			{
				double item = list3[0].Item3;
				flag = false;
				num12 = item;
			}
			double elevation = num12;
			bool isIndex = flag;
			int closed;
			if (list3.Count > 2)
			{
				(double, double, double) tuple2 = list3[0];
				(double, double, double) tuple3 = list3[list3.Count - 1];
				closed = ((tuple2.Item1 == tuple3.Item1 && tuple2.Item2 == tuple3.Item2 && tuple2.Item3 == tuple3.Item3) ? 1 : 0);
			}
			else
			{
				closed = 0;
			}
			list2.Add(new GisLine(elevation, isIndex, list3, (byte)closed != 0));
			num5 = num8 + num7;
			num6++;
		}
		return list2;
	}

	/// <summary>
	/// A GeoJSON FeatureCollection of the lines. By default RFC 7946: positions are longitude, latitude (WGS 84, degrees) and height, there is no <c>crs</c> member and the system of the model is
	/// named in the foreign member <c>sourceCrs</c>. <see cref="GeoJsonCoordinates.Native"/> keeps the model's own coordinates with the old <c>crs</c> member and says in the file that it is not RFC 7946.
	/// </summary>
	public static string ToGeoJson(IReadOnlyList<GisLine> lines, string attribution = "", bool urnName = true, string crs = "", GeoJsonCoordinates coordinates = GeoJsonCoordinates.Wgs84)
	{
		GeoJsonSpace.Require(crs, coordinates);
		string text = GeoJsonSpace.Horizontal(crs);
		string text2 = Regex.Match(text, "(\\d{4,6})\\s*$", RegexOptions.CultureInvariant).Value;
		StringBuilder stringBuilder = new StringBuilder("{\"type\":\"FeatureCollection\",\"name\":\"" + ((coordinates == GeoJsonCoordinates.Native && text2.Length > 0) ? ("contours_EPSG" + text2) : "contours") + "\"");
		stringBuilder.Append(GeoJsonSpace.Members(crs, coordinates, urnName));
		stringBuilder.Append(',');
		if (attribution.Length > 0)
		{
			stringBuilder.Append("\"attribution\":").Append(JsonSerializer.Serialize(attribution)).Append(",\"license\":")
				.Append(JsonSerializer.Serialize(Credit.LicenceOf(attribution)))
				.Append(',');
		}
		stringBuilder.Append("\"features\":[");
		for (int i = 0; i < lines.Count; i++)
		{
			GisLine gisLine = lines[i];
			if (i > 0)
			{
				stringBuilder.Append(',');
			}
			stringBuilder.Append("{\"type\":\"Feature\",\"properties\":{\"id\":").Append(i + 1).Append(",\"elevation\":")
				.Append(R(gisLine.Elevation))
				.Append(",\"index\":")
				.Append(gisLine.IsIndex ? "true" : "false")
				.Append("},\"geometry\":{\"type\":\"LineString\",\"coordinates\":[");
			stringBuilder.Append(string.Join(",", gisLine.Points.Select(((double x, double y, double z) p) => GeoJsonSpace.Position(crs, coordinates, p.x, p.y, p.z))));
			stringBuilder.Append("]}}");
		}
		return stringBuilder.Append("]}").ToString();
	}

	public static void WriteGeoJson(string path, IReadOnlyList<GisLine> lines, string attribution = "", bool urnName = true, string crs = "", GeoJsonCoordinates coordinates = GeoJsonCoordinates.Wgs84)
	{
		File.WriteAllText(path, ToGeoJson(lines, attribution, urnName, crs, coordinates), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}
}
