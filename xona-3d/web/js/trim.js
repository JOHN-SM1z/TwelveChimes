// What lies, hangs and glows on the fir, made to be seen from half a metre: cotton wool with fibres, the sawn top, the star of pressed glass, the young shoots at the ends of the branches, tinsel of real foil.
// Shapes from numbers (nothing to download but one picture of fibres) and the pieces of shader that belong to them. tree.js puts them into the tree, world.js the tinsel.
import * as THREE from 'three';

const lerp = (a, b, t) => a + (b - a) * t, clamp01 = x => Math.min(1, Math.max(0, x)), smooth = (a, b, x) => { x = clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); };
const random = a => () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const hash = (x, y) => { let h = Math.imul(x, 374761393) + Math.imul(y, 668265263) | 0; h = Math.imul(h ^ h >>> 13, 1274126177); return ((h ^ h >>> 16) >>> 0) / 4294967296; };
/** soft clouds, 0..1 */
const cloud = (x, y) => { const i = Math.floor(x), j = Math.floor(y), u = smooth(0, 1, x - i), v = smooth(0, 1, y - j); return lerp(lerp(hash(i, j), hash(i + 1, j), u), lerp(hash(i, j + 1), hash(i + 1, j + 1), u), v); };
const puffs = (x, y) => cloud(x, y) * .62 + cloud(x * 2.3 + 7, y * 2.3 + 3) * .38;

