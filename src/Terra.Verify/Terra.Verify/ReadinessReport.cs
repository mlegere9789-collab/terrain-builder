using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace Terra.Verify;

public sealed class ReadinessReport
{
	public MachineProfile Profile { get; init; }

	public double UnitsToMm { get; init; }

	public IReadOnlyList<ReadinessFinding> Findings { get; init; } = Array.Empty<ReadinessFinding>();


	public (double x, double y, double z) SizeMm { get; init; }

	public (int cols, int rows)? SuggestedSplit { get; init; }

	public bool Ready => Findings.All((ReadinessFinding f) => f.Status != "FAIL");

	public string Verdict
	{
		get
		{
			if (!Findings.Any((ReadinessFinding f) => f.Status == "FAIL"))
			{
				if (!Findings.Any((ReadinessFinding f) => f.Status == "WARN"))
				{
					return "READY";
				}
				return "READY WITH WARNINGS";
			}
			return "NOT READY";
		}
	}

	public ReadinessFinding Get(string id)
	{
		string id2 = id;
		return Findings.Single((ReadinessFinding f) => f.Id == id2);
	}

	public string ToText()
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(20, 2, stringBuilder2);
		handler.AppendLiteral("Machine check for ");
		handler.AppendFormatted(Profile.Name);
		handler.AppendLiteral(": ");
		handler.AppendFormatted(Verdict);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(45, 6, stringBuilder2);
		handler.AppendLiteral("Model size ");
		handler.AppendFormatted(SizeMm.x, "F1");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(SizeMm.y, "F1");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(SizeMm.z, "F1");
		handler.AppendLiteral(" mm; build volume ");
		handler.AppendFormatted(Profile.BuildX, "F0");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(Profile.BuildY, "F0");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(Profile.BuildZ, "F0");
		handler.AppendLiteral(" mm.");
		stringBuilder4.AppendLine(ref handler);
		foreach (ReadinessFinding finding in Findings)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(5, 3, stringBuilder2);
			handler.AppendLiteral("[");
			handler.AppendFormatted(finding.Status);
			handler.AppendLiteral("] ");
			handler.AppendFormatted(finding.Title);
			handler.AppendLiteral(": ");
			handler.AppendFormatted(finding.Detail);
			stringBuilder5.AppendLine(ref handler);
			if (finding.Suggestion.Length > 0 && finding.Status != "OK")
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder2);
				handler.AppendLiteral("        Suggestion: ");
				handler.AppendFormatted(finding.Suggestion);
				stringBuilder6.AppendLine(ref handler);
			}
		}
		return stringBuilder.ToString();
	}

	public string ToHtml()
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Machine check</title><style>body{font:14px system-ui,sans-serif;max-width:860px;margin:2em auto}.FAIL{color:#b3261e;font-weight:700}.WARN{color:#8a5a00;font-weight:600}.OK{color:#1b7f3a}.INFO{color:#555}td,th{border:1px solid #ccd;padding:4px 8px;text-align:left}table{border-collapse:collapse}</style></head><body>");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(142, 5, stringBuilder2);
		handler.AppendLiteral("<h1>Machine check: ");
		handler.AppendFormatted(E(Profile.Name));
		handler.AppendLiteral("</h1><p><b>");
		handler.AppendFormatted(E(Verdict));
		handler.AppendLiteral("</b>. Model ");
		handler.AppendFormatted(SizeMm.x, "F1");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(SizeMm.y, "F1");
		handler.AppendLiteral(" x ");
		handler.AppendFormatted(SizeMm.z, "F1");
		handler.AppendLiteral(" mm.</p><table><tr><th>Check</th><th>Result</th><th>What it means</th><th>Suggestion</th></tr>");
		stringBuilder3.Append(ref handler);
		foreach (ReadinessFinding finding in Findings)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(54, 5, stringBuilder2);
			handler.AppendLiteral("<tr><td>");
			handler.AppendFormatted(E(finding.Title));
			handler.AppendLiteral("</td><td class=\"");
			handler.AppendFormatted(finding.Status);
			handler.AppendLiteral("\">");
			handler.AppendFormatted(finding.Status);
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(E(finding.Detail));
			handler.AppendLiteral("</td><td>");
			handler.AppendFormatted(E((finding.Status == "OK") ? "" : finding.Suggestion));
			handler.AppendLiteral("</td></tr>");
			stringBuilder4.Append(ref handler);
		}
		return stringBuilder.Append("</table></body></html>").ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}
}
