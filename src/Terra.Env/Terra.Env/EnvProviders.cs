using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Env;

/// <summary>What a site data topic is about. Each provider serves one topic.</summary>
public enum EnvTopic
{
	/// <summary>Finding a place by its name.</summary>
	Place,
	Elevation,
	Weather,
	Climate,
	Soil,
	Hazards,
}

/// <summary>What leaves the computer in a request to a provider.</summary>
public enum EnvSends
{
	/// <summary>The latitude and longitude of the site, rounded.</summary>
	Coordinates,
	/// <summary>The latitude and longitude of the site, rounded, and the elevation when it is known.</summary>
	CoordinatesElevation,
	/// <summary>The place name the person typed (no coordinates).</summary>
	PlaceText,
}

/// <summary>One online data service: where it is, what it is for, what is sent to it and under which licence its answers may be used. The consent text, the report credits and the documentation are all generated from these records.</summary>
public sealed class EnvProvider
{
	public string Id { get; set; } = "";

	public string Name { get; set; } = "";

	public EnvTopic Topic { get; set; }

	/// <summary>The only host the provider is contacted at (https, port 443).</summary>
	public string Host { get; set; } = "";

	/// <summary>Requests must go to a path that starts with this.</summary>
	public string PathPrefix { get; set; } = "/";

	public EnvSends Sends { get; set; }

	public string PurposeEn { get; set; } = "";

	public string PurposeFr { get; set; } = "";

	/// <summary>A condition of use the person should know (for example "free for non-commercial use only"); empty when there is none.</summary>
	public string UseNoteEn { get; set; } = "";

	public string UseNoteFr { get; set; } = "";

	public string Licence { get; set; } = "";

	public string LicenceUrl { get; set; } = "";

	/// <summary>The credit line printed in reports (taken from the provider's own terms).</summary>
	public string Credit { get; set; } = "";

	public string TermsUrl { get; set; } = "";

	/// <summary>Smallest time between two requests to this host.</summary>
	public int MinIntervalMs { get; set; } = 1000;

	/// <summary>How long a saved answer counts as fresh.</summary>
	public int FreshHours { get; set; } = 24;

	/// <summary>Largest answer accepted, in bytes.</summary>
	public long MaxBytes { get; set; } = 16L * 1024 * 1024;

	/// <summary>"" = the address and the shape of the answer come from the provider's public documentation and were not called by the builder; otherwise a date and what was called.</summary>
	public string Checked { get; set; } = "";

	/// <summary>True when the data covers the whole Earth (false: only some regions; the report then says what is covered).</summary>
	public bool Global { get; set; } = true;

	/// <summary>The documented example of a request (for the documentation; never sent as is).</summary>
	public string ExampleUrl { get; set; } = "";

	public string Purpose(bool french)
	{
		return french ? PurposeFr : PurposeEn;
	}

	public string UseNote(bool french)
	{
		return french ? UseNoteFr : UseNoteEn;
	}
}

/// <summary>
/// The services Terrain Builder may contact for site data. Every network call of the module goes through <see cref="EnvClient"/>, which only
/// lets a request through when its host and path belong to a provider listed here.
/// </summary>
public static class EnvProviderRegistry
{
	private static readonly object Lock = new object();

	private static readonly List<EnvProvider> Extra = new List<EnvProvider>();

