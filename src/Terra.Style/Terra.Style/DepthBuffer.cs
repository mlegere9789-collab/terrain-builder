using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Style;

public sealed class DepthBuffer
{
	private readonly float[] _z;

	private readonly int _w;

	private readonly int _h;

	private readonly double _scale;

	public double Scale => _scale;

	public int Width => _w;

	public int Height => _h;

	public DepthBuffer(CameraModel cam, double[] verts, int[] tris, int triCount, int maxSide = 2048)
	{
		CameraModel cam2 = cam;
		base._002Ector();
		_scale = Math.Min(1.0, (double)maxSide / (double)Math.Max(cam2.Width, cam2.Height));
		_w = Math.Max(1, (int)Math.Ceiling((double)cam2.Width * _scale));
		_h = Math.Max(1, (int)Math.Ceiling((double)cam2.Height * _scale));
		_z = new float[_w * _h];
		Compat.Fill(_z, float.PositiveInfinity);
		int num = verts.Length / 3;
		double[] array = new double[num];
		double[] array2 = new double[num];
		double[] array3 = new double[num];
		bool[] array4 = new bool[num];
		for (int i = 0; i < num; i++)
		{
			array4[i] = cam2.Project(verts[3 * i], verts[3 * i + 1], verts[3 * i + 2], out array[i], out array2[i], out array3[i]);
		}
		for (int j = 0; j < triCount; j++)
		{
			int num2 = tris[3 * j];
			int num3 = tris[3 * j + 1];
			int num4 = tris[3 * j + 2];
			if (array4[num2] && array4[num3] && array4[num4])
			{
				Raster3(array[num2], array2[num2], array3[num2], array[num3], array2[num3], array3[num3], array[num4], array2[num4], array3[num4]);
				continue;
			}
			(double, double, double)[] array5 = new(double, double, double)[3]
			{
				cam2.ToCamera(verts[3 * num2], verts[3 * num2 + 1], verts[3 * num2 + 2]),
				cam2.ToCamera(verts[3 * num3], verts[3 * num3 + 1], verts[3 * num3 + 2]),
				cam2.ToCamera(verts[3 * num4], verts[3 * num4 + 1], verts[3 * num4 + 2])
			};
			List<(double, double, double)> list = new List<(double, double, double)>();
			for (int k = 0; k < 3; k++)
			{
				(double, double, double) item = array5[k];
				(double, double, double) tuple = array5[(k + 1) % 3];
				bool num5 = item.Item3 > 0.05;
				bool flag = tuple.Item3 > 0.05;
				if (num5)
				{
					list.Add(item);
				}
				if (num5 != flag)
				{
					double num6 = (0.05 - item.Item3) / (tuple.Item3 - item.Item3);
					list.Add((item.Item1 + num6 * (tuple.Item1 - item.Item1), item.Item2 + num6 * (tuple.Item2 - item.Item2), 0.05));
				}
			}
			if (list.Count >= 3)
			{
				for (int l = 1; l + 1 < list.Count; l++)
				{
					(double, double, double) tuple2 = P(list[0]);
					(double, double, double) tuple3 = P(list[l]);
					(double, double, double) tuple4 = P(list[l + 1]);
					Raster3(tuple2.Item1, tuple2.Item2, tuple2.Item3, tuple3.Item1, tuple3.Item2, tuple3.Item3, tuple4.Item1, tuple4.Item2, tuple4.Item3);
				}
			}
		}
		(double u, double v, double d) P((double x, double y, double z) p)
		{
			return (u: cam2.Fx * p.x / p.z + cam2.Skew * p.y / p.z + cam2.Cx, v: cam2.Fy * p.y / p.z + cam2.Cy, d: p.z);
		}
	}

	private void Raster3(double u0, double v0, double d0, double u1, double v1, double d1, double u2, double v2, double d2)
	{
		double scale = _scale;
		u0 *= scale;
		v0 *= scale;
		u1 *= scale;
		v1 *= scale;
		u2 *= scale;
		v2 *= scale;
		int num = (int)Math.Max(0.0, Math.Floor(Math.Min(u0, Math.Min(u1, u2)) - 0.5));
		int num2 = (int)Math.Min(_w - 1, Math.Ceiling(Math.Max(u0, Math.Max(u1, u2)) + 0.5));
		int num3 = (int)Math.Max(0.0, Math.Floor(Math.Min(v0, Math.Min(v1, v2)) - 0.5));
		int num4 = (int)Math.Min(_h - 1, Math.Ceiling(Math.Max(v0, Math.Max(v1, v2)) + 0.5));
		double num5 = (u1 - u0) * (v2 - v0) - (u2 - u0) * (v1 - v0);
		if (Math.Abs(num5) < 1E-12)
		{
			return;
		}
		double num6 = 1.0 / d0;
		double num7 = 1.0 / d1;
		double num8 = 1.0 / d2;
		for (int i = num3; i <= num4; i++)
		{
			for (int j = num; j <= num2; j++)
			{
				double num9 = j;
				double num10 = i;
				double num11 = ((num9 - u0) * (v2 - v0) - (u2 - u0) * (num10 - v0)) / num5;
				double num12 = ((u1 - u0) * (num10 - v0) - (num9 - u0) * (v1 - v0)) / num5;
				double num13 = 1.0 - num11 - num12;
				if (!(num13 < -1E-09) && !(num11 < -1E-09) && !(num12 < -1E-09))
				{
					double num14 = 1.0 / (num13 * num6 + num11 * num7 + num12 * num8);
					if (num14 < (double)_z[i * _w + j])
					{
						_z[i * _w + j] = (float)num14;
					}
				}
			}
		}
	}

	public double Depth(double u, double v)
	{
		int num = (int)Math.Round(u * _scale);
		int num2 = (int)Math.Round(v * _scale);
		if (num < 0 || num2 < 0 || num >= _w || num2 >= _h)
		{
			return double.PositiveInfinity;
		}
		return _z[num2 * _w + num];
	}
}
