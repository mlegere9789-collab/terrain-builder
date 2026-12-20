using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;

namespace Terra.IO;

public static class AoiImport
{
	private static Msg Err(string code, string text, string ev, string fix = "Check the file.")
	{
		return new Msg(code, Severity.Block, text, ev, fix);
	}

	public static AoiImportResult Load(string path, string? assumeCrs = null, string modelCrs = "")
	{
		string path2 = path;
		string assumeCrs2 = assumeCrs;
		string modelCrs2 = modelCrs;
		return ReaderGuard.Run("area-of-interest", path2, () => LoadCore(path2, assumeCrs2, modelCrs2));
	}

	private static AoiImportResult LoadCore(string path, string? assumeCrs = null, string modelCrs = "")
	{
		if (!File.Exists(path))
		{
			throw new TerraException(Err("E170", "The boundary file does not exist.", path));
		}
		string text = Path.GetExtension(path).ToLowerInvariant();
		byte[] array = new byte[4];
		using (FileStream fileStream = File.OpenRead(path))
		{
			fileStream.Read(array, 0, 4);
		}
		if (!(text == ".shp") && (array[0] != 0 || array[1] != 0 || array[2] != 39 || array[3] != 10))
		{
			return LoadGeoJson(File.ReadAllText(path), assumeCrs, path, modelCrs);
		}
		return LoadShapefile(path, assumeCrs, modelCrs);
	}

	public static AoiImportResult LoadShapefile(string path, string? assumeCrs = null, string modelCrs = "")
	{
		List<Msg> msgs;
		List<AoiShape2> list = ParseShapefile(File.ReadAllBytes(path), out msgs, Path.GetFileNameWithoutExtension(path));
		string path2 = Path.ChangeExtension(path, ".prj");
		IAoiCrs aoiCrs = null;
		string note;
		if (!string.IsNullOrWhiteSpace(assumeCrs))
		{
			aoiCrs = AoiCrsResolver.FromName(assumeCrs, modelCrs) ?? throw new TerraException(Err("E171", "The coordinate system '" + assumeCrs + "' is not supported for boundary import.", assumeCrs, "Use an EPSG code (for example EPSG:4326 for longitude/latitude, or the code of the coordinate system of the model)."));
			note = "assumed " + aoiCrs.Name;
		}
		else if (File.Exists(path2))
		{
			string text = File.ReadAllText(path2);
			aoiCrs = AoiCrsResolver.FromPrj(text, modelCrs) ?? throw new TerraException(Err("E171", "The shapefile's coordinate system is not supported for boundary import.", (text.Length > 120) ? text.Substring(0, 120) : text, "Re-project the boundary to the coordinate system of the model (" + modelCrs + ") or to WGS 84, or pass the CRS explicitly."));
			note = ".prj: " + aoiCrs.Name;
		}
		else
		{
			aoiCrs = AoiCrsResolver.Guess(list.SelectMany((AoiShape2 s) => s.Rings.SelectMany((AoiRing r) => Pairs(r.XY))), modelCrs) ?? throw new TerraException(Err("E171", "No .prj file and the coordinates fit neither the coordinate system of the model nor longitude/latitude.", path, "Provide a .prj file or pass the CRS explicitly."));
			note = "no .prj: " + aoiCrs.Name;
			msgs.Add(new Msg("W360", Severity.Warn, "The shapefile has no .prj file; the coordinate system was guessed from the numbers.", aoiCrs.Name, "Add the .prj file or pass the CRS explicitly."));
		}
		return Finish(list, aoiCrs, note, "shapefile", msgs);
	}

