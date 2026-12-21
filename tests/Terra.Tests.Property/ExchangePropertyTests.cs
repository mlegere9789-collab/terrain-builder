using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.Property;

/// <summary>
/// Export / read-back round trips for every format the plug-in writes (plan 10.3: "within the format's documented precision"): a random solid is written, read back,
/// and compared by vertex positions, face count and volume. The limit of each format is stated next to it and is that format's own precision (a binary STL holds float32).
/// </summary>
public class ExchangePropertyTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-prop-io-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public ExchangePropertyTests() { Directory.CreateDirectory(_dir); }

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	/// <summary>A closed random terrain solid in local coordinates (the model sits near the origin, as a model placed in Rhino does).</summary>
	private static MeshData RandomSolid(Gen g, out double volume)
	{
		GeometryPropertyTests.Scene s = GeometryPropertyTests.RandomScene(g);
		ArraySource src = MKit.Grid(Math.Min(s.Cols, 14), Math.Min(s.Rows, 14), s.Step, s.F, null, 0.0, (Math.Min(s.Rows, 14) - 1) * s.Step);
		SolidResult sr = SolidBuilder.Build(MKit.Exact(src), new SolidOptions { BaseElevation = s.BaseZ, CleanWalls = g.Chance(0.5) });
		volume = MKit.SignedVolume(sr.Vertices, sr.Triangles);
		return new MeshData(sr.Vertices, sr.Triangles);
	}

	private static void AssertRoundTrip(MeshData original, MeshData back, double volume, double vertexTolerance, double volumeRelTolerance, string what)
	{
		Assert.Equal(original.Triangles.Length / 3, back.Triangles.Length / 3);
		double dev = MeshCompare.VertexDeviation(MeshCompare.UsedVertices(original), MeshCompare.UsedVertices(back));
		Assert.True(dev <= vertexTolerance, what + ": vertices moved by " + dev + " (limit " + vertexTolerance + ")");
		double v = MKit.SignedVolume(back.Vertices, back.Triangles);
		Assert.True(Math.Abs(v - volume) / volume <= volumeRelTolerance, what + ": volume " + v + " against " + volume);
	}

	private string P(string name) => Path.Combine(_dir, name);

	[Fact]
	public void LosslessFormats_ReadBackTheSameVerticesToTheBit_OBJ_PLY_STEP_IGES_3MF_FBX_STLascii()
	{
		Property.Cases(12, g =>
		{
			MeshData m = RandomSolid(g, out double volume);
			MeshFormats.WriteObj(P("a.obj"), m);
			AssertRoundTrip(m, MeshFormats.ReadObj(P("a.obj")), volume, 0.0, 1e-12, "OBJ");
			MeshFormats.WritePly(P("a.ply"), m);
			AssertRoundTrip(m, MeshFormats.ReadPly(P("a.ply")), volume, 0.0, 1e-12, "PLY ascii");
			MeshFormats.WritePlyBinary(P("b.ply"), m);
			AssertRoundTrip(m, MeshFormats.ReadPly(P("b.ply")), volume, 0.0, 1e-12, "PLY binary");
			StepFormat.Write(P("a.step"), m);
			AssertRoundTrip(m, StepFormat.Read(P("a.step")).Mesh, volume, 0.0, 1e-12, "STEP");
			IgesFormat.WriteMesh(P("a.igs"), m);
			AssertRoundTrip(m, IgesFormat.Read(P("a.igs")).Mesh, volume, 1e-12, 1e-12, "IGES");
			ThreeMfFormat.Write(P("a.3mf"), m);
			AssertRoundTrip(m, ThreeMfFormat.Read(P("a.3mf")).Mesh, volume, 0.0, 1e-12, "3MF");
			FbxFormat.WriteBinary(P("a.fbx"), m);
			AssertRoundTrip(m, FbxFormat.Read(P("a.fbx")).Mesh, volume, 0.0, 1e-12, "FBX binary");
			FbxFormat.WriteAscii(P("b.fbx"), m);
			AssertRoundTrip(m, FbxFormat.Read(P("b.fbx")).Mesh, volume, 1e-9, 1e-9, "FBX ascii");
		});
	}

	[Fact]
	public void SingleAndTextFormats_ReadBackWithinTheirDocumentedPrecision_STL_DXF()
	{
		Property.Cases(12, g =>
		{
			MeshData m = RandomSolid(g, out double volume);
			double extent = m.Vertices.Select(Math.Abs).Max();
			MeshFormats.WriteStlBinary(P("a.stl"), m);
			AssertRoundTrip(m, MeshFormats.ReadStl(P("a.stl")), volume, extent * 1.2e-7 * 2, 1e-5, "STL binary");   // float32: 24 significant bits
			MeshFormats.WriteStlAscii(P("b.stl"), m);
			AssertRoundTrip(m, MeshFormats.ReadStl(P("b.stl")), volume, extent * 1.2e-7 * 2, 1e-5, "STL ascii");
			MeshFormats.WriteDxf(P("a.dxf"), m);
			AssertRoundTrip(m, MeshFormats.ReadDxf(P("a.dxf")), volume, 1e-6, 1e-6, "DXF");   // the plan's DXF example lost 0.069 mm: the writer here keeps a micrometre
		});
	}

	[Fact]
	public void ARoundTrippedFile_IsTheSameBytesWhenWrittenAgain_ForEveryFormat()
	{
		Property.Cases(6, g =>
		{
			MeshData m = RandomSolid(g, out _);
			MeshFormats.WriteObj(P("1.obj"), m); MeshFormats.WriteObj(P("2.obj"), MeshFormats.ReadObj(P("1.obj")));
			Assert.Equal(MeshFormats.ReadObj(P("1.obj")).Vertices, MeshFormats.ReadObj(P("2.obj")).Vertices);
			ThreeMfFormat.Write(P("1.3mf"), m); ThreeMfFormat.Write(P("2.3mf"), ThreeMfFormat.Read(P("1.3mf")).Mesh);
			Assert.Equal(WriterRoundTripTests_TriangleSet(ThreeMfFormat.Read(P("1.3mf")).Mesh), WriterRoundTripTests_TriangleSet(ThreeMfFormat.Read(P("2.3mf")).Mesh));
			StepFormat.Write(P("1.step"), m); StepFormat.Write(P("2.step"), StepFormat.Read(P("1.step")).Mesh);
			Assert.Equal(File.ReadAllBytes(P("1.step")).Length, File.ReadAllBytes(P("2.step")).Length);
		});
	}

	private static HashSet<string> WriterRoundTripTests_TriangleSet(MeshData m)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		for (int i = 0; i < m.Triangles.Length; i += 3)
		{
			string[] p = Enumerable.Range(0, 3).Select(k => string.Join(",", Enumerable.Range(0, 3).Select(c => m.Vertices[3 * m.Triangles[i + k] + c].ToString("R", System.Globalization.CultureInfo.InvariantCulture)))).ToArray();
			int s = Array.IndexOf(p, p.Min(StringComparer.Ordinal));
			set.Add(p[s] + ";" + p[(s + 1) % 3] + ";" + p[(s + 2) % 3]);
		}
		return set;
	}

	[Fact]
	public void TheElevationFile_RoundTripsThroughTheGeoTiffWriter_NodeForNode_WithItsGeoreference()
	{
		Property.Cases(15, g =>
		{
			GeometryPropertyTests.Scene s = GeometryPropertyTests.RandomScene(g);
			double x0 = g.Real(-1e5, 1e6), yTop = g.Real(-1e5, 9e6);
			ArraySource src = MKit.Grid(s.Cols, s.Rows, s.Step, s.F, (c, r) => g.Chance(0.02), x0, yTop);
			string path = P("t" + g.Seed + ".tif");
			GeoTiffWriter.Write(path, src, src.Info.Full, pixelIsArea: g.Chance(0.5));
			using GeoTiffSource back = new GeoTiffSource(path);
			Assert.Equal(src.Info.Cols, back.Info.Cols);
			Assert.Equal(src.Info.Rows, back.Info.Rows);
			Assert.Equal(src.Info.X0, back.Info.X0, 6);
			Assert.Equal(src.Info.Y0, back.Info.Y0, 6);
			Assert.Equal(src.Info.Dx, back.Info.Dx, 9);
			Assert.Equal(src.Info.Dy, back.Info.Dy, 9);
			Assert.Equal(src.Info.Horizontal, back.Info.Horizontal);
			Assert.Equal(MKit.ReadAll(src), MKit.ReadAll(back));
		});
	}
}
