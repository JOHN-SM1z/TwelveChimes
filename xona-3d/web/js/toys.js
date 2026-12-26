// Every toy on the tree is a weight on a thread: he clings to one and it swings on with his speed; touched in passing it gives way, spins, knocks against others, comes to rest. Only the motion, no three.js, no page:
// player.js says when he takes hold and lets go, tree.js draws what is awake, limbs.js (or STILL) moves the bough. u, seconds, he weighs 1; a toy's own space: 0 = where the thread is tied, y up. What sleeps costs nothing.

export const TUNE = {
  // these five make the feel
  heavy: 23, light: 44,             // u/s²: pulls it back with him on it (slow, heavy) and alone (quick)
  take: 1, most: .75,              // so much of his speed goes into the swing; never further than this (radians)
  leap: .52,                        // jumped onto: it swings out at least so far his way (radians), also a heavy ball met slowly or from below: the jump itself goes into it
  pump: 5.5,                        // u/s², the stick drives it
  // details
  tires: .3, tiresAlone: 1,        // 1/s, it dies away with him / alone
  brake: .2,                        // the stick against the swing: so much of the pump
  glass: .45, wood: .55,            // weight of a glass ball of radius 1; of a small toy of wood, a cone
  far: 1.05, wall: 60,              // alone at most so far (radians); how hard that end is
  gives: .55,                       // brushed in running it takes only so much of his speed (glass is heavy, his coat is soft); pushed straight, all of it
  skirt: .35, thread: .55, aside: 12, brisk: 16, // leaping on over the ball he hung on: so far off the glass (u); so far beside the thread at least; so fast to the side at most, and on his way at least so fast when he reckons how long he has for it (u/s)
  spin: .8, back: 2.4, slows: .9,   // a push beside the middle turns it; the thread turns it back; 1/s
  lift: .7, falls: 5, rub: .6,     // over a present it rolls: the thread slackens so much at most (u), it sinks back (u/s), is slowed (1/s)
  bounce: .45, bounceHim: .8, clink: .8, gap: .15, // off a branch, a present or toy, alone / with him on it; heard from this speed on (u/s), not more often (s)
  dip: .2, dipHz: 2.3, dipDamp: .3, dipTake: .3, // only without limbs.js: the bough sinks under him, bobs, takes of his fall
  shaken: .05,                     // u: its bough near him has moved so far: it wakes up and swings after it
  hugSmall: 1.12, hugBig: .86, stand: 1.45, foot: .5, // his chest on a ball of radius .7 / 2.4: radians from the thread; from this radius on he can stand on top, so far from the thread
  body: .31, bodyThin: .22, chest: 1.08, middle: .85, close: .62, // from his coat to what he hugs, ball or thin; height of his chest, of his weight; his arms are round it: his weight pulls it aside only so much
  reach: .4, awake: 12, calm: .5,   // so close he can take it; never more awake; prefers-reduced-motion: smaller swings
};
const T = TUNE, R = .4, H = 1.8, clamp = (v, a, b) => v < a ? a : v > b ? b : v, { sin, cos, sqrt, abs, max, min, PI } = Math, turned = a => { a %= 2 * PI; return a > PI ? a - 2 * PI : a < -PI ? a + 2 * PI : a; };
/** Stand-in for limbs.js: no bough moves. */
export const STILL = { at(k, out, into) { into.x = into.y = into.z = 0; return into; }, load() {}, push() {}, still: true };

/** By the kind of lists.ornaments, unscaled: a line from a to b under the knot, so thick; round: a ball. */
const CAP = [[.44, .16], [.48, .2], [.52, .23], [.6, .26]]; // what is on a ball
export const SHAPES = [{ a: 1.57, b: 1.57, r: 1, round: true, line: CAP }, { a: 1.57, b: 1.57, r: 1.06, round: true, line: CAP }, { a: .95, b: 3.85, r: .3, line: [[.5, .21], [.65, .27], [.8, .32], [1.1, .33], [1.4, .28], [1.55, .3], [1.85, .25], [2.15, .25], [2.3, .2], [2.6, .2], [2.9, .155], [3.35, .12], [3.65, .1], [4.1, .04]] }, { a: 1.15, b: 2.2, r: .55, line: [[.5, .21], [.65, .3], [.8, .385], [.95, .465], [1.1, .52], [1.25, .58], [1.55, .655], [1.85, .68], [2.15, .64], [2.3, .6], [2.45, .475], [2.65, .45]] }];
/** line: how thick it is DRAWN, so far below the knot; only his hands, boots and coat go by it (avatar.js). A pine cone, as large as it hangs: */
const PINE = [[.43, .06], [.52, .17], [.75, .21], [.85, .25], [.96, .28], [1.06, .3], [1.28, .3], [1.38, .28], [1.49, .24], [1.59, .2], [1.72, .12]];

/** The big toys are one mesh: their shapes, measured in its corners. rows: middle and radius of each. */
export function bigToys(p, rows) {
  return rows.map(([X, Y, Z, far]) => {
    const l = Math.min(2.6, Math.hypot(X, Z) - .3), on = i => (p[i] - X) ** 2 + (p[i + 1] - Y) ** 2 + (p[i + 2] - Z) ** 2 <= (far + .05) ** 2 && Math.hypot(p[i], p[i + 2]) > l; let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9, z0 = 1e9, z1 = -1e9, wide = 0, body = -1e9;
    for (let i = 0; i < p.length; i += 3) if (on(i)) { x0 = min(x0, p[i]); x1 = max(x1, p[i]); y0 = min(y0, p[i + 1]); y1 = max(y1, p[i + 1]); z0 = min(z0, p[i + 2]); z1 = max(z1, p[i + 2]); } const x = (x0 + x1) / 2, z = (z0 + z1) / 2;
    for (let i = 0; i < p.length; i += 3) if (on(i)) wide = max(wide, Math.hypot(p[i] - x, p[i + 2] - z)); for (let i = 0; i < p.length; i += 3) if (on(i) && Math.hypot(p[i] - x, p[i + 2] - z) > .55 * wide) body = max(body, p[i + 1]);
    const r = .94 * wide, b = y1 - y0 - r, a = min(b, y1 - body + .6 * r); let loose = .1; for (let i = 0; i < p.length; i += 3) if (on(i) && y1 - p[i + 1] > a - r) loose = max(loose, Math.hypot(p[i] - x, p[i + 1] - y1 + clamp(y1 - p[i + 1], a, b), p[i + 2] - z) - r + .05);
    const band = []; let xx = 0, zz = 0, xz = 0, A = 0, B = 0; for (let i = 0; i < p.length; i += 3) if (on(i)) { const X = p[i] - x, Z = p[i + 2] - z, k = (y1 - p[i + 1]) / .12 | 0; band[k] = max(band[k] ?? .03, Math.hypot(X, Z)); xx += X * X; zz += Z * Z; xz += X * Z; } const turn = Math.atan2(2 * xz, zz - xx) / 2; // (from z toward x)
    for (let i = 0; i < p.length; i += 3) if (on(i)) { const X = p[i] - x, Z = p[i + 2] - z; A = max(A, abs(X * sin(turn) + Z * cos(turn))); B = max(B, abs(X * cos(turn) - Z * sin(turn))); }
    return { x, y: y1, z, r, b, a, loose: min(loose, .6), round: r > 1.2, line: band.map((w, k) => [(k + .5) * .12, w]).filter(Boolean), flat: B / A, turn };
  });
}

