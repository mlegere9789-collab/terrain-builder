using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Pipeline;

public static class RoundTripTable
{
	private static string G(double v)
	{
		if (!double.IsNaN(v))
		{
			if (!double.IsInfinity(v))
			{
				return v.ToString("G4", CultureInfo.InvariantCulture);
			}
			return "INF";
		}
		return "n/a";
	}

	public static string Verdict(ExportResult r)
	{
		if (r.Reverified)
		{
			RoundTripError roundTrip = r.RoundTrip;
			if ((object)roundTrip == null || !roundTrip.Passed)
			{
				return "FAIL";
			}
			return "PASS";
		}
		return "NOT CHECKED";
	}

	public static string ToText(IEnumerable<ExportResult> results)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(11, 7, stringBuilder2);
		handler.AppendFormatted<string>("format", -22);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("result", -11);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("max vertex dev (m)", -19);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("volume rel diff", -16);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("node dev (m)", -13);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("faces", -9);
		handler.AppendLiteral(" ");
		handler.AppendFormatted<string>("units", -6);
		handler.AppendLiteral(" note");
		stringBuilder3.AppendLine(ref handler);
		foreach (ExportResult result in results)
		{
			RoundTripError roundTrip = result.RoundTrip;
			if (!(roundTrip == null))
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(7, 8, stringBuilder2);
				handler.AppendFormatted<string>(roundTrip.Format, -22);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(Verdict(result), -11);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(G(roundTrip.MaxVertexDeviation) + " /" + G(roundTrip.VertexTolerance), -19);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(G(roundTrip.VolumeRelDiff) + " /" + G(roundTrip.VolumeTolerance), -16);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(G(roundTrip.MaxNodeDeviation) + " /" + G(roundTrip.NodeTolerance), -13);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(roundTrip.ReimportFaces + "/" + roundTrip.Faces, -9);
				handler.AppendLiteral(" ");
				handler.AppendFormatted<string>(roundTrip.UnitsStamped ? "ok" : "BAD", -6);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(roundTrip.Note);
				stringBuilder4.AppendLine(ref handler);
			}
		}
		return stringBuilder.ToString();
	}

	public static string ToJson(IEnumerable<ExportResult> results)
	{
		return JsonSerializer.Serialize(from r in results
			where r.RoundTrip != null
			select new
			{
				Path = r.Path,
				Format = r.Format,
				Passed = r.Passed,
				Reverified = r.Reverified,
				verdict = Verdict(r),
				roundtrip = r.RoundTrip,
				attribution = "IGN - Programme LiDAR HD",
				license = "Licence Ouverte / Etalab 2.0"
			}, new JsonSerializerOptions
		{
			WriteIndented = true,
			NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
		});
	}

	public static string ToHtml(IEnumerable<ExportResult> results)
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Export round trip</title><style>body{font:14px system-ui,sans-serif;max-width:1100px;margin:2em auto}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NOTCHECKED{color:#8a5a00;font-weight:700}</style></head><body><h1>Export round-trip error per format</h1>");
		stringBuilder.Append("<p>Each file was written, read back with an independent reader and compared with the model. Vertex deviation is the largest nearest-vertex distance in metres; volume difference is relative.</p><table><tr><th>Format</th><th>Result</th><th>Vertex deviation (limit)</th><th>Volume rel. diff (limit)</th><th>Node height dev (limit)</th><th>Faces</th><th>Units</th><th>Precision and note</th></tr>");
		foreach (ExportResult item in results.Where((ExportResult r) => r.RoundTrip != null))
		{
			RoundTripError roundTrip = item.RoundTrip;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(101, 15, stringBuilder2);
			handler.AppendLiteral("<tr><td>");
			handler.AppendFormatted(E(roundTrip.Format));
			handler.AppendLiteral("</td><td class=\"");
			handler.AppendFormatted(Verdict(item).Replace(" ", ""));
			handler.AppendLiteral("\">");
			handler.AppendFormatted(Verdict(item));
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(G(roundTrip.MaxVertexDeviation));
			handler.AppendLiteral(" (");
			handler.AppendFormatted(G(roundTrip.VertexTolerance));
			handler.AppendLiteral(")</td><td>");
			handler.AppendFormatted(G(roundTrip.VolumeRelDiff));
			handler.AppendLiteral(" (");
			handler.AppendFormatted(G(roundTrip.VolumeTolerance));
			handler.AppendLiteral(")</td><td>");
			handler.AppendFormatted(G(roundTrip.MaxNodeDeviation));
			handler.AppendLiteral(" (");
			handler.AppendFormatted(G(roundTrip.NodeTolerance));
			handler.AppendLiteral(")</td><td>");
			handler.AppendFormatted(roundTrip.ReimportFaces);
			handler.AppendLiteral("/");
			handler.AppendFormatted(roundTrip.Faces);
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(roundTrip.UnitsStamped ? "ok: " : "BAD: ");
			handler.AppendFormatted(E(roundTrip.UnitsDetail));
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(E(roundTrip.Precision));
			handler.AppendLiteral(" ");
			handler.AppendFormatted(E(roundTrip.Note));
			handler.AppendLiteral("</td></tr>");
			stringBuilder2.Append(ref handler);
		}
		return stringBuilder.Append("</table><p>").Append(E(Credit.Line(null))).Append("</p></body></html>")
			.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}

	public static PdfDocument ToPdf(IEnumerable<ExportResult> results, string title = "Export round-trip error per format")
	{
		PdfDocument pdfDocument = new PdfDocument(title, "Terrain Builder - export round trip", "Re-import verification of every export");
		pdfDocument.AddHeading(title, 0);
		pdfDocument.AddParagraph(Credit.Line(null));
		pdfDocument.AddParagraph("Each file was written, read back with an independent reader and compared with the model. Vertex deviation is the largest nearest-vertex distance in metres; volume difference is relative; node height deviation is measured against the source nodes.");
		pdfDocument.AddTable(new string[6] { "Format", "Result", "Vertex dev (limit)", "Volume diff (limit)", "Node dev (limit)", "Units" }, results.Where((ExportResult r) => r.RoundTrip != null).Select(delegate(ExportResult r)
		{
			RoundTripError roundTrip = r.RoundTrip;
			return new string[6]
			{
				roundTrip.Format,
				Verdict(r),
				G(roundTrip.MaxVertexDeviation) + " (" + G(roundTrip.VertexTolerance) + ")",
				G(roundTrip.VolumeRelDiff) + " (" + G(roundTrip.VolumeTolerance) + ")",
				G(roundTrip.MaxNodeDeviation) + " (" + G(roundTrip.NodeTolerance) + ")",
				roundTrip.UnitsStamped ? "ok" : "BAD"
			};
		}), new double[6] { 2.2, 0.9, 2.0, 2.0, 2.0, 0.8 }, 1);
		return pdfDocument;
	}
}
