using Terra.Core;

namespace Terra.Cli;

/// <summary>The words of the progress line of the command line (fix round AC-2): the stage ids of a build stay as they were, except the first reading of a large JPEG 2000 raster, which says what it is doing.</summary>
internal static class CliStage
{
	public static string Word(string stage)
	{
		return stage == "jp2index" ? Bi.T("Reading the JPEG 2000 index:", "Lecture de l'index JPEG 2000 :") : stage;
	}
}
