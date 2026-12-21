# Terra.RefPy: the independent reference (plan 5.2, 10.5)

**English.** This folder holds an *independent* re-implementation, in Python with numpy, of the checks that the plan (section 10.5) names for the differential tests:
**mosaic placement**, **TIN and solid volume**, **contours** and **section areas**, plus the topology of the solid and the nodata census. It does not call, import or load any Terra code.
`run_reference.py` runs Terra's command-line tool as a separate program on synthetic fixtures that it writes itself (its own GeoTIFF writer; analytic surfaces; three labelled frames:
WGS 84 / UTM zones 18S, 37S and 54N; a missing tile and a block of nodata), and compares the *files* Terra wrote (GeoTIFF, OBJ, GeoJSON, CSV) and the numbers it printed with what numpy computes
from the source grids. Where Terra chooses the diagonal of a grid cell by its own rule, the reference computes both diagonals and requires Terra's answer to lie between the two extremes;
the fixtures hold numbers that are exact in float32, so on a plane the two extremes are the same number and the comparison is exact to 1e-9.

| check | what is compared | plan |
|---|---|---|
| M1 | `terra crop` across tile seams, into a missing tile, over a nodata block and past the data: every node equals the numpy placement | T-01 |
| M2 | the same tiles read in the opposite order give the same file | T-06 |
| A1 | the nodata nodes the audit counts equal the nodes of the fixture | A-11 |
| S1a | the OBJ of the solid: every edge in exactly two faces, opposite directions, Euler characteristic 2 | S-01, L-01, Q-02 |
| S1b | every source node of the area is a vertex at its exact position and height | S-01, AC-1 |
| S2 | volume of the OBJ by the divergence theorem = prism volume of the TIN of the source grid; Terra's printed independent volume agrees | L-10, Q-03 |
| C1 | the length of every contour level of Terra's native GeoJSON is inside the bounds of the marching-triangles reference | DG-01 |
| P1a, P1b | the height of every point of `terra profile` is the TIN height of the source grid; the section area above a datum equals the reference's | DG-03 |

```
python3 -m venv .venv && .venv/bin/pip install numpy            # once; nothing else is needed
.venv/bin/python -I tests/Terra.RefPy/run_reference.py --selftest                                   # the reference against hand-computed values
.venv/bin/python -I tests/Terra.RefPy/run_reference.py --terra "dotnet src/Terra.Cli/bin/Release/net8.0/terra.dll"
.venv/bin/python -I tests/Terra.RefPy/run_reference.py --terra "dotnet ..." --only "plane UTM18S" --inject all     # fault injection: must exit 1
```
Exit code 0: everything agrees; 1: a difference (printed with both numbers); 2: the tool could not be run. About 70 seconds. The unit tests (`RefPyTests`) run all of this when `python3` with numpy is on the PATH
(or `TERRA_PYTHON` names the interpreter) and are **skipped with a message, not failed**, when it is not; the tests never install anything.

What this proves, and what it does not: it shows that Terra's mosaic, solids, contours and profiles equal an independent calculation on these fixtures; it does not prove anything about real data
(the 14 real tiles of the plan's golden set GD1 are the owner's) or about Rhino. A reference written by the same team can share a misunderstanding of the plan; that is why it shares no code and why the
formulas are the textbook ones (divergence theorem, prisms, marching triangles, barycentric heights).

**Français.** Ce dossier contient une réimplémentation *indépendante*, en Python avec numpy, des vérifications que le plan (section 10.5) demande pour les tests différentiels : **placement de la mosaïque**,
**volume du TIN et du solide**, **courbes de niveau** et **aires de coupes**, ainsi que la topologie du solide et le recensement des nodata. Elle n'appelle, n'importe et ne charge aucun code de Terra.
`run_reference.py` lance l'outil en ligne de commande de Terra comme un programme séparé sur des jeux d'essai synthétiques qu'il écrit lui-même (son propre écrivain GeoTIFF ; surfaces analytiques ;
trois repères nommés : WGS 84 / UTM zones 18S, 37S et 54N ; une tuile absente et un bloc de nodata), puis compare les *fichiers* écrits par Terra (GeoTIFF, OBJ, GeoJSON, CSV) et les nombres qu'il affiche
avec ce que numpy calcule à partir des grilles sources. Quand Terra choisit la diagonale d'une cellule selon sa propre règle, la référence calcule les deux diagonales et exige que la réponse de Terra soit
comprise entre les deux extrêmes ; les jeux d'essai contiennent des nombres exacts en float32, donc sur un plan les deux extrêmes sont le même nombre et la comparaison est exacte à 1e-9.

Exécution : voir les commandes ci-dessus (`pip install numpy` dans un environnement virtuel, puis `run_reference.py`). Code de sortie 0 : tout concorde ; 1 : une différence (avec les deux nombres) ;
2 : l'outil n'a pas pu être lancé. Les tests unitaires (`RefPyTests`) l'exécutent quand `python3` avec numpy est disponible (ou que `TERRA_PYTHON` désigne l'interpréteur) et sont **ignorés avec un message,
jamais en échec**, sinon ; les tests n'installent rien.

Ce que cela prouve, et ce que cela ne prouve pas : Terra donne, sur ces jeux d'essai, les mêmes résultats qu'un calcul indépendant ; cela ne prouve rien sur des données réelles (les 14 tuiles réelles du jeu
GD1 du plan appartiennent au propriétaire) ni sur Rhino. Une référence écrite par la même équipe peut partager une erreur de lecture du plan ; c'est pourquoi elle ne partage aucun code et utilise les
formules classiques (théorème de la divergence, prismes, triangles marchants, hauteurs barycentriques).
