using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>GD5 (mixed step sizes and off-grid tiles: resampling policy and blocking) and GD6 (tiles in different zones or vertical datums: block rules).</summary>
public class Gd5MosaicTraps : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private static double Plane(double x, double y) => 100 + 0.125 * (x - GoldenKit.X0) - 0.0625 * (y - GoldenKit.YTop);

	private static readonly double[] Rect = { GoldenKit.X0 + 5, GoldenKit.YTop - 45, GoldenKit.X0 + 45, GoldenKit.YTop - 5 };

	/// <summary>The same plane held by one clean tile: the reference every resampled mosaic must equal.</summary>
	private double ReferenceVolume()
	{
		string path = _kit.Tif("reference", GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		using PipelineResult r = GoldenKit.Build(new[] { path }, Rect, GoldenKit.Exact + ";OverlapRule=First");
		return GoldenKit.Verification(r).VolumeMesh;
	}

	private string Left() => _kit.Tif("left", GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));

	[Fact]
	public void ATileOffTheGridByAQuarterStep_IsBlockedByDefault_AndResampledOnRequest_ForEveryPolicy()
	{
		string right = _kit.Tif("right_off", GoldenKit.Tile(41, 101, 0.5, GoldenKit.X0 + 30 + 0.125, GoldenKit.YTop, Plane));   // its lattice is 0.125 m east of the left tile's
		string left = Left();
		TerraException blocked = Assert.Throws<TerraException>(() => GoldenKit.Build(new[] { left, right }, Rect, GoldenKit.Exact + ";OverlapRule=First"));
		Assert.Equal("E205", blocked.Msg.Code);
		Assert.Contains("0.25", blocked.Msg.Text);   // "off the common grid by 0.250000 steps"
		double reference = ReferenceVolume();
		foreach (string policy in new[] { "Nearest", "Bilinear", "Bicubic" })
		{
			using PipelineResult r = GoldenKit.Build(new[] { left, right }, Rect, GoldenKit.Exact + ";OverlapRule=First;DataOps.Resample.Policy=" + policy);
			VerificationReport v = GoldenKit.Verification(r);
			Assert.True(v.Verified, policy + ": " + GoldenKit.Why(v));
			Assert.Contains(r.Messages, m => m.Code == "W320" && m.Text.Contains(policy));   // the resampling is said, never silent
			if (policy != "Nearest")
			{
				// interpolation reproduces a plane: the model is the plane again, to the float32 rounding of the resampled heights
				Assert.InRange(Math.Abs(v.VolumeMesh - reference) / reference, 0.0, 1e-6);
			}
		}
	}

	[Fact]
	public void ATileOnAnotherStep_IsBlockedByDefault_AndResampledToTheFinestStepOnRequest()
	{
		string coarse = _kit.Tif("coarse", GoldenKit.Tile(21, 51, 1.0, GoldenKit.X0 + 30, GoldenKit.YTop, Plane));   // a 1 m grid, its lattice nodes on every second node of the 0.5 m one
		string left = Left();
		Assert.Equal("E205", GoldenKit.Code(() => GoldenKit.Build(new[] { left, coarse }, Rect, GoldenKit.Exact + ";OverlapRule=First").Dispose()));
		using PipelineResult r = GoldenKit.Build(new[] { left, coarse }, Rect, GoldenKit.Exact + ";OverlapRule=First;DataOps.Resample.Policy=Bilinear");
		GoldenKit.AssertAccepted(r, 0.0, "mixed steps resampled");
		Assert.Contains(r.Messages, m => m.Code == "W320");
		Assert.InRange(Math.Abs(GoldenKit.Verification(r).VolumeMesh - ReferenceVolume()) / ReferenceVolume(), 0.0, 1e-6);
		// the mosaic's own record of what it resampled
		MosaicSource m = new MosaicSource(new List<(IElevationSource, string)> { (GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane), "a"), (GoldenKit.Tile(21, 51, 1.0, GoldenKit.X0 + 30, GoldenKit.YTop, Plane), "b") }, OverlapRule.First, new MosaicOptions { Resample = ResamplePolicy.Bilinear });
		Assert.Equal(0.5, m.Info.Step);
		Assert.Equal("b", Assert.Single(m.Resampled).Tile);
	}

	[Fact]
	public void TilesInDifferentZones_AreBlocked_E1210_AndTheMessageNamesBothSystems()
	{
		string left = Left();
		string other = _kit.Tif("zone2", GoldenKit.Tile(41, 101, 0.5, GoldenKit.X0 + 30, GoldenKit.YTop, Plane, crs: "EPSG:32632"));
		TerraException ex = Assert.Throws<TerraException>(() => GoldenKit.Build(new[] { left, other }, Rect, GoldenKit.Exact));
		Assert.Equal("E1210", ex.Msg.Code);   // fix round Q: it was E201, the text of a file with no coordinate system
		Assert.Contains("EPSG:32631", ex.Msg.Evidence);
		Assert.Contains("EPSG:32632", ex.Msg.Evidence);
		Assert.Equal("The tiles use different coordinate systems: EPSG:32631 and EPSG:32632; reproject them to one system.", ex.Msg.Text);
		Assert.Contains("Reproject", ex.Msg.Fix);
	}

	[Fact]
	public void TilesInDifferentVerticalDatums_AreBlocked_E202_AnUnnamedDatumJoinsAnyOther()
	{
		ArraySource a = MKit.Tile(11, 11, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane, vertical: "EPSG:5714");
		ArraySource b = MKit.Tile(11, 11, 0.5, GoldenKit.X0 + 5, GoldenKit.YTop, Plane, vertical: "EPSG:5773");
		ArraySource unnamed = MKit.Tile(11, 11, 0.5, GoldenKit.X0 + 5, GoldenKit.YTop, Plane, vertical: "");
		TerraException ex = Assert.Throws<TerraException>(() => new MosaicSource(new List<(IElevationSource, string)> { (a, "a"), (b, "b") }, OverlapRule.First));
		Assert.Equal("E202", ex.Msg.Code);
		Assert.Contains("EPSG:5714", ex.Msg.Evidence);
		Assert.Contains("EPSG:5773", ex.Msg.Evidence);
		MosaicSource ok = new MosaicSource(new List<(IElevationSource, string)> { (a, "a"), (unnamed, "b") }, OverlapRule.First);
		Assert.Equal("EPSG:5714", ok.Info.Vertical);
	}
}
