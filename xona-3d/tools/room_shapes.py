"""Shapes of the room that are grown by code: what the game only shows from across the room, but he stands half a metre away from it (room.py puts them in the place of the game's own).
Every function gives (pos, nrm, uv, tri, col) in web coordinates; col = colour of the points (linear) or None. Outlines stay the game's own, the hard shapes in colliders.json were measured on them:
what moves here must be told to tools/room_colliders.py (list at HARD)."""
import numpy as np
TAU = 2 * np.pi
HARD = """lamp (44, z 164): foot r 11 to y 1.3, then 10.6 -> 2.9 at y 3, pole r 1 -> .8 to y 84, shade r 15.6 at y 76 -> 9.1 at y 99, closed on top (disc at 98.95), wires r .22 at y 75.6
radiator pipe x 57, z -172, r .9, y 0..39.5; sill full depth (z to -161) only x -36..60, beside it, behind the curtains, z to -170; curtain_z() = the cloth; plinth of the TV board x 130.1..149.9, z 28.1..131.9, y 0..3
skirt of the armchair y .15..4 on x +-24.4, z 129.6 and 174.4; wall x 156, z -190..-180; skirting 6 high, 1 deep, also round the kitchen (its place and size are the game's); tea .35 and drinks .4 under the rim"""

# ---- tools
def join(*parts):
    """several shapes as one; a missing colour becomes white when another part has one"""
    parts = [p for p in parts if p is not None]; at = np.cumsum([0] + [len(p[0]) for p in parts]); col = None
    if any(p[4] is not None for p in parts): col = np.vstack([np.ones((len(p[0]), 3)) if p[4] is None else np.broadcast_to(p[4], (len(p[0]), 3)) for p in parts])
    return np.vstack([p[0] for p in parts]), np.vstack([p[1] for p in parts]), np.vstack([p[2] for p in parts]), np.vstack([p[3] + k for p, k in zip(parts, at)]), col
def move(p, by=(0, 0, 0), turn=0., size=1.):
    c, s = np.cos(turn), np.sin(turn); R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); return p[0] * size @ R.T + by, p[1] @ R.T, p[2], p[3], p[4]
def paint(p, col): return p[0], p[1], p[2], p[3], np.array(np.broadcast_to(np.asarray(col, float), (len(p[0]), 3)))
def faces(pos, tri): return np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])

def grid(P, uv=None, col=None, ring=False, flip=False, hard=()):
    """rows x columns of points -> a smooth sheet. ring: the last column is the first one again. hard: rows where the light breaks (they are doubled)"""
    P = np.asarray(P, float); n, m = P.shape[:2]; uv = np.zeros((n, m, 2)) if uv is None else np.asarray(uv, float); parts = []
    cuts = [0, *hard, n - 1]
    for a, b in zip(cuts, cuts[1:]):
        Q = P[a:b+1]; k = len(Q); I = np.arange(k * m).reshape(k, m); q = np.stack([I[:-1, :-1], I[1:, :-1], I[1:, 1:], I[:-1, 1:]], -1).reshape(-1, 4)
        # the shorter diagonal, so that folds do not break
        f = Q.reshape(-1, 3); d = np.linalg.norm(f[q[:, 0]] - f[q[:, 2]], axis=1) <= np.linalg.norm(f[q[:, 1]] - f[q[:, 3]], axis=1); t = np.vstack([np.where(d[:, None], q[:, [0, 1, 2]], q[:, [0, 1, 3]]), np.where(d[:, None], q[:, [0, 2, 3]], q[:, [1, 2, 3]])])
        c = faces(f, t); t = t[np.linalg.norm(c, axis=1) > 1e-7]; c = faces(f, t); nr = np.zeros_like(f); [np.add.at(nr, t[:, i], c) for i in range(3)]
        if ring: g = nr.reshape(k, m, 3); g[:, 0] += g[:, -1]; g[:, -1] = g[:, 0]
        _, w = np.unique(np.round(f, 4), axis=0, return_inverse=True); w = w.reshape(-1); poles = np.flatnonzero(np.bincount(w)[w] > 2)      # all points of a tip look the same way
        if len(poles): s = np.zeros((w.max() + 1, 3)); np.add.at(s, w, nr); nr[poles] = s[w[poles]]
        if flip: t = t[:, ::-1]; nr = -nr
        parts.append((f, nr / np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-9), uv[a:b+1].reshape(-1, 2), t, None if col is None else np.asarray(col, float)[a:b+1].reshape(-1, 3)))
    return join(*parts)

def turned(line, sides, at=(0, 0, 0), hard=(), col=None, uv=None, phase=0.):
    """an outline [(radius, y), ...] on the wheel, written from the lower middle outward and up (its left side is inside). col: one colour per outline point; uv(k, share of the way round)"""
    line = np.asarray(line, float); a = np.linspace(0, TAU, sides + 1) + phase; P = np.stack([line[:, :1] * np.cos(a), np.repeat(line[:, 1:], sides + 1, 1), line[:, :1] * np.sin(a)], -1); P[:, -1] = P[:, 0]
    U = None if uv is None else np.stack([[uv(k, j / sides) for j in range(sides + 1)] for k in range(len(line))]); C = None if col is None else np.repeat(np.asarray(col, float)[:, None], sides + 1, 1)
    return move(grid(P, U, C, ring=True, hard=hard), at)

def tube(path, r, sides=6, ends=False, col=None):
    """a round thing along a line of points; r: a number or one per point"""
    p = np.asarray(path, float); r = np.broadcast_to(np.asarray(r, float), (len(p),)); d = np.gradient(p, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True); u = np.cross(d[0], (0, 1, 0) if abs(d[0, 1]) < .9 else (1, 0, 0)); u /= np.linalg.norm(u); a = np.linspace(0, TAU, sides + 1); P = []
    for q, k, w in zip(p, d, r): u = u - k * (u @ k); u /= np.linalg.norm(u); v = np.cross(k, u); ring = q + (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v) * w; ring[-1] = ring[0]; P.append(ring)
    if ends: P = [np.repeat(p[:1], sides + 1, 0), *P, np.repeat(p[-1:], sides + 1, 0)]
    out = grid(np.array(P), ring=True, flip=True, hard=(1, len(P) - 2) if ends else ()); return out if col is None else paint(out, col)

