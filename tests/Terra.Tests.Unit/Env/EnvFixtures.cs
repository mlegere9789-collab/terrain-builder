using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Core;
using Terra.Env;

namespace Terra.Tests.Env;

// FIXTURES. Everything below is authored for these tests and is NOT recorded service output. The answers follow the
// documented public shape of each service (Open-Meteo forecast and archive, ISRIC SoilGrids REST, USGS FDSN event
// service, OpenStreetMap Nominatim jsonv2). The numbers are synthetic: smooth seasonal curves with known analytic
// means, so that the tests can compare the module's results with ground truth. See docs/PROVENANCE.md, section Terra.Env.

/// <summary>A place of the test matrix with a synthetic climate whose class is known by construction.</summary>
internal sealed class FixturePlace
{
	public string Name, Country, Zone, ExpectedKoppen;
	public double Lat, Lon, ElevationM, MeanT, AmpT, Diurnal, AnnualRain, RainSeason, WindMs, SandPct, SiltPct, ClayPct, Ph, Soc;
	public int RainPeakMonth0, WindFromDeg;

	public bool South => Lat < 0;

	/// <summary>Daily mean temperature: a cosine with its minimum on 15 January (north) or 15 July (south).</summary>
	public double Tmean(DateTime d)
	{
		double phase = South ? 15.0 + 182.625 : 15.0;
		return MeanT - AmpT * Math.Cos(2.0 * Math.PI * (d.DayOfYear - phase) / 365.25);
	}

	public double Rain(DateTime d)
	{
		if (d.DayOfYear % 2 != 0)
		{
			return 0.0;
		}
		double peak = RainPeakMonth0 * 30.4375 + 15.0;
		return 2.0 * AnnualRain / 365.25 * (1.0 + RainSeason * Math.Cos(2.0 * Math.PI * (d.DayOfYear - peak) / 365.25));
	}

	public double Wind(DateTime d)
	{
		return WindMs * (1.0 + 0.3 * Math.Sin(2.0 * Math.PI * d.DayOfYear / 365.25));
	}

	public double Dir(DateTime d)
	{
		return (WindFromDeg + 30 * ((d.DayOfYear % 3) - 1) + 360) % 360;
	}

	public double Radiation(DateTime d)
	{
		double phase = South ? 15.0 + 182.625 : 15.0;
		return 14.0 - 9.0 * Math.Cos(2.0 * Math.PI * (d.DayOfYear - phase) / 365.25) * Math.Cos(Lat * Math.PI / 180.0 * 0.0) * (Math.Abs(Lat) > 3 ? 1.0 : 0.1);
	}
}

internal static class Fx
{
	public static readonly DateTime Now = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

	// name, country, zone, lat, lon, elev, meanT, amp, diurnal, rain, season, peakMonth, wind, from, sand, silt, clay, ph, soc, expected Koppen
	private static FixturePlace P(string n, string c, string z, double lat, double lon, double elev, double mt, double amp, double di, double rain, double k, int peak, double wind, int from, double sand, double silt, double clay, double ph, double soc, string kop)
	{
		return new FixturePlace { Name = n, Country = c, Zone = z, Lat = lat, Lon = lon, ElevationM = elev, MeanT = mt, AmpT = amp, Diurnal = di, AnnualRain = rain, RainSeason = k, RainPeakMonth0 = peak, WindMs = wind, WindFromDeg = from, SandPct = sand, SiltPct = silt, ClayPct = clay, Ph = ph, Soc = soc, ExpectedKoppen = kop };
	}

