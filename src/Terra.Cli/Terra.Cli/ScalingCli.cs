using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Pipeline;

namespace Terra.Cli;

public static class ScalingCli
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

	private static bool Has(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	public static int Run(string[] a)
	{
		string text = Opt(a, "--mosaic");
		if (text != null)
		{
			string[] array = text.Split('x', 'X');
			int num = int.Parse(array[0], System.Globalization.CultureInfo.InvariantCulture);
			int down = ((array.Length > 1) ? int.Parse(array[1], System.Globalization.CultureInfo.InvariantCulture) : num);
			MosaicScaleResult mosaicScaleResult = ScalingBench.RunMosaic(num, down, !Has(a, "--no-sensitivity"), Console.Error.WriteLine);
			Console.WriteLine(mosaicScaleResult);
			(long, long, double, double, double, ulong) tuple = ScalingBench.DirectCensus(num, down);
			bool flag = mosaicScaleResult.Valid == tuple.Item1 && mosaicScaleResult.NoData == tuple.Item2 && mosaicScaleResult.Min == tuple.Item3 && mosaicScaleResult.Max == tuple.Item4 && mosaicScaleResult.BitChecksum == tuple.Item6 && Math.Abs(mosaicScaleResult.Mean - tuple.Item5) <= 1E-09 * Math.Abs(tuple.Item5);
			Console.WriteLine(System.FormattableString.Invariant($"census equals the direct evaluation of the analytic surface at every node: {(flag ? "yes" : "NO")} (valid {tuple.Item1:N0}, nodata {tuple.Item2:N0}, min {tuple.Item3:F3}, max {tuple.Item4:F3}, mean {tuple.Item5:F4})"));
			Console.WriteLine(System.FormattableString.Invariant($"seam mean |dz| over interior (east-west {mosaicScaleResult.SeamRatioEw:F3}, north-south {mosaicScaleResult.SeamRatioNs:F3}); window verified: {mosaicScaleResult.WindowVerified}"));
			if (!flag || !mosaicScaleResult.WindowVerified)
			{
				return 3;
			}
			return 0;
		}
		List<ScaleStage> list = ScalingBench.RunStages((Opt(a, "--sizes") ?? "250,500,1000,2000,4000").Split(',').Select(int.Parse).ToArray(), int.Parse(Opt(a, "--adaptive-max") ?? "1000", System.Globalization.CultureInfo.InvariantCulture), Console.WriteLine);
		foreach (ScaleStage item in list)
		{
			Console.WriteLine(item);
		}
		bool flag2 = list.All((ScaleStage s) => s.Passes);
		Console.WriteLine(flag2 ? ("all stages within n log n (exponent <= " + 1.25 + ")") : ("SUPER-LINEAR stage(s): " + string.Join(", ", from s in list
			where !s.Passes
			select s.Name)));
		if (!Has(a, "--gate") || flag2)
		{
			return 0;
		}
		return 3;
	}
}
