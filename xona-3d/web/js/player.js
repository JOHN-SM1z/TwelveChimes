// Moves the avatar: walk, run, jump, catch, hang, climb up, and hand over hand up the trunk, presents, table and chair. No rendering here, so it can be tested without a picture.
// Ported from the game's MomiqController / GrabHold, made faster and kinder for a thumb: a jump toward a branch lands on it,
// and what a jump cannot reach he catches by himself and climbs while the stick is still pushed.
import { Vector3 } from 'three';

export const FEEL = {
  walk: 7, run: 15, branchRun: 9,         // u/s at 60 % and 100 % of the stick; on branches never faster than branchRun
  accel: 60, brake: 80, airAccel: 45, aimAccel: 110, turn: 13, // u/s², u/s², u/s², u/s² toward a chosen branch, rad/s
  jumpHeight: 3.4, gravity: 30, fallFactor: 1.4, maxFall: 30, coyote: .13, buffer: .18,
  step: .6, stick: .35,                   // walks up / stays glued down this far
  hands: 1.4, catchLow: .3, catchHigh: 2.8, catchRise: 2.4, catchSide: 1.8, // holds he can catch, measured from his feet
  hangDrop: 1.9, sideGap: .25, ledgeSide: .45, ledgeInset: .6, endMargin: .5, shimmy: 2.4, pause: .35, steep: .6,
  coneBranch: 65 * Math.PI / 180, edge: .32, edgeWait: .3, edgeWaitHeld: 3, // edge care on round things: s until a new push / the same long push takes him over
  scale: { Trunk: 2, Curtain: 7, Floor: 0, Wall: 0, Glass: 0, Branch: 0, Tinsel: 0, Carpet: 0, Rail: 0 }, climb: 5, scaleDown: { Trunk: 3 }, quickDown: 1.4, waitOf: { Skirting: .6 }, under: 12.5, underSpeed: 4, // hand over hand: what he can climb (by its tag) and how fast, u/s; so many times faster downward
  wallWait: .25, wallCone: Math.cos(35 * Math.PI / 180), airCone: Math.cos(50 * Math.PI / 180), wallTop: 2.05, past: 3.6, sideways: 1.1, // starts after pushing against it for so long, so straight; in the air at once; an edge this far above his feet: pulls himself up; to the side: times the speed upward
  shortFall: 4.5, saveDown: 13, saveSpeed: 15, saveFall: 20, // the tree catches him: after a fall this deep he is steered to a branch at most so far below, so fast
};
const R = .4, H = 1.8, STEP = 1 / 120, UP = .5, SIDES = [0, .25, -.25, .5, -.5, .9, -.9, 1.3, -1.3]; // his capsule; time step; contacts with normal.y above UP carry him
const F = FEEL, clamp = (v, a, b) => v < a ? a : v > b ? b : v;
const JUMP = Math.sqrt(2 * F.gravity * F.jumpHeight), DOWN = F.gravity * F.fallFactor;
const turnTo = (from, to, most) => { let d = (to - from) % (2 * Math.PI); if (d > Math.PI) d -= 2 * Math.PI; else if (d < -Math.PI) d += 2 * Math.PI; return from + clamp(d, -most, most); };

// ---------------------------------------------------------------- shapes

const BOX = 0, CAPSULE = 1, SPHERE = 2, CONE = 3;
class Shape {
  constructor(kind, tag, surface) {
    this.kind = kind; this.tag = tag || ''; this.surface = surface || ''; this.seen = 0; this.r = 0;
    this.cx = this.cy = this.cz = 0;                                                                  // centre
    this.hx = this.hy = this.hz = 0; this.m = new Float64Array([1, 0, 0, 0, 1, 0, 0, 0, 1]); this.upright = true; // box: half sizes, its x, y, z axes
    this.ax = this.ay = this.az = this.bx = this.by = this.bz = 0; this.dx = this.dz = 0; this.len = 0; // capsule: ends, level direction, length
    this.round = false;   // something round he can walk along and hang from
    this.solid = false;   // stops the camera and the view
    this.fold = this.cup = null; this.most = 0; this.thin = 1e9; // box: the front (its +z) hangs in folds, at most so far before hz; thin: a sheet, its back has the folds too; cone: a dish, [radius, height] of its floor
    this.scale = F.scale[this.tag] ?? F.climb; // he climbs it hand over hand, u/s
  }
}

