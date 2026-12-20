using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.City;
using Xunit;

namespace Terra.Tests.City;

/// <summary>
/// F-10: every exporter of the city module must put the model at the same place in the world whatever the length unit of the CRS
/// (metre, international foot, US survey foot, and a compound CRS whose height unit differs from the plan unit).
/// The test reads each file back, rebuilds the world position (in metres) of the model's minimum corner from what the format itself
/// states, and compares it with the position computed from the model (origin in metres + local metres).
/// </summary>
public class CityExportUnitsTests
{
	public static IEnumerable<object[]> Units()
	{
		// name, horizontal metres per unit, vertical metres per unit, origin x,y,z in metres
		yield return new object[] { "metre", 1.0, 1.0, 621500.0, 4831200.0, 135.5 };
		yield return new object[] { "foot", 0.3048, 0.3048, 1234567.89, 765432.1, 30.0 };
		yield return new object[] { "ftUS", 1200.0 / 3937.0, 1200.0 / 3937.0, 3109901.9167 * 1200.0 / 3937.0, 10069861.75 * 1200.0 / 3937.0, 40.0 };
		yield return new object[] { "ftUS plan + metre height", 1200.0 / 3937.0, 1.0, 3109901.9167 * 1200.0 / 3937.0, 10069861.75 * 1200.0 / 3937.0, 40.0 };
	}

