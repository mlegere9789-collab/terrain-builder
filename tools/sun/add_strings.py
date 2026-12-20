#!/usr/bin/env python3
"""Inserts (or refreshes) every 'sun.*' string and the messages 1100-1109 into Terra.Strings.Strings.en/fr.json, right after the key 'sun.alt'. Idempotent.
Option labels come from the settings catalog entries written by add_catalog.py."""
import collections, json
D = "src/Terra.Core/"
cat = json.load(open(D + "Terra.SettingsCatalog.json", encoding="utf-8"))
EN, FR = collections.OrderedDict(), collections.OrderedDict()
def put(k, en, fr):
    EN[k] = en; FR[k] = fr

months = [("January", "janvier"), ("February", "février"), ("March", "mars"), ("April", "avril"), ("May", "mai"), ("June", "juin"), ("July", "juillet"), ("August", "août"), ("September", "septembre"), ("October", "octobre"), ("November", "novembre"), ("December", "décembre")]
for i, (e, f) in enumerate(months, 1):
    put("sun.month.%d" % i, e, f)
for d, e, f in [("N", "N", "N"), ("E", "E", "E"), ("S", "S", "S"), ("W", "W", "O")]:
    put("sun.dir." + d, e, f)
comp = [("N", "north", "nord"), ("NNE", "north-north-east", "nord-nord-est"), ("NE", "north-east", "nord-est"), ("ENE", "east-north-east", "est-nord-est"), ("E", "east", "est"), ("ESE", "east-south-east", "est-sud-est"), ("SE", "south-east", "sud-est"), ("SSE", "south-south-east", "sud-sud-est"),
        ("S", "south", "sud"), ("SSW", "south-south-west", "sud-sud-ouest"), ("SW", "south-west", "sud-ouest"), ("WSW", "west-south-west", "ouest-sud-ouest"), ("W", "west", "ouest"), ("WNW", "west-north-west", "ouest-nord-ouest"), ("NW", "north-west", "nord-ouest"), ("NNW", "north-north-west", "nord-nord-ouest")]
for k, e, f in comp:
    put("sun.compass." + k, e, f)
ev = [("astronomicaldawn", "Astronomical dawn (sun 18 degrees below the horizon)", "Aube astronomique (soleil à 18° sous l'horizon)"),
      ("nauticaldawn", "Nautical dawn (12 degrees below)", "Aube nautique (12° sous l'horizon)"),
      ("bluehourdawnstart", "Blue hour begins (8 degrees below)", "Début de l'heure bleue (8° sous l'horizon)"),
      ("civildawn", "Civil dawn (6 degrees below)", "Aube civile (6° sous l'horizon)"),
      ("bluehourdawnend", "Blue hour ends (4 degrees below)", "Fin de l'heure bleue (4° sous l'horizon)"),
      ("sunrise", "Sunrise", "Lever du soleil"),
      ("goldenhourdawnend", "Golden hour ends (sun 6 degrees high)", "Fin de l'heure dorée (soleil à 6°)"),
      ("solarnoon", "Solar noon (highest sun)", "Midi solaire (soleil le plus haut)"),
      ("goldenhourduskstart", "Golden hour begins (sun 6 degrees high)", "Début de l'heure dorée (soleil à 6°)"),
      ("sunset", "Sunset", "Coucher du soleil"),
      ("bluehourduskstart", "Blue hour begins (4 degrees below)", "Début de l'heure bleue (4° sous l'horizon)"),
      ("civildusk", "Civil dusk (6 degrees below)", "Crépuscule civil (6° sous l'horizon)"),
      ("bluehourduskend", "Blue hour ends (8 degrees below)", "Fin de l'heure bleue (8° sous l'horizon)"),
      ("nauticaldusk", "Nautical dusk (12 degrees below)", "Crépuscule nautique (12° sous l'horizon)"),
      ("astronomicaldusk", "Astronomical dusk (18 degrees below)", "Crépuscule astronomique (18° sous l'horizon)"),
      ("solarmidnight", "Solar midnight (lowest sun)", "Minuit solaire (soleil le plus bas)")]
for k, e, f in ev:
    put("sun.event." + k, e, f)
