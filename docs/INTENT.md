# Natural-language commands (Terra.Intent, command `TerrainDo`)

English and French, any place on Earth. A request is turned into an **operation with values**, then into a **plan** that is always shown before anything is applied, runs in one undo record and can be taken back whole.

## Parts

| Part | Where | Rhino needed |
|---|---|---|
| Text, numbers, units, times, dates, relative quantities (`2 years older`, `20 percent taller`, `twice as old`) | `Text.cs`, `Quantities.cs`, `Temporal.cs`, `Relative.cs` | no |
| Lexicon (verbs, nouns, colours, garments, activities, animals, trees from the species table, roof shapes, formats) | `Lexicon.cs` | no |
| Clause splitting, negation, exclusions, coordination | `Grammar.cs`, `Parser.cs` | no |
| Confidence model | `ConfidenceModel` in `Parser.cs` | no |
| Operations over the modules | `Ops*.cs`, registry in `Operations.cs` | no |
| Plans, undo, session, clarifying questions | `Plan.cs`, `Engine.cs` | no |
| Geometry: `RotateToPeers`, plan orientation, peer finding | `Geometry.cs`, `OpsGeometry.cs` | no |
| Optional online language model | `Llm.cs` | no (the client is plain https) |
| Window model, rotating examples | `DialogModel.cs`, `Examples.cs` | no |
| Messages 1110-1119 | `IntentMessages.cs` | no |
| Rhino shell: scene reading, turning/moving/scaling | `src/Terra.Rhino/Terra.RhinoBuild/RhinoIntent.cs` | compile-only |
| Hosts that call the module commands | `src/Terra.Plugin/Terra.Plugin/IntentHosts.cs` | compile-only |
| Command and window | `TerrainDo.cs`, `src/Terra.UI/Terra.UI/IntentDialog.cs` | compile-only |
| Settings | `IntentOptions` in `Terra.Core`, `Job.Intent`, catalog entries `Intent.*` | no |

## How a request is read

1. `TextTools.Prepare` straightens quotes and keeps a non-breaking space only between digits (it is a thousands separator there). `TextTools.Detect` picks English or French from the function words and accents, the window's language breaks ties.
2. `Tokenizer` cuts the text into words, numbers, clock readings (`17:30`, `17h30`, `9 h`) and dates (`2026-07-04`, `21/06/2026`). Numbers use the separators of both languages; a notation that can mean two things (`1.500`, and `1,500` in French) carries both values.
3. `ClauseSplitter` cuts the sentence at `then`, `puis`, a sentence end, `and`/`et` before a new verb, `but`/`mais`, and before a negation after a comma. `add a dog and a cat` becomes two clauses; `a man in black trousers and a white shirt` stays one. Fragments that only say what is *not* wanted (`not an oak`, `pas un chat`, `instead of a dog`) are attached to the clause next to them as exclusions.
4. `Negation.IsProhibition` finds refusals (`don't`, `never`, `stop adding`, `no trees`, `ne ... pas`, `jamais`, `arrête d'ajouter`, `sans rien ajouter`). A refused clause never becomes a call.
5. Every operation reads the clause (`IntentOperation.Match`) and returns a score, a call (values in metres, degrees, years) and possibly a question. `QuantityFinder`, `RelativeFinder`, `Temporal` and `Lex` do the shared work.
6. The best operation wins; two operations within 0.1 of each other become the question *"your request could mean two things"*. Calls of an operation that can merge (an edit with two changes) become one; two different values for one slot are a conflict question.
7. The confidence is `trigger x coverage x margin x flags`. *Coverage* is 1 when every content word was explained, 0.75 with one unexplained word, 0.6 with two, 0.45 with more. A negation word nobody used halves it. At 0.85 or more the plan is shown as *confident*, from 0.55 as *probable* (with a warning), below that a question is asked. The bands only change the wording: **every plan is shown and confirmed**.

## Numbers, signs, directions and moments (audit fix round)

These rules were added after the audit AUD-1 found plans that were confidently wrong. Each has tests in `IntentFixRoundTests` and phrases in the dev sets.

