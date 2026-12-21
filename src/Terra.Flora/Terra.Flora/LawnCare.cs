using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Flora;

public enum IrrigationSystem
{
	None,
	Hose,
	Sprinkler,
	Drip,
	Smart
}

/// <summary>Monthly climate normals of a place (12 values each).</summary>
public sealed class MonthlyClimate
{
	public double[] TminC;

	public double[] TmaxC;

	public double[] PrecipMm;

	public double Latitude;

	public string Zone;

	public double[] TmeanC => Enumerable.Range(0, 12).Select((int i) => (TminC[i] + TmaxC[i]) * 0.5).ToArray();

	public string Validate()
	{
		if (TminC == null || TmaxC == null || PrecipMm == null || TminC.Length != 12 || TmaxC.Length != 12 || PrecipMm.Length != 12)
		{
			return "12 monthly values are needed for each series";
		}
		for (int i = 0; i < 12; i++)
		{
			if (!FM.Finite(TminC[i]) || !FM.Finite(TmaxC[i]) || !FM.Finite(PrecipMm[i]))
			{
				return "a monthly value is not a number";
			}
			if (TmaxC[i] < TminC[i])
			{
				return "a monthly maximum is below the minimum";
			}
			if (PrecipMm[i] < 0)
			{
				return "a monthly precipitation is negative";
			}
		}
		if (Math.Abs(Latitude) > 90)
		{
			return "latitude outside -90..90";
		}
		return null;
	}
}

/// <summary>Representative monthly normals per Koppen zone, used when no measured normals are supplied. Approximate by construction: the Env module's site data replaces them when available.</summary>
public static class ClimatePresets
{
	private sealed class Row
	{
		public double Mat;

		public double Amp;

		public double Map;

		public double K;

		public int PeakMonth;

		public double Diurnal;

		public Row(double mat, double amp, double map, double k, int peak, double diurnal)
		{
			Mat = mat;
			Amp = amp;
			Map = map;
			K = k;
			PeakMonth = peak;
			Diurnal = diurnal;
		}
	}

	// peak = month index (0 = January, northern frame) where rain peaks; k = seasonality 0..0.99
	private static readonly Dictionary<string, Row> Rows = new Dictionary<string, Row>(StringComparer.Ordinal)
	{
		["Af"] = new Row(26, 1.2, 2600, 0.15, 0, 7),
		["Am"] = new Row(26.5, 2.0, 2400, 0.80, 6, 8),
		["Aw"] = new Row(26, 3.0, 1200, 0.98, 6, 10),
		["BWh"] = new Row(25, 9, 70, 0.30, 0, 14),
		["BWk"] = new Row(13, 12, 110, 0.30, 0, 14),
		["BSh"] = new Row(22, 7, 420, 0.80, 6, 11),
		["BSk"] = new Row(10, 13, 300, 0.40, 5, 13),
		["Csa"] = new Row(17, 8.5, 620, 0.85, 0, 10),
		["Csb"] = new Row(13.5, 5.5, 750, 0.85, 0, 9),
		["Cwa"] = new Row(19, 8, 1100, 0.95, 6, 10),
		["Cwb"] = new Row(16, 4.5, 1150, 0.95, 6, 11),
		["Cfa"] = new Row(16.5, 10, 1250, 0.15, 6, 10),
		["Cfb"] = new Row(10.5, 7.5, 750, 0.15, 11, 8),
		["Cfc"] = new Row(6, 5, 1100, 0.15, 11, 6),
		["Dfa"] = new Row(10, 16, 850, 0.15, 6, 11),
		["Dfb"] = new Row(5, 14, 650, 0.15, 6, 10),
		["Dfc"] = new Row(-3, 15, 500, 0.15, 6, 10),
		["Dwa"] = new Row(8, 18, 600, 0.90, 6, 11),
		["ET"] = new Row(-5, 7, 350, 0.15, 6, 6)
	};

	public static IEnumerable<string> Zones => Rows.Keys;

