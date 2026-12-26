"""Fewer triangles, same shape (numpy and the standard library only). For anybody who makes shapes here.

  keep, tri = simplify(pos, nrm, uv, tri, target=800)            # by number of triangles
  keep, tri = simplify(pos, nrm, uv, tri, error=0.05)            # by how far the surface may move (units)
  new = dict(pos=pos[keep], nrm=nrm[keep], uv=uv[keep], idx=tri) # points are never moved or invented, only left out

Quadric edge collapse (Garland & Heckbert) onto existing points: edges of the texture (uv seams), hard edges and open borders stay what they are,
because a point may only slide along them. extra=(n,k) adds more dimensions that must be kept too, e.g. baked shade * 10: flat walls then keep
their points only where the shade changes.
  subdivide(arrays, tri, longest): splits edges longer than `longest` (no cracks), so that shade can be baked into flat surfaces.
  lathe(pos, ..., sides, error): a turned shape (glass, plate, bowl) made anew with fewer sides and rings: answers new pos, nrm, uv, tri."""
import heapq
import numpy as np

def _unique(rows):
    a = np.ascontiguousarray(rows); _, first, back = np.unique(a, axis=0, return_index=True, return_inverse=True); return first, back.reshape(-1)

def simplify(pos, nrm, uv, tri, target=None, error=None, extra=None, normal_guard=.25):
    pos = np.asarray(pos, float); n = len(pos); tri = np.asarray(tri, np.int64); size = float((pos.max(0) - pos.min(0)).max()) or 1
    uv = np.zeros((n, 2)) if uv is None else np.asarray(uv, float); nrm = np.asarray(nrm, float)
    # wedges: points that differ in something; spots: points that differ in place
    key = np.round(np.hstack([pos / size * 2e4, nrm * 20, uv * 2000])).astype(np.int64); wf, wb = _unique(key); sf, sb = _unique(key[wf, :3])
    spot = sb.tolist(); P = pos[wf[sf]]; X = P if extra is None else np.hstack([P, np.asarray(extra, float).reshape(n, -1)[wf[sf]]]); d = X.shape[1]
    T = wb[tri]; S = sb[T]; ok = (S[:, 0] != S[:, 1]) & (S[:, 1] != S[:, 2]) & (S[:, 0] != S[:, 2]); T = T[ok]; faces = [list(t) for t in T.tolist()]
    ns = len(P); at = [set() for _ in range(ns)]; Q = np.zeros((ns, d + 1, d + 1)); alive = len(faces)
    S = S[ok]; a, b, c = X[S[:, 0]], X[S[:, 1]], X[S[:, 2]]
    e1 = b - a; e1 /= np.maximum(np.linalg.norm(e1, axis=1, keepdims=True), 1e-12); e2 = c - a; e2 = e2 - e1 * (e1 * e2).sum(1, keepdims=True); h = np.linalg.norm(e2, axis=1, keepdims=True); e2 /= np.maximum(h, 1e-12)
    area = np.linalg.norm(b - a, axis=1) * h[:, 0] / 2
    A = np.eye(d)[None] - e1[:, :, None] * e1[:, None] - e2[:, :, None] * e2[:, None]; bb = (a * e1).sum(1, keepdims=True) * e1 + (a * e2).sum(1, keepdims=True) * e2 - a
    cc = (a * a).sum(1) - (a * e1).sum(1) ** 2 - (a * e2).sum(1) ** 2
    K = np.zeros((len(S), d + 1, d + 1)); K[:, :d, :d] = A; K[:, :d, d] = bb; K[:, d, :d] = bb; K[:, d, d] = cc; W = np.maximum(area, 1e-9)[:, None, None]; K *= W
    for i in range(3): np.add.at(Q, S[:, i], K)
    weight = np.zeros(ns); [np.add.at(weight, S[:, i], np.maximum(area, 1e-9)) for i in range(3)]
    edges = {}
    for f, s in enumerate(S.tolist()):
        for i in range(3):
            at[s[i]].add(f); u, v = s[i], s[(i + 1) % 3]; edges.setdefault((u, v) if u < v else (v, u), []).append(f)
    # borders: a wall standing on the open edge keeps it in place
    for (u, v), fs in edges.items():
        if len(fs) != 1: continue
        p, q = P[u], P[v]; t = S[fs[0]]; fn = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]]); w = np.cross(q - p, fn); l = np.linalg.norm(w)
        if l < 1e-12: continue
        w /= l; g = np.zeros(d + 1); g[:3] = w; g[d] = -w @ p; k = np.outer(g, g) * float((q - p) @ (q - p)) * 40; Q[u] += k; Q[v] += k
    PL = P.tolist(); XH = np.hstack([X, np.ones((ns, 1))]); stamp = [0] * ns; near = [set() for _ in range(ns)]
    for u, v in edges: near[u].add(v); near[v].add(u)
    heap = []; limit = None if error is None else error * error
    def cost(u, v): x = XH[v]; q = x @ Q[u] @ x + x @ Q[v] @ x; return max(float(q), 0) / (weight[u] + weight[v]) + 1e-7 * float(((P[u] - P[v]) ** 2).sum())
    def push(u, v): heapq.heappush(heap, (cost(u, v), u, v, stamp[u], stamp[v]))
    for u, v in edges: push(u, v); push(v, u)
    def sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
    def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
    goal = 0 if target is None else target; dead = [False] * ns
    while heap and alive > goal:
        e, u, v, su, sv = heapq.heappop(heap)   # u disappears into v
        if dead[u] or dead[v] or stamp[u] != su or stamp[v] != sv: continue
        if limit is not None and e > limit: break
        shared = at[u] & at[v]
        if not shared or len(near[u] & near[v]) > len(shared): continue
        # an open border may only shrink along itself
        if len(shared) > 1:
            count = {}
            for f in at[u]:
                for w in faces[f]:
                    s = spot[w]
                    if s != u: count[s] = count.get(s, 0) + 1
            if any(k == 1 for k in count.values()): continue
        turn = {}; good = True
        for f in shared:
            wu = wv = None
            for w in faces[f]:
                if spot[w] == u: wu = w
                elif spot[w] == v: wv = w
            if turn.setdefault(wu, wv) != wv: good = False
        if not good: continue
        move = at[u] - shared
        for f in move:
            t = faces[f]; w = next(w for w in t if spot[w] == u)
            if w not in turn: good = False; break
            o = [PL[spot[x]] for x in t]; m = [PL[v] if spot[x] == u else PL[spot[x]] for x in t]
            n0 = cross(sub(o[1], o[0]), sub(o[2], o[0])); n1 = cross(sub(m[1], m[0]), sub(m[2], m[0])); l0 = (n0[0]**2+n0[1]**2+n0[2]**2)**.5; l1 = (n1[0]**2+n1[1]**2+n1[2]**2)**.5
            if l1 < 1e-10 or n0[0]*n1[0]+n0[1]*n1[1]+n0[2]*n1[2] < normal_guard * l0 * l1: good = False; break
        if not good: continue
        for f in shared:
            for w in faces[f]: at[spot[w]].discard(f)
            faces[f] = None; alive -= 1
        for f in move: faces[f] = [turn[w] if spot[w] == u else w for w in faces[f]]; at[v].add(f)
        Q[v] += Q[u]; weight[v] += weight[u]; dead[u] = True; at[u] = set()
        for w in near[u]:
            near[w].discard(u)
            if w != v: near[w].add(v); near[v].add(w)
        near[u] = set(); stamp[v] += 1
        for w in list(near[v]):
            if not (at[v] & at[w]): near[v].discard(w); near[w].discard(v); continue
            push(v, w); push(w, v)
    left = np.array([f for f in faces if f is not None], np.int64).reshape(-1, 3); used, back = np.unique(left, return_inverse=True)
    return wf[used], back.reshape(-1, 3)

