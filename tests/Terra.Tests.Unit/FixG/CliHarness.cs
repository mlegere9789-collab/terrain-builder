using System;
using System.IO;
using Terra.Core;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>Tests that change the working folder of the process run alone (xunit runs a DisableParallelization collection after the parallel ones).</summary>
[CollectionDefinition("WorkingFolder", DisableParallelization = true)]
public sealed class WorkingFolderCollection
{
}

/// <summary>Runs the terra command line in-process from a given working folder with the console captured.</summary>
internal static class CliHarness
{
	private static readonly object Gate = new object();

	public static (int Code, string Out, string Err) Run(string workingFolder, params string[] args)
	{
		lock (Gate)
		{
			TextWriter oldOut = Console.Out;
			TextWriter oldErr = Console.Error;
			string oldCwd = Directory.GetCurrentDirectory();
			bool oldFrench = Localization.French;
			StringWriter o = new StringWriter();
			StringWriter e = new StringWriter();
			try
			{
				Directory.SetCurrentDirectory(workingFolder);
				Console.SetOut(o);
				Console.SetError(e);
				Localization.French = false;
				int code = global::Cli.Run(args);
				return (code, o.ToString(), e.ToString());
			}
			finally
			{
				Console.SetOut(oldOut);
				Console.SetError(oldErr);
				Directory.SetCurrentDirectory(oldCwd);
				Localization.French = oldFrench;
			}
		}
	}

	/// <summary>A new empty working folder whose name has accents and a space.</summary>
	public static string NewFolder(string tag)
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-" + tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + " dossier é");
		Directory.CreateDirectory(dir);
		return dir;
	}

	public static string TutorialTif => Path.Combine(RepoRoot.Path, "docs", "recovered_1.0.0", "tutorial", "E-1027_MNT_300m.tif");

	public static string AutzenLas => Path.Combine(RepoRoot.Path, "tests", "data", "autzen_trim.las");
}
