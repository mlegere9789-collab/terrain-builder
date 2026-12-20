using System;
using System.IO;
using Rhino.ApplicationSettings;
using Terra.Core;

namespace Terra.Plugin;

internal static class Help
{
	public static bool French => AppearanceSettings.LanguageIdentifier == 1036;

	public static string Open(string? topic = null)
	{
		string text = (French ? "fr" : "en");
		string text2 = Path.Combine(Path.GetTempPath(), $"terrain-manual-{text}-{Terra.Core.ProductVersion.Short}.html");
		File.WriteAllText(text2, Manual.BuildHtml(text, Terra.Core.ProductVersion.Short));
		string value;
		string text3 = ((topic != null && Manual.Topics.TryGetValue(topic, out value)) ? value : (topic ?? ""));
		Ui.Open((text3.Length > 0) ? (new Uri(text2).AbsoluteUri + "#" + text3) : text2);
		return text2;
	}
}
