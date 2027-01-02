# Ce que seul vous pouvez vérifier dans Rhino 8

Les parties de Terrain Builder qui tournent dans Rhino ont été compilées avec RhinoCommon 8.0.23304.9001 mais n'ont jamais été exécutées par leurs auteurs : seul vous avez Rhino. Tout ce que le programme décide sans Rhino est couvert par des tests automatiques ; ce fichier liste ce que seul Rhino peut montrer. Il vaut pour Rhino 8 sous Windows et sous Mac. C'est la traduction française de `docs/RHINO_VERIFICATION.md` : mêmes étapes, mêmes numéros, même ordre (si les deux fichiers diffèrent, l'anglais fait foi).

## Comment utiliser ce fichier

- Chaque étape a la même forme : **un numéro** (un préfixe de module et un nombre, par exemple `SU-5`), **un titre**, **Faire et attendre** (ce qu'il faut cliquer ou taper et ce que vous devez voir) et **Renvoyer** (ce qu'il faut m'envoyer : une capture d'écran, le texte de la ligne de commande, ou oui/non). Quand vous répondez, dites le numéro : « SU-5 a échoué : je vois 9 h 40 ».
- Commencez par le **test de fumée** ci-dessous (environ 40 minutes). S'il réussit, faites les sections des modules qui vous intéressent, dans n'importe quel ordre ; chaque section dit combien de temps elle prend.
- Les étapes du noyau (CO) sont numérotées par blocs : CO-1 à CO-78, CO-80 à CO-86, CO-90 à CO-99 et CO-100 à CO-110. Les numéros entre les blocs ne sont pas utilisés ; rien ne manque.
- Une étape qui a besoin d'internet le dit. Tout le reste fonctionne hors ligne.
- **Données d'exemple pour les cas particuliers.** Plusieurs étapes demandent un jeu de données avec un défaut ou une particularité précise (deux dalles avec un trou, un raccord, un système de coordonnées en pieds, des hauteurs dans un système d'altitudes donné, une surface avec des bâtiments, un ancien fichier de projet, le LiDAR d'une ville). Inutile de les chercher : ouvrez un terminal dans le dossier du paquet et tapez `terra sample terra-samples` (sous Windows `terra.exe sample terra-samples` ; ajoutez `--no-city` pour laisser de côté les 19 Mo de LiDAR de villes). La commande écrit le dossier `terra-samples` avec les fichiers cités dans les étapes et un `README.txt` qui dit quelle étape utilise quel fichier. Tout y est inventé (des surfaces lisses et des villes d'immeubles inventés, nommées seulement comme cas d'essai) : rien n'est un vrai lieu. Ce même dossier répond à « je n'ai pas de données » pour les étapes CY-1 à CY-17, CO-71, CO-75, CO-81, CO-90, CO-91 et CO-92.
- Les noms des menus, fenêtres et options de Rhino lui-même (par exemple *Outils > Options > Apparence > Langue*, `SetDotNetRuntime` et son choix *.NET Core*, la liste des unités) sont écrits de mémoire de Rhino 8 et n'ont pas pu être vérifiés, car personne ici ne pouvait lancer Rhino : si l'un est différent dans votre Rhino, dites-le dans votre réponse ; c'est une erreur de ce guide, pas du plug-in.
- Les chemins sont donnés pour Windows et pour Mac quand ils diffèrent. Les commandes de Rhino lui-même (tapées dans la ligne de commande) sont les mêmes sur les deux.
- Copiez la *feuille de résultats* à la fin de cette introduction dans un e-mail ou une note et remplissez-la au fur et à mesure.

## Avant de commencer

- Rhino 8 (Windows ou Mac), avec Terrain Builder installé (étape CO-1), et le panneau ouvert : **Panneaux > Terrain Builder** (dans un Rhino français : *Panneaux*).
- Un nouveau fichier avec **Propriétés du document > Unités** réglées en mètres, sauf si une étape dit autre chose.
- **Test petit écran** (plusieurs étapes le demandent) : rendez l'écran petit et le texte grand, et vérifiez que rien n'est coupé. Windows : *Paramètres > Système > Affichage*, résolution 1366 x 768 et échelle 150 %. Mac : *Réglages Système > Moniteurs*, choisissez la résolution mise à l'échelle *Texte plus grand*. Sur n'importe quel ordinateur, même sans changer l'écran : dans Rhino lancez `TerrainSettings`, appuyez sur *Préréglages, journal, taille du texte et langue...*, choisissez *TailleTexte* et mettez 150 %, puis tirez le bord de la fenêtre de l'assistant pour la rendre aussi petite que possible (sa plus petite taille est 760 x 520 pixels, ou 90 % de l'écran quand l'écran est plus petit ; elle ne rétrécit pas en dessous). La fenêtre entière doit rester à l'écran, le contenu doit défiler (une barre de défilement) au lieu d'être coupé, et les boutons *Retour*, *Suivant* et *Quitter* doivent rester accessibles.
- Les commandes et les fenêtres suivent la langue de Rhino ; pour essayer le français, lancez `TerrainSettings`, appuyez sur *Préréglages, journal, taille du texte et langue...*, choisissez *Langue* puis *Francais* (aucun redémarrage n'est nécessaire, le titre du panneau change au prochain démarrage), ou démarrez Rhino en français (Windows : *Outils > Options > Apparence > Langue*, puis redémarrez ; sur Mac utilisez l'entrée *Langue* de *Rhino > Réglages*, puis redémarrez).
- Aucune étape n'exige des données d'un pays particulier. Quand une étape a besoin d'un terrain, utilisez les données de votre propre lieu (une dalle d'altitudes ou un fichier LiDAR quelconque ; `TerrainProviders` en trouve) ou l'exemple livré avec le plug-in (`TerrainTutorial`).

## Le test de fumée (environ 40 minutes)

| Étape | Ce qu'elle vérifie | Minutes |
|---|---|---|
| CO-1 | Installation et premier chargement | 5 |
| CO-5 | Auto-test dans Rhino | 3 |
| CO-7 | L'assistant : vos données, votre zone, Construire | 8 |
| CO-9 | Vérifier : VÉRIFIÉ | 3 |
| CO-10 | Export, chaque fichier relu | 4 |
| AP-2 | La boîte *Où ?* pour six lieux | 4 |
| FL-4 | Un arbre debout sur le sol | 3 |
| MA-2 | Un matériau sur un mur | 3 |
| SU-3 | Le soleil de Rhino placé à un lieu et un moment | 4 |
| RN-3 | Une première image | 5 |

## Feuille de résultats

Copiez ce tableau, et écrivez RÉUSSI, ÉCHEC ou PASSÉ et une ligne de notes pour chaque étape que vous avez faite.

| Étape | Résultat | Notes |
|---|---|---|
| CO-1 | | |
| CO-5 | | |
| CO-7 | | |
| CO-9 | | |
| CO-10 | | |
| AP-2 | | |
| FL-4 | | |
| MA-2 | | |
| SU-3 | | |
| RN-3 | | |

## Cœur : installation, assistant, construction, vérification, export (CO)

Environ 60 minutes pour toute la section. Ce sont les premières choses qu'un débutant fait ; elles reprennent ce qui a été vérifié pour la première version, écrites pour n'importe quel lieu de la Terre.

### CO-1. Installation et premier chargement

