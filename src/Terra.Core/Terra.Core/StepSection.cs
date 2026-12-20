using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public sealed record StepSection(string Id, string TitleEn, string TitleFr, IReadOnlyList<string> Widgets, IReadOnlyList<SettingEntry> Common, IReadOnlyList<SettingEntry> More)
{
	public IEnumerable<string> Controls => Widgets.Concat(Common.Select((SettingEntry e) => e.Path)).Concat(More.Select((SettingEntry e) => e.Path));

	public string Title(bool french)
	{
		if (!french)
		{
			return TitleEn;
		}
		return TitleFr;
	}

	public string Title()
	{
		return Title(Localization.French);
	}
}
