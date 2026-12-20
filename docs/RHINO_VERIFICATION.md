# What only you can verify in Rhino 8

The Rhino parts of Terrain Builder were compiled against RhinoCommon 8.0.23304.9001 but never run by the builder. Each section below belongs to one module; do the steps of the module you are testing, and send back what each step asks for (command-line text, a screenshot, or a yes/no).

## Trees and lawns (M-FLORA): `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit`

Before you start: open a new file, set **Document Properties > Units** to metres (some steps change it), and build any terrain with `Terrain` (or draw a plane and use it as the terrain: the commands ask you to select it when no Terrain Builder terrain exists).

**FL-1. The commands exist.** Type `Terrain` then Tab: `TerrainTree`, `TerrainLawn` and `TerrainFloraEdit` are listed. Type `TerrainTree` and press Enter. A window titled *Plant trees* opens. *Send back:* yes/no.

**FL-2. The window fits and scrolls.** Make Windows display scaling 150 percent on a 1366 x 768 screen if you have one (otherwise just shrink the window by hand). Check: the whole window is visible, a scroll bar appears when it is too short, the buttons *Exit*, *Back* (greyed out here), *Reset to recommended* and *Next: choose where* stay visible at the bottom, the window can be resized and never becomes smaller than the buttons. Open *More settings*: a search box and the extra settings appear. Type *tolerance* in the search box: only the matching settings remain. *Send back:* a screenshot at the smallest size.

**FL-3. Species search.** Type *oak*, then *chêne*, then *quercus*, then *palm*: the list narrows each time, the first line is the best match, and the lines below the list show the height range, the origin and a sentence such as *Suits the climate here* or *Not suited to this climate*. Press Exit: nothing is created. *Send back:* yes/no and any wrong match.

**FL-4. One tree, standing on the ground.** Choose *English oak*, height 15, Season *Summer*, detail *Medium*, count 1, press *Next: choose where*, click a point on the terrain, press Enter. Expected: an oak appears at the clicked point, its trunk base touches the terrain surface (zoom in on the foot: no floating, no sinking), it is 15 m tall (use `Distance` from the trunk foot to the top, or Properties > Details > bounding box), it is on the layer `Terrain::Trees`, and `Properties` of the tree shows its name and, under *Attribute user text*, the keys `Terra.Flora.Kind` and `Terra.Flora.Data`. Press Undo: the tree disappears. *Send back:* the measured height and a close-up screenshot of the foot.

**FL-5. Many trees, few blocks.** Run `TerrainTree`, species *Small-leaved lime*, height 14, Count 200, pattern *Random, natural*, detail *Medium*; select a closed curve that covers a part of the terrain; press Enter at the "holes" question. Expected: about 200 trees, built in a few seconds with a progress text on the command line, and a message like "200 trees were placed using N shared block definitions" with N below 100. Open `_BlockManager`: the blocks are named `Terra.Flora.Tree....`. Save the file: its size grows by a few megabytes at most. Try again with a hole curve (a pond): no tree stands in it. *Send back:* the command-line text, N, and the file size before and after.

**FL-6. Back and Exit.** Run `TerrainTree`, press *Next*, and at the pick step choose the option **Back**: the window opens again with your settings. Press *Next* again and choose **Exit**: the command ends and nothing is created. Press Esc at the pick step: same. *Send back:* yes/no.

**FL-7. Seasons and hemisphere.** In *Document Properties > Units > Earth anchor point* set the latitude to 52 (north) and the longitude to 5, then plant an *English oak* with Season *Automatic* in July and again with *Winter*: the winter tree is bare. Now set the latitude to -33 (south) and plant with *Automatic*: in July the tree is bare (it is winter there), in January it is in leaf (change the computer date or use *Tree.Date* in *More settings*). Plant a *Japanese cherry* with Season *Spring* and detail *High*: pink blossom on a nearly bare crown. Plant a *Red maple* with Season *Autumn*: red leaves. *Send back:* a screenshot of each.

