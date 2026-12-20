#!/usr/bin/env python3
"""Inserts (or refreshes) the Sun.* entries of src/Terra.Core/Terra.SettingsCatalog.json right after Style.SunAltitude. Idempotent."""
import json, sys
path = "src/Terra.Core/Terra.SettingsCatalog.json"
raw = open(path, encoding="utf-8").read()
doc = json.loads(raw)
E = []
def add(p, enl, entip, enkw, frl, frtip, frkw):
    E.append({"path": p, "step": "Model.Style", "tier": "more",
              "en": {"label": enl, "tip": entip, "keywords": enkw},
              "fr": {"label": frl, "tip": frtip, "keywords": frkw}})
add("Sun.PlaceMode", "Place of the sun study", "Auto takes the place from the Rhino file (Earth anchor) or from the Terrain Builder model; Manual uses the latitude and longitude below.", ["sun", "place", "location", "latitude", "longitude", "earth anchor", "shadow"],
    "Lieu de l'étude solaire", "Auto prend le lieu dans le fichier Rhino (point d'ancrage terrestre) ou dans le modèle Terrain Builder ; Manuel utilise la latitude et la longitude ci-dessous.", ["soleil", "lieu", "position", "latitude", "longitude", "ancrage", "ombre"])
add("Sun.Latitude", "Latitude (degrees north)", "Where the model is on Earth, from -90 (south pole) to 90 (north pole). Used when the place is Manual. Example: Bern 46.95, Valparaiso -33.05, Nairobi -1.29.", ["sun", "latitude", "place", "north", "south", "shadow"],
    "Latitude (degrés nord)", "Où se trouve le modèle sur Terre, de -90 (pôle sud) à 90 (pôle nord). Utilisée si le lieu est Manuel. Exemples : Berne 46,95, Valparaiso -33,05, Nairobi -1,29.", ["soleil", "latitude", "lieu", "nord", "sud", "ombre"])
add("Sun.Longitude", "Longitude (degrees east)", "Where the model is on Earth, from -180 (west) to 180 (east). Used when the place is Manual. Example: Kyoto 135.77, Austin -97.74, Utrecht 5.12.", ["sun", "longitude", "place", "east", "west", "shadow"],
    "Longitude (degrés est)", "Où se trouve le modèle sur Terre, de -180 (ouest) à 180 (est). Utilisée si le lieu est Manuel. Exemples : Kyoto 135,77, Austin -97,74, Utrecht 5,12.", ["soleil", "longitude", "lieu", "est", "ouest", "ombre"])
add("Sun.ElevationM", "Height above sea level (m)", "Height of the site above sea level; it changes the air pressure used for the bending of light at the horizon. Used when the place is Manual.", ["sun", "elevation", "altitude", "height", "pressure", "refraction"],
    "Altitude au-dessus de la mer (m)", "Altitude du site ; elle modifie la pression de l'air utilisée pour la courbure de la lumière à l'horizon. Utilisée si le lieu est Manuel.", ["soleil", "altitude", "hauteur", "pression", "réfraction"])
add("Sun.TimeZone", "Time zone", "A zone name such as Europe/Zurich, America/Santiago, Africa/Nairobi, Asia/Tokyo, or an offset such as UTC+05:30. Empty chooses the zone of the nearest known place; check it near a border.", ["sun", "time zone", "timezone", "clock", "daylight saving", "utc", "offset"],
    "Fuseau horaire", "Un nom de zone comme Europe/Zurich, America/Santiago, Africa/Nairobi, Asia/Tokyo, ou un décalage comme UTC+05:30. Vide : la zone du lieu connu le plus proche ; vérifiez-la près d'une frontière.", ["soleil", "fuseau", "horaire", "heure d'été", "utc", "décalage"])
add("Sun.NorthMode", "Direction of north", "Auto takes true north from the Rhino file (Earth anchor) or from the Terrain Builder model (its rotation and the grid convergence); Manual uses the angle below.", ["sun", "north", "compass", "orientation", "convergence", "rotation"],
    "Direction du nord", "Auto prend le nord vrai dans le fichier Rhino (point d'ancrage terrestre) ou dans le modèle Terrain Builder (sa rotation et la convergence des méridiens) ; Manuel utilise l'angle ci-dessous.", ["soleil", "nord", "boussole", "orientation", "convergence", "rotation"])
