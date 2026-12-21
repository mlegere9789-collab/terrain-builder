using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Terra.Core;

namespace Terra.Env;

/// <summary>What became of one topic of a site report.</summary>
public enum TopicState
{
	NotRequested,
	/// <summary>Asked of the service just now.</summary>
	Loaded,
	/// <summary>Answered from a saved copy that is still fresh.</summary>
	SavedCopy,
	/// <summary>Answered from an old saved copy (offline, no consent or the service did not answer).</summary>
	StaleCopy,
	/// <summary>Could not be loaded; <see cref="TopicStatus.Problem"/> says why.</summary>
	Unavailable,
	/// <summary>Worked out on this computer from other data or from the document.</summary>
	Computed,
}

public sealed class TopicStatus
{
	public string Id { get; set; } = "";

	public string ProviderId { get; set; } = "";

	public TopicState State { get; set; }

	public DateTime RetrievedUtc { get; set; }

	public Msg Problem { get; set; }

	public Msg Warning { get; set; }

	public bool HasData => State == TopicState.Loaded || State == TopicState.SavedCopy || State == TopicState.StaleCopy || State == TopicState.Computed;
}

/// <summary>Everything a site report is made from.</summary>
public sealed class SiteData
{
	public EnvPlace Place { get; set; }

	public EnvOptions Options { get; set; }

	public DateTime GeneratedUtc { get; set; }

	public SiteClock Clock { get; set; }

	public SiteSun Sun { get; set; }

	public double ElevationM { get; set; } = double.NaN;

	/// <summary>"settings", "earth anchor", "model" or the id of the elevation provider.</summary>
	public string ElevationSource { get; set; } = "";

	public WeatherSnapshot Weather { get; set; }

	public ClimateNormals Climate { get; set; }

	public SoilSummary Soil { get; set; }

	public SeismicSummary Seismic { get; set; }

	public List<HazardItem> Hazards { get; set; } = new List<HazardItem>();

	public List<TopicStatus> Topics { get; set; } = new List<TopicStatus>();

	public List<Msg> Messages { get; set; } = new List<Msg>();

	public IReadOnlyList<EnvRequestRecord> Log { get; set; } = new List<EnvRequestRecord>();

	/// <summary>Koppen zone read from the bundled coarse world map (0.5 degree cells) when no climate was loaded; empty when the map has no land near the place.</summary>
	public string RoughClimateZone { get; set; } = "";

	public TopicStatus Topic(string id)
	{
		return Topics.FirstOrDefault((TopicStatus t) => t.Id == id);
	}

	/// <summary>The ids of the providers whose data the report contains (for the credits).</summary>
	public IReadOnlyList<string> ProvidersUsed => Topics.Where((TopicStatus t) => t.HasData && t.ProviderId.Length > 0).Select((TopicStatus t) => t.ProviderId).Distinct().OrderBy((string s) => s, StringComparer.Ordinal).ToList();

	/// <summary>The topics asked for and not loaded.</summary>
	public IReadOnlyList<TopicStatus> Missing => Topics.Where((TopicStatus t) => t.State == TopicState.Unavailable).ToList();

	/// <summary>True when something was asked of the online services and none of it could be loaded.</summary>
	public bool NothingOnline => Topics.Any((TopicStatus t) => t.ProviderId.Length > 0 && t.State != TopicState.NotRequested) && Topics.Where((TopicStatus t) => t.ProviderId.Length > 0).All((TopicStatus t) => !t.HasData);
}

/// <summary>Loads the data of a site from the online services (through the consent gate and the saved copies) and works it out. Never touches Rhino.</summary>
public static class SiteDataService
{
	public static readonly string[] Steps = { "env.step.elevation", "env.step.weather", "env.step.climate", "env.step.soil", "env.step.hazards", "env.step.done" };

