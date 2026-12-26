// The New Year fir. Like the game itself, it grows when the page opens: the lists in tree.glb say where every branch and twig stands, the shapes come from numbers.
//  - the crown: whorls of boughs (tools/tree.py) fork here into side branches and sprays (the class Crown). From afar a spray is one bent card cut close to its needles; within some 15 units the same spray is
//    built from its single twigs, at the very places where they stand in the picture, so the change can't be seen; right in front of the camera twigs have real needles, every one a shape of its own;
//  - the branches he climbs keep their own needles; the air above them stays free: a spray that would hang there is only shown while the camera is far from the trunk;
//  - which sprays are drawn is worked out here whenever the view changes (choose): only what is in view, the nearest first; what lies behind enough green already is left out; whatever would hide the avatar and a little
//    room behind him are cleared. Every spray comes and goes as a whole, within a quarter of a second, so in a quiet picture nothing is half dissolved;
//  - everything else that would hide him dissolves in a fine pattern (the game's shader TreeLit): call group.userData.setFocus(feet) once with a live vector, or every frame;
//  - all bending, swaying and dissolving happens in the vertex shader.
import * as THREE from 'three';

const file = p => new URL('../' + p, import.meta.url).href;
const lerp = (a, b, t) => a + (b - a) * t, clamp01 = x => Math.min(1, Math.max(0, x));
const LEVELS = {        // near: how far from the camera needles are real shapes; most: how many such twigs at once; cards / crown: share of the cards and sprays; grow: how much bigger the sprays are instead; twigs / sprays: how far away and how many sprays are built from twigs; layers: what lies behind so many layers of green is left out; all: never more sprays than this; every: the choice is made anew in every, every second ... picture; fine: distance for the finer ornaments; trim: what the crown hides is left out from this far away
  low: { near: 0, most: 0, cards: .72, crown: .7, grow: 1.15, twigs: 13, sprays: 150, layers: 2.1, every: 2, fine: 9, foil: 0, trim: 46, flat: true, wood: 45, all: 4800, reach: 42 },
  mid: { near: 10, most: 190, cards: .92, crown: .88, grow: 1.06, twigs: 14, sprays: 170, layers: 2.6, every: 2, fine: 15, foil: 30, trim: 60, wood: 1e9, all: 5600, reach: 56 },
  high: { near: 13, most: 300, cards: 1, crown: 1, grow: 1, twigs: 18, sprays: 280, layers: 3.1, every: 1, fine: 21, foil: 48, trim: 1e9, wood: 1e9, all: 6600, reach: 100 } };
const DEEP = 9, FADE = .24, SHADE = .45;   // so far behind him the green is cleared too; seconds a spray takes to come or go

/** everything the shaders share */
function uniforms() {
  return { uTime: { value: 0 }, uShake: { value: 0 }, uEye: { value: new THREE.Vector3(0, 1e4, 0) }, uFocus: { value: new THREE.Vector4(0, 0, 0, 0) }, uFeet: { value: 0 }, uFar: { value: 1 }, uNear: { value: 0 }, uLit: { value: new THREE.Vector2(1, 1) }, uOpen: { value: 1 }, uGrow: { value: 1 }, uSprays: { value: null } };
}
const SEEN = `
uniform float uTime, uShake, uFeet, uFar, uNear; uniform vec3 uEye; uniform vec4 uFocus;
float view(vec3 p, vec4 what, float least) {   // 0 where p would hide the avatar, 1 where it does not
  vec3 to = what.xyz - uEye; float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to); if (along <= 0. || along >= far - .35) return 1.;
  float side = length(p - uEye - to * along), hole = what.w * clamp(least + along / far, 0., 1.); return smoothstep(hole * .95, hole * 1.1, side);
}
float keepLeaf(vec3 p) { float k = smoothstep(1.1, 2.1, distance(p, uEye)); return uFocus.w > 0. ? min(k, view(p, uFocus, .35)) : k; }
float keepWood(vec3 p) {                       // what is under his feet carries him, so it stays; unless we look up at him from below
  if (uFocus.w <= 0.) return 1.; vec4 him = uFocus; him.w *= .5; float hides = max(smoothstep(uFeet + .05, uFeet + .5, p.y), smoothstep(uFeet, uFeet - 1.5, uEye.y));
  return min(smoothstep(1., 1.9, distance(p, uEye)), mix(1., view(p, him, .35), hides));
}
uniform float uOpen;
float keepStem(vec3 p, float code) {           // the wood of the boughs, point by point with a clean edge; the rules of choose(). code: .5 + .4 x its bough's number, or .4 x the number when it is only there from afar
  float d = distance(p, uEye), k = smoothstep(3.2, 3.5, d), odd = code < .45 ? code / .4 : (code - .5) / .4; if (code < .45) k = min(k, smoothstep(-.03, .03, uFar - mix(.05, .95, odd)));
  if (uFocus.w > 0.) {
    vec3 to = uFocus.xyz - uEye; k = min(k, smoothstep(4.8, 5.1, distance(p, uFocus.xyz))); float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to), side = length(p - uEye - to * along);
    if (along > 0. && along < far + ${DEEP.toFixed(1)}) { float hole = along < far ? mix(2., 4.6, along / far) : mix(4.6, 6., (along - far) / ${DEEP.toFixed(1)}); k = min(k, smoothstep(hole, hole + .3, side)); }
  }
  if (uFar < .5) k = min(k, smoothstep(-.02, .02, mix(1.02, uOpen, smoothstep(9., 21., d)) - odd));
  return k;
}
`, HEAD = SEEN + `varying float vKeep; varying vec3 vAt;
vec3 sway(vec3 p, float loose) {
  float t = uTime; vec3 slow = vec3(sin(t * .9 + p.y * .21 + p.x * .13), sin(t * 1.3 + p.x * .19 - p.z * .17), cos(t * .8 + p.y * .18 - p.z * .12)) * .035;
  if (uShake > 0.) slow += vec3(sin(t * 23. + p.y * .5), sin(t * 29. + p.x * .4 + p.y * .3), cos(t * 21. + p.y * .4 + p.x * .3)) * vec3(.12, .22, .12) * uShake;
  return p + slow * loose;
}
`;
const GRAIN = `{ float grain = fract(52.9829189 * fract(dot(floor(gl_FragCoord.xy), vec2(.06711056, .00583715)))); float keep_ = KEEP_; if (keep_ < .99 && keep_ - GRAIN_ * .98 - .01 < 0.) discard; }\n`;

/** Changes a ready material's shader; keeps what another module did to it. */
function patch(mat, U, key, { vertex = [], fragment = [], head = '', fragmentHead = '', flip = false, exact = '' }) {
  const before = mat.onBeforeCompile;   // world.js: its own changes run first, this one after them
  mat.onBeforeCompile = (s, r) => {
    before?.call(mat, s, r); Object.assign(s.uniforms, U);
    const swap = (text, list) => { for (const [chunk, code] of list) { const c = `#include <${chunk}>`; if (!text.includes(c)) console.warn('tree.js: no', chunk, 'in', key); text = text.replace(c, code.includes('@') ? code.replace('@', c) : code); } return text; };
    s.vertexShader = swap(s.vertexShader, [['common', '@\n' + HEAD + head], ...vertex]);
    s.fragmentShader = swap(s.fragmentShader, [['common', '@\nvarying float vKeep; varying vec3 vAt;\n' + (exact ? SEEN : '') + fragmentHead], ['clipping_planes_fragment', '@\n' + GRAIN.replace('KEEP_', exact || 'vKeep').replace('GRAIN_', flip ? '(1. - grain)' : 'grain')], ...fragment]);
  };
  mat.customProgramCacheKey = () => 'tree-' + key; mat.needsUpdate = true; return mat;
}

const mulberry = a => () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };

// ------------------------------------------------------------------------------------------------ growing
// A twig: 12 numbers. root xyz, length | direction xyz, droop | cell, roll (+10: a climbing branch, top stays free), reach (light falls off inside), size
const STRIDE = 12;
class Twigs {
  constructor() { this.data = []; this.n = 0; }
  add(x, y, z, len, dx, dy, dz, droop, cell, roll, reach, size) { this.data.push(x, y, z, len, dx, dy, dz, droop, cell, roll, reach, size); this.n++; }
}
/** the main line of a twig, as NeedleLab.Droop */
const point = (t, x, out) => out.set(t.x + t.dx * t.len * x, t.y + t.dy * t.len * x - t.droop * t.len * x * x, t.z + t.dz * t.len * x);

function growTwig(t, R, cards, far, cells) {
  const at = new THREE.Vector3(), b = new THREE.Vector3(), d = new THREE.Vector3(), piece = far ? 5 : 2.6, kinds = far ? cells.frond : cells.twig, stem = far ? 6.05 : 3, cell = () => kinds[Math.floor(R(0, kinds.length - .001))];
  // the main line in straight pieces
  const n = Math.max(1, Math.round(t.len * (far ? .92 : .95) / piece)), start = far ? .1 : .05;
  for (let i = 0; i < n; i++) {
    point(t, lerp(start, 1, i / n), at); point(t, lerp(start, 1, (i + 1) / n), b); d.subVectors(b, at); const len = d.length(); d.divideScalar(len);
    cards.add(at.x, at.y, at.z, len, d.x, d.y, d.z, 0, cell(), R(-.4, .4), t.len, far ? len / stem : 1);
  }
  // side twigs, left and right in turn
  const gap = far ? [.8, 1.35] : [.55, .95];
  for (let x = R(.2, .3), k = 0; x < .94; k++, x += R(...gap) / t.len) {
    const hand = k % 2 ? -1 : 1, size = lerp(.42, .16, x) * t.len * R(.75, 1.15), a = hand * R(36, 58) * Math.PI / 180, c = Math.cos(a), s = Math.sin(a);
    point(t, x, at); d.set(t.dx * c + t.dz * s, t.dy - R(0, .25), -t.dx * s + t.dz * c).normalize();
    cards.add(at.x, at.y, at.z, size, d.x, d.y, d.z, R(.08, .24), cell(), R(-.4, .4), t.len, far ? Math.min(1.15, Math.max(.45, size / stem * 1.15)) : Math.min(1, .62 + size * .16));
  }
}

/** Collects triangles for one plain mesh. */
class Build {
  constructor() { this.p = []; this.n = []; this.uv = []; this.c = []; this.i = []; }
  get count() { return this.p.length / 3; }
  add(x, y, z, nx, ny, nz, u, v, c) { this.p.push(x, y, z); this.n.push(nx, ny, nz); this.uv.push(u, v); this.c.push(...c); }
  /** the other one's triangles after its own */
  append(o) { const n = this.count; for (const k of ['p', 'n', 'uv', 'c']) for (const v of o[k]) this[k].push(v); for (const i of o.i) this.i.push(i + n); return this; }
  strip(a, across) { for (let s = 0; s < across; s++) { const q = a + s, b = q + across + 1; this.i.push(q, q + 1, b, q + 1, b + 1, b); } }
  geometry(uv = true) {
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(this.p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(this.n, 3)); if (uv) g.setAttribute('uv', new THREE.Float32BufferAttribute(this.uv, 2));
    g.setAttribute('color', new THREE.Uint8BufferAttribute(this.c.map(x => Math.round(clamp01(x) * 255)), 4, true)); g.setIndex(this.i); g.computeBoundingSphere(); return g;
  }
  tube(points, radii, sides, color) {
    const al = new THREE.Vector3(), side = new THREE.Vector3(), other = new THREE.Vector3(), first = this.count; let run = 0;
    points.forEach((p, i) => {
      al.subVectors(points[Math.min(i + 1, points.length - 1)], points[Math.max(i - 1, 0)]).normalize(); if (!i) side.set(0, 1, 0).cross(al).normalize(); else { side.addScaledVector(al, -side.dot(al)).normalize(); run += p.distanceTo(points[i - 1]); } other.crossVectors(al, side);
      for (let s = 0; s <= sides; s++) { const a = s * 2 * Math.PI / sides, c = Math.cos(a), h = Math.sin(a), nx = side.x * c + other.x * h, ny = side.y * c + other.y * h, nz = side.z * c + other.z * h; this.add(p.x + nx * radii[i], p.y + ny * radii[i], p.z + nz * radii[i], nx, ny, nz, s / sides * .5, run / 3.2, color); }
      if (i) this.strip(first + (i - 1) * (sides + 1), sides);
    });
  }
}
const bump = (x, y, s) => Math.sin(x * 2.3 + s) * Math.sin(y * 1.9 + s * 1.7) * .6 + Math.sin(x * 4.1 - y * 2.7 + s * 3.1) * .4;   // stands for Perlin noise, -1..1

