using System.Globalization;

namespace Terra.Core;

/// <summary>Messages of the command line about how it was called (fix round U, QC-7: unknown options, an option used as a file name, a contour interval of 0). Codes 1280 to 1299.</summary>
public static class CliUsageMessages
{
	/// <summary>An option the command does not know (the command line prints the usage of the command after it).</summary>
	public static Msg E1280(string option, string verb)
	{
		return new Msg("E1280", Severity.Block, option + " is not an option of terra " + verb + ".", "", "Check the spelling of the option; \"terra help <command>\" shows the usage of a command.");
	}

	/// <summary>A positional file or folder name that begins with two hyphens: it is an option, not a name, and no file or folder is made of it.</summary>
	public static Msg E1281(string name, string verb)
	{
		return new Msg("E1281", Severity.Block, "The name \"" + name + "\" looks like an option, so terra " + verb + " does not use it as a file or folder name.", name, "Give the file or folder name first, or put the output after --out.");
	}

	/// <summary>The contour interval is 0 or less: no line can be drawn and no empty file is written.</summary>
	public static Msg E1282(double interval)
	{
		return new Msg("E1282", Severity.Block, "The contour interval is " + interval.ToString("0.###", CultureInfo.InvariantCulture) + " m, so no contour line can be drawn.", "", "Give a positive interval in metres, for example --interval 5, or set the contour interval of the job (Style.ContourInterval).");
	}
}
