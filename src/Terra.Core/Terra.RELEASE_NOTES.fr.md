# Notes de version

## 1.0.2 : la zone Où ? comprend ce que vous tapez, codes postaux, exemples synthétiques seulement

- **La zone Où ?** Tapez une ville avec son État, sa province, sa nation ou son pays, sans souci de casse ni d'espaces : `boston, ma`, `Portland, OR` contre `Portland, ME`, `toronto, on`, `sydney nsw`, `cambridge, england`. Un nom que plusieurs lieux partagent n'est jamais deviné : une courte liste (huit au plus, les plus peuplés d'abord) demande lequel, et un clic l'utilise. La liste de lieux est passée d'environ 360 à environ 5 millions (GeoNames, CC BY 4.0).
- **Codes postaux.** Tapez un code postal, avec ou sans son pays (`02139 US`, `SW1A 1AA`, `M5V 3L9`, `1012 AB`) : 122 pays sont compris hors ligne (GeoNames, CC BY 4.0 ; `docs/POSTAL_COVERAGE.md` dit lesquels et avec quelle précision). Un numéro que plusieurs pays utilisent est montré avec les pays qu'il peut être, à choisir.
- **Réponses plus courtes.** Ce que la zone ne trouve pas tient en une ligne qui dit quoi essayer. Le panneau a des blocs clairs et des textes courts.
- **Exemples.** Le tutoriel ne propose plus que les deux exemples inventés (synthétiques), et `terra sample` n'écrit que des données inventées ; aucun exemple réel n'est livré.

## 1.0.1 : N'importe quel lieu de la Terre, aucun pays par défaut, installation

- **N'importe quel lieu de la Terre.** Une zone *Où ?* dans le panneau et les commandes `TerrainLocate` et `TerrainProviders` : tapez un lieu (`Valparaíso, Chili`), des coordonnées (décimales, degrés-minutes-secondes, N S E W ou O), de l'UTM, du MGRS, un plus code, un lien de carte ou `EPSG:code x y` ; le module dit de quel pays il s'agit, quelle zone de carte convient, et quelles données d'altitude, de LiDAR, de bâtiments et d'images y sont publiées (128 fournisseurs dans 47 pays, plus des sources mondiales), trouve les dalles de votre zone et les télécharge. Les noms ne vont sur internet que si vous activez la recherche de lieu en ligne ; les dalles seulement si vous activez les données en ligne (les deux sont désactivées par défaut). Les téléchargements se font en https uniquement, espacés, reprenables, vérifiés d'après le SHA-256 publié, et chaque fichier garde à côté de lui son fournisseur, son crédit et sa licence.
- **Aucun pays par défaut.** Il n'y a plus de système de coordonnées, de système d'altitudes, de crédit ni de licence par défaut : sans cela, le module s'arrête avec l'erreur E201 au lieu de supposer du Lambert-93. Le crédit des rapports et des exports vient de la provenance des données (la fiche à côté d'un fichier téléchargé, le crédit que vous indiquez, ou des dalles IGN reconnues) et indique « non renseigné » quand il n'y en a pas. Les avertissements d'audit, les textes de rapport, les notes de datum, les infobulles des réglages et le texte de première utilisation ne nomment plus un seul pays ; un système de coordonnées autre que celui de la France est une ligne d'information, pas un avertissement (`W380` est remplacé par `I1120`). Les rasters géographiques (comme les dalles Copernicus en degrés) sont rééchantillonnés dans la zone UTM propre au lieu, avec les exceptions de la Norvège et du Svalbard et la grille polaire.
- **Réglages.** Huit nouveaux réglages sous `Place` (position, texte, côté de la zone, système de coordonnées, et la source choisie de LiDAR, d'altitude, de bâtiments et d'images).
- **Installation.** `terra package build|check|install|uninstall` fabrique et vérifie les paquets `.yak` et `.rhi` (reproductibles à l'octet près, avec somme de contrôle) et installe sans Yak dans le dossier des modules de Rhino 8.
- **Corrigé.** L'audit plantait pour toute dalle sans fichier associé (un artefact du décompilateur dans le contrôle de la date de prise de vue).

## 1.0.1 : Matériaux et ciel

- `TerrainMaterial` : un clic met un matériau réaliste sur les surfaces sélectionnées (un mur devient en brique). 82 matériaux physiques (sols, eau, maçonnerie, toitures, bois, métaux, verre, revêtements, finitions) dessinés par le programme comme des textures sans raccord avec couleur, rugosité et relief, intégrés au document Rhino ; le motif garde sa taille réelle en millimètres, mètres ou pieds et suit l'orientation de la surface ; teinte, taille, rotation, brillance et relief se règlent ; l'annulation fonctionne, même après la réouverture du fichier ; une fenêtre avec recherche et aperçu, et des demandes en français ou en anglais courants (« mets le mur sélectionné en brique rouge, deux fois plus grande »).
- `TerrainSky` : 14 ciels (plein midi clair, heure dorée, couvert, orageux, nuit de lune ...) générés comme des images HDR avec un soleil à l'échelle physique, utilisés comme fond et comme éclairage.
- 16 nouveaux réglages sous Couleurs et ombrage > Matériaux et ciel ; groupe « Matériaux et ciel » du panneau ; codes de message 1300-1314.

## 1.0.1 : Arbres et pelouses

Nouvelles commandes `TerrainTree`, `TerrainLawn` et `TerrainFloraEdit` (chapitre du manuel « Arbres et pelouses ») :

- 91 espèces d'arbres de tous les continents habités, produites par des L-systèmes paramétriques (conifères, arbres en colonne, palmiers) et par colonisation de l'espace (feuillus) avec une épaisseur de branche suivant le modèle des tuyaux ; saisons, floraison, fruits et couleurs d'automne qui suivent l'hémisphère ; quatre niveaux de détail ; définitions de blocs partagées pour qu'un bosquet de mille arbres reste léger.
- Des pelouses à partir de n'importe quel contour avec trous : 14 graminées (saison fraîche et saison chaude), mélanges de semences, bandes de tonte, drapées sur le terrain ; un plan annuel d'arrosage, de tonte et de semis d'après la zone climatique (formules FAO-56 et Hargreaves).
- Tout se modifie ensuite avec `TerrainFloraEdit` ; seul ce qui a changé est refait. Fonctionne dans toute unité de document et partout sur Terre ; français et anglais.

## 1.0.1 : Soleil et ombres (`TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`)

- Position du soleil pour n'importe quel lieu de la Terre et toute date de l'an 1 à l'an 6000 (NREL SPA, comparée à pvlib à 1e-8 degré), lever, coucher, crépuscules, heure bleue et heure dorée, jour et nuit polaires, solstices et équinoxes nommés selon l'hémisphère.
- Fuseaux horaires du monde et heure d'été d'après la base IANA fournie (sans internet, identique sur tous les ordinateurs) ; le fuseau est pris d'après le lieu ou nommé.
- Le nord vient du point d'ancrage terrestre de Rhino ou du modèle Terrain Builder (rotation plus convergence de la grille), pour que les ombres aient leur vraie direction.
- Ombres sur le sol et sur le terrain (contours et une surface teintée), heures de soleil direct sur les façades, les toits ou toutes faces sur un jour, une saison ou une année, avec couleurs, légende et tableau journalier ; diagramme de la course du soleil à plat ou en dôme, avec une image SVG ; le soleil de Rhino placé au moment étudié (et rétablissable).
- Une série d'images en lumière naturelle (« Image 3 sur 9 ») : l'histoire d'une journée, pas réguliers, heures choisies, quatre saisons, douze mois ; couleur et force du soleil et exposition conseillée pour chaque image, fichier de description et planche-contact.
- 31 nouveaux réglages `Sun.*` avec infobulles en français et en anglais ; messages 1100 à 1109.

## 1.0.1 : Ville (M1)

- Ville (M1) : `TerrainCity` construit bâtiments, remises, tours, murs, clôtures et ponts à partir d'un nuage de points LiDAR de n'importe quel lieu (LAS, LAZ, COPC ou nuages de points du modèle ; mètres, pieds ou pieds US survey) ; vrais toits (plat, un pan, deux pans, croupe, mansarde) ou volumes simples ; classes du fichier ou classement automatique ; `TerrainCityEdit`, `TerrainCityUpdate` (seuls les bâtiments modifiés sont refaits), `TerrainCityExport` (CityJSON 1.1, IFC4, OBJ, glTF, GLB, DXF), `TerrainCityReport` ; modèle de mémoire, conseiller et découpage en dalles pour les grandes zones ; français et anglais.

## 1.0.1 : Dites ce que vous voulez (`TerrainDo`)

- Des commandes en langage courant, en français et en anglais, sur tous les modules existants (matériaux et ciel, personnes, animaux et foules, arbres et pelouses, soleil et ombres, ville, lieux, géométrie) ; les demandes sur le rapport de site, la météo, le sol, les risques, les plantes et le rendu ouvrent la fenêtre ou la commande correspondante ; une interface d'enregistrement (`IIntentModule`) permet aux modules d'ajouter leurs opérations.
- Chaque demande devient un plan montré d'abord et appliqué seulement après votre confirmation ; une seule annulation reprend tout le plan. Les demandes peu claires ou risquées deviennent des questions avec des boutons ; les refus (« n'ajoute pas de chien ») ne sont jamais exécutés comme des demandes.
- Comprend les séparateurs de milliers et les virgules décimales, les pieds et pouces, les pourcentages, les changements relatifs (« 2 ans de plus », « 20 pour cent plus haut »), les heures (« 17 h 30 », « 5.30 pm ») et les dates, et le bon solstice pour l'hémisphère.
- `tourne la pièce sélectionnée pour l'aligner avec les autres pièces de la clôture` : tourne une pièce autour de son centre du plus petit angle vers la direction de ses voisines (clôtures droites ou courbes).
- Modèle de langage en ligne facultatif, désactivé par défaut, avec un accord qui montre exactement ce qui est envoyé ; aucune clé n'est fournie.
- 8 nouveaux réglages `Intent.*` avec infobulles en français et en anglais ; messages 1110 à 1119.

## 1.0.1 : Plantes et jardins

Nouvelles commandes `TerrainGarden` et `TerrainGardenSchedule` (chapitre du manuel « Plantes et jardins ») :

- Un tableau d'environ 3 500 plantes (arbres, arbustes, vivaces, annuelles, bulbes, graminées, fougères, grimpantes, succulentes, bambous, plantes aquatiques et cultures) avec zones de rusticité, classes de climat, besoins en lumière et en eau, saisons de floraison, régions d'origine et régions où elles sont envahissantes, valeur pour les pollinisateurs et la faune, et une marque de confiance sur chaque ligne. C'est une approximation soignée écrite de mémoire, à faire vérifier par un horticulteur ; elle ne fait pas autorité.
- `TerrainGarden` choisit des plantes adaptées au site (climat, rusticité, lumière, sol, eau, plantes indigènes seulement, ni envahissantes ni toxiques, objectifs comme les abeilles et la faune), les dispose en massif sur le terrain selon quatre styles, montre le jardin à la plantation, après quelques années ou à maturité, à la bonne saison pour l'hémisphère, et signale les problèmes. Les plantes sont des blocs partagés.
- Un calendrier de plantation et d'entretien (semis, plantation, taille, engrais, paillage, arrosage, division, protection, récolte) d'après les dates de gel et le climat mensuel du site, enregistré comme tableur et comme fichier de calendrier ; `TerrainGardenSchedule` le refait à partir des massifs du document.
- Fonctionne pour tout lieu de la Terre : aucun pays par défaut, saisons justes dans les deux hémisphères, climat tiré de la position du modèle. Français et anglais partout. 45 nouveaux réglages (Planificateur de jardin), codes de message 1060-1079.

## 1.0.1 : Données du site et rapport (M3 Env)

- `TerrainReport` fait maintenant le **rapport de site** pour n'importe quel lieu de la Terre : lieu et fuseau horaire, soleil (durée du jour, jour et nuit polaires), météo actuelle et prévision, climat des années passées (tableau mensuel, zone de Köppen, zone de rusticité, degrés-jours, rose des vents, extrêmes), sol (texture, acidité, carbone organique) et risques (séismes, chaleur, froid, fortes pluies, vent, périodes sèches, site bas), sous forme de page web avec graphiques, texte, JSON et CSV, en français ou en anglais, en métrique ou en impérial. Le rapport de vérification de la dernière construction est à un clic (ou à l'option `BuildReport`). `TerrainEnvCache` montre ou efface les réponses enregistrées ; `terra env` et `terra report --site` font la même chose sans Rhino.
- **Rien ne part sur le réseau sans votre permission** (réglage `Env.OnlineConsent`, désactivé par défaut) ; le mode hors ligne travaille à partir des copies enregistrées et dit clairement ce qui manque (messages 1050-1059) ; seules des coordonnées arrondies quittent l'ordinateur ; les services, leurs licences et les adresses exactes envoyées sont listés dans la fenêtre et dans chaque rapport.
- 32 nouveaux réglages `Env.*` ; le résumé du site (lieu, fuseau horaire, zone climatique) peut être gardé dans le fichier Rhino pour les autres outils.

## 1.0.1 : Rendu (M6)

- Rendu (M6) : `TerrainRenderImage` fait une image réaliste du modèle pour n'importe quel lieu, jour et heure (ciel de Hosek-Wilkie, soleil du module Soleil, matériaux physiques avec relief, verre, lustre du tissu, feuilles, personnes, neige et saisons) avec un lancer de rayons sur processeur reproductible pour une graine donnée ; qualités Brouillon, Bonne et Meilleure avec une durée estimée avant le départ, une progression et Échap pour annuler ; `TerrainRenderAnimation` (plateau tournant, une année de saisons, un jour d'ombres mobiles ; images numérotées et PNG animé) ; `TerrainExportScene` (GLB, glTF, USDZ, USDA avec matériaux, soleil, caméra et animation facultative, niveaux de détail, chaque fichier vérifié avant d'être gardé) ; `TerrainLook` (soleil, ciel et vue Rendu ou Raytracé) et `TerrainLodView` ; `terra render image|export|animate|modes` ; français et anglais.

## 1.0.0

Première version. Les 174 identifiants de fonctions du cahier des charges sont réalisés dans le code ; les parties qui exigent Rhino 8 (41 identifiants) sont compilées mais n'ont pas été exécutées dans Rhino ; voir les étapes de vérification dans Rhino (docs/RHINO_VERIFICATION.md).

- Données : GeoTIFF/BigTIFF (tous les types d'échantillons et compressions courants dont ZSTD, LERC et JPEG ; multi-bandes et GeoTIFF pivoté), Esri ASCII, XYZ, Esri BIL/FLT et ENVI, grilles Surfer, SRTM HGT, Erdas IMG ; nuages de points LAS/LAZ/COPC, PLY, PCD, E57 et texte ; ZIP et dossiers, photos ; assistant de téléchargement IGN (facultatif ; interroge l'index de dalles en direct de la Géoplateforme).
- Audit : 24 contrôles, recensement des classes du nuage de points, fiche d'audit HTML et PDF.
- Surface : grille exacte, TIN adaptatif (par e, pourcentage du relief ou nombre de faces ; lignes de rupture ; zones de détail ; nouveau détail local d'une région (`TerrainRedetail`, `terra redetail`) ; jeux de niveaux de détail), TIN de nuage de points, carreaux NURBS, maillage de quadrilatères, surface par points de contrôle, lissage (signalé).
- Solide : plat, coque, socle, base en gradins ; murs propres ; découpe en blocs ; préparation imprimante/CNC ; déblai et remblai ; étiquettes gravées.
- Style : palettes avec éditeur de dégradé, ombrage, pente, courbure, eau, drapage de photos (fichiers de position, images pivotées, photos d'appareil, orthophotographies IGN facultatives), contrôles de vision des couleurs, préréglages.
- Dessin : courbes de niveau avec étiquettes, coupes et profil en direct, points cotés, graduations de grille, empreinte de référence, annotations.
- Vérification : AC-1 à AC-10 chiffrés, contrôle aller-retour de chaque format d'export, reconstruction et comparaison.
- Interface : assistant en sept pages plus un onglet Tous les réglages, français et anglais, utilisation au clavier, texte agrandissable, aide F1, tutoriel intégré et manuel avec recherche ; chaque réglage est aussi une option de commande, un champ `.terrajob` et un argument `--set` en ligne de commande.
- Sans interface : outil en ligne de commande `terra`, exécution par lots et service HTTP local.

Les mises à jour arrivent par le gestionnaire de paquets de Rhino (Yak). Les travaux enregistrés par les versions précédentes s'ouvrent et sont mis à niveau automatiquement.

## 1.0.1 : Tour de corrections O : altitudes partout, données du site, image vivante

- **Les altitudes fonctionnent pour tout lieu de la Terre.** Le géoïde mondial EGM96 (NGA, grille de 15 minutes d'arc, domaine public, précision d'environ 0,5 à 1 m) est livré avec le module : la conversion entre hauteurs ellipsoïdales et altitudes marche partout sans rien fournir ; une grille nationale est choisie selon le lieu là où elle est livrée ou proposée par le catalogue de 163 grilles nationales de 31 pays, téléchargée seulement avec votre accord depuis cdn.proj.org et vérifiée par son SHA-256. `terra grids`, `terra height --list` et l'option *Méthode* de `TerrainHeights` ne montrent que ce qui s'applique au lieu, avec la précision que donne la source.
- **Données du site après une construction.** *Récupérer les données du site automatiquement* : désactivé tant que vous n'avez pas accepté une fois ; ensuite le rapport de site est écrit après chaque construction. La zone climatique hors ligne est lue sur une carte mondiale livrée jamais devinée d'après la latitude.
- **Une image vivante.** `TerrainRenderLive` et `TerrainRealistic` (rendu progressif sur le processeur ; pas un moteur temps réel), et la série d'éclairages peut utiliser le moteur Terra.
- **Tous les pays.** `terra download` et `terra imagery` lisent la boîte dans le système de coordonnées que vous nommez et laissent le lieu choisir le fournisseur ; l'auto-test construit dans un fuseau UTM ; les flux de téléchargement INSPIRE (ATOM) trouvent les feuilles automatiquement (un fournisseur national d'abord).

## 1.0.1 : Ronde de correction Q : tous les systèmes de coordonnées, aucun climat deviné par la latitude, commandes de géométrie dérivée en français, trous dans l'audit

- **Plus aucun système de coordonnées EPSG valide n'est « non implémenté ».** Les 26 qui l'étaient (listés dans `docs/CRS_NOT_IMPLEMENTED.md` : zones azimutales équidistantes, Krovak modifié, une grille nationale, Laborde, Guam, Cassini-Soldner hyperbolique, orthographique locale, Bonne, stéréographique polaire variante C, conique quasi conforme, une grille minière et les grilles UTM par zones) se convertissent maintenant, et chacun a été comparé à PROJ ou, là où PROJ n'a pas la méthode, à l'exemple travaillé de la note d'orientation EPSG. L'azimutale équidistante est calculée à partir de la géodésique (vérifiée contre l'algorithme de Karney à un micromètre près).
- **Un climat n'est jamais deviné d'après la latitude.** Les arbres, les pelouses, les jardins et la scène de démonstration lisent la classe du lieu sur la carte du monde fournie (latitude et longitude du modèle) ; sans lieu et sans classe nommée ils disent « Le climat du site n'est pas connu » (E1211) et demandent une zone. Deux lieux de même latitude ont maintenant chacun leur climat.
- **Du français partout dans les commandes de géométrie dérivée.** `terra contours`, `spot`, `profile`, `section`, `curvature`, `grid`, `rampcheck` et le rapport d'empreinte affichent des mots et des nombres français avec `--lang fr` ; une erreur d'usage de `terra materials`, `aoi`, `recent` et `render` donne le code de sortie 2 comme toutes les autres commandes.
- **L'audit en dit plus.** Un trou d'un ou plusieurs nœuds entre deux dalles de données est nommé (A-08, W1212) ; une marche à un raccord est signalée quel que soit le nombre de paires d'échantillons (A-10) ; des dalles de systèmes de coordonnées différents sont refusées avec leur propre texte (E1210) au lieu de celui d'un fichier sans système.
- `terra help do` liste les 53 opérations avec une aide d'une ligne et un exemple en anglais et en français ; la précision indiquée de trois référentiels à méridien d'origine autre que Greenwich ne dit plus 600 km (une confusion d'unités du générateur du registre).

## 1.0.1 : ronde de correction T : le modèle de hauteurs national reste dans son pays, fichiers hostiles, couleurs de l'image en direct, une commande pour la liste différentielle

- **Un voisin de la France n'est pas français.** Le modèle de hauteurs national livré avec le module (RAF20, étiqueté IGN69) n'est plus choisi qu'à l'intérieur du contour de la France ; la tolérance de 5 km ne vaut que pour les côtes, de sorte que Genève, Bâle, Kehl, Luxembourg, Irun, Monaco, Andorre-la-Vieille et Mouscron reçoivent le géoïde mondial EGM96 (ou la grille de leur propre pays). Une grille donnée par un simple nom ne prend plus le système de hauteurs français : c'est celui que la grille indique, ou « système vertical inconnu » (avertissement W1260) ; RAF20, RAC23 et EGM96 ne sont jamais remplacés par un fichier de même nom dans un dossier de données.
- **Un petit fichier hostile ne peut pas épuiser la mémoire.** FBX, GeoTIFF, TIFF, PNG, 3MF, blocs de points LAZ et PCD, jeux de textures, villes enregistrées et archives de paquets tirent la taille à laquelle ils se décompressent d'un budget (au plus 64 fois le fichier plus une marge fixe, jamais plus de 512 Mo) ; un FBX de 0,5 Mo qui demandait 2 Go est désormais refusé avec un message.
- **L'image en direct a les bonnes couleurs et le bon sens** (l'ordre des octets du bitmap de la plateforme est lu, pas supposé), ne s'arrête plus en silence sur une erreur et reconstruit sa scène en arrière-plan quand le document est resté tranquille ; le téléchargement d'une grille de hauteurs montre sa progression, Échap l'annule et un dépassement de délai le dit.
- **Plus petit :** masquer le calque courant dit quel calque n'a pas été masqué ; `terra height` et `terra grids list` parlent français avec des nombres français ; la nomenclature logicielle (SBOM) dit ce qu'elle couvre ; le flux de travail de publication ne donne chaque secret qu'à l'étape qui en a besoin et épingle ses actions ; `scripts/regen_differential.sh` est la commande unique pour la liste de la suite différentielle.