/** The wood of a branch he climbs (BranchLook): its top is exactly as high as the collider's, radius 0.5. Then its needles, side twigs and cotton wool. */
function growBranch(b, wood, cotton, cards, segments, cells) {
  const rnd = mulberry(b.seed * 7919), R = (x, y) => x + rnd() * (y - x), pricks = b.prickly > 1, len = b.len, tip = pricks ? b.prickly * .95 : .9, whole = len - tip, RAD = .5, around = 10, thick = Math.ceil(whole / 1.15), rings = thick + 4, first = wood.count;
  const f = new THREE.Vector3(b.dx, b.dy, b.dz), up = new THREE.Vector3(0, 1, 0).addScaledVector(f, -f.y).normalize(), side = new THREE.Vector3().crossVectors(up, f), put = (x, y, z) => [b.x + side.x * x + up.x * y + f.x * z, b.y + side.y * x + up.y * y + f.y * z, b.z + side.z * x + up.z * y + f.z * z];
  for (let i = 0; i <= rings; i++) {
    const end = clamp01((i - thick) / 4), z = i <= thick ? whole * i / thick : whole + tip * end, t = z / len, flare = Math.exp(-z * 1.1) * .35, full = lerp(RAD + .02, .3, t * t) + flare, r = lerp(full, .03, Math.pow(end, .75)), mid = pricks ? (RAD - full) * (1 - end) : RAD - r;
    for (let s = 0; s <= around; s++) {
      const a = s * 2 * Math.PI / around, c = Math.cos(a), h = Math.sin(a), rough = bump(c * 1.4 + b.seed, z * .9 + h * 1.4, b.seed) * .06 * (1 - .75 * Math.max(0, h)) * (1 - end) * (s % around ? 1 : 1), q = r + rough;
      wood.add(...put(c * q, h * q + mid * clamp01(1 - flare), z), side.x * c + up.x * h, side.y * c + up.y * h, side.z * c + up.z * h, s * 2 / around, z / Math.PI * 2, [1, 1, 1, 0]);
    }
    if (i) wood.strip(first + (i - 1) * (around + 1), around);
  }
  // needles on the branch itself: short pieces for the real ones, long ones for the cards
  const from = 1.7, to = len - b.prickly * .95, dense = cells.dense[0];   // bare wood near the trunk: there he steps from one to the next
  for (let n = Math.max(1, Math.round((to - from) / 1.25)), i = 0; i < n; i++) { const z0 = lerp(from, to, i / n), p = put(0, 0, z0); segments.add(...p, (to - from) / n, f.x, f.y, f.z, 0, 0, i % 2 ? 1 : -1, 0, lerp(RAD, .34, Math.pow(z0 / len, 2))); }
  for (let n = Math.max(1, Math.round((to - from) / 3)), i = 0; i < n; i++) cards.add(...put(0, .0, lerp(from, to, i / n)), (to - from) / n, f.x, f.y, f.z, 0, dense, 10 + R(-.1, .1), 0, 1.32);
  // side twigs below the top, and the young shoots round the tip
  const twig = (x, y, z, deg, down, size, droop, scale) => { const a = deg * Math.PI / 180, d = new THREE.Vector3().addScaledVector(f, Math.cos(a)).addScaledVector(side, Math.sin(a)).addScaledVector(up, -down).normalize(); cards.add(...put(x, y, z), size, d.x, d.y, d.z, droop, dense, R(-.4, .4), 0, scale); };
  for (let at = R(2, 2.8), n = 0; at < len - b.prickly - .6; n++, at += R(.75, 1.35)) { const hand = n % 2 ? -1 : 1; twig(hand * .2, -.12, at, hand * R(42, 58), R(.02, .18), lerp(3.1, 1.3, at / len) * R(.8, 1.15), R(.06, .18), .95); }
  for (const turn of pricks ? [-46, -24, 25, 44, -8] : [-30, 28]) twig(Math.sign(turn) * .1, pricks ? -.08 : .2, len - tip * R(.75, 1), turn + R(-5, 5), pricks ? R(.3, .55) : R(.05, .3), (pricks ? 1.75 : 1.1) * R(.8, 1.1) * (1 - Math.abs(turn) / 140), R(.02, .12), .72);
  // cotton wool, pulled thin, with gaps
  for (let z0 = R(1.2, 2); z0 < len - b.prickly - .8;) {
    const z1 = Math.min(z0 + R(1.4, 3.4), len - b.prickly - .2), noise = R(0, 100); if (z1 - z0 < .9) break;
    const cols = Math.max(6, Math.ceil((z1 - z0) * 2.6)), rows = 4, base = cotton.count;
    for (let i = 0; i <= cols; i++) {
      const u = .5 - .5 * Math.cos(i / cols * Math.PI), z = lerp(z0, z1, u), ends = Math.sqrt(clamp01(Math.min(u, 1 - u) * 4.2)), r = lerp(RAD, .32, z * z / len / len), width = (.66 + .16 * bump(noise, z * 1.2, 1)) * ends;
      for (let k = 0; k <= rows; k++) { const a = (.5 - k / rows) * 2, ang = a * width * (1.25 + .3 * bump(noise + (k < 2 ? 3 : 17), z * 2.4, 5)) + bump(noise + 7, z * .7, 2) * .2, lump = Math.sqrt(clamp01(1 - a * a)) * (.1 + .05 * bump(z * 2.3 + noise, a * 1.7, 3)) * ends, q = r + lump, s = Math.sin(ang), c = Math.cos(ang), e = a * .5; cotton.add(...put(s * q, c * q + RAD - r - .012, z), side.x * (s + e) + up.x * c, side.y * (s + e) + up.y * c, side.z * (s + e) + up.z * c, 0, 0, [1, 1, 1, 0]); }
      if (i) cotton.strip(base + (i - 1) * (rows + 1), rows);
    }
    z0 = z1 + R(.35, 1.3);
  }
}

