using System;

namespace Terra.IO.Download;

public sealed class IgnImageryOptions
{
	public string WmsUrl { get; set; } = "https://data.geopf.fr/wms-r/wms";


	public string Layer { get; set; } = "ORTHOIMAGERY.ORTHOPHOTOS";


	public string Style { get; set; } = "";


	public string Crs { get; set; } = "EPSG:2154";


	public string Format { get; set; } = "image/png";


	public string Version { get; set; } = "1.3.0";


	public double Resolution { get; set; } = 0.5;


	public int MarginPixels { get; set; } = 1;


	public int MaxTileSize { get; set; } = 4096;


	public long AssembleMaxPixels { get; set; } = 16000000L;


	public int MaxRequests { get; set; } = 100;


	public string? CacheDir { get; set; }

	public bool Offline { get; set; }

	public bool AllowInsecureHttp { get; set; }

	public bool UseCapabilities { get; set; } = true;


	public double MaxRequestsPerSecond { get; set; } = 0.8;


	public int MaxAttempts { get; set; } = 4;


	public TimeSpan BackoffBase { get; set; } = TimeSpan.FromSeconds(2.0);


	public TimeSpan BackoffMax { get; set; } = TimeSpan.FromSeconds(60.0);


	public string UserAgent { get; set; } = "TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (IGN imagery, opt-in; contact: see plug-in about box)";


	public string Attribution { get; set; } = "IGN - BD ORTHO (Geoplateforme)";


	public string Licence { get; set; } = "Licence Ouverte / Etalab 2.0";

}
