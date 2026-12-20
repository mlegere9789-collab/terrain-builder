using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Env;

public enum HazardLevel
{
	None,
	Low,
	Moderate,
	High,
}

/// <summary>One hazard of the site with the figures its level is based on. The text is built from the id and the facts (string catalog keys <c>env.hazard.&lt;id&gt;</c>).</summary>
public sealed class HazardItem
{
	/// <summary>seismic, heat, cold, rain, wind, drought or lowland.</summary>
	public string Id { get; set; } = "";

	/// <summary>False when the data the hazard needs was not loaded (the report then says "not assessed").</summary>
	public bool Assessed { get; set; }

	public HazardLevel Level { get; set; }

	/// <summary>The figures of the basis, formatted with the invariant culture, in the order the catalog text expects.</summary>
	public List<string> Facts { get; set; } = new List<string>();

	/// <summary>The provider id of the data, or "derived" for what is worked out from other data.</summary>
	public string Basis { get; set; } = "";
}

/// <summary>The earthquakes of the catalogue near the site, summarised.</summary>
public sealed class SeismicSummary
{
	public double RadiusKm { get; set; }

	public double MinMagnitude { get; set; }

	public int Years { get; set; }

	public int Count { get; set; }

	public bool Truncated { get; set; }

	public double MaxMagnitude { get; set; } = double.NaN;

	public QuakeEvent Strongest { get; set; }

	public QuakeEvent Nearest { get; set; }

	public int Count6 { get; set; }

	public int Count7 { get; set; }
}

