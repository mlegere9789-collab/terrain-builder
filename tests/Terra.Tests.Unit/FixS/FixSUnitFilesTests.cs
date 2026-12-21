using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Terra.Geodesy;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>
/// QC-11 B-2 and m-3. The IFC file stated the US survey foot as 0.304801 m: a reader that converts the map origin with the stated factor put Texas Central 1.2 m east and 3.9 m north of its place.
/// Every other place that converts feet is audited here by a number that does not come from the code under test: the factors of the international foot (0.3048) and of the US survey foot
/// (1200/3937) are the definitions, and the position of the model in the world is rebuilt from what the FILE states and compared with the metre export of the same model to 0.5 mm.
/// </summary>
public sealed class FixSUnitFilesTests
{
	private const double Foot = 0.3048;
	private const double FootUs = 1200.0 / 3937.0;

	public static IEnumerable<object[]> Cases()
	{
		// name, crs, horizontal unit, vertical unit, origin (metres)
		yield return new object[] { "metre", "EPSG:32614", 1.0, 1.0, 621500.0, 4831200.0, 135.5 };
		yield return new object[] { "foot", "EPSG:2992", Foot, Foot, 1234567.89 * Foot, 765432.1 * Foot, 30.0 };
		yield return new object[] { "ftUS Texas Central", "EPSG:2277", FootUs, FootUs, 3113838.916667 * FootUs, 10069861.75 * FootUs, 140.0 };
		yield return new object[] { "ftUS Colorado Central", "EPSG:2232", FootUs, FootUs, 3100000.5 * FootUs, 1700000.25 * FootUs, 1609.0 };
		yield return new object[] { "ftUS plan, metre height", "EPSG:2277", FootUs, 1.0, 3113838.916667 * FootUs, 10069861.75 * FootUs, 140.0 };
	}

	private static CityModel Model(string crs, double h, double v, double ox, double oy, double oz, string vertical = "")
	{
		CityModel m = CityTestData.Run("detached", true).Model.Clone();
		m.Crs = crs;
		m.VerticalCrs = vertical;
		m.HorizontalToMetre = h;
		m.VerticalToMetre = v;
		m.OriginX = ox;
		m.OriginY = oy;
		m.OriginZ = oz;
		return m;
	}

	private static (double X, double Y, double Z) ExpectedMin(CityModel m)
	{
		double x = double.MaxValue, y = double.MaxValue, z = double.MaxValue;
		foreach (ExportItem it in ExportCommon.Items(m))
		{
			for (int i = 0; i < it.Mesh.Pos.Count / 3; i++)
			{
				x = Math.Min(x, it.Mesh.Pos[i * 3] + m.OriginX);
				y = Math.Min(y, it.Mesh.Pos[i * 3 + 1] + m.OriginY);
				z = Math.Min(z, it.Mesh.Pos[i * 3 + 2] + m.OriginZ);
			}
		}
		return (x, y, z);
	}

	private static double Num(string s) => double.Parse(s, CultureInfo.InvariantCulture);

	/// <summary>What a reader would do with the file: a unit named "US survey foot" is 1200/3937 m, "foot" is 0.3048 m; the factor the file states must agree with its own name to 1e-9.</summary>
	private static double UnitFromName(string name) => name switch
	{
		"metre" => 1.0,
		"foot" => Foot,
		"US survey foot" => FootUs,
		_ => throw new Xunit.Sdk.XunitException("unit name not understood: " + name)
	};

