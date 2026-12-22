using System.Globalization;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Messages E/W/I 1040-1049 (any place). English text here, French in the string tables (keys msg.CODE.*).</summary>
public static class AnyPlaceMessages
{
	/// <summary>The position or place text could not be understood.</summary>
	public static Msg E1040(string text)
	{
		return new Msg("E1040", Severity.Block, "The place or position could not be understood.", text, "Type a place such as \"Utrecht, Netherlands\", coordinates such as 52.0907, 5.1214, a UTM position such as 31U 500000 5770000, an MGRS grid reference or a plus code.");
	}

	/// <summary>The name is not in the built-in list. Short on purpose: it is shown in the panel's Where? box.</summary>
	public static Msg E1041(string name, bool searchedOnline = false)
	{
		if (searchedOnline)
		{
			return new Msg("E1041", Severity.Block, "The place service does not know \"" + name + "\" either.", "", "Try \"City, Country\" or coordinates.");
		}
		return new Msg("E1041", Severity.Block, "I do not know \"" + name + "\" offline.", "", "Try \"City, Country\", coordinates, or tick Online place search (it sends only the name you typed to the place service).");
	}

	/// <summary>Several places of the built-in list fit what was typed: the person chooses (nothing is guessed).</summary>
	public static Msg E1410(string typed, System.Collections.Generic.IReadOnlyList<GazetteerPlace> places)
	{
		const int Shown = 6;
		System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
		for (int i = 0; i < places.Count && i < Shown; i++)
		{
			lines.Add(places[i].DisplayName + " (" + places[i].TypedForm + ")");
		}
		if (places.Count > Shown)
		{
			lines.Add("and " + (places.Count - Shown).ToString(CultureInfo.InvariantCulture) + " more");
		}
		return new Msg("E1410", Severity.Block, "Which one? Several places are called \"" + typed + "\".", string.Join("; ", lines), "Type the state or country too, for example \"" + places[0].TypedForm + "\".");
	}

	/// <summary>More than one place has this name.</summary>
	public static Msg W1042(int count, string chosen)
	{
		return new Msg("W1042", Severity.Warn, $"{count.ToString(CultureInfo.InvariantCulture)} places have this name; the largest was taken.", chosen, "Add the country to the name to choose another one.");
	}

	/// <summary>No data provider is known for this place and kind of data.</summary>
	public static Msg E1043(string kind, string place)
	{
		return new Msg("E1043", Severity.Block, "No data provider is listed for " + kind + " at this place.", place, "Use your own files (Add files), or a world-wide source such as Copernicus GLO-30.");
	}

	/// <summary>Online access needs the user's consent.</summary>
	public static Msg W1044(string host)
	{
		return new Msg("W1044", Severity.Warn, "This step needs the internet and was not started because online access is off.", host, "Tick Online data (a check box in the wizard's data card or in the panel's Where? box), or load files yourself.");
	}

	/// <summary>A data service gave an answer that cannot be used.</summary>
	public static Msg E1045(string provider, string why)
	{
		return new Msg("E1045", Severity.Block, "The data service did not give a usable answer.", provider + ": " + why, "Try again later, check the address in the provider list, or load files yourself.");
	}

	/// <summary>The area crosses several UTM zones or the antimeridian.</summary>
	public static Msg W1046(string detail)
	{
		return new Msg("W1046", Severity.Warn, "The area is wide for one map zone; lengths are slightly off at its edges.", detail, "Choose a smaller area or name a coordinate system that fits the whole area.");
	}

	/// <summary>An automatic coordinate system was chosen.</summary>
	public static Msg I1047(string crs, string zone)
	{
		return new Msg("I1047", Severity.Info, "The map zone was chosen automatically from the position.", crs + " " + zone, "Name another coordinate system in the settings if your project uses one.");
	}

	/// <summary>A downloaded file does not match its published checksum or size.</summary>
	public static Msg E1048(string file, string why)
	{
		return new Msg("E1048", Severity.Block, "A downloaded file does not match its published checksum.", file + ": " + why, "It was removed. Download it again.");
	}

	/// <summary>Licence terms to respect.</summary>
	public static Msg W1049(string provider, string licence)
	{
		return new Msg("W1049", Severity.Warn, "This data has terms of use that you must respect (credit, share-alike or login).", provider + " - " + licence, "Keep the credit line the plug-in writes in your exports and read the licence page.");
	}
}
