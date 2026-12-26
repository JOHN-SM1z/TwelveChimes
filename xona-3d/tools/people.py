#!/usr/bin/env python3
"""Grows Mosh the cat for the page, like the game does it (World/FigureLab, CatLook, CatLook.Face).

  python3 tools/people.py   ->  web/data/people.glb, web/data/materials.people.json, web/tex/people_*.webp
Everything is computed in Unity's coordinates, as in the game's code, and mirrored (z -> -z) when it is written.
What never moves (a sleeping cat's body) is put into its pose here; only what moves in web/js/people.js keeps bones.
Shapes have fewer points than in the game, and what nothing can ever show (skin under the scarf, hair under the skin) is left out."""
import json, math, os, sys
import numpy as np
np.seterr(all='ignore') # numpy on this Mac reports overflows in matmul that are not there
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import unity
from glb import Glb
PI = math.pi
V = lambda *a: np.array(a, float)
def lerp(a, b, t): return a + (b - a) * t
def inv(a, b, x): return np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
def step(a, b, x): t = inv(a, b, x); return t * t * (3 - 2 * t)
def unit(v): v = np.asarray(v, float); return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def gauss(x): return np.exp(-x)
def rx(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
def ry(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
def rz(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
def euler(x, y, z): return ry(y) @ rx(x) @ rz(z)
def look(fwd, up=(0, 1, 0)): f = unit(fwd); r = unit(np.cross(up, f)); return np.stack([r, np.cross(f, r), f], 1)
def from_to(a, b):
    a, b = unit(a), unit(b); c = float(a @ b); v = np.cross(a, b)
    if c < -0.9999: return euler(180, 0, 0)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + k + k @ k / (1 + c)
def pointing(way): return from_to(V(0, -1, 0), way)
def slerp(a, b, t):
    r = a.T @ b; ang = math.acos(np.clip((np.trace(r) - 1) / 2, -1, 1))
    if ang < 1e-5: return a
    ax = V(r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]) / (2 * math.sin(ang)); x, y, z = ax; ang *= t; c, s = math.cos(ang), math.sin(ang); k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return a @ (np.eye(3) + s * k + (1 - c) * k @ k)
def reach(a, b, first, second, bend):
    way = b - a; d = np.clip(np.linalg.norm(way), abs(first - second) + .01, (first + second) * .999); way = unit(way); al = (first**2 + d*d - second**2) / (2 * d); o = math.sqrt(max(0, first**2 - al*al))
    side = unit(bend - way * (bend @ way)); j = way * al + side * o; return unit(j), unit(way * d - j)
def srgb(c): c = np.asarray(c, float); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)

class Shape:
    """Parts of one figure: every add() keeps points, normals, uv, colour, triangles, bones; one list per material."""
    def __init__(self): self.parts = {}; self.place = np.eye(3), np.zeros(3)
    def at(self, p=(0, 0, 0), r=None): self.place = (np.eye(3) if r is None else r), np.asarray(p, float); return self
    def add(self, mat, pos, nrm, uv, tri, hang, col=None, keep=None, morphs=None):
        r, t = self.place; bind = lambda p: p @ r.T + t; turn = lambda n: unit(n @ r.T)
        pos, nrm = bind(np.asarray(pos, float)), turn(np.asarray(nrm, float)); tri = np.asarray(tri, int).reshape(-1, 3)
        # Triangles without a surface go; the others face where their normals say.
        c = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]); ok = np.linalg.norm(c, axis=1) > 1e-7
        if keep is not None: ok &= keep[tri].any(1)
        tri, c = tri[ok], c[ok]; back = (c * nrm[tri].sum(1)).sum(1) < 0; tri[back] = tri[back][:, ::-1]
        used = np.unique(tri); at = np.full(len(pos), -1); at[used] = np.arange(len(used)); tri = at[tri]
        j, w = hang(pos) if callable(hang) else (np.tile([hang, 0, 0, 0], (len(pos), 1)), np.tile([1., 0, 0, 0], (len(pos), 1)))
        d = dict(pos=pos[used], nrm=nrm[used], uv=(np.zeros((len(pos), 2)) if uv is None else np.asarray(uv, float))[used], tri=tri, j=j[used], w=w[used], col=np.tile(srgb(col if col is not None else (1, 1, 1)), (len(used), 1)))
        if morphs: d['morphs'] = [(bind(p)[used] - pos[used], turn(n)[used] - nrm[used]) for p, n in morphs]
        self.parts.setdefault(mat, []).append(d); return d
    def split(self, mat, bone, name):
        """Takes the parts that hang on this one bone alone out into a list of their own."""
        on = [p for p in self.parts[mat] if (p['j'][:, 0] == bone).all() and (p['w'][:, 0] > .999).all()]; self.parts[mat] = [p for p in self.parts[mat] if not any(p is q for q in on)]; self.parts[name] = on
    def joined(self, mat):
        ps = self.parts[mat]; out = {k: np.concatenate([p[k] for p in ps]) for k in ('pos', 'nrm', 'uv', 'j', 'w', 'col')}; n = np.cumsum([0] + [len(p['pos']) for p in ps]); out['tri'] = np.concatenate([p['tri'] + a for p, a in zip(ps, n)])
        if any('morphs' in p for p in ps):
            m = max(len(p.get('morphs', ())) for p in ps); z = lambda p: (np.zeros_like(p['pos']),) * 2; out['morphs'] = [tuple(np.concatenate([(p['morphs'][i] if 'morphs' in p else z(p))[k] for p in ps]) for k in (0, 1)) for i in range(m)]
        return out
    def count(self): return {m: sum(len(p['tri']) for p in ps) for m, ps in self.parts.items()}

