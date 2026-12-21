using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>The climate of a garden site, as the plant tools need it. Terra.Env will provide a measured implementation later; <see cref="KoppenPresetClimate"/> is the offline one that works anywhere.</summary>
public interface ISiteClimate
{
	double Latitude { get; }

	/// <summary>Longitude in degrees, NaN when unknown.</summary>
	double Longitude { get; }

	/// <summary>Koppen-Geiger class, for example Cfb.</summary>
	string Koppen { get; }

	/// <summary>Average coldest temperature of the year in degrees Celsius (what the hardiness zone is computed from).</summary>
	double ExtremeMinC { get; }

	/// <summary>Monthly normals, January to December, in the calendar of the site (so the hemisphere is already in the data).</summary>
	MonthlyClimate Monthly { get; }

	/// <summary>True when the numbers come from measurements, false for presets and estimates.</summary>
	bool IsMeasured { get; }

	/// <summary>Short text saying where the numbers come from (shown in reports).</summary>
	string Source { get; }
}

/// <summary>USDA-style plant hardiness zones (1 to 13) from the average annual extreme minimum temperature, which works anywhere on Earth.</summary>
public static class Hardiness
{
	public const int MinZone = 1;

	public const int MaxZone = 13;

	/// <summary>Zone of an average annual extreme minimum temperature in Celsius. Every zone spans 10 degrees Fahrenheit (5.56 C); zone 1 starts at -60 F.</summary>
	public static int ZoneOf(double extremeMinC)
	{
		double f = extremeMinC * 9.0 / 5.0 + 32.0;
		int z = (int)Math.Floor((f + 60.0) / 10.0) + 1;
		return Math.Max(MinZone, Math.Min(MaxZone, z));
	}

	/// <summary>Lowest temperature of a zone in Celsius (the zone includes it).</summary>
	public static double LowC(int zone)
	{
		double f = -60.0 + 10.0 * (Math.Max(MinZone, Math.Min(MaxZone, zone)) - 1);
		return (f - 32.0) * 5.0 / 9.0;
	}

	/// <summary>Highest temperature of a zone in Celsius (just below the next zone).</summary>
	public static double HighC(int zone)
	{
		return Math.Round(LowC(Math.Max(MinZone, Math.Min(MaxZone, zone)) + 1) - 0.01, 2);
	}

	/// <summary>Middle of a zone in Celsius.</summary>
	public static double MidC(int zone)
	{
		return Math.Round((LowC(zone) + HighC(zone)) * 0.5, 2);
	}

	public static bool IsValid(int zone)
	{
		return zone >= MinZone && zone <= MaxZone;
	}
}

/// <summary>The latitude of a site that has no climate class of its own: a number between -90 and 90, else the E1340 refusal (no place is assumed).</summary>
internal static class SiteLatitude
{
	public static double Require(double latitude)
	{
		if (!FM.Finite(latitude) || Math.Abs(latitude) > 90.0)
		{
			throw PlantsErrors.Of(PlantsMessages.NoLatitude());
		}
		return latitude;
	}

	/// <summary>
	/// The climate class of a site: the one given when it is a Koppen class, else the class of the place from the bundled world map (latitude and longitude). A place with no longitude, or in the open sea, has none:
	/// the answer is the E1211 refusal "climate not known", which asks for a class; the class is never guessed from the latitude (fix round Q).
	/// </summary>
	public static string Climate(string koppen, double latitude, double longitude, out bool fromMap)
	{
		fromMap = false;
		if (Flora.Koppen.IsValid(koppen))
		{
			return koppen;
		}
		double lat = Require(latitude);
		string z = Flora.Koppen.ZoneAt(lat, longitude);
		if (z.Length == 0)
		{
			throw PlantsErrors.Of(Terra.Core.PolicyMessages.E1211((string.IsNullOrEmpty(koppen) ? "no class" : "class \"" + koppen + "\"") + ", latitude " + lat.ToString("0.##", CultureInfo.InvariantCulture) + (FM.Finite(longitude) ? ", longitude " + longitude.ToString("0.##", CultureInfo.InvariantCulture) : ", no longitude")));
		}
		fromMap = true;
		return z;
	}
}