	public static readonly FixturePlace[] Places =
	{
		P("Utrecht", "NL", "Europe/Amsterdam", 52.09, 5.12, 5, 10.5, 7.5, 8, 800, 0.15, 11, 5.5, 225, 30, 50, 20, 6.4, 38, "Cfb"),
		P("Valparaiso", "CL", "America/Santiago", -33.04, -71.62, 40, 14.5, 4.0, 9, 450, 0.9, 6, 6.0, 200, 55, 30, 15, 6.8, 21, "Csb"),
		P("Nairobi", "KE", "Africa/Nairobi", -1.29, 36.82, 1661, 18.5, 1.2, 10, 900, 0.3, 3, 4.0, 90, 25, 20, 55, 5.9, 26, "Cfb"),
		P("Kyoto", "JP", "Asia/Tokyo", 35.01, 135.77, 50, 16.0, 11.0, 8, 1600, 0.3, 5, 3.5, 340, 35, 45, 20, 5.6, 33, "Cfa"),
		P("Bern", "CH", "Europe/Zurich", 46.95, 7.45, 540, 8.5, 10.0, 8, 1000, 0.2, 6, 4.0, 240, 40, 40, 20, 6.1, 45, "Dfb"),
		P("Austin", "US", "America/Chicago", 30.27, -97.74, 150, 20.5, 10.0, 12, 850, 0.25, 4, 5.0, 170, 30, 30, 40, 7.6, 17, "Cfa"),
		P("Tromso", "NO", "Europe/Oslo", 69.65, 18.96, 10, 3.0, 9.0, 6, 1000, 0.2, 9, 6.5, 200, 60, 30, 10, 5.4, 55, "Dfc"),
		P("Singapore", "SG", "Asia/Singapore", 1.35, 103.82, 15, 27.0, 0.8, 7, 2300, 0.1, 11, 3.0, 45, 20, 20, 60, 5.2, 18, "Af"),
		P("Ulaanbaatar", "MN", "Asia/Ulaanbaatar", 47.92, 106.92, 1350, -0.5, 18.0, 14, 250, 0.8, 6, 5.0, 315, 55, 35, 10, 6.9, 28, "BSk"),
		P("Cairo", "EG", "Africa/Cairo", 30.04, 31.24, 20, 22.0, 8.0, 14, 25, 0.5, 0, 4.5, 330, 45, 25, 30, 7.9, 8, "BWh"),
		P("Reykjavik", "IS", "Atlantic/Reykjavik", 64.15, -21.94, 20, 4.5, 5.0, 5, 800, 0.1, 9, 7.0, 90, 50, 40, 10, 6.2, 62, "ET"),
		P("Perth", "AU", "Australia/Perth", -31.95, 115.86, 20, 18.5, 5.5, 10, 730, 0.9, 6, 4.5, 120, 80, 12, 8, 6.3, 9, "Csa"),
		P("Auckland", "NZ", "Pacific/Auckland", -36.85, 174.76, 25, 15.5, 4.5, 8, 1250, 0.2, 6, 5.0, 230, 30, 40, 30, 5.8, 41, "Cfb"),
		P("Suva", "FJ", "Pacific/Fiji", -17.7, 178.0, 6, 25.0, 2.5, 7, 3000, 0.5, 2, 4.0, 110, 30, 30, 40, 5.5, 29, "Af"),
		P("Taveuni", "FJ", "Pacific/Fiji", -17.7, -179.9, 10, 25.0, 2.5, 7, 3000, 0.5, 2, 4.0, 110, 30, 30, 40, 5.5, 29, "Af"),
	};

	public static FixturePlace Find(string name)
	{
		return Places.First((FixturePlace p) => p.Name == name);
	}

	public static string F(double v, string f = "0.###")
	{
		return v.ToString(f, CultureInfo.InvariantCulture);
	}

