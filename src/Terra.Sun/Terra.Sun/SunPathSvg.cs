using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using Terra.Core;

namespace Terra.Sun;

/// <summary>Text for the module, from the shared EN/FR string tables of Terra.Core (keys "sun.*"), independent of the current UI language so that files are deterministic.</summary>
public static class SunText
{
	/// <summary>The text for a key in the given language; the key itself when unknown.</summary>
	public static string T(string key, bool french)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table(french ? "fr" : "en");
		if (t.TryGetValue(key, out string v) && v.Length > 0)
		{
			return v;
		}
		if (Localization.Table("en").TryGetValue(key, out v))
		{
			return v;
		}
		return key;
	}

	/// <summary>The text with {0}, {1} ... filled with invariant-culture values.</summary>
	public static string F(string key, bool french, params object[] args)
	{
		return string.Format(CultureInfo.InvariantCulture, T(key, french), args);
	}

	public static string Month(int month, bool french)
	{
		return T("sun.month." + month.ToString(CultureInfo.InvariantCulture), french);
	}
}

/// <summary>Writes a sun path diagram as a standalone SVG file.</summary>
public static class SunPathSvg
{
	public sealed class Options
	{
		public SkyProjection Projection { get; set; } = SkyProjection.Stereographic;
		public bool French { get; set; }
		public bool ShowHourLines { get; set; } = true;
		public bool ShowMarks { get; set; } = true;
		/// <summary>Optional skyline to draw as a grey silhouette.</summary>
		public HorizonProfile Horizon { get; set; }
		/// <summary>North angle of the model: when set, the diagram is rotated so that model +Y points up (as the plan view of the model), else true north is up.</summary>
		public SunFrame? ModelFrame { get; set; }
		/// <summary>An optional mark for the Sun at a chosen moment.</summary>
		public SunPosition? Now { get; set; }
		public string Title { get; set; }
	}

	private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

	private static string Rgb(double declination)
	{
		// blue at -23.4 (December in the north), through green at 0, to orange at +23.4
		double t = Math.Max(-1.0, Math.Min(1.0, declination / 23.44));
		int r, g, b;
		if (t < 0)
		{
			double u = -t;
			r = (int)Math.Round(40 + (1 - u) * 30);
			g = (int)Math.Round(150 - u * 60);
			b = (int)Math.Round(120 + u * 110);
		}
		else
		{
			r = (int)Math.Round(40 + t * 190);
			g = (int)Math.Round(150 - t * 20);
			b = (int)Math.Round(120 - t * 100);
		}
		return "#" + r.ToString("x2", CultureInfo.InvariantCulture) + g.ToString("x2", CultureInfo.InvariantCulture) + b.ToString("x2", CultureInfo.InvariantCulture);
	}

