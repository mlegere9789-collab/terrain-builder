#!/usr/bin/env python3
"""Writes the settings catalogue of the plants module and merges its strings into the two string resources of Terra.Core.

Run from the repository root:  python3 scripts/gen_plants_strings.py
It is idempotent: keys with the same names are replaced, nothing else is touched. Every text has an English and a French version
(a test checks the parity). The message texts are read from src/Terra.Plants/Terra.Plants/PlantsMessages.cs so there is a single source.
"""
import json, os, re, sys

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EN = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.en.json')
FR = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.fr.json')
CAT = os.path.join(root, 'src', 'Terra.Plants', 'Terra.Plants.SettingsCatalog.json')
MSG = os.path.join(root, 'src', 'Terra.Plants', 'Terra.Plants', 'PlantsMessages.cs')

en, fr = {}, {}


def both(key, e, f):
    en[key] = e
    fr[key] = f


# ---------------------------------------------------------------- messages (from the C# templates)
def parse_messages():
    src = open(MSG, encoding='utf-8').read()
    out = []
    for m in re.finditer(r'T\("([EWI]\d{4})", Severity\.\w+, ((?:"(?:[^"\\]|\\.)*"(?:, )?){4})\)', src):
        parts = re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(2))
        parts = [json.loads('"' + p + '"') for p in parts]
        out.append((m.group(1), parts))
    return out


for code, (te, fe, tf, ff) in parse_messages():
    en['msg.%s.en' % code] = te
    fr['msg.%s.en' % code] = te
    en['msg.%s.fixen' % code] = fe
    fr['msg.%s.fixen' % code] = fe
    en['msg.%s.text' % code] = te
    fr['msg.%s.text' % code] = tf
    en['msg.%s.fix' % code] = fe
    fr['msg.%s.fix' % code] = ff

# ---------------------------------------------------------------- vocabulary
FORMS = {
    'tree': ('tree', 'arbre'), 'conifer': ('conifer', 'conifère'), 'palm': ('palm or cycad', 'palmier ou cycas'), 'shrub': ('shrub', 'arbuste'),
    'climber': ('climber', 'plante grimpante'), 'perennial': ('perennial', 'vivace'), 'annual': ('annual', 'annuelle'), 'biennial': ('biennial', 'bisannuelle'),
    'bulb': ('bulb', 'bulbe'), 'grass': ('grass or sedge', 'graminée ou laîche'), 'fern': ('fern', 'fougère'), 'succulent': ('succulent', 'plante grasse'),
    'groundcover': ('groundcover', 'couvre-sol'), 'bamboo': ('bamboo', 'bambou'), 'aquatic': ('water or bog plant', "plante d'eau ou de marais"),
}
for k, (e, f) in FORMS.items():
    both('plants.form.' + k, e, f)
    both('plants.choice.Plants.Filter.' + k, e, f)
both('plants.choice.Plants.Filter.any', 'Any kind of plant', 'Toutes sortes de plantes')

KOPPEN = {
    'Af': ('tropical rainforest', 'forêt tropicale humide'), 'Am': ('tropical monsoon', 'mousson tropicale'), 'Aw': ('tropical savanna', 'savane tropicale'),
    'BWh': ('hot desert', 'désert chaud'), 'BWk': ('cold desert', 'désert froid'), 'BSh': ('hot steppe', 'steppe chaude'), 'BSk': ('cold steppe', 'steppe froide'),
    'Csa': ('hot-summer Mediterranean', 'méditerranéen à été chaud'), 'Csb': ('warm-summer Mediterranean', 'méditerranéen à été tempéré'), 'Csc': ('cool-summer Mediterranean', 'méditerranéen à été frais'),
    'Cwa': ('humid subtropical, dry winter', 'subtropical humide, hiver sec'), 'Cwb': ('subtropical highland, dry winter', "d'altitude subtropical, hiver sec"), 'Cwc': ('cold subtropical highland, dry winter', "d'altitude frais, hiver sec"),
    'Cfa': ('humid subtropical', 'subtropical humide'), 'Cfb': ('temperate oceanic', 'océanique tempéré'), 'Cfc': ('subpolar oceanic', 'océanique subpolaire'),
    'Dsa': ('hot-summer continental, dry summer', 'continental à été chaud et sec'), 'Dsb': ('warm-summer continental, dry summer', 'continental à été tempéré et sec'), 'Dsc': ('subarctic, dry summer', 'subarctique à été sec'), 'Dsd': ('very cold subarctic, dry summer', 'subarctique très froid à été sec'),
    'Dwa': ('hot-summer continental, dry winter', 'continental à été chaud, hiver sec'), 'Dwb': ('warm-summer continental, dry winter', 'continental à été tempéré, hiver sec'), 'Dwc': ('subarctic, dry winter', 'subarctique à hiver sec'), 'Dwd': ('very cold subarctic, dry winter', 'subarctique très froid à hiver sec'),
    'Dfa': ('hot-summer humid continental', 'continental humide à été chaud'), 'Dfb': ('warm-summer humid continental', 'continental humide à été tempéré'), 'Dfc': ('subarctic', 'subarctique'), 'Dfd': ('very cold subarctic', 'subarctique très froid'),
    'ET': ('tundra', 'toundra'), 'EF': ('ice cap', 'calotte glaciaire'),
}
both('plants.choice.Site.Climate.auto', 'Work it out from the position of the model', 'Déduire de la position du modèle')
for k, (e, f) in KOPPEN.items():
    both('plants.choice.Site.Climate.' + k, k + ' - ' + e, k + ' - ' + f)
both('plants.choice.Site.Region.auto', 'Work it out from the position of the model', 'Déduire de la position du modèle')
for k, e, f in (('shade', 'Shade (under 3 hours of sun)', 'Ombre (moins de 3 heures de soleil)'), ('part', 'Part shade (3 to 6 hours)', 'Mi-ombre (3 à 6 heures)'), ('full', 'Full sun (over 6 hours)', 'Plein soleil (plus de 6 heures)')):
    both('plants.choice.Site.Light.' + k, e, f)
for k, e, f in (('dry', 'Dry, drains fast', 'Sec, draine vite'), ('moderate', 'Moist, normal garden soil', 'Frais, terre de jardin normale'), ('wet', 'Wet, often waterlogged', 'Humide, souvent détrempé')):
    both('plants.choice.Site.Moisture.' + k, e, f)
for k, e, f in (('acid', 'Acid (peaty, pine or heath soil)', 'Acide (tourbeux, sol de pin ou de lande)'), ('neutral', 'Neutral (most garden soil)', 'Neutre (la plupart des sols de jardin)'), ('alkaline', 'Alkaline (chalky or limestone)', 'Calcaire (crayeux)')):
    both('plants.choice.Site.Soil.' + k, e, f)
