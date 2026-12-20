using System;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-4: TerrainBuild's cycling options reach every value and wrap correctly.</summary>
public class OptionCycleTests
{
	[Fact]
	public void NodataCyclesThroughEverySevenValuesAndComesBackToTheStart()
	{
		var walk = OptionCycle.Walk(NodataPolicy.Void);
		Assert.Equal(new[] { NodataPolicy.Constant, NodataPolicy.Interpolate, NodataPolicy.Tin, NodataPolicy.Idw, NodataPolicy.MinCurvature, NodataPolicy.OtherSource, NodataPolicy.Void }, walk);
		// from Idw the next value is MinCurvature (the old "% 3" went back to Interpolate)
		Assert.Equal(NodataPolicy.MinCurvature, OptionCycle.Next(NodataPolicy.Idw));
		Assert.Equal(NodataPolicy.Void, OptionCycle.Next(NodataPolicy.OtherSource));
	}

	[Fact]
	public void OtherSourceIsSkippedWhenThereIsNoFillSource()
	{
		Func<NodataPolicy, bool> noFile = p => p != NodataPolicy.OtherSource;
		var walk = OptionCycle.Walk(NodataPolicy.Void, noFile);
		Assert.DoesNotContain(NodataPolicy.OtherSource, walk);
		Assert.Equal(6, walk.Count);
		Assert.Equal(NodataPolicy.Void, OptionCycle.Next(NodataPolicy.MinCurvature, noFile));
	}

	[Fact]
	public void SurfaceModeCyclesThroughAllFourModesIncludingPointCloudTin()
	{
		var walk = OptionCycle.Walk(SurfaceMode.ExactGrid);
		Assert.Equal(new[] { SurfaceMode.AdaptiveTin, SurfaceMode.PointCloudTin, SurfaceMode.NurbsPatches, SurfaceMode.ExactGrid }, walk);
		Assert.Equal(SurfaceMode.NurbsPatches, OptionCycle.Next(SurfaceMode.PointCloudTin));
	}

	[Fact]
	public void DiagonalRuleCyclesThroughAllFive()
	{
		Assert.Equal(Enum.GetValues(typeof(DiagonalRule)).Length, OptionCycle.Walk(DiagonalRule.FixedNE).Count);
		Assert.Equal(DiagonalRule.FixedNE, OptionCycle.Next(DiagonalRule.BestFit));
	}

	[Fact]
	public void WhenNothingIsAllowedTheValueStays()
	{
		Assert.Equal(SurfaceMode.AdaptiveTin, OptionCycle.Next(SurfaceMode.AdaptiveTin, m => false));
	}

	[Fact]
	public void TerrainBuildUsesTheCycleForAllThreeOptions()
	{
		string t = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainBuild.cs"));
		Assert.Contains("OptionCycle.Next(job.Surface.Mode)", t);
		Assert.Contains("OptionCycle.Next(job.Surface.Diagonal)", t);
		Assert.Contains("OptionCycle.Next(job.Surface.Nodata", t);
		Assert.DoesNotContain("(int)(job.Surface.Nodata + 1) % 3", t);
		Assert.DoesNotContain("SurfaceMode.NurbsPatches, \n", t);
	}
}
