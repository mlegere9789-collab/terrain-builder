using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Terra.Core;

namespace Terra.Pipeline;

public static class RedetailDelta
{
	private static readonly string[] Ignored = new string[8] { "Origin", "OriginChoice", "Rhino", "Plugin", "ExpectedHashes", "Acknowledged", "AcknowledgeAllWarnings", "Document" };

	public static string? FirstDifference(Job stored, Job next)
	{
		JsonObject jsonObject = Node(stored);
		JsonObject jsonObject2 = Node(next);
		foreach (string item in jsonObject.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> kv) => kv.Key).Union(jsonObject2.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> kv) => kv.Key)).OrderBy<string, string>((string n) => n, StringComparer.Ordinal)
			.ToList())
		{
			JsonNode jsonNode;
			string obj = ((!jsonObject.TryGetPropertyValue(item, out jsonNode)) ? "<absent>" : (jsonNode?.ToJsonString() ?? "null"));
			JsonNode jsonNode2;
			string text = ((!jsonObject2.TryGetPropertyValue(item, out jsonNode2)) ? "<absent>" : (jsonNode2?.ToJsonString() ?? "null"));
			if (obj != text)
			{
				return item;
			}
		}
		return null;
	}

	public static bool OnlyRedetailsDiffer(Job stored, Job next)
	{
		return FirstDifference(stored, next) == null;
	}

	private static JsonObject Node(Job j)
	{
		JsonObject jsonObject = JsonNode.Parse(j.ToJson()).AsObject();
		string[] ignored = Ignored;
		foreach (string propertyName in ignored)
		{
			jsonObject.Remove(propertyName);
		}
		if (jsonObject["Tin"] is JsonObject jsonObject2)
		{
			jsonObject2.Remove("Redetails");
		}
		return jsonObject;
	}
}
