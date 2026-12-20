using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.IO;

public static class IgnNameParser
{
	private static readonly HashSet<string> Products = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MNT", "MNS", "MNH" };

	private static readonly Regex Srs = new Regex("^(LAMB93|LAMB\\d+[A-Z]?|UTM\\d+[A-Z]*|WGS84[A-Z0-9]*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Vert = new Regex("^(IGN69|IGN78C?|IGN\\d+[A-Z]*|NGF[A-Z0-9]*|[A-Z]*HG\\d*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static bool TryParse(string fileNameOrPath, out IgnName? name)
	{
		name = null;
		string text = Path.GetFileName(fileNameOrPath);
		int num = text.LastIndexOf('.');
		if (num > 0 && num >= text.Length - 6 && !text.Substring(num + 1).Any(char.IsDigit))
		{
			text = text.Substring(0, num);
		}
		string[] array = text.Split('_', StringSplitOptions.RemoveEmptyEntries);
		int num2 = Array.FindIndex(array, (string s) => s.Equals("LHD", StringComparison.OrdinalIgnoreCase));
		if (num2 < 0 || array.Length < num2 + 5)
		{
			return false;
		}
		string zone = array[num2 + 1];
		if (!int.TryParse(array[num2 + 2], NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			return false;
		}
		if (!int.TryParse(array[num2 + 3], NumberStyles.None, CultureInfo.InvariantCulture, out var result2))
		{
			return false;
		}
		if (!Products.Contains(array[num2 + 4]))
		{
			return false;
		}
		string text2 = "";
		string text3 = "";
		List<string> list = new List<string>();
		for (int i = num2 + 5; i < array.Length; i++)
		{
			if (text2.Length == 0 && Srs.IsMatch(array[i]))
			{
				text2 = array[i].ToUpperInvariant();
			}
			else if (text3.Length == 0 && Vert.IsMatch(array[i]) && text2.Length > 0)
			{
				text3 = array[i].ToUpperInvariant();
			}
			else
			{
				list.Add(array[i]);
			}
		}
		name = new IgnName(zone, result, result2, array[num2 + 4].ToUpperInvariant(), text2, text3, list);
		return true;
	}
}
