using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Terra.Env;

/// <summary>A saved answer of an online service.</summary>
public sealed class EnvCacheEntry
{
	public int Format { get; set; } = 1;

	public string ProviderId { get; set; } = "";

	public string Url { get; set; } = "";

	/// <summary>When the answer was received, "yyyy-MM-ddTHH:mm:ssZ" in UTC.</summary>
	public string RetrievedUtc { get; set; } = "";

	public int Status { get; set; } = 200;

	public string Body { get; set; } = "";

	public DateTime Retrieved => DateTime.ParseExact(RetrievedUtc, "yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

	public static string Stamp(DateTime utc)
	{
		return utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);
	}
}

/// <summary>
/// The answers of the online services saved on this computer, one small file per request, named by the SHA-256 of the request. A saved answer lets the
/// same question be answered without the network (and offline), and a corrupt or foreign file is simply ignored.
/// </summary>
public sealed class EnvCache
{
	private readonly object _lock = new object();

	public string Folder { get; }

	public EnvCache(string folder)
	{
		Folder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder() : folder;
	}

	/// <summary>The folder of the user profile where saved answers go when no folder is chosen.</summary>
	public static string DefaultFolder()
	{
		string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		if (string.IsNullOrEmpty(baseDir))
		{
			baseDir = Path.Combine(Path.GetTempPath(), "TerrainBuilder-user");
		}
		return Path.Combine(baseDir, "TerrainBuilder", "envcache");
	}

	/// <summary>The address in a form that does not depend on the order of its parameters or on the case of its host.</summary>
	public static string Normalize(string url)
	{
		Uri u = new Uri(url, UriKind.Absolute);
		string query = u.Query.TrimStart('?');
		string[] parts = query.Length == 0 ? new string[0] : query.Split('&');
		Array.Sort(parts, StringComparer.Ordinal);
		return u.Scheme + "://" + u.Host.ToLowerInvariant() + u.AbsolutePath + (parts.Length > 0 ? "?" + string.Join("&", parts) : "");
	}

