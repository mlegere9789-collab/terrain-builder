using System;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.Style;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of the colour ramps, the colour spaces they use and the colour-vision check of a ramp.</summary>
public class ColorRampTests
{
	private static RampStop S(double z, byte r, byte g, byte b) => new RampStop(z, new Rgb(r, g, b));

	[Fact]
	public void Ramp_InterpolatesLinearlyBetweenStops_AndClampsOutsideThem()
	{
		ColorRamp ramp = new ColorRamp("two", new[] { S(100, 0, 0, 0), S(200, 200, 100, 50) });
		Assert.Equal(new Rgb(0, 0, 0), ramp.At(100));
		Assert.Equal(new Rgb(200, 100, 50), ramp.At(200));
		Assert.Equal(new Rgb(100, 50, 25), ramp.At(150));
		Assert.Equal(new Rgb(50, 25, 12), ramp.At(125));   // 12.5 rounds to the even 12 (Math.Round, banker's rounding)
		Assert.Equal(new Rgb(0, 0, 0), ramp.At(-5000));
		Assert.Equal(new Rgb(200, 100, 50), ramp.At(5000));
	}

	[Fact]
	public void Ramp_SortsItsStops_AndNeedsAtLeastTwo()
	{
		ColorRamp ramp = new ColorRamp("unsorted", new[] { S(10, 255, 0, 0), S(0, 0, 0, 255), S(5, 0, 255, 0) });
		Assert.Equal(new[] { 0.0, 5.0, 10.0 }, ramp.Stops.Select(s => s.Elevation).ToArray());
		Assert.Equal(new Rgb(0, 255, 0), ramp.At(5));
		Assert.Throws<ArgumentException>(() => new ColorRamp("one", new[] { S(0, 1, 2, 3) }));
	}

	[Fact]
	public void Ramp_Banded_GivesEveryHeightInABandTheColourOfTheBandMiddle()
	{
		ColorRamp ramp = new ColorRamp("g", new[] { S(0, 0, 0, 0), S(100, 200, 200, 200) });
		// bands of 25 m from 0: [0,25) is coloured as 12.5 -> 25, [25,50) as 37.5 -> 75, ...
		Assert.Equal(ramp.At(12.5), ramp.Banded(0, 25, 0));
		Assert.Equal(ramp.At(12.5), ramp.Banded(24.99, 25, 0));
		Assert.Equal(ramp.At(37.5), ramp.Banded(25, 25, 0));
		Assert.Equal(ramp.At(87.5), ramp.Banded(99, 25, 0));
		Assert.Equal(ramp.At(33.3), ramp.Banded(33.3, 0, 0));   // no band width: the plain ramp
		Assert.Equal(ramp.At(10), ramp.Banded(10, -4, 0));
	}

	[Fact]
	public void Ramp_Hex_ParsesWithAndWithoutTheHash_AndWritesUppercase()
	{
		Assert.Equal(new Rgb(255, 128, 0), ColorRamp.ParseHex("#FF8000"));
		Assert.Equal(new Rgb(1, 2, 254), ColorRamp.ParseHex("0102fe"));
		Assert.Equal("#FF8000", new Rgb(255, 128, 0).Hex);
		Assert.Equal("#00010A", new Rgb(0, 1, 10).Hex);
		ColorRamp custom = ColorRamp.Custom("mine", new[] { (0.0, "#000000"), (10.0, "#FFFFFF") });
		Assert.Equal(new Rgb(128, 128, 128), custom.At(5));   // 127.5 rounds up (Math.Round to even gives 128)
		Assert.Equal(unchecked((int)0xFF102030), new Rgb(0x10, 0x20, 0x30).ToArgb());
	}

