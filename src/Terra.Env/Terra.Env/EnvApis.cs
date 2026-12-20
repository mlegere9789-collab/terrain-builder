using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.Env;

/// <summary>Addresses and answer readers of the providers. The addresses follow the public documentation of each service; the readers check what they read and refuse an answer that is not of the documented shape.</summary>
public static class EnvApis
{
	private static string D(double v)
	{
		double r = Math.Round(v, 4, MidpointRounding.AwayFromZero);
		return (r == 0.0 ? 0.0 : r).ToString("0.####", CultureInfo.InvariantCulture);
	}

	private static string Day(DateTime d)
	{
		return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	private static string Elev(EnvPlace p)
	{
		return p.ElevationM.HasValue ? "&elevation=" + Math.Round(p.ElevationM.Value, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) : "";
	}

	/// <summary>The weather forecast request. <paramref name="place"/> must already be rounded to the privacy precision.</summary>
	public static string ForecastUrl(EnvPlace place, int forecastDays)
	{
		return "https://api.open-meteo.com/v1/forecast?latitude=" + D(place.Latitude) + "&longitude=" + D(place.Longitude)
			+ "&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,cloud_cover,surface_pressure,wind_speed_10m,wind_direction_10m,wind_gusts_10m"
			+ "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,precipitation_probability_max,wind_speed_10m_max,wind_gusts_10m_max,uv_index_max,sunrise,sunset"
			+ "&timezone=auto&wind_speed_unit=ms&forecast_days=" + Math.Max(1, Math.Min(16, forecastDays)).ToString(CultureInfo.InvariantCulture) + Elev(place);
	}

	/// <summary>The history request for <paramref name="years"/> complete years before the year of <paramref name="today"/> (the same address all year, so that one saved copy serves all year).</summary>
	public static string ArchiveUrl(EnvPlace place, int years, DateTime today, out int firstYear, out int lastYear)
	{
		lastYear = today.Year - 1;
		firstYear = lastYear - Math.Max(1, years) + 1;
		return "https://archive-api.open-meteo.com/v1/archive?latitude=" + D(place.Latitude) + "&longitude=" + D(place.Longitude)
			+ "&start_date=" + Day(new DateTime(firstYear, 1, 1)) + "&end_date=" + Day(new DateTime(lastYear, 12, 31))
			+ "&daily=temperature_2m_max,temperature_2m_min,precipitation_sum,wind_speed_10m_max,wind_gusts_10m_max,wind_direction_10m_dominant,shortwave_radiation_sum"
			+ "&timezone=auto&wind_speed_unit=ms" + Elev(place);
	}

	public static string ElevationUrl(EnvPlace place)
	{
		return "https://api.open-meteo.com/v1/elevation?latitude=" + D(place.Latitude) + "&longitude=" + D(place.Longitude);
	}

	public static string GeocodingUrl(string name, int count, bool french)
	{
		return "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(name.Trim()) + "&count=" + Math.Max(1, Math.Min(20, count)).ToString(CultureInfo.InvariantCulture) + "&language=" + (french ? "fr" : "en") + "&format=json";
	}

	public static readonly string[] SoilProperties = { "clay", "sand", "silt", "phh2o", "soc", "bdod", "cec", "nitrogen" };

	public static readonly string[] SoilDepths = { "0-5cm", "5-15cm", "15-30cm" };

	public static string SoilUrl(EnvPlace place)
	{
		StringBuilder sb = new StringBuilder("https://rest.isric.org/soilgrids/v2.0/properties/query?lon=" + D(place.Longitude) + "&lat=" + D(place.Latitude));
		foreach (string p in SoilProperties)
		{
			sb.Append("&property=").Append(p);
		}
		foreach (string d in SoilDepths)
		{
			sb.Append("&depth=").Append(d);
		}
		sb.Append("&value=mean");
		return sb.ToString();
	}

	/// <summary>The earthquake catalogue request: events from 1 January of <c>year - years</c> on (no end date, so the address is the same all year).</summary>
	public static string QuakeUrl(EnvPlace place, double radiusKm, double minMagnitude, int years, DateTime today)
	{
		return "https://earthquake.usgs.gov/fdsnws/event/1/query?format=geojson&latitude=" + D(place.Latitude) + "&longitude=" + D(place.Longitude)
			+ "&maxradiuskm=" + Math.Round(Math.Max(1.0, Math.Min(500.0, radiusKm)), 1).ToString("0.#", CultureInfo.InvariantCulture)
			+ "&minmagnitude=" + Math.Round(minMagnitude, 1).ToString("0.0", CultureInfo.InvariantCulture)
			+ "&starttime=" + Day(new DateTime(Math.Max(1900, today.Year - Math.Max(1, years)), 1, 1)) + "&orderby=magnitude&limit=20000";
	}

	// ---- readers ----

	private static JsonDocument Parse(string provider, string json)
	{
		try
		{
			JsonDocument d = JsonDocument.Parse(json);
			if (d.RootElement.ValueKind != JsonValueKind.Object)
			{
				d.Dispose();
				throw new TerraException(EnvMessages.BadData(provider, "the answer is not a JSON object"));
			}
			if (d.RootElement.TryGetProperty("error", out JsonElement err) && err.ValueKind == JsonValueKind.True)
			{
				string reason = d.RootElement.TryGetProperty("reason", out JsonElement r) && r.ValueKind == JsonValueKind.String ? r.GetString() : "the service reported an error";
				d.Dispose();
				throw new TerraException(EnvMessages.BadData(provider, reason));
			}
			return d;
		}
		catch (JsonException ex)
		{
			throw new TerraException(EnvMessages.BadData(provider, "not valid JSON (" + ex.Message + ")"));
		}
	}

	private static double Num(JsonElement e, string name)
	{
		return e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
	}

	private static string Str(JsonElement e, string name)
	{
		return e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
	}

	private static double At(JsonElement arr, int i)
	{
		if (arr.ValueKind != JsonValueKind.Array || i >= arr.GetArrayLength())
		{
			return double.NaN;
		}
		JsonElement v = arr[i];
		return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
	}

	private static string StrAt(JsonElement arr, int i)
	{
		if (arr.ValueKind != JsonValueKind.Array || i >= arr.GetArrayLength())
		{
			return "";
		}
		JsonElement v = arr[i];
		return v.ValueKind == JsonValueKind.String ? v.GetString() : "";
	}

	private static double[] Series(JsonElement daily, string name, int n)
	{
		double[] a = new double[n];
		bool has = daily.TryGetProperty(name, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array;
		for (int i = 0; i < n; i++)
		{
			a[i] = has ? At(arr, i) : double.NaN;
		}
		return a;
	}

	public static WeatherSnapshot ParseForecast(string json)
	{
		const string who = "Open-Meteo forecast";
		using (JsonDocument d = Parse(who, json))
		{
			JsonElement root = d.RootElement;
			if (!root.TryGetProperty("latitude", out _) || !root.TryGetProperty("longitude", out _))
			{
				throw new TerraException(EnvMessages.BadData(who, "no latitude and longitude in the answer"));
			}
			WeatherSnapshot w = new WeatherSnapshot
			{
				Latitude = Num(root, "latitude"),
				Longitude = Num(root, "longitude"),
				ElevationM = Num(root, "elevation"),
				Timezone = Str(root, "timezone"),
				TimezoneAbbreviation = Str(root, "timezone_abbreviation"),
				UtcOffsetSeconds = (int)(double.IsNaN(Num(root, "utc_offset_seconds")) ? 0.0 : Num(root, "utc_offset_seconds"))
			};
			if (root.TryGetProperty("current", out JsonElement cur) && cur.ValueKind == JsonValueKind.Object)
			{
				double code = Num(cur, "weather_code");
				w.Current = new CurrentWeather
				{
					Time = Str(cur, "time"),
					TemperatureC = Num(cur, "temperature_2m"),
					ApparentC = Num(cur, "apparent_temperature"),
					HumidityPct = Num(cur, "relative_humidity_2m"),
					PrecipMm = Num(cur, "precipitation"),
					WindMs = Num(cur, "wind_speed_10m"),
					WindDirDeg = Num(cur, "wind_direction_10m"),
					GustMs = Num(cur, "wind_gusts_10m"),
					PressureHpa = Num(cur, "surface_pressure"),
					CloudPct = Num(cur, "cloud_cover"),
					WeatherCode = double.IsNaN(code) ? -1 : (int)code
				};
			}
			if (root.TryGetProperty("daily", out JsonElement daily) && daily.ValueKind == JsonValueKind.Object && daily.TryGetProperty("time", out JsonElement time) && time.ValueKind == JsonValueKind.Array)
			{
				int n = time.GetArrayLength();
				double[] tmax = Series(daily, "temperature_2m_max", n);
				double[] tmin = Series(daily, "temperature_2m_min", n);
				double[] pr = Series(daily, "precipitation_sum", n);
				double[] pp = Series(daily, "precipitation_probability_max", n);
				double[] ws = Series(daily, "wind_speed_10m_max", n);
				double[] wg = Series(daily, "wind_gusts_10m_max", n);
				double[] uv = Series(daily, "uv_index_max", n);
				double[] wc = Series(daily, "weather_code", n);
				bool hasRise = daily.TryGetProperty("sunrise", out JsonElement rise);
				bool hasSet = daily.TryGetProperty("sunset", out JsonElement set);
				for (int i = 0; i < n; i++)
				{
					w.Days.Add(new DailyForecast
					{
						Date = StrAt(time, i),
						TmaxC = tmax[i],
						TminC = tmin[i],
						PrecipMm = pr[i],
						PrecipProbPct = pp[i],
						WindMaxMs = ws[i],
						GustMaxMs = wg[i],
						UvIndexMax = uv[i],
						Sunrise = hasRise ? StrAt(rise, i) : "",
						Sunset = hasSet ? StrAt(set, i) : "",
						WeatherCode = double.IsNaN(wc[i]) ? -1 : (int)wc[i]
					});
				}
			}
			if (w.Current == null && w.Days.Count == 0)
			{
				throw new TerraException(EnvMessages.BadData(who, "the answer has neither current weather nor a forecast"));
			}
			return w;
		}
	}

	public static ClimateDaily ParseArchive(string json)
	{
		const string who = "Open-Meteo historical weather";
		using (JsonDocument d = Parse(who, json))
		{
			JsonElement root = d.RootElement;
			if (!root.TryGetProperty("daily", out JsonElement daily) || daily.ValueKind != JsonValueKind.Object || !daily.TryGetProperty("time", out JsonElement time) || time.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(EnvMessages.BadData(who, "no daily values in the answer"));
			}
			int n = time.GetArrayLength();
			ClimateDaily c = new ClimateDaily
			{
				Latitude = Num(root, "latitude"),
				Longitude = Num(root, "longitude"),
				ElevationM = Num(root, "elevation"),
				Timezone = Str(root, "timezone")
			};
			for (int i = 0; i < n; i++)
			{
				if (!DateTime.TryParseExact(StrAt(time, i), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
				{
					throw new TerraException(EnvMessages.BadData(who, "a date is not written as yyyy-mm-dd"));
				}
				if (i > 0 && dt <= c.Dates[i - 1])
				{
					throw new TerraException(EnvMessages.BadData(who, "the days are not in order"));
				}
				c.Dates.Add(dt);
			}
			c.TmaxC = Series(daily, "temperature_2m_max", n);
			c.TminC = Series(daily, "temperature_2m_min", n);
			c.PrecipMm = Series(daily, "precipitation_sum", n);
			c.WindMaxMs = Series(daily, "wind_speed_10m_max", n);
			c.GustMaxMs = Series(daily, "wind_gusts_10m_max", n);
			c.WindDirDeg = Series(daily, "wind_direction_10m_dominant", n);
			c.RadiationMj = Series(daily, "shortwave_radiation_sum", n);
			if (n < 365)
			{
				throw new TerraException(EnvMessages.BadData(who, "fewer than 365 days: too short for a climate"));
			}
			return c;
		}
	}

	public static double ParseElevation(string json)
	{
		const string who = "Open-Meteo elevation";
		using (JsonDocument d = Parse(who, json))
		{
			if (!d.RootElement.TryGetProperty("elevation", out JsonElement e))
			{
				throw new TerraException(EnvMessages.BadData(who, "no elevation in the answer"));
			}
			double v = e.ValueKind == JsonValueKind.Array ? At(e, 0) : (e.ValueKind == JsonValueKind.Number ? e.GetDouble() : double.NaN);
			if (double.IsNaN(v) || v < -1000.0 || v > 9000.0)
			{
				throw new TerraException(EnvMessages.BadData(who, "the elevation is not a number between -1000 and 9000 m"));
			}
			return v;
		}
	}

	public static IReadOnlyList<PlaceMatch> ParseGeocoding(string json)
	{
		const string who = "Open-Meteo place search";
		List<PlaceMatch> list = new List<PlaceMatch>();
		using (JsonDocument d = Parse(who, json))
		{
			if (!d.RootElement.TryGetProperty("results", out JsonElement res))
			{
				return list;
			}
			if (res.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(EnvMessages.BadData(who, "results is not a list"));
			}
			foreach (JsonElement r in res.EnumerateArray())
			{
				double la = Num(r, "latitude");
				double lo = Num(r, "longitude");
				if (!EnvPlace.IsValid(la, lo))
				{
					continue;
				}
				double pop = Num(r, "population");
				list.Add(new PlaceMatch
				{
					Name = Str(r, "name"),
					Latitude = la,
					Longitude = lo,
					ElevationM = Num(r, "elevation"),
					Country = Str(r, "country"),
					Admin = Str(r, "admin1"),
					Timezone = Str(r, "timezone"),
					Population = double.IsNaN(pop) ? 0 : (long)pop
				});
			}
		}
		return list;
	}

	public static SoilProfile ParseSoil(string json)
	{
		const string who = "ISRIC SoilGrids";
		using (JsonDocument d = Parse(who, json))
		{
			JsonElement root = d.RootElement;
			if (!root.TryGetProperty("properties", out JsonElement props) || props.ValueKind != JsonValueKind.Object || !props.TryGetProperty("layers", out JsonElement layers) || layers.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(EnvMessages.BadData(who, "no layers in the answer"));
			}
			SoilProfile s = new SoilProfile();
			if (root.TryGetProperty("geometry", out JsonElement g) && g.TryGetProperty("coordinates", out JsonElement c) && c.ValueKind == JsonValueKind.Array)
			{
				s.Longitude = At(c, 0);
				s.Latitude = At(c, 1);
			}
			foreach (JsonElement layer in layers.EnumerateArray())
			{
				SoilProperty p = new SoilProperty { Name = Str(layer, "name") };
				double factor = 1.0;
				if (layer.TryGetProperty("unit_measure", out JsonElement um) && um.ValueKind == JsonValueKind.Object)
				{
					double f = Num(um, "d_factor");
					if (!double.IsNaN(f) && f > 0.0)
					{
						factor = f;
					}
					p.Unit = Str(um, "target_units");
				}
				if (layer.TryGetProperty("depths", out JsonElement depths) && depths.ValueKind == JsonValueKind.Array)
				{
					foreach (JsonElement dep in depths.EnumerateArray())
					{
						SoilLayer l = new SoilLayer();
						if (dep.TryGetProperty("range", out JsonElement rg))
						{
							l.TopCm = (int)Num(rg, "top_depth");
							l.BottomCm = (int)Num(rg, "bottom_depth");
						}
						if (dep.TryGetProperty("values", out JsonElement vals) && vals.ValueKind == JsonValueKind.Object)
						{
							double m = Num(vals, "mean");
							l.Value = double.IsNaN(m) ? double.NaN : m / factor;
						}
						p.Layers.Add(l);
					}
				}
				if (p.Name.Length > 0)
				{
					s.Properties.Add(p);
				}
			}
			if (s.Properties.Count == 0)
			{
				throw new TerraException(EnvMessages.BadData(who, "the answer lists no soil property"));
			}
			return s;
		}
	}

	public static IReadOnlyList<QuakeEvent> ParseQuakes(string json)
	{
		const string who = "USGS earthquake catalogue";
		using (JsonDocument d = Parse(who, json))
		{
			if (!d.RootElement.TryGetProperty("features", out JsonElement f) || f.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(EnvMessages.BadData(who, "no list of events in the answer"));
			}
			List<QuakeEvent> list = new List<QuakeEvent>();
			foreach (JsonElement ev in f.EnumerateArray())
			{
				if (!ev.TryGetProperty("properties", out JsonElement pr) || !ev.TryGetProperty("geometry", out JsonElement g) || !g.TryGetProperty("coordinates", out JsonElement c))
				{
					continue;
				}
				string type = Str(pr, "type");
				if (type.Length > 0 && type != "earthquake")
				{
					continue;
				}
				double mag = Num(pr, "mag");
				double ms = Num(pr, "time");
				double lon = At(c, 0);
				double lat = At(c, 1);
				if (double.IsNaN(mag) || double.IsNaN(ms) || !EnvPlace.IsValid(lat, lon))
				{
					continue;
				}
				list.Add(new QuakeEvent
				{
					Magnitude = mag,
					TimeUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(ms),
					Latitude = lat,
					Longitude = lon,
					DepthKm = At(c, 2),
					Place = Str(pr, "place")
				});
			}
			return list;
		}
	}
}
