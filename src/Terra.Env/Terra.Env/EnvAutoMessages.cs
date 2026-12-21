using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Env;

/// <summary>The messages of the automatic site data fetch (codes 1190 to 1192, fix round O). The wording lives in the message catalog (keys <c>msg.&lt;code&gt;.en|fixen|text|fix</c>).</summary>
public static class EnvAutoMessages
{
	public static readonly IReadOnlyDictionary<string, Severity> Codes = new Dictionary<string, Severity>
	{
		["I1190"] = Severity.Info,
		["W1191"] = Severity.Warn,
		["W1192"] = Severity.Warn
	};

	private static Msg Make(string code, string evidence, string arg)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg." + code + ".en", out string t) ? t : code;
		string fix = en.TryGetValue("msg." + code + ".fixen", out string f) ? f : "";
		return new Msg(code, Codes[code], string.Format(CultureInfo.InvariantCulture, text, arg), evidence ?? "", string.Format(CultureInfo.InvariantCulture, fix, arg));
	}

	/// <summary>Site data is fetched automatically after a build (the setting is on and the person allowed the internet).</summary>
	public static Msg AutoFetchStarted(string place)
	{
		return Make("I1190", place, place);
	}

	/// <summary>The automatic fetch did not run because the model has no known place.</summary>
	public static Msg AutoFetchNoPlace(string why)
	{
		return Make("W1191", why, why);
	}

	/// <summary>The automatic fetch stopped with an error; the build and the model are not affected.</summary>
	public static Msg AutoFetchFailed(string why)
	{
		return Make("W1192", why, why);
	}
}
