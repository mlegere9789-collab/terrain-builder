using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Env;

public enum EnvPage
{
	Place,
	Data,
	Report,
}

/// <summary>What the person asked for when the dialog closed.</summary>
public enum EnvAction
{
	/// <summary>Make the site report.</summary>
	Report,
	/// <summary>Open the verification report of the last terrain build instead (what TerrainReport did before the site report existed).</summary>
	BuildReport,
}

/// <summary>What a run will do, in plain words: which services it may contact and why it will not.</summary>
public sealed class EnvPlan
{
	/// <summary>Allowed, NoConsent or Offline.</summary>
	public EnvAccess Access { get; set; }

	public IReadOnlyList<EnvProvider> Providers { get; set; } = new List<EnvProvider>();

	public IReadOnlyList<EnvTopic> Topics { get; set; } = new List<EnvTopic>();

	/// <summary>The consent text (generated from the provider records).</summary>
	public string Statement { get; set; } = "";
}

/// <summary>The rules of the site report window: three pages (place, data and privacy, report), Back and Exit, what each page needs before Next. The Eto window only shows this.</summary>
public sealed class EnvDialogModel
{
	public EnvOptions Options { get; }

	public EnvPage Page { get; private set; }

	public EnvAction Action { get; set; }

	/// <summary>What the Rhino document knows about the place (set by the command).</summary>
	public EnvSiteInputs Site { get; set; } = new EnvSiteInputs();

	public bool Confirmed { get; private set; }

	public bool Dirty { get; set; }

	/// <summary>The message that explains why Next is refused, or null.</summary>
	public Msg Problem { get; private set; }

	/// <summary>A key of the interface strings that explains why Next is refused when the reason is not a message of the module, or "".</summary>
	public string ProblemKey { get; private set; } = "";

	public EnvDialogModel(EnvOptions options)
	{
		Options = options;
	}

	public bool CanBack => Page != EnvPage.Place;

	public string NextKey => Page == EnvPage.Report ? "env.ui.make" : "env.ui.next";

	public bool Back()
	{
		if (!CanBack)
		{
			return false;
		}
		Page = (EnvPage)((int)Page - 1);
		Problem = null;
		ProblemKey = "";
		return true;
	}

	/// <summary>Whether leaving the window needs a question (something was changed and nothing was made).</summary>
	public bool Exit()
	{
		return Dirty && !Confirmed;
	}

	/// <summary>Moves on when the page is complete. Returns true when the window should close with "make the report".</summary>
	public bool TryNext(out bool finished)
	{
		finished = false;
		Problem = null;
		ProblemKey = "";
		if (Page == EnvPage.Place)
		{
			EnvSiteInputs s = Site;
			s.Options = Options;
			EnvPlaceResult r = EnvPlaceResolver.Resolve(s);
			if (r.Error != null)
			{
				Problem = r.Error;
				return false;
			}
			if (r.NeedsSearch && EnvConsent.Decide(Options) != EnvAccess.Allowed)
			{
				ProblemKey = Options.OfflineMode ? "env.ui.need.search.offline" : "env.ui.need.search.consent";
				return false;
			}
			Page = EnvPage.Data;
			return true;
		}
		if (Page == EnvPage.Data)
		{
			Page = EnvPage.Report;
			return true;
		}
		Confirmed = true;
		finished = true;
		return true;
	}

	/// <summary>The topics that a run with these settings asks of the online services.</summary>
	public IReadOnlyList<EnvTopic> Topics()
	{
		List<EnvTopic> t = new List<EnvTopic>();
		if (Options.PlaceMode == EnvPlaceMode.ByName)
		{
			t.Add(EnvTopic.Place);
		}
		if (Options.IncludeElevation && Options.ElevationMode == EnvElevationMode.Auto)
		{
			t.Add(EnvTopic.Elevation);
		}
		if (Options.IncludeWeather)
		{
			t.Add(EnvTopic.Weather);
		}
		if (Options.IncludeClimate)
		{
			t.Add(EnvTopic.Climate);
		}
		if (Options.IncludeSoil)
		{
			t.Add(EnvTopic.Soil);
		}
		if (Options.IncludeHazards)
		{
			t.Add(EnvTopic.Hazards);
		}
		return t;
	}

	public EnvPlan Plan(bool french)
	{
		IReadOnlyList<EnvTopic> topics = Topics();
		return new EnvPlan
		{
			Access = EnvConsent.Decide(Options),
			Topics = topics,
			Providers = EnvNetworkStatement.ProvidersFor(topics),
			Statement = EnvNetworkStatement.Build(topics, Options.PrivacyDecimals, Options.CacheFolder, french)
		};
	}

