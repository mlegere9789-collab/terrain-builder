using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class RecentStore
{
	private readonly string _path;

	private readonly Func<DateTime> _clock;

	private readonly object _gate = new object();

	private List<RecentEntry> _items = new List<RecentEntry>();

	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		Converters = { (JsonConverter)new JsonStringEnumConverter() }
	};

	public int MaxRecent { get; }

	public static string DefaultPath
	{
		get
		{
			string text = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			if (string.IsNullOrEmpty(text))
			{
				text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			}
			if (string.IsNullOrEmpty(text))
			{
				text = Path.GetTempPath();
			}
			return Path.Combine(text, "TerrainBuilder", "recent.json");
		}
	}

	public string FilePath => _path;

	public RecentStore(string? path = null, Func<DateTime>? clock = null, int maxRecent = 20)
	{
		_path = path ?? DefaultPath;
		_clock = clock ?? ((Func<DateTime>)(() => DateTime.UtcNow));
		MaxRecent = Math.Max(1, maxRecent);
		Load();
	}

	private void Load()
	{
		lock (_gate)
		{
			_items = new List<RecentEntry>();
			if (!File.Exists(_path))
			{
				return;
			}
			try
			{
				_items = JsonSerializer.Deserialize<List<RecentEntry>>(File.ReadAllText(_path), Opts) ?? new List<RecentEntry>();
			}
			catch (Exception ex) when (((ex is JsonException || ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				try
				{
					Compat.MoveFile(_path, _path + ".bad", overwrite: true);
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
				_items = new List<RecentEntry>();
			}
		}
	}

	private void Save()
	{
		string directoryName = Path.GetDirectoryName(Path.GetFullPath(_path));
		if (directoryName != null)
		{
			Directory.CreateDirectory(directoryName);
		}
		string text = _path + ".tmp";
		File.WriteAllText(text, JsonSerializer.Serialize(_items, Opts));
		Compat.MoveFile(text, _path, overwrite: true);
	}

	private static string Key(string p)
	{
		try
		{
			return Path.GetFullPath(p);
		}
		catch (Exception)
		{
			return p;
		}
	}

	private void Trim()
	{
		foreach (RecentEntry item in (from i in _items
			where !i.Pinned
			orderby i.LastUsedUtc descending
			select i).ThenBy<RecentEntry, string>((RecentEntry i) => i.Path, StringComparer.Ordinal).ToList().Skip(MaxRecent))
		{
			_items.Remove(item);
		}
	}

	public RecentEntry Touch(string path, RecentKind kind, string? title = null)
	{
		lock (_gate)
		{
			string j = Key(path);
			RecentEntry recentEntry = _items.FirstOrDefault((RecentEntry i) => i.Path == j && i.Kind == kind);
			if (recentEntry == null)
			{
				recentEntry = new RecentEntry
				{
					Kind = kind,
					Path = j
				};
				_items.Add(recentEntry);
			}
			recentEntry.LastUsedUtc = _clock();
			recentEntry.UseCount++;
			if (title != null)
			{
				recentEntry.Title = title;
			}
			else if (recentEntry.Title.Length == 0)
			{
				RecentEntry recentEntry2 = recentEntry;
				string fileName = Path.GetFileName(j.TrimEnd('/', '\\'));
				recentEntry2.Title = ((fileName != null && fileName.Length > 0) ? fileName : j);
			}
			Trim();
			Save();
			return recentEntry;
		}
	}

	public bool SetPinned(string path, RecentKind kind, bool pinned)
	{
		lock (_gate)
		{
			string j = Key(path);
			RecentEntry recentEntry = _items.FirstOrDefault((RecentEntry i) => i.Path == j && i.Kind == kind);
			if (recentEntry == null)
			{
				return false;
			}
			recentEntry.Pinned = pinned;
			Trim();
			Save();
			return true;
		}
	}

	public RecentEntry Pin(string path, RecentKind kind, string? title = null)
	{
		lock (_gate)
		{
			RecentEntry recentEntry = Touch(path, kind, title);
			recentEntry.Pinned = true;
			Save();
			return recentEntry;
		}
	}

	public bool Remove(string path, RecentKind? kind = null)
	{
		lock (_gate)
		{
			string j = Key(path);
			int num = _items.RemoveAll((RecentEntry i) => i.Path == j && (!kind.HasValue || i.Kind == kind));
			if (num > 0)
			{
				Save();
			}
			return num > 0;
		}
	}

	public void Clear(bool keepPinned = true)
	{
		lock (_gate)
		{
			_items.RemoveAll((RecentEntry i) => !keepPinned || !i.Pinned);
			Save();
		}
	}

	public IReadOnlyList<RecentEntry> List(RecentKind? kind = null)
	{
		lock (_gate)
		{
			return (from i in (from i in _items
					where !kind.HasValue || i.Kind == kind
					orderby i.Pinned descending, i.LastUsedUtc descending
					select i).ThenBy<RecentEntry, string>((RecentEntry i) => i.Path, StringComparer.Ordinal)
				select new RecentEntry
				{
					Kind = i.Kind,
					Path = i.Path,
					Title = i.Title,
					LastUsedUtc = i.LastUsedUtc,
					UseCount = i.UseCount,
					Pinned = i.Pinned
				}).ToList();
		}
	}

	public static bool Exists(RecentEntry e)
	{
		if (e.Kind != 0)
		{
			return File.Exists(e.Path);
		}
		return Directory.Exists(e.Path);
	}
}
