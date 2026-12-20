using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace Terra.Env;

/// <summary>How a paragraph is meant.</summary>
public enum ParaKind
{
	Normal,
	Info,
	Warn,
	Block,
	Note,
}

public abstract class RepBlock
{
}

public sealed class RepPara : RepBlock
{
	public string Text { get; set; } = "";

	public ParaKind Kind { get; set; }
}

public sealed class RepFacts : RepBlock
{
	public List<KeyValuePair<string, string>> Rows { get; set; } = new List<KeyValuePair<string, string>>();

	public void Add(string key, string value)
	{
		Rows.Add(new KeyValuePair<string, string>(key, value));
	}
}

public sealed class RepTable : RepBlock
{
	public string Caption { get; set; } = "";

	/// <summary>True for tables of words (every column is left aligned); false for tables of numbers (first column left, the others right).</summary>
	public bool AlignLeft { get; set; }

	public List<string> Head { get; set; } = new List<string>();

	public List<List<string>> Rows { get; set; } = new List<List<string>>();
}

public sealed class RepFigure : RepBlock
{
	public string Svg { get; set; } = "";

	public string Title { get; set; } = "";
}

public sealed class RepList : RepBlock
{
	public List<string> Items { get; set; } = new List<string>();
}

public sealed class RepSection
{
	public string Id { get; set; } = "";

	public string Title { get; set; } = "";

	public List<RepBlock> Blocks { get; set; } = new List<RepBlock>();
}

/// <summary>A finished report as a tree of sections; the text, HTML and JSON files are all written from it.</summary>
public sealed class RepDoc
{
	public string Title { get; set; } = "";

	public string Subtitle { get; set; } = "";

	public bool French { get; set; }

	public List<RepSection> Sections { get; set; } = new List<RepSection>();

	public List<string> Credits { get; set; } = new List<string>();

	public string Footer { get; set; } = "";
}

public static class EnvReportWriter
{
	private static string E(string s)
	{
		return WebUtility.HtmlEncode(s);
	}

