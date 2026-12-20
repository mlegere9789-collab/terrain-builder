using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Env;

/// <summary>Where the place of a site report came from.</summary>
public enum EnvPlaceSource
{
	Settings,
	EarthAnchor,
	TerrainModel,
	Typed,
	Search,
}

/// <summary>A place on Earth: a name, a latitude and longitude in degrees and, when known, a height above sea level. Never defaults to a country.</summary>
public sealed class EnvPlace
{
	public string Name { get; set; } = "";

	public double Latitude { get; set; }

	public double Longitude { get; set; }

	/// <summary>Height above sea level in metres when known.</summary>
	public double? ElevationM { get; set; }

	public EnvPlaceSource Source { get; set; }

	/// <summary>Country or region text when a place search gave it (informational only).</summary>
	public string Region { get; set; } = "";

	/// <summary>An IANA zone a place search or the document named, or empty.</summary>
	public string ZoneHint { get; set; } = "";

	public static bool IsValid(double latitude, double longitude)
	{
		return !double.IsNaN(latitude) && !double.IsNaN(longitude) && !double.IsInfinity(latitude) && !double.IsInfinity(longitude) && latitude >= -90.0 && latitude <= 90.0 && longitude >= -180.0 && longitude <= 180.0;
	}

	public bool Valid => IsValid(Latitude, Longitude);

	/// <summary>The coordinates as they may be sent over the network: rounded to the given number of decimals (0 to 4), so that a coarser place is sent when privacy matters.</summary>
	public EnvPlace Rounded(int decimals)
	{
		int d = Math.Max(0, Math.Min(4, decimals));
		return new EnvPlace
		{
			Name = Name,
			Latitude = RoundDeg(Latitude, d),
			Longitude = RoundDeg(Longitude, d),
			ElevationM = ElevationM.HasValue ? Math.Round(ElevationM.Value, 0, MidpointRounding.AwayFromZero) : (double?)null,
			Source = Source,
			Region = Region,
			ZoneHint = ZoneHint
		};
	}

	private static double RoundDeg(double v, int d)
	{
		double r = Math.Round(v, d, MidpointRounding.AwayFromZero);
		return r == 0.0 ? 0.0 : r;
	}

	/// <summary>Approximate size in kilometres of the uncertainty that a number of decimals gives (111.32 km per degree of latitude).</summary>
	public static double PrecisionKm(int decimals)
	{
		int d = Math.Max(0, Math.Min(4, decimals));
		return 111.32 / Math.Pow(10.0, d);
	}

	/// <summary>"46.9481 N, 7.4474 E" (hemisphere letters, never a country).</summary>
	public string Describe()
	{
		return Latitude.ToString("0.0000", CultureInfo.InvariantCulture).TrimStart('-') + " " + (Latitude < 0 ? "S" : "N") + ", " + Longitude.ToString("0.0000", CultureInfo.InvariantCulture).TrimStart('-') + " " + (Longitude < 0 ? "W" : "E");
	}

	/// <summary>A short file-name-safe name: the place name when there is one, else the coordinates.</summary>
	public string Slug()
	{
		string baseText = string.IsNullOrWhiteSpace(Name) ? Latitude.ToString("0.##", CultureInfo.InvariantCulture) + "_" + Longitude.ToString("0.##", CultureInfo.InvariantCulture) : Name;
		StringBuilder sb = new StringBuilder();
		foreach (char c in baseText.Normalize(NormalizationForm.FormD))
		{
			UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
			if (cat == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}
			if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_')
			{
				sb.Append(c);
			}
			else if (sb.Length > 0 && sb[sb.Length - 1] != '_')
			{
				sb.Append('_');
			}
		}
		string s = sb.ToString().Trim('_', '.');
		if (s.Length == 0)
		{
			s = "site";
		}
		return s.Length > 40 ? s.Substring(0, 40) : s;
	}