	private static IEnumerable<(double, double)> Pairs(double[] xy)
	{
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			yield return (xy[i], xy[i + 1]);
		}
	}

	public static List<AoiShape2> ParseShapefile(byte[] b, out List<Msg> msgs, string baseName = "AOI")
	{
		byte[] b2 = b;
		msgs = new List<Msg>();
		if (b2.Length < 100 || BinaryPrimitives.ReadInt32BigEndian(b2.AsSpan(0)) != 9994)
		{
			throw new TerraException(Err("E172", "This is not a shapefile (bad file code).", baseName));
		}
		int num = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(28));
		if (num != 1000)
		{
			throw new TerraException(Err("E172", "Unsupported shapefile version.", num.ToString(CultureInfo.InvariantCulture)));
		}
		long num2 = 2L * (long)BinaryPrimitives.ReadInt32BigEndian(b2.AsSpan(24));
		if (num2 > b2.Length)
		{
			throw new TerraException(Err("E172", "The shapefile is truncated.", $"header says {num2} bytes, file has {b2.Length}", "Copy the file again."));
		}
		long num3 = Math.Min(b2.Length, num2);
		List<AoiShape2> list = new List<AoiShape2>();
		List<double> list2 = new List<double>();
		int num4 = 100;
		int num5 = 0;
		while (num4 + 8 <= num3)
		{
			int value = BinaryPrimitives.ReadInt32BigEndian(b2.AsSpan(num4));
			long num6 = 2L * (long)BinaryPrimitives.ReadInt32BigEndian(b2.AsSpan(num4 + 4));
			num4 += 8;
			if (num6 < 4 || num4 + num6 > num3)
			{
				throw new TerraException(Err("E172", "A record of the shapefile runs past the end of the file.", $"record {value}"));
			}
			int cb = num4;
			num4 += (int)num6;
			num5++;
			int num7 = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(cb));
			if (!BitConverter.IsLittleEndian)
			{
				throw new PlatformNotSupportedException("big-endian host");
			}
			switch (num7)
			{
			case 1:
			case 11:
			case 21:
				if (num6 < 20)
				{
					throw new TerraException(Err("E172", "Truncated point record.", $"record {value}"));
				}
				list2.Add(D(4));
				list2.Add(D(12));
				break;
			case 8:
			case 18:
			case 28:
			{
				if (num6 < 40)
				{
					throw new TerraException(Err("E172", "Truncated multipoint record.", $"record {value}"));
				}
				int num12 = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(cb + 36));
				if (num12 < 0 || 40 + 16L * (long)num12 > num6)
				{
					throw new TerraException(Err("E172", "Corrupt multipoint record.", $"record {value}"));
				}
				for (int l = 0; l < num12; l++)
				{
					list2.Add(D(40 + 16 * l));
					list2.Add(D(48 + 16 * l));
				}
				break;
			}
			case 3:
			case 5:
			case 13:
			case 15:
			case 23:
			case 25:
			{
				if (num6 < 44)
				{
					throw new TerraException(Err("E172", "Truncated polyline/polygon record.", $"record {value}"));
				}
				int num8 = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(cb + 36));
				int num9 = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(cb + 40));
				if (num8 < 0 || num9 < 0 || 44 + 4L * (long)num8 + 16L * (long)num9 > num6)
				{
					throw new TerraException(Err("E172", "Corrupt polyline/polygon record.", $"record {value}"));
				}
				int[] array = new int[num8 + 1];
				for (int i = 0; i < num8; i++)
				{
					array[i] = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(cb + 44 + 4 * i));
				}
				array[num8] = num9;
				int num10 = 44 + 4 * num8;
				List<AoiRing> list3 = new List<AoiRing>();
				bool flag = ((num7 == 5 || num7 == 15 || num7 == 25) ? true : false);
				bool flag2 = flag;
				for (int j = 0; j < num8; j++)
				{
					if (array[j] < 0 || array[j + 1] < array[j] || array[j + 1] > num9)
					{
						throw new TerraException(Err("E172", "Corrupt part table.", $"record {value}"));
					}
					int num11 = array[j + 1] - array[j];
					double[] array2 = new double[2 * num11];
					for (int k = 0; k < num11; k++)
					{
						array2[2 * k] = D(num10 + 16 * (array[j] + k));
						array2[2 * k + 1] = D(num10 + 16 * (array[j] + k) + 8);
					}
					if (flag2)
					{
						list3.Add(new AoiRing(array2, SignedArea(array2) > 0.0));
						continue;
					}
					bool flag3 = num11 >= 4 && array2[0] == array2[2 * num11 - 2] && array2[1] == array2[2 * num11 - 1];
					if (num11 < 3 || (!flag3 && num11 < 3))
					{
						msgs.Add(new Msg("W331", Severity.Warn, "A line with fewer than three vertices cannot bound an area and was ignored.", $"record {value} part {j}", ""));
						continue;
					}
					if (!flag3)
					{
						msgs.Add(new Msg("W362", Severity.Warn, "An open line was closed with a straight segment to form a boundary.", $"record {value} part {j}", "Digitise a closed outline to avoid this."));
					}
					list3.Add(new AoiRing(array2, IsHole: false));
				}
				if (list3.Count > 0)
				{
					list.Add(new AoiShape2($"{baseName}_{num5}", list3, flag2 ? "Polygon" : "PolyLine"));
				}
				break;
			}
			default:
				throw new TerraException(Err("E172", $"Unsupported shape type {num7} in the shapefile.", $"record {value}", "Use Polygon, PolyLine, Point or MultiPoint records."));
			case 0:
				break;
			}
			double D(int off)
			{
				return BitConverter.ToDouble(b2, cb + off);
			}
		}
		if (list2.Count > 0)
		{
			double[] array3 = ConvexHull(list2.ToArray());
			if (array3 == null)
			{
				throw new TerraException(Err("E173", "The points in the file are collinear or too few to bound an area.", $"{list2.Count / 2} points"));
			}
			list.Add(new AoiShape2(baseName + "_hull", new AoiRing[1]
			{
				new AoiRing(array3, IsHole: false)
			}, "Points"));
			msgs.Add(new Msg("W333", Severity.Info, $"The area is the convex hull of the {list2.Count / 2} point(s) in the file.", "", ""));
		}
		if (list.Count == 0)
		{
			throw new TerraException(Err("E173", "The file contains no polygon, closed line or point set.", baseName));
		}
		return list;
	}

	public static double SignedArea(double[] xy)
	{
		double num = 0.0;
		int num2 = xy.Length / 2;
		int num3 = 0;
		int num4 = num2 - 1;
		while (num3 < num2)
		{
			num += xy[2 * num4] * xy[2 * num3 + 1] - xy[2 * num3] * xy[2 * num4 + 1];
			num4 = num3++;
		}
		return num / 2.0;
	}

	private static double[]? ConvexHull(double[] xy)
	{
		List<(double, double)> list = (from p in Pairs(xy).Distinct()
			orderby p.Item1, p.Item2
			select p).ToList();
		if (list.Count < 3)
		{
			return null;
		}
		List<(double, double)> list2 = new List<(double, double)>();
		foreach (var item in list)
		{
			while (list2.Count >= 2)
			{
				if (!(Cross(list2[list2.Count - 2], list2[list2.Count - 1], item) <= 0.0))
				{
					break;
				}
				list2.RemoveAt(list2.Count - 1);
			}
			list2.Add(item);
		}
		int num = list2.Count + 1;
		for (int num2 = list.Count - 2; num2 >= 0; num2--)
		{
			while (list2.Count >= num)
			{
				if (!(Cross(list2[list2.Count - 2], list2[list2.Count - 1], list[num2]) <= 0.0))
				{
					break;
				}
				list2.RemoveAt(list2.Count - 1);
			}
			list2.Add(list[num2]);
		}
		list2.RemoveAt(list2.Count - 1);
		if (list2.Count >= 3)
		{
			return list2.SelectMany(((double, double) p) => new double[2] { p.Item1, p.Item2 }).ToArray();
		}
		return null;
		static double Cross((double, double) o, (double, double) a, (double, double) b)
		{
			return (a.Item1 - o.Item1) * (b.Item2 - o.Item2) - (a.Item2 - o.Item2) * (b.Item1 - o.Item1);
		}
	}

	public static AoiImportResult LoadGeoJson(string json, string? assumeCrs = null, string name = "AOI", string modelCrs = "")
	{
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
			{
				AllowTrailingCommas = true,
				CommentHandling = JsonCommentHandling.Skip
			});
		}
		catch (JsonException ex)
		{
			throw new TerraException(Err("E172", "This is not valid GeoJSON.", ex.Message));
		}
		using (jsonDocument)
		{
			JsonElement rootElement = jsonDocument.RootElement;
			List<Msg> msgs = new List<Msg>();
			List<AoiShape2> shapes = new List<AoiShape2>();
			List<double> loose = new List<double>();
			string baseName = Path.GetFileNameWithoutExtension(name);
			IAoiCrs aoiCrs = null;
			string note = "";
			JsonElement value;
			if (!string.IsNullOrWhiteSpace(assumeCrs))
			{
				aoiCrs = AoiCrsResolver.FromName(assumeCrs, modelCrs) ?? throw new TerraException(Err("E171", "The coordinate system '" + assumeCrs + "' is not supported for boundary import.", assumeCrs, "Use an EPSG code (for example EPSG:4326 for longitude/latitude, or the code of the coordinate system of the model)."));
				note = "assumed " + aoiCrs.Name;
			}
			else if (rootElement.ValueKind == JsonValueKind.Object && rootElement.TryGetProperty("crs", out value))
			{
				JsonElement value2;
				JsonElement value3;
				string text = ((value.TryGetProperty("properties", out value2) && value2.TryGetProperty("name", out value3)) ? (value3.GetString() ?? "") : "");
				aoiCrs = AoiCrsResolver.FromName(text, modelCrs) ?? throw new TerraException(Err("E171", "The GeoJSON coordinate system is not supported for boundary import.", text, "Use an EPSG code, or WGS 84 (EPSG:4326)."));
				note = "crs member: " + aoiCrs.Name;
			}
			int counter = 0;
			JsonElement value4;
			string text2 = ((rootElement.ValueKind == JsonValueKind.Object && rootElement.TryGetProperty("type", out value4)) ? (value4.GetString() ?? "") : "");
			if (text2 == "FeatureCollection")
			{
				foreach (JsonElement item in rootElement.GetProperty("features").EnumerateArray())
				{
					Feature(item);
				}
			}
			else if (text2 == "Feature")
			{
				Feature(rootElement);
			}
			else
			{
				Geometry(rootElement, baseName);
			}
			if (loose.Count > 0)
			{
				double[] xY = ConvexHull(loose.ToArray()) ?? throw new TerraException(Err("E173", "The points in the file are collinear or too few to bound an area.", $"{loose.Count / 2} points"));
				shapes.Add(new AoiShape2(baseName + "_hull", new AoiRing[1]
				{
					new AoiRing(xY, IsHole: false)
				}, "Points"));
				msgs.Add(new Msg("W333", Severity.Info, $"The area is the convex hull of the {loose.Count / 2} point(s) in the file.", "", ""));
			}
			if (shapes.Count == 0)
			{
				throw new TerraException(Err("E173", "The file contains no polygon, closed line or point set.", baseName));
			}
			if (aoiCrs == null)
			{
				List<(double, double)> list = shapes.SelectMany((AoiShape2 s) => s.Rings.SelectMany((AoiRing r) => Pairs(r.XY))).ToList();
				if (list.All(((double, double) p) => Math.Abs(p.Item1) <= 180.0 && Math.Abs(p.Item2) <= 90.0))
				{
					aoiCrs = AoiCrsResolver.FromEpsg(4326, modelCrs);
					note = "GeoJSON default (RFC 7946): " + aoiCrs.Name;
				}
				else
				{
					aoiCrs = AoiCrsResolver.Guess(list, modelCrs) ?? throw new TerraException(Err("E171", "The coordinates are neither longitude/latitude nor in the coordinate system of the model.", baseName, "Add a crs member or pass the CRS explicitly."));
					note = "no crs member, coordinates too large for longitude/latitude: " + aoiCrs.Name;
					msgs.Add(new Msg("W361", Severity.Warn, "The GeoJSON file has no crs member and its coordinates are not degrees; they were taken as the coordinate system of the model.", aoiCrs.Name, "Add a crs member or pass the CRS explicitly."));
				}
			}
			return Finish(shapes, aoiCrs, note, "GeoJSON", msgs);
			void Feature(JsonElement f)
			{
				string label3 = baseName;
				if (f.TryGetProperty("properties", out var value7) && value7.ValueKind == JsonValueKind.Object)
				{
					string[] array3 = new string[5] { "name", "Name", "NAME", "nom", "id" };
					foreach (string propertyName in array3)
					{
						if (value7.TryGetProperty(propertyName, out var value8) && value8.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value8.GetString()))
						{
							label3 = value8.GetString();
							break;
						}
					}
				}
				if (f.TryGetProperty("geometry", out var value9))
				{
					Geometry(value9, label3);
				}
			}
			void Geometry(JsonElement g, string label)
			{
				string label2 = label;
				if (g.ValueKind == JsonValueKind.Object && g.TryGetProperty("type", out var value5))
				{
					string text3 = value5.GetString() ?? "";
					if (text3 == "GeometryCollection")
					{
						foreach (JsonElement item2 in g.GetProperty("geometries").EnumerateArray())
						{
							Geometry(item2, label2);
						}
						return;
					}
					if (g.TryGetProperty("coordinates", out var value6))
					{
						switch (text3)
						{
						case "Polygon":
							shapes.Add(Poly(value6));
							break;
						case "MultiPolygon":
						{
							foreach (JsonElement item3 in value6.EnumerateArray())
							{
								shapes.Add(Poly(item3));
							}
							break;
						}
						case "LineString":
						{
							double[] array2 = Ring(value6);
							if (array2.Length >= 6)
							{
								if (array2[0] != array2[^2] || array2[1] != array2[^1])
								{
									msgs.Add(new Msg("W362", Severity.Warn, "An open line was closed with a straight segment to form a boundary.", label2, ""));
								}
								shapes.Add(new AoiShape2($"{label2}_{++counter}", new AoiRing[1]
								{
									new AoiRing(array2, IsHole: false)
								}, "PolyLine"));
							}
							break;
						}
						case "MultiLineString":
						{
							foreach (JsonElement item4 in value6.EnumerateArray())
							{
								double[] array = Ring(item4);
								if (array.Length >= 6)
								{
									shapes.Add(new AoiShape2($"{label2}_{++counter}", new AoiRing[1]
									{
										new AoiRing(array, IsHole: false)
									}, "PolyLine"));
								}
							}
							break;
						}
						case "Point":
							loose.Add(value6[0].GetDouble());
							loose.Add(value6[1].GetDouble());
							break;
						case "MultiPoint":
						{
							foreach (JsonElement item5 in value6.EnumerateArray())
							{
								loose.Add(item5[0].GetDouble());
								loose.Add(item5[1].GetDouble());
							}
							break;
						}
						}
					}
				}
				AoiShape2 Poly(JsonElement rings)
				{
					List<AoiRing> list3 = new List<AoiRing>();
					int num = 0;
					foreach (JsonElement item6 in rings.EnumerateArray())
					{
						list3.Add(new AoiRing(Ring(item6), num++ > 0));
					}
					return new AoiShape2($"{label2}_{++counter}", list3, "Polygon");
				}
			}
		}
		static double[] Ring(JsonElement r)
		{
			List<double> list2 = new List<double>();
			foreach (JsonElement item7 in r.EnumerateArray())
			{
				list2.Add(item7[0].GetDouble());
				list2.Add(item7[1].GetDouble());
			}
			return list2.ToArray();
		}
	}

	private static AoiImportResult Finish(List<AoiShape2> shapes, IAoiCrs crs, string note, string format, List<Msg> msgs)
	{
		IAoiCrs crs2 = crs;
		List<Aoi> list = new List<Aoi>();
		foreach (AoiShape2 s in shapes)
		{
			List<AoiRing> outers = s.Rings.Where((AoiRing r) => !r.IsHole).ToList();
			List<AoiRing> source = s.Rings.Where((AoiRing r) => r.IsHole).ToList();
			if (outers.Count == 0)
			{
				outers = source.Take(1).ToList();
				source = source.Skip(1).ToList();
				msgs.Add(new Msg("W363", Severity.Warn, "A polygon had only counter-clockwise rings; the first was taken as the outline.", s.Name, ""));
			}
			for (int i = 0; i < outers.Count; i++)
			{
				double[] o = Convert(outers[i].XY, crs2, s.Name);
				List<double[]> list2 = (from h in source
					where InsideRing(o, Convert(h.XY, crs2, s.Name))
					select Convert(h.XY, crs2, s.Name)).ToList();
				if (outers.Count > 1)
				{
					list2 = list2.Where((double[] h) => (from x in outers
						select Convert(x.XY, crs2, s.Name) into oo
						where InsideRing(oo, h)
						orderby Math.Abs(SignedArea(oo))
						select oo).First().SequenceEqual(o)).ToList();
				}
				string text = ((outers.Count == 1) ? s.Name : $"{s.Name}.{i + 1}");
				list.Add(Aoi.Polygon(Bridge(o, list2), text));
				if (list2.Count > 0)
				{
					msgs.Add(new Msg("W335", Severity.Info, $"Polygon {text} has {list2.Count} hole(s); they are excluded from the area (bridged outline).", text, ""));
				}
			}
		}
		return new AoiImportResult(list, msgs, note, format);
	}

	private static double[] Convert(double[] xy, IAoiCrs crs, string label)
	{
		int num = xy.Length / 2;
		if (num > 1 && xy[0] == xy[2 * num - 2] && xy[1] == xy[2 * num - 1])
		{
			num--;
		}
		double[] array = new double[2 * num];
		for (int i = 0; i < num; i++)
		{
			if (!crs.TryToLambert93(xy[2 * i], xy[2 * i + 1], out var x, out var y))
			{
				throw new TerraException(Err("E171", "A coordinate cannot be converted to the coordinate system of the model.", $"{label}: {xy[2 * i]}, {xy[2 * i + 1]}", "Check the coordinate system."));
			}
			array[2 * i] = x;
			array[2 * i + 1] = y;
		}
		return array;
	}

	private static bool InsideRing(double[] ring, double[] test)
	{
		double num = test[0];
		double num2 = test[1];
		bool flag = false;
		int num3 = ring.Length / 2;
		int num4 = 0;
		int num5 = num3 - 1;
		while (num4 < num3)
		{
			double num6 = ring[2 * num4];
			double num7 = ring[2 * num4 + 1];
			double num8 = ring[2 * num5];
			double num9 = ring[2 * num5 + 1];
			if (num7 > num2 != num9 > num2 && num < (num8 - num6) * (num2 - num7) / (num9 - num7) + num6)
			{
				flag = !flag;
			}
			num5 = num4++;
		}
		return flag;
	}

	public static double[] Bridge(double[] outer, IReadOnlyList<double[]> holes)
	{
		if (holes.Count == 0)
		{
			return outer;
		}
		List<double> list = new List<double>();
		list.Add(outer[0]);
		list.Add(outer[1]);
		foreach (double[] hole in holes)
		{
			int num = hole.Length / 2;
			for (int i = 0; i < num; i++)
			{
				list.Add(hole[2 * i]);
				list.Add(hole[2 * i + 1]);
			}
			list.Add(hole[0]);
			list.Add(hole[1]);
			list.Add(outer[0]);
			list.Add(outer[1]);
		}
		for (int j = 1; j < outer.Length / 2; j++)
		{
			list.Add(outer[2 * j]);
			list.Add(outer[2 * j + 1]);
		}
		return list.ToArray();
	}
}