def grid(nu, nv): a = np.arange(nv * nu).reshape(nv, nu); q = a[:-1, :-1].ravel(); return np.concatenate([np.stack([q, q + nu, q + 1], 1), np.stack([q + 1, q + nu, q + nu + 1], 1)])
def sheet(us, vs, at, clamp=.03, e=.002, flip=False):
    """MeshLab.Sheet over the given u and v values: points, normals, (u, v), triangles"""
    us = np.linspace(0, 1, us + 1) if np.isscalar(us) else np.asarray(us, float); vs = np.linspace(0, 1, vs + 1) if np.isscalar(vs) else np.asarray(vs, float)
    v, u = np.meshgrid(vs, us, indexing='ij'); u, v = u.ravel(), v.ravel(); iu, iv = np.clip(u, clamp, 1 - clamp), np.clip(v, clamp, 1 - clamp)
    n = unit(np.cross(at(iu, iv + e) - at(iu, iv - e), at(iu + e, iv) - at(iu - e, iv))); return at(u, v), -n if flip else n, np.stack([u, v], 1), grid(len(us), len(vs))
def ball(c, r, sides, lo=0., hi=1., rings=None):
    c, r = np.asarray(c, float), np.asarray(r, float) * np.ones(3); rings = rings or max(3, sides // 2)
    v, u = np.meshgrid(np.linspace(lo, hi, rings + 1), np.linspace(0, 1, sides + 1), indexing='ij'); b = v.ravel() * PI - PI / 2; a = u.ravel() * 2 * PI
    d = np.stack([np.cos(b) * np.cos(a), np.sin(b), np.cos(b) * np.sin(a)], 1); return c + d * r, unit(d / r), np.stack([u.ravel(), v.ravel()], 1), grid(sides + 1, rings + 1)
def tube(path, radii, sides, caps=True, flat=1.):
    path = np.asarray(path, float); radii = np.asarray(radii, float) * np.ones(len(path)); P, N, U = [], [], []; run = 0; side = None
    for i, p in enumerate(path):
        al = unit(path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)])
        if side is None: side = unit(np.cross(al, V(1, 0, 0) if abs(al[1]) > .9 else V(0, 1, 0)))
        else: side = unit(side - al * (side @ al)); run += np.linalg.norm(p - path[i - 1])
        o = np.cross(al, side); a = np.linspace(0, 2 * PI, sides + 1); n = side * np.cos(a)[:, None] + o * np.sin(a)[:, None] * flat; P.append(p + n * radii[i]); N.append(unit(n)); U.append(np.stack([a / 2 / PI, a * 0 + run], 1))
    tri = [grid(sides + 1, len(path))]; k = len(path) * (sides + 1)
    if caps: # soft ends: one point a little further out
        for i, s in ((0, -1), (len(path) - 1, 1)):
            if radii[i] < 1e-4: continue
            d = unit(path[i] - path[i - s]); P.append((path[i] + d * radii[i] * .55)[None]); N.append(d[None]); U.append(np.zeros((1, 2))); r = i * (sides + 1) + np.arange(sides); tri.append(np.stack([r, r + 1, np.full(sides, k)], 1)); k += 1
    return np.concatenate(P), np.concatenate(N), np.concatenate(U), np.concatenate(tri)
def curve(path, radii, sides, steps=4, caps=True):
    path = [np.asarray(p, float) for p in path]; n = len(path) - 1; pts, th = [], []
    for i in range(n * steps + 1):
        k = min(i // steps, n - 1); f = i / steps - k; b, c = path[k], path[k + 1]; a = path[k - 1] if k else 2 * b - c; d = path[k + 2] if k + 2 <= n else 2 * c - b
        pts.append(b + .5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a)))); th.append(lerp(radii[k], radii[k + 1], step(0, 1, f)))
    return tube(pts, th, sides, caps)
