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
    mat('RM_Curtain', None, '#ffffff', .86, castShadow=False, receiveShadow=True, doubleSide=True)   # and the ceiling
    mat('RM_WhitePaint', None, '#ffffff', .55, castShadow=False, receiveShadow=True)
    mat('VC_Satin', 'RM_WhitePaint', '#ffffff', .52, castShadow=True, receiveShadow=True)
    mat('VC_Gloss', 'RM_Enamel', '#ffffff', .2, castShadow=True, receiveShadow=True)
    mat('RM_Brass', None, '#ffffff', .3, 1, castShadow=False, receiveShadow=True)
    mat('VC_Ribbon', 'RM_RibbonGold', '#ffffff', .33, .45, castShadow=True, receiveShadow=True, doubleSide=True)
    # pictures
    n = lambda src, size, name, k=1.: save(bumps(src, size, k), name, 82)
    mat('RM_Parquet', map=save(picture('Parquet'), 'parquet', 80), normalMap=n('Parquet_Bumps', (512, 512), 'parquet_n'), normalScale=.7, castShadow=False, receiveShadow=True)
    mat('RM_Wood', 'RM_Walnut', '#ffffff', .48, map=save(with_detail('Wood', 'WoodPores', (7, 9), (1024, 1024)), 'wood', 66), normalMap=n('WoodPores_Bumps', (256, 256), 'wood_n'), normalScale=.5, normalRepeat=[7, 9], castShadow=True, receiveShadow=True)
    mat('RM_Wallpaper', map=save(picture('Wallpaper', (512, 512)), 'wallpaper', 80), normalMap=n('Wallpaper_Bumps', (256, 256), 'wallpaper_n'), normalScale=1, castShadow=False, receiveShadow=True)
    mat('RM_Rug', map=save(with_detail('Rug', 'Pile', None, (800, 1028)), 'rug', 72), normalMap=n('Pile_Bumps', (128, 128), 'pile_n'), normalScale=.8, normalRepeat=[46.6667, 60], castShadow=False, receiveShadow=True)
    mat('RM_WallCarpet', map=save(with_detail('WallCarpet', 'Pile', None, (512, 610)), 'wallcarpet', 74), normalMap='tex/pile_n.webp', normalScale=.8, normalRepeat=[20.25, 24.1667], castShadow=False, receiveShadow=True)
    mat('RM_Upholstery', map=save(picture('Upholstery', (384, 384)), 'upholstery', 78), normalMap=n('Upholstery_Bumps', (256, 256), 'upholstery_n'), normalScale=.8, castShadow=True, receiveShadow=True)
    mat('RM_Tablecloth', map=save(picture('Tablecloth', (512, 256)), 'tablecloth', 80), castShadow=True, receiveShadow=True, doubleSide=True)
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
    mine = {m[k].split('/')[1] for m in J.values() for k in ('map', 'normalMap') if k in m}; sizes = {x: os.path.getsize(os.path.join(OUT, x)) for x in sorted(mine)}
    print(len(J), 'materials;', {k: round(v / 1000) for k, v in sizes.items()}, 'total KB', sum(sizes.values()) // 1000)

if __name__ == '__main__': build()