	[Theory]
	[InlineData("terrain", 51, 51, 153, 255, 255, 255)]
	[InlineData("reference", 51, 51, 153, 255, 255, 255)]
	[InlineData("classic-atlas", 60, 120, 60, 250, 250, 250)]
	[InlineData("gray", 30, 30, 30, 235, 235, 235)]
	[InlineData("high-contrast", 0, 0, 160, 200, 0, 0)]
	[InlineData("colorblind-safe", 68, 1, 84, 253, 231, 37)]
	[InlineData("anything else", 120, 170, 200, 235, 230, 225)]
	public void Presets_SpanTheHeightRangeExactly_FromTheirFirstToTheirLastColour(string name, int r0, int g0, int b0, int r1, int g1, int b1)
	{
		ColorRamp ramp = ColorRamp.Preset(name, 120.0, 920.0);
		Assert.Equal(new Rgb((byte)r0, (byte)g0, (byte)b0), ramp.At(120.0));
		Assert.Equal(new Rgb((byte)r1, (byte)g1, (byte)b1), ramp.At(920.0));
		Assert.Equal(120.0, ramp.Stops.First().Elevation, 9);
		Assert.Equal(920.0, ramp.Stops.Last().Elevation, 9);
	}

	[Fact]
	public void TerrainPreset_PutsItsStopsAtTheDocumentedFractionsOfTheRange()
	{
		ColorRamp ramp = ColorRamp.Preset("terrain", 100, 300);   // stops at 0, .15, .25, .5, .75, 1 of the 200 m range
		Assert.Equal(new[] { 100.0, 130, 150, 200, 250, 300 }, ramp.Stops.Select(s => s.Elevation).ToArray());
		Assert.Equal(new Rgb(0, 153, 255), ramp.At(130));
		Assert.Equal(new Rgb(0, 204, 102), ramp.At(150));
		Assert.Equal(new Rgb(255, 255, 153), ramp.At(200));
		Assert.Equal("terrain", ramp.Name);
		ColorRamp flat = ColorRamp.Preset("gray", 50, 50);   // no relief: a range of one metre, not a division by zero
		Assert.Equal(51.0, flat.Stops.Last().Elevation, 9);
	}

	// ---- colour spaces: published reference values -----------------------------------------------------------------------------------------

	[Fact]
	public void SrgbToLab_MatchesThePublishedD65Values_OfTheCornersOfTheCube()
	{
		void Check(Rgb c, double L, double a, double b)
		{
			ColorSpaces.Lab lab = ColorSpaces.ToLab(c);
			Assert.InRange(Math.Abs(lab.L - L), 0, 0.05);
			Assert.InRange(Math.Abs(lab.A - a), 0, 0.05);
			Assert.InRange(Math.Abs(lab.B - b), 0, 0.05);
		}
		Check(new Rgb(255, 255, 255), 100.0, 0.0, 0.0);
		Check(new Rgb(0, 0, 0), 0.0, 0.0, 0.0);
		Check(new Rgb(255, 0, 0), 53.2408, 80.0925, 67.2032);
		Check(new Rgb(0, 255, 0), 87.7347, -86.1827, 83.1793);
		Check(new Rgb(0, 0, 255), 32.2970, 79.1875, -107.8602);
		// a mid grey, from the CIE formulas written out here: Y = ((119/255 + 0.055) / 1.055)^2.4, L* = 116 Y^(1/3) - 16
		double y = Math.Pow((119.0 / 255.0 + 0.055) / 1.055, 2.4);
		Check(new Rgb(119, 119, 119), 116 * Math.Pow(y, 1.0 / 3.0) - 16, 0.0, 0.0);
	}

	[Fact]
	public void SrgbTransfer_IsTheStandardCurve_AndRoundTripsEveryByte()
	{
		Assert.Equal(0.0, ColorSpaces.SrgbToLinear(0), 12);
		Assert.Equal(1.0, ColorSpaces.SrgbToLinear(255), 12);
		Assert.Equal(10.0 / 255.0 / 12.92, ColorSpaces.SrgbToLinear(10), 12);   // the linear toe: v / 12.92 below 0.04045
		Assert.Equal(Math.Pow((128.0 / 255.0 + 0.055) / 1.055, 2.4), ColorSpaces.SrgbToLinear(128), 12);
		for (int v = 0; v < 256; v++)
		{
			Assert.Equal((byte)v, ColorSpaces.ToByte(ColorSpaces.LinearToSrgb(ColorSpaces.SrgbToLinear(v))));
		}
	}

