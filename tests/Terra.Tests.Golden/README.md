# Golden datasets (plan section 10.4)

| ID | Dataset | Where it is tested | Status in this repository |
|---|---|---|---|
| GD1 | the owner's 14 real LiDAR HD tiles with their sidecars | `Terra.Tests.Unit/FixM/Original100SampleTests` (the 1.0.0 tutorial sample, a 300 m crop of one tile) | **The 14 tiles are NOT in this repository** (55.9 million nodes of the owner's data). Only the tutorial crop is, and the documented 1.0.0 results of that crop are asserted. The tile-level figure of the 1.0.0 audit (136,525 nodata nodes) is asserted on a labelled synthetic replica of the same census. |
| GD2 | analytic surfaces (plane, paraboloid, sinusoid, saddle) on a 0.5 m grid | `Gd2AnalyticTests` | generated |
| GD3 | cliff and step edges | `Gd3CliffTests` | generated |
| GD4 | nodata patterns: single node, strip, large block, edge, corner, all | `Gd4NodataTests` | generated |
| GD5 | mixed step sizes and off-grid tiles | `Gd5MosaicTraps` | generated |
| GD6 | tiles in different zones or vertical datums | `Gd5MosaicTraps` | generated |
| GD7 | corrupted, truncated and hostile files | `Gd7HostileFileTests` | generated |
| GD8 | large synthetic mosaics up to 100 million nodes | `Gd8LargeMosaicTests` | generated (procedural: nothing is stored) |
| GD9 | PixelIsPoint and PixelIsArea twins offset by half a pixel | `Gd9Gd10Tests` | generated |
| GD10 | tiles with one-node overlap and one-node gap | `Gd9Gd10Tests` | generated |

Every dataset is a function of its parameters (generated in `GoldenKit`), so it can be regenerated bit for bit on any machine. The thresholds are those of plan section 10.3:
node height difference 0 in exact mode and at most e in adaptive mode, V - E + F = 2 for one block without holes, independent volume within 1e-9 relative, identical geometry hash on repeated builds.

Run: `dotnet test tests/Terra.Tests.Golden -c Release` (about a minute).
