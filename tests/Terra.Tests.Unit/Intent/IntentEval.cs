using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Intent;

namespace Terra.Tests.Intent;

/// <summary>One phrase with the parse that is expected.</summary>
internal sealed class EvalCase
{
	public string File = "";

	public int Line;

	public string Lang = "en";

	public string Ctx = "none";

	public string Text = "";

	public string Expected = "";

	public override string ToString() => File + ":" + Line + " [" + Ctx + "] " + Text + " => " + Expected;
}

internal sealed class ExpectedCall
{
	public string Op = "";

	public Dictionary<string, string> Slots = new Dictionary<string, string>(StringComparer.Ordinal);
}

internal enum Verdict
{
	Right,
	WrongAct,
	WrongAsk,
	WrongNothing,
	WrongUnavailable,
	/// <summary>A plan was shown for something that should have asked or done nothing, and the parser called it confident.</summary>
	ConfidentlyWrong
}

internal sealed class EvalResult
{
	public EvalCase Case;

	public ParseResult Parse;

	public Verdict Verdict;

	public string Why = "";

	public bool Right => Verdict == Verdict.Right;
}

internal static class IntentEval
{
	public static readonly DateTime Today = new DateTime(2026, 3, 15);

	public static string Source(string relative)
	{
		string dir = AppContext.BaseDirectory;
		while (dir != null && !File.Exists(Path.Combine(dir, "Terrain.sln")))
		{
			dir = Path.GetDirectoryName(dir);
		}
		return Path.Combine(dir, relative.Replace('/', Path.DirectorySeparatorChar));
	}

	public static List<EvalCase> Load(string relative, string lang)
	{
		List<EvalCase> list = new List<EvalCase>();
		string[] lines = File.ReadAllLines(Source(relative), Encoding.UTF8);
		for (int i = 0; i < lines.Length; i++)
		{
			string l = lines[i];
			if (l.Trim().Length == 0 || l.TrimStart().StartsWith("#", StringComparison.Ordinal))
			{
				continue;
			}
			l = l.Replace("{nbsp}", "\u00A0").Replace("{nnbsp}", "\u202F");
			int a = l.IndexOf(" | ", StringComparison.Ordinal);
			int b = l.LastIndexOf(" | ", StringComparison.Ordinal);
			if (a >= 0 && b > a && b - a - 3 < 0)
			{
				list.Add(new EvalCase { File = relative, Line = i + 1, Lang = lang, Ctx = l.Substring(0, a).Trim(), Text = "", Expected = l.Substring(b + 3).Trim() });
				continue;
			}
			if (a < 0 || b <= a)
			{
				// "ctx | | NOP" with an empty text
				string[] p = l.Split('|');
				if (p.Length == 3)
				{
					list.Add(new EvalCase { File = relative, Line = i + 1, Lang = lang, Ctx = p[0].Trim(), Text = p[1].Trim(), Expected = p[2].Trim() });
					continue;
				}
				throw new InvalidDataException(relative + ":" + (i + 1) + " " + l);
			}
			list.Add(new EvalCase { File = relative, Line = i + 1, Lang = lang, Ctx = l.Substring(0, a).Trim(), Text = l.Substring(a + 3, b - a - 3).Trim(), Expected = l.Substring(b + 3).Trim() });
		}
		return list;
	}

	private static SceneItem Item(string id, SceneKind kind, bool selected, double x = 0, double y = 0)
	{
		return new SceneItem { Id = id, Kind = kind, Selected = selected, X = x, Y = y, Name = kind + id };
	}