def loft(rings, sides, vs, cloth=20., folds=0., count=9, flip=False, us=None):
    """FigureLab.Loft: a body through cross-sections (height, wide, deep, forward). vs: rows, or the v values wanted."""
    R = np.array([tuple(r) + (0.,) * (4 - len(r)) for r in rings], float); m = len(R); low, high = R[0, 0], R[-1, 0]
    def at(u, v):
        f = v * (m - 1); i = np.clip(np.floor(f).astype(int), 0, m - 2); f = f - i; a, b, c, d = R[np.maximum(0, i - 1)], R[i], R[i + 1], R[np.minimum(m - 1, i + 2)]
        cr = lambda k: b[:, k] + .5 * f * (c[:, k] - a[:, k] + f * (2 * a[:, k] - 5 * b[:, k] + 4 * c[:, k] - d[:, k] + f * (3 * (b[:, k] - c[:, k]) + d[:, k] - a[:, k])))
        an = u * 2 * PI - PI / 2; y = lerp(b[:, 0], c[:, 0], f); fold = 1 + folds * inv(high, low, y) ** 2.2 * np.sin(an * count + np.sin(an * 2) * 1.3) if folds else 1.
        return np.stack([np.cos(an) * np.maximum(0, cr(1)) * fold, y, np.sin(an) * np.maximum(0, cr(2)) * fold + cr(3)], 1)
    vs = np.linspace(0, 1, vs + 1) if np.isscalar(vs) else np.asarray(vs, float); p, n, uv, tri = sheet(sides if us is None else us, vs, at, .01, .004, flip)
    rep = max(1., round(float((R[:, 1] + R[:, 2]).max()) * PI / cloth)); fine = np.linspace(0, 1, 200)
    al = np.concatenate([[0], np.cumsum(sum(np.linalg.norm(np.diff(at(np.full(200, q), fine), axis=0), axis=1) for q in (0., .25)) / 2)]) + low
    return p, n, np.stack([uv[:, 0] * rep, np.interp(uv[:, 1], fine, al) / cloth], 1), tri
def mix(pairs):
    """[(bone, weight array)] -> joints (n,4), weights (n,4), the four heaviest"""
    w = np.stack([x[1] for x in pairs], 1); b = np.array([x[0] for x in pairs]); o = np.argsort(-w, 1)[:, :4]; j = b[o]; w = np.take_along_axis(w, o, 1)
    if w.shape[1] < 4: j = np.hstack([j, np.zeros((len(j), 4 - j.shape[1]), int)]); w = np.hstack([w, np.zeros((len(w), 4 - w.shape[1]))])
    return np.where(w > 0, j, 0), w / np.maximum(w.sum(1, keepdims=True), 1e-9)

# ================= Mosh =================
C = dict(body=0, middle=1, head=2, earL=3, earR=4, tail=5, lidL=8, lidR=9, eyeL=10, eyeR=11) # tail: three bones, the last ones
R = 4.7; EYE_AT, EYE_RAD, LOOK_OUT, OUTER, INNER, LID_END = V(.4, .12, .72), V(.235, .235, .225), 13., 74., 55., 88.
WHITE, DARK = (.86, .84, .8), (.045, .025, .018)
WHITE_FUR, PINK = (.86, .83, .78), (.72, .36, .34)
CAT_BODY, CAT_HEAD, CAT_TURN = V(22, 45.5, -151), V(24, 44.5, -140), ry(-40)
def on_eye(x, side, up, far): a, b = np.radians(side), np.radians(up); w = np.stack([np.cos(b)*np.sin(a), np.sin(b), np.cos(b)*np.cos(a)], -1); return (V(x*EYE_AT[0], EYE_AT[1], EYE_AT[2]) + (w @ ry(x*LOOK_OUT).T)*EYE_RAD*np.asarray(far)[..., None])*R
def eye_wide(x, side): return np.where(x*side < 0, INNER, OUTER)
def eye_edge(x, side, up): t = np.clip(side/eye_wide(x, side), -1, 1); return x*t*11 + (50. if up else -41.)*np.maximum(0, np.cos(t*PI/2))**.62
def into_fur(x, side): return 1 - .35*step(0, 1, inv(0, 1, (np.abs(side) - eye_wide(x, side))/(LID_END - eye_wide(x, side))))
def lid_at(x, side, q): return (1.078 + .007*q*np.cos(np.clip(side/eye_wide(x, side), -1, 1)*PI/2))*into_fur(x, side)

