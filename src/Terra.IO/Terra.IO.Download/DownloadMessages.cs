using Terra.Core;

namespace Terra.IO.Download;

public static class DownloadMessages
{
	public static Msg E601(string what, string ev = "")
	{
		return new Msg("E601", Severity.Block, "The IGN service could not be reached or answered with an error: " + what + ".", ev, "Check the network. Nothing has been changed; you can work offline with files you already have.");
	}

	public static Msg E602(string name, string expected, string actual)
	{
		return new Msg("E606", Severity.Block, "The downloaded file " + name + " does not match its published checksum.", "expected " + expected + ", got " + actual, "The file was discarded. Try again later or download it by hand.");
	}

	public static Msg E603(string ev)
	{
		return new Msg("E603", Severity.Block, "The tile index answered in a format this plug-in does not understand.", ev, "The service may have changed; use a saved index file or download by hand.");
	}

	public static Msg E604(string name)
	{
		return new Msg("E604", Severity.Block, "The tile name '" + name + "' or its address is not safe to use.", name, "Only plain file names on https addresses are accepted.");
	}

	public static Msg E605(string what)
	{
		return new Msg("E605", Severity.Block, "Downloading is switched off (offline mode).", what, "Run the command without --offline to use the network; it is never used implicitly.");
	}

	public static Msg E608(string name, string why)
	{
		return new Msg("E608", Severity.Block, $"The downloaded file {name} is not the kind of file it should be: {why}.", name, "The file was discarded (a login or error page was probably served instead of the data). Try again later or download it by hand.");
	}

	public static Msg W606(string name)
	{
		return new Msg("W606", Severity.Warn, "No published checksum for " + name + ": the file is stored, and its SHA-256 is recorded, but it could not be checked against the service.", name, "");
	}

	public static Msg I607(long files, long bytes)
	{
		return new Msg("I607", Severity.Info, System.FormattableString.Invariant($"{files} tile(s), {(double)bytes / 1000000.0:F1} MB."), "", "Data credit: IGN - Programme LiDAR HD, Licence Ouverte / Etalab 2.0.");
	}
}
