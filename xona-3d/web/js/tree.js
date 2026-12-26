// The New Year fir. Like the game itself, it grows when the page opens: the lists in tree.glb say where every branch and twig stands, the shapes come from numbers.
//  - the crown: whorls of boughs (tools/tree.py) fork here into side branches and sprays (the class Crown). From afar a spray is one bent card cut close to its needles; within some 15 units the same spray is
//    built from its single twigs, at the very places where they stand in the picture, so the change can't be seen; right in front of the camera twigs have real needles, every one a shape of its own;
//  - the branches he climbs keep their own needles; the air above them stays free: a spray that would hang there is only shown while the camera is far from the trunk;
//  - which sprays are drawn is worked out here whenever the view changes (choose): only what is in view, the nearest first; what lies behind enough green already is left out; whatever would hide the avatar and a little
//    room behind him are cleared. Every spray comes and goes as a whole, within a quarter of a second, so in a quiet picture nothing is half dissolved;
//  - the wood of the boughs grows and shrinks with its sprays (trim): it always begins at the trunk and always ends in a thin tip under its last spray; no wood without needles, no needles without wood;
//  - a branch he climbs, or a young shoot at the top, is one thing (a "limb", weigh): when it stands before the lens or before him it turns into a pale glass-like ghost of itself, as a whole, never the one under his feet;
//  - small things (twigs, balls, cones, needles round his feet) draw back into what they grow from. Nothing is cut and nothing breaks into dots. Call group.userData.setFocus(feet) once with a live vector, or every frame;
//  - all bending, swaying and shrinking happens in the vertex shader.
import * as THREE from 'three';
import * as Trim from './trim.js'; import { bigToys } from './toys.js';
import { Limbs, BEND } from './limbs.js';

const file = p => new URL('../' + p, import.meta.url).href;
const lerp = (a, b, t) => a + (b - a) * t, clamp01 = x => Math.min(1, Math.max(0, x));
const LEVELS = {        // near: how far from the camera needles are real shapes; most: how many such twigs at once; cards / crown: share of the cards and sprays; grow: how much bigger the sprays are instead; twigs / sprays: how far away and how many sprays are built from twigs; layers: what lies behind so many layers of green is left out; all: never more sprays than this; every: the choice is made anew in every, every second ... picture; fine: distance for the finer ornaments; trim: what the crown hides is left out from this far away
  low: { near: 0, most: 0, cards: .72, crown: .7, grow: 1.15, twigs: 13, sprays: 150, layers: 2.1, every: 2, fine: 9, foil: 0, trim: 46, flat: true, wood: 36, all: 4800, reach: 42 },
  mid: { near: 10, most: 190, cards: .92, crown: .88, grow: 1.06, twigs: 14, sprays: 170, layers: 2.6, every: 2, fine: 15, foil: 30, trim: 60, wood: 1e9, all: 5600, reach: 56 },
  high: { near: 13, most: 300, cards: 1, crown: 1, grow: 1, twigs: 18, sprays: 280, layers: 3.1, every: 1, fine: 21, foil: 48, trim: 1e9, wood: 1e9, all: 6600, reach: 100 } };
const DEEP = 9, FADE = .24, SHADE = .45;   // so far behind him the green is cleared too; seconds a spray takes to come or go

