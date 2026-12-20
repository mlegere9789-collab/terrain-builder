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

	/// <summary>Largest northing of a point in the northern hemisphere that UTM covers (84 N is 9 327 000 m at the equator-most zone edge; this allows a little slack).</summary>
	public const double MaxNorthernNorthing = 9350000.0;

	/// <summary>Smallest northing of a point in the southern hemisphere that UTM covers (80 S is 1 116 000 m).</summary>
	public const double MinSouthernNorthing = 1100000.0;

	/// <summary>Is this northing possible in this hemisphere inside UTM (84 N .. 80 S)?  A northern northing above 9.35 million or a southern one below 1.1 million lies in the polar caps, where UPS is used.</summary>
	public static bool NorthingPossible(bool south, double northing)
	{
		if (south)
		{
			return northing >= MinSouthernNorthing && northing <= 10000000.0;
		}
		return northing >= 0.0 && northing <= MaxNorthernNorthing;
	}

	/// <summary>
	/// Decides the hemisphere of a UTM reference written with one letter after the zone ("37S 257000 9858000", "UTM 37S ...", "18T ...").
	/// A letter C..X except N and S is a latitude band (C..M south, P..X north) and the band is checked against the position.
	/// N is the northern hemisphere.  S is ambiguous without the word UTM: it is the southern hemisphere in the usual spelling of a
	/// UTM zone ("UTM 37S") but also a latitude band (32 to 40 degrees north); it is resolved by which reading gives a possible northing,
	/// and when BOTH are possible this throws a FormatException that asks the user to say north or south.  Impossible northings are rejected.
	/// </summary>
	/// <param name="note">Set when the reading involved an assumption the user should know about.</param>
	public static bool ReadHemisphere(int zone, char letter, bool keyword, double easting, double northing, out string note)
	{
		note = null;
		letter = char.ToUpperInvariant(letter);
		if (letter == 'N')
		{
			RequirePossible(false, northing, zone);
			return false;
		}
		if (letter == 'S')
		{
			bool hemisphereOk = NorthingPossible(true, northing);
			if (keyword)
			{
				RequirePossible(true, northing, zone);
				return true;
			}
			bool bandOk = NorthingPossible(false, northing) && BandContainsPosition('S', zone, easting, northing);
			if (hemisphereOk && bandOk)
			{
				throw new FormatException("'" + zone.ToString(CultureInfo.InvariantCulture) + "S' is ambiguous: it can be the southern hemisphere of UTM zone " + zone.ToString(CultureInfo.InvariantCulture)
					+ " or latitude band S (32 to 40 degrees north). Write 'UTM " + zone.ToString(CultureInfo.InvariantCulture) + " south " + FormatNum(easting) + " " + FormatNum(northing) + "' or 'UTM " + zone.ToString(CultureInfo.InvariantCulture) + " north ...'");
			}
			if (hemisphereOk)
			{
				note = "'" + zone.ToString(CultureInfo.InvariantCulture) + "S' was read as the southern hemisphere of UTM zone " + zone.ToString(CultureInfo.InvariantCulture)
					+ " because northing " + FormatNum(northing) + " is impossible for latitude band S (32 to 40 degrees north).";
				return true;
			}
			if (bandOk)
			{
				note = "'" + zone.ToString(CultureInfo.InvariantCulture) + "S' was read as latitude band S (northern hemisphere, 32 to 40 degrees north) because northing " + FormatNum(northing) + " is impossible in the southern hemisphere.";
				return false;
			}
			throw new FormatException("northing " + FormatNum(northing) + " is not possible for '" + zone.ToString(CultureInfo.InvariantCulture) + "S': southern hemisphere needs 1 100 000 to 10 000 000, latitude band S (northern) 3 500 000 to 4 500 000 (about). Say north or south explicitly.");
		}
		if (BandLetters.IndexOf(letter) < 0)
		{
			throw new FormatException("'" + letter + "' is not a UTM latitude band (C-X without I and O) nor a hemisphere (N/S)");
		}
		bool south = !IsNorthernBand(letter);
		RequirePossible(south, northing, zone);
		if (!BandContainsPosition(letter, zone, easting, northing))
		{
			throw new FormatException("the position is not inside latitude band " + letter + " (" + BandSouth(letter).ToString("0", CultureInfo.InvariantCulture) + " to "
				+ (BandSouth(letter) + (letter == 'X' ? 12.0 : 8.0)).ToString("0", CultureInfo.InvariantCulture) + " degrees); check the band letter or the northing");
		}
		return south;
	}

	private static string FormatNum(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	private static void RequirePossible(bool south, double northing, int zone)
	{
		if (!NorthingPossible(south, northing))
		{
			throw new FormatException("UTM northing " + FormatNum(northing) + " is impossible in the " + (south ? "southern" : "northern") + " hemisphere ("
				+ (south ? "1 100 000 to 10 000 000, south of 80 S is UPS" : "0 to 9 350 000, north of 84 N is UPS") + "). Check the hemisphere (north / south) and the northing.");
		}
	}

	private static bool BandContainsPosition(char band, int zone, double easting, double northing)
	{
		bool south = !IsNorthernBand(band);
		if (!NorthingPossible(south, northing))
		{
			return false;
		}
		double lat = CrsTransformer.Create(CrsRegistry.UtmCode(zone, south), "EPSG:4326").Transform(easting, northing).Y;
		double bs = BandSouth(band);
		return lat >= bs - 0.01 && lat <= bs + (band == 'X' ? 12.0 : 8.0) + 0.01;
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