def cat():
    s = Shape(); HIPZ, SHZ, floor = -7.6, 7.2, 40.; J = np.zeros((12, 3)); fur = 'PP_Fur'; pale = 'PP_FurPale'
    # The pose of a sleeping cat (CatLook.Move with asleep = 1), in the room's own coordinates.
    centre = CAT_BODY + V(0, .415, 0); back = euler(8, 14, 0); hip, chest = centre + back @ V(0, 0, HIPZ), centre + V(0, 0, SHZ); eye3 = np.eye(3); bones = dict(hips=(back, hip, V(0, 0, HIPZ)), middle=(eye3, centre + V(0, .5, 0), V(0, 0, 0)), chest=(eye3, chest, V(0, 0, SHZ)))
    J[1] = bones['middle'][1]; J[2] = CAT_HEAD
    def posed(p, n, pairs): W = sum(x[1] for x in pairs); return sum(((p - r0) @ r.T + t)*(x/W)[:, None] for (r, t, r0), x in pairs), unit(sum((n @ r.T)*(x/W)[:, None] for (r, t, r0), x in pairs))
    lay = lambda d: (d[0] @ rx(90).T, d[1] @ rx(90).T, d[2], d[3])
    p, n, uv, t = lay(loft([(-12.6, .6, .6, -1), (-11.6, 3.4, 3.4, -.4), (-8, 5, 5, .2), (-3, 5.3, 5, .7), (2, 5, 4.9, .5), (6.5, 4.7, 5.1, .2), (10, 4, 4.4, -.5), (11.6, 2.7, 3, -.8), (12.4, .1, .1, -1)], 28, 17, 24.)); z = p[:, 2] # the head lies on this end, so it simply closes
    bk, fr = step(2, -7, z), step(-2, 7, z); m = np.maximum(0, 1 - bk - fr); q, nq = posed(p, n, [(bones['hips'], bk), (bones['middle'], m), (bones['chest'], fr)])
    breath = step(-11, -3, z)*step(9, 1, z)*.9; s.add(fur, q, nq, uv, t, lambda _: mix([(0, 1 - breath), (1, breath)]))
    p, n, uv, t = lay(loft([(2, 1, .4, 4.7), (5.5, 2.9, 2.4, 3.2), (9, 3.1, 3.2, 1.75), (12, 2.5, 2.6, .6), (13, .1, .1, .3)], 12, 7, 24.)); q, nq = posed(p, n, [(bones['chest'], np.ones(len(p)))]); s.add(pale, q, nq, uv, t, 0, WHITE_FUR)
    for i in range(4):
        front = i < 2; x = -1 if i % 2 == 0 else 1; X, Z = x*(2.9 if front else 3.2), SHZ if front else HIPZ; up, low, top = (6.4, 6.2, -1.2) if front else (6.8, 6.6, -1.2); jt = top - up; an = jt - low; turn = eye3 if front else back
        joint = (chest if front else hip) + turn @ V(X, -1.2, 0); ground = chest + V(x*2.4, -4.3, 5.4) if front else hip + V(x*4.6, -4.4, 5); bend = V(x*.25, .1, -.9) if front else V(x*.45, 0, 1)
        f1, f2 = reach(joint, ground, up, low, bend); knee = joint + f1*up; end = knee + f2*low
        def hanging(way): ah = V(0, 0, 1) - way*way[2]; return look(ah, -way) if ah @ ah > .01 else pointing(way)
        U, L, P = (hanging(f1), joint, V(X, top, Z)), (hanging(f2), knee, V(X, jt, Z)), (eye3, end, V(X, an, Z))
        p, n, uv, t = loft([(an - .2, 1.15, 1.2), (an + 2, 1.2, 1.3), (jt - 1.4, 1.5 if front else 1.45, 1.6 if front else 1.8), (jt + 1.4, 1.8 if front else 2.1, 2 if front else 2.8), (top - 2, 2.3 if front else 2.9, 3 if front else 4.3), (top + 1.4, 2 if front else 2.6, 2.8 if front else 4), (top + 3.2, .6, .8)], 14, 9, 12.); p = p + V(X, 0, Z)
        a, c = step(an - .6, an + 1, p[:, 1]), step(jt - 1.8, jt + 1.8, p[:, 1]); q, nq = posed(p, n, [(P, 1 - a), (L, a*(1 - c)), (U, a*c)]); s.add(fur, q, nq, uv, t, 0)
        s.at(end); p, n, uv, t = ball((0, -.1, .5), (1.4, 1.05, 1.8), 10); s.add(pale, p, n, uv*V(.5, .25), t, 0, WHITE_FUR)
        for k in range(4): p, n, uv, t = ball(((k - 1.5)*.7, -.34, 1.72 - abs(k - 1.5)*.3), (.47, .64, .95), 7, rings=4); s.add(pale, p, n, None, t, 0, WHITE_FUR)
        s.at()
    # The tail lies round him; the last three bones may move.
    pc, at, way = 2.5, hip + back @ V(0, 1, -4), V(-1, 0, 0); lowest = floor + 1.5; tb = []
    for i in range(7):
        want = ry(17*i) @ way
        if at[1] + want[1]*pc < lowest: want = unit(V(want[0], max(want[1], (lowest - at[1])/pc), want[2]))
        tb.append((pointing(want), at.copy(), V(0, -i*pc, HIPZ - 4))); at = at + want*pc
    J[5:8] = [b[1] for b in tb[4:]]; end = -7*pc
    p, n, uv, t = loft([(end, .1, .1), (end + .8, 1, 1), (end + 4, 1.6, 1.6), (end*.45, 1.7, 1.7), (-1.5, 1.55, 1.55), (.8, 1.7, 1.7), (1.8, .3, .3)], 9, 18, 12.); a = np.clip(-p[:, 1]/pc - .5, 0, 5.999); i0 = np.floor(a).astype(int); f = step(0, 1, a - i0)
    W = np.zeros((len(p), 7)); W[np.arange(len(p)), i0] = 1 - f; W[np.arange(len(p)), i0 + 1] += f; q, nq = posed(p + V(0, 0, HIPZ - 4), n, [(tb[j], W[:, j]) for j in range(7)]); s.add(fur, q, nq, uv, t, lambda _: mix([(0, W[:, :4].sum(1)), (5, W[:, 4]), (6, W[:, 5]), (7, W[:, 6])]))
    # ---- The head (drawn round its own middle, then put where he lays it down).
    H = 2; T = lambda v: CAT_HEAD + CAT_TURN @ np.asarray(v, float); s.at(CAT_HEAD, CAT_TURN)
    def skin(u, v):
        a, y = u*2*PI - PI/2, lerp(-1, 1, v); ro = np.sqrt(np.maximum(0, 1 - np.abs(y)**2.4)); ch = 1 + .12*gauss(((y + .35)*2.6)**2)*np.abs(np.cos(a)); br = -.07*gauss(((y - .05)*4)**2)*step(0, 1, np.clip(np.sin(a)*2, 0, 1))
        return np.stack([np.cos(a)*ro*ch*1.03, y*.88, np.sin(a)*ro*.95 + br], 1)*R
    p, n, uv, t = sheet(26, 16, skin); s.add(fur, p, n, uv*V(1, .5), t, H)
    for x in (-1, 1):
        eb = C['earL'] if x < 0 else C['earR']; ec = V(x*.56, .6, .02)*R; J[eb] = T(ec); er = euler(-6, x*26, -x*20)
        def lathe(out, sides, off, mat, col, uvs):
            o = np.array(out, float); d = np.array([o[min(i + 1, len(o) - 1)] - o[max(i - 1, 0)] for i in range(len(o))]); nr = unit(np.stack([d[:, 1], -d[:, 0]], 1)); a = np.linspace(0, 2*PI, sides + 1); q = np.stack([np.concatenate([np.cos(a)*r0 for r0, _ in o]), np.repeat(o[:, 1], sides + 1), np.concatenate([np.sin(a)*r0 for r0, _ in o])], 1)
            m = np.stack([np.concatenate([np.cos(a)*k for k in nr[:, 0]]), np.repeat(nr[:, 1], sides + 1), np.concatenate([np.sin(a)*k for k in nr[:, 0]])], 1); sc = V(1, 1, .42); q = ((q + off)*sc) @ er.T + ec; m = unit((m/sc) @ er.T); s.add(mat, q, m, np.stack([np.tile(a/2/PI, len(o)), np.repeat(o[:, 1]/14, sides + 1)], 1) if uvs else None, grid(sides + 1, len(o)), eb, col)
        lathe([(2, -.6), (1.7, .7), (1.15, 2.2), (.5, 3.4), (.02, 3.9)], 14, V(0, 0, 0), fur, None, True); lathe([(1.35, 0), (1.15, .9), (.72, 2.1), (.02, 3.1)], 10, V(0, -.1, 1.1), pale, PINK, False)
        # Eye: iris and slit from the picture of eyes, dark further out.
        e, eb = V(x*EYE_AT[0], EYE_AT[1], EYE_AT[2])*R, C['eyeL'] if x < 0 else C['eyeR']; J[eb] = T(e); lb = C['lidL'] if x < 0 else C['lidR']; J[lb] = T(e)
        def ring(f, to, rows, box, sides):
            def at(u, v): a, o = u*2*PI, np.radians(lerp(f, to, v)); w = np.stack([np.sin(o)*np.cos(a), np.sin(o)*np.sin(a), np.cos(o)], 1); side = np.degrees(np.arctan2(w[:, 0], w[:, 2])); return e + (w @ ry(x*LOOK_OUT).T)*EYE_RAD*np.minimum(1, 1.05*into_fur(x, side))[:, None]*R
            p, n, uv, t = sheet(sides, rows, at); s.add('PP_Eyes', p, unit((p - e)/EYE_RAD**2), np.stack([lerp(box[0], box[2], uv[:, 0]), lerp(box[1], box[3], uv[:, 1])], 1), t, eb)
        ring(0, 60, 4, CAT_AT, 20); ring(60, 98, 2, DARK_AT, 14); p, n, uv, t = ball(on_eye(x, 13., 17., 1.), .016*R, 6); s.add('PP_Eyes', p, n, np.tile(GLINT_AT, (len(p), 1)), t, eb)
        for up in (True, False):
            def lid(u, v): side = LID_END*np.sin((.5 - u)*PI); ed = eye_edge(x, side, up); return on_eye(x, side, lerp(ed, 88., v) if up else lerp(-88., ed, v), lid_at(x, side, 1 if up else -1))
            p, n, uv, t = sheet(14, 3, lid); s.add(fur, p, n, uv*V(.15, .08) + V(.3, .06), t, H)
        a = np.arange(24)*2*PI/22; side = -np.cos(a); side = side*eye_wide(x, side); up = np.sin(a) >= 0; p, n, uv, t = tube(np.where(up[:, None], on_eye(x, side, eye_edge(x, side, True), 1.055*np.ones(24)), on_eye(x, side, eye_edge(x, side, False), 1.055*np.ones(24))), .019*R, 3, False); s.add(pale, p, n, None, t, H, DARK)
        # Shut lids, on a bone of their own: they turn up and away when he opens an eye.
        def shut(u, v): side = lerp(LID_END, -LID_END, u); return on_eye(x, side, lerp(-86., 86., v), 1.16*into_fur(x, side))
        p, n, uv, t = sheet(12, 8, shut); s.add(fur, p, n, uv*V(.15, .12) + V(.3, .06), t, lb)
        q = np.linspace(0, 1, 11); sd = q*2 - 1; p, n, uv, t = tube(on_eye(x, sd*eye_wide(x, sd), x*sd*11 - 20*np.sin(q*PI), 1.165*np.ones(11)), lerp(.007, .02, np.sin(q*PI))*R, 4); s.add(pale, p, n, None, t, lb, DARK)
        puff, sz = V(x*.16, -.36, .83), V(.25, .2, .25); p, n, uv, t = ball(puff*R, sz*R, 12); s.add(pale, p, n, uv*V(.3, .15), t, H, WHITE_FUR)
        for w in range(4):
            u = (w - 1.4)*.09; wy = unit(V(x*.5, .1 + u*1.6, .8)); ro = puff + wy*sz; p, n, uv, t = ball(ro*R, .014*R, 4, rings=3); s.add(pale, p, n, None, t, H, DARK)
            md, tip = V(x*.85, -.3 + u*1.6, 1.02), V(x*1.55, -.42 + u*3.2, .8); pull = md*2 - (ro + tip)/2; q = np.linspace(0, 1, 5)[:, None]; p, n, uv, t = tube(lerp(lerp(ro, pull, q), lerp(pull, tip, q), q)*R, lerp(.012, .003, q[:, 0])*R, 3, False); s.add(pale, p, n, None, t, H, WHITE_FUR)
    p, n, uv, t = ball(V(0, -.58, .7)*R, V(.24, .17, .2)*R, 10); s.add(pale, p, n, uv*V(.3, .15), t, H, WHITE_FUR)
    na = V(0, -.2, 1.02)
    def nose(u, v): a, bb = u*2*PI, np.radians(lerp(-90, 90, v)); y = np.sin(bb); wd = lerp(.5, 1.12, step(0, 1, np.clip((y + 1)/1.7, 0, 1))); return (na + np.stack([np.cos(bb)*np.cos(a)*.105*wd, y*.075, np.cos(bb)*np.sin(a)*.075], 1))*R
    p, n, uv, t = sheet(12, 6, nose); s.add(pale, p, n, None, t, H, PINK)
    def bow(a, o, z, r0, r1): pull = o*2 - (a + z)/2; q = np.linspace(0, 1, 7)[:, None]; p, n, uv, t = tube(lerp(lerp(a, pull, q), lerp(pull, z, q), q)*R, lerp(r0, r1, q[:, 0])*R, 4); s.add(pale, p, n, None, t, H, DARK)
    for x in (-1, 1): p, n, uv, t = ball((na + V(x*.05, -.022, .052))*R, V(.02, .011, .014)*R, 6); s.add(pale, p, n, None, t, H, DARK); bow(V(0, -.4, 1.02), V(x*.07, -.5, .99), V(x*.2, -.475, 1.035), .013, .005)
    bow(V(0, -.255, 1.06), V(0, -.33, 1.02), V(0, -.41, 1.015), .01, .013); s.at(); return s, J