	/// <summary>The built-in providers: Open-Meteo (forecast, archive, elevation), OpenStreetMap Nominatim (place search, the same service the place module uses), ISRIC SoilGrids and the USGS earthquake catalogue.</summary>
	public static readonly IReadOnlyList<EnvProvider> Builtin = new List<EnvProvider>
	{
		new EnvProvider
		{
			Id = "open-meteo-forecast",
			Name = "Open-Meteo forecast",
			Topic = EnvTopic.Weather,
			Host = "api.open-meteo.com",
			PathPrefix = "/v1/forecast",
			Sends = EnvSends.CoordinatesElevation,
			PurposeEn = "current weather and the forecast for the next days",
			PurposeFr = "la météo actuelle et les prévisions des prochains jours",
			UseNoteEn = "The free service is for non-commercial use; commercial use needs a subscription from Open-Meteo.",
			UseNoteFr = "Le service gratuit est réservé à un usage non commercial ; un usage commercial demande un abonnement auprès d'Open-Meteo.",
			Licence = "CC BY 4.0",
			LicenceUrl = "https://open-meteo.com/en/license",
			Credit = "Weather data by Open-Meteo.com (CC BY 4.0)",
			TermsUrl = "https://open-meteo.com/en/terms",
			MinIntervalMs = 1000,
			FreshHours = 1,
			MaxBytes = 4L * 1024 * 1024,
			ExampleUrl = "https://api.open-meteo.com/v1/forecast?latitude=52.09&longitude=5.12&current=temperature_2m&daily=temperature_2m_max&timezone=auto"
		},
		new EnvProvider
		{
			Id = "open-meteo-archive",
			Name = "Open-Meteo historical weather (ERA5)",
			Topic = EnvTopic.Climate,
			Host = "archive-api.open-meteo.com",
			PathPrefix = "/v1/archive",
			Sends = EnvSends.CoordinatesElevation,
			PurposeEn = "daily weather of past years, from which the climate of the site is worked out",
			PurposeFr = "la météo quotidienne des années passées, dont on déduit le climat du site",
			UseNoteEn = "The free service is for non-commercial use; commercial use needs a subscription from Open-Meteo. The values are model reanalysis on a grid of about 9 to 25 km (ERA5), not measurements at the site.",
			UseNoteFr = "Le service gratuit est réservé à un usage non commercial ; un usage commercial demande un abonnement auprès d'Open-Meteo. Les valeurs sont une réanalyse de modèle sur une grille d'environ 9 à 25 km (ERA5), pas des mesures sur le site.",
			Licence = "CC BY 4.0; ERA5 under the Copernicus licence",
			LicenceUrl = "https://open-meteo.com/en/license",
			Credit = "Weather data by Open-Meteo.com (CC BY 4.0). Contains modified Copernicus Climate Change Service information (ERA5)",
			TermsUrl = "https://open-meteo.com/en/terms",
			MinIntervalMs = 1000,
			FreshHours = 24 * 90,
			MaxBytes = 16L * 1024 * 1024,
			ExampleUrl = "https://archive-api.open-meteo.com/v1/archive?latitude=-33.04&longitude=-71.62&start_date=2015-01-01&end_date=2024-12-31&daily=temperature_2m_max,temperature_2m_min,precipitation_sum&timezone=GMT"
		},
		new EnvProvider
		{
			Id = "open-meteo-elevation",
			Name = "Open-Meteo elevation",
			Topic = EnvTopic.Elevation,
			Host = "api.open-meteo.com",
			PathPrefix = "/v1/elevation",
			Sends = EnvSends.Coordinates,
			PurposeEn = "the height above sea level of the site (Copernicus DEM, 90 m grid)",
			PurposeFr = "l'altitude du site au-dessus du niveau de la mer (Copernicus DEM, grille de 90 m)",
			UseNoteEn = "The free service is for non-commercial use. The value is the height of a 90 m grid cell, not of your terrain model.",
			UseNoteFr = "Le service gratuit est réservé à un usage non commercial. La valeur est celle d'une cellule de 90 m, pas de votre modèle de terrain.",
			Licence = "CC BY 4.0; Copernicus DEM GLO-90",
			LicenceUrl = "https://open-meteo.com/en/license",
			Credit = "Elevation: Copernicus DEM GLO-90 (DLR, Airbus, European Union and ESA) via Open-Meteo.com (CC BY 4.0)",
			TermsUrl = "https://open-meteo.com/en/terms",
			MinIntervalMs = 1000,
			FreshHours = 24 * 365,
			MaxBytes = 64L * 1024,
			ExampleUrl = "https://api.open-meteo.com/v1/elevation?latitude=47.37&longitude=8.54"
		},
		new EnvProvider
		{
			Id = "osm-nominatim",
			Name = "OpenStreetMap Nominatim place search",
			Topic = EnvTopic.Place,
			Host = "nominatim.openstreetmap.org",
			PathPrefix = "/search",
			Sends = EnvSends.PlaceText,
			PurposeEn = "finding a place by its name when it is not in the built-in list",
			PurposeFr = "la recherche d'un lieu par son nom quand il n'est pas dans la liste intégrée",
			UseNoteEn = "A public service with a usage policy: at most one request per second and no bulk use.",
			UseNoteFr = "Un service public avec une politique d'usage : au plus une requête par seconde et pas d'usage en masse.",
			Licence = "ODbL 1.0",
			LicenceUrl = "https://www.openstreetmap.org/copyright",
			Credit = "Place search: \u00A9 OpenStreetMap contributors (ODbL)",
			TermsUrl = "https://operations.osmfoundation.org/policies/nominatim/",
			MinIntervalMs = 1100,
			FreshHours = 24 * 365,
			MaxBytes = 512L * 1024,
			ExampleUrl = "https://nominatim.openstreetmap.org/search?format=jsonv2&q=Kyoto"
		},
		new EnvProvider
		{
			Id = "isric-soilgrids",
			Name = "ISRIC SoilGrids",
			Topic = EnvTopic.Soil,
			Host = "rest.isric.org",
			PathPrefix = "/soilgrids/v2.0/",
			Sends = EnvSends.Coordinates,
			PurposeEn = "the soil at the site: sand, silt and clay, acidity, organic carbon (250 m grid, 0 to 30 cm)",
			PurposeFr = "le sol du site : sable, limon et argile, acidité, carbone organique (grille de 250 m, 0 à 30 cm)",
			UseNoteEn = "A modelled map at 250 m, not a soil survey of your plot: do not use it for foundation or geotechnical design. The service allows only a few requests per minute.",
			UseNoteFr = "Une carte modélisée à 250 m, pas un relevé de votre parcelle : ne l'utilisez pas pour dimensionner des fondations ni pour la géotechnique. Le service n'accepte que quelques requêtes par minute.",
			Licence = "CC BY 4.0",
			LicenceUrl = "https://creativecommons.org/licenses/by/4.0/",
			Credit = "SoilGrids 2.0, ISRIC - World Soil Information (CC BY 4.0)",
			TermsUrl = "https://www.isric.org/explore/soilgrids/faq-soilgrids",
			MinIntervalMs = 12000,
			FreshHours = 24 * 365,
			MaxBytes = 2L * 1024 * 1024,
			ExampleUrl = "https://rest.isric.org/soilgrids/v2.0/properties/query?lon=5.12&lat=52.09&property=clay&depth=0-5cm&value=mean"
		},
		new EnvProvider
		{
			Id = "usgs-earthquakes",
			Name = "USGS earthquake catalogue",
			Topic = EnvTopic.Hazards,
			Host = "earthquake.usgs.gov",
			PathPrefix = "/fdsnws/event/1/",
			Sends = EnvSends.Coordinates,
			PurposeEn = "the earthquakes recorded near the site (the catalogue is generally complete from magnitude 4.5)",
			PurposeFr = "les séismes enregistrés près du site (le catalogue est en général complet à partir de la magnitude 4,5)",
			UseNoteEn = "A history of recorded events, not a seismic hazard map or a design value.",
			UseNoteFr = "Un historique d'événements enregistrés, pas une carte d'aléa sismique ni une valeur de dimensionnement.",
			Licence = "Public domain (U.S. Government work)",
			LicenceUrl = "https://www.usgs.gov/information-policies-and-instructions/copyrights-and-credits",
			Credit = "Earthquake catalogue: U.S. Geological Survey (public domain)",
			TermsUrl = "https://earthquake.usgs.gov/fdsnws/event/1/",
			MinIntervalMs = 1000,
			FreshHours = 24,
			MaxBytes = 16L * 1024 * 1024,
			ExampleUrl = "https://earthquake.usgs.gov/fdsnws/event/1/query?format=geojson&latitude=35&longitude=135.8&maxradiuskm=100&minmagnitude=4.5&starttime=1996-01-01"
		}
	};