def ball(r, around, up, squash=1., top=None):
    """a sphere from bottom to top; top(polar angle from the top, 0..pi) -> factor of the radius"""
    b = np.linspace(-np.pi / 2, np.pi / 2, up + 1); k = np.ones(up + 1) if top is None else np.array([top(np.pi / 2 - x) for x in b]); return np.c_[np.cos(b) * r * k, np.sin(b) * r * squash * k]

def slab(lo, hi, bevel=0., skip=()):
    """a block; bevel: its edges are cut by that much and shine as if they were round. skip: sides nobody sees, such as '-y'"""
    lo, hi = np.asarray(lo, float), np.asarray(hi, float); P, N, T = [], [], []; name = lambda ax, s: ('+' if s > 0 else '-') + 'xyz'[ax]; at = {}
    for ax in range(3):
        for s in (-1, 1):
            u, v = (ax + 1) % 3, (ax + 2) % 3; b = len(P)
            for i, j in ((0, 0), (1, 0), (1, 1), (0, 1)):
                p = np.zeros(3); p[ax] = hi[ax] if s > 0 else lo[ax]; p[u] = (lo[u] + bevel, hi[u] - bevel)[i]; p[v] = (lo[v] + bevel, hi[v] - bevel)[j]; n = np.zeros(3); n[ax] = s; at[(ax, s, *((i, j) if u < v else (j, i)))] = len(P); P.append(p); N.append(n)
            if name(ax, s) not in skip: T += [[b, b+1, b+2], [b, b+2, b+3]] if s > 0 else [[b, b+2, b+1], [b, b+3, b+2]]
    P, N, T = np.array(P), np.array(N), np.array(T)
    if bevel:
        X = []; side = lambda k: 1 if k else -1; pt = lambda ax, c: at[(ax, side(c[ax]), *[c[o] for o in range(3) if o != ax])]
        for ax in range(3):   # the twelve edges ...
            u, v = (ax + 1) % 3, (ax + 2) % 3
            for i in (0, 1):
                for j in (0, 1):
                    if name(u, side(i)) in skip or name(v, side(j)) in skip: continue
                    a, b = [0, 0, 0], [0, 0, 0]; a[u] = b[u] = i; a[v] = b[v] = j; b[ax] = 1; X += [[pt(u, a), pt(u, b), pt(v, b)], [pt(u, a), pt(v, b), pt(v, a)]]
        for c in np.ndindex(2, 2, 2):   # ... and the eight corners
            if not any(name(k, side(c[k])) in skip for k in range(3)): X.append([pt(0, c), pt(1, c), pt(2, c)])
        X = np.array(X); f = faces(P, X); X[(f * N[X].mean(1)).sum(1) < 0] = X[(f * N[X].mean(1)).sum(1) < 0][:, ::-1]; T = np.vstack([T, X])
    used, back = np.unique(T, return_inverse=True); return P[used], N[used], np.zeros((len(used), 2)), back.reshape(-1, 3), None

def sweep(line, runs, step=45., hard=()):
    """A moulding: outline [(out from the wall, y), ...] from below to above, drawn along the wall. runs: [(corner points (x, z), closed)], the room on the left hand of the way; corners are mitred."""
    line = np.asarray(line, float); out = []
    for way, closed in runs:
        w = np.asarray(way, float); n = len(w); d = np.roll(w, -1, 0) - w; d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9); side = np.c_[d[:, 1], -d[:, 0]]      # toward the room
        off = side + np.roll(side, 1, 0) * (np.abs((d * np.roll(d, 1, 0)).sum(1, keepdims=True)) < .5)
        if not closed: off[0] = side[0]; off[-1] = side[-2]
        for i in range(n if closed else n - 1):
            j = (i + 1) % n; k = max(int(np.ceil(np.linalg.norm(w[j] - w[i]) / step)), 1); s = np.linspace(0, 1, k + 1)[None, :, None]
            a, b = w[i] + line[:, :1] * off[i], w[j] + line[:, :1] * off[j]; q = a[:, None] * (1 - s) + b[:, None] * s; P = np.stack([q[..., 0], np.repeat(line[:, 1:], k + 1, 1), q[..., 1]], -1); g = grid(P, hard=hard)
            c = faces(g[0], g[3]); flip = (c[:, [0, 2]] @ side[i]).sum() < 0; out.append((g[0], -g[1], g[2], g[3][:, ::-1], None) if flip else g)
    return join(*out)

# ---- what the game's own blocks lack
def weld(pos): _, k = np.unique(np.round(pos, 3), axis=0, return_inverse=True); return k.reshape(-1)
def close(pos, nrm, tri):
    """The game's blocks have six sides and twelve bevels but no corners: every hole of exactly three edges gets its triangle, from the points that are there"""
    k = weld(pos); T = k[tri]; ok = (T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2]); e = np.vstack([T[ok][:, [0, 1]], T[ok][:, [1, 2]], T[ok][:, [2, 0]]]); have = set(map(tuple, e.tolist())); follow = {}
    for a, b in have:
        if (b, a) not in have: follow.setdefault(b, []).append(a)
    at = {}
    for p in np.unique(tri): at.setdefault(int(k[p]), []).append(int(p))
    new = []
    for a in follow:
        for b in follow[a]:
            for c in follow.get(b, ()):
                if a < b and a < c and a in follow.get(c, ()):
                    n = np.cross(pos[at[b][0]] - pos[at[a][0]], pos[at[c][0]] - pos[at[a][0]]); new.append([max(at[q], key=lambda p: nrm[p] @ n) for q in (a, b, c)])
    return np.vstack([tri, np.array(new, tri.dtype).reshape(-1, 3)]) if new else tri

