using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Style;

public sealed class TerrainSampler
{
	private readonly double[] _v;

	private readonly int[] _t;

	private readonly double _x0;

	private readonly double _y0;

	private readonly double _cell;

	private readonly int _nx;

	private readonly int _ny;

	private readonly int[] _start;

	private readonly int[] _items;

	public double XMin { get; }

	public double YMin { get; }

	public double XMax { get; }

	public double YMax { get; }

	public int TriangleCount { get; }

	public TerrainSampler(double[] vertices, int[] triangles)
	{
		TerrainSampler terrainSampler = this;
		_v = vertices;
		_t = triangles;
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		List<int> list = new List<int>();
		for (int i = 0; i < _t.Length; i += 3)
		{
			if (IsUp(i))
			{
				list.Add(i);
				for (int j = 0; j < 3; j++)
				{
					int num5 = _t[i + j];
					num = Math.Min(num, _v[3 * num5]);
					num3 = Math.Max(num3, _v[3 * num5]);
					num2 = Math.Min(num2, _v[3 * num5 + 1]);
					num4 = Math.Max(num4, _v[3 * num5 + 1]);
				}
			}
		}
		TriangleCount = list.Count;
		if (list.Count == 0)
		{
			XMin = (YMin = (XMax = (YMax = 0.0)));
			_nx = (_ny = 1);
			_cell = 1.0;
			_start = new int[2];
			_items = Array.Empty<int>();
			return;
		}
		XMin = num;
		YMin = num2;
		XMax = num3;
		YMax = num4;
		double num6 = Math.Max(num3 - num, 1E-09);
		double num7 = Math.Max(num4 - num2, 1E-09);
		int num8 = Math.Max(1, (int)Math.Sqrt((double)list.Count / 2.0));
		_cell = Math.Max(num6, num7) / (double)num8;
		_x0 = num;
		_y0 = num2;
		_nx = Math.Max(1, (int)Math.Ceiling(num6 / _cell));
		_ny = Math.Max(1, (int)Math.Ceiling(num7 / _cell));
		int[] counts = new int[_nx * _ny + 1];
		foreach (int item in list)
		{
			ForCells(item, delegate(int c)
			{
				counts[c + 1]++;
			});
		}
		for (int k = 0; k < _nx * _ny; k++)
		{
			counts[k + 1] += counts[k];
		}
		_start = counts;
		_items = new int[counts[^1]];
		int[] fill = new int[_nx * _ny];
		foreach (int f in list)
		{
			ForCells(f, delegate(int c)
			{
				terrainSampler._items[terrainSampler._start[c] + fill[c]++] = f;
			});
		}
	}

	private bool IsUp(int f)
	{
		int num = _t[f];
		int num2 = _t[f + 1];
		int num3 = _t[f + 2];
		double d = _v[3 * num + 2];
		double d2 = _v[3 * num2 + 2];
		double d3 = _v[3 * num3 + 2];
		if (!Compat.IsFinite(d) || !Compat.IsFinite(d2) || !Compat.IsFinite(d3))
		{
			return false;
		}
		return (_v[3 * num2] - _v[3 * num]) * (_v[3 * num3 + 1] - _v[3 * num + 1]) - (_v[3 * num2 + 1] - _v[3 * num + 1]) * (_v[3 * num3] - _v[3 * num]) > 0.0;
	}

	private void ForCells(int f, Action<int> act)
	{
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		for (int i = 0; i < 3; i++)
		{
			int num5 = _t[f + i];
			num = Math.Min(num, _v[3 * num5]);
			num3 = Math.Max(num3, _v[3 * num5]);
			num2 = Math.Min(num2, _v[3 * num5 + 1]);
			num4 = Math.Max(num4, _v[3 * num5 + 1]);
		}
		int num6 = Compat.Clamp((int)Math.Floor((num - _x0) / _cell), 0, _nx - 1);
		int num7 = Compat.Clamp((int)Math.Floor((num3 - _x0) / _cell), 0, _nx - 1);
		int num8 = Compat.Clamp((int)Math.Floor((num2 - _y0) / _cell), 0, _ny - 1);
		int num9 = Compat.Clamp((int)Math.Floor((num4 - _y0) / _cell), 0, _ny - 1);
		for (int j = num8; j <= num9; j++)
		{
			for (int k = num6; k <= num7; k++)
			{
				act(j * _nx + k);
			}
		}
	}

	public bool TrySample(double x, double y, out double z)
	{
		int triangle;
		return TrySample(x, y, out z, out triangle);
	}