for k, e, f in (('drifts', 'Natural drifts, tall at the back', 'Masses naturelles, grands au fond'), ('rows', 'Straight rows, short in front', 'Rangs droits, petits devant'), ('grid', 'Formal staggered grid', 'Quinconce formel'), ('scatter', 'Natural scatter, mixed', 'Semis naturel, mélangé')):
    both('plants.choice.Layout.Style.' + k, e, f)
for k, e, f in (('front', 'Seen from one side (tall at the back)', "Vu d'un côté (grands au fond)"), ('island', 'Seen from all sides (tall in the middle)', 'Vu de tous les côtés (grands au centre)')):
    both('plants.choice.Layout.View.' + k, e, f)
for k, e, f in (('seed', 'Seeds or bare roots (smallest)', 'Graines ou racines nues (plus petit)'), ('plug', 'Small plugs', 'Petits godets'), ('pot', 'Pot plants (garden centre size)', 'Plantes en pot (taille jardinerie)'), ('large', 'Large established plants', 'Grandes plantes établies')):
    both('plants.choice.Layout.Stock.' + k, e, f)
for k, e, f in (('high', 'High detail', 'Détail élevé'), ('medium', 'Medium detail', 'Détail moyen'), ('low', 'Low detail', 'Détail bas'), ('proxy', 'Simple shapes (fast)', 'Formes simples (rapide)')):
    both('plants.choice.Layout.Detail.' + k, e, f)
for k, e, f in (('none', 'Do not save', 'Ne pas enregistrer'), ('csv', 'Spreadsheet file (CSV)', 'Fichier tableur (CSV)'), ('ics', 'Calendar file (ICS)', 'Fichier calendrier (ICS)'), ('both', 'Both files', 'Les deux fichiers')):
    both('plants.choice.Calendar.Save.' + k, e, f)

both('plants.light.shade', 'shade', 'ombre')
both('plants.light.part', 'part shade', 'mi-ombre')
both('plants.light.full', 'full sun', 'plein soleil')
both('plants.water.dry', 'dry', 'sec')
both('plants.water.moderate', 'moist', 'frais')
both('plants.water.wet', 'wet', 'humide')
for k, e, f in (('excellent', 'Excellent', 'Excellent'), ('good', 'Good', 'Bon'), ('marginal', 'Marginal', 'Limite'), ('unsuitable', 'Not suitable', 'Inadapté')):
    both('plants.class.' + k, e, f)
for k, e, f in (('high', 'high', 'élevée'), ('medium', 'medium', 'moyenne'), ('low', 'low', 'faible')):
    both('plants.confidence.' + k, e, f)
for k, e, f in (('unknown', 'origin unknown for this region', 'origine inconnue pour cette région'), ('native', 'native to the region', 'indigène de la région'), ('introduced', 'introduced (not native)', 'introduite (non indigène)'), ('invasive', 'reported invasive', 'signalée envahissante')):
    both('plants.status.' + k, e, f)
months_en = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']
months_fr = ['janvier', 'février', 'mars', 'avril', 'mai', 'juin', 'juillet', 'août', 'septembre', 'octobre', 'novembre', 'décembre']
for i in range(12):
    both('plants.month.%d' % (i + 1), months_en[i], months_fr[i])
for k, e, f in (('sowindoors', 'Sow indoors', 'Semer à l\'abri'), ('sowoutdoors', 'Sow outdoors', 'Semer en place'), ('transplant', 'Transplant', 'Repiquer'), ('plant', 'Plant', 'Planter'),
                ('prune', 'Prune or cut back', 'Tailler ou couper'), ('feed', 'Feed', 'Fertiliser'), ('mulch', 'Mulch', 'Pailler'), ('water', 'Water', 'Arroser'), ('harvest', 'Harvest', 'Récolter'),
                ('divide', 'Divide', 'Diviser'), ('deadhead', 'Remove faded flowers', 'Supprimer les fleurs fanées'), ('protect', 'Protect from frost', 'Protéger du gel'), ('advice', 'Advice', 'Conseil')):
    both('plants.task.' + k, e, f)
for k, e, f in (('pest-confusion', 'the smell confuses pests', "l'odeur déroute les ravageurs"), ('pollinator', 'attracts pollinators', 'attire les pollinisateurs'), ('nitrogen', 'adds nitrogen to the soil', "enrichit le sol en azote"),
                ('shade', 'gives useful shade', "donne de l'ombre utile"), ('trap-crop', 'draws pests away', 'détourne les ravageurs'), ('groundcover', 'covers the soil', 'couvre le sol'), ('deters-pests', 'is said to deter pests', 'passe pour repousser les ravageurs'),
                ('allelopathy', 'releases chemicals that harm neighbours', 'libère des substances qui nuisent aux voisines'), ('competition', 'they compete for the same resources', 'elles se disputent les mêmes ressources'), ('disease-risk', 'they share diseases', 'elles partagent des maladies'),
                ('support', 'one supports the other', "l'une soutient l'autre"), ('deep-roots', 'deep roots bring up nutrients', 'les racines profondes remontent les nutriments')):
    both('plants.why.' + k, e, f)

# fit notes
both('plants.fit.cold1', 'The site is in hardiness zone {0}; this plant needs zone {1}. It needs winter protection.', "Le site est en zone de rusticité {0} ; cette plante demande la zone {1}. Elle a besoin d'une protection hivernale.")
both('plants.fit.cold2', 'The site is in hardiness zone {0}; this plant needs zone {1}, too warm for it to survive the winter.', "Le site est en zone de rusticité {0} ; cette plante demande la zone {1} : elle ne passerait pas l'hiver.")
both('plants.fit.hot', 'The site is in zone {0}, warmer than the zone {1} this plant is grown in.', 'Le site est en zone {0}, plus chaud que la zone {1} où cette plante est cultivée.')
both('plants.fit.koppen.near', 'The climate class {0} is not listed, but a similar one is.', "La classe climatique {0} n'est pas listée, mais une classe voisine l'est.")
both('plants.fit.koppen.far', 'The climate class {0} is far from where this plant is grown.', "La classe climatique {0} est éloignée de celles où cette plante est cultivée.")
both('plants.fit.light', 'The site has {0}; the plant likes {1}.', 'Le site a : {0} ; la plante aime : {1}.')
both('plants.fit.moisture', 'The soil is {0}; the plant likes it {1}.', 'Le sol est {0} ; la plante le préfère {1}.')
both('plants.fit.rain', 'Rain is {0} mm a year; the plant wants about {1} mm, so it needs watering.', 'La pluie est de {0} mm par an ; la plante en veut environ {1} mm, donc elle demande de l\'arrosage.')
both('plants.fit.acid', 'This plant wants acid soil.', 'Cette plante veut un sol acide.')
both('plants.fit.salt.ok', 'It tolerates salt spray.', 'Elle supporte les embruns salés.')
both('plants.fit.salt.bad', 'It does not tolerate salt.', 'Elle ne supporte pas le sel.')
both('plants.fit.tall', 'It grows to about {0} m; the limit is {1} m.', 'Elle atteint environ {0} m ; la limite est de {1} m.')
both('plants.fit.native', 'Native to {0}.', 'Indigène : {0}.')
both('plants.fit.invasive', 'Reported invasive in {0}.', 'Signalée envahissante : {0}.')
both('plants.fit.notnative', 'Not native, and only native plants were asked for.', "Non indigène, alors que seules les plantes indigènes ont été demandées.")
both('plants.fit.toxic', 'Toxic, and non-toxic plants were asked for.', 'Toxique, alors que des plantes non toxiques ont été demandées.')

