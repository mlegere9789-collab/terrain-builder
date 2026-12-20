# Message codes

Codes of the city module (M1). Wording lives in the message catalog (`Terra.Strings.Strings.en.json` and `.fr.json`, keys `msg.<code>.en|fixen|text|fix`); `scripts/gen_city_strings.py` writes it. `CityMessageCatalogTests` checks that every code below has English and French text with the same placeholders.

Range reserved for the city module: E/W/I 900 to 939. The ranges named in the common brief (1040-1139, 1203) belong to the other modules; the city codes took the next free numbers of the catalog, which had nothing from 900 up.

| Code | Severity | Meaning |
|---|---|---|
| E900 | Block | No points were found for the city |
| E902 | Block | The points are in degrees; a city is built in metres (a metric system is suggested) |
| E903 | Block | A tile does not fit the memory budget |
| E904 | Block | No city object with that id |
| E905 | Block | The object is locked |
| E906 | Block | The new outline is not a valid area |
| E908 | Block | Unsupported export format |
| E909 | Block | An exported file failed its own check (nothing written) |
| E910 | Block | The stored city or city file could not be read |
| W900 | Warn | The points had no usable classes; classified from shape and height |
| W901 | Warn | The file marks the ground only; buildings and plants told apart here |
| W902 | Warn | Low point density: roofs become blocks |
| W903 | Warn | N buildings could not be given a real roof |
| W904 | Warn | Coordinates in feet (or other unit) converted to metres |
| W905 | Warn | Vertical unit differs from the horizontal one |
| W906 | Warn | The area was built in tiles |
| W907 | Warn | Edited objects were kept on update |
| W908 | Warn | No ground points: ground assumed flat |
| W909 | Warn | No building found |
| W910 | Warn | Edited objects no longer match the new data |
| W911 | Warn | No bridge deck class: bridges found from their shape |
| I900 | Info | City built: buildings, other structures, points |
| I901 | Info | City updated: unchanged, changed, new, removed |
| I902 | Info | Exported to a file |
| I903 | Info | An object was changed |

A missing coordinate system uses the existing `E201` (nothing is assumed).
