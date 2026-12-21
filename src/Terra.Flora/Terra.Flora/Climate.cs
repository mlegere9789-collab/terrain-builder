using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Flora;

/// <summary>Koppen-Geiger climate classification from monthly normals (Peel et al. 2007 rules), valid for any place on Earth.</summary>
public static class Koppen
{
	/// <summary>Classifies a place. tempC and precipMm have 12 values (January to December); latitude decides which half-year is "summer".</summary>
	public static string Classify(double[] tempC, double[] precipMm, double latitude)
	{
		if (tempC == null || precipMm == null || tempC.Length != 12 || precipMm.Length != 12)
		{
			throw new ArgumentException("12 monthly values are required");
		}
		double mat = tempC.Average();
		double map = precipMm.Sum();
		double tmin = tempC.Min();
		double tmax = tempC.Max();
		int mon10 = tempC.Count((double t) => t > 10.0);
		bool north = latitude >= 0;
		int[] summer = north ? new int[] { 3, 4, 5, 6, 7, 8 } : new int[] { 9, 10, 11, 0, 1, 2 };
		int[] winter = north ? new int[] { 9, 10, 11, 0, 1, 2 } : new int[] { 3, 4, 5, 6, 7, 8 };
		double ps = summer.Sum((int m) => precipMm[m]);
		double pw = winter.Sum((int m) => precipMm[m]);
		double psDry = summer.Min((int m) => precipMm[m]);
		double psWet = summer.Max((int m) => precipMm[m]);
		double pwDry = winter.Min((int m) => precipMm[m]);
		double pwWet = winter.Max((int m) => precipMm[m]);
		double pmin = precipMm.Min();
		double pth;
		if (map > 0 && pw / map >= 0.7)
		{
			pth = 2.0 * mat;
		}
		else if (map > 0 && ps / map >= 0.7)
		{
			pth = 2.0 * mat + 28.0;
		}
		else
		{
			pth = 2.0 * mat + 14.0;
		}
		if (tmax <= 10.0)
		{
			return (tmax > 0.0) ? "ET" : "EF";
		}
		if (map < 10.0 * pth)
		{
			string a = (map < 5.0 * pth) ? "BW" : "BS";
			return a + ((mat >= 18.0) ? "h" : "k");
		}
		if (tmin >= 18.0)
		{
			if (pmin >= 60.0)
			{
				return "Af";
			}
			if (map >= 25.0 * (100.0 - pmin))
			{
				return "Am";
			}
			return "Aw";
		}
		string second;
		if (psDry < 40.0 && psDry < pwWet / 3.0)
		{
			second = "s";
		}
		else if (pwDry < psWet / 10.0)
		{
			second = "w";
		}
		else
		{
			second = "f";
		}
		string third;
		if (tmax >= 22.0)
		{
			third = "a";
		}
		else if (mon10 >= 4)
		{
			third = "b";
		}
		else if (tmin < -38.0)
		{
			third = "d";
		}
		else
		{
			third = "c";
		}
		string first = (tmin > 0.0) ? "C" : "D";
		if (first == "C" && third == "d")
		{
			third = "c";
		}
		return first + second + third;
	}

	/// <summary>
	/// The climate class of a place, read from the bundled world map (<see cref="KoppenMap"/>) by where the place is; a coast takes the nearest land within a degree. "" (unknown) when the latitude or the
	/// longitude is not known or the place is open sea. The class is never guessed from the latitude (fix round Q: the band guess gave a wrong class on coasts whose climate differs from the rest of their latitude).
	/// </summary>
	public static string ZoneAt(double latitude, double longitude)
	{
		if (!FM.Finite(latitude) || !FM.Finite(longitude) || Math.Abs(latitude) > 90.0)
		{
			return "";
		}
		return KoppenMap.LookupNear(latitude, longitude);
	}

	public static bool IsValid(string zone)
	{
		return Known.Contains(zone);
	}

	public static readonly IReadOnlyList<string> Known = new string[]
	{
		"Af", "Am", "Aw", "BWh", "BWk", "BSh", "BSk", "Csa", "Csb", "Csc", "Cwa", "Cwb", "Cwc", "Cfa", "Cfb", "Cfc",
		"Dsa", "Dsb", "Dsc", "Dsd", "Dwa", "Dwb", "Dwc", "Dwd", "Dfa", "Dfb", "Dfc", "Dfd", "ET", "EF"
	};
}

/// <summary>How well a species suits a climate zone.</summary>
public enum Suitability
{
	None,
	Related,
	Native
}

public static class SpeciesAdvisor
{
	public static Suitability Rate(TreeSpecies s, string zone)
	{
		if (zone == null || zone.Length == 0)
		{
			return Suitability.Related;
		}
		if (s.SuitableFor(zone))
		{
			return Suitability.Native;
		}
		string fam = zone.Length >= 2 ? zone.Substring(0, 2) : zone;
		foreach (string z in s.Zones)
		{
			if (z.Length >= 2 && z.Substring(0, 2) == fam)
			{
				return Suitability.Related;
			}
		}
		return Suitability.None;
	}

	/// <summary>Species suitable for a zone, best first (exact zone, then the same climate family), optionally restricted to a growth form and a maximum mature height.</summary>
	public static List<TreeSpecies> Recommend(string zone, GrowthForm? form = null, double maxHeight = double.MaxValue)
	{
		return SpeciesLibrary.All.Where((TreeSpecies s) => Rate(s, zone) != Suitability.None && (!form.HasValue || s.Form == form.Value) && s.HeightTypical <= maxHeight).OrderByDescending((TreeSpecies s) => (int)Rate(s, zone)).ThenBy((TreeSpecies s) => s.Id, StringComparer.Ordinal).ToList();
	}
}