	[Theory]
	[MemberData(nameof(Cases))]
	public void Ifc_StatesTheUnitFactorExactly_AndTheMapOriginLandsWithin_HalfAMillimetre(string name, string crs, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(crs, h, v, ox, oy, oz);
		string ifc = IfcWriter.ToIfc(m);
		bool foot = ifc.Contains("IFCCONVERSIONBASEDUNIT");
		double stated = 1.0;
		if (foot)
		{
			Match f = Regex.Match(ifc, @"IFCCONVERSIONBASEDUNIT\(#\d+,\.LENGTHUNIT\.,'([^']+)',#(\d+)\)");
			Assert.True(f.Success, "no conversion based unit");
			Match mu = Regex.Match(ifc, @"#" + f.Groups[2].Value + @"=IFCMEASUREWITHUNIT\(IFCLENGTHMEASURE\(([-0-9.eE+]+)\),");
			Assert.True(mu.Success, "no measure with unit");
			stated = Num(mu.Groups[1].Value);
			Assert.Equal(UnitFromName(f.Groups[1].Value), stated, 12);   // the name and the factor agree
			Assert.Equal(h, stated, 12);
		}
		Match mc = Regex.Match(ifc, @"IFCMAPCONVERSION\(#\d+,#\d+,([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+)\)");
		Assert.True(mc.Success);
		double e0 = Num(mc.Groups[1].Value), n0 = Num(mc.Groups[2].Value), h0 = Num(mc.Groups[3].Value), scale = Num(mc.Groups[6].Value);
		Assert.Equal(1.0 / stated, scale, 12);
		double lx = double.MaxValue, ly = double.MaxValue, lz = double.MaxValue;
		foreach (Match pl in Regex.Matches(ifc, @"IFCCARTESIANPOINTLIST3D\(\((.*?)\)\);"))
		{
			foreach (Match p in Regex.Matches(pl.Groups[1].Value, @"\(([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+)\)"))
			{
				lx = Math.Min(lx, Num(p.Groups[1].Value));
				ly = Math.Min(ly, Num(p.Groups[2].Value));
				lz = Math.Min(lz, Num(p.Groups[3].Value));
			}
		}
		// map coordinate = origin + scale * local, in the one map unit the file states; metres = map coordinate * the stated factor
		(double X, double Y, double Z) world = ((e0 + scale * lx) * stated, (n0 + scale * ly) * stated, (h0 + scale * lz) * stated);
		(double X, double Y, double Z) want = ExpectedMin(m);
		Assert.True(Math.Abs(world.X - want.X) < 5e-4 && Math.Abs(world.Y - want.Y) < 5e-4, $"{name}: IFC puts the minimum corner at {world.X:F4},{world.Y:F4} m, the model is at {want.X:F4},{want.Y:F4} m");
		if (Math.Abs(h - v) < 1e-12)
		{
			Assert.True(Math.Abs(world.Z - want.Z) < 5e-4, $"{name}: IFC height {world.Z:F4} m, model {want.Z:F4} m");
		}
	}

	[Fact]
	public void TheOldRoundedFactorWouldHaveMovedTexasByMetres()
	{
		// the audit's own arithmetic: 0.304801 against the definition of the US survey foot, at the eastings and northings of the finding
		double dE = 3113838.916667 * (0.304801 - FootUs);
		double dN = 10069861.75 * (0.304801 - FootUs);
		Assert.InRange(dE, 1.2, 1.25);
		Assert.InRange(dN, 3.9, 3.95);
	}

	[Theory]
	[MemberData(nameof(Cases))]
	public void CityJson_VerticesAndUnitNamesAgreeWithTheMetreModel(string name, string crs, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(crs, h, v, ox, oy, oz);
		using JsonDocument d = JsonDocument.Parse(CityJsonWriter.ToCityJson(m));
		JsonElement md = d.RootElement.GetProperty("metadata");
		double hu = UnitFromName(md.GetProperty("horizontalUnit").GetString());
		double vu = UnitFromName(md.GetProperty("verticalUnit").GetString());
		Assert.Equal(h, hu, 12);
		Assert.Equal(v, vu, 12);
		double[] sc = d.RootElement.GetProperty("transform").GetProperty("scale").EnumerateArray().Select(e => e.GetDouble()).ToArray();
		double[] tr = d.RootElement.GetProperty("transform").GetProperty("translate").EnumerateArray().Select(e => e.GetDouble()).ToArray();
		double x = double.MaxValue, y = double.MaxValue, z = double.MaxValue;
		foreach (JsonElement vtx in d.RootElement.GetProperty("vertices").EnumerateArray())
		{
			x = Math.Min(x, vtx[0].GetDouble() * sc[0] + tr[0]);
			y = Math.Min(y, vtx[1].GetDouble() * sc[1] + tr[1]);
			z = Math.Min(z, vtx[2].GetDouble() * sc[2] + tr[2]);
		}
		(double X, double Y, double Z) want = ExpectedMin(m);
		Assert.True(Math.Abs(x * hu - want.X) < 5e-4 && Math.Abs(y * hu - want.Y) < 5e-4 && Math.Abs(z * vu - want.Z) < 5e-4, $"{name}: CityJSON corner {x * hu:F4},{y * hu:F4},{z * vu:F4} m, model {want.X:F4},{want.Y:F4},{want.Z:F4} m");
	}

