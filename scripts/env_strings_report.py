# -*- coding: utf-8 -*-
# Strings of the site data module (M3 Env): report text, charts, classes.  key: (English, French)
R = {}
def add(k, e, f): R[k] = (e, f)

# --- sections and labels of the report
add('env.rep.title', 'Site report: {0}', 'Rapport de site : {0}')
add('env.rep.subtitle', 'Made {0} UTC; local time at the site {1} ({2})', 'Établi le {0} UTC ; heure locale du site {1} ({2})')
add('env.rep.footer', 'Terrain Builder site report, format {0}. Figures come from the services named under "Data sources"; read "Limits" before relying on them.', 'Rapport de site Terrain Builder, format {0}. Les chiffres viennent des services nommés dans « Sources des données » ; lisez « Limites » avant de vous y fier.')
add('env.sec.summary', 'Summary', 'Résumé')
add('env.sec.place', 'Place and time', 'Lieu et heure')
add('env.sec.weather', 'Weather now and forecast', 'Météo actuelle et prévisions')
add('env.sec.climate', 'Climate', 'Climat')
add('env.sec.soil', 'Soil', 'Sol')
add('env.sec.hazards', 'Hazards', 'Aléas')
add('env.sec.sources', 'Data sources', 'Sources des données')
add('env.sec.network', 'Network use', 'Utilisation du réseau')
add('env.sec.limits', 'Limits', 'Limites')
add('env.k.place', 'Place', 'Lieu')
add('env.k.elevation', 'Elevation above sea level', 'Altitude au-dessus du niveau de la mer')
add('env.k.zone', 'Time zone', 'Fuseau horaire')
add('env.k.zonefrom', 'Time zone chosen from', 'Fuseau horaire choisi d\'après')
add('env.k.koppen', 'Climate zone (Köppen-Geiger)', 'Zone climatique (Köppen-Geiger)')
add('env.k.meantemp', 'Mean annual temperature', 'Température moyenne annuelle')
add('env.k.rain', 'Annual precipitation', 'Précipitations annuelles')
add('env.k.hardiness', 'Plant hardiness zone (USDA)', 'Zone de rusticité des plantes (USDA)')
add('env.k.soil', 'Soil texture', 'Texture du sol')
add('env.k.hazards', 'Highest hazard level', 'Niveau d\'aléa le plus haut')
add('env.k.coords', 'Coordinates', 'Coordonnées')
add('env.k.placefrom', 'Place taken from', 'Lieu pris dans')
add('env.k.hemisphere', 'Hemisphere', 'Hémisphère')
add('env.k.season', 'Season now (meteorological)', 'Saison actuelle (météorologique)')
add('env.k.localtime', 'Local time when the report was made', 'Heure locale à l\'établissement du rapport')
add('env.k.today', 'The sun today', 'Le soleil aujourd\'hui')
add('env.k.longestday', 'Longest day', 'Jour le plus long')
add('env.k.shortestday', 'Shortest day', 'Jour le plus court')
add('env.k.observed', 'Observed', 'Relevé')
add('env.k.conditions', 'Conditions', 'Conditions')
add('env.k.temp', 'Temperature', 'Température')
add('env.k.feels', 'feels like', 'ressenti')
add('env.k.humidity', 'Relative humidity', 'Humidité relative')
add('env.k.wind', 'Wind', 'Vent')
add('env.k.gusts', 'gusts', 'rafales')
add('env.k.pressure', 'Air pressure', 'Pression atmosphérique')
add('env.k.cloud', 'Cloud cover', 'Couverture nuageuse')
add('env.k.precipnow', 'Precipitation (last hour)', 'Précipitations (dernière heure)')
add('env.k.forecast', 'Forecast', 'Prévisions')
add('env.k.period', 'Years used', 'Années utilisées')
add('env.k.annualmin', 'average yearly low', 'minimum annuel moyen')
add('env.k.solar', 'Solar energy on a flat surface', 'Énergie solaire sur une surface horizontale')
add('env.k.hdd', 'Heating degree days', 'Degrés-jours de chauffage')
add('env.k.cdd', 'Cooling degree days', 'Degrés-jours de refroidissement')
add('env.k.frostdays', 'Frost days a year (low below 0 °C)', 'Jours de gel par an (minimum sous 0 °C)')
add('env.k.icedays', 'Ice days a year (high below 0 °C)', 'Jours sans dégel par an (maximum sous 0 °C)')
add('env.k.hot30', 'Days a year of 30 °C or more', 'Jours par an à 30 °C ou plus')
add('env.k.hot35', 'Days a year of 35 °C or more', 'Jours par an à 35 °C ou plus')
add('env.k.growing', 'Growing days a year (daily mean 5 °C or more)', 'Jours de végétation par an (moyenne quotidienne de 5 °C ou plus)')
add('env.k.heavy20', 'Days a year with 20 mm or more of rain', 'Jours par an avec 20 mm de pluie ou plus')
add('env.k.hottest', 'Hottest day of the record', 'Jour le plus chaud de la période')
add('env.k.coldest', 'Coldest night of the record', 'Nuit la plus froide de la période')
add('env.k.wettest', 'Wettest day of the record', 'Jour le plus pluvieux de la période')
add('env.k.gustiest', 'Strongest gust of the record', 'Rafale la plus forte de la période')
add('env.k.prevailing', 'Prevailing wind', 'Vent dominant')
add('env.k.monthly', 'Monthly figures (average of the years used)', 'Chiffres mensuels (moyenne des années utilisées)')
add('env.k.texture', 'Texture (USDA class)', 'Texture (classe USDA)')
add('env.k.sand', 'Sand', 'Sable')
add('env.k.silt', 'Silt', 'Limon')
add('env.k.clay', 'Clay', 'Argile')
add('env.k.ph', 'Acidity (pH in water)', 'Acidité (pH eau)')
add('env.k.carbon', 'Organic carbon', 'Carbone organique')
add('env.k.bulk', 'Bulk density of the fine soil', 'Densité apparente de la terre fine')
add('env.k.cec', 'Cation exchange capacity', 'Capacité d\'échange cationique')
add('env.k.nitrogen', 'Total nitrogen', 'Azote total')
add('env.k.drainage', 'Drainage typical of this texture', 'Drainage typique de cette texture')
add('env.k.hsg', 'Hydrologic soil group typical of this texture', 'Groupe hydrologique typique de cette texture')
add('env.val.unknown', 'unknown', 'inconnu')
add('env.val.rough', '{0}: {1} (a rough guess from the latitude only)', '{0} : {1} (estimation grossière d\'après la latitude seule)')
add('env.val.nohazard', 'none recorded', 'aucun signalé')
add('env.val.sitetime', 'local time of the site', 'heure locale du site')
add('env.val.dst', 'daylight saving time', 'heure d\'été')
add('env.val.from', 'from {0}', 'direction {0}')
add('env.val.period', '{0} to {1} ({2} usable years)', '{0} à {1} ({2} années utilisables)')
add('env.val.wetdays', '{0} wet days', '{0} jours de pluie')
add('env.val.base', 'base {0}', 'base {0}')
add('env.val.prevailing', 'from the {0} on {1} % of the days', 'direction {0} pendant {1} % des jours')
add('env.missing.notasked', 'This part was not asked for.', 'Cette partie n\'a pas été demandée.')
add('env.missing.failed', 'This part could not be loaded.', 'Cette partie n\'a pas pu être chargée.')
add('env.col.date', 'Date', 'Date')
add('env.col.conditions', 'Conditions', 'Conditions')
add('env.col.tmin', 'Low', 'Min.')
add('env.col.tmax', 'High', 'Max.')
add('env.col.rain', 'Rain', 'Pluie')
add('env.col.chance', 'Chance', 'Probabilité')
add('env.col.wind', 'Wind', 'Vent')
add('env.col.uv', 'UV', 'UV')
add('env.col.year', 'Year', 'Année')
add('env.col.hazard', 'Hazard', 'Aléa')
add('env.col.level', 'Level', 'Niveau')
add('env.col.basis', 'Basis', 'Fondement')
add('env.col.topic', 'Topic', 'Thème')
add('env.col.provider', 'Service', 'Service')
add('env.col.state', 'State', 'État')
add('env.col.licence', 'Licence', 'Licence')
add('env.row.tmax', 'Daily high', 'Maximum quotidien')
add('env.row.tmean', 'Daily mean', 'Moyenne quotidienne')
add('env.row.tmin', 'Daily low', 'Minimum quotidien')
add('env.row.rain', 'Precipitation', 'Précipitations')
add('env.row.wetdays', 'Wet days (1 mm or more)', 'Jours de pluie (1 mm ou plus)')
add('env.row.wind', 'Wind (daily highest)', 'Vent (maximum quotidien)')
add('env.row.solar', 'Sun, kWh/m² a day', 'Soleil, kWh/m² par jour')
add('env.row.hdd', 'Heating degree days', 'Degrés-jours de chauffage')
add('env.row.cdd', 'Cooling degree days', 'Degrés-jours de refroidissement')
add('env.row.daylight', 'Daylight, hours', 'Durée du jour, heures')
for i, (e, f) in enumerate([('Jan','janv.'),('Feb','févr.'),('Mar','mars'),('Apr','avr.'),('May','mai'),('Jun','juin'),('Jul','juil.'),('Aug','août'),('Sep','sept.'),('Oct','oct.'),('Nov','nov.'),('Dec','déc.')], 1):
    add('env.month.%d' % i, e, f)
