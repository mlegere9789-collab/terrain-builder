using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.IO.Photos;

namespace Terra.IO;

public sealed class GeoImage
{
	private bool? _hasInvalid;

	public string Path { get; init; } = "";


	public int Width { get; init; }

	public int Height { get; init; }

	public byte[] Rgba { get; init; } = Array.Empty<byte>();


	public int WinCol0 { get; init; }

	public int WinRow0 { get; init; }

	public int WinWidth { get; init; } = -1;


	public int WinHeight { get; init; } = -1;


	public double X0 { get; init; }

	public double Y0 { get; init; }

	public double Dx { get; init; }

	public double Dy { get; init; }

	public double Rx { get; init; }

	public double Ry { get; init; }

	public IPixelMap? Map { get; init; }

	public string CrsId { get; init; } = "EPSG:2154";


	public IPhotoCrs? Crs { get; init; }

	public string Georeference { get; init; } = "";


	public double? GeorefRmsMetres { get; init; }

	public List<string> Notes { get; init; } = new List<string>();


	public string Format { get; init; } = "";


	public int SourceWidth { get; init; }

	public int SourceHeight { get; init; }

	public int Decimation { get; init; } = 1;


	public byte AlphaThreshold { get; init; } = 128;


	public string? SidecarUsed { get; init; }

	public int WW
	{
		get
		{
			if (WinWidth >= 0)
			{
				return WinWidth;
			}
			return Width;
		}
	}

	public int WH
	{
		get
		{
			if (WinHeight >= 0)
			{
				return WinHeight;
			}
			return Height;
		}
	}

	public IPixelMap PixelMap => (IPixelMap)(Map ?? ((object)new Affine(Dx, Rx, X0, Ry, Dy, Y0)));

	public bool IsNorthUpSameCrs => NorthUpSameCrs;

	private bool NorthUpSameCrs
	{
		get
		{
			if (Map == null && Crs == null && Rx == 0.0 && Ry == 0.0 && Dx > 0.0)
			{
				return Dy < 0.0;
			}
			return false;
		}
	}

	public bool HasInvalidPixels
	{
		get
		{
			if (!_hasInvalid.HasValue)
			{
				bool value = false;
				for (int i = 3; i < Rgba.Length; i += 4)
				{
					if (Rgba[i] < AlphaThreshold)
					{
						value = true;
						break;
					}
				}
				_hasInvalid = value;
			}
			return _hasInvalid.Value;
		}
	}

	public double XMin
	{
		get
		{
			if (!NorthUpSameCrs)
			{
				return Footprint().Min(((double x, double y) p) => p.x);
			}
			return X0 - Math.Abs(Dx) / 2.0;
		}
	}

	public double XMax
	{
		get
		{
			if (!NorthUpSameCrs)
			{
				return Footprint().Max(((double x, double y) p) => p.x);
			}
			return X0 + (double)(Width - 1) * Dx + Math.Abs(Dx) / 2.0;
		}
	}

	public double YMax
	{
		get
		{
			if (!NorthUpSameCrs)
			{
				return Footprint().Max(((double x, double y) p) => p.y);
			}
			return Y0 + Math.Abs(Dy) / 2.0;
		}
	}

	public double YMin
	{
		get
		{
			if (!NorthUpSameCrs)
			{
				return Footprint().Min(((double x, double y) p) => p.y);
			}
			return Y0 + (double)(Height - 1) * Dy - Math.Abs(Dy) / 2.0;
		}
	}

	public double GroundPixelSize
	{
		get
		{
			(double x, double y) tuple = PixelToGround((double)Width / 2.0, (double)Height / 2.0);
			(double, double) tuple2 = PixelToGround((double)Width / 2.0 + 1.0, (double)Height / 2.0);
			(double, double) tuple3 = tuple;
			(double, double) tuple4 = PixelToGround((double)Width / 2.0, (double)Height / 2.0 + 1.0);
			return Math.Sqrt(Math.Sqrt((tuple3.Item1 - tuple2.Item1) * (tuple3.Item1 - tuple2.Item1) + (tuple3.Item2 - tuple2.Item2) * (tuple3.Item2 - tuple2.Item2)) * Math.Sqrt((tuple3.Item1 - tuple4.Item1) * (tuple3.Item1 - tuple4.Item1) + (tuple3.Item2 - tuple4.Item2) * (tuple3.Item2 - tuple4.Item2)));
		}
	}

	public (double col, double row) GroundToPixel(double x, double y)
	{
		if (Crs != null)
		{
			(x, y) = Crs.FromLambert93(x, y);
		}
		return PixelMap.ToPixel(x, y);
	}

	public (double x, double y) PixelToGround(double col, double row)
	{
		var (num, num2) = PixelMap.ToGround(col, row);
		if (Crs == null)
		{
			return (x: num, y: num2);
		}
		return Crs.ToLambert93(num, num2);
	}

	public (double x, double y)[] Footprint()
	{
		return new(double, double)[4]
		{
			PixelToGround(-0.5, -0.5),
			PixelToGround((double)Width - 0.5, -0.5),
			PixelToGround((double)Width - 0.5, (double)Height - 0.5),
			PixelToGround(-0.5, (double)Height - 0.5)
		};
	}