	[Fact]
	public void EveryPlaceThatNamesALengthUnit_TellsTheTwoFeetApart()
	{
		Assert.Equal("foot", ExportCommon.UnitName(Foot));
		Assert.Equal("US survey foot", ExportCommon.UnitName(FootUs));
		Assert.Equal("international feet", CityPreflight.UnitName(Foot));
		Assert.Equal("US survey feet", CityPreflight.UnitName(FootUs));
		Assert.StartsWith("international foot", LengthUnits.DescribeUnit(Foot));
		Assert.StartsWith("US survey foot", LengthUnits.DescribeUnit(FootUs));
		Assert.Equal("ft", Terra.Pipeline.CrsUnits.SymbolOf(Foot));
		Assert.Equal("US ft", Terra.Pipeline.CrsUnits.SymbolOf(FootUs));
		// the CRS registry's own units are the definitions
		Assert.Equal(Foot, ((ProjectedCrs)CrsRegistry.Get("EPSG:2992")).UnitToMetre, 15);
		Assert.Equal(FootUs, ((ProjectedCrs)CrsRegistry.Get("EPSG:2277")).UnitToMetre, 15);
		Assert.Equal(FootUs, ((VerticalCrs)CrsRegistry.Get("EPSG:6360")).UnitToMetre, 15);
		Assert.Equal(Foot, ((VerticalCrs)CrsRegistry.Get("EPSG:8228")).UnitToMetre, 15);
		// the PROJ-string units and the GeoTIFF unit codes
		Assert.Equal(FootUs, ((ProjectedCrs)CrsParser.Parse("+proj=tmerc +lat_0=0 +lon_0=-100 +k=1 +x_0=0 +y_0=0 +ellps=GRS80 +units=us-ft +no_defs")).UnitToMetre, 15);
		Assert.Equal(Foot, ((ProjectedCrs)CrsParser.Parse("+proj=tmerc +lat_0=0 +lon_0=-100 +k=1 +x_0=0 +y_0=0 +ellps=GRS80 +units=ft +no_defs")).UnitToMetre, 15);
		Assert.Equal(FootUs, GeoKeyCrs.LinearUnitMetres(9003, null).Value, 15);
		Assert.Equal(Foot, GeoKeyCrs.LinearUnitMetres(9002, null).Value, 15);
		// the Terra.Core export unit "ft" is the international foot and says so in its stamp
		Assert.Equal(Foot, ExportUnits.Feet.MetersPerUnit, 15);
		Assert.Contains("0.3048 m", ExportUnits.Feet.Stamp);
	}

