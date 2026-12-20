using System;
using Terra.Core;

namespace Terra.Figures;

/// <summary>
/// Height and weight by age and sex.
/// The tables are rounded medians that follow the shape of the WHO 2006/2007 growth references (0 to 19 years) and the CDC 2000 charts
/// (2 to 20 years), joined to an adult reference (median 177 cm / 163 cm at 20 years) with the usual loss of height with old age.
/// They are engineering approximations for sizing figures, not clinical data: the exact height can always be typed in, and
/// <c>PopulationScale</c> scales the whole table for populations that are on average shorter or taller than the reference.
/// </summary>
public static class Anthropometry
{
	private static readonly double[] Ages = { 0, 0.5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 20 };

	private static readonly double[] StatureMale = { 50.0, 67.5, 76.0, 87.5, 96.0, 103.3, 110.0, 116.5, 122.0, 128.0, 133.0, 138.5, 143.5, 149.5, 156.0, 163.5, 169.5, 173.5, 175.5, 176.5, 177.0 };

	private static readonly double[] StatureFemale = { 49.5, 66.0, 74.5, 86.0, 95.0, 102.0, 109.0, 115.5, 121.5, 127.5, 133.0, 138.5, 144.5, 151.0, 156.0, 159.5, 161.0, 162.0, 162.5, 162.8, 163.0 };

	private static readonly double[] CvAge = { 0, 3, 8, 11, 13, 15, 17, 18, 20 };

	private static readonly double[] CvMale = { 0.040, 0.040, 0.043, 0.050, 0.056, 0.050, 0.043, 0.040, 0.040 };

	private static readonly double[] CvFemale = { 0.040, 0.040, 0.043, 0.049, 0.046, 0.042, 0.040, 0.039, 0.039 };

	private static readonly double[] LossAge = { 40, 50, 60, 70, 80, 90, 100 };

	private static readonly double[] LossCm = { 0.0, 0.6, 1.6, 3.2, 5.2, 7.4, 9.4 };

	private static readonly double[] BmiAge = { 0, 0.5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 20, 30, 40, 50, 60, 70, 80, 90, 100 };

	private static readonly double[] BmiMale = { 13.4, 17.3, 17.0, 16.0, 15.7, 15.5, 15.4, 15.4, 15.6, 15.9, 16.3, 16.8, 17.4, 18.1, 18.8, 19.6, 20.3, 21.0, 21.6, 22.1, 23.4, 25.2, 26.2, 26.8, 26.9, 26.2, 25.2, 24.0, 23.0 };

	private static readonly double[] BmiFemale = { 13.3, 16.9, 16.6, 15.8, 15.5, 15.3, 15.2, 15.2, 15.4, 15.8, 16.3, 16.9, 17.6, 18.3, 19.0, 19.7, 20.4, 20.9, 21.1, 21.3, 22.2, 24.5, 25.8, 26.6, 27.0, 26.4, 25.2, 24.0, 22.5 };

	private static readonly double[] BmiSdAge = { 0, 5, 10, 15, 18, 25, 60, 100 };

	private static readonly double[] BmiSdLn = { 0.09, 0.10, 0.13, 0.14, 0.15, 0.16, 0.16, 0.17 };

	private static readonly double[] SitAge = { 0, 1, 2, 3, 5, 8, 12, 16, 20 };

	private static readonly double[] SitRatio = { 0.66, 0.62, 0.60, 0.585, 0.565, 0.545, 0.535, 0.525, 0.52 };

	private static readonly double[] HeadAge = { 0, 1, 2, 3, 5, 6, 9, 12, 15, 18, 100 };

	private static readonly double[] HeadRatio = { 0.25, 0.22, 0.20, 0.19, 0.17, 0.16, 0.15, 0.145, 0.138, 0.134, 0.132 };

	public const double MinAge = 0.0;

	public const double MaxAge = 100.0;

	public const double MinPercentile = 0.1;

	public const double MaxPercentile = 99.9;

	private static double Pick(double[] ages, double[] male, double[] female, double age, FigureSex sex)
	{
		double m = M.Table(ages, male, age);
		double f = M.Table(ages, female, age);
		switch (sex)
		{
		case FigureSex.Male:
			return m;
		case FigureSex.Female:
			return f;
		default:
			return 0.5 * (m + f);
		}
	}

	/// <summary>Median standing height in centimetres (length lying down below 2 years is reported the same way).</summary>
	public static double MedianStatureCm(double age, FigureSex sex)
	{
		age = M.Clamp(age, MinAge, MaxAge);
		double h = Pick(Ages, StatureMale, StatureFemale, Math.Min(age, 20), sex);
		if (age > 40)
		{
			double loss = M.Table(LossAge, LossCm, age);
			h -= loss * (sex == FigureSex.Female ? 1.15 : (sex == FigureSex.Male ? 0.95 : 1.05));
		}
		return h;
	}

