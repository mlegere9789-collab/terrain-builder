using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Terra.City;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m6: in a city export for a CRS in feet, the attributes of the objects are in the same unit as their geometry and the files say which unit that is; the city DXF states its unit.</summary>
[Collection("CitySerial")]
public sealed class CityUnitsTests
{
	private static CityModel Model(double h, double v, string crs)
	{
		CityModel m = CityTestData.Run("detached", true).Model.Clone();
		m.Crs = crs;
		m.HorizontalToMetre = h;
		m.VerticalToMetre = v;
		m.OriginX = 1234567.0 * h;
		m.OriginY = 765432.0 * h;
		m.OriginZ = 30.0;
		return m;
	}

	private static (double zMin, double zMax) ZRange(JsonElement root, JsonElement obj)
	{
		JsonElement t = root.GetProperty("transform");
		double s = t.GetProperty("scale")[2].GetDouble();
		double tr = t.GetProperty("translate")[2].GetDouble();
		JsonElement verts = root.GetProperty("vertices");
		double lo = double.MaxValue, hi = double.MinValue;
		foreach (JsonElement geom in obj.GetProperty("geometry").EnumerateArray())
		{
			foreach (JsonElement shell in geom.GetProperty("boundaries").EnumerateArray())
			{
				foreach (JsonElement face in shell.EnumerateArray())
				{
					foreach (JsonElement ring in face.EnumerateArray())
					{
						foreach (JsonElement idx in ring.EnumerateArray())
						{
							double z = verts[idx.GetInt32()][2].GetInt64() * s + tr;
							lo = Math.Min(lo, z);
							hi = Math.Max(hi, z);
						}
					}
				}
			}
		}
		return (lo, hi);
	}

	[Theory]
	[InlineData(1.0, 1.0, "EPSG:28992", "metre")]
	[InlineData(0.3048, 0.3048, "EPSG:2277", "foot")]
	[InlineData(1200.0 / 3937.0, 1200.0 / 3937.0, "EPSG:2263", "US survey foot")]
	public void TheAttributesOfEveryObjectAreInTheUnitOfItsGeometryAndTheFileNamesTheUnit(double h, double v, string crs, string unitName)
	{
		CityModel m = Model(h, v, crs);
		using JsonDocument doc = JsonDocument.Parse(CityJsonWriter.ToCityJson(m));
		JsonElement root = doc.RootElement;
		Assert.Equal(unitName, root.GetProperty("metadata").GetProperty("horizontalUnit").GetString());
		Assert.Equal(unitName, root.GetProperty("metadata").GetProperty("verticalUnit").GetString());
		Assert.Contains("units", root.GetProperty("metadata").GetProperty("unitNote").GetString());
		int checkedObjects = 0;
		foreach (JsonProperty p in root.GetProperty("CityObjects").EnumerateObject())
		{
			if (p.Value.GetProperty("type").GetString() != "Building")
			{
				continue;
			}
			JsonElement attr = p.Value.GetProperty("attributes");
			(double zMin, double zMax) = ZRange(root, p.Value);
			CityObject src = m.Objects.First(o => o.Id == p.Name);
			// the height attribute is the height of the geometry in the same unit (the model keeps metres)
			Assert.Equal(src.Height / v, attr.GetProperty("measuredHeight").GetDouble(), 2);
			Assert.Equal(src.EaveHeight / v, attr.GetProperty("eaveHeight").GetDouble(), 2);
			Assert.Equal(src.Area / (h * h), attr.GetProperty("footprintArea").GetDouble(), 1);
			// and it is the extent of the vertices in that unit: height from the lowest vertex to the highest, within the part of the roof above the base
			double geomHeight = zMax - zMin;
			Assert.InRange(attr.GetProperty("measuredHeight").GetDouble(), 0.3 * geomHeight, geomHeight * 1.05);
			checkedObjects++;
		}
		Assert.True(checkedObjects >= 3, "buildings checked: " + checkedObjects);
	}

	[Fact]
	public void AFootModelAndAMetreModelOfTheSameBuildingsGiveHeightsInTheRatioOfTheUnits()
	{
		using JsonDocument metre = JsonDocument.Parse(CityJsonWriter.ToCityJson(Model(1.0, 1.0, "EPSG:28992")));
		using JsonDocument foot = JsonDocument.Parse(CityJsonWriter.ToCityJson(Model(0.3048, 0.3048, "EPSG:2277")));
		foreach (JsonProperty p in metre.RootElement.GetProperty("CityObjects").EnumerateObject())
		{
			double hm = p.Value.GetProperty("attributes").GetProperty("measuredHeight").GetDouble();
			double hf = foot.RootElement.GetProperty("CityObjects").GetProperty(p.Name).GetProperty("attributes").GetProperty("measuredHeight").GetDouble();
			Assert.Equal(hm / 0.3048, hf, 2);
			double am = p.Value.GetProperty("attributes").GetProperty("footprintArea").GetDouble();
			double af = foot.RootElement.GetProperty("CityObjects").GetProperty(p.Name).GetProperty("attributes").GetProperty("footprintArea").GetDouble();
			Assert.Equal(am / (0.3048 * 0.3048), af, 0);
		}
	}

	[Theory]
	[InlineData(1.0, "EPSG:28992")]
	[InlineData(1200.0 / 3937.0, "EPSG:2263")]
	public void TheCityDxfIsAnR2000FileThatStatesItsUnitInTheHeader(double h, string crs)
	{
		string dxf = CityExporter.ToDxf(Model(h, h, crs));
		Assert.Equal("", ExportChecks.Dxf(dxf));
		string[] lines = dxf.Split('\n');
		int ver = Array.IndexOf(lines, "$ACADVER");
		Assert.True(ver > 0);
		Assert.Equal("AC1015", lines[ver + 2]);
		int u = Array.IndexOf(lines, "$INSUNITS");
		Assert.True(u > 0, "no $INSUNITS");
		Assert.Equal("70", lines[u + 1].Trim());
		// the local coordinates are metres whatever the unit of the CRS: 6 = metres
		Assert.Equal("6", lines[u + 2]);
		Assert.Contains("horizontal_unit_m=", dxf);
	}
}
