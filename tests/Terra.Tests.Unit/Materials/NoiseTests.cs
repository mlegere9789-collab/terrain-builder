using System;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class NoiseTests
{
	[Fact]
	public void HashIsStableAcrossMachines()
	{
		// fixed values (pure integer arithmetic, so the same everywhere): if these change, every baked texture changes
		Assert.Equal(1753845952U, Noise.Mix(1U));
		Assert.Equal(2703108842U, Noise.Hash(0, 0, 0U));
		Assert.Equal(309795941U, Noise.Hash(-5, 7, 123U));
		Assert.Equal(0.00016367435455322266, Noise.Rand(3, 4, 5U), 15);
		Assert.NotEqual(Noise.Hash(1, 2, 3), Noise.Hash(2, 1, 3));
		Assert.NotEqual(Noise.Hash(1, 2, 3), Noise.Hash(1, 2, 4));
	}

	[Fact]
	public void RandIsInUnitIntervalAndRoughlyUniform()
	{
		double sum = 0.0;
		int n = 20000;
		for (int i = 0; i < n; i++)
		{
			double r = Noise.Rand(i, i * 7 + 3, 42U);
			Assert.InRange(r, 0.0, 1.0);
			Assert.True(r < 1.0);
			sum += r;
		}
		Assert.InRange(sum / n, 0.48, 0.52);
	}

	[Theory]
	[InlineData(1, 1)]
	[InlineData(4, 4)]
	[InlineData(3, 17)]
	[InlineData(64, 2)]
	public void ValueNoiseRepeatsExactlyWithItsPeriod(int px, int py)
	{
		for (int i = 0; i < 200; i++)
		{
			double u = (i * 0.0173) % 1.0;
			double v = (i * 0.0311) % 1.0;
			double a = Noise.Value(u, v, px, py, 9U);
			Assert.Equal(a, Noise.Value(u + 1.0, v, px, py, 9U), 9);
			Assert.Equal(a, Noise.Value(u, v + 1.0, px, py, 9U), 9);
			Assert.Equal(a, Noise.Value(u - 3.0, v + 2.0, px, py, 9U), 9);
			Assert.InRange(a, 0.0, 1.0);
		}
	}

	[Fact]
	public void ValueNoiseIsContinuousAcrossTheTileEdge()
	{
		for (int i = 0; i < 100; i++)
		{
			double v = i / 100.0;
			double inside = Noise.Value(1.0 - 1e-9, v, 8, 8, 5U);
			double outside = Noise.Value(0.0, v, 8, 8, 5U);
			Assert.Equal(inside, outside, 6);
		}
	}

	[Fact]
	public void FbmStaysPeriodicAndNormalised()
	{
		for (int i = 0; i < 100; i++)
		{
			double u = (i * 0.0713) % 1.0;
			double v = (i * 0.0291) % 1.0;
			double a = Noise.Fbm(u, v, 5, 6, 0.5, 3U);
			Assert.Equal(a, Noise.Fbm(u + 1.0, v - 1.0, 5, 6, 0.5, 3U), 8);
			Assert.InRange(a, 0.0, 1.0);
			double w = Noise.Wfbm(u, v, 5, 5, 0.5, 3U);
			Assert.Equal(w, Noise.Wfbm(u + 2.0, v, 5, 5, 0.5, 3U), 8);
			Assert.InRange(w, 0.0, 1.0);
		}
	}

	[Fact]
	public void CellsRepeatAndFindTheNearestPoint()
	{
		for (int i = 0; i < 200; i++)
		{
			double u = (i * 0.0517) % 1.0;
			double v = (i * 0.0833) % 1.0;
			Noise.CellHit a = Noise.Cells(u, v, 7, 5, 1.0, 11U);
			Noise.CellHit b = Noise.Cells(u + 1.0, v + 1.0, 7, 5, 1.0, 11U);
			Assert.Equal(a.D1, b.D1, 9);
			Assert.Equal(a.Id, b.Id, 9);
			Assert.True(a.D1 <= a.D2);
			Assert.True(a.D1 < 1.5);
		}
	}

	[Fact]
	public void CellsWithoutJitterAreAGrid()
	{
		Noise.CellHit h = Noise.Cells(0.5 / 4, 0.5 / 4, 4, 4, 0.0, 1U);
		Assert.Equal(0.0, h.D1, 9);
		Assert.Equal(1.0, h.D2, 9);
	}

	[Fact]
	public void NumericHelpersBehave()
	{
		Assert.Equal(0.0, Mx.Clamp(double.NaN, 0.0, 1.0));
		Assert.Equal(1.0, Mx.Clamp(5.0, 0.0, 1.0));
		Assert.Equal(2, Mx.Mod(-1, 3));
		Assert.Equal(0.25, Mx.Wrap01(1.25), 12);
		Assert.Equal(0.75, Mx.Wrap01(-0.25), 12);
		Assert.Equal(0.0, Mx.Smooth(0.0, 1.0, -1.0));
		Assert.Equal(1.0, Mx.Smooth(0.0, 1.0, 2.0));
		Assert.Equal(0.5, Mx.Smooth(0.0, 1.0, 0.5), 12);
		Assert.Equal(0.5, Mx.SrgbToLinear(Mx.LinearToSrgb(0.5)), 9);
		Assert.Equal("1.5", Mx.Inv(1.5, "0.###"));
		Assert.False(Mx.Finite(double.PositiveInfinity));
	}
}