# ================= Pictures =================
# One picture for all eyes, 512 x 256, origin bottom left: Mosh's iris below, plain patches above it.
CAT_AT, DARK_AT, GLINT_AT = (0, 4/256, 1, 124/256), (380/512, 210/256, 420/512, 240/256), (470/512, 225/256)
def textures():
    art = lambda n: Image.open(next(os.path.join(d, n + '.png') for d, _, f in os.walk(os.path.join(unity.P, 'Art')) if n + '.png' in f)).convert('RGB'); out = os.path.join(unity.WEB, 'tex'); total = 0
    c8 = lambda c: tuple(int(round(x*255)) for x in c); eyes = Image.new('RGB', (512, 256), c8(WHITE)); eyes.paste(art('CatIris').resize((512, 128), Image.LANCZOS), (0, 128)); d = Image.new('RGB', (80, 128), c8(DARK)); eyes.paste(d, (360, 0)); eyes.paste(Image.new('RGB', (72, 128), (255, 252, 244)), (440, 0))
    for name, im, q in (('fur', art('Fur').resize((320, 320), Image.LANCZOS), 72), ('fur_n', art('Fur_Bumps').resize((256, 256), Image.LANCZOS), 60), ('eyes', eyes, 86)):
        f = os.path.join(out, f'people_{name}.webp'); im.save(f, 'WEBP', **dict(quality=q, method=6)); total += os.path.getsize(f); print(f'  {os.path.basename(f)} {im.size} {os.path.getsize(f)/1024:.1f} KB')
    return total