// ---------------------------------------------------------------- cotton wool
// The colour of a corner says what it is: red = light that gets there, green = how far from the torn edge (1: well inside), blue = 0 cotton, .5 a fallen needle, 1 sawn wood, alpha = how long the loose fibres are
/** a bent sheet of cols x rows; at(i, k) -> [x, y, z, u, v, light, inside, fibres]; round: the last column is the first one */
function skin(build, cols, rows, round, at) {
  const P = [], first = build.count, W = rows + 1, get = (i, k) => P[(round ? (i + cols) % cols : Math.min(cols, Math.max(0, i))) * W + Math.min(rows, Math.max(0, k))], a = new THREE.Vector3(), b = new THREE.Vector3();
  for (let i = 0; i <= cols; i++) for (let k = 0; k <= rows; k++) P.push(at(i, k));
  for (let i = 0; i <= cols; i++) for (let k = 0; k <= rows; k++) {
    const p = P[i * W + k], l = get(i - 1, k), r = get(i + 1, k), d = get(i, k - 1), u = get(i, k + 1); a.set(r[0] - l[0], r[1] - l[1], r[2] - l[2]); b.set(u[0] - d[0], u[1] - d[1], u[2] - d[2]); a.cross(b); if (a.lengthSq() < 1e-10) a.set(0, 1, 0); a.normalize();
    build.add(p[0], p[1], p[2], a.x, a.y, a.z, p[3], p[4], [p[5], p[6], 0, p[7]]);
  }
  for (let i = 0; i < cols; i++) for (let k = 0; k < rows; k++) { const q = first + i * W + k, s = q + W; build.i.push(q, s, q + 1, q + 1, s, s + 1); }
}
/** a few needles that have fallen on it */
function fallen(build, seed, n, place) {
  const r = random(seed); for (let k = 0; k < n; k++) { const [x, y, z] = place(r), a = r() * 6.28, l = .2 + r() * .16, dx = Math.cos(a), dz = Math.sin(a), w = .016, tilt = (r() - .4) * .1, q = build.count, c = [.6 + r() * .4, 1, .5, 0];
    build.add(x - dx * l, y, z - dz * l, 0, 1, 0, 0, 0, c); build.add(x - dz * w, y + .022, z + dx * w, 0, 1, 0, 0, 0, c); build.add(x + dz * w, y + .022, z - dx * w, 0, 1, 0, 0, 0, c); build.add(x + dx * l, y + tilt + .02, z + dz * l, 0, 1, 0, 0, 0, c); build.i.push(q, q + 1, q + 2, q + 1, q + 3, q + 2); }
}
/** Round the foot of the trunk: he walks over it, so it is thin where he can stand; thick against the bark, a soft round rim. */
export function growFoot(build) {
  const cols = 76, top = [[2.2, .6], [2.55, .4], [2.95, .2], [3.45, .1]], rows = 13;
  const edge = a => 5 + 1.75 * puffs(Math.cos(a) * 1.5 + 5, Math.sin(a) * 1.5 + 5) + .4 * cloud(Math.cos(a) * 5 + 20, Math.sin(a) * 5 + 9), high = (x, z) => .05 + .1 * puffs(x * .8 + 30, z * .8 + 30);
  skin(build, cols, rows, true, (i, k) => {
    const a = i / cols * Math.PI * 2, c = Math.cos(a), s = Math.sin(a), E = edge(a), rim = .09 + .06 * cloud(c * 3 + 40, s * 3); let r, y, light = 1;
    if (k < 4) { r = top[k][0]; y = top[k][1] * (.7 + .6 * cloud(c * 3 + 3, s * 3 + 8)) + high(c * r, s * r) * k / 4; light = [.35, .55, .8, .95][k]; }
    else if (k < 10) { r = lerp(3.45, E - rim * 1.5, (k - 3) / 6); y = high(c * r, s * r) + rim * .9 * smooth(3, 9, k); }
    else { const t = (k - 9) / 4 * 1.75; r = E - rim * 1.5 + Math.sin(Math.min(t, 1.57)) * rim * 1.5 - Math.max(0, t - 1.57) * .1; y = lerp(high(c * (E - rim), s * (E - rim)) + rim * .9, -.03, 1 - Math.cos(Math.min(t, 1.57))); light = [.95, .8, .6, .4][k - 10]; }
    return [c * r, y, s * r, c * (r + Math.max(0, k - 9) * .04), s * (r + Math.max(0, k - 9) * .04), light, clamp01((E + .02 - r) / .55 + .12), k < 1 ? 0 : lerp(.55, 1, smooth(3, 9, k))];
  });
  fallen(build, 5, 34, r => { const a = r() * 6.28, q = 3.2 + r() * 2.2, x = Math.cos(a) * q, z = Math.sin(a) * q; return [x, high(x, z) + .05, z]; });
}
export const TOP = 150, BARE = -.82;   // height of the cut; the middle of the side where the cut wood shows (radians, atan2(z, x))
/** The sawn top: the cut with its rings, and a cap of cotton wool, tucked round the socket of the star, hanging over the bark in uneven lobes; on one side it does not reach the rim. */
export function growCap(build, bark) {   // bark: radius of the trunk's upper end at an angle
  const wood = [1, 1, 1, 0], n = 40, first = build.count; build.add(0, TOP, 0, 0, 1, 0, 0, 0, wood); for (let i = 0; i <= n; i++) { const a = -i / n * Math.PI * 2, r = bark(a) - .015; build.add(Math.cos(a) * r, TOP, Math.sin(a) * r, 0, 1, 0, 0, 0, wood); if (i) build.i.push(first, first + i, first + i + 1); }
  const cols = 60, rows = 15, away = a => Math.abs(((a - BARE) % 6.2832 + 9.4248) % 6.2832 - 3.1416), lumps = (x, z) => .035 + .2 * puffs(x * 1.25 + 20, z * 1.25 + 60) ** 1.4 + .16 * Math.exp(-(x * x + z * z) * 5);
  skin(build, cols, rows, true, (i, k) => {
    const a = i / cols * Math.PI * 2, c = Math.cos(a), s = Math.sin(a), on = smooth(.5, .95, away(a) + (cloud(c * 4 + 3, s * 4) - .5) * .5), E = lerp(.7 + .5 * cloud(c * 2.6 + 9, s * 2.6), 1.97 + .24 * cloud(c * 2 + 9, s * 2 + 2), on), over = smooth(1.72, 1.95, E), hang = over * (.28 + .75 * cloud(c * 2.6 + 40, s * 2.6 + 4) ** 1.3 + .14 * cloud(c * 8, s * 8 + 5)), thick = .13;
    const inner = E - thick, yTop = lumps(c * inner, s * inner) + .03; let r, y, light = 1, run = 0;
    if (k < 8) { r = lerp(.07, inner, k / 7); y = lumps(c * r, s * r) + .03 * smooth(4, 7, k); light = lerp(.45, 1, smooth(.1, .62, r)); }
    else if (k < 11) { const t = (k - 7) / 3 * Math.PI / 2; r = inner + Math.sin(t) * thick; y = yTop - (1 - Math.cos(t)) * lerp(yTop + .01, .14, over); light = lerp(lerp(1, .45, (k - 7) / 3), 1, over); run = (k - 7) * .07; }
    else if (k < 14) { const t = (k - 10) / 3; r = E + over * (.05 * Math.sin(t * 3.1) - .1 * t * t); y = lerp(yTop - lerp(yTop + .01, .14, over), -hang, over * t); light = lerp(1, .62, t * over) * lerp(.45, 1, over); run = .21 + hang * t; }
    else { const t = k - 13; r = lerp(E, bark(a) - .06, over * t / 2); y = lerp(-.01, -hang + (t === 1 ? -.03 : .12), over); light = t === 1 ? .42 : .25; run = .25 + hang + t * .12; }
    return [c * r, TOP + y, s * r, c * (Math.min(r, inner) + run) + 11, s * (Math.min(r, inner) + run) + 3, light, lerp(clamp01((E - r) / .4 + .1), 1, over), k ? 1 : 0];
  });
  fallen(build, 11, 9, r => { const a = r() * 6.28, q = .5 + r() * 1.1, x = Math.cos(a) * q, z = Math.sin(a) * q; return [x, TOP + (away(a) > .8 ? lumps(x, z) + .045 : .012), z]; });
}
/** Cotton wool on a branch he climbs, pulled into thick pads with gaps; its top is where his boots are. put(x, y, z): a place beside, above, along the branch. R: this branch's own random numbers */
export function growPads(build, put, { len, end, rad, R }) {
  for (let z0 = R(1.2, 2); z0 < end - .6;) {
    const z1 = Math.min(z0 + R(1.6, 3.6), end), n = R(0, 100); if (z1 - z0 < .9) break; const cols = Math.max(7, Math.ceil((z1 - z0) * 2.7)), rows = 7;
    skin(build, cols, rows, false, (i, k) => {
      const u = .5 - .5 * Math.cos(i / cols * Math.PI), z = lerp(z0, z1, u), near = Math.min(z - z0, z1 - z), ends = Math.sqrt(1 - (1 - clamp01(near / .55)) ** 2), r = lerp(rad + .02, .32, z * z / len / len), a = [-1, -.9, -.62, -.22, .22, .62, .9, 1][k], h = a < 0 ? 0 : 50;
      const wide = (.72 + .62 * puffs(n + h, z * 1.15) + .3 * Math.max(0, cloud(n + h + 9, z * 3.1) - .55)) * lerp(.3, 1, ends), ang = a * wide + (cloud(n + 7, z * .7) - .5) * .3, body = Math.sqrt(1 - a * a * .98), lump = (.075 + .12 * puffs(z * 1.7 + n, a * 1.4 + 5) + .07 * Math.abs(a) * smooth(.9, 1.3, Math.abs(ang))) * body * ends - .035 * (1 - ends * body), q = r + lump, s = Math.sin(ang), c = Math.cos(ang);
      const p = put(s * q, c * q + rad - r - Math.max(0, Math.abs(ang) - .8) * .06, z), side = (1 - Math.abs(a)) * wide * r; return [p[0], p[1], p[2], z + n, ang * r + n * .37, lerp(.5, 1, smooth(0, .5, Math.min(side, near) * 2 + .1)) * lerp(.72, 1, smooth(-.1, .8, c)), clamp01(Math.min(side, near) / .24 + .08), 1];
    });
    z0 = z1 + R(.3, 1.1);
  }
}
/** the loose fibres on top: the same shape again in thin shells, only near the camera */
export function fluff(geometry, shells) {
  const g = new THREE.InstancedBufferGeometry(); for (const k in geometry.attributes) g.setAttribute(k, geometry.attributes[k]); const c = geometry.attributes.color, i = geometry.index.array, out = []; for (let k = 0; k < i.length; k += 3) if (c.getZ(i[k]) < .3) out.push(i[k], i[k + 1], i[k + 2]);
  g.setIndex(out); g.setAttribute('aShell', new THREE.InstancedBufferAttribute(new Float32Array(Array.from({ length: shells }, (_, k) => k + 1)), 1)); g.instanceCount = shells; return g;
}
export const COTTON = {
  head: 'attribute float aLimb, aShell; varying vec2 vWool; varying float vShell;',
  vertex: `{ float s_ = limb_(aLimb); vKeep = s_ < .05 ? 0. : 1.; transformed += normal * (aShell * .04 * color.a - .35 * (1. - s_)); transformed.y -= aShell * aShell * .0035; vAt = transformed; vWool = uv; vShell = aShell; transformed += bent_(vAt, aLimb); }`,
  fragmentHead: 'uniform sampler2D uWool; varying vec2 vWool; varying float vShell; vec2 slope_ = vec2(0.);',
  // two sizes of fibres; the edge is torn where they lie thin; the shells keep only the topmost ones
  color: `{ vec4 a_ = texture2D(uWool, vWool * .27), b_ = texture2D(uWool, vWool.yx * .83 + .31); float thick_ = a_.a * .55 + b_.a * .45, inside_ = vColor.g; slope_ = (a_.rg - .5) * 1.3 + (b_.gr - .5) * 1.1;
    if (vColor.b < .3) {
      float cover_ = vShell < .5 ? smoothstep(.40, .56, inside_ * 1.7 + (thick_ - .45) * 1.2) : smoothstep(0., .14, thick_ + min(inside_ * 1.6, 1.) * .32 - .70 - vShell * .085); if (cover_ < .06) discard;
      float deep_ = vColor.r * smoothstep(-.22, .60, a_.a * .35 + b_.a * .65 + vShell * .06); diffuseColor.rgb = mix(vec3(.31, .325, .37), vec3(.90, .905, .905), deep_); diffuseColor.a = cover_;
    } else if (vColor.b < .75) { diffuseColor.rgb = mix(vec3(.05, .085, .03), vec3(.17, .12, .045), vColor.r * 1.6 - .8); slope_ *= 0.; }
    else {   // the cut: rings, dark heart, a few cracks, the marks of the saw
      vec2 o_ = vAt.xz - vec2(.1, -.07); float t_ = atan(o_.y, o_.x), r_ = length(o_) * (1. + .025 * sin(t_ * 3. + 1.) + .015 * sin(t_ * 8.)), x_ = r_ * 10. + .5 * sin(r_ * 9.), f_ = fract(x_), late_ = smoothstep(.35, .92, f_) * (1. - smoothstep(.93, 1., f_)) * (1. - smoothstep(.25, .7, fwidth(x_)));
      diffuseColor.rgb = mix(vec3(.55, .345, .165), vec3(.30, .145, .055), late_ * .75) * mix(vec3(.72, .56, .45), vec3(1.), smoothstep(.45, .8, r_)) * (.94 + .06 * sin(dot(vAt.xz, vec2(46., 21.))));
      float crack_ = 0.; for (int k = 0; k < 4; k++) { float w_ = t_ - (float(k) * 1.63 - 2.4) - .05 * sin(r_ * 7. + float(k)); crack_ = max(crack_, 1. - smoothstep(.004, .02, abs(w_) * r_ - .010 * smoothstep(.3, 1.5, r_))); } diffuseColor.rgb *= 1. - .75 * crack_ * smoothstep(.25, .5, r_);
      diffuseColor.rgb = mix(diffuseColor.rgb, vec3(.075, .04, .022), smoothstep(1.52, 1.6, length(vAt.xz))); slope_ *= .12;
    } }`,
  normal: `
    #ifndef XONA_CHEAP
    { vec3 px_ = dFdx(-vViewPosition), py_ = dFdy(-vViewPosition); vec2 ux_ = dFdx(vWool), uy_ = dFdy(vWool); vec3 q1_ = cross(py_, normal), q0_ = cross(normal, px_), t_ = q1_ * ux_.x + q0_ * uy_.x, c_ = q1_ * ux_.y + q0_ * uy_.y; float m_ = max(dot(t_, t_), dot(c_, c_)); if (m_ > 0.) normal = normalize(normal + (t_ * slope_.x + c_ * slope_.y) * inversesqrt(m_) * 1.1); }
    #endif`,
  // light goes through the thin fibres at the rim, and a little everywhere
  glow: `{ float rim_ = 1. - saturate(dot(normal, normalize(vViewPosition))); totalEmissiveRadiance += vColor.b < .3 ? diffuseColor.rgb * vColor.r * (vec3(.052, .049, .047) + vec3(.11, .070, .040) * rim_ * rim_) : vec3(0.); }`,
};

