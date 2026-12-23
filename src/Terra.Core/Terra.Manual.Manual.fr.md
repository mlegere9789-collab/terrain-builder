# Manuel de Terrain Builder {#manual}

Terrain Builder construit un modèle de terrain 3D vérifié dans Rhino 8 à partir de nuages de points LiDAR, de rasters d'altitude et de photos de n'importe quel lieu de la Terre : nommez un lieu ou donnez des coordonnées, et les données gardent leur propre système de coordonnées. Le service IGN LiDAR HD de la France est un fournisseur de données facultatif parmi d'autres ; tout fonctionne aussi hors ligne avec les fichiers que vous fournissez. Chaque modèle est accompagné d'un rapport qui indique, chiffres à l'appui, ce qui est exact et ce qui est interpolé. Utilisez la zone de recherche ci-dessus pour trouver un sujet ; appuyez sur F1 dans une page de l'assistant pour ouvrir la section correspondante.

## Commencer ici {#start-here}

Vous découvrez Terrain Builder ? Le guide facile est le fichier `START_HERE.fr.md` (anglais : `START_HERE.md`), en haut du dossier du paquet et à la racine des paquets `.yak` et `.rhi`. Il est écrit pour quelqu'un qui n'a jamais utilisé le plug-in, et il se termine par ce que les testeurs doivent renvoyer. En cinq lignes :

1. Installez le plug-in (Gestionnaire de paquets, le fichier `.rhi`, ou `_PlugInManager` avec `TerrainBuilder.rhp`), redémarrez Rhino, puis tapez `TerrainAbout`. Si une version s'affiche, le plug-in s'est chargé ; sinon, voir `docs/APP_CONTROL.md` et l'étape CO-20 de `docs/RHINO_VERIFICATION.md`.
2. Lancez `TerrainSelfTest`, puis `TerrainTutorial` : tous deux fonctionnent hors ligne.
3. Lancez `Terrain` et construisez un terrain à partir des données de votre propre lieu, n'importe où sur Terre.
4. Chaque message a un code (E, W ou I et un nombre) ; voir *Dépannage* plus bas.
5. Sachez que le côté Rhino du plug-in a été écrit sans exécuter Rhino : les testeurs sont les premiers à l'exécuter, et `docs/RHINO_VERIFICATION.md` liste ce qu'il faut vérifier.

## Démarrage rapide {#quick-start}

**Où est-il ?** Terrain Builder ajoute un panneau ancrable à Rhino 8 : ouvrez le menu **Panneaux** et choisissez **Terrain Builder** (ou faites un clic droit sur l'onglet d'un panneau). La commande `TerrainPanel` ouvre le même panneau et la commande `Terrain` ouvre l'assistant guidé (une fenêtre). Voir *Le panneau Terrain Builder* ci-dessous.

1. Lancez la commande `Terrain`. L'assistant s'ouvre sur l'**écran rapide** (Alt+0) : trois cartes et un grand bouton **Construire**. *1 Vos données* : *Ajouter un dossier...* ou *Ajouter des fichiers...* (ou déposez-les n'importe où) ; une ligne dit comment le contrôle s'est passé (*Les 24 contrôles sont réussis*, ou *3 remarques - à examiner*). *2 Votre zone* : la carte montre vos dalles. Une seule dalle d'au plus 4 millions de nœuds (1 km x 1 km à 0,5 m) est choisie pour vous ; pour plus grand, ou plusieurs dalles, aucune zone n'est devinée : la carte dit *Vos données couvrent 14 kilomètres carrés. Choisissez votre site : sélectionnez un contour dans Rhino, dessinez sur la carte ou utilisez une dalle entière.*, la carte est centrée sur les données et Construire est grisé (avec cette raison) tant que vous n'avez pas choisi. *Utiliser toutes les données* reste disponible comme bouton explicite. *Choisir le contour du site dans Rhino* masque la fenêtre pour choisir une courbe fermée, une surface ou tracer un rectangle ; *Tracer sur la carte* permet de glisser une forme. *3 Que voulez-vous ?* : Surface de terrain ou Bloc solide pour l'impression 3D, Avec courbes de niveau, Ajouter les photos, et un niveau de détail (Rapide, Équilibré, Exact) décrit en termes de précision (« La surface reste à moins de 5 cm de vos données. Environ 31 000 faces, environ 2 secondes. »).
2. Appuyez sur **Aperçu** pour un maillage grossier rapide dans la vue Rhino, puis sur **Construire**. Une fiche donne le résultat en mots (« Vérifié : correspond exactement à vos données ») et propose le rapport et *Et maintenant ?* (courbes de niveau, une coupe, export pour l'impression 3D, enregistrer les réglages comme préréglage).
3. **Personnaliser...** mène aux trois étapes : **1 Données et zone** (Alt+1), **2 Modèle** (Alt+2), **3 Construire** (Alt+3). Voir *L'assistant* ci-dessous. Rien n'est à saisir : les extras facultatifs sont des listes et des boutons.
4. Un BLOCAGE du contrôle doit être corrigé ; les remarques (avertissements) sont acceptées par une seule question à la construction, ou une par une dans la liste du contrôle.

Pour voir l'ensemble fonctionner, lancez `TerrainTutorial` : il demande quel exemple construire (Entrée prend le premier) et construit pas à pas un solide d'environ 100 m à partir des données livrées avec le module. Deux exemples sont **synthétiques** (un terrain et trois bâtiments inventés, aucun lieu réel, dans un fuseau UTM de l'hémisphère sud et sur une grille conique d'Albers, tous deux en mètres) et marchent où que vous soyez. Si le dossier `tutorial` livré est introuvable (par exemple quand seul le `.rhp` a été copié), les mêmes données sont prises dans la copie contenue dans le module.

## L'assistant {#wizard-screens}

**Niveaux.** La liste *Niveau* de l'en-tête règle ce qui est affiché : **Débutant** (l'écran rapide seul, avec le lien *Personnaliser...*), **Standard** (l'écran rapide et les trois étapes) et **Expert** (tout ouvert, avec la recherche en avant). Le choix est mémorisé (réglage du module `wizardLevel`) ; une première utilisation commence en Débutant. Tous les réglages restent accessibles à tous les niveaux par la recherche.

**Recherche.** La zone de l'en-tête (Alt+F, ou le lien *Chercher un réglage* en Débutant) trouve l'un des {{count.settings}} réglages en français ou en anglais, avec ou sans accents (« ombrage », « hillshade », « courbe », « photo », « base », « exag »). Choisissez un résultat : l'assistant va à son étape, ouvre sa section et le groupe *Plus d'options* qui l'entoure, fait défiler jusqu'au contrôle et lui donne le focus. *Afficher tous les réglages en liste* ouvre la liste de tous les réglages avec un filtre.

**Étape 1, Données et zone (Alt+1).** À gauche : la liste des fichiers, *Ajouter un dossier...*, *Ajouter des fichiers...*, un résumé simple et le contrôle en UNE ligne (*Les 24 contrôles sont réussis* ou *N remarques - à examiner*) : *Examiner* ouvre la liste des contrôles, où une remarque peut être acceptée, corrigée (quand une correction existe) ou lue en mots simples, et *Tout accepter et continuer* enregistre toutes les remarques comme acceptées. À droite : la carte des dalles (glissez une forme ; tirez les coins ; la molette zoome, le glisser à droite déplace) et la liste *Zone* : **Toutes les données** (par défaut), Toute la dalle sélectionnée, Tracer sur la carte, Depuis une courbe ou une surface Rhino, Depuis un fichier (shapefile, GeoJSON), Une zone enregistrée ; *Enregistrer cette zone...* ne demande un nom que si vous choisissez d'enregistrer. Avec des données et sans zone, toutes les données sont choisies ; une zone en dehors de toutes les dalles est signalée (« Cette zone est en dehors de vos données ») et la carte s'ajuste toujours aux données. Dessous : **Extras facultatifs** (une ligne quand c'est fermé : *Aucun extra*, ou « 1 zone supplémentaire, 2 zones de détail ») : zones supplémentaires, zones de détail, régions à détail local, coupes et lignes de rupture, chacun ajouté par une liste (tracer sur la carte ou choisir une courbe Rhino ; une coupe par deux clics sur la carte) et retiré par le bouton *Retirer* de son entrée. **Les zones de détail et les régions à détail local** prennent un niveau de détail au lieu d'une erreur saisie : **Fin** = la moitié de l'erreur e du modèle, **Plus fin** = un cinquième, **Le plus fin** = un dixième, jamais sous 5 mm (pour e = 0,05 m : 25 mm, 10 mm, 5 mm). **Valeurs exactes (facultatif)** contient les coordonnées saisies des coins, la forme, la recherche de position, les points de coupe saisis et les réglages de zone ; rien ne s'y impose pour construire. Puis *Photos*, *Contrôle et réparation* et les options de lecture, repliés.

**Étape 2, Modèle (Alt+2).** Trois sections : *Surface (niveau de détail)*, *Solide (base, coque, dalles)* et *Style (couleurs, courbes de niveau)*. Chacune montre d'abord ses réglages courants puis un bloc *Plus d'options* avec le reste, découpé en groupes (les {{count.style}} réglages de Style sont groupés en Couleurs et ombrage, Eau, Photos sur le modèle, Courbes de niveau, Points cotés, etc.). Les libellés sont en langage simple ; le nom technique est dans l'info-bulle. *Modifier le dégradé...* (palette de couleurs), le profil d'imprimante, les dalles, les étiquettes et les produits dérivés sont tous ici.

**Étape 3, Construire (Alt+3).** Les réglages qui diffèrent de ceux recommandés en mots simples (*3 réglages diffèrent de ceux recommandés*, avec *Remettre les valeurs recommandées*), l'estimation, les options de vérification et de rapport, *Construire* et *Aperçu*, puis les sections export et vitesse.

**L'écran rapide en détail.** *Niveau de détail* : **Rapide** (maillage adaptatif avec e quatre fois celui d'Équilibré, au plus 2 m), **Équilibré** (e vaut un dixième du pas des nœuds, augmenté pour les grands reliefs, de 2 cm à 50 cm), **Exact** (chaque point de données est un sommet de la surface). La phrase dessous donne la précision, puis les faces, le temps et la mémoire de la construction. Si l'estimation est trop grosse (orange au-delà de 2 millions de faces ou 2 minutes ; rouge au-delà de 10 millions de faces, 10 minutes ou du budget mémoire), une ligne le dit (« Cela ferait environ 9 000 000 faces et prendrait environ 4 minutes ») avec deux boutons : *Choisir une zone plus petite* (la zone est réduite autour de son centre pour viser environ un million de faces) et *Baisser le niveau de détail*. Le garde-fou regarde aussi la taille de la zone : orange au-delà de 16 millions de nœuds, rouge au-delà de 25 millions (toute la mosaïque de 14 km² d'un vrai dossier d'export fait 60 millions). **Un garde-fou rouge grise Construire** (un orange avertit seulement), et la phrase dit à quoi se rapporte l'estimation (*Cette estimation concerne toutes vos données : 5 km x 3 km (15 km²).*). **Les endroits sans données** (trous dans les dalles, dalles manquantes) sont comptés dans votre zone avant la construction : s'il n'y en a pas, rien ne change ; pour de petits trous (moins de 5 % des nœuds et aucun trou de plus de 2 % de la zone) ils sont comblés par interpolation (`Surface.Nodata=Idw`, avec la distance maximale de comblement portée jusqu'au trou le plus profond), les nœuds comblés sont marqués et affichés sur leur propre calque *Filled (not data)*, et l'écran et la carte de résultat le disent (*1,3 % de votre zone n'avait pas de données. Elle a été comblée par interpolation et est affichée sur son propre calque.*) ; pour de grands trous (une dalle manquante) aucun terrain n'est inventé : Construire est grisé et la carte propose *Choisir une zone plus petite* (le plus grand rectangle de données sans aucun trou) et *Garder les trous (grille exacte)* (le détail devient Exact et les trous restent des trous ; un solide ne peut pas être fermé sur des trous). *Aperçu* affiche un maillage grossier de la zone choisie dans la vue. Sous le bouton Construire, une raison est écrite chaque fois qu'il est grisé (« Ajoutez d'abord vos données »). *Nouveau ici ?* Au premier lancement sans données, une carte propose le site d'exemple (`TerrainTutorial`).

**Après une construction**, la fiche de résultat montre un badge en mots et en couleur (*Vérifié : correspond exactement à vos données* / *Vérifié : à moins de 5 cm de vos données*, *Construit, mais N contrôles à examiner*, *Non vérifié*), une ligne (faces, surface, temps), *Ouvrir le rapport*, *Et maintenant ?* et les dix contrôles sous *Afficher les dix contrôles*.

**Jamais figé.** La lecture et le contrôle des dalles, les estimations et le plan rapide s'exécutent en arrière-plan : une barre dit ce qui se passe (« Lecture de 14 dalles... 6 sur 14 »), *Annuler* l'arrête aussitôt au fichier suivant, et les boutons qui ont besoin du résultat (Construire, Aperçu) sont grisés avec la raison (« Vos données sont en cours de contrôle... ») jusqu'à ce qu'il soit prêt. Un résultat qui arrive après un changement de fichiers ou de choix est ignoré.

**Clavier.** Alt+0 écran rapide, Alt+1 à Alt+3 les étapes, Alt+F recherche, Alt+Gauche / Alt+Droite précédent et suivant, F1 aide de l'écran courant, Échap ou *Quitter* ferme (en demandant avant d'abandonner les modifications). Entrée ne lance jamais la construction.

## Le panneau Terrain Builder {#panel}

Le panneau est la vue « expert » compacte pour le travail répété ; l'assistant (`Terrain`) est la vue guidée pour une première construction. Ouvrez-le de trois façons : le menu **Panneaux**, puis **Terrain Builder** ; la commande `TerrainPanel` ; ou la commande `Terrain` (l'assistant, qui indique aussi où se trouve le panneau la première fois). Il s'ancre, flotte et se redimensionne comme tout panneau Rhino, suit le thème clair ou sombre de Rhino et la taille du texte de `TerrainSettings` (TextSize), et chaque bouton a une info-bulle et un raccourci Alt+lettre (Tab passe d'un bouton à l'autre).

