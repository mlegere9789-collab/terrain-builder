using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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

	/// <summary>A place from the place module (<see cref="Terra.AnyPlace.PlaceFix"/>): coordinates of any notation, a known place name or an online search result.</summary>
	public static EnvPlace FromFix(Terra.AnyPlace.PlaceFix fix, EnvPlaceSource source)
	{
		return new EnvPlace { Name = fix.Label, Latitude = fix.Lat, Longitude = fix.Lon, Source = source, Region = fix.Country };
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
			if (Terra.AnyPlace.PlaceParser.TryParse(text, out Terra.AnyPlace.PlaceFix fix, out Msg parseError))
			{
				p = EnvPlace.FromFix(fix, fix.Kind == Terra.AnyPlace.PlaceKind.Gazetteer ? EnvPlaceSource.Search : EnvPlaceSource.Typed);
			}
			else if (parseError.Code == "E1041")
			{
				// not a coordinate and not a place of the built-in list: only the online place search can find it
				r.NeedsSearch = true;
				r.SearchText = text;
				return r;
			}
			else
			{
				r.Error = parseError;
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
