// The heap of presents under the fir and the pile that leads to the table. tools/gifts.py lays them out (data/gifts.json); here they are wrapped.
// Papers are one shape with one picture (8 papers side by side: the room's own three and five painted here), ribbons and bows a second one, the soft shadow a third: 3 draw calls.
// What is drawn and what is solid come from the same numbers: giftBoxes() -> boxes for colliders.json's list.
import * as THREE from 'three';

const PLAIN = 0, CROSS = 1, TWO = 2, ROUND = 3, SQUARE = .765, LIFT = .03;                                       // how the ribbon goes round; a hat box is two squares across each other for his feet
const RIBBONS = ['#e6a838', '#dbe0f0', '#9e0d0d', '#12572a', '#ecdfc0'].map(c => new THREE.Color(c));            // gold silver red green ivory: the first three are the old presents' own
const COLS = 4, ROWS = 2, PAD = 1 / 32;
const sat = x => Math.min(1, Math.max(0, x)), url = path => new URL('../' + path, import.meta.url);
const random = seed => () => { seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const read = ([x, y, z, hx, hy, hz, yaw, tilt, paper, ribbon, band, bow, shade]) => ({ c: [x, y, z], h: [hx, hy, hz], yaw: yaw * Math.PI / 180, tilt: tilt * Math.PI / 180, paper, ribbon, band, bow, shade });
const turned = (yaw, tilt) => { const a = Math.sin(yaw / 2), b = Math.cos(yaw / 2), c = Math.sin(tilt / 2), d = Math.cos(tilt / 2); return [b * c, a * d, -a * c, b * d]; };

/** The solid boxes of data/gifts.json, in the form of colliders.json. */
export function giftBoxes(data) {
  const out = [], box = (g, h, yaw) => out.push({ c: g.c, h, q: turned(yaw, g.tilt), tag: 'Gift', surface: 'Card' });
  for (const g of data.gifts.map(read)) if (g.band !== ROUND) box(g, g.h, g.yaw); else for (const a of [0, Math.PI / 4]) box(g, [g.h[0] * SQUARE, g.h[1], g.h[2] * SQUARE], g.yaw + a);
  return out;
}
/** The bows, roughly, as boxes of the same form: nobody bumps into them, but they hide what is behind them (hiding.js). */
export function giftBows(data) {
  return data.gifts.map(read).filter(g => g.bow).map(g => {
    const wide = Math.min(1, Math.max(.2, Math.min(g.h[0], g.h[2]) * .3)), thick = wide * .6, out = wide * 1.7, u = [[0, 1, 0], [0, 0, 1], [1, 0, 0], [0, 0, -1], [-1, 0, 0]][g.bow - 1], top = g.bow === 1, turn = turned(g.yaw, g.tilt); // the tails hang down the side
    const c = v.set(...u.map((x, i) => x * (g.h[i] + thick))); if (!top) c.y = g.h[1] - wide * 1.55; c.applyQuaternion(q.set(...turn)); return { c: [g.c[0] + c.x, g.c[1] + c.y, g.c[2] + c.z], h: u.map((x, i) => x ? thick : i === 1 ? wide * 2.15 : out), q: turn, tag: 'Bow', surface: 'Cloth' };
  });
}

// ---------------- paper ----------------

function flake(x, cx, cy, r, points, wide) { // a printed snowflake, or with 8 points and wide arms a rosette
  x.save(); x.translate(cx, cy); for (let i = 0; i < points; i++) { x.rotate(Math.PI * 2 / points); x.beginPath(); x.moveTo(0, 0); x.quadraticCurveTo(r * wide, r * .55, 0, r); x.quadraticCurveTo(-r * wide, r * .55, 0, 0); x.fill(); } x.restore();
}
/** All papers in one picture. s: size of one of them in px. */
function paint(pictures, s) {
  const canvas = document.createElement('canvas'), x = canvas.getContext('2d'); canvas.width = s * COLS; canvas.height = s * ROWS;
  const rows = (n, f) => { const d = s / n; for (let j = -1; j <= n; j++) for (let i = -1; i <= n; i++) f((i + (j & 1 ? 1 : .5)) * d, (j + .5) * d, i, j); }, base = c => { x.fillStyle = c; x.fillRect(0, 0, s, s); };
  const print = [
    ...[0, 1, 2].map(k => () => { const p = pictures[k], w = s * (1 - 2 * PAD); if (!p) return base(['#99100f', '#16285a', '#a87321'][k]); for (const j of [-1, 0, 1]) for (const i of [-1, 0, 1]) x.drawImage(p, s * PAD + i * w, s * PAD + j * w, w, w); }),   // the room's own: red with snowflakes, blue with stars, golden check
    () => { print[0](); x.globalCompositeOperation = 'hue'; base('#0c8a34'); x.globalCompositeOperation = 'multiply'; base('#d5e8d4'); x.globalCompositeOperation = 'source-over'; },   // the red one in fir green
    () => { base('#eadfc8'); rows(5, (a, b, i, j) => { x.fillStyle = (i + j) % 3 ? '#a81d1c' : '#1f6a37'; flake(x, a, b, s * .062, 6, .5); x.fillStyle = '#c99a3d'; x.beginPath(); x.arc(a + s * .1, b, s * .009, 0, 7); x.fill(); }); },   // cream with red and green flakes
    () => { base('#eee2ca'); x.save(); x.rotate(Math.PI / 4); for (let k = -8; k < 16; k++) { const w = s * 1.4143 / 8; x.fillStyle = '#a31618'; x.fillRect(k * w, -s, w * .5, s * 4); x.fillStyle = '#c4912f'; x.fillRect(k * w + w * .62, -s, w * .08, s * 4); } x.restore(); },   // sugar stick stripes
    () => { base('#a77a48'); x.fillStyle = 'rgba(80,48,20,.12)'; for (let k = 0; k < 64; k += 2) x.fillRect(0, k * s / 64, s, s / 64); rows(4, (a, b) => { x.fillStyle = '#f0e6d0'; flake(x, a, b, s * .07, 8, .22); x.beginPath(); x.arc(a + s * .125, b, s * .012, 0, 7); x.fill(); }); },   // brown paper with white stars
    () => { base('#5a0f22'); rows(5, (a, b) => { x.fillStyle = '#d3a043'; flake(x, a, b, s * .058, 8, .42); x.fillStyle = '#5a0f22'; x.beginPath(); x.arc(a, b, s * .017, 0, 7); x.fill(); x.fillStyle = '#e8c878'; for (const k of [-1, 1]) { x.beginPath(); x.arc(a + s * .1, b + k * s * .03, s * .008, 0, 7); x.fill(); } }); },   // wine red with golden rosettes
  ];
  print.forEach((f, i) => { x.save(); x.beginPath(); x.rect(i % COLS * s, (i / COLS | 0) * s, s, s); x.clip(); x.translate(i % COLS * s, (i / COLS | 0) * s); f(); x.restore(); });
  const t = new THREE.CanvasTexture(canvas); t.colorSpace = THREE.SRGBColorSpace; t.name = 'gift papers'; return t;
}

// ---------------- shapes ----------------

class Build {
  constructor() { this.p = []; this.n = []; this.t = []; this.c = []; this.i = []; this.b = new Map(); }
  soft(i, up) { this.b.set(i, up); return i; }                                                                    // point i of a bow, so far from the paper
  at(p, n, u, v, r, g, b) { this.p.push(p.x, p.y, p.z); this.n.push(n.x, n.y, n.z); this.t.push(u, v); this.c.push(r, g, b); return this.p.length / 3 - 1; }
  twin(i, j) { for (const [a, n, from] of [[this.p, 3, i], [this.n, 3, i], [this.c, 3, i], [this.t, 2, j]]) for (let k = 0; k < n; k++) a.push(a[from * n + k]); return this.p.length / 3 - 1; }   // point i once more, with the place in the picture of point j
  tri(a, b, c) { // the corners in the order that faces the way their normals point
    const p = this.p, n = this.n, d = (i, k) => p[i * 3 + k] - p[a * 3 + k], u = [d(b, 0), d(b, 1), d(b, 2)], o = [d(c, 0), d(c, 1), d(c, 2)]; let s = 0; for (let k = 0; k < 3; k++) s += (u[(k + 1) % 3] * o[(k + 2) % 3] - u[(k + 2) % 3] * o[(k + 1) % 3]) * (n[a * 3 + k] + n[b * 3 + k] + n[c * 3 + k]);
    if (s < 0) this.i.push(a, c, b); else this.i.push(a, b, c);
  }
  quad(a, b, c, d) { this.tri(a, b, c); this.tri(a, c, d); }
  done(uv) {
    const g = new THREE.BufferGeometry(), n = this.p.length / 3, small = (a, scale) => { const o = new Int8Array(n * 4); for (let i = 0; i < n; i++) for (let k = 0; k < 3; k++) o[i * 4 + k] = Math.round(a[i * 3 + k] * scale); return o; }, col = new Uint8Array(n * 4).fill(255); for (let i = 0; i < n; i++) for (let k = 0; k < 3; k++) col[i * 4 + k] = Math.round(sat(this.c[i * 3 + k]) * 255);
    g.setAttribute('position', new THREE.Float32BufferAttribute(this.p, 3)); g.setAttribute('normal', new THREE.BufferAttribute(small(this.n, 127), 4, true)); g.setAttribute('color', new THREE.BufferAttribute(col, 4, true)); if (uv) g.setAttribute('uv', new THREE.Float32BufferAttribute(this.t, 2));
    if (this.b.size) { const b = new Float32Array(n * 3); this.b.forEach((up, i) => up.toArray(b, i * 3)); g.setAttribute('aBow', new THREE.BufferAttribute(b, 3)); }
    g.setIndex(n > 65535 ? new THREE.Uint32BufferAttribute(this.i, 1) : new THREE.Uint16BufferAttribute(this.i, 1)); g.computeBoundingSphere(); return g;
  }
}
const SIDES = [[0, 1], [0, -1], [1, 1], [1, -1], [2, 1], [2, -1]], ACROSS = [[2, 1], [0, 2], [0, 1]];               // axis and sign, in the order of tools/gifts.py; which axes of a side go along and up the picture
const v = new THREE.Vector3(), w = new THREE.Vector3(), q = new THREE.Quaternion();

/** One present: paper goes into P, ribbon and bow into B. */
function wrap(g, P, B, fine, rnd) {
  const { h, c } = g, flat = !g.tilt, round = g.band === ROUND, k = [0, 0, 0], n = [0, 0, 0]; q.set(...turned(g.yaw, g.tilt));
  const put = (a, off = 0) => v.set(...a).applyQuaternion(q).add(w.set(...c)).clone(), way = a => new THREE.Vector3(...a).applyQuaternion(q);
  const light = (side, a, b) => { const s = i => parseInt(g.shade[side * 4 + i], 36) / 35, x = a * .5 + .5, y = b * .5 + .5; return .34 + .66 * Math.pow((s(0) * (1 - x) + s(1) * x) * (1 - y) + (s(3) * (1 - x) + s(2) * x) * y, 1.25); };   // a, b: -1..1 along the next two axes
  const tint = l => [Math.pow(l, .9), Math.pow(l, 1.04), Math.pow(l, 1.16)];                                       // shade is warm, as in the room
  const size = Math.max(3, h[0] * 2.04, h[1] * 2.04, h[2] * 2.04), slack = [0, 1, 2].map(a => rnd() * (1 - h[a] * 2 / size)), cell = [g.paper % COLS / COLS, 1 - ((g.paper / COLS | 0) + 1) / ROWS];
  const uv = (ax, a) => { const [i, j] = ACROSS[ax]; return [i, j].map((m, e) => cell[e] + (PAD + (1 - 2 * PAD) * sat((a[m] + h[m]) / size + slack[m])) / (e ? ROWS : COLS)); };

  if (!round) {
    const bevel = fine ? Math.min(.1, Math.min(...h) * .12) : 0, low = flat ? 0 : bevel, id = {};
    SIDES.forEach(([ax, sg], side) => {
      if (flat && side === 3) return; const u = (ax + 1) % 3, o = (ax + 2) % 3, e = [];
      for (const [i, j] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) {
        k[ax] = sg * h[ax]; k[u] = i * (h[u] - (u === 1 && i < 0 ? low : bevel)); k[o] = j * (h[o] - (o === 1 && j < 0 ? low : bevel)); n[0] = n[1] = n[2] = 0; n[ax] = sg;
        const s = [0, 0, 0]; s[ax] = sg; s[u] = i; s[o] = j; e.push(id[ax + '' + s] = P.at(put(k), way(n), ...uv(ax, k), ...tint(light(side, i, j))));
      }
      P.quad(...e);
    });
    if (bevel) for (const i of [-1, 1]) for (const j of [-1, 1]) { // the folded edges borrow the points of the sides beside them, so they shine as if they were round
      for (let ax = 0; ax < 3; ax++) { // the edge along this axis, between the other two sides
        const u = (ax + 1) % 3, o = (ax + 2) % 3; if (flat && (u === 1 && i < 0 || o === 1 && j < 0)) continue;
        const s = e => { const r = [0, 0, 0]; r[ax] = e; r[u] = i; r[o] = j; return r; }, a = id[u + '' + s(-1)], b = id[o + '' + s(-1)], d = id[o + '' + s(1)], e = id[u + '' + s(1)]; P.quad(a, P.twin(b, a), P.twin(d, e), e);
      }
      for (const l of [-1, 1]) if (l > 0 || !flat) { const [a, b, d] = [0, 1, 2].map(ax => id[ax + '' + [i, l, j]]); P.tri(a, P.twin(b, a), P.twin(d, a)); }
    }
  } else { // a hat box with a lid
    const N = fine ? 20 : 12, r = h[0], lid = h[1] * .3, folds = Math.max(1, Math.round(Math.PI * r / size)), ring = (rad, y, ny, l) => Array.from({ length: N + 1 }, (_, i) => {
      const a = i / N * Math.PI * 2, x = Math.cos(a), z = Math.sin(a), up = 1 - Math.abs(ny), f = 1 - Math.abs(1 - i / N * 2 * folds % 2), lit = l ?? (x * x * light(x > 0 ? 0 : 1, y / h[1], z) + z * z * light(z > 0 ? 4 : 5, x, y / h[1]));
      const t = ny ? [x * r * .7, 0, z * r * .7] : [0, y, 0], m = uv(ny ? 1 : 2, t); if (!ny) m[0] = cell[0] + (PAD + (1 - 2 * PAD) * f) / COLS; return P.at(put([x * rad, y, z * rad]), way([x * up, ny, z * up]), ...m, ...tint(lit));
    });
    const wall = (a, b) => { for (let i = 0; i < N; i++) P.quad(a[i + 1], a[i], b[i], b[i + 1]); }, top = (light(2, -1, -1) + light(2, 1, 1)) / 2;
    wall(ring(r * .965, -h[1], 0), ring(r * .965, lid, 0, .5 * top)); wall(ring(r, lid, 0), ring(r, h[1] - .05, 0)); const edge = ring(r - .05, h[1], 1, top), mid = P.at(put([0, h[1], 0]), way([0, 1, 0]), ...uv(1, [0, 0, 0]), ...tint(top)); for (let i = 0; i < N; i++) P.tri(mid, edge[i + 1], edge[i]);
  }

  // ribbon: bands round it, a little above the paper
  const col = RIBBONS[g.ribbon], wide = Math.min(1, Math.max(.2, Math.min(h[0], h[2]) * .3)), shine = l => [col.r * l, col.g * l, col.b * l];
  const band = (ax, at) => { // round the present, across this axis, `at` along it
    const o = ax === 0 ? 2 : 0; for (const [face, sg] of [[1, 1], [o, 1], [o, -1], [1, -1]]) {
      if (face === 1 && sg < 0 && flat) continue; const e = [], other = face === 1 ? o : 1, side = face * 2 + (sg < 0), reach = h[other] + LIFT, next = (face + 1) % 3; n[0] = n[1] = n[2] = 0; n[face] = sg;
      for (const [i, j] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) { k[face] = sg * (h[face] + LIFT); k[ax] = at + i * wide / 2; k[other] = j * reach; const a = k[ax] / h[ax], l = next === ax ? light(side, a, j) : light(side, j, a); e.push(B.at(put(k), way(n), 0, 0, ...shine(l))); }
      B.quad(...e);
    }
  };
  if (g.band === CROSS) { band(0, 0); band(2, 0); } else if (g.band === TWO) { const ax = h[0] > h[2] ? 0 : 2; band(ax, h[ax] * .55); band(ax, -h[ax] * .55); }
  else if (round) for (const a of [0, Math.PI / 2]) { // two strips over the lid and down the sides
    const x = Math.cos(a), z = Math.sin(a), r = h[0] + LIFT, line = [[-r, -h[1], -1], [-r, h[1] + LIFT, -1], [r, h[1] + LIFT, 1], [r, -h[1], 1]];
    for (let i = 0; i < 3; i++) { const e = [], up = i === 1 ? [0, 1, 0] : [x * (i - 1), 0, z * (i - 1)], l = i === 1 ? light(2, 0, 0) : .5 * light(0, 0, 0) + .5 * light(4, 0, 0); for (const [m, sg] of [[i, -1], [i, 1], [i + 1, 1], [i + 1, -1]]) { const [d, y] = line[m]; e.push(B.at(put([x * d - z * sg * wide / 2, y, z * d + x * sg * wide / 2]), way(up), 0, 0, ...shine(l))); } B.quad(...e); }
  }

  // the bow: loops, a knot and two tails; on the top, or over the edge of a side, as on the old three
  if (!g.bow) return; const top = g.bow === 1, a = [0, 0, 0]; let up, deep, l;
  if (top) { a[1] = h[1] + LIFT; const t = rnd() * 6.3; up = [0, 1, 0]; deep = [Math.sin(t), 0, Math.cos(t)]; l = light(2, 0, 0); }
  else { up = [[0, 0, 1], [1, 0, 0], [0, 0, -1], [-1, 0, 0]][g.bow - 2]; const ax = up[0] ? 0 : 2; a[ax] = up[ax] * (h[ax] + .05); a[1] = h[1] - wide * 1.1; deep = [0, 1, 0]; l = Math.max(.6, light(ax * 2 + (up[ax] < 0), ax ? 0 : .7, ax ? .7 : 0)); }
  const U = new THREE.Vector3(...up), D = new THREE.Vector3(...deep), X = new THREE.Vector3().crossVectors(U, D), A = new THREE.Vector3(...a), steps = fine ? 6 : 3, spot = (x, y, z) => put([A.x + X.x * x + U.x * y + D.x * z, A.y + X.y * x + U.y * y + D.y * z, A.z + X.z * x + U.z * y + D.z * z]), to = (x, y, z) => way([X.x * x + U.x * y + D.x * z, X.y * x + U.y * y + D.y * z, X.z * x + U.z * y + D.z * z]).normalize();
  const rise = y => way([U.x * y, U.y * y, U.z * y]);
  for (let i = 0; i < 6; i++) {
    const t = i * Math.PI / 3 + .3, r = wide * (i % 2 ? .8 : 1.05), dx = Math.cos(t), dz = Math.sin(t); let was = null;
    for (let j = 0; j <= steps; j++) {
      const s = j / steps * Math.PI * 2, out = r - Math.cos(s) * r, high = Math.sin(s) * r * .62 + r * .55 + .04, side = wide * (.55 + .45 * Math.sin(s / 2)) / 2, no = Math.sin(s), nu = Math.cos(s) * .62, ln = l * (.55 + .45 * sat(out / r));   // along the loop: (sin, cos); its normal: across that
      const e = [-1, 1].map(m => B.soft(B.at(spot(dx * out - dz * side * m, high, dz * out + dx * side * m), to(-dx * nu, no, -dz * nu), 0, 0, ...shine(ln)), rise(high))); if (was) B.quad(was[0], was[1], e[1], e[0]); was = e;
    }
  }
  if (!fine) return; const knot = [[1, 0], [0, 1], [-1, 0], [0, -1]].map(([x, z]) => B.soft(B.at(spot(x * wide * .42, wide * .5, z * wide * .42), to(x, .3, z), 0, 0, ...shine(l * .9)), rise(wide * .5))), tip = B.soft(B.at(spot(0, wide * .86, 0), to(0, 1, 0), 0, 0, ...shine(l * 1.1)), rise(wide * .86)); for (let i = 0; i < 4; i++) B.tri(tip, knot[(i + 1) % 4], knot[i]);
  for (const m of [-1, 1]) { let was = null; for (let j = 0; j <= 3; j++) { const t = j / 3, e = [-.4, .4].map(o => B.at(spot(m * t * wide * 1.3 + o * wide, .06 + .1 * Math.abs(Math.sin(t * 7)), -t * wide * 2.6), to(0, 1, .3), 0, 0, ...shine(l * (.7 + .3 * t)))); if (was) B.quad(was[0], was[1], e[1], e[0]); was = e; } }
}

// Bows are ribbon, not board: where he stands, hangs or climbs, their loops lie down flat under him and rise again behind him (hard shapes would throw him off the paper and lie in the way on top of every present). aBow: from the paper to the point.
const him = { value: new THREE.Vector4(0, -999, 0, 0) };
function yielding(m) {
  if (m.userData.bows) return m; const before = m.onBeforeCompile, key = m.customProgramCacheKey(); m.userData.bows = true; m.customProgramCacheKey = () => key + '-bow';
  m.onBeforeCompile = (s, r) => { before.call(m, s, r); s.uniforms.uBowHim = him; s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nattribute vec3 aBow; uniform vec4 uBowHim;')
    .replace('#include <begin_vertex>', `#include <begin_vertex>
      if (dot(aBow, aBow) > 0.) { vec3 bow = (modelMatrix * vec4(transformed, 1.)).xyz - uBowHim.xyz; bow.y -= clamp(bow.y, .3, 1.9); transformed -= aBow * (.95 - .95 * smoothstep(.95, 1.9, length(bow))) / length(modelMatrix[0].xyz); }`); };
  return m;
}
/** The three old presents of the room have their bows in room.glb: on the sides toward +z of these boxes. */
function oldBows(mesh, boxes) {
  const p = mesh.geometry.attributes.position, b = new Float32Array(p.count * 3); mesh.updateWorldMatrix(true, false);
  for (let i = 0; i < p.count; i++) { v.fromBufferAttribute(p, i).applyMatrix4(mesh.matrixWorld); for (const { c, h } of boxes) { const out = v.z - c[2] - h[2]; if (out > .03 && out < 1.35 && Math.abs(v.x - c[0]) < h[0] && Math.abs(v.y - c[1]) < h[1] + .8) b[i * 3 + 2] = out; } }
  mesh.geometry.setAttribute('aBow', new THREE.BufferAttribute(b, 3)); yielding(mesh.material);
}

/** Flat soft shadows: one picture under each of the two heaps, and a soft square under every present that stands on another one. */
function shadows(data) {
  const g = new THREE.BufferGeometry(), p = [], t = [], i = [], add = (x, y, z, hx, hz, yaw, [u, o, su, so]) => { const s = Math.sin(yaw), c = Math.cos(yaw), n = p.length / 3; for (const [a, b] of [[-1, -1], [-1, 1], [1, 1], [1, -1]]) { p.push(x + a * hx * c + b * hz * s, y, z - a * hx * s + b * hz * c); t.push(u + su * (a * .5 + .5), 1 - o - so * (b * .5 + .5)); } i.push(n, n + 1, n + 2, n, n + 2, n + 3); };
  for (const [x, z, side, ...at] of data.floors) add(x, .07, z, side / 2, side / 2, 0, at);
  for (const [x, y, z, hx, hz, yaw] of data.under) add(x, y + .045, z, hx, hz, yaw * Math.PI / 180, data.soft);
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(t, 2)); g.setIndex(i); g.computeBoundingSphere(); return g;
}

