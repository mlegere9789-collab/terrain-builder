namespace Terra.Core;

/// <summary>Where the place of a site report comes from.</summary>
public enum EnvPlaceMode
{
	/// <summary>From the document: the Earth anchor of the Rhino file, else the position stamped by a Terrain Builder model.</summary>
	Auto,
	/// <summary>The latitude and longitude typed in the settings.</summary>
	Manual,
	/// <summary>A place name or coordinates typed as text ("Kyoto, Japan", "47.37, 8.54"); a name needs the online place search.</summary>
	ByName,
}

/// <summary>How an elevation is chosen.</summary>
public enum EnvElevationMode
{
	/// <summary>From the Earth anchor of the document when it has one, else from the elevation service (or the saved copy of it).</summary>
	Auto,
	/// <summary>The elevation typed in the settings.</summary>
	Manual,
}

/// <summary>Units the report is written in. Data is always kept in SI units; this only changes what is printed.</summary>
public enum EnvUnits
{
	Metric,
	Imperial,
}

/// <summary>Which files a site report writes.</summary>
public enum EnvReportFormat
{
	Html,
	Text,
	Json,
	/// <summary>Html, text, json and the monthly table as csv.</summary>
	All,
}

/// <summary>Settings of the site data and report tools (TerrainReport, terra env). Nothing here names a country: the place always comes from the document or from what the person types.</summary>
public sealed class EnvOptions
{
	/// <summary>The person agreed that Terrain Builder may contact the online services named in the consent text. Nothing goes on the network while this is off.</summary>
	public bool OnlineConsent { get; set; }

	/// <summary>Work only from the copies saved on this computer; overrides the consent.</summary>
	public bool OfflineMode { get; set; }

	/// <summary>
	/// Fetch the site data (soil, weather, climate, hazards, time zone) and write the site report right after each successful build, without running TerrainReport.
	/// Off until the person agrees once (the window that asks sets this and <see cref="OnlineConsent"/>; both stay visible in the settings and can be switched off there).
	/// </summary>
	public bool AutoFetch { get; set; }

	public EnvPlaceMode PlaceMode { get; set; }

	/// <summary>Degrees north, used when PlaceMode is Manual.</summary>
	public double Latitude { get; set; }

	/// <summary>Degrees east, used when PlaceMode is Manual.</summary>
	public double Longitude { get; set; }

	/// <summary>A place name ("Valparaiso, Chile") or coordinates as text, used when PlaceMode is ByName.</summary>
	public string PlaceName { get; set; } = "";

	public EnvElevationMode ElevationMode { get; set; }

	/// <summary>Height above sea level in metres, used when ElevationMode is Manual.</summary>
	public double ElevationM { get; set; }

	/// <summary>IANA time zone such as Africa/Nairobi or a fixed offset such as UTC+05:30. Empty takes the zone the weather service names, else the zone nearest to the place.</summary>
	public string TimeZone { get; set; } = "";

	public bool IncludeElevation { get; set; } = true;

	public bool IncludeWeather { get; set; } = true;

	public bool IncludeClimate { get; set; } = true;

	public bool IncludeSoil { get; set; } = true;

	public bool IncludeHazards { get; set; } = true;

	/// <summary>Years of daily history that the climate normals are made from (ending with the last complete year).</summary>
	public int NormalsYears { get; set; } = 10;

	/// <summary>Days of weather forecast in the report.</summary>
	public int ForecastDays { get; set; } = 7;

	/// <summary>Base temperature of heating and cooling degree days, in degrees Celsius.</summary>
	public double BaseTempC { get; set; } = 18.0;

	/// <summary>Distance within which earthquakes of the catalogue are counted, in kilometres.</summary>
	public double SeismicRadiusKm { get; set; } = 100.0;

	/// <summary>Smallest earthquake magnitude that is counted.</summary>
	public double SeismicMinMagnitude { get; set; } = 4.5;

	/// <summary>Years of earthquake catalogue that are counted.</summary>
	public int SeismicYears { get; set; } = 30;

	/// <summary>Decimals of the latitude and longitude that are sent to the online services (2 is about 1.1 km, 0 is about 111 km). Coarser coordinates reveal less about the site.</summary>
	public int PrivacyDecimals { get; set; } = 2;

	public EnvUnits Units { get; set; }

	public EnvReportFormat ReportFormat { get; set; }

	/// <summary>Folder of the saved copies of online answers; empty uses the default folder of the user profile.</summary>
	[JobPath]
	public string CacheFolder { get; set; } = "";

	/// <summary>Largest size of the saved copies, in megabytes; the oldest are removed beyond it.</summary>
	public int CacheMaxMb { get; set; } = 200;

	/// <summary>Ask the online services again even when a fresh saved copy exists.</summary>
	public bool RefreshData { get; set; }

	/// <summary>Seconds to wait for one online answer.</summary>
	public int TimeoutSeconds { get; set; } = 20;

	/// <summary>Where reports are written; empty puts them next to the Rhino file (or in the temporary folder for an unsaved file).</summary>
	[JobPath]
	public string ReportFolder { get; set; } = "";

	/// <summary>Open the HTML report in the browser when it is written.</summary>
	public bool OpenReport { get; set; } = true;

	/// <summary>Keep a short summary of the site (place, time zone, climate zone) in the Rhino file so that other tools can use it.</summary>
	public bool StoreInDocument { get; set; } = true;

	/// <summary>Add a text note with the summary to the model, on its own layer.</summary>
	public bool AddNoteToModel { get; set; }
}
