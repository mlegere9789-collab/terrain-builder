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
		stringBuilder3.AppendLine(Localization.French ? $"{"format",-22} {"résultat",-11} {"écart sommet max (m)",-21} {"écart volume rel.",-18} {"écart nœud (m)",-15} {"faces",-9} {"unités",-7} remarque" : $"{"format",-22} {"result",-11} {"max vertex dev (m)",-19} {"volume rel diff",-16} {"node dev (m)",-13} {"faces",-9} {"units",-6} note");
		foreach (ExportResult result in results)
		{
			RoundTripError roundTrip = result.RoundTrip;
			if (!(roundTrip == null))
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				stringBuilder4.AppendLine($"{roundTrip.Format,-22} {Verdict(result),-11} {G(roundTrip.MaxVertexDeviation) + " /" + G(roundTrip.VertexTolerance),-19} {G(roundTrip.VolumeRelDiff) + " /" + G(roundTrip.VolumeTolerance),-16} {G(roundTrip.MaxNodeDeviation) + " /" + G(roundTrip.NodeTolerance),-13} {roundTrip.ReimportFaces + "/" + roundTrip.Faces,-9} {((roundTrip.UnitsStamped ? "ok" : "BAD")),-6} {roundTrip.Note}");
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
				attribution = "",
				license = ""
			}, new JsonSerializerOptions
		{
			WriteIndented = true,
			NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
		});
	}

	public static string ToHtml(IEnumerable<ExportResult> results)
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html lang=\"" + Bi.T("en", "fr") + "\"><head><meta charset=\"utf-8\"><title>" + Bi.T("Export round trip", "Aller-retour des exports") + "</title><style>body{font:14px system-ui,sans-serif;max-width:1100px;margin:2em auto}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NOTCHECKED{color:#8a5a00;font-weight:700}</style></head><body><h1>Export round-trip error per format</h1>");
		stringBuilder.Append(Bi.T("<p>Each file was written, read back with an independent reader and compared with the model. Vertex deviation is the largest nearest-vertex distance in metres; volume difference is relative.</p><table><tr><th>Format</th><th>Result</th><th>Vertex deviation (limit)</th><th>Volume rel. diff (limit)</th><th>Node height dev (limit)</th><th>Faces</th><th>Units</th><th>Precision and note</th></tr>", "<p>Chaque fichier a été écrit, relu avec un lecteur indépendant et comparé au modèle. L'écart de sommet est la plus grande distance au sommet le plus proche, en mètres ; l'écart de volume est relatif.</p><table><tr><th>Format</th><th>Résultat</th><th>Écart de sommet (limite)</th><th>Écart rel. de volume (limite)</th><th>Écart d'altitude aux nœuds (limite)</th><th>Faces</th><th>Unités</th><th>Précision et remarque</th></tr>"));
		foreach (ExportResult item in results.Where((ExportResult r) => r.RoundTrip != null))
		{
			RoundTripError roundTrip = item.RoundTrip;
			StringBuilder stringBuilder2 = stringBuilder;
			stringBuilder2.Append($"<tr><td>{E(roundTrip.Format)}</td><td class=\"{Verdict(item).Replace(" ", "")}\">{Verdict(item)}</td><td>{G(roundTrip.MaxVertexDeviation)} ({G(roundTrip.VertexTolerance)})</td><td>{G(roundTrip.VolumeRelDiff)} ({G(roundTrip.VolumeTolerance)})</td><td>{G(roundTrip.MaxNodeDeviation)} ({G(roundTrip.NodeTolerance)})</td><td>{roundTrip.ReimportFaces}/{roundTrip.Faces}</td><td>{((roundTrip.UnitsStamped ? "ok: " : "BAD: "))}{E(roundTrip.UnitsDetail)}</td><td>{E(roundTrip.Precision)} {E(roundTrip.Note)}</td></tr>");
		}
		return stringBuilder.Append("</table><p>").Append(E(Credit.Line(null))).Append("</p></body></html>")
			.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}

	public static PdfDocument ToPdf(IEnumerable<ExportResult> results, string? title = null)
	{
		title ??= Bi.T("Export round-trip error per format", "Erreur d'aller-retour de chaque format d'export");
		PdfDocument pdfDocument = new PdfDocument(title, "Terrain Builder - " + Bi.T("export round trip", "aller-retour des exports"), Bi.T("Re-import verification of every export", "Vérification par relecture de chaque export"));
		pdfDocument.AddHeading(title, 0);
		pdfDocument.AddParagraph(Credit.Line(null));
		pdfDocument.AddParagraph(Bi.T("Each file was written, read back with an independent reader and compared with the model. Vertex deviation is the largest nearest-vertex distance in metres; volume difference is relative; node height deviation is measured against the source nodes.", "Chaque fichier a été écrit, relu avec un lecteur indépendant et comparé au modèle. L'écart de sommet est la plus grande distance au sommet le plus proche, en mètres ; l'écart de volume est relatif ; l'écart d'altitude aux nœuds est mesuré par rapport aux nœuds de la source."));
		pdfDocument.AddTable(new string[6] { "Format", Bi.T("Result", "Résultat"), Bi.T("Vertex dev (limit)", "Écart sommet (limite)"), Bi.T("Volume diff (limit)", "Écart volume (limite)"), Bi.T("Node dev (limit)", "Écart nœud (limite)"), Bi.T("Units", "Unités") }, results.Where((ExportResult r) => r.RoundTrip != null).Select(delegate(ExportResult r)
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
