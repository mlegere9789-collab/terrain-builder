using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Cli;

public static class StyleCli
{
	private static string Opt(string[] a, string n)
	{
		int num = Array.IndexOf(a, n);
		if (num < 0 || num + 1 >= a.Length || a[num + 1].StartsWith("--"))
		{
			return "";
		}
		return a[num + 1];
	}

	private static bool Has(string[] a, string n)
	{
		return Array.IndexOf(a, n) >= 0;
	}

	public static void Apply(Job job, string[] a)
	{
		string text = Opt(a, "--snap");
		if (text != null && text.Length > 0)
		{
			job.SnapToNodes = !text.Equals("off", StringComparison.OrdinalIgnoreCase) && !text.Equals("false", StringComparison.OrdinalIgnoreCase);
		}
		if (Has(a, "--hillshade-multi"))
		{
			job.Style.HillshadeMulti = true;
		}
		string text2 = Opt(a, "--slope-unit");
		if (text2 != null && text2.Length > 0)
		{
			job.Style.SlopeUnit = (text2.StartsWith("p", StringComparison.OrdinalIgnoreCase) ? SlopeUnit.Percent : SlopeUnit.Degrees);
		}
		string text3 = Opt(a, "--slope-thresholds");
		if (text3 != null && text3.Length > 0)
		{
			double[] array = (from x in text3.Split(',', StringSplitOptions.RemoveEmptyEntries)
				select double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
			if (job.Style.SlopeUnit == SlopeUnit.Percent)
			{
				job.Style.SlopeThresholdsPercent = array;
			}
			else
			{
				job.Style.SlopeThresholds = array;
			}
		}
		string text4 = Opt(a, "--slope-ramp");
		if (text4 != null && text4.Length > 0)
		{
			job.Style.SlopeRampJson = File.ReadAllText(text4);
		}
		if (Has(a, "--bake-texture"))
		{
			job.Style.BakeTexture = true;
		}
		if (Has(a, "--colorvision-apply"))
		{
			job.Style.ColorVisionApplyToModel = true;
		}
	}
}
