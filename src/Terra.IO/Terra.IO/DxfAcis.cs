using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class DxfAcis
{
	public sealed record DxfInfo(string Version, int InsUnits, int SolidEntities, int Handles, IReadOnlyList<string> Errors, IReadOnlyList<string> SatLines, string EntityType);

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string D(double v)
	{
		return v.ToString("R", Inv);
	}

	public static string Encode(string line)
	{
		StringBuilder stringBuilder = new StringBuilder(line.Length + 8);
		string text = line.TrimEnd();
		foreach (char c in text)
		{
			switch (c)
			{
			case ' ':
				stringBuilder.Append(' ');
				break;
			case '_':
				stringBuilder.Append('@');
				break;
			case '@':
				stringBuilder.Append('_');
				break;
			case 'A':
			case 'B':
			case 'C':
			case 'D':
			case 'E':
			case 'F':
			case 'G':
			case 'H':
			case 'I':
			case 'J':
			case 'K':
			case 'L':
			case 'M':
			case 'N':
			case 'O':
			case 'P':
			case 'Q':
			case 'R':
			case 'S':
			case 'T':
			case 'U':
			case 'V':
			case 'W':
			case 'X':
			case 'Y':
			case 'Z':
			case '[':
			case '\\':
			case ']':
			case '^':
				stringBuilder.Append((char)(94 - (c - 65)));
				if (c == 'A')
				{
					stringBuilder.Append(' ');
				}
				break;
			default:
				stringBuilder.Append((char)(c ^ 0x5Fu));
				break;
			}
		}
		return stringBuilder.ToString();
	}

	public static string Decode(string text)
	{
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		bool flag = false;
		foreach (char c in text)
		{
			if (flag)
			{
				flag = false;
				continue;
			}
			switch (c)
			{
			case ' ':
				stringBuilder.Append(' ');
				break;
			case '@':
				stringBuilder.Append('_');
				break;
			case '_':
				stringBuilder.Append('@');
				break;
			case 'A':
			case 'B':
			case 'C':
			case 'D':
			case 'E':
			case 'F':
			case 'G':
			case 'H':
			case 'I':
			case 'J':
			case 'K':
			case 'L':
			case 'M':
			case 'N':
			case 'O':
			case 'P':
			case 'Q':
			case 'R':
			case 'S':
			case 'T':
			case 'U':
			case 'V':
			case 'W':
			case 'X':
			case 'Y':
			case 'Z':
			case '[':
			case '\\':
			case ']':
			case '^':
				stringBuilder.Append((char)(65 + (94 - c)));
				flag = c == '^';
				break;
			default:
				stringBuilder.Append((char)(c ^ 0x5Fu));
				break;
			}
		}
		return stringBuilder.ToString();
	}

	public static void Write(string path, MeshData mesh, ExportUnits? units = null, string layer = "TERRAIN", AcisOptions? opt = null, string comment = "")
	{
		if ((object)units == null)
		{
			units = ExportUnits.Meters;
		}
		string[] array = AcisSat.Write(mesh, opt);
		string text = (AcisSat.Read(array).Report.Closed ? "3DSOLID" : "BODY");
		StreamWriter w = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		long handle;
		try
		{
			handle = 256L;
			double num = double.MaxValue;
			double num2 = num;
			double num3 = num;
			double num4 = double.MinValue;
			double num5 = num4;
			double num6 = num4;
			foreach (int item in mesh.Triangles.Distinct())
			{
				double val = mesh.Vertices[3 * item];
				double val2 = mesh.Vertices[3 * item + 1];
				double val3 = mesh.Vertices[3 * item + 2];
				num = Math.Min(num, val);
				num2 = Math.Min(num2, val2);
				num3 = Math.Min(num3, val3);
				num4 = Math.Max(num4, val);
				num5 = Math.Max(num5, val2);
				num6 = Math.Max(num6, val3);
			}
			string v2 = H();
			G(0, "SECTION");
			G(2, "HEADER");
			G(9, "$ACADVER");
			G(1, "AC1015");
			G(9, "$ACADMAINTVER");
			Gi(70, 6L);
			G(9, "$DWGCODEPAGE");
			G(3, "ANSI_1252");
			G(9, "$INSBASE");
			Gd(10, 0.0);
			Gd(20, 0.0);
			Gd(30, 0.0);
			G(9, "$EXTMIN");
			Gd(10, num);
			Gd(20, num2);
			Gd(30, num3);
			G(9, "$EXTMAX");
			Gd(10, num4);
			Gd(20, num5);
			Gd(30, num6);
			G(9, "$LIMMIN");
			Gd(10, 0.0);
			Gd(20, 0.0);
			G(9, "$LIMMAX");
			Gd(10, 420.0);
			Gd(20, 297.0);
			G(9, "$LTSCALE");
			Gd(40, 1.0);
			G(9, "$TEXTSTYLE");
			G(7, "Standard");
			G(9, "$CLAYER");
			G(8, layer);
			G(9, "$CELTYPE");
			G(6, "ByLayer");
			G(9, "$CECOLOR");
			Gi(62, 256L);
			G(9, "$DISPSILH");
			Gi(70, 0L);
			G(9, "$LUNITS");
			Gi(70, 2L);
			G(9, "$LUPREC");
			Gi(70, 4L);
			G(9, "$AUNITS");
			Gi(70, 0L);
			G(9, "$AUPREC");
			Gi(70, 2L);
			G(9, "$HANDSEED");
			string value = "@@SEED@@";
			w.WriteLine("  5");
			w.WriteLine(value);
			G(9, "$TILEMODE");
			Gi(70, 1L);
			G(9, "$MEASUREMENT");
			Gi(70, (units.DxfInsUnits != 1 && units.DxfInsUnits != 2) ? 1 : 0);
			G(9, "$INSUNITS");
			Gi(70, units.DxfInsUnits);
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "CLASSES");
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "TABLES");
			TableHead("VPORT", "8", 1);
			G(0, "VPORT");
			G(5, "23");
			G(330, "8");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbViewportTableRecord");
			G(2, "*Active");
			Gi(70, 0L);
			Gd(10, 0.0);
			Gd(20, 0.0);
			Gd(11, 1.0);
			Gd(21, 1.0);
			Gd(12, (num + num4) / 2.0);
			Gd(22, (num2 + num5) / 2.0);
			Gd(13, 0.0);
			Gd(23, 0.0);
			Gd(14, 10.0);
			Gd(24, 10.0);
			Gd(15, 10.0);
			Gd(25, 10.0);
			Gd(16, 1.0);
			Gd(26, 1.0);
			Gd(36, 1.0);
			Gd(17, (num + num4) / 2.0);
			Gd(27, (num2 + num5) / 2.0);
			Gd(37, (num3 + num6) / 2.0);
			Gd(40, Math.Max(1.0, Math.Max(num5 - num2, (num4 - num) / 1.34) * 1.2));
			Gd(41, 1.34);
			Gd(42, 50.0);
			Gd(43, 0.0);
			Gd(44, 0.0);
			Gd(50, 0.0);
			Gd(51, 0.0);
			Gi(71, 0L);
			Gi(72, 1000L);
			Gi(73, 1L);
			Gi(74, 3L);
			Gi(75, 0L);
			Gi(76, 0L);
			Gi(77, 0L);
			Gi(78, 0L);
			G(0, "ENDTAB");
			TableHead("LTYPE", "2", 3);
			(string, string)[] array2 = new(string, string)[3]
			{
				("24", "ByBlock"),
				("25", "ByLayer"),
				("26", "Continuous")
			};
			for (int i = 0; i < array2.Length; i++)
			{
				var (v3, v4) = array2[i];
				G(0, "LTYPE");
				G(5, v3);
				G(330, "2");
				G(100, "AcDbSymbolTableRecord");
				G(100, "AcDbLinetypeTableRecord");
				G(2, v4);
				Gi(70, 0L);
				G(3, "");
				Gi(72, 65L);
				Gi(73, 0L);
				Gd(40, 0.0);
			}
			G(0, "ENDTAB");
			bool flag = layer != "0";
			TableHead("LAYER", "1", (!flag) ? 1 : 2);
			G(0, "LAYER");
			G(5, "27");
			G(330, "1");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbLayerTableRecord");
			G(2, "0");
			Gi(70, 0L);
			Gi(62, 7L);
			G(6, "Continuous");
			if (flag)
			{
				G(0, "LAYER");
				G(5, "28");
				G(330, "1");
				G(100, "AcDbSymbolTableRecord");
				G(100, "AcDbLayerTableRecord");
				G(2, layer);
				Gi(70, 0L);
				Gi(62, 7L);
				G(6, "Continuous");
			}
			G(0, "ENDTAB");
			TableHead("STYLE", "5", 1);
			G(0, "STYLE");
			G(5, "29");
			G(330, "5");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbTextStyleTableRecord");
			G(2, "Standard");
			Gi(70, 0L);
			Gd(40, 0.0);
			Gd(41, 1.0);
			Gd(50, 0.0);
			Gi(71, 0L);
			Gd(42, 2.5);
			G(3, "txt");
			G(4, "");
			G(0, "ENDTAB");
			TableHead("VIEW", "7", 0);
			G(0, "ENDTAB");
			TableHead("UCS", "6", 0);
			G(0, "ENDTAB");
			TableHead("APPID", "3", 1);
			G(0, "APPID");
			G(5, "2A");
			G(330, "3");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbRegAppTableRecord");
			G(2, "ACAD");
			Gi(70, 0L);
			G(0, "ENDTAB");
			TableHead("DIMSTYLE", "4", 1);
			G(100, "AcDbDimStyleTable");
			G(0, "DIMSTYLE");
			G(105, "2B");
			G(330, "4");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbDimStyleTableRecord");
			G(2, "Standard");
			Gi(70, 0L);
			G(0, "ENDTAB");
			TableHead("BLOCK_RECORD", "9", 2);
			G(0, "BLOCK_RECORD");
			G(5, "17");
			G(330, "9");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbBlockTableRecord");
			G(2, "*Model_Space");
			G(340, "1A");
			G(0, "BLOCK_RECORD");
			G(5, "1B");
			G(330, "9");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbBlockTableRecord");
			G(2, "*Paper_Space");
			G(340, "1E");
			G(0, "ENDTAB");
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "BLOCKS");
			(string, string, string, string)[] array3 = new(string, string, string, string)[2]
			{
				("18", "19", "17", "*Model_Space"),
				("1C", "1D", "1B", "*Paper_Space")
			};
			for (int i = 0; i < array3.Length; i++)
			{
				var (v5, v6, v7, v8) = array3[i];
				G(0, "BLOCK");
				G(5, v5);
				G(330, v7);
				G(100, "AcDbEntity");
				G(8, "0");
				G(100, "AcDbBlockBegin");
				G(2, v8);
				Gi(70, 0L);
				Gd(10, 0.0);
				Gd(20, 0.0);
				Gd(30, 0.0);
				G(3, v8);
				G(1, "");
				G(0, "ENDBLK");
				G(5, v6);
				G(330, v7);
				G(100, "AcDbEntity");
				G(8, "0");
				G(100, "AcDbBlockEnd");
			}
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "ENTITIES");
			G(0, text);
			G(5, v2);
			G(330, "17");
			G(100, "AcDbEntity");
			G(8, layer);
			G(100, "AcDbModelerGeometry");
			Gi(70, 1L);
			string[] array4 = array;
			for (int i = 0; i < array4.Length; i++)
			{
				string text2 = Encode(array4[i]);
				G(1, (text2.Length <= 255) ? text2 : text2.Substring(0, 255));
				for (int j = 255; j < text2.Length; j += 255)
				{
					G(3, text2.Substring(j, Math.Min(255, text2.Length - j)));
				}
			}
			if (text == "3DSOLID")
			{
				G(100, "AcDb3dSolid");
				G(350, "0");
			}
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "OBJECTS");
			G(0, "DICTIONARY");
			G(5, "A");
			G(330, "0");
			G(100, "AcDbDictionary");
			Gi(281, 1L);
			G(3, "ACAD_GROUP");
			G(350, "C");
			G(3, "ACAD_LAYOUT");
			G(350, "D");
			G(0, "DICTIONARY");
			G(5, "C");
			G(330, "A");
			G(100, "AcDbDictionary");
			Gi(281, 1L);
			G(0, "DICTIONARY");
			G(5, "D");
			G(330, "A");
			G(100, "AcDbDictionary");
			Gi(281, 1L);
			G(3, "Model");
			G(350, "1A");
			G(3, "Layout1");
			G(350, "1E");
			(string, string, string, int, int)[] array5 = new(string, string, string, int, int)[2]
			{
				("1A", "Model", "17", 1024, 0),
				("1E", "Layout1", "1B", 0, 1)
			};
			for (int i = 0; i < array5.Length; i++)
			{
				var (v9, v10, v11, num7, num8) = array5[i];
				G(0, "LAYOUT");
				G(5, v9);
				G(330, "D");
				G(100, "AcDbPlotSettings");
				G(1, "");
				G(4, "A3");
				G(6, "");
				Gd(40, 7.5);
				Gd(41, 20.0);
				Gd(42, 7.5);
				Gd(43, 20.0);
				Gd(44, 420.0);
				Gd(45, 297.0);
				Gd(46, 0.0);
				Gd(47, 0.0);
				Gd(48, 0.0);
				Gd(49, 0.0);
				Gd(140, 0.0);
				Gd(141, 0.0);
				Gd(142, 1.0);
				Gd(143, 1.0);
				Gi(70, num7);
				Gi(72, 1L);
				Gi(73, 0L);
				Gi(74, 5L);
				G(7, "");
				Gi(75, 16L);
				Gi(76, 0L);
				Gi(77, 2L);
				Gi(78, 300L);
				Gd(147, 1.0);
				Gd(148, 0.0);
				Gd(149, 0.0);
				G(100, "AcDbLayout");
				G(1, v10);
				Gi(70, 1L);
				Gi(71, num8);
				Gd(10, 0.0);
				Gd(20, 0.0);
				Gd(11, 420.0);
				Gd(21, 297.0);
				Gd(12, 0.0);
				Gd(22, 0.0);
				Gd(32, 0.0);
				Gd(14, num);
				Gd(24, num2);
				Gd(34, num3);
				Gd(15, num4);
				Gd(25, num5);
				Gd(35, num6);
				Gd(146, 0.0);
				Gd(13, 0.0);
				Gd(23, 0.0);
				Gd(33, 0.0);
				Gd(16, 1.0);
				Gd(26, 0.0);
				Gd(36, 0.0);
				Gd(17, 0.0);
				Gd(27, 1.0);
				Gd(37, 0.0);
				Gi(76, 1L);
				G(330, v11);
			}
			G(0, "ENDSEC");
			G(0, "EOF");
			w.Flush();
			w.Dispose();
			string contents = File.ReadAllText(path).Replace("@@SEED@@", handle.ToString("X", Inv));
			File.WriteAllText(path, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		finally
		{
			if (w != null)
			{
				((IDisposable)w).Dispose();
			}
		}
		void G(int code, string v)
		{
			w.WriteLine(code.ToString(Inv).PadLeft(3));
			w.WriteLine(v);
		}
		void Gd(int code, double v)
		{
			G(code, D(v));
		}
		void Gi(int code, long v)
		{
			G(code, v.ToString(Inv));
		}
		string H()
		{
			return handle++.ToString("X", Inv);
		}
		void TableHead(string name, string h, int count)
		{
			G(0, "TABLE");
			G(2, name);
			G(5, h);
			G(330, "0");
			G(100, "AcDbSymbolTable");
			Gi(70, count);
		}
	}

	public static List<(int code, string value)> ReadPairs(string path)
	{
		string[] array = File.ReadAllLines(path);
		List<(int, string)> list = new List<(int, string)>(array.Length / 2);
		for (int i = 0; i + 1 < array.Length; i += 2)
		{
			if (!int.TryParse(array[i].Trim(), NumberStyles.Integer, Inv, out var result))
			{
				throw new TerraException(FormatMessages.E433("DXF", $"line {i + 1} is not a group code: '{array[i]}'"));
			}
			list.Add((result, array[i + 1].TrimEnd('\r')));
		}
		return list;
	}

	public static DxfInfo Inspect(string path)
	{
		List<string> list = new List<string>();
		List<(int, string)> list2 = ReadPairs(path);
		string text = "";
		int result = -1;
		long num = -1L;
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<(string, string)> list3 = new List<(string, string)>();
		string text2 = "";
		List<string> list4 = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		string entityType = "";
		int num2 = 0;
		string text3 = "";
		List<string> list5 = new List<string>();
		for (int i = 0; i < list2.Count; i++)
		{
			var (num3, text4) = list2[i];
			if (num3 == 0)
			{
				if (flag && stringBuilder.Length >= 0)
				{
					list4.Add(Decode(stringBuilder.ToString()));
					stringBuilder.Clear();
					flag = false;
				}
				text3 = text4;
				if (text4 == "SECTION")
				{
					if (text2 != "")
					{
						list.Add("SECTION inside SECTION");
					}
					text2 = ((i + 1 < list2.Count) ? list2[i + 1].Item2 : "");
					list5.Add(text2);
				}
				else if (text4 == "ENDSEC")
				{
					if (text2 == "")
					{
						list.Add("ENDSEC without SECTION");
					}
					text2 = "";
				}
				else if (text4 == "EOF" && i != list2.Count - 1)
				{
					list.Add("data after EOF");
				}
				if (text2 == "ENTITIES" && (text4 == "3DSOLID" || text4 == "BODY"))
				{
					num2++;
					entityType = text4;
				}
				continue;
			}
			if (text2 == "HEADER")
			{
				if (num3 == 9 && text4 == "$ACADVER" && i + 1 < list2.Count)
				{
					text = list2[i + 1].Item2;
				}
				if (num3 == 9 && text4 == "$INSUNITS" && i + 1 < list2.Count)
				{
					int.TryParse(list2[i + 1].Item2, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
				}
				if (num3 == 9 && text4 == "$HANDSEED" && i + 1 < list2.Count)
				{
					num = Convert.ToInt64(list2[i + 1].Item2, 16);
				}
			}
			if ((num3 == 5 || (num3 == 105 && text3 == "DIMSTYLE")) && text2 != "HEADER" && !hashSet.Add(text4))
			{
				list.Add("duplicate handle " + text4);
			}
			if (num3 == 330 && text4 != "0")
			{
				list3.Add((text4, text3 + " owner"));
			}
			if ((num3 == 340 || num3 == 350) && text4 != "0")
			{
				list3.Add((text4, $"{text3} reference {num3}"));
			}
			if (!(text2 == "ENTITIES") || (!(text3 == "3DSOLID") && !(text3 == "BODY")))
			{
				continue;
			}
			if (num3 == 1)
			{
				if (flag)
				{
					list4.Add(Decode(stringBuilder.ToString()));
				}
				stringBuilder.Clear();
				stringBuilder.Append(text4);
				flag = true;
			}
			else if (num3 == 3 && flag)
			{
				stringBuilder.Append(text4);
			}
			else if (num3 == 100 && flag)
			{
				list4.Add(Decode(stringBuilder.ToString()));
				stringBuilder.Clear();
				flag = false;
			}
			if (num3 == 1 && text4.Length > 255)
			{
				list.Add("a group 1 record is longer than 255 characters");
			}
			if (num3 == 3 && text4.Length > 255)
			{
				list.Add("a group 3 record is longer than 255 characters");
			}
		}
		if (flag)
		{
			list4.Add(Decode(stringBuilder.ToString()));
		}
		if (list2.Count != 0)
		{
			(int, string) tuple2 = list2[list2.Count - 1];
			if (tuple2.Item1 == 0 && !(tuple2.Item2 != "EOF"))
			{
				goto IL_0465;
			}
		}
		list.Add("missing EOF");
		goto IL_0465;
		IL_0465:
		string[] array = new string[6] { "HEADER", "CLASSES", "TABLES", "BLOCKS", "ENTITIES", "OBJECTS" };
		foreach (string text5 in array)
		{
			if (!list5.Contains(text5))
			{
				list.Add("missing section " + text5);
			}
		}
		if (text != "AC1015")
		{
			list.Add("ACADVER is '" + text + "', expected AC1015 (R2000)");
		}
		long num4 = hashSet.Select((string h) => Convert.ToInt64(h, 16)).DefaultIfEmpty(0L).Max();
		if (num <= num4)
		{
			list.Add($"$HANDSEED {num:X} is not above the largest handle {num4:X}");
		}
		foreach (var (text6, text7) in list3)
		{
			if (!hashSet.Contains(text6))
			{
				list.Add(text7 + " points at missing handle " + text6);
			}
		}
		if (num2 == 0)
		{
			list.Add("no 3DSOLID or BODY entity");
		}
		return new DxfInfo(text, result, num2, hashSet.Count, list, list4, entityType);
	}

	public static MeshData Read(string path, out DxfInfo info, out SatReport report)
	{
		string path2 = path;
		DxfInfo i0 = null;
		SatReport r0 = null;
		MeshData result = ReaderGuard.Run("DXF with ACIS solid", path2, () => ReadCore(path2, out i0, out r0));
		info = i0;
		report = r0;
		return result;
	}

	private static MeshData ReadCore(string path, out DxfInfo info, out SatReport report)
	{
		info = Inspect(path);
		if (info.Errors.Count > 0)
		{
			throw new TerraException(FormatMessages.E433("DXF (ACIS)", string.Join("; ", info.Errors.Take(5))));
		}
		SatModel satModel = AcisSat.Read(info.SatLines);
		report = satModel.Report;
		if (!report.Valid)
		{
			throw new TerraException(FormatMessages.E433("ACIS", string.Join("; ", report.Errors.Take(5))));
		}
		return satModel.Mesh;
	}
}
