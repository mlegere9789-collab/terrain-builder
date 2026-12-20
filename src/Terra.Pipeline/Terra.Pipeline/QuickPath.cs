using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Pipeline;

public static class QuickPath
{
	public const double MinError = 0.02;

	public const double MaxErrorBalanced = 0.5;

	public const double FastFactor = 4.0;

	public const double MaxErrorFast = 2.0;

	public const long BalancedFaceBudget = 1000000L;

	public const long FastFaceBudget = 200000L;

	public const long MaxExactFaces = 50000000L;

	public const int IndexEvery = 5;

	public static readonly double[] ContourSeries = new double[10] { 0.1, 0.2, 0.5, 1.0, 2.0, 5.0, 10.0, 20.0, 50.0, 100.0 };

	public const int MaxContourLines = 25;

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string N(double v)
	{
		return v.ToString("R", Inv);
	}

	public static double Nice125(double v)
	{
		if (!(v > 0.0))
		{
			return 0.01;
		}
		double num = Math.Pow(10.0, Math.Floor(Math.Log10(v) + 1E-12));
		double value = num;
		double num2 = double.MaxValue;
		double[] array = new double[4] { 1.0, 2.0, 5.0, 10.0 };
		foreach (double num3 in array)
		{
			double num4 = num * num3;
			double num5 = Math.Abs(Math.Log(num4 / v));
			if (num5 < num2 - 1E-12)
			{
				num2 = num5;
				value = num4;
			}
		}
		return Math.Round(value, 9);
	}

	public static double ContourIntervalFor(double relief)
	{
		double[] contourSeries = ContourSeries;
		foreach (double num in contourSeries)
		{
			if (relief / num <= 25.000000001)
			{
				return num;
			}
		}
		return ContourSeries[ContourSeries.Length - 1];
	}

	public static double BalancedError(DataFacts f)
	{
		return Nice125(Compat.Clamp(Math.Max(0.1 * f.Step, 0.001 * f.Relief), 0.02, 0.5));
	}

	public static double FastError(DataFacts f)
	{
		return Math.Min(2.0, Nice125(4.0 * BalancedError(f)));
	}

	public static double BaseDepthFor(DataFacts f)
	{
		return Math.Ceiling(Math.Max(1.0, Math.Max(0.05 * f.LongestSide, 0.2 * f.Relief)) - 1E-09);
	}

	public static IReadOnlyList<string> GoalPreset(QuickGoals single, DataFacts f)
	{
		switch (single)
		{
		case QuickGoals.TerrainSurface:
			return new string[1] { "Solid.Enabled=false" };
		case QuickGoals.SolidBlock:
			return new string[4]
			{
				"Solid.Enabled=true",
				"Solid.Base=Flat",
				"Solid.BaseDepth=" + N(BaseDepthFor(f)),
				"Solid.CleanWalls=true"
			};
		case QuickGoals.ContourLines:
			return new string[2]
			{
				"Style.ContourInterval=" + N(ContourIntervalFor(f.Relief)),
				"Style.IndexInterval=" + 5.ToString(Inv)
			};
		case QuickGoals.Photos:
			if (f.PhotoCount <= 0)
			{
				return Array.Empty<string>();
			}
			return new string[1] { "Texture.Mode=Replace" };
		default:
			throw new ArgumentException("one goal at a time", "single");
		}
	}

	public static IReadOnlyList<string> DetailPreset(DetailLevel level, DataFacts f, out DetailLevel effective)
	{
		effective = level;
		if (level == DetailLevel.Exact)
		{
			long num = 2 * f.Cells;
			if (num <= 50000000)
			{
				List<string> list = new List<string> { "Surface.Mode=ExactGrid" };
				if (num > 2000000)
				{
					list.Add("Surface.FaceBudget=" + Math.Min(50000000L, (num / 1000000 + 1) * 1000000).ToString(Inv));
				}
				return list;
			}
			effective = DetailLevel.Balanced;
		}
		if (effective != DetailLevel.Balanced)
		{
			return new string[4]
			{
				"Surface.Mode=AdaptiveTin",
				"Surface.MaxError=" + N(FastError(f)),
				"Surface.FaceBudget=" + 200000L.ToString(Inv),
				"Limits.AdaptEOnFaceBudget=true"
			};
		}
		return new string[4]
		{
			"Surface.Mode=AdaptiveTin",
			"Surface.MaxError=" + N(BalancedError(f)),
			"Surface.FaceBudget=" + 1000000L.ToString(Inv),
			"Limits.AdaptEOnFaceBudget=true"
		};
	}

