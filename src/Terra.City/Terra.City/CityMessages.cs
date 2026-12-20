using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.City;

/// <summary>
/// The messages of the city module (codes 900 to 939). Their wording lives in the message catalog (English and French);
/// this class only picks the code and fills in the numbers.
/// </summary>
public static class CityMessages
{
	/// <summary>Every code of the city module with its severity.</summary>
	public static readonly IReadOnlyDictionary<string, Severity> Codes = new Dictionary<string, Severity>
	{
		["E900"] = Severity.Block,
		["E902"] = Severity.Block,
		["E903"] = Severity.Block,
		["E904"] = Severity.Block,
		["E905"] = Severity.Block,
		["E906"] = Severity.Block,
		["E908"] = Severity.Block,
		["E909"] = Severity.Block,
		["E910"] = Severity.Block,
		["W900"] = Severity.Warn,
		["W901"] = Severity.Warn,
		["W902"] = Severity.Warn,
		["W903"] = Severity.Warn,
		["W904"] = Severity.Warn,
		["W905"] = Severity.Warn,
		["W906"] = Severity.Warn,
		["W907"] = Severity.Warn,
		["W908"] = Severity.Warn,
		["W909"] = Severity.Warn,
		["W910"] = Severity.Warn,
		["W911"] = Severity.Warn,
		["W912"] = Severity.Warn,
		["W913"] = Severity.Warn,
		["I900"] = Severity.Info,
		["I901"] = Severity.Info,
		["I902"] = Severity.Info,
		["I903"] = Severity.Info
	};

	private static string N(double v, int d = 1)
	{
		return v.ToString("F" + d.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
	}

	private static string I(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	internal static Msg Make(string code, string ev, params object[] args)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		string text = en.TryGetValue("msg." + code + ".en", out string t) ? t : code;
		string fix = en.TryGetValue("msg." + code + ".fixen", out string f) ? f : "";
		string[] a = new string[args.Length];
		for (int i = 0; i < args.Length; i++)
		{
			a[i] = Convert.ToString(args[i], CultureInfo.InvariantCulture);
		}
		return new Msg(code, Codes[code], string.Format(CultureInfo.InvariantCulture, text, (object[])a), ev, string.Format(CultureInfo.InvariantCulture, fix, (object[])a));
	}

	public static Msg NoPoints(string ev = "")
	{
		return Make("E900", ev);
	}

	public static Msg GeographicCrs(string crs, string suggestion, string ev = "")
	{
		return Make("E902", ev, crs, suggestion);
	}

	public static Msg TooBig(double neededMb, double budgetMb, string ev = "")
	{
		return Make("E903", ev, I((long)Math.Ceiling(neededMb)), I((long)Math.Ceiling(budgetMb)));
	}

	public static Msg NotFound(string id, string ev = "")
	{
		return Make("E904", ev, id);
	}

	public static Msg Locked(string id, string ev = "")
	{
		return Make("E905", ev, id);
	}

	public static Msg BadOutline(string id, string why, string ev = "")
	{
		return Make("E906", ev, id, why);
	}

	public static Msg UnsupportedFormat(string format, string ev = "")
	{
		return Make("E908", ev, format);
	}

	public static Msg ExportInvalid(string why, string ev = "")
	{
		return Make("E909", ev, why);
	}

	public static Msg BadModelFile(string why, string ev = "")
	{
		return Make("E910", ev, why);
	}

	public static Msg SelfClassified(string how)
	{
		return Make("W900", "", how);
	}

	public static Msg GroundOnlyFile(string how)
	{
		return Make("W901", "", how);
	}

	public static Msg LowDensity(double perM2)
	{
		return Make("W902", "", N(perM2, 1));
	}

	public static Msg BlockRoofs(int n)
	{
		return Make("W903", "", I(n));
	}

	public static Msg UnitsConverted(string unit, double toMetre)
	{
		return Make("W904", "", unit, toMetre.ToString("0.########", CultureInfo.InvariantCulture));
	}

	public static Msg VerticalUnits(string vertical, string horizontal)
	{
		return Make("W905", "", vertical, horizontal);
	}

	public static Msg Tiled(int tiles, double size)
	{
		return Make("W906", "", I(tiles), N(size, 0));
	}

	public static Msg TileMarginRaised(double margin)
	{
		return Make("W912", "", N(margin, 0));
	}

	public static Msg TileMarginTooSmall(int buildings, double margin)
	{
		return Make("W913", "", I(buildings), N(margin, 0));
	}

	public static Msg EditsKept(int n)
	{
		return Make("W907", "", I(n));
	}

	public static Msg NoGround(double z)
	{
		return Make("W908", "", N(z, 1));
	}

	public static Msg NoBuildings()
	{
		return Make("W909", "");
	}

	public static Msg EditedOrphans(int n)
	{
		return Make("W910", "", I(n));
	}

	public static Msg BridgesFromShape()
	{
		return Make("W911", "");
	}

	public static Msg Built(int buildings, int others, long points)
	{
		return Make("I900", "", I(buildings), I(others), I(points));
	}

	public static Msg Updated(int unchanged, int changed, int added, int removed)
	{
		return Make("I901", "", I(unchanged), I(changed), I(added), I(removed));
	}

	public static Msg Exported(string path, int objects)
	{
		return Make("I902", "", path, I(objects));
	}

	public static Msg EditApplied(string id)
	{
		return Make("I903", "", id);
	}
}
