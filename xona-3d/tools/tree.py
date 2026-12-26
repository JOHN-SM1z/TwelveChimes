#!/usr/bin/env python3
"""The New Year fir. Reads the game's scene (tools/unity.py) and writes everything web/js/tree.js needs:
  web/tex/tree_atlas.webp   needle twigs drawn from NeedleLab's numbers (RGBA) + small patterns of the toys
  web/tex/tree_bark.webp, tree_bark_n.webp
  web/data/tree.glb         trunk, cable, cotton, ornaments, toys, star; plus raw number lists (twigs, branches, instances) as buffer views
  web/data/materials.tree.json, web/data/bulbs.json
  The fir's own boughs are grown here (first order: whorls round the trunk, make_boughs) and stored as short rows; tree.js forks them into side branches and sprays.
Needles, side twigs and the branches' wood are GROWN BY tree.js from the lists, as the game itself does (they would be big files).

  python3 tools/tree.py [tex] [glb]      (nothing = both)"""
import sys, os, re, json, math
import numpy as np
np.seterr(all='ignore')   # this Mac's numpy warns about nothing in matmul; make_glb checks for NaN itself
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unity
from glb import Glb, decompose
from room_colliders import NEW_BRANCHES, new_branch   # run room_colliders.py first: the crown keeps clear of colliders.json
WEB = unity.WEB
lerp = lambda a, b, t: a + (b - a) * t
def lin2srgb(c): c = np.clip(np.asarray(c, float), 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1/2.4) - .055)
def srgb2lin(c): c = np.asarray(c, float); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def hexof(c): return '#%02x%02x%02x' % tuple(int(round(max(0, min(1, x)) * 255)) for x in c[:3])

# ---------------------------------------------------------------- atlas: 1024 x 1024, cells of 512 x 256 (column, row from the top)
SIZE, CW, CH = 1024, 512, 256
# kind -> cells; every cell shows `wide` units across, the stem runs from x0 to x1 (units) at mid height
CELLS = dict(twig=dict(at=[(0, 0), (1, 0), (0, 1)], wide=4.2, x0=.2, x1=3.2), dense=dict(at=[(1, 1)], wide=3.6, x0=.15, x1=2.8), spray=dict(at=[(0, 2), (1, 2), (1, 3)], wide=9.2, x0=.12, x1=8.35))
# A spray = the end of a side branch: one shoot with its side shoots. The picture is painted from the same list the page uses to build the spray out of single twigs from near, so the change can't be seen.
STATIONS = (0., .3, .66, 1.)
SHOOT = (.5, 1.3)   # every shoot is dark where it grows and light at its end (tree.js does the same with the single twigs)
PATCH = dict(burst=(0, 768, 256, 256), yaltiroq=(256, 768, 256, 128), candy=(256, 896, 256, 64), white=(256, 960, 64, 64))   # px from the top left
DARK, FRESH, DRY, TIP = (np.array(c) for c in ((.03, .115, .06), (.085, .26, .1), (.27, .2, .08), (.26, .42, .2)))         # linear, as in NeedleLab

def draw_needles(needles, w, h, ss=4):
    """needles: (depth, [points px], [half widths px], [colours linear]) -> premultiplied float RGBA"""
    im = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    for _, p, r, col in sorted(needles, key=lambda n: n[0]):
        p = np.asarray(p) * ss; r = np.asarray(r) * ss
        t = np.gradient(p, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-6); n = np.stack([-t[:, 1], t[:, 0]], 1)
        for i in range(len(p) - 1):
            for side, shade in ((-1, .8), (1, 1.12)):   # a blade with a fold along its middle: one half catches more light
                q = [p[i], p[i] + n[i] * r[i] * side, p[i+1] + n[i+1] * r[i+1] * side, p[i+1]]; c = lin2srgb((col[i] + col[i+1]) / 2 * shade)
                d.polygon([tuple(x) for x in q], fill=tuple(int(x * 255 + .5) for x in c) + (255,))
    a = np.asarray(im, np.float32) / 255; a[..., :3] = srgb2lin(a[..., :3]) * a[..., 3:]
    return a.reshape(h, ss, w, ss, 4).mean((1, 3))

def twig_needles(rng, path, radii, per, length, width, px, origin, depth0=0, stem=(.05, .03, .018), light=1., end=None):
    """path: (n,2) in units inside the picture (x right, y up). Needles all round it as NeedleLab.Needles grows them, seen from the side. light at the root, end: light at its end"""
    out = []; path = np.asarray(path, float); seg = np.linalg.norm(np.diff(path, axis=0), axis=1)
    to = lambda v: (origin[0] + v[..., 0] * px, origin[1] - v[..., 1] * px)
    pts = np.stack(to(path), -1); out.append((depth0, pts, np.asarray(radii) * px, [np.array(stem) * light] * len(path)))
    for i in range(len(path) - 1):
        a, b = path[i], path[i+1]; al = (b - a) / max(seg[i], 1e-6); ac = np.array([-al[1], al[0]])
        for _ in range(int(round(per * seg[i] + rng.uniform(-.5, .5)))):
            t, ang = rng.uniform(), rng.uniform(-math.pi, math.pi); lean = math.radians(rng.uniform(38, 62)); size = length * rng.uniform(.75, 1.1)
            up, z = math.sin(ang), math.cos(ang)                   # z: toward the viewer
            fwd, out_ = math.cos(lean), math.sin(lean)
            foot = lerp(a, b, t) + ac * up * lerp(radii[i], radii[i+1], t) * .9; tip = foot + (al * fwd + ac * up * out_) * size
            bend = ac * up * size * .07 + np.array([0, -.03 * size])
            light_ = light if end is None else lerp(light, end, (i + t) / (len(path) - 1)); c = lerp(DARK, FRESH, rng.uniform() * rng.uniform(.3, 1)) * light_
            if rng.uniform() < .02: c = DRY * light_
            depth = z * (.35 + .65 * out_); c = c * lerp(.5, 1.18, (depth + 1) / 2)
            s = np.linspace(0, 1, 6)[:, None]; line = foot + (tip - foot) * s + bend * (4 * s * (1 - s)); W = width * rng.uniform(.85, 1.2) / 2 * px * (1 if abs(up) > .3 else .85)
            wid = W * np.array([.35, .85, 1, .85, .5, .04]); col = [c * .5, c * .75, c, c * 1.05, lerp(c, TIP * light_, .22), lerp(c, TIP * light_, .4)]
            out.append((depth0 + depth * (1 if z > 0 else 1.2), np.stack(to(line), -1), wid, col))
    return out

def bleed(rgba):
    """premultiplied linear -> straight sRGB with colour carried far into the empty parts (no dark fringes, no wrong mips)"""
    a = rgba[..., 3:]; levels = [rgba.copy()]
    while min(levels[-1].shape[:2]) > 1:
        q = levels[-1]; levels.append((q[::2, ::2] + q[1::2, ::2] + q[::2, 1::2] + q[1::2, 1::2]) / 4)
    fill = levels[-1][..., :3] / np.maximum(levels[-1][..., 3:], 1e-6)
    for q in levels[-2::-1]:
        f = fill.repeat(2, 0).repeat(2, 1); k = np.clip(q[..., 3:] * 4, 0, 1); fill = lerp(f, q[..., :3] / np.maximum(q[..., 3:], 1e-6), k)
    return np.dstack([lin2srgb(fill), a])

