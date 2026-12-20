using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

/// <summary>What the command TerrainSettings does and offers: one place that the command, the documents and the tests all read (QC-4 M-1).</summary>
public static class SettingsCommandModel
{
	/// <summary>Interactive run: the searchable list of every setting opens at once. Scripted run (a leading dash, a macro): the option menu, so that a script can pick an option by name.</summary>
	public enum Entry
	{
		SearchableList,
		OptionMenu
	}

	/// <summary>The English names of the options of the option menu (letters and digits; each has the label cmd.opt.&lt;Name&gt; in both languages).</summary>
	public static readonly IReadOnlyList<string> MenuOptions = new[] { "AllSettings", "SavePreset", "LoadPreset", "ResetDefaults", "Log", "LogLevel", "LogRedact", "ExportPreset", "ImportPreset", "TextSize", "Language" };

	/// <summary>The words a document may use for the things TerrainSettings does, with the option that provides each; the document test checks that every one it names exists.</summary>
	public static readonly IReadOnlyDictionary<string, string> NamedThings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["Log"] = "Log",
		["LogLevel"] = "LogLevel",
		["LogRedact"] = "LogRedact",
		["TextSize"] = "TextSize",
		["Language"] = "Language",
		["SavePreset"] = "SavePreset",
		["LoadPreset"] = "LoadPreset",
		["ExportPreset"] = "ExportPreset",
		["ImportPreset"] = "ImportPreset",
		["ResetDefaults"] = "ResetDefaults",
		["AllSettings"] = "AllSettings"
	};

	/// <summary>Whether the command opens the list (interactive) or the option menu (scripted).</summary>
	public static Entry Decide(bool scripted)
	{
		return scripted ? Entry.OptionMenu : Entry.SearchableList;
	}

	/// <summary>True: the list the command opens has a search box that finds a setting by a word of its name, its label or its tip in either language.</summary>
	public static bool ListHasSearch => true;

	/// <summary>The paths of the settings that match what the person typed, in the language of the list: the ranked search of the wizard (English and French words, accents ignored, keywords and tips) and the plain "contains" test on the path.</summary>
	public static ISet<string> MatchingPaths(string query, bool french)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string q = (query ?? "").Trim();
		if (q.Length == 0)
		{
			return set;
		}
		foreach (SearchHit hit in SettingsSearch.Search(q, 0, french))
		{
			set.Add(hit.Path);
		}
		foreach (JobOption o in JobOptions.All)
		{
			if (o.Path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				set.Add(o.Path);
			}
		}
		return set;
	}
}

/// <summary>The language the plug-in speaks: Rhino's own (French Rhino means French), or a choice stored with the plug-in's settings (TerrainSettings, Language).</summary>
public static class LanguagePreference
{
	/// <summary>Rhino's language identifier for French (1036 = fr-FR).</summary>
	public const int RhinoFrench = 1036;

	public const string Auto = "auto";

	public const string English = "en";

	public const string French = "fr";

	/// <summary>The three stored values, in the order of the menu.</summary>
	public static readonly IReadOnlyList<string> Choices = new[] { Auto, English, French };

	/// <summary>The stored value for any text: anything unknown is "auto".</summary>
	public static string Normalize(string? stored)
	{
		string s = (stored ?? "").Trim().ToLowerInvariant();
		if (s == English || s == "english" || s == "anglais")
		{
			return English;
		}
		if (s == French || s == "francais" || s == "français" || s == "french")
		{
			return French;
		}
		return Auto;
	}

	/// <summary>True when the plug-in's texts are French: the choice, or Rhino's language when the choice is "auto".</summary>
	public static bool IsFrench(string? stored, int rhinoLanguageId)
	{
		string n = Normalize(stored);
		if (n == French)
		{
			return true;
		}
		if (n == English)
		{
			return false;
		}
		return rhinoLanguageId == RhinoFrench;
	}

	/// <summary>The string-table key of the label of a choice.</summary>
	public static string LabelKey(string choice)
	{
		return "settings.language." + Normalize(choice);
	}

}
