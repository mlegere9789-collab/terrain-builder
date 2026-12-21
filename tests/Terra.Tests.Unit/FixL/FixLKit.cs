using System;
using System.IO;
using Terra.Tests.FixG;

namespace Terra.Tests.FixL;

/// <summary>Small helpers of the fix round L tests: the terra command run in-process, a working folder with an accent and a space in its name.</summary>
internal static class FixLKit
{
	public static string NewFolder(string tag) => CliHarness.NewFolder(tag);

	public static (int Code, string Out, string Err) Run(string dir, params string[] args) => CliHarness.Run(dir, args);

	public static void Delete(string dir)
	{
		try
		{
			Directory.Delete(dir, true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
