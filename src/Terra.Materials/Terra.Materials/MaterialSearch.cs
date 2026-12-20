using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Materials;

public sealed class MaterialHit
{
	public MaterialHit(PbrMaterial material, double score)
	{
		Material = material;
		Score = score;
	}

	public PbrMaterial Material { get; }

	public double Score { get; }
}

/// <summary>Finds materials by words in English or French, whatever the language of the interface: "brique rouge", "slate roof", "gazon".</summary>
public static class MaterialSearch
{
	private static string[] Phrases(PbrMaterial m)
	{
		List<string> p = new List<string> { m.NameEn, m.NameFr, m.Id.Replace('-', ' ') };
		p.AddRange(m.KeywordsEn);
		p.AddRange(m.KeywordsFr);
		return p.Select(TextNorm.Normalize).Where(x => x.Length > 0).Distinct().ToArray();
	}

	private static readonly Dictionary<string, string[]> Cache = new Dictionary<string, string[]>();

	private static string[] PhrasesOf(PbrMaterial m)
	{
		lock (Cache)
		{
			string[] r;
			if (!Cache.TryGetValue(m.Id, out r))
			{
				r = Phrases(m);
				Cache[m.Id] = r;
			}
			return r;
		}
	}

	/// <summary>Score of one material for a query (0 = no match).</summary>
	public static double Score(PbrMaterial m, string query)
	{
		string q = TextNorm.Normalize(query);
		if (q.Length == 0)
		{
			return 0.0;
		}
		if (q == m.Id.Replace('-', ' '))
		{
			return 1000.0;
		}
		string[] ph = PhrasesOf(m);
		double score = 0.0;
		List<string> qt = TextNorm.Tokens(q).Select(TextNorm.Stem).ToList();
		if (qt.Count == 0)
		{
			return 0.0;
		}
		string nameEn = TextNorm.Normalize(m.NameEn);
		string nameFr = TextNorm.Normalize(m.NameFr);
		if (q == nameEn || q == nameFr)
		{
			score += 200.0;
		}
		HashSet<string> matched = new HashSet<string>();
		foreach (string p in ph)
		{
			if (p == q)
			{
				score += 60.0;
			}
			else if (p.Length > 3 && q.Contains(p))
			{
				score += 14.0 + p.Length * 0.4;
			}
			List<string> pt = TextNorm.Tokens(p).Select(TextNorm.Stem).ToList();
			foreach (string t in qt)
			{
				if (pt.Contains(t))
				{
					bool inName = p == nameEn || p == nameFr;
					score += inName ? 9.0 : 4.0;
					matched.Add(t);
				}
			}
		}
		string cat = TextNorm.Normalize(m.Category.ToString());
		foreach (string t in qt)
		{
			if (TextNorm.Stem(cat) == t)
			{
				score += 2.0;
				matched.Add(t);
			}
		}
		if (matched.Count == 0)
		{
			return 0.0;
		}
		double coverage = matched.Count / (double)qt.Count;
		return score * (0.4 + 0.6 * coverage);
	}

	public static IReadOnlyList<MaterialHit> Search(string query, int max = 8)
	{
		List<MaterialHit> hits = new List<MaterialHit>();
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			double s = Score(m, query);
			if (s > 0.0)
			{
				hits.Add(new MaterialHit(m, s));
			}
		}
		List<PbrMaterial> order = MaterialLibrary.All.ToList();
		return hits.OrderByDescending(h => h.Score).ThenBy(h => order.IndexOf(h.Material)).Take(max).ToList();
	}

	/// <summary>Searches the sky set the same way.</summary>
	public static IReadOnlyList<KeyValuePair<SkySpec, double>> SearchSky(string query, int max = 5)
	{
		string q = TextNorm.Normalize(query);
		List<string> qt = TextNorm.Tokens(q).Select(TextNorm.Stem).ToList();
		List<KeyValuePair<SkySpec, double>> r = new List<KeyValuePair<SkySpec, double>>();
		foreach (SkySpec s in SkyLibrary.All)
		{
			double sc = 0.0;
			if (q == s.Id.Replace('-', ' '))
			{
				sc += 1000.0;
			}
			string[] ph = new[] { s.NameEn, s.NameFr, s.Id.Replace('-', ' ') }.Concat(s.KeywordsEn).Concat(s.KeywordsFr).Select(TextNorm.Normalize).ToArray();
			foreach (string p in ph)
			{
				if (p.Length > 3 && q.Contains(p))
				{
					sc += 12.0 + p.Length * 0.4;
				}
				List<string> pt = TextNorm.Tokens(p).Select(TextNorm.Stem).ToList();
				foreach (string t in qt)
				{
					if (pt.Contains(t))
					{
						sc += 4.0;
					}
				}
			}
			if (sc > 0)
			{
				r.Add(new KeyValuePair<SkySpec, double>(s, sc));
			}
		}
		return r.OrderByDescending(k => k.Value).ThenBy(k => k.Key.Id, StringComparer.Ordinal).Take(max).ToList();
	}

	/// <summary>Guess the kind of surface from a layer or object name ("Roof", "Murs", "Water").</summary>
	public static SurfaceUse UseFromName(string name)
	{
		string n = " " + TextNorm.Normalize(name) + " ";
		string[][] table = new[]
		{
			new[] { "roof", "toit", "toiture", "couverture", "dach", "techo", "tetto", "dak" },
			new[] { "wall", "facade", "mur", "murs", "walls", "wand", "pared", "muro", "gevel" },
			new[] { "water", "eau", "lake", "lac", "river", "riviere", "pond", "etang", "sea", "mer", "wasser", "agua", "acqua" },
			new[] { "glass", "verre", "window", "fenetre", "vitre", "glazing", "vitrage", "fenster", "vidrio" },
			new[] { "ground", "terrain", "sol", "terrain", "grass", "gazon", "pelouse", "lawn", "boden", "suelo", "floor", "terre" }
		};
		SurfaceUse[] uses = { SurfaceUse.Roof, SurfaceUse.Wall, SurfaceUse.Water, SurfaceUse.Glass, SurfaceUse.Ground };
		for (int i = 0; i < table.Length; i++)
		{
			foreach (string w in table[i])
			{
				if (n.Contains(" " + w + " ") || n.Contains(" " + w + "s ") || n.Contains(" " + w + "x "))
				{
					return uses[i];
				}
			}
		}
		return SurfaceUse.None;
	}
}
