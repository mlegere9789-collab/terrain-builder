using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Pipeline;

public static class BlockDiagnosis
{
	private static readonly Regex Node = new Regex("col (-?\\d+), row (-?\\d+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static BlockContext Context(Msg m, Job job, IElevationSource? src, out VoidReport? report)
	{
		report = null;
		if (m.Code != "E150" || src == null)
		{
			return new BlockContext(0, 0.0, 0L);
		}
		string where = "";
		Match match = Node.Match(m.Evidence ?? "");
		if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2))
		{
			where = "X " + src.Info.X(result).ToString("0", CultureInfo.InvariantCulture) + ", Y " + src.Info.Y(result2).ToString("0", CultureInfo.InvariantCulture);
		}
		if (job.Aoi != null)
		{
			try
			{
				report = VoidScan.Scan(src, job.Aoi);
			}
			catch (TerraException)
			{
				report = null;
			}
		}
		if (!(report == null))
		{
			return new BlockContext(report.Holes, report.Fraction, report.Nodata, where);
		}
		return new BlockContext(0, 0.0, 0L, where);
	}

	public static double FillDistanceFor(VoidReport? r, double step)
	{
		if (!(r == null))
		{
			return Math.Max(50.0, Math.Ceiling((double)(r.MaxDepthNodes + 1) * step * 1.25));
		}
		return 50.0;
	}

	public static bool ApplyFix(Job job, BlockFix fix, VoidReport? holes, double step, out string error)
	{
		error = "";
		List<string> list = new List<string>(fix.Settings);
		if (fix.Settings.Any((string s) => s.StartsWith("Surface.Nodata=Idw", StringComparison.Ordinal)))
		{
			list.Add("Surface.MaxFillDistance=" + FillDistanceFor(holes, step).ToString("R", CultureInfo.InvariantCulture));
			list.Add("Style.Masks.Layer=true");
		}
		return JobOptions.TryApply(job, list, out error);
	}

	public static void LowerDetail(Job job)
	{
		SurfaceOptions surface = job.Surface;
		if (surface.Mode == SurfaceMode.AdaptiveTin && surface.MaxError > 0.0)
		{
			surface.MaxError = Math.Min(2.0, QuickPath.Nice125(surface.MaxError * 4.0));
			surface.FaceBudget = Math.Min(surface.FaceBudget, 200000L);
		}
		else
		{
			surface.Mode = SurfaceMode.AdaptiveTin;
			surface.MaxError = QuickPath.Nice125(0.05);
			surface.FaceBudget = 1000000L;
		}
		job.Limits.AdaptEOnFaceBudget = true;
	}
}
