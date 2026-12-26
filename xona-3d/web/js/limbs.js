// How the branches of the fir give way: the hard ones he climbs sink under him and spring back when he leaves, the soft boughs are pushed aside, pulled down by a toy that somebody holds, and swing out again.
// Only numbers: no three.js and no page, so it runs in a plain JavaScript shell. Lengths in u, times in s. What nobody touches sleeps and costs nothing; nothing is made while it runs.
// Which branch: k > 0 a hard one (its place in tree.glb's list + 1, the same number as in the shaders and in Shape.limb), k < 0 a soft one (-(number of its stem + 1), as tree.userData.hang.on() says).
// out: how far from the trunk's end of it, in u for hard ones, 0..1 for soft ones (as aHang.y).

/** Everything that can be tuned. The first line of each half matters most. */
export const BEND = {
  // hard branches: straight, they tilt about the trunk
  tilt: .07, beat: 2.4, under: .3, free: .16,   // he stands on the tip: it sinks by so much of its length (.07 = 4 degrees); so many times a second does one of 8 u swing (longer: slower); how fast that dies away with him on it and without (1 = never swings back)
  hang: 1.2, kick: .24, dip: 1.9, side: .22,    // hanging pulls more than standing; what of his speed goes into it when he lands; how hard he pushes off (u/s); how much of a push goes sideways
  most: .115, loaded: .84, tremble: .1,         // never further than so much of its length; slower by so much while he is on it; how far its needles tremble (u)
  // soft boughs: they bend, the tip most
  soft: .062, softBeat: 1.25, softUnder: .3, softFree: .13,   // the same four, for a bough of 20 u
  softMost: .15, heavy: .16,                    // never further; how much of a push gets through to the tip
  reach: 3.4, give: 5.5, drag: 1.5, shock: .1,  // he brushes what is closer to him than that; how hard it gives way, how much of his speed it takes along, how much of a landing reaches it
  // the green close round him, wherever along a bough it grows: it gives way together, like grass where somebody walks, and swings back when he stops
  wake: .05, wakeBeat: 1.35, wakeFree: .17, wakeMost: .75, wakeShock: .16, wakeNear: 3, wakeFar: 11,   // how far for every u/s of his speed; how fast and how long it swings; never further (u); how much of a landing goes into it; full so close to him, nothing beyond
  // thick green to hold on to, where no branch is in reach and he would fall
  grasp: 1.2, graspLow: 1.1, graspHigh: 2.7, graspSide: 1.5, graspUp: 2.2, graspFrom: .3, graspTo: .84, graspSteep: .7, graspWait: .35, graspRun: 2, graspClear: 1.2, graspDeep: 6,   // he falls faster than that (u/s); how far over his feet and to the side it may be; so much higher than where he jumped (over his feet there); which part of a bough, how steep at most; pushing on for so long pulls him up; hand over hand, u/s; nothing hard so close to where this jump would go on, down to so far under where he jumped
  // all of them
  calm: .45, quiet: .0025,                      // so much is left of every swing for whoever wants less motion; slower than this (u per step of 1/120 s, about) it falls asleep
};
const B = BEND, LEAST = .14, TAU = Math.PI * 2, NEAR = 7, clamp = (v, a, b) => v < a ? a : v > b ? b : v;

