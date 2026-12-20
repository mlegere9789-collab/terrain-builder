using System;
using System.Globalization;

namespace Terra.Sun;

/// <summary>A place on Earth with the atmosphere assumptions of the SPA. Works for any latitude and longitude, including the poles and the antimeridian.</summary>
public sealed class Observer
{
	/// <summary>Degrees north, -90 to 90.</summary>
	public double Latitude { get; }
	/// <summary>Degrees east, -180 to 180 (any value is wrapped).</summary>
	public double Longitude { get; }
	/// <summary>Height above sea level in metres.</summary>
	public double ElevationM { get; }
	/// <summary>Air pressure in hectopascal; by default the standard atmosphere at the elevation.</summary>
	public double PressureHPa { get; }
	/// <summary>Air temperature in degrees Celsius used for refraction; 12 by default (the pvlib default).</summary>
	public double TemperatureC { get; }
	/// <summary>Refraction at the horizon in degrees (0.5667 in the SPA).</summary>
	public double RefractionAtHorizon { get; }

	public Observer(double latitude, double longitude, double elevationM = 0.0, double pressureHPa = double.NaN, double temperatureC = 12.0, double refractionAtHorizon = Spa.DefaultAtmosphericRefraction)
	{
		if (double.IsNaN(latitude) || double.IsInfinity(latitude) || latitude < -90.0 || latitude > 90.0)
		{
			throw new ArgumentOutOfRangeException("latitude", "latitude must be between -90 and 90 degrees");
		}
		if (double.IsNaN(longitude) || double.IsInfinity(longitude))
		{
			throw new ArgumentOutOfRangeException("longitude", "longitude must be a finite number");
		}
		if (double.IsNaN(elevationM) || double.IsInfinity(elevationM))
		{
			throw new ArgumentOutOfRangeException("elevationM");
		}
		Latitude = latitude;
		Longitude = WrapLongitude(longitude);
		ElevationM = elevationM;
		PressureHPa = double.IsNaN(pressureHPa) ? StandardPressureHPa(elevationM) : pressureHPa;
		TemperatureC = temperatureC;
		RefractionAtHorizon = refractionAtHorizon;
	}

	/// <summary>Wraps a longitude into [-180, 180).</summary>
	public static double WrapLongitude(double lon)
	{
		double r = lon - 360.0 * Math.Floor((lon + 180.0) / 360.0);
		return r;
	}

	/// <summary>Standard-atmosphere pressure in hPa at a height in metres (ISA, clamped to 0..11000 m).</summary>
	public static double StandardPressureHPa(double heightM)
	{
		double h = Math.Max(0.0, Math.Min(11000.0, heightM));
		return 1013.25 * Math.Pow(1.0 - 2.25577e-5 * h, 5.25588);
	}

	/// <summary>An observer at sea level with the SPA's default atmosphere, for quick use.</summary>
	public static Observer At(double latitude, double longitude)
	{
		return new Observer(latitude, longitude);
	}

	public override string ToString()
	{
		return Latitude.ToString("0.#####", CultureInfo.InvariantCulture) + ", " + Longitude.ToString("0.#####", CultureInfo.InvariantCulture);
	}
}

/// <summary>The Sun's place in the sky at one instant.</summary>
public readonly struct SunPosition
{
	/// <summary>Azimuth in degrees clockwise from true north (0 N, 90 E, 180 S, 270 W).</summary>
	public double Azimuth { get; }
	/// <summary>Elevation above the horizon in degrees, with atmospheric refraction.</summary>
	public double Elevation { get; }
	/// <summary>Elevation without refraction (what the geometry of a shadow uses).</summary>
	public double ElevationGeometric { get; }
	/// <summary>Zenith angle with refraction.</summary>
	public double Zenith => 90.0 - Elevation;
	/// <summary>Equation of time in minutes.</summary>
	public double EquationOfTimeMinutes { get; }
	/// <summary>Earth-Sun distance in astronomical units.</summary>
	public double DistanceAu { get; }
	/// <summary>Geocentric declination in degrees.</summary>
	public double Declination { get; }
	/// <summary>The UTC instant (Unix seconds).</summary>
	public double UnixSeconds { get; }

	internal SunPosition(double azimuth, double elevation, double elevationGeometric, double eot, double distanceAu, double declination, double unix)
	{
		Azimuth = azimuth;
		Elevation = elevation;
		ElevationGeometric = elevationGeometric;
		EquationOfTimeMinutes = eot;
		DistanceAu = distanceAu;
		Declination = declination;
		UnixSeconds = unix;
	}

	/// <summary>True when the centre of the Sun is above the horizon (geometric elevation above zero).</summary>
	public bool IsUp => ElevationGeometric > 0.0;
}

/// <summary>Sun position queries.</summary>
public static class Solar
{
	/// <summary>Sun position at a UTC instant given as Unix seconds. Delta T comes from the year when not given.</summary>
	public static SunPosition At(Observer o, double unixSeconds, double? deltaT = null)
	{
		double dt = deltaT ?? DeltaT.ForDate(SunTime.FromUnixExact(unixSeconds));
		SpaResult r = Spa.Compute(unixSeconds, o.Latitude, o.Longitude, o.ElevationM, o.PressureHPa, o.TemperatureC, dt, o.RefractionAtHorizon);
		return new SunPosition(r.Azimuth, r.ElevationApparent, r.ElevationGeometric, r.EquationOfTimeMinutes, r.DistanceAu, r.Declination, unixSeconds);
	}

	/// <summary>Sun position at a UTC DateTime (the wall-clock fields are read as UTC).</summary>
	public static SunPosition At(Observer o, DateTime utc, double? deltaT = null)
	{
		return At(o, SunTime.ToUnixExact(utc), deltaT);
	}

	/// <summary>Sun position at a local wall-clock time in a zone.</summary>
	public static SunPosition AtLocal(Observer o, ZoneInfo zone, DateTime local, double? deltaT = null, LocalTimePolicy policy = LocalTimePolicy.EarlierThenForward)
	{
		double frac = (local.Ticks % TimeSpan.TicksPerSecond) / (double)TimeSpan.TicksPerSecond;
		return At(o, zone.ToUnix(local, policy) + frac, deltaT);
	}
}
