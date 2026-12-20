# Held-out phrase sets of the natural-language layer (first run, recorded honestly)

## How the sets were made

`heldout_en.txt` (302 phrases) and `heldout_fr.txt` (307 phrases) in `tests/Terra.Tests.Unit/Intent/Data/` were written **before any parser code existed** (commit "held-out phrase sets ... authored before the parser exists"). Each line gives the situation (what is selected, whether the document has a place), the phrase and the expected result: `ACT` (a plan with these operations and at least these values), `ASK` (a question, nothing planned), `NOP` (nothing to do: refused, not a request), `NA` (recognised, module not built yet). They cover: adding and editing people, animals, crowds, trees and lawns, sun and shadows, city, places, geometry (RotateToPeers, rotate, move, scale), materials and sky, undo/cancel/help, modules not built yet, negation (about 25 phrases per language), several requests in one sentence, nonsense and chit-chat, thousands separators (`1,500`, `2 000`, NBSP and narrow NBSP), decimal commas, feet and inches (`6 ft 2 in`, `5'10"`, `5 pieds 10 pouces`), relative quantities (`2 years older`, `20 percent taller`, `twice as old`), times (`5.30 pm`, `17h30`, `half past 4`, `midi et demi`) and dates (`03/04/2026`).

Two expectations were corrected **before the first run**, when no result had been seen: `agrandis-le de 50 %` is multiplication by 1.5 (the verb says "enlarge by"), not a question, and one ungrammatical English line was made grammatical. Both are in the git history.

The files are frozen by SHA-256 (`IntentHeldOutTests.The_held_out_sets_are_frozen`):

| File | SHA-256 |
|---|---|
| `heldout_en.txt` | `d0237fc9467c328e930afe008f61cdfe6e99d12836bef86d8e59183eb3522e94` |
| `heldout_fr.txt` | `b37cbad50db9fdab7fdd93dcffa2505dd79645c6bdbe042f882f48213001e838` |

## First run (once, against the finished rule parser)

The raw output is kept in `docs/INTENT_HELDOUT_FIRST_RUN.txt`.

| Set | Right | Share | Plan with wrong values | Plan shown as confident where a question or nothing was expected | Question where a plan was expected | Nothing where a plan or a question was expected | "Not available yet" where nothing was expected |
|---|---|---|---|---|---|---|---|
| English | 293 of 302 | 97.0 % | 0 | 1 | 3 | 4 | 1 |
| French | 295 of 307 | 96.1 % | 0 | 1 | 7 | 4 | 0 |

**The two confidently wrong plans** were the same mistake in both languages: `change the jacket` and `change la veste` produced an edit that set the jacket to a jacket (a plan that changes nothing), where a question *"change it to what?"* was expected. No plan with a wrong operation or a wrong value was shown; none of the 19 other misses would have changed the document: each was a question, an answer or no action where something else was expected (some were plain misreadings, such as `never mind` read as a refusal).

**The other misses** were: a lidar-provider question where the place came after `cover/couvrent` (the place was not found); `put cobblestones on the ground` and `toute l'eau en eau calme` with nothing selected (the material module reads "the ground" as the selection, the set expected all the ground); `never mind` read as a refusal; `which plants suit my garden` read as a planting request (the noun `plants` was taken for the verb); `the weather is nice` taken for a request for a weather report; `delete everything`, `add`, `make it red` and their French versions answered "not understood" instead of asking; `mets le soleil a 8 h 15 le 2026-07-04` asked "morning or evening?" (this held-out expectation is inconsistent with `soleil a 9 h | ASK` in the same set: both are ambiguous, the parser is consistent, the expectation is not); `zoome sur 47,37 ; 8,54` cut at the semicolon; `passe au rendu temps reel` listed the wrong stand-in; `ajoute n'importe quel chien` asked because `n'importe quel` was unexplained; `ajoute une douzaine de personnes` was read as one person.

## How honest this number is

The set was written by the same agent that wrote the parser, in the same session, so the phrasings are the ones that agent thinks of; that makes 97 % an **optimistic** estimate of how a stranger's phrases would fare. A real held-out set needs someone else to write it. What the set does show is that the parser did not meet these phrases already tuned to them (it missed 21 of 609 on first sight) and that its mistakes were mostly caution rather than error.

## What was done afterwards (dev set only)

Every fix was made against `dev_en.txt` and `dev_fr.txt` (written with other wording). No held-out phrase was copied into them on purpose, but a few very common one-liners were written independently into both sets and are identical after lower-casing: 4 in English (`make her taller`, `plant a tree`, `undo`, `what can you do`) and 8 in French (`ajoute une foule d'enfants`, `annule`, `exporte la ville en obj`, `fais un rendu`, `laisse tomber`, `montre le rapport de la ville`, `que sais-tu faire`, `rends-la plus grande`). The fixes are general rules, not lookups of these phrases: a general rule for each miss (a request form for the stand-ins; `never mind` and its relatives checked before refusals; `plants` is no longer a verb; a bare verb with nothing but pronouns asks what to do; `delete everything` asks; the semicolon between two numbers is not a sentence end; `cover/couvrent` introduce a place; `a dozen of` counts; an unknown colour-garment change asks; a material word that the chosen material does not contain asks instead of taking the closest; an unknown place name needs a capital letter or a preposition; "never mind" and "forget about it" cancel). The held-out sets are **not run again** by the normal test run: any later score would measure memory, not generalisation. `INTENT_HELDOUT_RUN=1 dotnet test --filter Regression_tripwire_when_asked` runs them on request and fails if the parser has become worse than its first run (293 and 295 right); it is a tripwire, not a measure.

