#!/usr/bin/env python3
"""Writes the string-table entries of fix round Z (the data list, the coordinate-system chooser) into src/Terra.Core/Terra.Strings.Strings.{en,fr}.json.
Idempotent: a key listed here is set to the value below; no other key is touched. Run from the repository root:  python3 tools/fixz/add_strings.py"""
import json, collections

EN = "src/Terra.Core/Terra.Strings.Strings.en.json"
FR = "src/Terra.Core/Terra.Strings.Strings.fr.json"

S = collections.OrderedDict()


def add(key, en, fr):
    S[key] = (en, fr)


# ---- the lines of the data list
add("data.ln.skipped", "Skipped: not elevation data ({0})", "Ignoré : ce ne sont pas des altitudes ({0})")
add("data.ln.photo", "Photo: used to colour the model, not elevation data", "Photo : sert à colorer le modèle, pas des altitudes")
add("data.ln.sidecar", "Companion file: read together with the data files, not elevation data", "Fichier annexe : lu avec les fichiers de données, pas des altitudes")
add("data.ln.checking", "Checking...", "Vérification...")
add("data.ln.ok", "OK: {0}", "OK : {0}")
add("data.ln.needcrs", "Needs a coordinate system ({0})", "Il faut un système de coordonnées ({0})")
add("data.ln.needcrs.unknown", "Needs a coordinate system: the file names one that this plug-in does not know ({0})", "Il faut un système de coordonnées : le fichier en nomme un que le plug-in ne connaît pas ({0})")
add("data.ln.needcrs.next", "The file does not say which coordinate system its numbers are in. Press \"Set the coordinate system...\" for this line, or \"Use the same for all files\". \"Suggest from the data\" proposes the likely ones for you to confirm.", "Le fichier ne dit pas dans quel système ses nombres sont écrits. Appuyez sur « Choisir le système de coordonnées... » pour cette ligne, ou « Le même pour tous les fichiers ». « Proposer d'après les données » propose les plus probables, à confirmer.")
add("data.ln.cannot", "Cannot be read: {0}", "Illisible : {0}")
add("data.ln.note", "note: {0}", "remarque : {0}")
add("data.ln.crs", "CRS {0}", "SC {0}")
add("data.ln.crs.named", "CRS {0} (named by you)", "SC {0} (indiqué par vous)")
add("data.ln.noclass", "Cannot be used as is: no point is classified (every point is class 0), so the ground cannot be told from trees and roofs", "Inutilisable tel quel : aucun point n'est classé (tous sont de classe 0), le sol ne se distingue pas des arbres et des toits")
add("data.ln.noclass.next", "Press Fix on line A-22 of the details to treat every point as ground (the report says so), or classify the file first (PDAL, LAStools or CloudCompare) and add it again.", "Appuyez sur Corriger à la ligne A-22 des détails pour traiter tous les points comme du sol (le rapport le dit), ou classez d'abord le fichier (PDAL, LAStools ou CloudCompare) et ajoutez-le de nouveau.")
add("data.ln.noclass.used", "no point is classified: every point is used as ground", "aucun point n'est classé : tous sont utilisés comme sol")
# why a file is skipped
for k, en, fr in [
    ("tileindex.dxf", "DXF index file", "fichier d'index DXF"),
    ("tileindex.shp", "shapefile index", "index en shapefile"),
    ("tileindex.geojson", "GeoJSON index", "index GeoJSON"),
    ("tileindex.kml", "KML index", "index KML"),
    ("shapefile.part", "part of a shapefile", "élément d'un shapefile"),
    ("map.features", "map features", "objets de carte"),
    ("document.readme", "README or text notes", "notes texte"),
    ("document.metadata", "metadata, XML", "métadonnées, XML"),
    ("document.report", "report or document", "rapport ou document"),
    ("document.table", "table", "tableau"),
    ("document.html", "web page", "page web"),
    ("document.system", "system file", "fichier système"),
    ("document.project", "map project file", "fichier de projet cartographique"),
    ("other", "other file", "autre fichier")]:
    add("data.skip." + k, en, fr)