add('env.season.winter', 'winter', 'hiver')
add('env.season.spring', 'spring', 'printemps')
add('env.season.summer', 'summer', 'été')
add('env.season.autumn', 'autumn', 'automne')
add('env.hemi.north', 'northern', 'nord')
add('env.hemi.south', 'southern', 'sud')
add('env.hemi.east', 'eastern', 'est')
add('env.hemi.west', 'western', 'ouest')
add('env.place.src.Settings', 'the coordinates typed in the settings', 'les coordonnées saisies dans les réglages')
add('env.place.src.EarthAnchor', 'the Earth anchor point of the Rhino file', 'le point d\'ancrage terrestre du fichier Rhino')
add('env.place.src.TerrainModel', 'the position of the Terrain Builder model', 'la position du modèle Terrain Builder')
add('env.place.src.Typed', 'text typed by you (coordinates)', 'un texte saisi par vous (coordonnées)')
add('env.place.src.Search', 'a place name (known place or place search)', 'un nom de lieu (lieu connu ou recherche de lieu)')
add('env.elev.src.settings', 'typed in the settings', 'saisie dans les réglages')
add('env.elev.src.earth-anchor', 'Earth anchor point of the Rhino file', 'point d\'ancrage terrestre du fichier Rhino')
add('env.elev.src.model', 'the Terrain Builder model', 'le modèle Terrain Builder')
add('env.elev.src.place-search', 'place search', 'recherche de lieu')
add('env.elev.src.open-meteo-elevation', 'Copernicus DEM 90 m via Open-Meteo', 'Copernicus DEM 90 m via Open-Meteo')
add('env.zone.src.Settings', 'the settings', 'les réglages')
add('env.zone.src.WeatherService', 'the weather service (from the coordinates)', 'le service météo (d\'après les coordonnées)')
add('env.zone.src.PlaceSearch', 'the place search', 'la recherche de lieu')
add('env.zone.src.Document', 'the Rhino file', 'le fichier Rhino')
add('env.zone.src.NearestPlace', 'the nearest place of the time zone database', 'le lieu le plus proche de la base des fuseaux horaires')
add('env.zone.src.Longitude', 'the longitude (no zone is known here)', 'la longitude (aucun fuseau n\'est connu ici)')
add('env.sun.today', 'sunrise {0}, sunset {1}', 'lever {0}, coucher {1}')
add('env.sun.polarday', 'polar day: the sun does not set today', 'jour polaire : le soleil ne se couche pas aujourd\'hui')
add('env.sun.polarnight', 'polar night: the sun does not rise today', 'nuit polaire : le soleil ne se lève pas aujourd\'hui')
add('env.sun.noonelev', 'sun {0}° high at noon', 'soleil à {0}° à midi')
add('env.sun.polarnote', 'At this latitude the sun stays above or below the horizon for whole days at some time of the year.', 'À cette latitude, le soleil reste au-dessus ou au-dessous de l\'horizon des journées entières à certaines périodes de l\'année.')
add('env.credit.sun', 'Sun times: NREL solar position algorithm and the IANA time zone database, calculated on this computer', 'Heures du soleil : algorithme de position solaire du NREL et base de fuseaux horaires IANA, calculés sur cet ordinateur')
add('env.weather.note', 'Values are for the grid cell at {0} above sea level; time zone {1}.', 'Les valeurs sont celles de la maille située à {0} d\'altitude ; fuseau horaire {1}.')
add('env.weather.stale', 'This is a saved copy from {0} UTC, not the weather now.', 'Ceci est une copie enregistrée du {0} UTC, pas la météo actuelle.')
add('env.climate.rough', 'No climate data was loaded. From the latitude alone the zone is probably {0} ({1}); this is only a rough guess for the latitude band, not the climate of the site.', 'Aucune donnée de climat n\'a été chargée. D\'après la latitude seule, la zone est probablement {0} ({1}) ; ce n\'est qu\'une estimation grossière pour la bande de latitude, pas le climat du site.')
add('env.climate.note', 'Worked out from daily reanalysis values for a grid cell at {0} above sea level; hardiness zones from a short record are indicative only.', 'Calculé à partir de valeurs quotidiennes de réanalyse pour une maille à {0} d\'altitude ; les zones de rusticité tirées d\'une courte période sont indicatives.')
add('env.chart.climate.title', 'Climate diagram: monthly rain (bars) and temperature (lines)', 'Diagramme climatique : pluie mensuelle (barres) et température (lignes)')
add('env.chart.climate.desc', 'Mean temperature {0}, precipitation {1} a year.', 'Température moyenne {0}, précipitations {1} par an.')
add('env.chart.rain', 'rain', 'pluie')
add('env.chart.tmean', 'mean temperature', 'température moyenne')
add('env.chart.trange', 'daily high and low', 'maximum et minimum quotidiens')
add('env.chart.wind.title', 'Wind rose: share of days by the direction the wind blows from', 'Rose des vents : part des jours selon la direction d\'où souffle le vent')
add('env.chart.wind.desc', 'The wind blows most often from the {0}, on {1} % of the days.', 'Le vent souffle le plus souvent de direction {0}, pendant {1} % des jours.')
add('env.chart.wind.none', 'No wind direction data.', 'Aucune donnée de direction du vent.')
# koppen words
for c, (e, f) in {'A': ('tropical', 'tropical'), 'B': ('arid', 'aride'), 'C': ('temperate', 'tempéré'), 'D': ('cold (continental)', 'froid (continental)'), 'E': ('polar', 'polaire')}.items():
    add('env.k1.' + c, e, f)
