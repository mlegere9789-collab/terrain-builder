using System.Globalization;

namespace Terra.Core;

public static class MaskMessages
{
	public static Msg W390(long filled)
	{
		return new Msg("W390", Severity.Warn, "The mask layer is Off, so " + filled.ToString("N0", CultureInfo.InvariantCulture) + " filled node(s) that are not source data are not shown on a layer of their own.", filled.ToString(CultureInfo.InvariantCulture), "Switch Mask layer back On (recommended) so every filled node stays visible; the count is still recorded in the report.");
	}

	public static Msg E230(string what)
	{
		return new Msg("E230", Severity.Block, "The " + what + " was not written because the mask layer is Off.", what, "Switch Mask layer On to export the filled-node mask.");
	}
}
