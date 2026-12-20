# Message codes

Codes follow the original allocation (E blocks, W warns, I informs). Text lives in `src/Terra.Core/Terra.Strings.Strings.en.json` and `.fr.json` as `msg.CODE.en`, `.fixen`, `.text` and `.fix`.

| Range | Module | Notes |
|---|---|---|
| 1040-1049 | AnyPlace | |
| 1050-1059 | Environment data | |
| 1060-1079 | Plants | |
| 1080-1099 | Render | |
| 1100-1109 | **Sun and shadow (M2)** | allocated and used, see below |
| 1110-1119 | gaps (natural-language layer and other) | free for the Intent module |
| 1120-1139 | audit-fix round | |

## 1100-1109 Sun and shadow

| Code | Severity | Meaning | Where |
|---|---|---|---|
| W1100 | warn | the time zone was chosen from the nearest known place and may be wrong near a zone border | `SunSiteResolver` |
| W1101 | warn | no zone is known for this place (open sea); the clock follows the longitude | `SunSiteResolver` |
| I1102 | info | polar day on the studied date | `TerrainSun` |
| I1103 | info | polar night on the studied date | `TerrainSun` |
| E1104 | block | the place of the model is unknown (no Earth anchor, no Terrain Builder stamp, place not manual) | `SunSiteResolver`, `SunWizardModel` |
| E1105 | block | a typed date or time is invalid; the evidence names the setting (`Sun.Date`, `Sun.Time`, `Sun.FirstDate`, `Sun.LastDate`, `Sun.SeriesTimes`, `Sun.TimeZone`) | `SunInput` |
| W1106 | warn | north is not set in the document: the model +Y axis is taken as north | `SunSiteResolver` |
| W1107 | warn | a study was made coarser (larger step) to stay under the ray budget | `SunPlanner` |
| E1108 | block | the year is outside 1 to 6000 | `SunInput` |
| E1109 | block | nothing in the document can cast a shadow | `TerrainSunStudy` |
