using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using Terra.Core;

namespace Terra.Audit;

public static class AuditSheet
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly Dictionary<string, (string en, string fr)> L = new Dictionary<string, (string, string)>
	{
		["title"] = ("Pre-flight audit sheet", "Fiche d'audit préalable"),
		["project"] = ("Project", "Projet"),
		["job"] = ("Job", "Traitement"),
		["operator"] = ("Operator", "Opérateur"),
		["date"] = ("Date (UTC)", "Date (UTC)"),
		["versions"] = ("Versions", "Versions"),
		["summary"] = ("Summary", "Synthèse"),
		["blocked"] = ("BLOCKED: resolve every BLOCK before building.", "BLOQUÉ : corriger chaque point BLOCK avant de construire."),
		["noblock"] = ("No BLOCK items.", "Aucun point bloquant."),
		["sources"] = ("Source files", "Fichiers sources"),
		["checks"] = ("Checks", "Contrôles"),
		["tile"] = ("Tile", "Dalle"),
		["grid"] = ("Grid (nodes, step)", "Grille (nœuds, pas)"),
		["heights"] = ("Heights min / max / mean (m)", "Altitudes min / max / moyenne (m)"),
		["nodata"] = ("Nodata", "Sans donnée"),
		["sha"] = ("SHA-256", "SHA-256"),
		["id"] = ("ID", "N°"),
		["check"] = ("Check", "Contrôle"),
		["result"] = ("Result", "Résultat"),
		["evidence"] = ("Evidence", "Constat"),
		["ack"] = ("Acknowledged warnings", "Avertissements acquittés"),
		["none"] = ("None.", "Aucun."),
		["sign"] = ("Reviewed by", "Vérifié par"),
		["signature"] = ("Signature and date", "Signature et date"),
		["credit"] = ("Source credit", "Crédit des données"),
		["counts"] = ("{0} source file(s); {1} PASS, {2} WARN, {3} BLOCK, {4} INFO.", "{0} fichier(s) source ; {1} PASS, {2} WARN, {3} BLOCK, {4} INFO.")
	};

	private static string T(AuditSheetInfo i, string key)
	{
		if (!i.Language.StartsWith("fr", StringComparison.OrdinalIgnoreCase))
		{
			return L[key].en;
		}
		return L[key].fr;
	}

	private static string TileHash(TileInfo t)
	{
		if (t.Sha256.Length <= 16)
		{
			return t.Sha256;
		}
		return t.Sha256;
	}

	private static IEnumerable<string[]> TileRows(AuditReport r)
	{
		return r.Tiles.Select((TileInfo t) => new string[5]
		{
			t.Name,
			$"{t.Grid.Cols} x {t.Grid.Rows}, {Math.Abs(t.Grid.Dx).ToString("G", Inv)} m",
			(t.Stats == null) ? "-" : $"{t.Stats.Min.ToString("F2", Inv)} / {t.Stats.Max.ToString("F2", Inv)} / {t.Stats.Mean.ToString("F2", Inv)}",
			(t.Stats == null) ? "-" : (t.Stats.NodataCount.ToString("N0", Inv) + " (" + ((t.Stats.Valid + t.Stats.NodataCount > 0) ? (100.0 * (double)t.Stats.NodataCount / (double)(t.Stats.Valid + t.Stats.NodataCount)) : 0.0).ToString("F2", Inv) + " %)"),
			TileHash(t)
		});
	}

	public static PdfDocument ToPdf(AuditReport r, AuditSheetInfo info)
	{
		PdfDocument pdfDocument = new PdfDocument(T(info, "title"), "Terrain Builder " + info.PluginVersion + " - " + T(info, "title"), info.Attribution + " (" + info.License + ")")
		{
			CreatedUtc = info.CreatedUtc
		};
		pdfDocument.AddHeading(T(info, "title"), 0);
		pdfDocument.AddTable(new string[2] { "", "" }, new string[5][]
		{
			new string[2]
			{
				T(info, "project"),
				info.Project
			},
			new string[2]
			{
				T(info, "job"),
				info.JobId
			},
			new string[2]
			{
				T(info, "operator"),
				info.Operator
			},
			new string[2]
			{
				T(info, "date"),
				info.CreatedUtc.ToString("yyyy-MM-dd HH:mm", Inv)
			},
			new string[2]
			{
				T(info, "versions"),
				"Terrain Builder " + info.PluginVersion + "; Rhino " + info.RhinoVersion
			}
		}, new double[2] { 1.2, 5.0 });
		int num = r.Items.Count((AuditItem i) => i.Status == "PASS");
		int num2 = r.Items.Count((AuditItem i) => i.Status == "WARN");
		int num3 = r.Items.Count((AuditItem i) => i.Status == "BLOCK");
		int num4 = r.Items.Count((AuditItem i) => i.Status == "INFO");
		pdfDocument.AddHeading(T(info, "summary"));
		pdfDocument.AddBadgeLine(r.HasBlock ? "BLOCK" : "PASS", r.HasBlock ? "BLOCK" : "PASS", r.HasBlock ? T(info, "blocked") : T(info, "noblock"));
		pdfDocument.AddParagraph(string.Format(Inv, T(info, "counts"), r.Tiles.Count, num, num2, num3, num4));
		pdfDocument.AddHeading(T(info, "sources"));
		pdfDocument.AddTable(new string[5]
		{
			T(info, "tile"),
			T(info, "grid"),
			T(info, "heights"),
			T(info, "nodata"),
			T(info, "sha")
		}, TileRows(r), new double[5] { 3.6, 1.7, 2.2, 1.5, 3.6 });
		pdfDocument.AddHeading(T(info, "checks"));
		pdfDocument.AddTable(new string[4]
		{
			T(info, "id"),
			T(info, "check"),
			T(info, "result"),
			T(info, "evidence")
		}, r.Items.Select((AuditItem i) => new string[4] { i.Id, i.Name, i.Status, i.Evidence }), new double[4] { 0.7, 2.6, 0.9, 5.0 }, 2);
		pdfDocument.AddHeading(T(info, "ack"));
		if (info.Acknowledged.Count == 0)
		{
			pdfDocument.AddParagraph(T(info, "none"));
		}
		else
		{
			foreach (string item in info.Acknowledged)
			{
				pdfDocument.AddParagraph("- " + item);
			}
		}
		pdfDocument.AddHeading(T(info, "credit"));
		pdfDocument.AddParagraph(info.Attribution + " (" + info.License + ").");
		pdfDocument.AddSpace(24.0);
		pdfDocument.AddParagraph(T(info, "sign") + ": ______________________________    " + T(info, "signature") + ": ______________________________");
		return pdfDocument;
	}

	public static string ToHtml(AuditReport r, AuditSheetInfo info)
	{
		AuditSheetInfo info2 = info;
		StringBuilder sb = new StringBuilder("<!doctype html><html lang=\"" + (info2.Language.StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? "fr" : "en") + "\"><head><meta charset=\"utf-8\"><title>" + E(T(info2, "title")) + "</title><style>body{font:14px system-ui,sans-serif;max-width:980px;margin:2em auto;color:#1a2238}table{border-collapse:collapse;width:100%;margin-bottom:1em}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left;vertical-align:top}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.WARN{color:#b8650b;font-weight:600}.BLOCK{color:#b3261e;font-weight:700}.INFO{color:#5b6475}code{font-size:11px;word-break:break-all}.sig{margin-top:3em}@media print{body{margin:0}}</style></head><body>");
		sb.Append("<h1>").Append(E(T(info2, "title"))).Append("</h1><table>");
		Kv(T(info2, "project"), info2.Project);
		Kv(T(info2, "job"), info2.JobId);
		Kv(T(info2, "operator"), info2.Operator);
		Kv(T(info2, "date"), info2.CreatedUtc.ToString("yyyy-MM-dd HH:mm", Inv));
		Kv(T(info2, "versions"), "Terrain Builder " + info2.PluginVersion + "; Rhino " + info2.RhinoVersion);
		sb.Append("</table><h2>").Append(E(T(info2, "summary"))).Append("</h2><p>")
			.Append(r.HasBlock ? ("<b class=\"BLOCK\">" + E(T(info2, "blocked")) + "</b>") : E(T(info2, "noblock")))
			.Append(' ');
		sb.Append(E(string.Format(Inv, T(info2, "counts"), r.Tiles.Count, r.Items.Count((AuditItem i) => i.Status == "PASS"), r.Items.Count((AuditItem i) => i.Status == "WARN"), r.Items.Count((AuditItem i) => i.Status == "BLOCK"), r.Items.Count((AuditItem i) => i.Status == "INFO")))).Append("</p>");
		sb.Append("<h2>").Append(E(T(info2, "sources"))).Append("</h2><table><tr>")
			.Append(string.Concat(new string[5] { "tile", "grid", "heights", "nodata", "sha" }.Select((string k) => "<th>" + E(T(info2, k)) + "</th>")))
			.Append("</tr>");
		foreach (string[] item in TileRows(r))
		{
			sb.Append("<tr>").Append(string.Concat(item.Select((string c, int i) => (i != 4) ? ("<td>" + E(c) + "</td>") : ("<td><code>" + E(c) + "</code></td>")))).Append("</tr>");
		}
		sb.Append("</table><h2>").Append(E(T(info2, "checks"))).Append("</h2><table><tr>")
			.Append(string.Concat(new string[4] { "id", "check", "result", "evidence" }.Select((string k) => "<th>" + E(T(info2, k)) + "</th>")))
			.Append("</tr>");
		foreach (AuditItem item2 in r.Items)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(54, 5, stringBuilder);
			handler.AppendLiteral("<tr><td>");
			handler.AppendFormatted(E(item2.Id));
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(E(item2.Name));
			handler.AppendLiteral("</td><td class=\"");
			handler.AppendFormatted(item2.Status);
			handler.AppendLiteral("\">");
			handler.AppendFormatted(item2.Status);
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(E(item2.Evidence));
			handler.AppendLiteral("</td></tr>");
			stringBuilder.Append(ref handler);
		}
		sb.Append("</table><h2>").Append(E(T(info2, "ack"))).Append("</h2>");
		if (info2.Acknowledged.Count == 0)
		{
			sb.Append("<p>").Append(E(T(info2, "none"))).Append("</p>");
		}
		else
		{
			sb.Append("<ul>").Append(string.Concat(info2.Acknowledged.Select((string a) => "<li>" + E(a) + "</li>"))).Append("</ul>");
		}
		sb.Append("<p>").Append(E(T(info2, "credit"))).Append(": ")
			.Append(E(info2.Attribution))
			.Append(" (")
			.Append(E(info2.License))
			.Append(").</p>");
		sb.Append("<p class=\"sig\">").Append(E(T(info2, "sign"))).Append(": ______________________ &nbsp; ")
			.Append(E(T(info2, "signature")))
			.Append(": ______________________</p></body></html>");
		return sb.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
		void Kv(string k, string v)
		{
			sb.Append("<tr><td><b>").Append(E(k)).Append("</b></td><td>")
				.Append(E(v))
				.Append("</td></tr>");
		}
	}
}