/** All colliders in a uniform grid. Shared by the player and the camera: solidsOf(colliders). */
export class Solids {
  constructor(data, cell = 8) {
    this.all = []; this.list = []; this.count = 0; this.stamp = 0; this.cell = cell;
    this.nx = this.ny = this.nz = 0; this.depth = 0; this.hit = null; // results of contact() and ray()
    const lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9], bounds = [];
    const add = (s, a, b) => { this.all.push(s); bounds.push([a, b]); for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], a[i]); hi[i] = Math.max(hi[i], b[i]); } };
    for (const b of data.boxes || []) {
      const s = new Shape(BOX, b.tag, b.surface), [x, y, z, w] = b.q || [0, 0, 0, 1], m = s.m;
      [s.cx, s.cy, s.cz] = b.c; [s.hx, s.hy, s.hz] = b.h; s.solid = b.tag !== 'Star';   /* the star must not push the lens into him: it turns to pale glass instead (tree.js) */
      m[0] = 1 - 2 * (y * y + z * z); m[1] = 2 * (x * y + z * w); m[2] = 2 * (x * z - y * w);
      m[3] = 2 * (x * y - z * w); m[4] = 1 - 2 * (x * x + z * z); m[5] = 2 * (y * z + x * w);
      m[6] = 2 * (x * z + y * w); m[7] = 2 * (y * z - x * w); m[8] = 1 - 2 * (x * x + y * y);
      s.upright = m[4] > .9995;
      if (b.fold) { s.fold = b.fold; s.most = Math.max(0, ...b.fold.d); s.thin = b.fold.t || 1e9; }
      const e = [0, 1, 2].map(i => Math.abs(m[i]) * s.hx + Math.abs(m[3 + i]) * s.hy + Math.abs(m[6 + i]) * (s.hz + s.most));
      add(s, b.c.map((v, i) => v - e[i]), b.c.map((v, i) => v + e[i]));
    }
    for (const c of data.capsules || []) {
      const s = new Shape(CAPSULE, c.tag, c.surface); [s.ax, s.ay, s.az] = c.a; [s.bx, s.by, s.bz] = c.b; s.r = c.r;
      const x = s.bx - s.ax, y = s.by - s.ay, z = s.bz - s.az, flat = Math.hypot(x, z); s.len = Math.hypot(x, y, z);
      s.cx = (s.ax + s.bx) / 2; s.cy = (s.ay + s.by) / 2; s.cz = (s.az + s.bz) / 2;
      s.round = s.len > .1 && Math.abs(y) / s.len <= F.steep && s.r <= 1.3; s.dx = flat ? x / flat : 1; s.dz = flat ? z / flat : 0;
      s.solid = !s.round && s.tag !== 'Crystal';
      add(s, c.a.map((v, i) => Math.min(v, c.b[i]) - c.r), c.a.map((v, i) => Math.max(v, c.b[i]) + c.r));
    }
    for (const c of data.spheres || []) {
      const s = new Shape(SPHERE, c.tag, c.surface); [s.cx, s.cy, s.cz] = c.c; s.r = c.r;
      add(s, c.c.map(v => v - c.r), c.c.map(v => v + c.r));
    }
    this.wires = this.all.filter(g => g.tag === 'Wire');
    for (const c of data.cones || []) { // turned things (lamp shade, bowl, bottle, pole): round about an upright axis, r[0] wide below, r[1] above
      const s = new Shape(CONE, c.tag, c.surface); [s.cx, s.cy, s.cz] = c.c; s.hy = c.h; [s.r0, s.r1] = c.r; s.r = Math.max(s.r0, s.r1); s.lean = (s.r1 - s.r0) / (2 * s.hy); s.solid = s.r > .75 && s.tag !== 'Crystal'; s.open = !!c.open; s.cup = c.cup || null;
      add(s, [s.cx - s.r, s.cy - s.hy, s.cz - s.r], [s.cx + s.r, s.cy + s.hy, s.cz + s.r]);
    }
    if (!this.all.length) { lo.fill(0); hi.fill(1); }
    this.lo = lo; this.hi = hi; this.dim = lo.map((v, i) => Math.max(1, Math.floor((hi[i] - v) / cell) + 1));
    const n = this.dim[0] * this.dim[1] * this.dim[2], sizes = new Int32Array(n + 1);
    const each = (a, b, f) => {
      const p = a.map((v, i) => this.at(v, i)), q = b.map((v, i) => this.at(v, i));
      for (let y = p[1]; y <= q[1]; y++) for (let z = p[2]; z <= q[2]; z++) for (let x = p[0]; x <= q[0]; x++) f((y * this.dim[2] + z) * this.dim[0] + x);
    };
    bounds.forEach(([a, b]) => each(a, b, i => sizes[i + 1]++));
    for (let i = 0; i < n; i++) sizes[i + 1] += sizes[i];
    this.start = sizes; const fill = sizes.slice(); this.items = new Int32Array(sizes[n]);
    bounds.forEach(([a, b], k) => each(a, b, i => { this.items[fill[i]++] = k; }));
  }
  at(v, axis) { return clamp(Math.floor((v - this.lo[axis]) / this.cell), 0, this.dim[axis] - 1); }

  /** Collects the shapes near an axis-aligned region into this.list, this.count. */
  near(x0, y0, z0, x1, y1, z1) {
    const [nx, , nz] = this.dim, a = this.at(x0, 0), b = this.at(x1, 0), c = this.at(z0, 2), d = this.at(z1, 2), e = this.at(y0, 1), f = this.at(y1, 1);
    this.stamp++; this.count = 0;
    for (let y = e; y <= f; y++) for (let z = c; z <= d; z++) for (let x = a; x <= b; x++) {
      const i = (y * nz + z) * nx + x;
      for (let k = this.start[i]; k < this.start[i + 1]; k++) { const s = this.all[this.items[k]]; if (s.seen !== this.stamp) { s.seen = this.stamp; this.list[this.count++] = s; } }
    }
    return this.count;
  }

  /** A cloth's front at the place px, py of its box: how far before the middle (z); -1e9 beside it. */
  front(s, px, py) {
    const f = s.fold, rows = f.a.length, n = f.n, v = clamp((py + s.hy) / (2 * s.hy), 0, 1) * (rows - 1), j = Math.min(rows - 2, Math.floor(v)), k = v - j, a = f.a[j] + (f.a[j + 1] - f.a[j]) * k, b = f.b[j] + (f.b[j + 1] - f.b[j]) * k;
    if (px < a - .001 || px > b + .001) return -1e9; const u = clamp((px - a) / (b - a), 0, 1) * (n - 1), i = Math.min(n - 2, Math.floor(u)), q = u - i, d = f.d, o = j * n + i;
    return s.hz + (d[o] + (d[o + 1] - d[o]) * q) * (1 - k) + (d[o + n] + (d[o + n + 1] - d[o + n]) * q) * k;
  }
  // Against a cloth with folds: looks at it to both sides of him; the way out is the middle of all it presses, so he turns softly from fold to fold.
  folded(s, x, y, z, r, h) {
    const m = s.m, rx = x - s.cx, rz = z - s.cz, px = rx * m[0] + rz * m[2], pz = rx * m[6] + rz * m[8], lo = y + r - s.cy, hi = y + h - r - s.cy; if (Math.abs(px) >= s.hx + r || pz >= s.hz + s.most + r || pz <= -s.hz - r || lo >= s.hy + r || hi <= -s.hy - r) return 0;
    const up = lo > s.hy ? lo - s.hy : hi < -s.hy ? hi + s.hy : 0, a = clamp(lo, -s.hy, s.hy), b = clamp(hi, -s.hy, s.hy); let least = r, ax = 0, ay = 0, az = 0;
    for (let j = 0; j < 3; j++) {
      const q = a + (b - a) * j / 2, mid = this.front(s, px, q), far = Math.max(-s.hz, mid - s.thin);
      if (!up && pz < mid && pz > far) { const g = clamp((this.front(s, px + .15, q) - this.front(s, px - .15, q)) / .3, -4, 4), c = 1 / Math.sqrt(1 + g * g), d = (mid - pz) * c, back = (pz - far) * (far > -s.hz ? c : 1); if (back < d) { least = Math.min(least, -back); const w = (r + back) ** 2; if (far > -s.hz) { ax += g * c * w; az -= c * w; } else az -= w; } else { least = Math.min(least, -d); const w = (r + d) ** 2; ax -= g * c * w; az += c * w; } continue; }
      for (let i = -4; i <= 4; i++) { const u = px + r * i / 4, f = this.front(s, u, q); if (f < -1e8) continue; const dz = pz - clamp(pz, Math.max(-s.hz, f - s.thin), f), dx = px - u, d = Math.sqrt(dx * dx + dz * dz + up * up); if (d >= r) continue; if (d < least) least = d; const w = (r - d) ** 2 / (d || 1e-6); ax += dx * w; ay += up * w; az += dz * w; }
    }
    const l = Math.sqrt(ax * ax + ay * ay + az * az); if (least >= r || !(l > 0)) return 0; ax /= l; ay /= l; az /= l;
    this.nx = ax * m[0] + az * m[6]; this.ny = ay; this.nz = ax * m[2] + az * m[8]; return this.depth = r - least;
  }

  /** How deep an upright capsule (feet at x, y, z) is inside a shape; > 0 = touching. The way out goes to nx, ny, nz. */
  contact(s, x, y, z, r = R, h = H) {
    if (s.fold) return this.folded(s, x, y, z, r, h);
    const lo = y + r, hi = y + h - r; let dx, dy, dz, d;
    if (s.kind === BOX) {
      const m = s.m, rx = x - s.cx, ry = lo - s.cy, rz = z - s.cz;
      let px = rx * m[0] + ry * m[1] + rz * m[2], py = rx * m[3] + ry * m[4] + rz * m[5], pz = rx * m[6] + ry * m[7] + rz * m[8], span = hi - lo;
      if (!s.upright) { // tilted: walk to the nearest point of his axis first
        const far = t => { const a = Math.abs(px + m[1] * t) - s.hx, b = Math.abs(py + m[4] * t) - s.hy, c = Math.abs(pz + m[7] * t) - s.hz; return (a > 0 ? a * a : 0) + (b > 0 ? b * b : 0) + (c > 0 ? c * c : 0); };
        let a = 0, b = span; for (let i = 0; i < 18; i++) { const p = a + (b - a) * .382, q = a + (b - a) * .618; if (far(p) <= far(q)) b = q; else a = p; }
        const t = (a + b) / 2; px += m[1] * t; py += m[4] * t; pz += m[7] * t; span = 0;
      }
      const ex = Math.abs(px) - s.hx, ez = Math.abs(pz) - s.hz, ey = py > s.hy ? py - s.hy : py + span < -s.hy ? -s.hy - py - span : 0;
      const sx = px < 0 ? -1 : 1, sz = pz < 0 ? -1 : 1, sy = py > s.hy ? 1 : -1;
      if (ex >= r || ez >= r || ey >= r) return 0;
      let lx = 0, ly = 0, lz = 0;
      if (ex <= 0 && ez <= 0 && ey === 0) { // his axis is inside: the shortest way out
        const top = s.hy - py, low = py + span + s.hy; d = Math.min(-ex, -ez, top, low);
        if (d === top) ly = 1; else if (d === -ex) lx = sx; else if (d === -ez) lz = sz; else ly = -1;
        this.depth = d + r;
      } else {
        lx = ex > 0 ? ex : 0; lz = ez > 0 ? ez : 0; ly = ey; d = Math.sqrt(lx * lx + ly * ly + lz * lz); if (d >= r) return 0;
        lx *= sx / d; lz *= sz / d; ly *= sy / d; this.depth = r - d;
      }
      this.nx = lx * m[0] + ly * m[3] + lz * m[6]; this.ny = lx * m[1] + ly * m[4] + lz * m[7]; this.nz = lx * m[2] + ly * m[5] + lz * m[8];
      return this.depth;
    }
    if (s.kind === CONE) { // in the plane through both axes: (f, height)
      const rx = x - s.cx, rz = z - s.cz, f = Math.hypot(rx, rz), y0 = s.cy - s.hy, y1 = s.cy + s.hy; if (f >= s.r + r || hi <= y0 - r || lo >= y1 + r) return 0;
      const k = s.lean, c = 1 / Math.sqrt(1 + k * k), a = Math.max(lo, y0), b = Math.min(hi, y1), wide = s.r0 + k * ((k > 0 ? b : a) - y0); let out = 0, up = 0;
      if (s.cup && f < s.r1) { const [q, e] = s.cup, u = s.r1 - q, v = 2 * s.hy - e, t = clamp(((f - q) * u + (lo - y0 - e) * v) / (u * u + v * v), 0, 1), ex = Math.max(0, f - q) - u * t, ey = lo - y0 - e - v * t, above = f <= q ? lo - y0 - e : lo - y0 - e - (f - q) / u * v; // he is in the dish
        if (above > -.3) { d = above < 0 ? 0 : Math.hypot(ex, ey); if (d >= r) return 0; if (d < 1e-3) { const l = f <= q ? 0 : 1 / Math.hypot(u, v); out = -v * l; up = l ? u * l : 1; d = above * up; } else { out = ex / d; up = ey / d; } this.nx = f > 1e-6 ? rx / f * out : 0; this.nz = f > 1e-6 ? rz / f * out : 0; this.ny = up; return this.depth = r - d; } }
      if (a <= b && f < wide) { const side = (wide - f) * c, top = y1 - lo, low = hi - y0; if (top <= side && top <= low) { up = 1; d = -top; } else if (side <= low) { out = c; up = -k * c; d = -side; } else { up = -1; d = -low; } }
      else { d = 1e9; for (let i = 0; i < 4; i++) { const q = i ? i > 1 ? clamp(i > 2 ? y1 : y0, lo, hi) : hi : lo, cap = q > y1 && f < s.r1 ? y1 : q < y0 && f < s.r0 ? y0 : null; let px = f, py = cap;
        if (cap === null) { const u = s.r1 - s.r0, v = y1 - y0, t = clamp(((f - s.r0) * u + (q - y0) * v) / (u * u + v * v), 0, 1); px = s.r0 + u * t; py = y0 + v * t; }
        const l = Math.hypot(f - px, q - py); if (l < d) { d = l; out = l > 1e-9 ? (f - px) / l : c; up = l > 1e-9 ? (q - py) / l : 0; } } if (d >= r) return 0; }
      this.nx = f > 1e-6 ? rx / f * out : out; this.nz = f > 1e-6 ? rz / f * out : 0; this.ny = up; return this.depth = r - d;
    }
    if (s.kind === SPHERE) { dx = x - s.cx; dz = z - s.cz; dy = clamp(s.cy, lo, hi) - s.cy; }
    else { // two line pieces: his upright axis and the capsule's
      const ux = s.bx - s.ax, uy = s.by - s.ay, uz = s.bz - s.az, wx = x - s.ax, wz = z - s.az, flat = ux * ux + uz * uz, all = flat + uy * uy;
      let t = flat > 1e-9 ? clamp((wx * ux + wz * uz) / flat, 0, 1) : clamp(((lo + hi) / 2 - s.ay) / (uy || 1), 0, 1);
      let q = clamp(s.ay + uy * t, lo, hi); t = clamp((wx * ux + (q - s.ay) * uy + wz * uz) / (all || 1), 0, 1); q = clamp(s.ay + uy * t, lo, hi);
      dx = wx - ux * t; dy = q - s.ay - uy * t; dz = wz - uz * t;
    }
    d = Math.sqrt(dx * dx + dy * dy + dz * dz); if (d >= r + s.r) return 0;
    if (d < 1e-6) { this.nx = 0; this.ny = 1; this.nz = 0; } else { this.nx = dx / d; this.ny = dy / d; this.nz = dz / d; }
    return this.depth = r + s.r - d;
  }

  /** Does he fit here? `skip` is not looked at. */
  /** How deep he would be inside something there. */
  inside(x, y, z, r = R, h = H) { this.near(x - r, y, z - r, x + r, y + h, z + r); let v = 0; for (let i = 0; i < this.count; i++) v = Math.max(v, this.contact(this.list[i], x, y, z, r, h)); return v; }
  free(x, y, z, skip = null, r = R - .03, h = H - .06) {
    this.near(x - r, y, z - r, x + r, y + h, z + r); y += .03;
    for (let i = 0; i < this.count; i++) if (this.list[i] !== skip && this.contact(this.list[i], x, y, z, r, h) > 0) return false;
    return true;
  }

  /** Highest surface under a point between y0 and y1 (y0 > y1), or -Infinity. onlySolid: without branches and other round things */
  floorAt(x, z, y0, y1, onlySolid = false) {
    let best = -Infinity; this.near(x, y1, z, x, y0, z);
    for (let i = 0; i < this.count; i++) {
      const s = this.list[i]; let y; if (onlySolid && !s.solid) continue;
      if (s.kind === BOX) {
        const m = s.m, rx = x - s.cx, rz = z - s.cz;
        if (s.upright) { if (Math.abs(rx * m[0] + rz * m[2]) > s.hx || Math.abs(rx * m[6] + rz * m[8]) > s.hz) continue; y = s.cy + s.hy; }
        else { const d = this.rayOne(s, x, y0, z, 0, -1, 0, y0 - y1, 0); if (d < 0) continue; y = y0 - d; }
      } else if (s.kind === SPHERE) { const q = s.r * s.r - (x - s.cx) ** 2 - (z - s.cz) ** 2; if (q < 0) continue; y = s.cy + Math.sqrt(q); }
      else if (s.kind === CONE) { const f = Math.hypot(x - s.cx, z - s.cz); if (f > (s.lean < 0 ? s.r0 : s.r1)) continue; y = s.cup && f < s.r1 ? s.cy - s.hy + s.cup[1] + Math.max(0, f - s.cup[0]) / (s.r1 - s.cup[0]) * (2 * s.hy - s.cup[1]) : f <= s.r1 ? s.cy + s.hy : s.cy - s.hy + (f - s.r0) / s.lean; }
      else { const d = this.rayOne(s, x, y0, z, 0, -1, 0, y0 - y1, 0); if (d < 0) continue; y = y0 - d; }
      if (y <= y0 && y >= y1 && y > best) best = y;
    }
    return best;
  }

  // Distance along a ray to a shape made fatter by `fat`, or -1. Rays that start inside don't hit.
  rayOne(s, ox, oy, oz, dx, dy, dz, most, fat) {
    if (s.kind === BOX) {
      const m = s.m, rx = ox - s.cx, ry = oy - s.cy, rz = oz - s.cz; let near = 0, far = most;
      for (let i = 0; i < 3; i++) {
        const p = rx * m[i * 3] + ry * m[i * 3 + 1] + rz * m[i * 3 + 2], v = dx * m[i * 3] + dy * m[i * 3 + 1] + dz * m[i * 3 + 2], h = (i === 0 ? s.hx : i === 1 ? s.hy : s.hz) + fat;
        if (Math.abs(v) < 1e-9) { if (Math.abs(p) > h) return -1; continue; }
        let a = (-h - p) / v, b = (h + (i === 2 ? s.most : 0) - p) / v; if (a > b) { const t = a; a = b; b = t; }
        if (a > near) near = a; if (b < far) far = b; if (near > far) return -1;
      }
      if (s.fold) { // on into the folds, in short steps
        const px = rx * m[0] + rz * m[2], pz = rx * m[6] + rz * m[8], vx = dx * m[0] + dz * m[2], vz = dx * m[6] + dz * m[8]; let was = 9;
        for (let t = near; t <= far + .25; t += .25) { const e = pz + vz * t - fat - this.front(s, px + vx * t, ry + dy * t); if (e < 0) { if (e > -s.thin - 2 * fat) return t > near && was < 9 && was > 0 ? t - .25 * e / (e - was) : near > 0 || s.thin < 9 && t > near ? t : -1; if (was > 0 && was < 9) return t - .25 * e / (e - was); } was = e > 1e8 ? 9 : e; }
        return -1;
      }
      return near > 0 ? near : -1;
    }
    if (s.kind === CONE) {
      const x = ox - s.cx, z = oz - s.cz, y0 = s.cy - s.hy - fat, y1 = s.cy + s.hy + fat, k = s.lean, w = s.r0 + fat * Math.sqrt(1 + k * k) + k * (oy - s.cy + s.hy); if (s.open && fat) return this.shade(s, x, oy, z, dx, dy, dz, most, fat); if (oy > y0 && oy < y1 && Math.hypot(x, z) < w) return -1; let best = -1; const take = t => { if (t > 0 && t <= most && (best < 0 || t < best)) best = t; };
      const a = dx * dx + dz * dz - k * k * dy * dy, b = x * dx + z * dz - w * k * dy, c = x * x + z * z - w * w, q = b * b - a * c;
      if (Math.abs(a) > 1e-9 && q >= 0) for (const e of [-1, 1]) { const t = (-b + e * Math.sqrt(q)) / a, y = oy + dy * t; if (y > y0 && y < y1 && w + k * dy * t > 0) take(t); }
      if (dy) for (const [y, m] of [[y0, s.open ? -1 : s.r0 + fat], [y1, s.r1 + fat]]) { const t = (y - oy) / dy; if (Math.hypot(x + dx * t, z + dz * t) <= m) take(t); }
      return best;
    }
    const r = s.r + fat; let ax = s.cx, ay = s.cy, az = s.cz, best = -1;
    if (s.kind === CAPSULE) {
      const bx = s.bx - s.ax, by = s.by - s.ay, bz = s.bz - s.az, qx = ox - s.ax, qy = oy - s.ay, qz = oz - s.az;
      const bb = bx * bx + by * by + bz * bz, bd = bx * dx + by * dy + bz * dz, bq = bx * qx + by * qy + bz * qz, dq = dx * qx + dy * qy + dz * qz, qq = qx * qx + qy * qy + qz * qz;
      const a = bb - bd * bd, b = bb * dq - bq * bd, c = bb * qq - bq * bq - r * r * bb, k = b * b - a * c; if (k < 0 && a > 1e-9) return -1;
      const t = a > 1e-9 ? (-b - Math.sqrt(k)) / a : 0, on = bq + t * bd;
      if (a > 1e-9 && on > 0 && on < bb) return t > 0 && t <= most ? t : -1;
      const end = on <= 0 ? 0 : 1; ax = s.ax + bx * end; ay = s.ay + by * end; az = s.az + bz * end;
    }
    const px = ox - ax, py = oy - ay, pz = oz - az, b = px * dx + py * dy + pz * dz, k = b * b - (px * px + py * py + pz * pz - r * r);
    if (k >= 0) { best = -b - Math.sqrt(k); if (best <= 0 || best > most) best = -1; }
    return best;
  }

  /** The same for a shade that is open below, seen from in and under it: its wall is thin, from inside a view stops before the inner side. */
  shade(s, x, oy, z, dx, dy, dz, most, fat) {
    const k = s.lean, y0 = s.cy - s.hy, y1 = s.cy + s.hy, f = Math.hypot(x, z), at = s.r0 + k * (oy - y0), g = fat * Math.sqrt(1 + k * k); if (oy > y0 - fat && oy < y1 + fat && Math.abs(f - at) < g) return -1; let best = -1;
    for (const e of [-1, 1]) { const w = at + g * -e, a = dx * dx + dz * dz - k * k * dy * dy, b = x * dx + z * dz - w * k * dy, c = x * x + z * z - w * w, q = b * b - a * c; if (Math.abs(a) < 1e-9 || q < 0) continue; // -1: from outside in, 1: from inside out
      for (const r of [-1, 1]) { const t = (-b + r * Math.sqrt(q)) / a, y = oy + dy * t, R = w + k * dy * t; if (!(t > 0) || t > most || R <= 0 || y < y0 - fat || y > y1 + fat || best >= 0 && t >= best) continue; if ((((x + dx * t) * dx + (z + dz * t) * dz) / R - k * dy) * e > 0) best = t; } }
    if (dy) { const t = (y1 + (oy > y1 ? fat : -fat) - oy) / dy; if (t > 0 && t <= most && Math.hypot(x + dx * t, z + dz * t) < s.r1 + fat && (best < 0 || t < best)) best = t; } return best;
  }

  /** First thing that stops a view (furniture, walls, trunk; not branches), or `most`. The direction must have length 1. */
  ray(ox, oy, oz, dx, dy, dz, most, fat = 0) {
    const ex = ox + dx * most, ey = oy + dy * most, ez = oz + dz * most; let best = most; this.hit = null;
    this.near(Math.min(ox, ex) - fat, Math.min(oy, ey) - fat, Math.min(oz, ez) - fat, Math.max(ox, ex) + fat, Math.max(oy, ey) + fat, Math.max(oz, ez) + fat);
    for (let i = 0; i < this.count; i++) { const s = this.list[i]; if (!s.solid) continue; const d = this.rayOne(s, ox, oy, oz, dx, dy, dz, best, fat); if (d >= 0) { best = d; this.hit = s; } }
    return best;
  }
}
const made = new WeakMap();
export function solidsOf(colliders) { if (colliders instanceof Solids) return colliders; let s = made.get(colliders); if (!s) made.set(colliders, s = new Solids(colliders)); return s; }

