#!/usr/bin/env python3
"""Appends the string-table entries of fix round R (QC-8) to src/Terra.Core/Terra.Strings.Strings.{en,fr}.json. Idempotent: an existing key is left alone.
Run from the repository root:  python3 tools/fixr/add_strings.py"""
import json

EN = "src/Terra.Core/Terra.Strings.Strings.en.json"
FR = "src/Terra.Core/Terra.Strings.Strings.fr.json"

# key -> (english, french)
S = {}


def msg(code, en, fr, fixen="", fixfr=""):
    S["msg.%s.en" % code] = (en, en)
    S["msg.%s.text" % code] = (en, fr)
    S["msg.%s.fixen" % code] = (fixen, fixen)
    S["msg.%s.fix" % code] = (fixen, fixfr)


msg("W1220", "The time zone was taken as {0} from the zone boundaries, but a zone with another clock lies within {1} km, so it may be wrong.",
    "Le fuseau horaire a été pris à {0} d'après les frontières des fuseaux, mais un fuseau avec une autre heure se trouve à moins de {1} km : il peut être faux.",
    "Check it in TerrainSun, or set \"Time zone\".", "Vérifiez-le dans TerrainSun, ou renseignez « Fuseau horaire ».")
S["env.zone.src.Boundary"] = ("the legal time-zone boundary of the place", "la frontière légale des fuseaux horaires du lieu")

# ---- M9: City (E1222, W1221)
msg("W1221", "The file says its coordinate system is {0}, but {1} was typed. The typed one is used, because you named it; if the file is right, leave the coordinate system out.",
    "Le fichier indique le système de coordonnées {0}, mais {1} a été saisi. Celui qui a été saisi est utilisé, car vous l'avez nommé ; si le fichier a raison, ne saisissez pas de système de coordonnées.",
    "Leave the coordinate system out to use the one inside the file.", "Ne saisissez pas de système de coordonnées pour utiliser celui du fichier.")
msg("E1222", "\"{0}\" is not a known coordinate system code.",
    "« {0} » n'est pas un code de système de coordonnées connu.",
    "Give an EPSG code such as EPSG:32633 (UTM zone 33 north) or EPSG:32719 (UTM zone 19 south), or leave it out to use the system inside the file.", "Donnez un code EPSG tel que EPSG:32633 (UTM zone 33 nord) ou EPSG:32719 (UTM zone 19 sud), ou ne le saisissez pas pour utiliser le système du fichier.")

# ---- M7: plants
S["plants.fit.cold.estimated"] = ("The site is in hardiness zone {0}, estimated from the climate class alone (it can be {2} zones off); this plant needs zone {1}. It is marked down and needs winter protection; a site report gives the real zone.",
                                  "Le site est en zone de rusticité {0}, estimée d'après la seule classe de climat (elle peut se tromper de {2} zones) ; cette plante demande la zone {1}. Elle est pénalisée et a besoin d'une protection hivernale ; un rapport de site donne la vraie zone.")
S["plants.cmd.measuredclimate"] = ("The plants use the climate of the site report saved in this file ({0}, hardiness zone {1}), not the estimate from the climate class.",
                                   "Les plantes utilisent le climat du rapport de site enregistré dans ce fichier ({0}, zone de rusticité {1}), et non l'estimation d'après la classe de climat.")

# ---- m6: clock changes
msg("W1223", "The local time {0} does not exist in {1} that day (the clocks go forward); {2} is used.",
    "L'heure locale {0} n'existe pas à {1} ce jour-là (les horloges avancent) ; {2} est utilisée.",
    "Give a time before or after the clock change.", "Donnez une heure avant ou après le changement d'heure.")
msg("W1224", "The local time {0} happens twice in {1} that day (the clocks go back); the first one, before the change, is used.",
    "L'heure locale {0} se produit deux fois à {1} ce jour-là (les horloges reculent) ; la première, avant le changement, est utilisée.",
    "Give a time before or after the clock change if you mean the second one.", "Donnez une heure avant ou après le changement d'heure si vous voulez la seconde.")

# ---- m7: render options out of range
msg("E1225", "The value {1} of {0} is outside the range {2} to {3}.",
    "La valeur {1} de {0} est hors de la plage {2} à {3}.",
    "Use a value from {2} to {3}.", "Utilisez une valeur de {2} à {3}.")

# ---- m3: terra do --select
S["cli.intent.unknownselection"] = ("Unknown selection \"{0}\". Use none, person, tree, lawn, building, wall or roof.", "Sélection inconnue « {0} ». Utilisez none, person, tree, lawn, building, wall ou roof.")

# ---- additions are appended below by the later steps of the round
EXTRA = []

def main():
    for path, idx in ((EN, 0), (FR, 1)):
        raw = open(path, encoding="utf-8").read()
        d = json.loads(raw)
        added = 0
        for k, v in S.items():
            if k not in d:
                d[k] = v[idx]
                added += 1
        if added:
            open(path, "w", encoding="utf-8", newline="").write(json.dumps(d, ensure_ascii=False, indent=1))
        print(path, "added", added)


if __name__ == "__main__":
    main()
