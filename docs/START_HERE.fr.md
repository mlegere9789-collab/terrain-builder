# Terrain Builder : COMMENCER ICI

Voici le guide facile pour quelqu'un qui n'a jamais utilisé Terrain Builder, et qui n'a peut-être jamais utilisé de logiciel de cartes. Il dit ce qu'est le plug-in, comment l'installer dans Rhino 8, que faire pendant les dix premières minutes et où regarder quand quelque chose ne marche pas. La version anglaise est dans `START_HERE.md`.

Vous n'avez pas besoin de tout lire. Lisez la partie 1 (courte et importante), puis la partie 4 (installation), puis la partie 5 (les dix premières minutes). Le reste est là pour quand vous en avez besoin.

## 1. À lire d'abord : ce qui a été testé et ce qui ne l'a pas été

Terrain Builder a deux couches.

- La **couche de calcul** lit vos données, construit la surface, la contrôle, calcule la position du soleil, écrit les fichiers et fait les rapports. Elle n'a pas besoin de Rhino. Elle a des tests automatiques qui tournent sans Rhino.
- La **couche Rhino** est tout ce que vous voyez dans Rhino 8 : les commandes, les fenêtres, le panneau, les objets ajoutés à votre fichier. Elle a été écrite d'après la documentation de programmation de Rhino (RhinoCommon 8.0.23304.9001) et elle **compile**, mais **ses auteurs ne l'ont jamais exécutée dans Rhino**, ni sous Windows ni sur Mac. Personne n'a encore vu ces fenêtres sur un vrai écran.

Ce que cela veut dire pour vous :

- Si vous êtes testeur, vous êtes la première personne à exécuter la couche Rhino. Attendez-vous à ce que certaines choses soient fausses : une fenêtre coupée, un bouton qui ne fait rien, une étiquette dans la mauvaise langue, une commande qui s'arrête sur une erreur. C'est à cela que sert le test. Votre rapport est le résultat du test, pas une plainte.
- Rien dans ce guide ne dit « cela marche dans Rhino ». Il dit ce que le plug-in doit faire et quelle étape de `docs/RHINO_VERIFICATION.md` le vérifie. Quand une étape réussit chez vous, alors cela marche.
- Windows 11 et macOS sont tous deux visés. Nous n'avons essayé ni l'un ni l'autre. Sur Mac, le plug-in tourne sur l'environnement .NET de Rhino ; il n'y a jamais été chargé.
- **Licence.** La licence n'est pas encore choisie : tant que le propriétaire n'en choisit pas une, cette copie ne peut pas être redistribuée. Le fichier `LICENSE` dit la même chose (tous droits réservés, licence à choisir par le propriétaire) ; les bibliothèques et les données intégrées gardent leur propre licence, listée dans `THIRD-PARTY-NOTICES.md`.
- Les fichiers du plug-in ne sont pas signés. Sur un ordinateur qui n'autorise que les programmes signés, Rhino peut refuser de le charger (voir la partie 4.4).
- Quand des données, un site web ou un service interviennent, le plug-in ne dit que ce que dit un registre ou un fournisseur. Nous n'avons pas vérifié chaque fournisseur pour chaque lieu. Si un lieu n'a pas de données, le plug-in le dit et n'en invente pas.

## 2. Ce qu'est Terrain Builder

Terrain Builder transforme des **données d'altitude** en un **modèle de terrain 3D** dans Rhino 8, puis vous aide à travailler dessus.

- Les **données d'altitude** sont une liste de hauteurs. Elles viennent sous forme d'images de hauteurs (un raster, par exemple un GeoTIFF) ou de **nuage de points** d'un relevé LiDAR (un scanner laser aéroporté qui mesure des millions de points ; les fichiers sont LAS, LAZ ou COPC).
- Le modèle peut être une **surface** ou un **solide** fermé (par exemple un bloc pour l'impression 3D).
- Chaque modèle est accompagné d'un **contrôle** : le plug-in compare le modèle à vos données et écrit un rapport qui dit, chiffres à l'appui, ce qui est exact et ce qui a été estimé. Un badge vert **VÉRIFIÉ** veut dire que le contrôle a réussi. Cela ne veut pas dire que les données elles-mêmes sont justes.
- Autour du terrain, il peut aussi : trouver où des données sont publiées pour un lieu n'importe où sur Terre, construire des **bâtiments** à partir d'un nuage de points, planter des arbres et des jardins, placer des personnes, mettre le soleil et les ombres pour un lieu et une date quelconques, faire des images, écrire un **rapport de site** (météo, climat, sol, risques) et vous laisser demander les choses avec des mots simples.

Rien n'y appartient à un seul pays. Vous dites où, et il travaille avec ce qui est publié pour ce lieu. Les exemples de ce guide font le tour du monde exprès : Utrecht, Valparaíso, Nairobi, Kyoto, Berne, Austin. Le plug-in ne suppose jamais un pays et ne devine jamais un système de coordonnées : quand vos données ne disent pas lequel elles utilisent, le plug-in s'arrête avec le message E201 et vous le demande.

## 3. Ce qu'il vous faut

- **Rhino 8**, pour Windows 11 ou pour macOS. Rhino 7 et les versions plus anciennes ne peuvent pas charger le plug-in. Rhino est le programme de McNeel ; consultez leur page pour ses propres exigences.
- **Pas d'internet pour la plupart des choses.** Tout cela est conçu pour fonctionner hors ligne : lire vos fichiers, construire, contrôler, exporter, le soleil, les arbres, les matériaux, la ville et les images. Un petit échantillon de données est livré avec le plug-in (`TerrainTutorial` s'en sert). Internet n'est utilisé que pour les parties listées à la partie 9, et chacune est désactivée tant que vous ne l'activez pas.
- **Un lieu avec des données** : vos propres fichiers d'altitude, ou une dalle LiDAR d'un lieu quelconque sur Terre (la partie 13 dit où chercher).
- **Un ordinateur pas trop petit.** Les fenêtres sont prévues pour tenir sur un écran de 1366 x 768 à 150 % et pour défiler. Si l'une ne le fait pas, c'est un défaut : signalez-le.

## 4. Installation

Vous avez l'une de ces trois choses : un paquet `.yak`, un fichier `.rhi`, ou le dossier hors ligne (le dossier hors ligne décompressé, nommé `TerrainBuilder-<version><label>-offline` ; pour cette version l'étiquette est `-recovered`, donc le dossier est `TerrainBuilder-<version>-recovered-offline` ; l'étiquette indique que le code source a été récupéré à partir des binaires de la première livraison). Choisissez une seule façon ; ne les mélangez pas.

### 4.1 Le paquet Yak (Gestionnaire de paquets)

Si le plug-in est publié sur le serveur de paquets de Rhino, tapez `_PackageManager` dans Rhino 8, cherchez *terrain-builder*, appuyez sur *Installer* et redémarrez Rhino. Si vous n'avez que le fichier `terrain-builder-<version>-rh8_0-any.yak`, utilisez Yak, le petit programme livré avec Rhino 8 : ouvrez un terminal dans le dossier qui contient le fichier et lancez `yak install` avec le nom du fichier (les étapes complètes pour Windows et pour Mac sont dans l'étape CO-2 de `docs/RHINO_VERIFICATION.md`). Redémarrez Rhino.

### 4.2 Le fichier .rhi

Fermez Rhino. Double-cliquez sur `terrain-builder-<version>.rhi`. Le programme d'installation de Rhino demande s'il faut installer le plug-in. Répondez oui et redémarrez Rhino. Le `.rhi` et le `.yak` ont la même disposition et les mêmes fichiers (les mêmes octets sous deux noms ; tous deux contiennent la `LICENSE`) : c'est voulu, car les auteurs ne connaissent aucune autre disposition qu'exigerait l'installateur `.rhi` de Rhino. Si le double-clic ne fait rien, dites-le dans votre rapport (étape CO-3) : c'est la seule disposition qui n'a pas pu être essayée sans Rhino, et le `.yak` fait le même travail.

### 4.3 L'installation manuelle par dossier

Décompressez le paquet hors ligne **une seule fois**, dans un dossier que vous garderez, et installez toujours depuis ce dossier (installer le même plug-in depuis plusieurs copies décompressées peut faire répondre Rhino « ID already in use »). Dans Rhino, tapez `_PlugInManager`, appuyez sur *Installer...* et choisissez `TerrainBuilder.rhp` dans le dossier qui correspond à votre Rhino :