* **Signs.** A hyphen glued to a number and not glued to a number or word before it (`-30`), `minus`, `negative`, French `moins` directly before a number (not `au moins 3`, `deux fois moins`) is a sign: `Quantity.Negative`, and the value keeps it into the call (`rotate it -30 degrees` is `angle=-30`, a clockwise turn; `move it -2 m north` is 2 m south). Where the value cannot be negative (a height, an age, a count) or the sign contradicts a comparative (`make her -3 years older`), the layer **asks** and offers the positive reading; it never plans the value without its sign. A hyphen between two numbers (`20-30`) is a range, not a sign.
* **Ranges.** `20-30 people` is read as its middle (25) with an assumption shown with the plan ("The range 20-30 was read as its middle, 25"); when the middle is not a whole number where a whole number is needed (`2-3 people`) the layer asks "2 or 3?".
* **Left and right.** An angle is positive when it turns **counter-clockwise as seen from above** (plan view). `to the right`, `right`, `à droite`, `vers la droite` mean **clockwise as seen from above** (a negative angle); `left`, `à gauche` counter-clockwise. A sign together with a direction word (`-30 degrees clockwise`) asks, and so does left or right tied to a camera, a screen, a view or "my" side (`to my right`, `à ma droite`): from there the answer is not the same, so the question offers both turns. **Two direction words that name opposite ways** (`30 degrees to the right, counterclockwise`, `vers la droite dans le sens inverse des aiguilles`) ask as well (second audit, N-8); two that agree (`to the left, counterclockwise`) act. Questions in French use the decimal comma and French unit words (`« -3 ans »`, `Augmenter de 0,1`; N-9).
* **Comparatives.** `half`/`moitié`/`demi` with `less`, `moins`: half as much (x 0.5); with `more`, `plus`: half as much again (x 1.5). `deux fois moins grand` divides by two, `trois fois moins` by three.
* **Lengths.** `1m80`, `2m10`, `1m05` are metres and centimetres (a glued number, then `m`, then exactly two digits); `1m8`, `2m1` (one digit glued to the `m`) are **tenths of a metre**, 1.80 m and 2.10 m (second audit, N-11); spaced out, `1 m 8` stays 8 centimetres; `50m2` is not split.
* **Spelled numbers.** `one hundred and twenty`, `trois cent vingt et un` are one number (the clause splitter no longer cuts at that `and`/`et`); `half a dozen` and `une demi-douzaine` are 6. Groups after a number multiply: `two dozen`, `2 dozen`, `deux douzaines` are 24, `trois dizaines` 30. A round figure of the `-aine` family (`une vingtaine`, `trentaine`, `quarantaine`, `cinquantaine`, `soixantaine`, `quinzaine`, `huitaine`, `centaine`) and `a couple (of) dozen` are read as that number exactly, and the plan says so ("une vingtaine means about 20; exactly 20 are used"). `dozens of`, `hundreds of`, `a few dozen`, `des centaines de`, `quelques douzaines` name no number: the layer asks how many (second audit, N-10).
* **Moments of the sun.** `at sunrise`, `at sunset`, `au lever du soleil`, `au coucher du soleil`, `at solar noon` are resolved with the sun module for the place of the sentence (or of the document) and the day (today when none is given): the time is put in the call and the assumption is shown ("Sunrise in Bern on 2026-12-21 is 08:13 local time"). No place, `after sunset`, or a day on which the sun does not rise or set (polar day or night) asks.
* **24:00** is the end of the day: 00:00 of the **next** day, stated in an assumption. `00:00` is the start of the day.
* **Coordinates** keep their signs: `go to -33.0472, -71.6127` (also `-33,0472 ; -71,6127`).

## Operations

Every operation has an id, a name and examples in English and French, a list of values with types and ranges (`SlotSpec`), a matcher, and a planner. Values are in metres, degrees, years; dates `yyyy-MM-dd`, times `HH:mm`; a number value may be relative (`age.add`, `height.scale`).

