"""The room's textures and web/data/materials.json, from the game's own pictures and .mat files.  python3 tools/room_tex.py"""
import json, os, warnings
import numpy as np
from PIL import Image
import unity

warnings.filterwarnings('ignore', category=DeprecationWarning)
SRC = os.path.join(unity.P, 'Art', 'Textures'); OUT = os.path.join(unity.WEB, 'tex')
lin = lambda c: np.where(np.asarray(c) <= .04045, np.asarray(c) / 12.92, ((np.asarray(c) + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(np.asarray(c) <= .0031308, np.asarray(c) * 12.92, 1.055 * np.maximum(np.asarray(c), 1e-9) ** (1 / 2.4) - .055)
hexa = lambda c: '#' + ''.join(f'{int(round(min(max(float(x), 0), 1) * 255)):02x}' for x in c[:3])

def picture(name, size=None):
    im = Image.open(os.path.join(SRC, name + '.png')); im = im.convert('RGBA' if im.mode == 'RGBA' else 'RGB')
    if size and im.size != size:   # shrink in linear light, so that small bright patterns keep their brightness
        a = np.asarray(im, float) / 255; ch = [Image.fromarray((lin(a[..., i]) if i < 3 else a[..., i]).astype(np.float32), 'F').resize(size, Image.LANCZOS) for i in range(a.shape[2])]
        a = np.stack([np.clip(np.asarray(c), 0, 1) for c in ch], -1); a[..., :3] = srgb(a[..., :3]); im = Image.fromarray(np.round(a * 255).clip(0, 255).astype('u1'), im.mode)
    return im
def save(im, name, q=80): p = os.path.join(OUT, name + '.webp'); im.save(p, 'WEBP', quality=q, method=6); return 'tex/' + name + '.webp'

def bumps(name, size, strength=1.0):
    a = np.asarray(Image.open(os.path.join(SRC, name + '.png')).convert('RGB').resize(size, Image.LANCZOS), float) / 127.5 - 1
    a[..., :2] *= strength; a /= np.linalg.norm(a, axis=-1, keepdims=True); return Image.fromarray(np.round((a + 1) * 127.5).clip(0, 255).astype('u1'), 'RGB')

def with_detail(name, detail, tile, size):
    """base x 2 x detail in linear light, as the game's shader does"""
    w, h = size; a = lin(np.asarray(picture(name).resize((w * 2, h * 2), Image.LANCZOS), float) / 255); d = Image.open(os.path.join(SRC, detail + '.png')).convert('L'); d = lin(np.asarray(d, float) / 255)
    if tile is None: return Image.fromarray(np.round(srgb(np.clip(a * 2 * d.mean(), 0, 1)) * 255).astype('u1'), 'RGB').resize(size, Image.LANCZOS)
    u = (np.arange(w * 2) + .5) / (w * 2) * tile[0] % 1; v = (np.arange(h * 2) + .5) / (h * 2) * tile[1] % 1
    a = a * 2 * d[(v * d.shape[0]).astype(int)][:, (u * d.shape[1]).astype(int), None]; a = a.reshape(h, 2, w, 2, 3).mean((1, 3)); return Image.fromarray(np.round(srgb(np.clip(a, 0, 1)) * 255).astype('u1'), 'RGB')

# ---------------- Yarn and stitches: the game's own patterns, worked out anew with one pixel for every knot or stitch. Few colours and sharp edges: stored without loss they are small.
# surfaces.js draws the knots themselves, so the wool's change of colour and the pile are not in the picture. Never resample these files.
CARPET = dict(red=(.40, .045, .05), dark=(.20, .025, .03), navy=(.035, .045, .11), cream=(.80, .69, .52), orange=(.62, .25, .09), pale=(.80 * .92, .69 * .92, .52 * .92))
def exact(im, name): p = os.path.join(OUT, name + '.webp'); im.save(p, 'WEBP', lossless=True, quality=100, method=6); return 'tex/' + name + '.webp'
def dyed(index, colours, light=1.): return Image.fromarray(np.round(srgb(np.clip(lin(np.array(colours, float)) * light, 0, 1)) * 255).astype('u1')[index][::-1], 'RGB')   # row 0 of index is the bottom, as v
def knots(w, h, half=True): x, y = np.meshgrid(np.arange(w) + .5, np.arange(h) + .5); return (x + (.5 * (np.floor(y) % 2) if half else 0)) / w, y / h                # the middle of each knot; every second row lies half a knot aside

def gilam(w, h, size, cell, border):
    """Stage1GreyboxBuilder.Room.cs, Gilam(): a Bukhara carpet"""
    u, v = knots(w, h); x, y = np.minimum(u, 1) * size[0], v * size[1]; K = {k: i for i, k in enumerate(CARPET)}; c = np.full(x.shape, K['red']); mx, my = np.minimum(x, size[0] - x), np.minimum(y, size[1] - y); t = np.minimum(mx, my) / border; put = lambda where, k: c.__setitem__(where, K[k]); frac = lambda a: a - np.floor(a)
    f = [s - 2 * border for s in size]; n = [np.round(f[i] / cell[i]) for i in (0, 1)]; px, py = (x - border) / f[0] * n[0], (y - border) / f[1] * n[1]; gx, gy = frac(px) - .5, frac(py) - .5
    ax, ay = np.abs(gx), np.abs(gy); gul = np.maximum(np.maximum(ax * 1.08, ay * 1.2), (ax + ay) * .8); small = np.abs(frac(px + .5) - .5) + np.abs(frac(py + .5) - .5); q = gx * gy > 0
    put(gul < .44, 'navy'); put((gul < .41) & q, 'pale'); put((gul < .41) & ~q, 'orange'); put((gul < .31) & q, 'orange'); put((gul < .31) & ~q, 'pale'); put((gul < .31) & (np.abs(ax - ay) < .035), 'navy'); put(gul < .17, 'navy'); put(gul < .14, 'red'); put(gul < .06, 'cream'); put(small < .17, 'navy'); put(small < .13, 'cream'); put(small < .08, 'red')
    put(t < .97, 'navy'); put(t < .87, 'cream'); side = mx < my; L = np.where(side, size[1], size[0]); a = frac(np.where(side, y, x) / (L / np.round(L / (border * .6)))) - .5; d = np.abs(a) + np.abs((t - .585) / .47); m = t < .82
    put(m, 'dark'); put(m & (d < .42), 'cream'); put(m & (d < .36), 'navy'); put(m & (d < .25), 'orange'); put(m & (d < .13), 'cream')
    put(t < .35, 'cream'); m = t < .3; stripe = frac((x + y) / (border * .12)) < .5; put(m & stripe, 'navy'); put(m & ~stripe, 'red'); put(t < .16, 'cream'); put(t < .1, 'dark'); return c
def carpet(w, h, size, cell, border):
    pile = lin(np.asarray(Image.open(os.path.join(SRC, 'Pile.png')).convert('L'), float) / 255).mean() * 2; return dyed(gilam(w, h, size, cell, border), [np.array(c) * .96 for c in CARPET.values()], pile)

def cover(n=208):
    """the armchair's flowers, 26 u"""
    u, v = knots(n, n); c = np.zeros(u.shape, int); leafs = (.22, .2, .08); gold, rust = np.array((.75, .5, .22)), np.array((.6, .22, .12)); colours = [(.36, .09, .08), leafs] + [gold + (rust - gold) * k for k in (.38, .58, .78, .94)] + [(.85, .72, .4)]
    for k in (0, 1):
        x, y = (u * 2 + k * .5) % 1 - .5, (v * 2 + k * .5) % 1 - .5; r, a = np.hypot(x, y), np.arctan2(y, x); petal = .17 + .05 * np.cos(a * 5 + k); c[r < .27 + .09 * np.cos(a * 4)] = 1; m = r < petal; c[m] = 2 + np.clip((r / petal)[m] * 5 - 1.4, 0, 3).astype(int); c[r < .05] = 6
    return dyed(c, colours)

def table_cloth():
    """48 x 192 stitches of 1/8 u: the hanging side (136 rows, a flower and a leaf), 8 white rows, the narrow border for the top (28 rows, see surfaces.js), 20 white rows"""
    C = [(1., 1., 1.), (.62, .05, .06), (.1, .13, .32), (.85, .6, .2), (.16, .34, .16)]; u, v = knots(48, 136, False); c = np.zeros((192, 48), int); h = c[:136]
    y, x = (v - .3) / .22, u - .5; r, a = np.sqrt(x * x * 1.6 + y * y * .16), np.arctan2(y * .4, x); h[(np.abs(v - .05) < .018) | (np.abs(v - .56) < .012)] = 1; h[r < .3 + .035 * np.cos(a * 12)] = 1; h[r < .2] = 0; h[r < .16 + .03 * np.cos(a * 8)] = 2; h[r < .07] = 3; h[np.abs(np.abs(x) - .5) * 2.2 + np.abs(y) * .5 < .18] = 4
    b = c[144:172]; X, Y = np.meshgrid(np.arange(48) - 23.5, np.arange(28) - 13.5); r, a = np.hypot(X, Y), np.arctan2(Y, X); b[(np.abs(Y) > 11.6)] = 1; b[(np.abs(Y) > 10.6) & (np.abs(Y) < 11.6)] = 0; e = 24 - np.abs(X)
    b[np.abs(Y - 2.6 * np.sin((np.abs(X) - 9) / 15 * np.pi * 2) * (np.abs(X) > 8)) < .8] = 4; b[r < 8.6 + 1.3 * np.cos(a * 8)] = 1; b[r < 5.9] = 0; b[r < 4.6 + .9 * np.cos(a * 8)] = 2; b[r < 1.8] = 3; b[e / 5.2 + np.abs(Y) / 3.6 < 1] = 3; b[e / 2.6 + np.abs(Y) / 1.8 < 1] = 1
    for s in (-1, 1):   # a pointed leaf on either side of the stem
        for up in (-1, 1): p, q = np.abs(X) - 15 - s * 1.5, Y * up - 5.6; along, across = (p * s + q) * .707, (q - p * s) * .707; b[(np.abs(across) < 2.1 * (1 - (along / 4.6) ** 2)) & ((s > 0) == (up > 0))] = 4
    return dyed(c, C, .945)

def window(eye=(4., 34., 60.), size=(768, 592), flakes=True):
    """Shaders/NightWindow.shader worked out once, for an eye in the middle of the room"""
    W, H = size; x = -44 + (np.arange(W) + .5) / W * 112; y = 131 - (np.arange(H) + .5) / H * 86; px, py = np.meshgrid(x, y); dz = eye[2] + 186
    rx, ry = (px - eye[0]) / dz, (py - eye[1]) / dz; fr = lambda a: a - np.floor(a)
    def hsh(a, b): a, b = fr(a * 123.34), fr(b * 456.21); d = a * (a + 45.32) + b * (b + 45.32); return fr((a + d) * (b + d))
    def noise(a, b):
        i, j = np.floor(a), np.floor(b); f, g = a - i, b - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); m = lambda p, q, t: p + (q - p) * t
        return m(m(hsh(i, j), hsh(i + 1, j), f), m(hsh(i, j + 1), hsh(i + 1, j + 1), f), g)
    step = lambda e, a: (a >= e).astype(float); smooth = lambda e0, e1, a: (lambda t: t * t * (3 - 2 * t))(np.clip((a - e0) / (e1 - e0), 0, 1)); mix = lambda p, q, t: p + (q - p) * t[..., None]
    low, high = np.array([.085, .075, .115]), np.array([.012, .018, .045]); up = np.clip(ry * .9 + .35, 0, 1); c = mix(low, high, up)
    hx, hy = px + rx * 1500, py + ry * 1500; roof = 560 + np.where(hx > 420, 170, 0); inside = hy < roof
    ix, iy = np.floor(hx / 150), np.floor(hy / 165); ax, ay = fr(hx / 150), fr(hy / 165)
    wall = np.array([.03, .028, .036]) * (.85 + .3 * hsh(ix, iy))[..., None]
    pane = step(.24, ax) * step(ax, .76) * step(.3, ay) * step(ay, .82); cross = np.clip(step(np.abs(ax - .5), .018) + step(np.abs(ay - .66), .014), 0, 1); who = hsh(ix + 3.7, iy + 3.7)
    lamp = np.where((who > .86)[..., None], np.array([.35, .5, .9]) * .85, mix(np.array([1., .62, .28]), np.array([1., .82, .55]), hsh(ix + 8.1, iy + 8.1)))
    lit = lamp * (step(.45, who) * (.55 + .45 * ay) * (.75 + .25 * step(.36, np.abs(ax - .5) * 2)))[..., None]
    h = mix(wall, np.array([.012, .014, .024]) + lit * .9, pane * (1 - cross)); h = mix(h, np.array([.09, .095, .13]), step(.2, ax) * step(ax, .8) * step(.265, ay) * step(ay, .3))
    h = mix(h, np.array([.11, .11, .15]), smooth(roof - 26, roof - 18, hy)); h = mix(h, low, np.full(h.shape[:2], .35)); c = np.where(inside[..., None], h, c)
    def flake(a, b, cell, seed, blur):
        a = a + np.sin(b / cell * .7 + seed) * cell * .25; i, j = np.floor(a / cell), np.floor(b / cell); s = .04 + .06 * hsh(i + seed * 3.3, j + seed * 3.3)
        r = np.hypot(a / cell - i - hsh(i + seed, j + seed) * .7 - .15, b / cell - j - hsh(i * 1.7 + seed + 9.1, j * 1.7 + seed + 9.1) * .7 - .15); t = np.clip((r - (s + blur)) / (s * .4 - s - blur), 0, 1); return t * t * (3 - 2 * t) * step(.35, hsh(i * 2.3 + seed, j * 2.3 + seed))
    if flakes: c = c + (flake(px + rx * 26, py + ry * 26, 13, 1.3, .05) * .9 + flake(px + rx * 80, py + ry * 80, 19, 5.1, .04) * .7 + flake(px + rx * 190, py + ry * 190, 30, 9.7, .05) * .55 + flake(px + rx * 420, py + ry * 420, 48, 14.2, .06) * .4)[..., None] * .8 * np.array([.34, .33, .4])
    u, v = (px + 44) / 112, (py - 45) / 86; qx = fr(u * 3); edge = np.minimum(np.minimum(qx, 1 - qx) * .45, np.minimum(v, 1 - v)); ice = noise(px * .55, py * .55) * .5 + noise(px * 1.3 + 7, py * 1.3 + 7) * .3 + noise(px * 3.1 + 3, py * 3.1 + 3) * .2
    c = mix(c, np.array([.13, .16, .24]), smooth(.17, 0, edge - ice * .1 + .03) * .7 * (.55 + .45 * ice)); return Image.fromarray(np.round(srgb(np.clip(c, 0, 1)) * 255).astype('u1'), 'RGB')

def build():
    os.makedirs(OUT, exist_ok=True); M = unity.materials(); base = lambda n: hexa(M[n]['c']['_BaseColor']); f = lambda n, k, d=0: M[n]['f'].get(k, d); J = {}
    def mat(name, src=None, color=None, rough=None, metal=0, **kw):
        s = src or name; J[name] = dict(kind='std', color=color or base(s), roughness=round(1 - f(s, '_Smoothness', .5), 2) if rough is None else rough, metalness=metal, vertexColors=True, **kw)
    # plain colours, painted into the points
    mat('VC_Matte', 'RM_Curtain', '#ffffff', .86, castShadow=False, receiveShadow=True)
    mat('RM_Curtain', None, '#ffffff', .86, near=dict(kind='drape', tile='paint', grid=[.4, .4, .3, .05], stuff=[.35, .3, 0, .5]), castShadow=False, receiveShadow=True, doubleSide=True)   # and the ceiling
    mat('RM_WhitePaint', None, '#ffffff', .46, near=dict(kind='paint', tile='paint', grid=[.3, .42, .045, .03], stuff=[.6, .13, 0, .2]), castShadow=False, receiveShadow=True)
    mat('VC_Satin', 'RM_WhitePaint', '#ffffff', .52, castShadow=True, receiveShadow=True)
    mat('VC_Gloss', 'RM_Enamel', '#ffffff', .2, castShadow=True, receiveShadow=True)
    mat('RM_Brass', None, '#ffffff', .3, 1, castShadow=False, receiveShadow=True)
    mat('VC_Ribbon', 'RM_RibbonGold', '#ffffff', .33, .45, castShadow=True, receiveShadow=True, doubleSide=True)
    # pictures
    n = lambda src, size, name, k=1.: save(bumps(src, size, k), name, 82)
    mat('RM_Parquet', map=save(picture('Parquet'), 'parquet', 80), near=dict(kind='boards', tile='grain', stuff=[.2, .5, 0, .34]), castShadow=False, receiveShadow=True)
    mat('RM_Wood', 'RM_Walnut', '#ffffff', .48, map=save(with_detail('Wood', 'WoodPores', (7, 9), (1024, 1024)), 'wood', 66), near=dict(kind='wood', tile='grain', grid=[7, 15, .9, 3.7], stuff=[.28, .5, 0, .28]), castShadow=True, receiveShadow=True)
    mat('RM_Wallpaper', map=save(picture('Wallpaper', (512, 512)), 'wallpaper', 80), near=dict(kind='paper', tile='paper', stuff=[.1, 0, 0, .1]), castShadow=False, receiveShadow=True)
    mat('RM_Rug', map=exact(carpet(1120, 1440, (140, 180), (20, 15), 14), 'rug'), near=dict(kind='yarn', tile='knots', grid=[1120, 1440, 1, 9], stuff=[.8, 1.1, .3, .7]), castShadow=False, receiveShadow=True)
    mat('RM_WallCarpet', map=exact(carpet(440, 524, (48.6, 58), (12, 9), 7), 'wallcarpet'), near=dict(kind='yarn', tile='knots', grid=[440, 524, 1, 7], stuff=[.8, 1.1, .3, .6]), castShadow=False, receiveShadow=True)
    mat('RM_Upholstery', map=exact(cover(), 'upholstery'), near=dict(kind='yarn', tile='rep', grid=[208, 208, .5, .7], stuff=[.7, .8, .25, .3]), castShadow=True, receiveShadow=True)
    mat('RM_Tablecloth', map=exact(table_cloth(), 'tablecloth'), near=dict(kind='cloth', tile='linen', stuff=[.6, .5, 0, 0]), castShadow=True, receiveShadow=True, doubleSide=True)
    mat('RM_Lace', map=save(picture('Lace'), 'lace', 75), alphaTest=.5, castShadow=False, receiveShadow=True, doubleSide=True)
    mat('RM_Pakhta', map=save(picture('Pakhta', (768, 192)), 'pakhta', 82), castShadow=True, receiveShadow=True)
    mat('RM_Linen', 'GB_BookRed', '#ffffff', .68, normalMap=n('Linen_Bumps', (256, 256), 'linen_n'), normalScale=1, castShadow=True, receiveShadow=True)
    mat('RM_Pages', map=save(picture('Pages'), 'pages', 75), castShadow=False, receiveShadow=True)
    mat('RM_Bread', map=save(picture('Bread'), 'bread', 80), castShadow=True, receiveShadow=True)
    mat('RM_Cord', map=save(picture('Cord', (128, 128)), 'cord', 80), normalMap=n('Cord_Bumps', (128, 128), 'cord_n'), normalScale=1, castShadow=True, receiveShadow=True)
    for c in ('Red', 'Blue', 'Gold'): mat('RM_Paper' + c, map=save(picture('Paper' + c, (512, 512)), 'paper_' + c.lower(), 76), castShadow=True, receiveShadow=True)
    mat('RM_Picture_Registan', map=save(picture('Picture_Registan'), 'registan', 80), castShadow=False, receiveShadow=True)
    mat('RM_TinselFoil', rough=.24, metal=.7, castShadow=True, receiveShadow=False, doubleSide=True)
    # lights and glass
    glow = lambda c: (hexa(srgb(np.array(c) / max(c))), round(max(c), 2))
    e, k = glow((1.5, .69, .24)); mat('RM_FloorLampShade', emissive=e, emissiveIntensity=k, castShadow=False, receiveShadow=False, doubleSide=True)
    mat('RM_LampShade', emissive=hexa((1., .8, .55)), emissiveIntensity=3.2, castShadow=False, receiveShadow=False, doubleSide=True)
    mat('GB_TvScreen', emissive=hexa((.0875, .14, .2275)), emissiveIntensity=1, castShadow=False, receiveShadow=False)
    J['RM_NightWindow'] = dict(kind='glow', color='#ffffff', map=save(window(), 'window', 82), roughness=1, metalness=0, castShadow=False, receiveShadow=False)
    J['GB_Crystal'] = dict(kind='glass', color=base('GB_Crystal'), opacity=.05, rim=.5, roughness=.04, metalness=0, doubleSide=True, castShadow=False, receiveShadow=False)
    J['RM_ShelfGlass'] = dict(kind='glass', color=base('RM_ShelfGlass'), opacity=.2, rim=.35, roughness=.1, metalness=0, doubleSide=True, castShadow=False, receiveShadow=False)
    p = os.path.join(unity.WEB, 'data', 'materials.json'); json.dump(J, open(p, 'w'), indent=0)
    for x in ('parquet_n', 'wood_n', 'wallpaper_n', 'pile_n', 'upholstery_n'):   # surfaces.js works these out itself
        if os.path.exists(os.path.join(OUT, x + '.webp')): os.remove(os.path.join(OUT, x + '.webp'))
    mine = {m[k].split('/')[1] for m in J.values() for k in ('map', 'normalMap') if k in m}; sizes = {x: os.path.getsize(os.path.join(OUT, x)) for x in sorted(mine)}
    print(len(J), 'materials;', {k: round(v / 1000) for k, v in sizes.items()}, 'total KB', sum(sizes.values()) // 1000)

if __name__ == '__main__': build()