/// <summary>Koppen presets for the climate classes the flora presets do not cover, derived from the nearest preset by shifting temperatures or rainfall. Approximate by construction.</summary>
public static class KoppenPresets
{
	/// <summary>Monthly normals for any of the 30 Koppen classes at a latitude (the southern hemisphere has its seasons shifted by half a year).</summary>
	public static MonthlyClimate For(string zone, double latitude, double longitude = double.NaN)
	{
		string z = SiteLatitude.Climate(zone, latitude, longitude, out _);
		// the polar and very cold classes are written here: the flora presets are too mild in winter for hardiness work
		switch (z)
		{
			case "ET":
				return Synth(z, -8.0, 14.0, 300.0, 0.15, 6, 6.0, latitude);
			case "EF":
				return Synth(z, -22.0, 12.0, 200.0, 0.15, 6, 6.0, latitude);
			case "Dfd":
				return Synth(z, -14.0, 31.0, 300.0, 0.15, 6, 12.0, latitude);
			case "Dwd":
				return Synth(z, -14.0, 31.0, 250.0, 0.90, 6, 12.0, latitude);
			case "Dsd":
				return Synth(z, -13.0, 30.0, 250.0, 0.80, 11, 12.0, latitude);
		}
		if (ClimatePresets.Has(z))
		{
			return ClimatePresets.ForZone(z, latitude);
		}
		switch (z)
		{
			case "Csc":
				return Shift(ClimatePresets.ForZone("Csb", latitude), -5.0, z);
			case "Cwc":
				return Shift(ClimatePresets.ForZone("Cwb", latitude), -4.0, z);
			case "Dsa":
				return WithRain(ClimatePresets.ForZone("Dfa", latitude), ClimatePresets.ForZone("Csa", latitude), 0.6, z);
			case "Dsb":
				return WithRain(ClimatePresets.ForZone("Dfb", latitude), ClimatePresets.ForZone("Csb", latitude), 0.7, z);
			case "Dsc":
				return WithRain(ClimatePresets.ForZone("Dfc", latitude), ClimatePresets.ForZone("Csb", latitude), 0.6, z);
			case "Dwb":
				return Shift(ClimatePresets.ForZone("Dwa", latitude), -3.0, z);
			case "Dwc":
				return WithRain(ClimatePresets.ForZone("Dfc", latitude), ClimatePresets.ForZone("Dwa", latitude), 0.7, z);
			default:
				return ClimatePresets.ForZone("Cfb", latitude);
		}
	}

	/// <summary>A synthetic year: annual mean, seasonal amplitude, annual rain, rain seasonality (0 to 0.99), the month of peak rain and the daily range, with the seasons shifted by half a year south of the equator.</summary>
	private static MonthlyClimate Synth(string zone, double mat, double amp, double map, double k, int peakMonth, double diurnal, double latitude)
	{
		MonthlyClimate c = new MonthlyClimate();
		c.Latitude = latitude;
		c.Zone = zone;
		c.TminC = new double[12];
		c.TmaxC = new double[12];
		c.PrecipMm = new double[12];
		int shift = latitude < 0 ? 6 : 0;
		double[] w = new double[12];
		double ws = 0;
		for (int m = 0; m < 12; m++)
		{
			int mm = (m + shift) % 12;
			double mean = mat - amp * Math.Cos(2.0 * Math.PI * (mm + 0.5) / 12.0);
			c.TminC[m] = Math.Round(mean - diurnal * 0.5, 2);
			c.TmaxC[m] = Math.Round(mean + diurnal * 0.5, 2);
			w[m] = 1.0 + k * Math.Cos(2.0 * Math.PI * (mm - peakMonth) / 12.0);
			ws += w[m];
		}
		for (int m = 0; m < 12; m++)
		{
			c.PrecipMm[m] = Math.Round(map * w[m] / ws, 1);
		}
		return c;
	}

