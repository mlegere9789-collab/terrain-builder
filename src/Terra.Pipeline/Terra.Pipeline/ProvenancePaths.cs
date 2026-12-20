using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Terra.Core;

namespace Terra.Pipeline;

/// <summary>
/// The paths that a provenance file, a report or a job copy inside an export may show (QC-6 m-7). The file is sent to colleagues, printers and clients, so it never names the folders of the person's own computer:
/// each file is shown by its name, with as many folders above it as are needed to tell two files of the same name apart ("north/dem.asc", "south/dem.asc"), always with forward slashes, never rooted, never with "..".
/// The file is still identified by its SHA-256, which every source record carries next to the name. A web address is not a path and is kept.
/// </summary>
public static class ProvenancePaths
{
	/// <summary>The neutral relative form of each path (the same path always gets the same form).</summary>
	public static Dictionary<string, string> Map(IEnumerable<string> paths)
	{
		List<string> distinct = paths.Where(p => !string.IsNullOrEmpty(p) && p.IndexOf("://", StringComparison.Ordinal) < 0).Distinct(StringComparer.Ordinal).ToList();
		Dictionary<string, string[]> segments = distinct.ToDictionary(p => p, Segments, StringComparer.Ordinal);
		Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (string p in distinct)
		{
			string[] mine = segments[p];
			int take = 1;
			while (take < mine.Length && distinct.Any(o => !string.Equals(o, p, StringComparison.Ordinal) && Suffix(segments[o], take) == Suffix(mine, take)))
			{
				take++;
			}
			result[p] = Suffix(mine, take);
		}
		return result;
	}

	private static string[] Segments(string path)
	{
		string[] parts = path.Replace('\\', '/').Split('/');
		List<string> keep = new List<string>();
		for (int i = 0; i < parts.Length; i++)
		{
			string s = parts[i];
			// a drive ("C:"), an empty piece (the root, a double slash), "." and ".." are not names of anything
			if (s.Length == 0 || s == "." || s == ".." || (i == 0 && s.Length == 2 && s[1] == ':'))
			{
				continue;
			}
			keep.Add(s);
		}
		if (keep.Count == 0)
		{
			keep.Add(path.Replace('\\', '/').TrimEnd('/'));
		}
		return keep.ToArray();
	}

	private static string Suffix(string[] segments, int take)
	{
		int n = Math.Min(take, segments.Length);
		return string.Join("/", segments.Skip(segments.Length - n));
	}

	/// <summary>The portable form of one path, given every path of the record.</summary>
	public static string Of(string path, Dictionary<string, string> map)
	{
		return (path != null && map.TryGetValue(path, out string portable)) ? portable : path;
	}

	/// <summary>Every path the record may show: the paths of the job and the paths of the sources that were read.</summary>
	public static Dictionary<string, string> MapFor(Job job, IEnumerable<string> sourcePaths)
	{
		return Map(ServerPaths.PathsIn(job).Concat(sourcePaths ?? Enumerable.Empty<string>()));
	}

	/// <summary>The job as JSON text with every path it holds in the portable form.</summary>
	public static string PortableJobText(Job job, Dictionary<string, string> map)
	{
		JsonNode root = JsonNode.Parse(job.ToJson());
		Replace(root, map);
		return root.ToJsonString();
	}

	/// <summary>The same as a JSON element, for embedding in a record that is serialised (the element is a copy that outlives its document).</summary>
	public static JsonElement PortableJob(Job job, Dictionary<string, string> map)
	{
		using JsonDocument doc = JsonDocument.Parse(PortableJobText(job, map));
		return doc.RootElement.Clone();
	}

	private static void Replace(JsonNode node, Dictionary<string, string> map)
	{
		if (node is JsonObject obj)
		{
			foreach (string key in obj.Select(kv => kv.Key).ToList())
			{
				JsonNode child = obj[key];
				if (child is JsonValue v && v.TryGetValue(out string s))
				{
					obj[key] = JsonValue.Create(Of(s, map));
				}
				else if (child != null)
				{
					Replace(child, map);
				}
			}
		}
		else if (node is JsonArray arr)
		{
			for (int i = 0; i < arr.Count; i++)
			{
				JsonNode child = arr[i];
				if (child is JsonValue v && v.TryGetValue(out string s))
				{
					arr[i] = JsonValue.Create(Of(s, map));
				}
				else if (child != null)
				{
					Replace(child, map);
				}
			}
		}
	}
}
