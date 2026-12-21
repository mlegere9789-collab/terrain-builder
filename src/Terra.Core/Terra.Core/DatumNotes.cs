using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.Core;

public static class DatumNotes
{
	public static readonly string[] Languages = new string[2] { "en", "fr" };

	public static string NormalizeLanguage(string? lang)
	{
		if (string.IsNullOrWhiteSpace(lang))
		{
			return "en";
		}
		lang = lang.Trim().ToLowerInvariant();
		if (!lang.StartsWith("fr"))
		{
			return "en";
		}
		return "fr";
	}

	public static string Title(string lang)
	{
		if (!(NormalizeLanguage(lang) == "fr"))
		{
			return "Datum notes: heights and coordinate systems";
		}
		return "Notes sur les systèmes de référence et les altitudes";
	}

	public static IReadOnlyList<string> Paragraphs(string lang, DatumContext? context = null)
	{
		DatumContext datumContext = context ?? new DatumContext();
		bool num = NormalizeLanguage(lang) == "fr";
		if (!IsFrenchDatum(datumContext))
		{
			return Generic(num, datumContext);
		}
		List<string> list = new List<string>();
		bool flag = datumContext.Vertical == "EPSG:5721";
		if (num)
		{
			list.Add(flag ? "Les altitudes de ce modèle sont des altitudes normales IGN78 (Corse, EPSG:5721), mesurées par rapport au système de nivellement corse et non par rapport à l'ellipsoïde." : "Les altitudes de ce modèle sont des altitudes normales IGN69 (NGF-IGN69, EPSG:5720), le système de nivellement de la France continentale, exactement comme IGN les livre dans le LiDAR HD. Elles sont comptées à partir de la surface de référence du nivellement (proche du niveau moyen de la mer) et non à partir de l'ellipsoïde GRS 80.");
			list.Add("Un récepteur GNSS donne une hauteur ellipsoïdale h (au-dessus de l'ellipsoïde GRS 80 / WGS 84). L'altitude H s'en déduit par H = h − ζ, où ζ est l'anomalie de hauteur fournie par la grille de conversion d'IGN (RAF20 pour la France continentale). En France continentale ζ vaut environ 42 à 56 m (près de 44 m à Paris et 49 m sur la Côte d'Azur) : confondre une hauteur ellipsoïdale et une altitude fausse donc les cotes de plusieurs dizaines de mètres.");
			list.Add("IGN signale qu'employer une grille qui ne correspond pas à la version du système de hauteur ou du repère GNSS peut décaler les altitudes jusqu'à environ 10 cm. Le modèle de géoïde (en réalité un quasi-géoïde) n'est donc pas interchangeable d'une version à l'autre.");
			if (datumContext.Horizontal != "EPSG:2154")
			{
				list.Add("Les coordonnées planimétriques sont dans le système " + datumContext.Horizontal + ", et non dans le Lambert-93 standard d'IGN ; le module convertit les positions en latitude et longitude avec sa bibliothèque de systèmes de coordonnées (les changements de système géodésique sont décrits par « terra crs info »).");
			}
			else
			{
				list.Add("Les coordonnées planimétriques sont en RGF93 / Lambert-93 (EPSG:2154), projection conique conforme sur l'ellipsoïde GRS 80. RGF93 coïncide avec ETRS89 et WGS 84 à environ un mètre près : les latitudes et longitudes d'un GNSS se convertissent en Lambert-93 sans changement de système géodésique. Les anciennes données en NTF (Lambert I à IV, ellipsoïde de Clarke 1880) diffèrent de RGF93 d'une centaine de mètres et doivent être converties (translation à 3 paramètres : précision d'environ 2 m ; la grille d'IGN donne mieux).");
			}
			string obj3;
			object obj4;
			string[] obj;
			object obj2;
			switch (datumContext.Mode)
			{
			case HeightMode.EllipsoidalToIgn69:
			{
				obj3 = $"Dans ce modèle, les hauteurs des fichiers source ont été traitées comme des hauteurs ellipsoïdales puis converties en altitudes {(flag ? "IGN78" : "IGN69")} avec la grille {datumContext.Model ?? "IGN"} (H = h − ζ, nœud par nœud";
				double? separationMin = datumContext.SeparationMin;
				if (separationMin.HasValue)
				{
					double valueOrDefault3 = separationMin.GetValueOrDefault();
					separationMin = datumContext.SeparationMax;
					if (separationMin.HasValue)
					{
						double valueOrDefault4 = separationMin.GetValueOrDefault();
						obj4 = $", ζ de {inv(valueOrDefault3)} à {inv(valueOrDefault4)} m sur la zone";
						goto IL_01e2;
					}
				}
				obj4 = "";
				goto IL_01e2;
			}
			case HeightMode.Ign69ToEllipsoidal:
			{
				obj = new string[5]
				{
					"Dans ce modèle, les altitudes IGN69 des fichiers source ont été converties en hauteurs ellipsoïdales avec la grille ",
					datumContext.Model ?? "IGN",
					" (h = H + ζ, nœud par nœud",
					null,
					null
				};
				double? separationMin = datumContext.SeparationMin;
				if (separationMin.HasValue)
				{
					double valueOrDefault = separationMin.GetValueOrDefault();
					separationMin = datumContext.SeparationMax;
					if (separationMin.HasValue)
					{
						double valueOrDefault2 = separationMin.GetValueOrDefault();
						obj2 = $", ζ de {inv(valueOrDefault)} à {inv(valueOrDefault2)} m sur la zone";
						goto IL_02b7;
					}
				}
				obj2 = "";
				goto IL_02b7;
			}
			default:
				{
					list.Add("Aucune conversion verticale n'a été appliquée : les altitudes sont celles des fichiers source.");
					break;
				}
				IL_02b7:
				obj[3] = (string)obj2;
				obj[4] = "). Les cotes ne sont plus des altitudes.";
				list.Add(string.Concat(obj));
				break;
				IL_01e2:
				list.Add(obj3 + (string?)obj4 + ").");
				break;
			}
			if (datumContext.Offset != 0.0)
			{
				list.Add("Un décalage vertical constant de " + inv(datumContext.Offset) + " m a été ajouté : les cotes du modèle ne sont plus des altitudes IGN69 exactes.");
			}
			if (datumContext.OriginZ != 0.0)
			{
				list.Add("L'origine verticale du modèle est placée à l'altitude " + inv(datumContext.OriginZ) + " m (Z = 0 dans Rhino).");
			}
		}
		else
		{
			list.Add(flag ? "Heights in this model are IGN78 normal altitudes (Corsica, EPSG:5721), measured from the Corsican levelling system, not from the ellipsoid." : "Heights in this model are IGN69 normal altitudes (NGF-IGN69, EPSG:5720), the levelling datum of mainland France, exactly as IGN delivers them in LiDAR HD. They are counted from the national levelling reference surface (close to mean sea level), not from the GRS 80 ellipsoid.");
			list.Add("A GNSS receiver reports an ellipsoidal height h (above the GRS 80 / WGS 84 ellipsoid). The altitude H follows from H = h − ζ, where ζ is the height anomaly given by IGN's conversion grid (RAF20 for mainland France). In mainland France ζ is about 42 to 56 m (near 44 m in Paris and 49 m on the Côte d'Azur), so mistaking an ellipsoidal height for an altitude is wrong by tens of metres.");
			list.Add("IGN warns that using a grid that does not match the version of the height system or of the GNSS reference frame can shift altitudes by up to about 10 cm. The geoid model (strictly a quasi-geoid) is therefore not interchangeable between versions.");
			if (datumContext.Horizontal != "EPSG:2154")
			{
				list.Add("Horizontal coordinates are in " + datumContext.Horizontal + ", not in the IGN standard Lambert-93; the plug-in converts positions to latitude and longitude through its coordinate reference system library (datum shifts are listed by 'terra crs info').");
			}
			else
			{
				list.Add("Horizontal coordinates are RGF93 / Lambert-93 (EPSG:2154), a conformal conic projection on the GRS 80 ellipsoid. RGF93 coincides with ETRS89 and WGS 84 to about a metre, so GNSS latitude and longitude convert to Lambert-93 without a datum shift. Older data in NTF (Lambert zones I to IV, Clarke 1880 ellipsoid) differ from RGF93 by about a hundred metres and must be converted (a 3-parameter shift is good to about 2 m; IGN's grid does better).");
			}
			string obj7;
			object obj8;
			string[] obj5;
			object obj6;
			switch (datumContext.Mode)
			{
			case HeightMode.EllipsoidalToIgn69:
			{
				obj7 = $"In this model the heights of the source files were treated as ellipsoidal and converted to {(flag ? "IGN78" : "IGN69")} altitudes with the {datumContext.Model ?? "IGN"} grid (H = h − ζ, node by node";
				double? separationMin = datumContext.SeparationMin;
				if (separationMin.HasValue)
				{
					double valueOrDefault7 = separationMin.GetValueOrDefault();
					separationMin = datumContext.SeparationMax;
					if (separationMin.HasValue)
					{
						double valueOrDefault8 = separationMin.GetValueOrDefault();
						obj8 = $", ζ from {inv(valueOrDefault7)} to {inv(valueOrDefault8)} m over the area";
						goto IL_04c5;
					}
				}
				obj8 = "";
				goto IL_04c5;
			}
			case HeightMode.Ign69ToEllipsoidal:
			{
				obj5 = new string[5]
				{
					"In this model the IGN69 altitudes of the source files were converted to ellipsoidal heights with the ",
					datumContext.Model ?? "IGN",
					" grid (h = H + ζ, node by node",
					null,
					null
				};
				double? separationMin = datumContext.SeparationMin;
				if (separationMin.HasValue)
				{
					double valueOrDefault5 = separationMin.GetValueOrDefault();
					separationMin = datumContext.SeparationMax;
					if (separationMin.HasValue)
					{
						double valueOrDefault6 = separationMin.GetValueOrDefault();
						obj6 = $", ζ from {inv(valueOrDefault5)} to {inv(valueOrDefault6)} m over the area";
						goto IL_059a;
					}
				}
				obj6 = "";
				goto IL_059a;
			}
			default:
				{
					list.Add("No vertical conversion was applied: heights are those of the source files.");
					break;
				}
				IL_059a:
				obj5[3] = (string)obj6;
				obj5[4] = "). Heights are no longer altitudes.";
				list.Add(string.Concat(obj5));
				break;
				IL_04c5:
				list.Add(obj7 + (string?)obj8 + ").");
				break;
			}
			if (datumContext.Offset != 0.0)
			{
				list.Add("A constant vertical offset of " + inv(datumContext.Offset) + " m was added: model heights are no longer exact IGN69 altitudes.");
			}
			if (datumContext.OriginZ != 0.0)
			{
				list.Add("The vertical origin of the model is at altitude " + inv(datumContext.OriginZ) + " m (Z = 0 in Rhino).");
			}
		}
		return list;
		static string inv(double v, string f = "0.###")
		{
			return v.ToString(f, CultureInfo.InvariantCulture);
		}
	}

