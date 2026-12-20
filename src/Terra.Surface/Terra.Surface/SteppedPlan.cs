using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public sealed class SteppedPlan
{
	public CellLattice Lattice { get; init; }

	public int[,] Level { get; init; }

	public double BaseZ { get; init; }

	public double Sheet { get; init; }

	public double MinThickness { get; init; }

	public int Adjustments { get; init; }

	public double FloorZ(int level)
	{
		return BaseZ + (double)level * Sheet;
	}

	public static SteppedPlan Build(double[] v, int[] t, List<int> loop, double baseZ, double sheet, double minThickness)
	{
		if (!(sheet > 0.0) || !Compat.IsFinite(sheet))
		{
			throw new TerraException(SolidMessages.E782($"layer thickness {sheet}"));
		}
		if (!(minThickness > 0.0) || !Compat.IsFinite(minThickness))
		{
			throw new TerraException(SolidMessages.E782($"minimum thickness {minThickness}"));
		}
		CellLattice cellLattice = new CellLattice(v, t, loop);
		int nx = cellLattice.NX;
		int ny = cellLattice.NY;
		for (int k = 0; k < loop.Count; k++)
		{
			int num = loop[k];
			int num2 = loop[(k + 1) % loop.Count];
			double num3 = Math.Abs(v[3 * num] - v[3 * num2]);
			double num4 = Math.Abs(v[3 * num + 1] - v[3 * num2 + 1]);
			if ((num4 != 0.0 || !(num3 > 0.0) || Array.BinarySearch(cellLattice.Xs, v[3 * num]) < 0 || Math.Abs(Array.BinarySearch(cellLattice.Xs, v[3 * num]) - Array.BinarySearch(cellLattice.Xs, v[3 * num2])) != 1) && (num3 != 0.0 || !(num4 > 0.0) || Array.BinarySearch(cellLattice.Ys, v[3 * num + 1]) < 0 || Math.Abs(Array.BinarySearch(cellLattice.Ys, v[3 * num + 1]) - Array.BinarySearch(cellLattice.Ys, v[3 * num2 + 1])) != 1))
			{
				throw new TerraException(SolidMessages.E782("the boundary of the surface skips lattice nodes; the stepped base needs every boundary node kept"));
			}
		}
		int[,] lvl = new int[nx, ny];
		for (int l = 0; l < nx; l++)
		{
			for (int n = 0; n < ny; n++)
			{
				lvl[l, n] = (cellLattice.Covered[l, n] ? (int)Math.Min(1000000000.0, Math.Max(0.0, Math.Floor((cellLattice.MinZ[l, n] - minThickness - baseZ) / sheet + 1E-12))) : (-1));
			}
		}
		int adjust = 0;
		bool changed = true;
		while (changed)
		{
			changed = false;
			for (int num5 = 0; num5 <= nx; num5++)
			{
				for (int num6 = 0; num6 <= ny; num6++)
				{
					int val = L(num5 - 1, num6 - 1);
					int val2 = L(num5, num6 - 1);
					int val3 = L(num5, num6);
					int val4 = L(num5 - 1, num6);
					if (Math.Min(val, val3) > Math.Max(val2, val4))
					{
						int m2 = Math.Max(val2, val4);
						Lower(num5 - 1, num6 - 1, m2);
						Lower(num5, num6, m2);
					}
					else if (Math.Min(val2, val4) > Math.Max(val, val3))
					{
						int m3 = Math.Max(val, val3);
						Lower(num5, num6 - 1, m3);
						Lower(num5 - 1, num6, m3);
					}
				}
			}
		}
		return new SteppedPlan
		{
			Lattice = cellLattice,
			Level = lvl,
			BaseZ = baseZ,
			Sheet = sheet,
			MinThickness = minThickness,
			Adjustments = adjust
		};
		int L(int i, int j)
		{
			if (i >= 0 && j >= 0 && i < nx && j < ny && lvl[i, j] >= 0)
			{
				return lvl[i, j];
			}
			return int.MaxValue;
		}
		void Lower(int i, int j, int m)
		{
			if (i >= 0 && j >= 0 && i < nx && j < ny && lvl[i, j] >= 0 && lvl[i, j] > m)
			{
				lvl[i, j] = m;
				changed = true;
				adjust++;
			}
		}
	}
}
