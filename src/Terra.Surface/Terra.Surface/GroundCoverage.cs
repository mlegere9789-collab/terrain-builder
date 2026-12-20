using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class GroundCoverage
{
	public const long MaxCells = 268435456L;

	public static UnderBuildingResult FromPoints(PointSet pts, ISet<int> ground, int buildingClass, CoverageGrid grid, Func<double, double, bool>? inside, float[]? zCells, UnderBuildingOptions opt)
	{
		long count = grid.Count;
		if (count > 268435456)
		{
			throw new TerraException(Messages.E140(count, 268435456L));
		}
		bool[] array = new bool[count];
		bool[] array2 = new bool[count];
		double num = double.MaxValue;
		double num2 = double.MinValue;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		bool flag = false;
		for (int i = 0; i < pts.Count; i++)
		{
			int num5 = pts.Class[i];
			bool flag2 = ground.Contains(num5);
			bool flag3 = num5 == buildingClass;
			if (!flag2 && !flag3)
			{
				continue;
			}
			double num6 = pts.X[i];
			double num7 = pts.Y[i];
			long num8 = (long)Math.Floor((num6 - grid.X0) / grid.Cell);
			long num9 = (long)Math.Floor((grid.Y1 - num7) / grid.Cell);
			if (flag2)
			{
				num = Math.Min(num, num6);
				num2 = Math.Max(num2, num6);
				num3 = Math.Min(num3, num7);
				num4 = Math.Max(num4, num7);
				flag = true;
			}
			if (num8 >= 0 && num9 >= 0 && num8 < grid.Cols && num9 < grid.Rows)
			{
				if (flag2)
				{
					array[num9 * grid.Cols + num8] = true;
				}
				else
				{
					array2[num9 * grid.Cols + num8] = true;
				}
			}
		}
		UnderBuildingResult underBuildingResult = new UnderBuildingResult
		{
			Grid = grid,
			Origin = "point cloud (classes " + string.Join(",", ground.OrderBy((int x) => x)) + ")"
		};
		if (!flag)
		{
			underBuildingResult.Notes.Add("the point cloud holds no ground point in the area: nothing to compare");
			return underBuildingResult;
		}
		bool[] array3 = new bool[count];
		bool[] array4 = new bool[count];
		for (int j = 0; j < grid.Rows; j++)
		{
			for (int k = 0; k < grid.Cols; k++)
			{
				double num10 = grid.CenterX(k);
				double num11 = grid.CenterY(j);
				if (!(num10 < num) && !(num10 > num2) && !(num11 < num3) && !(num11 > num4) && (inside == null || inside(num10, num11)))
				{
					long num12 = (long)j * (long)grid.Cols + k;
					array4[num12] = true;
					if (!array[num12])
					{
						array3[num12] = true;
					}
				}
			}
		}
		Finish(underBuildingResult, array3, array4, array2, zCells, opt, "UnderBuilding");
		return underBuildingResult;
	}

	public static UnderBuildingResult FromNodata(float[] z, float nodata, CoverageGrid grid, Func<double, double, bool>? inside, UnderBuildingOptions opt)
	{
		long count = grid.Count;
		if (count > 268435456)
		{
			throw new TerraException(Messages.E140(count, 268435456L));
		}
		if (z.LongLength != count)
		{
			throw new ArgumentException("the grid and the values differ in size");
		}
		bool[] array = new bool[count];
		bool[] array2 = new bool[count];
		for (int i = 0; i < grid.Rows; i++)
		{
			for (int j = 0; j < grid.Cols; j++)
			{
				if (inside == null || inside(grid.CenterX(j), grid.CenterY(i)))
				{
					long num = (long)i * (long)grid.Cols + j;
					array2[num] = true;
					float num2 = z[num];
					if (num2 == nodata || float.IsNaN(num2))
					{
						array[num] = true;
					}
				}
			}
		}
		UnderBuildingResult obj = new UnderBuildingResult
		{
			Grid = grid,
			Origin = "elevation grid (nodata nodes)"
		};
		Finish(obj, array, array2, null, null, opt, "NoData");
		return obj;
	}

	private static void Finish(UnderBuildingResult res, bool[] gap, bool[] analysed, bool[]? building, float[]? z, UnderBuildingOptions opt, string defaultKind)
	{
		CoverageGrid grid = res.Grid;
		int cols = grid.Cols;
		int rows = grid.Rows;
		long num = 0L;
		long num2 = 0L;
		for (long num3 = 0L; num3 < gap.LongLength; num3++)
		{
			if (analysed[num3])
			{
				num++;
			}
			if (gap[num3])
			{
				num2++;
			}
		}
		res.CellsAnalysed = num;
		res.CellsInGaps = num2;
		int[] array = new int[gap.Length];
		int num4 = 0;
		Stack<int> stack = new Stack<int>();
		List<int> list = new List<int> { 0 };
		for (int i = 0; i < gap.Length; i++)
		{
			if (!gap[i] || array[i] != 0)
			{
				continue;
			}
			num4++;
			int num5 = 0;
			array[i] = num4;
			stack.Push(i);
			while (stack.Count > 0)
			{
				int num6 = stack.Pop();
				num5++;
				int num7 = num6 % cols;
				int num8 = num6 / cols;
				if (num7 > 0 && gap[num6 - 1] && array[num6 - 1] == 0)
				{
					array[num6 - 1] = num4;
					stack.Push(num6 - 1);
				}
				if (num7 < cols - 1 && gap[num6 + 1] && array[num6 + 1] == 0)
				{
					array[num6 + 1] = num4;
					stack.Push(num6 + 1);
				}
				if (num8 > 0 && gap[num6 - cols] && array[num6 - cols] == 0)
				{
					array[num6 - cols] = num4;
					stack.Push(num6 - cols);
				}
				if (num8 < rows - 1 && gap[num6 + cols] && array[num6 + cols] == 0)
				{
					array[num6 + cols] = num4;
					stack.Push(num6 + cols);
				}
			}
			list.Add(num5);
		}
		double num9 = grid.Cell * grid.Cell;
		int num10 = 0;
		int[] array2 = new int[num4 + 1];
		for (int j = 1; j <= num4; j++)
		{
			if ((double)list[j] * num9 < opt.MinArea)
			{
				res.DiscardedSmall++;
			}
			else
			{
				num10 = (array2[j] = num10 + 1);
			}
		}
		if (num10 == 0)
		{
			return;
		}
		int[] array3 = new int[num10 + 1];
		int[] array4 = new int[num10 + 1];
		double[] array5 = new double[num10 + 1];
		double[] array6 = new double[num10 + 1];
		double[] array7 = new double[num10 + 1];
		double[] array8 = new double[num10 + 1];
		double[] array9 = new double[num10 + 1];
		int[] array10 = new int[num10 + 1];
		for (int k = 1; k <= num10; k++)
		{
			array7[k] = double.MaxValue;
			array8[k] = double.MinValue;
		}
		for (int l = 0; l < gap.Length; l++)
		{
			int num11 = array[l];
			if (num11 != 0 && array2[num11] != 0)
			{
				int num12 = array2[num11];
				int col = l % cols;
				int row = l / cols;
				array3[num12]++;
				array5[num12] += grid.CenterX(col);
				array6[num12] += grid.CenterY(row);
				if (building != null && building[l])
				{
					array4[num12]++;
				}
				if (z != null && Compat.IsFinite(z[l]))
				{
					double num13 = z[l];
					array7[num12] = Math.Min(array7[num12], num13);
					array8[num12] = Math.Max(array8[num12], num13);
					array9[num12] += num13;
					array10[num12]++;
				}
			}
		}
		List<double[]>[] array11 = Outlines(array, array2, num10, grid);
		for (int m = 1; m <= num10; m++)
		{
			double num14 = ((array3[m] == 0) ? 0.0 : ((double)array4[m] / (double)array3[m]));
			string text = ((building == null) ? defaultKind : ((num14 >= opt.MinBuildingFraction) ? "UnderBuilding" : "NoGroundPoints"));
			double num15 = double.MaxValue;
			double num16 = double.MaxValue;
			double num17 = double.MinValue;
			double num18 = double.MinValue;
			double num19 = 0.0;
			foreach (double[] item in array11[m])
			{
				int num20 = item.Length / 2;
				for (int n = 0; n < num20; n++)
				{
					num15 = Math.Min(num15, item[2 * n]);
					num17 = Math.Max(num17, item[2 * n]);
					num16 = Math.Min(num16, item[2 * n + 1]);
					num18 = Math.Max(num18, item[2 * n + 1]);
					int num21 = (n + 1) % num20;
					num19 += Math.Sqrt((item[2 * num21] - item[2 * n]) * (item[2 * num21] - item[2 * n]) + (item[2 * num21 + 1] - item[2 * n + 1]) * (item[2 * num21 + 1] - item[2 * n + 1]));
				}
			}
			if (!opt.OnlyBuildings || !(text != "UnderBuilding"))
			{
				res.Regions.Add(new UnderBuildingRegion(res.Regions.Count + 1, text, (building == null) ? "nodata" : "pointcloud", array3[m], (double)array3[m] * num9, num19, num15, num16, num17, num18, array5[m] / (double)array3[m], array6[m] / (double)array3[m], num14, (array10[m] > 0) ? array7[m] : double.NaN, (array10[m] > 0) ? array8[m] : double.NaN, (array10[m] > 0) ? (array9[m] / (double)array10[m]) : double.NaN, array11[m]));
			}
		}
	}

	private static List<double[]>[] Outlines(int[] label, int[] keep, int count, CoverageGrid grid)
	{
		int[] label2 = label;
		int W = grid.Cols;
		int H = grid.Rows;
		int num = W + 1;
		List<(int, int)>[] array = new List<(int, int)>[count + 1];
		for (int i = 1; i <= count; i++)
		{
			array[i] = new List<(int, int)>();
		}
		for (int j = 0; j < H; j++)
		{
			for (int k = 0; k < W; k++)
			{
				int num2 = label2[j * W + k];
				if (num2 != 0 && keep[num2] != 0)
				{
					int num3 = keep[num2];
					if (Lab(k, j + 1) != num2)
					{
						array[num3].Add(((j + 1) * num + k, (j + 1) * num + k + 1));
					}
					if (Lab(k + 1, j) != num2)
					{
						array[num3].Add(((j + 1) * num + k + 1, j * num + k + 1));
					}
					if (Lab(k, j - 1) != num2)
					{
						array[num3].Add((j * num + k + 1, j * num + k));
					}
					if (Lab(k - 1, j) != num2)
					{
						array[num3].Add((j * num + k, (j + 1) * num + k));
					}
				}
			}
		}
		List<double[]>[] array2 = new List<double[]>[count + 1];
		for (int l = 1; l <= count; l++)
		{
			List<(int, int)> list = array[l];
			list.Sort();
			array2[l] = new List<double[]>();
			Dictionary<int, List<int>> dictionary = new Dictionary<int, List<int>>();
			for (int m = 0; m < list.Count; m++)
			{
				if (!dictionary.TryGetValue(list[m].Item1, out var value))
				{
					value = (dictionary[list[m].Item1] = new List<int>());
				}
				value.Add(m);
			}
			bool[] array3 = new bool[list.Count];
			for (int n = 0; n < list.Count; n++)
			{
				if (array3[n])
				{
					continue;
				}
				List<int> list3 = new List<int>();
				int num4 = n;
				while (!array3[num4])
				{
					array3[num4] = true;
					list3.Add(list[num4].Item1);
					int item = list[num4].Item2;
					int num5 = item % num - list[num4].Item1 % num;
					int num6 = item / num - list[num4].Item1 / num;
					int num7 = -1;
					double num8 = double.MaxValue;
					foreach (int item2 in dictionary[item])
					{
						if (!array3[item2] || item2 == n)
						{
							int num9 = list[item2].Item2 % num - item % num;
							int num10 = list[item2].Item2 / num - item / num;
							double num11 = (double)num5 * (double)(-num10) - (double)(-num6) * (double)num9;
							if (num11 < num8)
							{
								num8 = num11;
								num7 = item2;
							}
						}
					}
					if (num7 < 0)
					{
						break;
					}
					num4 = num7;
				}
				List<int> list4 = new List<int>();
				for (int num12 = 0; num12 < list3.Count; num12++)
				{
					int num13 = list3[(num12 + list3.Count - 1) % list3.Count];
					int num14 = list3[num12];
					int num15 = list3[(num12 + 1) % list3.Count];
					int num16 = num14 % num - num13 % num;
					int num17 = num14 / num - num13 / num;
					int num18 = num15 % num - num14 % num;
					int num19 = num15 / num - num14 / num;
					if (num16 * num19 - num17 * num18 != 0 || num16 * num18 + num17 * num19 < 0)
					{
						list4.Add(num14);
					}
				}
				double[] array4 = new double[list4.Count * 2];
				for (int num20 = 0; num20 < list4.Count; num20++)
				{
					array4[2 * num20] = grid.X0 + (double)(list4[num20] % num) * grid.Cell;
					array4[2 * num20 + 1] = grid.Y1 - (double)(list4[num20] / num) * grid.Cell;
				}
				if (array4.Length >= 6)
				{
					array2[l].Add(array4);
				}
			}
		}
		return array2;
		int Lab(int c, int r)
		{
			if (c >= 0 && r >= 0 && c < W && r < H)
			{
				return label2[r * W + c];
			}
			return 0;
		}
	}
}