def unfold(pos, nrm, uv, tri, most=2.6, cap=2.2):
    """Rounded edges whose picture is pulled into threads: such a triangle takes the picture of its neighbour across the longest edge, as if it were laid flat beside it. Returns new arrays (a few points are doubled) and how many were mended."""
    import heapq
    k = weld(pos); T = k[tri]; p, u = pos[tri], uv[tri]; e1, e2 = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]; l = np.maximum(np.linalg.norm(e1, axis=1), 1e-9); x = e1 / l[:, None]; n = np.cross(e1, e2); area = np.linalg.norm(n, axis=1); n = n / np.maximum(area, 1e-12)[:, None]; y = np.cross(n, x)
    a, b = (e2 * x).sum(1), np.maximum((e2 * y).sum(1), 1e-9); du, dv = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; gx = du / l[:, None]; gy = (dv - gx * a[:, None]) / b[:, None]      # how far the picture moves per unit along x and y
    q, w = (gx ** 2).sum(1), (gy ** 2).sum(1); r = (gx * gy).sum(1); m, d = (q + w) / 2, np.sqrt(((q - w) / 2) ** 2 + r ** 2); hi, lo = np.sqrt(m + d), np.sqrt(np.maximum(m - d, 0)); big = area > 1e-7
    usual = np.average(np.sqrt(hi * lo)[big], weights=area[big]) if big.any() else 1; small = area < .12; good = big & (small | (hi < most * np.maximum(lo, 1e-9)) & (hi < cap * usual) & (lo > usual / cap)); mended = 0
    if good.all() or not good.any(): return pos, nrm, uv, tri, 0
    gx, gy = gx.copy(), gy.copy(); share = {}; heap = []; done = good.copy(); base = u[:, 0].copy()
    for f, t in enumerate(T.tolist()):
        for i in range(3): s, o = t[i], t[(i + 1) % 3]; share.setdefault((min(s, o), max(s, o)), []).append(f)
    def offer(f):
        for i in range(3):
            s, o = T[f, i], T[f, (i + 1) % 3]
            for g in share[(min(s, o), max(s, o))]:
                if not done[g] and big[g] and n[f] @ n[g] > -.2: heapq.heappush(heap, (-np.linalg.norm(pos[tri[f, i]] - pos[tri[f, (i + 1) % 3]]) * (.2 + max(n[f] @ n[g], 0)), f, i, g))
    for f in np.flatnonzero(good & ~small): offer(f)
    look = lambda f, v: base[f] + gx[f] * ((v - p[f, 0]) @ x[f]) + gy[f] * ((v - p[f, 0]) @ y[f]); U = u.copy()
    while heap:
        _, f, i, g = heapq.heappop(heap)
        if done[g]: continue
        A, B = pos[tri[f, i]], pos[tri[f, (i + 1) % 3]]; s = (B - A) / np.linalg.norm(B - A); inn_f, inn_g = np.cross(n[f], s), np.cross(n[g], s)      # both lie to the left of the shared edge as f walks it; g continues on the other side
        ua, us, ut = look(f, A), gx[f] * (s @ x[f]) + gy[f] * (s @ y[f]), gx[f] * (inn_f @ x[f]) + gy[f] * (inn_f @ y[f]); U[g] = [ua + us * ((v - A) @ s) + ut * ((v - A) @ inn_g) for v in p[g]]
        base[g] = U[g, 0]; gx[g] = us * (x[g] @ s) + ut * (x[g] @ inn_g); gy[g] = us * (y[g] @ s) + ut * (y[g] @ inn_g); done[g] = True; mended += 1; offer(g)
    key = np.c_[tri.reshape(-1), np.round(U.reshape(-1, 2) * 4000).astype(np.int64)]; _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True); v = tri.reshape(-1)[first]; return pos[v], nrm[v], U.reshape(-1, 2)[first], back.reshape(-1, 3), mended

# ---- the window side
def radiator():
    """Sixteen cast sections (the game: sixteen boxes in the same places), two pipes through them, and the riser that such a radiator hangs on: the way up for him"""
    f, b = np.linspace(0, np.pi, 6), np.linspace(np.pi, TAU, 4); a = np.r_[f, b]; sx, sz = np.cos(a) * 2.2, np.sin(a) * 2.2 + np.r_[np.full(6, 1.8), np.full(4, -1.8)]; sx = np.r_[sx[:6], sx[7:-1], sx[0]]; sz = np.r_[sz[:6], -1.8, sz[7:-1], -1.8, sz[0]]; sx = np.r_[sx[:6], -2.2, sx[6:-1], 2.2, sx[-1]]
    rows = ((7.5, .5, .66), (8.3, 1, 1), (33.7, 1, 1), (34.5, .5, .66)); P = np.array([np.c_[sx * kx, np.full(len(sx), y), sz * kz] for y, kx, kz in rows]); P = np.vstack([np.broadcast_to((0, 7.5, 0), P[:1].shape), P, np.broadcast_to((0, 34.5, 0), P[:1].shape)])
    g = grid(P, ring=True); out = [move(g, (-27 + 5.2 * i, 0, -172)) for i in range(16)]
    for y in (9.5, 32.5):   # flat hub pipes between the sections, a plug at the left end, a nut and a short pipe to the riser at the right end
        a = np.linspace(0, TAU, 9); ring = lambda x, r, q=1.: np.c_[np.full(9, x), y + np.sin(a) * r, -172 + np.cos(a) * r * q]; out.append(grid([ring(-25, 1.5, 1.4), ring(51, 1.5, 1.4)], ring=True))
        hexa = np.linspace(0, TAU, 7); nut = lambda x, r: np.c_[np.full(7, x), y + np.sin(hexa) * r, -172 + np.cos(hexa) * r]; dot = lambda x: np.broadcast_to((x, y, -172), (7, 3))
        out.append(grid([dot(-30), nut(-30, .9), nut(-29.7, 1.35), nut(-28.6, 1.35)], ring=True, hard=(1, 2))); out.append(grid([nut(52.6, 1.3), nut(54.1, 1.3), nut(54.3, .7)], ring=True, hard=(1,))); out.append(grid([ring(54, .68), ring(57, .68)], ring=True))
        out.append(turned([(.9, y - 1.3), (1.28, y - 1.1), (1.28, y + 1.1), (.9, y + 1.3)], 10, (57, 0, -172)))
    out.append(turned([(1.75, 0), (1.7, .22), (.95, .42), (.9, .6), (.9, 39.5)], 10, (57, 0, -172), hard=(1,))); out.append(turned([(.9, 38.7), (1.5, 39.2), (1.6, 39.5)], 10, (57, 0, -172))); return join(*out)

