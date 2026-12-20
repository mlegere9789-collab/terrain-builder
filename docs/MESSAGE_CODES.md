# Message codes

Codes of the original 1.0.0 are listed in `docs/recovered_1.0.0`. This file records codes allocated by the rebuild modules.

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
Codes follow the original allocation (see the plan). Ranges: E/W/I 1040-1049 AnyPlace, 1050-1059 Env, 1060-1079 Plants, 1080-1099 Render, 1100-1119 gaps (sun/NL), 1120-1139 audit-fix round, 1203 FIXD gather. Modules whose range was not allocated in the brief take the next free block and record it here.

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

| Range | Module | Notes |
|---|---|---|
| 1040-1049 | AnyPlace | |
| 1050-1059 | Environment data | |
| 1060-1079 | Plants | |
| 1080-1099 | Render | allocated and used, see below |
| 1060-1079 | **Plants (M5)** | allocated and used, see below |
| 1080-1099 | Render | |
| 1100-1109 | **Sun and shadow (M2)** | allocated and used, see below |
| 1110-1119 | gaps (natural-language layer and other) | free for the Intent module |
| 1120-1139 | audit-fix round | |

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
| E1112 | Block | {0} is not available yet: the {1} module is still being built. | {0} n'est pas encore disponible : le module {1} est en cours de construction. |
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

## 1120-1139 audit-fix round (additions of the neutrality, provenance and security fixes)

| Code | Severity | Meaning | Where |
|---|---|---|---|
| I1120 | info | the data are in {crs}; the model is built in that system | `PolicyMessages` |
| E1121 | block | the imagery service address is not on the IGN geoplatform | `ImageryStage.OptionsFor`, `terra imagery` |
| W1122 | warn | a job or preset file asked for online access; it was ignored (a file cannot switch the network on) | `Job.FromForeignJson`, `TerraApi.LoadJob` |
| E1124 | block | the coordinate system of the area is not named, so it cannot be sent to the IGN service | `IgnAccess.TryBox`, `TerrainDownload` |
| E1125 | block | the area is not in metropolitan France, which is all the IGN service covers | `IgnAccess.TryBox`, `TerrainDownload` |

W1044 (online access is off) is also raised by the single network gate (`NetworkGate.Require`) for every request that is refused.
