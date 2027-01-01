Change for docs/RENDER.md, section "Panorama, cube map, batch of views and walkthrough", the `panorama` bullet. Replace the text from "Without `--eye`" to the end of the bullet with:

Without `--eye` the eye stands 1.7 m above the terrain in the middle of the scene (inside a building if one stands there), the same place as the ready-made `image --view panorama`. The `street` view measures its eye height and its target from the terrain under them as well; where there is no terrain, or it is lower than the lowest object, the height is measured from the lowest point of the scene.