	public static bool Has(string zone)
	{
		return zone != null && Rows.ContainsKey(zone);
	}

	/// <summary>The classes the table has no row for, each with the preset of the nearest class of the same climate family (an approximation, said as such): they are valid Koppen classes, so they are not "unknown".</summary>
	private static readonly Dictionary<string, string> NearestPreset = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["Csc"] = "Csb", ["Cwc"] = "Cwb", ["Dsa"] = "Dfa", ["Dsb"] = "Dfb", ["Dsc"] = "Dfc", ["Dsd"] = "Dfc", ["Dwb"] = "Dwa", ["Dwc"] = "Dfc", ["Dwd"] = "Dfc", ["Dfd"] = "Dfc", ["EF"] = "ET"
	};

	/// <summary>
	/// Monthly normals for a zone at a latitude (the hemisphere flips the seasons). A valid Koppen class without a row of its own takes the row of the nearest class of its family. A zone that is not a Koppen class
	/// ("" included) is refused with E1211: no climate is guessed from the latitude (fix round Q).
	/// </summary>
	public static MonthlyClimate ForZone(string zone, double latitude)
	{
		string z = Has(zone) ? zone : ((zone != null && NearestPreset.TryGetValue(zone, out string near)) ? near : null);
		if (z == null)
		{
			throw FloraErrors.Of(FloraMessages.ClimateUnknown(zone, latitude));
		}
		Row r = Rows[z];
		MonthlyClimate c = new MonthlyClimate();
		c.Latitude = latitude;
		c.Zone = zone;   // the class asked for; a class without a row of its own is described by the row of its nearest class
		c.TminC = new double[12];
		c.TmaxC = new double[12];
		c.PrecipMm = new double[12];
		int shift = (latitude < 0) ? 6 : 0;
		double[] w = new double[12];
		double ws = 0;
		for (int m = 0; m < 12; m++)
		{
			int mm = (m + shift) % 12;
			double mean = r.Mat - r.Amp * Math.Cos(2.0 * Math.PI * (mm + 0.5) / 12.0);
			if (z == "Dfa" || z == "Dfb" || z == "Dfc" || z == "Dwa")
			{
				mean = r.Mat - r.Amp * Math.Cos(2.0 * Math.PI * (mm + 0.5) / 12.0);
			}
			c.TminC[m] = Math.Round(mean - r.Diurnal * 0.5, 2);
			c.TmaxC[m] = Math.Round(mean + r.Diurnal * 0.5, 2);
			w[m] = 1.0 + r.K * Math.Cos(2.0 * Math.PI * (mm - r.PeakMonth) / 12.0);
			ws += w[m];
		}
		for (int m = 0; m < 12; m++)
		{
			c.PrecipMm[m] = Math.Round(r.Map * w[m] / ws, 1);
		}
		return c;
	}
}

public static class Hydro
{
	/// <summary>Extraterrestrial radiation Ra in MJ/m2/day for a latitude (degrees) and day of year (FAO-56 equation 21).</summary>
	public static double ExtraterrestrialRadiation(double latitudeDeg, int dayOfYear)
	{
		double phi = latitudeDeg * FM.Deg;
		double dr = 1.0 + 0.033 * Math.Cos(2.0 * Math.PI * dayOfYear / 365.0);
		double delta = 0.409 * Math.Sin(2.0 * Math.PI * dayOfYear / 365.0 - 1.39);
		double x = -Math.Tan(phi) * Math.Tan(delta);
		double ws = Math.Acos(FM.Clamp(x, -1.0, 1.0));
		double ra = (24.0 * 60.0 / Math.PI) * 0.0820 * dr * (ws * Math.Sin(phi) * Math.Sin(delta) + Math.Cos(phi) * Math.Cos(delta) * Math.Sin(ws));
		return Math.Max(0.0, ra);
	}

