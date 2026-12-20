using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class SolidBuilder
{
	public static SolidResult Build(SurfaceResult top, SolidOptions opt, ShellField? field = null, int fieldBlock = 0)
	{
		BuildLog buildLog = new BuildLog();
		double[] v = top.Vertices;
		int[] t = top.Triangles;
		int num = v.Length / 3;
		long[] keys = new long[t.Length];
		Par.ForBlocks(t.Length / 3, 8192, delegate(long f0, long f1)
		{
			for (long num18 = f0; num18 < f1; num18++)
			{
				int num19 = t[3 * num18];
				int num20 = t[3 * num18 + 1];
				int num21 = t[3 * num18 + 2];
				keys[3 * num18] = K(num19, num20);
				keys[3 * num18 + 1] = K(num20, num21);
				keys[3 * num18 + 2] = K(num21, num19);
			}
		});
		Array.Sort(keys);
		bool[] isBoundary = new bool[keys.Length];
		Par.ForBlocks(keys.Length, 16384, delegate(long i0, long i1)
		{
			for (long num16 = i0; num16 < i1; num16++)
			{
				long num17 = keys[num16];
				int b2 = (int)(num17 >> 32);
				int a2 = (int)(num17 & 0xFFFFFFFFu);
				if (num16 <= 0 || keys[num16 - 1] != num17)
				{
					isBoundary[num16] = Array.BinarySearch(keys, K(a2, b2)) < 0;
				}
			}
		});
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		for (int j = 0; j < keys.Length; j++)
		{
			if (isBoundary[j])
			{
				Cancel.Poll();
				int num2 = (int)(keys[j] >> 32);
				int value = (int)(keys[j] & 0xFFFFFFFFu);
				if (!dictionary.TryAdd(num2, value))
				{
					throw new TerraException(Messages.E160($"vertex {num2} starts two boundary edges: two parts of the area touch at a single node"));
				}
			}
		}
		if (dictionary.Count == 0)
		{
			throw new TerraException(Messages.E301("surface has no boundary"));
		}
		int num3 = dictionary.Keys.Min();
		List<int> list = new List<int>();
		int value2 = num3;
		do
		{
			list.Add(value2);
			if (!dictionary.TryGetValue(value2, out value2))
			{
				throw new TerraException(Messages.E401("open boundary chain"));
			}
		}
		while (value2 != num3 && list.Count <= dictionary.Count);
		if (list.Count != dictionary.Count)
		{
			throw new TerraException(Messages.E401($"boundary has {dictionary.Count} edges but the main loop has {list.Count}: voids or several regions"));
		}
		double num4 = double.MaxValue;
		double val = double.MinValue;
		for (int k = 0; k < num; k++)
		{
			num4 = Math.Min(num4, v[3 * k + 2]);
			val = Math.Max(val, v[3 * k + 2]);
		}
		if (opt.Base == BaseType.Shell && (!(opt.ShellThickness > 0.0) || !Compat.IsFinite(opt.ShellThickness)))
		{
			throw new TerraException(new Msg("E411", Severity.Block, "The shell thickness must be a positive number.", opt.ShellThickness.ToString(CultureInfo.InvariantCulture), "Enter a thickness above zero."));
		}
		double? baseElevation = opt.BaseElevation;
		if (baseElevation.HasValue)
		{
			double valueOrDefault = baseElevation.GetValueOrDefault();
			if (!Compat.IsFinite(valueOrDefault))
			{
				throw new TerraException(new Msg("E412", Severity.Block, "The base elevation must be a finite number.", valueOrDefault.ToString(CultureInfo.InvariantCulture), "Enter an elevation in metres or leave it blank."));
			}
		}
		double num5 = opt.ResolveBase(num4);
		if (opt.Base != BaseType.Shell && !(num5 < num4))
		{
			throw new TerraException(new Msg("E410", Severity.Block, "The base elevation must be below the lowest terrain point.", $"base {num5}, lowest {num4}", "Choose a lower base."));
		}
		if (opt.Base == BaseType.Plinth)
		{
			return PlinthSolid.Build(top, opt, num5, list, buildLog);
		}
		if (opt.Base == BaseType.Stepped)
		{
			return SteppedSolid.Build(top, opt, num5, list, buildLog);
		}
		if (opt.Base == BaseType.Flat && opt.CleanWalls)
		{
			return PlinthSolid.BuildCleanFlat(top, num5, list, buildLog);
		}
		if (opt.Base == BaseType.Shell && opt.CleanWalls)
		{
			buildLog.Add("solid", SolidMessages.W780("the shell's bottom follows the terrain, so its wall faces have nothing coplanar to merge").ToString());
		}
		List<double> list2 = new List<double>(v);
		List<int> list3 = new List<int>(t);
		int shellSmoothing = 0;
		double num6 = opt.ShellThickness;
		string text;
		if (opt.Base == BaseType.Shell)
		{
			text = "SHELL";
			int num7 = num;
			if (opt.ShellOffset == ShellOffset.Vertical)
			{
				for (int l = 0; l < num; l++)
				{
					list2.Add(v[3 * l]);
					list2.Add(v[3 * l + 1]);
					list2.Add(v[3 * l + 2] - opt.ShellThickness);
				}
				num5 = num4 - opt.ShellThickness;
			}
			else
			{
				if (field == null)
				{
					field = ShellField.Build(new SurfaceResult[1] { top }, opt.ShellThickness, opt.ModelExaggeration);
					fieldBlock = 0;
				}
				double[] array = field.Normals[fieldBlock];
				double exaggeration = field.Exaggeration;
				double thickness = field.Thickness;
				double num8 = double.MaxValue;
				for (int m = 0; m < num; m++)
				{
					double num9 = v[3 * m + 2] - thickness * array[3 * m + 2] / exaggeration;
					list2.Add(v[3 * m] - thickness * array[3 * m]);
					list2.Add(v[3 * m + 1] - thickness * array[3 * m + 1]);
					list2.Add(num9);
					num8 = Math.Min(num8, num9);
				}
				num5 = num8;
				shellSmoothing = field.Iterations;
				num6 = thickness;
				buildLog.Add("solid", field.Describe());
			}
			for (int n = 0; n < t.Length; n += 3)
			{
				list3.Add(t[n] + num7);
				list3.Add(t[n + 2] + num7);
				list3.Add(t[n + 1] + num7);
			}
			for (int num10 = 0; num10 < list.Count; num10++)
			{
				int num11 = list[num10];
				int num12 = list[(num10 + 1) % list.Count];
				AddWall(list3, num11, num12, num11 + num7, num12 + num7);
			}
		}
		else
		{
			text = "FLAT";
			Dictionary<int, int> bottom = new Dictionary<int, int>();
			foreach (int item4 in list)
			{
				bottom[item4] = list2.Count / 3;
				list2.Add(v[3 * item4]);
				list2.Add(v[3 * item4 + 1]);
				list2.Add(num5);
			}
			for (int num13 = 0; num13 < list.Count; num13++)
			{
				int num14 = list[num13];
				int num15 = list[(num13 + 1) % list.Count];
				AddWall(list3, num14, num15, bottom[num14], bottom[num15]);
			}
			foreach (var (item, item2, item3) in EarClip(list.Select((int a) => (bottom[a], v[3 * a], v[3 * a + 1])).ToList()))
			{
				list3.Add(item);
				list3.Add(item3);
				list3.Add(item2);
			}
		}
		buildLog.Add("solid", $"base={text} baseZ={num5} boundaryEdges={list.Count} faces={list3.Count / 3}");
		return new SolidResult(list2.ToArray(), list3.ToArray(), num5, t.Length / 3, num, buildLog, text, (text == "SHELL") ? num6 : 0.0, text == "SHELL" && opt.ShellOffset == ShellOffset.Normal, shellSmoothing);
		static long K(int a, int b)
		{
			return ((long)a << 32) | (uint)b;
		}
	}

	private static void AddWall(List<int> tris, int a, int b, int a2, int b2)
	{
		tris.Add(a);
		tris.Add(a2);
		tris.Add(b2);
		tris.Add(a);
		tris.Add(b2);
		tris.Add(b);
	}

	public static List<(int, int, int)> EarClip(List<(int id, double x, double y)> poly)
	{
		List<(int id, double x, double y)> poly2 = poly;
		int count = poly2.Count;
		List<(int, int, int)> list = new List<(int, int, int)>(Math.Max(0, count - 2));
		if (count < 3)
		{
			return list;
		}
		int[] prev = new int[count];
		int[] next = new int[count];
		for (int i = 0; i < count; i++)
		{
			prev[i] = (i + count - 1) % count;
			next[i] = (i + 1) % count;
		}
		HashSet<int> hashSet = new HashSet<int>();
		for (int j = 0; j < count; j++)
		{
			if (!StrictConvex(j))
			{
				hashSet.Add(j);
			}
		}
		bool[] array = new bool[count];
		Compat.Fill(array, value: true);
		int num = count;
		int num2 = 0;
		while (num > 3)
		{
			if ((num & 0xF) == 0)
			{
				Cancel.Poll();
			}
			int num3 = -1;
			int num4 = num2;
			int num5 = 0;
			while (num5 < num)
			{
				if (!hashSet.Contains(num4))
				{
					int num6 = prev[num4];
					int num7 = next[num4];
					bool flag = true;
					foreach (int item in hashSet)
					{
						if (item != num6 && item != num4 && item != num7 && Cross(num6, num4, item) >= 0.0 && Cross(num4, num7, item) >= 0.0 && Cross(num7, num6, item) >= 0.0)
						{
							flag = false;
							break;
						}
					}
					if (flag)
					{
						num3 = num4;
						break;
					}
				}
				num5++;
				num4 = next[num4];
			}
			if (num3 < 0)
			{
				throw new TerraException(Messages.E301("base polygon could not be triangulated (no ear found)"));
			}
			int num8 = prev[num3];
			int num9 = next[num3];
			list.Add((poly2[num8].id, poly2[num3].id, poly2[num9].id));
			array[num3] = false;
			num--;
			next[num8] = num9;
			prev[num9] = num8;
			hashSet.Remove(num3);
			int[] array2 = new int[2] { num8, num9 };
			foreach (int num10 in array2)
			{
				if (StrictConvex(num10))
				{
					hashSet.Remove(num10);
				}
				else
				{
					hashSet.Add(num10);
				}
			}
			num2 = num8;
		}
		int num11 = num2;
		while (!array[num11])
		{
			num11 = next[num11];
		}
		int num12 = next[num11];
		int num13 = next[num12];
		if (Cross(num11, num12, num13) <= 0.0)
		{
			throw new TerraException(Messages.E301("base polygon left a degenerate triangle"));
		}
		list.Add((poly2[num11].id, poly2[num12].id, poly2[num13].id));
		return list;
		double Cross(int a, int b, int c)
		{
			return (poly2[b].x - poly2[a].x) * (poly2[c].y - poly2[a].y) - (poly2[b].y - poly2[a].y) * (poly2[c].x - poly2[a].x);
		}
		bool StrictConvex(int v)
		{
			return Cross(prev[v], v, next[v]) > 0.0;
		}
	}
}
