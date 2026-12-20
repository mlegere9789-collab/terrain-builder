using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Tests.Global;

/// <summary>Where a source file sits in the architecture: libraries have no Rhino, the Rhino layer (shells, plug-in, dialogs) is compile-only here, the command-line tool is its own thing.</summary>
internal enum Layer
{
	Library,
	Rhino,
	Cli,
}

/// <summary>One C# file of src/, read once and lexed once.</summary>
internal sealed class SrcFile
{
	public string Path { get; }

	/// <summary>Path relative to the repository root, with forward slashes.</summary>
	public string Rel { get; }

	public string Project { get; }

	public Layer Layer { get; }

	public Lexed Text { get; }

	public string Name => System.IO.Path.GetFileName(Path);

	public SrcFile(string path, string rel, string project, Layer layer, string text)
	{
		Path = path;
		Rel = rel;
		Project = project;
		Layer = layer;
		Text = Lexer.Lex(text);
	}

	public override string ToString() => Rel;
}

/// <summary>The repository as the guards see it.</summary>
internal static class Repo
{
	private static string _root;

	private static List<SrcFile> _src;

	private static readonly object Gate = new object();

	public static string Root
	{
		get
		{
			if (_root == null)
			{
				string d = AppContext.BaseDirectory;
				while (d != null && !File.Exists(System.IO.Path.Combine(d, "Terrain.sln")))
				{
					d = System.IO.Path.GetDirectoryName(d);
				}
				_root = d ?? throw new InvalidOperationException("repository root not found");
			}
			return _root;
		}
	}

	public static string Full(string rel) => System.IO.Path.Combine(Root, rel.Replace('/', System.IO.Path.DirectorySeparatorChar));

	public static bool Exists(string rel) => File.Exists(Full(rel));

	public static string Read(string rel) => File.ReadAllText(Full(rel), Encoding.UTF8);

	/// <summary>The projects under src/ (directory names such as Terra.Core), in a stable order.</summary>
	public static IReadOnlyList<string> Projects()
	{
		return Directory.GetDirectories(Full("src")).Select(System.IO.Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToList();
	}

	private static Layer LayerOf(string project)
	{
		string proj = Full("src/" + project + "/" + project + ".csproj");
		string text = File.Exists(proj) ? File.ReadAllText(proj) : "";
		if (project == "Terra.Cli")
		{
			return Layer.Cli;
		}
		if (text.Contains("RhinoCommon") || text.Contains("Terra.Rhino.csproj") || text.Contains("Terra.UI.csproj") || text.Contains("Eto.") || project == "Terra.Rhino" || project == "Terra.Plugin" || project == "Terra.UI" || project == "Terra.Gh")
		{
			return Layer.Rhino;
		}
		return Layer.Library;
	}

	/// <summary>Every .cs file under src/ (bin and obj left out).</summary>
	public static IReadOnlyList<SrcFile> Src
	{
		get
		{
			lock (Gate)
			{
				if (_src == null)
				{
					List<SrcFile> list = new List<SrcFile>();
					foreach (string project in Projects())
					{
						Layer layer = LayerOf(project);
						string dir = Full("src/" + project);
						foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
						{
							string rel = System.IO.Path.GetRelativePath(Root, f).Replace('\\', '/');
							if (rel.Contains("/obj/") || rel.Contains("/bin/"))
							{
								continue;
							}
							list.Add(new SrcFile(f, rel, project, layer, File.ReadAllText(f, Encoding.UTF8)));
						}
					}
					_src = list;
				}
				return _src;
			}
		}
	}

	public static IEnumerable<SrcFile> In(Layer layer) => Src.Where(f => f.Layer == layer);

	public static IEnumerable<SrcFile> Libraries => In(Layer.Library);

	public static IEnumerable<SrcFile> RhinoLayer => In(Layer.Rhino);

	public static IEnumerable<SrcFile> Project(string name) => Src.Where(f => f.Project == name);
}

/// <summary>One comment of a file.</summary>
internal sealed class CommentInfo
{
	public int Line { get; set; }

	/// <summary>The text after the two slashes (a documentation comment starts with a third one).</summary>
	public string Text { get; set; }

