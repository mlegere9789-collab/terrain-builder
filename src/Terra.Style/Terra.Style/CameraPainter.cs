using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Style;

public sealed class CameraPainter : IPixelPainter
{
	private readonly IReadOnlyList<CameraPhoto> _photos;

	private readonly double[] _verts;

	private readonly int[] _tris;

	private readonly int _topTris;

	private readonly DepthBuffer[] _depth;

	private readonly double _minCos;

	private readonly double _power;

	private readonly bool _blend;

	private readonly double[] _normals;

	public double[][] FaceCos { get; }

	public int[] BestPhoto { get; }

	public CameraPainter(IReadOnlyList<CameraPhoto> photos, double[] verts, int[] tris, int topTriangles, TextureOptions opt)
	{
		int[] tris2 = tris;
		double[] verts2 = verts;
		base._002Ector();
		CameraPainter cameraPainter = this;
		_photos = photos;
		_verts = verts2;
		_tris = tris2;
		_topTris = topTriangles;
		_minCos = opt.MinViewCosine;
		_power = opt.CameraBlendPower;
		_blend = !string.Equals(opt.CameraBlend, "Best", StringComparison.OrdinalIgnoreCase);
		_normals = new double[3 * topTriangles];
		for (int i = 0; i < topTriangles; i++)
		{
			int num = tris2[3 * i];
			int num2 = tris2[3 * i + 1];
			int num3 = tris2[3 * i + 2];
			double num4 = verts2[3 * num2] - verts2[3 * num];
			double num5 = verts2[3 * num2 + 1] - verts2[3 * num + 1];
			double num6 = verts2[3 * num2 + 2] - verts2[3 * num + 2];
			double num7 = verts2[3 * num3] - verts2[3 * num];
			double num8 = verts2[3 * num3 + 1] - verts2[3 * num + 1];
			double num9 = verts2[3 * num3 + 2] - verts2[3 * num + 2];
			double num10 = num5 * num9 - num6 * num8;
			double num11 = num6 * num7 - num4 * num9;
			double num12 = num4 * num8 - num5 * num7;
			double num13 = Math.Sqrt(num10 * num10 + num11 * num11 + num12 * num12);
			if (num13 < 1E-300)
			{
				num10 = 0.0;
				num11 = 0.0;
				num12 = 1.0;
				num13 = 1.0;
			}
			if (num12 < 0.0)
			{
				num10 = 0.0 - num10;
				num11 = 0.0 - num11;
				num12 = 0.0 - num12;
			}
			_normals[3 * i] = num10 / num13;
			_normals[3 * i + 1] = num11 / num13;
			_normals[3 * i + 2] = num12 / num13;
		}
		_depth = new DepthBuffer[photos.Count];
		FaceCos = new double[photos.Count][];
		BestPhoto = new int[topTriangles];
		Compat.Fill(BestPhoto, -1);
		double[] array = new double[topTriangles];
		for (int j = 0; j < photos.Count; j++)
		{
			CameraModel cam = photos[j].Camera;
			_depth[j] = new DepthBuffer(cam, verts2, tris2, topTriangles);
			FaceCos[j] = new double[topTriangles];
			int ii = j;
			double[] fc = FaceCos[j];
			Parallel.For(0, topTriangles, delegate(int t)
			{
				int num14 = tris2[3 * t];
				int num15 = tris2[3 * t + 1];
				int num16 = tris2[3 * t + 2];
				double x = (verts2[3 * num14] + verts2[3 * num15] + verts2[3 * num16]) / 3.0;
				double y = (verts2[3 * num14 + 1] + verts2[3 * num15 + 1] + verts2[3 * num16 + 1]) / 3.0;
				double z = (verts2[3 * num14 + 2] + verts2[3 * num15 + 2] + verts2[3 * num16 + 2]) / 3.0;
				double num17 = ViewCos(cam, x, y, z, cameraPainter._normals[3 * t], cameraPainter._normals[3 * t + 1], cameraPainter._normals[3 * t + 2]);
				if (!(num17 < cameraPainter._minCos) && cameraPainter.Visible(ii, x, y, z, num17))
				{
					fc[t] = num17;
				}
			});
			for (int k = 0; k < topTriangles; k++)
			{
				if (fc[k] > array[k])
				{
					array[k] = fc[k];
					BestPhoto[k] = j;
				}
			}
		}
	}