**Faire et attendre :** Fermez Rhino. Décompressez le paquet une seule fois dans un dossier permanent et installez toujours à partir de là (installer le même plug-in à partir de plusieurs copies décompressées peut faire répondre Rhino « ID déjà utilisé »). Soit lancez `_PackageManager` dans Rhino 8, cherchez *Terrain Builder*, appuyez sur *Installer* et redémarrez Rhino ; soit lancez `_PlugInManager`, appuyez sur *Installer...*, choisissez `TerrainBuilder.rhp` dans le dossier `net8.0` (essayez `net7.0` si Rhino le refuse : les deux dossiers contiennent les mêmes fichiers ; quel .NET utilise chaque version de Rhino 8 est une déclaration de McNeel et n'est pas vérifié ici ; `net48` sert au runtime .NET Framework facultatif sous Windows) et redémarrez Rhino. Après le redémarrage, tapez `TerrainAbout` : il affiche le nom du produit, sa version, la version de Rhino et le runtime utilisé. Le menu *Panneaux* liste *Terrain Builder*. Erreurs de chargement connues et leur sens : « Object reference not set to an instance of an object » veut dire que le plug-in n'a pas d'identité (une erreur de fabrication, signalez-la) ; « ID already in use » veut dire que Rhino détient déjà ce plug-in depuis une autre copie (fermez complètement Rhino, supprimez les anciens dossiers décompressés, rouvrez, installez une seule fois).

**Renvoyer :** le texte affiché par `TerrainAbout` ; pour toute boîte d'erreur, son texte exact et, s'il y a un bouton *Détails*, le texte qu'il cache.

### CO-2. Installation à partir du fichier de paquet avec Yak

**Faire et attendre :** Sur une machine sans Terrain Builder, ouvrez un terminal dans le dossier qui contient `terrain-builder-<version>-rh8_0-any.yak` et lancez Yak, livré avec Rhino 8 : sous Windows `"C:\Program Files\Rhino 8\System\Yak.exe" install terrain-builder-<version>-rh8_0-any.yak` ; sur Mac `/Applications/Rhino\ 8.app/Contents/Resources/bin/yak install terrain-builder-<version>-rh8_0-any.yak`. Redémarrez Rhino, puis `TerrainAbout` affiche la version. Installez une version plus récente de la même façon : l'ancienne est remplacée.

**Renvoyer :** la sortie de `TerrainAbout` et ce que Yak a affiché.

### CO-3. Installation à partir du fichier .rhi

**Faire et attendre :** Rhino 8 étant fermé, double-cliquez sur `terrain-builder-<version>.rhi`. L'installateur de Rhino propose d'installer le plug-in ; redémarrez Rhino ; `TerrainAbout` fonctionne. Le `.rhi` a la même disposition et les mêmes fichiers que le `.yak` (les mêmes octets sous deux noms, voulu : les auteurs ne connaissent aucune autre disposition qu'exigerait l'installateur `.rhi` de Rhino). Si le double-clic ne fait rien, dites-le : c'est la seule disposition de fichier du paquet qui n'a pas pu être essayée sans Rhino, et le `.yak` (CO-2) ou `terra package install` (CO-4) font le même travail.

**Renvoyer :** oui/non, et ce qui est apparu.

### CO-4. Installation sans Yak

**Faire et attendre :** Décompressez `TerrainBuilder-<version><label>-offline.zip` (pour ce paquet `TerrainBuilder-1.0.2-recovered-offline.zip`) et ouvrez un terminal dans le dossier décompressé : sous **Windows** une Invite de commandes, sur **Mac** le Terminal. Lancez `terra package install <chemin de>\terrain-builder-<version>-rh8_0-any.yak` (sur Mac `./terra package install <chemin de>/terrain-builder-<version>-rh8_0-any.yak`). Sous Windows `terra` est `terra.exe` de ce dossier, un seul programme qui n'a besoin de rien d'installé ; si le dossier ne le contient pas, `terra.cmd` fait la même chose mais demande le Runtime .NET 8 gratuit de Microsoft. Sur Mac c'est le script `terra` (si le Mac dit permission refusée, lancez une fois `chmod +x terra` ; il demande aussi le Runtime .NET 8, pas seulement celui qui est dans Rhino). Il affiche le dossier dans lequel il installe (sous Windows sous `%APPDATA%\McNeel\Rhinoceros\packages\8.0\terrain-builder\<version>`, sur Mac sous `~/Library/Application Support/McNeel/Rhinoceros/packages/8.0/terrain-builder/<version>`). Redémarrez Rhino : le plug-in se charge (`TerrainAbout`). `terra package uninstall` le retire.

**Renvoyer :** le dossier affiché par l'outil, la sortie de `terra --version` (et lequel de `terra.exe`, `terra.cmd` ou `./terra` vous avez utilisé ; sous Windows, si Windows a demandé une confirmation avant de lancer `terra.exe`), et la sortie de `TerrainAbout`.

### CO-5. Auto-test dans Rhino

**Faire et attendre :** Tapez `TerrainSelfTest`. Chaque ligne dit `PASS` et la dernière ligne est `SELF-TEST PASSED` (dans un Rhino français : `AUTO-TEST RÉUSSI`). Il construit un plan, un paraboloïde et un solide sinusoïdal à travers toute la chaîne, les convertit en maillages et en Breps de Rhino et contrôle `IsValid`, `IsClosed`, `IsSolid`, les hauteurs et le volume par rapport à une valeur indépendante. Il lance aussi le contrôle de l'historique des objets : s'il affiche `HISTORY WORKS`, vous pouvez activer `Document.UseHistory` avec `TerrainSet`, choisir la zone avec `TerrainPickArea` et regarder le terrain se reconstruire quand vous déplacez la courbe de la zone.

**Renvoyer :** toute la sortie de la commande (sélectionnez l'historique de la commande et copiez-le).

### CO-6. La sonde de recherche `TerrainSpike`

**Faire et attendre :** Tapez `TerrainSpike`. Elle écrit `terrain-spike-report.txt` dans le dossier temporaire (Windows `%TEMP%`, Mac `$TMPDIR`) et l'affiche. Elle répond à : **R-02** si les sommets des maillages restent en double précision, en mémoire et après enregistrement et réouverture d'un `.3dm` ; **R-03 / R-04** le temps et la précision de la construction de Breps et de solides de 10 000 à 500 000 faces ; **R-05** si Rhino importe un DXF et un OBJ écrits par ce plug-in ; **R-09** la ligne de plate-forme (système d'exploitation, processeur, runtime ; sur Mac aucun fichier non géré n'est attendu dans le dossier du plug-in) ; **R-10** que le contrôle de carte peut être créé ; **R-14** où Yak a été trouvé.

**Renvoyer :** le rapport affiché (ou le fichier `terrain-spike-report.txt`).

### CO-7. L'assistant : vos données, votre zone, Construire

**Faire et attendre :** Tapez `Terrain`. L'assistant s'ouvre sur l'**écran rapide** avec trois cartes et un gros bouton *Construire*. *1 Vos données* : appuyez sur *Ajouter un dossier...* ou *Ajouter des fichiers...* (ou déposez des fichiers sur la fenêtre) et choisissez des dalles d'altitudes ou un fichier LiDAR de **votre propre lieu, dans n'importe quel pays et n'importe quel système de coordonnées** (trouvez-en avec `TerrainProviders`, ou utilisez les données d'exemple du plug-in avec `TerrainTutorial`). Une ligne dit comment la vérification s'est passée (*Les N contrôles sont réussis* ou *N remarques - à examiner*) ; Rhino ne doit jamais afficher « ne répond pas » pendant la lecture d'un gros dossier, et *Annuler* arrête en moins d'une seconde. *2 Votre zone* : une dalle d'au plus 4 millions de nœuds est choisie pour vous ; pour toute zone plus grande, ou plusieurs dalles, aucune zone n'est devinée et *Construire* est grisé avec la raison écrite dessous tant que vous n'en avez pas choisi une (dessinez sur la carte, sélectionnez une courbe fermée dans Rhino, ou utilisez une dalle entière). Des données sans système de coordonnées s'arrêtent avec le message E201 et disent où en nommer un ; il ne suppose jamais un pays. *3 Que voulez-vous ?* : *Surface du terrain* ou *Bloc solide*, courbes de niveau, photos, et le niveau de détail *Rapide*, *Équilibré* ou *Exact* décrit en mots (« La surface reste à moins de 5 cm de vos données. Environ 31 000 faces... »). Appuyez sur *Aperçu*, puis *Construire*. Une carte de résultat dit en mots ce qui a été vérifié (*Vérifié : correspond exactement à vos données* ou *Vérifié : à moins de 5 cm de vos données*), propose le rapport et *Et maintenant ?*, et chaque vue zoome sur le terrain. Entrée ne construit jamais. *Retour*, *Suivant*, *Quitter*, Échap et F1 (le manuel à la bonne section) fonctionnent sur chaque page ; la liste Niveau (Débutant, Standard, Expert) change la quantité de choses montrées.

**Renvoyer :** une capture d'écran de l'écran rapide avant *Construire* et de la carte de résultat, et le texte de la ligne de vérification.

### CO-8. Le tutoriel

**Faire et attendre :** Lancez `TerrainTutorial`. Il liste d'abord les deux exemples sur la ligne de commande et demande lequel construire (Entrée prend `SynthetiqueMetres` ; les options sont `SynthetiqueMetres` et `SynthetiqueAlbers`). Choisissez d'abord `SynthetiqueMetres`. Il construit pas à pas un solide d'environ 100 m (100 x 100 cellules) à partir d'un terrain **inventé** avec trois bâtiments inventés à toit plat de 5, 8 et 11 m (WGS 84 / UTM zone 35S, une grille transverse de Mercator de l'hémisphère sud) ; chaque étape dit clairement que les données sont synthétiques. Attendu : chaque étape s'affiche sans erreur, **20 004 faces**, le mot `VERIFIED`, le rapport s'ouvre dans le navigateur, et les trois bâtiments sortent de la surface comme des marches. La même zone construite avec *Murs nets* désactivé donne 20 788 faces (un quad de mur par arête de bord) avec la même forme.

Lancez ensuite `TerrainTutorial` de nouveau et choisissez `SynthetiqueAlbers` (GDA94 / Australian Albers, une grille conique à aires égales, environ 90 m) : attendu **16 204 faces** (16 908 avec *Murs nets* désactivé), `VERIFIED`, et les trois bâtiments qui sortent de la surface comme des marches. Ces exemples ne sont que des échantillons ; toutes les autres étapes de ce fichier valent pour n'importe quel lieu.

**Renvoyer :** le nombre de faces et le texte de la ligne de commande.

### CO-9. Vérifier

**Faire et attendre :** Sélectionnez le terrain que vous avez construit et lancez `TerrainVerify`. La ligne de commande affiche les dix garanties avec des nombres et le mot `VERIFIED` ; l'en-tête du panneau montre le badge vert VÉRIFIÉ, le nom, le mode, la plus grande erreur, une empreinte de 12 caractères, le nombre de faces et la surface. Déplacez un sommet du terrain à la main et relancez `TerrainVerify` : il dit ce qui diffère (le nombre de nœuds et la plus grande différence) et ne dit pas VERIFIED. Appuyez sur Annuler : VERIFIED de nouveau.

**Renvoyer :** les deux sorties de la ligne de commande.

### CO-10. Export, chaque fichier relu

**Faire et attendre :** Lancez `TerrainExport` et exportez l'un après l'autre : `obj`, `stl`, `step`, `dxf` et un format écrit par Rhino lui-même (`3dm` ou `dwg`). Chaque fichier est relu et mesuré par rapport au modèle ; la ligne de commande affiche un tableau avec une ligne par format et `PASS` ou `FAIL` ; un `.report.html` et un `.provenance.json` apparaissent à côté de chaque fichier, et le crédit de vos données y est écrit (le fournisseur choisi, ou « non enregistré »). Le DXF demande quel écrivain utiliser (celui de Rhino ou celui du plug-in) ; ouvrez le DXF du plug-in avec `_Import` et vérifiez que le solide arrive.

**Renvoyer :** le tableau affiché par la commande, et ce que vous voyez après l'import du DXF.

### CO-11. Courbes de niveau, coupes et sonde de profil

**Faire et attendre :** `TerrainContours` avec un intervalle de 1 m : des courbes avec étiquettes apparaissent sur leur propre calque, les courbes maîtresses plus épaisses. `TerrainSection` avec deux points (ou une courbe) écrit `terrain-profile-*.csv`, `.dxf` et `.svg` à côté du fichier enregistré (ou dans le dossier temporaire quand le fichier n'est pas enregistré) et dessine le profil 2D à côté du modèle. `TerrainSectionProbe` : tirez une ligne et le profil suit en direct.

**Renvoyer :** une capture d'écran des courbes et du profil, et les noms des fichiers écrits.

### CO-12. La sonde : un point par ses coordonnées

**Faire et attendre :** Lancez `TerrainProbe` et choisissez l'option *Coordonnées*. Collez une latitude et une longitude comme `-33.05 -71.60` (degrés décimaux ; essayez aussi degrés-minutes-secondes). La ligne de commande affiche le point dans le système de coordonnées de votre modèle, sa latitude et sa longitude et sa hauteur avec le nom du système vertical que les données indiquent (ou dit qu'elles n'en indiquent aucun), et un repère est dessiné sur le terrain à ce point quand il est dans le modèle.

**Renvoyer :** le texte de la ligne de commande.

### CO-13. Réglages, préréglages et réglages rapides du panneau

**Faire et attendre :** `TerrainSettings` ouvre une fenêtre avec la liste de tous les réglages et une zone de recherche (la même liste que *Afficher tous les réglages en liste* de l'assistant) : tapez un mot (par exemple *courbe*) dans la zone de recherche et les réglages correspondants sont listés (survolez un réglage pour voir son aide) ; changer un réglage et fermer la fenêtre change la prochaine construction. Appuyez sur son bouton *Préréglages, journal, taille du texte et langue...* : la ligne de commande propose alors *TousReglages*, *EnregistrerPrereglage*, *ChargerPrereglage*, *Reinitialiser*, *Journal*, *NiveauJournal*, *JournalAnonyme*, *ExporterPrereglage*, *ImporterPrereglage*, *TailleTexte* et *Langue* ; tapé avec un tiret, `-TerrainSettings` montre aussitôt cette même liste d'options et n'ouvre aucune fenêtre (dites-le si la fenêtre s'ouvre quand même : la forme avec tiret est faite pour les scripts). `TerrainSet` avec `Liste` affiche tous les réglages ; `TerrainSet Surface.MaxError=0.05` en règle un, et `TerrainSet Surface.MaxError` seul demande la valeur. Dans le panneau changez *Erreur max* dans les réglages rapides, appuyez sur *Appliquer*, puis lancez `TerrainSet` > `Liste` : la nouvelle valeur est la valeur par défaut. `TerrainStylePreset` enregistre le style comme préréglage et le recharge. *Remettre les valeurs recommandées* à l'étape 3 de l'assistant remet les réglages changés.

**Renvoyer :** oui/non pour chacun.

### CO-14. Le point d'ancrage terrestre et le nord

**Faire et attendre :** Après une construction, lancez la commande Rhino `EarthAnchorPoint` (une fenêtre avec la latitude, la longitude et l'altitude ; les mêmes données sont aussi sur une page de *Propriétés du document*) : la latitude et la longitude de l'origine du modèle sont remplies, et la direction du nord est la rotation du modèle plus la convergence des méridiens de la projection cartographique au site (zéro sur le méridien central de la zone cartographique, quelques degrés au bord d'une zone ; le signe est positif à l'est du méridien dans l'hémisphère nord). Vérifiez le signe avec la boussole de Rhino dans une vue de dessus : le nord vrai doit se trouver légèrement à l'ouest de +Y quand le site est à l'est du méridien central de sa zone (hémisphère nord).

**Renvoyer :** le lieu, la latitude et la longitude affichées, l'angle du nord et ce que montre la boussole.

### CO-15. Les deux runtimes (Windows)

**Faire et attendre :** Rhino 8 pour Windows peut faire tourner les plug-ins sur .NET (par défaut) ou sur le runtime facultatif .NET Framework 4.8. Faites CO-1, CO-5 et CO-8 une fois sur chacun : tapez `SetDotNetRuntime`, choisissez *.NET Core* (puis *.NET Framework*), redémarrez Rhino et recommencez. `TerrainAbout` nomme le runtime utilisé. La construction du tutoriel doit afficher la **même empreinte de géométrie** sur les deux runtimes (comparez les deux entre elles). Sur .NET Framework vérifiez aussi que le journal de Rhino ne montre aucun message « could not load System.Text.Json / System.Memory » et que Grasshopper montre l'onglet Terrain Builder. Sur Mac il n'existe qu'un runtime : faites seulement CO-1, CO-5 et CO-8.

**Renvoyer :** la ligne du runtime et l'empreinte de géométrie pour chaque runtime.

### CO-16. Grasshopper (les composants)

**Faire et attendre :** Copiez `TerrainBuilder.Gh.gha` dans le dossier des composants de Grasshopper (dans Grasshopper : *Fichier > Dossiers spéciaux > Dossier des composants* ; sous Windows c'est `%APPDATA%\Grasshopper\Libraries` ; sur Mac le même menu montre le dossier), redémarrez Rhino, ouvrez Grasshopper : un onglet *Terrain Builder* contient Source, Audit, Area, Surface, Solid, Style, Build et Verify. Reliez Source, Area, Surface et Build sur une zone de 300 m x 300 m et mettez `Run` à vrai : Build affiche `working` aussitôt, Grasshopper reste réactif, et les sorties sont les données de vérification, le rapport HTML et le JSON de provenance. Chaque réglage d'un groupe est une entrée facultative nommée par son chemin (`Surface.MaxError` ...).

**Renvoyer :** une capture d'écran du canevas et des sorties de Build.

### CO-17. Clavier, langue et taille du texte

**Faire et attendre :** Dans l'assistant Alt+1, Alt+2 et Alt+3 ouvrent les trois étapes, Alt+F cherche dans les réglages, F1 ouvre le manuel à la section correspondante, Échap ferme (avec une question après des changements). `TerrainSettings`, le bouton *Préréglages, journal, taille du texte et langue...*, puis *TailleTexte* met le texte à l'échelle de 75 à 200 %. Démarrez Rhino en français : l'assistant, le panneau, les messages et les invites des commandes sont en français sans aucun anglais restant, et les nombres des messages utilisent la virgule décimale.

**Renvoyer :** tout texte anglais que vous voyez encore en français, en capture d'écran.

### CO-18. Échap, Annuler et un gros modèle

**Faire et attendre :** Construisez un modèle de plus de 100 000 faces avec *Sortie* réglée sur *Les deux* (ou un modèle NURBS). La ligne de commande prévient que convertir autant de faces en Brep peut prendre des minutes ; appuyez sur Échap pendant la conversion : en moins d'une seconde elle dit que la conversion a été arrêtée et que le document n'a pas changé (l'appel de Brep qui ne peut pas être interrompu se termine en arrière-plan et son résultat est jeté) ; la liste d'annulation ne montre aucun nouvel enregistrement, aucun objet ni calque n'apparaît, et un deuxième `TerrainBuild` juste après fonctionne et donne la même empreinte qu'une construction non interrompue. Après 10 secondes sans Échap elle dit que l'étape est longue. Un Annuler après une construction complète retire tout le terrain en une fois, et le zoom n'est pas une étape d'annulation. Regardez le menu *Édition* avant cet Annuler : Rhino nomme l'étape d'après la commande (par exemple *Annuler TerrainBuild*), parce qu'une commande est un seul enregistrement d'annulation et que le plug-in ne peut pas le renommer de l'intérieur ; dites ce qu'il affiche.

**Renvoyer :** le texte de la ligne de commande et la liste d'annulation avant et après.

### CO-19. Les options de la ligne de commande dans votre langue

**Faire et attendre :** Démarrez Rhino en français. Lancez `TerrainBuild` : l'invite, les lignes qu'il affiche et les noms des options sont en français (par exemple *Zone*, *ErreurMax*, *Solide*, *Courbes*, et *Oui* ou *Non* après une option), et Entrée lance la construction. Tapez les premières lettres du nom français d'une option pour la choisir. Lancez ensuite la même commande depuis une macro avec les noms anglais : `-_TerrainBuild Area ...` ou `-_TerrainSet Surface.MaxError=0.05` fonctionnent toujours, car le nom anglais est toujours accepté. Faites de même dans un Rhino anglais : les noms sont les noms anglais. Les noms d'options n'ont que des lettres et des chiffres, sans accents.

**Renvoyer :** une capture d'écran de l'invite de `TerrainBuild` en français, et oui/non pour la macro avec les noms anglais.

### CO-20. Rhino charge-t-il le plug-in ? (App Control)

Les étapes CO-20 à CO-23 concernent un ordinateur qui applique App Control for Business (Windows seulement ; sur Mac, ou sur un ordinateur sans une telle politique, écrivez PASSÉ pour les quatre). Le paquet qu'on vous a donné peut ne pas être signé (la fabrication ne peut signer que si son auteur a un certificat ; `terra package check` dit ce qu'il en est). Ces étapes cherchent ce qui se passe vraiment. Le contexte et les options sont dans `docs/APP_CONTROL.md`. Rien ci-dessous ne désactive une politique : ne demandez à personne de le faire.

**Faire et attendre :** Installez le paquet (Gestionnaire de paquets, ou `Yak.exe install terrain-builder-<version>-rh8_0-any.yak`, ou le `.rhi`) et démarrez Rhino 8. Tapez `TerrainAbout`. Attendu : une ligne `Terrain Builder <version> - Rhino ...` et une seconde ligne qui commence par *Signature du code :* (en anglais *Code signing:*) et dit combien de fichiers de Terrain Builder portent une signature. Si Rhino dit au démarrage qu'il n'a pas pu charger le plug-in, ou si `TerrainAbout` est une commande inconnue, c'est le résultat : n'essayez pas d'autres astuces, passez à CO-21.

**Renvoyer :** oui/non (`TerrainAbout` affiche-t-il quelque chose ?), les deux lignes, et pour un échec le texte exact du message de Rhino et du message de Terrain Builder s'il en montre un.

### CO-21. Le rapport de démarrage

**Faire et attendre :** Tapez `TerrainDiagnose`. Attendu : un court rapport (en anglais ou en français selon la langue de Rhino) avec le fichier qu'il nomme, le dossier, combien de fichiers de Terrain Builder portent une signature, les endroits de l'Observateur d'événements à regarder et ce qu'il faut demander au service informatique ; la dernière ligne dit où le rapport a été écrit (sous Windows `%LOCALAPPDATA%\TerrainBuilder\startup-report.txt` ; sur Mac la dernière ligne de la commande donne le dossier). Si le plug-in n'a pas pu se charger du tout, cherchez ce fichier à la main (il existe quand le diagnostic propre à Terrain Builder a pu s'exécuter), ou lancez `terra package diagnose "<le dossier de TerrainBuilder.rhp>"` depuis le dossier `cli` du paquet : il fait le même rapport à partir des fichiers.

**Renvoyer :** tout le texte du rapport (ou le fichier).

### CO-22. Ce que Windows a enregistré

**Faire et attendre :** Ouvrez l'Observateur d'événements, **Journaux des applications et des services > Microsoft > Windows > CodeIntegrity > Operational**, et regardez l'heure de l'échec (ou du premier démarrage de Rhino après l'installation). Les événements numérotés **3076**, **3077**, **3033** ou **3034** sont ceux à regarder ; ils nomment le fichier et la politique. Il peut n'y en avoir aucun : c'est aussi un résultat. Si votre politique utilise AppLocker, regardez dans **Journaux des applications et des services > Microsoft > Windows > AppLocker**.

**Renvoyer :** une capture d'écran des événements de l'échec, ou la phrase « aucun événement ».

### CO-23. Après l'autorisation du service informatique

**Faire et attendre :** Quand votre administrateur a ajouté une règle (une règle de signataire pour votre certificat, ou une politique supplémentaire), redémarrez les applications Windows comme ils le demandent et refaites CO-20. Attendu : `TerrainAbout` affiche quelque chose ; lancez alors `TerrainSelfTest` (il se termine par `SELF-TEST PASSED`) et ouvrez l'assistant avec `Terrain`.

**Renvoyer :** oui/non pour chacun, et si une bibliothèque n'a été refusée que plus tard (par exemple à la première utilisation d'une commande : Terrain Builder nomme alors le fichier dans son message).

### CO-24. Noms d'options dans les menus scriptés de chaque module

**Faire et attendre :** Tapez `-_TerrainSun`. À la première invite une liste de choix apparaît (par exemple *Action*). Appuyez sur Entrée, et quand l'invite suivante liste des options, vérifiez que chaque option a un nom d'un seul mot fait de lettres et de chiffres (par exemple `LatitudeDegreesNorth=47.0`, `DistanceBetweenMeasuringPoints=20`), et qu'aucune ne manque : latitude, longitude, date, heure, les options de série. Faites de même pour `-_TerrainSunStudy`, `-_TerrainSunSeries`, `-_TerrainReport`, `-_TerrainEnvCache` et `-_TerrainRenderImage`. Passez Rhino en français et recommencez une fois : les noms sont des mots français accolés (`JourDeLEtude`), toujours des lettres seulement. Cliquez sur une option numérique, tapez un nombre, appuyez sur Entrée : la valeur reste.

**Renvoyer :** une capture d'écran d'un menu en anglais et d'un menu en français, et toute option qui manque ou qui ne peut pas être cliquée.

### CO-25. Une reconstruction garde l'instantané des hauteurs exactes

**Faire et attendre :** Construisez un terrain avec l'instantané des hauteurs exactes activé (*Instantané* dans l'assistant) et, si possible, la texture photo incorporée. Lancez `TerrainUpdate` (ou reconstruisez avec le même nom). Puis `TerrainExport` en OBJ après avoir déplacé les fichiers de dalles : il mesure encore par rapport aux hauteurs incorporées et n'affiche **pas** *NON VÉRIFIÉ*. Annulez la reconstruction : l'instantané de la première construction est de retour.

**Renvoyer :** le texte de la ligne de commande de l'export.

### CO-26. Chaque fenêtre sur un petit écran

**Faire et attendre :** Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) à 1366 x 768 et une échelle de 150 %. Ouvrez `TerrainFigure` (personne), la fenêtre des matériaux (`TerrainMaterial`), les fenêtres Soleil, Rapport du site, Rendu, Plantes, Flore, Ville et `TerrainDo`, et la fenêtre de correction de blocs (construisez quelque chose qui échoue à l'audit). Dans chacune : tout est accessible en faisant défiler, les **boutons Retour/Quitter/Placer/Appliquer sont toujours visibles sous la zone qui défile** (la fenêtre de correction de blocs n'a pas de Retour : elle a ses boutons de correction et *Quitter*, qui fait comme Échap), et l'image de la figure est plus petite dans une petite fenêtre et plus grande quand vous agrandissez la fenêtre. Dans la fenêtre des matériaux les boutons restent visibles sur l'onglet *Matériau* et sur l'onglet *Ciel*.

**Renvoyer :** une capture d'écran de la fenêtre de la figure et de celle des matériaux.

### CO-27. Les choix des options de TerrainBuild

**Faire et attendre :** Lancez `-_TerrainBuild`. Choisissez *Vides* plusieurs fois : il va Void, Constant, Interpolate, Tin, Idw, MinCurvature, puis revient à Void (OtherSource n'apparaît qu'après qu'un fichier source de remplissage est défini). Choisissez *Mode* plusieurs fois : ExactGrid, AdaptiveTin, PointCloudTin, NurbsPatches, retour à ExactGrid.

**Renvoyer :** les deux suites que vous voyez.

### CO-28. Une seule version partout

**Faire et attendre :** `TerrainAbout` affiche la même version que le nom du fichier de paquet (par exemple `terrain-builder-1.0.1-rh8_0-any.yak` pour la version 1.0.1), et le texte « working title » n'apparaît nulle part. `TerrainSelfTest` et les pieds de page des rapports affichent aussi la même version.

**Renvoyer :** la première ligne de `TerrainAbout`.

### CO-29. Unités du fichier

**Faire et attendre :** Dans un fichier dont les unités sont *Aucune* (nouveau fichier, réglez `Unites` sur aucune) lancez une petite construction : la ligne de commande dit que des mètres sont supposés. Dans un fichier en millimètres ou en pieds le terrain a la bonne taille (une zone de 300 m fait 300 000 mm, 984 ft). Lancez `TerrainPrinterCheck` en millimètres et en pouces : les tailles qu'il cite concordent.

**Renvoyer :** le texte de la ligne de commande.

### CO-30. L'historique du document suit la courbe de la zone

**Faire et attendre :** Construisez un terrain avec *Conserver l'historique Rhino* activé (dans l'assistant ; dans la commande `TerrainBuild` c'est l'option *Utiliser historique*), puis déplacez un point de contrôle de la courbe de la zone. Le terrain suit sans figer Rhino ; sur un grand terrain il suit comme un aperçu plus grossier et la ligne de commande le dit (*mis à jour en aperçu rapide (maillage plus grossier)*) ; Échap arrête une reconstruction et l'objet garde sa forme ; `TerrainUpdate` donne le terrain en pleine qualité.

**Renvoyer :** oui/non et le texte de la ligne de commande.

### CO-31. L'origine du projet : `TerrainOrigin`

**Faire et attendre :** Choisissez une zone (CO-7), puis lancez `TerrainOrigin`. Le menu propose `CoinSudOuest`, `CentreZone`, `PointChoisi`, `XYZLibre`, `CoordonneesBrutes` et `Defaut`. Choisissez `CoinSudOuest` : il demande l'arrondi en mètres (1, 10, 100 ou 1000 ; 100 est proposé, Entrée le garde) et affiche `Choix de l'origine enregistré.`. Construisez le terrain : le coin sud-ouest de la zone se trouve à un pas d'arrondi près du point (0, 0) du fichier Rhino. Relancez `TerrainOrigin` avec `CentreZone` et 10 m : après la construction suivante le milieu du terrain se trouve à moins de 10 m de (0, 0). Avec `PointChoisi` vous cliquez un point du terrain et ce point devient l'origine ; avec `XYZLibre` la commande demande trois nombres (X et Y dans le système de coordonnées du modèle, et l'altitude). Avec `CoordonneesBrutes` le modèle garde les coordonnées de la carte et la commande affiche l'avertissement W340 : à quelle distance de l'origine de Rhino se trouve alors le modèle, et que les valeurs en simple précision y sont arrondies. `Defaut` affiche `Origine : par défaut (angle sud-ouest de la zone arrondi à 100 m).` Échap à n'importe quelle invite laisse tout comme avant.

**Renvoyer :** le texte de la ligne de commande des exécutions `CoinSudOuest` et `CoordonneesBrutes`, et la position du coin du terrain après la construction (sélectionnez-le et lisez sa boîte englobante).

### CO-32. Gestion des hauteurs : `TerrainHeights`

**Faire et attendre :** Lancez `TerrainHeights`. L'invite est `Traitement des altitudes` avec une liste `Mode` et un nombre `Decalage`. Mettez `Decalage` à 2.5 et appuyez sur Entrée : la commande affiche `Altitudes : <mode>, décalage 2.5 m.` suivi d'une courte note sur le système de hauteurs. Construisez le terrain et sondez le même point (`TerrainProbe`) avec et sans le décalage : la hauteur est de 2,5 m plus haute avec lui. Relancez `TerrainHeights` et remettez `Decalage` à 0. Les trois modes sont : hauteurs telles que fournies, hauteurs ellipsoïdales converties en hauteurs au-dessus du géoïde, et l'inverse. Le modèle de conversion est choisi d'après le lieu du modèle (une grille nationale prête pour ce lieu, sinon le géoïde mondial EGM96 ; voir CO-71, `docs/HEIGHT_GRIDS.md` et le chapitre sur les coordonnées et les hauteurs du manuel) ; si vous ne connaissez pas le système de hauteurs de vos données, gardez le premier mode et essayez seulement le décalage.

**Renvoyer :** les deux lignes de la ligne de commande (décalage 2.5 et décalage 0) et les deux hauteurs sondées.

### CO-33. Zones de détail : `TerrainZones`

**Faire et attendre :** Avec un terrain construit à partir d'une zone (CO-7), dessinez deux courbes fermées sur le terrain (un rectangle, une forme libre) et une courbe ouverte. Lancez `TerrainZones` : l'invite dit `Zones de détail : 0 enregistrée(s)`. Choisissez `Ajouter`, acceptez l'erreur verticale maximale proposée (0,005 m), et sélectionnez les trois courbes. La courbe ouverte est refusée avec `<nom> : non fermée, ignorée.` ; la commande affiche `2 zone(s) de détail enregistrée(s).` et, si le mode de surface n'était pas le TIN adaptatif, dit qu'il y a été basculé. Lancez `TerrainBuild` ou `TerrainUpdate` : à l'intérieur des deux courbes le maillage est plus fin qu'à l'extérieur. Relancez `TerrainZones` et choisissez `Effacer` : `0 zone(s) de détail enregistrée(s).`

**Renvoyer :** le texte de la ligne de commande et une capture d'écran des arêtes du maillage (fil de fer) avec les deux zones.

### CO-34. Lignes de rupture : `TerrainBreakLines`

**Faire et attendre :** Avec un terrain construit, dessinez une courbe le long d'une crête, d'un bord de route ou du pied d'un mur. Lancez `TerrainBreakLines` : l'invite dit `Lignes de rupture : 0 enregistrée(s)`. Choisissez `Ajouter` et sélectionnez la courbe : `1 ligne(s) de rupture enregistrée(s).` et, si nécessaire, la note que le mode de surface a été basculé vers le TIN adaptatif. Lancez `TerrainUpdate` : le maillage a des arêtes le long de la courbe (vérifiez en fil de fer). Choisissez `DepuisFichier` et ouvrez un petit GeoJSON, WKT, CSV ou Shapefile de lignes de votre propre lieu ; le compte augmente du nombre de lignes du fichier ; un fichier illisible donne un message et ne change rien. `Effacer` vide la liste.

**Renvoyer :** le texte de la ligne de commande et une capture d'écran des arêtes le long de la courbe.

### CO-35. Emprises : `TerrainFootprint`

**Faire et attendre :** Avec un terrain construit, dessinez dessus deux courbes fermées (par exemple deux contours de bâtiments de votre propre lieu) et lancez `TerrainFootprint`. Sélectionnez-les. Pour chaque courbe la commande affiche sa surface, l'altitude du sol à chaque coin, le sol le plus bas, le plus haut et moyen, et la pente moyenne ; un fichier `footprints-<job>.geojson` est écrit à côté du fichier enregistré (ou dans le dossier temporaire) et les contours sont dessinés sur le calque `Terrain::Footprints`. Relancer la commande remplace les contours au lieu de les doubler. Sans courbe fermée sélectionnée elle dit `Aucune courbe fermée sélectionnée.` ; dans un fichier sans terrain elle dit qu'aucun travail de terrain n'a été trouvé.

**Renvoyer :** le rapport affiché pour une emprise et le nom du fichier GeoJSON.

### CO-36. Comparer avec la surface exacte : `TerrainCompare`

**Faire et attendre :** Construisez un terrain en TIN adaptatif avec une erreur maximale de 0,05 m (CO-7, page surface de l'assistant), lancez `TerrainCompare` et sélectionnez le maillage du terrain. Choisissez `Fantome` : une copie orange de la surface exacte apparaît sur le modèle. Appuyez sur Entrée pour fermer. Relancez avec `CarteChaleur` : le maillage est coloré du bleu (aucune différence avec la surface exacte) au rouge (une différence de e ou plus). Choisissez `Deux`. Entrée ferme l'aperçu et le modèle est inchangé.

**Renvoyer :** une capture d'écran de la carte de chaleur et le texte de la ligne de commande.

### CO-37. Carte de chaleur des écarts : `TerrainDeviation`

**Faire et attendre :** Avec un terrain construit, lancez `TerrainDeviation` et sélectionnez le terrain. Elle demande l'échelle de couleur en mètres (par défaut l'erreur maximale de la construction, au moins 0,01 m). Entrez 0.05 : une carte de chaleur apparaît, bleue là où le modèle égale la source et rouge là où il en diffère de 0,05 m ou plus ; la ligne de commande dit qu'Entrée la ferme. Après fermeture, le modèle et ses couleurs sont inchangés. Déplacez à la main un sommet du terrain de 1 m vers le haut et relancez la commande : cet endroit est rouge.

**Renvoyer :** une capture d'écran des deux cartes de chaleur.

### CO-38. Recolorer sans reconstruire : `TerrainRecolor`

**Faire et attendre :** Sélectionnez un maillage de terrain et lancez `TerrainRecolor`. Les options `Degrade`, `Mode`, `Bandes` et `VisionCouleurs` montrent leur valeur actuelle. `Degrade` parcourt les six palettes (terrain, hypsométrique douce, atlas classique, gris, fort contraste, sûre pour le daltonisme), `Mode` parcourt les modes de couleur, `Bandes` demande un intervalle de bandes en mètres (0 = désactivé) et `VisionCouleurs` parcourt désactivé, protanopie, deutéranopie, tritanopie et niveaux de gris. Appuyez sur Entrée : les couleurs changent aussitôt et la ligne de commande dit `Recoloré sans reconstruire la géométrie.` ; le nombre de faces, la forme et les marques de l'objet ne changent pas (`TerrainVerify` dit toujours VERIFIED). Annuler redonne les anciennes couleurs.

**Renvoyer :** une capture d'écran avant et après, et oui/non pour Annuler et pour `TerrainVerify`.

### CO-39. L'éditeur de palette : `TerrainRampEditor`

**Faire et attendre :** Lancez `TerrainRampEditor`. Une fenêtre avec un éditeur de dégradé s'ouvre, avec la hauteur la plus basse et la plus haute du terrain actuel (ou 0 et 100 quand il n'y en a pas). Changez une couleur et une position, appuyez sur OK : la ligne de commande dit `Custom colour ramp stored.` et que `TerrainRecolor` ou la prochaine construction l'utilise. Lancez `TerrainRecolor` : la palette est la vôtre. *Retour* ou *Quitter* dans la fenêtre ne changent rien. Lancez la commande depuis un script ou une macro (`-_TerrainRampEditor`) : elle dit que l'éditeur a besoin d'une fenêtre et que `Style.CustomRampJson` peut être réglé avec `-_TerrainSet`. La fenêtre doit tenir et défiler sur le petit écran (voir *Avant de commencer*).

**Renvoyer :** une capture d'écran de la fenêtre et du terrain recoloré, et le message de la macro.

### CO-40. La palette est-elle lisible par tout le monde : `TerrainRampCheck`

**Faire et attendre :** Lancez `TerrainRampCheck`. La ligne de commande affiche un rapport sur la palette du style actuel (avec les hauteurs du terrain actuel, ou 0 à 100 sans terrain) : pour la vision normale et pour chaque sorte de déficience de la vision des couleurs, la plus petite et la moyenne des différences de couleur (CIEDE2000) entre classes voisines, la paire de hauteurs où elle est la plus petite, si la clarté monte régulièrement, un verdict, et une dernière ligne avec le score et PASS ou FAIL. Une image `terrain-ramp-check.svg` est écrite dans le dossier temporaire et s'ouvre dans le navigateur. Lancez-la pour la palette `colorblind-safe` et pour la palette `terrain` (choisissez la palette avec `TerrainRecolor`, option `Degrade`, ou dans les réglages de style) : le rapport d'une palette qui échoue nomme les hauteurs où deux classes sont trop proches.

**Renvoyer :** le texte du rapport pour deux palettes et l'image d'une.

### CO-41. Aperçu des déficiences de la vision des couleurs : `TerrainColourVision`

**Faire et attendre :** Sélectionnez un maillage de terrain qui a des couleurs et lancez `TerrainColourVision`. Choisissez la liste `Vision` (protanopie, deutéranopie, tritanopie, niveaux de gris...) et appuyez sur Entrée : le terrain est montré comme le verrait cette personne, la ligne de commande dit `Preview: <sorte>. The model is unchanged.` et Entrée le ferme. L'objet d'origine revient (il était seulement caché) et ses couleurs sont comme avant. Sur un maillage sans couleurs de sommets la commande dit qu'il n'y en a aucune à simuler.

**Renvoyer :** des captures d'écran de deux sortes et de l'état de fermeture.

### CO-42. Grouper et verrouiller le résultat : `TerrainLock`

**Faire et attendre :** Avec un terrain (et autre chose) construit par Terrain Builder, lancez `TerrainLock`. La ligne de commande dit combien d'objets du terrain ont été groupés et verrouillés et que `TerrainUnlock` permet de les modifier. Essayez de déplacer le terrain : il est verrouillé et ne bouge pas. Dans un fichier sans terrain la commande dit qu'aucun travail de terrain n'a été trouvé.

**Renvoyer :** le texte de la ligne de commande et oui/non pour « n'a pas pu être déplacé ».

### CO-43. Déverrouiller : `TerrainUnlock`

**Faire et attendre :** Après CO-42 lancez `TerrainUnlock` : la ligne de commande dit combien d'objets du terrain ont été déverrouillés et dégroupés ; le terrain peut être sélectionné seul et déplacé (Annuler le remet). Une construction dont les réglages demandent de grouper et de verrouiller le résultat sort verrouillée ; `TerrainUnlock` l'ouvre de la même façon.

**Renvoyer :** le texte de la ligne de commande et oui/non pour « a pu être déplacé ».

### CO-44. Facultatif : télécharger des dalles de la source nationale française : `TerrainDownload`

**Faire et attendre :** Cette étape a besoin d'internet et d'une zone en France métropolitaine ; la commande ne fonctionne pour aucun autre lieu. Sans internet, ou pour un autre pays, ne faites que la première partie. Première partie (hors ligne) : avec *Données en ligne* désactivé (par défaut) lancez `TerrainDownload` avec une zone choisie : la commande refuse et dit que les données en ligne sont désactivées, et rien n'est envoyé. Sans zone choisie elle dit d'en choisir une d'abord (`Terrain`, `TerrainPickArea` ou `TerrainLocate`). Avec *Données en ligne* activé et une zone hors de la France métropolitaine elle dit que la zone n'est pas couverte. Deuxième partie (France, en ligne) : activez *Données en ligne*, choisissez une petite zone (quelques centaines de mètres), lancez la commande et choisissez la liste `Produit` (MNT, MNS, MNH, PointCloud ou Imagery). Elle liste les dalles avec leurs tailles et si une somme de contrôle est publiée, demande un dossier, télécharge et affiche le crédit des données ; Échap l'arrête et les fichiers partiels reprennent la fois suivante. Ajoutez le dossier dans l'assistant et construisez (CO-7).

**Renvoyer :** le texte de la ligne de commande de la première partie, et (France seulement) la liste des dalles et la ligne de crédit.

### CO-45. Contrôler les fichiers avant de construire : `TerrainAudit`

**Faire et attendre :** Lancez `TerrainAudit` et choisissez un ou plusieurs fichiers de votre lieu (une dalle, un LAS/LAZ, un ZIP). Rien n'est ajouté au modèle. La ligne de commande affiche une ligne pour chaque contrôle (identifiant, PASS, WARN, BLOCK ou INFO, nom et la preuve avec des nombres) et un rapport HTML s'ouvre dans le navigateur. Un fichier inutilisable fait dire BLOCK à une ligne avec sa raison et la commande se termine par une erreur. Échap ou Annuler dans la boîte de fichiers ne fait rien.

**Renvoyer :** les lignes de la ligne de commande et une capture d'écran du rapport.

### CO-46. La feuille d'audit : `TerrainAuditSheet`

**Faire et attendre :** Après CO-45 ou CO-7 lancez `TerrainAuditSheet`. Si le document ne contient aucune source elle vous demande d'abord de choisir des fichiers. Elle demande ensuite où enregistrer un fichier HTML et écrit la feuille (HTML, et un PDF du même nom à côté) ; la ligne de commande dit `Fiche d'audit écrite :` avec les deux noms et le HTML s'ouvre. Dans les deux, les contrôles, leur état et leurs preuves sont listés, avec la version de Rhino, le nom du fichier, votre nom d'utilisateur et la version du plug-in. Annuler dans la boîte d'enregistrement n'écrit rien.

**Renvoyer :** les deux noms de fichiers et une capture d'écran de la feuille.

### CO-47. Sources récentes et favoris : `TerrainRecent`

**Faire et attendre :** Après avoir chargé une source ou un travail (CO-7), lancez `TerrainRecent` : la liste montre les sources récentes, avec `*` devant celles qui sont épinglées. Sans rien de chargé la commande dit `Aucune source récente pour l'instant.` Choisissez-en une : les options `Utiliser`, `Epingler` (ou `Desepingler`) et `Supprimer` apparaissent. `Utiliser` la charge dans les valeurs par défaut et dit de lancer `Terrain` ou `TerrainBuild` ; `Epingler` la met en haut de la liste dans l'assistant (page Données) aussi ; `Supprimer` supprime l'entrée seulement, jamais le fichier. Une source dont le fichier a été déplacé dit `Ouverture impossible :` et ne change rien.

**Renvoyer :** le texte de la ligne de commande pour `Epingler` et `Utiliser`.

### CO-48. L'estimation avant une construction : `TerrainEstimate`

**Faire et attendre :** Avec des sources et une zone choisies (CO-7) lancez `TerrainEstimate`. Elle affiche `Estimate:` avec le nombre de faces attendu, la mémoire et le temps, tout avertissement sur les limites de vos réglages, et une note sur l'écart maximal que peuvent avoir deux façons de couper une cellule de grille en triangles. Elle ne construit rien. Choisissez une zone beaucoup plus grande et relancez : les nombres augmentent et un avertissement apparaît quand une limite serait dépassée. Sans sources ou sans zone elle dit de les choisir d'abord.

**Renvoyer :** l'estimation affichée pour une petite et une grande zone, et le temps et les faces de la vraie construction pour la petite zone.

### CO-49. Affiner une partie du terrain : `TerrainRedetail`

**Faire et attendre :** Avec un terrain construit, dessinez une courbe fermée autour d'une partie et lancez `TerrainRedetail`. Sélectionnez la courbe (ou une surface), entrez une erreur maximale plus fine (par exemple 0,01 m) et un nom. La commande dit que le modèle est reconstruit en TIN adaptatif là où il le faut et `Region '<nom>' stored in the job` ; seule la partie à l'intérieur de la courbe est remplacée et son bord avec le reste du terrain est exact (`TerrainVerify` dit toujours VERIFIED). Les options `Liste`, `Supprimer`, `Effacer` et `ObjetsModifies` listent, retirent et vident les régions ; un nom qui existe déjà est refusé ; des régions qui se chevauchent disent que la plus fine l'emporte. Sélectionner le terrain lui-même dit de sélectionner le contour à la place.

**Renvoyer :** le texte de la ligne de commande, et une capture d'écran des arêtes du maillage à l'intérieur et à l'extérieur de la courbe.

### CO-50. Déblai et remblai : `TerrainCutFill`

**Faire et attendre :** Sélectionnez un terrain et lancez `TerrainCutFill`. Choisissez `Plan` et cliquez un point au niveau du projet : la commande affiche les volumes de `cut` (déblai), `fill` (remblai) et `net` en m3 avec les surfaces en m2, et la surface sans surface de projet. Choisissez `PlanIncline` et cliquez trois points ; trois points alignés disent qu'ils ne définissent pas un plan utilisable. Choisissez `MaillageProjet` et sélectionnez un maillage ou une surface à vous. Vérifiez avec une boîte : un terrain plat à 10 m coupé par un plan à 9 m sur 100 m x 100 m donne un déblai de 10 000 m3 sur 10 000 m2 et aucun remblai. Dans un fichier en pieds ou en millimètres les valeurs affichées sont toujours en m3 et en m2.

**Renvoyer :** la ligne affichée de deux exécutions et le résultat du contrôle du terrain plat.

### CO-51. Légende, barre d'échelle, flèche du nord et cartouche : `TerrainAnnotate`

**Faire et attendre :** Avec un terrain construit, lancez `TerrainAnnotate`. Les options `Legende`, `Echelle`, `FlecheNord` et `Cartouche` sont des interrupteurs (les quatre activés) ; Entrée les ajoute et la ligne de commande dit combien d'objets d'annotation ont été ajoutés sur le calque `Terrain::Annotations`. Relancez avec `Echelle` désactivé : les anciennes annotations sont remplacées, pas doublées. La flèche du nord suit le nord du modèle (CO-14) et la barre d'échelle a la longueur qu'elle annonce (mesurez-la). Annuler retire les annotations en une étape.

**Renvoyer :** une capture d'écran des annotations et la longueur mesurée de la barre d'échelle.

### CO-52. Les notes de version : `TerrainReleaseNotes`

**Faire et attendre :** Lancez `TerrainReleaseNotes`. La ligne de commande affiche le titre, le nom du produit et la version, puis les notes de chaque version, la plus récente d'abord. Démarrez Rhino en français et relancez : les mêmes notes apparaissent en français.

**Renvoyer :** oui/non pour la version affichée et la langue.

### CO-53. Les outils des fabricants : `TerrainKnownAnswer`, `TerrainBenchmark`, `TerrainRebuildCompare`

**Faire et attendre :** Ces trois commandes sont pour les personnes qui construisent le plug-in ; ne les lancez que si on vous le demande, et chacune ne change rien dans votre fichier. `TerrainKnownAnswer` lance les contrôles à réponse connue intégrés et affiche une ligne pour chacun, puis un résumé PASS ou FAIL. `TerrainBenchmark` mesure la vitesse de votre ordinateur pendant quelques secondes (Échap l'arrête) et affiche le temps et les débits ; les estimations de `TerrainEstimate` l'utilisent ensuite. `TerrainRebuildCompare`, avec un terrain construit (CO-7), le reconstruit à partir du travail enregistré et compare les empreintes de géométrie avec les objets du fichier : le rapport dit si elles sont identiques.

**Renvoyer :** le texte affiché par chacune.

### CO-54. Une première visite depuis n'importe quel lieu : Chercher des données pour mon lieu, Données en ligne, le bouton IGN

**Faire et attendre :** Sur un ordinateur qui n'a jamais lancé Terrain Builder (ou après *Remettre les valeurs recommandées* sans rien supprimer d'autre), lancez `Terrain` et répondez à l'offre du tutoriel (une ligne de l'historique de la commande qui se termine par le choix *Passer* / *LancerTutoriel*) par Entrée, qui prend *Passer*. La carte des données de l'écran rapide (et l'étape Données) montre une phrase sur l'ajout de fichiers ou la recherche de données, le bouton *Chercher des données pour mon lieu...*, la case à cocher *Données en ligne (autoriser internet pour chercher et télécharger des fichiers)* avec la phrase sur ce qui est envoyé, et **aucun** bouton IGN. Survolez la case : l'aide dit que seul le rectangle de votre zone est envoyé, jamais vos fichiers. Appuyez sur *Chercher des données pour mon lieu...* : une fenêtre avec la boîte *Où ?* s'ouvre ; tapez `Nairobi, Kenya` (ou une ville de votre choix), appuyez sur *Aller*, puis *Centrer la zone ici*, puis *Afficher les données de ce lieu* : l'historique de la commande liste les données d'altitude, de LiDAR, de bâtiments et d'images pour le lieu et, avec *Données en ligne* désactivé, dit que rien n'est envoyé et où le cocher. Cochez *Données en ligne* (dans l'assistant, ou dans la fenêtre) et essayez *Chercher* sur un fournisseur : il cherche. De retour dans l'assistant la zone est celle que vous avez centrée. Choisissez maintenant une zone en France métropolitaine (par exemple avec les données du tutoriel) : le bouton *Télécharger des dalles de l'IGN France (France seulement)...* apparaît ; avec une zone ailleurs il a disparu. Avec *Données en ligne* désactivé et une zone en France, l'appuyer dit que l'accès en ligne est désactivé, et non l'inverse.

**Renvoyer :** une capture d'écran de la carte des données avant et après avoir tapé un lieu, et le texte de la ligne de commande de la liste.

### CO-55. La liste des réglages, la langue et la forme avec tiret

**Faire et attendre :** Lancez `TerrainSettings` : une fenêtre s'ouvre avec la liste de tous les réglages et une zone de recherche. Tapez `contour`, puis `fuseau`, puis `neige` : les réglages correspondants sont listés sous leurs groupes ; survolez-en un pour voir son aide. Changez *Erreur max* pour une autre valeur, fermez la fenêtre avec *Retour* : la ligne de commande dit que les réglages ont été enregistrés comme valeurs par défaut. Lancez `TerrainSet` et tapez `Surface.MaxError` seul : il demande la valeur ; tapez aussi `Surface.MaxError=0.05`. Relancez `TerrainSettings` et appuyez sur *Préréglages, journal, taille du texte et langue...* : la ligne de commande propose *TousReglages*, *EnregistrerPrereglage*, *ChargerPrereglage*, *Reinitialiser*, *Journal*, *NiveauJournal*, *JournalAnonyme*, *ExporterPrereglage*, *ImporterPrereglage*, *TailleTexte* et *Langue*. Choisissez *Langue*, puis *Francais* : la fenêtre et le message suivants sont en français ; choisissez *Auto* pour suivre de nouveau Rhino. Enfin tapez `-TerrainSettings` (avec le tiret) : les mêmes options apparaissent aussitôt et aucune fenêtre ne s'ouvre.

**Renvoyer :** oui/non pour chacun, et ce qu'a fait `-TerrainSettings`.

### CO-56. Échap à la première offre, la ligne de progression en direct, un fichier à unité personnalisée et l'intervalle de courbes par défaut

**Faire et attendre :** (a) Sur un ordinateur qui n'a jamais lancé `Terrain` (l'offre du tutoriel n'est faite qu'une fois), lancez `Terrain` et appuyez sur Échap à l'offre : la commande se termine et aucun assistant ne s'ouvre ; relancez `Terrain` : l'offre revient. Répondez *Passer* (ou appuyez sur Entrée) une fois : l'assistant s'ouvre et l'offre ne revient pas. L'offre dit que le tutoriel a trois exemples, deux inventés et un réel, et ne dit pas qu'il est dans un seul lieu. (b) Lancez une construction de quelques minutes : la progression (« Lecture des données 12 %, environ 40 s restantes (Échap annule) ») change sur place sur la ligne d'invite de la commande, et l'historique de la commande ne se remplit pas d'une ligne par pour cent. (c) Dans *Propriétés du document > Unités* choisissez *Unités personnalisées* avec 0,3048 mètre par unité et lancez `TerrainBuild` : le modèle est construit à la bonne taille (une zone de 100 m fait environ 328 unités de large) et aucune ligne « mètres supposés » n'apparaît ; avec une unité personnalisée dont Rhino ne peut pas donner l'échelle, la ligne « ...donc des mètres sont supposés » apparaît. (d) Construisez un terrain de 600 m de relief et lancez `TerrainContours` : l'intervalle proposé par défaut est 20 ou 25 ou proche, pas 1 ; une valeur que vous tapez est gardée.

**Renvoyer :** ce qui s'est passé pour chacun de (a) à (d), et le texte de la ligne de commande de (b) et (c).

### CO-57. Annuler une première construction retire l'instantané enregistré du document

**Faire et attendre :** Dans un nouveau fichier Rhino, activez le réglage `Extras.Snapshot.Enabled` (`TerrainSettings`, cherchez « snapshot ») et construisez un petit terrain avec `TerrainBuild` (une première construction : aucune construction précédente du même travail n'est dans le fichier). Lancez `_DocumentProperties`, page « Texte utilisateur du document », et notez les entrées qui commencent par `Terra.Snapshot.` (et `Terra.Texture.` si vous avez construit avec une texture photo). Appuyez alors une fois sur Annuler. Attendu : le terrain a disparu **et** les entrées `Terra.Snapshot.` / `Terra.Texture.` ont disparu du texte du document (elles peuvent faire des mégaoctets) ; Rétablir ramène les deux. Faites de même avec une deuxième construction de la même zone (une reconstruction) : un Annuler revient aux entrées d'instantané de la première construction, un deuxième Annuler à aucune.

**Renvoyer :** la liste des entrées `Terra.` avant le premier Annuler et après.

### CO-58. La boîte du système de coordonnées des réglages est une liste où l'on peut chercher et taper

**Faire et attendre :** Lancez `Terrain` (l'assistant) ou `TerrainSettings` et trouvez *Système de coordonnées que vous imposez au modèle* (`Place.Crs` ; tapez « système de coordonnées » dans la zone de recherche). Attendu : une liste déroulante avec une zone de texte, pas une simple boîte de texte. Tapez `utm zone 19s` : après un moment la liste montre les systèmes dont le nom a ces mots, `EPSG:32719  WGS 84 / UTM zone 19S` parmi eux ; choisissez-en un et le texte montre le nom sous la boîte. Tapez `EPSG:32737` et appuyez sur Tab : accepté, le nom apparaît. Tapez `EPSG:99999` et appliquez : une phrase rouge dit que ce n'est pas un système de coordonnées que Terra connaît, et la valeur n'est pas gardée. Tapez `EPSG:6244` (MAGNA-SIRGAS / Arauca urban grid, Colombie) : il est accepté comme les autres, et le nom sous la boîte le dit ; aucune phrase rouge. Un texte vide est accepté (le système propre des fichiers est utilisé). Dans un Rhino français chaque phrase est en français. La boîte et sa liste restent entièrement visibles à 1366 x 768 et 150 %.

**Renvoyer :** une capture d'écran de la liste ouverte et des deux phrases rouges.

### CO-59. Quatre appels Rhino remplacés (soleil et lumière du ciel, blocs par nom, maillage du sol, carreaux NURBS)

**Faire et attendre :** (a) Lancez `TerrainSun` et appliquez une date et une heure : le soleil bouge et la lumière du ciel du document est activée (dans les réglages Soleil et Lumière du ciel de Rhino la case de la lumière du ciel est cochée) ; relancez-la pour un autre moment : rien ne se plaint. (b) Placez une personne ou un arbre avec `TerrainFigure` ou `TerrainTree` deux fois dans le même fichier : ouvrez le Gestionnaire de blocs de Rhino (`_BlockManager`) : chaque nom de bloc apparaît une fois et le second placement utilise le même bloc, sans message sur un bloc qui existe déjà. (c) Dessinez une surface fermée (une boîte ou une polysurface) comme sol, lancez `TerrainTree` ou `TerrainLawn` dessus : les arbres ou la pelouse apparaissent dessus (le plug-in transforme la surface en maillage pour trouver la hauteur du sol). (d) Construisez un terrain avec le mode de surface *Carreaux NURBS* (page Surface, ou `Surface.Mode=NurbsPatches`) : une surface NURBS apparaît dans le document et `TerrainVerify` dit VERIFIED.

**Renvoyer :** pour chacun de (a) à (d), oui/non et le texte de tout message ; pour (b) une capture d'écran du Gestionnaire de blocs.

## N'importe quel lieu de la Terre : la boîte *Où ?*, `TerrainLocate`, `TerrainProviders` (AP)

Environ 40 minutes.

Avant de commencer : Rhino 8 ouvert, **Panneaux > Terrain Builder** ouvert. Les quatre premières étapes n'ont pas besoin d'internet. Les étapes AP-8 à AP-11 utilisent internet et ne se lancent qu'après avoir coché *Données en ligne*.

### AP-1. La boîte Où ?

**Faire et attendre :** En haut du panneau, au-dessus de *Terrain actuel*, il y a un titre *Où ?*, une boîte de texte, un bouton *Aller*, une ligne d'état, une boîte numérique pour le côté de la zone, une case *Recherche de lieu en ligne*, une case *Données en ligne*, et les boutons *Centrer la zone ici* (grisé) et *Chercher des données...*. Rendez le panneau aussi étroit que possible et faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) : rien n'est coupé, le texte passe à la ligne, le panneau défile. La première fois que le panneau s'ouvre, une astuce unique (*Première visite ? Tapez un lieu...*) est montrée sous le titre ; fermez et rouvrez le panneau : elle a disparu.

**Renvoyer :** une capture d'écran à la taille la plus étroite, et oui/non pour l'astuce.

### AP-2. Un lieu par son nom

**Faire et attendre :** Tapez `Utrecht, Netherlands` et appuyez sur Entrée (ou *Aller*). Attendu : une seule ligne d'état qui nomme le lieu, sa position et le fuseau de carte, comme *Trouvé : Utrecht, Netherlands - 52.09070, 5.12140 - fuseau de carte EPSG:32631 (WGS 84 / UTM zone 31N)*, et dessous une courte ligne, Données listées : LiDAR n - Altitudes n - Bâtiments n - Images n (le nombre de fournisseurs de chaque sorte ; *Chercher des données...* donne leurs noms). *Centrer la zone ici* est maintenant actif. Recommencez avec `Valparaíso, Chile`, `Nairobi, Kenya`, `Kyoto, Japan`, `Bern, Switzerland`, `Austin, TX` : chacun donne son propre pays et sa propre zone (zones UTM 19 sud, 37 sud, 53 nord, 32 nord et 14 nord : EPSG:32719, 32737, 32653, 32632, 32614).

Puis la façon dont une personne tape : `boston, ma`, `Boston MA`, `austin tx`, `new york, ny`, `portland, or` (Oregon, fuseau 10) et `portland, me` (Maine, fuseau 19), `cambridge, ma` et `cambridge, uk` (Angleterre), `toronto, on`, `sydney nsw`, `london, england` : chacun est compris tout de suite, sans souci de casse ni d'espaces, et la ligne d'état nomme l'État ou le pays. Tapez `portland` seul : la zone ne choisit pas ; elle montre *Lequel ?* et une courte liste (les plus peuplés d'abord, huit au plus) avec `Portland, OR, US`, `Portland, ME, US` ; un clic sur une ligne (ou Entrée, ou un double clic) l'utilise. Faites de même avec `springfield`, `paris` et `cambridge`.

Puis les codes postaux : `02139 US`, `us 02139`, `02139, USA` et `Cambridge, MA 02139` donnent tous Cambridge, Massachusetts, États-Unis, et la ligne d'état nomme le lieu, code postal 02139, le pays et le fuseau. `02139` seul donne une liste des pays qui utilisent ce numéro, à choisir. `SW1A 1AA` (Royaume-Uni), `M5V 3L9` (Canada), `1012 AB` (Pays-Bas), `D02 X285` (Irlande) et `100-0001` (Japon) n'ont pas besoin du pays. Un code qu'aucune table ne connaît (`00000`) donne une seule courte ligne.

**Renvoyer :** une capture d'écran de deux d'entre eux, et tout lieu dont la zone ou le pays semble faux.

### AP-3. Les coordonnées dans toutes les écritures

**Faire et attendre :** Essayez, l'une après l'autre : `52.0907, 5.1214` - `33.0472 S 71.6127 W` - `35°0'41.76"N 135°46'5.16"E` - `31U 500000 5770000` - `18S UJ 23387 07396` - `8FVC9G8F+6X` - `https://www.openstreetmap.org/#map=16/-1.2921/36.8219`. Chacune est comprise (la ligne d'état dit comment : degrés décimaux, UTM, MGRS, code plus, lien de carte). Essayez ensuite `hello world` : la ligne d'état est une courte ligne, Je ne connais pas « hello world » hors ligne. (E1041), avec une issue (essayer « Ville, Pays », des coordonnées, ou cocher la recherche de lieu en ligne). Essayez `100 100` : *Non compris.*, « la latitude doit être comprise entre -90 et 90 » (E1040). Essayez `10, 200` : *Non compris.*, « la longitude doit être comprise entre -180 et 180 » (E1040). Rien ne casse. (Un premier nombre supérieur à 90 comme `91, 10` est lu comme longitude 91, latitude 10, ce qui est une position valide : c'est la règle documentée.)

**Renvoyer :** oui/non, et toute écriture qui est refusée.

### AP-4. Français

**Faire et attendre :** Passez la langue en français (`TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, *Langue*, *Francais* ; ou le réglage de langue de Rhino et un redémarrage), ouvrez le panneau : la boîte s'intitule *Où ?*, le bouton *Aller*, les options *Recherche de lieu en ligne* et *Données en ligne*, l'étiquette de la zone *Côté de la zone (m)*. Tapez `Kyoto, Japon` : la réponse est en français (*lieu connu*, *Pays : Japon (JP)*, *Zone de carte automatique*).

**Renvoyer :** une capture d'écran.

### AP-5. Pas de système de coordonnées : s'arrêter, ne pas deviner

**Faire et attendre :** Partez d'un nouveau fichier sans terrain. Dans le panneau tapez `Bern, Switzerland`, appuyez sur *Aller*, puis sur *Centrer la zone ici* avec *Utiliser le fuseau de carte automatique* NON cochée. Attendu : la ligne d'état dit qu'aucun système de coordonnées n'est encore connu (elle nomme les réglages et la zone automatique). Rien n'est dessiné ni enregistré. Cochez maintenant *Utiliser le fuseau de carte automatique (EPSG:32632)* et appuyez de nouveau sur *Centrer la zone ici* : la ligne d'état donne la zone (X, Y, EPSG:32632). Lancez `TerrainSet Place.Crs` : il dit EPSG:32632.

**Renvoyer :** les deux lignes d'état.

### AP-6. La commande `TerrainLocate`

**Faire et attendre :** Tapez `TerrainLocate`. L'invite demande un lieu ou une position ; l'option *RechercheEnLigne* est montrée avec Non. Tapez `San José` (ambigu) : la commande liste les lieux numérotés et demande lequel. Tapez `Nairobi, Kenya`, zone 300 : la commande vous demande de choisir entre *FuseauAutomatique* et *SaisirCode* (aucun système n'est nommé), vous choisissez *FuseauAutomatique* : elle affiche la zone en EPSG:32737, la ligne disant que la zone a été choisie automatiquement, et l'étape suivante. Relancez-la avec `SaisirCode` et `EPSG:21035` : elle utilise ce système. Appuyez sur Entrée à n'importe quelle invite : elle ne commence jamais à construire d'elle-même.

**Renvoyer :** le texte de la ligne de commande.

### AP-7. Liste des fournisseurs hors ligne

**Faire et attendre :** Tapez `TerrainProviders`. Avec *Données en ligne* désactivé elle affiche le plan, puis pour la première sorte (LiDAR) les fournisseurs numérotés avec leur type d'accès, leur licence, leur crédit et soit *Adresse vérifiée ...* soit *Adresse tirée de la documentation du fournisseur*. Utilisez l'option *Type* pour parcourir les quatre sortes et *Fournisseur* pour choisir un numéro. Choisissez *Chercher* sur un fournisseur qui a besoin d'internet : elle dit que les données en ligne sont désactivées et n'envoie rien. Choisissez *OuvrirPage* sur un fournisseur à page web : votre navigateur ouvre sa page.

**Renvoyer :** le texte de la ligne de commande pour Berne et pour Nairobi.

### AP-8. Chercher des données en ligne (Suisse)

**Faire et attendre :** Avec `Bern, Switzerland` comme lieu (zone de 1000 m), lancez `TerrainProviders`, mettez *DonneesEnLigne* à Oui, choisissez Altitudes et le fournisseur P1 (swissALTI3D), choisissez *Chercher*. Attendu en quelques secondes : *swisstopo swissALTI3D ... : N dalle(s), X Mo*, et jusqu'à 12 noms de dalles comme `swissalti3d_2019_2599-1199` avec leurs tailles. Puis LiDAR, fournisseur P1, *Chercher* : des dalles swissSURFACE3D.

**Renvoyer :** les lignes affichées, et combien de temps la recherche a pris.

### AP-9. Télécharger une dalle

**Faire et attendre :** Même lieu, choisissez *Telecharger* : une question donne le nombre de fichiers, leur taille, le fournisseur, et le crédit et la licence ; répondez Oui. Attendu : une ligne de progression par fichier, puis *N fichier(s) dans <dossier>* où le dossier est `<votre dossier de sortie de Terrain Builder>/terrain-data/<lieu>/<fournisseur>` (barres obliques inverses sous Windows). Dans ce dossier chaque fichier a un `.provenance.json` à côté qui montre le fournisseur, le crédit, la licence, l'adresse et un SHA-256. Les fichiers sont déjà dans le travail (ouvrez l'assistant : ils sont listés comme sources). Relancez le même téléchargement : les fichiers sont signalés comme déjà là et rien n'est rechargé.

**Renvoyer :** la liste du dossier et un `.provenance.json`.

### AP-10. Un modèle à partir de données téléchargées avec le crédit d'un autre pays

**Faire et attendre :** Lieu `Nairobi, Kenya`, Altitudes, fournisseur *Copernicus DEM GLO-30* : *Chercher* liste une dalle (calculée hors ligne : cette étape n'a pas besoin d'internet pour cela) et *Telecharger* la récupère (environ 25 Mo). Lancez `Terrain` (l'assistant), choisissez la zone autour du lieu (300 m), construisez avec les réglages par défaut. Attendu : l'audit montre le système de coordonnées de la dalle et aucune formulation France ou IGN, le modèle est construit dans la zone UTM 37S, et le rapport (HTML, écrit en anglais) se termine par *Source credit: Contains modified Copernicus DEM GLO-30 data ...*. Le rapport ne dit rien sur l'IGN, Lambert-93 ou RAF20.

**Renvoyer :** le rapport (HTML) et une capture d'écran de la liste d'audit.

### AP-11. Un lieu sans données nationales

**Faire et attendre :** Choisissez un lieu au milieu du Pacifique (`-40, -140`) et appuyez sur *Aller* : la réponse ne liste que des fournisseurs mondiaux et dit qu'il n'y a pas de pays. Choisissez un lieu près du méridien des 180 degrés, `-16.85, -179.95` avec une zone de 40000 : la ligne d'état ou la commande avertit (W1046) que la zone croise la ligne de changement de date et que la zone de son centre est utilisée. Choisissez `89.95, 10` et `-89.99, 0` : la zone automatique est la grille polaire (EPSG:5041, EPSG:5042). Choisissez `Bergen, Norway` et `Longyearbyen` : les zones sont 32V (EPSG:32632) et 33X (EPSG:32633).

**Renvoyer :** oui/non pour chacun.

### AP-12. Recherche de lieu en ligne

**Faire et attendre :** Cochez *Recherche de lieu en ligne*, tapez `Hönggerberg` (pas dans la liste intégrée), appuyez sur *Aller* : la ligne d'état montre un résultat trouvé en ligne, à Zurich (ou une liste d'alternatives), et le crédit *Recherche de lieu par Nominatim, données (c) contributeurs OpenStreetMap, ODbL 1.0.*. Décochez la case et recommencez : la réponse est la courte ligne Je ne connais pas « Hönggerberg » hors ligne., avec le conseil d'essayer « Ville, Pays », des coordonnées, ou de cocher la recherche de lieu en ligne. La case décochée, le journal réseau de Rhino (ou votre pare-feu) ne montre aucune requête.

**Renvoyer :** oui/non.

### AP-13. Les commandes existent et les boutons du panneau les lancent

**Faire et attendre :** Tapez `Terrain` et Tab : `TerrainLocate`, `TerrainProviders`, `TerrainPanel` et `TerrainReport` sont listées. Dans le panneau, ouvrez *Plus d'outils* : sous *Données* il y a *Télécharger les dalles*, *Localiser* et *Fournisseurs de données*. *Fournisseurs de données* lance `TerrainProviders`. `TerrainPanel` ouvre le panneau et `TerrainReport` ouvre le rapport du terrain actuel (ou dit qu'il n'y en a pas).

**Renvoyer :** oui/non.

### AP-14. La liste d'un lieu place l'État ou le territoire en premier

**Faire et attendre :** Dans la boîte *Où ?* tapez `42.3704 -71.9467` (un lieu de l'État du Massachusetts) et appuyez sur *Aller* ; le texte du plan montre une ligne `Région : Massachusetts (US-MA)` et, pour chaque genre de données, un fournisseur par ligne avec `[Massachusetts, page web]`, `[Massachusetts, automatique]`, `[US, automatique]` ou `[monde, ...]`. Ordre attendu : d'abord les lignes du Massachusetts (la page MassGIS des données de terrain LiDAR, le portail de données MassGIS et, pour les images, l'index des images aériennes MassGIS, qui est automatique), puis les lignes de tout le pays (USGS 3DEP, The National Map, NOAA Digital Coast, NAIP ...), puis les sources mondiales. Sous les quatre genres, un bloc `Autres données pour ce lieu (pages web)` liste les pages sur les inondations (FEMA), les limites (Census), les sols (NRCS) et semblables. Lancez `TerrainProviders` : le même ordre ; avec *Kind* = images et le fournisseur P1, choisissez *OpenPage* : le navigateur ouvre la page MassGIS. Essayez ensuite `58.3019 -134.4197` (Alaska), `21.3069 -157.8583` (Hawaï), `18.4655 -66.1057` (Porto Rico), `13.4757 144.7489` (Guam) et `43.6532 -79.3832` (Toronto, Canada) : chacun reçoit d'abord son État ou son territoire (Alaska : le modèle d'altitude radar de 5 m, qui est automatique), et Toronto ne reçoit **aucune** ligne d'un État des États-Unis. Passez en français : les mêmes listes affichent `[Massachusetts, page web]`, `Autres données pour ce lieu (pages web)`.

**Renvoyer :** le texte de la ligne de commande pour le lieu du Massachusetts et pour Toronto, et toute page d'État qui ne s'ouvre pas.

## Arbres et pelouses : `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit` (FL)

Environ 40 minutes.

Avant de commencer : ouvrez un nouveau fichier, réglez **Propriétés du document > Unités** en mètres (certaines étapes les changent), et construisez un terrain quelconque avec `Terrain` (ou dessinez un plan et utilisez-le comme terrain : les commandes demandent de le sélectionner quand aucun terrain de Terrain Builder n'existe).

### FL-1. Les commandes existent

**Faire et attendre :** Tapez `Terrain` puis Tab : `TerrainTree`, `TerrainLawn` et `TerrainFloraEdit` sont listées. Tapez `TerrainTree` et appuyez sur Entrée. Une fenêtre intitulée *Planter des arbres* s'ouvre.

**Renvoyer :** oui/non.

### FL-2. La fenêtre tient et défile

**Faire et attendre :** Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier ; sinon rétrécissez simplement la fenêtre à la main). Vérifiez : toute la fenêtre est visible, une barre de défilement apparaît quand elle est trop courte, les boutons *Quitter*, *Retour* (grisé ici), *Rétablir les valeurs conseillées* et *Suivant : choisir l'emplacement* restent visibles en bas, la fenêtre peut être redimensionnée et ne devient jamais plus petite que les boutons. Ouvrez *Plus de réglages* : une zone de recherche et les réglages supplémentaires apparaissent. Tapez *tolérance* dans la zone de recherche : seuls les réglages correspondants restent.

**Renvoyer :** une capture d'écran à la plus petite taille.

### FL-3. Recherche d'espèce

**Faire et attendre :** Tapez *oak*, puis *chêne*, puis *quercus*, puis *palm* : la liste se resserre à chaque fois, la première ligne est la meilleure correspondance, et les lignes sous la liste montrent la plage de hauteur, l'origine et une phrase comme *Convient au climat d'ici* ou *Mal adapté à ce climat*. Appuyez sur Quitter : rien n'est créé.

**Renvoyer :** oui/non et toute mauvaise correspondance.

### FL-4. Un arbre, debout sur le sol

**Faire et attendre :** Choisissez *Chêne pédonculé*, hauteur 15, Saison *Été*, détail *Moyen*, nombre 1, appuyez sur *Suivant : choisir l'emplacement*, cliquez un point du terrain, appuyez sur Entrée. Attendu : un chêne apparaît au point cliqué, la base de son tronc touche la surface du terrain (zoomez sur le pied : rien ne flotte, rien ne s'enfonce), il mesure 15 m (utilisez `Distance` du pied du tronc au sommet, ou Propriétés > Détails > boîte englobante), il est sur le calque `Terrain::Trees`, et `Propriétés` de l'arbre montre son nom et, sous *Texte utilisateur des attributs*, les clés `Terra.Flora.Kind` et `Terra.Flora.Data`. Appuyez sur Annuler : l'arbre disparaît.

**Renvoyer :** la hauteur mesurée et une capture d'écran en gros plan du pied.

### FL-5. Beaucoup d'arbres, peu de blocs

**Faire et attendre :** Lancez `TerrainTree`, espèce *Tilleul à petites feuilles*, hauteur 14, Nombre 200, motif *Aléatoire, naturel*, détail *Moyen* ; sélectionnez une courbe fermée qui couvre une partie du terrain ; appuyez sur Entrée à la question des « trous ». Attendu : environ 200 arbres, construits en quelques secondes avec un texte de progression sur la ligne de commande, et un message comme « 200 arbres ont été placés avec N définitions de blocs partagées » avec N inférieur à 100. Ouvrez `_BlockManager` : les blocs s'appellent `Terra.Flora.Tree....`. Enregistrez le fichier : sa taille augmente de quelques mégaoctets au plus. Recommencez avec une courbe de trou (un étang) : aucun arbre n'y est.

**Renvoyer :** le texte de la ligne de commande, N, et la taille du fichier avant et après.

### FL-6. Retour et Quitter

**Faire et attendre :** Lancez `TerrainTree`, appuyez sur *Suivant*, et à l'étape de choix du point choisissez l'option **Retour** : la fenêtre se rouvre avec vos réglages. Appuyez de nouveau sur *Suivant* et choisissez **Quitter** : la commande se termine et rien n'est créé. Appuyez sur Échap à l'étape de choix du point : pareil.

**Renvoyer :** oui/non.

### FL-7. Saisons et hémisphère

**Faire et attendre :** Dans la commande Rhino `EarthAnchorPoint` (une fenêtre avec la latitude, la longitude et l'altitude ; les mêmes données sont aussi sur une page de *Propriétés du document*) réglez la latitude à 52 (nord) et la longitude à 5, puis plantez un *Chêne pédonculé* avec la Saison *Automatique* en juillet et de nouveau avec *Hiver* : l'arbre d'hiver est nu. Réglez maintenant la latitude à -33 (sud) et plantez avec *Automatique* : en juillet l'arbre est nu (c'est l'hiver là-bas), en janvier il est en feuilles (changez la date de l'ordinateur ou utilisez *Tree.Date* dans *Plus de réglages*). Plantez un *Cerisier du Japon* avec la Saison *Printemps* et le détail *Élevé* : floraison rose sur une couronne presque nue. Plantez un *Érable rouge* avec la Saison *Automne* : feuilles rouges.

**Renvoyer :** une capture d'écran de chacun.

### FL-8. Forme et couleur des feuilles

**Faire et attendre :** Passez la vue en **Rendu**. Les feuilles doivent ressembler à des feuilles (pas à des cartes carrées) et les arbres d'automne doivent être colorés.

**Renvoyer :** si vous voyez des cartes carrées opaques : ouvrez le matériau *Terrain Flora - Leaf* (Propriétés > Matériau) et dites-moi ce que montre l'emplacement Transparence (une image nommée `leaf-broad.png`, écrite dans le dossier temporaire : sous Windows `%TEMP%\TerrainFlora`, sur Mac le dossier `TerrainFlora` dans `$TMPDIR`) et si inverser l'image aide. Si un arbre est d'un seul vert en mode Rendu mais coloré en mode Ombré (ou l'inverse), dites-moi lequel. Des captures d'écran des deux modes.

### FL-9. Motifs de plantation

**Faire et attendre :** Rangée : choisissez le motif *Rangée le long d'une courbe*, espacement 10, et sélectionnez une courbe : les arbres sont exactement à 10 m les uns des autres le long de la courbe, le premier au début de la courbe. Grille : motif *Grille (verger)*, espacement 20, espèce *Pommier*, hauteur 6 : une grille régulière à l'intérieur du contour.

**Renvoyer :** oui/non.

### FL-10. Unités

**Faire et attendre :** Changez *Propriétés du document > Unités* en **pieds** (puis en **millimètres**) dans un nouveau fichier avec un terrain, plantez un arbre de 10 m et mesurez-le : il fait 32,8 ft (ou 10 000 mm) de haut. Dans un fichier dont les unités sont *Aucune* la commande refuse avec une phrase claire.

**Renvoyer :** les deux mesures.

### FL-11. Une pelouse

**Faire et attendre :** Lancez `TerrainLawn`, sélectionnez une courbe fermée, puis une courbe fermée à l'intérieur comme trou. Dans la fenêtre appuyez sur *Proposer un mélange pour ce climat*, réglez l'Arrosage sur *Arroseurs*, la force des bandes sur 1 et *Détail de la pelouse* sur *Fin*, et lisez le *Plan annuel de cette pelouse* : douze mois, un volume d'eau, des tontes par an, les graines à acheter. Appuyez sur *Créer la pelouse*. Attendu : un maillage vert suit le terrain (zoomez : il flotte environ 1 cm au-dessus, sans scintillement), le trou est vide, en mode Rendu des bandes claires et sombres sont visibles, il est sur le calque `Terrain::Lawns`. Comparez la surface affichée sur la ligne de commande avec `Area` du maillage de la pelouse (elles doivent concorder). Annuler le retire.

**Renvoyer :** une capture d'écran et les deux surfaces.

### FL-12. Pelouse loin de l'origine

**Faire et attendre :** Déplacez le terrain et une pelouse à des coordonnées autour de 1 000 000 m (ou utilisez un terrain construit à partir de données réelles dans un système projeté) et faites-y une pelouse : les bords sont droits et la surface est lisse (pas de tremblement des sommets : la pelouse est construite avec des sommets en double précision).

**Renvoyer :** oui/non.

### FL-13. Modifier des arbres

**Faire et attendre :** Plantez 30 arbres (FL-5). Sélectionnez-les tous et lancez `TerrainFloraEdit` : la fenêtre montre les réglages du premier arbre. Changez *Saison* en *Hiver* et appuyez sur *Appliquer* : tous les arbres deviennent nus, la ligne de commande dit « 30 arbre(s) mis à jour », et `_BlockManager` montre les nouveaux blocs et aucun ancien inutilisé. Annuler restaure les feuilles. Sélectionnez deux arbres, changez seulement la hauteur de 14 à 15 : ils sont remis à l'échelle (pas de nouveau bloc quand le changement est dans la tolérance de taille) et se tiennent toujours sur le sol. Sélectionnez un arbre et changez l'espèce : il est remplacé par la nouvelle espèce au même endroit. Essayez de sélectionner ensemble un arbre et une pelouse : une phrase explique qu'on ne peut pas les modifier ensemble.

**Renvoyer :** le texte de la ligne de commande.

### FL-14. Modifier une pelouse

**Faire et attendre :** Sélectionnez la pelouse et lancez `TerrainFloraEdit` : changez le mélange de gazon (les couleurs changent), la hauteur de coupe (seul le plan change ; rien de visible), l'angle des bandes (les bandes tournent), et le détail en *Grossier* (moins de triangles ; vérifiez avec `_What`).

**Renvoyer :** oui/non pour chacun.

### FL-15. Enregistrer, fermer, rouvrir

**Faire et attendre :** Enregistrez le fichier avec des arbres et une pelouse, fermez Rhino, rouvrez : les arbres sont toujours des instances de blocs, `TerrainFloraEdit` fonctionne toujours sur eux (les enregistrements sont dans le texte utilisateur de l'objet), et une pelouse peut toujours être modifiée.

**Renvoyer :** oui/non.

### FL-16. Annuler un long travail

**Faire et attendre :** Plantez 1000 arbres au détail *Élevé* et appuyez sur Échap pendant que le texte de progression défile : la commande s'arrête en une seconde ou deux, rien n'est ajouté au fichier, Rhino reste réactif.

**Renvoyer :** oui/non et combien de temps l'arrêt a pris.

### FL-17. Français

**Faire et attendre :** Démarrez Rhino en français (ou `_Language`) : les trois fenêtres, les invites et les options de la ligne de commande (*Retour*, *Quitter*) et les messages sont en français ; les noms d'options tapés sur la ligne de commande fonctionnent toujours en anglais.

**Renvoyer :** une capture d'écran de la fenêtre française.

### FL-18. Utilisation par script

**Faire et attendre :** Dans un script Rhino (`RunScript "-_TerrainTree"` ou un `rs.Command` Python) la fenêtre n'apparaît pas ; les réglages enregistrés sont utilisés et la commande demande les points sur la ligne de commande.

**Renvoyer :** oui/non.

### FL-19. Vitesse

**Faire et attendre :** Sur votre machine, plantez 1000 arbres au détail *Moyen* d'un coup et indiquez combien de temps cela a pris et combien de mémoire Rhino utilise avant et après. L'attendu est moins de 30 secondes et moins de 300 Mo de plus.

**Renvoyer :** les deux nombres.

## Matériaux et ciel : `TerrainMaterial`, `TerrainSky` (MA)

Environ 40 minutes.

Utilisez Rhino 8 avec un document neuf en mètres sauf si l'étape dit autre chose.

Tout ce qui suit a été compilé avec RhinoCommon 8.0.23304.9001 et ses décisions sont couvertes par des tests sans Rhino, mais le code tourné vers Rhino n'a jamais été exécuté. Chaque étape dit quoi cliquer, ce que vous devez voir, et ce qu'il faut renvoyer si cela diffère.

### MA-1. Le groupe du panneau

**Faire et attendre :** Lancez `TerrainPanel`. Dans le panneau ouvrez la section « Plus d'outils » (la petite flèche). Vous devez voir un titre **Matériaux et ciel** avec deux boutons, **Matériaux...** et **Ciel...**. Cliquez sur Matériaux... : la ligne de commande demande « Sélectionnez les surfaces à recouvrir d'un matériau ». Appuyez sur Échap.

**Renvoyer :** oui ou non, et le texte des boutons s'il est différent.

### MA-2. Un clic sur un mur

**Faire et attendre :** Lancez `Rectangle`, dessinez 10 sur 3 m au sol, puis `ExtrudeCrv` de 3 m vers le haut avec l'option solide désactivée (ou dessinez une surface verticale avec `PlanarSrf` sur un rectangle dans la vue de face). Sélectionnez la surface verticale, lancez `TerrainMaterial`. La ligne de commande montre l'invite avec des options (Material, Window, Ask, Undo, Sky, Scale ...). Avec une surface déjà sélectionnée la commande doit s'appliquer aussitôt (**Brique rouge**). Passez la vue en **Rendu**. Vous devez voir des assises de briques qui courent le long du mur, de niveau, ni inclinées ni inversées, et les briques doivent paraître longues d'environ 21 cm (comparez avec une ligne de 21,5 cm dessinée à côté du mur).

**Renvoyer :** une capture d'écran.

### MA-3. Taille réelle dans d'autres unités

**Faire et attendre :** Faites un nouveau document en **millimètres**, dessinez un mur de 10 000 sur 3 000, appliquez la même brique. Recommencez en **pieds** (mur de 32,8 sur 9,84). Les briques doivent avoir la même taille réelle dans les trois documents (une brique d'environ 21,5 cm, 7,5 cm par assise joint compris).

**Renvoyer :** même taille oui ou non.

### MA-4. Aucune unité réglée

**Faire et attendre :** Dans un document dont les unités sont « Aucune », appliquez un matériau. Un avertissement « Le modèle n'a pas d'unité de longueur utilisable, donc des mètres ont été supposés » doit apparaître.

**Renvoyer :** le texte exact.

### MA-5. Pente du toit

**Faire et attendre :** Dessinez un rectangle incliné (30 degrés) et appliquez des **Tuiles en terre cuite** (tapez `tile` dans l'option Material, ou utilisez la fenêtre). Les rangées doivent courir le long de l'égout (le bord horizontal) et les assises doivent monter la pente ; les bords des tuiles ne doivent pas courir en diagonale.

**Renvoyer :** une capture d'écran de dessus et de côté.

### MA-6. Un bâtiment entier

**Faire et attendre :** Dessinez une `Box` de 8 sur 5 sur 6 m tournée de 30 degrés autour de Z (utilisez `Rotate`). Sélectionnez-la, lancez `TerrainMaterial`, activez l'interrupteur **Auto** (pour que les murs et le dessus puissent différer) ou appliquez simplement Brique rouge. Le motif doit suivre les murs tournés (assises de niveau, joints verticaux sur les quatre murs) sans étirement visible aux coins.

**Renvoyer :** une capture d'écran.

### MA-7. Pas de raccords

**Faire et attendre :** Sur un grand mur (30 m) regardez-le en mode Rendu de face. Vous ne devez pas voir de lignes régulières tous les 1,8 m (la répétition de la tuile) autres que les joints de briques.

**Renvoyer :** raccords visibles oui ou non.

### MA-8. Les textures sont incorporées au fichier

**Faire et attendre :** Enregistrez le document, copiez-le sur un autre ordinateur (ou, sur n'importe quel ordinateur, envoyez-le à un ami et ouvrez-le là), ouvrez-le et passez en Rendu. La couleur de la brique, le relief et la brillance doivent y être encore. Dans le panneau des matériaux, le matériau nommé `Terra brick-red ...` doit montrer des textures dans Couleur de base, Rugosité et Relief.

**Renvoyer :** toujours texturé oui ou non.

### MA-9. Aspect en Lancer de rayons

**Faire et attendre :** Passez en Lancer de rayons pendant 30 secondes sur le mur. Les joints doivent paraître en creux (relief), la brique légèrement rugueuse. Appliquez **Eau calme** sur un plan : elle doit paraître lisse et transparente, avec de douces ondulations. Appliquez **Verre clair** sur un plan vertical devant la brique : vous devez voir la brique à travers.

**Renvoyer :** des captures d'écran ou un mot sur chacun.

### MA-10. Annuler

**Faire et attendre :** Après MA-2 appuyez sur Ctrl+Z : le mur revient à son ancien matériau. Appliquez de nouveau, puis lancez `TerrainMaterial` et choisissez l'option **Annuler** avec le mur sélectionné : le matériau précédent revient. Enregistrez, fermez, rouvrez, sélectionnez le mur et lancez `TerrainMaterial` > Undo de nouveau après avoir appliqué un nouveau matériau : il doit toujours restaurer celui d'avant.

**Renvoyer :** les trois ont fonctionné oui ou non, et ce qui a échoué.

### MA-11. Choisir une face

**Faire et attendre :** Sélectionnez une face d'une boîte avec Ctrl+Maj+clic, lancez `TerrainMaterial`. Avec le réglage **Split** activé, seule cette face doit devenir brique et la boîte devient deux objets (vérifiez avec `SelAll`) ; avec Split désactivé toute la boîte devient brique et un avertissement apparaît.

**Renvoyer :** ce qui s'est passé dans chaque cas.

### MA-12. Dites-le avec des mots

**Faire et attendre :** Lancez `TerrainMaterial` avec un mur sélectionné, choisissez **Demander** et tapez, l'un après l'autre : `make the selected wall red brick, twice as big`, `20 percent smaller`, `rotate 45 degrees`, `make it shinier`, `make the wall green`, `don't make it brick`, `pierre`, `undo`. Les cinq premiers doivent changer le mur comme dit, le sixième et le septième doivent seulement poser une question et ne rien changer, le dernier doit annuler. Puis avec Rhino en français : `mets le mur en brique rouge`, `toit en ardoise`, `annule`.

**Renvoyer :** tout ce qui a fait la mauvaise chose.

### MA-13. La fenêtre

**Faire et attendre :** Lancez `TerrainMaterial` sans rien sélectionner et appuyez sur Entrée. La fenêtre doit s'ouvrir à une taille qui tient sur votre écran, avec une zone de recherche, une liste de catégories, la liste des matériaux, un aperçu éclairé de deux fois deux carreaux, et des curseurs. Tapez `brique` dans la recherche : les briques viennent en premier. Tirez la fenêtre plus petite que 700 sur 450 : des barres de défilement apparaissent et rien n'est coupé sans moyen de l'atteindre. Cliquez sur Appliquer (elle vous demande de choisir des surfaces), puis sur *Retour* (elle revient à la ligne de commande où l'on choisit les surfaces) et rouvrez la fenêtre et appuyez sur *Quitter*.

**Renvoyer :** une capture d'écran de la fenêtre.

### MA-14. Français

**Faire et attendre :** Passez la langue de Rhino en français et redémarrez. Le groupe du panneau, les invites des commandes, les noms d'options, la fenêtre et les messages doivent être en français sans aucun anglais restant.

**Renvoyer :** tout texte anglais que vous voyez encore.

### MA-15. Le ciel et sa direction

**Faire et attendre :** Lancez `TerrainSky`, choisissez **Heure dorée** (le soleil est bas à l'ouest, direction 262 degrés) et appuyez sur **Définir comme environnement**. Dans une vue en Rendu le ciel doit apparaître en arrière-plan. Regardez le modèle de dessus avec la boussole en vue (la direction du nord est celle réglée dans `EarthAnchorPoint`) : le soleil doit être là où est l'ouest. Vérifiez aussi que **Plein midi dégagé** met un soleil brillant haut dans le sud.

**Renvoyer :** si c'est ailleurs, renvoyez la direction de la boussole où vous avez vu le soleil (par exemple « nord-est ») : le plug-in n'a alors qu'un nombre à corriger pour la direction de l'image du ciel.

### MA-16. Éclairage du ciel

**Faire et attendre :** Avec une boîte sur un plan en mode Rendu, réglez **Plein midi dégagé** avec « Utiliser aussi le ciel pour l'éclairage » activé : une ombre nette tombe à l'opposé du soleil. Réglez **Couvert** : l'ombre disparaît presque. Réglez **Nuit de pleine lune** : la scène est sombre mais pas noire.

**Renvoyer :** une capture d'écran de chacun.

### MA-17. Avertissement de taille du document

**Faire et attendre :** Appliquez 12 matériaux différents à la qualité de texture 2048 à 12 objets. Un avertissement sur la croissance du document doit apparaître (plus de 20 Mo).

**Renvoyer :** le message et la taille du fichier après l'enregistrement.

### MA-18. Vitesse

**Faire et attendre :** Appliquez Brique rouge à 1024 à une sélection de 200 boîtes : cela doit prendre bien moins d'une minute et Rhino doit rester réactif (Échap annule). Appliquez Gazon à un maillage de 1 000 000 faces (un terrain de Terrain Builder).

**Renvoyer :** les deux temps.

### MA-19. Les objets de Terrain Builder restent vérifiés

**Faire et attendre :** Sur un terrain construit par Terrain Builder lancez `TerrainVerify`, appliquez Gazon avec `TerrainMaterial`, relancez `TerrainVerify` : il doit toujours dire VERIFIED (un matériau ne change pas la géométrie).

**Renvoyer :** les deux résultats.

### MA-20. Réglages

**Faire et attendre :** Ouvrez `TerrainSettings` ou l'assistant, étape Style, **Matériaux et ciel** : les réglages du groupe. Tapez `brick` dans la recherche des réglages : le réglage du matériau est trouvé. Réglez `Materials.PatternScale` à 2 avec `TerrainSet` (tapez `Materials.PatternScale=2`) et lancez `TerrainMaterial` : les briques sont deux fois plus grandes.

**Renvoyer :** trouvé oui ou non, et le résultat de la taille.

## Soleil et ombres : `TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries` (SU)

Environ 45 minutes.

Utilisez un fichier vide en mètres sauf si une étape dit autre chose. Pour les étapes avec un modèle, dessinez une boîte de 20 m x 20 m x 20 m avec les coins (0,0,0) et (20,20,20) et une seconde boîte de 10 m x 10 m x 8 m avec les coins (40,0,0) et (50,10,8).

### SU-1. La fenêtre s'ouvre et tient

**Faire et attendre :** Tapez `TerrainSun`. Une fenêtre intitulée *Soleil et ombres* montre « Étape 1 sur 3 : Lieu et heure » avec les boutons Retour (grisé), Suivant et Quitter. Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) et relancez-la : la fenêtre entière doit être à l'écran, le contenu doit défiler avec une barre de défilement au lieu d'être coupé, et Suivant et Quitter doivent rester accessibles. Appuyez sur Quitter : rien ne change dans le fichier.

**Renvoyer :** une capture d'écran si un bouton est hors de l'écran.

### SU-2. Lieu pris du point d'ancrage terrestre

**Faire et attendre :** Tapez `EarthAnchorPoint`, choisissez *Définir* et entrez latitude 46,95 N, longitude 7,45 E (Berne). Lancez `TerrainSun`. Le lieu doit être *Automatique*, la liste des fuseaux horaires doit montrer *Automatique (lieu le plus proche)*, et la ligne sous les commandes doit dire « Soleil le <date> <heure> à Europe/Zurich (UTC+01:00 ou +02:00) ». Choisissez la date 2026-06-21, appuyez sur *Midi solaire* : la ligne doit dire un azimut proche de 180 deg (sud) et environ 66,5 deg au-dessus de l'horizon ; lever du soleil environ 05:3x, coucher environ 21:2x, durée du jour 15 h 53 min.

**Renvoyer :** la ligne si elle diffère de plus de 2 minutes ou 0,3 deg.

### SU-3. Placer le soleil

**Faire et attendre :** Choisissez *Montrer le soleil à cette heure et y déplacer le soleil de Rhino* et appuyez sur *Placer le soleil*. La ligne de commande affiche la position, les heures du crépuscule et de l'heure dorée et « Le soleil de Rhino est maintenant à ce moment ». Tapez `Sun` (ou ouvrez le panneau Soleil) et vérifiez : activé, contrôle manuel activé, latitude 46,95, longitude 7,45, fuseau +1, heure d'été activée de 60 minutes pour juin, la date et l'heure que vous avez choisies, l'angle du nord égal à 90 (Rhino le compte à partir de l'axe X ; 90 veut dire que +Y est le nord). Passez une vue en *Rendu* avec les ombres activées : les deux boîtes doivent montrer une lumière venant du sud et une ombre vers le nord.

**Renvoyer :** une capture d'écran du panneau Soleil.

### SU-4. Restaurer

**Faire et attendre :** Lancez `TerrainSun`, choisissez *Remettre le soleil de Rhino comme avant*, appuyez sur le bouton de lancement. Le panneau Soleil doit montrer les valeurs qu'il avait avant SU-3 (la première fois que le plug-in a déplacé le soleil). Relancez `TerrainSun` : le choix de restauration ne doit plus être proposé tant que le soleil n'est pas déplacé de nouveau.

**Renvoyer :** la ligne que montre le panneau Soleil avant et après, si elles diffèrent de ce que vous avez réglé en SU-3.

### SU-5. Un lieu dans l'hémisphère sud

**Faire et attendre :** Lancez `TerrainSun`, choisissez *Manuel*, latitude -33,05, longitude -71,60, laissez le fuseau automatique (il doit montrer America/Santiago), date 2026-12-21, appuyez sur *Midi solaire*. Le soleil doit être au nord (azimut proche de 0 ou 360) à environ 80 deg de hauteur ; le jour dure environ 14 h 20 min. Changez la date en 2026-06-21 : le soleil à midi est au nord à environ 33 deg de hauteur et le jour dure environ 9 h 58 min.

**Renvoyer :** les deux lignes de résultat (hauteur du soleil, lever, coucher, durée du jour) si la durée du jour diffère de plus de 2 minutes ou la hauteur du soleil de plus de 0,3 degré.

### SU-6. Une heure qui n'existe pas

**Faire et attendre :** Fuseau Europe/Zurich (lieu Berne), date 2026-03-29, déplacez le curseur sur 02:30. Lancez *Placer le soleil* : la ligne de commande doit dire que l'heure de l'horloge n'existe pas et utiliser l'heure après le saut (03:30 heure d'été).

**Renvoyer :** le texte de la ligne de commande.

### SU-7. Diagramme de la course du soleil

**Faire et attendre :** Avec les boîtes et Berne, lancez `TerrainSun`, choisissez *Tracer le diagramme de la course du soleil sur l'année*, style *À plat au sol*, projection *Stéréographique*, lignes d'heures activées. Un cercle avec les étiquettes N/E/S/O (N vers +Y), douze courbes de jours colorées avec les solstices épaisses, des lignes d'heures grises étiquetées 05h à 21h et un texte pour chaque solstice doivent apparaître sur les calques `Terrain::Sun::Path`. La ligne de commande donne le chemin d'un fichier SVG : ouvrez-le dans un navigateur, il doit montrer le même diagramme. Relancez avec *Dôme autour du modèle* : les courbes doivent être sur une demi-sphère au-dessus du sol. Lancez `Undo` une fois : le diagramme disparaît en une étape.

**Renvoyer :** une capture d'écran du diagramme à plat et du dôme, et le fichier SVG s'il semble différent du dessin.

### SU-8. Angle du nord

**Faire et attendre :** Lancez `EarthAnchorPoint`, réglez la direction du nord à 30 deg (la boussole de la fenêtre tourne). Relancez le diagramme : l'étiquette N doit tourner de 30 deg dans le sens inverse des aiguilles d'une montre à partir de +Y (vers -X) ; les ombres de SU-9 doivent tourner avec elle.

**Renvoyer :** ce que vous voyez si l'étiquette tourne dans l'autre sens.

### SU-9. Ombres

**Faire et attendre :** Date 2026-06-21, heure 16:00, action *Montrer les ombres à cette heure (contours au sol)*. Des contours apparaissent sur `Terrain::Sun::Shadow` au sol (z = 0 ici : le point le plus bas) plus une tache bleu foncé ; la ligne de commande dit quelle part du sol est à l'ombre. Mesurez avec `Distance` la longueur de l'ombre de la grande boîte : elle doit égaler 20 / tan(hauteur du soleil) à quelques pour cent près (la ligne de commande a affiché la hauteur du soleil). Sélectionnez d'abord la petite boîte et relancez l'action : une copie d'elle, un cheveu au-dessus de l'original, sur le calque `Terrain::Sun::Shadow view`, doit montrer sa face ouest à l'ombre de la grande boîte l'après-midi, son dessus éclairé et ses faces nord bleu-gris foncé, et la ligne de commande dit combien d'objets ont été colorés. Choisissez une heure avant le lever du soleil (04:00) : « pas de lumière directe ni d'ombre », rien n'est ajouté.

**Renvoyer :** la longueur que vous avez mesurée, la hauteur du soleil affichée par la ligne de commande et le pourcentage à l'ombre ; une capture d'écran de la copie colorée de la petite boîte.

### SU-10. Ombres sur un terrain

**Faire et attendre :** Construisez un terrain avec Terrain Builder (le tutoriel `TerrainTutorial` suffit), dessinez une boîte de 20 m posée dessus, lancez l'action des ombres : les contours doivent suivre la surface du terrain (ils sont posés dessus, pas sur un plan plat) et rien ne doit être caché dessous.

**Renvoyer :** une capture d'écran des contours sur le terrain.

### SU-11. Heures de soleil

**Faire et attendre :** Sélectionnez la boîte de 20 m, action *Mesurer les heures de soleil direct sur les faces, sur un jour ou une période*, surfaces *Façades*, premier et dernier jour 2026-03-21 (équinoxe), pas de 10 minutes. La ligne de commande affiche combien de points elle mesure ; un pourcentage de progression s'affiche ; appuyez une fois sur Échap : « Annulé ; le document n'a pas été modifié ». Relancez-la jusqu'au bout : les quatre murs de la boîte reçoivent des couleurs (le mur sud le plus d'heures, environ 12 h, le mur nord environ 0 h à 47 N en mars, les murs est et ouest environ 6 h chacun), une légende de six classes apparaît sur le côté, la part de la surface par classe est affichée, et un CSV avec les heures est écrit dans le dossier `TerrainBuilder-sun` à côté du fichier. Avec la seconde boîte à 20 m à l'est de la grande, le mur ouest de la petite boîte a moins d'heures que son mur est le matin.

**Renvoyer :** les nombres si le mur sud diffère de 12 h de plus de 0,5 h.

### SU-12. Gros modèle

**Faire et attendre :** Ouvrez un fichier avec une grande ville ou un grand terrain (plus de 200 000 faces), sélectionnez quelques bâtiments et lancez l'action des heures de soleil pour une année entière avec un pas de 5 minutes. Un message doit dire que le pas a été rendu plus grossier (W1107) et l'exécution doit se terminer en quelques minutes pendant que Rhino reste réactif (la ligne de commande se redessine et Échap annule).

**Renvoyer :** le temps pris et le nombre de faces.

### SU-13. Série d'images

**Faire et attendre :** Réglez la vue que vous voulez rendre, choisissez *Faire une série d'images en lumière naturelle (Image n sur m)*, sorte *L'histoire d'une journée*, 1600 x 900. Pour chaque image la ligne de commande montre « Image n sur 9 - <moment> - <date heure> », la fenêtre de rendu de Rhino s'ouvre, est enregistrée et se ferme. Le dossier `TerrainBuilder-sun/series_...` doit contenir `picture-01-of-09_...png` à `picture-09-of-09_...png`, `series.json`, `series.csv` et `contact-sheet.html` (double-cliquez : neuf images avec légendes, le point de la couleur du soleil et la température). Les images doivent différer : lumière basse et chaude au lever et au coucher, bleue aux heures bleues, blanche et haute à midi. Appuyez sur Échap pendant la série : elle s'arrête après l'image en cours et écrit quand même le manifeste. Après la série le soleil de Rhino est revenu à ce qu'il était avant (le comportement de SU-4).

**Renvoyer :** lequel des deux s'est produit : la fenêtre de rendu a été enregistrée, ou la vue a été capturée à la place.

### SU-14. Sortes de séries

**Faire et attendre :** Recommencez avec *Quatre saisons (solstices et équinoxes)* à Berne (équinoxe de printemps, solstice d'été, équinoxe d'automne, solstice d'hiver) et à Valparaíso (équinoxe d'automne, solstice d'hiver, équinoxe de printemps, solstice d'été), et avec *Pas égaux du lever au coucher* (8), *Toutes les n minutes* (90) et *À des heures choisies* (09:00,12:00,18:30). À Tromsø (69,65 N, 18,96 E) le 2026-06-21 l'histoire de la journée doit dire « Jour polaire » et utiliser la hauteur du soleil ; le 2026-12-21 elle doit faire une image au crépuscule de midi.

**Renvoyer :** le texte de la ligne de commande de chaque sorte, et l'histoire de la journée de Tromsø pour les deux dates.

### SU-15. Français

**Faire et attendre :** Passez la langue en français (`TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, *Langue*, *Francais* ; ou le réglage de langue de Rhino, Windows *Outils > Options > Apparence > Langue*, Mac l'entrée *Langue* de *Rhino > Réglages*, puis redémarrez Rhino). Lancez `TerrainSun` : chaque étiquette, bouton, aide, message et le texte du SVG/CSV/manifeste doit être en français (« Étape 1 sur 3 : Lieu et heure », « Retour/Suivant/Quitter », « Image 3 sur 9 »).

**Renvoyer :** tout texte anglais que vous voyez.

### SU-16. Autres sortes d'objets et unités

**Faire et attendre :** Faites de la grande boîte une instance de bloc, puis une extrusion, une polysurface et une boîte SubD : chacune doit projeter la même ombre. Réglez les unités en pieds (`Unites`) et refaites SU-9 : le pourcentage à l'ombre est le même et la surface en m2 est correcte. Réglez le modèle en millimètres et recommencez.

**Renvoyer :** oui/non pour chaque sorte d'objet et d'unité, et le pourcentage à l'ombre à chaque fois.

### SU-17. Réglages

**Faire et attendre :** Tapez `TerrainSettings`, cherchez *fuseau horaire*, *time zone*, *latitude*, *ombre* dans sa zone de recherche : les réglages `Sun.…` doivent être listés (survolez-en un pour voir son aide) sous le titre de groupe *Soleil et ombres* ; changer `Sun.StepMinutes` change le pas de la prochaine étude ; `TerrainSet Sun.Supersample=4` est accepté et `Sun.Supersample=9` est refusé avec un message de plage.

**Renvoyer :** oui/non pour chacun des quatre contrôles de réglages, et le texte d'erreur de `Sun.Supersample=9`.

### SU-18. Utilisation par script

**Faire et attendre :** `-_TerrainSun Action Hours Date 2026-03-21 FirstDate 2026-03-21 LastDate 2026-03-21 Enter` avec une boîte sélectionnée s'exécute sans fenêtre (le menu d'options montre les réglages ; appuyez sur Entrée pour accepter).

**Renvoyer :** le texte de la ligne de commande de l'exécution.

### SU-19. Les images de série sont de vrais rendus

**Faire et attendre :** Lancez `TerrainSunSeries` avec l'histoire de la journée par défaut et une taille d'image de 640 x 360 : chaque image est un vrai rendu (la fenêtre de rendu s'ouvre et se ferme), les fichiers `001..` apparaissent dans le dossier nommé sur la ligne de commande, et la série se termine par la ligne « N images sur M enregistrées dans <dossier> » **après** que le dernier fichier existe. Ouvrez alors **Propriétés du document > Rendu** avant et après : la taille de rendu est celle que vous aviez. Relancez la série depuis `TerrainSun` (la fenêtre, action *Série*) : elle utilise la vue active et le dit (*Rhino ne fait des rendus que depuis la commande TerrainSunSeries*, puis le reste de la phrase).

**Renvoyer :** oui/non pour chacun, la liste du dossier et le texte de la ligne de commande.

### SU-20. Ombres et images d'un modèle avec beaucoup de solides

**Faire et attendre :** Dans un fichier avec quelques centaines de solides NURBS lancez `TerrainSunStudy` (*Ombres*) et `TerrainRenderImage` : Rhino montre un texte de progression (*Préparation de la géométrie du modèle ...*) pendant qu'il travaille, Échap l'annule, et le résultat est le même qu'avant.

**Renvoyer :** combien de temps la préparation a pris et si Échap a fonctionné.

## La ville : `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport`, `TerrainCityReport` (CY)

Environ 50 minutes.

Avant de commencer : ouvrez un nouveau fichier et réglez **Propriétés du document > Unités** en mètres. Ayez un fichier LAS ou LAZ d'un lieu quelconque couvert par du LiDAR (quelques centaines de mètres de large suffisent ; classé ou non). Le plug-in ne livre aucun échantillon LAS ou LAZ pour cette section : vous fournissez le fichier. Si vous n'en avez pas, prenez une petite dalle publique de votre propre lieu avec `TerrainProviders` (*Chercher des données*), ou demandez-en une à la personne qui vous a envoyé ce fichier. Un fichier en pieds et sans classe de bâtiment est un bon test des unités et de l'auto-classement ; si le vôtre est en mètres, sautez les contrôles en pieds.

### CY-1. Les commandes existent

**Faire et attendre :** Tapez `Terrain` puis Tab : `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport` et `TerrainCityReport` sont listées. Pour les étapes qui suivent, les fichiers de points sont dans `terra-samples/city-lidar/` (des villes inventées en EPSG:28992, 32719, 32737, 6674 et 2277 ; écrivez-les avec `terra sample terra-samples`), ou utilisez un LiDAR de votre propre lieu. Tapez `TerrainCity` et appuyez sur Entrée. Une fenêtre intitulée *Terrain Builder : ville* s'ouvre sur la page *1 Données*.

**Renvoyer :** oui/non.

### CY-2. La fenêtre tient et défile

**Faire et attendre :** Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier ; sinon tirez le bord de la fenêtre pour la rendre aussi petite que possible : 760 x 520 pixels au minimum, ou 90 % d'un petit écran). Vérifiez : chaque bouton (*Retour*, *Suivant*, *Quitter*) reste visible, et une barre de défilement apparaît sur une page plus haute que la fenêtre.

**Renvoyer :** la taille d'écran et l'échelle utilisées, et oui/non.

### CY-3. Ajouter des données et le système de coordonnées

**Faire et attendre :** Appuyez sur *Ajouter des fichiers...* et choisissez le fichier. Si le fichier nomme son système de coordonnées la page dit « Les fichiers nomment ... » ; sinon elle montre une boîte qui en demande un : tapez le code du système de coordonnées que le fournisseur de votre propre fichier indique (par exemple `EPSG:32631` pour UTM zone 31 nord, ou le code de la grille nationale ou de la zone de plan d'État de votre lieu) ; rien n'est supposé, et *Suivant* reste désactivé tant qu'il n'y en a pas.

**Renvoyer :** ce que la page a dit du système de coordonnées.

### CY-4. Retour, Suivant et Quitter

**Faire et attendre :** Appuyez sur *Suivant* (la page 2 s'ouvre), *Retour* (la page 1 revient avec votre fichier toujours listé), *Suivant* deux fois (la page 3 s'ouvre, le bouton se lit maintenant *Construire la ville*). Appuyez sur *Quitter* : puisque vous avez changé quelque chose la fenêtre demande *Quitter sans construire ?* ; appuyez sur *Rester*, puis *Quitter* et *Partir* : la commande se termine et rien n'est ajouté au modèle.

**Renvoyer :** oui/non.

### CY-5. Choisir ce qu'il faut construire

**Faire et attendre :** Sur la page 2 essayez chaque liste déroulante : le niveau de détail, les classes de points, la base. Cochez et décochez les cinq interrupteurs. Ouvrez *Tous les réglages (recherche)* et tapez *toit*, puis *clôture* (ou *fence*) : la liste se resserre aux réglages correspondants et chacun a une aide.

**Renvoyer :** oui/non.

### CY-6. Les conseils

**Faire et attendre :** Sur la page 3 la page liste en mots simples ce qui va se passer : les unités converties (si votre fichier est en pieds, « converti en mètres »), si les classes sont utilisées ou calculées, la mémoire et le temps, et si la zone sera découpée en dalles.

**Renvoyer :** les lignes que vous voyez.

### CY-7. Construire

**Faire et attendre :** Appuyez sur *Construire la ville*. Une ligne de progression montre chaque étape (« Tri du sol, des bâtiments et des plantes », « Ajustement des toits » ...) ; Rhino reste réactif. Quand elle se termine le modèle contient un maillage par bâtiment sur des calques sous *Terrain Builder::City* (*Buildings*, *Sheds*, *Towers*, *Walls*, *Fences*, *Bridges* dans un Rhino anglais ; *Bâtiments*, *Annexes* ... dans un Rhino français), toits et murs de couleurs différentes, et la ligne de commande affiche le rapport. Le calque du haut s'écrit *Terrain Builder* (avec les deux *r*), comme le calque des figures. Pour vérifier qu'un fichier écrit avec l'ancien nom mal orthographié est réparé : dans le panneau *Calques*, renommez le calque du haut *Terrain Builder* en *Terra Builder* (un *r* de moins), gardez ses calques *City*, et appuyez de nouveau sur *Construire la ville* : les bâtiments sont de nouveau sur *Terrain Builder::City*, aucun calque nommé *Terra Builder* ne reste, et *TerrainDo* avec « masque les bâtiments » les masque dans les deux cas.

**Renvoyer :** le texte du rapport et une capture d'écran, et pour le contrôle du renommage les noms des calques après la deuxième construction.

### CY-8. Les bâtiments sont-ils là où sont les données ?

**Faire et attendre :** Construisez d'abord un terrain sur la même zone avec `Terrain` (mêmes données ou un MNT de la zone) et relancez `TerrainCity`, en choisissant le même système de coordonnées : les bâtiments se tiennent sur le terrain, le bas des murs touchant le sol. Dans un document sans terrain ils commencent près de l'origine du document.

**Renvoyer :** oui/non pour les deux cas.

### CY-9. Annuler

**Faire et attendre :** Appuyez une fois sur Annuler après une construction : chaque objet de la ville disparaît (et la ville enregistrée avec) ; Rétablir les ramène.

**Renvoyer :** oui/non.

### CY-10. Échap

**Faire et attendre :** Lancez une construction sur un gros fichier et appuyez sur Échap pendant que le texte de progression défile : elle s'arrête en quelques secondes, rien n'est ajouté, Rhino reste réactif.

**Renvoyer :** oui/non et combien de temps cela a pris.

### CY-11. Propriétés d'un objet

**Faire et attendre :** Sélectionnez un bâtiment et ouvrez *Propriétés > Texte utilisateur des attributs* : `Terra.City.Id`, `Kind`, `Roof`, `Height`, `BaseZ` y sont.

**Renvoyer :** oui/non.

### CY-12. Modifier

**Faire et attendre :** Lancez `TerrainCityEdit`, sélectionnez un bâtiment, choisissez *Hauteur* et tapez 12 : le bâtiment fait 12 m de haut et seul son maillage change. Puis *Toit* puis *QuatrePans*, pente 30 : le toit devient un toit en croupe. *Contour* : sélectionnez une courbe fermée que vous avez dessinée : le bâtiment prend ce contour. *Verrou* : un second *Hauteur* dit maintenant que l'objet est verrouillé. *Annuler* et *Retablir* dans la commande reculent et avancent. Appuyez sur Entrée pour finir ; un Annuler de Rhino annule toute la session.

**Renvoyer :** oui/non pour chacun.

### CY-13. Mettre à jour

**Faire et attendre :** Lancez `TerrainCityUpdate` juste après une construction : la commande dit 0 remplacé, 0 ajouté, 0 retiré. Changez les données (remplacez les points d'un bâtiment, ou supprimez l'objet nuage de points d'un bâtiment si la source était le document), relancez-la : seul ce bâtiment est remplacé, les autres ne sont pas touchés (sélectionnez-en un autre avant et après et vérifiez que l'identifiant de son maillage reste le même), et vos modifications et verrous sont gardés quand vous répondez *Oui* à leur conservation.

**Renvoyer :** la ligne que la commande affiche à chaque fois.

### CY-14. Exporter

**Faire et attendre :** Lancez `TerrainCityExport` une fois pour chacun de CityJSON, IFC, OBJ, GLTF, GLB et DXF. Ouvrez les fichiers : CityJSON dans ninja (cityjson.org) ou QGIS, IFC dans une visionneuse IFC, OBJ/GLB dans Blender ou n'importe quelle visionneuse glTF, DXF avec `_Import` dans Rhino. Chacun montre les mêmes bâtiments, solides, toits et murs séparés. Sélectionnez d'abord deux bâtiments et choisissez *Selection* : seuls ces deux sont dans le fichier.

**Renvoyer :** ce que chaque visionneuse a montré (capture d'écran d'une) et toute visionneuse qui a refusé un fichier.

### CY-15. Unités

**Faire et attendre :** Refaites CY-7 dans un document réglé en **pieds** puis en **millimètres** : un bâtiment de 10 m de haut fait 32,8 ft (ou 10 000 mm) de haut. Dans un document dont les unités sont *Aucune*, la commande dit qu'elle a supposé des mètres.

**Renvoyer :** la hauteur mesurée dans chacun.

### CY-16. Français

**Faire et attendre :** Passez Rhino en français (le plus rapide, pareil sous Windows et sous Mac : lancez `TerrainSettings`, appuyez sur *Préréglages, journal, taille du texte et langue...*, choisissez *Langue*, puis *Francais* ; ou changez la langue de Rhino lui-même : Windows *Outils > Options > Apparence > Langue*, Mac l'entrée *Langue* de *Rhino > Réglages*) et refaites CY-1 à CY-7 : chaque étiquette, aide, option et message est en français, sans aucun anglais restant ; les noms d'options de la ligne de commande n'ont pas d'accents.

**Renvoyer :** une capture d'écran de la page 3 et de la ligne de commande.

### CY-17. Enregistrer, fermer, rouvrir

**Faire et attendre :** Enregistrez le fichier avec une ville, fermez Rhino, rouvrez : `TerrainCityEdit` et `TerrainCityReport` fonctionnent toujours sur la même ville (la ville est enregistrée dans le fichier ; les sources sont mémorisées pour `TerrainCityUpdate`).

**Renvoyer :** oui/non.

## Personnes, animaux et foules : `TerrainFigure`, `TerrainCrowd`, `TerrainFigureEdit` (FG)

Environ 40 minutes.

Utilisez un nouveau fichier en mètres sauf si une étape dit autre chose. Tout ce qui est dans la bibliothèque (poses, tailles, maillages, foules) est couvert par des tests sans Rhino ; ces étapes vérifient ce que seul Rhino peut montrer : la fenêtre, l'aperçu de placement au clic, les définitions de blocs, les matériaux et textures, l'annulation, l'accrochage au terrain et les unités.

### FG-1. La fenêtre s'ouvre et tient

**Faire et attendre :** Tapez `TerrainFigure`. Une fenêtre intitulée *Personnes, animaux et foules* montre « 1  Que voulez-vous ajouter ? » avec trois gros boutons (Une personne, Un animal, Une foule) et le bouton Quitter en bas. Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) et relancez-la : la fenêtre entière doit être à l'écran. Choisissez *Une personne* : l'image d'une figure apparaît à gauche, les réglages à droite avec une barre de défilement, et les boutons Retour, Quitter et *Placer dans le modèle* restent accessibles. Appuyez sur Retour, puis Quitter : rien n'est ajouté.

**Renvoyer :** une capture d'écran si quelque chose est coupé.

### FG-2. Une personne, image en direct

**Faire et attendre :** Choisissez *Une personne*, préréglage *Homme adulte*. Déplacez le curseur Âge sur 6 : l'image devient un enfant d'environ 1,15 m (la ligne sous l'image dit « 6 ans, 115 cm ») ; la tête paraît relativement plus grande et les jambes plus courtes. Tournez le curseur *Rotation* et appuyez sur Face, Profil, Dos. Changez l'Activité en *Frappe un ballon*, puis *Court*, *Lit, assis*, *Allongé sur le dos* : l'image doit montrer cette activité à chaque fois, avec son ballon, sa chaise ou son livre.

**Renvoyer :** une capture d'écran de deux d'entre elles.

### FG-3. La placer

**Faire et attendre :** Appuyez sur *Placer dans le modèle*. La fenêtre se ferme et la ligne de commande demande « Cliquez là où se tient la figure ». Une figure ombrée suit le curseur. Cliquez : une figure apparaît sur le calque `Terrain Builder::Figures`, la ligne de commande dit « Placé ... (hauteur ... m). Triangles : ... ». Mesurez sa hauteur avec `Distance` de ses pieds à sa tête : elle doit égaler la hauteur affichée à 1 cm près. Lancez `Undo` : la figure disparaît en une étape ; `Redo` la ramène.

**Renvoyer :** une capture d'écran de la figure placée à côté d'une boîte de 1,8 m, et le texte de la ligne de commande.

### FG-4. Unités

**Faire et attendre :** Refaites FG-3 dans un fichier en millimètres et dans un fichier en pieds : la figure doit de nouveau mesurer 1,75 m (1750 mm, 5,74 ft).

**Renvoyer :** un nombre sinon.

### FG-5. Partage des blocs

**Faire et attendre :** Placez cinq fois la même personne (Entrée à l'invite de clic la met à l'origine ; cliquez ailleurs à chaque fois). `BlockManager` doit lister un seul bloc nommé `TerrainFigure_...` avec cinq instances, et le fichier doit grossir de bien moins que cinq fois la taille d'une figure. Avec le réglage `Figures.ReuseBlocks` = Non les blocs sont séparés.

**Renvoyer :** le nombre de définitions de blocs dans `BlockManager` et la taille du fichier après l'enregistrement.

### FG-6. Couleurs et matériaux

**Faire et attendre :** En mode Rendu la peau, les cheveux, la chemise, le pantalon et les chaussures doivent montrer les couleurs choisies ; ouvrez le panneau des matériaux : les matériaux sont nommés `Terrain figure Skin #...` etc. et sont partagés entre les figures. Changez la couleur du haut en Rouge et placez de nouveau : seul le matériau de la chemise est nouveau.

**Renvoyer :** une capture d'écran en mode Rendu.

### FG-7. Textures sur les figures

**Faire et attendre :** Activez *Appliquer des textures sur la figure* (ou `TerrainSet Figures.UseTexture=true`) et placez une figure. En mode Rendu la peau doit montrer un grain fin, la chemise un tissage, les cheveux des mèches. Le PNG est écrit dans le dossier `TerrainFigureTextures` à côté du fichier enregistré (ou dans le dossier temporaire quand le fichier n'est pas enregistré).

**Renvoyer :** oui/non : les textures survivent-elles quand vous enregistrez le fichier et l'ouvrez sur un autre ordinateur qui n'a pas le dossier des textures (elles sont référencées par fichier ; sinon, dites-le).

### FG-8. Modifier une figure

**Faire et attendre :** Sélectionnez la figure et lancez `TerrainFigureEdit`. La fenêtre s'ouvre à l'étape 2 avec les mêmes réglages (âge, vêtements, activité). Changez l'âge en 70 et l'activité en *Marche*, appuyez sur *Mettre à jour la figure* : la figure est remplacée au même endroit et dans la même direction, toujours un seul objet (vérifiez avec `SelAll`). `Undo` ramène l'ancienne. Sélectionnez une boîte et lancez `TerrainFigureEdit` : la ligne de commande dit que ce n'est pas une figure de Terrain Builder (E1323).

**Renvoyer :** oui/non, et le texte de la ligne de commande si la figure n'a pas pu être modifiée.

### FG-9. Orientation

**Faire et attendre :** Réglez *Direction du regard* sur 90 et placez : la figure doit regarder vers +X (l'est du modèle) ; avec 0 vers +Y (le nord) ; avec -90 vers -X.

**Renvoyer :** une capture d'écran de dessus montrant dans quelle direction regarde la figure.

### FG-10. Un animal

**Faire et attendre :** Lancez `TerrainFigure`, choisissez *Un animal*, Chien, pose *Marche*, déplacez le curseur *Moment du mouvement* : les pattes bougent. Essayez Cheval > Course (galop), Chat > Assis, Vache > Broute, Pigeon > Vole, Canard > Flotte, Corneille > Picore. Choisissez une pose que l'espèce ne peut pas prendre par la ligne de commande (`-TerrainFigure Species Dog Pose Fly Enter`) : une note dit que la pose a été remplacée par Debout. Placez un Canard flottant : sa ligne de flottaison doit être au niveau du sol (le tiers inférieur du corps sous le plan) et un goéland en vol doit être au-dessus du sol.

**Renvoyer :** une capture d'écran.

### FG-11. Placement sur le terrain

**Faire et attendre :** Construisez un terrain avec Terrain Builder (`TerrainTutorial` suffit). Placez trois personnes sur des pentes à des hauteurs différentes avec *Poser sur la surface du terrain* activé : chacune se tient sur la surface du terrain, pas à la hauteur zéro. Avec l'option désactivée elles se tiennent à la hauteur du clic. Placez-en une hors du terrain : la ligne de commande dit qu'elle reste à la hauteur zéro (W1334).

**Renvoyer :** une capture d'écran des figures posées sur le terrain et le texte de la ligne de commande.

### FG-12. Une foule

**Faire et attendre :** Dessinez une courbe fermée (un rectangle de 40 m x 25 m). Lancez `TerrainCrowd` et sélectionnez-la. La fenêtre montre la vue de dessus avec des points ; réglez la Densité à 0,3 : environ 300 personnes. Appuyez sur *Placer*. La commande montre une progression pendant que les figures sont construites (Échap annule), puis dit combien de personnes et de figures différentes ont été placées. Rhino doit rester réactif. Chaque personne doit se tenir à l'intérieur de la courbe, sans chevauchement, avec des vêtements, des âges et des tailles différents.

**Renvoyer :** comment l'affichage se comporte quand vous orbitez avec 300 personnes au détail Moyen (fluide, lent, inutilisable), et la taille du fichier.

### FG-13. Dispositions de foule

**Faire et attendre :** Recommencez avec *En marche dans une direction* (flux 90) : tout le monde marche vers l'est. *Rassemblés autour du centre* : tout le monde regarde le centre. *En file d'attente* : une ligne le long de la direction du flux. Profil *Enfants* : surtout des enfants (certains courent et sautent). La même valeur de *Graine aléatoire (même graine, même foule)* deux fois donne la même foule ; une autre valeur en donne une autre.

**Renvoyer :** une capture d'écran de chaque disposition.

### FG-14. Un contour de foule qui n'est pas une polyligne

**Faire et attendre :** Utilisez un cercle fermé et une spline fermée : les personnes restent à l'intérieur ; une courbe ouverte donne le message qu'un contour fermé est nécessaire (E1322).

**Renvoyer :** oui/non pour le cercle et pour la spline, et le texte de la ligne de commande.

### FG-15. Beaucoup de personnes

**Faire et attendre :** Demandez 5 000 personnes dans un contour de 200 m x 100 m au détail Bas avec 20 personnes différentes. Cela doit se terminer en quelques minutes sans figer Rhino ; Échap pendant la construction doit l'arrêter et laisser le document inchangé.

**Renvoyer :** le temps et la taille du fichier.

### FG-16. Français

**Faire et attendre :** Passez Rhino en français et redémarrez. La fenêtre, les boutons (Retour, Quitter, Placer dans le modèle), les activités, espèces, couleurs, invites de commande, noms d'options (tapez `-TerrainFigure` et regardez la liste d'options), messages et le chapitre du manuel doivent être en français.

**Renvoyer :** tout texte anglais que vous voyez encore.

### FG-17. Réglages

**Faire et attendre :** Ouvrez `TerrainSettings` (ou la liste des réglages de l'assistant) et cherchez `grey hair`, `percentile`, `chien`, `densité` dans la zone de recherche : les réglages `Figures.…` sont trouvés (survolez-en un pour voir son aide). `TerrainSet Figures.Person.Age=500` est refusé avec un message de plage ; `TerrainSet Figures.Person.Age=61` est accepté et la fenêtre suivante s'ouvre avec 61. Les couleurs comme `#336699` sont acceptées, `Plaid` est refusé.

**Renvoyer :** la liste des réglages trouvés par la recherche, et le texte d'erreur d'une valeur refusée.

### FG-18. Manuel

**Faire et attendre :** Lancez `TerrainHelp` : le chapitre *Personnes, animaux et foules* est à la fin du manuel avec son tableau de commandes, en anglais et (après changement) en français.

**Renvoyer :** oui/non, et une capture d'écran du chapitre si ses images ou tableaux sont cassés.

### FG-19. Clavier et invites

**Faire et attendre :** Lancez `-TerrainFigure`, appuyez aussitôt sur Entrée : la figure des valeurs enregistrées est construite et on vous demande de cliquer ; Échap annule proprement. À l'invite de clic Entrée met la figure à l'origine.

**Renvoyer :** le texte de la ligne de commande de chaque exécution.

### FG-20. Contrôle d'échelle sur un objet connu

**Faire et attendre :** Dessinez une porte de 1,9 m (une boîte de 0,9 x 0,05 x 2,0 m) et placez un adulte par défaut à côté : le haut de la tête doit atteindre environ 1,75 m, sous le haut de la porte ; comparez avec un adulte de 201 cm (`Height 201` dans les options) : la tête doit toucher le haut de la porte.

**Renvoyer :** une capture d'écran.

## Dites-le avec des mots : `TerrainDo` (IN)

Environ 45 minutes.

Utilisez un nouveau fichier en mètres sauf si une étape dit autre chose. La langue elle-même (nombres, unités, heures, négation, questions, plans, mathématiques de rotation, règles du modèle de langage) est couverte par des tests sans Rhino avec des nombres exacts ; la couche Rhino n'a jamais été exécutée. Ces étapes vérifient ce que seul Rhino peut montrer : la fenêtre, les clics et les choix, l'annulation, les unités, les objets que les commandes changent. Pour chaque étape : dites oui/non et renvoyez ce qui est demandé. Les étapes 1 à 3 n'ont pas besoin de modèle.

### IN-1. La fenêtre s'ouvre et tient

**Faire et attendre :** Tapez `TerrainDo`. Une fenêtre intitulée *Terrain Do : dites ce que vous voulez* montre une zone de texte, une ligne « Exemple : ... », la ligne de sélection, une zone de résultat avec une barre de défilement, une section *Modèle de langage en ligne (facultatif)* repliée, et les boutons Retour, Quitter, *Annuler le dernier plan*, *Appliquer le plan* (grisé). Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) et relancez-la : la fenêtre entière doit être à l'écran et chaque bouton accessible.

**Renvoyer :** une capture d'écran si quelque chose est coupé.

### IN-2. L'exemple change et nomme d'autres lieux

**Faire et attendre :** Laissez la zone vide 30 secondes : l'exemple dessous doit changer au moins trois fois, et en une minute ou deux vous devez voir des phrases nommant Valparaíso, Nairobi, Berne, Utrecht, Perth, Austin, Kyoto ou Cusco. Appuyez sur *Un autre exemple* et *Utiliser cet exemple* : la zone se remplit. Passez en français (`TerrainSettings`, *Langue*, *Francais*) et relancez : toutes les étiquettes, les exemples et l'aide sont en français.

**Renvoyer :** les lieux que vous avez vus.

### IN-3. Un plan est montré d'abord, rien ne change avant Appliquer

**Faire et attendre :** Tapez `add a woman of 35 walking` et appuyez sur *Comprendre*. La zone de résultat montre « Le plan » avec une étape numérotée « Ajouter une personne (femme, 35 ans, marche) ; vous cliquez où la mettre », la ligne « Je suis sûr d'avoir compris. », et « Rien n'a encore changé. » Le document Rhino doit être encore vide (vérifiez avec `SelAll`). Appuyez sur *Retour* : le plan disparaît. Tapez-la de nouveau, appuyez sur *Comprendre*, puis *Appliquer le plan* : la fenêtre se ferme, la ligne de commande demande un point, cliquez : une personne apparaît sur le calque `Terrain Builder::Figures`.

**Renvoyer :** oui/non.

### IN-4. Un seul Annuler reprend le plan

**Faire et attendre :** Rouvrez `TerrainDo` et appuyez sur *Annuler le dernier plan* (il est grisé dans une nouvelle session : lancez `TerrainDo`, demandez `add a woman and a man`, appliquez et cliquez deux fois, rouvrez et appuyez dessus). Les deux personnes doivent disparaître en une étape, et l'`Undo` propre de Rhino doit aussi avoir une seule entrée nommée « Terrain Do : ... ».

**Renvoyer :** ce que montre la liste d'annulation.

### IN-5. Changer la personne sélectionnée

**Faire et attendre :** Placez une personne avec `TerrainFigure` (âge 35). Sélectionnez-la, lancez `TerrainDo`, tapez `make him 2 years older`. Le plan est écrit dans la langue de la phrase (CO-65) : ici, en anglais, il dit « Change the selected person: age +2 years (35 → 37 years) » ; avec la phrase française `rends-le 2 ans plus âgé` il dit « Modifier la personne sélectionnée : âge +2 ans (35 → 37 ans) ». Appliquez : la personne est remplacée au même endroit et dans la même direction et paraît plus âgée ; `TerrainFigureEdit` sur elle montre l'âge 37. Puis `make her 20 percent taller` (le plan doit montrer la nouvelle hauteur), `give her a red jacket`, `remove the glasses`.

**Renvoyer :** l'âge montré par `TerrainFigureEdit`.

### IN-6. Rien de sélectionné

**Faire et attendre :** Désélectionnez tout et demandez `make him 2 years older`. La fenêtre doit demander « Sélectionnez d'abord une personne, puis redemandez » avec un bouton *Sélectionner des objets du modèle...* ; appuyez dessus, choisissez la personne, appuyez sur Entrée : la même demande est relue et le plan apparaît. Sélectionnez un arbre à la place et demandez la même chose : elle doit dire que l'objet sélectionné n'est pas une personne.

**Renvoyer :** le texte que montre la fenêtre.

### IN-7. Planter des arbres

**Faire et attendre :** Avec un modèle de terrain dans le fichier (ou un maillage quelconque), demandez `plant 5 olive trees in a row`. Le plan nomme « Olivier » et la rangée. Appliquez : la ligne de commande demande une courbe de rangée (ou des points), puis le terrain si aucun n'a été trouvé ; cinq arbres apparaissent à la bonne hauteur du sol. Demandez `plant an oak` : la fenêtre doit lister plusieurs chênes comme boutons ; choisissez « Chêne pédonculé » et appliquez. Demandez `plant a tree` : elle demande quel arbre.

**Renvoyer :** oui/non.

### IN-8. Pelouse

**Faire et attendre :** Demandez `make a lawn mowed to 30 mm`, appliquez, choisissez une courbe fermée : une pelouse est faite. Sélectionnez-la et demandez `mow the lawn to 25 mm`, puis `irrigate the lawn with drip irrigation` : la pelouse est mise à jour sur place (`TerrainFloraEdit` montre 25 mm et Goutte-à-goutte). Demandez `mow the lawn to 3` : la fenêtre demande quelle unité.

**Renvoyer :** oui/non.

### IN-9. Le soleil

**Faire et attendre :** Demandez `set the sun to 5.30 pm on June 21` : le soleil de Rhino (Propriétés > Soleil, ou le soleil du document) se déplace à 17:30 le 21 juin au lieu du document et la ligne de commande affiche la position (comparez avec `TerrainSun` pour le même moment). Demandez `set the sun to 5.30` : la fenêtre doit demander « 5:30 du matin ou du soir ? » avec deux boutons. Demandez `when does the sun set in Valparaiso on December 21` : une ligne de réponse apparaît (rien ne change dans le modèle).

**Renvoyer :** l'heure du coucher affichée et si elle est plausible (environ 20:55 heure d'été locale).

### IN-10. Ombres et heures

**Faire et attendre :** Demandez `sun hours on June 21` et `shadow study for the summer solstice` (la fenêtre doit choisir le bon jour pour l'hémisphère du lieu du document ; sans lieu elle demande). Les mêmes résultats que `TerrainSunStudy` apparaissent.

**Renvoyer :** oui/non.

### IN-11. Matériaux

**Faire et attendre :** Sélectionnez une surface de mur et demandez `make the selected wall red brick` : le plan nomme « Brique rouge » et « les objets sélectionnés » ; appliquez : le mur montre de la brique. Demandez `make it shinier`, puis dans la fenêtre appuyez deux fois sur *Annuler le dernier plan* : les matériaux précédents reviennent. Demandez `all the roofs in clay tiles` sans rien de sélectionné : cela s'applique à toute surface qui ressemble à un toit (calques nommés roof/toit ou surfaces inclinées).

**Renvoyer :** oui/non.

### IN-12. Ville

**Faire et attendre :** Après avoir construit une ville (`TerrainCity`), sélectionnez un bâtiment et demandez `make it 3 m taller`, `change the roof to hip`, `delete the selected building` ; chacun est un plan et `Undo` ramène le bâtiment. Demandez `export the city as CityJSON` : une boîte de fichier s'ouvre et le document n'est pas changé.

**Renvoyer :** oui/non.

### IN-13. RotateToPeers : aligner une pièce sur ses voisines

**Faire et attendre :** Dessinez quatre panneaux de clôture (des boîtes d'environ 2 m x 0,1 m x 1,2 m) en rangée, à 2,05 m les uns des autres, groupez-les ou mettez-les sur un calque nommé Fence, et tournez le quatrième de 3 degrés autour de son centre. Sélectionnez le quatrième panneau et demandez `rotate the selected part to line up with the other parts of the fence`. Le plan doit dire « Tourner la pièce sélectionnée de 3,00 degrés dans le sens horaire autour de son propre centre ... (3 autres pièces, même groupe) ». Appliquez : le panneau s'aligne sur les autres (vérifiez avec `Propriétés` > rotation ou `Dir`), son centre n'a pas bougé, et `Undo` rétablit l'inclinaison de 3 degrés. Refaites en français : `tourne la pièce sélectionnée pour l'aligner avec les autres pièces de la clôture`.

**Renvoyer :** le centre du panneau avant et après.

### IN-14. RotateToPeers : refus et courbes

**Faire et attendre :** Demandez la même chose avec un panneau sélectionné et les autres sur un autre calque du fichier et sans groupe : la fenêtre dit qu'elle n'a trouvé aucune autre pièce. Sélectionnez un poteau carré (0,2 x 0,2 m) : le plan échoue avec « aussi large que long ». Faites une clôture courbe de panneaux sur un arc et inclinez-en un de 7 degrés : le plan dit qu'il suit la ligne passant par les voisins les plus proches et le tourne d'environ le bon angle.

**Renvoyer :** oui/non pour chacun.

### IN-15. Unités

**Faire et attendre :** Refaites IN-5 (hauteur), IN-13 et `move it 5 ft east` / `move it 2 m north` dans un fichier en millimètres et dans un fichier en pieds : l'objet doit se déplacer exactement de 1,524 m (1524 mm, 5 ft) vers l'est ; le panneau doit toujours s'aligner.

**Renvoyer :** la distance mesurée dans chaque fichier.

### IN-16. Lieux

**Faire et attendre :** Demandez `go to Kyoto`, puis lancez `TerrainLocate` : la boîte du lieu contient déjà la position de Kyoto. Demandez `zoom to 47.37, 8.54` et le français `zoome sur 47,37 ; 8,54` : les deux donnent 47,37 ; 8,54. Demandez `what data is available for Nairobi` : une ligne liste des fournisseurs (ou dit qu'aucun n'est listé).

**Renvoyer :** oui/non.

### IN-17. Refus

**Faire et attendre :** Demandez `don't add a dog`, `never plant trees`, `ne ajoute pas de chien` (elle dit qu'elle n'a rien fait et pourquoi). Demandez `add a man without a hat` et `add a dog, not a cat` : un homme sans chapeau, un chien seulement.

**Renvoyer :** oui/non.

### IN-18. Rapport du site, rendu et plantes

**Faire et attendre :** Demandez `give me the site report` (ou `what is the weather like here`) : le plan dit qu'il ouvre la fenêtre du rapport du site ; appliquez : la fenêtre `TerrainReport` s'ouvre et demande avant d'utiliser un service en ligne. Demandez `render an image`, `make a turntable animation`, `export the scene as glTF`, `switch to the real-time look` : le plan nomme la commande de rendu ; appliquer l'ouvre. Demandez `which plants suit my garden` : le plan nomme les outils de jardin et appliquer ouvre `TerrainGarden`.

**Renvoyer :** oui/non pour chacun.

### IN-19. Le modèle de langage en ligne est désactivé, et reste silencieux

**Faire et attendre :** Avec la section repliée comme au départ, tapez n'importe quoi (`frobnicate the thing`) et appuyez sur *Comprendre* : « Je n'ai pas compris ... rien n'a été modifié ». Surveillez le réseau (un journal de pare-feu ou un proxy) : **rien** ne doit sortir de l'ordinateur. Dépliez la section : l'état dit que le modèle est désactivé. Cochez *Utiliser le modèle de langage en ligne...* sans accepter : elle dit de lire et d'accepter d'abord. Appuyez sur *Montrer exactement ce qui serait envoyé* : le texte nomme l'adresse et le modèle, liste ce qui est envoyé et ce qui ne l'est pas, et montre le corps exact sans clé.

**Renvoyer :** la confirmation que rien n'a été envoyé, et le texte.

### IN-20. Le modèle de langage en ligne, avec votre propre clé

**Faire et attendre :** Seulement si vous voulez l'essayer : réglez la variable d'environnement `TERRAIN_LLM_API_KEY` sur votre propre clé, redémarrez Rhino, cochez l'accord et l'interrupteur, et tapez une phrase que la grammaire ne sait pas lire (`a good boy resting on his haunches`). La fenêtre doit montrer un plan marqué « Je crois avoir compris. Vérifiez le plan. » (jamais « Je suis sûr »), rien n'est appliqué avant *Appliquer le plan*, et *Demandes envoyées jusqu'ici* monte à 1. Une phrase que la grammaire comprend ne doit pas être envoyée (le compteur reste). Retirez la variable : l'état dit qu'aucune clé n'a été trouvée.

**Renvoyer :** oui/non et le compteur.

### IN-21. Utilisation par script

**Faire et attendre :** Dans un script ou avec `-TerrainDo`, la commande demande « Tapez votre demande », affiche le plan, puis propose Appliquer / Annuler (en anglais : Apply / Cancel). Annuler laisse le document inchangé.

**Renvoyer :** oui/non.

### IN-22. Choix annulés

**Faire et attendre :** Demandez `add a woman`, appliquez, et appuyez sur Échap à l'invite du point : la commande dit que rien n'a été ajouté et la liste d'annulation n'a pas d'entrée parasite. Faites de même avec `plant 3 ginkgos`.

**Renvoyer :** oui/non.

### IN-23. Annulation et retour en arrière d'un plan

**Faire et attendre :** Dessinez une boîte (A). Tapez `TerrainDo`, tapez `plant 3 trees` et, dans la fenêtre du plan, *Appliquer* (placez les points quand on vous le demande). Cliquez ensuite sur *Annuler* dans la fenêtre : les arbres ont disparu, **la boîte A est toujours là**. Tapez maintenant une demande à deux étapes dont la seconde ne peut pas fonctionner (par exemple `plant 3 trees and make the city of bricks` dans un fichier sans ville) : Terrain Builder dit que la première étape a été reprise et que le document est comme avant ; si quelque chose n'a pas pu être repris il le dit et le nomme, et l'`Undo` propre de Rhino revient alors à l'état d'avant la commande. Appliquez deux plans dans une fenêtre et appuyez une fois sur *Annuler* : seul le second plan part.

**Renvoyer :** oui/non pour chacun, et le texte de la ligne de commande du plan échoué.

### IN-24. Une étape qui lance une autre commande

**Faire et attendre :** Dans `TerrainDo` tapez `show the site report` et appliquez : le message dit que la fenêtre du rapport s'ouvre **dès que cette commande est terminée** ; après avoir fermé la fenêtre du plan la fenêtre du rapport s'ouvre.

**Renvoyer :** oui/non.

### IN-25. La phrase entière sur la ligne de commande

**Faire et attendre :** `-_TerrainDo` et tapez `add 10 trees near the river` (avec des espaces) : le plan liste les 10 arbres (toute la phrase a été lue, pas seulement `add`). Pareil pour la question de `TerrainMaterial` (*Demander*).

**Renvoyer :** oui/non.

## Plantes et jardins : `TerrainGarden`, `TerrainGardenSchedule` (PL)

Environ 40 minutes.

Avant de commencer : Rhino 8 ouvert, un nouveau fichier en mètres avec un terrain construit par `Terrain` (n'importe quel lieu ; ou une surface simple que vous pouvez sélectionner). Rien n'a besoin d'internet. La table des plantes est une approximation choisie ; vous contrôlez le programme, pas la botanique. Étapes PL-1 à PL-18. Pour chaque étape renvoyez ce qui est demandé.

### PL-1. La fenêtre s'ouvre

**Faire et attendre :** Tapez `TerrainGarden`. Une fenêtre intitulée *Planificateur de jardin* s'ouvre avec le titre *1. Le site*, une ligne d'introduction, des listes déroulantes et des cases à cocher, une ligne grise qui donne la classe de climat, la zone de rusticité, la région, la pluie et les dates de gel, un volet *Plus de réglages* avec une zone de recherche, et les boutons **Quitter**, **Retour** (grisé), **Rétablir cette page** et **Suivant**. Rendez la fenêtre aussi petite que possible (et faites le test petit écran, voir *Avant de commencer* en haut de ce fichier) : elle défile, rien n'est coupé.

**Renvoyer :** une capture d'écran à la plus petite taille.

### PL-2. Un lieu que le programme connaît

**Faire et attendre :** Dans un fichier dont le terrain est à Utrecht, Kyoto, Valparaíso ou Nairobi (utilisez d'abord `TerrainLocate`, ou le point d'ancrage terrestre du document), la ligne grise donne une classe et une zone plausibles (pour Utrecht Cfb, zone 8 ; pour Nairobi Cwb, zone 10) et la région (Europe, Asie de l'Est, Amérique du Sud tempérée, Afrique de l'Est). Changez *Climat du site* pour une autre classe : la ligne change aussitôt.

**Renvoyer :** la ligne grise pour deux lieux, et tout lieu qui semble faux.

### PL-3. Pas de position : la fenêtre demande

**Faire et attendre :** Dans un nouveau fichier sans terrain et avec le point d'ancrage terrestre par défaut, lancez `TerrainGarden`. La fenêtre demande la latitude (elle ne suppose jamais un pays) ; *Suivant* reste grisé tant que vous n'en tapez pas une (essayez `-33.05`).

**Renvoyer :** oui/non.

### PL-4. Choisir des plantes et suggérer

**Faire et attendre :** Appuyez sur *Suivant* pour *2. Les plantes*. Tapez `lavender` puis `lavande` puis `quercus` : la liste suit. Sélectionnez une plante : la boîte d'information montre la hauteur, la rusticité, la lumière, l'eau, où elle est indigène, la ligne d'adéquation au site et la confiance de la ligne. Appuyez sur *Ajouter* ; réglez sa part et son nombre ; appuyez sur *Retirer*. Appuyez sur *Suggérer des plantes* : environ dix plantes apparaissent, une par genre, en trois strates. Cochez *Plantes indigènes seulement* sur la page 1 et suggérez de nouveau : seules des plantes indigènes apparaissent.

**Renvoyer :** une capture d'écran de la liste et des plantes choisies.

### PL-5. Retour et Quitter

**Faire et attendre :** Sur chaque page après la première appuyez sur *Retour* : vous revenez d'une page (sur la première page *Retour* est grisé) ; appuyez sur *Quitter* à tout moment : la commande se termine sans rien créer. Après avoir dessiné le contour du massif, appuyez sur Entrée au lieu de sélectionner une courbe à la première invite : la commande se termine sans rien créer.

**Renvoyer :** oui/non.

### PL-6. Pages de disposition et de calendrier

**Faire et attendre :** Appuyez sur *Suivant* pour *3. La disposition* et changez le style, la vue, la densité, la taille à la plantation, l'âge et le détail ; puis *4. Le calendrier* : un tableau de douze mois avec les tâches de chaque mois, et une ligne avec le nombre de tâches.

**Renvoyer :** une capture d'écran de la page du calendrier.

### PL-7. Dessiner le massif

**Faire et attendre :** Appuyez sur le dernier bouton (*Dessiner le massif*). La ligne de commande demande *Sélectionnez la courbe fermée qui dessine le contour du massif* : dessinez d'abord une courbe fermée d'environ 8 sur 5 mètres sur le terrain (ou sélectionnez-en une), puis sélectionnez-la. Elle demande des courbes d'îlots (Entrée pour aucune). Si le terrain n'a pas été fait par Terrain Builder elle vous demande de sélectionner la surface ou le maillage.

**Renvoyer :** le texte de la ligne de commande.

### PL-8. Le résultat

**Faire et attendre :** Attendu : une tache de sol brune sur le calque `Terrain::Garden beds` et beaucoup de plantes sur `Terrain::Plants`, posées sur le terrain (ni flottantes ni enterrées) et toutes à l'intérieur de la courbe, avec les grandes plantes au fond et un aspect naturel. La ligne de commande affiche les avertissements (s'il y en a), *Plantes mises en place dans le massif : N*, une ligne avec la valeur pour les pollinisateurs et la part de plantes indigènes, et *Le calendrier du jardin compte N tâches pour N plantes*. Utilisez le mode d'affichage Rendu : les feuilles, les fleurs et le sol ont des matériaux.

**Renvoyer :** une capture d'écran en mode Rendu et le texte de la ligne de commande.

### PL-9. Blocs partagés

**Faire et attendre :** Ouvrez le Gestionnaire de blocs de Rhino (`BlockManager`) : il y a des définitions nommées `Terra.Plants.<espèce>.v<variante>.h<taille>...`, bien moins que de plantes. Modifiez un bloc (déplacez un sommet ou changez sa couleur) et appuyez sur *Mettre à jour* : chaque plante qui l'utilise change.

**Renvoyer :** le nombre de plantes et le nombre de définitions de blocs.

### PL-10. Annuler

**Faire et attendre :** Lancez `Undo` une fois : tout le massif (tache et plantes) disparaît ; `Redo` le ramène. Les définitions de blocs restent ou partent sans erreur.

**Renvoyer :** oui/non.

### PL-11. Saisons et hémisphères

**Faire et attendre :** Relancez avec *Montrer le jardin après (années)* réglé sur 5 et la date (sous *Plus de réglages*) 2027-01-15 dans un modèle à un lieu nord : les plantes à feuilles caduques sont nues et les vivaces coupées ; pour un modèle à un lieu sud la même date les montre en pleines feuilles ; changez la date en 2027-07-15 et les images s'échangent. Réglez l'âge à -1 : chaque plante est adulte, et plus grande.

**Renvoyer :** deux captures d'écran (nord et sud, même date).

### PL-12. Pieds et autres unités

**Faire et attendre :** Réglez les unités du modèle en pieds (Propriétés du document) et lancez la commande avec le même massif : les plantes ont la même taille réelle (une lavande d'environ 0,6 m de haut fait environ 2 pieds). Essayez ensuite les millimètres et les centimètres.

**Renvoyer :** oui/non pour chaque unité.

### PL-13. Un massif avec un îlot et un contour courbe

**Faire et attendre :** Dessinez un massif en forme de haricot avec une courbe d'îlot à l'intérieur : aucune plante n'est dans l'îlot ni hors du contour, et les plantes restent à distance du bord selon le réglage *Bordure libre (m)*.

**Renvoyer :** une capture d'écran.

### PL-14. Avertissements

**Faire et attendre :** Choisissez un cocotier et un buddléia pour un massif dans un lieu froid et une plante gourmande en eau dans un lieu sec : la ligne de commande affiche les avertissements W1069 (pas rustique), W1070 (envahissante dans la région) et W1071 (a besoin d'arrosage), chacun en mots simples avec une correction. Appuyez sur *Échap* pendant qu'un grand massif est préparé : la commande s'arrête et laisse le document inchangé.

**Renvoyer :** les lignes d'avertissement.

### PL-15. La commande du calendrier

**Faire et attendre :** Sélectionnez le massif (ou lancez sans rien de sélectionné) et lancez `TerrainGardenSchedule`. Une fenêtre montre seulement la page du calendrier, avec *Retour*, *Quitter* et *Enregistrer le calendrier*. Choisissez *Les deux fichiers* : deux boîtes d'enregistrement demandent un fichier de tableur et un fichier de calendrier. Ouvrez le CSV dans un tableur (les dates sont année-mois-jour) et l'ICS dans votre application de calendrier : des événements sur la journée entière, chacun avec une note.

**Renvoyer :** les deux fichiers.

### PL-16. Français

**Faire et attendre :** Passez Rhino en français et redémarrez : la fenêtre, les boutons (*Retour*, *Quitter*, *Suivant*, *Dessiner le massif*), les invites de commande, les avertissements et les notes du calendrier sont en français ; les noms des plantes montrent les noms français quand ils sont connus et le nom latin sinon.

**Renvoyer :** une capture d'écran de la page des plantes et de la page du calendrier en français.

### PL-17. Rouvrir le fichier

**Faire et attendre :** Enregistrez, fermez et rouvrez le document ; relancez `TerrainGardenSchedule` : elle trouve le massif et donne le même calendrier (la recette est enregistrée dans le document). Sélectionnez un objet plante et lisez son texte utilisateur (`Propriétés > Texte utilisateur des attributs`) : `Terra.Plants.Kind` et `Terra.Plants.Data` y sont.

**Renvoyer :** oui/non.

### PL-18. Utilisation par script

**Faire et attendre :** Tapez `-_TerrainGarden` dans un script (ou lancez-le depuis une macro) : il utilise les derniers réglages enregistrés sans ouvrir la fenêtre.

**Renvoyer :** le texte de la ligne de commande.

## Données du site et rapport : `TerrainReport`, `TerrainEnvCache` (EV)

Environ 40 minutes.

Utilisez Rhino 8 avec un document neuf sauf si l'étape dit autre chose. Les étapes EV-3 et EV-4 ont besoin d'internet et sont la première fois que les lecteurs rencontrent les vrais services : rien dans ce module n'a jamais été lancé contre eux.

### EV-1. La commande et la fenêtre

**Faire et attendre :** Tapez `TerrainReport` et appuyez sur Entrée. Une fenêtre intitulée *Données du site et rapport* s'ouvre sur « Étape 1 sur 3 : Où est le site ? ». *Retour* est grisé ; *Suivant* et *Quitter* sont visibles. Rendez-la petite (et faites le test petit écran, voir *Avant de commencer* en haut de ce fichier) : une barre de défilement apparaît, les boutons restent visibles, la fenêtre ne devient jamais plus petite que les boutons.

**Renvoyer :** une capture d'écran à la plus petite taille.

### EV-2. Rien ne va en ligne par défaut

**Faire et attendre :** Dans un nouveau profil (ou après `TerrainSet Env.OnlineConsent=false`) allez à la page 2. La case *Autoriser Terrain Builder à utiliser Internet pour les données du site* n'est **pas** cochée et *Travailler hors ligne* n'est pas coché. Le texte sous *Ce que signifie aller en ligne* liste les services (Open-Meteo, ISRIC SoilGrids, USGS), ce que chacun reçoit et sa licence. La page 3 montre la ligne « L'usage en ligne n'est pas autorisé : seules les copies enregistrées et le calcul sont utilisés. » Appuyez sur *Établir le rapport* sans rien cocher. Attendu : un rapport s'ouvre dans le navigateur ; les parties qui ont besoin d'internet disent « Cette partie n'a pas pu être chargée » avec le message E1050 ; le fuseau horaire, le lever et le coucher du soleil et les durées du jour y sont. Pendant l'exécution surveillez le réseau (un moniteur réseau : Moniteur de ressources de Windows, Moniteur d'activité de macOS > Réseau ; ou débranchez simplement le réseau) : rien n'est envoyé.

**Renvoyer :** le texte de la ligne de commande et la page du rapport.

### EV-3. Le premier rapport en ligne

**Faire et attendre :** Cochez la permission, gardez l'arrondi à 2 décimales, réglez le lieu sur des coordonnées que vous connaissez (Austin : 30.27, -97.74 ; ou Nairobi : -1.29, 36.82) et appuyez sur *Établir le rapport*. Attendu : un texte de progression sur la ligne de commande (Échap doit l'arrêter, voir EV-9), puis le rapport avec la météo actuelle, des prévisions sur 7 jours, un diagramme climatique, une rose des vents, le sol et les aléas ; la section *Utilisation du réseau* liste les cinq adresses (et les coordonnées qu'elles contiennent sont arrondies).

**Renvoyer :** le texte de tout message qui dit « n'a pas pu être compris » (E1052) ou « n'a pas répondu » (E1054), et la page du rapport. C'est la première fois que les lecteurs rencontrent les vrais services.

### EV-4. Des nombres que vous pouvez contrôler

**Faire et attendre :** Dans le rapport comparez avec quelque chose que vous connaissez du lieu : le fuseau horaire et son décalage, le lever et le coucher du soleil aujourd'hui (un site météo), l'altitude (à environ 30 m près en terrain plat), la zone climatique (par exemple Cfa pour Austin, Cfb pour Nairobi), les températures et pluies mensuelles (à quelques degrés et environ 20 pour cent d'une table locale ; les valeurs sont pour une maille de 9 à 25 km).

**Renvoyer :** les différences qui semblent fausses.

### EV-5. Copies enregistrées et hors ligne

**Faire et attendre :** Faites de nouveau le même rapport : le texte de la ligne de commande dit que 0 requête est passée par le réseau et *Sources des données* dit « copie enregistrée de ... » (la météo est redemandée après une heure). Cochez maintenant *Travailler hors ligne* et refaites-le : les nombres sont les mêmes et rien n'est envoyé. Lancez `TerrainEnvCache`, *Afficher ce qui est enregistré* : elle liste le nombre de fichiers, la taille et le dossier.

**Renvoyer :** le texte de la ligne de commande.

### EV-6. Hors ligne sans rien d'enregistré

**Faire et attendre :** Lancez `TerrainEnvCache`, *Supprimer les copies enregistrées* (répondez Oui), puis faites un rapport avec *Travailler hors ligne* coché. Attendu : le message E1051 « Le mode hors ligne est actif et aucune copie enregistrée n'existe » pour chaque partie, le rapport a toujours le fuseau horaire et le soleil, et la partie du climat dit qu'aucune donnée de climat n'a été chargée et que la carte mondiale des classes climatiques livrée avec le module place le lieu dans une classe (par exemple Cfb pour Nairobi), « une indication, pas le climat mesuré du site » ; en pleine mer (essayez latitude 0, longitude -30) elle dit que la zone climatique est « inconnue hors ligne » et que rien n'est deviné à partir de la latitude. Rien n'est envoyé.

**Renvoyer :** le texte de la ligne de commande.

### EV-7. Des lieux partout

**Faire et attendre :** Faites le rapport pour : Valparaíso (-33.04, -71.62 ; hémisphère sud : la saison actuelle doit être l'été en décembre et les mois les plus chauds janvier et février), Kyoto, Berne, un lieu à Tromsø (69.65, 18.96 : en décembre le rapport dit nuit polaire et une durée du jour de 0 h ; en juin 24 h), et un lieu près de l'antiméridien (-17.7, 178.0 et -17.7, -179.9 : les deux donnent le fuseau Pacific/Fiji). Réglez aussi *D'où vient le lieu* sur *Un nom de lieu* et tapez `Utrecht`, puis `Nairobi` : les lieux connus fonctionnent sans internet ; une petite ville qui n'est pas dans la liste intégrée a besoin de la permission et le dit avant d'aller en ligne.

**Renvoyer :** une ligne par lieu avec ce qui semblait faux.

### EV-8. Le point d'ancrage terrestre

**Faire et attendre :** Dans la commande Rhino `EarthAnchorPoint` (une fenêtre avec la latitude, la longitude et l'altitude ; les mêmes données sont aussi sur une page de *Propriétés du document*) réglez une latitude, une longitude et une altitude (mètres). Lancez `TerrainReport` avec *Du fichier Rhino* : le lieu et l'altitude sont ceux de l'ancrage, le service d'altitude n'est pas interrogé (la section *Utilisation du réseau* liste quatre adresses, aucune pour l'altitude), et les adresses de la météo contiennent `&elevation=`. Sans ancrage et sans modèle Terrain Builder la fenêtre dit que le lieu n'est pas connu et demande des coordonnées.

**Renvoyer :** le texte de la ligne de commande.

### EV-9. Échap

**Faire et attendre :** Lancez un rapport avec la permission activée et appuyez sur Échap pendant que la ligne de commande montre le texte de chargement : la commande s'arrête en une seconde ou deux, dit que le rapport a été annulé, n'écrit rien et laisse Rhino réactif.

**Renvoyer :** oui/non et combien de temps l'arrêt a pris.

### EV-10. Retour et Quitter

**Faire et attendre :** À la page 3 appuyez deux fois sur *Retour* : les réglages que vous avez tapés sont toujours là. Changez un réglage et appuyez sur *Quitter* : une question demande s'il faut partir ; répondez Non, puis Oui : rien n'est écrit.

**Renvoyer :** oui/non.

### EV-11. Unités

**Faire et attendre :** Faites le rapport en mètres puis en pieds et en millimètres (les unités du fichier) : la note ajoutée au modèle (`Ajouter une note de texte au modèle`) fait toujours environ 4 m de haut sur le calque `Terrain::Site` ; mesurez-la. Réglez *Unités du rapport* sur Impérial : des degrés Fahrenheit, des pouces, des miles par heure et des pieds apparaissent dans le rapport, et les données JSON restent en unités métriques.

**Renvoyer :** la hauteur mesurée et une capture d'écran du rapport impérial.

### EV-12. Résumé dans le fichier, Annuler

**Faire et attendre :** Avec *Garder un résumé du site dans le fichier Rhino* activé, lancez `TerrainReport`, puis `_What` ou Propriétés du document > Texte utilisateur du document : les clés `Terra.Env.Summary` et `Terra.Site.TimeZone` existent. Lancez `TerrainSun` : le fuseau horaire qu'il utilise est celui du rapport. `Undo` retire les clés (et la note, s'il y en a une).

**Renvoyer :** oui/non.

### EV-13. Le rapport de vérification de la construction

**Faire et attendre :** Construisez un terrain (`TerrainTutorial` suffit), puis lancez `TerrainReport` et appuyez sur *Ouvrir à la place le rapport de vérification de la dernière construction du terrain* : le rapport de vérification s'ouvre comme avant. Dans un script (`-TerrainReport`) la liste d'options propose *Report* et *BuildReport*.

**Renvoyer :** oui/non.

### EV-14. Français

**Faire et attendre :** Démarrez Rhino en français. La fenêtre, ses boutons (*Retour*, *Quitter*, *Établir le rapport*), le texte de consentement, les invites de la ligne de commande et le rapport (faites-le avec l'interface française) sont tous en français, avec la virgule décimale ; les noms d'options tapés sur la ligne de commande fonctionnent toujours en anglais.

**Renvoyer :** une capture d'écran de la fenêtre française et les premières lignes du rapport français.

### EV-15. Utilisation par script

**Faire et attendre :** Dans un script (`-TerrainReport` par `RunScript` ou `rs.Command` de Python) la fenêtre n'apparaît pas : vous obtenez la liste d'actions puis un menu des réglages ; Entrée fait le rapport avec les réglages enregistrés. Le rapport n'est pas ouvert dans le navigateur.

**Renvoyer :** oui/non.

### EV-16. Recherche dans les réglages

**Faire et attendre :** Ouvrez la liste des réglages ou *Plus de réglages* à la page 3 et cherchez `consent`, `soil`, `météo`, `earthquake` : les réglages `Env.*` sont trouvés, chacun avec une aide en anglais et en français ; `TerrainSet Env.PrivacyDecimals=9` est refusé avec la plage 0 à 4. Un préréglage que vous enregistrez (`TerrainStylePreset` ou la liste des préréglages) ne contient ni `Env.OnlineConsent` ni le lieu.

**Renvoyer :** oui/non.

### EV-17. La ligne de commande

**Faire et attendre :** Dans un terminal ouvert dans le dossier hors ligne décompressé (Windows : `terra` est `terra.exe` ou `terra.cmd` ; Mac : `./terra` ; voir CO-4 pour le Runtime .NET 8 qu'ils peuvent demander) : `terra env --lat 52.09 --lon 5.12` affiche un rapport texte avec des messages E1050 et le code de sortie 3 (rien n'est autorisé) ; `terra env --lat 52.09 --lon 5.12 --online --out report` écrit les fichiers ; `terra env providers` liste les services et le texte de consentement ; `terra env cache --clear` vide les copies enregistrées.

**Renvoyer :** la sortie et les codes de sortie.

### EV-18. Les graphiques

**Faire et attendre :** Ouvrez le rapport HTML dans un navigateur en mode sombre et imprimez-le : le diagramme climatique et la rose des vents sont lisibles dans les deux, la page tient à la largeur d'un téléphone, rien n'est chargé depuis internet (ouvrez le panneau réseau du navigateur).

**Renvoyer :** une capture d'écran de la page en mode sombre.

## Images et scènes : `TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView` (RN)

Environ 60 minutes.

La couche Rhino de ce module n'a jamais été exécutée : elle a été compilée avec RhinoCommon 8.0.23304.9001 et tout ce qu'elle décide est testé sans Rhino. Utilisez un fichier vide en mètres sauf si une étape dit autre chose. Pour un modèle, lancez `TerrainTutorial` (ou construisez un terrain quelconque avec `Terrain`), et dessinez dessus une boîte de 12 m x 9 m x 8 m avec `Box` (coins (0,0,0) et (12,9,8) si le terrain est plat). Les images vont dans le dossier `TerrainBuilder-render` à côté du fichier enregistré.

### RN-1. La fenêtre s'ouvre et tient

**Faire et attendre :** Tapez `TerrainRenderImage`. Une fenêtre intitulée *Rendu* montre « Étape 1 sur 3 : Lieu et moment » avec les boutons Retour (grisé), Suivant et Quitter. Faites le test petit écran (voir *Avant de commencer* en haut de ce fichier) et relancez-la : la fenêtre entière est à l'écran, le contenu défile, Retour et Quitter restent accessibles à chaque étape. *Quitter* ferme sans rien changer.

**Renvoyer :** une capture d'écran de chaque étape à cette échelle.

### RN-2. Le lieu et le moment sont ceux du soleil

**Faire et attendre :** `EarthAnchorPoint` > Définir, latitude 46,95 N, longitude 7,45 E (Berne). Lancez `TerrainRenderImage` : le lieu dit *Automatique*, la liste des fuseaux montre *Choisir pour moi*, et la ligne sous les commandes se lit comme celle de `TerrainSun` (hauteur du soleil, direction, lever, coucher). Choisissez *Manuel*, latitude -33,05, longitude -71,60 (Valparaíso), date 2026-12-21, appuyez sur *Midi solaire* : le soleil doit être au nord, à environ 80 degrés de hauteur.

**Renvoyer :** les deux lignes de résultat.

### RN-3. Une première image

**Faire et attendre :** Étape 2 : *Une image réaliste du modèle*, Suivant. Étape 3 : Qualité *Brouillon*, largeur 960, vue *Aérienne*. La fenêtre montre « Durée estimée : environ N secondes. La scène compte environ M triangles. » Appuyez sur *Faire l'image*. La ligne de commande montre l'estimation, puis la progression en pour cent, puis « Enregistré ...png ». Le PNG s'ouvre dans votre programme d'images : le terrain, la boîte, un ciel derrière, des ombres.

**Renvoyer :** l'image, l'estimation et le temps réel pris (chronomètre).

### RN-4. L'ombre est là où est le soleil

**Faire et attendre :** Pour Berne, 2026-06-21, 15:00, vue *Dessus* : l'ombre de la boîte tombe vers le côté nord-est (à l'opposé du soleil sud-ouest). Faites maintenant `EarthAnchorPoint` et réglez la direction du nord à 90 degrés ; refaites l'image : l'ombre tourne de 90 degrés avec elle. Passez aussi à Valparaíso le 2026-06-21 à 15:00 : le soleil est au nord-nord-ouest (environ 25 degrés de hauteur) et l'ombre est longue et tombe vers le sud-sud-est.

**Renvoyer :** les trois images et dans quelle direction pointe chaque ombre.

### RN-5. Échap annule

**Faire et attendre :** Lancez une image en qualité *Excellent* de 3840 pixels, appuyez sur Échap après quelques secondes. La ligne de commande dit que le rendu a été annulé, aucun fichier n'est écrit, Rhino reste réactif pendant le travail (vous pouvez orbiter une vue pendant que le pourcentage défile), rien n'a changé dans le document (la liste `Undo` est inchangée).

**Renvoyer :** ce qui s'est passé.

### RN-6. Matériaux

**Faire et attendre :** Sélectionnez la boîte, `TerrainMaterial`, *Brique rouge*. Faites l'image en qualité *Bonne* : des assises de briques, de niveau, d'environ 21 cm de long (comparez avec une ligne de 21,5 cm que vous dessinez à côté du mur) ; le toit d'une seconde boîte avec des *Tuiles en terre cuite* montre des tuiles ; un panneau (`PlanarSrf` sur un rectangle) avec le matériau *Verre* de Rhino est clair et reflète le ciel.

**Renvoyer :** l'image.

### RN-7. Les arbres suivent la date

**Faire et attendre :** `TerrainTree` : un chêne (*Quercus robur*) de 12 m de haut, planté en (30,0,0). Faites l'image le 2026-01-15 à la latitude 47 : l'arbre est nu ; le 2026-07-15 : tout vert ; le 2026-10-25 : couleurs d'automne ; réglez ensuite le lieu à la latitude -33 (Valparaíso) et le 2026-01-15 : tout vert (été austral). L'arbre dans la vue Rhino ne change pas.

**Renvoyer :** les quatre images.

### RN-8. Les personnes

**Faire et attendre :** `TerrainFigure`, un adulte de 35 ans à côté de la porte de la boîte, et `TerrainCrowd` dans une courbe fermée. Ils apparaissent dans l'image avec peau, cheveux et vêtements, debout sur le sol, à la hauteur tapée (comparez avec la hauteur de 1,75 m de la figure dans la vue Rhino).

**Renvoyer :** l'image.

### RN-9. Neige

**Faire et attendre :** Placez Oslo (59,91 N, 10,75 E), 2026-01-15 à midi : le sol, les toits et les arbres sont blancs, les murs ne le sont pas, les personnes non plus. La ligne de commande dit que la neige couvre un certain pour cent du sol. Nairobi (-1,29, 36,82) à la même date : pas de neige. Désactivez *Afficher la neige* à Oslo : pas de neige.

**Renvoyer :** les trois images.

### RN-10. Nuit et crépuscule

**Faire et attendre :** Oslo 2026-12-21 à 12:00 donne un soleil très bas et un avertissement (W1087 n'apparaît que quand le soleil est sous l'horizon : essayez 02:00 pour l'avertissement). À 02:00 l'image est sombre mais pas noire. L'heure du coucher (utilisez la lecture *Soleil*) moins 20 minutes donne une lumière chaude.

**Renvoyer :** les images.

### RN-11. Vues

**Faire et attendre :** *La vue Rhino active* avec une vue Perspective ressemble à cette vue ; avec une vue Parallèle (Dessus) c'est une image orthographique à plat ; *Hauteur d'yeux* se place au bord à 1,7 m ; *Panorama* donne une image à 360 degrés (deux fois plus large que haute). Un objectif étroit (`Camera` > longueur focale 100 mm dans la vue) donne une vue étroite.

**Renvoyer :** quatre images.

### RN-12. Unités et décalage

**Faire et attendre :** Refaites RN-3 dans un fichier réglé en millimètres (`Unites`), puis en pieds, avec le modèle mis à la même taille réelle : l'image est la même et les tailles (une personne de 1,75 m à côté de la boîte) sont justes. Dans un fichier dont le terrain est à de grandes coordonnées de carte (x environ 650000, y environ 6860000, comme dans une grille nationale) l'image n'a ni tremblement ni oscillation sur les arêtes.

**Renvoyer :** les images et les unités utilisées.

### RN-13. Objets sélectionnés seulement

**Faire et attendre :** Sélectionnez seulement la boîte et faites l'image : seule la boîte (et le sol jusqu'à l'horizon) apparaît. Masquez le calque du terrain : l'image suit ce qui est visible.

**Renvoyer :** les images.

### RN-14. Autres objets et blocs

**Faire et attendre :** Une `Sphere` rouge avec un matériau Rhino de 50 % de transparence, une polysurface, une extrusion, une boîte SubD et une instance de bloc de la boîte (`Block`, puis `Insert` deux fois avec une rotation) apparaissent tous, dans les couleurs de leurs matériaux, avec les copies du bloc tournées correctement.

**Renvoyer :** l'image.

### RN-15. Un tour de table

**Faire et attendre :** `TerrainRenderAnimation`, *Tour de table*, 12 images, *Brouillon*. Le dossier reçoit `frame_0001.png` à `frame_0012.png`, `frames.csv` et `animation.png` : ouvrez `animation.png` dans un navigateur web : il joue un tour complet. Relancez : le nom du dossier reçoit -2, rien n'est écrasé.

**Renvoyer :** s'il se joue et tourne une fois.

### RN-16. Une année de saisons

**Faire et attendre :** *Une année*, 12 images, les arbres de RN-7 présents, lieu Kyoto (35,01 N, 135,77 E), début 2026-01-01 : nus, puis en bourgeons, verts en été, couleurs en octobre-novembre, nus de nouveau, de la neige en janvier et février seulement si le modèle est assez haut (la ville de Kyoto a rarement de la neige : c'est correct). Puis Valparaíso : la même suite décalée de six mois.

**Renvoyer :** `animation.png` ou six images.

### RN-17. Une journée

**Faire et attendre :** *Une journée*, 12 images à Berne le 2026-06-21 : la première image est le crépuscule, le soleil se lève à l'est (côté droit d'une vue regardant au sud) et se couche à l'ouest ; les ombres tournent et raccourcissent, puis s'allongent. `frames.csv` liste la hauteur du soleil de chaque image. Échap après 5 images : les cinq images et `animation.png` de cinq images restent.

**Renvoyer :** la bande d'images.

### RN-18. Un fichier 3D

**Faire et attendre :** `TerrainExportScene`, *GLB*, puis *glTF*, *USDZ*, *USDA*. Ouvrez le GLB dans n'importe quelle visionneuse glTF (par exemple https://gltf-viewer.donmccurdy.com, ou Blender) : le terrain, la boîte en brique avec ses briques, les arbres, les personnes, la lumière du soleil et la direction des ombres comme dans l'image. Ouvrez l'USDZ sur un iPhone ou un Mac (Quick Look) : il s'ouvre, les matériaux sont là. Ouvrez le glTF dans Blender (*Fichier > Importer > glTF*) : les objets ont la bonne taille (la boîte fait 12 m sur 9 m) et la lampe Soleil pointe comme le soleil.

**Renvoyer :** une capture d'écran de chaque visionneuse et tout message d'erreur.

### RN-19. Simplifier les objets lointains

**Faire et attendre :** Plantez 200 arbres (`TerrainTree` dispersion) et exportez avec *Simplifier les objets lointains dans le fichier* activé et désactivé : le fichier avec l'option activée est nettement plus petit et l'image de la même vue est presque la même.

**Renvoyer :** les deux tailles de fichier.

### RN-20. L'animation dans le fichier

**Faire et attendre :** Exportez un GLB avec *Mettre l'animation dans le fichier* et le tour de table : la visionneuse (par exemple la ligne de temps de Blender ou le menu d'animation de la visionneuse glTF) joue une orbite de caméra ; avec *Une journée* le soleil tourne.

**Renvoyer :** ce qui se joue.

### RN-21. L'aspect en temps réel

**Faire et attendre :** `TerrainLook` pour Berne le 2026-06-21 à 08:00 : le soleil de Rhino bouge (le panneau Soleil montre la date, l'heure, le lieu et le contrôle manuel activé), l'arrière-plan devient un ciel de ce moment, la vue active passe en *Rendu*, la boîte projette une ombre. Choisissez *Lancer de rayons* : la vue passe en Lancer de rayons. `TerrainSun` > *Remettre le soleil de Rhino comme avant* restaure le soleil.

**Renvoyer :** si `Undo` après `TerrainLook` ramène l'arrière-plan et l'éclairage du ciel à ce qu'ils étaient (ce n'est peut-être pas le cas : le ciel est un environnement que vous pouvez changer dans les réglages d'environnement). Si le soleil semble venir de la mauvaise direction de la boussole dans la vue Rendu, renvoyez aussi la direction que vous voyez (par exemple « du sud-ouest ») et le lieu et l'heure que vous avez utilisés.

### RN-22. Niveaux de détail

**Faire et attendre :** `TerrainLodView` dans une vue d'une grande scène : des boîtes apparaissent autour des objets, vertes près, jaunes, orange, rouges loin ; la ligne de commande dit combien d'objets sont à chaque niveau et combien de triangles l'image utiliserait. Appuyez sur Entrée : les boîtes disparaissent et rien n'a changé dans le document.

**Renvoyer :** une capture d'écran et la ligne.

### RN-23. Un gros modèle

**Faire et attendre :** Ouvrez un fichier de 500 000 faces ou plus, lancez `TerrainRenderImage` en *Brouillon* : un message dit que la scène a été simplifiée (W1085) ou avertit de la mémoire (W1098), l'exécution se termine, Rhino reste réactif, la mémoire reste raisonnable. Une scène de plus de 60 millions de triangles est refusée avec E1099 et sans plantage.

**Renvoyer :** les messages, le temps et la mémoire dans le Gestionnaire des tâches de Windows ou le Moniteur d'activité de macOS.

### RN-24. Français

**Faire et attendre :** Passez la langue en français (`TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, *Langue*, *Francais* ; ou le réglage de langue de Rhino et un redémarrage). Lancez `TerrainRenderImage` : chaque étiquette, aide, bouton, estimation, message et le texte de la ligne de commande sont en français (« Étape 1 sur 3 : Lieu et moment », « Retour/Suivant/Quitter », « Durée estimée »).

**Renvoyer :** tout texte anglais que vous trouvez.

### RN-25. Réglages et scripts

**Faire et attendre :** `TerrainSettings`, cherchez *neige*, *snow*, *glb*, *flou* dans sa zone de recherche : les réglages `Render.…` sont listés (survolez-en un pour voir son aide) sous le groupe *Rendu et export* ; `TerrainSet`, puis `Render.Quality=Best` (ou seulement `Render.Quality`, puis `Best` quand on le demande) change la qualité présélectionnée de la prochaine fenêtre. Par script : `-_TerrainRenderImage Action Image Quality Draft Enter` montre le menu d'options (appuyez sur Entrée) et fait l'image sans fenêtre.

**Renvoyer :** ce que vous voyez.

### CO-60. Le fichier d'emprises est un fichier GeoJSON standard

**Faire et attendre :** Avec un terrain construit pour un lieu de votre choix dans n'importe quel pays (par exemple autour d'Utrecht, de Valparaíso, de Nairobi ou de Kyoto), dessinez dessus une courbe fermée et lancez `TerrainFootprint`, sélectionnez la courbe. La commande fonctionne comme en CO-35 (la surface, les hauteurs du sol, le contour sur le calque `Terrain::Footprints`). Ouvrez dans un éditeur de texte le fichier `footprints-<job>.geojson` qu'elle a écrit à côté du fichier enregistré : il doit commencer par `{"type":"FeatureCollection","name":"footprints","sourceCrs":"EPSG:...`, il ne doit y avoir **aucun** membre `"crs"`, et les nombres du premier coin doivent être une longitude et une latitude de votre lieu (pour Utrecht environ `5.1` et `52.09`), pas des mètres. Glissez le fichier dans une visionneuse de carte web (geojson.io, QGIS) : le contour doit tomber sur votre lieu. Relancez `TerrainFootprint` sur la même courbe : le contour dans Rhino est remplacé, pas doublé, et se trouve au même endroit.

**Renvoyer :** les 300 premiers caractères du fichier et si le contour est tombé au bon endroit dans la visionneuse.

### CO-61. `terra.exe` sur un ordinateur qui applique App Control (Windows seulement)

**Faire et attendre :** Sur un ordinateur Windows qui applique App Control for Business (sur Mac ou tout autre ordinateur écrivez PASSÉ : il n'y a pas de dossier équivalent), décompressez le dossier hors ligne, ouvrez un terminal dedans et lancez `terra.exe --version`, puis `terra.exe audit tutorial\Synthetic_UTM35S_metres.tif`. Attendu, si le paquet est signé et que la politique fait confiance à la signature : `terra 1.0.2` et les lignes d'audit. Si le paquet n'est pas signé : Windows refuse `terra.exe` (c'est la politique qui fonctionne, dites-le). Ensuite, qu'il ait démarré ou non, regardez dans `%TEMP%\.net` (sur Mac il n'y a pas un tel dossier) et dans le dossier nommé par la variable d'environnement `DOTNET_BUNDLE_EXTRACT_BASE_DIR` si vous en avez réglé une. `docs/APP_CONTROL.md` (section 6) dit que `terra.exe` n'extrait rien sur le disque, donc aucun dossier `terra` ne doit y apparaître ; `terra package check-folder` l'a lu dans le fichier, cette étape est la seule exécution.

**Renvoyer :** le texte affiché, si Windows a refusé le programme (le message exact), et si un dossier nommé `terra` apparaît sous `%TEMP%\.net` (Windows seulement ; sur Mac écrivez PASSÉ).

### CO-62. Le manuel garde les chapitres des autres bibliothèques ; les choix de hauteurs se lisent honnêtement

**Faire et attendre :** (a) Dans Rhino 8 lancez `TerrainHelp` (ou `TerrainManual`) et ouvrez la page du manuel : outre les chapitres principaux elle a les chapitres des commandes en langage naturel (`TerrainDo`), des personnes, animaux et foules, et du rendu. Le manuel cherche maintenant ces bibliothèques par leur nom au lieu d'ouvrir chaque `Terra.*.dll` du dossier du plug-in, donc un chapitre manquant ici est le résultat à renvoyer. (b) Dans `TerrainSettings` cherchez *hauteurs* : *Signification des hauteurs source* propose *Hauteurs telles que fournies (aucune conversion)* et deux conversions dont les libellés disent que le modèle est choisi selon le lieu (le géoïde mondial EGM96 est intégré, une grille nationale là où il en existe une) ; l'aide dit la même chose et *Grille de conversion des hauteurs* nomme EGM96, le fichier d'une grille nationale proposée pour votre lieu, ou le fichier de votre propre grille. (c) Lancez `TerrainHeights` : la liste *Mode* montre les mêmes trois libellés (pas des mots comme Ign69AsSupplied) en anglais et en français.

**Renvoyer :** oui/non pour les trois chapitres de (a), une capture d'écran de (b), le texte de la ligne de commande de (c).

### CO-63. Le panneau propose la ville, les arbres, les pelouses, le jardin, les personnes, le soleil, le rapport du site, les images, les matériaux et la commande en mots dans deux listes

**Faire et attendre :** Ouvrez le panneau (**Panneaux > Terrain Builder**). Sous les gros boutons trouvez le titre *Que voulez-vous faire ?* avec deux listes déroulantes, *Type de travail* et *Outil*, et un bouton *Lancer*. Ouvrez la première liste : elle contient, dans cet ordre, *Données*, *Construction*, *Inspection*, *Ville (bâtiments)*, *Matériaux et ciel*, *Arbres, pelouses et jardin*, *Personnes et animaux*, *Soleil et ombres*, *Données et rapport du site*, *Images et scènes 3D*, *Sortie*, *Avec des mots*, *Outils*. Choisissez chaque type à son tour : la seconde liste change (par exemple *Ville (bâtiments)* donne *Ville depuis le LiDAR...*, *Mettre à jour la ville...*, *Modifier un bâtiment...*, *Exporter la ville...*, *Rapport de la ville*) et la phrase sous les listes change pour dire ce que fait l'outil choisi et nommer sa commande. Appuyez sur *Lancer* pour : *Ville depuis le LiDAR...* (`TerrainCity` démarre), *Ajouter un arbre...* (`TerrainTree`), *Ajouter une pelouse...* (`TerrainLawn`), *Planifier un jardin...* (`TerrainGarden`), *Ajouter une personne ou un animal...* (`TerrainFigure`), *Placer le soleil...* (`TerrainSun`), *Rapport du site...* (`TerrainReport`), *Faire une image...* (`TerrainRenderImage`), *Matériaux...* (`TerrainMaterial`), *Dites-le avec des mots...* (`TerrainDo`) ; annulez chacune avec Échap. Ouvrez aussi la section repliée *Plus d'outils* : chaque type de travail y est un titre avec ses boutons. Dans un Rhino anglais chaque nom et chaque phrase est en anglais (*City (buildings)*, *Trees, lawns and garden*, *People and animals*, *Sun and shadows*, *Site data and report*, *Pictures and 3D scenes*, *In words*). Rendez le panneau étroit et l'écran 1366 x 768 à 150 % : les listes et le bouton restent utilisables et le panneau défile.

**Renvoyer :** une capture d'écran des deux listes ouvertes pour *Ville (bâtiments)* et pour *Images et scènes 3D*, et pour chaque *Lancer* ci-dessus oui/non (la bonne commande a-t-elle démarré ?) ; une capture d'écran du panneau en anglais.

### CO-64. La carte de fin de l'assistant : ajouter à votre terrain, et Retour et Quitter dans chaque fenêtre d'une page

**Faire et attendre :** (a) Construisez un petit terrain avec l'assistant (`Terrain`). Quand la carte de résultat apparaît, trouvez le titre *Ajouter à votre terrain* avec les deux mêmes listes, limitées à *Ville (bâtiments)*, *Matériaux et ciel*, *Arbres, pelouses et jardin*, *Personnes et animaux*, *Soleil et ombres*, *Données et rapport du site*, *Images et scènes 3D*, *Sortie* et *Avec des mots*. Choisissez *Soleil et ombres* puis *Placer le soleil...* et appuyez sur *Lancer* : la carte se ferme et `TerrainSun` démarre. Construisez de nouveau, et appuyez sur *Retour* sur la carte : l'assistant s'ouvre de nouveau avec vos réglages ; appuyez sur *Quitter*, ou Échap, sur la carte : elle se ferme. À 1366 x 768 et 150 % la carte défile (elle a une barre de défilement) et ses boutons *Retour* et *Quitter* restent en vue. (b) Dans l'assistant ouvrez *Afficher tous les réglages en liste* : la fenêtre a *Retour* et *Quitter* (et pas *Fermer*) ; *Retour* revient à l'assistant avec vos changements gardés, *Quitter* la ferme puis pose la question habituelle du *Quitter* propre à l'assistant quand quelque chose a changé. (c) Lancez `TerrainSettings` (tapé) : *Retour* et *Quitter* terminent tous deux la commande ; *Préréglages, journal, taille du texte et langue...* ouvre toujours le menu d'options. (d) Dans l'assistant appuyez sur *Chercher des données pour mon lieu* : la fenêtre a *Retour*, *Quitter* et *Afficher les données de ce lieu* ; *Retour* revient à l'assistant, *Quitter* quitte l'assistant. (e) Ouvrez l'éditeur de palette de couleurs (`TerrainRampEditor`, ou le crayon du réglage *Palette de couleurs*) : *Retour* le ferme sans changer la palette, *Quitter* aussi (et, dans l'assistant, quitte l'assistant), *OK* garde la palette. (f) Lancez `TerrainMaterial`, choisissez *Window* sur la ligne de commande : la fenêtre a *Retour* et *Quitter* sur les deux pages (*Matériau* et *Ciel*) ; *Retour* revient à la ligne de commande où l'on choisit les surfaces (les options que vous avez réglées sont gardées), *Quitter* termine la commande.

**Renvoyer :** une capture d'écran de la carte avec les deux listes et de ses boutons à 1366 x 768 / 150 % ; pour (a) à (f) ce qu'ont fait *Retour* et *Quitter*, en une ligne chacun.

### CO-65. Dites-le avec des mots : le terrain lui-même, et les valeurs qui étaient abandonnées

**Faire et attendre :** Lancez `TerrainDo` dans chaque langue et tapez les phrases ci-dessous ; chacune montre un plan (rien ne change avant que vous confirmiez). (a) `build the terrain with a vertical exaggeration of 2 as a surface only` : le plan dit qu'il règle l'exagération et le solide désactivé, puis lance `TerrainBuild` ; après Appliquer, `TerrainSettings` montre *Exagérer le relief (fois)* à 2 et *Fabriquer un solide fermé (bloc)* désactivé. (b) `draw contour lines every 5 m` : après Appliquer `TerrainContours` démarre et sa question contient déjà 5 (une décimale comme *25 cm* arrive en 0.25 : dites ce que Rhino a montré). (c) *export the terrain as STL* puis *export the terrain* : la première lance `TerrainExport` avec `stl` déjà tapé et continue en demandant les unités et le nom du fichier ; la seconde demande d'abord *Dans quel format ?*. (d) `hide the contours`, `show the contours`, `hide the trees`, `show all layers` : les calques de Terrain Builder de ces noms s'éteignent et s'allument ; `hide everything` demande à la place quels calques ; un Annuler du plan ramène ce qu'un masquage a changé. (e) `set the exaggeration to 3`, `turn the solid off`, `use a shell base` : rien ne démarre ; les réglages sont enregistrés (voir `TerrainSettings`). (f) `render an image at 1920 x 1080 in draft quality at 5 pm in Kyoto` : `TerrainRenderImage` s'ouvre avec la largeur 1920, la hauteur 1080, la qualité Brouillon, l'heure 17:00 et le lieu de Kyoto déjà dans la fenêtre. (g) `give me the site report in imperial units for Nairobi` : `TerrainReport` s'ouvre avec les unités impériales et le lieu de Nairobi, et demande toujours avant d'utiliser le réseau. (h) `design a garden for pollinators in rows with 12 plants` : `TerrainGarden` s'ouvre avec ces choix déjà faits. (i) `undo the terrain build` et *redo* : l'Annuler et le Rétablir propres de Rhino s'exécutent. (j) `do not build the terrain` et `set the exaggeration to minus 2` : rien ne se passe ; la seconde demande une valeur positive. Dites les mêmes choses en français (`construis le terrain avec une exagération verticale de 2`, `trace les courbes de niveau tous les 5 m`, `cache les courbes de niveau`, `fais un rendu à 17 h à Kyoto`...). Chaque plan, question et message est dans la langue de votre phrase.

**Renvoyer :** pour chacun de (a) à (j) le texte du plan et ce qui s'est passé après Appliquer, et pour (b), (c) et (f) une capture d'écran de la ligne de commande ou de la fenêtre.

### CO-66. `TerrainManual` ouvre le manuel

**Faire et attendre :** Tapez `TerrainManual` : elle demande un sujet exactement comme `TerrainHelp` (appuyez sur Entrée pour le début du manuel) et ouvre le manuel dans le navigateur, dans la langue de Rhino. Tapez `TerrainManual` puis un sujet comme `panel` : le manuel s'ouvre à ce chapitre. `TerrainHelp` fonctionne toujours.

**Renvoyer :** oui/non pour chacun, et le texte affiché sur la ligne de commande.

### CO-67. Les données du site récupérées automatiquement après une construction

**Faire et attendre :** (a) Ouvrez `TerrainSettings`, cherchez *Récupérer les données du site automatiquement* : le réglage est **désactivé**, et *Autoriser Internet pour les données du site* est désactivé lui aussi. Construisez un terrain quelconque (n'importe quel lieu de votre choix). Rien ne passe sur le réseau et aucun rapport de site n'apparaît. (b) Activez *Récupérer les données du site automatiquement* (dans les réglages, dans la carte de données de l'assistant, ou dans la fenêtre de `TerrainReport`). Construisez de nouveau : **une** fenêtre demande, dans votre langue, s'il faut récupérer les données du site après chaque construction, énumère les services qui sont contactés et dit que seules les coordonnées arrondies sont envoyées ; ses trois réponses sont *Oui* (toujours), *Non* (jamais) et *Annuler* (pas maintenant). Répondez *Oui* : après la construction le rapport de site est écrit à côté du fichier Rhino et la ligne de commande le dit (message I1190) ; le rapport ne s'ouvre que si vous lancez vous-même `TerrainReport`. Construisez de nouveau au même endroit : rien n'est récupéré une seconde fois pendant cette session. (c) Dans `TerrainSettings`, *Récupérer les données du site automatiquement* et *Autoriser Internet pour les données du site* sont maintenant tous deux activés : désactivez le second et construisez : rien n'est récupéré. (d) Activez les deux, cochez *Travailler hors ligne*, construisez : rien n'est récupéré. (e) Dans un fichier sans lieu (pas de point d'ancrage terrestre, un modèle dont le lieu est introuvable), construisez avec le réglage activé : le message W1191 dit que le lieu est inconnu et rien n'est récupéré. (f) Passez Rhino en français et refaites (b) : la fenêtre et les messages sont en français.

**Renvoyer :** ce que disait la fenêtre en (b) et en (f), si (a), (c), (d) et (e) n'ont rien récupéré, les noms des fichiers de rapport, et si la construction elle-même a jamais eu un aspect différent.

### CO-68. L'image vivante : `TerrainRenderLive`

**Faire et attendre :** Ouvrez un modèle dont la vue Rhino est en Perspective. Lancez `TerrainRenderLive`. Une fenêtre s'ouvre à côté de Rhino (elle ne bloque pas Rhino) : une petite image granuleuse apparaît en quelques secondes, puis elle devient plus nette ; la ligne d'état compte les échantillons et dit *Aperçu* tant que l'image est encore réduite. Faites tourner la vue Rhino : l'image recommence depuis la nouvelle vue en une ou deux secondes. Déplacez le curseur *Heure du jour* : la lumière change et l'image recommence. *Pause* arrête le travail et *Reprendre* le continue ; *Enregistrer l'image* écrit un PNG à côté du fichier Rhino et dit où. Changez *Qualité* en *Brouillon* puis en *Meilleur* : l'objectif de la ligne d'état change. Appuyez sur **Échap** dans la fenêtre : elle se ferme ; rouvrez-la et utilisez **Quitter**, puis encore une fois et utilisez **Retour** (il doit revenir à la fenêtre de rendu). Réduisez et agrandissez la fenêtre (jusqu'à 560 x 420) : l'image défile et rien n'est coupé. Passez Rhino en français : tous les textes sont en français. La ligne d'aide doit dire qu'il s'agit d'un rendu progressif sur le processeur, et non d'un moteur temps réel de carte graphique.

**Renvoyer :** le temps entre l'ouverture et la première image puis une image d'aspect propre (votre ordinateur, la taille du modèle), si l'image a recommencé après une rotation de la vue et après le curseur, si Échap, Retour et Quitter l'ont tous fermée, une capture d'écran de la fenêtre.

### CO-69. Une série de lumières par le moteur Terra : `TerrainSunSeries`

**Faire et attendre :** `TerrainSunSeries`, type *Quatre saisons (solstices et équinoxes)*, réglez *Moteur de rendu des images de la série* sur *Le moteur Terra de tracé de chemins (fonctionne sans le moteur de Rhino)*, taille 800 x 450. Sur un ordinateur où le moteur de rendu propre à Rhino n'est pas installé ou pas choisi, cela doit quand même fonctionner. Attendu : la ligne de commande dit que les images sont faites par le moteur Terra avec leur nombre d'échantillons, puis une image par moment (la ligne de progression montre chacune), le dossier contient `series.json`, `series.csv`, la planche-contact et les images ; l'image d'hiver d'un lieu enneigé montre de la neige, le soleil est du côté qui convient à la date et au lieu (vérifiez l'hémisphère sud et l'hémisphère nord), et les arbres suivent la saison. *Échap* pendant une image arrête la série proprement. Avec le réglage sur *Le moteur de rendu de Rhino*, l'ancien comportement est inchangé.

**Renvoyer :** la liste du dossier, une image de deux saisons différentes, le temps par image.

### CO-70. Un clic : `TerrainRealistic`

**Faire et attendre :** Dans un modèle d'un lieu de votre choix (essayez-en un dans l'hémisphère nord et un dans l'hémisphère sud) lancez `TerrainRealistic`. Aucune question n'est posée. Attendu : la ligne de commande donne la date, l'heure et la hauteur du soleil (environ 40 degrés l'après-midi là où le soleil monte aussi haut), la vue Rhino passe au soleil et au ciel de ce moment (comme `TerrainLook`), et la fenêtre de l'image vivante de CO-68 s'ouvre. Dans un lieu polaire pendant la nuit polaire (par exemple 78 degrés nord le 21 décembre), la ligne dit que le soleil ne monte pas assez haut et quelle heure est montrée. `Annuler` ramène le soleil comme après `TerrainLook`.

**Renvoyer :** le texte de la ligne de commande pour deux lieux, une capture d'écran de la fenêtre vivante, si `Annuler` a rétabli le soleil.

### CO-71. La conversion des hauteurs partout : les méthodes du lieu et le téléchargement d'une grille nationale

**Faire et attendre :** (a) Construisez un modèle à partir de `terra-samples/surface-with-buildings/Synthetic_Albers_metres.tif` (une surface inventée qui se trouve en Australie ; pour un lieu à vous aux États-Unis, au Canada, au Royaume-Uni, en Allemagne, au Japon ou dans tout pays que `terra grids list --lon X --lat Y` énumère, c'est pareil) et lancez `TerrainHeights` : la ligne de commande affiche *Méthodes de hauteurs qui couvrent le lieu du modèle*, et l'option *Methode* propose Automatique, EGM96 (intégré, environ 0,5 à 1 m) et la grille nationale du pays avec la précision que donne sa source, avec les mots « nécessite un téléchargement de » et sa taille en Mo. La grille d'un pays voisin ne doit pas figurer. (b) Choisissez la grille nationale avec *Données en ligne* **désactivé** : la commande dit qu'internet est désactivé et ne télécharge rien. Activez *Données en ligne*, choisissez-la de nouveau (pour le plus petit téléchargement, utilisez `terra-samples/surface-with-buildings/Synthetic_UTM35S_metres.tif`, une surface inventée qui se trouve en Afrique du Sud, et sa grille nationale `za_cdngi_sageoid2010.tif`, 0,3 Mo ; les grilles d'Australie font de 3,7 à 58 Mo) : une fenêtre montre le fichier, sa taille et l'hôte `cdn.proj.org` et demande ; *Non* ne télécharge rien ; *Oui* télécharge, dit que la grille est téléchargée et vérifiée, et la méthode indique maintenant « prête (déjà téléchargée) ». (c) Réglez *Signification des hauteurs source* sur la première conversion et construisez : les lignes du résultat nomment la grille (par exemple `us_noaa_g2018u0`) et donnent la plage de N sur la zone ; les hauteurs dans Rhino sont les hauteurs du LiDAR moins N. (d) Dans un lieu sans grille nationale (par exemple la ville chilienne inventée `terra-samples/city-lidar/cl-valparaiso.las` ou la kényane `ke-nairobi.las` ; vérifiez avec `terra grids list --lon X --lat Y`) seules *Automatique* et *EGM96* sont proposées et une construction avec la conversion utilise EGM96 et dit sa précision. (e) La même chose en français.

**Renvoyer :** le texte de la ligne de commande de (a) et (d), si (b) a demandé avant de télécharger, les lignes du résultat de (c) et le fichier que montre `terra grids path` (la grille et sa taille), et tout endroit où la liste avait l'air fausse.

### CO-72. Des données de n'importe quel pays : le fournisseur choisi selon le lieu, et les dalles trouvées automatiquement

**Faire et attendre :** (a) `TerrainDownload` dans un modèle hors de France : il ne dit pas « France métropolitaine » ; il nomme le fournisseur que le lieu a choisi (le registre) ou dit qu'aucun ne couvre le lieu et renvoie vers `TerrainProviders`. Aux Pays-Bas, la liste des fournisseurs de *Chercher des données pour mon lieu* contient « AHN modèle de terrain 0,5 m, dalles (GeoTIFF COG) » et la recherche de ses dalles énumère les dalles de la zone (nom, taille, emprise) sans que vous ouvriez une page web, puis (ne les téléchargez pas : chaque dalle pèse des centaines de Mo) arrêtez-vous à la liste ; pour vérifier le téléchargement lui-même utilisez la petite dalle de AP-9 (environ 25 Mo). (b) Pour un fournisseur qui n'offre qu'un lien (par exemple le portail d'un État allemand), *Chercher des données pour mon lieu* ouvre sa page web, comme avant. `docs/PROVIDER_AUTOMATION.md` dit, pour chaque fournisseur, lequel des deux il est. (c) La même chose en français.

**Renvoyer :** le fournisseur nommé en (a) pour deux pays, les dalles énumérées aux Pays-Bas (noms et tailles), si le téléchargement a écrit des fichiers lisibles, et lesquels des fournisseurs de votre pays vous avez essayés.

### CO-73. Le climat d'une pelouse, d'arbres et d'un jardin vient du lieu, et n'est jamais deviné à partir de la latitude

**Faire et attendre :** (a) Ouvrez un modèle dont Terrain connaît le lieu (un terrain construit à partir de données avec un système de coordonnées, ou le point d'ancrage terrestre du document réglé) à Valparaiso, au Chili, lancez `TerrainLawn`, dessinez un contour fermé et lisez la ligne « Zone climatique lue sur la carte du monde pour ce lieu : Csb » au-dessus du plan dans la fenêtre. Faites de même dans un modèle à Utrecht (Cfb), à Kyoto (Cfa) et à Nairobi : chaque lieu donne sa propre classe, et deux lieux de même latitude (Valparaiso et Sydney) en donnent de différentes. (b) Dans un fichier Rhino sans aucun lieu (fichier neuf, point d'ancrage en 0, 0, aucun terrain construit par Terrain), lancez `TerrainLawn` : la fenêtre demande la latitude ; une fois saisie, le plan dit « Climat inconnu : choisissez une zone climatique ci-dessus (elle est lue sur la carte du monde d'après le lieu, jamais devinée à partir de la latitude) » et n'affiche aucun tableau ; choisissez une zone dans la liste « Zone climatique » et le plan apparaît. Laissez la zone vide et appuyez sur Créer : la ligne de commande dit « Le climat du site n'est pas connu. » avec la correction « Nommez la classe climatique du site ... ». (c) `TerrainTree` avec le contrôle du climat activé, dans le modèle de (b) avec seulement une latitude saisie : aucun avertissement « n'est pas cultivé habituellement dans cette zone climatique » (le climat est inconnu) ; la même plantation dans le modèle d'Utrecht de (a) avec une espèce des tropiques l'affiche. (d) `TerrainGarden` dans le modèle de (b) : le même refus « Le climat du site n'est pas connu. » ; dans le modèle de Valparaiso la ligne du climat nomme Csb. (e) Sélectionnez une pelouse faite lors d'une ancienne session et changez sa hauteur de tonte avec `TerrainFloraEdit` : elle est reconstruite sans question ; faites une pelouse neuve dans le modèle de Valparaiso, enregistrez, rouvrez et modifiez-la : toujours Csb.

**Renvoyer :** les lignes de climat de (a) pour les quatre lieux essayés, le texte du plan de (b) avant et après le choix d'une zone, le texte de ligne de commande des refus de (b) et (d), et si (c) a averti dans le modèle d'Utrecht seulement.

### CO-74. Les commandes de géométrie dérivée parlent français quand Rhino le fait

**Faire et attendre :** (a) Rhino réglé en français, lancez `TerrainContours`, acceptez l'équidistance proposée, puis `TerrainSection` avec une ligne à travers le terrain et `TerrainSectionProbe` sur le terrain : chaque ligne affichée est en français, les nombres ont la virgule décimale (« longueur 80,0 m, montée 7,7 m, descente 7,6 m »), il ne reste ni « Section end », ni « ascent », ni « contour lines », et un pluriel s'accorde avec son nombre (« 1 coupe enregistrée », « 3 coupes enregistrées »). (b) Rhino en anglais, les mêmes commandes affichent le texte anglais comme avant. (c) Dans un terminal ouvert dans le dossier de votre job, `terra contours job.terrajob --lang fr`, `terra spot job.terrajob --lang fr` et `terra profile job.terrajob --from x,y --to x,y --lang fr` (coordonnées dans vos données) affichent du français avec la virgule décimale et « écrit : fichier » pour les fichiers ; `terra materials` sans argument, `terra aoi list` sans job et `terra recent nonsense` affichent chacune leur usage et se terminent par le code 2 (`echo %errorlevel%` sous Windows, `echo $?` ailleurs).

**Renvoyer :** les lignes françaises de (a), un oui/non pour (b), la sortie des trois commandes de (c) et les trois codes de sortie.

### CO-75. L'audit nomme un trou entre dalles, juge un raccord court, et refuse des dalles de deux systèmes de coordonnées avec son propre texte ; un système de coordonnées de la famille Equi7 est accepté

**Faire et attendre :** (a) Ajoutez les deux dalles d'altitude de `terra-samples/tiles-with-a-gap/` (`gap-A.tif` et `gap-B.tif` : la même grille, coupées à un nœud d'écart, la seconde commence deux pas après la fin de la première) et lancez `TerrainAudit` : la règle A-08 liste « Trou entre les dalles gap-A.tif | gap-B.tif : 1 nœud(s) (1,0 m) manquant(s) entre les deux dalles », et A-10 dit « aucune dalle adjacente ; 1 paire(s) de dalles sont séparées par un trou de quelques nœuds ». (b) Les deux dalles de `terra-samples/tiles-with-a-seam/` qui se touchent, `seam-A.tif` et `seam-B-step-3m.tif` (la seconde relevée de 3 m : une falaise au raccord ; 100 nœuds le long du raccord) : A-10 affiche un avertissement « Raccord aberrant ... sur n paires » et la construction est refusée à AC-3 ; `seam-A.tif` avec `seam-B-flat.tif` (la même dalle sans la marche de 3 m) donne A-10 PASS. (c) Les deux dalles de `terra-samples/tiles-in-two-systems/` (EPSG:32631 et EPSG:32632, deux fuseaux UTM) : l'audit bloque avec « Les dalles utilisent des systèmes de coordonnées différents : EPSG:32631 et EPSG:32632 ; reprojetez-les dans un seul système. » et la correction dit quoi faire ; il ne dit plus « Aucun système de coordonnées dans le fichier ». (d) Dans l'assistant, tapez EPSG:27704 (WGS 84 / Equi7 Europe) dans « Système de coordonnées que vous imposez au modèle » pour un lieu en Europe : il est accepté comme système valide (il était « valide, mais non implémenté »), le modèle se construit, et `TerrainProbe` sur un point donne des coordonnées en mètres qui concordent avec `terra crs transform` du même point.

**Renvoyer :** les lignes d'audit de (a) à (c) en anglais et en français, si (b) a été refusé à AC-3, et le message obtenu pour (d).

### CO-76. Le fuseau horaire suit la frontière légale, et un changement d'heure est signalé

**Faire et attendre :** (a) Ouvrez un nouveau modèle, réglez *Lieu de l'étude solaire* sur Manuel dans `TerrainSun` et saisissez, l'un après l'autre, Pékin (39,90 ; 116,40), Delhi (28,61 ; 77,21), Mumbai (19,08 ; 72,88), Chiraz (29,59 ; 52,58) et Austin (30,27 ; -97,74), avec *Fuseau horaire* vide. Attendu : la ligne de commande nomme Asia/Shanghai (UTC+8), Asia/Kolkata (UTC+5:30, pour Delhi comme pour Mumbai), Asia/Tehran (UTC+3:30) et America/Chicago, et **aucun** avertissement de fuseau. (b) Saisissez Raxaul (26,98 ; 84,85), à 3 km du Népal : le fuseau est Asia/Kolkata **avec l'avertissement W1220** (un fuseau avec une autre heure se trouve à quelques kilomètres) et la boîte de dialogue vous laisse saisir le fuseau. (c) Pour un lieu d'Europe, choisissez un jour de changement d'heure, par exemple le 2026-03-29 à 02:30 à Utrecht (52,09 ; 5,12) : la ligne dit que l'heure n'existe pas et laquelle est utilisée (W1223) ; le 2026-10-25 à 02:30 dit qu'elle se produit deux fois et que la première est utilisée (W1224). (d) `TerrainRenderImage` aux mêmes lieux et heures donne les mêmes avertissements, et une image dont les ombres pointent là où est le soleil à cette heure légale.

**Renvoyer :** la ligne de fuseau pour chacun des cinq lieux et pour Raxaul, le texte des deux avertissements de changement d'heure, et tout lieu de votre choix où le fuseau n'est pas le fuseau légal (nommez le lieu et le fuseau attendu).

### CO-77. Le jardin utilise le climat du rapport de site du fichier

**Faire et attendre :** Dans un modèle d'un lieu de votre choix, lancez `TerrainReport` (accès en ligne autorisé, une fois) pour que le fichier contienne un rapport de site. Lancez ensuite `TerrainGarden` pour une plate-bande au même endroit. Attendu : avant le choix des plantes, la ligne de commande dit *Les plantes utilisent le climat du rapport de site enregistré dans ce fichier (lieu, zone de rusticité ...)*, et la zone de rusticité affichée dans la boîte de dialogue est celle du rapport. Lancez `TerrainGarden` dans un fichier **sans** rapport de site : le message *Le climat a été supposé d'après la position ... (une estimation d'après la classe : elle peut se tromper de deux zones)* apparaît (I1079) et une plante trop tendre de deux zones est listée mais marquée comme demandant une protection hivernale, et non écartée. Comparez les deux zones si vous connaissez la vraie zone de rusticité de votre lieu.

**Renvoyer :** les deux messages de la ligne de commande, la zone de rusticité du rapport, la zone de l'estimation et votre idée de la vraie zone du lieu.

### CO-78. Deux scènes exportées dans un même dossier, et la fenêtre en direct laissée ouverte

**Faire et attendre :** (a) Lancez deux fois `TerrainExportScene` dans le même dossier vide, une fois pour un modèle et une fois pour un autre lieu ou une autre heure, en choisissant les deux fois le format glTF et les noms « premier » et « second ». Attendu : le dossier contient `premier.gltf`, `premier.bin`, `premier_textures`, `second.gltf`, `second.bin`, `second_textures` (pas de `scene.bin`), et les deux s'ouvrent dans un visualiseur glTF (Visionneuse 3D de Windows, Blender ou https://gltf-viewer.donmccurdy.com/) avec leur propre géométrie et leurs propres textures. Un nom avec une espace ou un accent (par exemple "Valparaíso 1") fonctionne aussi. (b) Ouvrez `TerrainRenderLive` et laissez-le dix minutes sur une vue en orbitant de temps en temps ; observez la mémoire de Rhino dans le Gestionnaire des tâches de Windows. Attendu : elle reste stable (elle ne croît pas à chaque image).

**Renvoyer :** la liste du dossier de (a), une capture des deux fichiers dans le visualiseur, et la mémoire de Rhino au départ et après dix minutes de (b).
## Étapes pour les fonctions du plan qui n'avaient pas d'étape (CO-80 à CO-86)

Ces sept étapes couvrent les fonctions du plan d'origine (section 6) qui ne se vérifient que dans Rhino et pour lesquelles aucune étape n'existait. Comme toutes les étapes de ce fichier, elles sont exécutées dans Rhino 8 par le propriétaire ; rien de tout cela n'a encore été exécuté.

### CO-80. La carte des dalles de l'assistant : couleurs, une dalle absente, nodata, clic pour inspecter

**Faire et attendre :** Dans un terminal du paquet hors ligne, écrivez 14 dalles inventées : `terra golden golden-tiles --tile-nodes 500` (sous Windows `terra.cmd golden golden-tiles --tile-nodes 500` ; les fichiers sont marqués synthétiques ; une dalle de la disposition 3 x 5 manque et une dalle contient un bloc de nodata). Dans Rhino lancez `Terrain`, ajoutez le dossier `golden-tiles` à la page 1 Vos données puis allez à 2 Votre zone. Attendu : la carte montre chaque dalle comme un rectangle coloré selon sa plage d'altitude, la position manquante dessinée autrement (hachurée ou cernée, pas comme une donnée), la dalle avec nodata signalée, et un clic sur une dalle écrit son nom et ses faits (taille, plage, nombre de nodata) dans la ligne sous la carte. Déplacez et zoomez la carte et dessinez une zone à cheval sur deux dalles.

**Renvoyer :** une capture de la carte après un clic sur la dalle avec nodata, et oui/non pour chacun : couleurs selon l'altitude, la dalle absente dessinée autrement, le nodata signalé, la ligne du clic.

### CO-81. Les nœuds remplis ne sont jamais pris pour des données

**Faire et attendre :** Avec les dalles de CO-80 (écrites par `terra golden` ; l'étape CO-80 dit comment), choisissez une zone qui couvre la dalle au bloc de nodata (l'audit dit laquelle : la ligne « Nodata census »), réglez la règle de nodata sur un remplissage (la règle Nodata de la page Surface : remplissage par interpolation, ou une constante) et construisez. Attendu : la région remplie a une autre couleur (magenta par défaut, `#E000E0`), le calque `Terrain::Filled (not data)` existe, le rapport dit combien de nœuds ont été remplis, et `TerrainVerify` dit toujours VERIFIED (garantie AC-4 : chaque nœud rempli est signalé). Avec la règle Laisser vide la même zone se construit avec un trou et sans calque de nœuds remplis.

**Renvoyer :** une capture du modèle avec la région remplie, la liste des calques, et la ligne AC-4 de `TerrainVerify`.

### CO-82. Objets natifs et leur texte utilisateur

**Faire et attendre :** Après une construction, sélectionnez le terrain, ouvrez Propriétés > Texte utilisateur des attributs. Attendu : les entrées `Terra.JobId`, `Terra.GeometryHash`, `Terra.Verification`, `Terra.Mode`, `Terra.MaxError`, `Terra.Exaggeration` et `Terra.SourceHashes` y sont, avec l'identifiant du travail, l'empreinte de géométrie de 64 caractères, l'état (`VERIFIED`), le mode de surface, la borne d'erreur, l'exagération verticale et les empreintes des sources. Le terrain est un maillage ordinaire (ou un Brep) : déplacez-le, mettez-le à l'échelle, faites-lui `_Explode` ou `_ShrinkWrap` avec les outils propres de Rhino sans aucun message du plug-in, puis annulez.

**Renvoyer :** une capture de la liste du texte utilisateur et oui/non pour « modifié avec les outils propres de Rhino ».

### CO-83. Modifications protégées : une mise à jour ne détruit pas ce que vous avez changé

**Faire et attendre :** Construisez un terrain, puis déplacez à la main un sommet du maillage du terrain (`_PointsOn`, faites glisser un point). Lancez `TerrainUpdate`. Attendu : la ligne de commande dit combien d'objets que vous aviez modifiés à la main ont été conservés (et, si vous avez choisi de les remplacer, lesquels) ; votre maillage modifié est toujours là à côté du nouveau terrain, jamais supprimé en silence. Annuler restaure l'état d'avant la mise à jour en une seule étape.

**Renvoyer :** le texte de la ligne de commande de la mise à jour et une capture du panneau Calques avant et après.

### CO-84. Matériaux et calques Rhino du résultat

**Faire et attendre :** Après une construction ouvrez le panneau Calques et le panneau Matériaux. Attendu : le résultat est sur les calques du schéma de calques (`Terrain::...`), chacun avec une couleur, et les objets du terrain portent un matériau Rhino (les couleurs de la rampe) que vous pouvez changer dans Rhino sans reconstruire. Si le modèle a un calque d'eau, son matériau est de type verre. Lancez `TerrainRecolor` (CO-38) : les couleurs changent et l'attribution du matériau reste.

**Renvoyer :** une capture des panneaux Calques et Matériaux, et oui/non pour le calque d'eau (ou « pas d'eau dans ce modèle »).

### CO-85. Thème clair et sombre

**Faire et attendre :** Passez l'apparence de Rhino en Sombre (Rhino 8 : Outils, Options, Apparence, Couleurs ; ou le mode sombre de Windows / macOS quand Rhino le suit), redémarrez Rhino s'il le demande, et ouvrez `Terrain`, le panneau (Panneaux, Terrain Builder), `TerrainSettings` et la carte de résultat. Attendu : chaque fenêtre suit le thème : texte lisible sur son fond, aucun bloc blanc sur une fenêtre sombre ni texte sombre sur fond sombre, le badge VERIFIED et la carte lisibles. Repassez en Clair et recommencez.

**Renvoyer :** une capture de l'assistant en Sombre et en Clair, et tout texte difficile à lire.

### CO-86. Le travail est enregistré avant chaque construction

**Faire et attendre :** Enregistrez le fichier Rhino (pour qu'il ait un nom), lancez la construction d'une grande zone et appuyez sur Échap après une seconde. Ouvrez le dossier `<nom du fichier>_terrain` à côté du fichier enregistré (pour un fichier non enregistré le dossier temporaire). Attendu : un fichier `last-build.terrajob` s'y trouve, écrit au début de la construction, bien que la construction ait été arrêtée. Ouvrez un terminal et lancez `terra build last-build.terrajob --out check` (sous Windows `terra.cmd`) : il construit le même modèle à partir du travail enregistré.

**Renvoyer :** oui/non pour le fichier, son heure de modification, et la dernière ligne de la sortie de `terra build`.

## Étapes pour les contrôles « partout dans le monde » (CO-90 à CO-92)

Ces trois étapes sont les parties des contrôles « partout dans le monde » que seul Rhino peut montrer ; le reste est réglé par des tests qui tournent sans Rhino. Comme toutes les étapes de ce fichier, vous les exécutez dans Rhino 8 ; rien n'a encore été exécuté ici.

### CO-90. Le mode des hauteurs a des noms neutres, et un ancien travail s'ouvre toujours 

**Faire et attendre :** (a) Lancez `TerrainHeights` : la liste *Mode* montre trois libellés simples (hauteurs telles que fournies ; hauteurs ellipsoïdales vers altitudes au-dessus du géoïde ; altitudes au-dessus du géoïde vers hauteurs ellipsoïdales), en anglais et en français, et aucun mot propre à un pays (pas de « Ign69 »). (b) Dans un terminal, ouvrez un fichier de travail écrit par une version antérieure : `terra-samples/old-job/old-height-mode.terrajob` (écrit par `terra sample`) contient `"Height": { "Mode": "Ign69ToEllipsoidal" }`, l'ancien nom ; lancez `terra build terra-samples/old-job/old-height-mode.terrajob --out check` : il se construit, et le travail que Rhino montre avec `TerrainSettings` a le même mode sélectionné ; enregistrez le travail depuis Rhino et ouvrez le fichier : le mode est écrit `GeoidToEllipsoidal` (ou `EllipsoidalToGeoid`). (c) Dans un modèle à Kyoto, Valparaíso ou Nairobi, réglez le mode sur hauteurs ellipsoïdales vers altitudes au-dessus du géoïde et construisez : le rapport nomme le géoïde mondial EGM96 (ou une grille nationale que vous avez récupérée pour le lieu) et jamais une grille française.

**Renvoyer :** une capture de la liste Mode en anglais et en français, la première ligne de la construction de (b) et le texte du mode du travail enregistré, et la ligne du nom du modèle du rapport pour le lieu essayé en (c).

### CO-91. Un GeoTIFF et un OBJ d'une zone donnée en pieds, et un toit qui ne dépend pas de l'endroit où se trouve le bâtiment 

**Faire et attendre :** (a) Ouvrez `terra-samples/area-in-feet/texas-feet.tif`, une dalle d'altitude inventée en EPSG:2277 (un plan d'État américain compté en pieds américains d'arpentage ; les données sont inventées, le système est réel ; votre propre LiDAR ou grille dans un système en pieds marche de la même façon) ; dans `Terrain`, choisissez une zone en tapant ses limites en pieds (pour l'exemple : X 3110050 à 3110250 et Y 10070050 à 10070250, 200 pieds dans chaque sens), construisez, puis utilisez `TerrainExport` pour écrire ensemble l'OBJ et le GeoTIFF : les deux sont écrits (avant ce tour le GeoTIFF disait « la zone demandée est vide ou hors des données »), le GeoTIFF s'ouvre dans QGIS ou par `_Import` de Rhino au même endroit que le modèle, et sa largeur en mètres est la largeur tapée multipliée par 0,3048 (0,3048006 pour le pied américain d'arpentage) : pour l'exemple, 200 pieds font 60,96 m. (b) Lancez `TerrainCity` deux fois sur `terra-samples/city-lidar/us-austin.las` (des maisons inventées dans un système compté en pieds ; tout fichier LiDAR de ville à vous convient aussi) : les maisons de même sorte et de même taille donnent la même forme de toit à chaque fois et dans toutes les parties de la dalle (toits à deux pentes à deux pentes, toits plats plats) ; aucune maison simple n'est un bloc plat étiqueté « forme de toit non prise en charge (toit en croix ou courbe) » alors que sa voisine de même forme est à deux pentes.

**Renvoyer :** les deux noms de fichier de (a), la largeur en mètres lue dans QGIS (ou dans Rhino) et la largeur tapée, et pour (b) le nombre de bâtiments par forme de toit des deux exécutions.

### CO-92. Le STL d'une surface avec des murs, et le système d'altitudes dans les fichiers 

**Faire et attendre :** (a) Construisez un terrain à partir de `terra-samples/surface-with-buildings/Synthetic_UTM35S_metres.tif` (un modèle numérique de surface avec trois bâtiments inventés qui sortent du sol en marches ; tout MNS de votre pays avec des bâtiments, une carrière ou une falaise convient aussi) et écrivez `TerrainExport` en STL et en OBJ : les deux disent PASS dans le tableau d'aller-retour, et le STL ne se termine plus par « Contrôle d'export échoué : le fichier réimporté diffère de 0,0000xx m ». (b) Construisez un modèle à partir de `terra-samples/heights-in-a-height-system/nap-heights.tif` (une dalle inventée dont les hauteurs sont données dans le système d'altitudes NAP, EPSG:5709 ; toute donnée avec un système d'altitudes donné, comme N2000, NAVD88 ou EGM96, convient aussi), écrivez le GeoTIFF avec `TerrainExport` et ouvrez-le dans QGIS : ses propriétés nomment le système vertical (VerticalCSTypeGeoKey) ou son système composé. (c) Lancez `TerrainCity` sur `terra-samples/city-lidar/nl-utrecht.las` (une ville inventée en EPSG:28992, dont le système d'altitudes est le NAP) et exportez en CityJSON : le `referenceSystem` du fichier est l'adresse composée du système plan et du système d'altitudes ; ouvrez l'IFC dans une visionneuse si vous en avez une : la conversion cartographique donne l'unité du système plan, qui est le pied américain d'arpentage pour un plan d'État en pieds américains.

**Renvoyer :** les lignes d'aller-retour de (a), le système vertical que QGIS montre en (b), et la ligne `referenceSystem` de (c).

## Étapes de l'image vivante, du téléchargement de grille et des calques (CO-93 à CO-95)

Ces trois étapes sont les parties de l'image vivante, du téléchargement de grille et des calques que seul Rhino peut montrer ; le reste est réglé par des tests qui tournent sans Rhino. Comme toutes les étapes de ce fichier, elles sont exécutées dans Rhino 8 par le propriétaire ; rien ici n'a encore été exécuté.

### CO-93. L'image en direct a les bonnes couleurs, est à l'endroit, et ne fige pas Rhino longtemps

**Faire et attendre :** (a) Ouvrez un modèle avec un ciel dégagé (un lieu de votre choix : Utrecht, Valparaíso, Nairobi ou Kyoto), la vue Rhino en Perspective, lancez `TerrainRenderLive` et laissez l'image se stabiliser. Attendu : le ciel est **bleu** et l'herbe ou le terrain a la couleur que montre la même vue dans Rhino (un ciel rouge et une herbe bleue voudraient dire que le rouge et le bleu sont échangés), et l'image n'est **pas à l'envers** : le côté du soleil et l'horizon sont là où la vue Rhino les montre. Cliquez *Enregistrer l'image* et ouvrez le PNG : mêmes couleurs, même sens. (b) La fenêtre étant ouverte, changez quelque chose dans le modèle (déplacez un objet, changez une matière) et observez Rhino : il peut s'arrêter un instant pendant que la scène est relue ; notez combien de secondes, et que l'image repart ensuite. Faites trois changements rapides à la suite : la scène doit être relue une fois, un instant après le dernier changement, et non trois fois. (c) Ouvrez un second document Rhino et modifiez-le pendant que la fenêtre en direct du premier reste ouverte : l'image du premier ne doit **pas** repartir. (d) Cliquez *Enregistrer l'image* plusieurs fois pendant que vous tournez la vue : rien ne doit s'arrêter ni afficher d'erreur. Fermez la fenêtre avec Échap pendant qu'un passage tourne : Rhino reste réactif et aucune erreur n'apparaît.

**Renvoyer :** oui/non pour le ciel bleu et le bon sens (une capture de la fenêtre à côté de la vue Rhino), le nombre de secondes pendant lesquelles Rhino s'est arrêté en (b) pour un modèle de votre taille (dites combien d'objets et quelle taille de terrain), oui/non pour (c), et tout message apparu en (d).

### CO-94. Le téléchargement d'une grille de hauteurs peut être annulé, montre sa progression, et un lieu près d'une frontière reçoit le bon modèle de hauteurs

**Faire et attendre :** (a) Dans `TerrainHeights`, ouvrez le modèle d'un lieu pour lequel une grille nationale est listée (option Méthode ; par exemple un lieu au Japon, au Mexique, en Afrique du Sud ou aux Pays-Bas) et choisissez une grille qui indique *nécessite un téléchargement*. Répondez *Oui* à la question. Attendu : la ligne de commande affiche « Téléchargement de la grille ... : x sur y Mo (Échap annule) » et les nombres augmentent ; appuyez sur **Échap** : le téléchargement s'arrête avec « Le téléchargement de la grille ... a été annulé ; rien n'a été conservé », Rhino reste réactif et aucun demi-fichier ne reste dans le dossier des grilles (dossier du réglage des grilles, aucun fichier finissant par `.part`). Relancez-le et laissez-le finir : « La grille ... est téléchargée et vérifiée. » (b) Coupez le réseau de Windows (mode avion) et lancez un téléchargement : la réponse doit être un message qui nomme la cause (pas de réponse du serveur, E1261 ou l'erreur de téléchargement), jamais une fenêtre d'erreur de Rhino. (c) Pour deux lieux de part et d'autre d'une frontière qui n'est **pas** celle de votre pays (par exemple Genève et le côté français du lac, Bâle et Mulhouse, Kehl et Strasbourg, Luxembourg et Thionville, Irun et Hendaye), lancez `TerrainHeights` sur un modèle de chacun et lisez la liste des méthodes : le quasi-géoïde français RAF20 n'est listé **que** du côté français, l'autre côté liste le géoïde mondial EGM96 et la grille de son propre pays (à télécharger). (d) Avec un fichier de grille de hauteurs à vous qui ne nomme pas son système (un `.gtx` ou une grille texte quelconque), donnez-le dans le réglage de la grille pour un modèle dont les données n'indiquent aucun système de hauteurs, construisez : le rapport dit *système vertical inconnu* et ne nomme **jamais** IGN69 ni un autre système national.

**Renvoyer :** les lignes de la ligne de commande de (a) avec les nombres affichés, oui/non pour Échap, Rhino réactif et aucun fichier `.part` restant, le message de (b), la première méthode listée pour les deux côtés de la frontière essayée en (c), et la ligne du rapport de (d).

### CO-95. Masquer le calque courant dit pourquoi, et *Retour* puis *Construire* à nouveau

**Faire et attendre :** (a) Rendez courant un calque de Terrain Builder dans le panneau des calques (cliquez dessus, par exemple `Terrain::Contours`), puis lancez `TerrainDo` et tapez « masque les courbes de niveau » (ou « hide the contours » en anglais). Attendu : la réponse dit combien de calques ont été masqués et **nomme** le calque qui n'a pas été masqué parce qu'il est le calque courant, et vous dit de rendre d'abord un autre calque courant. Rendez un autre calque courant et recommencez : les courbes de niveau sont masquées et la réponse ne liste aucun calque ignoré. (b) Lancez `Terrain`, allez à la dernière page et cliquez *Construire*, puis utilisez *Retour* pour revenir à la première page, ne changez rien et *Construire* à nouveau. Attendu : dites si la seconde construction **remplace** le premier terrain ou laisse **deux** terrains l'un sur l'autre, et si un seul `Annuler` en retire exactement un.

**Renvoyer :** la ligne de réponse de (a) avec le nom du calque, et pour (b) le nombre d'objets terrain dans le fichier après la seconde construction et après un `Annuler`.

## Étapes du paquet téléchargé et des questions d'installation (CO-96 à CO-97)

Ces deux étapes ne concernent que Rhino et Windows : aucun test du projet ne peut les montrer.

### CO-96. Ce que Windows dit du zip téléchargé, ce que change Débloquer, et les sommes de contrôle

**Faire et attendre :** Sur un ordinateur Windows, téléchargez le zip hors ligne avec un navigateur (ou prenez-le dans un courriel ou un chat ; pas depuis une clé USB, qui ne laisse aucune marque). Ne l'ouvrez pas encore. (a) Clic droit sur le zip > *Propriétés* > *Général* : y a-t-il une ligne **Sécurité : Ce fichier provient d'un autre ordinateur et a pu être bloqué...** avec une case **Débloquer** ? (b) Dans PowerShell, dans le dossier du zip : `Get-Item .\<nom du zip> -Stream *` (y a-t-il un flux `Zone.Identifier` ?), puis `Get-FileHash -Algorithm SHA256 .\<nom du zip>` et, dans une Invite de commandes, `certutil -hashfile <nom du zip> SHA256` : les deux donnent-ils le nombre écrit pour ce zip dans `SHA256SUMS` ? (c) Faites une deuxième copie du zip. Pour la première copie, cochez **Débloquer** si la case existe, appuyez sur *OK*, puis clic droit > *Extraire tout* dans un dossier `B`. Pour la deuxième copie ne débloquez *pas* : extrayez dans un dossier `A`. (d) Ouvrez une Invite de commandes dans `A` et lancez `terra.exe --version` : quelque chose apparaît-il avant la version (un *Avertissement de sécurité*, une fenêtre bleue *Windows a protégé votre ordinateur*, un message disant que le programme a été bloqué), et que disent les boutons ? Faites de même dans `B` : qu'est-ce qui change ? (e) Dans chaque dossier lancez `terra.exe package check-folder .` : la dernière ligne doit dire *complete, every file matches SHA256SUMS.txt* (il affiche aussi la somme de contrôle de `SHA256SUMS.txt` : correspond-elle à la ligne qui finit par `/SHA256SUMS.txt` dans le `SHA256SUMS` de la version ?). (f) Installez le plug-in depuis `A` puis depuis `B` (étape CO-4 ou `_PlugInManager`) : Rhino charge-t-il les deux ? L'un échoue-t-il avec un message d'accès ? Si le paquet a été construit signé, lancez `TerrainAbout` et dites combien de fichiers il déclare signés.

**Renvoyer :** pour (a) à (f) oui ou non et le texte exact de chaque fenêtre ou message (une capture d'écran est le mieux), les deux sommes de contrôle de (b) à côté de la ligne de `SHA256SUMS`, les dernières lignes des deux exécutions de `check-folder`, le navigateur utilisé pour le téléchargement, et si le paquet était signé.

### CO-97. Deux questions d'installation : un fichier `.yak` pris sur le disque, et les dossiers `net7.0` et `net8.0` avec une seule identité de plug-in

**Faire et attendre :** (a) Rhino fermé, lancez `yak install` avec le chemin du fichier `.yak` (les commandes sont à l'étape CO-2) : Yak accepte-t-il un fichier de paquet qui est dans un dossier ? Copiez ce qu'il affiche. S'il refuse, dites-le et utilisez le `.rhi` (CO-3) ou `terra package install` (CO-4) à la place ; ce refus est un résultat, pas un échec de votre part. (b) Après une installation par l'une des trois voies, démarrez Rhino et ouvrez `_PlugInManager` : combien d'entrées s'appellent Terrain Builder, une ou deux ? Sélectionnez-en une et notez le chemin du fichier qu'elle montre (un dossier `net48`, `net7.0` ou `net8.0` ?). Regardez l'historique des commandes de Rhino juste après le démarrage : y a-t-il un message comme « ID already in use », « plug-in already loaded » ou un avertissement de doublon ? Puis lancez `TerrainAbout` et notez l'environnement d'exécution qu'il affiche. (c) Recommencez (b) après une installation par une deuxième voie, la première ayant été retirée (`terra package uninstall`, ou *Supprimer* dans `_PlugInManager`).

**Renvoyer :** le texte affiché par Yak en (a), le nombre d'entrées et le chemin du fichier en (b), le texte de tout message, la ligne de `TerrainAbout` avec l'environnement d'exécution, et laquelle des trois voies d'installation vous avez utilisée pour chaque résultat.


## Étapes pour la liste des données et le choix du système de coordonnées (CO-98 à CO-100)

Ces trois étapes sont les parties de la liste des données que seul Rhino peut montrer : la fenêtre, les boîtes de dialogue de fichiers, la vitesse sur un gros dossier. Les décisions qui les fondent sont réglées par des tests sans Rhino. Comme toutes les étapes de ce fichier, elles sont faites dans Rhino 8 par le propriétaire ; rien n'a encore été exécuté. Utilisez des fichiers de vos propres livraisons : le dossier de couches de carte du premier rapport et des fichiers LAS ou LAZ d'une livraison LiDAR.

### CO-98. Chaque fichier ajouté a une ligne, et les couches de carte le disent au lieu de « inutilisable »

**Faire et attendre :** (a) Lancez `Terrain`, page « Démarrage rapide », « Ajouter un dossier... » et choisissez un dossier qui ne contient que des couches de carte (DXF de contours de dalles, parcelles...). Attendu : la ligne de progression dit « Lecture de N fichiers... », puis une ligne par fichier, « Ignoré : une couche de carte de contours de polygones (...), pas des altitudes », et la phrase « Aucune donnée d'altitude ou LiDAR dans ces N fichiers. Ce sont des couches de carte. » avec le bouton « Chercher des données pour mon lieu... ». (b) « Détails du contrôle » n'est pas vide ; un clic sur une ligne l'explique. (c) Ajoutez un dossier de livraison mixte (index de dalles, shapefile, notes, rapport) : les chiffres de la phrase égalent le nombre de lignes. (d) Ajoutez un fichier de nuage de points coupé en deux : sa ligne dit « Illisible : » avec une phrase et que faire. (e) Rajoutez le même dossier : aucune ligne en double. (f) « Ajouter des fichiers... » avec trois fichiers : « Lecture de 3 fichiers... » tout de suite.

**Renvoyer :** une capture de la page après (a), une des détails de (b), la phrase de (c) avec le nombre de lignes, la ligne du fichier abîmé de (d), oui/non pour (e) et (f).

### CO-99. Un nuage de points sans système de coordonnées : le choisir, ou se le faire proposer, et l'unité des altitudes

**Faire et attendre :** (a) Ajoutez un fichier LAZ/LAS sans système de coordonnées : sa ligne dit « Il faut un système de coordonnées ». (b) Tapez un lieu dans la zone « Où ? », puis « Choisir le système de coordonnées... » et « Proposer d'après les données » : cinq systèmes au plus, avec leur unité, les plus proches d'abord, présentés comme des **propositions** ; rien n'est appliqué avant « Utiliser ce système ». Le bon est-il parmi les cinq ? (c) Cherchez par nom (État, pays, `UTM 19N`). (d) « Dans quoi les altitudes sont-elles comptées ? » : par défaut la même unité que le système horizontal ; choisissez une autre unité puis « Utiliser ce système » : la ligne devient « OK ... (indiqué par vous) », l'audit montre « Système assumé » et « Unité des altitudes indiquée par vous ». (e) Le rapport nomme le système et l'unité. (f) « Le même pour tous les fichiers ». (g) Enregistrez le job, rouvrez : le choix est conservé.

**Renvoyer :** une capture du choix après « Proposer », les cinq lignes et laquelle était bonne, les lignes de l'audit et du rapport, oui/non pour (f) et (g).

### CO-100. Fichiers de plusieurs systèmes, points jamais classés, arrêt d'une longue lecture

**Faire et attendre :** (a) Ajoutez deux fichiers de systèmes différents : une note le dit, avec le bouton « Garder seulement les fichiers de ce système ». (b) Ajoutez un fichier LAS ou LAZ dont tous les points sont de classe 0 : la ligne dit qu'aucun point n'est classé ; « Corriger » à la ligne A-22 le rend utilisable. (c) Ajoutez un dossier de plusieurs centaines de fichiers : « Lecture de N fichiers... », Rhino reste réactif, **Échap** ou « Annuler » arrête en une seconde environ. (d) Ajoutez un fichier LAS dont l'en-tête n'indique aucune étendue : l'étendue montrée est la vraie, pas 0, 0.

**Renvoyer :** la phrase et le bouton de (a), la ligne de (b) avant et après, le nombre de fichiers de (c), les secondes de pause et d'arrêt, l'étendue de (d).

## Étapes pour les rasters JPEG 2000 (CO-101 à CO-103)

These two steps are for Rhino: the file list in the wizard, the area step on a very large raster, and a model measured against the known size of something real. The texts of these two steps are given in English only.

### CO-101. Un raster d'altitude JPEG 2000 et les fichiers qui l'accompagnent sont listés, et non rejetés

**Faire et attendre :** (a) Run `Terrain`, go to the first page and press the button that adds a folder and choose the folder of the delivery. Expected: one line for the raster that starts with "JPEG 2000 raster, W x H cells, 1 band 16-bit ..." and gives the cell size, the coordinate system, the range of the values, the no-data value and where each fact came from; one line for each file that came with it, each saying "sidecar of NAME (used for ...)"; **no** line that says "cannot be used" for any of them. (b) Open the details of the check (the Review button) and read the rows that start with "JPEG 2000": the raster, the no-data value, the height unit and, if the heights are whole numbers, the warning "Heights are stored as whole ...: the terrain will have ... steps". Compare each fact with what the agency's own page or metadata says. If the unit or the no-data value is not stated anywhere, the row must say so and must not guess. (c) If you have a raster whose values are classes (a land-cover map) in JPEG 2000, add it too: it must say "This raster looks like classes, not heights" and no terrain is built from it.

**Renvoyer :** a screenshot of the file list after (a), the text of the JPEG 2000 rows of (b), what the agency says about the unit and the no-data value, and yes/no for (c) with the line it showed.

### CO-102. Un très grand raster JPEG 2000, d'abord un aperçu, puis seulement la zone choisie, en pleine finesse

**Faire et attendre :** (a) Add a JPEG 2000 raster of billions of cells (a whole state or country at 1 m or finer; a file of several gigabytes). Expected: the first time the check reads an index of the whole file (this can take a minute or more for several gigabytes; note how long) and stops within about a second when you press **Esc**; the second time you add the same file it is instant. The row "JPEG 2000 detail" says the whole raster is read at a lower detail (every second, fourth, eighth ... cell) and asks you to choose an area. Note how long the first reading took. (b) Choose an area of a few hundred metres on the map and press the Review button again: the row now says the area was read at full detail. Press the Build button: Rhino stays usable and the result is verified. (c) Measure the model: the width of the area in Rhino must equal the width you chose, and the height of a known object (a building or a hill whose height you know from a map) must match to within the whole-number step of the data. If the heights were stated in feet, the model is still in the unit of your Rhino file (the audit row on units says what was converted).

**Renvoyer :** the size of the file, the seconds the first reading took and the seconds the second took, whether Esc stopped it, the text of the row "JPEG 2000 detail" before and after the area, the measured width and height of (c) against the known values, and the unit your Rhino file counts in.

### CO-103. La première ouverture d'un très grand raster JPEG 2000 : les secondes de chaque partie, la mémoire et Échap

**Faire et attendre :** (a) Fermez les autres gros programmes pour que la mesure soit juste ; notez la mémoire de l'ordinateur, la mémoire libre (Windows : Gestionnaire des tâches, onglet Performances, Mémoire) et le nombre de cœurs. (b) Rendez la première ouverture vraiment première : supprimez le dossier `TerrainBuilder\jp2index` dans `%LOCALAPPDATA%` (Windows) ou dans le dossier de données locales de l'utilisateur (Mac) ; il ne contient que l'index qui rend la deuxième ouverture rapide. (c) Lancez `Terrain`, appuyez sur *Ajouter des fichiers...*, choisissez le raster JPEG 2000 et lancez un chronomètre en appuyant sur Ouvrir dans la fenêtre de fichiers. Dans la ligne de travail, vous devez voir **Lecture de l'index JPEG 2000 : N %** ; elle monte en trois parties, jusqu'à 4 % environ (le passage sur le fichier), jusqu'à 30 % environ (la somme de contrôle du fichier, qui le lit une fois en entier), puis jusqu'à 100 % (les en-têtes de paquets du fichier). Notez les secondes auxquelles la ligne montre 4 %, 30 % et 100 % pour la première fois, et celles auxquelles le fichier apparaît dans la liste. Pendant ce temps, ouvrez le Gestionnaire des tâches (onglet Détails), trouvez Rhino et notez le plus grand chiffre de « Mémoire » atteint, et son chiffre avant de commencer. (d) Retirez le fichier de la liste et ajoutez-le de nouveau. Quand la ligne montre environ 50 % (dans la dernière partie), appuyez une fois sur **Échap** (ou sur le bouton d'annulation de la ligne de travail). Attendu : la ligne s'arrête en une seconde environ et dit que la lecture est annulée ; notez les secondes entre votre appui et l'arrêt (plus de 3 secondes est un échec à signaler). (e) Ajoutez le fichier une fois de plus et laissez-le finir. Choisissez une zone de quelques centaines de mètres et appuyez sur *Examiner* : la ligne « Lecture de l'index JPEG 2000 : N % » revient (les en-têtes de paquets de tout le fichier sont parcourus une fois pour une zone en pleine finesse) ; notez les secondes jusqu'à la lecture de la zone. Appuyez de nouveau sur *Examiner* avec la même zone : attendu, quelques secondes au plus. Déplacez la zone de quelques kilomètres et appuyez sur *Examiner* : notez les secondes (attendu : à peu près autant que la première zone, pas plus). (f) Si la ligne est remplacée par un message qui dit que le fichier a « N blocs de codage dans une bande  », qu'il faut « Mo de mémoire pour lire ses en-têtes de paquets » et qu'il doit être réécrit avec des précincts, ne recommencez pas : envoyez la phrase, c'est le cas à signaler.

**Renvoyer :** la taille du fichier en Go ; les secondes de (c) à 4 %, à 30 %, à 100 % et jusqu'à l'apparition du fichier dans la liste ; le plus grand chiffre de mémoire de Rhino pendant (c) et son chiffre avant ; les secondes d'arrêt avec Échap en (d) ; les secondes de (e) pour la première zone, la même zone de nouveau et la zone déplacée ; la mémoire, la mémoire libre et le nombre de cœurs de l'ordinateur ; et le texte du message de (f) s'il est apparu.

## Étapes pour le lieu habité le plus proche (CO-104)

Cette étape est la partie de la ligne du lieu habité le plus proche que seul Rhino peut montrer : la ligne de la zone *Où ?* du panneau. Quel lieu est le plus proche, à quelle distance et dans quelle direction est décidé par le code sans Rhino et ses tests ; Rhino n'a pas été lancé pour cela.

### CO-104. Une position que vous tapez reçoit le lieu habité le plus proche

**Faire et attendre :** (a) Open the panel (`TerrainPanel`) and type `42.37, -71.95` in the *Where?* box, press *Go*. Expected: under the "Found" line a line that starts with "Nearest place: " and names a place in Massachusetts with a distance and a direction. (b) Press *Centrer la zone ici*. Expected: a second "Nearest place: " line for the centre of the area. (c) Type `Utrecht, Netherlands`: no "Nearest place" line. (d) Type `0, -140`: "Nearest place: none within 500 km". (e) Run `TerrainLocate`, type `-33.0472, -71.6127`: the command line prints "Nearest place: " with a place of Chile.

**Renvoyer :** the status text of (a), (b), (c) and (d), and the command-line lines of (e).

## Étapes pour l'ajout de fichiers et de dossiers dans l'assistant (CO-105)

Cette étape est la partie de la liste des données que seul Rhino peut montrer : la fenêtre, les boîtes de dialogue de fichiers, Échap et la vitesse sur un gros dossier. Ce que la liste dit de chaque fichier et de chaque erreur est décidé par des tests qui tournent sans Rhino ; la fenêtre de l'assistant a été compilée, pas exécutée.

### CO-105. Ajouter des fichiers et Ajouter un dossier dans l'assistant : ce que dit la liste pour chaque fichier, dossier et erreur

Pourquoi cette étape : la fenêtre de l'assistant n'a jamais tourné dans Rhino ici. Les décisions derrière la liste sont testées sans Rhino ; seul vous pouvez voir la fenêtre.

**Faire et attendre :** (a) Lancez `Terrain` et allez à la première page (Démarrage rapide). Sous les boutons, lisez la ligne grise : elle doit dire que *Ajouter un dossier* lit tous les fichiers du dossier et de tous ses sous-dossiers. (b) Appuyez sur *Ajouter un dossier...* et choisissez un dossier qui contient des fichiers LiDAR ou GeoTIFF dans deux ou trois sous-dossiers. Attendu : *Lecture ...* avec une barre tout de suite ; puis une ligne par fichier avec un état clair (utilisable, demande un système de coordonnées, illisible, ignoré) ; une ligne qui commence par « N fichiers lus dans ... » et dit combien étaient dans le dossier lui-même et combien dans les sous-dossiers ; la phrase au-dessus de la liste compte les mêmes fichiers ; *Détails du contrôle* n'est pas vide et un clic sur une ligne l'explique. (c) Appuyez sur *Ajouter un dossier...* et choisissez un dossier vide. Attendu : une ligne « Le dossier ... ne contient aucun fichier » avec une prochaine étape. (d) Appuyez sur *Ajouter des fichiers...* et choisissez un fichier déjà dans la liste. Attendu : une ligne « ... est déjà dans la liste, il n'a donc pas été ajouté une seconde fois  », et pas de seconde ligne pour ce fichier. (e) Choisissez un dossier de quelques centaines de fichiers. Notez les secondes entre le choix et la liste complète. La fenêtre doit rester utilisable (vous pouvez faire défiler la liste et déplacer la fenêtre pendant qu'elle se remplit). Appuyez sur Échap au milieu. Attendu : ce qui était déjà lu reste dans la liste ; une ligne dit « La lecture de ... a été arrêtée : N fichiers sur M ont été lus » ; les fichiers non vérifiés disent « Non vérifié : vous avez arrêté la vérification » ; ajouter de nouveau le dossier lit le reste. (f) Ajoutez un fichier de 0 octet, un fichier qu'un autre programme a ouvert (copiez-le pendant l'écriture, ou ouvrez-le dans un programme qui le verrouille), et un fichier dont le nom a des accents ou des caractères d'une autre écriture. Attendu : « ce fichier est vide (0 octet)  », « ce fichier est ouvert dans un autre programme  », et le nom affiché tel quel ; chacun avec une prochaine étape et sans texte technique. (g) Ajoutez le fichier de métadonnées d'un raster (par exemple `nom.tif.xml` ou `nom.jp2.xml`) sans le raster. Attendu : la ligne dit avec quel fichier de données il va et que celui-ci n'est pas là.

**Renvoyer :** une capture après (b), après (c), après (d) et après (e) avec Échap ; les secondes de (e) et le nombre de fichiers ; le texte exact des lignes de (f) et (g) ; et, si une ligne était vide, disait seulement « illisible » sans raison, ou montrait du texte technique (un chemin, « Exception  », un code), une capture de cette ligne.

### CO-106. Fichiers de points texte et grilles ASCII : quel système de coordonnées la liste indique, et d'où il vient

Pourquoi cette étape : la fenêtre de l'assistant n'a jamais été lancée dans Rhino ici. Les décisions sont testées sans Rhino ; vous seul pouvez voir la fenêtre et la boîte de choix.

**Faire et attendre :** prenez un petit fichier de points texte (`.csv`, `.xyz` ou `.txt`) et une grille ASCII (`.asc`), avec leur `.prj`. (a) Ajoutez-les à la première page. Chaque ligne doit finir par « (d'après le fichier .prj à côté du fichier) » et nommer le système. (b) Renommez les `.prj`, retirez les fichiers de la liste et ajoutez-les de nouveau. Chaque ligne doit dire « Système de coordonnées inconnu : choisissez-en un » et proposer *Choisir le système de coordonnées...*. Choisissez un système : la ligne doit dire « (choisi par vous) ». (c) Mettez un `.prj` qui contient un autre texte, par exemple le mot « test ». La ligne doit dire que le `.prj` à côté du fichier ne peut pas être lu comme un système de coordonnées, sans texte technique. (d) Avec le bon `.prj` remis en place, utilisez un travail qui nomme déjà un autre système pour le fichier (dans le fichier de travail ou par `Place.Crs`), ou ajoutez les fichiers après *Le même pour tous les fichiers* avec un autre système. Si une remarque « vous avez choisi ... » apparaît, elle doit apparaître une seule fois sur la ligne et dire quoi faire.

**Renvoyer :** une capture après (a), (b) et (c), et le texte exact de la ligne de (d) si une remarque est apparue.

### CO-107. Effets d'image : flou de mise au point, balance des blancs, halo, coins sombres, brouillard et nuages

Pourquoi cette étape : ces effets n'ont été vérifiés que sur des images faites sans Rhino. La fenêtre et les boîtes de dialogue de Rhino n'ont jamais tourné ici.

**Faire et attendre :** ouvrez un modèle avec un terrain, quelques bâtiments et des arbres, réglez une vue en perspective qui montre du ciel, et lancez *TerrainRenderImage* en qualité brouillon. Dans les réglages supplémentaires, cherchez *Distance de mise au point (m)*, *Balance des blancs (K)*, *Halo autour des fortes lumières*, *Coins assombris*, *Visibilité dans le brouillard (m)* et *Nuages dessinés*. (a) Tout à 0 : l'image est comme avant. (b) *Nuages dessinés* à 0,5 : des nuages séparés dans le ciel. (c) *Visibilité dans le brouillard* d'environ trois fois la taille du modèle : le lointain s'estompe, le proche reste net. (d) *Balance des blancs* à 3000, puis à 10000 : plus bleu, puis plus chaud. (e) *Coins assombris* à 0,4 et *Halo autour des fortes lumières* à 0,4 avec *Luminosité* +1. (f) Une *Taille de l'objectif pour le flou* au-dessus de 0 avec une *Distance de mise au point* égale à la distance d'un bâtiment : ce bâtiment est net, les autres non. (g) Lancez `TerrainRenderLive` et changez l'un de ces réglages : l'image suit.

**Renvoyer :** les images de (a) à (f), et tout réglage absent de la boîte de dialogue ou sans effet.

### CO-108. Images panorama, cube et parcours faites par la ligne de commande

Pourquoi cette étape : ces fichiers sont faits par la ligne de commande, pas dans Rhino. Cette étape dit seulement quoi regarder à côté de Rhino ; les images ont été vérifiées sans Rhino.

**Faire et attendre :** (a) Ouvrez `panorama.png` (fait par `terra render panorama`) dans une visionneuse à 360 degrés, ou plaquez-le sur une sphère dans Rhino et regardez depuis le milieu : aucune ligne visible juste derrière vous, l'horizon est droit. (b) Posez les six fichiers `cube_*.png` à l'intérieur d'une boîte dans Rhino : les arêtes se rejoignent, le haut et le bas sont dans le bon sens. (c) Ouvrez `walkthrough.gif` (fait par `terra render walkthrough`) dans un navigateur : il tourne en boucle, la caméra bouge sans à-coups, sans scintillement de couleurs.

**Renvoyer :** une capture de (a), (b) et (c), et toute arête ou couture visible.

### CO-109. Images stéréo et reflet d'objectif regardés par une personne

Pourquoi cette étape : ces images sont faites par la ligne de commande et n'ont été comparées que pixel par pixel. Personne ne les a regardées dans un casque.

**Faire et attendre :** (a) Faites une image côte à côte avec `terra render image --view street --stereo` (avec votre lieu) et ouvrez-la dans une visionneuse stéréo d'un casque, réglée sur côte à côte : les objets proches sont devant les objets lointains, pas de vision double sur le sujet principal, la gauche et la droite ne sont pas inversées. (b) Faites `terra render panorama --stereo` et ouvrez-le comme une image à 360 degrés, une image au-dessus de l'autre : le relief est bon vers l'avant ; notez ce qu'il donne sur les côtés et derrière (faible sur les côtés et inversé derrière, c'est attendu). (c) Tournez la vue vers un soleil bas et ajoutez `--flare` : des traits et des taches rondes apparaissent autour du soleil ; tournez-vous à l'opposé : il n'y en a plus.

**Renvoyer :** ce que vous avez vu pour (a), (b) et (c), le casque ou la visionneuse utilisés, et une capture de (c).

### CO-110. Ombres des nuages sur le sol et étoiles la nuit

Pourquoi cette étape : ces effets n'ont été vérifiés que sur des images faites sans Rhino. La fenêtre et les boîtes de dialogue de Rhino n'ont jamais tourné ici.

**Faire et attendre :** ouvrez un modèle avec un grand terrain (plusieurs centaines de mètres ou plus) et quelques bâtiments, réglez une vue en perspective qui montre le sol et du ciel, et lancez `TerrainRenderImage` en qualité brouillon. (a) Choisissez un *Jour de l'étude* en été et une *Heure de la journée* de 12:00. Faites une image avec *Nuages dessinés* à 0 et une à 0,5 (sous *Autres réglages*). Avec les nuages, des parties du sol peuvent être à l'ombre. Les taches font des centaines de mètres : si tout le modèle a le même aspect, essayez d'autres valeurs de *Graine aléatoire*. (b) Choisissez une *Heure de la journée* de 23:00, avec *Nuages dessinés* à 0 et *Nuages* à 0 : de petits points lumineux apparaissent dans le ciel sombre. (c) Réglez *Nuages* à 1 : aucun point lumineux.

**Renvoyer :** les images de (a), (b) et (c), et dites si les points lumineux ressemblent à du bruit ou si une ombre a un bord dur ou étrange.
