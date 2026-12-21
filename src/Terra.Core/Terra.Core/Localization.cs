using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Terra.Core;

public static class Localization
{
	private static readonly Lazy<IReadOnlyDictionary<string, string>> En = new Lazy<IReadOnlyDictionary<string, string>>(() => Load("en"));

	private static readonly Lazy<IReadOnlyDictionary<string, string>> Fr = new Lazy<IReadOnlyDictionary<string, string>>(() => Load("fr"));

	private static readonly Dictionary<string, Dictionary<string, string>> Extra = new Dictionary<string, Dictionary<string, string>>();

	public static bool French { get; set; }

	public static IEnumerable<string> Keys => En.Value.Keys;

	public static bool Complete
	{
		get
		{
			if (En.Value.All<KeyValuePair<string, string>>((KeyValuePair<string, string> kv) => Fr.Value.TryGetValue(kv.Key, out string value) && (value.Length > 0 || kv.Value.Length == 0)))
			{
				return Fr.Value.Keys.All(En.Value.ContainsKey);
			}
			return false;
		}
	}

	private static IReadOnlyDictionary<string, string> Load(string lang)
	{
		using Stream utf8Json = typeof(Localization).Assembly.GetManifestResourceStream("Terra.Strings.Strings." + lang + ".json") ?? throw new InvalidOperationException("Missing string resource " + lang);
		return JsonSerializer.Deserialize<Dictionary<string, string>>(utf8Json);
	}

	public static IReadOnlyDictionary<string, string> Table(string lang)
	{
		if (!(lang == "fr"))
		{
			return En.Value;
		}
		return Fr.Value;
	}

	public static string T(string key)
	{
		if (French && Fr.Value.TryGetValue(key, out string value) && value.Length > 0)
		{
			return value;
		}
		if (!En.Value.TryGetValue(key, out string value2))
		{
			return key;
		}
		return value2;
	}

	public static string F(string key, params object[] args)
	{
		// the numbers of a sentence follow the language of the run (French: "110\u00a0000", "1,8"; English: "110,000", "1.8") and never the culture of the computer
		return Plurals.Resolve(string.Format(FrFormat.RunCulture, T(key), args), French);
	}
}
