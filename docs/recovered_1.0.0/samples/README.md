# Scripting samples

- `python/build_e1027.py` builds, verifies and exports the E-1027 example through the public `Terra.Pipeline.TerraApi` class (no Rhino needed).
- `python/rhino_macro.py` drives the Rhino commands and their options from Rhino's script editor.
- `rhinoscript/terrain.rvb` is the same macro in RhinoScript (VBScript) form.
- From the shell: `terra build job.terrajob --set Surface.MaxError=0.02`.

Every setting is addressed as `Group.Setting` (see the manual's settings reference or run `terra options`).