def sill():
    """The board under the window: round nose, front corners cut away before the curtains, so that they hang down free beside it"""
    x = np.r_[-53, -53, -41.5, -38.6, -37, -35.6, -33]; z = np.r_[-185, -170, -170, -168.6, -166, -162.6, -161]; X = np.r_[x, 24 - x[::-1]]; Z = np.r_[z, z[::-1]]; P = np.c_[X, Z]; d = np.gradient(P, axis=0); d[1] = (6, 6); d[-2] = (6, -6); d[0] = (0, 1); d[-1] = (0, -1); d /= np.linalg.norm(d, axis=1, keepdims=True); out = np.c_[-d[:, 1], d[:, 0]]
    mid = np.linspace(-33, 57, 5)[1:-1]; P = np.vstack([P[:7], np.c_[mid, np.full(3, -161.)], P[7:]]); out = np.vstack([out[:7], np.tile((0, 1.), (3, 1)), out[7:]]); line = ((-1.4, 39.5), (-.5, 39.6), (-.08, 40.1), (0, 41), (-.08, 41.9), (-.5, 42.42), (-1.2, 42.5)); rows = [np.c_[P[:, 0] + out[:, 0] * a, np.full(len(P), y), P[:, 1] + out[:, 1] * a] for a, y in line]
    edge = grid(np.array(rows)); c = faces(edge[0], edge[3]); mid3 = edge[0][edge[3]].mean(1)
    if (c * (mid3 - (12, 41, -180))).sum() < 0: edge = (edge[0], -edge[1], edge[2], edge[3][:, ::-1], None)
    flat = []
    for row, up in ((rows[-1], 1), (rows[0], -1)): back = row.copy(); back[:, 2] = -185; g = grid(np.array([row, back])); f = faces(g[0], g[3])[:, 1].sum(); flat.append((g[0], np.tile((0., up, 0), (len(g[0]), 1)), g[2], g[3] if f * up > 0 else g[3][:, ::-1], None))
    return join(edge, *flat)

CURTAINS = ((-74., 1, .0, 40.), (98., -1, 2.4, 40.))      # outer edge (it hangs straight), which way it goes, turn of the folds, width
def curtain_width(y): t = np.clip((np.asarray(y, float) - 3) / 155, 0, 1); return 40 - 8.8 * np.sin(np.pi * np.clip(t / .87, 0, 1)) ** 1.5      # drawn together a little at y 72, as in the game
def curtain_z(way, y, turn):
    """The cloth: way = how far across, 0 (outer edge) .. 1; answers x offset from the outer edge and z of the front. Seven folds and a bit, round like a hose, deeper toward the floor."""
    y = np.asarray(y, float); f = TAU * 7.25 * np.asarray(way) + turn; a = 3.05 - 1.15 * np.clip(y / 158, 0, 1) ** .8; a = a + .5 * np.sin(TAU * 2.2 * np.asarray(way) + turn * 1.7); w = curtain_width(y); return np.asarray(way) * w - .36 * (a / 3) * np.sin(2 * f) * w / 40, -165.0 + a * np.sin(f)
