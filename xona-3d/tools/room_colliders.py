"""colliders.json: every solid (active, enabled, non-trigger) collider of the scene, in web coordinates, plus the furniture that only looks solid in the game: Momiq climbs all of it, so a shape lies where the thing is drawn.
boxes {c, h, q, tag, surface, fold?}, capsules {a, b, r}, spheres {c, r}, cones {c, h, r: [below, above], cup?, open?} = turned things about an upright axis (cup: [radius, height] of the flat floor inside a dish).
fold = a hanging cloth: its front (the box's own +z) as a grid, see folds(). Tags say how he climbs (player.js, FEEL.scale).
Used by room.py; alone:  python3 tools/room_colliders.py"""
import json, os
import numpy as np
import unity, room_shapes as rs
from glb import decompose

np.seterr(all='ignore')   # Apple's matmul reports false alarms
KINDS = ['Wood', 'Branch', 'Card', 'Tinsel', 'Cloth']
SKIP = ('Camera Occluder',)   # only for the original's camera
INSTEAD = ('Carpet_Row',)       # the game's rows for hanging from the wall carpet: here all of it is climbed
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
        if not n.active or n.name in SKIP or n.name.startswith(INSTEAD) or n.path.startswith(SKIP_PATH): continue
        for kind, t in n.comps:
            if not kind.endswith('Collider') or unity.grab(r'm_IsTrigger: (\d)', t) == '1' or unity.grab(r'm_Enabled: (\d)', t) != '1': continue
            c = unity.to_web(np.array(unity.vec('m_Center', t))); m = n.matrix; at = (m @ [*c, 1])[:3]; pos, q, s = decompose(m); s = np.abs(s)
            top = n.path.split('/')[0]; tag = n.tag if n.tag != 'Untagged' else ''
            for word, name in (('/Tinsel_', 'Tinsel'), ('CrystalGlasses/', 'Crystal'), ('Gifts/', 'Gift'), ('/Floor', 'Floor'), ('Wall', 'Wall'), ('Tree/Trunk', 'Trunk'), ('DiningTable/Leg', 'Table')):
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

def cone(x, z, y0, y1, r0, r1, tag, surface='Wood', **more): return dict(c=r3((x, (y0 + y1) / 2, z)), h=round((y1 - y0) / 2, 3), r=r3((r0, r1)), tag=tag, surface=surface, **more)
def rod(a, b, r, tag, surface='Metal'): return dict(a=r3(a), b=r3(b), r=r, tag=tag, surface=surface)

def world(n): m = unity.node_mesh(n); return m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3], np.vstack(m.parts)

def cloth(slice_, to, y0, y1, front, thick, tag, surface, rows, cols, edges=None, thin=None):
    """A box for a hanging cloth, seen along `to` (a level unit vector toward the room), with its folds: for `rows` heights (even, bottom to top) the two edges a, b (in the box's x) and `cols` depths from a to b, how far the cloth
    lies before (+) or behind (-) the box's front; thin: a sheet as thick as that, its back has the folds too. front: that front plane, measured along `to`. slice_(height) -> the cloth there, as pieces of line [((x, depth), (x, depth))]."""
    t = np.array(to, float); side = np.array([t[2], 0, -t[0]]); A, B, D = [], [], []
    for h in np.linspace(y0, y1, rows):
        S = slice_(h); a, b = edges or (S[:, :, 0].min(), S[:, :, 0].max()); A.append(a); B.append(b); row = []
        for v in np.linspace(a + 1e-3, b - 1e-3, cols):
            over = (S[:, 0, 0] - v) * (S[:, 1, 0] - v) <= 0; g = S[over]; k = (v - g[:, 0, 0]) / np.where(g[:, 1, 0] == g[:, 0, 0], 1e9, g[:, 1, 0] - g[:, 0, 0]); row.append((g[:, 0, 1] + (g[:, 1, 1] - g[:, 0, 1]) * k).max() - front)
        D.append(row)
    a, b = min(A), max(B); mid = side * (a + b) / 2 + t * (front - thick / 2) + (0, (y0 + y1) / 2, 0); yaw = np.arctan2(t[0], t[2]) / 2
    return dict(c=r3(mid), h=r3(((b - a) / 2, (y1 - y0) / 2, thick / 2)), q=[0, round(float(np.sin(yaw)), 5), 0, round(float(np.cos(yaw)), 5)], tag=tag, surface=surface,
                fold=dict(n=cols, a=[round(float(v - (a + b) / 2), 2) for v in A], b=[round(float(v - (a + b) / 2), 2) for v in B], d=[round(float(v), 1) for r in D for v in r], **(dict(t=thin) if thin else {})))

