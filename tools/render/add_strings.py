#!/usr/bin/env python3
"""Inserts (or refreshes) every 'render.*' string and the messages 1080-1099 into Terra.Strings.Strings.en/fr.json, right after the last 'sun.' key. Idempotent.
Option labels come from the Render.* entries of the settings catalog (written by add_catalog.py); the English message texts are read from RenderMessages.cs so that they cannot drift."""
import collections, json, re
D = "src/Terra.Core/"
cat = json.load(open(D + "Terra.SettingsCatalog.json", encoding="utf-8"))
EN, FR = collections.OrderedDict(), collections.OrderedDict()
def put(k, en, fr):
    EN[k] = en; FR[k] = fr

for s in cat["settings"]:
    if s["path"].startswith("Render."):
        put("render.opt." + s["path"][7:], s["en"]["label"], s["fr"]["label"])
put("render.opt.Action", "What to make", "Que faire")
put("render.yes", "yes", "oui")
put("render.no", "no", "non")
put("render.auto", "automatic", "automatique")
enums = {
    "RenderQuality": [("Draft", "Draft (quick)", "Brouillon (rapide)"), ("Good", "Good", "Bon"), ("Best", "Best (final image)", "Excellent (image finale)")],
    "RenderView": [("Current", "The active Rhino view", "La vue Rhino active"), ("Aerial", "Aerial, from above", "Aérienne, vue d'en haut"), ("Top", "Straight down", "À la verticale"), ("Street", "Street level", "Hauteur d'yeux"), ("Panorama", "360 degree panorama", "Panorama à 360 degrés")],
    "RenderAnimation": [("Turntable", "Turntable (the camera circles the model)", "Plateau tournant (la caméra fait le tour)"), ("Year", "A year of seasons", "Une année de saisons"), ("Day", "A day of moving shadows", "Une journée d'ombres mobiles")],
    "RenderExportFormat": [("Glb", "GLB (one file)", "GLB (un seul fichier)"), ("Gltf", "glTF (with texture files)", "glTF (avec fichiers de texture)"), ("Usdz", "USDZ (Apple)", "USDZ (pour Apple)"), ("Usda", "USDA (readable text)", "USDA (texte lisible)")],
    "RenderLookMode": [("Rendered", "Rendered", "Rendu"), ("Raytraced", "Raytraced", "Lancer de rayons")],
    "RenderAction": [("Image", "A picture", "Une image"), ("Animation", "An animation", "Une animation"), ("Export", "A 3D file", "Un fichier 3D"), ("Look", "The real-time look", "L'aspect en temps réel"), ("LodView", "Show the levels of detail", "Afficher les niveaux de détail")],
}
for t, vals in enums.items():
    for v, en, fr in vals:
        put("render.enum.%s.%s" % (t, v), en, fr)
put("render.preset.Draft", "quick and a little grainy", "rapide et un peu granuleux")
put("render.preset.Good", "for most pictures", "pour la plupart des images")
put("render.preset.Best", "for the final image", "pour l'image finale")
for k, e, f in [("Aerial", "from above, like a drone", "d'en haut, comme un drone"), ("Top", "straight down", "à la verticale"), ("Street", "at eye height from the edge", "à hauteur d'yeux depuis le bord"), ("Panorama", "360 degrees from the middle", "360 degrés depuis le milieu")]:
    put("render.view." + k, e, f)
for k, e, f in [("gltf", "glTF 2.0 with a binary file and texture files", "glTF 2.0 avec un fichier binaire et des fichiers de texture"), ("glb", "glTF 2.0 in one file", "glTF 2.0 en un seul fichier"), ("usda", "USD text with texture files", "USD texte avec fichiers de texture"), ("usdz", "USD package for Apple devices", "paquet USD pour appareils Apple")]:
    put("render.format." + k, e, f)
for k, e, f in [("Turntable", "the camera circles the model", "la caméra fait le tour du modèle"), ("Year", "one picture every few days over a year", "une image tous les quelques jours sur une année"), ("Day", "the sun crosses the sky", "le soleil traverse le ciel")]:
    put("render.kind." + k, e, f)