	private static double ViewCos(CameraModel cam, double x, double y, double z, double nx, double ny, double nz)
	{
		double num = cam.C[0] - x;
		double num2 = cam.C[1] - y;
		double num3 = cam.C[2] - z;
		double num4 = Math.Sqrt(num * num + num2 * num2 + num3 * num3);
		if (num4 < 1E-09)
		{
			return 0.0;
		}
		return (nx * num + ny * num2 + nz * num3) / num4;
	}

	private bool Visible(int photo, double x, double y, double z, double cosView)
	{
		CameraModel camera = _photos[photo].Camera;
		if (!camera.Project(x, y, z, out var u, out var v, out var depth))
		{
			return false;
		}
		if (u < 0.0 || v < 0.0 || u > (double)(camera.Width - 1) || v > (double)(camera.Height - 1))
		{
			return false;
		}
		double num = _depth[photo].Depth(u, v);
		double val = Math.Sqrt(Math.Max(0.0, 1.0 - cosView * cosView)) / Math.Max(cosView, 0.001);
		double num2 = depth * (2.0 / (camera.Fx * _depth[photo].Scale)) * Math.Min(val, 10.0) + 0.003 * depth + 0.02;
		return depth <= num + num2;
	}

	private double Feather(CameraPhoto p, double u, double v)
	{
		double num = Math.Min(Math.Min(u + 0.5, (double)p.Width - 0.5 - u), Math.Min(v + 0.5, (double)p.Height - 0.5 - v));
		double val = 0.04 * (double)Math.Min(p.Width, p.Height);
		double num2 = Compat.Clamp(num / Math.Max(1.0, val), 0.0, 1.0);
		return num2 * num2 * (3.0 - 2.0 * num2);
	}

	public bool TryColor(double x, double y, double z, int tri, out byte r, out byte g, out byte b)
	{
		double nx = _normals[3 * tri];
		double ny = _normals[3 * tri + 1];
		double nz = _normals[3 * tri + 2];
		return TryColorNormal(x, y, z, nx, ny, nz, tri, out r, out g, out b);
	}

	public bool TryColorNormal(double x, double y, double z, double nx, double ny, double nz, int face, out byte r, out byte g, out byte b)
	{
		r = (g = (b = 0));
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 0; i < _photos.Count; i++)
		{
			if (!_blend && face >= 0 && BestPhoto[face] != i)
			{
				continue;
			}
			CameraPhoto cameraPhoto = _photos[i];
			double num5 = ViewCos(cameraPhoto.Camera, x, y, z, nx, ny, nz);
			if (!(num5 < _minCos) && (face < 0 || !(FaceCos[i][face] <= 0.0) || _blend) && Visible(i, x, y, z, num5))
			{
				cameraPhoto.Camera.Project(x, y, z, out var u, out var v, out var _);
				if (cameraPhoto.Sample(u, v, out var r2, out var g2, out var b2))
				{
					double num6 = (_blend ? (Math.Pow(num5, _power) * Math.Max(0.001, Feather(cameraPhoto, u, v))) : 1.0);
					num += r2 * num6;
					num2 += g2 * num6;
					num3 += b2 * num6;
					num4 += num6;
				}
			}
		}
		if (num4 <= 0.0)
		{
			return false;
		}
		r = (byte)Math.Round(num / num4);
		g = (byte)Math.Round(num2 / num4);
		b = (byte)Math.Round(num3 / num4);
		return true;
	}
}