	/// <summary>The built-in providers and the ones other modules registered, ordered by id.</summary>
	public static IReadOnlyList<EnvProvider> All()
	{
		lock (Lock)
		{
			return Builtin.Concat(Extra).OrderBy((EnvProvider p) => p.Id, StringComparer.Ordinal).ToList();
		}
	}

	public static EnvProvider Find(string id)
	{
		return All().FirstOrDefault((EnvProvider p) => p.Id == id);
	}

	public static IReadOnlyList<EnvProvider> ForTopic(EnvTopic topic)
	{
		return All().Where((EnvProvider p) => p.Topic == topic).ToList();
	}

	/// <summary>Registers a provider of another module. The id must be new and the host an https host name.</summary>
	public static void Register(EnvProvider provider)
	{
		if (provider == null || string.IsNullOrWhiteSpace(provider.Id) || string.IsNullOrWhiteSpace(provider.Host) || provider.Host.IndexOf('/') >= 0 || provider.Host.IndexOf(':') >= 0)
		{
			throw new ArgumentException("a provider needs an id and a plain host name");
		}
		lock (Lock)
		{
			if (Builtin.Any((EnvProvider p) => p.Id == provider.Id))
			{
				throw new ArgumentException("the id " + provider.Id + " belongs to a built-in provider");
			}
			Extra.RemoveAll((EnvProvider p) => p.Id == provider.Id);
			Extra.Add(provider);
		}
	}

	public static bool Unregister(string id)
	{
		lock (Lock)
		{
			return Extra.RemoveAll((EnvProvider p) => p.Id == id) > 0;
		}
	}

