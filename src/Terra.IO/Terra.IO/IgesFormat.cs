using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class IgesFormat
{
	private sealed class Ent
	{
		public int Type;

		public int Form;

		public int Status;

		public List<string> Params = new List<string>();

		public int PStart;

		public int PLines;

		public string Label = "";
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static string Real(double v)
	{
		if (v == 0.0)
		{
			return "0.0";
		}
		string text = v.ToString("R", Inv);
		int num = text.IndexOf('E');
		string text2 = ((num < 0) ? text : text.Substring(0, num));
		object obj;
		if (num >= 0)
		{
			string text3 = text;
			int num2 = num + 1;
			obj = text3.Substring(num2, text3.Length - num2);
		}
		else
		{
			obj = "";
		}
		string text4 = (string)obj;
		if (!text2.Contains('.'))
		{
			text2 += ".0";
		}
		if (text4.Length == 0)
		{
			return text2;
		}
		if (text4.StartsWith('+'))
		{
			string text3 = text4;
			text4 = text3.Substring(1, text3.Length - 1);
		}
		return text2 + "D" + text4;
	}

	private static string H(string s)
	{
		return s.Length + "H" + s;
	}

	private static void Wrap(List<string> tokens, int width, List<string> lines)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string token in tokens)
		{
			if (stringBuilder.Length + token.Length > width && stringBuilder.Length > 0)
			{
				lines.Add(stringBuilder.ToString());
				stringBuilder.Clear();
			}
			if (token.Length > width)
			{
				for (int i = 0; i < token.Length; i += width)
				{
					if (stringBuilder.Length > 0)
					{
						lines.Add(stringBuilder.ToString());
						stringBuilder.Clear();
					}
					lines.Add(token.Substring(i, Math.Min(width, token.Length - i)));
				}
			}
			else
			{
				stringBuilder.Append(token);
			}
		}
		if (stringBuilder.Length > 0)
		{
			lines.Add(stringBuilder.ToString());
		}
	}

	private static string Card(string text, char section, int seq)
	{
		return text.PadRight(72) + section + seq.ToString(Inv).PadLeft(7);
	}

	private static void Emit(string path, List<Ent> ents, IgesOptions o, double maxCoord, string[] extra)
	{
		List<string> list = new List<string>
		{
			"Terrain Builder IGES 5.3 export",
			o.Units.Stamp
		};
		if (o.Description.Length > 0)
		{
			list.AddRange(o.Description.Split('\n'));
		}
		list.AddRange(extra);
		List<string> list2 = list.Select((string l) => (l.Length <= 72) ? l : l.Substring(0, 72)).ToList();
		string s = o.Name + ".igs";
		List<string> tokens = new List<string>
		{
			H(",") + ",",
			H(";") + ",",
			H("TerrainBuilder") + ",",
			H(s) + ",",
			H("Terrain Builder") + ",",
			H("Terrain Builder IGES writer") + ",",
			"32,",
			"38,",
			"6,",
			"308,",
			"15,",
			H(o.Name) + ",",
			"1.0,",
			o.Units.IgesUnitFlag + ",",
			H(o.Units.IgesUnitName) + ",",
			"1,",
			"0.0,",
			H(o.Timestamp) + ",",
			Real(1E-08) + ",",
			Real(Math.Max(1.0, maxCoord)) + ",",
			H(o.Author) + ",",
			H("Terrain Builder") + ",",
			"11,",
			"0,",
			H(o.Timestamp) + ";"
		};
		List<string> list3 = new List<string>();
		Wrap(tokens, 72, list3);
		List<string> list4 = new List<string>();
		int num = 1;
		for (int i = 0; i < ents.Count; i++)
		{
			Ent ent = ents[i];
			int num2 = 2 * i + 1;
			List<string> list5 = new List<string>();
			string text = ent.Type.ToString(Inv) + "," + string.Join(",", ent.Params) + ";";
			int num3 = 0;
			List<string> list6 = new List<string>();
			while (num3 < text.Length)
			{
				int j;
				for (j = num3; j < text.Length && text[j] != ',' && text[j] != ';'; j++)
				{
				}
				list6.Add(text.Substring(num3, Math.Min(j + 1, text.Length) - num3));
				num3 = j + 1;
			}
			Wrap(list6, 64, list5);
			ent.PStart = num;
			ent.PLines = list5.Count;
			foreach (string item in list5)
			{
				list4.Add(item.PadRight(64) + " " + num2.ToString(Inv).PadLeft(7) + "P" + num.ToString(Inv).PadLeft(7));
				num++;
			}
		}
		using (StreamWriter streamWriter = new StreamWriter(path, append: false, new ASCIIEncoding(), 1048576))
		{
			int num4 = 1;
			foreach (string item2 in list2)
			{
				streamWriter.Write(Card(item2, 'S', num4++));
				streamWriter.Write('\n');
			}
			int count = list2.Count;
			num4 = 1;
			foreach (string item3 in list3)
			{
				streamWriter.Write(Card(item3, 'G', num4++));
				streamWriter.Write('\n');
			}
			int count2 = list3.Count;
			num4 = 1;
			for (int k = 0; k < ents.Count; k++)
			{
				Ent ent2 = ents[k];
				string text2 = ent2.Status.ToString("D8", Inv);
				string value = f(ent2.Type) + f(ent2.PStart) + f(0) + f(0) + f(0) + f(0) + f(0) + f(0) + text2;
				string value2 = f(ent2.Type) + f(0) + f(0) + f(ent2.PLines) + f(ent2.Form) + new string(' ', 16) + ent2.Label.PadRight(8).Substring(0, 8) + f(0);
				streamWriter.Write(value);
				streamWriter.Write('D');
				streamWriter.Write(num4++.ToString(Inv).PadLeft(7));
				streamWriter.Write('\n');
				streamWriter.Write(value2);
				streamWriter.Write('D');
				streamWriter.Write(num4++.ToString(Inv).PadLeft(7));
				streamWriter.Write('\n');
			}
			int num5 = 2 * ents.Count;
			foreach (string item4 in list4)
			{
				streamWriter.Write(item4);
				streamWriter.Write('\n');
			}
			int count3 = list4.Count;
			string text3 = "S" + count.ToString(Inv).PadLeft(7) + "G" + count2.ToString(Inv).PadLeft(7) + "D" + num5.ToString(Inv).PadLeft(7) + "P" + count3.ToString(Inv).PadLeft(7);
			streamWriter.Write(text3.PadRight(72));
			streamWriter.Write('T');
			streamWriter.Write("1".PadLeft(7));
			streamWriter.Write('\n');
		}
		static string f(int v)
		{
			return v.ToString(Inv).PadLeft(8);
		}
	}

	public static void WriteMesh(string path, MeshData mesh, IgesOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new IgesOptions();
		}
		int num = mesh.Triangles.Length / 3;
		if (num == 0)
		{
			throw new TerraException(FormatMessages.E432("IGES", "the model has no faces"));
		}
		if (num > opt.MaxFaces)
		{
			throw new TerraException(FormatMessages.E431(num, opt.MaxFaces, "IGES"));
		}
		(double volume, bool closedOriented, int edges) tuple = MeshWeld.VolumeAndClosure(mesh);
		double item = tuple.volume;
		bool item2 = tuple.closedOriented;
		int[] array = mesh.Triangles;
		if (item2 && item < 0.0)
		{
			array = (int[])array.Clone();
			for (int i = 0; i < array.Length; i += 3)
			{
				ref int reference = ref array[i + 1];
				ref int reference2 = ref array[i + 2];
				int num2 = array[i + 2];
				int num3 = array[i + 1];
				reference = num2;
				reference2 = num3;
			}
		}
		double[] vertices = mesh.Vertices;
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		List<int> list = new List<int>();
		int[] array2 = new int[array.Length];
		for (int j = 0; j < array.Length; j++)
		{
			if (!dictionary.TryGetValue(array[j], out var value))
			{
				value = list.Count;
				dictionary[array[j]] = value;
				list.Add(array[j]);
			}
			array2[j] = value;
		}
		Dictionary<long, int> dictionary2 = new Dictionary<long, int>(MixedLongComparer.Instance);
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		for (int k = 0; k < num; k++)
		{
			for (int l = 0; l < 3; l++)
			{
				int val = array2[3 * k + l];
				int val2 = array2[3 * k + (l + 1) % 3];
				int num4 = Math.Min(val, val2);
				int num5 = Math.Max(val, val2);
				long key = ((long)num4 << 32) | (uint)num5;
				if (!dictionary2.ContainsKey(key))
				{
					dictionary2[key] = list2.Count;
					list2.Add(num4);
					list3.Add(num5);
				}
			}
		}
		int count = list2.Count;
		int count2 = list.Count;
		int index2 = 0;
		int num6 = 1;
		int num7 = 1 + count;
		int num8 = num7 + 1;
		int num9 = num8 + num;
		int num10 = num9 + 4 * num;
		int index3 = num10 + num;
		List<Ent> list4 = new List<Ent>();
		Ent ent = new Ent
		{
			Type = 502,
			Form = 1,
			Status = 10000
		};
		ent.Params.Add(count2.ToString(Inv));
		double num11 = 0.0;
		foreach (int item3 in list)
		{
			for (int m = 0; m < 3; m++)
			{
				ent.Params.Add(Real(vertices[3 * item3 + m]));
				num11 = Math.Max(num11, Math.Abs(vertices[3 * item3 + m]));
			}
		}
		list4.Add(ent);
		for (int n = 0; n < count; n++)
		{
			int num12 = list[list2[n]];
			int num13 = list[list3[n]];
			Ent ent2 = new Ent
			{
				Type = 110,
				Status = 10000
			};
			ent2.Params.AddRange(new string[6]
			{
				Real(vertices[3 * num12]),
				Real(vertices[3 * num12 + 1]),
				Real(vertices[3 * num12 + 2]),
				Real(vertices[3 * num13]),
				Real(vertices[3 * num13 + 1]),
				Real(vertices[3 * num13 + 2])
			});
			list4.Add(ent2);
		}
		Ent ent3 = new Ent
		{
			Type = 504,
			Form = 1,
			Status = 10000
		};
		ent3.Params.Add(count.ToString(Inv));
		for (int num14 = 0; num14 < count; num14++)
		{
			ent3.Params.Add(De(num6 + num14).ToString(Inv));
			ent3.Params.Add(De(index2).ToString(Inv));
			ent3.Params.Add((list2[num14] + 1).ToString(Inv));
			ent3.Params.Add(De(index2).ToString(Inv));
			ent3.Params.Add((list3[num14] + 1).ToString(Inv));
		}
		list4.Add(ent3);
		for (int num15 = 0; num15 < num; num15++)
		{
			Ent ent4 = new Ent
			{
				Type = 508,
				Form = 1,
				Status = 10000
			};
			ent4.Params.Add("3");
			for (int num16 = 0; num16 < 3; num16++)
			{
				int num17 = array2[3 * num15 + num16];
				int num18 = array2[3 * num15 + (num16 + 1) % 3];
				int num19 = Math.Min(num17, num18);
				int num20 = Math.Max(num17, num18);
				int num21 = dictionary2[((long)num19 << 32) | (uint)num20];
				ent4.Params.AddRange(new string[5]
				{
					"0",
					De(num7).ToString(Inv),
					(num21 + 1).ToString(Inv),
					(num17 < num18) ? "1" : "0",
					"0"
				});
			}
			list4.Add(ent4);
		}
		for (int num22 = 0; num22 < num; num22++)
		{
			int num23 = list[array2[3 * num22]];
			int num24 = list[array2[3 * num22 + 1]];
			int num25 = list[array2[3 * num22 + 2]];
			double num26 = vertices[3 * num24] - vertices[3 * num23];
			double num27 = vertices[3 * num24 + 1] - vertices[3 * num23 + 1];
			double num28 = vertices[3 * num24 + 2] - vertices[3 * num23 + 2];
			double num29 = vertices[3 * num25] - vertices[3 * num23];
			double num30 = vertices[3 * num25 + 1] - vertices[3 * num23 + 1];
			double num31 = vertices[3 * num25 + 2] - vertices[3 * num23 + 2];
			double num32 = num27 * num31 - num28 * num30;
			double num33 = num28 * num29 - num26 * num31;
			double num34 = num26 * num30 - num27 * num29;
			double num35 = Math.Sqrt(num32 * num32 + num33 * num33 + num34 * num34);
			double num36 = Math.Sqrt(num26 * num26 + num27 * num27 + num28 * num28);
			if (!(num35 > 1E-12 * num36 * num36))
			{
				throw new TerraException(FormatMessages.E432("IGES", $"face {num22} has zero area"));
			}
			num32 /= num35;
			num33 /= num35;
			num34 /= num35;
			Ent ent5 = new Ent
			{
				Type = 116,
				Status = 10000
			};
			ent5.Params.AddRange(new string[4]
			{
				Real(vertices[3 * num23]),
				Real(vertices[3 * num23 + 1]),
				Real(vertices[3 * num23 + 2]),
				"0"
			});
			Ent ent6 = new Ent
			{
				Type = 123,
				Status = 10000
			};
			ent6.Params.AddRange(new string[3]
			{
				Real(num32),
				Real(num33),
				Real(num34)
			});
			Ent ent7 = new Ent
			{
				Type = 123,
				Status = 10000
			};
			ent7.Params.AddRange(new string[3]
			{
				Real(num26 / num36),
				Real(num27 / num36),
				Real(num28 / num36)
			});
			Ent ent8 = new Ent
			{
				Type = 190,
				Form = 0,
				Status = 10000
			};
			ent8.Params.AddRange(new string[3]
			{
				De(num9 + 4 * num22).ToString(Inv),
				De(num9 + 4 * num22 + 1).ToString(Inv),
				De(num9 + 4 * num22 + 2).ToString(Inv)
			});
			list4.Add(ent5);
			list4.Add(ent6);
			list4.Add(ent7);
			list4.Add(ent8);
		}
		for (int num37 = 0; num37 < num; num37++)
		{
			Ent ent9 = new Ent
			{
				Type = 510,
				Form = 1,
				Status = 10000
			};
			ent9.Params.AddRange(new string[4]
			{
				De(num9 + 4 * num37 + 3).ToString(Inv),
				"1",
				"1",
				De(num8 + num37).ToString(Inv)
			});
			list4.Add(ent9);
		}
		Ent ent10 = new Ent
		{
			Type = 514,
			Form = (item2 ? 1 : 2),
			Status = 10000
		};
		ent10.Params.Add(num.ToString(Inv));
		for (int num38 = 0; num38 < num; num38++)
		{
			ent10.Params.Add(De(num10 + num38).ToString(Inv));
			ent10.Params.Add("1");
		}
		list4.Add(ent10);
		if (item2)
		{
			Ent ent11 = new Ent
			{
				Type = 186,
				Form = 0,
				Status = 0
			};
			ent11.Params.AddRange(new string[3]
			{
				De(index3).ToString(Inv),
				"1",
				"0"
			});
			list4.Add(ent11);
		}
		Emit(path, list4, opt, num11, new string[1] { $"{(item2 ? "Closed solid" : "Open shell")}: {num} faces, {count} edges, {count2} vertices" });
		static int De(int index)
		{
			return 2 * index + 1;
		}
	}

	public static void WriteSurfaces(string path, IReadOnlyList<NurbsSurfaceData> surfaces, IgesOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new IgesOptions();
		}
		List<Ent> list = new List<Ent>();
		double num = 0.0;
		foreach (NurbsSurfaceData s in surfaces)
		{
			Ent ent = new Ent
			{
				Type = 128,
				Form = 0,
				Status = 0,
				Label = ((s.Name.Length > 8) ? s.Name.Substring(0, 8) : s.Name)
			};
			int num2 = s.CountU - 1;
			int num3 = s.CountV - 1;
			bool flag = s.Weights != null && s.Weights.Any((double w) => Math.Abs(w - s.Weights[0]) > 1E-15);
			ent.Params.AddRange(new string[9]
			{
				num2.ToString(Inv),
				num3.ToString(Inv),
				s.DegreeU.ToString(Inv),
				s.DegreeV.ToString(Inv),
				"0",
				"0",
				flag ? "0" : "1",
				"0",
				"0"
			});
			ent.Params.AddRange(s.KnotsU.Select(Real));
			ent.Params.AddRange(s.KnotsV.Select(Real));
			for (int i = 0; i <= num3; i++)
			{
				for (int j = 0; j <= num2; j++)
				{
					List<string> @params = ent.Params;
					double[]? weights = s.Weights;
					@params.Add(Real((weights != null) ? weights[j * s.CountV + i] : 1.0));
				}
			}
			for (int k = 0; k <= num3; k++)
			{
				for (int l = 0; l <= num2; l++)
				{
					for (int m = 0; m < 3; m++)
					{
						double num4 = s.Points[3 * (l * s.CountV + k) + m];
						num = Math.Max(num, Math.Abs(num4));
						ent.Params.Add(Real(num4));
					}
				}
			}
			ent.Params.AddRange(new string[4]
			{
				Real(s.KnotsU[s.DegreeU]),
				Real(s.KnotsU[s.CountU]),
				Real(s.KnotsV[s.DegreeV]),
				Real(s.KnotsV[s.CountV])
			});
			list.Add(ent);
		}
		Emit(path, list, opt, num, new string[1] { $"{surfaces.Count} rational B-spline surface(s), entity 128" });
	}

	public static IgesModel Read(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("IGES", path2, () => ReadCore(path2));
	}

	private static IgesModel ReadCore(string path)
	{
		List<string> errors = new List<string>();
		string text = File.ReadAllText(path);
		List<string> list = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		List<int> Dstarts = new List<int>();
		List<string> dpad = new List<string>();
		List<(int, int, int)> list2 = new List<(int, int, int)>();
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		Dictionary<char, int> dictionary = new Dictionary<char, int>
		{
			['S'] = 1,
			['G'] = 1,
			['D'] = 1,
			['P'] = 1,
			['T'] = 1
		};
		char value = 'S';
		string text2 = "SGDPT";
		bool flag = false;
		int num6 = 0;
		int num7 = 0;
		ReadOnlySpan<char> readOnlySpan2;
		while (num6 < text.Length)
		{
			int num8 = text.AsSpan(num6).IndexOfAny('\r', '\n');
			int num9 = ((num8 < 0) ? (text.Length - num6) : num8);
			int num10 = num6;
			num6 += ((num8 < 0) ? num9 : (num9 + ((text[num6 + num9] != '\r' || num6 + num9 + 1 >= text.Length || text[num6 + num9 + 1] != '\n') ? 1 : 2)));
			int num11 = num7++;
			if (num9 > 72 && text[num10 + 72] == 'T')
			{
				flag = true;
			}
			if (num9 != 80)
			{
				errors.Add($"line {num11 + 1} has {num9} columns, expected 80");
				if (num9 < 73)
				{
					continue;
				}
			}
			string text3 = ((num9 < 80) ? text.Substring(num10, num9).PadRight(80) : null);
			ReadOnlySpan<char> readOnlySpan = ((text3 != null) ? text3.AsSpan() : text.AsSpan(num10, num9));
			char c = readOnlySpan[72];
			if (text2.IndexOf(c) < 0)
			{
				errors.Add($"line {num11 + 1}: bad section letter '{c}'");
				continue;
			}
			if (text2.IndexOf(c) < text2.IndexOf(value))
			{
				errors.Add($"line {num11 + 1}: section {c} after {value}");
			}
			value = c;
			if (!Compat.TryParseInt32(readOnlySpan.Slice(73, 7), NumberStyles.Integer, Inv, out var result))
			{
				errors.Add($"line {num11 + 1}: bad sequence number");
				continue;
			}
			if (result != dictionary[c])
			{
				errors.Add($"line {num11 + 1}: sequence number {result} in section {c}, expected {dictionary[c]}");
			}
			dictionary[c] = result + 1;
			switch (c)
			{
			case 'S':
				readOnlySpan2 = readOnlySpan.Slice(0, 72).TrimEnd();
				list.Add(readOnlySpan2.ToString());
				break;
			case 'G':
				stringBuilder.Append(readOnlySpan.Slice(0, 72).TrimEnd());
				num++;
				break;
			case 'D':
				if (text3 != null)
				{
					dpad.Add(text3);
					Dstarts.Add(-dpad.Count);
				}
				else
				{
					Dstarts.Add(num10);
				}
				break;
			case 'P':
			{
				Compat.TryParseInt32(readOnlySpan.Slice(64, 8), NumberStyles.Integer, Inv, out var result2);
				list2.Add((result2, num10, result));
				break;
			}
			case 'T':
			{
				readOnlySpan2 = readOnlySpan.Slice(0, 72);
				string t = readOnlySpan2.ToString();
				num2 = Fld(t, 'S', 0);
				num3 = Fld(t, 'G', 8);
				num4 = Fld(t, 'D', 16);
				num5 = Fld(t, 'P', 24);
				break;
			}
			}
		}
		if (!flag)
		{
			errors.Add("missing Terminate section");
		}
		if (num2 != list.Count || num3 != num || num4 != Dstarts.Count || num5 != list2.Count)
		{
			errors.Add($"terminate counts S{num2} G{num3} D{num4} P{num5} differ from the file (S{list.Count} G{num} D{Dstarts.Count} P{list2.Count})");
		}
		if (Dstarts.Count % 2 != 0)
		{
			errors.Add("directory section has an odd number of lines");
		}
		List<string> list3 = ParseGlobal(stringBuilder.ToString(), errors);
		string unitName = "?";
		int result3 = 0;
		double result4 = 1.0;
		if (list3.Count >= 15)
		{
			int.TryParse(list3[13], NumberStyles.Integer, CultureInfo.InvariantCulture, out result3);
			unitName = list3[14];
			double.TryParse(list3[12], NumberStyles.Float, Inv, out result4);
		}
		if (list3.Count < 23)
		{
			errors.Add($"global section has {list3.Count} parameters, expected at least 23");
		}
		else if (list3[22].Trim() != "11")
		{
			errors.Add("IGES version code is '" + list3[22] + "', expected 11 (5.3)");
		}
		int nEnt = Dstarts.Count / 2;
		int[] type = new int[nEnt];
		int[] pstart = new int[nEnt];
		int[] pcount = new int[nEnt];
		int[] array = new int[nEnt];
		for (int i = 0; i < nEnt; i++)
		{
			ReadOnlySpan<char> line = DLine(2 * i);
			ReadOnlySpan<char> line2 = DLine(2 * i + 1);
			type[i] = Iv(line, 0);
			pstart[i] = Iv(line, 1);
			array[i] = Iv(line2, 4);
			pcount[i] = Iv(line2, 3);
			if (Iv(line2, 0) != type[i])
			{
				errors.Add($"directory entry {2 * i + 1}: entity type differs between its two lines");
			}
		}
		List<string>[] pd = new List<string>[nEnt];
		Dictionary<int, (int de, int off, int seq)> pBySeq = new Dictionary<int, (int, int, int)>();
		foreach (var item in list2)
		{
			pBySeq.TryAdd(item.Item3, item);
		}
		List<string>?[] perErr = new List<string>[nEnt];
		Par.ForBlocks(nEnt, 2048, delegate(long k0, long k1)
		{
			StringBuilder stringBuilder2 = new StringBuilder();
			for (int num76 = (int)k0; num76 < k1; num76++)
			{
				List<string> list15 = new List<string>();
				stringBuilder2.Clear();
				for (int num77 = 0; num77 < pcount[num76]; num77++)
				{
					if (!pBySeq.TryGetValue(pstart[num76] + num77, out (int, int, int) value3))
					{
						list15.Add($"entity {2 * num76 + 1}: parameter line {pstart[num76] + num77} does not exist");
						break;
					}
					if (value3.Item1 != 2 * num76 + 1)
					{
						list15.Add($"parameter line {value3.Item3}: directory pointer {value3.Item1} should be {2 * num76 + 1}");
					}
					stringBuilder2.Append(text, value3.Item2, 64);
				}
				string text4 = stringBuilder2.ToString().TrimEnd();
				List<string> list16 = (from x in text4.TrimEnd(';').Split(',')
					select x.Trim()).ToList();
				if (!text4.EndsWith(';'))
				{
					list15.Add($"entity {2 * num76 + 1}: parameter record is not terminated by ';'");
				}
				if (list16.Count == 0 || list16[0] != type[num76].ToString(Inv))
				{
					list15.Add($"entity {2 * num76 + 1}: parameter data starts with '{list16.FirstOrDefault()}', directory says type {type[num76]}");
				}
				pd[num76] = list16;
				if (list15.Count > 0)
				{
					perErr[num76] = list15;
				}
			}
		});
		for (int j = 0; j < nEnt; j++)
		{
			if (perErr[j] != null)
			{
				errors.AddRange(perErr[j]);
			}
		}
		Dictionary<int, int> entityCounts = (from x in type
			group x by x).ToDictionary((IGrouping<int, int> x) => x.Key, (IGrouping<int, int> x) => x.Count());
		List<double> verts = new List<double>();
		List<int> list4 = new List<int>();
		Dictionary<(double, double, double), int> vmap = new Dictionary<(double, double, double), int>();
		int num12 = 0;
		int num13 = 0;
		for (int l = 0; l < nEnt; l++)
		{
			List<string> list5 = pd[l];
			try
			{
				switch (type[l])
				{
				case 502:
				{
					int num20 = int.Parse(list5[1], Inv);
					if (list5.Count != 2 + 3 * num20)
					{
						errors.Add($"502 at {2 * l + 1}: {list5.Count - 2} numbers for {num20} vertices");
					}
					break;
				}
				case 504:
				{
					int num18 = int.Parse(list5[1], Inv);
					if (list5.Count != 2 + 5 * num18)
					{
						errors.Add($"504 at {2 * l + 1}: wrong parameter count");
						break;
					}
					for (int num19 = 0; num19 < num18; num19++)
					{
						Idx(list5[2 + 5 * num19], 110, l);
						Idx(list5[3 + 5 * num19], 502, l);
						Idx(list5[5 + 5 * num19], 502, l);
					}
					break;
				}
				case 508:
				{
					int num15 = int.Parse(list5[1], Inv);
					for (int n = 0; n < num15; n++)
					{
						int num16 = 2 + 5 * n;
						if (int.Parse(list5[num16], Inv) != 0)
						{
							errors.Add($"508 at {2 * l + 1}: only edge (type 0) entries are supported");
						}
						Idx(list5[num16 + 1], 504, l);
					}
					break;
				}
				case 510:
				{
					Idx(list5[1], 190, l);
					int num17 = int.Parse(list5[2], Inv);
					if (num17 != 1)
					{
						errors.Add($"510 at {2 * l + 1}: {num17} loops");
					}
					Idx(list5[4], 508, l);
					break;
				}
				case 514:
				{
					int num14 = int.Parse(list5[1], Inv);
					for (int m = 0; m < num14; m++)
					{
						Idx(list5[2 + 2 * m], 510, l);
					}
					break;
				}
				case 186:
					Idx(list5[1], 514, l);
					break;
				}
			}
			catch (Exception ex) when (((ex is FormatException || ex is ArgumentOutOfRangeException || ex is IndexOutOfRangeException) ? 1 : 0) != 0)
			{
				errors.Add($"entity {2 * l + 1} (type {type[l]}): malformed parameters");
			}
		}
		List<int> list6 = new List<int>();
		for (int num21 = 0; num21 < nEnt; num21++)
		{
			if (type[num21] == 186)
			{
				num13++;
				int num22 = Idx(pd[num21][1], 514, num21);
				if (num22 >= 0)
				{
					list6.Add(num22);
				}
			}
		}
		if (num13 == 0)
		{
			for (int num23 = 0; num23 < nEnt; num23++)
			{
				if (type[num23] == 514)
				{
					list6.Add(num23);
				}
			}
		}
		foreach (int item2 in list6)
		{
			try
			{
				List<string> list7 = pd[item2];
				int num24 = int.Parse(list7[1], Inv);
				for (int num25 = 0; num25 < num24; num25++)
				{
					int num26 = Idx(list7[2 + 2 * num25], 510, item2);
					if (num26 < 0)
					{
						continue;
					}
					bool flag2 = list7[3 + 2 * num25] == "1";
					num12++;
					int num27 = Idx(pd[num26][4], 508, num26);
					if (num27 < 0)
					{
						continue;
					}
					List<string> list8 = pd[num27];
					int num28 = int.Parse(list8[1], Inv);
					List<int> list9 = new List<int>();
					for (int num29 = 0; num29 < num28; num29++)
					{
						int num30 = 2 + 5 * num29;
						int num31 = Idx(list8[num30 + 1], 504, num27);
						if (num31 < 0)
						{
							continue;
						}
						int num32 = int.Parse(list8[num30 + 2], Inv) - 1;
						bool num33 = list8[num30 + 3] == "1";
						List<string> list10 = pd[num31];
						int num34 = 2 + 5 * num32;
						int num35 = Idx(list10[num34 + 1], 502, num31);
						int num36 = int.Parse(list10[num34 + 2], Inv) - 1;
						int num37 = int.Parse(list10[num34 + 4], Inv) - 1;
						List<string> list11 = pd[num35];
						int num38 = (num33 ? num36 : num37);
						list9.Add(V(Num(list11[2 + 3 * num38]), Num(list11[3 + 3 * num38]), Num(list11[4 + 3 * num38])));
						int num39 = Idx(list10[num34], 110, num31);
						if (num39 >= 0)
						{
							List<string> list12 = pd[num39];
							double num40 = Math.Abs(Num(list12[1]) - Num(list11[2 + 3 * num36])) + Math.Abs(Num(list12[2]) - Num(list11[3 + 3 * num36])) + Math.Abs(Num(list12[3]) - Num(list11[4 + 3 * num36]));
							double num41 = Math.Abs(Num(list12[4]) - Num(list11[2 + 3 * num37])) + Math.Abs(Num(list12[5]) - Num(list11[3 + 3 * num37])) + Math.Abs(Num(list12[6]) - Num(list11[4 + 3 * num37]));
							if (num40 + num41 > 1E-09 * (1.0 + Math.Abs(Num(list12[1]))))
							{
								errors.Add($"110 at {2 * num39 + 1}: line does not run between the vertices listed in edge list {2 * num31 + 1}");
							}
						}
					}
					if (!flag2)
					{
						list9.Reverse();
					}
					if (list9.Count < 3)
					{
						errors.Add($"510 at {2 * num26 + 1}: loop with {list9.Count} vertices");
						continue;
					}
					int num42 = Idx(pd[num26][1], 190, num26);
					if (num42 >= 0)
					{
						int num43 = Idx(pd[num42][1], 116, num42);
						int num44 = Idx(pd[num42][2], 123, num42);
						if (num43 >= 0 && num44 >= 0)
						{
							double num45 = Num(pd[num44][1]);
							double num46 = Num(pd[num44][2]);
							double num47 = Num(pd[num44][3]);
							double num48 = Num(pd[num43][1]);
							double num49 = Num(pd[num43][2]);
							double num50 = Num(pd[num43][3]);
							if (Math.Abs(Math.Sqrt(num45 * num45 + num46 * num46 + num47 * num47) - 1.0) > 1E-09)
							{
								errors.Add($"123 at {2 * num44 + 1}: normal is not a unit vector");
							}
							foreach (int item3 in list9)
							{
								double num51 = Math.Abs(num45 * (verts[3 * item3] - num48) + num46 * (verts[3 * item3 + 1] - num49) + num47 * (verts[3 * item3 + 2] - num50));
								if (num51 > 1E-09 * (1.0 + Math.Abs(num48) + Math.Abs(num49) + Math.Abs(num50)))
								{
									errors.Add(System.FormattableString.Invariant($"510 at {2 * num26 + 1}: vertex is {num51:G3} off its plane"));
									break;
								}
							}
							double num52 = 0.0;
							double num53 = 0.0;
							double num54 = 0.0;
							for (int num55 = 0; num55 < list9.Count; num55++)
							{
								int num56 = list9[num55];
								int num57 = list9[(num55 + 1) % list9.Count];
								num52 += (verts[3 * num56 + 1] - verts[3 * num57 + 1]) * (verts[3 * num56 + 2] + verts[3 * num57 + 2]);
								num53 += (verts[3 * num56 + 2] - verts[3 * num57 + 2]) * (verts[3 * num56] + verts[3 * num57]);
								num54 += (verts[3 * num56] - verts[3 * num57]) * (verts[3 * num56 + 1] + verts[3 * num57 + 1]);
							}
							if (num52 * num45 + num53 * num46 + num54 * num47 <= 0.0)
							{
								errors.Add($"510 at {2 * num26 + 1}: loop direction disagrees with the plane normal");
							}
						}
					}
					for (int num58 = 1; num58 + 1 < list9.Count; num58++)
					{
						list4.Add(list9[0]);
						list4.Add(list9[num58]);
						list4.Add(list9[num58 + 1]);
					}
				}
			}
			catch (Exception ex2) when (((ex2 is FormatException || ex2 is ArgumentOutOfRangeException || ex2 is IndexOutOfRangeException || ex2 is KeyNotFoundException) ? 1 : 0) != 0)
			{
				errors.Add($"shell {2 * item2 + 1}: malformed face, loop or edge data ({ex2.GetType().Name})");
			}
		}
		List<NurbsSurfaceData> list13 = new List<NurbsSurfaceData>();
		for (int num59 = 0; num59 < nEnt; num59++)
		{
			if (type[num59] != 128)
			{
				continue;
			}
			List<string> list14 = pd[num59];
			try
			{
				int num60 = int.Parse(list14[1], Inv);
				int num61 = int.Parse(list14[2], Inv);
				int num62 = int.Parse(list14[3], Inv);
				int num63 = int.Parse(list14[4], Inv);
				bool flag3 = list14[7] == "1";
				int num64 = num60 + 1;
				int num65 = num61 + 1;
				int num66 = num60 + num62 + 2;
				int num67 = num61 + num63 + 2;
				int num68 = 10;
				double[] knotsU = list14.Skip(num68).Take(num66).Select(Num)
					.ToArray();
				num68 += num66;
				double[] knotsV = list14.Skip(num68).Take(num67).Select(Num)
					.ToArray();
				num68 += num67;
				double[] array2 = new double[num64 * num65];
				for (int num69 = 0; num69 < num65; num69++)
				{
					for (int num70 = 0; num70 < num64; num70++)
					{
						array2[num70 * num65 + num69] = Num(list14[num68++]);
					}
				}
				double[] array3 = new double[3 * num64 * num65];
				for (int num71 = 0; num71 < num65; num71++)
				{
					for (int num72 = 0; num72 < num64; num72++)
					{
						for (int num73 = 0; num73 < 3; num73++)
						{
							array3[3 * (num72 * num65 + num71) + num73] = Num(list14[num68++]);
						}
					}
				}
				if (list14.Count != num68 + 4)
				{
					errors.Add($"128 at {2 * num59 + 1}: unexpected number of parameters ({list14.Count} found, {num68 + 4} expected)");
				}
				double[] weights = (flag3 ? null : array2);
				readOnlySpan2 = DLine(2 * num59 + 1);
				readOnlySpan2 = readOnlySpan2.Slice(56, 8);
				list13.Add(new NurbsSurfaceData(num62, num63, num64, num65, knotsU, knotsV, array3, weights, readOnlySpan2.ToString().Trim()));
			}
			catch (Exception ex3) when (((ex3 is FormatException || ex3 is ArgumentOutOfRangeException || ex3 is IndexOutOfRangeException) ? 1 : 0) != 0)
			{
				errors.Add($"128 at {2 * num59 + 1}: malformed parameters");
			}
		}
		MeshData meshData = new MeshData(verts.ToArray(), list4.ToArray());
		var (volume, flag4, _) = MeshWeld.VolumeAndClosure(meshData);
		if (num13 > 0 && !flag4)
		{
			errors.Add("the solid's faces do not close into an oriented manifold");
		}
		if (num13 == 0 && list13.Count == 0 && num12 == 0)
		{
			errors.Add("no B-rep solid, shell or B-spline surface found");
		}
		return new IgesModel(meshData, list13, new IgesReport(list.Count, num, Dstarts.Count, list2.Count, nEnt, unitName, result3, result4, entityCounts, num12, num13, list13.Count, errors), volume);
		ReadOnlySpan<char> DLine(int k)
		{
			int num75 = Dstarts[k];
			if (num75 < 0)
			{
				return dpad[-num75 - 1].AsSpan(0, 72);
			}
			return text.AsSpan(num75, 72);
		}
		int Idx(string de, int expectType, int owner)
		{
			if (!int.TryParse(de, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result5) || result5 < 1 || result5 % 2 == 0 || (result5 + 1) / 2 > nEnt)
			{
				errors.Add($"entity {2 * owner + 1}: bad directory pointer '{de}'");
				return -1;
			}
			int num74 = (result5 - 1) / 2;
			if (expectType > 0 && type[num74] != expectType)
			{
				errors.Add($"entity {2 * owner + 1}: pointer {result5} should reference type {expectType}, found {type[num74]}");
				return -1;
			}
			return num74;
		}
		static double Num(string s)
		{
			return double.Parse(s.Replace('D', 'E').Replace('d', 'e'), NumberStyles.Float, Inv);
		}
		int V(double x, double y, double z)
		{
			(double, double, double) key = (x + 0.0, y + 0.0, z + 0.0);
			if (!vmap.TryGetValue(key, out var value2))
			{
				value2 = verts.Count / 3;
				vmap[key] = value2;
				verts.Add(key.Item1);
				verts.Add(key.Item2);
				verts.Add(key.Item3);
			}
			return value2;
		}
	}

	private static int Fld(string t, char c, int at)
	{
		if (t.Length < at + 8 || t[at] != c || !Compat.TryParseInt32(t.AsSpan(at + 1, 7), NumberStyles.Integer, Inv, out var result))
		{
			return -1;
		}
		return result;
	}

	private static int Iv(ReadOnlySpan<char> line, int field)
	{
		if (!Compat.TryParseInt32(line.Slice(8 * field, 8), NumberStyles.Integer, Inv, out var result))
		{
			return 0;
		}
		return result;
	}

	private static List<string> ParseGlobal(string text, List<string> errors)
	{
		char c = ',';
		char c2 = ';';
		int num = 0;
		new List<string>();
		if (text.StartsWith("1H", StringComparison.Ordinal) && text.Length > 3)
		{
			c = text[2];
			num = 4;
			if (text.Length > 4)
			{
				_ = text[3];
			}
		}
		num = 0;
		List<string> list = new List<string>();
		while (num < text.Length)
		{
			int num2 = num;
			int num4;
			if (num < text.Length && char.IsDigit(text[num]))
			{
				int i;
				for (i = num; i < text.Length && char.IsDigit(text[i]); i++)
				{
				}
				if (i < text.Length && text[i] == 'H')
				{
					int num3 = Compat.ParseInt32(text.AsSpan(num, i - num), Inv);
					string text2;
					if (i + 1 + num3 > text.Length)
					{
						num4 = i + 1;
						text2 = text.Substring(num4, text.Length - num4);
					}
					else
					{
						text2 = text.Substring(i + 1, num3);
					}
					string text3 = text2;
					if (list.Count == 0)
					{
						c = ((text3.Length > 0) ? text3[0] : ',');
					}
					if (list.Count == 1)
					{
						c2 = ((text3.Length > 0) ? text3[0] : ';');
					}
					list.Add(text3);
					num = i + 1 + num3;
					if (num < text.Length && text[num] == c)
					{
						num++;
					}
					else if (num < text.Length && text[num] == c2)
					{
						return list;
					}
					continue;
				}
			}
			if (num < text.Length && text[num] == c)
			{
				list.Add("");
				num++;
				continue;
			}
			if (num < text.Length && text[num] == c2)
			{
				return list;
			}
			int j;
			for (j = num; j < text.Length && text[j] != c && text[j] != c2; j++)
			{
			}
			num4 = num2;
			list.Add(text.Substring(num4, j - num4).Trim());
			num = j;
			if (num < text.Length && text[num] == c2)
			{
				return list;
			}
			num++;
		}
		errors.Add("global section is not terminated by the record delimiter");
		return list;
	}
}
