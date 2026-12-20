using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Terra.Figures;

/// <summary>Small software renderer used for the dialog preview, the manual pictures and the visual checks in the tests.</summary>
public sealed class Raster
{
	public int Width { get; }

	public int Height { get; }

	/// <summary>RGBA, 4 bytes per pixel, top row first.</summary>
	public byte[] Pixels { get; }

	private readonly double[] _depth;

	public Raster(int width, int height, int background = 0xF1F3F5)
	{
		Width = width;
		Height = height;
		Pixels = new byte[width * height * 4];
		_depth = new double[width * height];
		Clear(background);
	}

	public void SetPixel(int x, int y, int rgb)
	{
		if (x < 0 || y < 0 || x >= Width || y >= Height)
		{
			return;
		}
		int i = (y * Width + x) * 4;
		Pixels[i] = (byte)((rgb >> 16) & 255);
		Pixels[i + 1] = (byte)((rgb >> 8) & 255);
		Pixels[i + 2] = (byte)(rgb & 255);
		Pixels[i + 3] = 255;
	}

	public void Line(int x0, int y0, int x1, int y1, int rgb)
	{
		int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
		int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
		int err = dx + dy;
		for (int guard = 0; guard < 100000; guard++)
		{
			SetPixel(x0, y0, rgb);
			if (x0 == x1 && y0 == y1)
			{
				break;
			}
			int e2 = 2 * err;
			if (e2 >= dy)
			{
				err += dy;
				x0 += sx;
			}
			if (e2 <= dx)
			{
				err += dx;
				y0 += sy;
			}
		}
	}

	public void FillCircle(int cx, int cy, int r, int rgb)
	{
		for (int y = -r; y <= r; y++)
		{
			for (int x = -r; x <= r; x++)
			{
				if (x * x + y * y <= r * r)
				{
					SetPixel(cx + x, cy + y, rgb);
				}
			}
		}
	}

	public void Clear(int rgb)
	{
		for (int i = 0; i < Width * Height; i++)
		{
			Pixels[i * 4] = (byte)((rgb >> 16) & 255);
			Pixels[i * 4 + 1] = (byte)((rgb >> 8) & 255);
			Pixels[i * 4 + 2] = (byte)(rgb & 255);
			Pixels[i * 4 + 3] = 255;
			_depth[i] = double.MaxValue;
		}
	}

