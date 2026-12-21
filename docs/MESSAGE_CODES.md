# Message codes

Codes of the original 1.0.0 are listed in the last section of this file (generated from the message catalog) and in `docs/recovered_1.0.0`. The rebuild modules allocated theirs as recorded below.
`MessageCodeAuditTests` (tests/Terra.Tests.Unit/Global) parses this file and every code of `src/` and fails on: a code defined outside the range of its project, a code defined by two projects without being listed as shared,
two overlapping ranges, a code used in `src/` but not documented here, a documented code that no source uses, and a code whose English or French text is missing from the string tables.

## Final allocation

E blocks the action, W warns and goes on, I informs. Each range belongs to one library (the rows say which); the 1.0.0 base libraries share the legacy numbers 1 to 899, where one number may be a family of related messages (for example E100 is "an input of the command cannot be used", with the reason in its text).
Texts live in `src/Terra.Core/Terra.Strings.Strings.en.json` and `.fr.json` as `msg.CODE.en`, `.fixen`, `.text` and `.fix`.

| Range | Projects | Module and state |
|---|---|---|
| 1-899 | Terra.Audit, Terra.Cli, Terra.Core, Terra.Geodesy, Terra.Gh, Terra.IO, Terra.Install, Terra.Mosaic, Terra.Pipeline, Terra.Plugin, Terra.Rhino, Terra.Style, Terra.Surface, Terra.UI, Terra.Verify | 1.0.0 base (recovered); see the last section |
| 900-939 | Terra.City | M1 city: 900-911 used (see the city section) |
| 1040-1049 | Terra.AnyPlace | A1 any place: 1040-1049 all used |
| 1050-1059 | Terra.Env | M3 site data: 1050-1059 all used |
| 1060-1079 | Terra.Plants | M5 plants: all twenty used (E1060-E1068, W1069-W1076, I1077-I1079) |
| 1340-1359 | Terra.Plants | M5 plants, extension: E1340 (latitude not known) used, the rest reserved (the first range had no spare code left) |
| 1080-1099 | Terra.Render | M6 render: 1080-1099 all used |
| 1100-1109 | Terra.Sun | M2 sun and shadow: 1100-1109 all used |
| 1110-1119 | Terra.Intent | M4 natural language: 1110-1119 used |
| 1120-1139 | Terra.Core, Terra.IO, Terra.Pipeline | audit-fix round (shared by the base libraries): I1120, E1121, W1122, E1124, E1125 used, the rest reserved |
| 1150-1169 | Terra.Audit, Terra.Core, Terra.Render, Terra.Pipeline, Terra.IO, Terra.Cli, Terra.Flora, Terra.Plants | QC-3 fix round (fix agent F): see the last section |
| 1170-1189 | Terra.Render | fix round L: I1170 used (the scene format taken from the extension of the file name of `terra render export`), 1171-1189 reserved |
| 1190-1209 | Terra.Env | fix round O (fix agent O): I1190, W1191, W1192 used (automatic site data fetch), the rest reserved |
| 1260-1279 | Terra.Core | fix round T (fix agent T, QC-10): W1260 (a height grid that states no height system), E1261 (a download that did not finish in time), E1263 (an answer of a service that cannot be read) used, the rest reserved |
| 1220-1239 | Terra.Sun, Terra.City, Terra.Render | fix round R (fix agent R, QC-8): W1220, W1223, W1224 (Sun), W1221, E1222 (City), E1225 (Render) used, the rest reserved |
| 1280-1299 | Terra.Core | fix round U (fix agent U, QC-7): E1280 (an option the command does not know), E1281 (an option taken for a file or folder name), E1282 (a contour interval of 0 or less) used, the rest reserved |
| 1210-1219 | Terra.Core, Terra.Audit, Terra.Flora, Terra.Plants | fix round Q (fix agent Q): E1210 (tiles in different coordinate systems), E1211 (climate not known), W1212 (a gap between two data tiles) used, the rest reserved |
| 1300-1319 | Terra.Materials | M-materials: 1300-1314 used, 1315-1319 reserved |
| 1320-1339 | Terra.Figures | M-figures: 1320-1324 and 1330-1336 used, 1337-1339 reserved |
| 1380-1409 | Terra.Flora | M-flora: 1380-1389 (errors), 1390-1398 (warnings), 1399-1404 (information) used, E1405 (latitude not known), I1406 and I1407 (leaf calendar of the tropics) used, 1408-1409 reserved |

The ranges 1300-1339 and 1380-1409 are outside the numbers first planned (1040-1139): the modules were rebuilt in parallel and each took a free block so that the catalogs cannot collide when merged. The numbers 1140-1299 (except the old 1203, which no source uses any more), 1360-1379 and 1410 and above are free.

## Shared codes

A code defined in one library and used by another through the first library's message factory. The audit requires every code defined by two or more non-base projects, or used outside its range, to be listed here.

| Code | Defined by | Also used by | Why |
|---|---|---|---|
| W1220 | Terra.Sun | Terra.Env | "the time zone comes from the zone boundaries but a zone with another clock lies within a few kilometres": the site report resolves its clock with the same boundary data and says the same thing |
| E1104 | Terra.Sun | Terra.Render | "the place of the model is not known": a picture of the sun and a rendering need the same place, so the render module asks the sun module's resolver and returns the same message |
| E1105 | Terra.Sun | Terra.Render, Terra.Intent | "a typed date or time is invalid": the render module and the natural-language module read dates through the sun module's parser |
| E1108 | Terra.Sun | Terra.Render | "the year is outside 1 to 6000": same parser |
| E1041 | Terra.AnyPlace | Terra.Env | "this place is not in the built-in list": the site report resolves names through the place module |
| W1044 | Terra.AnyPlace | Terra.Core | "this step needs the internet and online access is off": the single network gate in Terra.Core raises the place module's message for every refused request |
| E201 | Terra.Core | Terra.City, Terra.UI, Terra.Plugin | "no coordinate system": nothing assumes one (the 1.0.0 code, used by the new modules unchanged) |

Render, Plants, Flora, Materials and Figures have no other shared code. When two libraries need the same text they share the code like this rather than taking a second number.

## M-MATERIALS (Terra.Materials): 1300 to 1319

Codes from the free range 1300-1319 were used instead of the "next free numbers" 806 and up, because several modules are rebuilt in parallel and each would take 806 first; a distinct block cannot collide when the string catalogs are merged. English and French texts are in `Terra.Strings.Strings.*.json` (keys `msg.<code>.*`), the factories are in `src/Terra.Materials/Terra.Materials/MaterialMessages.cs`.

