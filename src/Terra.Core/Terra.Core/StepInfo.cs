using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public sealed record StepInfo(StepId Id, int Number, string TitleEn, string TitleFr, string HintEn, string HintFr, IReadOnlyList<StepSection> Sections)
{
	public string Shortcut => "Alt+" + Number.ToString(CultureInfo.InvariantCulture);

	public char Mnemonic => (char)(48 + Number);

	public IEnumerable<string> Controls => Sections.SelectMany((StepSection s) => s.Controls);

	public string Title(bool french)
	{
		if (!french)
		{
			return TitleEn;
		}
		return TitleFr;
	}

	public string Hint(bool french)
	{
		if (!french)
		{
			return HintEn;
		}
		return HintFr;
	}

	public string Title()
	{
		return Title(Localization.French);
	}

	public string Hint()
	{
		return Hint(Localization.French);
	}

	public string MnemonicLabel(bool french)
	{
		return "&" + Number + " " + Title(french);
	}
}
