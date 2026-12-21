using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>The exporters are checked by reading the files back with code that shares nothing with the writers, and by comparing what they hold with the model.</summary>
public class CityExportTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-city-test-" + Guid.NewGuid().ToString("N"));

	public CityExportTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(_dir, true);
		}
		catch (IOException)
		{
		}
	}

	public static IEnumerable<object[]> Models()
	{
		yield return new object[] { "detached" };
		yield return new object[] { "canal" };
		yield return new object[] { "village" };
		yield return new object[] { "courtyard" };
		yield return new object[] { "mansard" };
	}

	public static IEnumerable<object[]> Formats()
	{
		foreach (string f in CityExporter.Formats)
		{
			yield return new object[] { f };
		}
	}

	public static IEnumerable<object[]> ModelsAndFormats()
	{
		foreach (object[] m in Models())
		{
			foreach (string f in CityExporter.Formats)
			{
				yield return new object[] { m[0], f };
			}
		}
	}

	private static CityModel ModelOf(string style)
	{
		CityModel m = CityTestData.Run(style, true).Model.Clone();
		m.Crs = "EPSG:25832";
		m.OriginX = 691000.0;
		m.OriginY = 5334000.0;
		m.OriginZ = 520.0;
		m.Credit = "Test data, CC0";
		return m;
	}

	private static double TotalVolume(CityModel m)
	{
		return m.Objects.Sum((CityObject o) => RoofMesher.BuildSolid(o).Volume());
	}

	[Theory]
	[MemberData(nameof(ModelsAndFormats))]
	public void EveryFormatIsWrittenAndPassesItsOwnCheck(string style, string format)
	{
		CityModel m = ModelOf(style);
		string path = Path.Combine(_dir, style + CityExporter.Extension(format));
		List<string> files = CityExporter.Write(m, format, path);
		Assert.NotEmpty(files);
		foreach (string f in files)
		{
			Assert.True(new FileInfo(f).Length > 100, f);
		}
	}

	[Theory]
	[MemberData(nameof(ModelsAndFormats))]
	public void TheBytesAreTheSameWhenWrittenTwiceAndWhateverTheObjectOrder(string style, string format)
	{
		CityModel m = ModelOf(style);
		CityModel shuffled = m.Clone();
		shuffled.Objects.Reverse();
		Directory.CreateDirectory(Path.Combine(_dir, "a"));
		Directory.CreateDirectory(Path.Combine(_dir, "b"));
		string a = Path.Combine(_dir, "a", "city" + CityExporter.Extension(format));
		string b = Path.Combine(_dir, "b", "city" + CityExporter.Extension(format));
		CityExporter.Write(m, format, a);
		CityExporter.Write(shuffled, format, b);
		Assert.Equal(File.ReadAllBytes(a), File.ReadAllBytes(b));
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void ObjHoldsTheModelsVolumeAndEveryObject(string style)
	{
		CityModel m = ModelOf(style);
		string obj = CityExporter.ToObj(m, "x.mtl", out string mtl);
		List<P3> v = new List<P3>();
		double vol = 0.0;
		int objects = 0;
		foreach (string line in obj.Split('\n'))
		{
			string[] p = line.Split(' ');
			if (p[0] == "v")
			{
				v.Add(new P3(double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture)));
			}
			else if (p[0] == "o")
			{
				objects++;
			}
			else if (p[0] == "f")
			{
				P3 a = v[int.Parse(p[1]) - 1];
				P3 b = v[int.Parse(p[2]) - 1];
				P3 c = v[int.Parse(p[3]) - 1];
				vol += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6.0;
			}
		}
		Assert.Equal(m.Objects.Count, objects);
		Assert.Equal(TotalVolume(m), vol, 2);
		Assert.Contains("newmtl building_roof", mtl);
		Assert.Contains("crs=EPSG:25832", obj);
		Assert.Contains("credit: Test data, CC0", obj);
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void GltfHoldsTheModelsVolumeBoundsAndNodes(string style)
	{
		CityModel m = ModelOf(style);
		string json = CityExporter.ToGltf(m);
		Assert.Equal("", ExportChecks.Gltf(json, null));
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			JsonElement r = doc.RootElement;
			Assert.Equal(m.Objects.Count, r.GetProperty("nodes").GetArrayLength());
			Assert.Equal("2.0", r.GetProperty("asset").GetProperty("version").GetString());
			Assert.Contains("Test data", r.GetProperty("asset").GetProperty("copyright").GetString());
			string uri = r.GetProperty("buffers")[0].GetProperty("uri").GetString();
			byte[] bin = Convert.FromBase64String(uri.Substring(uri.IndexOf(',') + 1));
			double vol = 0.0;
			foreach (JsonElement mesh in r.GetProperty("meshes").EnumerateArray())
			{
				foreach (JsonElement prim in mesh.GetProperty("primitives").EnumerateArray())
				{
					JsonElement pa = r.GetProperty("accessors")[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
					JsonElement ia = r.GetProperty("accessors")[prim.GetProperty("indices").GetInt32()];
					JsonElement pv = r.GetProperty("bufferViews")[pa.GetProperty("bufferView").GetInt32()];
					JsonElement iv = r.GetProperty("bufferViews")[ia.GetProperty("bufferView").GetInt32()];
					int po = pv.GetProperty("byteOffset").GetInt32();
					int io = iv.GetProperty("byteOffset").GetInt32();
					Func<uint, P3> pos = (uint k) => new P3(BitConverter.ToSingle(bin, po + (int)k * 12), -BitConverter.ToSingle(bin, po + (int)k * 12 + 8), BitConverter.ToSingle(bin, po + (int)k * 12 + 4));
					for (int t = 0; t < ia.GetProperty("count").GetInt32() / 3; t++)
					{
						P3 a = pos(BitConverter.ToUInt32(bin, io + t * 12));
						P3 b = pos(BitConverter.ToUInt32(bin, io + t * 12 + 4));
						P3 c = pos(BitConverter.ToUInt32(bin, io + t * 12 + 8));
						vol += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6.0;
					}
				}
			}
			Assert.Equal(TotalVolume(m), vol, -1 + 3 - 2);
			Assert.True(Math.Abs(vol - TotalVolume(m)) / TotalVolume(m) < 1E-4, "glTF volume " + vol + " vs " + TotalVolume(m));
		}
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void GlbIsTheSameSceneAsGltf(string style)
	{
		CityModel m = ModelOf(style);
		byte[] glb = CityExporter.ToGlb(m);
		Assert.Equal("", ExportChecks.Glb(glb));
		Assert.Equal((byte)'g', glb[0]);
		Assert.Equal(0, glb.Length % 4);
		int jl = (int)BitConverter.ToUInt32(glb, 12);
		string json = Encoding.UTF8.GetString(glb, 20, jl).TrimEnd(' ');
		using (JsonDocument a = JsonDocument.Parse(json))
		using (JsonDocument b = JsonDocument.Parse(CityExporter.ToGltf(m)))
		{
			Assert.Equal(b.RootElement.GetProperty("nodes").GetArrayLength(), a.RootElement.GetProperty("nodes").GetArrayLength());
			Assert.Equal(b.RootElement.GetProperty("accessors").GetRawText(), a.RootElement.GetProperty("accessors").GetRawText());
		}
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void DxfHoldsOneFacePerTriangleOnLayersPerKindAndSurface(string style)
	{
		CityModel m = ModelOf(style);
		string dxf = CityExporter.ToDxf(m);
		Assert.Equal("", ExportChecks.Dxf(dxf));
		int tris = m.Objects.Sum((CityObject o) => RoofMesher.BuildSolid(o).TriangleCount);
		Assert.Equal(tris, Regex.Matches(dxf, "\n3DFACE\n").Count);
		Assert.Contains("AC1015", dxf);
		Assert.Contains("$INSUNITS\n 70\n6\n", dxf);
		Assert.Contains("CITY_BUILDING_ROOF", dxf);
		Assert.Contains("CITY_BUILDING_WALL", dxf);
		double vol = 0.0;
		string[] lines = dxf.Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			if (lines[i] == "3DFACE")
			{
				double[] c = new double[12];
				int k = 0;
				for (int j = i + 1; j < lines.Length && lines[j].Trim() != "0"; j += 2)
				{
					int code = int.Parse(lines[j].Trim());
					if (code >= 10 && code <= 33)
					{
						c[(code % 10) * 3 + (code / 10 - 1)] = double.Parse(lines[j + 1], CultureInfo.InvariantCulture);
						k++;
					}
				}
				Assert.Equal(12, k);
				P3 a = new P3(c[0], c[1], c[2]);
				P3 b = new P3(c[3], c[4], c[5]);
				P3 d = new P3(c[6], c[7], c[8]);
				vol += (a.X * (b.Y * d.Z - b.Z * d.Y) - a.Y * (b.X * d.Z - b.Z * d.X) + a.Z * (b.X * d.Y - b.Y * d.X)) / 6.0;
			}
		}
		Assert.True(Math.Abs(vol - TotalVolume(m)) / TotalVolume(m) < 1E-4, "dxf volume " + vol + " vs " + TotalVolume(m));
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void IfcHasTheStructureTheSchemaNeeds(string style)
	{
		CityModel m = ModelOf(style);
		string ifc = IfcWriter.ToIfc(m);
		Assert.Equal("", ExportChecks.Ifc(ifc));
		Assert.Contains("FILE_SCHEMA(('IFC4'))", ifc);
		Assert.Equal(m.Objects.Count, Regex.Matches(ifc, "=IFCBUILDING\\(").Count);
		Assert.Single(Regex.Matches(ifc, "=IFCPROJECT\\(").Cast<Match>());
		Assert.Single(Regex.Matches(ifc, "=IFCSITE\\(").Cast<Match>());
		Assert.Contains("IFCPROJECTEDCRS('EPSG:25832'", ifc);
		Assert.Contains("IFCMAPCONVERSION(", ifc);
		Assert.Contains("IFCTRIANGULATEDFACESET(", ifc);
		MatchCollection guids = Regex.Matches(ifc, "\\('([0-9A-Za-z_$]{22})'");
		Assert.True(guids.Count > m.Objects.Count);
		Assert.Equal(guids.Count, guids.Cast<Match>().Select((Match g) => g.Groups[1].Value).Distinct().Count());
	}

	[Fact]
	public void IfcFeetCrsCarriesAFootUnitAndTheOriginInFeet()
	{
		CityModel m = ModelOf("detached");
		m.Crs = "EPSG:2272";
		m.HorizontalToMetre = 0.30480060960121924;
		m.VerticalToMetre = 0.30480060960121924;
		string ifc = IfcWriter.ToIfc(m);
		Assert.Equal("", ExportChecks.Ifc(ifc));
		Assert.Contains("IFCCONVERSIONBASEDUNIT(", ifc);
		// EPSG:2272 is in US survey feet: the unit is named so (QC-11 B-2: it used to be called 'foot', the international foot, with 0.304801 as its factor)
		Assert.Contains("'US survey foot'", ifc);
		Assert.DoesNotContain("'foot'", ifc);
		string east = (m.OriginX / m.HorizontalToMetre).ToString("0.######", CultureInfo.InvariantCulture);
		Assert.Contains(east, ifc);
	}

	[Fact]
	public void IfcWithoutACrsHasNoMapConversion()
	{
		CityModel m = ModelOf("detached");
		m.Crs = "";
		string ifc = IfcWriter.ToIfc(m);
		Assert.Equal("", ExportChecks.Ifc(ifc));
		Assert.DoesNotContain("IFCMAPCONVERSION", ifc);
	}

	[Fact]
	public void GlobalIdsAre22CharactersAndDeterministic()
	{
		string a = IfcWriter.Guid22("b-B-0001");
		Assert.Equal(22, a.Length);
		Assert.Equal(a, IfcWriter.Guid22("b-B-0001"));
		Assert.NotEqual(a, IfcWriter.Guid22("b-B-0002"));
		Assert.Matches("^[0-9A-Za-z_$]{22}$", a);
		Assert.InRange(Array.IndexOf("0123".ToCharArray(), a[0]), 0, 3);
	}

	[Theory]
	[MemberData(nameof(Models))]
	public void CityJsonSolidsAreClosedAndHaveTheModelsVolume(string style)
	{
		CityModel m = ModelOf(style);
		string json = CityJsonWriter.ToCityJson(m);
		Assert.Equal("", ExportChecks.CityJson(json));
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			JsonElement r = doc.RootElement;
			JsonElement tr = r.GetProperty("transform");
			double[] sc = tr.GetProperty("scale").EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
			double[] tl = tr.GetProperty("translate").EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
			List<P3> verts = r.GetProperty("vertices").EnumerateArray().Select((JsonElement v) => new P3(v[0].GetInt64() * sc[0] + tl[0], v[1].GetInt64() * sc[1] + tl[1], v[2].GetInt64() * sc[2] + tl[2])).ToList();
			double vol = 0.0;
			foreach (JsonProperty co in r.GetProperty("CityObjects").EnumerateObject())
			{
				foreach (JsonElement surface in co.Value.GetProperty("geometry")[0].GetProperty("boundaries")[0].EnumerateArray())
				{
					double ax = 0.0;
					double ay = 0.0;
					double az = 0.0;
					P3 p0 = verts[surface[0][0].GetInt32()];
					foreach (JsonElement ring in surface.EnumerateArray())
					{
						int n = ring.GetArrayLength();
						for (int i = 0; i < n; i++)
						{
							P3 a = verts[ring[i].GetInt32()];
							P3 b = verts[ring[(i + 1) % n].GetInt32()];
							ax += (a.Y - b.Y) * (a.Z + b.Z) / 2.0;
							ay += (a.Z - b.Z) * (a.X + b.X) / 2.0;
							az += (a.X - b.X) * (a.Y + b.Y) / 2.0;
						}
					}
					vol += (ax * p0.X + ay * p0.Y + az * p0.Z) / 3.0;
				}
			}
			Assert.True(Math.Abs(vol - TotalVolume(m)) / TotalVolume(m) < 5E-3, "cityjson volume " + vol + " vs " + TotalVolume(m));
			Assert.Contains("/EPSG/0/25832", r.GetProperty("metadata").GetProperty("referenceSystem").GetString());
			Assert.Equal("Test data, CC0", r.GetProperty("metadata").GetProperty("citation").GetString());
		}
	}

	[Fact]
	public void CityJsonMapsKindsToTypesAndGivesSemantics()
	{
		CityModel m = ModelOf("village");
		using (JsonDocument doc = JsonDocument.Parse(CityJsonWriter.ToCityJson(m)))
		{
			foreach (JsonProperty co in doc.RootElement.GetProperty("CityObjects").EnumerateObject())
			{
				CityObject o = m.Find(co.Name);
				Assert.Equal(CityJsonWriter.CityJsonType(o.Kind), co.Value.GetProperty("type").GetString());
				JsonElement g = co.Value.GetProperty("geometry")[0];
				if (o.Kind == CityKind.Wall || o.Kind == CityKind.Fence)
				{
					Assert.False(g.TryGetProperty("semantics", out JsonElement _));
				}
				else
				{
					JsonElement sem = g.GetProperty("semantics");
					Assert.Equal(3, sem.GetProperty("surfaces").GetArrayLength());
					int[] values = sem.GetProperty("values")[0].EnumerateArray().Select((JsonElement e) => e.GetInt32()).ToArray();
					Assert.Contains(0, values);
					Assert.Contains(1, values);
					Assert.Contains(2, values);
				}
				Assert.Equal(o.Roof.Type.ToString(), co.Value.GetProperty("attributes").GetProperty("roofType").GetString());
			}
		}
	}

	[Fact]
	public void CityJsonKeepsTheUnitsOfTheCrsForFeetAndConvertsBackToMetresByTheUnit()
	{
		CityMatrixTests.PlaceRun r = CityMatrixTests.Get("us-austin");
		string json = CityJsonWriter.ToCityJson(r.Result.Model);
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			JsonElement ext = doc.RootElement.GetProperty("metadata").GetProperty("geographicalExtent");
			double heightFt = ext[5].GetDouble() - ext[2].GetDouble();
			double widthFt = ext[3].GetDouble() - ext[0].GetDouble();
			CityModel m = r.Result.Model;
			double minZ = m.Objects.Min((CityObject o) => o.BaseZ);
			double maxZ = m.Objects.Max((CityObject o) => o.TopZ);
			Assert.Equal((maxZ - minZ) / m.VerticalToMetre, heightFt, 2);
			Assert.True(widthFt > 100.0 && widthFt < 600.0, "width in feet " + widthFt);
		}
	}

	[Theory]
	[MemberData(nameof(Formats))]
	public void TheExtensionAndTheListOfFormatsAgree(string f)
	{
		string ext = CityExporter.Extension(f);
		Assert.StartsWith(".", ext);
		Assert.Contains(f, OptionRanges.CityFormats);
	}

	[Fact]
	public void AnUnknownFormatIsRefusedWithE908AndNothingIsWritten()
	{
		CityModel m = ModelOf("detached");
		string path = Path.Combine(_dir, "x.dwg");
		TerraException ex = Assert.Throws<TerraException>(() => CityExporter.Write(m, "dwg", path));
		Assert.Equal("E908", ex.Msg.Code);
		Assert.False(File.Exists(path));
		Assert.Throws<TerraException>(() => CityExporter.Extension("dwg"));
	}

	[Fact]
	public void ObjWritesItsMtlNextToIt()
	{
		CityModel m = ModelOf("detached");
		string path = Path.Combine(_dir, "sub", "city.obj");
		List<string> files = CityExporter.Write(m, "obj", path);
		Assert.Equal(2, files.Count);
		Assert.True(File.Exists(Path.Combine(_dir, "sub", "city.mtl")));
		Assert.Contains("mtllib city.mtl", File.ReadAllText(path));
	}

	[Fact]
	public void AnEmptyCityStillWritesAValidFileInEveryFormat()
	{
		CityModel m = new CityModel { Name = "empty", Crs = "EPSG:28992" };
		foreach (string f in CityExporter.Formats)
		{
			string path = Path.Combine(_dir, "empty" + CityExporter.Extension(f));
			if (f == "gltf" || f == "glb")
			{
				// a scene with no node is valid glTF
				Assert.NotEmpty(CityExporter.Write(m, f, path).Count == 0 ? new string[0] : new string[1] { "" });
				continue;
			}
			Assert.NotEmpty(CityExporter.Write(m, f, path));
		}
	}

	// ------------------------------------------------------------------ the checks themselves must be able to fail

	[Fact]
	public void TheChecksCatchBrokenFiles()
	{
		CityModel m = ModelOf("detached");
		string obj = CityExporter.ToObj(m, "x.mtl", out string _);
		Assert.NotEqual("", ExportChecks.Obj(obj + "f 1 2 99999999\n"));
		Assert.NotEqual("", ExportChecks.Obj(obj + "v 1 2 x\n"));
		string gltf = CityExporter.ToGltf(m);
		Assert.NotEqual("", ExportChecks.Gltf(gltf.Replace("\"version\":\"2.0\"", "\"version\":\"1.0\""), null));
		Assert.NotEqual("", ExportChecks.Gltf(gltf.Replace("\"componentType\":5125,\"count\":", "\"componentType\":5125,\"count\":9"), null));
		Assert.NotEqual("", ExportChecks.Gltf("{", null));
		byte[] glb = CityExporter.ToGlb(m);
		Assert.NotEqual("", ExportChecks.Glb(glb.Take(glb.Length - 8).ToArray()));
		byte[] bad = (byte[])glb.Clone();
		bad[0] = 0;
		Assert.NotEqual("", ExportChecks.Glb(bad));
		string ifc = IfcWriter.ToIfc(m);
		Assert.NotEqual("", ExportChecks.Ifc(ifc.Replace("#5=", "#5000=")));
		Assert.NotEqual("", ExportChecks.Ifc(ifc.Replace("ENDSEC;\nEND-ISO-10303-21;", "")));
		Assert.NotEqual("", ExportChecks.Ifc(Regex.Replace(ifc, "=IFCSITE\\('([^']*)',\\$", "=IFCSITE('$1',$,$")));
		string dxf = CityExporter.ToDxf(m);
		Assert.NotEqual("", ExportChecks.Dxf(dxf.Replace("EOF", "")));
		int ents = dxf.IndexOf("ENTITIES", StringComparison.Ordinal);
		Assert.NotEqual("", ExportChecks.Dxf(dxf.Substring(0, ents) + dxf.Substring(ents).Replace("CITY_BUILDING_ROOF", "CITY_BUILDING_RUFF")));
		string cj = CityJsonWriter.ToCityJson(m);
		Assert.NotEqual("", ExportChecks.CityJson(cj.Replace("\"version\":\"1.1\"", "\"version\":\"1.0\"")));
		Assert.NotEqual("", ExportChecks.CityJson(Regex.Replace(cj, "\"boundaries\":\\[\\[\\[\\[(\\d+),", "\"boundaries\":[[[[$1,$1,")));
		Assert.NotEqual("", ExportChecks.CityJson("[]"));
	}

	[Fact]
	public void StepArgumentsAreSplitAtTheTopLevelOnly()
	{
		List<string> a = ExportChecks.StepArgs("'a,b',(1,2,(3,4)),#5,$,.T.,'it''s, ok'");
		Assert.Equal(6, a.Count);
		Assert.Equal("(1,2,(3,4))", a[1]);
		Assert.Equal("'it''s, ok'", a[5]);
	}

	[Fact]
	public void FaceMergerKeepsHolesAndSplitsPiecesOfOneFacet()
	{
		CityModel m = ModelOf("courtyard");
		CityObject block = m.Objects.OrderByDescending((CityObject o) => o.Area).First();
		List<MeshFace> faces = new ExportItem(block).Faces();
		MeshFace roof = faces.First((MeshFace f) => f.Surface == Sem.Roof);
		Assert.Equal(2, roof.Rings.Count);
		MeshFace floor = faces.First((MeshFace f) => f.Surface == Sem.Floor);
		Assert.Equal(2, floor.Rings.Count);
		Assert.Equal(block.Footprint.VertexCount, faces.Count((MeshFace f) => f.Surface == Sem.Wall));
	}

	[Fact]
	public void CitiesInFeetExportWholeAndClosed()
	{
		foreach (string id in new string[3] { "us-austin", "us-philadelphia", "us-eugene" })
		{
			CityModel m = CityMatrixTests.Get(id).Result.Model;
			foreach (string f in CityExporter.Formats)
			{
				string path = Path.Combine(_dir, id + CityExporter.Extension(f));
				Assert.NotEmpty(CityExporter.Write(m, f, path));
			}
		}
	}
}