	[Fact]
	public void TheHeightSystemIsStatedInCityJsonAndIfc()
	{
		CityModel m = Model("EPSG:28992", 1.0, 1.0, 136000.0, 455000.0, 3.0, "EPSG:5709");
		using JsonDocument d = JsonDocument.Parse(CityJsonWriter.ToCityJson(m));
		string rs = d.RootElement.GetProperty("metadata").GetProperty("referenceSystem").GetString();
		Assert.Equal("https://www.opengis.net/def/crs-compound?1=https://www.opengis.net/def/crs/EPSG/0/28992&2=https://www.opengis.net/def/crs/EPSG/0/5709", rs);
		Assert.Contains("5709", d.RootElement.GetProperty("metadata").GetProperty("verticalReferenceSystem").GetString());
		string ifc = IfcWriter.ToIfc(m);
		Assert.Contains("IFCPROJECTEDCRS('EPSG:28992','Height system: ", ifc);
		Assert.Matches(@"IFCPROJECTEDCRS\('EPSG:28992','[^']*',\$,'EPSG:5709',\$,\$,#\d+\)", ifc);
		// a model without a stated height system keeps the plain plan reference, nothing invented
		CityModel plain = Model("EPSG:28992", 1.0, 1.0, 136000.0, 455000.0, 3.0);
		using JsonDocument d2 = JsonDocument.Parse(CityJsonWriter.ToCityJson(plain));
		Assert.Equal("https://www.opengis.net/def/crs/EPSG/0/28992", d2.RootElement.GetProperty("metadata").GetProperty("referenceSystem").GetString());
		Assert.False(d2.RootElement.GetProperty("metadata").TryGetProperty("verticalReferenceSystem", out _));
		Assert.Contains("IFCPROJECTEDCRS('EPSG:28992',$,$,$,$,$,#", IfcWriter.ToIfc(plain));
		// a compound plan CRS states both without a separate vertical field
		CityModel compound = Model("EPSG:2277+6360", FootUs, FootUs, 3113838.9 * FootUs, 10069861.75 * FootUs, 140.0);
		using JsonDocument d3 = JsonDocument.Parse(CityJsonWriter.ToCityJson(compound));
		Assert.EndsWith("&2=https://www.opengis.net/def/crs/EPSG/0/6360", d3.RootElement.GetProperty("metadata").GetProperty("referenceSystem").GetString());
	}

	[Fact]
	public void TheFootOfEveryWriterThatStatesAUnit_IsTheInternationalFoot_AndTheRhinoTablesKnowBothFeet()
	{
		ExportUnits f = ExportUnits.Feet;
		Assert.Equal(Foot, f.MetersPerUnit, 15);
		Assert.Equal("foot", f.ThreeMfUnit);
		Assert.Equal(2, f.DxfInsUnits);          // DXF $INSUNITS 2 = feet (21 would be the US survey foot)
		Assert.Equal(4, f.IgesUnitFlag);
		Assert.Equal("FT", f.IgesUnitName);
		Assert.Equal(30.48, f.FbxUnitScaleFactor, 12);   // FBX counts centimetres per unit
		Assert.Contains("0.3048 m", f.Stamp);
		// a written STEP file states the foot with its exact factor, not a rounded one
		string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fixs-step-" + Guid.NewGuid().ToString("N"));
		System.IO.Directory.CreateDirectory(dir);
		try
		{
			var mesh = new Terra.IO.MeshData(new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 }, new[] { 0, 1, 2 });
			string step = System.IO.Path.Combine(dir, "t.step");
			Terra.IO.StepFormat.Write(step, mesh, new Terra.IO.StepOptions { Units = f });
			string text = System.IO.File.ReadAllText(step);
			Assert.Contains("FOOT", text);
			// the foot is stated against the millimetre: 304.8 mm (to the last digit of a double)
			Match mm = Regex.Match(text, @"LENGTH_MEASURE\(([-0-9.eE+]+)\),#\d+\)");
			Assert.True(mm.Success, "no length measure for the foot");
			Assert.Equal(304.8, Num(mm.Groups[1].Value), 9);
			Assert.DoesNotContain("304.801", text);
		}
		finally { try { System.IO.Directory.Delete(dir, true); } catch (System.IO.IOException) { } }
		// the tables that turn a Rhino document's unit into metres hold both feet
		Assert.Equal(Foot, Terra.Flora.FloraUnits.MetresPerUnit("Feet"), 15);
		Assert.Equal(FootUs, Terra.Flora.FloraUnits.MetresPerUnit("UsSurveyFeet"), 15);
		Assert.Equal(1.0 / Foot, CityUnitTable.ModelUnitsPerMetre("Feet", out bool assumed), 12);
		Assert.False(assumed);
	}
}
