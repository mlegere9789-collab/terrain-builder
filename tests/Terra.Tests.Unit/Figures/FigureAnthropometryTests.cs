using System;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureAnthropometryTests
{
	[Theory]
	[InlineData(0, FigureSex.Male, 50.0)]
	[InlineData(5, FigureSex.Male, 110.0)]
	[InlineData(10, FigureSex.Male, 138.5)]
	[InlineData(14, FigureSex.Male, 163.5)]
	[InlineData(20, FigureSex.Male, 177.0)]
	[InlineData(5, FigureSex.Female, 109.0)]
	[InlineData(12, FigureSex.Female, 151.0)]
	[InlineData(20, FigureSex.Female, 163.0)]
	public void MedianStatureFollowsTheReferenceTable(double age, FigureSex sex, double cm)
	{
		Assert.Equal(cm, Anthropometry.MedianStatureCm(age, sex), 6);
	}

	[Fact]
	public void NeutralIsTheAverageOfBothSexes()
	{
		foreach (double age in Kit.Ages)
		{
			double m = Anthropometry.MedianStatureCm(age, FigureSex.Male), f = Anthropometry.MedianStatureCm(age, FigureSex.Female);
			Assert.Equal(0.5 * (m + f), Anthropometry.MedianStatureCm(age, FigureSex.Neutral), 9);
		}
	}

	[Fact]
	public void ChildrenGrowMonotonicallyUntilTwenty()
	{
		foreach (FigureSex sex in new[] { FigureSex.Male, FigureSex.Female })
		{
			double last = 0;
			for (double a = 0; a <= 20; a += 0.25)
			{
				double h = Anthropometry.MedianStatureCm(a, sex);
				Assert.True(h >= last - 1e-9, "age " + a + " " + sex);
				last = h;
			}
		}
	}

	[Fact]
	public void OldAgeLosesHeightAndNeverGainsIt()
	{
		double h40 = Anthropometry.MedianStatureCm(40, FigureSex.Male);
		double h90 = Anthropometry.MedianStatureCm(90, FigureSex.Male);
		Assert.InRange(h40 - h90, 5.0, 10.0);
		double last = double.MaxValue;
		for (double a = 40; a <= 100; a += 1)
		{
			double h = Anthropometry.MedianStatureCm(a, FigureSex.Female);
			Assert.True(h <= last + 1e-9);
			last = h;
		}
	}

	[Fact]
	public void PercentileAndStatureAreInverseFunctions()
	{
		foreach (double age in Kit.Ages)
		{
			foreach (FigureSex sex in new[] { FigureSex.Female, FigureSex.Male, FigureSex.Neutral })
			{
				foreach (double p in new[] { 0.5, 3, 25, 50, 75, 97, 99.5 })
				{
					double cm = Anthropometry.StatureAtPercentileCm(age, sex, p);
					Assert.Equal(p, Anthropometry.PercentileOfStature(age, sex, cm), 5);
				}
			}
		}
	}

	[Fact]
	public void PercentilesSpreadByTheStandardDeviation()
	{
		double sd = Anthropometry.StatureSdCm(30, FigureSex.Male);
		double median = Anthropometry.MedianStatureCm(30, FigureSex.Male);
		Assert.InRange(sd, 6.0, 8.0);
		Assert.Equal(median + sd, Anthropometry.StatureAtPercentileCm(30, FigureSex.Male, 84.1344746), 3);
		Assert.Equal(median, Anthropometry.StatureAtPercentileCm(30, FigureSex.Male, 50), 9);
	}

	[Fact]
	public void PopulationScaleScalesTheWholeTable()
	{
		BodyMeasures a = Anthropometry.Measure(30, FigureSex.Female, 0, 50, 50, 1.0);
		BodyMeasures b = Anthropometry.Measure(30, FigureSex.Female, 0, 50, 50, 0.94);
		Assert.Equal(a.Stature * 0.94, b.Stature, 9);
		BodyMeasures big = Anthropometry.Measure(30, FigureSex.Female, 0, 50, 50, 1.08);
		Assert.True(big.Stature > a.Stature);
	}

	[Fact]
	public void ExplicitHeightOverridesThePercentile()
	{
		BodyMeasures m = Anthropometry.Measure(40, FigureSex.Male, 190.0, 10, 50);
		Assert.Equal(1.90, m.Stature, 9);
		Assert.True(m.HeightPercentile > 80);
	}

	[Fact]
	public void MassIsBmiTimesHeightSquared()
	{
		foreach (double age in Kit.Ages)
		{
			BodyMeasures m = Anthropometry.Measure(age, FigureSex.Female, 0, 50, 50);
			Assert.Equal(m.Bmi * m.Stature * m.Stature, m.Mass, 9);
			Assert.Equal(Anthropometry.MedianBmi(age, FigureSex.Female), m.Bmi, 9);
		}
	}

	[Fact]
	public void HeavierBuildMeansMoreMassForTheSameHeight()
	{
		double last = 0;
		foreach (double p in new[] { 3.0, 10, 25, 50, 75, 90, 97 })
		{
			BodyMeasures m = Anthropometry.Measure(35, FigureSex.Male, 175, 50, p);
			Assert.True(m.Mass > last);
			last = m.Mass;
		}
		BodyMeasures lo = Anthropometry.Measure(35, FigureSex.Male, 175, 50, 3), hi = Anthropometry.Measure(35, FigureSex.Male, 175, 50, 97);
		Assert.InRange(lo.Bmi, 16, 21);
		Assert.InRange(hi.Bmi, 30, 40);
	}

	[Fact]
	public void BmiRisesThroughAdulthoodAndFallsInOldAge()
	{
		double b25 = Anthropometry.MedianBmi(25, FigureSex.Male), b55 = Anthropometry.MedianBmi(55, FigureSex.Male), b90 = Anthropometry.MedianBmi(90, FigureSex.Male);
		Assert.True(b55 > b25);
		Assert.True(b90 < b55);
		Assert.InRange(Anthropometry.MedianBmi(5, FigureSex.Female), 14.5, 16.5);
	}

	[Fact]
	public void BodyProportionsChangeWithAge()
	{
		Assert.Equal(0.25, Anthropometry.HeadHeightRatio(0), 9);
		Assert.InRange(Anthropometry.HeadHeightRatio(30), 0.13, 0.135);
		Assert.InRange(Anthropometry.HeadHeightRatio(3), 0.18, 0.20);
		Assert.True(Anthropometry.SittingHeightRatio(2) > Anthropometry.SittingHeightRatio(20));
		Assert.InRange(Anthropometry.SittingHeightRatio(30), 0.515, 0.525);
		Assert.Equal(0, Anthropometry.Maturity(2), 9);
		Assert.Equal(1, Anthropometry.Maturity(18), 9);
	}

	[Fact]
	public void MasculinityFadesInWithPuberty()
	{
		BodyMeasures child = Anthropometry.Measure(6, FigureSex.Male, 0, 50, 50);
		BodyMeasures man = Anthropometry.Measure(30, FigureSex.Male, 0, 50, 50);
		BodyMeasures woman = Anthropometry.Measure(30, FigureSex.Female, 0, 50, 50);
		BodyMeasures neutral = Anthropometry.Measure(30, FigureSex.Neutral, 0, 50, 50);
		Assert.Equal(0.5, child.Masculinity, 6);
		Assert.Equal(1.0, man.Masculinity, 6);
		Assert.Equal(0.0, woman.Masculinity, 6);
		Assert.Equal(0.5, neutral.Masculinity, 6);
	}

	[Fact]
	public void AgesAndPercentilesAreClamped()
	{
		BodyMeasures a = Anthropometry.Measure(-5, FigureSex.Male, 0, 50, 50);
		BodyMeasures b = Anthropometry.Measure(500, FigureSex.Male, 0, 0, 100);
		Assert.Equal(0, a.Age);
		Assert.Equal(100, b.Age);
		Assert.True(b.Stature > 1.2 && b.Stature < 2.0);
	}
}
