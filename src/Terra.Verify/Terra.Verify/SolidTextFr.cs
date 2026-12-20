using System;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Verify;

/// <summary>
/// The French of the sentences that the independent solid measurement writes (the method it used and the rules it checked), which are built in English where the measurement runs. The French AC-6 line uses these, so it is French
/// from the first word to the last. A sentence that is not one of the known forms is returned as it is (never a wrong translation).
/// </summary>
public static class SolidTextFr
{
	private static readonly (string En, string Fr)[] Methods =
	{
		("flat base: prisms between the terrain and the base elevation; area = top (Heron) + wall trapezoids + projected footprint", "fond plat : prismes entre le terrain et l'altitude de la base ; aire = dessus (Héron) + trapèzes des parois + emprise projetée"),
		("parallel-offset shell: the sum of the volumes of the prisms between each top triangle and its offset copy (shared lateral faces cancel, so no whole-mesh divergence sum is used); offsets checked to be exactly the thickness along the vertex normals; area = Heron over all faces", "coque à décalage parallèle : somme des volumes des prismes entre chaque triangle du dessus et sa copie décalée (les faces latérales communes s'annulent, donc aucune somme de divergence sur tout le maillage) ; décalages contrôlés égaux à l'épaisseur le long des normales aux sommets ; aire = Héron sur toutes les faces"),
		("shell: projected area x shell thickness; area = top + bottom copy (Heron) + wall parallelograms", "coque : aire projetée × épaisseur de la coque ; aire = dessus + copie du dessous (Héron) + parallélogrammes des parois"),
		("plinth: outer block (rectangle x plinth height) + prisms above the plinth top; area = top (Heron) + terrain walls + plateau + outer walls + base", "socle : bloc extérieur (rectangle × hauteur du socle) + prismes au-dessus du dessus du socle ; aire = dessus (Héron) + parois du terrain + plateau + parois extérieures + base"),
		("stepped base: terrain prisms minus floor prisms (floors checked to be whole sheets above the base); area = Heron over all faces", "base en gradins : prismes du terrain moins prismes des planchers (planchers contrôlés à un nombre entier de feuilles au-dessus de la base) ; aire = Héron sur toutes les faces"),
		("column integral over the upward and downward faces (the base does not match its description, so no closed form applies); area = Heron over all faces", "intégrale par colonnes sur les faces tournées vers le haut et vers le bas (la base ne correspond pas à sa description, aucune forme fermée ne s'applique) ; aire = Héron sur toutes les faces"),
	};

	private const string EdgeNote = "; the vertical faces carry features the base type does not describe (keys, pockets, text), so the area is summed over all faces by Heron's formula";

	private const string EdgeNoteFr = " ; les faces verticales portent des éléments que le type de base ne décrit pas (clés, poches, texte), l'aire est donc sommée sur toutes les faces par la formule de Héron";

	/// <summary>A number written the invariant way inside a sentence, in French.</summary>
	private static string Num(string s)
	{
		return Regex.Replace(s, "\\d+(?:,\\d{3})*(?:\\.\\d+)?(?:E[+-]?\\d+)?", delegate(Match m)
		{
			string v = m.Value;
			int e = v.IndexOf('E');
			string head = e >= 0 ? v.Substring(0, e) : v;
			string tail = e >= 0 ? v.Substring(e) : "";
			return FrFormat.FromInvariantNumber(head) + tail;
		}, RegexOptions.CultureInvariant);
	}

	/// <summary>The method of the independent measurement, in French.</summary>
	public static string Method(string en)
	{
		foreach ((string e, string f) in Methods)
		{
			if (en.StartsWith(e, StringComparison.Ordinal))
			{
				string rest = en.Substring(e.Length);
				return f + (rest == EdgeNote ? EdgeNoteFr : rest);
			}
		}
		return en;
	}