	private static MonthlyClimate Shift(MonthlyClimate m, double delta, string zone)
	{
		MonthlyClimate r = new MonthlyClimate();
		r.Latitude = m.Latitude;
		r.Zone = zone;
		r.TminC = m.TminC.Select((double t) => Math.Round(t + delta, 2)).ToArray();
		r.TmaxC = m.TmaxC.Select((double t) => Math.Round(t + delta, 2)).ToArray();
		r.PrecipMm = (double[])m.PrecipMm.Clone();
		return r;
	}

	private static MonthlyClimate WithRain(MonthlyClimate temps, MonthlyClimate rain, double scale, string zone)
	{
		MonthlyClimate r = new MonthlyClimate();
		r.Latitude = temps.Latitude;
		r.Zone = zone;
		r.TminC = (double[])temps.TminC.Clone();
		r.TmaxC = (double[])temps.TmaxC.Clone();
		r.PrecipMm = rain.PrecipMm.Select((double p) => Math.Round(p * scale, 1)).ToArray();
		return r;
	}

	/// <summary>
	/// Estimated average annual extreme minimum temperature from monthly normals: the coldest monthly mean minimum minus a margin that depends on the first letter of the climate class. Every place of a class gets the same number,
	/// so the estimate is only as good as the class is uniform: it is typically within <see cref="SiteClimates.EstimateZoneError"/> hardiness zones and can be 4 off (cold continental, high latitude, high mountains; see docs/PLANTS.md).
	/// A measured value (the site report of Terra.Env, or a zone typed in the settings) replaces it.
	/// </summary>
	public static double ExtremeMinEstimate(MonthlyClimate m, string koppen)
	{
		double coldest = m.TminC.Min();
		double margin;
		string k = koppen ?? "Cfb";
		char first = k.Length > 0 ? k[0] : 'C';
		switch (first)
		{
			case 'A':
				margin = 3.0;
				break;
			case 'B':
				margin = 8.0;
				break;
			case 'E':
				margin = 12.0;
				break;
			case 'D':
				margin = (k.Length > 2 && (k[2] == 'c' || k[2] == 'd')) ? 13.0 : 11.0;
				break;
			default:
				margin = (k == "Cfb" || k == "Cfc" || k == "Csb" || k == "Csc" || k == "Cwb" || k == "Cwc") ? 6.0 : 7.0;
				break;
		}
		return Math.Round(coldest - margin, 1);
	}
}

/// <summary>A site climate described only by a Koppen class and a latitude (and optionally a longitude): the offline implementation that works for any place.</summary>
public sealed class KoppenPresetClimate : ISiteClimate
{
	public KoppenPresetClimate(string koppen, double latitude, double longitude = double.NaN)
	{
		Latitude = latitude;
		Longitude = longitude;
		Koppen = SiteLatitude.Climate(koppen, latitude, longitude, out bool fromMap);
		ZoneFromMap = fromMap;
		Monthly = KoppenPresets.For(Koppen, latitude, longitude);
		ExtremeMinC = KoppenPresets.ExtremeMinEstimate(Monthly, Koppen);
	}

	public double Latitude { get; }

	public double Longitude { get; }

	public string Koppen { get; }

	public double ExtremeMinC { get; }

	public MonthlyClimate Monthly { get; }

	public bool IsMeasured => false;

	/// <summary>True when the class was read from the world map by the place (latitude and longitude) because none was given. It is never taken from the latitude alone.</summary>
	public bool ZoneFromMap { get; }

	public string Source => ZoneFromMap ? "preset-from-map" : "koppen-preset";
}

