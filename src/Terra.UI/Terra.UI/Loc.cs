using System.Collections.Generic;
using Terra.Core;

namespace Terra.UI;

public static class Loc
{
	public static bool French
	{
		get
		{
			return Localization.French;
		}
		set
		{
			Localization.French = value;
		}
	}

	public static IEnumerable<string> Keys => Localization.Keys;

	public static bool Complete => Localization.Complete;

	public static string T(string key)
	{
		return Localization.T(key);
	}

	public static string F(string key, params object[] args)
	{
		return Localization.F(key, args);
	}
}