// ---------------------------------------------------------------- the star: pressed glass in a double frame of brass, a lamp in its middle
const TIP = 1.6, NOTCH = .68, DEEP = .42, corner = k => { const a = Math.PI / 2 - k * Math.PI / 5, r = k % 2 ? NOTCH : TIP; return new THREE.Vector3(Math.cos(a) * r, Math.sin(a) * r, 0); };
/** colour: alpha 1 = brass, 0 = glass. uv of the glass: along its ray, away from the ray's middle line; aAcross = that second direction */
export function growStar() {
  const p = [], n = [], uv = [], c = [], across = [], idx = [], V = (x, y, z) => new THREE.Vector3(x, y, z), brass = [.62, .36, .1, 1], add = (P, N, U = [0, 0], C = brass, A = [0, 0, 0]) => { p.push(P.x, P.y, P.z); n.push(N.x, N.y, N.z); uv.push(...U); c.push(...C); across.push(...A); return p.length / 3 - 1; };
  const rough = [];   // from afar: little balls at the points, inside the fine ones (first in the list, then what is always drawn, then the fine balls)
  for (const face of [1, -1]) for (let k = 0; k < 10; k++) {   // ten panes a side: middle, tip, notch
    const mid = V(0, 0, DEEP * face), odd = k % 2, tip = corner(odd ? k + 1 : k), notch = corner(odd ? k : k + 1), N = tip.clone().sub(mid).cross(notch.clone().sub(mid)).normalize(); if (N.z * face < 0) N.negate(); const e1 = tip.clone().normalize(), v = notch.clone().addScaledVector(e1, -notch.dot(e1)), ridge = tip.clone().sub(mid).normalize(), A = notch.clone().sub(mid).addScaledVector(ridge, -notch.clone().sub(mid).dot(ridge)).normalize().toArray();
    const g = [1, 1, 1, 0], q = [add(mid, N, [0, 0], g, A), add(tip, N, [TIP, 0], g, A), add(notch, N, [notch.dot(e1), v.length()], g, A)]; idx.push(...((odd ? -1 : 1) * face > 0 ? [q[0], q[2], q[1]] : q));
  }
  const rod = (a, b, r, sides, ends = r) => { const al = b.clone().sub(a).normalize(), s = V(0, 0, 1).cross(al); if (s.lengthSq() < .01) s.set(1, 0, 0); s.normalize(); const o = al.clone().cross(s), first = p.length / 3; for (let k = 0; k <= sides; k++) { const t = k / sides * Math.PI * 2, N = s.clone().multiplyScalar(Math.cos(t)).addScaledVector(o, Math.sin(t)); add(a.clone().addScaledVector(N, r), N); add(b.clone().addScaledVector(N, ends), N); if (k) { const q = first + k * 2; idx.push(q - 2, q, q - 1, q - 1, q, q + 1); } } };
  const balls = [], ball = (m, r, sides, rings, flat = 1, idx = balls) => { const first = p.length / 3; for (let j = 0; j <= rings; j++) for (let k = 0; k <= sides; k++) { const t = j / rings * Math.PI, a = k / sides * Math.PI * 2, N = V(Math.sin(t) * Math.cos(a), Math.cos(t), Math.sin(t) * Math.sin(a)); add(m.clone().add(V(N.x * r, N.y * r, N.z * r * flat)), N); if (j && k) { const q = p.length / 3 - 1, w = sides + 1; idx.push(q - w - 1, q - w, q - 1, q - w, q, q - 1); } } };
  for (let k = 0; k < 10; k++) { const a = corner(k), b = corner(k + 1), odd = k % 2; for (const z of [.05, -.05]) rod(a.clone().setZ(z), b.clone().setZ(z), .03, 6); ball(a, odd ? .058 : .088, odd ? 8 : 14, odd ? 5 : 9); if (!odd) ball(a, .078, 5, 3, 1, rough); for (const face of [1, -1]) rod(V(0, 0, DEEP * face), a.clone().setZ(.05 * face), odd ? .017 : .024, 4, odd ? .013 : .017); }
  for (const face of [1, -1]) ball(V(0, 0, (DEEP + .005) * face), .085, 9, 6, .8);
  const turned = [[.30, -3.04], [.30, -2.97], [.25, -2.925], [.15, -2.90], [.115, -2.84], [.105, -2.78], [.17, -2.74], [.20, -2.67], [.17, -2.60], [.105, -2.56], [.095, -2.50], [.082, -1.66], [.12, -1.64], [.145, -1.60], [.12, -1.56], [.082, -1.54], [.088, -1.08], [.12, -1.05], [.10, -1.01], [.13, -.96], [.20, -.86], [.235, -.76], [.215, -.72], [.12, -.70], [0, -.69]], first = p.length / 3, W = 13;   // from the foot in the cotton up to the cup that holds the lowest notch
  turned.forEach(([r, y], j) => { const [r0, y0] = turned[Math.max(0, j - 1)], [r1, y1] = turned[Math.min(turned.length - 1, j + 1)], l = Math.hypot(y1 - y0, r0 - r1); for (let k = 0; k < W; k++) { const a = k / (W - 1) * Math.PI * 2, N = V(Math.cos(a) * (y1 - y0) / l, (r0 - r1) / l, Math.sin(a) * (y1 - y0) / l); add(V(Math.cos(a) * r, y, Math.sin(a) * r), N, [9, 0]); if (j && k) { const q = p.length / 3 - 1; idx.push(q - W - 1, q - 1, q - W, q - W, q - 1, q); } } });
  const g = new THREE.BufferGeometry(); for (const [k, a, s] of [['position', p, 3], ['normal', n, 3], ['uv', uv, 2], ['color', c, 4], ['aAcross', across, 3]]) g.setAttribute(k, new THREE.Float32BufferAttribute(a, s)); g.setIndex([...rough, ...idx, ...balls]); g.userData = { fine: [rough.length, idx.length + balls.length], far: [0, rough.length + idx.length] }; g.setDrawRange(...g.userData.fine); g.computeBoundingSphere(); return g;
}
export const STAR = {
  head: 'attribute vec3 aAcross; varying vec3 vIn, vEyeIn, vAcross, vPane, vSide; varying vec2 vRay;',
  // from afar the star is drawn larger (tree.js), its pole then shorter
  vertex: `vKeep = 1.; if (uv.x > 8.) transformed.y = -.69 + (position.y + .69) * pow(length(modelMatrix[0].xyz), -1.45); vIn = position; vPane = normal; vAcross = aAcross; vSide = normalMatrix * aAcross; vRay = uv; vEyeIn = transpose(mat3(modelMatrix)) * (cameraPosition - modelMatrix[3].xyz) / dot(modelMatrix[0].xyz, modelMatrix[0].xyz);`,
  fragmentHead: 'uniform float uStar; varying vec3 vIn, vEyeIn, vAcross, vPane, vSide; varying vec2 vRay;',
  color: 'diffuseColor.rgb *= vColor.a > .5 ? vColor.rgb : vec3(.16, .05, .008);',
  metal: 'float metalnessFactor = vColor.a > .5 ? metalness : 0.;',
  // Fluted glass: the grooves run along every ray and bend the line of sight, so the lamp in the middle breaks into bright strips; toward the points the light fades into deep amber.
  glow: `if (vColor.a < .5) {
      vec3 pane_ = normalize(vPane), look_ = normalize(vIn - vEyeIn); float f_ = vRay.y * 11.5, w_ = fract(f_) - .5, fine_ = 1. - smoothstep(.25, .8, fwidth(f_)), edge_ = (${(NOTCH * Math.sin(Math.PI / 5)).toFixed(4)} * (${TIP} - vRay.x) - ${(TIP - NOTCH * Math.cos(Math.PI / 5)).toFixed(4)} * vRay.y) / ${Math.hypot(NOTCH * Math.sin(Math.PI / 5), TIP - NOTCH * Math.cos(Math.PI / 5)).toFixed(4)};
      vec2 cell_ = vRay * 5.5, id_ = floor(cell_); float h_ = fract(sin(dot(id_, vec2(41.3, 289.1)) + vPane.x * 7.) * 9173.7); vec2 b_ = fract(cell_) - .5 - (vec2(h_, fract(h_ * 17.)) - .5) * .5; float bubble_ = step(.62, h_) * (1. - smoothstep(.05, .10, length(b_)));
      vec3 bent_ = normalize(pane_ - vAcross * (w_ * 1.5 * fine_ + bubble_ * b_.y * 9.)), in_ = refract(look_, bent_, .66); vec3 q_ = vIn + in_ * max(dot(-vIn, in_), 0.); float off_ = dot(q_, q_), out_ = dot(vIn, vIn);
      float lamp_ = exp(-off_ * 20.) * (1. - .6 * smoothstep(.3, 1.6, out_)) + .16 * exp(-out_ * 1.5), body_ = 1. / (1. + 3.4 * off_ + .75 * out_), rim_ = 1. - smoothstep(.03, .11, edge_);
      vec3 glass_ = mix(vec3(.80, .17, .010), vec3(1.22, .56, .085), body_) * (.30 + 2.1 * body_) * (1. - .32 * fine_ * smoothstep(.30, .5, abs(w_))); float away_ = smoothstep(7., 38., length(vViewPosition)); glass_ = mix(glass_, vec3(1.15, .58, .085) * (.75 + .85 * body_), away_ * .85); lamp_ *= 1. - .75 * away_;   // from across the room it is one bright golden star
      totalEmissiveRadiance += (glass_ + vec3(1., .78, .40) * lamp_ * 3. + vec3(1., .5, .12) * (rim_ * .35 + bubble_ * .25)) * uStar * 1.9;
    } else totalEmissiveRadiance += vec3(.30, .13, .025) * uStar * .35;`,
  normal: `
    if (vColor.a < .5) { float f_ = vRay.y * 11.5, w_ = (fract(f_) - .5) * (1. - smoothstep(.25, .8, fwidth(f_))); normal = normalize(normal - normalize(vSide) * w_ * .9); }`,
};

