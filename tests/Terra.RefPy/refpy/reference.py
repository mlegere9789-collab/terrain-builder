"""Independent numpy reference for the checks of plan section 10.5: mosaic placement, TIN and solid volume, contours, profile (section) areas.

INDEPENDENCE RULE. Nothing in this package imports, calls, or is generated from Terra code. Terra's command-line tool is run as a separate program by `run_reference.py`; only the FILES it
writes (GeoTIFF, OBJ, GeoJSON, CSV) and its printed numbers are read here, and they are compared with values computed from the SOURCE grids by the formulas below.

Conventions. A grid is values[row, col]; the centre of node (col, row) is (x0 + col*dx, y0 - row*dx) (north up). A cell has the corners a = (row, col), b = (row, col+1), c = (row+1, col),
d = (row+1, col+1). Terra chooses the diagonal of each cell by its own rule (the plan's "diagonal-sensitivity report"); this reference does not know the rule, so it computes BOTH diagonals
(diagonal 1 joins a-d, diagonal 2 joins b-c) and requires Terra's answer to lie between the all-minimum and the all-maximum combination of the cells. On a plane both diagonals give the same
numbers, and the comparison is exact to rounding.
"""
import numpy as np

from .tiff import Grid


# ------------------------------------------------------------------ analytic fixtures
def plane(x, y, a, bx, by):
    return a + bx * x + by * y


def paraboloid(x, y, a, k, cx, cy):
    return a + k * ((x - cx) ** 2 + (y - cy) ** 2)


# ------------------------------------------------------------------ mosaic placement (plan T-01, T-06)
def place_mosaic(tiles, xmin, ymin, xmax, ymax, dx, nodata=-9999.0):
    """The window [xmin..xmax] x [ymin..ymax] (node centres, step dx, first node at xmin / ymax) assembled from `tiles` (a list of Grid) by the position of every node.

    A node of the window takes the value of the tile node that has exactly the same position; where no tile has one, or the tile's value is its nodata value, the result is `nodata`.
    Two tiles that both hold the node must agree (the harness fixtures never overlap) - otherwise ValueError, so a fixture mistake cannot hide a placement error.
    """
    cols = int(round((xmax - xmin) / dx)) + 1
    rows = int(round((ymax - ymin) / dx)) + 1
    out = np.full((rows, cols), nodata, dtype=np.float64)
    seen = np.zeros((rows, cols), dtype=bool)
    xs = xmin + np.arange(cols) * dx
    ys = ymax - np.arange(rows) * dx
    for t in tiles:
        c = (xs - t.x0) / t.dx
        r = (t.y0 - ys) / t.dx
        ci = np.rint(c).astype(np.int64)
        ri = np.rint(r).astype(np.int64)
        okc = (np.abs(c - ci) < 1e-6) & (ci >= 0) & (ci < t.cols)
        okr = (np.abs(r - ri) < 1e-6) & (ri >= 0) & (ri < t.rows)
        if not okc.any() or not okr.any():
            continue
        sub = t.values[np.ix_(ri[okr], ci[okc])]
        target = np.ix_(np.nonzero(okr)[0], np.nonzero(okc)[0])
        valid = sub != t.nodata
        if (seen[target] & valid).any():
            raise ValueError("two tiles hold the same node: the fixture overlaps")
        cur = out[target]
        cur = np.where(valid, sub, cur)
        out[target] = cur
        seen[target] = seen[target] | valid
    return out


# ------------------------------------------------------------------ TIN geometry (plan S-01, L-10, Q-03)
def cell_prism_volumes(z, dx, base):
    """Volume between the TIN and the horizontal plane z = base, per cell, for diagonal 1 and for diagonal 2. z: (rows, cols); returns two (rows-1, cols-1) arrays."""
    a, b = z[:-1, :-1], z[:-1, 1:]
    c, d = z[1:, :-1], z[1:, 1:]
    tri = dx * dx / 2.0
    v1 = tri * ((a + b + d) / 3.0 - base) + tri * ((a + d + c) / 3.0 - base)
    v2 = tri * ((a + b + c) / 3.0 - base) + tri * ((b + d + c) / 3.0 - base)
    return v1, v2


