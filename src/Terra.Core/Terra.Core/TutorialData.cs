using System;
using System.Collections.Generic;
using System.IO;

namespace Terra.Core;

public static class TutorialData
{
	public const string FileName = "E-1027_MNT_300m.tif";

	public const string FolderName = "tutorial";

	public const string EmbeddedName = "Terra.Tutorial.E-1027_MNT_300m.tif";

	public static IEnumerable<string> Candidates(string startDir, int maxLevels = 8)
	{
		return Candidates(startDir, FileName, maxLevels);
	}

	public static IEnumerable<string> Candidates(string startDir, string fileName, int maxLevels = 8)
	{
		if (string.IsNullOrEmpty(startDir))
		{
			yield break;
		}
		string dir = startDir;
		for (int i = 0; i <= maxLevels; i++)
		{
			yield return Path.Combine(dir, "tutorial", fileName);
			string directoryName = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			if (directoryName == null || directoryName.Length == 0)
			{
				break;
			}
			dir = directoryName;
		}
	}

	public static string? FindShipped(string startDir, int maxLevels = 8)
	{
		return FindShipped(startDir, FileName, maxLevels);
	}

	public static string? FindShipped(string startDir, string fileName, int maxLevels = 8)
	{
		foreach (string item in Candidates(startDir, fileName, maxLevels))
		{
			try
			{
				if (File.Exists(item) && new FileInfo(item).Length > 0)
				{
					return item;
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException) ? 1 : 0) != 0)
			{
			}
		}
		return null;
	}

	public static string? Resolve(string startDir, Func<Stream?> embedded, string tempRoot, out string how, int maxLevels = 8)
	{
		return Resolve(startDir, FileName, embedded, tempRoot, out how, maxLevels);
	}

	/// <summary>The path of a tutorial file: next to the plug-in (folder "tutorial") or, failing that, a copy written from the embedded resource into the temporary folder.</summary>
	public static string? Resolve(string startDir, string fileName, Func<Stream?> embedded, string tempRoot, out string how, int maxLevels = 8)
	{
		string text = FindShipped(startDir, fileName, maxLevels);
		if (text != null)
		{
			how = "shipped";
			return text;
		}
		try
		{
			using Stream stream = embedded();
			if (stream == null)
			{
				how = "missing";
				return null;
			}
			string text2 = Path.Combine(tempRoot, "TerrainBuilder", "tutorial");
			string text3 = Path.Combine(text2, fileName);
			Directory.CreateDirectory(text2);
			if (stream.CanSeek && File.Exists(text3) && new FileInfo(text3).Length == stream.Length)
			{
				how = "embedded";
				return text3;
			}
			string text4 = text3 + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
			using (FileStream destination = new FileStream(text4, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				stream.CopyTo(destination);
			}
			try
			{
				if (File.Exists(text3))
				{
					File.Delete(text3);
				}
				File.Move(text4, text3);
			}
			catch (IOException)
			{
				if (!File.Exists(text3))
				{
					throw;
				}
				try
				{
					File.Delete(text4);
				}
				catch (IOException)
				{
				}
			}
			how = "embedded";
			return text3;
		}
		catch (Exception ex3) when (((ex3 is IOException || ex3 is UnauthorizedAccessException || ex3 is NotSupportedException) ? 1 : 0) != 0)
		{
			how = "missing";
			return null;
		}
	}
}
