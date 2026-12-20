using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>What a plant looks like on a date at a site.</summary>
public sealed class PlantState
{
	/// <summary>0 = no leaves (or cut back), 1 = full foliage.</summary>
	public double Density;

	public Rgb LeafColour;

	/// <summary>0 to 1 share of the plant in flower.</summary>
	public double Flower;

	public Rgb FlowerColour;

	/// <summary>0 to 1 share carrying visible fruit.</summary>
	public double Fruit;

	public LeafPhase Phase;

	/// <summary>True when the plant is resting (cut back, leafless or dormant).</summary>
	public bool Dormant;

	/// <summary>Stable text of the visible state; equal looks share one block definition.</summary>
	public string Key
	{
		get
		{
			int d = (int)Math.Round(Density * 4.0);
			int f = (int)Math.Round(Flower * 2.0);
			int fr = (int)Math.Round(Fruit * 2.0);
			return "d" + d.ToString(CultureInfo.InvariantCulture) + "f" + f.ToString(CultureInfo.InvariantCulture) + "r" + fr.ToString(CultureInfo.InvariantCulture) + "c" + LeafColour.Hex;
		}
	}
}

/// <summary>Seasons of a plant, hemisphere aware: bloom, leaf and dormancy come from the climate of the site, so a spring bloomer flowers in September to November in the southern hemisphere and in March to May in the north, and a tropical plant follows the rains.</summary>
public static class PlantSeasons
{
	/// <summary>Colours of the flower classes.</summary>
	public static Rgb FlowerRgb(string colour)
	{
		switch (colour)
		{
			case "white":
				return Rgb.FromHex("F4F1E8");
			case "yellow":
				return Rgb.FromHex("F2D030");
			case "orange":
				return Rgb.FromHex("F08A24");
			case "red":
				return Rgb.FromHex("C8283A");
			case "pink":
				return Rgb.FromHex("EE8CB0");
			case "purple":
				return Rgb.FromHex("8A55B8");
			case "blue":
				return Rgb.FromHex("5878D8");
			case "brown":
				return Rgb.FromHex("7A4E3A");
			case "green":
				return Rgb.FromHex("A8C878");
			default:
				return Rgb.FromHex("E58AB0");
		}
	}

	/// <summary>Months (1 to 12) in which the plant blooms at the site.</summary>
	public static List<int> BloomMonths(PlantSpecies s, ISiteClimate c)
	{
		HashSet<int> months = new HashSet<int>();
		foreach (string token in s.Bloom)
		{
			switch (token)
			{
				case "yr":
					for (int m = 1; m <= 12; m++)
					{
						months.Add(m);
					}
					break;
				case "wet":
					foreach (int m in LocalSeasons.WetMonths(c))
					{
						months.Add(m);
					}
					break;
				case "dry":
					foreach (int m in LocalSeasons.DryMonths(c))
					{
						months.Add(m);
					}
					break;
				case "sp":
					AddSeason(months, Season.Spring, c);
					break;
				case "su":
					AddSeason(months, Season.Summer, c);
					break;
				case "au":
					AddSeason(months, Season.Autumn, c);
					break;
				case "wi":
					AddSeason(months, Season.Winter, c);
					break;
			}
		}
		return months.OrderBy((int m) => m).ToList();
	}

	private static void AddSeason(HashSet<int> months, Season season, ISiteClimate c)
	{
		foreach (int m in LocalSeasons.MonthsOf(season, c))
		{
			months.Add(m);
		}
	}

	/// <summary>Bloom share (0 to 1) for each month, smoothed so the edges of the season ramp up and down.</summary>
	public static double[] BloomByMonth(PlantSpecies s, ISiteClimate c)
	{
		double[] r = new double[12];
		List<int> months = BloomMonths(s, c);
		foreach (int m in months)
		{
			r[m - 1] = 1.0;
		}
		if (months.Count > 0 && months.Count < 12)
		{
			double[] copy = (double[])r.Clone();
			for (int i = 0; i < 12; i++)
			{
				if (copy[i] == 0)
				{
					continue;
				}
				bool prevOff = copy[(i + 11) % 12] == 0;
				bool nextOff = copy[(i + 1) % 12] == 0;
				if (prevOff || nextOff)
				{
					r[i] = months.Count == 1 ? 0.8 : 0.7;
				}
			}
		}
		return r;
	}

	/// <summary>Bloom share on a date (smooth between month middles).</summary>
	public static double BloomOn(PlantSpecies s, ISiteClimate c, DateTime date)
	{
		double[] byMonth = BloomByMonth(s, c);
		return FM.Clamp01(Frost.Curve(byMonth, date.DayOfYear));
	}

