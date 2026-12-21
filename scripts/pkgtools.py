#!/usr/bin/env python3
"""Helpers of scripts/package.sh that must work on Windows (Git Bash), macOS and Linux without `zip`, `unzip` or `sha256sum`: Python 3 standard library only.

    python3 -I scripts/pkgtools.py sums <folder>                              write <folder>/SHA256SUMS.txt (every file but itself: "<sha256>  ./<path>", sorted by path)
    python3 -I scripts/pkgtools.py zip <dist-dir> <folder-name> <out.zip>     the folder <dist-dir>/<folder-name> as one zip: same bytes every run (sorted, one fixed time, no extra fields)
    python3 -I scripts/pkgtools.py check-zip <zip> <folder-name>              the zip holds exactly the folder: every file matches the SHA256SUMS.txt inside it, and `terra` keeps its executable bit
    python3 -I scripts/pkgtools.py dist-sums <dist-dir> <name>...             write <dist-dir>/SHA256SUMS for the named files of dist-dir (paths relative to it)
    python3 -I scripts/pkgtools.py check-dist-sums <dist-dir>                 every line of <dist-dir>/SHA256SUMS matches its file
    python3 -I scripts/pkgtools.py runtime-notices <project.assets.json> <committed-folder> <out-folder>
                                                                               copy THIRD-PARTY-NOTICES.TXT and LICENSE.TXT of the .NET runtime package that terra.exe was published with
                                                                               into <out-folder> (as DOTNET-RUNTIME-NOTICES.txt and DOTNET-RUNTIME-LICENSE.txt); stop when they differ from the
                                                                               copy committed for the same version; print RUNTIME_VERSION= and RUNTIME_PACK_LIB=<its library folder>
    python3 -I scripts/pkgtools.py release-url <url>                          exit 0 when <url> can be the project address of a release; exit 65 with the reason otherwise

Exit code 0: done; 1: a check failed (a plain sentence says what); 2: wrong usage; 65: the release address is not acceptable.
"""
import hashlib
import ipaddress
import json
import os
import re
import sys
import zipfile
from urllib.parse import urlsplit

FIXED_TIME = (2026, 1, 1, 0, 0, 0)
SUMS = "SHA256SUMS.txt"
# the one file of the package that must be executable on macOS and Linux (the shell launcher); every other file is a plain file
EXECUTABLE = {"terra"}


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def walk_files(folder):
    """Relative paths (forward slashes) of every file under folder, sorted by their UTF-8 bytes (the same order on every system and locale)."""
    out = []
    for dirpath, _dirs, names in os.walk(folder):
        for n in names:
            full = os.path.join(dirpath, n)
            if os.path.islink(full) or not os.path.isfile(full):
                continue
            out.append(os.path.relpath(full, folder).replace(os.sep, "/"))
    return sorted(out, key=lambda p: p.encode("utf-8"))


def cmd_sums(folder):
    lines = []
    for rel in walk_files(folder):
        if rel == SUMS:
            continue
        lines.append("%s  ./%s\n" % (sha256_file(os.path.join(folder, rel)), rel))
    with open(os.path.join(folder, SUMS), "w", encoding="utf-8", newline="\n") as f:
        f.writelines(lines)
    print("sums: %d files listed in %s" % (len(lines), os.path.join(folder, SUMS)))
    return 0


def cmd_zip(dist, name, out):
    base = os.path.join(dist, name)
    if not os.path.isdir(base):
        print("zip: %s is not a folder" % base, file=sys.stderr)
        return 1
    tmp = out + ".part"
    with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for rel in walk_files(base):
            zi = zipfile.ZipInfo(name + "/" + rel, date_time=FIXED_TIME)
            zi.compress_type = zipfile.ZIP_DEFLATED
            zi.create_system = 3
            zi.external_attr = ((0o100755 if rel in EXECUTABLE else 0o100644) << 16)
            with open(os.path.join(base, rel), "rb") as f:
                z.writestr(zi, f.read(), compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)
    os.replace(tmp, out)
    print("zip: %s written (%d bytes)" % (out, os.path.getsize(out)))
    return 0


def safe(name):
    return bool(name) and not name.startswith("/") and "\\" not in name and ":" not in name.split("/")[0] and all(p not in ("", ".", "..") for p in name.split("/"))


def parse_sums(text):
    listed = {}
    for i, line in enumerate(text.replace("\r", "").split("\n"), 1):
        if not line:
            continue
        m = re.match(r"^([0-9a-fA-F]{64})  (?:\./)?(.+)$", line)
        if not m or not safe(m.group(2)):
            raise ValueError("line %d of %s is not understood: %r" % (i, SUMS, line[:80]))
        if m.group(2) in listed:
            raise ValueError("%s lists %s twice" % (SUMS, m.group(2)))
        listed[m.group(2)] = m.group(1).lower()
    return listed


