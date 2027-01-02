<!-- Fragment of fix round AM for docs/RHINO_VERIFICATION.fr.md (owner step). -->

### CO-109. Images stéréo et reflet d'objectif regardés par une personne

Pourquoi cette étape : ces images sont faites par la ligne de commande et n'ont été comparées que pixel par pixel. Personne ne les a regardées dans un casque.

**Faire et attendre :** (a) Faites une image côte à côte avec `terra render image --view street --stereo` (avec votre lieu) et ouvrez-la dans une visionneuse stéréo d'un casque, réglée sur côte à côte : les objets proches sont devant les objets lointains, pas de vision double sur le sujet principal, la gauche et la droite ne sont pas inversées. (b) Faites `terra render panorama --stereo` et ouvrez-le comme une image à 360 degrés, une image au-dessus de l'autre : le relief est bon vers l'avant ; notez ce qu'il donne sur les côtés et derrière (faible sur les côtés et inversé derrière, c'est attendu). (c) Tournez la vue vers un soleil bas et ajoutez `--flare` : des traits et des taches rondes apparaissent autour du soleil ; tournez-vous à l'opposé : il n'y en a plus.

**Renvoyer :** ce que vous avez vu pour (a), (b) et (c), le casque ou la visionneuse utilisés, et une capture de (c).