	private static CityModel Model(double h, double v, double ox, double oy, double oz)
	{
		CityModel m = CityTestData.Run("detached", true).Model.Clone();
		m.Crs = "EPSG:2277";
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

	private static (double X, double Y, double Z) HeaderOrigin(string text)
	{
		Match o = Regex.Match(text, @"origin_m=([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+)");
		Assert.True(o.Success, "no origin_m in the header");
		return (Num(o.Groups[1].Value), Num(o.Groups[2].Value), Num(o.Groups[3].Value));
	}

	private static void Close((double X, double Y, double Z) got, (double X, double Y, double Z) want, string what)
	{
		Assert.True(Math.Abs(got.X - want.X) < 0.02 && Math.Abs(got.Y - want.Y) < 0.02 && Math.Abs(got.Z - want.Z) < 0.02,
			$"{what}: world minimum corner (m) {got.X:F3},{got.Y:F3},{got.Z:F3} but the model is at {want.X:F3},{want.Y:F3},{want.Z:F3}");
	}

	[Theory]
	[MemberData(nameof(Units))]
	public void Obj_PlacesTheModelAtItsWorldPosition(string name, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(h, v, ox, oy, oz);
		string obj = CityExporter.ToObj(m, "x.mtl", out string _);
		(double X, double Y, double Z) org = HeaderOrigin(obj);
		double x = double.MaxValue, y = double.MaxValue, z = double.MaxValue;
		foreach (string line in obj.Split('\n').Where((string l) => l.StartsWith("v ", StringComparison.Ordinal)))
		{
			string[] p = line.Split(' ');
			x = Math.Min(x, Num(p[1]));
			y = Math.Min(y, Num(p[2]));
			z = Math.Min(z, Num(p[3]));
		}
		Close((x + org.X, y + org.Y, z + org.Z), ExpectedMin(m), "OBJ " + name);
		Assert.Contains("horizontal_unit_m=" + h.ToString("R", CultureInfo.InvariantCulture), obj);
	}

	[Theory]
	[MemberData(nameof(Units))]
	public void Dxf_PlacesTheModelAtItsWorldPosition(string name, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(h, v, ox, oy, oz);
		string dxf = CityExporter.ToDxf(m);
		(double X, double Y, double Z) org = HeaderOrigin(dxf);
		string[] lines = dxf.Split('\n').Select((string l) => l.Trim()).ToArray();
		double x = double.MaxValue, y = double.MaxValue, z = double.MaxValue;
		bool entities = false;
		for (int i = 0; i + 1 < lines.Length; i++)
		{
			if (lines[i] == "2" && lines[i + 1] == "ENTITIES")
			{
				entities = true;
			}
			if (!entities)
			{
				continue;
			}
			if (lines[i] == "10" || lines[i] == "11" || lines[i] == "12" || lines[i] == "13")
			{
				x = Math.Min(x, Num(lines[i + 1]));
			}
			else if (lines[i] == "20" || lines[i] == "21" || lines[i] == "22" || lines[i] == "23")
			{
				y = Math.Min(y, Num(lines[i + 1]));
			}
			else if (lines[i] == "30" || lines[i] == "31" || lines[i] == "32" || lines[i] == "33")
			{
				z = Math.Min(z, Num(lines[i + 1]));
			}
		}
		Close((x + org.X, y + org.Y, z + org.Z), ExpectedMin(m), "DXF " + name);
	}

	[Theory]
	[MemberData(nameof(Units))]
	public void Gltf_PlacesTheModelAtItsWorldPosition(string name, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(h, v, ox, oy, oz);
		using JsonDocument d = JsonDocument.Parse(CityExporter.ToGltf(m));
		JsonElement om = d.RootElement.GetProperty("asset").GetProperty("extras").GetProperty("originMetres");
		double[] org = om.EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
		// glTF is y-up: model z = glTF y, model y = -glTF z
		double gx = double.MaxValue, gy = double.MaxValue, gzMax = double.MinValue;
		foreach (JsonElement a in d.RootElement.GetProperty("accessors").EnumerateArray())
		{
			if (!a.TryGetProperty("min", out JsonElement mn) || mn.GetArrayLength() != 3)
			{
				continue;
			}
			gx = Math.Min(gx, mn[0].GetDouble());
			gy = Math.Min(gy, mn[1].GetDouble());
			gzMax = Math.Max(gzMax, a.GetProperty("max")[2].GetDouble());
		}
		Close((gx + org[0], -gzMax + org[1], gy + org[2]), ExpectedMin(m), "glTF " + name);
	}

	[Theory]
	[MemberData(nameof(Units))]
	public void Ifc_PlacesTheModelAtItsWorldPosition(string name, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(h, v, ox, oy, oz);
		string ifc = IfcWriter.ToIfc(m);
		Match mc = Regex.Match(ifc, @"IFCMAPCONVERSION\(#\d+,#\d+,([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+),([-0-9.eE+]+)\)");
		Assert.True(mc.Success, "no IFCMAPCONVERSION");
		double e0 = Num(mc.Groups[1].Value), n0 = Num(mc.Groups[2].Value), h0 = Num(mc.Groups[3].Value), scale = Num(mc.Groups[6].Value);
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
		// IfcMapConversion: map = origin + Scale * local, in the ONE map unit of the IfcProjectedCRS (metre or foot)
		double mapUnitM = ifc.Contains("IFCCONVERSIONBASEDUNIT") ? h : 1.0;
		(double X, double Y, double Z) world = ((e0 + scale * lx) * mapUnitM, (n0 + scale * ly) * mapUnitM, (h0 + scale * lz) * mapUnitM);
		Close(world, ExpectedMin(m), "IFC " + name);
	}

	[Theory]
	[MemberData(nameof(Units))]
	public void CityJson_PlacesTheModelAtItsWorldPosition(string name, double h, double v, double ox, double oy, double oz)
	{
		CityModel m = Model(h, v, ox, oy, oz);
		using JsonDocument d = JsonDocument.Parse(CityJsonWriter.ToCityJson(m));
		double[] sc = d.RootElement.GetProperty("transform").GetProperty("scale").EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
		double[] tr = d.RootElement.GetProperty("transform").GetProperty("translate").EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
		double x = double.MaxValue, y = double.MaxValue, z = double.MaxValue;
		foreach (JsonElement vtx in d.RootElement.GetProperty("vertices").EnumerateArray())
		{
			x = Math.Min(x, vtx[0].GetDouble() * sc[0] + tr[0]);
			y = Math.Min(y, vtx[1].GetDouble() * sc[1] + tr[1]);
			z = Math.Min(z, vtx[2].GetDouble() * sc[2] + tr[2]);
		}
		// CityJSON states its coordinates in the units of the CRS: plan unit horizontally, the vertical unit for z
		Close((x * h, y * h, z * v), ExpectedMin(m), "CityJSON " + name);
	}
}
