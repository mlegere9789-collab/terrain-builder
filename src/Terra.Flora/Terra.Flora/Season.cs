using System;

namespace Terra.Flora;

public enum Season
{
	Spring,
	Summer,
	Autumn,
	Winter
}

public enum LeafPhase
{
	Bare,
	Budding,
	Full,
	Colouring,
	Falling
}

/// <summary>What a tree looks like on a given date at a given latitude.</summary>
public sealed class LeafState
{
	/// <summary>0 = no leaves, 1 = full canopy.</summary>
	public double Density { get; set; }

	public Rgb LeafColour { get; set; }

	/// <summary>0..1 share of the crown carrying flowers.</summary>
	public double Flower { get; set; }

	/// <summary>0..1 share of the crown carrying visible fruit.</summary>
	public double Fruit { get; set; }

	public LeafPhase Phase { get; set; }

	/// <summary>Stable text that identifies the visible state; used in shared block names so equal looks share one definition.</summary>
	public string Key
	{
		get
		{
			int d = (int)Math.Round(Density * 4.0);
			int f = (int)Math.Round(Flower * 2.0);
			int fr = (int)Math.Round(Fruit * 2.0);
			return "d" + d + "f" + f + "r" + fr + "c" + LeafColour.Hex;
		}
	}
}

public static class Seasons
{
	public static int DayOfYear(DateTime d)
	{
		return d.DayOfYear;
	}

	/// <summary>Meteorological season (March-May = spring in the north); reversed south of the equator.</summary>
	public static Season Of(DateTime date, double latitude)
	{
		int m = date.Month;
		Season north = (m == 12 || m <= 2) ? Season.Winter : ((m <= 5) ? Season.Spring : ((m <= 8) ? Season.Summer : Season.Autumn));
		if (latitude >= 0)
		{
			return north;
		}
		switch (north)
		{
			case Season.Winter:
				return Season.Summer;
			case Season.Summer:
				return Season.Winter;
			case Season.Spring:
				return Season.Autumn;
			default:
				return Season.Spring;
		}
	}

	/// <summary>A date in the middle of the requested (local) season, so that Of(RepresentativeDate(s, lat, y), lat) == s.</summary>
	public static DateTime RepresentativeDate(Season s, double latitude, int year)
	{
		Season northSeason = s;
		if (latitude < 0)
		{
			northSeason = (s == Season.Winter) ? Season.Summer : ((s == Season.Summer) ? Season.Winter : ((s == Season.Spring) ? Season.Autumn : Season.Spring));
		}
		switch (northSeason)
		{
			case Season.Winter:
				return new DateTime(year, 1, 20);
			case Season.Spring:
				return new DateTime(year, 4, 20);
			case Season.Summer:
				return new DateTime(year, 7, 15);
			default:
				return new DateTime(year, 10, 25);
		}
	}

	/// <summary>Day of the year in the northern-hemisphere frame (the southern hemisphere is shifted by half a year).</summary>
	public static double EffectiveDay(DateTime date, double latitude)
	{
		double d = date.DayOfYear;
		if (latitude < 0)
		{
			d += 182.5;
			if (d > 365.0)
			{
				d -= 365.0;
			}
		}
		return d;
	}

	/// <summary>Spring comes later and autumn earlier towards the poles: about 1.2 days per degree of latitude away from 45 (Hopkins' bioclimatic law gives up to 4 days per degree across a continent; the milder value fits coastal and mid-latitude phenology records), limited to -12 days towards the equator and +25 towards the poles.</summary>
	public static double LatitudeShift(double latitude)
	{
		return FM.Clamp((Math.Abs(latitude) - 45.0) * 1.2, -12.0, 25.0);
	}

	private static double WindowAmount(double d, double start, double days)
	{
		if (days <= 0)
		{
			return 0;
		}
		double rel = d - start;
		if (rel < -182.5)
		{
			rel += 365.0;
		}
		if (rel > 182.5)
		{
			rel -= 365.0;
		}
		if (rel < 0 || rel > days)
		{
			return 0;
		}
		double ramp = Math.Max(1.0, days * 0.25);
		return FM.Smooth(Math.Min(rel, days - rel) / ramp);
	}