// ---------------------------------------------------------------- the young shoot at the end of every branch he climbs
export const STUB = .17;   // how thick a branch he climbs still is at its end: he can walk there
/** Its own space: y along the branch, 0 = where the wood ends, z = up. Fresh needles laid forward in a narrow brush, and a brown bud with scales that covers the end of the wood. */
export function growShoot(fine, rad = .5) {
  const p = [], n = [], c = [], idx = [], add = (P, N, C) => { p.push(...P); n.push(...N); c.push(...C, 1); return p.length / 3 - 1; }, r = random(fine ? 21 : 22), R = (a, b) => a + r() * (b - a), count = fine ? 104 : 34, dark = [.04, .15, .065], fresh = [.13, .36, .11], light = [.36, .56, .2], mix = (a, b, t) => a.map((v, k) => lerp(v, b[k], t));
  const woodAt = y => { const w = lerp(.32, STUB, clamp01(1 + y / 1.52) ** .75); return [w, STUB - w]; };   // as in growBranch: radius, and how much its middle is higher
  for (let k = 0; k < count; k++) {
    const t = Math.pow((k + .5) / count, .8), crown = k > count * .86, y = crown ? R(-.1, .02) : lerp(-1.42, -.03, t), a = k * 2.39996 + R(-.25, .25), [wood, high] = woodAt(y), lean = crown ? R(.3, .75) : lerp(.92, .42, t) * R(.85, 1.15), size = (crown ? R(.3, .42) : lerp(.66, .54, t) * R(.8, 1.1)), wide = (fine ? .021 : .05) * R(.9, 1.15), ca = Math.cos(a), sa = Math.sin(a), o = [ca, 0, sa], d = [ca * Math.sin(lean), Math.cos(lean), sa * Math.sin(lean)], s = [-sa, 0, ca];
    const at = (f, side, up) => [ca * wood * .9 + d[0] * size * f + s[0] * wide * side + o[0] * up * size, y + d[1] * size * f + Math.cos(lean + 1.57) * 0 + f * f * .05, high + sa * wood * .9 + d[2] * size * f + s[2] * wide * side + o[2] * up * size], N = side => { const v = [o[0] * .75 + s[0] * side, .25, o[2] * .75 + s[2] * side + .35], l = Math.hypot(...v); return v.map(q => q / l); };
    const young = clamp01(t * .7 + R(0, .4)), C = mix(dark, fresh, young), T = mix(C, light, .35 + .4 * young);
    if (fine) { const q = [add(at(0, .5, 0), N(.7), C.map(v => v * .55)), add(at(0, -.5, 0), N(-.7), C.map(v => v * .55)), add(at(.5, 1, .03), N(.8), C), add(at(.5, -1, .03), N(-.8), C), add(at(.45, 0, .058), N(0), mix(C, light, .15)), add(at(1, 0, 0), N(0), T)]; idx.push(q[0], q[4], q[1], q[0], q[2], q[4], q[1], q[4], q[3], q[2], q[5], q[4], q[4], q[5], q[3]); }
    else { const q = [add(at(0, 0, 0), N(0), C.map(v => v * .55)), add(at(.45, 1, .03), N(.6), C), add(at(.45, -1, .03), N(-.6), C), add(at(1, 0, 0), N(0), T)]; idx.push(q[0], q[1], q[2], q[1], q[3], q[2]); }
  }
  const bud = (cx, cz, lx, lz, y0, h, w, rows, around) => { for (let j = 0; j < rows; j++) for (let k = 0; k < around; k++) {   // scales, each row over the next one
    const t = j / rows, a = (k + j % 2 * .5) / around * Math.PI * 2, step = Math.PI / around * 1.12, belly = f => w * Math.sin(Math.PI * lerp(.3, .985, clamp01(f))) ** .8, spot = (f, da, out) => { const q = belly(f) * out, x = cx + lx * f + Math.cos(a + da) * q, z = cz + lz * f + Math.sin(a + da) * q; return [x, y0 + h * f, z]; }, N = [Math.cos(a) * .85, .35, Math.sin(a) * .85 + .15], bark = mix([.16, .055, .022], [.30, .13, .05], R(0, 1)), pale = [.55, .34, .18];
    const e = 1.55 / rows, q = [add(spot(t, -step, 1), N, bark.map(v => v * .55)), add(spot(t, step, 1), N, bark.map(v => v * .55)), add(spot(t + e * .62, -step * .8, 1.1), N, bark), add(spot(t + e * .62, step * .8, 1.1), N, bark), add(spot(t + e, 0, 1.12), N, pale)]; idx.push(q[0], q[2], q[1], q[1], q[2], q[3], q[2], q[4], q[3]); } };
  if (fine) { bud(0, 0, 0, 0, -.09, .4, .105, 5, 6); bud(.075, .02, .1, .03, -.12, .24, .06, 3, 5); bud(-.07, .03, -.1, .04, -.13, .22, .055, 3, 5); } else bud(0, 0, 0, 0, -.09, .4, .11, 2, 4);
  const g = new THREE.BufferGeometry(); for (const [k, a, s] of [['position', p, 3], ['normal', n, 3], ['color', c, 4]]) g.setAttribute(k, new THREE.Float32BufferAttribute(a, s)); g.setIndex(idx); g.computeBoundingSphere(); return g;
}

