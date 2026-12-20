using System;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public sealed class GeocoderOptions
{
	public const string AttributionText = "Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright)";

	public bool OnlineLookupEnabled { get; set; }

	/// <summary>Throttle clock and saved answers; null = private to the geocoder. The plug-in passes <see cref="GeocoderState.ProcessWide"/> so the one-request-per-second rule holds across searches.</summary>
	public GeocoderState State { get; set; }

	public string BaseUrl { get; set; } = "https://nominatim.openstreetmap.org";


	public string UserAgent { get; set; } = "TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (Rhino plug-in; OpenStreetMap Nominatim place search)";


	public TimeSpan MinInterval { get; set; } = TimeSpan.FromSeconds(1.0);


	public int MaxResults { get; set; } = 5;


	/// <summary>Comma-separated ISO 3166 alpha-2 codes to restrict the search to; empty = the whole world (no country is preferred).</summary>
	public string CountryCodes { get; set; } = "";


	public string AcceptLanguage { get; set; } = "en";


	public Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;


	public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (TimeSpan t, CancellationToken ct) => Task.Delay(t, ct);

}