	/// <summary>Flowering shifts about 0.9 days per degree of latitude away from 45 (later towards the poles); capped at 15 days.</summary>
	public static double FlowerShift(double latitude)
	{
		return FM.Clamp((Math.Abs(latitude) - 45.0) * 0.9, -15.0, 15.0);
	}

	/// <summary>The state of a tree of the given species on a date at a latitude.</summary>
	public static LeafState StateOn(TreeSpecies sp, DateTime date, double latitude)
	{
		double d = EffectiveDay(date, latitude);
		double shift = LatitudeShift(latitude);
		LeafState st = new LeafState();
		double spring = 100.0 + shift;
		double fullAt = spring + 28.0;
		double colourAt = 275.0 - shift * 0.6;
		double fallAt = colourAt + 18.0;
		double fallEnd = fallAt + 35.0;
		double dens;
		Rgb col = sp.Summer;
		LeafPhase ph = LeafPhase.Full;
		switch (sp.Phen)
		{
			case Phenology.Evergreen:
				dens = 1.0;
				col = sp.Summer;
				if (sp.Leaf != LeafKind.Needle && sp.Leaf != LeafKind.Scale && sp.Leaf != LeafKind.Frond)
				{
					double flush = WindowAmount(d, spring, 40);
					col = Rgb.Lerp(sp.Summer, sp.Spring, flush * 0.5);
				}
				break;
			case Phenology.DryDeciduous:
				{
					double dryStart = 300.0;
					double dryDays = 160.0;
					double a = WindowAmount(d, dryStart, dryDays);
					double rel = d - dryStart;
					if (rel < 0)
					{
						rel += 365.0;
					}
					dens = 1.0 - 0.9 * a;
					col = Rgb.Lerp(sp.Summer, sp.Autumn, a);
					ph = (a > 0.9) ? LeafPhase.Bare : ((a > 0.02) ? ((rel < dryDays * 0.5) ? LeafPhase.Falling : LeafPhase.Budding) : LeafPhase.Full);
					break;
				}
			default:
				{
					double floor = (sp.Phen == Phenology.SemiEvergreen) ? 0.35 : 0.0;
					if (d < spring)
					{
						dens = floor;
						ph = LeafPhase.Bare;
						col = sp.Spring;
					}
					else if (d < fullAt)
					{
						double t = (d - spring) / (fullAt - spring);
						dens = FM.Lerp(floor, 1.0, FM.Smooth(t));
						col = Rgb.Lerp(sp.Spring, sp.Summer, FM.Smooth(t));
						ph = LeafPhase.Budding;
					}
					else if (d < colourAt)
					{
						dens = 1.0;
						ph = LeafPhase.Full;
					}
					else if (d < fallAt)
					{
						dens = 1.0;
						col = Rgb.Lerp(sp.Summer, sp.Autumn, FM.Smooth((d - colourAt) / (fallAt - colourAt)));
						ph = LeafPhase.Colouring;
					}
					else if (d < fallEnd)
					{
						dens = FM.Lerp(1.0, floor, FM.Smooth((d - fallAt) / (fallEnd - fallAt)));
						col = sp.Autumn;
						ph = LeafPhase.Falling;
					}
					else
					{
						dens = floor;
						col = sp.Autumn;
						ph = LeafPhase.Bare;
					}
					break;
				}
		}
		if (dens < 0.02 && sp.Phen != Phenology.Evergreen)
		{
			ph = LeafPhase.Bare;
		}
		st.Density = FM.Clamp01(dens);
		st.LeafColour = col;
		st.Phase = ph;
		if (sp.HasFlower)
		{
			double fs = sp.FlowerDoy + FlowerShift(latitude);
			st.Flower = WindowAmount(d, fs, sp.FlowerDays);
		}
		if (sp.HasFruit)
		{
			double fs = sp.HasFlower ? (sp.FlowerDoy + sp.FlowerDays + 90.0 + FlowerShift(latitude)) : (230.0 + shift * 0.3);
			if (fs > 365.0)
			{
				fs -= 365.0;
			}
			st.Fruit = WindowAmount(d, fs, 110) * ((sp.Phen == Phenology.Deciduous && ph == LeafPhase.Bare) ? 0.6 : 1.0);
		}
		return st;
	}
}
