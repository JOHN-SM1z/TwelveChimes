"""Reads the game's own Unity files (scene, shapes, materials) without Unity. Read-only: never writes into the game's folder.

Everything returned is ALREADY in web coordinates (three.js, right-handed): z is mirrored (x, y, -z), triangle winding is reversed.
Raw Unity values (MonoBehaviour text) are in Unity coordinates; use to_web() / quat_to_web() / mat_to_web() for them.

  import unity; s = unity.Scene(); s.nodes -> list of Node (name, path, active, matrix 4x4 numpy, comps)
"""
import os, re, glob
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = next((p for p in (os.path.normpath(os.path.join(HERE, '..', '..', *q)) for q in (('TwelveChimes', 'TwelveChimes'), ('TwelveChimes',))) if os.path.isdir(os.path.join(p, 'Assets'))), '')  # beside the repository, or inside it
P = os.path.join(GAME, 'Assets', '_Project')
WEB = os.path.normpath(os.path.join(HERE, '..', 'web'))
FLIP = np.diag([1., 1., -1., 1.])

def to_web(p): p = np.asarray(p, float).copy(); p[..., 2] *= -1; return p
def quat_to_web(q): x, y, z, w = q; return (-x, -y, z, w)
def mat_to_web(m): return FLIP @ m @ FLIP

def quat_matrix(q):
    x, y, z, w = np.asarray(q, float) / (np.linalg.norm(q) or 1)
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])

def trs(t, q, s):
    m = np.eye(4); m[:3, :3] = quat_matrix(q) * np.asarray(s, float); m[:3, 3] = t; return m

_guids = None
def guids():
    """guid -> path of the asset"""
    global _guids
    if _guids is None:
        _guids = {}
        for m in glob.glob(os.path.join(GAME, 'Assets', '**', '*.meta'), recursive=True):
            k = re.search(r'guid: (\w+)', open(m, encoding='utf-8', errors='ignore').read(400))
            if k: _guids[k.group(1)] = m[:-5]
    return _guids

def grab(pattern, text, default=None):
    m = re.search(pattern, text, re.M); return m.group(1) if m else default
def vec(key, text, default=None):
    """`key: {x: 1, y: 2, z: 3}` -> [1.0, 2.0, 3.0] (also r g b a)"""
    m = re.search(r'\b' + re.escape(key) + r': \{([^}]*)\}', text)
    return [float(v.split(':')[1]) for v in m.group(1).split(',')] if m else default
def num(key, text, default=None):
    v = grab(r'^\s*-?\s*' + re.escape(key) + r': (-?[\d.eE+-]+)\s*$', text); return float(v) if v is not None else default

class Node:
    """One GameObject. comps: list of (type, text); for MonoBehaviour the type is the script's name without .cs"""
    __slots__ = 'id name parent children active self_active layer tag matrix local comps path tid'.split()
    def comp(self, kind): return next((t for k, t in self.comps if k == kind), None)
    def pos(self): return self.matrix[:3, 3]
    def __repr__(self): return f'<{self.path}>'

class Scene:
    def __init__(self, path=os.path.join(P, 'Scenes', 'Stage1_UnderTree.unity')):
        d = re.split(r'^--- !u!(\d+) &(-?\d+)( stripped)?\n', open(path, encoding='utf-8').read(), flags=re.M)
        objs, trans, comps = {}, {}, {}
        g = guids()
        for i in range(1, len(d), 4):
            fid, stripped, body = d[i+1], d[i+2], d[i+3]
            kind = body.split(':', 1)[0]
            if stripped: continue
            if kind == 'GameObject':
                n = Node(); n.id = fid; n.name = grab(r'm_Name: (.*)', body, '').strip(); n.self_active = grab(r'm_IsActive: (\d)', body) == '1'
                n.layer = int(grab(r'm_Layer: (\d+)', body, '0')); n.tag = grab(r'm_TagString: (.*)', body, '').strip(); n.comps = []; n.children = []; n.parent = None; objs[fid] = n
            else:
                go = grab(r'm_GameObject: \{fileID: (-?\d+)', body)
                if kind in ('Transform', 'RectTransform'): trans[fid] = (go, grab(r'm_Father: \{fileID: (-?\d+)', body, '0'), body, kind)
                elif go:
                    if kind == 'MonoBehaviour':
                        s = grab(r'm_Script: \{fileID: -?\d+, guid: (\w+)', body, ''); kind = os.path.basename(g.get(s, 'package:' + s[:8])).replace('.cs', '')
                    comps.setdefault(go, []).append((kind, body))
        self.by_id = objs; self.by_transform = {}
        for tid, (go, _, _, _) in trans.items():
            if go in objs: objs[go].tid = tid; self.by_transform[tid] = objs[go]
        for go, c in comps.items():
            if go in objs: objs[go].comps = c
        self.nodes = []
        done = {}
        def build(tid):
            if tid in done: return done[tid]
            go, father, body, kind = trans[tid]; n = objs.get(go)
            if n is None: return None
            up = build(father) if father in trans else None
            loc = trs(vec('m_LocalPosition', body), vec('m_LocalRotation', body), vec('m_LocalScale', body))
            n.local = mat_to_web(loc); n.parent = up; done[tid] = n
            n.matrix = (up.matrix if up else np.eye(4)) @ n.local; n.active = n.self_active and (up.active if up else True)
            n.path = (up.path + '/' if up else '') + n.name
            if up: up.children.append(n)
            self.nodes.append(n); return n
        for tid in trans: build(tid)
    def find(self, path): return next((n for n in self.nodes if n.path == path), None)
    def all(self, comp): return [n for n in self.nodes if n.comp(comp) is not None]