def cut(node, to):
    """slices of a mesh, for cloth(); its hem's row is taken a little higher where the mesh ends"""
    pos, T = world(node); t = np.array(to, float); u, w, y = pos @ (t[2], 0, -t[0]), pos @ t, pos[:, 1]
    def at(h):
        h = min(max(h, y.min() + .01), y.max() - .01); ends = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            p, q = T[:, i], T[:, j]; k = (y[q] - h) / np.where(y[q] == y[p], 1e9, y[q] - y[p]); ends.append(((y[p] - h) * (y[q] - h) < 0, u[p] * k + u[q] * (1 - k), w[p] * k + w[q] * (1 - k)))
        return np.array([[(e[1][m], e[2][m]) for e in ends if e[0][m]] for m in np.nonzero(sum(e[0].astype(int) for e in ends) == 2)[0]])
    return at
def curtain(x0, way, turn, width):
    """slices of a curtain as room_shapes.py draws it"""
    def at(h): dx, z = rs.curtain_z(np.linspace(0, 1, 700), h, turn); q = np.c_[x0 + way * dx, z]; return np.stack([q[:-1], q[1:]], 1)
    return at

# Turned things on the table and in the cabinet, measured on their meshes: (from, to height over the foot, radius below, above)
GOBLET = ((0, .35, 1.49, .95), (.35, 2.4, .28, .28), (2.4, 3.9, .28, 1.33), (3.9, 6.21, 1.36, 1.3))
TURNED = dict(Bowl=((0, .8, 3.45, 3.6), (.8, 3.4, 3.65, 6.7), (3.4, 5.6, 6.75, 7.2)), Bottle=((0, 9.6, 2.75, 2.75), (9.6, 11.6, 2.7, 2.25), (11.6, 14.4, 2.2, 1.25), (14.4, 18.9, 1.35, 1.2)),
              Teapot=((0, 2, 2.7, 4.35), (2, 4.2, 4.35, 4.9), (4.2, 6.6, 4.9, 4.3), (6.6, 9.3, 4.3, 2.), (9.3, 10.9, .85, .75)))
HANDLE = ((4.2, 2.3), (6.8, 3.1), (7.1, 4.8), (6.6, 6.3), (4.2, 6.7)); SPOUT = ((4.2, 2.8), (6.6, 4.9), (8.1, 7.9))   # of the teapot: distance from its axis, height
AXIS = dict(Teapot=((-77., 28., 20.), (-69., -129., -140. + np.degrees(.7))))   # x, z, direction of the handle in degrees (atan2(z, x)); the spout is opposite. The one on the table is drawn turned by .7 (room.py)

