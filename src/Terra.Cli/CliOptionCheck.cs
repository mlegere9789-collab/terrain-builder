using System;

namespace Terra.Cli;

/// <summary>
/// The option words of the command line (fix round U, QC-7 m-9). A word that begins with two hyphens and is not an option of any command used to be ignored by the commands that read their options by name
/// (<c>terra build job --ot dir</c> built into the default folder), or taken for a file name by those that read a position. It is refused with the usage of the command.
/// </summary>
internal static class CliOptionCheck
{
	/// <summary>The first argument that looks like an option and is none, or null.</summary>
	public static string FirstUnknown(string[] a)
	{
		// the request of "terra do" is free text
		int start = (a.Length > 0 && a[0] == "do") ? 2 : 1;
		for (int i = start; i < a.Length; i++)
		{
			string x = a[i];
			if (x.Length < 3 || !x.StartsWith("--", StringComparison.Ordinal) || x[2] == '-')
			{
				continue;
			}
			int eq = x.IndexOf('=');
			string word = (eq > 0) ? x.Substring(0, eq) : x;
			if (!CliOptionVocabulary.Words.Contains(word))
			{
				return x;
			}
		}
		return null;
	}
}