	/// <summary>The archive answer for a place and a range of years, in the documented shape of the Open-Meteo archive API.</summary>
	public static string ArchiveJson(FixturePlace p, int firstYear, int lastYear, Func<DateTime, int, bool> missing = null)
	{
		List<DateTime> days = new List<DateTime>();
		for (DateTime d = new DateTime(firstYear, 1, 1); d <= new DateTime(lastYear, 12, 31); d = d.AddDays(1))
		{
			days.Add(d);
		}
		StringBuilder sb = new StringBuilder();
		sb.Append("{\"latitude\":").Append(F(p.Lat)).Append(",\"longitude\":").Append(F(p.Lon)).Append(",\"generationtime_ms\":1.5,\"utc_offset_seconds\":0,\"timezone\":\"").Append(p.Zone).Append("\",\"timezone_abbreviation\":\"X\",\"elevation\":").Append(F(p.ElevationM)).Append(",");
		sb.Append("\"daily_units\":{\"time\":\"iso8601\",\"temperature_2m_max\":\"°C\",\"temperature_2m_min\":\"°C\",\"precipitation_sum\":\"mm\",\"wind_speed_10m_max\":\"m/s\",\"wind_gusts_10m_max\":\"m/s\",\"wind_direction_10m_dominant\":\"°\",\"shortwave_radiation_sum\":\"MJ/m²\"},\"daily\":{\"time\":[");
		sb.Append(string.Join(",", days.Select((DateTime d) => "\"" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"")));
		sb.Append("]");
		Action<string, Func<DateTime, double>, int> series = (string name, Func<DateTime, double> f, int salt) =>
		{
			sb.Append(",\"").Append(name).Append("\":[");
			sb.Append(string.Join(",", days.Select((DateTime d, int i) => missing != null && missing(d, salt) ? "null" : F(Math.Round(f(d), 2)))));
			sb.Append("]");
		};
		series("temperature_2m_max", (DateTime d) => p.Tmean(d) + p.Diurnal / 2.0, 1);
		series("temperature_2m_min", (DateTime d) => p.Tmean(d) - p.Diurnal / 2.0, 2);
		series("precipitation_sum", (DateTime d) => p.Rain(d), 3);
		series("wind_speed_10m_max", (DateTime d) => p.Wind(d), 4);
		series("wind_gusts_10m_max", (DateTime d) => p.Wind(d) * 1.6, 5);
		series("wind_direction_10m_dominant", (DateTime d) => p.Dir(d), 6);
		series("shortwave_radiation_sum", (DateTime d) => p.Radiation(d), 7);
		sb.Append("}}");
		return sb.ToString();
	}

