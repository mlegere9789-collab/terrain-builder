using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

/// <summary>Model units: the flora library works in metres; the Rhino shell converts with these factors. The table is keyed by the names of Rhino's UnitSystem values so the library does not need RhinoCommon.</summary>
public static class FloraUnits
{
	private static readonly Dictionary<string, double> Metres = new Dictionary<string, double>(StringComparer.Ordinal)
	{
		["Angstroms"] = 1e-10,
		["Nanometers"] = 1e-9,
		["Microns"] = 1e-6,
		["Millimeters"] = 1e-3,
		["Centimeters"] = 1e-2,
		["Decimeters"] = 1e-1,
		["Meters"] = 1.0,
		["Dekameters"] = 10.0,
		["Hectometers"] = 100.0,
		["Kilometers"] = 1000.0,
		["Megameters"] = 1e6,
		["Gigameters"] = 1e9,
		["Microinches"] = 2.54e-8,
		["Mils"] = 2.54e-5,
		["Inches"] = 0.0254,
		["Feet"] = 0.3048,
		["Yards"] = 0.9144,
		["Miles"] = 1609.344,
		["PrinterPoints"] = 0.0254 / 72.0,
		["PrinterPicas"] = 0.0254 / 6.0,
		["NauticalMiles"] = 1852.0,
		["AstronomicalUnits"] = 149597870700.0,
		["LightYears"] = 9460730472580800.0,
		["Parsecs"] = 30856775814913673.0,
		["UsSurveyFeet"] = 1200.0 / 3937.0,
		["UsSurveyInches"] = 100.0 / 3937.0,
		["UsSurveyYards"] = 3600.0 / 3937.0,
		["UsSurveyMiles"] = 6336000.0 / 3937.0
	};

	/// <summary>Metres in one model unit, for the name of a Rhino unit system; throws for "None" and unknown names (the caller then asks the user to set document units).</summary>
	public static double MetresPerUnit(string unitSystemName)
	{
		double m;
		if (unitSystemName != null && Metres.TryGetValue(unitSystemName, out m))
		{
			return m;
		}
		throw new ArgumentException("document units \"" + unitSystemName + "\" have no length (set the model units in Document Properties first)");
	}

	/// <summary>
	/// Model units in one metre for a document whose unit system is Rhino's "custom units" (QC-4 m-4): the scale comes from the document (<paramref name="readOk"/> says it was read, <paramref name="metresPerCustomUnit"/> is
	/// the value). A scale that could not be read, or is zero, negative or not a number, is NOT taken as metres silently: 1 is returned and <paramref name="assumed"/> is true, so that the caller says "metres assumed".
	/// </summary>
	public static double UnitsPerMetreOfCustom(bool readOk, double metresPerCustomUnit, out bool assumed)
	{
		assumed = false;
		if (readOk && metresPerCustomUnit > 0.0 && !double.IsInfinity(metresPerCustomUnit) && !double.IsNaN(metresPerCustomUnit))
		{
			return 1.0 / metresPerCustomUnit;
		}
		assumed = true;
		return 1.0;
	}

	public static bool Known(string unitSystemName)
	{
		return unitSystemName != null && Metres.ContainsKey(unitSystemName);
	}

	public static IEnumerable<string> Names => Metres.Keys;
}

/// <summary>Where on Earth a model is: decides the hemisphere, the season and the climate.</summary>
public static class FloraSite
{
	/// <summary>Chooses the latitude to use: an explicit setting wins, then the model's own location, then the document's earth anchor point (when it is not the 0,0 default); NaN when unknown (the dialog then asks).</summary>
	public static double Latitude(double settingLatitude, double modelLatitude, double anchorLatitude, double anchorLongitude)
	{
		if (FM.Finite(settingLatitude) && Math.Abs(settingLatitude) <= 90)
		{
			return settingLatitude;
		}
		if (FM.Finite(modelLatitude) && Math.Abs(modelLatitude) <= 90)
		{
			return modelLatitude;
		}
		if (FM.Finite(anchorLatitude) && FM.Finite(anchorLongitude) && Math.Abs(anchorLatitude) <= 90 && !(anchorLatitude == 0.0 && anchorLongitude == 0.0))
		{
			return anchorLatitude;
		}
		return double.NaN;
	}

	/// <summary>Chooses the longitude to use, the way <see cref="Latitude"/> chooses the latitude: the model's own location, then the document's earth anchor point (when it is not the 0,0 default); NaN when unknown.</summary>
	public static double Longitude(double settingLongitude, double modelLongitude, double anchorLongitude, double anchorLatitude)
	{
		if (FM.Finite(settingLongitude) && Math.Abs(settingLongitude) <= 360)
		{
			return settingLongitude;
		}
		if (FM.Finite(modelLongitude) && Math.Abs(modelLongitude) <= 360)
		{
			return modelLongitude;
		}
		if (FM.Finite(anchorLatitude) && FM.Finite(anchorLongitude) && Math.Abs(anchorLongitude) <= 360 && !(anchorLatitude == 0.0 && anchorLongitude == 0.0))
		{
			return anchorLongitude;
		}
		return double.NaN;
	}

