namespace Terra.Core;

/// <summary>Where the place of a sun study comes from.</summary>
public enum SunPlaceMode
{
	/// <summary>From the document: the Earth anchor of the Rhino file, else the position stamped by a Terrain Builder model.</summary>
	Auto,
	/// <summary>The latitude, longitude and elevation typed in the settings.</summary>
	Manual,
}

/// <summary>Where the direction of true north in the model comes from.</summary>
public enum SunNorthMode
{
	/// <summary>From the document: the Earth anchor's north, else the rotation and grid convergence of a Terrain Builder model, else the model +Y axis.</summary>
	Auto,
	/// <summary>The angle typed in the settings.</summary>
	Manual,
}

/// <summary>Which faces a sun-hours study measures.</summary>
public enum SunSurfaces
{
	Facades,
	Upward,
	All,
}

/// <summary>The renderer that makes the pictures of a light series (ADD3, fix round O).</summary>
public enum SunSeriesRenderer
{
	/// <summary>The renderer of the Rhino document (Render command, then the render window is saved).</summary>
	Rhino,
	/// <summary>The Terra path tracer (CPU): no Rhino renderer, plug-in or licence is needed; the sky and sun are those of the place and the moment, trees and snow follow the season.</summary>
	Terra
}

/// <summary>How the pictures of a light series are chosen (mirrors Terra.Sun.SeriesKind).</summary>
public enum SunSeriesKind
{
	DayStory,
	EqualSteps,
	EveryMinutes,
	ClockTimes,
	FourSeasons,
	TwelveMonths,
}

/// <summary>How the sky is flattened in a sun path diagram (mirrors Terra.Sun.SkyProjection).</summary>
public enum SunProjection
{
	Stereographic,
	Equidistant,
	Orthographic,
}

/// <summary>Whether the sun path diagram is drawn flat on the ground plane or as a dome in the air.</summary>
public enum SunPathStyle
{
	Flat,
	Dome,
}

/// <summary>Settings of the sun and shadow tools (TerrainSun, TerrainSunStudy, TerrainSunSeries).</summary>
public sealed class SunOptions
{
	public SunPlaceMode PlaceMode { get; set; }

	/// <summary>Degrees north, used when PlaceMode is Manual.</summary>
	public double Latitude { get; set; }

	/// <summary>Degrees east, used when PlaceMode is Manual.</summary>
	public double Longitude { get; set; }

	/// <summary>Height above sea level in metres, used when PlaceMode is Manual.</summary>
	public double ElevationM { get; set; }

	/// <summary>IANA time zone such as Europe/Zurich or America/Santiago, or a fixed offset such as UTC+05:30. Empty chooses the zone nearest to the place.</summary>
	public string TimeZone { get; set; } = "";

	public SunNorthMode NorthMode { get; set; }

	/// <summary>Counter-clockwise angle in degrees from the model +Y axis to true north, used when NorthMode is Manual.</summary>
	public double NorthAngleDeg { get; set; }

	/// <summary>Day of the study as yyyy-mm-dd; empty or "today" means the current date of the computer.</summary>
	public string Date { get; set; } = "";

	/// <summary>Clock time of TerrainSun as HH:mm on the 24 hour clock of the time zone.</summary>
	public string Time { get; set; } = "12:00";

	/// <summary>First day of a sun-hours study as yyyy-mm-dd; empty uses the study day only.</summary>
	public string FirstDate { get; set; } = "";

	/// <summary>Last day of a sun-hours study as yyyy-mm-dd; empty uses the first day only.</summary>
	public string LastDate { get; set; } = "";

	/// <summary>Use every n-th day of the study period.</summary>
	public int DayStride { get; set; } = 1;

	/// <summary>Minutes between the Sun positions of a study.</summary>
	public double StepMinutes { get; set; } = 10.0;

	/// <summary>The Sun counts only above this elevation in degrees.</summary>
	public double MinElevationDeg { get; set; }

	/// <summary>Start of the daily window of a study, hour of the day on the local clock.</summary>
	public double FromHour { get; set; }

	/// <summary>End of the daily window of a study, hour of the day on the local clock.</summary>
	public double ToHour { get; set; } = 24.0;

	public SunSurfaces Surfaces { get; set; }

	/// <summary>Distance between measuring points on the faces in model units; 0 chooses it from the size of the model.</summary>
	public double SampleSpacing { get; set; }

	/// <summary>Size of the cells of a ground shadow map in model units; 0 chooses it from the size of the model.</summary>
	public double CellSize { get; set; }

	/// <summary>Sub-samples per cell side of a ground shadow map: more gives softer, more exact edges.</summary>
	public int Supersample { get; set; } = 2;

	public SunProjection Projection { get; set; }

	public SunPathStyle PathStyle { get; set; }

	/// <summary>Draw the lines of constant clock hour in the sun path diagram.</summary>
	public bool HourLines { get; set; } = true;

	public SunSeriesKind SeriesKind { get; set; }

	/// <summary>Number of pictures of an EqualSteps series.</summary>
	public int SeriesCount { get; set; } = 8;

	/// <summary>Minutes between the pictures of an EveryMinutes series.</summary>
	public double SeriesMinutes { get; set; } = 60.0;

	/// <summary>Clock times of a ClockTimes series, separated by commas, for example 09:00,12:00,18:30.</summary>
	public string SeriesTimes { get; set; } = "09:00,12:00,15:00,18:00";

	/// <summary>Which renderer makes the pictures of a series: the one of Rhino (default) or the Terra path tracer, which works without Rhino's own renderer.</summary>
	public SunSeriesRenderer SeriesRenderer { get; set; }

	/// <summary>Width in pixels of the pictures of a series.</summary>
	public int ImageWidth { get; set; } = 1600;

	/// <summary>Height in pixels of the pictures of a series.</summary>
	public int ImageHeight { get; set; } = 900;

	/// <summary>Move the Rhino sun to the studied moment so that shaded and rendered views show it.</summary>
	public bool ApplyToRhinoSun { get; set; } = true;
}