- `net8.0` ou `net7.0` : Rhino 8 exécute les plug-ins sur .NET (par défaut sous Windows, toujours sur Mac). Les deux dossiers contiennent les mêmes fichiers, car une construction .NET 7 fonctionne aussi sur l'environnement .NET 8 ; utilisez donc `net8.0`, et essayez `net7.0` seulement si Rhino le refuse. La documentation de McNeel dit quelle version de .NET chaque version de Rhino 8 utilise ; nous ne l'avons pas vérifié ici, et `TerrainAbout` affiche l'environnement réellement utilisé par Rhino,
- `net48` pour l'environnement facultatif .NET Framework sous Windows.

Redémarrez Rhino. Le même paquet contient `TerrainBuilder.Gh.gha`, les composants Grasshopper (étape CO-16). Le dossier hors ligne contient aussi un petit outil en ligne de commande, `terra` ; vous n'en avez pas besoin pour utiliser le plug-in. Sous **Windows**, ouvrez une invite de commandes dans ce dossier et tapez `terra help` : cela lance `terra.exe`, un programme unique qui n'a rien besoin d'installer (si le dossier n'a pas de `terra.exe`, `terra.cmd` lance le même outil mais demande le Runtime .NET 8 gratuit de Microsoft). Sur **Mac ou Linux**, tapez `./terra help` (il demande aussi le Runtime .NET 8 ; si le système répond « permission refusée », lancez une fois `chmod +x terra`).

### 4.4 App Control sous Windows

Certains ordinateurs Windows (souvent au travail ou à l'école) n'exécutent que des programmes signés par un éditeur que l'administrateur approuve. Cela s'appelle **App Control for Business** (anciennement WDAC). Sauf si votre exemplaire a été fabriqué avec un certificat de signature (`TerrainAbout` dit combien de fichiers portent une signature ; `docs/SIGNING_SETUP.md` explique comment le propriétaire s'y prend), les fichiers de Terrain Builder ne sont **pas signés**, et nous ne les avons jamais exécutés sur un ordinateur qui applique une telle règle. Si Rhino refuse de charger le plug-in, ne cherchez pas à contourner la règle. Lisez `docs/APP_CONTROL.md` : il dit ce qu'il faut demander à votre administrateur et où Windows note ce qu'il a refusé. Vous pouvez aussi lancer `TerrainDiagnose` (si le plug-in s'est chargé) pour obtenir un court rapport qui nomme les fichiers et l'état de leur signature.

### 4.5 Rhino charge-t-il le plug-in ?

Faites ceci après chaque installation. Cela prend une minute.

1. Redémarrez Rhino 8.
2. Tapez `TerrainAbout` et appuyez sur Entrée. Vous devez voir une ligne avec le nom du produit, sa version, la version de Rhino et l'environnement d'exécution utilisé, et une ligne sur la signature du code.
3. Ouvrez le menu **Panneaux**. **Terrain Builder** doit figurer dans la liste.

Si `TerrainAbout` affiche quelque chose, le plug-in s'est chargé. Si Rhino dit au démarrage qu'il n'a pas pu le charger, ou si `TerrainAbout` est une commande inconnue, c'est aussi un résultat, pas un échec de votre part : allez à l'étape CO-20 de `docs/RHINO_VERIFICATION.md`, puis CO-21 (`TerrainDiagnose`), CO-22 (ce que Windows a enregistré) et CO-23 (après l'autorisation de votre administrateur), et renvoyez ce qu'elles demandent. N'essayez pas d'autres astuces.

La langue des commandes et des fenêtres suit la langue de Rhino. Pour la changer, changez la langue de Rhino et redémarrez Rhino (étape CO-17).

### 4.6 Ce que Windows peut afficher quand vous ouvrez un fichier téléchargé (personne parmi les auteurs ne l'a vu)

Windows marque un fichier qui vient d'Internet (un téléchargement par navigateur, une pièce jointe, un fichier reçu par messagerie ou stocké dans le cloud) d'une étiquette cachée, la *marque du Web* (*Mark of the Web*). Tout ce que *Extraire tout* décompresse d'un zip marqué est marqué aussi. Ce à quoi la marque mène dépend de l'ordinateur et de ses réglages, et ne peut pas être prédit d'ici. Voici les possibilités décrites par la documentation de Microsoft :

- L'Explorateur peut afficher **Ouvrir le fichier - Avertissement de sécurité** (« L'éditeur n'a pas pu être vérifié ») quand vous lancez `terra.exe` ou un autre programme du dossier.
- **Microsoft Defender SmartScreen** peut afficher une fenêtre bleue, **Windows a protégé votre ordinateur**. *Informations complémentaires* montre alors un bouton **Exécuter quand même** ; sur certains ordinateurs ce choix n'est pas proposé.
- **Smart App Control** (quand il est actif) et **App Control for Business** (quand une stratégie est définie) peuvent refuser des fichiers programme non signés sans aucun bouton pour passer outre : partie 4.4 et `docs/APP_CONTROL.md`.
- **Rhino** peut refuser de charger `TerrainBuilder.rhp`, ou une bibliothèque à côté, qui porte encore la marque : le message dit que l'accès est refusé, et `TerrainDiagnose` l'explique (étape CO-21).

Ce que vous pouvez faire, du plus simple :
1. **Débloquer le zip avant de l'extraire.** Clic droit sur le fichier `.zip` > *Propriétés*. Si l'onglet *Général* a une ligne **Sécurité : Ce fichier provient d'un autre ordinateur et a pu être bloqué pour protéger cet ordinateur**, cochez **Débloquer** et appuyez sur *OK*, puis extrayez. Si la case n'est pas là, le fichier n'est pas marqué. Dans PowerShell, la même chose est `Unblock-File -Path .\<nom du zip>.zip`. Faites-le **avant** d'extraire : les fichiers déjà extraits gardent leur marque.
2. **Ou installer par Rhino et pas par le zip :** `_PackageManager`, cherchez *terrain-builder* (partie 4.1). C'est Rhino lui-même qui met les fichiers en place ; nous nous attendons à ce que Windows n'ait aucune raison de marquer des fichiers qu'un programme a écrits, mais nous ne l'avons pas essayé.
3. **Ou, si vous êtes le propriétaire,** fabriquer un paquet signé (`docs/SIGNING_SETUP.md`).

Ce que change un paquet **signé** : avec la signature d'un certificat que Windows approuve, Smart App Control et App Control peuvent autoriser les fichiers programme, et les fenêtres nomment l'éditeur au lieu de « éditeur inconnu ». Ce qu'il ne change pas : un éditeur que Windows n'a jamais vu peut encore recevoir la question de SmartScreen pendant un temps (le système de réputation de Microsoft ; personne ne peut dire combien de temps), et un fichier marqué garde sa marque.

**Les auteurs n'ont jamais vu aucune de ces fenêtres** : ils n'ont jamais exécuté Terrain Builder sous Windows. Cette partie est ce que dit la documentation. L'étape CO-96 de `docs/RHINO_VERIFICATION.fr.md` vous demande de regarder et de nous dire ce qui apparaît vraiment.

### 4.7 Vérifier que les fichiers sont ceux qui ont été publiés

La version est accompagnée de `SHA256SUMS`, un fichier texte avec une *somme de contrôle* par fichier publié. Une somme de contrôle est un long nombre calculé à partir d'un fichier : si un octet change, le nombre change. Windows la calcule sans programme supplémentaire. Faites-le **avant** de décompresser :

- PowerShell : `Get-FileHash -Algorithm SHA256 .\TerrainBuilder-<version><label>-offline.zip`. Comparez le `Hash` affiché avec la ligne de ce zip dans `SHA256SUMS` (majuscules ou minuscules, peu importe).
- Invite de commandes : `certutil -hashfile TerrainBuilder-<version><label>-offline.zip SHA256`. Le long nombre de la deuxième ligne est la somme de contrôle.

