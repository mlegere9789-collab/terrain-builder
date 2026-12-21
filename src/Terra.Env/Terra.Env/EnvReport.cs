using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Flora;

namespace Terra.Env;

/// <summary>Builds the site report (sections, tables, charts) from the site data, in a chosen language and unit system. Pure: no clock, no network, no files; the same data gives the same bytes.</summary>
public static class EnvReport
{
	public const string Version = "1.0";

	private static string Loc(string s, EnvFormat f)
	{
		return f.French ? s.Replace('.', ',') : s;
	}

	/// <summary>The Koppen zone as words, built from the three letters of its code ("Cfb": temperate, no dry season, warm summer).</summary>
	public static string KoppenName(string zone, EnvFormat f)
	{
		if (string.IsNullOrEmpty(zone))
		{
			return "";
		}
		List<string> parts = new List<string>();
		for (int i = 0; i < zone.Length && i < 3; i++)
		{
			parts.Add(f.T("env.k" + (i + 1).ToString(CultureInfo.InvariantCulture) + "." + zone[i]));
		}
		return string.Join(", ", parts);
	}

	public static string Level(HazardLevel l, bool assessed, EnvFormat f)
	{
		return assessed ? f.T("env.level." + l) : f.T("env.level.NA");
	}

	private static string SourceText(EnvPlaceSource s, EnvFormat f)
	{
		return f.T("env.place.src." + s);
	}

	private static string Season(double latitude, int month, EnvFormat f)
	{
		bool north = latitude >= 0.0;
		int m = north ? month : ((month + 5) % 12) + 1;
		string id = (m == 12 || m <= 2) ? "winter" : (m <= 5 ? "spring" : (m <= 8 ? "summer" : "autumn"));
		return f.T("env.season." + id);
	}

	private static RepPara Para(string text, ParaKind kind = ParaKind.Normal)
	{
		return new RepPara { Text = text, Kind = kind };
	}