	[Fact]
	public void LabAndOklab_RoundTripEveryCornerAndSomeMidtones_WithinOneStep()
	{
		foreach (Rgb c in new[] { new Rgb(0, 0, 0), new Rgb(255, 255, 255), new Rgb(255, 0, 0), new Rgb(0, 255, 0), new Rgb(0, 0, 255), new Rgb(12, 200, 99), new Rgb(180, 90, 30), new Rgb(70, 70, 70) })
		{
			Rgb a = ColorSpaces.FromLab(ColorSpaces.ToLab(c));
			Rgb b = ColorSpaces.FromOklab(ColorSpaces.ToOklab(c));
			Assert.True(Math.Abs(a.R - c.R) <= 1 && Math.Abs(a.G - c.G) <= 1 && Math.Abs(a.B - c.B) <= 1, "Lab " + c.Hex + " -> " + a.Hex);
			Assert.True(Math.Abs(b.R - c.R) <= 1 && Math.Abs(b.G - c.G) <= 1 && Math.Abs(b.B - c.B) <= 1, "Oklab " + c.Hex + " -> " + b.Hex);
		}
		ColorSpaces.Lab white = ColorSpaces.ToOklab(new Rgb(255, 255, 255));
		Assert.InRange(Math.Abs(white.L - 1.0), 0, 1e-3);
		Assert.InRange(Math.Abs(white.A), 0, 1e-3);
		ColorSpaces.Lab red = ColorSpaces.ToOklab(new Rgb(255, 0, 0));   // Ottosson: (0.62796, 0.22486, 0.12585)
		Assert.InRange(Math.Abs(red.L - 0.62796), 0, 1e-3);
		Assert.InRange(Math.Abs(red.A - 0.22486), 0, 1e-3);
		Assert.InRange(Math.Abs(red.B - 0.12585), 0, 1e-3);
	}

	[Theory]
	[InlineData(50.0, 2.6772, -79.7751, 50.0, 0.0, -82.7485, 2.0425)]   // Sharma, Wu, Dalal (2005), pair 1
	[InlineData(50.0, 2.5, 0.0, 73.0, 25.0, -18.0, 27.1492)]            // pair 17
	[InlineData(50.0, 2.5, 0.0, 61.0, -5.0, 29.0, 22.8977)]             // pair 18
	[InlineData(50.0, 2.5, 0.0, 56.0, -27.0, -3.0, 31.9030)]            // pair 19
	[InlineData(50.0, 2.5, 0.0, 58.0, 24.0, 15.0, 19.4535)]             // pair 20
	[InlineData(50.0, 2.5, 0.0, 50.0, 3.1736, 0.5854, 1.0000)]          // pair 21
	[InlineData(50.0, 2.5, 0.0, 50.0, 3.2972, 0.0, 1.0000)]             // pair 22
	public void DeltaE2000_MatchesTheSharmaReferenceTable(double l1, double a1, double b1, double l2, double a2, double b2, double expected)
	{
		double d = ColorSpaces.DeltaE2000(new ColorSpaces.Lab(l1, a1, b1), new ColorSpaces.Lab(l2, a2, b2));
		Assert.InRange(Math.Abs(d - expected), 0, 5e-4);
		double back = ColorSpaces.DeltaE2000(new ColorSpaces.Lab(l2, a2, b2), new ColorSpaces.Lab(l1, a1, b1));
		Assert.InRange(Math.Abs(d - back), 0, 1e-9);   // symmetric
	}

	[Fact]
	public void DeltaE2000_OfAColourWithItself_IsZero_AndBlackToWhiteIsOneHundred()
	{
		Assert.Equal(0.0, ColorSpaces.DeltaE2000(new Rgb(10, 100, 200), new Rgb(10, 100, 200)), 12);
		Assert.InRange(ColorSpaces.DeltaE2000(new Rgb(0, 0, 0), new Rgb(255, 255, 255)), 99.0, 101.0);
		Assert.InRange(ColorSpaces.Lightness(new Rgb(255, 255, 255)), 99.9, 100.1);
	}