add("data.skip.tile.next", "A map of tile outlines, not data: use it to find the tile names you need.", "Une carte des contours de dalles, pas des données : servez-vous-en pour trouver les noms de dalles dont vous avez besoin.")
add("data.fail.cad.surface", "this CAD drawing holds 3D surfaces or points, which this plug-in does not read as elevation data", "ce dessin de CAO contient des surfaces ou des points 3D, que le plug-in ne lit pas comme des altitudes")
add("data.fail.cad.surface.next", "Export the surface from the CAD program as GeoTIFF, LAS or LAZ and add that.", "Exportez la surface depuis le logiciel de CAO en GeoTIFF, LAS ou LAZ et ajoutez ce fichier.")
add("data.fail.cad.binary", "this is a binary DXF drawing, which this plug-in does not read", "c'est un dessin DXF binaire, que le plug-in ne lit pas")
add("data.fail.cad.binary.next", "Export the data as GeoTIFF, LAS or LAZ and add that.", "Exportez les données en GeoTIFF, LAS ou LAZ et ajoutez ce fichier.")
add("data.fail.shapefile.points", "this shapefile holds points, which this plug-in does not read as elevation data", "ce shapefile contient des points, que le plug-in ne lit pas comme des altitudes")
add("data.fail.shapefile.points.next", "Export the points as LAS, LAZ or a text file with x, y, z columns and add that.", "Exportez les points en LAS, LAZ ou en fichier texte à colonnes x, y, z et ajoutez ce fichier.")
add("data.fail.archive.unopened", "this archive format is not opened by the plug-in", "ce format d'archive n'est pas ouvert par le plug-in")
add("data.fail.archive.unopened.next", "Extract it with a program of yours (7-Zip, for example) and add the folder, or use a ZIP archive.", "Extrayez-le avec un programme à vous (7-Zip, par exemple) et ajoutez le dossier, ou utilisez une archive ZIP.")
# the status sentence, counted from the lines
add("data.sum2.checking", "{0} being checked", "{0} en cours de vérification")
add("data.sum2.ok.one", "1 file is usable", "1 fichier est utilisable")
add("data.sum2.ok.many", "{0} files are usable", "{0} fichiers sont utilisables")
add("data.sum2.needcrs.one", "1 file needs a coordinate system", "1 fichier a besoin d'un système de coordonnées")
add("data.sum2.needcrs.many", "{0} files need a coordinate system", "{0} fichiers ont besoin d'un système de coordonnées")
add("data.sum2.cannot.one", "1 file cannot be used (see the list for what to do)", "1 fichier est inutilisable (la liste dit quoi faire)")
add("data.sum2.cannot.many", "{0} files cannot be used (the list says what to do for each)", "{0} fichiers sont inutilisables (la liste dit quoi faire pour chacun)")
add("data.sum2.skipped.one", "1 file skipped (not elevation data)", "1 fichier ignoré (pas des altitudes)")
add("data.sum2.skipped.many", "{0} files skipped (not elevation data)", "{0} fichiers ignorés (pas des altitudes)")
add("data.sum2.notes", "{0} companion files only", "{0} fichiers annexes seulement")
add("fix.allclasses", "Every point will be used as ground, including the points that were never classified (class 0); the report says so", "Tous les points seront utilisés comme sol, y compris ceux qui n'ont jamais été classés (classe 0) ; le rapport le dit")

