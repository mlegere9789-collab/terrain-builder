using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace Terra.AnyPlace;

internal static class Resources
{
	public static string ReadText(string logicalName)
	{
		Assembly a = typeof(Resources).Assembly;
		using (Stream s = a.GetManifestResourceStream(logicalName))
		{
			if (s == null)
			{
				throw new InvalidOperationException("Missing embedded resource " + logicalName);
			}
			using (StreamReader r = new StreamReader(s, new UTF8Encoding(false)))
			{
				return r.ReadToEnd();
			}
		}
	}

	/// <summary>The text of a gzip-compressed embedded resource.</summary>
	public static string ReadGzipText(string logicalName)
	{
		Assembly a = typeof(Resources).Assembly;
		using (Stream s = a.GetManifestResourceStream(logicalName))
		{
			if (s == null)
			{
				throw new InvalidOperationException("Missing embedded resource " + logicalName);
			}
			using (System.IO.Compression.GZipStream gz = new System.IO.Compression.GZipStream(s, System.IO.Compression.CompressionMode.Decompress))
			using (StreamReader r = new StreamReader(gz, new UTF8Encoding(false)))
			{
				return r.ReadToEnd();
			}
		}
	}

	public static IEnumerable<string[]> ReadTable(string logicalName, int minFields)
	{
		return Rows(logicalName.EndsWith(".gz", StringComparison.Ordinal) ? ReadGzipText(logicalName) : ReadText(logicalName), minFields);
	}

	private static IEnumerable<string[]> Rows(string text, int minFields)
	{
		foreach (string raw in text.Replace("\r", "").Split('\n'))
		{
			string line = raw.Trim();
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}
			string[] f = line.Split('|');
			if (f.Length < minFields)
			{
				continue;
			}
			yield return f;
		}
	}
}