# ================= Writing =================
class Small(Glb):
    """Glb whose skinned and moving shapes are quantised too (16-bit points, 8-bit weights): half the size. The bones' matrices undo it."""
    def small(self, name, parts, skinned):
        every = np.concatenate([p['pos'] for p in parts]); lo, hi = every.min(0), every.max(0); mid = (lo + hi)/2; half = float((hi - lo).max()/2)*1.001; prims = []; self.ext.add('KHR_mesh_quantization')
        def i16(a): q = np.zeros((len(a), 4), '<i2'); q[:, :3] = np.round(np.clip(a, -1, 1)*32767); return self._acc(q, 5122, 'VEC3', True, 34962, 8, (q[:, :3].min(0), q[:, :3].max(0)), len(a))
        def i8(a): q = np.zeros((len(a), 4), 'i1'); q[:, :3] = np.round(np.clip(a, -1, 1)*127); return self._acc(q, 5120, 'VEC3', True, 34962, 4, count=len(a))
        for p in parts:
            n = len(p['pos']); at = dict(POSITION=i16((p['pos'] - mid)/half), NORMAL=i8(p['nrm']))
            if p.get('uv') is not None: at['TEXCOORD_0'] = self._acc(np.round(np.clip(p['uv'], 0, 1)*65535).astype('<u2'), 5123, 'VEC2', True, 34962)
            if p.get('col') is not None: at['COLOR_0'] = self._acc(np.round(np.clip(np.hstack([p['col'], np.ones((n, 1))]), 0, 1)*255).astype('u1'), 5121, 'VEC4', True, 34962)
            if skinned: w = np.round(p['w']*255).astype(int); w[:, 0] += 255 - w.sum(1); at['JOINTS_0'] = self._acc(p['j'].astype('u1'), 5121, 'VEC4', target=34962); at['WEIGHTS_0'] = self._acc(w.astype('u1'), 5121, 'VEC4', True, 34962)
            pr = dict(attributes=at, indices=self._acc(p['tri'].reshape(-1).astype('<u2'), 5123, 'SCALAR', target=34963), material=self.material(p['material']))
            if p.get('morphs'): pr['targets'] = [dict(POSITION=i16(a/half), **({} if p.get('flat_morphs') else dict(NORMAL=i8(b)))) for a, b in p['morphs']]
            prims.append(pr)
        self.j['meshes'].append(dict(name=name, primitives=prims)); return len(self.j['meshes']) - 1, mid, half