for c, (e, f) in {'f': ('no dry season', 'sans saison sèche'), 'm': ('monsoon', 'mousson'), 's': ('dry summer', 'été sec'), 'w': ('dry winter', 'hiver sec'), 'W': ('desert', 'désert'), 'S': ('steppe', 'steppe'), 'T': ('tundra', 'toundra'), 'F': ('ice cap', 'calotte glaciaire')}.items():
    add('env.k2.' + c, e, f)
for c, (e, f) in {'a': ('hot summer', 'été chaud'), 'b': ('warm summer', 'été tiède'), 'c': ('cool summer', 'été frais'), 'd': ('very cold winter', 'hiver très froid'), 'h': ('hot', 'chaud'), 'k': ('cold', 'froid')}.items():
    add('env.k3.' + c, e, f)
# levels, hazards
add('env.level.None', 'none recorded', 'aucun signalé')
add('env.level.Low', 'low', 'faible')
add('env.level.Moderate', 'moderate', 'modéré')
add('env.level.High', 'high', 'élevé')
add('env.level.NA', 'not assessed', 'non évalué')
H = {
 'seismic': ('Earthquakes', 'Séismes',
   '{0} earthquakes of magnitude {1} or more within {2} km in the last {3} years; the strongest was magnitude {4}, the nearest {5} km away.',
   '{0} séismes de magnitude {1} ou plus à moins de {2} km ces {3} dernières années ; le plus fort avait une magnitude de {4}, le plus proche était à {5} km.',
   'None if the catalogue lists no event; low for any event; moderate from magnitude 6 or 20 events; high from magnitude 7 or 100 events.',
   'Aucun si le catalogue ne liste aucun événement ; faible pour un événement ; modéré dès la magnitude 6 ou 20 événements ; élevé dès la magnitude 7 ou 100 événements.'),
 'heat': ('Heat', 'Chaleur',
   '{0} days a year are hotter than 35 °C (95 °F); the hottest day of the record reached {1} on {2}.',
   '{0} jours par an dépassent 35 °C (95 °F) ; le jour le plus chaud de la période a atteint {1} le {2}.',
   'By days a year of 35 °C or more: low from 1, moderate from 10, high from 30.',
   'Selon les jours par an à 35 °C ou plus : faible dès 1, modéré dès 10, élevé dès 30.'),
 'cold': ('Frost and cold', 'Gel et froid',
   '{0} frost days a year; the lowest temperature of an average year is {1}; the coldest night of the record reached {2} on {3}.',
   '{0} jours de gel par an ; la température la plus basse d\'une année moyenne est de {1} ; la nuit la plus froide de la période a atteint {2} le {3}.',
   'None under one frost day a year; low when the yearly low stays above -10 °C; moderate to -25 °C; high below.',
   'Aucun sous un jour de gel par an ; faible quand le minimum annuel reste au-dessus de -10 °C ; modéré jusqu\'à -25 °C ; élevé au-dessous.'),
 'rain': ('Heavy rain', 'Fortes pluies',
   'The wettest day of the record had {0} on {1}; {2} days a year have 20 mm (0.8 in) or more.',
   'Le jour le plus pluvieux de la période a reçu {0} le {1} ; {2} jours par an reçoivent 20 mm (0,8 in) ou plus.',
   'By the wettest day: low from 40 mm, moderate from 75 mm, high from 150 mm.',
   'Selon le jour le plus pluvieux : faible dès 40 mm, modéré dès 75 mm, élevé dès 150 mm.'),
 'wind': ('Strong wind', 'Vent fort',
   'The strongest gust of the record was {0} on {1} (reanalysis model, not a measurement).',
   'La rafale la plus forte de la période était de {0} le {1} (modèle de réanalyse, pas une mesure).',
   'By the strongest gust: low from gale force (17.2 m/s), moderate from storm force (24.5 m/s), high from hurricane force (32.7 m/s).',
   'Selon la rafale la plus forte : faible dès le coup de vent (17,2 m/s), modéré dès la tempête (24,5 m/s), élevé dès l\'ouragan (32,7 m/s).'),
 'drought': ('Dry spells', 'Sécheresse',
   '{0} months of the year have under 30 mm (1.2 in) of rain on average; {1} a year in all.',
   '{0} mois de l\'année reçoivent en moyenne moins de 30 mm (1,2 in) de pluie ; {1} par an au total.',
   'By the months with under 30 mm of rain: low from 3, moderate from 5, high from 8.',
   'Selon les mois à moins de 30 mm de pluie : faible dès 3, modéré dès 5, élevé dès 8.'),
 'lowland': ('Low-lying site', 'Site de basse altitude',
   'The site is {0} above sea level. A low site can flood from rivers or the sea; the height alone does not show a risk, so check a flood map.',
   'Le site est à {0} au-dessus du niveau de la mer. Un site bas peut être inondé par un cours d\'eau ou par la mer ; l\'altitude seule ne montre pas un risque, consultez une carte des inondations.',
   'By the height above sea level: low up to 10 m, moderate up to 5 m; never higher, because height alone is not a flood risk.',
   'Selon l\'altitude : faible jusqu\'à 10 m, modéré jusqu\'à 5 m ; jamais plus, car l\'altitude seule n\'est pas un risque d\'inondation.'),
}
for k, (te, tf, xe, xf, re_, rf) in H.items():
    add('env.hazard.%s.title' % k, te, tf)
    add('env.hazard.%s.text' % k, xe, xf)
    add('env.hazard.%s.rule' % k, re_, rf)
