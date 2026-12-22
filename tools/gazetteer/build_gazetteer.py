#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/gazetteer.txt.gz from the 360 hand-made places (base_gazetteer.txt) and GeoNames cities500 (every populated place of 500 inhabitants and over) and the USGS GNIS Domestic Names (public domain: every populated place, census designated place, town, township and county of the United States and its territories, whatever its size).

Source of the GeoNames rows: the PyPI wheel geonamescache 3.0.2 (code MIT, data GeoNames CC BY 4.0, https://www.geonames.org),
file geonamescache/data/cities500.json and countries.json. Usage:
    python3 -I tools/gazetteer/build_gazetteer.py <geonamescache-3.0.2-py3-none-any.whl>   (writes src/Terra.AnyPlace/Data/gazetteer.txt.gz)
The output is deterministic (sorted, no time stamps). Wheel SHA-256 (checked): see WHEEL_SHA256.
"""
import hashlib, json, math, sys, unicodedata, zipfile, os

WHEEL_SHA256 = "b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4"
GNIS_SHA256 = "070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c"   # DomesticNames_AllStates_Text.zip of https://prd-tnm.s3.amazonaws.com/StagedProducts/GeographicNames/DomesticNames/ fetched 2026-12-22

# GeoNames admin1 codes of the countries whose region the place box understands
CA = {"01": "AB", "02": "BC", "03": "MB", "04": "NB", "05": "NL", "07": "NS", "08": "ON", "09": "PE", "10": "QC", "11": "SK", "12": "YT", "13": "NT", "14": "NU"}
AU = {"01": "ACT", "02": "NSW", "03": "NT", "04": "QLD", "05": "SA", "06": "TAS", "07": "VIC", "08": "WA"}
# minimum population to be listed, by country (others: WORLD_MIN, and every national capital)
MIN_POP = {"US": 20000, "CA": 25000, "AU": 20000, "GB": 100000, "NZ": 50000, "IE": 50000}
WORLD_MIN = 100000
# common English short forms and former names (GeoNames lists the long or local form first)
ALT = {
    ("New York City", "US"): ["New York", "NYC", "New York City, New York"],
    ("Mumbai", "IN"): ["Bombay"], ("Kolkata", "IN"): ["Calcutta"], ("Chennai", "IN"): ["Madras"], ("Bengaluru", "IN"): ["Bangalore"],
    ("Beijing", "CN"): ["Peking"], ("Yangon", "MM"): ["Rangoon"], ("Kyiv", "UA"): ["Kiev"], ("Ho Chi Minh City", "VN"): ["Saigon"],
    ("Cologne", "DE"): ["Koeln", "Köln"], ("Munich", "DE"): ["Muenchen", "München"], ("Naples", "IT"): ["Napoli"], ("Milan", "IT"): ["Milano"],
    ("Rome", "IT"): ["Roma"], ("Florence", "IT"): ["Firenze"], ("Venice", "IT"): ["Venezia"], ("Turin", "IT"): ["Torino"],
    ("Vienna", "AT"): ["Wien"], ("Prague", "CZ"): ["Praha"], ("Warsaw", "PL"): ["Warszawa"], ("Lisbon", "PT"): ["Lisboa"],
    ("Saint Petersburg", "RU"): ["St Petersburg", "Leningrad"], ("Moscow", "RU"): ["Moskva"], ("Athens", "GR"): ["Athina"],
    ("Copenhagen", "DK"): ["Kobenhavn"], ("Gothenburg", "SE"): ["Goteborg"], ("Seville", "ES"): ["Sevilla"], ("Brussels", "BE"): ["Bruxelles"],
    ("Mexico City", "MX"): ["Ciudad de Mexico", "CDMX"], ("Sao Paulo", "BR"): ["Sampa"], ("Cairo", "EG"): ["Al Qahirah"],
    ("Washington", "US"): ["Washington, D.C.", "Washington DC"], ("Istanbul", "TR"): ["Constantinople"], ("Dhaka", "BD"): ["Dacca"],
    ("Guangzhou", "CN"): ["Canton"], ("Nanjing", "CN"): ["Nanking"], ("Chongqing", "CN"): ["Chungking"],
}


def fold(s):
    d = unicodedata.normalize("NFD", s)
    return "".join(c.lower() for c in d if c.isalnum() and unicodedata.category(c) != "Mn")


def dist(a, b, c, d):
    p = math.pi / 180
    x = (math.radians(d - b)) * math.cos(math.radians((a + c) / 2))
    y = math.radians(c - a)
    return 6371.0 * math.hypot(x, y)


def admin(cc, code):
    if cc == "CA":
        return CA.get(code, "")
    if cc == "AU":
        return AU.get(code, "")
    if cc in ("US", "GB"):
        return code
    return ""


def main():
    whl = sys.argv[1]
    gnis_zip = sys.argv[2] if len(sys.argv) > 2 else None
    h = hashlib.sha256(open(whl, "rb").read()).hexdigest()
    if h != WHEEL_SHA256:
        sys.exit("wheel hash differs: " + h)
    z = zipfile.ZipFile(whl)
    cities = list(json.loads(z.read("geonamescache/data/cities500.json")).values())
    countries = json.loads(z.read("geonamescache/data/countries.json"))
    capitals = {iso: fold(c.get("capital", "")) for iso, c in countries.items()}
    here = os.path.dirname(os.path.abspath(__file__))
    base = []
    for line in open(os.path.join(here, "base_gazetteer.txt"), encoding="utf-8"):
        line = line.rstrip("\n")
        if not line or line[0] == "#":
            continue
        f = line.split("|")
        base.append({"name": f[0], "iso": f[1], "lat": float(f[2]), "lon": float(f[3]), "rank": int(f[4]), "alts": f[5] if len(f) > 5 else "", "adm": "", "pop": 0})
    by_iso = {}
    for c in cities:
        by_iso.setdefault(c["countrycode"], []).append(c)

    # the national capital: the most populous city of the country that has the capital's name
    cap_id = {}
    for c in cities:
        cc = c["countrycode"]
        if fold(c["name"]) == capitals.get(cc, "#") and (cc not in cap_id or c["population"] > cap_id[cc]["population"]):
            cap_id[cc] = c

    def keep(c):
        cc = c["countrycode"]
        if any(w in c["name"] for w in ("Central Business District", "City Centre", "Business District")):
            return False
        return True

    # base rows: region and population from the GeoNames record with the same name, else a close record
    for b in base:
        names = {fold(b["name"])} | {fold(a) for a in b["alts"].split(";") if a}
        best = None
        for c in by_iso.get(b["iso"], []):
            d = dist(b["lat"], b["lon"], c["latitude"], c["longitude"])
            if fold(c["name"]) in names and d < 60 and (best is None or c["population"] > best["population"]):
                best = c
        if best is None and b["iso"] in ("US", "CA", "AU", "GB"):
            near = [(dist(b["lat"], b["lon"], c["latitude"], c["longitude"]), c) for c in by_iso.get(b["iso"], [])]
            near = [x for x in near if x[0] < 25]
            if near:
                best = min(near, key=lambda x: x[0])[1]
                b["pop"] = 0
                b["adm"] = admin(b["iso"], best["admin1code"])
                best = None
        if best is not None:
            b["adm"] = admin(b["iso"], best["admin1code"])
            b["pop"] = best["population"] // 1000
    taken = {}
    for b in base:
        for n in {fold(b["name"])} | {fold(a) for a in b["alts"].split(";") if a}:
            taken.setdefault((b["iso"], n), []).append(b)
    new = []
    for cc, lst in sorted(by_iso.items()):
        for c in lst:
            if not keep(c):
                continue
            k = fold(c["name"])
            dup = [b for b in taken.get((cc, k), []) if dist(b["lat"], b["lon"], c["latitude"], c["longitude"]) < 60]
            if dup:
                continue
            pop = c["population"]
            if "," in c["name"]:
                c = dict(c, name=c["name"].split(",")[0].strip())  # GeoNames writes "Mianzhu, Deyang, Sichuan": the name is the first part
            rank = 5 if pop >= 2500000 else 4 if pop >= 600000 else 3 if pop >= 150000 else 2 if pop >= 40000 else 1
            new.append({"name": c["name"], "iso": cc, "lat": c["latitude"], "lon": c["longitude"], "rank": rank, "alts": "", "adm": admin(cc, c["admin1code"]), "pop": pop // 1000, "src": c})
    if gnis_zip:
        import csv, io, re
        h2 = hashlib.sha256(open(gnis_zip, "rb").read()).hexdigest()
        if h2 != GNIS_SHA256:
            sys.exit("GNIS file hash differs: " + h2)
        regions = {}
        for l in open(os.path.join(here, "..", "..", "src", "Terra.AnyPlace", "Data", "regions.txt"), encoding="utf-8"):
            if l.startswith("#") or not l.strip():
                continue
            f = l.rstrip("\n").split("|")
            if f[0] == "US":
                regions[fold(f[2])] = f[1]
        territories = {"puertorico": "PR", "guam": "GU", "americansamoa": "AS", "virginislands": "VI", "usvirginislands": "VI", "commonwealthofthenorthernmarianaislands": "MP", "northernmarianaislands": "MP"}
        strip = re.compile(r"^(?:Charter Township|Town|City|Village|Borough|Township|Municipality|Plantation|City and Borough|City and County|Consolidated Government|Metropolitan Government|Urban County Government|Unified Government)(?: and (?:Village|Borough|County|City))? of (.+)$")
        prio = {"Populated Place": 0, "Census": 1, "Civil": 2, "Military": 3}
        gz = zipfile.ZipFile(gnis_zip)
        # GeoNames rows of the US territories carry their own country code
        gn_index = {}
        for r in new:
            gn_index.setdefault((r["iso"], r["adm"], fold(r["name"])), []).append(r)
        for r in base:
            gn_index.setdefault((r["iso"], r["adm"], fold(r["name"])), []).append(r)
        added = []
        seen = {}
        for n in sorted(gz.namelist()):
            if not n.endswith(".txt"):
                continue
            for x in csv.DictReader(io.StringIO(gz.read(n).decode("utf-8-sig")), delimiter="|"):
                cl = x["feature_class"]
                if cl not in ("Populated Place", "Civil", "Census", "Military"):
                    continue
                try:
                    lat = float(x["prim_lat_dec"]); lon = float(x["prim_long_dec"])
                except ValueError:
                    continue
                nm = x["feature_name"].strip()
                m = strip.match(nm)
                if m:
                    nm = m.group(1).strip()
                if not nm or "|" in nm or ";" in nm:
                    continue
                sk = fold(x["state_name"])
                if sk in regions:
                    iso, adm = "US", regions[sk]
                elif sk in territories:
                    iso, adm = territories[sk], ""
                else:
                    continue
                key = (iso, adm, fold(nm))
                if any(dist(lat, lon, e["lat"], e["lon"]) < 15 for e in gn_index.get(key, [])):
                    continue
                prev = [e for e in seen.get(key, []) if dist(lat, lon, e["lat"], e["lon"]) < 15]
                if prev:
                    if prio[cl] < prev[0]["prio"]:
                        prev[0].update(lat=lat, lon=lon, prio=prio[cl])
                    continue
                e = {"name": nm, "iso": iso, "lat": lat, "lon": lon, "rank": 1, "alts": "", "adm": adm, "pop": 0, "prio": prio[cl]}
                seen.setdefault(key, []).append(e)
                added.append(e)
        added.sort(key=lambda e: (e["adm"], e["name"], e["lat"]))
        new = new + added
    primary = {}
    for r in base + new:
        primary.setdefault((r["iso"], fold(r["name"])), r)
    allnames = set(fold(r["name"]) for r in base + new)
    new.sort(key=lambda r: (r["iso"], -r["pop"], r["name"]))
    alt_used = set()
    for r in new:
        alts = []
        if (r["name"], r["iso"]) not in alt_used and (r["iso"], fold(r["name"])) not in taken:
            alts = list(ALT.get((r["name"], r["iso"]), []))
            alt_used.add((r["name"], r["iso"]))
        if r["pop"] >= 1000 and r["iso"] not in ("US", "CA", "AU", "GB") and not alts:
            for a in r["src"]["alternatenames"]:
                if a.isascii() and a.replace(" ", "").replace("-", "").isalpha() and len(a) >= 4 and fold(a) != fold(r["name"]) and fold(a) not in allnames and a[0].isupper():
                    alts.append(a)
                if len(alts) >= 2:
                    break
        r["alts"] = ";".join(alts)
    new.sort(key=lambda r: (r["iso"], -r["pop"], r["name"]))
    out = ["# name|ISO2|lat|lon|rank (1 village .. 5 world city)|alternative names (; separated)|region (US state, CA province, AU state, GB nation; else empty)|population in thousands (0 = not known)",
           "# Rows 1-360: hand-made list (also landmarks). The rest: GeoNames cities1000 (CC BY 4.0, https://www.geonames.org) through geonamescache 3.0.2 (MIT): every populated place of 500 inhabitants and over of the world, and USGS GNIS Domestic Names (public domain): every populated place, census designated place, civil division (town, township, county, borough) of the US and its territories, whatever its size.",
           "# Generated by tools/gazetteer/build_gazetteer.py; do not edit by hand."]
    base_ids = {id(b) for b in base}
    for r in base + new:
        out.append("%s|%s|%.4f|%.4f|%d|%s|%s|%d" % (r["name"], r["iso"], r["lat"], r["lon"], r["rank"], r["alts"], r["adm"], r["pop"]) if id(r) in base_ids else "%s|%s|%.3f|%.3f|%d|%s|%s|%d" % (r["name"], r["iso"], r["lat"], r["lon"], r["rank"], r["alts"], r["adm"], r["pop"]))
    import gzip
    target = os.path.join(here, "..", "..", "src", "Terra.AnyPlace", "Data", "gazetteer.txt.gz")
    with open(target, "wb") as f:
        with gzip.GzipFile(filename="", mode="wb", fileobj=f, compresslevel=9, mtime=0) as g:
            g.write(("\n".join(out) + "\n").encode("utf-8"))
    print(len(out) - 3, "places,", os.path.getsize(target), "bytes compressed", file=sys.stderr)


main()