FLIP = V(1, 1, -1)
def weld(o):
    """Points that are the same in everything become one (seams of tubes, poles of balls)."""
    key = np.hstack([np.round(o['pos']*2e3), np.round(o['nrm']*24)] + [np.round(o[k]*4e3) for k in ('uv', 'col') if o[k] is not None] + [o['j'], np.round(o['w']*64)] + [np.round(a*2e3) for a, _ in o.get('morphs', ())]).astype(np.int64)
    _, first, to = np.unique(key, axis=0, return_index=True, return_inverse=True); order = np.argsort(first); rank = np.empty(len(first), int); rank[order] = np.arange(len(first)); first = first[order]; tri = rank[to.reshape(-1)][o['tri']]
    for k in ('pos', 'nrm', 'uv', 'col', 'j', 'w'):
        if o[k] is not None: o[k] = o[k][first]
    if 'morphs' in o: o['morphs'] = [(a[first], b[first]) for a, b in o['morphs']]
    o['tri'] = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])]; return o
def web(d, name, uv=None, col=False):
    """Mirrors a joined part into web coordinates. uv: divide by this, so that it fits into 0..1 (the material's repeat gives it back)."""
    o = dict(material=name, pos=d['pos']*FLIP, nrm=d['nrm']*FLIP, tri=d['tri'][:, ::-1], j=d['j'], w=d['w'], uv=None if uv is None else d['uv']/uv, col=d['col'] if col else None)
    if 'morphs' in d: o['morphs'] = [(a*FLIP, b*FLIP) for a, b in d['morphs']]
    return weld(o)