	/// <summary>One line on page 3: what will happen when the report is made.</summary>
	public string PlanLine(bool french)
	{
		EnvPlan p = Plan(french);
		EnvFormat f = new EnvFormat(french, Options.Units);
		if (p.Providers.Count == 0)
		{
			return f.T("env.ui.plan.local");
		}
		if (p.Access == EnvAccess.Offline)
		{
			return f.T("env.ui.plan.offline");
		}
		if (p.Access == EnvAccess.NoConsent)
		{
			return f.T("env.ui.plan.noconsent");
		}
		return f.F("env.ui.plan.online", p.Providers.Count, string.Join(", ", p.Providers.Select((EnvProvider x) => x.Host).Distinct().OrderBy((string h) => h, StringComparer.Ordinal)));
	}

	/// <summary>The place and zone as far as they can be told without the network (used for the live line of page 1).</summary>
	public string LiveSummary(bool french, DateTime utcNow)
	{
		EnvFormat f = new EnvFormat(french, Options.Units);
		EnvSiteInputs s = Site;
		s.Options = Options;
		EnvPlaceResult r = EnvPlaceResolver.Resolve(s);
		if (r.Error != null)
		{
			return EnvMessages.Format(r.Error, french);
		}
		if (r.NeedsSearch)
		{
			return f.F("env.ui.live.search", r.SearchText);
		}
		EnvPlace p = r.Place;
		SiteClock c = EnvTimezone.Resolve(p, Options.TimeZone, "", s.DocumentTimeZone, utcNow);
		return f.F("env.ui.live.place", f.Latitude(p.Latitude), f.Longitude(p.Longitude), c.ZoneId, c.OffsetText, f.T("env.place.src." + p.Source));
	}

	/// <summary>Names of the fields shown on page 1 for a place mode.</summary>
	public static IReadOnlyList<string> PlaceFields(EnvPlaceMode mode)
	{
		switch (mode)
		{
		case EnvPlaceMode.Manual:
			return new[] { "PlaceMode", "Latitude", "Longitude", "ElevationMode", "ElevationM", "TimeZone" };
		case EnvPlaceMode.ByName:
			return new[] { "PlaceMode", "PlaceName", "ElevationMode", "ElevationM", "TimeZone" };
		default:
			return new[] { "PlaceMode", "ElevationMode", "ElevationM", "TimeZone" };
		}
	}

	/// <summary>Whether the elevation field is shown (only for a typed elevation).</summary>
	public static bool ShowElevation(EnvOptions o)
	{
		return o.ElevationMode == EnvElevationMode.Manual;
	}

	public static readonly string[] DataFields = { "IncludeElevation", "IncludeWeather", "IncludeClimate", "IncludeSoil", "IncludeHazards", "OnlineConsent", "AutoFetch", "OfflineMode", "PrivacyDecimals", "Units" };

	public static readonly string[] ReportFields = { "ReportFormat", "OpenReport", "StoreInDocument", "AddNoteToModel" };

	/// <summary>The settings of the "more settings" panel (searchable): everything that is not already on a page.</summary>
	public static IReadOnlyList<string> AdvancedPaths()
	{
		string[] onPages = PlaceFields(EnvPlaceMode.Auto).Concat(PlaceFields(EnvPlaceMode.Manual)).Concat(PlaceFields(EnvPlaceMode.ByName)).Concat(DataFields).Concat(ReportFields).ToArray();
		return typeof(EnvOptions).GetProperties().Select((System.Reflection.PropertyInfo p) => p.Name).Where((string n) => !onPages.Contains(n)).Select((string n) => "Env." + n).ToList();
	}

	/// <summary>The time zones to offer: the zone of the place first, then the nearest known places (an empty first entry means "choose for me").</summary>
	public static IReadOnlyList<string> ZoneChoices(double latitude, double longitude)
	{
		List<string> list = new List<string>();
		Terra.Sun.ZoneChoice c = Terra.Sun.TimeZoneDb.Choose(latitude, longitude, null);
		if (c.Zone != null)
		{
			list.Add(c.Zone.Id);
		}
		foreach (Terra.Sun.ZoneAnchor a in Terra.Sun.TimeZoneDb.Anchors.OrderBy((Terra.Sun.ZoneAnchor x) => HazardAnalysis.DistanceKm(latitude, longitude, x.Latitude, x.Longitude)).Take(12))
		{
			if (!list.Contains(a.Id))
			{
				list.Add(a.Id);
			}
		}
		return list;
	}
}

/// <summary>What TerrainEnvCache does with the saved answers of the online services.</summary>
public enum EnvCacheAction
{
	Show,
	Clear,
	Open,
}
