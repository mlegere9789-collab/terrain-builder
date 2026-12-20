using System;
using System.Globalization;
using System.IO;
using System.Text;
using global::Terra.Tests.FixG;

namespace Terra.Tests.FixK;

/// <summary>Shared helpers of the QC-6 fix round (fix agent K): small elevation tiles in any coordinate system, jobs written as text, the terra command run in-process.</summary>
internal static class KTestKit
{
	/// <summary>An ESRI ASCII grid of n x n nodes (a gentle hill) with its south-west corner at (x0, y0), written to dir/name.</summary>
	public static string WriteTile(string dir, string name, double x0, double y0, int n = 60, double cell = 2.0)
	{
		StringBuilder sb = new StringBuilder();
		CultureInfo inv = CultureInfo.InvariantCulture;
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", inv)).Append("\nyllcorner ").Append(y0.ToString("R", inv)).Append("\ncellsize ").Append(cell.ToString("R", inv)).Append("\nNODATA_value -9999\n");
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++)
			{
				double z = 100 + 8 * Math.Exp(-((c - n / 2.0) * (c - n / 2.0) + (r - n / 2.0) * (r - n / 2.0)) / (n * 2.0));
				sb.Append(z.ToString("0.###", inv)).Append(c == n - 1 ? "\n" : " ");
			}
		}
		string path = Path.Combine(dir, name);
		File.WriteAllText(path, sb.ToString());
		return path;
	}

	/// <summary>A job (JSON text) on one tile: the area is the middle of the tile, the coordinate system is the one given.</summary>
	public static string JobText(string tileName, string crs, double x0, double y0, int n = 60, double cell = 2.0, string extra = "")
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		double a = x0 + 5 * cell;
		double b = y0 + 5 * cell;
		double c = x0 + (n - 5) * cell;
		double d = y0 + (n - 5) * cell;
		return "{\"Sources\":[{\"Path\":\"" + tileName + "\"}],\"Place\":{\"Crs\":\"" + crs.Replace("\"", "\\\"") + "\"},\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + a.ToString("R", inv) + ",\"YMin\":" + b.ToString("R", inv) + ",\"XMax\":" + c.ToString("R", inv) + ",\"YMax\":" + d.ToString("R", inv) + "}" + (extra.Length > 0 ? "," + extra : "") + ",\"AcknowledgeAllWarnings\":true}";
	}

	public static string NewFolder(string tag) => CliHarness.NewFolder(tag);

	public static (int Code, string Out, string Err) RunTerra(string dir, params string[] args) => CliHarness.Run(dir, args);

	/// <summary>The folder of the repository (Terrain.sln), for tests that read the shipped documents.</summary>
	public static string Root => global::Terra.Tests.Ux.RepoRoot.Path;

	public static string ReadRepo(string relative) => File.ReadAllText(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)), Encoding.UTF8);
}