	public static QuickRecommendation Recommend(DataFacts f, QuickChoices choices)
	{
		List<string> list = new List<string>();
		List<QuickNote> list2 = new List<QuickNote>();
		list.AddRange(GoalPreset((!choices.Solid) ? QuickGoals.TerrainSurface : QuickGoals.SolidBlock, f));
		double contourInterval = 0.0;
		if (choices.Contours)
		{
			list.AddRange(GoalPreset(QuickGoals.ContourLines, f));
			contourInterval = ContourIntervalFor(f.Relief);
		}
		else
		{
			list.Add("Style.ContourInterval=0");
		}
		if (choices.Photos)
		{
			list.AddRange(GoalPreset(QuickGoals.Photos, f));
			if (f.PhotoCount == 0)
			{
				list2.Add(new QuickNote("No photos have been added yet. Add them in step 1 (Data) or leave this off.", "Aucune photo n'a encore été ajoutée. Ajoutez-en à l'étape 1 (Données) ou décochez cette option."));
			}
		}
		else if (f.PhotoCount > 0)
		{
			list.Add("Texture.Mode=Off");
		}
		list.AddRange(DetailPreset(choices.Detail, f, out var effective));
		if (effective != choices.Detail)
		{
			list2.Add(new QuickNote("The exact grid would have more than 50 million faces, so Balanced is used.", "La grille exacte aurait plus de 50 millions de faces ; le niveau Équilibré est utilisé."));
		}
		if (choices.Contours && f.Relief < 2.5)
		{
			list2.Add(new QuickNote("This area is almost flat, so there are only a few contour lines.", "Cette zone est presque plate : il n'y aura que peu de courbes de niveau."));
		}
		double maxError = effective switch
		{
			DetailLevel.Fast => FastError(f), 
			DetailLevel.Balanced => BalancedError(f), 
			_ => 0.0, 
		};
		return new QuickRecommendation(effective, list, list2, maxError, contourInterval, choices.Solid ? BaseDepthFor(f) : 0.0);
	}

	public static Job JobFor(DataFacts f, QuickChoices choices, Job? job = null)
	{
		return Recommend(f, choices).ApplyTo(job);
	}

	public static int PhotoCount(Job job)
	{
		return job.Images.Count;
	}

	public static QuickRecommendation Recommend(IElevationSource src, Aoi aoi, QuickChoices choices, int photoCount, out DataFacts facts)
	{
		facts = DataFacts.Measure(src, aoi, photoCount);
		return Recommend(facts, choices);
	}

	public static BuildEstimate Estimate(IElevationSource src, Aoi aoi, Job job)
	{
		return Estimates.Quick(src, aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
	}

	public static string EstimateSentence(BuildEstimate e, bool french = false)
	{
		return EstimateSentence(e.TotalFaces, e.Seconds, e.PeakMemoryBytes, french);
	}

	public static string EstimateSentence(long faces, double seconds, long memoryBytes, bool french = false)
	{
		string value = Group(Round2(faces), french);
		string value2 = Duration(seconds, french);
		string value3 = Memory((double)memoryBytes / 1048576.0, french);
		if (french)
		{
			return $"Environ {value} {((faces == 1) ? "face" : "faces")}, {value2}, environ {value3}.";
		}
		return $"About {value} {((faces == 1) ? "face" : "faces")}, {value2}, about {value3}.";
	}

	public static string FacesText(long faces, bool french)
	{
		return Group(Round2(faces), french);
	}

	public static string DurationText(double seconds, bool french)
	{
		return Duration(seconds, french);
	}

	public static string MemoryText(long bytes, bool french)
	{
		return Memory((double)bytes / 1048576.0, french);
	}

	private static long Round2(long v)
	{
		if (v < 100)
		{
			return v;
		}
		double num = Math.Pow(10.0, Math.Floor(Math.Log10(v)) - 1.0);
		return (long)(Math.Round((double)v / num, MidpointRounding.AwayFromZero) * num);
	}

	private static string Group(long v, bool french)
	{
		if (!french)
		{
			return v.ToString("#,0", Inv);
		}
		return v.ToString("#,0", Inv).Replace(",", "\u00a0");
	}

	private static string Duration(double s, bool fr)
	{
		if (!(s >= 0.0))
		{
			s = 0.0;
		}
		if (s < 1.0)
		{
			if (!fr)
			{
				return "under a second";
			}
			return "moins d'une seconde";
		}
		if (s < 90.0)
		{
			long num = (long)Math.Round(s, MidpointRounding.AwayFromZero);
			if (fr)
			{
				return $"environ {num} {((num == 1) ? "seconde" : "secondes")}";
			}
			return $"about {num} {((num == 1) ? "second" : "seconds")}";
		}
		if (s < 5400.0)
		{
			long value = (long)Math.Round(s / 60.0, MidpointRounding.AwayFromZero);
			if (fr)
			{
				return $"environ {value} minutes";
			}
			return $"about {value} minutes";
		}
		double num2 = Math.Round(s / 3600.0, 1, MidpointRounding.AwayFromZero);
		string text = num2.ToString((num2 == Math.Floor(num2)) ? "0" : "0.0", Inv);
		if (fr)
		{
			text = text.Replace('.', ',');
		}
		if (!fr)
		{
			return "about " + text + " " + ((num2 <= 1.0) ? "hour" : "hours");
		}
		return "environ " + text + " " + ((num2 <= 1.0) ? "heure" : "heures");
	}

	private static string Memory(double mb, bool fr)
	{
		if (mb >= 1000.0)
		{
			double num = Math.Round(mb / 1024.0, 1, MidpointRounding.AwayFromZero);
			string text = num.ToString((num == Math.Floor(num)) ? "0" : "0.0", Inv);
			if (!fr)
			{
				return text + " GB";
			}
			return text.Replace('.', ',') + " Go";
		}
		return Round2((long)Math.Round(Math.Max(1.0, mb), MidpointRounding.AwayFromZero)) + (fr ? " Mo" : " MB");
	}
}
