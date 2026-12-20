using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class AcisSat
{
	private sealed class Rec
	{
		public string Type = "";

		public List<string> F = new List<string>();

		public int Index;

		public int Ref(int i)
		{
			if (!F[i].StartsWith('$'))
			{
				throw new FormatException($"{Type} #{Index}: field {i} '{F[i]}' is not a pointer");
			}
			return Compat.ParseInt32(F[i].AsSpan(1), NumberStyles.Integer, Inv);
		}

		public double Num(int i)
		{
			return double.Parse(F[i], NumberStyles.Float, Inv);
		}
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string D(double v)
	{
		if (v == 0.0)
		{
			return "0";
		}
		return v.ToString("R", Inv).Replace("E+", "e+").Replace("E-", "e-")
			.Replace("E", "e");
	}

	public static string[] Write(MeshData mesh, AcisOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new AcisOptions();
		}
		int num = mesh.Triangles.Length / 3;
		if (num > opt.MaxFaces)
		{
			throw new TerraException(FormatMessages.E431(num, opt.MaxFaces, "ACIS (DXF 3DSOLID)"));
		}
		if (num == 0)
		{
			throw new TerraException(FormatMessages.E432("ACIS", "the model has no faces"));
		}
		double[] vertices = mesh.Vertices;
		int[] triangles = mesh.Triangles;
		double num2 = 0.0;
		for (int j = 0; j < num; j++)
		{
			int i2 = triangles[3 * j];
			int i3 = triangles[3 * j + 1];
			int i4 = triangles[3 * j + 2];
			num2 += Dot(Pt(vertices, i2), Cross(Pt(vertices, i3), Pt(vertices, i4))) / 6.0;
		}
		bool flag = num2 < 0.0;
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		List<int> list = new List<int>();
		int[] array = new int[triangles.Length];
		for (int k = 0; k < num; k++)
		{
			int item = triangles[3 * k];
			int num3 = triangles[3 * k + 1];
			int num4 = triangles[3 * k + 2];
			if (flag)
			{
				int num5 = num4;
				num4 = num3;
				num3 = num5;
			}
			(int, int)[] array2 = new(int, int)[3]
			{
				(0, item),
				(1, num3),
				(2, num4)
			};
			for (int l = 0; l < array2.Length; l++)
			{
				var (num6, num7) = array2[l];
				if (!dictionary.TryGetValue(num7, out var value))
				{
					value = (dictionary[num7] = list.Count);
					list.Add(num7);
				}
				array[3 * k + num6] = value;
			}
		}
		int count2 = list.Count;
		Dictionary<long, int> dictionary2 = new Dictionary<long, int>(MixedLongComparer.Instance);
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<List<int>> list4 = new List<List<int>>();
		int[] array3 = new int[3 * num];
		bool[] array4 = new bool[3 * num];
		for (int m = 0; m < num; m++)
		{
			for (int n = 0; n < 3; n++)
			{
				int num8 = array[3 * m + n];
				int num9 = array[3 * m + (n + 1) % 3];
				int num10 = Math.Min(num8, num9);
				int num11 = Math.Max(num8, num9);
				long key = ((long)num10 << 32) | (uint)num11;
				if (!dictionary2.TryGetValue(key, out var value2))
				{
					value2 = (dictionary2[key] = list2.Count);
					list2.Add(num10);
					list3.Add(num11);
					list4.Add(new List<int>());
				}
				array3[3 * m + n] = value2;
				array4[3 * m + n] = num8 > num9;
				list4[value2].Add(3 * m + n);
			}
		}
		int count4 = list2.Count;
		int i5 = 0;
		int i6 = 1;
		int i7 = 2;
		int num12 = 3;
		int num13 = num12 + num;
		int num14 = num13 + num;
		int num15 = num14 + num;
		int num16 = num15 + 3 * num;
		int num17 = num16 + count4;
		int num18 = num17 + count4;
		int num19 = num18 + count2;
		int num20 = num19 + count2;
		int[] array5 = new int[count2];
		Compat.Fill(array5, -1);
		for (int num21 = 0; num21 < count4; num21++)
		{
			if (array5[list2[num21]] < 0)
			{
				array5[list2[num21]] = num21;
			}
			if (array5[list3[num21]] < 0)
			{
				array5[list3[num21]] = num21;
			}
		}
		List<string> list5 = new List<string>(num20 + 5)
		{
			"700 0 1 0 ",
			$"@{opt.Product.Length} {opt.Product} @12 ACIS 7.0 NT @24 Sat Jan  1 00:00:00 2000 ",
			"1 9.9999999999999995e-007 1e-010 "
		};
		list5.Add($"body {"$-1"} -1 {"$-1"} {R(i6)} {"$-1"} {"$-1"} #");
		list5.Add($"lump {"$-1"} -1 {"$-1"} {"$-1"} {R(i7)} {R(i5)} #");
		list5.Add($"shell {"$-1"} -1 {"$-1"} {"$-1"} {"$-1"} {R(num12)} {"$-1"} {R(i6)} #");
		for (int num22 = 0; num22 < num; num22++)
		{
			string value3 = ((num22 + 1 < num) ? R(num12 + num22 + 1) : "$-1");
			list5.Add($"face {"$-1"} -1 {"$-1"} {value3} {R(num13 + num22)} {R(i7)} {"$-1"} {R(num14 + num22)} forward single #");
		}
		for (int num23 = 0; num23 < num; num23++)
		{
			list5.Add($"loop {"$-1"} -1 {"$-1"} {"$-1"} {R(num15 + 3 * num23)} {R(num12 + num23)} #");
		}
		for (int num24 = 0; num24 < num; num24++)
		{
			int index = array[3 * num24];
			int index2 = array[3 * num24 + 1];
			int index3 = array[3 * num24 + 2];
			(double, double, double) b = Pt(vertices, list[index]);
			(double, double, double) a = Pt(vertices, list[index2]);
			(double, double, double) a2 = Pt(vertices, list[index3]);
			(double, double, double) tuple2 = Cross(Sub(a, b), Sub(a2, b));
			double num25 = Math.Sqrt(Dot(tuple2, tuple2));
			double num26 = Math.Max(1E-300, Math.Max(Len(Sub(a, b)), Len(Sub(a2, b))));
			if (!(num25 > 1E-12 * num26 * num26))
			{
				throw new TerraException(FormatMessages.E432("ACIS", $"face {num24} has zero area (collinear or repeated vertices)"));
			}
			tuple2 = (tuple2.Item1 / num25, tuple2.Item2 / num25, tuple2.Item3 / num25);
			(double, double, double) a3 = Sub(a, b);
			double num27 = Len(a3);
			a3 = (a3.Item1 / num27, a3.Item2 / num27, a3.Item3 / num27);
			list5.Add($"plane-surface {"$-1"} -1 {"$-1"} {D(b.Item1)} {D(b.Item2)} {D(b.Item3)} {D(tuple2.Item1)} {D(tuple2.Item2)} {D(tuple2.Item3)} {D(a3.Item1)} {D(a3.Item2)} {D(a3.Item3)} forward_v I I I I #");
		}
		for (int num28 = 0; num28 < num; num28++)
		{
			for (int num29 = 0; num29 < 3; num29++)
			{
				int num30 = 3 * num28 + num29;
				int num31 = array3[num30];
				List<int> list6 = list4[num31];
				string value4 = ((list6.Count == 1) ? "$-1" : R(num15 + list6[(list6.IndexOf(num30) + 1) % list6.Count]));
				list5.Add($"coedge {"$-1"} -1 {"$-1"} {R(num15 + 3 * num28 + (num29 + 1) % 3)} {R(num15 + 3 * num28 + (num29 + 2) % 3)} {value4} {R(num16 + num31)} {(array4[num30] ? "reversed" : "forward")} {R(num13 + num28)} {"$-1"} #");
			}
		}
		for (int num32 = 0; num32 < count4; num32++)
		{
			(double, double, double) b2 = Pt(vertices, list[list2[num32]]);
			(double, double, double) a4 = Pt(vertices, list[list3[num32]]);
			list5.Add($"edge {"$-1"} -1 {"$-1"} {R(num18 + list2[num32])} 0 {R(num18 + list3[num32])} {D(Len(Sub(a4, b2)))} {R(num15 + list4[num32][0])} {R(num17 + num32)} forward @7 unknown #");
		}
		for (int num33 = 0; num33 < count4; num33++)
		{
			(double, double, double) b3 = Pt(vertices, list[list2[num33]]);
			(double, double, double) a5 = Sub(Pt(vertices, list[list3[num33]]), b3);
			double num34 = Len(a5);
			list5.Add($"straight-curve {"$-1"} -1 {"$-1"} {D(b3.Item1)} {D(b3.Item2)} {D(b3.Item3)} {D(a5.Item1 / num34)} {D(a5.Item2 / num34)} {D(a5.Item3 / num34)} I I #");
		}
		for (int num35 = 0; num35 < count2; num35++)
		{
			list5.Add($"vertex {"$-1"} -1 {"$-1"} {R(num16 + array5[num35])} {R(num19 + num35)} #");
		}
		for (int num36 = 0; num36 < count2; num36++)
		{
			(double, double, double) tuple3 = Pt(vertices, list[num36]);
			list5.Add($"point {"$-1"} -1 {"$-1"} {D(tuple3.Item1)} {D(tuple3.Item2)} {D(tuple3.Item3)} #");
		}
		list5.Add("End-of-ACIS-data ");
		return list5.ToArray();
		static string R(int i)
		{
			return "$" + i.ToString(Inv);
		}
	}

	private static (double x, double y, double z) Pt(double[] v, int i)
	{
		return (x: v[3 * i], y: v[3 * i + 1], z: v[3 * i + 2]);
	}

	private static (double x, double y, double z) Sub((double x, double y, double z) a, (double x, double y, double z) b)
	{
		return (x: a.x - b.x, y: a.y - b.y, z: a.z - b.z);
	}

	private static (double x, double y, double z) Cross((double x, double y, double z) a, (double x, double y, double z) b)
	{
		return (x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x);
	}

	private static double Dot((double x, double y, double z) a, (double x, double y, double z) b)
	{
		return a.x * b.x + a.y * b.y + a.z * b.z;
	}

	private static double Len((double x, double y, double z) a)
	{
		return Math.Sqrt(Dot(a, a));
	}

	public static SatModel Read(IReadOnlyList<string> lines)
	{
		List<string> errors = new List<string>();
		if (lines.Count < 4)
		{
			throw new TerraException(FormatMessages.E433("ACIS", "fewer than 4 lines"));
		}
		string[] array = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (array.Length < 4 || !int.TryParse(array[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result != 700)
		{
			throw new TerraException(FormatMessages.E433("ACIS", "unsupported SAT version '" + lines[0].Trim() + "' (expected 700)"));
		}
		List<string> strs;
		string product = (ParseStrings(lines[1], out strs) ? (strs.FirstOrDefault() ?? "") : "");
		string[] array2 = lines[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (array2.Length < 3 || !double.TryParse(array2[0], NumberStyles.Float, Inv, out var _))
		{
			errors.Add("header line 3 (units, tolerances) is malformed");
		}
		List<Rec> recs = new List<Rec>();
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		for (int k = 3; k < lines.Count; k++)
		{
			string text = lines[k].Trim();
			if (text.StartsWith("End-of-ACIS-data"))
			{
				flag = true;
				break;
			}
			if (text.Length != 0)
			{
				stringBuilder.Append(text).Append(' ');
				if (text.EndsWith('#'))
				{
					List<string> list = Tokenize(stringBuilder.ToString());
					stringBuilder.Clear();
					recs.Add(new Rec
					{
						Type = list[0],
						F = list.Skip(1).ToList(),
						Index = recs.Count
					});
				}
			}
		}
		if (!flag)
		{
			errors.Add("missing End-of-ACIS-data");
		}
		if (stringBuilder.Length > 0)
		{
			errors.Add("a record is not terminated by '#'");
		}
		int j = recs.Count;
		List<Rec> list2 = recs.Where((Rec r) => r.Type == "body").ToList();
		if (list2.Count != 1)
		{
			errors.Add($"expected exactly one body, found {list2.Count}");
		}
		List<Rec> list3 = recs.Where((Rec r) => r.Type == "face").ToList();
		Dictionary<int, List<int>> dictionary = new Dictionary<int, List<int>>();
		Dictionary<int, (double x, double y, double z)> vertPos = new Dictionary<int, (double, double, double)>();
		int num = 3;
		foreach (Rec item5 in recs.Where((Rec r) => r.Type == "point"))
		{
			try
			{
				vertPos[item5.Index] = (item5.Num(num), item5.Num(num + 1), item5.Num(num + 2));
			}
			catch (Exception ex)
			{
				errors.Add($"point #{item5.Index}: {ex.Message}");
			}
		}
		Dictionary<int, int> vertexPoint = new Dictionary<int, int>();
		foreach (Rec item6 in recs.Where((Rec r) => r.Type == "vertex"))
		{
			RefOf(item6, num, "edge");
			int num2 = RefOf(item6, num + 1, "point");
			if (num2 >= 0)
			{
				vertexPoint[item6.Index] = num2;
			}
		}
		int num3 = ((list2.Count == 1) ? RefOf(list2[0], num, "lump") : (-1));
		List<int> list4 = new List<int>();
		int num4 = 0;
		int num5 = 0;
		for (int num6 = num3; num6 >= 0; num6 = RefOf(recs[num6], num, "lump", allowNull: true))
		{
			num5++;
			int num7 = RefOf(recs[num6], num + 1, "shell");
			if (RefOf(recs[num6], num + 2, "body") != list2[0].Index)
			{
				errors.Add($"lump #{num6}: back pointer to body is wrong");
			}
			for (int num8 = num7; num8 >= 0; num8 = RefOf(recs[num8], num, "shell", allowNull: true))
			{
				num4++;
				HashSet<int> hashSet = new HashSet<int>();
				for (int num9 = RefOf(recs[num8], num + 2, "face", allowNull: true); num9 >= 0; num9 = RefOf(recs[num9], num, "face", allowNull: true))
				{
					if (!hashSet.Add(num9))
					{
						errors.Add($"face list of shell #{num8} loops at face #{num9}");
						break;
					}
					list4.Add(num9);
				}
				if (RefOf(recs[num8], num + 4, "lump") != num6)
				{
					errors.Add($"shell #{num8}: back pointer to lump is wrong");
				}
			}
			if (num5 > j)
			{
				break;
			}
		}
		if (list4.Count != list3.Count)
		{
			errors.Add($"{list3.Count} face records but {list4.Count} reachable from the body");
		}
		List<double> verts = new List<double>();
		List<int> list5 = new List<int>();
		Dictionary<int, int> vDense = new Dictionary<int, int>();
		double num10 = 0.0;
		double num11 = 0.0;
		int num12 = 0;
		int num13 = 0;
		Dictionary<(int, int), int> dictionary2 = new Dictionary<(int, int), int>();
		foreach (int item7 in list4)
		{
			Rec rec = recs[item7];
			if (rec.F.Count < num + 6)
			{
				errors.Add($"face #{item7}: too few fields");
				continue;
			}
			int num14 = RefOf(rec, num + 1, "loop");
			int num15 = RefOf(rec, num + 4, "plane-surface");
			if (RefOf(rec, num + 2, "shell") < 0)
			{
				continue;
			}
			bool flag2 = rec.F[num + 5] == "reversed";
			if (num14 < 0 || num15 < 0)
			{
				continue;
			}
			if (RefOf(recs[num14], num, "loop", allowNull: true) != -1)
			{
				errors.Add($"face #{item7}: more than one loop (holes are not produced by this writer)");
			}
			num12++;
			if (RefOf(recs[num14], num + 2, "face") != item7)
			{
				errors.Add($"loop #{num14}: back pointer to face is wrong");
			}
			int num16 = RefOf(recs[num14], num + 1, "coedge");
			if (num16 < 0)
			{
				continue;
			}
			List<int> list6 = new List<int>();
			List<int> list7 = new List<int>();
			int num17 = num16;
			int num18 = 0;
			do
			{
				Rec rec2 = recs[num17];
				num13++;
				int num19 = RefOf(rec2, num, "coedge");
				int num20 = RefOf(rec2, num + 1, "coedge");
				int num21 = RefOf(rec2, num + 3, "edge");
				bool flag3 = rec2.F[num + 4] == "reversed";
				if (RefOf(rec2, num + 5, "loop") != num14)
				{
					errors.Add($"coedge #{num17}: loop pointer is wrong");
				}
				if (num19 < 0 || num20 < 0 || num21 < 0)
				{
					break;
				}
				if (RefOf(recs[num19], num + 1, "coedge") != num17)
				{
					errors.Add($"coedge #{num17}: next/prev links are inconsistent");
				}
				int num22 = RefOf(recs[num21], num, "vertex");
				int num23 = RefOf(recs[num21], num + 2, "vertex");
				if (num22 < 0 || num23 < 0)
				{
					break;
				}
				int num24 = (flag3 ? num23 : num22);
				int item = (flag3 ? num22 : num23);
				list6.Add(num17);
				list7.Add(num24);
				dictionary2[(num24, item)] = dictionary2.GetValueOrDefault((num24, item)) + 1;
				if (!dictionary.TryGetValue(num21, out var value))
				{
					value = (dictionary[num21] = new List<int>());
				}
				value.Add(num17);
				num17 = num19;
				if (++num18 > 1000000)
				{
					errors.Add($"loop #{num14} does not close");
					break;
				}
			}
			while (num17 != num16);
			if (list6.Count < 3)
			{
				errors.Add($"face #{item7}: loop has {list6.Count} coedges");
				continue;
			}
			for (int l = 0; l < list6.Count; l++)
			{
				Rec rec3 = recs[list6[l]];
				int index = rec3.Ref(num + 3);
				bool num25 = rec3.F[num + 4] == "reversed";
				int num26 = recs[index].Ref(num);
				int num27 = recs[index].Ref(num + 2);
				if ((num25 ? num26 : num27) != list7[(l + 1) % list6.Count])
				{
					errors.Add($"face #{item7}: coedge chain is not continuous at coedge #{list6[l]}");
				}
			}
			Rec rec4 = recs[num15];
			(double, double, double) b = (rec4.Num(num), rec4.Num(num + 1), rec4.Num(num + 2));
			(double, double, double) tuple = (rec4.Num(num + 3), rec4.Num(num + 4), rec4.Num(num + 5));
			if (flag2)
			{
				tuple = (-tuple.Item1, -tuple.Item2, -tuple.Item3);
			}
			List<(double, double, double)> list9 = list7.Select(delegate(int vr)
			{
				DenseOf(vr);
				return vertPos[vertexPoint[vr]];
			}).ToList();
			double num28 = Len(tuple);
			if (Math.Abs(num28 - 1.0) > 1E-09)
			{
				errors.Add(System.FormattableString.Invariant($"plane #{num15}: normal is not a unit vector (length {num28:R})"));
			}
			foreach (var item8 in list9)
			{
				num10 = Math.Max(num10, Math.Abs(Dot(Sub(item8, b), tuple)) / Math.Max(1E-300, num28));
			}
			double num29 = 0.0;
			double num30 = 0.0;
			double num31 = 0.0;
			for (int m = 0; m < list9.Count; m++)
			{
				(double, double, double) tuple2 = list9[m];
				(double, double, double) tuple3 = list9[(m + 1) % list9.Count];
				num29 += (tuple2.Item2 - tuple3.Item2) * (tuple2.Item3 + tuple3.Item3);
				num30 += (tuple2.Item3 - tuple3.Item3) * (tuple2.Item1 + tuple3.Item1);
				num31 += (tuple2.Item1 - tuple3.Item1) * (tuple2.Item2 + tuple3.Item2);
			}
			if (Dot((x: num29, y: num30, z: num31), tuple) <= 0.0)
			{
				errors.Add($"face #{item7}: loop direction disagrees with the plane normal");
			}
			for (int n = 1; n + 1 < list7.Count; n++)
			{
				int item2 = DenseOf(list7[0]);
				int item3 = DenseOf(list7[n]);
				int item4 = DenseOf(list7[n + 1]);
				list5.Add(item2);
				list5.Add(item3);
				list5.Add(item4);
				(double, double, double) a = list9[0];
				(double, double, double) a2 = list9[n];
				(double, double, double) b2 = list9[n + 1];
				num11 += Dot(a, Cross(a2, b2)) / 6.0;
			}
		}
		int num32 = 0;
		int num33 = 0;
		foreach (KeyValuePair<int, List<int>> item9 in dictionary)
		{
			item9.Deconstruct(out var key, out var value2);
			int num34 = key;
			List<int> list10 = value2;
			Rec rec5 = recs[num34];
			int num35 = RefOf(rec5, num + 4, "coedge");
			if (num35 >= 0 && !list10.Contains(num35))
			{
				errors.Add($"edge #{num34}: its coedge pointer is not one of its coedges");
			}
			int num36 = RefOf(rec5, num + 5, "straight-curve");
			if (list10.Count == 1)
			{
				num32++;
			}
			else if (list10.Count > 2)
			{
				num33++;
			}
			HashSet<int> hashSet2 = new HashSet<int>();
			int num37 = list10[0];
			int num38 = num37;
			int num39 = 0;
			do
			{
				hashSet2.Add(num38);
				int num40 = RefOf(recs[num38], num + 2, "coedge", allowNull: true);
				if (num40 == -1)
				{
					break;
				}
				num38 = num40;
			}
			while (num38 != num37 && ++num39 < 100000);
			if (list10.Count > 1 && (hashSet2.Count != list10.Count || num38 != num37))
			{
				errors.Add($"edge #{num34}: partner ring has {hashSet2.Count} members for {list10.Count} coedges");
			}
			if (list10.Count == 1 && RefOf(recs[list10[0]], num + 2, "coedge", allowNull: true) != -1)
			{
				errors.Add($"edge #{num34}: single coedge has a partner");
			}
			if (num36 >= 0)
			{
				Rec rec6 = recs[num36];
				(double, double, double) a3 = (rec6.Num(num), rec6.Num(num + 1), rec6.Num(num + 2));
				(double, double, double) tuple4 = (rec6.Num(num + 3), rec6.Num(num + 4), rec6.Num(num + 5));
				int num41 = RefOf(rec5, num, "vertex");
				int num42 = RefOf(rec5, num + 2, "vertex");
				if (num41 >= 0 && num42 >= 0 && vertexPoint.TryGetValue(num41, out var value3) && vertexPoint.TryGetValue(num42, out var value4))
				{
					(double, double, double) b3 = vertPos[value3];
					(double, double, double) tuple5 = vertPos[value4];
					double val = Len(Sub(tuple5, b3));
					double num43 = rec5.Num(num + 3);
					(double, double, double) a4 = (a3.Item1 + tuple4.Item1 * num43, a3.Item2 + tuple4.Item2 * num43, a3.Item3 + tuple4.Item3 * num43);
					double num44 = 1E-09 * Math.Max(1.0, val);
					if (Len(Sub(a3, b3)) > num44 || Len(Sub(a4, tuple5)) > num44)
					{
						errors.Add($"edge #{num34}: straight curve does not run from its start vertex to its end vertex");
					}
				}
			}
			if (list10.Count == 2)
			{
				(int, int) tuple6 = Dir(recs, list10[0], num);
				(int, int) tuple7 = Dir(recs, list10[1], num);
				if (tuple6.Item1 != tuple7.Item2 || tuple6.Item2 != tuple7.Item1)
				{
					errors.Add($"edge #{num34}: its two faces traverse it in the same direction (inconsistent orientation)");
				}
			}
		}
		int count = vDense.Count;
		int count2 = dictionary.Count;
		int count3 = list4.Count;
		SatReport report = new SatReport(list2.Count, num5, num4, count3, num12, num13, count2, count, Count("point"), num32, num33, count - count2 + count3, num32 == 0 && num33 == 0, num11, num10, errors);
		return new SatModel(new MeshData(verts.ToArray(), list5.ToArray()), report, "7.0", product);
		int Count(string t)
		{
			string t2 = t;
			return recs.Count((Rec r) => r.Type == t2);
		}
		int DenseOf(int vertexRec)
		{
			if (!vDense.TryGetValue(vertexRec, out var value5))
			{
				if (!vertexPoint.TryGetValue(vertexRec, out var value6) || !vertPos.TryGetValue(value6, out (double, double, double) value7))
				{
					errors.Add($"vertex #{vertexRec} has no point");
					return 0;
				}
				value5 = vDense.Count;
				vDense[vertexRec] = value5;
				verts.Add(value7.Item1);
				verts.Add(value7.Item2);
				verts.Add(value7.Item3);
			}
			return value5;
		}
		bool Ok(int p, string type)
		{
			if (p >= 0 && p < j)
			{
				return recs[p].Type == type;
			}
			return false;
		}
		int RefOf(Rec r, int i, string type, bool allowNull = false)
		{
			int num45;
			try
			{
				num45 = r.Ref(i);
			}
			catch (Exception ex2)
			{
				errors.Add(ex2.Message);
				return -2;
			}
			if (num45 == -1)
			{
				if (!allowNull)
				{
					errors.Add($"{r.Type} #{r.Index}: required pointer {i} is null");
				}
				return -1;
			}
			if (!Ok(num45, type))
			{
				errors.Add($"{r.Type} #{r.Index}: pointer {i} -> #{num45} is not a {type}");
				return -2;
			}
			return num45;
		}
	}

	private static (int from, int to) Dir(List<Rec> recs, int coedge, int hdr)
	{
		Rec rec = recs[coedge];
		int index = rec.Ref(hdr + 3);
		bool num = rec.F[hdr + 4] == "reversed";
		int num2 = recs[index].Ref(hdr);
		int num3 = recs[index].Ref(hdr + 2);
		if (!num)
		{
			return (from: num2, to: num3);
		}
		return (from: num3, to: num2);
	}

	private static List<string> Tokenize(string s)
	{
		List<string> list = new List<string>();
		int num = 0;
		while (num < s.Length)
		{
			if (s[num] == ' ')
			{
				num++;
			}
			else if (s[num] == '@' && num + 1 < s.Length && char.IsDigit(s[num + 1]))
			{
				int i;
				for (i = num + 1; i < s.Length && char.IsDigit(s[i]); i++)
				{
				}
				int num2 = Compat.ParseInt32(s.AsSpan(num + 1, i - num - 1), NumberStyles.Integer, Inv);
				int num3 = Math.Min(s.Length, i + 1);
				int num4 = Math.Min(s.Length, num3 + num2);
				list.Add(s.Substring(num3, num4 - num3));
				num = num4;
			}
			else
			{
				int j;
				for (j = num; j < s.Length && s[j] != ' '; j++)
				{
				}
				list.Add(s.Substring(num, j - num));
				num = j;
			}
		}
		if (list.Count > 0)
		{
			if (list[list.Count - 1] == "#")
			{
				list.RemoveAt(list.Count - 1);
			}
		}
		return list;
	}

	private static bool ParseStrings(string line, out List<string> strs)
	{
		strs = new List<string>();
		int i = 0;
		while (i < line.Length)
		{
			for (; i < line.Length && line[i] == ' '; i++)
			{
			}
			if (i >= line.Length)
			{
				break;
			}
			if (line[i] == '@')
			{
				i++;
			}
			int j;
			for (j = i; j < line.Length && char.IsDigit(line[j]); j++)
			{
			}
			if (j == i)
			{
				return false;
			}
			int num = Compat.ParseInt32(line.AsSpan(i, j - i), NumberStyles.Integer, Inv);
			int num2 = Math.Min(line.Length, j + 1);
			strs.Add(line.Substring(num2, Math.Min(num, line.Length - num2)));
			i = num2 + num;
		}
		return strs.Count > 0;
	}
}