def curtains():
    """Two curtains as clean cloth: folds, a hem turned to the back with its seam, turned sides, rings on the rail"""
    out = []; red = np.array([1., 1, 1])
    for x0, sg, turn, _ in CURTAINS:
        f = np.linspace(0, 1, 7 * 8 + 3); bends = np.linspace(.5, 158, 12); ys = np.array([.6, 3.5, 3.9, 4.3, *bends[1:-1], 157.6]); P = []; at = lambda y: np.stack(curtain_z(f, y, turn))      # bent at the same heights as the hard cloth (room_colliders.py) and straight between them, or its edge would stand before him who hangs there
        for y in ys: j = min(int((y - bends[0]) / (bends[1] - bends[0]) + 1e-6), len(bends) - 2); k = (y - bends[j]) / (bends[j + 1] - bends[j]); dx, z = at(bends[j]) * (1 - k) + at(bends[j + 1]) * k; P.append(np.c_[x0 + sg * dx, np.full(len(f), y), z])
        P = np.array(P); n = grid(P)[1].reshape(P.shape); n = n * np.sign(n[..., 2].sum() or 1); P[2] -= n[2] * .13      # the seam lies a little deeper
        # hem: round the lower edge and up again behind the cloth, close to it (he fits behind there); the sides likewise
        back = np.array([P[0] - n[0] * .06 - (0, .08, 0), P[0] - n[0] * .14, P[1] - n[1] * .12]); P = np.vstack([back[::-1], P]); g0 = grid(P); n = g0[1].reshape(P.shape); n = n * np.sign(n[5:, :, 2].sum()); sides = []
        for i, j in ((0, 1), (-1, -2)): e = P[:, i] - n[:, i] * .12; w = P[:, j] - P[:, i]; w = w / np.linalg.norm(w, axis=1, keepdims=True); f = e + w * .6 - n[:, i] * .05; e[:3] = f[:3] = P[:3, i]; sides += [f[:, None], e[:, None]]      # the turned side lies flat on the back of the cloth: standing off into the fold, it hid whoever hung there
        P = np.concatenate([sides[0], sides[1], P, sides[3], sides[2]], 1); C = np.ones(P.shape) * (.72 + .28 * np.clip((P[..., 2:] + 168.4) / 6, 0, 1)); C[3:7] *= np.array([.8, .86, .5, .9])[:, None, None]; C[:3] *= .7; C[-1] *= .8; g = grid(P, col=C); s = np.sign(faces(g[0], g[3])[len(g[3]) // 3:, 2].sum()); out.append(g if s > 0 else (g[0], -g[1], g[2], g[3][:, ::-1], g[4]))
    return join(*out)
def rail():
    """The curtain rail as in the game (r 1.2, x -88..112, y 159), its knobs, three arms that carry it, and the rings of the curtains"""
    out = [grid([np.c_[np.full(13, x), 159 + np.sin(a) * 1.2, -165 + np.cos(a) * 1.2] for a in [np.linspace(0, TAU, 13)] for x in (-88, -20, 45, 112)], ring=True)]
    for x, s in ((-88, -1), (112, 1)): k = turned([(0, -2.1), (1.2, -1.75), (2, -.7), (2, .5), (1.4, 1.6), (.95, 2.0), (1.35, 2.5), (1.35, 3)], 12); q = k[0][:, [1, 0, 2]]; m = k[1][:, [1, 0, 2]]; q, m = q * (-s, 1, 1) , m * (-s, 1, 1); t = k[3] if s > 0 else k[3][:, ::-1]; out.append((q + (x + s * 1.6, 159, -165), m, k[2], t, None))
    for x in (-82, 12, 106): out += [tube([(x, 154.2, -179.9), (x, 154.2, -167.2), (x, 154.9, -165.6), (x, 156.2, -165), (x, 157.9, -165)], .42, 6), tuple(v for v in rosette(x))]
    a, b = np.linspace(0, TAU, 12), np.linspace(0, TAU, 4)
    for x0, sg, turn, _ in CURTAINS:
        for i in range(7): w = ((np.pi / 2 - turn) % TAU + TAU * i) / (TAU * 7.25); x = x0 + sg * float(curtain_z(w, 157, turn)[0]); out.append(grid(np.array([[(x + np.sin(q) * .22, 158.75 + np.sin(p) * (1.62 + np.cos(q) * .22), -165 + np.cos(p) * (1.62 + np.cos(q) * .22)) for p in a] for q in b]), ring=True))
    for i, g in enumerate(out):   # light must fall on the outside
        c = g[0].mean(0); f = faces(g[0], g[3])
        if i > 2 and ((f * g[1][g[3]].mean(1)).sum(1)).sum() < 0: out[i] = (g[0], g[1], g[2], g[3][:, ::-1], g[4])
    return join(*out)
def rosette(x): k = turned([(1.7, 0), (1.6, .35), (.6, .6)], 10); return k[0][:, [0, 2, 1]] * (1, -1, 1) + (x, 154.2, -180), k[1][:, [0, 2, 1]] * (1, -1, 1), k[2], k[3], None

# ---- the floor lamp: brass, and cloth that glows (its colours are light: the material multiplies its glow with them, 1 = the bulb itself)
LAMP = np.array((44., 0, 164)); BULB = 87.
def shade_r(y): return 15.6 + (np.asarray(y, float) - 76) * (9.1 - 15.6) / 23
def glow(r, y, k=.44):
    """light on the cloth: strong at the height of the bulb, orange and dim toward the hems"""
    d = np.hypot(r, np.asarray(y, float) - BULB); l = np.clip((12.4 / d) ** 2 * (np.asarray(r, float) / d) ** .4, 0, 1.6); return np.stack([k * l ** 1.25, k * l ** 1.7, k * l ** 2.3], -1)
def lamp_brass():
    foot = turned([(10.75, 0), (11, .25), (11, .95), (10.75, 1.25), (9.6, 1.38), (6.6, 1.8), (4.2, 2.35), (2.7, 3), (1.75, 3.9), (1.3, 5)], 28, LAMP); pole = turned([(1.3, 4.9), (1.62, 5.25), (1.62, 5.7), (1.15, 6.05), (.98, 6.5), (.82, 79.8)], 12, LAMP)
    top = turned([(.85, 74.7), (1.35, 74.95), (1.35, 76.1), (.85, 76.4)], 12, LAMP); lamp = turned([(.8, 79.4), (1.55, 80.2), (1.7, 81), (1.7, 83.4), (1.35, 84.1), (1.2, 84.6)], 12, LAMP); out = [foot, pole, top, lamp]
    for a in np.radians((-90, 30, 150)): u = np.array((np.cos(a), 0, np.sin(a))); out.append(tube([LAMP + u * 1.0 + (0, 75.6, 0), LAMP + u * 8 + (0, 75.6, 0), LAMP + u * 15.35 + (0, 75.6, 0)], .22, 6))
    for a in np.radians((90, 210, 330)): u, s = np.array((np.cos(a), 0, np.sin(a))), np.array((-np.sin(a), 0, np.cos(a))); out.append(grid([[LAMP + (0, y, 0) + u * r + s * w for w, y in ((-.24, 98.95), (-.14, 99.06), (.14, 99.06), (.24, 98.95))] for r in (.9, 8.9)]))
    out.append(turned([(1.5, 98.95), (1.42, 99.08), (.75, 99.1), (.62, 98.99), (0, 98.99)], 14, LAMP))
    for i, g in enumerate(out):
        if (faces(g[0], g[3]) * g[1][g[3]].mean(1)).sum() < 0: out[i] = (g[0], g[1], g[2], g[3][:, ::-1], g[4])
        if 6 < i < 10 and out[i][1][:, 1].mean() < 0: g = out[i]; out[i] = (g[0], -g[1], g[2], g[3][:, ::-1], g[4])
    return join(*out)
def lamp_shade():
    """Cloth over sixteen ribs, a round piped hem below and above, a frosted glass that closes the top (there he can stand), the bulb. uv 0..1 round and up: world.js draws the threads"""
    d = .011; A = []; K = []
    for k in range(16): c = TAU * k / 16; h = TAU / 32; A += [c - d, c + d, c + d * 3.4, c + h, c + 2 * h - d * 3.4]; K += [0, 0, 1, 2, 1]
    A.append(A[0] + TAU); K.append(0); A, K = np.array(A), np.array(K); ys = np.array([76.15, 81.5, 87, 92, 98.8]); P, C, U = [], [], []
    for y in ys: r = shade_r(y) - np.array([0, .03, .14])[K]; P.append(np.c_[44 + np.cos(A) * r, np.full(len(A), y), 164 + np.sin(A) * r]); C.append(glow(shade_r(y), y) * np.array([.5, 1, 1.06])[K][:, None]); U.append(np.c_[A / TAU, np.full(len(A), (y - 76) / 23)])
    P = np.array(P); P[:, -1] = P[:, 0]; cloth = grid(P, U, C, ring=True); out = [cloth]
    for y, r in ((76.12, 15.6), (98.88, 9.12)):   # piping
        a = np.linspace(0, TAU, 29); b = np.linspace(0, TAU, 5); base = glow(r, y) * .62; R = np.array([np.c_[44 + np.cos(a) * (r + np.cos(q) * .3), np.full(29, y + np.sin(q) * .3), 164 + np.sin(a) * (r + np.cos(q) * .3)] for q in b]); Cq = np.array([np.tile(base * (.75 + .25 * np.cos(q)), (29, 1)) for q in b]); out.append(grid(R, np.stack([np.c_[a / TAU, np.full(29, .5 + .001 * q)] for q in b]), Cq, ring=True))
    rr = np.array([8.95, 6.6, 3.4, 0]); light = np.array([glow(12., BULB) [None][0] * .95 * (144 / (144 + r * r)) ** 1.6 for r in rr]); out.append(turned(np.c_[rr, np.full(4, 98.95)], 28, LAMP, col=light, uv=lambda k, s: (1.25 / 640, 1.25 / 230)))
    b = np.array([(1.2, 84.4), (1.35, 85.3), (2.35, 87.6), (1.75, 89.7), (0, 90.7)]); out.append(turned(b, 12, LAMP, col=np.tile((.78, 1., 1.), (5, 1)), uv=lambda k, s: (1.25 / 640, 1.25 / 230)))
    for i, g in enumerate(out):
        if (faces(g[0], g[3]) * g[1][g[3]].mean(1)).sum() < 0: out[i] = (g[0], g[1], g[2], g[3][:, ::-1], g[4])
    return join(*out)

# ---- dishes (they are drawn many times, so every point counts)
WHITE = (.5, .1)      # a white spot of the cotton boll picture
def dish(line, sides):
    """[(radius, y, how far up the picture | None = white)]; where the picture ends the point is there twice"""
    p, share, n = [], [], len(line); L = np.array([l[:2] for l in line], float); a = np.linspace(0, TAU, sides + 1); d = np.diff(L, axis=0); l = np.linalg.norm(d, axis=1); nr = np.zeros((n, 2))
    for i in range(n - 1):
        if l[i] > 1e-6: m = np.array([d[i, 1], -d[i, 0]]) / l[i]; nr[i] += m; nr[i+1] += m
    for i in range(n - 1):
        if l[i] <= 1e-6: nr[i] = nr[i+1] = nr[i] + nr[i+1]
    nr[np.array([k for k in range(n) if L[k, 0] < 1e-6], int), 0] = 0; nr /= np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-9)
    P = np.stack([L[:, :1] * np.cos(a), np.repeat(L[:, 1:], sides + 1, 1), L[:, :1] * np.sin(a)], -1).reshape(-1, 3); N = np.stack([nr[:, :1] * np.cos(a), np.repeat(nr[:, 1:], sides + 1, 1), nr[:, :1] * np.sin(a)], -1).reshape(-1, 3); U = np.array([[(1 - j / sides, w) if w is not None else WHITE for j in range(sides + 1)] for _, _, w in line], float).reshape(-1, 2)
    I = np.arange(n * (sides + 1)).reshape(n, -1); q = np.stack([I[:-1, :-1], I[1:, :-1], I[1:, 1:], I[:-1, 1:]], -1).reshape(-1, 4); t = np.vstack([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); t = t[np.linalg.norm(faces(P, t), axis=1) > 1e-7]; used, back = np.unique(t, return_inverse=True); return P[used], N[used], U[used], back.reshape(-1, 3), None
def piala(): return dish([(0, 0, 0.), (1.3, 0, .25), (1.35, .5, .34), (2.02, 1.08, .51), (2.72, 2.2, .76), (2.89, 2.8, .88), (3, 3.34, 1.), (2.94, 3.43, 1.), (2.87, 3.35, 1.), (2.87, 3.35, None), (2.74, 2.8, None)], 20)
def bowl(): return dish([(0, 0, 0.), (3.4, 0, .32), (3.5, .8, .39), (4.55, 1.22, .5), (5.4, 1.8, .6), (6.8, 3.6, .81), (7.08, 4.6, .905), (7.2, 5.48, 1.), (7.1, 5.64, 1.), (6.98, 5.5, 1.), (6.98, 5.5, None), (6.8, 4.5, None)], 28)
def plate():
    d = dish([(3.6, .05, None), (6.78, 1.36, None), (6.95, 1.52, None), (6.95, 1.52, 1.), (6.86, 1.64, 1.), (6.4, 1.37, .92), (4.6, .76, .65), (3.6, .46, .51), (0, .45, 0.)], 22); return d

def lining(): return dish([(2.76, 2.86, None), (2.58, 2.2, None), (1.7, .95, None), (0, .6, None)], 20)      # the inside of a cup with nothing in it
def teapot(gold=(.083, .72)):
    """the lid with its knob, and the spout: wide where it leaves the pot, narrow above, with a lip; and the dark one sees in it"""
    lid = turned([(2.5, 8.3), (2.44, 8.62), (2.25, 8.92), (1.65, 9.25), (.95, 9.5), (.52, 9.66), (.45, 9.84), (.62, 10.12), (.76, 10.42), (.66, 10.68), (.36, 10.86), (0, 10.9)], 16)
    p = np.array([(4.2, 3.0), (6.3, 4.2), (7.2, 6.4), (8.4, 8.0)]); r = np.array([1.1, .8, .5, .4]); q = np.vstack([2 * p[0] - p[1], p, 2 * p[3] - p[2]]); way, wide = [], []      # the points of the game, joined by a round line
    for i in range(3):
        for t in np.linspace(0, 1, 4)[:None if i == 2 else -1]: a, b, c, d = q[i:i+4]; way.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)); wide.append(np.interp(i + t, range(4), r))
    way = np.array(way); u = way[-1] - way[-2]; u /= np.linalg.norm(u); g = tube(np.c_[way, np.zeros(len(way))], wide, 12); e = np.array((*way[-1], 0.)); u = np.array((*u, 0.)); ring = (g[0][-13:] - e) / wide[-1]; ring = ring if np.allclose(np.linalg.norm(ring, axis=1), 1, atol=.01) else 1 / 0
    mouth = grid(np.array([e + ring * w + u * h for w, h in ((.4, 0), (.47, .05), (.45, .1), (.36, .09), (.3, -.05), (.27, -.45))]), ring=True, flip=True)
    g = join(lid[:4] + (None,), g, mouth); return g[0], g[1], np.tile(np.array(gold), (len(g[0]), 1)), g[3], None
