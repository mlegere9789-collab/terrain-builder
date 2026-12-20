using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;

internal static class CropCommand
{
	public static int Run(string[] a)
	{
		string text = null;
		string text2 = null;
		string text3 = null;
		for (int i = 1; i < a.Length - 1; i++)
		{
			if (a[i] == "--in")
			{
				text = a[i + 1];
			}
			else if (a[i] == "--out")
			{
				text2 = a[i + 1];
			}
			else if (a[i] == "--bbox")
			{
				text3 = a[i + 1];
			}
		}
		if (text == null || text2 == null || text3 == null)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra crop --in <dir> --bbox xmin,ymin,xmax,ymax --out file.tif");
			return 2;
		}
		double[] array = (from s in text3.Split(',')
			select double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
		Job job = new Job();
		IEnumerable<string> enumerable;
		if (!Directory.Exists(text))
		{
			enumerable = new string[1] { text }.AsEnumerable();
		}
		else
		{
			IEnumerable<string> enumerable2 = (from f in Directory.GetFiles(text, "*", SearchOption.AllDirectories)
				where !f.EndsWith(".json")
				select f).OrderBy<string, string>((string f) => f, StringComparer.Ordinal);
			enumerable = enumerable2;
		}
		foreach (string item in enumerable)
		{
			job.Sources.Add(new JobSource
			{
				Path = item
			});
		}
		var (elevationSource, audit, list) = PipelineRunner.Prepare(job);
		try
		{
			if (elevationSource == null)
			{
				// the inputs cannot be read as one elevation grid: say why (the BLOCK items of the audit), never a null-reference
				foreach (AuditItem blocked in audit.Items.Where((AuditItem i) => i.Status == "BLOCK"))
				{
					Console.Error.WriteLine($"{blocked.Id} {blocked.Name}: {blocked.Evidence}");
				}
				Console.Error.WriteLine("terra crop: " + Localization.T("cli.crop.noGrid"));
				return 2;
			}
			GridWindow w = Aoi.Rect(array[0], array[1], array[2], array[3]).NodeWindow(elevationSource.Info);
			GeoTiffWriter.Write(text2, elevationSource, w, pixelIsArea: true, 0, job.Verify.EffectiveAttribution());
			Console.WriteLine(System.FormattableString.Invariant($"{text2}: {w.Cols} x {w.Rows} nodes, X {elevationSource.Info.X(w.Col0):F2}..{elevationSource.Info.X(w.Col0 + w.Cols - 1):F2}, Y {elevationSource.Info.Y(w.Row0 + w.Rows - 1):F2}..{elevationSource.Info.Y(w.Row0):F2}"));
		}
		finally
		{
			foreach (IDisposable item2 in list)
			{
				item2.Dispose();
			}
		}
		return 0;
	}
}
