using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Env;

/// <summary>A value and the day it happened.</summary>
public sealed class DatedValue
{
	public double Value { get; set; } = double.NaN;

	public string Date { get; set; } = "";

	public bool Has => !double.IsNaN(Value);
}

/// <summary>The climate of a site worked out from daily weather of many years: monthly normals, yearly counts, extremes, wind and the climate and hardiness zones.</summary>
public sealed class ClimateNormals
{
	public double Latitude { get; set; }

	public int FirstYear { get; set; }

	public int LastYear { get; set; }

	/// <summary>Number of years that had enough days to count.</summary>
	public int Years { get; set; }

	/// <summary>Month 1 to 12 stored at index 0 to 11. Daily mean of the daily highs, lows and means, in degrees Celsius.</summary>
	public double[] TmaxC { get; set; } = NaNs(12);

	public double[] TminC { get; set; } = NaNs(12);

	public double[] TmeanC { get; set; } = NaNs(12);

	/// <summary>Average total precipitation of the month, in millimetres.</summary>
	public double[] PrecipMm { get; set; } = NaNs(12);

	/// <summary>Average number of days of the month with at least 1 mm.</summary>
	public double[] WetDays { get; set; } = NaNs(12);

	/// <summary>Mean of the daily highest wind of the month, in metres per second.</summary>
	public double[] WindMs { get; set; } = NaNs(12);

	/// <summary>Average solar energy on a horizontal surface in kilowatt hours per square metre and day.</summary>
	public double[] SolarKwhM2Day { get; set; } = NaNs(12);

	public double[] HeatingDegreeDays { get; set; } = NaNs(12);

	public double[] CoolingDegreeDays { get; set; } = NaNs(12);

	public double BaseTempC { get; set; } = 18.0;

	public double MeanTempC { get; set; } = double.NaN;

	public double PrecipAnnualMm { get; set; } = double.NaN;

	public double HeatingDegreeDaysYear { get; set; } = double.NaN;

	public double CoolingDegreeDaysYear { get; set; } = double.NaN;

	public double SolarKwhM2Year { get; set; } = double.NaN;

	/// <summary>Average days per year with the daily low below 0 degrees.</summary>
	public double FrostDays { get; set; } = double.NaN;

	/// <summary>Average days per year with the daily high below 0 degrees.</summary>
	public double IceDays { get; set; } = double.NaN;

	public double HotDays30 { get; set; } = double.NaN;

	public double HotDays35 { get; set; } = double.NaN;

	public double WetDaysYear { get; set; } = double.NaN;

	public double HeavyRainDays20 { get; set; } = double.NaN;

	public double HeavyRainDays50 { get; set; } = double.NaN;

	/// <summary>Average days per year with a daily mean of at least 5 degrees (the growing season).</summary>
	public double GrowingDays { get; set; } = double.NaN;

	/// <summary>Average over the years of the lowest daily low of each year, in degrees Celsius.</summary>
	public double AnnualMinMeanC { get; set; } = double.NaN;

	public string HardinessZone { get; set; } = "";

	/// <summary>Koppen-Geiger class, or empty when a month is missing.</summary>
	public string Koppen { get; set; } = "";

	public DatedValue Hottest { get; set; } = new DatedValue();

	public DatedValue Coldest { get; set; } = new DatedValue();

	public DatedValue Wettest { get; set; } = new DatedValue();

	public DatedValue Gustiest { get; set; } = new DatedValue();

	/// <summary>Share of days (0 to 1) the wind blew from each of 16 sectors (0 = north, then clockwise by 22.5 degrees).</summary>
	public double[] WindRose { get; set; } = new double[16];

	/// <summary>Mean daily highest wind of the days in each sector.</summary>
	public double[] WindRoseSpeed { get; set; } = NaNs(16);

	/// <summary>Sector index of the most frequent wind, or -1.</summary>
	public int PrevailingSector { get; set; } = -1;

