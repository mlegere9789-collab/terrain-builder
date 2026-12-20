using Terra.Core;

namespace Terra.IO.Download;

public static class ImageryMessages
{
	public const string Credit = "IGN - BD ORTHO (Geoplateforme)";

	public const string Licence = "Licence Ouverte / Etalab 2.0";

	public static Msg E620(string what, string ev = "")
	{
		return new Msg("E620", Severity.Block, "The IGN imagery service could not be reached or did not answer: " + what + ".", ev, "Check the network, or switch the IGN imagery off (\"Photos: download IGN France aerial photos (France only)\") and use a photo you already have. Nothing has been changed.");
	}

	public static Msg E621(string what, string ev = "")
	{
		return new Msg("E621", Severity.Block, "The IGN imagery service refused the request: " + what + ".", ev, "Check the layer name (\"Aerial photo layer\"), the resolution and the area. The service's own message is in the details.");
	}

	public static Msg E622(string what)
	{
		return new Msg("E622", Severity.Block, "The IGN imagery for this area is not in the local cache and offline mode is on.", what, "Run once online (without \"Use saved aerial photos only\" / --imagery-offline) to fill the cache, or switch the IGN imagery off.");
	}

	public static Msg E623(string url)
	{
		return new Msg("E623", Severity.Block, "The imagery service address is not safe to use.", url, "Only https addresses are accepted.");
	}

	public static Msg E624(long requests, long limit)
	{
		return new Msg("E624", Severity.Block, $"The area needs {requests} imagery requests (limit {limit}).", "", "Choose a coarser ground resolution (\"Aerial photo sharpness (metres per pixel)\") or a smaller area.");
	}

	public static Msg E625(string what, string ev = "")
	{
		return new Msg("E625", Severity.Block, "The imagery service returned a file that is not the requested picture: " + what + ".", ev, "The file was discarded. Try again later.");
	}

	public static Msg W626()
	{
		return new Msg("W626", Severity.Warn, "The imagery service has no picture for this area (it returned a blank image); the terrain keeps its elevation colours.", "", "The orthophotographs cover France except restricted zones; check the area.");
	}

	public static Msg W627(string requested, string native)
	{
		return new Msg("W627", Severity.Warn, $"The requested resolution {requested} m per pixel is finer than the {native} m of the source images; the service enlarges them.", "", "Use 0.2 m per pixel or coarser for no enlargement.");
	}

	public static Msg I628(long requests, long cached, long pixels)
	{
		return new Msg("I628", Severity.Info, $"IGN imagery: {requests} request(s), {cached} from the local cache, {pixels} pixels.", "", "Data credit: IGN - BD ORTHO (Geoplateforme), Licence Ouverte / Etalab 2.0.");
	}

	public static Msg E629(string crs)
	{
		return new Msg("E629", Severity.Block, "The IGN imagery is requested in Lambert-93 (EPSG:2154) but the elevation data is in " + crs + ".", "", "Use a photo with a world file instead, or switch the IGN imagery off.");
	}

	/// <summary>The imagery service address is not on the national mapping agency's geoplatform.</summary>
	public static Msg E1121(string url)
	{
		return new Msg("E1121", Severity.Block, "The imagery service address is not one this plug-in is allowed to contact.", url, "Leave the service address empty to use the default, or use an https address on the geoplatform.");
	}
}