export class Limbs {
  /** solids: player.js's Solids (its shapes move with the picture); branches: rows x y z dx dy dz length ... of tree.glb; stems: tree.js's list of soft ones { n, next, from, len, curve, end }, or nothing. */
  constructor(solids, branches, stems = null) {
    const n = this.hard = branches.length, m = this.soft = stems ? stems.n : 0, all = n + m, F = k => new Float64Array(k); this.calm = false; this.stems = stems; this.solids = solids;
    this.x = F(all); this.y = F(all); this.z = F(all); this.vx = F(all); this.vy = F(all); this.vz = F(all);   // where the tip is now, seen from its place at rest, and how fast it moves
    this.gx = F(all); this.gy = F(all); this.gz = F(all);                                                  // how far it moved in the last step
    this.lx = F(all); this.ly = F(all); this.lz = F(all); this.hx = F(all); this.hy = F(all); this.hz = F(all);  // what pulls at it in this step, and in the last one
    this.shake = F(all); this.len = F(all); this.own = new Int32Array(all); this.up = new Uint8Array(all); this.list = new Int32Array(all); this.n = 0; // up: awake; list: those that are
    this.held = new Uint8Array(all); this.pull = new Int32Array(all); this.was = new Int32Array(all); this.np = this.nw = 0; this.when = new Uint32Array(all); this.steps = 1;   // what is pulled at now, and what was in the last step; in which step each one moved last
    this.told = new Uint8Array(all); this.news = new Int32Array(all); this.fresh = 0;                          // what the picture has not seen yet
    this.rx = F(all); this.ry = F(all); this.rz = F(all); this.ax = F(all); this.ay = F(all); this.az = F(all); this.shape = new Array(n).fill(null); // root, direction, hard shape
    branches.forEach((b, i) => { this.rx[i] = b[0]; this.ry[i] = b[1]; this.rz[i] = b[2]; this.ax[i] = b[3]; this.ay[i] = b[4]; this.az[i] = b[5]; this.len[i] = b[6]; this.own[i] = i; });
    for (let s = 0, bough = 0, next = 0; s < m; s++) { if (s === next) { bough = s; next = stems.next[s]; } this.own[n + s] = n + bough; this.len[n + s] = stems.len[bough]; } // a side branch goes with its bough
    this.rest = F(n * 6); this.lever = F(n * 2); if (solids) this.match();
    this.him = { x: 1e9, y: 0, z: 0, vx: 0, vy: 0, vz: 0, on: false, swings: false }; this.wait = 0; this.close = new Int32Array(NEAR); this.closeT = F(NEAR); this.closeD = F(NEAR); this.nc = 0; this.sx = 1e9; this.sy = this.sz = 0;
    this.puff = { n: 0, k: 0, out: 0, strength: 0 }; this.rustle = 0; this.grip = this.gripX = this.gripZ = 0; this.hand = null; /* the bough he holds: number of its stem + 1, on which side he hangs, and where */ this.ux = this.uy = this.uz = 0; this.wx = this.wy = this.wz = 0; this.blows = false; // ux: how far the green round him is moved. For the picture: a landing on a branch with snow; how much the green round him trembles
  }
  /** finds the hard shape of every branch */
  match() {
    for (const s of this.solids.all) {
      if (s.tag !== 'Branch' || !s.round) continue; let best = .25, on = -1;
      for (let i = 0; i < this.hard; i++) { const x = s.ax - this.rx[i], y = s.ay - this.ry[i], z = s.az - this.rz[i], t = x * this.ax[i] + y * this.ay[i] + z * this.az[i], off = Math.hypot(x - this.ax[i] * t, y - this.ay[i] * t, z - this.az[i] * t) + 2 * (1 - s.dx * this.ax[i] - s.dz * this.az[i]); if (t > -.5 && t < 3 && off < best) { best = off; on = i; } }
      if (on < 0) continue; const i = on, o = i * 6; s.limb = i + 1; this.shape[i] = s; this.rest.set([s.ax, s.ay, s.az, s.bx, s.by, s.bz], o);
      for (let e = 0; e < 2; e++) this.lever[i * 2 + e] = ((this.rest[o + e * 3] - this.rx[i]) * this.ax[i] + (this.rest[o + e * 3 + 1] - this.ry[i]) * this.ay[i] + (this.rest[o + e * 3 + 2] - this.rz[i]) * this.az[i]) / this.len[i];
    }
  }

