using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Sun;

namespace Terra.Env;

/// <summary>Where the time zone of a site came from.</summary>
public enum ZoneSource
{
	Settings,
	WeatherService,
	PlaceSearch,
	Document,
	NearestPlace,
	Longitude,
	/// <summary>The legal zone boundary that contains the place (QC-8 M2).</summary>
	Boundary,
}

/// <summary>The clock of the site: its zone, how that zone was chosen, and the local time now.</summary>
public sealed class SiteClock
{
	public string ZoneId { get; set; } = "";

	public ZoneSource Source { get; set; }

	public int OffsetSeconds { get; set; }

	public bool Dst { get; set; }

	public string Abbreviation { get; set; } = "";

	/// <summary>Distance to the reference place when the zone was taken from the nearest place, else 0.</summary>
	public double DistanceKm { get; set; }

	public bool Confident { get; set; } = true;

	/// <summary>Local time at the site at the moment the report was made.</summary>
	public DateTime LocalNow { get; set; }

	public DateTime UtcNow { get; set; }

	public List<Msg> Messages { get; set; } = new List<Msg>();

	/// <summary>"UTC+02:00" style text of the offset.</summary>
	public string OffsetText
	{
		get
		{
			int s = OffsetSeconds;
			string sign = s < 0 ? "-" : "+";
			s = Math.Abs(s);
			return "UTC" + sign + (s / 3600).ToString("00", CultureInfo.InvariantCulture) + ":" + (s % 3600 / 60).ToString("00", CultureInfo.InvariantCulture);
		}
	}
}

public static class EnvTimezone
{
	/// <summary>Chooses the zone of a place. Order: the zone named in the settings, the zone the weather service names for the coordinates, the zone a place search gave, the zone saved in the document, the zone of the nearest known place, and last the whole-hour zone of the longitude. A name that is not a known zone is skipped.</summary>
	public static SiteClock Resolve(EnvPlace place, string settingsZone, string serviceZone, string documentZone, DateTime utcNow)
	{
		SiteClock c = new SiteClock { UtcNow = utcNow };
		ZoneInfo zone = null;
		(string name, ZoneSource src)[] candidates =
		{
			(settingsZone, ZoneSource.Settings),
			(serviceZone, ZoneSource.WeatherService),
			(place.ZoneHint, ZoneSource.PlaceSearch),
			(documentZone, ZoneSource.Document)
		};
		foreach ((string name, ZoneSource src) in candidates)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				continue;
			}
			ZoneInfo z = TimeZoneDb.Find(name.Trim());
			if (z != null)
			{
				zone = z;
				c.Source = src;
				break;
			}
		}
		if (zone == null)
		{
			ZoneChoice ch = TimeZoneDb.Choose(place.Latitude, place.Longitude, null);
			zone = ch.Zone;
			c.DistanceKm = ch.DistanceKm;
			c.Confident = ch.Confident;
			if (ch.Kind == ZoneChoiceKind.Boundary)
			{
				c.Source = ZoneSource.Boundary;
				if (!ch.Confident)
				{
					c.Messages.Add(SunMessages.W1220(zone.Id, ch.BorderKm));
				}
			}
			else if (ch.Kind == ZoneChoiceKind.NearestZone)
			{
				c.Source = ZoneSource.NearestPlace;
				if (!ch.Confident)
				{
					c.Messages.Add(EnvMessages.ZoneGuess(zone.Id, ch.DistanceKm));
				}
			}
			else
			{
				c.Source = ZoneSource.Longitude;
				c.Confident = false;
				c.Messages.Add(EnvMessages.ZoneGuess(zone.Id, 0.0));
			}
		}
		c.ZoneId = zone.Id;
		long unix = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
		c.OffsetSeconds = zone.OffsetAt(unix, out bool dst, out string abbrev);
		c.Dst = dst;
		c.Abbreviation = abbrev ?? "";
		c.LocalNow = zone.ToLocal(unix);
		return c;
	}
}

/// <summary>What the sun does at the site over the year, from the Sun module (works offline and anywhere, including the polar circles).</summary>
public sealed class SiteSun
{
	/// <summary>Hours between sunrise and sunset on the 15th of each month (index 0 to 11); 24 or 0 inside the polar circles.</summary>
	public double[] DaylightHours { get; set; } = new double[12];

	public double LongestDayHours { get; set; }

	public double ShortestDayHours { get; set; }

	/// <summary>The solstice date (yyyy-MM-dd) of the longest and shortest day.</summary>
	public string LongestDate { get; set; } = "";

	public string ShortestDate { get; set; } = "";

	/// <summary>Highest elevation of the sun in degrees on the longest and the shortest day.</summary>
	public double NoonElevationLongest { get; set; }

	public double NoonElevationShortest { get; set; }

	public string TodaySunrise { get; set; } = "";

	public string TodaySunset { get; set; } = "";

	/// <summary>"polar-day", "polar-night" or "" for today.</summary>
	public string TodayState { get; set; } = "";

	public bool PolarDayInYear { get; set; }

	public bool PolarNightInYear { get; set; }
}

public static class EnvSun
{
	public static SiteSun Compute(EnvPlace place, SiteClock clock, double elevationM)
	{
		ZoneInfo zone = TimeZoneDb.Find(clock.ZoneId);
		Observer o = new Observer(place.Latitude, place.Longitude, double.IsNaN(elevationM) ? 0.0 : elevationM);
		int year = clock.LocalNow.Year;
		SiteSun s = new SiteSun();
		for (int m = 0; m < 12; m++)
		{
			SunDay d = SunEvents.ForDay(o, zone, new DateTime(year, m + 1, 15));
			s.DaylightHours[m] = d.State == SunDayState.PolarDay ? 24.0 : (d.State == SunDayState.PolarNight ? 0.0 : d.DaylightHours);
			if (d.State == SunDayState.PolarDay)
			{
				s.PolarDayInYear = true;
			}
			if (d.State == SunDayState.PolarNight)
			{
				s.PolarNightInYear = true;
			}
		}
		DateTime june = new DateTime(year, 6, 21);
		DateTime dec = new DateTime(year, 12, 21);
		SunDay dj = SunEvents.ForDay(o, zone, june);
		SunDay dd = SunEvents.ForDay(o, zone, dec);
		double hj = dj.State == SunDayState.PolarDay ? 24.0 : (dj.State == SunDayState.PolarNight ? 0.0 : dj.DaylightHours);
		double hd = dd.State == SunDayState.PolarDay ? 24.0 : (dd.State == SunDayState.PolarNight ? 0.0 : dd.DaylightHours);
		bool juneLonger = hj >= hd;
		s.LongestDate = (juneLonger ? june : dec).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		s.ShortestDate = (juneLonger ? dec : june).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		s.LongestDayHours = juneLonger ? hj : hd;
		s.ShortestDayHours = juneLonger ? hd : hj;
		s.NoonElevationLongest = (juneLonger ? dj : dd).MaxElevationDeg;
		s.NoonElevationShortest = (juneLonger ? dd : dj).MaxElevationDeg;
		SunDay today = SunEvents.ForDay(o, zone, clock.LocalNow.Date);
		if (today.State == SunDayState.PolarDay)
		{
			s.TodayState = "polar-day";
		}
		else if (today.State == SunDayState.PolarNight)
		{
			s.TodayState = "polar-night";
		}
		else
		{
			s.TodaySunrise = today.Sunrise != null ? today.Sunrise.Local.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
			s.TodaySunset = today.Sunset != null ? today.Sunset.Local.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
		}
		return s;
	}
}
