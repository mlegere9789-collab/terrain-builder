using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>One traditional companion relation. The evidence for many of them is anecdotal; the Confidence column says so.</summary>
public sealed class CompanionRule
{
	/// <summary>Genus name (first letter capital) or species id.</summary>
	public string A;

	public string B;

	/// <summary>True when the pair helps each other, false when they are better kept apart.</summary>
	public bool Helps;

	public string Why;

	public Confidence Confidence;

	public bool Matches(PlantSpecies x, PlantSpecies y)
	{
		return Fits(A, x) && Fits(B, y);
	}

	private static bool Fits(string key, PlantSpecies s)
	{
		return string.Equals(key, s.Id, StringComparison.Ordinal) || string.Equals(key, s.Genus, StringComparison.Ordinal);
	}
}

public static class Companions
{
	private static readonly Lazy<IReadOnlyList<CompanionRule>> Table = new Lazy<IReadOnlyList<CompanionRule>>(Load);

	public static IReadOnlyList<CompanionRule> All => Table.Value;

	private static IReadOnlyList<CompanionRule> Load()
	{
		using (Stream st = typeof(Companions).Assembly.GetManifestResourceStream("Terra.Plants.companions.psv"))
		{
			if (st == null)
			{
				throw new InvalidOperationException("Missing resource Terra.Plants.companions.psv");
			}
			using (StreamReader rd = new StreamReader(st, new UTF8Encoding(false)))
			{
				return Parse(rd.ReadToEnd());
			}
		}
	}

	internal static IReadOnlyList<CompanionRule> Parse(string text)
	{
		List<CompanionRule> list = new List<CompanionRule>();
		foreach (string raw in text.Split('\n'))
		{
			string row = raw.TrimEnd('\r');
			if (row.Length == 0 || row[0] == '#')
			{
				continue;
			}
			string[] c = row.Split('|');
			if (c.Length != 5)
			{
				throw new FormatException("companion line needs 5 columns: " + row);
			}
			CompanionRule r = new CompanionRule();
			r.A = c[0];
			r.B = c[1];
			r.Helps = c[2] == "+";
			r.Why = c[3];
			r.Confidence = c[4] == "H" ? Confidence.High : (c[4] == "L" ? Confidence.Low : Confidence.Medium);
			list.Add(r);
		}
		return list;
	}

	/// <summary>Rules that apply to an ordered pair (the first plant is a, the second b).</summary>
	public static List<CompanionRule> Between(PlantSpecies x, PlantSpecies y)
	{
		return All.Where((CompanionRule r) => r.Matches(x, y) || r.Matches(y, x)).ToList();
	}

	/// <summary>Plants of the table that help a plant, best-known first (rules with a species id or genus on the other side).</summary>
	public static List<PlantSpecies> HelpersOf(PlantSpecies s)
	{
		List<PlantSpecies> found = new List<PlantSpecies>();
		foreach (CompanionRule r in All.Where((CompanionRule x) => x.Helps).OrderByDescending((CompanionRule x) => (int)(2 - x.Confidence)))
		{
			string other = null;
			if (string.Equals(r.A, s.Id, StringComparison.Ordinal) || string.Equals(r.A, s.Genus, StringComparison.Ordinal))
			{
				other = r.B;
			}
			else if (string.Equals(r.B, s.Id, StringComparison.Ordinal) || string.Equals(r.B, s.Genus, StringComparison.Ordinal))
			{
				other = r.A;
			}
			if (other == null)
			{
				continue;
			}
			PlantSpecies byId = PlantLibrary.Find(other);
			IEnumerable<PlantSpecies> hits = byId != null && string.Equals(byId.Id, other, StringComparison.Ordinal) ? new PlantSpecies[] { byId } : PlantLibrary.OfGenus(other);
			foreach (PlantSpecies h in hits)
			{
				if (h.Id != s.Id && !found.Contains(h))
				{
					found.Add(h);
				}
			}
		}
		return found;
	}
}

/// <summary>A conflict or help found between two plants of a planting.</summary>
public sealed class CompanionFinding
{
	public PlantSpecies A;

	public PlantSpecies B;

	public bool Helps;

	public string Why;

	public Confidence Confidence;
}

/// <summary>Ecological summary of a planting: pollinator and habitat value, how long something is in bloom, how varied it is.</summary>
public sealed class EcologyReport
{
	public int SpeciesCount;

	public int GenusCount;

	public int FamilyCount;

	public int PlantCount;