put("render.time.seconds", "about {0} seconds", "environ {0} secondes")
put("render.time.minutes", "about {0} minutes", "environ {0} minutes")
put("render.time.hours", "about {0} hours", "environ {0} heures")
put("render.cli.usage", "terra render modes [--lang fr]\nterra render image [--demo | --city city.json] [--lat N --lon N --elev M --tz ZONE --north DEG] [--date yyyy-mm-dd --time HH:mm] [--quality draft|good|best] [--width PX] [--view aerial|top|street|panorama] [--azimuth DEG] [--cloud 0..1] [--turbidity 1.7..10] [--snow on|off] [--exposure STOPS] [--seed N] [--threads N] --out picture.png [--hdr picture.hdr]\nterra render export [same place and scene options] --format gltf|glb|usda|usdz [--lod] --out file\nterra render animate [same options] --kind turntable|year|day [--frames N --fps N] [--glb animation.glb] --out folder",
    "terra render modes [--lang fr]\nterra render image [--demo | --city ville.json] [--lat N --lon N --elev M --tz ZONE --north DEG] [--date aaaa-mm-jj --time HH:mm] [--quality draft|good|best] [--width PX] [--view aerial|top|street|panorama] [--azimuth DEG] [--cloud 0..1] [--turbidity 1.7..10] [--snow on|off] [--exposure STOPS] [--seed N] [--threads N] --out image.png [--hdr image.hdr]\nterra render export [mêmes options de lieu et de scène] --format gltf|glb|usda|usdz [--lod] --out fichier\nterra render animate [mêmes options] --kind turntable|year|day [--frames N --fps N] [--glb animation.glb] --out dossier")
put("render.cli.notNumber", "The value of {0} is not a number: {1}", "La valeur de {0} n'est pas un nombre : {1}")
put("render.cli.needsValue", "The option {0} needs a value.", "L'option {0} demande une valeur.")
put("render.cli.unknown", "Unknown option {0}.", "Option inconnue {0}.")
put("render.cli.presets", "Quality levels:", "Niveaux de qualité :")
put("render.cli.views", "Views:", "Vues :")
put("render.cli.formats", "3D file formats:", "Formats de fichier 3D :")
put("render.cli.kinds", "Animations:", "Animations :")
put("render.cli.samples", "samples per pixel", "échantillons par pixel")
put("render.cli.estimate", "Estimated time: {0}.", "Durée estimée : {0}.")
put("render.cli.wrote", "Wrote {0}", "Écrit : {0}")
put("render.cli.needOut", "Give --out with the file or folder to write.", "Indiquez --out avec le fichier ou le dossier à écrire.")
put("render.cli.frame", "Picture {0} of {1}", "Image {0} sur {1}")
for k, e, f in [("title", "Render", "Rendu"), ("back", "Back", "Retour"), ("next", "Next", "Suivant"), ("exit", "Exit", "Quitter"),
                ("page", "Step {0} of {1}: {2}", "Étape {0} sur {1} : {2}"), ("page.0", "Place and time", "Lieu et moment"), ("page.1", "What to make", "Que faire"), ("page.2", "Quality and settings", "Qualité et réglages"),
                ("zone.auto", "Choose for me (nearest place)", "Choisir pour moi (lieu le plus proche)"), ("today", "Today", "Aujourd'hui"), ("noon", "Solar noon", "Midi solaire"),
                ("run.image", "Make the picture", "Faire l'image"), ("run.animation", "Make the animation", "Faire l'animation"), ("run.export", "Write the file", "Écrire le fichier"), ("run.look", "Set the look", "Régler l'aspect"), ("run.lodview", "Show the levels", "Afficher les niveaux"),
                ("action.image", "A realistic picture of the model", "Une image réaliste du modèle"), ("action.animation", "An animation: turntable, a year of seasons or a day of shadows", "Une animation : plateau tournant, une année de saisons ou une journée d'ombres"),
                ("action.export", "A 3D file (glTF, GLB, USDZ, USDA) for other programs", "Un fichier 3D (glTF, GLB, USDZ, USDA) pour d'autres programmes"), ("action.look", "The real-time look in the Rhino view (sun, sky, shadows)", "L'aspect en temps réel dans la vue Rhino (soleil, ciel, ombres)"),
                ("action.lodview", "Show the level of detail of every object from this view", "Afficher le niveau de détail de chaque objet depuis cette vue"),
                ("action.hint", "Choose what to make. The place and the moment of step 1 give the sun, the sky, the trees' leaves, the grass and the snow.", "Choisissez ce qu'il faut faire. Le lieu et le moment de l'étape 1 donnent le soleil, le ciel, le feuillage des arbres, l'herbe et la neige."),
                ("estimate", "Estimated time: {0}. The scene has about {1} triangles.", "Durée estimée : {0}. La scène a environ {1} triangles."),
                ("more", "More settings", "Autres réglages"), ("search", "Search the settings", "Chercher dans les réglages"), ("search.none", "No setting matches.", "Aucun réglage ne correspond."), ("browse", "Browse...", "Parcourir...")]:
    put("render.ui." + k, e, f)
