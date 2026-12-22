using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

public sealed class ResolveOptions
{
	/// <summary>The user switched on the online place search. Names missing from the built-in list are then sent to the geocoder.</summary>
	public bool OnlineAllowed { get; set; }

	public IHttpGet Http { get; set; }

	public bool French { get; set; }

	/// <summary>Restricts the online search to these countries (ISO 3166 alpha-2, comma separated); empty = the whole world.</summary>
	public string CountryCodes { get; set; } = "";

	public Func<TimeSpan, CancellationToken, Task> Delay { get; set; }

	/// <summary>Keep the one-request-per-second rule and the saved answers for the whole session (the plug-in); tests leave it off.</summary>
	public bool SharedThrottle { get; set; }
}

/// <summary>
/// Turns what a person typed into a place: coordinates and names offline first; names that are not in the built-in list go to
/// OpenStreetMap Nominatim only when the user has switched online search on, and the answer carries the required credit.
/// </summary>
public static class PlaceResolver
{
	public static async Task<PlaceFix> ResolveAsync(string text, ResolveOptions o, CancellationToken ct = default(CancellationToken))
	{
		PlaceFix fix;
		Msg error;
		if (PlaceParser.TryParse(text, out fix, out error))
		{
			return fix;
		}
		if (error.Code != "E1041" || !o.OnlineAllowed || o.Http == null)
		{
			if (error.Code == "E1041" && !o.OnlineAllowed)
			{
				throw new TerraException(error);
			}
			throw new TerraException(error);
		}
		GeocoderOptions go = new GeocoderOptions { OnlineLookupEnabled = true, CountryCodes = o.CountryCodes ?? "", AcceptLanguage = o.French ? "fr,en" : "en", State = o.SharedThrottle ? GeocoderState.ProcessWide : null };
		if (o.Delay != null)
		{
			go.Delay = o.Delay;
		}
		NominatimGeocoder geo = new NominatimGeocoder(o.Http, go);
		IReadOnlyList<GeoPlace> found;
		try
		{
			found = await geo.SearchAsync(text, ct).ConfigureAwait(false);
		}
		catch (GeocoderException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045("Nominatim", ex.Message));
		}
		if (found.Count == 0)
		{
			throw new TerraException(AnyPlaceMessages.E1041(text.Trim(), searchedOnline: true));
		}
		List<PlaceFix> list = found.Select(FromGeoPlace).ToList();
		List<Msg> warns = new List<Msg>();
		if (list.Count > 1)
		{
			warns.Add(AnyPlaceMessages.W1042(list.Count, list[0].Label));
		}
		return list[0].With(warns, list.Skip(1).ToList());
	}

	public static PlaceFix FromGeoPlace(GeoPlace p)
	{
		double acc = 1000.0;
		if (p.BoundingBoxSnwe != null && p.BoundingBoxSnwe.Length == 4)
		{
			double dLat = Math.Abs(p.BoundingBoxSnwe[1] - p.BoundingBoxSnwe[0]) * 111320.0;
			double dLon = Math.Abs(p.BoundingBoxSnwe[3] - p.BoundingBoxSnwe[2]) * 111320.0 * Math.Max(0.05, Math.Cos(Num.Rad(p.Lat)));
			acc = Math.Max(10.0, Math.Max(dLat, dLon) / 2.0);
		}
		return new PlaceFix(p.Lat, p.Lon, PlaceKind.Online, p.Name, acc, CountryLocator.Locate(p.Lat, p.Lon));
	}
}