// ---------------------------------------------------------------- player

const FREE = 0, HANG = 1, CLIMB = 2, WALL = 3;
const NOTHING = { x: 0, y: 0, jump: false, jumpHeld: false };

export class Player {
  constructor(colliders) {
    this.solids = solidsOf(colliders);
    this.pos = new Vector3(); this.vel = new Vector3(); this.yaw = 0; this.state = 'idle'; this.grounded = false; this.speed = 0; this.lastSafe = new Vector3(); this.lastSafeYaw = 0;
    this.frozen = false;     // set it from outside: he stands stiff and hears no stick
    this.surface = '';       // what he stands on or holds: 'Wood', 'Card', 'Cloth'... and its tag
    this.groundTag = '';
    this.onEvent = null;     // optional (kind, strength 0..1) => void: 'jump' 'land' 'catch' 'climb' 'fell'
    this.jumps = 0; this.catches = 0;
    this.x = this.y = this.z = 0; this.ox = this.oy = this.oz = 0; // the real body, and where it was one step ago
    this.near = []; this.nearCount = 0; this.nx0 = 1e9; this.ny0 = 0; this.nz0 = 0;
    this.hold = { shape: null, ax: 0, ay: 0, az: 0, bx: 0, by: 0, bz: 0, ox: 0, oz: 1, side: 0, inset: 0, top: 0, len: 0, t: 0, wall: null }; this.found = { ...this.hold };
    this.wallOn = null; this.wnx = 0; this.wny = 0; this.wnz = 1; this.lean = 0; this.grip = .235; // what he climbs hand over hand, and its side: away from it
    this.aim = { shape: null, x: 0, y: 0, z: 0 }; this.gx = 0; this.gy = 1; this.gz = 0;
    this.drop = this.solids.lo[1] - 25;
    this.reset();
  }
  reset() {
    this.mode = FREE; this.vx = this.vy = this.vz = 0; this.left = 0; this.time = 0; this.lift = 0; this.ground = null; this.standing = null; this.from = null; this.fromY = 0;
    this.airTime = 0; this.groundTime = 0; this.landing = 0; this.lastGround = -9; this.jumpAt = -9; this.ownJump = false; this.noCatch = 0; this.aim.shape = null;
    this.edgeTime = 0; this.edgeOff = -9; this.heldX = this.heldY = this.ix = this.iy = 0; this.stopped = false; this.calm = 0; this.pushX = this.pushZ = this.jx = this.jz = 0; this.wx = this.wz = 0; this.amount = 0; this.asleep = false; this.nx0 = 1e9; this.stuck = 0;
    this.trapTime = 0; this.trapX = this.trapY = this.trapZ = 1e9; this.wallOn = null; this.pushTime = this.wallSpeed = this.wallTime = this.lowTime = this.slipTime = this.slip = this.slipX = this.slipZ = this.wallDeep = this.hitY = this.sideTime = 0; this.noWall = this.noRescue = -9; this.leapt = this.saving = false; this.leftY = -1e9; this.upX = this.upY = this.hangStill = 0;
  }

  /** Feet position. Finds a free place right there when it is a little wrong. */
  teleport(pos, yaw = this.yaw) {
    this.reset(); this.x = pos.x; this.y = pos.y; this.z = pos.z; this.yaw = yaw;
    for (let i = 0; i < 200 && !this.solids.free(this.x, this.y, this.z); i++) this.y += i < 60 ? .1 : .5;
    for (let i = 0; i < 40 && this.solids.free(this.x, this.y - .05, this.z); i++) this.y -= .05; // down to what is below, at most 2 u
    this.ox = this.x; this.oy = this.y; this.oz = this.z; this.grounded = false;
    for (let i = 0; i < 6; i++) this.step(STEP); // settle, so that he stands in the very next picture
    this.landing = 0; this.ox = this.x; this.oy = this.y; this.oz = this.z; this.pos.set(this.x, this.y, this.z); this.vel.set(0, 0, 0); this.speed = 0; this.name();
    if (this.grounded) { this.lastSafe.copy(this.pos); this.lastSafeYaw = yaw; }
  }

  /** For the figure: lean = how far what he climbs tilts away from him upward (radians), grip = half the distance of his hands (thin poles: close together). Both come softly. */
  posture(dt) {
    const w = this.mode === WALL ? this.wallOn : null, r = !w ? 9 : w.kind === CONE ? Math.max(.1, w.r0 + w.lean * clamp(this.y + 1.5 - w.cy + w.hy, 0, 2 * w.hy)) : w.kind === CAPSULE ? w.r : 9, k = Math.min(1, dt * 9);
    this.lean += ((w ? Math.asin(clamp(this.wny, -.6, .6)) : 0) - this.lean) * k; this.grip += (clamp(.1 + (r - .8) * .27, .08, .235) - this.grip) * k;
  }

  update(dt, input = NOTHING, cameraYaw = 0) { this.camYaw = cameraYaw; this.posture(dt || 0);
    if (!(dt > 0)) return; if (dt > .1) dt = .1;
    let x = this.frozen ? 0 : input.x || 0, y = this.frozen ? 0 : input.y || 0, m = Math.hypot(x, y); if (m > 1) { x /= m; y /= m; m = 1; } if (m < .02) m = x = y = 0;
    const s = Math.sin(cameraYaw), c = Math.cos(cameraYaw); // forward = (s, c), right = (-c, s)
    this.amount = m; this.ix = m ? x / m : 0; this.iy = m ? y / m : 0; // how the thumb pushes, whatever the camera does meanwhile
    this.wx = m ? (s * y - c * x) / m : 0; this.wz = m ? (c * y + s * x) / m : 0;
    if (this.upX || this.upY) { // the push that climbs the trunk means "on up" until the thumb turns: over every branch on the way, wherever the camera is by now
      if (this.ix * this.upX + this.iy * this.upY < .9 || this.y > 146 || this.ground && this.ground.tag !== 'Branch') this.upX = this.upY = 0;
      else if (this.mode === FREE) { const r = Math.hypot(this.x, this.z) || 1; this.wx = -this.x / r; this.wz = -this.z / r; }
    }
    if (input.jump && !this.frozen) { this.jumpAt = this.time; this.asleep = false; }
    if (m) this.asleep = false;
    this.left += dt; let px = this.x, pz = this.z, steps = 0;
    while (this.left >= STEP) { this.left -= STEP; this.ox = this.x; this.oy = this.y; this.oz = this.z; this.step(STEP); steps++; }
    if (this.y < this.drop) { this.fire('fell', 1); this.teleport(this.lastSafe, this.lastSafeYaw); return; }
    this.lift *= Math.exp(-16 * dt); if (Math.abs(this.lift) < .002) this.lift = 0;
    const k = this.left / STEP; this.pos.set(this.ox + (this.x - this.ox) * k, this.oy + (this.y - this.oy) * k - this.lift, this.oz + (this.z - this.oz) * k);
    if (steps) { this.vel.set((this.x - this.ox) / STEP, this.mode === FREE ? this.grounded ? 0 : this.vy : (this.y - this.oy) / STEP, (this.z - this.oz) / STEP); this.speed = Math.hypot(this.x - px, this.z - pz) / (steps * STEP); }
    if (this.mode === CLIMB && this.hold.past) this.speed = 5; else if (this.mode === WALL) this.speed = 5 * Math.min(1, Math.max(this.speed, Math.abs(this.wallSpeed)) / this.wallOn.scale); // 5 = as quick as it goes here: so briskly the camera comes round behind him, on the slow trunk too
    this.name();
  }

