using System.Net;
using System.Text;

namespace Terra.Audit;

public static class AuditReportWriter
{
	public static string ToHtml(AuditReport r)
	{
		StringBuilder stringBuilder = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Terrain audit (pre-flight)</title><style>body{font:14px system-ui;max-width:960px;margin:2em auto}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a}.WARN{color:#b8650b}.BLOCK{color:#b3261e;font-weight:700}.INFO{color:#5b6475}</style></head><body><h1>Pre-flight audit</h1>");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		stringBuilder3.Append($"<p>{(r.Tiles.Count + (r.Clouds?.Count ?? 0))} source files. {((r.HasBlock ? "<b class=BLOCK>BLOCKED</b>: resolve every BLOCK before building." : "No BLOCK items."))} {r.Warnings.Count} warning(s) need acknowledgement.</p><table><tr><th>ID</th><th>Check</th><th>Result</th><th>Evidence</th></tr>");
		foreach (AuditItem item in r.Items)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			stringBuilder4.Append($"<tr><td>{E(item.Id)}</td><td>{E(item.Name)}</td><td class=\"{item.Status}\">{item.Status}</td><td>{E(item.Evidence)}</td></tr>");
		}
		stringBuilder.Append("</table>").Append(PointCloudAudit.HtmlSection(r.Clouds)).Append("<p>Source credit: IGN - Programme LiDAR HD (Licence Ouverte / Etalab 2.0).</p></body></html>");
		return stringBuilder.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}
}
