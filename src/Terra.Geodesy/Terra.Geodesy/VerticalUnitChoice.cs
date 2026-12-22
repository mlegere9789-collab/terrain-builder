using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Geodesy;

/// <summary>
/// The unit a person names for the HEIGHTS of data whose coordinate system does not say (FixZ): metres, US survey feet, international feet. Empty means "the same unit as the horizontal system", which is what the product
/// has always done, and is shown as the default so that nothing is converted without it being said. The ids are the ones of <c>--vertical-unit</c> and of <c>JobSource.VerticalUnit</c>.
/// </summary>
/// <param name="Id">"m", "usft" or "ft".</param>
/// <param name="MetresPerUnit">Metres per unit of height.</param>
public sealed record VerticalUnitChoice(string Id, double? MetresPerUnit)
{
	/// <summary>Metres per US survey foot (1200/3937).</summary>
	public const double UsSurveyFoot = 1200.0 / 3937.0;

	/// <summary>Metres per international foot.</summary>
	public const double InternationalFoot = 0.3048;

	/// <summary>The three units, in the order of the list of the wizard.</summary>
	public static IReadOnlyList<VerticalUnitChoice> All { get; } = new[]
	{
		new VerticalUnitChoice("m", 1.0),
		new VerticalUnitChoice("usft", UsSurveyFoot),
		new VerticalUnitChoice("ft", InternationalFoot)
	};

	/// <summary>Reads "m", "metre", "meter", "metres", "usft", "us-ft", "ftus", "us survey foot", "ft", "foot", "feet", "ifoot", "international foot" (any case). Empty or any other text is not a unit.</summary>
	public static bool TryParse(string? text, out VerticalUnitChoice choice)
	{
		choice = new VerticalUnitChoice("", null);
		string t = (text ?? "").Trim().ToLowerInvariant().Replace("_", "-").Replace(" ", "-");
		switch (t)
		{
		case "m":
		case "metre":
		case "metres":
		case "meter":
		case "meters":
			choice = All[0];
			return true;
		case "usft":
		case "us-ft":
		case "ftus":
		case "ft-us":
		case "us-survey-foot":
		case "us-survey-feet":
		case "us-foot":
		case "us-feet":
			choice = All[1];
			return true;
		case "ft":
		case "foot":
		case "feet":
		case "ifoot":
		case "ift":
		case "intl-ft":
		case "international-foot":
		case "international-feet":
			choice = All[2];
			return true;
		default:
			return false;
		}
	}

	/// <summary>The id to store for a text that was typed ("" when it is not a unit).</summary>
	public static string Normalise(string? text)
	{
		return TryParse(text, out VerticalUnitChoice c) ? c.Id : "";
	}

	/// <summary>The words that name the unit in the language asked ("metres", "US survey feet (0.3048006 m)", "feet (0.3048 m)").</summary>
	public static string Describe(string id, bool french)
	{
		switch (id)
		{
		case "m":
			return french ? "mètres" : "metres";
		case "usft":
			return french ? "pieds US (survey, 0,3048006 m)" : "US survey feet (0.3048006 m)";
		case "ft":
			return french ? "pieds internationaux (0,3048 m)" : "international feet (0.3048 m)";
		default:
			return french ? "la même unité que le plan" : "the same unit as the horizontal system";
		}
	}

	/// <summary>The unit that the horizontal system of a registry code implies for the heights, with the horizontal unit's words: "usft" for a system in US survey feet, "ft" for international feet, "m" otherwise ("" for an unknown system).</summary>
	public static string DefaultFor(string? horizontalCrs)
	{
		if (string.IsNullOrWhiteSpace(horizontalCrs) || ModelCrs.TryResolve(horizontalCrs) == null)
		{
			return "";
		}
		double h = LengthUnits.FactorsOf(horizontalCrs).Horizontal;
		if (Math.Abs(h - UsSurveyFoot) < 1E-9)
		{
			return "usft";
		}
		if (Math.Abs(h - InternationalFoot) < 1E-9)
		{
			return "ft";
		}
		return Math.Abs(h - 1.0) < 1E-12 ? "m" : "";
	}

	/// <summary>The token of a height system that is counted from the ellipsoid and not from sea level.</summary>
	public const string Ellipsoidal = "ellipsoidal";

	/// <summary>True when the text names ellipsoidal heights (the datum of GPS before a geoid is applied).</summary>
	public static bool IsEllipsoidal(string? text)
	{
		return string.Equals((text ?? "").Trim(), Ellipsoidal, StringComparison.OrdinalIgnoreCase);
	}
}
