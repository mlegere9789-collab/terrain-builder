using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class ContextLayer
{
	public static ContextLayerResult Build(IElevationSource surface, IElevationSource terrain, Aoi aoi, ContextLayerOptions o, DiagonalRule rule = DiagonalRule.BestFit)
	{
		if (!(o.MinHeight > 0.0) || !Compat.IsFinite(o.MinHeight))
		{
			throw new TerraException(SolidMessages.E785($"minimum height {o.MinHeight} m must be positive"));
		}
		string product = o.Product.ToUpperInvariant();
		if (product != "MNS" && product != "MNH")
		{
			throw new TerraException(SolidMessages.E785("product '" + o.Product + "' is not MNS or MNH"));
		}
		GridInfo gt = terrain.Info;
		GridInfo gs = surface.Info;
		if (Math.Abs(gt.Dx - gs.Dx) > 1E-09 || Math.Abs(gt.Dy - gs.Dy) > 1E-09)
		{
			throw new TerraException(SolidMessages.E785($"the context grid step ({gs.Dx} m) differs from the terrain's ({gt.Dx} m)"));
		}
		double num = (gt.X0 - gs.X0) / gt.Dx;
		double num2 = (gt.Y0 - gs.Y0) / gt.Dy;
		if (Math.Abs(num - Math.Round(num)) > 1E-06 || Math.Abs(num2 - Math.Round(num2)) > 1E-06)
		{
			throw new TerraException(SolidMessages.E785("the context nodes do not sit on the terrain's grid"));
		}
		int num3 = (int)Math.Round(num);
		int num4 = (int)Math.Round(num2);
		GridWindow win = aoi.NodeWindow(gt).Intersect(gt.Full);
		if (win.IsEmpty)
		{
			throw new TerraException(Messages.E130("context area " + aoi.Name));
		}
		int W = win.Cols;
		int H = win.Rows;
		float[] zt = new float[win.Count];
		terrain.Read(win, zt);
		float[] zs = new float[win.Count];
		surface.Read(new GridWindow(win.Col0 + num3, win.Row0 + num4, W, H), zs);
		bool[] mask = aoi.NodeMask(gt, win);
		bool[,] array = new bool[Math.Max(0, W - 1), Math.Max(0, H - 1)];
		int num5 = 0;
		double num6 = 0.0;
		for (int k = 0; k < H - 1; k++)
		{
			for (int l = 0; l < W - 1; l++)
			{
				if (Valid(l, k) && Valid(l + 1, k) && Valid(l, k + 1) && Valid(l + 1, k + 1))
				{
					double val = Height(l, k);
					double val2 = Height(l + 1, k);
					double val3 = Height(l, k + 1);
					double val4 = Height(l + 1, k + 1);
					if (!(Math.Min(Math.Min(val, val2), Math.Min(val3, val4)) < o.MinHeight))
					{
						array[l, H - 2 - k] = true;
						num5++;
						num6 = Math.Max(num6, Math.Max(Math.Max(val, val2), Math.Max(val3, val4)));
					}
				}
			}
		}
		double[] array2 = new double[W];
		double[] array3 = new double[H];
		for (int m = 0; m < W; m++)
		{
			array2[m] = gt.X(win.Col0 + m);
		}
		for (int n = 0; n < H; n++)
		{
			array3[n] = gt.Y(win.Row0 + (H - 1 - n));
		}
		if (num5 == 0)
		{
			return new ContextLayerResult
			{
				MinHeight = o.MinHeight,
				Product = product,
				SourceHashes = surface.Provenance.Sha256
			};
		}
		float[] ztF = zt;
		float[] zsF = zs;
		bool flag;
		int[,] array4;
		do
		{
			array4 = Label(array, out var _);
			flag = false;
			for (int num7 = 0; num7 + 1 < array.GetLength(0); num7++)
			{
				if (flag)
				{
					break;
				}
				for (int num8 = 0; num8 + 1 < array.GetLength(1); num8++)
				{
					if (flag)
					{
						break;
					}
					if (array[num7, num8] && array[num7 + 1, num8 + 1] && !array[num7 + 1, num8] && !array[num7, num8 + 1] && array4[num7, num8] == array4[num7 + 1, num8 + 1])
					{
						array[num7 + 1, num8 + 1] = false;
						num5--;
						flag = true;
					}
					else if (array[num7 + 1, num8] && array[num7, num8 + 1] && !array[num7, num8] && !array[num7 + 1, num8 + 1] && array4[num7 + 1, num8] == array4[num7, num8 + 1])
					{
						array[num7, num8 + 1] = false;
						num5--;
						flag = true;
					}
				}
			}
		}
		while (flag);
		array4 = Label(array, out var groups2);
		double num9 = Math.Abs(gt.Dx * gt.Dy);
		List<ContextPart> list = new List<ContextPart>();
		for (int num10 = 1; num10 <= groups2; num10++)
		{
			bool[,] array5 = new bool[array.GetLength(0), array.GetLength(1)];
			int num11 = 0;
			for (int num12 = 0; num12 < array5.GetLength(0); num12++)
			{
				for (int num13 = 0; num13 < array5.GetLength(1); num13++)
				{
					if (array4[num12, num13] == num10)
					{
						array5[num12, num13] = true;
						num11++;
					}
				}
			}
			var (array6, array7) = CellSets.Prism(array5, array2, array3, (int i, int j) => TopZ(i, H - 1 - j), (int i, int j) => zt[(H - 1 - j) * W + i], BackS, BackT);
			list.Add(new ContextPart(array6, array7, num11, (double)num11 * num9, Topology.SignedVolume(array6, array7)));
		}
		return new ContextLayerResult
		{
			Parts = list,
			CellCount = num5,
			Area = (double)num5 * num9,
			Volume = list.Sum((ContextPart p) => p.Volume),
			MinHeight = o.MinHeight,
			MaxHeightAboveTerrain = num6,
			Product = product,
			SourceHashes = surface.Provenance.Sha256
		};
		bool BackS(int i, int j)
		{
			int r3 = H - 2 - j;
			if (!(product == "MNH"))
			{
				return ExactGrid.UseBackslash(rule, i, r3, win, zsF, W, H, gt, gt.NoData, Valid);
			}
			return BackT(i, j);
		}
		bool BackT(int i, int j)
		{
			int r2 = H - 2 - j;
			return ExactGrid.UseBackslash(rule, i, r2, win, ztF, W, H, gt, gt.NoData, ValidT);
		}
		double Height(int c, int r)
		{
			if (!(product == "MNH"))
			{
				return (double)zs[r * W + c] - (double)zt[r * W + c];
			}
			return zs[r * W + c];
		}
		double TopZ(int c, int r)
		{
			if (!(product == "MNH"))
			{
				return zs[r * W + c];
			}
			return (double)zt[r * W + c] + (double)zs[r * W + c];
		}
		bool Valid(int c, int r)
		{
			if (ValidT(c, r))
			{
				return ValidS(c, r);
			}
			return false;
		}
		bool ValidS(int c, int r)
		{
			int num14 = r * W + c;
			float num15 = zs[num14];
			if (num15 != gs.NoData && !float.IsNaN(num15))
			{
				return !float.IsInfinity(num15);
			}
			return false;
		}
		bool ValidT(int c, int r)
		{
			int num16 = r * W + c;
			float num17 = zt[num16];
			if ((mask == null || mask[num16]) && num17 != gt.NoData && !float.IsNaN(num17))
			{
				return !float.IsInfinity(num17);
			}
			return false;
		}
	}

	private static int[,] Label(bool[,] cells, out int groups)
	{
		int length = cells.GetLength(0);
		int length2 = cells.GetLength(1);
		int[,] array = new int[length, length2];
		groups = 0;
		Stack<(int, int)> stack = new Stack<(int, int)>();
		for (int i = 0; i < length; i++)
		{
			for (int j = 0; j < length2; j++)
			{
				if (!cells[i, j] || array[i, j] != 0)
				{
					continue;
				}
				groups++;
				array[i, j] = groups;
				stack.Push((i, j));
				while (stack.Count > 0)
				{
					(int, int) tuple = stack.Pop();
					int item = tuple.Item1;
					int item2 = tuple.Item2;
					(int, int)[] array2 = new(int, int)[4]
					{
						(item - 1, item2),
						(item + 1, item2),
						(item, item2 - 1),
						(item, item2 + 1)
					};
					for (int k = 0; k < array2.Length; k++)
					{
						var (num, num2) = array2[k];
						if (num >= 0 && num2 >= 0 && num < length && num2 < length2 && cells[num, num2] && array[num, num2] == 0)
						{
							array[num, num2] = groups;
							stack.Push((num, num2));
						}
					}
				}
			}
		}
		return array;
	}
}