add("Sun.NorthAngleDeg", "North angle (degrees)", "How far true north is turned anticlockwise from the model's +Y axis, seen from above. 0 means +Y is north; 90 means north points to the left (-X). Used when the north is Manual.", ["sun", "north", "angle", "rotation", "compass", "orientation"],
    "Angle du nord (degrés)", "De combien le nord vrai est tourné dans le sens anti-horaire par rapport à l'axe +Y du modèle, vu du dessus. 0 : +Y est le nord ; 90 : le nord pointe vers la gauche (-X). Utilisé si le nord est Manuel.", ["soleil", "nord", "angle", "rotation", "boussole", "orientation"])
add("Sun.Date", "Day of the study", "The day as year-month-day, for example 2026-06-21. Empty or \"today\" uses today's date on this computer. The day is read on the clock of the time zone.", ["sun", "date", "day", "calendar", "solstice", "equinox"],
    "Jour de l'étude", "Le jour sous la forme année-mois-jour, par exemple 2026-06-21. Vide ou \"today\" : la date du jour de cet ordinateur. Le jour se lit sur l'horloge du fuseau horaire.", ["soleil", "date", "jour", "calendrier", "solstice", "équinoxe"])
add("Sun.Time", "Time of day", "The clock time for TerrainSun on a 24 hour clock, for example 15:30. It is the wall-clock time of the time zone, with summer time where it applies.", ["sun", "time", "hour", "clock", "noon"],
    "Heure de la journée", "L'heure pour TerrainSun sur 24 heures, par exemple 15:30. C'est l'heure légale du fuseau, avec l'heure d'été quand elle s'applique.", ["soleil", "heure", "horloge", "midi"])
add("Sun.FirstDate", "First day of a sun-hours study", "Start of a period for TerrainSunStudy, as year-month-day. Empty studies only the day of the study. Use a whole year to see the sun hours of every season.", ["sun", "period", "first", "start", "season", "year", "hours"],
    "Premier jour de l'étude d'ensoleillement", "Début d'une période pour TerrainSunStudy, au format année-mois-jour. Vide : seulement le jour de l'étude. Une année entière montre l'ensoleillement de chaque saison.", ["soleil", "période", "début", "saison", "année", "heures"])
add("Sun.LastDate", "Last day of a sun-hours study", "End of the period, as year-month-day. Empty uses the first day only.", ["sun", "period", "last", "end", "season", "year", "hours"],
    "Dernier jour de l'étude d'ensoleillement", "Fin de la période, au format année-mois-jour. Vide : le premier jour seulement.", ["soleil", "période", "fin", "saison", "année", "heures"])
add("Sun.DayStride", "Use every n-th day", "1 uses every day of the period; 7 uses one day a week and finishes seven times faster, with a small loss of accuracy.", ["sun", "stride", "days", "speed", "period"],
    "Un jour sur n", "1 utilise chaque jour de la période ; 7 utilise un jour par semaine et va sept fois plus vite, avec une petite perte de précision.", ["soleil", "pas", "jours", "vitesse", "période"])
add("Sun.StepMinutes", "Minutes between sun positions", "Smaller steps follow moving shadows more closely and take longer. 10 minutes is good for most studies; use 5 for narrow streets.", ["sun", "step", "minutes", "interval", "accuracy", "speed"],
    "Minutes entre deux positions du soleil", "Des pas plus petits suivent mieux les ombres mobiles et prennent plus de temps. 10 minutes conviennent à la plupart des études ; 5 pour les rues étroites.", ["soleil", "pas", "minutes", "intervalle", "précision", "vitesse"])
