#!/usr/bin/env python3
"""Writes the rows of part A1 of docs/THIRD-PARTY-NOTICES.md for the third-party components that the .NET runtime inside terra.exe brings, from the runtime's own notice file.

    python3 -I scripts/gen_runtime_notice_rows.py tools/runtime-notices/8.0.34/THIRD-PARTY-NOTICES.TXT [docs/THIRD-PARTY-NOTICES.md]

Without the second argument the rows are printed; with it they replace the rows that carry the phrase "inside the .NET runtime bundled in terra.exe" in that file (and are put
right after the row of the runtime itself, which starts with "| .NET 8 runtime and base class libraries"). The component names are the headings of the runtime's file, unchanged; the licence column does not guess:
the licence text of each component is in DOTNET-RUNTIME-NOTICES.txt, which ships next to terra.exe (the test RuntimeNoticeTests keeps the rows and that file equal).
"""
import re
import sys

PREFIXES = ("License notice for ", "License for ", "Third party notice for ")
MARK = "inside the .NET runtime bundled in terra.exe"


def headings(text):
    lines = text.replace("\r", "").split("\n")
    out = []
    for i in range(len(lines) - 1):
        l = lines[i].strip()
        if l and lines[i + 1].startswith("---"):
            for p in PREFIXES:
                if l.startswith(p):
                    l = l[len(p):].strip()
                    break
            out.append(l)
    return out


def row_name(h):
    p = h.find(" (http")
    n = h[:p] if p > 0 else h
    return n.replace('"', "'").strip()


def rows(text):
    seen = set()
    out = []
    for h in headings(text):
        n = row_name(h)
        if n in seen:
            continue
        seen.add(n)
        out.append("| %s | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | %s: its notice is section \"%s\" of that file |" % (n.replace("|", "/"), MARK, n.replace("|", "/")))
    return out


def main(a):
    if not a:
        sys.stderr.write(__doc__)
        return 2
    text = open(a[0], encoding="utf-8", errors="replace").read()
    r = rows(text)
    if len(a) == 1:
        print("\n".join(r))
        return 0
    lines = [l for l in open(a[1], encoding="utf-8").read().split("\n") if MARK not in l]
    at = [i for i, l in enumerate(lines) if l.startswith("| .NET 8 runtime and base class libraries")]
    if len(at) != 1:
        sys.stderr.write("the row of the runtime itself was not found exactly once\n")
        return 1
    lines[at[0] + 1:at[0] + 1] = r
    open(a[1], "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    print("%d rows written" % len(r))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
