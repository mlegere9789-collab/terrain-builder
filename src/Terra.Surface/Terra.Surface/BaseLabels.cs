using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class BaseLabels
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>The centre of the model as engraved. The coordinate system is named by the caller (its short registry code or name, see Terra.Geodesy.CrsShortLabel); without one only the numbers are printed. No system is ever assumed.</summary>
	public static string CoordinateText(double e, double n, string crsTag = "")
	{
		string core = $"E {e.ToString("F2", Inv)} N {n.ToString("F2", Inv)}";
		string tag = Printable(crsTag);
		return (tag.Length == 0) ? core : (core + " " + tag);
	}

	/// <summary>The text with every character the engraving font cannot draw (it would be a box) taken out, and no longer than a base can hold.</summary>
	public static string Printable(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		foreach (char c in text)
		{
			if (StrokeFont.Has(c))
			{
				sb.Append(c);
			}
		}
		string result = sb.ToString().Trim();
		return (result.Length > 40) ? result.Substring(0, 40).Trim() : result;
	}

	public static string ScaleText(double denominator)
	{
		return "1:" + denominator.ToString("0.###", Inv);
	}

	public static List<string> Content(BaseLabelOptions o, Aoi aoi, string? coordinateText = null)
	{
		List<string> list = new List<string>();
		string text = ((o.SiteName.Length > 0) ? o.SiteName : aoi.Name);
		if (text.Length > 0)
		{
			list.Add(text);
		}
		if (o.ShowScale && o.ScaleDenominator > 0.0)
		{
			list.Add(ScaleText(o.ScaleDenominator));
		}
		if (o.ShowCoordinates)
		{
			list.Add(coordinateText != null ? Printable(coordinateText) : CoordinateText((aoi.XMin + aoi.XMax) / 2.0, (aoi.YMin + aoi.YMax) / 2.0));
		}
		return list;
	}

	public static LabelSet Build(BaseLabelOptions o, Aoi aoi, (double x0, double y0, double x1, double y1) footprint, double baseZ, double rotationDeg = 0.0, LabelReading reading = LabelReading.FromBelow, string? coordinateText = null)
	{
		BaseLabelOptions o2 = o;
		List<string> lines = Content(o2, aoi, coordinateText);
		double H = o2.TextHeight;
		if (!(H > 0.0) || !Compat.IsFinite(H))
		{
			throw new TerraException(SolidMessages.E784($"text height {H}"));
		}
		double num = footprint.x1 - footprint.x0;
		double num2 = footprint.y1 - footprint.y0;
		double pitchK = 1.7;
		double arrowK = 3.4;
		double num3 = Math.Min((Width(H) > 0.9 * num) ? (0.9 * num / Width(H)) : 1.0, (Height(H) > 0.6 * num2) ? (0.6 * num2 / Height(H)) : 1.0);
		H *= num3;
		double num4 = Width(H);
		double num5 = Height(H);
		double i = H / 6.0;
		List<LabelItem> list = new List<LabelItem>();
		double num6 = ((lines.Count == 0) ? 0.0 : (lines.Max((string l) => StrokeFont.Measure(l)) * i));
		double u2 = (-num4) / 2.0;
		double num7 = num5 / 2.0 - ((lines.Count == 0) ? 0.0 : (1.0 * H));
		for (int j = 0; j < lines.Count; j++)
		{
			double v2 = num7 - (double)j * pitchK * H;
			List<IReadOnlyList<(double, double, double)>> polylines = ((IEnumerable<List<(double, double)>>)StrokeFont.Layout(lines[j])).Select((Func<List<(double, double)>, IReadOnlyList<(double, double, double)>>)((List<(double x, double y)> s) => s.Select(((double x, double y) p) => Map(u2 + p.x * i, v2 + p.y * i)).ToList())).ToList();
			list.Add(new LabelItem("text", lines[j], H, polylines));
		}
		if (o2.ShowNorthArrow)
		{
			double ax = u2 + num6 + 1.5 * H;
			double ay = (-num5) / 2.0;
			(double, double, double)[] item = new(double, double, double)[2]
			{
				Map(ax, ay),
				Map(ax, ay + 2.0 * H)
			};
			(double, double, double)[] item2 = new(double, double, double)[3]
			{
				Map(ax - 0.4 * H, ay + 1.4 * H),
				Map(ax, ay + 2.0 * H),
				Map(ax + 0.4 * H, ay + 1.4 * H)
			};
			IEnumerable<IReadOnlyList<(double, double, double)>> collection = ((IEnumerable<List<(double, double)>>)StrokeFont.Layout("N")).Select((Func<List<(double, double)>, IReadOnlyList<(double, double, double)>>)((List<(double x, double y)> s) => s.Select(((double x, double y) p) => Map(ax - 2.0 * i + p.x * i, ay + 2.3 * H + p.y * i)).ToList()));
			List<IReadOnlyList<(double, double, double)>> list2 = new List<IReadOnlyList<(double, double, double)>> { item, item2 };
			list2.AddRange(collection);
			list.Add(new LabelItem("north-arrow", "N", H, list2));
		}
		(double, double, double)[] source = new(double, double, double)[4]
		{
			Map((-num4) / 2.0, (-num5) / 2.0),
			Map(num4 / 2.0, (-num5) / 2.0),
			Map(num4 / 2.0, num5 / 2.0),
			Map((-num4) / 2.0, num5 / 2.0)
		};
		(double, double, double, double) block = (source.Min(((double, double, double) c) => c.Item1), source.Min(((double, double, double) c) => c.Item2), source.Max(((double, double, double) c) => c.Item1), source.Max(((double, double, double) c) => c.Item2));
		return new LabelSet
		{
			Items = list,
			Z = baseZ,
			StrokeWidth = o2.LineWidthFraction * H,
			Reading = reading,
			Block = block,
			TextHeight = H
		};
		double Height(double h)
		{
			return Math.Max((lines.Count == 0) ? 0.0 : (((double)(lines.Count - 1) * pitchK + 1.4) * h), o2.ShowNorthArrow ? (arrowK * h) : 0.0);
		}
		(double, double, double) Map(double u, double v)
		{
			double num8 = rotationDeg * Math.PI / 180.0;
			double num9 = Math.Cos(num8);
			double num10 = Math.Sin(num8);
			double num11 = u * num9 - v * num10;
			double num12 = u * num10 + v * num9;
			double num13 = (footprint.x0 + footprint.x1) / 2.0;
			double num14 = (footprint.y0 + footprint.y1) / 2.0;
			if (reading != 0)
			{
				return (num13 + num11, num14 - num12, baseZ);
			}
			return (num13 + num11, num14 + num12, baseZ);
		}
		double Width(double h)
		{
			return Math.Max((lines.Count == 0) ? 0.0 : (lines.Max((string l) => StrokeFont.Measure(l)) * h / 6.0), 0.0) + (o2.ShowNorthArrow ? (2.5 * h) : 0.0);
		}
	}
}