def spout_dark():
    """a small round piece deep in the mouth of the spout"""
    a = np.array((7.2, 6.4)); b = np.array((8.4, 8.0)); u = (b - a) / np.linalg.norm(b - a); c = b - u * .25; v = np.array((-u[1], u[0])); t = np.linspace(0, TAU, 11)[:-1]; P = np.array([(*c, 0)] + [(*(c + v * np.cos(k) * .34), np.sin(k) * .34) for k in t]); I = np.array([(0, 1 + (k + 1) % 10, 1 + k) for k in range(10)]); I = I if (faces(P, I)[:, :2] @ u).sum() > 0 else I[:, ::-1]
    return P, np.tile((*u, 0.), (11, 1)), np.zeros((11, 2)), I, None
def tea_cup():
    g = turned([(2.86, 3.12), (2.68, 3.05), (0, 3.05)], 16); r = np.hypot(g[0][:, 0], g[0][:, 2]); return g[:4] + (np.array((.06, .011, .001)) * (1 + (r / 2.86)[:, None] ** 2 * np.array((1.9, 2.8, 2.))),)      # thinner toward the rim, so lighter
def drink():
    """pomegranate juice in a wine glass, up to .4 under its rim"""
    g = turned([(0, 2.54), (.74, 2.75), (1.07, 3.6), (.995, 5.02), (0, 5.02)], 16, hard=(3,)); y = g[0][:, 1:2]; return g[:4] + (np.array((.30, .006, .012)) * (.55 + .45 * (y - 2.5) / 2.5),)

