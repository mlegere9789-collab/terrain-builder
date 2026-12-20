using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>How big a plant is when it goes in the ground.</summary>
public enum StockSize
{
	/// <summary>Seed or bare rootlet: the plant starts at the beginning of its growth.</summary>
	Seed,
	/// <summary>A small plug or seedling.</summary>
	Plug,
	/// <summary>A pot plant (the usual garden-centre size).</summary>
	Pot,
	/// <summary>A large, established specimen.</summary>
	Large
}

public enum GrowthStage
{
	Young,
	Growing,
	Mature,
	Old
}

/// <summary>The growth model: a Chapman-Richards curve calibrated so that a plant reaches 90 percent of its typical height at the maturity age of its form and growth rate. For Terra.Flora trees the Flora curve is used so both modules agree.</summary>
public static class PlantGrowth
{
	private const double P = 1.6;

	/// <summary>Years to reach about 90 percent of the typical adult height.</summary>
	public static double MatureYears(PlantSpecies s)
	{
		if (s.FloraId.Length > 0)
		{
			TreeSpecies tree = SpeciesLibrary.Find(s.FloraId);
			if (tree != null)
			{
				return tree.MatureAge;
			}
		}
		double[] v;
		switch (s.Form)
		{
			case PlantForm.Tree:
				v = new double[] { 60, 35, 18 };
				break;
			case PlantForm.Conifer:
				v = new double[] { 50, 30, 18 };
				break;
			case PlantForm.Palm:
				v = new double[] { 40, 25, 15 };
				break;
			case PlantForm.Shrub:
				v = new double[] { 15, 8, 4 };
				break;
			case PlantForm.Climber:
				v = new double[] { 10, 6, 3 };
				break;
			case PlantForm.Perennial:
				v = new double[] { 5, 3, 2 };
				break;
			case PlantForm.Annual:
			case PlantForm.Biennial:
				v = new double[] { 0.6, 0.4, 0.3 };
				break;
			case PlantForm.Bulb:
				v = new double[] { 4, 3, 2 };
				break;
			case PlantForm.Grass:
				v = new double[] { 4, 3, 2 };
				break;
			case PlantForm.Fern:
				v = new double[] { 6, 4, 3 };
				break;
			case PlantForm.Succulent:
				v = new double[] { 15, 8, 4 };
				break;
			case PlantForm.Groundcover:
				v = new double[] { 4, 2, 1 };
				break;
			case PlantForm.Bamboo:
				v = new double[] { 8, 5, 3 };
				break;
			default:
				v = new double[] { 3, 2, 1 };
				break;
		}
		double years = v[(int)s.Growth];
		// the tallest classes take longer
		if (s.HeightClass >= 7 && s.IsTreeLike)
		{
			years *= 1.0 + 0.15 * (s.HeightClass - 6);
		}
		return Math.Round(years, 2);
	}

	private static double K(double matureYears)
	{
		double target = Math.Pow(0.9 / 1.1, 1.0 / P);
		return -Math.Log(1.0 - target) / matureYears;
	}

	/// <summary>Height in metres after a number of years in the ground, from a plant of age zero. Vigour 1 is a plant in good conditions; a poorly suited site lowers it (0.5 to 1).</summary>
	public static double HeightAtAge(PlantSpecies s, double ageYears, double vigour = 1.0)
	{
		if (ageYears <= 0)
		{
			return 0.0;
		}
		double typical = PlantTraits.HeightTypical(s);
		double v = FM.Clamp(vigour, 0.3, 1.0);
		if (s.FloraId.Length > 0)
		{
			TreeSpecies t = SpeciesLibrary.Find(s.FloraId);
			if (t != null)
			{
				return Math.Round(TreeGrowth.HeightAtAge(t, ageYears * v), 3);
			}
		}
		double asym = 1.1 * typical;
		return Math.Round(asym * Math.Pow(1.0 - Math.Exp(-K(MatureYears(s)) * ageYears * v), P), 3);
	}

