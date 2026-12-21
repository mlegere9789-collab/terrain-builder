using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Verify;

public sealed class TriangleIndex
{
	private readonly double[] _v;

	private readonly int[] _t;

	private readonly List<int>[] _cells;

	private readonly int _nx;

	private readonly int _ny;

	private readonly double _x0;

	private readonly double _y0;

	private readonly double _cs;

	public readonly List<int> TopVertexIds = new List<int>();

	public TriangleIndex(double[] v, int[] t)
	{
		_v = v;
		_t = t;
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		List<int> list = new List<int>();
		HashSet<int> hashSet = new HashSet<int>();
		for (int i = 0; i < t.Length / 3; i++)
		{
			if ((i & 0x3FFF) == 0)
			{
				Cancel.Poll();
			}
			int num5 = t[3 * i];
			int num6 = t[3 * i + 1];
			int num7 = t[3 * i + 2];
			double num5Area = FaceOrientation.ProjectedArea2(v, num5, num6, num7);
			if (!(num5Area > 0.0) || double.IsInfinity(num5Area))
			{
				// not an upward face, or a face whose coordinates are not finite numbers (NaN compares false with <= 0, so it used to slip through and overflow the cell grid below):
				// it covers no node, and the verifier reports the non-finite coordinates themselves (AC-5)
				continue;
			}
			list.Add(i);
			int[] array = new int[3] { num5, num6, num7 };
			foreach (int num8 in array)
			{
				num = Math.Min(num, v[3 * num8]);
				num3 = Math.Max(num3, v[3 * num8]);
				num2 = Math.Min(num2, v[3 * num8 + 1]);
				num4 = Math.Max(num4, v[3 * num8 + 1]);
				if (hashSet.Add(num8))
				{
					TopVertexIds.Add(num8);
				}
			}
		}
		if (list.Count == 0)
		{
			_cells = Array.Empty<List<int>>();
			return;
		}
		double num9 = Math.Max((num3 - num) * (num4 - num2), 1E-12);
		_cs = Math.Max(Math.Sqrt(num9 / (double)list.Count) * 2.0, 1E-09);
		_x0 = num;
		_y0 = num2;
		_nx = (int)Math.Min(4096.0, Math.Floor((num3 - num) / _cs) + 1.0);
		_ny = (int)Math.Min(4096.0, Math.Floor((num4 - num2) / _cs) + 1.0);
		_cs = Math.Max(_cs, Math.Max((num3 - num) / (double)_nx, (num4 - num2) / (double)_ny));
		_nx = (int)Math.Floor((num3 - num) / _cs) + 1;
		_ny = (int)Math.Floor((num4 - num2) / _cs) + 1;
		_cells = new List<int>[(long)_nx * (long)_ny];
		int num10 = 0;
		foreach (int item in list)
		{
			if ((++num10 & 0x3FFF) == 0)
			{
				Cancel.Poll();
			}
			int num11 = t[3 * item];
			int num12 = t[3 * item + 1];
			int num13 = t[3 * item + 2];
			double x = Math.Min(v[3 * num11], Math.Min(v[3 * num12], v[3 * num13]));
			double x2 = Math.Max(v[3 * num11], Math.Max(v[3 * num12], v[3 * num13]));
			double y = Math.Min(v[3 * num11 + 1], Math.Min(v[3 * num12 + 1], v[3 * num13 + 1]));
			double y2 = Math.Max(v[3 * num11 + 1], Math.Max(v[3 * num12 + 1], v[3 * num13 + 1]));
			int num14 = Cx(x);
			int num15 = Cx(x2);
			int num16 = Cy(y);
			int num17 = Cy(y2);
			for (int k = num16; k <= num17; k++)
			{
				for (int l = num14; l <= num15; l++)
				{
					List<int>[] cells = _cells;
					int j = k * _nx + l;
					(cells[j] ?? (cells[j] = new List<int>())).Add(item);
				}
			}
		}
	}

	private int Cx(double x)
	{
		return Compat.Clamp((int)Math.Floor((x - _x0) / _cs), 0, _nx - 1);
	}

