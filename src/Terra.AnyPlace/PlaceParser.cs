using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>
/// Understands a place typed by a person, anywhere on Earth: "Utrecht, Netherlands", decimal degrees, degrees-minutes-seconds with
/// hemisphere letters (English and French), ISO 6709, UTM, MGRS, plus codes, map links, and "EPSG:code x y".
/// Offline; nothing is sent anywhere. No country is assumed: a bare pair of numbers is a latitude and longitude.
/// </summary>
public static class PlaceParser
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private const RegexOptions Ro = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

	public static PlaceFix Parse(string text)
	{
		PlaceFix fix;
		Msg error;
		if (TryParse(text, out fix, out error))
		{
			return fix;
		}
		throw new TerraException(error);
	}

	public static bool TryParse(string text, out PlaceFix fix, out Msg error)
	{
		fix = null;
		error = null;
		if (string.IsNullOrWhiteSpace(text))
		{
			error = AnyPlaceMessages.E1040("");
			return false;
		}
		string s = Clean(text);
		try
		{
			// a code written with a hyphen between its parts (Japan, Poland, Portugal, Brazil, a ZIP+4) would be read as a pair of numbers: it is tried as a postal code first
			// (a coordinate has a decimal point, or a space or comma before its minus sign)
			if (HyphenCode.IsMatch(s) && s.IndexOf('.') < 0 && TryPostal(s, text, out fix, out error))
			{
				return fix != null;
			}
			fix = TryLink(s) ?? TryEpsg(s) ?? TryPlusCode(s) ?? TryMgrs(s) ?? TryUtm(s) ?? TryLatLon(s);
			if (fix != null)
			{
				return true;
			}
			// a postal code (with or without the country, a region or the name of the place): the country is told by the shape of the code or by the word typed with it
			if (TryPostal(s, text, out fix, out error))
			{
				return fix != null;
			}
		}
		catch (FormatException ex)
		{
			error = AnyPlaceMessages.E1040(text.Trim() + " - " + ex.Message);
			return false;
		}
		catch (CrsException ex)
		{
			error = AnyPlaceMessages.E1040(text.Trim() + " - " + ex.Message);
			return false;
		}
		return TryName(s, text, out fix, out error);
	}

	private static readonly Regex HyphenCode = new Regex(@"[A-Za-z0-9]-[A-Za-z0-9]", RegexOptions.CultureInvariant);

	/// <summary>True when the text held a postal code the table knows: fix is the place, or null and error says which one (several countries use the code).</summary>
	private static bool TryPostal(string s, string original, out PlaceFix fix, out Msg error)
	{
		fix = null;
		error = null;
		IReadOnlyList<PostalMatch> postal = PostalCodes.Find(s);
		if (postal.Count == 1)
		{
			fix = FromPostal(postal[0]);
			return true;
		}
		if (postal.Count > 1)
		{
			error = AnyPlaceMessages.E1410(original.Trim(), postal);
			return true;
		}
		return false;
	}

	// ------------------------------------------------------------------ cleaning

	internal static string Clean(string raw)
	{
		StringBuilder sb = new StringBuilder(raw.Length);
		foreach (char c in raw.Trim())
		{
			switch (c)
			{
			case '`':
			case '\u00b4':
			case 'ʹ':
			case '‘':
			case '’':
			case '′':
				sb.Append('\'');
				break;
			case 'ʺ':
			case '“':
			case '”':
			case '″':
				sb.Append('"');
				break;
			case 'º':
			case '\u02da':
			case '∘':
				sb.Append('°');
				break;
			case '–':
			case '—':
			case '−':
				sb.Append('-');
				break;
			case '\u00a0':
			case '\u2009':
			case '\u202f':
			case '\t':
				sb.Append(' ');
				break;
			default:
				sb.Append(c);
				break;
			}
		}
		return sb.ToString().Replace("''", "\"");
	}

	private static double Dbl(string s)
	{
		return double.Parse(s.Replace(',', '.'), NumberStyles.Float, Inv);
	}

	private static PlaceFix Exact(double lat, double lon, PlaceKind kind, string label, double acc, string country = "")
	{
		CheckRange(lat, lon);
		return new PlaceFix(lat, lon, kind, label, acc, country);
	}

	private static void CheckRange(double lat, double lon)
	{
		if (!Num.Finite(lat) || !Num.Finite(lon) || lat < -90.0 || lat > 90.0)
		{
			throw new FormatException(Bi.T("the latitude must be between -90 and 90", "la latitude doit être comprise entre -90 et 90"));
		}
		if (lon < -180.0 || lon > 180.0)
		{
			throw new FormatException(Bi.T("the longitude must be between -180 and 180", "la longitude doit être comprise entre -180 et 180"));
		}
	}

	// ------------------------------------------------------------------ links

	private static readonly Regex[] LinkPatterns =
	{
		new Regex(@"!3d(-?\d+(?:\.\d+)?)!4d(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant),
		new Regex(@"@(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant),
		new Regex(@"#map=\d+/(-?\d+(?:\.\d+)?)/(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant),
		new Regex(@"[?&]mlat=(-?\d+(?:\.\d+)?)&mlon=(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant),
		new Regex(@"^geo:(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant),
		new Regex(@"[?&](?:q|ll|query|center|sll)=(-?\d+(?:\.\d+)?)(?:,|%2C)(-?\d+(?:\.\d+)?)", Ro | RegexOptions.CultureInvariant)
	};

	private static PlaceFix TryLink(string s)
	{
		if (!(s.StartsWith("http", StringComparison.OrdinalIgnoreCase) || s.StartsWith("geo:", StringComparison.OrdinalIgnoreCase) || s.Contains("maps.") || s.Contains("openstreetmap")))
		{
			return null;
		}
		foreach (Regex r in LinkPatterns)
		{
			Match m = r.Match(s);
			if (m.Success)
			{
				return Exact(Dbl(m.Groups[1].Value), Dbl(m.Groups[2].Value), PlaceKind.MapLink, "", 1.0);
			}
		}
		throw new FormatException(Bi.T("no position found in this link", "aucune position trouvée dans ce lien"));
	}

	// ------------------------------------------------------------------ EPSG:code x y

	private static readonly Regex EpsgPattern = new Regex(@"^(?<crs>(?:EPSG|ESRI|IGNF|OGC)\s*:\s*[A-Za-z0-9]+|CRS84)\s+(?<a>[+-]?\d[\d\s]*(?:[.,]\d+)?)\s*[;, ]\s*(?<b>[+-]?\d[\d\s]*(?:[.,]\d+)?)$", Ro | RegexOptions.CultureInvariant);

	private static PlaceFix TryEpsg(string s)
	{
		Match m = EpsgPattern.Match(s);
		if (!m.Success)
		{
			return null;
		}
		string crsText = Regex.Replace(m.Groups["crs"].Value, @"\s+", "", RegexOptions.CultureInvariant);
		if (crsText.Equals("CRS84", StringComparison.OrdinalIgnoreCase))
		{
			crsText = "OGC:CRS84";
		}
		ICrs crs = CrsParser.Parse(crsText);
		double a = Dbl(m.Groups["a"].Value.Replace(" ", ""));
		double b = Dbl(m.Groups["b"].Value.Replace(" ", ""));
		double lat;
		double lon;
		if (crs.Kind == CrsKind.Geographic)
		{
			bool latFirst = crs.AxisDirections.StartsWith("N", StringComparison.OrdinalIgnoreCase);
			lat = latFirst ? a : b;
			lon = latFirst ? b : a;
		}
		else
		{
			CrsTransformer t = CrsTransformer.Create(crs.Id, "OGC:CRS84");
			(double x, double y, double _) = t.Transform(a, b);
			lon = x;
			lat = y;
		}
		return Exact(lat, lon, PlaceKind.CrsCoordinates, crs.Id, 1.0);
	}

	// ------------------------------------------------------------------ plus codes

	private static readonly Regex PlusPattern = new Regex(@"^(?<code>[23456789CFGHJMPQRVWX0]{2,8}\+[23456789CFGHJMPQRVWX]{0,7})(?:[\s,]+(?<rest>.+))?$", Ro | RegexOptions.CultureInvariant);

	private static PlaceFix TryPlusCode(string s)
	{
		Match m = PlusPattern.Match(s);
		if (!m.Success)
		{
			return null;
		}
		string code = m.Groups["code"].Value.ToUpperInvariant();
		if (!PlusCode.IsValidShape(code))
		{
			return null;
		}
		if (PlusCode.IsFull(code))
		{
			(double lat, double lon, double h, double w) = PlusCode.Decode(code);
			double acc = Math.Max(h * 111320.0, w * 111320.0 * Math.Max(0.05, Math.Cos(Num.Rad(lat)))) / 2.0;
			return Exact(lat, lon, PlaceKind.PlusCode, code, Math.Max(acc, 0.5));
		}
		string rest = m.Groups["rest"].Success ? m.Groups["rest"].Value.Trim() : "";
		if (rest.Length == 0)
		{
			throw new FormatException(Bi.T("a short plus code needs a nearby place, for example \"" + code + " Utrecht, Netherlands\"", "un code plus court a besoin d'un lieu proche, par exemple \"" + code + " Utrecht, Pays-Bas\""));
		}
		PlaceFix near;
		Msg err;
		if (!TryName(Clean(rest), rest, out near, out err))
		{
			// maybe coordinates
			near = TryLatLon(Clean(rest));
			if (near == null)
			{
				throw new FormatException(Bi.T("the place \"" + rest + "\" next to the short code was not found", "le lieu \"" + rest + "\" à côté du code court est introuvable"));
			}
		}
		string full = PlusCode.RecoverNearest(code, near.Lat, near.Lon);
		(double lat2, double lon2, double h2, double w2) = PlusCode.Decode(full);
		double acc2 = Math.Max(h2 * 111320.0, w2 * 111320.0 * Math.Max(0.05, Math.Cos(Num.Rad(lat2)))) / 2.0;
		return Exact(lat2, lon2, PlaceKind.PlusCode, full, Math.Max(acc2, 0.5), near.Country);
	}

	// ------------------------------------------------------------------ MGRS

	private static PlaceFix TryMgrs(string s)
	{
		if (!Mgrs.LooksLikeMgrs(s))
		{
			return null;
		}
		(double lat, double lon, double acc) = Mgrs.Parse(s);
		return Exact(lat, lon, PlaceKind.Mgrs, Regex.Replace(s.ToUpperInvariant(), @"\s+", " ", RegexOptions.CultureInvariant).Trim(), acc);
	}

	// ------------------------------------------------------------------ UTM

	private static readonly Regex UtmPattern = new Regex(
		@"^(?<kw>(?:UTM|zone)\s*[: ]*)?(?:zone\s*)?(?<zone>\d{1,2})\s*(?:(?<band>[C-HJ-NP-X])|(?<hemi>north|south|nord|sud))?\s*[,;]?\s*(?:(?<hemi2>north|south|nord|sud)\s*[,;]?\s*)?(?:E\s*|easting\s*[=:]?\s*)?(?<e>\d[\d\s]*(?:[.,]\d+)?)\s*(?:m|mE|E)?\s*[,;/ ]\s*(?:N\s*|northing\s*[=:]?\s*)?(?<n>\d[\d\s]*(?:[.,]\d+)?)\s*(?:m|mN|N)?$", Ro | RegexOptions.CultureInvariant);

	private static PlaceFix TryUtm(string s)
	{
		Match m = UtmPattern.Match(s);
		if (!m.Success)
		{
			return null;
		}
		int zone = int.Parse(m.Groups["zone"].Value, Inv);
		if (zone < 1 || zone > 60)
		{
			return null;
		}
		double e = Dbl(m.Groups["e"].Value.Replace(" ", ""));
		double n = Dbl(m.Groups["n"].Value.Replace(" ", ""));
		bool hasKeyword = m.Groups["kw"].Success && m.Groups["kw"].Value.Length > 0;
		string utmReadNote = null;
		string bandText = m.Groups["band"].Value;
		string hemiText = m.Groups["hemi"].Success ? m.Groups["hemi"].Value : (m.Groups["hemi2"].Success ? m.Groups["hemi2"].Value : "");
		bool south;
		List<Msg> notes = new List<Msg>();
		if (hemiText.Length == 0 && bandText.Length == 0 && !hasKeyword)
		{
			return null;
		}
		if (e < 100000.0 || e > 900000.0)
		{
			throw new FormatException(Bi.T("a UTM easting is between 100 000 and 900 000 m", "une abscisse UTM est comprise entre 100 000 et 900 000 m"));
		}
		if (n < 0.0 || n > 10000000.0)
		{
			throw new FormatException(Bi.T("a UTM northing is between 0 and 10 000 000 m", "une ordonnée UTM est comprise entre 0 et 10 000 000 m"));
		}
		if (hemiText.Length > 0)
		{
			south = hemiText.StartsWith("s", StringComparison.OrdinalIgnoreCase);
			if (!UtmZones.NorthingPossible(south, n))
			{
				throw new FormatException(Bi.T("UTM northing " + Num.F(n, 0) + " is impossible in the " + (south ? "southern" : "northern") + " hemisphere (north: 0 to 9 350 000, south of 80 S: 1 100 000 to 10 000 000); check north / south and the northing", "l'ordonnée UTM " + Num.F(n, 0) + " est impossible dans l'hémisphère " + (south ? "sud" : "nord") + " (nord : 0 à 9 350 000, au sud de 80 S : 1 100 000 à 10 000 000) ; vérifiez nord / sud et l'ordonnée"));
			}
		}
		else if (bandText.Length > 0)
		{
			// one letter: N or S name the hemisphere with the word UTM and are checked against the northing without it; other letters are latitude bands
			south = UtmZones.ReadHemisphere(zone, bandText[0], hasKeyword, e, n, out string readNote);
			if (readNote != null)
			{
				utmReadNote = readNote;
			}
		}
		else
		{
			if (!hasKeyword)
			{
				return null;
			}
			throw new FormatException(Bi.T("say north or south (for example \"UTM 31 north 500000 5770000\") or give the latitude band letter", "dites nord ou sud (par exemple \"UTM 31 nord 500000 5770000\") ou donnez la lettre de bande de latitude"));
		}
		(double lat, double lon) = UtmGrid.ToLonLat(new UtmGrid.Position(zone, south, e, n));
		CheckRange(lat, lon);
		return Exact(lat, lon, PlaceKind.Utm, "UTM " + zone.ToString(Inv) + (south ? "S" : "N") + (utmReadNote == null ? "" : " (" + utmReadNote + ")"), 1.0);
	}

	// ------------------------------------------------------------------ latitude / longitude

	private sealed class Component
	{
		public double Value;
		public char Hem;
		public bool HasSign;
		public bool Negative;
		public bool HasMinutes;
		public bool HasSeconds;
		public bool Marked;
		public string Label = "";
	}

	private static readonly Regex Iso6709 = new Regex(@"^(?<lat>[+-]\d{2,6}(?:\.\d+)?)(?<lon>[+-]\d{3,7}(?:\.\d+)?)(?:[+-]\d+(?:\.\d+)?)?/?$", Ro | RegexOptions.CultureInvariant);

	private static readonly Regex LabelWords = new Regex(@"\b(?:latitude|longitude|lat|lon|lng|long)\b\s*[=:]?", Ro | RegexOptions.CultureInvariant);

	private static double CompactToDeg(string digits, int degDigits)
	{
		string intPart = digits.Contains('.') ? digits.Substring(0, digits.IndexOf('.')) : digits;
		string frac = digits.Contains('.') ? digits.Substring(digits.IndexOf('.')) : "";
		double deg = double.Parse(intPart.Substring(0, degDigits), Inv);
		double min = intPart.Length > degDigits ? double.Parse(intPart.Substring(degDigits, Math.Min(2, intPart.Length - degDigits)), Inv) : 0.0;
		double sec = intPart.Length > degDigits + 2 ? double.Parse(intPart.Substring(degDigits + 2) + frac, Inv) : 0.0;
		if (intPart.Length <= degDigits + 2 && frac.Length > 0)
		{
			if (intPart.Length == degDigits)
			{
				return deg + double.Parse("0" + frac, Inv);
			}
			min = double.Parse(intPart.Substring(degDigits) + frac, Inv);
		}
		if (min >= 60.0 || sec >= 60.0)
		{
			throw new FormatException(Bi.T("minutes and seconds must be below 60", "les minutes et les secondes doivent être inférieures à 60"));
		}
		return deg + min / 60.0 + sec / 3600.0;
	}

	private static PlaceFix TryLatLon(string s)
	{
		Match iso = Iso6709.Match(s);
		if (iso.Success)
		{
			string a = iso.Groups["lat"].Value;
			string b = iso.Groups["lon"].Value;
			double lat = CompactToDeg(a.Substring(1), 2) * (a[0] == '-' ? -1 : 1);
			double lon = CompactToDeg(b.Substring(1), 3) * (b[0] == '-' ? -1 : 1);
			return Exact(lat, lon, PlaceKind.Iso6709, "", 1.0);
		}
		bool anyDigit = s.Any(char.IsDigit);
		if (!anyDigit)
		{
			return null;
		}
		string t = s;
		bool labelLat = false;
		bool labelLonFirst = false;
		Match lw = LabelWords.Match(t);
		if (lw.Success)
		{
			string w = lw.Value.ToLowerInvariant();
			labelLonFirst = w.StartsWith("lon", StringComparison.Ordinal) || w.StartsWith("lng", StringComparison.Ordinal) || w.StartsWith("long", StringComparison.Ordinal);
			labelLat = !labelLonFirst;
			t = LabelWords.Replace(t, " ");
		}
		t = Regex.Replace(t, @"\b(north|nord)\b", "N", Ro | RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\b(south|sud)\b", "S", Ro | RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\b(east|est)\b", "E", Ro | RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\b(west|ouest)\b", "W", Ro | RegexOptions.CultureInvariant);
		t = t.Trim();
		// only characters that can belong to a coordinate pair; anything else means this is not a pair
		if (Regex.IsMatch(t, @"[^0-9NSEWO\s.,;:/'""°+\-dDmMsS=]", RegexOptions.CultureInvariant))
		{
			return null;
		}
		string[] halves = SplitPair(t);
		if (halves == null)
		{
			return null;
		}
		Component c1 = ParseComponent(halves[0]);
		Component c2 = ParseComponent(halves[1]);
		if (c1 == null || c2 == null)
		{
			return null;
		}
		return Assemble(c1, c2, labelLat, labelLonFirst, s);
	}

	private static string[] SplitPair(string t)
	{
		string x = t.Replace(':', ' ');
		bool hasHem = Regex.IsMatch(x, @"[NSEWO]", RegexOptions.CultureInvariant);
		// explicit separators between the two coordinates
		int semi = x.IndexOf(';');
		if (semi > 0)
		{
			return new[] { x.Substring(0, semi), x.Substring(semi + 1) };
		}
		int slash = x.IndexOf('/');
		if (slash > 0)
		{
			return new[] { x.Substring(0, slash), x.Substring(slash + 1) };
		}
		int commas = x.Count(c => c == ',');
		bool hasDot = x.Contains('.');
		if (commas == 1 && (hasDot || hasHem || Regex.IsMatch(x, @"^\s*[+-]?\d+\s*,\s*[+-]?\d+\s*$", RegexOptions.CultureInvariant)))
		{
			int i = x.IndexOf(',');
			return new[] { x.Substring(0, i), x.Substring(i + 1) };
		}
		if (commas >= 1 && !hasDot)
		{
			// decimal commas: "43,759875 7,463186" or "43,759875 , 7,463186"
			Match dc = Regex.Match(x, @"^\s*([+-]?\d+,\d+)\s*,?\s+([+-]?\d+,\d+)\s*$", RegexOptions.CultureInvariant);
			if (dc.Success)
			{
				return new[] { dc.Groups[1].Value, dc.Groups[2].Value };
			}
		}
		if (commas >= 2 && hasDot)
		{
			int i = x.IndexOf(',');
			return new[] { x.Substring(0, i), x.Substring(i + 1) };
		}
		x = x.Replace(',', '.') == x ? x : x; // keep text, commas as decimal points are handled in ParseComponent
		string trimmed = x.Trim();
		if (hasHem)
		{
			string first = trimmed.TrimStart();
			bool prefixStyle = first.Length > 0 && "NSEWO".IndexOf(char.ToUpperInvariant(first[0])) >= 0;
			List<int> letters = new List<int>();
			for (int i = 0; i < trimmed.Length; i++)
			{
				if ("NSEWO".IndexOf(trimmed[i]) >= 0 || (trimmed[i] >= 'a' && "nsewo".IndexOf(trimmed[i]) >= 0 && IsHemisphereLowercase(trimmed, i)))
				{
					letters.Add(i);
				}
			}
			if (letters.Count == 2)
			{
				return prefixStyle ? new[] { trimmed.Substring(0, letters[1]), trimmed.Substring(letters[1]) } : new[] { trimmed.Substring(0, letters[0] + 1), trimmed.Substring(letters[0] + 1) };
			}
			if (letters.Count == 1)
			{
				return null;
			}
			return null;
		}
		MatchCollection nums = Regex.Matches(trimmed, @"[+-]?\d+(?:[.,]\d+)?", RegexOptions.CultureInvariant);
		bool marks = Regex.IsMatch(trimmed, @"[°'""dDmM]", RegexOptions.CultureInvariant);
		int count = nums.Count;
		int per = count == 2 ? 1 : (count == 4 ? 2 : (count == 6 ? 3 : 0));
		if (per == 0)
		{
			return null;
		}
		if (per == 1 && marks && count == 2)
		{
			// "43°45' 7°27'" would be 4 numbers; with 2 numbers marks like ° are fine
		}
		int cut = nums[per].Index;
		return new[] { trimmed.Substring(0, cut), trimmed.Substring(cut) };
	}

	private static bool IsHemisphereLowercase(string s, int i)
	{
		return false;
	}

	private static readonly Regex ComponentPattern = new Regex(
		@"^\s*(?<pre>[NSEWO])?\s*(?<sign>[+-])?\s*(?<d>\d+(?:[.,]\d+)?)\s*(?:°|d(?![a-df-mp-rt-vx-z]))?\s*(?:(?<m>\d+(?:[.,]\d+)?)\s*(?:'|m(?![a-df-mp-rt-vx-z]))?\s*(?:(?<s>\d+(?:[.,]\d+)?)\s*(?:""|s(?![a-df-mp-rt-vx-z]))?)?)?\s*(?<post>[NSEWO])?\s*$", Ro | RegexOptions.CultureInvariant);

	private static Component ParseComponent(string text)
	{
		string t = text.Trim();
		if (t.Length == 0)
		{
			return null;
		}
		Match m = ComponentPattern.Match(t);
		if (!m.Success)
		{
			return null;
		}
		Component c = new Component();
		string pre = m.Groups["pre"].Value.ToUpperInvariant();
		string post = m.Groups["post"].Value.ToUpperInvariant();
		if (pre.Length > 0 && post.Length > 0)
		{
			throw new FormatException(Bi.T("a hemisphere letter is given twice", "une lettre d'hémisphère est donnée deux fois"));
		}
		string hem = pre.Length > 0 ? pre : post;
		c.Hem = hem.Length > 0 ? (hem[0] == 'O' ? 'W' : hem[0]) : '\0';
		c.HasSign = m.Groups["sign"].Success && m.Groups["sign"].Value.Length > 0;
		c.Negative = c.HasSign && m.Groups["sign"].Value == "-";
		if (c.HasSign && c.Hem != '\0')
		{
			throw new FormatException(Bi.T("a plus or minus sign and a hemisphere letter cannot both be given", "un signe plus ou moins et une lettre d'hémisphère ne peuvent pas être donnés ensemble"));
		}
		double d = Dbl(m.Groups["d"].Value);
		double mi = m.Groups["m"].Success ? Dbl(m.Groups["m"].Value) : 0.0;
		double se = m.Groups["s"].Success ? Dbl(m.Groups["s"].Value) : 0.0;
		c.HasMinutes = m.Groups["m"].Success;
		c.HasSeconds = m.Groups["s"].Success;
		if (c.HasMinutes && (mi >= 60.0 || (c.HasSeconds && Math.Abs(mi - Math.Floor(mi)) > 1e-12)))
		{
			if (mi >= 60.0)
			{
				throw new FormatException(Bi.T("minutes and seconds must be below 60", "les minutes et les secondes doivent être inférieures à 60"));
			}
			throw new FormatException(Bi.T("minutes must be whole when seconds are given", "les minutes doivent être entières quand des secondes sont données"));
		}
		if (c.HasSeconds && se >= 60.0)
		{
			throw new FormatException(Bi.T("minutes and seconds must be below 60", "les minutes et les secondes doivent être inférieures à 60"));
		}
		if ((c.HasMinutes || c.HasSeconds) && Math.Abs(d - Math.Floor(d)) > 1e-12)
		{
			throw new FormatException(Bi.T("degrees must be whole when minutes are given", "les degrés doivent être entiers quand des minutes sont données"));
		}
		c.Value = d + mi / 60.0 + se / 3600.0;
		c.Marked = Regex.IsMatch(t, @"[°'""]", RegexOptions.CultureInvariant);
		return c;
	}

	private static PlaceFix Assemble(Component c1, Component c2, bool labelLat, bool labelLonFirst, string original)
	{
		bool c1IsLat = c1.Hem == 'N' || c1.Hem == 'S';
		bool c1IsLon = c1.Hem == 'E' || c1.Hem == 'W';
		bool c2IsLat = c2.Hem == 'N' || c2.Hem == 'S';
		bool c2IsLon = c2.Hem == 'E' || c2.Hem == 'W';
		if ((c1IsLat && c2IsLat) || (c1IsLon && c2IsLon))
		{
			throw new FormatException(Bi.T("two latitudes or two longitudes were given", "deux latitudes ou deux longitudes ont été données"));
		}
		bool swap;
		if (c1IsLat || c2IsLon)
		{
			swap = false;
		}
		else if (c1IsLon || c2IsLat)
		{
			swap = true;
		}
		else if (labelLonFirst)
		{
			swap = true;
		}
		else if (labelLat)
		{
			swap = false;
		}
		else
		{
			double v1 = c1.Negative ? -c1.Value : c1.Value;
			swap = Math.Abs(v1) > 90.0 && Math.Abs(c2.Negative ? -c2.Value : c2.Value) <= 90.0;
		}
		Component lat = swap ? c2 : c1;
		Component lon = swap ? c1 : c2;
		double latV = lat.Value * ((lat.Negative || lat.Hem == 'S') ? -1.0 : 1.0);
		double lonV = lon.Value * ((lon.Negative || lon.Hem == 'W') ? -1.0 : 1.0);
		bool dms = lat.HasMinutes || lon.HasMinutes;
		if (Math.Abs(latV) > 90.0)
		{
			throw new FormatException(Bi.T("the latitude must be between -90 and 90", "la latitude doit être comprise entre -90 et 90"));
		}
		if (Math.Abs(lonV) > 180.0)
		{
			throw new FormatException(Bi.T("the longitude must be between -180 and 180", "la longitude doit être comprise entre -180 et 180"));
		}
		double decimals = Math.Max(DecimalPlaces(original), 0);
		double acc = dms ? (lat.HasSeconds ? 30.0 : 1850.0) : Math.Max(0.1, 111320.0 / Math.Pow(10.0, Math.Min(decimals, 8)) / 2.0);
		if (dms && lat.HasSeconds)
		{
			acc = Math.Max(0.5, 30.9 * Math.Pow(10.0, -Math.Min(DecimalPlacesOfLast(original), 4)));
		}
		return Exact(latV, lonV, dms ? PlaceKind.DegreesMinutesSeconds : PlaceKind.Decimal, "", acc);
	}

	private static int DecimalPlaces(string s)
	{
		MatchCollection ms = Regex.Matches(s, @"\d+[.,](\d+)", RegexOptions.CultureInvariant);
		int min = int.MaxValue;
		foreach (Match m in ms)
		{
			min = Math.Min(min, m.Groups[1].Length);
		}
		return min == int.MaxValue ? 0 : min;
	}

	private static int DecimalPlacesOfLast(string s)
	{
		MatchCollection ms = Regex.Matches(s, @"\d+[.,](\d+)", RegexOptions.CultureInvariant);
		return ms.Count == 0 ? 0 : ms[0].Groups[1].Length;
	}

	// ------------------------------------------------------------------ names

	private static bool TryName(string cleaned, string original, out PlaceFix fix, out Msg error)
	{
		fix = null;
		error = null;
		string text = Regex.Replace(cleaned, @"\s*\(([^)]*)\)\s*$", ", $1", RegexOptions.CultureInvariant).Trim();
		List<string> parts = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
		if (parts.Count == 0 || !parts.Any(p => p.Any(char.IsLetter)))
		{
			error = AnyPlaceMessages.E1040(original.Trim());
			return false;
		}
		bool qualified;
		IReadOnlyList<GazetteerPlace> found = PlaceNames.Lookup(text, out qualified);
		if (found.Count == 0)
		{
			error = AnyPlaceMessages.E1041(original.Trim());
			return false;
		}
		if (found.Count > 1)
		{
			// with a state, a province, a nation or a country in the text, one place of a higher kind than all the others (a city among villages and hamlets of the same name) is the place, with no list, and the person is told (I1411) how many others there are;
			// without one, or when several places are of the highest kind, the person chooses (a list in the panel and in the commands): nothing is picked by size
			GazetteerPlace top = qualified ? PlaceNames.OnlyOneOfTheHighestKind(found) : null;
			if (top == null)
			{
				error = AnyPlaceMessages.E1410(original.Trim(), found);
				return false;
			}
			fix = ToFix(top).With(new[] { AnyPlaceMessages.I1411(top.DisplayName, found.Count - 1) }, new PlaceFix[0]);
			return true;
		}
		fix = ToFix(found[0]);
		return true;
	}

	/// <summary>The most places the list of "Which one?" shows.</summary>
	public const int MaxChoices = 8;

	/// <summary>The places a typed name or postal code can mean when it can mean several (the most populous first, at most as many as the list holds); empty when the text is a coordinate, names one place or none.</summary>
	public static IReadOnlyList<PlaceChoice> Choices(string text)
	{
		PlaceFix fix;
		Msg error;
		if (string.IsNullOrWhiteSpace(text) || TryParse(text, out fix, out error) || error.Code != "E1410")
		{
			return new PlaceChoice[0];
		}
		string cleaned = Clean(text);
		IReadOnlyList<PostalMatch> postal = PostalCodes.Find(cleaned);
		if (postal.Count > 1)
		{
			return postal.Take(MaxChoices).Select(m => new PlaceChoice(FromPostal(m), m.DisplayName + " (" + m.Typed + ")", m.Typed + " " + m.Iso2)).ToList();
		}
		List<GazetteerPlace> shown = PlaceNames.Lookup(cleaned).Take(MaxChoices).ToList();
		IReadOnlyList<string> lines = GazetteerPlace.ListLines(shown, true);
		return shown.Select((p, i) => new PlaceChoice(ToFix(p), lines[i], p.TypedForm)).ToList();
	}

	internal static PlaceFix FromPostal(PostalMatch m)
	{
		string label = m.Typed + " " + m.Place + ", " + (m.Region.Length > 0 && m.RegionName.Length > 0 ? m.Region + ", " : "") + m.Iso2;
		return new PlaceFix(m.Lat, m.Lon, PlaceKind.PostalCode, label, m.Approximate ? 5000.0 : 1500.0, m.Iso2, null, null, m.DisplayName, m.Typed);
	}

	internal static PlaceFix ToFix(GazetteerPlace p)
	{
		return new PlaceFix(p.Lat, p.Lon, PlaceKind.Gazetteer, p.Name + ", " + (p.Region.Length > 0 ? p.Region + ", " : "") + p.Iso2, p.Rank >= 4 ? 3000.0 : (p.Rank == 3 ? 1500.0 : 800.0), p.Iso2, null, null, p.DisplayName);
	}
}