def furniture(scene):
    """What looks solid and has no collider in the game, measured on the shapes themselves: (boxes, capsules, spheres, cones)"""
    b, caps, balls, cones = [], [], [], []; add = lambda lo, hi, tag='', surface='Wood', yaw=0: b.append(box(lo, hi, tag, surface, yaw)); turn = lambda *a, **k: cones.append(cone(*a, **k)); bar = lambda *a, **k: caps.append(rod(*a, **k))
    # walls and ceiling: every flat piece of the shell, 4 thick, behind what is seen
    n = scene.find('RoomShell/Walls'); m = unity.node_mesh(n); w = m.pos @ n.matrix[:3, :3].T + n.matrix[:3, 3]
    for i in range(0, len(w), 4):
        q = w[i:i+4]; k = m.nrm[i]; add(q.min(0) - np.maximum(k, 0) * 4 , q.max(0) - np.minimum(k, 0) * 4, 'Wall')
    add((-154, 164, -194), (276, 168, 184), 'Wall'); add((152, 0, -194), (156, 164, -180), 'Wall'); add((150, 159, -190), (156, 164, 180), 'Wall')   # the ceiling; beside the door the shell has a hole into the night, and over the wall between the rooms a slit
    # window: only the panes are bare glass
    add((-48, 42.5, -190), (72, 133.5, -183.5), 'Glass')
    for x in (-46.5, -9.2, 28.2, 65.5): add((x, 42.5, -185.5), (x + 5, 133.5, -178.5), 'Window')
    for y in (42.5, 128.5): add((-46.5, y, -185.5), (70.5, y + 5, -178.5), 'Window')   # the lower one too: it is almost three times as high as he, and he walked into it and was gone
    add((-44, 106.6, -185), (-6.7, 110.6, -180), 'Window')
    add((-53, 39.5, -185), (77, 42.5, -170), 'Sill'); add((-36.7, 39.5, -171), (60.7, 42.5, -161), 'Sill')   # its front is cut away beside the curtains
    add((-30, 7.5, -176), (54, 34.5, -168), 'Radiator', 'Metal'); turn(57, -172, 0, 39.5, .9, .9, 'Radiator', 'Metal')
    for y in (9.5, 32.5): bar((54, y, -172), (57, y, -172), .6, 'Radiator')
    # curtains with their folds; their rail
    for c in rs.CURTAINS: b.append(cloth(curtain(*c), (0, 0, 1), .5, 158, -162.5, 6.8, 'Curtain', 'Cloth', 12, 65, thin=.6))
    bar((-88, 159, -165), (112, 159, -165), 1.25, 'Rail')
    for x in (-89.6, 113.6): balls.append(dict(c=[x, 159, -165], r=2.05, tag='Rail', surface='Metal'))   # its knobs
    # skirting boards, door frame
    for lo, hi in (((-150, 0, -181), (150, 6, -179)), ((-151, 0, -181), (-149, 6, -29)), ((-150, 0, -31), (-86.4, 6, -29)), ((-88, 0, 50), (-86, 6, 181)), ((-88, 0, 179), (151, 6, 181)), ((149, 0, -63.6), (151, 6, 181)), ((149, 0, -181), (151, 6, -136.4)), ((155, 0, -70), (157, 6, -30)), ((156, 0, -31), (272, 6, -29)), ((271, 0, -191), (273, 6, -29)), ((156, 0, -191), (272, 6, -189)), ((155, 0, -191), (157, 6, -130))): add(lo, hi, 'Skirting')   # mouldings() of room_shapes.py
    add((148, 0, -137), (151, 126, -130), 'Frame'); add((148, 0, -70), (151, 126, -63), 'Frame'); add((148, 125.5, -137), (151, 132.5, -63), 'Frame')
    # dining table: the hanging cloth, its four turned legs; the chair
    add((-120.5, 44, -147.5), (-29.5, 45.12, -92.5), 'Table', 'Cloth'); n = scene.find('Room/RoomLook/Tablecloth')
    for to, front, half, mid in (((1, 0, 0), -29.35, 27.65, 120), ((-1, 0, 0), 120.65, 27.65, -120), ((0, 0, 1), -92.35, 45.6, -75), ((0, 0, -1), 147.65, 45.6, 75)): b.append(cloth(cut(n, to), to, 28.2, 45.1, front, 1, 'Table', 'Cloth', 5, 2 * round(half) + 1, (mid - half, mid + half)))
    for x in (-116, -34):
        for z in (-143, -97):
            for q in ((0, 5, 1.45, 1.3), (5, 24, 1.25, 1.97), (24, 30, 1.97, 1.62), (30, 41.5, 2.2, 2.2)): turn(x, z, *q, 'Table')
    add((-27, 24.2, -133), (-1, 27, -107), 'Chair'); add((-2.8, 34.5, -130.5), (-1.2, 37.5, -109.5), 'Chair'); add((-3, 62.5, -130.5), (-1, 69.5, -109.5), 'Chair')
    for z in (-126.8, -121.4, -116): add((-2.5, 37, z), (-1.5, 63, z + 2.8), 'Chair')   # its back is three upright slats between two rails: between them he goes through
    for z in (-132.2, -110.2): add((-26.2, 0, z), (-23.8, 24.4, z + 2.4), 'Chair'); add((-3.2, 0, z), (-.8, 70, z + 2.4), 'Chair'); add((-24, 9.2, z + .4), (-3, 10.8, z + 2), 'Chair')
    # armchair and the cat on its arm (its tail flicks: no shape)
    add((-24.4, 0, 129.6), (24.4, 14, 174.5), 'Armchair', 'Cloth'); add((-19, 13, 130.4), (19, 24, 172), 'Armchair', 'Cloth')
    for x, y0, y1, z0, z1 in ((25, 12, 68, 166.6, 177.4), (23.9, 67, 72, 166.8, 177.2), (22.7, 71, 74.6, 167.1, 176.8), (20.6, 74, 76.6, 167.7, 176.2), (18.2, 76, 77.8, 168.4, 175.6)): add((-x, y0, z0), (x, y1, z1), 'Armchair', 'Cloth')   # its back: round shoulders
    add((-16, 62.4, 165.8), (16, 75, 178.2), 'Armchair', 'Cloth'); add((-16, 74, 167.1), (16, 78.7, 176.6), 'Armchair', 'Cloth')   # the lace over it
    for x in (-25.45, 18.6): [add((x + i, y0, z), (x + 6.85 - i, y1, 174.5), 'Armchair', 'Cloth') for y0, y1, z, i in ((14, 37.2, 129.6, 0), (36, 38.9, 131.4, 0), (38, 39.85, 133.4, .35))]   # its arms: round in front
    bar((22.1, 45.3, 142), (22.1, 45.3, 157.5), 5.15, 'Cat', 'Cloth'); balls.append(dict(c=[23.3, 45.4, 138.4], r=5.2, tag='Cat', surface='Cloth'))
    # cabinet: what the game's shelves leave out
    add((-60, 5, -39.4), (-59.2, 42.5, 49.4), 'Cabinet'); add((-67, 107, -39.4), (-66.15, 131, 49.4), 'Cabinet'); add((-87, 132, -41.2), (-65.2, 134.4, 51.2), 'Cabinet')
    add((-87, 43, -39), (-86.4, 107, -29), 'Cabinet')   # its back, where it stands out past the wall: he came through it
    for z in (-13, -24.2, -35.4):   # the plates that lean at the back of the shelf
        for y0, y1, x, w in ((69.5, 72.8, -82, 3.5), (72.5, 78.2, -83.1, 4.7), (78, 80.4, -83.6, 2.4)): add((-86.9, y0, z - w), (x, y1, z + w), 'Plate', 'China')
    # knobs of its doors and of the TV board's, the bars on the fridge
    knob = lambda x, y, z, r, tag: balls.append(dict(c=r3((x, y, z)), r=r, tag=tag, surface='Metal'))
    for x, y, z0, tag, r in [(-58.1, 23.75, z, 'Cabinet', .95) for z in (-20.1, -14.9, 24.9, 30.1)] + [(-65.1, 119, z, 'Cabinet', .95) for z in (-20.1, -14.9, 24.9, 30.1)] + [(128.45, 15, z, 'Board', 1) for z in (45.3, 80, 114.7)]: knob(x, y, z0, r, tag)
    for y in (48.1, 66.1): bar((243, y, -166), (243, y + 7.8, -166), .6, 'Kitchen')
    # wall carpet, picture, plates on the wall
    add((-87.4, 38, 57.4), (-86.5, 96, 106), 'WallCarpet', 'Cloth'); add((-150, 81, -131), (-148, 119, -79), 'Picture')
    # TV and its board; the lamp: foot, pole, shade and the three wires under it, which carry him from the pole to the rim; switch, kitchen
    add((129.4, 0, 28), (150, 28, 132), 'Board'); add((144.2, 36, 36), (147.5, 88, 124), 'TV', 'Metal'); add((140, 28, 63), (152, 29.7, 97), 'TV', 'Metal'); add((144.5, 29, 74), (147.5, 36.5, 86), 'TV', 'Metal')
    for q in ((0, 1.3, 11, 11), (1.3, 1.9, 10.4, 6.2), (1.9, 3, 6.2, 2.8), (3, 5, 2.7, 1.3), (5, 84, 1., .82)): turn(44, 164, *q, 'Lamp', 'Metal')
    turn(44, 164, 76, 99, 15.6, 9.1, 'Lamp', 'Cloth', open=1)
    for a in np.radians((-90, 30, 150)): d = np.array([np.cos(a), 0, np.sin(a)]); bar((44, 75.6, 164) + d * 1.2, (44, 75.6, 164) + d * 15.3, .25, 'Wire')
    add((-18.2, 2.4, 15.7), (-15.7, 3.4, 18.2), 'Switch')
    add((245, 0, -189), (271, 92.2, -163), 'Kitchen'); add((246, 91, -188), (270, 93.2, -164), 'Kitchen'); add((247.2, 92, -186.8), (268.8, 94, -165.2), 'Kitchen'); add((243.8, 5, -188.5), (245.4, 63, -163.5), 'Kitchen'); add((243.8, 65.5, -188.5), (245.4, 92.5, -163.5), 'Kitchen'); add((251.5, 0, -161.5), (272.5, 49.6, -122.5), 'Kitchen'); add((258, 83, -161), (272, 117, -123), 'Kitchen')
    # the star and its rod
    turn(0, 0, 150, 152.4, .2, .2, 'Star', 'Metal')   # (points of the star: corner() in trim.js; one box for all let him stand in the air beside its tip)
    for x0, x1, y0, y1, z in ((-.17, .17, 153.4, 154.36, .13), (-.42, .42, 152.4, 153.72, .3), (-1.38, 1.38, 153.2, 153.52, .13), (-.92, .92, 152.9, 153.52, .2), (-.68, .68, 152.3, 153.1, .24), (-.86, -.5, 151.82, 152.4, .13), (.5, .86, 151.82, 152.4, .13)): add((x0, y0, -z), (x1, y1, z), 'Star', 'Metal')
    turn(0, 0, 148.9, 150, 1.8, 1.86, 'Trunk')   # the sawn top is flat to its rim: on the round end of the trunk he sank into the cotton
    # things on the table, on the shelves and on the wall
    for n in sorted(scene.nodes, key=lambda n: n.path):
        ours = '/CrystalGlasses/' in n.path
        if not n.active or not (n.path.startswith('Room/RoomLook/') or ours) or unity.node_mesh(n) is None: continue
        w, tri = world(n); lo, hi = w.min(0), w.max(0); c, y = (lo + hi) / 2, lo[1]
        if n.name in AXIS:
            x, z, a = min(AXIS[n.name], key=lambda k: np.hypot(k[0] - c[0], k[1] - c[2])); d = lambda r, h, s=1: (x + s * r * np.cos(np.radians(a)), y + h, z + s * r * np.sin(np.radians(a)))
            for p, q in zip(HANDLE, HANDLE[1:]): bar(d(*p), d(*q), .35, 'China', 'China')
            for p, q in zip(SPOUT, SPOUT[1:]): bar(d(*p, -1), d(*q, -1), .55, 'China', 'China')
            c = np.array((x, 0, z))
        if n.name in TURNED:
            for q in TURNED[n.name]: turn(c[0], c[2], y + q[0], y + q[1], q[2], q[3], 'China', 'Glass' if n.name == 'Bottle' else 'China')
        elif n.name in ('TableGlass', 'ShownCrystal') or ours:
            for q in GOBLET: k = (hi[1] - y) / 6.21; turn(c[0], c[2], y + q[0] * k, y + q[1] * k, q[2] * k, q[3] * k, 'Crystal' if ours else 'China', 'Glass', **(dict(cup=[1. * k, 1.88 * k]) if n.name == 'TableGlass' and q is GOBLET[-1] else {}))   # those on the table are filled
        elif n.name == 'Piala' and y > 60: turn(c[0], c[2], y, y + 3.4, 1.45, 3.05, 'China', 'China', cup=[1.3, .7])   # an empty one, in the cabinet: he can climb in
        elif n.name == 'Piala': turn(c[0], c[2], y, y + .55, 1.35, 1.45, 'China', 'China'); turn(c[0], c[2], y + .55, y + 2.2, 1.45, 2.7, 'China', 'China'); turn(c[0], c[2], y + 2.2, y + 3.4, 2.7, 2.98, 'China', 'China', cup=[2.75, .85])   # with tea
        elif n.name == 'Plate': turn(c[0], c[2], y, y + 1.6, 4.1, 6.9, 'China', 'China', cup=[3.6, .45])
        elif n.name == 'WallPlate': r = hi[1] - c[1]; [add((c[0] - r * u, c[1] - r * v, -180), (c[0] + r * u, c[1] + r * v, hi[2]), 'Plate', 'China') for u, v in ((.96, .32), (.79, .63), (.45, .87))]
        elif n.name == 'Bread': turn(-79, -124, y, y + 3.1, 8, 8, 'Food', 'Food'); turn(-81, -125.2, y + 3.1, 50.9, 8, 6.6, 'Food', 'Food', cup=[3.6, .85])   # with the hollow in its middle
        elif n.name == 'Grapes': bar((-105.2, 46.95, -121.4), (-102.5, 46.8, -121.4), 2.35, 'Food', 'Food'); bar((-102.4, 46.3, -121), (-98.6, 46.3, -120.7), 1.35, 'Food', 'Food')
        elif n.name == 'Tangerines':
            for i in range(0, len(w), 209): q = w[i:i+209]; m = (q.min(0) + q.max(0)) / 2; assert np.ptp(q[:, 0]) < 4.3, 'one tangerine after the other'; balls.append(dict(c=r3(m - (0, .05, 0)), r=1.95, tag='Food', surface='Food'))
    return b, caps, balls, cones