// ---------------------------------------------------------------- glass balls: the shape is only a rough hull, the ball itself is worked out for every pixel, so it is round from any distance
/** which corners belong to the ball (they carry the glass colour), for the shapes from tree.glb: middle (0, -1.57, 0), radius 1 */
export function markBall(g, k = 1.13) { const c = g.attributes.color, a = new Float32Array(c.count); for (let i = 0; i < a.length; i++) a[i] = c.getW(i) > .5 ? k : 0; g.setAttribute('aRound', new THREE.BufferAttribute(a, 1)); return g; }
/** The twig a glass toy hangs from: it leads from the wood of its bough to the knot of its thread, so nothing hangs in the air where the needles make room. Every corner lies in the knot (so it throws no shadow); normal = angle and how far along it is, aRound -1 */
export function tie(g) {
  const p = g.attributes.position, had = p.count, more = [], idx = [...g.index.array], SIDES = 4, RINGS = [0, .3, .65, 1]; if (!g.attributes.aRound) g.setAttribute('aRound', new THREE.BufferAttribute(new Float32Array(had), 1));
  RINGS.forEach((u, j) => { for (let k = 0; k < SIDES; k++) { const a = k / SIDES * Math.PI * 2, q = had + j * SIDES; more.push([Math.cos(a), u, Math.sin(a)]); if (j) { const n = (k + 1) % SIDES; idx.push(q - SIDES + k, q + k, q - SIDES + n, q - SIDES + n, q + k, q + n); } } });
  for (const [name, a] of Object.entries(g.attributes)) { const z = a.itemSize, out = new Float32Array((had + more.length) * z); out.set(a.array); more.forEach((m, i) => { if (name === 'normal') out.set(m, (had + i) * z); else if (name === 'aRound') out[had + i] = -1; }); g.setAttribute(name, new THREE.BufferAttribute(out, z)); }
  g.setIndex(idx); return g;
}
export const TWIG = {   // aTie: from the knot to the wood, at rest and in every swing the same, for the bough moves them both
  normal: `
    vec3 twig_ = vec3(0.); if (aRound < -.5) { float l_ = length(aTie), u_ = normal.y, v_ = 1. - u_; vec3 c_ = aTie * .4 + vec3(0., .16 * l_, 0.), a_ = normalize(-aTie * v_ + c_ * (1. - 2. * u_) + vec3(1e-4, 0., 0.)), s_ = normalize(cross(a_, vec3(.3, .1, .95))), n_ = s_ * normal.x + cross(s_, a_) * normal.z;
      twig_ = aTie * v_ * v_ + 2. * u_ * v_ * c_ + n_ * mix(.05 + .012 * l_, .02, u_) * mix(.3, 1., smoothstep(3., 14., distance(instanceMatrix[3].xyz, uEye))) * grown_(aHang) * step(.02, l_); objectNormal = transpose(mat3(instanceMatrix)) * n_; }`,
  vertex: 'if (aRound < -.5) { transformed += (transpose(mat3(instanceMatrix)) * twig_) / dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz); vKeep = min(vKeep, grown_(aHang)); }',
};
export const BALL = {
  head: 'attribute float aRound; varying vec3 vBall; varying float vRad;',
  // k: how much the hull has to grow so that no edge of it cuts the ball
  vertex: `{ vec3 c_ = vec3(0., -1.57, 0.); float k_ = aRound; if (aRound > .5) { vec3 off_ = transformed - position * vKeep; transformed += (position - c_) * vKeep * (k_ - 1.); mat4 m_ = modelViewMatrix * instanceMatrix; vBall = (m_ * vec4(c_ * vKeep + off_, 1.)).xyz; vRad = length(m_[0].xyz) * vKeep; } else { vBall = vec3(0.); vRad = min(aRound, 0.); } }`,
  fragmentHead: 'varying vec3 vBall; varying float vRad;',
  normal: `if (vRad > .001) { vec3 look_ = normalize(-vViewPosition); float b_ = dot(vBall, look_), off_ = sqrt(max(dot(vBall, vBall) - b_ * b_, 0.)), px_ = max(b_ * fwidth(look_.x + look_.y) * .7, 1e-4), in_ = clamp((vRad - off_) / px_ + .5, 0., 1.); if (in_ < .04) discard; diffuseColor.a *= in_; float h_ = sqrt(max(vRad * vRad - off_ * off_, 0.)); normal = normalize(look_ * (b_ - h_) - vBall); } else if (vRad < -.5) { diffuseColor = vec4(.085, .045, .022, 1.); roughnessFactor = .9; metalnessFactor = 0.; }`,
};