def tin_volume_bounds(z, dx, base):
    """(lowest, highest) volume of the TIN above the plane z = base over all choices of diagonal per cell."""
    v1, v2 = cell_prism_volumes(z, dx, base)
    return float(np.minimum(v1, v2).sum()), float(np.maximum(v1, v2).sum())


def parse_obj(path):
    """(vertices as float64 (n,3), faces as int64 (m,3) zero based) from a Wavefront OBJ; only `v` and `f` lines are read, faces may be written i, i/j or i/j/k."""
    verts, faces = [], []
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            if line.startswith("v "):
                verts.append([float(t) for t in line.split()[1:4]])
            elif line.startswith("f "):
                idx = [int(t.split("/")[0]) for t in line.split()[1:]]
                for k in range(1, len(idx) - 1):          # a polygon is a fan of triangles
                    faces.append([idx[0] - 1, idx[k] - 1, idx[k + 1] - 1])
    return np.array(verts, dtype=np.float64), np.array(faces, dtype=np.int64)


def mesh_volume(verts, faces):
    """Signed volume of a closed triangle mesh by the divergence theorem (positive when the faces are counter-clockwise seen from outside)."""
    v = verts - verts.mean(axis=0)                    # translate near the origin: the sum is then free of cancellation
    p0, p1, p2 = v[faces[:, 0]], v[faces[:, 1]], v[faces[:, 2]]
    return float(np.einsum("ij,ij->i", p0, np.cross(p1, p2)).sum() / 6.0)


def mesh_topology(verts, faces):
    """Counts and the closed / oriented / manifold verdicts of a triangle mesh, from the faces alone.

    closed: every undirected edge is used by exactly two faces; oriented: the two uses run in opposite directions; euler = V - E + F with V the vertices that are used.
    """
    e = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    lo, hi = e.min(axis=1), e.max(axis=1)
    key = lo.astype(np.int64) * (len(verts) + 1) + hi
    uniq, inv, cnt = np.unique(key, return_inverse=True, return_counts=True)
    closed = bool((cnt == 2).all())
    forward = (e[:, 0] < e[:, 1]).astype(np.int64)
    sums = np.bincount(inv, weights=forward, minlength=len(uniq))
    oriented = bool(closed and (sums == 1).all())
    used = len(np.unique(faces))
    return {"vertices": used, "edges": int(len(uniq)), "faces": int(len(faces)), "euler": int(used - len(uniq) + len(faces)), "closed": closed, "oriented": oriented}