	public static string ForecastJson(FixturePlace p, int days = 7)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("{\"latitude\":").Append(F(p.Lat)).Append(",\"longitude\":").Append(F(p.Lon)).Append(",\"generationtime_ms\":0.4,\"utc_offset_seconds\":3600,\"timezone\":\"").Append(p.Zone).Append("\",\"timezone_abbreviation\":\"X\",\"elevation\":").Append(F(p.ElevationM)).Append(",");
		sb.Append("\"current_units\":{\"time\":\"iso8601\",\"interval\":\"seconds\",\"temperature_2m\":\"°C\"},\"current\":{\"time\":\"2026-12-20T11:00\",\"interval\":900,\"temperature_2m\":").Append(F(p.Tmean(Now))).Append(",\"relative_humidity_2m\":71,\"apparent_temperature\":").Append(F(p.Tmean(Now) - 2)).Append(",\"precipitation\":0.2,\"weather_code\":3,\"cloud_cover\":88,\"surface_pressure\":1011.4,\"wind_speed_10m\":4.2,\"wind_direction_10m\":250,\"wind_gusts_10m\":9.1},");
		sb.Append("\"daily_units\":{\"time\":\"iso8601\"},\"daily\":{\"time\":[");
		List<DateTime> ds = Enumerable.Range(0, days).Select((int i) => Now.Date.AddDays(i)).ToList();
		sb.Append(string.Join(",", ds.Select((DateTime d) => "\"" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"")));
		sb.Append("],\"weather_code\":[").Append(string.Join(",", ds.Select((DateTime d, int i) => (i % 2 == 0 ? 61 : 3).ToString(CultureInfo.InvariantCulture)))).Append("]");
		sb.Append(",\"temperature_2m_max\":[").Append(string.Join(",", ds.Select((DateTime d) => F(p.Tmean(d) + 3)))).Append("]");
		sb.Append(",\"temperature_2m_min\":[").Append(string.Join(",", ds.Select((DateTime d) => F(p.Tmean(d) - 3)))).Append("]");
		sb.Append(",\"precipitation_sum\":[").Append(string.Join(",", ds.Select((DateTime d, int i) => F(i * 0.5)))).Append("]");
		sb.Append(",\"precipitation_probability_max\":[").Append(string.Join(",", ds.Select((DateTime d, int i) => (10 * i).ToString(CultureInfo.InvariantCulture)))).Append("]");
		sb.Append(",\"wind_speed_10m_max\":[").Append(string.Join(",", ds.Select((DateTime d) => "6.5"))).Append("]");
		sb.Append(",\"wind_gusts_10m_max\":[").Append(string.Join(",", ds.Select((DateTime d) => "12.1"))).Append("]");
		sb.Append(",\"uv_index_max\":[").Append(string.Join(",", ds.Select((DateTime d) => "1.5"))).Append("]");
		sb.Append(",\"sunrise\":[").Append(string.Join(",", ds.Select((DateTime d) => "\"" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T07:50\""))).Append("]");
		sb.Append(",\"sunset\":[").Append(string.Join(",", ds.Select((DateTime d) => "\"" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T16:40\""))).Append("]");
		sb.Append("}}");
		return sb.ToString();
	}

	public static string ElevationJson(FixturePlace p)
	{
		return "{\"elevation\":[" + F(p.ElevationM) + "]}";
	}

	private static string Layer(string name, string mappedUnit, string targetUnit, int factor, double top5, double mid, double deep)
	{
		Func<string, int, int, double, string> depth = (string label, int a, int b, double v) => "{\"range\":{\"top_depth\":" + a + ",\"bottom_depth\":" + b + ",\"unit_depth\":\"cm\"},\"label\":\"" + label + "\",\"values\":{\"mean\":" + (double.IsNaN(v) ? "null" : F(Math.Round(v * factor))) + "}}";
		return "{\"name\":\"" + name + "\",\"unit_measure\":{\"d_factor\":" + factor + ",\"mapped_units\":\"" + mappedUnit + "\",\"target_units\":\"" + targetUnit + "\",\"uncertainty_unit\":\"\"},\"depths\":[" + depth("0-5cm", 0, 5, top5) + "," + depth("5-15cm", 5, 15, mid) + "," + depth("15-30cm", 15, 30, deep) + "]}";
	}

	public static string SoilJson(FixturePlace p, bool empty = false)
	{
		double n = empty ? double.NaN : 1.0;
		StringBuilder sb = new StringBuilder("{\"type\":\"Feature\",\"geometry\":{\"type\":\"Point\",\"coordinates\":[" + F(p.Lon) + "," + F(p.Lat) + "]},\"properties\":{\"layers\":[");
		sb.Append(Layer("clay", "g/kg", "%", 10, p.ClayPct * n, p.ClayPct * n, p.ClayPct * n)).Append(",");
		sb.Append(Layer("sand", "g/kg", "%", 10, p.SandPct * n, p.SandPct * n, p.SandPct * n)).Append(",");
		sb.Append(Layer("silt", "g/kg", "%", 10, p.SiltPct * n, p.SiltPct * n, p.SiltPct * n)).Append(",");
		sb.Append(Layer("phh2o", "pH*10", "pH", 10, p.Ph * n, p.Ph * n, p.Ph * n)).Append(",");
		sb.Append(Layer("soc", "dg/kg", "g/kg", 10, p.Soc / 10.0 * n, p.Soc / 10.0 * n, p.Soc / 10.0 * n)).Append(",");
		sb.Append(Layer("bdod", "cg/cm³", "kg/dm³", 100, 1.3 * n, 1.35 * n, 1.4 * n)).Append(",");
		sb.Append(Layer("cec", "mmol(c)/kg", "cmol(c)/kg", 10, 20 * n, 18 * n, 16 * n)).Append(",");
		sb.Append(Layer("nitrogen", "cg/kg", "g/kg", 100, 2.0 * n, 1.5 * n, 1.0 * n));
		sb.Append("]}}");
		return sb.ToString();
	}

	/// <summary>Earthquakes around a place: <paramref name="count"/> events at growing distances, the strongest of magnitude <paramref name="maxMag"/>.</summary>
	public static string QuakeJson(FixturePlace p, int count, double maxMag, bool addNonQuake = false)
	{
		StringBuilder sb = new StringBuilder("{\"type\":\"FeatureCollection\",\"metadata\":{\"generated\":1766200000000,\"title\":\"USGS Earthquakes\",\"status\":200,\"api\":\"1.14.1\",\"count\":" + count + "},\"features\":[");
		List<string> items = new List<string>();
		for (int i = 0; i < count; i++)
		{
			double mag = i == 0 ? maxMag : Math.Max(4.5, maxMag - 0.1 * i);
			double dist = 10.0 + i * 2.0;
			double dlat = dist / 111.32;
			long ms = 1500000000000L + i * 86400000L;
			items.Add("{\"type\":\"Feature\",\"properties\":{\"mag\":" + F(mag, "0.0") + ",\"place\":\"" + (10 + i) + " km N of fixture\",\"time\":" + ms + ",\"type\":\"earthquake\",\"title\":\"M " + F(mag, "0.0") + "\"},\"geometry\":{\"type\":\"Point\",\"coordinates\":[" + F(p.Lon) + "," + F(p.Lat + dlat, "0.#####") + ",10.0]},\"id\":\"fx" + i + "\"}");
		}
		if (addNonQuake)
		{
			items.Add("{\"type\":\"Feature\",\"properties\":{\"mag\":5.2,\"place\":\"quarry\",\"time\":1500000000000,\"type\":\"quarry blast\"},\"geometry\":{\"type\":\"Point\",\"coordinates\":[" + F(p.Lon) + "," + F(p.Lat + 0.05, "0.#####") + ",0.0]},\"id\":\"fxq\"}");
		}
		sb.Append(string.Join(",", items)).Append("]}");
		return sb.ToString();
	}

	public static string NominatimJson(string name, double lat, double lon)
	{
		return "[{\"place_id\":1,\"licence\":\"Data © OpenStreetMap contributors, ODbL 1.0. http://osm.org/copyright\",\"osm_type\":\"relation\",\"osm_id\":1,\"lat\":\"" + F(lat, "0.#######") + "\",\"lon\":\"" + F(lon, "0.#######") + "\",\"category\":\"boundary\",\"type\":\"administrative\",\"place_rank\":16,\"importance\":0.6,\"addresstype\":\"city\",\"name\":\"" + name + "\",\"display_name\":\"" + name + ", Fixtureland\",\"boundingbox\":[\"" + F(lat - 0.1) + "\",\"" + F(lat + 0.1) + "\",\"" + F(lon - 0.1) + "\",\"" + F(lon + 0.1) + "\"]}]";
	}
}