/// <summary>A site climate where the person states the hardiness zone directly (and optionally the Koppen class); monthly normals come from the Koppen preset.</summary>
public sealed class ExplicitZoneClimate : ISiteClimate
{
	public ExplicitZoneClimate(int hardinessZone, string koppen, double latitude, double longitude = double.NaN)
	{
		if (!Hardiness.IsValid(hardinessZone))
		{
			throw new ArgumentOutOfRangeException("hardinessZone");
		}
		Latitude = latitude;
		Longitude = longitude;
		Koppen = SiteLatitude.Climate(koppen, latitude, longitude, out _);
		Monthly = KoppenPresets.For(Koppen, latitude, longitude);
		ExtremeMinC = Hardiness.MidC(hardinessZone);
	}

	public double Latitude { get; }

	public double Longitude { get; }

	public string Koppen { get; }

	public double ExtremeMinC { get; }

	public MonthlyClimate Monthly { get; }

	public bool IsMeasured => false;

	public string Source => "explicit-zone";
}

/// <summary>A site climate built from measured monthly normals (the shape Terra.Env will deliver). The Koppen class is computed from the data; the extreme minimum is the measured one when given, else estimated.</summary>
public sealed class MeasuredClimate : ISiteClimate
{
	public MeasuredClimate(MonthlyClimate monthly, double extremeMinC = double.NaN, double longitude = double.NaN)
	{
		string why = monthly == null ? "no data" : monthly.Validate();
		if (why != null)
		{
			throw new ArgumentException(why, "monthly");
		}
		Monthly = monthly;
		Latitude = monthly.Latitude;
		Longitude = longitude;
		Koppen = Flora.Koppen.Classify(monthly.TmeanC, monthly.PrecipMm, monthly.Latitude);
		ExtremeMinC = FM.Finite(extremeMinC) ? extremeMinC : KoppenPresets.ExtremeMinEstimate(monthly, Koppen);
	}

	public double Latitude { get; }

	public double Longitude { get; }

	public string Koppen { get; }

	public double ExtremeMinC { get; }

	public MonthlyClimate Monthly { get; }

	public bool IsMeasured => true;

	public string Source => "measured";
}

/// <summary>Creates the site climate to use from what is known: a measured climate wins, then an explicit class or zone, then the latitude band.</summary>
public static class SiteClimates
{
	public static ISiteClimate Resolve(string koppen, int hardinessZone, double latitude, double longitude, MonthlyClimate measured = null, double measuredExtremeMinC = double.NaN)
	{
		if (measured != null)
		{
			return new MeasuredClimate(measured, measuredExtremeMinC, longitude);
		}
		if (hardinessZone > 0)
		{
			return new ExplicitZoneClimate(hardinessZone, koppen, latitude, longitude);
		}
		return new KoppenPresetClimate(koppen, latitude, longitude);
	}

	public static int ZoneOf(ISiteClimate c)
	{
		return Hardiness.ZoneOf(c.ExtremeMinC);
	}

	/// <summary>How many hardiness zones the estimate from a climate class alone is typically off (QC-8 M7). A site report or a typed zone is not estimated and has no error of this kind.</summary>
	public const int EstimateZoneError = 2;

	/// <summary>The error, in hardiness zones, to allow for the zone of this climate: <see cref="EstimateZoneError"/> for a class preset, 0 for a measured climate or a typed zone.</summary>
	public static int ZoneUncertainty(ISiteClimate c)
	{
		return c is KoppenPresetClimate ? EstimateZoneError : 0;
	}

	public static bool IsNorth(ISiteClimate c)
	{
		return c.Latitude >= 0;
	}

	public static double AnnualRain(ISiteClimate c)
	{
		return c.Monthly.PrecipMm.Sum();
	}

	/// <summary>The Koppen group (TR, AR, MD, ST, OC, CC, SA, PO) of the site.</summary>
	public static string Group(ISiteClimate c)
	{
		return KoppenSets.GroupOf(c.Koppen) ?? "OC";
	}
}

/// <summary>Frost dates and growing season estimated from the monthly minimum temperatures.</summary>
public sealed class FrostInfo
{
	/// <summary>No frost expected in a normal year.</summary>
	public bool FrostFree;

