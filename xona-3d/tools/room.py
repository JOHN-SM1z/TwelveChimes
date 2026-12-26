"""The room of the game as light web data:  python3 tools/room.py
Writes web/data/room.glb, materials.json (room_tex.py), colliders.json (room_colliders.py), places.json and the room's textures in web/tex.

Steps: every visible shape of the scene (without the tree, people, titles) -> fewer triangles (simplify.py) -> big flat pieces are cut finer ->
soft shade is worked out for every point (rays through a 1-unit grid of the room) -> flat pieces are made light again, keeping the shade ->
everything is painted into the points and merged by material."""
import json, os, time
import numpy as np
import unity, room_tex, room_colliders, room_shapes as rs
from glb import Glb
from simplify import simplify, subdivide, lathe
np.seterr(all='ignore')
lin = room_tex.lin

SKIP = ('Tree', 'Bauble_00', 'Kosmonavt', 'Kosmonavt_1979', 'Yaltiroq', 'Memory_', 'TitleScene', 'StoryScenes', 'Menu', 'HUD', 'Grandma', 'Mosh', 'Laylo', 'Mom', 'Guest', 'Dance', 'Main Camera', 'MirrorView')
SKIP_PATH = ('Room/Television/Clock',)                    # only shown at midnight

# triangles to keep: a number, or ('error', units the surface may move)
KEEP = {'Look_Tablecloth': 1650, 'Look_ArmchairCloth': 2000, 'Look_ArmchairLace': 200, 'Look_Bread': 800,
        'Look_WallCarpetCloth': 420, 'Look_WallCarpetRows': 640, 'Look_CabinetBrass': 640,
        'Room_CeilingLamp': 700, 'Teapot': 860, 'Look_Bottle': 300, 'Look_BottleFoil': 200, 'Look_Gift_Large_Ribbon': 500, 'Look_Gift_Medium_Ribbon': 500, 'Look_Gift_Small_Ribbon': 500,
        'SwitchBox': 420, 'SwitchButton': 180, 'SwitchCord': 300, 'Look_TvKnobs': 120}
LATHE = {'CrystalGlass': (16, .06), 'CrystalFar': (12, .06), 'LampShade': (18, .1)}
GROWN = ('Room_FloorLamp', 'Room_FloorLampShade', 'Room_Curtains', 'Room_CurtainRail', 'Room_Trim', 'Look_ArmchairFeet', 'Look_Beet', 'Look_Olivier', 'Look_Tangerines', 'Look_Stalks', 'Look_Grapes', 'Bowl')      # room_shapes.py draws these anew
TWICE = {'Look_Tablecloth': lambda c, p: c - p.mean(0), 'Look_ArmchairLace': lambda c, p: c - (0, 45, 168)}   # cloth stored with a front and a back: one is enough (doubleSide); the side toward the room stays
FINE = {'Look_WallFaces': 9, 'Room_Walls': 9, 'Room_Ceiling': 13, 'Look_CabinetWood': 8, 'Look_TvStand': 10, 'Look_ShelfEdges': None}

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

