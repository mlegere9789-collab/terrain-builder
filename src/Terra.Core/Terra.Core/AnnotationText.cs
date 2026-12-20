using System;
using System.Globalization;

namespace Terra.Core;

/// <summary>
/// The words written as text objects on the drawing sheet of a build (QC-4 M-3, m-12): what the colours show, the coordinate system and origin, the surface mode and exaggeration, the vertical system.
/// They come from the string table and so follow the language of the person; the vertical-system line names the datum of the job (an EPSG code or the conversion mode), never a country by default.
/// </summary>
public static class AnnotationText
{
	/// <summary>The vertical-system line: "altitudes EPSG:5720", "altitudes EPSG:XXXX, +1.5 m offset", or the conversion to ellipsoidal heights.</summary>
	public static string Vertical(DatumContext datum)
	{
		string offset = datum.Offset != 0.0 ? Localization.F("ann.vert.offset", datum.Offset.ToString("+0.###;-0.###", CultureInfo.InvariantCulture)) : "";
		if (datum.Mode != HeightMode.Ign69ToEllipsoidal)
		{
			string vertical = (datum.Vertical ?? "").Contains("5720") ? "IGN69 (EPSG:5720)" : (datum.Vertical ?? "");
			return Localization.F("ann.vert.alt", vertical, offset);
		}
		string stated = datum.Vertical ?? "";
		bool french = stated.Length == 0 || stated.Contains("5720") || stated.Contains("5721");
		return Localization.F(french ? "ann.vert.ellip" : "ann.vert.ellip.generic", offset);
	}

	public static string ColoursShow(string colourMode)
	{
		return Localization.F("ann.colours", colourMode);
	}

	/// <summary>"coordinate system, vertical system; origin X ... Y ...".</summary>
	public static string Origin(string? horizontal, string vertical, double originX, double originY)
	{
		string crs = !string.IsNullOrEmpty(horizontal) ? horizontal! : Localization.T("ann.nocrs");
		return Localization.F("ann.origin", crs, vertical, originX.ToString("0.###", CultureInfo.InvariantCulture), originY.ToString("0.###", CultureInfo.InvariantCulture));
	}

	public static string ModeWord(SurfaceMode mode)
	{
		string key = "ann.mode." + mode.ToString();
		string word = Localization.T(key);
		return word == key ? mode.ToString() : word;
	}

	/// <summary>"Exact grid; vertical exaggeration 1".</summary>
	public static string Mode(SurfaceMode mode, double exaggeration)
	{
		return Localization.F("ann.exag", ModeWord(mode), exaggeration.ToString("0.###", CultureInfo.InvariantCulture));
	}

	public static string Badge(string status)
	{
		string key = "ann.badge." + (status ?? "").Replace(' ', '_');
		string word = Localization.T(key);
		return word == key ? status ?? "" : word;
	}

	/// <summary>"Terrain Builder 1.0.1; VERIFIED".</summary>
	public static string Brand(string plugin, string status)
	{
		return Localization.F("ann.brand", plugin, Badge(status));
	}
}