  // Hand over hand is 'scale'; the short pull-up over an edge is 'climb'.
  name() {
    this.state = this.mode === HANG || this.mode === CLIMB && this.hold.under && this.hold.hands ? 'hang' : this.mode === WALL || this.mode === CLIMB && this.hold.past ? 'scale' : this.mode === CLIMB ? 'climb'
      : this.grounded || this.airTime < .07 && !this.ownJump ? this.frozen ? 'frozen' : this.landing > 0 && this.speed < 3 ? 'land' : this.speed > .5 ? 'run' : 'idle'
      : this.vy > 0 ? 'jump' : 'fall';
  }
  fire(kind, strength) { if (this.onEvent) this.onEvent(kind, strength); }

  // ------------------------------------------------ one fixed step

  step(h) {
    this.time += h; if (this.landing > 0) this.landing -= h;
    if (this.mode === HANG) return this.hanging(h);
    if (this.mode === CLIMB) return this.climbing(h);
    if (this.mode === WALL) return this.scaling(h);
    if (this.asleep) { this.lastGround = this.time; return; } // stands still: nothing moves, nothing drifts, nothing to compute
    const was = this.grounded, round = was && this.ground && this.ground.round ? this.ground : null;
    if (was) this.lastGround = this.time;

    // steering
    const want = this.amount <= .6 ? this.amount / .6 * F.walk : F.walk + (this.amount - .6) / .4 * (F.run - F.walk);
    let tx = this.wx * want, tz = this.wz * want, face = this.amount > 0, fx = this.wx, fz = this.wz, rate;
    if (was) {
      rate = this.amount ? F.accel : F.brake;
      if (round) { this.care(round, Math.min(want, F.branchRun), h); tx = this.cx; tz = this.cz; if (this.along) { fx = tx; fz = tz; face = Math.hypot(tx, tz) > .5; } if (!this.amount) face = false; }
      else this.edgeTime = 0;
    // (the thumb often comes a moment after the jump, or turns: then he chooses again)
    } else if ((this.ownJump && this.amount > .3 && this.vy > -5 && this.wx * this.jx + this.wz * this.jz < .5 && this.choose(), this.aim.shape) && this.aimed()) { rate = F.aimAccel; tx = this.cx; tz = this.cz; fx = this.aim.x - this.x; fz = this.aim.z - this.z; face = Math.hypot(fx, fz) > .3; }
    else if (this.saving) { rate = F.aimAccel; const off = Math.hypot(this.x, this.z); tx = -this.x / off * F.saveSpeed; tz = -this.z / off * F.saveSpeed; face = false; if (off < 3.2 && this.wallAhead(.5, .5, this.x / off, this.z / off)) { this.startWall(true); return; } }
    else rate = this.amount ? F.airAccel : F.airAccel * .5;
    const ax = tx - this.vx, az = tz - this.vz, a = Math.hypot(ax, az), most = rate * h;
    if (a <= most) { this.vx = tx; this.vz = tz; } else { this.vx += ax / a * most; this.vz += az / a * most; }
    if (face) this.yaw = turnTo(this.yaw, Math.atan2(fx, fz), F.turn * h);

    // jump
    if (this.time - this.jumpAt <= F.buffer && this.time - this.lastGround <= F.coyote && !this.frozen) {
      this.jumpAt = this.lastGround = -9; this.vy = JUMP; this.grounded = false; this.ownJump = true; this.from = this.standing; this.fromY = this.y; this.leapt = false; this.jumps++; this.landing = 0; this.airTime = .1;
      this.choose(); this.fire('jump', 1);
    } else if (was) this.vy = -2;
    else this.vy = Math.max(this.vy - (this.vy < 0 ? DOWN : F.gravity) * h, this.saving ? -F.saveFall : -F.maxFall);

    // move and push out
    const px = this.x, py = this.y, pz = this.z, fall = this.vy;
    this.x += this.vx * h; this.y += this.vy * h; this.z += this.vz * h; if (this.y > this.leftY) this.leftY = this.y;
    this.look(); this.grounded = false; this.ground = null; this.wall = null;
    if (!this.solve()) { // does not fit in there: back to where he fitted
      this.x = px; this.z = pz; this.y = py; this.vx = this.vz = 0;
      if (this.vy <= 0 && !this.solve()) { this.x = px; this.y = py; this.z = pz; }
      if (this.stuck > .2 && this.amount > .3 && this.wallAhead(.5, -1)) { this.stuck = 0; this.startWall(false, -1); if (this.mode !== FREE) return; } // (wedged between the lamp and the wall: takes hold of it and climbs out)
      if ((this.stuck += h) > .6) { this.stuck = 0; this.x = this.lastSafe.x; this.y = this.lastSafe.y; this.z = this.lastSafe.z; this.nx0 = 1e9; return; } // should never happen
      if (this.vy <= 0) { this.grounded = true; this.vy = 0; if (!this.ground) this.ground = this.standing; } else this.vy = 0;
    } else this.stuck = 0;
    if (was && this.vy <= 0) {
      if (this.wall && this.amount && this.wallX * this.wx + this.wallZ * this.wz < -.3) this.stepUp();
      if (!this.grounded) this.stick();
    }

    if (this.grounded) {
      this.leftY = this.y; this.saving = false; if (!was) this.land(-fall);
      this.standing = this.ground; this.airTime = 0; this.groundTime += h; this.vy = 0; this.ownJump = false; this.aim.shape = null; this.surface = this.ground ? this.ground.surface : ''; this.groundTag = this.ground ? this.ground.tag : '';
      const slow = this.vx * this.vx + this.vz * this.vz;
      if (this.groundTime > .35 && slow < 90 && this.gy > .93 && (this.calm += h) > .2) { this.calm = 0; this.lastSafe.set(this.x, this.y, this.z); this.lastSafeYaw = this.yaw; }
      if (!this.amount && slow < 1e-4 && this.groundTime > .05) { this.asleep = true; this.vx = this.vz = 0; }
      const round = this.ground && this.ground.round, wedged = !round && this.amount > .35 && !this.stopped && Math.abs(this.x - this.ox) + Math.abs(this.z - this.oz) < .5 * h && !this.wallAhead(.1, F.wallCone); // wedged: pushes into a gap between two presents and does not get on
      if (this.amount > .35 && this.wallAhead(round ? .5 : .1, wedged ? .05 : round && slow < 1 ? F.airCone : F.wallCone) && -(this.vx * this.wnx + this.vz * this.wnz) < 1.5) { const t = this.vz * this.wnx - this.vx * this.wnz, k = Math.abs(t) > 1.5 ? t - Math.sign(t) * 1.5 : 0; this.vx += this.wnz * k; this.vz -= this.wnx * k; if ((this.pushTime += h) > (this.upX || this.upY ? .06 : wedged ? .5 : F.waitOf[this.wallTag] ?? F.wallWait)) this.startWall(false, wedged ? .05 : F.airCone); } // (and does not slip round the trunk meanwhile)
      else this.pushTime = Math.max(0, this.pushTime - 4 * h);
      if (this.mode === FREE && this.wall && this.wall.round && this.amount > .5 && this.wallX * this.wx + this.wallZ * this.wz < -.7) { if ((this.sideTime += h) > F.wallWait) { this.sideTime = 0; this.from = null; this.fromY = this.y; this.aim.shape = this.wall; this.tryCatch(); } } else this.sideTime = 0; // a branch at his chest or over his head: he takes hold of it
      if (!round && this.mode === FREE && this.trapped(h)) { this.startWall(false, .05); if (this.mode === FREE) this.squeeze(); }
    } else {
      this.airTime += h; this.groundTime = 0; this.calm = 0; this.edgeTime = 0;
      if (this.ownJump && this.time > this.noCatch) this.tryCatch(); else if (this.airTime < .1 && !this.ownJump && this.amount > .5 && this.reachOver()) return;
      if (this.mode === FREE && this.y < this.leftY - F.shortFall && this.vy < -8 && !this.aim.shape && this.time > this.noRescue) this.rescue();
      if (this.mode === FREE && this.amount > .3 && this.vy < 4 && !this.aim.shape && this.time > this.noWall && this.time > this.noCatch && this.wallAhead(.12, F.airCone)) this.startWall();
    }
  }

  land(speed) {
    this.landing = speed > 6 ? .16 + Math.min(.2, speed * .006) : 0; this.groundTime = 0; this.heldX = this.ix; this.heldY = this.iy; this.edgeTime = 0;
    const g = this.ground; if (g && g.round) { const v = this.vx * g.dx + this.vz * g.dz; this.vx = g.dx * v * .6; this.vz = g.dz * v * .6; } // lands with both feet, doesn't slip over
    if (speed > 5) this.fire('land', clamp(speed / 30, 0, 1));
  }

  // Shapes close to him; collected again only when he has left the middle of the last region.
  look() {
    if (Math.abs(this.x - this.nx0) < 1 && Math.abs(this.y - this.ny0) < 1 && Math.abs(this.z - this.nz0) < 1) return;
    const s = this.solids; this.nx0 = this.x; this.ny0 = this.y; this.nz0 = this.z;
    s.near(this.x - 3.2, this.y - 2, this.z - 3.2, this.x + 3.2, this.y + 4.2, this.z + 3.2);
    this.nearCount = s.count; for (let i = 0; i < s.count; i++) this.near[i] = s.list[i];
  }

  solve() {
    const s = this.solids;
    for (let round = 0; round < 7; round++) {
      let deep = .0005, nx = 0, ny = 0, nz = 0, on = null;
      for (let i = 0; i < this.nearCount; i++) if (s.contact(this.near[i], this.x, this.y, this.z) > deep) { deep = s.depth; nx = s.nx; ny = s.ny; nz = s.nz; on = this.near[i]; }
      if (!on) return true;
      if (ny > UP) { // something to stand on: straight up, so he never slides by himself
        this.y += deep / ny;
        if (this.vy <= 0) { if (!this.grounded || ny > this.gy) { this.ground = on; this.gx = nx; this.gy = ny; this.gz = nz; } this.grounded = true; }
      } else if (ny < -.35 && !this.grounded) { this.x += nx * deep; this.y += ny * deep; this.z += nz * deep; if (this.vy > 0) this.vy = 0; }
      else { // a wall
        const f = Math.hypot(nx, nz); if (f < 1e-4) { this.y += ny * deep; continue; } nx /= f; nz /= f; const out = Math.min(deep / f, .5);
        this.x += nx * out; this.z += nz * out; this.wall = on; this.wallX = nx; this.wallZ = nz;
        const into = this.vx * nx + this.vz * nz; if (into < 0) { this.vx -= nx * into; this.vz -= nz * into; }
      }
    }
    for (let i = 0; i < this.nearCount; i++) if (s.contact(this.near[i], this.x, this.y, this.z) > .02) return false;
    return true;
  }

  stepUp() {
    const s = this.solids, x = this.x - this.wallX * .14, z = this.z - this.wallZ * .14, top = this.y + F.step;
    if (!s.free(x, top, z, null, R - .005, H)) return;
    let y = top; while (y > this.y + .02 && s.free(x, y - .04, z, null, R - .005, H)) y -= .04;
    if (y <= this.y + .03 || y - this.y > F.step - .02 && s.free(x, y - .04, z, null, R - .005, H)) return;
    const from = this.y; this.x = x; this.z = z; this.y = y; this.nx0 = 1e9; this.look(); this.vy = -2; this.y -= .05; if (!this.solve()) { this.x += this.wallX * .14; this.z += this.wallZ * .14; this.y = from; return; }
    this.lift += this.y - from; this.vx = this.wx * Math.max(3, Math.hypot(this.vx, this.vz)); this.vz = this.wz * Math.max(3, Math.hypot(this.vx, this.vz));
  }