def meet(pos, tri):
    """The game's cushions are two halves that miss each other lengthwise by .03 to .7: a slit one can look through. Their open edges are put on each other."""
    q, k = np.unique(np.round(pos, 4), axis=0, return_inverse=True); k = k.reshape(-1); e, c = np.unique(np.sort(np.vstack([k[tri[:, [i, (i + 1) % 3]]] for i in range(3)]), axis=1), axis=0, return_counts=True); rim = np.unique(e[c == 1]); to = q.copy()
    for i in rim: d = np.abs(q[rim] - q[i]); to[i] = q[rim[(d[:, 0] + d[:, 1] < .003) & (d[:, 2] < .8)].min()]
    return to[k]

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
        if m.name in ('CrystalGlass', 'Piala', 'Plate'): k = 'CrystalFar' if m.name == 'CrystalGlass' and 'RoomLook' in n.path and n.matrix[1, 3] > 60 else m.name; many.setdefault('Drinks', []).extend([n.matrix] if m.name == 'CrystalGlass' and 'RoomLook' in n.path and k == m.name else []); many.setdefault(k, []).append(n.matrix); many[k + '_mesh'] = m; continue
        A, t = n.matrix[:3, :3], n.matrix[:3, 3]; B = np.linalg.inv(A).T
        if m.name in GROWN:
            if m.name == 'Look_Grapes': w = m.pos @ A.T + t; k = islands(w, np.concatenate(m.parts)); many['grapes'] = [((w[k == i].min(0) + w[k == i].max(0)) / 2, np.ptp(w[k == i], axis=0) / 2) for i in np.unique(k)]
            if m.name == 'Bowl': many.setdefault('bowls', []).append(n.matrix)
            continue
        if n.name == 'Teapot' and t[2] < -100: c, s = np.cos(.7), np.sin(.7); A = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]]) @ A; B = np.linalg.inv(A).T      # its spout stood in the bottle
        for part, mat in zip(m.parts, r[1]):
            pos, nrm, uv, tri = m.pos.astype(float), m.nrm.astype(float), m.uv.astype(float), part
            if m.name in SOFT: tri = soften(pos, nrm, uv, tri)
            if m.name not in LATHE and 'Fringe' not in m.name and m.name != 'Look_WallFaces': tri = rs.close(pos, nrm, tri)   # not the wallpaper: its pieces share places, not uv
            if m.name in ('Room_WindowFrame', 'Look_TvStand'):   # radiator, sill and the four little feet are drawn anew; two boards of the window lay in one plane
                w = pos @ A.T + t; k = islands(w, tri); lo, hi = (np.array([f(w[k == i], 0) for i in np.unique(k)])[np.unique(k, return_inverse=True)[1].reshape(-1)] for f in (np.min, np.max)); tri = tri[(lo[:, 1] >= 42.4 if m.name == 'Room_WindowFrame' else hi[:, 1] > 4)[tri[:, 0]]]
                if m.name == 'Room_WindowFrame': bar = (hi[:, 0] - lo[:, 0] < 6) & (w[:, 2] > -182); pos[bar] = (w[bar] - (0, 0, .06) - t) @ B
            if m.name == 'Teapot': k = islands(pos, tri); tri = tri[[pos[k == i, 0].min() < 3.6 and pos[k == i, 1].min() < 8.2 for i in k[tri[:, 0]]]]      # its lid and spout: room_shapes.py
            if m.name == 'Look_ArmchairCloth': pos = meet(pos, tri)
            used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
            if m.name in ('Look_RugFringe', 'Look_WallCarpetFringe'): continue   # web/js/surfaces.js grows them, with knots
            else:
                if m.name in TWICE: tri = front(m.name, pos, tri); used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
                if m.name == 'Look_BookGold':   # rings round the spines: only the half that looks out of the shelf
                    w = pos @ A.T; r3 = islands(pos, tri); mid = np.zeros(len(pos)); [mid.__setitem__(r3 == i, w[r3 == i, 0].mean()) for i in np.unique(r3)]; tri = tri[w[tri, 0].mean(1) - mid[tri[:, 0]] > -.3]; used, back = np.unique(tri, return_inverse=True); pos, nrm, uv, tri = pos[used], nrm[used], uv[used], back.reshape(-1, 3)
                done = None
                if LATHE.get(m.name): pos, nrm, uv, tri = lathe(pos, nrm, uv, tri, *LATHE[m.name])
                elif KEEP.get(m.name): done = simplify(pos, nrm, uv, tri, target=KEEP[m.name] * len(part) // sum(len(x) for x in m.parts))
                if done is not None: k, tri = done; pos, nrm, uv = pos[k], nrm[k], uv[k]
            mat2, tint = P.get(mat, (mat, None))
            if mat2 in ('RM_Wood', 'RM_Upholstery') or mat2.startswith('RM_Paper'): pos, nrm, uv, tri, _ = rs.unfold(pos, nrm, uv, tri, *((3.6, 3) if mat2 == 'RM_Upholstery' else ()))
            if m.name == 'Look_WallFaces': i = len(pos); pos = np.vstack([pos, (np.array([(156., 0, -180), (156, 164, -180), (156, 164, -190), (156, 0, -190)]) - t) @ B]); nrm = np.vstack([nrm, [(1., 0, 0)] * 4 @ A]); uv = np.vstack([uv, [(.8333, 0), (.8333, 2.7333), (1, 2.7333), (1, 0)]]); tri = np.vstack([tri, [[i, i+2, i+1], [i, i+3, i+2]]])      # the game left a hole beside the kitchen's back wall
            if m.name == 'Look_BookGold': mat2, tint = 'VC_Ribbon', lin(np.array((1., .72, .26)))   # gilding: pure metal would stay black in the shade of the shelf
            pieces.append(Piece(m.name, mat2, tint, pos @ A.T + t, nrm @ B.T, uv, tri))
            if m.name == 'SwitchCord': w = pieces[-1].pos; w[:, 1] -= np.clip((5.5 - np.hypot(w[:, 0], w[:, 2])) * .6, 0, .4)      # it goes under the cotton wool at the foot of the fir, one does not see it end there
            if m.name == 'Teapot':
                for name, mat3, tint3, g in (('TeapotLid', mat2, None, rs.teapot()), ('SpoutDark', 'VC_Matte', np.array((.012, .008, .005)), rs.spout_dark())): pieces.append(Piece(name, mat3, tint3, g[0] @ A.T + t, g[1] @ B.T, g[2], g[3]))
    return pieces, many

def grown(many):
    """what room_shapes.py draws, painted"""
    M = unity.materials(); P = painted(M); red, paint, brass = P['RM_Curtain'][1], P['RM_WhitePaint'][1], P['RM_Brass'][1]; red = lin(np.array(M['RM_Curtain']['c']['_BaseColor'][:3])); out = []
    def add(name, mat, g, tint=None): c = g[4]; out.append(Piece(name, mat, c if tint is None else tint if c is None else c * tint, g[0], g[1], g[2], g[3]))
    add('Radiator', 'RM_WhitePaint', rs.radiator(), paint); add('Sill', 'RM_WhitePaint', rs.sill(), paint); a, b = rs.mouldings(); add('Skirting', 'RM_WhitePaint', a, paint); add('Cornice', 'RM_WhitePaint', b, paint)
    add('Curtains', 'RM_Curtain', rs.curtains(), red); add('CurtainRail', 'RM_Brass', rs.rail(), brass); add('LampBrass', 'RM_Brass', rs.lamp_brass(), brass); add('LampShade', 'RM_FloorLampShade', rs.lamp_shade())
    add('Plinth', 'VC_Satin', rs.plinth(), np.array((.012, .007, .005))); add('Skirt', 'RM_Upholstery', rs.skirt(.0385))
    # the table
    cups = many['Piala']; laid = [A for A in cups if A[1, 3] < 60]; at = lambda g, A: (g[0] @ A[:3, :3].T + A[:3, 3], g[1] @ np.linalg.inv(A[:3, :3]), g[2], g[3], g[4])
    add('Tea', 'VC_Gloss', rs.join(*[at(rs.tea_cup(), A) for A in laid])); add('Cups', 'RM_Pakhta', rs.join(*[at(rs.lining(), A) for A in cups if A[1, 3] > 60])); add('Drink', 'VC_Gloss', rs.join(*[at(rs.drink(), A) for A in many['Drinks']])); add('Bowls', 'RM_Pakhta', rs.join(*[at(rs.bowl(), A) for A in many['bowls']]))
    fruit = ((-90.98, 46.88, -136, .3), (-75.5, 46.87, -116, 0), (-73.6, 46.87, -112.4, .25), (-73.5, 49.97, -114.6, .2), (-71.4, 46.87, -115.4, -.3), (-65, 46.84, -112, .35), (-46, 46.87, -134, .1))      # x, y, z, leaning
    lean = lambda i, q: rs.move((np.eye(3), np.eye(3), 0, 0, 0), turn=2.1 * i)[0].T @ np.array([[1, 0, 0], [0, np.cos(q), -np.sin(q)], [0, np.sin(q), np.cos(q)]]) * (.97 + .03 * (i % 3)); loose = many['loose'] = []      # small things that lie about in numbers: one shape, many places, a colour for each: name, material, shape, places, colours, how much the shade counts
    loose.append(('Tangerine', 'VC_Satin', rs.tangerine((.9, .19, .005)), [np.block([[lean(i, q), np.array([[x], [y - .06], [z]])], [np.zeros((1, 3)), np.ones((1, 1))]]) for i, (x, y, z, q) in enumerate(fruit)], np.array([(.94 - .1 * (i % 2), .66 + .32 * (i * .37 % 1), 1) for i in range(7)])))
    berries, stem = rs.grapes(many['grapes']); loose.append(('Grape', 'VC_Gloss', rs.grape((.030, .004, .022)), berries, np.ones((len(berries), 3)))); add('GrapeStem', 'VC_Matte', stem); cubes, paints = [], []
    white, orange, green, pink, beet = (.74, .60, .30), (.74, .20, .015), (.24, .30, .04), (.62, .20, .15), (.115, .003, .014)
    for A, kinds, cream, seed, peas in zip(sorted(many['bowls'], key=lambda A: A[0, 3]), (((white, 5), (orange, 2), (green, 2), (pink, 2), ((.84, .82, .74), 2)), ((beet, 6), (white, 2), (orange, 1.6), (green, 1.4))), ((.78, .66, .42), (.16, .008, .025)), (3, 7), (16, 6)):
        heap, dice, balls = rs.salad(A[:3, 3], kinds, cream, seed, peas=peas); pea = rs.turned(rs.ball(1, 6, 4)[1:], 7); cubes += [B for B, _ in dice]; paints += [c for _, c in dice]; add('Salad', 'VC_Satin', rs.join(heap, *[rs.paint(at(pea, B), c) for B, c in balls]))
    loose.append(('SaladCubes', 'VC_Satin', rs.paint(rs.die(), 1.), cubes, np.array(paints))); return out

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
    lay('Floor', 'RM_Parquet', *grid(cut(-150, -87, -56.2, -55.1, -54.4, 84.4, 85.1, 86.2, 150), cut(-180, -69.4, -68.4, -65.1, -64.4, -30, 114.4, 115.1, 118.4, 119.4, 180), 0, (-54.4, 84.4, -64.4, 114.4)), fl); lay('KitchenFloor', 'RM_Parquet', *grid(cut(150, 270), cut(-190, -30), 0), fl)
    lay('Rug', 'RM_Rug', *grid(cut(-54.75, 84.75), cut(-64.75, 114.75), .035), lambda p: np.c_[(p[:, 0] + 55) / 140, (115 - p[:, 2]) / 180]); return out

def by_rug(p):
    """the soft shadow of the rug's edge (rolled, .17 high) on the parquet round it, and a faint one under the fringe"""
    ends = np.maximum(p[:, 2] - 115, -65 - p[:, 2]); sides = np.maximum(p[:, 0] - 85, -55 - p[:, 0]); d = np.maximum(np.maximum(sides, ends), 0)
    return (1 - .5 * np.exp(-d / .55)) * (1 - .22 * (sides <= 0) * (ends > -1) * np.clip((3.9 - ends) / .8, 0, 1))

def table_top(scene):
    """The top of the tablecloth as a grid inside its own outline (the game: a fan of long splinters, which cannot carry shade)"""
    n = scene.find('Room/RoomLook/TableclothTop'); m = unity.node_mesh(n); p = m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3]; lo, hi = p.min(0), p.max(0); c, h = (lo + hi) / 2, (hi - lo) / 2
    rim = scene.find('Room/RoomLook/Tablecloth'); q = unity.node_mesh(rim).pos @ rim.matrix[:3, :3].T + rim.matrix[:3, 3]; q = q[q[:, 1] > q[:, 1].max() - .02]   # exactly where the hanging part begins, so that no slit is left at the corners
    lo, hi = q.min(0), q.max(0); c, h = (lo + hi) / 2, (hi - lo) / 2; a = np.arctan2(q[:, 2] - c[2], q[:, 0] - c[0]); o = np.argsort(a); a, r = a[o], np.hypot(q[:, 0] - c[0], q[:, 2] - c[2])[o]; lines = lambda l, n: np.concatenate([[-l, .4 - l, 1 - l, 1.8 - l, 2.7 - l], np.linspace(3.8 - l, l - 3.8, n), [l - 2.7, l - 1.8, l - 1, l - .4, l]]); xs, zs = lines(h[0], 27), lines(h[2], 15); nx = len(xs); X, Z = np.meshgrid(xs, zs); X, Z = X.ravel(), Z.ravel()
    d = np.maximum(np.hypot(X, Z), 1e-9); ang = np.arctan2(Z, X); edge = d / np.maximum(np.maximum(np.abs(X) / h[0], np.abs(Z) / h[2]), 1e-9); full = np.interp(ang, a, r, period=2 * np.pi); k = np.minimum((full + .14) / edge, 1.01); pos = np.c_[c[0] + X * k, np.full(len(X), hi[1]), c[2] + Z * k]; t = []
    for j in range(len(zs) - 1):
        for i in range(nx - 1): b = j * nx + i; t += [[b, b+nx, b+1], [b+1, b+nx, b+nx+1]] if (i < nx // 2) == (j < len(zs) // 2) else [[b, b+nx, b+nx+1], [b, b+nx+1, b+1]]
    return Piece('TableTop', 'RM_Tablecloth', None, pos, np.tile((0., 1, 0), (len(pos), 1)), np.c_[(pos[:, 0] - c[0]) / 60, .95 + (pos[:, 2] - c[2]) / 1000], np.array(t))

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
    t0 = time.time(); scene = unity.Scene(); pieces, many = gather(scene); pieces = [p for p in pieces if p.name not in ('Look_Floor', 'Look_Rug', 'Look_TableclothTop')] + ground() + [table_top(scene)] + grown(many)
    shapes = {'CrystalGlass': None, 'CrystalFar': None, 'Piala': None, 'Plate': None}
    for k in shapes: m = many[k + '_mesh']; shapes[k] = lathe(m.pos, m.nrm, m.uv, np.concatenate(m.parts), *LATHE[k]) if k in LATHE else (rs.piala if k == 'Piala' else rs.plate)()[:4]
    # the grid of solid things (also the trunk; not the glasses)
    solids = [(p.pos, p.tri) for p in pieces if p.mat not in ('RM_ShelfGlass', 'GB_Crystal') and p.name not in ('Look_RugFringe', 'Look_WallCarpetFringe', 'CurtainRail', 'Look_WallCarpetRows', 'Tea', 'Drink')]
    for _, _, m, places, _ in many['loose'][:2]: solids += [(m[0] @ A[:3, :3].T + A[:3, 3], m[3]) for A in places]
    for k in ('Piala', 'Plate'): solids += [(shapes[k][0] @ A[:3, :3].T + A[:3, 3], shapes[k][3]) for A in many[k]]
    sh = Shade(solids); a = np.linspace(0, 2 * np.pi, 24); y = np.arange(0, 150, .5); sh.mark(np.stack([np.outer(np.ones(300), np.cos(a)) * 1.8, np.outer(y, np.ones(24)), np.outer(np.ones(300), np.sin(a)) * 1.8], -1).reshape(-1, 3)); print('grid', sh.g.sum(), '%.1fs' % (time.time() - t0))
    for p in pieces:
        if FINE.get(p.name): (p.pos, p.nrm, p.uv), p.tri = subdivide([p.pos, p.nrm, p.uv], p.tri, FINE[p.name]); p.ao = np.ones(len(p.pos))
        if p.mat in ('RM_NightWindow', 'RM_LampShade', 'RM_FloorLampShade', 'GB_TvScreen', 'RM_ShelfGlass'): continue
        p.ao = sh.look(inward(p), p.nrm)
        flat = p.name in ('Floor', 'KitchenFloor', 'Rug', 'TableTop') or FINE.get(p.name)
        if flat or p.name in ('Skirting', 'Cornice', 'Sill', 'Curtains'): p.ao = calm(sh, p)
        if p.name in ('Floor', 'Rug'): r = np.hypot(p.pos[:, 0], p.pos[:, 2]); p.ao *= 1 - .3 * np.exp(-(r / 24) ** 2)      # under the fir
        if p.name == 'Floor': p.ao *= by_rug(p.pos)
        if flat:
            if p.mat == 'RM_Wallpaper': p.tri = p.tri[p.ao[p.tri].max(1) > .05]     # shut in on all sides: nobody ever sees it
            if p.mat == 'RM_Wood': f = rs.faces(p.pos, p.tri); f = f[:, 1] / np.maximum(np.linalg.norm(f, axis=1), 1e-9); p.tri = p.tri[(p.ao[p.tri].max(1) > .05) | (f < -.5) | (p.pos[p.tri, 1].min(1) < 8)]     # but he is small: what looks down, and what is near the floor, he does see
            keep, tri = simplify(p.pos, p.nrm, p.uv, p.tri, error=.075, extra=p.ao[:, None] * {'RM_Wood': .7, 'RM_Wallpaper': .8, 'RM_Tablecloth': 1.}.get(p.mat, 1.6)); p.take(keep, tri)
    for p in pieces: p.clean()
    print('shade %.1fs' % (time.time() - t0))
    g = Small(); groups = {}; J = json.load(open(MATS))
    for p in pieces:
        c = (p.pos.min(0) + p.pos.max(0)) / 2; zone = next((z for z, f in ZONES if z in SPLIT.get(p.mat, ()) and f(c)), '')
        groups.setdefault((p.mat, zone), []).append(p)
    J['GB_TvScreen']['roughness'] = .12      # a sheet of glass: the lights of the room stand in it
    plain = lambda m: m.startswith('VC_') or m in ('RM_Curtain', 'RM_WhitePaint', 'RM_Brass', 'RM_LampShade', 'GB_TvScreen')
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
    for k, mat, (pos, nrm, uv, t, col), places, tint in many['loose']:   # one shade for the whole thing, darker below
        shade = np.array([sh.look(pos[::3] @ A[:3, :3].T + A[:3, 3], nrm[::3] @ A[:3, :3].T).mean() for A in places]); y = pos[:, 1]; low = warm(np.clip(.8 + .2 * (y - y.min()) / np.ptp(y), 0, 1)) if k != 'SaladCubes' else 1.
        g.node(k, mesh=g.mesh(k, [dict(material=mat, pos=pos, nrm=nrm, col=col * low, idx=t)]), instances=places, tints=tint * warm(np.clip(shade * 1.25, 0, 1))); count[k] = len(t) * len(places)
    pos, nrm, col, t = tuft(many['Tinsel_mesh']); g.node('Tinsel', mesh=g.mesh('Tinsel', [dict(material='RM_TinselFoil', pos=pos, nrm=nrm, col=col, idx=t)]), instances=many['Tinsel']); count['Tinsel'] = len(t) * len(many['Tinsel'])
    out = os.path.join(unity.WEB, 'data', 'room.glb'); g.save(out); json.dump(J, open(MATS, 'w'), indent=0)
    top = {k: v for k, v in count.items() if ':' not in k}; print(len(top), 'draw calls,', sum(top.values()), 'triangles'); print(', '.join(f'{k} {v}' for k, v in sorted(count.items(), key=lambda x: -x[1])[:46])); print('points:', sum(points.values()), sorted(points.items(), key=lambda x: -x[1])[:16]); print('%.1fs' % (time.time() - t0)); return scene

if __name__ == '__main__':
    room_tex.build()
    s = build(); room_colliders.places(room_colliders.write(s))