add('env.hazard.seismic.none', 'No earthquake of magnitude {1} or more is recorded within {2} km in the last {3} years.', 'Aucun séisme de magnitude {1} ou plus n\'est enregistré à moins de {2} km ces {3} dernières années.')
add('env.hazard.na', 'Not assessed: the data it needs was not loaded.', 'Non évalué : les données nécessaires n\'ont pas été chargées.')
add('env.hazard.truncated', 'The catalogue answer reached its limit of 20 000 events, so the count is a minimum.', 'La réponse du catalogue a atteint sa limite de 20 000 événements ; le nombre est donc un minimum.')
add('env.hazard.method', 'How the levels are decided (Terrain Builder\'s own rules of thumb, not an official scale):', 'Comment les niveaux sont décidés (règles pratiques de Terrain Builder, pas une échelle officielle) :')
add('env.hazard.disclaimer', 'These levels describe what happened in the records that were read. They are not hazard maps, design values or advice: for foundations, flood, fire, snow or wind loads use the official maps and the rules of your country.', 'Ces niveaux décrivent ce qui s\'est passé dans les relevés lus. Ce ne sont ni des cartes d\'aléas, ni des valeurs de dimensionnement, ni un conseil : pour les fondations, les inondations, le feu, la neige ou le vent, utilisez les cartes officielles et la réglementation de votre pays.')
# soil classes
for k, (e, f) in {'sand': ('sand', 'sable'), 'loamy-sand': ('loamy sand', 'sable limoneux'), 'sandy-loam': ('sandy loam', 'limon sableux'), 'loam': ('loam', 'limon'), 'silt-loam': ('silt loam', 'limon fin'), 'silt': ('silt', 'limon très fin'), 'sandy-clay-loam': ('sandy clay loam', 'limon argilo-sableux'), 'clay-loam': ('clay loam', 'limon argileux'), 'silty-clay-loam': ('silty clay loam', 'limon argileux fin'), 'sandy-clay': ('sandy clay', 'argile sableuse'), 'silty-clay': ('silty clay', 'argile limoneuse'), 'clay': ('clay', 'argile')}.items():
    add('env.soil.texture.' + k, e, f)