	/// <summary>Reads coordinates typed as text: decimal degrees ("47.37, 8.54", "-33.04 -71.62", "35.01N 135.77E", "N 35.01 E 135.77") or degrees minutes seconds ("35°00'36\"N 135°46'12\"E"). A decimal comma is accepted when the two numbers are separated by a semicolon or a space-comma-space. Returns false when the text is not a pair of coordinates.</summary>
	public static bool TryParseCoordinates(string text, out double latitude, out double longitude)
	{
		latitude = 0.0;
		longitude = 0.0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string t = text.Trim().Replace('\u2212', '-').Replace('\u00B4', '\'').Replace('\u2032', '\'').Replace('\u2033', '"').Replace("\u201D", "\"").Replace("''", "\"");
		List<Part> parts = SplitCoordinates(t);
		if (parts == null || parts.Count != 2)
		{
			return false;
		}
		Part first = parts[0];
		Part second = parts[1];
		bool swap = first.Hemisphere == 'E' || first.Hemisphere == 'W' || second.Hemisphere == 'N' || second.Hemisphere == 'S';
		Part lat = swap ? second : first;
		Part lon = swap ? first : second;
		if ((lat.Hemisphere != '\0' && lat.Hemisphere != 'N' && lat.Hemisphere != 'S') || (lon.Hemisphere != '\0' && lon.Hemisphere != 'E' && lon.Hemisphere != 'W'))
		{
			return false;
		}
		double a = lat.Hemisphere == 'S' ? -Math.Abs(lat.Value) : lat.Value;
		double b = lon.Hemisphere == 'W' ? -Math.Abs(lon.Value) : lon.Value;
		if (!IsValid(a, b))
		{
			return false;
		}
		latitude = a;
		longitude = b;
		return true;
	}

	private sealed class Part
	{
		public double Value;

		public char Hemisphere;
	}

	private static readonly Regex Number = new Regex("^\\s*(?<h1>[NSEWnsew])?\\s*(?<sign>[+-])?\\s*(?<d>\\d+(?:[.,]\\d+)?)\\s*(?:\u00B0|\u00BA)?\\s*(?:(?<m>\\d+(?:[.,]\\d+)?)\\s*')?\\s*(?:(?<s>\\d+(?:[.,]\\d+)?)\\s*\")?\\s*(?<h2>[NSEWnsew])?\\s*$", RegexOptions.CultureInvariant);

	private static List<Part> SplitCoordinates(string t)
	{
		string[] pieces;
		int commas = 0;
		foreach (char c in t)
		{
			if (c == ',')
			{
				commas++;
			}
		}
		if (t.IndexOf(';') >= 0)
		{
			pieces = t.Split(';');
		}
		else if (commas == 1)
		{
			pieces = t.Split(',');
		}
		else if (commas == 0 || !Regex.IsMatch(t, ",\\s", RegexOptions.CultureInvariant))
		{
			// the letters stay with their numbers, then the two coordinates are the two blocks of text separated by white space
			string n = Regex.Replace(t, "(?<=^|\\s)([NSEWnsew])\\s+(?=[\\d+-])", "$1", RegexOptions.CultureInvariant);
			n = Regex.Replace(n, "(\\d|\"|')\\s+([NSEWnsew])(?=\\s|$)", "$1$2", RegexOptions.CultureInvariant);
			pieces = Regex.Split(n.Trim(), "\\s+", RegexOptions.CultureInvariant);
		}
		else
		{
			return null;
		}
		if (pieces.Length != 2)
		{
			return null;
		}
		List<Part> list = new List<Part>();
		foreach (string piece in pieces)
		{
			Match m = Number.Match(piece);
			if (!m.Success)
			{
				return null;
			}
			double d = ParseNumber(m.Groups["d"].Value);
			double mm = m.Groups["m"].Success ? ParseNumber(m.Groups["m"].Value) : 0.0;
			double ss = m.Groups["s"].Success ? ParseNumber(m.Groups["s"].Value) : 0.0;
			if ((m.Groups["m"].Success && mm >= 60.0) || (m.Groups["s"].Success && ss >= 60.0))
			{
				return null;
			}
			double v = d + mm / 60.0 + ss / 3600.0;
			if (m.Groups["sign"].Success && m.Groups["sign"].Value == "-")
			{
				v = -v;
			}
			char h = '\0';
			if (m.Groups["h1"].Success)
			{
				h = char.ToUpperInvariant(m.Groups["h1"].Value[0]);
			}
			if (m.Groups["h2"].Success)
			{
				if (h != '\0')
				{
					return null;
				}
				h = char.ToUpperInvariant(m.Groups["h2"].Value[0]);
			}
			list.Add(new Part { Value = v, Hemisphere = h });
		}
		return list;
	}

	private static double ParseNumber(string s)
	{
		return double.Parse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
	}
}

/// <summary>What the document and the settings tell about the place of a site report.</summary>
public sealed class EnvSiteInputs
{
	public EnvOptions Options { get; set; } = new EnvOptions();

	/// <summary>True when the Rhino document has an Earth anchor point with a location.</summary>
	public bool AnchorSet { get; set; }

	public double AnchorLatitude { get; set; }

	public double AnchorLongitude { get; set; }

	public double AnchorElevationM { get; set; }

	/// <summary>True when a Terrain Builder model stamped its source CRS and origin into the document.</summary>
	public bool HasStamp { get; set; }

	public string StampCrs { get; set; } = "";

	public double StampOriginX { get; set; }

	public double StampOriginY { get; set; }