for k, e, f in [("pickAction", "What to make (Enter to continue)", "Que faire (Entrée pour continuer)"), ("menu", "Change settings, Enter to go on", "Changer les réglages, Entrée pour continuer"),
                ("estimate", "Estimated time: {0}. The scene has {1} triangles.", "Durée estimée : {0}. La scène a {1} triangles."),
                ("rendering", "Rendering", "Rendu en cours"), ("animating", "Animation", "Animation en cours"), ("exporting", "Writing the file", "Écriture du fichier"),
                ("saved", "Saved {0}", "Enregistré : {0}"),
                ("look.done", "The view now shows the look of the chosen place and moment. TerrainSun > Restore brings the previous sun back; the sky is an environment you can change in the Rhino environments panel.", "La vue montre maintenant l'aspect du lieu et du moment choisis. TerrainSun > Restaurer ramène le soleil précédent ; le ciel est un environnement que vous pouvez changer dans le panneau Environnements de Rhino."),
                ("look.partly", "The look was set, but some parts could not be applied (see above).", "L'aspect a été réglé, mais certaines parties n'ont pas pu être appliquées (voir ci-dessus)."),
                ("look.noSun", "This document has no sun object to move.", "Ce document n'a pas d'objet soleil à déplacer."),
                ("look.noMode", "The view mode was not found in this Rhino.", "Le mode d'affichage est introuvable dans ce Rhino."),
                ("lod.working", "Choosing the levels of detail", "Choix des niveaux de détail"),
                ("lod.summary", "{0} objects: {1} in full detail, {2} medium, {3} coarse, {4} as proxies; {5} triangles become {6}.", "{0} objets : {1} en détail complet, {2} moyens, {3} grossiers, {4} en simples proxys ; {5} triangles deviennent {6}."),
                ("lod.row", "  {0}: level {1}, {2} triangles become {3}", "  {0} : niveau {1}, {2} triangles deviennent {3}"),
                ("lod.press", "Green: full, yellow: medium, orange: coarse, red: proxy. Press Enter to remove the colours", "Vert : complet, jaune : moyen, orange : grossier, rouge : proxy. Entrée pour retirer les couleurs")]:
    put("render.cmd." + k, e, f)
