<!-- Fragment du lot AN pour docs/RHINO_VERIFICATION.fr.md : ajouter après la dernière étape CO et étendre la liste des blocs en tête jusqu'à CO-110. -->

### CO-110. Ombres des nuages sur le sol et étoiles la nuit

Pourquoi cette étape : ces effets n'ont été vérifiés que sur des images faites sans Rhino. La fenêtre et les boîtes de dialogue de Rhino n'ont jamais tourné ici.

**Faire et attendre :** ouvrez un modèle avec un grand terrain (plusieurs centaines de mètres ou plus) et quelques bâtiments, réglez une vue en perspective qui montre le sol et du ciel, et lancez `TerrainRenderImage` en qualité brouillon. (a) Choisissez un *Jour de l'étude* en été et une *Heure de la journée* de 12:00. Faites une image avec *Nuages dessinés* à 0 et une à 0,5 (sous *Autres réglages*). Avec les nuages, des parties du sol peuvent être à l'ombre. Les taches font des centaines de mètres : si tout le modèle a le même aspect, essayez d'autres valeurs de *Graine aléatoire*. (b) Choisissez une *Heure de la journée* de 23:00, avec *Nuages dessinés* à 0 et *Nuages* à 0 : de petits points lumineux apparaissent dans le ciel sombre. (c) Réglez *Nuages* à 1 : aucun point lumineux.

**Renvoyer :** les images de (a), (b) et (c), et dites si les points lumineux ressemblent à du bruit ou si une ombre a un bord dur ou étrange.