/** -> { group, boxes (for colliders.boxes), data, setQuality(q) }. Takes world.js' own makeMaterials and patchMaterial, so that the presents stand in the room's light. */
export async function createGifts({ makeMaterials, patchMaterial, quality = 'mid' }) {
  const [data, room, soft] = await Promise.all([fetch(url('data/gifts.json')).then(r => { if (!r.ok) throw new Error('gifts.json: ' + r.status); return r.json(); }), makeMaterials('data/materials.json'), new THREE.TextureLoader().loadAsync(url('tex/gifts_shade.webp').href).catch(() => null)]);
  const list = data.gifts.map(read), group = new THREE.Group(); group.name = 'Gifts';
  const paper = patchMaterial(new THREE.MeshStandardMaterial({ name: 'GiftPaper', map: paint(['RM_PaperRed', 'RM_PaperBlue', 'RM_PaperGold'].map(n => room.get(n).map?.image), quality === 'low' ? 256 : 512), vertexColors: true, roughness: .45, metalness: 0, dithering: true }), { fill: true });
  paper.map.anisotropy = quality === 'low' ? 1 : 4; Object.assign(paper.userData, { def: { kind: 'std' }, mirror: true }); paper.envMapIntensity = .5;
  const mesh = (name, material) => { const m = new THREE.Mesh(undefined, material); m.name = name; m.matrixAutoUpdate = false; m.castShadow = m.receiveShadow = true; group.add(m); return m; }, papers = mesh('GiftPapers', paper), ribbons = mesh('GiftRibbons', yielding(room.get('VC_Ribbon'))); ribbons.userData.noRay = true;   // a letter lies on the paper, not on a loop of a bow
  if (soft) { const m = mesh('GiftShade', new THREE.MeshBasicMaterial({ name: 'GiftShade', color: 0, alphaMap: soft, transparent: true, opacity: .82, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -2, toneMapped: false })); m.castShadow = m.receiveShadow = false; m.userData.noRay = true; m.geometry = shadows(data); m.renderOrder = -1; }
  const shapes = {};
  function setQuality(q) {
    const fine = q !== 'low', s = shapes[fine] ??= (() => { const P = new Build(), B = new Build(), rnd = random(12); for (const g of list) wrap(g, P, B, fine, rnd); return [P.done(true), B.done(false)]; })(); papers.geometry = s[0]; ribbons.geometry = s[1];
  }
  setQuality(quality); return { group, boxes: giftBoxes(data), bows: giftBows(data), data, setQuality, oldBows, /** where he is, every frame */ meet(feet) { him.value.set(feet.x, feet.y, feet.z, 1); } };
}