	/// <summary>
	/// The climate zone to use: the explicit one when valid, else the class of the place from the world map (latitude and longitude); "" (unknown) when there is neither a zone nor a place on land.
	/// Nothing is assumed: with no longitude the answer is unknown and the caller asks for a zone (fix round Q).
	/// </summary>
	public static string Zone(string explicitZone, double latitude, double longitude = double.NaN)
	{
		if (!string.IsNullOrEmpty(explicitZone) && Koppen.IsValid(explicitZone))
		{
			return explicitZone;
		}
		return Koppen.ZoneAt(latitude, longitude);
	}

	public static bool ZoneWasGuessed(string explicitZone)
	{
		return string.IsNullOrEmpty(explicitZone) || !Koppen.IsValid(explicitZone);
	}
}

/// <summary>Sizes of the flora dialogs, clamped to the screen so they fit a 1366x768 laptop at 150 percent scaling.</summary>
public static class FloraDialogLayout
{
	public const int MinWidth = 560;

	public const int MinHeight = 420;

	public const int DefaultWidth = 880;

	public const int DefaultHeight = 700;

	/// <summary>Window rectangle for a screen of the given pixel size and scale factor (1.5 = 150 percent).</summary>
	public static WindowPlacement.Rect Compute(double screenWidthPx, double screenHeightPx, double scale)
	{
		double s = scale <= 0 ? 1.0 : scale;
		double w = screenWidthPx / s;
		double h = screenHeightPx / s;
		return WindowPlacement.Compute(null, 0, 0, w, h, MinWidth, MinHeight, DefaultWidth, DefaultHeight);
	}
}

/// <summary>Text shown for species and plans, built from the language tables so the French and English dialogs agree.</summary>
public static class FloraText
{
	public static string T(string key)
	{
		return Localization.T(key);
	}

	public static string F(string key, params object[] args)
	{
		string[] a = args.Select((object o) => o is double ? ((double)o).ToString("0.##", CultureInfo.InvariantCulture) : Convert.ToString(o, CultureInfo.InvariantCulture)).ToArray();
		return string.Format(CultureInfo.InvariantCulture, Localization.T(key), a.Cast<object>().ToArray());
	}

	public static string SpeciesInfo(TreeSpecies s)
	{
		return F("flora.species.info", s.HeightMin, s.HeightMax, s.HeightTypical, s.Origin);
	}

	public static string Suitability(TreeSpecies s, string zone)
	{
		switch (SpeciesAdvisor.Rate(s, zone))
		{
			case Terra.Flora.Suitability.Native:
				return T("flora.species.suited");
			case Terra.Flora.Suitability.Related:
				return T("flora.species.related");
			default:
				return T("flora.species.unsuited");
		}
	}

	public static string MonthName(int month1to12)
	{
		return T("flora.month." + month1to12.ToString(CultureInfo.InvariantCulture));
	}

	/// <summary>One line per month for the yearly plan table.</summary>
	public static List<string[]> PlanRows(LawnPlan plan)
	{
		List<string[]> rows = new List<string[]>();
		foreach (LawnMonth m in plan.Months)
		{
			rows.Add(new string[]
			{
				MonthName(m.Month),
				m.PrecipMm.ToString("0", CultureInfo.InvariantCulture),
				Math.Max(0.0, m.EtcMm - m.EffectiveRainMm).ToString("0", CultureInfo.InvariantCulture),
				m.IrrigationGrossMm.ToString("0", CultureInfo.InvariantCulture),
				(m.Greenness * 100.0).ToString("0", CultureInfo.InvariantCulture) + " %",
				m.MowingsPerMonth.ToString("0.0", CultureInfo.InvariantCulture)
			});
		}
		return rows;
	}

	public static string[] PlanHeader()
	{
		return new string[] { T("flora.plan.month"), T("flora.plan.rain"), T("flora.plan.need"), T("flora.plan.supply"), T("flora.plan.green.col"), T("flora.plan.mow.col") };
	}

	public static string SeedText(LawnResultSeed seed)
	{
		return string.Join(", ", seed.Items.Select((KeyValuePair<string, double> kv) => GrassLibrary.Get(kv.Key).Name(Localization.French) + " " + kv.Value.ToString("0.##", CultureInfo.InvariantCulture) + " kg"));
	}
}

/// <summary>Small adapter so SeedText can be fed from a lawn result or from a plain list.</summary>
public sealed class LawnResultSeed
{
	public List<KeyValuePair<string, double>> Items;

	public LawnResultSeed(List<KeyValuePair<string, double>> items)
	{
		Items = items;
	}
}