# schedule notes
S = {
    'noseason': ('There is no frost-free season here: nothing can be grown outdoors.', "Il n'y a pas de saison sans gel ici : rien ne peut être cultivé en plein air."),
    'short': ('The frost-free season is about {0} days and this plant needs about {1}: start it indoors and plant out early.', "La saison sans gel dure environ {0} jours et cette plante en demande environ {1} : démarrez-la à l'abri et plantez tôt."),
    'indoors': ('Start in pots in a warm sheltered place.', 'Semez en godets dans un endroit chaud et abrité.'),
    'transplant.short': ('Plant out as soon as the frost has passed.', 'Plantez dès que le gel est passé.'),
    'transplant': ('Plant out the young plants.', 'Mettez les jeunes plants en place.'),
    'direct': ('Sow where the plant will grow.', 'Semez à la place définitive.'),
    'autumn': ('A second sowing for a late harvest.', 'Un second semis pour une récolte tardive.'),
    'nursery': ('Start in pots, then plant out.', 'Semez en godets, puis plantez.'),
    'nomonth': ('No month here is both warm enough and wet enough; plan watering or choose another plant.', "Aucun mois n'est à la fois assez chaud et assez humide ; prévoyez l'arrosage ou choisissez une autre plante."),
    'bulb.autumn': ('Plant the bulbs in autumn so they root before winter.', "Plantez les bulbes à l'automne pour qu'ils s'enracinent avant l'hiver."),
    'bulb.spring': ('Plant the bulbs after the last frost.', 'Plantez les bulbes après les dernières gelées.'),
    'rains': ('Plant at the start of the rains.', 'Plantez au début des pluies.'),
    'cool': ('Plant in the cooler months.', 'Plantez pendant les mois plus frais.'),
    'spring': ('Plant after the last frost.', 'Plantez après les dernières gelées.'),
    'autumn.plant': ('Plant while the soil is still warm; spring is also fine.', 'Plantez tant que le sol est encore chaud ; le printemps convient aussi.'),
    'feed.grow': ('Feed once the plants are growing.', 'Fertilisez quand les plantes sont en croissance.'),
    'feed.spring': ('Feed at the start of the growing season.', 'Fertilisez au début de la saison de croissance.'),
    'feed.rains': ('Feed at the start of the rains.', 'Fertilisez au début des pluies.'),
    'mulch.spring': ('Spread mulch once the soil has warmed.', 'Étalez un paillage quand le sol est réchauffé.'),
    'mulch.dry': ('Spread mulch before the dry season.', 'Étalez un paillage avant la saison sèche.'),
    'divide': ('Divide the clump every {0} years or so.', 'Divisez la touffe tous les {0} ans environ.'),
    'deadhead': ('Remove faded flowers to keep it blooming.', 'Supprimez les fleurs fanées pour prolonger la floraison.'),
    'protect': ('Protect the plant from frost: mulch, fleece or move it under cover.', 'Protégez la plante du gel : paillage, voile ou abri.'),
    'protect.marginal': ('Winters here are colder than this plant likes: protect it well from frost.', "Les hivers sont plus froids ici que ce que la plante aime : protégez-la bien du gel."),
    'harvest.days': ('Ready {0} to {1} days after sowing or planting out.', 'Prête {0} à {1} jours après le semis ou la plantation.'),
    'harvest.yearround': ('Can be picked all year.', "Peut être cueillie toute l'année."),
    'harvest.autumn': ('Harvest in local autumn.', "Récoltez à l'automne local."),
    'harvest.season': ('Pick through the growing season.', 'Cueillez pendant la saison de croissance.'),
    'harvest.spring': ('Harvest in local spring.', 'Récoltez au printemps local.'),
    'water': ('About {0} litres per square metre this month beyond the rain.', "Environ {0} litres par mètre carré ce mois-ci en plus de la pluie."),
    'water.establish': ('Water only while the plant is getting established: about {0} litres per square metre this month.', "N'arrosez que pendant la reprise : environ {0} litres par mètre carré ce mois-ci."),
    'prune.rose': ('Prune roses when the buds start to swell.', 'Taillez les rosiers quand les bourgeons gonflent.'),
    'prune.hedge': ('Trim the hedge after the first flush of growth.', 'Taillez la haie après la première poussée de croissance.'),
    'prune.fronds': ('Remove dead fronds in the warm season.', 'Retirez les palmes mortes pendant la saison chaude.'),
    'prune.culms': ('Thin old canes at the end of the cold season.', 'Éclaircissez les vieilles cannes à la fin de la saison froide.'),
    'prune.tree': ('Prune lightly in the cool season; remove dead wood only.', 'Taillez légèrement en saison fraîche ; ne retirez que le bois mort.'),
    'prune.dormant': ('Prune while the tree is bare.', "Taillez quand l'arbre est dénudé."),
    'prune.afterbloom': ('Prune just after flowering.', 'Taillez juste après la floraison.'),
    'prune.late': ('Prune in late winter, before growth restarts.', 'Taillez en fin d\'hiver, avant la reprise de la croissance.'),
    'cutback.spring': ('Cut the dry stems back before the new growth.', 'Coupez les tiges sèches avant la nouvelle pousse.'),
    'cutback.autumn': ('Cut the stems back after the first frosts.', 'Coupez les tiges après les premières gelées.'),
}
for k, (e, f) in S.items():
    both('plants.sched.' + k, e, f)
