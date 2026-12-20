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

	/// <summary>Which calendar decided the state (see <see cref="SeasonBasis"/>); it is reported to the user when it is not the temperate one.</summary>
	public SeasonBasis Basis { get; set; }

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

/// <summary>Which calendar decided the look of a tree on a date.</summary>
public enum SeasonBasis
{
	/// <summary>The temperate calendar of the hemisphere (budburst, colour, leaf fall by the day of the year and the latitude).</summary>
	Temperate,

	/// <summary>Near the equator, no climate data given: a tree is in leaf all year (assumption: there is no cold winter; a dry season cannot be known without rainfall data).</summary>
	TropicalAllYear,

	/// <summary>Near the equator with monthly rainfall given: the leaf-off follows the dry months of that data.</summary>
	TropicalDrySeason,
}

public static class Seasons
{
	/// <summary>Within this many degrees of the equator the temperate calendar is not used at all.</summary>
	public const double TropicsFullDegrees = 10.0;

	/// <summary>Beyond this many degrees the temperate calendar is used entirely; between the two limits the two are blended smoothly (no jump at the equator or anywhere else).</summary>
	public const double TropicsEndDegrees = 20.0;

	/// <summary>Monthly rainfall below which a month counts as fully dry for a deciduous tree in the tropics (mm), and the rainfall from which it is not dry at all.</summary>
	public const double DryBelowMm = 20.0;

	public const double WetFromMm = 60.0;

	/// <summary>A species that sheds its leaves in a dry season of its own (teak, for example) keeps that calendar up to 3 degrees from the equator only; the blend to "in leaf all year" is complete at 3 degrees and gone at 8.</summary>
	public static double TropicalWeight(TreeSpecies sp, double latitude)
	{
		if (sp.Phen != Phenology.DryDeciduous)
		{
			return TropicalWeight(latitude);
		}
		double a = Math.Abs(latitude);
		return 1.0 - FM.Smooth(FM.Clamp((a - 3.0) / 5.0, 0.0, 1.0));
	}

	/// <summary>1 near the equator (|latitude| up to 10 degrees), 0 from 20 degrees on, smooth in between.</summary>
	public static double TropicalWeight(double latitude)
	{
		double a = Math.Abs(latitude);
		return 1.0 - FM.Smooth(FM.Clamp((a - TropicsFullDegrees) / (TropicsEndDegrees - TropicsFullDegrees), 0.0, 1.0));
	}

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