  // ---- its number here; how much of the tip's way a point goes (hard: straight, soft: bent)
  index(k) { return k > 0 ? k - 1 : this.own[this.hard - k - 1]; }
  part(k, out) {
    if (k > 0) return clamp(out / this.len[k - 1], 0, 1.05); const s = -k - 1, i = this.hard + s, t = this.own[i] === i ? clamp(out, 0, 1) : this.stems.from[s]; return t * t;
  }
  /** How far out a point lies on a hard branch. */
  outOf(k, x, y, z) { const i = k - 1; return (x - this.rx[i]) * this.ax[i] + (y - this.ry[i]) * this.ay[i] + (z - this.rz[i]) * this.az[i]; }
  /** By how much the point `out` on the branch k is moved just now -> into.x .y .z */
  at(k, out, into, lee = false) { // lee: without the wind of his passing
    const i = this.index(k), q = this.part(k, out); into.x = this.x[i] * q; into.y = this.y[i] * q; into.z = this.z[i] * q;
    if (k < 0 && this.blows && !lee) { const c = (-k - 1) * 12, C = this.stems.curve, t = out, g = this.green(C[c] + t * (C[c + 3] + t * (C[c + 6] + t * C[c + 9])), C[c + 1] + t * (C[c + 4] + t * (C[c + 7] + t * C[c + 10])), C[c + 2] + t * (C[c + 5] + t * (C[c + 8] + t * C[c + 11]))); into.x += this.ux * g; into.y += this.uy * g; into.z += this.uz * g; }
    return into;
  }
  /** A place on a soft bough as it is now, and which way the bough goes there -> into.x y z, dx dz (level, length 1), steep, rest (its height at rest) */
  place(k, t, into) {
    const c = (-k - 1) * 12, C = this.stems.curve; this.at(k, t, into); const x = C[c + 3] + t * (2 * C[c + 6] + t * 3 * C[c + 9]), y = C[c + 4] + t * (2 * C[c + 7] + t * 3 * C[c + 10]), z = C[c + 5] + t * (2 * C[c + 8] + t * 3 * C[c + 11]), l = Math.sqrt(x * x + z * z) || 1;
    into.x += C[c] + t * (C[c + 3] + t * (C[c + 6] + t * C[c + 9])); into.rest = C[c + 1] + t * (C[c + 4] + t * (C[c + 7] + t * C[c + 10])); into.y += into.rest; into.z += C[c + 2] + t * (C[c + 5] + t * (C[c + 8] + t * C[c + 11])); into.dx = x / l; into.dz = z / l; into.steep = Math.abs(y) / l; return into;
  }
  /** The thick green his hands can reach from there (x y z: his feet), at least as high as `least` at rest -> into.k (0: none), into.out */
  bunch(x, y, z, least, into) {
    let best = B.graspSide; into.k = 0;
    for (let j = 0; j < this.nc; j++) {
      const s = this.close[j] - this.hard, k = -s - 1, L = this.stems.len[s]; if (L < 8 || this.stems.far[s] === 1) continue; /* far 1: drawn only while the camera is far away */ let t = clamp(this.closeT[j], B.graspFrom, B.graspTo);
      for (let i = 0; i < 3; i++) { this.place(k, t, into); t = clamp(t + ((x - into.x) * into.dx + (z - into.z) * into.dz) / L, B.graspFrom, B.graspTo); }
      this.place(k, t, into); const up = into.y - y, d = Math.hypot(into.x - x, into.z - z); if (d < best && up > B.graspLow && up < B.graspHigh && into.rest > least && into.steep < B.graspSteep) { best = d; into.near = k; into.out = t; }
    }
    if (best < B.graspSide) { into.k = into.near; this.place(into.k, into.out, into); } return into.k;
  }
  /** How much of ux uy uz a place in the green gets: the same sum as gust_() in tree.js. Close to the trunk the wood is stiff. */
  green(x, y, z) { const h = this.him, d = Math.sqrt((x - h.x) ** 2 + (y - h.y) ** 2 + (z - h.z) ** 2), s = (a, b, v) => { v = clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }; return (1 - s(B.wakeNear, B.wakeFar, d)) * s(1.5, 8, Math.sqrt(x * x + z * z)); }
  /** Where he runs, jumps or falls the green goes along with him a little, and swings back. */
  blow(h) {
    const p = this.him, inside = p.x * p.x + p.z * p.z < 1900 && p.y < 152, k = inside && !p.swings ? B.wake * (this.calm ? B.calm : 1) : 0, x = p.vx * k, y = p.vy * k * .6, z = p.vz * k; if (!this.blows && Math.abs(x) + Math.abs(y) + Math.abs(z) < .03 && Math.abs(this.wy) < .02) return; this.blows = true;
    const f = Math.min(1, B.wakeMost / (Math.sqrt(x * x + y * y + z * z) || 1)), w = TAU * B.wakeBeat, ww = w * w, c = 2 * w * (this.calm ? .7 : B.wakeFree); this.wx += (ww * (x * f - this.ux) - c * this.wx) * h; this.wy += (ww * (y * f - this.uy) - c * this.wy) * h; this.wz += (ww * (z * f - this.uz) - c * this.wz) * h; this.ux += this.wx * h; this.uy += this.wy * h; this.uz += this.wz * h;
    const d = Math.sqrt(this.ux * this.ux + this.uy * this.uy + this.uz * this.uz), q = B.wakeMost * 1.3; if (d > q) { this.ux *= q / d; this.uy *= q / d; this.uz *= q / d; }
    if (d < .008 && Math.abs(this.wx) + Math.abs(this.wy) + Math.abs(this.wz) < .05 && Math.abs(x) + Math.abs(y) + Math.abs(z) < .03) { this.ux = this.uy = this.uz = this.wx = this.wy = this.wz = 0; this.blows = false; }
  }
  /** The same for the last step alone: who stands there goes that much further with it. */
  went(k, out, into) { const i = this.index(k), q = this.when[i] === this.steps ? this.part(k, out) : 0; into.x = this.gx[i] * q; into.y = this.gy[i] * q; into.z = this.gz[i] * q; return into; }
  /** How far the point sinks there under so much weight, when it has come to rest (hard ones). */
  sag(k, out, weight) { const q = this.part(k, out); return weight * q * q * this.len[k - 1] * B.tilt * (this.calm ? .7 : 1); }
  moves(k) { return this.up[this.index(k)] === 1; }
  /** Is it where it is at rest? */
  bent(k) { const i = this.index(k); return this.x[i] !== 0 || this.y[i] !== 0 || this.z[i] !== 0; }

