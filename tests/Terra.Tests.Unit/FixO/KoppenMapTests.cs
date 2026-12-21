using System;
using System.Globalization;
using Terra.Env;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>M3.a (fix agent O): the climate zone of a site offline comes from a bundled world map by where the place is, never from the latitude alone.</summary>
[Collection("Localization")]
public sealed class KoppenMapTests
{
	[Theory]
	[InlineData(-33.05, -71.62, "Csb")]    // Valparaiso: the latitude-only guess said Cfa
	[InlineData(30.27, -97.74, "Cfa")]     // Austin
	[InlineData(52.09, 5.12, "Cfb")]       // Utrecht
	[InlineData(35.01, 135.77, "Cfa")]     // Kyoto
	[InlineData(1.35, 103.82, "Af")]       // Singapore
	[InlineData(30.04, 31.24, "BWh")]      // Cairo
	[InlineData(-31.95, 115.86, "Csa")]    // Perth
	[InlineData(-33.87, 151.2, "Cfa")]     // Sydney
	[InlineData(25.2, 55.27, "BWh")]       // Dubai
	[InlineData(-80.0, 0.0, "EF")]         // the Antarctic plateau
	[InlineData(-12.05, -77.04, "BWh")]    // Lima
	[InlineData(46.95, 7.45, "Cfb")]       // Bern
	[InlineData(-33.92, 18.42, "Csb")]     // Cape Town
	[InlineData(4.71, -74.07, "Cfb")]      // Bogota
	[InlineData(-15.8, -47.9, "Aw")]       // Brasilia
	[InlineData(19.43, -99.13, "Cwb")]     // Mexico City
	public void ASiteIsClassifiedByWhereItIs(double lat, double lon, string zone)
	{
		Assert.Equal(zone, KoppenMap.Lookup(lat, lon));
	}

	[Fact]
	public void TheLatitudeOnlyGuessIsGoneFromTheSiteReportAndTheOpenSeaIsUnknown()
	{
		// the same latitude band gives different classes at different longitudes: the map sees it, a latitude guess cannot
		Assert.NotEqual(KoppenMap.Lookup(-33.0, -71.6), KoppenMap.Lookup(-33.9, 151.2));
		Assert.Equal("", KoppenMap.Lookup(20.0, -30.0));
		Assert.Equal("", KoppenMap.Lookup(double.NaN, 0));
		Assert.Equal("", KoppenMap.Lookup(95.0, 0));
		// the longitude wraps
		Assert.Equal(KoppenMap.Lookup(-17.0, 179.9), KoppenMap.Lookup(-17.0, -180.1));
		Assert.Equal(KoppenMap.Lookup(35.0, 135.0), KoppenMap.Lookup(35.0, 135.0 + 360.0));
		// a coast whose own cell is sea takes the nearest land within one degree; the open sea stays unknown
		Assert.NotEqual("", KoppenMap.LookupNear(-33.0, -72.3));
		Assert.Equal("", KoppenMap.LookupNear(20.0, -30.0));
		string src = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Env/Terra.Env/EnvService.cs");
		Assert.DoesNotContain("FromLatitude", src);
		Assert.Contains("KoppenMap.LookupNear", src);
	}

	[Fact]
	public void TheMapHasTheNamesOfEveryClassAndLandAndSeaInPlausibleShares()
	{
		Assert.Equal(32, KoppenMap.Names.Length);
		int land = 0, total = 0;
		for (double lat = -89.75; lat < 90; lat += 1.0)
		{
			for (double lon = -179.75; lon < 180; lon += 1.0)
			{
				total++;
				if (KoppenMap.Lookup(lat, lon).Length > 0) { land++; }
			}
		}
		double share = (double)land / total;
		Assert.InRange(share, 0.25, 0.40);   // land and ice are about 29 percent of the Earth; a 0.5 degree cell with any land counts as land, which adds the coasts
		foreach (string name in KoppenMap.Names)
		{
			Assert.True(name.Length == 0 || name.Length <= 3);
		}
	}

	[Fact]
	public void TheDocumentsRecordTheMapItsLicenceAndItsLimits()
	{
		string notices = Terra.Tests.FixK.KTestKit.ReadRepo("docs/THIRD-PARTY-NOTICES.md");
		Assert.Contains("koppen_geiger_0p5deg.bin.gz", notices);
		Assert.Contains("BSD 3-Clause", notices);
		Assert.Contains("Rubel", notices);
		string prov = Terra.Tests.FixK.KTestKit.ReadRepo("docs/PROVENANCE.md");
		Assert.Contains("0e51aef0d075a956637d920396df8f654f6a53c8a753c2810ac952569cf330ed", prov);
		Assert.Contains("Beck", prov);
	}
}