	/// <summary>Spread (diameter) in metres after a number of years: it follows the height curve towards the adult spread.</summary>
	public static double SpreadAtAge(PlantSpecies s, double ageYears, double vigour = 1.0)
	{
		double typical = PlantTraits.HeightTypical(s);
		double frac = FM.Clamp01(HeightAtAge(s, ageYears, vigour) / (1.1 * typical));
		return Math.Round(PlantTraits.SpreadTypical(s) * Math.Pow(frac, 0.9) * 1.1, 3);
	}

	/// <summary>Years needed to reach a height; +infinity when the height is above what the plant reaches.</summary>
	public static double AgeForHeight(PlantSpecies s, double height, double vigour = 1.0)
	{
		if (height <= 0)
		{
			return 0;
		}
		double typical = PlantTraits.HeightTypical(s);
		double asym = 1.1 * typical;
		if (height >= asym)
		{
			return double.PositiveInfinity;
		}
		double q = Math.Pow(height / asym, 1.0 / P);
		double age = -Math.Log(1.0 - q) / K(MatureYears(s));
		if (s.FloraId.Length > 0)
		{
			TreeSpecies t = SpeciesLibrary.Find(s.FloraId);
			if (t != null)
			{
				age = TreeGrowth.AgeForHeight(t, height);
			}
		}
		return age / FM.Clamp(vigour, 0.3, 1.0);
	}

	/// <summary>The share of the adult height a plant of a stock size has when it is planted: woody plants start small, herbaceous plants are sold nearer their final size.</summary>
	public static double StockFraction(PlantSpecies s, StockSize stock)
	{
		bool woody = s.IsWoody || s.Form == PlantForm.Climber;
		switch (stock)
		{
			case StockSize.Seed:
				return woody ? 0.02 : 0.05;
			case StockSize.Plug:
				return woody ? 0.05 : 0.15;
			case StockSize.Pot:
				return woody ? 0.12 : 0.35;
			default:
				return woody ? 0.30 : 0.60;
		}
	}

	/// <summary>The age in years a plant of a given stock size already has when it is planted (the age at which the growth curve reaches the stock height).</summary>
	public static double StockAge(PlantSpecies s, StockSize stock)
	{
		double h = StockFraction(s, stock) * PlantTraits.HeightTypical(s);
		double age = AgeForHeight(s, h);
		return double.IsInfinity(age) ? MatureYears(s) : age;
	}

	/// <summary>Vigour 0.5 to 1 from how well the plant suits the site (score 0 to 100).</summary>
	public static double VigourFromScore(int score)
	{
		return Math.Round(0.5 + 0.5 * FM.Clamp01(score / 100.0), 3);
	}

	public static GrowthStage StageAt(PlantSpecies s, double ageYears)
	{
		double mature = MatureYears(s);
		if (ageYears < mature * 0.25)
		{
			return GrowthStage.Young;
		}
		if (ageYears < mature)
		{
			return GrowthStage.Growing;
		}
		double life = s.IsWoody ? mature * 4 : mature * 3;
		return ageYears < life ? GrowthStage.Mature : GrowthStage.Old;
	}

	/// <summary>Fraction of the adult size at an age (0 to about 1.1).</summary>
	public static double SizeFraction(PlantSpecies s, double ageYears, double vigour = 1.0)
	{
		return HeightAtAge(s, ageYears, vigour) / PlantTraits.HeightTypical(s);
	}

	/// <summary>Height a plant shows in the model: at planting, after some years, or fully grown (negative age). Never below a small floor so a young plant is still drawn.</summary>
	public static double DisplayHeight(PlantSpecies s, double ageYears, StockSize stock, double vigour)
	{
		double typical = PlantTraits.HeightTypical(s);
		if (ageYears < 0)
		{
			return typical;
		}
		double total = StockAge(s, stock) / FM.Clamp(vigour, 0.3, 1.0) + ageYears;
		double h = HeightAtAge(s, Math.Max(total, 0.02), vigour);
		return Math.Round(Math.Max(0.05, Math.Min(h, typical * 1.1)), 3);
	}
}
