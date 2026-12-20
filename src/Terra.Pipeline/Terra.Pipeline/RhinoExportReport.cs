using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Pipeline;

public static class RhinoExportReport
{
	public const string Css = "body{font:14px system-ui,sans-serif;max-width:900px;margin:2em auto;color:#1a2238}h1{font-size:22px}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NA,.INFO{color:#5b6475}";

	private static string E(string s)
	{
		return WebUtility.HtmlEncode(s ?? "");
	}

	public static DatumContext DatumOf(Job job, ModelTransform transform)
	{
		JobSource jobSource = job.Sources.FirstOrDefault();
		string horizontal = ((jobSource != null) ? jobSource.Crs : "");
		// IGN69 only with the grid that comes with Terra; with a grid file the person gave, the height system the source states
		bool ownGrid = job.Height.Grid.Length > 0 && File.Exists(job.Height.Grid);
		string vertical = ((job.Height.Mode == HeightMode.Ign69ToEllipsoidal && !ownGrid) ? "EPSG:5720" : ((jobSource != null) ? jobSource.Vertical : ""));
		return new DatumContext(horizontal, vertical, job.Height.Mode, job.Height.Offset);
	}

	public static RhinoExportReportFiles Write(string exportPath, string jobJson, ModelTransform transform, IReadOnlyList<RhinoExportPart> parts, string format, string exporter, bool reverified, string verdict, string detail, DatumContext? datum = null)
	{
		Job job = Job.FromJson(jobJson);
		string text = exportPath + ".provenance.json";
		string text2 = exportPath + ".report.html";
		File.WriteAllText(text, ProvenanceJson(job, transform, parts, format, exporter, reverified, verdict, detail, datum), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.WriteAllText(text2, ToHtml(job, transform, parts, format, exporter, reverified, verdict, detail, datum, Path.GetFileName(exportPath)), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return new RhinoExportReportFiles(text, text2);
	}

	public static string ProvenanceJson(Job job, ModelTransform transform, IReadOnlyList<RhinoExportPart> parts, string format, string exporter, bool reverified, string verdict, string detail, DatumContext? datum = null)
	{
		DatumContext datumContext = datum ?? DatumOf(job, transform);
		Dictionary<string, string> portable = ProvenancePaths.MapFor(job, null);
		bool reimport_passed = verdict.StartsWith("PASS", StringComparison.Ordinal) || !reverified;
		return JsonSerializer.Serialize(new
		{
			plugin = job.Plugin,
			attribution = job.Verify.EffectiveAttribution(),
			license = Credit.LicenceOf(job.Verify.EffectiveAttribution()),
			format = format,
			exporter = exporter,
			reverified = reverified,
			verdict = verdict,
			detail = detail,
			reimport_performed = reverified,
			reimport_passed = reimport_passed,
			transform = transform,
			parts = parts.Select((RhinoExportPart p) => new
			{
				part = p.Name,
				hash = p.Hash,
				status = p.Status
			}).ToList(),
			sources = job.Sources.Select((JobSource s) => new
			{
				path = ProvenancePaths.Of(s.Path, portable),
				sha256 = s.Sha256
			}).ToList(),
			georeferencing = new
			{
				horizontal = datumContext.Horizontal,
				vertical = datumContext.Vertical,
				z_offset_m = transform.ZOffset,
				origin = "(" + transform.OriginX.ToString("R", CultureInfo.InvariantCulture) + ", " + transform.OriginY.ToString("R", CultureInfo.InvariantCulture) + ")",
				datum_notes_en = DatumNotes.Text("en", datumContext),
				datum_notes_fr = DatumNotes.Text("fr", datumContext)
			},
			job = ProvenancePaths.PortableJob(job, portable)
		}, new JsonSerializerOptions
		{
			WriteIndented = true,
			NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
		});
	}

	private static string Cls(string status)
	{
		string text = status.ToUpperInvariant();
		if (!text.StartsWith("VERIFIED") && !text.StartsWith("PASS"))
		{
			if (!text.StartsWith("UNVERIFIED") && !text.StartsWith("FAIL") && !text.StartsWith("CHECK"))
			{
				return "INFO";
			}
			return "FAIL";
		}
		return "PASS";
	}

	public static string ToHtml(Job job, ModelTransform transform, IReadOnlyList<RhinoExportPart> parts, string format, string exporter, bool reverified, string verdict, string detail, DatumContext? datum = null, string? fileName = null)
	{
		DatumContext datumContext = datum ?? DatumOf(job, transform);
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string s = "Terrain export report" + (string.IsNullOrEmpty(fileName) ? "" : (" (" + fileName + ")"));
		StringBuilder sb = new StringBuilder();
		sb.Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>").Append(E(s)).Append("</title><style>")
			.Append("body{font:14px system-ui,sans-serif;max-width:900px;margin:2em auto;color:#1a2238}h1{font-size:22px}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NA,.INFO{color:#5b6475}")
			.Append("</style></head><body>");
		sb.Append("<h1>").Append(E(s)).Append("</h1>");
		sb.Append("<p><b>Re-import: <span class=\"").Append(Cls(verdict)).Append("\">")
			.Append(E(verdict))
			.Append("</span></b> &middot; format ")
			.Append(E(format))
			.Append(" &middot; written by ")
			.Append(E(exporter))
			.Append("</p>");
		if (detail.Length > 0)
		{
			sb.Append("<p>").Append(E(detail)).Append("</p>");
		}
		if (!reverified)
		{
			sb.Append("<p>This format was not imported again and measured; the geometry hashes below are those of the model in the document when it was exported.</p>");
		}
		sb.Append("<p>This file was written by ").Append(E(exporter)).Append(" from a model built by the plug-in. The model reproduces the supplied elevation data under the stated rules and cannot be more accurate than the source.</p>");
		sb.Append("<table><tr><th>Part</th><th>Geometry hash (SHA-256)</th><th>Status</th></tr>");
		foreach (RhinoExportPart part in parts)
		{
			sb.Append("<tr><td>").Append(E(part.Name)).Append("</td><td><code>")
				.Append(E(part.Hash))
				.Append("</code></td><td class=\"")
				.Append(Cls(part.Status))
				.Append("\">")
				.Append(E(part.Status))
				.Append("</td></tr>");
		}
		sb.Append("</table>");
		sb.Append("<h2>Model placement</h2><table><tr><th>Item</th><th>Value</th></tr>");
		Row("Origin X, Y (source system)", transform.OriginX.ToString("R", invariantCulture) + ", " + transform.OriginY.ToString("R", invariantCulture));
		Row("Vertical offset (m)", transform.ZOffset.ToString("R", invariantCulture));
		Row("Vertical exaggeration", transform.Exaggeration.ToString("R", invariantCulture));
		Row("Rotation (degrees)", transform.RotationDeg.ToString("R", invariantCulture));
		Row("Scale", transform.Scale.ToString("R", invariantCulture));
		Row("Horizontal / vertical system", datumContext.Horizontal + " / " + datumContext.Vertical);
		sb.Append("</table>");
		if (job.Sources.Count > 0)
		{
			sb.Append("<h2>Sources</h2><table><tr><th>File</th><th>SHA-256</th></tr>");
			foreach (JobSource source in job.Sources)
			{
				sb.Append("<tr><td>").Append(E(Path.GetFileName(source.Path))).Append("</td><td><code>")
					.Append(E(source.Sha256))
					.Append("</code></td></tr>");
			}
			sb.Append("</table>");
		}
		sb.Append(DatumNotes.HtmlBilingual(datumContext));
		sb.Append("<p>Source credit: ").Append(E(string.IsNullOrWhiteSpace(job.Verify.EffectiveAttribution()) ? Credit.NotRecordedText : job.Verify.EffectiveAttribution())).Append(". ")
			.Append(Credit.LicenceOf(job.Verify.EffectiveAttribution()))
			.Append(".</p></body></html>");
		return sb.ToString();
		void Row(string k, string v)
		{
			sb.Append("<tr><td>").Append(E(k)).Append("</td><td>")
				.Append(E(v))
				.Append("</td></tr>");
		}
	}
}
