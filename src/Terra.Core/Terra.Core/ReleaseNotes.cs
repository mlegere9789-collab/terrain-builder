using System;
using System.IO;

namespace Terra.Core;

public static class ReleaseNotes
{
	public static string Text
	{
		get
		{
			using Stream stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream("Terra.RELEASE_NOTES.md");
			if (stream == null)
			{
				return "";
			}
			using StreamReader streamReader = new StreamReader(stream);
			return streamReader.ReadToEnd();
		}
	}

	public static string For(string version)
	{
		string text = Text;
		int num = text.IndexOf("## " + version, StringComparison.Ordinal);
		if (num < 0)
		{
			num = text.IndexOf("## ", StringComparison.Ordinal);
		}
		if (num < 0)
		{
			return text;
		}
		int num2 = text.IndexOf("\n## ", num + 3, StringComparison.Ordinal);
		string text2;
		if (num2 >= 0)
		{
			int num3 = num;
			text2 = text.Substring(num3, num2 - num3);
		}
		else
		{
			string text3 = text;
			int num3 = num;
			text2 = text3.Substring(num3, text3.Length - num3);
		}
		return text2.Trim();
	}
}