/** colliders.json without the toys in it: the big ball swings now. */
export const withoutToys = (c, rows) => ({ ...c, spheres: c.spheres.filter(s => s.tag !== 'Branch' || !rows.some(t => Math.hypot(s.c[0] - t.x, s.c[2] - t.z) < .1 && s.c[1] < t.y + .5 && s.c[1] > t.y - t.b * (t.s ?? 1) - 1)) });

class Toy {
  constructor(no, o) {
    this.no = no; this.x = this.rx = o.x; this.y = this.ry = o.y; this.z = this.rz = o.z; const s = o.s ?? 1, q = o.kind >= 0 ? SHAPES[o.kind] : o; // the knot now, r*: at rest
    this.a = q.a * s; this.b = q.b * s; this.r = q.r * s; this.round = !!q.round; this.long = (this.a + this.b) / 2; this.m = o.weight ?? (o.kind >= 0 ? T.glass * (this.round ? this.r * this.r : max(.6, this.r * (this.b - this.a + this.r))) : this.round ? T.glass * this.r * this.r : T.wood); this.m = clamp(this.m, .4, 1.6);
    this.stem = o.stem ?? -1; this.k = o.k ?? 0; this.out = o.out ?? 0; this.wide = Math.hypot(o.x, o.z); this.lee = o.big >= 0; /* the big ones hang close to a branch and are drawn without the wind */ // its bough in tree.js, in limbs.js (< 0 soft, > 0 he climbs it, 0 none), how far out on it; how far from the trunk
    this.q = new Float64Array([0, 0, 0, 1]); this.wx = this.wy = this.wz = 0; this.tw = 0; // how it is turned; the swing (radians/s, across the thread); the spin about it
    this.dx = 0; this.dy = -1; this.dz = 0; this.vx = this.vy = this.vz = 0; this.dip = this.dipV = 0; this.inert = this.m * (this.long ** 2 + .4 * this.r ** 2); // where it hangs; speed of the knot; the bough; weight against a swing
    this.loose = o.loose ?? .12 + .06 * this.r; this.awake = false; this.still = 0; this.heard = -9; this.over = 0; this.shapes = null; this.slack = null; this.sag = 1; this.jam = 0; this.lift = 0; // (lift: the thread is slack by so much)
    this.pals = []; this.palSlack = [];
    this.line = q.line ?? PINE; this.size = o.kind >= 0 ? s : 1; this.flat = q.flat ?? 1; this.turn = q.turn ?? 0; // see girth()
    this.fast = 1.15 * sqrt(2 * T.light * this.m * this.long * (1 - cos(T.far)) / this.inert); this.balls = this.b - this.a < .1 ? 1 : min(5, Math.ceil((this.b - this.a) / (1.3 * this.r)) + 1);
  }
  /** How thick it is drawn so far below the knot, on that side (angle in its own space, from z toward x): its thread above, 0 under its end. */
  girth(down, angle = 0) {
    const l = this.line, u = down / this.size; if (u <= l[0][0]) return .03; let i = 1; while (i < l.length && l[i][0] < u) i++; if (i === l.length) return 0; const a = l[i - 1], b = l[i], d = angle - this.turn; return (a[1] + (b[1] - a[1]) * (u - a[0]) / (b[0] - a[0])) * this.size * min(1, 1 / abs(cos(d)), this.flat / max(.01, abs(sin(d))));
  }
}

// ---------------- mathematics; results in O, never a new object
const O = { x: 0, y: 0, z: 0, d: 0, s: 0, t: 0, ax: 0, ay: 0, az: 0, bx: 0, by: 0, bz: 0 };
const spun = (q, x, y, z) => { const a = q[0], b = q[1], c = q[2], w = q[3], u = 2 * (b * z - c * y), v = 2 * (c * x - a * z), t = 2 * (a * y - b * x); O.x = x + w * u + b * t - c * v; O.y = y + w * v + c * u - a * t; O.z = z + w * t + a * v - b * u; };
const back = (q, x, y, z) => { q[0] = -q[0]; q[1] = -q[1]; q[2] = -q[2]; spun(q, x, y, z); q[0] = -q[0]; q[1] = -q[1]; q[2] = -q[2]; };
const mul = (o, p, q) => { const a = p[0], b = p[1], c = p[2], w = p[3], x = q[0], y = q[1], z = q[2], v = q[3]; o[0] = w * x + a * v + b * z - c * y; o[1] = w * y - a * z + b * v + c * x; o[2] = w * z + a * y - b * x + c * v; o[3] = w * v - a * x - b * y - c * z; };
const unit = q => { const l = 1 / sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]); q[0] *= l; q[1] *= l; q[2] *= l; q[3] *= l; };
/** turns q by (x, y, z), radians in the room */
const step = new Float64Array(4), twist = (q, x, y, z) => { const l = sqrt(x * x + y * y + z * z); if (l < 1e-9) return; const k = sin(l / 2) / l; step[0] = x * k; step[1] = y * k; step[2] = z * k; step[3] = cos(l / 2); mul(q, step, q); unit(q); };
/** The nearest points of the lines a-b and c-d: O.a*, O.b*, distance O.d */
function nearest(ax, ay, az, bx, by, bz, cx, cy, cz, dx, dy, dz) {
  const ux = bx - ax, uy = by - ay, uz = bz - az, vx = dx - cx, vy = dy - cy, vz = dz - cz, wx = ax - cx, wy = ay - cy, wz = az - cz, a = ux * ux + uy * uy + uz * uz, e = vx * vx + vy * vy + vz * vz, f = vx * wx + vy * wy + vz * wz, c = ux * wx + uy * wy + uz * wz; let s = 0, t = 0;
  if (e < 1e-9) s = a < 1e-9 ? 0 : clamp(-c / a, 0, 1); else if (a < 1e-9) t = clamp(f / e, 0, 1); else { const b = ux * vx + uy * vy + uz * vz, n = a * e - b * b; s = n > 1e-9 ? clamp((b * f - c * e) / n, 0, 1) : .5; t = (b * s + f) / e; if (t < 0) { t = 0; s = clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = clamp((b - c) / a, 0, 1); } }
  O.ax = ax + ux * s; O.ay = ay + uy * s; O.az = az + uz * s; O.bx = cx + vx * t; O.by = cy + vy * t; O.bz = cz + vz * t; O.s = s; O.t = t; O.d = Math.hypot(O.bx - O.ax, O.by - O.ay, O.bz - O.az);
}
const hit = { deep: 0, him: 0, nx: 0, ny: 0, nz: 0, x: 0, y: 0, z: 0 }, moved = { x: 0, y: 0, z: 0 }, was = new Float64Array(4), yawQ = new Float64Array(4), body = new Float64Array(4), blend = new Float64Array(4);

