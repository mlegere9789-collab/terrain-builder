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
add("data.ln.needcrs.unknown", "Needs a coordinate system: the file names one that this plug-in does not know ({0})", "Il faut un système de coordonnées : le fichier en nomme un que le module ne connaît pas ({0})")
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
add("data.fail.cad.surface", "this CAD drawing holds 3D surfaces or points, which this plug-in does not read as elevation data", "ce dessin de CAO contient des surfaces ou des points 3D, que le module ne lit pas comme des altitudes")
add("data.fail.cad.surface.next", "Export the surface from the CAD program as GeoTIFF, LAS or LAZ and add that.", "Exportez la surface depuis le logiciel de CAO en GeoTIFF, LAS ou LAZ et ajoutez ce fichier.")
add("data.fail.cad.binary", "this is a binary DXF drawing, which this plug-in does not read", "c'est un dessin DXF binaire, que le module ne lit pas")
add("data.fail.cad.binary.next", "Export the data as GeoTIFF, LAS or LAZ and add that.", "Exportez les données en GeoTIFF, LAS ou LAZ et ajoutez ce fichier.")
add("data.fail.shapefile.points", "this shapefile holds points, which this plug-in does not read as elevation data", "ce shapefile contient des points, que le module ne lit pas comme des altitudes")
add("data.fail.shapefile.points.next", "Export the points as LAS, LAZ or a text file with x, y, z columns and add that.", "Exportez les points en LAS, LAZ ou en fichier texte à colonnes x, y, z et ajoutez ce fichier.")
add("data.fail.archive.unopened", "this archive format is not opened by the plug-in", "ce format d'archive n'est pas ouvert par le module")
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
add("data.fail.cad.contours", "this CAD drawing holds contour lines or 3D lines, which this plug-in does not turn into a terrain", "ce dessin de CAO contient des courbes de niveau ou des lignes 3D, que le module ne transforme pas en terrain")
add("data.fail.cad.contours.next", "Export the surface they describe as GeoTIFF, LAS or LAZ and add that. Lines saved as a shapefile or GeoJSON can be added as break lines (setting Break lines) beside real elevation data.", "Exportez la surface qu'elles décrivent en GeoTIFF, LAS ou LAZ et ajoutez ce fichier. Des lignes enregistrées en shapefile ou GeoJSON peuvent servir de lignes de rupture (réglage Lignes de rupture) à côté de vraies données d'altitude.")
add("data.fail.shapefile.lines3d", "this shapefile holds 3D lines (contours); the plug-in uses such lines as break lines, not as terrain data", "ce shapefile contient des lignes 3D (courbes de niveau) ; le module les utilise comme lignes de rupture, pas comme données de terrain")
add("data.fail.shapefile.lines3d.next", "Add it as break lines (setting Break lines) together with real elevation data (LiDAR or a grid), or export the surface as GeoTIFF, LAS or LAZ.", "Ajoutez-le comme lignes de rupture (réglage Lignes de rupture) avec de vraies données d'altitude (LiDAR ou grille), ou exportez la surface en GeoTIFF, LAS ou LAZ.")
add("data.fail.geojson.elevation", "this GeoJSON file holds lines or points with heights, which this plug-in does not read as terrain data", "ce fichier GeoJSON contient des lignes ou des points avec altitudes, que le module ne lit pas comme données de terrain")
add("data.fail.geojson.elevation.next", "Export the points as LAS, LAZ or a text file with x, y, z columns and add that; lines can be added as break lines (setting Break lines).", "Exportez les points en LAS, LAZ ou en fichier texte à colonnes x, y, z et ajoutez ce fichier ; les lignes peuvent servir de lignes de rupture (réglage Lignes de rupture).")

add("data.mixed", "These files are in different coordinate systems and cannot make one terrain (files per system: {0}). Build each system as its own model: keep the files of one system (the button next to this line) and add the others in a second model.", "Ces fichiers sont dans des systèmes de coordonnées différents et ne peuvent pas faire un seul terrain (fichiers par système : {0}). Construisez chaque système dans son propre modèle : gardez les fichiers d'un seul système (le bouton à côté) et ajoutez les autres dans un second modèle.")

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