NAMES = (((-73.5, 22, 5), 'Cabinet'), ((-74, 62.7, 53.5), 'Cabinet'), ((-74, 51.5, 53.5), 'Cabinet'), ((-77, 51.5, 5), 'Cabinet'), ((-77, 69.5, 5), 'Cabinet'), ((-77, 87.5, 5), 'Cabinet'), ((-77, 75, -39), 'Cabinet'), ((-77, 75, 49), 'Cabinet'), ((-77, 119, 5), 'Cabinet'), ((-75, 43, -120), 'Table'), ((140, 14, 80), 'Board'), ((153, 143, -100), 'Wall'), ((210, -.5, -110), 'Floor'), ((-16.971, 1.25, 16.971), 'Switch'))
GONE = ((-22, 32, 152), (22, 32, 152), (0, 45, 172), (0, 12, 152))   # the game's rough boxes for the armchair

def refine(out):
    """The game's own boxes: names for climbing, books as deep as they are drawn, without what furniture() does better"""
    at = lambda q, b: max(abs(x - y) for x, y in zip(b['c'], q)) < .06; keep = []
    for b in out['boxes']:
        if any(at(q, b) for q in GONE) or b['tag'] == 'Table' and b['surface'] == 'Wood' and b['h'][1] > 15: continue   # (table legs: turned, not square)
        for q, tag in NAMES:
            if at(q, b): b['tag'] = tag
        if at((210, -.5, -110), b): b['c'][0], b['h'][0] = 211, 61      # the kitchen's floor ended 2 u before its wall: there he fell out of the world
        if b['surface'] == 'Card' and not b['tag'] and b['c'][0] in (-82.5, -63.5):
            b['tag'] = 'Books'
            if b['c'][0] == -82.5: b['c'][0], b['h'][0] = -81.95, 4.45
        keep.append(b)
    assert len(out['boxes']) - len(keep) == 8 and sum(b['tag'] == 'Cabinet' for b in keep) == 9, 'the game has changed its furniture'; out['boxes'] = keep; out['capsules'] = [c for c in out['capsules'] if c['tag'] != 'Crystal']   # (the crystal glasses: goblets, not pills)

