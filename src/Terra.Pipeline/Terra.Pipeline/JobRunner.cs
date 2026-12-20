using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Audit;
using Terra.Core;
using Terra.Verify;

namespace Terra.Pipeline;

public static class JobRunner
{
	public const int Ok = 0;

	public const int Unexpected = 1;

	public const int Blocked = 2;

	public const int NotImplemented = 3;

	public const int NotVerified = 4;

	public static JobRunSummary Audit(Job job, string name = "job")
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job);
			AuditReport item = tuple.audit;
			foreach (IDisposable item2 in tuple.handles)
			{
				item2.Dispose();
			}
			List<AuditItemSummary> audit = item.Items.Select((AuditItem i) => new AuditItemSummary(i.Id, i.Name, i.Status, i.Evidence)).ToList();
			return new JobRunSummary(name, "audit", item.HasBlock ? 2 : 0, item.HasBlock ? "BLOCKED" : ((item.Warnings.Count > 0) ? "WARNINGS" : "OK"), stopwatch.Elapsed.TotalSeconds, "", Verified: false, null, Array.Empty<PartSummary>(), Array.Empty<ExportSummary>(), audit, item.Messages.Select((Msg m) => m.ToString()).ToList(), null, null, null);
		}
		catch (Exception ex)
		{
			return Failure(name, "audit", ex, stopwatch.Elapsed.TotalSeconds, null);
		}
	}

	public static JobRunSummary Build(Job job, string name, string? outDir, IEnumerable<string>? exports, string? expectedHash = null, Progress? progress = null, string operation = "build", StringBuilder? log = null)
	{
		StringBuilder log2 = log;
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			JobValidator.Check(job);
			if (outDir != null)
			{
				Directory.CreateDirectory(outDir);
			}
			List<PartSummary> parts = new List<PartSummary>();
			List<ExportSummary> list = new List<ExportSummary>();
			List<string> list2 = new List<string>();
			string hash;
			bool verified;
			if (job.DataOps.Areas.Count > 0)
			{
				using MultiAreaResult multiAreaResult = MultiArea.Run(job, progress);
				foreach (AreaResult area in multiAreaResult.Areas)
				{
					Collect(area.Name, area.Result, outDir, exports, parts, list, list2, Log);
				}
				list2.AddRange(multiAreaResult.Seams.Select((AreaSeamReport s) => s.Describe()));
				foreach (AreaSeamReport seam in multiAreaResult.Seams)
				{
					Log("seam: " + seam.Describe());
				}
				hash = multiAreaResult.Hash;
				verified = multiAreaResult.Verified;
			}
			else
			{
				using PipelineResult pipelineResult = PipelineRunner.Run(job, progress);
				Collect("", pipelineResult, outDir, exports, parts, list, list2, Log);
				hash = pipelineResult.Hash;
				verified = pipelineResult.Verified;
			}
			bool? flag = ((expectedHash == null) ? null : new bool?(string.Equals(expectedHash.Trim(), hash, StringComparison.OrdinalIgnoreCase)));
			int exitCode = ((!verified) ? 4 : (list.Any((ExportSummary e) => !e.Passed) ? 4 : ((flag == false) ? 4 : 0)));
			string status = ((!verified) ? "NOT VERIFIED" : ((flag == false) ? "HASH MISMATCH" : (list.Any((ExportSummary e) => !e.Passed) ? "EXPORT CHECK FAILED" : "VERIFIED")));
			return new JobRunSummary(name, operation, exitCode, status, stopwatch.Elapsed.TotalSeconds, hash, verified, flag, parts, list, Array.Empty<AuditItemSummary>(), list2, null, null, outDir);
		}
		catch (Exception ex)
		{
			return Failure(name, operation, ex, stopwatch.Elapsed.TotalSeconds, outDir);
		}
		void Log(string s)
		{
			log2?.AppendLine(s);
		}
	}

	private static void Collect(string area, PipelineResult res, string? outDir, IEnumerable<string>? exports, List<PartSummary> parts, List<ExportSummary> exs, List<string> msgs, Action<string> log)
	{
		string area2 = area;
		foreach (string line in res.Log.Lines)
		{
			log(((area2.Length > 0) ? (area2 + ": ") : "") + line);
		}
		msgs.AddRange(res.Messages.Select((Msg m) => ((area2.Length > 0) ? ("[" + area2 + "] ") : "") + m));
		foreach (ModelPart part in res.Parts)
		{
			VerificationReport verification = part.Verification;
			parts.Add(new PartSummary(area2, part.Name, part.LayerName, verification?.Verified ?? false, verification?.StatusBadge ?? "UNVERIFIED", part.Surface.VertexCount, part.Triangles.Length / 3, verification?.Nodes.MaxAbs ?? 0.0, verification?.GeometryHash ?? "", part.DataOps?.Stamps.ToList() ?? new List<string>(), verification?.Guarantees.Select((Guarantee g) => new GuaranteeSummary(g.Id, g.Name, g.Status, g.Detail)).ToList() ?? new List<GuaranteeSummary>(), part.DataOps?.FilledNodeCount ?? 0, part.DataOps?.WaterNodeCount ?? 0));
			log($"{part.LayerName}: {verification?.StatusBadge} vertices {part.Surface.VertexCount} faces {part.Triangles.Length / 3} max|dz| {verification?.Nodes.MaxAbs:G6} hash {verification?.GeometryHash}");
			if (outDir == null)
			{
				continue;
			}
			if (verification != null)
			{
				File.WriteAllText(Path.Combine(outDir, part.Name + ".report.html"), ReportWriter.ToHtml(verification, res.Job.Verify.EffectiveAttribution(), res.Log.Lines, null, res.Datum, res.Capture));
			}
			foreach (string item in exports ?? Array.Empty<string>())
			{
				string text;
				if ((item == "stla" || item == "stl") ? true : false)
				{
					text = "stl";
				}
				else
				{
					bool flag = ((item == "mask" || item == "watermask") ? true : false);
					text = (flag ? (item + ".tif") : ((item == "geotiff") ? "tif" : item));
				}
				string text2 = text;
				ExportResult exportResult = ExportService.Export(res, part, Path.Combine(outDir, part.Name + "." + text2), item);
				exs.Add(new ExportSummary(part.Name, exportResult.Format, exportResult.Path, exportResult.ReimportMaxDiff, exportResult.Tolerance, exportResult.Passed));
				log(System.FormattableString.Invariant($"export {exportResult.Format}: re-import max diff {exportResult.ReimportMaxDiff:G6} m (tol {exportResult.Tolerance:G6}) {(exportResult.Passed ? "PASS" : "FAIL")}"));
			}
		}
	}

	public static JobRunSummary Failure(string name, string op, Exception ex, double seconds, string? outDir)
	{
		string text = null;
		int num;
		string error;
		if (!(ex is TerraException ex2))
		{
			if (!(ex is OperationCanceledException))
			{
				if (!(ex is NotSupportedException ex3))
				{
					if (ex is JsonException ex4)
					{
						num = 2;
						text = "E100";
						error = "The job file is not valid: " + ex4.Message;
					}
					else
					{
						num = 1;
						text = ex.GetType().Name;
						error = ex.Message;
					}
				}
				else
				{
					num = 3;
					text = "NOTIMPL";
					error = "Not implemented in this build: " + ex3.Message;
				}
			}
			else
			{
				num = 1;
				text = "CANCELLED";
				error = "The run was cancelled.";
			}
		}
		else
		{
			num = 2;
			text = ex2.Msg.Code;
			error = ex2.Msg.ToString();
		}
		return new JobRunSummary(name, op, num, (num == 2) ? "BLOCKED" : "FAILED", seconds, "", Verified: false, null, Array.Empty<PartSummary>(), Array.Empty<ExportSummary>(), Array.Empty<AuditItemSummary>(), Array.Empty<string>(), text, error, outDir);
	}
}
