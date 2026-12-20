using Rhino.UI;
using Terra.Core;

namespace Terra.Plugin;

/// <summary>
/// The one place that builds a <see cref="LocalizeStringPair"/> for a command-line option or a list value. Rhino accepts only letters and
/// digits in an option name and silently drops an option whose name has a space or a punctuation mark, so both halves (the English name and
/// the localised label) pass through <see cref="OptionNames.Compact"/>. Nothing else in the plug-in may call the constructor; a guard test enforces it.
/// </summary>
internal static class OptionPair
{
	/// <summary>The pair for an option or a list value: valid names in both languages, whatever text the catalog holds.</summary>
	public static LocalizeStringPair Of(string english, string label)
	{
		string en = OptionNames.Compact(english);
		string local = OptionNames.Compact(label, en);
		return new LocalizeStringPair(en, local);
	}

	/// <summary>The pair when the same name is used in both languages.</summary>
	public static LocalizeStringPair Of(string name)
	{
		return Of(name, name);
	}

	/// <summary>The pair that shows the current VALUE next to an option (for example the place name after "Place="). It is display text, not a name, so it is kept as it is.</summary>
	public static LocalizeStringPair Value(string english, string display)
	{
		return new LocalizeStringPair(english, display);
	}

	/// <summary>Raises a clear error when Rhino did not add an option (the Add* calls return 0 then), instead of showing a menu that silently lacks it.</summary>
	public static int Added(int index, string name)
	{
		if (index <= 0)
		{
			throw new System.InvalidOperationException("The command-line option \"" + name + "\" could not be added (Rhino returned 0; an option name may only hold letters and digits).");
		}
		return index;
	}
}
