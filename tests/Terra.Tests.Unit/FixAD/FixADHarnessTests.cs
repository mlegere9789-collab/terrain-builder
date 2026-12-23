using System.IO;
using Xunit;

namespace Terra.Tests.FixAD;

/// <summary>
/// AD-4: the differential harness (tests/Terra.Tests.Differential) is deterministic. The one fuzz difference of the pure tag, Terra.IO.RasterByteSource.get_Length() (orig 0, rebuilt 398), was not the product (the file
/// RasterByteSource.cs is identical): the generator left FileStreams open, a later attempt on the same file failed with a sharing violation, another constructor was taken, and the orig and the new call received other
/// file names. The harness now releases what each call made, and each fuzz run has its own working folder. These tests read the harness source (the differential suite itself needs the original binaries).
/// </summary>
public sealed class FixADHarnessTests
{
	private static string Read(string file)
	{
		return File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("tests", "Terra.Tests.Differential", file));
	}

	[Fact]
	public void EveryCallReleasesTheDisposableObjectsItMade()
	{
		string gen = Read("Gen.cs");
		Assert.Contains("public void DisposeAll()", gen);
		Assert.Contains("Track(made);", gen);
		string fuzz = Read("DiffFuzz.cs");
		Assert.Contains("try { return InvokeWith(g, t, m); } finally { g.DisposeAll(); }", fuzz);
		Assert.Contains("g.Track(ret);", fuzz);
		Assert.Contains("FuzzFolder.Clean();", fuzz);   // every call starts in an empty folder
	}

	[Fact]
	public void EveryFuzzRunHasItsOwnWorkingFolder()
	{
		string fuzz = Read("DiffFuzz.cs");
		Assert.Contains("FuzzFolder.For(asm, Environment.ProcessId)", fuzz);
		Assert.DoesNotContain("\"terra-fuzz-\" + asm);", fuzz);
		Assert.Contains("public static void RemoveStale()", fuzz);
	}

	[Fact]
	public void TheDeterminismTestsAreInTheDifferentialProject()
	{
		string t = Read("HarnessDeterminism.cs");
		Assert.Contains("WhenEachCallReleasesWhatItMade_EveryCallOfASeedGetsTheSameArguments", t);
		Assert.Contains("WithoutReleasingTheHandles_TheSecondCallOfASeedCanGetOtherArguments_TheHazardThatWasFixed", t);
	}
}
