using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.Verify;

public static class ReportWriter
{
	private static string E(string s)
	{
		return WebUtility.HtmlEncode(s);
	}

	public static string ToHtml(VerificationReport r, string attribution, IEnumerable<string>? buildLog = null, string? title = null, DatumContext? datum = null, CaptureCensus? capture = null)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<!doctype html><html lang=\"" + Bi.T("en", "fr") + "\"><head><meta charset=\"utf-8\"><title>").Append(E(title ?? Bi.T("Terrain verification report", "Rapport de vérification du terrain"))).Append("</title>");
		stringBuilder.Append("<style>body{font:14px system-ui,sans-serif;max-width:900px;margin:2em auto;color:#1a2238}h1{font-size:22px}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NA,.INFO{color:#5b6475}</style></head><body>");
		stringBuilder.Append("<h1>").Append(E(title ?? Bi.T("Terrain verification report", "Rapport de vérification du terrain"))).Append("</h1>");
		stringBuilder.Append(Bi.T("<p><b>Status: ", "<p><b>Statut : ")).Append(E(r.StatusBadge)).Append(Bi.T("</b> &middot; mode ", "</b> &middot; mode "))
			.Append(E(r.Mode))
			.Append(" &middot; ")
			.Append(r.StampUtc.ToString("u", CultureInfo.InvariantCulture))
			.Append("</p>");
		stringBuilder.Append(Bi.T("<p>This model reproduces the supplied elevation data under the stated rules. It cannot be more accurate than the source. ", "<p>Ce modèle reproduit les données d'altitude fournies selon les règles indiquées. Il ne peut pas être plus précis que la source. ")).Append(E(SourceAccuracy.Statement(attribution))).Append("</p>");
		stringBuilder.Append(Bi.T("<table><tr><th>ID</th><th>Guarantee</th><th>Result</th><th>Evidence</th></tr>", "<table><tr><th>ID</th><th>Garantie</th><th>Résultat</th><th>Éléments</th></tr>"));
		foreach (Guarantee guarantee in r.Guarantees)
		{
			stringBuilder.Append("<tr><td>").Append(E(guarantee.Id)).Append("</td><td>")
				.Append(E(guarantee.ShownName()))
				.Append("</td><td class=\"")
				.Append(guarantee.Status)
				.Append("\">")
				.Append(guarantee.Status)
				.Append("</td><td>")
				.Append(E(guarantee.Detail))
				.Append("</td></tr>");
		}
		stringBuilder.Append("</table>");
		stringBuilder.Append(Bi.T("<h2>Height differences at source nodes</h2><table><tr><th>Bin (m)</th><th>Nodes</th></tr>", "<h2>Écarts d'altitude aux nœuds de la source</h2><table><tr><th>Classe (m)</th><th>Nœuds</th></tr>"));
		for (int i = 0; i < Verifier.HistogramEdges.Length; i++)
		{
			string s = ((i == 0) ? "= 0" : ((i == Verifier.HistogramEdges.Length - 1) ? System.FormattableString.Invariant($"> {Verifier.HistogramEdges[i - 1]:G}") : System.FormattableString.Invariant($"({Verifier.HistogramEdges[i - 1]:G}, {Verifier.HistogramEdges[i]:G}]")));
			stringBuilder.Append("<tr><td>").Append(E(s)).Append("</td><td>")
				.Append(r.Nodes.Histogram[i].ToString("N0", CultureInfo.InvariantCulture))
				.Append("</td></tr>");
		}
		stringBuilder.Append("</table>");
		stringBuilder.Append(Bi.T("<p>Geometry hash (SHA-256): <code>", "<p>Empreinte de la géométrie (SHA-256) : <code>")).Append(E(r.GeometryHash)).Append("</code></p>");
		foreach (string note in r.Notes)
		{
			stringBuilder.Append("<p>").Append(E(note)).Append("</p>");
		}
		if (r.Tables != null)
		{
			foreach (ReportTable table in r.Tables)
			{
				stringBuilder.Append("<h2>").Append(E(table.Title)).Append("</h2>");
				if (table.Caption.Length > 0)
				{
					stringBuilder.Append("<p>").Append(E(table.Caption)).Append("</p>");
				}
				stringBuilder.Append("<table><tr>");
				foreach (string item in table.Header)
				{
					stringBuilder.Append("<th>").Append(E(item)).Append("</th>");
				}
				stringBuilder.Append("</tr>");
				foreach (IReadOnlyList<string> row in table.Rows)
				{
					stringBuilder.Append("<tr>");
					foreach (string item2 in row)
					{
						stringBuilder.Append("<td>").Append(E(item2)).Append("</td>");
					}
					stringBuilder.Append("</tr>");
				}
				stringBuilder.Append("</table>");
			}
		}
		if (capture != null)
		{
			stringBuilder.Append(Bi.T("<h2>Data capture</h2><p>", "<h2>Acquisition des données</h2><p>")).Append(E(capture.Describe())).Append(" (")
				.Append(capture.Tiles)
				.Append(Bi.T(" tile(s)).</p><p>", " dalle(s)).</p><p>"))
				.Append(E(Messages.W307(capture.AcquisitionFrom, capture.AcquisitionTo).Text))
				.Append("</p>");
		}
		if (buildLog != null)
		{
			stringBuilder.Append(Bi.T("<h2>Build log</h2><pre>", "<h2>Journal de construction</h2><pre>"));
			foreach (string item3 in buildLog)
			{
				stringBuilder.Append(E(item3)).Append('\n');
			}
			stringBuilder.Append("</pre>");
		}
		stringBuilder.Append(DatumNotes.HtmlBilingual(datum));
		stringBuilder.Append(Bi.T("<p>Source credit: ", "<p>Mention des données : ")).Append(E(string.IsNullOrWhiteSpace(attribution) ? Credit.NotRecordedText : attribution)).Append(Credit.LicenceOf(attribution).Length > 0 ? ". " + Credit.LicenceOf(attribution) + "." : ".").Append("</p></body></html>");
		return stringBuilder.ToString();
	}

	public static string ToJson(VerificationReport r)
	{
		return JsonSerializer.Serialize(r, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}
}