for k, (e, f) in {'ultra-acid': ('ultra acid', 'ultra acide'), 'extremely-acid': ('extremely acid', 'extrêmement acide'), 'very-strongly-acid': ('very strongly acid', 'très fortement acide'), 'strongly-acid': ('strongly acid', 'fortement acide'), 'moderately-acid': ('moderately acid', 'modérément acide'), 'slightly-acid': ('slightly acid', 'légèrement acide'), 'neutral': ('neutral', 'neutre'), 'slightly-alkaline': ('slightly alkaline', 'légèrement alcalin'), 'moderately-alkaline': ('moderately alkaline', 'modérément alcalin'), 'strongly-alkaline': ('strongly alkaline', 'fortement alcalin'), 'very-strongly-alkaline': ('very strongly alkaline', 'très fortement alcalin')}.items():
    add('env.soil.ph.' + k, e, f)
for k, (e, f) in {'very-low': ('very low', 'très faible'), 'low': ('low', 'faible'), 'moderate': ('moderate', 'moyen'), 'high': ('high', 'élevé'), 'very-high': ('very high', 'très élevé')}.items():
    add('env.soil.carbon.' + k, e, f)
for k, (e, f) in {'excessive': ('fast (water drains very quickly)', 'rapide (l\'eau s\'écoule très vite)'), 'good': ('good', 'bon'), 'moderate': ('moderate', 'moyen'), 'poor': ('slow (water stays)', 'lent (l\'eau stagne)')}.items():
    add('env.soil.drain.' + k, e, f)
