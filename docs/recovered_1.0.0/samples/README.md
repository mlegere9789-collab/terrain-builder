# Scripting samples

- `python/build_e1027.py <package folder>` builds, verifies and exports the E-1027 example through the public `Terra.Pipeline.TerraApi` class (no Rhino needed). `<package folder>` is the unzipped offline folder: the script takes the libraries from its `net7.0` folder and the sample file from its `tutorial` folder (`--where <package folder>` prints the two files it would use).
- `python/rhino_macro.py` drives the Rhino commands and their options from Rhino's script editor.
- `rhinoscript/terrain.rvb` is the same macro in RhinoScript (VBScript) form.
- From the shell: `terra build job.terrajob --set Surface.MaxError=0.02`.

Every setting is addressed as `Group.Setting` (see the manual's settings reference or run `terra options`).