	public static string Key(string providerId, string url)
	{
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(providerId + "\n" + Normalize(url)));
			StringBuilder sb = new StringBuilder();
			foreach (byte b in h)
			{
				sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
			}
			return sb.ToString();
		}
	}

	private string PathOf(string key)
	{
		return Path.Combine(Folder, key.Substring(0, 2), key + ".json");
	}

	public bool TryGet(string providerId, string url, out EnvCacheEntry entry)
	{
		entry = null;
		string key = Key(providerId, url);
		string path = PathOf(key);
		lock (_lock)
		{
			if (!File.Exists(path))
			{
				return false;
			}
			try
			{
				EnvCacheEntry e = JsonSerializer.Deserialize<EnvCacheEntry>(File.ReadAllText(path, Encoding.UTF8));
				if (e == null || e.Format != 1 || e.ProviderId != providerId || Normalize(e.Url) != Normalize(url) || string.IsNullOrEmpty(e.Body))
				{
					return false;
				}
				DateTime ignore = e.Retrieved;
				entry = e;
				return true;
			}
			catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is UriFormatException)
			{
				TryDelete(path);
				return false;
			}
		}
	}

	public void Put(EnvCacheEntry entry)
	{
		string key = Key(entry.ProviderId, entry.Url);
		string path = PathOf(key);
		lock (_lock)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string marker = Path.Combine(Folder, MarkerName);
			if (!File.Exists(marker))
			{
				File.WriteAllText(marker, "Saved answers of Terrain Builder's online services. Only files named like ab/<sha256>.json in this folder belong to it.\n", new UTF8Encoding(false));
			}
			string tmp = path + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(entry), new UTF8Encoding(false));
			if (File.Exists(path))
			{
				File.Delete(path);
			}
			File.Move(tmp, path);
		}
	}

	/// <summary>Deletes the saved copy of a request, if there is one.</summary>
	public void Remove(string providerId, string url)
	{
		lock (_lock)
		{
			TryDelete(PathOf(Key(providerId, url)));
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
		}
	}

	private static readonly System.Text.RegularExpressions.Regex EntryName = new System.Text.RegularExpressions.Regex("^[0-9a-f]{64}\\.json$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	private static readonly System.Text.RegularExpressions.Regex ShardName = new System.Text.RegularExpressions.Regex("^[0-9a-f]{2}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	/// <summary>Name of the file that marks a folder as a cache this class wrote. Not required to read (older caches have none), always written.</summary>
	public const string MarkerName = ".terrain-envcache";

	/// <summary>
	/// Only files the cache itself wrote: "ab/ab...64 hex.json" one level below the folder, that parse as an entry of format 1 and whose name is the key of
	/// the provider and address they hold. Any other file in the folder (a user's own JSON, a saved report) is never listed, counted, pruned or cleared.
	/// </summary>
	private IEnumerable<string> Files()
	{
		List<string> list = new List<string>();
		if (!Directory.Exists(Folder))
		{
			return list;
		}
		foreach (string shard in Directory.GetDirectories(Folder))
		{
			string sn = Path.GetFileName(shard);
			if (!ShardName.IsMatch(sn))
			{
				continue;
			}
			foreach (string f in Directory.GetFiles(shard, "*.json", SearchOption.TopDirectoryOnly))
			{
				string name = Path.GetFileName(f);
				if (EntryName.IsMatch(name) && name.StartsWith(sn, StringComparison.Ordinal) && IsOwnEntry(f, name))
				{
					list.Add(f);
				}
			}
		}
		return list.OrderBy((string f) => f, StringComparer.Ordinal).ToList();
	}

	private static bool IsOwnEntry(string path, string name)
	{
		try
		{
			EnvCacheEntry e = JsonSerializer.Deserialize<EnvCacheEntry>(File.ReadAllText(path, Encoding.UTF8));
			return e != null && e.Format == 1 && !string.IsNullOrEmpty(e.ProviderId) && !string.IsNullOrEmpty(e.Url) && Key(e.ProviderId, e.Url) + ".json" == name;
		}
		catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException || ex is UriFormatException || ex is ArgumentException)
		{
			return false;
		}
	}

	public int Count()
	{
		lock (_lock)
		{
			return Files().Count();
		}
	}

	public long SizeBytes()
	{
		lock (_lock)
		{
			long n = 0;
			foreach (string f in Files())
			{
				try
				{
					n += new FileInfo(f).Length;
				}
				catch (IOException)
				{
				}
			}
			return n;
		}
	}

	/// <summary>Every readable entry, oldest first.</summary>
	public IReadOnlyList<EnvCacheEntry> List()
	{
		lock (_lock)
		{
			List<EnvCacheEntry> list = new List<EnvCacheEntry>();
			foreach (string f in Files())
			{
				try
				{
					EnvCacheEntry e = JsonSerializer.Deserialize<EnvCacheEntry>(File.ReadAllText(f, Encoding.UTF8));
					if (e != null && e.Format == 1)
					{
						list.Add(e);
					}
				}
				catch (Exception ex) when (ex is JsonException || ex is IOException)
				{
				}
			}
			return list.OrderBy((EnvCacheEntry e) => e.RetrievedUtc, StringComparer.Ordinal).ThenBy((EnvCacheEntry e) => e.Url, StringComparer.Ordinal).ToList();
		}
	}

	/// <summary>Removes the oldest answers until the saved copies fit in the limit; returns how many were removed.</summary>
	public int Prune(long maxBytes)
	{
		lock (_lock)
		{
			List<(string path, long size, string stamp)> items = new List<(string, long, string)>();
			foreach (string f in Files())
			{
				try
				{
					string stamp = "";
					try
					{
						EnvCacheEntry e = JsonSerializer.Deserialize<EnvCacheEntry>(File.ReadAllText(f, Encoding.UTF8));
						stamp = e?.RetrievedUtc ?? "";
					}
					catch (JsonException)
					{
					}
					items.Add((f, new FileInfo(f).Length, stamp));
				}
				catch (IOException)
				{
				}
			}
			long total = items.Sum(((string path, long size, string stamp) i) => i.size);
			int removed = 0;
			foreach ((string path, long size, string stamp) i in items.OrderBy(((string path, long size, string stamp) x) => x.stamp, StringComparer.Ordinal).ThenBy(((string path, long size, string stamp) x) => x.path, StringComparer.Ordinal))
			{
				if (total <= maxBytes)
				{
					break;
				}
				TryDelete(i.path);
				total -= i.size;
				removed++;
			}
			return removed;
		}
	}

	/// <summary>Removes every saved answer; returns how many files were removed.</summary>
	public int Clear()
	{
		lock (_lock)
		{
			int n = 0;
			foreach (string f in Files())
			{
				TryDelete(f);
				n++;
			}
			if (Directory.Exists(Folder))
			{
				foreach (string d in Directory.GetDirectories(Folder))
				{
					try
					{
						if (ShardName.IsMatch(Path.GetFileName(d)) && Directory.GetFileSystemEntries(d).Length == 0)
						{
							Directory.Delete(d);
						}
					}
					catch (IOException)
					{
					}
				}
			}
			return n;
		}
	}
}
