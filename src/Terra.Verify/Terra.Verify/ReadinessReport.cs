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
		stringBuilder3.AppendLine($"Machine check for {Profile.Name}: {Verdict}");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		stringBuilder4.AppendLine(System.FormattableString.Invariant($"Model size {SizeMm.x:F1} x {SizeMm.y:F1} x {SizeMm.z:F1} mm; build volume {Profile.BuildX:F0} x {Profile.BuildY:F0} x {Profile.BuildZ:F0} mm."));
		foreach (ReadinessFinding finding in Findings)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			stringBuilder5.AppendLine($"[{finding.Status}] {finding.Title}: {finding.Detail}");
			if (finding.Suggestion.Length > 0 && finding.Status != "OK")
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				stringBuilder6.AppendLine($"        Suggestion: {finding.Suggestion}");
			}
		}
		return stringBuilder.ToString();
	}

	public string ToHtml()
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Machine check</title><style>body{font:14px system-ui,sans-serif;max-width:860px;margin:2em auto}.FAIL{color:#b3261e;font-weight:700}.WARN{color:#8a5a00;font-weight:600}.OK{color:#1b7f3a}.INFO{color:#555}td,th{border:1px solid #ccd;padding:4px 8px;text-align:left}table{border-collapse:collapse}</style></head><body>");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		stringBuilder3.Append(System.FormattableString.Invariant($"<h1>Machine check: {E(Profile.Name)}</h1><p><b>{E(Verdict)}</b>. Model {SizeMm.x:F1} x {SizeMm.y:F1} x {SizeMm.z:F1} mm.</p><table><tr><th>Check</th><th>Result</th><th>What it means</th><th>Suggestion</th></tr>"));
		foreach (ReadinessFinding finding in Findings)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			stringBuilder4.Append($"<tr><td>{E(finding.Title)}</td><td class=\"{finding.Status}\">{finding.Status}</td><td>{E(finding.Detail)}</td><td>{((E((finding.Status == "OK") ? "" : finding.Suggestion)))}</td></tr>");
		}
		return stringBuilder.Append("</table></body></html>").ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}
}
