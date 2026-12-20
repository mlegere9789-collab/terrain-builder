using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using Terra.Core;

namespace Terra.Env;

/// <summary>The two charts of the report as inline SVG: the climate diagram (rain as bars, temperature as a line) and the wind rose. Deterministic: the same numbers give the same bytes.</summary>
public static class EnvCharts
{
	private static string D(double v)
	{
		return Math.Round(v, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
	}

	private static string Esc(string s)
	{
		return WebUtility.HtmlEncode(s);
	}

	/// <summary>A round step (1, 2, 5 times a power of ten) that gives about <paramref name="ticks"/> intervals over a range.</summary>
	public static double NiceStep(double range, int ticks)
	{
		if (!(range > 0.0) || double.IsInfinity(range))
		{
			return 1.0;
		}
		double raw = range / Math.Max(1, ticks);
		double pow = Math.Pow(10.0, Math.Floor(Math.Log10(raw)));
		double frac = raw / pow;
		double nice = frac <= 1.0 ? 1.0 : (frac <= 2.0 ? 2.0 : (frac <= 5.0 ? 5.0 : 10.0));
		return nice * pow;
	}

	public static string ClimateDiagram(ClimateNormals c, EnvFormat f)
	{
		const double W = 640.0, H = 320.0, L = 54.0, R = 54.0, T = 28.0, B = 40.0;
		double pw = W - L - R;
		double ph = H - T - B;
		bool imp = f.Units == EnvUnits.Imperial;
		double[] temp = c.TmeanC.Select((double t) => imp ? t * 1.8 + 32.0 : t).ToArray();
		double[] tmax = c.TmaxC.Select((double t) => imp ? t * 1.8 + 32.0 : t).ToArray();
		double[] tmin = c.TminC.Select((double t) => imp ? t * 1.8 + 32.0 : t).ToArray();
		double[] rain = c.PrecipMm.Select((double p) => imp ? p / 25.4 : p).ToArray();
		double tlo = Math.Min(0.0, Math.Floor(tmin.Min() / 5.0) * 5.0);
		double thi = Math.Ceiling(tmax.Max() / 5.0) * 5.0;
		if (imp)
		{
			tlo = Math.Min(32.0, Math.Floor(tmin.Min() / 10.0) * 10.0);
			thi = Math.Ceiling(tmax.Max() / 10.0) * 10.0;
		}
		if (thi - tlo < 10.0)
		{
			thi = tlo + 10.0;
		}
		double tstep = NiceStep(thi - tlo, 5);
		thi = tlo + Math.Ceiling((thi - tlo) / tstep) * tstep;
		double pmax = Math.Max(rain.Max(), imp ? 1.0 : 25.0);
		double pstep = NiceStep(pmax, 5);
		pmax = Math.Ceiling(pmax / pstep) * pstep;
		Func<double, double> ty = (double t) => T + ph - (t - tlo) / (thi - tlo) * ph;
		Func<double, double> py = (double p) => T + ph - p / pmax * ph;
		double slot = pw / 12.0;
		StringBuilder sb = new StringBuilder();
		string title = f.T("env.chart.climate.title");
		string desc = f.F("env.chart.climate.desc", f.Temp(c.MeanTempC), f.Precip(c.PrecipAnnualMm));
		sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 640 320\" role=\"img\" aria-labelledby=\"cd-t cd-d\" class=\"chart\"><title id=\"cd-t\">").Append(Esc(title)).Append("</title><desc id=\"cd-d\">").Append(Esc(desc)).Append("</desc>\n");
		// grid and left axis (temperature)
		for (double t = tlo; t <= thi + 1e-9; t += tstep)
		{
			sb.Append("<line class=\"grid\" x1=\"").Append(D(L)).Append("\" y1=\"").Append(D(ty(t))).Append("\" x2=\"").Append(D(L + pw)).Append("\" y2=\"").Append(D(ty(t))).Append("\" stroke=\"#c9ced6\" stroke-width=\"0.7\"/>");
			sb.Append("<text class=\"ax\" x=\"").Append(D(L - 6)).Append("\" y=\"").Append(D(ty(t) + 4)).Append("\" text-anchor=\"end\" font-size=\"11\" fill=\"currentColor\">").Append(f.N(t, 0)).Append("</text>\n");
		}
		for (double p = 0.0; p <= pmax + 1e-9; p += pstep)
		{
			sb.Append("<text class=\"ax\" x=\"").Append(D(L + pw + 6)).Append("\" y=\"").Append(D(py(p) + 4)).Append("\" text-anchor=\"start\" font-size=\"11\" fill=\"currentColor\">").Append(f.N(p, imp ? 1 : 0)).Append("</text>\n");
		}
		sb.Append("<text class=\"ax\" x=\"").Append(D(L)).Append("\" y=\"14\" text-anchor=\"start\" font-size=\"11\" fill=\"currentColor\">").Append(Esc(imp ? "\u00B0F" : "\u00B0C")).Append("</text>");
		sb.Append("<text class=\"ax\" x=\"").Append(D(L + pw)).Append("\" y=\"14\" text-anchor=\"end\" font-size=\"11\" fill=\"currentColor\">").Append(Esc(imp ? "in" : "mm")).Append("</text>\n");
		// rain bars
		for (int m = 0; m < 12; m++)
		{
			double x = L + m * slot + slot * 0.18;
			double top = py(rain[m]);
			sb.Append("<rect class=\"rain\" x=\"").Append(D(x)).Append("\" y=\"").Append(D(top)).Append("\" width=\"").Append(D(slot * 0.64)).Append("\" height=\"").Append(D(T + ph - top)).Append("\" fill=\"#3b78c4\"/>");
		}
		// temperature line and its range
		StringBuilder line = new StringBuilder();
		StringBuilder hi = new StringBuilder();
		StringBuilder lo = new StringBuilder();
		for (int m = 0; m < 12; m++)
		{
			double x = L + m * slot + slot / 2.0;
			line.Append(m == 0 ? "M" : "L").Append(D(x)).Append(' ').Append(D(ty(temp[m])));
			hi.Append(m == 0 ? "M" : "L").Append(D(x)).Append(' ').Append(D(ty(tmax[m])));
			lo.Append(m == 0 ? "M" : "L").Append(D(x)).Append(' ').Append(D(ty(tmin[m])));
		}
		sb.Append("\n<path class=\"tmax\" d=\"").Append(hi).Append("\" fill=\"none\" stroke=\"#d98b7e\" stroke-width=\"1.2\" stroke-dasharray=\"4 3\"/>");
		sb.Append("<path class=\"tmin\" d=\"").Append(lo).Append("\" fill=\"none\" stroke=\"#7ea9d9\" stroke-width=\"1.2\" stroke-dasharray=\"4 3\"/>");
		sb.Append("<path class=\"tmean\" d=\"").Append(line).Append("\" fill=\"none\" stroke=\"#c0392b\" stroke-width=\"2.2\"/>\n");
		for (int m = 0; m < 12; m++)
		{
			sb.Append("<text class=\"ax\" x=\"").Append(D(L + m * slot + slot / 2.0)).Append("\" y=\"").Append(D(H - 20)).Append("\" text-anchor=\"middle\" font-size=\"11\" fill=\"currentColor\">").Append(Esc(f.MonthShort(m + 1))).Append("</text>");
		}
		sb.Append("\n<line x1=\"").Append(D(L)).Append("\" y1=\"").Append(D(T + ph)).Append("\" x2=\"").Append(D(L + pw)).Append("\" y2=\"").Append(D(T + ph)).Append("\" stroke=\"currentColor\" stroke-width=\"1\"/>");
		// legend
		sb.Append("\n<g font-size=\"11\" fill=\"currentColor\"><rect x=\"").Append(D(L + 4)).Append("\" y=\"").Append(D(H - 12)).Append("\" width=\"10\" height=\"8\" fill=\"#3b78c4\"/><text x=\"").Append(D(L + 18)).Append("\" y=\"").Append(D(H - 5)).Append("\">").Append(Esc(f.T("env.chart.rain"))).Append("</text>");
		sb.Append("<line x1=\"").Append(D(L + 130)).Append("\" y1=\"").Append(D(H - 8)).Append("\" x2=\"").Append(D(L + 146)).Append("\" y2=\"").Append(D(H - 8)).Append("\" stroke=\"#c0392b\" stroke-width=\"2.2\"/><text x=\"").Append(D(L + 150)).Append("\" y=\"").Append(D(H - 5)).Append("\">").Append(Esc(f.T("env.chart.tmean"))).Append("</text>");
		sb.Append("<line x1=\"").Append(D(L + 290)).Append("\" y1=\"").Append(D(H - 8)).Append("\" x2=\"").Append(D(L + 306)).Append("\" y2=\"").Append(D(H - 8)).Append("\" stroke=\"#d98b7e\" stroke-width=\"1.2\" stroke-dasharray=\"4 3\"/><text x=\"").Append(D(L + 310)).Append("\" y=\"").Append(D(H - 5)).Append("\">").Append(Esc(f.T("env.chart.trange"))).Append("</text></g>\n");
		sb.Append("</svg>");
		return sb.ToString();
	}

