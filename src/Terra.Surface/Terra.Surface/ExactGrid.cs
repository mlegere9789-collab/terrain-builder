using System;
using Terra.Core;

namespace Terra.Surface;

public static class ExactGrid
{
	public static (GridWindow win, float[] z, bool[]? aoiMask) ReadAoi(IElevationSource src, Aoi aoi, BuildLog log)
	{
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info);
		GridWindow gridWindow2 = gridWindow.Intersect(info.Full);
		if (gridWindow2.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		if (gridWindow2 != gridWindow)
		{
			log.Add("aoi", $"AOI extends beyond the data; clipped from {gridWindow} to {gridWindow2}");
		}
		float[] array = new float[gridWindow2.Count];
		src.Read(gridWindow2, array);
		return (win: gridWindow2, z: array, aoiMask: aoi.NodeMask(info, gridWindow2));
	}

	public static SurfaceResult Build(IElevationSource src, Aoi aoi, SurfaceOptions opt, Progress? progress = null)
	{
		SurfaceOptions opt2 = opt;
		BuildLog buildLog = new BuildLog();
		GridInfo g = src.Info;
		var (win, z, aoiMask) = ReadAoi(src, aoi, buildLog);
		progress?.Step("read", 0.1);
		float nd = g.NoData;
		int W = win.Cols;
		int H = win.Rows;
		bool[] array = null;
		if (opt2.Nodata != 0)
		{
			array = Nodata.Fill(z, W, H, nd, opt2.Nodata, opt2.FillConstant, opt2.MaxFillDistance / g.Step, buildLog);
			if (aoiMask != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					if (!aoiMask[i])
					{
						array[i] = false;
					}
				}
			}
		}
		progress?.Step("fill", 0.2);
		Cancel.Stage("exact-grid");
		int[] rowCells = new int[Math.Max(0, H - 1)];
		Par.ForBlocks(Math.Max(0, H - 1), 16, delegate(long r0, long r1)
		{
			for (int num15 = (int)r0; num15 < r1; num15++)
			{
				int num16 = 0;
				for (int num17 = 0; num17 < W - 1; num17++)
				{
					if (CellValid(num17, num15))
					{
						num16++;
					}
				}
				rowCells[num15] = num16;
			}
		});
		long num = 0L;
		int[] array2 = rowCells;
		foreach (int num2 in array2)
		{
			num += num2;
		}
		if (num == 0L)
		{
			throw new TerraException(Messages.E130("no complete cell with data in the AOI"));
		}
		if (num * 2 > opt2.FaceBudget)
		{
			throw new TerraException(Messages.E140(num * 2, opt2.FaceBudget));
		}
		int[] map = new int[(long)W * (long)H];
		bool[] used = new bool[(long)W * (long)H];
		int[] tris = new int[num * 6];
		Par.ForBlocks(H, 16, delegate(long r0, long r1)
		{
			for (int num13 = (int)r0; num13 < r1; num13++)
			{
				for (int num14 = 0; num14 < W; num14++)
				{
					used[(long)num13 * (long)W + num14] = (num14 > 0 && num13 > 0 && CellValid(num14 - 1, num13 - 1)) || (num14 < W - 1 && num13 > 0 && CellValid(num14, num13 - 1)) || (num14 > 0 && num13 < H - 1 && CellValid(num14 - 1, num13)) || (num14 < W - 1 && num13 < H - 1 && CellValid(num14, num13));
				}
			}
		});
		int num3 = 0;
		for (long num4 = 0L; num4 < used.LongLength; num4++)
		{
			map[num4] = (used[num4] ? num3++ : (-1));
		}
		double[] verts = new double[(long)num3 * 3L];
		Par.ForBlocks(H, 16, delegate(long r0, long r1)
		{
			for (int n = (int)r0; n < r1; n++)
			{
				for (int num11 = 0; num11 < W; num11++)
				{
					int num12 = map[(long)n * (long)W + num11];
					if (num12 >= 0)
					{
						verts[3L * (long)num12] = g.X(win.Col0 + num11);
						verts[3L * (long)num12 + 1] = g.Y(win.Row0 + n);
						verts[3L * (long)num12 + 2] = z[(long)n * (long)W + num11];
					}
				}
			}
		});
		long[] rowStart = new long[Math.Max(0, H - 1) + 1];
		for (int k = 0; k < H - 1; k++)
		{
			rowStart[k + 1] = rowStart[k] + rowCells[k];
		}
		Par.ForBlocks(Math.Max(0, H - 1), 16, delegate(long r0, long r1)
		{
			for (int l = (int)r0; l < r1; l++)
			{
				long num6 = rowStart[l] * 6;
				for (int m = 0; m < W - 1; m++)
				{
					if (CellValid(m, l))
					{
						int num7 = map[(long)l * (long)W + m];
						int num8 = map[(long)l * (long)W + m + 1];
						int num9 = map[(long)(l + 1) * (long)W + m];
						int num10 = map[(long)(l + 1) * (long)W + m + 1];
						if (UseBackslash(opt2.Diagonal, m, l, win, z, W, H, g, nd, Valid))
						{
							tris[num6++] = num7;
							tris[num6++] = num9;
							tris[num6++] = num10;
							tris[num6++] = num7;
							tris[num6++] = num10;
							tris[num6++] = num8;
						}
						else
						{
							tris[num6++] = num7;
							tris[num6++] = num9;
							tris[num6++] = num8;
							tris[num6++] = num9;
							tris[num6++] = num10;
							tris[num6++] = num8;
						}
					}
				}
			}
		});
		progress?.Step("triangulate", 0.9);
		DiagonalSensitivity diagonalSensitivity = SensitivityMath.FromGrid(z, W, H, nd, (int c, int r) => Valid(c, r)).ToSummary();
		buildLog.Add("surface", System.FormattableString.Invariant($"exactGrid diagonal={opt2.Diagonal} vertices={num3} triangles={num * 2} sensitivity median={diagonalSensitivity.Median:F4} p99={diagonalSensitivity.P99:F4} max={diagonalSensitivity.Max:F4}"));
		return new SurfaceResult(verts, tris, new NodeMap(win, map), buildLog, win, array, diagonalSensitivity, 0.0, "EXACT");
		bool CellValid(int c, int r)
		{
			if (Valid(c, r) && Valid(c + 1, r) && Valid(c, r + 1))
			{
				return Valid(c + 1, r + 1);
			}
			return false;
		}
		bool Valid(int c, int r)
		{
			int num5 = r * W + c;
			if ((aoiMask == null || aoiMask[num5]) && z[num5] != nd && !float.IsNaN(z[num5]))
			{
				return !float.IsInfinity(z[num5]);
			}
			return false;
		}
	}

	private static void Add(int[] t, ref int i, int a, int b, int c)
	{
		t[i++] = a;
		t[i++] = b;
		t[i++] = c;
	}

	public static bool UseBackslash(DiagonalRule rule, int c, int r, GridWindow win, float[] z, int W, int H, GridInfo g, float nd, Func<int, int, bool> valid)
	{
		switch (rule)
		{
		case DiagonalRule.FixedNE:
			return false;
		case DiagonalRule.FixedNW:
			return true;
		case DiagonalRule.Alternating:
			return ((win.Col0 + c + win.Row0 + r) & 1) == 0;
		case DiagonalRule.Shortest:
		{
			double num = z[r * W + c] - z[(r + 1) * W + c + 1];
			double num2 = z[(r + 1) * W + c] - z[r * W + c + 1];
			return num * num < num2 * num2;
		}
		default:
			return BestFit(c, r, z, W, H, valid);
		}
	}

	private static bool BestFit(int c, int r, float[] z, int W, int H, Func<int, int, bool> valid)
	{
		double num = 0.0;
		double num2 = 0.0;
		double nw = z[r * W + c];
		double ne = z[r * W + c + 1];
		double sw = z[(r + 1) * W + c];
		double se = z[(r + 1) * W + c + 1];
		for (int i = -1; i <= 2; i++)
		{
			for (int j = -1; j <= 2; j++)
			{
				if ((j != 0 && j != 1) || (i != 0 && i != 1))
				{
					int num3 = c + j;
					int num4 = r + i;
					if (num3 >= 0 && num4 >= 0 && num3 < W && num4 < H && valid(num3, num4))
					{
						double num5 = z[num4 * W + num3];
						double num6 = ((i > j) ? PlaneA(nw, sw, se, j, i) : PlaneB(nw, se, ne, j, i));
						num += Math.Abs(num5 - num6);
						double num7 = ((j + i < 1) ? PlaneC(nw, sw, ne, j, i) : PlaneD(sw, se, ne, j, i));
						num2 += Math.Abs(num5 - num7);
					}
				}
			}
		}
		return num < num2;
	}

	private static double PlaneA(double nw, double sw, double se, double u, double v)
	{
		return nw + (se - sw) * u + (sw - nw) * v;
	}

	private static double PlaneB(double nw, double se, double ne, double u, double v)
	{
		return nw + (ne - nw) * u + (se - ne) * v;
	}

	private static double PlaneC(double nw, double sw, double ne, double u, double v)
	{
		return nw + (ne - nw) * u + (sw - nw) * v;
	}

	private static double PlaneD(double sw, double se, double ne, double u, double v)
	{
		return sw + (se - sw) * u + (se - ne) * (v - 1.0);
	}
}
