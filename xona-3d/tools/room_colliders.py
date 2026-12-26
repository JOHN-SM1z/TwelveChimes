"""colliders.json: every solid (active, enabled, non-trigger) collider of the scene, in web coordinates, plus the boxes of furniture that only looks solid in the game.
Used by room.py; alone:  python3 tools/room_colliders.py"""
import json, os
import numpy as np
import unity
from glb import decompose

np.seterr(all='ignore')   # Apple's matmul reports false alarms
KINDS = ['Wood', 'Branch', 'Card', 'Tinsel', 'Cloth']
SKIP = ('Camera Occluder',)   # only for the original's camera
SKIP_PATH = ('Grandma/',)       # nobody sits in the chair here

# Branches of our own where the original leaves the spiral (49.6 .. 58 over the tinsel, 74.8 .. 81 over the glass ball): name, height, azimuth (degrees, atan2(z, x)), whole length, seed. tree.py grows their wood and needles.
NEW_BRANCHES = [('Branch_13', 49.6, 131.5, 10.1, 113), ('Branch_14', 52.4, 117., 9.8, 114), ('Branch_15', 55.2, 102.5, 5.6, 115), ('Branch_22b', 76.9, -38., 6.8, 122), ('Branch_22c', 78.95, -65., 7., 123)]
def new_branch(y, azimuth): a = np.radians(azimuth); d = np.array([np.cos(a), 0, np.sin(a)]); return d * 1.8 + (0, y, 0), d   # root (on the bark), direction

def surface(n):
    while n:
        t = n.comp('Surface')
        if t: return KINDS[int(unity.num('kind', t, 0))]
        n = n.parent
    return 'Wood'

def r3(v): return [round(float(x), 3) for x in v]

def scene_colliders(scene):
    out = dict(boxes=[], capsules=[], spheres=[])
    for n in sorted(scene.nodes, key=lambda n: n.path):
        if not n.active or n.name in SKIP or n.path.startswith(SKIP_PATH): continue
        for kind, t in n.comps:
            if not kind.endswith('Collider') or unity.grab(r'm_IsTrigger: (\d)', t) == '1' or unity.grab(r'm_Enabled: (\d)', t) != '1': continue
            c = unity.to_web(np.array(unity.vec('m_Center', t))); m = n.matrix; at = (m @ [*c, 1])[:3]; pos, q, s = decompose(m); s = np.abs(s)
            top = n.path.split('/')[0]; tag = n.tag if n.tag != 'Untagged' else ''
            for word, name in (('/Tinsel_', 'Tinsel'), ('Carpet_Row', 'Carpet'), ('CrystalGlasses/', 'Crystal'), ('Gifts/', 'Gift'), ('/Floor', 'Floor'), ('Wall', 'Wall'), ('Tree/Trunk', 'Trunk'), ('DiningTable/Leg', 'Table')):
                if not tag and word in n.path: tag = name
            if kind == 'BoxCollider': out['boxes'].append(dict(c=r3(at), h=r3(np.array(unity.vec('m_Size', t)) * s / 2), q=[round(float(x), 5) for x in q], tag=tag, surface=surface(n)))
            elif kind == 'SphereCollider': out['spheres'].append(dict(c=r3(at), r=round(float(unity.num('m_Radius', t) * s.max()), 3), tag=tag, surface=surface(n)))
            else:
                axis = int(unity.grab(r'm_Direction: (\d)', t)); r = unity.num('m_Radius', t) * max(s[i] for i in range(3) if i != axis)
                half = max(unity.num('m_Height', t) * s[axis] / 2 - r, 0); d = m[:3, axis] / np.linalg.norm(m[:3, axis])
                out['capsules'].append(dict(a=r3(at - d * half), b=r3(at + d * half), r=round(float(r), 3), tag=tag, surface=surface(n)))
    for name, y, az, L, seed in NEW_BRANCHES: root, d = new_branch(y, az); out['capsules'].append(dict(a=r3(root + d * .5), b=r3(root + d * (L - .5)), r=.5, tag='Branch', surface='Branch'))
    return out

