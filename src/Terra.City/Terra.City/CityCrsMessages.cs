using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.City;

/// <summary>Messages 1221 and 1222 (fix round R, QC-8 M9): a typed coordinate system that replaced the one of a file, and one that is not a known code. Their wording is in the message catalog.</summary>
public static class CityCrsMessages
{
	private static Msg Make(string code, Severity severity, string evidence, params string[] args)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg." + code + ".en", out string t) ? t : code;
		string fix = en.TryGetValue("msg." + code + ".fixen", out string f) ? f : "";
		return new Msg(code, severity, string.Format(CultureInfo.InvariantCulture, text, (object[])args), evidence, string.Format(CultureInfo.InvariantCulture, fix, (object[])args));
	}

	/// <summary>The coordinate system that was typed (for example --crs) is not a known code (QC-8 M9: it used to answer "no coordinate system", as if nothing had been typed).</summary>
	public static Msg UnknownCrs(string typed)
	{
		return Make("E1222", Severity.Block, typed, typed);
	}

	/// <summary>The file has a coordinate system of its own and a different one was typed: the typed one is used (QC-8 M9).</summary>
	public static Msg CrsOverridden(string fileCrs, string typed)
	{
		return Make("W1221", Severity.Warn, typed, fileCrs, typed);
	}

}