export class Toys {
  /** list: rows { x, y, z: the knot, kind and s (SHAPES) or a, b, r, round; stem, k, out }; solids: the grid of player.js; there(no): is it drawn just now? */
  constructor(list, solids, { limbs = STILL, calm = false, there = null } = {}) {
    this.solids = solids; this.limbs = limbs; this.calm = calm; this.there = there; this.time = 0; this.left = null; this.leftAt = -9; this.all = list.map((o, i) => new Toy(i, o)); this.live = []; this.slept = []; // live: awake; slept: since the last picture
    this.near = new Array(32).fill(null); this.nearCount = 0; this.held = null; this.onClink = null; this.odd = false; this.due = 0; this.hush = false; // hush: he reads, all rests sooner
    this.hit = { toy: null, gap: 9, nx: 0, ny: 0, nz: 0, y: 0 }; // what he touches; n: from him to it; y: above his feet
    // how he holds on, in the toy's space: feet f -> g, turn q0 -> q1 with mix 0..1. For the figure: type 0 hugs a ball, 1 something thin, 2 stands on top; r: how thick; lean: over it; kick: he swings (forward +)
    this.hold = { type: 0, r: 1, lean: 0, kick: 0, side: 0, mix: 0, wait: .2, fx: 0, fy: 0, fz: 0, gx: 0, gy: 0, gz: 0, x: 0, y: 0, z: 0, q0: new Float64Array(4), q1: new Float64Array(4), q: new Float64Array(4), h0: 0, h1: 0, cx: 0, cy: 0, cz: 0, pumpX: 0, pumpZ: 0, ahead: 1.3, mid: 1.08, low: 0, mx: 0, my: 0, mz: 0, tilt: new Float64Array([0, 0, 0, 1]), yaw: 0 };
    for (const t of this.all) for (const p of this.all) if (p !== t) { const d = Math.hypot(p.rx - t.rx, p.ry - p.long - t.ry + t.long, p.rz - t.rz), rest = this.between(t, p); if (d < t.r + p.r + .75 * (t.b + p.b)) { t.pals.push(p); t.palSlack.push(max(0, -rest) + .01); } }
  }
  get(no) { return this.all[no]; }
  is(t) { return !this.there || t === this.held || this.there(t.no); }
  between(t, p) { nearest(t.x + t.dx * t.a, t.y + t.dy * t.a, t.z + t.dz * t.a, t.x + t.dx * t.b, t.y + t.dy * t.b, t.z + t.dz * t.b, p.x + p.dx * p.a, p.y + p.dy * p.a, p.z + p.dz * p.a, p.x + p.dx * p.b, p.y + p.dy * p.b, p.z + p.dz * p.b); return O.d - t.r - p.r; }

  // ---------------- awake and asleep
  wake(t) {
    t.still = 0; if (t.awake) return; t.awake = true; t.jam = 0; const i = this.slept.indexOf(t); if (i >= 0) this.slept.splice(i, 1); this.live.push(t); 
    if (!t.shapes) { // what it can knock against, looked up once
      const s = this.solids, far = t.b + t.r + 2.2, all = []; t.shapes = all; t.slack = []; if (s) { const n = s.near(t.rx - far, t.ry - far, t.rz - far, t.rx + far, t.ry + 2, t.rz + far); for (let k = 0; k < n; k++) all.push(s.list[k]); for (const g of all) { let deep = 0; for (let k = 0; k < t.balls; k++) deep = max(deep, this.ball(t, k, g)); t.slack.push(deep + .01); if (deep > .05) t.sag = 0; /* lies on a present */ } }
    }
    if (t.k) { this.limbs.at(t.k, t.out, moved, t.lee); t.x = t.rx + moved.x; t.y = t.ry + moved.y; t.z = t.rz + moved.z; } // its bough may be bent already; only now: how deep it rests in a present is measured where it hangs by itself
  }
  sleep(t) { t.awake = false; t.q[0] = t.q[1] = t.q[2] = 0; t.q[3] = 1; t.wx = t.wy = t.wz = t.tw = t.vx = t.vy = t.vz = t.dip = t.dipV = t.lift = t.dx = t.dz = t.over = 0; t.dy = -1; t.x = t.rx; t.y = t.ry; t.z = t.rz; const i = this.live.indexOf(t); this.live[i] = this.live[this.live.length - 1]; this.live.length--; if (!this.slept.includes(t)) this.slept.push(t); }
  /** All that moved has been drawn. */
  drawn() { this.slept.length = 0; }
  /** The bough k of limbs.js is shaken: what hangs there wakes up. */
  stir(k) { for (const t of this.all) if (t.k === k && this.live.length < T.awake) this.wake(t); }

  // ---------------- what is in the way
  ball(t, k, g) { const l = t.balls > 1 ? t.a + (t.b - t.a) * k / (t.balls - 1) : t.a, x = t.x + t.dx * l, y = t.y + t.dy * l, z = t.z + t.dz * l; const d = this.solids.contact(g, x, y - t.r, z, t.r, 2 * t.r); if (d > 0) { O.x = x; O.y = y; O.z = z; } return d; }
  /** How much deeper than at rest it, and he on it, are in something; hit: also the way out and the place; him: he alone. */
  inside(t) {
    hit.deep = hit.him = 0; const s = this.solids; if (!t.shapes || !t.shapes.length) return 0; const h = this.hold, him = this.held === t;
    for (let i = 0; i < t.shapes.length; i++) {
      const g = t.shapes[i]; for (let k = 0; k < t.balls; k++) { const d = this.ball(t, k, g) - t.slack[i]; if (d > hit.deep) { hit.deep = d; hit.nx = s.nx; hit.ny = s.ny; hit.nz = s.nz; hit.x = O.x - s.nx * t.r; hit.y = O.y - s.ny * t.r; hit.z = O.z - s.nz * t.r; } }
      if (him) for (let k = 0; k < 3; k++) { const u = .36 + k * .52, x = t.x + h.px + h.ux * u, y = t.y + h.py + h.uy * u, z = t.z + h.pz + h.uz * u, d = s.contact(g, x, y - .32, z, .32, .64) - (h.mix < 1 ? .05 : 0); if (d > hit.him) hit.him = d; if (d > hit.deep) { hit.deep = d; hit.nx = s.nx; hit.ny = s.ny; hit.nz = s.nz; hit.x = x; hit.y = y; hit.z = z; } }
    }
    return hit.deep;
  }

  // ---------------- the motion
  /** Where he is now, seen from the knot: p = his feet, u = up along his body, c = his weight. */
  seat(t) { const h = this.hold, q = t.q; spun(q, h.x, h.y, h.z); h.px = O.x; h.py = O.y; h.pz = O.z; mul(body, q, h.q); spun(body, 0, 1, 0); h.ux = O.x; h.uy = O.y; h.uz = O.z; spun(h.q, 0, T.middle, 0); spun(q, (h.x + O.x) * T.close, h.y + O.y, (h.z + O.z) * T.close); h.cx = O.x; h.cy = O.y; h.cz = O.z; }
  hang(t) { const q = t.q; t.dx = -2 * (q[0] * q[1] - q[3] * q[2]); t.dy = -(1 - 2 * (q[0] * q[0] + q[2] * q[2])); t.dz = -2 * (q[1] * q[2] + q[3] * q[0]); }

