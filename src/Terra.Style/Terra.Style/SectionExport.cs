using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public static class SectionExport
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string R(double d)
	{
		return d.ToString("R", Inv);
	}

	public static string ToCsv(SectionResult s, string? attribution = null)
	{
		StringBuilder stringBuilder = new StringBuilder("run,distance_m,x,y,z\n");
		for (int i = 0; i < s.Runs.Count; i++)
		{
			foreach (ProfilePoint item in s.Runs[i])
			{
				stringBuilder.Append(i + 1).Append(',').Append(R(item.Distance))
					.Append(',')
					.Append(R(item.X))
					.Append(',')
					.Append(R(item.Y))
					.Append(',')
					.Append(R(item.Z))
					.Append('\n');
			}
		}
		if (attribution != null)
		{
			return Credit.CsvComment(stringBuilder.ToString(), attribution);
		}
		return stringBuilder.ToString();
	}

	public static Drawing2D ToDrawing(SectionResult s, double verticalExaggeration = 1.0, string title = "Profile", string? attribution = null)
	{
		if (!(verticalExaggeration > 0.0))
		{
			throw new ArgumentOutOfRangeException("verticalExaggeration");
		}
		Drawing2D drawing2D = new Drawing2D
		{
			Credit = attribution
		}.Layer("PROFILE", 1, "#B22222").Layer("PROFILE_FRAME", 8, "#444444").Layer("PROFILE_TEXT");
		if (s.Runs.Count == 0)
		{
			return drawing2D;
		}
		foreach (List<ProfilePoint> run in s.Runs)
		{
			drawing2D.Polyline("PROFILE", run.Select((ProfilePoint p) => (Distance: p.Distance, p.Z * verticalExaggeration)));
		}
		double minZ = s.MinZ;
		double maxZ = s.MaxZ;
		double num = GridOverlay.NiceInterval(Math.Max(maxZ - minZ, 1E-06), 5);
		double num2 = Math.Floor(minZ / num) * num;
		double num3 = Math.Ceiling(maxZ / num) * num;
		if (num3 == num2)
		{
			num3 = num2 + num;
		}
		double num4 = GridOverlay.NiceInterval(s.PathLength, 8);
		double num5 = Math.Max(s.PathLength, (num3 - num2) * verticalExaggeration) * 0.02;
		drawing2D.Polyline("PROFILE_FRAME", new(double, double)[4]
		{
			(0.0, num2 * verticalExaggeration),
			(s.PathLength, num2 * verticalExaggeration),
			(s.PathLength, num3 * verticalExaggeration),
			(0.0, num3 * verticalExaggeration)
		}, closed: true);
		int num6 = Math.Max(0, (int)Math.Ceiling(0.0 - Math.Log10(num) - 1E-09));
		for (double num7 = num2; num7 <= num3 + num * 1E-09; num7 += num)
		{
			drawing2D.Line("PROFILE_FRAME", 0.0, num7 * verticalExaggeration, (0.0 - num5) * 0.6, num7 * verticalExaggeration);
			drawing2D.Text("PROFILE_TEXT", (0.0 - num5) * 0.8, num7 * verticalExaggeration - num5 / 2.0, num5, 0.0, num7.ToString("F" + num6, Inv));
		}
		for (double num8 = 0.0; num8 <= s.PathLength + num4 * 1E-09; num8 += num4)
		{
			drawing2D.Line("PROFILE_FRAME", num8, num2 * verticalExaggeration, num8, num2 * verticalExaggeration - num5 * 0.6);
			drawing2D.Text("PROFILE_TEXT", num8, num2 * verticalExaggeration - num5 * 2.0, num5, 0.0, num8.ToString("0.###", Inv), centered: true);
		}
		drawing2D.Text("PROFILE_TEXT", 0.0, num3 * verticalExaggeration + num5, num5 * 1.3, 0.0, $"{title}  length {s.PathLength.ToString("0.##", Inv)} m  vertical x{verticalExaggeration.ToString("0.##", Inv)}");
		return drawing2D;
	}

	public static Drawing2D ToPlanDrawing(SectionResult s, string? attribution = null)
	{
		Drawing2D drawing2D = new Drawing2D
		{
			Credit = attribution
		}.Layer("SECTION_PATH", 3, "#2E8B57");
		drawing2D.Polyline("SECTION_PATH", s.Path);
		return drawing2D;
	}
}