for k, e, f in [("bluedawn", "Blue hour (dawn)", "Heure bleue (aube)"), ("sunrise", "Sunrise", "Lever du soleil"), ("goldenmorning", "Golden hour (morning)", "Heure dorée (matin)"), ("midmorning", "Mid-morning", "Milieu de matinée"),
                ("noon", "Solar noon", "Midi solaire"), ("midafternoon", "Mid-afternoon", "Milieu d'après-midi"), ("goldenevening", "Golden hour (evening)", "Heure dorée (soir)"), ("sunset", "Sunset", "Coucher du soleil"),
                ("bluedusk", "Blue hour (dusk)", "Heure bleue (crépuscule)"), ("midnightsun", "Midnight sun", "Soleil de minuit"), ("custom", "Picture", "Image")]:
    put("sun.moment." + k, e, f)
put("sun.note.polarday", "Polar day: the sun does not set, so the pictures follow its height instead of sunrise and sunset.", "Jour polaire : le soleil ne se couche pas, les images suivent donc sa hauteur plutôt que le lever et le coucher.")
put("sun.note.polarnight", "Polar night: the sun stays below the horizon; only the midday twilight is shown.", "Nuit polaire : le soleil reste sous l'horizon ; seul le crépuscule de midi est montré.")
for k, e, f in [("spring.equinox", "Spring equinox", "Équinoxe de printemps"), ("summer.solstice", "Summer solstice", "Solstice d'été"), ("autumn.equinox", "Autumn equinox", "Équinoxe d'automne"), ("winter.solstice", "Winter solstice", "Solstice d'hiver")]:
    put("sun.term." + k, e, f)
