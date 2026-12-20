using System;

namespace Terra.Sun;

/// <summary>The numbers a host application's sun object needs for a moment: direction, north, place and clock split into standard time zone and daylight saving.</summary>
public sealed class SunHostValues
{
	public double Azimuth { get; private set; }
	/// <summary>Geometric elevation: the direction the light travels along.</summary>
	public double Altitude { get; private set; }
	/// <summary>North in the host's convention: degrees counter-clockwise from the +X axis (90 for +Y).</summary>
	public double NorthDeg { get; private set; }
	public double Latitude { get; private set; }
	public double Longitude { get; private set; }
	/// <summary>Standard time zone in hours east of UTC (without daylight saving).</summary>
	public double ZoneHours { get; private set; }
	/// <summary>Daylight saving in minutes (0 when none, negative for zones with negative saving).</summary>
	public int DaylightMinutes { get; private set; }
	public DateTime Local { get; private set; }
	public DateTime Utc { get; private set; }
	/// <summary>Direct sun strength 0 to 1 relative to the Sun at the zenith.</summary>
	public double Intensity { get; private set; }
	/// <summary>False when the Sun is below the horizon: no direct light, only skylight.</summary>
	public bool SunIsUp { get; private set; }

	public static SunHostValues For(SunSite site, double unixSeconds)
	{
		SunPosition p = Solar.At(site.Observer, unixSeconds);
		long s = (long)Math.Round(unixSeconds);
		int off = site.Zone.OffsetAt(s);
		int std = site.Zone.StandardOffsetAt(s);
		return new SunHostValues
		{
			Azimuth = p.Azimuth,
			Altitude = p.ElevationGeometric,
			NorthDeg = site.Frame.RhinoNorthDegrees,
			Latitude = site.Observer.Latitude,
			Longitude = site.Observer.Longitude,
			ZoneHours = std / 3600.0,
			DaylightMinutes = (off - std) / 60,
			Local = site.Zone.ToLocal(s),
			Utc = SunTime.FromUnix(s),
			Intensity = LightModel.DirectIntensity(p.Elevation),
			SunIsUp = p.ElevationGeometric > -0.83,
		};
	}
}
