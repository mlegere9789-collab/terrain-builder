using System;
using Terra.Core;

namespace Terra.Style;

public sealed class TextureTile
{
	public int Index { get; init; }

	public string FileName { get; set; } = "";


	public int Width { get; init; }

	public int Height { get; init; }

	public double X0 { get; init; }

	public double Y1 { get; init; }

	public double PixelSize { get; init; }

	public byte[] Rgba { get; set; } = Array.Empty<byte>();


	public bool HasAlpha { get; init; }

	public int TriangleCount { get; set; }

	public (double u, double v) Uv(double x, double y, VOrigin origin = VOrigin.Bottom)
	{
		double item = (x - X0) / ((double)Width * PixelSize);
		double num = (Y1 - y) / ((double)Height * PixelSize);
		return (u: item, v: (origin == VOrigin.Top) ? num : (1.0 - num));
	}

	public (byte r, byte g, byte b, byte a) SampleUv(double u, double v, VOrigin origin = VOrigin.Bottom)
	{
		double num = ((origin == VOrigin.Top) ? v : (1.0 - v));
		double num2 = Compat.Clamp(u * (double)Width - 0.5, 0.0, Width - 1);
		double num3 = Compat.Clamp(num * (double)Height - 0.5, 0.0, Height - 1);
		int x0 = (int)num2;
		int y0 = (int)num3;
		int x1 = Math.Min(x0 + 1, Width - 1);
		int y1 = Math.Min(y0 + 1, Height - 1);
		double tx = num2 - (double)x0;
		double ty = num3 - (double)y0;
		return (r: (byte)Math.Round(Ch(0)), g: (byte)Math.Round(Ch(1)), b: (byte)Math.Round(Ch(2)), a: (byte)Math.Round(Ch(3)));
		double Ch(int c)
		{
			double num4 = (int)Rgba[(y0 * Width + x0) * 4 + c];
			double num5 = (int)Rgba[(y0 * Width + x1) * 4 + c];
			double num6 = (int)Rgba[(y1 * Width + x0) * 4 + c];
			double num7 = (int)Rgba[(y1 * Width + x1) * 4 + c];
			return (num4 * (1.0 - tx) + num5 * tx) * (1.0 - ty) + (num6 * (1.0 - tx) + num7 * tx) * ty;
		}
	}
}