def main():
    g = Small(); c, CJ = cat()
    def rep(d): return np.ceil(d['uv'].max(0)*100)/100
    for m, ps in c.parts.items():
        if m == 'PP_Fur': lo = np.concatenate([p['uv'] for p in ps]).min(0); [p.__setitem__('uv', p['uv'] - np.floor(lo)) for p in ps]
    count = c.count(); F, FP = c.joined('PP_Fur'), c.joined('PP_FurPale'); rF, rP = rep(F), rep(FP)
    croot = g.node('Mosh'); cn = ['body', 'middle', 'head', 'earL', 'earR', 'tail0', 'tail1', 'tail2', 'lidL', 'lidR', 'eyeL', 'eyeR']; wj = CJ*FLIP; parent = dict(earL='head', earR='head', lidL='head', lidR='head', eyeL='head', eyeR='head', tail1='tail0', tail2='tail1'); cj = {}
    # The head keeps the turn it lies in, so that its children (ears, lids, eyes) move along the head's own directions.
    q = (0, math.sin(math.radians(20)), 0, math.cos(math.radians(20))); Rh = np.array([[math.cos(math.radians(40)), 0, math.sin(math.radians(40))], [0, 1, 0], [-math.sin(math.radians(40)), 0, math.cos(math.radians(40))]])
    for i, nm in enumerate(cn):
        pr = parent.get(nm); pos = wj[i] if not pr else wj[i] - wj[cn.index(pr)]
        if pr == 'head': pos = Rh.T @ pos
        cj[nm] = g.node('C_' + nm, parent=cj[pr] if pr else croot, translation=pos, rotation=q if nm == 'head' else None)
    mesh, mid, half = g.small('MoshSkin', [web(F, 'PP_Fur', rF), web(FP, 'PP_FurPale', rP, col=True), web(c.joined('PP_Eyes'), 'PP_Eyes', 1.)], True); un = np.eye(4); un[:3, :3] *= half; un[:3, 3] = mid
    def ibm2(i, nm): m = np.eye(4); r = Rh.T if nm == 'head' or parent.get(nm) == 'head' else np.eye(3); m[:3, :3] = r; m[:3, 3] = -r @ wj[i]; return m @ un
    g.node('MoshSkin', mesh=mesh, parent=croot, skin=g.skin([cj[n] for n in cn], [ibm2(i, n) for i, n in enumerate(cn)]))
    for n in g.j['nodes']: n.update({k: [round(float(x), 5) + 0. for x in n[k]] for k in ('translation', 'rotation', 'scale') if k in n})
    out = os.path.join(unity.WEB, 'data', 'people.glb'); g.save(out)
    print('  triangles', count)
    std = lambda color='#ffffff', **k: dict(dict(kind='std', color=color, roughness=.7, metalness=0), **k); both = lambda a: [round(float(x), 4) for x in a]
    mats = dict(PP_Eyes=std(map='tex/people_eyes.webp', roughness=.1),
        PP_Fur=std('#d3dbe6', map='tex/people_fur.webp', normalMap='tex/people_fur_n.webp', normalScale=1.3, repeat=both(rF), roughness=.93), PP_FurPale=std(vertexColors=True, normalMap='tex/people_fur_n.webp', normalScale=.8, repeat=both(rP), roughness=.86))
    for m in mats.values(): m['castShadow'] = m['receiveShadow'] = True
    with open(os.path.join(unity.WEB, 'data', 'materials.people.json'), 'w') as h: json.dump(mats, h, indent=1)
    print(f'  all together {(os.path.getsize(out) + textures())/1024:.0f} KB')
if __name__ == '__main__': main()