// ---------------------------------------------------------------- cones on a red thread
/** the cone upside down as it grows, a brass cap and the thread up into the branch. In the cone's own space: 0 = its middle */
export function hangCone(pine) {
  const g = pine.clone(), P = g.attributes.position, N = g.attributes.normal, C = g.attributes.color, U = g.attributes.uv; for (let i = 0; i < P.count; i++) { P.setXYZ(i, P.getX(i), -P.getY(i), -P.getZ(i)); N.setXYZ(i, N.getX(i), -N.getY(i), -N.getZ(i)); }
  const p = [...P.array], n = [...N.array], c = [...C.array], uv = [...U.array], idx = [...g.index.array], u0 = U.getX(0), v0 = U.getY(0);
  const lathe = (line, sides, col) => { const first = p.length / 3; line.forEach(([r, y], j) => { const [r0, y0] = line[Math.max(0, j - 1)], [r1, y1] = line[Math.min(line.length - 1, j + 1)], l = Math.hypot(y1 - y0, r0 - r1) || 1; for (let k = 0; k <= sides; k++) { const a = k / sides * Math.PI * 2, x = Math.cos(a), z = Math.sin(a); p.push(x * r, y, z * r); n.push(x * (y1 - y0) / l, (r0 - r1) / l, z * (y1 - y0) / l); c.push(...col); uv.push(u0, v0); if (j && k) { const q = p.length / 3 - 1, w = sides + 1; idx.push(q - w - 1, q - 1, q - w, q - w, q - 1, q); } } }); };
  lathe([[.235, .84], [.245, .90], [.205, .98], [.10, 1.03], [.06, 1.14], [.03, 1.2]], 10, [.72, .5, .2, 1]); lathe([[.035, 1.14], [.035, 1.6], [.035, 2.3]], 4, [.55, .03, .035, 0]); lathe([[.09, 1.2], [.075, 1.27], [.03, 1.33]], 5, [.55, .03, .035, 0]);
  const out = new THREE.BufferGeometry(); for (const [k, a, z] of [['position', p, 3], ['normal', n, 3], ['color', c, C.itemSize], ['uv', uv, 2]]) out.setAttribute(k, new THREE.Float32BufferAttribute(a, z)); out.setIndex(idx); return out;
}
/** where they hang: each under the branch it stood on. list: matrices; branches: rows of the list -> [[matrix, number of the branch + 1 (0: it does not hang on a branch)]] */
export function hangCones(list, branches) {
  const p = new THREE.Vector3(), q = new THREE.Quaternion(), z = new THREE.Vector3(), Y = new THREE.Vector3(0, 1, 0), turn = new THREE.Quaternion();
  return list.map((m, i) => {
    m.decompose(p, q, z); let best = 2.4, on = null; branches.forEach((b, k) => { const t = Math.min(b[6] - 1.8, Math.max(1.6, (p.x - b[0]) * b[3] + (p.y - b[1]) * b[4] + (p.z - b[2]) * b[5])), d = Math.hypot(p.x - b[0] - b[3] * t, p.y - b[1] - b[4] * t, p.z - b[2] - b[5] * t); if (d < best) { best = d; on = [k, t]; } });
    if (!on) return [m, 0]; const b = branches[on[0]], t = on[1], thick = lerp(.52, .3, (t / b[6]) ** 2); return [new THREE.Matrix4().compose(new THREE.Vector3(b[0] + b[3] * t, b[1] + b[4] * t - thick - 1.14, b[2] + b[5] * t), turn.setFromAxisAngle(Y, i * 2.4), new THREE.Vector3(.68, .65, .68)), on[0] + 1];
  });
}

