"""The heap of presents under the fir and the way up to the table:  python3 tools/gifts.py [--plan OUT.png]
Writes web/data/gifts.json (every present: what is drawn and what is solid, see DESIGN.md "PRESENTS") and web/tex/gifts_shade.webp (their soft shadow on the floor).
Reads web/data/colliders.json, never writes it: furniture, the three old presents of room.glb and the garland's button stay where they are.

The big ones, the ways up and the leaning ones are set by hand (laid, leaning, table_way); then loosen() pushes them apart where they overlap, swell() lets them grow toward each other,
fill() puts slim ones where he could still fall in between, and scatter() lets small ones fall where there is room (one seed: always the same heap).
It stops with an error when something hangs in the air or sticks in something else, stands in a way that has to stay free (free_room) or when a step of a way is too high, too far or too small (check).
Gaps that are still .8 to 2 u wide and deep are listed; whether he gets out of them shows web/test/gifts.html?only=traps."""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); WEB = os.path.normpath(os.path.join(HERE, '..', 'web')); SEED = 2025
np.seterr(all='ignore')   # Apple's matmul reports false alarms
RED, BLUE, GOLD, GREEN, CREAM, STRIPE, KRAFT, WINE = range(8)                       # papers (gifts.js paints them)
gold, silver, red, green, ivory = range(5)                                          # ribbons
PLAIN, CROSS, TWO, ROUND = range(4)                                                  # how the ribbon goes round; ROUND: a hat box
NO, TOP, S, E, N, W = range(6)                                                       # where the bow sits: on top, or over the edge of a side (local +z, +x, -z, -x), out of the way of his feet
FITS = {RED: (gold, ivory, green), BLUE: (silver, gold), GOLD: (red, green), GREEN: (red, gold, ivory), CREAM: (red, green), STRIPE: (green, gold), KRAFT: (red, green, ivory), WINE: (gold, ivory)}
FINE = (BLUE, GOLD, STRIPE, WINE)                                                    # small patterns: for long and thin ones

def turn(yaw, tilt=0):
    a, b = np.radians(yaw), np.radians(tilt); return np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]) @ np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])