**FL-8. Leaf shape and colour.** Switch the viewport to **Rendered**. Leaves should look like leaf shapes (not square cards) and autumn trees should be coloured. If you see opaque square cards: open the material *Terrain Flora - Leaf* (Properties > Material) and tell me what the Transparency slot shows (a bitmap named `leaf-broad.png` in `%TEMP%\TerrainFlora`?) and whether inverting the map helps. If a tree is all one green in Rendered mode but coloured in Shaded mode (or the other way round), tell me which. *Send back:* screenshots of both modes.

**FL-9. Planting patterns.** Row: select the pattern *Row along a curve*, spacing 10, and select a curve: trees stand exactly 10 m apart along it, the first at the start of the curve. Grid: pattern *Grid (orchard)*, spacing 20, species *Apple tree*, height 6: a regular grid inside the outline. *Send back:* yes/no.

**FL-10. Units.** Change *Document Properties > Units* to **feet** (and later to **millimetres**) in a new file with a terrain, plant a 10 m tree and measure it: it is 32.8 ft (or 10 000 mm) tall. In a file whose units are *None* the command refuses with a clear sentence. *Send back:* the two measurements.

**FL-11. A lawn.** Run `TerrainLawn`, select a closed curve, then one closed curve inside it as a hole. In the window press *Suggest a mixture for this climate*, set Watering *Sprinklers*, the stripe strength to 1 and *Lawn detail* to *Fine*, and read the *Yearly plan*: twelve months, a water volume, mowings per year, the seed to buy. Press *Make lawn*. Expected: a green mesh follows the terrain (zoom: it floats about 1 cm above it, no flicker), the hole is empty, in Rendered mode light and dark stripes are visible, it is on the layer `Terrain::Lawns`. Check the area printed on the command line against `Area` of the lawn mesh (they should agree). Undo removes it. *Send back:* a screenshot and the two areas.

**FL-12. Lawn far from the origin.** Move the terrain and a lawn to coordinates around 1 000 000 m (or use a terrain built from real data in a projected system) and make a lawn on it: the edges are straight and the surface is smooth (no vertex jitter: the lawn is built with double precision vertices). *Send back:* yes/no.

**FL-13. Edit trees.** Plant 30 trees (FL-5). Select all and run `TerrainFloraEdit`: the window shows the settings of the first tree. Change *Season* to *Winter* and press *Apply changes*: all trees turn bare, the command line says "30 tree(s) updated", and `_BlockManager` shows the new blocks and no unused old ones. Undo restores the leaves. Select two trees, change the height from 14 to 15 only: they are rescaled (no new block when the change is within the size tolerance) and still stand on the ground. Select one tree and change the species: it is replaced by the new species at the same place. Try selecting a tree and a lawn together: a sentence explains that they cannot be edited together. *Send back:* the command-line text.

**FL-14. Edit a lawn.** Select the lawn and run `TerrainFloraEdit`: change the grass mixture (the colours change), the cutting height (only the plan changes; nothing visible), the stripe angle (stripes turn), and the detail to *Coarse* (fewer triangles; check with `_What`). *Send back:* yes/no for each.

**FL-15. Save, close, reopen.** Save the file with trees and a lawn, close Rhino, reopen: the trees are still instances of blocks, `TerrainFloraEdit` still works on them (the records live in the object's user text), and a lawn can still be edited. *Send back:* yes/no.

**FL-16. Cancel a long job.** Plant 1000 trees at detail *High* and press Esc while the progress text runs: the command stops within a second or two, nothing is added to the file, Rhino stays responsive. *Send back:* yes/no and how long it took to stop.

**FL-17. French.** Start Rhino in French (or `_Language`): the three windows, the command-line prompts and options (*Retour*, *Quitter*) and the messages are in French; the option names typed on the command line still work in English. *Send back:* a screenshot of the French window.

**FL-18. Scripted use.** In a Rhino script (`RunScript "-_TerrainTree"` or a Python `rs.Command`) the window does not appear; the saved settings are used and the command asks for the points on the command line. *Send back:* yes/no.

**FL-19. Speed.** On your machine, plant 1000 trees at *Medium* detail in one go and report how long it took and how much memory Rhino uses before and after. The expectation is under 30 seconds and under 300 MB more. *Send back:* the two numbers.