  // Glued to what is a little lower (steps, a sagging tinsel), otherwise he would hop down every little edge.
  stick() {
    const from = this.y, vx = this.vx, vz = this.vz, x = this.x, z = this.z;
    for (let d = .06; d <= F.stick; d += .06) { this.y = from - d; if (this.solve() && this.grounded) { if (this.y < from && from - this.y < F.stick + .05) { this.lift += this.y - from; return; } break; } if (this.wall) break; }
    this.x = x; this.y = from; this.z = z; this.vx = vx; this.vz = vz; this.grounded = false; this.ground = null; this.vy = Math.min(this.vy, 0);
  }

  // Edge care on branches, tinsel and other round things: pushing roughly along it keeps him on its back; pushing across
  // he stops at the edge, and only a new push (let go, push again) or a very long one takes him over it. Result: wanted speed in cx, cz.
  care(g, speed, h) {
    const k = speed, along = this.wx * g.dx + this.wz * g.dz, side = this.wz * g.dx - this.wx * g.dz; // side direction = (-dz, dx)
    const off = (this.z - g.az) * g.dx - (this.x - g.ax) * g.dz, back = clamp(-off * 8, -3, 3); let a = 0, b = 0; this.along = false;
    if (this.ix * this.heldX + this.iy * this.heldY < .6) this.heldX = this.heldY = 0; // let go or turned: from now on a new push
    if (this.time < this.edgeOff && this.amount) { this.edgeOff = this.time + .35; this.cx = this.wx * k; this.cz = this.wz * k; return; }
    if (!this.amount) { b = Math.abs(off) > .03 ? back : 0; this.edgeTime = 0; }
    else {
      let stopped = false; // with the push of the jump that brought him here he only goes on when it really points along the branch
      if (Math.abs(side) <= (this.heldX || this.heldY ? .6 : 1.6) * Math.abs(along)) { a = Math.sign(along) * k * Math.min(1, Math.abs(along) + .25); b = back; this.along = true; }
      else { a = along * k * .5; b = side * k; b = clamp(b, (-F.edge - off) * 14, (F.edge - off) * 14); stopped = off * Math.sign(side) > F.edge - .06; }
      if (a) { // the tip: stop there too, unless something carries on (the next piece of a tinsel)
        const s = Math.sign(a), end = s > 0 ? (g.bx - this.x) * g.dx + (g.bz - this.z) * g.dz : (this.x - g.ax) * g.dx + (this.z - g.az) * g.dz;
        if (end < .3 && this.solids.floorAt(this.x + g.dx * s * (Math.max(end, 0) + g.r + .5), this.z + g.dz * s * (Math.max(end, 0) + g.r + .5), this.y + .8, this.y - 1.4) === -Infinity) { a = 0; stopped = true; this.along = false; }
      }
      if (stopped) {
        if (!this.stopped) { this.stopped = true; this.edgeTime = 0; this.heldX = this.ix; this.heldY = this.iy; } // the push that brought him here
        if (this.amount > .6) this.edgeTime += h; if (this.edgeTime > (this.heldX || this.heldY ? F.edgeWaitHeld : F.edgeWait)) { this.edgeOff = this.time + .35; this.stopped = false; }
      } else if (Math.abs(off) < .15 && a) this.stopped = false;
    }
    this.cx = g.dx * a - g.dz * b; this.cz = g.dz * a + g.dx * b;
  }

  // ------------------------------------------------ jumping toward something

  // Which branch does he mean? The best one in the direction of the stick (or of his nose) that this jump can reach.
  // all: from the trunk he may leap to a branch on either side, but only upward.
  choose(all = false) {
    let cone; const s = this.solids, push = this.amount > .2, wx = push ? this.wx : Math.sin(this.yaw), wz = push ? this.wz : Math.cos(this.yaw), rise = this.vy > 0 ? this.vy * this.vy / (2 * F.gravity) : 0; cone = push ? F.coneBranch * (this.from && this.from.round ? 1.25 : 1) : .7;
    this.jx = wx; this.jz = wz; if (all) cone = Math.PI; let best = 1e9; this.aim.shape = null; s.near(this.x - 9, this.y - 3, this.z - 9, this.x + 9, this.y + 6.5, this.z + 9);
    const n = s.count, list = this.maybe || (this.maybe = []); for (let i = 0; i < n; i++) list[i] = s.list[i];
    for (let i = 0; i < n; i++) {
      const g = list[i]; if (!g.round || g === this.from) continue;
      const m = Math.min(F.endMargin, g.len * .3) / g.len;
      let t0 = ((this.x - g.ax) * (g.bx - g.ax) + (this.z - g.az) * (g.bz - g.az)) / ((g.bx - g.ax) ** 2 + (g.bz - g.az) ** 2);
      for (let k = -1; k < 8; k++) {
        const t = clamp(k < 0 ? t0 : (k + .5) / 8, m, 1 - m), x = g.ax + (g.bx - g.ax) * t, y = g.ay + (g.by - g.ay) * t + g.r, z = g.az + (g.bz - g.az) * t;
        const up = y - this.y, dx = x - this.x, dz = z - this.z, d = Math.hypot(dx, dz); if (up < (all ? .4 : -3) || up > rise + 2.5 || d < .3) continue;
        const clears = up < rise - .08, time = Math.max(0, this.vy / F.gravity) + (clears ? Math.sqrt(2 * (rise - up) / DOWN) : 0);
        if (d - (clears ? 0 : 1) > time * 11.5) continue;
        const turn = Math.acos(clamp((dx * wx + dz * wz) / d, -1, 1)); if (turn > cone) continue;
        const cost = turn / cone + d * .13 + (up < .8 ? .5 : 0) + (up < -.6 ? .5 : 0) + (k < 0 ? -.12 : 0) + (clears ? 0 : .25);
        if (cost >= best) continue;
        const l = Math.hypot(d, up + .5); if (s.ray(this.x, this.y + 1.2, this.z, dx / l, (up + .5) / l, dz / l, l, .3) < l || !s.free(x, y, z, g, R - .1, H - .1)) continue;
        best = cost; this.aim.shape = g; this.aim.x = x; this.aim.y = y; this.aim.z = z;
      }
    }
  }

  // He fell further than a jump: the branches below catch him, or the trunk, unless he pushes outward (then he wants down).
  rescue() {
    const s = this.solids, off = Math.hypot(this.x, this.z); this.noRescue = this.time + .1; if (off > 15 || this.y < 15 && !this.saving || this.y > 150 || off > 6 && this.amount > .3 && this.wx * this.x + this.wz * this.z > .35 * off) { this.saving = false; return; }
    const v = -this.vy, w = Math.max(0, off - 2.2) / F.saveSpeed + .06; let best = v * w + DOWN * w * w / 2 + (this.saving ? 0 : 2); /* the trunk would hold him about there: a branch only when it is not much deeper */ s.near(this.x - 12, this.y - F.saveDown, this.z - 12, this.x + 12, this.y, this.z + 12);
    const n = s.count, list = this.maybe || (this.maybe = []); for (let i = 0; i < n; i++) list[i] = s.list[i];
    for (let i = 0; i < n; i++) {
      const g = list[i]; if (!g.round) continue; const ux = g.bx - g.ax, uz = g.bz - g.az, m = Math.min(F.endMargin, g.len * .3) / g.len, t = clamp(((this.x - g.ax) * ux + (this.z - g.az) * uz) / (ux * ux + uz * uz), m, 1 - m);
      const x = g.ax + ux * t, y = g.ay + (g.by - g.ay) * t + g.r, z = g.az + uz * t, down = this.y - y, dx = x - this.x, dz = z - this.z, d = Math.hypot(dx, dz); if (down < 1 || down > F.saveDown) continue;
      const time = (Math.sqrt(v * v + 2 * DOWN * down) - v) / DOWN, cost = down + d * .5; if (d > time * F.saveSpeed || cost >= best) continue;
      const l = Math.hypot(d, down) || 1; if (s.ray(this.x, this.y + .5, this.z, dx / l, -down / l, dz / l, l, .3) < l || !s.free(x, y, z, g, R - .1, H - .1)) continue;
      best = cost; this.aim.shape = g; this.aim.x = x; this.aim.y = y; this.aim.z = z;
    }
    this.ownJump = false; this.saving = true; // no branch in reach: to the trunk, and there he holds on
  }

  // In the air toward the chosen branch: beside it while he is still lower, then onto it. false = he wants something else now.
  aimed() {
    const a = this.aim, g = a.shape, dx = a.x - this.x, dz = a.z - this.z, d = Math.hypot(dx, dz) || 1e-6;
    if (this.amount > .3 && (this.wx * dx + this.wz * dz) / d < -.35 && d > .5 && !this.saving && !(this.leapt && this.wx * this.jx + this.wz * this.jz > .5)) { a.shape = null; return false; }
    if (this.y < a.y - 2.9) { a.shape = null; return false; }
    const peak = this.vy > 0 ? this.y + this.vy * this.vy / (2 * F.gravity) : this.y; let time;
    if (peak < a.y) time = Math.max(.06, this.vy > 0 ? this.vy / F.gravity : .08);
    else time = this.vy > 0 ? this.vy / F.gravity + Math.sqrt(2 * (peak - a.y) / DOWN) : (Math.sqrt(this.vy * this.vy + 2 * DOWN * (peak - a.y)) + this.vy) / DOWN;
    const v = Math.min(d / Math.max(time, .03), F.run); this.cx = dx / d * v; this.cz = dz / d * v;
    if (this.y < a.y - .06) { // still lower than its back: not closer than his own width, or he would bump his head on it
      const nx = -g.dz, nz = g.dx, off = (this.x - a.x) * nx + (this.z - a.z) * nz, s = off < 0 ? -1 : 1, room = Math.abs(off) - (g.r + R + .04), into = -(this.cx * nx + this.cz * nz) * s;
      const most = room * 20; if (into > most) { this.cx += nx * s * (into - most); this.cz += nz * s * (into - most); }
    }
    return true;
  }

  // ------------------------------------------------ catching, hanging, climbing