public static class HazardAnalysis
{
	/// <summary>The distance in kilometres between two places on the sphere of mean Earth radius.</summary>
	public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
	{
		double r = Math.PI / 180.0;
		double dLat = (lat2 - lat1) * r;
		double dLon = (lon2 - lon1) * r;
		double a = Math.Sin(dLat / 2.0) * Math.Sin(dLat / 2.0) + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2.0) * Math.Sin(dLon / 2.0);
		return 6371.0088 * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
	}

	/// <summary>Keeps the events within the radius and above the magnitude (the provider already did; this makes the rule independent of it), measures their distance and summarises them.</summary>
	public static SeismicSummary Seismic(EnvPlace place, IReadOnlyList<QuakeEvent> events, double radiusKm, double minMagnitude, int years, bool truncated)
	{
		SeismicSummary s = new SeismicSummary { RadiusKm = radiusKm, MinMagnitude = minMagnitude, Years = years, Truncated = truncated };
		List<QuakeEvent> kept = new List<QuakeEvent>();
		foreach (QuakeEvent q in events)
		{
			q.DistanceKm = DistanceKm(place.Latitude, place.Longitude, q.Latitude, q.Longitude);
			if (q.DistanceKm <= radiusKm + 1e-9 && q.Magnitude >= minMagnitude - 1e-9)
			{
				kept.Add(q);
			}
		}
		s.Count = kept.Count;
		s.Count6 = kept.Count((QuakeEvent q) => q.Magnitude >= 6.0);
		s.Count7 = kept.Count((QuakeEvent q) => q.Magnitude >= 7.0);
		if (kept.Count > 0)
		{
			s.Strongest = kept.OrderByDescending((QuakeEvent q) => q.Magnitude).ThenBy((QuakeEvent q) => q.DistanceKm).ThenBy((QuakeEvent q) => q.TimeUtc).First();
			s.Nearest = kept.OrderBy((QuakeEvent q) => q.DistanceKm).ThenByDescending((QuakeEvent q) => q.Magnitude).ThenBy((QuakeEvent q) => q.TimeUtc).First();
			s.MaxMagnitude = s.Strongest.Magnitude;
		}
		return s;
	}

	private static string F(double v, string fmt = "0.#")
	{
		return v.ToString(fmt, CultureInfo.InvariantCulture);
	}

	/// <summary>The level of the earthquake hazard from the catalogue: High from magnitude 7 or 100 events, Moderate from magnitude 6 or 20 events, Low for any event, None for none.</summary>
	public static HazardLevel SeismicLevel(SeismicSummary s)
	{
		if (s.Count == 0)
		{
			return HazardLevel.None;
		}
		if (s.MaxMagnitude >= 7.0 || s.Count >= 100)
		{
			return HazardLevel.High;
		}
		if (s.MaxMagnitude >= 6.0 || s.Count >= 20)
		{
			return HazardLevel.Moderate;
		}
		return HazardLevel.Low;
	}

	public static HazardLevel HeatLevel(double daysAbove35PerYear)
	{
		if (double.IsNaN(daysAbove35PerYear))
		{
			return HazardLevel.None;
		}
		return daysAbove35PerYear >= 30.0 ? HazardLevel.High : (daysAbove35PerYear >= 10.0 ? HazardLevel.Moderate : (daysAbove35PerYear >= 1.0 ? HazardLevel.Low : HazardLevel.None));
	}

	/// <summary>None below one frost day a year; Low when the yearly low stays above -10; Moderate to -25; High below.</summary>
	public static HazardLevel ColdLevel(double frostDaysPerYear, double annualMinMeanC)
	{
		if (double.IsNaN(frostDaysPerYear) || frostDaysPerYear < 1.0)
		{
			return HazardLevel.None;
		}
		if (annualMinMeanC <= -25.0)
		{
			return HazardLevel.High;
		}
		if (annualMinMeanC <= -10.0)
		{
			return HazardLevel.Moderate;
		}
		return HazardLevel.Low;
	}

	public static HazardLevel RainLevel(double maxDailyMm)
	{
		if (double.IsNaN(maxDailyMm))
		{
			return HazardLevel.None;
		}
		return maxDailyMm >= 150.0 ? HazardLevel.High : (maxDailyMm >= 75.0 ? HazardLevel.Moderate : (maxDailyMm >= 40.0 ? HazardLevel.Low : HazardLevel.None));
	}

	/// <summary>By the strongest gust of the record: gale force (17.2 m/s) Low, storm force (24.5 m/s) Moderate, hurricane force (32.7 m/s) High.</summary>
	public static HazardLevel WindLevel(double maxGustMs)
	{
		if (double.IsNaN(maxGustMs))
		{
			return HazardLevel.None;
		}
		return maxGustMs >= 32.7 ? HazardLevel.High : (maxGustMs >= 24.5 ? HazardLevel.Moderate : (maxGustMs >= 17.2 ? HazardLevel.Low : HazardLevel.None));
	}

	/// <summary>By the number of months whose average rain is under 30 mm: 3 Low, 5 Moderate, 8 High.</summary>
	public static HazardLevel DroughtLevel(int dryMonths)
	{
		return dryMonths >= 8 ? HazardLevel.High : (dryMonths >= 5 ? HazardLevel.Moderate : (dryMonths >= 3 ? HazardLevel.Low : HazardLevel.None));
	}

	/// <summary>A site 5 m or less above sea level is worth checking for floods and sea level (Moderate), up to 10 m Low. The height alone never shows a flood risk, so the level never exceeds Moderate.</summary>
	public static HazardLevel LowlandLevel(double elevationM)
	{
		if (double.IsNaN(elevationM))
		{
			return HazardLevel.None;
		}
		return elevationM <= 5.0 ? HazardLevel.Moderate : (elevationM <= 10.0 ? HazardLevel.Low : HazardLevel.None);
	}

	/// <summary>Builds the hazard list from the data that was loaded. A hazard whose data is missing is listed as not assessed.</summary>
	public static List<HazardItem> Assess(SeismicSummary seismic, ClimateNormals climate, double elevationM)
	{
		List<HazardItem> list = new List<HazardItem>();
		HazardItem quake = new HazardItem { Id = "seismic", Basis = "usgs-earthquakes" };
		if (seismic != null)
		{
			quake.Assessed = true;
			quake.Level = SeismicLevel(seismic);
			quake.Facts.Add(seismic.Count.ToString(CultureInfo.InvariantCulture));
			quake.Facts.Add(F(seismic.MinMagnitude));
			quake.Facts.Add(F(seismic.RadiusKm, "0"));
			quake.Facts.Add(seismic.Years.ToString(CultureInfo.InvariantCulture));
			quake.Facts.Add(seismic.Strongest != null ? F(seismic.Strongest.Magnitude) : "");
			quake.Facts.Add(seismic.Nearest != null ? F(seismic.Nearest.DistanceKm, "0") : "");
		}
		list.Add(quake);
		bool haveT = climate != null && !double.IsNaN(climate.HotDays35);
		HazardItem heat = new HazardItem { Id = "heat", Basis = "open-meteo-archive", Assessed = haveT };
		if (haveT)
		{
			heat.Level = HeatLevel(climate.HotDays35);
			heat.Facts.Add(F(climate.HotDays35));
			heat.Facts.Add(climate.Hottest.Has ? F(climate.Hottest.Value) : "");
			heat.Facts.Add(climate.Hottest.Date);
		}
		list.Add(heat);
		HazardItem cold = new HazardItem { Id = "cold", Basis = "open-meteo-archive", Assessed = haveT };
		if (haveT)
		{
			cold.Level = ColdLevel(climate.FrostDays, climate.AnnualMinMeanC);
			cold.Facts.Add(F(climate.FrostDays));
			cold.Facts.Add(F(climate.AnnualMinMeanC));
			cold.Facts.Add(climate.Coldest.Has ? F(climate.Coldest.Value) : "");
			cold.Facts.Add(climate.Coldest.Date);
		}
		list.Add(cold);
		bool haveP = climate != null && climate.Wettest.Has;
		HazardItem rain = new HazardItem { Id = "rain", Basis = "open-meteo-archive", Assessed = haveP };
		if (haveP)
		{
			rain.Level = RainLevel(climate.Wettest.Value);
			rain.Facts.Add(F(climate.Wettest.Value));
			rain.Facts.Add(climate.Wettest.Date);
			rain.Facts.Add(F(climate.HeavyRainDays20));
		}
		list.Add(rain);
		bool haveW = climate != null && climate.Gustiest.Has;
		HazardItem wind = new HazardItem { Id = "wind", Basis = "open-meteo-archive", Assessed = haveW };
		if (haveW)
		{
			wind.Level = WindLevel(climate.Gustiest.Value);
			wind.Facts.Add(F(climate.Gustiest.Value));
			wind.Facts.Add(climate.Gustiest.Date);
		}
		list.Add(wind);
		bool haveM = climate != null && climate.PrecipMm.All((double v) => !double.IsNaN(v));
		HazardItem drought = new HazardItem { Id = "drought", Basis = "open-meteo-archive", Assessed = haveM };
		if (haveM)
		{
			int dry = climate.PrecipMm.Count((double v) => v < 30.0);
			drought.Level = DroughtLevel(dry);
			drought.Facts.Add(dry.ToString(CultureInfo.InvariantCulture));
			drought.Facts.Add(F(climate.PrecipAnnualMm, "0"));
		}
		list.Add(drought);
		HazardItem low = new HazardItem { Id = "lowland", Basis = "derived", Assessed = !double.IsNaN(elevationM) };
		if (low.Assessed)
		{
			low.Level = LowlandLevel(elevationM);
			low.Facts.Add(F(elevationM, "0"));
		}
		list.Add(low);
		return list;
	}
}