	/// <summary>No frost-free season at all (permanent cold).</summary>
	public bool NoSeason;

	/// <summary>Day of year (1 to 365) of the average last spring frost; 0 when there is no frost or no season.</summary>
	public int LastFrostDoy;

	/// <summary>Day of year of the average first autumn frost.</summary>
	public int FirstFrostDoy;

	/// <summary>Frost-free days between the last and the first frost.</summary>
	public int SeasonDays;
}

public static class Frost
{
	/// <summary>Mean daily minimum temperature at which the average last spring frost and first autumn frost are taken to fall (about 4 C, from the way frost dates and monthly minimum temperatures line up in temperate climates). The estimate is only as good as the monthly data: expect it to be off by two to three weeks.</summary>
	public const double ThresholdC = 4.0;

	private static readonly int[] MidDoy = { 15, 46, 74, 105, 135, 166, 196, 227, 258, 288, 319, 349 };

	/// <summary>Daily value interpolated between the middles of the months (a smooth curve that wraps around the year).</summary>
	public static double Curve(double[] monthly, int doy)
	{
		int d = ((doy - 1) % 365 + 365) % 365 + 1;
		int i = 11;
		for (int m = 0; m < 12; m++)
		{
			if (MidDoy[m] > d)
			{
				i = (m + 11) % 12;
				break;
			}
		}
		int j = (i + 1) % 12;
		double d0 = MidDoy[i];
		double d1 = MidDoy[j];
		double x = d;
		if (d1 < d0)
		{
			d1 += 365;
			if (x < d0)
			{
				x += 365;
			}
		}
		double t = (x - d0) / (d1 - d0);
		return monthly[i] + (monthly[j] - monthly[i]) * t;
	}

	public static FrostInfo Estimate(ISiteClimate c)
	{
		return Estimate(c.Monthly.TminC);
	}

	public static FrostInfo Estimate(double[] tminMonthly)
	{
		FrostInfo f = new FrostInfo();
		double lo = tminMonthly.Min();
		double hi = tminMonthly.Max();
		if (lo > ThresholdC)
		{
			f.FrostFree = true;
			f.SeasonDays = 365;
			return f;
		}
		if (hi <= ThresholdC)
		{
			f.NoSeason = true;
			return f;
		}
		bool[] warm = new bool[366];
		for (int d = 1; d <= 365; d++)
		{
			warm[d] = Curve(tminMonthly, d) > ThresholdC;
		}
		// the longest warm run, circular: its start is the last spring frost, its end the first autumn frost
		int bestStart = 0;
		int bestLen = 0;
		int start = -1;
		int len = 0;
		for (int k = 1; k <= 730; k++)
		{
			int d = (k - 1) % 365 + 1;
			if (warm[d])
			{
				if (start < 0)
				{
					start = k;
					len = 0;
				}
				len++;
				if (len > bestLen && len <= 365)
				{
					bestLen = len;
					bestStart = start;
				}
			}
			else
			{
				start = -1;
				len = 0;
			}
		}
		f.LastFrostDoy = (bestStart - 1) % 365 + 1;
		f.FirstFrostDoy = (bestStart + bestLen - 1 - 1) % 365 + 1;
		f.SeasonDays = bestLen;
		return f;
	}

	/// <summary>Day of year plus a number of days, wrapped into 1 to 365.</summary>
	public static int AddDays(int doy, int days)
	{
		return (((doy - 1 + days) % 365) + 365) % 365 + 1;
	}

	/// <summary>Number of days from one day of the year forward to another (0 to 364).</summary>
	public static int DaysBetween(int fromDoy, int toDoy)
	{
		return (((toDoy - fromDoy) % 365) + 365) % 365;
	}

	/// <summary>Signed number of days from one day of the year to another, the short way round (-182 to 182).</summary>
	public static int SignedDays(int fromDoy, int toDoy)
	{
		return (((toDoy - fromDoy + 182) % 365) + 365) % 365 - 182;
	}