	/// <summary>Height of the model's ground in metres above sea level, from the model, when it knows it (NaN when not).</summary>
	public double ModelGroundM { get; set; } = double.NaN;

	/// <summary>A zone named in the document text (Terra.Env.TimeZone or Terra.Site.TimeZone), or empty.</summary>
	public string DocumentTimeZone { get; set; } = "";

	/// <summary>The name of the document (used as the name of the site when the place has none).</summary>
	public string DocumentName { get; set; } = "";
}

/// <summary>The outcome of choosing the place of a site report.</summary>
public sealed class EnvPlaceResult
{
	public EnvPlace Place { get; set; }

	/// <summary>The blocking message, or null when the place is usable (or needs a name search first).</summary>
	public Msg Error { get; set; }

	/// <summary>True when the place is a name that still has to be looked up with the online place search.</summary>
	public bool NeedsSearch { get; set; }

	public string SearchText { get; set; } = "";

	public bool Ok => Error == null && !NeedsSearch && Place != null;
}

/// <summary>Decides the place from the settings, the Rhino Earth anchor and a Terrain Builder model, in the order the person asked for.</summary>
public static class EnvPlaceResolver
{
	public static EnvPlaceResult Resolve(EnvSiteInputs i)
	{
		EnvOptions o = i.Options;
		EnvPlaceResult r = new EnvPlaceResult();
		EnvPlace p;
		if (o.PlaceMode == EnvPlaceMode.Manual)
		{
			if (!EnvPlace.IsValid(o.Latitude, o.Longitude))
			{
				r.Error = EnvMessages.BadPlace(o.Latitude.ToString("0.#####", CultureInfo.InvariantCulture) + ", " + o.Longitude.ToString("0.#####", CultureInfo.InvariantCulture));
				return r;
			}
			p = new EnvPlace { Latitude = o.Latitude, Longitude = o.Longitude, Source = EnvPlaceSource.Settings, Name = i.DocumentName ?? "" };
		}
		else if (o.PlaceMode == EnvPlaceMode.ByName)
		{
			string text = (o.PlaceName ?? "").Trim();
			if (text.Length == 0)
			{
				r.Error = EnvMessages.BadPlace("no place name or coordinates were typed");
				return r;
			}
			if (EnvPlace.TryParseCoordinates(text, out double la, out double lo))
			{
				p = new EnvPlace { Latitude = la, Longitude = lo, Source = EnvPlaceSource.Typed, Name = i.DocumentName ?? "" };
			}
			else
			{
				r.NeedsSearch = true;
				r.SearchText = text;
				return r;
			}
		}
		else if (i.AnchorSet)
		{
			if (!EnvPlace.IsValid(i.AnchorLatitude, i.AnchorLongitude))
			{
				r.Error = EnvMessages.BadPlace("the Earth anchor point of the Rhino file has the position " + i.AnchorLatitude.ToString("0.#####", CultureInfo.InvariantCulture) + ", " + i.AnchorLongitude.ToString("0.#####", CultureInfo.InvariantCulture));
				return r;
			}
			p = new EnvPlace { Latitude = i.AnchorLatitude, Longitude = i.AnchorLongitude, Source = EnvPlaceSource.EarthAnchor, Name = i.DocumentName ?? "" };
			if (Math.Abs(i.AnchorElevationM) > 0.0)
			{
				p.ElevationM = i.AnchorElevationM;
			}
		}
		else if (i.HasStamp && TryStampPlace(i, out double slat, out double slon))
		{
			p = new EnvPlace { Latitude = slat, Longitude = slon, Source = EnvPlaceSource.TerrainModel, Name = i.DocumentName ?? "" };
		}
		else
		{
			r.Error = EnvMessages.BadPlace("the place of the model is not known");
			return r;
		}
		if (o.ElevationMode == EnvElevationMode.Manual)
		{
			p.ElevationM = o.ElevationM;
		}
		else if (!p.ElevationM.HasValue && !double.IsNaN(i.ModelGroundM) && p.Source == EnvPlaceSource.TerrainModel)
		{
			p.ElevationM = i.ModelGroundM;
		}
		r.Place = p;
		return r;
	}

	private static bool TryStampPlace(EnvSiteInputs i, out double lat, out double lon)
	{
		lat = 0.0;
		lon = 0.0;
		try
		{
			(double Lon, double Lat) ll = Terra.Geodesy.ModelCrs.ToLonLat(i.StampCrs, i.StampOriginX, i.StampOriginY);
			lon = ll.Lon;
			lat = ll.Lat;
			return EnvPlace.IsValid(lat, lon);
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is TerraException || ex is NotSupportedException || ex is FormatException)
		{
			return false;
		}
	}
}
