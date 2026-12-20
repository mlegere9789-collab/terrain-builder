using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Core;

/// <summary>Named colours for hair, eyes, clothes and animal coats; every setting takes a name from this list or a #RRGGBB value.</summary>
public static class FigureColours
{
	private static readonly (string Name, int Rgb)[] Table =
	{
		("White", 0xF2F2F0), ("Black", 0x1B1B1D), ("Grey", 0x8A8D91), ("Charcoal", 0x3C3F44), ("Navy", 0x1F2D5A), ("Blue", 0x2F62B5),
		("SkyBlue", 0x8DB7E3), ("Denim", 0x3E5F8A), ("Teal", 0x1F7F86), ("Green", 0x3C8D4A), ("Olive", 0x6B7436), ("Khaki", 0xA89B6A),
		("Yellow", 0xE8C531), ("Orange", 0xE07A22), ("Red", 0xC22D2A), ("Burgundy", 0x7A1F33), ("Pink", 0xE58FB0), ("Purple", 0x6C4A9E),
		("Brown", 0x6B4528), ("Beige", 0xD8C8A8), ("Cream", 0xEFE3C4), ("Tan", 0xB98B55), ("Golden", 0xC99A3E), ("Chestnut", 0x7B3F1D),
		("Bay", 0x5A2E1A), ("Dun", 0xB79A6B), ("Ginger", 0xB5521F), ("DarkBrown", 0x3A261A), ("Auburn", 0x6E2F1B), ("Blonde", 0xCDAE6E),
		("Hazel", 0x7A5A2C), ("Amber", 0xB8791F), ("SilverGrey", 0xB9BCC0), ("Cocoa", 0x4C3322)
	};

	/// <summary>Colours offered for hair (natural shades first).</summary>
	public static readonly string[] Hair = { "Black", "DarkBrown", "Brown", "Auburn", "Chestnut", "Blonde", "Ginger", "SilverGrey", "White", "Grey", "Blue", "Pink" };

	public static readonly string[] Eyes = { "DarkBrown", "Brown", "Hazel", "Amber", "Green", "Blue", "Grey" };

	public static readonly string[] Clothes = { "White", "Black", "Grey", "Charcoal", "Navy", "Blue", "SkyBlue", "Denim", "Teal", "Green", "Olive", "Khaki", "Yellow", "Orange", "Red", "Burgundy", "Pink", "Purple", "Brown", "Beige", "Cream" };

	public static readonly string[] Coats = { "Black", "White", "Grey", "Brown", "DarkBrown", "Chestnut", "Bay", "Tan", "Dun", "Golden", "Cream", "Ginger", "SilverGrey", "Cocoa" };

	public static IEnumerable<string> Names
	{
		get
		{
			foreach ((string name, int _) in Table)
			{
				yield return name;
			}
		}
	}

	/// <summary>Parses a colour name (any case) or #RRGGBB into 0xRRGGBB.</summary>
	public static bool TryParse(string text, out int rgb)
	{
		rgb = 0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string t = text.Trim();
		if (t.Length == 7 && t[0] == '#')
		{
			return int.TryParse(t.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
		}
		foreach ((string name, int value) in Table)
		{
			if (name.Equals(t, StringComparison.OrdinalIgnoreCase))
			{
				rgb = value;
				return true;
			}
		}
		return false;
	}

	public static int Resolve(string text, int fallback)
	{
		return TryParse(text, out int rgb) ? rgb : fallback;
	}

	public static string Hex(int rgb)
	{
		return "#" + (rgb & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);
	}

	public static bool IsNamed(string text)
	{
		return TryParse(text, out _) && !(text ?? "").Trim().StartsWith("#", StringComparison.Ordinal);
	}

	/// <summary>Localised label of a named colour (a #RRGGBB value is returned unchanged).</summary>
	public static string Label(string name)
	{
		if (name == null)
		{
			return "";
		}
		string key = "fig.colour." + name;
		string v = Localization.T(key);
		return v == key ? name : v;
	}
}
