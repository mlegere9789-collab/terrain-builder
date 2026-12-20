using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO.Imaging;

internal sealed class J2kTagTree
{
	private readonly int[] _w;

	private readonly int[] _h;

	private readonly int[] _start;

	private readonly int[] _value;

	private readonly int[] _low;

	private readonly int _levels;

	public J2kTagTree(int w, int h)
	{
		List<int> list = new List<int>();
		List<int> list2 = new List<int>();
		int num = w;
		int num2 = h;
		while (true)
		{
			list.Add(num);
			list2.Add(num2);
			if (num <= 1 && num2 <= 1)
			{
				break;
			}
			num = (num + 1) / 2;
			num2 = (num2 + 1) / 2;
		}
		_levels = list.Count;
		_w = list.ToArray();
		_h = list2.ToArray();
		_start = new int[_levels + 1];
		for (int i = 0; i < _levels; i++)
		{
			_start[i + 1] = _start[i] + _w[i] * _h[i];
		}
		_value = new int[_start[_levels]];
		_low = new int[_start[_levels]];
		Compat.Fill(_value, 999999);
	}

	public bool Decode(J2kBitReader br, int x, int y, int threshold)
	{
		int num = 0;
		for (int num2 = _levels - 1; num2 >= 0; num2--)
		{
			int num3 = _start[num2] + (y >> num2) * _w[num2] + (x >> num2);
			if (num > _low[num3])
			{
				_low[num3] = num;
			}
			else
			{
				num = _low[num3];
			}
			while (num < threshold && num < _value[num3])
			{
				if (br.Bit() != 0)
				{
					_value[num3] = num;
				}
				else
				{
					num++;
				}
			}
			_low[num3] = num;
		}
		return _value[_start[0] + y * _w[0] + x] < threshold;
	}

	public int Value(int x, int y)
	{
		return _value[_start[0] + y * _w[0] + x];
	}
}