for k, e, f in (('species', 'Plant', 'Plante'), ('latin', 'Latin name', 'Nom latin'), ('task', 'Task', 'Tâche'), ('from', 'From', 'Du'), ('to', 'To', 'Au'), ('amount', 'Water (l/m2)', 'Eau (l/m2)'), ('note', 'Note', 'Note')):
    both('plants.csv.' + k, e, f)

# ---------------------------------------------------------------- dialog and commands
D = {
    'title.garden': ('Garden planner', 'Planificateur de jardin'),
    'title.calendar': ('Garden calendar', 'Calendrier du jardin'),
    'page.site': ('1. The site', '1. Le site'),
    'page.plants': ('2. The plants', '2. Les plantes'),
    'page.layout': ('3. The layout', '3. La disposition'),
    'page.calendar': ('4. The calendar', '4. Le calendrier'),
    'intro.site': ('Tell the program about the place: its climate, light, soil and what you want from the garden. Everything is worked out from the position of the model; change what you know better.', "Décrivez le lieu : son climat, sa lumière, son sol et ce que vous attendez du jardin. Tout est déduit de la position du modèle ; modifiez ce que vous connaissez mieux."),
    'intro.plants': ('Choose the plants for the bed. Search by name in English, French or Latin, or press Suggest to let the program choose plants that suit the site.', "Choisissez les plantes du massif. Cherchez par nom en anglais, en français ou en latin, ou appuyez sur Suggérer pour que le programme choisisse des plantes adaptées au site."),
    'intro.layout': ('Decide how the plants are arranged and how big they look. You will then draw the bed outline in the model.', "Décidez de la disposition des plantes et de leur taille apparente. Vous dessinerez ensuite le contour du massif dans le modèle."),
    'intro.calendar': ('This is the planting and care calendar for the chosen plants at this site. You can save it as a spreadsheet or a calendar file.', 'Voici le calendrier de plantation et d\'entretien des plantes choisies pour ce site. Vous pouvez l\'enregistrer en fichier tableur ou calendrier.'),
    'intro.calendar.only': ('The calendar of the plants in the selected gardens. Choose what to save.', 'Le calendrier des plantes des jardins sélectionnés. Choisissez ce qu\'il faut enregistrer.'),
    'button.back': ('Back', 'Retour'),
    'button.exit': ('Exit', 'Quitter'),
    'button.next': ('Next', 'Suivant'),
    'button.place': ('Draw the bed', 'Dessiner le massif'),
    'button.save': ('Save the calendar', 'Enregistrer le calendrier'),
    'button.reset': ('Reset this page', 'Réinitialiser cette page'),
    'button.suggest': ('Suggest plants', 'Suggérer des plantes'),
    'button.add': ('Add', 'Ajouter'),
    'button.remove': ('Remove', 'Retirer'),
    'button.clear': ('Clear the list', 'Vider la liste'),
    'more': ('More settings', 'Plus de réglages'),
    'search': ('Search settings (for example "frost", "density")', 'Chercher un réglage (par exemple « gel », « densité »)'),
    'search.none': ('No setting matches.', 'Aucun réglage ne correspond.'),
    'lat.unknown': ('The model has no position on Earth yet. Enter the latitude of the site (south is negative).', "Le modèle n'a pas encore de position sur Terre. Saisissez la latitude du site (le sud est négatif)."),
    'lat.label': ('Latitude of the site (degrees)', 'Latitude du site (degrés)'),
    'lat.known': ('Latitude of the site: {0} degrees', 'Latitude du site : {0} degrés'),
    'site.summary': ('Climate class {0}, hardiness zone {1}, region {2}, {3} mm of rain a year, coldest winters about {4} C.', "Classe climatique {0}, zone de rusticité {1}, région {2}, {3} mm de pluie par an, hivers les plus froids vers {4} C."),
    'site.guess': ('These values were estimated from the position of the model. Change them above if you know the real climate (a sheltered courtyard or a high valley can differ by a zone or more).', "Ces valeurs sont estimées d'après la position du modèle. Modifiez-les ci-dessus si vous connaissez le climat réel (une cour abritée ou une haute vallée peut différer d'une zone ou plus)."),
    'site.frost': ('Last spring frost about {0}, first autumn frost about {1} ({2} frost-free days).', 'Dernier gel de printemps vers le {0}, premier gel d\'automne vers le {1} ({2} jours sans gel).'),
    'site.frostfree': ('No frost is expected here in a normal year.', "Aucun gel n'est attendu ici une année normale."),
    'site.noseason': ('It is frozen all year here: nothing can grow outdoors.', "Il gèle toute l'année ici : rien ne peut pousser en plein air."),
    'pick.search': ('Search plants (name in English, French or Latin)', 'Chercher des plantes (nom en anglais, en français ou en latin)'),
    'pick.none': ('No plant matches your search.', 'Aucune plante ne correspond à votre recherche.'),
    'pick.available': ('Plants that suit the site come first', 'Les plantes adaptées au site viennent en premier'),
    'pick.chosen': ('Chosen plants (share of the bed and number)', 'Plantes choisies (part du massif et nombre)'),
    'pick.share': ('Share', 'Part'),
    'pick.count': ('Number (0 = from the area)', "Nombre (0 = d'après la surface)"),
    'pick.empty': ('No plant chosen yet.', 'Aucune plante choisie pour le moment.'),
    'pick.suggested': ('The program chose {0} plants that suit this site.', 'Le programme a choisi {0} plantes adaptées à ce site.'),
    'pick.nosuggest': ('No plant fits all your wishes; relax a setting (for example allow marginal plants or drop a goal).', "Aucune plante ne répond à tous vos souhaits ; assouplissez un réglage (par exemple acceptez les plantes limites ou retirez un objectif)."),
    'info.line': ('{0}; adult height {1} to {2} m; hardiness zones {3} to {4}; light: {5}; water: {6}', '{0} ; hauteur adulte {1} à {2} m ; zones de rusticité {3} à {4} ; lumière : {5} ; eau : {6}'),
    'info.fit': ('Suitability for this site: {0} ({1} of 100)', 'Adéquation à ce site : {0} ({1} sur 100)'),
    'info.native': ('Native to: {0}', 'Indigène de : {0}'),
    'info.invasive': ('Reported invasive in: {0}', 'Signalée envahissante dans : {0}'),
    'info.value': ('Pollinator value {0} of 3, wildlife value {1} of 3', 'Valeur pour les pollinisateurs {0} sur 3, pour la faune {1} sur 3'),
    'info.bloom': ('Blooms in: {0}', 'Fleurit en : {0}'),
    'info.confidence': ('Confidence in this row of the table: {0}. The table is authored knowledge, not a measurement; a local horticulturist should check it.', "Confiance dans cette ligne du tableau : {0}. Le tableau est un savoir rédigé, pas une mesure ; un horticulteur local devrait le vérifier."),
    'info.toxic': ('Toxic if eaten.', 'Toxique si elle est mangée.'),
    'info.companions': ('Good neighbours: {0}', 'Bons voisins : {0}'),
    'info.nofrench': ('(no French common name known; the Latin name is shown)', "(pas de nom français connu ; le nom latin est affiché)"),
    'eco.summary': ('{0} plants of {1} kinds; pollinator value {2} of 3; pollinator flowers in {3} months; {4} percent native.', '{0} plantes de {1} sortes ; valeur pollinisateurs {2} sur 3 ; fleurs pour pollinisateurs pendant {3} mois ; {4} pour cent indigènes.'),
    'layout.summary': ('About {0} plants in {1} square metres.', 'Environ {0} plantes sur {1} mètres carrés.'),
    'calendar.month': ('Month', 'Mois'),
    'calendar.tasks': ('Tasks (number of plants)', 'Tâches (nombre de plantes)'),
    'calendar.water': ('Watering need of the bed over a year: about {0} cubic metres.', "Besoin en eau du massif sur une année : environ {0} mètres cubes."),
    'calendar.tasks.total': ('{0} tasks for {1} plants.', '{0} tâches pour {1} plantes.'),
    'disclaimer': ('The plant table is a curated approximation written from general botanical and horticultural knowledge. It is not authoritative: have a local horticulturist or your national plant authority check it before you rely on it.', "Le tableau des plantes est une approximation rédigée d'après des connaissances botaniques et horticoles générales. Il ne fait pas autorité : faites-le vérifier par un horticulteur local ou l'autorité nationale compétente avant de vous y fier."),
    'cmd.pickarea': ('Select the closed curve that outlines the garden bed', 'Sélectionnez la courbe fermée qui dessine le contour du massif'),
    'cmd.pickholes': ('Select a curve for an island inside the bed, or press Enter when there are none', "Sélectionnez une courbe pour un îlot dans le massif, ou appuyez sur Entrée s'il n'y en a pas"),
    'cmd.terrain': ('Select the terrain surface or mesh to plant on', 'Sélectionnez la surface ou le maillage de terrain à planter'),
    'cmd.notclosed': ('That curve is not closed or has fewer than three corners.', "Cette courbe n'est pas fermée ou a moins de trois sommets."),
    'cmd.notplanar': ('That curve is not flat enough; draw it on the ground plane.', 'Cette courbe est trop peu plane ; dessinez-la sur le plan du sol.'),
    'cmd.ground': ('Reading the terrain {0} of {1}', 'Lecture du terrain {0} sur {1}'),
    'cmd.working': ('Preparing plants {0} of {1}', 'Préparation des plantes {0} sur {1}'),
    'cmd.done': ('Planted {0} plants in the bed', 'Plantes mises en place dans le massif : {0}'),
    'cmd.undo': ('Terrain garden', 'Jardin Terrain'),
    'cmd.pickbed': ('Select garden beds or plants made with TerrainGarden, or press Enter to use every garden in the document', "Sélectionnez des massifs ou des plantes faits avec TerrainGarden, ou appuyez sur Entrée pour utiliser tous les jardins du document"),
    'cmd.nobeds': ('There is no garden made with TerrainGarden in this document.', "Il n'y a aucun jardin fait avec TerrainGarden dans ce document."),
    'cmd.wrote': ('Wrote {0}', 'Fichier écrit : {0}'),
    'cmd.savecsv': ('Save the garden calendar as a spreadsheet file', 'Enregistrer le calendrier du jardin en fichier tableur'),
    'cmd.saveics': ('Save the garden calendar as a calendar file', 'Enregistrer le calendrier du jardin en fichier calendrier'),
    'cmd.noclimate': ('The position of the model is not known, so the climate cannot be worked out. Enter a latitude in the dialog.', "La position du modèle n'est pas connue, donc le climat ne peut pas être déduit. Saisissez une latitude dans la boîte de dialogue."),
    'cmd.noplants': ('Choose at least one plant first.', "Choisissez d'abord au moins une plante."),
    'opt.back': ('Back', 'Retour'),
    'opt.exit': ('Exit', 'Quitter'),
    'units.none': ('The model has no length unit. Set the model units in Document Properties first.', "Le modèle n'a pas d'unité de longueur. Définissez d'abord les unités du modèle dans les propriétés du document."),
    'msg.noroom': ('no room for: {0}', 'pas de place pour : {0}'),
    'block.description': ('Terrain Plants shared plant shape', 'Forme de plante partagée de Terrain Plantes'),
    'layer.beds': ('Garden beds', 'Massifs'),
    'format.invariant': ('Dates in files follow the ISO form year-month-day.', 'Les dates des fichiers suivent la forme ISO année-mois-jour.'),
}
for k, (e, f) in D.items():
    both('plants.' + k, e, f)