| Module | Operations |
|---|---|
| Materials | `material.apply`, `material.adjust`, `material.undo`, `material.list`, `sky.set` (read by `MaterialNl`, run through `IMaterialHost`) |
| Figures | `figure.add_person`, `figure.add_animal`, `figure.add_crowd`, `figure.edit` (through `FigureEditor`) |
| Flora | `flora.add_tree`, `flora.add_lawn`, `flora.edit_tree`, `flora.edit_lawn` |
| Sun | `sun.set`, `sun.study`, `sun.series`, `sun.query` (the answer is computed with the sun module, nothing is changed) |
| City | `city.edit`, `city.update`, `city.export`, `city.report`, `city.build` |
| AnyPlace | `place.locate`, `place.providers` |
| Geometry | `geom.rotate_to_peers`, `geom.rotate`, `geom.move`, `geom.scale` |
| Intent | `meta.undo`, `meta.cancel`, `meta.help` |
| Terrain | `terrain.build`, `terrain.update`, `terrain.audit`, `terrain.verify`, `terrain.contours`, `terrain.export`, `terrain.probe`, `terrain.settings`, `terrain.set`, `terrain.undo`, `terrain.redo`, `terrain.layers` (`OpsTerrain.cs`; the values are read by `TerrainReader.cs`, checked by `IntentSettings.Validate` with `JobOptions.TrySet`, and the plan runs through `ISettingsIntentHost`, `ITerrainIntentHost` (the command is started with `ScriptLauncher.Defer`, so the command's own prompts are answered by the macro) and `ILayerIntentHost` (`LayerGroups.Plan`: hiding never hides a layer that holds something else)) |
| Environment | `env.report`, `env.weather`, `env.soil`, `env.hazards`: honest stand-ins in the library; `EnvironmentCommandModule` replaces them with operations that open the site report (`TerrainReport`), and `TerrainDo` registers it because the Environment module is built |
| Plants | `plants.suggest`, `plants.garden`: stand-ins in the library; `PlantsCommandModule` wires them to `TerrainGarden`, and `TerrainDo` registers it because the Plants module is built |
| Render | `render.image`, `render.animation`, `render.export`, `render.look`: stand-ins in the library; `RenderCommandModule` wires them to `TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene` and `TerrainLook`, and `TerrainDo` registers it because the Render module is built |

### The values (slots) of the module operations

`env.*`, `plants.*` and `render.*` carry what the sentence says into the window or command they open (`ModuleReaders.cs`, applied by `IntentSettings.ForModule`): the place, units, format and number of days for the site report; light, moisture, soil, style, goal, count and place for the plants; width and height (also `4K`, `1920x1080`, `1500 pixels wide`), quality, view (`from above` is the aerial view), kind, frames, format, mode, and the time, date and place read by the sun reader for the render. A value is validated like in the settings list before the plan is shown; an invalid or out-of-range one is refused with its range and nothing is changed. `terra do` (the command line) registers the same modules as `TerrainDo` (`OperationRegistry.CreateFull()`), so both answer alike.

### Adding the operations of a module that is built later (Environment, Plants, Render: all three are now wired by `EnvironmentCommandModule`, `PlantsCommandModule`, `RenderCommandModule`; the text below is the general way for any later module)

Implement `IIntentModule` in the module's library (it must have a public parameterless constructor and the library must reference `Terra.Intent`):

```csharp
public sealed class EnvIntentModule : IIntentModule
{
    public string Name => "Environment";
    public IEnumerable<IntentOperation> Operations => new IntentOperation[] { new SiteReportOp(), new WeatherOp() };
}
```

Each `IntentOperation` gives `Id` (use the id of the stand-in: `env.report`, `env.weather`, `env.soil`, `env.hazards`, `plants.suggest`, `plants.garden`, `render.image`, `render.animation`, `render.export`, `render.look`), `Match` (read the `Clause`: `c.Has("site")`, `c.Quantities`, `c.Dates` ...), `Slots`, and `Plan` (steps whose `Run` asks `host.Service<IYourHost>()`). `TerrainDo` calls `IntentEngine.DiscoverModules()` when it starts: every `IIntentModule` found in the loaded `Terra.*` assemblies is registered, and a real operation **replaces** the stand-in with the same id. A stand-in never replaces a real operation. A build without a module keeps the stand-ins, which recognise the request and answer *"... is not available in this session: the Render tools are not connected here. Nothing was done."*; they do not guess something else.

## Counts, render moments, sizes and lengths (fix round R, audit QC-8)

* **How many.** A count that is zero, vague or huge asks "How many ...?" instead of planning one: `add 0 dogs`, `add some people`, `add a flock of sheep`, `ajoute plusieurs personnes`, `add a million people`, `plant several oaks` (the answer is typed as a number). `a couple of` and `a pair of` (`un couple de`, `une paire de`) are two. The same rule serves people, animals and trees.
* **Undo a number of steps.** `undo the last two things`, `annule les 3 derniers changements`: up to 20 plans one after the other; the answer says how many were taken back.
* **A render at a moment of the sun.** `render at sunset`, `at sunrise`, `at dawn`, `at dusk`, `au coucher du soleil`, `à l'aube`: the time is computed for the place and the day (civil dawn and dusk are the sun 6 degrees below the horizon) and the plan says so; without a place it asks which place. `in the morning` is taken as 09:00, `in the afternoon` 15:00, `in the evening` 19:00, and the plan states that as an assumption. `in winter`, `en été`: the solstice (summer, winter) or the equinox (spring, autumn) of the hemisphere of the place, stated in the plan. `animate the sun from sunrise to sunset` is the animation of a day.
* **Sizes and lengths.** `render at 4k` (also 8k, 1440p, 1080p, 720p) is a width; `make a 10 second animation`, `une animation de 10 secondes`, `a half minute animation` is a length: it becomes pictures at the default 24 per second (240 for 10 seconds), up to 41 seconds. A number that carries such a unit is never read as a clock time.
* **Other things that were not understood** and now are: `how many hours of daylight on 21 December`, `how long are the shadows at 5 pm in August` (a metre of height casts X m of shadow), `cover the meadow with a lawn`, `build the terrain with a 50 cm base`, `along the canal` / `le long du canal` as a place, `linden` for the lime tree, `use X for the wall`, `corrugated steel painted black`; an animal that the library does not have (a zebra, a kangaroo) is answered with the twelve that exist.
* **French plans** say the roof, the season and the warnings in French.

## Plans, undo, questions

* `ActionPlan.Preview` gives the text shown to the person; `Confirm` is only possible after `Preview`; `Apply` refuses a plan that was not shown and confirmed, and runs once.
* `Apply` opens one undo record through the host (`BeginPlan`), runs the steps, and on a failure takes back what was done (`UndoPlan`) and says so. `Undo` after success takes back the whole plan with one call.
* Steps that only answer (`sun.query`, `place.providers`, `city.export`) are read-only: no undo record.
* A question carries options (buttons) and, where a typed answer is valid, a free slot (a species, a place). `IntentSession.Choose` and `Answer` complete the call, validate it with the operation, and plan it.

## Geometry: `geom.rotate_to_peers`

`RotateToPeers.Compute(part, peers)` works on plain numbers: the plan position, the direction of the long side (0 to 180 degrees counter-clockwise from +X), the length and width of each part (`PlanOrientation.FromPoints` finds them from the vertices with the smallest enclosing rectangle). Peers with a direction vote with the doubled-angle mean (so 179 and 1 degrees agree), weighted by length and elongation. If they agree (concentration 0.9 or more) that direction is the target (`dominant`); if they disagree but the part sits between neighbours on a smooth path, the line through its nearest neighbours is used (`local`, curved fences); peers without a direction of their own (posts) give the line through their centres (`line`); otherwise the result is a named failure (`PeersDisagree`, `PeersHaveNoDirection`, `NoPeers`, `PartHasNoDirection`) and nothing is guessed. The turn is the smallest one, in [-90, 90) degrees, about the part's own centre; the distance of the part from the line of the others is reported but the part is never moved. `PeerResolver` finds the peers: same group, else same layer, else same name stem, else the nearest of the same kind. The Rhino shell (`RhinoGeometryHost.RotateAbout`) applies the result with `Transform.Rotation` about the vertical axis; lengths are converted with `RhinoUnits`.

## Optional online language model

Off by default. `LlmGate.Check` is evaluated every time: switched on, consent to the current text (`LlmDisclosure.Version`), an https address without credentials, and a key in the environment variable named by `Intent.LlmKeyVariable`. The helper is asked only when the built-in grammar returned *not understood* or a low-confidence question (never for a refusal, never for an understood request). `LlmRequestBuilder` builds the body: the sentence, the catalogue of operations and value names, the date, the language. The window's *Show exactly what would be sent* prints the same bytes. The answer goes through `LlmResponseReader`: each call must name an existing operation, pass `Validate` (known values, types, ranges), and stay below six calls; a partly invalid answer is dropped whole; the result is capped at *probable* and is still previewed and confirmed. The request runs on a worker thread. No key is bundled and none is ever written to the settings.

## Held-out sets

`tests/Terra.Tests.Unit/Intent/Data/heldout_en.txt` (302 phrases) and `heldout_fr.txt` (307) were written before the parser existed and are frozen by SHA-256 (`IntentHeldOutTests`). The first run is recorded in `docs/INTENT_HELDOUT.md`. A second, new held-out round (`heldout2_en.txt`, `heldout2_fr.txt`, 124 phrases written during the fix round) is frozen by its own SHA-256 and was run once after the fixes were final; both rounds and their honest results are in `docs/INTENT_HELDOUT.md`. The parser was developed and fixed on `dev_en.txt` and `dev_fr.txt` only.

## Trying it without Rhino

`terra do "make the selected building 3 m taller" --select building` (and `--lang fr`, `--today 2026-03-15`, `--site 46.95,7.45`, `--trace`) prints how a request is understood, the confidence band, the question or the plan text in the language of the request. Nothing is applied.

## What is not verified

The Rhino layer (`RhinoIntent.cs`, `IntentHosts.cs`, `TerrainDo.cs`, `IntentDialog.cs`) compiles against RhinoCommon 8.0.23304.9001 and has never been run: the owner runs the steps of `docs/RHINO_VERIFICATION.md`, section "Say it in words". The online language model was only tested against a fake client; no network call is made by any test. The grammar is rule-based: it covers the operations above and the phrasings of the dev and held-out sets, not all of English and French.
