using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// The place box understands what an English-speaking person types (fix round Y): "boston, ma", "Boston MA", "austin tx", "portland, or" against "portland, me",
/// the state decides, a name that several places share asks "which one?" and never guesses, and what the box cannot find is said in one short line.
/// </summary>
[Collection("Localization")]
public sealed class FixYPlaceTests
{
	/// <summary>A place that was taken among others of its name carries one note, I1411 (how many others there are); a place that is the only one carries nothing.</summary>
	private static void OnlyTheKindNote(PlaceFix f)
	{
		Assert.True(f.Warnings.Count == 0 || (f.Warnings.Count == 1 && f.Warnings[0].Code == "I1411"), string.Join(" | ", f.Warnings.Select(w => w.ToString())));
		Assert.Empty(f.Alternatives);
	}

	private static PlaceFix Fix(string text)
	{
		Localization.French = false;
		PlaceFix f;
		Msg e;
		Assert.True(PlaceParser.TryParse(text, out f, out e), text + " was not understood: " + (e == null ? "" : e.ToString()));
		return f;
	}

	private static Msg Error(string text)
	{
		Localization.French = false;
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse(text, out f, out e), text + " should not resolve to one place");
		return e;
	}

	[Theory]
	[InlineData("boston, ma", "US", 42.36, -71.06)]
	[InlineData("Boston MA", "US", 42.36, -71.06)]
	[InlineData("Boston, Massachusetts", "US", 42.36, -71.06)]
	[InlineData("  BOSTON ,   Ma  ", "US", 42.36, -71.06)]
	[InlineData("Boston, MA, USA", "US", 42.36, -71.06)]
	[InlineData("Boston, Mass.", "US", 42.36, -71.06)]
	[InlineData("boston massachusetts usa", "US", 42.36, -71.06)]
	[InlineData("new york, ny", "US", 40.71, -74.01)]
	[InlineData("New York NY", "US", 40.71, -74.01)]
	[InlineData("new york, new york", "US", 40.71, -74.01)]
	[InlineData("New York City, NY", "US", 40.71, -74.01)]
	[InlineData("austin tx", "US", 30.27, -97.74)]
	[InlineData("Austin, TX", "US", 30.27, -97.74)]
	[InlineData("austin texas", "US", 30.27, -97.74)]
	[InlineData("portland, or", "US", 45.52, -122.68)]
	[InlineData("Portland Oregon", "US", 45.52, -122.68)]
	[InlineData("portland, me", "US", 43.66, -70.26)]
	[InlineData("Portland, Maine", "US", 43.66, -70.26)]
	[InlineData("toronto, on", "CA", 43.70, -79.42)]
	[InlineData("Toronto, Ontario", "CA", 43.70, -79.42)]
	[InlineData("vancouver, bc", "CA", 49.25, -123.12)]
	[InlineData("vancouver, british columbia, canada", "CA", 49.25, -123.12)]
	[InlineData("vancouver wa", "US", 45.64, -122.66)]
	[InlineData("sydney nsw", "AU", -33.87, 151.21)]
	[InlineData("Sydney, New South Wales", "AU", -33.87, 151.21)]
	[InlineData("perth, wa", "AU", -31.95, 115.86)]
	[InlineData("Perth, Western Australia", "AU", -31.95, 115.86)]
	[InlineData("london, uk", "GB", 51.51, -0.13)]
	[InlineData("london, england", "GB", 51.51, -0.13)]
	[InlineData("London UK", "GB", 51.51, -0.13)]
	[InlineData("cambridge, ma", "US", 42.37, -71.11)]
	[InlineData("cambridge, uk", "GB", 52.20, 0.12)]
	[InlineData("Cambridge England", "GB", 52.20, 0.12)]
	[InlineData("cambridge, ontario", "CA", 43.36, -80.31)]
	[InlineData("washington, dc", "US", 38.91, -77.04)]
	[InlineData("Washington, D.C.", "US", 38.91, -77.04)]
	[InlineData("washington dc", "US", 38.91, -77.04)]
	[InlineData("St. Louis, MO", "US", 38.63, -90.20)]
	[InlineData("saint louis missouri", "US", 38.63, -90.20)]
	[InlineData("paris, tx", "US", 33.66, -95.56)]
	[InlineData("Paris, France", "FR", 48.86, 2.35)]
	[InlineData("san francisco ca", "US", 37.77, -122.42)]
	[InlineData("los angeles, california", "US", 34.05, -118.24)]
	[InlineData("Edinburgh, Scotland", "GB", 55.95, -3.19)]
	[InlineData("Utrecht, Netherlands", "NL", 52.09, 5.12)]
	[InlineData("Nairobi, Kenya", "KE", -1.29, 36.82)]
	public void WhatAnEnglishSpeakerTypesFindsTheCity(string typed, string iso, double lat, double lon)
	{
		PlaceFix f = Fix(typed);
		Assert.Equal(PlaceKind.Gazetteer, f.Kind);
		Assert.Equal(iso, f.Country);
		Assert.True(Math.Abs(f.Lat - lat) < 0.15 && Math.Abs(f.Lon - lon) < 0.15, typed + " -> " + f.Lat + ", " + f.Lon);
		OnlyTheKindNote(f);
	}

	[Fact]
	public void TheStateDecides()
	{
		PlaceFix or = Fix("portland, or");
		PlaceFix me = Fix("portland, me");
		Assert.True(or.Lon < -100.0 && me.Lon > -100.0);
		Assert.Contains("OR", or.Label);
		Assert.Contains("ME", me.Label);
		// the same two letters are a country elsewhere (ME is Montenegro, MA is Morocco): a city that is in no such country still resolves in the state
		Assert.Equal("US", Fix("boston, ma").Country);
		Assert.Equal("US", Fix("miami, fl").Country);
		Assert.Equal("CA", Fix("calgary, ab").Country);
		Assert.Equal("AU", Fix("brisbane, qld").Country);
		Assert.Equal("AU", Fix("hobart, tas").Country);
		Assert.Equal("GB", Fix("cardiff, wales").Country);
		Assert.Equal("GB", Fix("glasgow, scotland").Country);
		Assert.Equal("GB", Fix("belfast, northern ireland").Country);
	}

	[Theory]
	[InlineData("portland", "Portland, OR, US", "Portland, ME, US", "")]
	[InlineData("Portland", "Portland, OR, US", "Portland, ME, US", "")]
	[InlineData("paris", "Paris, FR", "Paris, TX, US", "")]
	[InlineData("london", "London, ENG, GB", "London, ON, CA", "")]
	[InlineData("vancouver", "Vancouver, BC, CA", "Vancouver, WA, US", "")]
	[InlineData("sydney", "Sydney, NSW, AU", "Sydney, NS, CA", "")]
	[InlineData("springfield", "Springfield, MO, US", "Springfield, MA, US", "Springfield, IL, US")]
	[InlineData("cambridge", "Cambridge, ENG, GB", "Cambridge, ON, CA", "Cambridge, MA, US")]
	[InlineData("Washington", "Washington, WA, US", "Washington, DC, US", "Washington, UT, US")]
	[InlineData("columbus", "Columbus, OH, US", "Columbus, GA, US", "Columbus, IN, US")]
	[InlineData("rochester", "Rochester, NY, US", "Rochester, MN, US", "Rochester, NH, US")]
	[InlineData("aurora", "Aurora, CO, US", "Aurora, IL, US", "Aurora, ON, CA")]
	[InlineData("lancaster", "Lancaster, CA, US", "Lancaster, PA, US", "Lancaster, OH, US")]
	[InlineData("franklin", "Franklin, TN, US", "Franklin, WI, US", "Franklin, MA, US")]
	[InlineData("richmond", "Richmond, VA, US", "Richmond, BC, CA", "Richmond, CA, US")]
	[InlineData("arlington", "Arlington, TX, US", "Arlington, VA, US", "Arlington, MA, US")]
	[InlineData("salem", "Salem, IN", "Salem, OR, US", "Salem, MA, US")]
	[InlineData("san jose", "San Jose, CA, US", "San José, CR", "San Jose, PH")]
	public void ABareNameThatSeveralPlacesShareIsAShortListAndNeverAPick(string typed, string first, string second, string third)
	{
		Msg e = Error(typed);
		Assert.Equal("E1410", e.Code);
		string text = e.ToString();
		Assert.Contains("Which one?", text);
		Assert.Contains("postal code", text);
		string[] shown = e.Evidence.Split(new[] { " | " }, StringSplitOptions.None);
		Assert.InRange(shown.Length, 2, PlaceParser.MaxChoices + 1);
		Assert.StartsWith(first, e.Evidence);
		Assert.Contains(second, shown);
		if (third.Length > 0)
		{
			Assert.Contains(third, shown);
		}
		IReadOnlyList<PlaceChoice> choices = PlaceParser.Choices(typed);
		Assert.InRange(choices.Count, 2, PlaceParser.MaxChoices);
		Assert.Equal(first, choices[0].Fix.Label);
		// the most populous first
		for (int i = 1; i < choices.Count; i++)
		{
			Assert.True(Gazetteer.Find(typed.Trim()).ToList().FindIndex(p => Math.Abs(p.Lat - choices[i - 1].Fix.Lat) < 1e-9 && Math.Abs(p.Lon - choices[i - 1].Fix.Lon) < 1e-9) < Gazetteer.Find(typed.Trim()).ToList().FindIndex(p => Math.Abs(p.Lat - choices[i].Fix.Lat) < 1e-9 && Math.Abs(p.Lon - choices[i].Fix.Lon) < 1e-9));
		}
		Assert.True(text.Length < 520, text.Length.ToString());
		// each line names exactly its place when typed back
		foreach (PlaceChoice c in choices)
		{
			IReadOnlyList<GazetteerPlace> again = PlaceNames.Lookup(c.Typed);
			Assert.Contains(again, p => Math.Abs(p.Lat - c.Fix.Lat) < 1e-9 && Math.Abs(p.Lon - c.Fix.Lon) < 1e-9);
		}
	}

	[Fact]
	public void NoPathPicksAPlaceBySizeWithoutSayingSo()
	{
		// (1) a bare name with several places is never resolved: a sample of names that several places share, typed bare
		List<IGrouping<string, GazetteerPlace>> groups = GazetteerSample.Large.GroupBy(p => Gazetteer.Key(p.Name)).Where(g => g.Select(p => p.Iso2).Distinct().Count() > 1).OrderBy(g => Gazetteer.ShardOf(g.Key), StringComparer.Ordinal).Take(120).ToList();
		Assert.True(groups.Count >= 60, groups.Count.ToString());
		foreach (IGrouping<string, GazetteerPlace> g in groups)
		{
			string typed = g.First().Name;
			if (typed.Any(char.IsDigit))
			{
				continue;
			}
			PlaceFix f;
			Msg e;
			Assert.False(PlaceParser.TryParse(typed, out f, out e), typed + " was resolved with no state or country although places of other countries have the name");
			Assert.Equal("E1410", e.Code);
		}
		// (2) with a state or a country that still leaves several places, the one of a higher kind than all the others is taken, and the person is told, with the number of the others: never silently
		int told = 0;
		foreach (string typed in new[] { "paris, france", "cambridge, uk", "arlington, va", "anchorage, ak", "san josé, costa rica" })
		{
			PlaceFix f = Fix(typed);
			IReadOnlyList<GazetteerPlace> all = PlaceNames.Lookup(typed);
			Assert.True(all.Count > 1, typed + " has one place only");
			Assert.Single(f.Warnings);
			Assert.Equal("I1411", f.Warnings[0].Code);
			Assert.Contains((all.Count - 1).ToString(CultureInfo.InvariantCulture) + " other places", f.Warnings[0].ToString());
			Assert.Contains("postal code", f.Warnings[0].ToString());
			told++;
		}
		Assert.Equal(5, told);
		// a name that is the only one of its name in its state is taken with nothing said
		Assert.Empty(Fix("rutland, ma").Warnings.Where(w => w.Code != "I1411"));
		// (3) two places of the highest kind are a list, whatever their size
		Msg two = Error("franklin, wi");
		Assert.Equal("E1410", two.Code);
		// (4) the code that decides never reads a population: the kind of place is the only thing it compares
		string names = SourceTree.Code(SourceTree.Path_("src/Terra.AnyPlace/PlaceNames.cs"));
		int at = names.IndexOf("OnlyOneOfTheHighestKind(IReadOnlyList<GazetteerPlace> found)", StringComparison.Ordinal);
		string body = names.Substring(at, names.IndexOf("\n\t}\n", at, StringComparison.Ordinal) - at);
		Assert.DoesNotContain("PopK", body);
		Assert.DoesNotContain("SortPop", body);
		Assert.DoesNotContain("Rank", body);
		string parser = SourceTree.Code(SourceTree.Path_("src/Terra.AnyPlace/PlaceParser.cs"));
		Assert.Equal(1, Regex.Matches(parser, "PlaceNames\\.OnlyOneOfTheHighestKind").Count);
		Assert.Equal(1, Regex.Matches(parser, "AnyPlaceMessages\\.I1411").Count);
	}

	[Fact]
	public void ABareNameThatHasOnePlaceResolvesAtOnceAndNothingElseIsSaid()
	{
		foreach (string typed in new[] { "Reykjavik", "Ulaanbaatar", "thimphu", "Kathmandu", "Longyearbyen", "Zermatt", "Tallinn", "Vaduz", "Tórshavn", "Qaanaaq" })   // "Nuuk" is two places since round AD (the capital and a village of GeoNames 450 km away): a list, as for every bare name that several places share
		{
			PlaceFix f;
			Msg e;
			Assert.True(PlaceParser.TryParse(typed, out f, out e), typed + ": " + (e == null ? "" : e.ToString()));
			Assert.Empty(f.Warnings);
			Assert.Empty(f.Alternatives);
		}
	}

	[Fact]
	public void ABareNameWithSeveralPlacesIsNeverResolvedBySizeNotEvenWhenOneIsAGreatCity()
	{
		// the places of these names: a great city and, somewhere else, a village, a hamlet or a neighbourhood of the same name: the box lists them, the person chooses
		foreach (string typed in new[] { "boston", "utrecht", "kyoto", "seattle", "denver", "calgary", "paris", "london", "toronto", "new york", "austin", "rutland", "wellington", "pittsburgh", "lausanne" })
		{
			PlaceFix f;
			Msg e;
			Assert.False(PlaceParser.TryParse(typed, out f, out e), typed + " was resolved without asking");
			Assert.Equal("E1410", e.Code);
			Assert.InRange(PlaceParser.Choices(typed).Count, 2, PlaceParser.MaxChoices);
		}
	}


	[Theory]
	[InlineData("portland, or", "Portland, Oregon, United States")]
	[InlineData("portland, me", "Portland, Maine, United States")]
	[InlineData("portland oregon", "Portland, Oregon, United States")]
	[InlineData("Portland, Oregon, USA", "Portland, Oregon, United States")]
	[InlineData("PORTLAND,OREGON,US", "Portland, Oregon, United States")]
	[InlineData("portland maine", "Portland, Maine, United States")]
	[InlineData("cambridge, ma", "Cambridge, Massachusetts, United States")]
	[InlineData("cambridge, uk", "Cambridge, England, United Kingdom")]
	[InlineData("cambridge, england", "Cambridge, England, United Kingdom")]
	[InlineData("Cambridge UK", "Cambridge, England, United Kingdom")]
	[InlineData("cambridge ontario", "Cambridge, Ontario, Canada")]
	[InlineData("cambridge, on", "Cambridge, Ontario, Canada")]
	[InlineData("paris, tx", "Paris, Texas, United States")]
	[InlineData("Paris Texas", "Paris, Texas, United States")]
	[InlineData("paris, france", "Paris, France")]
	[InlineData("paris fr", "Paris, France")]
	[InlineData("sydney, nova scotia", "Sydney, Nova Scotia, Canada")]
	[InlineData("sydney ns", "Sydney, Nova Scotia, Canada")]
	[InlineData("sydney, australia", "Sydney, New South Wales, Australia")]
	[InlineData("vancouver wa", "Vancouver, Washington, United States")]
	[InlineData("vancouver, canada", "Vancouver, British Columbia, Canada")]
	[InlineData("london ontario", "London, Ontario, Canada")]
	[InlineData("london, on", "London, Ontario, Canada")]
	[InlineData("richmond bc", "Richmond, British Columbia, Canada")]
	[InlineData("richmond, victoria", "Richmond, Victoria, Australia")]
	[InlineData("richmond, in", "Richmond, Indiana, United States")]
	[InlineData("hobart, in", "Hobart, Indiana, United States")]
	[InlineData("hobart tas", "Hobart, Tasmania, Australia")]
	[InlineData("burlington, vt", "Burlington, Vermont, United States")]
	[InlineData("burlington, ontario", "Burlington, Ontario, Canada")]
	[InlineData("manchester, nh", "Manchester, New Hampshire, United States")]
	[InlineData("manchester, uk", "Manchester, England, United Kingdom")]
	public void WithAStateAProvinceANationOrACountryThePlaceIsExact_AndNothingElseIsSaid(string typed, string full)
	{
		PlaceFix f = Fix(typed);
		Assert.Equal(full, f.FullName);
		OnlyTheKindNote(f);
	}

	[Theory]
	[InlineData("Springfield", new[] { "IL", "MA", "MO", "OH", "OR" })]
	[InlineData("Columbus", new[] { "OH", "GA", "IN" })]
	[InlineData("Richmond", new[] { "VA", "IN", "KY" })]
	[InlineData("Arlington", new[] { "TX", "VA", "MA" })]
	[InlineData("Rochester", new[] { "NY", "MN", "NH" })]
	[InlineData("Aurora", new[] { "CO", "IL" })]
	[InlineData("Lancaster", new[] { "PA", "CA", "OH", "TX" })]
	[InlineData("Franklin", new[] { "TN", "MA" })]
	[InlineData("Salem", new[] { "OR", "MA", "NH", "VA" })]
	[InlineData("Washington", new[] { "DC", "UT" })]
	public void ACityNameThatRepeatsAcrossStatesIsToldApartByTheStateInEveryWayOfTypingIt(string name, string[] states)
	{
		foreach (string code in states)
		{
			Region r = Regions.Find("US", code);
			Assert.NotNull(r);
			foreach (string typed in new[] { name + ", " + code, name + " " + code, name.ToLowerInvariant() + "," + code.ToLowerInvariant(), name.ToUpperInvariant() + " , " + r.Name, name + " " + r.Name.ToLowerInvariant(), name + ", " + r.Name + ", USA", "  " + name + "  " + code + "  " })
			{
				PlaceFix f = Fix(typed);
				Assert.Equal("US", f.Country);
				if (name == "Washington" && code == "DC")
				{
					Assert.EndsWith(", District of Columbia, United States", f.FullName);   // "Washington DC" is also the English name of the city
				}
				else
				{
					Assert.Equal(name + ", " + r.Name + ", United States", f.FullName);
				}
				Assert.Contains(", " + code + ", US", f.Label);
				OnlyTheKindNote(f);
			}
		}
	}

	[Fact]
	public void ACodeThatIsBothAStateAndACountryAsksWhenBothHaveTheCity()
	{
		// "CA" is California and Canada: Richmond exists in both, so the box asks and does not choose
		Msg e = Error("Richmond, CA");
		Assert.Equal("E1410", e.Code);
		Assert.Contains("Richmond, BC, CA", e.Evidence);
		Assert.Contains("Richmond, CA, US", e.Evidence);
		// the full forms name exactly one
		Assert.Equal("Richmond, California, United States", Fix("Richmond, California").FullName);
		Assert.Equal("Richmond, British Columbia, Canada", Fix("Richmond, Canada").FullName);
		Assert.Equal("Richmond, British Columbia, Canada", Fix("Richmond, BC").FullName);
	}

	[Fact]
	public void EveryUsStateIsReachedByItsCodeAndByItsNameInAnyCase()
	{
		(string City, string Code, string Name)[] cities =
		{
			("Birmingham", "AL", "Alabama"), ("Anchorage", "AK", "Alaska"), ("Phoenix", "AZ", "Arizona"), ("Little Rock", "AR", "Arkansas"), ("Los Angeles", "CA", "California"), ("Denver", "CO", "Colorado"),
			("Hartford", "CT", "Connecticut"), ("Wilmington", "DE", "Delaware"), ("Washington", "DC", "District of Columbia"), ("Miami", "FL", "Florida"), ("Atlanta", "GA", "Georgia"), ("Honolulu", "HI", "Hawaii"),
			("Boise", "ID", "Idaho"), ("Chicago", "IL", "Illinois"), ("Indianapolis", "IN", "Indiana"), ("Des Moines", "IA", "Iowa"), ("Wichita", "KS", "Kansas"), ("Louisville", "KY", "Kentucky"),
			("New Orleans", "LA", "Louisiana"), ("Portland", "ME", "Maine"), ("Baltimore", "MD", "Maryland"), ("Boston", "MA", "Massachusetts"), ("Detroit", "MI", "Michigan"), ("Minneapolis", "MN", "Minnesota"),
			("Jackson", "MS", "Mississippi"), ("Kansas City", "MO", "Missouri"), ("Billings", "MT", "Montana"), ("Omaha", "NE", "Nebraska"), ("Las Vegas", "NV", "Nevada"), ("Manchester", "NH", "New Hampshire"),
			("Newark", "NJ", "New Jersey"), ("Albuquerque", "NM", "New Mexico"), ("Buffalo", "NY", "New York"), ("Charlotte", "NC", "North Carolina"), ("Fargo", "ND", "North Dakota"), ("Columbus", "OH", "Ohio"),
			("Oklahoma City", "OK", "Oklahoma"), ("Portland", "OR", "Oregon"), ("Philadelphia", "PA", "Pennsylvania"), ("Providence", "RI", "Rhode Island"), ("Columbia", "SC", "South Carolina"),
			("Sioux Falls", "SD", "South Dakota"), ("Nashville", "TN", "Tennessee"), ("Houston", "TX", "Texas"), ("Salt Lake City", "UT", "Utah"), ("Burlington", "VT", "Vermont"), ("Richmond", "VA", "Virginia"),
			("Seattle", "WA", "Washington"), ("Charleston", "WV", "West Virginia"), ("Milwaukee", "WI", "Wisconsin"), ("Cheyenne", "WY", "Wyoming")
		};
		Assert.Equal(51, cities.Length);
		Assert.Equal(51, cities.Select(c => c.Code).Distinct().Count());
		foreach ((string city, string code, string name) in cities)
		{
			foreach (string typed in new[] { city + ", " + code, city.ToLowerInvariant() + " " + code.ToLowerInvariant(), city + ", " + name, city.ToUpperInvariant() + "," + name.ToLowerInvariant(), city + " " + name + " USA" })
			{
				PlaceFix f = Fix(typed);
				Assert.Equal("US", f.Country);
				Assert.Contains(", " + code + ", US", f.Label);
				Assert.StartsWith(city.Replace("Saint", "St"), f.FullName.Replace("Saint", "St"), StringComparison.Ordinal);
				OnlyTheKindNote(f);
			}
		}
	}

	[Fact]
	public void EveryCanadianProvinceAustralianStateAndUkNationIsReached()
	{
		(string City, string Code, string Name, string Iso)[] cities =
		{
			("Calgary", "AB", "Alberta", "CA"), ("Vancouver", "BC", "British Columbia", "CA"), ("Winnipeg", "MB", "Manitoba", "CA"), ("Moncton", "NB", "New Brunswick", "CA"), ("St. John's", "NL", "Newfoundland and Labrador", "CA"),
			("Halifax", "NS", "Nova Scotia", "CA"), ("Toronto", "ON", "Ontario", "CA"), ("Charlottetown", "PE", "Prince Edward Island", "CA"), ("Montreal", "QC", "Quebec", "CA"), ("Saskatoon", "SK", "Saskatchewan", "CA"),
			("Whitehorse", "YT", "Yukon", "CA"), ("Yellowknife", "NT", "Northwest Territories", "CA"),
			("Canberra", "ACT", "Australian Capital Territory", "AU"), ("Sydney", "NSW", "New South Wales", "AU"), ("Darwin", "NT", "Northern Territory", "AU"), ("Brisbane", "QLD", "Queensland", "AU"),
			("Adelaide", "SA", "South Australia", "AU"), ("Hobart", "TAS", "Tasmania", "AU"), ("Melbourne", "VIC", "Victoria", "AU"), ("Perth", "WA", "Western Australia", "AU"),
			("London", "ENG", "England", "GB"), ("Glasgow", "SCT", "Scotland", "GB"), ("Cardiff", "WLS", "Wales", "GB"), ("Belfast", "NIR", "Northern Ireland", "GB")
		};
		foreach ((string city, string code, string name, string iso) in cities)
		{
			foreach (string typed in new[] { city + ", " + code, city.ToLowerInvariant() + " " + code.ToLowerInvariant(), city + ", " + name, city.ToUpperInvariant() + "," + name.ToLowerInvariant() })
			{
				PlaceFix f = Fix(typed);
				Assert.Equal(iso, f.Country);
				Assert.Contains(", " + code + ", " + iso, f.Label);
				OnlyTheKindNote(f);
			}
		}
	}

	[Fact]
	public void TheStatusLineAlwaysNamesThePlaceWithItsStateOrCountryAndTheMapZone()
	{
		foreach ((string typed, string name, string zone) in new[] { ("boston, ma", "Boston, Massachusetts, United States", "EPSG:32619"), ("portland, or", "Portland, Oregon, United States", "EPSG:32610"), ("Utrecht, Netherlands", "Utrecht, Netherlands", "EPSG:32631"),
			("sydney nsw", "Sydney, New South Wales, Australia", "EPSG:32756"), ("london, uk", "London, England, United Kingdom", "EPSG:32630"), ("cambridge, uk", "Cambridge, England, United Kingdom", "EPSG:32631") })
		{
			PlaceFix f = Fix(typed);
			string line = PlacePlan.For(f, 500.0).StatusLine(false);
			Assert.StartsWith(name + " - ", line);
			Assert.Contains("map zone " + zone, line);
			Assert.Matches(@"- -?\d+\.\d{5}, -?\d+\.\d{5} -", line);
		}
		// a coordinate has no name: the position and the zone are still there
		Assert.Contains("map zone EPSG:", PlacePlan.For(Fix("52.0907, 5.1214"), 500.0).StatusLine(false));
	}

	[Fact]
	public void EveryPlaceOfTheListIsFoundAgainByWhatItIsTypedAs()
	{
		int several = 0;
		// one place in 60 of the sample and of the large places, taken shard by shard (a shard is read once)
		List<GazetteerPlace> picked = GazetteerSample.Every25th.Concat(GazetteerSample.Large).Where((p, i) => i % 60 == 0).OrderBy(p => Gazetteer.ShardOf(Gazetteer.Key(p.Name)), StringComparer.Ordinal).ToList();
		foreach (GazetteerPlace p in picked)
		{
			if (Countries.ByIso2(p.Iso2) == null)
			{
				continue;   // the code of a disputed or special area that the data source gives (XW ...): it cannot be typed as a country word, so the name alone is what finds the place
			}
			IReadOnlyList<GazetteerPlace> r = PlaceNames.Lookup(p.TypedForm);
			Assert.True(r.Any(q => q == p), p.TypedForm + " does not find itself");
			if (r.Count > 1)
			{
				several++; // two places of one name in one state or country (the list has a few)
			}
		}
		Assert.True(several < picked.Count / 2, "too many places that a typed form cannot tell apart: " + several);
	}

	[Fact]
	public void WhatTheBoxCannotFindIsOneShortHelpfulLine()
	{
		Msg e = Error("Zzyzx Qwerty");
		Assert.Equal("E1041", e.Code);
		string text = e.ToString();
		Assert.Contains("Zzyzx Qwerty", text);
		Assert.Contains("\"City, Country\"", text);
		Assert.Contains("coordinates", text);
		Assert.Contains("Online place search", text);
		Assert.Contains("only the name you typed", text);
		Assert.True(text.Length < 230, "the message is a wall of text: " + text.Length + " characters");
		Assert.DoesNotContain("built-in list", text);
	}

	[Fact]
	public async Task WithTheOnlineSearchOffTheLineSaysHowToTurnItOn_AndNothingIsSent()
	{
		Localization.French = false;
		Terra.Tests.AnyPlace.FakeHttp http = new Terra.Tests.AnyPlace.FakeHttp().When(u => true, "[]");
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("boston, xx", new ResolveOptions { OnlineAllowed = false, Http = http }));
		Assert.Equal("E1041", ex.Msg.Code);
		Assert.Contains("tick Online place search", ex.Msg.ToString());
		Assert.Empty(http.Requested);
	}

	[Fact]
	public async Task WithTheOnlineSearchOnAndNothingFoundTheLineDoesNotAskForTheBoxAgain()
	{
		Localization.French = false;
		Terra.Tests.AnyPlace.FakeHttp http = new Terra.Tests.AnyPlace.FakeHttp().When(u => true, "[]");
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("Zzyzx Qwerty", new ResolveOptions { OnlineAllowed = true, Http = http, Delay = (t, c) => Task.CompletedTask }));
		string text = ex.Msg.ToString();
		Assert.Contains("does not know", text);
		Assert.DoesNotContain("tick Online place search", text);
		Assert.True(text.Length < 200);
	}

	[Fact]
	public async Task ANameThatSeveralPlacesShareIsAListEvenWithTheOnlineSearchOn_NothingIsSentAndNothingIsPicked()
	{
		Terra.Tests.AnyPlace.FakeHttp http = new Terra.Tests.AnyPlace.FakeHttp().When(u => true, "[]");
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("portland", new ResolveOptions { OnlineAllowed = true, Http = http, Delay = (t, c) => Task.CompletedTask }));
		Assert.Equal("E1410", ex.Msg.Code);
		Assert.Empty(http.Requested);
	}

	[Fact]
	public void TheRegionsAreTheFiftyStatesDcTheTerritoriesTheProvincesTheAustralianStatesAndTheUkNations()
	{
		string[] us = "AL AK AZ AR CA CO CT DE DC FL GA HI ID IL IN IA KS KY LA ME MD MA MI MN MS MO MT NE NV NH NJ NM NY NC ND OH OK OR PA RI SC SD TN TX UT VT VA WA WV WI WY".Split(' ');
		Assert.Equal(51, us.Length);
		foreach (string c in us)
		{
			Assert.NotNull(Regions.Find("US", c));
		}
		foreach (string c in "AB BC MB NB NL NS ON PE QC SK YT NT NU".Split(' '))
		{
			Assert.NotNull(Regions.Find("CA", c));
		}
		foreach (string c in "ACT NSW NT QLD SA TAS VIC WA".Split(' '))
		{
			Assert.NotNull(Regions.Find("AU", c));
		}
		foreach (string c in "ENG SCT WLS NIR".Split(' '))
		{
			Assert.NotNull(Regions.Find("GB", c));
		}
		// every state is understood by its name, its code and in any case
		foreach (string c in us)
		{
			Region r = Regions.Find("US", c);
			Assert.Contains(r, Regions.Lookup(r.Name.ToUpperInvariant()));
			Assert.Contains(r, Regions.Lookup(" " + c.ToLowerInvariant() + " "));
		}
		// the territories are countries of the list and are understood too
		foreach (string t in new[] { "PR", "GU", "VI", "AS", "MP", "Puerto Rico", "Guam" })
		{
			Country k;
			Assert.True(Countries.TryFind(t, out k), t);
		}
		Assert.Equal("PR", Fix("san juan, puerto rico").Country);
		Assert.Equal("PR", Fix("San Juan, PR").Country);
		Assert.Equal("ENG", Regions.Lookup("England")[0].Code);
	}

	[Fact]
	public void EveryRegionCodeOfTheListIsAKnownRegionOfItsCountry()
	{
		foreach (GazetteerPlace p in GazetteerSample.Every25th.Concat(GazetteerSample.Large).Where(x => x.Region.Length > 0))
		{
			Assert.True(Regions.Find(p.Iso2, p.Region) != null, p.Name + " " + p.Iso2 + " " + p.Region);
		}
	}

	[Fact]
	public void TheListHoldsTheLargeCitiesOfTheEnglishSpeakingCountriesAndTheCapitalsOfTheWorld()
	{
		IReadOnlyList<GazetteerPlace> all = GazetteerSample.Large;
		Assert.InRange(Gazetteer.Count, 5_000_000, 8_500_000);   // 7.36 million since the GeoNames villages of round AD
		Assert.True(all.Count(p => p.Iso2 == "US" && p.PopK >= 200) >= 130, "the largest US cities: " + all.Count(p => p.Iso2 == "US" && p.PopK >= 200));
		Assert.True(all.Count(p => p.Iso2 == "US" && p.PopK >= 100) >= 300, "at least the 150 largest US metro areas have a principal city of 100,000: " + all.Count(p => p.Iso2 == "US" && p.PopK >= 100));
		Assert.True(all.Count(p => p.PopK >= 100) >= 4000, "every city of the world of 100,000 and over: " + all.Count(p => p.PopK >= 100));
		Assert.True(all.Count(p => p.Iso2 == "CA" && p.PopK >= 100) >= 60, "CA " + all.Count(p => p.Iso2 == "CA" && p.PopK >= 100));
		Assert.True(all.Count(p => p.Iso2 == "AU" && p.PopK >= 100) >= 15, "AU " + all.Count(p => p.Iso2 == "AU" && p.PopK >= 100));
		Assert.Equal(51, all.Where(p => p.Iso2 == "US").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count());
		Assert.True(all.Where(p => p.Iso2 == "CA").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count() >= 8, "CA regions: " + all.Where(p => p.Iso2 == "CA").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count());
		Assert.Equal(8, all.Where(p => p.Iso2 == "AU").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count());
		Assert.Equal(4, all.Where(p => p.Iso2 == "GB").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count());
		string[] world = { "Nairobi, Kenya", "Valparaiso, Chile", "Kyoto, Japan", "Lima, Peru", "Hanoi, Vietnam", "Accra, Ghana", "Tashkent, Uzbekistan", "Ulaanbaatar, Mongolia", "Wellington, New Zealand", "Dublin, Ireland", "Reykjavik, Iceland", "Kathmandu, Nepal", "Quito, Ecuador", "Addis Ababa, Ethiopia", "Dhaka, Bangladesh", "Jakarta, Indonesia", "Riyadh, Saudi Arabia", "Lagos, Nigeria", "Bogota, Colombia", "Manila, Philippines" };
		foreach (string w in world)
		{
			Assert.Equal(PlaceKind.Gazetteer, Fix(w).Kind);
		}
		string[] us2 = { "Seattle, WA", "Denver, CO", "Chicago, IL", "Houston, TX", "Phoenix, AZ", "Philadelphia, PA", "Atlanta, GA", "Miami, FL", "Detroit, MI", "Minneapolis, MN", "San Diego, CA", "Las Vegas, NV", "Nashville, TN", "Charlotte, NC", "Salt Lake City, UT", "Honolulu, HI", "Anchorage, AK", "Albuquerque, NM", "Kansas City, MO", "New Orleans, LA", "Pittsburgh, PA", "Cincinnati, OH", "Raleigh, NC", "Boise, ID", "Omaha, NE", "Richmond, VA", "Birmingham, AL", "Providence, RI", "Burlington, VT", "Fargo, ND" };
		foreach (string u in us2)
		{
			PlaceFix f = Fix(u);
			Assert.Equal("US", f.Country);
		}
		string[] ca = { "Montreal, QC", "Calgary, AB", "Ottawa, ON", "Edmonton, AB", "Winnipeg, MB", "Halifax, NS", "Victoria, BC", "Saskatoon, SK", "Regina, SK", "St. John's, NL", "Fredericton, NB", "Charlottetown, PE", "Whitehorse, YT", "Quebec City, QC", "Hamilton, ON" };
		foreach (string c in ca)
		{
			Assert.Equal("CA", Fix(c).Country);
		}
		string[] au = { "Melbourne, VIC", "Brisbane, QLD", "Adelaide, SA", "Canberra, ACT", "Darwin, NT", "Hobart, TAS", "Gold Coast, QLD", "Newcastle, NSW", "Cairns, QLD", "Townsville, QLD" };
		foreach (string a in au)
		{
			Assert.Equal("AU", Fix(a).Country);
		}
	}

	[Fact]
	public void TheListIsOneCompressedFileOfShards_AndNoShardIsLarge()
	{
		string path = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.AnyPlace", "Data", "places.bin");
		long size = new FileInfo(path).Length;
		Assert.InRange(size, 20_000_000, 120_000_000);
		Assert.True(new FileInfo(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.AnyPlace", "Data", "regions.txt")).Length < 10_000);
		// the first bytes name the format and the index says where each shard is: a lookup reads one of them
		byte[] head = new byte[12];
		using (FileStream f = File.OpenRead(path))
		{
			f.Read(head, 0, 12);
		}
		Assert.Equal("TPLC1", System.Text.Encoding.ASCII.GetString(head, 0, 5));
		Assert.True(Gazetteer.CountsByCountry.Count >= 220, "countries with places: " + Gazetteer.CountsByCountry.Count);
	}

	[Fact]
	public void CoordinatesAndOtherFormsAreNotAffected()
	{
		Assert.Equal(PlaceKind.Decimal, Fix("42.36, -71.06").Kind);
		Assert.Equal(PlaceKind.PlusCode, Fix("87JC9VQ5+WQ").Kind);
		Assert.Equal(PlaceKind.Utm, Fix("19T 330000 4690000").Kind);
	}

}