def spray_twigs(R, x0, x1, half):
    """[x, y, direction x, y, length] in units inside the picture; the first one is the main shoot"""
    out = [(x0, 0., 1., 0., x1 - x0)]; hand = R.choice([-1, 1]); x = x0 + .55
    while x < x1 - .9:
        t = (x - x0) / (x1 - x0); a = math.radians(lerp(56, 38, t) + R.uniform(-7, 7)); size = lerp(1.7, 3.15, min(1, t / .24)) if t < .24 else lerp(3.15, 1.05, ((t - .24) / .76) ** .85); size *= R.uniform(.82, 1.1)
        size = min(size, (half - .34) / math.sin(a)); out.append((x, 0., math.cos(a), math.sin(a) * hand, size)); x += lerp(.6, .45, t) * R.uniform(.85, 1.2); hand = -hand
    return out[:18]
def hull(alpha, px):
    """the tightest outline with corners at STATIONS: [end of the picture in units, upper half widths, lower ones]; empty card would cost as much as needles"""
    h, w = alpha.shape; used = np.where((alpha > .3).any(0))[0]; end = min(1., (used.max() + 5) / w); X = np.array(STATIONS) * end * (w - 1); cols = np.arange(int(end * w)); out = [round(end * w / px, 3)]
    for flip in (0, 1):
        a = alpha[::-1] if flip else alpha; up = np.array([(h / 2 - np.argmax(a[:, c] > .3)) if (a[:, c] > .3).any() else 0 for c in cols]).clip(0) + 1.5; H = np.full(len(X), up.max())
        for _ in range(60):
            for i in range(len(X)):
                lo, hi = 0., H[i]
                for _ in range(12):
                    m = (lo + hi) / 2; q = H.copy(); q[i] = m
                    if (np.interp(cols, X, q) >= up).all(): hi = m
                    else: lo = m
                H[i] = lerp(H[i], hi, .35)
        out.append([round(float(v / px), 3) for v in np.minimum(H, h / 2 - 1)])
    return out

