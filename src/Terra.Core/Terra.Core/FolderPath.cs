using System.IO;

namespace Terra.Core;

/// <summary>
/// The folder of a file path, safe to hand to the Directory APIs. <c>Path.GetDirectoryName("dem.tif")</c> is the EMPTY string for a bare file name (and null for a root),
/// and <c>Directory.GetFiles("")</c> throws; the folder of a bare name is the current folder.
/// </summary>
public static class FolderPath
{
	/// <summary>The folder part of <paramref name="path"/>; "." when the path is a bare file name (or empty); a root folder stays itself.</summary>
	public static string Of(string? path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return ".";
		}
		string d = Path.GetDirectoryName(path);
		if (d == null)
		{
			return Path.GetPathRoot(path) is { Length: > 0 } root ? root : ".";
		}
		return d.Length == 0 ? "." : d;
	}

	/// <summary>Creates the folder that will hold <paramref name="filePath"/> (nothing to do for a bare file name) and returns it.</summary>
	public static string EnsureFor(string filePath)
	{
		string d = Of(filePath);
		Directory.CreateDirectory(d);
		return d;
	}
}