# ---------------------------------------------------------------- settings catalogue
# path: (tier, en label, en tip, en keywords, fr label, fr tip, fr keywords)
C = [
    ('Site.Climate', 'common', 'Climate of the site', 'The Koppen climate class. Leave it on automatic to work it out from the position of the model, or pick the class that fits the place. It decides which plants suit the site and when the seasons start.', ['climate', 'koppen', 'zone', 'tropical', 'desert', 'temperate'],
     'Climat du site', "La classe climatique de Köppen. Laissez sur automatique pour la déduire de la position du modèle, ou choisissez celle qui convient au lieu. Elle décide des plantes qui conviennent et du début des saisons.", ['climat', 'koppen', 'zone', 'tropical', 'désert', 'tempéré']),
    ('Site.Region', 'common', 'Region of the world', 'The broad region used to tell native plants from introduced and invasive ones. Automatic works it out from the position; change it near a border.', ['region', 'native', 'invasive', 'continent', 'origin'],
     'Région du monde', "La grande région utilisée pour distinguer les plantes indigènes des introduites et des envahissantes. Automatique la déduit de la position ; changez-la près d'une frontière.", ['région', 'indigène', 'envahissante', 'continent', 'origine']),
    ('Site.Light', 'common', 'Light on the bed', 'How much direct sun the bed gets in the growing season. Plants that want more sun than this are marked down.', ['light', 'sun', 'shade', 'shadow'],
     'Lumière sur le massif', "La quantité de soleil direct que le massif reçoit en saison de croissance. Les plantes qui veulent plus de soleil sont déclassées.", ['lumière', 'soleil', 'ombre']),
    ('Site.Moisture', 'common', 'Soil moisture', 'How wet the soil is: dry and fast-draining, normal garden soil, or wet and often waterlogged.', ['moisture', 'wet', 'dry', 'drainage', 'soil'],
     'Humidité du sol', "Le degré d'humidité du sol : sec et filtrant, terre de jardin normale, ou humide et souvent détrempé.", ['humidité', 'humide', 'sec', 'drainage', 'sol']),
    ('Site.Soil', 'common', 'Soil reaction', 'Whether the soil is acid, neutral or chalky. Acid-loving plants such as heathers and rhododendrons are marked down on neutral or chalky soil.', ['soil', 'acid', 'ph', 'chalk', 'lime', 'alkaline'],
     'Réaction du sol', "Si le sol est acide, neutre ou calcaire. Les plantes de terre de bruyère, comme les bruyères et les rhododendrons, sont déclassées en sol neutre ou calcaire.", ['sol', 'acide', 'ph', 'calcaire', 'chaux']),
    ('Site.Irrigated', 'common', 'The bed is watered', 'Tick this when the bed is watered regularly. Plants that need more water than the rain gives are then accepted, and the calendar still lists the water they need.', ['irrigation', 'watering', 'water', 'drip', 'sprinkler'],
     'Le massif est arrosé', "Cochez si le massif est arrosé régulièrement. Les plantes qui demandent plus d'eau que la pluie n'en apporte sont alors acceptées, et le calendrier indique toujours l'eau nécessaire.", ['irrigation', 'arrosage', 'eau', 'goutte à goutte']),
    ('Site.NativeOnly', 'common', 'Native plants only', 'Keep only plants that are native to the region. Good for wildlife and for low upkeep. The region is a broad one, so check the local lists too.', ['native', 'indigenous', 'wild', 'local'],
     'Plantes indigènes seulement', "Ne garder que les plantes indigènes de la région. Bon pour la faune et pour un entretien réduit. La région est large : consultez aussi les listes locales.", ['indigène', 'sauvage', 'local']),
    ('Site.AvoidInvasive', 'common', 'Leave out invasive plants', 'Leave out plants reported as invasive in the region. Leave this on unless you have a good reason; invasive plants escape from gardens and harm wild areas.', ['invasive', 'weed', 'escape', 'pest'],
     'Écarter les plantes envahissantes', "Écarter les plantes signalées comme envahissantes dans la région. Laissez coché sauf bonne raison ; les plantes envahissantes s'échappent des jardins et nuisent aux milieux naturels.", ['envahissante', 'mauvaise herbe', 'échappée']),
    ('Site.AvoidToxic', 'common', 'Leave out toxic plants', 'Leave out plants that are toxic if eaten. Tick this when children or pets use the garden.', ['toxic', 'poison', 'children', 'pets', 'safe'],
     'Écarter les plantes toxiques', "Écarter les plantes toxiques si on les mange. Cochez si des enfants ou des animaux utilisent le jardin.", ['toxique', 'poison', 'enfants', 'animaux']),
    ('Site.Hardiness', 'advanced', 'Hardiness zone (0 = automatic)', 'The plant hardiness zone from 1 (coldest) to 13 (warmest), as used by many nurseries. 0 works it out from the climate. Enter your own if you know it; it is based on the coldest winter night of a normal year.', ['hardiness', 'zone', 'frost', 'winter', 'usda', 'cold'],
     'Zone de rusticité (0 = automatique)', "La zone de rusticité des plantes, de 1 (la plus froide) à 13 (la plus chaude), utilisée par de nombreuses pépinières. 0 la déduit du climat. Saisissez la vôtre si vous la connaissez ; elle repose sur la nuit d'hiver la plus froide d'une année normale.", ['rusticité', 'zone', 'gel', 'hiver', 'froid']),
    ('Site.Latitude', 'advanced', 'Latitude of the site', 'Latitude in degrees, south is negative. Leave empty to use the position of the model. It decides the hemisphere, so the seasons are right south of the equator.', ['latitude', 'hemisphere', 'position', 'south', 'north'],
     'Latitude du site', "Latitude en degrés, le sud est négatif. Laissez vide pour utiliser la position du modèle. Elle décide de l'hémisphère, donc les saisons sont justes au sud de l'équateur.", ['latitude', 'hémisphère', 'position', 'sud', 'nord']),
    ('Site.Longitude', 'advanced', 'Longitude of the site', 'Longitude in degrees, west is negative. Leave empty to use the position of the model. It is used to find the region of the world.', ['longitude', 'position', 'west', 'east'],
     'Longitude du site', "Longitude en degrés, l'ouest est négatif. Laissez vide pour utiliser la position du modèle. Elle sert à trouver la région du monde.", ['longitude', 'position', 'ouest', 'est']),
    ('Site.Salty', 'advanced', 'Salt spray or salty soil', 'Tick this near the sea or beside a road that is salted in winter. Plants that tolerate salt are favoured.', ['salt', 'sea', 'coast', 'spray', 'deicing'],
     'Embruns ou sol salé', "Cochez près de la mer ou le long d'une route salée en hiver. Les plantes qui supportent le sel sont favorisées.", ['sel', 'mer', 'côte', 'embruns']),
    ('Site.MaxHeight', 'advanced', 'Tallest plant allowed (m)', 'The tallest adult height you accept, in metres. 0 means no limit. Useful under windows, power lines or low walls.', ['height', 'tall', 'limit', 'maximum', 'size'],
     'Plante la plus haute admise (m)', "La plus grande hauteur adulte acceptée, en mètres. 0 signifie aucune limite. Utile sous des fenêtres, des lignes électriques ou des murets.", ['hauteur', 'grand', 'limite', 'maximum', 'taille']),
    ('Goals.Pollinators', 'common', 'Good for bees and butterflies', 'Favour plants that feed pollinating insects, and spread the flowers over the year.', ['pollinator', 'bee', 'butterfly', 'insect', 'nectar'],
     'Bon pour les abeilles et les papillons', "Favoriser les plantes qui nourrissent les insectes pollinisateurs, et étaler les fleurs sur l'année.", ['pollinisateur', 'abeille', 'papillon', 'insecte', 'nectar']),
    ('Goals.Wildlife', 'common', 'Good for wildlife', 'Favour plants that give food or shelter to birds and other animals (berries, seeds, dense cover).', ['wildlife', 'bird', 'habitat', 'berries', 'shelter'],
     'Bon pour la faune', "Favoriser les plantes qui donnent nourriture ou abri aux oiseaux et à d'autres animaux (baies, graines, couvert dense).", ['faune', 'oiseau', 'habitat', 'baies', 'abri']),
    ('Goals.Food', 'common', 'Food plants', 'Favour plants you can eat: vegetables, herbs, fruit and nuts.', ['food', 'edible', 'vegetable', 'herb', 'fruit', 'nut'],
     'Plantes alimentaires', "Favoriser les plantes comestibles : légumes, aromatiques, fruits et noix.", ['aliment', 'comestible', 'légume', 'aromatique', 'fruit', 'noix']),
    ('Goals.LowWater', 'common', 'Little watering', 'Favour plants that cope with dry spells once established.', ['drought', 'water', 'dry', 'low maintenance', 'xeriscape'],
     'Peu d\'arrosage', "Favoriser les plantes qui supportent les périodes sèches une fois installées.", ['sécheresse', 'eau', 'sec', 'entretien réduit']),
    ('Goals.Fragrance', 'advanced', 'Scented plants', 'Favour plants with a pleasant scent in flower or leaf.', ['scent', 'fragrance', 'perfume', 'smell'],
     'Plantes parfumées', "Favoriser les plantes au parfum agréable en fleur ou en feuille.", ['parfum', 'odeur', 'senteur']),
    ('Goals.Colour', 'advanced', 'Colour in flower and leaf', 'Favour plants with showy flowers or autumn colour.', ['colour', 'color', 'flowers', 'showy', 'autumn'],
     'Couleur des fleurs et des feuilles', "Favoriser les plantes aux fleurs voyantes ou aux couleurs d'automne.", ['couleur', 'fleurs', 'automne']),
    ('Goals.Screening', 'advanced', 'Screening and hedges', 'Favour evergreen, tall or hedging plants that screen a view or give privacy.', ['screen', 'hedge', 'privacy', 'evergreen', 'windbreak'],
     'Écran et haies', "Favoriser les plantes persistantes, hautes ou de haie qui cachent une vue ou donnent de l'intimité.", ['écran', 'haie', 'intimité', 'persistant', 'brise-vent']),
    ('Goals.Shade', 'advanced', 'Shade trees', 'Favour large trees that give shade in summer.', ['shade', 'tree', 'canopy', 'cool'],
     "Arbres d'ombrage", "Favoriser les grands arbres qui donnent de l'ombre en été.", ['ombre', 'arbre', 'canopée', 'frais']),
    ('Goals.CutFlowers', 'advanced', 'Flowers for cutting', 'Favour plants that make good cut flowers.', ['cut flowers', 'bouquet', 'vase'],
     'Fleurs à couper', "Favoriser les plantes qui font de bonnes fleurs coupées.", ['fleurs coupées', 'bouquet', 'vase']),
    ('Goals.Groundcover', 'advanced', 'Groundcover', 'Favour low plants that cover the soil and keep weeds down.', ['groundcover', 'carpet', 'weeds', 'mulch'],
     'Couvre-sol', "Favoriser les plantes basses qui couvrent le sol et limitent les mauvaises herbes.", ['couvre-sol', 'tapis', 'mauvaises herbes']),
    ('Plants.List', 'common', 'Chosen plants', 'The plants of the bed, with the share of the area each takes and an exact number if you want one. Use the search to add plants.', ['plants', 'species', 'list', 'choose', 'palette'],
     'Plantes choisies', "Les plantes du massif, avec la part de surface de chacune et un nombre exact si vous le souhaitez. Utilisez la recherche pour ajouter des plantes.", ['plantes', 'espèces', 'liste', 'choisir', 'palette']),
    ('Plants.Filter', 'common', 'Kind of plant', 'Show only one kind of plant in the search, for example only shrubs or only perennials. Used by Suggest as well.', ['filter', 'kind', 'shrub', 'perennial', 'tree', 'bulb', 'grass'],
     'Sorte de plante', "N'afficher qu'une sorte de plante dans la recherche, par exemple seulement des arbustes ou des vivaces. Utilisé aussi par Suggérer.", ['filtre', 'sorte', 'arbuste', 'vivace', 'arbre', 'bulbe', 'graminée']),
    ('Plants.Count', 'common', 'Plants to suggest', 'How many kinds of plants Suggest should choose for the bed.', ['suggest', 'number', 'kinds', 'how many'],
     'Plantes à suggérer', "Le nombre de sortes de plantes que Suggérer doit choisir pour le massif.", ['suggérer', 'nombre', 'sortes', 'combien']),
    ('Layout.Style', 'common', 'Style of planting', 'How the plants are arranged: natural drifts, straight rows, a formal staggered grid, or a natural scatter.', ['style', 'drifts', 'rows', 'grid', 'scatter', 'formal', 'natural'],
     'Style de plantation', "La disposition des plantes : masses naturelles, rangs droits, quinconce formel ou semis naturel.", ['style', 'masses', 'rangs', 'quinconce', 'semis', 'formel', 'naturel']),
    ('Layout.View', 'common', 'Viewed from', 'Whether the bed is seen from one side (tall plants at the back) or from all sides (tall plants in the middle).', ['view', 'front', 'back', 'island', 'tall'],
     'Vu de', "Si le massif est vu d'un côté (grandes plantes au fond) ou de tous les côtés (grandes plantes au centre).", ['vue', 'devant', 'fond', 'îlot', 'grand']),
    ('Layout.Density', 'common', 'Planting density', 'How close the plants stand. 1 means they just touch when fully grown; lower packs them closer for an instant effect, higher leaves room to grow.', ['density', 'spacing', 'distance', 'close', 'crowded'],
     'Densité de plantation', "La proximité des plantes. 1 signifie qu'elles se touchent à peine adultes ; moins serre pour un effet immédiat, plus laisse de la place pour grandir.", ['densité', 'espacement', 'distance', 'serré']),
    ('Layout.Stock', 'common', 'Size at planting', 'How big the plants are when they go in the ground: seeds, small plugs, pot plants or large established plants.', ['size', 'pot', 'plug', 'seed', 'nursery'],
     'Taille à la plantation', "La taille des plantes quand elles sont mises en terre : graines, petits godets, plantes en pot ou grandes plantes établies.", ['taille', 'pot', 'godet', 'graine', 'pépinière']),
    ('Layout.Age', 'common', 'Show the garden after (years)', 'How many years after planting the garden is drawn. 0 shows it as planted, 5 shows how it looks after five years, -1 shows every plant fully grown.', ['age', 'years', 'growth', 'mature', 'grown'],
     'Montrer le jardin après (années)', "Combien d'années après la plantation le jardin est dessiné. 0 le montre tel que planté, 5 montre son aspect après cinq ans, -1 montre chaque plante adulte.", ['âge', 'années', 'croissance', 'adulte']),
    ('Layout.Detail', 'common', 'Level of detail', 'How detailed the plant shapes are. Simple shapes are fast and fine for large gardens.', ['detail', 'quality', 'speed', 'triangles'],
     'Niveau de détail', "Le niveau de détail des formes de plantes. Les formes simples sont rapides et suffisent pour de grands jardins.", ['détail', 'qualité', 'vitesse', 'triangles']),
    ('Layout.Date', 'advanced', 'Date shown (year-month-day)', 'The date the plants are drawn on, for example 2027-04-20, to see them in leaf or in flower. Leave empty for today. The seasons follow the hemisphere of the site.', ['date', 'season', 'spring', 'autumn', 'flowering'],
     'Date montrée (année-mois-jour)', "La date à laquelle les plantes sont dessinées, par exemple 2027-04-20, pour les voir en feuilles ou en fleurs. Laissez vide pour aujourd'hui. Les saisons suivent l'hémisphère du site.", ['date', 'saison', 'printemps', 'automne', 'floraison']),
    ('Layout.EdgeBuffer', 'advanced', 'Free edge (m)', 'The distance kept free of plants along the edge of the bed, in metres.', ['edge', 'border', 'margin', 'buffer'],
     'Bordure libre (m)', "La distance laissée libre de plantes le long du bord du massif, en mètres.", ['bord', 'bordure', 'marge']),
    ('Layout.FrontEdge', 'advanced', 'Front edge number (-1 = longest)', 'Which edge of the outline is the front, counting from 0 at the first corner you drew. -1 takes the longest edge.', ['front', 'edge', 'side', 'view'],
     'Numéro du bord avant (-1 = le plus long)', "Quel bord du contour est le devant, en comptant 0 au premier sommet dessiné. -1 prend le bord le plus long.", ['devant', 'bord', 'côté', 'vue']),
    ('Layout.Variants', 'advanced', 'Shape variants', 'How many different shapes are made for each kind of plant, so that a mass of plants does not look copied.', ['variants', 'variety', 'shapes', 'copies'],
     'Variantes de forme', "Le nombre de formes différentes créées pour chaque sorte de plante, pour qu'une masse de plantes ne paraisse pas copiée.", ['variantes', 'variété', 'formes', 'copies']),
    ('Layout.HeightTolerance', 'advanced', 'Size tolerance (%)', 'How different two plants of the same kind may be and still share one block. A higher value means fewer blocks and a smaller file.', ['tolerance', 'blocks', 'size', 'file'],
     'Tolérance de taille (%)', "De combien deux plantes de même sorte peuvent différer tout en partageant un bloc. Une valeur plus haute donne moins de blocs et un fichier plus petit.", ['tolérance', 'blocs', 'taille', 'fichier']),
    ('Layout.MaxPlants', 'advanced', 'Most plants at once', 'The most plants one bed may contain. It stops mistakes such as a huge area with tiny plants.', ['limit', 'maximum', 'count', 'plants'],
     'Plantes au maximum', "Le nombre maximal de plantes d'un massif. Cela évite les erreurs comme une très grande surface plantée de minuscules plantes.", ['limite', 'maximum', 'nombre', 'plantes']),
    ('Layout.Seed', 'advanced', 'Random seed (0 = new each time)', 'A number that fixes the random choices, so the same recipe gives the same garden. 0 makes a new arrangement each time.', ['seed', 'random', 'repeat', 'same'],
     'Graine aléatoire (0 = nouvelle à chaque fois)', "Un nombre qui fixe les choix aléatoires, pour que la même recette donne le même jardin. 0 fait une nouvelle disposition à chaque fois.", ['graine', 'aléatoire', 'répéter', 'identique']),
    ('Layout.Check', 'advanced', 'Warn about problems', 'Warn about plants that are not hardy here, invasive, thirsty, toxic, too tall or badly matched with their neighbours.', ['warning', 'check', 'advice'],
     'Avertir des problèmes', "Avertir des plantes non rustiques ici, envahissantes, gourmandes en eau, toxiques, trop hautes ou mal assorties à leurs voisines.", ['avertissement', 'vérifier', 'conseil']),
    ('Calendar.Save', 'common', 'Save the calendar', 'Whether to save the planting and care calendar after planting: as a spreadsheet file, as a calendar file you can open in your calendar app, or both.', ['calendar', 'save', 'csv', 'ics', 'spreadsheet', 'export'],
     'Enregistrer le calendrier', "Si le calendrier de plantation et d'entretien doit être enregistré après la plantation : en fichier tableur, en fichier calendrier à ouvrir dans votre agenda, ou les deux.", ['calendrier', 'enregistrer', 'csv', 'ics', 'tableur', 'export']),
    ('Calendar.Year', 'common', 'Year of the calendar (0 = this year)', 'The year used for the dates in the saved files. 0 takes the current year.', ['year', 'dates', 'calendar'],
     'Année du calendrier (0 = cette année)', "L'année utilisée pour les dates des fichiers enregistrés. 0 prend l'année en cours.", ['année', 'dates', 'calendrier']),
    ('Calendar.Efficiency', 'advanced', 'Watering efficiency', 'How much of the water you apply reaches the plants: about 0.6 for a hose, 0.75 for a sprinkler, 0.9 for drip lines.', ['efficiency', 'drip', 'sprinkler', 'hose', 'water'],
     "Efficacité de l'arrosage", "La part de l'eau apportée qui atteint les plantes : environ 0,6 pour un tuyau, 0,75 pour un arroseur, 0,9 pour du goutte-à-goutte.", ['efficacité', 'goutte à goutte', 'arroseur', 'tuyau', 'eau']),
    ('Calendar.Watering', 'advanced', 'Include watering in the calendar', 'List the watering needed month by month in the calendar.', ['watering', 'water', 'irrigation', 'calendar'],
     "Inclure l'arrosage dans le calendrier", "Indiquer l'arrosage nécessaire mois par mois dans le calendrier.", ['arrosage', 'eau', 'irrigation', 'calendrier']),
]
settings = []
for path, tier, el, et, ek, fl, ft, fk in C:
    settings.append({'path': path, 'tier': tier, 'en': {'label': el, 'tip': et, 'keywords': ek}, 'fr': {'label': fl, 'tip': ft, 'keywords': fk}})
with open(CAT, 'w', encoding='utf-8', newline='\n') as f:
    json.dump({'version': 1, 'settings': settings}, f, indent=1, ensure_ascii=False)
    f.write('\n')


# ---------------------------------------------------------------- merge into the two resources
def merge(path, add):
    with open(path, encoding='utf-8') as f:
        d = json.load(f)
    for k, v in add.items():
        d[k] = v
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(d, f, indent=1, ensure_ascii=False)
        f.write('\n')


assert set(en) == set(fr)
merge(EN, en)
merge(FR, fr)
print('catalogue entries: %d, strings: %d' % (len(settings), len(en)))