// ---------------------------------------------------------------- tinsel from near: a dark twisted thread, and thin strips of foil that curl, bend and catch the light one by one
const NEAR = 12.5, PART = 4;   // from here on the real strips; so many pieces along one tuft of room.glb
export function growTinsel(strips) {
  const r = random(77), R = (a, b) => a + r() * (b - a), p = [], n = [], c = [], base = [], idx = [], L = 1.02;   // y: along the thread, -L .. L; c: colour, and a number of its own
  const thread = (off, col) => { const first = p.length / 3, sides = 3, rows = 10; for (let j = 0; j <= rows; j++) for (let k = 0; k <= sides; k++) { const y = lerp(-L, L, j / rows), w = j * 1.25 + off, a = k / sides * 6.2832, x = Math.cos(w) * .035 + Math.cos(a) * .035, z = Math.sin(w) * .035 + Math.sin(a) * .035; p.push(x, y, z); n.push(Math.cos(a), 0, Math.sin(a)); c.push(...col, 0); base.push(y); if (j && k) { const q = p.length / 3 - 1, s = sides + 1; idx.push(q - s - 1, q - s, q - 1, q - s, q, q - 1); } } };
  thread(0, [.05, .05, .055]); thread(Math.PI, [.10, .10, .11]);
  for (let i = 0; i < strips; i++) {
    const y = lerp(-L, L, (i + r()) / strips), a = R(0, 6.2832), len = R(.95, 1.62), w = R(.024, .042), lean = R(-.6, .6), droop = R(.05, .34), curl = R(-.5, .5), twist = R(-2.2, 2.2), t0 = R(0, 6.28), own = R(.05, 1), first = p.length / 3, rows = 2;
    for (let j = 0; j <= rows; j++) {
      const t = j / rows, b = a + curl * t * t, d = [Math.cos(b), lean * (1 - t * .5), Math.sin(b)], q = t0 + twist * t, s = [-Math.sin(b), 0, Math.cos(b)], up = [0, 1, 0], e = s.map((v, k) => v * Math.cos(q) + up[k] * Math.sin(q)), f = s.map((v, k) => v * -Math.sin(q) + up[k] * Math.cos(q)), wide = w * (t > .95 ? .45 : 1), m = [d[0] * len * t, y + d[1] * len * t, d[2] * len * t];
      for (const side of [-1, 1]) { p.push(m[0] + e[0] * wide * side, m[1] + e[1] * wide * side, m[2] + e[2] * wide * side); const v = f.map((x, k) => x + d[k] * (t - .4) * .8 + e[k] * side * .3), l = Math.hypot(...v); n.push(...v.map(x => x / l)); c.push(droop * len * t * t, t, .9, own); base.push(y); }
      if (j) { const k = first + j * 2; idx.push(k - 2, k - 1, k, k, k - 1, k + 1); }
    }
  }
  const g = new THREE.BufferGeometry(); for (const [k, a, z] of [['position', p, 3], ['normal', n, 3], ['aStrip', c, 4], ['aBase', base, 1]]) g.setAttribute(k, new THREE.Float32BufferAttribute(a, z)); g.setIndex(idx); return g;
}
const NEARNESS = `float far_(vec3 p) { return smoothstep(${(NEAR - 2.5).toFixed(1)}, ${NEAR.toFixed(1)}, distance(p, uEye)); }`;
export const TINSEL = {
  head: `attribute vec4 aStrip; attribute float aBase; uniform vec2 uLit; varying float vOwn; varying vec3 vGlow; ${NEARNESS}`,
  // a strip that is far away has no length (nor one that hides him); wind and gravity pull at the ends
  vertex: `{ vec3 at_ = (instanceMatrix * vec4(0., aBase, 0., 1.)).xyz; float on_ = 1. - far_(at_); vOwn = aStrip.w;
    if (uFocus.w > 0. && aStrip.w > 0.) { vec3 to_ = uFocus.xyz - uEye, m_ = (instanceMatrix * vec4(mix(vec3(0., aBase, 0.), position, .6), 1.)).xyz - uEye; float len_ = length(to_); to_ /= len_; float al_ = dot(m_, to_); if (al_ > 0. && al_ < len_ - .5) { float hole_ = .3 + .5 * al_ / len_; on_ *= smoothstep(hole_, hole_ + .45, length(m_ - to_ * al_)); } }
    vKeep = on_ < .02 ? 0. : 1.; bool foil_ = aStrip.w > 0.; if (foil_) { transformed.xz *= on_; transformed.y = mix(aBase, transformed.y, on_); }
    vec3 w_ = (instanceMatrix * vec4(transformed, 1.)).xyz; if (foil_) { w_.y -= aStrip.x * on_; w_ = sway(w_, aStrip.y * .7); float near_ = smoothstep(.35, 1.1, distance(w_, uEye)); if (near_ < .02) vKeep = 0.; w_ = mix(at_, w_, near_); } transformed = transpose(mat3(instanceMatrix)) * (w_ - instanceMatrix[3].xyz); }`,
  fragmentHead: 'varying float vOwn;',
  color: 'diffuseColor.rgb = vOwn > 0. ? mix(vec3(.52, .60, .74), vec3(.80, .90, 1.05), vOwn) : vec3(.05, .045, .045);',
  metal: 'float metalnessFactor = vOwn > 0. ? .82 : .1;',
  // each strip is a small mirror of its own: it flashes when it turns the right way
  glow: `if (vOwn > 0.) { vec3 v_ = normalize(vViewPosition), n_ = normalize(normal), r_ = reflect(-v_, n_); float f_ = pow(saturate(dot(r_, normalize(vec3(sin(vOwn * 91.) * .8, .75, cos(vOwn * 57.) * .8)))), 26.); totalEmissiveRadiance += f_ * mix(vec3(1.3, .95, .62), vec3(.95, 1.0, 1.15), fract(vOwn * 7.3)) * .85; }`,
  // the room it mirrors is all warm wood; silver foil must still read as silver, so most of that colour goes
  silver: 'if (vOwn > 0.) outgoingLight = mix(outgoingLight, dot(outgoingLight, vec3(.3, .59, .11)) * vec3(.90, 1.02, 1.17), .74);',
};
/** the far shape gives way to the near one strip by strip: every strip (four corners of its own) learns where its middle is */
export function partTinsel(g) {
  const p = g.attributes.position, i = g.index.array, a = new Float32Array(p.count * 3), group = new Int32Array(p.count).map((_, k) => k), root = k => { while (group[k] !== k) k = group[k]; return k; }; for (let k = 0; k < i.length; k += 3) { const x = root(i[k]); group[root(i[k + 1])] = x; group[root(i[k + 2])] = x; }
  const sum = new Map(); for (let k = 0; k < p.count; k++) { const x = root(k), s = sum.get(x) ?? sum.set(x, [0, 0, 0, 0]).get(x); s[0] += p.getX(k); s[1] += p.getY(k); s[2] += p.getZ(k); s[3]++; } for (let k = 0; k < p.count; k++) { const s = sum.get(root(k)); a.set([s[0] / s[3], s[1] / s[3], s[2] / s[3]], k * 3); }
  // how far a corner lies from the middle line of its strip (its corners come in pairs), or from the thread for the thick core
  const wide = new Float32Array(p.count * 3), seen = new Map(); for (let k = 0; k < p.count; k++) { const x = root(k); (seen.get(x) ?? seen.set(x, []).get(x)).push(k); } for (const q of seen.values()) q.forEach((k, n) => { const o = q.length === 4 ? q[n ^ 1] : -1; wide.set(o < 0 ? [(p.getX(k) - a[k * 3]) * 1.4, 0, (p.getZ(k) - a[k * 3 + 2]) * 1.4] : [(p.getX(k) - p.getX(o)) / 2, (p.getY(k) - p.getY(o)) / 2, (p.getZ(k) - p.getZ(o)) / 2], k * 3); });
  g.setAttribute('aMid', new THREE.BufferAttribute(a, 3)); g.setAttribute('aWide', new THREE.BufferAttribute(wide, 3)); return g;
}
/** the pieces of the near shape that are close enough: cut every tuft into PART pieces, each round and 1:1 in size */
export function tinselPieces(mesh) {
  mesh.updateWorldMatrix(true, false); const out = [], m = new THREE.Matrix4(), p = new THREE.Vector3(), q = new THREE.Quaternion(), z = new THREE.Vector3(), y = new THREE.Vector3(); mesh.geometry.computeBoundingBox(); const half = mesh.geometry.boundingBox.max.y;
  for (let i = 0; i < mesh.count; i++) { mesh.getMatrixAt(i, m); m.premultiply(mesh.matrixWorld); m.decompose(p, q, z); y.set(0, 1, 0).applyQuaternion(q); const long = half * z.y / PART; for (let k = 0; k < PART; k++) { const at = p.clone().addScaledVector(y, (2 * k + 1 - PART) * long); out.push(new THREE.Matrix4().compose(at, q.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), i * 1.7 + k * 2.1)), new THREE.Vector3(1, long, 1))); } }
  return out;
}
export const TINSEL_REACH = NEAR + 1.4, NEAR_TINSEL = NEARNESS;

