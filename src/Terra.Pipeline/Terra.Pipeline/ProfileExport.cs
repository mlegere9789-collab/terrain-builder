using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using Terra.Core;

namespace Terra.Pipeline;

public static class ProfileExport
{
	private static string N(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	public static string ToCsv(IReadOnlyList<(double d, double z)> p, string? attribution = null)
	{
		StringBuilder stringBuilder = new StringBuilder("distance_m,height_m\n");
		foreach (var (v, v2) in p)
		{
			stringBuilder.Append(N(v)).Append(',').Append(N(v2))
				.Append('\n');
		}
		if (attribution != null)
		{
			return Credit.CsvComment(stringBuilder.ToString(), attribution);
		}
		return stringBuilder.ToString();
	}

	public static string ToDxf(IReadOnlyList<(double d, double z)> p, string layer = "PROFILE", string? attribution = null)
	{
		StringBuilder sb = new StringBuilder();
		G(0, "SECTION");
		G(2, "ENTITIES");
		G(0, "POLYLINE");
		G(8, layer);
		G(66, "1");
		G(70, "0");
		foreach (var (v2, v3) in p)
		{
			G(0, "VERTEX");
			G(8, layer);
			G(10, N(v2));
			G(20, N(v3));
			G(30, "0");
		}
		G(0, "SEQEND");
		G(8, layer);
		G(0, "ENDSEC");
		G(0, "EOF");
		if (attribution != null)
		{
			return Credit.DxfComment(sb.ToString(), attribution);
		}
		return sb.ToString();
		void G(int code, string v)
		{
			sb.Append(code.ToString(CultureInfo.InvariantCulture)).Append('\n').Append(v)
				.Append('\n');
		}
	}

	public static string ToSvg(IReadOnlyList<(double d, double z)> p, string title = "Terrain profile", string? attribution = null)
	{
		double w = 800.0;
		double h = 300.0;
		double i = 40.0;
		double num;
		if (p.Count <= 0)
		{
			num = 1.0;
		}
		else
		{
			num = Math.Max(1E-09, p[p.Count - 1].d);
		}
		double dmax = num;
		double zmin = ((p.Count > 0) ? p.Min(((double d, double z) q) => q.z) : 0.0);
		double zmax = ((p.Count > 0) ? p.Max(((double d, double z) q) => q.z) : 1.0);
		if (zmax - zmin < 1E-09)
		{
			zmax = zmin + 1.0;
		}
		string value = string.Join(" ", p.Select(((double d, double z) q) => X(q.d) + "," + Y(q.z)));
		string text = System.FormattableString.Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(w)}\" height=\"{N(h)}\" viewBox=\"0 0 {N(w)} {N(h)}\"><title>{esc(title)}</title><rect width=\"100%\" height=\"100%\" fill=\"#fff\"/><polyline points=\"{value}\" fill=\"none\" stroke=\"#a84400\" stroke-width=\"2\"/><text x=\"{N(i)}\" y=\"20\" font-family=\"sans-serif\" font-size=\"13\">{esc(title)}: length {dmax:0.##} m, height {zmin:0.##} to {zmax:0.##} m</text>") + ((attribution == null) ? "" : $"<text x=\"{N(i)}\" y=\"{N(h - 8.0)}\" font-family=\"sans-serif\" font-size=\"10\" fill=\"#666\">{esc(Credit.Line(attribution))}</text>") + "</svg>";
		if (attribution != null)
		{
			return Credit.SvgDesc(text, attribution);
		}
		return text;
		string X(double d)
		{
			return N(i + d / dmax * (w - 2.0 * i));
		}
		string Y(double z)
		{
			return N(h - i - (z - zmin) / (zmax - zmin) * (h - 2.0 * i));
		}
		static string esc(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}

	public static (double length, double ascent, double descent, double maxSlopePct) Stats(IReadOnlyList<(double d, double z)> p)
	{
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		for (int i = 1; i < p.Count; i++)
		{
			double num4 = p[i].z - p[i - 1].z;
			double num5 = p[i].d - p[i - 1].d;
			if (num4 > 0.0)
			{
				num += num4;
			}
			else
			{
				num2 -= num4;
			}
			if (num5 > 1E-09)
			{
				num3 = Math.Max(num3, Math.Abs(num4 / num5) * 100.0);
			}
		}
		double item;
		if (p.Count != 0)
		{
			item = p[p.Count - 1].d - p[0].d;
		}
		else
		{
			item = 0.0;
		}
		return (length: item, ascent: num, descent: num2, maxSlopePct: num3);
	}
}
