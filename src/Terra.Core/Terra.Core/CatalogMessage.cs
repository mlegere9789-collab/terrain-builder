using System.Collections.Generic;
using System.Globalization;

namespace Terra.Core;

/// <summary>
/// Builds a message whose English text and fix are in the message catalog (<c>msg.CODE.en</c>, <c>msg.CODE.fixen</c>; the French is <c>msg.CODE.text</c> and <c>msg.CODE.fix</c>), so that the wording lives in the string tables
/// only and <see cref="MessageLocalization"/> finds the French by matching the English text it is given.
/// </summary>
public static class CatalogMessage
{
	public static Msg Make(string code, Severity severity, params object[] args)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg." + code + ".en", out string t) ? t : code;
		string fix = en.TryGetValue("msg." + code + ".fixen", out string f) ? f : "";
		string[] a = new string[args.Length];
		for (int i = 0; i < args.Length; i++)
		{
			a[i] = args[i] is double d ? d.ToString("0.##", CultureInfo.InvariantCulture) : System.Convert.ToString(args[i], CultureInfo.InvariantCulture) ?? "";
		}
		return new Msg(code, severity, string.Format(CultureInfo.InvariantCulture, text, (object[])a), "", string.Format(CultureInfo.InvariantCulture, fix, (object[])a));
	}
}