Après la décompression, vérifiez tout le dossier avec l'outil qui s'y trouve : ouvrez un terminal dans le dossier et tapez `terra.exe package check-folder .` (Windows) ou `./terra package check-folder .` (Mac, Linux). Il lit `SHA256SUMS.txt` dans le dossier et dit si un fichier a été modifié, supprimé ou ajouté, et si un fichier que tout paquet contient (la licence, les bibliothèques du plug-in des trois dispositions, les guides) manque. Sur ses dernières lignes il affiche la somme de contrôle de `SHA256SUMS.txt` lui-même : comparez-la avec la ligne qui finit par `/SHA256SUMS.txt` dans le `SHA256SUMS` de la version (ou donnez-la à l'outil : `--sums-sha256 <cette valeur>`) ; vous savez alors que le dossier est celui qui a été publié. **Ce qu'il ne peut pas faire :** une liste de sommes de contrôle placée dans le dossier qu'elle décrit montre seulement que le dossier est complet et cohérent. Contre quelqu'un qui a changé les fichiers et la liste, seuls la comparaison avec la valeur publiée et les signatures des fichiers programme aident. (`sha256sum` n'existe pas sous Windows : utilisez les deux commandes ci-dessus.)

### 4.8 Deux questions d'installation que seul Rhino peut trancher

Deux points de la façon dont ce plug-in s'installe n'ont pas pu être essayés sans Rhino. Nous les nommons au lieu de les cacher :

1. **Installer avec Yak un fichier `.yak` qui est sur votre disque** (`yak install <le fichier>`, partie 4.1). Yak est fait pour les paquets qui viennent du serveur de Rhino ; nous ne l'avons pas vu accepter un fichier de paquet pris dans un dossier, et il peut demander une autre forme de commande.
2. **Deux dossiers avec le même plug-in.** Le paquet contient un dossier `net7.0` et un dossier `net8.0` avec les mêmes fichiers, donc la même identité de plug-in (son GUID), à côté de `net48`. Rhino devrait en charger un, pour l'environnement d'exécution qu'il utilise ; nous ne savons pas s'il accepte deux dossiers de même identité sans un message comme « ID already in use » ou une deuxième entrée dans sa liste de plug-ins.

L'étape CO-97 de `docs/RHINO_VERIFICATION.fr.md` vous demande de regarder exactement cela et dit quoi renvoyer. Si l'un des deux se passe mal, votre rapport est le résultat dont nous avons besoin (partie 12).

### 4.9 Passer de 1.0.1 à 1.0.2

Cette partie s'adresse à celui qui a déjà la version 1.0.1 installée depuis le dossier hors ligne (partie 4.3) et reçoit la version 1.0.2. Les deux versions ont la même identité de plug-in (le même GUID de plug-in) : Rhino voit les nouveaux fichiers comme le même plug-in et il n'y a rien d'autre à supprimer. Nous n'avons pas essayé la mise à jour dans Rhino ni sous Windows : elle est écrite d'après la façon dont les fichiers sont construits, et votre compte rendu de ce que vous avez vu est le résultat dont nous avons besoin.

1. **Fermez d'abord Rhino**, toutes les fenêtres de Rhino. Ne remplacez pas les fichiers d'un plug-in que Rhino a ouvert.
2. **Remplacez les fichiers dans le dossier déjà extrait.** Décompressez le nouveau paquet hors ligne dans un endroit provisoire, ouvrez le dossier depuis lequel vous avez installé la première fois (celui que vous avez choisi avec `_PlugInManager`, partie 4.3) et copiez-y les nouveaux fichiers par-dessus les anciens. Répondez oui quand l'ordinateur demande de remplacer des fichiers de même nom. Ne faites pas une seconde copie extraite pour l'installer aussi.
3. **Lancez Rhino et vérifiez la version.** Tapez `TerrainAbout` et appuyez sur Entrée : la ligne avec le nom du produit donne la version, et elle doit dire 1.0.2. Si elle dit encore 1.0.1, fermez Rhino, vérifiez que les fichiers du dossier sont bien les nouveaux (comparez par exemple la taille et la date de `TerrainBuilder.rhp` avec le fichier du nouveau paquet), relancez Rhino et, si c'est toujours 1.0.1, renvoyez le texte de `TerrainAbout`.
4. **Si vous aviez installé avec un `.yak` ou un `.rhi`**, fermez Rhino et installez le nouveau fichier de la même façon que la première fois (parties 4.1 et 4.2), puis faites l'étape 3.

Supprimez un Terrain Builder plus ancien avant d'en installer une copie différente ; fermez Rhino avant de remplacer des fichiers. Une « copie différente » est un second dossier décompressé, ou un paquet d'un autre type que celui de la première fois : deux copies de même identité de plug-in peuvent faire répondre à Rhino « ID already in use » (partie 4.3).

Gardez le texte de `TerrainAbout` après la mise à jour avec vos résultats (partie 13.3).

## 5. Vos dix premières minutes

Tout cela est censé fonctionner hors ligne. Faites-le dans cet ordre, dans un nouveau fichier Rhino dont les unités sont le mètre (*Propriétés du document > Unités*).

1. **`TerrainAbout`** (étape CO-1). Il affiche la version et l'environnement d'exécution. C'est ce que vous citez quand vous signalez quelque chose.
2. **`TerrainSelfTest`** (étape CO-5). Il construit trois petites surfaces de test à travers toute la chaîne dans Rhino et affiche une ligne par contrôle. Chaque ligne doit dire PASS et la dernière ligne doit dire `SELF-TEST PASSED` (dans un Rhino français : `AUTO-TEST RÉUSSI`). Copiez toute la sortie si quelque chose est différent.
3. **`TerrainTutorial`** (étape CO-8). Il demande d'abord quel exemple construire (Entrée prend `SynthetiqueMetres`, le premier de la liste) : deux exemples **synthétiques**, `SynthetiqueMetres` (WGS 84 / UTM zone 35S, un fuseau UTM de l'hémisphère sud) et `SynthetiqueAlbers` (une grille conique équivalente d'Albers), tous deux en mètres, chacun un terrain et trois bâtiments inventés qui ne sont aucun lieu réel. Il construit un solide d'environ 100 m à partir de l'exemple choisi, une étape expliquée à la fois, et se termine par le mot VERIFIED et un rapport dans votre navigateur. Les exemples ne sont que des exemples, et toutes les autres étapes valent pour n'importe quel lieu. Le nombre de faces attendu est écrit dans l'étape CO-8.
4. **`Terrain`** (étape CO-7). Cela ouvre l'**assistant**. Sur l'écran rapide, il y a trois cartes et un grand bouton :
   - *1 Vos données* : appuyez sur *Ajouter un dossier...* ou *Ajouter des fichiers...* et choisissez des dalles d'altitude ou un fichier LiDAR de votre propre lieu. Une ligne dit comment le contrôle des fichiers s'est passé. Rhino ne doit jamais se figer pendant la lecture d'un gros dossier, et *Annuler* doit l'arrêter en moins d'une seconde.
   - *2 Votre zone* : si vos données sont une seule petite dalle, la zone est choisie pour vous. Si elles sont grandes, ou en plusieurs dalles, rien n'est deviné : *Construire* reste grisé et une phrase en dessous dit pourquoi, jusqu'à ce que vous dessiniez la zone sur la carte, sélectionniez une courbe fermée dans Rhino ou utilisiez une dalle entière.
   - *3 Que voulez-vous ?* : une surface ou un bloc solide, avec ou sans courbes de niveau, et un niveau de détail : **Rapide**, **Équilibré** (le niveau recommandé) ou **Exact** (chaque point de données est conservé). Une phrase sous le choix donne la précision, le nombre de faces et la durée.
   - Appuyez sur *Aperçu* pour voir une version grossière, puis sur *Construire*. **Entrée ne construit jamais.** *Retour*, *Suivant*, *Quitter*, Échap et F1 (l'aide de cette page) fonctionnent sur chaque page.
5. **`TerrainVerify`** (étape CO-9). Sélectionnez le terrain et lancez-la. Elle affiche les dix garanties avec des chiffres et le mot VERIFIED. Si vous déplacez un point du terrain à la main et la relancez, elle doit dire ce qui diffère et ne doit pas dire VERIFIED. Annuler remet le point.
6. **`TerrainExport`** (étape CO-10). Exportez un format, par exemple `stl` ou `obj`. Chaque fichier est relu et mesuré par rapport au modèle ; un tableau dit PASS ou FAIL pour chacun.

La liste *Niveau* de l'en-tête de l'assistant (**Débutant**, **Standard**, **Expert**) décide de ce que vous voyez. Commencez en Débutant. Tout reste accessible par la zone de recherche.

## 6. Les tâches principales

Le plug-in a beaucoup de commandes. Vous n'avez besoin que de quelques-unes. Le manuel (`TerrainHelp`) les liste toutes ; ce tableau est la carte. Chaque tâche nomme les étapes de `docs/RHINO_VERIFICATION.fr.md` (la même liste en anglais, avec les mêmes numéros d'étape, est `docs/RHINO_VERIFICATION.md`) qui la vérifient.

| Je veux... | Commandes | Il faut | Vérifié par |
|---|---|---|---|
| Dire où se trouve mon site | `TerrainLocate` (ou la zone *Où ?* du panneau) | rien | AP-1 à AP-6 |
| Trouver et récupérer des données pour un lieu | `TerrainProviders` | un lieu ; internet seulement pour *Chercher* et *Telecharger* | AP-7 à AP-11 |
| Télécharger des dalles d'une source nationale, l'IGN France (aide facultative) | `TerrainDownload` | internet et *Données en ligne* activées ; seulement pour la France métropolitaine | CO-44 |
| Contrôler des fichiers avant de construire | `TerrainAudit`, `TerrainAuditSheet`, `TerrainRecent` | vos fichiers | CO-7, CO-45 à CO-47 |
| Faire un terrain | `Terrain` (assistant), `TerrainBuild`, `TerrainPickArea`, `TerrainEstimate` | vos données | CO-7, CO-48 |
| Vérifier, reconstruire ou affiner un terrain | `TerrainVerify`, `TerrainUpdate`, `TerrainRedetail` | un terrain que vous avez construit | CO-9, CO-25, CO-49 |
| Courbes de niveau, coupes, un point | `TerrainContours`, `TerrainSection`, `TerrainSectionProbe`, `TerrainProbe` | un terrain que vous avez construit | CO-11, CO-12 |
| Exporter pour l'impression 3D ou une autre CAO | `TerrainExport`, `TerrainPrinterCheck`, `TerrainCutFill`, `TerrainAnnotate` | un terrain que vous avez construit | CO-10, CO-50, CO-51 |
| Des bâtiments à partir d'un nuage de points | `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport`, `TerrainCityReport` | un nuage de points LiDAR | CY-1 à CY-17 |
| Matériaux et ciel | `TerrainMaterial`, `TerrainSky` | des objets dans le fichier | MA-1 à MA-20 |
| Arbres, pelouses, jardins | `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit`, `TerrainGarden`, `TerrainGardenSchedule` | un lieu, idéalement un terrain | FL-1 à FL-19, PL-1 à PL-18 |
| Personnes et foules | `TerrainFigure`, `TerrainFigureEdit`, `TerrainCrowd` | rien | FG-1 à FG-20 |
| Soleil et ombres | `TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries` | un lieu (le point d'ancrage terrestre, ou saisi) | SU-1 à SU-20 |
| Images et fichiers de scène 3D | `TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView`, `TerrainRenderLive`, `TerrainRealistic` | un modèle, un lieu et un moment | RN-1 à RN-25, CO-68 à CO-70 |
| Un rapport de site (météo, climat, sol, risques) | `TerrainReport`, `TerrainEnvCache` | un lieu ; internet seulement si vous l'autorisez | EV-1 à EV-18 |
| Le dire avec des mots | `TerrainDo` | rien | IN-1 à IN-25 |
| Réglages et aide | `TerrainSettings`, `TerrainSet`, `TerrainStylePreset`, `TerrainPanel`, `TerrainHelp` (ou `TerrainManual`, la même commande), `TerrainReleaseNotes` | rien | CO-13, CO-52 |
| Plus de contrôle, quand vous êtes prêt | `TerrainOrigin`, `TerrainHeights`, `TerrainZones`, `TerrainBreakLines`, `TerrainFootprint`, `TerrainCompare`, `TerrainDeviation`, `TerrainRecolor`, `TerrainRampEditor`, `TerrainRampCheck`, `TerrainColourVision`, `TerrainLock`, `TerrainUnlock` | un terrain que vous avez construit | CO-31 à CO-43 |
| Vérifier l'installation | `TerrainAbout`, `TerrainSelfTest`, `TerrainDiagnose`, `TerrainTutorial` | rien | CO-1, CO-5, CO-8, CO-21 |

**Quatre commandes à ignorer :** `TerrainSpike`, `TerrainKnownAnswer`, `TerrainBenchmark` et `TerrainRebuildCompare`. Elles sont pour les personnes qui construisent le plug-in. Vous n'en lancez une que si une étape de test le demande (par exemple CO-6 demande `TerrainSpike`) ; l'étape CO-53 dit ce que les trois autres affichent.

### Le point d'ancrage terrestre

Le soleil, le rapport de site, les jardins, les arbres et les images ont besoin de savoir où sur Terre se trouve votre modèle, et où est le nord. Rhino garde cela dans le **point d'ancrage terrestre** du fichier (la commande propre à Rhino `EarthAnchorPoint` l'ouvre ; les mêmes données sont sur une page des *Propriétés du document*). Un terrain construit par Terrain Builder le renseigne pour vous (l'étape CO-14 le vérifie). Si votre fichier ne vient pas de Terrain Builder, indiquez-y la latitude et la longitude de votre site. Sans lui, les commandes du soleil vous demandent de saisir un lieu, et le disent.

### Quelques exemples de la même tâche en différents lieux

- **Dire où.** Dans la zone *Où ?* ou avec `TerrainLocate`, tapez `Utrecht, Netherlands`, `Valparaíso, Chile`, `Nairobi, Kenya`, `Kyoto, Japan`, `Bern, Switzerland` ou `Austin, TX` ; ou une latitude et une longitude comme `52.0907, 5.1214` ; ou une position UTM comme `31U 500000 5770000`. Cela fonctionne sans internet pour les lieux de sa liste intégrée.
- **L'hémisphère sud.** À Valparaíso, décembre est l'été. Le soleil et le calendrier du jardin suivent l'hémisphère du lieu (SU-5 et PL-11 le vérifient).
- **Un lieu sans données nationales.** Le plug-in ne liste que des données mondiales et dit qu'il n'y a pas de source nationale (AP-11).

## 7. Comment lire les messages et les codes

Terrain Builder vous parle par de courts messages. Chacun a un **code** : une lettre et un nombre.

- **E** (erreur) arrête ce que vous avez demandé. Lisez-le, faites ce qu'il dit, essayez à nouveau.
- **W** (avertissement) est une remarque. Vous pouvez l'accepter, et le rapport en garde la trace.
- **I** (information) vous dit simplement quelque chose.

Les messages sont dans la langue de votre Rhino. Sélectionnez le texte dans l'historique de commandes de Rhino et copiez-le quand vous signalez un problème, avec son code. Les 25 que vous avez le plus de chances de rencontrer :

| Code | Ce que cela veut dire | Que faire |
|---|---|---|
| E101 | Le fichier n'est pas un format connu du plug-in | Ajoutez un GeoTIFF ou un autre raster, ou un nuage de points LAS, LAZ ou COPC |
| E201 | Vos données ne disent pas quel système de coordonnées elles utilisent | Saisissez-le dans la case *Système de coordonnées que vous imposez au modèle* (réglage `Place.Crs`, par exemple un code EPSG), ou cochez la zone de carte automatique dans la zone *Où ?*. Le plug-in ne devine jamais |
| E203 | La position d'une dalle, son nom et son fichier associé divergent | Téléchargez la dalle à nouveau, ou retirez le fichier associé d'une autre dalle |
| W800 | Le fichier n'indique aucun système de coordonnées | Vérifiez que celui que vous avez nommé est celui des données |
| W801 | Le nuage de points n'a pas de classification | Utilisez un fichier avec une classe sol, ou assurez-vous que les points sont du sol nu |
| E805 | Le fichier ne dit pas où se trouve une dalle d'altitude | Donnez à la dalle son nom habituel (par exemple `N45E006.hgt`), ou réglez sa position à la main |
| E150 | Des endroits de votre zone n'ont pas de données | Dans la fenêtre qui apparaît, appuyez sur *Combler les trous (recommandé)*, ou *Les garder comme des trous*, ou choisissez une zone plus petite |
| W302 | Des nœuds n'ont pas de données | Acceptez, ou choisissez le traitement des vides |
| W120 | Deux dalles se recouvrent | Acceptez (la règle utilisée est écrite) |
| W305 | Votre zone est loin de l'origine de Rhino | Utilisez une origine locale du modèle (le centre de la zone) |
| E140 | Trop de faces | Appuyez sur *Baisser le niveau de détail*, ou choisissez une zone plus petite |
| E050 | Des remarques doivent être acceptées avant de construire | Acceptez-les dans la liste des contrôles, ou corrigez leur cause |
| E051 | Les remarques sont réglées pour bloquer la construction | Corrigez leur cause, ou changez le réglage *Effet d'un avertissement* (réglage `Audit.WarnPolicy`) |
| E402 | Le contrôle a échoué | Rien n'est marqué vérifié ; ouvrez le rapport pour voir quels nœuds diffèrent |
| E180 | Le travail enregistré vient d'une version plus récente | Mettez à jour le plug-in, puis rouvrez le travail |
| E603 | Un index de dalles a répondu dans un format inconnu du plug-in | Le service a peut-être changé : utilisez un index enregistré ou téléchargez les dalles à la main |
| E1040 | Le lieu ou la position n'a pas été compris | Tapez par exemple `Bern, Switzerland`, `46.95, 7.45` ou une position UTM |
| E1041 | Le lieu n'est pas dans la liste intégrée | Ajoutez le pays, tapez des coordonnées, ou activez la recherche de lieu en ligne |
| W1046 | Votre zone est large pour un seul fuseau de carte | Choisissez une zone plus petite, ou nommez un système de coordonnées adapté |
| E1050 | Un service a besoin d'internet et vous ne l'avez pas autorisé | Cochez l'autorisation dans la fenêtre du rapport de site (réglage `Env.OnlineConsent`) |
| E1051 | Le mode hors ligne est actif et rien n'est enregistré pour ce lieu | Désactivez le mode hors ligne et autorisez une fois l'usage en ligne |
| W1087 | Le soleil est sous l'horizon à ce moment | Choisissez une heure où le soleil est levé, ou acceptez l'aspect nocturne |
| E1081 | La caméra est inutilisable | Choisissez une autre vue |
| E1082 | Une qualité, une vue ou un format de fichier est inconnu | Choisissez l'un des noms listés dans le message |
| E1099 | La scène est trop grande pour être rendue | Rendez une zone plus petite, ou choisissez la qualité Brouillon |

Si votre code n'est pas ici, le manuel (`TerrainHelp`, puis *Dépannage*) et `docs/MESSAGE_CODES.md` en listent d'autres.

**La fenêtre qui arrête une construction.** Pour quelques problèmes (E150, E140), une petite fenêtre avec des boutons apparaît au lieu d'un simple code. Choisissez un bouton ; la construction repart aussitôt.

## 8. Où vont vos fichiers

- **À côté de votre fichier Rhino.** Quand le fichier est enregistré, la construction écrit ses exports, ses rapports et ses fichiers de provenance dans un dossier qui porte son nom et se termine par `_terrain`. Les données que vous téléchargez vont dans `terrain-data`, puis un dossier par lieu, puis un dossier par fournisseur, à l'intérieur de ce dossier ; chaque fichier a à côté de lui un `.provenance.json` qui dit le fournisseur, le crédit, la licence et une somme de contrôle. Les images vont dans `TerrainBuilder-render`, les diagrammes et séries du soleil dans `TerrainBuilder-sun`, tous deux à côté du fichier Rhino.
- **Fichier non enregistré.** Enregistrez d'abord le fichier. S'il ne l'est pas, Terrain Builder utilise le dossier temporaire de votre ordinateur, qui est vidé de temps en temps.
- **Copies enregistrées des réponses en ligne** (rapport de site) : un dossier `TerrainBuilder/envcache` dans votre profil utilisateur (le chemin complet est montré par `TerrainEnvCache`). `TerrainEnvCache` le montre, l'ouvre ou le supprime.
- **Le journal.** `TerrainSettings`, le bouton *Préréglages, journal, taille du texte et langue...*, puis *Journal*, ouvre le dossier. Le journal peut contenir des noms de dossiers. Relisez-le avant de l'envoyer et retirez ce que vous ne voulez pas partager.
- **Rapport de démarrage.** Si Rhino n'a pas pu charger le plug-in, `TerrainDiagnose` écrit `startup-report.txt` et sa dernière ligne dit où.

## 9. Ce qui est en ligne et ce qui ne l'est pas

**Tout ce qui peut utiliser internet est désactivé tant que vous ne l'activez pas, et il n'y a aucune télémétrie.** Les fichiers de projet et de préréglage partagés ne peuvent rien activer. La liste complète est générée à partir des listes de fournisseurs du plug-in, donc elle ne peut pas s'écarter du code : `TerrainAbout` en affiche un résumé (les nombres et les hôtes de la recherche de lieu, d'IGN, des grilles nationales de hauteurs, du rapport de site et du modèle de langage), et la liste complète des hôtes des fournisseurs est écrite à la fin du chapitre de dépannage du manuel (`TerrainHelp`). En bref, le plug-in peut joindre :

| Quoi | Le réglage | Ce qui est envoyé |
|---|---|---|
| La recherche de lieu | *Recherche de lieu en ligne*, dans la zone *Où ?* (désactivée par défaut) | seulement le nom de lieu que vous avez tapé, à `nominatim.openstreetmap.org`. Les coordonnées et les noms de la liste intégrée ne quittent jamais votre ordinateur |
| Le chercheur de données et les téléchargements | *Données en ligne*, dans la zone *Où ?* (désactivées par défaut) | le rectangle de votre zone, arrondi à 6 décimales de degré, à l'hôte du fournisseur choisi pour votre lieu. Avant un téléchargement, on vous dit le nombre de fichiers, leur taille, le fournisseur et sa licence, et vous confirmez |
| IGN France | *Données en ligne*, et le réglage d'images du projet | l'index des dalles et le téléchargement des dalles et des images sur `data.geopf.fr`, seulement pour une zone de la France métropolitaine |
| Les grilles nationales de hauteurs | *Données en ligne*, et votre *Oui* dans une fenêtre qui nomme le fichier, sa taille et l'hôte (l'option *Méthode* de `TerrainHeights`, ou `terra grids get <fichier> --online`) | seulement la demande du fichier de la grille choisie, sur `cdn.proj.org` : aucune position et rien sur votre modèle. Le fichier n'est gardé que si son SHA-256 correspond au catalogue |
| Le rapport de site | l'autorisation dans la fenêtre du rapport (réglage `Env.OnlineConsent`), et *Travailler hors ligne* désactivé (réglage `Env.OfflineMode`) | la position arrondie, aux services de météo, d'altitude, de sol et de séismes du rapport : `api.open-meteo.com`, `archive-api.open-meteo.com`, `rest.isric.org` et `earthquake.usgs.gov` |
| Le modèle de langage de `TerrainDo` (facultatif) | *Utiliser le modèle de langage en ligne* (réglage `Intent.LlmEnabled`) et votre accord | seulement quand la grammaire intégrée ne comprend pas une demande, la phrase que vous avez tapée, à l'adresse de `Intent.LlmEndpoint` (par défaut `api.anthropic.com`), avec votre propre clé, qui reste sur votre ordinateur |
| Les fournisseurs de la ville | *Autoriser le fournisseur à utiliser le réseau* (réglage `City.OnlineConsent`) | un fournisseur qui télécharge des données ne s'exécute que si ce réglage est activé |

Tout le reste, y compris toute la partie 5, est censé fonctionner hors ligne. Les réponses en ligne sont enregistrées sur votre ordinateur (partie 8), donc un deuxième rapport pour le même lieu peut fonctionner hors ligne.

## 10. Les réglages en cinq lignes

1. Il y a des centaines de réglages. Vous n'en avez pas besoin pour commencer : l'écran rapide de l'assistant a les trois choix qui comptent.
2. La liste **Niveau** (Débutant, Standard, Expert) et la **zone de recherche** (Alt+F) de l'assistant trouvent n'importe quel réglage en français ou en anglais, avec ou sans accents.
3. **Remettre les valeurs recommandées**, à l'étape 3 de l'assistant, remet les réglages modifiés.
4. `TerrainSettings` ouvre la liste de tous les réglages avec une zone de recherche ; son bouton *Préréglages, journal, taille du texte et langue...* mène aux préréglages, aux valeurs par défaut, au journal, à la taille du texte et à la langue (tapée avec un tiret, `-TerrainSettings`, elle affiche directement ces options, pour les scripts). `TerrainSet` en change un par son nom (par exemple `Surface.MaxError`). `TerrainStylePreset` enregistre et charge un style.
5. Le nom technique d'un réglage est dans son info-bulle : laissez la souris dessus.

## 11. Quand quelque chose ne marche pas

- **`TerrainAbout` est une commande inconnue.** Le plug-in ne s'est pas chargé. Partie 4.5, puis CO-20 à CO-23. Vérifiez dans `_PackageManager` qu'il est installé et activé pour Rhino 8.
- **Le panneau manque.** Tapez `TerrainPanel`.
- **Rhino dit « ID already in use ».** Rhino possède déjà le plug-in depuis une autre copie. Fermez Rhino, supprimez les anciens dossiers décompressés, rouvrez Rhino et installez une seule fois (étape CO-1).
- **Une fenêtre est coupée ou trop petite.** C'est un défaut. Avec `TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, puis *TailleTexte*, réglez-le à 100 %, puis signalez-le avec une capture d'écran et la taille de votre écran (étape CO-26).
- **Le bouton *Construire* est grisé.** Une raison est écrite en dessous. Les plus courantes : pas encore de données, aucune zone choisie, ou estimation trop grande.
- **Rhino affiche « ne répond pas ».** Le plug-in est censé faire le travail lent en arrière-plan. Signalez-le, avec ce que vous faisiez et pendant combien de temps.
- **Un message avec un code.** Cherchez-le dans la partie 7.
- **Les données n'ont pas de système de coordonnées.** Message E201. Nommez le système, par exemple un code EPSG comme `EPSG:32631`, dans `Place.Crs`.
- **Une partie du rapport de site dit « n'a pas pu être chargée ».** Message E1050 ou E1051 : voir la partie 9.
- **Le soleil est au mauvais endroit.** Vérifiez le point d'ancrage terrestre et l'angle du nord (étapes CO-14 et SU-8).
- **Une étape du fichier de test ne correspond pas à ce que vous voyez.** C'est la chose la plus utile que vous puissiez nous dire : envoyez le numéro de l'étape, ce que vous attendiez et ce que vous avez vu.

## 12. Comment signaler un problème

Envoyez, dans un seul courriel ou une seule note :

1. **Le numéro de l'étape** si vous suiviez `docs/RHINO_VERIFICATION.md`, ou ce que vous faisiez sinon.
2. **Ce que vous attendiez, et ce qui s'est passé.** Une capture d'écran aide.
3. **Le texte de `TerrainAbout`** : version, version de Rhino, environnement d'exécution.
4. **Le code du message et son texte**, copiés depuis l'historique de commandes de Rhino.
5. **Le journal**, depuis `TerrainSettings`, son bouton *Préréglages, journal, taille du texte et langue...*, puis *Journal* (relisez-le d'abord, voir la partie 8).
6. Si le plug-in ne s'est pas chargé : **le rapport de `TerrainDiagnose`** (ou `startup-report.txt`) et ce que dit l'Observateur d'événements (CO-20 à CO-22).
7. Si vous pouvez le partager : le fichier `.terrajob` du modèle. N'envoyez jamais un modèle ou des données que vous n'avez pas le droit de partager.

## 13. Pour les testeurs : quoi lancer et quoi renvoyer

Vous testez la couche Rhino, que personne n'a encore exécutée (partie 1). Vous n'avez pas besoin de tout tester. Un premier tour dure environ 40 minutes et s'appelle le **test de fumée**.

### 13.1 Les données dont vous avez besoin

- **Pour le test de fumée :** un petit morceau de données d'altitude d'**un lieu de votre choix**, dans n'importe quel pays et n'importe quel système de coordonnées : une **dalle de nuage de points LiDAR** (LAS, LAZ ou COPC), ou un raster d'altitude (par exemple un GeoTIFF). Une dalle d'environ 1 km sur 1 km suffit largement. Si vous n'avez pas de données à vous, `TerrainTutorial` et l'exemple livré avec lui suffisent pour CO-5, CO-8 et CO-9 ; les étapes qui demandent un nuage de points (la ville, étapes CY-3 à CY-17) demandent un fichier LAS, LAZ ou COPC. **Le paquet vous en écrit :** ouvrez un terminal dans le dossier du paquet et tapez `terra sample terra-samples` (sous Windows `terra.exe sample terra-samples`). En quelques secondes, la commande écrit des fichiers LiDAR de ville INVENTÉS pour cinq lieux sur quatre continents (ce ne sont pas de vrais lieux ; chacun n'est nommé que comme cas d'essai), les dalles inventées pour les cas particuliers des étapes (un trou, un raccord, deux systèmes de coordonnées, des pieds, un système d'altitudes, des bâtiments), et un ancien fichier de projet : tout est inventé, rien n'est un vrai lieu. Un `README.txt` dans le dossier dit quelle étape utilise quel fichier. Vous pouvez aussi fournir un fichier à vous (ou un fichier que `TerrainProviders` trouve pour votre lieu) ; les étapes disent où un exemple suffit.
- **Où trouver une dalle, gratuitement :** tapez votre lieu dans la zone *Où ?* (ou `TerrainLocate`), puis lancez `TerrainProviders` : il liste les fournisseurs que son registre connaît pour ce lieu, avec leur licence et leur crédit, et fonctionne hors ligne. Activer *Données en ligne* permet à *Chercher* et *Telecharger* de récupérer les fichiers. Si vous préférez télécharger à la main, ces fournisseurs sont nommés dans le registre du plug-in (nous n'avons pas vérifié que chacun a des données pour chaque lieu, et les licences disent « lisez les conditions sur la page du fournisseur ») :
  - USGS 3DEP LiDAR point clouds (EPT on AWS), États-Unis : https://registry.opendata.aws/usgs-lidar/
  - OpenTopography point clouds (research LiDAR surveys), de nombreux lieux : https://portal.opentopography.org/dataCatalog
  - swisstopo swissSURFACE3D point cloud, Suisse : https://www.swisstopo.admin.ch/en/landscape-model-swisssurface3d
  - AHN point clouds (AHN4/AHN5), Pays-Bas : https://www.ahn.nl/ahn-viewer
  - IGN LiDAR HD point clouds, France : https://geoservices.ign.fr/lidarhd
  - Australia ELVIS (Geoscience Australia elevation: LiDAR, DEM), Australie : https://elevation.fsdf.org.au/
  - Shizuoka prefecture LiDAR point clouds, Japon : https://www.geospatial.jp/ckan/dataset/shizuoka-point-cloud
  - Pour un lieu aux États-Unis, le portail SIG officiel de l'État ou du territoire où se trouve le lieu (les 50 États, le district de Columbia et les cinq territoires ; pour le Massachusetts, la page MassGIS des données de terrain LiDAR) : `TerrainProviders` le liste en premier, puis les programmes fédéraux (USGS 3DEP et The National Map, NOAA Digital Coast, NAIP, cartes d'inondation FEMA ...), puis les sources mondiales, et dit pour chacune si le plug-in trouve lui-même ses dalles ou ouvre seulement sa page web.
  - Pour un lieu sans LiDAR, le registre contient un modèle de surface mondial, *Copernicus DEM GLO-30 (30 m, monde)*, que `TerrainProviders` peut trouver et télécharger.
- **Vérifiez son système de coordonnées.** Si votre fichier n'en indique pas, vous aurez le message E201 et on vous demandera de le nommer (par exemple un code EPSG). C'est le comportement correct ; l'étape AP-5 le vérifie.

### 13.2 Quoi lancer

Ouvrez `docs/RHINO_VERIFICATION.fr.md` (la même liste en anglais est `docs/RHINO_VERIFICATION.md`, mêmes numéros d'étape). C'est la liste maîtresse et ce guide ne la répète pas. Faites dans cet ordre :

1. **Le test de fumée** (environ 40 minutes) : CO-1, CO-5, CO-7, CO-9, CO-10, AP-2, FL-4, MA-2, SU-3 et RN-3, dans cet ordre. Chaque étape dit exactement où cliquer, ce que vous devez voir et ce qu'il faut renvoyer.
2. **Sous Windows avec App Control**, CO-20 à CO-23, même si rien ne semblait aller mal.
3. **Puis les sections qui vous intéressent**, dans n'importe quel ordre : la ville (CY), les arbres (FL), les matériaux (MA), le soleil (SU), les personnes (FG), les mots (IN), les plantes (PL), le rapport de site (EV), les images (RN), et le reste du socle (CO-2 à CO-4, CO-11 à CO-19, CO-24 à CO-30).
4. **Essayez le petit écran** une fois (le fichier explique comment, en haut) et **le français** une fois (Rhino en français, redémarrage) : AP-4, CO-17 et l'étape « French » de chaque section.

### 13.3 Quoi renvoyer

- **La feuille de résultats** en haut de `docs/RHINO_VERIFICATION.md` : copiez-la dans un courriel et écrivez PASS, FAIL ou SKIP et une ligne de remarques pour chaque étape faite. Dites le numéro : « SU-5 a échoué : je vois 9 h 40 ».
- **Ce que chaque étape demande sous « Send back »** : une capture d'écran, le texte de la ligne de commande, ou oui/non.
- **`TerrainAbout`** une fois, pour que nous connaissions la version, le Rhino et l'environnement d'exécution.
- **Votre ordinateur** : Windows 11 ou macOS, quelle version de Rhino 8, la taille et l'échelle de votre écran.
- **Le lieu et les données utilisés** (le fournisseur et le nom du fichier), pour que nous puissions distinguer un défaut du plug-in d'un défaut des données.
- **Tout ce qui vous a paru faux même si l'étape a réussi** : un mot confus, un bouton introuvable, une attente trop longue.

Si vous ne pouvez faire qu'une chose : faites CO-1 et envoyez le résultat. Savoir si le plug-in se charge tout court est la réponse la plus précieuse qui nous manque.

### 13.4 Les étapes les plus récentes en mots simples (CO-98 à CO-105)

Ces huit étapes portent sur l'ajout de données dans l'assistant et sur les fichiers qui accompagnent les nuages de points LiDAR et les rasters JPEG 2000. Personne n'a exécuté la fenêtre de l'assistant dans Rhino : vous êtes le premier à la voir, et ce que chaque étape dit que vous devez voir est ce que le plug-in est construit pour montrer, pas quelque chose qui a été vu. Chaque étape donne ce qu'il faut cliquer ou taper exactement, ce que vous devez voir, et ce qu'il faut recopier à l'assistant si ce que vous voyez est différent. La version complète de chaque étape, avec le même numéro, est dans `docs/RHINO_VERIFICATION.fr.md`.

**CO-98. Chaque fichier que vous ajoutez reçoit une ligne.**

1. Tapez `Terrain` et appuyez sur Entrée. Sur la première page (*Démarrage rapide*), appuyez sur *Ajouter un dossier...* et choisissez un dossier qui ne contient que des couches de carte (contours de dalles, de parcelles ou de zones) et aucune donnée d'altitude.
2. Vous devez voir tout de suite les mots « Lecture de N fichiers... » et Rhino reste utilisable. Puis une ligne par fichier qui commence par « Ignoré : une couche de carte  », et au-dessus de la liste une phrase qui dit qu'il n'y a aucune donnée d'altitude ou LiDAR dans ces fichiers.
3. Appuyez sur *Examiner*. Vous devez voir *Détails du contrôle* avec une ligne par fichier. Cliquez sur une ligne : une explication simple apparaît.
4. Ajoutez de nouveau le même dossier. Aucune ligne ne doit apparaître deux fois.

À recopier si c'est différent : une capture de la première page, et la ligne de tout fichier qui dit seulement « inutilisable » sans raison, ou des *Détails du contrôle* vides.

**CO-99. Un nuage de points sans système de coordonnées.**

1. Appuyez sur *Ajouter des fichiers...* et choisissez un fichier LAS ou LAZ qui n'indique pas de système de coordonnées. Vous devez voir la ligne « Il faut un système de coordonnées » avec ce qu'il faut faire ensuite.
2. Tapez votre lieu dans la zone *Où ?*. Sélectionnez la ligne du fichier, appuyez sur *Choisir le système de coordonnées...* puis sur *Proposer d'après les données*. Vous devez voir cinq systèmes au plus, chacun avec son unité, les plus proches d'abord, et une phrase qui dit que ce sont des propositions. Rien n'est appliqué avant que vous appuyiez sur *Utiliser ce système*.
3. Au lieu des propositions, vous pouvez chercher par nom : tapez le nom d'un État, d'un pays ou UTM 19N. L'unité est écrite à côté de chaque résultat.
4. Appuyez sur *Utiliser ce système*. La ligne doit devenir « OK : ... (indiqué par vous)  ». Sous « Dans quoi les altitudes sont-elles comptées ?  », le choix par défaut est « La même unité que le système horizontal  ».
5. Enregistrez le job, fermez l'assistant et rouvrez-le avec le job. Le choix doit y être encore.

À recopier si c'est différent : une capture du choix après *Proposer d'après les données*, et lequel des cinq était le bon, ou qu'aucun ne l'était.

**CO-100. Des fichiers de deux systèmes de coordonnées, des points jamais classés et l'arrêt d'une longue lecture.**

1. Ajoutez deux fichiers qui indiquent des systèmes de coordonnées différents (par exemple des dalles de deux fuseaux UTM différents). Vous devez voir une note qui dit qu'ils sont dans des systèmes différents, le nombre de fichiers par système et le bouton *Garder seulement les fichiers de ce système*. Sélectionnez une ligne et appuyez sur le bouton : les fichiers de l'autre système quittent la liste et un message dit combien.
2. Ajoutez un fichier LAS ou LAZ dont aucun point n'est classé. La ligne doit le dire et dire quoi faire. Ouvrez *Détails du contrôle* et appuyez sur *Corriger* à la ligne A-22 : la ligne devient utilisable et dit que tous les points sont utilisés comme sol.
3. Ajoutez un dossier de quelques centaines de fichiers et appuyez sur Échap après quelques secondes. La lecture doit s'arrêter en une seconde environ et les fichiers déjà lus doivent rester dans la liste.

À recopier si c'est différent : la phrase et le bouton de la première action, la ligne de la deuxième action avant et après *Corriger*, et les secondes qu'Échap a mises.

**CO-101. Un raster JPEG 2000 et les fichiers qui l'accompagnent.**

1. Appuyez sur *Ajouter un dossier...* et choisissez le dossier d'une livraison qui contient un raster d'altitude JPEG 2000 et les fichiers qui l'accompagnent. Vous devez voir une ligne pour le raster qui commence par « JPEG 2000 raster  », avec sa taille en cellules, la taille de cellule, son système de coordonnées, l'étendue de ses valeurs et sa valeur « sans donnée  », et une ligne pour chaque fichier qui l'accompagne, qui dit « sidecar of » et le nom. Aucune ligne ne doit dire « inutilisable  ».
2. Appuyez sur *Examiner* et lisez les lignes qui commencent par « JPEG 2000  ». Comparez chaque fait avec la page de l'organisme qui a publié les données. Si l'unité ou la valeur « sans donnée » n'est indiquée nulle part, la ligne doit le dire et ne pas deviner.
3. Si vous avez un raster JPEG 2000 de classes (une carte d'occupation du sol), ajoutez-le aussi. Il doit dire « This raster looks like classes, not heights  », et aucun terrain n'en est construit.

À recopier si c'est différent : une capture de la liste, le texte des lignes JPEG 2000, et ce que l'organisme dit de l'unité et de la valeur « sans donnée  ».

**CO-102. Un très grand raster JPEG 2000 : d'abord un aperçu, puis seulement votre zone.**

1. Ajoutez un raster JPEG 2000 de milliards de cellules (un fichier de plusieurs gigaoctets). La première fois, cela peut prendre une minute ou plus : notez les secondes. Appuyez sur Échap pendant ce temps : cela doit s'arrêter en une seconde environ. Ajoutez le même fichier de nouveau : c'est instantané.
2. Vous devez voir la ligne « JPEG 2000 detail » dire que tout le raster est lu à une finesse plus basse et vous demander de choisir une zone.
3. Choisissez sur la carte une zone de quelques centaines de mètres et appuyez de nouveau sur *Examiner*. La ligne doit maintenant dire que la zone a été lue en pleine finesse. Appuyez sur *Construire* : Rhino reste utilisable et le résultat est vérifié.
4. Dans Rhino, mesurez la largeur du modèle : elle doit égaler la largeur que vous avez choisie. Mesurez la hauteur d'un objet que vous connaissez (un bâtiment ou une colline).

À recopier si c'est différent : la taille du fichier, les secondes de la première et de la deuxième lecture, si Échap l'a arrêtée, le texte de la ligne « JPEG 2000 detail » avant et après le choix de la zone, et vos mesures comparées aux valeurs connues.

**CO-103. La première ouverture d'un très grand raster JPEG 2000 : secondes, mémoire et Échap.**

1. Fermez les autres gros programmes. Notez la mémoire de l'ordinateur, ce qui est libre et le nombre de cœurs. Rendez la première ouverture vraiment première, comme le dit l'étape complète CO-103 (elle nomme le dossier d'index à supprimer pour Windows et pour Mac).
2. Appuyez sur *Ajouter des fichiers...*, choisissez le raster et lancez un chronomètre en appuyant sur Ouvrir. Vous devez voir la ligne « Lecture de l'index JPEG 2000 : N % » monter en trois parties. Notez les secondes où elle montre 4 %, 30 % et 100 % pour la première fois, et celles où le fichier apparaît dans la liste. Dans le Gestionnaire des tâches (ou le Moniteur d'activité sur un Mac), notez le plus grand chiffre de mémoire de Rhino, et son chiffre avant.
3. Retirez le fichier et ajoutez-le de nouveau. Quand la ligne montre environ 50 %, appuyez une fois sur Échap. Elle doit s'arrêter en une seconde environ et dire que la lecture est annulée. Notez les secondes ; plus de 3 secondes est un échec à signaler.
4. Si un message dit que le fichier a « code-blocks in one band » et doit être réécrit avec des précincts, ne refaites pas l'étape : recopiez la phrase.

À recopier si c'est différent : toutes les secondes et tous les chiffres de mémoire notés, et la phrase d'un message s'il en est apparu un.

**CO-104. Le lieu habité le plus proche d'une position que vous tapez.**

1. Ouvrez le panneau (`TerrainPanel`). Dans la zone *Où ?*, tapez la latitude et la longitude d'un lieu que vous connaissez, par exemple `46.95, 7.45`, et appuyez sur *Aller*. Vous devez voir sous la ligne « Trouvé :  » une ligne qui commence par « Lieu habité le plus proche :  » avec un nom, une distance et une direction. Vérifiez sur une carte.
2. Appuyez sur *Centrer la zone ici*. Une deuxième ligne « Lieu habité le plus proche :  » doit suivre « Zone placée autour du lieu  ».
3. Tapez le nom d'un lieu, par exemple `Bern, Switzerland`, et appuyez sur *Aller*. Il ne doit y avoir aucune ligne « Lieu habité le plus proche  », car le nom est déjà un lieu.
4. Tapez `0, -140` (pleine mer). Vous devez voir « Lieu habité le plus proche : aucun à moins de 500 km  ».
5. Lancez `TerrainLocate` et tapez la latitude et la longitude d'un lieu que vous connaissez. La ligne de commande doit afficher une ligne qui commence par « Lieu habité le plus proche :  » après la ligne qui dit que le lieu est enregistré.

À recopier si c'est différent : le texte d'état de chaque action, en texte ou en capture, et les lignes de la ligne de commande de la dernière action.

**CO-105. Ajouter des fichiers et Ajouter un dossier : ce que dit la liste pour chaque fichier, dossier et erreur.**

1. Lancez `Terrain`. Sur la première page, lisez la ligne grise sous les boutons. Elle doit dire que *Ajouter un dossier* lit tous les fichiers du dossier et de tous ses sous-dossiers.
2. Appuyez sur *Ajouter un dossier...* et choisissez un dossier avec des fichiers LiDAR ou GeoTIFF dans deux ou trois sous-dossiers. Vous devez voir « Lecture ... » avec une barre tout de suite, puis une ligne par fichier avec un état clair (utilisable, demande un système de coordonnées, illisible, ignoré), et une ligne qui commence par « N fichiers lus dans ... » et dit combien étaient dans le dossier lui-même et combien dans les sous-dossiers. La phrase au-dessus de la liste compte les mêmes fichiers.
3. Appuyez sur *Ajouter un dossier...* et choisissez un dossier vide. Vous devez voir une ligne « Le dossier ... ne contient aucun fichier » avec une prochaine étape.
4. Appuyez sur *Ajouter des fichiers...* et choisissez un fichier déjà dans la liste. Vous devez voir « ... est déjà dans la liste, il n'a donc pas été ajouté une seconde fois  », et pas de seconde ligne pour ce fichier.
5. Choisissez un dossier de quelques centaines de fichiers et notez les secondes jusqu'à ce que la liste soit complète. La fenêtre doit rester utilisable. Appuyez sur Échap au milieu : ce qui était lu reste, et une ligne dit « La lecture de ... a été arrêtée : N fichiers sur M ont été lus  ». Ajoutez de nouveau le dossier pour lire le reste.
6. Ajoutez un fichier de 0 octet, un fichier qu'un autre programme a ouvert, et un fichier dont le nom a des accents. Vous devez voir « ce fichier est vide (0 octet)  », « ce fichier est ouvert dans un autre programme » et le nom tel quel, chacun avec une prochaine étape et sans texte technique. Ajoutez le fichier de métadonnées d'un raster (par exemple `nom.tif.xml`) sans le raster : la ligne doit dire avec quel fichier de données il va et que celui-ci n'est pas là.

À recopier si c'est différent : une capture après les deuxième, troisième, quatrième et cinquième actions, les secondes de la cinquième avec le nombre de fichiers, le texte exact des lignes de la sixième action, et une capture de toute ligne vide, qui dit seulement « illisible » sans raison, ou qui montre du texte technique (un chemin, « Exception » ou un code).

## 14. Ce qu'il ne fait pas

- Il ne fabrique pas de données. Le modèle n'est pas plus précis que les données qu'il lit, et le rapport dit à quel point le modèle correspond à ces données.
- Il ne devine ni un pays ni un système de coordonnées, et il ne choisit pas de zone pour vous quand vos données dépassent une petite dalle.
- Il ne donne pas de valeurs de dimensionnement. Le rapport de site (météo, climat, sol, risques) est une aide pour les premières réflexions, pas un relevé ni une base de calcul.
- Le tableau des plantes est approximatif, et les listes d'espèces indigènes et envahissantes sont larges. Vérifiez-les localement avant de planter.
- Il ne fonctionne pas sur Rhino 7 ou plus ancien.
- Ses auteurs ne l'ont pas exécuté dans Rhino (partie 1).

## 15. Les mots que vous allez rencontrer

| Mot | Sens |
|---|---|
| Données d'altitude, MNT | Les hauteurs du sol sur une grille régulière |
| MNS | Les hauteurs du dessus de tout : sol, toits, arbres |
| LiDAR, nuage de points | Un relevé au laser : des millions de points mesurés (fichiers LAS, LAZ, COPC) |
| Dalle | Un morceau rectangulaire d'un grand jeu de données (en anglais : *tile*) |
| Nœud | Un point de la grille |
| Valeur absente | Un endroit où le fichier n'a pas de valeur (en anglais : *nodata*) |
| Système de coordonnées | La règle qui transforme des positions sur Terre en nombres ; EPSG en est un catalogue |
| UTM | Une famille de fuseaux de carte, numérotés, au nord et au sud |
| Point d'ancrage terrestre | La latitude et la longitude que Rhino garde pour l'origine de votre modèle |
| Vérifié | Le modèle a été comparé aux données et les dix contrôles ont réussi |
| Fournisseur | Un organisme qui publie des données ; le plug-in liste sa licence et son crédit |
| Provenance | La trace de l'origine des données, avec leur licence et une somme de contrôle |