/// <summary>A network that answers from the fixtures and records every request. No real network is ever used.</summary>
internal sealed class FixtureTransport : IEnvTransport
{
	public readonly List<string> Calls = new List<string>();

	public readonly HashSet<string> Failing = new HashSet<string>();

	public readonly Dictionary<string, int> FailingStatus = new Dictionary<string, int>();

	public readonly Dictionary<string, string> Override = new Dictionary<string, string>();

	public int QuakeCount = 7;

	public double QuakeMax = 6.3;

	public Func<string, EnvHttpResponse> Custom;

	public int CallsTo(string hostPart)
	{
		return Calls.Count((string u) => u.Contains(hostPart));
	}

	private static double Q(Uri u, string name)
	{
		string q = u.Query.TrimStart('?');
		foreach (string part in q.Split('&'))
		{
			string[] kv = part.Split('=');
			if (kv.Length == 2 && kv[0] == name)
			{
				return double.Parse(kv[1], CultureInfo.InvariantCulture);
			}
		}
		throw new InvalidOperationException("no " + name + " in " + u);
	}

	private static FixturePlace Near(double lat, double lon)
	{
		return Fx.Places.OrderBy((FixturePlace p) => Math.Abs(p.Lat - lat) + Math.Abs(Terra.Sun.Observer.WrapLongitude(p.Lon - lon))).First();
	}