| Code | Severity | Meaning |
|---|---|---|
| E1300 | Block | No material with this id (shows similar ids) |
| E1301 | Block | The object has no surface to put a material on |
| E1302 | Block | The textures could not be baked (memory) |
| E1303 | Block | No sky with this id |
| W1304 | Warn | A face of a polysurface was picked but the whole object got the material |
| W1305 | Warn | The embedded textures make the document larger (more than 20 MB) |
| W1306 | Warn | The material the object had before was replaced (undo brings it back) |
| W1307 | Warn | The model has no length unit; metres were assumed |
| I1308 | Info | Applied the material to N objects |
| W1309 | Warn | The natural-language request was ambiguous; nothing was changed |
| I1310 | Info | The sky was set as the environment of the document |
| E1311 | Block | The sky image could not be saved |
| W1312 | Warn | Some selected objects have no surface and were skipped |
| I1313 | Info | Restored the previous materials of N objects |
| W1314 | Warn | Nothing to undo: the objects carry no Terrain Builder material |

Codes 1315-1319 are reserved for this module.

## 1040-1049: any place on Earth (A1 AnyPlace, library Terra.AnyPlace)

E = blocks the action, W = warns and goes on, I = information. The English and French texts are the templates of `AnyPlaceMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`); `AnyPlaceGuardTests.EveryMessageOfTheModuleIsTranslatedAndDocumented` keeps the three in step.

| Code | English | French |
|---|---|---|
| E1040 | The place or position could not be understood. | Le lieu ou la position n'a pas été compris. |
| E1041 | This place is not in the built-in list of places. | Ce lieu ne figure pas dans la liste de lieux intégrée. |
| W1042 | {0} places have this name; the largest was taken. | {0} lieux portent ce nom ; le plus grand a été retenu. |
| E1043 | No data provider is listed for {0} at this place. | Aucun fournisseur de données n'est listé pour {0} à cet endroit. |
| W1044 | This step needs the internet and was not started because online access is off. | Cette étape demande internet et n'a pas été lancée car l'accès en ligne est désactivé. |
| E1045 | The data service did not give a usable answer. | Le service de données n'a pas donné de réponse exploitable. |
| W1046 | The area is wide for one map zone; lengths are slightly off at its edges. | La zone est large pour un seul fuseau de carte ; les longueurs sont légèrement faussées sur ses bords. |
| I1047 | The map zone was chosen automatically from the position. | Le fuseau de carte a été choisi automatiquement d'après la position. |
| E1048 | A downloaded file does not match its published checksum. | Un fichier téléchargé ne correspond pas à son empreinte publiée. |
| W1049 | This data has terms of use that you must respect (credit, share-alike or login). | Ces données ont des conditions d'utilisation à respecter (mention, partage à l'identique ou connexion). |

## 1120-1139: audit-fix round (shared)

| Code | English | French |
|---|---|---|
| I1120 | The data are in {0}; the model is built in that system. | Les données sont en {0} ; le modèle est construit dans ce système. |

`I1120` replaces the old `W380` ("The data are in X, not in Lambert-93"), which warned about every coordinate system other than France's. `W380` was removed from the code and from both string tables.

## Existing codes this module relies on

| Code | Meaning here |
|---|---|
| E201 | No coordinate system. The plug-in never assumes a country: it stops here unless the data, the user (`Place.Crs`) or an explicit "automatic map zone" names one. |
| E207 | The named coordinate system is not a plane in metres. |
| E341 | The named coordinate system cannot be used. |
| E703 | The footprint file cannot be read (text made country-neutral). |
| W340 | Raw map coordinates far from the Rhino origin (text made country-neutral). |
| W361 | A GeoJSON area without a crs member was taken in the model's system (text made country-neutral). |

## 1380-1409: trees and lawns (M-FLORA, library Terra.Flora)

E = blocks the action, W = warns and goes on, I = information. The English and French texts are the templates of `FloraMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`); a test keeps the three in step.

| Code | English | French |
|---|---|---|
| E1380 | The tree species "{0}" is not in the species list. | L'espèce d'arbre « {0} » n'est pas dans la liste. |
| E1381 | A tree height of {0} m cannot be used. | Une hauteur d'arbre de {0} m est inutilisable. |
| E1382 | The lawn outline cannot be used: {0}. | Le contour de pelouse est inutilisable : {0}. |
| E1383 | The lawn grass mixture is not valid: {0}. | Le mélange de graminées n'est pas valide : {0}. |
| E1384 | {0} trees would be created, more than the limit of {1}. | {0} arbres seraient créés, au-delà de la limite de {1}. |
| E1385 | There is no terrain surface under the {0}, so nothing can be planted. | Il n'y a pas de surface de terrain sous {0}, donc rien ne peut être planté. |
| E1386 | The selected object was not created by Terrain Trees and Lawns. | L'objet sélectionné n'a pas été créé par Arbres et pelouses de Terrain. |
| E1387 | The climate data cannot be used: {0}. | Les données de climat sont inutilisables : {0}. |
| E1388 | The setting {0} must be between {1} and {2}; {3} was given. | Le réglage {0} doit être compris entre {1} et {2} ; {3} a été saisi. |
| E1389 | The tree or lawn data was written by a newer version (format {0}) and cannot be edited here. | Les données de l'arbre ou de la pelouse ont été écrites par une version plus récente (format {0}) et ne peuvent pas être modifiées ici. |
| I1399 | {0} trees were placed using {1} shared block definitions. | {0} arbres ont été placés avec {1} définitions de blocs partagées. |
| I1400 | {0} trees were not placed because they would overlap an earlier tree. | {0} arbres n'ont pas été placés car ils auraient chevauché un arbre déjà placé. |
| I1401 | Lawn of {0} m2 built with {1} triangles; seed needed: {2}. | Pelouse de {0} m2 construite avec {1} triangles ; semences nécessaires : {2}. |
| I1402 | {0} tree(s) updated. | {0} arbre(s) mis à jour. |
| I1403 | Lawn updated: {0}. | Pelouse mise à jour : {0}. |
| I1404 | Rain covers the water need of this lawn in a normal year. | La pluie couvre les besoins en eau de cette pelouse une année normale. |
| W1390 | {0} is not usually grown in climate zone {1}. | {0} n'est pas cultivé habituellement dans la zone climatique {1}. |
| W1391 | A {0} of {1} m is outside what the species normally reaches ({2} to {3} m). | Un {0} de {1} m sort de ce que l'espèce atteint normalement ({2} à {3} m). |
| W1392 | The lawn mesh was limited to {0} triangles, so its edges are {1} m long instead of {2} m. | Le maillage de la pelouse a été limité à {0} triangles ; ses arêtes mesurent {1} m au lieu de {2} m. |
| W1393 | {0} trees stand closer together than half their crown width. | {0} arbres sont plus proches que la moitié de la largeur de leur couronne. |
| W1394 | {0} percent of the lawn is steeper than {1} degrees. | {0} pour cent de la pelouse est plus raide que {1} degrés. |
| W1396 | Without irrigation this lawn is dry for {0} months a year. | Sans arrosage, cette pelouse est sèche pendant {0} mois par an. |
| W1397 | {0} is a {1}-season grass and stays dormant for {2} months a year in this climate. | {0} est une graminée de saison {1} et reste en dormance {2} mois par an sous ce climat. |
| W1398 | The cutting height {0} mm is outside the range {1} to {2} mm that this mixture tolerates. | La hauteur de coupe de {0} mm sort de la plage de {1} à {2} mm que ce mélange tolère. |
Codes follow the original allocation (E blocks, W warns, I informs). Text lives in `src/Terra.Core/Terra.Strings.Strings.en.json` and `.fr.json` as `msg.CODE.en`, `.fixen`, `.text` and `.fix`.