	/// <summary>The provider that owns an address: the host must match exactly and the path must start with the provider's prefix. Null when no provider owns it.</summary>
	public static EnvProvider Owner(Uri url)
	{
		if (url == null || !url.IsAbsoluteUri || url.Scheme != "https" || url.Port != 443 || !string.IsNullOrEmpty(url.UserInfo))
		{
			return null;
		}
		foreach (EnvProvider p in All())
		{
			if (string.Equals(p.Host, url.Host, StringComparison.OrdinalIgnoreCase) && url.AbsolutePath.StartsWith(p.PathPrefix, StringComparison.Ordinal))
			{
				return p;
			}
		}
		return null;
	}
}

/// <summary>Text taken from the string catalog in a chosen language, independent of the interface language of the moment (reports must not depend on it).</summary>
internal static class EnvText
{
	public static string T(string key, bool french)
	{
		IReadOnlyDictionary<string, string> table = Localization.Table(french ? "fr" : "en");
		if (table.TryGetValue(key, out string v) && v.Length > 0)
		{
			return v;
		}
		return Localization.Table("en").TryGetValue(key, out string e) ? e : key;
	}

	public static string F(string key, bool french, params object[] args)
	{
		string[] a = new string[args.Length];
		for (int i = 0; i < args.Length; i++)
		{
			a[i] = Convert.ToString(args[i], CultureInfo.InvariantCulture);
		}
		return string.Format(CultureInfo.InvariantCulture, T(key, french), (object[])a);
	}
}

/// <summary>The sentence that tells the person what going online means, generated from the provider records so that it can never disagree with what the code does.</summary>
public static class EnvNetworkStatement
{
	/// <summary>The providers a set of topics would contact.</summary>
	public static IReadOnlyList<EnvProvider> ProvidersFor(IEnumerable<EnvTopic> topics)
	{
		HashSet<EnvTopic> set = new HashSet<EnvTopic>(topics);
		return EnvProviderRegistry.All().Where((EnvProvider p) => set.Contains(p.Topic)).ToList();
	}

	public static string What(EnvProvider p, int decimals, bool french)
	{
		string km = EnvPlace.PrecisionKm(decimals).ToString(decimals >= 3 ? "0.###" : "0.#", CultureInfo.InvariantCulture);
		switch (p.Sends)
		{
		case EnvSends.PlaceText:
			return EnvText.T("env.net.sends.text", french);
		case EnvSends.CoordinatesElevation:
			return EnvText.F("env.net.sends.coordselev", french, decimals, km);
		default:
			return EnvText.F("env.net.sends.coords", french, decimals, km);
		}
	}

	/// <summary>The full consent text for the topics.</summary>
	public static string Build(IEnumerable<EnvTopic> topics, int decimals, string cacheFolder, bool french)
	{
		IReadOnlyList<EnvProvider> providers = ProvidersFor(topics);
		StringBuilder sb = new StringBuilder();
		sb.Append(EnvText.T("env.net.intro", french)).Append('\n');
		foreach (EnvProvider p in providers)
		{
			sb.Append("- ").Append(p.Name).Append(" (").Append(p.Host).Append("): ").Append(p.Purpose(french)).Append(". ");
			sb.Append(EnvText.T("env.net.sends", french)).Append(' ').Append(What(p, decimals, french)).Append(' ');
			sb.Append(EnvText.F("env.net.licence", french, p.Licence)).Append(' ');
			string note = p.UseNote(french);
			if (note.Length > 0)
			{
				sb.Append(note).Append(' ');
			}
			sb.Append(EnvText.F("env.net.terms", french, p.TermsUrl)).Append('\n');
		}
		if (providers.Count == 0)
		{
			sb.Append(EnvText.T("env.net.none", french)).Append('\n');
		}
		sb.Append(EnvText.T("env.net.nothing", french)).Append('\n');
		sb.Append(EnvText.F("env.net.cache", french, string.IsNullOrWhiteSpace(cacheFolder) ? EnvCache.DefaultFolder() : cacheFolder)).Append('\n');
		sb.Append(EnvText.T("env.net.revoke", french));
		return sb.ToString();
	}

	/// <summary>The credit lines of the providers whose data a report used, in a fixed order, without duplicates.</summary>
	public static IReadOnlyList<string> Credits(IEnumerable<string> providerIds)
	{
		List<string> credits = new List<string>();
		foreach (string id in providerIds.Distinct().OrderBy((string s) => s, StringComparer.Ordinal))
		{
			EnvProvider p = EnvProviderRegistry.Find(id);
			if (p != null && p.Credit.Length > 0 && !credits.Contains(p.Credit))
			{
				credits.Add(p.Credit);
			}
		}
		return credits;
	}
}
