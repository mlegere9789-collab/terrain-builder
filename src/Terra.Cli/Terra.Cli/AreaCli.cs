using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;

namespace Terra.Cli;

public static class AreaCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly HashSet<string> ValueOptions = new HashSet<string>
	{
		"--rect", "--circle", "--regular", "--saved", "--file", "--crs", "--feature", "--e", "--mode", "--diagonal",
		"--face-budget", "--nodata", "--model-crs"
	};

	private static string Opt(string[] a, string n)
	{
		int num = Array.IndexOf(a, n);
		if (num < 0 || num + 1 >= a.Length)
		{
			return "";
		}
		return a[num + 1];
	}

	private static bool Has(string[] a, string n)
	{
		return Array.IndexOf(a, n) >= 0;
	}

	private static double[] Nums(string s)
	{
		return (from x in s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			select double.Parse(x, Inv)).ToArray();
	}

	public static int Run(string[] a, TextWriter o, TextWriter e)
	{
		string text = ((a.Length > 2) ? a[2] : "");
		List<string> list = new List<string>();
		for (int i = 3; i < a.Length; i++)
		{
			if (a[i].StartsWith("--"))
			{
				if (ValueOptions.Contains(a[i]))
				{
					i++;
				}
			}
			else
			{
				list.Add(a[i]);
			}
		}
		bool flag;
		switch (text)
		{
		case "list":
		case "add":
		case "remove":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag || list.Count < 1)
		{
			e.WriteLine(CliHelp.UsagePrefix + "terra aoi area list <job> | add <job> <name> (--rect | --circle | --regular | --saved | --file) [--e m] [--mode m] [--no-solid] [--replace] | remove <job> <name>");
			return 2;
		}
		string path = list[0];
		Job job = Terra.Pipeline.TerraApi.LoadJob(path);
		try
		{
			if (!(text == "list"))
			{
				if (text == "remove")
				{
					if (list.Count < 2)
					{
						e.WriteLine(CliHelp.UsagePrefix + "terra aoi area remove <job> <name>");
						return 2;
					}
					if (!AreaTools.Remove(job, list[1]))
					{
						e.WriteLine("no additional area named '" + list[1] + "'");
						return 1;
					}
					File.WriteAllText(path, job.ToJson());
					o.WriteLine("removed '" + list[1] + "'");
					return 0;
				}
				if (list.Count < 2)
				{
					e.WriteLine(CliHelp.UsagePrefix + "terra aoi area add <job> <name> (--rect | --circle | --regular | --saved | --file) [--e m] ...");
					return 2;
				}
				string name = list[1];
				Aoi aoi;
				if (Opt(a, "--rect").Length > 0)
				{
					double[] array = Nums(Opt(a, "--rect"));
					aoi = Aoi.Rect(array[0], array[1], array[2], array[3], name);
				}
				else if (Opt(a, "--circle").Length > 0)
				{
					double[] array2 = Nums(Opt(a, "--circle"));
					aoi = Aoi.Circle(array2[0], array2[1], array2[2], name);
				}
				else if (Opt(a, "--regular").Length > 0)
				{
					double[] array3 = Nums(Opt(a, "--regular"));
					aoi = AoiFactory.Regular(array3[0], array3[1], array3[2], (int)array3[3], (array3.Length > 4) ? array3[4] : 0.0, name);
				}
				else if (Opt(a, "--saved").Length > 0)
				{
					aoi = (AoiLibrary.Find(job, Opt(a, "--saved")) ?? throw new TerraException(Messages.E130("no saved area named '" + Opt(a, "--saved") + "'"))).Aoi;
				}
				else
				{
					if (Opt(a, "--file").Length <= 0)
					{
						e.WriteLine("give the shape of the area: --rect, --circle, --regular, --saved or --file");
						return 1;
					}
					AoiImportResult aoiImportResult = AoiImport.Load(Opt(a, "--file"), (Opt(a, "--crs").Length > 0) ? Opt(a, "--crs") : null, AoiModelCrs.Of(Opt(a, "--model-crs"), job));
					aoi = aoiImportResult.Aois[Compat.Clamp(int.Parse((Opt(a, "--feature").Length > 0) ? Opt(a, "--feature") : "0", Inv), 0, aoiImportResult.Aois.Count - 1)];
				}
				string text2 = Opt(a, "--mode").ToLowerInvariant();
				SurfaceMode? surfaceMode;
				switch (text2)
				{
				case "":
					surfaceMode = null;
					break;
				case "exact":
				case "exactgrid":
					surfaceMode = SurfaceMode.ExactGrid;
					break;
				case "adaptive":
				case "adaptivetin":
					surfaceMode = SurfaceMode.AdaptiveTin;
					break;
				case "nurbs":
					surfaceMode = SurfaceMode.NurbsPatches;
					break;
				case "points":
				case "pointcloudtin":
					surfaceMode = SurfaceMode.PointCloudTin;
					break;
				default:
					throw new TerraException(new Msg("E100", Severity.Block, "Unknown surface mode '" + text2 + "'.", "", "Use exact, adaptive, nurbs or points."));
				}
				SurfaceMode? mode = surfaceMode;
				double? maxError = ((Opt(a, "--e").Length > 0) ? new double?(double.Parse(Opt(a, "--e"), Inv)) : null);
				DiagonalRule? diagonal = ((Opt(a, "--diagonal").Length > 0) ? new DiagonalRule?(Enum.Parse<DiagonalRule>(Opt(a, "--diagonal"), ignoreCase: true)) : null);
				NodataPolicy? nodata = ((Opt(a, "--nodata").Length > 0) ? new NodataPolicy?(Enum.Parse<NodataPolicy>(Opt(a, "--nodata"), ignoreCase: true)) : null);
				long? faceBudget = ((Opt(a, "--face-budget").Length > 0) ? new long?(long.Parse(Opt(a, "--face-budget"), Inv)) : null);
				bool? solid = (Has(a, "--no-solid") ? new bool?(false) : (Has(a, "--solid") ? new bool?(true) : null));
				AreaSpec areaSpec = AreaTools.Add(job, name, aoi, maxError, mode, diagonal, faceBudget, nodata, solid, Has(a, "--replace"));
				File.WriteAllText(path, job.ToJson());
				o.WriteLine("added area '" + areaSpec.Name + "': " + AreaTools.Describe(areaSpec.Aoi, areaSpec, job));
				return 0;
			}
			foreach (AreaTools.AreaInfo item in AreaTools.List(job))
			{
				o.WriteLine(item.Name + (item.IsMain ? " (main)" : "") + "\t" + item.Describe);
			}
			if (job.DataOps.Areas.Count == 0)
			{
				o.WriteLine("(no additional areas)");
			}
			return 0;
		}
		catch (TerraException ex)
		{
			e.WriteLine(ex.Msg.ToString());
			return 2;
		}
	}
}