def box(lo, hi, tag='', surface='Wood', yaw=0):
    lo, hi = np.array(lo, float), np.array(hi, float); a = np.radians(yaw) / 2
    return dict(c=r3((lo + hi) / 2), h=r3((hi - lo) / 2), q=[0, round(float(np.sin(a)), 5), 0, round(float(np.cos(a)), 5)], tag=tag, surface=surface)

def furniture(scene):
    """What looks solid and has no collider in the game, measured on the shapes themselves"""
    b = []; add = lambda lo, hi, tag='', surface='Wood', yaw=0: b.append(box(lo, hi, tag, surface, yaw))
    # walls and ceiling: every flat piece of the shell, 4 thick, behind what is seen
    n = scene.find('RoomShell/Walls'); m = unity.node_mesh(n); w = m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3]
    for i in range(0, len(w), 4):
        q = w[i:i+4]; k = m.nrm[i]; add(q.min(0) - np.maximum(k, 0) * 4 , q.max(0) - np.minimum(k, 0) * 4, 'Wall')
    add((-154, 164, -194), (276, 168, 184), 'Wall')
    add((-48, 42.5, -190), (72, 133.5, -183.5), 'Window')                          # the glass
    for x in (-46.5, -9.2, 28.2, 67): add((x, 42.5, -185.5), (x + (5 if x in (-9.2, 28.2) else 3.5), 133.5, -178.5), 'Window')
    add((-46.5, 128.5, -185.5), (70.5, 133.5, -178.5), 'Window'); add((-44, 106.6, -185), (-6.7, 110.6, -180), 'Window')
    add((-53, 39.5, -185), (77, 42.5, -161), 'Sill'); add((-30, 7.5, -176), (54, 34.5, -168), 'Radiator')
    for x in (-74, 58): add((x, 3, -167.5), (x + 40, 158, -162.5), 'Curtain', 'Cloth')
    # skirting boards
    for lo, hi in (((-150, 0, -181), (151, 6, -179)), ((-151, 0, -181), (-149, 6, -29)), ((-150, 0, -31.2), (-88, 6, -29)), ((-88, 0, 48), (-85.8, 6, 181)), ((-88, 0, 178.8), (151, 6, 181)), ((148.8, 0, -63), (151, 6, 181)), ((148, 0, -137), (151, 126, -130)), ((148, 0, -70), (151, 126, -63))): add(lo, hi, 'Wall')
    # dining table: the hanging cloth; the chair
    for lo, hi in (((-122, 28.2, -149), (-28, 45.1, -147)), ((-122, 28.2, -93), (-28, 45.1, -91)), ((-122, 28.2, -149), (-120, 45.1, -91)), ((-30, 28.2, -149), (-28, 45.1, -91)), ((-120.5, 44, -147.5), (-29.5, 45.12, -92.5))): add(lo, hi, 'Table', 'Cloth')
    add((-27, 24.2, -133), (-1, 27, -107), 'Chair'); add((-2.8, 34.5, -130.5), (-1.2, 69.5, -109.5), 'Chair')
    for z in (-132.2, -110.2): add((-26.2, 0, z), (-23.8, 24.4, z + 2.4), 'Chair'); add((-3.2, 0, z), (-.8, 70, z + 2.4), 'Chair'); add((-24, 9.2, z + .4), (-3, 10.8, z + 2), 'Chair')
    # TV, floor lamp, switch, kitchen
    add((144.2, 36, 36), (147.5, 88, 124), 'TV'); add((140, 28, 63), (152, 29.7, 97), 'TV'); add((144.5, 29, 74), (147.5, 36.5, 86), 'TV')
    add((36.2, 0, 156.2), (51.8, 1.6, 171.8), 'Lamp'); add((43.2, 0, 163.2), (44.8, 84, 164.8), 'Lamp'); add((33.5, 77, 153.5), (54.5, 98.6, 174.5), 'Lamp', 'Cloth')
    add((-18.2, 2.4, 15.7), (-15.7, 3.4, 18.2), 'Switch')
    add((245, 0, -189), (271, 94, -163), 'Kitchen'); add((251.5, 0, -161.5), (272.5, 49.6, -122.5), 'Kitchen'); add((258, 83, -161), (272, 117, -123), 'Kitchen')
    # things on the table and on the shelves
    for n in scene.nodes:
        if not n.active or not n.path.startswith('Room/RoomLook/') or n.name not in ('Teapot', 'Bowl', 'Piala', 'TableGlass', 'ShownCrystal', 'Bottle', 'Bread'): continue
        m = unity.node_mesh(n); w = m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3]; lo, hi = w.min(0), w.max(0); c, h = (lo + hi) / 2, (hi - lo) / 2
        in_ = np.array([.62 if n.name == 'Teapot' else .78, 1, .78]); h = h * in_; add(c - h, c + h, 'China' if n.name != 'Bread' else 'Food', 'Wood')
    return b