def cmd_check_zip(zpath, name):
    bad = 0
    with zipfile.ZipFile(zpath) as z:
        infos = [i for i in z.infolist() if not i.filename.endswith("/")]
        prefix = name + "/"
        have = {}
        for i in infos:
            if not i.filename.startswith(prefix) or not safe(i.filename):
                print("check-zip: the entry %r is not inside %s or is not a safe path" % (i.filename, prefix), file=sys.stderr)
                bad += 1
                continue
            rel = i.filename[len(prefix):]
            if rel in have:
                print("check-zip: %s is in the zip twice" % rel, file=sys.stderr)
                bad += 1
            have[rel] = i
        if SUMS not in have:
            print("check-zip: %s is not in the zip" % SUMS, file=sys.stderr)
            return 1
        try:
            listed = parse_sums(z.read(have[SUMS]).decode("utf-8"))
        except ValueError as ex:
            print("check-zip: " + str(ex), file=sys.stderr)
            return 1
        for rel, i in have.items():
            if rel == SUMS:
                continue
            want = listed.get(rel)
            if want is None:
                print("check-zip: %s is in the zip and not in %s" % (rel, SUMS), file=sys.stderr)
                bad += 1
            elif hashlib.sha256(z.read(i)).hexdigest() != want:
                print("check-zip: %s does not match %s" % (rel, SUMS), file=sys.stderr)
                bad += 1
        for rel in listed:
            if rel not in have:
                print("check-zip: %s is listed in %s and not in the zip" % (rel, SUMS), file=sys.stderr)
                bad += 1
        t = have.get("terra")
        if t is not None and ((t.external_attr >> 16) & 0o111) == 0:
            print("check-zip: `terra` has lost its executable bit in the zip (macOS and Linux could not start it)", file=sys.stderr)
            bad += 1
    if bad:
        return 1
    print("packcheck: the zip unpacks to %d files that match their checksums (read from the zip; nothing was extracted)" % len(have))
    return 0


def cmd_dist_sums(dist, names):
    lines = []
    for n in names:
        p = os.path.join(dist, n)
        if not os.path.isfile(p):
            print("dist-sums: %s does not exist" % p, file=sys.stderr)
            return 1
        lines.append("%s  %s\n" % (sha256_file(p), n))
    with open(os.path.join(dist, "SHA256SUMS"), "w", encoding="utf-8", newline="\n") as f:
        f.writelines(lines)
    print("dist-sums: %d lines in %s" % (len(lines), os.path.join(dist, "SHA256SUMS")))
    return 0


def cmd_check_dist_sums(dist):
    p = os.path.join(dist, "SHA256SUMS")
    bad = 0
    n = 0
    with open(p, encoding="utf-8") as f:
        for line in f.read().replace("\r", "").split("\n"):
            if not line:
                continue
            m = re.match(r"^([0-9a-fA-F]{64})  (.+)$", line)
            if not m or not safe(m.group(2)):
                print("check-dist-sums: line not understood: %r" % line[:80], file=sys.stderr)
                bad += 1
                continue
            n += 1
            full = os.path.join(dist, m.group(2))
            if not os.path.isfile(full) or sha256_file(full) != m.group(1).lower():
                print("check-dist-sums: %s does not match" % m.group(2), file=sys.stderr)
                bad += 1
    if bad or n == 0:
        return 1
    print("check-dist-sums: %d files match %s" % (n, p))
    return 0


