using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Core;

public static class ReleaseNotes
{
	/// <summary>The release notes in English.</summary>
	public static string Text => TextFor("en");

	/// <summary>The release notes in the language ("fr" or anything else for English).</summary>
	public static string TextFor(string lang)
	{
		string name = (lang == "fr") ? "Terra.RELEASE_NOTES.fr.md" : "Terra.RELEASE_NOTES.md";
		using Stream stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream(name);
		if (stream == null)
		{
			return "";
		}
		using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
		return streamReader.ReadToEnd();
	}

	/// <summary>The sections of the notes in file order: the heading line (without the two hashes) and the section text.</summary>
	public static IReadOnlyList<KeyValuePair<string, string>> Sections(string lang)
	{
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		string[] lines = TextFor(lang).Replace("\r\n", "\n").Split('\n');
		string heading = null;
		StringBuilder body = new StringBuilder();
		foreach (string line in lines)
		{
			if (line.StartsWith("## ", StringComparison.Ordinal))
			{
				if (heading != null)
				{
					list.Add(new KeyValuePair<string, string>(heading, body.ToString().Trim()));
				}
				heading = line.Substring(3).Trim();
				body.Clear();
			}
			else if (heading != null)
			{
				body.AppendLine(line);
			}
		}
		if (heading != null)
		{
			list.Add(new KeyValuePair<string, string>(heading, body.ToString().Trim()));
		}
		return list;
	}

	/// <summary>The version a heading belongs to: its first word (for example 1.0.1 for "1.0.1: Trees and lawns").</summary>
	public static string VersionOf(string heading)
	{
		int cut = 0;
		while (cut < heading.Length && (char.IsDigit(heading[cut]) || heading[cut] == '.'))
		{
			cut++;
		}
		return heading.Substring(0, cut).TrimEnd('.');
	}

	/// <summary>Every section of one version (all of them, in file order), each with its heading, as text to print.</summary>
	public static string ForVersion(string version, string lang)
	{
		StringBuilder sb = new StringBuilder();
		foreach (KeyValuePair<string, string> s in Sections(lang))
		{
			if (VersionOf(s.Key) == version)
			{
				sb.Append("## ").Append(s.Key).Append('\n').Append(s.Value).Append("\n\n");
			}
		}
		return sb.ToString().Trim();
	}

	/// <summary>The versions that have notes, newest (file order) first.</summary>
	public static IReadOnlyList<string> Versions(string lang)
	{
		return Sections(lang).Select((KeyValuePair<string, string> s) => VersionOf(s.Key)).Where((string v) => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();
	}

	public static string For(string version)
	{
		string text = ForVersion(version, "en");
		return (text.Length > 0) ? text : Text;
	}
}
