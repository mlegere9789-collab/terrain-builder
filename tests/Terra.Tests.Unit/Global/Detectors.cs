using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Tests.Global;

/// <summary>
/// The rules of the repository as pure functions over lexed source text. Each returns the violations it finds ("line N: what"); the guards apply them to every file
/// of src/, and the detector self-tests feed each one a bad snippet and a good one so that a detector that stops working cannot go unnoticed.
/// </summary>
internal static class Detectors
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant;

	private static string At(Lexed lx, int index, string what) => "line " + lx.LineOf(index) + ": " + what;

	// ---------------------------------------------------------------- comments

	private static readonly Regex StatementInComment = new Regex(@"^\s*(return|var|int|double|float|bool|string|if|for|foreach|while|throw|break|continue)\b.*[;{}]\s*$", Opt);

	private static readonly string[] OpenEndings = { ";", "{", "}", ",", ")", ":", "]", ">", "else", "try", "do", "finally", "(" };

	/// <summary>Code that disappeared behind a double slash: a statement written inside a comment, or a statement left unfinished in front of one.</summary>
	public static List<string> SwallowedByComment(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (CommentInfo c in lx.Comments)
		{
			if (c.IsDoc)
			{
				continue;
			}
			if (StatementInComment.IsMatch(c.Text))
			{
				found.Add("line " + c.Line + ": a statement inside a comment: //" + c.Text.Trim());
				continue;
			}
			if (Regex.IsMatch(c.Text, @"[;{}]\s*$", Opt) && c.CodeBefore.Trim().Length > 0 && Count(c.Text, ')') + Count(c.Text, ']') > Count(c.Text, '(') + Count(c.Text, '['))
			{
				found.Add("line " + c.Line + ": the end of a statement inside a comment: " + c.CodeBefore.Trim() + " //" + c.Text.Trim());
				continue;
			}
			string before = c.CodeBefore.Trim();
			if (before.Length > 0 && !OpenEndings.Any(e => before.EndsWith(e, StringComparison.Ordinal)))
			{
				found.Add("line " + c.Line + ": an unfinished statement before a comment: " + before + " //" + c.Text.Trim());
			}
		}
		return found;
	}

	private static int Count(string s, char c) => s.Count(x => x == c);

	// ---------------------------------------------------------------- stamps

	private static readonly Regex ObjectAdd = new Regex(@"\.Objects\.Add(?!Range)[A-Za-z]*\(", Opt);

	/// <summary>
	/// Objects put into a Rhino document must carry the Terrain Builder stamp: the call is either inside the stamp helper, or its method applies the stamp
	/// (RhinoStamp.Apply, a stamp parameter) or copies the attributes of an object that already has one.
	/// </summary>
	public static List<string> UnstampedObjectAdds(Lexed lx, string fileName)
	{
		List<string> found = new List<string>();
		if (fileName == "RhinoStamp.cs")
		{
			return found;
		}
		foreach (Match m in ObjectAdd.Matches(lx.Code))
		{
			string method = CsScan.EnclosingMethod(lx.Code, m.Index);
			bool stamped = method.Contains("CreateHeadless(") || method.Contains("new File3dm(") || method.Contains("RhinoStamp.") || Regex.IsMatch(method, @"\bStampInfo\b|\bIDictionary<string, string> stamp\b") || method.Contains("Attributes.Duplicate(") || method.Contains("StampKeys.");
			if (!stamped)
			{
				found.Add(At(lx, m.Index, "an object added without the stamp: " + m.Value));
			}
		}
		return found;
	}

	// ---------------------------------------------------------------- worker threads

	private static readonly string[] WorkerCalls =
	{
		"Task.Run(", "Task.Factory.StartNew(", "NativeStage.Run(", "NativeStage.RunOutcome(", "RhinoWait.Run(", "ThreadPool.QueueUserWorkItem(", "new Thread(",
	};

	private static readonly Regex NamedWork = new Regex(@"\b[A-Z][A-Za-z]*Work\.Run(?:<[^>(]+>)?\(", Opt);

	private static readonly (string Pattern, string Why)[] ForbiddenOnWorker =
	{
		(@"new\s+Progress\s*<", "a Progress<T> created on a worker thread captures the wrong context"),
		(@"RhinoDoc\.ActiveDoc", "the active document read on a worker thread"),
		(@"\bdoc\s*\.\s*(Objects|Layers|Views|Strings|InstanceDefinitions|Materials|Groups|Notes|Linetypes|Dimstyles|Fonts|Properties)\b", "the document touched on a worker thread"),
		(@"RhinoApp\s*\.\s*(WriteLine|Write|SetCommandPrompt|Wait|Run|RunScript|Exit)\b", "the Rhino command line or UI used on a worker thread"),
		(@"new\s+Get(Option|String|Object|Number|Point|Integer|Color|BaseClass)\s*\(", "a prompt opened on a worker thread"),
		(@"new\s+(Eto\.Forms\.)?(Dialog|Form|Button|Label|TextBox|DropDown|CheckBox|Scrollable|TableLayout|StackLayout)\s*(<[^>]+>)?\s*(\(|\{)", "an Eto control built on a worker thread"),
		(@"MessageBox\.Show\(", "a message box shown from a worker thread"),
	};

	/// <summary>The argument text of every call that hands work to another thread (the lambda and what it captures).</summary>
	public static IEnumerable<(int Start, string Args)> WorkerBodies(Lexed lx)
	{
		foreach (string callee in WorkerCalls)
		{
			foreach (var c in CsScan.Calls(lx.Code, callee))
			{
				yield return (c.Start, lx.Code.Substring(c.ArgsStart, c.ArgsEnd - c.ArgsStart));
			}
		}
		foreach (Match m in NamedWork.Matches(lx.Code))
		{
			int open = m.Index + m.Length - 1;
			int end = CsScan.Close(lx.Code, open);
			if (end > 0)
			{
				yield return (m.Index, lx.Code.Substring(open + 1, end - open - 2));
			}
		}
	}

	private static readonly string[] Marshals = { "InvokeOnUiThread(", ".AsyncInvoke(", ".Invoke(", "BeginInvokeOnMainThread(" };

	/// <summary>What a worker hands to the UI thread through the sanctioned calls runs there, not on the worker: those argument lists are not part of the worker's code.</summary>
	private static string WithoutMarshalledCalls(string args)
	{
		char[] a = args.ToCharArray();
		foreach (string callee in Marshals)
		{
			foreach (var c in CsScan.Calls(args, callee))
			{
				for (int i = c.ArgsStart; i < c.ArgsEnd && i < a.Length; i++)
				{
					if (a[i] != '\n')
					{
						a[i] = ' ';
					}
				}
			}
		}
		return new string(a);
	}

	public static List<string> WorkerViolations(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (var body in WorkerBodies(lx))
		{
			string args = WithoutMarshalledCalls(body.Args);
			foreach (var f in ForbiddenOnWorker)
			{
				Match m = Regex.Match(args, f.Pattern, Opt);
				if (m.Success)
				{
					found.Add(At(lx, body.Start, f.Why + " (" + m.Value.Trim() + ")"));
				}
			}
		}
		return found;
	}

	// ---------------------------------------------------------------- units

	/// <summary>Raw unit conversion outside the one table.</summary>
	public static List<string> RawUnitScale(Lexed lx, string fileName)
	{
		List<string> found = new List<string>();
		if (fileName == "RhinoUnits.cs")
		{
			return found;
		}
		foreach (Match m in Regex.Matches(lx.Code, @"RhinoMath\s*\.\s*UnitScale\s*\(", Opt))
		{
			found.Add(At(lx, m.Index, "RhinoMath.UnitScale outside RhinoUnits"));
		}
		return found;
	}

	// ---------------------------------------------------------------- command line options and prompts

	private static readonly Regex OptionCall = new Regex(@"\.AddOption(?:Toggle|Double|Integer|List|EnumList|EnumSelectionList)?(?:<[^>(]+>)?\(", Opt);

	/// <summary>An option whose name is not a localised pair of letters-and-digits name and label.</summary>
	public static List<string> BadOptions(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (Match m in OptionCall.Matches(lx.Code))
		{
			int open = m.Index + m.Length - 1;
			int end = CsScan.Close(lx.Code, open);
			if (end < 0)
			{
				continue;
			}
			string args = lx.Literal.Substring(open + 1, end - open - 2).Trim();
			string first = FirstArgument(args);
			if (first.StartsWith("\"", StringComparison.Ordinal))
			{
				found.Add(At(lx, m.Index, "an option with a plain English name, not a localised pair: " + first));
			}
		}
		foreach (Match m in Regex.Matches(lx.Literal, @"new\s+(?:Rhino\.UI\.)?LocalizeStringPair\s*\(\s*""([^""]*)""\s*,\s*([^;]*?)\)\s*[,);]", Opt))
		{
			if (!Regex.IsMatch(m.Groups[1].Value, "^[A-Za-z][A-Za-z0-9]*$", Opt))
			{
				found.Add(At(lx, m.Index, "an option name that is not letters and digits: " + m.Groups[1].Value));
			}
			if (m.Groups[2].Value.TrimStart().StartsWith("\"", StringComparison.Ordinal))
			{
				found.Add(At(lx, m.Index, "an option label that is an English literal: " + m.Groups[2].Value.Trim()));
			}
		}
		return found;
	}

	private static string FirstArgument(string args)
	{
		int depth = 0;
		bool inString = false;
		for (int i = 0; i < args.Length; i++)
		{
			char c = args[i];
			if (inString)
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == '"')
				{
					inString = false;
				}
				continue;
			}
			if (c == '"')
			{
				inString = true;
			}
			else if (c == '(' || c == '[' || c == '{')
			{
				depth++;
			}
			else if (c == ')' || c == ']' || c == '}')
			{
				depth--;
			}
			else if (c == ',' && depth == 0)
			{
				return args.Substring(0, i).Trim();
			}
		}
		return args.Trim();
	}

	private static readonly Regex PromptNew = new Regex(@"new\s+(?:Rhino\.Input\.Custom\.)?Get(Option|String|Object|Number|Point|Integer|Color|BaseClass)\s*\(\s*\)", Opt);

	/// <summary>A prompt that does not accept Enter: <c>AcceptNothing(true)</c> must follow its creation.</summary>
	public static List<string> PromptsWithoutEnter(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (Match m in PromptNew.Matches(lx.Code))
		{
			int from = m.Index;
			// the window ends where the next prompt object starts, or 600 characters on
			int next = lx.Code.IndexOf("new Get", m.Index + 6, StringComparison.Ordinal);
			int to = Math.Min(lx.Code.Length, next > 0 ? Math.Min(next, from + 1600) : from + 1600);
			string window = lx.Code.Substring(from, to - from);
			if (!Regex.IsMatch(window, @"AcceptNothing\s*\(\s*(?!false\b)[^)\s]", Opt))
			{
				found.Add(At(lx, m.Index, "a prompt that does not accept Enter: " + m.Value));
			}
		}
		return found;
	}

	private static readonly (string Pattern, string Why)[] LiteralText =
	{
		(@"SetCommandPrompt\s*\(\s*""[^""]", "a literal command prompt"),
		(@"\bSetCommandPrompt\s*\(\s*\$""", "an interpolated English command prompt"),
		(@"RhinoApp\s*\.\s*Write(Line)?\s*\(\s*""[A-Za-z]", "a literal line on the command line"),
		(@"\bSay\s*\(\s*""[A-Za-z]", "a literal line on the command line"),
		(@"\bText\s*=\s*""[A-Za-z]", "a literal control text"),
		(@"\bToolTip\s*=\s*""[A-Za-z]", "a literal tool tip"),
		(@"\bTitle\s*=\s*""[A-Za-z]", "a literal window title"),
		(@"ShowMessage\s*\(\s*""[A-Za-z]", "a literal message box"),
		(@"MessageBox\s*\.\s*Show\s*\(\s*""[A-Za-z]", "a literal message box"),
		(@"\.SetCommandPromptDefault\w*\(\s*""[A-Za-z]", "a literal prompt default"),
		(@"\.AddOption\w*\(\s*""", "a literal option name"),
	};

	/// <summary>An English sentence typed into command code instead of being looked up (Loc / Localization / a message catalog).</summary>
	public static List<string> EnglishLiterals(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (var p in LiteralText)
		{
			foreach (Match m in Regex.Matches(lx.Literal, p.Pattern, Opt))
			{
				found.Add(At(lx, m.Index, p.Why + ": " + m.Value.Trim()));
			}
		}
		return found;
	}

	// ---------------------------------------------------------------- culture

	private static readonly Regex RegexCtor = new Regex(@"\bnew\s+(?:System\.Text\.RegularExpressions\.)?Regex\s*\(", Opt);

	private static readonly Regex RegexStatic = new Regex(@"\bRegex\s*\.\s*(IsMatch|Match|Matches|Replace|Split|EnumerateMatches)\s*\(", Opt);

	/// <summary>A regular expression that is not culture-invariant.</summary>
	public static List<string> RegexWithoutInvariantCulture(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (Regex re in new[] { RegexCtor, RegexStatic })
		{
			foreach (Match m in re.Matches(lx.Code))
			{
				int open = m.Index + m.Length - 1;
				int end = CsScan.Close(lx.Code, open);
				if (end < 0)
				{
					continue;
				}
				string args = lx.Code.Substring(open, end - open);
				if (args.Contains("CultureInvariant"))
				{
					continue;
				}
				// options given as a named constant of the file: it must itself include CultureInvariant
				Match id = Regex.Match(args, @"[,(]\s*([A-Za-z_][A-Za-z0-9_]*)\s*\)$", Opt);
				if (id.Success && Regex.IsMatch(lx.Code, @"RegexOptions\s+" + Regex.Escape(id.Groups[1].Value) + @"\s*=[^;]*CultureInvariant", Opt))
				{
					continue;
				}
				found.Add(At(lx, m.Index, "a regular expression without RegexOptions.CultureInvariant"));
			}
		}
		return found;
	}

	private static readonly Regex NeutralFormat = new Regex(@"^(N|D|B|P|X\d*|x\d*|o|O|s|u)$", Opt);

	/// <summary>Numbers and dates turned into text or read back with the culture of the computer.</summary>
	public static List<string> CultureDependentFormatting(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (Match m in Regex.Matches(lx.Literal, @"\.ToString\(\s*""([^""\\]*)""\s*\)", Opt))
		{
			if (!NeutralFormat.IsMatch(m.Groups[1].Value))
			{
				found.Add(At(lx, m.Index, "a formatted ToString without a culture: " + m.Value));
			}
		}
		foreach (Match m in Regex.Matches(lx.Code, @"\b(?:int|long|short|byte|sbyte|uint|ulong|ushort|float|double|decimal|Single|Double|Int32|Int64|DateTime|DateTimeOffset|TimeSpan)\s*\.\s*(?:Try)?Parse(?:Exact)?\s*\(", Opt))
		{
			int open = m.Index + m.Length - 1;
			int end = CsScan.Close(lx.Code, open);
			if (end < 0)
			{
				continue;
			}
			string args = lx.Code.Substring(open, end - open);
			string afterFirst = args.Contains(",") ? args.Substring(args.IndexOf(',')) : "";
			if (!Regex.IsMatch(afterFirst, @"Culture|Invariant|NumberFormat|Provider|HexNumber|\b(inv|Inv|ci|fmt|p|provider|format)\b", Opt))
			{
				found.Add(At(lx, m.Index, "a parse without a culture: " + m.Value.Trim()));
			}
		}
		foreach (Match m in Regex.Matches(lx.Code, @"\bConvert\s*\.\s*To(?:Double|Single|Int16|Int32|Int64|Decimal|DateTime)\s*\(", Opt))
		{
			int open = m.Index + m.Length - 1;
			int end = CsScan.Close(lx.Code, open);
			if (end > 0 && !Regex.IsMatch(lx.Code.Substring(open, end - open), @"Culture|Invariant|Provider|\b(inv|Inv|ci|p)\b|,\s*(2|8|10|16)\s*\)$", Opt))
			{
				found.Add(At(lx, m.Index, "a conversion without a culture: " + m.Value.Trim()));
			}
		}
		foreach (Match m in Regex.Matches(lx.Code, @"\bstring\s*\.\s*Format\s*\(", Opt))
		{
			int open = m.Index + m.Length - 1;
			int end = CsScan.Close(lx.Code, open);
			if (end > 0)
			{
				string args = lx.Code.Substring(open, end - open);
				if (!Regex.IsMatch(args, @"Culture|Invariant|Provider|\bInv\b|\bci\b", Opt))
				{
					found.Add(At(lx, m.Index, "string.Format without a culture"));
				}
			}
		}
		foreach (Match m in Regex.Matches(lx.Code, @"\.To(Lower|Upper)\s*\(\s*\)", Opt))
		{
			found.Add(At(lx, m.Index, "a case change with the culture of the computer: " + m.Value));
		}
		return found;
	}

	/// <summary>Interpolated strings with a format specifier ({x:F2}, {d:yyyy}) use the culture of the computer unless they are handed to an invariant formatter.</summary>
	public static List<string> InterpolatedFormats(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (Match m in Regex.Matches(lx.Code, @"(?:\$@?|@\$)""", Opt))
		{
			string before = lx.Code.Substring(Math.Max(0, m.Index - 60), Math.Min(60, m.Index));
			if (Regex.IsMatch(before, @"(Invariant|\bInv|InvariantCulture\s*,)\s*\(?\s*$", Opt))
			{
				continue;
			}
			// the interpolation holes of this string, as kept by the lexer
			int p = m.Index + m.Length;
			int guard = 0;
			while (p < lx.Code.Length && lx.Code[p] != '"' && lx.Code[p] != '\n' && guard++ < 4000)
			{
				if (lx.Code[p] == '{')
				{
					int depth = 1;
					int q = p + 1;
					while (q < lx.Code.Length && depth > 0 && lx.Code[q] != '\n')
					{
						if (lx.Code[q] == '{') depth++;
						else if (lx.Code[q] == '}') depth--;
						q++;
					}
					string hole = lx.Code.Substring(p + 1, Math.Max(0, q - p - 2));
					// a specifier starts at a colon that is not part of "?:" or "::" and not inside parentheses
					int paren = 0;
					for (int i = 0; i < hole.Length; i++)
					{
						char c = hole[i];
						if (c == '(' || c == '[') paren++;
						else if (c == ')' || c == ']') paren--;
						else if (c == ':' && paren == 0 && !(i + 1 < hole.Length && hole[i + 1] == ':') && !hole.Substring(0, i).Contains("?"))
						{
							string spec = hole.Substring(i + 1).Trim();
							if (spec.Length > 0 && !NeutralFormat.IsMatch(spec))
							{
								found.Add(At(lx, m.Index, "an interpolated hole with a format and no culture: {" + hole.Trim() + "}"));
							}
							break;
						}
					}
					p = q;
					continue;
				}
				p++;
			}
		}
		return found;
	}

	// ---------------------------------------------------------------- places hard-coded in code

	public static readonly string[] PlaceWords =
	{
		"Boston", "Lambert", "RGF93", "EPSG:2154", "EPSG:2056", "EPSG:27700", "Paris", "Lyon", "Marseille", "France", "IGN", "Toulouse", "Bordeaux", "Nantes", "Lille", "Strasbourg",
		"Etalab", "NGF", "Utrecht", "Zurich", "Zürich", "Switzerland", "Netherlands", "Germany", "Deutschland", "Spain", "Italy", "London", "Berlin",
		"New York", "Tokyo", "Kyoto", "Nairobi", "Valparaiso", "Austin", "Bern", "Massachusetts", "Cambridge",
	};

	/// <summary>A city, country or national system named in code (strings included) outside the labelled places.</summary>
	public static List<string> PlaceNames(Lexed lx)
	{
		List<string> found = new List<string>();
		foreach (string w in PlaceWords)
		{
			string pattern = @"\b" + Regex.Escape(w) + @"\b";
			foreach (Match m in Regex.Matches(lx.Literal, pattern, Opt))
			{
				found.Add(At(lx, m.Index, "names a place or national system: " + w));
			}
		}
		foreach (CommentInfo c in lx.Comments)
		{
			foreach (string w in PlaceWords)
			{
				if (Regex.IsMatch(c.Text, @"\b" + Regex.Escape(w) + @"\b", Opt))
				{
					found.Add("line " + c.Line + ": a comment names a place or national system: " + w);
				}
			}
		}
		return found;
	}
}
