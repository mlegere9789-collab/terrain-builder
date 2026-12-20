using System;
using System.Globalization;

namespace Terra.Core;

public static class GapWording
{
	public static string Percent(double fraction, bool french)
	{
		double num = Math.Max(0.0, fraction) * 100.0;
		double num2 = ((num >= 10.0) ? Math.Round(num, 0, MidpointRounding.AwayFromZero) : Math.Max(0.1, Math.Round(num, 1, MidpointRounding.AwayFromZero)));
		string text = num2.ToString((num2 == Math.Floor(num2)) ? "0" : "0.#", CultureInfo.InvariantCulture);
		if (!french)
		{
			return text;
		}
		return text.Replace('.', ',');
	}

	public static string WillFill(double fraction, bool french)
	{
		if (!french)
		{
			return Percent(fraction, french: false) + "% of your area has no data. It will be filled by interpolation and shown on its own layer.";
		}
		return Percent(fraction, french: true) + " % de votre zone n'a pas de données. Elle sera comblée par interpolation et affichée sur son propre calque.";
	}

	public static string WasFilled(double fraction, bool french)
	{
		if (!french)
		{
			return Percent(fraction, french: false) + "% of your area had no data. It was filled by interpolation and is shown on its own layer.";
		}
		return Percent(fraction, french: true) + " % de votre zone n'avait pas de données. Elle a été comblée par interpolation et est affichée sur son propre calque.";
	}

	public static string KeepsHoles(double fraction, bool french)
	{
		if (!french)
		{
			return Percent(fraction, french: false) + "% of your area has no data. The exact grid keeps those places as holes.";
		}
		return Percent(fraction, french: true) + " % de votre zone n'a pas de données. La grille exacte garde ces endroits comme des trous.";
	}

	public static string TooLarge(double fraction, double acrossMetres, bool french)
	{
		string text = AcrossText(acrossMetres, french);
		if (!french)
		{
			return Percent(fraction, french: false) + "% of your area has no data, and the largest hole is about " + text + " across. Terrain cannot be invented over holes that large. Choose a smaller area, or keep the holes.";
		}
		return Percent(fraction, french: true) + " % de votre zone n'a pas de données, et le plus grand trou fait environ " + text + " de large. Le terrain ne peut pas être inventé sur des trous aussi grands. Choisissez une zone plus petite ou gardez les trous.";
	}

	public static string AcrossText(double metres, bool french)
	{
		if (metres >= 1000.0)
		{
			return N(Math.Round(metres / 1000.0, 1, MidpointRounding.AwayFromZero), "0.#") + " km";
		}
		if (metres >= 100.0)
		{
			return N(Math.Round(metres / 10.0, 0, MidpointRounding.AwayFromZero) * 10.0, "0") + " m";
		}
		return N(Math.Max(1.0, Math.Round(metres, 0, MidpointRounding.AwayFromZero)), "0") + " m";
		string N(double v, string f)
		{
			string text = v.ToString(f, CultureInfo.InvariantCulture);
			if (!french)
			{
				return text;
			}
			return text.Replace('.', ',');
		}
	}
}
