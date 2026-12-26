"""The room of the game as light web data:  python3 tools/room.py
Writes web/data/room.glb, materials.json (room_tex.py), colliders.json (room_colliders.py), places.json and the room's textures in web/tex.

Steps: every visible shape of the scene (without the tree, people, titles) -> fewer triangles (simplify.py) -> big flat pieces are cut finer ->
soft shade is worked out for every point (rays through a 1-unit grid of the room) -> flat pieces are made light again, keeping the shade ->
everything is painted into the points and merged by material."""
import json, os, time
import numpy as np
import unity, room_tex, room_colliders
from glb import Glb
from simplify import simplify, subdivide, lathe
np.seterr(all='ignore')
lin = room_tex.lin

SKIP = ('Tree', 'Bauble_00', 'Kosmonavt', 'Kosmonavt_1979', 'Yaltiroq', 'Memory_', 'TitleScene', 'StoryScenes', 'Menu', 'HUD', 'Grandma', 'Mosh', 'Laylo', 'Mom', 'Guest', 'Dance', 'Main Camera', 'MirrorView')
SKIP_PATH = ('Room/Television/Clock',)                    # only shown at midnight

# triangles to keep: a number, or ('error', units the surface may move)
KEEP = {'Room_Curtains': 1700, 'Look_Tablecloth': 1650, 'Look_ArmchairCloth': 2000, 'Look_ArmchairLace': 200, 'Look_Grapes': 800, 'Look_Tangerines': 660, 'Look_Bread': 420,
        'Look_WallCarpetCloth': 420, 'Look_WallCarpetRows': 640, 'Look_CabinetBrass': 640,
        'Room_CeilingLamp': 700, 'Room_FloorLamp': 170, 'Teapot': 420, 'Look_Bottle': 170, 'Look_BottleFoil': 120, 'Look_Stalks': 130, 'Look_Gift_Large_Ribbon': 500, 'Look_Gift_Medium_Ribbon': 500, 'Look_Gift_Small_Ribbon': 500,
        'SwitchBox': 420, 'SwitchButton': 180, 'SwitchCord': 300, 'Look_TvKnobs': 120, 'Look_ArmchairFeet': 160}
LATHE = {'CrystalGlass': (20, .035), 'CrystalFar': (10, .06), 'Piala': (14, .05), 'Plate': (18, .05), 'Bowl': (18, .07), 'LampShade': (15, .1), 'Room_FloorLampShade': None}
TWICE = {'Room_Curtains': lambda c, p: np.tile((0, 0, 1.), (len(c), 1)), 'Look_Tablecloth': lambda c, p: c - p.mean(0), 'Look_ArmchairLace': lambda c, p: c - (0, 45, 168)}   # cloth stored with a front and a back: one is enough (doubleSide); the side toward the room stays
FINE = {'Look_WallFaces': 9, 'Room_Walls': 9, 'Room_Ceiling': 13, 'Look_CabinetWood': 8, 'Look_TvStand': 10, 'Room_Trim': 45, 'Look_ShelfEdges': None}

SOFT = ('Look_CabinetWood', 'Look_TableWood', 'Look_TvStand', 'Room_WindowFrame', 'Look_KitchenThings', 'Look_KitchenSteel', 'Look_Frame_Registan', 'Look_TvFoot', 'Look_Covers_GB_BookBlue', 'Look_Covers_GB_BookGreen', 'Look_Covers_GB_BookRed')

# material -> (merged material, colour is painted into the points)
def painted(M):
    P = {}
    for n in ('RM_Fringe', 'RM_Leaf', 'RM_Olivier'): P[n] = 'VC_Matte'
    P['RM_Ceiling'] = P['RM_Curtain'] = 'RM_Curtain'; P['RM_WhitePaint'] = 'RM_WhitePaint'   # these keep the game's names: world.js knows by them what hangs on the walls
    for n in ('RM_Beet', 'RM_Tangerine', 'RM_SwitchDark', 'RM_SwitchCream', 'GB_TvFrame'): P[n] = 'VC_Satin'
    for n in ('RM_Enamel', 'RM_BottleGlass', 'RM_GlassEdge', 'RM_Grape', 'RM_SwitchRed'): P[n] = 'VC_Gloss'
    for n in ('RM_Brass', 'RM_Steel'): P[n] = 'RM_Brass'
    for n in ('RM_RibbonRed', 'RM_RibbonGold', 'RM_RibbonSilver'): P[n] = 'VC_Ribbon'
    for n in ('RM_Walnut', 'RM_Oak'): P[n] = 'RM_Wood'
    for n in ('GB_BookBlue', 'GB_BookGreen', 'GB_BookRed'): P[n] = 'RM_Linen'
    return {k: (v, lin(np.array(M[k]['c']['_BaseColor'][:3]))) for k, v in P.items()}

