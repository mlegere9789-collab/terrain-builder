using System.Collections.Generic;
using System.Linq;
using Rhino.UI;

namespace Terra.Plugin;

/// <summary>
/// The option names of the commands: the name stays English letters and digits (it is what macros and scripts type), the label is the name in the language of Rhino
/// (string table keys cmd.opt.&lt;Name&gt;, letters and digits only so that the label can be typed too).
/// Names and list items are built by <see cref="OptionPair.Of(string, string)"/>, which compacts both halves to letters and digits; the value after a name is display text and goes through <see cref="OptionPair.Value"/>.
/// </summary>
internal static class CmdOpt
{
	public static string Label(string name)
	{
		string key = "cmd.opt." + name;
		string text = Terra.Core.Localization.T(key);
		if (text != key)
		{
			return text;
		}
		// a numbered option such as Item3 takes the label of Item
		int cut = name.Length;
		while (cut > 1 && char.IsDigit(name[cut - 1]))
		{
			cut--;
		}
		if (cut < name.Length)
		{
			string basic = Terra.Core.Localization.T("cmd.opt." + name.Substring(0, cut));
			if (basic != "cmd.opt." + name.Substring(0, cut))
			{
				return basic + name.Substring(cut);
			}
		}
		return name;
	}

	public static LocalizeStringPair Pair(string name)
	{
		return OptionPair.Of(name, Label(name));
	}

	/// <summary>The value shown after an option name ("Yes", "No", "none", "auto" and numbers): the word is localised, anything else is shown as it is.</summary>
	public static LocalizeStringPair Value(string english)
	{
		string e = english ?? "";
		string local;
		switch (e)
		{
			case "Yes":
				local = Terra.Core.Localization.T("cmd.yes");
				break;
			case "No":
				local = Terra.Core.Localization.T("cmd.no");
				break;
			case "none":
				local = Terra.Core.Localization.T("cmd.none");
				break;
			case "auto":
				local = Terra.Core.Localization.T("cmd.auto");
				break;
			default:
				local = e;
				break;
		}
		return OptionPair.Value(e, local);
	}

	/// <summary>The items of an option list, each with its label.</summary>
	public static IEnumerable<LocalizeStringPair> List(IEnumerable<string> names)
	{
		return names.Select(Pair).ToList();
	}
}