// ------------------------------------------------------------------------------------------------ the crown
// A spray: 5 x 4 numbers in a texture. root xyz, length | direction xyz, droop | cell, roll, shade, width | light of string A, chance | light of string B, only from afar (1)
const ROW = 256;
class Crown {
  constructor(cells, outline, air) { this.data = []; this.odds = []; this.odd = 0; this.n = 0; this.span = cells.span; this.kinds = cells.spray.length; this.outline = outline; this.air = air; this.wood = new Build(); this.thin = new Build(); this.foil = []; }
  radius(y) { const k = Math.min(this.outline.length - 1.001, Math.max(0, y / 5)), i = Math.floor(k); return lerp(this.outline[i], this.outline[i + 1], k - i); }
  /** would this be in the way of somebody who climbs? */
  taken(x, y, z, side, low, high) {
    for (const [ax, ay, az, bx, by, bz, r] of this.air) {
      if (y < Math.min(ay, by) + low || y > Math.max(ay, by) + r + high) continue; const dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz, f = l > 0 ? clamp01(((x - ax) * dx + (z - az) * dz) / l) : 0, h = y - lerp(ay, by, f) - r;
      if (h > low && h < high && Math.hypot(x - ax - dx * f, z - az - dz * f) < side + r) return true;
    } return false;
  }
  /** nothing hangs lower than 6 units, over the gifts and the garland's button 11.2 */
  lift(p, d, len, droop) {
    const x = p.x + d.x * len, z = p.z + d.z * len, side = Math.abs((Math.atan2(z, x) * 180 / Math.PI - 28 + 540) % 360 - 180), low = lerp(11.2, 6, clamp01((side - 84) / 24)), end = p.y + (d.y - droop) * len - .1 * len; if (end < low) d.y += Math.min(.8, (low - end) / len);
  }
  spray(p, d, len, droop, R, far, wide = 1) {   // far: 0 always there, 1 only while the camera is far from the trunk, 2 only while it is near
    this.lift(p, d, len, droop); const w = Math.min(1.2, Math.pow(len / this.span, .8) * 1.08) * wide, sx = d.z, sz = -d.x, half = 1.5 * w; let hit = far === 1 ? 1 : 0;
    for (let k = 1; k <= 4 && !hit; k++) { const t = k / 4, x = p.x + d.x * len * t, y = p.y + d.y * len * t - droop * len * t * t, z = p.z + d.z * len * t; hit = this.taken(x, y, z, .95, -.45, 2.6) || (k === 2 && (this.taken(x + sx * half, y, z + sz * half, .8, -.4, 2.5) || this.taken(x - sx * half, y, z - sz * half, .8, -.4, 2.5))) ? 1 : 0; }
    const mx = p.x + d.x * len * .6, mz = p.z + d.z * len * .6, my = p.y + d.y * len * .6, deep = clamp01(Math.hypot(mx, mz) / this.radius(my)), chance = R(0, 1); if (far === 2) { if (hit) return; hit = 2; } else if (deep < .22 && my < 104) return;   // nobody sees those
    this.data.push(p.x, p.y, p.z, len, d.x, d.y, d.z, droop, Math.floor(R(0, this.kinds - .001)) + (R(0, 1) < .5 ? 0 : this.kinds), R(-.42, .42), lerp(.3, 1.08, Math.pow(clamp01((deep - .12) / .82), 1.25)), w, 0, 0, 0, chance, 0, 0, 0, hit); this.odds.push(this.odd); this.n++;
  }
  /** a side branch: a spray, or, when it is long, a thin branch with sprays of its own */
  shoot(p, d, len, droop, R, far) {
    if (!far && Math.hypot(p.x + d.x * len * .5, p.z + d.z * len * .5) > this.radius(p.y) * .45 && R(0, 1) < .46) far = 1;   // inside the tree the outer green is thinner, so that the room can be seen
    if (len <= 9.2) return this.spray(p, d, len, droop, R, far); this.lift(p, d, len, droop);
    const at = t => new THREE.Vector3(p.x + d.x * len * t, p.y + d.y * len * t - droop * len * t * t, p.z + d.z * len * t), line = [0, .5, .8].map(at), side = (t, deg, hang) => { const a = deg * Math.PI / 180, c = Math.cos(a), h = Math.sin(a); return new THREE.Vector3(d.x * c + d.z * h, d.y - 2 * droop * t - hang, -d.x * h + d.z * c).normalize(); };
    this.thin.tube(line, [.06 + len * .009, .07, .03], 3, [.36, .29, .25, (far ? 0 : .5) + .4 * this.odd]); let hand = R(0, 1) < .5 ? -1 : 1;
    for (let u = R(1.6, 2.6); u < len - 5; u += R(2.7, 3.7), hand = -hand) { const t = u / len; this.spray(at(t), side(t, hand * R(40, 56), R(.02, .2)), lerp(.52, .3, t) * len * R(.85, 1.12), R(.1, .26), R, far); }
    const t = 1 - Math.min(8.8, len * .62) / len; this.spray(at(t), side(t, R(-6, 6), 0), Math.min(8.8, len * .62), droop * .8, R, far);
  }
  /** odd: 0..1, its number in the queue of those that make room for a view when the camera is inside the tree */
  bough([x, y, z, az, L, rise, droop, lift, turn, seed, order, far], odd) {
    this.odd = odd;
    const r = mulberry(seed), R = (a, b) => a + r() * (b - a), at = t => { const a = az + turn * t * t, q = 1.45 + (L - 1.45) * t; return new THREE.Vector3(Math.cos(a) * q, y + L * (rise * t - droop * t * t + lift * t * t * t), Math.sin(a) * q); }, ahead = t => at(Math.min(1, t + .02)).sub(at(t - .02)).normalize();
    const steps = L > 18 ? 6 : 4, line = Array.from({ length: steps + 1 }, (_, k) => at(k / steps * .94)); this.wood.tube(line, line.map((_, k) => lerp(.09 + L * .0105, .045, Math.pow(k / steps, .8))), 3, [.4, .32, .28, (far ? 0 : .5) + .4 * this.odd]);
    const out = (t, deg, hang) => { const f = ahead(t), a = deg * Math.PI / 180, c = Math.cos(a), h = Math.sin(a); return new THREE.Vector3(f.x * c + f.z * h, f.y * .7 - hang, -f.x * h + f.z * c).normalize(); };
    let hand = R(0, 1) < .5 ? -1 : 1; const up = clamp01(y / 140);
    for (let u = Math.max(2.4, L * .13) * R(.9, 1.2); u < L - 1.6; u += lerp(2.9, 1.5, u / L) * lerp(1, .84, up) * R(.82, 1.2), hand = -hand) {
      const t = u / L, size = Math.max(2.5, Math.min(16.5, L * lerp(.5, .13, Math.pow(t, .9)) * R(.84, 1.14))); this.shoot(at(t), out(t, hand * (lerp(66, 40, t) + R(-7, 7)), lerp(.1, .34, R(0, 1)) * lerp(1, .5, up)), size, R(.1, .26), R, far);
    }
    if (!far) for (let u = R(1.6, 2.6); u < L * .36; u += R(1.5, 2.3), hand = -hand) { const t = u / L; this.spray(at(t), out(t, hand * R(48, 70), R(-.1, .2)), R(2.3, 4.3) * lerp(1, .8, up), R(.05, .2), R, y > 84 && r() < .6 ? 0 : 2); }   // small shoots deep inside: only a climber sees them, and in the thin top whoever looks from above
    for (let u = L * .3; u < L - 5; u += R(4.6, 6.4)) { const t = u / L, f = ahead(t); f.y += R(.0, .16); this.spray(at(t), f.normalize(), Math.min(7.6, L * .4) * R(.85, 1.1), R(.02, .12), R, far, .8); }   // on the back of the bough
    const end = Math.min(8.4, L * .5), t = 1 - end * .82 / L, f = ahead(t); f.y += .05; this.spray(at(t), f.normalize(), end, -.03, R, far);
    if (!far && y < 128) for (let k = R(0, 1) < .55 ? 1 : 0; k-- > 0;) { const p = at(R(.35, .96)); this.foil.push([p.toArray(), R(2, 4.6), R(0, 6.28), R(1, 4.5)]); }
  }
}
const sheet = cells => `
uniform highp sampler2D uSprays; uniform float uGrow; uniform vec2 uLit; attribute vec2 aPick; varying vec3 vGlow; varying float vShade, vTip; varying vec2 vCard;
vec4 root_, dir_, misc_, glowA_, glowB_; vec3 along_, side_, up_; int cell_; float hand_;
void spray_() { int i = int(aPick.x + .5), y = i / ${ROW}, x = (i - y * ${ROW}) * 5; root_ = texelFetch(uSprays, ivec2(x, y), 0); dir_ = texelFetch(uSprays, ivec2(x + 1, y), 0); misc_ = texelFetch(uSprays, ivec2(x + 2, y), 0); glowA_ = texelFetch(uSprays, ivec2(x + 3, y), 0); glowB_ = texelFetch(uSprays, ivec2(x + 4, y), 0);
  root_.w *= uGrow; misc_.w *= uGrow; cell_ = int(misc_.x + .5); hand_ = 1.; if (cell_ >= ${cells.spray.length}) { cell_ -= ${cells.spray.length}; hand_ = -1.; } }
/** the bent sheet a spray lies on: t along it, v units to the side. Like a roof: both halves hang a little, so it has a body from every side. */
vec3 sheet_(float t, float v) {
  along_ = normalize(dir_.xyz - vec3(0., 2. * dir_.w * max(t, 0.), 0.)); vec3 s = normalize(cross(vec3(0., 1., .001), along_)), n = cross(along_, s); float c = cos(misc_.y), h = sin(misc_.y); side_ = s * c + n * h; up_ = n * c - s * h;
  float fold = .5; vec3 p = root_.xyz + dir_.xyz * root_.w * t - vec3(0., dir_.w * root_.w * t * abs(t), 0.) + side_ * v - up_ * abs(v) * fold; side_ = normalize(side_ - up_ * sign(v) * fold); return p;
}
vec3 finish_(vec3 p, float t, vec3 n) {   // light, depth and what is left of it
  vec2 o = p.xz / max(length(p.xz), .01); vGlow = glowA_.rgb * uLit.x * 2.5 + glowB_.rgb * uLit.y * 2.5; float seen = dot(up_, normalize(uEye - p));
  vTip = clamp(t, 0., 1.) * misc_.z; float near_ = 1. - smoothstep(8., 34., distance(p, uEye));   // from inside: what is near stands out from the dark green behind it
  vShade = mix(mix(.8, 1.34, near_) * (.7 + .6 * glowA_.w), misc_.z * 1.42 * (.8 + .4 * glowA_.w), uFar) * mix(mix(.66, .54, uFar), mix(1.2, 1.36, uFar), clamp(t, 0., 1.)) * mix(.62, 1.05, smoothstep(-.35, .35, seen));
  return normalize(n + vec3(o.x * .42, .5, o.y * .42));
}
float there_(vec3 p) { return min(aPick.y / 255., smoothstep(1.3, 2.2, distance(p, uEye))); }`;   // how much of it is there is worked out in choose()
/** one card: 4 stations along it, left edge, middle, right edge; cut close to the needles */
function sprayShader(cells) {
  const S = cells.spray, info = S.map(i => cells.info[i]), n = info.length;
  return {
    head: sheet(cells) + `\nconst vec3 SPOT[${n}] = vec3[](${info.map(c => `vec3(${c.u.toFixed(5)}, ${c.v.toFixed(5)}, ${c.hull[0].toFixed(3)})`).join(', ')}); const vec2 HULL[${n * 4}] = vec2[](${info.flatMap(c => c.hull[1].map((a, k) => `vec2(${a.toFixed(3)}, ${c.hull[2][k].toFixed(3)})`)).join(', ')});`,
    vertex: [['beginnormal_vertex', `spray_(); vec3 spot_ = SPOT[cell_]; vec2 wide_ = HULL[cell_ * 4 + int(position.z + .5)]; float x_ = position.x * spot_.z, y_ = position.y > 0. ? wide_.x : position.y < 0. ? -wide_.y : 0., t_ = (x_ - ${cells.x0}) / ${cells.span.toFixed(4)};
      vec3 p_ = sheet_(t_, y_ * hand_ * misc_.w); vCard = vec2(spot_.x + x_ / ${cells.wide.toFixed(3)} * .5, spot_.y + .125 + y_ / ${(cells.wide / 2).toFixed(3)} * .25); vec3 objectNormal = finish_(p_, t_, side_ * position.y * hand_ * .5 + up_ * .3);`],
    ['begin_vertex', `vec3 transformed = sway(p_, .25 + .75 * clamp(t_, 0., 1.)); vKeep = there_(transformed);`],
    ['project_vertex', '@\nif (vKeep < .02) gl_Position = vec4(2., 2., 2., 1.);']],
  };
}
/** the same spray twig by twig */
function twigShader(cells, layout, K) {
  const n = cells.spray.length, T = cells.twig.map(i => cells.info[i]);
  return {
    head: sheet(cells) + `\nattribute float aTwig; const vec4 TWIG[${n * K}] = vec4[](${layout.map(t => `vec4(${t.map(v => v.toFixed(3)).join(', ')})`).join(', ')}); const vec2 LOOK[${T.length}] = vec2[](${T.map(c => `vec2(${c.u.toFixed(5)}, ${c.v.toFixed(5)})`).join(', ')});`,
    vertex: [['beginnormal_vertex', `spray_(); int k_ = int(aTwig + .5); vec4 w_ = TWIG[cell_ * ${K} + k_]; vec2 l_ = LOOK[(k_ + cell_ + int(glowA_.w * 7.)) % ${T.length}]; float s_ = (position.x * ${T[0].wide.toFixed(3)} - ${T[0].x0}) / ${(T[0].x1 - T[0].x0).toFixed(3)}; vec2 g_ = mix(w_.xy, w_.zw, s_), e_ = normalize(w_.zw - w_.xy + vec2(1e-4, 0.)); e_.y *= hand_;
      float t_ = (g_.x - ${cells.x0}) / ${cells.span.toFixed(4)}; vec3 p_ = sheet_(t_, g_.y * hand_ * misc_.w); vec3 across_ = side_ * e_.x - along_ * e_.y; float r_ = position.z * .8 + .2, big_ = length(w_.zw - w_.xy) < .01 ? 0. : ${(T[0].wide * .25 * .74).toFixed(3)} * misc_.w;
      vec3 flat_ = across_ * cos(r_) + up_ * sin(r_); p_ += flat_ * position.y * big_; vCard = vec2(l_.x + position.x * .5, l_.y + (position.y * .5 + .5) * .25); vec3 objectNormal = finish_(p_, t_, flat_ * position.y * .5 + up_ * .3); vShade *= k_ > 0 ? mix(.5, 1.3, s_) : mix(.62, 1.25, s_);`],
    ['begin_vertex', 'vec3 transformed = sway(p_, .25 + .75 * clamp(t_, 0., 1.)); vKeep = there_(transformed);'],
    ['project_vertex', '@\nif (vKeep < .02 || big_ == 0.) gl_Position = vec4(2., 2., 2., 1.);']],
  };
}
function sprayGeometry(stations) {   // flat: without the fold along the middle, half the triangles
  const g = new THREE.InstancedBufferGeometry(), p = [], i = [], flat = []; for (let a = 0; a < stations.length * 3 - 3; a += 3) flat.push(a, a + 3, a + 2, a + 2, a + 3, a + 5); stations.forEach((x, k) => { p.push(x, -1, k, x, 0, k, x, 1, k); if (k) for (const s of [0, 1]) { const a = (k - 1) * 3 + s; i.push(a, a + 3, a + 1, a + 1, a + 3, a + 4); } });
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setIndex(i); g.userData = { folded: g.index, flat: new THREE.Uint16BufferAttribute(flat, 1) }; return g;
}
function twigsGeometry(K) {
  const g = new THREE.InstancedBufferGeometry(), p = [], a = [], i = []; for (let k = 0; k < K; k++) for (const plane of [-1, 1]) { const q = p.length / 3; p.push(0, -1, plane, 0, 1, plane, 1, -1, plane, 1, 1, plane); a.push(k, k, k, k); i.push(q, q + 2, q + 1, q + 1, q + 2, q + 3); }
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('aTwig', new THREE.Float32BufferAttribute(a, 1)); g.setIndex(i); return g;
}

// ------------------------------------------------------------------------------------------------ the shapes that are drawn many times
/** two crossed cards; x = along the card 0..1, y = side -1..1, z = which card */
function cardGeometry(steps) {
  const g = new THREE.InstancedBufferGeometry(), p = [], i = []; for (const plane of [-1, 1]) for (let k = 0; k <= steps; k++) { p.push(k / steps, -1, plane, k / steps, 1, plane); if (k) { const a = p.length / 3 - 4; i.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); } }
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setIndex(i); return g;
}
const DARK = [.03, .115, .06], FRESH = [.085, .26, .1], DRY = [.27, .2, .08], TIP = [.26, .42, .2];
/** real needles round a twig of length 1. position = place seen from the point of the twig it grows on (along, across, up), aAt.x = that point 0..1, aAt.y = its number 0..1 (short twigs leave the last ones out) */
function needleGeometry(count, { length, width, free = 0, stem = false, seed = 1 }) {
  const R = (r => (a, b) => a + r() * (b - a))(mulberry(seed)), g = new THREE.InstancedBufferGeometry(), p = [], n = [], c = [], at = [], idx = [], v = (P, N, C, t, o) => { p.push(...P); n.push(...N); c.push(...C, 1); at.push(t, o); return p.length / 3 - 1; };
  if (stem) { const sides = 4, W = [.11, .07, .045]; for (let k = 0; k <= 1; k++) for (let s = 0; s <= sides; s++) { const a = s * 2 * Math.PI / sides; v([0, Math.cos(a) * (k ? .035 : .08), Math.sin(a) * (k ? .035 : .08)], [0, Math.cos(a), Math.sin(a)], W, k, -1); } for (let s = 0; s < sides; s++) idx.push(s, s + 1, s + 5, s + 1, s + 6, s + 5); }
  for (let k = 0; k < count; k++) {
    let ang, high; do { ang = R(-Math.PI, Math.PI); high = Math.max(0, 1 - Math.abs(ang) / .84) * free; } while (high > 0 && R(0, 1) < .35 + high);
    const t = (k * .618034 + R(0, .3)) % 1, s = Math.sin(ang), u = Math.cos(ang), lean = R(38, 62) * Math.PI / 180 - high * .52, size = length * R(.75, 1.1) * (1 - .4 * high), dx = Math.cos(lean), dl = Math.sin(lean), d = [dx, s * dl, u * dl], out = [0, s, u], foot = free ? .9 : .045, w = width * R(.85, 1.15) / 2;
    // across = direction x outward
    let ax = d[1] * u - d[2] * s, ay = -dx * u, az = dx * s; const al = Math.hypot(ax, ay, az); ax *= w / al; ay *= w / al; az *= w / al;
    const mix = R(0, 1) * R(.3, 1), col = R(0, 1) < .025 ? DRY : DARK.map((q, i) => lerp(q, FRESH[i], mix)), N = [.12, s * .8, u * .8 + .3], P = (f, k2, up) => [d[0] * size * f + ax * k2, foot * s + d[1] * size * f + ay * k2 + s * up * size, foot * u + d[2] * size * f + az * k2 + u * up * size], o = k / count;
    const a = v(P(0, 0, 0), N, col.map(q => q * .5), t, o), b = v(P(.45, -1, .06), [N[0] - ax * 6, N[1] - ay * 6, N[2] - az * 6], col, t, o), e = v(P(.45, 1, .06), [N[0] + ax * 6, N[1] + ay * 6, N[2] + az * 6], col, t, o), z = v(P(1, 0, 0), N, col.map((q, i) => lerp(q, TIP[i], .35)), t, o); idx.push(a, b, e, b, z, e);
  }
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 4)); g.setAttribute('aAt', new THREE.Float32BufferAttribute(at, 2)); g.setIndex(idx); return g;
}
function twigAttributes(g, data, glow, n, dynamic) {
  const a = new THREE.InstancedInterleavedBuffer(data, STRIDE), b = new THREE.InstancedInterleavedBuffer(glow, 8); if (dynamic) { a.setUsage(THREE.DynamicDrawUsage); b.setUsage(THREE.DynamicDrawUsage); }
  g.setAttribute('aRoot', new THREE.InterleavedBufferAttribute(a, 4, 0)); g.setAttribute('aDir', new THREE.InterleavedBufferAttribute(a, 4, 4)); g.setAttribute('aMisc', new THREE.InterleavedBufferAttribute(a, 4, 8)); g.setAttribute('aGlowA', new THREE.InterleavedBufferAttribute(b, 4, 0, true)); g.setAttribute('aGlowB', new THREE.InterleavedBufferAttribute(b, 4, 4, true)); g.instanceCount = n; return [a, b];
}