	/// <summary>Day of the year in the northern-hemisphere frame (the southern hemisphere is shifted by half a year of the date's own year: 365 or 366 days).</summary>
	public static double EffectiveDay(DateTime date, double latitude)
	{
		double yearDays = DateTime.IsLeapYear(date.Year) ? 366.0 : 365.0;
		double d = date.DayOfYear;
		if (latitude < 0)
		{
			d += yearDays / 2.0;
			if (d > yearDays)
			{
				d -= yearDays;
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

	/// <summary>
	/// The state of a tree of the given species on a date at a latitude, without climate data. South of the equator the seasons are those of the southern hemisphere; within 10 degrees of
	/// the equator the temperate leaf-off calendar is not used (a tree keeps its leaves all year: the assumption is recorded in <see cref="LeafState.Basis"/>), and between 10 and 20 degrees
	/// the two are blended, so the state never jumps with the latitude.
	/// </summary>
	public static LeafState StateOn(TreeSpecies sp, DateTime date, double latitude)
	{
		return StateOn(sp, date, latitude, null);
	}

	/// <summary>As <see cref="StateOn(TreeSpecies, DateTime, double)"/>; with the monthly climate of the site (calendar months of the site) a tree in the tropics sheds its leaves in the dry months of that data.</summary>
	public static LeafState StateOn(TreeSpecies sp, DateTime date, double latitude, MonthlyClimate climate)
	{
		if (!FM.Finite(latitude) || Math.Abs(latitude) > 90.0)
		{
			throw new ArgumentOutOfRangeException("latitude", "the latitude of the site is needed (between -90 and 90 degrees)");
		}
		double w = TropicalWeight(sp, latitude);
		LeafState temperate = TemperateState(sp, date, latitude);
		if (w <= 0.0)
		{
			return temperate;
		}
		LeafState tropical = TropicalState(sp, date, latitude, climate);
		LeafState r = new LeafState();
		r.Density = FM.Clamp01(FM.Lerp(temperate.Density, tropical.Density, w));
		r.LeafColour = Rgb.Lerp(temperate.LeafColour, tropical.LeafColour, w);
		r.Flower = FM.Lerp(temperate.Flower, tropical.Flower, w);
		r.Fruit = FM.Lerp(temperate.Fruit, tropical.Fruit, w);
		r.Phase = w >= 0.5 ? tropical.Phase : temperate.Phase;
		if (r.Density < 0.02 && sp.Phen != Phenology.Evergreen)
		{
			r.Phase = LeafPhase.Bare;
		}
		r.Basis = w >= 0.5 ? tropical.Basis : SeasonBasis.Temperate;
		return r;
	}

	/// <summary>The equatorial state: leaves all year for a tree that is bare in a cold winter, unless the rainfall given makes a dry season; flowers and fruit are the mean of the two hemispheres (no hemisphere is chosen on the equator).</summary>
	private static LeafState TropicalState(TreeSpecies sp, DateTime date, double latitude, MonthlyClimate climate)
	{
		LeafState north = TemperateState(sp, date, 1.0);
		LeafState south = TemperateState(sp, date, -1.0);
		LeafState st = new LeafState();
		st.Density = 1.0;
		st.LeafColour = sp.Summer;
		st.Phase = LeafPhase.Full;
		st.Basis = SeasonBasis.TropicalAllYear;
		st.Flower = 0.5 * (north.Flower + south.Flower);
		st.Fruit = 0.5 * (north.Fruit + south.Fruit);
		bool rain = climate != null && climate.PrecipMm != null && climate.PrecipMm.Length == 12;
		if (rain)
		{
			st.Basis = SeasonBasis.TropicalDrySeason;
		}
		if (sp.Phen == Phenology.Evergreen)
		{
			if (sp.Leaf != LeafKind.Needle && sp.Leaf != LeafKind.Scale && sp.Leaf != LeafKind.Frond)
			{
				st.LeafColour = sp.Summer;
			}
			return st;
		}
		if (!rain)
		{
			return st;
		}
		double dry = DrynessOn(climate.PrecipMm, date);
		double shed = sp.Phen == Phenology.SemiEvergreen ? 0.45 : 0.9;
		st.Density = FM.Clamp01(1.0 - shed * dry);
		st.LeafColour = Rgb.Lerp(sp.Summer, sp.Autumn, dry);
		st.Phase = st.Density < 0.1 ? LeafPhase.Bare : (dry > 0.02 ? (dry >= DrynessOn(climate.PrecipMm, date.AddDays(-10)) ? LeafPhase.Falling : LeafPhase.Budding) : LeafPhase.Full);
		return st;
	}

	/// <summary>0 when it rains 60 mm or more a month, 1 at 20 mm or less, smooth between; the monthly values are taken at the middle of their months and joined by straight lines around the year.</summary>
	public static double DrynessOn(double[] monthlyPrecipMm, DateTime date)
	{
		double doy = date.DayOfYear;
		double pos = (doy - 15.0) / 365.0 * 12.0;
		double f = Math.Floor(pos);
		int i0 = (((int)f % 12) + 12) % 12;
		int i1 = (i0 + 1) % 12;
		double p = FM.Lerp(monthlyPrecipMm[i0], monthlyPrecipMm[i1], pos - f);
		return FM.Smooth(FM.Clamp01((WetFromMm - p) / (WetFromMm - DryBelowMm)));
	}

	/// <summary>The state under the temperate calendar of the hemisphere of the latitude.</summary>
	private static LeafState TemperateState(TreeSpecies sp, DateTime date, double latitude)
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