  swing(t, h) {
    const him = this.held === t, H = this.hold, M = him ? 1 : 0, calm = this.calm ? T.calm : 1;
    // the knot goes with the bough
    const own = this.limbs.still; if (own) { const w = 2 * PI * T.dipHz; t.dipV += (w * w * ((him ? T.dip * t.sag * min(1.4, .5 + t.wide / 14) : 0) - t.dip) - 2 * T.dipDamp * w * t.dipV) * h; } const dip0 = t.dip; if (own) t.dip += t.dipV * h; if (own || t.k) this.limbs.at(t.k, t.out, moved, t.lee); else moved.x = moved.y = moved.z = 0;
    const kx = t.rx + moved.x, ky = t.ry + moved.y - t.dip, kz = t.rz + moved.z, lift0 = t.lift; let vx = (kx - t.x) / h, vy = (ky - t.y + lift0) / h, vz = (kz - t.z) / h; const oldX = t.x, oldY = t.y, oldZ = t.z; if (lift0) t.lift = max(0, lift0 - T.falls * h); t.x = kx; t.y = ky + t.lift; t.z = kz;
    vx = t.vx + (vx - t.vx) * .35; vy = t.vy + (vy - t.vy) * .35; vz = t.vz + (vz - t.vz) * .35; const ax = clamp((vx - t.vx) / h, -60, 60), ay = clamp((vy - t.vy) / h, -20, 60), az = clamp((vz - t.vz) / h, -60, 60); t.vx = vx; t.vy = vy; t.vz = vz;
    // weights below the knot
    if (him) { this.seat(t); if (t.sag && t.k) this.limbs.load(t.k, t.out, 1); } const L = t.long * t.m, cx = him ? H.cx : 0, cy = him ? H.cy : 0, cz = him ? H.cz : 0, sx = t.dx * L + cx * M, sy = t.dy * L + cy * M, sz = t.dz * L + cz * M, along = cx * t.dx + cy * t.dy + cz * t.dz, cc = cx * cx + cy * cy + cz * cz, wide = max(0, cc - along * along);
    const inert = t.inert = t.m * (t.long * t.long + .4 * t.r * t.r) + M * (cc - .5 * wide + .25), about = t.m * .5 * t.r * t.r + .03 + M * (wide + .12), G = -(him ? T.heavy : T.light) - ay;
    let tx = sy * -az - sz * G, ty = sz * -ax - sx * -az, tz = sx * G - sy * -ax; // weights x (gravity - the knot's own haste)
    if (him) { // the stick drives it: with the swing, or when it nearly stands
      const px = H.pumpX, pz = H.pumpZ, a = Math.hypot(px, pz); if (a > .1) { const v = ((t.wy * cz - t.wz * cy) * px + (t.wx * cy - t.wy * cx) * pz) / a, f = (v > -.35 ? T.pump : T.pump * T.brake) * calm; tx += cy * pz * f; ty += (cz * px - cx * pz) * f; tz += -cy * px * f; }
    }
    const td = tx * t.dx + ty * t.dy + tz * t.dz; t.wx += (tx - td * t.dx) / inert * h; t.wy += (ty - td * t.dy) / inert * h; t.wz += (tz - td * t.dz) / inert * h;
    const psi = turned(2 * Math.atan2(t.q[1], t.q[3])); t.tw += (td / about * (him ? .5 : 1) + (him ? 0 : T.back * psi)) * h; // (about d, which points down)
    const tired = Math.exp(-(this.hush ? 2.5 : him ? T.tires : t.over ? 4 : T.tiresAlone) * h); t.wx *= tired; t.wy *= tired; t.wz *= tired; t.tw *= Math.exp(-(him ? 1.6 : T.slows) * h);
    { // the end of the way is soft, not a wall
      const l = Math.hypot(sx, sy, sz) || 1, a = Math.acos(clamp(-sy / l, -1, 1)), end = him ? T.most * calm : T.far; if (a > end) { let kx = -sz / l, kz = sx / l; const f = Math.hypot(kx, kz) || 1; kx /= -f; kz /= -f; const back = (a - end) * T.wall; t.wx += kx * back * h; t.wz += kz * back * h; const v = t.wx * kx + t.wz * kz; if (v < 0) { const k = v * min(1, 9 * h); t.wx -= kx * k; t.wz -= kz * k; } }
    }
    for (let i = 0; i < 4; i++) was[i] = t.q[i]; const deep = t.shapes.length ? t.deep || 0 : 0;
    twist(t.q, (t.wx + t.tw * t.dx) * h, (t.wy + t.tw * t.dy) * h, (t.wz + t.tw * t.dz) * h); this.hang(t); if (him) this.seat(t);
    // knocks against wood
    if (t.shapes.length && (him || t.jam < 120 || t.r > .6)) { // (a thin one has leaned on something for 2 s, on the wrong side of a branch: home through it, or it would never sleep)
      let now = this.inside(t); if (now > .01 && hit.ny > .4 && t.lift < T.lift) { const up = min(T.lift - t.lift, (now - .005) / hit.ny), rub = 1 - T.rub * h; t.lift += up; t.y += up; t.wx *= rub; t.wy *= rub; t.wz *= rub; t.tw *= rub; now = this.inside(t); } // over a present
      if (now > .012 && now > deep + 1e-5) {
        for (let i = 0; i < 4; i++) t.q[i] = was[i]; this.hang(t); t.lift = lift0; if (own) { t.dip = dip0; t.x = oldX; t.y = oldY; t.z = oldZ; } else t.y = ky + lift0; const { nx, ny, nz } = hit, x = hit.x - t.x, y = hit.y - t.y, z = hit.z - t.z, v = this.speedAt(t, x, y, z, nx, ny, nz);
        if (v < 0) { this.kick(t, x, y, z, nx, ny, nz, -(1 + (him ? T.bounceHim : T.bounce)) * v); this.sound(t, -v); } else { t.wx *= .6; t.wy *= .6; t.wz *= .6; t.tw *= .5; } if (++t.jam > 2) { t.wx *= .5; t.wy *= .5; t.wz *= .5; t.tw *= .5; } /* it leans there */ if (own) t.dipV *= -.3; if (him) this.seat(t); now = this.inside(t); if (now > deep + .004) now = this.aside(t, now, now - deep);
      } else t.jam = 0; t.deep = now;
    }
    const d = t.wx * t.dx + t.wy * t.dy + t.wz * t.dz; t.wx -= d * t.dx; t.wy -= d * t.dy; t.wz -= d * t.dz;
    // asleep again?
    if (!him) { const w = t.wx * t.wx + t.wy * t.wy + t.wz * t.wz; if (w < .0016 && abs(t.tw) < .05 && 1 + t.dy < 2e-5 && abs(psi) < .02 && t.dip * t.dip < 1e-5 && t.lift < .02 && abs(t.dipV) < .03 && vx * vx + vy * vy + vz * vz < .0004 && moved.x * moved.x + moved.y * moved.y + moved.z * moved.z < 1e-6) { if ((t.still += h) > .15) this.sleep(t); } else t.still = 0; }
  }
  /** Its bough carries it into something: it tilts out of there by `far`. -> how deep it is then */
  aside(t, deep, far) {
    const x = hit.x - t.x, y = hit.y - t.y, z = hit.z - t.z, kx = y * hit.nz - z * hit.ny, ky = z * hit.nx - x * hit.nz, kz = x * hit.ny - y * hit.nx, kk = kx * kx + ky * ky + kz * kz; if (kk < .1 * t.long * t.long) return deep; const f = min(.35, far) / kk;
    for (let i = 0; i < 4; i++) was[i] = t.q[i]; twist(t.q, kx * f, ky * f, kz * f); this.hang(t); if (this.held === t) this.seat(t); const now = this.inside(t); if (now < deep) return now; for (let i = 0; i < 4; i++) t.q[i] = was[i]; this.hang(t); if (this.held === t) this.seat(t); return deep;
  }
  /** Speed along n of the place (x, y, z) of the toy, seen from the knot. */
  speedAt(t, x, y, z, nx, ny, nz) { const wx = t.wx + t.tw * t.dx, wy = t.wy + t.tw * t.dy, wz = t.wz + t.tw * t.dz; return (wy * z - wz * y + t.vx) * nx + (wz * x - wx * z + t.vy) * ny + (wx * y - wy * x + t.vz) * nz; }
  /** Changes it by dv, as far as the thread allows. */
  kick(t, x, y, z, nx, ny, nz, dv) {
    let kx = y * nz - z * ny, ky = z * nx - x * nz, kz = x * ny - y * nx; const d = kx * t.dx + ky * t.dy + kz * t.dz; kx -= d * t.dx; ky -= d * t.dy; kz -= d * t.dz; const kk = kx * kx + ky * ky + kz * kz, L = t.long * t.long; if (kk < .02 * L) return;
    const f = clamp(dv / max(kk, .15 * L), -9, 9); t.wx += kx * f; t.wy += ky * f; t.wz += kz * f; if (t !== this.held) { const w = sqrt(t.wx * t.wx + t.wy * t.wy + t.wz * t.wz); if (w > t.fast) { const k = t.fast / w; t.wx *= k; t.wy *= k; t.wz *= k; } } // never round over the bough
  }
  sound(t, v) { if (v > T.clink && this.time - t.heard > T.gap) { t.heard = this.time; this.onClink?.(clamp(v / 8, .1, 1), t); } }

