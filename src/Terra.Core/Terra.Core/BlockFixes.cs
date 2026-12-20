using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Core;

public static class BlockFixes
{
	public static readonly BlockFix Cancel = new BlockFix("cancel", "fix.cancel", BlockFixAction.Cancel, Array.Empty<string>());

	private static readonly BlockFix[] Size = new BlockFix[3]
	{
		new BlockFix("smaller", "fix.smaller", BlockFixAction.ChooseSmallerArea, Array.Empty<string>(), Recommended: true),
		new BlockFix("lower", "fix.lower", BlockFixAction.LowerDetail, Array.Empty<string>()),
		Cancel
	};

	private static readonly Dictionary<string, BlockHelp> Table = new Dictionary<string, BlockHelp>(StringComparer.Ordinal)
	{
		["E150"] = new BlockHelp("E150", new BlockFix[3]
		{
			new BlockFix("fill", "fix.fill", BlockFixAction.ApplySettings, new string[1] { "Surface.Nodata=Idw" }, Recommended: true),
			new BlockFix("holes", "fix.holes", BlockFixAction.ApplySettings, new string[2] { "Surface.Mode=ExactGrid", "Surface.Nodata=Void" }),
			Cancel
		}),
		["E140"] = new BlockHelp("E140", Size),
		["E182"] = new BlockHelp("E182", Size),
		["E183"] = new BlockHelp("E183", Size),
		["E184"] = new BlockHelp("E184", Size),
		["E185"] = new BlockHelp("E185", Size)
	};

	public static IEnumerable<string> Codes => Table.Keys;

	public static bool TryGet(string code, out BlockHelp help)
	{
		return Table.TryGetValue(code ?? "", out help);
	}

	public static string Generic(bool french)
	{
		if (!french)
		{
			return "The build was stopped. Details are in the report.";
		}
		return "La construction a été arrêtée. Les détails sont dans le rapport.";
	}

	public static string Plain(Msg m, BlockContext? ctx, bool french)
	{
		if ((object)ctx == null)
		{
			ctx = new BlockContext(0, 0.0, 0L);
		}
		switch (m.Code)
		{
		case "E150":
		{
			string value = GapWording.Percent(ctx.Fraction, french);
			string text = ((ctx.Where.Length > 0) ? ((french ? " Le premier est près de " : " The first one is near ") + ctx.Where + ".") : "");
			if (ctx.Holes > 0 || ctx.Nodata > 0)
			{
				string text2 = ((ctx.Holes > 0) ? ctx.Holes.ToString("#,0", CultureInfo.InvariantCulture) : ctx.Nodata.ToString("#,0", CultureInfo.InvariantCulture));
				if (french)
				{
					text2 = text2.Replace(",", "\u00a0");
				}
				if (french)
				{
					return $"Votre zone a {text2} endroit{((ctx.Holes > 1 || (ctx.Holes == 0 && ctx.Nodata > 1)) ? "s" : "")} sans données ({value} %).{text}";
				}
				return $"Your area has {text2} place{((ctx.Holes > 1 || (ctx.Holes == 0 && ctx.Nodata > 1)) ? "s" : "")} with no data ({value}%).{text}";
			}
			return (french ? "Votre zone a des endroits sans données." : "Your area has places with no data.") + text;
		}
		case "E140":
			if (!french)
			{
				return "The surface would have more faces than the limit set.";
			}
			return "La surface aurait plus de faces que la limite fixée.";
		case "E182":
			if (!french)
			{
				return "The number of faces asked for is too low for this area.";
			}
			return "Le nombre de faces visé est trop bas pour cette zone.";
		case "E183":
			if (!french)
			{
				return "The build ran past the time allowed.";
			}
			return "La construction a dépassé le temps prévu.";
		case "E184":
		case "E185":
			if (!french)
			{
				return "The build needs more memory than is allowed.";
			}
			return "La construction demande plus de mémoire que prévu.";
		default:
			return m.ToString() + " " + Generic(french);
		}
	}

	public static string CommandLine(Msg m, BlockContext? ctx, bool french)
	{
		if (!TryGet(m.Code, out BlockHelp _))
		{
			return Plain(m, ctx, french);
		}
		return m.Code + ": " + Plain(m, ctx, french);
	}
}