def subdivide(arrays, tri, longest, scale=(1, 1, 1)):
    """arrays[0] is pos; every array is interpolated. Splits each edge that is longer than `longest` in the middle, again and again."""
    arrays = [np.asarray(a, float) for a in arrays]; tri = np.asarray(tri, np.int64); scale = np.asarray(scale, float)
    while True:
        p = arrays[0] * scale; e = np.stack([tri, np.roll(tri, -1, 1)], 2).reshape(-1, 2); length = np.linalg.norm(p[e[:, 0]] - p[e[:, 1]], axis=1); split = (length > longest * 1.0001)
        if not split.any(): return arrays, tri
        lo = np.sort(e, axis=1); u, back = np.unique(lo[split], axis=0, return_inverse=True); back = back.reshape(-1); n = len(p); mid = np.full(len(e), -1); mid[split] = n + back
        arrays = [np.vstack([a, (a[u[:, 0]] + a[u[:, 1]]) / 2]) for a in arrays]; mid = mid.reshape(-1, 3); out = []; p = arrays[0]
        for t, m in zip(tri.tolist(), mid.tolist()):
            k = sum(x >= 0 for x in m)
            if k == 0: out.append(t); continue
            if k == 3: out += [[t[0], m[0], m[2]], [m[0], t[1], m[1]], [m[2], m[1], t[2]], [m[0], m[1], m[2]]]; continue
            r = next(i for i in range(3) if m[i] >= 0 and (k == 1 or m[(i+1) % 3] >= 0)); a, b, c = t[r], t[(r+1) % 3], t[(r+2) % 3]; x, y = m[r], m[(r+1) % 3]
            out += [[a, x, c], [x, b, c]] if k == 1 else [[x, b, y], [a, x, y], [a, y, c]]
        tri = np.array(out, np.int64)