  /** Two toys knock against each other. */
  knock(t, h) {
    for (let i = 0; i < t.pals.length; i++) {
      const p = t.pals[i]; if (p.awake && p.no < t.no || !this.is(p)) continue; const gap = this.between(t, p) + t.palSlack[i]; if (gap >= 0) continue;
      const l = O.d || 1; let nx = (O.bx - O.ax) / l, ny = (O.by - O.ay) / l, nz = (O.bz - O.az) / l; if (O.d < 1e-4) { nx = 1; ny = nz = 0; } const x = O.ax + nx * t.r, y = O.ay + ny * t.r, z = O.az + nz * t.r, X = O.bx - nx * p.r, Y = O.by - ny * p.r, Z = O.bz - nz * p.r;
      const v = this.speedAt(p, X - p.x, Y - p.y, Z - p.z, nx, ny, nz) - this.speedAt(t, x - t.x, y - t.y, z - t.z, nx, ny, nz); if (!p.awake) { if (v > -.15 && gap > -.05) continue; if (this.live.length >= T.awake + 4) continue; this.wake(p); }
      const a = 1 / t.inert, b = 1 / p.inert; if (v < 0) { const j = -(1 + T.bounce) * v; this.kick(t, x - t.x, y - t.y, z - t.z, nx, ny, nz, -j * a / (a + b)); this.kick(p, X - p.x, Y - p.y, Z - p.z, nx, ny, nz, j * b / (a + b)); this.sound(t, -v); }
      const out = min(.25, -gap) * 6; this.kick(t, x - t.x, y - t.y, z - t.z, nx, ny, nz, -out * a / (a + b) * h * 60 * .3); this.kick(p, X - p.x, Y - p.y, Z - p.z, nx, ny, nz, out * b / (a + b) * h * 60 * .3); // (and slowly apart)
    }
  }

  /** Once a frame: which are near him at all. */
  look(p) { let n = 0; for (const t of this.all) { const x = t.rx - p.x, y = t.ry - t.long - p.y - .9, z = t.rz - p.z, far = 5 + t.b; if (x * x + y * y + z * z < far * far && n < 32 && this.is(t)) { this.near[n++] = t; if (!t.awake && t.k && this.live.length < T.awake) { this.limbs.at(t.k, t.out, moved, t.lee); if (abs(moved.x) + abs(moved.y) + abs(moved.z) > T.shaken) this.wake(t); } } } this.nearCount = n; } // its bough is shaken: it swings after it, and is where the picture shows it

  /** One step of all, after his own. */
  step(h, p) {
    this.time += h; this.odd = !this.odd; const live = this.live; if (live.length > T.awake) { let calm = null, least = 1e9; for (const t of live) if (t !== this.held && !t.over) { const e = t.wx * t.wx + t.wy * t.wy + t.wz * t.wz; if (e < least) { least = e; calm = t; } } if (calm) calm.over = 1; } // too many: the calmest comes to rest
    if (this.held) { const H = this.hold; if (H.mix < 1) { H.mix = min(1, H.mix + h / H.wait); const k = H.mix * H.mix * (3 - 2 * H.mix); H.x = H.fx + (H.gx - H.fx) * k; H.y = H.fy + (H.gy - H.fy) * k; H.z = H.fz + (H.gz - H.fz) * k; const s = H.q0[0] * H.q1[0] + H.q0[1] * H.q1[1] + H.q0[2] * H.q1[2] + H.q0[3] * H.q1[3] < 0 ? -1 : 1; for (let i = 0; i < 4; i++) H.q[i] = H.q0[i] * (1 - k) + H.q1[i] * k * s; unit(H.q); this.keepOut(this.held); } }
    for (let i = live.length - 1; i >= 0; i--) { const t = live[i]; if (t === this.held) this.swing(t, h); else if (this.odd) this.swing(t, 2 * h); } // alone: every other step
    for (let i = live.length - 1; i >= 0; i--) if (live[i] === this.held || this.odd) this.knock(live[i], h); if (p) this.brush(h, p);
  }
  /** While player.update does not run (a menu, a letter) the swinging goes on, he on it. */
  run(dt, p) {
    if (!this.live.length) return; this.due = min(.1, this.due + dt); this.hush = true; if (this.held) this.pump(0, 0); while (this.due >= 1 / 120) { this.due -= 1 / 120; this.step(1 / 120, null); } this.hush = false;
    if (this.held) { this.put(p); p.ox = p.x; p.oy = p.y; p.oz = p.z; p.pos.set(p.x, p.y, p.z); }
  }
  /** All hangs still at once, he with it: behind a sheet that covers the picture. */
  quiet(p) {
    for (let i = this.live.length - 1; i >= 0; i--) { const t = this.live[i]; if (t !== this.held) { this.sleep(t); continue; } const psi = Math.atan2(t.q[1], t.q[3]); for (let k = 0; k < 4; k++) was[k] = t.q[k]; t.q[0] = t.q[2] = 0; t.q[1] = sin(psi); t.q[3] = cos(psi); this.hang(t); this.seat(t); if (this.inside(t) > .02) { for (let k = 0; k < 4; k++) t.q[k] = was[k]; this.hang(t); } t.wx = t.wy = t.wz = t.tw = t.dipV = 0; this.put(p); p.pos.set(p.x, p.y, p.z); }
  }
  /** On the way to his place he does not slip through the ball. */
  keepOut(t) { const H = this.hold; if (!t.round) return; spun(H.q, 0, 1, 0); const u = clamp((-t.long - H.y) * O.y - H.x * O.x - H.z * O.z, .3, 1.5), x = H.x + O.x * u, y = H.y + O.y * u + t.long, z = H.z + O.z * u, d = Math.hypot(x, y, z), r = t.r + (u > .31 ? T.body : 0); if (d < r - .02 && d > .01) { const k = (r - d) / d; H.x += x * k; H.y += y * k; H.z += z * k; } }

