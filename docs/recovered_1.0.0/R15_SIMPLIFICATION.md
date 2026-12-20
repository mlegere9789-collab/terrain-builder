# R-15: which terrain-simplification algorithm (plan section 3.7)

Question: right-triangle bisection (RTIN) or greedy Delaunay insertion, compared on error control, speed and crack-freedom. Closed by a prototype of both and a measurement, repeated by `TerrainSimplificationComparisonTests` (the test fails if the result below changes).

* **Greedy Delaunay insertion** is the product (`Terra.Surface.AdaptiveTin` / `TinEngine`): vertices are a subset of the source nodes, every window-boundary node is kept, predicates are exact.
* **RTIN** (Evans et al.; error of each hypotenuse midpoint propagated bottom-up from the two children, as in the Martini formulation) is a test-only prototype in `TerrainSimplificationComparisonTests`. It needs a square lattice of 2^k + 1 nodes.

Measured on two 129 x 129 node surfaces (E-1027 tutorial tile = GD1; a steep synthetic relief standing in for GD3, whose real tile is not in the repository), for e = 0.05, 0.10, 0.25 m. "Max node error" is measured independently at every source node of the finished mesh with `Verifier.ResampleNodes`.

| Surface | e (m) | RTIN faces | RTIN max node error (m) | greedy faces | greedy max node error (m) | RTIN ms | greedy ms |
|---|---|---|---|---|---|---|---|
| GD1 | 0.05 | 18,133 | **0.0681** | 12,438 | 0.0499 | 3.9 | 151 |
| GD1 | 0.10 | 13,033 | **0.1443** | 7,688 | 0.0999 | 1.8 | 73 |
| GD1 | 0.25 | 6,394 | **0.3652** | 3,604 | 0.2493 | 2.9 | 46 |
| steep | 0.05 | 18,701 | **0.0520** | 17,498 | 0.0500 | 2.0 | 93 |
| steep | 0.10 | 12,345 | 0.0999 | 9,826 | 0.1000 | 2.5 | 24 |
| steep | 0.25 | 4,071 | **0.2811** | 4,002 | 0.2500 | 1.7 | 14 |

Result (the same on every run, timings vary):

* **Error control**: greedy insertion keeps every node within e in all six cases (the plan's AC-5). RTIN exceeded e in five of six, by up to 46 %: the error at a hypotenuse midpoint, even propagated from the children, is not the error of every node under a coarse triangle, because the errors of nested bisections add up.
* **Faces**: greedy needs 1.02 to 1.7 times fewer faces for the same bound.
* **Crack-freedom**: both are crack-free (no T-junction, no overlap, the triangles cover the lattice exactly); in RTIN by construction, in greedy because it is a Delaunay triangulation with every boundary node kept.
* **Speed**: RTIN is 8 to 46 times faster; at the sizes of the plan (an exact bound on millions of nodes, built in seconds) greedy insertion is fast enough and its time is dominated by I/O.
* **Constraints**: RTIN works only on square 2^k + 1 lattices (the plan's areas are arbitrary rectangles, circles and polygons), cannot honour break lines or detail zones, and cannot keep all boundary nodes so that neighbouring blocks and the solid's walls match exactly.

Decision: greedy Delaunay insertion (already the implementation); RTIN stays a prototype in the tests.