add("data.ln.skipped.map", "Skipped: a map layer of polygon outlines ({0}, {1} shapes), not elevation data", "Ignoré : une couche de carte de contours de polygones ({0}, {1} formes), pas des altitudes")
add("data.ln.skipped.map.one", "Skipped: a map layer of polygon outlines ({0}, 1 shape), not elevation data", "Ignoré : une couche de carte de contours de polygones ({0}, 1 forme), pas des altitudes")
add("data.skip.lidarindex.next", "This is the LiDAR index: it shows which LiDAR tiles cover which area. Use \"Find data for my place...\" to get the LiDAR itself.", "C'est l'index LiDAR : il montre quelles dalles LiDAR couvrent quelle zone. Utilisez « Chercher des données pour mon lieu... » pour obtenir le LiDAR lui-même.")
add("data.sum2.onlymaps.one", "No elevation or LiDAR data in this file. It is a map layer.", "Aucune donnée d'altitude ou LiDAR dans ce fichier. C'est une couche de carte.")
add("data.sum2.onlymaps.many", "No elevation or LiDAR data in these {0} files. They are map layers.", "Aucune donnée d'altitude ou LiDAR dans ces {0} fichiers. Ce sont des couches de carte.")
add("data.sum2.onlyother.one", "No elevation or LiDAR data in this file. It is not elevation data.", "Aucune donnée d'altitude ou LiDAR dans ce fichier. Ce ne sont pas des altitudes.")
add("data.sum2.onlyother.many", "No elevation or LiDAR data in these {0} files. They are not elevation data.", "Aucune donnée d'altitude ou LiDAR dans ces {0} fichiers. Ce ne sont pas des altitudes.")
add("data.sum2.lidarindex", "For the LiDAR index: it shows which LiDAR tiles cover which area; use Find data for my place... to get the LiDAR itself.", "Pour l'index LiDAR : il montre quelles dalles LiDAR couvrent quelle zone ; utilisez Chercher des données pour mon lieu... pour obtenir le LiDAR lui-même.")
add("data.fail.cad.contours", "this CAD drawing holds contour lines or 3D lines, which this plug-in does not turn into a terrain", "ce dessin de CAO contient des courbes de niveau ou des lignes 3D, que le plug-in ne transforme pas en terrain")
add("data.fail.cad.contours.next", "Export the surface they describe as GeoTIFF, LAS or LAZ and add that. Lines saved as a shapefile or GeoJSON can be added as break lines (setting Break lines) beside real elevation data.", "Exportez la surface qu'elles décrivent en GeoTIFF, LAS ou LAZ et ajoutez ce fichier. Des lignes enregistrées en shapefile ou GeoJSON peuvent servir de lignes de rupture (réglage Lignes de rupture) à côté de vraies données d'altitude.")
add("data.fail.shapefile.lines3d", "this shapefile holds 3D lines (contours); the plug-in uses such lines as break lines, not as terrain data", "ce shapefile contient des lignes 3D (courbes de niveau) ; le plug-in les utilise comme lignes de rupture, pas comme données de terrain")
add("data.fail.shapefile.lines3d.next", "Add it as break lines (setting Break lines) together with real elevation data (LiDAR or a grid), or export the surface as GeoTIFF, LAS or LAZ.", "Ajoutez-le comme lignes de rupture (réglage Lignes de rupture) avec de vraies données d'altitude (LiDAR ou grille), ou exportez la surface en GeoTIFF, LAS ou LAZ.")
add("data.fail.geojson.elevation", "this GeoJSON file holds lines or points with heights, which this plug-in does not read as terrain data", "ce fichier GeoJSON contient des lignes ou des points avec altitudes, que le plug-in ne lit pas comme données de terrain")
add("data.fail.geojson.elevation.next", "Export the points as LAS, LAZ or a text file with x, y, z columns and add that; lines can be added as break lines (setting Break lines).", "Exportez les points en LAS, LAZ ou en fichier texte à colonnes x, y, z et ajoutez ce fichier ; les lignes peuvent servir de lignes de rupture (réglage Lignes de rupture).")

add("data.mixed", "These files are in different coordinate systems and cannot make one terrain (files per system: {0}). Build each system as its own model: keep the files of one system (the button next to this line) and add the others in a second model.", "Ces fichiers sont dans des systèmes de coordonnées différents et ne peuvent pas faire un seul terrain (fichiers par système : {0}). Construisez chaque système dans son propre modèle : gardez les fichiers d'un seul système (le bouton à côté) et ajoutez les autres dans un second modèle.")

