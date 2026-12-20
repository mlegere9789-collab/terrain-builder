using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class AuditPlain
{
	public static IReadOnlyList<string> Ids { get; } = (from i in Enumerable.Range(1, 24)
		select "A-" + i.ToString("00", CultureInfo.InvariantCulture)).ToArray();


	private static string T(bool fr, string key)
	{
		if (!Localization.Table(fr ? "fr" : "en").TryGetValue(key, out string value) || value.Length <= 0)
		{
			if (!Localization.Table("en").TryGetValue(key, out string value2))
			{
				return "";
			}
			return value2;
		}
		return value;
	}

	private static bool Has(string key)
	{
		return Localization.Table("en").ContainsKey(key);
	}

	public static string Meaning(string id, bool french)
	{
		if (!Has("audit.plain." + id + ".what"))
		{
			return "";
		}
		return T(french, "audit.plain." + id + ".what");
	}

	public static string Result(string id, string status, bool french)
	{
		string text = (status ?? "").ToLowerInvariant();
		bool flag;
		switch (text)
		{
		case "pass":
		case "warn":
		case "block":
		case "info":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			text = "info";
		}
		string key = "audit.plain." + id + "." + text;
		if (!Has(key))
		{
			return T(french, "audit.plain.generic." + text);
		}
		return T(french, key);
	}

	public static bool HasSpecific(string id, string status)
	{
		return Has("audit.plain." + id + "." + (status ?? "").ToLowerInvariant());
	}

	public static string Subject(string name)
	{
		string text = name ?? "";
		int num = text.LastIndexOf(": ", StringComparison.Ordinal);
		if (num >= 0)
		{
			string text2 = text;
			int num2 = num + 2;
			return text2.Substring(num2, text2.Length - num2).Trim();
		}
		string[] array = new string[2] { "Missing tile ", "Seam outlier " };
		foreach (string text3 in array)
		{
			if (text.StartsWith(text3, StringComparison.Ordinal))
			{
				string text2 = text;
				int length = text3.Length;
				return text2.Substring(length, text2.Length - length).Trim();
			}
		}
		return "";
	}

	public static string RowText(string id, string status, string name, string? handledLabel, bool french)
	{
		string text = Subject(name);
		string text2 = ((text.Length > 0) ? (" (" + text + ")") : "");
		if (!string.IsNullOrEmpty(handledLabel))
		{
			return string.Format(CultureInfo.InvariantCulture, T(french, "audit.handled"), handledLabel) + text2;
		}
		return Result(id, status, french) + text2;
	}

	public static string Headline(int blocks, int warns, int checks, bool french)
	{
		if (blocks > 0)
		{
			return string.Format(CultureInfo.InvariantCulture, T(french, "audit.head.block"), blocks, warns);
		}
		if (warns > 0)
		{
			return string.Format(CultureInfo.InvariantCulture, T(french, "audit.head.warn"), warns);
		}
		return string.Format(CultureInfo.InvariantCulture, T(french, "audit.passed"), checks);
	}

	public static string Line(int blocks, int warns, int checks, bool french)
	{
		if (blocks > 0)
		{
			if (french)
			{
				return $"{blocks} problème{((blocks > 1) ? "s" : "")} à résoudre - à examiner";
			}
			return $"{blocks} problem{((blocks > 1) ? "s" : "")} to solve - review";
		}
		if (warns > 0)
		{
			if (french)
			{
				return $"{warns} remarque{((warns > 1) ? "s" : "")} - à examiner";
			}
			return $"{warns} note{((warns > 1) ? "s" : "")} - review";
		}
		return string.Format(CultureInfo.InvariantCulture, T(french, "audit.passed"), checks);
	}

	public static int CheckCount(IEnumerable<string> ids)
	{
		HashSet<string> hashSet = new HashSet<string>(Ids, StringComparer.Ordinal);
		return ids.Where(hashSet.Contains).Distinct<string>(StringComparer.Ordinal).Count();
	}
}