# ---- food
def noise(p, seed=1): p = np.asarray(p, float) * 1.0; k = np.random.RandomState(seed).normal(size=(5, 3)) * 1.7; return sum(np.sin(p @ q + i * 2.1) for i, q in enumerate(k)) / 5
def tangerine(peel):
    """one fruit, stalk up: a dent above and below, a star of green"""
    o = ball(2.05, 21, 11, .868, lambda a: 1 - .15 * np.exp(-(a / .3) ** 2) - .07 * np.exp(-((np.pi - a) / .3) ** 2)); arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))]; g = turned(o, 21, uv=lambda k, s: (s * 11, arc[k])); y = g[0][:, 1:2] / 1.75
    c = np.asarray(peel) * (1 + .1 * noise(g[0] * .8, 3)[:, None]) * np.where(y > 0, 1 + .25 * y ** 4 * np.array((0., 1, .5)), 1 - .1 * y ** 2); skin = g[:4] + (np.clip(c, 0, 1),); y0 = o[-1, 1]; a = np.linspace(0, TAU, 11); star = [np.c_[np.cos(a) * r, np.full(11, h), np.sin(a) * r] for r, h in ((np.where(np.arange(11) % 2, .17, .46), y0 + .13), (.13, y0 + .1), (.1, y0 + .34), (0, y0 + .36))]
    s = grid(np.array(star), np.full((4, 11, 2), .0) + np.stack(np.meshgrid(np.arange(11) * .11, np.arange(4) * .1), -1), ring=True); s = s if (faces(s[0], s[3])[:, 1]).sum() > 0 else (s[0], -s[1], s[2], s[3][:, ::-1], None); return join(skin, paint(s, (.05, .10, .02)))
def grape(skin):
    g = turned(ball(.8, 11, 6, 1.18), 11); y = g[0][:, 1:2] / .94; bloom = np.clip(.35 + .45 * y + .5 * noise(g[0] * 2.2, 5)[:, None], 0, 1); return g[:4] + (np.asarray(skin) * (1 - bloom * .5) + np.array((.075, .06, .10)) * bloom * .55,)