add("Sun.MinElevationDeg", "Lowest sun height that counts (degrees)", "The sun counts as shining only when it is higher than this above the horizon. 0 is the horizon; 5 ignores the weak light of the first minutes after sunrise.", ["sun", "minimum", "elevation", "horizon", "height", "threshold"],
    "Hauteur minimale du soleil retenue (degrés)", "Le soleil compte comme éclairant seulement quand il est plus haut que cette valeur au-dessus de l'horizon. 0 est l'horizon ; 5 ignore la lumière faible des premières minutes.", ["soleil", "minimum", "hauteur", "horizon", "seuil"])
add("Sun.FromHour", "Count the sun from (hour)", "Start of the daily window of a study on the local clock, for example 9 to count office hours only.", ["sun", "window", "from", "hour", "office"],
    "Compter le soleil à partir de (heure)", "Début de la plage horaire quotidienne d'une étude sur l'horloge locale, par exemple 9 pour ne compter que les heures de bureau.", ["soleil", "plage", "depuis", "heure", "bureau"])
add("Sun.ToHour", "Count the sun until (hour)", "End of the daily window of a study on the local clock; 24 means the end of the day.", ["sun", "window", "until", "hour", "office"],
    "Compter le soleil jusqu'à (heure)", "Fin de la plage horaire quotidienne d'une étude sur l'horloge locale ; 24 signifie la fin de la journée.", ["soleil", "plage", "jusqu'à", "heure", "bureau"])
add("Sun.Surfaces", "Surfaces to measure", "Facades measures the near-vertical walls, Upward the roofs, terraces and ground, All every face.", ["sun", "surfaces", "facades", "walls", "roofs", "ground", "measure"],
    "Surfaces à mesurer", "Façades mesure les murs presque verticaux, Dessus les toits, terrasses et sol, Toutes chaque face.", ["soleil", "surfaces", "façades", "murs", "toits", "sol", "mesure"])
add("Sun.SampleSpacing", "Distance between measuring points", "Distance between the points where the sun hours are measured on the faces, in model units. 0 chooses it from the size of the model. Smaller gives a finer picture and takes longer.", ["sun", "spacing", "sample", "points", "resolution", "grid"],
    "Distance entre points de mesure", "Distance entre les points où l'on mesure l'ensoleillement sur les faces, en unités du modèle. 0 la choisit selon la taille du modèle. Plus petit : image plus fine, calcul plus long.", ["soleil", "espacement", "points", "résolution", "grille"])
add("Sun.CellSize", "Ground shadow cell size", "Size of the cells of a ground shadow map in model units. 0 chooses it from the size of the model.", ["sun", "cell", "shadow", "map", "resolution", "ground"],
    "Taille des cellules d'ombre au sol", "Taille des cellules d'une carte d'ombre au sol, en unités du modèle. 0 la choisit selon la taille du modèle.", ["soleil", "cellule", "ombre", "carte", "résolution", "sol"])
add("Sun.Supersample", "Shadow edge smoothness", "How many test rays per cell side the ground shadow map uses: 1 is fastest and has hard edges, 4 gives soft, accurate edges.", ["sun", "smooth", "edges", "supersample", "quality", "antialias"],
    "Douceur des bords d'ombre", "Nombre de rayons d'essai par côté de cellule dans la carte d'ombre au sol : 1 est le plus rapide, avec des bords durs ; 4 donne des bords doux et précis.", ["soleil", "douceur", "bords", "qualité", "lissage"])
add("Sun.Projection", "Sun path diagram projection", "Stereographic keeps shapes true, Equidistant spaces the heights evenly, Orthographic shows the sky as seen from the side.", ["sun", "path", "diagram", "projection", "sky", "stereographic"],
    "Projection du diagramme solaire", "Stéréographique conserve les formes, Équidistante espace les hauteurs régulièrement, Orthographique montre le ciel vu de côté.", ["soleil", "trajectoire", "diagramme", "projection", "ciel", "stéréographique"])
add("Sun.PathStyle", "Sun path diagram style", "Flat draws the diagram on the ground like a map, north up; Dome draws it as a half-sphere around the model so that you see where the sun stands in the sky.", ["sun", "path", "diagram", "dome", "flat", "style"],
    "Style du diagramme solaire", "Plat trace le diagramme au sol comme une carte, nord en haut ; Dôme le trace en demi-sphère autour du modèle pour voir où se tient le soleil dans le ciel.", ["soleil", "trajectoire", "diagramme", "dôme", "plat", "style"])