  /** Something pulls at it there: to be said again in every step for as long as it does. weight 1: he stands on it; x, z: a pull to the side in the same measure. */
  load(k, out, weight, x = 0, z = 0) { const i = this.index(k), q = this.part(k, out); this.lx[i] += x * q; this.ly[i] -= weight * q; this.lz[i] += z * q; if (!this.held[i]) { this.held[i] = 1; this.pull[this.np++] = i; } }
  /** A knock, once: x, y, z in u/s, about the speed of what hits it. */
  push(k, out, x, y, z) {
    const i = this.index(k), q = this.part(k, out), hard = k > 0, g = (hard ? 1 : B.heavy) * (this.calm ? B.calm : 1), s = hard ? B.side : 1; if (Math.abs(x) + Math.abs(y) + Math.abs(z) < .05) return;
    this.vx[i] += x * q * g * s; this.vy[i] += y * q * g; this.vz[i] += z * q * g * s; this.wake(i);
  }
  /** Its needles tremble: strength 0..1. */
  stir(k, strength) { const i = this.index(k); this.shake[i] = Math.min(1, Math.max(this.shake[i], strength) + strength * .25); this.wake(i); }
  wake(i) { if (this.up[i]) return; this.up[i] = 1; this.list[this.n++] = i; }

  // ---- what he does, told by player.js
  /** He lands on a hard branch with this speed. */
  land(k, out, speed, vx, vz) { this.push(k, out, vx, -speed * B.kick, vz); this.stir(k, clamp(speed / 16, .2, 1)); this.shock(speed); if (speed > 6) { const p = this.puff; p.n++; p.k = k; p.out = out; p.strength = clamp((speed - 4) / 14, 0, 1); } }
  /** He jumps off it: first it goes down, then it springs up. */
  leave(k, out) { this.push(k, out, 0, -B.dip, 0); this.stir(k, .55); }
  /** The soft boughs round him feel a landing as well. */
  shock(speed) { this.wy -= speed * B.wakeShock * (this.calm ? B.calm : 1); if (this.nc) this.rustle = Math.max(this.rustle, clamp(speed / 14, .2, 1)); for (let j = 0; j < this.nc; j++) { const i = this.close[j]; this.vy[i] -= speed * B.shock * (1 - this.closeD[j] / B.reach) * (this.calm ? B.calm : 1); this.wake(i); } }
  /** Where he is and how fast he moves: the green gives way to him. */
  body(x, y, z, vx, vy, vz, swings = false) { const h = this.him; h.swings = swings; /* on a toy he brushes the boughs, but no wind goes with him: it would push the toy he hangs on, in time with the swing */ h.x = x; h.y = y + .9; h.z = z; h.vx = vx; h.vy = vy; h.vz = vz; h.on = true; }