	public EnvHttpResponse Get(Uri url, string userAgent, int timeoutSeconds, long maxBytes, CancellationToken ct)
	{
		string s = url.AbsoluteUri;
		Calls.Add(s);
		if (Custom != null)
		{
			EnvHttpResponse c = Custom(s);
			if (c != null)
			{
				return c;
			}
		}
		foreach (string key in Failing)
		{
			if (s.Contains(key))
			{
				throw new EnvTransportException("connection failed (fixture)");
			}
		}
		foreach (KeyValuePair<string, int> kv in FailingStatus)
		{
			if (s.Contains(kv.Key))
			{
				return new EnvHttpResponse { Status = kv.Value, Body = "{\"error\":true,\"reason\":\"fixture says no\"}" };
			}
		}
		foreach (KeyValuePair<string, string> kv in Override)
		{
			if (s.Contains(kv.Key))
			{
				return new EnvHttpResponse { Status = 200, Body = kv.Value };
			}
		}
		string body;
		if (url.Host == "api.open-meteo.com" && url.AbsolutePath == "/v1/forecast")
		{
			body = Fx.ForecastJson(Near(Q(url, "latitude"), Q(url, "longitude")));
		}
		else if (url.Host == "api.open-meteo.com" && url.AbsolutePath == "/v1/elevation")
		{
			body = Fx.ElevationJson(Near(Q(url, "latitude"), Q(url, "longitude")));
		}
		else if (url.Host == "archive-api.open-meteo.com")
		{
			string sd = url.Query.Split('&').First((string x) => x.StartsWith("start_date=", StringComparison.Ordinal)).Substring(11);
			string ed = url.Query.Split('&').First((string x) => x.StartsWith("end_date=", StringComparison.Ordinal)).Substring(9);
			body = Fx.ArchiveJson(Near(Q(url, "latitude"), Q(url, "longitude")), int.Parse(sd.Substring(0, 4), CultureInfo.InvariantCulture), int.Parse(ed.Substring(0, 4), CultureInfo.InvariantCulture));
		}
		else if (url.Host == "rest.isric.org")
		{
			body = Fx.SoilJson(Near(Q(url, "lat"), Q(url, "lon")));
		}
		else if (url.Host == "earthquake.usgs.gov")
		{
			body = Fx.QuakeJson(Near(Q(url, "latitude"), Q(url, "longitude")), QuakeCount, QuakeMax);
		}
		else if (url.Host == "nominatim.openstreetmap.org")
		{
			body = Fx.NominatimJson("Fixtureville", -12.5, 34.5);
		}
		else
		{
			return new EnvHttpResponse { Status = 404, Body = "{}" };
		}
		return new EnvHttpResponse { Status = 200, Body = body };
	}
}

/// <summary>A transport that must never be reached: any call fails the test.</summary>
internal sealed class ForbiddenTransport : IEnvTransport
{
	public int Calls;

	public EnvHttpResponse Get(Uri url, string userAgent, int timeoutSeconds, long maxBytes, CancellationToken ct)
	{
		Calls++;
		throw new InvalidOperationException("the network was used although it must not be: " + url);
	}
}

internal sealed class TempDir : IDisposable
{
	public string Path { get; }

	public TempDir()
	{
		Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "terra-env-test-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path);
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(Path, true);
		}
		catch (IOException)
		{
		}
	}
}

internal static class Run
{
	/// <summary>A request for a place of the matrix, all topics, consent given, fixed clock, no waiting.</summary>
	public static EnvRunRequest Request(FixturePlace p, IEnvTransport t, TempDir dir, Action<EnvOptions> tweak = null)
	{
		EnvOptions o = new EnvOptions { OnlineConsent = true, PlaceMode = EnvPlaceMode.Manual, Latitude = p.Lat, Longitude = p.Lon, CacheFolder = System.IO.Path.Combine(dir.Path, "cache") };
		tweak?.Invoke(o);
		return new EnvRunRequest { Options = o, Transport = t, UtcNow = () => Fx.Now, Sleep = (int ms) => { }, Site = new EnvSiteInputs { DocumentName = p.Name } };
	}
}