	/// <summary>Orthographic view: yaw rotates about the vertical axis (0 = looking at the figure's front, 90 = its left side... seen from the right), pitch raises the camera.</summary>
	public void Draw(FigureMesh mesh, double yawDeg, double pitchDeg, double centreX, double centreZ, double metresPerPixel, V3 offset = default(V3))
	{
		Q view = Q.RotX(pitchDeg * M.Deg) * Q.RotZ((180.0 - yawDeg) * M.Deg);
		V3[] p = new V3[mesh.VertexCount];
		V3[] n = new V3[mesh.VertexCount];
		for (int i = 0; i < p.Length; i++)
		{
			p[i] = view.Rotate(mesh.Vertex(i) + offset);
			n[i] = view.Rotate(mesh.Normal(i));
		}
		// view space: x right, z up, y away from the camera (camera looks along +y)
		V3 light1 = new V3(-0.45, -0.75, 0.55).Normalized();
		V3 light2 = new V3(0.7, -0.3, 0.2).Normalized();
		for (int t = 0; t < mesh.TriangleCount; t++)
		{
			int ia = mesh.Triangles[t * 3], ib = mesh.Triangles[t * 3 + 1], ic = mesh.Triangles[t * 3 + 2];
			V3 a = p[ia], b = p[ib], c = p[ic];
			V3 fn = V3.Cross(b - a, c - a);
			if (fn.Y > 0 && mesh.Materials[mesh.TriangleMaterial[t]].Opacity >= 1.0)
			{
				continue; // back face (camera at -y looking toward +y; outward normals face -y)
			}
			int rgb = mesh.Materials[mesh.TriangleMaterial[t]].Rgb;
			double sx0 = Width / 2.0 + (a.X - centreX) / metresPerPixel, sy0 = Height / 2.0 - (a.Z - centreZ) / metresPerPixel;
			double sx1 = Width / 2.0 + (b.X - centreX) / metresPerPixel, sy1 = Height / 2.0 - (b.Z - centreZ) / metresPerPixel;
			double sx2 = Width / 2.0 + (c.X - centreX) / metresPerPixel, sy2 = Height / 2.0 - (c.Z - centreZ) / metresPerPixel;
			int minX = Math.Max(0, (int)Math.Floor(Math.Min(sx0, Math.Min(sx1, sx2))));
			int maxX = Math.Min(Width - 1, (int)Math.Ceiling(Math.Max(sx0, Math.Max(sx1, sx2))));
			int minY = Math.Max(0, (int)Math.Floor(Math.Min(sy0, Math.Min(sy1, sy2))));
			int maxY = Math.Min(Height - 1, (int)Math.Ceiling(Math.Max(sy0, Math.Max(sy1, sy2))));
			double det = (sx1 - sx0) * (sy2 - sy0) - (sx2 - sx0) * (sy1 - sy0);
			if (Math.Abs(det) < 1e-12)
			{
				continue;
			}
			for (int y = minY; y <= maxY; y++)
			{
				for (int x = minX; x <= maxX; x++)
				{
					double px = x + 0.5, py = y + 0.5;
					double w1 = ((px - sx0) * (sy2 - sy0) - (sx2 - sx0) * (py - sy0)) / det;
					double w2 = ((sx1 - sx0) * (py - sy0) - (px - sx0) * (sy1 - sy0)) / det;
					double w0 = 1 - w1 - w2;
					if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9)
					{
						continue;
					}
					double depth = w0 * a.Y + w1 * b.Y + w2 * c.Y;
					int idx = y * Width + x;
					if (depth >= _depth[idx])
					{
						continue;
					}
					_depth[idx] = depth;
					V3 nn = (n[ia] * w0 + n[ib] * w1 + n[ic] * w2).Normalized();
					double d1 = Math.Max(0, V3.Dot(nn, light1));
					double d2 = Math.Max(0, V3.Dot(nn, light2));
					double shade = 0.34 + 0.62 * d1 + 0.22 * d2;
					shade = Math.Min(1.15, shade);
					Pixels[idx * 4] = (byte)M.Clamp(((rgb >> 16) & 255) * shade, 0, 255);
					Pixels[idx * 4 + 1] = (byte)M.Clamp(((rgb >> 8) & 255) * shade, 0, 255);
					Pixels[idx * 4 + 2] = (byte)M.Clamp((rgb & 255) * shade, 0, 255);
				}
			}
		}
	}

	/// <summary>Renders a mesh fitted into the picture (front, side or three-quarter views side by side).</summary>
	public static Raster Contact(FigureMesh mesh, int cell, double[] yaws, double pitch = 8.0)
	{
		mesh.Bounds(out V3 min, out V3 max);
		double h = Math.Max(max.Z - min.Z, 1e-3);
		double w = Math.Max(max.X - min.X, max.Y - min.Y);
		double span = Math.Max(h, w) * 1.12;
		double mpp = span / cell;
		Raster r = new Raster(cell * yaws.Length, cell);
		for (int i = 0; i < yaws.Length; i++)
		{
			Raster one = new Raster(cell, cell);
			V3 c = new V3((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
			one.Draw(mesh, yaws[i], pitch, 0, 0, mpp, -c);
			for (int y = 0; y < cell; y++)
			{
				Array.Copy(one.Pixels, y * cell * 4, r.Pixels, (y * r.Width + i * cell) * 4, cell * 4);
			}
		}
		return r;
	}

	public byte[] ToPng()
	{
		return Png.Encode(Width, Height, Pixels);
	}
}

public static class Png
{
	private static uint[] _crc;

	private static uint Crc(byte[] data, int off, int len, uint crc = 0xFFFFFFFF)
	{
		if (_crc == null)
		{
			uint[] t = new uint[256];
			for (uint n = 0; n < 256; n++)
			{
				uint c = n;
				for (int k = 0; k < 8; k++)
				{
					c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
				}
				t[n] = c;
			}
			_crc = t;
		}
		for (int i = 0; i < len; i++)
		{
			crc = _crc[(crc ^ data[off + i]) & 255] ^ (crc >> 8);
		}
		return crc;
	}

	private static void Chunk(Stream s, string type, byte[] data)
	{
		byte[] len = { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length };
		s.Write(len, 0, 4);
		byte[] tb = new byte[4 + data.Length];
		for (int i = 0; i < 4; i++)
		{
			tb[i] = (byte)type[i];
		}
		Array.Copy(data, 0, tb, 4, data.Length);
		s.Write(tb, 0, tb.Length);
		uint crc = Crc(tb, 0, tb.Length) ^ 0xFFFFFFFF;
		byte[] c = { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc };
		s.Write(c, 0, 4);
	}

	/// <summary>Encodes RGBA pixels as a PNG (stored with the standard deflate; the bytes are deterministic).</summary>
	public static byte[] Encode(int width, int height, byte[] rgba)
	{
		using (MemoryStream ms = new MemoryStream())
		{
			ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
			byte[] ihdr = new byte[13];
			ihdr[0] = (byte)(width >> 24);
			ihdr[1] = (byte)(width >> 16);
			ihdr[2] = (byte)(width >> 8);
			ihdr[3] = (byte)width;
			ihdr[4] = (byte)(height >> 24);
			ihdr[5] = (byte)(height >> 16);
			ihdr[6] = (byte)(height >> 8);
			ihdr[7] = (byte)height;
			ihdr[8] = 8;
			ihdr[9] = 6;
			Chunk(ms, "IHDR", ihdr);
			byte[] raw = new byte[(width * 4 + 1) * height];
			for (int y = 0; y < height; y++)
			{
				raw[y * (width * 4 + 1)] = 0;
				Array.Copy(rgba, y * width * 4, raw, y * (width * 4 + 1) + 1, width * 4);
			}
			using (MemoryStream z = new MemoryStream())
			{
				z.WriteByte(0x78);
				z.WriteByte(0x9C);
				using (DeflateStream ds = new DeflateStream(z, CompressionLevel.Optimal, true))
				{
					ds.Write(raw, 0, raw.Length);
				}
				uint a = 1, b = 0;
				foreach (byte v in raw)
				{
					a = (a + v) % 65521;
					b = (b + a) % 65521;
				}
				uint ad = (b << 16) | a;
				z.WriteByte((byte)(ad >> 24));
				z.WriteByte((byte)(ad >> 16));
				z.WriteByte((byte)(ad >> 8));
				z.WriteByte((byte)ad);
				Chunk(ms, "IDAT", z.ToArray());
			}
			Chunk(ms, "IEND", new byte[0]);
			return ms.ToArray();
		}
	}
}
