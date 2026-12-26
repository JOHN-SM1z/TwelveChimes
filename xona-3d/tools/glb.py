"""Writes small .glb files (glTF 2.0) for the page. Materials only carry NAMES: web/js/world.js makes the real ones from web/data/materials.json.

  g = Glb(); m = g.mesh('Rug', [dict(material='RM_Rug', pos=, nrm=, uv=, idx=, col=None)]); g.node('Rug', mesh=m); g.save('web/data/room.glb')
Static shapes are quantised (positions 16 bit, normals 8 bit), which three.js' GLTFLoader reads by itself. Skinned ones keep 32-bit positions.
A node with instances=[4x4,...] is drawn many times at once (InstancedMesh). Coordinates: web (see unity.py)."""
import json, struct
import numpy as np

class Glb:
    def __init__(self):
        self.j = dict(asset=dict(version='2.0', generator='xona-3d'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], materials=[], accessors=[], bufferViews=[], buffers=[{}])
        self.bin = bytearray(); self.mats = {}; self.ext = set(); self.offset = {}
    def _view(self, a, target=None, stride=None):
        while len(self.bin) % 4: self.bin.append(0)
        b = a.tobytes(); v = dict(buffer=0, byteOffset=len(self.bin), byteLength=len(b))
        if target: v['target'] = target
        if stride: v['byteStride'] = stride
        self.bin += b; self.j['bufferViews'].append(v); return len(self.j['bufferViews']) - 1
    def _acc(self, a, ctype, kind, norm=False, target=None, stride=None, bounds=None, count=None):
        d = dict(bufferView=self._view(a, target, stride), componentType=ctype, count=count or len(a), type=kind)
        if norm: d['normalized'] = True
        if bounds is not None: d['min'], d['max'] = [[float(x) if ctype == 5126 else int(x) for x in b] for b in bounds]
        self.j['accessors'].append(d); return len(self.j['accessors']) - 1
    def material(self, name):
        if name not in self.mats: self.mats[name] = len(self.mats); self.j['materials'].append(dict(name=name))
        return self.mats[name]
    def mesh(self, name, parts, skinned=False):
        """parts: dicts with material, pos(n,3), nrm(n,3), idx(m,3); optional uv(n,2), col(n,3|4 linear 0..1), joints(n,4), weights(n,4), morphs=[dict(pos=delta, nrm=delta)]"""
        prims = []; every = np.concatenate([np.asarray(p['pos'], np.float32) for p in parts]); lo, hi = every.min(0), every.max(0); mid = (lo + hi) / 2; half = max(float((hi - lo).max()) / 2, 1e-6)
        for p in parts:
            pos = np.asarray(p['pos'], np.float32); n = len(pos); at = {}
            if skinned or p.get('morphs'): at['POSITION'] = self._acc(pos, 5126, 'VEC3', target=34962, bounds=(pos.min(0), pos.max(0)))
            else:
                q = np.zeros((n, 4), '<i2'); q[:, :3] = np.round((pos - mid) / half * 32767); self.ext.add('KHR_mesh_quantization')
                at['POSITION'] = self._acc(q, 5122, 'VEC3', True, 34962, 8, (q[:, :3].min(0), q[:, :3].max(0)), n)
            nr = np.asarray(p['nrm'], np.float32); nr = nr / np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-6); q = np.zeros((n, 4), 'i1'); q[:, :3] = np.round(nr * 127); self.ext.add('KHR_mesh_quantization')
            at['NORMAL'] = self._acc(q, 5120, 'VEC3', True, 34962, 4, count=n)
            if p.get('uv') is not None: at['TEXCOORD_0'] = self._acc(np.asarray(p['uv'], '<f4'), 5126, 'VEC2', target=34962)
            if p.get('col') is not None:
                c = np.asarray(p['col'], np.float32); c = np.hstack([c, np.ones((n, 1), np.float32)]) if c.shape[1] == 3 else c
                at['COLOR_0'] = self._acc(np.round(np.clip(c, 0, 1) * 255).astype('u1'), 5121, 'VEC4', True, 34962)
            if p.get('joints') is not None:
                at['JOINTS_0'] = self._acc(np.asarray(p['joints'], 'u1'), 5121, 'VEC4', target=34962); w = np.asarray(p['weights'], np.float32); w = w / np.maximum(w.sum(1, keepdims=True), 1e-6)
                at['WEIGHTS_0'] = self._acc(w.astype('<f4'), 5126, 'VEC4', target=34962)
            idx = np.asarray(p['idx']).reshape(-1); assert len(idx) and idx.max() < n, name; big = n > 65535
            pr = dict(attributes=at, indices=self._acc(idx.astype('<u4' if big else '<u2'), 5125 if big else 5123, 'SCALAR', target=34963), material=self.material(p['material']))
            if p.get('morphs'):
                pr['targets'] = []
                for m in p['morphs']:
                    d = np.asarray(m['pos'], np.float32); t = dict(POSITION=self._acc(d, 5126, 'VEC3', target=34962, bounds=(d.min(0), d.max(0))))
                    if m.get('nrm') is not None: t['NORMAL'] = self._acc(np.asarray(m['nrm'], '<f4'), 5126, 'VEC3', target=34962)
                    pr['targets'].append(t)
            prims.append(pr)
        self.j['meshes'].append(dict(name=name, primitives=prims)); i = len(self.j['meshes']) - 1
        self.offset[i] = None if (skinned or any(p.get('morphs') for p in parts)) else (mid, half); return i
    def node(self, name, mesh=None, matrix=None, parent=None, instances=None, extras=None, skin=None, translation=None, rotation=None, scale=None, tints=None):
        """matrix: 4x4 (numpy). A quantised mesh gets one more child node that undoes the quantisation, so names and matrices stay what you gave."""
        n = dict(name=name)
        if matrix is not None: n['matrix'] = [float(x) for x in np.asarray(matrix, float).T.reshape(-1)]
        for k, v in dict(translation=translation, rotation=rotation, scale=scale).items():
            if v is not None: n[k] = [float(x) for x in v]
        if extras: n['extras'] = extras
        self.j['nodes'].append(n); me = len(self.j['nodes']) - 1
        if parent is None: self.j['scenes'][0]['nodes'].append(me)
        else: self.j['nodes'][parent].setdefault('children', []).append(me)
        if mesh is None: return me
        if skin is not None: n['mesh'] = mesh; n['skin'] = skin; return me
        off = self.offset[mesh]
        if instances is not None:
            fix = np.eye(4)
            if off is not None: fix[:3, :3] *= off[1]; fix[:3, 3] = off[0]
            t, r, s = zip(*[decompose(np.asarray(m, float) @ fix) for m in instances]); self.ext.add('EXT_mesh_gpu_instancing')
            n['mesh'] = mesh; n['extensions'] = dict(EXT_mesh_gpu_instancing=dict(attributes=dict(TRANSLATION=self._acc(np.array(t, '<f4'), 5126, 'VEC3'), ROTATION=self._acc(np.array(r, '<f4'), 5126, 'VEC4'), SCALE=self._acc(np.array(s, '<f4'), 5126, 'VEC3'))))
            if tints is not None: n['extensions']['EXT_mesh_gpu_instancing']['attributes']['_COLOR_0'] = self._acc(np.round(np.clip(np.c_[np.asarray(tints, float), np.ones(len(tints))], 0, 1) * 255).astype('u1'), 5121, 'VEC4', True)      # a colour for each, multiplied with the points' own
        elif off is None: n['mesh'] = mesh
        else:
            self.j['nodes'].append(dict(name=name + '~', mesh=mesh, translation=[float(x) for x in off[0]], scale=[float(off[1])] * 3)); n.setdefault('children', []).append(len(self.j['nodes']) - 1)
        return me
    def skin(self, joints, inverse_bind):
        """joints: node numbers; inverse_bind: list of 4x4"""
        a = np.array([np.asarray(m, float).T.reshape(-1) for m in inverse_bind], '<f4'); self.j.setdefault('skins', []).append(dict(joints=list(joints), inverseBindMatrices=self._acc(a, 5126, 'MAT4'))); return len(self.j['skins']) - 1
    def save(self, path):
        while len(self.bin) % 4: self.bin.append(0)
        self.j['buffers'][0]['byteLength'] = len(self.bin)
        if self.ext: self.j['extensionsUsed'] = sorted(self.ext)
        if 'KHR_mesh_quantization' in self.ext: self.j['extensionsRequired'] = ['KHR_mesh_quantization']
        for k in ('meshes', 'materials', 'accessors', 'bufferViews'):
            if not self.j[k]: del self.j[k]
        t = json.dumps(self.j, separators=(',', ':')).encode(); t += b' ' * (-len(t) % 4)
        with open(path, 'wb') as f: f.write(struct.pack('<4sII', b'glTF', 2, 28 + len(t) + len(self.bin)) + struct.pack('<I4s', len(t), b'JSON') + t + struct.pack('<I4s', len(self.bin), b'BIN\0') + self.bin)
        tris = sum(self.j['accessors'][p['indices']]['count'] // 3 for m in self.j.get('meshes', []) for p in m['primitives']); print(f'{path}: {(28 + len(t) + len(self.bin))/1e6:.2f} MB, {tris} triangles stored, {len(self.j["nodes"])} nodes')

def decompose(m):
    """4x4 -> translation, rotation (x,y,z,w), scale. No shear."""
    s = np.linalg.norm(m[:3, :3], axis=0)
    if np.linalg.det(m[:3, :3]) < 0: s[0] *= -1
    r = m[:3, :3] / s; t = np.trace(r)
    if t > 0: k = np.sqrt(t + 1) * 2; q = [(r[2,1]-r[1,2])/k, (r[0,2]-r[2,0])/k, (r[1,0]-r[0,1])/k, k/4]
    else:
        i = int(np.argmax(np.diag(r))); j, l = (i+1) % 3, (i+2) % 3; k = np.sqrt(1 + r[i,i] - r[j,j] - r[l,l]) * 2; q = [0]*4; q[i] = k/4; q[j] = (r[j,i]+r[i,j])/k; q[l] = (r[l,i]+r[i,l])/k; q[3] = (r[l,j]-r[j,l])/k
    return m[:3, 3], np.array(q), s
