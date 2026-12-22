#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/region_outlines.json.gz from Natural Earth 1:50m Admin 1 - States and Provinces (public domain): the 50 states and the District of Columbia of the United States.

usage: make_region_outlines.py ne_50m_admin_1_states_provinces.geojson out.json.gz [boxes.json]
Region codes are ISO 3166-2 ("US-MA"). Same format as country_outlines.json.gz: coordinates quantised to 0.01 degree (about 1 km) and simplified (Douglas-Peucker, 0.004 degree).
They decide which state a point is in, so that a state's data portal is listed first for a place inside the state; they are not a border survey.
Writes (third argument) the bounding box of each region (west south east north, west > east when it crosses the antimeridian) for the provider records.
"""
import gzip, json, math, sys

Q = 100.0
TOL = 0.004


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
    out, last = [], None
    for x, y in pts:
        q = (int(round(x * Q)), int(round(y * Q)))
        if q != last:
            out.extend(q)
            last = q
    return out if len(out) >= 6 else None


def main():
    src, dst = sys.argv[1], sys.argv[2]
    d = json.load(open(src, encoding="utf-8"))
    regions = []
    boxes = {}
    for f in d["features"]:
        p = f["properties"]
        if p.get("adm0_a3") != "USA":
            continue
        code = "US-" + p["postal"]
        g = f["geometry"]
        polys = g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]
        outp = []
        xs, ys = [], []
        for poly in polys:
            rings = []
            for i, ring in enumerate(poly):
                r = ring_ints(ring)
                if r:
                    rings.append(r)
                elif i == 0:
                    rings = []
                    break
            if rings:
                outp.append(rings)
                for k in range(0, len(rings[0]), 2):
                    xs.append(rings[0][k] / Q)
                    ys.append(rings[0][k + 1] / Q)
        if outp:
            regions.append({"i": code, "n": p["name"], "p": outp})
            west_part = [x for x in xs if x < 0]
            east_part = [x for x in xs if x > 0]
            if west_part and east_part and min(east_part) > 90 and max(west_part) < -90:
                w, e = min(east_part), max(west_part)          # crosses the antimeridian (Alaska)
            else:
                w, e = min(xs), max(xs)
            boxes[code] = [round(w - 0.05, 2), round(min(ys) - 0.05, 2), round(e + 0.05, 2), round(max(ys) + 0.05, 2)]
    regions.sort(key=lambda c: c["i"])
    doc = {"q": int(Q), "r": regions}
    with gzip.GzipFile(dst, "wb", mtime=0) as gz:
        gz.write(json.dumps(doc, separators=(",", ":")).encode("utf-8"))
    if len(sys.argv) > 3:
        json.dump(boxes, open(sys.argv[3], "w"), indent=0, sort_keys=True)
    print(len(regions), "regions")


main()
