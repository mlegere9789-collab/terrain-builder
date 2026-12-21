using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Terra.Core;
using Terra.Env;
using Terra.Install;

/// <summary>
/// The texts at the root of the offline package, generated from the current product (QC-4 M-2): README.md and README.fr.md, manifest.yml and the manual as web pages in both languages. Before this, the package
/// shipped the files recovered from the first delivery (version 1.0.0, "working title", a network statement that named one agency and said nothing of the other services), which were false for this version.
/// Nothing here is typed by hand that the product can say itself: the version comes from the one place (Directory.Build.props, read back through <see cref="ProductVersion"/>), the manual from the manual builder,
/// and the network statement from <see cref="NetworkStatement"/>, which is generated from the provider lists.
/// </summary>
internal static class PackageDocs
{
	/// <summary>The files written, with their contents, for a version. Names are the ones at the package root.</summary>
	public static IReadOnlyList<KeyValuePair<string, string>> Files(string version, string fullVersion, string url)
	{
		YakManifest manifest = TerrainManifest.For(version, url);
		manifest.Icon = "";
		var list = new List<KeyValuePair<string, string>>
		{
			new KeyValuePair<string, string>("README.md", Readme(version, fullVersion, french: false)),
			new KeyValuePair<string, string>("README.fr.md", Readme(version, fullVersion, french: true)),
			new KeyValuePair<string, string>("manifest.yml", manifest.ToYaml()),
			new KeyValuePair<string, string>("manual.en.html", Manual.BuildHtml("en", version)),
			new KeyValuePair<string, string>("manual.fr.html", Manual.BuildHtml("fr", version))
		};
		return list;
	}

	/// <summary>Writes the files into the folder (UTF-8, no byte-order mark, LF line ends), and returns their paths.</summary>
	public static List<string> Write(string folder, string version, string fullVersion, string url)
	{
		Directory.CreateDirectory(folder);
		var paths = new List<string>();
		foreach (KeyValuePair<string, string> f in Files(version, fullVersion, url))
		{
			string path = Path.Combine(folder, f.Key);
			File.WriteAllText(path, f.Value.Replace("\r\n", "\n"), new UTF8Encoding(false));
			paths.Add(path);
		}
		return paths;
	}

