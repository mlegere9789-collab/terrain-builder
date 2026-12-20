# tools/i18n: move literal English of the Rhino layer into the string table

`python3 tools/i18n/apply.py` finds every literal English prompt (`SetCommandPrompt`), command-line line (`RhinoApp.WriteLine`) and option name (`AddOption*`) in
`src/Terra.Plugin`, `src/Terra.Rhino`, `src/Terra.UI` and `src/Terra.Gh` and replaces it by `Terra.Core.Localization.T/F("cmd....")` (or `CmdOpt.Pair/Value/List`),
adding the key to `Terra.Strings.Strings.en.json` and `.fr.json`. The French text of a template is looked up in `fr_templates.py` (keyed by the English template, with
`EN_FIX` for texts that had internal ids), the French label of an option in `opts_fr.py` (ASCII letters and digits only: it is typed in macros).

* `python3 tools/i18n/apply.py --dry` lists the templates, the ones with no French yet (`MISSING FR`) and the arguments that still hold English words.
* After a merge that brings new literal prompts, take the other side's version of the conflicted file, run the script again, translate what `MISSING FR` lists, and
  the guard test `Terra.Tests.Ux.LiteralEnglishGuardTests` shows what is left.
* Idempotent: a file that is already converted is not touched again.