def make_atlas():
    rng = np.random.default_rng(1968); atlas = np.zeros((SIZE, SIZE, 4), np.float32)
    def put(cell, img): x, y = cell[0] * CW, cell[1] * CH; atlas[y:y+CH, x:x+CW] = img
    k = CELLS['twig']; px = CW / k['wide']
    for n, c in enumerate(k['at']):
        x = np.linspace(k['x0'], k['x1'], 8); y = np.sin(np.linspace(0, 1, 8) * 2.4 + n) * .03
        put(c, draw_needles(twig_needles(rng, np.stack([x, y], 1), np.linspace(.055, .022, 8), 44 - n * 4, .98, .078, px, (0, CH / 2)), CW, CH))
    k = CELLS['dense']; px = CW / k['wide']; x = np.linspace(k['x0'], k['x1'], 8)
    put(k['at'][0], draw_needles(twig_needles(rng, np.stack([x, x * 0], 1), np.linspace(.07, .03, 8), 52, .8, .066, px, (0, CH / 2)), CW, CH))
    k = CELLS['spray']; px = CW / k['wide']; k['twigs'] = []; k['hull'] = []; half = CH / 2 / px - .06
    for n, c in enumerate(k['at']):
        twigs = spray_twigs(np.random.default_rng(40 + n), k['x0'], k['x1'], half); k['twigs'].append([[round(float(v), 3) for v in t] for t in twigs]); all_ = []
        for i, (x, y, dx, dy, size) in enumerate(twigs):
            q = np.linspace(0, 1, 5 if i else 10); axis = i == 0; bend = (0 if axis else -.03 * np.sign(dy)) * size
            p = np.stack([x + dx * size * q, y + dy * size * q + bend * q * q], 1); all_ += twig_needles(rng, p, np.linspace(.1, .035, len(q)) if axis else np.linspace(.055, .022, len(q)), 27 if axis else 34, .62 if axis else .56, .086, px, (0, CH / 2), 0 if axis else rng.uniform(-1.3, 1.1), light=lerp(.72, 1.12, np.clip((x + dx * size) / k['x1'], 0, 1) ** .8) * SHOOT[0] if not axis else .62, end=lerp(.72, 1.12, np.clip((x + dx * size) / k['x1'], 0, 1) ** .8) * SHOOT[1] if not axis else 1.25)
        im = draw_needles(all_, CW, CH); put(c, im); k['hull'].append(hull(im[..., 3], px))
    # a shoot seen from its end
    x, y, w, h = PATCH['burst']; nd = []
    for i in range(120):
        a = rng.uniform(0, 2 * math.pi); r = rng.uniform(.55, .96) * w / 2; e = np.array([math.cos(a), math.sin(a)]); c = lerp(DARK, FRESH, rng.uniform() * rng.uniform(.3, 1)) * rng.uniform(.7, 1.1); s = np.linspace(0, 1, 6)[:, None]
        nd.append((-r + rng.uniform(0, 40), np.array([w/2, h/2]) + e * r * s, 3.6 * np.array([.4, .9, 1, .8, .5, .05]), [c * .4, c * .7, c, c, lerp(c, TIP, .25), lerp(c, TIP, .4)]))
    atlas[y:y+h, x:x+w] = draw_needles(nd, w, h)
    out = bleed(atlas)
    def patch(name, f):
        x, y, w, h = PATCH[name]; u, v = np.meshgrid((np.arange(w * 3) + .5) / w / 3, 1 - (np.arange(h * 3) + .5) / h / 3); q = f(u, v).reshape(h, 3, w, 3, 3).mean((1, 3)); out[y:y+h, x:x+w] = np.dstack([q, np.ones((h, w))])
    pick = lambda m, a, b: np.where(m[..., None], np.array(a), np.array(b))
    def yal(u, v):
        x = (u * 10) % 1 - .5; y = (v - .5) * 9; r = np.hypot(x, y); a = np.arctan2(y, x); st = np.clip((r - .06) / .14, 0, 1); st = st * st * (3 - 2 * st)
        return pick(((r < .42) & (np.abs(np.sin(a * 3)) * r < .045 + .05 * np.abs(np.sin(r * 22)) * st)) | (np.abs(np.abs(v - .5) - .075) < .009), (.97, .95, .98), (.86, .09, .3))
    def candy(u, v): s = (u * 5 + v * .6) % 1; return pick(s < .5, (.8, .05, .1), pick((s < .56) | (s > .94), (.9, .65, .15), (.95, .92, .85)))
    patch('yaltiroq', yal); patch('candy', candy); patch('white', lambda u, v: np.ones(u.shape + (3,)))
    im = Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype('u1')); p = os.path.join(WEB, 'tex', 'tree_atlas.webp'); im.save(p, quality=72, alpha_quality=70, method=6, exact=True); print(p, os.path.getsize(p) // 1024, 'KB'); return im

def make_bark():
    T = os.path.join(unity.P, 'Art', 'Textures')
    for src, dst, q in (('Bark.png', 'tree_bark.webp', 80), ('Bark_Bumps.png', 'tree_bark_n.webp', 72)):
        im = Image.open(os.path.join(T, src)).convert('RGB'); p = os.path.join(WEB, 'tex', dst); im.save(p, quality=q, method=6); print(p, im.size, os.path.getsize(p) // 1024, 'KB')

# ---------------------------------------------------------------- shapes from numbers (the game's MeshLab, in Unity's coordinates)
_perm = np.random.default_rng(3).permutation(256); _perm = np.concatenate([_perm, _perm])
def perlin(x, y):
    x, y = np.asarray(x, float), np.asarray(y, float); xi, yi = np.floor(x).astype(int) & 255, np.floor(y).astype(int) & 255; xf, yf = x - np.floor(x), y - np.floor(y); f = lambda t: t*t*t*(t*(t*6-15)+10); u, v = f(xf), f(yf)
    def g(ix, iy, dx, dy): h = _perm[_perm[ix & 255] + (iy & 255)] & 7; a = h * math.pi / 4; return np.cos(a) * dx + np.sin(a) * dy
    return np.clip(lerp(lerp(g(xi, yi, xf, yf), g(xi+1, yi, xf-1, yf), u), lerp(g(xi, yi+1, xf, yf-1), g(xi+1, yi+1, xf-1, yf-1), u), v) * .75 + .5, 0, 1)

class Lab:
    def __init__(self): self.p, self.n, self.uv, self.c, self.t = [], [], [], [], []; self.count = 0; self.m = np.eye(4); self.tint = (1, 1, 1, 0); self.patch = 'white'
    def at(self, pos=(0, 0, 0), rot=None): self.m = np.eye(4); self.m[:3, :3] = rot if rot is not None else np.eye(3); self.m[:3, 3] = pos; return self
    def add(self, p, n, uv, tri, col=None):
        p, n, uv = np.asarray(p, float).reshape(-1, 3), np.asarray(n, float).reshape(-1, 3), np.asarray(uv, float).reshape(-1, 2); inv = np.linalg.inv(self.m[:3, :3]).T
        x, y, w, h = PATCH.get(self.patch, (0, 0, SIZE, SIZE)) if self.patch else (0, 0, SIZE, SIZE)
        if self.patch == 'white': uv = np.full_like(uv, .5)
        if self.patch: uv = np.stack([(x + 1 + uv[:, 0] % 1.0001 * (w - 2)) / SIZE, 1 - (y + 1 + (1 - uv[:, 1] % 1.0001) * (h - 2)) / SIZE], 1)
        q = n @ inv.T; q /= np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)
        self.p.append(p @ self.m[:3, :3].T + self.m[:3, 3]); self.n.append(q); self.uv.append(uv); self.c.append(np.tile(self.tint, (len(p), 1)) if col is None else col); t = np.asarray(tri, int).reshape(-1, 3)
        if np.linalg.det(self.m[:3, :3]) < 0: t = t[:, ::-1]
        self.t.append(t + self.count); self.count += len(p); return self
    def grid(self, P, N, U, flip=False):
        r, c = P.shape[:2]; i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing='ij'); a = (i * c + j).ravel(); b = a + c; t = np.concatenate([np.stack([a, b, a + 1], 1), np.stack([a + 1, b, b + 1], 1)])
        q = P.reshape(-1, 3); t = t[np.linalg.norm(np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]]), axis=1) > 1e-7]
        return self.add(P, N, U, t[:, ::-1] if flip else t)
    def lathe(self, outline, sides, ripple=0, ripples=0):
        o = np.asarray(outline, float); d = o[np.minimum(np.arange(len(o)) + 1, len(o) - 1)] - o[np.maximum(np.arange(len(o)) - 1, 0)]; nn = np.stack([d[:, 1], -d[:, 0]], 1); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
        a = np.arange(sides + 1) * 2 * math.pi / sides; dr = np.stack([np.cos(a), 0 * a, np.sin(a)], 1); up = np.array([0, 1., 0]); r = o[:, 0:1] * (1 + ripple * np.cos(a * ripples))[None]
        P = r[..., None] * dr[None] + o[:, 1][:, None, None] * up; N = nn[:, 0][:, None, None] * dr[None] + nn[:, 1][:, None, None] * up; U = np.stack(np.broadcast_arrays((np.arange(sides + 1) / sides)[None], np.linspace(0, .999, len(o))[:, None]), -1); return self.grid(P, N, U)
    def ball(self, c, rad, sides, rings=None, a=0., b=1.):
        rings = rings or max(3, sides // 2); rad = np.asarray(rad, float) * np.ones(3); t = lerp(a, b, np.linspace(0, 1, rings + 1)) * math.pi - math.pi / 2; s = np.arange(sides + 1) * 2 * math.pi / sides
        D = np.stack([np.cos(t)[:, None] * np.cos(s), np.repeat(np.sin(t)[:, None], sides + 1, 1), np.cos(t)[:, None] * np.sin(s)], -1); U = np.stack(np.broadcast_arrays((np.arange(sides + 1) / sides)[None], np.linspace(0, 1, rings + 1)[:, None]), -1); return self.grid(np.asarray(c, float) + D * rad, D / rad, U)
    def tube(self, path, radii, sides, caps=False):
        path = np.asarray(path, float); radii = np.broadcast_to(radii, len(path)); P, N = [], []; side = None
        for i in range(len(path)):
            al = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]; al = al / np.linalg.norm(al)
            if side is None: side = np.cross(al, (1, 0, 0) if abs(al[1]) > .9 else (0, 1, 0))
            side = side - al * (side @ al); side /= np.linalg.norm(side); a = np.arange(sides + 1) * 2 * math.pi / sides; n = np.cos(a)[:, None] * side + np.sin(a)[:, None] * np.cross(al, side); N.append(n); P.append(path[i] + n * radii[i])
        self.grid(np.array(P), np.array(N), np.zeros((len(path), sides + 1, 2)), True); return self
    def sheet(self, cols, rows, f):
        u, v = np.meshgrid(np.linspace(0, 1, cols + 1), np.linspace(0, 1, rows + 1)); P = f(u, v); e = .002; iu, iv = np.clip(u, .03, .97), np.clip(v, .03, .97)
        n = np.cross(f(iu, iv + e) - f(iu, iv - e), f(iu + e, iv) - f(iu - e, iv)); return self.grid(P, n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12), np.stack([u, v], -1))
    def box(self, c, size):
        m = unity.builtin(10202); self.add(m.pos * np.asarray(size) + np.asarray(c), m.nrm, m.uv, m.parts[0]); return self
    def part(self, material, web=False, painted=False):
        """one glb part, turned into web coordinates (unless the points are already)"""
        p, n, t = np.concatenate(self.p), np.concatenate(self.n), np.concatenate(self.t)
        if not web: p, n, t = unity.to_web(p), unity.to_web(n), t[:, ::-1]
        # points nobody uses, and equal points, are not stored
        uv, c = np.concatenate(self.uv), np.concatenate(self.c).astype(float); used, inv = np.unique(np.hstack([np.round(p, 4), np.round(n, 2), np.round(uv, 4), np.round(c, 3)])[t.ravel()], axis=0, return_inverse=True)
        assert np.isfinite(used).all(), material
        return dict(material=material, pos=used[:, :3], nrm=used[:, 3:6], uv=used[:, 6:8] if painted or material == 'x' else None, col=used[:, 8:12], idx=inv.reshape(-1, 3))
    @property
    def tris(self): return sum(len(t) for t in self.t)