	// ---- colour vision simulation -----------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(Deficiency.Protanopia)]
	[InlineData(Deficiency.Deuteranopia)]
	[InlineData(Deficiency.Tritanopia)]
	public void ColourVisionMatrices_KeepNeutralGreysNeutral_BecauseEveryRowSumsToOne(Deficiency d)
	{
		foreach (CvdModel model in new[] { CvdModel.Machado2009, CvdModel.Vienot1999 })
		{
			double[,] m = ColorVisionSim.Matrix(d, model);
			Assert.NotNull(m);
			for (int r = 0; r < 3; r++) Assert.Equal(1.0, m[r, 0] + m[r, 1] + m[r, 2], 3);
			foreach (byte g in new byte[] { 0, 40, 128, 200, 255 })
			{
				Rgb s = ColorVisionSim.Simulate(new Rgb(g, g, g), d, 1.0, model);
				Assert.True(Math.Abs(s.R - g) <= 1 && Math.Abs(s.G - g) <= 1 && Math.Abs(s.B - g) <= 1, d + " " + model + " grey " + g + " -> " + s.Hex);
			}
		}
	}

	[Fact]
	public void ColourVision_AchromatopsiaGivesGreys_NoneChangesNothing_AndZeroSeverityChangesNothing()
	{
		Rgb c = new Rgb(200, 60, 30);
		Rgb a = ColorVisionSim.Simulate(c, Deficiency.Achromatopsia);
		Assert.True(a.R == a.G && a.G == a.B, "achromatopsia is grey: " + a.Hex);
		Assert.Equal(c, ColorVisionSim.Simulate(c, Deficiency.None));
		Assert.Equal(c, ColorVisionSim.Simulate(c, Deficiency.Protanopia, 0.0));
		Rgb p = ColorVisionSim.Simulate(c, Deficiency.Protanopia, 1.0);
		Assert.NotEqual(c, p);
		Assert.True(ColorVisionSim.TryParse("deuteranopia", out Deficiency parsed));
		Assert.Equal(Deficiency.Deuteranopia, parsed);
		Assert.False(ColorVisionSim.TryParse("not a condition", out _));
	}

	// ---- ramp accessibility -----------------------------------------------------------------------------------------------------------------

	[Fact]
	public void RampCheck_OfAGreyRamp_UsesTheClassMiddlesAndPassesInEveryCondition()
	{
		ColorRamp ramp = new ColorRamp("greys", new[] { S(0, 20, 20, 20), S(100, 240, 240, 240) });
		RampAccessibilityReport r = RampAccessibility.Check(ramp, classes: 10);
		Assert.Equal(10, r.Classes);
		Assert.Equal(new[] { 5.0, 15, 25, 35, 45, 55, 65, 75, 85, 95 }, r.Elevations);   // the middle of each of 10 equal classes
		Assert.Equal(1 + ColorVisionSim.All.Count(), r.Results.Count);
		Assert.Equal("normal", r.Results[0].Condition);
		Assert.True(r.Passed);
		Assert.All(r.Results, c => { Assert.Equal("PASS", c.Verdict); Assert.True(c.LightnessMonotone); });
		// neutral greys keep their lightness in every dichromat view, so their minimum step is the same as for normal vision
		double normal = r.Results[0].MinDeltaE;
		foreach (RampConditionResult c in r.Results.Where(x => x.Condition != "normal" && !x.Condition.StartsWith("a", StringComparison.OrdinalIgnoreCase) && !x.Condition.StartsWith("g", StringComparison.OrdinalIgnoreCase)))
		{
			Assert.InRange(Math.Abs(c.MinDeltaE - normal), 0, 0.5);
		}
		Assert.Equal(r.Results.Min(x => x.MinDeltaE), r.Score, 12);
	}

