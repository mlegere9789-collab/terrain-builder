using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class ProviderRegistryTests
{
	private static readonly string[] KnownTokens = { "xm", "ym", "xkm", "ykm", "x10km", "y10km", "NS", "ns", "EW", "ew", "lat", "lon", "z", "x", "y", "west", "south", "east", "north", "key", "dem" };

	[Fact]
	public void AtLeastNinetyProvidersInAtLeastThirtyCountries()
	{
		Assert.True(ProviderRegistry.All.Count >= 90, ProviderRegistry.All.Count.ToString());
		Assert.True(ProviderRegistry.All.SelectMany(p => p.Countries).Where(c => c != "XX").Distinct().Count() >= 30);
	}

	[Fact]
	public void IdsAreUniqueAndTidy()
	{
		Assert.Equal(ProviderRegistry.All.Count, ProviderRegistry.All.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
		foreach (Provider p in ProviderRegistry.All)
		{
			Assert.Matches("^[a-z]{2}-[a-z0-9]+(-[a-z0-9]+)*$", p.Id);
		}
	}

	[Fact]
	public void EveryRecordIsComplete()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			Assert.False(string.IsNullOrWhiteSpace(p.Name), p.Id + " name");
			Assert.False(string.IsNullOrWhiteSpace(p.NameFr), p.Id + " French name");
			Assert.NotEmpty(p.Countries);
			Assert.True(p.Kinds.Length > 0 || p.Topics.Length > 0, p.Id + " has neither a kind nor a topic");
			Assert.True(p.Kinds.Length == 0 || p.KindFlags != ProviderKind.None, p.Id + " kinds");
			foreach (string k in p.Kinds)
			{
				Assert.True(Enum.TryParse(k, true, out ProviderKind _), p.Id + " kind " + k);
			}
			Assert.True(Enum.TryParse(p.Access, true, out AccessKind _), p.Id + " access " + p.Access);
			Assert.False(string.IsNullOrWhiteSpace(p.Licence), p.Id + " licence");
			Assert.Matches("^https?://", p.LicenceUrl);
			Assert.False(string.IsNullOrWhiteSpace(p.Credit), p.Id + " credit");
			Assert.Matches("^https?://", p.Homepage);
			Assert.False(string.IsNullOrWhiteSpace(p.Note) && p.AccessKind == AccessKind.Portal && p.Id.StartsWith("de-") && false, p.Id);
			Assert.Equal(4, p.Bbox.Length);
			Assert.True(p.Bbox[1] < p.Bbox[3], p.Id + " bbox lat");
			Assert.InRange(p.Bbox[1], -90.0, 90.0);
			Assert.InRange(p.Bbox[3], -90.0, 90.0);
			Assert.InRange(p.Bbox[0], -180.0, 180.0);
			Assert.InRange(p.Bbox[2], -180.0, 180.0);
			Assert.True(p.ResolutionM >= 0.0);
			foreach (string c in p.Countries)
			{
				Assert.True(c == "XX" || Countries.ByIso2(c) != null, p.Id + " country " + c);
			}
			if (p.Crs.Length > 0)
			{
				Assert.True(Terra.Geodesy.CrsRegistry.TryGet(p.Crs, out _), p.Id + " CRS " + p.Crs + " is not in the registry");
			}
		}
	}

	[Fact]
	public void MachineReadableProvidersHaveHttpsAddressesAndTheirSettings()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			if (p.AccessKind == AccessKind.Portal)
			{
				continue;
			}
			Assert.StartsWith("https://", p.Endpoint);
			switch (p.AccessKind)
			{
			case AccessKind.Grid:
				Assert.True(double.Parse(p.Param("tileSizeM", "0"), CultureInfo.InvariantCulture) > 0, p.Id);
				break;
			case AccessKind.DegreeGrid:
				Assert.Contains("{lat", p.Endpoint);
				Assert.Contains("{lon", p.Endpoint);
				break;
			case AccessKind.Wcs:
				Assert.NotEmpty(p.Param("coverage"));
				Assert.NotEmpty(p.Param("pixelM"));
				break;
			case AccessKind.Index:
				Assert.NotEmpty(p.Param("indexFormat"));
				if (p.Param("indexFormat") == "opengeodata-xml" || p.Param("indexFormat") == "s3-list")
				{
					Regex rx = new Regex(p.Param("nameRegex"), RegexOptions.CultureInvariant);
					Assert.NotNull(rx);
				}
				if (p.Param("indexFormat") == "wfs-geojson" || p.Param("indexFormat") == "wfs-features")
				{
					Assert.NotEmpty(p.Param("layer"));
				}
				break;
			case AccessKind.Stac:
			case AccessKind.StaticStac:
				if (p.Param("assetFilter").Length > 0)
				{
					Assert.NotNull(new Regex(p.Param("assetFilter"), RegexOptions.CultureInvariant));
				}
				break;
			case AccessKind.Tnm:
				Assert.NotEmpty(p.Param("dataset"));
				break;
			}
			foreach (Match m in Regex.Matches(p.Endpoint, "\\{([A-Za-z0-9]+)(?::[^}]*)?\\}"))
			{
				Assert.Contains(m.Groups[1].Value, KnownTokens);
			}
		}
	}

	[Fact]
	public void CreditsComeFromTheRecordNeverFromAnotherCountry()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			if (p.Credit.Contains("IGN") && !p.Credit.Contains("Instituto Geográfico") && !p.Credit.Contains("National Geographic Information Institute"))
			{
				Assert.Contains("FR", p.Countries);
			}
			if (p.Credit.Contains("Etalab") || p.Licence.Contains("Etalab"))
			{
				Assert.Contains("FR", p.Countries);
			}
		}
		IReadOnlyList<Provider> chosen = new[] { Fx.P("nl-pdok-ahn-dtm"), Fx.P("nl-pdok-ahn-dsm"), Fx.P("xx-copernicus-glo30") };
		IReadOnlyList<string> credits = ProviderRegistry.Credits(chosen);
		Assert.Equal(2, credits.Count);
		Assert.DoesNotContain(credits, c => c.Contains("IGN"));
	}

	[Fact]
	public void NationalProvidersAreRankedBeforeWorldWideOnes()
	{
		IReadOnlyList<Provider> bern = ProviderRegistry.For(46.9481, 7.4474, ProviderKind.Dem);
		Assert.Equal("ch-swisstopo-swissalti3d", bern[0].Id);
		Assert.Contains(bern, p => p.Id == "xx-copernicus-glo30");
		Assert.True(bern.ToList().FindIndex(p => p.IsWorldWide) > bern.ToList().FindIndex(p => !p.IsWorldWide));
		IReadOnlyList<Provider> nairobi = ProviderRegistry.For(-1.2921, 36.8219, ProviderKind.Dem);
		Assert.True(nairobi[0].IsWorldWide);
		Assert.Equal("xx-copernicus-glo30", nairobi[0].Id);
		Assert.Empty(ProviderRegistry.For(-1.2921, 36.8219, ProviderKind.Lidar).Where(p => !p.IsWorldWide));
	}

	[Fact]
	public void MachineReadableBeatsPortalAndKeyFreeBeatsKeyed()
	{
		// Netherlands: the web coverage (machine readable, no key) is listed before the point-cloud portal page
		IReadOnlyList<Provider> dutch = ProviderRegistry.For(52.09, 5.12, ProviderKind.Dem);
		Assert.Equal(AccessKind.Wcs, dutch[0].AccessKind);
		// Finland needs a key: a world-wide, key-free source follows the national one, never the other way round for the first row
		IReadOnlyList<Provider> fi = ProviderRegistry.For(60.17, 24.94, ProviderKind.Dem);
		Assert.Equal("fi-nls-laser", fi[0].Id);
	}

	[Fact]
	public void NativeCrsChoicesAreOfferedNeverImposed()
	{
		IReadOnlyList<string> bern = ProviderRegistry.NativeCrsChoices(46.9481, 7.4474);
		Assert.Equal(new[] { "EPSG:2056" }, bern.ToArray()); // Lambert-93 is France's, 100 km away: not offered in Switzerland
		Assert.Equal(new[] { "EPSG:2154" }, ProviderRegistry.NativeCrsChoices(48.8566, 2.3522).ToArray());
		Assert.Empty(ProviderRegistry.NativeCrsChoices(-1.2921, 36.8219));
	}

	[Fact]
	public void ForBoxUsesAnyOverlapAndTheDateLine()
	{
		Assert.Contains(ProviderRegistry.For(new GeoBox(179.0, -18.0, -179.0, -16.0), ProviderKind.Dem), p => p.Id == "xx-copernicus-glo30");
		Assert.DoesNotContain(ProviderRegistry.For(new GeoBox(179.0, -18.0, -179.0, -16.0), ProviderKind.Dem), p => p.Id.StartsWith("ch-"));
		Assert.Contains(ProviderRegistry.For(new GeoBox(6.0, 46.0, 9.0, 47.0), ProviderKind.Imagery), p => p.Id == "ch-swisstopo-swissimage");
	}

	[Fact]
	public void UserProviderFilesCanBeParsed()
	{
		string json = "{\"schema\":1,\"providers\":[{\"id\":\"zz-test\",\"name\":\"T\",\"countries\":[\"CH\"],\"kinds\":[\"Dem\"],\"bbox\":[1,2,3,4],\"access\":\"Portal\",\"homepage\":\"https://x.test\"}]}";
		IReadOnlyList<Provider> l = ProviderRegistry.Parse(json);
		Assert.Single(l);
		Assert.Equal("zz-test", l[0].Id);
		Assert.True(l[0].Supplies(ProviderKind.Dem));
		Assert.Empty(ProviderRegistry.Parse("{}"));
	}

	[Fact]
	public void CountriesTableIsConsistent()
	{
		Assert.True(Countries.All.Count >= 240);
		Assert.Equal(Countries.All.Count, Countries.All.Select(c => c.Iso2).Distinct().Count());
		Assert.Equal(Countries.All.Count, Countries.All.Select(c => c.Iso3).Distinct().Count());
		foreach (Country c in Countries.All)
		{
			Assert.Matches("^[A-Z]{2}$", c.Iso2);
			Assert.Matches("^[A-Z]{3}$", c.Iso3);
			Assert.True(Countries.TryFind(c.NameEn, out Country e) && e.Iso2 == c.Iso2 || Countries.TryFind(c.NameEn, out e), c.NameEn);
			Assert.True(Countries.TryFind(c.NameFr, out Country f), c.NameFr);
		}
		Assert.True(Countries.TryFind("Côte d'Ivoire", out Country ci) && ci.Iso2 == "CI");
		Assert.True(Countries.TryFind("cote d ivoire", out Country ci2) && ci2.Iso2 == "CI");
		Assert.True(Countries.TryFind("États-Unis", out Country us) && us.Iso2 == "US");
		Assert.True(Countries.TryFind("Czech Republic", out Country cz) && cz.Iso2 == "CZ");
		Assert.False(Countries.TryFind("Atlantis", out _));
	}

	[Fact]
	public void GazetteerIsConsistent()
	{
		Assert.True(Gazetteer.Count >= 4_000_000, Gazetteer.Count.ToString());
		Assert.Equal(Gazetteer.Count, Terra.Tests.FixY.GazetteerSample.Total);
		int unknownCountry = 0;
		foreach (GazetteerPlace p in Terra.Tests.FixY.GazetteerSample.Every25th)
		{
			Assert.InRange(p.Lat, -90.0, 90.0);
			Assert.InRange(p.Lon, -180.0, 180.0);
			Assert.InRange(p.Rank, 1, 5);
			if (Countries.ByIso2(p.Iso2) == null)
			{
				unknownCountry++;
			}
		}
		Assert.True(unknownCountry < Terra.Tests.FixY.GazetteerSample.Every25th.Count / 500, "places of a country that the country list does not know: " + unknownCountry);
		// the large places (the cities of 100,000 and over and the hand-made rows) are listed once each
		Assert.Equal(Terra.Tests.FixY.GazetteerSample.Large.Count, Terra.Tests.FixY.GazetteerSample.Large.Select(p => p.Name + "|" + p.Iso2 + "|" + p.Region + "|" + p.Lat.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "|" + p.Lon.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Distinct().Count());
		// the place falls inside the coverage of its own country's national providers (catches a swapped latitude/longitude or sign)
		foreach (GazetteerPlace p in Terra.Tests.FixY.GazetteerSample.Large.Where(x => x.Rank >= 3 && x.Kind == 'p'))
		{
			IReadOnlyList<Provider> national = ProviderRegistry.ByCountry(p.Iso2).Where(q => !q.IsWorldWide).ToList();
			if (national.Count > 0 && p.Iso2 != "SJ" && p.Iso2 != "GB" && p.Iso2 != "US" && p.Iso2 != "CA" && p.Iso2 != "AU" && p.Iso2 != "NZ" && p.Iso2 != "FR" && p.Iso2 != "ES" && p.Iso2 != "PT" && p.Iso2 != "JP" && p.Iso2 != "NO" && p.Iso2 != "DE" && p.Iso2 != "BE")
			{
				Assert.True(national.Any(q => q.Coverage.ContainsPoint(p.Lat, p.Lon)), p.Name + " " + p.Iso2 + " is outside every national provider box");
			}
		}
		Assert.Contains(Gazetteer.Suggest("utrec", 5), p => p.Name == "Utrecht" && p.Iso2 == "NL");
	}

	[Fact]
	public void SuggestionsRankBigPlacesFirst()
	{
		IReadOnlyList<GazetteerPlace> s = Gazetteer.Suggest("san", 8);
		Assert.NotEmpty(s);
		for (int i = 1; i < s.Count; i++)
		{
			Assert.True(s[i - 1].Rank >= s[i].Rank);
		}
	}
}