# ---- the data list control and the wizard
add("data.lines.problems", "What to do for each file that cannot be used yet", "Que faire pour chaque fichier encore inutilisable")
add("data.lines.pick", "Click a line to see what it means and what to do.", "Cliquez une ligne pour voir ce qu'elle signifie et que faire.")
add("data.btn.setcrs", "Set the coordinate system...", "Choisir le système de coordonnées...")
add("data.btn.setcrs.tip", "Say which coordinate system the numbers of the selected file are in. A search, or a suggestion from where the numbers lie.", "Dire dans quel système de coordonnées sont les nombres du fichier choisi. Une recherche, ou une proposition d'après l'endroit où tombent les nombres.")
add("data.btn.setall", "Use the same for all files", "Le même pour tous les fichiers")
add("data.btn.setall.tip", "Use one coordinate system for every file that does not state its own.", "Utiliser un seul système de coordonnées pour tous les fichiers qui n'indiquent pas le leur.")
add("data.btn.keep", "Keep only the files of this system", "Garder seulement les fichiers de ce système")
add("data.btn.keep.tip", "Files in different coordinate systems cannot make one terrain: keep the files of the system of the selected line and take the others out of the list.", "Des fichiers de systèmes différents ne font pas un seul terrain : gardez ceux du système de la ligne choisie et retirez les autres de la liste.")
add("data.btn.find", "Find data for my place...", "Chercher des données pour mon lieu...")
add("data.btn.find.tip", "Look for LiDAR and elevation data published for the place you name.", "Chercher les données LiDAR et d'altitude publiées pour le lieu que vous nommez.")
add("data.btn.remove", "Remove from the list", "Retirer de la liste")
add("data.btn.remove.tip", "Take the selected file out of the list (the file itself is not touched).", "Retirer le fichier choisi de la liste (le fichier lui-même n'est pas touché).")
add("data.reading", "Reading {0} files...", "Lecture de {0} fichiers...")
add("data.reading.one", "Reading 1 file...", "Lecture de 1 fichier...")
add("data.crs.named", "Coordinate system named for {0} file(s): {1}", "Système de coordonnées indiqué pour {0} fichier(s) : {1}")
add("data.crs.unknown", "{0} is not a coordinate system this plug-in knows; nothing was changed.", "{0} n'est pas un système de coordonnées connu du plug-in ; rien n'a été changé.")
add("data.setall.none", "No file needs a coordinate system.", "Aucun fichier n'a besoin d'un système de coordonnées.")
add("data.keep.done", "Kept {0} file(s) of the system {1}; {2} file(s) of other systems were taken out of the list.", "{0} fichier(s) du système {1} gardé(s) ; {2} fichier(s) d'autres systèmes retiré(s) de la liste.")
add("data.intake.failed", "A file could not be shown ({0}); the others were read.", "Un fichier n'a pas pu être affiché ({0}) ; les autres ont été lus.")
add("crschooser.title", "Set the coordinate system", "Choisir le système de coordonnées")
add("crschooser.search.hint", "Search: a name, an EPSG code, a country, a state, UTM 19N...", "Chercher : un nom, un code EPSG, un pays, un État, UTM 19N...")
add("crschooser.intro", "These {0} file(s) do not say which coordinate system their numbers are in ({1}). Choose it here; it is written into the job and into the report.", "Ces {0} fichier(s) ne disent pas dans quel système de coordonnées sont leurs nombres ({1}). Choisissez-le ici ; il est écrit dans le job et dans le rapport.")
add("crschooser.suggest", "Suggest from the data", "Proposer d'après les données")
add("crschooser.suggest.tip", "Looks at where the numbers of the files lie (and at the place of the job) and lists the five coordinate systems that put them where the place is. A suggestion to confirm: nothing is applied by it.", "Regarde où tombent les nombres des fichiers (et le lieu du job) et liste les cinq systèmes qui les placent à l'endroit du lieu. Une proposition à confirmer : elle n'applique rien.")
add("crschooser.use", "Use this system", "Utiliser ce système")
add("crschooser.start", "Type in the box to search, or press Suggest from the data.", "Tapez dans la zone pour chercher, ou appuyez sur Proposer d'après les données.")
add("crschooser.none", "Nothing chosen yet.", "Rien n'est encore choisi.")
add("crschooser.chosen", "Chosen: {0}  {1}  -  {2}", "Choisi : {0}  {1}  -  {2}")
add("crschooser.unit.unknown", "unit not known", "unité inconnue")
add("crschooser.heights", "What are the heights counted in?", "Dans quoi les altitudes sont-elles comptées ?")
add("crschooser.heights.default", "Default: {0}. No height is converted unless you say so, and the report states the unit.", "Par défaut : {0}. Aucune altitude n'est convertie sans que vous le disiez, et le rapport indique l'unité.")
add("crschooser.heights.unknown", "the same unit as the horizontal system", "la même unité que le système horizontal")
add("crschooser.heights.named", "The heights will be read in the unit you chose, converted to metres, and the report says so.", "Les altitudes seront lues dans l'unité choisie, converties en mètres, et le rapport le dit.")
add("crschooser.searching", "Searching...", "Recherche...")
add("crschooser.coversplace", "(covers your place)", "(couvre votre lieu)")
add("crschooser.nothing", "No coordinate system matches \"{0}\".", "Aucun système de coordonnées ne correspond à « {0} ».")
add("crschooser.found", "{0} found. Pick one.", "{0} trouvés. Choisissez-en un.")
add("crschooser.noextent", "Where the numbers of these files lie is not known, so nothing can be suggested: search by name or code.", "L'endroit où tombent les nombres de ces fichiers est inconnu, rien ne peut être proposé : cherchez par nom ou code.")
add("crschooser.suggesting", "Looking for the systems in which these numbers land where your place is...", "Recherche des systèmes dans lesquels ces nombres tombent à l'endroit de votre lieu...")
add("crschooser.suggest.none", "No coordinate system of the registry puts these numbers within 100 km of your place. Check the place in the Where? box, or search by name.", "Aucun système du registre ne place ces nombres à moins de 100 km de votre lieu. Vérifiez le lieu dans la zone Où ?, ou cherchez par nom.")
add("crschooser.suggest.none.noplace", "No coordinate system of the registry fits these numbers. Search by name or code.", "Aucun système du registre ne convient à ces nombres. Cherchez par nom ou code.")
add("crschooser.suggest.some", "These are SUGGESTIONS, from where the numbers of the files land relative to your place. Check that one is right for your data, then press Use this system: nothing is applied before.", "Ce sont des PROPOSITIONS, d'après l'endroit où tombent les nombres des fichiers par rapport à votre lieu. Vérifiez que l'une convient à vos données, puis appuyez sur Utiliser ce système : rien n'est appliqué avant.")
add("crschooser.suggest.some.noplace", "No place is set, so these are only systems in which the numbers land inside the area each system is made for: many places can fit. These are SUGGESTIONS; type a place in the Where? box for a sharper answer, check one is right, then press Use this system.", "Aucun lieu n'est indiqué : ce sont seulement des systèmes dans lesquels les nombres tombent dans la zone pour laquelle ils sont faits, plusieurs lieux peuvent convenir. Ce sont des PROPOSITIONS ; tapez un lieu dans la zone Où ? pour affiner, vérifiez, puis appuyez sur Utiliser ce système.")
add("crschooser.distance", "(lands {0} km from your place)", "(tombe à {0} km de votre lieu)")
add("crschooser.alternatives", "(same projection on other datums: {0})", "(même projection sur d'autres référentiels : {0})")
add("heights.same", "Same unit as the horizontal system (default)", "La même unité que le système horizontal (par défaut)")
add("heights.m", "Metres above sea level", "Mètres au-dessus du niveau de la mer")
add("heights.usft", "US survey feet", "Pieds US (survey)")
add("heights.ft", "International feet", "Pieds internationaux")
add("heights.ellipsoidal", "Ellipsoidal heights, in metres (GPS heights, not above sea level)", "Hauteurs ellipsoïdales, en mètres (hauteurs GPS, pas au-dessus du niveau de la mer)")
add("audit.plain.A-00.what", "Lists every file or folder you added and what the plug-in made of it: usable, waiting for a coordinate system, or skipped because it is not elevation data.", "Liste chaque fichier ou dossier ajouté et ce que le plug-in en a fait : utilisable, en attente d'un système de coordonnées, ou ignoré car ce ne sont pas des altitudes.")

add("data.check.file", "File: {0}", "Fichier : {0}")

# ---- END OF ENTRIES
def apply(path, idx):
    with open(path, encoding="utf-8") as fh:
        raw = fh.read()
    d = json.loads(raw, object_pairs_hook=collections.OrderedDict)
    for k, v in S.items():
        d[k] = v[idx]
    out = json.dumps(d, ensure_ascii=False, indent=1)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(out + ("\n" if raw.endswith("\n") else ""))


apply(EN, 0)
apply(FR, 1)
print(len(S), "keys written")
