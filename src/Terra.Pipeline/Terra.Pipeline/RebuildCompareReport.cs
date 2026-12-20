using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record RebuildCompareReport(string Verdict, bool Same, IReadOnlyList<PartCompare> Parts, IReadOnlyList<string> SourceChanges, string JobSha256, string Machine, string Plugin, double Seconds, string Reference)
{
	public string Attribution => Credit.Line(null);

	public string ToText()
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder2);
		handler.AppendLiteral("Rebuild and compare (AC-8): ");
		handler.AppendFormatted(Verdict);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine(Credit.Line(null));
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder2);
		handler.AppendLiteral("Reference: ");
		handler.AppendFormatted(Reference);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(37, 4, stringBuilder2);
		handler.AppendLiteral("Machine: ");
		handler.AppendFormatted(Machine);
		handler.AppendLiteral("; plug-in ");
		handler.AppendFormatted(Plugin);
		handler.AppendLiteral("; job SHA-256 ");
		handler.AppendFormatted(JobSha256);
		handler.AppendLiteral("; ");
		handler.AppendFormatted(Seconds.ToString("F1", CultureInfo.InvariantCulture));
		handler.AppendLiteral(" s");
		stringBuilder5.AppendLine(ref handler);
		foreach (string sourceChange in SourceChanges)
		{
			stringBuilder.AppendLine("SOURCE CHANGED: " + sourceChange);
		}
		foreach (PartCompare part in Parts)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(23, 5, stringBuilder2);
			handler.AppendLiteral("  ");
			handler.AppendFormatted<string>(part.Part, -14);
			handler.AppendLiteral(" ");
			handler.AppendFormatted<string>(part.Status, -10);
			handler.AppendLiteral(" rebuilt ");
			handler.AppendFormatted(part.RebuiltHash);
			handler.AppendLiteral("  stored ");
			handler.AppendFormatted(part.StoredHash ?? "-");
			handler.AppendLiteral("  ");
			handler.AppendFormatted(part.Detail);
			stringBuilder6.AppendLine(ref handler);
		}
		stringBuilder.AppendLine(Same ? "The rebuilt geometry is identical to the stored geometry on this machine. This checks AC-8 here; it does not prove the same result on other machines (cross-machine runs belong to the release-gate tests)." : "The rebuilt geometry is NOT identical to the stored geometry. See the detail per part; nothing is marked reproducible.");
		return stringBuilder.ToString();
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}

	public string ToHtml()
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Rebuild and compare</title><style>body{font:14px system-ui,sans-serif;max-width:960px;margin:2em auto;color:#1a2238}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left;word-break:break-all}th{background:#1a2238;color:#fff}.SAME{color:#1b7f3a;font-weight:600}.DIFFERENT,.CHANGED{color:#b3261e;font-weight:700}.SELF{color:#5b6475}code{font-size:12px}</style></head><body>");
		stringBuilder.Append("<h1>Rebuild and compare (AC-8)</h1><p><b class=\"").Append(Same ? "SAME" : "DIFFERENT").Append("\">")
			.Append(E(Verdict))
			.Append("</b></p>");
		stringBuilder.Append("<p>Reference: ").Append(E(Reference)).Append("<br>Machine: ")
			.Append(E(Machine))
			.Append("; plug-in ")
			.Append(E(Plugin))
			.Append("<br>Job SHA-256: <code>")
			.Append(JobSha256)
			.Append("</code></p>");
		foreach (string sourceChange in SourceChanges)
		{
			stringBuilder.Append("<p class=\"CHANGED\">Source changed: ").Append(E(sourceChange)).Append("</p>");
		}
		stringBuilder.Append("<table><tr><th>Part</th><th>Status</th><th>Rebuilt hash</th><th>Stored hash</th><th>Canonical hash (rebuilt)</th><th>Detail</th></tr>");
		foreach (PartCompare part in Parts)
		{
			stringBuilder.Append("<tr><td>").Append(E(part.Part)).Append("</td><td class=\"")
				.Append(part.Status)
				.Append("\">")
				.Append(part.Status)
				.Append("</td><td><code>")
				.Append(part.RebuiltHash)
				.Append("</code></td><td><code>")
				.Append(E(part.StoredHash ?? "-"))
				.Append("</code></td><td><code>")
				.Append(part.RebuiltCanonical)
				.Append("</code></td><td>")
				.Append(E(part.Detail))
				.Append("</td></tr>");
		}
		stringBuilder.Append("</table><p>").Append(E(Same ? "Identical geometry on this machine. Other machines are covered by the release-gate tests." : "Not identical.")).Append("</p><p>Canonical hash: ")
			.Append(E("SHA-256 over: ASCII tag 'TERRA-GEOM-CANON-1\\n', int64 vertex count, int64 triangle count, vertices (used only, identical coordinates welded, sorted by x then y then z; each coordinate as an IEEE-754 binary64 little-endian value with -0 folded to +0), triangles (int32 little-endian vertex numbers in the sorted vertex order, each triangle rotated to start at its smallest number keeping orientation, triangles sorted lexicographically)."))
			.Append("</p><p>")
			.Append(E(Credit.Line(null)))
			.Append("</p></body></html>");
		return stringBuilder.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}

	public PdfDocument ToPdf()
	{
		PdfDocument pdfDocument = new PdfDocument("Rebuild and compare (AC-8)", "Terrain Builder - rebuild and compare", "Geometry hash comparison on the current machine");
		pdfDocument.AddHeading("Rebuild and compare (AC-8)", 0);
		pdfDocument.AddBadgeLine("Verdict", Same ? "PASS" : "FAIL", Verdict);
		pdfDocument.AddParagraph("Reference: " + Reference);
		pdfDocument.AddParagraph("Machine: " + Machine + "; plug-in " + Plugin);
		pdfDocument.AddParagraph(Credit.Line(null));
		pdfDocument.AddParagraph("Job SHA-256: " + JobSha256);
		pdfDocument.AddTable(new string[4] { "Part", "Status", "Rebuilt hash", "Stored hash" }, Parts.Select((PartCompare p) => new string[4]
		{
			p.Part,
			p.Status,
			p.RebuiltHash,
			p.StoredHash ?? "-"
		}), new double[4] { 1.2, 1.0, 4.0, 4.0 });
		return pdfDocument;
	}
}