class Piece:
    """name, material, colour (linear, painted) and the arrays in world coordinates"""
    def __init__(s, name, mat, tint, pos, nrm, uv, tri): s.name, s.mat, s.tint, s.pos, s.nrm, s.uv, s.tri = name, mat, tint, np.asarray(pos, float), np.asarray(nrm, float), np.asarray(uv, float), np.asarray(tri); s.ao = np.ones(len(s.pos))
    def clean(s):
        """no point without a direction (one such point turns everything that mirrors the room black)"""
        l = np.linalg.norm(s.nrm, axis=1); bad = np.flatnonzero(~(l > .2))
        if len(bad):
            c = np.cross(s.pos[s.tri[:, 1]] - s.pos[s.tri[:, 0]], s.pos[s.tri[:, 2]] - s.pos[s.tri[:, 0]]); f = np.zeros_like(s.pos); [np.add.at(f, s.tri[:, i], c) for i in range(3)]; s.nrm[bad] = f[bad]; l = np.linalg.norm(s.nrm, axis=1); s.nrm[l < 1e-9] = (0, 1, 0)
        s.nrm /= np.linalg.norm(s.nrm, axis=1, keepdims=True)
    def take(s, keep, tri): s.pos, s.nrm, s.uv, s.ao, s.tri = s.pos[keep], s.nrm[keep], s.uv[keep], s.ao[keep], tri

def islands(pos, tri):
    _, k = np.unique(np.round(pos, 3), axis=0, return_inverse=True); k = k.reshape(-1); up = np.arange(k.max() + 1)
    def f(a):
        while up[a] != a: up[a] = up[up[a]]; a = up[a]
        return a
    for a, b, c in k[tri].tolist(): up[f(a)] = f(b); up[f(b)] = f(c)
    return np.array([f(a) for a in k])

def fringe(pos, nrm, uv, tri, every=1):
    """threads: round ones become flat ribbons"""
    out = [[], [], []]; r = islands(pos, tri)
    for i, k in enumerate(np.unique(r)):
        if i % every: continue
        p = pos[r == k]; c = p.mean(0); u, s, v = np.linalg.svd(p - c, full_matrices=False); t = (p - c) @ v[0]; a, b = p[t < t.min() + 1e-2 * np.ptp(t) + .02].mean(0), p[t > t.max() - 1e-2 * np.ptp(t) - .02].mean(0); m = p[np.abs(t - (t.min() + t.max()) / 2) < .3 * np.ptp(t)].mean(0)
        yield a, m, b