def cmd_runtime_notices(assets_path, committed, out):
    with open(assets_path, encoding="utf-8") as f:
        assets = json.load(f)
    version = None
    for fw in assets.get("project", {}).get("frameworks", {}).values():
        for d in fw.get("downloadDependencies", []):
            if d.get("name", "").lower() == "microsoft.netcore.app.runtime.win-x64":
                version = d["version"].strip("[]").split(",")[0].strip()
    folders = list(assets.get("packageFolders", {}).keys())
    if not version or not folders:
        print("runtime-notices: %s does not name the Microsoft.NETCore.App.Runtime.win-x64 package that terra.exe was published with (publish terra.exe first, or set TERRA_NO_EXE=1 for a package without it)" % assets_path, file=sys.stderr)
        return 1
    pack = None
    for fo in folders:
        cand = os.path.join(fo, "microsoft.netcore.app.runtime.win-x64", version)
        if os.path.isdir(cand):
            pack = cand
            break
    if pack is None:
        print("runtime-notices: the runtime package microsoft.netcore.app.runtime.win-x64 %s is not in %s" % (version, ", ".join(folders)), file=sys.stderr)
        return 1
    ref = os.path.join(committed, version)
    names = [("THIRD-PARTY-NOTICES.TXT", "DOTNET-RUNTIME-NOTICES.txt"), ("LICENSE.TXT", "DOTNET-RUNTIME-LICENSE.txt")]
    for src, dst in names:
        s = os.path.join(pack, src)
        if not os.path.isfile(s):
            print("runtime-notices: %s is not in the runtime package %s" % (src, pack), file=sys.stderr)
            return 1
        c = os.path.join(ref, src)
        if os.path.isfile(c) and sha256_file(s) != sha256_file(c):
            print("runtime-notices: %s of the runtime package %s differs from the reviewed copy %s (same version, other text): review the change against THIRD-PARTY-NOTICES.md and update the copy" % (src, pack, c), file=sys.stderr)
            return 1
        if not os.path.isfile(c):
            print("runtime-notices: note: the runtime package is version %s and %s holds no reviewed copy of its %s; check-folder compares its sections with THIRD-PARTY-NOTICES.md instead" % (version, committed, src))
        with open(s, "rb") as f:
            data = f.read()
        with open(os.path.join(out, dst), "wb") as f:
            f.write(data)
    print("runtime-notices: .NET runtime %s: its notice and licence texts are copied from the package used for terra.exe" % version)
    print("RUNTIME_VERSION=" + version)
    print("RUNTIME_PACK_LIB=" + os.path.join(pack, "runtimes", "win-x64", "lib", "net8.0"))
    return 0


# the addresses that are never a real project page: reserved names (RFC 2606, 6761), local names, the placeholder of the developer build
BAD_SUFFIXES = (".invalid", ".example", ".test", ".localhost", ".local", ".localdomain", ".internal", ".lan", ".home", ".corp", ".onion")
BAD_DOMAINS = ("example.com", "example.org", "example.net", "example.edu")


def release_url_problem(url):
    """None when the address can be the project page of a release, else the reason in a plain sentence."""
    if url is None or url.strip() == "":
        return "the address is empty"
    if url != url.strip() or re.search(r"\s", url):
        return "the address contains a space or another blank character"
    if not url.lower().startswith("https://"):
        return "the address must start with https:// (got: %s)" % url
    try:
        parts = urlsplit(url)
        host = parts.hostname
        parts.port  # raises ValueError for a bad port
    except ValueError:
        return "the address cannot be read as a web address"
    if not host:
        return "the address has no host name after https://"
    if parts.username is not None or parts.password is not None or "@" in parts.netloc:
        return "the address must not carry a user name or a password"
    host = host.lower().rstrip(".")
    try:
        ipaddress.ip_address(host)
        return "the address is a number (%s), not the name of a project page" % host
    except ValueError:
        pass
    if "." not in host:
        return "the host name %r has no dot: it is not a public web address" % host
    if host == "localhost" or host.endswith(".localhost"):
        return "the host %s is the computer itself" % host
    if host in BAD_DOMAINS or any(host.endswith("." + d) for d in BAD_DOMAINS):
        return "the host %s is a name reserved for examples, not a real project page" % host
    if any(host.endswith(s) for s in BAD_SUFFIXES):
        return "the host %s ends in a name that is reserved or local, not a real project page" % host
    labels = host.split(".")
    if not all(re.match(r"^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$", l) or l.startswith("xn--") for l in labels):
        return "the host %s is not a valid host name" % host
    if not re.match(r"^([a-z]{2,63}|xn--[a-z0-9-]+)$", labels[-1]):
        return "the host %s does not end in a top-level domain" % host
    return None


def cmd_release_url(url):
    why = release_url_problem(url)
    if why is None:
        return 0
    print("package: the manifest address %s cannot be used for a release: %s. Nothing was built." % (url, why), file=sys.stderr)
    return 65


def main(argv):
    if len(argv) < 2:
        sys.stderr.write(__doc__)
        return 2
    c, a = argv[1], argv[2:]
    try:
        if c == "sums" and len(a) == 1:
            return cmd_sums(a[0])
        if c == "zip" and len(a) == 3:
            return cmd_zip(*a)
        if c == "check-zip" and len(a) == 2:
            return cmd_check_zip(*a)
        if c == "dist-sums" and len(a) >= 2:
            return cmd_dist_sums(a[0], a[1:])
        if c == "check-dist-sums" and len(a) == 1:
            return cmd_check_dist_sums(a[0])
        if c == "runtime-notices" and len(a) == 3:
            return cmd_runtime_notices(*a)
        if c == "release-url" and len(a) == 1:
            return cmd_release_url(a[0])
    except (OSError, zipfile.BadZipFile, ValueError) as ex:
        print("pkgtools %s: %s" % (c, ex), file=sys.stderr)
        return 1
    sys.stderr.write(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv))