	private static List<double[]> Box(double cx, double cy, double length, double width, double yawDeg)
	{
		double a = yawDeg * Math.PI / 180.0, ca = Math.Cos(a), sa = Math.Sin(a);
		List<double[]> pts = new List<double[]>();
		foreach ((double u, double v) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) })
		{
			double lu = u * length / 2, lv = v * width / 2;
			pts.Add(new[] { cx + lu * ca - lv * sa, cy + lu * sa + lv * ca });
		}
		return pts;
	}

	public static IntentContext Context(string tokens, Lang lang)
	{
		IntentContext ctx = new IntentContext { Today = Today, Lang = lang };
		foreach (string raw in tokens.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string t = raw.Trim();
			switch (t)
			{
			case "none":
				break;
			case "person":
				{
					SceneItem p = Item("p1", SceneKind.Person, true);
					p.Person = new FigurePersonOptions { Age = 35, Sex = FigureSex.Male };
					ctx.Scene.Add(p);
					break;
				}
			case "tree":
				{
					SceneItem p = Item("t1", SceneKind.Tree, true);
					p.HeightM = 10;
					ctx.Scene.Add(p);
					break;
				}
			case "lawn":
				ctx.Scene.Add(Item("l1", SceneKind.Lawn, true));
				break;
			case "building":
				{
					SceneItem p = Item("b1", SceneKind.Building, true);
					p.HeightM = 9;
					ctx.Scene.Add(p);
					break;
				}
			case "wall":
				ctx.Scene.Add(Item("w1", SceneKind.Wall, true));
				break;
			case "roof":
				ctx.Scene.Add(Item("r1", SceneKind.Roof, true));
				break;
			case "mixed":
				{
					SceneItem p = Item("p1", SceneKind.Person, true);
					p.Person = new FigurePersonOptions { Age = 35 };
					ctx.Scene.Add(p);
					ctx.Scene.Add(Item("t1", SceneKind.Tree, true));
					break;
				}
			case "fence":
				{
					double[] yaws = { 0, 0, 0.5, 3 };
					for (int i = 0; i < 4; i++)
					{
						double cx = i * 2.05;
						SceneItem s = new SceneItem { Id = "f" + (i + 1), Kind = SceneKind.Part, Name = "Fence_" + (i + 1), Layer = "Fence", GroupId = "fence1", X = cx, Y = 0, Selected = i == 3, Outline = Box(cx, 0, 2.0, 0.1, yaws[i]) };
						ctx.Scene.Add(s);
					}
					break;
				}
			case "site":
				ctx.Latitude = 46.95;
				ctx.Longitude = 7.45;
				ctx.SiteName = "Bern";
				break;
			case "siteS":
				ctx.Latitude = -33.05;
				ctx.Longitude = -71.62;
				ctx.SiteName = "Valparaiso";
				break;
			default:
				if (t.StartsWith("at=", StringComparison.Ordinal))
				{
					// at=lat;lon;Name  (a place of the document anywhere on Earth)
					string[] parts = t.Substring(3).Split(';');
					ctx.Latitude = double.Parse(parts[0], CultureInfo.InvariantCulture);
					ctx.Longitude = double.Parse(parts[1], CultureInfo.InvariantCulture);
					ctx.SiteName = parts.Length > 2 ? parts[2] : "";
				}
				else if (t.StartsWith("lat=", StringComparison.Ordinal))
				{
					ctx.Latitude = double.Parse(t.Substring(4), CultureInfo.InvariantCulture);
				}
				else
				{
					throw new InvalidDataException("unknown context " + t);
				}
				break;
			}
		}
		return ctx;
	}

	public static List<ExpectedCall> ParseCalls(string expectedAfterVerb)
	{
		List<ExpectedCall> list = new List<ExpectedCall>();
		foreach (string part in expectedAfterVerb.Split(new[] { "&&" }, StringSplitOptions.RemoveEmptyEntries))
		{
			string[] words = part.Trim().Split(' ');
			ExpectedCall c = new ExpectedCall { Op = words[0] };
			// a slot value may hold spaces (place=Valparaiso, Chile): a word without "=" continues the previous value
			string lastKey = null;
			for (int i = 1; i < words.Length; i++)
			{
				int eq = words[i].IndexOf('=');
				if (eq > 0 && !words[i].StartsWith("=", StringComparison.Ordinal))
				{
					lastKey = words[i].Substring(0, eq);
					c.Slots[lastKey] = words[i].Substring(eq + 1);
				}
				else if (lastKey != null)
				{
					c.Slots[lastKey] += " " + words[i];
				}
			}
			list.Add(c);
		}
		return list;
	}

	private static bool SameValue(string expected, string actual)
	{
		// "~HH:MM" in an expected value: the actual clock time must be within 2 minutes (sunrise and sunset values)
		if (expected.StartsWith("~", StringComparison.Ordinal) && TimeSpan.TryParse(expected.Substring(1), CultureInfo.InvariantCulture, out TimeSpan et) && TimeSpan.TryParse(actual.Trim(), CultureInfo.InvariantCulture, out TimeSpan at))
		{
			return Math.Abs((et - at).TotalMinutes) <= 2.0;
		}
		if (string.Equals(expected.Trim(), actual.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out double e) && double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out double a))
		{
			return Math.Abs(e - a) <= 1e-4 + 1e-3 * Math.Abs(e);
		}
		return string.Equals(Regex_Collapse(expected), Regex_Collapse(actual), StringComparison.OrdinalIgnoreCase);
	}

	private static string Regex_Collapse(string s) => string.Join(" ", s.Replace(",", " , ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

	public static EvalResult Run(EvalCase c, IntentEngine engine)
	{
		Lang lang = c.Lang == "fr" ? Lang.Fr : Lang.En;
		IntentContext ctx = Context(c.Ctx, lang);
		ParseResult r = engine.Parse(c.Text, ctx);
		EvalResult res = new EvalResult { Case = c, Parse = r };
		string[] head = c.Expected.Split(new[] { ' ' }, 2);
		string kind = head[0];
		string rest = head.Length > 1 ? head[1] : "";
		switch (kind)
		{
		case "ACT":
			{
				List<ExpectedCall> exp = ParseCalls(rest);
				if (r.Decision != Decision.Act)
				{
					res.Verdict = r.Decision == Decision.Ask ? Verdict.WrongAsk : r.Decision == Decision.Unavailable ? Verdict.WrongUnavailable : Verdict.WrongNothing;
					res.Why = "expected a plan, got " + r.Describe();
					return res;
				}
				if (r.Calls.Count != exp.Count)
				{
					res.Verdict = Verdict.WrongAct;
					res.Why = "expected " + exp.Count + " operation(s), got " + r.Describe();
					return res;
				}
				for (int i = 0; i < exp.Count; i++)
				{
					IntentCall act = r.Calls[i];
					if (act.Operation != exp[i].Op)
					{
						res.Verdict = Verdict.WrongAct;
						res.Why = "expected " + exp[i].Op + ", got " + act;
						return res;
					}
					foreach (KeyValuePair<string, string> kv in exp[i].Slots)
					{
						if (!act.Slots.TryGetValue(kv.Key, out string v) || !SameValue(kv.Value, v))
						{
							res.Verdict = Verdict.WrongAct;
							res.Why = "slot " + kv.Key + ": expected " + kv.Value + ", got " + (act.Slots.ContainsKey(kv.Key) ? act.Slots[kv.Key] : "(none)") + " in " + act;
							return res;
						}
					}
				}
				res.Verdict = Verdict.Right;
				return res;
			}
		case "ASK":
			{
				if (r.Decision != Decision.Ask)
				{
					res.Verdict = r.Decision == Decision.Act ? (r.Band == Band.Confident ? Verdict.ConfidentlyWrong : Verdict.WrongAct) : Verdict.WrongNothing;
					res.Why = "expected a question, got " + r.Describe();
					return res;
				}
				if (rest.Length > 0)
				{
					string op = rest.Trim();
					bool ok = r.Question != null && (r.Question.Partial != null && r.Question.Partial.Operation == op || r.Question.Options.Any(o => o.Id == op) || r.Trace.Any(t => t.StartsWith(op + " ", StringComparison.Ordinal)));
					if (!ok)
					{
						res.Verdict = Verdict.WrongAsk;
						res.Why = "asked, but about another operation: " + r.Describe() + " trace: " + string.Join(" / ", r.Trace);
						return res;
					}
				}
				res.Verdict = Verdict.Right;
				return res;
			}
		case "NOP":
			{
				if (r.Decision != Decision.Nothing)
				{
					res.Verdict = r.Decision == Decision.Act ? (r.Band == Band.Confident ? Verdict.ConfidentlyWrong : Verdict.WrongAct) : r.Decision == Decision.Ask ? Verdict.WrongAsk : Verdict.WrongUnavailable;
					res.Why = "expected nothing, got " + r.Describe();
					return res;
				}
				res.Verdict = Verdict.Right;
				return res;
			}
		case "NA":
			{
				if (r.Decision != Decision.Unavailable || !r.Unavailable.Contains(rest.Trim()))
				{
					res.Verdict = r.Decision == Decision.Act ? (r.Band == Band.Confident ? Verdict.ConfidentlyWrong : Verdict.WrongAct) : r.Decision == Decision.Ask ? Verdict.WrongAsk : Verdict.WrongNothing;
					res.Why = "expected 'not available yet' for " + rest + ", got " + r.Describe();
					return res;
				}
				res.Verdict = Verdict.Right;
				return res;
			}
		}
		throw new InvalidDataException("unknown expectation " + c.Expected);
	}

	public static List<EvalResult> RunAll(IEnumerable<EvalCase> cases, IntentEngine engine)
	{
		return cases.Select(c => Run(c, engine)).ToList();
	}

	private static string TraceOf(EvalResult r) => r.Parse.Trace.Count > 0 ? "\n      trace: " + string.Join(" / ", r.Parse.Trace) : "";

	public static string Summary(string title, IList<EvalResult> results, bool details)
	{
		StringBuilder sb = new StringBuilder();
		int n = results.Count;
		int right = results.Count(r => r.Right);
		sb.AppendLine(title + ": " + right + " of " + n + " right (" + (100.0 * right / Math.Max(1, n)).ToString("0.0", CultureInfo.InvariantCulture) + " %)");
		foreach (Verdict v in Enum.GetValues(typeof(Verdict)))
		{
			sb.AppendLine("  " + v + ": " + results.Count(r => r.Verdict == v));
		}
		int confidentActs = results.Count(r => r.Parse.Decision == Decision.Act && r.Parse.Band == Band.Confident);
		int confidentWrong = results.Count(r => r.Parse.Decision == Decision.Act && r.Parse.Band == Band.Confident && !r.Right);
		sb.AppendLine("  plans shown as confident: " + confidentActs + ", of which wrong: " + confidentWrong);
		if (details)
		{
			foreach (EvalResult r in results.Where(x => !x.Right))
			{
				sb.AppendLine("  - " + r.Case + "\n      " + r.Verdict + ": " + r.Why + TraceOf(r));
			}
		}
		return sb.ToString();
	}
}