  tryCatch() {
    const push = this.amount > .2; let wx = push ? this.wx : Math.sin(this.yaw), wz = push ? this.wz : Math.cos(this.yaw), best = 1e9;
    const f = this.found, peak = this.vy > 0 ? this.y + this.vy * this.vy / (2 * F.gravity) : this.y, hy = this.y + F.hands;
    const a = this.aim; if (a.shape && this.vy <= 0 && this.y > a.y - .15 && Math.hypot(a.x - this.x, a.z - this.z) < 1.2) return; // he is about to land on the one he meant: hands off the next one up
    for (let i = 0; i < this.nearCount; i++) {
      const g = this.near[i]; if (g === this.from && this.y > this.fromY - 1) continue;
      if (g.kind === CONE || g.kind === BOX ? !g.upright || g.cy + g.hy < this.y + F.catchLow || g.cy + g.hy > this.y + F.catchHigh : g.kind === CAPSULE ? !g.round || Math.max(g.ay, g.by) < this.y : g.r > 1.2 && g.cy + g.r > this.y + F.catchHigh) continue;
      const wanted = g === this.aim.shape, count = g.kind === BOX ? 4 : 1;
      for (let e = 0; e < count; e++) {
        let ax, ay, az, bx, by, bz, ox = 0, oz = 0, top = 0;
        if (g.kind === BOX) {
          const m = g.m, s = e & 1 ? -1 : 1, l = e < 2 ? 0 : 6, k = e < 2 ? 6 : 0, out = e < 2 ? g.hx : g.hz, half = (e < 2 ? g.hz : g.hx) - Math.min(F.endMargin, (e < 2 ? g.hz : g.hx) * .5);
          ox = m[l] * s; oz = m[l + 2] * s; const mx = g.cx + ox * out, mz = g.cz + oz * out; ay = by = g.cy + g.hy;
          if ((this.x - mx) * ox + (this.z - mz) * oz < .05) continue; // he is not on this side of it
          ax = mx - m[k] * half; az = mz - m[k + 2] * half; bx = mx + m[k] * half; bz = mz + m[k + 2] * half;
        } else if (g.kind === CONE) { const l = Math.hypot(this.x - g.cx, this.z - g.cz) || 1; ox = (this.x - g.cx) / l; oz = (this.z - g.cz) / l; ax = bx = g.cx + ox * g.r1; az = bz = g.cz + oz * g.r1; ay = by = g.cy + g.hy; }
        else if (g.kind === CAPSULE) { const q = Math.min(F.endMargin, g.len * .3) / g.len, x = g.bx - g.ax, y = g.by - g.ay, z = g.bz - g.az; ax = g.ax + x * q; ay = g.ay + y * q; az = g.az + z * q; bx = g.bx - x * q; by = g.by - y * q; bz = g.bz - z * q; top = g.r; }
        else { ax = bx = g.cx; ay = by = g.cy; az = bz = g.cz; top = g.r; }
        const ux = bx - ax, uy = by - ay, uz = bz - az, uu = ux * ux + uy * uy + uz * uz, t = uu > 1e-6 ? clamp(((this.x + wx * .4 - ax) * ux + (hy - ay) * uy + (this.z + wz * .4 - az) * uz) / uu, 0, 1) : 0;
        const x = ax + ux * t, y = ay + uy * t, z = az + uz * t, high = y - this.y, dx = x - this.x, dz = z - this.z, d = Math.hypot(dx, dz);
        if (d > F.catchSide + (g.kind === SPHERE ? g.r : 0) || high < F.catchLow || high > F.catchHigh) continue;
        if (this.vy > 0 && (peak > y + top + .08 || high > F.catchRise)) continue;       // this jump gets there by itself, or not yet
        const to = d > .05 ? (dx * wx + dz * wz) / d : 1; if (!wanted && d > .6 && to < (push ? .35 : .5)) continue;
        if (y + top < this.fromY - (push && to > .6 ? 3.2 : .3)) continue;                // deeper than where he jumped: falls past
        const cost = d + (wanted ? -2 : 0) - to * .8 - high * .15; if (cost >= best) continue;
        if (g.kind !== BOX && g.kind !== CONE) { let nx = uu > 1e-6 ? -g.dz : -dx, nz = uu > 1e-6 ? g.dx : -dz; const l = Math.hypot(nx, nz) || 1, s = uu > 1e-6 && -(dx * nx + dz * nz) < 0 ? -1 : 1; ox = nx / l * s; oz = nz / l * s; }
        f.shape = g; f.ax = ax; f.ay = ay; f.az = az; f.bx = bx; f.by = by; f.bz = bz; f.ox = ox; f.oz = oz; f.len = Math.sqrt(uu); f.t = t; f.top = top;
        f.side = g.kind === BOX || g.kind === CONE ? F.ledgeSide : top + F.sideGap; f.inset = g.kind === CONE ? Math.min(F.ledgeInset, g.r1) : g.kind === BOX ? Math.min(F.ledgeInset, e < 2 ? g.hx : g.hz) : 0;
        if (!this.fits(f, push) || !f.low && this.solids.inside((this.x + this.hangX(f)) / 2, (this.y + y - F.hangDrop) / 2, (this.z + this.hangZ(f)) / 2, R - .1, H - .1) > .12) continue; // (nor through a neighbour on the way there)
        best = cost; const swap = this.hold; Object.assign(swap, f);
      }
    }
    if (best < 1e9) this.grab(push);
  }
  hangX(f) { return f.ax + (f.bx - f.ax) * f.t + f.ox * f.side; }
  hangZ(f) { return f.az + (f.bz - f.az) * f.t + f.oz * f.side; }
  holdY(f) { return f.ay + (f.by - f.ay) * f.t; }

  // There must be room to stand on top, and to hang unless he goes up at once.
  fits(f, push) {
    const s = this.solids, y = this.holdY(f), sx = this.hangX(f) - f.ox * (f.side + f.inset), sz = this.hangZ(f) - f.oz * (f.side + f.inset);
    if (!s.free(sx, y + f.top + .02, sz, f.shape, R - .04, H - .1)) return false;
    if (f.shape.kind !== BOX && f.shape.kind !== CONE && !s.free(this.hangX(f), y - F.hangDrop, this.hangZ(f), f.shape, R - .1, H - .1) && s.free(this.hangX(f) - 2 * f.ox * f.side, y - F.hangDrop, this.hangZ(f) - 2 * f.oz * f.side, f.shape, R - .1, H - .1)) { f.ox *= -1; f.oz *= -1; } // the free side (wall carpet)
    if (s.free(this.hangX(f), y - F.hangDrop, this.hangZ(f), f.shape, R - .1, H - .1)) { f.low = false; return true; }
    f.low = true; return push && s.free(this.hangX(f), Math.max(this.y, y - F.hangDrop), this.hangZ(f), f.shape, R - .12, H - .1);
  }

  grab(push) {
    const f = this.hold; this.mode = HANG; this.catches++; this.vx = this.vy = this.vz = 0; this.aim.shape = null; this.grounded = false; this.surface = f.shape.surface; this.groundTag = f.shape.tag;
    this.pushX = push ? this.wx : this.jx; this.pushZ = push ? this.wz : this.jz; this.sx = this.x; this.sy = this.y; this.sz = this.z; this.moved = 0; this.goUp = false; this.lift = 0; this.wallOn = null; this.saving = false;
    this.reach = f.low ? 0 : clamp(Math.hypot(this.hangX(f) - this.x, this.holdY(f) - F.hangDrop - this.y, this.hangZ(f) - this.z) / 14, .05, .16); this.fire('catch', .6);
  }

  hanging(h) {
    const f = this.hold; this.moved += h; this.yaw = turnTo(this.yaw, Math.atan2(-f.ox, -f.oz), F.turn * 1.4 * h);
    const x = this.hangX(f), y = this.holdY(f) - F.hangDrop, z = this.hangZ(f), jump = this.time - this.jumpAt <= F.buffer;
    if (this.moved < this.reach) { const p = this.moved / this.reach, k = p * p * (3 - 2 * p); this.x = this.sx + (x - this.sx) * k; this.y = this.sy + (y - this.sy) * k; this.z = this.sz + (z - this.sz) * k; return; }
    if (!f.low) { this.x = x; this.y = y; this.z = z; }
    if (this.frozen) return;
    const same = this.amount > .3 && this.wx * this.pushX + this.wz * this.pushZ > .5, to = -(this.wx * f.ox + this.wz * f.oz); // same: still pushing as in the jump
    if (!same && this.amount > .3) this.pushX = this.pushZ = 0; // the direction of the jump means "up there" until he pushes somewhere else
    if (f.low || jump || same || this.amount > .4 && to > .5 || this.hangStill > .5) { // hangStill: pushes along it and does not get on
      this.hangStill = 0;
      this.clear(f.ox, f.oz, this.holdY(f) + f.top); this.jumpAt = -9; this.mode = CLIMB; f.past = f.under = false; this.moved = 0; this.sx = this.x; this.sy = this.y; this.sz = this.z; this.ex = x - f.ox * (f.side + f.inset); this.ey = this.holdY(f) + f.top + .01; this.ez = z - f.oz * (f.side + f.inset);
      this.climbTime = clamp(.14 + (this.ey - this.sy) * .1, .2, .4); this.fire('climb', .5); return;
    }
    if (this.amount > .5 && to < -.6) { this.letGo(); return; }
    let still = this.amount > .4;
    if (this.amount > .4 && f.len > .1) { // along the branch, hand over hand
      const ux = (f.bx - f.ax) / f.len, uz = (f.bz - f.az) / f.len, v = this.wx * ux + this.wz * uz, t = f.t; f.t = clamp(t + v * F.shimmy * h / f.len, 0, 1);
      if (!this.fits(f, false)) f.t = t; still = Math.abs(f.t - t) * f.len < .2 * h;
    }
    this.hangStill = still ? this.hangStill + h : 0;
  }
  letGo() { this.mode = FREE; this.wallOn = null; this.noWall = this.time + .5; this.vx = this.vy = this.vz = 0; this.ownJump = false; this.noCatch = this.time + F.pause; this.airTime = .1; this.nx0 = 1e9; this.leftY = this.y; }

  climbing(h) {
    this.moved += h; const p = Math.min(1, this.moved / this.climbTime), rise = .62, e = v => v * v * (3 - 2 * v), f = this.hold;
    this.yaw = turnTo(this.yaw, Math.atan2(-f.ox, -f.oz), F.turn * 1.4 * h);
    if (f.under) { const m = 1 - .3 / this.climbTime, k = Math.min(1, p / m), q = clamp((p - m) / (1 - m), 0, 1); f.hands = p < m; this.x = this.sx + (this.ex - this.sx) * k; this.z = this.sz + (this.ez - this.sz) * k; this.y = this.sy + (this.ey - this.sy) * e(q); if (p < m) this.yaw = turnTo(this.yaw, Math.atan2(f.ox, f.oz), F.turn * 2.8 * h); }
    else if (f.wall) { const k = e(Math.min(1, p * 1.6)); this.y = this.sy + (this.ey - this.sy) * e(clamp((p - .4) / .6, 0, 1)); this.x = this.sx + (this.ex - this.sx) * k; this.z = this.sz + (this.ez - this.sz) * k; } // out from under an edge, then up
    else if (p < rise) { const k = e(Math.min(1, p / rise * 1.8)); this.y = this.sy + (this.ey - this.sy) * e(p / rise); this.x = this.sx + (this.mx - this.sx) * k; this.z = this.sz + (this.mz - this.sz) * k; }
    else { const k = e((p - rise) / (1 - rise)); this.y = this.ey; this.x = this.mx + (this.ex - this.mx) * k; this.z = this.mz + (this.ez - this.mz) * k; }
    if (p === 1 && f.wall) { this.mode = WALL; this.wallOn = f.wall; this.wnx = f.ox; this.wnz = f.oz; this.wallSpeed = 0; this.nx0 = 1e9; return; } // round an overhang, back on the next wall
    if (p < 1) return;
    this.mode = FREE; this.vx = this.vz = 0; this.vy = 0; this.grounded = true; this.ground = this.standing = f.shape; this.ownJump = false; this.lastGround = this.time; this.groundTime = 0; this.nx0 = 1e9; this.heldX = this.ix; this.heldY = this.iy; this.edgeTime = 0;
  }

  // ------------------------------------------------ hand over hand: trunk, presents, table, chair

  /** Something he can climb within `reach` of his skin, turned toward (px, pz) by at least the cosine `cone` (left out: what he pushes against). Its side goes to wnx, wnz. */
  wallAhead(reach, cone, px = -this.wx, pz = -this.wz) {
    const s = this.solids; let best = null, deep = 0, bx = 0, by = 0, bz = 0;
    for (let i = 0; i < this.nearCount; i++) {
      const g = this.near[i]; if (!g.scale || !(s.contact(g, this.x, this.y + .05, this.z, R + reach, H - .05) > deep) || s.ny > .6 || s.ny < -.9) continue;
      const l = Math.hypot(s.nx, s.nz), nx = s.nx / l, nz = s.nz / l, m = g.m, to = g.fold && this.mode !== WALL ? nx * m[6] + nz * m[8] : 0, flat = to > .3 ? 1 : to < -.3 && g.thin < 9 ? -1 : 0; if ((flat ? (m[6] * px + m[8] * pz) * flat : nx * px + nz * pz) >= cone) { /* a cloth: how he stands to the whole of it, not to one fold */ deep = s.depth; best = g; bx = nx; bz = nz; by = s.ny; }
    }
    if (best && best.fold && (bx * best.m[6] + bz * best.m[8] > .1 || best.thin < 9)) { const w = bx * best.m[6] + bz * best.m[8] > 0 ? 1.2 : -1.2; bx += best.m[6] * w; bz += best.m[8] * w; const l = Math.hypot(bx, bz); bx /= l; bz /= l; } // in a fold he still looks at the cloth, not along it
    if (best) { this.wnx = bx; this.wnz = bz; this.wallDeep = best.kind === BOX && best.upright ? R + reach - (R + reach - deep) * Math.sqrt(1 - by * by) : deep; this.wny = by; this.wallTag = best.tag; } return best;
  }

