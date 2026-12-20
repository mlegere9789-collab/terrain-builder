using System.Globalization;
using Terra.Core;

namespace Terra.Style;

public static class LayerScheme
{
	public static LayerTree Tree => LayerTree.Standard;

	public static string Name(string baseName, string mode, double e, double exaggeration, bool? verified, bool smoothed = false)
	{
		string value = ((!verified.HasValue) ? "UNVERIFIED" : (verified.Value ? "VERIFIED" : "FAILED VERIFICATION"));
		string value2 = ((exaggeration == 1.0) ? "" : ("::EXAG " + ExaggerationStamp.Format(exaggeration)));
		return $"{baseName}::{mode}{((mode == "ADAPTIVE") ? (" e=" + e.ToString("0.###", CultureInfo.InvariantCulture)) : "")}{value2}{(smoothed ? "::SMOOTHED" : "")}::{value}";
	}
}
