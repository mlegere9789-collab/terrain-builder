#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/country_outlines.json.gz from Natural Earth 1:50m admin-0 countries (public domain).

usage: make_country_outlines.py ne_50m_admin_0_countries.geojson out.json.gz
The outlines are quantised to 0.01 degree (about 1 km) and simplified (Douglas-Peucker, 0.006 degree): they decide which country a point is in,
not where a border is to the metre.
"""
import gzip, json, math, sys

Q = 100.0
TOL = 0.006
MAP_A3 = {"SOL": "SO", "CYN": "CY"}


def dp(points, tol):
    if len(points) < 3:
        return points
    keep = [False] * len(points)
    keep[0] = keep[-1] = True
    stack = [(0, len(points) - 1)]
    while stack:
        a, b = stack.pop()
        ax, ay = points[a]
        bx, by = points[b]
        dx, dy = bx - ax, by - ay
        L2 = dx * dx + dy * dy
        best, bi = -1.0, -1
        for i in range(a + 1, b):
            px, py = points[i]
            if L2 == 0:
                d = math.hypot(px - ax, py - ay)
            else:
                t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / L2))
                d = math.hypot(px - (ax + t * dx), py - (ay + t * dy))
            if d > best:
                best, bi = d, i
        if best > tol:
            keep[bi] = True
            stack.append((a, bi))
            stack.append((bi, b))
    return [p for p, k in zip(points, keep) if k]


def ring_ints(ring):
    pts = [(p[0], p[1]) for p in ring]
    if pts[0] == pts[-1]:
        pts = pts[:-1]
    pts = dp(pts, TOL)
    out = []
    last = None
    for x, y in pts:
        q = (int(round(x * Q)), int(round(y * Q)))
        if q != last:
            out.extend(q)
            last = q
    return out if len(out) >= 6 else None


def main():
    src, dst = sys.argv[1], sys.argv[2]
    d = json.load(open(src, encoding="utf-8"))
    countries = []
    for f in d["features"]:
        p = f["properties"]
        iso = p.get("ISO_A2_EH")
        if not iso or iso == "-99":
            iso = MAP_A3.get(p.get("ADM0_A3"), "")
        if not iso:
            continue
        g = f["geometry"]
        polys = g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]
        outp = []
        for poly in polys:
            rings = []
            for i, ring in enumerate(poly):
                r = ring_ints(ring)
                if r:
                    rings.append(r)
                elif i == 0:
                    break
            else:
                if rings:
                    outp.append(rings)
                continue
            if rings and len(rings) == len(poly):
                outp.append(rings)
        if outp:
            countries.append({"i": iso, "p": outp})
    countries.sort(key=lambda c: c["i"])
    doc = {"q": int(Q), "c": countries}
    with gzip.GzipFile(dst, "wb", mtime=0) as gz:
        gz.write(json.dumps(doc, separators=(",", ":")).encode("utf-8"))
    print(len(countries), "countries")


main()
