using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.Core;

/// <summary>
/// The French of the small English fragments that the program writes into its messages as values (the name of a length unit, the class summary of a point cloud): a message is made once, in English, with its
/// values, and its French sentence is made from the same values (<see cref="MessageLocalization"/>). A fragment that this class does not know is returned as it is.
/// </summary>
public static class FrenchPhrases
{
	private static readonly Regex ClassPlan = new Regex("^(file|self|file-ground\\+self): ground (\\d+), building (\\d+), vegetation (\\d+), structure (\\d+), other (\\d+)$", RegexOptions.CultureInvariant);

	private static readonly Regex UnitsOf = new Regex("^units? of (\\d+(?:\\.\\d+)?) m$", RegexOptions.CultureInvariant);

	private static readonly Regex FootWithFactor = new Regex("^(international foot|US survey foot) \\((\\d+(?:\\.\\d+)?) m\\)$", RegexOptions.CultureInvariant);

	/// <summary>The French of a known English fragment, or the text itself.</summary>
	public static string Translate(string english)
	{
		if (string.IsNullOrEmpty(english))
		{
			return english;
		}
		switch (english)
		{
		case "metres":
			return "mètres";
		case "metre":
			return "mètre";
		case "international feet":
			return "pieds internationaux";
		case "international foot":
			return "pied international";
		case "US survey feet":
			return "pieds américains d'arpentage";
		case "US survey foot":
			return "pied américain d'arpentage";
		}
		Match m = ClassPlan.Match(english);
		if (m.Success)
		{
			string mode = m.Groups[1].Value == "file" ? "classes du fichier" : m.Groups[1].Value == "self" ? "classement fait ici" : "sol du fichier, reste classé ici";
			return mode + " : sol " + Count(m.Groups[2].Value) + ", bâtiment " + Count(m.Groups[3].Value) + ", végétation " + Count(m.Groups[4].Value) + ", structure " + Count(m.Groups[5].Value) + ", autre " + Count(m.Groups[6].Value);
		}
		m = UnitsOf.Match(english);
		if (m.Success)
		{
			return (english.StartsWith("units", System.StringComparison.Ordinal) ? "unités de " : "unité de ") + FrFormat.FromInvariantNumber(m.Groups[1].Value) + " m";
		}
		m = FootWithFactor.Match(english);
		if (m.Success)
		{
			return (m.Groups[1].Value == "international foot" ? "pied international" : "pied américain d'arpentage") + " (" + FrFormat.FromInvariantNumber(m.Groups[2].Value) + " m)";
		}
		return CrsName(english);
	}

	/// <summary>The name of a coordinate system as the library gives it, with the unit words of its parentheses in French ("(metres)" becomes "(mètres)").</summary>
	public static string CrsName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return name;
		}
		return name.Replace("(metres)", "(mètres)").Replace("(metre)", "(mètre)").Replace("(US survey feet)", "(pieds américains d'arpentage)").Replace("(US survey foot)", "(pied américain d'arpentage)").Replace("(international feet)", "(pieds internationaux)").Replace("(international foot)", "(pied international)");
	}

	private static string Count(string digits)
	{
		return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out long v) ? FrFormat.Count(v) : digits;
	}
}
