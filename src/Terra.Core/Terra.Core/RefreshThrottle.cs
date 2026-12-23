using System;
using System.IO;

namespace Terra.Core;

/// <summary>
/// Decides when the data list is rebuilt while many files are being checked (fix round AF). The wizard rebuilt the whole list, its counts and its details once per finished file, which is quadratic in the number of
/// files and freezes the window with hundreds of files. Now the list is rebuilt at most once per <see cref="IntervalMs"/>, and always when the last file is done.
/// </summary>
public sealed class RefreshThrottle
{
	/// <summary>The least time between two rebuilds.</summary>
	public const long IntervalMs = 150;

	private long _last = long.MinValue;

	/// <summary>True when the list should be rebuilt now; <paramref name="remaining"/> is how many files are still to finish.</summary>
	public bool ShouldRefresh(long nowMs, int remaining)
	{
		if (remaining <= 0 || _last == long.MinValue || nowMs - _last >= IntervalMs)
		{
			_last = nowMs;
			return true;
		}
		return false;
	}
}

/// <summary>Two spellings of one path are one file (fix round AF): the list must not hold a file twice because it was added through "dir/./file" or with a trailing separator.</summary>
public static class PathKey
{
	/// <summary>A key that is equal for equal files: the full path without a trailing separator, lower case on a system that ignores case.</summary>
	public static string Normalize(string path)
	{
		string p = path ?? "";
		try
		{
			p = Path.GetFullPath(p);
		}
		catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is System.Security.SecurityException)
		{
		}
		p = p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		return Path.DirectorySeparatorChar == '\\' ? p.ToUpperInvariant() : p;
	}

	public static bool Same(string a, string b)
	{
		return string.Equals(Normalize(a), Normalize(b), StringComparison.Ordinal);
	}
}