	/// <summary>The rules the independent measurement checked (and what it found), in French.</summary>
	public static string Rules(string en)
	{
		if (string.IsNullOrEmpty(en))
		{
			return en;
		}
		Match m = Regex.Match(en, "^(.+) floor faces, (.+) not on a whole number of (.+) sheets above the base elevation$", RegexOptions.CultureInvariant);
		if (m.Success)
		{
			return Num(m.Groups[1].Value) + " faces de plancher, dont " + Num(m.Groups[2].Value) + " ne sont pas à un nombre entier de feuilles de " + Num(m.Groups[3].Value) + " au-dessus de l'altitude de la base";
		}
		m = Regex.Match(en, "^the (.+) base does not match its description \\(lowest-level floor (.+); described base elevation (.+)\\) and no base feature \\(keys, labels, pockets, engraving\\) is declared$", RegexOptions.CultureInvariant);
		if (m.Success)
		{
			string floor = m.Groups[2].Value;
			floor = floor == "is missing" ? "est absent" : (floor == "is not one flat level" ? "n'est pas d'un seul niveau plat" : (floor.StartsWith("is flat at ", StringComparison.Ordinal) ? "est plat à " + Num(floor.Substring("is flat at ".Length)) : floor));
			string described = m.Groups[3].Value == "n/a" ? "sans objet" : Num(m.Groups[3].Value);
			return "la base « " + m.Groups[1].Value + " » ne correspond pas à sa description (plancher du niveau le plus bas : " + floor + " ; altitude de base décrite : " + described + ") et aucun élément de base (clés, étiquettes, poches, gravure) n'est déclaré";
		}
		m = Regex.Match(en, "^(.+) offsets of exactly the thickness (.+) (along the exact vertex normals|along vertex normals smoothed with (\\d+) passes \\(direction checked to be on the outer side\\)), none inverted$", RegexOptions.CultureInvariant);
		if (m.Success)
		{
			string how = m.Groups[3].Value == "along the exact vertex normals" ? "le long des normales exactes aux sommets" : "le long de normales aux sommets lissées en " + m.Groups[4].Value + " passes (sens contrôlé du côté extérieur)";
			return Num(m.Groups[1].Value) + " décalages d'exactement l'épaisseur " + Num(m.Groups[2].Value) + " " + how + ", aucun inversé";
		}
		switch (en)
		{
		case "the shell does not have the layout of a top surface followed by its offset copy":
			return "la coque n'a pas la disposition d'une surface supérieure suivie de sa copie décalée";
		case "a terrain triangle uses a vertex of the offset copy":
			return "un triangle du terrain utilise un sommet de la copie décalée";
		}
		if (en.IndexOf("; ", StringComparison.Ordinal) >= 0 || en.StartsWith("offsets differ", StringComparison.Ordinal) || en.Contains(" vertices are ") || en.Contains(" bottom triangles "))
		{
			string[] parts = en.Split(new[] { "; " }, StringSplitOptions.None);
			string[] fr = new string[parts.Length];
			for (int i = 0; i < parts.Length; i++)
			{
				string p = parts[i];
				Match a = Regex.Match(p, "^offsets differ from the thickness (.+) by up to (.+)$", RegexOptions.CultureInvariant);
				Match b = Regex.Match(p, "^(.+) vertices are not offset exactly along their vertex normal \\(largest difference (.+)\\)$", RegexOptions.CultureInvariant);
				Match c = Regex.Match(p, "^(.+) vertices are offset to the wrong side of the surface$", RegexOptions.CultureInvariant);
				Match d = Regex.Match(p, "^(.+) bottom triangles are inverted: the offset surface folds$", RegexOptions.CultureInvariant);
				fr[i] = a.Success ? "les décalages diffèrent de l'épaisseur " + Num(a.Groups[1].Value) + " jusqu'à " + Num(a.Groups[2].Value)
					: b.Success ? Num(b.Groups[1].Value) + " sommets ne sont pas décalés exactement le long de leur normale (plus grand écart " + Num(b.Groups[2].Value) + ")"
					: c.Success ? Num(c.Groups[1].Value) + " sommets sont décalés du mauvais côté de la surface"
					: d.Success ? Num(d.Groups[1].Value) + " triangles du dessous sont inversés : la surface décalée se replie"
					: p;
			}
			return string.Join(" ; ", fr);
		}
		return en;
	}
}