put("sun.series.picture", "Picture {0} of {1}", "Image {0} sur {1}")
put("sun.series.sky", "Sun azimuth {0} deg, {1} deg high", "Soleil : azimut {0}°, hauteur {1}°")
put("sun.series.title", "Light series at {0} on {1}", "Série de lumières à {0} le {1}")
put("sun.csv.header", "picture,of,name,local time,zone,azimuth,elevation,intensity,colour temperature K,exposure EV100,file", "image,sur,nom,heure locale,fuseau,azimut,hauteur,intensité,température de couleur K,exposition IL100,fichier")
put("sun.csv.daily", "date,hours of sun above the horizon,mean sunny hours of the measured surfaces", "date,heures de soleil au-dessus de l'horizon,heures d'ensoleillement moyennes des surfaces mesurées")
put("sun.svg.title", "Sun path diagram for {0} in {1}", "Diagramme solaire pour {0} en {1}")
put("sun.svg.sub", "Latitude {0}, longitude {1} - time zone {2} - {3} projection", "Latitude {0}, longitude {1} - fuseau {2} - projection {3}")
put("sun.proj.stereo", "stereographic", "stéréographique")
put("sun.proj.ortho", "orthographic", "orthographique")
put("sun.proj.equi", "equidistant", "équidistante")
put("sun.svg.legend.north", "North is up. Thick lines: solstices and equinoxes. Thin dashed lines: clock hours, summer time included.", "Le nord est en haut. Traits épais : solstices et équinoxes. Traits fins pointillés : heures de l'horloge, heure d'été comprise.")
put("sun.svg.legend.model", "The model's +Y axis is up (plan view). Thick lines: solstices and equinoxes. Thin dashed lines: clock hours, summer time included.", "L'axe +Y du modèle est en haut (vue en plan). Traits épais : solstices et équinoxes. Traits fins pointillés : heures de l'horloge, heure d'été comprise.")
put("sun.svg.legend.hours", "Circles mark whole clock hours on the solstice and equinox days.", "Les cercles marquent les heures pleines de l'horloge les jours de solstice et d'équinoxe.")
put("sun.unit.hours", "h", "h")
put("sun.legend.title", "Hours of direct sun", "Heures de soleil direct")
put("sun.report.position", "Sun on {0} in {1} ({2}): {3}.", "Soleil le {0} à {1} ({2}) : {3}.")
put("sun.report.up", "azimuth {0} deg ({1}), {2} deg above the horizon", "azimut {0}° ({1}), {2}° au-dessus de l'horizon")
put("sun.report.down", "{0} deg below the horizon", "{0}° sous l'horizon")
put("sun.report.day", "Sunrise {0}, solar noon {1}, sunset {2}; daylight {3} h {4} min; highest sun {5} deg.", "Lever {0}, midi solaire {1}, coucher {2} ; durée du jour {3} h {4} min ; soleil au plus haut {5}°.")
put("sun.report.polarday", "Polar day: the sun stays up all day (highest {0} deg, lowest {1} deg).", "Jour polaire : le soleil reste levé toute la journée (au plus haut {0}°, au plus bas {1}°).")
put("sun.report.polarnight", "Polar night: the sun stays below the horizon all day (highest {0} deg).", "Nuit polaire : le soleil reste sous l'horizon toute la journée (au plus haut {0}°).")
put("sun.report.shadow", "{0} % of the studied ground is in shadow ({1} m2).", "{0} % du sol étudié est à l'ombre ({1} m²).")
put("sun.report.hours", "Direct sun on the measured faces: least {0} h, mean {1} h, most {2} h, out of {3} h of sun over {4} day(s); {5} million rays.", "Soleil direct sur les faces mesurées : au moins {0} h, en moyenne {1} h, au plus {2} h, sur {3} h de soleil en {4} jour(s) ; {5} millions de rayons.")
put("sun.auto", "automatic", "automatique")
put("sun.yes", "Yes", "Oui")
put("sun.no", "No", "Non")
C = {
 "gap": ("That clock time does not exist on this day (the clock jumps forward); the time after the jump is used.", "Cette heure n'existe pas ce jour-là (l'horloge avance d'un coup) ; l'heure après le saut est utilisée."),
 "applied": ("The Rhino sun is now at this moment.", "Le soleil de Rhino est maintenant à ce moment."),
 "noSun": ("The Rhino sun could not be changed (is the rendering engine loaded?).", "Le soleil de Rhino n'a pas pu être modifié (le moteur de rendu est-il chargé ?)."),
 "restored": ("The Rhino sun is back as it was before.", "Le soleil de Rhino est revenu comme avant."),
 "nothingToRestore": ("There is nothing to restore: the plug-in has not moved the sun in this file.", "Rien à rétablir : le module n'a pas déplacé le soleil dans ce fichier."),
 "pathDone": ("Sun path diagram drawn ({0} lines). Picture file: {1}", "Diagramme solaire tracé ({0} lignes). Fichier image : {1}"),
 "pickAction": ("What to do (Enter to continue)", "Que faire (Entrée pour continuer)"),
 "menu": ("Sun settings (Enter to accept)", "Réglages du soleil (Entrée pour accepter)"),
 "tooBig": ("The model has {0} triangles, more than the {1} this study handles. Hide objects you do not need, or select fewer.", "Le modèle compte {0} triangles, plus que les {1} que cette étude traite. Masquez les objets inutiles ou sélectionnez-en moins."),
 "night": ("The sun is below the horizon at this time: there is no direct light and no shadow.", "Le soleil est sous l'horizon à cette heure : pas de lumière directe, donc pas d'ombre."),
 "working": ("Calculating (Esc cancels)", "Calcul en cours (Échap annule)"),
 "cancelled": ("Cancelled; the document was not changed.", "Annulé ; le document n'a pas été modifié."),
 "shadeDone": ("Faces of {0} selected object(s) coloured by light and shadow (copies on the layer Terrain::Sun::Shadow view, slightly above the originals).", "Faces de {0} objet(s) sélectionné(s) colorées selon la lumière et l'ombre (copies sur le calque Terrain::Sun::Shadow view, un peu au-dessus des originaux)."),
 "shadowDone": ("Shadow outlines drawn: {0}.", "Contours d'ombre tracés : {0}."),
 "plan": ("Measuring {0} points at {1} sun positions over {2} day(s), step {3} min.", "Mesure de {0} points à {1} positions du soleil sur {2} jour(s), pas de {3} min."),
 "noFaces": ("No faces of the chosen kind were found in the selection.", "Aucune face du type choisi dans la sélection."),
 "hoursDone": ("Sun hours drawn on the model (colours and legend). Daily table: {0}", "Heures de soleil tracées sur le modèle (couleurs et légende). Tableau par jour : {0}"),
 "noPictures": ("No pictures: the sun does not do what this series asks on that day.", "Aucune image : le soleil ne fait pas, ce jour-là, ce que demande cette série."),
 "seriesStart": ("Making {0} pictures in {1}", "Création de {0} images dans {1}"),
 "pictureFailed": ("Picture {0} could not be made.", "L'image {0} n'a pas pu être faite."),
 "viewportUsed": ("The render window could not be saved, so the active viewport was captured instead.", "La fenêtre de rendu n'a pas pu être enregistrée : la vue active a été capturée à la place."),
 "seriesDone": ("{0} of {1} pictures saved in {2}", "{0} images sur {1} enregistrées dans {2}"),
 "seriesStopped": ("Stopped: {0} of {1} pictures saved in {2}", "Arrêt : {0} images sur {1} enregistrées dans {2}"),
}
for k, (e, f) in C.items():
    put("sun.cmd." + k, e, f)
