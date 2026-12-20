using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Core;

public static class ResultSize
{
	public readonly record struct UnitInfo(string Name, double PerMetre, string Short, bool Imperial);

	private static readonly Dictionary<string, UnitInfo> Units = new Dictionary<string, UnitInfo>(StringComparer.OrdinalIgnoreCase)
	{
		["Meters"] = new UnitInfo("Meters", 1.0, "m", Imperial: false),
		["Millimeters"] = new UnitInfo("Millimeters", 1000.0, "mm", Imperial: false),
		["Centimeters"] = new UnitInfo("Centimeters", 100.0, "cm", Imperial: false),
		["Kilometers"] = new UnitInfo("Kilometers", 0.001, "km", Imperial: false),
		["Feet"] = new UnitInfo("Feet", 3.280839895013123, "ft", Imperial: true),
		["Inches"] = new UnitInfo("Inches", 39.37007874015748, "in", Imperial: true),
		["Yards"] = new UnitInfo("Yards", 1.0936132983377078, "yd", Imperial: true),
		["Miles"] = new UnitInfo("Miles", 0.0006213711922373339, "mi", Imperial: true)
	};

	public static UnitInfo UnitOf(string? rhinoUnitName)
	{
		if (rhinoUnitName == null || !Units.TryGetValue(rhinoUnitName.Trim(), out var value))
		{
			return Units["Meters"];
		}
		return value;
	}

	private static string Group(double v, bool french)
	{
		string text = Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("#,0", CultureInfo.InvariantCulture);
		if (!french)
		{
			return text;
		}
		return text.Replace(",", "\u00a0");
	}

	private static string Round(double v, bool french)
	{
		double num = ((v >= 100.0) ? (Math.Round(v / Math.Pow(10.0, Math.Floor(Math.Log10(v)) - 1.0), MidpointRounding.AwayFromZero) * Math.Pow(10.0, Math.Floor(Math.Log10(v)) - 1.0)) : ((v >= 10.0) ? Math.Round(v, 0, MidpointRounding.AwayFromZero) : Math.Round(v, 1, MidpointRounding.AwayFromZero)));
		if (num >= 100.0 || num >= 10.0)
		{
			return Group(num, french);
		}
		string text = num.ToString("0.#", CultureInfo.InvariantCulture);
		if (!french)
		{
			return text;
		}
		return text.Replace('.', ',');
	}

	public static string Ground(double widthM, double heightM, string? rhinoUnitName, bool french)
	{
		if (!(widthM > 0.0) || !(heightM > 0.0) || !Compat.IsFinite(widthM) || !Compat.IsFinite(heightM))
		{
			return "";
		}
		UnitInfo unitInfo = UnitOf(rhinoUnitName);
		double num = Math.Max(widthM, heightM);
		string text;
		double num2;
		if (unitInfo.Imperial)
		{
			if (num >= 2414.016)
			{
				text = "mi";
				num2 = 0.0006213711922373339;
			}
			else
			{
				text = "ft";
				num2 = 3.280839895013123;
			}
		}
		else if (num >= 2000.0)
		{
			text = "km";
			num2 = 0.001;
		}
		else
		{
			text = "m";
			num2 = 1.0;
		}
		string text2 = Round(widthM * num2, french);
		string text3 = Round(heightM * num2, french);
		return (french ? "environ " : "about ") + text2 + " " + text + " x " + text3 + " " + text;
	}

	public static string Sentence(double widthM, double heightM, string? rhinoUnitName, double modelPerMetre, bool french)
	{
		string text = Ground(widthM, heightM, rhinoUnitName, french);
		if (text.Length == 0)
		{
			return "";
		}
		string text2 = (french ? "Taille sur le terrain : " : "Size on the ground: ") + text + ".";
		UnitInfo unitInfo = UnitOf(rhinoUnitName);
		if (modelPerMetre > 0.0 && Compat.IsFinite(modelPerMetre) && Math.Abs(modelPerMetre / unitInfo.PerMetre - 1.0) > 0.01)
		{
			string text3 = Round(widthM * modelPerMetre, french);
			string text4 = Round(heightM * modelPerMetre, french);
			text2 = text2 + (french ? " Dans le document : " : " In the document it is ") + text3 + " " + unitInfo.Short + " x " + text4 + " " + unitInfo.Short + ".";
		}
		return text2;
	}
}