	public static string WindRose(ClimateNormals c, EnvFormat f)
	{
		const double S = 320.0, CX = 160.0, CY = 160.0, RMAX = 112.0;
		double max = c.WindRose.Max();
		if (!(max > 0.0))
		{
			max = 1.0;
		}
		double scale = Math.Ceiling(max * 100.0 / 5.0) * 5.0 / 100.0;
		StringBuilder sb = new StringBuilder();
		string title = f.T("env.chart.wind.title");
		string desc = c.PrevailingSector >= 0 ? f.F("env.chart.wind.desc", f.Sector(c.PrevailingSector), f.N(c.WindRose[c.PrevailingSector] * 100.0, 0)) : f.T("env.chart.wind.none");
		sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 320 320\" role=\"img\" aria-labelledby=\"wr-t wr-d\" class=\"chart\"><title id=\"wr-t\">").Append(Esc(title)).Append("</title><desc id=\"wr-d\">").Append(Esc(desc)).Append("</desc>\n");
		foreach (double frac in new[] { 0.5, 1.0 })
		{
			double r = RMAX * frac;
			sb.Append("<circle class=\"grid\" cx=\"").Append(D(CX)).Append("\" cy=\"").Append(D(CY)).Append("\" r=\"").Append(D(r)).Append("\" fill=\"none\" stroke=\"#c9ced6\" stroke-width=\"0.7\"/>");
			sb.Append("<text class=\"ax\" x=\"").Append(D(CX + 3)).Append("\" y=\"").Append(D(CY - r - 2)).Append("\" font-size=\"10\" fill=\"currentColor\">").Append(f.N(scale * frac * 100.0, 0)).Append(" %</text>");
		}
		sb.Append("\n");
		for (int s = 0; s < 16; s++)
		{
			double r = c.WindRose[s] / scale * RMAX;
			if (!(r > 0.0))
			{
				continue;
			}
			double a1 = (s * 22.5 - 10.0) * Math.PI / 180.0;
			double a2 = (s * 22.5 + 10.0) * Math.PI / 180.0;
			double x1 = CX + r * Math.Sin(a1);
			double y1 = CY - r * Math.Cos(a1);
			double x2 = CX + r * Math.Sin(a2);
			double y2 = CY - r * Math.Cos(a2);
			sb.Append("<path class=\"petal").Append(s == c.PrevailingSector ? " main" : "").Append("\" d=\"M").Append(D(CX)).Append(' ').Append(D(CY)).Append(" L").Append(D(x1)).Append(' ').Append(D(y1)).Append(" A").Append(D(r)).Append(' ').Append(D(r)).Append(" 0 0 1 ").Append(D(x2)).Append(' ').Append(D(y2)).Append(" Z\" fill=\"").Append(s == c.PrevailingSector ? "#c0392b" : "#3b78c4").Append("\" fill-opacity=\"0.8\"/>");
		}
		sb.Append("\n");
		foreach (int s in new[] { 0, 4, 8, 12 })
		{
			double a = s * 22.5 * Math.PI / 180.0;
			double x = CX + (RMAX + 16.0) * Math.Sin(a);
			double y = CY - (RMAX + 16.0) * Math.Cos(a) + 4.0;
			sb.Append("<text class=\"ax\" x=\"").Append(D(x)).Append("\" y=\"").Append(D(y)).Append("\" text-anchor=\"middle\" font-size=\"13\" font-weight=\"bold\" fill=\"currentColor\">").Append(Esc(f.Sector(s))).Append("</text>");
		}
		sb.Append("\n</svg>");
		return sb.ToString();
	}
}