add("Sun.HourLines", "Hour lines in the sun path diagram", "Draws the lines the sun follows at each clock hour through the year (the figure-eight lines).", ["sun", "path", "hours", "analemma", "lines", "diagram"],
    "Lignes d'heures du diagramme solaire", "Trace les lignes que suit le soleil à chaque heure d'horloge au fil de l'année (les lignes en huit).", ["soleil", "trajectoire", "heures", "analemme", "lignes", "diagramme"])
add("Sun.SeriesKind", "Kind of light series", "DayStory: dawn, sunrise, golden hour, noon, sunset, dusk. EqualSteps: pictures spread over the daylight. EveryMinutes, ClockTimes, FourSeasons (solstices and equinoxes) or TwelveMonths.", ["sun", "series", "pictures", "render", "light", "story", "seasons"],
    "Type de série de lumières", "DayStory : aube, lever, heure dorée, midi, coucher, crépuscule. EqualSteps : images réparties sur la journée. EveryMinutes, ClockTimes, FourSeasons (solstices et équinoxes) ou TwelveMonths.", ["soleil", "série", "images", "rendu", "lumière", "histoire", "saisons"])
add("Sun.SeriesCount", "Pictures of an equal-steps series", "How many pictures an EqualSteps series makes between sunrise and sunset.", ["sun", "series", "count", "pictures", "render"],
    "Images d'une série à pas égaux", "Combien d'images une série EqualSteps produit entre le lever et le coucher du soleil.", ["soleil", "série", "nombre", "images", "rendu"])
add("Sun.SeriesMinutes", "Minutes between pictures", "Time between two pictures of an EveryMinutes series.", ["sun", "series", "minutes", "interval", "render"],
    "Minutes entre deux images", "Durée entre deux images d'une série EveryMinutes.", ["soleil", "série", "minutes", "intervalle", "rendu"])
add("Sun.SeriesTimes", "Clock times of the pictures", "Times of a ClockTimes series on the 24 hour clock, separated by commas, for example 09:00,12:00,18:30.", ["sun", "series", "times", "clock", "render"],
    "Heures des images", "Heures d'une série ClockTimes sur 24 heures, séparées par des virgules, par exemple 09:00,12:00,18:30.", ["soleil", "série", "heures", "horloge", "rendu"])
add("Sun.ImageWidth", "Picture width (pixels)", "Width of the pictures of a light series.", ["sun", "series", "image", "width", "size", "pixels", "resolution"],
    "Largeur des images (pixels)", "Largeur des images d'une série de lumières.", ["soleil", "série", "image", "largeur", "taille", "pixels", "résolution"])
add("Sun.ImageHeight", "Picture height (pixels)", "Height of the pictures of a light series.", ["sun", "series", "image", "height", "size", "pixels", "resolution"],
    "Hauteur des images (pixels)", "Hauteur des images d'une série de lumières.", ["soleil", "série", "image", "hauteur", "taille", "pixels", "résolution"])
add("Sun.ApplyToRhinoSun", "Move the Rhino sun", "When on, TerrainSun and the series set the sun of the Rhino document to the studied moment, so that shaded and rendered views show its light and shadows.", ["sun", "rhino", "apply", "light", "shadow", "render"],
    "Déplacer le soleil de Rhino", "Si activé, TerrainSun et la série placent le soleil du document Rhino au moment étudié, pour que les vues ombrées et les rendus montrent sa lumière et ses ombres.", ["soleil", "rhino", "appliquer", "lumière", "ombre", "rendu"])
paths = {e["path"] for e in E}
doc["settings"] = [s for s in doc["settings"] if s["path"] not in paths]
idx = [i for i, s in enumerate(doc["settings"]) if s["path"] == "Style.SunAltitude"][0]
doc["settings"][idx + 1:idx + 1] = E
out = json.dumps(doc, indent=1, ensure_ascii=False)
open(path, "w", encoding="utf-8").write(out + ("\n" if raw.endswith("\n") else ""))
print(len(E), "entries")