  /** What he touches gives way, spins a little; the nearest one goes to this.hit. */
  brush(h, p) {
    const c = this.hit; c.toy = null; c.gap = T.reach; const H = this.hold, held = this.held; let ax = p.x, ay = p.y + R, az = p.z, bx = p.x, by = p.y + 1.4, bz = p.z; if (held) { ax = held.x + H.px + H.ux * .4; ay = held.y + H.py + H.uy * .4; az = held.z + H.pz + H.uz * .4; bx = ax + H.ux; by = ay + H.uy; bz = az + H.uz; }
    const vx = (p.x - p.ox) / h, vy = (p.y - p.oy) / h, vz = (p.z - p.oz) / h, fast = vx * vx + vy * vy + vz * vz > 2500; // (a new place, not a speed)
    for (let i = 0; i < this.nearCount; i++) {
      const t = this.near[i]; if (t === held) continue; const m = t.long, X = t.x + t.dx * m - ax, Y = t.y + t.dy * m - ay - .5, Z = t.z + t.dz * m - az, far = (t.b - t.a) / 2 + t.r + 1.5; if (X * X + Y * Y + Z * Z > far * far) continue;
      nearest(ax, ay, az, bx, by, bz, t.x + t.dx * t.a, t.y + t.dy * t.a, t.z + t.dz * t.a, t.x + t.dx * t.b, t.y + t.dy * t.b, t.z + t.dz * t.b); const gap = O.d - R - t.r; if (gap >= T.reach) continue;
      const l = O.d; let nx = l > .01 ? (O.bx - O.ax) / l : 0, ny = l > .01 ? (O.by - O.ay) / l : 1, nz = l > .01 ? (O.bz - O.az) / l : 0; if (gap < c.gap) { c.toy = t; c.gap = gap; c.nx = nx; c.ny = ny; c.nz = nz; c.y = O.ay + ny * R - p.y; }
      if (gap >= 0 || fast) continue; if (!t.awake) { if (this.live.length >= T.awake + 6) continue; this.wake(t); } t.over = 0; t.still = 0;
      const f = Math.hypot(nx, nz); if (f < .6) { let qx = nx, qz = nz; const v = Math.hypot(vx, vz); if (v > 1) { qx = vx / v; qz = vz / v; } else if (f > .05) { qx /= f; qz /= f; } else { qx = 1; qz = 0; } nx += qx * .7; nz += qz * .7; const k = 1 / Math.hypot(nx, ny, nz); nx *= k; ny *= k; nz *= k; } // over or under him: off to where he goes
      const x = O.bx - nx * t.r - t.x, y = O.by - ny * t.r - t.y, z = O.bz - nz * t.r - t.z, to = vx * nx + vy * ny + vz * nz, v = this.speedAt(t, x, y, z, nx, ny, nz) - to * (p.grounded ? T.gives + (1 - T.gives) * clamp(max((to / (Math.hypot(vx, vz) + .1) - .75) * 6, (-gap - .1) * 10), 0, 1) : 1); if (v < 0 && !(t === this.left && this.time < this.leftAt + .3)) { /* (letting go sets him upright: that is no blow, recoil() has its share already) */ this.kick(t, x, y, z, nx, ny, nz, (p.grounded ? -1 : -1.15) * v); if (v < -3) this.sound(t, -v * .6); }
      this.kick(t, x, y, z, nx, ny, nz, min(.4, -gap) * 14 * h * 8); // out of him
      const sx = t.dy * nz - t.dz * ny, sy = t.dz * nx - t.dx * nz, sz = t.dx * ny - t.dy * nx; t.tw += clamp((vx * sx + vy * sy + vz * sz) / t.r * -T.spin - t.tw, -4, 4) * min(1, 10 * h);
    }
  }

