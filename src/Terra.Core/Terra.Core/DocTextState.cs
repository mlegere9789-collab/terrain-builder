using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

/// <summary>
/// The document-text (RhinoDoc.Strings) entries the plug-in keeps for a job, and the decisions about them that do not need Rhino: which keys
/// belong to a job's snapshot and embedded texture, and how to take a set of entries from one state back to another (the undo of a write).
/// </summary>
public static class DocTextState
{
	public const string SnapshotPrefix = "Terra.Snapshot.";

	public const string TexturePrefix = "Terra.Texture.";

	/// <summary>The key prefixes of a job's exact-height snapshot and of its embedded photo texture. Each ends with a dot, so "J1" never matches "J10".</summary>
	public static string[] JobPrefixes(string jobId)
	{
		if (string.IsNullOrEmpty(jobId))
		{
			throw new ArgumentException("A job id is needed.", nameof(jobId));
		}
		return new[] { SnapshotPrefix + jobId + ".", TexturePrefix + jobId + "." };
	}

	/// <summary>The keys, among <paramref name="allKeys"/>, that start with one of the prefixes.</summary>
	public static List<string> KeysWithPrefix(IEnumerable<string> allKeys, IEnumerable<string> prefixes)
	{
		string[] p = prefixes.ToArray();
		return allKeys.Where(k => k != null && p.Any(x => k.StartsWith(x, StringComparison.Ordinal))).ToList();
	}

	/// <summary>The entries (key to value) of the document text that start with one of the prefixes.</summary>
	public static Dictionary<string, string> Capture(IEnumerable<KeyValuePair<string, string>> entries, IEnumerable<string> prefixes)
	{
		string[] p = prefixes.ToArray();
		var d = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var kv in entries)
		{
			if (kv.Key != null && p.Any(x => kv.Key.StartsWith(x, StringComparison.Ordinal)))
			{
				d[kv.Key] = kv.Value;
			}
		}
		return d;
	}

	/// <summary>What to do to take the entries under the prefixes from <paramref name="current"/> to <paramref name="target"/>: keys to delete, and keys to write (new or different value). Entries outside the prefixes are never touched.</summary>
	public static void Plan(IReadOnlyDictionary<string, string> current, IReadOnlyDictionary<string, string> target, IEnumerable<string> prefixes, out List<string> toDelete, out Dictionary<string, string> toSet)
	{
		string[] p = prefixes.ToArray();
		toDelete = new List<string>();
		toSet = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var kv in current)
		{
			if (p.Any(x => kv.Key.StartsWith(x, StringComparison.Ordinal)) && !target.ContainsKey(kv.Key))
			{
				toDelete.Add(kv.Key);
			}
		}
		foreach (var kv in target)
		{
			if (!p.Any(x => kv.Key.StartsWith(x, StringComparison.Ordinal)))
			{
				continue;
			}
			if (!current.TryGetValue(kv.Key, out string now) || !string.Equals(now, kv.Value, StringComparison.Ordinal))
			{
				toSet[kv.Key] = kv.Value;
			}
		}
		toDelete.Sort(StringComparer.Ordinal);
	}
}
