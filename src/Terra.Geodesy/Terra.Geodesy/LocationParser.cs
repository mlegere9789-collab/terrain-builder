using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Geodesy;

public static class LocationParser
{
	private enum TokKind
	{
		Num,
		Hem,
		Deg,
		Min,
		Sec,
		Sep,
		Lat,
		Lon
	}

	private sealed record Tok(TokKind Kind, string Text, double Value = 0.0, bool Negative = false, bool HasSign = false, int IntDigits = 0);

	private sealed class Group
	{
		public List<Tok> Numbers = new List<Tok>();

		public List<TokKind?> Marks = new List<TokKind?>();

		public string? Hem;

		public bool Neg;

		public bool IsLat;

		public bool IsLon;

		public bool Colon;
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private const string BandLetters = "CDEFGHJKLMNPQRSTUVWX";

	/// <summary>
	/// Reads a typed position. A bare pair of large numbers is never taken for a national grid: it is read in <paramref name="projectedCrs"/> (the coordinate system of the
	/// model, easting then northing) when one is given, and refused otherwise. Latitude/longitude, UTM, "EPSG:code x y" and "Lambert-93 x y" name their own system.
	/// </summary>
	public static LocationFix Parse(string text, string projectedCrs = "")
	{
		if (TryParse(text, out LocationFix fix, out string error, projectedCrs))
		{
			return fix;
		}
		throw new TerraException(GeodesyMessages.E343(error));
	}

	public static bool TryParse(string text, out LocationFix? fix, out string error, string projectedCrs = "")
	{
		fix = null;
		error = "";
		if (string.IsNullOrWhiteSpace(text))
		{
			error = "empty text";
			return false;
		}
		try
		{
			fix = Interpret(text, projectedCrs ?? "");
			return true;
		}
		catch (FormatException ex)
		{
			error = "'" + text.Trim() + "': " + ex.Message;
			return false;
		}
		catch (CrsException ex2)
		{
			error = "'" + text.Trim() + "': " + ex2.Message;
			return false;
		}
	}

	private static string Clean(string s)
	{
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		string text = s.Trim();
		foreach (char c in text)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			char value;
			switch (c)
			{
			case '`':
			case '\u00b4':
			case 'ʹ':
			case '‘':
			case '’':
			case '′':
				value = '\'';
				break;
			case 'ʺ':
			case '“':
			case '”':
			case '″':
				value = '"';
				break;
			case 'º':
			case '\u02da':
			case '∘':
				value = '°';
				break;
			case '–':
			case '—':
			case '−':
				value = '-';
				break;
			case '\u00a0':
			case '\u2009':
			case '\u202f':
				value = ' ';
				break;
			default:
				value = c;
				break;
			}
			stringBuilder2.Append(value);
		}
		return stringBuilder.ToString().Replace("''", "\"");
	}

