using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Localised names of the things figures can be (activities, species, poses ...).</summary>
public static class FigureLabels
{
	public static string Get(string key, string fallback, bool french)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table(french ? "fr" : "en");
		return t.TryGetValue(key, out string v) && v.Length > 0 ? v : fallback;
	}

	public static string Activity(FigureActivity a) => Get("fig.activity." + a, a.ToString(), Localization.French);

	public static string Species(AnimalSpecies s) => Get("fig.species." + s, s.ToString(), Localization.French);

	public static string Pose(AnimalPose p) => Get("fig.pose." + p, p.ToString(), Localization.French);

	public static string Enum<T>(string group, T value) where T : struct => Get("fig." + group + "." + value, value.ToString(), Localization.French);
}
