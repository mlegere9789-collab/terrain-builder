# Manuel de Terrain Builder {#manual}

Terrain Builder transforme les dalles d'altitude IGN LiDAR HD (ainsi que d'autres données d'altitude, des nuages de points et des photos) en un modèle de terrain 3D vérifié dans Rhino 8. Chaque modèle est accompagné d'un rapport qui indique, chiffres à l'appui, ce qui est exact et ce qui est interpolé. Utilisez la zone de recherche ci-dessus pour trouver un sujet ; appuyez sur F1 dans une page de l'assistant pour ouvrir la section correspondante.

## Démarrage rapide {#quick-start}

**Où est-il ?** Terrain Builder ajoute un panneau ancrable à Rhino 8 : ouvrez le menu **Panneaux** et choisissez **Terrain Builder** (ou faites un clic droit sur l'onglet d'un panneau). La commande `TerrainPanel` ouvre le même panneau et la commande `Terrain` ouvre l'assistant guidé (une fenêtre). Voir *Le panneau Terrain Builder* ci-dessous.

1. Lancez la commande `Terrain`. L'assistant s'ouvre sur l'**écran rapide** (Alt+0) : trois cartes et un grand bouton **Construire**. *1 Vos données* : *Ajouter un dossier...* ou *Ajouter des fichiers...* (ou déposez-les n'importe où) ; une ligne dit comment le contrôle s'est passé (*Les 24 contrôles sont réussis*, ou *3 remarques - à examiner*). *2 Votre zone* : la carte montre vos dalles. Une seule dalle d'au plus 4 millions de nœuds (1 km x 1 km à 0,5 m) est choisie pour vous ; pour plus grand, ou plusieurs dalles, aucune zone n'est devinée : la carte dit *Vos données couvrent 14 kilomètres carrés. Choisissez votre site : sélectionnez un contour dans Rhino, dessinez sur la carte ou utilisez une dalle entière.*, la carte est centrée sur les données et Construire est grisé (avec cette raison) tant que vous n'avez pas choisi. *Utiliser toutes les données* reste disponible comme bouton explicite. *Choisir le contour du site dans Rhino* masque la fenêtre pour choisir une courbe fermée, une surface ou tracer un rectangle ; *Tracer sur la carte* permet de glisser une forme. *3 Que voulez-vous ?* : Surface de terrain ou Bloc solide pour l'impression 3D, Avec courbes de niveau, Ajouter les photos, et un niveau de détail (Rapide, Équilibré, Exact) décrit en termes de précision (« La surface reste à moins de 5 cm de vos données. Environ 31 000 faces, environ 2 secondes. »).
2. Appuyez sur **Aperçu** pour un maillage grossier rapide dans la vue Rhino, puis sur **Construire**. Une fiche donne le résultat en mots (« Vérifié : correspond exactement à vos données ») et propose le rapport et *Et maintenant ?* (courbes de niveau, une coupe, export pour l'impression 3D, enregistrer les réglages comme préréglage).
3. **Personnaliser...** mène aux trois étapes : **1 Données et zone** (Alt+1), **2 Modèle** (Alt+2), **3 Construire** (Alt+3). Voir *L'assistant* ci-dessous. Rien n'est à saisir : les extras facultatifs sont des listes et des boutons.
4. Un BLOCAGE du contrôle doit être corrigé ; les remarques (avertissements) sont acceptées par une seule question à la construction, ou une par une dans la liste du contrôle.

Pour voir l'ensemble fonctionner sur des données réelles, lancez `TerrainTutorial` : il construit pas à pas le solide de 100 m x 100 m autour de la villa E-1027 d'Eileen Gray à partir des données livrées avec le module. Si le dossier `tutorial` livré est introuvable (par exemple quand seul le `.rhp` a été copié), les mêmes données sont prises dans la copie contenue dans le module.

## L'assistant {#wizard-screens}

**Niveaux.** La liste *Niveau* de l'en-tête règle ce qui est affiché : **Débutant** (l'écran rapide seul, avec le lien *Personnaliser...*), **Standard** (l'écran rapide et les trois étapes) et **Expert** (tout ouvert, avec la recherche en avant). Le choix est mémorisé (réglage du module `wizardLevel`) ; une première utilisation commence en Débutant. Tous les réglages restent accessibles à tous les niveaux par la recherche.

**Recherche.** La zone de l'en-tête (Alt+F, ou le lien *Chercher un réglage* en Débutant) trouve l'un des 264 réglages en français ou en anglais, avec ou sans accents (« ombrage », « hillshade », « courbe », « photo », « base », « exag »). Choisissez un résultat : l'assistant va à son étape, ouvre sa section et le groupe *Plus d'options* qui l'entoure, fait défiler jusqu'au contrôle et lui donne le focus. *Afficher tous les réglages en liste* ouvre la liste de tous les réglages avec un filtre.

**Étape 1, Données et zone (Alt+1).** À gauche : la liste des fichiers, *Ajouter un dossier...*, *Ajouter des fichiers...*, un résumé simple et le contrôle en UNE ligne (*Les 24 contrôles sont réussis* ou *N remarques - à examiner*) : *Examiner* ouvre la liste des contrôles, où une remarque peut être acceptée, corrigée (quand une correction existe) ou lue en mots simples, et *Tout accepter et continuer* enregistre toutes les remarques comme acceptées. À droite : la carte des dalles (glissez une forme ; tirez les coins ; la molette zoome, le glisser à droite déplace) et la liste *Zone* : **Toutes les données** (par défaut), Toute la dalle sélectionnée, Tracer sur la carte, Depuis une courbe ou une surface Rhino, Depuis un fichier (shapefile, GeoJSON), Une zone enregistrée ; *Enregistrer cette zone...* ne demande un nom que si vous choisissez d'enregistrer. Avec des données et sans zone, toutes les données sont choisies ; une zone en dehors de toutes les dalles est signalée (« Cette zone est en dehors de vos données ») et la carte s'ajuste toujours aux données. Dessous : **Extras facultatifs** (une ligne quand c'est fermé : *Aucun extra*, ou « 1 zone supplémentaire, 2 zones de détail ») : zones supplémentaires, zones de détail, régions à détail local, coupes et lignes de rupture, chacun ajouté par une liste (tracer sur la carte ou choisir une courbe Rhino ; une coupe par deux clics sur la carte) et retiré par le bouton *Retirer* de son entrée. **Les zones de détail et les régions à détail local** prennent un niveau de détail au lieu d'une erreur saisie : **Fin** = la moitié de l'erreur e du modèle, **Plus fin** = un cinquième, **Le plus fin** = un dixième, jamais sous 5 mm (pour e = 0,05 m : 25 mm, 10 mm, 5 mm). **Valeurs exactes (facultatif)** contient les coordonnées saisies des coins, la forme, la recherche de position, les points de coupe saisis et les réglages de zone ; rien ne s'y impose pour construire. Puis *Photos*, *Contrôle et réparation* et les options de lecture, repliés.

**Étape 2, Modèle (Alt+2).** Trois sections : *Surface (niveau de détail)*, *Solide (base, coque, dalles)* et *Style (couleurs, courbes de niveau)*. Chacune montre d'abord ses réglages courants puis un bloc *Plus d'options* avec le reste, découpé en groupes (les 83 réglages de Style sont groupés en Couleurs et ombrage, Eau, Photos sur le modèle, Courbes de niveau, Points cotés, etc.). Les libellés sont en langage simple ; le nom technique est dans l'info-bulle. *Modifier le dégradé...* (palette de couleurs), le profil d'imprimante, les dalles, les étiquettes et les produits dérivés sont tous ici.

**Étape 3, Construire (Alt+3).** Les réglages qui diffèrent de ceux recommandés en mots simples (*3 réglages diffèrent de ceux recommandés*, avec *Remettre les valeurs recommandées*), l'estimation, les options de vérification et de rapport, *Construire* et *Aperçu*, puis les sections export et vitesse.

**L'écran rapide en détail.** *Niveau de détail* : **Rapide** (maillage adaptatif avec e quatre fois celui d'Équilibré, au plus 2 m), **Équilibré** (e vaut un dixième du pas des nœuds, augmenté pour les grands reliefs, de 2 cm à 50 cm), **Exact** (chaque point de données est un sommet de la surface). La phrase dessous donne la précision, puis les faces, le temps et la mémoire de la construction. Si l'estimation est trop grosse (orange au-delà de 2 millions de faces ou 2 minutes ; rouge au-delà de 10 millions de faces, 10 minutes ou du budget mémoire), une ligne le dit (« Cela ferait environ 9 000 000 faces et prendrait environ 4 minutes ») avec deux boutons : *Choisir une zone plus petite* (la zone est réduite autour de son centre pour viser environ un million de faces) et *Baisser le niveau de détail*. Le garde-fou regarde aussi la taille de la zone : orange au-delà de 16 millions de nœuds, rouge au-delà de 25 millions (toute la mosaïque de 14 km² d'un vrai dossier d'export fait 60 millions). **Un garde-fou rouge grise Construire** (un orange avertit seulement), et la phrase dit à quoi se rapporte l'estimation (*Cette estimation concerne toutes vos données : 5 km x 3 km (15 km²).*). **Les endroits sans données** (trous dans les dalles, dalles manquantes) sont comptés dans votre zone avant la construction : s'il n'y en a pas, rien ne change ; pour de petits trous (moins de 5 % des nœuds et aucun trou de plus de 2 % de la zone) ils sont comblés par interpolation (`Surface.Nodata=Idw`, avec la distance maximale de comblement portée jusqu'au trou le plus profond), les nœuds comblés sont marqués et affichés sur leur propre calque *Filled (not data)*, et l'écran et la carte de résultat le disent (*1,3 % de votre zone n'avait pas de données. Elle a été comblée par interpolation et est affichée sur son propre calque.*) ; pour de grands trous (une dalle manquante) aucun terrain n'est inventé : Construire est grisé et la carte propose *Choisir une zone plus petite* (le plus grand rectangle de données sans aucun trou) et *Garder les trous (grille exacte)* (le détail devient Exact et les trous restent des trous ; un solide ne peut pas être fermé sur des trous). *Aperçu* affiche un maillage grossier de la zone choisie dans la vue. Sous le bouton Construire, une raison est écrite chaque fois qu'il est grisé (« Ajoutez d'abord vos données »). *Nouveau ici ?* Au premier lancement sans données, une carte propose le site d'exemple (`TerrainTutorial`).

**Après une construction**, la fiche de résultat montre un badge en mots et en couleur (*Vérifié : correspond exactement à vos données* / *Vérifié : à moins de 5 cm de vos données*, *Construit, mais N contrôles à examiner*, *Non vérifié*), une ligne (faces, surface, temps), *Ouvrir le rapport*, *Et maintenant ?* et les dix contrôles sous *Afficher les dix contrôles*.

**Jamais figé.** La lecture et le contrôle des dalles, les estimations et le plan rapide s'exécutent en arrière-plan : une barre dit ce qui se passe (« Lecture de 14 dalles... 6 sur 14 »), *Annuler* l'arrête aussitôt au fichier suivant, et les boutons qui ont besoin du résultat (Construire, Aperçu) sont grisés avec la raison (« Vos données sont en cours de contrôle... ») jusqu'à ce qu'il soit prêt. Un résultat qui arrive après un changement de fichiers ou de choix est ignoré.

**Clavier.** Alt+0 écran rapide, Alt+1 à Alt+3 les étapes, Alt+F recherche, Alt+Gauche / Alt+Droite précédent et suivant, F1 aide de l'écran courant, Échap ou *Quitter* ferme (en demandant avant d'abandonner les modifications). Entrée ne lance jamais la construction.

## Le panneau Terrain Builder {#panel}

Le panneau est la vue « expert » compacte pour le travail répété ; l'assistant (`Terrain`) est la vue guidée pour une première construction. Ouvrez-le de trois façons : le menu **Panneaux**, puis **Terrain Builder** ; la commande `TerrainPanel` ; ou la commande `Terrain` (l'assistant, qui indique aussi où se trouve le panneau la première fois). Il s'ancre, flotte et se redimensionne comme tout panneau Rhino, suit le thème clair ou sombre de Rhino et la taille du texte de `TerrainSettings` (TextSize), et chaque bouton a une info-bulle et un raccourci Alt+lettre (Tab passe d'un bouton à l'autre).

