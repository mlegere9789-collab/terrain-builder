#!/usr/bin/env python3
"""Merges the strings of the city module (M1) into the two string resources of Terra.Core.

Run from the repository root:  python3 scripts/gen_city_strings.py
It is idempotent: existing keys with the same names are replaced, nothing else is touched.
Every message has an English and a French text; every UI key has both (a test checks the parity).
"""
import json, os, sys

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EN = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.en.json')
FR = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.fr.json')

# code -> (en text, en fix, fr text, fr fix)
MESSAGES = {
 'E900': ("No points were found for the city.", "Choose a point cloud file (LAS, LAZ or COPC) that covers the area, or pick another area.",
          "Aucun point n'a été trouvé pour la ville.", "Choisissez un fichier de nuage de points (LAS, LAZ ou COPC) qui couvre la zone, ou une autre zone."),
 'E902': ("The points are in degrees ({0}), but a city is built in metres.", "Give the points a projected coordinate system, for example {1}.",
          "Les points sont en degrés ({0}), mais une ville se construit en mètres.", "Donnez aux points un système de coordonnées projeté, par exemple {1}."),
 'E903': ("The city of this area would need about {0} MB, more than the budget of {1} MB.", "Cut the area into tiles (the advice gives the tile size), build blocks instead of roofs, or raise the memory budget.",
          "La ville de cette zone demanderait environ {0} Mo, plus que le budget de {1} Mo.", "Découpez la zone en dalles (le conseil donne la taille), construisez des blocs plutôt que des toits, ou augmentez le budget mémoire."),
 'E904': ("There is no city object with the id {0}.", "Pick the object in the model, or run TerrainCity first.",
          "Il n'y a pas d'objet de ville portant l'identifiant {0}.", "Choisissez l'objet dans le modèle, ou lancez d'abord TerrainCity."),
 'E905': ("{0} is locked: it was not changed.", "Unlock it first (TerrainCityEdit, Lock option).",
          "{0} est verrouillé : il n'a pas été modifié.", "Déverrouillez-le d'abord (TerrainCityEdit, option Verrou)."),
 'E906': ("The new outline of {0} is not a valid area ({1}).", "Draw a closed outline with at least three corners that does not cross itself.",
          "Le nouveau contour de {0} n'est pas une surface valide ({1}).", "Dessinez un contour fermé d'au moins trois sommets qui ne se croise pas."),
 'E908': ("The export format {0} is not supported.", "Use obj, gltf, glb, ifc, dxf or cityjson.",
          "Le format d'export {0} n'est pas pris en charge.", "Utilisez obj, gltf, glb, ifc, dxf ou cityjson."),
 'E909': ("The exported file failed its own check: {0}.", "Nothing was kept; report this with the city file.",
          "Le fichier exporté a échoué à sa propre vérification : {0}.", "Rien n'a été conservé ; signalez-le avec le fichier de ville."),
 'E910': ("The city file could not be read: {0}.", "Open a file written by TerrainCityExport (format city.json).",
          "Le fichier de ville n'a pas pu être lu : {0}.", "Ouvrez un fichier écrit par TerrainCityExport (format city.json)."),
 'W900': ("The points carry no usable classification: ground, buildings and plants were told apart from their shape and height ({0}).", "Check the result on the layers; classified data (ground 2, building 6) gives better outlines.",
          "Les points n'ont pas de classification utilisable : sol, bâtiments et plantes ont été distingués d'après leur forme et leur hauteur ({0}).", "Vérifiez le résultat dans les calques ; des données classées (sol 2, bâtiment 6) donnent de meilleurs contours."),
 'W901': ("The file separates the ground only: buildings and plants were told apart here ({0}).", "Classified data (building 6) gives better outlines.",
          "Le fichier ne distingue que le sol : bâtiments et plantes ont été distingués ici ({0}).", "Des données classées (bâtiment 6) donnent de meilleurs contours."),
 'W902': ("The point density is only {0} points per square metre: roofs from so few points are unreliable.", "Use the block model (LoD1) or data with at least 4 points per square metre.",
          "La densité de points n'est que de {0} points par mètre carré : les toits issus de si peu de points sont peu fiables.", "Utilisez le modèle en blocs (LoD1) ou des données d'au moins 4 points par mètre carré."),
 'W903': ("{0} building(s) could not be given a real roof and are shown as blocks.", "Their roof is a cross, curved or irregular form; edit the roof with TerrainCityEdit if you know it.",
          "{0} bâtiment(s) n'ont pas pu recevoir un vrai toit et sont montrés en blocs.", "Leur toit est une forme en croix, courbe ou irrégulière ; modifiez le toit avec TerrainCityEdit si vous le connaissez."),
 'W904': ("The coordinates are in {0}: they were converted to metres (1 unit = {1} m).", "Nothing to do; the export converts back to the original units where the format allows it.",
          "Les coordonnées sont en {0} : elles ont été converties en mètres (1 unité = {1} m).", "Rien à faire ; l'export reconvertit vers les unités d'origine quand le format le permet."),
 'W905': ("Heights are in {0} but the plan is in {1}: both were converted to metres.", "Nothing to do; check the vertical unit of the file if heights look wrong.",
          "Les altitudes sont en {0} mais le plan est en {1} : les deux ont été converties en mètres.", "Rien à faire ; vérifiez l'unité verticale du fichier si les hauteurs semblent fausses."),
 'W906': ("The area was cut into {0} tiles of {1} m to stay within the memory budget.", "Buildings on a tile border were made once, from the tile that holds their centre.",
          "La zone a été découpée en {0} dalles de {1} m pour rester dans le budget mémoire.", "Les bâtiments sur un bord de dalle ont été faits une seule fois, avec la dalle qui contient leur centre."),
 'W907': ("{0} object(s) you edited were kept as they are.", "Use Reset in TerrainCityEdit to take the measured geometry back.",
          "{0} objet(s) que vous aviez modifiés ont été conservés tels quels.", "Utilisez Réinitialiser dans TerrainCityEdit pour retrouver la géométrie mesurée."),
 'W908': ("The cloud has no ground points: the ground is assumed flat at {0} m.", "Use data that includes the ground, or classify it first.",
          "Le nuage n'a pas de points de sol : le sol est supposé plat à {0} m.", "Utilisez des données qui contiennent le sol, ou classez-les d'abord."),
 'W909': ("No building was found.", "Check the area, the point classes (building = 6) or lower the minimum height and area.",
          "Aucun bâtiment n'a été trouvé.", "Vérifiez la zone, les classes de points (bâtiment = 6) ou baissez la hauteur et la surface minimales."),
 'W910': ("{0} object(s) edited by you no longer match the new data: they were kept and marked.", "Review them, or Reset them to the new measurement.",
          "{0} objet(s) modifiés par vous ne correspondent plus aux nouvelles données : ils ont été conservés et marqués.", "Examinez-les, ou réinitialisez-les sur la nouvelle mesure."),
 'W911': ("The data has no bridge deck class (17): bridges were found from their shape and the ground at their ends.", "Check each bridge; a long low building can be taken for one.",
          "Les données n'ont pas de classe tablier de pont (17) : les ponts ont été trouvés d'après leur forme et le sol à leurs extrémités.", "Vérifiez chaque pont ; un long bâtiment bas peut être pris pour un pont."),
 'W912': ("Some buildings are longer than the tile margin: the margin was raised to {0} m for the tiles that cut them, so they were built whole.", "Nothing to do; set City.TileMargin to raise the margin for every tile at once.",
          "Certains bâtiments sont plus longs que la marge des dalles : la marge a été portée à {0} m pour les dalles qui les coupaient, ils ont donc été construits entiers.", "Rien à faire ; réglez City.TileMargin pour augmenter la marge de toutes les dalles."),
 'W913': ("{0} building(s) are longer than the largest tile margin ({1} m): they may be cut at a tile edge.", "Raise City.TileMargin or the tile size, or build the area without tiles.",
          "{0} bâtiment(s) sont plus longs que la plus grande marge de dalle ({1} m) : ils peuvent être coupés au bord d'une dalle.", "Augmentez City.TileMargin ou la taille des dalles, ou construisez la zone sans dalles."),
 'I900': ("{0} building(s) and {1} other structure(s) were made from {2} points.", "",
          "{0} bâtiment(s) et {1} autre(s) structure(s) ont été faits à partir de {2} points.", ""),
 'I901': ("City updated: {0} unchanged, {1} changed, {2} new, {3} removed.", "",
          "Ville mise à jour : {0} inchangé(s), {1} modifié(s), {2} nouveau(x), {3} supprimé(s).", ""),
 'I902': ("Exported to {0} ({1} objects).", "",
          "Exporté vers {0} ({1} objets).", ""),
 'I903': ("{0} was changed.", "",
          "{0} a été modifié.", ""),
}

# key -> (en, fr): every user-visible string of the commands, the dialog and the panel group
UI = {}
exec(open(os.path.join(root, 'scripts', 'city_ui_strings.py'), encoding='utf-8').read()) if os.path.exists(os.path.join(root, 'scripts', 'city_ui_strings.py')) else None

def main():
    en = json.load(open(EN, encoding='utf-8'))
    fr = json.load(open(FR, encoding='utf-8'))
    for code, (te, fe, tf, ff) in MESSAGES.items():
        for d, t, f in ((en, te, fe), (fr, tf, ff)):
            d['msg.%s.en' % code] = te
            d['msg.%s.fixen' % code] = fe
            d['msg.%s.text' % code] = t
            d['msg.%s.fix' % code] = f
    for key, (e, f) in UI.items():
        en[key] = e
        fr[key] = f
    json.dump(en, open(EN, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    json.dump(fr, open(FR, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(EN, 'a').write('\n'); open(FR, 'a').write('\n')
    print('city strings merged:', len(MESSAGES), 'messages,', len(UI), 'ui keys')

main()