	/// <summary>The state of the plant on a date. Trees that exist in Terra.Flora use the Flora season model so both modules agree; other plants follow the temperature and rain of the site.</summary>
	public static PlantState StateOn(PlantSpecies s, ISiteClimate c, DateTime date)
	{
		PlantState st = new PlantState();
		Rgb green = BaseGreen(s);
		double[] tmean = c.Monthly.TmeanC;
		double t = Frost.Curve(tmean, date.DayOfYear);
		double flower = BloomOn(s, c, date);
		st.FlowerColour = s.FlowerColour.Length > 0 ? FlowerRgb(s.FlowerColour) : new Rgb(0, 0, 0);
		TreeSpecies tree = s.FloraId.Length > 0 ? SpeciesLibrary.Find(s.FloraId) : null;
		if (tree != null)
		{
			LeafState ls = Seasons.StateOn(tree, date, c.Latitude, c.Monthly);
			st.Density = ls.Density;
			st.LeafColour = ls.LeafColour;
			st.Phase = ls.Phase;
			st.Flower = s.Bloom.Count > 0 ? flower : ls.Flower;
			st.Fruit = ls.Fruit;
			st.Dormant = ls.Phase == LeafPhase.Bare;
			if (tree.HasFlower && s.FlowerColour.Length == 0)
			{
				st.FlowerColour = tree.FlowerColour;
			}
			return st;
		}
		bool evergreen = s.IsEvergreen && !s.HasTag("deciduous");
		bool semi = s.HasTag("semi-evergreen");
		bool cold = tmean.Min() < 6.0;
		double dens = 1.0;
		LeafPhase phase = LeafPhase.Full;
		Rgb colour = green;
		if (s.Form == PlantForm.Perennial || s.Form == PlantForm.Fern || s.Form == PlantForm.Grass || s.Form == PlantForm.Bulb || s.Form == PlantForm.Bamboo || s.Form == PlantForm.Groundcover || s.Form == PlantForm.Aquatic || s.Form == PlantForm.Succulent)
		{
			if (evergreen || s.Form == PlantForm.Succulent || s.Form == PlantForm.Bamboo)
			{
				dens = 1.0;
			}
			else if (cold)
			{
				dens = FM.Smooth(FM.Clamp01((t - 2.0) / 8.0));
				if (dens < 0.05)
				{
					phase = LeafPhase.Bare;
				}
				else if (dens < 0.95)
				{
					phase = IsWarming(tmean, date) ? LeafPhase.Budding : LeafPhase.Falling;
				}
			}
			else
			{
				dens = DryDormancy(s, c, date);
			}
			if (s.Form == PlantForm.Bulb && !evergreen)
			{
				// bulbs die back after the bloom season: the leaves stay a while after the flowers
				double after = BloomOn(s, c, date.AddDays(-45));
				dens = Math.Max(flower > 0.05 ? 1.0 : 0.0, after * 0.9);
				if (dens < 0.05 && cold && t > 6.0)
				{
					dens = 0.0;
				}
				phase = dens < 0.05 ? LeafPhase.Bare : LeafPhase.Full;
			}
		}
		else if (s.IsWoody || s.Form == PlantForm.Climber)
		{
			if (evergreen)
			{
				dens = 1.0;
			}
			else if (cold)
			{
				bool warming = IsWarming(tmean, date);
				double lo = warming ? 6.0 : 4.0;
				double hi = warming ? 12.0 : 10.0;
				double x = FM.Smooth(FM.Clamp01((t - lo) / (hi - lo)));
				dens = semi ? Math.Max(0.35, x) : x;
				if (!warming && t < 14.0 && t > 8.0)
				{
					colour = Rgb.Lerp(green, new Rgb(0xB8, 0x86, 0x2B), FM.Clamp01((14.0 - t) / 6.0));
					phase = LeafPhase.Colouring;
				}
				if (dens < 0.05)
				{
					phase = LeafPhase.Bare;
				}
				else if (dens < 0.95 && phase != LeafPhase.Colouring)
				{
					phase = warming ? LeafPhase.Budding : LeafPhase.Falling;
				}
			}
			else
			{
				dens = DryDormancy(s, c, date);
				if (dens < 0.95)
				{
					phase = dens < 0.05 ? LeafPhase.Bare : LeafPhase.Falling;
				}
			}
		}
		else
		{
			dens = 1.0;
		}
		st.Density = FM.Clamp01(dens);
		st.LeafColour = colour;
		st.Phase = phase;
		st.Flower = flower;
		st.Fruit = (s.Crop != null && (s.Crop.Kind == CropKind.Fruit || s.Crop.Kind == CropKind.Nut) || s.HasTag("berry")) ? FM.Clamp01(BloomOn(s, c, date.AddDays(-75)) * 0.9) : 0.0;
		st.Dormant = st.Density < 0.15 && !evergreen;
		return st;
	}

	private static bool IsWarming(double[] tmean, DateTime date)
	{
		double now = Frost.Curve(tmean, date.DayOfYear);
		double later = Frost.Curve(tmean, date.DayOfYear + 10);
		return later >= now;
	}

	/// <summary>In climates without a cold season, deciduous plants rest in the dry months: 1 in the wet months, down to 0.1 deep in the dry season.</summary>
	private static double DryDormancy(PlantSpecies s, ISiteClimate c, DateTime date)
	{
		if (s.HasTag("evergreen") || LocalSeasons.RainSeasonality(c) < 0.35)
		{
			return 1.0;
		}
		double[] rain = c.Monthly.PrecipMm;
		double avg = rain.Average();
		double[] share = rain.Select((double r) => FM.Clamp01(r / Math.Max(1.0, avg) * 1.2)).ToArray();
		double x = Frost.Curve(share, date.DayOfYear);
		return Math.Round(0.1 + 0.9 * FM.Smooth(FM.Clamp01(x)), 4);
	}

	private static Rgb BaseGreen(PlantSpecies s)
	{
		if (s.HasTag("grey-foliage"))
		{
			return Rgb.FromHex("8A9F8A");
		}
		if (s.HasTag("purple-foliage") || s.HasTag("red-foliage"))
		{
			return Rgb.FromHex("6A3A4A");
		}
		if (s.Form == PlantForm.Conifer)
		{
			return Rgb.FromHex("2E5A3A");
		}
		if (s.Form == PlantForm.Palm || s.Form == PlantForm.Bamboo)
		{
			return Rgb.FromHex("3F7A3A");
		}
		if (s.Form == PlantForm.Grass)
		{
			return Rgb.FromHex("7FA050");
		}
		return s.IsEvergreen ? Rgb.FromHex("3C6E34") : Rgb.FromHex("55853A");
	}
}