	/// <summary>Standard deviation of standing height in centimetres at that age.</summary>
	public static double StatureSdCm(double age, FigureSex sex)
	{
		double cv = Pick(CvAge, CvMale, CvFemale, Math.Min(M.Clamp(age, MinAge, MaxAge), 20), sex);
		double sd = cv * MedianStatureCm(Math.Min(age, 40), sex);
		if (age > 40)
		{
			sd *= 1.0 + 0.1 * Math.Min(1.0, (age - 40) / 50.0);
		}
		return sd;
	}

	public static double StatureAtPercentileCm(double age, FigureSex sex, double percentile, double populationScale = 1.0)
	{
		double p = M.Clamp(percentile, MinPercentile, MaxPercentile) / 100.0;
		double z = Stats.InverseNormalCdf(p);
		return (MedianStatureCm(age, sex) + StatureSdCm(age, sex) * z) * populationScale;
	}

	public static double PercentileOfStature(double age, FigureSex sex, double statureCm, double populationScale = 1.0)
	{
		double z = (statureCm / populationScale - MedianStatureCm(age, sex)) / StatureSdCm(age, sex);
		return M.Clamp(Stats.NormalCdf(z) * 100.0, 0.0, 100.0);
	}

	public static double MedianBmi(double age, FigureSex sex)
	{
		return Pick(BmiAge, BmiMale, BmiFemale, M.Clamp(age, MinAge, MaxAge), sex);
	}

	public static double BmiAtPercentile(double age, FigureSex sex, double percentile)
	{
		double z = Stats.InverseNormalCdf(M.Clamp(percentile, MinPercentile, MaxPercentile) / 100.0);
		double sd = M.Table(BmiSdAge, BmiSdLn, M.Clamp(age, MinAge, MaxAge));
		return MedianBmi(age, sex) * Math.Exp(sd * z);
	}

	/// <summary>Sitting height divided by standing height (legs are short in small children).</summary>
	public static double SittingHeightRatio(double age)
	{
		return M.Table(SitAge, SitRatio, M.Clamp(age, MinAge, MaxAge));
	}

	/// <summary>Height of the head from chin to crown divided by standing height (one quarter at birth, about 1/7.5 as an adult).</summary>
	public static double HeadHeightRatio(double age)
	{
		return M.Table(HeadAge, HeadRatio, M.Clamp(age, MinAge, MaxAge));
	}

	/// <summary>0 for a toddler, 1 for a grown adult; drives limb proportions.</summary>
	public static double Maturity(double age)
	{
		return M.Smooth((age - 2.0) / 16.0);
	}

	public static BodyMeasures Measure(double age, FigureSex sex, double heightCm, double heightPercentile, double buildPercentile, double populationScale = 1.0)
	{
		age = M.Clamp(age, MinAge, MaxAge);
		populationScale = M.Clamp(populationScale, 0.8, 1.2);
		double statureCm = heightCm > 0 ? heightCm : StatureAtPercentileCm(age, sex, heightPercentile, populationScale);
		statureCm = M.Clamp(statureCm, 35.0, 250.0);
		double stature = statureCm / 100.0;
		double bmi = BmiAtPercentile(age, sex, buildPercentile);
		return new BodyMeasures(age, sex, stature, bmi * stature * stature, bmi, PercentileOfStature(age, sex, statureCm, populationScale), buildPercentile);
	}
}

/// <summary>Everything the body model needs to know about one person's size (metres, kilograms).</summary>
public sealed class BodyMeasures
{
	public double Age { get; }

	public FigureSex Sex { get; }

	public double Stature { get; }

	public double Mass { get; }

	public double Bmi { get; }

	public double HeightPercentile { get; }

	public double BuildPercentile { get; }

	/// <summary>0 = toddler proportions, 1 = adult.</summary>
	public double Maturity { get; }

	/// <summary>0 = female, 1 = male, adult shaping only (fades in with puberty).</summary>
	public double Masculinity { get; }

	public double HeadHeight { get; }

	public double SittingHeight { get; }

	/// <summary>Reference mass for a median build of the same height, age and sex.</summary>
	public double ReferenceMass { get; }

	public BodyMeasures(double age, FigureSex sex, double stature, double mass, double bmi, double heightPercentile, double buildPercentile)
	{
		Age = age;
		Sex = sex;
		Stature = stature;
		Mass = mass;
		Bmi = bmi;
		HeightPercentile = heightPercentile;
		BuildPercentile = buildPercentile;
		Maturity = Anthropometry.Maturity(age);
		double puberty = M.Smooth((age - 10.0) / 7.0);
		Masculinity = sex == FigureSex.Male ? 0.5 + 0.5 * puberty : (sex == FigureSex.Female ? 0.5 - 0.5 * puberty : 0.5);
		HeadHeight = Anthropometry.HeadHeightRatio(age) * stature;
		SittingHeight = Anthropometry.SittingHeightRatio(age) * stature;
		ReferenceMass = Anthropometry.MedianBmi(age, sex) * stature * stature;
	}

	public override string ToString()
	{
		return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.#} y, {1}, {2:0.0} cm, {3:0.0} kg (BMI {4:0.0})", Age, Sex, Stature * 100, Mass, Bmi);
	}
}
