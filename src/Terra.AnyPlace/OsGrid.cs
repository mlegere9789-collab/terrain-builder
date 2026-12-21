using System;
using Terra.Core;
using System.Globalization;

namespace Terra.AnyPlace;

/// <summary>Ordnance Survey National Grid references (Great Britain), as used for LiDAR tile names such as NT27, NT2570 or NS16NE.</summary>
public static class OsGrid
{
	private const string Letters = "ABCDEFGHJKLMNOPQRSTUVWXYZ";

	/// <summary>Lower-left corner and size in metres of the square a reference names (2 letters, 0..6 digit pairs, optional NE/NW/SE/SW quadrant).</summary>
	public static (double X, double Y, double Size) Parse(string reference)
	{
		if (string.IsNullOrWhiteSpace(reference))
		{
			throw new FormatException(Bi.T("empty grid reference", "référence de grille vide"));
		}
		string r = reference.Replace(" ", "").ToUpperInvariant();
		if (r.Length < 2)
		{
			throw new FormatException(Bi.T("grid reference too short", "référence de grille trop courte"));
		}
		int l1 = Letters.IndexOf(r[0]);
		int l2 = Letters.IndexOf(r[1]);
		if (l1 < 0 || l2 < 0)
		{
			throw new FormatException(Bi.T("grid letters not valid: " + reference, "lettres de grille non valides : " + reference));
		}
		double e100 = ((l1 - 2) % 5 + 5) % 5 * 5 + (l2 % 5);
		double n100 = (19 - (l1 / 5) * 5) - (l2 / 5);
		string rest = r.Substring(2);
		string quad = "";
		if (rest.Length >= 2 && (rest.EndsWith("NE") || rest.EndsWith("NW") || rest.EndsWith("SE") || rest.EndsWith("SW")))
		{
			quad = rest.Substring(rest.Length - 2);
			rest = rest.Substring(0, rest.Length - 2);
		}
		if (rest.Length % 2 != 0 || rest.Length > 10)
		{
			throw new FormatException(Bi.T("grid reference needs an even number of digits: " + reference, "la référence de grille veut un nombre pair de chiffres : " + reference));
		}
		foreach (char c in rest)
		{
			if (c < '0' || c > '9')
			{
				throw new FormatException(Bi.T("grid reference digits expected: " + reference, "chiffres attendus dans la référence de grille : " + reference));
			}
		}
		int n = rest.Length / 2;
		double size = Math.Pow(10.0, 5 - n);
		double x = e100 * 100000.0;
		double y = n100 * 100000.0;
		if (n > 0)
		{
			x += double.Parse(rest.Substring(0, n), CultureInfo.InvariantCulture) * size;
			y += double.Parse(rest.Substring(n), CultureInfo.InvariantCulture) * size;
		}
		if (quad.Length == 2)
		{
			double half = size / 2.0;
			if (quad[1] == 'E')
			{
				x += half;
			}
			if (quad[0] == 'N')
			{
				y += half;
			}
			size = half;
		}
		return (x, y, size);
	}

	/// <summary>Reference of the square of the given size (100000, 10000, 1000, ...) containing the point.</summary>
	public static string Format(double x, double y, double sizeM = 10000.0)
	{
		if (x < 0 || y < 0 || x >= 700000 || y >= 1300000)
		{
			throw new ArgumentOutOfRangeException(nameof(x), "outside the National Grid");
		}
		int e100 = (int)Math.Floor(x / 100000.0);
		int n100 = (int)Math.Floor(y / 100000.0);
		// first letter: 500 km square, second: 100 km square within it
		int major = (19 - n100) / 5 * 5 + (e100 + 10) / 5;
		int minor = (19 - n100) % 5 * 5 + e100 % 5;
		string res = Letters[major].ToString() + Letters[minor].ToString();
		int digits = sizeM >= 100000.0 ? 0 : (int)Math.Round(5 - Math.Log10(sizeM));
		if (digits > 0)
		{
			double ei = Math.Floor((x - e100 * 100000.0) / sizeM);
			double ni = Math.Floor((y - n100 * 100000.0) / sizeM);
			res += ((int)ei).ToString(new string('0', digits), CultureInfo.InvariantCulture) + ((int)ni).ToString(new string('0', digits), CultureInfo.InvariantCulture);
		}
		return res;
	}
}