## 1100-1109 Sun and shadow

| Code | Severity | Meaning | Where |
|---|---|---|---|
| W1100 | warn | the time zone was chosen from the nearest known place and may be wrong near a zone border | `SunSiteResolver` |
| W1101 | warn | no zone is known for this place (open sea); the clock follows the longitude | `SunSiteResolver` |
| I1102 | info | polar day on the studied date | `TerrainSun` |
| I1103 | info | polar night on the studied date | `TerrainSun` |
| E1104 | block | the place of the model is unknown (no Earth anchor, no Terrain Builder stamp, place not manual) | `SunSiteResolver`, `SunWizardModel` |
| E1105 | block | a typed date or time is invalid; the evidence names the setting (`Sun.Date`, `Sun.Time`, `Sun.FirstDate`, `Sun.LastDate`, `Sun.SeriesTimes`, `Sun.TimeZone`) | `SunInput` |
| W1106 | warn | north is not set in the document: the model +Y axis is taken as north | `SunSiteResolver` |
| W1107 | warn | a study was made coarser (larger step) to stay under the ray budget | `SunPlanner` |
| E1108 | block | the year is outside 1 to 6000 | `SunInput` |
| E1109 | block | nothing in the document can cast a shadow | `TerrainSunStudy` |

## City module (M1): 900 to 939

Codes of the city module (M1). Wording lives in the message catalog (`Terra.Strings.Strings.en.json` and `.fr.json`, keys `msg.<code>.en|fixen|text|fix`); `scripts/gen_city_strings.py` writes it. `CityMessageCatalogTests` checks that every code below has English and French text with the same placeholders.

Range reserved for the city module: E/W/I 900 to 939. The ranges named in the common brief (1040-1139, 1203) belong to the other modules; the city codes took the next free numbers of the catalog, which had nothing from 900 up.

| Code | Severity | Meaning |
|---|---|---|
| E900 | Block | No points were found for the city |
| E902 | Block | The points are in degrees; a city is built in metres (a metric system is suggested) |
| E903 | Block | A tile does not fit the memory budget |
| E904 | Block | No city object with that id |
| E905 | Block | The object is locked |
| E906 | Block | The new outline is not a valid area |
| E908 | Block | Unsupported export format |
| E909 | Block | An exported file failed its own check (nothing written) |
| E910 | Block | The stored city or city file could not be read |
| W900 | Warn | The points had no usable classes; classified from shape and height |
| W901 | Warn | The file marks the ground only; buildings and plants told apart here |
| W902 | Warn | Low point density: roofs become blocks |
| W903 | Warn | N buildings could not be given a real roof |
| W904 | Warn | Coordinates in feet (or other unit) converted to metres |
| W905 | Warn | Vertical unit differs from the horizontal one |
| W906 | Warn | The area was built in tiles |
| W907 | Warn | Edited objects were kept on update |
| W908 | Warn | No ground points: ground assumed flat |
| W909 | Warn | No building found |
| W910 | Warn | Edited objects no longer match the new data |
| W911 | Warn | No bridge deck class: bridges found from their shape |
| W912 | Warn | Tile margin raised so that buildings longer than the margin are built whole (audit F-16) |
| W913 | Warn | Buildings longer than the largest tile margin may be cut at a tile edge (audit F-16) |
| I900 | Info | City built: buildings, other structures, points |
| I901 | Info | City updated: unchanged, changed, new, removed |
| I902 | Info | Exported to a file |
| I903 | Info | An object was changed |
| I000 | Info | An explanatory line of the planning advice (an `AdviceItem`); it has no number of its own and carries a catalog key instead |

A missing coordinate system uses the existing `E201` (nothing is assumed).
## 1320-1339: people, animals and crowds (M-FIGURES, library Terra.Figures)

Codes 1300-1319 belong to Materials and 1380-1409 to Flora, so the figures module takes the free block 1320-1339. The English and French texts are the templates of `FigureMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`); a test keeps the three in step.

| Code | Severity | Meaning |
|---|---|---|
| E1320 | Block | A figure setting has a value that cannot be used (not a number, unknown colour) |
| E1321 | Block | A name that figures do not understand (preset, editable property, list entry) |
| E1322 | Block | The crowd area needs a closed outline with at least three corners |
| E1323 | Block | The selected object is not a Terrain Builder figure |
| E1324 | Block | The figure stored in the object cannot be read |
| W1330 | Warn | A setting was outside its range and was changed to the nearest allowed value |
| W1331 | Warn | An activity or pose is not possible for this age or species; another one is shown |
| W1332 | Warn | Only some of the requested people fit in the area at the chosen spacing |
| W1333 | Warn | The typed height is far outside the usual range for the age (still drawn as asked) |
| W1334 | Warn | Some figures could not be put on the terrain and stay at height zero |
| I1335 | Info | A figure was built: triangles and parts |
| I1336 | Info | A crowd was placed: people and different figures |

Codes 1337-1339 are reserved for this module.

## 1110-1119: natural-language commands (M4 INTENT, library Terra.Intent)

The English and French texts are the templates of `IntentMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`); `MessageAndStringTests` keeps them in step. The range 1110-1119 was the one left free for "gaps (sun/NL)"; the sun module took 1100-1109.