// ---------------------------------------------------------------- the big toys: every one is one thing for the camera
/** every corner learns to which toy it belongs: middle and radius (rows of the list 'toys'); the cable round the trunk belongs to none */
export function whole(g, toys = [], branches = []) {   // how close to the trunk a toy may reach: as in bigToys() of toys.js, or a part of it stays behind when it swings
  const p = g.attributes.position, a = new Float32Array(p.count * 4), from = toys.map(t => Math.min(2.6, Math.hypot(t[0], t[2]) - .3)); for (let i = 0; i < p.count; i++) { const x = p.getX(i), y = p.getY(i), z = p.getZ(i); for (let k = 0; k < toys.length; k++) { const t = toys[k]; if ((x - t[0]) ** 2 + (y - t[1]) ** 2 + (z - t[2]) ** 2 <= (t[3] + .05) ** 2 && Math.hypot(x, z) > from[k]) { a.set([t[0], t[1], t[2], t[3]], i * 4); break; } } }
  // its body: how wide, and how far under the middle (the middle counts the thread): the first of the two meshes says it for both
  for (const t of toys) if (!t.body) { let wide = 0, sum = 0, n = 0; const each = f => { for (let i = 0; i < p.count; i++) if (a[i * 4] === Math.fround(t[0]) && a[i * 4 + 1] === Math.fround(t[1])) f(Math.hypot(p.getX(i) - t[0], p.getZ(i) - t[2]), p.getY(i)); }; each(r => { wide = Math.max(wide, r); }); each((r, y) => { if (r > wide * .8) { sum += y; n++; } }); t.body = [wide, n ? sum / n - t[1] : 0]; }
  // the branch it hangs from (its number + 1, how far out; 0: the clock on its peg in the trunk), under the top of its thread
  for (const t of toys) if (!t.on) { let top = -1e9, best = 1.4; for (let i = 0; i < p.count; i++) if (a[i * 4] === Math.fround(t[0]) && a[i * 4 + 1] === Math.fround(t[1])) top = Math.max(top, p.getY(i)); t.on = [0, 0]; branches.forEach((b, k) => { const x = t[0] - b[0], y = top - b[1], z = t[2] - b[2], q = Math.min(b[6], Math.max(0, x * b[3] + y * b[4] + z * b[5])), d = Math.hypot(x - b[3] * q, y - b[4] * q, z - b[5] * q); if (d < best) { best = d; t.on = [k + 1, q]; } }); }
  const on = new Float32Array(p.count * 2); for (const t of toys) for (let i = 0; i < p.count; i++) if (a[i * 4] === Math.fround(t[0]) && a[i * 4 + 1] === Math.fround(t[1])) on.set(t.on, i * 2); g.setAttribute('aOn', new THREE.BufferAttribute(on, 2));
  const b = new Float32Array(p.count * 2); for (const t of toys) for (let i = 0; i < p.count; i++) if (a[i * 4] === Math.fround(t[0]) && a[i * 4 + 1] === Math.fround(t[1])) b.set(t.body, i * 2);
  g.setAttribute('aHang', new THREE.BufferAttribute(b, 2)); g.setAttribute('aToy', new THREE.BufferAttribute(a, 4)); return g;
}
export const TOYS = {   // a toy shrinks when the lens is inside it or when it really stands between the lens and him (not while he hangs on it); a cone goes back up its thread
  normal: `
    #ifndef USE_INSTANCING
      { int a_ = awake_(); if (a_ >= 0) objectNormal = spin_(uToyTurn[a_], objectNormal); }
    #endif`,
  head: `attribute vec4 aToy; attribute vec2 aHang, aOn; uniform vec4 uToyAt[2], uToyTurn[2]; uniform vec3 uToyKnot[2], uToyNow[2]; vec3 spin_(vec4 q, vec3 v) { return v + 2. * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
  int awake_() { for (int k = 0; k < 2; k++) if (uToyAt[k].w > .5 && aToy.w > 0. && distance(uToyAt[k].xyz, aToy.xyz) < .02) return k; return -1; }   // which of the swinging ones (toys.js) is it, if any
  float toy_(vec3 p, float r) { p.y += aHang.y; r = aHang.x; float k = smoothstep(r + .2, r + .7, distance(p, uEye)); if (uFocus.w <= 0.) return k; for (float h = 0.; h < 1.2; h += .55) { vec3 to = uFocus.xyz + vec3(0., h, 0.) - uEye; float far = length(to); to /= max(far, .001); float along = dot(p - uEye, to); if (along > 0. && along < far - .5) k = min(k, smoothstep(r * .8, r + .25, length(p - uEye - to * along))); } return k; }`,   // aHang here: its body. Neither his chest nor his face nor his hat may stand behind it
  vertex: `
    #ifdef USE_INSTANCING
      { float s_ = min(limb_(aHang.x), keepThing(instanceMatrix[3].xyz, .7)); if (aHang.x < -1.) s_ = mix(s_, smoothstep(.5, .9, distance(instanceMatrix[3].xyz, uEye)), min(-1. - aHang.x, 1.)); transformed = vec3(0., 2.2, 0.) + (transformed - vec3(0., 2.2, 0.)) * s_; vKeep = s_; transformed += transpose(mat3(instanceMatrix)) * bent_(instanceMatrix[3].xyz, aHang.x) / dot(instanceMatrix[0].xyz, instanceMatrix[0].xyz); }
    #else
      if (aToy.w > 0.) { int a_ = awake_(); vec3 on_ = uMoves < .5 || aOn.x < .5 ? vec3(0.) : texelFetch(uLimbs, ivec2(int(aOn.x - .5), 2), 0).xyz * aOn.y /* asleep it goes with its branch */, m_ = a_ < 0 ? aToy.xyz + on_ : uToyNow[a_] + spin_(uToyTurn[a_], aToy.xyz - uToyKnot[a_]); float s_ = toy_(m_, aToy.w); if (a_ >= 0) s_ = mix(s_, smoothstep(aHang.x * .7, aHang.x + .4, distance(m_ + vec3(0., aHang.y, 0.), uEye)), uToyAt[a_].w - 1.); /* the one he holds stays, he clings to it */ transformed = aToy.xyz + (transformed - aToy.xyz) * s_; vKeep = s_; if (a_ >= 0) transformed = uToyNow[a_] + spin_(uToyTurn[a_], transformed - uToyKnot[a_]); else transformed += on_; } else { vKeep = 1.; transformed -= normal * .068 * (1. - smoothstep(.7, 1.5, distance(transformed, uEye))); }
    #endif`,
};