	public bool IsDoc => Text.StartsWith("/", StringComparison.Ordinal);

	/// <summary>The code that stands before the comment on the same line, strings blanked.</summary>
	public string CodeBefore { get; set; }
}

/// <summary>A file with its comments and string contents separated from the code. All views have the length of the source, so an index in one is an index in all.</summary>
internal sealed class Lexed
{
	public string Raw { get; set; }

	/// <summary>Comments and the contents of string and character literals replaced by spaces (newlines kept).</summary>
	public string Code { get; set; }

	/// <summary>Comments replaced by spaces; string literals kept.</summary>
	public string Literal { get; set; }

	public List<CommentInfo> Comments { get; } = new List<CommentInfo>();

	public int LineOf(int index)
	{
		int line = 1;
		for (int i = 0; i < index && i < Raw.Length; i++)
		{
			if (Raw[i] == '\n')
			{
				line++;
			}
		}
		return line;
	}

	public string[] CodeLines => Code.Split('\n');

	public string[] RawLines => Raw.Split('\n');
}

/// <summary>A small C# lexer: it knows line and block comments, ordinary, verbatim, interpolated and raw strings and character literals, which is all the guards need to stop being fooled by "//" or "{" inside a string.</summary>
internal static class Lexer
{
	public static Lexed Lex(string text)
	{
		Lexed r = new Lexed { Raw = text };
		StringBuilder code = new StringBuilder(text.Length);
		StringBuilder lit = new StringBuilder(text.Length);
		int i = 0;
		int line = 1;
		int lineStart = 0;
		int n = text.Length;
		void Both(char c, char codeChar)
		{
			code.Append(codeChar);
			lit.Append(c);
		}
		void Newline()
		{
			code.Append('\n');
			lit.Append('\n');
			line++;
		}
		while (i < n)
		{
			char c = text[i];
			if (c == '\n')
			{
				Newline();
				i++;
				lineStart = i;
				continue;
			}
			if (c == '\r')
			{
				Both(c, c);
				i++;
				continue;
			}
			if (c == '/' && i + 1 < n && text[i + 1] == '/')
			{
				int e = text.IndexOf('\n', i);
				if (e < 0)
				{
					e = n;
				}
				string body = text.Substring(i + 2, e - i - 2).TrimEnd('\r');
				string before = code.ToString(code.Length - (i - lineStart), i - lineStart);
				r.Comments.Add(new CommentInfo { Line = line, Text = body, CodeBefore = before });
				for (int k = i; k < e; k++)
				{
					Both(text[k], text[k] == '\r' ? '\r' : ' ');
				}
				i = e;
				continue;
			}
			if (c == '/' && i + 1 < n && text[i + 1] == '*')
			{
				int e = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
				e = e < 0 ? n : e + 2;
				for (int k = i; k < e; k++)
				{
					if (text[k] == '\n')
					{
						Newline();
						lineStart = k + 1;
					}
					else
					{
						Both(text[k], text[k] == '\r' ? '\r' : ' ');
					}
				}
				i = e;
				continue;
			}
			if (c == '\'')
			{
				// character literal: 'a', '\n', '\'' , '\\', '\u0041'
				int k = i + 1;
				if (k < n && text[k] == '\\')
				{
					k += 2;
					while (k < n && text[k] != '\'' && text[k] != '\n')
					{
						k++;
					}
				}
				else
				{
					k += 1;
				}
				if (k < n && text[k] == '\'')
				{
					code.Append('\'');
					lit.Append('\'');
					for (int q = i + 1; q < k; q++)
					{
						code.Append(' ');
						lit.Append(text[q]);
					}
					code.Append('\'');
					lit.Append('\'');
					i = k + 1;
					continue;
				}
				Both(c, c);
				i++;
				continue;
			}
			// string literals, with their prefixes
			if (c == '"' || ((c == '$' || c == '@') && IsStringStart(text, i)))
			{
				int k = i;
				bool verbatim = false;
				bool interpolated = false;
				int dollars = 0;
				while (k < n && (text[k] == '$' || text[k] == '@'))
				{
					if (text[k] == '@')
					{
						verbatim = true;
					}
					else
					{
						interpolated = true;
						dollars++;
					}
					k++;
				}
				// k is at the opening quote
				int quotes = 0;
				while (k + quotes < n && text[k + quotes] == '"')
				{
					quotes++;
				}
				bool raw = quotes >= 3;
				int open = k;
				for (int q = i; q < k + (raw ? quotes : 1); q++)
				{
					Both(text[q], text[q]);
				}
				int p = k + (raw ? quotes : 1);
				if (raw)
				{
					string closer = new string('"', quotes);
					int e = text.IndexOf(closer, p, StringComparison.Ordinal);
					e = e < 0 ? n : e;
					for (int q = p; q < e; q++)
					{
						if (text[q] == '\n')
						{
							Newline();
							lineStart = q + 1;
						}
						else
						{
							lit.Append(text[q]);
							code.Append(text[q] == '\r' ? '\r' : ' ');
						}
					}
					for (int q = e; q < Math.Min(n, e + quotes); q++)
					{
						Both(text[q], text[q]);
					}
					i = Math.Min(n, e + quotes);
					continue;
				}
				while (p < n)
				{
					char ch = text[p];
					if (ch == '\n')
					{
						if (!verbatim)
						{
							break; // unterminated: recover at the line end
						}
						Newline();
						p++;
						lineStart = p;
						continue;
					}
					if (verbatim && ch == '"')
					{
						if (p + 1 < n && text[p + 1] == '"')
						{
							lit.Append("\"\"");
							code.Append("  ");
							p += 2;
							continue;
						}
						break;
					}
					if (!verbatim && ch == '\\' && p + 1 < n)
					{
						lit.Append(ch).Append(text[p + 1]);
						code.Append("  ");
						p += 2;
						continue;
					}
					if (!verbatim && ch == '"')
					{
						break;
					}
					if (interpolated && ch == '{')
					{
						if (p + 1 < n && text[p + 1] == '{')
						{
							lit.Append("{{");
							code.Append("  ");
							p += 2;
							continue;
						}
						// a hole: code up to the matching brace; strings inside it are blanked like any other
						int depth = 1;
						Both(ch, ch);
						p++;
						while (p < n && depth > 0)
						{
							char h = text[p];
							if (h == '"')
							{
								int e = p + 1;
								while (e < n && text[e] != '"' && text[e] != '\n')
								{
									e += (text[e] == '\\') ? 2 : 1;
								}
								code.Append('"');
								lit.Append('"');
								for (int q = p + 1; q < Math.Min(e, n); q++)
								{
									code.Append(' ');
									lit.Append(text[q]);
								}
								if (e < n && text[e] == '"')
								{
									code.Append('"');
									lit.Append('"');
									e++;
								}
								p = e;
								continue;
							}
							if (h == '\n')
							{
								if (!verbatim)
								{
									break;
								}
								Newline();
								p++;
								lineStart = p;
								continue;
							}
							if (h == '{')
							{
								depth++;
							}
							else if (h == '}')
							{
								depth--;
							}
							Both(h, h);
							p++;
						}
						continue;
					}
					lit.Append(ch);
					code.Append(ch == '\r' ? '\r' : ' ');
					p++;
				}
				if (p < n && text[p] == '"')
				{
					Both('"', '"');
					p++;
				}
				i = p;
				continue;
			}
			Both(c, c);
			i++;
		}
		r.Code = code.ToString();
		r.Literal = lit.ToString();
		return r;
	}

