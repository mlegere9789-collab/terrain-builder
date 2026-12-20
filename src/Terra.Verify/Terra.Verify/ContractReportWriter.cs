using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public static class ContractReportWriter
{
	/// <summary>The French wording of the fixed texts of the contract report; the English text is the key.</summary>
	private static readonly Dictionary<string, string> French = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["Every model vertex that sits on a source node has the node's exact horizontal position and exact height"] = "Tout sommet du modèle situé sur un nœud de la source a la position horizontale et l'altitude exactes du nœud",
		["Re-sample the built model at all source nodes"] = "Ré-échantillonner le modèle construit à tous les nœuds de la source",
		["0 in double-precision mode; recorded float rounding otherwise"] = "0 en double précision ; sinon l'arrondi en virgule flottante enregistré",
		["Tiles are placed from their embedded georeference; file name and JSON sidecar must agree or the build is blocked"] = "Les dalles sont placées d'après leur géoréférencement intégré ; le nom du fichier et le fichier annexe JSON doivent concorder, sinon la construction est bloquée",
		["Compare three independent placements per tile"] = "Comparer trois positionnements indépendants par dalle",
		["Adjacent tiles join with no duplicated or missing node rows and no half-pixel shift"] = "Les dalles adjacentes se raccordent sans ligne de nœuds en double ou manquante et sans décalage d'un demi-pixel",
		["Node-spacing check across every seam plus seam-versus-interior difference statistics"] = "Contrôle de l'espacement des nœuds à chaque raccord et statistiques des écarts raccord contre intérieur",
		["Spacing = grid step exactly"] = "Espacement = pas de grille exactement",
		["Nodata is never silently turned into elevation; every filled or voided node is reported"] = "Un sans-donnée n'est jamais transformé en altitude sans le dire ; chaque nœud comblé ou laissé vide est signalé",
		["Count and map of nodata nodes before and after"] = "Décompte et carte des nœuds sans donnée avant et après",
		["Exact counts"] = "Décomptes exacts",
		["0.001 m"] = "0,001 m",
		["The surface between nodes is defined by the chosen mode and the plug-in states which; adaptive modes keep every source node within the error bound e"] = "La surface entre les nœuds est définie par le mode choisi et le plug-in dit lequel ; les modes adaptatifs gardent chaque nœud de la source à moins de l'erreur e",
		["Maximum absolute height difference at all source nodes"] = "Écart d'altitude absolu maximal à tous les nœuds de la source",
		["Less than or equal to e"] = "Inférieur ou égal à e",
		["A solid is closed, oriented and manifold, and its volume equals an independent calculation from the source"] = "Un solide est fermé, orienté et sans arête non manifold, et son volume égale un calcul indépendant fait depuis la source",
		["Closure, orientation, Euler check, independent volume integral"] = "Fermeture, orientation, contrôle d'Euler, intégrale de volume indépendante",
		["Relative volume difference 1e-9 for polyhedral solids"] = "Écart relatif de volume 1e-9 pour les solides polyédriques",
		["Vertical exaggeration defaults to 1.000; any other value is stamped on every object name, layer and report"] = "L'exagération verticale vaut 1,000 par défaut ; toute autre valeur est inscrite sur chaque nom d'objet, chaque calque et chaque rapport",
		["Automated name and metadata check"] = "Contrôle automatique des noms et des métadonnées",
		["Exact"] = "Exact",
		["The same inputs and job file produce identical geometry on the same Rhino build"] = "Les mêmes entrées et le même fichier de job produisent une géométrie identique avec la même version de Rhino",
		["Geometry hash comparison across runs"] = "Comparaison de l'empreinte de la géométrie d'une exécution à l'autre",
		["Identical hash"] = "Empreinte identique",
		["The report never claims better than the source accuracy"] = "Le rapport ne prétend jamais faire mieux que la précision de la source",
		["Fixed wording generated from source metadata"] = "Texte fixe produit à partir des métadonnées de la source",
		["Not applicable"] = "Sans objet",
		["By default the terrain is ground only: buildings and vegetation are excluded"] = "Par défaut le terrain est le sol seul : bâtiments et végétation sont exclus",
		["Product type check (MNT) or point classes"] = "Contrôle du type de produit (MNT) ou des classes de points",
		["Euler characteristic V-E+F"] = "Caractéristique d'Euler S-A+F",
		["RMS dz"] = "dz quadratique moyen",
		["base design rules"] = "règles de conception de la base",
		["canonical geometry hash (order independent)"] = "empreinte canonique de la géométrie (indépendante de l'ordre)",
		["connected components"] = "composantes connexes",
		["degenerate triangles"] = "triangles dégénérés",
		["duplicate vertices"] = "sommets en double",
		["geometry hash (SHA-256, vertex and triangle arrays)"] = "empreinte de la géométrie (SHA-256, tableaux de sommets et de triangles)",
		["grid step of the source"] = "pas de grille de la source",
		["hash length"] = "longueur de l'empreinte",
		["height offset"] = "décalage d'altitude",
		["independent method"] = "méthode indépendante",
		["independent volume"] = "volume indépendant",
		["max |dz|"] = "|dz| max",
		["max |dz| at those vertices"] = "|dz| max à ces sommets",
		["mean dz"] = "dz moyen",
		["mesh volume"] = "volume du maillage",
		["model scale"] = "échelle du modèle",
		["nodata nodes in the area (re-counted from the source)"] = "nœuds sans donnée dans la zone (recomptés depuis la source)",
		["nodes where the model invents a surface over nodata"] = "nœuds où le modèle invente une surface sur un sans-donnée",
		["relative difference"] = "écart relatif",
		["rotation"] = "rotation",
		["source accuracy"] = "précision de la source",
		["source horizontal accuracy limit (IGN, RMSE)"] = "limite de précision horizontale de la source (IGN, EQM)",
		["source nodes checked"] = "nœuds de la source contrôlés",
		["source vertical accuracy limit (IGN, RMSE)"] = "limite de précision verticale de la source (IGN, EQM)",
		["stored hash compared"] = "empreinte enregistrée comparée",
		["stored hashes compared"] = "empreintes enregistrées comparées",
		["surface area, independent"] = "aire de surface, indépendante",
		["surface area, mesh (sum of triangle areas)"] = "aire de surface, maillage (somme des aires des triangles)",
		["surface area, relative difference"] = "aire de surface, écart relatif",
		["tolerance"] = "tolérance",
		["valid nodes not covered by the model"] = "nœuds valides non couverts par le modèle",
		["vertical exaggeration"] = "exagération verticale",
		["vertices / edges / faces"] = "sommets / arêtes / faces",
		["vertices on source nodes"] = "sommets sur des nœuds de la source",
		["volume centroid, independent (x, y, z)"] = "centre de gravité du volume, indépendant (x, y, z)",
		["volume centroid, largest coordinate difference"] = "centre de gravité du volume, plus grand écart de coordonnée",
		["volume centroid, mesh (x, y, z)"] = "centre de gravité du volume, maillage (x, y, z)",
		["worst node (column, row)"] = "pire nœud (colonne, ligne)",
		["Versions and environment"] = "Versions et environnement",
		["Input files (SHA-256)"] = "Fichiers d'entrée (SHA-256)",
		["Data capture"] = "Acquisition des données",
		["Acknowledged warnings"] = "Avertissements acquittés",
		["Build log"] = "Journal de construction",
		["Attribution"] = "Attribution",
		["Guarantees AC-1 to AC-10"] = "Garanties AC-1 à AC-10",
		["Numbers behind each result"] = "Les chiffres derrière chaque résultat",
		["Versions and hashes"] = "Versions et empreintes",
		["Quantity"] = "Grandeur",
		["Value"] = "Valeur",
		["Unit"] = "Unité",
		["Item"] = "Élément",
		["File"] = "Fichier",
		["Guarantee"] = "Garantie",
		["Result"] = "Résultat",
		["Evidence"] = "Éléments",
		["Tolerance"] = "Tolérance",
		["Numbers"] = "Chiffres",
		["Plug-in"] = "Plug-in",
		["Machine"] = "Machine",
		["Runtime"] = "Exécution",
		["Job SHA-256"] = "SHA-256 du job",
		["Geometry hash"] = "Empreinte de la géométrie",
		["Canonical geometry hash"] = "Empreinte canonique de la géométrie"
	};

	/// <summary>A fixed text of the report in the language of the run.</summary>
	/// <summary>A value of the report as shown: in French each number written the invariant way ("2,025", "0.001") is written the French way ("2 025", "0,001"), alone or in a list "a / b / c". The JSON keeps the invariant text.</summary>
	private static string V(string value)
	{
		if (!Localization.French || string.IsNullOrEmpty(value))
		{
			return value;
		}
		string[] parts = value.Split(new[] { " / " }, System.StringSplitOptions.None);
		for (int i = 0; i < parts.Length; i++)
		{
			string p = parts[i];
			int e = p.IndexOf('E');
			string head = e > 0 ? p.Substring(0, e) : p;
			string tail = e > 0 ? p.Substring(e) : "";
			parts[i] = FrFormat.FromInvariantNumber(head) + tail;
		}
		return string.Join(" / ", parts);
	}

	private static string L(string english)
	{
		if (!Localization.French)
		{
			return english;
		}
		if (French.TryGetValue(english, out string fr))
		{
			return fr;
		}
		if (english == "nodes with dz = 0")
		{
			return "nœuds avec dz = 0";
		}
		// the labels of the dz histogram carry their limits ("nodes with dz in (1E-09, 1E-06]"): the words in French, the limits with the French decimal comma
		Match range = Regex.Match(english, "^nodes with dz in \\((.+), (.+)\\]$", RegexOptions.CultureInvariant);
		if (range.Success)
		{
			return "nœuds avec dz dans (" + V(range.Groups[1].Value) + " ; " + V(range.Groups[2].Value) + "]";
		}
		Match over = Regex.Match(english, "^nodes with dz > (.+)$", RegexOptions.CultureInvariant);
		if (over.Success)
		{
			return "nœuds avec dz > " + V(over.Groups[1].Value);
		}
		return english;
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly (string id, string guarantee, string measuredBy, string tolerance)[] Plan = new(string, string, string, string)[10]
	{
		("AC-1", "Every model vertex that sits on a source node has the node's exact horizontal position and exact height", "Re-sample the built model at all source nodes", "0 in double-precision mode; recorded float rounding otherwise"),
		("AC-2", "Tiles are placed from their embedded georeference; file name and JSON sidecar must agree or the build is blocked", "Compare three independent placements per tile", "0.001 m"),
		("AC-3", "Adjacent tiles join with no duplicated or missing node rows and no half-pixel shift", "Node-spacing check across every seam plus seam-versus-interior difference statistics", "Spacing = grid step exactly"),
		("AC-4", "Nodata is never silently turned into elevation; every filled or voided node is reported", "Count and map of nodata nodes before and after", "Exact counts"),
		("AC-5", "The surface between nodes is defined by the chosen mode and the plug-in states which; adaptive modes keep every source node within the error bound e", "Maximum absolute height difference at all source nodes", "Less than or equal to e"),
		("AC-6", "A solid is closed, oriented and manifold, and its volume equals an independent calculation from the source", "Closure, orientation, Euler check, independent volume integral", "Relative volume difference 1e-9 for polyhedral solids"),
		("AC-7", "Vertical exaggeration defaults to 1.000; any other value is stamped on every object name, layer and report", "Automated name and metadata check", "Exact"),
		("AC-8", "The same inputs and job file produce identical geometry on the same Rhino build", "Geometry hash comparison across runs", "Identical hash"),
		("AC-9", "The report never claims better than the source accuracy", "Fixed wording generated from source metadata", "Not applicable"),
		("AC-10", "By default the terrain is ground only: buildings and vegetation are excluded", "Product type check (MNT) or point classes", "Exact")
	};

	private static string G(double v)
	{
		if (!double.IsNaN(v))
		{
			if (!double.IsInfinity(v))
			{
				return v.ToString("R", Inv);
			}
			return "infinity";
		}
		return "n/a";
	}

	private static string N(long v)
	{
		return v.ToString("N0", Inv);
	}

	public static IReadOnlyList<Metric> NumbersFor(string id, VerificationReport r, ContractMeta m)
	{
		List<Metric> list = new List<Metric>();
		NodeCheck nodes = r.Nodes;
		TopologyReport topology = r.Topology;
		switch (id)
		{
		case "AC-1":
			list.Add(new Metric("vertices on source nodes", N(nodes.VerticesOnNodes)));
			list.Add(new Metric("max |dz| at those vertices", G(nodes.MaxAbsAtVertices), "m"));
			list.Add(new Metric("tolerance", G(r.Tolerance), "m"));
			break;
		case "AC-4":
			list.Add(new Metric("nodata nodes in the area (re-counted from the source)", N(nodes.NodataNodes)));
			list.Add(new Metric("nodes where the model invents a surface over nodata", N(nodes.NodataInvented)));
			break;
		case "AC-5":
		{
			list.Add(new Metric("source nodes checked", N(nodes.NodesChecked)));
			list.Add(new Metric("max |dz|", G(nodes.MaxAbs), "m"));
			list.Add(new Metric("RMS dz", G(nodes.Rms), "m"));
			list.Add(new Metric("mean dz", G(nodes.Mean), "m"));
			list.Add(new Metric("worst node (column, row)", $"{nodes.WorstCol}, {nodes.WorstRow}"));
			list.Add(new Metric("valid nodes not covered by the model", N(nodes.UncoveredUnexpected)));
			for (int i = 0; i < Verifier.HistogramEdges.Length && i < nodes.Histogram.Length; i++)
			{
				list.Add(new Metric((i == 0) ? "nodes with dz = 0" : ((i == Verifier.HistogramEdges.Length - 1) ? System.FormattableString.Invariant($"nodes with dz > {Verifier.HistogramEdges[i - 1]:G}") : System.FormattableString.Invariant($"nodes with dz in ({Verifier.HistogramEdges[i - 1]:G}, {Verifier.HistogramEdges[i]:G}]")), N(nodes.Histogram[i]), "m"));
			}
			break;
		}
		case "AC-6":
		{
			list.Add(new Metric("vertices / edges / faces", $"{N(topology.Vertices)} / {N(topology.Edges)} / {N(topology.Faces)}"));
			list.Add(new Metric("Euler characteristic V-E+F", topology.EulerCharacteristic.ToString(Inv)));
			list.Add(new Metric("connected components", topology.Components.ToString(Inv)));
			list.Add(new Metric("degenerate triangles", N(topology.DegenerateTriangles)));
			list.Add(new Metric("duplicate vertices", N(topology.DuplicateVertices)));
			list.Add(new Metric("mesh volume", G(r.VolumeMesh), "m3"));
			if (r.VolumeApplicable)
			{
				list.Add(new Metric("independent volume", G(r.VolumeIndependent), "m3"));
				list.Add(new Metric("relative difference", r.VolumeRelDiff.ToString("E3", Inv)));
			}
			else
			{
				list.Add(new Metric("independent volume", "not applicable (surface-only build)"));
			}
			SolidMeasures meshMeasures = r.MeshMeasures;
			if ((object)meshMeasures == null)
			{
				break;
			}
			SolidMeasures independentMeasures = r.IndependentMeasures;
			if ((object)independentMeasures != null)
			{
				list.Add(new Metric("surface area, mesh (sum of triangle areas)", G(meshMeasures.Area), "m2"));
				list.Add(new Metric("surface area, independent", G(independentMeasures.Area), "m2"));
				list.Add(new Metric("surface area, relative difference", ((meshMeasures.Area != 0.0) ? (Math.Abs(meshMeasures.Area - independentMeasures.Area) / meshMeasures.Area) : 0.0).ToString("E3", Inv)));
				list.Add(new Metric("volume centroid, mesh (x, y, z)", $"{G(meshMeasures.Cx)}, {G(meshMeasures.Cy)}, {G(meshMeasures.Cz)}", "m"));
				list.Add(new Metric("volume centroid, independent (x, y, z)", $"{G(independentMeasures.Cx)}, {G(independentMeasures.Cy)}, {G(independentMeasures.Cz)}", "m"));
				list.Add(new Metric("volume centroid, largest coordinate difference", G(independentMeasures.MaxCentroidDifference(meshMeasures)), "m"));
				list.Add(new Metric("independent method", independentMeasures.Method));
				if (independentMeasures.Rules.Length > 0)
				{
					list.Add(new Metric("base design rules", independentMeasures.Rules));
				}
			}
			break;
		}
		case "AC-7":
			list.Add(new Metric("vertical exaggeration", G(r.Transform.Exaggeration)));
			list.Add(new Metric("height offset", G(r.Transform.ZOffset), "m"));
			list.Add(new Metric("model scale", G(r.Transform.Scale)));
			list.Add(new Metric("rotation", G(r.Transform.RotationDeg), "deg"));
			break;
		case "AC-8":
			list.Add(new Metric("geometry hash (SHA-256, vertex and triangle arrays)", r.GeometryHash));
			list.Add(new Metric("hash length", $"{r.GeometryHash.Length} hex characters = 256 bits"));
			if (m.CanonicalHash != null)
			{
				list.Add(new Metric("canonical geometry hash (order independent)", m.CanonicalHash));
			}
			if (m.StoredHash != null)
			{
				list.Add(new Metric("stored hash compared", m.StoredHash));
			}
			else
			{
				list.Add(new Metric("stored hashes compared", "0 (no earlier hash was supplied: rebuild and compare to check)"));
			}
			break;
		case "AC-9":
			if (SourceAccuracy.IsIgn(m.Attribution))
			{
				list.Add(new Metric("source horizontal accuracy limit (IGN, RMSE)", "0.50", "m"));
				list.Add(new Metric("source vertical accuracy limit (IGN, RMSE)", "0.10", "m"));
				list.Add(new Metric("grid step of the source", "0.5", "m"));
			}
			else
			{
				list.Add(new Metric("source accuracy", "stated by the data provider; this report does not claim better"));
			}
			break;
		}
		if (m.Facts.TryGetValue(id, out IReadOnlyList<Metric> value))
		{
			list.AddRange(value);
		}
		return list;
	}

	public static IReadOnlyList<ContractRow> Rows(VerificationReport r, ContractMeta m)
	{
		List<ContractRow> list = new List<ContractRow>();
		(string, string, string, string)[] plan = Plan;
		for (int i = 0; i < plan.Length; i++)
		{
			(string, string, string, string) tuple = plan[i];
			string id = tuple.Item1;
			string item = tuple.Item2;
			string item2 = tuple.Item3;
			string item3 = tuple.Item4;
			Guarantee guarantee = r.Guarantees.FirstOrDefault((Guarantee x) => x.Id == id);
			list.Add(new ContractRow(id, item, item2, item3, guarantee?.Status ?? "NA", guarantee?.Detail ?? "not evaluated", NumbersFor(id, r, m)));
		}
		return list;
	}

	private static string E(string s)
	{
		return WebUtility.HtmlEncode(s);
	}

	public static string ToHtml(VerificationReport r, ContractMeta m)
	{
		IReadOnlyList<ContractRow> readOnlyList = Rows(r, m);
		StringBuilder sb = new StringBuilder();
		sb.Append("<!doctype html><html lang=\"" + Bi.T("en", "fr") + "\"><head><meta charset=\"utf-8\"><title>").Append(E(m.Title)).Append("</title><style>body{font:14px system-ui,sans-serif;max-width:980px;margin:2em auto;color:#1a2238}h1{font-size:22px}h2{font-size:16px;margin-top:1.6em}table{border-collapse:collapse;width:100%}td,th{border:1px solid #cfd6e4;padding:4px 8px;text-align:left;vertical-align:top}th{background:#1a2238;color:#fff}.PASS{color:#1b7f3a;font-weight:600}.FAIL{color:#b3261e;font-weight:700}.NA,.INFO{color:#5b6475}code{font-size:12px;word-break:break-all}.badge{display:inline-block;padding:2px 10px;border-radius:4px;color:#fff;font-weight:700}.ok{background:#1b7f3a}.bad{background:#b3261e}</style></head><body>");
		sb.Append("<h1>").Append(E(m.Title)).Append("</h1><p><span class=\"badge ")
			.Append(r.Verified ? "ok" : "bad")
			.Append("\">")
			.Append(E(r.StatusBadge))
			.Append("</span> &middot; ")
			.Append(E((m.LayerName.Length > 0) ? m.LayerName : m.PartName))
			.Append(Bi.T(" &middot; mode ", " &middot; mode "))
			.Append(E(r.Mode))
			.Append(" &middot; ")
			.Append((m.StampUtc ?? r.StampUtc).ToString("u", Inv))
			.Append("</p>");
		sb.Append(Bi.T("<p>This model reproduces the supplied elevation data under the stated rules. It cannot be more accurate than the source. ", "<p>Ce modèle reproduit les données d'altitude fournies selon les règles indiquées. Il ne peut pas être plus précis que la source. ")).Append(E(SourceAccuracy.Statement(m.Attribution))).Append("</p>");
		sb.Append("<table><tr><th>ID</th><th>" + L("Guarantee") + "</th><th>" + L("Tolerance") + "</th><th>" + L("Result") + "</th><th>" + L("Numbers") + "</th></tr>");
		foreach (ContractRow item in readOnlyList)
		{
			sb.Append("<tr><td>").Append(item.Id).Append("</td><td>")
				.Append(E(L(item.Guarantee)))
				.Append(Bi.T("<br><small>Measured by: ", "<br><small>Mesuré par : "))
				.Append(E(L(item.MeasuredBy)))
				.Append("</small></td><td>")
				.Append(E(L(item.Tolerance)))
				.Append("</td><td class=\"")
				.Append(item.Status)
				.Append("\">")
				.Append(item.Status)
				.Append("</td><td>");
			foreach (Metric number in item.Numbers)
			{
				sb.Append(E(L(number.Label))).Append(": <b>").Append(E(V(number.Value)))
					.Append("</b> ")
					.Append(E(number.Unit))
					.Append("<br>");
			}
			sb.Append("<small>").Append(E(item.Evidence)).Append("</small></td></tr>");
		}
		sb.Append("</table>");
		sb.Append("<h2>" + L("Versions and environment") + "</h2><table>");
		Kv("Plug-in", m.PluginVersion);
		Kv("Rhino", m.RhinoVersion);
		Kv(L("Runtime"), m.Runtime);
		Kv(L("Machine"), m.Machine);
		Kv(L("Job SHA-256"), m.JobSha256);
		Kv(L("Geometry hash"), r.GeometryHash);
		if (m.CanonicalHash != null)
		{
			Kv(L("Canonical geometry hash"), m.CanonicalHash);
		}
		sb.Append("</table><h2>" + L("Input files (SHA-256)") + "</h2><table><tr><th>" + L("File") + "</th><th>SHA-256</th></tr>");
		foreach (var (path, value) in m.Sources)
		{
			sb.Append("<tr><td>").Append(E(Path.GetFileName(path))).Append("</td><td><code>")
				.Append(value)
				.Append("</code></td></tr>");
		}
		sb.Append("</table>");
		foreach (string note in r.Notes)
		{
			sb.Append("<p>").Append(E(note)).Append("</p>");
		}
		if (r.Tables != null)
		{
			foreach (ReportTable table in r.Tables)
			{
				sb.Append("<h2>").Append(E(table.Title)).Append("</h2>");
				if (table.Caption.Length > 0)
				{
					sb.Append("<p>").Append(E(table.Caption)).Append("</p>");
				}
				sb.Append("<table><tr>");
				foreach (string item2 in table.Header)
				{
					sb.Append("<th>").Append(E(item2)).Append("</th>");
				}
				sb.Append("</tr>");
				foreach (IReadOnlyList<string> row in table.Rows)
				{
					sb.Append("<tr>");
					foreach (string item3 in row)
					{
						sb.Append("<td>").Append(E(item3)).Append("</td>");
					}
					sb.Append("</tr>");
				}
				sb.Append("</table>");
			}
		}
		CaptureCensus capture = m.Capture;
		if ((object)capture != null)
		{
			sb.Append("<h2>" + L("Data capture") + "</h2><p>").Append(E(capture.Describe())).Append(" (")
				.Append(capture.Tiles)
				.Append(Bi.T(" tile(s)).</p><p>", " dalle(s)).</p><p>"))
				.Append(E(Messages.W307(capture.AcquisitionFrom, capture.AcquisitionTo).Text))
				.Append("</p>");
		}
		if (m.Acknowledged.Count > 0)
		{
			sb.Append("<h2>" + L("Acknowledged warnings") + "</h2><ul>").Append(string.Concat(m.Acknowledged.Select((string a) => "<li>" + E(a) + "</li>"))).Append("</ul>");
		}
		if (m.BuildLog.Count > 0)
		{
			sb.Append("<h2>" + L("Build log") + "</h2><pre>").Append(E(string.Join("\n", m.BuildLog))).Append("</pre>");
		}
		sb.Append("<h2>" + L("Attribution") + "</h2><p>" + Bi.T("Source credit: ", "Mention des données : ")).Append(E(CreditText(m))).Append(string.IsNullOrWhiteSpace(m.License) ? "." : ". " + E(m.License) + ".").Append("</p></body></html>");
		return sb.ToString();
		void Kv(string k, string v)
		{
			sb.Append("<tr><td>").Append(E(k)).Append("</td><td><code>")
				.Append(E(v))
				.Append("</code></td></tr>");
		}
	}

	public static string ToJson(VerificationReport r, ContractMeta m)
	{
		IReadOnlyList<ContractRow> source = Rows(r, m);
		return JsonSerializer.Serialize(new
		{
			title = m.Title,
			status = r.StatusBadge,
			verified = r.Verified,
			mode = r.Mode,
			stamp_utc = (m.StampUtc ?? r.StampUtc).ToString("o", Inv),
			plugin = m.PluginVersion,
			rhino = m.RhinoVersion,
			runtime = m.Runtime,
			machine = m.Machine,
			layer = m.LayerName,
			part = m.PartName,
			job_sha256 = m.JobSha256,
			geometry_hash = r.GeometryHash,
			canonical_geometry_hash = m.CanonicalHash,
			stored_hash = m.StoredHash,
			attribution = m.Attribution,
			license = m.License,
			source_accuracy_statement = SourceAccuracy.Statement(m.Attribution),
			sources = Enumerable.Select(m.Sources, ((string Path, string Sha256) s) => new
			{
				path = s.Path,
				sha256 = s.Sha256
			}),
			guarantees = source.Select((ContractRow x) => new
			{
				id = x.Id,
				guarantee = x.Guarantee,
				measured_by = x.MeasuredBy,
				tolerance = x.Tolerance,
				status = x.Status,
				evidence = x.Evidence,
				numbers = x.Numbers.Select((Metric n) => new
				{
					label = n.Label,
					value = n.Value,
					unit = n.Unit
				})
			}),
			notes = r.Notes,
			tables = r.Tables?.Select((ReportTable t) => new
			{
				title = t.Title,
				caption = t.Caption,
				header = t.Header,
				rows = t.Rows
			}),
			acknowledged = m.Acknowledged,
			capture = ((m.Capture == null) ? null : new
			{
				acquisition_from = m.Capture.AcquisitionFrom,
				acquisition_to = m.Capture.AcquisitionTo,
				missions = m.Capture.Missions,
				editions = m.Capture.Editions,
				sensors = m.Capture.Sensors,
				points = m.Capture.Points,
				tiles = m.Capture.Tiles,
				warning = Messages.W307(m.Capture.AcquisitionFrom, m.Capture.AcquisitionTo).Text
			}),
			origin_distance_km = m.OriginDistanceKm
		}, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}

	/// <summary>The credit the contract prints: the one recorded for the job, or the "not recorded" text (never an empty credit).</summary>
	internal static string CreditText(ContractMeta m)
	{
		return string.IsNullOrWhiteSpace(m.Attribution) ? Credit.NotRecordedText : m.Attribution;
	}

	/// <summary>The licence beside the credit, wrapped by <paramref name="before"/> and <paramref name="after"/>; with no licence only <paramref name="whenNone"/> follows the credit.</summary>
	internal static string LicenceText(ContractMeta m, string before, string after, string whenNone = null)
	{
		if (string.IsNullOrWhiteSpace(m.License))
		{
			return whenNone ?? after;
		}
		return before + m.License + after;
	}

	public static PdfDocument ToPdf(VerificationReport r, ContractMeta m)
	{
		IReadOnlyList<ContractRow> readOnlyList = Rows(r, m);
		PdfDocument pdfDocument = new PdfDocument(m.Title, "Terrain Builder " + m.PluginVersion + " - " + m.Title, CreditText(m) + LicenceText(m, " (", ")", ""))
		{
			CreatedUtc = (m.StampUtc ?? r.StampUtc)
		};
		pdfDocument.AddHeading(m.Title, 0);
		pdfDocument.AddBadgeLine((m.LayerName.Length > 0) ? m.LayerName : m.PartName, r.Verified ? "VERIFIED" : "FAILED VERIFICATION", "mode " + r.Mode + ", " + (m.StampUtc ?? r.StampUtc).ToString("u", Inv));
		pdfDocument.AddParagraph(Bi.T("This model reproduces the supplied elevation data under the stated rules. It cannot be more accurate than the source. ", "Ce modèle reproduit les données d'altitude fournies selon les règles indiquées. Il ne peut pas être plus précis que la source. ") + SourceAccuracy.Statement(m.Attribution));
		pdfDocument.AddHeading(L("Guarantees AC-1 to AC-10"));
		pdfDocument.AddTable(new string[4] { "ID", L("Guarantee"), L("Result"), L("Evidence") }, readOnlyList.Select((ContractRow x) => new string[4] { x.Id, L(x.Guarantee), x.Status, x.Evidence }), new double[4] { 0.7, 3.2, 1.0, 5.0 }, 2);
		pdfDocument.AddHeading(L("Numbers behind each result"));
		foreach (ContractRow item in readOnlyList)
		{
			pdfDocument.AddHeading(item.Id + "  " + item.Status, 2);
			pdfDocument.AddParagraph(Bi.T($"Tolerance: {item.Tolerance}. Measured by: {item.MeasuredBy}.", Terra.Core.FrFormat.Invariant($"Tolérance : {L(item.Tolerance)}. Mesuré par : {L(item.MeasuredBy)}.")));
			pdfDocument.AddTable(new string[3] { L("Quantity"), L("Value"), L("Unit") }, item.Numbers.Select((Metric n) => new string[3] { L(n.Label), V(n.Value), n.Unit }), new double[3] { 4.0, 3.5, 0.8 });
		}
		pdfDocument.AddHeading(L("Versions and hashes"));
		pdfDocument.AddTable(new string[2] { L("Item"), L("Value") }, new string[7][]
		{
			new string[2] { "Plug-in", m.PluginVersion },
			new string[2] { "Rhino", m.RhinoVersion },
			new string[2] { L("Runtime"), m.Runtime },
			new string[2] { "Machine", m.Machine },
			new string[2] { L("Job SHA-256"), m.JobSha256 },
			new string[2] { L("Geometry hash"), r.GeometryHash },
			new string[2]
			{
				L("Canonical geometry hash"),
				m.CanonicalHash ?? "-"
			}
		}, new double[2] { 1.4, 5.0 });
		pdfDocument.AddHeading(L("Input files (SHA-256)"));
		pdfDocument.AddTable(new string[2] { L("File"), "SHA-256" }, m.Sources.Select<(string, string), string[]>(((string Path, string Sha256) s) => new string[2]
		{
			Path.GetFileName(s.Path),
			s.Sha256
		}), new double[2] { 2.2, 5.0 });
		foreach (string note in r.Notes)
		{
			pdfDocument.AddParagraph(note);
		}
		if (r.Tables != null)
		{
			foreach (ReportTable table in r.Tables)
			{
				pdfDocument.AddHeading(table.Title);
				if (table.Caption.Length > 0)
				{
					pdfDocument.AddParagraph(table.Caption);
				}
				pdfDocument.AddTable(table.Header.ToArray(), table.Rows.Select((IReadOnlyList<string> row) => row.ToArray()), Enumerable.Repeat(7.2 / (double)table.Header.Count, table.Header.Count).ToArray());
			}
		}
		CaptureCensus capture = m.Capture;
		if ((object)capture != null)
		{
			pdfDocument.AddHeading(L("Data capture"));
			pdfDocument.AddParagraph(capture.Describe() + Bi.T($" ({capture.Tiles} tile(s)).", Terra.Core.FrFormat.Invariant($" ({capture.Tiles} dalle(s)).")));
			pdfDocument.AddParagraph(Messages.W307(capture.AcquisitionFrom, capture.AcquisitionTo).Text);
		}
		pdfDocument.AddHeading(L("Attribution"));
		pdfDocument.AddParagraph(Bi.T("Source credit: ", "Mention des données : ") + CreditText(m) + LicenceText(m, ". ", "."));
		return pdfDocument;
	}
}