  // the soft boughs closest to him, looked for ten times a second while he moves
  look() {
    const h = this.him, S = this.stems, C = S.curve, d2 = (h.x - this.sx) ** 2 + (h.y - this.sy) ** 2 + (h.z - this.sz) ** 2; if (d2 < .16) return; this.sx = h.x; this.sy = h.y; this.sz = h.z; this.nc = 0; if (h.x * h.x + h.z * h.z > 1900 || h.y > 152) return;
    for (let s = 0; s < S.n; s = S.next[s]) {
      const c = s * 12, dy = h.y - C[c + 1], L = S.len[s]; if (dy < -L * .5 || dy > L * .7) continue; let vx = C[c + 3] + C[c + 6] + C[c + 9], vz = C[c + 5] + C[c + 8] + C[c + 11]; const w = vx * vx + vz * vz, t0 = clamp(((h.x - C[c]) * vx + (h.z - C[c + 2]) * vz) / w, .02, 1); if ((h.x - C[c] - vx * t0) ** 2 + (h.z - C[c + 2] - vz * t0) ** 2 > (B.reach + 1.5) ** 2) continue;
      let best = 1e9, at = 0; for (let j = -1; j < 2; j++) { const t = clamp(t0 + j * .06, .02, 1), x = C[c] + t * (C[c + 3] + t * (C[c + 6] + t * C[c + 9])) - h.x, y = C[c + 1] + t * (C[c + 4] + t * (C[c + 7] + t * C[c + 10])) - h.y, z = C[c + 2] + t * (C[c + 5] + t * (C[c + 8] + t * C[c + 11])) - h.z, d = Math.sqrt(x * x + y * y + z * z); if (d < best) { best = d; at = t; } }
      if (best >= B.reach || at < LEAST) continue; let j = this.nc < NEAR ? this.nc++ : NEAR; while (j > 0 && this.closeD[j - 1] > best) { if (j < NEAR) { this.close[j] = this.close[j - 1]; this.closeD[j] = this.closeD[j - 1]; this.closeT[j] = this.closeT[j - 1]; } j--; } if (j < NEAR) { this.close[j] = this.hard + s; this.closeD[j] = best; this.closeT[j] = at; }
    }
  }
  brush(h) {
    const p = this.him, S = this.stems, C = S.curve, fast = Math.sqrt(p.vx * p.vx + p.vy * p.vy + p.vz * p.vz), far = this.calm ? B.calm : 1; if (fast < .5) return; // he stands there: they swing back
    for (let j = 0; j < this.nc; j++) {
      const i = this.close[j], c = (i - this.hard) * 12, t = this.closeT[j], q = t * t, near = 1 - this.closeD[j] / B.reach;
      let x = C[c] + t * (C[c + 3] + t * (C[c + 6] + t * C[c + 9])) - p.x, y = C[c + 1] + t * (C[c + 4] + t * (C[c + 7] + t * C[c + 10])) - p.y, z = C[c + 2] + t * (C[c + 5] + t * (C[c + 8] + t * C[c + 11])) - p.z; const d = Math.sqrt(x * x + y * y + z * z) || 1, g = near * h * far, away = B.give * 6 / d, k = B.drag * 6;
      this.vx[i] += (x * away + (p.vx - this.vx[i] * q) * k) * g * q; this.vy[i] += (y * away * .5 + (p.vy * .5 - this.vy[i] * q) * k) * g * q; this.vz[i] += (z * away + (p.vz - this.vz[i] * q) * k) * g * q; if (fast > 3) this.rustle = Math.max(this.rustle, Math.min(.8, near * fast / 11)); this.wake(i);
    }
  }