	public static string Render(SunPathModel m, Options opt)
	{
		bool fr = opt.French;
		const double cx = 450, cy = 500, R = 340;
		double rot = opt.ModelFrame.HasValue ? opt.ModelFrame.Value.NorthAngleDeg : 0.0; // model +Y up: true north is rotated by the north angle
		Func<double, double, Tuple<double, double>> pt = (az, el) =>
		{
			SunPath.Project(opt.Projection, az, el, out double x, out double y);
			double a = rot * Math.PI / 180.0; // rotate counter-clockwise by the north angle (true north lies that far counter-clockwise from +Y)
			double rx = x * Math.Cos(a) - y * Math.Sin(a), ry = x * Math.Sin(a) + y * Math.Cos(a);
			return Tuple.Create(cx + R * rx, cy - R * ry);
		};
		var sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
		sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 900 960\" width=\"900\" height=\"960\" font-family=\"Segoe UI, Arial, sans-serif\">\n");
		sb.Append("<rect width=\"900\" height=\"960\" fill=\"#ffffff\"/>\n");
		string title = opt.Title ?? SunText.F("sun.svg.title", fr, m.Observer.ToString(), m.Year);
		sb.Append("<text x=\"450\" y=\"40\" text-anchor=\"middle\" font-size=\"24\" font-weight=\"600\" fill=\"#1b2a41\">" + WebUtility.HtmlEncode(title) + "</text>\n");
		string sub = SunText.F("sun.svg.sub", fr, N(m.Observer.Latitude), N(m.Observer.Longitude), m.Zone.Id, SunText.T(opt.Projection == SkyProjection.Stereographic ? "sun.proj.stereo" : opt.Projection == SkyProjection.Orthographic ? "sun.proj.ortho" : "sun.proj.equi", fr));
		sb.Append("<text x=\"450\" y=\"68\" text-anchor=\"middle\" font-size=\"14\" fill=\"#44546a\">" + WebUtility.HtmlEncode(sub) + "</text>\n");
		// horizon disc
		sb.Append("<circle cx=\"" + N(cx) + "\" cy=\"" + N(cy) + "\" r=\"" + N(R) + "\" fill=\"#f6f8fb\" stroke=\"#1b2a41\" stroke-width=\"2\"/>\n");
		// skyline
		if (opt.Horizon != null)
		{
			var pts = new StringBuilder();
			for (int i = 0; i < opt.Horizon.Elevation.Length; i++)
			{
				double az = i * opt.Horizon.StepDeg;
				var p = pt(az, opt.Horizon.Elevation[i]);
				pts.Append(N(p.Item1) + "," + N(p.Item2) + " ");
			}
			sb.Append("<polygon points=\"" + pts.ToString().TrimEnd() + "\" fill=\"#8b95a5\" fill-opacity=\"0.35\" stroke=\"#5b6575\" stroke-width=\"1\"/>\n");
			// the area between horizon ring and skyline is what is blocked: drawn as the complement
		}
		// elevation rings
		foreach (int el in new[] { 15, 30, 45, 60, 75 })
		{
			SunPath.Project(opt.Projection, 0, el, out _, out double ry);
			sb.Append("<circle cx=\"" + N(cx) + "\" cy=\"" + N(cy) + "\" r=\"" + N(R * ry) + "\" fill=\"none\" stroke=\"#c5ccd8\" stroke-width=\"1\" stroke-dasharray=\"2 4\"/>\n");
			var lp = pt(rot > 0 ? 45 + 0.0 : 45, el);
			sb.Append("<text x=\"" + N(lp.Item1 + 3) + "\" y=\"" + N(lp.Item2 - 2) + "\" font-size=\"11\" fill=\"#7a8699\">" + el.ToString(CultureInfo.InvariantCulture) + "\u00b0</text>\n");
		}
		// spokes
		for (int az = 0; az < 360; az += 30)
		{
			var a = pt(az, 90);
			var b = pt(az, 0);
			sb.Append("<line x1=\"" + N(a.Item1) + "\" y1=\"" + N(a.Item2) + "\" x2=\"" + N(b.Item1) + "\" y2=\"" + N(b.Item2) + "\" stroke=\"#d6dce6\" stroke-width=\"1\"/>\n");
		}
		string[] dirs = { "N", "E", "S", "W" };
		for (int k = 0; k < 4; k++)
		{
			var p = pt(k * 90, -9.5); // just outside the horizon ring
			sb.Append("<text x=\"" + N(p.Item1) + "\" y=\"" + N(p.Item2 + 7) + "\" text-anchor=\"middle\" font-size=\"22\" font-weight=\"700\" fill=\"#1b2a41\">" + WebUtility.HtmlEncode(SunText.T("sun.dir." + dirs[k], fr)) + "</text>\n");
		}
		for (int az = 30; az < 360; az += 30)
		{
			if (az % 90 == 0)
			{
				continue;
			}
			var p = pt(az, -5.5);
			sb.Append("<text x=\"" + N(p.Item1) + "\" y=\"" + N(p.Item2 + 4) + "\" text-anchor=\"middle\" font-size=\"11\" fill=\"#7a8699\">" + az.ToString(CultureInfo.InvariantCulture) + "\u00b0</text>\n");
		}
		// hour curves
		if (opt.ShowHourLines)
		{
			foreach (SunPathCurve c in m.Hours)
			{
				foreach (double[] piece in c.Pieces)
				{
					var pts = new StringBuilder();
					for (int i = 0; i + 1 < piece.Length; i += 2)
					{
						var p = pt(piece[i], piece[i + 1]);
						pts.Append(N(p.Item1) + "," + N(p.Item2) + " ");
					}
					sb.Append("<polyline points=\"" + pts.ToString().TrimEnd() + "\" fill=\"none\" stroke=\"#9aa5b8\" stroke-width=\"1\" stroke-dasharray=\"4 3\"/>\n");
					// label at the point of highest elevation
					int best = 0;
					for (int i = 1; i * 2 + 1 < piece.Length; i++)
					{
						if (piece[2 * i + 1] > piece[2 * best + 1])
						{
							best = i;
						}
					}
					var lp = pt(piece[2 * best], piece[2 * best + 1]);
					sb.Append("<text x=\"" + N(lp.Item1) + "\" y=\"" + N(lp.Item2 - 4) + "\" text-anchor=\"middle\" font-size=\"11\" fill=\"#5b6575\">" + c.Hour.ToString("00", CultureInfo.InvariantCulture) + "h</text>\n");
				}
			}
		}
		// day curves
		foreach (SunPathCurve c in m.Days)
		{
			double decl = Solar.At(m.Observer, m.Zone.ToUnix(c.Date.AddHours(12)), null).Declination;
			string col = Rgb(decl);
			foreach (double[] piece in c.Pieces)
			{
				var pts = new StringBuilder();
				for (int i = 0; i + 1 < piece.Length; i += 2)
				{
					var p = pt(piece[i], piece[i + 1]);
					pts.Append(N(p.Item1) + "," + N(p.Item2) + " ");
				}
				sb.Append("<polyline points=\"" + pts.ToString().TrimEnd() + "\" fill=\"none\" stroke=\"" + col + "\" stroke-width=\"" + (c.IsSpecial ? "3" : "1.6") + "\" stroke-linejoin=\"round\"/>\n");
			}
		}
		if (opt.ShowMarks)
		{
			foreach (SunPathMark mk in m.Marks)
			{
				SunPathCurve c = m.Days.FirstOrDefault(x => x.Date == mk.Date);
				if (c == null || !c.IsSpecial)
				{
					continue;
				}
				var p = pt(mk.Azimuth, mk.Elevation);
				sb.Append("<circle cx=\"" + N(p.Item1) + "\" cy=\"" + N(p.Item2) + "\" r=\"3\" fill=\"#ffffff\" stroke=\"#1b2a41\" stroke-width=\"1.2\"/>\n");
			}
		}
		// month labels at noon on the special curves
		foreach (SunPathCurve c in m.Days.Where(x => x.IsSpecial))
		{
			SunPathMark noon = m.Marks.Where(x => x.Date == c.Date).OrderByDescending(x => x.Elevation).FirstOrDefault();
			if (noon == null)
			{
				continue;
			}
			var p = pt(noon.Azimuth, noon.Elevation);
			sb.Append("<text x=\"" + N(p.Item1) + "\" y=\"" + N(p.Item2 - 8) + "\" text-anchor=\"middle\" font-size=\"12\" font-weight=\"600\" fill=\"#1b2a41\">" + c.Date.Day.ToString(CultureInfo.InvariantCulture) + " " + WebUtility.HtmlEncode(SunText.Month(c.Date.Month, fr)) + "</text>\n");
		}
		if (opt.Now.HasValue && opt.Now.Value.ElevationGeometric > -5.0)
		{
			var p = pt(opt.Now.Value.Azimuth, Math.Max(0.0, opt.Now.Value.ElevationGeometric));
			sb.Append("<circle cx=\"" + N(p.Item1) + "\" cy=\"" + N(p.Item2) + "\" r=\"9\" fill=\"#ffcc33\" stroke=\"#b8860b\" stroke-width=\"2\"/>\n");
		}
		// legend
		sb.Append("<text x=\"450\" y=\"905\" text-anchor=\"middle\" font-size=\"13\" fill=\"#44546a\">" + WebUtility.HtmlEncode(SunText.T(opt.ModelFrame.HasValue ? "sun.svg.legend.model" : "sun.svg.legend.north", fr)) + "</text>\n");
		sb.Append("<text x=\"450\" y=\"926\" text-anchor=\"middle\" font-size=\"12\" fill=\"#7a8699\">" + WebUtility.HtmlEncode(SunText.T("sun.svg.legend.hours", fr)) + "</text>\n");
		sb.Append("</svg>\n");
		return sb.ToString();
	}
}