	private static string StatusText(TopicStatus t, EnvFormat f)
	{
		switch (t.State)
		{
		case TopicState.Loaded:
			return f.F("env.status.loaded", t.RetrievedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
		case TopicState.SavedCopy:
			return f.F("env.status.saved", t.RetrievedUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		case TopicState.StaleCopy:
			return f.F("env.status.stale", t.RetrievedUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		case TopicState.Unavailable:
			return f.T("env.status.unavailable");
		case TopicState.Computed:
			return f.T("env.status.computed");
		default:
			return f.T("env.status.notasked");
		}
	}

	private static RepPara Missing(SiteData d, string id, EnvFormat f)
	{
		TopicStatus t = d.Topic(id);
		if (t == null || t.State == TopicState.NotRequested)
		{
			return Para(f.T("env.missing.notasked"), ParaKind.Note);
		}
		return Para(f.T("env.missing.failed") + (t.Problem != null ? " " + EnvMessages.Format(t.Problem, f.French) : ""), ParaKind.Warn);
	}

	public static RepDoc Build(SiteData d, bool french)
	{
		EnvFormat f = new EnvFormat(french, d.Options.Units);
		EnvPlace p = d.Place;
		string placeName = string.IsNullOrWhiteSpace(p.Name) ? f.Latitude(p.Latitude) + ", " + f.Longitude(p.Longitude) : p.Name;
		RepDoc doc = new RepDoc { French = french, Title = f.F("env.rep.title", placeName) };
		string utc = d.GeneratedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		doc.Subtitle = f.F("env.rep.subtitle", utc, d.Clock.LocalNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), d.Clock.OffsetText);
		doc.Sections.Add(Summary(d, f, placeName));
		doc.Sections.Add(PlaceAndTime(d, f));
		doc.Sections.Add(Weather(d, f));
		doc.Sections.Add(Climate(d, f));
		doc.Sections.Add(Soil(d, f));
		doc.Sections.Add(Hazards(d, f));
		doc.Sections.Add(Sources(d, f));
		doc.Sections.Add(Network(d, f));
		doc.Sections.Add(Limits(d, f));
		doc.Credits.AddRange(EnvNetworkStatement.Credits(d.ProvidersUsed));
		doc.Credits.Add(f.T("env.credit.sun"));
		doc.Footer = f.F("env.rep.footer", Version);
		return doc;
	}

	private static RepSection Summary(SiteData d, EnvFormat f, string placeName)
	{
		RepSection s = new RepSection { Id = "summary", Title = f.T("env.sec.summary") };
		RepFacts k = new RepFacts();
		EnvPlace p = d.Place;
		k.Add(f.T("env.k.place"), string.IsNullOrWhiteSpace(p.Name) ? placeName : placeName + " (" + f.Latitude(p.Latitude) + ", " + f.Longitude(p.Longitude) + ")");
		k.Add(f.T("env.k.elevation"), double.IsNaN(d.ElevationM) ? f.T("env.val.unknown") : f.Length(d.ElevationM));
		k.Add(f.T("env.k.zone"), d.Clock.ZoneId + " (" + d.Clock.OffsetText + ")");
		string kz = d.Climate != null && d.Climate.Koppen.Length > 0 ? d.Climate.Koppen + ": " + KoppenName(d.Climate.Koppen, f) : (d.RoughClimateZone.Length > 0 ? f.F("env.val.rough", d.RoughClimateZone, KoppenName(d.RoughClimateZone, f)) : f.T("env.val.roughnone"));
		k.Add(f.T("env.k.koppen"), kz);
		if (d.Climate != null)
		{
			k.Add(f.T("env.k.meantemp"), f.Temp(d.Climate.MeanTempC));
			k.Add(f.T("env.k.rain"), f.Precip(d.Climate.PrecipAnnualMm));
			if (d.Climate.HardinessZone.Length > 0)
			{
				k.Add(f.T("env.k.hardiness"), d.Climate.HardinessZone);
			}
		}
		if (d.Soil != null && !d.Soil.Empty && d.Soil.Texture.Length > 0)
		{
			k.Add(f.T("env.k.soil"), f.T("env.soil.texture." + d.Soil.Texture));
		}
		IEnumerable<HazardItem> assessed = d.Hazards.Where((HazardItem h) => h.Assessed);
		if (assessed.Any())
		{
			HazardLevel top = assessed.Max((HazardItem h) => h.Level);
			string names = string.Join(", ", assessed.Where((HazardItem h) => h.Level == top && top != HazardLevel.None).Select((HazardItem h) => f.T("env.hazard." + h.Id + ".title")));
			k.Add(f.T("env.k.hazards"), top == HazardLevel.None ? f.T("env.val.nohazard") : f.T("env.level." + top) + ": " + names);
		}
		s.Blocks.Add(k);
		foreach (Msg m in d.Messages.Where((Msg x) => x.Severity == Severity.Warn))
		{
			s.Blocks.Add(Para(EnvMessages.Format(m, f.French), ParaKind.Warn));
		}
		foreach (Msg m in d.Messages.Where((Msg x) => x.Code == "I1059"))
		{
			s.Blocks.Add(Para(EnvMessages.Format(m, f.French), ParaKind.Info));
		}
		return s;
	}

	private static RepSection PlaceAndTime(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "place", Title = f.T("env.sec.place") };
		EnvPlace p = d.Place;
		RepFacts k = new RepFacts();
		k.Add(f.T("env.k.coords"), f.Latitude(p.Latitude) + ", " + f.Longitude(p.Longitude));
		k.Add(f.T("env.k.placefrom"), SourceText(p.Source, f) + (string.IsNullOrEmpty(p.Region) ? "" : " (" + p.Region + ")"));
		k.Add(f.T("env.k.hemisphere"), f.T(p.Latitude >= 0 ? "env.hemi.north" : "env.hemi.south") + ", " + f.T(p.Longitude >= 0 ? "env.hemi.east" : "env.hemi.west"));
		k.Add(f.T("env.k.season"), Season(p.Latitude, d.Clock.LocalNow.Month, f));
		k.Add(f.T("env.k.elevation"), double.IsNaN(d.ElevationM) ? f.T("env.val.unknown") : f.Length(d.ElevationM) + " (" + f.T("env.elev.src." + d.ElevationSource.Replace(' ', '-')) + ")");
		k.Add(f.T("env.k.zone"), d.Clock.ZoneId + (d.Clock.Abbreviation.Length > 0 ? " (" + d.Clock.Abbreviation + ")" : "") + ", " + d.Clock.OffsetText + (d.Clock.Dst ? ", " + f.T("env.val.dst") : ""));
		k.Add(f.T("env.k.zonefrom"), f.T("env.zone.src." + d.Clock.Source) + (d.Clock.Source == ZoneSource.NearestPlace ? " (" + f.N(d.Clock.DistanceKm, 0) + " km)" : ""));
		k.Add(f.T("env.k.localtime"), d.Clock.LocalNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
		SiteSun u = d.Sun;
		if (u.TodayState == "polar-day")
		{
			k.Add(f.T("env.k.today"), f.T("env.sun.polarday"));
		}
		else if (u.TodayState == "polar-night")
		{
			k.Add(f.T("env.k.today"), f.T("env.sun.polarnight"));
		}
		else
		{
			k.Add(f.T("env.k.today"), f.F("env.sun.today", u.TodaySunrise, u.TodaySunset));
		}
		k.Add(f.T("env.k.longestday"), f.Hours(u.LongestDayHours) + " (" + u.LongestDate + ", " + f.F("env.sun.noonelev", f.N(u.NoonElevationLongest, 0)) + ")");
		k.Add(f.T("env.k.shortestday"), f.Hours(u.ShortestDayHours) + " (" + u.ShortestDate + ", " + f.F("env.sun.noonelev", f.N(u.NoonElevationShortest, 0)) + ")");
		s.Blocks.Add(k);
		if (u.PolarDayInYear || u.PolarNightInYear)
		{
			s.Blocks.Add(Para(f.T("env.sun.polarnote"), ParaKind.Info));
		}
		foreach (Msg m in d.Clock.Messages)
		{
			s.Blocks.Add(Para(EnvMessages.Format(m, f.French), ParaKind.Warn));
		}
		return s;
	}

	private static string Wmo(int code, EnvFormat f)
	{
		if (code < 0)
		{
			return EnvFormat.Dash;
		}
		IReadOnlyDictionary<string, string> t = Localization.Table("en");
		string key = "env.wmo." + code.ToString(CultureInfo.InvariantCulture);
		return t.ContainsKey(key) ? f.T(key) : f.F("env.wmo.other", code);
	}

	private static RepSection Weather(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "weather", Title = f.T("env.sec.weather") };
		WeatherSnapshot w = d.Weather;
		if (w == null)
		{
			s.Blocks.Add(Missing(d, "weather", f));
			return s;
		}
		TopicStatus t = d.Topic("weather");
		if (w.Current != null)
		{
			CurrentWeather c = w.Current;
			RepFacts k = new RepFacts();
			k.Add(f.T("env.k.observed"), c.Time.Replace('T', ' ') + " (" + f.T("env.val.sitetime") + ")");
			k.Add(f.T("env.k.conditions"), Wmo(c.WeatherCode, f));
			k.Add(f.T("env.k.temp"), f.Temp(c.TemperatureC) + (double.IsNaN(c.ApparentC) ? "" : " (" + f.T("env.k.feels") + " " + f.Temp(c.ApparentC) + ")"));
			k.Add(f.T("env.k.humidity"), f.Pct(c.HumidityPct));
			k.Add(f.T("env.k.wind"), f.Speed(c.WindMs) + (double.IsNaN(c.WindDirDeg) ? "" : " " + f.F("env.val.from", f.Sector(ClimateAnalysis.SectorOf(c.WindDirDeg)))) + (double.IsNaN(c.GustMs) ? "" : ", " + f.T("env.k.gusts") + " " + f.Speed(c.GustMs)));
			k.Add(f.T("env.k.pressure"), f.Pressure(c.PressureHpa));
			k.Add(f.T("env.k.cloud"), f.Pct(c.CloudPct));
			k.Add(f.T("env.k.precipnow"), f.Precip(c.PrecipMm, 1));
			s.Blocks.Add(k);
		}
		if (w.Days.Count > 0)
		{
			RepTable tb = new RepTable { Caption = f.T("env.k.forecast") };
			tb.Head.AddRange(new[] { f.T("env.col.date"), f.T("env.col.conditions"), f.T("env.col.tmin"), f.T("env.col.tmax"), f.T("env.col.rain"), f.T("env.col.chance"), f.T("env.col.wind"), f.T("env.col.uv") });
			foreach (DailyForecast day in w.Days)
			{
				tb.Rows.Add(new List<string> { day.Date, Wmo(day.WeatherCode, f), f.Temp(day.TminC, 0), f.Temp(day.TmaxC, 0), f.Precip(day.PrecipMm, 1), f.Pct(day.PrecipProbPct), f.Speed(day.WindMaxMs), f.N(day.UvIndexMax, 0) });
			}
			s.Blocks.Add(tb);
		}
		s.Blocks.Add(Para(f.F("env.weather.note", f.Length(w.ElevationM), w.Timezone), ParaKind.Note));
		if (t != null && t.State == TopicState.StaleCopy)
		{
			s.Blocks.Add(Para(f.F("env.weather.stale", t.RetrievedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)), ParaKind.Warn));
		}
		return s;
	}

