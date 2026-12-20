using System;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public sealed class GeocoderOptions
{
	public const string AttributionText = "Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright)";

	public bool OnlineLookupEnabled { get; set; }

	public string BaseUrl { get; set; } = "https://nominatim.openstreetmap.org";


	public string UserAgent { get; set; } = "TerrainBuilder/1.0 (Rhino plug-in; OpenStreetMap Nominatim place search)";


	public TimeSpan MinInterval { get; set; } = TimeSpan.FromSeconds(1.0);


	public int MaxResults { get; set; } = 5;


	public string CountryCodes { get; set; } = "fr";


	public string AcceptLanguage { get; set; } = "fr,en";


	public Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;


	public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (TimeSpan t, CancellationToken ct) => Task.Delay(t, ct);

}