# messages: English from RenderMessages.cs, French here
src = open("src/Terra.Render/Terra.Render/RenderMessages.cs", encoding="utf-8").read()
tmpl = {m.group(1): (m.group(3), m.group(4)) for m in re.finditer(r'\("([EWI]\d{4})", Severity\.(\w+), "((?:[^"\\]|\\.)*)", "((?:[^"\\]|\\.)*)"\)', src)}
def unesc(s): return s.replace('\\"', '"')
FRM = {
 "E1080": ("Il n'y a rien à rendre : la scène n'a aucun triangle.", "Construisez ou sélectionnez d'abord du terrain, des bâtiments ou des arbres, ou choisissez la scène de démonstration."),
 "E1081": ("La caméra est inutilisable : {0}.", "Choisissez une autre vue, ou éloignez la caméra de sa cible."),
 "E1082": ("« {0} » n'est pas un(e) {1} connu(e).", "Choisissez parmi : {2}."),
 "E1083": ("Le fichier {0} n'a pas passé son propre contrôle, rien n'a été écrit ({1}).", "Signalez-le avec la scène ; essayez un autre format."),
 "E1084": ("La taille de l'image ou la qualité est hors limites : {0}.", "Prenez une largeur et une hauteur de 16 à 16384 pixels et de 1 à 4096 échantillons."),
 "W1085": ("La scène a été simplifiée pour tenir dans la qualité : {0} triangles sont devenus {1}.", "Choisissez la qualité Excellent, ou un plus grand budget de triangles, pour garder plus de détail."),
 "W1086": ("Les textures ont été omises pour gagner du temps et de la mémoire : les surfaces sont en couleurs unies.", "Choisissez la qualité Bon ou Excellent pour les matériaux complets."),
 "W1087": ("Le soleil est à {0} degrés sous l'horizon : l'image montre le crépuscule ou la nuit.", "Choisissez une heure où le soleil est levé, ou acceptez l'aspect nocturne."),
 "W1088": ("{0} objets n'ont pas de géométrie utilisable et ont été ignorés.", "Vérifiez que ce sont des maillages, des surfaces ou des solides."),
 "I1089": ("Image terminée : {0} x {1} pixels, {2} échantillons, {3} secondes.", ""),
 "I1090": ("Scène exportée : {0} fichiers, {1} triangles, {2} matériaux.", ""),
 "W1091": ("La scène n'a pas de sol : les objets flottent au-dessus de la couleur de sol du ciel.", "Ajoutez le terrain, ou cochez le sol jusqu'à l'horizon."),
 "I1092": ("Le rendu a été annulé ; aucun fichier n'a été écrit.", ""),
 "W1093": ("L'estimation est de {0} minutes ; ce sera long.", "Essayez d'abord la qualité Brouillon, ou une image plus petite."),
 "E1094": ("Le fichier ou le dossier ne peut pas être écrit : {0}.", "Choisissez un dossier où vous pouvez écrire et un nom de fichier libre."),
 "I1095": ("Animation terminée : {0} images dans {1}.", ""),
 "I1096": ("La neige couvre {0} pour cent du sol à ce lieu et à cette date.", ""),
 "W1097": ("{0} objets n'ont pas de matériau ; un gris neutre a été utilisé.", "Donnez-leur un matériau avec TerrainMaterial."),
 "W1098": ("La scène a {0} millions de triangles ; l'image demande beaucoup de mémoire.", "Choisissez la qualité Brouillon, qui simplifie les arbres et les objets lointains."),
 "E1099": ("La scène est trop grande pour être rendue ici : {0} millions de triangles.", "Rendez une zone plus petite ou choisissez la qualité Brouillon."),
}
assert set(tmpl) == set(FRM), (set(tmpl) ^ set(FRM))
for code, (en, fixen) in tmpl.items():
    en, fixen = unesc(en), unesc(fixen)
    fr, fixfr = FRM[code]
    EN["msg.%s.en" % code] = en; FR["msg.%s.en" % code] = en
    EN["msg.%s.fixen" % code] = fixen; FR["msg.%s.fixen" % code] = fixen
    EN["msg.%s.text" % code] = en; FR["msg.%s.text" % code] = fr
    EN["msg.%s.fix" % code] = fixen; FR["msg.%s.fix" % code] = fixfr
def merge(path, new):
    raw = open(path, encoding="utf-8").read()
    doc = json.loads(raw, object_pairs_hook=collections.OrderedDict)
    for k in list(doc.keys()):
        if k in new:
            del doc[k]
    items = list(doc.items())
    last = max(i for i, (k, v) in enumerate(items) if k.startswith("sun."))
    items[last + 1:last + 1] = list(new.items())
    out = json.dumps(collections.OrderedDict(items), indent=1, ensure_ascii=False)
    open(path, "w", encoding="utf-8").write(out + ("\n" if raw.endswith("\n") else ""))
merge(D + "Terra.Strings.Strings.en.json", EN)
merge(D + "Terra.Strings.Strings.fr.json", FR)
print(len(EN), "strings")
