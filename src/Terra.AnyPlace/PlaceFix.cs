using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>How a place text was understood.</summary>
public enum PlaceKind
{
	Decimal,
	DegreesMinutesSeconds,
	Iso6709,
	Utm,
	Mgrs,
	PlusCode,
	MapLink,
	CrsCoordinates,
	Gazetteer,
	Online,
	/// <summary>A postal code of the bundled table (Data/postal.txt.gz).</summary>
	PostalCode
}

/// <summary>One of several places a typed name or postal code can mean: the place, how to say it in full, and what to type to name exactly this one.</summary>
public sealed class PlaceChoice
{
	public PlaceFix Fix { get; }

	/// <summary>"Portland, Oregon, United States".</summary>
	public string Display { get; }

	/// <summary>"Portland, OR".</summary>
	public string Typed { get; }

	public PlaceChoice(PlaceFix fix, string display, string typed)
	{
		Fix = fix;
		Display = display;
		Typed = typed;
	}
}

/// <summary>A place on Earth (WGS 84 longitude/latitude) with how it was found and how exact it is.</summary>
public sealed class PlaceFix
{
	public double Lat { get; }

	public double Lon { get; }

	public PlaceKind Kind { get; }

	/// <summary>Short statement of what was understood (English; the UI shows the localised line from <see cref="Describe"/>).</summary>
	public string Label { get; }

	/// <summary>Honest size of the uncertainty in metres (a town centre is about 1500 m; typed coordinates are as exact as typed).</summary>
	public double AccuracyM { get; }

	/// <summary>ISO 3166 alpha-2 of the country when known (gazetteer, or country given in the text), else "".</summary>
	public string Country { get; }

	public IReadOnlyList<Msg> Warnings { get; }

	/// <summary>Other places with the same name, best first (empty when the name was unique or the text was a coordinate).</summary>
	public IReadOnlyList<PlaceFix> Alternatives { get; }

	/// <summary>The place in full as a person says it ("Portland, Oregon, United States"); "" for a coordinate or a place found online (its label is then the full name).</summary>
	public string FullName { get; }

	/// <summary>The postal code as it was typed ("02139", "SW1A 1AA"); "" when the place was not found by a postal code.</summary>
	public string PostalCode { get; }

	public PlaceFix(double lat, double lon, PlaceKind kind, string label, double accuracyM, string country = "", IReadOnlyList<Msg> warnings = null, IReadOnlyList<PlaceFix> alternatives = null, string fullName = "", string postalCode = "")
	{
		FullName = fullName ?? "";
		PostalCode = postalCode ?? "";
		Lat = lat;
		Lon = lon;
		Kind = kind;
		Label = label ?? "";
		AccuracyM = accuracyM;
		Country = country ?? "";
		Warnings = warnings ?? new Msg[0];
		Alternatives = alternatives ?? new PlaceFix[0];
	}

	public PlaceFix With(IReadOnlyList<Msg> warnings, IReadOnlyList<PlaceFix> alternatives)
	{
		return new PlaceFix(Lat, Lon, Kind, Label, AccuracyM, Country, warnings, alternatives, FullName, PostalCode);
	}

	/// <summary>One line for the user: what was found, where, how exact. English or French.</summary>
	public string Describe(bool french)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		string pos = Lat.ToString("F5", inv) + ", " + Lon.ToString("F5", inv);
		// the accuracy is read by a person: a French line has the decimal comma ("1,5 km"); the position stays in the invariant notation that the place box accepts back
		CultureInfo shown = french ? Terra.Core.FrFormat.Culture : inv;
		string acc = AccuracyM >= 1000.0 ? (AccuracyM / 1000.0).ToString("0.#", shown) + " km" : AccuracyM.ToString("0.#", shown) + " m";
		string how = Kind switch
		{
			PlaceKind.Gazetteer => french ? "lieu connu" : "known place",
			PlaceKind.Online => french ? "recherche en ligne" : "online search",
			PlaceKind.PostalCode => french ? "code postal" : "postal code",
			PlaceKind.Utm => "UTM",
			PlaceKind.Mgrs => "MGRS",
			PlaceKind.PlusCode => french ? "code Plus" : "plus code",
			PlaceKind.MapLink => french ? "lien de carte" : "map link",
			PlaceKind.CrsCoordinates => french ? "système de coordonnées" : "coordinate system",
			PlaceKind.Iso6709 => "ISO 6709",
			PlaceKind.DegreesMinutesSeconds => french ? "degrés, minutes, secondes" : "degrees, minutes, seconds",
			_ => french ? "degrés décimaux" : "decimal degrees"
		};
		string name = Label.Length > 0 ? Label + " - " : "";
		return name + pos + " (" + how + (french ? ", précision environ " : ", accurate to about ") + acc + ")";
	}

	public override string ToString()
	{
		return Describe(false);
	}
}