def write(scene, extra=()):
    out = scene_colliders(scene); refine(out); b, caps, balls, cones = furniture(scene); out['boxes'] += b + list(extra); out['spheres'] += balls; k = len(out['capsules']) - len(NEW_BRANCHES); out['capsules'][k:k] = caps; out['cones'] = cones   # (the new branches stay last: tree.py counts on it)
    p = os.path.join(unity.WEB, 'data', 'colliders.json')
    json.dump(out, open(p, 'w'), separators=(',', ':')); print(p, {k: len(v) for k, v in out.items()}, os.path.getsize(p)); return out

PLACES = [('archa', 'Archa tagi', (20, 0, 15), (0, 0)), ('sovga', 'Katta sovg\u2018a', (13, 10.45, -8.5), (60, 150)), ('javon', 'Shisha javon', (-63.5, 44, 1), (0, 6)), ('stol', 'Bayram dasturxoni', (-36, 45.12, -99), (0, -40)),
          ('deraza', 'Deraza oldi', (18, 42.5, -165), (6, 0)), ('kreslo', 'Kreslo', (0, 24, 140), (0, 0)), ('televizor', 'Televizor yoni', (133.5, 28, 58), (0, 20)), ('uchi', 'Archa uchi', (.85, 150.04, -.85), (60, 60))]   # id, name, feet, looks toward (x, z)