  /** The inner side of the table cloth leads nowhere: the table top is over it. */
  behind(g, x, y, z) { return g.tag === 'Table' && g.surface === 'Cloth' && this.solids.ray(x, y + 1, z, 0, 1, 0, 40) < g.cy + g.hy - y; }

  startWall(saved = false, cone = F.airCone) {
    const g = saved ? this.wallAhead(.5, .5, this.wnx, this.wnz) : this.wallAhead(.5, cone); this.pushTime = 0; if (!g) return; if (this.behind(g, this.x, this.y, this.z)) return; this.aim.shape = null; this.leapt = false; this.wallOn = g; if (this.pullUp()) return;
    this.mode = WALL; this.vx = this.vy = this.vz = 0; this.grounded = this.ownJump = false; this.ground = null; this.wallSpeed = this.wallTime = this.lowTime = this.slipTime = this.landing = 0; this.heldX = saved || cone < 0 ? 0 : this.ix; this.heldY = saved || cone < 0 ? 0 : this.iy; this.saving = false; this.leftY = this.y;
    this.surface = g.surface; this.groundTag = g.tag; this.catches++; this.fire('catch', .4);
  }

  /** The edge is within reach and there is room to stand (dx, dz: looked at from a little further along): up he goes. */
  pullUp(dx = 0, dz = 0, only = false) {
    if (this.wallOn.tag === 'Curtain') return !only && this.over(); // cloth is nothing to stand on: onto the rail
    const s = this.solids, nx = this.wnx, nz = this.wnz, y = this.y, X = this.x + dx, Z = this.z + dz;
    for (let k = 0; k < 5; k++) {
      const q = k > 2 ? k > 3 ? .45 : .55 : .8 + k * .35, x = X - nx * q, z = Z - nz * q; let top = s.floorAt(x, z, y + F.wallTop, y + .12); if (top === -Infinity || Math.abs(s.floorAt(x - nx * .2, z - nz * .2, y + F.wallTop + .3, y) - top) > .3) continue;
      if (!s.free(x, top + .02, z)) top += .22; // (a slope: the shoulder of the teapot)
      if (!s.free(x, top + .02, z) || !s.free(X + nx * .04, top + .02, Z + nz * .04, null, R - .06, H - .1) || s.inside((X + x) / 2, top + .05, (Z + z) / 2, R - .1, H - .1) > .12) continue; // (nor through a thin back wall)
      if (!only) { this.clear(nx, nz, top); this.hoist(this.wallOn, x, top + .01, z, nx, nz, this.mx, this.mz); } return true;
    }
    return false;
  }
  /** Where he goes up on his way to height y1, so that no rim, chair back or neighbour goes through him: (mx, mz), a little outward or to the side of where he is. */
  clear(nx, nz, y1) {
    const s = this.solids, up = y1 - this.y; let least = 9; this.mx = this.x; this.mz = this.z;
    for (const a of SIDES) for (let q = 0; q < 1; q += .1) {
      const x = this.x + nx * q - nz * a, z = this.z + nz * q + nx * a; let v = 0; for (let k = 1; k < 5 && v < least; k++) v = Math.max(v, this.solids.inside(x, this.y + up * k * .25 + .02, z, R - .05, H - .1));
      if (v + (Math.abs(a) + q) * .02 < least) { least = v + (Math.abs(a) + q) * .02; this.mx = x; this.mz = z; } if (!v) return;
    }
  }
  /** The movement itself: to (x, y, z) with his face against (nx, nz), past (mx, mz); then he stands there, or climbs on at `wall`. */
  hoist(shape, x, y, z, nx, nz, mx = this.x, mz = this.z, wall = null) {
    const f = this.hold; f.shape = shape; f.wall = wall; f.past = f.under = false; f.ox = nx; f.oz = nz; f.low = false; this.mode = CLIMB; this.moved = 0; this.sx = this.x; this.sy = this.y; this.sz = this.z; this.mx = mx; this.mz = mz; this.ex = x; this.ey = y; this.ez = z; this.vx = this.vy = this.vz = 0; this.grounded = this.ownJump = false; this.wallOn = null;
    this.climbTime = clamp(.14 + Math.abs(y - this.y) * .1 + Math.hypot(mx - this.x, mz - this.z) * .1, .2, .7); if (wall) this.climbTime = clamp(.2 + Math.hypot(x - this.x, z - this.z) * .07, .25, .8); this.fire('climb', .5);
  }

  inTheWay() {
    const s = this.solids; let deep = 0, on = null, nx = 0, ny = 0, nz = 0;
    for (let i = 0; i < this.nearCount; i++) if (!(this.near[i].tag === 'Carpet' && this.wallOn && this.wallOn.tag === 'WallCarpet') && s.contact(this.near[i], this.x, this.y + .02, this.z, R - .03, H - .04) > deep) { deep = s.depth; on = this.near[i]; nx = s.nx; ny = s.ny; nz = s.nz; }
    this.hitY = ny; return on;
  }

  scaling(h) {
    const s = this.solids, nx = this.wnx, nz = this.wnz, tx = -nz, tz = nx, g0 = this.wallOn, x = this.x, y = this.y, z = this.z; let up = 0, side = 0; this.wallTime += h; this.look();
    this.yaw = turnTo(this.yaw, Math.atan2(-nx, -nz), F.turn * h); if (this.frozen) { this.wallSpeed = 0; return; }
    if (!this.amount) this.heldX = this.heldY = 0;
    else if (this.ix * this.heldX + this.iy * this.heldY > .9) up = this.amount; // the thumb still pushes as when he took hold: up, wherever the camera has gone meanwhile
    else { this.heldX = this.heldY = 0; const facing = g0.tag !== 'Trunk' && -(Math.sin(this.camYaw) * nx + Math.cos(this.camYaw) * nz) > .25, to = facing ? this.iy : -(this.wx * nx + this.wz * nz), a = facing ? -this.ix : this.wx * tx + this.wz * tz; if (to > .9) { this.heldX = this.ix; this.heldY = this.iy; } if (Math.abs(to) > .3) up = clamp(to * 1.3, -1, 1) * this.amount; if (Math.abs(a) > .4) side = a * this.amount; }
    if (up > .5 && !side && this.trapped(h, 0) && this.squeeze()) return;
    const trunk = up > 0 && g0.tag === 'Trunk'; this.upX = trunk ? this.heldX : 0; this.upY = trunk ? this.heldY : 0;
    if (this.time - this.jumpAt <= F.buffer) return this.leap(up, side);
    if ((this.slipTime -= h) > 0 && up) { side = this.slip; up = Math.abs(up) * .3; }

    this.wallSpeed += (up * g0.scale * (up < 0 ? (F.scaleDown[g0.tag] ?? F.quickDown) : 1) - this.wallSpeed) * Math.min(1, h * 12); this.y += this.wallSpeed * h; const v = side * g0.scale * F.sideways * h; this.x += tx * v; this.z += tz * v;
    let g = this.wallAhead(.5, .3, nx, nz); if (!g && side) { this.y = y; this.wallSpeed = 0; g = this.wallAhead(.5, .3, nx, nz); } // at its end he still goes sideways
    if (!g) { // past its end: he stays there; pulling down a moment longer lets go
      this.x = x; this.y = y; this.z = z; this.wnx = nx; this.wnz = nz; this.wallSpeed = 0; if (!(g = this.wallAhead(.5, .3, nx, nz)) || (up < 0 && (this.lowTime += h) > .3)) { this.letGo(); return; }
      if (up > 0 && !this.pullUp() && !this.over()) { this.y += .5; const on = this.inTheWay(); this.y = y; if (!on || !this.around(on)) this.sidestep(); } return; // (something lies on top of it, the cat on the arm of the chair: out and over that)
    }
    this.wallOn = g; this.surface = g.surface; this.groundTag = g.tag; if (up >= 0) this.lowTime = 0;
    const d = clamp(this.wallDeep - .49, -6 * h, 6 * h); this.x += this.wnx * d; this.z += this.wnz * d; // his chest stays an arm's bend away from it
    if ((!g.upright || g.lean || g.fold) && s.contact(g, this.x, this.y, this.z) > 0 && s.ny < .6) { const f = Math.max(.3, Math.hypot(s.nx, s.nz)), k = Math.min(s.depth / f, .1) / f; this.x += s.nx * k; this.z += s.nz * k; }

    let on = this.inTheWay(); if (on && !on.round && (on.kind !== BOX || on.fold) && Math.abs(this.hitY) < .85) { s.contact(on, this.x, this.y + .02, this.z, R - .03, H - .04); const f = Math.max(.3, Math.hypot(s.nx, s.nz)), k = Math.min(s.depth / f + .01, .12) / f; this.x += s.nx * k; this.z += s.nz * k; on = this.inTheWay(); }
    if (on) {
      if (this.hitY > .55 && this.wallSpeed <= 0) { this.mode = FREE; this.wallOn = null; this.vy = 0; this.grounded = true; this.ground = this.standing = on; this.groundTime = this.pushTime = 0; this.lastGround = this.time; this.nx0 = 1e9; return; } // down again
      if (on.round && (up > 0 || side) && this.onto(on)) return;
      const qx = this.x, qy = this.y, qz = this.z; this.x = x; this.z = z;
      if (this.inTheWay()) { this.x = qx; this.z = qz; this.y = y; if (this.inTheWay()) { this.x = x; this.z = z; } }
      if (this.y === y && qy !== y) { this.wallSpeed = 0; if (up > 0 ? !this.around(on) : up < 0 && g.kind !== BOX) this.sidestep(up < 0); return; }
    }
    if (up > 0) { if (g.tag === 'Table' && g.surface === 'Wood' && this.under(y)) return; this.pullUp(); }
  }

  /** Pushes on for a while and gets nowhere: held in a gap between presents (flat 0: only height counts). */
  trapped(h, flat = 1) {
    if (this.amount <= .35 || this.stopped || (Math.abs(this.x - this.trapX) + Math.abs(this.z - this.trapZ)) * flat + Math.abs(this.y - this.trapY) > .3) { this.trapX = this.x; this.trapY = this.y; this.trapZ = this.z; this.trapTime = 0; return false; }
    return (this.trapTime += h) > .8;
  }
  /** Out of such a gap: up onto the nearest present in the direction he pushes. */
  squeeze() {
    this.trapTime = .4; const s = this.solids, to = Math.atan2(this.wx, this.wz); let best = 1e9, on = null, bx = 0, by = 0, bz = 0; s.near(this.x - 3, this.y, this.z - 3, this.x + 3, this.y + 7, this.z + 3);
    const n = s.count, list = this.maybe || (this.maybe = []); for (let i = 0; i < n; i++) list[i] = s.list[i];
    const shut = up => { for (let i = 0; i < n; i++) if (list[i].tag !== 'Gift') for (let q = .5; q < up; q += .5) if (s.contact(list[i], this.x, this.y + q, this.z, R - .05, H) > .1) return true; return false; }; // something else over him, a chair
    for (let i = 0; i < n; i++) {
      const g = list[i], up = g.cy + g.hy + .01 - this.y; if (g.tag !== 'Gift' || !g.upright || up < .3 || up > 6.5) continue;
      for (let k = 0; k < 9; k++) for (let q = .5; q < 2.7; q += .3) {
        const a = to + (k & 1 ? k + 1 >> 1 : -k >> 1) * .3, x = this.x + Math.sin(a) * q, z = this.z + Math.cos(a) * q, cost = q + k * .15 + up * .3; if (cost >= best || !(s.contact(g, x, this.y + up - .05, z, .1, .2) > 0) || !s.free(x, this.y + up, z) || up > 1 && shut(up)) continue;
        best = cost; on = g; bx = x; by = this.y + up; bz = z;
      }
    }
    if (!on) return false; const l = Math.hypot(bx - this.x, bz - this.z); this.wallOn = on; this.hoist(on, bx, by, bz, (this.x - bx) / l, (this.z - bz) / l); return true;
  }

