using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Sun;

/// <summary>What the user wants to do with the sun.</summary>
public enum SunAction
{
	/// <summary>Move the Rhino sun to the chosen moment and say where it is.</summary>
	SetSun,
	/// <summary>Draw the sun path diagram of the year at the place.</summary>
	Path,
	/// <summary>Shadows at the chosen moment on the ground and on the model.</summary>
	Shadows,
	/// <summary>Hours of direct sun on the faces over a day or a period.</summary>
	Hours,
	/// <summary>A series of pictures in natural light through a day or a year.</summary>
	Series,
	/// <summary>Put the Rhino sun back as it was before the plug-in first moved it.</summary>
	Restore,
}

/// <summary>The pages of the sun dialog.</summary>
public enum SunPage
{
	PlaceAndTime = 0,
	Action = 1,
	Details = 2,
}

/// <summary>The flow of the sun dialog without any user-interface code: which page, what is allowed next, which fields each action needs, and the live summary line. The dialog only shows it.</summary>
public sealed class SunWizardModel
{
	public SunOptions Options { get; }
	public SunAction Action { get; set; } = SunAction.SetSun;
	public SunPage Page { get; private set; } = SunPage.PlaceAndTime;
	/// <summary>The last problem found by <see cref="TryNext"/>.</summary>
	public Msg Problem { get; private set; }
	/// <summary>Today on the computer; settable so that tests are deterministic.</summary>
	public DateTime Today { get; set; } = DateTime.Today;

	public SunWizardModel(SunOptions options)
	{
		Options = options ?? throw new ArgumentNullException("options");
	}

	/// <summary>Option names of the first page.</summary>
	public static readonly IReadOnlyList<string> PlaceAndTimeFields = new[] { "PlaceMode", "Latitude", "Longitude", "ElevationM", "TimeZone", "NorthMode", "NorthAngleDeg", "Date", "Time" };

	/// <summary>Option names of the third page for an action.</summary>
	public static IReadOnlyList<string> DetailFields(SunAction a)
	{
		switch (a)
		{
			case SunAction.SetSun: return new[] { "ApplyToRhinoSun" };
			case SunAction.Path: return new[] { "PathStyle", "Projection", "HourLines" };
			case SunAction.Shadows: return new[] { "CellSize", "Supersample" };
			case SunAction.Hours: return new[] { "FirstDate", "LastDate", "DayStride", "StepMinutes", "MinElevationDeg", "FromHour", "ToHour", "Surfaces", "SampleSpacing" };
			case SunAction.Restore: return new string[0];
			default: return new[] { "SeriesKind", "SeriesCount", "SeriesMinutes", "SeriesTimes", "SeriesRenderer", "ImageWidth", "ImageHeight" };
		}
	}

	/// <summary>For a series kind, the options that matter (the others are hidden in the dialog).</summary>
	public static IReadOnlyList<string> SeriesFieldsFor(SunSeriesKind k)
	{
		switch (k)
		{
			case SunSeriesKind.EqualSteps: return new[] { "SeriesKind", "SeriesCount", "SeriesRenderer", "ImageWidth", "ImageHeight" };
			case SunSeriesKind.EveryMinutes: return new[] { "SeriesKind", "SeriesMinutes", "SeriesRenderer", "ImageWidth", "ImageHeight" };
			case SunSeriesKind.ClockTimes: return new[] { "SeriesKind", "SeriesTimes", "SeriesRenderer", "ImageWidth", "ImageHeight" };
			default: return new[] { "SeriesKind", "SeriesRenderer", "ImageWidth", "ImageHeight" };
		}
	}

	/// <summary>Options shown for the manual place and north (hidden when Auto).</summary>
	public bool PlaceFieldsVisible => Options.PlaceMode == SunPlaceMode.Manual;
	public bool NorthFieldVisible => Options.NorthMode == SunNorthMode.Manual;

	/// <summary>True when Back does something.</summary>
	public bool CanBack => Page != SunPage.PlaceAndTime;

	/// <summary>The resource key of the main button: "Next" until the last page, then the name of the action.</summary>
	public string NextKey => (Page == SunPage.Details || (Page == SunPage.Action && Action == SunAction.Restore)) ? "sun.ui.run." + Action.ToString().ToLowerInvariant() : "sun.ui.next";

	public void Back()
	{
		Problem = null;
		if (Page != SunPage.PlaceAndTime)
		{
			Page = (SunPage)((int)Page - 1);
		}
	}

	/// <summary>Moves on when the current page is valid. Returns false and sets <see cref="Problem"/> otherwise. On the last page it returns true without moving: the caller then runs the action.</summary>
	public bool TryNext(out bool finished)
	{
		finished = false;
		Problem = Action == SunAction.Restore && Page != SunPage.PlaceAndTime ? null : Check(Page);
		if ((object)Problem != null)
		{
			return false;
		}
		if (Page == SunPage.Details || (Page == SunPage.Action && Action == SunAction.Restore))
		{
			finished = true;
			return true;
		}
		Page = (SunPage)((int)Page + 1);
		return true;
	}

	private Msg Check(SunPage page)
	{
		if (page == SunPage.PlaceAndTime)
		{
			if (Options.PlaceMode == SunPlaceMode.Manual && (double.IsNaN(Options.Latitude) || double.IsNaN(Options.Longitude) || Math.Abs(Options.Latitude) > 90.0 || Math.Abs(Options.Longitude) > 180.0))
			{
				return SunMessages.E1104();
			}
			if (!string.IsNullOrWhiteSpace(Options.TimeZone) && TimeZoneDb.Find(Options.TimeZone) == null)
			{
				return SunMessages.E1105("Sun.TimeZone", Options.TimeZone);
			}
			SunInput.Parsed p = SunInput.Read(new SunOptions { Date = Options.Date, Time = Options.Time, SeriesTimes = Options.SeriesTimes }, Today);
			return p.Error;
		}
		if (page == SunPage.Details)
		{
			SunInput.Parsed p = SunInput.Read(Options, Today);
			if (p.Error != null)
			{
				return p.Error;
			}
		}
		return null;
	}

	/// <summary>A one-line description of the sun at the dialog's date and time, for the live readout; the text of the problem when something is wrong.</summary>
	public string LiveSummary(SiteInputs site, bool french)
	{
		SunSite s = SunSiteResolver.Resolve(site);
		if (!s.Ok)
		{
			return s.Error.ToString();
		}
		SunInput.Parsed p = SunInput.Read(Options, Today);
		if (!p.Ok)
		{
			return p.Error.ToString();
		}
		DateTime local = p.Date.AddMinutes(p.TimeMinutes);
		SunPosition pos = Solar.AtLocal(s.Observer, s.Zone, local);
		SunDay day = SunEvents.ForDay(s.Observer, s.Zone, p.Date);
		return SunReport.Position(s, local, pos, french) + "\n" + SunReport.Day(day, french);
	}

	/// <summary>Zone names for the drop-down: the zones nearest to the place first (closest 12), then every other place name alphabetically.</summary>
	public static IReadOnlyList<string> ZoneChoices(double latitude, double longitude)
	{
		var near = TimeZoneDb.Anchors
			.Select(a => new { a.Id, km = TimeZoneDb.DistanceKm(latitude, longitude, a.Latitude, a.Longitude) })
			.OrderBy(x => x.km).ThenBy(x => x.Id, StringComparer.Ordinal)
			.Select(x => x.Id).Distinct().Take(12).ToList();
		var rest = TimeZoneDb.PlaceIds.Where(id => !near.Contains(id));
		return near.Concat(rest).ToList();
	}
}
