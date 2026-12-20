using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Env;

/// <summary>The weather at the site now (all in SI units: degrees Celsius, millimetres, metres per second, hectopascal, percent). A value the service did not give is NaN.</summary>
public sealed class CurrentWeather
{
	/// <summary>Local time of the observation as the service wrote it, "yyyy-MM-ddTHH:mm".</summary>
	public string Time { get; set; } = "";

	public double TemperatureC { get; set; } = double.NaN;

	public double ApparentC { get; set; } = double.NaN;

	public double HumidityPct { get; set; } = double.NaN;

	public double PrecipMm { get; set; } = double.NaN;

	public double WindMs { get; set; } = double.NaN;

	public double WindDirDeg { get; set; } = double.NaN;

	public double GustMs { get; set; } = double.NaN;

	public double PressureHpa { get; set; } = double.NaN;

	public double CloudPct { get; set; } = double.NaN;

	/// <summary>WMO weather code, or -1.</summary>
	public int WeatherCode { get; set; } = -1;
}

/// <summary>One day of the forecast.</summary>
public sealed class DailyForecast
{
	public string Date { get; set; } = "";

	public double TmaxC { get; set; } = double.NaN;

	public double TminC { get; set; } = double.NaN;

	public double PrecipMm { get; set; } = double.NaN;

	public double PrecipProbPct { get; set; } = double.NaN;

	public double WindMaxMs { get; set; } = double.NaN;

	public double GustMaxMs { get; set; } = double.NaN;

	public double UvIndexMax { get; set; } = double.NaN;

	public string Sunrise { get; set; } = "";

	public string Sunset { get; set; } = "";

	public int WeatherCode { get; set; } = -1;
}

/// <summary>The weather service's answer for the site: now, and the days ahead.</summary>
public sealed class WeatherSnapshot
{
	/// <summary>The grid point the service used.</summary>
	public double Latitude { get; set; }

	public double Longitude { get; set; }

	/// <summary>The elevation the values are valid for.</summary>
	public double ElevationM { get; set; } = double.NaN;

	/// <summary>IANA zone the service names for the place.</summary>
	public string Timezone { get; set; } = "";

	public string TimezoneAbbreviation { get; set; } = "";

	public int UtcOffsetSeconds { get; set; }

	public CurrentWeather Current { get; set; }

	public List<DailyForecast> Days { get; set; } = new List<DailyForecast>();
}

/// <summary>Daily weather of past years (reanalysis). Arrays have one value per day, NaN for a missing value.</summary>
public sealed class ClimateDaily
{
	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double ElevationM { get; set; } = double.NaN;

	public string Timezone { get; set; } = "";

	public List<DateTime> Dates { get; set; } = new List<DateTime>();

	public double[] TmaxC { get; set; } = new double[0];

	public double[] TminC { get; set; } = new double[0];

	public double[] PrecipMm { get; set; } = new double[0];

	public double[] WindMaxMs { get; set; } = new double[0];

	public double[] GustMaxMs { get; set; } = new double[0];

	/// <summary>Dominant wind direction of the day, degrees the wind blows from (0 = north, 90 = east).</summary>
	public double[] WindDirDeg { get; set; } = new double[0];

	/// <summary>Daily sum of shortwave radiation in megajoules per square metre.</summary>
	public double[] RadiationMj { get; set; } = new double[0];

	public int Count => Dates.Count;
}

/// <summary>The soil at a depth range for one property, in the unit the service gives after its own scaling factor.</summary>
public sealed class SoilLayer
{
	public int TopCm { get; set; }

	public int BottomCm { get; set; }

	public double Value { get; set; } = double.NaN;
}

public sealed class SoilProperty
{
	public string Name { get; set; } = "";

	/// <summary>The unit of the values ("%", "pH", "g/kg", ...), as the service names it.</summary>
	public string Unit { get; set; } = "";

	public List<SoilLayer> Layers { get; set; } = new List<SoilLayer>();

	/// <summary>The mean over the layers weighted by their thickness; NaN when no layer has a value.</summary>
	public double Mean()
	{
		double sum = 0.0;
		double w = 0.0;
		foreach (SoilLayer l in Layers)
		{
			if (!double.IsNaN(l.Value) && l.BottomCm > l.TopCm)
			{
				double t = l.BottomCm - l.TopCm;
				sum += l.Value * t;
				w += t;
			}
		}
		return w > 0.0 ? sum / w : double.NaN;
	}
}

public sealed class SoilProfile
{
	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public List<SoilProperty> Properties { get; set; } = new List<SoilProperty>();

	public SoilProperty Find(string name)
	{
		return Properties.FirstOrDefault((SoilProperty p) => p.Name == name);
	}

	/// <summary>True when the service returned no value at all (water, ice or built-up land has no soil).</summary>
	public bool Empty => Properties.All((SoilProperty p) => double.IsNaN(p.Mean()));
}

/// <summary>An earthquake of the catalogue.</summary>
public sealed class QuakeEvent
{
	public double Magnitude { get; set; }

	public DateTime TimeUtc { get; set; }

	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double DepthKm { get; set; }

	public string Place { get; set; } = "";

	/// <summary>Distance from the site in kilometres (set by the analysis).</summary>
	public double DistanceKm { get; set; }
}

/// <summary>A place found by the place search.</summary>
public sealed class PlaceMatch
{
	public string Name { get; set; } = "";

	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double ElevationM { get; set; } = double.NaN;

	public string Country { get; set; } = "";

	public string Admin { get; set; } = "";

	public string Timezone { get; set; } = "";

	public long Population { get; set; }

	public string Label => Name + (string.IsNullOrEmpty(Admin) || Admin == Name ? "" : ", " + Admin) + (string.IsNullOrEmpty(Country) ? "" : ", " + Country);

	public EnvPlace ToPlace()
	{
		return new EnvPlace
		{
			Name = Name,
			Latitude = Latitude,
			Longitude = Longitude,
			ElevationM = double.IsNaN(ElevationM) ? (double?)null : ElevationM,
			Source = EnvPlaceSource.Search,
			Region = string.Join(", ", new[] { Admin, Country }.Where((string s) => !string.IsNullOrEmpty(s) && s != Name)),
			ZoneHint = Timezone
		};
	}
}
