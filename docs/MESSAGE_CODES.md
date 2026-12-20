# Message codes

Codes of the original 1.0.0 are listed in `docs/recovered_1.0.0`. This file records codes allocated by the rebuild modules.

## M-MATERIALS (Terra.Materials): 1300 to 1319

Codes from the free range 1300-1319 were used instead of the "next free numbers" 806 and up, because several modules are rebuilt in parallel and each would take 806 first; a distinct block cannot collide when the string catalogs are merged. English and French texts are in `Terra.Strings.Strings.*.json` (keys `msg.<code>.*`), the factories are in `src/Terra.Materials/Terra.Materials/MaterialMessages.cs`.

| Code | Severity | Meaning |
|---|---|---|
| E1300 | Block | No material with this id (shows similar ids) |
| E1301 | Block | The object has no surface to put a material on |
| E1302 | Block | The textures could not be baked (memory) |
| E1303 | Block | No sky with this id |
| W1304 | Warn | A face of a polysurface was picked but the whole object got the material |
| W1305 | Warn | The embedded textures make the document larger (more than 20 MB) |
| W1306 | Warn | The material the object had before was replaced (undo brings it back) |
| W1307 | Warn | The model has no length unit; metres were assumed |
| I1308 | Info | Applied the material to N objects |
| W1309 | Warn | The natural-language request was ambiguous; nothing was changed |
| I1310 | Info | The sky was set as the environment of the document |
| E1311 | Block | The sky image could not be saved |
| W1312 | Warn | Some selected objects have no surface and were skipped |
| I1313 | Info | Restored the previous materials of N objects |
| W1314 | Warn | Nothing to undo: the objects carry no Terrain Builder material |

Codes 1315-1319 are reserved for this module.
