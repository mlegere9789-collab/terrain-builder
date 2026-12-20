using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Audit;
using Terra.Core;
using Terra.Verify;

namespace Terra.Pipeline;

public static class TerraApi
{
	public static string Version => typeof(TerraApi).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

	public static Job NewJob()
	{
		return new Job();
	}

	/// <summary>The notice of the last file or request read by <see cref="LoadJob"/> / <see cref="JobFromJson"/> (which online settings it carried and were ignored); null when none.</summary>
	public static Msg? LastLoadNotice { get; private set; }

	/// <summary>Reads a job file. Network switches and endpoints in a file are ignored (see <see cref="JobNetworkFlags"/>).</summary>
	public static Job LoadJob(string path)
	{
		Msg? notice;
		Job job = Job.FromForeignJson(File.ReadAllText(path), out notice);
		LastLoadNotice = notice;
		return job;
	}

	public static void SaveJob(Job job, string path)
	{
		File.WriteAllText(path, job.ToJson());
	}

	public static string JobToJson(Job job)
	{
		return job.ToJson();
	}

	public static Job JobFromJson(string json)
	{
		Msg? notice;
		Job job = Job.FromForeignJson(json, out notice);
		LastLoadNotice = notice;
		return job;
	}

	public static void AddSource(Job job, string pathOrFolderOrZip)
	{
		job.Sources.Add(new JobSource
		{
			Path = pathOrFolderOrZip
		});
	}

	public static void AddPhoto(Job job, string path, bool fitToArea = false)
	{
		job.Images.Add(new JobImage
		{
			Path = path,
			FitToArea = fitToArea
		});
	}

	public static void SetRectangle(Job job, double xmin, double ymin, double xmax, double ymax)
	{
		job.Aoi = Aoi.Rect(xmin, ymin, xmax, ymax);
	}

	public static void SetCircle(Job job, double cx, double cy, double radius)
	{
		job.Aoi = Aoi.Circle(cx, cy, radius);
	}

	public static void SetPolygon(Job job, double[] xy)
	{
		job.Aoi = AoiFactory.FromRing(xy);
	}

	public static string Set(Job job, string assignments)
	{
		string[] assignments2 = Compat.SplitTrimmed(assignments, new char[3] { ';', '\n', '\r' }, removeEmpty: true);
		if (!JobOptions.TryApply(job, assignments2, out string error))
		{
			return error;
		}
		return "";
	}

	public static string Get(Job job, string path)
	{
		return JobOptions.Find(path)?.GetText(job) ?? "";
	}

	public static string[] ListSettings()
	{
		return JobOptions.All.Select((JobOption o) => o.Path).ToArray();
	}

	public static string DescribeSettings(Job job)
	{
		return JobOptions.Describe(job);
	}

	public static string[] Audit(Job job)
	{
		(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job);
		AuditReport item = tuple.audit;
		foreach (IDisposable item2 in tuple.handles)
		{
			item2.Dispose();
		}
		return item.Items.Select((AuditItem i) => $"{i.Id} {i.Status} {i.Name}: {i.Evidence}").ToArray();
	}

	public static BuildSummary Build(Job job, string outDir, string formats = "")
	{
		Directory.CreateDirectory(outDir);
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		string[] array = Compat.SplitTrimmed(formats, ',', removeEmpty: true);
		foreach (string format in array)
		{
			foreach (ModelPart part in pipelineResult.Parts)
			{
				string text = ((pipelineResult.Parts.Count == 1) ? "terrain" : ("terrain_" + part.Name.Replace(' ', '_')));
				string path = Path.Combine(outDir, text + "." + ExtensionFor(format));
				ExportResult exportResult = ExportService.Export(pipelineResult, part, path, format);
				list.Add(exportResult.Path);
				if (!exportResult.Passed)
				{
					list2.Add(System.FormattableString.Invariant($"{exportResult.Path}: re-imported difference {exportResult.ReimportMaxDiff:G6} m exceeds {exportResult.Tolerance:G6} m"));
				}
			}
		}
		string text2 = Path.Combine(outDir, "verification-report.html");
		if (pipelineResult.Parts.Count > 0 && pipelineResult.Parts[0].Verification != null)
		{
			File.WriteAllText(text2, ReportWriter.ToHtml(pipelineResult.Parts[0].Verification, pipelineResult.Job.Verify.EffectiveAttribution(), pipelineResult.Log.Lines, null, null, pipelineResult.Capture));
		}
		return new BuildSummary
		{
			Verified = pipelineResult.Verified,
			Status = ((pipelineResult.Parts.Count <= 0) ? "NO PARTS" : (pipelineResult.Parts[0].Verification?.StatusBadge ?? "UNVERIFIED")),
			Parts = pipelineResult.Parts.Count,
			Faces = ((IEnumerable<ModelPart>)pipelineResult.Parts).Sum((Func<ModelPart, long>)((ModelPart p) => p.Triangles.Length / 3)),
			GeometryHash = pipelineResult.Hash,
			ReportPath = text2,
			Files = list.ToArray(),
			Messages = pipelineResult.Messages.Select((Msg m) => m.ToString()).ToArray(),
			Failed = list2.ToArray()
		};
	}

	public static string ExtensionFor(string format)
	{
		string text = format.ToLowerInvariant();
		if (!(text == "stla"))
		{
			if (text == "geotiff")
			{
				return "tif";
			}
			return format.ToLowerInvariant();
		}
		return "stl";
	}

	public static string SummaryToJson(BuildSummary s)
	{
		return JsonSerializer.Serialize(s, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}
}
