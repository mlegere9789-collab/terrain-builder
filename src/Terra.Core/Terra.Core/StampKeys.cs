using System;
using System.Collections.Generic;

namespace Terra.Core;

public static class StampKeys
{
	public const string Job = "Terra.JobId";

	public const string Sources = "Terra.SourceHashes";

	public const string Mode = "Terra.Mode";

	public const string Error = "Terra.MaxError";

	public const string Rule = "Terra.DiagonalRule";

	public const string Exaggeration = "Terra.Exaggeration";

	public const string Status = "Terra.Verification";

	public const string Attribution = "Terra.Attribution";

	public const string Kind = "Terra.Kind";

	public static readonly string[] Required = new string[8] { "Terra.JobId", "Terra.SourceHashes", "Terra.Mode", "Terra.MaxError", "Terra.DiagonalRule", "Terra.Exaggeration", "Terra.Verification", "Terra.Attribution" };

	public const string Unknown = "unknown";

	public const string UnlinkedJob = "unlinked";

	public const string DefaultKind = "object";

	public static List<string> Missing(Func<string, string?> get)
	{
		List<string> list = new List<string>();
		string[] required = Required;
		foreach (string text in required)
		{
			if (string.IsNullOrEmpty(get(text)))
			{
				list.Add(text);
			}
		}
		if (string.IsNullOrEmpty(get("Terra.Kind")))
		{
			list.Add("Terra.Kind");
		}
		return list;
	}

	public static Dictionary<string, string> Complete(Func<string, string?> existing, IReadOnlyDictionary<string, string> stamp, string kind)
	{
		Func<string, string?> existing2 = existing;
		IReadOnlyDictionary<string, string> stamp2 = stamp;
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		string[] required = Required;
		foreach (string text in required)
		{
			dictionary[text] = Pick(text, (text == "Terra.Verification") ? "UNVERIFIED" : ((text == "Terra.JobId") ? "" : "unknown"));
		}
		if (dictionary["Terra.JobId"].Length == 0)
		{
			throw new InvalidOperationException("an object of the plug-in cannot be created without its job id (F-02): the stamp of the build or of the terrain object is missing");
		}
		dictionary["Terra.Kind"] = ((!string.IsNullOrEmpty(kind)) ? kind : Pick("Terra.Kind", "object"));
		return dictionary;
		string Pick(string key, string fallback)
		{
			string text2 = existing2(key);
			if (!string.IsNullOrEmpty(text2))
			{
				return text2;
			}
			if (stamp2.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value))
			{
				return value;
			}
			return fallback;
		}
	}
}
