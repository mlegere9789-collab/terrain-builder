using System;
using System.IO;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>QC-2 F-17: a mistake in a file or an argument (damaged job file, unknown coordinate system, missing arguments) is exit 2 with a clean message and the usage, never "unexpected error" exit 1; the exit codes are documented in terra help.</summary>
[Collection("WorkingFolder")]
public sealed class CliExitCodeTests
{
	[Fact]
	public void ADamagedJobFileIsAUsageErrorWithExitCode2InBothLanguages()
	{
		string dir = CliHarness.NewFolder("exit");
		try
		{
			File.WriteAllText(Path.Combine(dir, "bad.terrajob"), "{not json");
			foreach (string verb in new[] { "build", "estimate", "export", "report" })
			{
				var en = CliHarness.Run(dir, verb, "bad.terrajob");
				Assert.Equal(2, en.Code);
				Assert.DoesNotContain("unexpected error", en.Err);
				Assert.Contains("not valid JSON", en.Err);
				Assert.Contains("Usage:", en.Err);
				var fr = CliHarness.Run(dir, verb, "bad.terrajob", "--lang", "fr");
				Assert.Equal(2, fr.Code);
				Assert.DoesNotContain("erreur inattendue", fr.Err);
				Assert.Contains("JSON valide", fr.Err);
				Assert.Contains("Utilisation :", fr.Err);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AnUnknownCoordinateSystemIsAUsageErrorWithExitCode2()
	{
		string dir = CliHarness.NewFolder("exit");
		try
		{
			var r = CliHarness.Run(dir, "crs", "info", "EPSG:99999999");
			Assert.Equal(2, r.Code);
			Assert.DoesNotContain("unexpected error", r.Err);
			Assert.Contains("99999999", r.Err);
			var fr = CliHarness.Run(dir, "crs", "info", "EPSG:99999999", "--lang", "fr");
			Assert.Equal(2, fr.Code);
			Assert.Contains("système de coordonnées", fr.Err);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void MissingArgumentsPrintACapitalisedLocalisedUsageLineAndExitCode2()
	{
		string dir = CliHarness.NewFolder("exit");
		try
		{
			foreach (string verb in new[] { "crop", "origin", "height", "preset", "package" })
			{
				string[] args = verb == "package" ? new[] { verb, "install" } : new[] { verb };
				var en = CliHarness.Run(dir, args);
				Assert.Equal(2, en.Code);
				Assert.DoesNotContain("usage:", en.Err);
				Assert.Contains("Usage:", en.Err);
				var fr = CliHarness.Run(dir, args.Length == 1 ? new[] { verb, "--lang", "fr" } : new[] { args[0], args[1], "--lang", "fr" });
				Assert.Equal(2, fr.Code);
				Assert.Contains("Utilisation :", fr.Err);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AnOutputFolderThatCannotBeWrittenIsRefusedBeforeTheBuildNotAfterIt()
	{
		string dir = CliHarness.NewFolder("writable");
		try
		{
			// a folder that can be written passes and keeps nothing behind
			global::Cli.RequireWritable(dir);
			Assert.Empty(Directory.GetFileSystemEntries(dir));
			// a folder that cannot (the process folder of Linux is never writable, even for the superuser) is an access error at once
			if (OperatingSystem.IsLinux())
			{
				Assert.ThrowsAny<Exception>(() => global::Cli.RequireWritable("/proc/self"));
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheHelpDocumentsEveryExitCodeAndShortVersionFlagWorks()
	{
		string dir = CliHarness.NewFolder("exit");
		try
		{
			var en = CliHarness.Run(dir, "help");
			Assert.Contains("Exit codes:", en.Out);
			foreach (string part in new[] { "0 done", "1 an unexpected error", "2 a wrong command line", "3 not available", "4 built but not verified", "6 an export was refused", "130 cancelled" })
			{
				Assert.Contains(part, en.Out);
			}
			var fr = CliHarness.Run(dir, "help", "--lang", "fr");
			Assert.Contains("Codes de sortie :", fr.Out);
			var v = CliHarness.Run(dir, "-v");
			Assert.Equal(0, v.Code);
			Assert.StartsWith("terra ", v.Out);
		}
		finally { Directory.Delete(dir, true); }
	}
}
