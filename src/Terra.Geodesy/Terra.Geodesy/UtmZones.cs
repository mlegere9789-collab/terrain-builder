using System;
using System.Globalization;

namespace Terra.Geodesy;

/// <summary>UTM / UPS zone logic for any point on Earth, with the Norway and Svalbard exceptions.</summary>
public static class UtmZones
{
	/// <summary>Latitude band letters from 80 S to 84 N (I and O are not used); X is 12 degrees high.</summary>
	public const string BandLetters = "CDEFGHJKLMNPQRSTUVWX";

	public const double UtmSouthLimit = -80.0;

	public const double UtmNorthLimit = 84.0;

	/// <summary>Zone number 1..60 for the position, or 0 where UTM is not defined (polar caps, use UPS).</summary>
	public static int ZoneFor(double lat, double lon)
	{
		if (double.IsNaN(lat) || double.IsInfinity(lat) || double.IsNaN(lon) || double.IsInfinity(lon))
		{
			throw new ArgumentException("Latitude and longitude must be finite numbers.");
		}
		if (lat > 90.0 || lat < -90.0)
		{
			throw new ArgumentException("Latitude must be between -90 and 90 degrees.");
		}
		if (lat > UtmNorthLimit || lat < UtmSouthLimit)
		{
			return 0;
		}
		lon = WrapLon(lon);
		int zone = (int)Math.Floor((lon + 180.0) / 6.0) + 1;
		zone = Clamp(zone, 1, 60);
		if (lat >= 56.0 && lat < 64.0 && lon >= 3.0 && lon < 12.0)
		{
			return 32;
		}
		if (lat >= 72.0)
		{
			if (lon >= 0.0 && lon < 9.0)
			{
				return 31;
			}
			if (lon >= 9.0 && lon < 21.0)
			{
				return 33;
			}
			if (lon >= 21.0 && lon < 33.0)
			{
				return 35;
			}
			if (lon >= 33.0 && lon < 42.0)
			{
				return 37;
			}
		}
		return zone;
	}

	/// <summary>Latitude band letter C..X, or 'A'/'B' (south polar, by longitude) and 'Y'/'Z' (north polar) outside UTM.</summary>
	public static char BandFor(double lat, double lon)
	{
		lon = WrapLon(lon);
		if (lat > UtmNorthLimit)
		{
			return lon < 0.0 ? 'Y' : 'Z';
		}
		if (lat < UtmSouthLimit)
		{
			return lon < 0.0 ? 'A' : 'B';
		}
		int i = (int)Math.Floor((lat - UtmSouthLimit) / 8.0);
		return BandLetters[Clamp(i, 0, BandLetters.Length - 1)];
	}

	public static bool IsNorthernBand(char band)
	{
		band = char.ToUpperInvariant(band);
		return band >= 'N' && band <= 'X' || band == 'Y' || band == 'Z';
	}

	/// <summary>Central meridian of a zone in degrees.</summary>
	public static double CentralMeridian(int zone)
	{
		if (zone < 1 || zone > 60)
		{
			throw new ArgumentOutOfRangeException(nameof(zone), "UTM zones are 1..60.");
		}
		return -183.0 + 6.0 * zone;
	}

	/// <summary>Southern edge latitude of a band letter (C = -80).</summary>
	public static double BandSouth(char band)
	{
		int i = BandLetters.IndexOf(char.ToUpperInvariant(band));
		if (i < 0)
		{
			throw new ArgumentException("Not a UTM latitude band: " + band);
		}
		return UtmSouthLimit + 8.0 * i;
	}

	/// <summary>"32T" style label.</summary>
	public static string Label(double lat, double lon)
	{
		int zone = ZoneFor(lat, lon);
		if (zone == 0)
		{
			return lat > 0.0 ? "UPS North" : "UPS South";
		}
		return zone.ToString("00", CultureInfo.InvariantCulture) + BandFor(lat, lon).ToString();
	}

	/// <summary>Scale factor of the UTM projection at a point (0.9996 on the central meridian); series to the fourth order, good to about 1e-7 inside a zone.</summary>
	public static double ScaleFactor(double lat, double lon, int zone)
	{
		double dl = Rad(WrapLon(lon - CentralMeridian(zone)));
		double c = Math.Cos(Rad(lat));
		double a = dl * c;
		double t = Math.Tan(Rad(lat));
		double eta2 = 0.006739496742 * c * c;
		return 0.9996 * (1.0 + a * a / 2.0 * (1.0 + eta2) + a * a * a * a / 24.0 * (5.0 - 4.0 * t * t));
	}

	/// <summary>The grid system for a position: WGS 84 UTM (with the Norway and Svalbard exceptions) or the universal polar stereographic grid beyond 84 N and 80 S.</summary>
	public static string EpsgFor(double lat, double lon)
	{
		int zone = ZoneFor(lat, lon);
		if (zone == 0)
		{
			return lat > 0.0 ? "EPSG:5041" : "EPSG:5042";
		}
		return (lat < 0.0 ? "EPSG:327" : "EPSG:326") + zone.ToString("00", CultureInfo.InvariantCulture);
	}

	private static double WrapLon(double lon)
	{
		double r = (lon + 180.0) % 360.0;
		if (r < 0.0)
		{
			r += 360.0;
		}
		return r - 180.0;
	}

	private static int Clamp(int v, int lo, int hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	private static double Rad(double deg)
	{
		return deg * Math.PI / 180.0;
	}
}
