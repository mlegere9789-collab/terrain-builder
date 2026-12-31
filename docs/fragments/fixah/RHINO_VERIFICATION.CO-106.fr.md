<!-- Fragment du correctif AH pour docs/RHINO_VERIFICATION.fr.md : ajouter après CO-105 et étendre la liste des blocs en tête jusqu'à CO-106. -->

### CO-106. Fichiers de points texte et grilles ASCII : quel système de coordonnées la liste indique, et d'où il vient

Pourquoi cette étape : la fenêtre de l'assistant n'a jamais été lancée dans Rhino ici. Les décisions sont testées sans Rhino ; vous seul pouvez voir la fenêtre et la boîte de choix.

**À faire et à observer :** prenez un petit fichier de points texte (`.csv`, `.xyz` ou `.txt`) et une grille ASCII (`.asc`), avec leur `.prj`. (a) Ajoutez-les à la première page. Chaque ligne doit finir par « (d'après le fichier .prj à côté du fichier) » et nommer le système. (b) Renommez les `.prj`, retirez les fichiers de la liste et ajoutez-les de nouveau. Chaque ligne doit dire « Système de coordonnées inconnu : choisissez-en un » et proposer *Choisir le système de coordonnées...*. Choisissez un système : la ligne doit dire « (choisi par vous) ». (c) Mettez un `.prj` qui contient un autre texte, par exemple le mot « test ». La ligne doit dire que le `.prj` à côté du fichier ne peut pas être lu comme un système de coordonnées, sans texte technique. (d) Avec le bon `.prj` remis en place, utilisez un travail qui nomme déjà un autre système pour le fichier (dans le fichier de travail ou par `Place.Crs`), ou ajoutez les fichiers après *Le même pour tous les fichiers* avec un autre système. Si une remarque « vous avez choisi ... » apparaît, elle doit apparaître une seule fois sur la ligne et dire quoi faire.

**À renvoyer :** une capture après (a), (b) et (c), et le texte exact de la ligne de (d) si une remarque est apparue.