	/// <summary>Average pollinator value (0 to 3) weighted by plant count.</summary>
	public double PollinatorValue;

	public double HabitatValue;

	/// <summary>Months (1 to 12) with at least one species in bloom that has pollinator value 2 or more.</summary>
	public List<int> PollinatorMonths = new List<int>();

	/// <summary>Months in bloom for any species.</summary>
	public List<int> BloomMonths = new List<int>();

	public int NativeCount;

	public int IntroducedCount;

	public int InvasiveCount;

	public int UnknownOriginCount;

	/// <summary>Shannon diversity index of the plants by species (0 for a single species).</summary>
	public double Shannon;

	/// <summary>Largest share of the planting held by one family (0 to 1).</summary>
	public double LargestFamilyShare;

	public List<CompanionFinding> Findings = new List<CompanionFinding>();

	public bool LowDiversity => PlantCount >= 12 && (SpeciesCount < 3 || LargestFamilyShare > 0.7);
}

public static class Ecology
{
	/// <summary>Builds the report for a planting given as species with counts.</summary>
	public static EcologyReport Report(IEnumerable<KeyValuePair<PlantSpecies, int>> planting, ISiteClimate climate, string region)
	{
		List<KeyValuePair<PlantSpecies, int>> items = planting.Where((KeyValuePair<PlantSpecies, int> kv) => kv.Value > 0).ToList();
		EcologyReport r = new EcologyReport();
		r.SpeciesCount = items.Count;
		r.PlantCount = items.Sum((KeyValuePair<PlantSpecies, int> kv) => kv.Value);
		r.GenusCount = items.Select((KeyValuePair<PlantSpecies, int> kv) => kv.Key.Genus).Distinct().Count();
		r.FamilyCount = items.Select((KeyValuePair<PlantSpecies, int> kv) => kv.Key.Family).Distinct().Count();
		if (r.PlantCount == 0)
		{
			return r;
		}
		r.PollinatorValue = Math.Round(items.Sum((KeyValuePair<PlantSpecies, int> kv) => kv.Key.Pollinator * (double)kv.Value) / r.PlantCount, 3);
		r.HabitatValue = Math.Round(items.Sum((KeyValuePair<PlantSpecies, int> kv) => kv.Key.Habitat * (double)kv.Value) / r.PlantCount, 3);
		HashSet<int> bloom = new HashSet<int>();
		HashSet<int> pollen = new HashSet<int>();
		foreach (KeyValuePair<PlantSpecies, int> kv in items)
		{
			List<int> months = climate == null ? new List<int>() : PlantSeasons.BloomMonths(kv.Key, climate);
			foreach (int m in months)
			{
				bloom.Add(m);
				if (kv.Key.Pollinator >= 2)
				{
					pollen.Add(m);
				}
			}
			NativeStatus ns = PlantAdvisor.StatusIn(kv.Key, region);
			switch (ns)
			{
				case NativeStatus.Native:
					r.NativeCount += kv.Value;
					break;
				case NativeStatus.Introduced:
					r.IntroducedCount += kv.Value;
					break;
				case NativeStatus.Invasive:
					r.InvasiveCount += kv.Value;
					break;
				default:
					r.UnknownOriginCount += kv.Value;
					break;
			}
		}
		r.BloomMonths = bloom.OrderBy((int m) => m).ToList();
		r.PollinatorMonths = pollen.OrderBy((int m) => m).ToList();
		double h = 0;
		foreach (KeyValuePair<PlantSpecies, int> kv in items)
		{
			double p = kv.Value / (double)r.PlantCount;
			h -= p * Math.Log(p);
		}
		r.Shannon = Math.Round(h, 4);
		r.LargestFamilyShare = Math.Round(items.GroupBy((KeyValuePair<PlantSpecies, int> kv) => kv.Key.Family).Max((IGrouping<string, KeyValuePair<PlantSpecies, int>> g) => g.Sum((KeyValuePair<PlantSpecies, int> kv) => kv.Value)) / (double)r.PlantCount, 4);
		for (int i = 0; i < items.Count; i++)
		{
			for (int j = i + 1; j < items.Count; j++)
			{
				foreach (CompanionRule rule in Companions.Between(items[i].Key, items[j].Key))
				{
					CompanionFinding f = new CompanionFinding();
					f.A = items[i].Key;
					f.B = items[j].Key;
					f.Helps = rule.Helps;
					f.Why = rule.Why;
					f.Confidence = rule.Confidence;
					r.Findings.Add(f);
				}
			}
		}
		return r;
	}
}