	/// <summary>True when the heights are French levelling altitudes (IGN69, IGN78) or an IGN grid conversion was asked for; the long France-specific notes then apply.</summary>
	public static bool IsFrenchDatum(DatumContext c)
	{
		string v = (c.Vertical ?? "").Trim().ToUpperInvariant();
		bool ignVertical = v == "EPSG:5720" || v == "5720" || v == "EPSG:5721" || v == "5721" || v.Contains("IGN69") || v.Contains("IGN78");
		// a conversion counts as French only with the grid that comes with Terra (RAF20, RAC23); with a grid the person gave, for any place, only the stated systems are named
		string model = (c.Model ?? "").Trim().ToUpperInvariant();
		bool shippedModel = model.StartsWith("RAF", System.StringComparison.Ordinal) || model.StartsWith("RAC", System.StringComparison.Ordinal);
		return ignVertical || ((c.Mode == HeightMode.EllipsoidalToIgn69 || c.Mode == HeightMode.Ign69ToEllipsoidal) && shippedModel);
	}

	/// <summary>Notes for data of any other place: nothing about a country is claimed; the stated systems are named, the unstated ones are said to be unstated.</summary>
	private static IReadOnlyList<string> Generic(bool french, DatumContext c)
	{
		List<string> list = new List<string>();
		string vert = string.IsNullOrWhiteSpace(c.Vertical) ? "" : c.Vertical.Trim();
		string horiz = string.IsNullOrWhiteSpace(c.Horizontal) ? "" : c.Horizontal.Trim();
		if (french)
		{
			list.Add(Conversion(true, c, vert) ?? (vert.Length > 0 ? "Les altitudes de ce modèle sont celles des fichiers source, dans le système vertical " + vert + " ; le module ne les convertit pas." : "Les altitudes de ce modèle sont celles des fichiers source ; leur référence verticale n'est pas indiquée dans les données et le module ne les convertit pas."));
			list.Add("Un récepteur GNSS donne une hauteur ellipsoïdale h (au-dessus de l'ellipsoïde WGS 84 / GRS 80). L'altitude H au-dessus du géoïde s'en déduit par H = h − N, où N est l'ondulation du géoïde donnée par le modèle national ou mondial : confondre une hauteur ellipsoïdale et une altitude peut fausser les cotes de plusieurs dizaines de mètres.");
			list.Add(horiz.Length > 0 ? "Les coordonnées planimétriques sont dans le système " + horiz + " ; le module les convertit en latitude et longitude avec sa bibliothèque de systèmes de coordonnées (les changements de datum sont listés par 'terra crs info')." : "Le système de coordonnées planimétriques n'est pas indiqué ; le module refuse de le deviner (erreur E201).");
			if (c.Offset != 0.0)
			{
				list.Add("Un décalage vertical constant de " + c.Offset.ToString("0.###", CultureInfo.InvariantCulture) + " m a été ajouté : les cotes du modèle ne sont plus celles des données.");
			}
			if (c.OriginZ != 0.0)
			{
				list.Add("L'origine verticale du modèle est placée à la cote " + c.OriginZ.ToString("0.###", CultureInfo.InvariantCulture) + " m (Z = 0 dans Rhino).");
			}
		}
		else
		{
			list.Add(Conversion(false, c, vert) ?? (vert.Length > 0 ? "Heights in this model are those of the source files, in the vertical system " + vert + "; the plug-in does not convert them." : "Heights in this model are those of the source files; their vertical reference is not stated in the data and the plug-in does not convert them."));
			list.Add("A GNSS receiver reports an ellipsoidal height h (above the WGS 84 / GRS 80 ellipsoid). The altitude H above the geoid follows from H = h − N, where N is the geoid undulation given by the national or global model: mistaking an ellipsoidal height for an altitude can be wrong by tens of metres.");
			list.Add(horiz.Length > 0 ? "Horizontal coordinates are in " + horiz + "; the plug-in converts positions to latitude and longitude through its coordinate reference system library (datum shifts are listed by 'terra crs info')." : "The horizontal coordinate system is not stated; the plug-in refuses to guess it (error E201).");
			if (c.Offset != 0.0)
			{
				list.Add("A constant vertical offset of " + c.Offset.ToString("0.###", CultureInfo.InvariantCulture) + " m was added: model heights are no longer those of the data.");
			}
			if (c.OriginZ != 0.0)
			{
				list.Add("The vertical origin of the model is at height " + c.OriginZ.ToString("0.###", CultureInfo.InvariantCulture) + " m (Z = 0 in Rhino).");
			}
		}
		return list;
	}