// the line of a twig in the shader; every twig material uses it
const LINE = `
attribute vec4 aRoot, aDir, aMisc, aGlowA, aGlowB; uniform vec2 uLit; varying vec3 vGlow; varying float vShade;
vec3 along_, side_, up_; vec3 line_(float t) {
  along_ = normalize(aDir.xyz - vec3(0., 2. * aDir.w * max(t, 0.), 0.)); side_ = normalize(cross(vec3(0., 1., .001), along_)); up_ = cross(along_, side_);
  return aRoot.xyz + aDir.xyz * aRoot.w * t - vec3(0., aDir.w * aRoot.w * t * abs(t), 0.);
}
float mid_() { return distance(aRoot.xyz + aDir.xyz * aRoot.w * .5, uEye); }
float hash_() { return fract(sin(dot(aRoot.xyz, vec3(12.99, 78.23, 37.72))) * 43758.5); }`;
const TINT = 'const vec3 TINT = vec3(.52, .55, .41);';
const DULL = ['lights_physical_fragment', '@\nmaterial.specularF90 = .25;'];   // no white sheen where the lamp shines from behind
const LIT = [['emissivemap_fragment', '@\ntotalEmissiveRadiance += diffuseColor.rgb * vGlow;'], ['lights_physical_fragment', '@\nmaterial.specularColor *= .25; material.specularF90 = .05;'], ['normal_fragment_begin', 'float faceDirection = 1.; vec3 normal = normalize(vNormal); vec3 nonPerturbedNormal = normal;']];

function cardShader(cells, far) {
  const list = [...cells.info.map(c => `vec4(${c.u.toFixed(5)}, ${c.v.toFixed(5)}, ${c.x0.toFixed(4)}, ${c.x1.toFixed(4)})`)], wide = cells.info.map(c => c.wide.toFixed(3));
  return {
    head: LINE + `\nconst vec4 CELL[${list.length}] = vec4[](${list.join(', ')}); const float WIDE[${list.length}] = float[](${wide.join(', ')}); varying vec2 vCard;`,
    vertex: [['beginnormal_vertex', `int cell_ = int(aMisc.x + .5); vec4 c_ = CELL[cell_]; float t_ = (position.x * WIDE[cell_] - c_.z) / (c_.w - c_.z); vec3 p_ = line_(t_);
      float spread_ = aMisc.y > 5. ? .56 : .82, roll_ = (aMisc.y > 5. ? aMisc.y - 10. : aMisc.y) + spread_ * position.z; vec3 flat_ = side_ * cos(roll_) + up_ * sin(roll_); p_ += flat_ * position.y * WIDE[cell_] * .25 * aMisc.w;
      vec2 out_ = p_.xz / max(length(p_.xz), .01);
      vec3 objectNormal = normalize(flat_ * position.y * .75 + vec3(out_.x * .35, .55, out_.y * .35));`],
    ['begin_vertex', `vec3 transformed = sway(p_, .15 + .75 * clamp(t_, 0., 1.)); vCard = vec2(c_.x + position.x * .5, c_.y + (position.y * .5 + .5) * .25);
      vGlow = aGlowA.rgb * uLit.x * 2.5 + aGlowB.rgb * uLit.y * 2.5; float reach_ = clamp(length(p_.xz) / max(aMisc.z, 1.), 0., 1.);
      vShade = (aMisc.z > 0. ? mix(${far ? '.34' : '.62'}, 1.05, pow(reach_, 1.3)) : .95) * (.8 + .4 * hash_());
      vKeep = keepLeaf(transformed); if (uNear > 0.) vKeep = min(vKeep, smoothstep(uNear * .8, uNear, mid_()));`],
    ['project_vertex', '@\nif (vKeep < .02) gl_Position = vec4(2., 2., 2., 1.);']],
    fragmentHead: 'varying vec3 vGlow; varying float vShade; varying vec2 vCard; ' + TINT,
    // the picture gets thinner in the small copies (mips): give back what the average took
    fragment: [['map_fragment', `vec4 leaf_ = texture2D(map, vCard); vec2 dx_ = dFdx(vCard) * 1024., dy_ = dFdy(vCard) * 1024.; float mip_ = max(0., .5 * log2(max(dot(dx_, dx_), dot(dy_, dy_)))); leaf_.a *= 1. + min(mip_, 4.) * ${far ? '.16' : '.24'}; diffuseColor *= vec4(leaf_.rgb * TINT * vShade, leaf_.a);`], ...LIT],
  };
}
/** the picture part of both crown materials */
const CROWN = { fragmentHead: 'varying vec3 vGlow; varying float vShade, vTip; varying vec2 vCard; ' + TINT, fragment: far => [['map_fragment', `vec4 leaf_ = texture2D(map, vCard); vec2 dx_ = dFdx(vCard) * 1024., dy_ = dFdy(vCard) * 1024.; float mip_ = max(0., .5 * log2(max(dot(dx_, dx_), dot(dy_, dy_)))); leaf_.a *= 1. + min(mip_, 4.) * ${far ? '.2' : '.24'};
  diffuseColor *= vec4(leaf_.rgb * TINT * mix(vec3(.86, .97, 1.04), vec3(1.42, 1.26, .84), vTip * vTip) * vShade, leaf_.a);`], ...LIT] };
function needleShader(segment) {
  return {
    head: LINE + '\nattribute vec2 aAt;',
    vertex: [['beginnormal_vertex', segment
      ? `vec3 p_ = line_(aAt.x); float m_ = aMisc.y; vec3 q_ = vec3(position.x, position.y * m_, position.z); vec2 o_ = normalize(q_.yz); p_ += along_ * q_.x + side_ * q_.y + up_ * q_.z + (side_ * o_.x + up_ * o_.y) * (aMisc.w - .9); vec3 objectNormal = normalize(along_ * normal.x + side_ * normal.y * m_ + up_ * normal.z);`
      : `float size_ = aAt.y < 0. ? 1. : aMisc.w * mix(1.12, .9, aAt.x), r_ = aMisc.y * 9.; vec3 p_ = line_(aAt.x); vec2 s_ = vec2(cos(r_), sin(r_)); vec3 a_ = side_ * s_.x + up_ * s_.y, b_ = up_ * s_.x - side_ * s_.y; p_ += (along_ * position.x + a_ * position.y + b_ * position.z) * size_; if (aAt.y > aRoot.w * .42) p_ = aRoot.xyz;
         vec3 objectNormal = normalize(along_ * normal.x + a_ * normal.y + b_ * normal.z + vec3(0., .25, 0.));`],
    ['begin_vertex', `vec3 transformed = sway(p_, .1 + .8 * aAt.x); vGlow = aGlowA.rgb * uLit.x * 2.5 + aGlowB.rgb * uLit.y * 2.5; vShade = .85 + .4 * hash_(); vKeep = min(keepLeaf(transformed), 1. - smoothstep(uNear * .8, uNear, mid_()));`],
    ['project_vertex', '@\nif (vKeep < .02) gl_Position = vec4(2., 2., 2., 1.);']],
    fragmentHead: 'varying vec3 vGlow; varying float vShade;', fragment: [['color_fragment', '@\ndiffuseColor.rgb *= vShade * vec3(.92, .82, .75); diffuseColor.a = 1.;'], ...LIT],
  };
}

/** What the camera can see, a little widened so that a list lasts for a few pictures: the cone round its view, and from the room only the front half of the tree. */
const cone = { on: false, x: 0, y: 0, z: 0, dx: 0, dy: 0, dz: 0, cos: 1, sin: 0, bx: 0, bz: 0, back: false,
  hides(x, y, z, r, behind) {
    if (this.back && x * this.bx + z * this.bz < -behind) return true; if (!this.on) return false;
    const a = x - this.x, b = y - this.y, c = z - this.z, along = a * this.dx + b * this.dy + c * this.dz, aside = Math.sqrt(Math.max(0, a * a + b * b + c * c - along * along)); return aside * this.cos - along * this.sin > r;
  } };
/** A large fixed shape of which only the pieces in view are drawn: runs of triangles that lie together. */
class Pieces {
  constructor(m, split = 1e9, size = 6) {   // split: from this place in the list on the second reach counts
    const g = m.geometry, p = g.attributes.position, idx = g.index.array, runs = [], c = [0, 0, 0], lo = [], hi = []; this.mesh = m; this.reach = this.reach2 = 1e9; this.split = split; this.all = idx;
    for (let i = 0, from = 0; i <= idx.length; i += 3) {
      let far = i === idx.length; if (!far) { for (let k = 0; k < 3; k++) c[k] = p.getComponent(idx[i], k); if (i === from) for (let k = 0; k < 3; k++) lo[k] = hi[k] = c[k]; far = i - from >= 180 || i === split || c.some((v, k) => Math.max(hi[k], v) - Math.min(lo[k], v) > size); }
      if (far && i > from) { runs.push(from, i, (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2, Math.hypot(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]) / 2 + .6); from = i; if (i < idx.length) { i -= 3; continue; } }
      if (i < idx.length) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], c[k]); hi[k] = Math.max(hi[k], c[k]); }
    }
    if (!m.userData.noRay) { const whole = g.clone(); whole.setIndex(g.index); this.rays = new THREE.Mesh(whole, m.material); this.rays.name = m.name + '_rays'; this.rays.visible = false; this.rays.matrixAutoUpdate = false; m.userData.noRay = true; m.parent.add(this.rays); }   // the ray that aims letters meets all of it
    // the first half of the list changes with the view, the second half is everything, for the shadow
    const twice = new idx.constructor(idx.length * 2); twice.set(idx); twice.set(idx, idx.length); this.drawn = idx.length; if (m.castShadow) { m.onBeforeShadow = () => g.setDrawRange(idx.length, idx.length); m.onAfterShadow = () => g.setDrawRange(0, this.drawn); }
    this.runs = new Float32Array(runs); this.index = new THREE.BufferAttribute(twice, 1).setUsage(THREE.DynamicDrawUsage); this.range = { start: 0, count: 0 }; g.setIndex(this.index); g.setDrawRange(0, idx.length); m.frustumCulled = false;
  }
  sort(eye) {
    const { runs, all } = this, to = this.index.array; let n = 0;
    for (let i = 0; i < runs.length; i += 6) { const far = runs[i] < this.split ? this.reach : this.reach2, x = runs[i + 2], y = runs[i + 3], z = runs[i + 4], r = runs[i + 5]; if (far <= 0 || cone.hides(x, y, z, r, 5) || (far < 1e9 && (x - eye.x) ** 2 + (y - eye.y) ** 2 + (z - eye.z) ** 2 > (far + r) ** 2)) continue; for (let k = runs[i], e = runs[i + 1]; k < e; k++) to[n++] = all[k]; }
    this.mesh.geometry.setDrawRange(0, n); this.drawn = n; this.any = n > 0; this.index.clearUpdateRanges(); this.range.count = n; if (n) { this.index.updateRanges.push(this.range); this.index.needsUpdate = true; }
  }
}
/** The same shape many times, fine near the camera and simple further away. */
class Many {
  constructor(name, near, far, mat, list, colors, flags) {
    this.list = list; this.at = list.map(m => new THREE.Vector3().setFromMatrixPosition(m)); this.colors = colors; this.flags = flags; this.meshes = [near, far].map((g, k) => {
      const geo = g.clone(); if (flags) geo.setAttribute('aFar', new THREE.InstancedBufferAttribute(new Float32Array(list.length), 1));
      const m = new THREE.InstancedMesh(geo, mat, list.length); m.name = name + (k ? '_far' : '_near'); m.userData.noRay = true; m.count = 0; m.frustumCulled = false; if (colors) m.setColorAt(0, colors[0]); return m;
    });
    // for the ray that aims letters: always the same simple shapes, never drawn; what comes and goes with the boughs is left out
    const still = list.filter((_, i) => !flags?.[i]); this.rays = new THREE.InstancedMesh(far, mat, still.length); still.forEach((m, i) => this.rays.setMatrixAt(i, m)); this.rays.name = name + '_rays'; this.rays.visible = false;
  }
  sort(eye, range, far, reach = 1e9) {
    const n = [0, 0]; for (let i = 0; i < this.list.length; i++) { const f = this.flags?.[i] ?? 0, p = this.at[i]; if ((f && !far) || cone.hides(p.x, p.y, p.z, 3, .3 * Math.hypot(p.x, p.z) + 1)) continue; const d2 = p.distanceToSquared(eye); if (d2 > reach * reach) continue; const k = d2 < range * range ? 0 : 1, m = this.meshes[k]; m.setMatrixAt(n[k], this.list[i]); if (this.colors) m.setColorAt(n[k], this.colors[i]); if (this.flags) m.geometry.attributes.aFar.setX(n[k], f); n[k]++; }
    this.meshes.forEach((m, k) => { m.count = n[k]; m.visible = n[k] > 0; m.instanceMatrix.needsUpdate = true; if (m.instanceColor) m.instanceColor.needsUpdate = true; if (this.flags) m.geometry.attributes.aFar.needsUpdate = true; m.boundingSphere = null; });
  }
}