def distance(C, p):
    """from a point to the nearest solid thing (negative: inside), and its tag"""
    best = (1e9, '')
    for b in C['boxes']:
        x, y, z, w = b['q']; q = unity.quat_matrix((x, y, z, w)).T @ (p - np.array(b['c'])); d = np.abs(q) - b['h']; v = np.linalg.norm(np.maximum(d, 0)) + min(d.max(), 0); best = min(best, (float(v), b['tag'] or 'box'))
    for c in C['capsules']:
        a, e = np.array(c['a']), np.array(c['b']); d = e - a; t = np.clip((p - a) @ d / max(d @ d, 1e-9), 0, 1); best = min(best, (float(np.linalg.norm(p - a - d * t) - c['r']), c['tag'] or 'capsule'))
    for c in C['spheres']: best = min(best, (float(np.linalg.norm(p - np.array(c['c'])) - c['r']), c['tag'] or 'sphere'))
    for c in C.get('cones', ()): f = np.hypot(p[0] - c['c'][0], p[2] - c['c'][2]); y = p[1] - c['c'][1]; k = (c['r'][1] - c['r'][0]) / (2 * c['h']); w = c['r'][0] + k * (np.clip(y, -c['h'], c['h']) + c['h']); d = ((f - w) / np.hypot(1, k), abs(y) - c['h']); best = min(best, (float(np.hypot(*np.maximum(d, 0)) + min(max(d), 0)), c['tag'] or 'cone'))
    return best

def places(C):
    """places.json; stops when the avatar (1.8 high, 0.4 wide) would not fit or would not stand"""
    out = []
    for id_, name, pos, to in PLACES:
        p = np.array(pos, float); room = min(distance(C, p + (0, y, 0)) for y in np.arange(.45, 1.45, .1)); under = distance(C, p - (0, .02, 0)); assert room[0] > .39, (id_, 'no room', room); assert under[0] < .03, (id_, 'nothing to stand on', under)
        out.append(dict(id=id_, name=name, pos=r3(p), yaw=round(float(np.arctan2(to[0] - p[0], to[1] - p[2])), 3))); print('  place', id_, out[-1]['pos'], 'stands on', under[1], 'free', round(room[0], 2))
    json.dump(out, open(os.path.join(unity.WEB, 'data', 'places.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

if __name__ == '__main__': places(write(unity.Scene()))
