using System;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>
/// Regression tests of the reader hardening found by the hostile-file golden dataset (GD7): each of these inputs used to exhaust memory, hang, or overflow the stack of the host program
/// (a stack overflow cannot be caught: it ends Rhino). Each must now be a clean refusal or a report of errors, quickly, within bounded memory.
/// </summary>
public class ReaderHardeningTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixm-harden-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public ReaderHardeningTests() { Directory.CreateDirectory(_dir); }

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	private string Write(string name, byte[] bytes)
	{
		string p = Path.Combine(_dir, name);
		File.WriteAllBytes(p, bytes);
		return p;
	}

	private static byte[] Tetra(Action<string> writer, string dir, string name)
	{
		string p = Path.Combine(dir, name);
		writer(p);
		return File.ReadAllBytes(p);
	}

	/// <summary>A binary FBX of n nested empty nodes (13-byte headers): n levels of recursion for a reader that does not bound its depth.</summary>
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
			w.Write((uint)(start + 13L * n + 13L * (n - i)));
			w.Write(0u);
			w.Write(0u);
			w.Write((byte)0);
		}
		w.Write(new byte[13 * (n + 1)]);
		return ms.ToArray();
	}

	[Fact]
	public void Fbx_NodesNestedMoreThanSixtyFourLevels_AreReportedNotRecursedInto()
	{
		FbxModel m = FbxFormat.Read(Write("nested.fbx", NestedFbx(300000)));
		Assert.False(m.Report.Valid);
		Assert.Contains(m.Report.Errors, e => e.Contains("nested more than 64 levels"));
		// a file at the edge is still read: a few levels are normal
		Assert.DoesNotContain(FbxFormat.Read(Write("shallow.fbx", NestedFbx(40))).Report.Errors, e => e.Contains("nested more than"));
	}

	[Fact]
	public void Fbx_AnArrayThatClaimsMoreElementsThanItsDataHolds_IsAnErrorNotAnAllocation()
	{
		MeshData tetra = new MeshData(new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 }, new[] { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 });
		byte[] good = Tetra(p => FbxFormat.WriteBinary(p, tetra), _dir, "good.fbx");
		Assert.True(FbxFormat.Read(Write("good2.fbx", good)).Report.Valid);
		// every byte of the file in turn raised to 0xFF: no outcome may allocate more than the file can fill (the test host would be killed by a multi-gigabyte allocation)
		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 0; i < good.Length; i += 1)
		{
			byte[] b = (byte[])good.Clone();
			b[i] = 0xFF;
			try { FbxFormat.Read(Write("m.fbx", b)); }
			catch (TerraException) { }
		}
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.True(allocated < 600L * 1024 * 1024, "reading " + good.Length + " damaged copies allocated " + allocated / 1048576 + " MB");
	}

	[Fact]
	public void Fbx_ANodeThatClaimsFourBillionProperties_StopsAtTheFirstOneItCannotRead()
	{
		MeshData tetra = new MeshData(new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 }, new[] { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 });
		byte[] b = Tetra(p => FbxFormat.WriteBinary(p, tetra), _dir, "claims.fbx");
		BitConverter.GetBytes(uint.MaxValue).CopyTo(b, 31);   // the property count of the first node
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		long before = GC.GetAllocatedBytesForCurrentThread();
		FbxModel m = FbxFormat.Read(Write("claims2.fbx", b));
		Assert.False(m.Report.Valid);
		Assert.True(sw.Elapsed.TotalSeconds < 5, "took " + sw.Elapsed.TotalSeconds + " s");
		Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 100L * 1024 * 1024);
	}

	[Fact]
	public void ThreeMf_APartNestedMoreThanSixtyFourLevels_IsRefusedAtOnce_E104()
	{
		string path = Path.Combine(_dir, "bomb.3mf");
		using (System.IO.Compression.ZipArchive z = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
		{
			byte[] nested = Encoding.ASCII.GetBytes("<?xml version=\"1.0\"?>" + string.Concat(Enumerable.Repeat("<a>", 100000)));
			using (Stream s = z.CreateEntry("3D/3dmodel.model").Open()) s.Write(nested, 0, nested.Length);
			byte[] types = Encoding.ASCII.GetBytes("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/></Types>");
			using (Stream s = z.CreateEntry("[Content_Types].xml").Open()) s.Write(types, 0, types.Length);
		}
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		TerraException ex = Assert.Throws<TerraException>(() => ThreeMfFormat.Read(path));
		Assert.Equal("E104", ex.Msg.Code);
		Assert.Contains("nested more than 64 levels", ex.Msg.Evidence);
		Assert.True(sw.Elapsed.TotalSeconds < 5, "took " + sw.Elapsed.TotalSeconds + " s");
		// a real model is only a few levels deep
		MeshData tetra = new MeshData(new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 }, new[] { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 });
		ThreeMfFormat.Write(Path.Combine(_dir, "ok.3mf"), tetra);
		Assert.True(ThreeMfFormat.Read(Path.Combine(_dir, "ok.3mf")).Report.Valid);
	}

	[Fact]
	public void Step_ListsNestedMoreThanSixtyFourLevels_AreAParseErrorOfThatEntity_NotAStackOverflow()
	{
		string text = "ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=FOO(" + new string('(', 200000) + new string(')', 200000) + ");\nENDSEC;\nEND-ISO-10303-21;\n";
		StepModel m = StepFormat.Read(Write("nested.stp", Encoding.ASCII.GetBytes(text)));
		Assert.False(m.Report.Valid);
		Assert.Contains(m.Report.Errors, e => e.Contains("cannot parse #1"));
		// ordinary nesting (a list of lists of references, 3 deep) still parses: a round trip of a real file is the other tests' business, here only the limit's edge
		string ok = "ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1=FOO(" + new string('(', 60) + new string(')', 60) + ");\nENDSEC;\nEND-ISO-10303-21;\n";
		Assert.DoesNotContain(StepFormat.Read(Write("edge.stp", Encoding.ASCII.GetBytes(ok))).Report.Errors, e => e.Contains("cannot parse #1"));
	}


	/// <summary>A valid E57 container (48-byte header, 1,024-byte pages with a CRC-32C each) whose XML section is the given text.</summary>
	private static byte[] E57WithXml(string xml)
	{
		const int page = 1024, payload = 1020;
		byte[] xmlBytes = Encoding.UTF8.GetBytes(xml);
		byte[] logical = new byte[48 + xmlBytes.Length];
		Array.Copy(xmlBytes, 0, logical, 48, xmlBytes.Length);
		int pages = (logical.Length + payload - 1) / payload;
		byte[] file = new byte[pages * page];
		for (int p = 0; p < pages; p++) Array.Copy(logical, p * payload, file, p * page, Math.Min(payload, logical.Length - p * payload));
		Encoding.ASCII.GetBytes("ASTM-E57").CopyTo(file, 0);
		BitConverter.GetBytes(1u).CopyTo(file, 8);
		BitConverter.GetBytes((ulong)file.Length).CopyTo(file, 16);
		BitConverter.GetBytes((ulong)48).CopyTo(file, 24);
		BitConverter.GetBytes((ulong)xmlBytes.Length).CopyTo(file, 32);
		BitConverter.GetBytes((ulong)page).CopyTo(file, 40);
		for (int p = 0; p < pages; p++) BitConverter.GetBytes(E57PointCloud.Crc32C(new ReadOnlySpan<byte>(file, p * page, payload))).CopyTo(file, p * page + payload);
		return file;
	}

	[Fact]
	public void E57_AnXmlSectionNestedMoreThanSixtyFourLevels_IsRefusedAtOnce_AndAnOrdinaryOneIsStillRead()
	{
		string bomb = Write("bomb.e57", E57WithXml("<?xml version=\"1.0\"?>" + string.Concat(Enumerable.Repeat("<a>", 100000))));
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		TerraException ex = Assert.Throws<TerraException>(() => new E57PointCloud(bomb));
		Assert.Contains("nested more than 64 levels", ex.Msg.Evidence);
		Assert.True(sw.Elapsed.TotalSeconds < 5, "took " + sw.Elapsed.TotalSeconds + " s");
		// a section with the right container and no point cloud in it is refused for that reason, not for its depth
		string empty = Write("empty.e57", E57WithXml("<e57Root><data3D/></e57Root>"));
		TerraException other = Assert.Throws<TerraException>(() => new E57PointCloud(empty));
		Assert.DoesNotContain("nested more than", other.Msg.Evidence);
	}


	[Fact]
	public void WmsCapabilities_AnAnswerNestedMoreThanSixtyFourLevels_IsNotXml_AndANormalOneIsParsed()
	{
		string bomb = "<?xml version=\"1.0\"?>" + string.Concat(Enumerable.Repeat("<a>", 100000));
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		Terra.IO.Download.IgnDownloadException ex = Assert.Throws<Terra.IO.Download.IgnDownloadException>(() => Terra.IO.Download.WmsCapabilities.Parse(bomb));
		Assert.Contains("not XML", ex.Message);
		Assert.Null(Terra.IO.Download.WmsCapabilities.ServiceException(bomb));
		Assert.True(sw.Elapsed.TotalSeconds < 5, "took " + sw.Elapsed.TotalSeconds + " s");
		Assert.Equal("InvalidParameterValue: bad layer", Terra.IO.Download.WmsCapabilities.ServiceException("<ServiceExceptionReport><ServiceException code=\"InvalidParameterValue\">bad layer</ServiceException></ServiceExceptionReport>"));
	}

	[Fact]
	public void TheFuzzTargetsForFootprintsAndAreas_GetAModelSystem_SoAValidSeedReachesTheRealParser()
	{
		Assert.Equal("EPSG:32631", Terra.Pipeline.FuzzTargets.FuzzModelCrs);
		string geojson = "{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"Feature\",\"properties\":{},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[[5.0,45.0],[5.1,45.0],[5.1,45.1],[5.0,45.1],[5.0,45.0]]]}}]}";
		string path = Write("area.geojson", Encoding.UTF8.GetBytes(geojson));
		// no model system: refused at the first position (nothing is assumed)
		Assert.Equal("E201", Assert.Throws<TerraException>(() => FootprintReader.Read(path)).Msg.Code);
		// the fuzz target's reader accepts the same file
		Terra.Pipeline.FuzzTargets.Get("geojson").Read(path);
		Terra.Pipeline.FuzzTargets.Get("footprint-shp");   // exists and takes the same model system
	}
}