// ------------------------------------------------------------------------------------------------
export async function createTree({ loadGltf, makeMaterials, quality = 'mid' }) {
  const [gltf, mats] = await Promise.all([loadGltf(file('data/tree.glb')), makeMaterials(file('data/materials.tree.json'))]);
  const began = performance.now(), group = new THREE.Group(); group.name = 'Tree'; const U = uniforms(), nodes = {}, noRay = m => { m.raycast = () => {}; m.userData.noRay = true; return m; };
  gltf.scene.updateMatrixWorld(true); gltf.scene.traverse(o => { if (o.isMesh) { const name = o.name.replace(/~$/, ''); nodes[name] = o; o.geometry.userData.place = o.matrixWorld.clone(); } });
  let info; gltf.scene.traverse(o => { if (o.userData.lists) info = o.userData; });
  const lists = {}; for (const [k, [view, rows, cols]] of Object.entries(info.lists)) { const a = new Float32Array(await gltf.parser.getDependency('bufferView', view)); lists[k] = Array.from({ length: rows }, (_, i) => a.subarray(i * cols, i * cols + cols)); }
  /** quantised points back to plain ones, so that instances need no second matrix */
  const plain = name => { const o = nodes[name] ?? nodes[name + '~']; if (!o) throw new Error('tree.glb has no ' + name); const g = new THREE.BufferGeometry(), src = o.geometry; for (const k of Object.keys(src.attributes)) { const s = src.attributes[k], n = s.itemSize, a = new Float32Array(s.count * n); for (let i = 0; i < s.count; i++) for (let c = 0; c < n; c++) a[i * n + c] = s.getComponent(i, c); g.setAttribute(k, new THREE.BufferAttribute(a, n)); } g.setIndex(src.index); g.applyMatrix4(src.userData.place); g.computeBoundingSphere(); return g; };
  const mesh = (name, geo, mat, cast = false) => { const m = new THREE.Mesh(geo, mat); m.name = name; m.castShadow = cast; m.receiveShadow = true; m.matrixAutoUpdate = false; group.add(m); return m; };

  // cells of the atlas
  const cells = { info: [] }; for (const [k, c] of Object.entries(info.cells)) cells[k] = c.at.map(([x, y]) => cells.info.push({ u: x * .5, v: 1 - (y + 1) * .25, x0: c.x0, x1: c.x1, wide: c.wide, hull: c.hull?.[c.at.findIndex(q => q[0] === x && q[1] === y)] }) - 1); { const c = info.cells.spray; cells.x0 = c.x0; cells.span = c.x1 - c.x0; cells.wide = c.wide; const h = c.hull.flatMap(q => [Math.max(...q[1]), Math.max(...q[2])]); cells.half = h.reduce((a, b) => a + b) / h.length; }

  // ---- growing
  const wood = new Build(), cotton = new Build(), near = [[], [], []].map(() => new Twigs()), crown = new Crown(cells, info.outline, lists.air), segments = new Twigs(), foil = [];
  const chunk = y => Math.min(2, Math.max(0, Math.floor(y / 50)));
  for (const [x, y, z, dx, dy, dz, len, prickly, seed] of lists.branches) growBranch({ x, y, z, dx, dy, dz, len, prickly, seed }, wood, cotton, near[chunk(y)], segments, cells);
  const T = new THREE.Vector3();
  lists.twigs.forEach(([x, y, z, dx, dy, dz, len, droop], i) => {   // the young shoots round the cut top
    const r = mulberry(1968 + i * 31), R = (a, b) => a + r() * (b - a), t = { x, y, z, dx, dy, dz, len, droop }; growTwig(t, R, near[chunk(y)], false, cells);
    const line = Array.from({ length: 5 }, (_, k) => point(t, k / 4, new THREE.Vector3())); wood.tube(line, line.map((_, k) => lerp(.06 + len * .022, .04, k / 4)), 5, [.34, .28, .26, .5]);
  });
  { const r = mulberry(1979), R = (a, b) => a + r() * (b - a), up = new THREE.Vector3(); for (let y = 92, k = 0; y < 146; y += R(.9, 1.5), k++) { const a = k * 2.39996 + R(-.3, .3), wide = lerp(.9, .45, (y - 92) / 54); up.set(Math.cos(a), R(.35, .7), Math.sin(a)).normalize(); crown.spray(new THREE.Vector3(Math.cos(a) * wide, y, Math.sin(a) * wide), up, R(4, 5.6) * lerp(1, .72, (y - 92) / 54), .1, R, 1); } }   // short shoots from the thin upper trunk, for whoever looks from the room
  { const busy = new Set(lists.ornaments.map(o => o[8])), r = mulberry(5); lists.boughs.forEach((b, i) => { const k = r(); crown.bough(b, busy.has(i) ? k * .3 : .2 + .8 * k); }); } foil.push(...crown.foil);

  // ---- how much light the bulbs throw on every twig: baked once, the two strings apart
  const lamps = lists.bulbs.map(b => ({ x: b[0], y: b[1], z: b[2], c: [b[3], b[4], b[5]], s: b[6], far: b[7] })).sort((a, b) => a.y - b.y);
  function glowOf(list, withFar) { const gain = withFar ? 120 : 85;
    const n = list.n, d = list.data, out = new Uint8Array(n * 8), sum = new Float32Array(6), R2 = withFar ? 49 : 30; let lo = 0; const order = Array.from({ length: n }, (_, i) => i).sort((a, b) => d[a * STRIDE + 1] - d[b * STRIDE + 1]);
    for (const i of order) {
      const o = i * STRIDE, h = d[o + 3] * .55, x = d[o] + d[o + 4] * h, y = d[o + 1] + d[o + 5] * h, z = d[o + 2] + d[o + 6] * h; while (lo < lamps.length && lamps[lo].y < y - 14) lo++; sum.fill(0);
      for (let k = lo; k < lamps.length && lamps[k].y < y + 8; k++) { const l = lamps[k]; if (l.far && !withFar) continue; const q = (l.x - x) ** 2 + (l.y - y) ** 2 + (l.z - z) ** 2; if (q > R2) continue; const w = (1 - q / R2) ** 2 / (1 + q * .22); for (let c = 0; c < 3; c++) sum[l.s * 3 + c] += l.c[c] * w; }
      for (let c = 0; c < 3; c++) { out[i * 8 + c] = Math.min(255, sum[c] * gain); out[i * 8 + 4 + c] = Math.min(255, sum[3 + c] * gain); }
    }
    return out;
  }
  /** the finished crown: sprays in random order (drawing fewer thins it evenly), their light and shade, a texture with all of them, and what is needed to choose quickly */
  function ripen(c) {
    const n = c.n, d = c.data, order = Array.from({ length: n }, (_, i) => i), r = mulberry(77), all = new Float32Array(Math.ceil(n / ROW) * ROW * 20), list = { n, data: new Float32Array(n * STRIDE) }; for (let i = n - 1; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [order[i], order[j]] = [order[j], order[i]]; }
    order.forEach((k, i) => { for (let q = 0; q < 20; q++) all[i * 20 + q] = d[k * 20 + q]; for (let q = 0; q < 8; q++) list.data[i * STRIDE + q] = d[k * 20 + q]; }); const glow = glowOf(list, true);
    c.box = new Float32Array(n * 8);     // middle xyz, radius, outward x z, chance, when (0 always, 1 only from afar, 2 only from near)
    c.line = new Float32Array(n * 12);   // root xyz, tip xyz, half its width, its bough's number, up xyz
    for (let i = 0; i < n; i++) {
      const o = i * 20, l = i * 12, L = all[o + 3], h = L * .5; for (let q = 0; q < 3; q++) { all[o + 12 + q] = glow[i * 8 + q] / 255; all[o + 16 + q] = glow[i * 8 + 4 + q] / 255; }
      const x = all[o] + all[o + 4] * h, z = all[o + 2] + all[o + 6] * h, w = Math.hypot(x, z) || 1; c.box.set([x, all[o + 1] + all[o + 5] * h, z, h * 1.45 + 1, x / w, z / w, all[o + 15], all[o + 19]], i * 8);
      const dx = all[o + 4], dy = all[o + 5] - all[o + 7], dz = all[o + 6], a = Math.hypot(dx, dz) || .001, m = Math.hypot(a, dy); for (let q = 0; q < 3; q++) c.line[l + q] = all[o + q]; c.line[l + 3] = all[o] + dx * L; c.line[l + 4] = all[o + 1] + dy * L; c.line[l + 5] = all[o + 2] + dz * L; c.line[l + 6] = cells.half * all[o + 11]; c.line[l + 7] = c.odds[order[i]]; c.line[l + 8] = -dx * dy / a / m; c.line[l + 9] = a / m; c.line[l + 10] = -dz * dy / a / m;
    }
    // shade: how much green hangs close above. Boxes of 4 units, each with the sprays in it
    const B = c.box, G = 26, H = 42, first = new Int32Array(G * G * H).fill(-1), next = new Int32Array(n), box = i => Math.min(G - 1, Math.max(0, B[i * 8] / 4 + G / 2 | 0)) + G * (Math.min(G - 1, Math.max(0, B[i * 8 + 2] / 4 + G / 2 | 0)) + G * Math.min(H - 1, Math.max(0, B[i * 8 + 1] / 4 | 0)));
    for (let i = 0; i < n; i++) if (B[i * 8 + 7] < 1.5) { const b = box(i); next[i] = first[b]; first[b] = i; }
    for (let i = 0, o = 0; i < n; i++, o += 8) {
      const x = B[o], y = B[o + 1], z = B[o + 2], gx = x / 4 + G / 2 | 0, gz = z / 4 + G / 2 | 0, gy = y / 4 | 0; let sum = 0;
      for (let q = Math.max(0, gz - 1); q <= gz + 1 && q < G; q++) for (let p = Math.max(0, gx - 1); p <= gx + 1 && p < G; p++) for (let k = Math.max(0, gy); k <= gy + 2 && k < H; k++) for (let j = first[p + G * (q + G * k)]; j >= 0; j = next[j]) { const e = j * 8, up = B[e + 1] - y; if (up < .5 || up > 8) continue; const side = Math.hypot(B[e] - x, B[e + 2] - z); if (side < 4) sum += (1 - side / 4) * (1 - up / 8) * B[e + 3] * .2; }
      all[i * 20 + 10] *= lerp(1.2, .42, clamp01(sum * SHADE));
    }
    const t = new THREE.DataTexture(all, ROW * 5, Math.ceil(n / ROW), THREE.RGBAFormat, THREE.FloatType); t.needsUpdate = true; U.uSprays.value = t; c.data = null;
  }
  /** cards in random order, so that drawing fewer of them thins the tree evenly */
  function shuffled(list, seed) { const r = mulberry(seed), d = list.data, n = list.n, idx = Array.from({ length: n }, (_, i) => i); for (let i = n - 1; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [idx[i], idx[j]] = [idx[j], idx[i]]; } const out = new Float32Array(n * STRIDE); idx.forEach((k, i) => { for (let c = 0; c < STRIDE; c++) out[i * STRIDE + c] = d[k * STRIDE + c]; }); return { data: out, n }; }

  // ---- materials
  const leaf = mats.get('Tree_Needles'), leafFar = mats.get('Tree_NeedlesFar'), leafMid = mats.get('Tree_NeedlesMid'), nearMat = mats.get('Tree_NeedlesNear'), bark = mats.get('Tree_Bark'), glass = mats.get('Tree_Glass'), toy = mats.get('Tree_Toys'), white = mats.get('Tree_Cotton'), foilMat = mats.get('Tree_Foil'), prick = mats.get('Tree_Prickles'), starMat = mats.get('Tree_Star');
  const nearMat2 = mats.get('Tree_NeedlesBranch'); for (const m of [leaf, leafFar, leafMid]) { m.alphaToCoverage = true; m.vertexColors = false; m.side = THREE.DoubleSide; }
  const shadowMat = new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking, map: leaf.map, alphaTest: .5, side: THREE.DoubleSide }), shader = cardShader(cells, false);
  patch(leaf, U, 'cards', { ...shader, flip: true }); 
  const layout = [], K = Math.max(...info.cells.spray.twigs.map(t => t.length)) + 2; for (const [first, ...rest] of info.cells.spray.twigs) { const l = first[4] / 3, rows = [0, 1, 2].map(k => [first[0] + l * k, 0, first[0] + l * (k + 1), 0]).concat(rest.map(([x, y, dx, dy, size]) => [x, y, x + dx * size, y + dy * size])); while (rows.length < K) rows.push([0, 0, 0, 0]); layout.push(...rows); }
  const crownShader = sprayShader(cells); patch(leafFar, U, 'sprays', { ...crownShader, fragmentHead: CROWN.fragmentHead, fragment: CROWN.fragment(true), flip: true }); patch(leafMid, U, 'spray-twigs', { ...twigShader(cells, layout, K), fragmentHead: CROWN.fragmentHead, fragment: CROWN.fragment(false) });
  const crownShadow = new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking, map: leaf.map, alphaTest: .4, side: THREE.DoubleSide }); patch(crownShadow, U, 'sprays-shadow', { head: crownShader.head, vertex: [['begin_vertex', `${crownShader.vertex[0][1].replace('vec3 objectNormal =', 'vec3 unused_ =')} vec3 transformed = p_; vKeep = 1.;`]], fragmentHead: 'varying vec2 vCard;', fragment: [['map_fragment', 'diffuseColor.a = texture2D(map, vCard).a;']] });
  patch(nearMat, U, 'needles', needleShader(false)); patch(nearMat2, U, 'needles-branch', needleShader(true));
  patch(shadowMat, U, 'cards-shadow', { head: shader.head, vertex: [['begin_vertex', `vec3 objectNormal; ${shader.vertex[0][1].replace('vec3 objectNormal =', 'objectNormal =')} vec3 transformed = p_; vCard = vec2(c_.x + position.x * .5, c_.y + (position.y * .5 + .5) * .25); vGlow = vec3(0.); vShade = 1.; vKeep = 1.;`]], fragmentHead: 'varying vec2 vCard;', fragment: [['map_fragment', 'diffuseColor.a = texture2D(map, vCard).a;']] });
  // wood: vertex colour alpha 0 = a branch he climbs, 0.5 = a thin twig, 1 = the trunk (never dissolves)
  const DUST = `diffuseColor.rgb *= vColor.rgb;
if (vKeep < .3) { float light_ = dot(diffuseColor.rgb, vec3(1.5)), clump_ = sin(vAt.x * 2.3 + vAt.y) * sin(vAt.z * 2.7 - vAt.y * .7) * .14; diffuseColor.rgb = mix(diffuseColor.rgb, vec3(.62, .68, .8), .85 * smoothstep(.62, .95, vTop + clump_ + (light_ - .2) * .9)); }`;   // the branches he climbs: a thin dusting of snow on top, on the ridges of the bark
  patch(bark, U, 'bark', { exact: 'vKeep > .9 ? 1. : vKeep > .3 ? keepLeaf(vAt) : keepWood(vAt)', head: 'varying float vTop;', fragmentHead: 'varying float vTop;', vertex: [['begin_vertex', '@\nvAt = transformed; vKeep = color.a; vTop = normal.y;']], fragment: [['color_fragment', DUST], DULL] });
  const farBark = mats.get('Tree_BarkFar'); patch(farBark, U, 'bark-far', { exact: 'keepStem(vAt, vKeep)', vertex: [['begin_vertex', '@\nvAt = transformed; vKeep = color.a;']], fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb;'], DULL] });
  patch(white, U, 'cotton', { exact: 'vAt.y < .3 ? 1. : vAt.y < uFeet + .3 && uEye.y > uFeet ? smoothstep(.7, 2.6, distance(vAt, uEye)) : keepLeaf(vAt)', vertex: [['begin_vertex', '@\nvAt = transformed;']] });
  // instances: the colour of the instance only where the shape says so (alpha 1), silver and brass stay themselves
  patch(glass, U, 'glass', { head: 'attribute float aFar;', vertex: [['color_vertex', 'vColor = vec4(1.); vColor.rgb = color.rgb;\n#ifdef USE_INSTANCING_COLOR\nvColor.rgb *= mix(vec3(1.), instanceColor.xyz, color.a);\n#endif'],
    ['begin_vertex', '@\n{ vec3 w_ = (instanceMatrix * vec4(position, 1.)).xyz, s_ = sway(instanceMatrix[3].xyz, 1.) - instanceMatrix[3].xyz; vKeep = keepLeaf(instanceMatrix[3].xyz - instanceMatrix[1].xyz * 1.4); if (aFar > .5) vKeep = min(vKeep, uFar); transformed += (transpose(mat3(instanceMatrix)) * s_) / dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz); }']] });
  patch(prick, U, 'prickles', { fragment: [DULL], vertex: [['begin_vertex', '@\nvKeep = keepLeaf((instanceMatrix * vec4(position, 1.)).xyz);']] });
  patch(foilMat, U, 'foil', { vertex: [['begin_vertex', '@\n{ vec3 w_ = (instanceMatrix * vec4(position, 1.)).xyz; vKeep = keepLeaf(w_); vec3 s_ = (sway(w_, 1. - position.y) - w_) * 2.5; transformed += (transpose(mat3(instanceMatrix)) * s_) / vec3(dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz), dot(instanceMatrix[1].xyz, instanceMatrix[1].xyz), dot(instanceMatrix[2].xyz, instanceMatrix[2].xyz)); }']] });
  // toys: vertex colour alpha = how metallic
  const toyLit = { vertex: [['begin_vertex', '@\n#ifdef USE_INSTANCING\nvKeep = keepLeaf((instanceMatrix * vec4(position, 1.)).xyz);\n#else\nvKeep = keepLeaf(transformed);\n#endif']], fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb;'], ['metalnessmap_fragment', 'float metalnessFactor = metalness * vColor.a;']] }; patch(toy, U, 'toys', toyLit);
  const starLit = { value: .55 }; U.uStar = starLit; patch(starMat, U, 'star', { vertex: [['begin_vertex', '@\nvKeep = 1.;']], fragmentHead: 'uniform float uStar;', fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb;'], ['metalnessmap_fragment', 'float metalnessFactor = metalness * mix(.25, 1., vColor.a);'], ['emissivemap_fragment', '@\ntotalEmissiveRadiance += vColor.rgb * vec3(1., .58, .1) * uStar * 2.6 * (1. - vColor.a);']] });

  // ---- meshes
  const sphere = (y, r) => new THREE.Sphere(new THREE.Vector3(0, y, 0), r);
  mesh('Trunk', plain('Trunk'), bark, true); mesh('Wood', wood.geometry(), bark, true); const thick = crown.wood.i.length, boughWood = noRay(mesh('BoughWood', crown.wood.append(crown.thin).geometry(), farBark));
  const foot = plain('Cotton'), heap = new Build(); { const p = foot.attributes.position, n = foot.attributes.normal; for (let i = 0; i < p.count; i++) { const y = p.getY(i), low = y < 20 ? .1 : 1, k = Math.hypot(n.getX(i) * low, n.getY(i), n.getZ(i) * low) || 1; heap.add(p.getX(i), y * low, p.getZ(i), n.getX(i) * low / k, n.getY(i) / k, n.getZ(i) * low / k, 0, 0, [1, 1, 1, 0]); } /* round the trunk he walks over it: thin snow, no heap he would stand in to his chest */ for (const i of foot.index.array) heap.i.push(i); } const snow = heap.i.length, wool = mesh('Cotton', heap.append(cotton).geometry(false), white);
  mesh('Toys', plain('Toys'), toy, true); const faces = noRay(mesh('Faces', plain('Faces'), toy));
  /** triangles sorted by height, so that only a slice of a tall mesh can be drawn */
  const slices = m => { const g = m.geometry, y = g.attributes.position, idx = g.index.array, n = idx.length / 3, mid = Float32Array.from({ length: n }, (_, i) => (y.getY(idx[i * 3]) + y.getY(idx[i * 3 + 1]) + y.getY(idx[i * 3 + 2])) / 3), order = Array.from({ length: n }, (_, i) => i).sort((a, b) => mid[a] - mid[b]), out = new idx.constructor(idx.length); order.forEach((k, i) => { for (let c = 0; c < 3; c++) out[i * 3 + c] = idx[k * 3 + c]; }); g.setIndex(new THREE.BufferAttribute(out, 1)); const at = order.map(k => mid[k]), find = v => { let lo = 0, hi = n; while (lo < hi) { const h = lo + hi >> 1; if (at[h] < v) lo = h + 1; else hi = h; } return lo; }; return (from, to) => { const a = find(from), b = find(to); g.setDrawRange(a * 3, (b - a) * 3); m.visible = b > a; }; };
  const showFaces = slices(faces), pieces = [new Pieces(boughWood, thick), new Pieces(wool, snow), new Pieces(group.getObjectByName('Wood'))];
  const cards = near.map((list, k) => { const s = shuffled(list, k + 5), g = cardGeometry(2); s.glow = glowOf(s, false); twigAttributes(g, s.data, s.glow, s.n); g.boundingSphere = sphere(k * 50 + 25, 34); const m = noRay(mesh('Needles_' + k, g, leaf, true)); m.customDepthMaterial = shadowMat; m.userData.all = s.n; s.mesh = m; return s; });
  // the crown: two meshes that get a new list of sprays whenever the view changes, and one that only throws the shadow
  const NEARBY = 420; ripen(crown); const lists2 = [sprayGeometry(info.stations), twigsGeometry(K), sprayGeometry(info.stations)].map((g, k) => { const a = new THREE.InstancedBufferAttribute(new Uint16Array((k === 1 ? NEARBY : crown.n) * 2), 2); if (k < 2) a.setUsage(THREE.DynamicDrawUsage); else for (let i = 0; i < crown.n; i++) { a.array[i * 2] = i; a.array[i * 2 + 1] = 255; } g.setAttribute('aPick', a); g.boundingSphere = sphere(75, 120); g.instanceCount = 0; return { g, a, range: { start: 0, count: 0 } }; });
  const [sprayList, twigList, shadowList] = lists2, sprays = noRay(mesh('Crown', sprayList.g, leafFar)), sprayTwigs = noRay(mesh('CrownNear', twigList.g, leafMid)), shade = noRay(mesh('CrownShadow', shadowList.g, new THREE.MeshBasicMaterial({ map: leaf.map, alphaTest: .4, side: THREE.DoubleSide }), true));
  for (const m of [sprays, sprayTwigs, shade]) { m.frustumCulled = false; m.receiveShadow = false; } sprayTwigs.renderOrder = -3; sprays.renderOrder = -2; shade.customDepthMaterial = crownShadow; shade.receiveShadow = false;
  shade.onBeforeShadow = () => { shadowList.g.instanceCount = Math.ceil(crown.n * .14); }; shade.onAfterShadow = () => { shadowList.g.instanceCount = 0; };
  const most = LEVELS.high.most, segGlow = glowOf(segments, false), segData = new Float32Array(segments.data), close = [];
  for (const [name, geo, mat, max] of [['Needles_near', needleGeometry(70, { length: 1, width: .05, stem: true, seed: 3 }), nearMat, most], ['Needles_branch', needleGeometry(54, { length: .95, width: .048, free: 1, seed: 9 }), nearMat2, 160]]) { const buffers = twigAttributes(geo, new Float32Array(max * STRIDE), new Uint8Array(max * 8), 0, true); geo.boundingSphere = sphere(75, 200); const m = noRay(mesh(name, geo, mat)); m.frustumCulled = false; m.visible = false; close.push({ m, geo, buffers, max }); }

  const colors = info.colours.map(c => new THREE.Color(c)), many = [], M = () => new THREE.Matrix4(), q = new THREE.Quaternion(), V = (...a) => new THREE.Vector3(...a), Y = V(0, 1, 0);
  ['Ball', 'Searchlight', 'Icicle', 'Cone'].forEach((name, k) => { const l = lists.ornaments.filter(o => o[5] === k); many.push(new Many(name, plain(name + '_near'), plain(name + '_far'), glass, l.map(o => M().compose(V(o[0], o[1], o[2]), q.setFromAxisAngle(Y, o[3]), V(o[4], o[4], o[4]))), l.map(o => colors[o[6]]), l.map(o => o[7]))); });
  const matrix = r => M().compose(V(r[0], r[1], r[2]), new THREE.Quaternion(r[3], r[4], r[5], r[6]), V(r[7], r[8], r[9]));
  const tufts = new Many('Prickles', plain('Prickles_near'), plain('Prickles_far'), prick, lists.tufts.map(matrix)); for (const m of [...many, tufts]) group.add(m.rays); for (const m of [...many, tufts]) for (const i of m.meshes) { i.castShadow = m !== tufts; i.receiveShadow = false; group.add(i); }
  const pine = plain('Pinecone'), box = (pine.computeBoundingBox(), pine.boundingBox), rough = new THREE.LatheGeometry([[0, 0], [.72, .1], [1, .36], [.8, .7], [0, 1]].map(([r, h]) => new THREE.Vector2(r * box.max.x * .92, lerp(box.min.y, box.max.y, h))), 7), tone = new Float32Array(rough.attributes.position.count * 4); { const c = pine.attributes.color, sum = [0, 0, 0, 0]; for (let i = 0; i < c.count; i++) for (let k = 0; k < 4; k++) sum[k] += c.getComponent(i, k) / c.count; for (let i = 0; i < tone.length; i++) tone[i] = sum[i & 3]; } rough.setAttribute('color', new THREE.BufferAttribute(tone, 4)); { const u = pine.attributes.uv, a = rough.attributes.uv; for (let i = 0; i < a.count; i++) a.setXY(i, u.getX(0), u.getY(0)); }
  const cones = new Many('MemoryCones', pine, rough, toy, lists.cones.map(matrix)); group.add(cones.rays, ...cones.meshes);
  // strips of foil that turn as they hang
  const strip = new Build(); for (let p = 0; p <= 6; p++) { const v = p / 6, a = v * 3.2, x = Math.cos(a) * .032, z = Math.sin(a) * .032; strip.add(-x, -v, -z, -Math.sin(a), 0, Math.cos(a), 0, 0, [1, 1, 1, 1]); strip.add(x, -v, z, -Math.sin(a), 0, Math.cos(a), 0, 0, [1, 1, 1, 1]); if (p) strip.strip(p * 2 - 2, 1); }
  const foilMesh = noRay(new THREE.InstancedMesh(strip.geometry(false), foilMat, foil.length)); foil.forEach(([p, drop, turn], i) => foilMesh.setMatrixAt(i, M().compose(V(...p), q.setFromAxisAngle(Y, turn), V(1, drop, 1)))); foilMesh.name = 'Foil'; foilMesh.frustumCulled = false; group.add(foilMesh);

  // the star: grows and leans toward whoever looks from afar (StarGlow)
  const star = mesh('Star', plain('Star'), starMat); star.matrixAutoUpdate = true; star.position.set(0, 153, 0); star.frustumCulled = false;

  // the bulbs on the long boughs come and go with them, so they are drawn here (glass and glow in one); those of web/data/bulbs.json belong to garland.js
  const on = lamps.filter(l => l.far), quad = new THREE.InstancedBufferGeometry(); quad.setAttribute('position', new THREE.Float32BufferAttribute([-1, -1, 0, 1, -1, 0, 1, 1, 0, -1, 1, 0], 3)); quad.setIndex([0, 1, 2, 0, 2, 3]); quad.setAttribute('aAt', new THREE.InstancedBufferAttribute(new Float32Array(on.flatMap(l => [l.x, l.y, l.z, l.s])), 4)); quad.setAttribute('aColor', new THREE.InstancedBufferAttribute(new Float32Array(on.flatMap(l => l.c)), 3)); quad.instanceCount = on.length;
  const bulbMat = new THREE.ShaderMaterial({ uniforms: { uLit: U.uLit }, transparent: true, depthWrite: false, premultipliedAlpha: true, blending: THREE.CustomBlending, blendSrc: THREE.OneFactor, blendDst: THREE.OneMinusSrcAlphaFactor,
    vertexShader: `attribute vec4 aAt; attribute vec3 aColor; uniform vec2 uLit; varying vec2 vP; varying vec3 vC; varying float vL, vR;
      void main() { vL = aAt.w < .5 ? uLit.x : uLit.y; vC = aColor; vec4 v = viewMatrix * vec4(aAt.xyz, 1.); float d = -v.z, small = mix(1., .7, smoothstep(55., 110., aAt.y)), glass = (.5 + d * .0021) * small, r = (1.6 + d * .0145) * small; vR = r / glass; vP = position.xy; v.xyz += normalize(-v.xyz) * 1.1; v.xy += position.xy * r; gl_Position = projectionMatrix * v; vL *= smoothstep(9., 18., d); if (vL < .01) gl_Position = vec4(2., 2., 2., 1.); }`,
    fragmentShader: `varying vec2 vP; varying vec3 vC; varying float vL, vR; void main() { float d = length(vP); if (d > 1.) discard; vec2 g = vP * vR * vec2(1.15, .85); float e = length(g), body = 1. - smoothstep(.8, 1.05, e), f = max(0., 1. - e * e);
      vec3 hot = mix(vC, vec3(1., .86, .62), .55 * f) * (.7 + 2.6 * f) * vL; float halo = (exp(-d * d * 8.) * .24 + exp(-d * d * 45.) * .4) * (1. - d * d); vec3 c = mix(vC * halo * vL * 1.5, hot, body); gl_FragColor = vec4(c / (1. + c * .25), body * min(1., vL * 2.));
      #include <colorspace_fragment>
    }` }), farBulbs = noRay(new THREE.Mesh(quad, bulbMat)); farBulbs.name = 'BoughBulbs'; farBulbs.frustumCulled = false; farBulbs.renderOrder = 24; group.add(farBulbs);

  // ---- every frame
  const climbed = group.getObjectByName('Wood'); let wasFar = null, wasBare = null, level = LEVELS[quality] ?? LEVELS.mid, farWanted = true, first = true, moved = true, lit = null, focus = null; const seen = new THREE.Vector3(1e9, 0, 0), last = new THREE.Vector3(), to = new THREE.Vector3(), turn = new THREE.Quaternion(), tilt = new THREE.Quaternion(), X = V(1, 0, 0);
  const picks = []; // reused
  function fillNear(eye) {
    const r = level.near, [twigs, segs] = close; if (!r) { twigs.m.visible = segs.m.visible = false; return; }
    const [a, b] = twigs.buffers; let n = 0; const reach = (r + 1.5) ** 2; picks.length = 0;
    for (let k = 0; k < cards.length; k++) { const s = cards[k], d = s.data, count = s.mesh.geometry.instanceCount; if (Math.abs(k * 50 + 25 - eye.y) > 25 + r + 6 && k < 2) continue; for (let i = 0; i < count; i++) { const o = i * STRIDE; if (d[o + 9] > 5) continue; const h = d[o + 3] * .5, x = d[o] + d[o + 4] * h - eye.x, y = d[o + 1] + d[o + 5] * h - eye.y, z = d[o + 2] + d[o + 6] * h - eye.z, q2 = x * x + y * y + z * z; if (q2 < reach) picks.push(q2, k, i); } }
    // more than allowed: a smaller circle, so that none is missing in the middle
    let limit = reach; const have = picks.length / 3; if (have > level.most) { const sorted = []; for (let i = 0; i < picks.length; i += 3) sorted.push(picks[i]); sorted.sort((p, q) => p - q); limit = sorted[level.most - 1]; }
    U.uNear.value = Math.min(r, Math.max(3, Math.sqrt(limit) - 1.5));
    for (let i = 0; i < picks.length && n < twigs.max; i += 3) { if (picks[i] > limit) continue; const s = cards[picks[i + 1]], j = picks[i + 2]; a.array.set(s.data.subarray(j * STRIDE, j * STRIDE + STRIDE), n * STRIDE); b.array.set(s.glow.subarray(j * 8, j * 8 + 8), n * 8); n++; }
    twigs.geo.instanceCount = n; twigs.m.visible = n > 0; a.needsUpdate = b.needsUpdate = true;
    const [c, e] = segs.buffers; let m = 0; for (let i = 0; i < segments.n && m < segs.max; i++) { const o = i * STRIDE, x = segData[o] - eye.x, y = segData[o + 1] - eye.y, z = segData[o + 2] - eye.z; if (x * x + y * y + z * z > reach) continue; c.array.set(segData.subarray(o, o + STRIDE), m * STRIDE); e.array.set(segGlow.subarray(i * 8, i * 8 + 8), m * 8); m++; }
    segs.geo.instanceCount = m; segs.m.visible = m > 0; c.needsUpdate = e.needsUpdate = true;
  }
  function setQuality(name) {
    level = LEVELS[name] ?? LEVELS.mid; U.uNear.value = level.near; moved = true;
    for (const s of cards) s.mesh.geometry.instanceCount = Math.ceil(s.n * level.cards); U.uGrow.value = level.grow; pieces[0].reach = level.wood; pieces[0].reach2 = Math.min(48, level.reach * .75); pieces[1].reach2 = Math.min(60, level.reach); pieces[2].reach = level.reach; sprayList.g.setIndex(sprayList.g.userData[level.flat ? 'flat' : 'folded']); stale = true; known = false;   // the shadow is drawn anew: once with everything
  }
  // ---- which sprays are drawn: the nearest first, only what is in view, nothing that lies behind enough green or hides him, twig by twig near the lens
  let stale = true, known = false; const view = { eye: new THREE.Vector3(), x: new THREE.Vector3(), y: new THREE.Vector3(), z: new THREE.Vector3(), tx: 1, ty: 1 }, used = { eye: new THREE.Vector3(1e9, 0, 0), z: new THREE.Vector3(), him: new THREE.Vector3(), far: -1, tx: 0, on: false, busy: false, wait: 0, dt: 0, run: 1 };
  const BINS = 128, bins = new Uint16Array(BINS + 1), taken = new Uint16Array(crown.n), bin = new Uint8Array(crown.n), line = new Uint16Array(crown.n), away1 = new Float32Array(crown.n), closer = new Float32Array(crown.n);
  const keep = new Float32Array(crown.n), fine = new Float32Array(crown.n), run = new Uint32Array(crown.n), hid = new Uint8Array(crown.n); let reach3 = level.twigs;   // of every spray: how much of it is there, how much of that is built from twigs, when it was last in view, behind too much green
  sprays.onBeforeRender = (renderer, scene, cam) => { if (!cam.isPerspectiveCamera) return; const e = cam.matrixWorld.elements; view.eye.set(e[12], e[13], e[14]); if (view.eye.distanceToSquared(U.uEye.value) > 9) return; known = true; view.x.set(e[0], e[1], e[2]); view.y.set(e[4], e[5], e[6]); view.z.set(-e[8], -e[9], -e[10]); view.ty = 1 / cam.projectionMatrix.elements[5]; view.tx = 1 / cam.projectionMatrix.elements[0]; };
  function send(l, n) { l.g.instanceCount = n; l.range.start = 0; l.range.count = n * 2; l.a.updateRanges.length = 0; if (n) { l.a.updateRanges.push(l.range); l.a.needsUpdate = true; } }
  // the picture in small squares: how many layers of green each has in front
  const SIDE = 72, layers = new Float32Array(SIDE * SIDE), under = new Int32Array(SIDE * SIDE); let gx = 36, gy = 36, sx = 1, sy = 1, found = 0, thin_ = 0;
  /** the least green in front of a strip from a to b (seen from the eye), half as wide as w; 0 when that can't be said. Remembers its squares for lay(). */
  function before(ax, ay, az, bx, by, bz, w) {
    const { x: X, y: Y, z: Z } = view, za = ax * Z.x + ay * Z.y + az * Z.z, zb = bx * Z.x + by * Z.y + bz * Z.z; found = 0; if (za < 1 || zb < 1) return 0;
    const px = ((ax * X.x + ay * X.y + az * X.z) / za * sx + .5) * gx, py = ((ax * Y.x + ay * Y.y + az * Y.z) / za * sy + .5) * gy, qx = ((bx * X.x + by * X.y + bz * X.z) / zb * sx + .5) * gx, qy = ((bx * Y.x + by * Y.y + bz * Y.z) / zb * sy + .5) * gy;
    const r = w * 2 / (za + zb) * sx * gx, ux = qx - px, uy = qy - py, l2 = ux * ux + uy * uy + 1e-6; let least = 1e9; thin_ = 1;
    if (r > .5) for (let y = Math.max(0, Math.min(py, qy) - r | 0), y1 = Math.min(gy - 1, Math.max(py, qy) + r | 0); y <= y1; y++) for (let x = Math.max(0, Math.min(px, qx) - r | 0), x1 = Math.min(gx - 1, Math.max(px, qx) + r | 0); x <= x1; x++) {
      const cx = x + .5 - px, cy = y + .5 - py, t = clamp01((cx * ux + cy * uy) / l2), ex = cx - ux * t, ey = cy - uy * t; if (ex * ex + ey * ey > r * r) continue; const c = y * SIDE + x; under[found++] = c; if (layers[c] < least) least = layers[c];
    }
    if (!found) { // smaller than a square, or a thin line: the squares its middle line runs through
      const n = Math.min(12, Math.ceil(Math.max(Math.abs(ux), Math.abs(uy)))) || 1; thin_ = Math.min(1, 2 * r * Math.sqrt(l2) / n + r * r * 2 / n);
      for (let k = 0; k < n; k++) { const t = (k + .5) / n, x = px + ux * t | 0, y = py + uy * t | 0; if (x < 0 || y < 0 || x >= gx || y >= gy) continue; const c = y * SIDE + x; under[found++] = c; if (layers[c] < least) least = layers[c]; }
    }
    return found ? least : 0;
  }
  const lay = much => { for (let k = 0; k < found; k++) layers[under[k]] += much * thin_; };
  const nearer = (a, b) => a.d - b.d, logs = Array.from({ length: 13 }, (_, i) => ({ y: i * 12, d: 0 }));   // the trunk hides a lot as well
  /** is this spray before the lens, too close to him, or in the way to him (and a little behind him)? */
  function inTheWay(l, eye, chance) {
    const S = crown.line, ax = S[l], ay = S[l + 1], az = S[l + 2], ux = S[l + 3] - ax, uy = S[l + 4] - ay, uz = S[l + 5] - az, l2 = ux * ux + uy * uy + uz * uz, wide = S[l + 6] * .45, odd = chance * 2 - 1;
    let x = eye.x - ax, y = eye.y - ay, z = eye.z - az, t = clamp01((x * ux + y * uy + z * uz) / l2); x -= ux * t; y -= uy * t; z -= uz * t; let r = 2.5 + odd * .5 + wide; if (x * x + y * y + z * z < r * r) return true;
    const F = U.uFocus.value; if (F.w <= 0) return false;
    x = F.x - ax; y = F.y - ay; z = F.z - az; t = clamp01((x * ux + y * uy + z * uz) / l2); x -= ux * t; y -= uy * t; z -= uz * t; r = 4.1 + odd * .5 + wide; if (x * x + y * y + z * z < r * r) return true;
    let vx = F.x - eye.x, vy = F.y - eye.y, vz = F.z - eye.z; const far = Math.hypot(vx, vy, vz) || .001; vx /= far; vy /= far; vz /= far;
    for (let k = 0; k < 4; k++) { const q = k / 3, px = ax + ux * q - eye.x, py = ay + uy * q - eye.y, pz = az + uz * q - eye.z, along = px * vx + py * vy + pz * vz; if (along <= 0 || along > far + DEEP + odd * 2) continue; const hole = (along < far ? lerp(1.4, 3.7, along / far) : lerp(3.7, 5, (along - far) / DEEP)) + wide + odd * .5; if (px * px + py * py + pz * pz - along * along < hole * hole) return true; }
    return false;
  }
  function choose(eye, dt, some, away, jump) {
    const inView = known && view.eye.distanceToSquared(eye) < 9, F = U.uFocus.value, far = U.uFar.value; used.dt += dt; used.wait--;
    const still = !stale && used.on === inView && used.far === far && used.eye.distanceToSquared(eye) < (away > 60 ? .09 : .01) && used.z.dot(view.z) > .99995 && used.tx === view.tx && used.him.distanceToSquared(F) < .01;
    if (!jump && !stale && (still ? !used.busy : used.wait > 0)) return;
    const at_once = jump || used.on !== inView, step = at_once ? 1 : used.dt / FADE; used.on = inView; used.dt = 0; used.wait = level.every; used.eye.copy(eye); used.z.copy(view.z); used.him.copy(F); used.far = far; used.tx = view.tx; stale = !inView; const now = ++used.run;
    const B = crown.box, S = crown.line, count = Math.min(crown.n, Math.ceil(crown.n * level.crown)), { x: X, y: Y, z: Z } = view, tx = view.tx * 1.06 + .1, ty = view.ty * 1.06 + .1, wx = Math.sqrt(1 + tx * tx), wy = Math.sqrt(1 + ty * ty), grow = level.grow, back = clamp01((away - 50) / 12), bx = eye.x / Math.max(away, .01), bz = eye.z / Math.max(away, .01); let n = 0; bins.fill(0);
    for (let i = 0, o = 0; i < count; i++, o += 8) {
      const only = B[o + 7]; if (only > .5 && (only > 1.5 ? far >= 1 : !some)) continue; const dx = B[o] - eye.x, dy = B[o + 1] - eye.y, dz = B[o + 2] - eye.z, rad = B[o + 3] * grow;
      if (inView) { const z = dx * Z.x + dy * Z.y + dz * Z.z; if (z < -rad) continue; const lx = Math.abs(dx * X.x + dy * X.y + dz * X.z), ly = Math.abs(dx * Y.x + dy * Y.y + dz * Y.z); if (lx > z * tx + rad * wx || ly > z * ty + rad * wy) continue; }
      const d = Math.sqrt(dx * dx + dy * dy + dz * dz); away1[i] = d; taken[n] = i; const b = d < 40 ? d * 2 | 0 : Math.min(BINS - 1, 80 + (d - 40) / 3 | 0); bin[n++] = b; bins[b + 1]++;
    }
    for (let b = 0; b < BINS; b++) bins[b + 1] += bins[b]; for (let i = 0; i < n; i++) line[bins[bin[i]]++] = taken[i];
    // the squares: about as many for every shape of the picture
    { const shape = Math.sqrt(clampShape(tx / ty)); gx = Math.round(38 * shape); gy = Math.round(38 / shape); sx = .5 / tx; sy = .5 / ty; layers.fill(0); for (const l of logs) l.d = Math.hypot(away, l.y + 6 - eye.y); logs.sort(nearer); }
    let log = 0, out = 0, close = 0, near = 0, busy = false; const a = sprayList.a.array, c = twigList.a.array, open = uOpenFor(eye.y), inside = far < .5, R2 = level.twigs, r3 = reach3; U.uOpen.value = open;
    for (let k = 0; k < n; k++) {
      const i = line[k], o = i * 8, l = i * 12, d = away1[i], chance = B[o + 6], only = B[o + 7]; if (inView) while (log < 13 && logs[log].d + 2 < d) { const h = logs[log++]; if (before(-eye.x, h.y - eye.y, -eye.z, -eye.x, h.y + 12 - eye.y, -eye.z, 1.5)) lay(9); else if (found) lay(9); }
      let want = only > 1.5 ? far < chance * .9 + .05 : only > .5 ? far > chance * .9 + .05 : true;
      if (want && back > chance * .9 && B[o + 4] * bx + B[o + 5] * bz + chance * .55 < -.42) want = false;
      if (want && inside && d > 9 && S[l + 7] > lerp(1.02, open, smooth((d - 9) / 12))) want = false;
      if (want && d < 40 && inTheWay(l, eye, chance)) want = false;
      if (want && inView) {
        const vx = (B[o] - eye.x) / d, vy = (B[o + 1] - eye.y) / d, vz = (B[o + 2] - eye.z) / d, face = Math.abs(vx * S[l + 8] + vy * S[l + 9] + vz * S[l + 10]);
        const front = before(S[l] - eye.x, S[l + 1] - eye.y, S[l + 2] - eye.z, S[l + 3] - eye.x, S[l + 4] - eye.y, S[l + 5] - eye.z, S[l + 6] * grow * (.4 + .6 * face)); if (front > level.layers * (hid[i] ? .85 : 1)) { want = false; hid[i] = 1; } else { hid[i] = 0; lay(d < r3 ? .95 : .6); }
      }
      const fresh = at_once || run[i] !== now - 1; run[i] = now; let q = fresh ? +want : want ? Math.min(1, keep[i] + step) : Math.max(0, keep[i] - step); keep[i] = q; if (q !== +want) busy = true; if (q <= 0) { fine[i] = 0; continue; }
      if (d < R2 && want) closer[near++] = d;
      const twigs = d < r3 * .9 || (d < r3 && fine[i] > .5) ? 1 : 0; let f = fresh ? twigs : twigs ? Math.min(1, fine[i] + step) : Math.max(0, fine[i] - step); fine[i] = f; if (f !== twigs) busy = true;
      if (f > 0 && close < NEARBY) { c[close * 2] = i; c[close++ * 2 + 1] = Math.round(q * f * 255); } else f = 0; if (f < 1 && out < level.all) { a[out * 2] = i; a[out++ * 2 + 1] = Math.round(q * (1 - f) * 255); }
    }
    // more sprays near by than allowed: a smaller circle, from the next time on
    let r = R2; if (near > level.sprays) { let lo = 0, hi = R2; for (let k = 0; k < 9; k++) { const h = (lo + hi) / 2; let m = 0; for (let i = 0; i < near; i++) if (closer[i] < h) m++; if (m > level.sprays) hi = h; else lo = h; } r = lo; }
    if (Math.abs(r - reach3) > .4) { reach3 = at_once ? r : reach3 + (r - reach3) * .35; busy = true; if (at_once) stale = true; } used.busy = busy; send(twigList, close); sprayTwigs.visible = close > 0; send(sprayList, out);
  }
  const clampShape = x => Math.min(3, Math.max(.34, x)), smooth = x => { x = clamp01(x); return x * x * (3 - 2 * x); }, uOpenFor = y => lerp(.95, .5, smooth((y - 8) / 8));   // how many of the boughs that are not close stay, seen from inside: nearly all from the floor, half of them from the branches
  setQuality(quality);
  // the next branch up: a small warm light on it, for whoever climbs (from the presents on). Two spots at most in a row: it fades out here and comes up there
  const lamp = (() => { const c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32); for (const [at, a, green, blue] of [[0, 1, 205, 105], [.1, .95, 175, 65], [.2, .5, 125, 25], [.5, .17, 95, 10], [1, 0, 90, 5]]) r.addColorStop(at, `rgba(255,${green},${blue},${a})`); g.fillStyle = r; g.fillRect(0, 0, 64, 64); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
    const m = noRay(new THREE.Sprite(new THREE.SpriteMaterial({ map: t, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, opacity: 0 }))); m.name = 'NextBranch'; m.scale.setScalar(3.2); m.visible = false; m.renderOrder = 3; group.add(m); return m; })(), steps = lists.branches; let lampOn = -1, lampWait = 0;
  function showNext(dt, t) {
    const m = lamp.material; if ((lampWait -= dt) < 0) {
      lampWait = .15; let best = 1e9; lampWanted = -1; if (focus && focus.y <= 6 && Math.hypot(focus.x, focus.z) < 30) lampWanted = steps.length; /* on the floor: the trunk itself, here he begins */ else if (focus && focus.y > 6 && Math.hypot(focus.x, focus.z) < 22) for (let i = 0; i < steps.length; i++) {
        const b = steps[i], up = b[1] + .5 - focus.y; if (up < 1.2 || up > 5.2) continue; const len = b[6], q = Math.min(.62 * len, Math.max(2.2, (focus.x - b[0]) * b[3] + (focus.z - b[2]) * b[5])), d = Math.hypot(b[0] + b[3] * q - focus.x, b[2] + b[5] * q - focus.z), cost = d + up * 2.2 - (i === lampOn ? 1 : 0); if (d < 13 && cost < best) { best = cost; lampWanted = i; lampQ = q; }
      }
    }
    if (lampOn !== lampWanted) { m.opacity -= dt * 5; if (m.opacity <= 0) { m.opacity = 0; lampOn = lampWanted; if (lampOn >= 0 && lampOn < steps.length) { const b = steps[lampOn]; lamp.position.set(b[0] + b[3] * lampQ, b[1] + b[4] * lampQ + 1.2, b[2] + b[5] * lampQ); } } }
    else if (lampOn >= 0) m.opacity += (.8 + .2 * Math.sin(t * 2.6) - m.opacity) * Math.min(1, dt * 4);
    if (lampOn === steps.length && focus) { const r = Math.hypot(focus.x, focus.z) || 1; lamp.position.set(focus.x / r * 2.7, 3.6, focus.z / r * 2.7); } // on the side he comes from
    lamp.visible = lampOn >= 0 && m.opacity > .01;
  }
  let lampWanted = -1, lampQ = 0;
  function setFocus(v) { focus = v && Number.isFinite(v.x) ? v : null; }
  function update(dt, t, cameraPos, who) {
    if (who !== undefined) setFocus(who);
    U.uTime.value = t; const eye = U.uEye.value.copy(cameraPos), away = Math.hypot(eye.x, eye.z), jump = first || eye.distanceToSquared(last) > 225; last.copy(eye);
    farWanted = farWanted && !first ? away > 35 : away > (first ? 39 : 44); U.uFar.value = jump ? +farWanted : THREE.MathUtils.clamp(U.uFar.value + (farWanted ? dt : -dt) / .7, 0, 1);
    const some = U.uFar.value > 0, bare = away < level.trim; if (some !== wasFar || bare !== wasBare) moved = true; wasFar = some; wasBare = bare;
    if (focus) { U.uFocus.value.set(focus.x, focus.y + .9, focus.z, 2.1); U.uFeet.value = focus.y; } else U.uFocus.value.w = 0;
    choose(eye, dt, some, away, jump); showNext(dt, t); first = false; farBulbs.visible = some; climbed.visible = bare && pieces[2].any !== false; pieces[1].reach2 = bare ? Math.min(60, level.reach) : 0;
    if (!lit) { const w = .5 + .5 * Math.cos(t * Math.PI * 2 / 7); U.uLit.value.set(.42 + .58 * w, 1 - .58 * w); } else U.uLit.value.set(lit.x, lit.y);   // the garland's own rhythm, unless somebody sets it
    const inView = known && view.eye.distanceToSquared(eye) < 9, turned = inView !== cone.on || (inView && view.z.x * cone.dx + view.z.y * cone.dy + view.z.z * cone.dz < .994), near_ = moved || eye.distanceToSquared(seen) > 1;
    if (near_ || turned) {
      const wide = Math.atan(Math.hypot(view.tx, view.ty)) + .21; cone.on = inView; cone.x = eye.x; cone.y = eye.y; cone.z = eye.z; cone.dx = view.z.x; cone.dy = view.z.y; cone.dz = view.z.z; cone.cos = Math.cos(wide); cone.sin = Math.sin(wide); cone.bx = eye.x / Math.max(away, .01); cone.bz = eye.z / Math.max(away, .01); cone.back = known && away > 62;
      moved = false; seen.copy(eye); if (near_) fillNear(eye); for (const p of pieces) p.sort(eye); const reach = away < 50 ? level.reach : 1e9; for (const m of many) m.sort(eye, level.fine, some, reach); tufts.sort(eye, level.fine, true, reach); if (away > level.trim) for (const m of tufts.meshes) m.visible = false; cones.sort(eye, level.fine, true, reach); star.visible = !cone.hides(0, 155, 0, 20, 1e9);
      foilMesh.visible = level.foil > 0 && away < level.foil + 14; if (away < 60) showFaces(eye.y - 24, eye.y + 24); else faces.visible = false;
    }
    // the star
    to.copy(eye).sub(star.position); const d = to.length(), times = Math.min(3.8, Math.max(1, d / 32)), farther = clamp01((times - 1) / .5), flat = Math.hypot(to.x, to.z); turn.identity();
    if (farther > 0 && flat > 1) { turn.setFromAxisAngle(Y, Math.atan2(to.x, to.z)); tilt.setFromAxisAngle(X, Math.max(0, Math.min(Math.atan2(-to.y, flat), 1.08))); turn.multiply(tilt); }
    star.quaternion.identity().slerp(turn, farther); star.scale.setScalar(times); star.position.set(0, 151.65, 0).add(to.set(0, 1.35 * times, 0).applyQuaternion(star.quaternion)); starLit.value = Math.max(group.userData.starLevel, .5 * farther);
  }
  Object.assign(group.userData, { starLevel: .3, setFocus, setShake: x => { U.uShake.value = x; },
    /** brightness of the two strings (0..1), for the light on the needles and the boughs' bulbs; null = the tree's own slow rhythm */
    setLit: (a, b) => { if (a == null) lit = null; else (lit ??= new THREE.Vector2()).set(a, b); }, uniforms: U, twigs: { near: cards.reduce((n, s) => n + s.n, 0), sprays: crown.n } });
  update(0, 0, new THREE.Vector3(100, 60, 100)); group.userData.grow = Math.round(performance.now() - began);   // ms
  return { group, update, setQuality };
}
