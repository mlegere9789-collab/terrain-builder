#!/usr/bin/env python3
"""Appends the string-table entries of fix round T (QC-10) to src/Terra.Core/Terra.Strings.Strings.{en,fr}.json. Idempotent: an existing key is left alone.
Run from the repository root:  python3 tools/fixt/add_strings.py"""
import json

EN = "src/Terra.Core/Terra.Strings.Strings.en.json"
FR = "src/Terra.Core/Terra.Strings.Strings.fr.json"

S = {}


def msg(code, en, fr, fixen="", fixfr=""):
    S["msg.%s.en" % code] = (en, en)
    S["msg.%s.text" % code] = (en, fr)
    S["msg.%s.fixen" % code] = (fixen, fixen)
    S["msg.%s.fix" % code] = (fixen, fixfr)


# ---- QC10-04: a grid that states no height system
msg("W1260", "The grid {0} does not state its height system and the data state none: the converted heights are recorded as heights of an unknown vertical system.",
    "La grille {0} n'indique pas son système de hauteurs et les données n'en indiquent aucun : les hauteurs converties sont enregistrées comme des hauteurs d'un système vertical inconnu.",
    "State the height system of the data (for example EPSG:5773 for EGM96 heights), or use a grid file that names its system.",
    "Indiquez le système de hauteurs des données (par exemple EPSG:5773 pour des altitudes EGM96), ou utilisez un fichier de grille qui nomme son système.")

# ---- QC10-10: downloads
msg("E1261", "The download of {0} did not finish in time: the server did not answer.",
    "Le téléchargement de {0} n'a pas abouti à temps : le serveur n'a pas répondu.",
    "Try again later. Esc stops a download; partial files are kept where the download can resume.",
    "Réessayez plus tard. Échap arrête un téléchargement ; les fichiers partiels sont conservés quand le téléchargement peut reprendre.")
msg("E1263", "The answer of the service for {0} cannot be read ({1}).",
    "La réponse du service pour {0} est illisible ({1}).",
    "Try again later; if it keeps happening, download the data from the provider's page and give the files to Terrain Builder.",
    "Réessayez plus tard ; si cela continue, téléchargez les données depuis la page du fournisseur et donnez les fichiers à Terrain Builder.")
S["heights.method.progress"] = ("Downloading the grid {0}: {1} of {2} MB (Esc cancels)", "Téléchargement de la grille {0} : {1} sur {2} Mo (Échap annule)")
S["heights.method.cancelled"] = ("The download of the grid {0} was cancelled; nothing was kept.", "Le téléchargement de la grille {0} a été annulé ; rien n'a été conservé.")

# ---- QC10-12: terra height in French
S["cli.height.result.up"] = ("zeta ({0}) = {1} m; h = H + zeta = {2} m", "zêta ({0}) = {1} m ; h = H + zêta = {2} m")
S["cli.height.result.down"] = ("zeta ({0}) = {1} m; H = h - zeta = {2} m", "zêta ({0}) = {1} m ; H = h - zêta = {2} m")
S["cli.height.outside"] = ("The point is outside the grid.", "Le point est hors de la grille.")
S["cli.height.unknownsystem"] = ("unknown vertical system", "système vertical inconnu")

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
