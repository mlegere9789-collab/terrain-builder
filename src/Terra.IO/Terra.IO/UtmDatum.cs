using System.Globalization;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public static class UtmDatum
{
	private static string Norm(string s)
	{
		char[] array = new char[s.Length];
		int length = 0;
		foreach (char c in s)
		{
			if (char.IsLetterOrDigit(c))
			{
				array[length++] = char.ToLowerInvariant(c);
			}
		}
		return new string(array, 0, length);
	}

	public static string? Resolve(string? datumName, int zone, bool south)
	{
		string text = Norm(datumName ?? "");
		string text2 = null;
		if (text.Length == 0 || text.Contains("wgs84") || text.Contains("wgs1984") || text.Contains("worldgeodeticsystem1984") || text == "wgs" || text.Contains("itrf"))
		{
			text2 = (south ? "EPSG:327" : "EPSG:326") + zone.ToString("00", CultureInfo.InvariantCulture);
		}
		else if (!south && (text.Contains("etrs") || text.Contains("etrf") || text.Contains("europeanterrestrial") || text.Contains("rgf93") || text.Contains("rgf1993") || text == "grs1980"))
		{
			text2 = "EPSG:258" + zone.ToString("00", CultureInfo.InvariantCulture);
		}
		else if (!south && (text.Contains("nad83") || text.Contains("northamerican1983") || text.Contains("northamericandatum1983")))
		{
			text2 = "EPSG:269" + zone.ToString("00", CultureInfo.InvariantCulture);
		}
		else if (!south && (text.Contains("nad27") || text.Contains("northamerican1927") || text.Contains("northamericandatum1927")))
		{
			text2 = "EPSG:267" + zone.ToString("00", CultureInfo.InvariantCulture);
		}
		else if (!south && (text.Contains("ed50") || text.Contains("european1950") || text.Contains("europeandatum1950")))
		{
			text2 = "EPSG:230" + zone.ToString("00", CultureInfo.InvariantCulture);
		}
		if (text2 == null || !CrsRegistry.TryGet(text2, out ICrs _))
		{
			return null;
		}
		return text2;
	}

	public static string? ResolveGeographic(string? datumName)
	{
		string text = Norm(datumName ?? "");
		string text2 = null;
		if (text.Length == 0 || text.Contains("wgs84") || text.Contains("wgs1984") || text.Contains("worldgeodeticsystem1984") || text == "wgs" || text.Contains("itrf"))
		{
			text2 = "EPSG:4326";
		}
		else if (text.Contains("etrs") || text.Contains("etrf") || text.Contains("europeanterrestrial") || text.Contains("rgf93") || text.Contains("rgf1993") || text == "grs1980")
		{
			text2 = "EPSG:4258";
		}
		else if (text.Contains("nad83") || text.Contains("northamerican1983") || text.Contains("northamericandatum1983"))
		{
			text2 = "EPSG:4269";
		}
		else if (text.Contains("nad27") || text.Contains("northamerican1927") || text.Contains("northamericandatum1927"))
		{
			text2 = "EPSG:4267";
		}
		else if (text.Contains("ed50") || text.Contains("european1950") || text.Contains("europeandatum1950"))
		{
			text2 = "EPSG:4230";
		}
		if (text2 == null || !CrsRegistry.TryGet(text2, out ICrs _))
		{
			return null;
		}
		return text2;
	}

	public static Msg GeographicRefusal(string datum, string path)
	{
		return Messages.E110("geographic coordinates on the datum '" + datum + "' (only WGS 84, ETRS89 / RGF93, NAD83, NAD27 and European 1950 are known; reading it as WGS 84 would shift the model by tens to hundreds of metres)", path);
	}

	public static Msg Refusal(string datum, int zone, bool south, string path)
	{
		return Messages.E110($"UTM zone {zone}{(south ? "S" : "N")} on the datum '{datum}' (only WGS 84, ETRS89 / RGF93, NAD83, NAD27 and European 1950 are known; reading it as WGS 84 would shift the model by tens to hundreds of metres)", path);
	}
}