- **Terrain actuel** (en haut) : le badge de vérification en mots et en couleur (VÉRIFIÉ, NON VÉRIFIÉ, VÉRIFICATION ÉCHOUÉE), le nom, le mode, l'erreur maximale, l'exagération, les 12 premiers caractères de l'empreinte de la géométrie, le nombre de faces et la surface en plan du terrain du document actif. Il montre le terrain sélectionné, sinon la dernière construction, et se met à jour après une construction, une sélection, une annulation ou n'importe quelle commande. Il ne lit que le texte enregistré sur les objets ; rien n'est mesuré.
- **Une seule porte d'entrée** : six grands boutons (*Assistant Terrain*, *Mettre à jour*, *Vérifier*, *Exporter*, *Rapport*, *Aide*) ; toutes les autres commandes sont sous la section repliée *Plus d'outils*.
- **Boutons** : *Assistant Terrain...* (`Terrain`) ; Construction (`TerrainBuild`, `TerrainUpdate`, `TerrainVerify`, `TerrainRedetail`) ; Inspection (`TerrainContours`, `TerrainSection`, `TerrainProbe`) ; Sortie (`TerrainExport`, `TerrainReport`) ; Données (`TerrainDownload`, `TerrainLocate`) ; Outils (`TerrainSettings`, `TerrainSelfTest`). Chacun lance la commande exactement comme si vous l'aviez saisie.
- **Réglages rapides** : erreur maximale, solide activé ou non, base du solide, exagération, intervalle des courbes de niveau et type de sortie, les mêmes éditeurs que la fenêtre *Afficher tous les réglages en liste* de l'assistant. *Appliquer* les enregistre comme valeurs par défaut de la prochaine construction, exactement comme `TerrainSet`.
- **Un bouton de barre d'outils** (facultatif) : dans Rhino, Outils > Disposition des barres d'outils, créez un bouton et donnez-lui la macro `! _TerrainPanel` (ou `! _Terrain` pour l'assistant).

## Données {#data}

Les fichiers sont reconnus par leur contenu, jamais par leur extension (les dalles IGN n'en ont pas). Entrées prises en charge :

- **GeoTIFF et BigTIFF** d'altitude (Float16/32/64, Int8/16/32, UInt8/16/32 ; bandes ou tuiles ; non compressé, deflate, LZW, PackBits, avec ou sans prédicteur ; échelle et décalage ; COG), grilles ASCII Esri, grilles XYZ, rasters Esri BIL/FLT et ENVI (avec leur .hdr), grilles Surfer, dalles SRTM HGT et rasters Erdas IMG (voir Formats d'entrée).
- **Nuages de points** : LAS 1.0 à 1.4 (formats de point 0 à 10), LAZ, COPC.LAZ, PLY, PCD, E57 et texte délimité (XYZ, CSV, TXT, PTS), lus par zone et par classe (sol 2, points virtuels 66 et eau 9 par défaut).
- **Archives ZIP** et dossiers, parcourus récursivement. Les archives sont extraites en sécurité (pas d'échappement de chemin, limite de taux de compression, contrôle de somme).
- **Photos et orthophotos** : JPEG, PNG, BMP, GIF, TIFF, JPEG 2000, avec leur fichier de calage ou les balises GeoTIFF, un rectangle saisi, trois ou quatre points d'appui, ou l'option « cette photo couvre exactement la zone choisie ».

Le géoréférencement est lu à l'intérieur de chaque fichier. Le nom du fichier et le fichier .json ne servent qu'à recouper ; s'ils contredisent le fichier, la construction est bloquée (E203).

L'*assistant de téléchargement IGN* (facultatif, jamais automatique) liste les dalles qui couvrent votre zone d'après l'index des dalles de l'IGN, les télécharge (contrôle de la somme publiée quand le service en fournit une ; le service IGN actuel n'en publie pas : le SHA-256 est enregistré et W606 s'affiche), reprend les téléchargements interrompus et limite son débit de requêtes. Tout fonctionne hors ligne sans lui.

**Imagerie IGN** (facultative, désactivée par défaut) : cochez *Imagerie IGN* dans la partie Photos de la page Données (ou réglez `Texture.IgnImagery`, ou `terra build job.terrajob --ign-imagery`) et la construction demande au service d'orthophotographies de la Géoplateforme de l'IGN (`data.geopf.fr`, couche WMS `ORTHOIMAGERY.ORTHOPHOTOS`, Lambert-93) votre zone à `Texture.ImageryResolution` mètres par pixel (0,05 à 10, 0,5 par défaut ; les images sources font 0,2 m). Les grandes zones sont découpées en plusieurs requêtes, espacées d'une seconde comme l'exige le service ; chaque réponse est conservée dans un dossier de cache (`Texture.ImageryCacheDir`) avec sa somme SHA-256, de sorte que la construction suivante, et toute construction avec `Texture.ImageryOffline`, n'a pas besoin du réseau. Les images sont drapées exactement comme une photo de votre cru, avec un fichier de calage. Seules les adresses https sont utilisées, Échap annule, et la mention « IGN - BD ORTHO (Geoplateforme) » avec la Licence Ouverte / Etalab 2.0 figure dans le rapport, dans les en-têtes d'export et dans le fichier associé à chaque image. `TerrainDownload` (choix Imagery) et `terra imagery --bbox xmin,ymin,xmax,ymax --out dossier` (aussi `terra download --product imagery`) récupèrent les images sans construire. La couche se change avec `Texture.ImageryLayer` (par exemple `ORTHOIMAGERY.ORTHOPHOTOS.IRC`).

Les sources récentes et favorites sont listées en haut de la page Données.

**Charger le dossier d'export IGN LiDAR HD.** La livraison de l'IGN est un dossier par dalle, contenant la dalle (un GeoTIFF SANS extension, nommé comme `LHD_FXX_1057_6307_MNT_O_0M50_LAMB93_IGN69`) et un fichier `.json` du même nom suivi de `.json`. Appuyez sur *Ajouter un dossier...* (le premier bouton, en gras) et choisissez le dossier principal : il est parcouru avec tous ses sous-dossiers, quelle que soit leur profondeur, et chaque fichier est reconnu par son contenu. Dans *Ajouter des fichiers...* le premier type de fichier est *Tous les fichiers*, de sorte que les dalles sans extension sont listées ; les autres types (*LiDAR / MNT (types connus)*, *Photos*, *Archives (.zip)*) servent seulement à restreindre la liste. Le glisser-déposer de fichiers, de dossiers ou d'archives ZIP sur la page fonctionne aussi.

**Ce que dit la page.** Elle décrit ce que vous avez chargé en phrases simples, jamais en JSON brut : par exemple « 14 dalles d'altitude (IGN MNT, grille de 0,5 m, Lambert-93), 55,9 millions de points, tout est en ordre », et pour la dalle choisie « Dalle 1057-6307 | IGN MNT | 0,5 m | acquise du 2021-06-27 au 2021-08-10 | capteur RIEGL VQ-780 II-S | édition 2025-06-20 | 46 313 875 points », avec la mission, les systèmes de coordonnées et d'altitude et la façon dont la classification a été faite. Le fichier de métadonnées est lu pour vous (son champ `metadata` contient un second document JSON ; les entrées absentes sont simplement omises). Un fichier inutilisable a sa propre ligne : son nom, une raison claire et la marche à suivre (le copier de nouveau, le laisser de côté, l'exporter en GeoTIFF...). L'inventaire technique est dans la section repliée *Détails techniques de ce qui a été trouvé*.

Chaque fichier de la liste porte un statut issu de son ouverture et de sa mesure (géoréférencement, pas de la grille, données manquantes, plage de valeurs), pas de son nom : PASS (OK), WARN (À VÉRIFIER, avec la raison), BLOCK (BLOQUÉ) ou INFO. Pendant qu'un gros ZIP est lu et extrait, la page affiche une barre de progression et un bouton *Annuler* ; ce qui était déjà lu reste dans la liste.

## Formats d'entrée {#input-formats}

Chaque format est reconnu par son contenu. La surface vient d'un raster (grille exacte ou TIN adaptatif) ou directement des points (TIN du nuage de points) ; courbes de niveau, coupes, étiquettes et exports suivent l'une ou l'autre.

| Type | Formats | Remarques |
|---|---|---|
| Rasters d'altitude | GeoTIFF, BigTIFF, COG ; ASCII Esri ; grille XYZ ; Esri BIL/FLT et ENVI (fichier de données plus `.hdr`) ; Surfer DSAA, DSBB, DSRB ; Erdas IMG ; SRTM HGT | Le fichier de données BIL/FLT/ENVI n'a pas de signature : il est reconnu par l'en-tête voisin. Un raster en degrés (HGT) ou à cellules rectangulaires est rééchantillonné en cellules métriques carrées (W804) ; `Input.RegridStep` et `Input.RegridCrs` fixent la cellule et le système. |
| Nuages de points | LAS 1.0-1.4 formats 0-10, LAZ, COPC.LAZ, PLY (ascii, binaire petit ou grand boutiste), PCD (ascii, binaire, binary_compressed), E57, texte (XYZ, CSV, TXT, PTS) | Filtre de classes : sol 2, virtuels 66, eau 9 par défaut (`Points.Classes`). Un fichier sans classification reçoit la classe `Input.ClasslessAs` (2) et un avertissement (W801). |

Dispositions GeoTIFF : compression aucune, deflate, LZW, PackBits, ZSTD, LERC (versions 1 à 6, flottants sans perte compris, avec ou sans enveloppe deflate ou zstd) et JPEG (8 et 12 bits, sans perte, ancien style) ; prédicteurs 2 et 3 ; un nombre quelconque de bandes. Un fichier multibande donne la bande d'altitude nommée par sa description (elevation, height, DTM, DEM, MNT...) ou sinon la bande 1 ; `Input.Band` en choisit une autre (0 = automatique), et chaque bande garde son échelle et son décalage. Un GeoTIFF dont la transformation est tournée ou cisaillée est remis nord en haut sur le réseau de nœuds : exactement pour les quarts de tour et les symétries, sinon par interpolation bilinéaire dont l'erreur vaut au plus M x pas^2 / 4 pour une surface dont les dérivées secondes sont au plus M (nulle pour un plan) ; l'audit le signale (W804). Les couches d'un IMG Erdas stockées dans un fichier de débordement (`.ige`) sont lues quand le `.ige` est à côté du `.img`. Le JPEG avec perte (et le LERC écrit avec une erreur maximale) modifie les altitudes de cette perte : utilisez une compression sans perte pour un levé.

Système de coordonnées : lu dans le fichier (clés GeoTIFF, clés ou WKT LAS, `.prj`, map info ENVI, informations cartographiques Erdas, coordinateMetadata E57, commentaire PLY). Un fichier qui n'en donne aucun prend le système de la source du travail (Lambert-93 par défaut) et l'audit avertit (W800). Les nuages texte se lisent avec `Input.TextDelimiter`, `Input.TextColumns` (par exemple `x,y,z,intensity,class`), `Input.TextHeader` et `Input.TextSkipLines` ; par défaut le séparateur, une ligne d'en-tête et les ordres de colonnes usuels sont détectés. Plusieurs fichiers de formats différents peuvent être mélangés dans un travail ; les dalles d'un même terrain partagent un produit (MNT, MNS ou MNH, T-04) et une source peut être déclarée MNS ou MNH dans le travail.

## Audit {#audit}

L'audit contrôle chaque dalle avant toute construction : format, système de coordonnées, type de raster, valeurs absentes, grille des dalles, recouvrements, raccords, système altimétrique, dates d'acquisition, recensement des classes du nuage de points, estimations de mémoire et de faces. Les résultats sont OK, INFO, AVERTISSEMENT ou BLOCAGE, chacun avec sa preuve et une correction proposée. La fiche d'audit peut être exportée en HTML et en PDF pour le dossier du projet.

**Lire la page.** Chacun des 24 contrôles (A-01 à A-24) est une ligne avec une phrase simple sur ce qu'il a trouvé (« Les altitudes concordent aux jonctions entre dalles. ») ; cliquez sur une ligne pour voir ce que vérifie le contrôle et sa preuve technique (chiffres, noms de fichiers). Si rien n'est un avertissement ou un problème, une seule ligne dit « Les 24 contrôles sont réussis » au-dessus du tableau, qui reste disponible. Les avertissements ont une case à cocher (*Acquitté*) : la case au-dessus de la colonne, *Tout sélectionner / Tout désélectionner*, coche tous les avertissements, les décoche tous, et montre un état mixte quand une partie seulement est cochée.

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

Un solide fermé, orienté et variété : base plate, coque d'épaisseur constante, socle, ou base étagée/en courbes. La coque est le décalage parallèle de la surface (épaisseur constante mesurée normalement à elle, dans le modèle que vous tenez, donc l'exagération verticale est prise en compte ; `Solid.ShellOffset = Vertical` descend la surface à la verticale) ; son épaisseur est de 5 m par défaut, de 0,1 à 500 m, ou une épaisseur imprimée en millimètres à l'échelle d'impression (`Solid.ShellThicknessPrintedMm` : 2 mm au 1:500 font 1 m de terrain). Là où les normales exactes feraient se replier une coque épaisse, les directions de décalage sont lissées et le rapport l'indique. Les murs nets (activés par défaut) fusionnent les faces de mur coplanaires de chaque côté droit, ce qui change le nombre de faces mais pas la forme (une zone de 200 x 200 cellules : 80 806 faces au lieu de 82 398 avec un quad de mur par arête de bord) ; désactivez-les dans la page Solide, avec `--no-clean-walls` ou avec `Solid.CleanWalls=no` pour garder chaque quad de mur. Le découpage divise le solide en blocs imprimables aux arêtes exactement partagées avec des repères d'alignement. Le contrôle d'imprimabilité et de fraisage vérifie l'épaisseur de paroi, le surplomb et la taille pour le profil de votre machine. Déblai-remblai mesure le volume entre le terrain et un plan ou une surface de projet. La garantie « terrain seul » signifie qu'aucune géométrie de bâtiment n'est jamais ajoutée ; un calque de contexte issu du MNS est séparé et désactivé par défaut.

## Style {#style}

Les couleurs sont appliquées aux sommets : rampes hypsométriques (douce, atlas classique, gris, fort contraste, adaptée au daltonisme, ou votre dégradé avec des arrêts à des altitudes exactes), ombrage, classes de pente, courbure, bandes, style de l'eau, drapage de photo. Les aperçus daltonisme et niveaux de gris montrent comment une rampe se lit avec les déficiences courantes. Les préréglages de style peuvent être enregistrés et partagés sous forme de petits fichiers. `TerrainRecolor` change les couleurs sans reconstruire la géométrie.

## Construire {#build}

Après une construction réussie, les vues de Rhino zooment sur le nouveau terrain (réglage *Zoomer sur le résultat après une construction*, `Document.ZoomAfterBuild`, activé par défaut ; pas depuis un script), et la carte de résultat, à la taille de son contenu et placée pour ne pas couvrir le milieu de la fenêtre de Rhino, donne aussi la taille dans les unités du document (*Taille sur le terrain : environ 1 000 m x 1 000 m.*).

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

Les courbes (équidistance, équidistance des maîtresses, altitude de départ) sont extraites de la surface en grille exacte pour lui correspondre, quel que soit le mode de surface du modèle : pour tout raster (GeoTIFF, ASCII Esri, XYZ, BIL/FLT, ENVI, Surfer, HGT, Erdas) les courbes d'une construction adaptative ou NURBS sont tracées sur une grille exacte de la même fenêtre, donc identiques ligne pour ligne à celles d'une grille exacte ; seul un modèle construit directement à partir des points sol d'un nuage de points (LAS, LAZ, COPC, PLY, PCD, E57, texte) sans aucun raster garde son TIN. `TerrainContours` fonctionne sur ce dont le travail est issu. Des étiquettes facultatives suivent le sens de la pente ; le lissage est désactivé par défaut et estampillé quand il est actif. Les courbes peuvent être exportées en DXF, Shapefile ou GeoJSON dans le système de coordonnées des données (Lambert-93 pour les dalles IGN). En ligne de commande : `terra contours job.terrajob --interval 1 --index 5 --shp --geojson --dxf`.

## Coupes et profils {#sections}

`TerrainSection` coupe le terrain par un plan ou une courbe ; `TerrainSectionProbe` affiche un profil en direct pendant que vous tirez une ligne, avec longueur, montée, descente et pente maximale. Les profils peuvent être exportés en dessins 2D. `TerrainSection` accepte autant de coupes que l'on veut en une seule exécution : indiquez deux points (un plan vertical) ou choisissez `Curve` et sélectionnez une courbe, et passez l'option `Multiple` à Yes pour continuer à indiquer des coupes l'une après l'autre (Entrée termine). Avec `SaveInJob` (par défaut quand le terrain a un travail enregistré) chaque coupe est ajoutée à la liste des coupes du travail (`Derived.Sections`) : `TerrainUpdate` et `terra build` les recalculent à chaque construction, l'assistant les liste sur la page Zone et le composant Surface de Grasshopper les accepte comme courbes (entrée `Sections`). Chaque coupe est écrite en CSV, DXF et SVG avec la mention de la source dans le fichier et un fichier de provenance et de rapport à côté. Un travail peut contenir autant de coupes que l'on veut (`Derived.Sections` : un plan donné par deux points ou une courbe sous forme de polyligne) ; chaque construction les calcule et `terra section job.terrajob --plane "A:x0,y0,x1,y1" --curve "B:x,y;x,y;x,y" [--csv] [--svg] [--dxf] [--save] [--out dossier]` écrit un CSV, un DXF et un SVG par coupe, chacun avec la mention de la source et un fichier de provenance et de rapport à côté.

## Sonde {#probe}

`TerrainProbe` indique, pour un point choisi, les coordonnées Lambert-93, la latitude et la longitude et l'altitude IGN69.

## Export {#export}

OBJ (avec MTL et UV si une photo est drapée), STL binaire et ASCII, PLY, 3MF, FBX, DXF (faces 3D, et solides ACIS pour les petits modèles), DWG et 3DM via Rhino, STEP, IGES, GeoTIFF et GeoJSON ; les courbes de niveau aussi en Shapefile. Les unités et l'échelle sont inscrites dans le fichier. La mention de la source (attribution et licence) est écrite dans chaque fichier produit par le module ; pour les DWG, 3DM et DXF écrits par l'exporteur de Rhino elle est ajoutée juste avant l'export sous forme d'un objet texte sur le calque `Terrain::Credit` (elle apparaît donc dans tous les formats), dans les notes du document et dans le texte de document `Terra.Credit`, puis retirée de votre document aussitôt après, et elle est répétée dans le fichier de provenance JSON et le rapport HTML à côté du fichier. Chaque export est réimporté et comparé au modèle ; l'erreur par format est affichée.

## Coordonnées et altitudes {#coordinates}

Le Lambert-93 (EPSG:2154) est intégré ; tout code EPSG ou WKT peut être utilisé. Choisissez l'origine du projet : le coin sud-ouest de la zone arrondi à 1, 10, 100 ou 1000 m, son centre, un point choisi, des valeurs personnalisées, ou le Lambert-93 brut (avec avertissement de précision). Les altitudes sont en IGN69 telles que fournies ; vous pouvez ajouter un décalage constant ou convertir des hauteurs ellipsoïdales avec la grille de quasi-géoïde de l'IGN.

**IGN69 et hauteurs ellipsoïdales.** Les altitudes IGN69 se mesurent depuis le réseau de nivellement français (à peu près le niveau moyen de la mer). Les hauteurs GPS se mesurent depuis l'ellipsoïde GRS80. Les deux diffèrent de la hauteur du géoïde, d'environ 48 à 53 mètres en France. Les mélanger décale un modèle verticalement de cette valeur.

## Commandes {#commands}

| Commande | Rôle |
|---|---|
| `Terrain` | Ouvrir l'assistant |
| `TerrainPanel` | Ouvrir le panneau ancrable Terrain Builder (aussi dans le menu Panneaux) |
| `TerrainReport` | Ouvrir le rapport de vérification du terrain actuel |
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
| `TerrainSettings` | Préréglages, valeurs par défaut, journal, taille du texte |
| `TerrainTutorial` | Construction guidée de l'exemple E-1027 |
| `TerrainHelp` | Ce manuel |
| `TerrainReleaseNotes` | Ce qui a changé dans cette version |
| `TerrainSelfTest` et `TerrainSpike` | Contrôles exécutés dans Rhino |
| `TerrainBenchmark` | Mesurer la vitesse pour les estimations de durée |
| `TerrainBreakLines` | Garder des courbes choisies comme arêtes du TIN |
| `TerrainZones` | Zones de détail avec leur propre borne d'erreur |
| `TerrainFootprint` | Altitudes du sol et pente sous une emprise |
| `TerrainEstimate` | Faces, mémoire et durée pour les réglages actuels |
| `TerrainPrinterCheck` | Imprimabilité et fraisage d'un solide |
| `TerrainCutFill` | Déblai-remblai par rapport à un plan ou une surface de projet |
| `TerrainKnownAnswer` | Surfaces analytiques à réponses exactes |
| `TerrainRebuildCompare` | Reconstruire le travail enregistré et comparer l'empreinte |
| `TerrainRampEditor` | Éditeur de dégradé de couleurs personnalisé |
| `TerrainRampCheck` | Contrôle daltonisme et niveaux de gris de la palette |
| `TerrainColourVision` | Aperçu des couleurs du terrain avec un daltonisme ou en niveaux de gris (le modèle n'est pas modifié) |
| `TerrainStylePreset` | Enregistrer, importer et exporter des préréglages de style |
| `TerrainLocate` | Centrer la zone sur une position ou un lieu saisi |
| `TerrainOrigin` | Choix de l'origine du projet |
| `TerrainHeights` | Gestion des altitudes (IGN69, décalage, ellipsoïdales) |
| `TerrainDownload` | Assistant facultatif de téléchargement des dalles IGN (MNT, MNS, MNH, nuage de points, ou les orthophotographies Imagery) |
| `TerrainRecent` | Sources récentes et favorites |
| `TerrainAuditSheet` | Fiche d'audit en HTML et PDF |
| `TerrainAbout` | Version et crédits |

## Python et scripts {#scripting}

L'API .NET publique est utilisable depuis le Python de Rhino : `import clr; clr.AddReference("Terra.Pipeline")`, puis `from Terra.Pipeline import TerraApi`. Voir le dossier `samples`. Les macros et RhinoScript peuvent appeler chaque commande avec ses options.

Dans Grasshopper, les composants Source, Audit, Area, Surface, Solid, Style, Build et Verify reprennent les pages de l'assistant. Chacun a les entrées dont il a besoin et, en entrées facultatives nommées par leur chemin (`Surface.MaxError`, `Solid.ShellThickness`, `Style.Water.Color` ...), chaque réglage de son groupe, du type du réglage ; une entrée non connectée laisse la valeur du travail. Area accepte un rectangle, un cercle ou un polygone, Surface accepte lignes de rupture, zones de détail et régions de re-détail sous forme de courbes, et Build et Verify fournissent les mêmes données de vérification, le rapport HTML et le JSON de provenance : un terrain construit dans Grasshopper est aussi auditable qu'un terrain construit par l'assistant. `Terrain Settings` règle n'importe quel réglage par son nom.

## Utilisation sans interface {#headless}

L'outil en ligne de commande `terra` exécute la même chaîne sans Rhino : `terra ingest <fichiers ou dossiers>` (ce qu'est chaque fichier, par son contenu), `terra audit <fichiers> [--crs EPSG:n] [--set Input.TextColumns=x,y,z,class]`, `terra points <fichiers de nuages> [--bbox ...] [--classes 2,66,9]`, `terra build job.terrajob --export contour-dxf,shp,geojson`, `terra contours job.terrajob`, `terra export job.terrajob --format obj,stl,step,geotiff` (chaque fichier est relu et mesuré ; `geotiff` écrit la mosaïque virtuelle en un seul GeoTIFF pour toute sélection sans construire de surface : la zone du travail, `--rect xmin,ymin,xmax,ymax`, `--aoi nom`, `--aoi-file f`, `--tiles 1059_6306,...`, `--window col,ligne,colonnes,lignes`, `--whole-mosaic`, `--mask-aoi`, `--tif chemin`), `terra section job.terrajob`, `terra batch`, `terra serve` pour les hôtes qui l'appellent en HTTP. Chaque fichier écrit par l'outil porte la mention de la source (commentaire et texte DXF, description SVG, ligne de commentaire CSV, champ SOURCE du shapefile, description GeoTIFF) et a un fichier JSON de provenance et un rapport HTML à côté ; `terra imagery --bbox ... --out dossier [--resolution 0.5] [--offline]` pour les orthophotographies IGN facultatives.

## Accessibilité {#accessibility}

L'assistant se pilote au clavier : Tab et Maj+Tab passent d'un contrôle à l'autre, Alt+0 ouvre l'écran rapide, Alt+1 à Alt+3 les étapes, Alt+F la recherche de réglages, Échap ferme, F1 ouvre l'aide. La taille du texte se règle avec `TerrainSettings` (75 % à 200 %). Les couleurs respectent les rapports de contraste WCAG et aucune information n'est portée par la seule couleur.

## Dépannage {#troubleshooting}

- **E101** format non reconnu : choisissez un raster GeoTIFF, ASCII, BIL/ENVI, Surfer, HGT, Erdas IMG ou un nuage de points LAS/LAZ/COPC/PLY/PCD/E57/texte.
- **W800** le fichier n'a pas de système de coordonnées : celui du travail est utilisé ; indiquez celui de la source s'il est autre. **W801** pas de classification : chaque point reçoit `Input.ClasslessAs`. **W804** le raster a été rééchantillonné. **E802** colonnes du texte non comprises : renseignez `Input.TextColumns`. **E805** position de la dalle HGT inconnue : renseignez `Input.HgtWestLon` et `Input.HgtSouthLat`.
- **E203** le calage contredit le nom ou le fichier associé : retéléchargez la dalle.
- **La construction a été arrêtée** (une petite fenêtre avec des boutons au lieu d'un code) : **E150**, « Votre zone a N endroits sans données (x %) », propose *Combler les trous (recommandé)* (interpolation, marqués et sur leur propre calque), *Les garder comme des trous* (grille exacte) et *Annuler* ; les limites de taille et de temps (E140, E182 à E185) proposent *Choisir une zone plus petite* et *Baisser le niveau de détail*. Le choix est appliqué et la construction reprend aussitôt. La ligne de commande dit la même chose simplement, avec l'endroit du premier problème sur la carte. Tout autre code garde son texte suivi de « La construction a été arrêtée. Les détails sont dans le rapport. »
- **E140** trop de faces : utilisez un mode adaptatif, augmentez e, réduisez la zone ou relevez le budget.
- **Vérification échouée (E402)** : rien n'est marqué vérifié ; ouvrez le rapport pour voir les nœuds en cause.

Le journal se trouve dans le dossier ouvert par `TerrainSettings` puis `Log`. Il n'y a ni télémétrie ni accès réseau, sauf si vous utilisez l'assistant de téléchargement, l'imagerie IGN (`Texture.IgnImagery`) ou la recherche de lieu, facultatifs. La liste complète des accès en ligne est : l'index et le téléchargement des dalles IGN (data.geopf.fr), les orthophotographies IGN (data.geopf.fr) et la recherche de lieu ; chacun est facultatif et ne se lance jamais seul.

## Crédits et licences {#credits}

Données d'altitude : IGN, Programme LiDAR HD, Licence Ouverte / Etalab 2.0. Orthophotographies, si vous activez l'imagerie IGN : IGN, BD ORTHO (Géoplateforme), Licence Ouverte / Etalab 2.0 ; la mention est écrite dans chaque rapport et chaque export. Le modèle reproduit les données fournies et n'est pas plus précis que sa source. Les composants tiers sont listés dans THIRD-PARTY-NOTICES.md.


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

### Réglages {#city-settings}

Tous les réglages de la ville sont dans la liste des réglages de l'assistant (cherchez « toit », « clôture », « mémoire », « roof », « fence », « memory ») et dans `TerrainSet` sous la forme `City.*`. Les courants sont *Niveau de détail*, *Classement des points*, *Bâtiment le plus bas*, *Plus petit bâtiment* et les interrupteurs *chercher*. Le budget mémoire décide quand une grande zone est découpée en dalles : chaque dalle est construite avec une marge et un bâtiment n'est gardé qu'une fois, dans la dalle qui contient son centre.

### Limites {#city-limits}

- Les toits viennent des points : avec moins d'environ 4 points par mètre carré un bâtiment devient un bloc. Le débord de toit n'est pas modélisé (le contour est le contour du toit).
- Les toits en croix (un bâtiment en L à deux faîtages), les dômes et les toits courbes sont faits en blocs. Plusieurs niveaux de toit plat sur un même bâtiment font un seul bloc.
- Des maisons en bande sans espace ne font qu'un bâtiment. Les cours d'au moins 8 mètres carrés sont conservées comme trous.
- Sans classes, une marche de terrain de plus de 5 m à côté d'un plateau étroit peut être prise pour un bâtiment. Les petits objets issus de données non classées ont un contour bon à environ un espacement de points près.
- Les clôtures et murs minces ne sont trouvés que là où le fichier les marque (classe 64) ou là où les points forment une longue ligne mince ; l'épaisseur est mesurée pour les murs et nominale pour les clôtures.
- Les hauteurs sont celles des points : rien sous un bâtiment n'est connu, le sol dessous est donc interpolé à partir des alentours.