	/// <summary>Hargreaves-Samani reference evapotranspiration in mm/day.</summary>
	public static double Et0Hargreaves(double tmin, double tmax, double latitudeDeg, int dayOfYear)
	{
		double tmean = (tmin + tmax) * 0.5;
		double range = Math.Max(0.0, tmax - tmin);
		double ra = ExtraterrestrialRadiation(latitudeDeg, dayOfYear) * 0.408;
		return Math.Max(0.0, 0.0023 * (tmean + 17.8) * Math.Sqrt(range) * ra);
	}

	/// <summary>USDA SCS effective rainfall of a month, mm.</summary>
	public static double EffectiveRain(double monthlyMm)
	{
		if (monthlyMm <= 0)
		{
			return 0;
		}
		return (monthlyMm <= 250.0) ? monthlyMm * (125.0 - 0.2 * monthlyMm) / 125.0 : 125.0 + 0.1 * monthlyMm;
	}

	public static double Efficiency(IrrigationSystem s)
	{
		switch (s)
		{
			case IrrigationSystem.Hose:
				return 0.60;
			case IrrigationSystem.Sprinkler:
				return 0.75;
			case IrrigationSystem.Drip:
				return 0.90;
			case IrrigationSystem.Smart:
				return 0.85;
			default:
				return 0.0;
		}
	}
}

/// <summary>Care settings of a lawn.</summary>
public sealed class CareSettings
{
	/// <summary>Cutting height in millimetres.</summary>
	public double MowHeightMm = 40.0;

	public IrrigationSystem Irrigation = IrrigationSystem.None;

	/// <summary>Share of the water need that the irrigation tries to cover (0..1); 1 = keep the lawn fully green.</summary>
	public double IrrigationTarget = 0.8;

	/// <summary>Cut when the grass has grown by this fraction of the cutting height (the one-third rule).</summary>
	public double OneThirdRule = 1.0 / 3.0;
}

public sealed class LawnMonth
{
	public int Month;

	public double MeanTempC;

	public double PrecipMm;

	public double Et0Mm;

	public double EtcMm;

	public double EffectiveRainMm;

	/// <summary>Net irrigation delivered to the grass, mm.</summary>
	public double IrrigationNetMm;

	/// <summary>Water drawn from the supply (net / efficiency), mm = litres per m2.</summary>
	public double IrrigationGrossMm;

	/// <summary>0..1 temperature suitability.</summary>
	public double TempFactor;

	/// <summary>0..1 water suitability.</summary>
	public double WaterFactor;

	/// <summary>0 = dormant / dried, 1 = lush.</summary>
	public double Greenness;

	public double GrowthMm;

	public double MowingsPerMonth;
}

public sealed class LawnPlan
{
	public List<LawnMonth> Months = new List<LawnMonth>();

	public double AnnualIrrigationGrossMm => Months.Sum((LawnMonth m) => m.IrrigationGrossMm);

	public double AnnualMowings => Months.Sum((LawnMonth m) => m.MowingsPerMonth);

	public double AnnualDeficitMm => Months.Sum((LawnMonth m) => Math.Max(0, m.EtcMm - m.EffectiveRainMm));

	/// <summary>Cubic metres of water per year for an area.</summary>
	public double AnnualWaterM3(double areaM2)
	{
		return AnnualIrrigationGrossMm * areaM2 / 1000.0;
	}
}

public static class LawnCare
{
	private static readonly int[] MidDay = new int[] { 15, 46, 74, 105, 135, 166, 196, 227, 258, 288, 319, 349 };

