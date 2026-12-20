using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Geodesy;

/// <summary>What a coordinate-system box can say about the text typed in it.</summary>
public enum CrsCheckKind
{
	/// <summary>Nothing typed: the files' own coordinate system is used.</summary>
	Empty,
	/// <summary>A system Terra knows (code, name, alias, WKT or PROJ text).</summary>
	Valid,
	/// <summary>A code or text that is not in the registry and could not be read.</summary>
	Unknown,
	/// <summary>A valid EPSG definition whose projection method is not implemented yet.</summary>
	NotImplemented,
	/// <summary>Text that looks like a definition (WKT, PROJ) but could not be read.</summary>
	Unreadable
}

/// <summary>The result of <see cref="CrsChoices.Check"/>: the kind, the system's id and name when it is valid, the method for a not-implemented one, the library's message otherwise.</summary>
public sealed class CrsCheck
{
	public CrsCheckKind Kind { get; set; }

	public string Id { get; set; } = "";

	public string Name { get; set; } = "";

	public string Method { get; set; } = "";

	public string Message { get; set; } = "";

	public bool Acceptable => Kind == CrsCheckKind.Empty || Kind == CrsCheckKind.Valid;
}

/// <summary>One line of a coordinate-system drop-down: the code to store and the text to show.</summary>
public sealed record CrsListItem(string Id, string Label);

/// <summary>
/// The headless logic of the coordinate-system drop-down of the settings (QC-1 N-16): a search over the whole registry by words of the name or by code, with the
/// systems that fit the place first, and the check of what was typed (a code, a name, WKT or PROJ text). Nothing here depends on a country.
/// </summary>
public static class CrsChoices
{
	/// <summary>The suggestions for typed text: the registry's projected systems first, then geographic ones; a number is also tried as an EPSG code. Empty text gives nothing.</summary>
	public static IReadOnlyList<CrsListItem> Search(string typed, int max = 30)
	{
		string text = (typed ?? "").Trim();
		List<CrsListItem> result = new List<CrsListItem>();
		if (text.Length == 0 || max <= 0)
		{
			return result;
		}
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		string code = CrsRegistry.NormalizeCode(text);
		if (code != null && CrsRegistry.TryGet("EPSG:" + code, out ICrs exact))
		{
			result.Add(new CrsListItem(exact.Id, Label(exact.Id, exact.Name)));
			seen.Add(exact.Id);
		}
		string cleaned = text.StartsWith("EPSG:", StringComparison.OrdinalIgnoreCase) ? text.Substring(5).Trim() : text;
		IEnumerable<CrsInfo> found = CrsRegistry.Search(cleaned, 2000).Where((CrsInfo i) => i.Kind == CrsKind.Projected || i.Kind == CrsKind.Geographic);
		foreach (CrsInfo i in found.OrderBy((CrsInfo x) => x.Kind == CrsKind.Projected ? 0 : 1).ThenBy((CrsInfo x) => x.Id.Length).ThenBy((CrsInfo x) => x.Id, StringComparer.Ordinal))
		{
			if (result.Count >= max)
			{
				break;
			}
			if (seen.Add(i.Id))
			{
				result.Add(new CrsListItem(i.Id, Label(i.Id, i.Name)));
			}
		}
		return result;
	}

	/// <summary>"EPSG:32719  WGS 84 / UTM zone 19S".</summary>
	public static string Label(string id, string name)
	{
		return id + "  " + name;
	}

	/// <summary>The code in a drop-down line or the text as typed ("EPSG:32719  WGS 84 / UTM zone 19S" gives "EPSG:32719").</summary>
	public static string CodeOf(string text)
	{
		string t = (text ?? "").Trim();
		if (t.StartsWith("EPSG:", StringComparison.OrdinalIgnoreCase))
		{
			int i = 5;
			while (i < t.Length && char.IsDigit(t[i]))
			{
				i++;
			}
			if (i > 5 && (i == t.Length || char.IsWhiteSpace(t[i])))
			{
				return "EPSG:" + t.Substring(5, i - 5);
			}
		}
		return t;
	}

	/// <summary>Checks typed text: nothing (the files' own system), a system Terra knows, one that is valid but not implemented yet, or text that is not a coordinate system.</summary>
	public static CrsCheck Check(string typed)
	{
		string text = CodeOf(typed);
		if (text.Length == 0)
		{
			return new CrsCheck { Kind = CrsCheckKind.Empty };
		}
		try
		{
			ICrs crs = CrsParser.Parse(text);
			return new CrsCheck { Kind = CrsCheckKind.Valid, Id = crs.Id, Name = crs.Name };
		}
		catch (CrsException ex)
		{
			if (CrsRegistry.TryGetNotImplemented(text, out string name, out string method))
			{
				return new CrsCheck { Kind = CrsCheckKind.NotImplemented, Id = CrsRegistry.NormalizeCode(text) is string c ? "EPSG:" + c : text, Name = name, Method = method, Message = ex.Message };
			}
			bool looksLikeDefinition = text.StartsWith("+", StringComparison.Ordinal) || text.IndexOf('[') >= 0 || text.IndexOf("+proj=", StringComparison.Ordinal) >= 0;
			return new CrsCheck { Kind = looksLikeDefinition ? CrsCheckKind.Unreadable : CrsCheckKind.Unknown, Message = ex.Message };
		}
		catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is InvalidOperationException || ex is KeyNotFoundException)
		{
			return new CrsCheck { Kind = CrsCheckKind.Unreadable, Message = ex.Message };
		}
	}
}