/** everything the shaders share */
function uniforms() {
  return { uTime: { value: 0 }, uShake: { value: 0 }, uEye: { value: new THREE.Vector3(0, 1e4, 0) }, uFocus: { value: new THREE.Vector4(0, 0, 0, 0) }, uFeet: { value: 0 }, uFar: { value: 1 }, uNear: { value: 0 }, uLit: { value: new THREE.Vector2(1, 1) }, uGrow: { value: 1 }, uSprays: { value: null }, uStems: { value: null }, uGrown: { value: null }, uLimbs: { value: null }, uMoves: { value: 0 }, uStir: { value: new THREE.Vector4(0, 0, 0, 0) }, uGust: { value: new THREE.Vector4(0, 0, 0, 0) }, uGrip: { value: new THREE.Vector4(0, 0, 0, 0) }, uSide: { value: new THREE.Vector2(1, 0) },
    uToyAt: { value: [0, 1].map(() => new THREE.Vector4()) }, uToyKnot: { value: [0, 1].map(() => new THREE.Vector3()) }, uToyNow: { value: [0, 1].map(() => new THREE.Vector3()) }, uToyTurn: { value: [0, 1].map(() => new THREE.Vector4(0, 0, 0, 1)) } };   // two big toys at once: middle and radius, the knot at rest and now, its turn
}
const SEEN = `
uniform float uTime, uShake, uFeet, uFar, uNear; uniform vec3 uEye; uniform vec4 uFocus;
float view(vec3 p, vec4 what, float least) {   // 0 where p would hide the avatar, 1 where it does not
  vec3 to = what.xyz - uEye; float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to); if (along <= 0. || along >= far - .35) return 1.;
  float side = length(p - uEye - to * along), hole = what.w * clamp(least + along / far, 0., 1.); return smoothstep(hole * .95, hole * 1.1, side);
}
`, HEADS = `
uniform highp sampler2D uLimbs, uGrown; uniform float uMoves; uniform vec4 uStir, uGust, uGrip; uniform vec2 uSide;   // uMoves: 0 while every branch is at rest, 1: some are bent, 2: and they move. uStir: where he is, how much the green trembles; uGust: how far it goes with him
vec3 bent_(vec3 p, float k1) {   // limbs.js: by how much a limb has moved at p. Straight, like the hard shape: twice as far out, twice as much
  if (uMoves < .5 || k1 < .5) return vec3(0.); int i = int(k1 - .5); vec3 m = texelFetch(uLimbs, ivec2(i, 2), 0).xyz; if (m.y == 0. && m.x == 0.) return m; return m * distance(p.xz, texelFetch(uLimbs, ivec2(i, 1), 0).xz); }
vec3 swing_(vec2 hang) {   // the same for what grows on or hangs from a bough (its number + 1, how far out): bent, the tip most; a side branch goes with its bough (+ 2)
  if (uMoves < .5 || hang.x < .5) return vec3(0.); int i = int(hang.x - .5); vec4 g = texelFetch(uGrown, ivec2(i & 63, i >> 6), 0); return g.yzw * (g.x > 1.5 ? 1. : hang.y * hang.y); }
vec3 gust_(vec3 p) {   // the green close round him goes with him a little and swings back: Limbs.green() is the same sum
  if (uGust.w < .5) return vec3(0.); return uGust.xyz * (1. - smoothstep(${BEND.wakeNear.toFixed(1)}, ${BEND.wakeFar.toFixed(1)}, distance(p, uStir.xyz))) * smoothstep(1.5, 8., length(p.xz)); }
vec3 aside_(vec3 p) {   // uGrip: where his hands hold a bough (w: how firmly), uSide: from there to him. He presses the needles back, so that hands and head are seen before the green, not in it
  if (uGrip.w < .01) return p; vec3 d = p - uGrip.xyz; float s = dot(d.xz, uSide); if (s < -.1 || s > 3.5) return p; float a = abs(dot(d.xz, vec2(-uSide.y, uSide.x)));
  float k = uGrip.w * (1. - smoothstep(.45, 1.3, a)) * (1. - smoothstep(.7, 1.3, d.y)) * smoothstep(-3.4, -2.4, d.y); p.xz -= uSide * (s + .1 + .12 * s) * k; return p; }
float far_of(float x) { return x > 1.5 ? x - 2. : x; }
float limb_(float k1) { return k1 < .5 ? 1. : texelFetch(uLimbs, ivec2(int(k1 - .5), 0), 0).x; }   // a limb (its number + 1; 0 = never goes): 1 solid .. 0 gone; smoothed in time, see weigh()
float needles_(float k1) { return k1 < .5 ? 1. : texelFetch(uLimbs, ivec2(int(k1 - .5), 0), 0).y; }   // the needles on it; 2: a young shoot, its needles go only with itself
vec3 shoot_(vec3 p, float k1) { if (k1 < .5) return p; vec4 r = texelFetch(uLimbs, ivec2(int(k1 - .5), 1), 0); return r.w > .5 ? r.xyz + (p - r.xyz) * limb_(k1) : p + bent_(p, k1); }   // a young shoot draws back to its root, a branch he climbs bends
float grown_(vec2 hang) { if (hang.x < -.5) return hang.y; if (hang.x < .5) return 1.; int i = int(hang.x - .5); return smoothstep(hang.y - .02, hang.y + .03, far_of(texelFetch(uGrown, ivec2(i & 63, i >> 6), 0).x)); }   // what hangs from a bough (its number + 1, how far out) goes when the bough does not reach so far
/** one value for a whole object: 0 when it is right before the lens or before him */
float keepThing(vec3 p, float r) {
  float k = smoothstep(r * .7 + .5, r * .7 + 1., distance(p, uEye)); if (uFocus.w <= 0.) return k; vec3 to = uFocus.xyz - uEye; float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to); if (along <= 0. || along >= far - .5) return k;
  float hole = r + .1 + .85 * along / far; return min(k, smoothstep(hole, hole + .4, length(p - uEye - to * along)));
}
float clear_(vec3 p) {   // needles round him and before him: wider than for wood, and soft, because they only draw back
  if (uFocus.w <= 0.) return 1.; vec3 to = uFocus.xyz - uEye; float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to); if (along <= 0. || along >= far + .3) return 1.;
  float hole = uFocus.w * clamp(.35 + along / far, 0., 1.); return smoothstep(hole * .8, hole * 1.2, length(p - uEye - to * along));
}
/** one value for a whole twig, seen at its root, middle and tip */
float keepTwig(vec3 a, vec3 m, vec3 b) { vec3 ab = b - a; float k = smoothstep(1.3, 2.1, distance(uEye, a + ab * clamp(dot(uEye - a, ab) / dot(ab, ab), 0., 1.))); return min(k, min(clear_(a), min(clear_(m), clear_(b)))); }
`, HEAD = SEEN + HEADS + `varying float vKeep; varying vec3 vAt;
vec3 sway(vec3 p, float loose) {
  float t = uTime; vec3 slow = vec3(sin(t * .9 + p.y * .21 + p.x * .13), sin(t * 1.3 + p.x * .19 - p.z * .17), cos(t * .8 + p.y * .18 - p.z * .12)) * .035;
  if (uShake > 0.) slow += vec3(sin(t * 23. + p.y * .5), sin(t * 29. + p.x * .4 + p.y * .3), cos(t * 21. + p.y * .4 + p.x * .3)) * vec3(.12, .22, .12) * uShake;
  if (uStir.w > .01) { float n = uStir.w * (1. - smoothstep(2.5, 9., distance(p, uStir.xyz))); if (n > 0.) slow += vec3(sin(t * 21. + p.y * 2.1 + p.x), sin(t * 26. + p.x * 1.7 + p.z * 1.3), cos(t * 18. + p.z * 2.3)) * .085 * n; }
  return p + slow * loose;
}
vec3 quiver_(vec3 p, float k1) {   // the needles of a branch tremble when he lands on it or leaves it
  if (uMoves < 1.5 || k1 < .5) return vec3(0.); float w = texelFetch(uLimbs, ivec2(int(k1 - .5), 2), 0).w; return w == 0. ? vec3(0.) : w * vec3(sin(uTime * 37. + p.y * 5. + p.x * 3.), sin(uTime * 43. + p.x * 4. + p.z * 3.), cos(uTime * 34. + p.z * 5.));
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
    s.fragmentShader = swap(s.fragmentShader, [['common', '@\nvarying float vKeep; varying vec3 vAt;\n' + (exact ? SEEN : '') + fragmentHead], ['clipping_planes_fragment', '@\n' + (exact === '1.' ? '' : GRAIN).replace('KEEP_', exact || 'vKeep').replace('GRAIN_', flip ? '(1. - grain)' : 'grain')], ...fragment]);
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
    const end = clamp01((i - thick) / 3), last = i === rings, z = i <= thick ? whole * i / thick : whole + tip * end + (last ? .1 : 0), t = z / len, flare = Math.exp(-z * 1.1) * .35, full = lerp(RAD + .02, .3, t * t) + flare, r = last ? .05 : lerp(full, Trim.STUB, Math.pow(end, .75)), mid = last ? RAD - Trim.STUB : RAD - r;   // he can walk to its end, so there is wood under his boots: a blunt end, its top as high as everywhere
    for (let s = 0; s <= around; s++) {
      const a = s * 2 * Math.PI / around, c = Math.cos(a), h = Math.sin(a), rough = bump(c * 1.4 + b.seed, z * .9 + h * 1.4, b.seed) * .06 * (1 - .75 * Math.max(0, h)) * (1 - end) * (s % around ? 1 : 1), q = r + rough;
      const at = put(c * q, h * q + mid * clamp01(1 - flare), z), root = Math.max(0, 1 - Math.max(0, Math.hypot(at[0], at[2]) - 1.7) / .9) * .75, away = root / Math.hypot(b.x, b.z);   // the light of the trunk goes over into the branch
      wood.add(...at, (side.x * c + up.x * h) * (1 - root) + b.x * away, (side.y * c + up.y * h) * (1 - root), (side.z * c + up.z * h) * (1 - root) + b.z * away, s * 2 / around, z / Math.PI * 2, [1, 1, 1, 0]);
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
  Trim.growPads(cotton, put, { len, end: len - b.prickly - .2, rad: RAD, R });
}

// ------------------------------------------------------------------------------------------------ the crown
// A spray: 5 x 4 numbers in a texture. root xyz, length | direction xyz, droop | cell, roll, shade, width | light of string A, chance | light of string B, only from afar (1)
const ROW = 256;
class Crown {
  constructor(cells, outline, air) { this.data = []; this.odds = []; this.odd = 0; this.n = 0; this.span = cells.span; this.kinds = cells.spray.length; this.outline = outline; this.air = air; this.stems = []; this.on = []; this.foil = []; }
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
  /** the wood of a bough or of a side branch: a curve of the third degree, thick at the trunk, thin at the end. Returns its number; what grows on it says so (number, how far out: 0..1) */
  stem(at, end, thick, thin, len, far, parent = -1, from = 0) { const [a, b, c, d] = [0, 1 / 3, 2 / 3, 1].map(t => at(t).toArray()), q = f => a.map((_, k) => f(a[k], b[k], c[k], d[k]) / 2); return this.stems.push({ curve: [a, q((a, b, c, d) => -11 * a + 18 * b - 9 * c + 2 * d), q((a, b, c, d) => 18 * a - 45 * b + 36 * c - 9 * d), q((a, b, c, d) => -9 * a + 27 * b - 27 * c + 9 * d)], end, thick, thin, len, far: far ? 1 : 0, parent, from, odd: this.odd }) - 1; }
  spray(p, d, len, droop, R, far, wide = 1, stem = -1, from = 0) {   // far: 0 always there, 1 only while the camera is far from the trunk, 2 only while it is near; stem, from: the wood it grows on and how far out
    this.lift(p, d, len, droop); const w = Math.min(1.2, Math.pow(len / this.span, .8) * 1.08) * wide, sx = d.z, sz = -d.x, half = 1.5 * w; let hit = far === 1 ? 1 : 0;
    for (let k = 1; k <= 4 && !hit; k++) { const t = k / 4, x = p.x + d.x * len * t, y = p.y + d.y * len * t - droop * len * t * t, z = p.z + d.z * len * t; hit = this.taken(x, y, z, .95, -.45, 2.6) || (k === 2 && (this.taken(x + sx * half, y, z + sz * half, .8, -.4, 2.5) || this.taken(x - sx * half, y, z - sz * half, .8, -.4, 2.5))) ? 1 : 0; }
    const mx = p.x + d.x * len * .6, mz = p.z + d.z * len * .6, my = p.y + d.y * len * .6, deep = clamp01(Math.hypot(mx, mz) / this.radius(my)), chance = R(0, 1); if (far === 2) { if (hit) return; hit = 2; } else if (deep < .22 && my < 104) return;   // nobody sees those
    this.data.push(p.x, p.y, p.z, len, d.x, d.y, d.z, droop, Math.floor(R(0, this.kinds - .001)) + (R(0, 1) < .5 ? 0 : this.kinds), R(-.42, .42), lerp(.3, 1.08, Math.pow(clamp01((deep - .12) / .82), 1.25)), w, 0, 0, 0, chance, 0, 0, 0, hit); this.odds.push(this.odd); this.on.push(stem, from); this.n++;
  }
  /** a side branch: a spray, or, when it is long, a thin branch with sprays of its own */
  shoot(p, d, len, droop, R, far, parent, from) {
    if (!far && Math.hypot(p.x + d.x * len * .5, p.z + d.z * len * .5) > this.radius(p.y) * .45 && R(0, 1) < .46) far = 1;   // inside the tree the outer green is thinner, so that the room can be seen
    if (len <= 9.2) return this.spray(p, d, len, droop, R, far, 1, parent, from); this.lift(p, d, len, droop);
    const at = t => new THREE.Vector3(p.x + d.x * len * t, p.y + d.y * len * t - droop * len * t * t, p.z + d.z * len * t), side = (t, deg, hang) => { const a = deg * Math.PI / 180, c = Math.cos(a), h = Math.sin(a); return new THREE.Vector3(d.x * c + d.z * h, d.y - 2 * droop * t - hang, -d.x * h + d.z * c).normalize(); };
    const me = this.stem(at, .8, .035 + len * .0042, .018, len, far, parent, from); let hand = R(0, 1) < .5 ? -1 : 1;
    for (let u = R(1.6, 2.6); u < len - 5; u += R(2.7, 3.7), hand = -hand) { const t = u / len; this.spray(at(t), side(t, hand * R(40, 56), R(.02, .2)), lerp(.52, .3, t) * len * R(.85, 1.12), R(.1, .26), R, far, 1, me, t); }
    const t = 1 - Math.min(8.8, len * .62) / len; this.spray(at(t), side(t, R(-6, 6), 0), Math.min(8.8, len * .62), droop * .8, R, far, 1, me, t);
  }
  /** odd: 0..1, its number in the queue of those that make room for a view when the camera is inside the tree */
  bough([x, y, z, az, L, rise, droop, lift, turn, seed, order, far], odd) {
    this.odd = odd;
    const r = mulberry(seed), R = (a, b) => a + r() * (b - a), at = t => { const a = az + turn * t * t, q = 1.45 + (L - 1.45) * t; return new THREE.Vector3(Math.cos(a) * q, y + L * (rise * t - droop * t * t + lift * t * t * t), Math.sin(a) * q); }, ahead = t => at(Math.min(1, t + .02)).sub(at(t - .02)).normalize();
    const me = this.stem(at, .96, .055 + L * .0038, .025, L, far);
    const out = (t, deg, hang) => { const f = ahead(t), a = deg * Math.PI / 180, c = Math.cos(a), h = Math.sin(a); return new THREE.Vector3(f.x * c + f.z * h, f.y * .7 - hang, -f.x * h + f.z * c).normalize(); };
    let hand = R(0, 1) < .5 ? -1 : 1; const up = clamp01(y / 140);
    for (let u = Math.max(2.4, L * .13) * R(.9, 1.2); u < L - 1.6; u += lerp(2.9, 1.5, u / L) * lerp(1, .84, up) * R(.82, 1.2), hand = -hand) {
      const t = u / L, size = Math.max(2.5, Math.min(16.5, L * lerp(.5, .13, Math.pow(t, .9)) * R(.84, 1.14))); this.shoot(at(t), out(t, hand * (lerp(66, 40, t) + R(-7, 7)), lerp(.1, .34, R(0, 1)) * lerp(1, .5, up)), size, R(.1, .26), R, far, me, t);
    }
    if (!far) for (let u = R(1.6, 2.6); u < L * .36; u += R(1.5, 2.3), hand = -hand) { const t = u / L; this.spray(at(t), out(t, hand * R(48, 70), R(-.1, .2)), R(2.3, 4.3) * lerp(1, .8, up), R(.05, .2), R, y > 84 && r() < .6 ? 0 : 2, 1, me, t); }   // small shoots deep inside: only a climber sees them, and in the thin top whoever looks from above
    for (let u = L * .3; u < L - 5; u += R(4.6, 6.4)) { const t = u / L, f = ahead(t); f.y += R(.0, .16); this.spray(at(t), f.normalize(), Math.min(7.6, L * .4) * R(.85, 1.1), R(.02, .12), R, far, .8, me, t); }   // on the back of the bough
    const end = Math.min(8.4, L * .5), t = 1 - end * .82 / L, f = ahead(t); f.y += .05; this.spray(at(t), f.normalize(), end, -.03, R, far, 1, me, t);
    if (!far && y < 128) for (let k = R(0, 1) < .55 ? 1 : 0; k-- > 0;) { const t = R(.35, .96); this.foil.push([at(t).toArray(), R(2, 4.6), R(0, 6.28), R(1, 4.5), me + 1, t]); }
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
vec2 pick_() { int p = int(aPick.y + .5); return vec2(p & 255, p >> 8) / 255.; }   // how much of the spray is there, and how much of that is drawn by this mesh: worked out in choose()
`;
/** one card: 4 stations along it, left edge, middle, right edge; cut close to the needles */
function sprayShader(cells) {
  const S = cells.spray, info = S.map(i => cells.info[i]), n = info.length;
  return {
    head: sheet(cells) + `\nconst vec3 SPOT[${n}] = vec3[](${info.map(c => `vec3(${c.u.toFixed(5)}, ${c.v.toFixed(5)}, ${c.hull[0].toFixed(3)})`).join(', ')}); const vec2 HULL[${n * 4}] = vec2[](${info.flatMap(c => c.hull[1].map((a, k) => `vec2(${a.toFixed(3)}, ${c.hull[2][k].toFixed(3)})`)).join(', ')});`,
    vertex: [['beginnormal_vertex', `spray_(); vec3 spot_ = SPOT[cell_]; vec2 wide_ = HULL[cell_ * 4 + int(position.z + .5)]; float x_ = position.x * spot_.z, y_ = position.y > 0. ? wide_.x : position.y < 0. ? -wide_.y : 0., t_ = (x_ - ${cells.x0}) / ${cells.span.toFixed(4)};
      vec3 p_ = sheet_(t_, y_ * hand_ * misc_.w); vCard = vec2(spot_.x + x_ / ${cells.wide.toFixed(3)} * .5, spot_.y + .125 + y_ / ${(cells.wide / 2).toFixed(3)} * .25); vec3 objectNormal = finish_(p_, t_, side_ * position.y * hand_ * .5 + up_ * .3);`],
    ['begin_vertex', `vec2 there_ = pick_(); vec3 transformed = sway(root_.xyz + (p_ - root_.xyz) * there_.x, .25 + .75 * clamp(t_, 0., 1.)) + (glowB_.w > 0. ? swing_(vec2(floor(glowB_.w), fract(glowB_.w))) + gust_(root_.xyz) : vec3(0.)); transformed = aside_(transformed); vKeep = there_.y;`],
    ['project_vertex', '@\nif (there_.x < .03 || there_.y < .02) gl_Position = vec4(2., 2., 2., 1.);']],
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
    ['begin_vertex', 'vec2 there_ = pick_(); vec3 transformed = sway(root_.xyz + (p_ - root_.xyz) * there_.x, .25 + .75 * clamp(t_, 0., 1.)) + (glowB_.w > 0. ? swing_(vec2(floor(glowB_.w), fract(glowB_.w))) + gust_(root_.xyz) : vec3(0.)); transformed = aside_(transformed); vKeep = there_.y;'],
    ['project_vertex', '@\nif (there_.x < .03 || there_.y < .02 || big_ == 0.) gl_Position = vec4(2., 2., 2., 1.);']],
  };
}
function sprayGeometry(stations) {   // flat: without the fold along the middle, half the triangles
  const g = new THREE.InstancedBufferGeometry(), p = [], i = [], flat = []; for (let a = 0; a < stations.length * 3 - 3; a += 3) flat.push(a, a + 3, a + 2, a + 2, a + 3, a + 5); stations.forEach((x, k) => { p.push(x, -1, k, x, 0, k, x, 1, k); if (k) for (const s of [0, 1]) { const a = (k - 1) * 3 + s; i.push(a, a + 3, a + 1, a + 1, a + 3, a + 4); } });
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setIndex(i); g.userData = { folded: g.index, flat: new THREE.Uint16BufferAttribute(flat, 1) }; return g;
}
/** the wood of one bough: rings from the trunk to its tip; position = which ring 0..1, angle as cos and sin */
function stemGeometry(sides, rings) {
  const g = new THREE.InstancedBufferGeometry(), p = [], uv = [], c = [], i = []; rings.forEach((u, k) => { for (let s = 0; s <= sides; s++) { const a = s * 2 * Math.PI / sides; p.push(u, Math.cos(a), Math.sin(a)); uv.push(s / sides * .5, 0); c.push(.4, .32, .28, 1); if (k && s < sides) { const q = (k - 1) * (sides + 1) + s, b = q + sides + 1; i.push(q, q + 1, b, q + 1, b + 1, b); } } });
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 4)); g.setIndex(i); return g;
}
// uStems: 4 x 4 numbers for every stem: the curve's four parts, and thickness at the trunk, at the end, where that end is, its length. uGrown: how far out it reaches just now (trim)
const STEM = { head: `
uniform highp sampler2D uStems; attribute float aStem;`, vertex: [['beginnormal_vertex', `int s_ = int(aStem + .5); ivec2 q_ = ivec2((s_ & 63) * 4, s_ >> 6); vec4 a_ = texelFetch(uStems, q_, 0), b_ = texelFetch(uStems, q_ + ivec2(1, 0), 0), c_ = texelFetch(uStems, q_ + ivec2(2, 0), 0), d_ = texelFetch(uStems, q_ + ivec2(3, 0), 0);
  vec4 g_ = texelFetch(uGrown, ivec2(s_ & 63, s_ >> 6), 0); float far_ = far_of(g_.x), t_ = far_ * position.x; vec3 p_ = a_.xyz + t_ * (b_.xyz + t_ * (c_.xyz + t_ * d_.xyz)), along_ = normalize(b_.xyz + t_ * (2. * c_.xyz + t_ * 3. * d_.xyz)), side_ = normalize(cross(vec3(0., 1., .001), along_)), up_ = cross(along_, side_);
  float full_ = mix(a_.w, b_.w, pow(clamp(t_ / c_.w, 0., 1.), .8)), thick_ = full_ * (1. - pow(position.x, mix(2.5, 9., clamp(far_ / c_.w, 0., 1.)))) * min(1., far_ * d_.w / 4.);   // cut short, it gets thinner all the way: a short branch, not a sawn off one
  vec3 out_ = side_ * position.y + up_ * position.z; float root_ = length(a_.xz) < 1.6 ? 1. - smoothstep(.3, 2.2, t_ * d_.w) : 0.; thick_ *= 1. + .75 * root_ * root_; vec3 objectNormal = normalize(mix(out_, vec3(a_.x, 0., a_.z) / length(a_.xz), root_ * .8));   // where it leaves the trunk it is wider and takes the trunk's light and colour: grown, not stuck on`],
  ['begin_vertex', `vec3 transformed = p_ + out_ * thick_; vAt = transformed; if (uMoves > .5) transformed += g_.yzw * (g_.x > 1.5 ? 1. : t_ * t_); transformed += gust_(p_); vKeep = 1.; vColor.rgb = mix(vColor.rgb * mix(1.7, 1., smoothstep(5., 24., distance(p_, uEye))), vec3(.92), root_);
#ifdef USE_MAP
  vMapUv = vec2(uv.x * mix(1., 2., step(.2, full_)), t_ * d_.w / 3.2);
#endif`]] };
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
/** real needles round a twig of length 1. A needle is a little roof: a ridge along its middle, two faces, below two pale lines, its foot brown and on the bark. position = seen from its foot (along, across, up), aEdge = from the ridge to the edge, aAt = place on the twig 0..1, its number 0..1 (short twigs leave the last ones out; -1 the twig itself), the angle it grows at; colour alpha = 0 at the foot, 1 at the tip */
function needleGeometry(count, { length, width, free = 0, stem = false, seed = 1 }) {
  const R = (r => (a, b) => a + r() * (b - a))(mulberry(seed)), g = new THREE.InstancedBufferGeometry(), p = [], n = [], c = [], at = [], edge = [], idx = [], v = (P, N, C, f, E, ...where) => { p.push(...P); n.push(...N); c.push(...C, f); edge.push(...E); at.push(...where); return p.length / 3 - 1; }, NONE = [0, 0, 0];
  if (stem) { const sides = 5, W = [.13, .08, .045]; for (let k = 0; k <= 1; k++) for (let s = 0; s <= sides; s++) { const a = s * 2 * Math.PI / sides, r = k ? .012 : .07; v([0, Math.sin(a) * r, Math.cos(a) * r], [0, Math.sin(a), Math.cos(a)], W, k, NONE, k, -1, a); } for (let s = 0; s < sides; s++) idx.push(s, s + sides + 1, s + 1, s + 1, s + sides + 1, s + sides + 2); }
  for (let k = 0; k < count; k++) {
    let ang; do ang = R(-Math.PI, Math.PI); while (free && Math.abs(ang) < R(1.05, 1.35));   // on top lies the snow and there he walks: tips that stick out of it look like needles lying about
   
    const t = (k * .618034 + R(0, .3)) % 1, s = Math.sin(ang), u = Math.cos(ang), lean = R(38, 62) * Math.PI / 180, size = length * R(.75, 1.1), dx = Math.cos(lean), dl = Math.sin(lean), d = [dx, s * dl, u * dl], w = width * R(.85, 1.15) / 2;
    // across = direction x outward
    let ax = d[1] * u - d[2] * s, ay = -dx * u, az = dx * s; const al = Math.hypot(ax, ay, az); ax /= al; ay /= al; az /= al;
    const mix = R(0, 1) * R(.3, 1), col = R(0, 1) < .025 ? DRY : DARK.map((q, i) => lerp(q, FRESH[i], mix)), N = [.12, s * .8, u * .8 + .3], tip = col.map((q, i) => lerp(q, TIP[i], .35)), P = (f, up) => [d[0] * size * f, d[1] * size * f + s * up * size, d[2] * size * f + u * up * size], side = (q, f) => v(P(f, .035), [N[0] + q * ax * .75, N[1] + q * ay * .75, N[2] + q * az * .75], col, f, [q * ax * w - 0, q * ay * w - s * w * .55, q * az * w - u * w * .55], t, k / count, ang);
    const a = v(P(0, 0), N, col, 0, NONE, t, k / count, ang), b = side(-1, .22), e = side(1, .22), z = v(P(1, -.02), N, tip, 1, NONE, t, k / count, ang); idx.push(a, e, z, a, z, b);
  }
  for (const [name, list, size] of [['position', p, 3], ['normal', n, 3], ['color', c, 4], ['aEdge', edge, 3], ['aAt', at, 3]]) g.setAttribute(name, new THREE.Float32BufferAttribute(list, size)); g.setIndex(idx); return g;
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
int cell_of() { return int(aMisc.x + .5) & 63; } float limb_of() { return float(int(aMisc.x + .5) >> 6); }   // the number carries both: which picture, and which limb it grows on (0: none)
float hash_() { return fract(sin(dot(aRoot.xyz, vec3(12.99, 78.23, 37.72))) * 43758.5); }`;
const TINT = 'const vec3 TINT = vec3(.52, .55, .41);';
const DULL = ['lights_physical_fragment', '@\nmaterial.specularF90 = .25;'];   // no white sheen where the lamp shines from behind
const LIT = [['emissivemap_fragment', '@\ntotalEmissiveRadiance += diffuseColor.rgb * vGlow;'], ['lights_physical_fragment', '@\nmaterial.specularColor *= .25; material.specularF90 = .05;'], ['normal_fragment_begin', 'float faceDirection = 1.; vec3 normal = normalize(vNormal); vec3 nonPerturbedNormal = normal;']];

function cardShader(cells, far) {
  const list = [...cells.info.map(c => `vec4(${c.u.toFixed(5)}, ${c.v.toFixed(5)}, ${c.x0.toFixed(4)}, ${c.x1.toFixed(4)})`)], wide = cells.info.map(c => c.wide.toFixed(3));
  return {
    head: LINE + `\nconst vec4 CELL[${list.length}] = vec4[](${list.join(', ')}); const float WIDE[${list.length}] = float[](${wide.join(', ')}); varying vec2 vCard;`,
    vertex: [['beginnormal_vertex', `int cell_ = cell_of(); vec4 c_ = CELL[cell_]; float t_ = (position.x * WIDE[cell_] - c_.z) / (c_.w - c_.z); vec3 p_ = line_(t_), q_ = p_;
      float spread_ = aMisc.y > 5. ? .56 : .82, roll_ = (aMisc.y > 5. ? aMisc.y - 10. : aMisc.y) + spread_ * position.z; vec3 flat_ = side_ * cos(roll_) + up_ * sin(roll_); p_ += flat_ * position.y * WIDE[cell_] * .25 * aMisc.w;
      vec2 out_ = p_.xz / max(length(p_.xz), .01);
      vec3 objectNormal = normalize(flat_ * position.y * .75 + vec3(out_.x * .35, .55, out_.y * .35));`],
    ['begin_vertex', `float limbN = limb_of(), left_ = needles_(limbN), off_ = uNear > 0. ? smoothstep(uNear * .78, uNear * .9, mid_()) : 1.; p_ = q_ + (p_ - q_) * off_;   // near by the real needles are there already: the card folds up on its twig
      if (left_ > 1.5) left_ = 1.; else if (aMisc.y > 5.) { vec3 m_ = line_(.5); left_ *= min(clear_(m_), smoothstep(1.3, 2.1, distance(m_, uEye))); p_ = q_ + (p_ - q_) * left_; } else { left_ *= keepTwig(aRoot.xyz, line_(.5), line_(1.)); p_ = aRoot.xyz + (p_ - aRoot.xyz) * left_; }
      vec3 transformed = sway(shoot_(p_, limbN) + quiver_(p_, limbN) * clamp(t_, 0., 1.), .15 + .75 * clamp(t_, 0., 1.)); vCard = vec2(c_.x + position.x * .5, c_.y + (position.y * .5 + .5) * .25);
      vGlow = aGlowA.rgb * uLit.x * 2.5 + aGlowB.rgb * uLit.y * 2.5; float reach_ = clamp(length(p_.xz) / max(aMisc.z, 1.), 0., 1.);
      vShade = (aMisc.z > 0. ? mix(${far ? '.34' : '.62'}, 1.05, pow(reach_, 1.3)) : .95) * (.8 + .4 * hash_());
      vKeep = 1.;`],
    ['project_vertex', '@\nif (off_ < .04 || left_ < .04 || limb_(limbN) < .04) gl_Position = vec4(2., 2., 2., 1.);']],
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
    head: LINE + '\nattribute vec3 aAt, aEdge; varying float vEdge, vSide;',   // a needle stays on the bark and gets shorter where it would hide him or touch the lens; near by it is narrower, or it would look like grass
    vertex: [['beginnormal_vertex', `bool wood_ = aAt.y < 0.; float limbN = limb_of(), wide_ = mix(.55, 1.1, smoothstep(1.5, 8., mid_())), grow_ = 1. - smoothstep(uNear * .87, uNear, mid_()), left_, m_ = ${segment ? 'aMisc.y' : '1.'}; vec3 root_ = line_(aAt.x), ` + (segment
      ? `a_ = side_ * m_, b_ = up_, o_ = a_ * sin(aAt.z) + b_ * cos(aAt.z), q_ = position + aEdge * wide_; root_ += o_ * aMisc.w * .94; left_ = needles_(limbN) * min(clear_(root_), smoothstep(1.2, 2., distance(root_, uEye))); vec3 p_ = root_ + (along_ * q_.x + a_ * q_.y + b_ * q_.z) * left_ * grow_;`
      : `a_, b_, o_; float size_ = wood_ ? 1. : aMisc.w * mix(1.12, .9, aAt.x), r_ = aMisc.y * 9.; vec2 s_ = vec2(cos(r_), sin(r_)); a_ = side_ * s_.x + up_ * s_.y; b_ = up_ * s_.x - side_ * s_.y; o_ = a_ * sin(aAt.z) + b_ * cos(aAt.z); if (!wood_) root_ += o_ * mix(.06, .01, aAt.x);
         vec3 al_ = along_, q_ = (position + aEdge * wide_) * size_ * (wood_ ? 1. : grow_), p_ = root_ + al_ * q_.x + a_ * q_.y + b_ * q_.z; left_ = needles_(limbN); if (left_ > 1.5) left_ = 1.; else left_ *= keepTwig(aRoot.xyz, line_(.5), line_(1.)); if (aAt.y > aRoot.w * .42) left_ = 0.; p_ = aRoot.xyz + (p_ - aRoot.xyz) * left_;`) + `
      vec3 objectNormal = normalize(along_ * normal.x + a_ * normal.y + b_ * normal.z + vec3(0., ${segment ? '0.' : '.25'}, 0.)); vEdge = wood_ ? 2. : dot(aEdge, aEdge) > 0. ? 1. : 0.; vSide = m_;`],
    ['begin_vertex', `vec3 transformed = sway(shoot_(p_, limbN) + quiver_(p_, limbN) * aAt.x, .1 + .8 * aAt.x); vGlow = aGlowA.rgb * uLit.x * 2.5 + aGlowB.rgb * uLit.y * 2.5; vShade = .85 + .4 * hash_(); vKeep = 1.;`],
    ['project_vertex', '@\nif (grow_ < .04 || left_ < .04 || limb_(limbN) < .04) gl_Position = vec4(2., 2., 2., 1.);']],
    fragmentHead: 'varying vec3 vGlow; varying float vShade, vEdge, vSide;', fragment: [['color_fragment', `@
      if (vEdge < 1.5) { if (gl_FrontFacing == vSide > 0.) diffuseColor.rgb *= 1.25 - .45 * vEdge; else diffuseColor.rgb = mix(diffuseColor.rgb * .8, vec3(.2, .3, .2), .6 * smoothstep(.12, .3, vEdge) * smoothstep(.95, .7, vEdge)); diffuseColor.rgb = mix(vec3(.16, .085, .035), diffuseColor.rgb, smoothstep(.03, .17, vColor.a)); }
      diffuseColor.rgb *= vShade * vec3(.92, .82, .75); diffuseColor.a = 1.;`], ...LIT],
  };
}

/** What the camera can see, a little widened so that a list lasts for a few pictures: the cone round its view, the four sides of the picture (a phone held across sees little above and below), and from the room only the front half of the tree. */
const cone = { on: false, x: 0, y: 0, z: 0, dx: 0, dy: 0, dz: 0, cos: 1, sin: 0, bx: 0, bz: 0, back: false, right: new THREE.Vector3(), up: new THREE.Vector3(), tx: 1, ty: 1, wx: 1, wy: 1,
  hides(x, y, z, r, behind) {
    if (this.back && x * this.bx + z * this.bz < -behind) return true; if (!this.on) return false;
    const a = x - this.x, b = y - this.y, c = z - this.z, along = a * this.dx + b * this.dy + c * this.dz, off = a * a + b * b + c * c, aside = Math.sqrt(Math.max(0, off - along * along)); if (aside * this.cos - along * this.sin > r) return true;
    const slack = r + 1 + .16 * Math.sqrt(off), { right: h, up: v } = this;   // the list is made anew after a turn of 6.3 degrees of the view or its right side (together at most 9), or a step of 1
    return (Math.abs(a * v.x + b * v.y + c * v.z) - along * this.ty) * this.wy > slack || (Math.abs(a * h.x + b * h.y + c * h.z) - along * this.tx) * this.wx > slack;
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
  constructor(name, near, far, mat, list, colors, flags, hang, ties) {   // hang: for each one the bough it hangs from (number + 1) and how far out, see grown_(); ties: from its knot to the wood, see Trim.tie()
    this.list = list; this.ties = ties; this.at = list.map(m => new THREE.Vector3().setFromMatrixPosition(m)); this.colors = colors; this.flags = flags; this.hang = hang; this.where = new Int32Array(list.length).fill(-1); this.meshes = [near, far].map((g, k) => {
      const geo = g.clone(); if (flags) geo.setAttribute('aFar', new THREE.InstancedBufferAttribute(new Float32Array(list.length), 1)); if (hang) geo.setAttribute('aHang', new THREE.InstancedBufferAttribute(new Float32Array(list.length * 2), 2)); if (ties && !k) geo.setAttribute('aTie', new THREE.InstancedBufferAttribute(new Float32Array(list.length * 3), 3));
      const m = new THREE.InstancedMesh(geo, mat, list.length); m.name = name + (k ? '_far' : '_near'); m.userData.noRay = true; m.count = 0; m.frustumCulled = false; if (colors) m.setColorAt(0, colors[0]); return m;
    });
    // for the ray that aims letters: always the same simple shapes, never drawn; what comes and goes with the boughs is left out
    const still = list.filter((_, i) => !flags?.[i]); this.rays = new THREE.InstancedMesh(far, mat, still.length); still.forEach((m, i) => this.rays.setMatrixAt(i, m)); this.rays.name = name + '_rays'; this.rays.visible = false;
  }
  sort(eye, range, far, reach = 1e9) {
    const n = [0, 0]; this.where.fill(-1); for (let i = 0; i < this.list.length; i++) { const f = this.flags?.[i] ?? 0, p = this.at[i]; if ((f && !far) || cone.hides(p.x, p.y, p.z, 3, .3 * Math.hypot(p.x, p.z) + 1)) continue; const d2 = p.distanceToSquared(eye); if (d2 > reach * reach) continue; const k = d2 < range * range ? 0 : 1, m = this.meshes[k]; m.setMatrixAt(n[k], this.list[i]); if (this.colors) m.setColorAt(n[k], this.colors[i]); if (this.flags) m.geometry.attributes.aFar.setX(n[k], f); if (this.hang) m.geometry.attributes.aHang.setXY(n[k], ...this.hang[i]); if (this.ties && !k) m.geometry.attributes.aTie.setXYZ(n[k], ...this.ties[i]); this.where[i] = k * 1e5 + n[k]; n[k]++; }
    this.meshes.forEach((m, k) => { m.count = n[k]; m.visible = n[k] > 0; m.instanceMatrix.clearUpdateRanges(); if (this.hang) m.geometry.attributes.aHang.clearUpdateRanges(); m.instanceMatrix.needsUpdate = true; if (m.instanceColor) m.instanceColor.needsUpdate = true; if (this.flags) m.geometry.attributes.aFar.needsUpdate = true; if (this.hang) m.geometry.attributes.aHang.needsUpdate = true; if (this.ties && !k) { m.geometry.attributes.aTie.clearUpdateRanges(); m.geometry.attributes.aTie.needsUpdate = true; } m.boundingSphere = null; });
  }
  /** toys.js: number i hangs like this now; (x, y): see grown_(). Sends only its own numbers. Before sort(), never after it in the same picture. */
  move(i, matrix, x, y) {
    this.list[i].copy(matrix); const h = this.hang[i], w = this.where[i], other = h[0] !== x || h[1] !== y; h[0] = x; h[1] = y; if (w < 0) return; const m = this.meshes[w >= 1e5 ? 1 : 0], n = w % 1e5; m.setMatrixAt(n, matrix); m.instanceMatrix.addUpdateRange(n * 16, 16); m.instanceMatrix.needsUpdate = true;
    if (other) { const a = m.geometry.attributes.aHang; a.setXY(n, x, y); a.addUpdateRange(n * 2, 2); a.needsUpdate = true; }
  }
  /** its thread is slack: the knot came nearer to the wood by so much, the twig between them gets shorter */
  slack(i, by) { const t = this.ties[i], n = this.where[i]; t[1] -= by; if (n < 0 || n >= 1e5) return; const a = this.meshes[0].geometry.attributes.aTie; a.setY(n, t[1]); a.addUpdateRange(n * 3, 3); a.needsUpdate = true; }
}

// ------------------------------------------------------------------------------------------------
export async function createTree({ loadGltf, makeMaterials, quality = 'mid' }) {
  const [gltf, mats, wool_] = await Promise.all([loadGltf(file('data/tree.glb')), makeMaterials(file('data/materials.tree.json')), new THREE.TextureLoader().loadAsync(file('tex/tree_wool.webp')).then(t => { t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 4; return t; })]);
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
  // a limb: a branch he climbs or a young shoot with all that grows on it. It comes and goes as one thing (weigh), so every vertex, card and needle knows its limb (number + 1)
  const limbs = [], limbOf = { wood: [], cotton: [] }, limb = (from, to, shoot, grow) => {
    const n = limbs.length + 1, i0 = wood.i.length, had = [segments, ...near].map(l => l.n); while (limbOf.wood.length < wood.count) limbOf.wood.push(0); while (limbOf.cotton.length < cotton.count) limbOf.cotton.push(0); grow(); limbs.push({ from, to, shoot, i0, i1: wood.i.length, solid: 1, needles: 1, veil: 1, hides: false });
    while (limbOf.wood.length < wood.count) limbOf.wood.push(n); while (limbOf.cotton.length < cotton.count) limbOf.cotton.push(n); [segments, ...near].forEach((l, k) => { for (let j = had[k]; j < l.n; j++) l.data[j * STRIDE + 8] += 64 * n; });
  };
  for (const [x, y, z, dx, dy, dz, len, prickly, seed] of lists.branches) limb([x, y, z], [x + dx * len, y + dy * len, z + dz * len], false, () => {
    const first = segments.n; growBranch({ x, y, z, dx, dy, dz, len, prickly, seed }, wood, cotton, near[chunk(y)], segments, cells);
    for (let j = first, up = new THREE.Vector3(-dx * dy, 1 - dy * dy, -dz * dy).normalize(), d = segments.data; j < segments.n; j++) { const o = j * STRIDE, t = ((d[o] - x) * dx + (d[o + 1] - y) * dy + (d[o + 2] - z) * dz + d[o + 3] * .5) / len, r = lerp(.52, .3, t * t); d[o] += up.x * (.5 - r); d[o + 1] += up.y * (.5 - r); d[o + 2] += up.z * (.5 - r); d[o + 11] = r; }   // the wood gets thinner from below, its top stays: so its needles stand on it all round
  });
  const T = new THREE.Vector3();
  lists.twigs.forEach(([x, y, z, dx, dy, dz, len, droop], i) => {   // the young shoots round the cut top
    if (Math.hypot(x, z) < .3) return;   // one grew where the pole of the star stands
    const r = mulberry(1968 + i * 31), R = (a, b) => a + r() * (b - a), t = { x, y, z, dx, dy, dz, len, droop }; limb([x, y, z], point(t, 1, T).toArray(), true, () => { growTwig(t, R, near[chunk(y)], false, cells);
    const line = Array.from({ length: 5 }, (_, k) => point(t, k / 4, new THREE.Vector3())); wood.tube(line, line.map((_, k) => k < 4 ? lerp(.06 + len * .022, .035, k / 4) : 0), 5, [.34, .28, .26, .5]); });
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
    // the wood: its curves in a texture, a ball round every bough with all that grows on it, and the sprays of every stem in a row
    const S = c.stems, m = S.length, high = Math.ceil(m / 64), curves = new Float32Array(64 * 16 * high), F = k => new Float32Array(k), w = c.trees = { n: m, curve: F(m * 12), end: F(m), len: F(m), odd: F(m), far: new Uint8Array(m), from: F(m), next: new Int32Array(m), box: F(m * 4), first: new Int32Array(m + 1), kids: new Int32Array(n), natural: [F(m), F(m)], goal: F(m), keep: F(m) /* it reaches so far: he is at a toy there */, grown: F(64 * high), sent: F(256 * high) /* the same for the shader: how far (+ 2: a side branch), and where its tip has moved to (limbs.js) */, seen: new Uint32Array(m), stem: new Int32Array(n), root: F(n) };
    S.forEach((s, i) => { s.curve.forEach((q, k) => { w.curve.set(q, i * 12 + k * 3); curves.set(q, i * 16 + k * 4); }); curves[i * 16 + 3] = s.thick; curves[i * 16 + 7] = s.thin; curves[i * 16 + 11] = s.end; curves[i * 16 + 15] = s.len; w.end[i] = s.end; w.len[i] = s.len; w.odd[i] = s.odd; w.far[i] = s.far; w.from[i] = s.from; });
    for (let i = m - 1, next = m; i >= 0; i--) if (S[i].parent < 0) { w.next[i] = next; next = i; const q = S[i].curve, at = (t, k) => q[0][k] + t * (q[1][k] + t * (q[2][k] + t * q[3][k])); let r = 0; for (let k = 0; k < 3; k++) { w.box[i * 4 + k] = at(.55, k); r += (at(1, k) - at(0, k)) ** 2; } w.box[i * 4 + 3] = Math.sqrt(r) * .55 + 6; }   // its own side branches follow every bough
    order.forEach((k, i) => { w.stem[i] = c.on[k * 2]; w.root[i] = c.on[k * 2 + 1]; all[i * 20 + 19] = w.stem[i] < 0 ? 0 : w.stem[i] + 1 + Math.min(.999, w.root[i]); if (w.stem[i] >= 0) w.first[w.stem[i] + 1]++; }); for (let i = 0; i < m; i++) w.first[i + 1] += w.first[i]; { const at = w.first.slice(); for (let i = 0; i < n; i++) if (w.stem[i] >= 0) w.kids[at[w.stem[i]]++] = i; }
    const map = (data, wide, format) => { const t = new THREE.DataTexture(data, wide, data.length / wide / (format === THREE.RedFormat ? 1 : 4), format, THREE.FloatType); t.needsUpdate = true; return t; }; U.uStems.value = map(curves, 256, THREE.RGBAFormat); U.uGrown.value = map(w.sent, 64, THREE.RGBAFormat); c.stems = c.on = null;
  }
  /** cards in random order, so that drawing fewer of them thins the tree evenly */
  function shuffled(list, seed) { const r = mulberry(seed), d = list.data, n = list.n, idx = Array.from({ length: n }, (_, i) => i); for (let i = n - 1; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [idx[i], idx[j]] = [idx[j], idx[i]]; } const out = new Float32Array(n * STRIDE); idx.forEach((k, i) => { for (let c = 0; c < STRIDE; c++) out[i * STRIDE + c] = d[k * STRIDE + c]; }); return { data: out, n }; }

  // ---- materials
  const leaf = mats.get('Tree_Needles'), leafFar = mats.get('Tree_NeedlesFar'), leafMid = mats.get('Tree_NeedlesMid'), nearMat = mats.get('Tree_NeedlesNear'), bark = mats.get('Tree_Bark'), glass = mats.get('Tree_Glass'), toy = mats.get('Tree_Toys'), white = mats.get('Tree_Cotton'), foilMat = mats.get('Tree_Foil'), prick = mats.get('Tree_Prickles'), starMat = mats.get('Tree_Star'), starGhost = mats.get('Tree_StarGhost');
  const nearMat2 = mats.get('Tree_NeedlesBranch'); for (const m of [leaf, leafFar, leafMid]) { m.alphaToCoverage = true; m.vertexColors = false; m.side = THREE.DoubleSide; }
  const shadowMat = new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking, map: leaf.map, alphaTest: .5, side: THREE.DoubleSide }), shader = cardShader(cells, false);
  patch(leaf, U, 'cards', { ...shader, exact: '1.' }); 
  const layout = [], K = Math.max(...info.cells.spray.twigs.map(t => t.length)) + 2; for (const [first, ...rest] of info.cells.spray.twigs) { const l = first[4] / 3, rows = [0, 1, 2].map(k => [first[0] + l * k, 0, first[0] + l * (k + 1), 0]).concat(rest.map(([x, y, dx, dy, size]) => [x, y, x + dx * size, y + dy * size])); while (rows.length < K) rows.push([0, 0, 0, 0]); layout.push(...rows); }
  const crownShader = sprayShader(cells); patch(leafFar, U, 'sprays', { ...crownShader, fragmentHead: CROWN.fragmentHead, fragment: CROWN.fragment(true), flip: true }); patch(leafMid, U, 'spray-twigs', { ...twigShader(cells, layout, K), fragmentHead: CROWN.fragmentHead, fragment: CROWN.fragment(false) });
  const crownShadow = new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking, map: leaf.map, alphaTest: .4, side: THREE.DoubleSide }); patch(crownShadow, U, 'sprays-shadow', { head: crownShader.head, vertex: [['begin_vertex', `${crownShader.vertex[0][1].replace('vec3 objectNormal =', 'vec3 unused_ =')} vec3 transformed = p_; vKeep = 1.;`]], fragmentHead: 'varying vec2 vCard;', fragment: [['map_fragment', 'diffuseColor.a = texture2D(map, vCard).a;']] });
  patch(nearMat, U, 'needles', { ...needleShader(false), exact: '1.' }); patch(nearMat2, U, 'needles-branch', { ...needleShader(true), exact: '1.' });
  patch(shadowMat, U, 'cards-shadow', { head: shader.head, vertex: [['begin_vertex', `vec3 objectNormal; ${shader.vertex[0][1].replace('vec3 objectNormal =', 'objectNormal =')} vec3 transformed = p_; vCard = vec2(c_.x + position.x * .5, c_.y + (position.y * .5 + .5) * .25); vGlow = vec3(0.); vShade = 1.; vKeep = 1.;`]], fragmentHead: 'varying vec2 vCard;', fragment: [['map_fragment', 'diffuseColor.a = texture2D(map, vCard).a;']] });
  // wood: vertex colour alpha 0 = a branch he climbs, 0.5 = a thin twig, 1 = the trunk (never dissolves)
  const DUST = `diffuseColor.rgb *= vColor.rgb;
if (vKeep < .3) { float light_ = dot(diffuseColor.rgb, vec3(1.5)), clump_ = sin(vAt.x * 2.3 + vAt.y) * sin(vAt.z * 2.7 - vAt.y * .7) * .14; diffuseColor.rgb = mix(diffuseColor.rgb, vec3(.62, .68, .8), .85 * smoothstep(.62, .95, vTop + clump_ + (light_ - .2) * .9)); }`;   // the branches he climbs: a thin dusting of snow on top, on the ridges of the bark
  patch(bark, U, 'bark', { exact: '1.', head: 'attribute float aLimb; varying float vTop;', fragmentHead: 'varying float vTop;', vertex: [['begin_vertex', '@\nvAt = transformed; vKeep = color.a; vTop = normal.y; float limb1 = color.a > .9 ? 0. : aLimb; transformed = shoot_(transformed, limb1);'], ['project_vertex', '@\nif (limb_(limb1) < (color.a < .3 ? .995 : .04)) gl_Position = vec4(2., 2., 2., 1.);']], fragment: [['color_fragment', DUST], DULL] });
  // a branch before him or before the lens: the same wood as thin glass, its outline clearer than its middle; mixed in for good, no dots
  const ghostMat = mats.get('Tree_BarkGhost'); ghostMat.depthWrite = true; patch(ghostMat, U, 'ghost', { exact: '1.', head: 'attribute float aLimb; varying float vTop; varying vec2 vGhost;', fragmentHead: 'varying float vTop; varying vec2 vGhost;', vertex: [['begin_vertex', '@\nvAt = transformed; vKeep = 0.; vTop = normal.y; vGhost = texelFetch(uLimbs, ivec2(int(aLimb - .5), 0), 0).xz; transformed += bent_(transformed, aLimb);']],
    fragment: [['color_fragment', DUST], ['lights_physical_fragment', DULL[1] + '\n{ float rim_ = 1. - abs(dot(normal, normalize(vViewPosition))); diffuseColor.a = mix((.13 + .42 * rim_ * rim_) * vGhost.y, 1., vGhost.x); }']] });
  const farBark = mats.get('Tree_BarkFar'); patch(farBark, U, 'bark-far', { exact: '1.', ...STEM, vertex: [...STEM.vertex, ['defaultnormal_vertex', '@\n{ vec3 e_ = uEye - p_ - (uMoves < .5 ? vec3(0.) : g_.yzw * (g_.x > 1.5 ? 1. : t_ * t_)); float l_ = dot(e_, along_), n_ = length(vec2(length(e_ - along_ * l_), max(0., abs(l_) - .2 * far_ * d_.w))); /* how near the lens comes to this piece, not only to its ring */ thick_ = mix(max(thick_ * mix(.3, 1., smoothstep(3., 14., n_)) * (uFocus.w > 0. ? mix(.4, 1., view(p_, vec4(uFocus.xyz, 1.1), .3)) : 1.), .03 * step(position.x, .99)) * min(1., n_ / 3.), thick_, uGrip.w * (1. - smoothstep(1., 4., distance(p_, uGrip.xyz)))); }']], /* close to the lens a bough is a thin branch: where its needles make room no bare logs cross the picture; the one he holds keeps its thickness between his hands */ fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb;'], DULL, ['lights_fragment_end', '@\nreflectedLight.directDiffuse = min(reflectedLight.directDiffuse, material.diffuseColor * .7); reflectedLight.directSpecular *= .1;']] });   // (the small light that goes with him hangs between the boughs: right beside it they shone like white plastic)
  const ONLY = ['project_vertex', '@\nif (vKeep < .03) gl_Position = vec4(2., 2., 2., 1.);'], { COTTON, STAR, BALL, TINSEL, TOYS, TWIG } = Trim;   // whole things go, never dots
  U.uWool = { value: wool_ }; white.alphaToCoverage = true; patch(white, U, 'cotton', { exact: '1.', head: COTTON.head, vertex: [['begin_vertex', '@\n' + COTTON.vertex], ONLY], fragmentHead: COTTON.fragmentHead, fragment: [['color_fragment', COTTON.color], ['normal_fragment_maps', '@\n' + COTTON.normal], ['emissivemap_fragment', '@\n' + COTTON.glow]] });
  // instances: the colour of the instance only where the shape says so (alpha 1), silver and brass stay themselves
  glass.alphaToCoverage = true; patch(glass, U, 'glass', { exact: '1.', head: 'attribute float aFar; attribute vec2 aHang; attribute vec3 aTie;' + BALL.head, fragmentHead: BALL.fragmentHead, vertex: [['color_vertex', 'vColor = vec4(1.); vColor.rgb = color.rgb;\n#ifdef USE_INSTANCING_COLOR\nvColor.rgb *= mix(vec3(1.), instanceColor.xyz, color.a);\n#endif'], ['beginnormal_vertex', '@\n' + TWIG.normal],
    ['begin_vertex', '@\n{ vec3 w_ = (instanceMatrix * vec4(position, 1.)).xyz, s_ = sway(instanceMatrix[3].xyz, 1.) - instanceMatrix[3].xyz + swing_(aHang) + (aHang.x > .5 ? gust_(instanceMatrix[3].xyz) : vec3(0.)); float r_ = length(instanceMatrix[1].xyz), left_ = max(grown_(aHang), smoothstep(5., 8., distance(instanceMatrix[3].xyz, uEye))) * keepThing(instanceMatrix[3].xyz - instanceMatrix[1].xyz * 1.4, r_); if (aHang.x < -1.) left_ = mix(left_, smoothstep(r_ * .7 + .2, r_ * .7 + .6, distance(instanceMatrix[3].xyz - instanceMatrix[1].xyz * 1.4, uEye)), min(-1. - aHang.x, 1.)); if (aFar > .5) left_ = min(left_, uFar); vKeep = left_; transformed *= left_; transformed += (transpose(mat3(instanceMatrix)) * s_) / dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz); }\n' + TWIG.vertex], ['project_vertex', BALL.vertex + '\n@\nif (vKeep < .03) gl_Position = vec4(2., 2., 2., 1.);']], fragment: [['normal_fragment_maps', '@\n' + BALL.normal]] });
  patch(prick, U, 'prickles', { exact: '1.', head: 'attribute vec2 aHang; uniform vec2 uLit; varying vec3 vGlow;', vertex: [['color_vertex', 'vColor = color; vGlow = vec3(0.);\n#ifdef USE_INSTANCING_COLOR\nvGlow = instanceColor.rgb * (uLit.x + uLit.y) * 1.25;\n#endif'],
    ['begin_vertex', '@\n{ vec3 o_ = instanceMatrix[3].xyz; float s_ = min(needles_(aHang.x), keepThing(o_ - instanceMatrix[1].xyz * .5, .7)); transformed = vec3(transformed.x * s_, mix(-1.45, transformed.y, s_), transformed.z * s_); vKeep = s_; transformed += transpose(mat3(instanceMatrix)) * ((sway(o_, .6 + .3 * clamp(position.y + 1.5, 0., 1.5)) - o_ + quiver_(o_, aHang.x)) * smoothstep(-1.5, .3, position.y) + bent_(o_, aHang.x)); if (uFocus.w > 0.) { vec3 w_ = (instanceMatrix * vec4(transformed, 1.)).xyz; transformed += transpose(mat3(instanceMatrix)) * vec3(0., min(0., uFeet + .03 - w_.y) * (1. - smoothstep(.5, 1.3, distance(w_.xz, uFocus.xz))) * (1. - smoothstep(.4, .7, abs(o_.y + bent_(o_, aHang.x).y + .17 - uFeet))), 0.); } }'], ONLY], fragmentHead: TINT + ' varying vec3 vGlow;', fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb * TINT * 1.75;'], ...LIT] });
  patch(foilMat, U, 'foil', { exact: '1.', head: 'attribute vec2 aHang;', vertex: [['begin_vertex', '@\n{ vec3 o_ = instanceMatrix[3].xyz, q_ = uFocus.xyz - uEye; o_.y = clamp(uEye.y + q_.y * dot(o_.xz - uEye.xz, q_.xz) / max(dot(q_.xz, q_.xz), .01), o_.y - instanceMatrix[1].y, o_.y); /* where the view line passes the strip */ vKeep = grown_(aHang) * keepThing(o_, .5); transformed.y *= vKeep; vec3 w_ = (instanceMatrix * vec4(transformed, 1.)).xyz; vec3 s_ = (sway(w_, 1. - position.y) - w_) * 2.5 + swing_(aHang) + gust_(instanceMatrix[3].xyz); transformed += (transpose(mat3(instanceMatrix)) * s_) / vec3(dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz), dot(instanceMatrix[1].xyz, instanceMatrix[1].xyz), dot(instanceMatrix[2].xyz, instanceMatrix[2].xyz)); }'], ['project_vertex', '@\nif (vKeep < .03) gl_Position = vec4(2., 2., 2., 1.);']] });
  // toys: vertex colour alpha = how metallic
  const toyLit = { exact: '1.', head: TOYS.head, vertex: [['beginnormal_vertex', '@\n' + TOYS.normal], ['begin_vertex', '@\n' + TOYS.vertex], ONLY], fragment: [['color_fragment', 'diffuseColor.rgb *= vColor.rgb;'], ['metalnessmap_fragment', 'float metalnessFactor = metalness * vColor.a;']] }; patch(toy, U, 'toys', toyLit);
  const starLit = { value: .55 }, starThere = U.uStarThere = { value: 1 }; U.uStar = starLit; starGhost.depthWrite = true;   // before the lens or before him the whole star with its rod turns into a ghost, as the branches do
  for (const m of [starMat, starGhost]) patch(m, U, m === starMat ? 'star' : 'star-ghost', { exact: '1.', head: 'uniform float uStarThere; ' + STAR.head, vertex: [['begin_vertex', '@\n' + STAR.vertex], ...(m === starMat ? [['project_vertex', '@\nif (uStarThere < .995) gl_Position = vec4(2., 2., 2., 1.);']] : [])], fragmentHead: 'uniform float uStarThere; ' + STAR.fragmentHead, fragment: [...(m === starMat ? [] : [['lights_physical_fragment', '@\n{ float rim_ = 1. - abs(dot(normal, normalize(vViewPosition))); diffuseColor.a = mix(.12 + .3 * rim_ * rim_, 1., uStarThere); }']]), ['color_fragment', STAR.color], ['metalnessmap_fragment', STAR.metal], ['normal_fragment_maps', '@\n' + STAR.normal], ['emissivemap_fragment', '@\n' + STAR.glow]] });

  // ---- meshes
  const sphere = (y, r) => new THREE.Sphere(new THREE.Vector3(0, y, 0), r);
  mesh('Trunk', plain('Trunk'), bark, true); const limbWood = wood.geometry(); limbWood.setAttribute('aLimb', new THREE.Float32BufferAttribute(limbOf.wood, 1)); mesh('Wood', limbWood, bark, true);
  const ghostGeo = new THREE.BufferGeometry(), most_ = Math.max(...limbs.map(l => l.shoot ? 0 : l.i1 - l.i0)) * 6; for (const k of Object.keys(limbWood.attributes)) ghostGeo.setAttribute(k, limbWood.attributes[k]); ghostGeo.setIndex(new THREE.BufferAttribute(new Uint16Array(most_), 1).setUsage(THREE.DynamicDrawUsage)); ghostGeo.boundingSphere = limbWood.boundingSphere;
  const ghost = noRay(mesh('Ghost', ghostGeo, ghostMat)), limbTex = U.uLimbs.value = new THREE.DataTexture(new Float32Array(128 * 3 * 4).fill(1, 0, 128 * 2 * 4), 128, 3, THREE.RGBAFormat, THREE.FloatType); ghost.frustumCulled = false; ghost.renderOrder = 26; ghost.visible = false; limbs.forEach((l, k) => limbTex.image.data.set([...l.from, l.shoot ? 1 : 0], (128 + k) * 4)); limbTex.needsUpdate = true;
  const heap = new Build(), ring = []; { const p = plain('Trunk').attributes.position; for (let i = 0; i < p.count; i++) if (p.getY(i) > 149.9) ring.push([Math.atan2(p.getZ(i), p.getX(i)), Math.hypot(p.getX(i), p.getZ(i))]); ring.sort((a, b) => a[0] - b[0]); }
  const bark150 = a => { a = Math.atan2(Math.sin(a), Math.cos(a)); let i = ring.findIndex(q => q[0] >= a); if (i < 1) i = ring.length - 1; const [a0, r0] = ring[i - 1], [a1, r1] = ring[i]; return lerp(r0, r1, clamp01((a - a0) / (a1 - a0 || 1))); };
  Trim.growFoot(heap); Trim.growCap(heap, bark150); const snow = heap.i.length, own = heap.count, woolGeo = heap.append(cotton).geometry(); woolGeo.setAttribute('aLimb', new THREE.Float32BufferAttribute([...new Array(own).fill(0), ...limbOf.cotton], 1));
  const fibres = noRay(mesh('CottonFibres', Trim.fluff(woolGeo, 3), white)), wool = mesh('Cotton', woolGeo, white);
  mesh('Toys', Trim.whole(plain('Toys'), lists.toys, lists.branches), toy, true); const faces = noRay(mesh('Faces', Trim.whole(plain('Faces'), lists.toys), toy));
  /** triangles sorted by height, so that only a slice of a tall mesh can be drawn */
  const slices = m => { const g = m.geometry, y = g.attributes.position, idx = g.index.array, n = idx.length / 3, mid = Float32Array.from({ length: n }, (_, i) => (y.getY(idx[i * 3]) + y.getY(idx[i * 3 + 1]) + y.getY(idx[i * 3 + 2])) / 3), order = Array.from({ length: n }, (_, i) => i).sort((a, b) => mid[a] - mid[b]), out = new idx.constructor(idx.length); order.forEach((k, i) => { for (let c = 0; c < 3; c++) out[i * 3 + c] = idx[k * 3 + c]; }); g.setIndex(new THREE.BufferAttribute(out, 1)); const at = order.map(k => mid[k]), find = v => { let lo = 0, hi = n; while (lo < hi) { const h = lo + hi >> 1; if (at[h] < v) lo = h + 1; else hi = h; } return lo; }; return (from, to) => { const a = find(from), b = find(to); g.setDrawRange(a * 3, (b - a) * 3); m.visible = b > a; }; };
  const showFaces = slices(faces), pieces = [new Pieces(wool, snow), new Pieces(group.getObjectByName('Wood')), new Pieces(fibres), new Pieces(group.getObjectByName('Toys'))];
  const cards = near.map((list, k) => { const s = shuffled(list, k + 5), g = cardGeometry(2); s.glow = glowOf(s, false); twigAttributes(g, s.data, s.glow, s.n); g.boundingSphere = sphere(k * 50 + 25, 34); const m = noRay(mesh('Needles_' + k, g, leaf, true)); m.customDepthMaterial = shadowMat; m.userData.all = s.n; s.mesh = m; return s; });
  // the crown: two meshes that get a new list of sprays whenever the view changes, and one that only throws the shadow
  const NEARBY = 420; ripen(crown); const lists2 = [sprayGeometry(info.stations), twigsGeometry(K), sprayGeometry(info.stations)].map((g, k) => { const a = new THREE.InstancedBufferAttribute(new Uint16Array((k === 1 ? NEARBY : crown.n) * 2), 2); if (k < 2) a.setUsage(THREE.DynamicDrawUsage); else for (let i = 0; i < crown.n; i++) { a.array[i * 2] = i; a.array[i * 2 + 1] = 65535; } g.setAttribute('aPick', a); g.boundingSphere = sphere(75, 120); g.instanceCount = 0; return { g, a, range: { start: 0, count: 0 } }; });
  const [sprayList, twigList, shadowList] = lists2, sprays = noRay(mesh('Crown', sprayList.g, leafFar)), sprayTwigs = noRay(mesh('CrownNear', twigList.g, leafMid)), shade = noRay(mesh('CrownShadow', shadowList.g, new THREE.MeshBasicMaterial({ map: leaf.map, alphaTest: .4, side: THREE.DoubleSide }), true));
  // the wood of the crown: simple from afar, rounder near by; which stems, and how far each has grown, is worked out in trim()
  const trees = crown.trees, [stemFar, stemNear] = [stemGeometry(3, [0, .36, .7, 1]), stemGeometry(6, [0, .06, .16, .34, .52, .7, .86, .96, 1])].map((g, k) => { const a = new THREE.InstancedBufferAttribute(new Float32Array(trees.n), 1).setUsage(THREE.DynamicDrawUsage); g.setAttribute('aStem', a); g.boundingSphere = sphere(75, 120); g.instanceCount = 0; const m = noRay(mesh(k ? 'BoughWoodNear' : 'BoughWood', g, farBark)); m.frustumCulled = false; return { g, a, m, range: { start: 0, count: 0 } }; });
  for (const m of [sprays, sprayTwigs, shade]) { m.frustumCulled = false; m.receiveShadow = false; } sprayTwigs.renderOrder = -3; sprays.renderOrder = -2; shade.customDepthMaterial = crownShadow; shade.receiveShadow = false;
  shade.onBeforeShadow = () => { shadowList.g.instanceCount = Math.ceil(crown.n * .14); }; shade.onAfterShadow = () => { shadowList.g.instanceCount = 0; };
  const most = LEVELS.high.most, segGlow = glowOf(segments, false), segData = new Float32Array(segments.data), close = [];
  for (const [name, geo, mat, max] of [['Needles_near', needleGeometry(70, { length: 1, width: .05, stem: true, seed: 3 }), nearMat, most], ['Needles_branch', needleGeometry(54, { length: .95, width: .048, free: 1, seed: 9 }), nearMat2, 160]]) { const buffers = twigAttributes(geo, new Float32Array(max * STRIDE), new Uint8Array(max * 8), 0, true); geo.boundingSphere = sphere(75, 200); const m = noRay(mesh(name, geo, mat)); m.frustumCulled = false; m.visible = false; close.push({ m, geo, buffers, max }); }

  /** the bough a thing hangs from: its number + 1 and how far out */
  const hangsOn = (x, y, z) => { let best = 4, on = [0, 0], own = 0; const C = trees.curve; for (let i = 0; i < trees.n; i++) { if (trees.next[i]) { const o = i * 4, B = trees.box; if ((B[o] - x) ** 2 + (B[o + 1] - y) ** 2 + (B[o + 2] - z) ** 2 > B[o + 3] ** 2) { i = trees.next[i] - 1; continue; } own = i; } for (let k = 0, c = i * 12; k < 12; k++) { const t = k / 11 * trees.end[i], d = Math.hypot(C[c] + t * (C[c + 3] + t * (C[c + 6] + t * C[c + 9])) - x, C[c + 1] + t * (C[c + 4] + t * (C[c + 7] + t * C[c + 10])) - y, C[c + 2] + t * (C[c + 5] + t * (C[c + 8] + t * C[c + 11])) - z); if (d < best) { best = d; on = k ? [i + 1, Math.min(t, trees.end[i] - .06)] : trees.next[i] ? [0, 0] : [own + 1, trees.from[i]]; } } } return on; },   // at the root of a bough: it hangs at the trunk and stays; at the root of a side branch: from its bough
    woodFrom = ([k, t], p) => { const C = trees.curve, c = (k - 1) * 12; return [0, 1, 2].map(a => k ? C[c + a] + t * (C[c + 3 + a] + t * (C[c + 6 + a] + t * C[c + 9 + a])) - p[a] : 0); };   // from there to the middle of its wood
  const colors = info.colours.map(c => new THREE.Color(c)), many = [], M = () => new THREE.Matrix4(), q = new THREE.Quaternion(), V = (...a) => new THREE.Vector3(...a), Y = V(0, 1, 0);
  ['Ball', 'Searchlight', 'Icicle', 'Cone'].forEach((name, k) => { const l = lists.ornaments.filter(o => o[5] === k); const round = (g, k) => name === 'Ball' ? Trim.markBall(g, k) : g; const hang = l.map(o => hangsOn(o[0], o[1], o[2])); many.push(new Many(name, Trim.tie(round(plain(name + '_near'), 1.02 /* close to the glass, or it hides his hands and boots */)), round(plain(name + '_far')), glass, l.map(o => M().compose(V(o[0], o[1], o[2]), q.setFromAxisAngle(Y, o[3]), V(o[4], o[4], o[4]))), l.map(o => colors[o[6]]), l.map(o => o[7]), hang, l.map((o, i) => woodFrom(hang[i], o)))); });
  const matrix = r => M().compose(V(r[0], r[1], r[2]), new THREE.Quaternion(r[3], r[4], r[5], r[6]), V(r[7], r[8], r[9]));
  // the young shoot at the end of every branch he climbs: it covers the end of the wood
  const shoots = lists.branches.map((b, k) => [b, k + 1]).filter(([b]) => b[7] > 1), shootLight = { n: shoots.length, data: new Float32Array(shoots.length * STRIDE) }, tip = b => [b[0] + b[3] * b[6], b[1] + b[4] * b[6] + .5 - Trim.STUB, b[2] + b[5] * b[6]]; shoots.forEach(([b], i) => shootLight.data.set(tip(b), i * STRIDE)); const shootGlow = glowOf(shootLight, false);
  const tufts = new Many('Prickles', Trim.growShoot(true), Trim.growShoot(false), prick, shoots.map(([b]) => { const f = V(b[3], b[4], b[5]), up = V(0, 1, 0).addScaledVector(f, -f.y).normalize(); return M().makeBasis(f.clone().cross(up), f, up).setPosition(...tip(b)); }), shoots.map((_, i) => new THREE.Color(...[0, 1, 2].map(c => (shootGlow[i * 8 + c] + shootGlow[i * 8 + 4 + c]) / 255))), null, shoots.map(([, k]) => [k, 0])); for (const m of many) group.add(m.rays); /* the prickles are nothing to stand on: they bend under his boots */ for (const m of [...many, tufts]) for (const i of m.meshes) { i.castShadow = m !== tufts; i.receiveShadow = false; group.add(i); }
  const pine = plain('Pinecone'), box = (pine.computeBoundingBox(), pine.boundingBox), rough = new THREE.LatheGeometry([[0, 0], [.72, .1], [1, .36], [.8, .7], [0, 1]].map(([r, h]) => new THREE.Vector2(r * box.max.x * .92, lerp(box.min.y, box.max.y, h))), 7), tone = new Float32Array(rough.attributes.position.count * 4); { const c = pine.attributes.color, sum = [0, 0, 0, 0]; for (let i = 0; i < c.count; i++) for (let k = 0; k < 4; k++) sum[k] += c.getComponent(i, k) / c.count; for (let i = 0; i < tone.length; i++) tone[i] = sum[i & 3]; } rough.setAttribute('color', new THREE.BufferAttribute(tone, 4)); { const u = pine.attributes.uv, a = rough.attributes.uv; for (let i = 0; i < a.count; i++) a.setXY(i, u.getX(0), u.getY(0)); }
  const hung = Trim.hangCones(lists.cones.map(matrix), lists.branches), cones = new Many('MemoryCones', Trim.hangCone(pine), rough, toy, hung.map(h => h[0]), null, null, hung.map(h => [h[1], 0])); group.add(cones.rays, ...cones.meshes);
  // ---- for toys.js: what hangs where (glass, the eight big ones, cones), is it there just now; the few that swing are drawn anew
  const toys = (() => {
    const rows = [], glassOf = [0, 0, 0, 0], held = new THREE.Matrix4(), rest = new THREE.Matrix4(), qn = new THREE.Quaternion(), one = V(1, 1, 1), at = V(), still = new Map(), kept = [], big = [-1, -1];
    for (const o of lists.ornaments) { const i = glassOf[o[5]]++, h = many[o[5]].hang[i]; rows.push({ x: o[0], y: o[1], z: o[2], s: o[4], kind: o[5], far: o[7], stem: h[0] - 1, out: h[1], k: -h[0], m: many[o[5]], i }); }
    bigToys(plain('Toys').attributes.position.array, lists.toys).forEach((b, i) => { const [k, out] = lists.toys[i].on; rows.push({ ...b, stem: -1, out, k, big: i }); });
    hung.forEach(([m, k], i) => { const e = m.elements, b = lists.branches[k - 1]; rows.push({ x: e[12], y: e[13] + 1.14, z: e[14], a: .8, b: 1.5, r: .32, on: k > 0 ? k - 1 : null, stem: -1, k, out: k > 0 ? (e[12] - b[0]) * b[3] + (e[13] + 1.14 - b[1]) * b[4] + (e[14] - b[2]) * b[5] : 0, m: cones, i }); });
    const justLeft = (toys, t) => t === toys.left && toys.time < toys.leftAt + .7;   // it is as whole as the one he holds: it must not blink under his hands
    const part = o => o.stem < 0 || o.big >= 0 ? 1 : THREE.MathUtils.smoothstep(trees.grown[o.stem], o.out - .02, o.out + .03);
    return {
      rows, there: no => { const o = rows[no]; return !(o.far && U.uFar.value < .5) && (part(o) > .4 || (o.x - U.uEye.value.x) ** 2 + (o.y - U.uEye.value.y) ** 2 + (o.z - U.uEye.value.z) ** 2 > 40); /* further from the lens it stays when its bough goes, see the glass */ },
      /** once a picture, before update(): toys = toys.js's Toys, him: his place */
      draw(toys, him) {
        this.busy = !!toys.held; for (const s of kept) trees.keep[s] = 0; kept.length = 0; const e = U.uEye.value, ex = him.x - e.x, ez = him.z - e.z, el = Math.hypot(ex, ez) || 1; for (const t of toys.all) { if (t.stem < 0 || rows[t.no].big >= 0 || rows[t.no].far) continue; const x = t.rx - him.x, y = t.ry - t.long - him.y - .9, z = t.rz - him.z, d = (x * ex + z * ez > -1.5 * el ? 11 : 4.5) + t.r; if (t !== toys.held && !justLeft(toys, t)) { if (x * x + y * y + z * z > d * d) continue; const ey = him.y + .9 - e.y, l2 = ex * ex + ey * ey + ez * ez || 1, k = 1 + (x * ex + y * ey + z * ez) / l2, q = (1 - k) * Math.sqrt(l2); if (q > t.r + .6 && k > 0 && (x + ex * (1 - k)) ** 2 + (y + ey * (1 - k)) ** 2 + (z + ez * (1 - k)) ** 2 < t.r * t.r) continue; } /* those before him, seen from the lens, stay from further away: he may jump at one. One between the lens and him may go */ let s = t.stem; trees.keep[s] = Math.max(trees.keep[s], t.out + .04); kept.push(s); if (!trees.next[s]) { const f = trees.from[s] + .03; while (s > 0 && !trees.next[s]) s--; trees.keep[s] = Math.max(trees.keep[s], f); kept.push(s); } }
        for (let j = 0; j < toys.live.length; j++) this.one(toys, toys.live[j], toys.live[j] === toys.held || justLeft(toys, toys.live[j]) ? 2 : 1); for (let j = 0; j < toys.slept.length; j++) this.one(toys, toys.slept[j], 0); toys.drawn();
      },
      one(toys, t, awake) {
        const o = rows[t.no]; if (o.big >= 0) { let n = big.indexOf(o.big); if (!awake) { if (n >= 0) { big[n] = -1; U.uToyAt.value[n].w = 0; } return; } if (n < 0) { n = awake > 1 && big[0] >= 0 && big[1] >= 0 ? 0 : big.indexOf(-1); if (n < 0) return; big[n] = o.big; o.at = toys.time; U.uToyAt.value[n].w = 1; } const b = lists.toys[o.big], w = U.uToyAt.value[n].w, dt = toys.time - o.at; o.at = toys.time; U.uToyAt.value[n].set(b[0], b[1], b[2], awake > 1 ? Math.min(2, w + dt * 6) : Math.max(1, w - dt * 2.2)); U.uToyKnot.value[n].set(t.rx, t.ry, t.rz); U.uToyNow.value[n].set(t.x, t.y, t.z); U.uToyTurn.value[n].fromArray(t.q); return; }
        let r = still.get(t.no); if (!awake) { if (r) { o.m.move(o.i, r.matrix, r.x, r.y); if (r.lift) o.m.slack(o.i, -r.lift); still.delete(t.no); } return; } if (!r) still.set(t.no, r = { matrix: o.m.list[o.i].clone(), x: o.m.hang[o.i][0], y: o.m.hang[o.i][1], held: 0, lift: 0, part: part(o), at: toys.time }); if (r.lift !== t.lift) { o.m.slack(o.i, t.lift - r.lift); r.lift = t.lift; } const dt = toys.time - r.at; r.at = toys.time; r.part += THREE.MathUtils.clamp(part(o) - r.part, -dt * 5, dt * 5); /* its bough may come back at once, it does not blink */ r.held = awake > 1 ? Math.min(1, r.held + dt * 6) : Math.max(0, r.held - dt * 2.2); // it is whole while he holds it; when he has left it, it makes room for the view slowly
        held.compose(at.set(t.x, t.y, t.z), qn.fromArray(t.q), one).multiply(rest.makeTranslation(-t.rx, -t.ry, -t.rz)).multiply(r.matrix); o.m.move(o.i, held, -1 - THREE.MathUtils.smoothstep(r.held, 0, 1), r.part);
      },
    };
  })();
  // strips of foil that turn as they hang
  const strip = new Build(); for (let p = 0; p <= 6; p++) { const v = p / 6, a = v * 3.2, x = Math.cos(a) * .032, z = Math.sin(a) * .032; strip.add(-x, -v, -z, -Math.sin(a), 0, Math.cos(a), 0, 0, [1, 1, 1, 1]); strip.add(x, -v, z, -Math.sin(a), 0, Math.cos(a), 0, 0, [1, 1, 1, 1]); if (p) strip.strip(p * 2 - 2, 1); }
  const foilMesh = noRay(new THREE.InstancedMesh(strip.geometry(false), foilMat, foil.length)); foil.forEach(([p, drop, turn], i) => foilMesh.setMatrixAt(i, M().compose(V(...p), q.setFromAxisAngle(Y, turn), V(1, drop, 1)))); foilMesh.geometry.setAttribute('aHang', new THREE.InstancedBufferAttribute(new Float32Array(foil.flatMap(f => [f[4], f[5]])), 2)); foilMesh.name = 'Foil'; foilMesh.frustumCulled = false; group.add(foilMesh);

  // the star: grows and leans toward whoever looks from afar (StarGlow)
  const star = mesh('Star', Trim.growStar(), starMat); star.receiveShadow = false; star.matrixAutoUpdate = true; star.position.set(0, 153, 0); star.frustumCulled = false; const starPale = noRay(mesh('StarGhost', star.geometry, starGhost)); star.add(starPale); starPale.receiveShadow = false; starPale.frustumCulled = false; starPale.renderOrder = 26; starPale.visible = false;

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
    for (const s of cards) s.mesh.geometry.instanceCount = Math.ceil(s.n * level.cards); U.uGrow.value = level.grow; pieces[0].reach2 = Math.min(60, level.reach); pieces[1].reach = level.reach; pieces[2].reach = level.flat ? 0 : 7; sprayList.g.setIndex(sprayList.g.userData[level.flat ? 'flat' : 'folded']); stale = true; known = false;   // the shadow is drawn anew: once with everything
    // where every stem ends by nature: a little behind the last spray that is there at this quality, seen from inside [0] and from the room [1]
    const W = trees, count = Math.ceil(crown.n * level.crown); W.natural.forEach((to, all) => {
      const last = (s, q) => { for (let k = W.first[s]; k < W.first[s + 1]; k++) { const i = W.kids[k]; if (i < count && crown.box[i * 8 + 7] < all + .5) q = Math.max(q, W.root[i]); } return q; };
      for (let b = 0; b < W.n; b = W.next[b]) { let q = 0; for (let s = b + 1; s < W.next[b]; s++) { const t = last(s, 0); to[s] = t > 0 ? Math.min(W.end[s], t + 1.2 / W.len[s]) : 0; if (t > 0) q = Math.max(q, W.from[s]); } q = last(b, q); to[b] = q > 0 ? Math.min(W.end[b], q + 1.4 / W.len[b]) : 0; }
    });
  }
  // ---- which sprays are drawn: the nearest first, only what is in view, nothing that lies behind enough green or hides him, twig by twig near the lens
  let stale = true, known = false; const view = { eye: new THREE.Vector3(), x: new THREE.Vector3(), y: new THREE.Vector3(), z: new THREE.Vector3(), tx: 1, ty: 1 }, used = { eye: new THREE.Vector3(1e9, 0, 0), z: new THREE.Vector3(), him: new THREE.Vector3(), far: -1, tx: 0, on: false, busy: false, wait: 0, dt: 0, run: 1 };
  const BINS = 128, bins = new Uint16Array(BINS + 1), taken = new Uint16Array(crown.n), bin = new Uint8Array(crown.n), line = new Uint16Array(crown.n), away1 = new Float32Array(crown.n), closer = new Float32Array(crown.n);
  const keep = new Float32Array(crown.n), fine = new Float32Array(crown.n), run = new Uint32Array(crown.n), hid = new Uint8Array(crown.n); let reach3 = level.twigs;   // of every spray: how much of it is there, how much of that is built from twigs, when it was last in view, behind too much green
  sprays.onBeforeRender = (renderer, scene, cam) => { if (!cam.isPerspectiveCamera) return; const e = cam.matrixWorld.elements; view.eye.set(e[12], e[13], e[14]); if (view.eye.distanceToSquared(U.uEye.value) > 9) return; known = true; view.x.set(e[0], e[1], e[2]); view.y.set(e[4], e[5], e[6]); view.z.set(-e[8], -e[9], -e[10]); view.ty = 1 / cam.projectionMatrix.elements[5]; view.tx = 1 / cam.projectionMatrix.elements[0]; };
  function send(l, n) { l.g.instanceCount = n; l.range.start = 0; l.range.count = n * l.a.itemSize; l.a.updateRanges.length = 0; if (n) { l.a.updateRanges.push(l.range); l.a.needsUpdate = true; } }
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
  const laid = new Float32Array(trees.n), laidBy = new Map();   // the boughs with a letter on them reach at least so far: rests()
  let held = -1, seen_ = false;   // the stem of the soft bough he holds on to (limbs.js); whether he hangs on this side of it: otherwise its needles make room as everywhere, only the wood stays
  const nearer = (a, b) => a.d - b.d, logs = Array.from({ length: 13 }, (_, i) => ({ y: i * 12, d: 0 }));   // the trunk hides a lot as well
  /** is this spray before the lens, too close to him, or in the way to him (and a little behind him)? */
  function inTheWay(l, eye, chance) {
    const S = crown.line, ax = S[l], ay = S[l + 1], az = S[l + 2], ux = S[l + 3] - ax, uy = S[l + 4] - ay, uz = S[l + 5] - az, l2 = ux * ux + uy * uy + uz * uz, wide = S[l + 6] * .45, odd = chance * 2 - 1;
    let x = eye.x - ax, y = eye.y - ay, z = eye.z - az, t = clamp01((x * ux + y * uy + z * uz) / l2); x -= ux * t; y -= uy * t; z -= uz * t; let r = 2.5 + odd * .5 + wide; if (x * x + y * y + z * z < r * r) return true;
    const F = U.uFocus.value; if (F.w <= 0) return false; if (held >= 0 && trees.stem[l / 12] === held && seen_) return false;   // what grows on it stays: aside_() presses it back where he hangs
    x = F.x - ax; y = F.y - ay; z = F.z - az; t = clamp01((x * ux + y * uy + z * uz) / l2); x -= ux * t; y -= uy * t; z -= uz * t; r = 4.1 + odd * .5 + wide; if (x * x + y * y + z * z < r * r) return true;
    const vx = ray.x, vy = ray.y, vz = ray.z, far = ray.far;
    for (let k = 0; k < 4; k++) { const q = k / 3, px = ax + ux * q - eye.x, py = ay + uy * q - eye.y, pz = az + uz * q - eye.z, along = px * vx + py * vy + pz * vz; if (along <= 0 || along > far + DEEP + odd * 2) continue; const hole = (along < far ? lerp(1.4, 3.7, along / far) : lerp(3.7, 5, (along - far) / DEEP)) + wide + odd * .5; if (px * px + py * py + pz * pz - along * along < hole * hole) return true; }
    return false;
  }
  const way = new Uint8Array(crown.n), asked = new Uint32Array(crown.n), blocked = (i, eye) => { if (asked[i] !== used.run) { asked[i] = used.run; way[i] = inTheWay(i * 12, eye, crown.box[i * 8 + 6]) ? 1 : 0; } return way[i] === 1; };   // asked once for every choice
  /** how far a stem can grow before it comes before the lens (2.4 u), into him (1.7 u) or before him. It is followed from the trunk out; the first obstacle ends it */
  const ray = { x: 0, y: 0, z: 0, far: 0, on: false };
  function cut(s, eye, most, close, toy = false) {
    const C = trees.curve, o = s * 12, E = trees.end[s], dt = (close ? 1.2 : 4) / trees.len[s], F = U.uFocus.value; let was = 1, before = 1e9;
    for (let t = 0; ; t = Math.min(E, t + dt)) {
      const x = C[o] + t * (C[o + 3] + t * (C[o + 6] + t * C[o + 9])) - eye.x, y = C[o + 1] + t * (C[o + 4] + t * (C[o + 7] + t * C[o + 10])) - eye.y, z = C[o + 2] + t * (C[o + 5] + t * (C[o + 8] + t * C[o + 11])) - eye.z, d = Math.sqrt(x * x + y * y + z * z); let m = d > before ? most - d : 1; before = d;
      if (close) { m = Math.min(m, d - (toy ? .15 : 2.4)); /* (so close it is a thread: see farBark) */ if (ray.on && s !== held && !toy) { const a = x + eye.x - F.x, b = y + eye.y - F.y, c = z + eye.z - F.z, along = x * ray.x + y * ray.y + z * ray.z; m = Math.min(m, Math.sqrt(a * a + b * b + c * c) - 1.7); if (along > 0 && along < ray.far) m = Math.min(m, Math.sqrt(Math.max(0, d * d - along * along)) - lerp(.9, 1.3, along / ray.far)); } }
      if (m < 0) return Math.max(0, t - dt * m / (m - was)); was = m; if (t >= E) return E;
    }
  }
  /** What hangs on a bough holds it: it reaches as far as to its balls. Only a ball that is itself before the lens or before him gives way (keepThing in its shader). */
  const fruit = new Map(); many.forEach(m => m.hang.forEach(([k, t], i) => { if (!k) return; const e = m.list[i].elements, r = Math.hypot(e[4], e[5], e[6]); let b = k - 1; while (!trees.next[b]) b--; if (!fruit.has(b)) fruit.set(b, []); fruit.get(b).push({ s: k - 1, t, x: e[12] - e[4] * 1.4, y: e[13] - e[5] * 1.4, z: e[14] - e[6] * 1.4, r, far: m.flags[i] }); }));
  function passes(s, to, eye) {   // its wood, thin so close to the lens, touches neither the lens nor him and does not cross him
    const C = trees.curve, o = s * 12, dt = 1 / trees.len[s], F = U.uFocus.value; for (let t = 0; t < to + dt; t += dt) {
      const x = C[o] + t * (C[o + 3] + t * (C[o + 6] + t * C[o + 9])) - eye.x, y = C[o + 1] + t * (C[o + 4] + t * (C[o + 7] + t * C[o + 10])) - eye.y, z = C[o + 2] + t * (C[o + 5] + t * (C[o + 8] + t * C[o + 11])) - eye.z, d2 = x * x + y * y + z * z; if (d2 < 2) return false; if (!ray.on) continue;
      const along = x * ray.x + y * ray.y + z * ray.z; if ((x + eye.x - F.x) ** 2 + (y + eye.y - F.y) ** 2 + (z + eye.z - F.z) ** 2 < 1.7 || (along > 0 && along < ray.far && d2 - along * along < .6)) return false;
    } return true;
  }
  function bear(b, eye, inside, close) {
    const list = fruit.get(b), W = trees; if (list) for (const f of list) {
      const s = f.s, x = f.x - eye.x, y = f.y - eye.y, z = f.z - eye.z, d2 = x * x + y * y + z * z; if (d2 > 576 || d2 < (f.r * .7 + .7) ** 2 || (f.far && inside) || (W.goal[s] > f.t + .03 && (s === b || W.goal[b] > W.from[s] + .01))) continue;
      if (ray.on) { const along = x * ray.x + y * ray.y + z * ray.z; if (along > 0 && along < ray.far - .5 && d2 - along * along < (f.r + .2 + .85 * along / ray.far) ** 2) continue; }
      if (close && (!passes(s, f.t, eye) || (s > b && !passes(b, W.from[s], eye)))) continue; W.goal[s] = Math.max(W.goal[s], f.t + .04); if (s > b) W.goal[b] = Math.max(W.goal[b], W.from[s] + .03);
    }
  }
  /** How far every bough and side branch is grown just now. Always from the trunk out, never further than its last spray: no wood ends in the air, no spray hangs on nothing. It changes smoothly, then the stems in view are sent to be drawn. */
  function trim(eye, far, open, inView, at_once, step, bx, bz, away) {
    const W = trees, B = W.box, { x: X, y: Y, z: Z } = view, tx = view.tx * 1.03 + .03, ty = view.ty * 1.03 + .03, wx = Math.sqrt(1 + tx * tx), wy = Math.sqrt(1 + ty * ty), F = U.uFocus.value, inside = far < .5, natural = W.natural[inside ? 0 : 1], count = Math.ceil(crown.n * level.crown), now = used.run, C = W.curve; let n0 = 0, n1 = 0, busy = false, changed = false;
    ray.on = F.w > 0; if (ray.on) { ray.x = F.x - eye.x; ray.y = F.y - eye.y; ray.z = F.z - eye.z; ray.far = Math.sqrt(ray.x * ray.x + ray.y * ray.y + ray.z * ray.z) || .001; ray.x /= ray.far; ray.y /= ray.far; ray.z /= ray.far; }
    for (let b = 0, e = 0; b < W.n; b = e) {
      e = W.next[b]; const o = b * 4, dx = B[o] - eye.x, dy = B[o + 1] - eye.y, dz = B[o + 2] - eye.z, R = B[o + 3]; if (W.far[b] && far <= 0) continue;
      if (inView) { const z = dx * Z.x + dy * Z.y + dz * Z.z; if (z < -R || Math.abs(dx * X.x + dy * X.y + dz * X.z) > z * tx + R * wx || Math.abs(dx * Y.x + dy * Y.y + dz * Y.z) > z * ty + R * wy) continue; } if (away > 62 && B[o] * bx + B[o + 2] * bz < -8) continue;
      const d = Math.sqrt(dx * dx + dy * dy + dz * dz), q = ray.on ? Math.min(ray.far + DEEP, Math.max(0, dx * ray.x + dy * ray.y + dz * ray.z)) : 0, close = d < 60 && (dx - ray.x * q) ** 2 + (dy - ray.y * q) ** 2 + (dz - ray.z * q) ** 2 < (R + 6) ** 2, fresh = at_once || W.seen[b] !== now - 1; W.seen[b] = now;
      const hidden = inside ? clamp01((1.02 - W.odd[b]) / (1.02 - open)) : 1, most = hidden >= 1 ? 1e9 : 9 + 12 * (.5 - Math.sin(Math.asin(1 - 2 * hidden) / 3));   // from inside some boughs end earlier, so that the room can be seen
      for (let s = e - 1; s >= b; s--) {   // the side branches first: the bough reaches as far as something grows on it
        let g = natural[s]; if (g > 0 && W.far[s] && far <= W.odd[s] * .9 + .05) g = 0; if (g > 0 && (close || (s === b && most < 1e9))) g = Math.min(g, cut(s, eye, s === b ? most : 1e9, close));
        if (g > 0 && close) { let last = 0; for (let k = W.first[s]; k < W.first[s + 1]; k++) { const i = W.kids[k]; if (i < count && W.root[i] < g && W.root[i] > last && crown.box[i * 8 + 7] < (inside ? .5 : 1.5) && !blocked(i, eye)) last = W.root[i]; } if (s === b) for (let k = b + 1; k < e; k++) if (W.goal[k] > 0 && W.from[k] < g && W.from[k] > last) last = W.from[k]; g = last > 0 ? Math.min(g, last + 1.4 / W.len[s]) : 0; }
        const k = W.keep[s]; if (k > g) g = Math.max(g, Math.min(k, close ? cut(s, eye, 1e9, true, true) : k)); W.goal[s] = g * W.len[s] < 1.5 ? 0 : g;
      }
      if (d < R + 24) bear(b, eye, inside, close); if (d - R > level.wood) continue; const thin = d - R < Math.min(48, level.reach * .75);
      for (let s = b; s < e; s++) {
        let g = W.goal[s]; if (laid[s] > g) { const on = ray.on; ray.on = false; g = Math.max(g, Math.min(laid[s], close ? cut(s, eye, 1e9, true) : laid[s])); ray.on = on; } if (s > b && W.from[s] > W.grown[b] - .01) g = 0; const was = W.grown[s], to = fresh ? g : g > was ? Math.min(g, was + step * .8) : Math.max(g, was - step); if (to !== was) { W.grown[s] = to; W.sent[s * 4] = s > b ? to + 2 : to; changed = true; } if (to !== g) busy = true;
        if (to <= 0 || (s > b && !thin)) continue;
        let near = false; if (close || d < R + 8) { const o = s * 12, vx = C[o + 3] + C[o + 6] + C[o + 9], vy = C[o + 4] + C[o + 7] + C[o + 10], vz = C[o + 5] + C[o + 8] + C[o + 11], x = eye.x - C[o], y = eye.y - C[o + 1], z = eye.z - C[o + 2], t = Math.min(to, Math.max(0, (x * vx + y * vy + z * vz) / (vx * vx + vy * vy + vz * vz))); near = (x - vx * t) ** 2 + (y - vy * t) ** 2 + (z - vz * t) ** 2 < (s > b ? 30 : 110); }
        if (near) stemNear.a.array[n1++] = s; else stemFar.a.array[n0++] = s;
      }
    }
    if (changed) U.uGrown.value.needsUpdate = true; send(stemFar, n0); send(stemNear, n1); stemFar.m.visible = n0 > 0; stemNear.m.visible = n1 > 0; return busy;
  }
  function choose(eye, dt, some, away, jump) {
    const inView = known && view.eye.distanceToSquared(eye) < 9, F = U.uFocus.value, far = U.uFar.value; used.dt += dt; used.wait--;
    const still = !stale && used.on === inView && used.far === far && used.eye.distanceToSquared(eye) < (away > 60 ? .09 : .01) && used.z.dot(view.z) > .99995 && used.tx === view.tx && used.him.distanceToSquared(F) < .01;
    if (!jump && !stale && (used.wait > 0 || still && !used.busy)) return;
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
    let log = 0, out = 0, close = 0, near = 0, busy = false; const a = sprayList.a.array, c = twigList.a.array, open = uOpenFor(eye.y), R2 = level.twigs, r3 = reach3; if (trim(eye, far, open, inView, at_once, step, bx, bz, away)) busy = true;
    for (let k = 0; k < n; k++) {
      const i = line[k], o = i * 8, l = i * 12, d = away1[i], chance = B[o + 6], only = B[o + 7]; if (inView) while (log < 13 && logs[log].d + 2 < d) { const h = logs[log++]; if (before(-eye.x, h.y - eye.y, -eye.z, -eye.x, h.y + 12 - eye.y, -eye.z, 1.5)) lay(9); else if (found) lay(9); }
      let want = only > 1.5 ? far < chance * .9 + .05 : only > .5 ? far > chance * .9 + .05 : true;
      if (want && back > chance * .9 && B[o + 4] * bx + B[o + 5] * bz + chance * .55 < -.42) want = false;
      { const s = trees.stem[i]; if (want && s >= 0 && trees.root[i] > trees.grown[s] - .005) want = false; }   // nothing grows where the wood has not come yet
      if (want && d < 40 && blocked(i, eye)) want = false;
      if (want && inView) {
        const vx = (B[o] - eye.x) / d, vy = (B[o + 1] - eye.y) / d, vz = (B[o + 2] - eye.z) / d, face = Math.abs(vx * S[l + 8] + vy * S[l + 9] + vz * S[l + 10]);
        const front = before(S[l] - eye.x, S[l + 1] - eye.y, S[l + 2] - eye.z, S[l + 3] - eye.x, S[l + 4] - eye.y, S[l + 5] - eye.z, S[l + 6] * grow * (.4 + .6 * face)); if (front > level.layers * (hid[i] ? .85 : 1)) { want = false; hid[i] = 1; } else { hid[i] = 0; lay(d < r3 ? .95 : .6); }
      }
      const fresh = at_once || run[i] !== now - 1; run[i] = now; let q = fresh ? +want : want ? Math.min(1, keep[i] + step) : Math.max(0, keep[i] - step); keep[i] = q; if (q !== +want) busy = true; if (q <= 0) { fine[i] = 0; continue; }
      if (d < R2 && want) closer[near++] = d;
      const twigs = d < r3 * .9 || (d < r3 && fine[i] > .5) ? 1 : 0; let f = fresh ? twigs : twigs ? Math.min(1, fine[i] + step) : Math.max(0, fine[i] - step); fine[i] = f; if (f !== twigs) busy = true;
      if (f > 0 && close < NEARBY) { c[close * 2] = i; c[close++ * 2 + 1] = Math.round(q * 255) + 256 * Math.round(f * 255); } else f = 0; if (f < 1 && out < level.all) { a[out * 2] = i; a[out++ * 2 + 1] = Math.round(q * 255) + 256 * Math.round((1 - f) * 255); }
    }
    // more sprays near by than allowed: a smaller circle, from the next time on
    let r = R2; if (near > level.sprays) { let lo = 0, hi = R2; for (let k = 0; k < 9; k++) { const h = (lo + hi) / 2; let m = 0; for (let i = 0; i < near; i++) if (closer[i] < h) m++; if (m > level.sprays) hi = h; else lo = h; } r = lo; }
    if (Math.abs(r - reach3) > .4) { reach3 = at_once ? r : reach3 + (r - reach3) * .35; busy = true; if (at_once) stale = true; } used.busy = busy; send(twigList, close); sprayTwigs.visible = close > 0; send(sprayList, out);
  }
  const clampShape = x => Math.min(3, Math.max(.34, x)), smooth = x => { x = clamp01(x); return x * x * (3 - 2 * x); }, uOpenFor = y => lerp(.95, .5, smooth((y - 8) / 8));   // how many of the boughs that are not close stay, seen from inside: nearly all from the floor, half of them from the branches
  setQuality(quality);
  /** The limbs: is a branch he climbs right before the lens, or does it hide him? Then it turns into a ghost within .2 s, as a whole; young shoots draw back to their root. What he stands on stays, unless the lens looks up at him from under it. */
  const starEdge = (x, y) => { const a = Math.abs((Math.atan2(x, y) / 1.25664 + 5.5) % 1 - .5) * 1.25664; return .583 / (1.6 * Math.sin(a) + .62 * Math.sin(.62832 - a)); };   // from its middle to its outline in that direction
  const LENS = 1.6, him = [1.6, .95, .3], norm = (x, y, z) => Math.sqrt(x * x + y * y + z * z); let ghosts = 0;
  function weigh(eye, dt, jump) {
    const F = U.uFocus.value, feet = U.uFeet.value, there = F.w > 0, D = limbTex.image.data, step = jump ? 1 : dt / .18; let changed = false, list = 0;
    for (let k = 0; k < limbs.length; k++) {
      const l = limbs[k], ax = l.from[0], ay = l.from[1], az = l.from[2], ux = l.to[0] - ax, uy = l.to[1] - ay, uz = l.to[2] - az, l2 = ux * ux + uy * uy + uz * uz; let ex = eye.x - ax, ey = eye.y - ay, ez = eye.z - az, solid = 1, needles = 1, veil = 1;
      if ((ex - ux * .5) ** 2 + (ey - uy * .5) ** 2 + (ez - uz * .5) ** 2 < (Math.sqrt(l2) * .5 + 16) ** 2) {
        const t = clamp01((ex * ux + ey * uy + ez * uz) / l2), d = norm(ex - ux * t, ey - uy * t, ez - uz * t), slack = l.hides ? .25 : 0; if (d < (l.shoot ? 2.2 : LENS) + slack) solid = 0; veil = clamp01((d - .5) / 1.2);
        if (there) {
          const hx = F.x - ax, hy = feet - ay, hz = F.z - az, q = clamp01((hx * ux + hy * uy + hz * uz) / l2), side = norm(hx - ux * q, 0, hz - uz * q), under = !l.shoot && side < .8 && hy - uy * q > .1 && hy - uy * q < 1.1, held = !l.shoot && !toys.busy && side < 1.2 && hy - uy * q > -2.1 && hy - uy * q < -.9; let hits = 0;   // held: he hangs from it (not from a toy beside it)
          if (l.shoot && norm(hx - ux * q, hy + .9 - uy * q, hz - uz * q) < 1 + slack) solid = 0;   // it would go through him
          for (let i = 0; i < 3; i++) {   // from the lens to his hat, chest and feet: how closely does each line pass it?
            const vx = F.x - eye.x, vy = feet + him[i] - eye.y, vz = F.z - eye.z, a = vx * vx + vy * vy + vz * vz, b = vx * ux + vy * uy + vz * uz, c = vx * ex + vy * ey + vz * ez, f = ux * ex + uy * ey + uz * ez, den = a * l2 - b * b; let p = den > 1e-6 ? clamp01((b * f - c * l2) / den) : 0, r = clamp01((b * p + f) / l2); p = clamp01((b * r - c) / a);
            const gap = norm(ex + vx * p - ux * r, ey + vy * p - uy * r, ez + vz * p - uz * r); if (p < .97 && gap < (l.shoot ? .7 : .5) + .32 * p + slack) hits += i === 2 ? 1 : 2;
          }
          if (under ? hits > 3 && eye.y < feet - .4 : held ? false : hits > 1) solid = 0;
        }
      }
      l.hides = solid === 0; if (solid === 0) needles = 0; const was = l.solid, had = l.veil; l.solid = solid ? Math.min(1, was + step) : Math.max(0, was - step); l.veil = jump ? veil : had + (veil - had) * Math.min(1, dt * 12); if (Math.abs(l.veil - veil) < .01) l.veil = veil;
      if (l.solid !== was || l.veil !== had || jump) { const s = l.solid * l.solid * (3 - 2 * l.solid), o = k * 4; D[o] = s; D[o + 1] = l.shoot ? 2 : clamp01(l.solid * 1.6 - .6); D[o + 2] = l.veil; changed = true; } if (!l.shoot && l.solid < 1) list = list * 67 + k + 1 | 0;
    }
    // the star and its rod are one thing too
    let solid = 1; if (eye.y > 140 && eye.x * eye.x + eye.z * eye.z < 200) {
      const slack = starThere.value < 1 ? .12 : 0, near = Math.max(0, Math.abs(eye.x) - 1.1), up = Math.max(0, Math.abs(eye.y - 153.1) - 1.1); if (near * near + up * up + eye.z * eye.z < (1 + slack) ** 2 || (eye.y < 152.6 && eye.x * eye.x + eye.z * eye.z < (.9 + slack) ** 2)) solid = 0;
      if (there) for (let i = 0; i < 2; i++) {
        const vx = F.x - eye.x, vy = feet + him[i] - eye.y, vz = F.z - eye.z, p = clamp01(-(eye.x * vx + eye.z * vz) / (vx * vx + vz * vz + 1e-6)), y = eye.y + vy * p, q = -eye.z / (vz || 1e-6);
        if (p > 0 && p < (i ? .7 : .95) && y > 149.8 && y < 152.4 && norm(eye.x + vx * p, 0, eye.z + vz * p) < .12 + .25 * p + slack) solid = 0; if (q > 0 && q < .95 && norm(eye.x + vx * q, eye.y + vy * q - 153.05, 0) < starEdge(eye.x + vx * q, eye.y + vy * q - 153.05) + .24 * q + slack) solid = 0;   // the rod hides him only near the lens or right before his face, the star only with its body: a point beside him is no reason to lose the star
      }
    }
    starThere.value = solid ? Math.min(1, starThere.value + step) : Math.max(0, starThere.value - step); starPale.visible = starThere.value < 1;
    if (changed) limbTex.needsUpdate = true;
    if (list !== ghosts) { ghosts = list; const to = ghostGeo.index.array, all = pieces[1].all; let n = 0; for (const l of limbs) if (!l.shoot && l.solid < 1 && n + l.i1 - l.i0 <= to.length) for (let i = l.i0; i < l.i1; i++) to[n++] = all[i]; ghostGeo.setDrawRange(0, n); ghostGeo.index.needsUpdate = true; ghost.visible = n > 0; }
  }
  // the next branch up: a small warm light on it, for whoever climbs (from the presents on). Two spots at most in a row: it fades out here and comes up there
  const lamp = (() => { const c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32); for (const [at, a, green, blue] of [[0, 1, 205, 105], [.1, .95, 175, 65], [.2, .5, 125, 25], [.5, .17, 95, 10], [1, 0, 90, 5]]) r.addColorStop(at, `rgba(255,${green},${blue},${a})`); g.fillStyle = r; g.fillRect(0, 0, 64, 64); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
    const m = noRay(new THREE.Sprite(new THREE.SpriteMaterial({ map: t, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, opacity: 0 }))); m.name = 'NextBranch'; m.scale.setScalar(3.2); m.visible = false; m.renderOrder = 3; group.add(m); return m; })(), steps = lists.branches; const lampAt = { x: 0, y: 0, z: 0 }; let lampOn = -1, lampWait = 0;
  function showNext(dt, t) {
    const m = lamp.material; if ((lampWait -= dt) < 0) {
      lampWait = .15; let best = 1e9; lampWanted = -1; if (focus && focus.y <= 6 && Math.hypot(focus.x, focus.z) < 30) lampWanted = steps.length; /* on the floor: the trunk itself, here he begins */ else if (focus && focus.y > 6 && Math.hypot(focus.x, focus.z) < 22) for (let i = 0; i < steps.length; i++) {
        const b = steps[i], up = b[1] + .5 - focus.y; if (up < 1.2 || up > 5.2) continue; const len = b[6], q = Math.min(.62 * len, Math.max(2.2, (focus.x - b[0]) * b[3] + (focus.z - b[2]) * b[5])), d = Math.hypot(b[0] + b[3] * q - focus.x, b[2] + b[5] * q - focus.z), cost = d + up * 2.2 - (i === lampOn ? 1 : 0); if (d < 13 && cost < best) { best = cost; lampWanted = i; lampQ = q; }
      }
    }
    if (lampOn !== lampWanted) { m.opacity -= dt * 5; if (m.opacity <= 0) { m.opacity = 0; lampOn = lampWanted; if (lampOn >= 0 && lampOn < steps.length) { const b = steps[lampOn]; lamp.position.set(b[0] + b[3] * lampQ, b[1] + b[4] * lampQ + 1.2, b[2] + b[5] * lampQ); } } }
    else if (lampOn >= 0) m.opacity += (.8 + .2 * Math.sin(t * 2.6) - m.opacity) * Math.min(1, dt * 4);
    if (bender && lampOn >= 0 && lampOn < steps.length) { const b = steps[lampOn], a = bender.at(lampOn + 1, lampQ, lampAt); lamp.position.set(b[0] + b[3] * lampQ + a.x, b[1] + b[4] * lampQ + 1.2 + a.y, b[2] + b[5] * lampQ + a.z); } // it sinks with its branch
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
    if (bender) bend(dt); choose(eye, dt, some, away, jump); showNext(dt, t); first = false; farBulbs.visible = some; climbed.visible = bare && pieces[1].any !== false; weigh(eye, dt, jump); pieces[0].reach2 = bare ? Math.min(60, level.reach) : 0;
    if (!lit) { const w = .5 + .5 * Math.cos(t * Math.PI * 2 / 7); U.uLit.value.set(.42 + .58 * w, 1 - .58 * w); } else U.uLit.value.set(lit.x, lit.y);   // the garland's own rhythm, unless somebody sets it
    const inView = known && view.eye.distanceToSquared(eye) < 9, turned = inView !== cone.on || (inView && (view.z.x * cone.dx + view.z.y * cone.dy + view.z.z * cone.dz < .994 || view.x.dot(cone.right) < .994 || Math.abs(view.tx - cone.tx) + Math.abs(view.ty - cone.ty) > .01)), near_ = moved || eye.distanceToSquared(seen) > 1;
    if (near_ || turned) {
      const wide = Math.atan(Math.hypot(view.tx, view.ty)) + .21; cone.on = inView; cone.x = eye.x; cone.y = eye.y; cone.z = eye.z; cone.dx = view.z.x; cone.dy = view.z.y; cone.dz = view.z.z; cone.cos = Math.cos(wide); cone.sin = Math.sin(wide); cone.bx = eye.x / Math.max(away, .01); cone.bz = eye.z / Math.max(away, .01); cone.back = known && away > 62; cone.right.copy(view.x); cone.up.copy(view.y); cone.tx = view.tx; cone.ty = view.ty; cone.wx = 1 / Math.sqrt(1 + view.tx * view.tx); cone.wy = 1 / Math.sqrt(1 + view.ty * view.ty);
      moved = false; seen.copy(eye); if (near_) fillNear(eye); for (const p of pieces) p.sort(eye); fibres.visible = pieces[2].any; tinsel(eye); const reach = away < 50 ? level.reach : 1e9; for (const m of many) m.sort(eye, level.fine, some, reach); tufts.sort(eye, Math.min(level.fine, 11), true, level.reach); if (away > level.trim) for (const m of tufts.meshes) m.visible = false; cones.sort(eye, level.fine, true, reach); star.visible = !cone.hides(0, 155, 0, 20, 1e9); { const { fine, far } = star.geometry.userData, [a, n] = eye.distanceToSquared(star.position) < 1600 ? fine : far; star.geometry.setDrawRange(a, n); }
      foilMesh.visible = level.foil > 0 && away < level.foil + 14; if (away < 60) showFaces(eye.y - 24, eye.y + 24); else faces.visible = false;
    }
    // the star
    to.copy(eye).sub(star.position); const d = to.length(), times = Math.min(3.8, Math.max(1, d / 32)), farther = clamp01((times - 1) / .5), flat = Math.hypot(to.x, to.z); turn.identity();
    if (farther > 0 && flat > 1) { turn.setFromAxisAngle(Y, Math.atan2(to.x, to.z)); tilt.setFromAxisAngle(X, Math.max(0, Math.min(Math.atan2(-to.y, flat), 1.08))); turn.multiply(tilt); }
    star.quaternion.identity().slerp(turn, farther); star.scale.setScalar(times); star.position.set(0, 151.65, 0).add(to.set(0, 1.35 * times, 0).applyQuaternion(star.quaternion)); starLit.value = Math.max(group.userData.starLevel, .5 * farther);
  }
  /** the tinsel of room.glb gets a second shape for whoever stands on it: world.js calls this once with the instanced mesh */
  let foilNear = null, foilFar = null; function setTinsel(far) {
    const foil = mats.get('Tree_Tinsel'); patch(foil, U, 'tinsel', { exact: '1.', head: TINSEL.head, vertex: [['begin_vertex', '@\n' + TINSEL.vertex], ONLY], fragmentHead: TINSEL.fragmentHead, fragment: [['color_fragment', TINSEL.color], ['metalnessmap_fragment', TINSEL.metal], ['emissivemap_fragment', '@\n' + TINSEL.glow], ['opaque_fragment', TINSEL.silver + '\n@']] });
    const list = Trim.tinselPieces(far), tufts_ = []; for (let i = 0; i < far.count; i++) { const m = M(); far.getMatrixAt(i, m); tufts_.push([m, V().setFromMatrixPosition(m)]); }
    { const all = new THREE.InstancedMesh(far.geometry, far.material, far.count); all.instanceMatrix.copy(far.instanceMatrix); all.name = 'Tinsel_rays'; all.visible = false; far.parent.add(all); far.userData.noRay = true; }   // letters hang on all of it, what is drawn changes with the view
    far.frustumCulled = false; far.onBeforeShadow = () => { far.count = tufts_.length; }; far.onAfterShadow = () => { far.count = far.userData.shown; }; far.userData.shown = far.count; far.userData.tufts = tufts_; foilFar = far;
    foilNear = noRay(new THREE.InstancedMesh(Trim.growTinsel(level.flat ? 80 : 150), foil, list.length)); foilNear.name = 'TinselNear'; foilNear.frustumCulled = false; foilNear.count = 0; foilNear.userData.list = list; foilNear.userData.at = list.map(m => V().setFromMatrixPosition(m)); group.add(foilNear);
    Trim.partTinsel(far.geometry); const m = far.material, was = m.onBeforeCompile; m.onBeforeCompile = (s, r) => { was?.call(m, s, r); s.uniforms.uEye = U.uEye; s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nattribute vec3 aMid, aWide; uniform vec3 uEye; varying float vSlim; ' + Trim.NEAR_TINSEL).replace('#include <begin_vertex>', '#include <begin_vertex>\n#ifdef USE_INSTANCING\n{ vec3 a_ = aMid * vec3(.0, 1., .0); vSlim = 1. - smoothstep(15., 34., distance((modelMatrix * instanceMatrix * vec4(a_, 1.)).xyz, uEye)); transformed -= aWide * .64 * vSlim; transformed = mix(a_, transformed, far_((modelMatrix * instanceMatrix * vec4(a_, 1.)).xyz)); }\n#endif'); s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying float vSlim;').replace('#include <opaque_fragment>', 'outgoingLight = mix(outgoingLight, dot(outgoingLight, vec3(.3, .59, .11)) * vec3(.90, 1.02, 1.17), .74 * vSlim);\n#include <opaque_fragment>'); }; const key = m.customProgramCacheKey?.bind(m); m.customProgramCacheKey = () => (key ? key() : '') + 'near'; m.needsUpdate = true; moved = true;
  }
  function tinsel(eye) { if (!foilNear) return; const { list, at } = foilNear.userData; let n = 0; for (let i = 0; i < list.length; i++) { const p = at[i]; if (p.distanceToSquared(eye) > Trim.TINSEL_REACH ** 2 || cone.hides(p.x, p.y, p.z, 2, 6)) continue; foilNear.setMatrixAt(n++, list[i]); } foilNear.count = n; foilNear.visible = n > 0; if (n) foilNear.instanceMatrix.needsUpdate = true;
    let a = 0, b = foilFar.userData.tufts.length; for (const [m, p] of foilFar.userData.tufts) foilFar.setMatrixAt(p.distanceToSquared(eye) < 36 || cone.hides(p.x, p.y, p.z, 4.4, 1e9) ? --b : a++, m);   // what is not seen stands at the end of the list: only the shadow wants it
    foilFar.count = foilFar.userData.shown = a; foilFar.visible = a > 0; foilFar.instanceMatrix.needsUpdate = true;
  }
  const thickAt = (b, t) => lerp(.52, .3, (t / b[6]) ** 2), hold = (x, y, z, up) => {   // a bulb of the garland: the branch or the bough under it
    for (let k = 0; k < lists.branches.length; k++) { const b = lists.branches[k], t = Math.min(b[6], Math.max(0, (x - b[0]) * b[3] + (y - b[1]) * b[4] + (z - b[2]) * b[5])), d = Math.hypot(x - b[0] - b[3] * t, y - b[1] - b[4] * t, z - b[2] - b[5] * t); if (d < 1.75) return [0, 0, k + 1, d - thickAt(b, t)]; }
    return [...hangsOn(x, y - .5, z), 0, .5];
  };
  // ---- branches that give way (limbs.js): what they do is written into two small textures, only what has changed
  let bender = null, ran = 0, puffs = 0, bentHard = 0, bentAll = 0; const bentNow = new Uint8Array(lists.branches.length + trees.n);
  function bend(dt) {
    const L = bender, runs = L.steps !== ran, D = limbTex.image.data, G = trees.sent; ran = L.steps; let hard = false, soft = false;
    for (let j = 0; j < L.fresh; j++) {
      const i = L.news[j], x = L.x[i], y = L.y[i], z = L.z[i], now = x !== 0 || y !== 0 || z !== 0 ? 1 : 0; L.told[i] = 0; bentAll += now - bentNow[i]; if (i < L.hard) bentHard += now - bentNow[i]; bentNow[i] = now;
      if (i < L.hard) { const o = (256 + i) * 4, q = 1 / L.len[i], l = limbs[i], r = l.rest ??= l.to.slice(); D[o] = x * q; D[o + 1] = y * q; D[o + 2] = z * q; D[o + 3] = L.shake[i] * BEND.tremble * (L.calm ? .4 : 1); l.to[0] = r[0] + x; l.to[1] = r[1] + y; l.to[2] = r[2] + z; hard = true; }
      else for (let b = i - L.hard, s = b; s < trees.next[b]; s++) { const f = s > b ? trees.from[s] ** 2 : 1, o = s * 4; G[o + 1] = x * f; G[o + 2] = y * f; G[o + 3] = z * f; soft = true; }
    }
    L.fresh = 0; if (hard) limbTex.needsUpdate = true; if (soft) U.uGrown.value.needsUpdate = true; U.uMoves.value = bentAll + L.n === 0 ? 0 : runs ? 2 : 1;
    if (focus && runs) U.uStir.value.set(focus.x, focus.y + .9, focus.z, L.rustle); else U.uStir.value.w = 0;
    if (L.grip - 1 !== held) { held = L.grip - 1; stale = true; } if (held >= 0) { const h = L.hand, d = (U.uEye.value.x - h.x) * L.gripX + (U.uEye.value.z - h.z) * L.gripZ, was = seen_; seen_ = d > (was ? .4 : 1.2); if (was !== seen_) stale = true; } { const u = U.uGrip.value, h = L.hand; if (h && L.grip) { u.x = h.x; u.y = h.y; u.z = h.z; U.uSide.value.set(L.gripX, L.gripZ); } u.w = L.grip ? Math.min(1, u.w + dt / .16) : Math.max(0, u.w - dt / .3); }
    { const h = L.him, o = L.blows && h.on; if (o || U.uGust.value.w) { U.uGust.value.set(L.ux, L.uy, L.uz, o ? 1 : 0); U.uStir.value.x = h.x; U.uStir.value.y = h.y; U.uStir.value.z = h.z; } }
    const f = flakes.material.uniforms, p = L.puff; if (p.n !== puffs) { puffs = p.n; const i = p.k - 1; L.at(p.k, p.out, gone); f.uFrom.value.set(L.rx[i] + L.ax[i] * p.out + gone.x, L.ry[i] + L.ay[i] * p.out + gone.y + .5, L.rz[i] + L.az[i] * p.out + gone.z); f.uAlong.value.set(L.ax[i], L.ay[i], L.az[i]); f.uAge.value = 0; f.uPower.value = .3 + .7 * p.strength; } f.uAge.value += dt; flakes.visible = f.uAge.value < 2;
  }
  // a little snow falls from the cotton when he lands: grains that only the shader moves; there for two seconds
  const flakes = (() => {
    const n = 64, a = new Float32Array(n * 3), r = mulberry(31), g = new THREE.BufferGeometry(); for (let i = 0; i < n * 3; i++) a[i] = r(); g.setAttribute('position', new THREE.BufferAttribute(a, 3)); const tall = new THREE.Vector2();
    const m = noRay(new THREE.Points(g, new THREE.ShaderMaterial({ transparent: true, depthWrite: false, uniforms: { uFrom: { value: V() }, uAlong: { value: V() }, uAge: { value: 9 }, uPower: { value: 0 }, uTall: { value: 400 }, uLit: U.uLit },
      vertexShader: `uniform vec3 uFrom, uAlong; uniform float uAge, uPower, uTall; varying float vA; void main() { vec3 s = position; float t = max(0., uAge - s.z * .22), wide = 1. - exp(-t * 2.2), a = fract(s.x * 7.3) * 6.283, along = s.y * 2. - 1.; vec3 side = vec3(-uAlong.z, 0., uAlong.x);
        vec3 p = uFrom + uAlong * along * (1.0 + .6 * wide) + side * cos(a) * (.4 + .75 * wide * s.x) + vec3(0., .12 + .35 * sin(a) * wide, 0.); p.y -= t * (.35 + 1.1 * s.x) + .5 * t * t * s.z; p += side * sin(t * 4. + a) * .07 * t;
        vec4 v = viewMatrix * vec4(p, 1.); gl_Position = projectionMatrix * v; gl_PointSize = clamp(uTall * projectionMatrix[1][1] * (.035 + .055 * s.x * s.x) / max(-v.z, .2), 1., 12.); vA = smoothstep(0., .08, t) * (1. - smoothstep(.7, 1.7, t)) * smoothstep(.7, 1.8, -v.z) * step(fract(s.z * 13.7), uPower); }`,
      fragmentShader: `uniform vec2 uLit; varying float vA; void main() { float d = length(gl_PointCoord - .5) * 2.; gl_FragColor = vec4(vec3(.80, .78, .80) * (.55 + .25 * (uLit.x + uLit.y)), vA * .8 * (1. - smoothstep(.35, 1., d))); if (gl_FragColor.a < .01) discard;
        #include <colorspace_fragment>
      }` }))); m.name = 'SnowDust'; m.frustumCulled = false; m.renderOrder = 20; m.visible = false; m.onBeforeRender = q => { m.material.uniforms.uTall.value = q.getDrawingBufferSize(tall).y / 2; }; group.add(m); return m;
  })();
  const gone = { x: 0, y: 0, z: 0 }, on_ = { k: 0, out: 0 }, NONE = { x: 0, y: 0, z: 0 }, none = into => { into.x = into.y = into.z = 0; return into; };
  /** On which branch does something lie or hang there (its place at rest)? -> { k, out } as in limbs.js; k 0: on none. The answer is used again by the next question. */
  function where(x, y, z) {
    on_.k = on_.out = 0; let best = 1.2; for (let i = 0; i < lists.branches.length; i++) { const b = lists.branches[i], up = y - b[1]; if (up > 6 || up < -6) continue; const t = (x - b[0]) * b[3] + up * b[4] + (z - b[2]) * b[5], q = Math.min(b[6] + 1.2, Math.max(0, t)), d = Math.hypot(x - b[0] - b[3] * q, up - b[4] * q, z - b[2] - b[5] * q); if (d < best) { best = d; on_.k = i + 1; on_.out = q; } } if (on_.k) return on_;
    for (let i = 0; i < hung.length; i++) { const e = hung[i][0].elements; if (Math.hypot(x - e[12], y - e[13], z - e[14]) < 1.7) { const b = lists.branches[hung[i][1] - 1]; if (!b) continue; on_.k = hung[i][1]; on_.out = (e[12] - b[0]) * b[3] + (e[14] - b[2]) * b[5]; return on_; } }
    for (const m of many) for (let i = 0; i < m.list.length; i++) { const e = m.list[i].elements, r = Math.hypot(e[4], e[5], e[6]), dx = x - e[12] + e[4] * 1.2, dy = y - e[13] + e[5] * 1.2, dz = z - e[14] + e[6] * 1.2; if (dx * dx + dy * dy + dz * dz < (r * 1.6 + .1) ** 2 && m.hang[i][0]) { on_.k = -m.hang[i][0]; on_.out = m.hang[i][1]; return on_; } }
    return onWood(x, y, z);
  }
  /** how thick the wood of a soft bough is there: as in its shader */
  const woodAt = (s, t) => { const d = U.uStems.value.image.data, o = s * 16; return lerp(d[o + 3], d[o + 7], Math.min(1, t / d[o + 11]) ** .8); }, spot = { x: 0, y: 0, z: 0, dx: 0, dz: 0, rest: 0, steep: 0 };
  /** Does it lie on the wood of a soft bough (its place at rest)? */
  function onWood(x, y, z) {
    const W = trees, C = W.curve, B = W.box, off = (s, t) => { const o = s * 12; return Math.hypot(C[o] + t * (C[o + 3] + t * (C[o + 6] + t * C[o + 9])) - x, C[o + 1] + t * (C[o + 4] + t * (C[o + 7] + t * C[o + 10])) - y, C[o + 2] + t * (C[o + 5] + t * (C[o + 8] + t * C[o + 11])) - z); };
    for (let s = 0; s < W.n; s = W.next[s]) {
      const c = s * 4; if (W.far[s] === 1 || (x - B[c]) ** 2 + (y - B[c + 1]) ** 2 + (z - B[c + 2]) ** 2 > (B[c + 3] + 1) ** 2) continue; let t = 0, best = 1.5; for (let i = 0; i <= 24; i++) { const d = off(s, i / 24); if (d < best) { best = d; t = i / 24; } } if (best >= 1.5) continue;
      for (let h = 1 / 48; h > 1e-4; h /= 2) { const a = off(s, t - h), b = off(s, t + h); if (a < best) { best = a; t -= h; } else if (b < best) { best = b; t += h; } } if (t * W.len[s] > 1.8 && t <= W.end[s] && Math.abs(best - woodAt(s, t)) < .1) { on_.k = -s - 1; on_.out = t; return on_; }
    }
    return on_;
  }
  /** The wood of the soft boughs he can reach (rays() goes through it), for the letters: the first that this ray meets before `max` -> an answer like that of cast(), or null */
  const past_ = (s, t, o, d) => { bender.place(-s - 1, t, spot); const x = spot.x - o.x, y = spot.y - o.y, z = spot.z - o.z, a = x * d.x + y * d.y + z * d.z; spot.along = a; return a < .3 ? 9 : Math.sqrt(Math.max(0, x * x + y * y + z * z - a * a)); };   // how far from the ray
  const about = new Int32Array(64), was_ = V(1e9, 0, 0), saw_ = V(); let abouts = 0;
  function castWood(o, d, max) {
    const L = bender, W = trees, H = L?.him; if (!L) return null; let best = max, bs = -1, bt = 0;
    if ((H.x - was_.x) ** 2 + (H.y - was_.y) ** 2 + (H.z - was_.z) ** 2 + (o.x - saw_.x) ** 2 + (o.y - saw_.y) ** 2 + (o.z - saw_.z) ** 2 > .06) {   // the boughs near him and those between him and the lens
      abouts = 0; was_.set(H.x, H.y, H.z); saw_.copy(o); const ex = o.x - H.x, ey = o.y - H.y, ez = o.z - H.z, e = ex * ex + ey * ey + ez * ez || 1, off = (x, y, z) => { x -= H.x; y -= H.y; z -= H.z; const t = Math.min(1, Math.max(0, (x * ex + y * ey + z * ez) / e)); return Math.hypot(x - ex * t, y - ey * t, z - ez * t); };
      for (let s = 0; s < W.n && abouts < 64; s = W.next[s]) { const b = s * 4; if (W.far[s] !== 1 && W.grown[s] > 0 && off(W.box[b], W.box[b + 1], W.box[b + 2]) < W.box[b + 3] + 4) for (let i = 1, n = Math.ceil(W.len[s] / 1.5); i <= n; i++) { L.place(-s - 1, i / n, spot); if (off(spot.x, spot.y, spot.z) < 4.7) { about[abouts++] = s; break; } } }   // far 1: not drawn from here
    }
    for (let j = 0; j < abouts; j++) {
      const s = about[j], to = W.grown[s] * .93, from = 2 / W.len[s]; if (to <= from) continue; const n = Math.ceil((to - from) * W.len[s] / .7); let t = 0, near = 9; for (let i = 0; i <= n; i++) { const q = from + (to - from) * i / n, m = past_(s, q, o, d); if (m < near) { near = m; t = q; } } if (near > .8) continue;
      for (let h = (to - from) / n / 2; h > 1e-4; h /= 2) { const a = past_(s, Math.max(from, t - h), o, d), b = past_(s, Math.min(to, t + h), o, d); if (a < near) { near = a; t = Math.max(from, t - h); } else if (b < near) { near = b; t = Math.min(to, t + h); } }
      const r = woodAt(s, t); if (near > r + .12) continue; /* a thumb is not that exact, and beside an edge he would put it behind this wood */ past_(s, t, o, d); const a = spot.along - Math.sqrt(Math.max(0, r * r - near * near)); if (a < best) { best = a; bs = s; bt = t; }
    }
    if (bs < 0) return null; past_(bs, bt, o, d); if ((spot.x - H.x) ** 2 + (spot.y - H.y) ** 2 + (spot.z - H.z) ** 2 > 14.5) return null; /* he could not open it there from where he stands: as before, the ray goes through */ const r = woodAt(bs, bt), l = Math.hypot(1, spot.steep), a = answers[turn_ = (turn_ + 1) & 7], k = (d.x * spot.dx + d.z * spot.dz) / l; a.normal.set(-d.x + spot.dx * k, -d.y, -d.z + spot.dz * k).normalize(); a.point.set(spot.x, spot.y, spot.z).addScaledVector(a.normal, r); a.distance = best; L.at(-bs - 1, bt, a.gone); return a;   // the side of it that looks at the lens
  }
  /** A letter lies there (k 0: not any more): its bough does not draw back from it, unless it comes before the lens */
  function rests(id, k, out) {
    const w = laidBy.get(id), s = k < 0 ? -k - 1 : -1; if (w ? w.s === s && Math.abs(w.out - out) < .02 : s < 0) return; if (s < 0) laidBy.delete(id); else if (w) { w.s = s; w.out = out; } else laidBy.set(id, { s, out }); laid.fill(0); stale = true;
    for (const a of laidBy.values()) { const b = bender ? bender.own[bender.hard + a.s] - bender.hard : a.s, far = (s, t) => { laid[s] = Math.max(laid[s], Math.min(trees.end[s], t + 1.2 / trees.len[s])); }; far(a.s, a.out); if (b !== a.s) far(b, trees.from[a.s]); }
  }
  /** By how much that place has moved just now -> into.x .y .z */
  const shift = (k, out, into, lee) => bender && k ? bender.at(k, out, into, lee) : none(into);
  /** A ray against what is drawn. rays() knows the branches only at rest; one that has sunk under him is looked for where it is now. The answer's `gone` leads back: its place at rest is point - gone. */
  const answers = Array.from({ length: 8 }, () => ({ point: V(), normal: V(), distance: 0, gone: { x: 0, y: 0, z: 0 } })), from_ = V(); let turn_ = 0;
  const keep_ = (h, g) => { const a = answers[turn_ = (turn_ + 1) & 7]; a.point.copy(h.point); a.point.x += g.x; a.point.y += g.y; a.point.z += g.z; a.normal.copy(h.normal); a.distance = h.distance; a.gone.x = g.x; a.gone.y = g.y; a.gone.z = g.z; return a; };
  function cast(rays, o, d, max) {
    let h = rays(o, d, max); const L = bender; if (!L || !bentHard) return h; let past = 0;
    while (h) { const w = where(h.point.x, h.point.y, h.point.z); if (w.k <= 0 || !bentNow[w.k - 1]) break; past += h.distance + .08; h = past < max ? rays(from_.copy(o).addScaledVector(d, past), d, max - past) : null; }   // the branch is not there any more: go on behind it
    let best = null; if (h) { best = keep_(h, NONE); best.distance += past; }
    for (let i = 0; i < L.hard; i++) {
      if (!bentNow[i]) continue; const l = limbs[i], ux = l.to[0] - l.from[0], uy = l.to[1] - l.from[1], uz = l.to[2] - l.from[2], wx = o.x - l.from[0], wy = o.y - l.from[1], wz = o.z - l.from[2], a = ux * ux + uy * uy + uz * uz, b = ux * d.x + uy * d.y + uz * d.z, c = ux * wx + uy * wy + uz * wz, e = d.x * wx + d.y * wy + d.z * wz, den = a - b * b;
      let t = Math.min(1.08, Math.max(0, den > 1e-5 ? (c - b * e) / den : c / a)); const s = Math.min(max, Math.max(0, b * t - e)); t = Math.min(1.08, Math.max(0, (c + b * s) / a)); if (Math.hypot(wx + d.x * s - ux * t, wy + d.y * s - uy * t, wz + d.z * s - uz * t) > 2.6) continue;
      for (let k = 0, q = t * L.len[i]; k < 2; k++) { L.at(i + 1, q, gone); const g = rays(from_.set(o.x - gone.x, o.y - gone.y, o.z - gone.z), d, max); if (!g) break; const w = where(g.point.x, g.point.y, g.point.z); if (w.k !== i + 1) break; if (k || Math.abs(w.out - q) < .15) { if (!best || g.distance < best.distance) best = keep_(g, gone); break; } q = w.out; }
    }
    return best;
  }
  /** Once, with player.js's hard shapes: from now on the branches give way. -> what the player and the toys talk to (limbs.js) */
  const give = solids => { bender = new Limbs(solids, lists.branches, trees); bender.calm = !!globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches; return bender; };
  Object.assign(group.userData, { toys, setTinsel, hang: { uniforms: U, glsl: HEADS.slice(0, HEADS.indexOf('/** one value')), on: hold, give, where, shift, cast, castWood, rests, get limbs() { return bender; } }, starLevel: .3, setFocus, setShake: x => { U.uShake.value = x; },
    /** brightness of the two strings (0..1), for the light on the needles and the boughs' bulbs; null = the tree's own slow rhythm */
    setLit: (a, b) => { if (a == null) lit = null; else (lit ??= new THREE.Vector2()).set(a, b); }, uniforms: U, twigs: { near: cards.reduce((n, s) => n + s.n, 0), sprays: crown.n } });
  update(0, 0, new THREE.Vector3(100, 60, 100)); group.userData.grow = Math.round(performance.now() - began);   // ms
  return { group, update, setQuality };
}
