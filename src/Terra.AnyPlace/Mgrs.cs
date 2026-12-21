using System;
using Terra.Core;
using Terra.Geodesy;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.AnyPlace;

/// <summary>Military Grid Reference System (MGRS) codec for UTM zones (WGS 84). Polar (UPS) references are not supported.</summary>
public static class Mgrs
{
	private const string Cols = "ABCDEFGHJKLMNPQRSTUVWXYZ";

	private const string Rows = "ABCDEFGHJKLMNPQRSTUV";

	private static readonly Regex Pattern = new Regex(@"^\s*(\d{1,2})\s*([C-HJ-NP-X])\s*([A-HJ-NP-Z])\s*([A-HJ-NP-V])\s*(\d*)\s*(\d*)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static bool LooksLikeMgrs(string text)
	{
		Match m = Pattern.Match(text);
		if (!m.Success)
		{
			return false;
		}
		string a = m.Groups[5].Value;
		string b = m.Groups[6].Value;
		return (a.Length == b.Length && a.Length <= 5) || (b.Length == 0 && a.Length % 2 == 0 && a.Length <= 10);
	}

	private static string ColLetters(int zone)
	{
		int set = (zone - 1) % 3;
		return Cols.Substring(set * 8, 8);
	}

	private static int RowOffset(int zone)
	{
		return zone % 2 == 0 ? 5 : 0;
	}

	/// <summary>Reference with 1 to 5 digit pairs (5 = 1 m).</summary>
	public static string Format(double lat, double lon, int digits = 5)
	{
		if (digits < 0 || digits > 5)
		{
			throw new ArgumentOutOfRangeException(nameof(digits));
		}
		int zone = UtmZones.ZoneFor(lat, lon);
		if (zone == 0)
		{
			throw new ArgumentException("MGRS here needs a UTM zone; the polar caps (above 84 N, below 80 S) use UPS.");
		}
		UtmGrid.Position p = UtmGrid.FromLonLat(lat, lon);
		double e = p.Easting;
		double n = p.Northing;
		int e100 = (int)Math.Floor(e / 100000.0);
		int n100 = (int)Math.Floor(n / 100000.0);
		char colLetter = ColLetters(zone)[Num.Clamp(e100 - 1, 0, 7)];
		char rowLetter = Rows[((n100 + RowOffset(zone)) % 20 + 20) % 20];
		double eIn = e - e100 * 100000.0;
		double nIn = n - n100 * 100000.0;
		string ds = "";
		if (digits > 0)
		{
			double scale = Math.Pow(10.0, 5 - digits);
			int ei = (int)Math.Floor(eIn / scale);
			int ni = (int)Math.Floor(nIn / scale);
			ds = " " + ei.ToString(new string('0', digits), CultureInfo.InvariantCulture) + " " + ni.ToString(new string('0', digits), CultureInfo.InvariantCulture);
		}
		return zone.ToString("00", CultureInfo.InvariantCulture) + UtmZones.BandFor(lat, lon) + " " + colLetter + rowLetter + ds;
	}

	/// <summary>Parses a reference; returns the centre of the named square. accuracyM is half the square size.</summary>
	public static (double Lat, double Lon, double AccuracyM) Parse(string text)
	{
		Match m = Pattern.Match(text);
		if (!m.Success)
		{
			throw new FormatException(Bi.T("not an MGRS reference", "ce n'est pas une référence MGRS"));
		}
		int zone = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
		if (zone < 1 || zone > 60)
		{
			throw new FormatException(Bi.T("the zone must be 1 to 60", "le fuseau doit être de 1 à 60"));
		}
		char band = char.ToUpperInvariant(m.Groups[2].Value[0]);
		char colL = char.ToUpperInvariant(m.Groups[3].Value[0]);
		char rowL = char.ToUpperInvariant(m.Groups[4].Value[0]);
		string a = m.Groups[5].Value;
		string b = m.Groups[6].Value;
		string ePart;
		string nPart;
		if (b.Length > 0)
		{
			if (a.Length != b.Length)
			{
				throw new FormatException(Bi.T("the easting and northing need the same number of digits", "l'abscisse et l'ordonnée veulent le même nombre de chiffres"));
			}
			ePart = a;
			nPart = b;
		}
		else
		{
			if (a.Length % 2 != 0)
			{
				throw new FormatException(Bi.T("an odd number of digits cannot be split into easting and northing", "un nombre impair de chiffres ne se partage pas entre abscisse et ordonnée"));
			}
			ePart = a.Substring(0, a.Length / 2);
			nPart = a.Substring(a.Length / 2);
		}
		if (ePart.Length > 5)
		{
			throw new FormatException(Bi.T("at most 5 digits per coordinate", "au plus 5 chiffres par coordonnée"));
		}
		int colIdx = ColLetters(zone).IndexOf(colL);
		if (colIdx < 0)
		{
			throw new FormatException(Bi.T("the column letter " + colL + " does not exist in zone " + zone.ToString(CultureInfo.InvariantCulture), "la lettre de colonne " + colL + " n'existe pas dans le fuseau " + zone.ToString(CultureInfo.InvariantCulture)));
		}
		double e100 = (colIdx + 1) * 100000.0;
		int rowIdx = Rows.IndexOf(rowL);
		int rowAdj = ((rowIdx - RowOffset(zone)) % 20 + 20) % 20;
		double size = ePart.Length == 0 ? 100000.0 : Math.Pow(10.0, 5 - ePart.Length);
		double eIn = ePart.Length == 0 ? 0.0 : double.Parse(ePart, CultureInfo.InvariantCulture) * size;
		double nIn = nPart.Length == 0 ? 0.0 : double.Parse(nPart, CultureInfo.InvariantCulture) * size;
		double e = e100 + eIn;
		bool south = !UtmZones.IsNorthernBand(band);
		// the 100 km row letters repeat every 2000 km: choose the northing at or above the southern edge of the band
		double cm = UtmZones.CentralMeridian(zone);
		double bandSouth = UtmZones.BandSouth(band);
		double minN = double.MaxValue;
		foreach (double dlon in new[] { -3.0, 0.0, 3.0 })
		{
			UtmGrid.Position q = UtmGrid.FromLonLat(bandSouth, cm + dlon, zone);
			minN = Math.Min(minN, q.Northing);
		}
		double baseN = rowAdj * 100000.0;
		double n = baseN + nIn;
		double lowest = Math.Floor((minN - 10000.0 - baseN) / 2000000.0);
		n += Math.Max(0.0, Math.Ceiling((minN - 10000.0 - n) / 2000000.0)) * 2000000.0;
		_ = lowest;
		double c = size / 2.0;
		(double lat, double lon) = UtmGrid.ToLonLat(new UtmGrid.Position(zone, south, e + c, n + c));
		if (UtmZones.ZoneFor(lat, lon) != zone && Math.Abs(UtmZones.CentralMeridian(zone) - lon) > 3.5)
		{
			throw new FormatException(Bi.T("the reference lies outside its zone", "la référence est hors de son fuseau"));
		}
		return (lat, lon, size / 2.0 * 1.4142);
	}
}