	public bool Covers(double x, double y)
	{
		if (NorthUpSameCrs)
		{
			if (x >= XMin - 1E-09 && x <= XMax + 1E-09 && y >= YMin - 1E-09)
			{
				return y <= YMax + 1E-09;
			}
			return false;
		}
		var (num, num2) = GroundToPixel(x, y);
		if (num >= -0.500000001 && num <= (double)Width - 0.5 + 1E-09 && num2 >= -0.500000001)
		{
			return num2 <= (double)Height - 0.5 + 1E-09;
		}
		return false;
	}

	private bool Px(int c, int r, out int o)
	{
		c -= WinCol0;
		r -= WinRow0;
		o = 0;
		if (c < 0 || r < 0 || c >= WW || r >= WH)
		{
			return false;
		}
		o = (r * WW + c) * 4;
		return true;
	}

	public bool TrySample(double x, double y, out byte r, out byte g, out byte b)
	{
		byte a;
		return TrySample(x, y, out r, out g, out b, out a);
	}

	public bool TrySample(double x, double y, out byte r, out byte g, out byte b, out byte a)
	{
		r = (g = (b = 0));
		a = 0;
		double num;
		double num2;
		if (NorthUpSameCrs)
		{
			if (!Covers(x, y))
			{
				return false;
			}
			num = (x - X0) / Dx;
			num2 = (y - Y0) / Dy;
		}
		else
		{
			(num, num2) = GroundToPixel(x, y);
			if (!(num >= -0.500000001) || !(num <= (double)Width - 0.5 + 1E-09) || !(num2 >= -0.500000001) || !(num2 <= (double)Height - 0.5 + 1E-09))
			{
				return false;
			}
		}
		num = Compat.Clamp(num, 0.0, Width - 1);
		num2 = Compat.Clamp(num2, 0.0, Height - 1);
		return SamplePixelCoord(num, num2, out r, out g, out b, out a);
	}

	public bool SamplePixelCoord(double fc, double fr, out byte r, out byte g, out byte b, out byte a)
	{
		r = (g = (b = 0));
		a = 0;
		int num = (int)Math.Floor(fc);
		int num2 = (int)Math.Floor(fr);
		int c = Math.Min(num + 1, Width - 1);
		int r2 = Math.Min(num2 + 1, Height - 1);
		double tc = fc - (double)num;
		double tr = fr - (double)num2;
		if (!Px(num, num2, out var o0) | !Px(c, num2, out var o2) | !Px(num, r2, out var o) | !Px(c, r2, out var o3))
		{
			return false;
		}
		double w0 = (1.0 - tc) * (1.0 - tr);
		double w2 = tc * (1.0 - tr);
		double w = (1.0 - tc) * tr;
		double w3 = tc * tr;
		int o4;
		int num3 = (Px((int)Math.Round(fc, MidpointRounding.AwayFromZero), (int)Math.Round(fr, MidpointRounding.AwayFromZero), out o4) ? o4 : o0);
		if (Rgba[num3 + 3] < AlphaThreshold)
		{
			return false;
		}
		if (HasInvalidPixels)
		{
			if (Rgba[o0 + 3] < AlphaThreshold)
			{
				w0 = 0.0;
			}
			if (Rgba[o2 + 3] < AlphaThreshold)
			{
				w2 = 0.0;
			}
			if (Rgba[o + 3] < AlphaThreshold)
			{
				w = 0.0;
			}
			if (Rgba[o3 + 3] < AlphaThreshold)
			{
				w3 = 0.0;
			}
			double num4 = w0 + w2 + w + w3;
			if (num4 <= 0.0)
			{
				return false;
			}
			w0 /= num4;
			w2 /= num4;
			w /= num4;
			w3 /= num4;
		}
		if (!HasInvalidPixels)
		{
			r = (byte)Math.Round(Ch2(0));
			g = (byte)Math.Round(Ch2(1));
			b = (byte)Math.Round(Ch2(2));
			a = (byte)Math.Round(Ch2(3));
			return true;
		}
		r = (byte)Math.Round(Ch(0));
		g = (byte)Math.Round(Ch(1));
		b = (byte)Math.Round(Ch(2));
		a = (byte)Math.Round(Ch(3));
		return true;
		double Ch(int ch)
		{
			return (double)(int)Rgba[o0 + ch] * w0 + (double)(int)Rgba[o2 + ch] * w2 + (double)(int)Rgba[o + ch] * w + (double)(int)Rgba[o3 + ch] * w3;
		}
		double Ch2(int ch)
		{
			double num5 = (int)Rgba[o0 + ch];
			double num6 = (int)Rgba[o2 + ch];
			double num7 = (int)Rgba[o + ch];
			double num8 = (int)Rgba[o3 + ch];
			return (num5 * (1.0 - tc) + num6 * tc) * (1.0 - tr) + (num7 * (1.0 - tc) + num8 * tc) * tr;
		}
	}
}