	private static string Fmt(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	/// <summary>Finds a place from text: coordinates in any notation, a place of the built-in list, or (when online use is allowed) the online place search, which goes through the same gate as every request. Uses the place module's parser and resolver.</summary>
	public static EnvPlace FindPlace(EnvClient client, string text, bool french, CancellationToken ct)
	{
		// the gate itself decides about consent, offline mode and saved copies, so that a place found online once is also found offline
		EnvGateHttpGet gate = new EnvGateHttpGet(client);
		Terra.AnyPlace.ResolveOptions ro = new Terra.AnyPlace.ResolveOptions
		{
			OnlineAllowed = true,
			Http = gate,
			French = french,
			Delay = (TimeSpan t, CancellationToken c) => System.Threading.Tasks.Task.CompletedTask
		};
		Terra.AnyPlace.PlaceFix fix;
		try
		{
			fix = Terra.AnyPlace.PlaceResolver.ResolveAsync(text, ro, ct).GetAwaiter().GetResult();
		}
		catch (TerraException) when (gate.LastRefusal != null)
		{
			throw new TerraException(gate.LastRefusal);
		}
		return EnvPlace.FromFix(fix, EnvPlaceSource.Search);
	}

	public static SiteData Load(EnvPlace place, EnvOptions options, EnvClient client, string documentZone, DateTime nowUtc, CancellationToken ct, Action<string, int, int> progress = null)
	{
		if (place == null || !place.Valid)
		{
			throw new TerraException(EnvMessages.BadPlace(place == null ? "no place" : Fmt(place.Latitude) + ", " + Fmt(place.Longitude)));
		}
		EnvOptions o = options ?? new EnvOptions();
		SiteData data = new SiteData { Place = place, Options = o, GeneratedUtc = nowUtc };
		EnvPlace sent = place.Rounded(o.PrivacyDecimals);
		bool givenElevation = place.ElevationM.HasValue;
		if (!givenElevation)
		{
			sent.ElevationM = null;
		}
		int total = Steps.Length;
		int done = 0;
		// elevation
		progress?.Invoke(Steps[0], done++, total);
		ct.ThrowIfCancellationRequested();
		if (givenElevation)
		{
			data.ElevationM = place.ElevationM.Value;
			data.ElevationSource = o.ElevationMode == EnvElevationMode.Manual ? "settings" : (place.Source == EnvPlaceSource.EarthAnchor ? "earth anchor" : (place.Source == EnvPlaceSource.TerrainModel ? "model" : "place search"));
			data.Topics.Add(new TopicStatus { Id = "elevation", State = TopicState.Computed });
		}
		else if (o.IncludeElevation)
		{
			TopicStatus t = new TopicStatus { Id = "elevation", ProviderId = "open-meteo-elevation" };
			Run(t, data, delegate
			{
				EnvFetch f = client.Get(EnvApis.ElevationUrl(sent), "elevation", 0, ct, delegate(string body)
				{
					data.ElevationM = EnvApis.ParseElevation(body);
				});
				data.ElevationSource = "open-meteo-elevation";
				return f;
			}, ct);
			data.Topics.Add(t);
		}
		else
		{
			data.Topics.Add(new TopicStatus { Id = "elevation", State = TopicState.NotRequested });
		}
		// weather
		progress?.Invoke(Steps[1], done++, total);
		ct.ThrowIfCancellationRequested();
		if (o.IncludeWeather)
		{
			TopicStatus t = new TopicStatus { Id = "weather", ProviderId = "open-meteo-forecast" };
			Run(t, data, delegate
			{
				return client.Get(EnvApis.ForecastUrl(sent, o.ForecastDays), "weather", 0, ct, delegate(string body)
				{
					data.Weather = EnvApis.ParseForecast(body);
				});
			}, ct);
			data.Topics.Add(t);
		}
		else
		{
			data.Topics.Add(new TopicStatus { Id = "weather", State = TopicState.NotRequested });
		}
		// climate
		progress?.Invoke(Steps[2], done++, total);
		ct.ThrowIfCancellationRequested();
		string archiveZone = "";
		if (o.IncludeClimate)
		{
			TopicStatus t = new TopicStatus { Id = "climate", ProviderId = "open-meteo-archive" };
			Run(t, data, delegate
			{
				string url = EnvApis.ArchiveUrl(sent, o.NormalsYears, nowUtc, out int first, out int last);
				return client.Get(url, "climate", 0, ct, delegate(string body)
				{
					ClimateDaily daily = EnvApis.ParseArchive(body);
					archiveZone = daily.Timezone;
					data.Climate = ClimateAnalysis.Compute(daily, place.Latitude, o.BaseTempC);
				});
			}, ct);
			data.Topics.Add(t);
		}
		else
		{
			data.Topics.Add(new TopicStatus { Id = "climate", State = TopicState.NotRequested });
		}
		// soil
		progress?.Invoke(Steps[3], done++, total);
		ct.ThrowIfCancellationRequested();
		if (o.IncludeSoil)
		{
			TopicStatus t = new TopicStatus { Id = "soil", ProviderId = "isric-soilgrids" };
			Run(t, data, delegate
			{
				return client.Get(EnvApis.SoilUrl(sent), "soil", 0, ct, delegate(string body)
				{
					data.Soil = SoilAnalysis.Summarise(EnvApis.ParseSoil(body));
				});
			}, ct);
			data.Topics.Add(t);
		}
		else
		{
			data.Topics.Add(new TopicStatus { Id = "soil", State = TopicState.NotRequested });
		}
		// hazards
		progress?.Invoke(Steps[4], done++, total);
		ct.ThrowIfCancellationRequested();
		if (o.IncludeHazards)
		{
			TopicStatus t = new TopicStatus { Id = "hazards", ProviderId = "usgs-earthquakes" };
			Run(t, data, delegate
			{
				return client.Get(EnvApis.QuakeUrl(sent, o.SeismicRadiusKm, o.SeismicMinMagnitude, o.SeismicYears, nowUtc), "hazards", 0, ct, delegate(string body)
				{
					IReadOnlyList<QuakeEvent> events = EnvApis.ParseQuakes(body);
					data.Seismic = HazardAnalysis.Seismic(place, events, o.SeismicRadiusKm, o.SeismicMinMagnitude, o.SeismicYears, events.Count >= 20000);
				});
			}, ct);
			data.Topics.Add(t);
			data.Hazards = HazardAnalysis.Assess(data.Seismic, data.Climate, data.ElevationM);
		}
		else
		{
			data.Topics.Add(new TopicStatus { Id = "hazards", State = TopicState.NotRequested });
		}
		// what needs no network: the clock, the sun, a rough climate band
		string serviceZone = data.Weather != null && data.Weather.Timezone.Length > 0 ? data.Weather.Timezone : archiveZone;
		data.Clock = EnvTimezone.Resolve(place, o.TimeZone, serviceZone, documentZone, nowUtc);
		data.Messages.AddRange(data.Clock.Messages);
		data.Sun = EnvSun.Compute(place, data.Clock, data.ElevationM);
		// the zone from the bundled Koppen-Geiger map (0.5 degree cells), by where the place is; "" when the map has no land near it (never a guess from the latitude)
		data.RoughClimateZone = Terra.Flora.KoppenMap.LookupNear(place.Latitude, place.Longitude);
		progress?.Invoke(Steps[5], done++, total);
		List<TopicStatus> missing = data.Topics.Where((TopicStatus t) => t.State == TopicState.Unavailable).ToList();
		if (missing.Count > 0)
		{
			data.Messages.Add(EnvMessages.Partial(string.Join(", ", missing.Select((TopicStatus t) => t.Id))));
		}
		data.Messages.Add(EnvMessages.Summary(data.Topics.Count((TopicStatus t) => t.State == TopicState.Loaded), data.Topics.Count((TopicStatus t) => t.State == TopicState.SavedCopy || t.State == TopicState.StaleCopy), missing.Count));
		data.Log = client.Log.ToList();
		return data;
	}

	private static void Run(TopicStatus t, SiteData data, Func<EnvFetch> work, CancellationToken ct)
	{
		try
		{
			EnvFetch f = work();
			t.RetrievedUtc = f.RetrievedUtc;
			t.State = f.Origin == EnvOrigin.Network ? TopicState.Loaded : (f.Origin == EnvOrigin.Cache ? TopicState.SavedCopy : TopicState.StaleCopy);
			if (f.Warning != null)
			{
				t.Warning = f.Warning;
				data.Messages.Add(f.Warning);
			}
		}
		catch (TerraException ex)
		{
			t.State = TopicState.Unavailable;
			t.Problem = ex.Msg;
			data.Messages.Add(ex.Msg);
		}
	}
}