| Code | Severity | English | French |
|---|---|---|---|
| W1110 | Warn | The request was not understood well enough to act; nothing was changed. | La demande n'a pas été assez bien comprise pour agir ; rien n'a été modifié. |
| W1111 | Warn | The request says not to do something; nothing was changed. | La demande dit de ne pas faire quelque chose ; rien n'a été modifié. |
| E1112 | Block | {0} is not available in this session: the {1} tools are not connected here. | {0} n'est pas disponible dans cette session : les outils {1} ne sont pas connectés ici. |
| W1113 | Warn | The number {0} can be read two ways. | Le nombre {0} peut se lire de deux façons. |
| E1114 | Block | Nothing suitable is selected: {0}. | Rien de convenable n'est sélectionné : {0}. |
| I1115 | Info | A plan of {0} step(s) is ready; nothing changes until you confirm. | Un plan de {0} étape(s) est prêt ; rien ne change avant votre confirmation. |
| I1116 | Info | The plan was applied ({0} step(s)); Undo takes it back. | Le plan a été appliqué ({0} étape(s)) ; Annuler le reprend. |
| E1117 | Block | The online language model cannot be used: {0}. | Le modèle de langage en ligne ne peut pas être utilisé : {0}. |
| W1118 | Warn | The language model's answer was not usable and was ignored. | La réponse du modèle de langage était inutilisable et a été ignorée. |
| E1119 | Block | The plan could not be carried out: {0}. | Le plan n'a pas pu être exécuté : {0}. |

The questions of the layer (`Question.Code`) carry one of these codes; the time and date questions reuse `E1105` of the sun module for an impossible time or date.
## 1060-1079 Plants and gardens (M5, library Terra.Plants)

E = blocks the action, W = warns and goes on, I = information. The English and French texts are the templates of `PlantsMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`, generated by `scripts/gen_plants_strings.py`); a test keeps the three in step. All 20 codes of the range are used.

| Code | English | French |
|---|---|---|
| E1060 | The plant "{0}" is not in the plant list. | La plante « {0} » n'est pas dans la liste des plantes. |
| E1061 | The climate cannot be used: {0}. | Le climat est inutilisable : {0}. |
| E1062 | The garden bed outline cannot be used: {0}. | Le contour du massif est inutilisable : {0}. |
| E1063 | No plants were chosen for the bed. | Aucune plante n'a été choisie pour le massif. |
| E1064 | {0} plants would be created, more than the limit of {1}. | {0} plantes seraient créées, au-delà de la limite de {1}. |
| E1065 | The setting {0} must be between {1} and {2}; {3} was given. | Le réglage {0} doit être compris entre {1} et {2} ; {3} a été saisi. |
| E1066 | The selected object was not created by the Terrain garden tools. | L'objet sélectionné n'a pas été créé par les outils de jardin de Terrain. |
| E1067 | There is no terrain surface under the {0}, so nothing can be planted. | Il n'y a pas de surface de terrain sous {0}, donc rien ne peut être planté. |
| E1068 | The garden data was written by a newer version (format {0}) and cannot be read here. | Les données du jardin ont été écrites par une version plus récente (format {0}) et ne peuvent pas être lues ici. |
| W1069 | {0} is not hardy here: the site is in hardiness zone {1} and the plant needs zone {2} or warmer. | {0} n'est pas rustique ici : le site est en zone de rusticité {1} et la plante demande la zone {2} ou plus chaude. |
| W1070 | {0} is reported as invasive in {1}. | {0} est signalée comme envahissante dans la région : {1}. |
| W1071 | {0} needs watering here: the site gets {1} mm of rain a year and the plant wants about {2} mm. | {0} demande de l'arrosage ici : le site reçoit {1} mm de pluie par an et la plante en veut environ {2} mm. |
| W1072 | {0} and {1} are better kept apart ({2}). | {0} et {1} sont à éviter côte à côte ({2}). |
| W1073 | The planting has little variety: {0} species of {1} plants. | La plantation est peu variée : {0} espèces pour {1} plantes. |
| W1074 | {0} grows to about {1} m, taller than the {2} m allowed. | {0} atteint environ {1} m, plus que les {2} m autorisés. |
| W1075 | {0} is toxic if eaten. | {0} est toxique si elle est mangée. |
| W1076 | {0} is not native to {1}. | {0} n'est pas indigène de la région : {1}. |
| I1077 | {0} plants of {1} kinds were placed in the bed using {2} shared block definitions. (The evidence names the kinds that found no room.) | {0} plantes de {1} sortes ont été placées dans le massif avec {2} définitions de blocs partagées. |
| I1078 | The garden calendar has {0} tasks for {1} plants. | Le calendrier du jardin compte {0} tâches pour {1} plantes. |
| I1079 | The climate was assumed from the position: class {0}, hardiness zone {1}, region {2}. | Le climat a été supposé d'après la position : classe {0}, zone de rusticité {1}, région {2}. |
## 1050-1059: site data and report (M3 Env, library Terra.Env)