  // ---------------- taking hold, letting go
  /** He takes hold of it, coming with his speed. false: there is no room for him. */
  grab(t, p) {
    const H = this.hold, q = t.q; this.wake(t); this.held = t; const px = p.x - t.x, py = p.y - t.y, pz = p.z - t.z, psi = 2 * Math.atan2(q[1], q[3]);
    back(q, px, py, pz); H.fx = H.x = O.x; H.fy = H.y = O.y; H.fz = H.z = O.z; yawQ[0] = yawQ[2] = 0; yawQ[1] = sin(p.yaw / 2); yawQ[3] = cos(p.yaw / 2); step[0] = -q[0]; step[1] = -q[1]; step[2] = -q[2]; step[3] = q[3]; mul(H.q0, step, yawQ); for (let i = 0; i < 4; i++) H.q[i] = H.q0[i]; H.h0 = p.yaw - psi;
    back(q, px, py + .9, pz); let ex = O.x, ez = O.z; const f = Math.hypot(ex, ez), high = H.fy + t.long; if (f < .25) { ex = -sin(H.h0); ez = -cos(H.h0); } else { ex /= f; ez /= f; } const angle = Math.atan2(ez, ex), chest = O.y + T.chest - .9;
    const top = t.round && t.r >= T.stand && high > .55 * t.r && p.vy <= 1; let ok = false; H.mix = 1; const room = t.shapes.length > 0; let own = 0; if (room) { this.held = null; own = this.inside(t); this.held = t; } // (its bough presses it against a present: that is no reason to refuse him)
    for (let on = top ? 1 : 0; on >= 0 && !ok; on--) for (let k = 0; k < 9 && !ok; k++) { this.place(t, angle + (k & 1 ? 1 : -1) * Math.ceil(k / 2) * .75, on === 1, chest); H.x = H.gx; H.y = H.gy; H.z = H.gz; for (let i = 0; i < 4; i++) H.q[i] = H.q1[i]; if (room) { this.seat(t); this.inside(t); } ok = !room || hit.deep < own + .02 && hit.him < .06; }
    if (!ok) { this.held = null; return false; }
    // his speed goes over into the swing
    const cx = px, cy = py + T.middle, cz = pz, vx = p.vx, vy = p.vy, vz = p.vz, lone = t.m * (t.long * t.long + .4 * t.r * t.r); this.seat(t); const cc = H.cx ** 2 + H.cy ** 2 + H.cz ** 2, al = H.cx * t.dx + H.cy * t.dy + H.cz * t.dz, wide = max(0, cc - al * al), I = lone + cc - .5 * wide + .25;
    let x = (cy * vz - cz * vy) * T.take + lone * t.wx, y = (cz * vx - cx * vz) * T.take + lone * t.wy, z = (cx * vy - cy * vx) * T.take + lone * t.wz; const d = x * t.dx + y * t.dy + z * t.dz; x = (x - d * t.dx) / I; y = (y - d * t.dy) / I; z = (z - d * t.dz) / I;
    const S = Math.hypot(t.dx * t.m * t.long + H.cx, t.dy * t.m * t.long + H.cy, t.dz * t.m * t.long + H.cz), less = this.calm ? T.calm : 1, most = sqrt(2 * T.heavy * S / I * (1 - cos(T.most * less))), w = Math.hypot(x, y, z), k = w > 1e-6 ? most * Math.tanh(w * less / most) / w : 0; t.wx = x * k; t.wy = y * k; t.wz = z * k; if (p.ownJump) this.leap(t, p, S * T.heavy / I, less); t.tw = clamp(t.tw * .3 + d / (t.m * .5 * t.r * t.r + wide + .15) * .5, -2.2, 2.2);
    if (!t.sag) ; else if (this.limbs.still) t.dipV += max(0, -vy) * T.dipTake; else if (t.k) this.limbs.push(t.k, t.out, vx * .4, vy, vz * .4);
    H.mix = 0; H.x = H.fx; H.y = H.fy; H.z = H.fz; for (let i = 0; i < 4; i++) H.q[i] = H.q0[i]; { const far = Math.hypot(H.gx - H.fx, H.gy - H.fy, H.gz - H.fz); H.wait = max(clamp(far / 8, .1, .26), min(far / 15, .38)); } /* a long way (from under a big ball up its side) takes longer, but less than FEEL.toyFirm */ H.pumpX = H.pumpZ = 0; this.seat(t); this.inside(t); t.deep = hit.deep; this.put(p); return true;
  }
  /** He jumped at it: the way he jumped, the first swing goes out as far as T.leap. */
  leap(t, p, pull, less) {
    const H = this.hold; let x = p.vx, z = p.vz, l = Math.hypot(x, z); if (l < 2) { x = p.wx || p.jx || 0; z = p.wz || p.jz || 0; l = Math.hypot(x, z); if (l < .1) return; } x /= l; z /= l;
    const L = t.m * t.long, now = Math.atan2((t.dx * L + H.cx) * x + (t.dz * L + H.cz) * z, -t.dy * L - H.cy), e = 2 * pull * (cos(now) - cos(T.leap * less * (H.type === 2 ? .6 : 1))), v = e > 0 ? sqrt(e) - t.wz * x + t.wx * z : 0; if (v > 0) { t.wx -= z * v; t.wz += x * v; }
  }
  /** Where he holds on: angle: from which side; on: stands on top; chest: how high he came against it. */
  place(t, angle, on, chest) {
    const H = this.hold, ex = cos(angle), ez = sin(angle); let lean = 0, x, y;
    if (on) { H.type = 2; const f = min(T.foot, t.r * .4), up = sqrt(t.r * t.r - f * f); x = f; y = -t.long + up; lean = .08; }
    else if (t.round) { H.type = 0; const a = T.hugSmall + (T.hugBig - T.hugSmall) * clamp((t.r - .7) / 1.7, 0, 1), d = t.r + T.body; lean = PI / 2 - a; x = d * sin(a) + T.chest * cos(a); y = -t.long + d * cos(a) - T.chest * sin(a); }
    else { H.type = 1; const lo = -t.b, hi = -t.a + min(.2, .3 * (t.b - t.a)); x = t.r + T.bodyThin; y = clamp(chest, min(lo + .35, hi), hi) - T.chest; }
    H.r = t.r; H.lean = lean; H.gx = ex * x; H.gy = y; H.gz = ez * x; H.h1 = Math.atan2(-ex, -ez); const a = H.h1 / 2, b = lean / 2; H.q1[0] = cos(a) * sin(b); H.q1[1] = sin(a) * cos(b); H.q1[2] = -sin(a) * sin(b); H.q1[3] = cos(a) * cos(b);
    H.cap = t.round ? t.long - t.r : t.a; H.high = y; H.ahead = on ? x : t.r + (t.round ? T.body : T.bodyThin); H.mid = T.chest; H.low = -t.b - (t.round ? t.r : 0) - y; // for the figure: glass and feet below the knot; the middle of what he hugs: so far before him, so high; its lower end over his feet
  }
  /** Puts the player where it has carried him: feet, yaw; hold.tilt: how his body leans besides. */
  put(p) {
    const t = this.held, H = this.hold, k = H.mix * H.mix * (3 - 2 * H.mix), psi = 2 * Math.atan2(t.q[1], t.q[3]); this.seat(t); { const c = cos(psi), s = sin(psi); H.mx = t.x + H.x * c + H.z * s; H.my = t.y + H.y; H.mz = t.z - H.x * s + H.z * c; } /* if it hung straight: for the camera */ p.x = t.x + H.px; p.y = t.y + H.py; p.z = t.z + H.pz; p.yaw = H.yaw = turned(H.h0 + turned(H.h1 - H.h0) * k + psi);
    mul(body, t.q, H.q); yawQ[0] = yawQ[2] = 0; yawQ[1] = -sin(p.yaw / 2); yawQ[3] = cos(p.yaw / 2); mul(H.tilt, yawQ, body); if (H.tilt[3] < 0) for (let i = 0; i < 4; i++) H.tilt[i] = -H.tilt[i];
    const wx = t.wx + t.tw * t.dx, wy = t.wy + t.tw * t.dy, wz = t.wz + t.tw * t.dz, s = sin(p.yaw), c = cos(p.yaw); H.vx = wy * H.cz - wz * H.cy + t.vx; H.vy = wz * H.cx - wx * H.cz + t.vy; H.vz = wx * H.cy - wy * H.cx + t.vz; H.kick = H.vx * s + H.vz * c; H.side = H.vx * c - H.vz * s;
  }
  pump(x, z) { this.hold.pumpX = x; this.hold.pumpZ = z; }
  /** Lets go: upright in the air, his middle where it was, with the speed of the swing; the bough springs back. */
  let(p) { const t = this.held, H = this.hold; if (!t) return; this.put(p); p.x = t.x + H.px + H.ux * T.middle; p.y = t.y + H.py + (H.uy - 1) * T.middle; p.z = t.z + H.pz + H.uz * T.middle; p.vx = H.vx; p.vy = H.vy; p.vz = H.vz; this.held = null; this.left = t; this.leftAt = this.time; t.still = 0; t.over = 0; this.inside(t); t.deep = hit.deep; if (this.limbs.still) t.dipV -= 1.2; else if (t.k) this.limbs.push(t.k, t.out, 0, 2, 0); }
  /** He pushes off: it goes the other way. */
  recoil(t, vx, vz, p) {
    const x = t.dx * t.long, y = t.dy * t.long, z = t.dz * t.long, v = Math.hypot(vx, vz); if (v < .5) return; let kx = -vx / v, kz = -vz / v;
    if (t.round || p.amount >= .3) { const X = p.x - t.x - x, Z = p.z - t.z - z, l = Math.hypot(X, Z) || 1, to = (kx * X + kz * Z) / l; if (to > 0) { kx -= X / l * to; kz -= Z / l * to; } const s = this.speedAt(t, x, y, z, X / l, 0, Z / l); if (s > 0) this.kick(t, x, y, z, X / l, 0, Z / l, -s); } // (never into him: his hands and boots hold it off)
    this.kick(t, x, y, z, kx, 0, kz, min(5, .5 * v));
  }
  /** The toy he has just left (p.past; a thin one only when the thumb was pushed) lies in his way (wx, wz): over its shoulder, beside the thread, or as far round its side as he does not rise over it. -> p.sideX, sideZ: to which side; p.sideV: so fast, u/s. false: past it (then p.round goes). */
  skirt(p, wx, wz, h) {
    const t = p.past, m = this.beside(t, p), X = p.x - t.x - t.dx * m, Z = p.z - t.z - t.dz * m; let l = Math.hypot(wx, wz); if (l < 1) { wx = p.vx; wz = p.vz; l = Math.hypot(wx, wz); if (l < .5) return false; } wx /= l; wz /= l;
    const ahead = -X * wx - Z * wz; if (ahead < -t.r - .5 || this.time > this.leftAt + 1.2) { p.round = false; return false; } if (ahead < -.3) return false;
    let sx = -wz, sz = wx, off = X * sx + Z * sz; if (p.sideX * sx + p.sideZ * sz < 0 || !(p.sideX || p.sideZ) && this.shut(p, t, sx, sz, off)) { sx = -sx; sz = -sz; off = -off; } p.sideX = sx; p.sideZ = sz;
    const s = max(0, ahead) / max(T.brisk, p.vx * wx + p.vz * wz), y = p.y - t.y + p.vy * s - 15 * s * s, top = y + .35 - t.dy * t.a, low = t.dy * t.b - y - 1.45, up = max(0, top, low), r = t.r + T.skirt, need = max(T.thread, up < r ? sqrt(r * r - up * up) : 0); // where he will be when he is beside it
    p.sideV = clamp((need - off) / max(.05, s), 0, T.aside); return p.sideV > 0;
  }
  /** Which side? Where he is already, where he swings to; not where something stands. true: the other one */
  shut(p, t, sx, sz, off) {
    const free = q => this.solids.free(t.x + t.dx * t.long + sx * q, p.y + .6, t.z + t.dz * t.long + sz * q), d = t.r + .5, a = free(d), b = free(-d); if (a !== b) return b; return off + (p.vx * sx + p.vz * sz) * .1 < 0;
  }
  /** The place on the toy's middle line beside his middle (a ball has only one). */
  beside(t, p) { return clamp((p.x - t.x) * t.dx + (p.y + .9 - t.y) * t.dy + (p.z - t.z) * t.dz, t.a, t.b); }
  /** He slides along the glass, never into it; and when it swings back it stops at him. */
  outside(p) {
    if (this.time > this.leftAt + 1.2) { p.past = null; p.round = false; return; } const t = p.past, m = this.beside(t, p), x = t.dx * m, y = t.dy * m, z = t.dz * m, X = p.x - t.x - x, Z = p.z - t.z - z, Y = p.y - t.y - y, up = Y + .35 > 0 ? Y + .35 : Y + 1.45 < 0 ? Y + 1.45 : 0, d = Math.hypot(X, up, Z), deep = t.r + T.skirt - d; if (deep <= 0 || d < .05) return;
    const nx = X / d, ny = up / d, nz = Z / d, k = min(deep, .12); p.x += nx * k; p.y += ny * k; p.z += nz * k; const up_ = t.vx * nx + t.vy * ny + t.vz * nz, s = this.speedAt(t, x, y, z, nx, ny, nz) - up_; let v = p.vx * nx + p.vy * ny + p.vz * nz; if (s > max(0, v)) this.kick(t, x, y, z, nx, ny, nz, max(0, v) - s); v -= max(0, up_); if (v < 0) { const up = p.vy; p.vx -= nx * v; p.vy -= ny * v; p.vz -= nz * v; if (p.vy > up && p.vy > 3) p.vy = max(up, 3); }
  }

