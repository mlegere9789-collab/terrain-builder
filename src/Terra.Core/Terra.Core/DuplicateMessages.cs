namespace Terra.Core;

public static class DuplicateMessages
{
	public static Msg W394(string first, string second, string sha)
	{
		return new Msg("W394", Severity.Warn, "The same file was loaded twice: two of the files have identical content.", $"{first} and {second} (SHA-256 {sha})", "The second copy is left out of the mosaic. Remove it from the sources to silence this warning.");
	}

	public static Msg W395(string key, string first, string second)
	{
		return new Msg("W395", Severity.Warn, "Two different files are the same tile of the IGN grid.", $"tile {key}: {first} and {second}", "They overlap completely with different values: remove one of them or choose an overlap rule (for example newest edition).");
	}
}