def write(scene, extra=()):
    out = scene_colliders(scene); out['boxes'] += furniture(scene) + list(extra)
    p = os.path.join(unity.WEB, 'data', 'colliders.json')
    json.dump(out, open(p, 'w'), separators=(',', ':')); print(p, {k: len(v) for k, v in out.items()}, os.path.getsize(p)); return out

PLACES = [('archa', 'Archa tagi', (20, 0, 15), (0, 0)), ('sovga', 'Katta sovg\u2018a', (13, 10.45, -8.5), (60, 150)), ('javon', 'Shisha javon', (-63.5, 44, 1), (0, 6)), ('stol', 'Bayram dasturxoni', (-36, 45.12, -99), (0, -40)),
          ('deraza', 'Deraza oldi', (18, 42.5, -165), (6, 0)), ('kreslo', 'Kreslo', (0, 24, 140), (0, 0)), ('televizor', 'Televizor yoni', (133.5, 28, 58), (0, 20)), ('uchi', 'Archa uchi', (.85, 150.04, .85), (60, 60))]   # id, name, feet, looks toward (x, z)

def distance(C, p):
    """from a point to the nearest solid thing (negative: inside), and its tag"""
    best = (1e9, '')
    for b in C['boxes']:
        x, y, z, w = b['q']; q = unity.quat_matrix((x, y, z, w)).T @ (p - np.array(b['c'])); d = np.abs(q) - b['h']; v = np.linalg.norm(np.maximum(d, 0)) + min(d.max(), 0); best = min(best, (float(v), b['tag'] or 'box'))
    for c in C['capsules']:
        a, e = np.array(c['a']), np.array(c['b']); d = e - a; t = np.clip((p - a) @ d / max(d @ d, 1e-9), 0, 1); best = min(best, (float(np.linalg.norm(p - a - d * t) - c['r']), c['tag'] or 'capsule'))
    for c in C['spheres']: best = min(best, (float(np.linalg.norm(p - np.array(c['c'])) - c['r']), c['tag'] or 'sphere'))
    return best

def places(C):
    """places.json; stops when the avatar (1.8 high, 0.4 wide) would not fit or would not stand"""
    out = []
    for id_, name, pos, to in PLACES:
        p = np.array(pos, float); room = min(distance(C, p + (0, y, 0)) for y in np.arange(.45, 1.45, .1)); under = distance(C, p - (0, .02, 0)); assert room[0] > .39, (id_, 'no room', room); assert under[0] < .03, (id_, 'nothing to stand on', under)
        out.append(dict(id=id_, name=name, pos=r3(p), yaw=round(float(np.arctan2(to[0] - p[0], to[1] - p[2])), 3))); print('  place', id_, out[-1]['pos'], 'stands on', under[1], 'free', round(room[0], 2))
    json.dump(out, open(os.path.join(unity.WEB, 'data', 'places.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

if __name__ == '__main__': places(write(unity.Scene()))