def rot(axis, deg):
    """Unity's Quaternion.AngleAxis as a matrix"""
    a = np.asarray(axis, float) / np.linalg.norm(axis); s = math.sin(math.radians(deg) / 2); return unity.quat_matrix((*(a * s), math.cos(math.radians(deg) / 2)))
def euler(x, y, z): return rot((0, 1, 0), y) @ rot((1, 0, 0), x) @ rot((0, 0, 1), z)

def cluster(pos, nrm, uv, tri, cell):
    """fewer points: all in one little cube (looking the same way) become one"""
    key = np.hstack([np.round(pos / cell), np.sign(np.round(nrm * .8))]).astype(int); _, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True); inv = inv.ravel()
    avg = lambda a: np.stack([np.bincount(inv, a[:, k]) / cnt for k in range(a.shape[1])], 1); t = inv[tri]; t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    n = avg(nrm); return avg(pos), n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), avg(uv), t

CAP, SILVER = (*srgb2lin((.85, .68, .36)), 0), (*srgb2lin((.82, .84, .88)), 0)   # alpha 0: keeps its own colour, 1: takes the instance's
def ornament(kind, fine):
    lab = Lab(); drop = .45; g = (1, 1, 1, 1); lab.tint = CAP
    if fine: lab.tube([(0, 0, 0), (0, -drop, 0)], .02, 3)
    lab.at((0, -drop, 0)).lathe([(.23, -.24), (.22, -.06), (.16, 0), (0, .01)] if fine else [(.22, -.24), (.18, 0), (0, .01)], 14 if fine else 5, .05 if fine else 0, 7); lab.tint = g
    if kind == 'Icicle':
        k = 20 if fine else 6; t = np.linspace(0, 1, k); lab.at((0, -drop - .15, 0)).lathe(np.stack([lerp(.02, .36, t ** .8) * (1 + (.13 if fine else 0) * np.sin(t * 46)) * np.where(t > .96, .6, 1), -3.6 * (1 - t)], 1), 10 if fine else 5)
    elif kind == 'Cone':
        wide = lambda t: .72 * np.sin(math.pi * lerp(.02, .93, t ** .75)) ** .8 * .85
        k = 12 if fine else 6; t = np.linspace(0, 1, k); lab.at((0, -drop - .15, 0)).lathe(np.stack([wide(t), -2.1 * (1 - t)], 1), 12 if fine else 6)
        if fine:
            for row in range(8):
                for i in range(9):
                    s = (row + .8) / 8.6; a = (i + row % 2 * .5) * 40; r = wide(s); lab.at(np.array([0, -(drop + .15 + 2.1 * (1 - s)), 0]) + rot((0, 1, 0), a) @ (0, 0, r * .95), euler(-20, a, 0)).ball((0, 0, 0), (.24, .2, .12), 5, 3)
    else:
        lab.at((0, -drop - 1.12, 0)).ball((0, 0, 0), 1, 24 if fine else 9, 14 if fine else 5)
        if kind == 'Searchlight':
            lab.tint = SILVER; o = [(0, .02), (.18, .06), (.2, .12), (.38, .17), (.4, .23), (.58, .27), (.62, .33), (.78, .12)] if fine else [(0, .04), (.62, .33), (.78, .12)]
            lab.at((0, -drop - 1.12, .62), rot((1, 0, 0), 90)).lathe([(x, y + .04) for x, y in o][::-1], 16 if fine else 7, .02 if fine else 0, 12)
    return lab

def prickles(fine):
    lab = Lab(); rng = np.random.default_rng(7); n = 300 if fine else 80; root, tip = np.array((.2, .03, .025, 1)), np.array((1, .2, .12, 1)); P, N, C, T = [], [], [], []
    for i in range(n):
        y = -.75 + 1.5 * (i + .5) / n; a = i * 2.39996; o = np.array((math.cos(a), 0, math.sin(a))); d = o + np.array((0, 1, 0)) * (lerp(.15, 1.3, (y + .75) / 1.5) + rng.uniform() * .25); d /= np.linalg.norm(d); f = np.array((0, y * .8, 0)) + o * .05
        s = np.cross(d, o + (0, .01, 0)); s = s / np.linalg.norm(s) * (.042 if fine else .085); k = len(P); P += [f - s, f + s, f + d * (.5 + .2 * rng.uniform())]; N += [o] * 3; C += [root, root, tip]; T.append((k, k + 1, k + 2))
    lab.patch = 'white'; lab.add(P, N, np.zeros((len(P), 2)), T, np.array(C)); lab.tint = (.32, .09, .05, 1); lab.ball((0, 0, 0), (.09, .95, .09), 8 if fine else 4, 5 if fine else 3); return lab

def pinecone():
    lab = Lab(); amber = (*srgb2lin((.62, .42, .18)), .25); lab.tint = tuple(np.array(amber) * (.5, .5, .5, 1)); wide = lambda t: .44 * np.sin(math.pi * lerp(.05, .97, t ** 1.25)) ** .75; t = np.linspace(0, 1, 8); lab.lathe(np.stack([wide(t) * .72, lerp(-.95, .95, t)], 1), 9); lab.tint = amber
    for i in range(80):
        s = (i + .5) / 80; a = i * 137.508; q = rot((0, 1, 0), a); lab.at(q @ (0, 0, wide(s) * .8) + (0, lerp(-.9, .86, s), 0), q @ rot((1, 0, 0), -32)).ball((0, 0, 0), np.array((.15, .04, .18)) * lerp(1.1, .55, s), 5, 3)
    return lab

# ---------------------------------------------------------------- the fir's own boughs
def outline(y): return np.interp(y, [4, 9, 14, 19, 30, 60, 100, 135, 143, 149], [31, 36.5, 40.5, 41.5, 38, 30.2, 20, 10.6, 7.2, 3.6])   # radius of the grown tree at a height
def bough_line(b, t):
    """points of a bough: out from the trunk, a little up, down under its weight, the tip up again toward the light"""
    x, y, z, az, L, rise, droop, lift, turn = b[:9]; t = np.asarray(t, float); a = az + turn * t * t; r = 1.45 + (L - 1.45) * t
    return np.stack([np.cos(a) * r, y + L * (rise * t - droop * t * t + lift * t ** 3), np.sin(a) * r], -1)
