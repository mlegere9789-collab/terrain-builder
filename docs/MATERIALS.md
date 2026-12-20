# Materials and sky (Terra.Materials)

One-click realistic materials on selected surfaces, and a sky set. Works anywhere on Earth, in any model unit, offline.

## Parts

| Part | Where | Rhino needed |
|---|---|---|
| Library of 82 materials, 14 skies | `src/Terra.Materials` (`MaterialLibrary`, `SkyLibrary`) | no |
| Texture baker (seamless colour, normal, roughness, height) | `TextureBaker`, `PatternSampler`, `Noise`, `Png` | no |
| UV planning by orientation and size in model units | `SurfaceAnalysis`, `UvPlanner`, `MappingPlan` | no |
| Sky baker (Preetham sky, CIE overcast, clouds, sun disc), Radiance .hdr | `SkyBaker`, `RadianceHdr` | no |
| Natural-language operations (English, French) | `MaterialNl`, `MaterialOperations`, `IMaterialHost` | no |
| Undo data, history, PBR pack for other renderers | `MaterialStamp`, `MaterialHistory`, `PbrPack` | no |
| Rhino shell | `src/Terra.Rhino/Terra.RhinoBuild/RhinoMaterials.cs`, `RhinoUnits.cs` | compile-only |
| Commands, window | `TerrainMaterial.cs` (commands `TerrainMaterial`, `TerrainSky`), `MaterialDialog.cs` | compile-only |
| Settings | `MaterialOptions` in `Terra.Core`, `Job.Materials`, catalog entries `Materials.*` | no |

## How a material is applied

1. `RhinoMaterials.TryGetSurface` turns the object into triangles in model units.
2. `MaterialService.Prepare` analyses them (`SurfaceAnalysis`), chooses the material (named, or by orientation and layer name with Auto), and plans the mapping (`UvPlanner.Plan`): one tile covers the real size of the material times the user's size factor, converted with `RhinoUnits.UnitsPerMetre`.
3. `TextureBaker.Bake` draws the maps (worker thread, `NativeStage.Run`, Esc cancels).
4. `RhinoMaterials.FindOrCreate` makes a physically based Rhino material named `Terra <id> <hash>` whose colour, roughness and bump textures are render textures created from bitmaps, which Rhino stores in the document. Materials are found again by name, so 200 objects share one material.
5. `RhinoMaterials.Apply` sets the object's material and a plane or box texture mapping (`TextureMapping.CreatePlaneMapping` / `CreateBoxMapping` with intervals equal to the tile size), and stamps the object with `Terra.Material.*` user strings, including what was there before (so Undo works after reopening a file).

The whole command is inside one Rhino undo record.

## Conventions

* Texture images: row 0 is the top of the image; V grows upwards on the surface; U x V = outward normal.
* Pattern tiles are periodic because every generator uses a whole number of repeats (`PatternSpec.Cols`, `Rows`), and noise has integer periods. Staggered patterns need an even number of rows.
* Roughness maps are 8-bit grey, normal maps OpenGL convention (+Y up). Rhino gets colour, roughness and bump (the height map); the normal map is saved with "Save as image files" for other renderers.
* Sky images: equirectangular, centre column looks north, azimuth grows to the right (east), top row is the zenith, units 8 kcd/m2 per 1.0. `RhinoMaterials.SkyAzimuthOffsetDeg` is the one number to correct if Rhino's mapping puts the sun elsewhere (verification step 15).

## Adding a material

Add one line to `MaterialLibrary.Build` with a generator (`PatternKind`), its repeat counts for a whole real tile, the colours, and English and French names and search words. The tests then check it automatically: unique id, bilingual names, real aspect ratio, even rows, seamless tiling, normals, colour fidelity, and the manual must list it (regenerate the chapter table). Record nothing in PROVENANCE except a fingerprint row: the textures are generated.

## Limits

* Procedural patterns are typical, not photographs of a specific building.
* One material per object: Rhino has no per-face material on a polysurface; the picked face is split off instead (option Split).
* The sky is an analytic model, with noise clouds; it is not a measured sky and it does not follow a real date and place by itself (the Sun module can feed `SkySpec` with a real solar position).
* A leftover texture mapping stays on an object after Undo of a material it did not have before; it is invisible without a textured material.