class Gift:
    """c centre, h half sizes, yaw and tilt in degrees (tilt: its top leans toward local +z); step: number on a way up"""
    def __init__(s, x, z, w, h, d, yaw=0, paper=RED, ribbon=gold, band=CROSS, bow=TOP, y=0., tilt=0, step='', name=''):
        s.c = np.array([x, y + h / 2, z], float); s.h = np.array([w, h, d], float) / 2; s.yaw, s.tilt, s.paper, s.ribbon, s.band, s.bow, s.step, s.name = yaw, tilt, paper, ribbon, band, bow, step, name
    @property
    def R(s): return turn(s.yaw, s.tilt)
    @property
    def top(s): return s.c[1] + np.abs(s.R[1]) @ s.h
    @property
    def low(s): return s.c[1] - np.abs(s.R[1]) @ s.h
    def solid(s):
        """as boxes: a hat box is two squares across each other"""
        k = .765 if s.band == ROUND else 1.; return [(s.c, s.h * (k, 1, k), turn(s.yaw + a, s.tilt)) for a in ((0, 45) if s.band == ROUND else (0,))]
    def foot(s, grow=0.):
        """its outline from above (4 corners)"""
        r = s.R; q = [(s.c + r @ (s.h * (i, j, k)))[[0, 2]] for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)] if s.tilt else [(s.c + r @ ((s.h + (grow, 0, grow)) * (i, 0, k)))[[0, 2]] for i, k in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; return np.array(q)

def pierce(a, b, slack=.0):
    """how deep two solid boxes stick in each other (<= 0: a gap at least that wide)"""
    (ca, ha, A), (cb, hb, B) = a, b; d = cb - ca; best = 1e9
    axes = [A[:, i] for i in range(3)] + [B[:, i] for i in range(3)] + [np.cross(A[:, i], B[:, j]) for i in range(3) for j in range(3)]
    for x in axes:
        l = np.linalg.norm(x)
        if l < 1e-6: continue
        x = x / l; best = min(best, np.abs(x @ A) @ ha + np.abs(x @ B) @ hb - abs(d @ x))
    return best
def flat(c, h, yaw, d, k, e, yaw2):
    """the same for two upright ones, seen from above, without numpy: many thousand times"""
    best = 1e9
    for i in range(4):
        a = yaw + math.pi / 2 * i if i < 2 else yaw2 + math.pi / 2 * i; x, z = math.cos(a), -math.sin(a); u, v = yaw - a, yaw2 - a
        best = min(best, abs(math.cos(u)) * h[0] + abs(math.sin(u)) * h[2] + abs(math.cos(v)) * e[0] + abs(math.sin(v)) * e[2] - abs((d[0] - c[0]) * x + (d[2] - c[2]) * z))
    return best
def clash(a, b):
    if a.tilt or b.tilt: return max(pierce(p, q) for p in a.solid() for q in b.solid())
    up = a.h[1] + b.h[1] - abs(a.c[1] - b.c[1]); best = -1e9
    if up <= -.1: return up
    for i in ((0, 45) if a.band == ROUND else (0,)):
        for j in ((0, 45) if b.band == ROUND else (0,)): best = max(best, flat(a.c, a.h * (.765 if a.band == ROUND else 1), math.radians(a.yaw + i), b.c, 0, b.h * (.765 if b.band == ROUND else 1), math.radians(b.yaw + j)))
    return min(up, best)
def level(p, q):
    """distance of two outlines on the floor plan (0: they overlap)"""
    best = -1e9
    for a, b in ((p, q), (q, p)):
        for i in range(len(a)):
            e = a[(i + 1) % len(a)] - a[i]; n = np.array([e[1], -e[0]]); n = n / (np.linalg.norm(n) or 1); s = (a - a[i]) @ n; n = n * (-1 if s.max() > 1e-6 else 1); best = max(best, ((b - a[i]) @ n).min())
    return max(best, 0.)

# ---------------------------------------------------------------- what is there already

def furniture():
    c = json.load(open(os.path.join(WEB, 'data', 'colliders.json'))); out = []
    legs = [dict(c=k['c'], h=[k['r'][0], k['h'], k['r'][0]], q=[0, 0, 0, 1], tag='Table') for k in c.get('cones', ()) if k['tag'] == 'Table']      # the table's turned legs
    for b in c['boxes'] + legs:
        if b['tag'] in ('Gift', 'Chair', 'Table', 'Switch', '') and (abs(b['c'][0]) < 45 and abs(b['c'][2]) < 45 and b['c'][1] < 20 or b['tag'] in ('Chair', 'Table')):
            x, y, z, w = b['q']; g = Gift(b['c'][0], b['c'][2], *(np.array(b['h']) * 2)[[0, 1, 2]], yaw=float(np.degrees(2 * np.arctan2(y, w))), y=b['c'][1] - b['h'][1], name=b['tag'] or 'Button'); out.append(g)
    return out

TREE, TABLE, SEAT = (-38, 42, -42, 38), (-27, 3, -118, -78), (-27, -1, -133, -106)                      # x0, x1, z0, z1 of the three heaps
START, HOST, BUTTON = np.array([20., 15]), np.array([13.9, 12.8]), np.array([-17., 17])
def line(p, a, b): a, b = np.array(a, float), np.array(b, float); d = b - a; t = np.clip((p - a) @ d / (d @ d), 0, 1); return np.linalg.norm(p - a - np.outer(t, d), axis=1)
def rim(g, n=7):
    q = g.foot(); q = q if len(q) == 4 else np.array([q.min(0), [q[:, 0].max(), q[:, 1].min()], q.max(0), [q[:, 0].min(), q[:, 1].max()]]); return np.concatenate([q[i] + (q[(i + 1) % 4] - q[i]) * np.linspace(0, 1, n)[:, None] for i in range(4)] + [[q.mean(0)]])
def free_room(g):
    """names the place this present would be in the way of, or ''"""
    p = rim(g)
    if np.hypot(*p.T).min() < 6.1: return 'the ring round the trunk'
    if line(p, (0, 0), (36, 27)).min() < 3.05: return 'the way from the start to the trunk'
    if np.linalg.norm(p - START, axis=1).min() < 5 or line(p, START, (33, 24.8)).min() < 3.8: return 'the start and its camera'
    if np.linalg.norm(p - HOST, axis=1).min() < 3: return 'the host'
    if np.linalg.norm(p - BUTTON, axis=1).min() < 7.6 or line(p, (-17, 17), (-1, 1)).min() < 2.4: return 'the garland\'s button'
    if g.top > 10.6 and np.linalg.norm(p - (13, -8.5), axis=1).min() < 3.6: return 'the big present, where avatars are made'
    if g.top > 9.4 and np.linalg.norm(p - (6.1, -4), axis=1).min() < 2: return 'the old toy'
    return ''

# ---------------------------------------------------------------- the big ones

def laid():
    """(present, 'on' = falls onto what is below). The old ones: big (13, -8.5) top 10.5, middle (14, -1) top 7, small (14, 6) top 3.5"""
    G = Gift; out = []; add = lambda *a, **k: out.append(G(*a, **k))
    # South: from the start over the small, the middle and the big old one to the first branch
    add(19.4, 5.7, 4.8, 1.9, 4.4, 6, GREEN, red, CROSS, E, step='S1'); add(19.5, 1.1, 4.6, 5.3, 3.9, -3, STRIPE, green, CROSS, S, step='S3'); add(19.5, -3.3, 4.6, 8.8, 4.5, 2, RED, ivory, CROSS, E, step='S5')
    # East: a wing that runs out on the carpet
    add(29.9, -9.8, 5.8, 2.4, 5.4, -8, GOLD, green, CROSS, E, step='E1'); add(24.2, -9.3, 5, 4.9, 5.6, 4, BLUE, silver, CROSS, N, step='E2'); add(18.7, -8.8, 5, 7.9, 5.6, -2, GREEN, gold, CROSS, N, step='E3')
    add(24.8, -3.6, 5.2, 6.8, 5, 8, CREAM, red); add(30.8, -3.6, 5.2, 3.6, 5.2, 0, WINE, gold, ROUND, TOP); add(25.4, 2, 6.2, 3.2, 4.6, -10, KRAFT, red); add(20, -15.6, 6.4, 6.2, 5.6, 6, WINE, ivory); add(26.4, -16, 5, 3.4, 5, 18, RED, green)
    add(13.4, -14.4, 5.4, 5.4, 4.8, -2, STRIPE, gold); add(33.6, 3.2, 10.8, 1.5, 2.2, 64, BLUE, gold, TWO, NO)
    # North: the wing toward the window; the last one stands right under the second branch, a lower one before it
    add(4.8, -29.6, 5.8, 2.6, 5.2, 8, CREAM, green, CROSS, N, step='N1'); add(3, -24.2, 5.4, 5.2, 5, -5, RED, gold, CROSS, W, step='N2'); add(4, -18.9, 5.4, 7.8, 5, 3, GOLD, red, CROSS, E, step='N3')
    add(1.5, -13.4, 5.6, 5.4, 5.4, -3, BLUE, silver, CROSS, N); add(1.5, -13.4, 5.4, 4.9, 5.2, 2, GREEN, ivory, CROSS, W, step='N4'); add(6.9, -12.5, 4.7, 6.8, 5.4, 1, WINE, gold, CROSS, N); add(6.9, -12.5, 4.5, 5.8, 5.2, -2, RED, ivory, CROSS, N, step='N5')
    add(7.3, -8.1, 4.4, 6.1, 2.8, 2, KRAFT, red, CROSS, S); add(7.3, -8.1, 4.2, 4.3, 2.7, -2, CREAM, green, CROSS, S)
    add(10.4, -20.8, 5.6, 4.2, 5.4, 12, KRAFT, green); add(10.8, -27, 4.8, 2.8, 4.8, 0, RED, gold, ROUND, TOP); add(-3.2, -27.4, 4.8, 3.6, 5, 14, GREEN, gold)
    # West: along the back of the tree, up to the northern ones
    add(-20.4, -17.4, 5.6, 2.5, 5.4, 9, STRIPE, green, CROSS, W, step='W1'); add(-15, -16, 5, 5.1, 5.4, -3, GOLD, green, CROSS, N, step='W2'); add(-9.6, -15.2, 5, 7.6, 5.2, 3, CREAM, red, CROSS, N, step='W3'); add(-4.2, -14.2, 4.8, 9.2, 4.8, -2, RED, gold, CROSS, N, step='W4')
    add(-9.6, -20.6, 5.8, 4.4, 5, -10, BLUE, gold)
    # beside the cabinet
    add(-13.2, -2.8, 6.8, 7.4, 6.4, 9, RED, gold); add(-20.6, -3.8, 5.4, 4.6, 5.6, -13, GREEN, ivory); add(-14.4, 4.6, 5, 4.2, 5, -16, WINE, gold); add(-21, -10, 5, 3.2, 4.4, 28, KRAFT, red); add(-26.6, -5.6, 4.8, 2.4, 4.6, 0, BLUE, silver, ROUND, TOP); add(-13.2, -2.8, 4.6, 2.9, 4.6, -20, STRIPE, green)
    # left of the start: the pile one sees first
    add(-.2, 14.2, 7.4, 8, 7, 13, GOLD, red, CROSS, S, step='L4'); add(6.3, 16.2, 5.2, 5.4, 5.4, -12, RED, gold, CROSS, S, step='L3'); add(7.6, 22.3, 4.8, 2.7, 4.8, 20, BLUE, silver, CROSS, S, step='L2'); add(-6.6, 17.8, 5, 6.2, 5, -8, CREAM, green)
    add(.9, 22, 6.4, 3.4, 5.4, -6, GREEN, red); add(-5.4, 24.4, 4.6, 3, 4.6, 0, STRIPE, gold, ROUND, TOP); add(-.2, 14.2, 5, 2.8, 4.8, -8, WINE, gold, CROSS, S, step='L5'); add(7.8, 28.4, 5, 1.6, 4, -28, KRAFT, green)
    return out

def leaning():
    """flat ones that lean against big ones: (middle of the big one, its side, along it, width, length, thickness, tilt, paper, ribbon)"""
    return [((14, -1), W, .3, 4.4, 5.8, .9, 17, CREAM, red), ((20, -15.6), N, .5, 4.4, 5.8, .8, 17, BLUE, silver), ((-13.2, -2.8), N, .3, 4, 5.4, .8, 17, GOLD, red), ((-9.6, -20.6), N, -1.1, 3.4, 4.8, .7, 20, RED, ivory), ((-6.6, 17.8), N, -.7, 3.4, 5, .8, 16, BLUE, gold)]

def table_way():
    """Nine steps of presents beside the chair, the seat, five more on it, the cloth. Rows go up from the side one sees them from."""
    G = Gift; out = []; add = lambda *a, **k: out.append(G(*a, **k))
    add(-5.8, -89.0, 6.6, 2.8, 6, 4, GREEN, red, CROSS, S, step='T1'); add(-12.8, -89.6, 6.2, 5.6, 6, -3, RED, gold, CROSS, S, step='T2'); add(-19.8, -89.8, 6.4, 8.4, 6.2, 2, GOLD, red, CROSS, S, step='T3')
    add(-20.4, -96.5, 6.6, 6, 6.2, -3, CREAM, green, CROSS, W); add(-20.4, -96.5, 6.3, 5.2, 6, 1, BLUE, silver, CROSS, W, step='T4')
    add(-13.4, -96.4, 6.4, 7.4, 6.2, 3, STRIPE, green); add(-13.4, -96.4, 6.2, 6.6, 6, -2, GREEN, ivory, CROSS, S, step='T5'); add(-6.5, -96.2, 6.4, 8.8, 6.4, -4, WINE, gold, CROSS, E); add(-6.5, -96.2, 6.2, 7.9, 6.1, 1, RED, ivory, CROSS, S, step='T6')
    add(-6.7, -103.5, 6.6, 9.8, 6.2, 3, BLUE, gold, CROSS, E); add(-6.7, -103.5, 6.4, 9.7, 6, 0, GOLD, green, CROSS, E, step='T7')
    add(-13.6, -103.5, 6.4, 8, 6.2, -3, RED, gold); add(-13.6, -103.5, 6.2, 7.6, 6, 3, KRAFT, red); add(-13.6, -103.5, 6.1, 6.6, 6, -2, CREAM, red, CROSS, S, step='T8')
    add(-20.6, -103.5, 6.6, 8.8, 6.2, 3, GREEN, gold); add(-20.6, -103.5, 6.3, 8.6, 6, -4, WINE, ivory, CROSS, W); add(-20.6, -103.5, 6.2, 7.6, 6, 1, STRIPE, gold, CROSS, W, step='T9')
    y = 27.
    add(-6.4, -112.9, 6.6, 3.02, 6, 2, RED, gold, CROSS, W, y=y, step='U1'); add(-6.4, -119.3, 6.6, 6.04, 6, -2, BLUE, silver, CROSS, W, y=y, step='U2'); add(-6.9, -126.2, 7.2, 4.8, 6.8, 2, GREEN, gold, CROSS, W, y=y); add(-6.9, -126.2, 7, 4.26, 6.6, -2, CREAM, green, CROSS, W, y=y, step='U3')
    add(-14.9, -126.4, 7.8, 6.6, 6.6, -2, GOLD, red, CROSS, S, y=y); add(-14.9, -126.4, 7.6, 5.48, 6.4, 1, STRIPE, green, CROSS, S, y=y, step='U4'); add(-23.4, -126.4, 8.4, 8, 6.8, 1, RED, ivory, CROSS, S, y=y); add(-23.4, -126.4, 8.3, 7.1, 6.6, -1, WINE, gold, CROSS, S, y=y, step='U5')
    add(-5.7, -131.4, 4.4, 5.6, 2.5, 3, KRAFT, red, CROSS, W, y=y); add(-10.9, -131.5, 4.6, 2.7, 2.4, -4, BLUE, gold, y=y); add(-17.4, -131.5, 3, 2, 2.2, 8, RED, green, y=y)      # behind them, up again for who falls there
    add(-34.4, -133.4, 3.4, 2.4, 3.2, 14, GREEN, red, y=45.12); add(-32.6, -110.8, 2.4, 1.8, 2.4, -20, GOLD, red, y=45.12)          # beside the plate, not on it
    return out

# ---------------------------------------------------------------- falling and filling

class Heap:
    def __init__(s, still): s.still = still; s.all = []; s.near = {}
    def others(s, g, r=0):
        far = lambda o: math.hypot(o.h[0], o.h[2]) + (o.h[1] if o.tilt else 0); m = far(g) + r; return [o for o in s.still + s.all if o is not g and math.hypot(o.c[0] - g.c[0], o.c[2] - g.c[2]) < far(o) + m]
    def drop(s, g, floor=0.):
        """lets it fall on what is below -> the ones it rests on"""
        p = g.foot(-.02); best = floor; on = []
        for o in s.others(g):
            if o.tilt or level(p, o.foot(-.02)) > 0 or o.top < floor: continue
            if o.top > best + .02: best, on = o.top, [o]
            elif abs(o.top - best) <= .02: on.append(o)
        g.c[1] = best + g.h[1]; return on
    def rests(s, g, on):
        """no more than a little hangs over"""
        if not on: return True
        p = rim(g, 5); inside = np.zeros(len(p), bool)
        for o in on: q = (np.c_[p[:, 0], np.zeros(len(p)), p[:, 1]] - o.c * (1, 0, 1)) @ o.R; k = o.h[0] if o.band == ROUND else 0; inside |= (np.hypot(q[:, 0], q[:, 2]) < k + .25) if k else (np.abs(q[:, [0, 2]]) < o.h[[0, 2]] + .35).all(1)
        return inside.mean() > .86
    def below(s, g): return [o for o in s.others(g) if not o.tilt and abs(o.top - g.low) < .03 and level(g.foot(-.02), o.foot(-.02)) == 0]
    def fits(s, g): return all(clash(g, o) < .015 for o in s.others(g))
    def gaps(s, g, wall=2.6):
        """gaps between .72 and 2 u beside something high would catch him"""
        for o in s.others(g, 2.4):
            if o.tilt or g.tilt or min(o.top, g.top) - max(o.low, g.low) < .4 or min(o.top, g.top) < wall: continue
            d = level(g.foot(), o.foot())
            if .7 < d < 1.9: return False
        return True

def loosen(gifts, still, gap=.09):
    """pushes those that stand on the floor apart until there is a thin gap between them; what stands on one of them (same middle) goes with it"""
    base = {}; low = []
    for g in gifts:
        k = (g.c[0], g.c[2])
        if k in base: base[k].append(g)
        else: base[k] = [g]; low.append(g)
    wide = {id(g): max(np.abs(o.foot() - g.c[[0, 2]]).max() for o in base[g.c[0], g.c[2]]) for g in low}; groups = [base[g.c[0], g.c[2]] for g in low]; at = np.array([g.c[[0, 2]] for g in low])
    fixed = [o for o in still if o.name != 'Table' or o.h[1] > 3]
    def push(p, q):
        """the shortest way out of an overlap of two outlines, for the first"""
        best = None
        for a, b, sign in ((p, q, -1), (q, p, 1)):
            for i in range(len(a)):
                e = a[(i + 1) % len(a)] - a[i]; n = np.array([e[1], -e[0]]); n = n / (np.linalg.norm(n) or 1); n = n * (-1 if ((a - a[i]) @ n).max() > 1e-6 else 1); d = gap - ((b - a[i]) @ n).min()
                if best is None or d < best[0]: best = (d, n * sign)
        return best[1] * best[0] if best[0] > 1e-4 else np.zeros(2)
    for turn_ in range(400):
        moved = 0
        for i, a in enumerate(groups):
            for b in groups[:i] + [[o] for o in fixed]:
                m = np.zeros(2)
                for g in a:
                    for o in b:
                        if min(g.h[1] * 2 + 0, 1) and np.linalg.norm(g.c[[0, 2]] - o.c[[0, 2]]) < np.hypot(*g.h[[0, 2]]) + np.hypot(*o.h[[0, 2]]) + gap: d = push(g.foot(), o.foot()); m = d if np.linalg.norm(d) > np.linalg.norm(m) else m
                l = np.linalg.norm(m)
                if l < 1e-3: continue
                moved = max(moved, l); still_ = b[0] in fixed
                for g in a: g.c[[0, 2]] += m * (1. if still_ else .52)
                if not still_:
                    for g in b: g.c[[0, 2]] -= m * .52
        if moved < 2e-3: break
    return turn_

def swell(heap, gifts, most=.95, gap=.07):
    """lets the big ones grow sideways toward each other, so that only thin gaps stay between them (for letters, not for him)"""
    grown = {}
    for last in (False, False, False, True):
        for g in gifts:
            if g.band == ROUND: continue
            for ax in (0, 2):
                for sg in (-1, 1):
                    dir = g.R[:, ax] * sg; c, h = g.c.copy(), g.h.copy(); left = most - grown.get((id(g), ax, sg), 0)
                    def fits(e): g.c = c + dir * e / 2; g.h = h.copy(); g.h[ax] = h[ax] + e / 2; return all(clash(g, o) < 0 for o in heap.others(g) if min(o.top, g.top) - max(o.low, g.low) > .05)
                    if left > .02 and fits(.01) and not fits(2.):
                        lo, hi = .01, 2.
                        for _ in range(12): m = (lo + hi) / 2; lo, hi = (m, hi) if fits(m) else (lo, m)
                        e = min(left, max(0, (lo - gap) * (1 if last else .5))); fits(e)
                        if e > 0 and (free_room(g) or not heap.rests(g, heap.below(g))): e = 0
                    else: e = 0
                    if e > 0: grown[id(g), ax, sg] = most - left + e
                    else: g.c, g.h = c, h

def fill(heap, rng, area, floor=0., cells=24):
    """slim presents that stand in what is still wide enough for him to fall into"""
    made = 0
    for _ in range(5):
        new = 0
        for x, z, y, deep, n in crevices(heap, area, floor):
            if n < cells: continue
            best = None
            near = sorted((o for o in heap.all + heap.still if not o.tilt and o.top > y + 1 and o.band != ROUND), key=lambda o: level(np.array([[x, z]] * 2), o.foot()))[:3]
            for yaw in {o.yaw for o in near}:
                for dx, dz in ((0, 0), (.3, 0), (-.3, 0), (0, .3), (0, -.3), (.6, .2), (-.6, -.2), (.2, .6), (-.2, -.6)):
                    g = Gift(x + dx, z + dz, .5, max(1.2, deep - rng.uniform(.4, 1.3)), .5, yaw, y=y + .01)
                    if not heap.fits(g): continue
                    size = {(0, 1): 0, (0, -1): 0, (2, 1): 0, (2, -1): 0}; live = set(size)
                    while live:                                                       # it grows on all sides until it touches, 5 u long at the most
                        for ax, sg in list(live):
                            c, h = g.c.copy(), g.h.copy(); g.c = c + g.R[:, ax] * sg * .06; g.h[ax] += .06
                            if g.h[ax] > (2.1 if g.h[2 - ax] < 1 else 1.5) or not all(clash(g, o) < -.05 for o in heap.others(g) if o.top > g.low + .05): g.c, g.h = c, h; live.discard((ax, sg))
                    if min(g.h[0], g.h[2]) >= .28 and (best is None or g.h[0] * g.h[2] > best.h[0] * best.h[2]): best = g
            if best is None: continue
            on = heap.drop(best, floor); paper = int(rng.choice(FINE if min(best.h) < .7 else range(8))); best.paper, best.ribbon = paper, int(rng.choice(FITS[paper])); best.bow = NO; best.band = TWO if max(best.h[0], best.h[2]) > 1.6 and rng.random() < .5 else CROSS
            if free_room(best) or not heap.fits(best) or not heap.rests(best, on): continue
            heap.all.append(best); new += 1
        made += new
        if not new: break
    return made

def scatter(heap, rng):
    """small presents: beside the big ones, in front of them, on those that carry no steps"""
    steps = [o for o in heap.still + heap.all if o.step or o.name == 'Gift']                  # nothing on the ways: his feet need the room
    hosts = [o for o in heap.all if o.c[1] < 20 and o.c[2] > -40] + [o for o in heap.still if o.name == 'Gift']; count = dict(floor=0, top=0); want = dict(floor=16, top=11); used = {}
    for _ in range(9000):
        if count['floor'] >= want['floor'] and count['top'] >= want['top']: break
        kind = 'floor' if rng.random() < .6 else 'top'; o = hosts[rng.integers(len(hosts))]
        if count[kind] >= want[kind] or used.get((id(o), kind), 0) >= (3 if kind == 'floor' else 2) or o.tilt: continue
        big = rng.random(); a = 1.5 + 2.9 * big ** 1.5; w, h, d = a * rng.uniform(.8, 1.25), a * rng.uniform(.45, 1.15), a * rng.uniform(.8, 1.25); band, paper = CROSS, int(rng.integers(8))
        if rng.random() < .12: w, d, h, band = 3.6 * rng.uniform(.8, 1.3), 1.5, 1.5, TWO
        elif rng.random() < .1 and a > 1.8: d = w; band = ROUND
        if min(w, d) < 1.4 or h < .9: continue
        if band == TWO: paper = int(rng.choice(FINE))
        yaw = o.yaw + rng.choice([0, 0, 45, 90]) + rng.normal(0, 14); ribbon = int(rng.choice(FITS[paper]))
        if kind == 'floor':
            side = rng.integers(4); out = np.array([(0, 0, 1), (1, 0, 0), (0, 0, -1), (-1, 0, 0)][side], float); along = np.array([out[2], 0, out[0]]); deep = o.h @ np.abs(out); wide = o.h @ np.abs(along)
            p = o.c + o.R @ (out * (deep + max(w, d) / 2 + rng.uniform(.05, .7)) + along * rng.uniform(-wide, wide)); x, z = p[0], p[2]
        else: p = o.c + o.R @ (o.h * (rng.uniform(-.6, .6), 0, rng.uniform(-.6, .6))); x, z = p[0], p[2]
        g = Gift(x, z, w, h, d, yaw, paper, ribbon, band, TOP if h < 3.4 and band != TWO else NO); on = heap.drop(g); r = np.hypot(x, z)
        if (kind == 'floor') != (not on) or r > 36 or g.top > (12.4 if r < 18 else 9) or not heap.rests(g, on) or any(o in steps for o in on) or free_room(g) or not heap.fits(g) or not heap.gaps(g, 1.9): continue
        if kind == 'floor' and any(o2.step and o2.top <= 2.9 and level(g.foot(), o2.foot()) < 1.6 for o2 in heap.all): continue      # the first step of every way stays open
        heap.all.append(g); count[kind] += 1; used[id(o), kind] = used.get((id(o), kind), 0) + 1
    print('  small ones', count); return heap

def by_the_table(heap, rng):
    """a few small ones round the foot of the pile"""
    for x, z, w, h, d, yaw, p, r, b in ((-1.1, -93.8, 2.6, 2.2, 2.6, 24, CREAM, red, CROSS), (-.9, -98.2, 3.4, 3, 3.4, 0, STRIPE, green, ROUND), (-1.2, -103.4, 3, 2.6, 3.2, -12, RED, gold, CROSS), (-25.7, -94.2, 2.4, 1.8, 3, 9, KRAFT, green, CROSS), (-25.9, -100.2, 2.8, 3.4, 2.8, -7, RED, silver, CROSS), (-25.2, -88.8, 3, 2.4, 3, 0, WINE, gold, ROUND), (-16.4, -84.8, 2.4, 1.7, 2.2, 30, BLUE, silver, CROSS)):
        g = Gift(x, z, w, h, d, yaw, p, r, b); on = heap.drop(g)
        while on or not heap.fits(g): g.c += np.sign(g.c - (-13.4, 0, -96)) * ((0, 0, .1) if x == -16.4 else (.1, 0, 0)); on = heap.drop(g)     # beside the pile
        assert not on and heap.fits(g), ('by the table', x, z, [(o.name or o.step, clash(g, o)) for o in heap.others(g) if clash(g, o) > .015]); heap.all.append(g)

def build():
    rng = np.random.default_rng(SEED); heap = Heap(furniture())
    first = laid(); loosen(first, heap.still)
    for g in first:
        on = heap.drop(g); where = free_room(g); bad = [(o.step or o.name or o.c.round(1).tolist(), round(clash(g, o), 2)) for o in heap.others(g) if clash(g, o) > .015]
        assert heap.rests(g, on) and not where and not bad, ('laid', g.step, g.c.round(1).tolist(), 'rests', heap.rests(g, on), where, bad); heap.all.append(g)
    swell(heap, list(heap.all))
    for (x, z), side, along, w, l, thick, tilt, p, r in leaning():
        o = min((o for o in heap.all + heap.still if o.low < .1), key=lambda o: np.hypot(o.c[0] - x, o.c[2] - z)); out = o.R @ {S: (0, 0, 1.), E: (1., 0, 0), N: (0, 0, -1.), W: (-1., 0, 0)}[side]; ahead = -out
        q = o.c + out * (np.abs(out @ o.R) @ o.h + 3.4) + np.cross(out, (0, 1, 0)) * along; g = Gift(q[0], q[2], w, l, thick, np.degrees(np.arctan2(ahead[0], ahead[2])), p, r, CROSS, N, tilt=tilt); g.c[1] = np.cos(np.radians(tilt)) * l / 2 + np.sin(np.radians(tilt)) * thick / 2; far = 0
        for _ in range(12):
            if heap.fits(g): break
            g.c += ahead * .2
        assert heap.fits(g), ('leaning', x, z, 'no room', [(o.c.round(1).tolist(), round(clash(g, o), 2)) for o in heap.others(g) if clash(g, o) > .015])
        while heap.fits(g) and far < 4.5: g.c += ahead * .02; far += .02     # pushed forward until it touches
        g.c -= ahead * .02; assert far < 4.5 and not free_room(g), ('leaning', x, z, far, free_room(g)); heap.all.append(g)
    n = len(heap.all); a = fill(heap, rng, TREE); scatter(heap, rng); a += fill(heap, rng, TREE); m = len(heap.all)
    way = table_way(); loosen([g for g in way if g.c[1] < 27], [o for o in heap.still if o.name == 'Chair']); loosen([g for g in way if 27 < g.c[1] < 45], [o for o in heap.still if o.name == 'Chair' and o.top > 45])
    for g in way:
        floor = g.c[1] - g.h[1]; on = heap.drop(g, floor); bad = [(o.step or o.name or o.c.round(1).tolist(), round(clash(g, o), 2)) for o in heap.others(g) if clash(g, o) > .015]; assert not bad, ('table', g.step, g.c.round(1).tolist(), bad); heap.all.append(g)
    swell(heap, heap.all[m:]); by_the_table(heap, rng); b = fill(heap, rng, TABLE) + fill(heap, rng, SEAT, 27.); print('  under the tree', m, '(by hand', n, ', slim ones between them', a, ') to the table', len(heap.all) - m, '(slim', b, ')'); return heap

WAYS = {'south': ['S1', 'OS', 'S3', 'OM', 'S5', 'OL'], 'east': ['E1', 'E2', 'E3', 'OL'], 'north': ['N1', 'N2', 'N3', 'N4', 'N5'], 'west': ['W1', 'W2', 'W3', 'W4', 'N4', 'N5'], 'pile': ['L2', 'L3', 'L4', 'L5'], 'table': [f'T{i}' for i in range(1, 10)] + ['Seat'] + [f'U{i}' for i in range(1, 6)] + ['Cloth']}
def ways(heap):
    """id -> [(x, z, top)...]: the middle of the steps, for the test page too"""
    at = {g.step: (g.c[0], g.c[2], g.top, g) for g in heap.all if g.step}; old = sorted((g for g in heap.still if g.name == 'Gift'), key=lambda g: g.top)
    for k, g in zip(('OS', 'OM', 'OL'), old): at[k] = (g.c[0], g.c[2], g.top, g)
    seat = next(g for g in heap.still if g.name == 'Chair' and abs(g.top - 27) < .1); cloth = max((g for g in heap.still if g.name == 'Table'), key=lambda g: g.h[0] * g.h[2]); at['Seat'] = (-19, -113, 27., seat); at['Cloth'] = (-34, -125.5, cloth.top, cloth)
    return {k: [at[s] for s in v] for k, v in WAYS.items()}
def check(heap):
    for name, w in ways(heap).items():
        y = 0; print('  way', name, end=': ')
        for i, (x, z, top, g) in enumerate(w):
            far = level(g.foot(1.5 if g.name == 'Table' else 0), w[i - 1][3].foot()) if i else 0; print(f'{top:.1f}', end=' '); assert -.01 < top - y <= 3.05 and far < 1.6 and min(g.h[0], g.h[2]) >= 1.6, (name, i, 'up', top - y, 'across', far, 'half', g.h); y = top
            busy = [o for o in heap.all if o is not g and abs(o.low - top) < .05 and level(o.foot(), g.foot()) == 0]; assert not busy or name == 'pile' or g.name in ('Chair', 'Table'), (name, i, 'something stands on it', busy[0].c)
        print()
    for i, a in enumerate(heap.all):
        for b in heap.all[:i]:
            if np.linalg.norm(a.c - b.c) < np.linalg.norm(a.h) + np.linalg.norm(b.h): assert clash(a, b) < .02, ('stick in each other', a.c, b.c, clash(a, b))

def crevices(heap, area, floor=0., step=.12):
    """places he could fall into and hardly get out of: .8 to 2 u wide and deeper than a jump -> [(x, z, bottom, depth, cells)]"""
    x0, x1, z0, z1 = area; X, Z = np.meshgrid(np.arange(x0, x1, step), np.arange(z0, z1, step)); p = np.stack([X, np.zeros_like(X), Z], -1); high = np.full(X.shape, floor); near = [o for o in heap.still + heap.all if x0 - 5 < o.c[0] < x1 + 5 and z0 - 5 < o.c[2] < z1 + 5 and o.top > floor]
    for o in near:
        for c, h, R in o.solid():
            if o.tilt: q = o.foot(); q = np.array([q.min(0), q.max(0)]); inside = (X > q[0, 0]) & (X < q[1, 0]) & (Z > q[0, 1]) & (Z < q[1, 1])
            else: q = (p - c * (1, 0, 1)) @ R; inside = (np.abs(q[..., 0]) < h[0]) & (np.abs(q[..., 2]) < h[2])
            high = np.where(inside & (o.low < 60), np.maximum(high, o.top), high)
    def wide(r):
        n = int(np.ceil(r / step)); out = high.copy()
        for i in range(-n, n + 1):
            for j in range(-n, n + 1):
                if np.hypot(i, j) * step <= r: out = np.maximum(out, np.roll(high, (i, j), (0, 1)))
        return out
    he, room = wide(.4), wide(.95)
    n = int(np.ceil(.95 / step)); low = room.copy()                                  # opened up again: how deep somebody twice as wide could stand here
    for i in range(-n, n + 1):
        for j in range(-n, n + 1):
            if np.hypot(i, j) * step <= .6: low = np.minimum(low, np.roll(room, (i, j), (0, 1)))
    bad = low - he > 2.5; out = []; seen = np.zeros_like(bad)
    for i, j in zip(*np.nonzero(bad)):
        if seen[i, j]: continue
        seen[i, j] = True; todo = [(i, j)]; cells = []
        while todo:
            a, b = todo.pop(); cells.append((a, b))
            for c, d in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                if 0 <= c < bad.shape[0] and 0 <= d < bad.shape[1] and bad[c, d] and not seen[c, d]: seen[c, d] = True; todo.append((c, d))
        a = np.array(cells); out.append((X[0, a[:, 1]].mean(), Z[a[:, 0], 0].mean(), he[a[:, 0], a[:, 1]].min(), (low - he)[a[:, 0], a[:, 1]].max(), len(cells)))
    return sorted(out, key=lambda o: -o[4])

# ---------------------------------------------------------------- soft shade

class Light:
    """how much of the light from everywhere reaches a point: rays against all boxes and the trunk"""
    def __init__(s, solids, reach=16.): s.c, s.h, s.R = (np.array([b[i] for b in solids]) for i in range(3)); s.reach = reach
    def look(s, p, n, rays=64):
        k = np.arange(rays) + .5; r = np.sqrt(k / rays); a = np.pi * (1 + 5 ** .5) * k; d0 = np.c_[r * np.cos(a), r * np.sin(a), np.sqrt(1 - k / rays)]; out = np.ones(len(p))
        for at in range(0, len(p), 200):
            q, m = p[at:at+200], n[at:at+200]; h = np.where(np.abs(m[:, 1:2]) > .9, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(h, m); t /= np.linalg.norm(t, axis=1, keepdims=True); b = np.cross(m, t); d = d0[None, :, :1] * t[:, None] + d0[None, :, 1:2] * b[:, None] + d0[None, :, 2:] * m[:, None]; near = np.full(d.shape[:2], s.reach)
            for c, h, R in zip(s.c, s.h, s.R):
                o = (q - c) @ R; keep = np.linalg.norm(np.maximum(np.abs(o) - h, 0), axis=1) < s.reach
                if not keep.any(): continue
                e = d[keep] @ R; o = o[keep][:, None]; u = (-h - o) / e; v = (h - o) / e; lo = np.minimum(u, v).max(2); hi = np.maximum(u, v).min(2); hit = (hi > np.maximum(lo, 0)); x = np.where(hit, np.maximum(lo, 0), s.reach); near[keep] = np.minimum(near[keep], x)
            floor = np.where(d[..., 1] < -1e-6, -q[:, None, 1] / np.minimum(d[..., 1], -1e-6), 1e9); near = np.minimum(near, np.maximum(floor, 0) * 2)                  # the carpet gives back a part of it
            out[at:at+200] = 1 - ((1 - near / s.reach) ** 1.5).mean(1)
        return out

FACES = [(0, 1), (0, -1), (1, 1), (1, -1), (2, 1), (2, -1)]        # +x -x +y -y +z -z; gifts.js counts the corners in the same order: u = next axis, v = the one after it; (-u-v, +u-v, +u+v, -u+v)
def shade(heap):
    solids = [b for o in heap.still + heap.all for b in o.solid()] + [(np.array([0, 75., 0]), np.array([1.6, 75, 1.6]), np.eye(3)), (np.array([0, .6, 0]), np.array([4., .6, 4]), np.eye(3))]; light = Light(solids); P, D = [], []
    for g in heap.all:
        k = .72 if g.band == ROUND else 1; R = g.R
        for ax, sg in FACES:
            u, v = (ax + 1) % 3, (ax + 2) % 3; n = np.zeros(3); n[ax] = sg
            for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                q = np.zeros(3); q[ax] = sg * (g.h[ax] * (k if ax != 1 else 1) + .12); inset = lambda a: max(g.h[a] * (k if a != 1 else 1) - .35, g.h[a] * .5); q[u] = i * inset(u); q[v] = j * inset(v); P.append(g.c + R @ q); D.append(R @ n)
    a = light.look(np.array(P), np.array(D)).reshape(-1, 24)
    for g, x in zip(heap.all, a): g.shade = ''.join('0123456789abcdefghijklmnopqrstuvwxyz'[int(round(v * 35))] for v in np.clip(x, 0, 1))
    return light, a

FLOORS = [(1.5, -1., 80, (0, 0, 320)), (-13.5, -94., 40, (320, 0, 160))]           # middle x, z, side in u; place in the picture (x, y, side in px). The rest of it: (320, 160, 64) one soft square, for a present that stands on another one
def floor_picture(heap):
    from PIL import Image
    pic = np.zeros((320, 512)); boxes = [b for o in heap.still if o.name in ('Gift', 'Button') for b in o.solid()] + [b for o in heap.all for b in o.solid()]
    for x, z, side, (px, py, n) in FLOORS:
        near = [b for b in boxes if abs(b[0][0] - x) < side * .75 and abs(b[0][2] - z) < side * .75 and b[0][1] - b[1][1] < 9]; light = Light(near, 11.); m = n // 2; at = (np.arange(m) + .5) / m - .5; X, Z = np.meshgrid(x + at * side, z + at * side); p = np.c_[X.ravel(), np.full(X.size, .05), Z.ravel()]
        a = 1 - light.look(p, np.tile((0., 1, 0), (len(p), 1)), 48).reshape(m, m); edge = np.clip((.5 - np.abs(at)) * 14, 0, 1); a = a * edge[:, None] * edge[None]; pic[py:py+n, px:px+n] = np.array(Image.fromarray((a * 255).astype('u1')).resize((n, n), Image.BICUBIC)) / 255.
    t = np.abs((np.arange(64) + .5) / 32 - 1); f = 1 - np.clip((t - .55) / .43, 0, 1); f = f * f * (3 - 2 * f); pic[160:224, 320:384] = np.outer(f, f)
    im = Image.fromarray((np.clip(pic, 0, 1) * 255).astype('u1')).convert('RGB'); out = os.path.join(WEB, 'tex', 'gifts_shade.webp'); im.save(out, quality=55, method=6); return os.path.getsize(out)

def under(heap):
    """soft squares under those that stand on something, where there is room for one round them"""
    out = []
    for g in heap.all:
        if g.tilt or g.low < .2: continue
        for grow in (.7, .45, .25):
            q = g.foot(grow); o = [o for o in heap.others(g) if not o.tilt and abs(o.top - g.low) < .05 and (np.abs((np.c_[q[:, 0], np.full(4, o.c[1]), q[:, 1]] - o.c) @ o.R)[:, [0, 2]] < o.h[[0, 2]] * (.8 if o.band == ROUND else 1) - .02).all()]
            if o: out.append([g.c[0], g.low, g.c[2], g.h[0] + grow, g.h[2] + grow, g.yaw]); break
    return out

def save(heap):
    r = lambda v, n=2: [round(float(x), n) + 0. for x in v]; rows = [r([*g.c, *g.h, *[(g.yaw + 180) % 360 - 180, g.tilt]]) + [g.paper, g.ribbon, g.band, g.bow, g.shade] for g in heap.all]
    out = os.path.join(WEB, 'data', 'gifts.json'); d = dict(floors=[[x, z, s, *(v / k for v, k in zip((*at, at[2]), (512, 320, 512, 320)))] for x, z, s, at in FLOORS], soft=[320 / 512, 160 / 320, 64 / 512, 64 / 320], under=[r(u) for u in under(heap)], ways={k: [r(p[:3]) for p in w] for k, w in ways(heap).items()}, gifts=rows)
    text = json.dumps(d, separators=(',', ':')).replace('],[', '],\n['); open(out, 'w').write(text); return os.path.getsize(out)

def plan(heap, out):
    from PIL import Image, ImageDraw
    k = 9; im = Image.new('RGB', (1500, 700), '#5a2020'); d = ImageDraw.Draw(im); colours = ['#b02020', '#203a80', '#c08a30', '#1c7a3c', '#ece0c8', '#e08080', '#a07840', '#601828']
    for ox, oz, px, py in ((0, 0, 380, 330), (-15, -108, 1100, 350)):
        f = lambda q: [((x - ox) * k + px, (z - oz) * k + py) for x, z in q]
        for g in sorted(heap.still + heap.all, key=lambda g: g.top):
            if abs(g.c[2] - oz) > 38 or abs(g.c[0] - ox) > 42: continue
            q = g.foot(); q = q if len(q) == 4 else q[[2, 6, 7, 3]]; d.polygon(f(q), fill='#777777' if g in heap.still else colours[g.paper], outline='#ffffff' if g.step else '#000000'); d.text(f([g.c[[0, 2]]])[0], (g.step or '') + f' {g.top:.1f}', fill='#000000' if g.paper == CREAM and g not in heap.still else '#ffffff', anchor='mm')
        if not ox: d.ellipse([*f([(-1.8, -1.8)])[0], *f([(1.8, 1.8)])[0]], fill='#3a2010'); d.line(f([(1.9, -1.3), (12.8, -8.3)]), fill='#00ff00'); d.line(f([(1.57, -1.68), (10.2, -11)]), fill='#00ffff'); d.line(f([(0, 0), (20, 15), (33, 24.8)]), fill='#ffff00'); d.line(f([(-17, 17), (-1, 1)]), fill='#ff00ff')
    im.save(out)

if __name__ == '__main__':
    heap = build()
    if '--plan' in sys.argv: plan(heap, sys.argv[sys.argv.index('--plan') + 1])
    for name, area, floor in (('tree', TREE, 0.), ('table', TABLE, 0.), ('seat', SEAT, 27.)):
        for x, z, y, deep, n in crevices(heap, area, floor):
            if n >= 24: print(f'  crevice {name} at {x:.1f} {z:.1f} from {y:.1f} deep {deep:.1f} cells {n}')
    check(heap); shade(heap); a = save(heap); b = floor_picture(heap); print(len(heap.all), 'presents, gifts.json', a, 'gifts_shade.webp', b)
