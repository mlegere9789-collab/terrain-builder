using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.Core;

/// <summary>
/// The words of the live progress line of a build (QC-4 M-3): the stage ids the pipeline reports ("ingest", "audit", "verify" ...) become words in the language of the person, and the line
/// "stage 40 %, about 12 s left (Esc cancels)" is built from the string table. An id with no word is shown as it is.
/// </summary>
public static class StageText
{
	private static readonly Regex Counter = new Regex(@"^(?<base>.*?)(?<n> \(\d+/\d+\))$", RegexOptions.CultureInvariant);

	/// <summary>The key of the word of a stage id.</summary>
	public static string KeyOf(string stage)
	{
		return "stage." + (stage ?? "").Trim().Replace(' ', '_');
	}

	public static string Label(string stage)
	{
		if (string.IsNullOrEmpty(stage))
		{
			return "";
		}
		Match counter = Counter.Match(stage);
		if (counter.Success)
		{
			return Label(counter.Groups["base"].Value) + counter.Groups["n"].Value;
		}
		if (stage.StartsWith("LOD ", StringComparison.Ordinal))
		{
			int colon = stage.IndexOf(": ", StringComparison.Ordinal);
			if (colon > 0)
			{
				return stage.Substring(0, colon + 2) + Label(stage.Substring(colon + 2));
			}
		}
		string key = KeyOf(stage);
		string word = Localization.T(key);
		return word == key ? stage : word;
	}

	/// <summary>The progress line: the stage, the percentage, the time left once it can be estimated, and how to cancel.</summary>
	public static string Line(string stage, double fraction, double elapsedSeconds)
	{
		int percent = (int)(fraction * 100.0);
		string left = "";
		if (fraction > 0.05 && fraction < 0.999)
		{
			int seconds = Math.Max(1, (int)Math.Round(elapsedSeconds * (1.0 - fraction) / fraction));
			left = Localization.F("build.progress.left", seconds.ToString(CultureInfo.InvariantCulture));
		}
		return Localization.F("build.progress.line", Label(stage), percent.ToString(CultureInfo.InvariantCulture), left);
	}
}
