namespace Terra.Tests.FixM;

/// <summary>
/// One lock for every test helper that swaps <c>Console.Out</c> to capture what the command-line tool prints. The helpers (FixF TestKit, FixG CliHarness, the StartHere, CliHelp and PackageDocs tests)
/// each had their own lock, or none, while xunit runs the classes in parallel: one helper then replaced the writer another had just installed, and a test read the text of another test's run
/// (an empty string, or the report of a different build). In the .NET Framework run the child process's text is written to <c>Console.Out</c> too, which made it likelier.
/// </summary>
internal static class ConsoleGate
{
	public static readonly object Lock = new object();
}
