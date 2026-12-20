using System;

namespace Terra.IO.Download;

public sealed class DownloadOptions
{
	public int MaxAttempts { get; set; } = 5;


	public TimeSpan BackoffBase { get; set; } = TimeSpan.FromSeconds(1.0);


	public TimeSpan BackoffMax { get; set; } = TimeSpan.FromSeconds(60.0);


	public double MaxRequestsPerSecond { get; set; } = 0.8;


	public long MaxBytesPerSecond { get; set; }

	public bool AllowInsecureHttp { get; set; }

	public bool Offline { get; set; }

	public string UserAgent { get; set; } = new IgnServiceOptions().UserAgent;


	public int BufferSize { get; set; } = 65536;

	/// <summary>Extra bytes allowed above the size the tile index announced (the announced size is a promise, not a limit to the byte).</summary>
	public long SlackBytes { get; set; } = 1024 * 1024;

	/// <summary>Cap for a tile whose size nobody announced (20 GB).</summary>
	public long MaxUnknownBytes { get; set; } = 20L * 1024 * 1024 * 1024;

	/// <summary>Free space that must remain after the tile is written; it is checked before the request and again every 64 MB while writing.</summary>
	public long KeepFreeBytes { get; set; } = 64L * 1024 * 1024;

	/// <summary>Free-space check (bytes needed, folder): return false to refuse. Default: the real free space of the drive that holds the folder.</summary>
	public Func<long, string, bool> HasSpace { get; set; } = FreeSpace.Has;

}

/// <summary>Free space of the drive that holds a folder.</summary>
internal static class FreeSpace
{
	/// <summary>True when the folder's drive has at least <paramref name="bytesNeeded"/> free, or when the free space cannot be read.</summary>
	public static bool Has(long bytesNeeded, string folder)
	{
		try
		{
			string root = System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(folder));
			if (string.IsNullOrEmpty(root))
			{
				return true;
			}
			return new System.IO.DriveInfo(root).AvailableFreeSpace >= bytesNeeded;
		}
		catch (Exception ex) when (ex is System.IO.IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is NotSupportedException)
		{
			return true;
		}
	}
}