add('env.soil.empty', 'The soil map has no value at this point (water, ice or built-up land has no soil in the map).', 'La carte des sols n\'a aucune valeur en ce point (l\'eau, la glace ou les zones bâties n\'ont pas de sol dans la carte).')
add('env.soil.inconsistent', 'Sand, silt and clay do not add up to about 100 %: the texture class was worked out after scaling them.', 'Le sable, le limon et l\'argile ne font pas environ 100 % : la classe de texture a été calculée après mise à l\'échelle.')
add('env.soil.note', 'Values are averages of the top 30 cm from a modelled map with 250 m cells. It is not a soil survey of your plot and must not be used for foundation or geotechnical design.', 'Les valeurs sont des moyennes des 30 premiers cm d\'une carte modélisée à mailles de 250 m. Ce n\'est pas un relevé de votre parcelle et cela ne doit pas servir à dimensionner des fondations ni à la géotechnique.')
# weather codes
W = {0:('clear sky','ciel dégagé'),1:('mainly clear','plutôt dégagé'),2:('partly cloudy','partiellement nuageux'),3:('overcast','couvert'),45:('fog','brouillard'),48:('rime fog','brouillard givrant'),51:('light drizzle','bruine légère'),53:('moderate drizzle','bruine modérée'),55:('dense drizzle','bruine dense'),56:('light freezing drizzle','bruine verglaçante légère'),57:('dense freezing drizzle','bruine verglaçante dense'),61:('light rain','pluie légère'),63:('moderate rain','pluie modérée'),65:('heavy rain','forte pluie'),66:('light freezing rain','pluie verglaçante légère'),67:('heavy freezing rain','forte pluie verglaçante'),71:('light snow','neige légère'),73:('moderate snow','neige modérée'),75:('heavy snow','forte neige'),77:('snow grains','grains de neige'),80:('light rain showers','averses légères'),81:('moderate rain showers','averses modérées'),82:('violent rain showers','averses violentes'),85:('light snow showers','averses de neige légères'),86:('heavy snow showers','fortes averses de neige'),95:('thunderstorm','orage'),96:('thunderstorm with light hail','orage avec petite grêle'),99:('thunderstorm with heavy hail','orage avec forte grêle')}
for k, (e, f) in W.items():
    add('env.wmo.%d' % k, e, f)