	public bool TrySample(double x, double y, out double z, out int triangle)
	{
		z = 0.0;
		triangle = -1;
		if (TriangleCount == 0 || !(x >= XMin - 1E-09) || !(x <= XMax + 1E-09) || !(y >= YMin - 1E-09) || !(y <= YMax + 1E-09))
		{
			return false;
		}
		int num = Compat.Clamp((int)Math.Floor((x - _x0) / _cell), 0, _nx - 1);
		int num2 = Compat.Clamp((int)Math.Floor((y - _y0) / _cell), 0, _ny - 1);
		int num3 = int.MaxValue;
		double num4 = 0.0;
		for (int i = _start[num2 * _nx + num]; i < _start[num2 * _nx + num + 1]; i++)
		{
			int num5 = _items[i];
			if (num5 >= num3)
			{
				continue;
			}
			int num6 = _t[num5];
			int num7 = _t[num5 + 1];
			int num8 = _t[num5 + 2];
			double num9 = _v[3 * num6];
			double num10 = _v[3 * num6 + 1];
			double num11 = _v[3 * num7];
			double num12 = _v[3 * num7 + 1];
			double num13 = _v[3 * num8];
			double num14 = _v[3 * num8 + 1];
			double num15 = (num12 - num14) * (num9 - num13) + (num13 - num11) * (num10 - num14);
			if (num15 != 0.0)
			{
				double num16 = ((num12 - num14) * (x - num13) + (num13 - num11) * (y - num14)) / num15;
				double num17 = ((num14 - num10) * (x - num13) + (num9 - num13) * (y - num14)) / num15;
				double num18 = 1.0 - num16 - num17;
				if (!(num16 < -1E-12) && !(num17 < -1E-12) && !(num18 < -1E-12))
				{
					num3 = num5;
					num4 = num16 * _v[3 * num6 + 2] + num17 * _v[3 * num7 + 2] + num18 * _v[3 * num8 + 2];
				}
			}
		}
		if (num3 == int.MaxValue)
		{
			return false;
		}
		z = num4;
		triangle = num3;
		return true;
	}

	public IEnumerable<int> TrianglesInBox(double x0, double y0, double x1, double y1)
	{
		if (TriangleCount == 0)
		{
			yield break;
		}
		int c2 = Compat.Clamp((int)Math.Floor((x0 - _x0) / _cell), 0, _nx - 1);
		int c3 = Compat.Clamp((int)Math.Floor((x1 - _x0) / _cell), 0, _nx - 1);
		int num = Compat.Clamp((int)Math.Floor((y0 - _y0) / _cell), 0, _ny - 1);
		int r2 = Compat.Clamp((int)Math.Floor((y1 - _y0) / _cell), 0, _ny - 1);
		HashSet<int> seen = new HashSet<int>();
		for (int r = num; r <= r2; r++)
		{
			for (int c = c2; c <= c3; c++)
			{
				for (int i = _start[r * _nx + c]; i < _start[r * _nx + c + 1]; i++)
				{
					if (seen.Add(_items[i]))
					{
						yield return _items[i];
					}
				}
			}
		}
	}

	public List<int> TrianglesNearSegment(double x0, double y0, double x1, double y1)
	{
		List<int> list = new List<int>();
		if (TriangleCount == 0)
		{
			return list;
		}
		double num = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
		int num2 = Math.Max(1, (int)Math.Ceiling(num / (_cell * 0.5)));
		HashSet<int> hashSet = new HashSet<int>();
		for (int i = 0; i <= num2; i++)
		{
			double num3 = (double)i / (double)num2;
			double num4 = x0 + num3 * (x1 - x0);
			double num5 = y0 + num3 * (y1 - y0);
			int num6 = (int)Math.Floor((num4 - _x0) / _cell);
			int num7 = (int)Math.Floor((num5 - _y0) / _cell);
			for (int j = -1; j <= 1; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					int num8 = num6 + k;
					int num9 = num7 + j;
					if (num8 >= 0 && num9 >= 0 && num8 < _nx && num9 < _ny)
					{
						hashSet.Add(num9 * _nx + num8);
					}
				}
			}
		}
		HashSet<int> hashSet2 = new HashSet<int>();
		foreach (int item in hashSet)
		{
			for (int l = _start[item]; l < _start[item + 1]; l++)
			{
				if (hashSet2.Add(_items[l]))
				{
					list.Add(_items[l]);
				}
			}
		}
		list.Sort();
		return list;
	}
}