  // ---------------- jumping toward one
  /** The toy he means with this jump, in the direction (wx, wz) within `cone`. up, down: the pull on him; fast: in the air; not: the one he comes from. Also this.turn, the angle, and this.when, the time. */
  mean(p, wx, wz, cone, up, down, fast, not) {
    let best = null; this.cost = 1e9; for (const t of this.all) {
      if (t === not) continue; const x = t.x + t.dx * t.long - p.x, y = t.y + t.dy * t.long - p.y, z = t.z + t.dz * t.long - p.z, d = Math.hypot(x, z), half = (t.b - t.a) / 2 + t.r * .75; if (d > 13 + t.r || y - half > 5.5 || y + half < -7 || d < .2 || !this.is(t)) continue;
      const turn = Math.acos(clamp((x * wx + z * wz) / d, -1, 1)) - Math.asin(min(.5, t.r * .4 / d)); if (turn > cone) continue; const far = d - t.r - .5; let when = 0;
      for (let s = .05; s < 1.15; s += .05) { const top = p.vy > 0 ? p.vy / up : 0, f = s < top ? p.vy * s - up * s * s / 2 : p.vy > 0 ? p.vy * top / 2 - down * (s - top) ** 2 / 2 : p.vy * s - down * s * s / 2; if (far <= fast * s && f + 1.6 > y - half && f + .3 < y + half) { when = s; break; } } if (!when) continue;
      const cost = max(0, turn) / cone + d * .13; if (cost >= this.cost) continue; const l = Math.hypot(d, y - 1) || 1, s = this.solids; if (s && l > t.r + .6 && s.ray(p.x, p.y + 1, p.z, x / l, (y - 1) / l, z / l, l - t.r, .2) < l - t.r - .3) continue; this.cost = cost; this.turn = max(0, turn); this.when = when; best = t;
    }
    return best;
  }

  // ---------------- letters, rays
  /** The toy a place (at rest) lies on, or null. */
  of(x, y, z, all = this.all) {
    let on = null, least = 1e9; for (const t of all) { const X = x - t.rx, Y = y - t.ry, Z = z - t.rz, far = t.b + t.r + .3; if (X * X + Y * Y + Z * Z > far * far) continue; const side = Math.hypot(X, Z), gap = (Y > .05 ? 9 /* over the knot: the branch */ : -Y < t.a - t.r ? max(side - .22, 0) /* thread, cap */ : Math.hypot(side, Y + clamp(-Y, t.a, t.b)) - t.r) - t.loose; if (gap < 0 && gap < least) { least = gap; on = t; } } return on;
  }
  /** Where that place is just now; side: it is a direction. */
  now(t, x, y, z, into, side = false) { if (side) spun(t.q, x, y, z); else { spun(t.q, x - t.rx, y - t.ry, z - t.rz); O.x += t.x; O.y += t.y; O.z += t.z; } into.x = O.x; into.y = O.y; into.z = O.z; return into; }
  /** A ray against all as it hangs just now. rays(o, d, max): the one of world.js, for the room at rest. On a toy that moves the answer also has `rest` and `side`, place and normal when it hangs still: a letter keeps those. */
  cast(rays, o, d, most, plain = rays /* the room at rest, without bent branches: a toy that swings is looked for in its own rest */) {
    if (!this.live.length) return rays(o, d, most); const A = this.met ??= { point: o.clone(), normal: o.clone(), rest: o.clone(), side: o.clone(), distance: 0, toy: null }, B = this.met2 ??= { point: o.clone(), normal: o.clone(), distance: 0 }, from = this.from ??= o.clone(), dir = this.dir ??= o.clone();
    let past = 0, h = rays(o, d, most); while (h && this.of(h.point.x - (h.gone?.x || 0), h.point.y - (h.gone?.y || 0), h.point.z - (h.gone?.z || 0), this.live)) { past += h.distance + .04; h = past < most ? rays(from.copy(o).addScaledVector(d, past), d, most - past) : null; } // not there now: on behind it
    if (h && past) { B.point.copy(h.point); B.normal.copy(h.normal); B.gone = h.gone; B.distance = past + h.distance; h = B; } let best = h ? h.distance : most, on = null;
    for (const t of this.live) {
      const x = o.x - t.x - t.dx * t.long, y = o.y - t.y - t.dy * t.long, z = o.z - t.z - t.dz * t.long, r = t.long + t.r * .4, b = x * d.x + y * d.y + z * d.z, q = b * b - x * x - y * y - z * z + r * r; if (q < 0) continue; let s = max(0, -b - sqrt(q)); const end = min(best, -b + sqrt(q));
      back(t.q, d.x, d.y, d.z); dir.set(O.x, O.y, O.z); for (let k = 0; k < 4 && s < end; k++) { // the ray as the toy sees it
        back(t.q, o.x + d.x * s - t.x, o.y + d.y * s - t.y, o.z + d.z * s - t.z); from.set(O.x + t.rx, O.y + t.ry, O.z + t.rz); const g = plain(from, dir, end - s); if (!g) break; s += g.distance;
        if (this.of(g.point.x, g.point.y, g.point.z, this.live) === t) { best = s; on = t; A.rest.copy(g.point); A.side.copy(g.normal); break; } s += .04; }
    }
    if (!on) return h; A.toy = on; A.distance = best; A.point.copy(d).multiplyScalar(best).add(o); this.now(on, A.side.x, A.side.y, A.side.z, A.normal, true); return A;
  }
}
