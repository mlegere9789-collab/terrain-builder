using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Env;

/// <summary>
/// The messages of the site data module (codes 1050 to 1059). The wording lives in the message catalog (English and French, keys
/// <c>msg.&lt;code&gt;.en|fixen|text|fix</c>); this class only picks the code and fills in the values.
/// </summary>
public static class EnvMessages
{
	/// <summary>Every code of the module with its severity.</summary>
	public static readonly IReadOnlyDictionary<string, Severity> Codes = new Dictionary<string, Severity>
	{
		["E1050"] = Severity.Block,
		["E1051"] = Severity.Block,
		["E1052"] = Severity.Block,
		["E1053"] = Severity.Block,
		["E1054"] = Severity.Block,
		["E1055"] = Severity.Block,
		["W1056"] = Severity.Warn,
		["W1057"] = Severity.Warn,
		["W1058"] = Severity.Warn,
		["I1059"] = Severity.Info
	};

	internal static Msg Make(string code, string evidence, params object[] args)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg." + code + ".en", out string t) ? t : code;
		string fix = en.TryGetValue("msg." + code + ".fixen", out string f) ? f : "";
		string[] a = new string[args.Length];
		for (int i = 0; i < args.Length; i++)
		{
			a[i] = Convert.ToString(args[i], CultureInfo.InvariantCulture);
		}
		return new Msg(code, Codes[code], string.Format(CultureInfo.InvariantCulture, text, (object[])a), evidence ?? "", string.Format(CultureInfo.InvariantCulture, fix, (object[])a));
	}

	/// <summary>The service needs the internet and online use is not allowed.</summary>
	public static Msg NoConsent(string provider, string host)
	{
		return Make("E1050", host, provider, host);
	}

	/// <summary>Offline mode is on and there is no saved copy.</summary>
	public static Msg Offline(string topic)
	{
		return Make("E1051", topic, topic);
	}

	public static Msg BadData(string provider, string why)
	{
		return Make("E1052", provider, provider, why);
	}

	public static Msg BadPlace(string why)
	{
		return Make("E1053", "", why);
	}

	public static Msg NetworkFailure(string provider, string why)
	{
		return Make("E1054", provider, provider, why);
	}

	public static Msg Refused(string why)
	{
		return Make("E1055", "", why);
	}

	public static Msg StaleCopy(string topic, string date, string why)
	{
		return Make("W1056", topic, topic, date, why);
	}

	public static Msg ZoneGuess(string zone, double km)
	{
		return Make("W1057", zone, zone, km.ToString("F0", CultureInfo.InvariantCulture));
	}

	public static Msg Partial(string list)
	{
		return Make("W1058", "", list);
	}

	public static Msg Summary(int network, int cached, int missing)
	{
		return Make("I1059", "", network, cached, missing);
	}

	/// <summary>The text of a message in a chosen language, without reading or changing the interface language of the moment (reports must be the same whatever it is).</summary>
	public static string Format(Msg m, bool french)
	{
		string text = m.Text;
		string fix = m.Fix;
		string evidence = m.Evidence;
		if (french)
		{
			IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
			IReadOnlyDictionary<string, string> en = Localization.Table("en");
			for (int i = 1; i < 20; i++)
			{
				string sfx = i == 1 ? "" : "#" + i.ToString(CultureInfo.InvariantCulture);
				if (!en.TryGetValue("msg." + m.Code + ".en" + sfx, out string template))
				{
					break;
				}
				if (!fr.TryGetValue("msg." + m.Code + ".text" + sfx, out string frTemplate))
				{
					continue;
				}
				System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(m.Text, "^" + System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Escape(template), "\\\\\\{(\\d+)\\}", "(?<n$1>.*?)") + "$", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
				if (!match.Success)
				{
					continue;
				}
				if (m.Code == "E1051" || m.Code == "W1056")
				{
					string word = match.Groups["n0"].Value;
					string key = "env.topic." + word;
					if (word.Length > 0 && fr.ContainsKey(key))
					{
						text = System.Text.RegularExpressions.Regex.Replace(frTemplate, "\\{0\\}", fr[key].Replace("$", "$$"));
						text = System.Text.RegularExpressions.Regex.Replace(text, "\\{(\\d+)\\}", (System.Text.RegularExpressions.Match x) => match.Groups["n" + x.Groups[1].Value].Success ? match.Groups["n" + x.Groups[1].Value].Value : x.Value);
						fix = m.Fix;
						if (fr.TryGetValue("msg." + m.Code + ".fix" + sfx, out string ff2) && ff2.Length > 0)
						{
							fix = ff2;
						}
						evidence = fr[key];
						break;
					}
				}
				text = System.Text.RegularExpressions.Regex.Replace(frTemplate, "\\{(\\d+)\\}", (System.Text.RegularExpressions.Match x) => match.Groups["n" + x.Groups[1].Value].Success ? match.Groups["n" + x.Groups[1].Value].Value : x.Value);
				string fixEn = en.TryGetValue("msg." + m.Code + ".fixen" + sfx, out string fe) ? fe : "";
				if (fr.TryGetValue("msg." + m.Code + ".fix" + sfx, out string ff) && ff.Length > 0)
				{
					fix = System.Text.RegularExpressions.Regex.Replace(ff, "\\{(\\d+)\\}", (System.Text.RegularExpressions.Match x) => match.Groups["n" + x.Groups[1].Value].Success ? match.Groups["n" + x.Groups[1].Value].Value : x.Value);
				}
				break;
			}
		}
		string sev = french ? (m.Severity == Severity.Info ? "INFO" : (m.Severity == Severity.Warn ? "AVERTISSEMENT" : "BLOCAGE")) : m.Severity.ToString().ToUpperInvariant();
		return "[" + m.Code + " " + sev + "] " + text + (evidence.Length > 0 ? " (" + evidence + ")" : "") + (fix.Length > 0 ? (french ? " Correction : " : " Fix: ") + fix : "");
	}
}