# ------------------------------------------------------------------ contours (plan DG-01)
def contour_length_bounds(z, dx, level):
    """(lowest, highest) total length of the contour line at `level` inside the grid over all choices of diagonal per cell (vectorised marching triangles, run twice)."""
    rows, cols = z.shape
    a, b = z[:-1, :-1], z[:-1, 1:]
    c, d = z[1:, :-1], z[1:, 1:]
    xs0 = np.arange(cols - 1)[None, :] * dx
    ys0 = -np.arange(rows - 1)[:, None] * dx
    out = []
    for tris in (((0, 1, 3), (0, 3, 2)), ((0, 1, 2), (1, 3, 2))):
        total = np.zeros(a.shape)
        corner = {0: (a, 0.0, 0.0), 1: (b, dx, 0.0), 2: (c, 0.0, -dx), 3: (d, dx, -dx)}
        for tri in tris:
            hs = [corner[k][0] for k in tri]
            pxs = [xs0 + corner[k][1] for k in tri]
            pys = [ys0 + corner[k][2] for k in tri]
            above = [h >= level for h in hs]
            pts = []
            for i, j in ((0, 1), (1, 2), (2, 0)):
                cross = above[i] != above[j]
                with np.errstate(divide="ignore", invalid="ignore"):
                    t = np.where(cross, (level - hs[i]) / (hs[j] - hs[i]), 0.0)
                pts.append((cross, pxs[i] + t * (pxs[j] - pxs[i]), pys[i] + t * (pys[j] - pys[i])))
            # a triangle with a crossing has exactly two crossing edges; take the first two flagged edges
            c0, x0, y0 = pts[0]
            c1, x1, y1 = pts[1]
            c2, x2, y2 = pts[2]
            seg = np.zeros(a.shape)
            m01 = c0 & c1
            m02 = c0 & ~c1 & c2
            m12 = ~c0 & c1 & c2
            seg = np.where(m01, np.hypot(x0 - x1, y0 - y1), seg)
            seg = np.where(m02, np.hypot(x0 - x2, y0 - y2), seg)
            seg = np.where(m12, np.hypot(x1 - x2, y1 - y2), seg)
            total += seg
        out.append(total)
    return float(np.minimum(out[0], out[1]).sum()), float(np.maximum(out[0], out[1]).sum())


def polyline_length(coords):
    c = np.asarray(coords, dtype=np.float64)
    if len(c) < 2:
        return 0.0
    return float(np.hypot(np.diff(c[:, 0]), np.diff(c[:, 1])).sum())


# ------------------------------------------------------------------ profile / section (plan DG-03)
def tin_height_bounds(grid, x, y):
    """(height with diagonal 1, height with diagonal 2) of the TIN at the points (x, y) (arrays), NaN outside the grid."""
    u = (np.asarray(x, dtype=np.float64) - grid.x0) / grid.dx
    v = (grid.y0 - np.asarray(y, dtype=np.float64)) / grid.dx
    inside = (u >= -1e-9) & (v >= -1e-9) & (u <= grid.cols - 1 + 1e-9) & (v <= grid.rows - 1 + 1e-9)
    ci = np.clip(np.floor(u), 0, grid.cols - 2).astype(np.int64)
    ri = np.clip(np.floor(v), 0, grid.rows - 2).astype(np.int64)
    fu, fv = np.clip(u - ci, 0, 1), np.clip(v - ri, 0, 1)
    z = grid.values
    a, b, c, d = z[ri, ci], z[ri, ci + 1], z[ri + 1, ci], z[ri + 1, ci + 1]
    z1 = np.where(fu >= fv, a + (b - a) * fu + (d - b) * fv, a + (d - c) * fu + (c - a) * fv)
    z2 = np.where(fu + fv <= 1.0, a + (b - a) * fu + (c - a) * fv, d + (c - d) * (1.0 - fu) + (b - d) * (1.0 - fv))
    z1 = np.where(inside, z1, np.nan)
    z2 = np.where(inside, z2, np.nan)
    return z1, z2


def polyline_area_above(dist, z, datum):
    """Area between the polyline (distance, z) and the horizontal line z = datum (the area of a vertical section above a datum), trapezoid rule on straight pieces; crossings of the datum are split exactly."""
    d = np.asarray(dist, dtype=np.float64)
    h = np.asarray(z, dtype=np.float64) - datum
    area = 0.0
    for i in range(len(d) - 1):
        w = d[i + 1] - d[i]
        h0, h1 = h[i], h[i + 1]
        if h0 >= 0 and h1 >= 0:
            area += w * (h0 + h1) / 2.0
        elif h0 > 0 > h1 or h1 > 0 > h0:
            t = h0 / (h0 - h1)
            area += (w * t * h0 / 2.0) if h0 > 0 else (w * (1 - t) * h1 / 2.0)
    return float(area)


def grid_from_mosaic(values, xmin, ymax, dx, nodata=-9999.0, epsg=0):
    return Grid(values, xmin, ymax, dx, nodata, epsg)
