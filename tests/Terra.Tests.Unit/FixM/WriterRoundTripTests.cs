using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>
/// Known-answer tests of the exchange-format writers (STEP, IGES, 3MF, FBX): a tetrahedron of volume 1/6 and a terrain solid are written, the file is checked for the structure
/// its format requires (read here with plain text, zip and XML code that does not use the library's reader), and read back with the library's reader.
/// </summary>
public class WriterRoundTripTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixm-writers-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public WriterRoundTripTests() { Directory.CreateDirectory(_dir); }

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	private string P(string name) => Path.Combine(_dir, name);

	/// <summary>The tetrahedron of the unit corner: volume 1/6, outward oriented.</summary>
	private static MeshData Tetra()
	{
		return new MeshData(new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 }, new[] { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 });
	}

	/// <summary>A closed terrain solid of 6 x 5 cells (paraboloid top, flat base), merged walls.</summary>
	private static MeshData Terrain(out double volume)
	{
		ArraySource src = MKit.Paraboloid(7, 6, 1.0, 0.0625, 20);
		SolidResult s = MKit.Solid(MKit.Exact(src), 10, cleanWalls: true);
		volume = MKit.SignedVolume(s.Vertices, s.Triangles);
		return new MeshData(s.Vertices, s.Triangles);
	}

	/// <summary>Triangles as canonical text (smallest vertex first, orientation kept, coordinates rounded): equal meshes give equal sets whatever their vertex numbering.</summary>
	internal static HashSet<string> TriangleSet(MeshData m, int decimals = 9)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		for (int i = 0; i < m.Triangles.Length; i += 3)
		{
			string[] p = Enumerable.Range(0, 3).Select(k => string.Join(",", Enumerable.Range(0, 3).Select(c => Math.Round(m.Vertices[3 * m.Triangles[i + k] + c], decimals).ToString("F" + decimals, CultureInfo.InvariantCulture)))).ToArray();
			int s = Array.IndexOf(p, p.Min(StringComparer.Ordinal));
			set.Add(p[s] + ";" + p[(s + 1) % 3] + ";" + p[(s + 2) % 3]);
		}
		return set;
	}

	private static void AssertSameSolid(MeshData expected, MeshData actual, double volume)
	{
		Assert.Equal(expected.Triangles.Length / 3, actual.Triangles.Length / 3);
		Assert.Equal(TriangleSet(expected), TriangleSet(actual));
		Assert.Equal(volume, MKit.SignedVolume(actual.Vertices, actual.Triangles), 9);
	}

	// ---- STEP -------------------------------------------------------------------------------------------------------------------------

	public static IEnumerable<object[]> StepVariants()
	{
		foreach (StepSchema s in new[] { StepSchema.Ap203, StepSchema.Ap214, StepSchema.Ap242 })
		{
			foreach (StepBrepStyle b in new[] { StepBrepStyle.FacetedBrep, StepBrepStyle.AdvancedBrep })
			{
				yield return new object[] { s, b };
			}
		}
	}

	[Theory]
	[MemberData(nameof(StepVariants))]
	public void Step_WritesAValidFile_ThatReadsBackAsTheSameSolid_ForEverySchemaAndStyle(StepSchema schema, StepBrepStyle style)
	{
		MeshData mesh = Terrain(out double volume);
		string path = P("t.step");
		StepFormat.Write(path, mesh, new StepOptions { Schema = schema, Style = style });
		StepModel back = StepFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.Equal(mesh.Triangles.Length / 3, back.Report.Faces);
		Assert.Equal(1, back.Report.Solids);
		Assert.Equal(1, back.Report.Shells);
		Assert.Equal(0, back.Report.OpenShells);
		Assert.Equal("m", back.Report.UnitName);
		Assert.Equal(1.0, back.Report.MetersPerUnit, 12);
		AssertSameSolid(mesh, back.Mesh, volume);
		Assert.InRange(Math.Abs(back.Volume - volume) / volume, 0.0, 1e-9);   // the reader sums at the 4 million metre coordinates of the test grid: a relative 1e-11 is rounding
	}

	[Fact]
	public void Step_Tetrahedron_HasTheExactVolumeOneSixth_AndTheFileHasTheStandardFrame()
	{
		string path = P("tet.step");
		StepFormat.Write(path, Tetra(), new StepOptions { Schema = StepSchema.Ap214, Units = ExportUnits.Millimeters });
		string[] lines = File.ReadAllLines(path);
		Assert.Equal("ISO-10303-21;", lines[0]);
		Assert.Equal("END-ISO-10303-21;", lines.Last(l => l.Length > 0));
		string text = string.Join("\n", lines);
		Assert.Contains("HEADER;", text);
		Assert.Contains("FILE_SCHEMA(('AUTOMOTIVE_DESIGN { 1 0 10303 214 1 1 1 1 }'));", text);
		Assert.Contains("DATA;", text);
		Assert.Contains("ENDSEC;", text);
		Assert.Contains("2000-01-01T00:00:00", text);   // a fixed time stamp: the same model always gives the same bytes
		StepModel back = StepFormat.Read(path);
		Assert.Equal(1.0 / 6.0, back.Volume, 12);
		Assert.Equal("mm", back.Report.UnitName);
		Assert.Equal(0.001, back.Report.MetersPerUnit, 12);
		Assert.Equal(4, back.Report.Faces);
		Assert.Equal(4, back.Mesh.Vertices.Length / 3);
		AssertSameSolid(Tetra(), back.Mesh, 1.0 / 6.0);
		Assert.Contains("ADVANCED_BREP_SHAPE_REPRESENTATION", string.Join("\n", WriteAndRead(StepBrepStyle.AdvancedBrep)), StringComparison.Ordinal);
		Assert.Contains("FACETED_BREP", string.Join("\n", WriteAndRead(StepBrepStyle.FacetedBrep)), StringComparison.Ordinal);
	}

	private string[] WriteAndRead(StepBrepStyle style)
	{
		string path = P("style-" + style + ".step");
		StepFormat.Write(path, Tetra(), new StepOptions { Style = style });
		return File.ReadAllLines(path);
	}

	[Fact]
	public void Step_AReversedClosedMesh_IsWrittenOutwardOriented_SoTheVolumeIsPositive()
	{
		MeshData t = Tetra();
		int[] reversed = (int[])t.Triangles.Clone();
		for (int i = 0; i < reversed.Length; i += 3) (reversed[i + 1], reversed[i + 2]) = (reversed[i + 2], reversed[i + 1]);
		string path = P("rev.step");
		StepFormat.Write(path, new MeshData(t.Vertices, reversed), new StepOptions());
		Assert.Equal(1.0 / 6.0, StepFormat.Read(path).Volume, 12);
	}

	[Fact]
	public void Step_AnOpenMesh_IsWrittenAsAnOpenShell_AndNamesWithQuotesAreEscaped()
	{
		MeshData t = Tetra();
		MeshData open = new MeshData(t.Vertices, t.Triangles.Take(9).ToArray());   // three faces: not closed
		string path = P("open.step");
		StepFormat.Write(path, open, new StepOptions { ProductName = "Bob's hill", Description = "a 'quoted' note" });
		string text = File.ReadAllText(path);
		Assert.Contains("Bob''s hill", text);
		Assert.Contains("a ''quoted'' note", text);
		StepModel back = StepFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.Equal(3, back.Report.Faces);
		Assert.Equal(1, back.Report.OpenShells);
	}

	[Fact]
	public void Step_IsDeterministic_RefusesNothingToWrite_E432_AndTooManyFaces_E431()
	{
		MeshData mesh = Terrain(out _);
		StepFormat.Write(P("a.step"), mesh, new StepOptions());
		StepFormat.Write(P("b.step"), mesh, new StepOptions());
		Assert.Equal(File.ReadAllBytes(P("a.step")), File.ReadAllBytes(P("b.step")));
		Assert.Equal("E432", Assert.Throws<TerraException>(() => StepFormat.Write(P("c.step"), new MeshData(new double[0], new int[0]), new StepOptions())).Msg.Code);
		Assert.Equal("E431", Assert.Throws<TerraException>(() => StepFormat.Write(P("d.step"), mesh, new StepOptions { MaxFaces = 10 })).Msg.Code);
		StepFormat.Write(P("e.step"), mesh, new StepOptions { MaxFaces = mesh.Triangles.Length / 3 });   // exactly at the limit is allowed
	}

	[Fact]
	public void Step_AFileThatIsCutShort_ReportsErrors_InsteadOfInventingASolid()
	{
		string path = P("cut.step");
		StepFormat.Write(path, Terrain(out _), new StepOptions());
		string text = File.ReadAllText(path);
		File.WriteAllText(path, text.Substring(0, text.Length / 2));
		bool refused = false;
		try
		{
			StepModel m = StepFormat.Read(path);
			refused = !m.Report.Valid;
		}
		catch (TerraException)
		{
			refused = true;
		}
		catch (InvalidDataException)
		{
			refused = true;
		}
		Assert.True(refused, "a half file must be reported, not read as a valid solid");
	}

	// ---- IGES -------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Iges_FileIsMadeOfEightyColumnRecords_WithSectionLettersAndATerminateRecordThatCountsThem()
	{
		string path = P("t.igs");
		IgesFormat.WriteMesh(path, Tetra(), new IgesOptions { Units = ExportUnits.Millimeters });
		string[] lines = File.ReadAllText(path).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
		Assert.All(lines, l => Assert.Equal(80, l.Length));
		Dictionary<char, int> count = new Dictionary<char, int>();
		int lastSeq = 0;
		char lastSection = 'S';
		foreach (string l in lines)
		{
			char section = l[72];
			Assert.Contains(section, "SGDPT");
			count[section] = count.TryGetValue(section, out int n) ? n + 1 : 1;
			int seq = int.Parse(l.Substring(73, 7).Trim(), CultureInfo.InvariantCulture);
			if (section == lastSection) Assert.Equal(lastSeq + 1, seq);
			else Assert.Equal(1, seq);   // each section numbers its records from 1
			lastSeq = seq; lastSection = section;
		}
		string terminate = lines.Last();
		Assert.Equal('T', terminate[72]);
		Assert.Equal(("S" + count['S'].ToString(CultureInfo.InvariantCulture).PadLeft(7) + "G" + count['G'].ToString(CultureInfo.InvariantCulture).PadLeft(7) + "D" + count['D'].ToString(CultureInfo.InvariantCulture).PadLeft(7) + "P" + count['P'].ToString(CultureInfo.InvariantCulture).PadLeft(7)), terminate.Substring(0, 32));
		Assert.Equal(0, count['D'] % 2);   // two directory records per entity
		IgesModel back = IgesFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.Equal(count['S'], back.Report.StartLines);
		Assert.Equal(count['G'], back.Report.GlobalLines);
		Assert.Equal(count['D'], back.Report.DirectoryLines);
		Assert.Equal(count['P'], back.Report.ParameterLines);
		Assert.Equal(count['D'] / 2, back.Report.Entities);
	}

	[Fact]
	public void Iges_TetrahedronAndTerrain_ReadBackAsTheSameSolid_WithTheirUnitNamed()
	{
		string p1 = P("tet.igs");
		IgesFormat.WriteMesh(p1, Tetra(), new IgesOptions { Units = ExportUnits.Millimeters });
		IgesModel tet = IgesFormat.Read(p1);
		Assert.Equal("MM", tet.Report.UnitName);
		Assert.Equal(2, tet.Report.UnitFlag);
		Assert.Equal(4, tet.Report.Faces);
		Assert.Equal(1, tet.Report.Solids);
		Assert.Equal(1.0 / 6.0, tet.Volume, 12);
		AssertSameSolid(Tetra(), tet.Mesh, 1.0 / 6.0);
		MeshData mesh = Terrain(out double volume);
		string p2 = P("terrain.igs");
		IgesFormat.WriteMesh(p2, mesh, new IgesOptions());
		IgesModel back = IgesFormat.Read(p2);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.Equal("M", back.Report.UnitName);
		Assert.Equal(6, back.Report.UnitFlag);
		AssertSameSolid(mesh, back.Mesh, volume);
		Assert.InRange(Math.Abs(back.Volume - volume) / volume, 0.0, 1e-9);
	}

	[Fact]
	public void Iges_IsDeterministic_AndRefusesAnEmptyOrOversizedMesh()
	{
		MeshData mesh = Terrain(out _);
		IgesFormat.WriteMesh(P("a.igs"), mesh, new IgesOptions());
		IgesFormat.WriteMesh(P("b.igs"), mesh, new IgesOptions());
		Assert.Equal(File.ReadAllBytes(P("a.igs")), File.ReadAllBytes(P("b.igs")));
		Assert.Equal("E432", Assert.Throws<TerraException>(() => IgesFormat.WriteMesh(P("c.igs"), new MeshData(new double[0], new int[0]), new IgesOptions())).Msg.Code);
		Assert.Equal("E431", Assert.Throws<TerraException>(() => IgesFormat.WriteMesh(P("d.igs"), mesh, new IgesOptions { MaxFaces = 5 })).Msg.Code);
	}

	[Theory]
	[InlineData(0.0, "0.0")]
	[InlineData(1.0, "1.0")]
	[InlineData(-2.5, "-2.5")]
	public void Iges_WritesRealNumbersWithADecimalPoint(double value, string expected)
	{
		Assert.Equal(expected, IgesFormat.Real(value));
		Assert.Equal(1234567.891, double.Parse(IgesFormat.Real(1234567.891).Replace('D', 'E'), CultureInfo.InvariantCulture), 6);
	}

	// ---- 3MF --------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ThreeMf_IsAZipWithTheThreeRequiredParts_AndAModelFileThatCarriesTheMeshAndTheUnit()
	{
		string path = P("t.3mf");
		ThreeMfFormat.Write(path, Tetra(), new ThreeMfOptions { Units = ExportUnits.Millimeters, Title = "Hill <A&B>", Copyright = "(c) nobody" });
		using ZipArchive zip = ZipFile.OpenRead(path);
		Assert.Equal(new[] { "3D/3dmodel.model", "[Content_Types].xml", "_rels/.rels" }, zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
		XDocument model;
		using (Stream s = zip.GetEntry("3D/3dmodel.model").Open()) model = XDocument.Load(s);
		XNamespace core = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
		XElement root = model.Root;
		Assert.Equal(core + "model", root.Name);
		Assert.Equal("millimeter", (string)root.Attribute("unit"));
		Assert.Equal("Hill <A&B>", root.Elements(core + "metadata").First(e => (string)e.Attribute("name") == "Title").Value);   // escaped on the way out, same on the way in
		Assert.Equal("(c) nobody", root.Elements(core + "metadata").First(e => (string)e.Attribute("name") == "Copyright").Value);
		XElement mesh = root.Descendants(core + "mesh").Single();
		List<double[]> vs = mesh.Element(core + "vertices").Elements(core + "vertex").Select(v => new[] { (double)v.Attribute("x"), (double)v.Attribute("y"), (double)v.Attribute("z") }).ToList();
		Assert.Equal(new double[][] { new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 } }, vs);
		List<int[]> ts = mesh.Element(core + "triangles").Elements(core + "triangle").Select(t => new[] { (int)t.Attribute("v1"), (int)t.Attribute("v2"), (int)t.Attribute("v3") }).ToList();
		Assert.Equal(4, ts.Count);
		Assert.All(ts.SelectMany(x => x), i => Assert.InRange(i, 0, 3));
		Assert.Equal(1, root.Element(core + "build").Elements(core + "item").Count());
	}

	[Fact]
	public void ThreeMf_ReadsBackTheSameSolid_WithItsUnitMetadataAndColours()
	{
		MeshData mesh = Terrain(out double volume);
		int[] colours = Enumerable.Range(0, mesh.Vertices.Length / 3).Select(i => unchecked((int)(0xFF000000u | (uint)((i * 7) & 0xFF) << 16 | (uint)((i * 13) & 0xFF) << 8 | (uint)((i * 29) & 0xFF)))).ToArray();
		string path = P("terrain.3mf");
		ThreeMfOptions o = new ThreeMfOptions { Units = ExportUnits.Meters, Title = "Terrain block", VertexColorsArgb = colours };
		o.Metadata["Site"] = "test grid";
		ThreeMfFormat.Write(path, mesh, o);
		ThreeMfModel back = ThreeMfFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.Equal("meter", back.Report.Unit);
		Assert.Equal(1, back.Report.Objects);
		Assert.Equal(1, back.Report.Items);
		Assert.Equal(1, back.Report.ColorGroups);
		Assert.Equal(colours.Length, back.Report.Colors);
		Assert.Equal(mesh.Vertices.Length / 3, back.Report.Vertices);
		Assert.Equal(mesh.Triangles.Length / 3, back.Report.Triangles);
		Assert.Equal("test grid", back.Report.Metadata["Site"]);
		Assert.Equal("Terrain block", back.Report.Metadata["Title"]);
		Assert.Equal(colours, back.ColorsArgb);
		AssertSameSolid(mesh, back.Mesh, volume);
	}

	[Fact]
	public void ThreeMf_AReversedClosedMesh_IsWrittenOutward_AndTheFileIsDeterministic()
	{
		MeshData t = Tetra();
		int[] reversed = (int[])t.Triangles.Clone();
		for (int i = 0; i < reversed.Length; i += 3) (reversed[i + 1], reversed[i + 2]) = (reversed[i + 2], reversed[i + 1]);
		ThreeMfFormat.Write(P("r.3mf"), new MeshData(t.Vertices, reversed), new ThreeMfOptions());
		ThreeMfModel back = ThreeMfFormat.Read(P("r.3mf"));
		Assert.Equal(1.0 / 6.0, MKit.SignedVolume(back.Mesh.Vertices, back.Mesh.Triangles), 12);
		ThreeMfFormat.Write(P("a.3mf"), t, new ThreeMfOptions());
		ThreeMfFormat.Write(P("b.3mf"), t, new ThreeMfOptions());
		Assert.Equal(File.ReadAllBytes(P("a.3mf")), File.ReadAllBytes(P("b.3mf")));
	}

	// ---- FBX --------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Fbx_BinaryFile_StartsWithTheKaydaraMagicAndTheVersion_AndReadsBackTheSameSolid()
	{
		MeshData mesh = Terrain(out double volume);
		string path = P("t.fbx");
		FbxFormat.WriteBinary(path, mesh, new FbxOptions { Units = ExportUnits.Millimeters });
		byte[] bytes = File.ReadAllBytes(path);
		Assert.Equal("Kaydara FBX Binary  \0", Encoding.ASCII.GetString(bytes, 0, 21));
		Assert.Equal(new byte[] { 0x1A, 0x00 }, bytes.Skip(21).Take(2).ToArray());
		Assert.Equal(7400, BitConverter.ToInt32(bytes, 23));   // little-endian version word
		FbxModel back = FbxFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.True(back.Report.Binary);
		Assert.Equal(7400, back.Report.Version);
		Assert.Equal(1, back.Report.Geometries);
		Assert.Equal(1, back.Report.Models);
		Assert.Equal(mesh.Vertices.Length / 3, back.Report.Vertices);
		Assert.Equal(mesh.Triangles.Length / 3, back.Report.Triangles);
		Assert.Equal(0.1, back.Report.UnitScaleFactor, 12);   // 1 unit = 1 mm = 0.1 cm
		Assert.Equal(2, back.Report.UpAxis);
		Assert.False(back.Report.HasColors);
		AssertSameSolid(mesh, back.Mesh, volume);
	}

	[Fact]
	public void Fbx_AsciiFile_HasTheHeaderComment_AndReadsBackTheSameSolid_WithColours()
	{
		MeshData mesh = Terrain(out double volume);
		int[] colours = Enumerable.Range(0, mesh.Vertices.Length / 3).Select(i => unchecked((int)(0xFF000000u | (uint)(i * 5 & 0xFF)))).ToArray();
		string path = P("a.fbx");
		FbxFormat.WriteAscii(path, mesh, new FbxOptions { VertexColorsArgb = colours, Comment = "unit test" });
		string text = File.ReadAllText(path);
		Assert.StartsWith("; FBX 7.4.0 project file", text);
		FbxModel back = FbxFormat.Read(path);
		Assert.True(back.Report.Valid, string.Join("; ", back.Report.Errors));
		Assert.False(back.Report.Binary);
		Assert.True(back.Report.HasColors);
		Assert.Equal(100.0, back.Report.UnitScaleFactor, 12);   // metres: 100 cm per unit
		Assert.Equal(colours.Length, back.ColorsArgb.Length);
		AssertSameSolid(mesh, back.Mesh, volume);
	}

	[Fact]
	public void Fbx_BinaryAndAsciiAreDeterministic_AndGarbageIsNotAnFbxFile()
	{
		MeshData t = Tetra();
		FbxFormat.WriteBinary(P("1.fbx"), t, new FbxOptions());
		FbxFormat.WriteBinary(P("2.fbx"), t, new FbxOptions());
		Assert.Equal(File.ReadAllBytes(P("1.fbx")), File.ReadAllBytes(P("2.fbx")));
		FbxFormat.WriteAscii(P("1a.fbx"), t, new FbxOptions());
		FbxFormat.WriteAscii(P("2a.fbx"), t, new FbxOptions());
		Assert.Equal(File.ReadAllBytes(P("1a.fbx")), File.ReadAllBytes(P("2a.fbx")));
		File.WriteAllText(P("junk.fbx"), "this is not an FBX file at all\n");
		bool refused = false;
		try { refused = !FbxFormat.Read(P("junk.fbx")).Report.Valid; }
		catch (TerraException) { refused = true; }
		catch (InvalidDataException) { refused = true; }
		Assert.True(refused, "garbage must be reported, not read as a model");
	}
}
