using System.Collections.Generic;
using System.Linq;

namespace Terra.Materials;

/// <summary>The closed lists of the materials module as plain text lists, for the settings (dropdowns and validation in Terra.Core look them up here).</summary>
public static class MaterialChoices
{
	/// <summary>The ids of every material of the library.</summary>
	public static IReadOnlyList<string> MaterialIds()
	{
		return MaterialLibrary.All.Select(m => m.Id).ToList();
	}

	/// <summary>The ids of every sky of the sky set.</summary>
	public static IReadOnlyList<string> SkyIds()
	{
		return SkyLibrary.All.Select(s => s.Id).ToList();
	}

	/// <summary>The name of a material or sky in the language ("brick-red" becomes "Red brick" or "Brique rouge"); the id itself when it is unknown.</summary>
	public static string Label(string kind, string id, bool french)
	{
		if (kind == "sky")
		{
			SkySpec s = SkyLibrary.Find(id);
			return s == null ? id : s.Name(french);
		}
		PbrMaterial m = MaterialLibrary.Find(id);
		return m == null ? id : m.Name(french);
	}
}
