# Message codes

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