	[Fact]
	public void RampCheck_AMinimumStepGradesPassWarnFail_AtTheThresholds()
	{
		ColorRamp wide = new ColorRamp("wide", new[] { S(0, 0, 0, 0), S(100, 255, 255, 255) });
		ColorRamp narrow = new ColorRamp("narrow", new[] { S(0, 60, 60, 60), S(100, 140, 140, 140) });
		ColorRamp tiny = new ColorRamp("tiny", new[] { S(0, 100, 100, 100), S(100, 106, 106, 106) });
		Assert.Equal("PASS", RampAccessibility.Check(wide, 10).Results[0].Verdict);
		RampConditionResult n = RampAccessibility.Check(narrow, 10).Results[0];
		Assert.InRange(n.MinDeltaE, 2.3, 5.0);
		Assert.Equal("WARN", n.Verdict);
		Assert.True(RampAccessibility.Check(narrow, 10).Passed, "a warning is not a failure");
		RampAccessibilityReport t = RampAccessibility.Check(tiny, 10);
		Assert.Equal("FAIL", t.Results[0].Verdict);
		Assert.False(t.Passed);
		// the same ramp judged against stricter thresholds
		Assert.Equal("WARN", RampAccessibility.Check(wide, 10, passDeltaE: 50.0, warnDeltaE: 2.3).Results[0].Verdict);
		Assert.Equal("FAIL", RampAccessibility.Check(wide, 10, passDeltaE: 50.0, warnDeltaE: 40.0).Results[0].Verdict);
	}

	[Fact]
	public void RampCheck_AConstantRamp_HasZeroStepAndFails_AndALightnessReversalIsReported()
	{
		ColorRamp constant = new ColorRamp("flat", new[] { S(0, 90, 90, 90), S(10, 90, 90, 90) });
		RampAccessibilityReport r = RampAccessibility.Check(constant, 6);
		Assert.Equal(0.0, r.Results[0].MinDeltaE, 9);
		Assert.Equal("FAIL", r.Results[0].Verdict);
		Assert.False(r.Passed);
		// dark - light - dark: lightness is not monotone
		ColorRamp humped = new ColorRamp("hump", new[] { S(0, 0, 0, 0), S(50, 255, 255, 255), S(100, 0, 0, 0) });
		Assert.False(RampAccessibility.Check(humped, 10).Results[0].LightnessMonotone);
		Assert.Throws<ArgumentOutOfRangeException>(() => RampAccessibility.Check(constant, 1));
	}

	[Fact]
	public void RampCheck_Reports_AreReadable_Text_Json_AndSvg()
	{
		ColorRamp ramp = ColorRamp.Preset("colorblind-safe", 0, 100);
		RampAccessibilityReport r = RampAccessibility.Check(ramp, 8);
		string text = r.ToText();
		Assert.Contains("Ramp 'colorblind-safe', 8 classes", text);
		Assert.Contains("Score (worst condition):", text);
		using JsonDocument json = JsonDocument.Parse(r.ToJson());
		Assert.Equal("colorblind-safe", json.RootElement.GetProperty("ramp").GetString() ?? json.RootElement.GetProperty("name").GetString());
		string svg = r.ToSvg();
		Assert.StartsWith("<svg", svg.TrimStart());
		Assert.Contains("</svg>", svg);
	}

	// ---- ramp definitions ---------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void RampDefinition_RoundTripsThroughJson_AndBuildsTheSameColours()
	{
		RampDefinition def = new RampDefinition("Two tones", RampPositionMode.Absolute, RampInterpolation.Rgb, new[] { new RampStopDef(0, "#000000"), new RampStopDef(100, "#FF8040") });
		RampDefinition again = RampDefinition.FromJson(def.ToJson());
		Assert.Equal(def.Name, again.Name);
		Assert.Equal(def.Stops, again.Stops);
		Assert.Equal(def.Interpolation, again.Interpolation);
		PerceptualRamp ramp = again.ToRamp();
		Assert.Equal(new Rgb(0, 0, 0), ramp.At(0));
		Assert.Equal(new Rgb(255, 128, 64), ramp.At(100));
		Assert.Equal(new Rgb(128, 64, 32), ramp.At(50));
	}

