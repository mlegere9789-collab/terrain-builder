using System;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class AsyncKeys
{
	public static string ForAudit(Job j)
	{
		return string.Join("|", j.Sources.Select((JobSource s) => s.Path).OrderBy<string, string>((string p) => p, StringComparer.Ordinal)) + "#" + j.OverlapRule + "#" + j.DataOps.Resample.Policy.ToString() + "#" + j.DataOps.Resample.TargetStep.ToString("R", CultureInfo.InvariantCulture);
	}

	public static string ForJob(Job j)
	{
		return j.ToJson();
	}

	public static string ForPlan(Job j, string choices)
	{
		return ForJob(j) + "#" + choices;
	}
}