	private int Cy(double y)
	{
		return Compat.Clamp((int)Math.Floor((y - _y0) / _cs), 0, _ny - 1);
	}

	public bool TrySample(double x, double y, out double z, double slack = 0.0)
	{
		z = 0.0;
		double num = 0.0;
		double num2 = 0.0;
		bool flag = false;
		foreach (int item in Candidates(x, y))
		{
			if (Contains(item, x, y, slack, out var z2))
			{
				if (!flag)
				{
					num = z2;
					num2 = z2;
					flag = true;
				}
				else if (Math.Abs(z2 - num) > Math.Abs(num2 - num))
				{
					num2 = z2;
				}
			}
		}
		z = ((!flag) ? 0.0 : ((Math.Abs(num2 - num) > 1E-09) ? num2 : num));
		return flag;
	}

	public bool TrySampleWorst(double x, double y, double expected, double slack, out double worstDiff)
	{
		worstDiff = 0.0;
		bool flag = false;
		foreach (int item in Candidates(x, y))
		{
			if (Contains(item, x, y, slack, out var z))
			{
				double num = Math.Abs(z - expected);
				worstDiff = (double.IsNaN(num) ? double.PositiveInfinity : (flag ? Math.Max(worstDiff, num) : num));
				flag = true;
			}
		}
		return flag;
	}

	private IEnumerable<int> Candidates(double x, double y)
	{
		if (_cells.Length == 0)
		{
			yield break;
		}
		int cx = Cx(x);
		int cy = Cy(y);
		for (int j = Math.Max(0, cy - 1); j <= Math.Min(_ny - 1, cy + 1); j++)
		{
			for (int i = Math.Max(0, cx - 1); i <= Math.Min(_nx - 1, cx + 1); i++)
			{
				List<int> list = _cells[j * _nx + i];
				if (list == null)
				{
					continue;
				}
				foreach (int item in list)
				{
					yield return item;
				}
			}
		}
	}

	private bool Contains(int f, double x, double y, double slack, out double z)
	{
		z = 0.0;
		int num = _t[3 * f];
		int num2 = _t[3 * f + 1];
		int num3 = _t[3 * f + 2];
		double num4 = _v[3 * num];
		double num5 = _v[3 * num + 1];
		double num6 = _v[3 * num2];
		double num7 = _v[3 * num2 + 1];
		double num8 = _v[3 * num3];
		double num9 = _v[3 * num3 + 1];
		double num10 = (num6 - num4) * (num9 - num5) - (num7 - num5) * (num8 - num4);
		double num11 = ((x - num4) * (num9 - num5) - (y - num5) * (num8 - num4)) / num10;
		double num12 = ((num6 - num4) * (y - num5) - (num7 - num5) * (x - num4)) / num10;
		double num13 = 1.0 - num11 - num12;
		double num14 = Math.Abs(num10) / Math.Max(1E-300, Math.Sqrt((num8 - num6) * (num8 - num6) + (num9 - num7) * (num9 - num7)));
		double num15 = Math.Abs(num10) / Math.Max(1E-300, Math.Sqrt((num4 - num8) * (num4 - num8) + (num5 - num9) * (num5 - num9)));
		double num16 = Math.Abs(num10) / Math.Max(1E-300, Math.Sqrt((num6 - num4) * (num6 - num4) + (num7 - num5) * (num7 - num5)));
		if (num13 * num14 < -slack - 1E-12 || num11 * num15 < -slack - 1E-12 || num12 * num16 < -slack - 1E-12)
		{
			return false;
		}
		if (x == num4 && y == num5)
		{
			z = _v[3 * num + 2];
		}
		else if (x == num6 && y == num7)
		{
			z = _v[3 * num2 + 2];
		}
		else if (x == num8 && y == num9)
		{
			z = _v[3 * num3 + 2];
		}
		else
		{
			z = num13 * _v[3 * num + 2] + num11 * _v[3 * num2 + 2] + num12 * _v[3 * num3 + 2];
		}
		return true;
	}
}
