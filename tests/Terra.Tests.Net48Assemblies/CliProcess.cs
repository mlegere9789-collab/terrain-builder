using System;
using System.Diagnostics;
using System.IO;

/// <summary>
/// Stand-in for the command-line program's entry point (class Cli of Terra.Cli) in the .NET Framework run: the tool is a net8.0 program built on the net7.0 libraries, so it cannot be loaded next to the
/// net48 ones; the tests that call <c>Cli.Run(args)</c> and read what it wrote get the same text from a child process running the built terra.dll.
/// </summary>
internal static class Cli
{
	/// <summary>Same body as Cli.RequireWritable of the command-line tool (a probe file is written and removed).</summary>
	internal static void RequireWritable(string folder)
	{
		string probe = System.IO.Path.Combine(folder, ".terra-write-test-" + System.Guid.NewGuid().ToString("N"));
		System.IO.File.WriteAllBytes(probe, new byte[0]);
		System.IO.File.Delete(probe);
	}

	public static int Run(string[] args)
	{
		string root = AppContext.BaseDirectory;
		while (root != null && !File.Exists(Path.Combine(root, "Terrain.sln")))
		{
			root = Path.GetDirectoryName(root);
		}
		string dll = Path.Combine(root, "src", "Terra.Cli", "bin", "Release", "net8.0", "terra.dll");
		ProcessStartInfo psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
		psi.ArgumentList.Add(dll);
		foreach (string a in args)
		{
			psi.ArgumentList.Add(a);
		}
		// the test process holds the language in a static; the child process gets it as the tool's own flag
		if (Terra.Core.Localization.French && Array.IndexOf(args, "--lang") < 0)
		{
			psi.ArgumentList.Add("--lang");
			psi.ArgumentList.Add("fr");
		}
		using Process p = Process.Start(psi);
		string err = null;
		p.ErrorDataReceived += (s, e) => { };
		string output = p.StandardOutput.ReadToEnd();
		err = p.StandardError.ReadToEnd();
		p.WaitForExit();
		// with --debug the tool lets an exception out; a child process reports it as an unhandled exception on its error stream
		if (Array.IndexOf(args, "--debug") >= 0 && p.ExitCode != 0 && err.Contains("Unhandled exception"))
		{
			throw new InvalidOperationException(err);
		}
		Console.Out.Write(output);
		Console.Error.Write(err);
		return p.ExitCode;
	}
}