U = {
 "title": ("Sun and shadow", "Soleil et ombres"), "page": ("Step {0} of {1}: {2}", "Étape {0} sur {1} : {2}"),
 "page.0": ("Place and time", "Lieu et heure"), "page.1": ("What do you want to do?", "Que voulez-vous faire ?"), "page.2": ("Details", "Détails"),
 "back": ("Back", "Retour"), "next": ("Next", "Suivant"), "exit": ("Exit", "Quitter"), "today": ("Today", "Aujourd'hui"), "noon": ("Solar noon", "Midi solaire"),
 "zone.auto": ("Automatic (nearest place)", "Automatique (lieu le plus proche)"),
 "action.hint": ("Choose one; you can run the others afterwards.", "Choisissez-en un ; vous pourrez lancer les autres ensuite."),
 "action.setsun": ("Show the sun at this time and move the Rhino sun there", "Montrer le soleil à cette heure et y déplacer le soleil de Rhino"),
 "action.path": ("Draw the sun path diagram of the year", "Tracer le diagramme de la course du soleil sur l'année"),
 "action.shadows": ("Show the shadows at this time (outlines on the ground)", "Montrer les ombres à cette heure (contours au sol)"),
 "action.hours": ("Measure the hours of direct sun on faces over a day or a period", "Mesurer les heures de soleil direct sur les faces, sur un jour ou une période"),
 "action.series": ("Make a series of pictures in natural light (Picture n of m)", "Faire une série d'images en lumière naturelle (Image n sur m)"),
 "action.restore": ("Put the Rhino sun back as it was", "Remettre le soleil de Rhino comme avant"),
 "run.setsun": ("Set the sun", "Placer le soleil"), "run.path": ("Draw the diagram", "Tracer le diagramme"), "run.shadows": ("Show shadows", "Afficher les ombres"),
 "run.hours": ("Measure sun hours", "Mesurer l'ensoleillement"), "run.series": ("Make the pictures", "Faire les images"), "run.restore": ("Restore the sun", "Rétablir le soleil"),
}
for k, (e, f) in U.items():
    put("sun.ui." + k, e, f)
enums = {
 "SunPlaceMode": [("Auto", "Automatic (from the Rhino file)", "Automatique (d'après le fichier Rhino)"), ("Manual", "Manual (type it)", "Manuel (à saisir)")],
 "SunNorthMode": [("Auto", "Automatic (from the Rhino file)", "Automatique (d'après le fichier Rhino)"), ("Manual", "Manual (type the angle)", "Manuel (saisir l'angle)")],
 "SunSurfaces": [("Facades", "Facades (walls)", "Façades (murs)"), ("Upward", "Upward faces (roofs, ground)", "Faces vers le haut (toits, sol)"), ("All", "All faces", "Toutes les faces")],
 "SunSeriesKind": [("DayStory", "The story of a day", "L'histoire d'une journée"), ("EqualSteps", "Equal steps between sunrise and sunset", "Pas égaux du lever au coucher"), ("EveryMinutes", "Every so many minutes", "Toutes les n minutes"), ("ClockTimes", "At chosen clock times", "À des heures choisies"), ("FourSeasons", "Four seasons (solstices and equinoxes)", "Quatre saisons (solstices et équinoxes)"), ("TwelveMonths", "Twelve months", "Douze mois")],
 "SunProjection": [("Stereographic", "Stereographic", "Stéréographique"), ("Equidistant", "Equidistant", "Équidistante"), ("Orthographic", "Orthographic", "Orthographique")],
 "SunPathStyle": [("Flat", "Flat on the ground", "À plat au sol"), ("Dome", "Dome around the model", "Dôme autour du modèle")],
 "SunAction": [("SetSun", "Set the sun", "Placer le soleil"), ("Path", "Sun path diagram", "Diagramme solaire"), ("Shadows", "Shadows", "Ombres"), ("Hours", "Sun hours", "Ensoleillement"), ("Series", "Series of pictures", "Série d'images"), ("Restore", "Restore the sun", "Rétablir le soleil")],
}
for t, vals in enums.items():
    for v, e, f in vals:
        put("sun.enum.%s.%s" % (t, v), e, f)
# option labels from the catalog
for s in cat["settings"]:
    if s["path"].startswith("Sun."):
        put("sun.opt." + s["path"][4:], s["en"]["label"], s["fr"]["label"])
