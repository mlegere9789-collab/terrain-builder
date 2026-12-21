using System;

namespace Terra.Render;

/// <summary>
/// Where the red, green and blue byte of one pixel sit in the memory of a platform bitmap (QC10-06). Windows keeps a 24-bit bitmap as blue, green, red; other platforms as red, green, blue
/// or with a fourth byte; Eto says so only through <c>BitmapData.TranslateArgbToData</c>. The order is read from what that method gives for pure red, green, blue and black, so no platform is assumed.
/// </summary>
public readonly struct ChannelOrder
{
	/// <summary>Bytes of one pixel in the bitmap (3 or 4).</summary>
	public int BytesPerPixel { get; }

	/// <summary>The byte of the pixel that holds red, green and blue (0 = first byte in memory).</summary>
	public int R { get; }
	public int G { get; }
	public int B { get; }

	public ChannelOrder(int bytesPerPixel, int r, int g, int b)
	{
		BytesPerPixel = bytesPerPixel;
		R = r;
		G = g;
		B = b;
	}

	/// <summary>Red, green, blue in memory (the layout of the live picture's own bytes).</summary>
	public static ChannelOrder Rgb => new ChannelOrder(3, 0, 1, 2);

	/// <summary>Blue, green, red in memory (a 24-bit Windows bitmap).</summary>
	public static ChannelOrder Bgr => new ChannelOrder(3, 2, 1, 0);

	/// <summary>
	/// The order from the four pixel values the platform gives for opaque pure red (0xFFFF0000), green (0xFF00FF00), blue (0xFF0000FF) and black (0xFF000000), each as the little-endian bytes
	/// of the pixel in memory. False when the probes do not show three different bytes (the caller then sets pixels one by one through the platform).
	/// </summary>
	public static bool TryFromTranslated(int red, int green, int blue, int black, int bytesPerPixel, out ChannelOrder order)
	{
		order = default(ChannelOrder);
		if (bytesPerPixel < 3 || bytesPerPixel > 4)
		{
			return false;
		}
		int r = Position(red, black, bytesPerPixel);
		int g = Position(green, black, bytesPerPixel);
		int b = Position(blue, black, bytesPerPixel);
		if (r < 0 || g < 0 || b < 0 || r == g || r == b || g == b)
		{
			return false;
		}
		order = new ChannelOrder(bytesPerPixel, r, g, b);
		return true;
	}

	/// <summary>The one byte (0..bpp-1) where the probe differs from black, with the value 255; -1 when there is not exactly one.</summary>
	private static int Position(int probe, int black, int bpp)
	{
		int found = -1;
		for (int i = 0; i < bpp; i++)
		{
			int a = (int)(((uint)probe >> (8 * i)) & 0xFF);
			int k = (int)(((uint)black >> (8 * i)) & 0xFF);
			if (a != k)
			{
				if (found >= 0 || a != 255)
				{
					return -1;
				}
				found = i;
			}
		}
		return found;
	}
}

/// <summary>Pure conversion of the live picture (RGB bytes, top row first) to the raw memory of a platform bitmap, tested without any window.</summary>
public static class FrameBytes
{
	/// <summary>
	/// Writes the picture into <paramref name="dst"/>, <paramref name="scanWidth"/> bytes per row: each pixel's red, green and blue go to the bytes of <paramref name="order"/>, any other byte of a 4-byte pixel is 255 (opaque);
	/// when <paramref name="flipped"/> the first row of the picture is the LAST row of the memory (the platform keeps the image upside down). Bytes of a row beyond the pixels are not touched.
	/// </summary>
	public static void Fill(byte[] srgb8, int width, int height, ChannelOrder order, int scanWidth, bool flipped, byte[] dst)
	{
		if (srgb8 == null)
		{
			throw new ArgumentNullException(nameof(srgb8));
		}
		if (dst == null)
		{
			throw new ArgumentNullException(nameof(dst));
		}
		if (width < 0 || height < 0 || (long)width * height * 3 > srgb8.LongLength)
		{
			throw new ArgumentException("the picture is smaller than its size says");
		}
		int bpp = order.BytesPerPixel;
		if (bpp < 3 || bpp > 4 || order.R < 0 || order.G < 0 || order.B < 0 || order.R >= bpp || order.G >= bpp || order.B >= bpp || order.R == order.G || order.R == order.B || order.G == order.B)
		{
			throw new ArgumentException("the byte order is not valid");
		}
		if (scanWidth < width * bpp || (long)scanWidth * height > dst.LongLength)
		{
			throw new ArgumentException("the destination is smaller than its rows say");
		}
		int alpha = bpp == 4 ? 6 - order.R - order.G - order.B : -1;
		for (int y = 0; y < height; y++)
		{
			int row = (flipped ? height - 1 - y : y) * scanWidth;
			int s = y * width * 3;
			for (int x = 0; x < width; x++)
			{
				int d = row + x * bpp;
				dst[d + order.R] = srgb8[s];
				dst[d + order.G] = srgb8[s + 1];
				dst[d + order.B] = srgb8[s + 2];
				if (alpha >= 0)
				{
					dst[d + alpha] = 255;
				}
				s += 3;
			}
		}
	}
}

/// <summary>
/// When the live window rebuilds its scene from the document after an edit (QC10-09): the meshing of a large terrain takes seconds and Rhino waits for it, so a rebuild starts only after the document
/// has been quiet for a while that grows with what the last rebuild cost, and never while the person is still editing. Pure, so the rules are tested without Rhino.
/// </summary>
public static class LiveRebuildPolicy
{
	/// <summary>The quiet time after the last edit before a rebuild starts.</summary>
	public const double MinQuietMs = 500.0;

	/// <summary>How many times the cost of the last rebuild the document must be quiet for (so that a 10 s rebuild is not started again 0.5 s after the next click).</summary>
	public const double CostFactor = 2.0;

	/// <summary>The longest quiet time asked for, so that the picture is never stale for more than this after the last edit.</summary>
	public const double MaxQuietMs = 15000.0;

	public static double QuietMs(double lastRebuildMs)
	{
		double q = Math.Max(MinQuietMs, CostFactor * Math.Max(0.0, lastRebuildMs));
		return Math.Min(MaxQuietMs, q);
	}

	/// <summary>True when the scene is to be rebuilt now: there is none yet, or the document changed and has been quiet for <see cref="QuietMs"/>.</summary>
	public static bool ShouldRebuild(bool haveScene, bool dirty, double msSinceLastChange, double lastRebuildMs)
	{
		if (!haveScene)
		{
			return true;
		}
		return dirty && msSinceLastChange > QuietMs(lastRebuildMs);
	}
}
