using System;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class LightModelTests
{
	[Fact]
	public void AirMassMatchesKastenYoungAnchors()
	{
		Assert.Equal(1.0, LightModel.AirMass(90.0), 3);
		Assert.Equal(1.994, LightModel.AirMass(30.0), 3); // 1 / (sin 30 + 0.50572 (36.08)^-1.6364)
		Assert.Equal(38.0, LightModel.AirMass(0.0), 0); // Kasten-Young: 38.1 at the horizon
		Assert.True(LightModel.AirMass(10.0) > LightModel.AirMass(20.0));
		Assert.Equal(LightModel.AirMass(0.0), LightModel.AirMass(-5.0), 9);
	}

	[Fact]
	public void DirectIntensityIsOneAtTheZenithZeroBelowTheHorizonAndMonotonic()
	{
		Assert.Equal(1.0, LightModel.DirectIntensity(90.0), 9);
		Assert.Equal(0.0, LightModel.DirectIntensity(-1.0), 9);
		Assert.Equal(0.0, LightModel.DirectIntensity(-30.0), 9);
		double prev = 0.0;
		for (double e = -0.5; e <= 90.0; e += 0.5)
		{
			double v = LightModel.DirectIntensity(e);
			Assert.InRange(v, prev - 1e-12, 1.0);
			prev = v;
		}
		Assert.InRange(LightModel.DirectIntensity(5.0), 0.1, 0.4);
		Assert.InRange(LightModel.DirectIntensity(45.0), 0.7, 0.95);
		Assert.InRange(LightModel.DirectNormalIrradiance(90.0), 900.0, 1000.0);
		Assert.True(LightModel.DirectNormalIrradiance(90.0, 0.983) > LightModel.DirectNormalIrradiance(90.0, 1.017));
		Assert.Equal(0.0, LightModel.DirectNormalIrradiance(-10.0), 9);
	}

	[Fact]
	public void ColourTemperatureCurveIsWarmLowAndBlueBelowTheHorizon()
	{
		Assert.InRange(LightModel.ColorTemperatureK(0.0), 1900, 2500);
		Assert.InRange(LightModel.ColorTemperatureK(5.0), 3000, 4000);
		Assert.InRange(LightModel.ColorTemperatureK(30.0), 5300, 5700);
		Assert.InRange(LightModel.ColorTemperatureK(80.0), 5600, 5800);
		Assert.InRange(LightModel.ColorTemperatureK(-6.0), 9500, 12500);
		double prev = 0;
		for (double e = 0; e <= 90; e += 1)
		{
			double k = LightModel.ColorTemperatureK(e);
			Assert.True(k >= prev - 1e-9, "non-decreasing above the horizon");
			prev = k;
		}
		Assert.True(LightModel.ColorTemperatureK(-4) > LightModel.ColorTemperatureK(0.5) * 2);
	}

	[Theory]
	[InlineData(6500.0, 255, 249, 253)] // near white (D65): within tolerance below
	public void PlanckianColourOfD65IsNearWhite(double k, int r, int g, int b)
	{
		LightModel.ColorTemperatureToSrgb(k, out byte rr, out byte gg, out byte bb);
		Assert.InRange(rr, 240, 255);
		Assert.InRange(gg, 230, 255);
		Assert.InRange(bb, 240, 255);
		Assert.NotEqual(0, r + g + b);
	}

	[Fact]
	public void PlanckianColoursFollowTheLocus()
	{
		LightModel.ColorTemperatureToLinearRgb(2000, out double r1, out double g1, out double b1);
		Assert.Equal(1.0, r1, 9);
		Assert.True(b1 < 0.1 && g1 < 0.5, "2000 K is orange");
		LightModel.ColorTemperatureToLinearRgb(12000, out double r2, out double g2, out double b2);
		Assert.Equal(1.0, b2, 9);
		Assert.True(r2 < 0.8, "12000 K is bluish");
		LightModel.ColorTemperatureToLinearRgb(5000, out double r3, out double g3, out double b3);
		Assert.InRange(b3 / r3, 0.5, 0.8);
		// clamps outside the validity range instead of failing
		LightModel.ColorTemperatureToSrgb(500, out byte rr, out _, out _);
		LightModel.ColorTemperatureToSrgb(99999, out _, out _, out byte bb);
		Assert.True(rr > 200 && bb > 200);
	}

	[Fact]
	public void KimLocusMatchesTheStandardIlluminantChromaticities()
	{
		// chromaticity x of 6504 K (D65 daylight is slightly off the locus: y differs by 0.003); illuminant A (2856 K) is on the locus
		LightModel.ColorTemperatureToLinearRgb(2856, out double r, out double g, out double b);
		double X = 0.4124564 * r + 0.3575761 * g + 0.1804375 * b, Y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b, Z = 0.0193339 * r + 0.1191920 * g + 0.9503041 * b;
		Assert.Equal(0.44757, X / (X + Y + Z), 2);
		Assert.Equal(0.40745, Y / (X + Y + Z), 2);
	}

	[Fact]
	public void ExposureFallsFromBrightSunToTwilight()
	{
		Assert.Equal(15.0, LightModel.SuggestedEv100(90), 6);
		Assert.True(LightModel.SuggestedEv100(30) > LightModel.SuggestedEv100(5));
		Assert.True(LightModel.SuggestedEv100(5) > LightModel.SuggestedEv100(-4));
		Assert.True(LightModel.SuggestedEv100(-4) > LightModel.SuggestedEv100(-12));
		Assert.Equal(0.0, LightModel.SuggestedEv100(-40), 6);
		Assert.Equal(15.0, LightModel.SuggestedEv100(120), 6);
	}
}