class Air:
    """the air a climber needs over the branches and the tinsel"""
    def __init__(self, new=None):   # new: True only the branches of our own, False only the game's, None all
        c = json.load(open(os.path.join(WEB, 'data', 'colliders.json'))); ours = [n[1] for n in NEW_BRANCHES]; q = [k for k in c['capsules'] if k['tag'] in ('Branch', 'Tinsel')]; mine = lambda k: k in c['capsules'][-len(ours):] and k['a'][1] in ours; q = [k for k in q if new is None or mine(k) == new]; self.a, self.b, self.r = np.array([k['a'] for k in q]), np.array([k['b'] for k in q]), np.array([k['r'] for k in q])
        self.balls = np.array([s['c'] for s in c['spheres']])
    def taken(self, p, side=1.5, low=-.75, high=2.75):
        p = np.atleast_2d(p); d = self.b - self.a; f = np.clip(((p[:, None] - self.a)[..., [0, 2]] * d[:, [0, 2]]).sum(-1) / (d[:, [0, 2]] ** 2).sum(-1), 0, 1); q = self.a + d * f[..., None]
        wide = np.hypot(p[:, None, 0] - q[..., 0], p[:, None, 2] - q[..., 2]); h = p[:, None, 1] - q[..., 1] - self.r; ball = np.linalg.norm(p[:, None] - self.balls[None], axis=-1).min(1) < 3.4 + side * .4
        return ((wide < side + self.r) & (h > low) & (h < high)).any(1) | ball