def boxes(pos, tri, every=1, grow=1.):
    """little blocks with bevelled edges -> plain blocks"""
    r = islands(pos, tri); P, N, T = [], [], []; whole = []
    for j, k in enumerate(np.unique(r)):
        own = r == k; t = tri[own[tri[:, 0]]]
        if own.sum() != 72: whole.append(t); continue
        if j % every: continue
        c = np.cross(pos[t[:, 1]] - pos[t[:, 0]], pos[t[:, 2]] - pos[t[:, 0]]); a = np.linalg.norm(c, axis=1); x = c[a.argmax()] / a.max(); side = c - (c @ x)[:, None] * x; side[np.abs(c @ x) > .2 * a] = 0; l = np.linalg.norm(side, axis=1); y = side[l.argmax()] / l.max(); z = np.cross(x, y)
        R = np.array([x, y, z]); q = pos[own] @ R.T; lo, hi = q.min(0), q.max(0); m, h = (lo + hi) / 2, (hi - lo) / 2 * grow
        for ax in range(3):
            for sg in (-1, 1):
                n = np.zeros(3); n[ax] = sg; u = np.zeros(3); u[(ax + 1) % 3] = 1; v = np.cross(n, u); b = len(P); P += [(m + h * (n + u * i + v * o)) @ R for i, o in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; N += [n @ R] * 4; T += [[b, b+1, b+2], [b, b+2, b+3]]
    if whole:
        w = np.concatenate(whole); used, back = np.unique(w, return_inverse=True); T = np.vstack([np.array(T), back.reshape(-1, 3) + len(P)]); P = np.vstack([P, pos[used]]); N = np.vstack([N, (whole_normals[used])]) if (whole_normals := boxes.nrm) is not None else N
    return np.array(P), np.array(N), np.array(T)

def soften(pos, nrm, uv, tri):
    """Blocks with bevelled edges: the bevels borrow the points of the big faces beside them. A third of the points, and the edges shine as if they were round."""
    r = islands(pos, tri); _, k = np.unique(np.round(pos, 3), axis=0, return_inverse=True); k = k.reshape(-1); new = np.arange(len(pos)); c = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); a = np.linalg.norm(c, axis=1); n = c / np.maximum(a, 1e-12)[:, None]; of = r[tri[:, 0]]
    for i in np.unique(r):
        own = r == i
        if own.sum() % 72: continue
        t = of == i; w = a * t; x = n[w.argmax()]; w = w * (np.abs(n @ x) < .1)
        if w.max() <= 0: continue
        y = n[w.argmax()]; z = np.cross(x, y); v = np.flatnonzero(own); flat = np.max(np.abs(np.c_[nrm[v] @ x, nrm[v] @ y, nrm[v] @ z]), axis=1) > .985
        if flat.all() or not flat.any(): continue
        best = dict(zip(k[v[flat]].tolist(), v[flat].tolist())); new[v[~flat]] = [best.get(q, p) for q, p in zip(k[v[~flat]].tolist(), v[~flat].tolist())]
    return new[tri]

def front(name, pos, tri):
    """of two triangles in the same place, the one that looks toward the room"""
    _, k = np.unique(np.round(pos, 3), axis=0, return_inverse=True); k = np.sort(k.reshape(-1)[tri], axis=1); _, who, many = np.unique(k, axis=0, return_inverse=True, return_counts=True); who = who.reshape(-1)
    n = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); good = (n * TWICE[name](pos[tri].mean(1), pos)).sum(1); order = np.lexsort((-good, who)); first = np.r_[True, np.diff(who[order]) != 0]; return tri[order[first]]

def tuft(m, every=3.1, wide=1.75):
    """A piece of tinsel: fewer, broader foil strips round a thin core"""
    p, n, c = m.pos, m.nrm, m.col; k = len(p) // 6; pick = np.unique(np.floor(np.arange(0, k, every)).astype(int)); P, N, C, T = [], [], [], []
    for s in pick:
        q = p[s*6:s*6+6].astype(float); mid = (q[0] + q[1]) / 2; tip = (q[4] + q[5]) / 2; half = (q[0] - q[1]) / 2 * wide; b = len(P)
        P += [mid + half, mid - half, tip + half * .55, tip - half * .55]; N += [n[s*6]] * 4; g = float(c[s*6, 0]); C += [[g * .72] * 3, [g * .72] * 3, [g] * 3, [g] * 3]; T += [[b, b+1, b+2], [b+3, b+2, b+1]]
    b = len(P)
    for y in (-.95, .95):
        for i in range(6): a = i * np.pi / 3; P.append((np.cos(a) * .3, y, np.sin(a) * .3)); N.append((np.cos(a), 0, np.sin(a))); C.append([.5] * 3)
    for i in range(6): j = (i + 1) % 6; T += [[b+i, b+6+i, b+j], [b+j, b+6+i, b+6+j]]
    return np.array(P), np.array(N), np.clip(np.array(C), 0, 1), np.array(T)