put("sun.opt.Action", "Action", "Action")
# messages 1100-1109: msg.CODE.en / .fixen / .text / .fix
M = [
 ("W1100", "The time zone was taken as {0} from the place ({1} km from its reference place).", "Check it in TerrainSun, or set Sun.TimeZone.", "Le fuseau horaire a été pris à {0} d'après le lieu ({1} km de son lieu de référence).", "Vérifiez-le dans TerrainSun, ou renseignez Sun.TimeZone."),
 ("W1101", "No time zone is known for this place; the clock follows the longitude ({0}).", "Set Sun.TimeZone to your zone, for example Europe/Zurich.", "Aucun fuseau horaire n'est connu pour ce lieu ; l'horloge suit la longitude ({0}).", "Renseignez Sun.TimeZone avec votre fuseau, par exemple Europe/Zurich."),
 ("I1102", "Polar day: the sun does not set on {0}.", "", "Jour polaire : le soleil ne se couche pas le {0}.", ""),
 ("I1103", "Polar night: the sun does not rise on {0}.", "", "Nuit polaire : le soleil ne se lève pas le {0}.", ""),
 ("E1104", "The place of the model is not known.", "Set Sun.PlaceMode to Manual and enter the latitude and longitude, or set the Earth anchor point of the Rhino file.", "Le lieu du modèle n'est pas connu.", "Mettez Sun.PlaceMode sur Manual et saisissez la latitude et la longitude, ou renseignez le point d'ancrage terrestre du fichier Rhino."),
 ("E1105", "The date or time \"{0}\" is not valid.", "Use year-month-day such as 2026-06-21, and HH:mm on a 24 hour clock such as 15:30.", "La date ou l'heure « {0} » n'est pas valide.", "Utilisez année-mois-jour, par exemple 2026-06-21, et HH:mm sur 24 heures, par exemple 15:30."),
 ("W1106", "North is not set in the document, so the model +Y axis is taken as north.", "Set the Earth anchor point of the Rhino file, or set Sun.NorthMode to Manual with the angle.", "Le nord n'est pas défini dans le document ; l'axe +Y du modèle est pris pour le nord.", "Renseignez le point d'ancrage terrestre du fichier Rhino, ou mettez Sun.NorthMode sur Manual avec l'angle."),
 ("W1107", "The study would shoot {0} million rays; the step was made {1} minutes to stay within {2} million.", "Choose fewer days, a larger Sun.StepMinutes or Sun.SampleSpacing, or a smaller selection.", "L'étude tirerait {0} millions de rayons ; le pas a été porté à {1} minutes pour rester sous {2} millions.", "Choisissez moins de jours, un Sun.StepMinutes ou un Sun.SampleSpacing plus grand, ou une sélection plus petite."),
 ("E1108", "The year {0} is outside the years 1 to 6000 for which the sun position method is valid.", "Choose a date between the year 1 and the year 6000.", "L'année {0} est hors des années 1 à 6000 pour lesquelles la méthode de position du soleil est valable.", "Choisissez une date entre l'an 1 et l'an 6000."),
 ("E1109", "There is nothing to cast shadows: no meshes or surfaces were found.", "Select the objects, or make sure they are visible.", "Rien ne peut projeter d'ombre : aucun maillage ni surface trouvé.", "Sélectionnez les objets, ou vérifiez qu'ils sont visibles."),
]
ENM, FRM = collections.OrderedDict(), collections.OrderedDict()
for code, t, f, tf, ff in M:
    for d in (ENM, FRM):
        d["msg.%s.en" % code] = t
        d["msg.%s.fixen" % code] = f
    ENM["msg.%s.text" % code] = t
    ENM["msg.%s.fix" % code] = f
    FRM["msg.%s.text" % code] = tf
    FRM["msg.%s.fix" % code] = ff
EN.update(ENM); FR.update(FRM)

def patch(name, new):
    path = D + name
    raw = open(path, encoding="utf-8").read()
    doc = json.loads(raw, object_pairs_hook=collections.OrderedDict)
    mine = set(new)
    items = [(k, v) for k, v in doc.items() if k not in mine]
    out = collections.OrderedDict()
    for k, v in items:
        out[k] = v
        if k == "sun.alt":
            for nk in sorted(new):
                out[nk] = new[nk]
    text = json.dumps(out, indent=1, ensure_ascii=False)
    open(path, "w", encoding="utf-8").write(text + ("\n" if raw.endswith("\n") else ""))
patch("Terra.Strings.Strings.en.json", EN)
patch("Terra.Strings.Strings.fr.json", FR)
print(len(EN), len(FR))