	[Fact]
	public void RampDefinition_RelativeStopsFollowTheHeightRange_AndEditsDoNotChangeTheOriginal()
	{
		RampDefinition rel = new RampDefinition("Rel", RampPositionMode.Relative, RampInterpolation.Rgb, new[] { new RampStopDef(0, "#000000"), new RampStopDef(1, "#FFFFFF") });
		PerceptualRamp ramp = rel.ToRamp(200, 400);
		Assert.Equal(new Rgb(0, 0, 0), ramp.At(200));
		Assert.Equal(new Rgb(255, 255, 255), ramp.At(400));
		Assert.Equal(new Rgb(128, 128, 128), ramp.At(300));
		RampDefinition more = rel.WithStop(0.5, "#FF0000");
		Assert.Equal(2, rel.Stops.Count);
		Assert.Equal(3, more.Stops.Count);
		Assert.Equal(new Rgb(255, 0, 0), more.ToRamp(200, 400).At(300));
		RampDefinition rev = rel.Reverse();
		Assert.Equal(new Rgb(255, 255, 255), rev.ToRamp(0, 1).At(0));
		RampDefinition abs = rel.Resolve(10, 20);
		Assert.Equal(RampPositionMode.Absolute, abs.Mode);
		Assert.Equal(new[] { 10.0, 20.0 }, abs.Stops.Select(s => s.At).ToArray());
	}

	[Fact]
	public void RampDefinition_RefusesWhatCannotBeARamp()
	{
		Assert.False(new RampDefinition("one", RampPositionMode.Absolute, RampInterpolation.Rgb, new[] { new RampStopDef(0, "#000000") }).Validate().IsValid);
		Assert.False(new RampDefinition("bad colour", RampPositionMode.Absolute, RampInterpolation.Rgb, new[] { new RampStopDef(0, "#000000"), new RampStopDef(1, "not a colour") }).Validate().IsValid);
		Assert.Equal("E701", Assert.Throws<TerraException>(() => RampDefinition.FromJson("{ not json")).Msg.Code);
		Assert.Equal("E701", Assert.Throws<TerraException>(() => RampDefinition.FromJson(new string(' ', 70000))).Msg.Code);
		Assert.True(RampDefinition.TryParseColor("#a1B2c3", out Rgb c));
		Assert.Equal(new Rgb(0xA1, 0xB2, 0xC3), c);
		Assert.False(RampDefinition.TryParseColor("#12345", out _));
		Assert.False(RampDefinition.TryParseColor(null, out _));
	}

	[Fact]
	public void RampLibrary_NamesAreAllResolvable_AndALegendSamplesTheRamp()
	{
		foreach (string name in RampLibrary.Names)
		{
			RampDefinition d = RampLibrary.Get(name);
			Assert.True(d.Validate().IsValid, name);
			Assert.NotNull(d.ToRamp(0, 100));
		}
		Assert.Equal(RampLibrary.Names.Length, RampLibrary.All().Count());
		ColorRamp ramp = new ColorRamp("g", new[] { S(0, 0, 0, 0), S(100, 200, 200, 200) });
		var legend = RampTools.Legend(ramp, 5, 0);
		Assert.Equal(5, legend.Count);
		Assert.Equal(0.0, legend.First().Elevation, 9);
		Assert.Equal(100.0, legend.Last().Elevation, 9);
		Assert.Equal("0", legend.First().Label);
		Assert.Equal("100", legend.Last().Label);
		Assert.Equal(new Rgb(100, 100, 100), legend[2].Color);
		Rgb[] sample = RampTools.Sample(ramp, 3);
		Assert.Equal(new Rgb(0, 0, 0), sample[0]);
		Assert.Equal(new Rgb(200, 200, 200), sample[2]);
		var (elev, dist) = RampTools.InverseLookup(ramp, new Rgb(100, 100, 100));
		Assert.InRange(elev, 49.0, 51.0);   // the 8-bit colour is the same over a quarter of a metre of this ramp, so the best height is not unique
		Assert.Equal(new Rgb(100, 100, 100), ramp.At(elev));
		Assert.True(dist < 1e-3);
	}
}
