using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public sealed class OrthoSampler
{
	private readonly IReadOnlyList<GeoImage> _im;

	private readonly OverlapPolicy _policy;

	private readonly double _feather;

	public int Count => _im.Count;

	public OrthoSampler(IReadOnlyList<GeoImage> images, OverlapPolicy policy, double featherPixels)
	{
		_im = images;
		_policy = policy;
		_feather = Math.Max(1E-06, featherPixels);
	}

	public bool TrySample(double x, double y, out byte r, out byte g, out byte b, out int first)
	{
		r = (g = (b = 0));
		first = -1;
		switch (_policy)
		{
		case OverlapPolicy.FirstWins:
		{
			for (int j = 0; j < _im.Count; j++)
			{
				if (_im[j].TrySample(x, y, out r, out g, out b))
				{
					first = j;
					return true;
				}
			}
			return false;
		}
		case OverlapPolicy.LastWins:
		{
			for (int num9 = _im.Count - 1; num9 >= 0; num9--)
			{
				if (_im[num9].TrySample(x, y, out r, out g, out b))
				{
					first = num9;
					return true;
				}
			}
			return false;
		}
		default:
		{
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			double num4 = 0.0;
			double num5 = -1.0;
			for (int i = 0; i < _im.Count; i++)
			{
				GeoImage geoImage = _im[i];
				if (geoImage.TrySample(x, y, out var r2, out var g2, out var b2))
				{
					double num6 = 1.0;
					if (_policy == OverlapPolicy.Feather)
					{
						(double col, double row) tuple = geoImage.GroundToPixel(x, y);
						double item = tuple.col;
						double item2 = tuple.row;
						int num7 = Compat.Clamp((int)Math.Round(item), geoImage.WinCol0, geoImage.WinCol0 + geoImage.WW - 1) - geoImage.WinCol0;
						int num8 = Compat.Clamp((int)Math.Round(item2), geoImage.WinRow0, geoImage.WinRow0 + geoImage.WH - 1) - geoImage.WinRow0;
						num6 = Compat.Clamp((double)FeatherMap.Of(geoImage)[(long)num8 * (long)geoImage.WW + num7] / _feather, 0.001, 1.0);
					}
					num += (double)(int)r2 * num6;
					num2 += (double)(int)g2 * num6;
					num3 += (double)(int)b2 * num6;
					num4 += num6;
					if (num6 > num5)
					{
						num5 = num6;
						first = i;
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
	}
}
