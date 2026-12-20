using System.Collections.Generic;

namespace Terra.Core;

public sealed record MoreGroup(string Id, string TitleEn, string TitleFr, IReadOnlyList<SettingEntry> Entries)
{
	public string Title(bool french)
	{
		if (!french)
		{
			return TitleEn;
		}
		return TitleFr;
	}
}
