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

namespace Terra.IO;

public static class BreakLineIO
{
	private sealed class GeoAcc
	{
		public List<BreakLine> Res = new List<BreakLine>();

		public HashSet<string> Names = new HashSet<string>();
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static List<BreakLine> Read(string path, string modelCrs = "", string? assumeCrs = null)
	{
		string path2 = path;
		string modelCrs2 = modelCrs;
		string assumeCrs2 = assumeCrs;
		return ReaderGuard.Run("break line", path2, () => ReadCore(path2, modelCrs2, assumeCrs2));
	}

	private static List<BreakLine> ReadCore(string path, string modelCrs, string? assumeCrs)
	{
		if (!File.Exists(path))
		{
			throw new TerraException(TinMessages.E181(Path.GetFileName(path), "the file does not exist"));
		}
		if (IsShapefile(path))
		{
			return FromShapefile(path, modelCrs, assumeCrs);
		}
		string text = File.ReadAllText(path);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
		string text2 = text.TrimStart();
		if (text2.StartsWith("{") || text2.StartsWith("["))
		{
			return FromGeoJson(text, fileNameWithoutExtension);
		}
		if (text2.StartsWith("LINESTRING", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("MULTILINESTRING", StringComparison.OrdinalIgnoreCase))
		{
			return FromWkt(text, fileNameWithoutExtension);
		}
		return FromCsv(text, fileNameWithoutExtension);
	}

	private static bool IsShapefile(string path)
	{
		if (string.Equals(Path.GetExtension(path), ".shp", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		byte[] array = new byte[4];
		using FileStream fileStream = File.OpenRead(path);
		return fileStream.Read(array, 0, 4) == 4 && array[0] == 0 && array[1] == 0 && array[2] == 39 && array[3] == 10;
	}

	public static List<BreakLine> FromShapefile(string shpPath, string modelCrs = "", string? assumeCrs = null)
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(shpPath);
		List<(int, double[])> list = ParseShapefileParts(File.ReadAllBytes(shpPath), fileNameWithoutExtension);
		List<string> list2 = ReadDbfNames(Path.ChangeExtension(shpPath, ".dbf"), (list.Count != 0) ? (list.Max<(int, double[])>(((int rec, double[] xy) p) => p.rec) + 1) : 0);
		string path = Path.ChangeExtension(shpPath, ".prj");
		IAoiCrs aoiCrs;
		if (!string.IsNullOrWhiteSpace(assumeCrs))
		{
			aoiCrs = AoiCrsResolver.FromName(assumeCrs, modelCrs) ?? throw new TerraException(TinMessages.E181(fileNameWithoutExtension, "the coordinate system '" + assumeCrs + "' is not supported"));
		}
		else if (File.Exists(path))
		{
			string text = File.ReadAllText(path);
			aoiCrs = AoiCrsResolver.FromPrj(text, modelCrs) ?? throw new TerraException(TinMessages.E181(fileNameWithoutExtension, "the coordinate system of the .prj file is not supported (" + ((text.Length > 80) ? text.Substring(0, 80) : text) + "); re-project the file or pass the CRS explicitly"));
		}
		else
		{
			aoiCrs = AoiCrsResolver.Guess(list.SelectMany<(int, double[]), (double, double)>(((int rec, double[] xy) p) => PairsOf(p.xy)), modelCrs) ?? throw new TerraException(TinMessages.E181(fileNameWithoutExtension, "there is no .prj file and the coordinates fit neither the model CRS nor longitude/latitude; add the .prj file"));
		}
		List<BreakLine> list3 = new List<BreakLine>();
		HashSet<string> hashSet = new HashSet<string>();
		int num = 0;
		foreach (var item3 in list)
		{
			int item = item3.Item1;
			double[] item2 = item3.Item2;
			double[] array = new double[item2.Length];
			for (int i = 0; i + 1 < item2.Length; i += 2)
			{
				if (!aoiCrs.TryToLambert93(item2[i], item2[i + 1], out var x, out var y))
				{
					throw new TerraException(TinMessages.E181(fileNameWithoutExtension, $"a coordinate of record {item + 1} cannot be converted from {aoiCrs.Name}"));
				}
				array[i] = x;
				array[i + 1] = y;
			}
			string text2 = ((item < list2.Count && !string.IsNullOrWhiteSpace(list2[item])) ? list2[item] : fileNameWithoutExtension);
			string text3 = text2;
			if (!hashSet.Add(text3))
			{
				do
				{
					int num2 = ++num;
					text3 = text2 + "_" + num2.ToString(Inv);
				}
				while (!hashSet.Add(text3));
			}
			list3.Add(new BreakLine
			{
				Name = text3,
				XY = array
			});
		}
		if (list3.Count == 0)
		{
			throw new TerraException(TinMessages.E181(fileNameWithoutExtension, "no line with at least two points was found in the shapefile"));
		}
		return list3;
	}

	private static IEnumerable<(double, double)> PairsOf(double[] xy)
	{
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			yield return (xy[i], xy[i + 1]);
		}
	}

	private static List<(int rec, double[] xy)> ParseShapefileParts(byte[] b, string stem)
	{
		if (b.Length < 100 || BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(0)) != 9994)
		{
			throw new TerraException(TinMessages.E181(stem, "this is not a shapefile (bad file code)"));
		}
		long num = 2L * (long)BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(24));
		if (num > b.Length)
		{
			throw new TerraException(TinMessages.E181(stem, $"the shapefile is truncated (header says {num} bytes, the file has {b.Length})"));
		}
		long num2 = Math.Min(b.Length, num);
		List<(int, double[])> list = new List<(int, double[])>();
		int num3 = 100;
		int num4 = 0;
		while (num3 + 8 <= num2)
		{
			long num5 = 2L * (long)BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(num3 + 4));
			num3 += 8;
			if (num5 < 4 || num3 + num5 > num2)
			{
				throw new TerraException(TinMessages.E181(stem, $"record {num4 + 1} runs past the end of the file"));
			}
			int num6 = num3;
			num3 += (int)num5;
			int num7 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(num6));
			bool flag;
			switch (num7)
			{
			case 0:
				num4++;
				continue;
			case 3:
			case 5:
			case 13:
			case 15:
			case 23:
			case 25:
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				if (num5 < 44)
				{
					throw new TerraException(TinMessages.E181(stem, $"record {num4 + 1} is truncated"));
				}
				int num8 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(num6 + 36));
				int num9 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(num6 + 40));
				if (num8 < 0 || num9 < 0 || 44 + 4L * (long)num8 + 16L * (long)num9 > num5)
				{
					throw new TerraException(TinMessages.E181(stem, $"record {num4 + 1} is corrupt (part or point count)"));
				}
				int num10 = 44 + 4 * num8;
				for (int i = 0; i < num8; i++)
				{
					int num11 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(num6 + 44 + 4 * i));
					int num12 = ((i + 1 < num8) ? BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(num6 + 44 + 4 * (i + 1))) : num9);
					if (num11 < 0 || num12 < num11 || num12 > num9)
					{
						throw new TerraException(TinMessages.E181(stem, $"record {num4 + 1} has a corrupt part table"));
					}
					int num13 = num12 - num11;
					if (num13 >= 2)
					{
						double[] array = new double[2 * num13];
						for (int j = 0; j < num13; j++)
						{
							array[2 * j] = Compat.ReadDoubleLittleEndian(b.AsSpan(num6 + num10 + 16 * (num11 + j)));
							array[2 * j + 1] = Compat.ReadDoubleLittleEndian(b.AsSpan(num6 + num10 + 16 * (num11 + j) + 8));
						}
						if (array.Any((double v) => !Compat.IsFinite(v)))
						{
							throw new TerraException(TinMessages.E181(stem, $"record {num4 + 1} has a non-finite coordinate"));
						}
						list.Add((num4, array));
					}
				}
			}
			else
			{
				switch (num7)
				{
				case 1:
				case 8:
				case 11:
				case 18:
				case 21:
				case 28:
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (!flag)
				{
					throw new TerraException(TinMessages.E181(stem, $"shape type {num7} (record {num4 + 1}) is not a line; use PolyLine records"));
				}
			}
			num4++;
		}
		return list;
	}

	private static List<string> ReadDbfNames(string dbfPath, int records)
	{
		List<string> list = new List<string>();
		try
		{
			if (!File.Exists(dbfPath))
			{
				return list;
			}
			byte[] array = File.ReadAllBytes(dbfPath);
			if (array.Length < 33)
			{
				return list;
			}
			int num = (int)BinaryPrimitives.ReadUInt32LittleEndian(array.AsSpan(4));
			int num2 = BinaryPrimitives.ReadUInt16LittleEndian(array.AsSpan(8));
			int num3 = BinaryPrimitives.ReadUInt16LittleEndian(array.AsSpan(10));
			int num4 = 1;
			int num5 = -1;
			int num6 = 0;
			for (int i = 32; i + 32 <= num2 && array[i] != 13; i += 32)
			{
				string text = Encoding.ASCII.GetString(array, i, 11).TrimEnd('\0', ' ');
				int num7 = array[i + 16];
				if (num5 < 0 && array[i + 11] == 67 && (text.Equals("NAME", StringComparison.OrdinalIgnoreCase) || text.Equals("LABEL", StringComparison.OrdinalIgnoreCase)))
				{
					num5 = num4;
					num6 = num7;
				}
				num4 += num7;
			}
			if (num5 < 0)
			{
				return list;
			}
			for (int j = 0; j < num && j < records; j++)
			{
				long num8 = num2 + (long)j * (long)num3 + num5;
				if (num8 + num6 <= array.Length)
				{
					list.Add(Encoding.UTF8.GetString(array, (int)num8, num6).TrimEnd('\0', ' ').Trim());
					continue;
				}
				break;
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			list.Clear();
		}
		return list;
	}

	public static List<BreakLine> FromCsv(string text, string stem = "line")
	{
		List<BreakLine> res = new List<BreakLine>();
		List<double> cur = new List<double>();
		string name = stem;
		int i = 0;
		string[] array = text.Split('\n');
		for (int j = 0; j < array.Length; j++)
		{
			string text2 = array[j].Trim();
			if (text2.Length == 0)
			{
				Flush();
				continue;
			}
			if (text2.StartsWith("#"))
			{
				Flush();
				string text3 = text2.TrimStart('#').Trim();
				if (text3.Length > 0)
				{
					name = text3;
					i = 0;
				}
				continue;
			}
			string[] array2 = text2.Split(new char[4] { ',', ';', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length < 2 || !double.TryParse(array2[0], NumberStyles.Float, Inv, out var result) || !double.TryParse(array2[1], NumberStyles.Float, Inv, out var result2))
			{
				if (cur.Count != 0 || res.Count != 0 || array2.Length < 2)
				{
					throw new TerraException(TinMessages.E181(stem, "cannot read the coordinates in '" + text2 + "'"));
				}
			}
			else
			{
				cur.Add(result);
				cur.Add(result2);
			}
		}
		Flush();
		if (res.Count == 0)
		{
			throw new TerraException(TinMessages.E181(stem, "no line with at least two points was found"));
		}
		return res;
		void Flush()
		{
			if (cur.Count >= 4)
			{
				res.Add(new BreakLine
				{
					Name = ((i == 0 && res.Count == 0) ? name : $"{name}_{++i}"),
					XY = cur.ToArray()
				});
			}
			cur.Clear();
		}
	}

	public static List<BreakLine> FromWkt(string text, string stem = "line")
	{
		List<BreakLine> list = new List<BreakLine>();
		int num = 0;
		foreach (Match item in Regex.Matches(text, "\\(([^()]*)\\)", RegexOptions.CultureInvariant))
		{
			List<double> list2 = new List<double>();
			string[] array = item.Groups[1].Value.Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (array2.Length >= 2)
				{
					list2.Add(double.Parse(array2[0], Inv));
					list2.Add(double.Parse(array2[1], Inv));
				}
			}
			if (list2.Count >= 4)
			{
				list.Add(new BreakLine
				{
					Name = ((num == 0) ? stem : $"{stem}_{num}"),
					XY = list2.ToArray()
				});
			}
			num++;
		}
		if (list.Count == 0)
		{
			throw new TerraException(TinMessages.E181(stem, "no LINESTRING with two points found"));
		}
		return list;
	}

	public static List<BreakLine> FromGeoJson(string json, string stem = "line")
	{
		GeoAcc geoAcc = new GeoAcc();
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		if (jsonDocument.RootElement.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
			{
				Walk(geoAcc, item, stem);
			}
		}
		else
		{
			Walk(geoAcc, jsonDocument.RootElement, stem);
		}
		if (geoAcc.Res.Count == 0)
		{
			throw new TerraException(TinMessages.E181(stem, "no line geometry found in the GeoJSON"));
		}
		return geoAcc.Res;
	}

	private static void Line(GeoAcc acc, JsonElement coords, string name, bool closed = false)
	{
		List<double> list = new List<double>();
		foreach (JsonElement item in coords.EnumerateArray())
		{
			list.Add(item[0].GetDouble());
			list.Add(item[1].GetDouble());
		}
		if (list.Count >= 4)
		{
			bool flag = !acc.Names.Add(name);
			acc.Res.Add(new BreakLine
			{
				Name = (flag ? (name + "_" + acc.Res.Count.ToString(Inv)) : name),
				XY = list.ToArray(),
				Closed = closed
			});
		}
	}

	private static void Geom(GeoAcc acc, JsonElement g, string name)
	{
		switch (g.GetProperty("type").GetString() ?? "")
		{
		case "LineString":
			Line(acc, g.GetProperty("coordinates"), name);
			break;
		case "MultiLineString":
		{
			foreach (JsonElement item in g.GetProperty("coordinates").EnumerateArray())
			{
				Line(acc, item, name);
			}
			break;
		}
		case "Polygon":
		{
			foreach (JsonElement item2 in g.GetProperty("coordinates").EnumerateArray())
			{
				Line(acc, item2, name);
			}
			break;
		}
		case "MultiPolygon":
		{
			foreach (JsonElement item3 in g.GetProperty("coordinates").EnumerateArray())
			{
				foreach (JsonElement item4 in item3.EnumerateArray())
				{
					Line(acc, item4, name);
				}
			}
			break;
		}
		case "GeometryCollection":
		{
			foreach (JsonElement item5 in g.GetProperty("geometries").EnumerateArray())
			{
				Geom(acc, item5, name);
			}
			break;
		}
		}
	}

	private static void Walk(GeoAcc acc, JsonElement e, string stem)
	{
		JsonElement value;
		string text = (e.TryGetProperty("type", out value) ? (value.GetString() ?? "") : "");
		if (text == "FeatureCollection")
		{
			foreach (JsonElement item in e.GetProperty("features").EnumerateArray())
			{
				Walk(acc, item, stem);
			}
			return;
		}
		if (text == "Feature")
		{
			string name = stem;
			if (e.TryGetProperty("properties", out var value2) && value2.ValueKind == JsonValueKind.Object)
			{
				string[] array = new string[4] { "name", "Name", "NAME", "id" };
				foreach (string propertyName in array)
				{
					if (value2.TryGetProperty(propertyName, out var value3) && value3.ValueKind == JsonValueKind.String)
					{
						name = value3.GetString() ?? stem;
						break;
					}
				}
			}
			if (e.TryGetProperty("geometry", out var value4) && value4.ValueKind == JsonValueKind.Object)
			{
				Geom(acc, value4, name);
			}
		}
		else if (text.Length > 0)
		{
			Geom(acc, e, stem);
		}
	}
}