	/// <summary>The paragraph for a height conversion done with the model named in the context (any place); null when none was done.</summary>
	private static string? Conversion(bool french, DatumContext c, string vert)
	{
		if (c.Mode != HeightMode.EllipsoidalToIgn69 && c.Mode != HeightMode.Ign69ToEllipsoidal)
		{
			return null;
		}
		bool toOrtho = c.Mode == HeightMode.EllipsoidalToIgn69;
		string model = string.IsNullOrWhiteSpace(c.Model) ? (french ? "du lieu" : "of the place") : c.Model.Trim();
		string range = "";
		if (c.SeparationMin.HasValue && c.SeparationMax.HasValue)
		{
			string a = c.SeparationMin.Value.ToString("0.###", CultureInfo.InvariantCulture);
			string b = c.SeparationMax.Value.ToString("0.###", CultureInfo.InvariantCulture);
			range = french ? ", N de " + a + " à " + b + " m sur la zone" : ", N from " + a + " to " + b + " m over the area";
		}
		bool world = model.StartsWith("EGM96", System.StringComparison.OrdinalIgnoreCase);
		string text;
		if (french)
		{
			text = (toOrtho ? "Dans ce modèle, les hauteurs des fichiers source ont été traitées comme des hauteurs ellipsoïdales puis converties en altitudes au-dessus du géoïde avec le modèle " + model + " (H = h − N, nœud par nœud" + range + ")." : "Dans ce modèle, les altitudes des fichiers source (au-dessus du géoïde) ont été converties en hauteurs ellipsoïdales avec le modèle " + model + " (h = H + N, nœud par nœud" + range + "). Les cotes ne sont plus des altitudes.");
			if (world)
			{
				text += " EGM96 est un modèle mondial livré avec le module : sa précision est de l'ordre de 0,5 à 1 m ; un modèle national, quand il existe, est plus précis.";
			}
		}
		else
		{
			text = (toOrtho ? "In this model the heights of the source files were treated as ellipsoidal and converted to heights above the geoid with the " + model + " model (H = h − N, node by node" + range + ")." : "In this model the heights above the geoid of the source files were converted to ellipsoidal heights with the " + model + " model (h = H + N, node by node" + range + "). Heights are no longer altitudes.");
			if (world)
			{
				text += " EGM96 is a world model that comes with the plug-in: its accuracy is about 0.5 to 1 m; a national model, where one exists, is more accurate.";
			}
		}
		return text;
	}

	public static string Text(string lang, DatumContext? context = null, string style = "report")
	{
		IReadOnlyList<string> readOnlyList = Paragraphs(lang, context);
		if (style == "short")
		{
			return string.Join(" ", readOnlyList.Take(2));
		}
		return Title(lang) + "\n\n" + string.Join("\n\n", readOnlyList);
	}

	private static string Esc(string s)
	{
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
			.Replace("\"", "&quot;");
	}

	public static string Html(string lang, DatumContext? context = null)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<h2>").Append(Esc(Title(lang))).Append("</h2>");
		foreach (string item in Paragraphs(lang, context))
		{
			stringBuilder.Append("<p lang=\"").Append(NormalizeLanguage(lang)).Append("\">")
				.Append(Esc(item))
				.Append("</p>");
		}
		return stringBuilder.ToString();
	}

	public static string HtmlBilingual(DatumContext? context = null)
	{
		return Html("en", context) + Html("fr", context);
	}
}
