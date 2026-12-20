using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Surface;

public sealed class MeshAssembler
{
	private readonly List<double> _v = new List<double>();

	private readonly List<int> _t = new List<int>();

	private readonly Dictionary<(long, long, long), int> _index = new Dictionary<(long, long, long), int>();

	public int VertexCount => _v.Count / 3;

	public int TriangleCount => _t.Count / 3;

	public double[] Vertices => _v.ToArray();

	public int[] Triangles => _t.ToArray();

	public MeshAssembler(double[]? vertices = null, int[]? triangles = null)
	{
		if (vertices != null)
		{
			for (int i = 0; i < vertices.Length; i += 3)
			{
				_v.Add(vertices[i]);
				_v.Add(vertices[i + 1]);
				_v.Add(vertices[i + 2]);
				_index.TryAdd(Key(vertices[i], vertices[i + 1], vertices[i + 2]), i / 3);
			}
		}
		if (triangles != null)
		{
			_t.AddRange(triangles);
		}
	}

	private static (long, long, long) Key(double x, double y, double z)
	{
		return (BitConverter.DoubleToInt64Bits(x + 0.0), BitConverter.DoubleToInt64Bits(y + 0.0), BitConverter.DoubleToInt64Bits(z + 0.0));
	}

	public int Vertex(double x, double y, double z)
	{
		(long, long, long) key = Key(x, y, z);
		if (_index.TryGetValue(key, out var value))
		{
			return value;
		}
		value = _v.Count / 3;
		_v.Add(x);
		_v.Add(y);
		_v.Add(z);
		_index[key] = value;
		return value;
	}

	public (double x, double y, double z) Position(int id)
	{
		return (x: _v[3 * id], y: _v[3 * id + 1], z: _v[3 * id + 2]);
	}

	public void Triangle(int a, int b, int c)
	{
		_t.Add(a);
		_t.Add(b);
		_t.Add(c);
	}

	public void Polygon(IReadOnlyList<(double x, double y, double z)> ring, (double x, double y, double z) outward)
	{
		int count = ring.Count;
		if (count < 3)
		{
			return;
		}
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		for (int i = 0; i < count; i++)
		{
			(double, double, double) tuple = ring[i];
			(double, double, double) tuple2 = ring[(i + 1) % count];
			num += (tuple.Item2 - tuple2.Item2) * (tuple.Item3 + tuple2.Item3);
			num2 += (tuple.Item3 - tuple2.Item3) * (tuple.Item1 + tuple2.Item1);
			num3 += (tuple.Item1 - tuple2.Item1) * (tuple.Item2 + tuple2.Item2);
		}
		bool num4 = num * outward.x + num2 * outward.y + num3 * outward.z < 0.0;
		List<(double, double, double)> list = new List<(double, double, double)>(ring);
		if (num4)
		{
			list.Reverse();
		}
		double num5 = Math.Abs(outward.x);
		double num6 = Math.Abs(outward.y);
		double num7 = Math.Abs(outward.z);
		List<(int, double, double)> list2 = new List<(int, double, double)>(count);
		foreach (var item2 in list)
		{
			int item = Vertex(item2.Item1, item2.Item2, item2.Item3);
			if (num7 >= num5 && num7 >= num6)
			{
				list2.Add((item, item2.Item1, item2.Item2));
			}
			else if (num5 >= num6)
			{
				list2.Add((item, item2.Item2, item2.Item3));
			}
			else
			{
				list2.Add((item, item2.Item3, item2.Item1));
			}
		}
		if ((num7 >= num5 && num7 >= num6) ? (outward.z < 0.0) : ((num5 >= num6) ? (outward.x < 0.0) : (outward.y < 0.0)))
		{
			list2 = list2.Select<(int, double, double), (int, double, double)>(((int id, double x, double y) q) => (id: q.id, 0.0 - q.x, y: q.y)).ToList();
		}
		List<(int, double, double)> list3 = new List<(int, double, double)>();
		foreach (var item3 in list2)
		{
			if (list3.Count != 0)
			{
				if (list3[list3.Count - 1].Item1 == item3.Item1)
				{
					continue;
				}
			}
			list3.Add(item3);
		}
		if (list3.Count > 1)
		{
			if (list3[0].Item1 == list3[list3.Count - 1].Item1)
			{
				list3.RemoveAt(list3.Count - 1);
			}
		}
		if (list3.Count < 3)
		{
			return;
		}
		foreach (var (a, b, c) in SolidBuilder.EarClip(list3))
		{
			Triangle(a, b, c);
		}
	}

	public void Quad((double x, double y, double z) a, (double x, double y, double z) b, (double x, double y, double z) c, (double x, double y, double z) d, (double x, double y, double z) outward)
	{
		Polygon(new(double, double, double)[4] { a, b, c, d }, outward);
	}
}
