using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Geodesy;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m1: a projected definition that names no datum (GEOGCS "GCS_Unknown", DATUM "Unknown", no identifiers) is matched by what it says: its projection, parameters, unit and ellipsoid. When several registry entries
/// fit and nothing tells them apart, the answer is the generic WGS 84 system of that ellipsoid (a UTM zone on WGS 84, EPSG:326xx / 327xx), never the lowest code of some country's datum; the audit says why.
/// </summary>
public sealed class CrsAnonymousWktTests
{
	private static string Utm(int lon0, bool south, string spheroid = "SPHEROID[\"WGS 84\",6378137,298.257223563]", string datum = "Unknown", string geog = "GCS_Unknown")
	{
		return "PROJCS[\"unnamed\",GEOGCS[\"" + geog + "\",DATUM[\"" + datum + "\"," + spheroid + "],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"latitude_of_origin\",0],PARAMETER[\"central_meridian\","
			+ lon0.ToString(CultureInfo.InvariantCulture) + "],PARAMETER[\"scale_factor\",0.9996],PARAMETER[\"false_easting\",500000],PARAMETER[\"false_northing\"," + (south ? "10000000" : "0") + "],UNIT[\"metre\",1]]";
	}

	// zone, central meridian, hemisphere, the code of the UTM zone on WGS 84, a place of the zone (rotated over the continents)
	[Theory]
	[InlineData("Roma", 15, false, "EPSG:32633")]
	[InlineData("Kyoto", 141, false, "EPSG:32654")]
	[InlineData("Nairobi", 39, true, "EPSG:32737")]
	[InlineData("Valparaiso", -69, true, "EPSG:32719")]
	[InlineData("Austin", -99, false, "EPSG:32614")]
	[InlineData("Sydney", 153, true, "EPSG:32756")]
	[InlineData("Reykjavik", -21, false, "EPSG:32627")]
	public void AnAnonymousWgs84UtmDefinitionIsNamedAsAUtmZoneOnWgs84NotAsSomeCountrysDatum(string place, int lon0, bool south, string expected)
	{
		CrsIdentification id = CrsIdentify.FromWkt(Utm(lon0, south));
		Assert.True(id != null && id.Matched, place + ": " + id?.Crs);
		Assert.Equal(expected, id.Crs);
		// the label says what was used: the ellipsoid and the projection, not a datum the definition does not name
		Assert.DoesNotContain("by its definition", id.Basis);
		Assert.Contains("WGS 84", id.Basis);
		Assert.Contains("no datum", id.Basis);
	}

	[Fact]
	public void TheSameAnswerComesFromALasFile()
	{
		var vlr = new LasVlr("LASF_Projection", 2112, "OGC WKT", Encoding.UTF8.GetBytes(Utm(15, false) + "\0"), false);
		var (horizontal, _, basis) = LasCrs.Parse(new[] { vlr });
		Assert.Equal("EPSG:32633", horizontal);
		Assert.Contains("no datum", basis);
	}

	[Theory]
	[InlineData("North American Datum 1983", "D_North_American_1983", "GCS_North_American_1983")]
	[InlineData("a datum that is named in the registry", "D_WGS_1984", "GCS_WGS_1984")]
	public void ADefinitionThatNamesItsDatumStillMatchesByItsDefinition(string why, string datum, string geog)
	{
		string spheroid = datum.Contains("WGS") ? "SPHEROID[\"WGS_1984\",6378137,298.257223563]" : "SPHEROID[\"GRS_1980\",6378137,298.257222101]";
		CrsIdentification id = CrsIdentify.FromWkt(Utm(-123, false, spheroid, datum, geog));
		Assert.True(id.Matched, why + ": " + id.Crs);
		Assert.Equal(datum.Contains("WGS") ? "EPSG:32610" : "EPSG:26910", id.Crs);
	}

	[Fact]
	public void WhenTheCandidatesDoNotAgreeAndNoneIsTheGenericSystemTheDefinitionIsKeptAsItIs()
	{
		// an anonymous GRS 80 UTM definition: ETRS89, NAD83, GDA94, SIRGAS 2000 ... all fit, nothing tells them apart, and no entry is the generic system of this ellipsoid
		string grs80 = "SPHEROID[\"GRS 1980\",6378137,298.257222101]";
		foreach (int lon0 in new[] { 15, -123, 141, -69 })
		{
			string wkt = Utm(lon0, lon0 == -69, grs80);
			CrsIdentification id = CrsIdentify.FromWkt(wkt);
			Assert.NotNull(id);
			var wanted = (ProjectedCrs)WktCrs.Build(WktReader.Parse(wkt));
			var candidates = CrsIdentify.ProjectedCandidates(wanted);
			Assert.True(candidates.Count > 1, "the case needs several candidates: " + candidates.Count);
			// the candidates are different datums (the zones of the national systems of the continent) and no entry is the generic system of this ellipsoid: nothing is chosen, the definition is used as it is
			Assert.False(id.Matched, lon0 + ": " + id.Crs + " " + id.Basis);
			Assert.Contains("used as it is", id.Basis);
		}
	}
}
