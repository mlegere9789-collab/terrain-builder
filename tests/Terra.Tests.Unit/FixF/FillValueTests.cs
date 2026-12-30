using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 M3: a grid whose fill value (about -3.4e38) is not declared as nodata is read as nodata everywhere, the diagonal sensitivity cannot overflow, and a file with other impossible heights is refused with a message that names nodata.</summary>
[Xunit.Collection("Localization")]
public sealed class FillValueTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-fill-" + Guid.NewGuid().ToString("N"));

	public FillValueTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	[Fact]
	public void TheSensitivityOfAGridWithHugeDifferencesDoesNotOverflowTheBins()
	{
		int n = 20;
		float[] z = new float[n * n];
		for (int i = 0; i < z.Length; i++)
		{
			z[i] = 100f + (i % 7);
		}
		z[5 * n + 5] = -3.4028235e38f;
		z[5 * n + 6] = 3.4028235e38f;
		z[9 * n + 9] = float.MaxValue;
		SensitivityReport r = SensitivityMath.FromGrid(z, n, n, -9999f);
		Assert.True(r.Max > 1e30, "max " + r.Max);
		Assert.True(r.Median >= 0 && r.Median < 100);
		// also with the values infinite or not a number: no exception
		z[1] = float.NaN;
		z[2] = float.PositiveInfinity;
		SensitivityReport r2 = SensitivityMath.FromGrid(z, n, n, -9999f);
		Assert.True(r2.Cells > 0);
	}

	[Fact]
	public void TheSizeRuleOfAFillValueIsOneNumberAndLeavesRealHeightsAlone()
	{
		Assert.True(ElevationSanity.IsFillValue(-3.4028235e38f));
		Assert.True(ElevationSanity.IsFillValue(1e38f));
		Assert.False(ElevationSanity.IsFillValue(8848.86f));
		Assert.False(ElevationSanity.IsFillValue(-11034f));
		Assert.False(ElevationSanity.IsFillValue(-99999f));
		Assert.False(ElevationSanity.IsFillValue(float.NaN));
		Assert.False(ElevationSanity.IsFillValue(float.PositiveInfinity));
		float[] v = { 1f, -3.4e38f, float.NaN, 5e30f, -9999f, 2e29f };
		int n = ElevationSanity.Clean(v, -9999f);
		Assert.Equal(2, n);
		Assert.Equal(new[] { 1f, -9999f }, new[] { v[0], v[1] });
		Assert.True(float.IsNaN(v[2]));
		Assert.Equal(-9999f, v[3]);
		Assert.Equal(2e29f, v[5]);
	}

	[Fact]
	public void TheAsciiAndTextLatticeReadersGiveNodataForAnUndeclaredFloatFillValue()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "bad.asc"), 30, 500000, 4500000, 1, "-9999", "-3.4028235e38");
		IElevationSource s = new AsciiGridSource(asc);
		{
			float[] buf = new float[30 * 30];
			s.Read(s.Info.Full, buf);
			Assert.Equal(25, buf.Count(v => v == -9999f));
			Assert.DoesNotContain(buf, v => v < -1e30f);
		}
		// a window that only touches the block
		AsciiGridSource s2 = new AsciiGridSource(asc);
		{
			float[] buf = new float[2 * 2];
			s2.Read(new GridWindow(11, 11, 2, 2), buf);
			Assert.All(buf, v => Assert.Equal(-9999f, v));
		}
	}

	[Fact]
	public void TheBuildOfAGridWithAnUndeclaredFloatFillValueFinishesAndNamesNoMissingArgument()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "badnod.asc"), 50, 500000, 4500000, 1, "-9999", "-3.4028235e38");
		string job = TestKit.WriteJob(Path.Combine(_dir, "badnod.terrajob"), asc, 50, 500000, 4500000, 1, NodataPolicy.Interpolate);
		(int code, string output, string error) = TestKit.RunTerra("build", job, "--out", Path.Combine(_dir, "out"));
		Assert.DoesNotContain("required argument", output + error);
		Assert.DoesNotContain("IndexOutOfRange", output + error);
		Assert.True(code == 0, code + "\n" + output + "\n" + error);
		Assert.Contains("VERIFIED", output);
	}

	[Fact]
	public void WithTheDefaultVoidPolicyTheFillValueIsAVoidThatBlocksTheSolidWithItsOwnMessage()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "void.asc"), 50, 500000, 4500000, 1, "-9999", "-3.4028235e38");
		string job = TestKit.WriteJob(Path.Combine(_dir, "void.terrajob"), asc, 50, 500000, 4500000, 1);
		(int code, string output, string error) = TestKit.RunTerra("build", job, "--out", Path.Combine(_dir, "outv"));
		Assert.Equal(2, code);
		Assert.Contains("E401", output + error);
		Assert.DoesNotContain("required argument", output + error);
	}

	[Fact]
	public void TheSameGridWithTheFillValueDeclaredGivesTheSameVerifiedModel()
	{
		string a = TestKit.WriteAsc(Path.Combine(_dir, "a.asc"), 50, 500000, 4500000, 1, "-9999", "-3.4028235e38");
		string b = TestKit.WriteAsc(Path.Combine(_dir, "b.asc"), 50, 500000, 4500000, 1, "-3.4028235e38", "-3.4028235e38");
		(int ca, string oa, string ea) = TestKit.RunTerra("build", TestKit.WriteJob(Path.Combine(_dir, "a.terrajob"), a, 50, 500000, 4500000, 1, NodataPolicy.Interpolate), "--out", Path.Combine(_dir, "oa"));
		(int cb, string ob, string eb) = TestKit.RunTerra("build", TestKit.WriteJob(Path.Combine(_dir, "b.terrajob"), b, 50, 500000, 4500000, 1, NodataPolicy.Interpolate), "--out", Path.Combine(_dir, "ob"));
		Assert.True(ca == 0 && cb == 0, oa + ea + "\n---\n" + ob + eb);
	}

	[Fact]
	public void AGridWithFillValuesBeyondAnyRealHeightThatAreNotFloatMaxIsRefusedWithAMessageThatNamesNodata()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "huge.asc"), 40, 500000, 4500000, 1, "-9999", "-1e20");
		// 1e20 is above the fill rule (1e30)? no: it stays a height, the audit refuses it
		string job = TestKit.WriteJob(Path.Combine(_dir, "huge.terrajob"), asc, 40, 500000, 4500000, 1);
		(int code, string output, string error) = TestKit.RunTerra("build", job, "--out", Path.Combine(_dir, "outh"));
		Assert.NotEqual(0, code);
		Assert.Contains("E1150", output + error);
		Assert.Contains("nodata", (output + error).ToLowerInvariant());
		(int codeFr, string outFr, string errFr) = TestKit.RunTerra(true, "build", job, "--out", Path.Combine(_dir, "outh"));
		Assert.NotEqual(0, codeFr);
		Assert.Contains("E1150", outFr + errFr);
		Assert.Contains("sans données", outFr + errFr);
		// -99999 (a very common undeclared fill value) is also refused now, not built into a 100 km pit
		string asc2 = TestKit.WriteAsc(Path.Combine(_dir, "pit.asc"), 40, 500000, 4500000, 1, "-9999", "-999999");
		(int code2, string o2, string e2) = TestKit.RunTerra("build", TestKit.WriteJob(Path.Combine(_dir, "pit.terrajob"), asc2, 40, 500000, 4500000, 1), "--out", Path.Combine(_dir, "outp"));
		Assert.NotEqual(0, code2);
		Assert.Contains("E1150", o2 + e2);
	}

	[Fact]
	public void AnIndexErrorFromALibraryIsNotReportedAsAMissingArgumentButAMissingArgumentStillIs()
	{
#if !TERRA_TESTS_NET48_LIBS
		// thrown from code that is not the command line (this test assembly stands for a library of the program); the .NET Framework run compiles the tool's CliHelp into the test assembly itself,
		// so there the two cannot be told apart: this half is proven by the .NET 8 run
		Exception fromLibrary = ThrownBy(() => { int[] a = new int[1]; _ = a[Environment.ProcessorCount + 5]; });
		Assert.IsType<IndexOutOfRangeException>(fromLibrary);
		Assert.Null(CliHelp.Describe("build", fromLibrary));
		Assert.False(CliHelp.ThrownByTheCommandLine(fromLibrary));
#endif
		// a real missing argument of the command line
		(int code, string output, string error) = TestKit.RunTerra("build");
		Assert.Equal(2, code);
		Assert.Contains("required argument is missing", output + error);
	}

	private static Exception ThrownBy(Action a)
	{
		try
		{
			a();
		}
		catch (Exception ex)
		{
			return ex;
		}
		return null;
	}
}