E = blocks that part, W = warns and goes on, I = information. The English and French texts are the templates of `EnvMessages` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`, written by `scripts/gen_env_strings.py`); a test keeps them in step. A blocked part never stops the report: the other parts are made and the message is printed in the report.

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1050 | Block | an online service was needed and online use is not allowed (no permission) | `EnvClient` |
| E1051 | Block | offline mode is on and no saved copy exists for the topic | `EnvClient` |
| E1052 | Block | the answer of a service could not be understood (not JSON, not the documented shape, out of range) | `EnvApis` readers |
| E1053 | Block | the place cannot be used (outside the Earth, not known, no name) | `EnvPlaceResolver`, `SiteDataService` |
| E1054 | Block | a service did not answer (no connection, time-out, HTTP status, redirect, empty answer) | `EnvClient` |
| E1055 | Block | a request was refused before it was sent (not https, host or path not of a registered provider) | `EnvClient` |
| W1056 | Warn | the data of a topic is a saved copy of an earlier date (offline, no permission or the service failed) | `EnvClient` |
| W1057 | Warn | the time zone was taken from the nearest known place or from the longitude and may be wrong | `EnvTimezone` |
| W1058 | Warn | part of the site data is missing (the topics are named) | `SiteDataService` |
| I1059 | Info | how many topics came from the internet, from saved copies, or are not available | `SiteDataService` |

The place module's own codes (E1040 to E1049, for example E1041 for a name that is not in its list) are reused as they are.

## 1080-1099 Rendering and scene export (M6, library Terra.Render)

English and French texts are the templates of `RenderMessages.Templates` and are mirrored in the string catalogues (`msg.<code>.en/.fixen/.text/.fix`); `RenderLocalisationTests` keeps the three in step.

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1080 | block | nothing to render: the scene has no triangles | `RenderPipeline`, `SceneExporter`, `RenderActions` |
| E1081 | block | the camera cannot be used (same place as its target, along its up direction, bad field of view) | `RenderPipeline.CheckScene` |
| E1082 | block | an unknown quality, view, kind or file format | `RenderCommandLine`, `SceneExporter` |
| E1083 | block | a written file failed its own check, nothing was written | `GltfWriter.Write`, `UsdWriter.Write` |
| E1084 | block | picture size or sample count out of range | `RenderPipeline.CheckPlan`, `RenderWizardModel` |
| W1085 | warn | the scene was simplified to fit the triangle budget | `RenderPipeline`, `SceneExporter`, `AnimationRunner` |
| W1086 | warn | textures were left out (flat colours) | `RenderPipeline` |
| W1087 | warn | the sun is below the horizon: twilight or night picture | `SunPlacing`, `RenderActions` |
| W1088 | warn | some objects had no usable geometry and were skipped | `RhinoRenderScene` |
| I1089 | info | picture finished: size, samples, seconds | `RenderPipeline` |
| I1090 | info | scene exported: files, triangles, materials | `SceneExporter` |
| W1091 | warn | the scene has no terrain (objects float over the sky's ground colour) | `RenderPipeline.CheckScene` |
| I1092 | info | the render was cancelled, no file written | `RenderActions`, `AnimationRunner` |
| W1093 | warn | the estimate is long | `RenderActions` |
| E1094 | block | a file or folder cannot be written or read | `SceneExporter`, `SceneSource`, `AnimationRunner` |
| I1095 | info | animation finished: pictures and folder | `AnimationRunner` |
| I1096 | info | snow covers some percent of the ground at this place and date | `RenderActions` (look) |
| W1097 | warn | objects without material got a neutral grey | `RhinoRenderScene` |
| W1098 | warn | the scene has many million triangles, memory will be high | `RenderPipeline` |
| E1099 | block | the scene is too large to render (more than 60 million triangles) | `RenderPipeline` |

A bad place, date or time reuses the sun codes `E1104`, `E1105` and `E1108`.

## 1.0.0 base codes (1 to 899)

Generated by `scripts/gen_message_codes_doc.py` from the message catalog; the French text is `msg.CODE.text`. One number may serve a family of related messages; the exact words are in the text of each use.

<!-- legacy-begin -->
| Code | Severity | English text |
|---|---|---|
| E050 | Block | {0} warning(s) need acknowledgement before building: {1} |
| E051 | Block | {0} warning(s) [[stops\|stop]] the build because Treat WARN as is set to Block: {1} |
| E100 | Block | {0} |
| E101 | Block | This file is not a recognized elevation format. |
| E102 | Block | The file is damaged or incomplete (expected {0} bytes, found {1}). |
| E103 | Block | A photo changed since the job was saved. |
| E104 | Block | This file could not be read as {0}: it is damaged or not valid. |
| E110 | Block | Unsupported file feature: {0}. |
| E120 | Block | Mosaic tiles overlap with different values or no overlap rule was chosen. |
| W120 | Warn | Tiles {0} and {1} overlap by {2}x{3} nodes; rule {4} applied. |
| E121 | Block | The overlap rule 'newest edition' needs an edition date in the sidecar of both tiles. |
| E122 | Block | Unknown overlap rule '{0}' for seam {1}. |
| E123 | Block | The seam blend width {0} nodes is too large for tiles {1} and {2}. |
| E124 | Block | Unknown overlap rule '{0}'. |
| E125 | Block | The file contains NaN or infinite elevations. |
| E130 | Block | The requested area is empty or outside the data. |
| E131 | Block | The outline does not enclose an area. |
| E132 | Block | The outline crosses itself. |
| E133 | Block | A point-cloud file could not be read. |
| E135 | Block | The point-cloud surface needs a point-cloud file (LAS, LAZ, COPC, PLY, PCD, E57 or a text file of points). |
| E140 | Block | Estimated {0} faces exceeds the hard budget of {1}. |
| E150 | Block | Adaptive reconstruction requires every node in the area to have data. |
| E160 | Block | The area must be a single connected region to build a solid. |
| E170 | Block | Adaptive reconstruction needs a rectangular area. |
| E171 | Block | The maximum vertical error must be a number from 0 upward. |
| E172 | Block | The point lattice must be between 0 and 1000 millimetres. |
| E173 | Block | A point lies more than {0} km from the area; the exact predicates need a smaller extent. |
| E174 | Block | The thinning cell must be larger than zero. |
| E175 | Block | The grid step for point-cloud input must be larger than zero. |
| E180 | Block | This job was saved by a newer version of the plug-in (job format {0}; this version reads up to {1}). |
| E181 | Block | Break line '{0}' cannot be used: {1}. |
| E182 | Block | The target of {0} faces is below the {1} faces that the area edge, the break lines and the detail zones already need. |
| E183 | Block | The build has used {0} s and exceeds the time budget of {1} s (stopped in: {2}). |
| E184 | Block | The build is using {0} MB and exceeds the memory budget of {1} MB (stopped in: {2}). |
| E185 | Block | The build is estimated to need {0} MB, which exceeds the memory budget of {1} MB. |
| E186 | Block | The region for local re-detail cannot be used: {0}. |
| E187 | Block | The level-of-detail set cannot be built: {0}. |
| E188 | Block | The chunked build cannot be used: {0}. |
| E190 | Block | Two areas are called '{0}'. |
| E192 | Block | The setting {0} is outside its allowed range. |
| E195 | Block | The service only listens on the loopback address unless remote access is switched on. |
| E196 | Block | Remote access needs a token. |
| E198 | Block | A setting could not be applied. |
| E201 | Block | No coordinate system found in the file. |
| E202 | Block | The tiles use different height systems: {0} and {1}; they cannot be mixed in one model. |
| E203 | Block | The placement in the file, its name and its sidecar disagree by {0} m. |
| E204 | Block | Raster type unclear (PixelIsArea or PixelIsPoint). |
| E205 | Block | A tile is off the common grid by {0} steps. |
| E206 | Block | Tiles of different products ({0}) cannot be mixed in one terrain. |
| E207 | Block | The coordinate system {0} is not a plane in metres, so the node grid, areas and volumes cannot be trusted. |
| E208 | Block | Snap to nodes is off, but the area edge has no valid elevation data around it to interpolate from. |
| E210 | Block | This photo has no known position on the ground. |
| E211 | Block | The photo(s) do not overlap the area. |
| E212 | Block | The photo is georeferenced in {0}, which this build cannot convert to the model coordinate system. |
| E214 | Block | The control points are (nearly) coplanar: a DLT cannot give the camera. |
| E220 | Block | The archive has {0} entries (limit {1}). |
| E221 | Block | The archive would expand to {0} GB (limit {1} GB). |
| E222 | Block | An archive entry tries to write outside the extraction folder and was skipped. |
| E223 | Block | An archive entry has an absurd compression ratio (possible zip bomb) and was skipped. |
| E230 | Block | The {0} was not written because the mask layer is Off. |
| E231 | Block | The printed shell thickness does not give a thickness between 0.1 and 500 m at this print scale. |
| E232 | Block | The shell is thicker than the terrain can be offset: its bottom would fold over itself. |
| E233 | Block | The NURBS patch overlap must be smaller than the patch size. |
| E301 | Block | Topology check failed. |
| W301 | Warn | Tile {0} is missing from the grid. |
| E302 | Block | The terrain is not ground only: the source includes buildings, vegetation or heights above ground. |
| W302 | Warn | {0} nodes have no data ({1}% of tile {2}). |
| W303 | Warn | This is an {0} (surface) model: buildings and trees are included. |
| W304 | Warn | Steps differ between tiles ({0} m and {1} m). |
| W305 | Warn | The area is {0} km from the Rhino origin; precision may suffer. |
| W306 | Warn | Earth anchor accuracy is about 8 cm beyond 1 km. |
| W307 | Warn | Data acquired {0} to {1}; changes since are not shown. |
| W308 | Warn | Smoothing is enabled; heights no longer equal the data. |
| W309 | Warn | Estimated {0} million faces exceeds the budget of {1} million. |
| W310 | Warn | The area extends beyond the data and was clipped to the nodes that exist ({0} x {1} instead of {2} x {3}). |
| W311 | Warn | The photo(s) cover {0} of the terrain; the rest keeps the elevation colours. |
| W313 | Warn | The control points of {0} fit with an RMS of {1} m, more than two photo pixels ({2} m). |
| W314 | Warn | The camera of {0} reproduces its control points with an RMS of {1} px. |
| W315 | Warn | {0} is larger than the pixel budget and was reduced by {1} (box filter). |
| W320 | Warn | A nested archive was not opened. |
| W321 | Warn | The build is estimated to need {0} MB, close to the memory budget of {1} MB. |
| W322 | Warn | The build is estimated to take {0} s, longer than the time budget of {1} s. |
| W323 | Warn | The face budget would be exceeded at e = {0} m; e was raised to {1} m to stay within {2} faces. |
| W324 | Warn | The target of {0} faces was met with {1} faces (the nearest the mesh can reach). |
| W325 | Warn | The build is estimated to take about {0} s. |
| W330 | Warn | The pulse density is {0} per m2, well below the {1} per m2 expected for these data. |
| W331 | Warn | A line with fewer than three vertices cannot bound an area and was ignored. |
| W332 | Warn | {0} points are flagged as withheld and are ignored. |
| W333 | Warn | The area is the convex hull of the {0} point(s) in the file. |
| W334 | Warn | The selected classes ({0}) include points that are not bare earth: the terrain will contain vegetation, buildings or structures. |
| W335 | Warn | Polygon {0} has {1} hole(s); they are excluded from the area (bridged outline). |
| W336 | Warn | The file holds {0} areas; area {1} ({2}) was used. |
| W337 | Warn | The selected tiles form {0} separate pieces; the first was used. |
| W338 | Warn | {0} is a mesh ({1} faces): only its {2} vertices are read, as points. |
| E340 | Block | The project origin is not valid. |
| I340 | Info | Origin: {0} |
| W340 | Warn | Raw map coordinates keep the model {0} km from the Rhino origin. A double keeps only {1} m resolution there, but single-precision values (meshes, display, many Rhino commands) round to {2} m. |
| E341 | Block | This coordinate system definition cannot be used. |
| I341 | Info | Heights: {0} |
| W341 | Warn | The chosen origin is {0} km from the area ({1}); the model sits far from the Rhino origin. |
| E342 | Block | The height conversion cannot be done. |
| W342 | Warn | The {0} correction varies by {1} mm across the source tiles; it is applied node by node, not as one number. |
| E343 | Block | The position text could not be understood. |
| W350 | Warn | {0} |
| W351 | Warn | {0} nodata nodes were left void (holes deeper than the maximum fill distance or outside the other source). |
| W352 | Warn | Seam blending is ON (width {0} nodes): heights within {1} nodes of {2} tile seam(s) were changed by up to {3} m. |
| W353 | Warn | Water areas were flattened to exactly 0 m ({0} nodes changed, up to {1} m). |
| W354 | Warn | The area needs an estimated {0} MB (budget {1} MB) for {2} nodes. |
| W355 | Warn | The build is estimated to take about {0} s (budget {1} s). |
| W360 | Warn | The shapefile has no .prj file; the coordinate system was guessed from the numbers. |
| W361 | Warn | The GeoJSON file has no crs member and its coordinates are not degrees; they were taken as the coordinate system of the model. |
| W362 | Warn | An open line was closed with a straight segment to form a boundary. |
| W363 | Warn | A polygon had only counter-clockwise rings; the first was taken as the outline. |
| W381 | Warn | Tile {0} is missing and covers {1}% of your area, which will be empty there. |
| W383 | Warn | Snap to nodes is off, but a {0} area always follows the node grid. |
| W384 | Warn | Print scale {0} was given together with a model scale; the model scale was kept. |
| W390 | Warn | The mask layer is Off, so {0} filled node(s) that [[is\|are]] not source data [[is\|are]] not shown on a layer of [[its\|their]] own. |
| W391 | Warn | The shell offset directions were smoothed because the exact surface normals fold at this thickness. |
| W392 | Warn | A section lies outside the terrain: its profile is empty. |
| W393 | Warn | A section has gaps where it leaves the terrain or crosses nodata. |
| W394 | Warn | The same file was loaded twice: two of the files have identical content. |
| W395 | Warn | Two different files are the same tile of the IGN grid. |
| W396 | Warn | The contours were extracted from the model's own mesh, not from the exact grid, because the exact grid of this area would not fit the memory budget. |
| E397 | Block | The conversion to Rhino geometry failed and the document was not changed. |
| I397 | Info | The conversion was stopped with Esc and the document was not changed. |
| W397 | Warn | This step is taking long: converting a large terrain to Rhino geometry (especially a Brep of 100,000 faces or more) can take minutes. |
| W398 | Warn | The step that was running cannot be interrupted: it finishes in the background and its result is discarded. |
| W399 | Warn | Converting this many faces to a Brep can take several minutes (open item R-03). |
| E401 | Block | The solid cannot be closed over nodata. |
| E402 | Block | Verification failed: maximum node difference {0} m exceeds tolerance {1} m. |
| E403 | Block | Export check failed: re-imported file differs by {0} m. |
| E410 | Block | The base elevation must be below the lowest terrain point. |
| E411 | Block | The shell thickness must be a positive number. |
| E412 | Block | The base elevation must be a finite number. |
| E431 | Block | This solid has {0} faces; the built-in {1} writer is meant for small solids (up to {2} faces). |
| E432 | Block | The {0} file could not be written: {1} |
| E433 | Block | The re-imported {0} file is not valid: {1} |
| E434 | Block | Export format '{0}' is not known. |
| E435 | Block | The reproducibility check could not be run: {0} |
| E436 | Block | Unknown unit '{0}'. |
| E437 | Block | '{0}' is written by Rhino's own exporter, not by the built-in writers. |
| E438 | Block | No NURBS patch could be built: every block contains nodata or lies outside the area. |
| E439 | Block | Unknown report format '{0}'. |
| E440 | Block | The NURBS export covers only part of the area: {0} of {1} blocks were left out because they contain nodata. |
| E501 | Block | The smooth surface could not be built. |
| I501 | Info | Verification passed for all ten guarantees. |
| I502 | Info | Verification passed; {0} of 10 guarantees were checked as PASS and {1} are not applicable or informational ({2}). |
| I511 | Info | {0}: re-imported file matches within {1} m (allowed {2} m). |
| I520 | Info | {0} |
| I560 | Info | {0} |
| I570 | Info | {0} region(s) of the terrain model [[holds\|hold]] no ground point in the data ({1} m2); {2} of them lie under buildings. |
| E601 | Block | {0} contour levels would be created. |
| E602 | Block | {0} grid lines would be created. |
| E603 | Block | The tile index answered in a format this plug-in does not understand. |
| E604 | Block | The tile name '{0}' or its address is not safe to use. |
| E605 | Block | Downloading is switched off (offline mode). |
| E606 | Block | The downloaded file {0} does not match its published checksum. |
| W606 | Warn | No published checksum for {0}: the file is stored, and its SHA-256 is recorded, but it could not be checked against the service. |
| I607 | Info | {0} tile(s), {1} MB. |
| E608 | Block | The downloaded file {0} is not the kind of file it should be: {1}. |
| E610 | Block | A contour vertex is not a finite number; the shapefile was not written. |
| E611 | Block | The shapefile would exceed 2 GB. |
| E612 | Block | An elevation does not fit the attribute table. |
| E620 | Block | The IGN imagery service could not be reached or did not answer: {0}. |
| E621 | Block | The IGN imagery service refused the request: {0}. |
| E622 | Block | The IGN imagery for this area is not in the local cache and offline mode is on. |
| E623 | Block | The imagery service address is not safe to use. |
| E624 | Block | The area needs {0} imagery requests (limit {1}). |
| E625 | Block | The imagery service returned a file that is not the requested picture: {0}. |
| W626 | Warn | The imagery service has no picture for this area (it returned a blank image); the terrain keeps its elevation colours. |
| W627 | Warn | The requested resolution {0} m per pixel is finer than the {1} m of the source images; the service enlarges them. |
| I628 | Info | IGN imagery: {0} request(s), {1} from the local cache, {2} pixels. |
| E629 | Block | The IGN imagery is requested in Lambert-93 (EPSG:2154) but the elevation data is in {0}. |
| E701 | Block | The colour ramp is not valid. |
| W701 | Warn | The preset contains settings this version ignores. |
| E702 | Block | The style preset file cannot be used. |
| W702 | Warn | Too few ground points under the footprint to fit a slope. |
| E703 | Block | The footprint file cannot be read. |
| W703 | Warn | Part of the footprint is outside the terrain data. |
| E704 | Block | The section or profile path is not valid. |
| E705 | Block | The material scheme is not valid. |
| E706 | Block | The layer scheme is not valid. |
| E707 | Block | The settings preset file cannot be used. |
| W710 | Warn | The preset contains settings this version does not have. |
| E780 | Block | The plinth is taller than the terrain edge: its top would be at or above the lowest terrain edge point. |
| I780 | Info | Terrain-only guarantee holds. |
| W780 | Warn | Clean walls did not reduce this solid. |
| E781 | Block | The plinth settings are not valid. |
| W781 | Warn | The printer check found problems. |
| E782 | Block | The stepped base settings are not valid. |
| W782 | Warn | The control-point surface of {0} deviates up to {1} m from the nodes (tolerance {2} m). |
| E783 | Block | Tile alignment keys do not fit. |
| E784 | Block | The label cannot be engraved here. |
| E785 | Block | The context layer sources are not usable. |
| E786 | Block | The cut and fill design is not valid. |
| E787 | Block | The machine profile is not valid. |
| E788 | Block | The source snapshot is damaged or does not match. |
| E790 | Block | A quad mesh needs the exact grid surface. |
| E791 | Block | The tolerance of the control-point surface must be a positive number. |
| W800 | Warn | The file has no coordinate system; the job's {0} is used. |
| W801 | Warn | The point cloud carries no classification; every point is treated as class {0}. |
| E802 | Block | The text file has no usable x, y and z columns. |
| W804 | Warn | The raster was re-gridded from {0} to {1}; heights at the new nodes are interpolated. |
| E805 | Block | The file does not say where this elevation tile lies. |
<!-- legacy-end -->
## 1120-1139 audit-fix round (additions of the neutrality, provenance and security fixes)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1121 | block | the imagery service address is not on the IGN geoplatform | `ImageryStage.OptionsFor`, `terra imagery` |
| W1122 | warn | a job or preset file asked for online access; it was ignored (a file cannot switch the network on) | `Job.FromForeignJson`, `TerraApi.LoadJob` |
| E1124 | block | the coordinate system of the area is not named, so it cannot be sent to the IGN service | `IgnAccess.TryBox`, `TerrainDownload` |
| E1125 | block | the area is not in metropolitan France, which is all the IGN service covers | `IgnAccess.TryBox`, `TerrainDownload` |

W1044 (online access is off) is also raised by the single network gate (`NetworkGate.Require`) for every request that is refused.

## 1150-1169 QC-3 fix round (fix agent F)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1150 | block | The file has elevations beyond any real height; it probably uses a fill value that it does not declare as nodata. | `Auditor` rule A-12 |
| E1151 | block | A point file states no coordinate system and none was given. | `terra points` |
| E1152 | block | The place of the picture is not known, so the sun cannot be placed. | `RenderCommandLine`, `SceneSource` |
| E1153 | block | The time zone "{0}" is not known. | `RenderCommandLine` (--tz) |
| E1154 | block | The latitude or longitude is outside the Earth. | `RenderCommandLine` (--lat, --lon) |
| E1155 | block | The outline of the area crosses or touches itself. | `AoiGeometry.Require` |
| E1156 | block | The picture needs about {0} of memory but only about {1} can be used. | `RenderMemory.Check`, `RenderPipeline.CheckPlan` |
| E1340 | block | The latitude of the site is not known (Plants; nothing is assumed) | `SiteLatitude.Require` |
| E1405 | block | The latitude of the site is not known (Flora; trees, lawns and their seasons) | `Seasons.StateOn` callers: `TreeGenerator`, `BlockPlanner`, `Lawn`, `Planting` |
| I1406 | info | A tree keeps its leaves all year near the equator: the cold-winter calendar does not apply (assumption) | `BlockPlanner` |
| I1407 | info | A tree loses its leaves in the dry months of the rainfall given for a tropical site | `BlockPlanner` |
| W1158 | warn | The moon is {0} degrees below the horizon: it gives no light and the picture is dark. | `SunPlacing.Apply` (--moon) |

## 1170-1189 fix round L (fix agent L)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| I1170 | info | The file name of `terra render export --out` ends in .glb, .gltf, .usda or .usdz and no `--format` was given, so the scene is written in the format the extension names. | `RenderCommandLine` (export), `SceneExporter.ChooseFormat` |

Everything else of this round reused existing codes or has no code: the French number formats and plurals of the existing messages (W900-W913 and I900-I903 of the city module, W1058 of the site report, I1089 and I1090 of the render module) changed only their French text, the terrain operations of the natural-language layer answer with the questions and plans of the codes 1110-1119, and the windows that gained Back and Exit have no message.

## QC-6 fix round (fix agent K): no new code

No message code was added. What changed in existing ones:

- E342 is also raised when the height grid does not cover the area (it used to end in E130 "the area is empty"); the evidence names the grid, its extent and the middle of the area; the hint is neutral (a grid file of the place, a constant offset, or heights as supplied).
- W330 says "expected for these data" instead of "that IGN specifies" (the same text in French).
- E130 is also what `terra estimate` and `terra sensitivity` say for a job without an area (evidence in both languages).
- E101 is also what they say for a job whose sources hold no elevation grid.
- E201 is also what `terra aoi import` and `terra aoi area add --file` say when no model coordinate system is named (`--model-crs`, or a job that names it).

Package check findings (not message codes): P14 (error) a package without a `LICENSE` file; F10 (note) what the bundle of `terra.exe` holds; F11 (error) a native binary inside that bundle.

## 1190-1209 fix round O (fix agent O)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| I1190 | Info | Site data is fetched automatically after the build for the place; the setting `Env.AutoFetch` is on and the internet was allowed | `EnvAutoMessages`, `EnvAutoRun` |
| W1191 | Warn | Site data was not fetched after the build: the model has no known place | `EnvAutoFetch.Decide` |
| W1192 | Warn | The automatic site data fetch stopped with an error; the model is not affected | `EnvAutoRun` |

No other new code: the height conversion (G-03) keeps E342, the download routing keeps E130 and E201, the live preview of the render uses the existing 1080-1099 texts.

## 1260-1279 fix round T (fix agent T, audit QC-10)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| W1260 | Warn | The height grid that was given (or found by name) does not state its height system and the data state none: the converted heights are recorded as heights of an unknown vertical system, never as a country's | `HeightHandling.Apply`, `GeodesyMessages.W1260` |
| E1261 | Block | A download did not finish in time: the server did not answer (a timeout of the HTTP client, which is not a cancel by the person) | `DownloadFailureMessages.E1261`, `TerrainHeights`, `TerrainDownload` |
| E1263 | Block | The answer of the service for a download is not readable (not JSON or XML) or the connection failed, said as a message instead of an error out of the command | `DownloadFailureMessages.E1263`, `TerrainDownload` |

1262 and 1264 to 1279 are reserved.

## 1220-1239 fix round R (fix agent R, audit QC-8)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| W1220 | Warn | The time zone comes from the legal zone boundaries, but a land zone with another clock (another UTC offset on one of four reference days) lies within 3, 8 or 20 km, so the zone may be wrong | `SunSiteResolver`, `EnvSite` |
| W1221 | Warn | The point-cloud file names a coordinate system of its own and a different one was typed (`terra city --crs`): the typed one is used | `FilePointProvider` |
| E1222 | Block | The coordinate system that was typed is not a known code (it used to answer "no coordinate system found") | `FilePointProvider` |
| W1223 | Warn | The local time does not exist at the place that day (the clocks go forward); the moment after the jump is used | `SunPlacing`, the natural-language sun and render plans |
| W1224 | Warn | The local time happens twice that day (the clocks go back); the first one is used | `SunPlacing`, the natural-language sun and render plans |
| E1225 | Block | A render option typed on the command line (`--turbidity`, `--cloud`, `--exposure`, `--elev`, `--north`, `--aspect`, `--azimuth`, `--albedo`) is outside its range | `RenderCommandLine` |

1226 to 1239 are reserved.
## 1210-1219 fix round Q (fix agent Q)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1210 | Block | The tiles use different coordinate systems: A and B (two systems named in the sentence; three or more are listed, second text); reproject them to one system. It was E201, whose text is the one for a file with no system | `PolicyMessages.E1210`, audit rule A-02 |
| E1211 | Block | The climate of the site is not known: no climate class was named and the bundled world map has no land at the place (or the longitude is not known); it is never guessed from the latitude | `PolicyMessages.E1211`, `ClimatePresets.ForZone`, `LawnBuilder`, `SiteLatitude.Climate` (Plants) |
| W1212 | Warn | Tiles A and B leave a gap of n node(s) (m metres) between them: the area there has no data, a solid cannot be closed over it | `PolicyMessages.W1212`, audit rule A-08 (`TileGaps`) |

Everything else of this round reused existing codes: the audit rule A-10 now judges seams of fewer than 2,000 pairs (no new code, the item is a WARN as before), the French output of the derived-geometry verbs and the exit code 2 for usage errors of `materials`, `aoi` and `recent` have no code.

## 1280-1299 fix round U (fix agent U, audit QC-7)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| E1280 | Block | The option given is not an option of the command (the usage of the command follows). It used to be ignored by the commands that read their options by name | `CliUsageMessages.E1280`, `CliOptionCheck`, `CliOptionVocabulary` (written by `tools/fixu/gen_cli_vocab.py`) |
| E1281 | Block | A word that begins with two hyphens was given where a file or folder name belongs (`terra materials bake x --out d` made a folder called `--out`); nothing is created | `CliUsageMessages.E1281`, `MaterialsCommandLine.OutputArg` |
| E1282 | Block | The contour interval is 0 or less, so no line can be drawn; no empty file is written | `CliUsageMessages.E1282`, `terra contours` |

E202 (the tiles use different height systems: two systems named by code and name, or the count and the list when there are more, or no names when the caller has none; the evidence says which tiles carry which system; it used to name two French systems for every user) and E1210 are reused with their own texts: the mosaic and the audit now say E1210 (named coordinate systems) for tiles in different coordinate systems and E202 (named height systems) for different height systems. 1283 to 1299 are free.
