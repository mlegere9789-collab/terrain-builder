using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>
/// GD7: corrupted, truncated and hostile files. For every reader the only acceptable outcomes are a correct result or a clean refusal (a TerraException), within a time and a memory bound:
/// never another exception type, never a hang, never an unbounded allocation (the limits are those of the project's own fuzzer: 96 MB plus 4 KB per input byte).
/// </summary>
public class Gd7HostileFileTests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private enum Outcome { Accepted, CleanRefusal, Crashed, Hung }

	private sealed record Probe(Outcome Outcome, string Detail, long Allocated, double Seconds);

	private int _n;

	private Probe Run(string reader, byte[] data)
	{
		FuzzTarget target = FuzzTargets.Get(reader);
		string path = Path.Combine(_kit.Dir, "h" + (_n++) + target.Extension);
		File.WriteAllBytes(path, data);
		Probe result = null;
		Thread t = new Thread(() =>
		{
			long before = GC.GetAllocatedBytesForCurrentThread();
			System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
			Outcome o; string d = "";
			try { target.Read(path); o = Outcome.Accepted; }
			catch (TerraException) { o = Outcome.CleanRefusal; }
			catch (Exception e) { o = Outcome.Crashed; d = e.GetType().Name + ": " + e.Message; }
			result = new Probe(o, d, GC.GetAllocatedBytesForCurrentThread() - before, sw.Elapsed.TotalSeconds);
		}, 16 * 1024 * 1024) { IsBackground = true };
		t.Start();
		if (!t.Join(TimeSpan.FromSeconds(20))) return new Probe(Outcome.Hung, "no result within 20 s", 0, 20);
		return result;
	}

	private void AssertSafe(string reader, string what, byte[] data)
	{
		Probe p = Run(reader, data);
		Assert.True(p.Outcome == Outcome.Accepted || p.Outcome == Outcome.CleanRefusal, reader + " / " + what + ": " + p.Outcome + " " + p.Detail);
		long limit = 100663296L + 4096L * data.Length;
		Assert.True(p.Allocated <= limit, reader + " / " + what + ": allocated " + p.Allocated / 1048576 + " MB for " + data.Length + " bytes");
		Assert.True(p.Seconds < 10, reader + " / " + what + ": " + p.Seconds + " s");
	}

	// ---- valid seeds, written by the product's own writers ----------------------------------------------------------------------------------

	private static MeshData Mesh()
	{
		ArraySource src = MKit.Paraboloid(9, 8, 1.0, 0.0625, 20);
		SolidResult s = Terra.Surface.SolidBuilder.Build(MKit.Exact(src), new Terra.Core.SolidOptions { BaseElevation = 10, CleanWalls = true });
		return new MeshData(s.Vertices, s.Triangles);
	}

	private Dictionary<string, byte[]> Seeds()
	{
		Dictionary<string, byte[]> seeds = new Dictionary<string, byte[]>();
		string d = _kit.Dir;
		MeshData m = Mesh();
		ArraySource tile = MKit.Paraboloid(21, 17, 0.5, 0.0625, 100);
		GeoTiffWriter.Write(Path.Combine(d, "s.tif"), tile, tile.Info.Full); seeds["geotiff"] = File.ReadAllBytes(Path.Combine(d, "s.tif"));
		MeshFormats.WriteObj(Path.Combine(d, "s.obj"), m); seeds["obj"] = File.ReadAllBytes(Path.Combine(d, "s.obj"));
		MeshFormats.WriteStlBinary(Path.Combine(d, "s.stl"), m); seeds["stl"] = File.ReadAllBytes(Path.Combine(d, "s.stl"));
		MeshFormats.WritePly(Path.Combine(d, "s.ply"), m); seeds["ply"] = File.ReadAllBytes(Path.Combine(d, "s.ply"));
		MeshFormats.WriteDxf(Path.Combine(d, "s.dxf"), m); seeds["dxf"] = File.ReadAllBytes(Path.Combine(d, "s.dxf"));
		ThreeMfFormat.Write(Path.Combine(d, "s.3mf"), m); seeds["3mf"] = File.ReadAllBytes(Path.Combine(d, "s.3mf"));
		StepFormat.Write(Path.Combine(d, "s.stp"), m); seeds["step"] = File.ReadAllBytes(Path.Combine(d, "s.stp"));
		IgesFormat.WriteMesh(Path.Combine(d, "s.igs"), m); seeds["iges"] = File.ReadAllBytes(Path.Combine(d, "s.igs"));
		FbxFormat.WriteBinary(Path.Combine(d, "s.fbx"), m); seeds["fbx"] = File.ReadAllBytes(Path.Combine(d, "s.fbx"));
		StringBuilder asc = new StringBuilder("ncols 8\nnrows 6\nxllcorner 1000\nyllcorner 2000\ncellsize 1\nNODATA_value -9999\n");
		for (int r = 0; r < 6; r++) asc.Append(string.Join(" ", Enumerable.Range(0, 8).Select(c => (100 + c + r).ToString(System.Globalization.CultureInfo.InvariantCulture)))).Append('\n');
		seeds["asc"] = Encoding.ASCII.GetBytes(asc.ToString());
		seeds["xyz"] = Encoding.ASCII.GetBytes(string.Join("\n", Enumerable.Range(0, 6).SelectMany(r => Enumerable.Range(0, 6).Select(c => $"{1000 + c} {2000 + r} {100 + c + r}"))) + "\n");
		Job job = TerraApi.NewJob(); TerraApi.AddSource(job, Path.Combine(d, "s.tif")); TerraApi.SetRectangle(job, MKit.X0, MKit.YTop - 8, MKit.X0 + 10, MKit.YTop);
		string jp = Path.Combine(d, "s.terrajob"); TerraApi.SaveJob(job, jp); seeds["terrajob"] = File.ReadAllBytes(jp);
		seeds["geojson"] = Encoding.UTF8.GetBytes("{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"Feature\",\"properties\":{},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[[5.0,45.0],[5.1,45.0],[5.1,45.1],[5.0,45.1],[5.0,45.0]]]}}]}");
		return seeds;
	}

	private static readonly string[] Readers = { "geotiff", "obj", "stl", "ply", "dxf", "3mf", "step", "iges", "fbx", "asc", "xyz", "terrajob", "geojson" };

	[Fact]
	public void TheSeeds_AreValidFiles_EveryReaderAccepts()
	{
		Dictionary<string, byte[]> seeds = Seeds();
		foreach (string reader in Readers)
		{
			Probe p = Run(reader, seeds[reader]);
			Assert.True(p.Outcome == Outcome.Accepted, reader + ": " + p.Outcome + " " + p.Detail);
		}
	}

	[Fact]
	public void EmptyOneByteAndTruncatedFiles_AreRefusedCleanly_ByEveryReader()
	{
		Dictionary<string, byte[]> seeds = Seeds();
		foreach (string reader in Readers)
		{
			byte[] valid = seeds[reader];
			AssertSafe(reader, "empty", new byte[0]);
			AssertSafe(reader, "one byte", new byte[] { valid[0] });
			AssertSafe(reader, "seven bytes", valid.Take(7).ToArray());
			for (int k = 1; k < 16; k++) AssertSafe(reader, "cut at " + k + "/16", valid.Take(valid.Length * k / 16).ToArray());
			AssertSafe(reader, "all zero bytes", new byte[valid.Length]);
			AssertSafe(reader, "all 0xFF bytes", Enumerable.Repeat((byte)0xFF, valid.Length).ToArray());
		}
	}

	[Fact]
	public void EveryByteOfTheHeaderFlippedInTurn_IsNeverACrash()
	{
		Dictionary<string, byte[]> seeds = Seeds();
		foreach (string reader in new[] { "geotiff", "stl", "ply", "fbx", "3mf", "asc", "obj", "step", "iges", "dxf" })
		{
			byte[] valid = seeds[reader];
			for (int i = 0; i < Math.Min(valid.Length, 96); i++)
			{
				byte[] b = (byte[])valid.Clone();
				b[i] ^= 0xFF;
				AssertSafe(reader, "byte " + i + " inverted", b);
			}
		}
	}

	[Fact]
	public void SizeFieldsThatClaimTheImpossible_AreRefusedWithoutAllocatingForThem()
	{
		Dictionary<string, byte[]> seeds = Seeds();
		// a binary STL that says it holds 4 billion triangles
		byte[] stl = (byte[])seeds["stl"].Clone();
		BitConverter.GetBytes(uint.MaxValue).CopyTo(stl, 80);
		AssertSafe("stl", "4 billion triangles", stl);
		// a PLY that says it holds 2 billion vertices and faces
		string ply = Encoding.ASCII.GetString(seeds["ply"]);
		ply = System.Text.RegularExpressions.Regex.Replace(ply, @"element vertex \d+", "element vertex 2147483647", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		ply = System.Text.RegularExpressions.Regex.Replace(ply, @"element face \d+", "element face 2147483647", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		AssertSafe("ply", "2 billion elements", Encoding.ASCII.GetBytes(ply));
		// an ASCII grid of two billion columns and rows
		AssertSafe("asc", "2 billion by 2 billion", Encoding.ASCII.GetBytes("ncols 2000000000\nnrows 2000000000\nxllcorner 0\nyllcorner 0\ncellsize 1\nNODATA_value -9999\n1 2 3\n"));
		AssertSafe("asc", "negative size", Encoding.ASCII.GetBytes("ncols -5\nnrows -5\nxllcorner 0\nyllcorner 0\ncellsize 0\nNODATA_value -9999\n"));
		// a GeoTIFF whose width and length are patched to the largest 32-bit value
		byte[] tif = (byte[])seeds["geotiff"].Clone();
		int ifd = (int)BitConverter.ToUInt32(tif, 4);
		int n = BitConverter.ToUInt16(tif, ifd);
		for (int i = 0; i < n; i++)
		{
			int e = ifd + 2 + 12 * i;
			int tag = BitConverter.ToUInt16(tif, e);
			if (tag == 256 || tag == 257)
			{
				int type = BitConverter.ToUInt16(tif, e + 2);
				if (type == 3) BitConverter.GetBytes((ushort)0xFFFF).CopyTo(tif, e + 8);   // SHORT
				else BitConverter.GetBytes(0x7FFFFFFF).CopyTo(tif, e + 8);                 // LONG
			}
		}
		AssertSafe("geotiff", "width and length 2^31", tif);
		// an OBJ face that points a billion vertices away, and a million-vertex declaration of nothing
		AssertSafe("obj", "face index 2 billion", Encoding.ASCII.GetBytes("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 2000000000\nf -2000000000 2 3\n"));
		// a FBX whose first node claims an end offset beyond the file
		byte[] fbx = (byte[])seeds["fbx"].Clone();
		BitConverter.GetBytes(uint.MaxValue).CopyTo(fbx, 27);
		AssertSafe("fbx", "node end offset beyond the file", fbx);
	}

	[Fact]
	public void NestingBombs_AndAZipThatLies_AreRefusedCleanly()
	{
		// a model file of 100,000 nested elements
		byte[] nested = Encoding.ASCII.GetBytes("<?xml version=\"1.0\"?>" + string.Concat(Enumerable.Repeat("<a>", 100000)));
		string bombPath = Path.Combine(_kit.Dir, "bomb.3mf");
		using (ZipArchive z = ZipFile.Open(bombPath, ZipArchiveMode.Create))
		{
			using (Stream s = z.CreateEntry("3D/3dmodel.model").Open()) s.Write(nested, 0, nested.Length);
			using (Stream s = z.CreateEntry("[Content_Types].xml").Open()) { byte[] c = Encoding.ASCII.GetBytes("<Types/>"); s.Write(c, 0, c.Length); }
		}
		AssertSafe("3mf", "100,000 nested elements", File.ReadAllBytes(bombPath));
		// a binary FBX whose nodes nest 200,000 levels deep: every level is a recursive call, and a stack overflow ends the whole host program (it cannot be caught)
		AssertSafe("fbx", "200,000 nested nodes", NestedFbx(200000));
		// a STEP entity whose argument list opens 200,000 parentheses
		AssertSafe("step", "200,000 nested parentheses", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=FOO(" + new string('(', 200000) + new string(')', 200000) + ");\nENDSEC;\nEND-ISO-10303-21;\n"));
		AssertSafe("step", "200,000 unclosed parentheses", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=FOO(" + new string('(', 200000) + ";\nENDSEC;\n"));
		// an E57 file whose XML section nests 100,000 elements (the container itself is valid)
		AssertSafe("e57", "100,000 nested XML elements", E57WithXml("<?xml version=\"1.0\"?>" + string.Concat(Enumerable.Repeat("<a>", 100000))));
		AssertSafe("e57", "an XML section that is not XML", E57WithXml("this is not xml at all"));
		AssertSafe("e57", "an empty XML root", E57WithXml("<e57Root/>"));
		// STEP entities that refer to themselves, to each other in a ring, to nothing, and a long chain
		AssertSafe("step", "self-referencing entities", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=POLY_LOOP('',(#1,#1,#1));\n#2=FACE_OUTER_BOUND('',#2,.T.);\n#3=FACE_SURFACE('',(#3),#3,.T.);\n#4=CLOSED_SHELL('',(#4,#3));\n#5=MANIFOLD_SOLID_BREP('',#5);\nENDSEC;\nEND-ISO-10303-21;\n"));
		AssertSafe("step", "a ring of references", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=FACE_SURFACE('',(#2),#2,.T.);\n#2=FACE_OUTER_BOUND('',#1,.T.);\n#3=CLOSED_SHELL('',(#1,#2));\n#4=MANIFOLD_SOLID_BREP('',#3);\nENDSEC;\nEND-ISO-10303-21;\n"));
		AssertSafe("step", "references to nothing", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#4=MANIFOLD_SOLID_BREP('',#999999);\n#5=CLOSED_SHELL('',(#777777,#888888));\n#6=POLY_LOOP('',(#1,#2,#3));\nENDSEC;\nEND-ISO-10303-21;\n"));
		AssertSafe("step", "a 100,000-entity chain", Encoding.ASCII.GetBytes("ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n" + string.Concat(Enumerable.Range(1, 100000).Select(i => "#" + i + "=CLOSED_SHELL('',(#" + (i + 1) + "));\n")) + "ENDSEC;\nEND-ISO-10303-21;\n"));
		// IGES with parameter counts and directory pointers that point nowhere
		AssertSafe("iges", "garbage records", Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, 400).Select(i => ("                                                                        " + "SGDPT"[i % 5] + (i + 1).ToString().PadLeft(7)) + "\n"))));
		// a DXF that is a million group codes of nothing
		AssertSafe("dxf", "a million empty groups", Encoding.ASCII.GetBytes("0\nSECTION\n2\nENTITIES\n" + string.Concat(Enumerable.Repeat("0\nPOLYLINE\n", 100000)) + "0\nENDSEC\n0\nEOF\n"));
		// a JSON job of 100,000 nested arrays
		AssertSafe("terrajob", "100,000 nested arrays", Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("[", 100000))));
		AssertSafe("geojson", "100,000 nested arrays", Encoding.ASCII.GetBytes("{\"type\":\"Feature\",\"geometry\":{\"type\":\"Polygon\",\"coordinates\":" + string.Concat(Enumerable.Repeat("[", 100000)) + "}}"));
		// an ASCII grid with one line of a million tokens
		AssertSafe("asc", "a million tokens", Encoding.ASCII.GetBytes("ncols 4\nnrows 4\nxllcorner 0\nyllcorner 0\ncellsize 1\nNODATA_value -9999\n" + string.Join(" ", Enumerable.Repeat("1", 1000000)) + "\n"));
		// an STL that is text for a while and then binary garbage
		AssertSafe("stl", "solid then garbage", Encoding.ASCII.GetBytes("solid x\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\n").Concat(Enumerable.Range(0, 5000).Select(i => (byte)(i * 31))).ToArray());
	}

	/// <summary>
	/// A valid E57 container (48-byte header, pages of 1,020 payload bytes and a CRC-32C each) whose XML section is the given text: a hostile file whose only fault is what the XML says.
	/// </summary>
	private static byte[] E57WithXml(string xml)
	{
		const int page = 1024, payload = 1020;
		byte[] xmlBytes = Encoding.UTF8.GetBytes(xml);
		byte[] logical = new byte[48 + xmlBytes.Length];
		Array.Copy(xmlBytes, 0, logical, 48, xmlBytes.Length);
		int pages = (logical.Length + payload - 1) / payload;
		byte[] file = new byte[pages * page];
		for (int p = 0; p < pages; p++)
		{
			int n = Math.Min(payload, logical.Length - p * payload);
			Array.Copy(logical, p * payload, file, p * page, n);
			uint crc = E57PointCloud.Crc32C(new ReadOnlySpan<byte>(file, p * page, payload));
			BitConverter.GetBytes(crc).CopyTo(file, p * page + payload);
		}
		Encoding.ASCII.GetBytes("ASTM-E57").CopyTo(file, 0);
		BitConverter.GetBytes(1u).CopyTo(file, 8);
		BitConverter.GetBytes(0u).CopyTo(file, 12);
		BitConverter.GetBytes((ulong)file.Length).CopyTo(file, 16);
		BitConverter.GetBytes((ulong)48).CopyTo(file, 24);
		BitConverter.GetBytes((ulong)xmlBytes.Length).CopyTo(file, 32);
		BitConverter.GetBytes((ulong)page).CopyTo(file, 40);
		// the header changed after the CRCs were taken: take page 0 again
		BitConverter.GetBytes(E57PointCloud.Crc32C(new ReadOnlySpan<byte>(file, 0, payload))).CopyTo(file, payload);
		return file;
	}

	/// <summary>A binary FBX file made of n nested empty nodes: node i holds node i + 1, every node header is 13 bytes.</summary>
	private static byte[] NestedFbx(int n)
	{
		MemoryStream ms = new MemoryStream();
		BinaryWriter w = new BinaryWriter(ms);
		w.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0"));
		w.Write(new byte[] { 0x1A, 0 });
		w.Write(7400);
		long start = ms.Position;
		for (int i = 0; i < n; i++)
		{
			w.Write((uint)(start + 13L * n + 13L * (n - i)));   // the end of node i: all deeper headers, then one 13-byte terminator per level
			w.Write(0u);
			w.Write(0u);
			w.Write((byte)0);
		}
		w.Write(new byte[13 * (n + 1)]);
		return ms.ToArray();
	}

	[Fact]
	public void MutatedValidFiles_ThousandsOfThem_NeverCrashAReader()
	{
		Dictionary<string, byte[]> seeds = Seeds();
		int total = 0;
		foreach (string reader in Readers)
		{
			FuzzTarget target = FuzzTargets.Get(reader);
			FuzzReport report = Fuzzer.Run(reader, new[] { (reader, seeds[reader]) }, target.Extension, target.Read, iterations: 120, seed: 20260101UL, timeout: TimeSpan.FromSeconds(15));
			Assert.True(report.Ok, report + "\n" + string.Join("\n", report.Failures.Take(5).Select(f => f.Kind + " " + f.Detail)));
			Assert.Equal(report.Iterations, report.Accepted + report.CleanErrors);
			total += report.Iterations;
		}
		Assert.True(total >= Readers.Length * 100);
	}

	[Fact]
	public void TheLasFileOfTheRepository_SurvivesTruncationAtEveryHeaderOffset()
	{
		string las = Terra.Tests.Fix.SourceTree.Path_("tests/data/autzen_trim.las");
		byte[] full = File.ReadAllBytes(las);
		foreach (int cut in new[] { 0, 1, 4, 24, 94, 100, 226, 227, 375, 400, 1000, 5000, full.Length / 2, full.Length - 1 })
		{
			AssertSafe("las", "cut at " + cut, full.Take(cut).ToArray());
		}
		byte[] zeroed = (byte[])full.Clone();
		for (int i = 96; i < 227; i++) zeroed[i] = 0;   // header body zeroed
		AssertSafe("las", "header zeroed", zeroed.Take(100000).ToArray());
	}
}