def gather(scene):
    M = unity.materials(); P = painted(M); pieces, many = [], {}
    for n in sorted(scene.nodes, key=lambda n: n.path):
        top = n.path.split('/')[0]
        if not n.active or any(top == s or (s.endswith('_') and top.startswith(s)) for s in SKIP) or n.path.startswith(SKIP_PATH): continue
        r = unity.node_materials(n); m = unity.node_mesh(n)
        if not r or not r[0] or m is None: continue
        if m.name.startswith('Tuft_'): many.setdefault('Tinsel', []).append(n.matrix); many['Tinsel_mesh'] = m; continue
        if m.name in ('CrystalGlass', 'Piala', 'Plate'): k = 'CrystalFar' if m.name == 'CrystalGlass' and 'RoomLook' in n.path else m.name; many.setdefault(k, []).append(n.matrix); many[k + '_mesh'] = m; continue
        A, t = n.matrix[:3, :3], n.matrix[:3, 3]; B = np.linalg.inv(A).T
        for part, mat in zip(m.parts, r[1]):
            pos, nrm, uv, tri = m.pos.astype(float), m.nrm.astype(float), m.uv.astype(float), part
            if m.name in SOFT: tri = soften(pos, nrm, uv, tri)
            used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
            if m.name in ('Look_RugFringe', 'Look_WallCarpetFringe'):
                q, k, w = [], [], []
                for a, b, c in fringe(pos, nrm, uv, tri):
                    d = c - a; flat = m.name == 'Look_RugFringe'; side = np.cross(d, (0, 1, 0) if flat else (1, 0, 0)); side = side / np.linalg.norm(side) * .24; i = len(q)
                    q += [a + side, a - side, c + side * .7, c - side * .7]; k += [(0, 1, 0) if flat else (1, 0, 0)] * 4; w += [[i, i+1, i+2], [i+1, i+3, i+2]]
                pos, nrm, tri = np.array(q), np.array(k, float), np.array(w); uv = np.zeros((len(pos), 2)); g = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); bad = (g * nrm[tri[:, 0]]).sum(1) < 0; tri[bad] = tri[bad][:, ::-1]
            elif m.name in ('Look_Beet', 'Look_Olivier', 'Room_Trim'):
                boxes.nrm = nrm; dice = m.name != 'Room_Trim'; pos, nrm, tri = boxes(pos, tri, 3 if dice else 1, 1.6 if dice else 1.); uv = np.zeros((len(pos), 2))
                if dice: k, tri = simplify(pos, nrm, uv, tri, target=560); pos, nrm, uv = pos[k], nrm[k], uv[k]
            else:
                if m.name in TWICE: tri = front(m.name, pos, tri); used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
                if m.name == 'Room_FloorLampShade': pos[:, [0, 2]] = (pos[:, [0, 2]] - (44, -t[2] + 164)) * .9 + (44, -t[2] + 164)   # in the game its back rim sticks in the wall
                if m.name == 'Look_BookGold':   # rings round the spines: only the half that looks out of the shelf
                    w = pos @ A.T; r3 = islands(pos, tri); mid = np.zeros(len(pos)); [mid.__setitem__(r3 == i, w[r3 == i, 0].mean()) for i in np.unique(r3)]; tri = tri[w[tri, 0].mean(1) - mid[tri[:, 0]] > -.3]; used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
                done = lathe(pos, nrm, uv, tri, *LATHE[m.name]) if LATHE.get(m.name) else None
                if done is None and KEEP.get(m.name): done = simplify(pos, nrm, uv, tri, target=KEEP[m.name] * len(part) // sum(len(x) for x in m.parts))
                if done is not None: k, tri = done; pos, nrm, uv = pos[k], nrm[k], uv[k]
            mat2, tint = P.get(mat, (mat, None))
            if m.name == 'Look_BookGold': mat2, tint = 'VC_Ribbon', lin(np.array((1., .72, .26)))   # gilding: pure metal would stay black in the shade of the shelf
            pieces.append(Piece(m.name, mat2, tint, pos @ A.T + t, nrm @ B.T, uv, tri))
    return pieces, many

def ground():
    """The parquet, with a hole where the rug lies, and the rug; both as grids (the game: one flat piece each)"""
    def grid(xs, zs, y, hole=None):
        X, Z = np.meshgrid(xs, zs); p = np.c_[X.ravel(), np.full(X.size, y), Z.ravel()]; w = len(xs); t = []
        for j in range(len(zs) - 1):
            for i in range(w - 1):
                if hole and hole[0] - .01 <= xs[i] and xs[i+1] <= hole[1] + .01 and hole[2] - .01 <= zs[j] and zs[j+1] <= hole[3] + .01: continue
                a = j * w + i; t += [[a, a+w, a+1], [a+1, a+w, a+w+1]] if (i + j) % 2 else [[a, a+w, a+w+1], [a, a+w+1, a+1]]
        return p, np.array(t)
    cut = lambda *s: np.concatenate([np.linspace(a, b, max(int(round(abs(b - a) / 5)), 1) + 1)[:-1] for a, b in zip(s, s[1:])] + [[s[-1]]]); out = []
    def lay(name, mat, p, t, uv):
        used, back = np.unique(t, return_inverse=True); p = p[used]; out.append(Piece(name, mat, None, p, np.tile((0., 1, 0), (len(p), 1)), uv(p), back.reshape(-1, 3)))
    # uv as in the game: (-150,180) -> (-2.77789,-.25254), (-150,-180) -> (.25254, 2.77789), (150,-180) -> (2.77789, .25254)
    fl = lambda p: np.c_[-2.7778928 + (180 - p[:, 2]) * 3.0304284 / 360 + (p[:, 0] + 150) * 2.5253572 / 300, -.2525357 + (180 - p[:, 2]) * 3.0304284 / 360 - (p[:, 0] + 150) * 2.5253572 / 300]
    lay('Floor', 'RM_Parquet', *grid(cut(-150, -87, -54.4, 84.4, 150), cut(-180, -64.4, -30, 114.4, 180), 0, (-54.4, 84.4, -64.4, 114.4)), fl); lay('KitchenFloor', 'RM_Parquet', *grid(cut(150, 270), cut(-190, -30), 0), fl)
    lay('Rug', 'RM_Rug', *grid(cut(-55, 85), cut(-65, 115), .035), lambda p: np.c_[(p[:, 0] + 55) / 140, (115 - p[:, 2]) / 180]); return out

def table_top(scene):
    """The top of the tablecloth as a grid inside its own outline (the game: a fan of long splinters, which cannot carry shade)"""
    n = scene.find('Room/RoomLook/TableclothTop'); m = unity.node_mesh(n); p = m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3]; lo, hi = p.min(0), p.max(0); c, h = (lo + hi) / 2, (hi - lo) / 2
    rim = scene.find('Room/RoomLook/Tablecloth'); q = unity.node_mesh(rim).pos @ rim.matrix[:3, :3].T + rim.matrix[:3, 3]; q = q[q[:, 1] > q[:, 1].max() - .02]   # exactly where the hanging part begins, so that no slit is left at the corners
    lo, hi = q.min(0), q.max(0); c, h = (lo + hi) / 2, (hi - lo) / 2; a = np.arctan2(q[:, 2] - c[2], q[:, 0] - c[0]); o = np.argsort(a); a, r = a[o], np.hypot(q[:, 0] - c[0], q[:, 2] - c[2])[o]; X, Z = np.meshgrid(np.linspace(-1, 1, 31), np.linspace(-1, 1, 19)); X, Z = X.ravel() * h[0], Z.ravel() * h[2]
    d = np.maximum(np.hypot(X, Z), 1e-9); ang = np.arctan2(Z, X); edge = d / np.maximum(np.maximum(np.abs(X) / h[0], np.abs(Z) / h[2]), 1e-9); full = np.interp(ang, a, r, period=2 * np.pi); k = np.minimum((full + .14) / edge, 1.01); pos = np.c_[c[0] + X * k, np.full(len(X), hi[1]), c[2] + Z * k]; t = []
    for j in range(18):
        for i in range(30): b = j * 31 + i; t += [[b, b+31, b+1], [b+1, b+31, b+32]] if (i < 15) == (j < 9) else [[b, b+31, b+32], [b, b+32, b+1]]
    return Piece('TableTop', 'RM_Tablecloth', None, pos, np.tile((0., 1, 0), (len(pos), 1)), np.c_[(pos[:, 0] - c[0]) / 60, .8 + (pos[:, 2] - c[2]) / 300], np.array(t))

