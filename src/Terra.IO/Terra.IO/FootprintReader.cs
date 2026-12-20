using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public static class FootprintReader
{
	private enum CoordinateMode
	{
		Unknown,
		Lambert93,
		Geographic,
		Other
	}

	public const long MaxFileBytes = 268435456L;

	public static List<FootprintPolygon> Read(string path, string modelCrs = "")
	{
		string path2 = path;
		string modelCrs2 = modelCrs;
		return ReaderGuard.Run("footprint", path2, () => ReadCore(path2, modelCrs2));
	}

	private static List<FootprintPolygon> ReadCore(string path, string modelCrs = "")
	{
		if (!File.Exists(path))
		{
			throw new TerraException(StyleE703(path + " does not exist"));
		}
		if (new FileInfo(path).Length > 268435456)
		{
			throw new TerraException(StyleE703("file larger than 256 MB"));
		}
		switch (Path.GetExtension(path).ToLowerInvariant())
		{
		case ".shp":
			return ReadShapefile(path, modelCrs);
		case ".geojson":
		case ".json":
			return ReadGeoJson(File.ReadAllText(path), modelCrs);
		default:
			throw new TerraException(StyleE703("unsupported extension '" + Path.GetExtension(path) + "' (use .geojson, .json or .shp)"));
		}
	}

	private static Msg StyleE703(string why)
	{
		return new Msg("E703", Severity.Block, "The footprint file cannot be read.", why, "Use a GeoJSON or Shapefile with polygon footprints, with a crs member or a .prj file, or in the coordinate system of the model.");
	}

	public static List<FootprintPolygon> ReadGeoJson(string json, string modelCrs = "")
	{
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
			{
				MaxDepth = 64,
				CommentHandling = JsonCommentHandling.Disallow,
				AllowTrailingCommas = false
			});
		}
		catch (JsonException ex)
		{
			throw new TerraException(StyleE703("not valid JSON: " + ex.Message));
		}
		using (jsonDocument)
		{
			JsonElement rootElement = jsonDocument.RootElement;
			CoordinateMode coordinateMode = CoordinateMode.Unknown;
			IAoiCrs aoiCrs = null;
			if (rootElement.ValueKind == JsonValueKind.Object && rootElement.TryGetProperty("crs", out var value) && value.ValueKind == JsonValueKind.Object)
			{
				JsonElement value2;
				JsonElement value3;
				string text = ((value.TryGetProperty("properties", out value2) && value2.ValueKind == JsonValueKind.Object && value2.TryGetProperty("name", out value3) && value3.ValueKind == JsonValueKind.String) ? value3.GetString() : "");
				coordinateMode = ClassifyCrsName(text);
				if (coordinateMode == CoordinateMode.Other || !ModelCrs.IsLambert93(modelCrs))
				{
					aoiCrs = AoiCrsResolver.FromName(text, modelCrs);
					if (aoiCrs == null)
					{
						throw new TerraException(StyleE703("coordinate system '" + text + "' is not known to the CRS library"));
					}
				}
			}
			List<(FootprintPolygon, bool)> list = new List<(FootprintPolygon, bool)>();
			int count = 0;
			Collect(rootElement, new Dictionary<string, string>(), list, ref count);
			if (list.Count == 0)
			{
				throw new TerraException(StyleE703("no polygon found"));
			}
			bool flag = coordinateMode switch
			{
				CoordinateMode.Unknown => LooksGeographic(list.Select<(FootprintPolygon, bool), FootprintPolygon>(((FootprintPolygon p, bool geographic) l) => l.p)), 
				CoordinateMode.Geographic => true, 
				_ => false, 
			};
			IAoiCrs conv = aoiCrs ?? (flag ? AoiCrsResolver.FromEpsg(4326, modelCrs) : null);
			return list.Select<(FootprintPolygon, bool), FootprintPolygon>(((FootprintPolygon p, bool geographic) l, int i) => Finish(l.p, conv, i)).ToList();
		}
	}

	private static CoordinateMode ClassifyCrsName(string name)
	{
		string text = name.ToUpperInvariant();
		// the name must say Lambert-93 (or the code 2154): any other "Lambert" (Lambert II, a state-plane or provincial Lambert, Lambert azimuthal ...) is another system and goes through the CRS library
		if (text.EndsWith("EPSG::2154") || text == "EPSG:2154" || text.EndsWith("EPSG:2154") || System.Text.RegularExpressions.Regex.IsMatch(text, "LAMBERT[-_ ]?93", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
		{
			return CoordinateMode.Lambert93;
		}
		if (text.EndsWith("CRS84") || text.EndsWith("EPSG::4326") || text == "EPSG:4326" || text.EndsWith("EPSG::4258") || text == "EPSG:4258" || text.EndsWith("EPSG:4326"))
		{
			return CoordinateMode.Geographic;
		}
		return CoordinateMode.Other;
	}

	private static bool LooksGeographic(IEnumerable<FootprintPolygon> polys)
	{
		foreach (FootprintPolygon poly in polys)
		{
			(double, double)[] outer = poly.Outer;
			for (int i = 0; i < outer.Length; i++)
			{
				(double, double) tuple = outer[i];
				if (Math.Abs(tuple.Item1) > 180.0 || Math.Abs(tuple.Item2) > 90.0)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static FootprintPolygon Finish(FootprintPolygon p, IAoiCrs? conv, int index)
	{
		IAoiCrs conv2 = conv;
		(double, double)[] outer = Orient(p.Outer.Select(Map).ToArray(), ccw: true);
		List<(double, double)[]> holes = p.Holes.Select(((double x, double y)[] h) => Orient(h.Select(Map).ToArray(), ccw: false)).ToList();
		return new FootprintPolygon
		{
			Name = ((p.Name.Length > 0) ? p.Name : $"Footprint {index + 1}"),
			Outer = outer,
			Holes = holes,
			Properties = p.Properties
		};
		(double x, double y) Map((double x, double y) c)
		{
			if (conv2 == null || !conv2.TryToLambert93(c.x, c.y, out var x, out var y))
			{
				if (conv2 == null)
				{
					return c;
				}
				throw new TerraException(StyleE703("a coordinate cannot be converted to the model coordinate system"));
			}
			return (x: x, y: y);
		}
	}

	internal static (double x, double y)[] Orient((double x, double y)[] ring, bool ccw)
	{
		List<(double, double)> list = ring.ToList();
		if (list.Count > 1)
		{
			(double, double) tuple = list[0];
			(double, double) tuple2 = list[list.Count - 1];
			if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2)
			{
				list.RemoveAt(list.Count - 1);
			}
		}
		if (list.Count < 3)
		{
			throw new TerraException(StyleE703("a ring has fewer than three distinct corners"));
		}
		if (FootprintPolygon.SignedArea(list.ToArray()) > 0.0 != ccw)
		{
			list.Reverse();
		}
		return list.ToArray();
	}

	private static void Collect(JsonElement e, Dictionary<string, string> props, List<(FootprintPolygon, bool)> list, ref int count)
	{
		if (++count > 1000000)
		{
			throw new TerraException(StyleE703("too many geometries"));
		}
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("type", out var value) || value.ValueKind != JsonValueKind.String)
		{
			return;
		}
		switch (value.GetString())
		{
		case "FeatureCollection":
		{
			if (!e.TryGetProperty("features", out var value7) || value7.ValueKind != JsonValueKind.Array)
			{
				break;
			}
			{
				foreach (JsonElement item in value7.EnumerateArray())
				{
					Collect(item, props, list, ref count);
				}
				break;
			}
		}
		case "Feature":
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			if (e.TryGetProperty("properties", out var value4) && value4.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item2 in value4.EnumerateObject())
				{
					dictionary[item2.Name] = ((item2.Value.ValueKind == JsonValueKind.String) ? item2.Value.GetString() : item2.Value.ToString());
				}
			}
			if (e.TryGetProperty("geometry", out var value5))
			{
				Collect(value5, dictionary, list, ref count);
			}
			break;
		}
		case "GeometryCollection":
		{
			if (!e.TryGetProperty("geometries", out var value3) || value3.ValueKind != JsonValueKind.Array)
			{
				break;
			}
			{
				foreach (JsonElement item3 in value3.EnumerateArray())
				{
					Collect(item3, props, list, ref count);
				}
				break;
			}
		}
		case "Polygon":
		{
			if (e.TryGetProperty("coordinates", out var value6))
			{
				list.Add((FromRings(ReadRings(value6), props), false));
			}
			break;
		}
		case "MultiPolygon":
		{
			if (!e.TryGetProperty("coordinates", out var value8) || value8.ValueKind != JsonValueKind.Array)
			{
				break;
			}
			{
				foreach (JsonElement item4 in value8.EnumerateArray())
				{
					list.Add((FromRings(ReadRings(item4), props), false));
				}
				break;
			}
		}
		case "LineString":
		{
			if (!e.TryGetProperty("coordinates", out var value2))
			{
				break;
			}
			(double, double)[] array = ReadRing(value2);
			if (array.Length >= 4)
			{
				(double, double) tuple = array[0];
				(double, double) tuple2 = array[^1];
				if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2)
				{
					list.Add((FromRings(new List<(double, double)[]> { array }, props), false));
				}
			}
			break;
		}
		}
	}

	private static FootprintPolygon FromRings(List<(double x, double y)[]> rings, Dictionary<string, string> props)
	{
		if (rings.Count == 0)
		{
			throw new TerraException(StyleE703("a polygon has no ring"));
		}
		string name = "";
		string[] array = new string[8] { "name", "NAME", "nom", "NOM", "id", "ID", "cleabs", "batiment_id" };
		foreach (string key in array)
		{
			if (props.TryGetValue(key, out string value))
			{
				name = value;
				break;
			}
		}
		return new FootprintPolygon
		{
			Name = name,
			Outer = rings[0],
			Holes = rings.Skip(1).ToList(),
			Properties = new Dictionary<string, string>(props)
		};
	}

	private static List<(double x, double y)[]> ReadRings(JsonElement e)
	{
		if (e.ValueKind != JsonValueKind.Array)
		{
			throw new TerraException(StyleE703("polygon coordinates are not an array"));
		}
		return e.EnumerateArray().Select(ReadRing).ToList();
	}

	private static (double x, double y)[] ReadRing(JsonElement e)
	{
		if (e.ValueKind != JsonValueKind.Array)
		{
			throw new TerraException(StyleE703("ring coordinates are not an array"));
		}
		List<(double, double)> list = new List<(double, double)>();
		foreach (JsonElement item in e.EnumerateArray())
		{
			if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() < 2)
			{
				throw new TerraException(StyleE703("a position needs at least x and y"));
			}
			double @double = item[0].GetDouble();
			double double2 = item[1].GetDouble();
			if (!Compat.IsFinite(@double) || !Compat.IsFinite(double2))
			{
				throw new TerraException(StyleE703("a coordinate is not finite"));
			}
			list.Add((@double, double2));
		}
		return list.ToArray();
	}

	public static List<FootprintPolygon> ReadShapefile(string shpPath, string modelCrs = "")
	{
		byte[] array = File.ReadAllBytes(shpPath);
		if (array.Length < 100 || BinaryPrimitives.ReadInt32BigEndian(array) != 9994)
		{
			throw new TerraException(StyleE703("not a shapefile (bad file code)"));
		}
		long num = (long)BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(24)) * 2L;
		if (num > array.Length)
		{
			throw new TerraException(StyleE703($"the file is truncated ({array.Length} bytes, header says {num})"));
		}
		IAoiCrs aoiCrs = null;
		string path = Path.ChangeExtension(shpPath, ".prj");
		if (File.Exists(path))
		{
			string text = File.ReadAllText(path);
			string text2 = text.ToUpperInvariant();
			bool flag = ModelCrs.IsLambert93(modelCrs);
			if (text2.Contains("PROJCS"))
			{
				bool flag2 = text2.Contains("LAMBERT_93") || text2.Contains("LAMBERT-93") || (text2.Contains("RGF93") && text2.Contains("LAMBERT")) || text2.Contains("2154");
				if (!(flag && flag2))
				{
					aoiCrs = AoiCrsResolver.FromPrj(text, modelCrs);
					if (aoiCrs == null)
					{
						throw new TerraException(StyleE703(flag ? "the .prj declares a projected system that is neither Lambert-93 nor known to the CRS library" : "the .prj declares a system the CRS library cannot convert"));
					}
				}
			}
			else if (text2.Contains("GEOGCS"))
			{
				aoiCrs = AoiCrsResolver.FromPrj(text, modelCrs) ?? AoiCrsResolver.FromEpsg(4326, modelCrs);
			}
		}
		List<Dictionary<string, string>> all;
		List<string> list = ReadDbfNames(Path.ChangeExtension(shpPath, ".dbf"), out all);
		List<FootprintPolygon> list2 = new List<FootprintPolygon>();
		int num2 = 100;
		int num3 = 0;
		while (num2 + 8 <= num)
		{
			int num4 = BinaryPrimitives.ReadInt32BigEndian(array.AsSpan(num2 + 4)) * 2;
			int num5 = num2 + 8;
			if (num4 < 4 || num5 + num4 > array.Length)
			{
				throw new TerraException(StyleE703($"record {num3 + 1} runs past the end of the file"));
			}
			int type = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num5));
			bool flag3;
			switch (type)
			{
			case 3:
			case 5:
			case 13:
			case 15:
			case 23:
			case 25:
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			if (flag3)
			{
				int num6 = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num5 + 36));
				int num7 = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num5 + 40));
				if (num6 < 0 || num7 < 0 || num6 > 1000000 || num7 > 50000000 || 44 + 4L * (long)num6 + 16L * (long)num7 > num4)
				{
					throw new TerraException(StyleE703($"record {num3 + 1} has inconsistent part/point counts"));
				}
				int[] array2 = new int[num6];
				for (int i = 0; i < num6; i++)
				{
					array2[i] = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num5 + 44 + 4 * i));
				}
				int num8 = num5 + 44 + 4 * num6;
				List<(double, double)[]> list3 = new List<(double, double)[]>();
				for (int j = 0; j < num6; j++)
				{
					int num9 = array2[j];
					int num10 = ((j + 1 < num6) ? array2[j + 1] : num7);
					if (num9 < 0 || num10 > num7 || num10 - num9 < 3)
					{
						continue;
					}
					(double, double)[] array3 = new(double, double)[num10 - num9];
					for (int k = num9; k < num10; k++)
					{
						array3[k - num9] = (BitConverter.ToDouble(array, num8 + 16 * k), BitConverter.ToDouble(array, num8 + 16 * k + 8));
					}
					int num11 = type;
					if ((num11 == 3 || num11 == 13 || num11 == 23) ? true : false)
					{
						(double, double) tuple = array3[0];
						(double, double) tuple2 = array3[^1];
						if (tuple.Item1 != tuple2.Item1 || tuple.Item2 != tuple2.Item2)
						{
							continue;
						}
					}
					list3.Add(array3);
				}
				string text3 = ((list != null && num3 < list.Count) ? list[num3] : "");
				Dictionary<string, string> properties = ((all != null && num3 < all.Count) ? all[num3] : new Dictionary<string, string>());
				List<(double, double)[]> list4 = list3.Where(delegate((double x, double y)[] r)
				{
					bool flag4 = FootprintPolygon.SignedArea(r) <= 0.0;
					if (!flag4)
					{
						int num13 = type;
						bool flag5 = ((num13 == 3 || num13 == 13 || num13 == 23) ? true : false);
						flag4 = flag5;
					}
					return flag4;
				}).ToList();
				List<(double, double)[]> list5 = list3.Except(list4).ToList();
				if (list4.Count == 0 && list3.Count > 0)
				{
					list4 = list3;
					list5 = new List<(double, double)[]>();
				}
				List<((double, double)[], List<(double, double)[]>)> list6 = list4.Select(((double x, double y)[] o) => (outer: o, holes: new List<(double, double)[]>())).ToList();
				foreach ((double, double)[] h in list5)
				{
					((double, double)[], List<(double, double)[]>) tuple3 = list6.FirstOrDefault<((double, double)[], List<(double, double)[]>)>((((double x, double y)[] outer, List<(double, double)[]> holes) m) => FootprintPolygon.InRing(m.outer, h[0].Item1, h[0].Item2));
					if (tuple3.Item1 != null)
					{
						tuple3.Item2.Add(h);
					}
				}
				int num12 = 0;
				foreach (var item in list6)
				{
					list2.Add(Finish(new FootprintPolygon
					{
						Name = ((list6.Count > 1 && text3.Length > 0) ? $"{text3}.{++num12}" : text3),
						Outer = item.Item1,
						Holes = item.Item2,
						Properties = properties
					}, aoiCrs, list2.Count));
				}
			}
			else if (type != 0)
			{
				throw new TerraException(StyleE703($"record {num3 + 1}: shape type {type} is not a polygon"));
			}
			num2 = num5 + num4;
			num3++;
		}
		if (list2.Count == 0)
		{
			throw new TerraException(StyleE703("no polygon found"));
		}
		return list2;
	}

	public static List<string>? ReadDbfNames(string dbfPath, out List<Dictionary<string, string>>? all)
	{
		all = null;
		if (!File.Exists(dbfPath))
		{
			return null;
		}
		byte[] array = File.ReadAllBytes(dbfPath);
		if (array.Length < 33)
		{
			return null;
		}
		int num = (int)BinaryPrimitives.ReadUInt32LittleEndian(array.AsSpan(4));
		int num2 = BinaryPrimitives.ReadUInt16LittleEndian(array.AsSpan(8));
		int num3 = BinaryPrimitives.ReadUInt16LittleEndian(array.AsSpan(10));
		if (num2 < 33 || num3 < 1 || num2 + (long)num * (long)num3 > array.Length)
		{
			return null;
		}
		List<(string, int, int)> list = new List<(string, int, int)>();
		int num4 = 1;
		for (int i = 32; i + 32 <= num2 && array[i] != 13; i += 32)
		{
			string item = Encoding.ASCII.GetString(array, i, 11).TrimEnd('\0', ' ');
			int num5 = array[i + 16];
			list.Add((item, num4, num5));
			num4 += num5;
		}
		string[] pref = new string[5] { "NAME", "NOM", "ID", "CLEABS", "BATIMENT_ID" };
		(string, int, int) tuple = list.FirstOrDefault<(string, int, int)>(((string name, int off, int len) f) => pref.Contains(f.name.ToUpperInvariant()));
		List<string> list2 = new List<string>();
		all = new List<Dictionary<string, string>>();
		for (int j = 0; j < num; j++)
		{
			int num6 = num2 + j * num3;
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			foreach (var item2 in list)
			{
				dictionary[item2.Item1] = Encoding.UTF8.GetString(array, num6 + item2.Item2, item2.Item3).Trim('\0', ' ');
			}
			all.Add(dictionary);
			list2.Add((tuple.Item1 != null) ? dictionary[tuple.Item1] : "");
		}
		return list2;
	}
}
