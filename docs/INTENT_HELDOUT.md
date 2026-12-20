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