	private static bool IsStringStart(string t, int i)
	{
		int k = i;
		while (k < t.Length && (t[k] == '$' || t[k] == '@'))
		{
			k++;
		}
		return k < t.Length && t[k] == '"' && k - i <= 3;
	}
}

/// <summary>Helpers over the lexed code: balanced calls, enclosing members.</summary>
internal static class CsScan
{
	/// <summary>The index just after the bracket that closes the one at <paramref name="open"/>, or -1.</summary>
	public static int Close(string code, int open)
	{
		char o = code[open];
		char c = o == '(' ? ')' : o == '{' ? '}' : o == '[' ? ']' : '>';
		int depth = 0;
		for (int i = open; i < code.Length; i++)
		{
			if (code[i] == o)
			{
				depth++;
			}
			else if (code[i] == c)
			{
				depth--;
				if (depth == 0)
				{
					return i + 1;
				}
			}
		}
		return -1;
	}

	/// <summary>Every call of <paramref name="callee"/> (text such as "Task.Run(" or ".AddOption(") with the span of its argument list.</summary>
	public static IEnumerable<(int Start, int ArgsStart, int ArgsEnd)> Calls(string code, string callee)
	{
		int i = 0;
		while ((i = code.IndexOf(callee, i, StringComparison.Ordinal)) >= 0)
		{
			int open = i + callee.Length - 1;
			if (callee[callee.Length - 1] != '(')
			{
				open = code.IndexOf('(', i + callee.Length - 1);
				if (open < 0)
				{
					yield break;
				}
			}
			int end = Close(code, open);
			if (end < 0)
			{
				yield break;
			}
			yield return (i, open + 1, end - 1);
			i += callee.Length;
		}
	}