- **Terrain actuel** (en haut) : le badge de vérification en mots et en couleur (VÉRIFIÉ, NON VÉRIFIÉ, VÉRIFICATION ÉCHOUÉE), le nom, le mode, l'erreur maximale, l'exagération, les 12 premiers caractères de l'empreinte de la géométrie, le nombre de faces et la surface en plan du terrain du document actif. Il montre le terrain sélectionné, sinon la dernière construction, et se met à jour après une construction, une sélection, une annulation ou n'importe quelle commande. Il ne lit que le texte enregistré sur les objets ; rien n'est mesuré.
- **Une seule porte d'entrée** : sept grands boutons (*Assistant Terrain*, *Mettre à jour*, *Vérifier*, *Rapport du site*, *Exporter*, *Dites-le avec des mots* (`TerrainDo`), *Aide*) ; toutes les autres commandes sont sous la section repliée *Plus d'outils*.
- **Que voulez-vous faire ?** Sous les boutons, deux listes déroulantes choisissent pour vous : *Type de travail* (Guidé, Construction, Inspection, Ville (bâtiments), Matériaux et ciel, Arbres, pelouses et jardin, Personnes et animaux, Soleil et ombres, Données et rapport du site, Images et scènes 3D, Sortie, Avec des mots, Données, Outils), puis *Outil* en mots simples. Une phrase sous les listes dit ce que fait l'outil ; **Lancer** le démarre. Rien ne change dans le modèle avant que vous confirmiez dans la fenêtre de l'outil. Les mêmes deux listes apparaissent à la fin de l'assistant (*Ajouter à votre terrain*) : après une construction, vous ajoutez des bâtiments, des arbres, des personnes, le soleil, un rapport ou une image sans quitter le guide.
- **Boutons** : *Assistant Terrain...* (`Terrain`) ; Construction (`TerrainBuild`, `TerrainUpdate`, `TerrainVerify`, `TerrainRedetail`) ; Inspection (`TerrainContours`, `TerrainSection`, `TerrainProbe`) ; Ville (`TerrainCity`, `TerrainCityUpdate`, `TerrainCityEdit`, `TerrainCityExport`, `TerrainCityReport`) ; Matériaux et ciel (`TerrainMaterial`, `TerrainSky`) ; Arbres, pelouses et jardin (`TerrainTree`, `TerrainLawn`, `TerrainGarden`, `TerrainFloraEdit`, `TerrainGardenSchedule`) ; Personnes et animaux (`TerrainFigure`, `TerrainCrowd`, `TerrainFigureEdit`) ; Soleil et ombres (`TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`) ; Données du site (`TerrainReport`, `TerrainEnvCache`) ; Images et scènes 3D (`TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView`) ; Sortie (`TerrainExport`) ; Avec des mots (`TerrainDo`) ; Données (`TerrainDownload`, `TerrainLocate`, `TerrainProviders`) ; Outils (`TerrainSettings`, `TerrainSelfTest`). Chacun lance la commande exactement comme si vous l'aviez saisie.
- **Retour et Quitter partout.** Chaque fenêtre de Terrain Builder, y compris celles d'une seule page (la fenêtre des matériaux, la liste des réglages, la recherche de lieu, l'éditeur de rampe de couleurs et la fiche de résultat), a un bouton **Retour** (fermer cette fenêtre, revenir là d'où vous venez, rien n'est perdu) et un bouton **Quitter** (quitter tout l'outil). Les longues fenêtres défilent et peuvent être redimensionnées.
- **Réglages rapides** : erreur maximale, solide activé ou non, base du solide, exagération, intervalle des courbes de niveau et type de sortie, les mêmes éditeurs que la fenêtre *Afficher tous les réglages en liste* de l'assistant. *Appliquer* les enregistre comme valeurs par défaut de la prochaine construction, exactement comme `TerrainSet`.
- **Un bouton de barre d'outils** (facultatif) : dans Rhino, Outils > Disposition des barres d'outils, créez un bouton et donnez-lui la macro `! _TerrainPanel` (ou `! _Terrain` pour l'assistant).

## N'importe quel lieu de la Terre {#any-place}

Terrain Builder fonctionne pour tout lieu qui a des données d'altitude ou de LiDAR : rien n'y est lié à un seul pays. Vous dites **où**, le module vous dit quelles données y sont publiées, vous les récupérez (ou vous chargez vos propres fichiers), et chaque rapport porte la mention et la licence des données réellement utilisées.

**Dire où.** Dans le panneau, la case *Où ?* en haut (ou la commande `TerrainLocate`) comprend, sans internet :

| Vous tapez | Exemple |
|---|---|
| Un lieu et son pays | `Utrecht, Pays-Bas` - `Valparaíso, Chili` - `Nairobi, Kenya` - `Kyoto, Japon` - `Berne, Suisse` - `Austin, États-Unis` |
| Latitude et longitude, décimales ou avec N S E W (ou O pour l'ouest) | `52.0907, 5.1214` - `33.0472 S 71.6127 O` - `N35.0116 E135.7681` |
| Degrés, minutes, secondes | `35°0'41.76"N 135°46'5.16"E` |
| UTM | `31U 500000 5770000` - `UTM 19 sud 263000 6370000` |
| MGRS | `18S UJ 23387 07396` |
| Un code Plus (Open Location Code) | `8FVC9G8F+6X` - ou court, avec un lieu : `9G8F+6X Zurich` |
| Un lien de carte ou `EPSG:code x y` | `https://www.openstreetmap.org/#map=16/-1.2921/36.8219` - `EPSG:28992 155000 463000` |

Une simple paire de nombres est toujours lue comme latitude et longitude ; de grands nombres projetés ne sont jamais supposés appartenir à un pays (la case *Aller* de l'assistant et `TerrainProbe` lisent une paire de mètres dans le système de coordonnées du modèle, et disent lequel). **Lettres UTM :** après le numéro de zone, `N` est l'hémisphère nord ; `S` est l'hémisphère sud quand le mot UTM est écrit (`UTM 53S`), mais c'est aussi le nom d'une bande de latitude (32 à 40 degrés nord) : sans le mot, le module vérifie quelle lecture donne un northing possible et, si les deux conviennent, vous demande d'écrire le mot (`UTM 53 south ...`, `UTM 53 north ...`). Toute autre lettre (`31U`, `19H`) est une bande de latitude, vérifiée avec la position. La liste intégrée contient environ 7 millions de lieux (centre-ville, à un kilomètre près). Une position que vous tapez (coordonnées, UTM, MGRS, code Plus, lien de carte) reçoit aussi le lieu habité le plus proche, hors ligne : `Lieu habité le plus proche : à 2,1 km au SO de Rutland, Massachusetts` (la direction est celle de votre point vu depuis le lieu ; le plus proche par la distance, jamais par la taille ; à plus de 500 km de tout lieu habité, en mer par exemple, la ligne dit `aucun à moins de 500 km`) ; `terra place --near "42.37, -71.95" [--within 500]` l'écrit en ligne de commande. Un nom absent de la liste peut être cherché en ligne (OpenStreetMap Nominatim) seulement si vous cochez *Recherche de lieu en ligne* ; le texte tapé est la seule chose envoyée. Le résultat dit ce qui a été compris et avec quelle précision.

**Ce que vous voyez.** Le pays, le fuseau de carte et, pour chaque type de données (nuages de points LiDAR, altitudes, bâtiments, images), les fournisseurs listés pour le lieu : pour un lieu aux États-Unis, le portail officiel de son État ou territoire d'abord, puis les fournisseurs nationaux, puis les fournisseurs mondiaux comme Copernicus GLO-30 ; chaque ligne dit si le plug-in trouve lui-même les dalles (*automatique*) ou ouvre seulement une page web. Un bloc *Autres données pour ce lieu* liste des pages web sur les inondations, les limites, les sols et des données semblables. Un fournisseur marqué *page web* n'a pas d'interface automatique : ouvrez sa page, téléchargez les fichiers de votre zone et ajoutez-les avec *Ajouter des fichiers*. Un fournisseur marqué *clé* demande un compte ou une clé gratuits. La liste est intégrée au module (`TerrainProviders` l'affiche) et les lieux où elle a été essayée sont dans `ANYPLACE_COVERAGE.md`, dans le dossier `docs` du paquet.

**Chercher et télécharger.** `TerrainProviders` (bouton *Chercher des données...*) demande au fournisseur choisi quelles dalles couvrent votre zone (*Chercher*), montre combien et de quelle taille, et les télécharge après confirmation (*Télécharger*). Cette étape utilise internet et ne fonctionne que si *Données en ligne* est activé (désactivé par défaut) ; la liste complète de tout ce qui peut utiliser internet se trouve dans le chapitre Dépannage et dans `TerrainAbout`. Les téléchargements sont en https uniquement, espacés, reprenables, vérifiés contre l'empreinte publiée quand il y en a une (un fichier qui échoue est supprimé), et chaque fichier reçoit à côté un `.provenance.json` avec son fournisseur, sa mention, sa licence, son adresse et son SHA-256. La mention écrite dans vos rapports est lue dans ces fichiers ; elle n'est jamais remplie avec le fournisseur d'un autre pays. Si la mention n'est pas enregistrée, les rapports le disent et le point d'audit A-16 avertit.

**Systèmes de coordonnées.** Il n'y a ni pays ni projection par défaut. Le système du modèle est, dans cet ordre : celui que vous nommez (`Place.Crs`), celui qu'indiquent vos données, ou, seulement si vous la cochez, le *fuseau de carte automatique* du lieu : le fuseau UTM du centre de la zone (avec les exceptions de la Norvège et du Svalbard, et la grille polaire au-delà de 84 N et 80 S). Sans l'un de ces choix le module s'arrête avec l'erreur **E201** et le dit. Une zone qui franchit le méridien 180 ou qui dépasse son fuseau reçoit un avertissement. Les rasters géographiques (comme les dalles Copernicus en degrés) sont rééchantillonnés dans le fuseau UTM du lieu.

**Limites, honnêtement.** Les adresses des fournisseurs viennent de leur propre documentation ; le champ `checked` de chaque fiche dit si l'adresse a réellement été appelée lors de l'établissement de la liste, et la première recherche montre la vraie réponse du service. Un service peut changer ou disparaître, la zone de couverture d'un fournisseur est un rectangle, et certaines données demandent un compte. Les pages web et les portails nationaux de nombreux pays ne peuvent pas être pilotés automatiquement.

**Installer et mettre à jour.** Terrain Builder est un paquet Rhino. Rhino 8 ouvert : lancez `_PackageManager`, cherchez *Terrain Builder* et installez ; ou en ligne de commande `yak install terrain-builder` ; ou double-cliquez le fichier `.rhi` ; ou `terra package install terrain-builder-<version>-rh8_0-any.yak`, qui le décompresse dans votre propre dossier de paquets et supprime les versions plus anciennes (`terra package uninstall` le retire). Redémarrez ensuite Rhino. Le paquet contient les versions .NET Framework et .NET, il fonctionne donc avec les deux environnements d'exécution de Rhino 8.

## Données {#data}

Les fichiers sont reconnus par leur contenu, jamais par leur extension (certaines livraisons n'en ont pas, comme les dalles IGN LiDAR HD de la France). Entrées prises en charge :

- **GeoTIFF et BigTIFF** d'altitude (Float16/32/64, Int8/16/32, UInt8/16/32 ; bandes ou tuiles ; non compressé, deflate, LZW, PackBits, avec ou sans prédicteur ; échelle et décalage ; COG), grilles ASCII Esri, grilles XYZ, rasters Esri BIL/FLT et ENVI (avec leur .hdr), grilles Surfer, dalles SRTM HGT et rasters Erdas IMG (voir Formats d'entrée).
- **Nuages de points** : LAS 1.0 à 1.4 (formats de point 0 à 10), LAZ, COPC.LAZ, PLY, PCD, E57 et texte délimité (XYZ, CSV, TXT, PTS), lus par zone et par classe (sol 2, points virtuels 66 et eau 9 par défaut).
- **Archives ZIP** et dossiers, parcourus récursivement. Les archives sont extraites en sécurité (pas d'échappement de chemin, limite de taux de compression, contrôle de somme).

**Chaque fichier ajouté a une ligne.** Après *Ajouter des fichiers* ou *Ajouter un dossier*, la liste des données montre une ligne par fichier avec un état clair : *OK*, *Il faut un système de coordonnées*, *Illisible : la raison en une phrase* (avec ce qu'il faut faire juste en dessous), ou *Ignoré : pas des altitudes* pour les fichiers qui accompagnent les données d'une livraison (carte des contours de dalles LiDAR, éléments d'un shapefile, notes, métadonnées, rapport, tableau). La phrase au-dessus de la liste est comptée à partir des lignes. Un dossier qui ne contient que des couches de carte le dit et propose *Chercher des données pour mon lieu...*. *Détails de la vérification* liste les mêmes fichiers avant même que l'audit complet ait tourné.

**Un nuage de points ou un raster sans système de coordonnées** n'est pas une impasse : *Choisir le système de coordonnées...* (ou *Le même pour tous les fichiers*), recherche par nom, code EPSG, pays, État ou fuseau, unité indiquée ; *Proposer d'après les données* propose cinq systèmes à confirmer (rien n'est appliqué avant *Utiliser ce système*). L'unité des altitudes se choisit à part (par défaut celle du système horizontal) et aucune altitude n'est convertie sans que l'audit (ligne A-03) et le rapport le disent. En ligne de commande : `terra audit` et `terra build` avec `--crs EPSG:2249 --vertical-unit usft` ; `terra crs suggest <fichiers> --place "lat, lon"`.
- **Photos et orthophotos** : JPEG, PNG, BMP, GIF, TIFF, JPEG 2000, avec leur fichier de calage ou les balises GeoTIFF, un rectangle saisi, trois ou quatre points d'appui, ou l'option « cette photo couvre exactement la zone choisie ».

Le géoréférencement est lu à l'intérieur de chaque fichier. Le nom du fichier et le fichier .json ne servent qu'à recouper ; s'ils contredisent le fichier, la construction est bloquée (E203).

**Pas encore de données ? N'importe où sur Terre.** Les cartes de données de l'assistant (l'écran rapide et l'étape Données) ont un bouton *Chercher des données pour mon lieu...* : tapez une ville, un pays ou des coordonnées, appuyez sur *Aller* puis sur *Centrer la zone ici*, puis sur *Afficher les données de ce lieu* pour lister les données d'altitude, de LiDAR, de bâtiments et d'images publiées pour ce lieu (la commande `TerrainProviders`) ; la case Données en ligne à côté permet à la recherche et aux téléchargements de fonctionner et dit ce qui est envoyé (seulement le rectangle de votre zone, arrondi, à l'hôte du fournisseur que vous choisissez ; jamais vos fichiers ni votre modèle). Le bouton IGN France n'apparaît que si votre zone est en France métropolitaine.

L'*assistant de téléchargement IGN* (France seulement, facultatif, jamais automatique) liste les dalles qui couvrent votre zone d'après l'index des dalles de l'IGN, les télécharge (contrôle de la somme publiée quand le service en fournit une ; le service IGN actuel n'en publie pas : le SHA-256 est enregistré et W606 s'affiche), reprend les téléchargements interrompus et limite son débit de requêtes. Tout fonctionne hors ligne sans lui.

**Imagerie IGN** (facultative, désactivée par défaut) : cochez *Imagerie IGN* dans la partie Photos de la page Données (ou réglez `Texture.IgnImagery`, ou `terra build job.terrajob --ign-imagery`) et la construction demande au service d'orthophotographies de la Géoplateforme de l'IGN (`data.geopf.fr`, couche WMS `ORTHOIMAGERY.ORTHOPHOTOS`, Lambert-93) votre zone à `Texture.ImageryResolution` mètres par pixel (0,05 à 10, 0,5 par défaut ; les images sources font 0,2 m). Les grandes zones sont découpées en plusieurs requêtes, espacées d'une seconde comme l'exige le service ; chaque réponse est conservée dans un dossier de cache (`Texture.ImageryCacheDir`) avec sa somme SHA-256, de sorte que la construction suivante, et toute construction avec `Texture.ImageryOffline`, n'a pas besoin du réseau. Les images sont drapées exactement comme une photo de votre cru, avec un fichier de calage. Seules les adresses https sont utilisées, Échap annule, et la mention « IGN - BD ORTHO (Geoplateforme) » avec la Licence Ouverte / Etalab 2.0 figure dans le rapport, dans les en-têtes d'export et dans le fichier associé à chaque image. `TerrainDownload` (choix Imagery) et `terra imagery --bbox xmin,ymin,xmax,ymax --out dossier` (aussi `terra download --product imagery`) récupèrent les images sans construire. La couche se change avec `Texture.ImageryLayer` (par exemple `ORTHOIMAGERY.ORTHOPHOTOS.IRC`).

Les sources récentes et favorites sont listées en haut de la page Données.

**Charger un dossier de livraison (l'exemple de l'export IGN LiDAR HD, France).** La livraison de l'IGN est un dossier par dalle, contenant la dalle (un GeoTIFF SANS extension, nommé comme `LHD_FXX_1057_6307_MNT_O_0M50_LAMB93_IGN69`) et un fichier `.json` du même nom suivi de `.json`. Appuyez sur *Ajouter un dossier...* (le premier bouton, en gras) et choisissez le dossier principal : il est parcouru avec tous ses sous-dossiers, quelle que soit leur profondeur, et chaque fichier est reconnu par son contenu. Dans *Ajouter des fichiers...* le premier type de fichier est *Tous les fichiers*, de sorte que les dalles sans extension sont listées ; les autres types (*LiDAR / MNT (types connus)*, *Photos*, *Archives (.zip)*) servent seulement à restreindre la liste. Le glisser-déposer de fichiers, de dossiers ou d'archives ZIP sur la page fonctionne aussi.

**Ce que dit la page.** Elle décrit ce que vous avez chargé en phrases simples, jamais en JSON brut : par exemple « 14 dalles d'altitude (IGN MNT, grille de 0,5 m, Lambert-93), 55,9 millions de points, tout est en ordre », et pour la dalle choisie « Dalle 1057-6307 | IGN MNT | 0,5 m | acquise du 2021-06-27 au 2021-08-10 | capteur RIEGL VQ-780 II-S | édition 2025-06-20 | 46 313 875 points », avec la mission, les systèmes de coordonnées et d'altitude et la façon dont la classification a été faite. Le fichier de métadonnées est lu pour vous (son champ `metadata` contient un second document JSON ; les entrées absentes sont simplement omises). Un fichier inutilisable a sa propre ligne : son nom, une raison claire et la marche à suivre (le copier de nouveau, le laisser de côté, l'exporter en GeoTIFF...). L'inventaire technique est dans la section repliée *Détails techniques de ce qui a été trouvé*.

Chaque fichier de la liste porte un statut issu de son ouverture et de sa mesure (géoréférencement, pas de la grille, données manquantes, plage de valeurs), pas de son nom : PASS (OK), WARN (À VÉRIFIER, avec la raison), BLOCK (BLOQUÉ) ou INFO. Pendant qu'un gros ZIP est lu et extrait, la page affiche une barre de progression et un bouton *Annuler* ; ce qui était déjà lu reste dans la liste.

## Formats d'entrée {#input-formats}

Chaque format est reconnu par son contenu. La surface vient d'un raster (grille exacte ou TIN adaptatif) ou directement des points (TIN du nuage de points) ; courbes de niveau, coupes, étiquettes et exports suivent l'une ou l'autre.

| Type | Formats | Remarques |
|---|---|---|
| Rasters d'altitude | GeoTIFF, BigTIFF, COG ; ASCII Esri ; grille XYZ ; Esri BIL/FLT et ENVI (fichier de données plus `.hdr`) ; Surfer DSAA, DSBB, DSRB ; Erdas IMG ; JPEG 2000 (JP2, J2K) ; SRTM HGT | Le fichier de données BIL/FLT/ENVI n'a pas de signature : il est reconnu par l'en-tête voisin. Un raster en degrés (HGT) ou à cellules rectangulaires est rééchantillonné en cellules métriques carrées (W804) ; `Input.RegridStep` et `Input.RegridCrs` fixent la cellule et le système. |
| Nuages de points | LAS 1.0-1.4 formats 0-10, LAZ, COPC.LAZ, PLY (ascii, binaire petit ou grand boutiste), PCD (ascii, binaire, binary_compressed), E57, texte (XYZ, CSV, TXT, PTS) | Filtre de classes : sol 2, virtuels 66, eau 9 par défaut (`Points.Classes`). Un fichier sans classification reçoit la classe `Input.ClasslessAs` (2) et un avertissement (W801). |

JPEG 2000 rasters (JP2, J2K, J2C): a raster in JPEG 2000 is read by a decoder written for the standard (ISO/IEC 15444-1) that runs inside the plug-in, with no extra program: reversible and irreversible wavelets, tiles, quality layers, any progression order, signed and unsigned samples of 1 to 28 bits. Only the part of the file that the area needs is decoded, so a raster of billions of cells works with an area of a few hundred metres; with no area chosen it is read as an overview at a lower detail and the audit says so. The position and the coordinate system come from the file (GeoJP2 or GMLJP2 box) or from the files beside it (world file, `.prj`, `.aux.xml`, the `.xml` metadata); the no-data value, the unit of the heights and a scale and offset come only from what those files state, and the audit says when one is not stated. A raster whose values are classes (a palette, a table of a few classes) is refused with "This raster looks like classes, not heights". Whole-number heights give a warning that the terrain will have steps of one unit.

Dispositions GeoTIFF : compression aucune, deflate, LZW, PackBits, ZSTD, LERC (versions 1 à 6, flottants sans perte compris, avec ou sans enveloppe deflate ou zstd) et JPEG (8 et 12 bits, sans perte, ancien style) ; prédicteurs 2 et 3 ; un nombre quelconque de bandes. Un fichier multibande donne la bande d'altitude nommée par sa description (elevation, height, DTM, DEM, MNT...) ou sinon la bande 1 ; `Input.Band` en choisit une autre (0 = automatique), et chaque bande garde son échelle et son décalage. Un GeoTIFF dont la transformation est tournée ou cisaillée est remis nord en haut sur le réseau de nœuds : exactement pour les quarts de tour et les symétries, sinon par interpolation bilinéaire dont l'erreur vaut au plus M x pas^2 / 4 pour une surface dont les dérivées secondes sont au plus M (nulle pour un plan) ; l'audit le signale (W804). Les couches d'un IMG Erdas stockées dans un fichier de débordement (`.ige`) sont lues quand le `.ige` est à côté du `.img`. Le JPEG avec perte (et le LERC écrit avec une erreur maximale) modifie les altitudes de cette perte : utilisez une compression sans perte pour un levé.

Système de coordonnées : lu dans le fichier (clés GeoTIFF, clés ou WKT LAS, `.prj`, map info ENVI, informations cartographiques Erdas, coordinateMetadata E57, commentaire PLY). Un fichier qui n'en donne aucun prend le système que vous donnez au modèle (`Place.Crs`) ; sans système nommé, la construction s'arrête avec E201 et rien n'est supposé. Les nuages texte se lisent avec `Input.TextDelimiter`, `Input.TextColumns` (par exemple `x,y,z,intensity,class`), `Input.TextHeader` et `Input.TextSkipLines` ; par défaut le séparateur, une ligne d'en-tête et les ordres de colonnes usuels sont détectés. Plusieurs fichiers de formats différents peuvent être mélangés dans un travail ; les dalles d'un même terrain partagent un produit (MNT, MNS ou MNH, T-04) et une source peut être déclarée MNS ou MNH dans le travail.

## Audit {#audit}

L'audit contrôle chaque dalle avant toute construction : format, système de coordonnées, type de raster, valeurs absentes, grille des dalles, recouvrements, raccords, système altimétrique, dates d'acquisition, recensement des classes du nuage de points, estimations de mémoire et de faces. Les résultats sont OK, INFO, AVERTISSEMENT ou BLOCAGE, chacun avec sa preuve et une correction proposée. La fiche d'audit peut être exportée en HTML et en PDF pour le dossier du projet.

**Lire la page.** Chacun des 24 contrôles (A-01 à A-24) est une ligne avec une phrase simple (le contrôle A-06 a une seconde ligne, A-06b, pour le type de produit, si bien qu'une liste de lignes peut en montrer 25 ; le nombre de contrôles est 24) sur ce qu'il a trouvé (« Les altitudes concordent aux jonctions entre dalles. ») ; cliquez sur une ligne pour voir ce que vérifie le contrôle et sa preuve technique (chiffres, noms de fichiers). Si rien n'est un avertissement ou un problème, une seule ligne dit « Les 24 contrôles sont réussis » au-dessus du tableau, qui reste disponible. Les avertissements ont une case à cocher (*Acquitté*) : la case au-dessus de la colonne, *Tout sélectionner / Tout désélectionner*, coche tous les avertissements, les décoche tous, et montre un état mixte quand une partie seulement est cochée.

**Corriger.** Une ligne dont le contrôle a une correction en un clic (A-04 rééchantillonnage, A-09 recouvrements, A-11 trous, A-13 pics, A-14 eau) a un bouton *Corriger* actif ; les autres montrent un bouton grisé avec l'info-bulle « rien à corriger, c'est juste pour information ». Appuyer sur *Corriger* change le réglage, relance l'audit et la ligne indique alors « Traité par : <ce que fait la correction> » : les données ont toujours le problème, donc le constat reste affiché, et le rapport le liste comme traité. **Tout accepter et continuer** acquitte tous les avertissements (les acquittements sont consignés dans le rapport comme toujours) et passe à la page Construire ; il est refusé tant qu'un BLOCAGE est ouvert.

## Zone {#area}

La zone d'intérêt est toujours alignée sur la grille de nœuds : il n'y a jamais de cellule partielle. Choisissez un rectangle, un cercle, un polygone, une courbe Rhino plane fermée ou le contour d'une surface Rhino (`TerrainPickArea`), une limite en shapefile ou GeoJSON, une ou plusieurs dalles entières ou une position en latitude/longitude. Vous pouvez ajouter une marge, garder plusieurs zones nommées dans un même travail et définir des zones de détail avec leur propre borne d'erreur. La page Zone affiche minimum, maximum, moyenne, surface, nombre de nœuds et faces estimées.

## Surface {#surface}

- **Grille exacte** : un sommet par nœud source ; chaque nœud est reproduit exactement (AC-1). Règles de diagonale : meilleur ajustement (défaut), NE fixe, NO fixe, alternée, la plus courte.
- **TIN adaptatif** : le moins de triangles possible qui gardent chaque nœud source dans votre borne d'erreur e (AC-5). e peut être donné en mètres, en pourcentage du relief ou par un nombre cible de faces. Les lignes de rupture gardent routes, murs et crêtes comme arêtes ; les zones de détail donnent à une région son propre e ; un jeu de niveaux de détail produit des versions grossière, moyenne et fine. Le re-détaillage local (`TerrainRedetail`, `terra redetail`, `--redetail`) ne reconstruit qu'une région choisie avec un e plus fin, une fois le maillage de base construit : la région est calée sur des triangles entiers, sa jonction avec les voisins garde les sommets existants, rien ne change en dehors, et elle est enregistrée dans le job (`Tin.Redetails`) : chaque mise à jour et chaque `terra build` la reproduit. Là où des régions se chevauchent, le e le plus fin l'emporte.
- **TIN de nuage de points** : une surface de Delaunay directement à partir des points du sol.
- **Carreaux NURBS** : carreaux lisses passant par les nœuds, présentés comme écart entre nœuds. `Surface.NurbsBlock` fixe la taille des carreaux et `Surface.NurbsOverlap` (1 à 8 nœuds) les nœuds que des carreaux voisins partagent : avec la valeur par défaut de 1 ils partagent une ligne et une colonne de bord et sont joints en une seule polysurface dans Rhino ; avec un recouvrement plus grand ils se chevauchent et restent des carreaux séparés. La même disposition sert aux carreaux de Rhino et à STEP et IGES.
- **Facultatif** : maillage à dominante quadrangulaire, surface à points de contrôle, lissage (le modèle est alors étiqueté LISSÉ et AC-1 est signalé comme volontairement non respecté).

Les valeurs absentes peuvent rester vides, être remplies par une constante ou interpolées (TIN linéaire, distance inverse, courbure minimale ou autre source) ; chaque nœud rempli est listé et montré sur son propre calque (le réglage `Style.Masks.Layer` : activé par défaut ; désactivé, déconseillé, il omet ce calque et les exports de masque, et le rapport compte toujours les nœuds remplis).

## Solide {#solid}

Un solide fermé, orienté et variété : base plate, coque d'épaisseur constante, socle, ou base étagée/en courbes. La coque est le décalage parallèle de la surface (épaisseur constante mesurée normalement à elle, dans le modèle que vous tenez, donc l'exagération verticale est prise en compte ; `Solid.ShellOffset = Vertical` descend la surface à la verticale) ; son épaisseur est de 5 m par défaut, de 0,1 à 500 m, ou une épaisseur imprimée en millimètres à l'échelle d'impression (`Solid.ShellThicknessPrintedMm` : 2 mm au 1:500 font 1 m de terrain). Là où les normales exactes feraient se replier une coque épaisse, les directions de décalage sont lissées et le rapport l'indique. Les murs nets (activés par défaut) fusionnent les faces de mur coplanaires de chaque côté droit, ce qui change le nombre de faces mais pas la forme (le premier exemple du tutoriel, 100 x 100 cellules : 20 004 faces au lieu de 20 788 avec un quad de mur par arête de bord) ; désactivez-les dans la page Solide, avec `--no-clean-walls` ou avec `Solid.CleanWalls=no` pour garder chaque quad de mur. Le découpage divise le solide en blocs imprimables aux arêtes exactement partagées avec des repères d'alignement. Le contrôle d'imprimabilité et de fraisage vérifie l'épaisseur de paroi, le surplomb et la taille pour le profil de votre machine. Déblai-remblai mesure le volume entre le terrain et un plan ou une surface de projet. La garantie « terrain seul » signifie qu'aucune géométrie de bâtiment n'est jamais ajoutée ; un calque de contexte issu du MNS est séparé et désactivé par défaut.

## Style {#style}

Les couleurs sont appliquées aux sommets : rampes hypsométriques (douce, atlas classique, gris, fort contraste, adaptée au daltonisme, ou votre dégradé avec des arrêts à des altitudes exactes), ombrage, classes de pente, courbure, bandes, style de l'eau, drapage de photo. Les aperçus daltonisme et niveaux de gris montrent comment une rampe se lit avec les déficiences courantes. Les préréglages de style peuvent être enregistrés et partagés sous forme de petits fichiers. `TerrainRecolor` change les couleurs sans reconstruire la géométrie.

## Construire {#build}

Après une construction réussie, les vues de Rhino zooment sur le nouveau terrain (réglage *{{label:Document.ZoomAfterBuild}}*, `Document.ZoomAfterBuild`, activé par défaut ; pas depuis un script), et la carte de résultat, à la taille de son contenu et placée pour ne pas couvrir le milieu de la fenêtre de Rhino, donne aussi la taille dans les unités du document (*Taille sur le terrain : environ 1 000 m x 1 000 m.*).

*Construire* exécute la chaîne hors du document Rhino puis ajoute le résultat en une seule étape d'annulation. Le modèle est groupé et peut être verrouillé. Rien n'est marqué VÉRIFIÉ sans que la vérification soit réussie. `Échap` annule en moins d'une seconde et laisse le document inchangé, y compris pendant la conversion du modèle terminé en objets Rhino (maillages, Breps, patchs NURBS) : cette étape indique ce qu'elle fait et depuis combien de temps, avertit au-delà de dix secondes et s'arrête à l'étape suivante avant que rien ne soit modifié dans le document. Le travail natif s'exécute sur un fil secondaire, sur des copies de la géométrie, si bien que la fenêtre de Rhino reste vivante ; un seul appel natif (par exemple un seul `Brep.CreateFromMesh` d'un très grand modèle) ne peut pas être interrompu : après `Échap` la commande revient en moins d'une seconde et cet appel se termine en arrière-plan (un avertissement l'indique, rien n'est ajouté au document et son résultat est jeté). Il en va de même pour les patchs NURBS, pour le maillage d'un Brep désigné (`TerrainSectionProbe`, `TerrainPrinterCheck`, `TerrainCutFill`, `TerrainVerify`) et pour le contrôle d'un fichier écrit par Rhino (`TerrainExport` 3dm, dwg, dxf). Dans Grasshopper, les composants Build et Verify ne bloquent jamais le canevas : ils affichent `working`, calculent sur un fil secondaire et renseignent leurs sorties à la fin ; `Échap`, le passage de `Run` à faux, la modification d'une entrée ou la suppression du composant annulent le travail. Rien n'a été abaissé en silence : avec `Solid.Output = Auto`, un Brep est toujours fait pour les modèles jusqu'à `Solid.AutoBrepMaxFaces` faces (20 000 par défaut), et un avertissement avec le temps à prévoir apparaît avant un Brep de 50 000 faces ou plus ; utilisez `Output = Mesh` pour éviter le Brep. Des budgets de mémoire, de faces et de temps produisent des avertissements en langage clair avant tout calcul lourd.

Chaque réglage est aussi une option de commande, donc les macros fonctionnent : `-_TerrainBuild MaxError 0.02 Enter` (une option de premier niveau), ou `-_TerrainSet Surface.MaxError=0.02` (la forme `Groupe.Réglage=valeur`). Les zones enregistrées par nom dans le travail (la même bibliothèque que la page Zone de l'assistant) sont l'option `SavedAreas` de `TerrainBuild` : List, Save, Recall, Delete. `TerrainSet` change les valeurs par défaut et `terra build job.terrajob --set Surface.MaxError=0.02` exécute le même travail en ligne de commande.

## Vérification {#verify}

Le rapport indique réussite ou échec, chiffres à l'appui, pour les dix garanties :

| Id | Garantie |
|---|---|
| AC-1 | Tout sommet du modèle placé sur un nœud source a la position et la hauteur exactes de ce nœud |
| AC-2 | Les dalles sont placées d'après leur géoréférencement interne ; nom et fichier associé doivent concorder |
| AC-3 | Les dalles voisines se raccordent sans rangée de nœuds dupliquée ou manquante |
| AC-4 | Une valeur absente n'est jamais transformée silencieusement en altitude |
| AC-5 | La surface entre les nœuds est définie par le mode choisi ; les modes adaptatifs gardent chaque nœud dans e |
| AC-6 | Un solide est fermé, orienté et variété, et son volume égale un calcul indépendant |
| AC-7 | L'exagération verticale vaut 1,000 ou est marquée sur chaque nom d'objet, calque et rapport |
| AC-8 | Les mêmes entrées produisent une géométrie identique (comparaison d'empreinte ; mesurée à chaque construction d'une zone jusqu'à 1 000 000 de nœuds (le recadrage de 300 m du propriétaire à 0,5 m en compte 361 201) par une seconde construction avec un autre nombre de fils, `Verify.RebuildCheck`, `Verify.RebuildCheckMaxNodes` ; la seconde construction ajoute environ un quart (grille exacte) à la moitié (TIN adaptatif) du temps de construction, que l'estimation inclut) |
| AC-9 | Le rapport ne prétend jamais mieux que la précision de la source |
| AC-10 | Par défaut le terrain est du sol seul |

`TerrainVerify` revérifie les objets choisis par rapport aux données d'origine. *Reconstruire et comparer* relance le travail enregistré et compare l'empreinte géométrique. *Revérifier après export* réimporte chaque fichier exporté et mesure l'erreur d'aller-retour.

## Mise à jour {#update}

`TerrainUpdate` reconstruit le modèle à partir du travail enregistré dans le document. Les objets que vous avez modifiés sont conservés si vous choisissez KeepEdited. Les travaux créés par des versions plus anciennes du module sont mis à niveau automatiquement. Les mises à jour du module arrivent par le gestionnaire de paquets de Rhino (Yak) ; les notes de version sont disponibles avec `TerrainReleaseNotes`.

## Courbes de niveau {#contours}

Les courbes (équidistance, équidistance des maîtresses, altitude de départ) sont extraites de la surface en grille exacte pour lui correspondre, quel que soit le mode de surface du modèle : pour tout raster (GeoTIFF, ASCII Esri, XYZ, BIL/FLT, ENVI, Surfer, HGT, Erdas) les courbes d'une construction adaptative ou NURBS sont tracées sur une grille exacte de la même fenêtre, donc identiques ligne pour ligne à celles d'une grille exacte ; seul un modèle construit directement à partir des points sol d'un nuage de points (LAS, LAZ, COPC, PLY, PCD, E57, texte) sans aucun raster garde son TIN. `TerrainContours` fonctionne sur ce dont le travail est issu. Des étiquettes facultatives suivent le sens de la pente ; le lissage est désactivé par défaut et estampillé quand il est actif. Les courbes peuvent être exportées en DXF et Shapefile dans le système de coordonnées des données, et en GeoJSON selon la RFC 7946 : longitude et latitude en WGS 84, sans membre `crs`, le système du modèle étant nommé dans le membre `sourceCrs`. `--geojson-native` écrit, sur demande seulement et sous le nom `contours.native.geojson`, les coordonnées du modèle avec l'ancien membre `crs` ; le fichier dit qu'il n'est pas conforme à la RFC 7946 (les points cotés et les zones sous bâtiments suivent les mêmes deux options). En ligne de commande : `terra contours job.terrajob --interval 1 --index 5 --shp --geojson --dxf`.

## Coupes et profils {#sections}

`TerrainSection` coupe le terrain par un plan ou une courbe ; `TerrainSectionProbe` affiche un profil en direct pendant que vous tirez une ligne, avec longueur, montée, descente et pente maximale. Les profils peuvent être exportés en dessins 2D. `TerrainSection` accepte autant de coupes que l'on veut en une seule exécution : indiquez deux points (un plan vertical) ou choisissez `Curve` et sélectionnez une courbe, et passez l'option `Multiple` à Yes pour continuer à indiquer des coupes l'une après l'autre (Entrée termine). Avec `SaveInJob` (par défaut quand le terrain a un travail enregistré) chaque coupe est ajoutée à la liste des coupes du travail (`Derived.Sections`) : `TerrainUpdate` et `terra build` les recalculent à chaque construction, l'assistant les liste sur la page Zone et le composant Surface de Grasshopper les accepte comme courbes (entrée `Sections`). Chaque coupe est écrite en CSV, DXF et SVG avec la mention de la source dans le fichier et un fichier de provenance et de rapport à côté. Un travail peut contenir autant de coupes que l'on veut (`Derived.Sections` : un plan donné par deux points ou une courbe sous forme de polyligne) ; chaque construction les calcule et `terra section job.terrajob --plane "A:x0,y0,x1,y1" --curve "B:x,y;x,y;x,y" [--csv] [--svg] [--dxf] [--save] [--out dossier]` écrit un CSV, un DXF et un SVG par coupe, chacun avec la mention de la source et un fichier de provenance et de rapport à côté.

## Sonde {#probe}

`TerrainProbe` indique, pour un point choisi, ses coordonnées dans le système de coordonnées du modèle, sa latitude et sa longitude et son altitude dans le système d'altitudes des données.

## Export {#export}

OBJ (avec MTL et UV si une photo est drapée), STL binaire et ASCII, PLY, 3MF, FBX, DXF (faces 3D, et solides ACIS pour les petits modèles), DWG et 3DM via Rhino, STEP, IGES, GeoTIFF et GeoJSON ; les courbes de niveau aussi en Shapefile. Les unités et l'échelle sont inscrites dans le fichier. La mention de la source (attribution et licence) est écrite dans chaque fichier produit par le module ; pour les DWG, 3DM et DXF écrits par l'exporteur de Rhino elle est ajoutée juste avant l'export sous forme d'un objet texte sur le calque `Terrain::Credit` (elle apparaît donc dans tous les formats), dans les notes du document et dans le texte de document `Terra.Credit`, puis retirée de votre document aussitôt après, et elle est répétée dans le fichier de provenance JSON et le rapport HTML à côté du fichier. Chaque export est réimporté et comparé au modèle ; l'erreur par format est affichée.

**Noms dans le modèle.** Les calques, objets, blocs et fichiers que Terrain Builder crée ont des noms anglais dans toutes les langues (par exemple le calque `Terrain::Trees` ou un objet nommé *Terrain section*), afin que les scripts, Grasshopper et un modèle partagé entre un Rhino français et un Rhino anglais retrouvent les mêmes noms. Tout ce que le module dit dans ses propres fenêtres et sur la ligne de commande, et les noms qu'il enregistre dans un travail (*Zone 2*, *Zone de détail 3*), suivent la langue de Rhino ou celle choisie avec `TerrainSettings`.

## Coordonnées et altitudes {#coordinates}

**Données comptées en pieds, et fichiers sans numéro EPSG.** Un système de coordonnées est reconnu pour ce qu'il est, pas par un numéro ni par un nom de lieu : un fichier LAS ou LAZ dont le WKT n'a pas d'identifiant (le style ESRI est le cas courant), ou un GeoTIFF dont la projection est écrite en GeoKeys définis par l'utilisateur, est rapproché de l'entrée du registre qui a la même projection, les mêmes paramètres, le même ellipsoïde et la même unité (`terra points`, `terra audit` et `terra build` donnent la même réponse pour le même fichier) ; une définition qu'aucune entrée n'a est conservée et utilisée telle quelle. Un système dont l'unité est le pied (les systèmes « state plane » par exemple) est accepté : l'unité vient du système de coordonnées lui-même (le pied international, 0,3048 m, et le pied US d'arpentage, 0,3048006096 m, sont différents), les grilles et les points sont convertis en mètres à la lecture, les altitudes avec l'unité du système altimétrique quand les données en indiquent un et sinon avec l'unité des coordonnées planes, et le système de coordonnées du modèle est la même projection comptée en mètres (affiché par exemple `EPSG:2994@m`). La zone, l'origine et les points de contrôle d'un job s'écrivent dans l'unité du système de coordonnées des données (des pieds pour un système en pieds) ; le pipeline les convertit une fois et marque le job (`CoordinatesInMetres`), de sorte que les nombres des rapports sont en mètres. Un système de coordonnées en degrés reste refusé (erreur E207) : reprojetez-le d'abord.

Tout code EPSG, texte WKT ou PROJ peut être utilisé ; le système de coordonnées vient de vos données, de celui que vous nommez ou du fuseau de carte automatique que vous demandez (voir *N'importe quel lieu de la Terre*), jamais d'un pays par défaut. Choisissez l'origine du projet : le coin sud-ouest de la zone arrondi à 1, 10, 100 ou 1000 m, son centre, un point choisi, des valeurs personnalisées, ou les coordonnées cartographiques brutes (avec avertissement de précision). Les altitudes sont utilisées telles que fournies, dans le système vertical qu'indiquent les données ; vous pouvez ajouter un décalage constant et, pour des données françaises en IGN69, convertir des hauteurs ellipsoïdales avec la grille de quasi-géoïde de l'IGN livrée avec Terra (RAF20, France seulement) ; pour tout autre lieu, donnez votre propre fichier de grille de géoïde dans le réglage *Grille de conversion des hauteurs* (une conversion dont la grille ne couvre pas la zone s'arrête avec E342 et le dit).

**Altitudes et hauteurs ellipsoïdales (l'exemple français).** Les altitudes IGN69 se mesurent depuis le réseau de nivellement français (à peu près le niveau moyen de la mer). Les hauteurs GPS se mesurent depuis l'ellipsoïde GRS80. Les deux diffèrent de la hauteur du géoïde, d'environ 48 à 53 mètres en France. Les mélanger décale un modèle verticalement de cette valeur.

## Arbres et pelouses {#flora}

Terrain Builder peut planter des arbres et créer des pelouses sur le terrain qu'il a construit (ou sur n'importe quelle surface ou maillage que vous sélectionnez). Rien n'est téléchargé : les tables d'espèces et de graminées sont fournies, les listes valent pour **n'importe quel endroit de la Terre**, et les saisons suivent la position du modèle : un modèle à Valparaiso est en automne quand un modèle à Utrecht est au printemps. Trois commandes font tout le travail : `TerrainTree`, `TerrainLawn` et `TerrainFloraEdit`.

### Planter des arbres : `TerrainTree`

1. **Choisissez l'arbre.** Une fenêtre s'ouvre. Tapez une partie d'un nom dans la zone de recherche (par exemple *chêne*, *cherry*, *jacaranda* ou un nom latin) et choisissez l'espèce. Les arbres adaptés au climat de votre modèle viennent en premier, et une ligne sous la liste indique si l'arbre « convient au climat d'ici ». Il y a 91 espèces de tous les continents habités : à Utrecht un chêne pédonculé ou un tilleul, à Kyoto un cerisier du Japon ou un camphrier, à Valparaiso un palmier du Chili ou un quillay, à Nairobi un acacia à écorce jaune ou un chêne soyeux, à Austin un chêne de Virginie ou un orme de Texas.
2. **Réglez la taille et la saison.** Le curseur de hauteur est exact : l'arbre est dessiné exactement à cette hauteur, et la ligne en dessous donne la plage habituelle de l'espèce et l'âge approximatif. La *Saison* est **Automatique** (la date du jour au lieu du modèle) ou Printemps, Été, Automne, Hiver. Les arbres à feuilles caduques sont nus en hiver, les cerisiers et pommiers fleurissent, les érables rougissent, les arbres à feuilles persistantes gardent leurs feuilles, les palmiers ne perdent jamais leurs palmes ; dans l'hémisphère sud les saisons sont inversées automatiquement ; à moins de 10 degrés de l'équateur, un arbre qui perd ses feuilles lors d'un hiver froid les garde toute l'année (le programme le dit), et une saison sèche ne vient que de pluies mensuelles données. La latitude n'est jamais supposée : sans elle, le programme la demande.
3. **Choisissez le détail.** *Élevé* montre chaque branche et feuille pour les vues rapprochées, *Moyen* convient à la plupart des modèles, *Faible* et *Simplifié* gardent les grands bosquets légers. Une forêt de 1 000 arbres reste petite car les arbres partagent des définitions de blocs (voir ci-dessous).
4. **Appuyez sur Suivant et indiquez où.** Sur la ligne de commande, désignez un point par arbre (Entrée pour finir), ou sélectionnez une courbe fermée pour une zone boisée, ou une courbe pour une rangée d'arbres, selon la *Disposition* (*Aléatoire, naturel*, *Rangée le long d'une courbe*, *Grille (verger)*). Vous pouvez ensuite sélectionner des courbes fermées à garder sans arbres (un bassin, un bâtiment). **Retour** revient à la fenêtre et **Quitter** arrête. Si le terrain n'a pas été créé par Terrain Builder, on vous demande de sélectionner la surface ou le maillage sur lequel poser les arbres.

Les arbres sont posés à l'altitude du terrain et rangés sur le calque `Terrain::Trees`. Ce sont des **instances de blocs partagés** : pour chaque espèce, forme et classe de taille il y a une seule définition de bloc dans le document, donc un bosquet de mille arbres n'ajoute que quelques dizaines de définitions et le fichier reste petit. Modifier un bloc (Gestionnaire de blocs de Rhino) change tous les arbres qui l'utilisent. La *Tolérance de partage de taille* (5 pour cent par défaut) décide de combien un arbre peut être mis à l'échelle par rapport à son bloc ; les *Formes par espèce* (4 par défaut) décident du nombre de formes de branches différentes, pour qu'un bosquet ne paraisse pas copié.

Comment les arbres sont faits : les pins, épicéas, cyprès, peupliers et palmiers sont produits par un **L-système paramétrique** (une grammaire de réécriture pour le tronc, les verticilles de branches et les palmes) ; les feuillus comme les chênes, érables et cerisiers poussent par **colonisation de l'espace** (les branches croissent vers des points aléatoires situés dans la forme de couronne typique de l'espèce). L'épaisseur des branches suit le **modèle des tuyaux** (l'épaisseur au-dessus d'une fourche s'additionne pour donner l'épaisseur en dessous), le tronc a le diamètre habituel pour sa hauteur, et la couronne la largeur habituelle de l'espèce. La même graine donne toujours le même arbre.

**Messages.** Terrain Builder vous avertit quand une espèce n'est pas cultivée habituellement sous le climat du lieu (par exemple un cocotier sous un climat froid), quand une hauteur est très éloignée de la plage habituelle, quand les couronnes se chevauchent, et vous dit combien de blocs ont été partagés.

### Créer une pelouse : `TerrainLawn`

1. Sélectionnez la **courbe fermée** qui délimite la pelouse, puis (facultatif) des courbes fermées pour les **trous** comme les massifs ou les bassins. Appuyez sur Entrée pour passer les trous.
2. Dans la fenêtre, choisissez le **mélange de graminées** (par exemple *ray-grass 60, fétuque rouge 40* ; le bouton *Proposer un mélange pour ce climat* donne des graminées adaptées à votre lieu : graminées de saison fraîche pour les climats tempérés, graminées de saison chaude comme le chiendent pied-de-poule, le zoysia ou le kikuyu pour les climats chauds), la **hauteur de coupe**, l'**arrosage** (aucun, tuyau, arroseurs, goutte-à-goutte, programmateur intelligent) et la visibilité des **bandes de tonte**.
3. Le **plan annuel** de la même page se met à jour au fil des réglages : pour chaque mois la pluie, l'eau dont l'herbe a encore besoin, l'eau que vous apportez, la verdure de la pelouse et le nombre de tontes, avec les litres par mètre carré, les mètres cubes pour toute la pelouse et les **semences à acheter** pour chaque graminée. Le plan utilise l'évapotranspiration de Hargreaves-Samani, la formule FAO-56 du rayonnement solaire et la règle du tiers pour la tonte ; les valeurs de climat sont typiques de la zone climatique (Koppen-Geiger, déduite de la latitude sauf si vous saisissez la zone dans *Plus de réglages*) et ne sont qu'indicatives.
4. **Créer la pelouse** construit un maillage qui suit le terrain, coloré d'après les graminées, la saison et les bandes, sur le calque `Terrain::Lawns`. L'option *Touffes d'herbe individuelles* ajoute de nombreuses petites touffes partagées pour les vues rapprochées.

La fenêtre avertit quand la hauteur de coupe sort de ce que les graminées tolèrent, quand la pelouse serait sèche pendant des mois sans arrosage, quand une graminée de saison chaude resterait en dormance pendant des mois sous votre climat, et quand une grande partie de la pelouse est plus raide que 30 degrés (la tonte y est dangereuse).

### Modifier ce que vous avez créé : `TerrainFloraEdit`

Sélectionnez des arbres ou des pelouses (tous des arbres, ou toutes des pelouses ; pas les deux à la fois) et lancez `TerrainFloraEdit`. La fenêtre montre les réglages du premier objet sélectionné ; seuls les réglages que vous changez sont appliqués, à chaque objet sélectionné, ce qui permet de changer la saison de tout un bosquet ou la hauteur de coupe de plusieurs pelouses d'un coup. Seul ce qui a changé est reconstruit : déplacer un arbre ou changer sa hauteur dans la tolérance de taille ne fait que déplacer ou mettre à l'échelle l'instance ; une nouvelle espèce, saison ou un nouveau détail change le bloc ; une pelouse dont le contour ou le détail a changé est maillée de nouveau, et celle dont l'arrosage ou la hauteur de coupe a changé voit seulement son plan mis à jour. Tout peut être annulé avec Annuler de Rhino. Les blocs d'arbres inutilisés sont supprimés.

### Les réglages

Chaque réglage a un libellé clair et une aide dans les deux langues. Les réglages courants sont affichés (espèce, hauteur, saison, détail, nombre ; mélange de graminées, hauteur de coupe, arrosage, bandes, détail de la pelouse) ; tout le reste est sous **Plus de réglages**, avec une **zone de recherche** qui trouve un réglage par n'importe quel mot en français ou en anglais (essayez *tonte*, *stripes*, *koppen*, *tolérance*). *Rétablir les valeurs conseillées* remet les valeurs par défaut. Les réglages utilisés sont mémorisés pour la fois suivante.

### Limites à connaître

- Les arbres sont des modèles agréables et botaniquement plausibles, pas des relevés : la forme d'un arbre réel précis n'est pas reproduite. Les cartes de feuilles utilisent une carte de transparence en forme de feuille ; si votre Rhino affiche des feuilles carrées, voyez les notes de vérification.
- Les valeurs de climat utilisées pour le plan de pelouse et les avertissements de climat sont des valeurs typiques d'une zone climatique, pas des mesures de votre site.
- Le modèle doit avoir une unité de longueur (Propriétés du document, Unités) et le module doit savoir où il se trouve sur la Terre : d'après le terrain, le point d'ancrage terrestre du document, ou la latitude que vous saisissez.

## Commandes {#commands}

| Commande | Rôle |
|---|---|
| `Terrain` | Ouvrir l'assistant |
| `TerrainPanel` | Ouvrir le panneau ancrable Terrain Builder (aussi dans le menu Panneaux) |
| `TerrainReport` | Établir le rapport de site (lieu, fuseau horaire, soleil, météo, climat, sol, aléas) ; un bouton ou l'option BuildReport ouvre à la place le rapport de vérification de la dernière construction du terrain |
| `TerrainEnvCache` | Afficher, ouvrir ou supprimer les réponses enregistrées des services en ligne du rapport de site |
| `TerrainBuild` | Construire avec options en ligne de commande |
| `TerrainAudit` | Auditer des fichiers sans construire |
| `TerrainUpdate` | Reconstruire à partir du travail enregistré |
| `TerrainVerify` | Vérifier les objets choisis par rapport aux données |
| `TerrainPickArea` | Définir la zone à partir d'une courbe ou d'une surface Rhino |
| `TerrainContours` | Ajouter des courbes de niveau |
| `TerrainSection` | Coupe par plan ou courbe |
| `TerrainSectionProbe` | Profil en direct le long d'une ligne tirée |
| `TerrainProbe` | Coordonnées et altitude d'un point |
| `TerrainCompare` | Fantôme et carte des écarts exact contre adaptatif |
| `TerrainDeviation` | Carte thermique des écarts par nœud |
| `TerrainRecolor` | Changer les couleurs sans reconstruire |
| `TerrainRedetail` | Reconstruire une région avec plus de détail (enregistrée dans le job ; seule la partie modifiée est remplacée ; options List, Remove, Clear) |
| `TerrainAnnotate` | Légende, barre d'échelle, flèche nord, cartouche |
| `TerrainLock` et `TerrainUnlock` | Grouper et verrouiller le résultat |
| `TerrainExport` | Exporter avec revérification |
| `TerrainSet` | Changer un réglage par son nom |
| `TerrainSettings` | Liste de tous les réglages avec une zone de recherche ; préréglages, valeurs par défaut, journal, taille du texte, langue (`-TerrainSettings` affiche directement ces options) |
| `TerrainTutorial` | Construction guidée d'un exemple (deux synthétiques) |
| `TerrainHelp` | Ce manuel |
| `TerrainManual` | Identique à `TerrainHelp` (le mot que beaucoup de personnes cherchent d'abord) |
| `TerrainReleaseNotes` | Ce qui a changé dans cette version |
| `TerrainBreakLines` | Garder des courbes choisies comme arêtes du TIN |
| `TerrainZones` | Zones de détail avec leur propre borne d'erreur |
| `TerrainFootprint` | Altitudes du sol et pente sous une emprise |
| `TerrainEstimate` | Faces, mémoire et durée pour les réglages actuels |
| `TerrainPrinterCheck` | Imprimabilité et fraisage d'un solide |
| `TerrainCutFill` | Déblai-remblai par rapport à un plan ou une surface de projet |
| `TerrainRampEditor` | Éditeur de dégradé de couleurs personnalisé |
| `TerrainRampCheck` | Contrôle daltonisme et niveaux de gris de la palette |
| `TerrainColourVision` | Aperçu des couleurs du terrain avec un daltonisme ou en niveaux de gris (le modèle n'est pas modifié) |
| `TerrainStylePreset` | Enregistrer, importer et exporter des préréglages de style |
| `TerrainLocate` | Dire où : un nom de lieu ou une position n'importe où sur Terre (décimale, DMS, UTM, MGRS, code Plus) ; centre la zone dessus |
| `TerrainProviders` | Lister les données publiées pour le lieu, trouver les dalles de votre zone et les télécharger (en ligne seulement si Données en ligne est activé) |
| `TerrainOrigin` | Choix de l'origine du projet |
| `TerrainHeights` | Gestion des altitudes (système d'altitudes, décalage, hauteurs ellipsoïdales) |
| `TerrainDownload` | Assistant facultatif de téléchargement des dalles IGN (France ; MNT, MNS, MNH, nuage de points, ou les orthophotographies Imagery) |
| `TerrainRecent` | Sources récentes et favorites |
| `TerrainAuditSheet` | Fiche d'audit en HTML et PDF |
| `TerrainTree` | Planter des arbres (une espèce, un point ou toute une zone, rangée ou verger) en blocs partagés |
| `TerrainLawn` | Créer une pelouse à partir d'un contour : mélange de graminées, bandes de tonte, plan annuel d'eau et de tonte |
| `TerrainFloraEdit` | Modifier les arbres ou pelouses sélectionnés ; seul ce qui a changé est reconstruit |
| `TerrainGarden` | Choisir des plantes pour un site, disposer un massif sur le terrain et établir son calendrier de plantation (blocs de plantes partagés, contrôles d'indigènes et d'envahissantes, calendrier) |
| `TerrainGardenSchedule` | Calendrier de plantation et d'entretien des jardins faits avec TerrainGarden, enregistré en fichier tableur ou calendrier |
| `TerrainAbout` | Version et crédits |
| `TerrainDiagnose` | Rapport de démarrage : les fichiers du plug-in sont-ils signés, et que faire quand une stratégie de sécurité (App Control for Business) les refuse |
| `TerrainMaterial` | Poser un matériau réaliste (brique, herbe, ardoise ...) sur des surfaces sélectionnées, avec annulation |
| `TerrainSky` | Choisir le ciel qui éclaire la scène : dégagé, couvert, coucher de soleil, nuit |
| `TerrainCity` | Construire bâtiments, remises, tours, murs, clôtures et ponts à partir d'un nuage de points LiDAR |
| `TerrainCityEdit` | Modifier des objets de la ville sélectionnés (hauteur, toit, classe) ; seul ce qui change est refait |
| `TerrainCityUpdate` | Refaire seulement les bâtiments modifiés à partir d'un nouveau nuage de points |
| `TerrainCityExport` | Exporter la ville en CityJSON, IFC, OBJ, glTF, GLB ou DXF |
| `TerrainCityReport` | Rapport de la ville : nombres, hauteurs, surfaces, ce qui était incertain |
| `TerrainFigure` | Placer une personne ou un animal à l'endroit cliqué |
| `TerrainFigureEdit` | Modifier une figure placée |
| `TerrainCrowd` | Remplir une courbe fermée avec une foule de personnes différentes |
| `TerrainSun` | Position du soleil, soleil de Rhino et diagramme solaire pour tout lieu et tout moment (fenêtre : lieu et heure, que faire, détails) |
| `TerrainSunStudy` | Ombres et heures de soleil direct sur les faces, sur un jour ou une période |
| `TerrainSunSeries` | Série d'images en lumière naturelle sur une journée, les saisons ou l'année (« Image n sur m ») |
| `TerrainRenderImage` | Une image réaliste (PNG) du modèle pour un lieu, un jour et une heure |
| `TerrainRenderAnimation` | Un plateau tournant, une année de saisons ou un jour d'ombres mobiles |
| `TerrainExportScene` | Le modèle en fichier GLB, glTF, USDZ ou USDA |
| `TerrainLook` | Le soleil et le ciel d'un moment dans le fichier Rhino, en vue Rendu ou Raytracé |
| `TerrainLodView` | Colorer chaque objet selon le niveau de détail que le rendu lui donnerait |
| `TerrainRenderLive` | Une image de la vue Rhino active qui s'affine pendant que vous regardez (rendu progressif sur le processeur) |
| `TerrainRealistic` | Un clic : le soleil du lieu et de la date, un ciel dégagé, l'exposition automatique, puis l'image vivante |
| `TerrainDo` | Dites ce que vous voulez en langage courant ; un plan est montré d'abord et appliqué seulement après votre confirmation |

### Contrôles et outils de développement {#commands-tools}

Ils servent à vérifier l'installation ou à mesurer la vitesse. Vous n'en avez jamais besoin pour construire un terrain.

| Commande | Rôle |
|---|---|
| `TerrainSelfTest` et `TerrainSpike` | Contrôles qui s'exécutent dans Rhino |
| `TerrainKnownAnswer` | Surfaces analytiques à réponses exactes |
| `TerrainBenchmark` | Mesurer la vitesse pour les estimations de durée |
| `TerrainRebuildCompare` | Reconstruire le travail enregistré et comparer l'empreinte de la géométrie |

## Matériaux et ciel {#materials}

TerrainMaterial pose en un clic un matériau réaliste sur les surfaces sélectionnées : un mur sélectionné devient brique, un toit devient ardoise ou tuiles, une pelouse devient herbe, un lac devient eau. TerrainSky choisit le ciel qui éclaire la scène et sert de fond. Les deux fonctionnent partout sur Terre, dans n'importe quelle unité de modèle, sans téléchargement : les textures et les ciels sont dessinés par Terrain Builder lui-même et sont libres de droits (CC0).

### Démarrage rapide {#materials-quick}

1. Sélectionnez un mur, un toit, une surface ou un maillage. Exemple : le mur d'une maison à Valparaíso.
2. Lancez `TerrainMaterial` (ou appuyez sur Matériaux dans le panneau Terrain Builder). Appuyez sur Entrée pour ouvrir la fenêtre des matériaux.
3. Tapez « brique » dans la zone de recherche, choisissez **Brique rouge**, puis appuyez sur **Appliquer à la sélection**.
4. Le mur montre alors des briques à la taille réelle, qui suivent le mur, assises de niveau. L'annulation de Rhino, ou le bouton **Annuler le dernier matériau**, rend l'ancien matériau.

Vous pouvez aussi répondre par une phrase avec l'option **Demander** : par exemple « mets le mur sélectionné en brique rouge, deux fois plus grand », « toit en ardoise », « 20 pour cent plus petit », « pivote de 45 degrés », « plus brillant », « ciel couvert » ou « annule ». Une demande peu claire n'est jamais exécutée : Terrain Builder demande ce que vous voulez dire.

### La fenêtre des matériaux {#materials-window}

- **Recherche et catégories.** Tapez des mots en français ou en anglais (par exemple « brique rouge », « slate roof », « pelouse »). Les meilleurs résultats viennent en premier. Choisissez une catégorie pour réduire la liste : Sol et nature, Eau, Maçonnerie et enduits, Toitures, Bois, Métaux, Verres, Voirie et pavages, Finitions et divers.
- **Aperçu.** Deux fois deux motifs, éclairés : on voit le relief et on vérifie que le motif se raccorde sans coupure visible.
- **Taille du motif.** 100 % est la taille réelle (une brique mesure 21,5 cm de long). La taille suit les unités du modèle : un modèle en millimètres, mètres ou pieds reçoit les mêmes vraies briques.
- **Rotation, brillance, relief.** Faites tourner le motif (par exemple 90 degrés pour des planches dans l'autre sens), rendez le matériau plus brillant ou plus mat, renforcez ou aplatissez les bosses et les joints.
- **Teinte de couleur.** Choisissez une couleur (une brique bleue, un toit vert). La teinte garde la luminosité du matériau.
- **Qualité de la texture.** De 256 à 2048 pixels par côté. 1024 est un bon compromis ; de plus grandes textures alourdissent le fichier Rhino.
- **Autres réglages.** Commencer le motif à un endroit différent sur chaque objet (activé par défaut), choisir le matériau selon le type de surface, détacher une face désignée, et la graine du motif.
- **Boutons.** Appliquer à la sélection, Choisir les surfaces, Annuler le dernier matériau, Enregistrer en fichiers image (les cartes de couleur, de normales, de rugosité et de hauteur, plus une petite description au format glTF, pour d'autres logiciels), Fermer. La fenêtre défile sur les petits écrans.

### Comment le motif est placé {#materials-uv}

Terrain Builder examine la surface sélectionnée en unités du modèle : quelle part est horizontale, verticale ou inclinée, et vers où elle est tournée. Un **mur** reçoit un motif qui suit le mur, le haut en haut. Un **versant de toit** reçoit des rangées parallèles à l'égout et des assises qui montent la pente. Le **sol horizontal et l'eau** reçoivent le motif posé sur le plan horizontal, calé sur l'origine du modèle pour que les morceaux voisins se raccordent. Une surface **à plusieurs orientations** (un bâtiment entier) reçoit une projection en boîte alignée sur ses murs. Un motif de la texture couvre toujours la taille réelle du matériau multipliée par votre réglage de taille, quelle que soit l'unité du modèle. Si le document n'a pas d'unité de longueur, des mètres sont supposés et un avertissement le signale.

Avec l'option **Choisir le matériau selon le type de surface**, chaque objet reçoit un matériau adapté à son orientation et au nom de son calque ou de l'objet (toit, roof, murs, eau ...).

### Annuler {#materials-undo}

Chaque application est une étape de la liste d'annulation de Rhino. De plus, l'option **Annuler** de TerrainMaterial rend à chaque objet le matériau qu'il avait avant, même après avoir enregistré et rouvert le fichier, car Terrain Builder le conserve sur l'objet (clés de texte utilisateur commençant par `Terra.Material`). Les matériaux et leurs textures sont enregistrés dans le document Rhino : le fichier peut être transmis sans fichiers image supplémentaires.

### Le ciel {#materials-sky}

`TerrainSky` liste la série de ciels : plein midi, matin et après-midi dégagés, heure dorée, lever et coucher du soleil, heure bleue, ciel couvert, éclaircies, journée d'été voilée, soleil bas d'hiver, soleil tropical au zénith, orageux et nuit au clair de lune. Chaque ciel est dessiné comme une image à grande plage dynamique (Radiance .hdr) avec un soleil à l'échelle physique, donc il donne une lumière et des ombres crédibles. Vous choisissez sa largeur (512 à 4096 pixels) et sa luminosité, et s'il éclaire aussi le document. L'image est enregistrée dans le dossier de réglages de Terrain Builder et devient l'environnement du document Rhino (fond, reflets et lumière du ciel).

### Ligne de commande {#materials-commands}

Sans Rhino : `terra materials list [--lang fr] [--category Roof] [--search brique]`, `terra materials bake brick-red dossier --size 1024 [--tint #2E5E9E]` (écrit les images de couleur, de normales, de rugosité et de hauteur et une description glTF), `terra materials ask "mets le mur en brique rouge" --lang fr` (montre comment une demande est comprise), `terra materials skies` et `terra materials sky golden-hour ciel.hdr --width 2048 --preview ciel.png`.

Options de `TerrainMaterial` : Matériau (un identifiant ou quelques mots), Fenêtre, Demander, Annuler, Ciel, Échelle, Rotation, Teinte, Brillance, Relief, Qualité, Varier, Auto, Séparer, Graine, Exporter. Les mêmes réglages sont dans l'assistant et dans la liste de `TerrainSettings` sous Couleurs et ombrage, Matériaux et ciel, et se changent avec `TerrainSet` (par exemple `Materials.PatternScale=1.5`, ou `Materials.PatternScale` seul puis la valeur quand on vous la demande).

### Exemples aux quatre coins du monde {#materials-examples}

| Lieu | Demande |
|---|---|
| Utrecht | le mur sélectionné en `brick-yellow` |
| Valparaíso | tous les toits en `roof-metal-seam`, teinte bleue |
| Nairobi | le sol en `soil-clay`, une pelouse `grass-dry` |
| Kyoto | le sol en `wood-oak-planks`, le toit en `roof-clay-plain` |
| Berne | la façade en `stone-ashlar`, le ciel `overcast` |
| Austin | les routes en `asphalt-new`, le ciel `clear-noon` |

### La bibliothèque de matériaux {#materials-library}

**Sol et nature**

| Id | Nom | Motif (m) |
|---|---|---|
| `grass-lawn` | Pelouse | 1 × 1 |
| `grass-meadow` | Prairie | 1,5 × 1,5 |
| `grass-dry` | Herbe sèche | 1 × 1 |
| `soil-dark` | Terre sombre | 1,5 × 1,5 |
| `soil-clay` | Argile | 1,5 × 1,5 |
| `mud` | Boue | 1,5 × 1,5 |
| `sand-beach` | Sable de plage | 2 × 2 |
| `sand-desert` | Sable du désert | 3 × 3 |
| `gravel` | Gravier | 1 × 1 |
| `pebbles` | Galets | 1 × 1 |
| `snow` | Neige | 2 × 2 |
| `forest-floor` | Sous-bois | 1,5 × 1,5 |
| `rock-granite` | Roche granitique | 2 × 2 |
| `rock-limestone` | Roche calcaire | 3 × 3 |
| `moss` | Mousse | 0,8 × 0,8 |
| `ice` | Glace | 3 × 3 |

**Eau**

| Id | Nom | Motif (m) |
|---|---|---|
| `water-calm` | Eau calme | 6 × 6 |
| `water-ripple` | Eau ridée | 5 × 5 |
| `water-sea` | Eau de mer | 20 × 20 |
| `water-pool` | Eau de piscine | 3 × 3 |

**Maçonnerie et enduits**

| Id | Nom | Motif (m) |
|---|---|---|
| `brick-red` | Brique rouge | 1,8 × 1,2 |
| `brick-yellow` | Brique jaune | 1,8 × 1,2 |
| `brick-brown` | Brique brun foncé | 1,8 × 1,2 |
| `brick-white` | Brique peinte en blanc | 1,8 × 1,2 |
| `brick-grey` | Brique grise | 1,8 × 1,2 |
| `concrete-smooth` | Béton lisse | 2 × 2 |
| `concrete-rough` | Béton brut de décoffrage | 2 × 2 |
| `concrete-block` | Parpaings | 1,6 × 1,6 |
| `stone-ashlar` | Pierre de taille | 2,4 × 2,4 |
| `stone-rubble` | Mur en moellons | 2 × 1,4 |
| `stone-sandstone` | Grès | 2,4 × 2,4 |
| `marble-white` | Marbre blanc | 2 × 2 |
| `granite-polished` | Granit poli | 1 × 1 |
| `plaster-white` | Enduit blanc | 2 × 2 |
| `plaster-ochre` | Enduit ocre | 2 × 2 |
| `plaster-grey` | Crépi gris | 2 × 2 |
| `tile-terracotta` | Carreaux de terre cuite | 1,2 × 1,2 |
| `tile-ceramic` | Carrelage blanc | 2 × 2 |

**Toitures**

| Id | Nom | Motif (m) |
|---|---|---|
| `roof-clay-tiles` | Tuiles en terre cuite | 1,5 × 2,24 |
| `roof-clay-plain` | Tuiles plates | 1,8 × 2 |
| `roof-slate` | Toiture en ardoise | 1,2 × 2 |
| `roof-shingle` | Bardeaux d'asphalte | 1,6 × 1,7 |
| `roof-metal-seam` | Toiture en zinc à joints debout | 2,7 × 2,7 |
| `roof-concrete-tiles` | Tuiles en béton | 1,8 × 2,24 |
| `roof-green` | Toiture végétalisée | 1,5 × 1,5 |
| `roof-gravel` | Toiture gravillonnée | 1 × 1 |
| `roof-membrane` | Étanchéité de toiture | 2 × 2 |
| `roof-thatch` | Chaume | 2 × 2 |

**Bois**

| Id | Nom | Motif (m) |
|---|---|---|
| `wood-oak-planks` | Parquet en chêne | 2,4 × 1,4 |
| `wood-pine` | Planches de pin | 2,4 × 1,2 |
| `wood-walnut` | Noyer | 2,4 × 1,2 |
| `wood-cladding` | Bardage bois vertical | 1,4 × 2,4 |
| `wood-weathered` | Bois grisé | 2,4 × 1,2 |
| `wood-decking` | Terrasse en bois | 2,4 × 1,2 |

**Métaux**

| Id | Nom | Motif (m) |
|---|---|---|
| `steel-brushed` | Acier brossé | 1 × 1 |
| `aluminium` | Aluminium | 1 × 1 |
| `copper-new` | Cuivre neuf | 1 × 1 |
| `copper-patina` | Cuivre patiné | 1,5 × 1,5 |
| `steel-corrugated` | Tôle ondulée | 1,8 × 1,8 |
| `iron-rusted` | Fer rouillé | 1,5 × 1,5 |
| `zinc` | Zinc | 2 × 2 |
| `brass` | Laiton | 1 × 1 |
| `steel-painted` | Acier peint anthracite | 2 × 2 |

**Verres**

| Id | Nom | Motif (m) |
|---|---|---|
| `glass-clear` | Verre clair | 2 × 2 |
| `glass-blue` | Verre teinté bleu | 2 × 2 |
| `glass-green` | Verre teinté vert | 2 × 2 |
| `glass-frosted` | Verre dépoli | 2 × 2 |
| `glass-mirror` | Verre miroir | 2 × 2 |

**Voirie et pavages**

| Id | Nom | Motif (m) |
|---|---|---|
| `asphalt-new` | Asphalte neuf | 2 × 2 |
| `asphalt-worn` | Asphalte usé | 2 × 2 |
| `concrete-paving` | Dalles de béton | 2 × 2 |
| `pavers-brick` | Pavés en brique | 1,2 × 1,2 |
| `pavers-grey` | Pavés gris | 1,6 × 1,6 |
| `cobblestone` | Pavés de grès | 1,5 × 1,5 |
| `flagstone` | Dalles de pierre | 2,5 × 2,5 |
| `track-red` | Piste d'athlétisme | 1 × 1 |

**Finitions et divers**

| Id | Nom | Motif (m) |
|---|---|---|
| `paint-white` | Peinture blanche | 2 × 2 |
| `plastic-white` | Plastique blanc | 1 × 1 |
| `rubber-black` | Caoutchouc noir | 1 × 1 |
| `carpet-grey` | Moquette grise | 1 × 1 |
| `fabric-linen` | Toile de lin | 0,5 × 0,5 |
| `artificial-turf` | Gazon synthétique | 0,5 × 0,5 |

### La série de ciels {#materials-skies}

| Id | Nom | Soleil (hauteur) |
|---|---|---|
| `clear-noon` | Plein midi dégagé | 62° |
| `clear-morning` | Matin dégagé | 30° |
| `clear-afternoon` | Après-midi dégagé | 40° |
| `golden-hour` | Heure dorée | 6° |
| `sunrise` | Lever du soleil | 2° |
| `sunset` | Coucher du soleil | 1° |
| `blue-hour` | Heure bleue | -5° |
| `overcast` | Ciel couvert | 55° |
| `partly-cloudy` | Éclaircies | 50° |
| `hazy-summer` | Journée d'été voilée | 45° |
| `winter-low-sun` | Soleil bas d'hiver | 15° |
| `tropical-zenith` | Soleil tropical au zénith | 86° |
| `stormy` | Orageux | 35° |
| `moonlit-night` | Nuit au clair de lune | 40° |

### Limites {#materials-limits}

- Les matériaux sont dessinés par le programme : ils montrent des motifs typiques, pas la photographie d'un bâtiment précis.
- L'éditeur de matériaux de Rhino montre les textures de couleur, de rugosité et de relief ; la carte de normales est enregistrée avec « Enregistrer en fichiers image » et utilisée par d'autres moteurs de rendu.
- Rhino ne peut pas garder un matériau différent pour chaque face d'une même polysurface. Quand vous désignez une face, Terrain Builder la détache (option Séparer) ; sinon tout l'objet reçoit le matériau.
- La direction du soleil dans un ciel suit la boussole de l'image ; vérifiez-la une fois par rapport au nord de votre modèle (voir les étapes de vérification).

## Soleil et ombres {#sun}

Terrain Builder sait où se trouve le soleil pour n'importe quel lieu de la Terre et n'importe quelle date de l'an 1 à l'an 6000. Il utilise l'algorithme de position solaire du NREL (Reda et Andreas 2004 ; précis à 0,0003 degré) et la base mondiale des fuseaux horaires de l'IANA (fournie avec le module, sans Internet), et fonctionne donc de la même façon à Utrecht, Valparaiso, Nairobi, Kyoto, Berne ou Austin, dans l'hémisphère nord comme dans l'hémisphère sud, aux pôles et de part et d'autre de la ligne de changement de date. Rien n'est propre à un pays.

**Commencez par `TerrainSun`.** Une fenêtre en trois étapes avec les boutons Retour, Suivant et Quitter s'ouvre ; elle défile et tient sur les petits écrans.

1. **Lieu et heure.** Par défaut, le lieu et la direction du nord viennent du fichier Rhino : le point d'ancrage terrestre (Propriétés du document, Unités, Point d'ancrage terrestre) ou, pour un modèle construit par Terrain Builder, la position et la rotation qu'il a inscrites dans le fichier. Choisissez *Manuel* pour saisir une latitude et une longitude (par exemple Berne 46,95 ; 7,45 ; Valparaiso -33,05 ; -71,60 ; Nairobi -1,29 ; 36,82). Le fuseau horaire est celui du lieu connu le plus proche ; ouvrez la liste pour en nommer un autre, par exemple `Africa/Nairobi` ou `Asia/Tokyo`, ou saisissez un décalage comme `UTC+05:30`. L'heure d'été et son historique viennent de la base, si bien qu'une date passée ou en 2040 reçoit la bonne horloge. Choisissez la date et faites glisser le curseur d'heure ; la ligne sous les commandes indique d'un coup l'azimut et la hauteur du soleil, le lever, le midi solaire, le coucher et la durée du jour. Une heure qui n'existe pas parce que l'horloge avance d'un coup est ramenée à l'heure après le saut, et la commande le dit.
2. **Que faire.** *Placer le soleil* déplace le soleil du fichier Rhino à ce moment (les vues ombrées et les rendus montrent alors sa lumière) et affiche la position, les heures de crépuscule et d'heure dorée ; l'ancien soleil est mémorisé une fois, et *Rétablir* le remet. *Diagramme solaire* trace les trajectoires du soleil sur l'année (le 21 de chaque mois, les solstices et équinoxes, et les lignes d'heure d'horloge constante) sur le calque `Terrain::Sun::Path`, à plat au sol comme une carte ou en dôme autour du modèle, et écrit le même diagramme en image SVG. *Ombres* trace le contour des ombres de tout ce qui est visible à ce moment sur le sol (sur le terrain quand le fichier contient un terrain Terrain Builder, sinon sur un plan au point le plus bas), en courbes sur `Terrain::Sun::Shadow` plus une plaque ombrée, et indique quelle part du sol est à l'ombre ; les objets sélectionnés au préalable reçoivent aussi une copie, juste au-dessus de l'original, dont les faces sont colorées selon la lumière, l'ombre et l'orientation par rapport au soleil. *Ensoleillement* mesure combien d'heures de soleil direct reçoit chaque partie des objets sélectionnés sur un jour ou une période et les colore avec une légende. *Série d'images* réalise une série de rendus en lumière naturelle.
3. **Détails.** Les quelques réglages de l'action choisie. Chacun est aussi un réglage nommé `Sun.…` (trouvez-les en tapant *soleil*, *ombre*, *fuseau horaire* ou *latitude* dans la zone de recherche de la liste que `TerrainSettings` ouvre).

**Ensoleillement.** Sélectionnez les murs, toits ou bâtiments entiers à mesurer (ou ne sélectionnez rien pour mesurer tous les objets visibles qui ne sont pas du terrain). *Façades* mesure les faces presque verticales, *Faces vers le haut* les toits et le sol, *Toutes les faces* chaque face. Le soleil compte au-dessus de la hauteur choisie (0 degré par défaut) et dans la plage horaire quotidienne (par exemple 9 à 17 pour les heures de bureau). Donnez un premier et un dernier jour pour une saison ou une année entière ; *un jour sur n* échange du temps contre de la précision. Les points de mesure et les pas de temps sont choisis d'après la taille du modèle pour qu'une étude se termine en quelques minutes ; si la demande tirait plus de 120 millions de rayons, le pas est agrandi et un message le dit. Échap annule ; rien n'est ajouté au document avant la fin du calcul. Le résultat est une carte de couleurs sur les faces, une légende, la part de la surface pour chaque classe d'heures sur la ligne de commande, et un tableau des heures de chaque jour à côté du fichier Rhino (dossier `TerrainBuilder-sun`).

**Série d'images.** *L'histoire d'une journée* fait jusqu'à neuf images : heure bleue, lever, heure dorée, milieu de matinée, midi solaire, milieu d'après-midi, heure dorée, coucher, heure bleue ; les autres types sont des pas égaux du lever au coucher, toutes les n minutes, des heures choisies, les quatre saisons (solstices et équinoxes, nommés selon l'hémisphère : décembre est le solstice d'été à Valparaiso) ou les douze mois. Quand le soleil ne fait pas ce qu'une image demande (pas de coucher en jour polaire, pas d'heure bleue par une claire nuit d'été du nord), cette image est omise ou remplacée par la hauteur du soleil, et la commande le dit ; rien n'est inventé. Pour chaque image, le soleil du fichier est déplacé, l'image est rendue avec le moteur de rendu du fichier à la taille demandée et enregistrée sous un nom comme `picture-03-of-09_2026-06-21_18-45_sunset.png` ; la ligne de commande affiche *Image 3 sur 9*. Le dossier contient aussi `series.json`, `series.csv` et `contact-sheet.html` avec la direction du soleil, la température de couleur et une exposition suggérée pour chaque image. Échap arrête la série après l'image en cours.

**Nord.** L'angle du nord est l'angle, dans le sens anti-horaire, entre l'axe +Y du modèle et le nord vrai. Pour un modèle construit par Terrain Builder, c'est la rotation du modèle plus la convergence des méridiens de la projection au site (environ +3,2 degrés à Menton en Lambert-93, zéro sur le méridien central) : les ombres gardent donc leur vraie direction même quand la projection n'est pas alignée sur le nord. Si le fichier n'a ni point d'ancrage terrestre ni modèle Terrain Builder, +Y est pris pour le nord et un avertissement le dit.

**Limites, en toute honnêteté.** Le soleil est un point : les ombres ont des bords nets (pas de pénombre), et le bord adouci de la carte d'ombre au sol n'est que la moyenne de quelques rayons d'essai. L'horizon est plat sauf si vous modélisez le terrain et les bâtiments alentour. La réfraction suit l'atmosphère standard à l'altitude du site. Avant 1972, les dates suivent l'horloge de la base des fuseaux (qui pour certains lieux avant 1900 est l'heure moyenne locale) ; l'écart entre le temps de rotation de la Terre et l'heure d'horloge est prédit au-delà de 2025 et déplace le soleil de moins de 0,001 degré. Le fuseau automatique est celui du lieu représentatif le plus proche de la base, qui peut être faux à quelques dizaines de kilomètres d'une frontière de fuseau : vérifiez-le, ou nommez le fuseau. La température de couleur, l'intensité et l'exposition de la série sont des approximations d'ingénieur pour choisir les réglages de rendu, pas des mesures. Le lever et le coucher suivent la définition usuelle (le centre du soleil à 0,833 degré sous l'horizon) ; l'étude d'ensoleillement compte le centre du soleil au-dessus de 0 degré.

**Commandes.** `TerrainSun` (fenêtre ; l'action démarre sur *Placer le soleil*), `TerrainSunStudy` (démarre sur *Ensoleillement*), `TerrainSunSeries` (démarre sur *Série d'images*). En mode script, `-_TerrainSun` accepte l'action et les réglages comme options de ligne de commande, par exemple `-_TerrainSun Action Hours Date 2026-03-21 FirstDate 2026-03-21 LastDate 2026-03-21 Enter`.

## Python et scripts {#scripting}

L'API .NET publique est utilisable depuis le Python de Rhino : `import clr; clr.AddReference("Terra.Pipeline")`, puis `from Terra.Pipeline import TerraApi`. Voir le dossier `samples`. Les macros et RhinoScript peuvent appeler chaque commande avec ses options.

Dans Grasshopper, les composants Source, Audit, Area, Surface, Solid, Style, Build et Verify reprennent les pages de l'assistant. Chacun a les entrées dont il a besoin et, en entrées facultatives nommées par leur chemin (`Surface.MaxError`, `Solid.ShellThickness`, `Style.Water.Color` ...), chaque réglage de son groupe, du type du réglage ; une entrée non connectée laisse la valeur du travail. Area accepte un rectangle, un cercle ou un polygone, Surface accepte lignes de rupture, zones de détail et régions de re-détail sous forme de courbes, et Build et Verify fournissent les mêmes données de vérification, le rapport HTML et le JSON de provenance : un terrain construit dans Grasshopper est aussi auditable qu'un terrain construit par l'assistant. `Terrain Settings` règle n'importe quel réglage par son nom.

## Utilisation sans interface {#headless}

Tapez `terra help` pour la liste des commandes (une ligne chacune), `terra help <commande>` (ou `terra <commande> --help`) pour les options d'une commande, et `terra --version` pour la version. `--lang en|fr` règle la langue de n'importe quelle commande (`--french` équivaut à `--lang fr`). Une ligne de commande erronée donne un court message et l'usage, jamais une trace de pile ; ajoutez `--debug` pour voir les détails techniques. `terra sample terra-samples` écrit des données d'exemple dans un dossier (des dalles inventées pour les cas particuliers du guide, un LiDAR de ville inventé, un ancien fichier de projet) avec un `README.txt` qui dit quelle étape utilise quel fichier ; `--no-city` laisse de côté les 19 Mo de LiDAR de ville. L'outil en ligne de commande `terra` exécute la même chaîne sans Rhino : `terra ingest <fichiers ou dossiers>` (ce qu'est chaque fichier, par son contenu), `terra audit <fichiers> [--crs EPSG:n] [--set Input.TextColumns=x,y,z,class]`, `terra points <fichiers de nuages> [--bbox ...] [--classes 2,66,9]`, `terra build job.terrajob --export contour-dxf,shp,geojson`, `terra contours job.terrajob`, `terra export job.terrajob --format obj,stl,step,geotiff` (chaque fichier est relu et mesuré ; `geotiff` écrit la mosaïque virtuelle en un seul GeoTIFF pour toute sélection sans construire de surface : la zone du travail, `--rect xmin,ymin,xmax,ymax`, `--aoi nom`, `--aoi-file f`, `--tiles 1059_6306,...`, `--window col,ligne,colonnes,lignes`, `--whole-mosaic`, `--mask-aoi`, `--tif chemin`), `terra section job.terrajob`, `terra batch`, `terra serve` pour les hôtes qui l'appellent en HTTP. Chaque fichier écrit par l'outil porte la mention de la source (commentaire et texte DXF, description SVG, ligne de commentaire CSV, champ SOURCE du shapefile, description GeoTIFF) et a un fichier JSON de provenance et un rapport HTML à côté ; `terra imagery --bbox ... --out dossier [--resolution 0.5] [--offline]` pour les orthophotographies IGN facultatives. Une option que terra ne connaît pas est refusée avec l'usage de la commande (message E1280) au lieu d'être ignorée, et aucune commande ne fait un fichier ou un dossier d'un mot qui commence par deux traits d'union. `terra audit` écrit sa feuille dans le dossier courant sous le nom `terra-audit-<nom des données>.html`, ou là où `--out` le dit (un dossier, ou un fichier qui finit par `.html`).

## Plantes et jardins {#plants}

Terrain Builder peut choisir des plantes pour un site, disposer un massif sur le terrain et établir le calendrier de plantation et d'entretien. Il fonctionne pour **n'importe quel endroit de la Terre** : rien n'est lié à un pays, le climat et l'hémisphère viennent de la position du modèle (ou de ce que vous saisissez), et les saisons sont justes des deux côtés de l'équateur : un massif à Valparaiso a son printemps en septembre, un massif à Utrecht en mars. Deux commandes font le travail : `TerrainGarden` et `TerrainGardenSchedule`.

**Un mot honnête sur le tableau des plantes.** Le tableau d'environ 3 500 plantes (arbres, arbustes, vivaces, annuelles, bulbes, graminées, fougères, grimpantes, plantes grasses, bambous, plantes d'eau et plantes alimentaires) a été rédigé pour Terrain Builder d'après des connaissances botaniques et horticoles générales. Il donne des classes et des plages, jamais des mesures : une classe de hauteur adulte, une plage de zones de rusticité, des classes climatiques, des besoins en lumière et en eau, des saisons de floraison. Chaque ligne porte une marque de *confiance* (élevée, moyenne, faible) qui dit jusqu'où on peut s'y fier ; la plupart sont moyennes. C'est une approximation rédigée. Elle **ne fait pas autorité** : faites vérifier les plantes sur lesquelles vous comptez par un horticulteur local ou l'autorité nationale compétente, surtout les listes de plantes indigènes et envahissantes (les régions sont larges ; les listes locales diffèrent). Les noms français ne sont donnés que lorsqu'un nom est connu ; sinon le nom latin est affiché.

### Planifier et planter un massif : `TerrainGarden`

1. **Le site.** Une fenêtre s'ouvre, en quatre étapes. La première décrit le lieu : son *climat* (une classe de Köppen, ou automatique d'après la position du modèle), la *région du monde* (pour distinguer plantes indigènes, introduites et envahissantes), la *lumière* sur le massif, l'*humidité du sol* et la *réaction du sol* (acide, neutre ou calcaire), si le massif est *arrosé*, et ce que vous voulez : *plantes indigènes seulement*, *écarter les plantes envahissantes* (coché par défaut), *écarter les plantes toxiques*, et des objectifs comme les abeilles et les papillons, la faune, les plantes alimentaires et peu d'arrosage. Sous *Plus de réglages* se trouvent la zone de rusticité, la latitude et la longitude, les embruns et la plante la plus haute admise. Une ligne montre ce qui a été déduit : classe climatique, zone de rusticité, région, pluie, hivers les plus froids et dates de gel estimées. Cela vient de préréglages de la classe climatique ; une cour ou une haute vallée peut donc différer d'une zone ou plus : modifiez si vous savez mieux.
2. **Les plantes.** Cherchez par nom en anglais, en français ou en latin (*lavande*, *érable*, *tomate*, *Quercus*). Les plantes adaptées au site viennent en premier ; sélectionnez-en une pour voir sa hauteur, sa rusticité, sa lumière, son eau, d'où elle est indigène, si elle est signalée envahissante, sa valeur pour les pollinisateurs et la faune, ses bons voisins et la confiance de sa ligne. *Ajouter* la met dans la liste, où vous réglez sa part du massif et un nombre exact si vous le souhaitez. *Suggérer des plantes* laisse le programme choisir un ensemble étagé et varié (arbustes et petits arbres, vivaces et graminées, couvre-sol et bulbes, un par genre, floraison étalée sur l'année quand les pollinisateurs sont un objectif) adapté au site. *Sorte de plante* limite la recherche et la suggestion, et *Plantes à suggérer* fixe le nombre de sortes.
3. **La disposition.** Choisissez le *style de plantation* (masses naturelles, rangs droits, quinconce formel ou semis naturel), si le massif est *vu de* un côté (grandes plantes au fond) ou de tous les côtés (grandes plantes au centre), la *densité de plantation* (1 signifie que les plantes se touchent à peine adultes), la *taille à la plantation* (graines, godets, plantes en pot ou grandes plantes), *montrer le jardin après (années)* (0 tel que planté, 5 après cinq ans, -1 adulte) et le *niveau de détail*. La date montrée (sous *Plus de réglages*) décide des feuilles, des fleurs et des fruits : un érable est nu en janvier à Berne et en pleines feuilles en janvier à Valparaiso.
4. **Le calendrier.** Un tableau mois par mois des tâches pour les plantes choisies sur ce site, et le choix de l'enregistrer après la plantation en fichier tableur (CSV), en fichier calendrier (ICS) ou les deux.

Appuyez sur **Dessiner le massif** et sélectionnez la courbe fermée qui dessine le massif (puis, si vous voulez, des courbes d'îlots à laisser libres). **Retour** revient à la fenêtre et **Quitter** arrête. Si le terrain n'a pas été fait par Terrain Builder, on vous demande de sélectionner la surface ou le maillage sur lequel se placer.

Les plantes sont posées à la hauteur du terrain. Ce sont des **instances de blocs partagés**, comme les arbres : une définition de bloc par sorte de plante, variante de forme, classe de taille et aspect saisonnier ; un massif de mille plantes n'ajoute donc que quelques dizaines de définitions. Le massif lui-même est une plaque de sol sur le calque `Terrain::Garden beds` qui conserve toute la recette, de sorte que le calendrier peut être refait plus tard. Les plantes sont sur `Terrain::Plants`. Les arbres de la liste d'arbres (`TerrainTree`) sont dessinés avec le même générateur et la même courbe de croissance ; les autres arbres, conifères et palmiers utilisent la forme d'arbre la plus proche de cette liste, et les arbustes, fleurs, graminées, fougères, plantes grasses, bambous, couvre-sol et plantes d'eau ont leurs propres générateurs. Tout peut être annulé avec Annuler de Rhino.

Après la plantation, des avertissements nomment les problèmes : une plante non rustique ici, une plante signalée envahissante dans la région, une plante qui demande de l'arrosage, des plantes toxiques si vous avez demandé de les éviter, des plantes plus hautes que votre limite, des couples que les conseils traditionnels séparent (ces conseils sont souvent anecdotiques), un massif peu varié, et les plantes qui n'ont pas trouvé place. Un résumé donne la valeur pour les pollinisateurs, les mois avec des fleurs pour pollinisateurs et la part de plantes indigènes.

### Le calendrier : `TerrainGardenSchedule`

Sélectionnez des massifs ou des plantes faits avec `TerrainGarden` (ou appuyez sur Entrée pour utiliser tous les jardins du document). La fenêtre montre le calendrier de leurs plantes ; choisissez ce qu'il faut enregistrer. Le calendrier liste, d'après les dates de gel et le climat mensuel du site : semis à l'abri et en place, mise en place des plants, plantation d'arbres, d'arbustes, de vivaces et de bulbes, taille et coupe, fertilisation, paillage, arrosage mois par mois (litres par mètre carré en plus de la pluie), division, suppression des fleurs fanées, protection contre le gel et récolte. Tout est exprimé en saisons locales : les dates se déplacent d'un demi-an au sud de l'équateur, et là où il n'y a pas de gel la saison des pluies et les mois frais tiennent lieu de printemps et d'automne. Les dates de gel sont des estimations d'après les températures mensuelles et peuvent être décalées de deux à trois semaines. Le fichier tableur utilise des dates ISO (année-mois-jour) et le fichier calendrier est un fichier iCalendar standard d'événements sur la journée.

### Les réglages, un par un

*Climat du site* et *Région du monde* (automatique ou choisie) ; *Lumière sur le massif* ; *Humidité du sol* ; *Réaction du sol* ; *Le massif est arrosé* ; *Plantes indigènes seulement* ; *Écarter les plantes envahissantes* ; *Écarter les plantes toxiques* ; les objectifs *Bon pour les abeilles et les papillons*, *Bon pour la faune*, *Plantes alimentaires* et *Peu d'arrosage* ; *Plantes choisies*, *Sorte de plante* et *Plantes à suggérer* ; *Style de plantation*, *Vu de*, *Densité de plantation*, *Taille à la plantation*, *Montrer le jardin après (années)* et *Niveau de détail* ; *Enregistrer le calendrier* et *Année du calendrier (0 = cette année)*. Les réglages avancés (zone de rusticité, latitude, longitude, sel, plante la plus haute, autres objectifs, bordure libre, bord avant, variantes de forme, tolérance de taille, limite de plantes, graine aléatoire, avertissements, efficacité de l'arrosage, arrosage dans le calendrier) sont sous *Plus de réglages*, qui a une zone de recherche comprenant l'anglais et le français.

Des exemples qui tournent dans le monde : pour Kyoto un érable du Japon sous un cerisier, pour Nairobi un massif d'agapanthes et de tritomes, pour Austin un massif de sauges et de yuccas résistant à la sécheresse, pour Utrecht une bordure de lavande et d'échinacées, pour Berne un massif d'aromatiques avec thym et sauge, pour Valparaiso un massif de palmier du Chili et d'arbustes méditerranéens.

### Ce que le programme ne peut pas savoir

Le climat est un préréglage de la classe sauf si vous donnez des chiffres mesurés ; le tableau est une approximation ; le sol local, l'ombre des bâtiments, le vent, les poches de gel et la pression des maladies ne sont pas modélisés ; les listes d'indigènes et d'envahissantes sont par grande région. Prenez le résultat pour un plan de départ bien informé, pas pour un remplacement des conseils locaux.

## Accessibilité {#accessibility}

L'assistant se pilote au clavier : Tab et Maj+Tab passent d'un contrôle à l'autre, Alt+0 ouvre l'écran rapide, Alt+1 à Alt+3 les étapes, Alt+F la recherche de réglages, Échap ferme, F1 ouvre l'aide. La taille du texte se règle avec `TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...* et *TextSize* (75 % à 200 %). Les couleurs respectent les rapports de contraste WCAG et aucune information n'est portée par la seule couleur.

## Dépannage {#troubleshooting}

### Les messages que vous rencontrerez en premier {#troubleshooting-messages}

Chaque message a un code (une lettre et un nombre). **E** arrête la construction, **W** est une remarque que vous pouvez accepter, **I** est une information. Cherchez le code dans la première colonne.

| Code | Ce qu'il dit | Que faire |
|---|---|---|
| E101 | Le fichier n'est pas un format d'altitude ou de nuage de points reconnu | Ajoutez un raster GeoTIFF, grille ASCII, BIL, HGT ou IMG, ou un nuage de points LAS, LAZ ou COPC |
| E201 | Aucun système de coordonnées dans le fichier | Tapez le système de coordonnées dans *{{label:Place.Crs}}* (réglage `Place.Crs`), ou cochez *zone de carte automatique* dans la zone *Où ?* ; le plug-in ne devine jamais un pays |
| E203 | Le calage de la dalle, son nom et son fichier associé divergent | Téléchargez à nouveau la dalle, ou retirez le fichier associé qui appartient à une autre dalle |
| W800 | Le fichier n'indique aucun système de coordonnées | Vérifiez que le système que vous avez nommé est celui des données |
| W801 | Le nuage de points n'a pas de classification | Utilisez un fichier avec une classe sol, ou assurez-vous que les points sont du sol nu |
| W804 | Un raster en degrés a été rééchantillonné | Rien à faire : les altitudes des nouveaux nœuds sont interpolées, et le rapport le dit |
| E802 / E805 | Les colonnes du texte, ou la position d'une dalle d'altitude, ne sont pas comprises | Nommez les colonnes dans `Input.TextColumns` ; donnez à la dalle son nom habituel, comme `N45E006.hgt` |
| E150 | Des endroits de la zone n'ont pas de données | Appuyez sur *Combler les vides (recommandé)*, ou *Les garder comme trous*, ou choisissez une zone plus petite |
| W302 | Des nœuds n'ont pas de données | Acceptez, ou choisissez le traitement des vides à l'étape Vides |
| W120 | Deux dalles se recouvrent | Acceptez (la règle appliquée est écrite), ou changez la règle de recouvrement |
| W305 | La zone est loin de l'origine de Rhino | Utilisez une origine locale du modèle (Origine, centre de la zone) |
| E140 | Trop de faces | Utilisez un niveau de détail adaptatif, choisissez une zone plus petite, ou appuyez sur *Baisser le détail* |
| E050 / E051 | Des remarques doivent être prises en compte avant la construction, ou sont réglées pour la bloquer | Acceptez-les dans la liste des contrôles, ou corrigez leur cause ; *{{label:Audit.WarnPolicy}}* (réglage `Audit.WarnPolicy`) choisit laquelle |
| E402 | La vérification a échoué | Rien n'est marqué vérifié ; ouvrez le rapport pour voir quels nœuds diffèrent |
| E180 | Le travail enregistré vient d'une version plus récente | Mettez à jour le plug-in dans le Gestionnaire de paquets de Rhino, puis rouvrez le travail |
| E1040 | Le lieu ou la position n'a pas été compris | Tapez `Valparaíso, Chili`, `-33,05 -71,60`, une position UTM comme `31U 500000 5770000`, ou un plus code |
| E1041 | Le lieu n'est pas dans la liste intégrée | Ajoutez le pays (`Nom, Pays`), tapez des coordonnées, ou activez la recherche de lieu en ligne |
| W1046 | La zone est large pour un seul fuseau de carte | Choisissez une zone plus petite, ou nommez un système de coordonnées adapté à toute la zone |
| E603 | L'index des dalles a répondu dans un format inconnu | Le service a peut-être changé : utilisez un fichier d'index enregistré ou téléchargez les dalles à la main |
| E1050 | Un service a besoin d'internet et vous ne l'avez pas autorisé | Cochez *{{text:env.opt.OnlineConsent}}* dans la fenêtre du rapport de site, ou activez *{{label:Env.OnlineConsent}}* dans les réglages (réglage `Env.OnlineConsent`) |
| E1051 | Le mode hors ligne est actif et rien n'est enregistré pour ce lieu | Désactivez le mode hors ligne et autorisez une fois l'usage en ligne ; les réponses sont ensuite enregistrées sur l'ordinateur |
| W1087 | Le soleil est sous l'horizon au moment choisi | Choisissez une heure où le soleil est levé, ou acceptez l'aspect nocturne |
| E1081 | La caméra est inutilisable | Choisissez une autre vue, ou éloignez la caméra de sa cible |
| E1082 | Une qualité, une vue ou un format de fichier est inconnu | Choisissez l'un des noms listés dans le message |
| E1083 | Un fichier écrit a échoué à son propre contrôle | Rien n'a été écrit ; essayez un autre format et joignez la scène à votre signalement |
| E1099 | La scène est trop grande pour être rendue | Rendez une zone plus petite ou choisissez la qualité Brouillon |

**Le plug-in n'apparaît pas ou ne se charge pas.** Redémarrez Rhino une fois après l'installation. Lancez `TerrainAbout` : il affiche la version et le Rhino trouvé. Si la commande est inconnue, ouvrez `_PackageManager`, cherchez *terrain-builder* et vérifiez qu'il est installé et activé pour Rhino 8 ; Rhino 7 et les versions plus anciennes ne peuvent pas le charger. Si la commande existe mais que le panneau n'apparaît pas, lancez `TerrainPanel`.

**Comment signaler un problème.** Envoyez : la ligne affichée par `TerrainAbout` (version, Rhino, environnement d'exécution), le code du message et son texte (sélectionnez-le dans l'historique de commandes et copiez-le), les étapes suivies, le fichier journal (`TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, puis *Journal* ouvre son dossier) et, si vous pouvez le partager, le `.terrajob` du modèle. N'envoyez jamais un modèle que vous n'avez pas le droit de partager.

### Plus de détails sur des problèmes précis {#troubleshooting-more}

- **E101** format non reconnu : choisissez un raster GeoTIFF, ASCII, BIL/ENVI, Surfer, HGT, Erdas IMG ou un nuage de points LAS/LAZ/COPC/PLY/PCD/E57/texte.
- **W800** le fichier n'a pas de système de coordonnées : celui du travail est utilisé ; indiquez celui de la source s'il est autre. **W801** pas de classification : chaque point reçoit `Input.ClasslessAs`. **W804** le raster a été rééchantillonné. **E802** colonnes du texte non comprises : renseignez `Input.TextColumns`. **E805** position de la dalle HGT inconnue : renseignez `Input.HgtWestLon` et `Input.HgtSouthLat`.
- **E203** le calage contredit le nom ou le fichier associé : retéléchargez la dalle.
- **La construction a été arrêtée** (une petite fenêtre avec des boutons au lieu d'un code) : **E150**, « Votre zone a N endroits sans données (x %) », propose *Combler les trous (recommandé)* (interpolation, marqués et sur leur propre calque), *Les garder comme des trous* (grille exacte) et *Annuler* ; les limites de taille et de temps (E140, E182 à E185) proposent *Choisir une zone plus petite* et *Baisser le niveau de détail*. Le choix est appliqué et la construction reprend aussitôt. La ligne de commande dit la même chose simplement, avec l'endroit du premier problème sur la carte. Tout autre code garde son texte suivi de « La construction a été arrêtée. Les détails sont dans le rapport. »
- **E140** trop de faces : utilisez un mode adaptatif, augmentez e, réduisez la zone ou relevez le budget.
- **Vérification échouée (E402)** : rien n'est marqué vérifié ; ouvrez le rapport pour voir les nœuds en cause.

Le journal se trouve dans le dossier ouvert par `TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, puis `Log`. Il n'y a pas de télémétrie. Tout ce qui peut utiliser internet est désactivé tant que vous ne l'activez pas, et la liste complète est générée à partir des listes de fournisseurs :

{{network-statement}}

## Crédits et licences {#credits}

Données d'altitude : le crédit et la licence des données que vous chargez sont écrits dans chaque rapport et chaque export, comme le fournisseur les énonce. La dalle d'exemple du tutoriel est : IGN, Programme LiDAR HD, Licence Ouverte / Etalab 2.0. Orthophotographies, si vous activez l'imagerie IGN : IGN, BD ORTHO (Géoplateforme), Licence Ouverte / Etalab 2.0 ; la mention est écrite dans chaque rapport et chaque export. Le modèle reproduit les données fournies et n'est pas plus précis que sa source. Les composants tiers sont listés dans THIRD-PARTY-NOTICES.md.

Matériaux et ciels : les textures de la bibliothèque de matériaux et les ciels de la série sont générés par Terrain Builder lui-même (motifs procéduraux, modèle de ciel de Preetham) ; ils sont donc libres de droits tiers et publiés sous CC0 1.0 ; rien n'est téléchargé.

## La ville : bâtiments et autres structures à partir du LiDAR {#city}

`TerrainCity` transforme un nuage de points LiDAR en ville : chaque bâtiment avec son contour, sa hauteur et son toit, plus les annexes, tours, murs, clôtures et ponts. Cela fonctionne pour tout lieu de la Terre couvert par du LiDAR ; aucun pays, aucun système de coordonnées ni aucune langue des données n'est supposé. Il faut quatre choses : un nuage de points (fichiers LAS, LAZ ou COPC, ou nuages de points déjà dans le modèle Rhino), le système de coordonnées des points (lu dans le fichier ; si le fichier n'en nomme aucun, vous en saisissez un, rien n'est supposé), la partie des données voulue (tout, à l'intérieur d'une courbe ou d'un rectangle) et, au choix, un endroit où écrire un fichier.

**Démarrage rapide (n'importe où).** Lancez `TerrainCity`. *1 Données* : choisissez *Fichiers de nuage de points*, appuyez sur *Ajouter des fichiers...* et prenez les dalles, par exemple, d'Utrecht, Valparaíso, Nairobi, Kyoto, Berne ou Austin. La page dit quel système de coordonnées les fichiers nomment (ou en demande un). *2 Que construire* : choisissez *Vrais toits* ou *Blocs* et cochez ce qu'il faut chercher d'autre. *3 Vérifier et construire* : la page dit en mots simples ce qui va se passer (unités converties en mètres, classes utilisées ou calculées, dalles, mémoire et durée) et construit. Les bâtiments apparaissent en un maillage chacun sur des calques sous `Terrain Builder::City`, toits et murs de couleurs différentes ; chaque objet porte son identifiant, son type, sa forme de toit et sa hauteur en texte utilisateur. *Retour* revient d'une page, *Quitter* ferme (en demandant d'abord si vous avez changé quelque chose) ; chaque page défile et la fenêtre tient sur un petit écran avec une mise à l'échelle de 150 %.

**Niveaux de détail.** *Blocs* (LoD1) extrude chaque contour jusqu'à un toit plat à la hauteur du toit. *Vrais toits* (LoD2) ajuste des plans aux points du toit et nomme la forme : plat, un pan, deux pans, quatre pans ou mansarde. Là où les points ne permettent pas un toit (toits en croix, dômes, trop peu de points), le bâtiment est fait en bloc et le rapport dit combien ; rien n'est deviné.

**Classes.** En mode *Automatique*, les classes du fichier sont utilisées quand il en a (sol 2, bâtiment 6, tablier de pont 17, structures 64) ; un fichier qui ne marque que le sol voit ses bâtiments et plantes distingués d'après leur forme ; un fichier sans classes est entièrement classé (filtre morphologique progressif du sol, analyse locale de plans et de lignes, régions de toit). *Toujours utiliser les classes du fichier* et *Ignorer les classes* forcent un choix. Les résultats auto-classés sont bons à environ un espacement de points près sur le contour ; les petits objets (quelques mètres carrés) demandent environ 8 points par mètre carré.

**Unités.** Pieds, pieds US et mètres sont tous gérés : coordonnées et altitudes sont converties en mètres pour le travail, et les exports reviennent aux unités du système de coordonnées (CityJSON et IFC indiquent l'unité). Un fichier en degrés est refusé avec la suggestion d'un système métrique.

**Ce qui est trouvé.** Bâtiments ; annexes (petits bâtiments) ; tours et cheminées (hautes et minces) ; murs (pleins, d'épaisseur mesurée) ; clôtures (minces et ajourées, d'épaisseur nominale car les points ne la montrent pas) ; ponts (par la classe 17 ou, sans elle, par des tabliers plats et allongés qui rejoignent le sol à leurs extrémités). Des maisons en bande sans espace entre elles et de même hauteur de toit forment un seul bloc.

### `TerrainCity` {#city-build}

Construit la ville et la met dans le modèle. En interactif la boîte de dialogue s'ouvre ; en script, la commande demande la source (Fichiers ou Document), le détail (Blocs ou Toits) et le fichier. Le gros du travail se fait en arrière-plan (Échap l'arrête et rien n'est ajouté). Un seul Annuler défait le résultat. La ville est aussi enregistrée dans le document pour que les autres commandes la retrouvent, avec ce à partir de quoi elle a été construite.

### `TerrainCityEdit` {#city-edit}

Sélectionnez un objet puis choisissez ce qu'il faut changer : *Hauteur* (point le plus haut au-dessus de la base), *Egout* (bord de toit le plus bas), *Base*, *Toit* (plat, un pan, deux pans, quatre pans, mansarde, avec une pente), *Pente*, *Contour* (choisir une courbe fermée), *Deplacer*, *Type*, *Verrou*, *Supprimer*, *Reinitialiser*, *Annuler*, *Retablir*. Seul le maillage de cet objet est remplacé. Un objet modifié ou verrouillé garde sa modification quand la ville est mise à jour.

### `TerrainCityUpdate` {#city-update}

Relit les mêmes sources et ne change que ce qui a changé : un bâtiment dont les points et les réglages sont les mêmes n'est pas touché (il n'est même pas recalculé) ; un bâtiment modifié est refait avec son identifiant ; un nouveau est ajouté ; un disparu est retiré. Les objets que vous avez modifiés ou verrouillés sont conservés (marqués *stale* ou *orphan*) quand *Garder mes modifications* est activé. La commande dit combien étaient inchangés, modifiés, nouveaux et supprimés.

### `TerrainCityExport` {#city-export}

Écrit la ville, ou les objets sélectionnés, en CityJSON 1.1 (solides avec surfaces de toit, de mur et de sol, dans les unités du système de coordonnées), IFC4 (bâtiment, toit, mur et dalle avec la conversion de carte), OBJ avec MTL, glTF 2.0 (`.gltf` et binaire `.glb`, axe y vers le haut) ou DXF (3DFACE sur des calques par type et surface). Chaque fichier est relu et vérifié avant d'être conservé ; un fichier qui échoue à sa propre vérification n'est pas écrit.

### `TerrainCityReport` {#city-report}

Affiche le rapport : objets par type, formes de toit, surface d'emprise, volume enclos et empreinte de la géométrie (les mêmes données donnent toujours la même empreinte).

### `terra city` (ligne de commande) {#city-cli}

`terra city FICHIER.laz [autres fichiers] --crs EPSG:25832 --out city.json --export cityjson city.city.json --export ifc city.ifc` construit la ville sans Rhino et affiche le rapport (ajoutez `--french` pour le français). Options : `--lod 1|2`, `--classes auto|file|self`, `--cell mètres`, `--min-height`, `--min-area`, `--no-sheds`, `--no-towers`, `--no-walls`, `--no-fences`, `--no-bridges`, et `--update city.json` pour mettre à jour une ville enregistrée (seuls les bâtiments modifiés sont refaits). Le système de coordonnées est lu dans les fichiers ; `--crs` n'est nécessaire que s'ils n'en nomment aucun (rien n'est supposé). Code de sortie 0 en cas de succès, 2 pour une option erronée, 3 quand la construction est bloquée (le message dit pourquoi).

### Réglages {#city-settings}

Tous les réglages de la ville sont dans la liste des réglages de l'assistant (cherchez « toit », « clôture », « mémoire », « roof », « fence », « memory ») et dans `TerrainSet` sous la forme `City.*`. Les courants sont *Niveau de détail*, *Classement des points*, *Bâtiment le plus bas*, *Plus petit bâtiment* et les interrupteurs *chercher*. Le budget mémoire décide quand une grande zone est découpée en dalles : chaque dalle est construite avec une marge et un bâtiment n'est gardé qu'une fois, dans la dalle qui contient son centre.

### Limites {#city-limits}

- Les toits viennent des points : avec moins d'environ 4 points par mètre carré un bâtiment devient un bloc. Le débord de toit n'est pas modélisé (le contour est le contour du toit).
- Les toits en croix (un bâtiment en L à deux faîtages), les dômes et les toits courbes sont faits en blocs. Plusieurs niveaux de toit plat sur un même bâtiment font un seul bloc.
- Des maisons en bande sans espace ne font qu'un bâtiment. Les cours d'au moins 8 mètres carrés sont conservées comme trous.
- Sans classes, une marche de terrain de plus de 5 m à côté d'un plateau étroit peut être prise pour un bâtiment. Les petits objets issus de données non classées ont un contour bon à environ un espacement de points près.
- Les clôtures et murs minces ne sont trouvés que là où le fichier les marque (classe 64) ou là où les points forment une longue ligne mince ; l'épaisseur est mesurée pour les murs et nominale pour les clôtures.
- Les hauteurs sont celles des points : rien sous un bâtiment n'est connu, le sol dessous est donc interpolé à partir des alentours.

## Données du site et rapport : météo, climat, sol et aléas {#env}

`TerrainReport` établit le **rapport de site** de l'endroit où se trouve votre modèle : où il est, son fuseau horaire et son soleil, la météo actuelle et des prochains jours, le climat calculé à partir des années passées, le sol et les aléas. Il fonctionne pour n'importe quel endroit de la Terre. Il ne suppose jamais un pays : le lieu vient de votre fichier Rhino (son point d'ancrage terrestre, ou la position d'un modèle Terrain Builder), de coordonnées saisies dans une notation usuelle, ou d'un nom de lieu comme Utrecht, Valparaíso, Nairobi, Kyoto, Berne ou Austin. Le rapport est une page web avec deux graphiques (un diagramme climatique et une rose des vents), un fichier texte, un fichier de données (JSON) et le tableau mensuel (CSV), en français ou en anglais, en unités métriques ou impériales.

**Votre autorisation d'abord.** Les chiffres de météo, d'altitude, de sol et de séismes viennent de services publics en ligne : le rapport demande donc Internet. Terrain Builder ne contacte **jamais** un service tant que vous n'avez pas coché *Autoriser Terrain Builder à utiliser Internet pour les données du site* (page 2 de la fenêtre, réglage `Env.OnlineConsent`). La fenêtre montre la liste exacte des services qu'il contacterait, ce qu'il envoie à chacun et la licence de leurs données ; la liste est générée à partir des mêmes fiches que celles qu'utilise le programme, elle ne peut donc pas dire une chose et en faire une autre. Seules la **latitude et la longitude du site, arrondies** (2 décimales font environ 1,1 km ; vous pouvez choisir de 0 à 4) et, si vous en avez donné une, l'altitude sont envoyées ; pour une recherche de lieu, seulement le nom saisi. Aucun nom de fichier, aucun modèle, aucun nom de compte, aucune liste de vos fichiers n'est jamais envoyé, et le nom du client est générique. *Travailler hors ligne* (`Env.OfflineMode`) prime sur l'autorisation : rien n'est envoyé du tout.

**Copies enregistrées et hors ligne.** Chaque réponse est enregistrée sur votre ordinateur avec sa date (dossier `TerrainBuilder/envcache` dans le dossier de données locales d'application de votre profil, ou le dossier de votre choix) : la même question n'est pas posée deux fois et un rapport fait en ligne peut être refait hors ligne avec les mêmes chiffres. Une copie est récente pendant 1 heure (météo), 1 jour (séismes), 90 jours (climat) ou un an (sol, altitude, recherche de lieu). Sans autorisation, ou hors ligne, une ancienne copie est quand même utilisée et le rapport le dit avec sa date (message W1056). Sans aucune copie, le rapport dit exactement pourquoi cette partie manque (E1050 pas d'autorisation, E1051 mode hors ligne) et donne quand même tout ce qui n'a pas besoin d'Internet : le fuseau horaire du lieu connu le plus proche, le lever et le coucher du soleil, la durée du jour au fil de l'année (jour et nuit polaires compris) et une zone climatique grossière d'après la latitude, clairement marquée comme une estimation. `TerrainEnvCache` affiche, ouvre ou supprime les copies enregistrées.

### `TerrainReport` {#env-report}

Les exécutions interactives ouvrent la fenêtre. **1 Où est le site ?** (du fichier Rhino, coordonnées que je saisis, ou un nom de lieu ; altitude ; fuseau horaire, avec *Choisir pour moi*), **2 Données et vie privée** (quoi charger, l'autorisation, le mode hors ligne, l'arrondi des coordonnées, les unités, le texte de consentement) et **3 Le rapport** (quels fichiers, l'ouvrir, garder un résumé dans le fichier Rhino, ajouter une note au modèle, et *Autres réglages* avec une zone de recherche). *Retour* revient d'une page, *Quitter* sort sans rien faire ; chaque page défile et la fenêtre tient sur un petit écran. Un bouton de la page 1 ouvre à la place le rapport de vérification de la dernière construction du terrain (ce que faisait cette commande avant le rapport de site). Dans un script, la commande demande *Report* ou *BuildReport*, puis affiche un menu des mêmes réglages ; Entrée établit le rapport. Le travail se fait en arrière-plan et Échap l'arrête ; rien n'est écrit si vous l'arrêtez.

Le rapport contient ces sections. **Résumé** : lieu, altitude, fuseau horaire, zone climatique, zone de rusticité, sol, le niveau d'aléa le plus haut et tous les avertissements. **Lieu et heure** : coordonnées et leur origine, l'hémisphère et la saison actuelle, l'altitude et sa source, le fuseau horaire et la façon dont il a été choisi (le fuseau que le service météo nomme pour les coordonnées, sinon le lieu connu le plus proche, signalé quand il peut être faux près d'une frontière), l'heure locale, le lever et le coucher du soleil aujourd'hui, le jour le plus long et le plus court avec la hauteur du soleil à midi. **Météo actuelle et prévisions** : température et ressenti, humidité, vent avec sa direction et ses rafales, pression, nuages, et les jours à venir. **Climat** : à partir de valeurs quotidiennes des 3 à 30 dernières années complètes (10 par défaut) : maximums, minimums et moyennes mensuels, pluie et jours de pluie, vent, énergie solaire sur une surface horizontale, degrés-jours de chauffage et de refroidissement (base 18 degrés Celsius par défaut), jours de gel, jours chauds, jours de végétation, les extrêmes avec leurs dates, la zone de Köppen-Geiger, la zone de rusticité USDA, le diagramme climatique et la rose des vents. **Sol** : sable, limon et argile et la classe de texture USDA, acidité, carbone organique, densité apparente, capacité d'échange, azote, le drainage et le groupe hydrologique typiques de cette texture. **Aléas** : séismes dans un rayon (100 km par défaut, magnitude 4,5 et plus, 30 ans), et chaleur, froid, fortes pluies, vent fort, sécheresse et site de basse altitude, chacun avec un niveau (aucun signalé, faible, modéré, élevé) et les chiffres sur lesquels il repose ; les règles des niveaux sont imprimées dans le rapport. **Sources des données**, **Utilisation du réseau** (les adresses exactes envoyées) et **Limites**. Les crédits et licences imprimés à la fin sont ceux des services dont les données figurent dans le rapport, repris de leurs propres conditions.

Quand vous gardez un résumé dans le fichier Rhino (réglage `Env.StoreInDocument`, activé par défaut), le lieu, le fuseau horaire et la zone climatique sont stockés dans le fichier sous forme de texte (`Terra.Env.Summary`, et `Terra.Site.TimeZone`, que lisent les outils du soleil), et `Annuler` les retire. *Ajouter une note de texte au modèle* ajoute les mêmes faits en texte sur le calque `Terrain::Site`, dimensionné en mètres quelles que soient les unités du fichier.

### `TerrainEnvCache` {#env-cache}

Choisissez *Afficher ce qui est enregistré*, *Ouvrir le dossier* ou *Supprimer les copies enregistrées* (une confirmation précède la suppression). Seules les réponses des services en ligne sont touchées. Les supprimer ne gêne rien : elles sont rechargées quand vous l'autorisez.

### `terra env` (ligne de commande) {#env-cli}

`terra env --lat -33.04 --lon -71.62 --online --out rapport` établit le même rapport sans Rhino et écrit les fichiers ; sans `--out` il affiche le rapport texte. `terra env --place "Kyoto"` prend un nom de lieu (un nom de la liste intégrée n'a pas besoin d'Internet ; tout autre nom demande `--online`). Rien ne passe sur le réseau sans `--online` ; `--offline` n'utilise que les copies enregistrées. Autres options : `--elevation M`, `--zone ZONE`, `--refresh`, `--cache DIR`, `--topics all|elevation,weather,climate,soil,hazards`, `--years N`, `--forecast-days N`, `--base-temp C`, `--decimals N`, `--units metric|imperial`, `--format html|text|json|all`, `--french`. `terra env providers` liste les services, leurs licences et le texte de consentement ; `terra env cache [--clear]` affiche ou vide les copies enregistrées ; `terra report --site ...` équivaut à `terra env ...`. Le code de sortie est 0 quand un rapport a été fait, 2 pour une mauvaise option, 3 quand le lieu était inutilisable ou quand quelque chose a été demandé aux services en ligne et que rien n'a pu être chargé.

### Réglages {#env-settings}

Tous les réglages sont dans la liste des réglages (cherchez « weather », « consent », « offline », « soil », « météo », « sol ») et dans `TerrainSet` sous `Env.*` : l'autorisation et le mode hors ligne, le lieu (mode, latitude, longitude, nom, altitude, fuseau horaire), ce qu'il faut inclure, les années d'historique, les jours de prévisions, la température de base des degrés-jours, le rayon, la magnitude et les années des séismes, l'arrondi des coordonnées envoyées, les unités, les fichiers, le dossier et la taille des copies enregistrées, le délai d'attente et le dossier des rapports. Un préréglage partagé ne porte jamais votre autorisation ni un lieu.

### Limites {#env-limits}

- Les valeurs de météo, de climat et d'altitude décrivent une maille du service (environ 9 à 25 km pour l'historique, 90 m pour l'altitude), pas des mesures sur votre site. Collines, vallées, côtes et villes peuvent différer beaucoup. Donner votre propre altitude ajuste les valeurs météo à cette hauteur.
- Les chiffres du climat viennent d'un nombre limité d'années ; une courte période donne des zones de rusticité grossières et manque les extrêmes rares.
- Le sol est une carte modélisée à mailles de 250 m, sur les 30 premiers cm seulement. Ce n'est pas un relevé de votre parcelle et cela ne doit pas servir à dimensionner des fondations ni à la géotechnique.
- Les niveaux d'aléa sont des règles pratiques de Terrain Builder appliquées à des relevés passés. Inondations, glissements de terrain, incendies de forêt, tsunamis, volcans et charges de neige ne sont pas évalués ; utilisez les cartes officielles et la réglementation de votre pays.
- Les services Open-Meteo gratuits sont réservés à un usage non commercial ; un usage commercial demande un abonnement auprès d'Open-Meteo. SoilGrids n'accepte que quelques requêtes par minute : un rapport avec le sol peut donc être plus long un jour chargé. Les services peuvent changer ou refuser ; les copies enregistrées gardent de quoi un rapport a été fait.
- Les fuseaux horaires viennent d'une base intégrée ou du service météo ; près d'une frontière ou en pleine mer ils peuvent être faux et le rapport le dit. Les règles de l'heure d'été peuvent changer après cette version.
- La fenêtre et les commandes Rhino ont été compilées mais pas exécutées par leur auteur ; les étapes de vérification sont dans `docs/RHINO_VERIFICATION.md`, section « Données du site et rapport ».
