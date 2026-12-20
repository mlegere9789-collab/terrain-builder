using System;
using System.Globalization;
using System.IO;
using System.Text;
using Terra.Core;

namespace Terra.Tests.FixF;

/// <summary>Shared helpers of the QC-3 fix tests: run the terra command in-process, write small grids and jobs.</summary>
internal static class TestKit
{
	private static readonly object Gate = new object();

	/// <summary>Runs <c>terra args</c> in this process; returns the exit code and what was written to stdout and stderr.</summary>
	public static (int code, string output, string error) RunTerra(bool french, params string[] args)
	{
		lock (Gate)
		{
			TextWriter oldOut = Console.Out;
			TextWriter oldErr = Console.Error;
			bool oldFrench = Localization.French;
			StringWriter o = new StringWriter();
			StringWriter e = new StringWriter();
			try
			{
				Console.SetOut(o);
				Console.SetError(e);
				Localization.French = french;
				int code = global::Cli.Run(args);
				return (code, o.ToString(), e.ToString());
			}
			finally
			{
				Console.SetOut(oldOut);
				Console.SetError(oldErr);
				Localization.French = oldFrench;
			}
		}
	}

	public static (int code, string output, string error) RunTerra(params string[] args)
	{
		return RunTerra(false, args);
	}

	/// <summary>An ESRI ASCII grid of <paramref name="n"/> x <paramref name="n"/> nodes with a gentle hill; <paramref name="fill"/> (if any) is written into the block rows 10..14, columns 10..14.</summary>
	public static string WriteAsc(string path, int n, double x0, double y0, double cell, string nodataHeader, string fill)
	{
		var sb = new StringBuilder();
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
		sb.Append("yllcorner ").Append(y0.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
		sb.Append("cellsize ").Append(cell.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
		if (nodataHeader != null)
		{
			sb.Append("NODATA_value ").Append(nodataHeader).Append('\n');
		}
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++)
			{
				double z = 100 + 8 * Math.Exp(-((c - n / 2.0) * (c - n / 2.0) + (r - n / 2.0) * (r - n / 2.0)) / (n * 2.0));
				string text = (fill != null && r >= 10 && r < 15 && c >= 10 && c < 15) ? fill : z.ToString("0.###", CultureInfo.InvariantCulture);
				sb.Append(text).Append(c == n - 1 ? "\n" : " ");
			}
		}
		File.WriteAllText(path, sb.ToString());
		return path;
	}

	/// <summary>A job on one grid file in UTM 31 N covering its middle part.</summary>
	public static string WriteJob(string path, string dem, int n, double x0, double y0, double cell, NodataPolicy policy = NodataPolicy.Void)
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = dem });
		job.Place.Crs = "EPSG:32631";
		job.Aoi = Aoi.Rect(x0 + 2 * cell, y0 + 2 * cell, x0 + (n - 2) * cell, y0 + (n - 2) * cell);
		job.Surface.Nodata = policy;
		job.AcknowledgeAllWarnings = true;
		File.WriteAllText(path, job.ToJson());
		return path;
	}
}
