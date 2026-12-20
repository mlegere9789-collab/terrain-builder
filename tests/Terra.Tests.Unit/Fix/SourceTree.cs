using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Tests.Fix;

/// <summary>Source-text access for the guards that cover the whole Rhino layer (Terra.Plugin and Terra.Gh are not compiled by the test project, so their files are read as text).</summary>
internal static class SourceTree
{
	public static string Root()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d ?? throw new InvalidOperationException("repository root not found");
	}

	public static string Path_(string relative) => Path.Combine(Root(), relative.Replace('/', Path.DirectorySeparatorChar));

	public static string Read(string relative) => File.ReadAllText(Path_(relative));

	public static IEnumerable<string> Files(string dir)
	{
		return Directory.GetFiles(Path_(dir), "*.cs", SearchOption.AllDirectories)
			.Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
			.OrderBy(f => f, StringComparer.Ordinal);
	}

	/// <summary>Every C# file of the Rhino layer: the plug-in, the Rhino shells, the dialogs and the Grasshopper components.</summary>
	public static IEnumerable<string> RhinoLayer()
	{
		foreach (string dir in new[] { "src/Terra.Plugin", "src/Terra.Rhino", "src/Terra.UI", "src/Terra.Gh" })
		{
			foreach (string f in Files(dir)) yield return f;
		}
	}

	/// <summary>The text of a file with comments and the contents of string literals blanked, so that patterns do not match prose.</summary>
	public static string Code(string file)
	{
		string text = File.ReadAllText(file);
		text = Regex.Replace(text, "/\\*.*?\\*/", m => new string(' ', 0), RegexOptions.Singleline | RegexOptions.CultureInvariant);
		var lines = text.Split('\n').Select(l =>
		{
			int i = IndexOfLineComment(l);
			return i >= 0 ? l.Substring(0, i) : l;
		});
		return string.Join("\n", lines);
	}

	private static int IndexOfLineComment(string line)
	{
		bool inString = false;
		for (int i = 0; i < line.Length - 1; i++)
		{
			char c = line[i];
			if (c == '\\' && inString) { i++; continue; }
			if (c == '"') inString = !inString;
			if (!inString && c == '/' && line[i + 1] == '/') return i;
		}
		return -1;
	}

	public static string Name(string file) => Path.GetFileName(file);
}