	/// <summary>The README: what this is, what has and has not been run, what is in the folder, how to start, and what uses the network. The sentences about the platforms and the Rhino layer are those of START_HERE and docs/RHINO_VERIFICATION.md.</summary>
	public static string Readme(string version, string fullVersion, bool french)
	{
		bool previous = Localization.French;
		Localization.French = french;
		try
		{
			string label = fullVersion.Length > version.Length ? fullVersion.Substring(version.Length) : "";
			StringBuilder sb = new StringBuilder();
			if (!french)
			{
				sb.Append("# Terrain Builder ").Append(fullVersion).Append(" - a Rhino 8 plug-in for audited LiDAR terrain, for any place on Earth\n\n");
				sb.Append("Terrain Builder reads elevation rasters, LiDAR point clouds and photos in any coordinate system, **audits the data first**, builds an exact-grid or error-bounded mesh or a closed solid, then **re-measures what it built against the source** and writes a verification report. It lists the data published for a place (elevation, LiDAR, buildings, images), and can draw trees, plants, figures, city buildings, materials, sun and shadow studies and renders. English and French.\n\n");
				sb.Append("**Start with `START_HERE.md`** (English) or `START_HERE.fr.md` (français), in this folder: what it is, how to install it, what to try first, and how to report a problem. The full manual is `manual.en.html` / `manual.fr.html` (also `TerrainHelp` in Rhino).\n\n");
				sb.Append("## What has and has not been run\n\n");
				sb.Append("- The Rhino-independent core (reading, audit, surfaces, solids, verification, exports, coordinate systems, the data finder, sun, plants, city, site report, materials, rendering) is covered by automatic tests that run without Rhino.\n");
				sb.Append("- The Rhino layer (commands, windows, panel, Grasshopper components, objects, undo) is compiled against RhinoCommon 8.0.23304.9001 but **has never been run inside Rhino by its builders**. `docs/RHINO_VERIFICATION.md` (in French: `docs/RHINO_VERIFICATION.fr.md`, same step numbers) lists every step that only Rhino can settle, with what to send back.\n");
				sb.Append("- Windows 11 and macOS are both intended. Neither has been tried by the builders. On a Mac the plug-in runs on Rhino's .NET runtime and has not been loaded there.\n\n");
				sb.Append("## What is in this folder\n\n");
				sb.Append("| Path | What it is |\n|---|---|\n");
				sb.Append("| `START_HERE.md`, `START_HERE.fr.md` | the easy guide |\n| `manual.en.html`, `manual.fr.html` | the manual (generated from this version) |\n| `net8.0/`, `net7.0/`, `net48/` | the plug-in (`TerrainBuilder.rhp`) and the Grasshopper components (`TerrainBuilder.Gh.gha`) for each Rhino runtime; `net8.0` and `net7.0` hold the same files |\n| `terra.exe`, `terra.cmd`, `terra`, `cli/` | `terra`, the command-line tool (not needed to use the plug-in): `terra.exe` is one program for Windows that needs nothing installed; `terra.cmd` (Windows) and `terra` (macOS, Linux) start `cli/terra.dll` and need the .NET 8 runtime |\n| `LICENSE` | the licence status: the licence is not chosen yet (all rights reserved) |\n| `docs/` | the documents of each module, `RHINO_VERIFICATION.md`, the message codes and the provider notices |\n| `tutorial/`, `samples/` | the example site and scripts |\n| `manifest.yml` | the package manifest (the same one that is inside the `.yak`) |\n| `THIRD-PARTY-NOTICES.md` | the licences of everything that is built in |\n| `sbom.cdx.json` | the software bill of materials (CycloneDX 1.5): name, version, SHA-256, licence and purpose of every program file and of every library and data set that is built in |\n| `SHA256SUMS.txt` | the checksum of every file of this folder |\n\n");
				sb.Append("## The install files\n\n");
				sb.Append("The `.rhi` file and the `.yak` package hold the same layout and the same files, so they are the same bytes under two names: a zip file with `manifest.yml`, `SHA256SUMS`, `signing.json`, `LICENSE`, the folders `net48`, `net7.0` and `net8.0`, the guides and the documents. This is by design: the `.yak` layout is the one Rhino's package manager (Yak) documents, and no other layout that Rhino's `.rhi` installer requires is known to the builders. Whether double-clicking the `.rhi` works was not tried without Rhino (step CO-3 of `docs/RHINO_VERIFICATION.md`); the `.yak` and `terra package install` do the same job. The licence text is inside both files.\n\n");
				sb.Append("## Licence\n\n**The licence is not chosen yet: until the owner chooses one, this copy may not be redistributed.** All rights are reserved (see `LICENSE`). The libraries and data that are built in keep their own licences and credits (see `THIRD-PARTY-NOTICES.md`).\n\n");
				sb.Append("## Version\n\n");
				sb.Append("Version ").Append(version).Append(label.Length > 0 ? " (the label `" + label + "` says that the source of the first delivery was recovered from its delivered binaries; every later module was rebuilt on top of it)" : "").Append(". `TerrainAbout` in Rhino prints the version in use; it must be the same as in the name of this folder.\n\n");
				sb.Append("## The network\n\n");
				sb.Append(NetworkStatement.Full(false)).Append("\n\n");
				sb.Append("The credit and the licence of any data you download are written into every report and export, and listed in `docs/PROVIDER-NOTICES.md`.\n");
			}
			else
			{
				sb.Append("# Terrain Builder ").Append(fullVersion).Append(" - un plug-in Rhino 8 pour un terrain LiDAR contrôlé, en n'importe quel lieu de la Terre\n\n");
				sb.Append("Terrain Builder lit des rasters d'altitude, des nuages de points LiDAR et des photos dans n'importe quel système de coordonnées, **contrôle d'abord les données**, construit un maillage en grille exacte ou à erreur bornée, ou un solide fermé, puis **mesure de nouveau ce qu'il a construit par rapport à la source** et écrit un rapport de vérification. Il liste les données publiées pour un lieu (altitude, LiDAR, bâtiments, images) et peut dessiner des arbres, des plantes, des personnages, des bâtiments de ville, des matériaux, des études de soleil et d'ombre et des rendus. Français et anglais.\n\n");
				sb.Append("**Commencez par `START_HERE.fr.md`** (français) ou `START_HERE.md` (English), dans ce dossier : ce que c'est, comment l'installer, quoi essayer d'abord et comment signaler un problème. Le manuel complet est `manual.fr.html` / `manual.en.html` (et `TerrainHelp` dans Rhino).\n\n");
				sb.Append("## Ce qui a été exécuté et ce qui ne l'a pas été\n\n");
				sb.Append("- Le noyau indépendant de Rhino (lecture, contrôle, surfaces, solides, vérification, exports, systèmes de coordonnées, chercheur de données, soleil, plantes, ville, rapport de site, matériaux, rendu) est couvert par des tests automatiques qui s'exécutent sans Rhino.\n");
				sb.Append("- La couche Rhino (commandes, fenêtres, panneau, composants Grasshopper, objets, annulation) est compilée avec RhinoCommon 8.0.23304.9001 mais **n'a jamais été exécutée dans Rhino par ses auteurs**. `docs/RHINO_VERIFICATION.fr.md` (en anglais : `docs/RHINO_VERIFICATION.md`, mêmes numéros d'étape) liste chaque étape que seul Rhino peut trancher, avec ce qu'il faut renvoyer.\n");
				sb.Append("- Windows 11 et macOS sont tous deux visés. Aucun des deux n'a été essayé par les auteurs. Sur Mac, le plug-in s'exécute sur l'environnement .NET de Rhino et n'y a pas été chargé.\n\n");
				sb.Append("## Contenu de ce dossier\n\n");
				sb.Append("| Chemin | Ce que c'est |\n|---|---|\n");
				sb.Append("| `START_HERE.fr.md`, `START_HERE.md` | le guide facile |\n| `manual.fr.html`, `manual.en.html` | le manuel (généré pour cette version) |\n| `net8.0/`, `net7.0/`, `net48/` | le plug-in (`TerrainBuilder.rhp`) et les composants Grasshopper (`TerrainBuilder.Gh.gha`) pour chaque environnement de Rhino ; `net8.0` et `net7.0` contiennent les mêmes fichiers |\n| `terra.exe`, `terra.cmd`, `terra`, `cli/` | `terra`, l'outil en ligne de commande (inutile pour utiliser le plug-in) : `terra.exe` est un programme unique pour Windows qui n'a rien besoin d'installer ; `terra.cmd` (Windows) et `terra` (macOS, Linux) lancent `cli/terra.dll` et demandent le Runtime .NET 8 |\n| `LICENSE` | l'état de la licence : la licence n'est pas encore choisie (tous droits réservés) |\n| `docs/` | les documents de chaque module, `RHINO_VERIFICATION.md`, les codes de message et les mentions des fournisseurs |\n| `tutorial/`, `samples/` | le site d'exemple et des scripts |\n| `manifest.yml` | le manifeste du paquet (le même que celui qui est dans le `.yak`) |\n| `THIRD-PARTY-NOTICES.md` | les licences de tout ce qui est intégré |\n| `sbom.cdx.json` | la nomenclature logicielle (CycloneDX 1.5) : nom, version, SHA-256, licence et rôle de chaque fichier programme et de chaque bibliothèque et jeu de données intégré |\n| `SHA256SUMS.txt` | la somme de contrôle de chaque fichier de ce dossier |\n\n");
				sb.Append("## Les fichiers d'installation\n\n");
				sb.Append("Le fichier `.rhi` et le paquet `.yak` ont la même disposition et les mêmes fichiers, donc les mêmes octets sous deux noms : un fichier zip avec `manifest.yml`, `SHA256SUMS`, `signing.json`, `LICENSE`, les dossiers `net48`, `net7.0` et `net8.0`, les guides et les documents. C'est voulu : la disposition `.yak` est celle que documente le gestionnaire de paquets de Rhino (Yak), et les auteurs ne connaissent aucune autre disposition qu'exigerait l'installateur `.rhi` de Rhino. Le double-clic sur le `.rhi` n'a pas pu être essayé sans Rhino (étape CO-3 de `docs/RHINO_VERIFICATION.md`) ; le `.yak` et `terra package install` font le même travail. Le texte de la licence est dans les deux fichiers.\n\n");
				sb.Append("## Licence\n\n**La licence n'est pas encore choisie : tant que le propriétaire n'en choisit pas une, cette copie ne peut pas être redistribuée.** Tous les droits sont réservés (voir `LICENSE`). Les bibliothèques et les données intégrées gardent leur propre licence et leurs mentions (voir `THIRD-PARTY-NOTICES.md`).\n\n");
				sb.Append("## Version\n\n");
				sb.Append("Version ").Append(version).Append(label.Length > 0 ? " (l'étiquette `" + label + "` indique que le code source de la première livraison a été récupéré à partir de ses binaires livrés ; chaque module suivant a été reconstruit par-dessus)" : "").Append(". `TerrainAbout` dans Rhino affiche la version utilisée ; elle doit être la même que dans le nom de ce dossier.\n\n");
				sb.Append("## Le réseau\n\n");
				sb.Append(NetworkStatement.Full(true)).Append("\n\n");
				sb.Append("La mention et la licence de toute donnée téléchargée sont écrites dans chaque rapport et chaque export, et listées dans `docs/PROVIDER-NOTICES.md`.\n");
			}
			return sb.ToString();
		}
		finally
		{
			Localization.French = previous;
		}
	}
}