_formats = {0: ('<f4', 1), 1: ('<f2', 1), 2: ('u1', 255), 3: ('i1', 127), 4: ('<u2', 65535), 5: ('<i2', 32767), 6: ('u1', 1), 7: ('i1', 1), 8: ('<u2', 1), 9: ('<i2', 1), 10: ('<u4', 1), 11: ('<i4', 1)}
class Mesh:
    """pos (n,3), nrm (n,3), uv (n,2), col (n,4) or None, parts: list of (m,3) index arrays, one per material"""
    def __init__(self, pos, nrm, uv, parts, col=None, name=''): self.pos, self.nrm, self.uv, self.parts, self.col, self.name = pos, nrm, uv, parts, col, name

_meshes = {}
def load_mesh(path):
    if path in _meshes: return _meshes[path]
    t = open(path, encoding='utf-8').read(); v = t[t.index('m_VertexData:'):]
    n = int(grab(r'm_VertexCount: (\d+)', v)); raw = bytes.fromhex(grab(r'_typelessdata: ([0-9a-f]*)', v, ''))
    ch = [tuple(int(x) for x in c) for c in re.findall(r'- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)', v)]
    size = {}
    for s, o, f, dim in ch:
        if dim & 15: size[s] = max(size.get(s, 0), o + np.dtype(_formats[f][0]).itemsize * (dim & 15))
    size = {s: (z + 3) // 4 * 4 for s, z in size.items()}; start = {}; at = 0
    for s in sorted(size): start[s] = at; at = (at + size[s] * n + 15) // 16 * 16
    def channel(i):
        if i >= len(ch) or not ch[i][3] & 15: return None
        s, o, f, dim = ch[i]; dim &= 15; ty, div = _formats[f]
        a = np.ndarray((n, dim), np.dtype(ty), raw, start[s] + o, (size[s], np.dtype(ty).itemsize)); return a.astype(np.float32) / div
    idx = np.frombuffer(bytes.fromhex(grab(r'm_IndexBuffer: ([0-9a-f]*)', t, '')), '<u4' if grab(r'm_IndexFormat: (\d)', t) == '1' else '<u2').astype(np.int64)
    parts = []; bpi = 4 if grab(r'm_IndexFormat: (\d)', t) == '1' else 2
    for first, count, base in re.findall(r'firstByte: (\d+)\s+indexCount: (\d+)\s+topology: 0\s+baseVertex: (\d+)', t):
        a = idx[int(first)//bpi:int(first)//bpi + int(count)] + int(base); parts.append(a.reshape(-1, 3)[:, ::-1])
    pos, nrm = to_web(channel(0)), channel(1); nrm = to_web(nrm) if nrm is not None else np.zeros_like(pos); uv = channel(4)
    m = Mesh(pos.astype(np.float32), nrm.astype(np.float32), (uv[:, :2] if uv is not None else np.zeros((n, 2), np.float32)), parts, channel(3), os.path.basename(path)[:-6]); _meshes[path] = m; return m

def builtin(fid, sides=20):
    """Unity's own cube, cylinder, sphere, capsule, plane, quad (same sizes; fewer points)"""
    pos, nrm, uv, tri = [], [], [], []
    def quad(c, r, u):
        k = len(pos); n = np.cross(r, u); n = n / np.linalg.norm(n)
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)): pos.append(np.add(c, np.multiply(r, a/2) + np.multiply(u, b/2))); nrm.append(n); uv.append(((a+1)/2, (b+1)/2))
        tri.extend(((k, k+1, k+2), (k, k+2, k+3)))
    def lathe(outline, normals):
        k = len(pos)
        for (r, y), (nr, ny) in zip(outline, normals):
            for s in range(sides + 1):
                a = s * 2 * np.pi / sides; pos.append((np.cos(a)*r, y, np.sin(a)*r)); nrm.append((np.cos(a)*nr, ny, np.sin(a)*nr)); uv.append((1 - s/sides, y/2 + .5))
        for i in range(len(outline) - 1):
            for s in range(sides): a = k + i*(sides+1) + s; b = a + sides + 1; tri.extend(((a, b, a+1), (a+1, b, b+1)))
    if fid == 10202:
        for c, r, u in (((0,0,.5),(1,0,0),(0,1,0)), ((0,0,-.5),(-1,0,0),(0,1,0)), ((.5,0,0),(0,0,-1),(0,1,0)), ((-.5,0,0),(0,0,1),(0,1,0)), ((0,.5,0),(1,0,0),(0,0,-1)), ((0,-.5,0),(1,0,0),(0,0,1))): quad(c, r, u)
    elif fid == 10206: lathe([(0,-1),(.5,-1),(.5,-1),(.5,1),(.5,1),(0,1)], [(0,-1),(0,-1),(1,0),(1,0),(0,1),(0,1)])
    elif fid in (10207, 10208):
        lift = .5 if fid == 10208 else 0; a = np.linspace(-np.pi/2, np.pi/2, sides//2 + 1 + (1 - (sides//2 + 1) % 2)); mid = len(a)//2; o, m = [], []
        for i, x in enumerate(a):
            for s in ((-1, 1) if lift and i == mid else (np.sign(x),)): o.append((np.cos(x)*.5, np.sin(x)*.5 + lift*s)); m.append((np.cos(x), np.sin(x)))
        lathe(o, m)
    elif fid == 10209: quad((0,0,0), (10,0,0), (0,0,-10))
    elif fid == 10210: quad((0,0,0), (-1,0,0), (0,1,0))   # faces Unity's -z, which is web +z after mirroring; seen from there
    else: raise KeyError(fid)
    if fid == 10210: pos[:] = []; nrm[:] = []; uv[:] = []; tri[:] = []; quad((0,0,0), (1,0,0), (0,1,0))
    return Mesh(np.array(pos, np.float32), np.array(nrm, np.float32), np.array(uv, np.float32), [np.array(tri, np.int64)], None, {10202:'Cube',10206:'Cylinder',10207:'Sphere',10208:'Capsule',10209:'Plane',10210:'Quad'}[fid])

def node_mesh(n):
    """The shape a node shows: Mesh, or None when it has none or it is grown at runtime (BranchLook, TrunkLook, TreeFoliage, PersonLook, CatLook, TinselStrand...)"""
    f = n.comp('MeshFilter')
    m = re.search(r'm_Mesh: \{fileID: (-?\d+)(?:, guid: (\w+))?', f) if f else None
    if not m or m.group(1) == '0': return None
    if m.group(2) == '0000000000000000e000000000000000': return builtin(int(m.group(1)))
    p = guids().get(m.group(2)); return load_mesh(p) if p and p.endswith('.asset') else None

def node_materials(n):
    """(enabled, [material names], casts shadow) of the renderer, or None"""
    r = n.comp('MeshRenderer') or n.comp('SkinnedMeshRenderer')
    if not r: return None
    block = r[r.index('m_Materials:'):r.index('m_StaticBatchInfo')]
    return grab(r'm_Enabled: (\d)', r) == '1', [os.path.basename(guids().get(x, x)).replace('.mat', '') for x in re.findall(r'guid: (\w+)', block)], grab(r'm_CastShadows: (\d)', r) != '0'

def load_material(path):
    """Raw values of a .mat: dict(name, shader, tex={slot:(path,(sx,sy),(ox,oy))}, f={float}, c={colour rgba as stored}, keywords)"""
    t = open(path, encoding='utf-8').read(); g = guids()
    tex = {}
    for s, guid, scale, off in re.findall(r'- (\w+):\n\s+m_Texture: \{fileID: \d+, guid: (\w+), type: \d\}\n\s+m_Scale: \{(.*?)\}\n\s+m_Offset: \{(.*?)\}', t):
        two = lambda v: tuple(float(x.split(':')[1]) for x in v.split(',')); tex[s] = (g.get(guid, guid), two(scale), two(off))
    floats = {k: float(v) for k, v in re.findall(r'^    - (\w+): (-?[\d.eE+-]+)$', t, re.M)}
    cols = {k: tuple(float(x.split(':')[1]) for x in v.split(',')) for k, v in re.findall(r'^    - (\w+): \{(r: .*?)\}$', t, re.M)}
    sh = grab(r'm_Shader: \{fileID: -?\d+, guid: (\w+)', t, '')
    return dict(name=os.path.basename(path)[:-4], shader={'933532a4fcc9baf4fa0491de14d08ed7': 'URP/Lit', '0406db5a14f94604a8c57ccfbc9f3b46': 'URP/ParticlesUnlit'}.get(sh, os.path.basename(g.get(sh, sh)).replace('.shader', '')),
                tex=tex, f=floats, c=cols, keywords=re.findall(r'^  - (_\w+)$', t[:t.find('m_SavedProperties')], re.M), queue=int(grab(r'm_CustomRenderQueue: (-?\d+)', t, '-1')))
def materials(): return {os.path.basename(p)[:-4]: load_material(p) for p in sorted(glob.glob(os.path.join(P, 'Art', '**', '*.mat'), recursive=True))}
