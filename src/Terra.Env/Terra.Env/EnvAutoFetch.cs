using System;
using Terra.Core;

namespace Terra.Env;

/// <summary>What the site data does after a build.</summary>
public enum AutoFetchStep
{
	/// <summary>The setting is off: nothing happens.</summary>
	Off,
	/// <summary>Offline mode is on: the internet is not used (saved copies are used when the report is run by hand).</summary>
	SkipOffline,
	/// <summary>The build did not succeed: there is no site to report on.</summary>
	SkipBuildFailed,
	/// <summary>The model has no known place: nothing to fetch for (W1191).</summary>
	SkipNoPlace,
	/// <summary>The same site was already fetched in this session with the same settings.</summary>
	SkipDone,
	/// <summary>The person chose "not now" in this session.</summary>
	SkipNotNow,
	/// <summary>The setting is on but the internet was never allowed: ask once, with the statement of what is contacted.</summary>
	NeedsConsent,
	/// <summary>Fetch and write the report now.</summary>
	Run
}

/// <summary>The state of the automatic fetch during one Rhino session.</summary>
public sealed class AutoFetchSession
{
	public string LastKey { get; set; } = "";

	/// <summary>The person answered "not now": do not ask again until Rhino is restarted (the settings are untouched).</summary>
	public bool NotNow { get; set; }
}

public sealed class AutoFetchDecision
{
	public AutoFetchStep Step { get; set; }

	public EnvPlace Place { get; set; }

	public string Key { get; set; } = "";

	public Msg Message { get; set; }
}

/// <summary>
/// Site data fetched automatically after a build (M3.a, ADD8). Nothing goes on the network unless the person agreed: the setting <c>Env.AutoFetch</c> is off by default, turning it on asks once (with the list of services that are contacted and what is sent),
/// the answer is remembered in the settings <c>Env.AutoFetch</c> and <c>Env.OnlineConsent</c>, both visible and revocable in Settings, and offline mode overrides both. This class decides; the Rhino shell asks and runs.
/// </summary>
public static class EnvAutoFetch
{
	public static AutoFetchDecision Decide(EnvOptions o, EnvSiteInputs site, AutoFetchSession session, bool buildSucceeded)
	{
		AutoFetchDecision d = new AutoFetchDecision();
		if (o == null || !o.AutoFetch)
		{
			d.Step = AutoFetchStep.Off;
			return d;
		}
		if (o.OfflineMode)
		{
			d.Step = AutoFetchStep.SkipOffline;
			return d;
		}
		if (!buildSucceeded)
		{
			d.Step = AutoFetchStep.SkipBuildFailed;
			return d;
		}
		EnvPlaceResult r = EnvPlaceResolver.Resolve(site);
		if (!r.Ok)
		{
			d.Step = AutoFetchStep.SkipNoPlace;
			d.Message = EnvAutoMessages.AutoFetchNoPlace(r.Error != null ? r.Error.Text : (r.NeedsSearch ? r.SearchText : ""));
			return d;
		}
		d.Place = r.Place;
		d.Key = Key(r.Place, o);
		if (session != null && session.NotNow)
		{
			d.Step = AutoFetchStep.SkipNotNow;
		}
		else if (!o.OnlineConsent)
		{
			d.Step = AutoFetchStep.NeedsConsent;
		}
		else if (session != null && session.LastKey == d.Key)
		{
			d.Step = AutoFetchStep.SkipDone;
		}
		else
		{
			d.Step = AutoFetchStep.Run;
		}
		return d;
	}

	/// <summary>The same site with the same data choices gives the same key (the rounded place and the topics asked for).</summary>
	public static string Key(EnvPlace place, EnvOptions o)
	{
		return place.Latitude.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," + place.Longitude.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "|" + (o.IncludeElevation ? "e" : "-") + (o.IncludeWeather ? "w" : "-") + (o.IncludeClimate ? "c" : "-") + (o.IncludeSoil ? "s" : "-") + (o.IncludeHazards ? "h" : "-");
	}

	/// <summary>The window text: what is contacted and sent, in the language asked. The question is answered Yes (always after a build), Not now (this session) or No (never; the setting is switched off).</summary>
	public static string ConsentText(bool french)
	{
		return (french ? Localization.Table("fr") : Localization.Table("en"))["env.auto.consent"] + "\n\n" + NetworkStatement.Full(french);
	}

	/// <summary>"Yes": both settings stay on and are shown in Settings.</summary>
	public static void Accept(EnvOptions o)
	{
		o.AutoFetch = true;
		o.OnlineConsent = true;
	}

	/// <summary>"No": the automatic fetch is switched off; the permission for the internet is left as it was.</summary>
	public static void Decline(EnvOptions o)
	{
		o.AutoFetch = false;
	}

	/// <summary>Revoking in Settings: the automatic fetch and the permission for the internet both go off.</summary>
	public static void Revoke(EnvOptions o)
	{
		o.AutoFetch = false;
		o.OnlineConsent = false;
	}

	public static void MarkDone(AutoFetchSession session, string key)
	{
		if (session != null)
		{
			session.LastKey = key ?? "";
		}
	}

	/// <summary>The options of the automatic run: a copy of the person's, with the report not thrown at the browser after every build.</summary>
	public static EnvOptions OptionsForRun(EnvOptions o)
	{
		EnvOptions c = new EnvOptions();
		foreach (System.Reflection.PropertyInfo p in typeof(EnvOptions).GetProperties())
		{
			if (p.CanRead && p.CanWrite)
			{
				p.SetValue(c, p.GetValue(o));
			}
		}
		c.OpenReport = false;
		return c;
	}
}
