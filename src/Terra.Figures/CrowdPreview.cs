using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Top view of a planned crowd for the dialog: the area outline and one dot per person with a short line for the heading.</summary>
public static class CrowdPreview
{
	public static Raster Render(CrowdResult res, IList<V2> polygon, int width, int height)
	{
		Raster r = new Raster(width, height, 0xF4F5F7);
		double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
		foreach (V2 p in polygon)
		{
			minX = Math.Min(minX, p.X);
			maxX = Math.Max(maxX, p.X);
			minY = Math.Min(minY, p.Y);
			maxY = Math.Max(maxY, p.Y);
		}
		double span = Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6) * 1.08;
		double scale = Math.Min(width, height) / span;
		double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
		Func<double, int> sx = x => (int)Math.Round(width / 2.0 + (x - cx) * scale);
		Func<double, int> sy = y => (int)Math.Round(height / 2.0 - (y - cy) * scale);
		for (int i = 0; i < polygon.Count; i++)
		{
			V2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
			r.Line(sx(a.X), sy(a.Y), sx(b.X), sy(b.Y), 0x5A6470);
		}
		foreach (CrowdMember m in res.Members)
		{
			FigurePersonOptions v = res.Variants[m.Variant];
			int col = v.Age < 13 ? 0x2E9F6B : (v.Age < 60 ? 0x2F62B5 : 0xC2712A);
			int px = sx(m.X), py = sy(m.Y);
			double rad = Math.Max(2.0, res.MinSpacing * scale * 0.28);
			r.FillCircle(px, py, (int)Math.Round(rad), col);
			double h = m.HeadingDeg * M.Deg;
			r.Line(px, py, px + (int)Math.Round(Math.Sin(h) * rad * 2.2), py - (int)Math.Round(Math.Cos(h) * rad * 2.2), 0x202428);
		}
		return r;
	}
}