	/// <summary>Month (1 to 12) a day of the year falls in (non-leap calendar).</summary>
	public static int MonthOf(int doy)
	{
		int d = ((doy - 1) % 365 + 365) % 365 + 1;
		int[] ends = { 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334, 365 };
		for (int m = 0; m < 12; m++)
		{
			if (d <= ends[m])
			{
				return m + 1;
			}
		}
		return 12;
	}

	/// <summary>First day of the year of a month (1 to 12).</summary>
	public static int FirstDoyOfMonth(int month)
	{
		int[] starts = { 1, 32, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335 };
		return starts[Math.Max(1, Math.Min(12, month)) - 1];
	}
}

/// <summary>Seasons of a site in local terms: which months are spring, summer, autumn and winter, for either hemisphere, and the wet and dry months.</summary>
public static class LocalSeasons
{
	/// <summary>True for climates with no real temperature seasons (the whole year is warm), where the wet and dry seasons stand in for the four.</summary>
	public static bool IsAseasonal(ISiteClimate c)
	{
		double[] mean = c.Monthly.TmeanC;
		return mean.Min() >= 18.0 || (mean.Max() - mean.Min()) < 4.0 && Math.Abs(c.Latitude) < 15.0;
	}

	public static Season SeasonOfMonth(int month, double latitude)
	{
		return Seasons.Of(new DateTime(2023, month, 15), latitude);
	}

	/// <summary>Months (1 to 12) of a season at the site. In an aseasonal climate winter means the driest months and summer, spring and autumn the wetter ones.</summary>
	public static List<int> MonthsOf(Season s, ISiteClimate c)
	{
		if (IsAseasonal(c))
		{
			List<int> wet = WetMonths(c);
			if (s == Season.Winter)
			{
				return Enumerable.Range(1, 12).Where((int m) => !wet.Contains(m)).ToList();
			}
			return wet;
		}
		return Enumerable.Range(1, 12).Where((int m) => SeasonOfMonth(m, c.Latitude) == s).ToList();
	}

	/// <summary>The months whose rainfall is above the monthly average of the year.</summary>
	public static List<int> WetMonths(ISiteClimate c)
	{
		double avg = c.Monthly.PrecipMm.Average();
		return Enumerable.Range(1, 12).Where((int m) => c.Monthly.PrecipMm[m - 1] >= avg).ToList();
	}

	public static List<int> DryMonths(ISiteClimate c)
	{
		double avg = c.Monthly.PrecipMm.Average();
		return Enumerable.Range(1, 12).Where((int m) => c.Monthly.PrecipMm[m - 1] < avg).ToList();
	}

	/// <summary>First month of the three-month block with the most rain (the start of the rainy season).</summary>
	public static int WetSeasonStartMonth(ISiteClimate c)
	{
		double best = -1;
		int at = 1;
		for (int m = 0; m < 12; m++)
		{
			double sum = c.Monthly.PrecipMm[m] + c.Monthly.PrecipMm[(m + 1) % 12] + c.Monthly.PrecipMm[(m + 2) % 12];
			if (sum > best + 1e-9)
			{
				best = sum;
				at = m + 1;
			}
		}
		return at;
	}

	/// <summary>How strongly the rain is concentrated in a few months, 0 (even) to 1 (one wet season).</summary>
	public static double RainSeasonality(ISiteClimate c)
	{
		double total = c.Monthly.PrecipMm.Sum();
		if (total <= 0)
		{
			return 0;
		}
		double max3 = 0;
		for (int m = 0; m < 12; m++)
		{
			max3 = Math.Max(max3, c.Monthly.PrecipMm[m] + c.Monthly.PrecipMm[(m + 1) % 12] + c.Monthly.PrecipMm[(m + 2) % 12]);
		}
		return FM.Clamp01((max3 / total - 0.25) / 0.5);
	}
}
