#!/usr/bin/env python3
"""Writes the string-table entries of fix round U (QC-7) into src/Terra.Core/Terra.Strings.Strings.{en,fr}.json. Idempotent: a key listed here is set to the value below
(entries of other rounds are never touched; DROP lists keys of the 1.0.0 text that this round replaced).
Run from the repository root:  python3 tools/fixu/add_strings.py"""
import json

EN = "src/Terra.Core/Terra.Strings.Strings.en.json"
FR = "src/Terra.Core/Terra.Strings.Strings.fr.json"

S = {}
DROP = []


def msg(code, en, fr, fixen="", fixfr="", variant=""):
    sfx = "" if variant == "" else "#" + variant
    S["msg.%s.en%s" % (code, sfx)] = (en, en)
    S["msg.%s.text%s" % (code, sfx)] = (en, fr)
    S["msg.%s.fixen%s" % (code, sfx)] = (fixen, fixen)
    S["msg.%s.fix%s" % (code, sfx)] = (fixen, fixfr)


# ---- QC-7 M-1: E202 names the systems that were found
E202_FIX_EN = "Use tiles that share one height system, convert the heights of the others to it in your GIS software before adding them, or build each height system in its own model."
E202_FIX_FR = "Utilisez des dalles d'un seul système d'altitude, convertissez les altitudes des autres dans votre logiciel SIG avant de les ajouter, ou construisez chaque système d'altitude dans son propre modèle."
msg("E202", "The tiles use different height systems: {0} and {1}; they cannot be mixed in one model.",
    "Les dalles utilisent des systèmes d'altitude différents : {0} et {1} ; ils ne peuvent pas être mélangés dans un même modèle.", E202_FIX_EN, E202_FIX_FR)
msg("E202", "The tiles use {0} different height systems: {1}; they cannot be mixed in one model.",
    "Les dalles utilisent {0} systèmes d'altitude différents : {1} ; ils ne peuvent pas être mélangés dans un même modèle.", E202_FIX_EN, E202_FIX_FR, "2")
msg("E202", "The tiles use different height systems.", "Les dalles utilisent des systèmes d'altitude différents.", E202_FIX_EN, E202_FIX_FR, "3")

# ---- QC-7 m-9, m-5: the command line
msg("E1280", "{0} is not an option of terra {1}.", "{0} n'est pas une option de terra {1}.",
    "Check the spelling of the option; \"terra help <command>\" shows the usage of a command.", "Vérifiez l'orthographe de l'option ; « terra help <commande> » montre l'usage d'une commande.")
msg("E1281", "The name \"{0}\" looks like an option, so terra {1} does not use it as a file or folder name.", "Le nom « {0} » ressemble à une option : terra {1} ne l'utilise pas comme nom de fichier ou de dossier.",
    "Give the file or folder name first, or put the output after --out.", "Donnez d'abord le nom du fichier ou du dossier, ou placez la sortie après --out.")
msg("E1282", "The contour interval is {0} m, so no contour line can be drawn.", "L'intervalle des courbes de niveau est de {0} m : aucune courbe ne peut être tracée.",
    "Give a positive interval in metres, for example --interval 5, or set the contour interval in the Style settings of the job.",
    "Donnez un intervalle positif en mètres, par exemple --interval 5, ou réglez l'intervalle des courbes dans les réglages de style du job.")

# ---- QC-7 m-7, m-4: summaries of the help
S["cli.verb.datumnotes"] = ("Notes on heights and datums: general, or for the place you name (--lon and --lat, or --horizontal and --vertical)",
                            "Notes sur les altitudes et les systèmes de référence : générales, ou pour le lieu que vous nommez (--lon et --lat, ou --horizontal et --vertical)")
S["cli.verb.style"] = ("Style presets: list, export, check and apply a look", "Préréglages de style : lister, exporter, vérifier et appliquer un aspect")
S["cli.derived.err.styleusage"] = ("use: style list | export <name> <file.terrastyle> | validate <file.terrastyle> | apply <file.terrastyle> <job.terrajob>",
                                   "utilisez : style list | export <nom> <fichier.terrastyle> | validate <fichier.terrastyle> | apply <fichier.terrastyle> <job.terrajob>")


def main():
    for path, idx in ((EN, 0), (FR, 1)):
        raw = open(path, encoding="utf-8", newline="").read()
        d = json.loads(raw)
        for k in DROP:
            d.pop(k, None)
        for k, v in S.items():
            d[k] = v[idx]
        open(path, "w", encoding="utf-8", newline="").write(json.dumps(d, ensure_ascii=False, indent=1))
        print(path, "set", len(S))


if __name__ == "__main__":
    main()