	private static LocationFix Interpret(string raw, string assumedCrs)
	{
		string text = Clean(raw);
		List<string> notes = new List<string>();
		Match match = Regex.Match(text, "^([+-]\\d{2,6}(?:\\.\\d+)?)([+-]\\d{3,7}(?:\\.\\d+)?)(?:[+-]\\d+(?:\\.\\d+)?)?/?$", RegexOptions.CultureInvariant);
		if (match.Success)
		{
			double lat = CompactToDeg(match.Groups[1].Value.TrimStart('+', '-'), 2) * (double)((match.Groups[1].Value[0] != '-') ? 1 : (-1));
			double lon = CompactToDeg(match.Groups[2].Value.TrimStart('+', '-'), 3) * (double)((match.Groups[2].Value[0] != '-') ? 1 : (-1));
			return Geographic(lat, lon, "ISO 6709", notes);
		}
		Match match2 = Regex.Match(text, "^(?:urn:ogc:def:crs:)?epsg\\s*:{1,2}\\s*(\\d+)\\s*[:,;]?\\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match2.Success)
		{
			int num = int.Parse(match2.Groups[1].Value, Inv);
			ICrs crs = CrsRegistry.Get(num);
			if (crs.Kind == CrsKind.Geographic)
			{
				(double, double) tuple = TwoGeographicValues(match2.Groups[2].Value, notes);
				double item = tuple.Item1;
				double item2 = tuple.Item2;
				bool flag = crs.AxisDirections.StartsWith("N");
				return Geographic(flag ? item : item2, flag ? item2 : item, $"EPSG:{num} geographic", notes);
			}
			(double, double) tuple2 = TwoNumbers(match2.Groups[2].Value);
			return Projected(crs, tuple2.Item1, tuple2.Item2, $"EPSG:{num} projected", notes);
		}
		Match match3 = Regex.Match(text, "^(?:l\\s*-?\\s*93|lambert\\s*-?\\s*93|lambert93)\\b\\s*[:,;]?\\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match3.Success)
		{
			(double, double) tuple3 = TwoNumbers(match3.Groups[1].Value);
			return Projected(CrsRegistry.Get("EPSG:2154"), tuple3.Item1, tuple3.Item2, "Lambert-93", notes);
		}
		LocationFix locationFix = ParseUtm(text, notes);
		if (locationFix != null)
		{
			return locationFix;
		}
		Match match4 = Regex.Match(text, "^(?:e|x|east(?:ing)?)\\s*[:=]?\\s*([\\d.,\\s]+?)\\s*[,;]?\\s*(?:n|y|north(?:ing)?)\\s*[:=]?\\s*([\\d.,\\s]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match4.Success && TryNum(match4.Groups[1].Value, out var v) && TryNum(match4.Groups[2].Value, out var v2) && Math.Abs(v) > 1000.0 && Math.Abs(v2) > 1000.0)
		{
			return Bare(assumedCrs, v, v2, "E/N", notes);
		}
		string text2 = Regex.Replace(text, "(?i)\\b(?:x|e|east(?:ing)?|y|n|north(?:ing)?)\\s*[:=]", " ", RegexOptions.CultureInvariant);
		if ((!Regex.IsMatch(text2, "[°'\"NSEWnsew]|[a-zA-Z]{3,}", RegexOptions.CultureInvariant) || Regex.IsMatch(text, "(?i)\\b(?:x|y|easting|northing)\\b", RegexOptions.CultureInvariant)) && TryTwoNumbers(text2, out var a, out var b))
		{
			if ((Math.Abs(a) <= 90.0 && Math.Abs(b) <= 180.0) || (Math.Abs(a) <= 180.0 && Math.Abs(b) <= 90.0))
			{
				return GeographicOrdered(a, b, "decimal degrees", notes);
			}
			return Bare(assumedCrs, a, b, "easting northing", notes);
		}
		return ParseGeographicText(text, notes);
	}

	/// <summary>A bare pair of projected numbers: read in the model's coordinate system when it is known, otherwise refused (never guessed to be a national grid).</summary>
	private static LocationFix Bare(string assumedCrs, double x, double y, string what, List<string> notes)
	{
		if (string.IsNullOrWhiteSpace(assumedCrs))
		{
			throw new FormatException(Bi.T("a pair of large numbers needs its coordinate system: write 'EPSG:32631 500000 4800000' or 'UTM 31 north 500000 4800000', or latitude and longitude in degrees", "une paire de grands nombres a besoin de son système de coordonnées : écrivez 'EPSG:32631 500000 4800000' ou 'UTM 31 nord 500000 4800000', ou une latitude et une longitude en degrés"));
		}
		ICrs crs = CrsRegistry.Get(assumedCrs.Trim());
		if (crs.Kind == CrsKind.Geographic)
		{
			throw new FormatException(Bi.T("the model's coordinate system " + crs.Id + " is in degrees; type latitude and longitude", "le système de coordonnées du modèle " + crs.Id + " est en degrés ; tapez une latitude et une longitude"));
		}
		notes.Add("Read as " + what + " in " + crs.Id + ", the coordinate system of the model.");
		return Projected(crs, x, y, crs.Id + " (" + what + ")", notes);
	}

	private static bool TryTwoNumbers(string s, out double a, out double b)
	{
		a = (b = 0.0);
		s = s.Trim();
		if (s.Contains(';'))
		{
			string[] array = Compat.SplitTrimmed(s, ';', removeEmpty: true);
			if (array.Length == 2 && TryNum(array[0], out a) && TryNum(array[1], out b))
			{
				return true;
			}
			return false;
		}
		string[] array2 = s.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
		if (array2.Length == 1)
		{
			string[] array3 = array2[0].Split(',');
			if (array3.Length == 2 && TryNum(array3[0], out a) && TryNum(array3[1], out b))
			{
				return true;
			}
			string[] array4 = array2[0].Split('/');
			if (array4.Length == 2 && TryNum(array4[0], out a))
			{
				return TryNum(array4[1], out b);
			}
			return false;
		}
		if (array2.Length == 2)
		{
			string s2 = array2[0].TrimEnd(',', '/');
			string s3 = array2[1].TrimStart(',', '/');
			if (TryNum(s2, out a))
			{
				return TryNum(s3, out b);
			}
			return false;
		}
		if (array2.Length == 3 && (array2[1] == "," || array2[1] == "/"))
		{
			if (TryNum(array2[0], out a))
			{
				return TryNum(array2[2], out b);
			}
			return false;
		}
		return false;
	}

	private static bool TryNum(string s, out double v)
	{
		s = s.Trim().Replace("\u00a0", "");
		v = 0.0;
		if (s.Length == 0)
		{
			return false;
		}
		if (Regex.IsMatch(s, "^[+-]?\\d+(?:\\.\\d+)?$", RegexOptions.CultureInvariant) || Regex.IsMatch(s, "^[+-]?\\.\\d+$", RegexOptions.CultureInvariant))
		{
			return double.TryParse(s, NumberStyles.Float, Inv, out v);
		}
		if (Regex.IsMatch(s, "^[+-]?\\d+,\\d+$", RegexOptions.CultureInvariant))
		{
			return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v);
		}
		if (Regex.IsMatch(s, "^[+-]?\\d{1,3}(?: \\d{3})+(?:,\\d+)?$", RegexOptions.CultureInvariant))
		{
			return double.TryParse(s.Replace(" ", "").Replace(',', '.'), NumberStyles.Float, Inv, out v);
		}
		if (Regex.IsMatch(s, "^[+-]?\\d{1,3}(?:,\\d{3})+(?:\\.\\d+)?$", RegexOptions.CultureInvariant))
		{
			return double.TryParse(s.Replace(",", ""), NumberStyles.Float, Inv, out v);
		}
		return false;
	}

	private static (double, double) TwoNumbers(string s)
	{
		s = Regex.Replace(s, "(?i)\\b(?:x|e|east(?:ing)?|y|n|north(?:ing)?)\\s*[:=]", " ", RegexOptions.CultureInvariant);
		if (TryTwoNumbers(s, out var a, out var b))
		{
			return (a, b);
		}
		throw new FormatException(Bi.T("two coordinates (easting northing) were expected", "deux coordonnées (abscisse ordonnée) étaient attendues"));
	}

	private static (double, double) TwoGeographicValues(string s, List<string> notes)
	{
		LocationFix locationFix = ParseGeographicText(s, notes, forceDefault: true);
		return (locationFix.Lat, locationFix.Lon);
	}

	private static LocationFix Geographic(double lat, double lon, string format, List<string> notes)
	{
		if (!(Math.Abs(lat) <= 90.0))
		{
			throw new FormatException(Bi.T("latitude " + lat.ToString(Inv) + " is outside -90..90", "la latitude " + lat.ToString(Inv) + " est hors de -90..90"));
		}
		if (!(Math.Abs(lon) <= 180.0))
		{
			throw new FormatException(Bi.T("longitude " + lon.ToString(Inv) + " is outside -180..180", "la longitude " + lon.ToString(Inv) + " est hors de -180..180"));
		}
		string utm = AutoUtmId(lat, lon);
		var (ux, uy, _) = CrsTransformer.Create(CrsRegistry.Get("EPSG:4326"), CrsRegistry.Get(utm)).Transform(lon, lat);
		(double lx, double ly) = LambertExtra(lat, lon);
		string desc = $"{lat.ToString("0.000000", Inv)}, {lon.ToString("0.000000", Inv)}  ->  {utm} {ux.ToString("0.00", Inv)}, {uy.ToString("0.00", Inv)}";
		return new LocationFix(lat, lon, lx, ly, format, desc, notes)
		{
			Crs = utm,
			CrsX = ux,
			CrsY = uy
		};
	}

	/// <summary>The grid system of a point: its WGS 84 UTM zone (with the Norway and Svalbard exceptions), north or south by the sign of the latitude, and the universal polar stereographic grid (EPSG:5041 / 5042) beyond 84 N and 80 S, where UTM is not defined (the same rule as the pipeline's UtmZones.EpsgFor).</summary>
	public static string AutoUtmId(double lat, double lon)
	{
		return UtmZones.EpsgFor(lat, lon);
	}

	/// <summary>The Lambert-93 metres of a point, only for a point inside the box of metropolitan France; NaN elsewhere (the system is not meaningful there).</summary>
	private static (double, double) LambertExtra(double lat, double lon)
	{
		if (lat < 41.0 || lat > 51.6 || lon < -5.6 || lon > 10.0)
		{
			return (double.NaN, double.NaN);
		}
		var (x, y, _) = CrsTransformer.Create(CrsRegistry.Get("EPSG:4258"), CrsRegistry.Get("EPSG:2154")).Transform(lon, lat);
		return (x, y);
	}

	private static LocationFix GeographicOrdered(double a, double b, string format, List<string> notes)
	{
		if (Math.Abs(a) > 90.0 && Math.Abs(b) <= 90.0)
		{
			notes.Add("The first value exceeds 90, so it was read as the longitude (longitude, latitude order).");
			return Geographic(b, a, format, notes);
		}
		if (Math.Abs(a) <= 90.0 && Math.Abs(b) <= 90.0 && Math.Abs(a) < Math.Abs(b) && a >= 0.0)
		{
			_ = 0.0;
		}
		return Geographic(a, b, format, notes);
	}

	private static LocationFix Projected(ICrs crs, double x, double y, string format, List<string> notes)
	{
		CrsTransformer crsTransformer = CrsTransformer.Create(crs, CrsRegistry.Get("EPSG:4258"), new TransformOptions
		{
			AllowBallpark = true
		});
		var (num2, num3, _) = crsTransformer.Transform(x, y);
		if (!Compat.IsFinite(num2) || !Compat.IsFinite(num3) || Math.Abs(num3) > 90.0)
		{
			throw new FormatException(Bi.T("the coordinates are outside the validity of the coordinate system", "les coordonnées sont hors du domaine de validité du système de coordonnées"));
		}
		if (crsTransformer.Source.Notes.Any() && crsTransformer.AccuracyM > 0.0)
		{
			notes.Add("Datum shift accuracy about " + crsTransformer.AccuracyM.ToString("0.#", Inv) + " m.");
		}
		(double x2, double y2) = crs.Id == "EPSG:2154" ? (x, y) : LambertExtra(num3, num2);
		return new LocationFix(num3, num2, x2, y2, format, $"{crs.Id} {x.ToString("0.###", Inv)}, {y.ToString("0.###", Inv)}  ->  {Math.Abs(num3).ToString("0.000000", Inv)} {(num3 < 0.0 ? "S" : "N")}, {Math.Abs(num2).ToString("0.000000", Inv)} {(num2 < 0.0 ? "W" : "E")}", notes)
		{
			Crs = crs.Id,
			CrsX = x,
			CrsY = y
		};
	}

	private static LocationFix? ParseUtm(string t, List<string> notes)
	{
		Match match = Regex.Match(t, "^(?<kw>utm)?\\s*(?:zone\\s*)?(?<zone>\\d{1,2})\\s*(?<hem>[a-zA-Z])?\\s*(?:,|;|:)?\\s*(?<word>north(?:ern)?|south(?:ern)?|nord|sud)?\\s*(?:,|;|:)?\\s*(?:e(?:asting)?\\s*[:=]?\\s*)?(?<e>[+-]?\\d+(?:[.,]\\d+)?)\\s*(?:m\\b)?\\s*(?:,|;|/)?\\s*(?:n(?:orthing)?\\s*[:=]?\\s*)?(?<n>[+-]?\\d+(?:[.,]\\d+)?)\\s*(?:m\\b)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		bool flag = match.Groups["kw"].Success || Regex.IsMatch(t, "(?i)zone", RegexOptions.CultureInvariant);
		int num = int.Parse(match.Groups["zone"].Value, Inv);
		if ((num < 1 || num > 60) ? true : false)
		{
			return null;
		}
		string text = match.Groups["hem"].Value.ToUpperInvariant();
		string text2 = match.Groups["word"].Value.ToLowerInvariant();
		double num2 = double.Parse(match.Groups["e"].Value.Replace(',', '.'), Inv);
		double num3 = double.Parse(match.Groups["n"].Value.Replace(',', '.'), Inv);
		if (text.Length == 0 && text2.Length == 0 && !flag)
		{
			return null;
		}
		if (text.Length == 0 && text2.Length == 0)
		{
			throw new FormatException(Bi.T("the UTM hemisphere or latitude band letter is missing", "l'hémisphère UTM ou la lettre de bande de latitude manque"));
		}
		bool flag2;
		if (num2 < 100000.0 || num2 > 900000.0)
		{
			throw new FormatException(Bi.T("UTM easting " + num2.ToString(Inv) + " is outside 100 000..900 000", "l'abscisse UTM " + num2.ToString(Inv) + " est hors de 100 000..900 000"));
		}
		if (num3 < 0.0 || num3 > 10000000.0)
		{
			throw new FormatException(Bi.T("UTM northing " + num3.ToString(Inv) + " is outside 0..10 000 000", "l'ordonnée UTM " + num3.ToString(Inv) + " est hors de 0..10 000 000"));
		}
		if (text2.Length > 0)
		{
			flag2 = text2.StartsWith("s");
			if (!UtmZones.NorthingPossible(flag2, num3))
			{
				throw new FormatException(Bi.T("UTM northing " + num3.ToString(Inv) + " is impossible in the " + (flag2 ? "southern" : "northern") + " hemisphere (north: 0 to 9 350 000; south: 1 100 000 to 10 000 000). Check north / south and the northing.", "l'ordonnée UTM " + num3.ToString(Inv) + " est impossible dans l'hémisphère " + (flag2 ? "sud" : "nord") + " (nord : 0 à 9 350 000 ; sud : 1 100 000 à 10 000 000). Vérifiez nord / sud et l'ordonnée."));
			}
		}
		else
		{
			// one letter: a hemisphere (N/S, with or without the word UTM) or a latitude band; ambiguous cases are refused with a question
			flag2 = UtmZones.ReadHemisphere(num, text[0], flag, num2, num3, out string utmNote);
			if (utmNote != null)
			{
				notes.Add(utmNote);
			}
		}
		return Projected(CrsParser.Utm(num, flag2), num2, num3, $"UTM zone {num}{(flag2 ? "S" : "N")}", notes);
	}

	private static List<Tok> Lex(string s, bool commaDecimal)
	{
		List<Tok> list = new List<Tok>();
		int i = 0;
		int num = 0;
		while (i < s.Length)
		{
			char c = s[i];
			if (char.IsWhiteSpace(c))
			{
				i++;
				continue;
			}
			if (c != ',' || commaDecimal)
			{
				switch (c)
				{
				case '/':
				case ';':
				case '|':
					break;
				case '°':
					list.Add(new Tok(TokKind.Deg, "°"));
					i++;
					continue;
				case '\'':
					list.Add(new Tok(TokKind.Min, "'"));
					i++;
					continue;
				case '"':
					list.Add(new Tok(TokKind.Sec, "\""));
					i++;
					continue;
				default:
					if (char.IsDigit(c) || ((c == '+' || c == '-' || c == '.' || c == ',') && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || ((s[i + 1] == '.' || s[i + 1] == ',') && i + 2 < s.Length && char.IsDigit(s[i + 2])))))
					{
						int num2 = i;
						bool flag = false;
						bool negative = false;
						if (c == '+' || c == '-')
						{
							flag = true;
							negative = c == '-';
							i++;
						}
						int num3 = i;
						for (; i < s.Length && char.IsDigit(s[i]); i++)
						{
						}
						int intDigits = i - num3;
						if (i < s.Length && (s[i] == '.' || (s[i] == ',' && commaDecimal)) && i + 1 < s.Length && char.IsDigit(s[i + 1]))
						{
							for (i++; i < s.Length && char.IsDigit(s[i]); i++)
							{
							}
						}
						int num4 = (flag ? (num2 + 1) : num2);
						string text = s.Substring(num4, i - num4).Replace(',', '.');
						list.Add(new Tok(TokKind.Num, text, double.Parse(text, Inv), negative, flag, intDigits));
						num++;
						string text2 = s;
						num4 = i;
						Match match = Regex.Match(text2.Substring(num4, text2.Length - num4), "^\\s*(degrees|degree|deg|minutes|minute|min|seconds|second|secs|sec|d|m|s)(?![a-zA-Z]{2})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
						if (!match.Success)
						{
							continue;
						}
						string text3 = match.Groups[1].Value.ToLowerInvariant();
						bool flag2 = match.Value.Length == match.Groups[1].Value.Length;
						TokKind? tokKind;
						switch (text3)
						{
						case "deg":
						case "degree":
						case "degrees":
							tokKind = TokKind.Deg;
							break;
						case "min":
						case "minute":
						case "minutes":
							tokKind = TokKind.Min;
							break;
						case "sec":
						case "second":
						case "seconds":
						case "secs":
							tokKind = TokKind.Sec;
							break;
						case "d":
							if (flag2 && num == 1)
							{
								tokKind = TokKind.Deg;
								break;
							}
							goto default;
						case "m":
							if (flag2 && num == 2)
							{
								tokKind = TokKind.Min;
								break;
							}
							goto default;
						case "s":
							if (flag2 && num == 3)
							{
								tokKind = TokKind.Sec;
								break;
							}
							goto default;
						default:
							tokKind = null;
							break;
						}
						TokKind? tokKind2 = tokKind;
						if (tokKind2.HasValue)
						{
							list.Add(new Tok(tokKind2.Value, text3));
							i += match.Length;
						}
						continue;
					}
					if (char.IsLetter(c))
					{
						int num5 = i;
						for (; i < s.Length && char.IsLetter(s[i]); i++)
						{
						}
						int num4 = num5;
						string text4 = s.Substring(num4, i - num4).ToLowerInvariant();
						if (text4 != null)
						{
							switch (text4.Length)
							{
							case 1:
								switch (text4[0])
								{
								case 'e':
								case 'n':
								case 's':
								case 'w':
									break;
								case 'o':
									goto IL_08aa;
								case 'd':
									goto IL_09b3;
								case 'm':
									goto IL_09d2;
								default:
									goto end_IL_0562;
								}
								list.Add(new Tok(TokKind.Hem, text4.ToUpperInvariant()));
								num = 0;
								continue;
							case 5:
							{
								char c2 = text4[0];
								if (c2 != 'n')
								{
									if (c2 != 'o')
									{
										if (c2 != 's' || !(text4 == "south"))
										{
											break;
										}
										goto IL_08f0;
									}
									if (!(text4 == "ouest"))
									{
										break;
									}
									goto IL_08aa;
								}
								if (!(text4 == "north"))
								{
									break;
								}
								goto IL_08ce;
							}
							case 4:
							{
								char c2 = text4[0];
								if ((uint)c2 <= 108u)
								{
									if (c2 != 'e')
									{
										if (c2 != 'l' || !(text4 == "long"))
										{
											break;
										}
										goto IL_0975;
									}
									if (!(text4 == "east"))
									{
										break;
									}
									goto IL_0912;
								}
								if (c2 != 'n')
								{
									if (c2 != 's')
									{
										if (c2 != 'w' || !(text4 == "west"))
										{
											break;
										}
										list.Add(new Tok(TokKind.Hem, "W"));
										continue;
									}
									if (!(text4 == "secs"))
									{
										break;
									}
									goto IL_09f1;
								}
								if (!(text4 == "nord"))
								{
									break;
								}
								goto IL_08ce;
							}
							case 3:
							{
								char c2 = text4[1];
								if ((uint)c2 <= 105u)
								{
									if (c2 != 'a')
									{
										if (c2 != 'e')
										{
											if (c2 != 'i' || !(text4 == "min"))
											{
												break;
											}
											goto IL_09d2;
										}
										if (text4 == "deg")
										{
											goto IL_09b3;
										}
										if (!(text4 == "sec"))
										{
											break;
										}
										goto IL_09f1;
									}
									if (!(text4 == "lat"))
									{
										break;
									}
									goto IL_0956;
								}
								if ((uint)c2 <= 111u)
								{
									if (c2 != 'n')
									{
										if (c2 != 'o' || !(text4 == "lon"))
										{
											break;
										}
									}
									else if (!(text4 == "lng"))
									{
										if (!(text4 == "and"))
										{
											break;
										}
										goto IL_0994;
									}
									goto IL_0975;
								}
								if (c2 != 's')
								{
									if (c2 != 'u' || !(text4 == "sud"))
									{
										break;
									}
									goto IL_08f0;
								}
								if (!(text4 == "est"))
								{
									break;
								}
								goto IL_0912;
							}
							case 8:
								if (!(text4 == "latitude"))
								{
									break;
								}
								goto IL_0956;
							case 9:
								if (!(text4 == "longitude"))
								{
									break;
								}
								goto IL_0975;
							case 2:
								if (!(text4 == "et"))
								{
									break;
								}
								goto IL_0994;
							case 7:
								{
									if (!(text4 == "degrees"))
									{
										break;
									}
									goto IL_09b3;
								}
								IL_08f0:
								list.Add(new Tok(TokKind.Hem, "S"));
								continue;
								IL_09b3:
								list.Add(new Tok(TokKind.Deg, text4));
								continue;
								IL_08aa:
								list.Add(new Tok(TokKind.Hem, "W"));
								num = 0;
								continue;
								IL_08ce:
								list.Add(new Tok(TokKind.Hem, "N"));
								continue;
								IL_0956:
								list.Add(new Tok(TokKind.Lat, text4));
								continue;
								IL_0994:
								list.Add(new Tok(TokKind.Sep, text4));
								continue;
								IL_09f1:
								list.Add(new Tok(TokKind.Sec, text4));
								continue;
								IL_0975:
								list.Add(new Tok(TokKind.Lon, text4));
								continue;
								IL_0912:
								list.Add(new Tok(TokKind.Hem, "E"));
								continue;
								IL_09d2:
								list.Add(new Tok(TokKind.Min, text4));
								continue;
								end_IL_0562:
								break;
							}
						}
						num4 = num5;
						throw new FormatException(Bi.T("unknown word '" + s.Substring(num4, i - num4) + "'", "mot inconnu '" + s.Substring(num4, i - num4) + "'"));
					}
					if (c == ':' || c == '=' || c == '(' || c == ')' || c == '[' || c == ']')
					{
						i++;
						if (c == ':' && list.Count > 0)
						{
							if (list[list.Count - 1].Kind == TokKind.Num)
							{
								list.Add(new Tok(TokKind.Sep, ":"));
							}
						}
						continue;
					}
					throw new FormatException($"unexpected character '{c}'");
				}
			}
			list.Add(new Tok(TokKind.Sep, c.ToString()));
			num = 0;
			i++;
		}
		return list;
	}

	private static LocationFix ParseGeographicText(string t, List<string> notes, bool forceDefault = false)
	{
		Exception ex = null;
		foreach (bool item in DecimalCommaOrder(t))
		{
			try
			{
				return ParseGeographicTokens(Lex(t, item), notes, forceDefault);
			}
			catch (FormatException ex2)
			{
				ex = ex2;
			}
		}
		throw ex ?? new FormatException(Bi.T("cannot read a latitude and longitude", "impossible de lire une latitude et une longitude"));
	}

	private static IEnumerable<bool> DecimalCommaOrder(string t)
	{
		if (t.Contains(';'))
		{
			yield return true;
			yield return false;
			yield break;
		}
		if (t.Contains('.'))
		{
			yield return false;
			yield break;
		}
		string[] array = t.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Count((string x) => Regex.IsMatch(x, "^[+-]?\\d+,\\d+$", RegexOptions.CultureInvariant)) >= 1 && array.Length >= 2)
		{
			yield return true;
			yield return false;
		}
		else
		{
			yield return false;
			yield return true;
		}
	}

	private static LocationFix ParseGeographicTokens(List<Tok> toks, List<string> notes0, bool forceDefault)
	{
		List<string> list = new List<string>(notes0);
		List<Group> groups = new List<Group>();
		Group cur = new Group();
		bool flag = toks.Any((Tok k) => k.Kind == TokKind.Sep && k.Text != ":");
		for (int i = 0; i < toks.Count; i++)
		{
			Tok tok = toks[i];
			switch (tok.Kind)
			{
			case TokKind.Sep:
				if (tok.Text == ":")
				{
					cur.Colon = true;
				}
				else
				{
					Close();
				}
				break;
			case TokKind.Lat:
				if (cur.Numbers.Count > 0 && !flag)
				{
					Close();
				}
				cur.IsLat = true;
				break;
			case TokKind.Lon:
				if (cur.Numbers.Count > 0 && !flag)
				{
					Close();
				}
				cur.IsLon = true;
				break;
			case TokKind.Hem:
				if (cur.Hem == null && cur.Numbers.Count == 0)
				{
					cur.Hem = tok.Text;
				}
				else if (cur.Hem == null && cur.Numbers.Count > 0)
				{
					cur.Hem = tok.Text;
					Close();
				}
				else
				{
					Close();
					cur.Hem = tok.Text;
				}
				break;
			case TokKind.Num:
				if (!flag && cur.Hem != null && cur.Numbers.Count > 0)
				{
					_ = cur.Marks.Count;
					_ = cur.Numbers.Count;
				}
				cur.Numbers.Add(tok);
				cur.Marks.Add(null);
				if (cur.Numbers.Count == 1 && tok.Negative)
				{
					cur.Neg = true;
				}
				break;
			case TokKind.Deg:
			case TokKind.Min:
			case TokKind.Sec:
			{
				if (cur.Numbers.Count == 0)
				{
					throw new FormatException(Bi.T("an angle mark without a number", "un signe d'angle sans nombre"));
				}
				List<TokKind?> marks = cur.Marks;
				marks[marks.Count - 1] = tok.Kind;
				break;
			}
			}
		}
		Close();
		groups = groups.Where((Group g) => g.Numbers.Count > 0).ToList();
		bool flag2;
		if (groups.Count == 1 && groups[0].Numbers.Count > 1 && !flag && groups[0].Hem == null)
		{
			Group group = groups[0];
			int count = group.Numbers.Count;
			if (group.Marks.Count((TokKind? mk) => mk == TokKind.Deg) == 2)
			{
				Group group2 = new Group();
				Group group3 = new Group();
				Group group4 = group2;
				int num = 0;
				for (int j = 0; j < count; j++)
				{
					if (group.Marks[j] == TokKind.Deg && ++num == 2)
					{
						group4 = group3;
					}
					group4.Numbers.Add(group.Numbers[j]);
					group4.Marks.Add(group.Marks[j]);
				}
				group2.Neg = group2.Numbers[0].Negative;
				group3.Neg = group3.Numbers[0].Negative;
				group2.IsLat = group.IsLat;
				group2.IsLon = group.IsLon;
				groups = new List<Group> { group2, group3 };
			}
			else
			{
				switch (count)
				{
				case 2:
				case 4:
				case 6:
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				if (flag2)
				{
					int num2 = count / 2;
					Group group5 = new Group();
					Group group6 = new Group();
					for (int l = 0; l < count; l++)
					{
						Group obj = ((l < num2) ? group5 : group6);
						obj.Numbers.Add(group.Numbers[l]);
						obj.Marks.Add(group.Marks[l]);
					}
					group5.Neg = group5.Numbers[0].Negative;
					group6.Neg = group6.Numbers[0].Negative;
					group5.IsLat = group.IsLat;
					group5.IsLon = group.IsLon;
					groups = new List<Group> { group5, group6 };
				}
			}
		}
		if (groups.Count != 2)
		{
			throw new FormatException(Bi.T("a latitude and a longitude were expected", "une latitude et une longitude étaient attendues"));
		}
		string hem = groups[0].Hem;
		string hem2 = groups[1].Hem;
		flag2 = ((hem == "N" || hem == "S") ? true : false);
		bool flag3 = flag2 || groups[0].IsLat;
		flag2 = ((hem == "E" || hem == "W") ? true : false);
		bool flag4 = flag2 || groups[0].IsLon;
		flag2 = ((hem2 == "N" || hem2 == "S") ? true : false);
		bool flag5 = flag2 || groups[1].IsLat;
		flag2 = ((hem2 == "E" || hem2 == "W") ? true : false);
		bool flag6 = flag2 || groups[1].IsLon;
		if ((flag3 && flag4) || (flag5 && flag6))
		{
			throw new FormatException(Bi.T("conflicting hemisphere letters", "lettres d'hémisphère contradictoires"));
		}
		Group group7;
		Group group8;
		if ((flag3 && !flag5) || (flag6 && !flag4 && !flag5))
		{
			group7 = groups[0];
			group8 = groups[1];
		}
		else if ((flag4 && !flag6) || (flag5 && !flag3))
		{
			group7 = groups[1];
			group8 = groups[0];
		}
		else
		{
			if ((flag3 && flag5) || (flag4 && flag6))
			{
				throw new FormatException(Bi.T("two latitudes or two longitudes were given", "deux latitudes ou deux longitudes ont été données"));
			}
			group7 = groups[0];
			group8 = groups[1];
		}
		string hem3 = group7.Hem;
		flag2 = ((hem3 == "E" || hem3 == "W") ? true : false);
		bool flag7 = flag2;
		if (!flag7)
		{
			string hem4 = group8.Hem;
			bool flag8 = ((hem4 == "N" || hem4 == "S") ? true : false);
			flag7 = flag8;
		}
		if (flag7)
		{
			throw new FormatException("hemisphere letters do not match latitude / longitude");
		}
		double num3 = Angle(group7, isLat: true);
		double num4 = Angle(group8, isLat: false);
		if (group7 == groups[1] && hem == null && hem2 == null && !groups[0].IsLat && !groups[0].IsLon && !groups[1].IsLat)
		{
			_ = groups[1].IsLon;
		}
		if (!forceDefault && group7 == groups[0] && hem == null && hem2 == null && !group7.IsLat && !group8.IsLon && Math.Abs(num3) > 90.0 && Math.Abs(num4) <= 90.0)
		{
			double num5 = num4;
			num4 = num3;
			num3 = num5;
			list.Add("The first value exceeds 90, so it was read as the longitude (longitude, latitude order).");
		}
		string format = DescribeFormat(group7, group8);
		return Geographic(num3, num4, format, list);
		void Close()
		{
			if (cur.Numbers.Count > 0 || cur.Hem != null)
			{
				groups.Add(cur);
			}
			cur = new Group();
		}
	}

	private static string DescribeFormat(Group a, Group b)
	{
		return Math.Max(a.Numbers.Count, b.Numbers.Count) switch
		{
			1 => "decimal degrees", 
			2 => "degrees and decimal minutes", 
			_ => "degrees, minutes, seconds", 
		};
	}

	private static double Angle(Group g, bool isLat)
	{
		List<Tok> numbers = g.Numbers;
		string text = (isLat ? "latitude" : "longitude");
		double num = (isLat ? 90 : 180);
		bool flag = numbers[0].HasSign && numbers[0].Negative;
		if (numbers[0].HasSign && !numbers[0].Negative)
		{
			_ = g.Hem;
		}
		if (g.Hem != null && flag)
		{
			throw new FormatException("the " + text + " has both a minus sign and a hemisphere letter");
		}
		bool flag2 = numbers.Count == 1 && !g.Marks[0].HasValue && g.Hem != null && numbers[0].IntDigits >= (isLat ? 4 : 5) && numbers[0].Value >= 100.0;
		if (flag2)
		{
			bool flag4;
			if (isLat)
			{
				int intDigits = numbers[0].IntDigits;
				bool flag3 = ((intDigits == 4 || intDigits == 6) ? true : false);
				flag4 = flag3;
			}
			else
			{
				int intDigits = numbers[0].IntDigits;
				bool flag3 = ((intDigits == 5 || intDigits == 7) ? true : false);
				flag4 = flag3;
			}
			flag2 = flag4;
		}
		double num2;
		if (flag2)
		{
			num2 = CompactToDeg(numbers[0].Text, isLat ? 2 : 3);
			goto IL_031f;
		}
		double num3 = Math.Abs(numbers[0].Value);
		double num4 = 0.0;
		double num5 = 0.0;
		if (numbers.Count >= 2)
		{
			num4 = numbers[1].Value;
		}
		if (numbers.Count >= 3)
		{
			num5 = numbers[2].Value;
		}
		if (numbers.Count > 3)
		{
			throw new FormatException("too many numbers in the " + text);
		}
		if (numbers.Count >= 2 && numbers[0].Text.Contains('.'))
		{
			throw new FormatException("the " + text + " mixes decimal degrees with minutes");
		}
		if (numbers.Count == 3 && numbers[1].Text.Contains('.'))
		{
			throw new FormatException("the " + text + " mixes decimal minutes with seconds");
		}
		if ((numbers.Count >= 2 && (numbers[1].Negative || numbers[1].HasSign)) || (numbers.Count == 3 && numbers[2].HasSign))
		{
			throw new FormatException("minutes and seconds of the " + text + " cannot carry a sign");
		}
		if (num4 >= 60.0 || num5 >= 60.0)
		{
			throw new FormatException("minutes or seconds of the " + text + " are 60 or more");
		}
		TokKind? tokKind = g.Marks[0];
		if (tokKind.HasValue)
		{
			TokKind valueOrDefault = tokKind.GetValueOrDefault();
			if ((uint)(valueOrDefault - 3) <= 1u)
			{
				flag2 = true;
				goto IL_02e7;
			}
		}
		flag2 = false;
		goto IL_02e7;
		IL_02e7:
		if (flag2)
		{
			throw new FormatException("the " + text + " starts with a minutes or seconds mark");
		}
		num2 = num3 + num4 / 60.0 + num5 / 3600.0;
		goto IL_031f;
		IL_031f:
		flag2 = flag;
		if (!flag2)
		{
			string hem = g.Hem;
			bool flag4 = ((hem == "S" || hem == "W") ? true : false);
			flag2 = flag4;
		}
		if (flag2 || (g.Neg && !numbers[0].HasSign))
		{
			num2 = -num2;
		}
		if (Math.Abs(num2) > num + 1E-12)
		{
			throw new FormatException($"the {text} {num2.ToString("0.######", Inv)} is outside -{num}..{num}");
		}
		return num2;
	}

	private static double CompactToDeg(string digits, int degDigits)
	{
		int num = digits.IndexOf('.');
		string text = ((num < 0) ? digits : digits.Substring(0, num));
		object obj;
		int num2;
		string text2;
		if (num >= 0)
		{
			text2 = digits;
			num2 = num;
			obj = text2.Substring(num2, text2.Length - num2);
		}
		else
		{
			obj = "";
		}
		string text3 = (string)obj;
		double num3 = double.Parse(text.Substring(0, degDigits), Inv);
		text2 = text;
		num2 = degDigits;
		string text4 = text2.Substring(num2, text2.Length - num2);
		if (text4.Length == 2)
		{
			return num3 + double.Parse(text4 + text3, Inv) / 60.0;
		}
		if (text4.Length == 4)
		{
			double num4 = num3 + double.Parse(text4.Substring(0, 2), Inv) / 60.0;
			text2 = text4;
			return num4 + double.Parse(text2.Substring(2, text2.Length - 2) + text3, Inv) / 3600.0;
		}
		if (text4.Length == 0)
		{
			return double.Parse(text + text3, Inv);
		}
		throw new FormatException("compact angle must be DDMM, DDMMSS (latitude) or DDDMM, DDDMMSS (longitude)");
	}
}