  /** One fixed step of 1/120 s. */
  step(h) {
    if (this.him.on && this.stems) { if ((this.wait -= h) <= 0) { this.wait = .1; this.look(); } if (this.nc) this.brush(h); this.blow(h); }
    this.steps++; if (this.rustle > 0) this.rustle = this.rustle < .02 ? 0 : this.rustle * (1 - 3 * h); const { pull, was, held, lx, ly, lz, hx, hy, hz } = this; let n = 0;
    for (let j = 0; j < this.np; j++) { const i = pull[j]; if (!this.up[i] && Math.abs(lx[i] - hx[i]) + Math.abs(ly[i] - hy[i]) + Math.abs(lz[i] - hz[i]) > .02) this.wake(i); }
    for (let j = 0; j < this.nw; j++) { const i = was[j]; if (!held[i]) this.wake(i); } // somebody has let go
    for (let j = 0; j < this.n; j++) {
      const i = this.list[j], hard = i < this.hard, L = this.len[i], loaded = this.ly[i] !== 0 || this.lx[i] !== 0 || this.lz[i] !== 0, far = this.calm ? .7 : 1;
      const w = TAU * (hard ? B.beat * Math.sqrt(8 / L) : B.softBeat * Math.sqrt(20 / L)) * (loaded ? B.loaded : 1), c = 2 * w * (this.calm ? .7 : loaded ? hard ? B.under : B.softUnder : hard ? B.free : B.softFree), a = L * (hard ? B.tilt : B.soft) * far, most = L * (hard ? B.most : B.softMost), ww = w * w;
      const x = this.x[i], y = this.y[i], z = this.z[i]; let vx = this.vx[i], vy = this.vy[i], vz = this.vz[i];
      vx += (ww * (this.lx[i] * a - x) - c * vx) * h; vy += (ww * (this.ly[i] * a - y) - c * vy) * h; vz += (ww * (this.lz[i] * a - z) - c * vz) * h;
      let nx = x + vx * h, ny = y + vy * h, nz = z + vz * h; const d = Math.sqrt(nx * nx + ny * ny + nz * nz); if (d > most) { const k = most / d; nx *= k; ny *= k; nz *= k; vx = (nx - x) / h; vy = (ny - y) / h; vz = (nz - z) / h; }
      this.shake[i] *= 1 - 3.2 * h; const still = Math.abs(vx) + Math.abs(vy) + Math.abs(vz) < B.quiet * 12 && Math.abs(nx - this.lx[i] * a) + Math.abs(ny - this.ly[i] * a) + Math.abs(nz - this.lz[i] * a) < B.quiet * 3 && this.shake[i] < .03;
      if (still) { nx = this.lx[i] * a; ny = this.ly[i] * a; nz = this.lz[i] * a; vx = vy = vz = 0; this.shake[i] = 0; this.up[i] = 0; } else this.list[n++] = i;
      this.x[i] = nx; this.y[i] = ny; this.z[i] = nz; this.gx[i] = nx - x; this.gy[i] = ny - y; this.gz[i] = nz - z; this.vx[i] = vx; this.vy[i] = vy; this.vz[i] = vz; this.when[i] = this.steps;
      if (hard) this.move(i); if (!this.told[i]) { this.told[i] = 1; this.news[this.fresh++] = i; }
    }
    this.n = n;
    for (let j = 0; j < this.nw; j++) { const i = was[j]; hx[i] = hy[i] = hz[i] = 0; } for (let j = 0; j < this.np; j++) { const i = pull[j]; hx[i] = lx[i]; hy[i] = ly[i]; hz[i] = lz[i]; lx[i] = ly[i] = lz[i] = 0; held[i] = 0; } this.pull = was; this.was = pull; this.nw = this.np; this.np = 0;
  }
  /** the hard shape goes with the picture */
  move(i) {
    const s = this.shape[i]; if (!s) return; const o = i * 6, R = this.rest, p = this.lever[i * 2], q = this.lever[i * 2 + 1], x = this.x[i], y = this.y[i], z = this.z[i];
    s.ax = R[o] + x * p; s.ay = R[o + 1] + y * p; s.az = R[o + 2] + z * p; s.bx = R[o + 3] + x * q; s.by = R[o + 4] + y * q; s.bz = R[o + 5] + z * q; s.cx = (s.ax + s.bx) / 2; s.cy = (s.ay + s.by) / 2; s.cz = (s.az + s.bz) / 2;
    const u = s.bx - s.ax, v = s.bz - s.az, f = Math.sqrt(u * u + v * v); s.dx = u / f; s.dz = v / f;
  }
}