def make_boughs(air):
    """whorls of boughs from 10 to 146 up, smaller ones between; rows: root xyz, azimuth, reach, rise, droop, lift, turn, seed, order (0 whorl, 1 between), far (1: only there while the camera is far away)"""
    R = np.random.default_rng(1968); out = []; y = 12.2; spin = 0; T = np.linspace(0, 1, 13); lost = 0
    def bough(y, az, k, order):
        nonlocal lost
        up = min(1, max(0, (y - 12) / 132)); rise, droop, lift = lerp(.13, .92, up ** 1.55) + R.uniform(-.05, .06), lerp(.44, .3, up) * R.uniform(.88, 1.15), lerp(.17, .08, up) * R.uniform(.7, 1.3); L = float(outline(y)) * k
        for _ in range(4): L = float(outline(y + L * (rise - droop + lift))) * k
        L *= 1 + .1 * (2 * float(perlin(math.cos(az) * 1.7 + 9, y * .045 + math.sin(az) * 1.7 + 4)) - 1); a = math.degrees(az) % 360; gifts = a < 62 or a > 296
        side = abs((math.degrees(az) - 28 + 180) % 360 - 180); open_ = np.interp(side, [84, 108], [1, 0])   # the side of the gifts and the garland's button, where the room looks at the tree from: the skirt is lifted there
        if open_ and y < 26:
            y = max(y, lerp(y, 14.6, open_)); rise = max(rise, lerp(rise, .2, open_))
            for _ in range(5): L = min(L, lerp(L, max(15., 22.5 + (y + L * (rise - droop + lift) - 12) * 2.1), open_))
        if gifts and y < 26: rise = max(rise, .17); y = max(y, 14.4); lowest = 11.6
        else: lowest = lerp(6.2, 11.6, open_)
        t = L * (rise - droop + lift)
        if y + t < lowest: rise += (lowest - y - t) / L
        for dy in (0, -.8, .8, -1.5, 1.4):
            for da in (0, 6, -6, 12, -12, 18, -18, 25, -25):
                b = [math.cos(az) * 1.45, y + dy, math.sin(az) * 1.45, az + math.radians(da), L, rise, droop, lift, R.uniform(-.09, .09), R.integers(1, 1e6), order, 0]; b[0], b[2] = math.cos(b[3]) * 1.45, math.sin(b[3]) * 1.45
                if not (gifts and y + dy < 14) and not air.taken(bough_line(b, T)[1:]).any(): out.append(b); return
        lost += 1; b[3] = az; b[1] = y; b[0], b[2] = math.cos(az) * 1.45, math.sin(az) * 1.45; b[11] = 1; out.append(b)
    while y < 146.5:
        up = (y - 12) / 134; gap = lerp(4.7, 2.5, up ** .8); n = int(round(lerp(9.4, 6.2, up))); spin += 2.39996
        for i in range(n): bough(y + R.uniform(-.55, .55), spin + (i + R.uniform(-.17, .17)) * 2 * math.pi / n, R.uniform(.93, 1.06), 0)
        m = int(round(lerp(6.4, 4, up)))
        for i in range(m): bough(y + gap * .5 + R.uniform(-.6, .6), spin + 1.1 + (i + R.uniform(-.25, .25)) * 2 * math.pi / m, R.uniform(.55, .84), 1)
        y += gap
    # the way he climbs leaves a thin spiral open: from afar small boughs close it
    more = 0
    for y in np.arange(78, 142, 3.1):
        a = np.sort([(b[3] % (2 * math.pi)) for b in out if abs(b[1] - y) < 2.7]); g = np.diff(np.append(a, a[0] + 2 * math.pi)); wide = math.radians(np.interp(y, [78, 140], [33, 42]))
        for k in np.where(g > wide)[0]:
            for j in range(int(g[k] // wide)):
                az = a[k] + g[k] * (j + 1) / (int(g[k] // wide) + 1); up = (y - 12) / 132; L = float(outline(y)) * R.uniform(.78, .98); out.append([math.cos(az) * 1.45, y + R.uniform(-.8, .8), math.sin(az) * 1.45, az, L, lerp(.13, .92, up ** 1.55), lerp(.44, .3, up), .12, R.uniform(-.09, .09), R.integers(1, 1e6), 1, 1]); more += 1
    print('closing the spiral', more)
    b = np.array(out); print('boughs', len(b), 'only from afar', lost, 'length', round(float(b[:, 4].sum()))); return b
def make_way(boughs):
    """the branches of our own came later: a bough in their way moves a little; where there is no room it is only there from afar. All others stay as they are"""
    old, new = Air(False), Air(True); T = np.linspace(0, 1, 13)[1:]; moved = away = 0
    for b in boughs:
        if b[11] or not new.taken(bough_line(b, T)).any(): continue
        best = None
        for dy in (0, -.8, .8, -1.5, 1.4, -2.2, 2.2):
            for da in (0, 6, -6, 12, -12, 18, -18, 25, -25):
                c = b.copy(); c[1] += dy; c[3] += math.radians(da); c[0], c[2] = math.cos(c[3]) * 1.45, math.sin(c[3]) * 1.45; far = abs(dy) * 5 + abs(da)
                if (best is None or far < best[0]) and not old.taken(bough_line(c, T)).any() and not new.taken(bough_line(c, T)).any(): best = (far, c)
        if best: b[:] = best[1]; moved += 1
        else: b[11] = 1; away += 1
    print('boughs that make way: moved', moved, 'only from afar', away); return boughs
def spread(R, boughs, n, lo, hi, dist, fits, tries=26, order=None):
    """n places on the boughs, as even as possible over the outline: (bough number, t, point)"""
    out = []; P = np.zeros((0, 3)); w = boughs[:, 4] ** 1.5 * (boughs[:, 10] == 0 if order == 0 else 1); w = w / w.sum()
    for _ in range(n):
        best = None
        for _ in range(tries):
            i = R.choice(len(boughs), p=w); t = R.uniform(lo, hi); p = bough_line(boughs[i], [t])[0]
            if not fits(p, i, t): continue
            d = 99 if not len(P) else np.linalg.norm(P - p, axis=1).min() / dist(p[1])
            if best is None or d > best[0]: best = (d, i, t, p)
        if best and best[0] > .75: out.append(best[1:]); P = np.vstack([P, best[3]])
    return out

def make_glb():
    s = unity.Scene(); M = unity.materials(); g = Glb(); lists = {}
    def raw(name, a): a = np.asarray(a, '<f4'); lists[name] = [g._view(a), int(a.shape[0]), int(a.shape[1])]
    # ---- trunk and cable
    R, H = 1.8, 150.
    def out(a, y): c, d = np.cos(a), np.sin(a); return R - .1 + (perlin(c * 2.6 + 20, y * .35 + d * 2.6) + .5 * perlin(c * 6 + 50, y * 1.1 + d * 6)) * .14 + .9 * np.exp(-y * .9)
    A = 20; ys = np.concatenate([[0, .25, .6, 1.1, 1.8, 2.8], np.linspace(4.2, H, 60)]); a = (np.arange(A + 1) % A) * 2 * math.pi / A; Y, AA = np.meshgrid(ys, a, indexing='ij'); r = out(AA, Y); P = np.stack([np.cos(AA) * r, Y, np.sin(AA) * r], -1); e = .02
    slope = (out(AA, Y + e) - out(AA, np.maximum(Y - e, 0))) / (e + np.minimum(Y, e)); turn = (out(AA + e, Y) - out(AA - e, Y)) / (2 * e) / r; er = np.stack([np.cos(AA), 0 * AA, np.sin(AA)], -1); et = np.stack([-np.sin(AA), 0 * AA, np.cos(AA)], -1)
    N = er - turn[..., None] * et - slope[..., None] * np.array([0, 1, 0]); tile = R * 2 * math.pi / 3; U = np.stack([np.repeat((np.arange(A + 1) * 3 / A)[None], len(ys), 0), Y / tile], -1)
    lab = Lab(); lab.patch = None; lab.tint = (1, 1, 1, 1); lab.grid(P, N, U); lab.uv[-1] = U.reshape(-1, 2); t = lab.part('Tree_Bark', painted=True); g.node('Trunk', g.mesh('Trunk', [t])); print('trunk', lab.tris)
    toys, cotton = Lab(), Lab(); web = lambda lab, m: None
    steps = int(131 / 7.5 * 12); y = .4 + 130.6 * np.arange(steps + 1) / steps; a = y / 7.5 * 2 * math.pi + 3.9; r = out(a, y) + .05; cable = Lab(); cable.tint = (*srgb2lin((.03, .1, .05)), 0); cable.tube(np.stack([np.cos(a) * r, y, np.sin(a) * r], 1), .07, 4)
    # ---- cotton wool: the heap on the floor and the cap on the sawn top
    cotton.tint = (1, 1, 1, 0)
    def heap(u, v):
        a = -u * math.pi * 2; c, d = np.cos(a), np.sin(a); r = lerp(1.7, 5.2 + 1.6 * perlin(c * 1.3 + 5, d * 1.3 + 5), v); return np.stack([c * r, (1 - v) ** 2 * 1.2 + perlin(c * r * .9 + 30, d * r * .9 + 30) * .75 * np.sqrt(np.clip((1 - v) * 3, 0, 1)) - .02, d * r], -1)
    def cap(u, v):
        a = -u * math.pi * 2; c, d = np.cos(a), np.sin(a); L = lambda x, z, o, f: perlin(x * o + f, z * o + f); edge = R + .2 + .26 * L(c, d, 1.7, 9); hang = .35 + .75 * L(c, d, 2.3, 40); fl = .62; r = edge * np.minimum(v, fl) / fl; soft = np.clip((v / fl - .5) * 2, 0, 1)
        top = H + .05 + .07 * L(c * r, d * r, 1.9, 20) + .2 * soft * (.4 + L(c, d, 3.1, 60)) * (1 - soft ** 6 * .5); down = np.clip((v - fl) / (1 - fl), 0, 1); wide = edge + .13 * np.sin(down * math.pi) - .2 * down * down
        return np.where((v < fl)[..., None], np.stack([c * r, top, d * r], -1), np.stack([c * wide, H + .14 - down * hang, d * wide], -1))
    cotton.sheet(40, 9, heap); cotton.sheet(32, 13, cap); g.node('Cotton', g.mesh('Cotton', [cotton.part('Tree_Cotton')])); print('cotton', cotton.tris)
    # ---- the branches he climbs: root, direction, length, prickly, seed
    br = sorted([n for n in s.nodes if n.comp('BranchBend') is not None and n.active], key=lambda n: (n.pos()[1], n.name)); rows, tufts = [], []; names = []
    for n in br:
        ax = n.matrix[:3, 1]; L = np.linalg.norm(ax) * 2; ax = ax * 2 / L; look = next(c for c in n.children if c.name == 'Bark').comp('BranchLook'); rows.append([*(n.pos() - ax * L / 2), *ax, L, unity.num('prickly', look), unity.num('seed', look)]); names.append(n.name)
        for c in n.children:
            if c.name == 'Needles': t, q, sc = decompose(c.matrix); tufts.append([*t, *q, *sc])
    like = next(i for i, n in enumerate(names) if n == 'Branch_16'); x = np.array(rows[like]); t = np.array(min(tufts, key=lambda t: np.linalg.norm(np.array(t[:3]) - x[:3] - x[3:6] * x[6])))   # ours: the same needles and tuft, turned to their side
    for name, y, az, L, seed in NEW_BRANCHES:
        root, d = new_branch(y, az); turn = math.atan2(d[0], d[2]) - math.atan2(x[3], x[5]); w, q = math.cos(turn / 2), math.sin(turn / 2); a, b, c, e = t[3:7]
        rows.append([*root, *d, L, x[7], seed]); tufts.append([*(root + d * (L - (x[6] - (t[:3] - x[:3]) @ x[3:6]))), w * a + q * c, w * b + q * e, w * c - q * a, w * e - q * b, *t[7:]])
    raw('branches', rows); raw('tufts', tufts)
    # ---- the crown: our own boughs all round the trunk, and the game's young shoots round the cut top: from, direction, length, droop, foil, kind (2 = top)
    boughs = make_way(make_boughs(Air(False))); air = Air(); raw('boughs', boughs); raw('air', np.vstack([np.hstack([air.a, air.b, air.r[:, None]]), np.hstack([air.balls, air.balls, np.full((len(air.balls), 1), 3.)])])); twigs = []
    for n in s.all('TreeFoliage'):
        if not n.active or '/Top' not in n.path: continue
        t = n.comp('TreeFoliage')
        for e in re.split(r'\n  - from', t[t.index('twigs:'):])[1:]:
            e = 'from' + e; twigs.append([*unity.to_web(unity.vec('from', e)), *unity.to_web(unity.vec('direction', e)), unity.num('length', e), unity.num('droop', e), unity.num('foil', e), 2])
    twigs = np.array(sorted(twigs, key=lambda t: t[1])); raw('twigs', twigs); print('twigs of the top', len(twigs))
    # ---- glass ornaments: position, yaw, scale, shape, colour, far. They hang from the boughs, half inside the green, evenly over the whole outline.
    shapes = ['Ball', 'Searchlight', 'Icicle', 'Cone']; inst = []; R = np.random.default_rng(12); toys_at = np.array([n.pos() for n in s.nodes if n.active and (n.path.split('/')[0] in ('Kosmonavt', 'Yaltiroq', 'Bauble_00') or n.path.startswith(('Tree/Soat', 'Tree/Candies/')) or n.path.startswith('Memory_'))])
    size = lambda y: float(np.interp(y, [8, 60, 110, 146], [2.25, 1.75, 1.25, .85]))
    def hangs(p, i, t): z = size(p[1]); return 11.5 < p[1] < 143 and not air.taken(p - (0, z * 1.4, 0), side=1.1 + z, low=-1.2 * z, high=2.9 + z).any() and np.linalg.norm(toys_at - p, axis=1).min() > 3.4 + z and not (p[1] < 17 and p[0] > 4 and abs(p[2]) < 16)
    for k, (i, t, p) in enumerate(spread(R, boughs, 160, .62, 1., lambda y: 2.8 * size(y), hangs)):
        z = size(p[1]) * R.uniform(.82, 1.14); kind = int(R.choice(4, p=[.6, .16, .13, .11])); inst.append([p[0], p[1] - .25 * z, p[2], R.uniform(0, 6.28), z * (1, .95, .85, .9)[kind], kind, (0, 1, 0, 2, 1, 4, 3, 0, 5, 1)[k % 10], boughs[i][11]])
    raw('ornaments', inst); print('ornaments', len(inst))
    for k in shapes:
        for fine in (1, 0): lab = ornament(k, fine); g.node(f'{k}_{"near" if fine else "far"}', g.mesh(f'{k}_{fine}', [lab.part('Tree_Glass')])); print(k, fine, lab.tris)
    colours = [hexof(c) for c in ((.72, .05, .07), (.9, .62, .2), (.08, .2, .62), (.06, .42, .2), (.82, .84, .88), (.45, .12, .5))]
    # ---- bulbs: the garland on the branches, more on the twigs, and the title's strings on the long boughs (only there together with them)
    warm, tints = (1, .72, .35), ((1, .62, .2), (1, .13, .06), (.1, .75, .2), (.14, .32, 1)); bulbs = []; rows = []; rng = np.random.default_rng(29)
    def light(p, up, c, st, far, size=1.): (far or bulbs.append(dict(p=[round(float(x), 2) for x in p], c=hexof(c), s=int(st), r=round(.62 * size * float(np.interp(p[1], [60, 85], [1, .6])), 2), up=[round(float(x), 2) for x in up]))); rows.append([*p, *srgb2lin(c), st, far])
    for n in s.nodes:
        t = n.comp('GarlandBulb')
        if t and n.active: ball = next(c for c in n.children if c.name == 'Glass'); up = ball.matrix[:3, 1]; light(ball.pos(), up / np.linalg.norm(up), warm, int(re.search(r'\bstring\w*: (\d)', t, re.I).group(1)) if re.search(r'\bstring\w*: (\d)', t, re.I) else len(rows) % 2, 0)
    garland = len(rows); busy = np.array([[r[0], r[1] - 1.5 * r[4], r[2], r[4]] for r in inst]); free = lambda p: (np.linalg.norm(busy[:, :3] - p, axis=1) - busy[:, 3]).min() > .8
    lit = np.array([r[:3] for r in rows]); there = lambda p, d: np.linalg.norm(lit - p, axis=1).min() > d
    # deep inside, for whoever climbs: real little lamps (bulbs.json); on the outline: only seen from some way off, drawn by tree.js
    for k, (i, t, p) in enumerate(spread(R, boughs, 74, .16, .5, lambda y: 7., lambda p, i, t: p[1] < 92 and boughs[i][11] == 0 and free(p) and there(p, 5) and not air.taken(p, side=1.6).any())): light(p + (0, .5, 0), (0, 1, 0), tints[0 if k % 2 else 1 + k // 2 % 3], len(rows) % 2, 0, .62)
    near = len(rows)
    for k, (i, t, p) in enumerate(spread(R, boughs, 215, .6, 1., lambda y: float(np.interp(y, [10, 60, 140], [6., 5.2, 4.4])), lambda p, i, t: free(p) and there(p, 3.5 if p[1] > 80 else 2) and not (p[1] < 13 and p[0] > 4 and abs(p[2]) < 16))): light(p + (0, .55, 0), (0, 1, 0), tints[(0, 1, 0, 2, 0, 3, 1, 0, 2, 3)[k % 10]], len(rows) % 2, 1, 1.)
    raw('bulbs', rows); print('bulbs above 80:', sum(r[1] > 80 for r in rows)); json.dump(bulbs, open(os.path.join(WEB, 'data', 'bulbs.json'), 'w'), separators=(',', ':')); print('bulbs: garland', garland, 'inside', near - garland, 'outline', len(rows) - near)
    for fine in (1, 0): lab = prickles(fine); g.node('Prickles_near' if fine else 'Prickles_far', g.mesh(f'Prickles_{fine}', [lab.part('Tree_Prickles')])); print('prickles', lab.tris)
    # ---- toys with a part in the game, all in one shape
    T, F, counts = Lab(), Lab(), {}   # F: faces and other fine things, only drawn from near
    def tint(name): m = M[name]; c = m['c'].get('_BaseColor', (1, 1, 1, 1)); return (*srgb2lin(c[:3]), m['f'].get('_Metallic', 0))
    def bake(n, cell=None, mesh=None, mats=None, T=T):
        m = mesh or unity.node_mesh(n); mats = mats or unity.node_materials(n)[1]; T.at(); T.m = n.matrix.copy()
        for tri, mat in zip(m.parts, mats):
            if not len(tri): continue
            T.tint = tint(mat); T.patch = {'GB_Yaltiroq': 'yaltiroq', 'RM_CandyPaper': 'candy'}.get(mat, 'white')
            if T.patch != 'white': T.tint = (1, 1, 1, T.tint[3])
            u, inv = np.unique(tri, return_inverse=True); p, nn, uv, t = m.pos[u], m.nrm[u], m.uv[u], inv.reshape(-1, 3)
            if cell: p, nn, uv, t = cluster(p, nn, uv, t, cell)
            T.add(p, nn, uv, t)
        T.patch = 'white'
    def small(lab, mat):   # a regenerated shape in Unity's coordinates -> Mesh in web coordinates
        q = lab.part('x'); return unity.Mesh(q['pos'], q['nrm'], np.stack([q['uv'][:, 0] * 0, q['uv'][:, 1] * 0], 1), [q['idx']])
    simple = {}
    lab = Lab(); lab.patch = None; flare = np.array([(.14, -.5), (.12, -.3), (.34, .12), (.62, .45)]); lab.lathe(flare, 18, .2, 9); lab.lathe(flare[::-1], 18, .2, 9); simple['CandyTwist'] = small(lab, 0)
    done = 0
    for n in s.nodes:
        top = n.path.split('/')[0]
        if not n.active or unity.node_mesh(n) is None or not (unity.node_materials(n) or (0,))[0]: continue
        if not (top in ('Kosmonavt', 'Yaltiroq', 'Bauble_00') or n.path.startswith(('Tree/Soat/', 'Tree/Candies/', 'Tree/Star/Socket', 'Tree/Star/Stem')) or (n.name == 'Wire' and '/Bulb_' in n.path) or (top.startswith('Memory_') and n.name == 'Clip')): continue
        name = unity.node_mesh(n).name; b = T.tris + F.tris
        if name == 'Cylinder': bake(n, T=F if n.name == 'Wire' else T, mesh=unity.builtin(10206, 18 if n.name in ('Rim', 'FrontFace', 'BackFace') else 5))
        elif name == 'Sphere': bake(n, mesh=unity.builtin(10207, 32 if n.name == 'Ball' and top == 'Bauble_00' else 18))
        elif name in simple: bake(n, mesh=simple[name])
        else: bake(n, dict(CandyTwist=.11, Kosmonavt=.075, FaceEye=.27, FaceCheek=.45, FaceSmile=.2, FaceBrow=.24, SoatTrim=.085, SoatBells=.1, BaubleCrown=.17, OrnamentCap=.11, CandyBody=.2, StarSocket=.13, BulbSocket=.16).get(name), T=F if name.startswith('Face') or name in ('Cube', 'SoatTrim', 'SoatBells') else T)
        done += 1; counts[name] = counts.get(name, 0) + T.tris + F.tris - b
    # the cable goes with them
    q = cable.part('x'); T.at(); T.patch = 'white'; b = T.tris; T.add(q['pos'], q['nrm'], q['uv'], q['idx'], q['col'])
    g.node('Toys', g.mesh('Toys', [T.part('Tree_Toys', web=True, painted=True)])); g.node('Faces', g.mesh('Faces', [F.part('Tree_Toys', web=True, painted=True)]), extras=dict(group='near', range=45)); print('toys', done, T.tris, F.tris, counts)
    cones = []
    for n in s.nodes:
        if n.name == 'Glass' and n.path.startswith('Memory_') and n.active: t, q, sc = decompose(n.matrix); cones.append([*t, *q, *sc])
    raw('cones', cones); lab = pinecone(); g.node('Pinecone', g.mesh('Pinecone', [lab.part('Tree_Toys', painted=True)])); print('cones', len(cones), lab.tris)
    # ---- the star, by itself: it turns toward whoever looks and glows
    n = s.find('Tree/Star/Body'); m = unity.node_mesh(n); S = Lab(); col = m.col if m.col is not None else np.ones((len(m.pos), 4)); u, inv = np.unique(m.parts[0], return_inverse=True); c = col[u].astype(float).copy(); c[:, 3] = 0
    S.add(m.pos[u], m.nrm[u], m.uv[u], inv.reshape(-1, 3), c); u, inv = np.unique(m.parts[1], return_inverse=True); p, nn, uv, t = cluster(m.pos[u], m.nrm[u], m.uv[u], inv.reshape(-1, 3), .055); S.tint = (*srgb2lin((.83, .62, .3)), 1); S.add(p, nn, uv, t)
    g.node('Star', g.mesh('Star', [S.part('Tree_Star', web=True)])); print('star', S.tris)
    g.node('Lists', extras=dict(lists=lists, colours=colours, cells={k: dict(at=v['at'], wide=v['wide'], x0=v['x0'], x1=v['x1'], tall=v['wide'] * CH / CW, **{q: v[q] for q in ('twigs', 'hull') if q in v}) for k, v in CELLS.items()}, atlas=[SIZE, CW, CH], patch=PATCH, names=names, stations=STATIONS, outline=[round(float(outline(y)), 2) for y in range(0, 160, 5)]))
    g.save(os.path.join(WEB, 'data', 'tree.glb'))
    mats = {
        'Tree_Bark': dict(kind='std', color='#ffffff', map='tex/tree_bark.webp', normalMap='tex/tree_bark_n.webp', normalScale=1, roughness=.86, metalness=0, vertexColors=True, castShadow=True, receiveShadow=True),
        'Tree_Needles': dict(kind='leaf', color='#ffffff', map='tex/tree_atlas.webp', alphaTest=.45, roughness=.62, metalness=0, doubleSide=True, castShadow=True, receiveShadow=True),
        'Tree_NeedlesNear': dict(kind='leaf', color='#ffffff', roughness=.55, metalness=0, doubleSide=True, vertexColors=True, receiveShadow=True),
        'Tree_NeedlesFar': dict(kind='leaf', color='#ffffff', map='tex/tree_atlas.webp', alphaTest=.45, roughness=.7, metalness=0, doubleSide=True, castShadow=True, receiveShadow=True),
        'Tree_NeedlesMid': dict(kind='leaf', color='#ffffff', map='tex/tree_atlas.webp', alphaTest=.45, roughness=.7, metalness=0, doubleSide=True, receiveShadow=True),
        'Tree_NeedlesBranch': dict(kind='leaf', color='#ffffff', roughness=.55, metalness=0, doubleSide=True, vertexColors=True, receiveShadow=True),
        'Tree_BarkFar': dict(kind='std', color='#ffffff', map='tex/tree_bark.webp', roughness=.9, metalness=0, vertexColors=True),
        'Tree_Prickles': dict(kind='std', color='#ffffff', roughness=.5, metalness=0, doubleSide=True, vertexColors=True, receiveShadow=True),
        'Tree_Cotton': dict(kind='std', color='#ffffff', roughness=.95, metalness=0, emissive='#242220', emissiveIntensity=1, doubleSide=True, castShadow=False, receiveShadow=True),
        'Tree_Foil': dict(kind='std', color='#ebedf5', roughness=.2, metalness=1, doubleSide=True),
        'Tree_Glass': dict(kind='std', color='#ffffff', roughness=.09, metalness=.88, vertexColors=True, castShadow=True),
        'Tree_Toys': dict(kind='std', color='#ffffff', map='tex/tree_atlas.webp', roughness=.2, metalness=1, vertexColors=True, castShadow=True, receiveShadow=True),
        'Tree_Star': dict(kind='std', color='#ffffff', roughness=.2, metalness=1, vertexColors=True)}
    json.dump(mats, open(os.path.join(WEB, 'data', 'materials.tree.json'), 'w'), indent=1)

if __name__ == '__main__':
    what = sys.argv[1:] or ['tex', 'glb']
    im = make_atlas()   # always: the page needs the list of the sprays it has painted
    if 'tex' in what: make_bark()
    if 'glb' in what: make_glb()