	private static readonly string[] ControlWords = { "if", "for", "foreach", "while", "switch", "using", "lock", "catch", "fixed", "else", "try", "finally", "do", "checked", "unchecked", "new", "get", "set", "init", "add", "remove" };

	/// <summary>
	/// The brace blocks of a file that are bodies of methods, constructors, accessors or local functions (the header before the block has a parameter list and no "=>" or control keyword),
	/// outermost ones only, as (header start, body start, body end).
	/// </summary>
	public static List<(int HeaderStart, int BodyStart, int BodyEnd, string Header)> MethodBodies(string code)
	{
		List<(int, int, int, string)> list = new List<(int, int, int, string)>();
		int i = 0;
		int n = code.Length;
		int depthInMethod = 0;
		int methodEnd = -1;
		while (i < n)
		{
			if (code[i] == '{' && i > methodEnd)
			{
				int hs = i - 1;
				while (hs >= 0 && code[hs] != ';' && code[hs] != '{' && code[hs] != '}')
				{
					hs--;
				}
				string header = code.Substring(hs + 1, i - hs - 1).Trim();
				int end = Close(code, i);
				if (end < 0)
				{
					break;
				}
				if (IsMethodHeader(header))
				{
					list.Add((hs + 1, i, end, header));
					methodEnd = end;
					i = end;
					continue;
				}
			}
			i++;
		}
		return list;
	}

	public static bool IsMethodHeader(string header)
	{
		if (header.Length == 0 || header.Contains("=>") || header.Contains("="))
		{
			// "=" would be a field or property initialiser: ignore except default parameter values, which sit inside parentheses
			int paren = header.IndexOf('(');
			int eq = header.IndexOf('=');
			if (paren < 0 || (eq >= 0 && eq < paren))
			{
				return false;
			}
			if (header.Contains("=>") && header.IndexOf("=>", StringComparison.Ordinal) < paren)
			{
				return false;
			}
		}
		if (!header.Contains("(") || !header.TrimEnd().EndsWith(")") && !System.Text.RegularExpressions.Regex.IsMatch(header, @"\)\s*(:\s*(base|this)\s*\([^)]*\)|where\s+.+)?\s*$"))
		{
			return false;
		}
		string first = System.Text.RegularExpressions.Regex.Match(header, @"^[A-Za-z_]+").Value;
		if (Array.IndexOf(ControlWords, first) >= 0)
		{
			return false;
		}
		string lead = System.Text.RegularExpressions.Regex.Match(header, @"[A-Za-z_]+\s*\(").Value;
		string word = lead.Replace("(", "").Trim();
		if (word == "if" || word == "for" || word == "foreach" || word == "while" || word == "switch" || word == "using" || word == "lock" || word == "catch" || word == "fixed")
		{
			return false;
		}
		return true;
	}

	/// <summary>The text of the method body that contains <paramref name="index"/>, or the whole file when none does.</summary>
	public static string EnclosingMethod(string code, int index)
	{
		foreach (var b in MethodBodies(code))
		{
			if (index >= b.HeaderStart && index < b.BodyEnd)
			{
				return code.Substring(b.HeaderStart, b.BodyEnd - b.HeaderStart);
			}
		}
		return code;
	}
}