  /** Something hangs over him that has no way past: a little to the side, where there is one. */
  sidestep(down = false) {
    if (this.slipTime > -.4) return; const s = this.solids, tx = -this.wnz, tz = this.wnx, round = this.wallOn.kind === CAPSULE || this.wallOn.kind === CONE, rx = this.x - this.wallOn.cx, rz = this.z - this.wallOn.cz; let best = 0;
    for (let k = 1; k < 9 && !best; k++) for (const q of [k, -k]) {
      let dx = tx * q * .3, dz = tz * q * .3; if (round) { const a = q * .14, l = Math.hypot(rx, rz), w = down ? 1 + Math.max(0, .05 - .4 * (this.wallOn.lean || 0)) / l : 1, c = Math.cos(a) * w, n = Math.sin(a) * w; dx = rx * c - rz * n - rx; dz = rx * n + rz * c - rz; }
      if (down) { if (s.free(this.x + dx, this.y - .4, this.z + dz)) { best = q; break; } continue; }
      const ix = dx - this.wnx * .6, iz = dz - this.wnz * .6; // beside something that juts out, the edge may lie further in
      if (s.free(this.x + dx, this.y, this.z + dz) && (this.pullUp(dx, dz, true) || s.free(this.x + ix, this.y, this.z + iz) && this.pullUp(ix, iz, true) || s.free(this.x + dx, this.y + .7, this.z + dz) && s.contact(this.wallOn, this.x + dx, this.y + .7, this.z + dz, R + .4, H) > 0 && Math.abs(s.ny) < .5)) { best = q; break; }
    }
    const g = this.wallOn, small = g.kind === BOX && g.upright && g.hx < 5 && g.hz < 5, thin = small || g.kind === CONE && g.r < 2.4, on = this.slipTime > -1.2 && this.slip * (Math.hypot(this.x - this.slipX, this.z - this.slipZ) < .05 ? -1 : 1), end = small && (this.x - g.cx) * tx + (this.z - g.cz) * tz < 0 ? -1 : 1; this.slip = best ? Math.sign(best) : thin ? on || end : 0; this.slipX = this.x; this.slipZ = this.z; this.slipTime = best ? Math.abs(best) * (round ? .14 * Math.hypot(rx, rz) : .3) / (g.scale * F.sideways) + .06 : thin ? .5 : 0; // round a leg until a way up is found
  }

  /** A branch in his way (beside or over him): he climbs onto it. */
  onto(b) {
    const s = this.solids, ux = b.bx - b.ax, uz = b.bz - b.az, q = Math.min(F.endMargin, b.len * .3) / b.len, t0 = clamp(((this.x - b.ax) * ux + (this.z - b.az) * uz) / (ux * ux + uz * uz), q, 1 - q);
    for (let k = 0; k < 4; k++) {
      const t = Math.min(1 - q, t0 + k * .5 / b.len), x = b.ax + ux * t, y = b.ay + (b.by - b.ay) * t + b.r, z = b.az + uz * t; if (y - this.y < -.3 || y - this.y > Math.max(2.7, H + .15 + 2 * b.r) || !s.free(x, y + .02, z, b, R - .04, H - .1)) continue;
      let i = (this.x - x) * -b.dz + (this.z - z) * b.dx < 0 ? -1 : 1; const w = b.r + R + .06;
      for (let n = 0; n < 2; n++, i = -i) { const mx = x - b.dz * i * w, mz = z + b.dx * i * w; if (!s.free(mx, this.y + .1, mz, null, R - .1, H - .2) || !s.free(mx, y, mz, null, R - .1, H - .1)) continue; const trunk = this.wallOn.tag === 'Trunk', up = y - this.y; this.hoist(b, x, y + .01, z, trunk ? this.wnx : -b.dz * i, trunk ? this.wnz : b.dx * i, mx, mz); if (trunk) { this.hold.past = true; this.climbTime = clamp(up / F.past, .3, .8); } return true; } // on the trunk he keeps his face to it and goes on hand over hand, past the branch and onto it
    }
    return false;
  }

  /** Something round just past the end of what he climbs (the rail over the curtain): onto it. */
  over() { for (let i = 0; i < this.nearCount; i++) { const g = this.near[i]; if (g.round && this.solids.contact(g, this.x, this.y + .3, this.z, R + (g.tag === 'Rail' ? 3 : .6), H) > 0 && this.onto(g)) return true; } return false; }

  /** What he could hold if he hung there. */
  holdAt(x, y, z) { const s = this.solids; s.near(x - 1, y, z - 1, x + 1, y + H, z + 1); let deep = 0, on = null; for (let i = 0; i < s.count; i++) { const g = s.list[i]; if (g.scale && g.tag !== 'Wire' && s.contact(g, x, y, z, R + .4, H) > deep && s.ny < .6 && s.ny > -.85) { deep = s.depth; on = g; } } return on; }

  /** He walks off an edge toward something close before him (from the seat of the chair to the hanging cloth): takes hold of it. */
  reachOver() {
    const s = this.solids; for (let q = .3; q < 1; q += .3) {
      const x = this.x + this.wx * q, z = this.z + this.wz * q, on = this.holdAt(x, this.y + .2, z); if (!on || !s.free(x, this.y + .2, z) || s.inside(this.x + this.wx * q / 2, this.y + .1, this.z + this.wz * q / 2) > .1) continue; s.contact(on, x, this.y + .2, z, R + .4, H); const l = Math.hypot(s.nx, s.nz), nx = s.nx / l, nz = s.nz / l;
      if (nx * this.wx + nz * this.wz > -.5) continue; this.wnx = nx; this.wnz = nz; if (this.behind(on, x, this.y + .2, z)) continue; this.aim.shape = null; this.pushTime = 0; this.leapt = this.saving = false; this.heldX = this.ix; this.heldY = this.iy; this.leftY = this.y; this.catches++; this.hoist(on, x, this.y + .2, z, nx, nz, x, z, on); return true;
    }
    return false;
  }

  /** Under an overhang he can climb as well (the seat of the chair): round its edge. */
  around(on) {
    const s = this.solids; for (const w of s.wires) { // a wire leads out under it
      const up = w.ay - this.y; if (up < 1 || up > 2.9 || Math.hypot(w.ax - this.x, w.az - this.z) > 3) continue; const l = Math.hypot(w.bx - w.ax, w.bz - w.az), dx = (w.bx - w.ax) / l, dz = (w.bz - w.az) / l; if (dx * this.wnx + dz * this.wnz < .45) continue;
      let q = l; for (; q < l + 3; q += .1) if (s.free(w.ax + dx * q, w.ay + .5, w.az + dz * q)) break; const x = w.ax + dx * q, z = w.az + dz * q; const to = this.holdAt(x, w.ay + .5, z);
      if (to && s.free(x, w.ay - F.hangDrop, z)) { this.y = w.ay - F.hangDrop; this.hoist(to, x, w.ay + .5, z, dx, dz, x, z, to); this.hold.under = true; this.climbTime = q / F.underSpeed + .3; return true; }
    }
    if (on.tag === 'Wire') { this.slip = 1; this.slipTime = .15; return true; }
    if (!on.scale || !on.upright) return false;
    const m = on.m, box = on.kind === BOX, turn = box ? Math.round(Math.atan2(this.wnx * m[0] + this.wnz * m[2], this.wnx * m[6] + this.wnz * m[8]) / (Math.PI / 2)) * Math.PI / 2 : 0; // first straight away from what he holds (square to the edge over him), then to the sides
    for (let k = 0; k < 3; k++) {
      const a = turn + (k ? k > 1 ? Math.PI / 2 : -Math.PI / 2 : 0), c = Math.cos(a), n = Math.sin(a), dx = box ? m[0] * n + m[6] * c : this.wnx * c + this.wnz * n, dz = box ? m[2] * n + m[8] * c : this.wnz * c - this.wnx * n;
      for (let q = .3; q < F.under; q += .1) { const x = this.x + dx * q, z = this.z + dz * q; if (!s.free(x, this.y - .1, z) && !s.free(x, this.y + .05, z)) break; if (s.free(x, this.y + .5, z) && s.free(x, this.y + 1, z)) { if (!(on = this.holdAt(x, this.y + 1, z)) || this.behind(on, x, this.y + 1, z)) break; this.hoist(on, x, this.y + 1, z, dx, dz, x, z, on); if (q > 3.2) { this.hold.under = true; this.climbTime = q / F.underSpeed + .3; } return true; } }
    }
    return false;
  }
  /** From a leg of the table out under the edge of the hanging cloth and onto its outside. From a side of the leg that has none he goes round it at that height (y0) until there is one. */
  under(y0) {
    const s = this.solids, m = this.wallOn.m; let best = 9.5, on = null, bx = 0, bz = 0, by = 0, near = 9.5, turn = 0; const n = this.nearCount && s.near(this.x - 10, this.y, this.z - 10, this.x + 10, this.y + 4, this.z + 10);
    for (let i = 0; i < n; i++) {
      const g = s.list[i], low = g.cy - g.hy; if (g.tag !== 'Table' || g.surface !== 'Cloth' || !g.upright || g.hy < 2 || this.y + H < low - .25 || this.y + H > low) continue;
      for (let k = 0; k < 4; k++) { // the four sides of the leg, also when he holds it by a corner
        const l = k & 1 ? 6 : 0, w = k & 2 ? -1 : 1, dx = m[l] * w, dz = m[l + 2] * w, wide = Math.abs(dx * g.m[0] + dz * g.m[2]) * g.hx + Math.abs(dx * g.m[6] + dz * g.m[8]) * g.hz, side = dx * g.m[6] + dz * g.m[8] > .7 && g.fold, u = side ? (this.x - g.cx) * g.m[0] + (this.z - g.cz) * g.m[2] : 0, q = (g.cx - this.x) * dx + (g.cz - this.z) * dz + (side ? Math.max(s.front(g, u - R, .6 - g.hy), s.front(g, u, .6 - g.hy), s.front(g, u + R, .6 - g.hy)) : wide) + R + .02, along = Math.abs((g.cx - this.x) * -dz + (g.cz - this.z) * dx);
        if (wide > 3 || q < .5 || q >= best || along > Math.abs(dz * g.m[0] - dx * g.m[2]) * g.hx + Math.abs(dz * g.m[6] - dx * g.m[8]) * g.hz - .5) continue;
        const to = dx * this.wnx + dz * this.wnz; if (to > -.3 && s.free(this.x + dx * q, low - .5, this.z + dz * q)) { best = q; on = g; bx = dx; bz = dz; by = low - .5; } else if (to < .5 && q < near) { near = q; turn = Math.sign(dz * this.wnx - dx * this.wnz) || 1; }
      }
    }
    if (!on) { if (turn) { this.y = y0; this.slip = turn; this.slipTime = .15; } return false; } this.hoist(on, this.x + bx * best, by, this.z + bz * best, bx, bz, this.x, this.z, on); return true;
  }

  /** Jump: to a branch near by when there is one (pushing to the side or back: only in that direction); otherwise off the wall. Still pushing toward it and no branch in reach: he never lets go, he only pulls harder for a moment. */
  leap(up, side) {
    const nx = this.wnx, nz = this.wnz, on = up > 0 || !this.amount; this.jumpAt = -9;
    if (up > 0) { const v = this.vy; this.vy = JUMP; this.from = this.wallOn; this.choose(true); this.vy = v; if (!this.aim.shape) { this.wallSpeed = this.wallOn.scale + 3; this.fire('climb', .3); return; } }
    this.mode = FREE; this.from = this.wallOn; this.fromY = this.y; this.wallOn = null; this.jumps++; this.airTime = .1; this.vy = JUMP; this.ownJump = this.leapt = true; this.nx0 = 1e9; this.leftY = this.y; this.choose(on);
    if (this.aim.shape) { this.vx = nx * 2; this.vz = nz * 2; this.noWall = this.time + .3; }
    else { this.vy = JUMP * .8; this.vx = nx * 8 + this.wx * 3 * this.amount; this.vz = nz * 8 + this.wz * 3 * this.amount; this.noWall = this.time + .5; }
    this.fire('jump', 1);
  }
}
