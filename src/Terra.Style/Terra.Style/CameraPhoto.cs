using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.Style;

public sealed class CameraPhoto
{
	public string Path { get; init; } = "";


	public string Name { get; init; } = "";


	public int Width { get; init; }

	public int Height { get; init; }

	public byte[] Rgba { get; init; } = Array.Empty<byte>();


	public CameraModel Camera { get; init; }

	public string Format { get; init; } = "";


	public List<string> Notes { get; init; } = new List<string>();


	public bool Sample(double u, double v, out double r, out double g, out double b)
	{
		r = (g = (b = 0.0));
		if (u < -0.5 || v < -0.5 || u > (double)Width - 0.5 || v > (double)Height - 0.5)
		{
			return false;
		}
		u = Compat.Clamp(u, 0.0, Width - 1);
		v = Compat.Clamp(v, 0.0, Height - 1);
		int c0 = (int)u;
		int r2 = (int)v;
		int c1 = Math.Min(c0 + 1, Width - 1);
		int r3 = Math.Min(r2 + 1, Height - 1);
		double tc = u - (double)c0;
		double tr = v - (double)r2;
		if (Rgba[(r2 * Width + c0) * 4 + 3] < 128)
		{
			return false;
		}
		r = Ch(0);
		g = Ch(1);
		b = Ch(2);
		return true;
		double Ch(int ch)
		{
			double num = (int)Rgba[(r2 * Width + c0) * 4 + ch];
			double num2 = (int)Rgba[(r2 * Width + c1) * 4 + ch];
			double num3 = (int)Rgba[(r3 * Width + c0) * 4 + ch];
			double num4 = (int)Rgba[(r3 * Width + c1) * 4 + ch];
			return (num * (1.0 - tc) + num2 * tc) * (1.0 - tr) + (num3 * (1.0 - tc) + num4 * tc) * tr;
		}
	}

	public static CameraPhoto Load(JobImage ji, double[] origin)
	{
		using IRasterSource rasterSource = Raster.Open(ji.Path);
		int num = rasterSource.Width;
		int num2 = rasterSource.Height;
		if ((long)num * (long)num2 > 100000000)
		{
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"camera photo of {(long)num * (long)num2:N0} pixels"), "reduce it below 100 million pixels"));
		}
		byte[] array = Raster.ReadAll(rasterSource);
		List<string> list = new List<string>();
		if (rasterSource.Orientation != 1)
		{
			(array, num, num2) = ApplyOrientation(array, num, num2, rasterSource.Orientation);
			list.Add($"EXIF orientation {rasterSource.Orientation} applied: the photo is used as displayed ({num}x{num2}); control points and the principal point refer to the displayed image");
		}
		CameraModel camera = CameraModel.FromSpec(ji.Camera ?? throw new TerraException(Messages.E201(ji.Path + ": camera photo without a camera description")), num, num2, origin);
		return new CameraPhoto
		{
			Path = ji.Path,
			Name = System.IO.Path.GetFileName(ji.Path),
			Width = num,
			Height = num2,
			Rgba = array,
			Camera = camera,
			Format = rasterSource.Format,
			Notes = list
		};
	}

	public static (byte[] rgba, int w, int h) ApplyOrientation(byte[] src, int w, int h, int orientation)
	{
		if (orientation == 1)
		{
			return (rgba: src, w: w, h: h);
		}
		bool num = orientation >= 5;
		int num2 = (num ? h : w);
		int num3 = (num ? w : h);
		byte[] array = new byte[src.Length];
		for (int i = 0; i < num3; i++)
		{
			for (int j = 0; j < num2; j++)
			{
				int num4;
				int num5;
				switch (orientation)
				{
				case 2:
					num4 = w - 1 - j;
					num5 = i;
					break;
				case 3:
					num4 = w - 1 - j;
					num5 = h - 1 - i;
					break;
				case 4:
					num4 = j;
					num5 = h - 1 - i;
					break;
				case 5:
					num4 = i;
					num5 = j;
					break;
				case 6:
					num4 = i;
					num5 = h - 1 - j;
					break;
				case 7:
					num4 = w - 1 - i;
					num5 = h - 1 - j;
					break;
				default:
					num4 = w - 1 - i;
					num5 = j;
					break;
				}
				Buffer.BlockCopy(src, (num5 * w + num4) * 4, array, (i * num2 + j) * 4, 4);
			}
		}
		return (rgba: array, w: num2, h: num3);
	}
}