	private static readonly int[] DaysIn = new int[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

	public static double TempFactor(GrassSpecies g, double meanC)
	{
		// trapezoid: zero 10 degrees below the optimum band (cool) / 12 (warm), full inside the band, zero 14 above it
		double below = (g.Season == GrassSeason.Warm) ? 14.0 : 11.0;
		double above = (g.Season == GrassSeason.Warm) ? 10.0 : 14.0;
		if (meanC < g.OptLow)
		{
			return FM.Clamp01(1.0 - (g.OptLow - meanC) / below);
		}
		if (meanC > g.OptHigh)
		{
			return FM.Clamp01(1.0 - (meanC - g.OptHigh) / above);
		}
		return 1.0;
	}

	/// <summary>Monthly water balance, greenness and mowing plan for a mixture under a climate and care settings.</summary>
	public static LawnPlan Plan(LawnMix mix, MonthlyClimate climate, CareSettings care)
	{
		string bad = mix.Validate();
		if (bad != null)
		{
			throw new ArgumentException("invalid lawn mixture: " + bad);
		}
		bad = climate.Validate();
		if (bad != null)
		{
			throw new ArgumentException("invalid climate: " + bad);
		}
		bool south = climate.Latitude < 0;
		double kc = mix.Weighted((GrassSpecies g) => g.Kc);
		double drought = mix.Weighted((GrassSpecies g) => g.Drought);
		double peak = mix.Weighted((GrassSpecies g) => g.PeakGrowthMmWeek);
		double eff = Hydro.Efficiency(care.Irrigation);
		LawnPlan plan = new LawnPlan();
		for (int m = 0; m < 12; m++)
		{
			LawnMonth lm = new LawnMonth();
			lm.Month = m + 1;
			double tmin = climate.TminC[m];
			double tmax = climate.TmaxC[m];
			lm.MeanTempC = (tmin + tmax) * 0.5;
			lm.PrecipMm = climate.PrecipMm[m];
			lm.Et0Mm = Hydro.Et0Hargreaves(tmin, tmax, climate.Latitude, MidDay[m]) * DaysIn[m];
			// taller grass transpires a little more: +/- 6 percent over 25..100 mm
			double heightFactor = 1.0 + 0.06 * FM.Clamp((care.MowHeightMm - 50.0) / 50.0, -0.5, 1.0);
			lm.EtcMm = lm.Et0Mm * kc * heightFactor;
			lm.EffectiveRainMm = Math.Min(Hydro.EffectiveRain(lm.PrecipMm), lm.EtcMm);
			double need = Math.Max(0.0, lm.EtcMm - lm.EffectiveRainMm);
			double netIrr = 0;
			if (care.Irrigation != IrrigationSystem.None && lm.MeanTempC > 3.0)
			{
				netIrr = need * FM.Clamp01(care.IrrigationTarget);
			}
			lm.IrrigationNetMm = netIrr;
			lm.IrrigationGrossMm = eff > 0 ? netIrr / eff : 0.0;
			double supplied = lm.EffectiveRainMm + netIrr;
			double ratio = lm.EtcMm <= 1e-9 ? 1.0 : FM.Clamp01(supplied / lm.EtcMm);
			lm.WaterFactor = 1.0 - (1.0 - ratio) * (1.0 - 0.6 * drought);
			lm.TempFactor = mix.Weighted((GrassSpecies g) => TempFactor(g, lm.MeanTempC));
			lm.Greenness = FM.Clamp01(lm.TempFactor * lm.WaterFactor);
			double weeks = DaysIn[m] / 7.0;
			lm.GrowthMm = peak * lm.TempFactor * lm.WaterFactor * weeks;
			double step = Math.Max(5.0, care.MowHeightMm * care.OneThirdRule);
			lm.MowingsPerMonth = lm.GrowthMm / step;
			plan.Months.Add(lm);
		}
		return plan;
	}

	/// <summary>Greenness (0..1) on a date, interpolated between month mid-points of the plan.</summary>
	public static double GreennessOn(LawnPlan plan, DateTime date)
	{
		int d = date.DayOfYear;
		int m = 11;
		for (int i = 0; i < 12; i++)
		{
			if (d >= MidDay[i])
			{
				m = i;
			}
		}
		int m2 = (m + 1) % 12;
		double span = (m2 == 0) ? (365 - MidDay[11] + MidDay[0]) : (MidDay[m2] - MidDay[m]);
		double off = d - MidDay[m];
		if (off < 0)
		{
			off += 365;
		}
		double t = FM.Clamp01(off / span);
		return FM.Lerp(plan.Months[m].Greenness, plan.Months[m2].Greenness, t);
	}
}
