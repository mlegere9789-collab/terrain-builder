using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;

namespace Terra.Cli;

public static class EstimateBenchCli
{
	private static string? Opt(string[] a, string name)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return null;
		}
		return a[num + 1];
	}

	public static int Run(string[] a)
	{
		string text = a[1];
		int num = int.Parse(Opt(a, "--size") ?? "601", CultureInfo.InvariantCulture);
		double num2 = double.Parse(Opt(a, "--east") ?? "0", CultureInfo.InvariantCulture);
		double num3 = double.Parse(Opt(a, "--north") ?? "0", CultureInfo.InvariantCulture);
		bool flag = Array.IndexOf(a, "--adaptive") >= 0;
		double e = double.Parse(Opt(a, "--e") ?? "0.02", CultureInfo.InvariantCulture);
		using GeoTiffSource geoTiffSource = new GeoTiffSource(text);
		GridInfo info = geoTiffSource.Info;
		double num4 = info.X0 + num2;
		double num5 = info.Y(info.Rows - 1) + num3;
		Aoi aoi = Aoi.Rect(num4, num5, num4 + (double)(num - 1) * info.Step, num5 + (double)(num - 1) * info.Step, "bench");
		EstimateBenchResult estimateBenchResult = EstimateBench.Run(text, aoi, flag, e, Console.Error.WriteLine);
		Console.WriteLine(System.FormattableString.Invariant($"{(flag ? "adaptive" : "exact")} {num}x{num}: actual {estimateBenchResult.ActualFaces:N0} faces, live {estimateBenchResult.ActualLiveBytes / 1048576.0:F0} MB, {estimateBenchResult.ActualSeconds:F2} s | quick {estimateBenchResult.QuickFaces:N0} faces ({(double)estimateBenchResult.QuickFaces / (double)estimateBenchResult.ActualFaces:F2}), memory x{estimateBenchResult.QuickMemoryRatio:F2}, time x{estimateBenchResult.QuickSeconds / estimateBenchResult.ActualSeconds:F2} | calibrated {estimateBenchResult.CalibratedFaces:N0} faces ({(double)estimateBenchResult.CalibratedFaces / (double)estimateBenchResult.ActualFaces:F2}), memory x{estimateBenchResult.CalibratedMemoryRatio:F2}, time x{string.Join(", x", estimateBenchResult.TimeRatios.Select((double t) => t.ToString("F2", CultureInfo.InvariantCulture)))}"));
		Console.WriteLine(JsonSerializer.Serialize(estimateBenchResult));
		return 0;
	}
}