class Shade:
    """How much of the sky each point sees: rays through a grid of 1-unit cells"""
    LO = np.array([-156., -4, -194]); HI = np.array([278., 170, 188])
    def __init__(s, solids):
        s.n = (s.HI - s.LO).astype(int); s.g = np.zeros(s.n, bool)
        for pos, tri in solids:
            a, b, c = (pos[tri[:, i]] for i in range(3)); e = np.maximum(np.linalg.norm(b - a, axis=1), np.linalg.norm(c - a, axis=1)); e = np.maximum(e, np.linalg.norm(c - b, axis=1)); k = np.clip(np.ceil(e / .7).astype(int), 1, 40)
            for step in np.unique(k):
                q = k == step; i, j = np.meshgrid(np.arange(step + 1), np.arange(step + 1)); ok = i + j <= step; u, v = i[ok] / step, j[ok] / step
                s.mark((a[q][:, None] + (b - a)[q][:, None] * u[None, :, None] + (c - a)[q][:, None] * v[None, :, None]).reshape(-1, 3))
        rng = np.arange(96) + .5; up = 1 - 2 * rng / 96 * .5 - .0; ang = np.pi * (1 + 5 ** .5) * rng; r = np.sqrt(rng / 96); s.dirs = np.c_[np.cos(ang) * r, np.sin(ang) * r, np.sqrt(1 - r * r)]   # more straight up: cosine weighted
        s.steps = np.concatenate([[0, .9, 1.8, 2.8, 4, 5.4, 7, 9, 11.4, 14, 17, 20.5, 24.5, 29, 34]]); s.reach = 38.
    def mark(s, p): i = np.floor(p - s.LO).astype(int); i = i[((i >= 0) & (i < s.n)).all(1)]; s.g[i[:, 0], i[:, 1], i[:, 2]] = True
    def look(s, pos, nrm, flip=False):
        n = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-9); h = np.where(np.abs(n[:, 1:2]) > .9, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(h, n); t /= np.linalg.norm(t, axis=1, keepdims=True); b = np.cross(n, t); out = np.empty(len(pos))
        for i in range(0, len(pos), 4000):
            j = slice(i, i + 4000); d = s.dirs[None, :, :1] * t[j][:, None] + s.dirs[None, :, 1:2] * b[j][:, None] + s.dirs[None, :, 2:] * n[j][:, None]; start = pos[j] + n[j] * 1.75; hit = np.zeros(d.shape[:2]); open_ = np.ones(d.shape[:2], bool)
            for w in s.steps:
                q = np.floor(start[:, None] + d * w - s.LO).astype(int); inside = ((q >= 0) & (q < s.n)).all(2); q = np.clip(q, 0, s.n - 1); full = s.g[q[..., 0], q[..., 1], q[..., 2]] & inside & open_
                hit[full] = (1 - w / s.reach) ** 1.3; open_ &= ~full
            out[j] = 1 - hit.mean(1)
        return out

def inward(p):
    """a little toward the middle of the point's own triangles, so that points on an edge do not start inside the neighbour"""
    c = p.pos[p.tri].mean(1); s = np.zeros_like(p.pos); k = np.zeros(len(p.pos))
    for i in range(3): np.add.at(s, p.tri[:, i], c); np.add.at(k, p.tri[:, i], 1)
    d = s / np.maximum(k, 1)[:, None] - p.pos; l = np.linalg.norm(d, axis=1, keepdims=True); return p.pos + d / np.maximum(l, 1e-9) * np.minimum(l * .5, .8)

def calm(sh, p):
    """big flat pieces: the brightest of five looks close by (so that no point is judged from inside a neighbour), then evened out with the points around it"""
    q = inward(p); n = p.nrm / np.linalg.norm(p.nrm, axis=1, keepdims=True); h = np.where(np.abs(n[:, 1:2]) > .9, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(h, n); t /= np.linalg.norm(t, axis=1, keepdims=True); b = np.cross(n, t); ao = p.ao
    for d in (t, -t, b, -b): ao = np.maximum(ao, sh.look(q + d * 1.3, p.nrm))
    _, k = np.unique(np.round(np.c_[p.pos, n * 3], 2), axis=0, return_inverse=True); k = k.reshape(-1); e = np.vstack([p.tri[:, [0, 1]], p.tri[:, [1, 2]], p.tri[:, [2, 0]]]); m = k.max() + 1; v = np.zeros(m); v[k] = ao; e = k[e]
    for _ in range(2):
        s = np.zeros(m); c = np.zeros(m)
        for i, j in ((0, 1), (1, 0)): np.add.at(s, e[:, i], v[e[:, j]]); np.add.at(c, e[:, i], 1)
        v = np.where(c > 0, v * .5 + .5 * s / np.maximum(c, 1), v)
    return v[k]

def warm(ao, floor=.2): a = np.clip(floor + (1 - floor) * np.clip(ao, 0, 1) ** 1.5, 0, 1)[:, None]; return a ** np.array([.9, 1.04, 1.16])   # shade is warm brown, not grey

class Small(Glb):
    """uv in 16 bits too"""
    def _acc(s, a, ctype, kind, norm=False, *k, **kw):
        if kind == 'VEC2' and ctype == 5126 and np.abs(a).max() <= 1: a, ctype, norm = np.round(a * 32767).astype('<i2'), 5122, True
        return super()._acc(a, ctype, kind, norm, *k, **kw)
MATS = os.path.join(unity.WEB, 'data', 'materials.json')
def wide(J, mat, pieces):
    """uv of tiled things are stored divided by a whole number; the material's `repeat` multiplies them back"""
    n = int(np.ceil(max(np.abs(p.uv).max() for p in pieces if p.mat == mat) - 1e-6)); d = J[mat]
    if n > 1 and 'repeat' not in d:
        d['repeat'] = [n, n]
        if 'normalRepeat' in d: d['normalRepeat'] = [round(x * n, 4) for x in d['normalRepeat']]
    return max(n, 1)

ZONES = (('Dining', lambda c: c[0] < 0 and c[2] < -80), ('Cabinet', lambda c: c[0] < -40), ('East', lambda c: c[0] > 100), ('Window', lambda c: c[2] < -140), ('Sofa', lambda c: c[2] > 120))
SPLIT = {'RM_Wood': ('Dining', 'Cabinet', 'East')}

def build():
    t0 = time.time(); scene = unity.Scene(); pieces, many = gather(scene); pieces = [p for p in pieces if p.name not in ('Look_Floor', 'Look_Rug', 'Look_TableclothTop')] + ground() + [table_top(scene)]
    shapes = {'CrystalGlass': None, 'CrystalFar': None, 'Piala': None, 'Plate': None}
    for k in shapes: m = many[k + '_mesh']; i, t = lathe(m.pos, m.nrm, m.uv, np.concatenate(m.parts), *LATHE[k]); shapes[k] = (m.pos[i], m.nrm[i], m.uv[i], t)
    # the grid of solid things (also the trunk; not the glasses)
    solids = [(p.pos, p.tri) for p in pieces if p.mat not in ('RM_ShelfGlass', 'GB_Crystal') and p.name not in ('Look_RugFringe', 'Look_WallCarpetFringe', 'Room_CurtainRail', 'Look_WallCarpetRows')]
    for k in ('Piala', 'Plate'): solids += [(shapes[k][0] @ A[:3, :3].T + A[:3, 3], shapes[k][3]) for A in many[k]]
    sh = Shade(solids); a = np.linspace(0, 2 * np.pi, 24); y = np.arange(0, 150, .5); sh.mark(np.stack([np.outer(np.ones(300), np.cos(a)) * 1.8, np.outer(y, np.ones(24)), np.outer(np.ones(300), np.sin(a)) * 1.8], -1).reshape(-1, 3)); print('grid', sh.g.sum(), '%.1fs' % (time.time() - t0))
    for p in pieces:
        if FINE.get(p.name): (p.pos, p.nrm, p.uv), p.tri = subdivide([p.pos, p.nrm, p.uv], p.tri, FINE[p.name]); p.ao = np.ones(len(p.pos))
        if p.mat in ('RM_NightWindow', 'RM_LampShade', 'RM_FloorLampShade', 'GB_TvScreen', 'RM_ShelfGlass'): continue
        p.ao = sh.look(inward(p), p.nrm)
        flat = p.name in ('Floor', 'KitchenFloor', 'Rug', 'TableTop') or FINE.get(p.name)
        if flat: p.ao = calm(sh, p)
        if p.name in ('Floor', 'Rug'): r = np.hypot(p.pos[:, 0], p.pos[:, 2]); p.ao *= 1 - .3 * np.exp(-(r / 24) ** 2)      # under the fir
        if flat:
            if p.mat in ('RM_Wood', 'RM_WhitePaint', 'RM_Wallpaper'): p.tri = p.tri[p.ao[p.tri].max(1) > .05]     # shut in on all sides: nobody ever sees it
            keep, tri = simplify(p.pos, p.nrm, p.uv, p.tri, error=.075, extra=p.ao[:, None] * {'RM_Wood': .7, 'RM_Wallpaper': 1.1, 'RM_Tablecloth': 1.}.get(p.mat, 1.6)); p.take(keep, tri)
    for p in pieces: p.clean()
    print('shade %.1fs' % (time.time() - t0))
    g = Small(); groups = {}; J = json.load(open(MATS))
    for p in pieces:
        c = (p.pos.min(0) + p.pos.max(0)) / 2; zone = next((z for z, f in ZONES if z in SPLIT.get(p.mat, ()) and f(c)), '')
        groups.setdefault((p.mat, zone), []).append(p)
    plain = lambda m: m.startswith('VC_') or m in ('RM_Curtain', 'RM_WhitePaint', 'RM_Brass', 'RM_FloorLampShade', 'RM_LampShade', 'GB_TvScreen')
    count, points = {}, {}
    for (mat, zone), ps in sorted(groups.items()):
        n = np.cumsum([0] + [len(p.pos) for p in ps]); part = dict(material=mat, pos=np.vstack([p.pos for p in ps]), nrm=np.vstack([p.nrm for p in ps]), idx=np.vstack([p.tri + k for p, k in zip(ps, n)]))
        if not plain(mat) and mat != 'RM_ShelfGlass': part['uv'] = np.vstack([p.uv for p in ps]) / wide(J, mat, pieces)
        if mat not in ('RM_NightWindow', 'RM_ShelfGlass'): part['col'] = np.vstack([warm(p.ao) * (p.tint if p.tint is not None else 1.) for p in ps])
        name = mat.split('_', 1)[1] + zone; g.node(name, mesh=g.mesh(name, [part])); count[name] = len(part['idx']); points[name] = len(part['pos'])
        for p in ps: count[name + ':' + p.name] = count.get(name + ':' + p.name, 0) + len(p.tri)
    for k, mat in (('CrystalGlass', 'GB_Crystal'), ('CrystalFar', 'GB_Crystal'), ('Piala', 'RM_Pakhta'), ('Plate', 'RM_Pakhta')):
        pos, nrm, uv, t = shapes[k]; y = pos[:, 1] / pos[:, 1].max(); col = warm(np.clip(.72 + .28 * y, 0, 1)) if mat == 'RM_Pakhta' else None
        g.node(k, mesh=g.mesh(k, [dict(material=mat, pos=pos, nrm=nrm, uv=uv if mat == 'RM_Pakhta' else None, col=col, idx=t)]), instances=many[k]); count[k] = len(t) * len(many[k])
    pos, nrm, col, t = tuft(many['Tinsel_mesh']); g.node('Tinsel', mesh=g.mesh('Tinsel', [dict(material='RM_TinselFoil', pos=pos, nrm=nrm, col=col, idx=t)]), instances=many['Tinsel']); count['Tinsel'] = len(t) * len(many['Tinsel'])
    out = os.path.join(unity.WEB, 'data', 'room.glb'); g.save(out); json.dump(J, open(MATS, 'w'), indent=0)
    top = {k: v for k, v in count.items() if ':' not in k}; print(len(top), 'draw calls,', sum(top.values()), 'triangles'); print(', '.join(f'{k} {v}' for k, v in sorted(count.items(), key=lambda x: -x[1])[:46])); print('points:', sum(points.values()), sorted(points.items(), key=lambda x: -x[1])[:16]); print('%.1fs' % (time.time() - t0)); return scene

if __name__ == '__main__':
    room_tex.build()
    s = build(); room_colliders.places(room_colliders.write(s))