def grapes(box):
    """box: [(middle, half size)] of the game's berries -> matrices of those that are seen, and the stalk"""
    m = np.array([b[0] for b in box]); rng = np.random.RandomState(8); s = rng.normal(size=(160, 3)); s /= np.linalg.norm(s, axis=1, keepdims=True); keep = []
    for i, c in enumerate(m):
        p = c + s * .84; free = np.ones(len(p), bool)
        for t in (0, .5, 1.1, 2, 3.2):
            q = p + s * t; e = np.linalg.norm((q[:, None] - np.delete(m, i, 0)[None]) / (.8, .94, .8), axis=2).min(1); free &= (e > .98) & (q[:, 1] > 45)
        keep.append(free.mean())
    keep = np.flatnonzero(np.array(keep) > .06); mats = []
    for i in keep:   # every berry hangs a little differently
        a, b, c = rng.uniform(0, TAU), rng.normal(0, .35), rng.uniform(.93, 1.06); M = np.eye(4); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]) @ np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]]); M[:3, :3] = R * c; M[:3, 3] = np.maximum(m[i], (-1e9, 45.12 + .9 * c, -1e9)); mats.append(M)
    top = m[np.argsort(m[:, 0])[:6]].mean(0); way = [m[len(m) // 2] * (1, 1, 1), (top + m[len(m) // 2]) / 2 + (0, .5, 0), top + (-.4, 1.0, -.3), top + (-1.9, 1.35, -.8), top + (-3.2, .5, -1.3), top + (-3.9, -.7, -1.5)]; stem = [tube(way, [.09, .11, .14, .17, .19, .23], 6, ends=True)]
    for a, b in ((2, (.6, .5, 1.5)), (2, (.9, .3, -1.4)), (3, (.5, -.9, .8))): stem.append(tube([way[a], np.asarray(way[a]) + np.asarray(b) * .6 + (0, .15, 0), np.asarray(way[a]) + b], [.1, .08, .05], 5))
    return mats, paint(join(*stem), (.10, .085, .025))

def die():
    """a cut cube, foot at y -1, top at y 0: its top flat, its sides rounded into each other, no underside (that is in the salad)"""
    c = np.array(((-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5))); top = np.c_[c[:, 0] * .93, np.zeros(4), c[:, 1] * .93]; rim = np.c_[c[:, 0], np.full(4, -.09), c[:, 1]]; low = rim - (0, .91, 0); u = c / np.hypot(.5, .5); I = np.arange(4); J = (I + 1) % 4
    P = np.vstack([top, rim, low]); N = np.vstack([np.c_[u[:, 0] * .35, np.full(4, .937), u[:, 1] * .35], np.c_[u[:, 0] * .85, np.full(4, .5), u[:, 1] * .85], np.c_[u[:, 0], np.zeros(4), u[:, 1]]]); T = [[0, 2, 1], [0, 3, 2]]
    for a in (0, 4): T += [[a + i, a + j, a + 4 + j] for i, j in zip(I, J)] + [[a + i, a + 4 + j, a + 4 + i] for i, j in zip(I, J)]
    T = np.array(T); f = faces(P, T); bad = (f * N[T].mean(1)).sum(1) < 0; T[bad] = T[bad][:, ::-1]; return P, N, np.zeros((12, 2)), T, None
def salad(at, kinds, cream, seed, many=78, peas=0):
    """A smooth heap up to the rim of a bowl (at = its foot) and dice that look out of it by at most .35 -> heap, [(matrix, colour)] of the dice, of the peas"""
    rng = np.random.RandomState(seed); at = np.asarray(at, float); top = lambda r: 5.52 - .38 * (r / 6.6) ** 2.4; rr = np.array([6.86, 6.6, 5.2, 3.6, 1.8, 0]); heap = turned(np.c_[rr, [4.86, 5.1, *top(rr[2:])]], 22); p = heap[0].copy(); p[:, 1] += .09 * noise(p * 1.1, seed) * (np.hypot(p[:, 0], p[:, 2]) < 6.4)
    c = np.asarray(cream) * (1 + .22 * noise(p * .9, seed + 1)[:, None]); heap = move((p, heap[1], heap[2], heap[3], np.clip(c, 0, 1)), at); dice, balls = [], []; share = np.array([k[1] for k in kinds]); share = share / share.sum()
    for i in range(many):
        r, a = 5.95 * np.sqrt((i + .5) / many), i * 2.39996 + rng.uniform(-.12, .12); size = rng.uniform(.95, 1.35); tx, tz = rng.normal(0, .16, 2); q = rng.uniform(0, TAU); X, Y = np.array((np.cos(q), 0, np.sin(q))), np.array((tx, 1, tz)); Y /= np.linalg.norm(Y); X -= Y * (X @ Y); X /= np.linalg.norm(X); R = np.stack([X, Y, np.cross(X, Y)], 1)
        M = np.eye(4); M[:3, :3] = R * size * np.array([1, .8, rng.uniform(.8, 1.05)]); M[:3, 3] = at + (np.cos(a) * r, top(r) + rng.uniform(.02, .24), np.sin(a) * r); k = rng.choice(len(kinds), p=share); dice.append((M, np.clip(np.asarray(kinds[k][0]) * rng.uniform(.82, 1.14), 0, 1)))
    for i in range(peas): r, a = 5.9 * np.sqrt((i + .5) / peas), i * 2.39996 + 1.2; M = np.eye(4); M[:3, :3] *= .46; M[:3, 3] = at + (np.cos(a) * r, top(r) + .02 + .1 * rng.uniform(), np.sin(a) * r); balls.append((M, np.clip(np.array((.20, .30, .035)) * rng.uniform(.8, 1.15), 0, 1)))
    return heap, dice, balls

# ---- white wood, the armchair's skirt, the plinth
SKIRTING = ((1, 0), (1, 4.6), (.84, 4.78), (1, 5.0), (.93, 5.7), (.6, 6), (0, 6))
CORNICE = ((0, 156.5), (.9, 156.7), (1.5, 157.5), (1.5, 159.5), (1.8, 160.5), (2.5, 161.5), (3.4, 162.2), (3.5, 162.4), (3.5, 164))
def mouldings():
    """skirting board and cornice of both rooms, one unbroken line (the game: blocks that jump over the door); returns skirting, cornice"""
    room = [((150, -180), (-150, -180), (-150, -30), (-87, -30), (-87, 180), (150, 180)), True]; kitchen = [((272, -190), (156, -190), (156, -30), (272, -30)), True]
    low = [[((150, -136.4), (150, -180), (-150, -180), (-150, -30), (-86.4, -30)), False], [((-87, 50), (-87, 180), (150, 180), (150, -63.6)), False], [((156, -70), (156, -30), (272, -30), (272, -190), (156, -190), (156, -130)), False]]; ends = []
    for x, z, s in ((156, -70, -1), (156, -130, 1)):   # its cut ends beside the kitchen door
        L = np.array(SKIRTING); P = np.vstack([[(0, 0)], L]); p = np.c_[x + P[:, 0], P[:, 1], np.full(len(P), z)]; t = np.array([[0, i, i + 1] for i in range(1, len(P) - 1)]); f = faces(p, t)[:, 2].sum() * s; ends.append((p, np.tile((0., 0, s), (len(p), 1)), np.zeros((len(p), 2)), t if f > 0 else t[:, ::-1], None))
    post = [slab((148, 0, z), (151, 125.6, z + 7), .4, skip=('+x', '-y', '+y')) for z in (-137, -70)] + [slab((148, 125.5, -137), (151, 132.5, -63), .4, skip=('+x',))]      # the door frame, as in the game
    return join(*post, sweep(SKIRTING, low, 60, hard=(1, 3)), *ends), sweep(CORNICE, [room, kitchen], 60, hard=(3, 7))
def skirt(uv_per_unit):
    """The armchair's cloth goes down to the floor in box pleats (he climbs it from there): x +-24.4, z 129.6 .. 174.4, y .15 .. 4"""
    r = 3.2; a = np.linspace(0, np.pi / 2, 4); way = []
    for cx, cz, a0 in ((24.4 - r, 174.4 - r, 0), (-24.4 + r, 174.4 - r, 1), (-24.4 + r, 129.6 + r, 2), (24.4 - r, 129.6 + r, 3)): way += [(cx + np.cos(q + a0 * np.pi / 2) * r, cz + np.sin(q + a0 * np.pi / 2) * r) for q in a]
    way = np.array(way + way[:1]); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))]; n = 28; T, I = [], []
    for i in range(n): b = s[-1] * i / n; k = s[-1] / n; T += [b, b + .45 * k, b + .84 * k, b + .9 * k]; I += [0, 0, 0, .6]
    T = np.array(T + [s[-1]]); I = np.array(I + [0]); x, z = np.interp(T, s, way[:, 0]), np.interp(T, s, way[:, 1]); d = np.c_[np.interp(T + .3, s, way[:, 0], period=s[-1]) - np.interp(T - .3, s, way[:, 0], period=s[-1]), np.interp(T + .3, s, way[:, 1], period=s[-1]) - np.interp(T - .3, s, way[:, 1], period=s[-1])]; d /= np.linalg.norm(d, axis=1, keepdims=True); inn = np.c_[-d[:, 1], d[:, 0]]
    rows = ((5.0, 1.9, 0), (4.1, .1, 0), (3.6, .22, .25), (.5, 0, 1), (.15, .02, 1), (.2, .45, 1)); P = np.array([np.c_[x + inn[:, 0] * (o + I * k), np.full(len(T), y), z + inn[:, 1] * (o + I * k)] for y, o, k in rows]); P[:, -1] = P[:, 0]
    U = np.array([np.c_[T, np.full(len(T), y - o * (j == 0))] for j, (y, o, k) in enumerate(rows)]) * uv_per_unit; C = np.array([1, 1, .6, 1, .7, .4])[:, None, None] * (1 - .45 * (I > 0)[None, :, None] * np.array([0, 0, .6, 1, 1, 1])[:, None, None]) * np.ones(3); g = grid(P, U, C, ring=True); c = faces(g[0], g[3]); mid = g[0][g[3]].mean(1) - (0, 0, 152); return g if (c[:, [0, 2]] * mid[:, [0, 2]]).sum() > 0 else (g[0], -g[1], g[2], g[3][:, ::-1], g[4])
def plinth(): return slab((130.1, 0, 28.1), (149.9, 3.2, 131.9), skip=('+y', '-y', '+x'))