add('env.wmo.other', 'weather code {0}', 'code météo {0}')
add('env.topic.elevation', 'Elevation', 'Altitude')
add('env.topic.weather', 'Weather', 'Météo')
add('env.topic.climate', 'Climate', 'Climat')
add('env.topic.soil', 'Soil', 'Sol')
add('env.topic.hazards', 'Hazards (earthquakes)', 'Aléas (séismes)')
add('env.topic.place search', 'Place search', 'Recherche de lieu')
add('env.status.loaded', 'loaded now ({0} UTC)', 'chargé à l\'instant ({0} UTC)')
add('env.status.saved', 'saved copy of {0}', 'copie enregistrée du {0}')
add('env.status.stale', 'old saved copy of {0}', 'ancienne copie enregistrée du {0}')
add('env.status.unavailable', 'not available', 'non disponible')
add('env.status.computed', 'taken from the document or worked out here', 'pris dans le document ou calculé ici')
add('env.status.notasked', 'not asked for', 'non demandé')
add('env.net.report.none', 'Nothing was sent over the network for this report: it was made from saved copies and from calculation on this computer.', 'Rien n\'a été envoyé sur le réseau pour ce rapport : il a été fait à partir de copies enregistrées et de calculs sur cet ordinateur.')
add('env.net.report.sent', '{0} request(s) went over the network. Each carried only the address below: the coordinates of the site rounded to {1} decimal(s) (about {2} km), and nothing about you, your file or your model.', '{0} requête(s) ont été envoyées sur le réseau. Chacune ne portait que l\'adresse ci-dessous : les coordonnées du site arrondies à {1} décimale(s) (environ {2} km), et rien sur vous, votre fichier ou votre modèle.')
add('env.net.report.failed', 'failed', 'échec')
add('env.net.report.copies', 'Answered from saved copies: {0}. Refused before sending (no consent, offline mode or an address that is not allowed): {1}.', 'Réponses venant de copies enregistrées : {0}. Refusées avant envoi (pas de consentement, mode hors ligne ou adresse non autorisée) : {1}.')
add('env.limit.1', 'Weather, climate and elevation values describe a grid cell of the service (about 9 to 25 km for the history, 90 m for the elevation), not measurements at your site; hills, valleys, coasts and cities can differ a lot.', 'Les valeurs de météo, de climat et d\'altitude décrivent une maille du service (environ 9 à 25 km pour l\'historique, 90 m pour l\'altitude), pas des mesures sur votre site ; collines, vallées, côtes et villes peuvent différer beaucoup.')
add('env.limit.2', 'Climate figures are made from a limited number of years (see "Years used"); a short record gives rough hardiness zones and misses rare extremes.', 'Les chiffres du climat viennent d\'un nombre limité d\'années (voir « Années utilisées ») ; une courte période donne des zones de rusticité grossières et manque les extrêmes rares.')
add('env.limit.3', 'Soil values come from a modelled 250 m map and are not a survey of your plot.', 'Les valeurs du sol viennent d\'une carte modélisée à 250 m et ne sont pas un relevé de votre parcelle.')
add('env.limit.4', 'Hazard levels are Terrain Builder\'s rules of thumb on past records; only earthquakes, heat, cold, rain, wind, dry spells and a low site height are looked at. Floods, landslides, wildfire, tsunami, volcanoes and snow loads are not assessed.', 'Les niveaux d\'aléa sont les règles pratiques de Terrain Builder appliquées à des relevés passés ; seuls les séismes, la chaleur, le froid, la pluie, le vent, la sécheresse et la faible altitude sont examinés. Inondations, glissements de terrain, incendies de forêt, tsunamis, volcans et charges de neige ne sont pas évalués.')
add('env.limit.5', 'Time zones come from a bundled database (or the weather service) and can be wrong near a border; daylight saving rules may change after this version.', 'Les fuseaux horaires viennent d\'une base intégrée (ou du service météo) et peuvent être faux près d\'une frontière ; les règles de l\'heure d\'été peuvent changer après cette version.')
add('env.limit.6', 'Free online services may refuse, slow down or change their answers; every answer is saved on this computer with its date so that you can see what a report was made from.', 'Les services en ligne gratuits peuvent refuser, ralentir ou changer leurs réponses ; chaque réponse est enregistrée sur cet ordinateur avec sa date pour que vous voyiez de quoi un rapport a été fait.')
# consent statement
add('env.net.intro', 'If you allow it, Terrain Builder contacts these services over HTTPS to make the site report:', 'Si vous l\'autorisez, Terrain Builder contacte ces services en HTTPS pour établir le rapport de site :')
add('env.net.sends', 'It sends:', 'Il envoie :')
add('env.net.sends.coords', 'the latitude and longitude of the site, rounded to {0} decimal(s) (about {1} km).', 'la latitude et la longitude du site, arrondies à {0} décimale(s) (environ {1} km).')
add('env.net.sends.coordselev', 'the latitude and longitude of the site, rounded to {0} decimal(s) (about {1} km), and the elevation when you gave one.', 'la latitude et la longitude du site, arrondies à {0} décimale(s) (environ {1} km), et l\'altitude si vous en avez donné une.')
add('env.net.sends.text', 'the place name you typed (no coordinates).', 'le nom de lieu que vous avez saisi (sans coordonnées).')
add('env.net.licence', 'Licence of the data: {0}.', 'Licence des données : {0}.')
add('env.net.terms', 'Terms: {0}', 'Conditions : {0}')
add('env.net.none', 'Nothing you have chosen needs the internet.', 'Rien de ce que vous avez choisi n\'a besoin d\'Internet.')
add('env.net.nothing', 'Nothing else is sent: no file name, no model, no account name, no list of your files. The client name is a generic one.', 'Rien d\'autre n\'est envoyé : ni nom de fichier, ni modèle, ni nom de compte, ni liste de vos fichiers. Le nom du client est générique.')
add('env.net.cache', 'Every answer is saved in {0} with its date, so that the same question is not asked again and the report also works offline. You can delete the saved copies at any time (TerrainEnvCache).', 'Chaque réponse est enregistrée dans {0} avec sa date, pour ne pas poser deux fois la même question et pour que le rapport fonctionne aussi hors ligne. Vous pouvez supprimer les copies enregistrées à tout moment (TerrainEnvCache).')
add('env.net.revoke', 'You can withdraw your permission at any time; nothing is ever sent while it is off or while offline mode is on.', 'Vous pouvez retirer votre autorisation à tout moment ; rien n\'est jamais envoyé tant qu\'elle est retirée ou que le mode hors ligne est actif.')
add('env.note.made', 'Site data of {0}', 'Données du site du {0}')

add('env.step.elevation', 'Looking up the elevation', 'Recherche de l\'altitude')
add('env.step.weather', 'Loading the weather', 'Chargement de la météo')
add('env.step.climate', 'Working out the climate from past years', 'Calcul du climat à partir des années passées')
add('env.step.soil', 'Loading the soil', 'Chargement du sol')
add('env.step.hazards', 'Loading earthquakes and working out hazards', 'Chargement des séismes et calcul des aléas')
add('env.step.done', 'The site report is ready', 'Le rapport de site est prêt')
