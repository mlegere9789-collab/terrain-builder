using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of the "is it ready for this machine" check: solids of known size, volume, thickness and overhang are judged against the preset machines.</summary>
public class PrinterReadinessTests
{
	private static readonly MachineProfile Fdm = MachineProfile.Find("Prusa MK4");      // 250 x 210 x 220 mm, wall 0.8, feature 0.4, overhang 45, layer 0.2
	private static readonly MachineProfile Router = MachineProfile.Find("CNC router");  // 600 x 400 x 100 mm, mills from the top

	/// <summary>A terrain block: a tilted plane over cols x rows nodes of the given step (1 unit = 1 mm), base at 0.</summary>
	private static (double[] v, int[] t) Block(int cells, double stepMm, double z0, double slope = 0.0)
	{
		ArraySource src = MKit.Plane(cells + 1, cells + 1, stepMm, slope, 0.0, z0);
		SolidResult s = SolidBuilder.Build(MKit.Exact(src), new SolidOptions { BaseElevation = 0.0, CleanWalls = true });
		return (s.Vertices, s.Triangles);
	}

	[Fact]
	public void ASmallFlatBlock_IsReady_AndItsSizeVolumeAndLayersAreTheClosedFormValues()
	{
		// 100 x 100 mm, top plane z = 20 + 0.125 p: 20 .. 32.5 mm high, base at 0. Volume = (20 + 0.125 * 50) * 100 * 100 mm3 = 262,500 mm3 = 262.5 cm3
		(double[] v, int[] t) = Block(20, 5.0, 20.0, 0.125);
		ReadinessReport r = PrinterReadiness.Check(v, t, Fdm, unitsToMm: 1.0);
		Assert.Equal(100.0, r.SizeMm.x, 6);
		Assert.Equal(100.0, r.SizeMm.y, 6);
		Assert.Equal(32.5, r.SizeMm.z, 6);
		Assert.Equal("OK", r.Get("TOPOLOGY").Status);
		Assert.Equal(262.5, r.Get("VOLUME").Value, 4);
		Assert.Equal("INFO", r.Get("VOLUME").Status);
		Assert.Contains("262.5 cm3", r.Get("VOLUME").Detail);
		Assert.Contains("326 g in PLA", r.Get("VOLUME").Detail);   // 262.5 cm3 x 1.24 g/cm3 = 325.5, written with no decimals
		ReadinessFinding size = r.Get("SIZE");
		Assert.Equal("OK", size.Status);
		Assert.Equal(100.0, size.Value, 6);
		Assert.Equal(250.0, size.Limit, 6);
		Assert.Equal("OK", r.Get("OVERHANG").Status);
		ReadinessFinding layers = r.Get("LAYERS");
		Assert.Equal("INFO", layers.Status);
		Assert.Equal(32.5 / 0.2, layers.Value, 6);
		Assert.Equal("OK", r.Get("THICKNESS").Status);
		Assert.Equal("READY", r.Verdict);
		Assert.True(r.Ready);
		Assert.Null(r.SuggestedSplit);
	}

	[Fact]
	public void TheSameModelInMetresAndInMillimetres_GivesTheSameReport_WhenTheUnitFactorIsGiven()
	{
		(double[] vmm, int[] t) = Block(20, 5.0, 20.0, 0.125);
		double[] vm = vmm.Select(x => x / 1000.0).ToArray();
		ReadinessReport a = PrinterReadiness.Check(vmm, t, Fdm, 1.0);
		ReadinessReport b = PrinterReadiness.Check(vm, t, Fdm, 1000.0);
		Assert.Equal(a.SizeMm.x, b.SizeMm.x, 6);
		Assert.Equal(a.SizeMm.z, b.SizeMm.z, 6);
		Assert.Equal(a.Get("VOLUME").Value, b.Get("VOLUME").Value, 4);
		Assert.Equal(a.Verdict, b.Verdict);
		Assert.Equal(a.Findings.Select(f => f.Id + f.Status).ToArray(), b.Findings.Select(f => f.Id + f.Status).ToArray());
	}