def lathe(pos, nrm, uv, tri, sides=14, error=.03):
    """A shape turned on a wheel, stored ring by ring: of the outline only the points that matter, set round the axis at equal angles (picking every k-th column gave uneven corners). None when it is not such a shape."""
    pos = np.asarray(pos, float); n = len(pos)
    for around in range(8, 80):
        if n % (around + 1): continue
        rings = n // (around + 1)
        for order in ('ring', 'column'):
            g = np.arange(n).reshape(rings, around + 1) if order == 'ring' else np.arange(n).reshape(around + 1, rings).T
            p = pos[g]; r = np.hypot(p[..., 0], p[..., 2])
            if rings > 2 and np.abs(p[:, 0] - p[:, -1]).max() < 1e-4 and np.ptp(r, axis=1).max() < 1e-3 and np.ptp(p[..., 1], axis=1).max() < 1e-3 and r.max() > 1e-3: break
        else: continue
        break
    else: return None
    line = np.c_[r[:, 0], p[:, 0, 1]]; keep = {0, rings - 1}; todo = [(0, rings - 1)]
    while todo:
        a, b = todo.pop()
        if b - a < 2: continue
        d = line[b] - line[a]; l = np.hypot(*d); q = line[a+1:b] - line[a]; far = np.abs(q[:, 0] * d[1] - q[:, 1] * d[0]) / l if l > 1e-9 else np.hypot(q[:, 0], q[:, 1]); k = int(far.argmax())
        turn = np.linalg.norm(np.diff(line[a:b+1], axis=0), axis=1).min() < 1e-6
        if far[k] > error or turn: k = k + a + 1; keep.add(k); todo += [(a, k), (k, b)]
    keep = sorted(keep); G = g[keep]; N = np.asarray(nrm, float)[G]; U = np.asarray(uv, float)[G]; P = pos[G]; th = np.arctan2(p[r[:, 0].argmax(), :, 2], p[r[:, 0].argmax(), :, 0]); th = np.unwrap(th); way = np.sign(th[-1] - th[0]) or 1; a = th[0] + way * np.linspace(0, 2 * np.pi, sides + 1); c, z = np.cos(a), np.sin(a)
    rad = r[keep, 0]; out = (N[..., 0] * np.cos(th) + N[..., 2] * np.sin(th)).mean(1); up = N[..., 1].mean(1); s = np.linspace(0, 1, sides + 1); m = len(keep)
    pos2 = np.stack([rad[:, None] * c, np.repeat(P[:, :1, 1], sides + 1, 1), rad[:, None] * z], -1); pos2[:, -1] = pos2[:, 0]; nrm2 = np.stack([out[:, None] * c, np.repeat(up[:, None], sides + 1, 1), out[:, None] * z], -1); uv2 = U[:, :1] * (1 - s)[None, :, None] + U[:, -1:] * s[None, :, None]
    I = np.arange(m * (sides + 1)).reshape(m, -1); T = []; f = pos2.reshape(-1, 3); fn = nrm2.reshape(-1, 3)
    for i in range(m - 1):   # one strip of the outline looks one way all round
        q = np.stack([I[i, :-1], I[i, 1:], I[i+1, 1:], I[i+1, :-1]], -1); t = np.vstack([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); k = np.cross(f[t[:, 1]] - f[t[:, 0]], f[t[:, 2]] - f[t[:, 0]]); t, k = t[np.linalg.norm(k, axis=1) > 1e-9], k[np.linalg.norm(k, axis=1) > 1e-9]
        if len(t): T.append(t if (k * fn[t].mean(1)).sum() > 0 else t[:, ::-1])
    T = np.vstack(T); used, back = np.unique(T, return_inverse=True); return f[used], fn[used] / np.maximum(np.linalg.norm(fn[used], axis=1, keepdims=True), 1e-9), uv2.reshape(-1, 2)[used], back.reshape(-1, 3)
