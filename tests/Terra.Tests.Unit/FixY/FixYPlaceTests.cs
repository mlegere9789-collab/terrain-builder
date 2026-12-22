using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// The place box understands what an English-speaking person types (fix round Y): "boston, ma", "Boston MA", "austin tx", "portland, or" against "portland, me",
/// the state decides, a name that several places share asks "which one?" and never guesses, and what the box cannot find is said in one short line.
/// </summary>
[Collection("Localization")]
public sealed class FixYPlaceTests
{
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
	[InlineData("boston", "US", 42.36, -71.06)]
	[InlineData("  BOSTON ,   Ma  ", "US", 42.36, -71.06)]
	[InlineData("Boston, MA, USA", "US", 42.36, -71.06)]
	[InlineData("Boston, Mass.", "US", 42.36, -71.06)]
	[InlineData("boston massachusetts usa", "US", 42.36, -71.06)]
	[InlineData("new york, ny", "US", 40.71, -74.01)]
	[InlineData("New York NY", "US", 40.71, -74.01)]
	[InlineData("new york", "US", 40.71, -74.01)]
	[InlineData("New York City", "US", 40.71, -74.01)]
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
		Assert.Empty(f.Warnings);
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
	[InlineData("portland", "Portland, OR", "Portland, ME")]
	[InlineData("Cambridge", "Cambridge, MA", "Cambridge, England")]
	[InlineData("paris", "Paris, France", "Paris, TX")]
	[InlineData("springfield", "Springfield, MA", "Springfield, MO")]
	[InlineData("vancouver", "Vancouver, BC", "Vancouver, WA")]
	[InlineData("london", "London, England", "London, ON")]
	[InlineData("Paris, US", "Paris, TX", "Paris, TX")]
	public void ANameThatSeveralPlacesShareAsksWhichOne_AndNeverGuesses(string typed, string a, string b)
	{
		if (typed == "Paris, US")
		{
			// one candidate in the country: it resolves
			Assert.Equal("Paris, TX, US", Fix(typed).Label);
			return;
		}
		Msg e = Error(typed);
		Assert.Equal("E1410", e.Code);
		string text = e.ToString();
		Assert.Contains("Which one?", text);
		Assert.Contains(a, text);
		Assert.Contains(b, text);
		IReadOnlyList<PlaceChoice> choices = PlaceParser.Choices(typed);
		Assert.True(choices.Count >= 2);
		Assert.Contains(choices, c => c.Typed == a);
		Assert.Contains(choices, c => c.Typed == b);
		// largest first
		Assert.True(choices[0].Fix.AccuracyM >= choices[choices.Count - 1].Fix.AccuracyM);
	}

	[Fact]
	public void EveryTypedFormOfAChoiceNamesThatPlace()
	{
		foreach (string typed in new[] { "portland", "cambridge", "paris", "springfield", "vancouver", "london", "sydney", "georgetown", "washington", "columbus", "richmond" })
		{
			IReadOnlyList<PlaceChoice> choices = PlaceParser.Choices(typed);
			Assert.True(choices.Count >= 2, typed);
			foreach (PlaceChoice c in choices)
			{
				IReadOnlyList<GazetteerPlace> again = PlaceNames.Lookup(c.Typed);
				Assert.True(again.Any(p => Math.Abs(p.Lat - c.Fix.Lat) < 1e-9 && Math.Abs(p.Lon - c.Fix.Lon) < 1e-9), typed + " -> " + c.Typed);
			}
		}
	}

	[Fact]
	public void EveryPlaceOfTheListIsFoundAgainByWhatItIsTypedAs()
	{
		int several = 0;
		foreach (GazetteerPlace p in Gazetteer.All)
		{
			IReadOnlyList<GazetteerPlace> r = PlaceNames.Lookup(p.TypedForm);
			Assert.True(r.Any(q => q == p), p.TypedForm + " does not find itself");
			if (r.Count > 1)
			{
				several++; // two places of one name in one state or country (the list has a few)
			}
		}
		Assert.True(several < Gazetteer.All.Count / 20, "too many places that a typed form cannot tell apart: " + several);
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
	public async Task AnAmbiguousNameNeverGoesOnline()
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
		foreach (GazetteerPlace p in Gazetteer.All.Where(x => x.Region.Length > 0))
		{
			Assert.True(Regions.Find(p.Iso2, p.Region) != null, p.Name + " " + p.Iso2 + " " + p.Region);
		}
		foreach (string iso in new[] { "US", "CA", "AU", "GB" })
		{
			Assert.True(Gazetteer.All.Where(x => x.Iso2 == iso).All(x => x.Region.Length > 0 || x.Rank <= 2 || x.PopK == 0), iso + " has places without a region");
		}
	}

	[Fact]
	public void TheListHoldsTheLargeCitiesOfTheEnglishSpeakingCountriesAndTheCapitalsOfTheWorld()
	{
		IReadOnlyList<GazetteerPlace> all = Gazetteer.All;
		Assert.InRange(all.Count, 4000, 9000);
		Assert.True(all.Count(p => p.Iso2 == "US" && p.PopK >= 200) >= 130, "the largest US cities");
		Assert.True(all.Count(p => p.Iso2 == "US" && p.PopK >= 100) >= 150, "at least the 150 largest US metro areas have a principal city of 100,000");
		Assert.True(all.Count(p => p.Iso2 == "CA" && p.PopK >= 100) >= 60);
		Assert.True(all.Count(p => p.Iso2 == "AU" && p.PopK >= 100) >= 15);
		Assert.Equal(51, all.Where(p => p.Iso2 == "US").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count());
		Assert.True(all.Where(p => p.Iso2 == "CA").Select(p => p.Region).Where(r => r.Length > 0).Distinct().Count() >= 10);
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
	public void TheListIsCompact()
	{
		string path = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.AnyPlace", "Data", "gazetteer.txt");
		Assert.True(new FileInfo(path).Length < 400_000, "the gazetteer must stay a few hundred KB at most");
		Assert.True(new FileInfo(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.AnyPlace", "Data", "regions.txt")).Length < 10_000);
	}

	[Fact]
	public void CoordinatesAndOtherFormsAreNotAffected()
	{
		Assert.Equal(PlaceKind.Decimal, Fix("42.36, -71.06").Kind);
		Assert.Equal(PlaceKind.PlusCode, Fix("87JC9VQ5+WQ").Kind);
		Assert.Equal(PlaceKind.Utm, Fix("19T 330000 4690000").Kind);
	}

	[Fact]
	public void TheMessageForSeveralPlacesIsShort()
	{
		Msg e = Error("springfield");
		Assert.True(e.ToString().Length < 520, e.ToString().Length.ToString());
		Assert.Contains("and ", e.Evidence);
	}
}