	[Theory]
	[InlineData(300.0, 300.0, 2, 2)]    // 300 / (250 * 0.95) -> 2 and 300 / (210 * 0.95) -> 2
	[InlineData(600.0, 100.0, 3, 1)]    // 3 blocks along the long side
	[InlineData(500.0, 200.0, 3, 1)]    // 500 / 237.5 -> 3, 200 / 199.5 -> 2: 3 x 2 = 6; turned: 500 / 199.5 -> 3, 200 / 237.5 -> 1: 3 x 1 = 3 is fewer
	public void ABlockTooBigForTheMachine_IsRefused_WithTheSmallestSplitThatFits(double xMm, double yMm, int cols, int rows)
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, xMm, yMm, 20);
		ReadinessReport r = PrinterReadiness.Check(v, t, Fdm, 1.0);
		ReadinessFinding size = r.Get("SIZE");
		Assert.Equal("FAIL", size.Status);
		Assert.Equal((cols, rows), r.SuggestedSplit.Value);
		Assert.Contains("Split the model into " + cols + " x " + rows + " blocks", size.Suggestion);
		Assert.Equal("NOT READY", r.Verdict);
		Assert.False(r.Ready);
	}

	[Fact]
	public void ABlockThatFitsOnlyWhenTurned_IsAccepted_AndSaysSo_AndATallOneIsRefusedForItsHeight()
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 205, 240, 30);   // 250 x 210: 205 <= 250 but 240 > 210; turned: 205 <= 210 and 240 <= 250
		ReadinessFinding fits = PrinterReadiness.Check(v, t, Fdm, 1.0).Get("SIZE");
		Assert.Equal("OK", fits.Status);
		Assert.Contains("when turned 90 degrees", fits.Detail);
		(double[] v2, int[] t2) = MKit.Box(0, 0, 0, 50, 50, 300);
		ReadinessReport tall = PrinterReadiness.Check(v2, t2, Fdm, 1.0);
		Assert.Equal("FAIL", tall.Get("SIZE").Status);
		Assert.Contains("the height 300.0 mm exceeds 220 mm", tall.Get("SIZE").Detail);
		Assert.Contains("Reduce the scale to 73 percent", tall.Get("SIZE").Suggestion);   // 220 / 300
	}

	[Fact]
	public void AnUpsideDownPyramid_HasAnOverhangOfTheExactSurfaceArea_AndARouterCannotMillIt()
	{
		// top 100 x 100 mm at height 20, apex 20 mm below its centre: every side face leans out; the face slope is atan(20 / 50) = 21.8 degrees from horizontal,
		// so the surface normal points 68.2 degrees from horizontal: more than the 45 degree limit. Area of one face: 100 * sqrt(50^2 + 20^2) / 2
		(double[] v, int[] t) = MKit.InvertedPyramid(100.0, 20.0);
		Assert.True(MKit.SignedVolume(v, t) > 0 && MKit.Topology(t).ClosedManifold, "the test mesh itself is a closed outward solid");
		Assert.Equal(100.0 * 100.0 * 20.0 / 3.0, MKit.SignedVolume(v, t), 6);
		double overhang = 4 * 100.0 * Math.Sqrt(50.0 * 50.0 + 20.0 * 20.0) / 2.0;
		ReadinessFinding f = PrinterReadiness.Check(v, t, Fdm, 1.0).Get("OVERHANG");
		Assert.Equal("WARN", f.Status);
		Assert.Equal(overhang, f.Value, 4);
		Assert.Contains("68 degrees", f.Detail);
		ReadinessFinding mill = PrinterReadiness.Check(v, t, Router, 1.0).Get("OVERHANG");
		Assert.Equal("FAIL", mill.Status);
		Assert.Equal(overhang, mill.Value, 4);
		// a steeper pyramid (apex 100 below) leans out only 26.6 degrees from vertical: inside the limit, no overhang on a printer (but still an undercut for the router)
		(double[] v2, int[] t2) = MKit.InvertedPyramid(100.0, 100.0);
		Assert.Equal("OK", PrinterReadiness.Check(v2, t2, Fdm, 1.0).Get("OVERHANG").Status);
		Assert.Equal("FAIL", PrinterReadiness.Check(v2, t2, Router, 1.0).Get("OVERHANG").Status);
		Assert.Equal("OK", PrinterReadiness.Check(Block(10, 10.0, 15.0).v, Block(10, 10.0, 15.0).t, Router, 1.0).Get("OVERHANG").Status);
	}

	[Theory]
	[InlineData(0.3, "FAIL")]    // below the 0.4 mm minimum feature
	[InlineData(0.6, "WARN")]    // above the minimum feature, below the 0.8 mm minimum wall
	[InlineData(3.0, "OK")]
	public void ASolidThinnerThanTheMachineLimits_IsGradedBelowAndAboveTheMinimumsTopToBottom(double thicknessMm, string expected)
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 60, 60, thicknessMm);   // a plate: thin top to bottom everywhere
		ReadinessFinding f = PrinterReadiness.Check(v, t, Fdm, 1.0).Get("THICKNESS");
		Assert.Equal(expected, f.Status);
	}

	[Theory]
	[InlineData(0.3, "FAIL")]
	[InlineData(0.6, "WARN")]
	[InlineData(3.0, "OK")]
	public void AThinStandingWall_IsGradedByItsWidthInHorizontalSlices(double widthMm, string expected)
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 80, widthMm, 30);   // 30 mm tall wall of the given thickness
		ReadinessReport r = PrinterReadiness.Check(v, t, Fdm, 1.0);
		Assert.Equal(expected, r.Get("WALLS").Status);
		if (expected == "OK") Assert.Equal("READY", r.Verdict);
	}

	[Theory]
	[InlineData(1.0, "WARN")]    // 5 layers of 0.2 mm: the relief would look flat
	[InlineData(1.9, "WARN")]    // 9.5 layers
	[InlineData(2.0, "INFO")]    // exactly 10 layers
	[InlineData(25.0, "INFO")]
	public void TheLayerCountWarnsBelowTenLayers(double heightMm, string expected)
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 40, 40, heightMm);
		Assert.Equal(expected, PrinterReadiness.Check(v, t, Fdm, 1.0).Get("LAYERS").Status);
	}

	[Fact]
	public void AnOpenMesh_IsNotAWatertightSolid_AndTheVerdictIsNotReady()
	{
		(double[] v, int[] t) = Block(10, 10.0, 20.0, 0.0);
		int[] open = t.Take(t.Length - 3).ToArray();   // one triangle missing
		ReadinessReport r = PrinterReadiness.Check(v, open, Fdm, 1.0);
		Assert.Equal("FAIL", r.Get("TOPOLOGY").Status);
		Assert.Equal("NOT READY", r.Verdict);
		Assert.Contains("[FAIL] Not a watertight solid", r.ToText());
	}

	[Fact]
	public void ARouterAndALaserCutter_AreJudgedByTheirOwnRules()
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 100, 100, 30);
		Assert.NotNull(PrinterReadiness.Check(v, t, Router, 1.0).Findings.SingleOrDefault(f => f.Id == "OVERHANG"));
		MachineProfile laser = MachineProfile.Find("Laser");
		ReadinessReport r = PrinterReadiness.Check(v, t, laser, 1.0);
		Assert.Equal("LAYERS", r.Get("LAYERS").Id);
		Assert.Contains("10.0 sheets of 3.0 mm", r.Get("LAYERS").Detail);   // 30 / 3
		Assert.Equal("INFO", r.Get("THICKNESS").Status);   // sheets: the vertical thickness is set by the stack
		Assert.DoesNotContain(r.Findings, f => f.Id == "WALLS");
	}

	[Fact]
	public void ReadinessText_ListsTheVerdictTheSizeAndEveryFinding()
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 300, 300, 20);
		ReadinessReport r = PrinterReadiness.Check(v, t, Fdm, 1.0);
		string text = r.ToText();
		Assert.StartsWith("Machine check for Prusa MK4: NOT READY", text);
		Assert.Contains("Model size 300.0 x 300.0 x 20.0 mm; build volume 250 x 210 x 220 mm.", text);
		Assert.Contains("Suggestion: Split the model into 2 x 2 blocks", text);
		Assert.StartsWith("<", r.ToHtml().TrimStart());
	}

	// ---- profiles --------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void MachinePresets_AreAllValid_FindableByANamePrefix_AndBuildFromTheOptions()
	{
		foreach (MachineProfile p in MachineProfile.Presets) p.Validate();
		Assert.Equal(7, MachineProfile.Presets.Count);
		Assert.Equal("Bambu Lab X1", MachineProfile.Find("bambu").Name);
		Assert.Equal("Formlabs Form 3 (resin)", MachineProfile.Find("FORMLABS").Name);
		Assert.Null(MachineProfile.Find("a machine nobody made"));
		Assert.Null(MachineProfile.FromOptions(new PrinterOptions()));
		Assert.Equal("Ultimaker S5", MachineProfile.FromOptions(new PrinterOptions { Profile = "ultimaker" }).Name);
		TerraException ex = Assert.Throws<TerraException>(() => MachineProfile.FromOptions(new PrinterOptions { Profile = "nope" }));
		Assert.Equal("E787", ex.Msg.Code);
		Assert.Contains("Prusa MK4", ex.Msg.Evidence);
	}

	[Fact]
	public void CustomProfiles_RoundTripThroughJson_AndImpossibleOnesAreRefused_E787()
	{
		MachineProfile mine = new MachineProfile("Garden printer", MachineKind.FdmPrinter, 400, 300, 350, 1.2, 50, 0.6, 0.3, "my own");
		MachineProfile again = MachineProfile.FromJson(mine.ToJson());
		Assert.Equal(mine, again);
		Assert.Equal(mine, MachineProfile.FromOptions(new PrinterOptions { Profile = "custom", CustomProfileJson = mine.ToJson() }));
		foreach (MachineProfile bad in new[]
		{
			mine with { Name = " " }, mine with { BuildX = 0 }, mine with { MinWall = -1 }, mine with { MinFeature = 2.0 },   // feature above wall
			mine with { MaxOverhangDeg = 120 }, mine with { LayerHeight = -0.1 }, mine with { BuildZ = double.PositiveInfinity },
		})
		{
			Assert.Equal("E787", Assert.Throws<TerraException>(() => bad.Validate()).Msg.Code);
		}
		Assert.Equal("E787", Assert.Throws<TerraException>(() => MachineProfile.FromJson("{ not json")).Msg.Code);
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 10, 10, 10);
		Assert.Equal("E787", Assert.Throws<TerraException>(() => PrinterReadiness.Check(v, t, mine, 0.0)).Msg.Code);
		Assert.Equal("E787", Assert.Throws<TerraException>(() => PrinterReadiness.Check(v, t, mine, double.NaN)).Msg.Code);
	}

	// ---- the geometric helpers ---------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Edt2D_GivesTheSquaredDistanceToTheNearestFeaturePixel()
	{
		const int nx = 23, ny = 17;
		float[] f = Enumerable.Repeat(1e12f, nx * ny).ToArray();
		var features = new[] { (5, 4), (18, 12) };
		foreach ((int x, int y) in features) f[y * nx + x] = 0f;
		PrinterReadiness.Edt2D(f, nx, ny);
		for (int y = 0; y < ny; y++)
		{
			for (int x = 0; x < nx; x++)
			{
				float expected = features.Min(p => (float)((x - p.Item1) * (x - p.Item1) + (y - p.Item2) * (y - p.Item2)));
				Assert.Equal(expected, f[y * nx + x]);
			}
		}
	}

	[Fact]
	public void ThinCount_FindsTheThinStripButNotTheThickSquare_AndIgnoresTheRoundedCornersOfTheSquare()
	{
		const int nx = 100, ny = 60;
		bool[] mask = new bool[nx * ny];
		for (int y = 5; y < 45; y++) for (int x = 5; x < 45; x++) mask[y * nx + x] = true;   // 40 x 40 square: thick
		Assert.Equal(0, PrinterReadiness.ThinCount(mask, nx, ny, 3.0, out List<int> none));
		Assert.Empty(none);
		for (int y = 10; y < 12; y++) for (int x = 55; x < 85; x++) mask[y * nx + x] = true;   // a 30 x 2 strip, apart from the square
		long thin = PrinterReadiness.ThinCount(mask, nx, ny, 3.0, out List<int> largest);
		Assert.Equal(60, thin);
		Assert.Equal(60, largest.Count);
		Assert.All(largest, i => { int x = i % nx, y = i / nx; Assert.InRange(x, 55, 84); Assert.InRange(y, 10, 11); });
		// a smaller radius no longer calls the 2-pixel strip thin
		Assert.Equal(0, PrinterReadiness.ThinCount(mask, nx, ny, 0.5, out _));
	}
}