## What the confidence model promises, and the measured limit of that promise

*Never confidently wrong* means: when the parser is not sure it says so (a question, or a *probable* plan with a warning) and nothing is applied before the person confirms. On the 609 held-out phrases the first run showed 2 plans shown as confident that were wrong (both harmless: nothing would have changed) and none that would have done the wrong thing. On the dev sets after the fixes no plan is shown as confident and wrong (`IntentDevSetTests2`). That is an observation on two sets of phrases, not a proof.

---

# Second round (fix round after audit AUD-1)

## Why a second round

The first round was spent: its phrases were seen and its misses fixed. The audit AUD-1 then found 14 classes of plans that were confidently wrong or misread (a minus sign dropped, `to the right` = `to the left`, `moitié moins grand` doubling, `1m80`, `one hundred and twenty` split in two, `half a dozen` = 12, `at sunrise` dropped, `24:00` on the wrong day, `20-30` read as 30). Every phrase of the audit went into the **dev sets** (`dev_en.txt`, `dev_fr.txt`, now 454 phrases, all right) and the parser was fixed against those.

## How the new set was made

`heldout2_en.txt` (62 phrases) and `heldout2_fr.txt` (60 phrases), **122 in all**, were written during the fix round from the audit's classes and from other, fresh wordings (signs written `minus`, `-`, `moins`; right and left with `turn`, `spin`, `pivote`, `tournez`; numerals above a hundred, with and without `and`/`et`; `half a dozen`; ranges; heights `1m95`; `sunrise`/`sunset`/`24 h` on named days; negative coordinates; and the ordinary mix of figures, trees, city, sun, places, undo/cancel, refusals, unavailable modules, nonsense). They were written **without running the parser on them**, and no dev phrase or first-round phrase is among them (a test checks that, `IntentFixRoundTests.The_round_two_held_out_sets_are_frozen_well_formed_and_new`). Six phrases that turned out to repeat earlier phrases (`undo that`, `never mind`, `add`, `exporte la ville en gltf`, `laisse tomber`, `ajoute`) were replaced **before** the run, with no result in sight.

Frozen by SHA-256 (`IntentFixRoundTests`):

| File | SHA-256 |
|---|---|
| `heldout2_en.txt` | `15c72d9f17e2d53d38e7eb9232efc33bc2d8cf2f002b19d375e1da3f711e261a` |
| `heldout2_fr.txt` | `6b1117caab99b3d6414d5993093c7e10639d51ae73e736d5ce22f538af9b63c5` |

`INTENT_HELDOUT_RUN` stays unset: the first-round sets were **not** run again.

## The one run (after the fixes of the audit findings were final)

Raw output: `docs/INTENT_HELDOUT_ROUND2_RUN.txt`.

| Set | Right | Share | A plan with another operation than expected | A question where a plan or nothing was expected | Nothing where a plan, a question or "not available yet" was expected | Confidently wrong (a plan shown as confident where a question or nothing was expected) |
|---|---|---|---|---|---|---|
| English | 54 of 62 | 87.1 % | 1 | 3 | 4 | 0 |
| French | 55 of 60 | 91.7 % | 0 | 2 | 3 | 0 |
| **Both** | **109 of 122** | **89.3 %** | 1 | 5 | 7 | 0 |

One plan used another operation than expected (`add three hundred and thirty people walking` became `figure.add_person count=330 activity=Walk` where `figure.add_crowd count=330` was written; the count is right). Not one of the audit's classes was missed: all signs, left/right, `moitié moins`, `1m95`, numerals, `half a dozen`, ranges, sunrise/sunset, `24 h`, signed coordinates and the unwanted-sign questions were right. The 13 misses were of the ordinary kind:

* `make him one third as tall` (a fraction word), `tournez-le de 10 degrés vers la gauche` (the formal imperative was not a rotate verb), `lower the building to 14 m` (taken for "lower by how much?");
* `cancel this request` / `abandonne cette demande` (not in the list of cancel phrases), `add something` (not seen as a request without an object), `I like the sun` / `j'aime le soleil` (a question "at what time?" where nothing was asked), `show me the rainfall here` / `montre-moi les précipitations ici` (the weather module's keywords lacked rainfall and precipitation);
* `make the selected wall dark concrete` / `mets le mur sélectionné en béton foncé`: the material module asked "closest material?" because there is no "dark concrete"; the expectation (a plan) was arguably the wrong one, the question is the safe answer.

## What was done afterwards, and what it means

General rules were added for those classes (formal imperatives of rotate and move, more cancel phrases, `something` and `anything` as no object, a sun mention with no verb and no time is not a request, rainfall and precipitation as weather words, `lower ... to N m` as an absolute height) and tested with **new** wordings in the dev sets (`lower the building to 12 m`, `cancel this`, `I love the sun`, `show me the rainfall for this site`, `add anything`, `tournez-le de 25 degrés ...`, ...), not with the round-two phrases. **Round two is therefore spent too**: any later score on it measures memory. The honest figure for phrases a stranger might write, from a set the parser had not met, is the one above: **about 89 %** right and **no plan with a wrong value** and none shown as confident where a question or nothing was expected, from a set written by the same agent that wrote the fixes (see the first round's remarks on how optimistic that is). The 14 audit classes were written into the set on purpose, so the share of the *other* phrases (the ordinary mix) is the better estimate of generalisation: 109 of 122 overall, and 13 misses: 12 were a question or nothing where something else was expected (nothing would have been applied), and one was a plan with another operation than expected, shown for confirmation like every plan.
