using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Render;

/// <summary>Message 1225 (fix round R, QC-8 m7): a render option typed on the command line is outside its range. Its wording is in the message catalog (msg.E1225.*).</summary>
public static class RenderOptionMessages
{
	public static Msg E1225(string option, double value, double low, double high)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg.E1225.en", out string t) ? t : "E1225";
		string fix = en.TryGetValue("msg.E1225.fixen", out string f) ? f : "";
		string[] a = { option, N(value), N(low), N(high) };
		return new Msg("E1225", Severity.Block, string.Format(CultureInfo.InvariantCulture, text, (object[])a), "", string.Format(CultureInfo.InvariantCulture, fix, (object[])a));
	}

	private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