	private static string[] Monthly(double[] v, Func<double, string> fmt)
	{
		return v.Select(fmt).ToArray();
	}

	private static RepSection Climate(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "climate", Title = f.T("env.sec.climate") };
		ClimateNormals c = d.Climate;
		if (c == null)
		{
			s.Blocks.Add(Missing(d, "climate", f));
			s.Blocks.Add(Para(d.RoughClimateZone.Length > 0 ? f.F("env.climate.rough", d.RoughClimateZone, KoppenName(d.RoughClimateZone, f)) : f.T("env.climate.roughnone"), ParaKind.Info));
			return s;
		}
		RepFacts k = new RepFacts();
		k.Add(f.T("env.k.period"), f.F("env.val.period", c.FirstYear, c.LastYear, c.Years));
		k.Add(f.T("env.k.koppen"), c.Koppen.Length > 0 ? c.Koppen + ": " + KoppenName(c.Koppen, f) : f.T("env.val.unknown"));
		k.Add(f.T("env.k.hardiness"), c.HardinessZone.Length > 0 ? c.HardinessZone + " (" + f.T("env.k.annualmin") + " " + f.Temp(c.AnnualMinMeanC) + ")" : f.T("env.val.unknown"));
		k.Add(f.T("env.k.meantemp"), f.Temp(c.MeanTempC));
		k.Add(f.T("env.k.rain"), f.Precip(c.PrecipAnnualMm) + (double.IsNaN(c.WetDaysYear) ? "" : ", " + f.F("env.val.wetdays", f.N(c.WetDaysYear, 0))));
		k.Add(f.T("env.k.solar"), double.IsNaN(c.SolarKwhM2Year) ? EnvFormat.Dash : f.N(c.SolarKwhM2Year, 0) + " kWh/m\u00B2");
		k.Add(f.T("env.k.hdd"), f.DegreeDays(c.HeatingDegreeDaysYear) + " (" + f.F("env.val.base", f.Temp(c.BaseTempC, 0)) + ")");
		k.Add(f.T("env.k.cdd"), f.DegreeDays(c.CoolingDegreeDaysYear) + " (" + f.F("env.val.base", f.Temp(c.BaseTempC, 0)) + ")");
		k.Add(f.T("env.k.frostdays"), f.Count(c.FrostDays));
		k.Add(f.T("env.k.icedays"), f.Count(c.IceDays));
		k.Add(f.T("env.k.hot30"), f.Count(c.HotDays30));
		k.Add(f.T("env.k.hot35"), f.Count(c.HotDays35));
		k.Add(f.T("env.k.growing"), f.Count(c.GrowingDays));
		k.Add(f.T("env.k.heavy20"), f.Count(c.HeavyRainDays20));
		k.Add(f.T("env.k.hottest"), c.Hottest.Has ? f.Temp(c.Hottest.Value) + " (" + c.Hottest.Date + ")" : EnvFormat.Dash);
		k.Add(f.T("env.k.coldest"), c.Coldest.Has ? f.Temp(c.Coldest.Value) + " (" + c.Coldest.Date + ")" : EnvFormat.Dash);
		k.Add(f.T("env.k.wettest"), c.Wettest.Has ? f.Precip(c.Wettest.Value, 1) + " (" + c.Wettest.Date + ")" : EnvFormat.Dash);
		k.Add(f.T("env.k.gustiest"), c.Gustiest.Has ? f.Speed(c.Gustiest.Value) + " (" + c.Gustiest.Date + ")" : EnvFormat.Dash);
		if (c.PrevailingSector >= 0)
		{
			k.Add(f.T("env.k.prevailing"), f.F("env.val.prevailing", f.Sector(c.PrevailingSector), f.N(c.WindRose[c.PrevailingSector] * 100.0, 0)));
		}
		s.Blocks.Add(k);
		RepTable tb = new RepTable { Caption = f.T("env.k.monthly") };
		tb.Head.Add("");
		for (int m = 1; m <= 12; m++)
		{
			tb.Head.Add(f.MonthShort(m));
		}
		tb.Head.Add(f.T("env.col.year"));
		Action<string, double[], Func<double, string>, string> row = (string name, double[] v, Func<double, string> fmt, string yearText) =>
		{
			List<string> r = new List<string> { name };
			r.AddRange(Monthly(v, fmt));
			r.Add(yearText);
			tb.Rows.Add(r);
		};
		row(f.T("env.row.tmax"), c.TmaxC, (double v) => f.Temp(v), "");
		row(f.T("env.row.tmean"), c.TmeanC, (double v) => f.Temp(v), f.Temp(c.MeanTempC));
		row(f.T("env.row.tmin"), c.TminC, (double v) => f.Temp(v), "");
		row(f.T("env.row.rain"), c.PrecipMm, (double v) => f.Precip(v), f.Precip(c.PrecipAnnualMm));
		row(f.T("env.row.wetdays"), c.WetDays, (double v) => f.N(v, 0), f.N(c.WetDaysYear, 0));
		row(f.T("env.row.wind"), c.WindMs, (double v) => f.Speed(v), "");
		row(f.T("env.row.solar"), c.SolarKwhM2Day, (double v) => f.N(v, 1), "");
		row(f.T("env.row.hdd"), c.HeatingDegreeDays, (double v) => f.N(f.Units == EnvUnits.Imperial ? v * 1.8 : v, 0), f.N(f.Units == EnvUnits.Imperial ? c.HeatingDegreeDaysYear * 1.8 : c.HeatingDegreeDaysYear, 0));
		row(f.T("env.row.cdd"), c.CoolingDegreeDays, (double v) => f.N(f.Units == EnvUnits.Imperial ? v * 1.8 : v, 0), f.N(f.Units == EnvUnits.Imperial ? c.CoolingDegreeDaysYear * 1.8 : c.CoolingDegreeDaysYear, 0));
		row(f.T("env.row.daylight"), d.Sun.DaylightHours, (double v) => f.N(v, 1), "");
		s.Blocks.Add(tb);
		if (c.TmeanC.All((double v) => !double.IsNaN(v)) && c.PrecipMm.All((double v) => !double.IsNaN(v)) && c.TmaxC.All((double v) => !double.IsNaN(v)))
		{
			s.Blocks.Add(new RepFigure { Svg = EnvCharts.ClimateDiagram(c, f), Title = f.T("env.chart.climate.title") });
		}
		if (c.PrevailingSector >= 0)
		{
			s.Blocks.Add(new RepFigure { Svg = EnvCharts.WindRose(c, f), Title = f.T("env.chart.wind.title") });
		}
		s.Blocks.Add(Para(f.F("env.climate.note", f.Length(c.ElevationM)), ParaKind.Note));
		return s;
	}

	private static RepSection Soil(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "soil", Title = f.T("env.sec.soil") };
		SoilSummary so = d.Soil;
		if (so == null)
		{
			s.Blocks.Add(Missing(d, "soil", f));
			return s;
		}
		if (so.Empty)
		{
			s.Blocks.Add(Para(f.T("env.soil.empty"), ParaKind.Info));
			return s;
		}
		RepFacts k = new RepFacts();
		k.Add(f.T("env.k.texture"), so.Texture.Length > 0 ? f.T("env.soil.texture." + so.Texture) : f.T("env.val.unknown"));
		k.Add(f.T("env.k.sand"), f.Pct(so.SandPct, 0));
		k.Add(f.T("env.k.silt"), f.Pct(so.SiltPct, 0));
		k.Add(f.T("env.k.clay"), f.Pct(so.ClayPct, 0));
		k.Add(f.T("env.k.ph"), double.IsNaN(so.Ph) ? EnvFormat.Dash : f.N(so.Ph, 1) + (so.PhClass.Length > 0 ? " (" + f.T("env.soil.ph." + so.PhClass) + ")" : ""));
		k.Add(f.T("env.k.carbon"), double.IsNaN(so.OrganicCarbonGkg) ? EnvFormat.Dash : f.N(so.OrganicCarbonGkg, 1) + " g/kg" + (so.CarbonClass.Length > 0 ? " (" + f.T("env.soil.carbon." + so.CarbonClass) + ")" : ""));
		k.Add(f.T("env.k.bulk"), double.IsNaN(so.BulkDensity) ? EnvFormat.Dash : f.N(so.BulkDensity, 2) + " kg/dm\u00B3");
		k.Add(f.T("env.k.cec"), double.IsNaN(so.Cec) ? EnvFormat.Dash : f.N(so.Cec, 1) + " cmol/kg");
		k.Add(f.T("env.k.nitrogen"), double.IsNaN(so.NitrogenGkg) ? EnvFormat.Dash : f.N(so.NitrogenGkg, 2) + " g/kg");
		if (so.Drainage.Length > 0)
		{
			k.Add(f.T("env.k.drainage"), f.T("env.soil.drain." + so.Drainage));
		}
		if (so.HydrologicGroup.Length > 0)
		{
			k.Add(f.T("env.k.hsg"), so.HydrologicGroup);
		}
		s.Blocks.Add(k);
		if (!so.SizesConsistent)
		{
			s.Blocks.Add(Para(f.T("env.soil.inconsistent"), ParaKind.Warn));
		}
		s.Blocks.Add(Para(f.T("env.soil.note"), ParaKind.Note));
		return s;
	}

	private static RepSection Hazards(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "hazards", Title = f.T("env.sec.hazards") };
		if (d.Hazards.Count == 0)
		{
			s.Blocks.Add(Missing(d, "hazards", f));
			return s;
		}
		RepTable tb = new RepTable { AlignLeft = true };
		tb.Head.AddRange(new[] { f.T("env.col.hazard"), f.T("env.col.level"), f.T("env.col.basis") });
		foreach (HazardItem h in d.Hazards)
		{
			string basis;
			if (!h.Assessed)
			{
				basis = f.T("env.hazard.na");
			}
			else
			{
				string key = "env.hazard." + h.Id + (h.Id == "seismic" && h.Facts.Count > 0 && h.Facts[0] == "0" ? ".none" : ".text");
				basis = f.F(key, HazardFacts(h, f));
			}
			tb.Rows.Add(new List<string> { f.T("env.hazard." + h.Id + ".title"), Level(h.Level, h.Assessed, f), basis });
		}
		s.Blocks.Add(tb);
		if (d.Seismic != null && d.Seismic.Truncated)
		{
			s.Blocks.Add(Para(f.T("env.hazard.truncated"), ParaKind.Warn));
		}
		s.Blocks.Add(Para(f.T("env.hazard.method"), ParaKind.Note));
		RepList l = new RepList();
		foreach (string id in new[] { "seismic", "heat", "cold", "rain", "wind", "drought", "lowland" })
		{
			l.Items.Add(f.T("env.hazard." + id + ".title") + ": " + f.T("env.hazard." + id + ".rule"));
		}
		s.Blocks.Add(l);
		s.Blocks.Add(Para(f.T("env.hazard.disclaimer"), ParaKind.Warn));
		return s;
	}

	private static double Num(string s)
	{
		return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : double.NaN;
	}

	/// <summary>The figures of a hazard as the report prints them (units of the report, decimal sign of the language).</summary>
	internal static object[] HazardFacts(HazardItem h, EnvFormat f)
	{
		List<string> x = h.Facts;
		switch (h.Id)
		{
		case "seismic":
			return new object[] { x[0], Loc(x[1], f), x[2], x[3], x[4].Length > 0 ? Loc(x[4], f) : EnvFormat.Dash, x[5].Length > 0 ? x[5] : EnvFormat.Dash };
		case "heat":
			return new object[] { f.Count(Num(x[0])), f.Temp(Num(x[1])), x[2] };
		case "cold":
			return new object[] { f.Count(Num(x[0])), f.Temp(Num(x[1])), f.Temp(Num(x[2])), x[3] };
		case "rain":
			return new object[] { f.Precip(Num(x[0]), 0), x[1], f.Count(Num(x[2])) };
		case "wind":
			return new object[] { f.Speed(Num(x[0])), x[1] };
		case "drought":
			return new object[] { x[0], f.Precip(Num(x[1]), 0) };
		case "lowland":
			return new object[] { f.Length(Num(x[0])) };
		default:
			return x.Select((string v) => (object)Loc(v, f)).ToArray();
		}
	}

	private static RepSection Sources(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "sources", Title = f.T("env.sec.sources") };
		RepTable tb = new RepTable { AlignLeft = true };
		tb.Head.AddRange(new[] { f.T("env.col.topic"), f.T("env.col.provider"), f.T("env.col.state"), f.T("env.col.licence") });
		foreach (TopicStatus t in d.Topics)
		{
			EnvProvider pr = t.ProviderId.Length > 0 ? EnvProviderRegistry.Find(t.ProviderId) : null;
			tb.Rows.Add(new List<string> { f.T("env.topic." + t.Id), pr != null ? pr.Name + " (" + pr.Host + ")" : EnvFormat.Dash, StatusText(t, f), pr != null ? pr.Licence : EnvFormat.Dash });
		}
		s.Blocks.Add(tb);
		RepList notes = new RepList();
		foreach (string id in d.ProvidersUsed)
		{
			EnvProvider pr = EnvProviderRegistry.Find(id);
			if (pr != null && pr.UseNote(f.French).Length > 0)
			{
				notes.Items.Add(pr.Name + ": " + pr.UseNote(f.French));
			}
		}
		if (notes.Items.Count > 0)
		{
			s.Blocks.Add(notes);
		}
		return s;
	}

	private static RepSection Network(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "network", Title = f.T("env.sec.network") };
		List<EnvRequestRecord> sent = d.Log.Where((EnvRequestRecord r) => r.Outcome == "network").ToList();
		List<EnvRequestRecord> failed = d.Log.Where((EnvRequestRecord r) => r.Outcome == "failed").ToList();
		int fromCopies = d.Log.Count((EnvRequestRecord r) => r.Outcome == "cache" || r.Outcome == "stale-cache");
		int blocked = d.Log.Count((EnvRequestRecord r) => r.Outcome == "blocked-no-consent" || r.Outcome == "blocked-offline" || r.Outcome == "refused");
		if (sent.Count == 0 && failed.Count == 0)
		{
			s.Blocks.Add(Para(f.T("env.net.report.none"), ParaKind.Info));
		}
		else
		{
			s.Blocks.Add(Para(f.F("env.net.report.sent", sent.Count + failed.Count, d.Options.PrivacyDecimals, f.N(EnvPlace.PrecisionKm(d.Options.PrivacyDecimals), d.Options.PrivacyDecimals >= 3 ? 3 : 1)), ParaKind.Normal));
			RepList l = new RepList();
			foreach (EnvRequestRecord r in sent.Concat(failed))
			{
				l.Items.Add(r.Utc + " " + r.Url + (r.Outcome == "failed" ? " (" + f.T("env.net.report.failed") + ": " + r.Detail + ")" : ""));
			}
			s.Blocks.Add(l);
		}
		s.Blocks.Add(Para(f.F("env.net.report.copies", fromCopies, blocked)));
		s.Blocks.Add(Para(f.T("env.net.nothing"), ParaKind.Note));
		return s;
	}

	private static RepSection Limits(SiteData d, EnvFormat f)
	{
		RepSection s = new RepSection { Id = "limits", Title = f.T("env.sec.limits") };
		RepList l = new RepList();
		for (int i = 1; i <= 6; i++)
		{
			l.Items.Add(f.T("env.limit." + i.ToString(CultureInfo.InvariantCulture)));
		}
		s.Blocks.Add(l);
		return s;
	}

	// ---- other file formats ----

	/// <summary>The monthly climate table as comma separated values with a point as decimal separator and SI units (the same in every language).</summary>
	public static string MonthlyCsv(SiteData d)
	{
		ClimateNormals c = d.Climate;
		StringBuilder sb = new StringBuilder();
		sb.Append("month,tmax_c,tmean_c,tmin_c,precip_mm,wet_days,wind_ms,solar_kwh_m2_day,heating_degree_days,cooling_degree_days,daylight_hours\n");
		for (int m = 0; m < 12; m++)
		{
			Func<double, string> n = (double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);
			sb.Append(m + 1).Append(',');
			if (c != null)
			{
				sb.Append(n(c.TmaxC[m])).Append(',').Append(n(c.TmeanC[m])).Append(',').Append(n(c.TminC[m])).Append(',').Append(n(c.PrecipMm[m])).Append(',').Append(n(c.WetDays[m])).Append(',').Append(n(c.WindMs[m])).Append(',').Append(n(c.SolarKwhM2Day[m])).Append(',').Append(n(c.HeatingDegreeDays[m])).Append(',').Append(n(c.CoolingDegreeDays[m])).Append(',');
			}
			else
			{
				sb.Append(",,,,,,,,,");
			}
			sb.Append(n(d.Sun.DaylightHours[m])).Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>The site data as JSON (SI units, invariant numbers, fixed key order, no clock).</summary>
	public static string ToJson(SiteData d)
	{
		using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
			{
				w.WriteStartObject();
				w.WriteNumber("format", 1);
				w.WriteString("generatedUtc", d.GeneratedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
				w.WriteStartObject("place");
				w.WriteString("name", d.Place.Name);
				w.WriteNumber("latitude", Math.Round(d.Place.Latitude, 6));
				w.WriteNumber("longitude", Math.Round(d.Place.Longitude, 6));
				w.WriteString("source", d.Place.Source.ToString());
				W(w, "elevationM", d.ElevationM);
				w.WriteString("elevationSource", d.ElevationSource);
				w.WriteEndObject();
				w.WriteStartObject("clock");
				w.WriteString("zone", d.Clock.ZoneId);
				w.WriteString("zoneSource", d.Clock.Source.ToString());
				w.WriteNumber("offsetSeconds", d.Clock.OffsetSeconds);
				w.WriteBoolean("dst", d.Clock.Dst);
				w.WriteString("localTime", d.Clock.LocalNow.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
				w.WriteEndObject();
				w.WriteStartObject("sun");
				W(w, "longestDayHours", d.Sun.LongestDayHours);
				W(w, "shortestDayHours", d.Sun.ShortestDayHours);
				w.WriteString("longestDate", d.Sun.LongestDate);
				w.WriteString("shortestDate", d.Sun.ShortestDate);
				WA(w, "daylightHoursByMonth", d.Sun.DaylightHours);
				w.WriteEndObject();
				w.WriteStartArray("topics");
				foreach (TopicStatus t in d.Topics)
				{
					w.WriteStartObject();
					w.WriteString("id", t.Id);
					w.WriteString("provider", t.ProviderId);
					w.WriteString("state", t.State.ToString());
					w.WriteString("retrievedUtc", t.State == TopicState.NotRequested || t.State == TopicState.Unavailable || t.State == TopicState.Computed ? "" : t.RetrievedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
					w.WriteString("problem", t.Problem == null ? "" : t.Problem.Code);
					w.WriteEndObject();
				}
				w.WriteEndArray();
				if (d.Weather != null && d.Weather.Current != null)
				{
					CurrentWeather c = d.Weather.Current;
					w.WriteStartObject("weatherNow");
					w.WriteString("time", c.Time);
					W(w, "temperatureC", c.TemperatureC);
					W(w, "humidityPct", c.HumidityPct);
					W(w, "windMs", c.WindMs);
					W(w, "windFromDeg", c.WindDirDeg);
					W(w, "gustMs", c.GustMs);
					W(w, "pressureHpa", c.PressureHpa);
					W(w, "precipMm", c.PrecipMm);
					w.WriteNumber("weatherCode", c.WeatherCode);
					w.WriteEndObject();
				}
				if (d.Climate != null)
				{
					ClimateNormals c = d.Climate;
					w.WriteStartObject("climate");
					w.WriteString("koppen", c.Koppen);
					w.WriteString("hardinessZone", c.HardinessZone);
					w.WriteNumber("firstYear", c.FirstYear);
					w.WriteNumber("lastYear", c.LastYear);
					w.WriteNumber("years", c.Years);
					W(w, "meanTempC", c.MeanTempC);
					W(w, "precipAnnualMm", c.PrecipAnnualMm);
					W(w, "heatingDegreeDays", c.HeatingDegreeDaysYear);
					W(w, "coolingDegreeDays", c.CoolingDegreeDaysYear);
					W(w, "baseTempC", c.BaseTempC);
					W(w, "frostDays", c.FrostDays);
					W(w, "hotDays35", c.HotDays35);
					W(w, "annualMinMeanC", c.AnnualMinMeanC);
					WA(w, "tmaxC", c.TmaxC);
					WA(w, "tminC", c.TminC);
					WA(w, "tmeanC", c.TmeanC);
					WA(w, "precipMm", c.PrecipMm);
					WA(w, "windRose", c.WindRose);
					w.WriteEndObject();
				}
				if (d.Soil != null && !d.Soil.Empty)
				{
					SoilSummary so = d.Soil;
					w.WriteStartObject("soil");
					w.WriteString("texture", so.Texture);
					W(w, "sandPct", so.SandPct);
					W(w, "siltPct", so.SiltPct);
					W(w, "clayPct", so.ClayPct);
					W(w, "ph", so.Ph);
					W(w, "organicCarbonGkg", so.OrganicCarbonGkg);
					w.WriteString("drainage", so.Drainage);
					w.WriteString("hydrologicGroup", so.HydrologicGroup);
					w.WriteEndObject();
				}
				w.WriteStartArray("hazards");
				foreach (HazardItem h in d.Hazards)
				{
					w.WriteStartObject();
					w.WriteString("id", h.Id);
					w.WriteBoolean("assessed", h.Assessed);
					w.WriteString("level", h.Assessed ? h.Level.ToString() : "");
					w.WriteStartArray("facts");
					foreach (string x in h.Facts)
					{
						w.WriteStringValue(x);
					}
					w.WriteEndArray();
					w.WriteEndObject();
				}
				w.WriteEndArray();
				w.WriteStartArray("credits");
				foreach (string c in EnvNetworkStatement.Credits(d.ProvidersUsed))
				{
					w.WriteStringValue(c);
				}
				w.WriteEndArray();
				w.WriteStartArray("requests");
				foreach (EnvRequestRecord r in d.Log)
				{
					w.WriteStartObject();
					w.WriteString("provider", r.ProviderId);
					w.WriteString("outcome", r.Outcome);
					w.WriteString("url", r.Url);
					w.WriteEndObject();
				}
				w.WriteEndArray();
				w.WriteEndObject();
			}
			return new UTF8Encoding(false).GetString(ms.ToArray()) + "\n";
		}
	}

	private static void W(Utf8JsonWriter w, string name, double v)
	{
		if (double.IsNaN(v) || double.IsInfinity(v))
		{
			w.WriteNull(name);
		}
		else
		{
			w.WriteNumber(name, Math.Round(v, 4));
		}
	}

	private static void WA(Utf8JsonWriter w, string name, double[] a)
	{
		w.WriteStartArray(name);
		foreach (double v in a)
		{
			if (double.IsNaN(v))
			{
				w.WriteNullValue();
			}
			else
			{
				w.WriteNumberValue(Math.Round(v, 4));
			}
		}
		w.WriteEndArray();
	}
}

/// <summary>Writes the report files for the chosen formats.</summary>
public static class EnvReportFiles
{
	/// <summary>The (name, content) pairs a report writes: for the format Html one html file, for Text one txt file, for Json one json file, for All the three and the monthly csv. The names are "site-report-&lt;slug&gt;.&lt;ext&gt;".</summary>
	public static List<KeyValuePair<string, string>> Render(SiteData d, bool french, EnvReportFormat format)
	{
		RepDoc doc = EnvReport.Build(d, french);
		string slug = d.Place.Slug();
		List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();
		if (format == EnvReportFormat.Html || format == EnvReportFormat.All)
		{
			files.Add(new KeyValuePair<string, string>("site-report-" + slug + ".html", EnvReportWriter.ToHtml(doc)));
		}
		if (format == EnvReportFormat.Text || format == EnvReportFormat.All)
		{
			files.Add(new KeyValuePair<string, string>("site-report-" + slug + ".txt", EnvReportWriter.ToText(doc)));
		}
		if (format == EnvReportFormat.Json || format == EnvReportFormat.All)
		{
			files.Add(new KeyValuePair<string, string>("site-report-" + slug + ".json", EnvReport.ToJson(d)));
		}
		if (format == EnvReportFormat.All)
		{
			files.Add(new KeyValuePair<string, string>("site-climate-" + slug + ".csv", EnvReport.MonthlyCsv(d)));
		}
		return files;
	}

	/// <summary>Writes the files into a folder (created if needed) and returns their paths.</summary>
	public static List<string> Write(SiteData d, bool french, EnvReportFormat format, string folder)
	{
		System.IO.Directory.CreateDirectory(folder);
		List<string> paths = new List<string>();
		foreach (KeyValuePair<string, string> f in Render(d, french, format))
		{
			string path = System.IO.Path.Combine(folder, f.Key);
			System.IO.File.WriteAllText(path, f.Value, new UTF8Encoding(false));
			paths.Add(path);
		}
		return paths;
	}
}