	public static string ToText(RepDoc d)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append(d.Title).Append('\n').Append(new string('=', Math.Min(78, Math.Max(8, d.Title.Length)))).Append('\n').Append(d.Subtitle).Append("\n\n");
		foreach (RepSection s in d.Sections)
		{
			sb.Append(s.Title).Append('\n').Append(new string('-', Math.Min(78, Math.Max(4, s.Title.Length)))).Append('\n');
			foreach (RepBlock b in s.Blocks)
			{
				if (b is RepPara p)
				{
					string tag = p.Kind == ParaKind.Warn ? "! " : (p.Kind == ParaKind.Block ? "!! " : (p.Kind == ParaKind.Note ? "* " : ""));
					sb.Append(tag).Append(p.Text).Append("\n\n");
				}
				else if (b is RepFacts f)
				{
					int w = f.Rows.Count == 0 ? 0 : f.Rows.Max((KeyValuePair<string, string> r) => r.Key.Length);
					foreach (KeyValuePair<string, string> r in f.Rows)
					{
						sb.Append("  ").Append(r.Key.PadRight(w)).Append("  ").Append(r.Value).Append('\n');
					}
					sb.Append('\n');
				}
				else if (b is RepTable t)
				{
					if (t.Caption.Length > 0)
					{
						sb.Append(t.Caption).Append('\n');
					}
					int cols = t.Head.Count;
					int[] w = new int[cols];
					for (int c = 0; c < cols; c++)
					{
						w[c] = t.Head[c].Length;
						foreach (List<string> row in t.Rows)
						{
							if (c < row.Count)
							{
								w[c] = Math.Max(w[c], row[c].Length);
							}
						}
					}
					Func<List<string>, string> fmt = (List<string> row) => "  " + string.Join("  ", Enumerable.Range(0, cols).Select((int c) => c == 0 || t.AlignLeft ? (c < row.Count ? row[c] : "").PadRight(w[c]) : (c < row.Count ? row[c] : "").PadLeft(w[c]))).TrimEnd();
					sb.Append(fmt(t.Head)).Append('\n');
					sb.Append("  ").Append(new string('-', Math.Max(1, w.Sum() + 2 * (cols - 1)))).Append('\n');
					foreach (List<string> row in t.Rows)
					{
						sb.Append(fmt(row)).Append('\n');
					}
					sb.Append('\n');
				}
				else if (b is RepList l)
				{
					foreach (string i in l.Items)
					{
						sb.Append("  - ").Append(i).Append('\n');
					}
					sb.Append('\n');
				}
				else if (b is RepFigure g)
				{
					sb.Append("  [").Append(g.Title).Append("]\n\n");
				}
			}
		}
		if (d.Credits.Count > 0)
		{
			sb.Append(d.French ? "Crédits" : "Credits").Append('\n').Append(new string('-', 7)).Append('\n');
			foreach (string c in d.Credits)
			{
				sb.Append("  - ").Append(c).Append('\n');
			}
			sb.Append('\n');
		}
		sb.Append(d.Footer).Append('\n');
		return sb.ToString().Replace("\r\n", "\n");
	}

	private const string Css = ":root{--bg:#fff;--fg:#1a1a1a;--mut:#4a4a4a;--acc:#0b4f8a;--line:#c9ced6;--card:#f5f7fa;--warn:#8a5a00;--warnbg:#fff4d6;--blk:#8c1d18;--blkbg:#fde8e6;--info:#0b4f8a;--infobg:#e8f1fb}"
		+ "@media (prefers-color-scheme:dark){:root{--bg:#16181c;--fg:#eceff3;--mut:#b4bbc6;--acc:#7db8f0;--line:#3a4049;--card:#1e2227;--warn:#f1c675;--warnbg:#3a2f12;--blk:#f4a29c;--blkbg:#3d1a18;--info:#7db8f0;--infobg:#142536}}"
		+ "body{margin:0;background:var(--bg);color:var(--fg);font:16px/1.5 system-ui,Segoe UI,sans-serif}main{max-width:62rem;margin:0 auto;padding:1rem}"
		+ "h1{font-size:1.6rem;margin:.4rem 0}h2{font-size:1.25rem;margin:1.6rem 0 .5rem;border-bottom:1px solid var(--line);padding-bottom:.2rem}.sub{color:var(--mut);margin:.2rem 0 1rem}"
		+ "nav ul{list-style:none;padding:0;display:flex;flex-wrap:wrap;gap:.4rem .9rem;margin:.5rem 0}nav a{color:var(--acc)}"
		+ "table{border-collapse:collapse;margin:.6rem 0;display:block;overflow-x:auto}th,td{border:1px solid var(--line);padding:.25rem .55rem;text-align:right;vertical-align:top}th:first-child,td:first-child,.words th,.words td{text-align:left}caption{text-align:left;font-weight:600;padding:.2rem 0}"
		+ "dl{display:grid;grid-template-columns:minmax(10rem,18rem) 1fr;gap:.2rem .9rem;margin:.6rem 0}dt{color:var(--mut)}dd{margin:0}"
		+ ".p{margin:.5rem 0}.warn{background:var(--warnbg);color:var(--warn);padding:.4rem .6rem;border-left:4px solid var(--warn)}.block{background:var(--blkbg);color:var(--blk);padding:.4rem .6rem;border-left:4px solid var(--blk)}.info{background:var(--infobg);color:var(--info);padding:.4rem .6rem;border-left:4px solid var(--info)}.note{color:var(--mut);font-size:.95rem}"
		+ ".chart{max-width:100%;height:auto;color:var(--fg)}figure{margin:.8rem 0}figcaption{color:var(--mut);font-size:.9rem}footer{margin-top:2rem;color:var(--mut);font-size:.9rem}"
		+ "@media print{body{background:#fff;color:#000}nav{display:none}}";

	public static string ToHtml(RepDoc d)
	{
		string lang = d.French ? "fr" : "en";
		StringBuilder sb = new StringBuilder();
		sb.Append("<!doctype html>\n<html lang=\"").Append(lang).Append("\"><head><meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/><title>").Append(E(d.Title)).Append("</title>\n<style>").Append(Css).Append("</style></head><body><main>\n");
		sb.Append("<h1>").Append(E(d.Title)).Append("</h1><p class=\"sub\">").Append(E(d.Subtitle)).Append("</p>\n<nav aria-label=\"").Append(d.French ? "Sections" : "Sections").Append("\"><ul>");
		foreach (RepSection s in d.Sections)
		{
			sb.Append("<li><a href=\"#").Append(E(s.Id)).Append("\">").Append(E(s.Title)).Append("</a></li>");
		}
		sb.Append("</ul></nav>\n");
		foreach (RepSection s in d.Sections)
		{
			sb.Append("<section id=\"").Append(E(s.Id)).Append("\"><h2>").Append(E(s.Title)).Append("</h2>\n");
			foreach (RepBlock b in s.Blocks)
			{
				if (b is RepPara p)
				{
					string cls = p.Kind == ParaKind.Warn ? "warn" : (p.Kind == ParaKind.Block ? "block" : (p.Kind == ParaKind.Info ? "info" : (p.Kind == ParaKind.Note ? "note" : "")));
					sb.Append("<p class=\"p ").Append(cls).Append("\">").Append(E(p.Text)).Append("</p>\n");
				}
				else if (b is RepFacts f)
				{
					sb.Append("<dl>");
					foreach (KeyValuePair<string, string> r in f.Rows)
					{
						sb.Append("<dt>").Append(E(r.Key)).Append("</dt><dd>").Append(E(r.Value)).Append("</dd>");
					}
					sb.Append("</dl>\n");
				}
				else if (b is RepTable t)
				{
					sb.Append(t.AlignLeft ? "<table class=\"words\">" : "<table>");
					if (t.Caption.Length > 0)
					{
						sb.Append("<caption>").Append(E(t.Caption)).Append("</caption>");
					}
					sb.Append("<thead><tr>").Append(string.Concat(t.Head.Select((string h) => "<th scope=\"col\">" + E(h) + "</th>"))).Append("</tr></thead><tbody>");
					foreach (List<string> row in t.Rows)
					{
						sb.Append("<tr>").Append(string.Concat(row.Select((string c, int i) => i == 0 ? "<th scope=\"row\">" + E(c) + "</th>" : "<td>" + E(c) + "</td>"))).Append("</tr>");
					}
					sb.Append("</tbody></table>\n");
				}
				else if (b is RepList l)
				{
					sb.Append("<ul>").Append(string.Concat(l.Items.Select((string i) => "<li>" + E(i) + "</li>"))).Append("</ul>\n");
				}
				else if (b is RepFigure g)
				{
					sb.Append("<figure>").Append(g.Svg).Append("<figcaption>").Append(E(g.Title)).Append("</figcaption></figure>\n");
				}
			}
			sb.Append("</section>\n");
		}
		if (d.Credits.Count > 0)
		{
			sb.Append("<section id=\"credits\"><h2>").Append(d.French ? "Crédits" : "Credits").Append("</h2><ul>").Append(string.Concat(d.Credits.Select((string c) => "<li>" + E(c) + "</li>"))).Append("</ul></section>\n");
		}
		sb.Append("<footer>").Append(E(d.Footer)).Append("</footer></main></body></html>\n");
		return sb.ToString();
	}
}