	/// <summary>The elevation the values were worked out for.</summary>
	public double ElevationM { get; set; } = double.NaN;

	public bool Complete => Koppen.Length > 0;

	internal static double[] NaNs(int n)
	{
		double[] a = new double[n];
		for (int i = 0; i < n; i++)
		{
			a[i] = double.NaN;
		}
		return a;
	}
}

public static class ClimateAnalysis
{
	public static readonly string[] Sectors16 = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };

	/// <summary>The sector (0 to 15, north first) of a direction in degrees the wind blows from.</summary>
	public static int SectorOf(double degrees)
	{
		double d = degrees % 360.0;
		if (d < 0.0)
		{
			d += 360.0;
		}
		return (int)Math.Floor((d + 11.25) / 22.5) % 16;
	}

	/// <summary>The USDA plant hardiness zone ("1a" to "13b") for a mean annual lowest temperature in degrees Celsius: zones are 10 degrees Fahrenheit wide, halves 5, zone 1a starting below -60 F.</summary>
	public static string HardinessZone(double meanAnnualMinC)
	{
		if (double.IsNaN(meanAnnualMinC))
		{
			return "";
		}
		double f = meanAnnualMinC * 9.0 / 5.0 + 32.0;
		if (f < -60.0)
		{
			return "1a";
		}
		if (f >= 70.0)
		{
			return "13b";
		}
		double x = f + 60.0;
		int zone = (int)Math.Floor(x / 10.0) + 1;
		bool upper = (x - Math.Floor(x / 10.0) * 10.0) >= 5.0;
		return zone.ToString(CultureInfo.InvariantCulture) + (upper ? "b" : "a");
	}

	private static string Date(DateTime d)
	{
		return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	/// <summary>Works out the climate normals. A (month, year) counts only when at least 90 percent of its days have values; a year counts for the yearly figures only when at least 90 percent of its days do.</summary>
	public static ClimateNormals Compute(ClimateDaily d, double latitude, double baseTempC)
	{
		ClimateNormals c = new ClimateNormals { Latitude = latitude, BaseTempC = baseTempC, ElevationM = d.ElevationM };
		int n = d.Count;
		if (n == 0)
		{
			return c;
		}
		c.FirstYear = d.Dates[0].Year;
		c.LastYear = d.Dates[n - 1].Year;
		// per (year, month) sums
		Dictionary<int, MonthAcc> months = new Dictionary<int, MonthAcc>();
		Dictionary<int, YearAcc> years = new Dictionary<int, YearAcc>();
		double[] sector = new double[16];
		double[] sectorSpeed = new double[16];
		double sectorTotal = 0.0;
		for (int i = 0; i < n; i++)
		{
			DateTime dt = d.Dates[i];
			int ym = dt.Year * 12 + dt.Month - 1;
			if (!months.TryGetValue(ym, out MonthAcc m))
			{
				m = new MonthAcc { Days = DateTime.DaysInMonth(dt.Year, dt.Month) };
				months[ym] = m;
			}
			if (!years.TryGetValue(dt.Year, out YearAcc y))
			{
				y = new YearAcc { Days = DateTime.IsLeapYear(dt.Year) ? 366 : 365, MinTmin = double.PositiveInfinity };
				years[dt.Year] = y;
			}
			double tx = d.TmaxC[i];
			double tn = d.TminC[i];
			double pr = d.PrecipMm[i];
			double ws = d.WindMaxMs[i];
			double rad = d.RadiationMj[i];
			if (!double.IsNaN(tx) && !double.IsNaN(tn))
			{
				double tm = (tx + tn) * 0.5;
				m.TNum++;
				m.Tmax += tx;
				m.Tmin += tn;
				m.Tmean += tm;
				m.Hdd += Math.Max(0.0, baseTempC - tm);
				m.Cdd += Math.Max(0.0, tm - baseTempC);
				y.TNum++;
				if (tn < 0.0)
				{
					y.Frost++;
				}
				if (tx < 0.0)
				{
					y.Ice++;
				}
				if (tx >= 30.0)
				{
					y.Hot30++;
				}
				if (tx >= 35.0)
				{
					y.Hot35++;
				}
				if (tm >= 5.0)
				{
					y.Growing++;
				}
				if (tn < y.MinTmin)
				{
					y.MinTmin = tn;
				}
				if (!c.Hottest.Has || tx > c.Hottest.Value)
				{
					c.Hottest = new DatedValue { Value = tx, Date = Date(dt) };
				}
				if (!c.Coldest.Has || tn < c.Coldest.Value)
				{
					c.Coldest = new DatedValue { Value = tn, Date = Date(dt) };
				}
			}
			if (!double.IsNaN(pr))
			{
				m.PNum++;
				m.Precip += pr;
				if (pr >= 1.0)
				{
					m.Wet++;
					y.Wet++;
				}
				if (pr >= 20.0)
				{
					y.Heavy20++;
				}
				if (pr >= 50.0)
				{
					y.Heavy50++;
				}
				y.PNum++;
				if (!c.Wettest.Has || pr > c.Wettest.Value)
				{
					c.Wettest = new DatedValue { Value = pr, Date = Date(dt) };
				}
			}
			if (!double.IsNaN(ws))
			{
				m.WNum++;
				m.Wind += ws;
			}
			if (!double.IsNaN(d.GustMaxMs[i]) && (!c.Gustiest.Has || d.GustMaxMs[i] > c.Gustiest.Value))
			{
				c.Gustiest = new DatedValue { Value = d.GustMaxMs[i], Date = Date(dt) };
			}
			if (!double.IsNaN(rad))
			{
				m.RNum++;
				m.Rad += rad;
			}
			double dir = d.WindDirDeg[i];
			if (!double.IsNaN(dir) && !double.IsNaN(ws))
			{
				int s = SectorOf(dir);
				sector[s] += 1.0;
				sectorSpeed[s] += ws;
				sectorTotal += 1.0;
			}
		}
		// monthly normals
		for (int mo = 0; mo < 12; mo++)
		{
			double t1 = 0, t2 = 0, t3 = 0, p = 0, w = 0, hd = 0, cd = 0, ws2 = 0, r = 0;
			int tn2 = 0, pn = 0, wn = 0, rn = 0;
			foreach (KeyValuePair<int, MonthAcc> kv in months)
			{
				if (kv.Key % 12 != mo)
				{
					continue;
				}
				MonthAcc m = kv.Value;
				double need = Math.Ceiling(0.9 * m.Days);
				if (m.TNum >= need)
				{
					tn2++;
					t1 += m.Tmax / m.TNum;
					t2 += m.Tmin / m.TNum;
					t3 += m.Tmean / m.TNum;
					hd += m.Hdd / m.TNum * m.Days;
					cd += m.Cdd / m.TNum * m.Days;
				}
				if (m.PNum >= need)
				{
					pn++;
					p += m.Precip / m.PNum * m.Days;
					w += m.Wet / (double)m.PNum * m.Days;
				}
				if (m.WNum >= need)
				{
					wn++;
					ws2 += m.Wind / m.WNum;
				}
				if (m.RNum >= need)
				{
					rn++;
					r += m.Rad / m.RNum;
				}
			}
			if (tn2 > 0)
			{
				c.TmaxC[mo] = t1 / tn2;
				c.TminC[mo] = t2 / tn2;
				c.TmeanC[mo] = t3 / tn2;
				c.HeatingDegreeDays[mo] = hd / tn2;
				c.CoolingDegreeDays[mo] = cd / tn2;
			}
			if (pn > 0)
			{
				c.PrecipMm[mo] = p / pn;
				c.WetDays[mo] = w / pn;
			}
			if (wn > 0)
			{
				c.WindMs[mo] = ws2 / wn;
			}
			if (rn > 0)
			{
				c.SolarKwhM2Day[mo] = r / rn / 3.6;
			}
		}
		if (c.TmeanC.All((double v) => !double.IsNaN(v)))
		{
			c.MeanTempC = DaysWeightedMean(c.TmeanC);
			c.HeatingDegreeDaysYear = c.HeatingDegreeDays.Sum();
			c.CoolingDegreeDaysYear = c.CoolingDegreeDays.Sum();
		}
		if (c.PrecipMm.All((double v) => !double.IsNaN(v)))
		{
			c.PrecipAnnualMm = c.PrecipMm.Sum();
			c.WetDaysYear = c.WetDays.Sum();
		}
		if (c.SolarKwhM2Day.All((double v) => !double.IsNaN(v)))
		{
			double total = 0.0;
			for (int mo = 0; mo < 12; mo++)
			{
				total += c.SolarKwhM2Day[mo] * (mo == 1 ? 28.25 : DateTime.DaysInMonth(2001, mo + 1));
			}
			c.SolarKwhM2Year = total;
		}
		// yearly counts
		List<YearAcc> good = years.Values.Where((YearAcc y) => y.TNum >= Math.Ceiling(0.9 * y.Days)).ToList();
		c.Years = good.Count;
		if (good.Count > 0)
		{
			c.FrostDays = good.Average((YearAcc y) => (double)y.Frost);
			c.IceDays = good.Average((YearAcc y) => (double)y.Ice);
			c.HotDays30 = good.Average((YearAcc y) => (double)y.Hot30);
			c.HotDays35 = good.Average((YearAcc y) => (double)y.Hot35);
			c.GrowingDays = good.Average((YearAcc y) => (double)y.Growing);
			c.AnnualMinMeanC = good.Average((YearAcc y) => y.MinTmin);
			c.HardinessZone = HardinessZone(c.AnnualMinMeanC);
		}
		List<YearAcc> goodP = years.Values.Where((YearAcc y) => y.PNum >= Math.Ceiling(0.9 * y.Days)).ToList();
		if (goodP.Count > 0)
		{
			c.HeavyRainDays20 = goodP.Average((YearAcc y) => (double)y.Heavy20);
			c.HeavyRainDays50 = goodP.Average((YearAcc y) => (double)y.Heavy50);
		}
		// wind rose
		if (sectorTotal > 0.0)
		{
			int best = 0;
			for (int s = 0; s < 16; s++)
			{
				c.WindRose[s] = sector[s] / sectorTotal;
				c.WindRoseSpeed[s] = sector[s] > 0.0 ? sectorSpeed[s] / sector[s] : double.NaN;
				if (sector[s] > sector[best])
				{
					best = s;
				}
			}
			c.PrevailingSector = best;
		}
		// climate zone
		if (c.TmeanC.All((double v) => !double.IsNaN(v)) && c.PrecipMm.All((double v) => !double.IsNaN(v)))
		{
			c.Koppen = Terra.Flora.Koppen.Classify(c.TmeanC, c.PrecipMm, latitude);
		}
		return c;
	}

	private static double DaysWeightedMean(double[] monthly)
	{
		double s = 0.0;
		double w = 0.0;
		for (int i = 0; i < 12; i++)
		{
			double days = i == 1 ? 28.25 : DateTime.DaysInMonth(2001, i + 1);
			s += monthly[i] * days;
			w += days;
		}
		return s / w;
	}

	private sealed class MonthAcc
	{
		public int Days;

		public int TNum, PNum, WNum, RNum, Wet;

		public double Tmax, Tmin, Tmean, Hdd, Cdd, Precip, Wind, Rad;
	}

	private sealed class YearAcc
	{
		public int Days;

		public int TNum, PNum, Frost, Ice, Hot30, Hot35, Growing, Wet, Heavy20, Heavy50;

		public double MinTmin;
	}
}
