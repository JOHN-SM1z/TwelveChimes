// The player's own little Qorbobo: a cotton New Year toy, 1.8 u tall. Everything is made here from numbers: shapes, cloth, face, moves.
// Two skinned meshes share one skeleton (soft things, shiny things) + a blob shadow = 3 draw calls.
import * as THREE from 'three';
import { patchMaterial } from './world.js'; // the room's own light and haze on his clothes

// ---------------------------------------------------------------- what can be chosen (what it is called: parts in lang/*.js)
export const AVATAR_PARTS = [
  { key: 'kind', options: [{ id: 'bobo' }, { id: 'qiz' }] },
  { key: 'coat', options: [
    { id: 'red', color: '#c21a22' }, { id: 'blue', color: '#2a5fb8' }, { id: 'emerald', color: '#12805a' },
    { id: 'violet', color: '#6d3aa0' }, { id: 'gold', color: '#f0e4c8' }, { id: 'ikat', color: '#d99a1f' }] },
  { key: 'hat', options: [
    { id: 'classic' }, { id: 'fur' }, { id: 'doppi' }, { id: 'knit' }, { id: 'crown' }] },
  { key: 'beard', only: { kind: 'bobo' }, options: [
    { id: 'long' }, { id: 'curly' }, { id: 'braid' }, { id: 'stache' }] },
  { key: 'hair', options: [
    { id: 'white', color: '#f6f3ee' }, { id: 'silver', color: '#a9adb3' }, { id: 'copper', color: '#b8642c' },
    { id: 'brown', color: '#5d3b25' }, { id: 'black', color: '#2a2426' }] },
  { key: 'skin', options: [
    { id: 's1', color: '#f7d3ba' }, { id: 's2', color: '#efbd98' }, { id: 's3', color: '#d99f74' },
    { id: 's4', color: '#b0764e' }, { id: 's5', color: '#7d4f35' }] },
  { key: 'eyes', options: [
    { id: 'blue', color: '#4a8fd0' }, { id: 'brown', color: '#7a4a22' }, { id: 'green', color: '#4f9a58' },
    { id: 'grey', color: '#8595a3' }, { id: 'honey', color: '#c98a2b' }] },
  { key: 'extra', options: [
    { id: 'none' }, { id: 'glasses' }, { id: 'scarf' }, { id: 'sack' }, { id: 'star' }] },
];
const DEFAULT = { kind: 'bobo', coat: 'red', hat: 'classic', beard: 'long', hair: 'white', skin: 's2', eyes: 'blue', extra: 'none' };
export function defaultAvatar() { return { ...DEFAULT }; }
export function cleanAvatar(any) {
  const c = { ...DEFAULT };
  try {
    if (typeof any === 'string') any = JSON.parse(any);
    if (any && typeof any === 'object') for (const p of AVATAR_PARTS) { const v = any[p.key]; if (typeof v === 'string' && p.options.some(o => o.id === v)) c[p.key] = v; }
  } catch { /* a broken one becomes the default */ }
  return c;
}
export function randomAvatar() {
  const c = {}; for (const p of AVATAR_PARTS) c[p.key] = p.options[Math.random() * p.options.length | 0].id;
  if (c.kind === 'bobo' && Math.random() < .5) c.hair = 'white';
  return c;
}
const colorOf = (key, id) => AVATAR_PARTS.find(p => p.key === key).options.find(o => o.id === id).color;

// ---------------------------------------------------------------- small maths
const { sin, cos, PI, max, min, abs, sqrt, exp, pow } = Math, TAU = PI * 2;
const sat = x => x < 0 ? 0 : x > 1 ? 1 : x, mix = (a, b, t) => a + (b - a) * t;
const smooth = (a, b, x) => { x = sat((x - a) / (b - a)); return x * x * (3 - 2 * x); };
const bell = (x, s) => exp(-(x * x) / (s * s));
const turned = new WeakMap(); // tables written from top to bottom
/** value of a table [[x, a, b, ..], ..] at x, column k, softly between the rows */
function row(t, x, k) {
  if (t[0][0] > t[t.length - 1][0]) { x = -x; let c = turned.get(t); if (!c) turned.set(t, c = t.map(q => [-q[0], ...q.slice(1)])); t = c; }
  let i = 1; while (i < t.length - 1 && x > t[i][0]) i++;
  const p0 = t[max(0, i - 2)], p1 = t[i - 1], p2 = t[i], p3 = t[min(t.length - 1, i + 1)], u = sat((x - p1[0]) / (p2[0] - p1[0])), h = p2[0] - p1[0];
  const m1 = i > 1 ? (p2[k] - p0[k]) / (p2[0] - p0[0]) * h : (p2[k] - p1[k]), m2 = i < t.length - 1 ? (p3[k] - p1[k]) / (p3[0] - p1[0]) * h : (p2[k] - p1[k]), u2 = u * u, u3 = u2 * u;
  return (2 * u3 - 3 * u2 + 1) * p1[k] + (u3 - 2 * u2 + u) * m1 + (3 * u2 - 2 * u3) * p2[k] + (u3 - u2) * m2;
}
const dice = seed => () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const unit = (v) => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; };
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

// ---------------------------------------------------------------- the skeleton at rest (web coordinates; he looks along +z, his left is +x)
const ARM_DIR = [.616, -.788, 0], SHOULDER = [.232, 1.25, -.005], UPPER = .235, FORE = .215, HIP = [.112, .72, 0], THIGH = .32, SHIN = .30, ANKLE = .12;
const along = (p, d, l) => [p[0] + d[0] * l, p[1] + d[1] * l, p[2] + d[2] * l];
const ELBOW = along(SHOULDER, ARM_DIR, UPPER), WRIST = along(ELBOW, ARM_DIR, FORE);
const SKIRT_AT = [.62, 1.62, 2.62, -2.62, -1.62, -.62]; // directions of the six coat-tail bones, measured from the front towards his left
const FACE = [0, 1.487, .012], EYE = [.0605, 1.512, .112], EYE_R = .0405;
const BONES = [ // name, parent, place
  ['hips', -1, [0, .86, 0]], ['spine', 'hips', [0, .98, 0]], ['chest', 'spine', [0, 1.14, 0]], ['head', 'chest', [0, 1.36, -.005]],
  ['beardA', 'head', [0, 1.37, .15]], ['beardB', 'beardA', [0, 1.2, .24]], ['hat', 'head', [0, 1.66, 0]],
  ['eyeL', 'head', EYE], ['eyeR', 'head', [-EYE[0], EYE[1], EYE[2]]], ['lidL', 'head', EYE], ['lidR', 'head', [-EYE[0], EYE[1], EYE[2]]],
  ['browL', 'head', [.06, 1.55, .15]], ['browR', 'head', [-.06, 1.55, .15]],
  ['armL', 'chest', SHOULDER], ['foreL', 'armL', ELBOW], ['handL', 'foreL', WRIST],
  ['armR', 'chest', [-SHOULDER[0], SHOULDER[1], SHOULDER[2]]], ['foreR', 'armR', [-ELBOW[0], ELBOW[1], ELBOW[2]]], ['handR', 'foreR', [-WRIST[0], WRIST[1], WRIST[2]]],
  ['thighL', 'hips', HIP], ['shinL', 'thighL', [HIP[0], HIP[1] - THIGH, 0]], ['footL', 'shinL', [HIP[0], ANKLE, 0]],
  ['thighR', 'hips', [-HIP[0], HIP[1], 0]], ['shinR', 'thighR', [-HIP[0], HIP[1] - THIGH, 0]], ['footR', 'shinR', [-HIP[0], ANKLE, 0]],
  ...SKIRT_AT.map((a, i) => ['skirt' + i, 'hips', [sin(a) * .22, .9, cos(a) * .19]]),
  ['braidL', 'chest', [.17, 1.3, .1]], ['braidL2', 'braidL', [.19, 1.1, .235]], ['braidR', 'chest', [-.17, 1.3, .1]], ['braidR2', 'braidR', [-.19, 1.1, .235]],
  ['sack', 'chest', [0, 1.3, -.2]], ['prop', 'handR', along([-WRIST[0], WRIST[1], WRIST[2]], [-ARM_DIR[0], ARM_DIR[1], 0], .1)],
];
const B = {}; BONES.forEach((b, i) => B[b[0]] = i);

// ---------------------------------------------------------------- the picture all shapes share (1024 x 1024, y down)
const A = 1024;
const R = { skirt: [0, 0, 1024, 300], torso: [0, 304, 640, 208], sleeve: [644, 304, 380, 208], hat: [0, 516, 512, 220], face: [516, 516, 252, 252], fur: [772, 516, 252, 140],
  hair: [772, 660, 252, 160], knit: [0, 740, 250, 200], leather: [254, 740, 120, 120], plain: [380, 740, 60, 60], plait: [382, 806, 128, 54], sack: [254, 864, 250, 156], eye: [516, 772, 160, 160],
  letter: [680, 824, 160, 110], gold: [844, 824, 100, 100], wool: [948, 824, 72, 100], scarf: [0, 944, 250, 76], cap: [680, 938, 340, 82] };
const COATS = { // cloth, shadow, thread, second thread, mittens, fur
  red: ['#a01b1b', '#540a0c', '#d98a2c', '#f3b558', '#9c1a1b', '#f3ece2'], blue: ['#1f56ad', '#0f2f68', '#e8c877', '#fff0c4', '#1c4b98', '#f7f4ee'],
  emerald: ['#0d7450', '#06402c', '#eab64e', '#ffe09a', '#a3161d', '#f7f2ea'], violet: ['#61309a', '#351559', '#efb95a', '#ffe0a0', '#5a2a8f', '#f6f1ee'],
  gold: ['#f1e6cd', '#c9b48a', '#c58a22', '#e3b650', '#b8862c', '#fffaf0'], ikat: ['#f2e3bd', '#7c1c2c', '#d9992b', '#ffe3a0', '#9c1c30', '#f7f2ea'] };

function teardrop(c) { c.beginPath(); c.moveTo(.42, -1.05); c.bezierCurveTo(-.1, -.95, -.78, -.35, -.64, .35); c.bezierCurveTo(-.5, 1, .52, 1.05, .63, .38); c.bezierCurveTo(.7, -.12, .02, -.3, .42, -1.05); }
/** the almond / pepper of Uzbek embroidery (bodom, qalampir) */
function bodom(c, x, y, r, turn, flip, thread, light) {
  c.save(); c.translate(x, y); c.rotate(turn); c.scale(r * flip, r); c.lineJoin = c.lineCap = 'round';
  c.globalAlpha = .3; c.fillStyle = thread; teardrop(c); c.fill(); c.globalAlpha = 1;
  c.strokeStyle = thread; c.lineWidth = .15; teardrop(c); c.stroke();
  c.save(); c.translate(0, .16); c.scale(.6, .6); c.lineWidth = .15; c.strokeStyle = light; teardrop(c); c.stroke(); c.restore();
  c.fillStyle = light; for (let i = 0; i < 6; i++) { const a = i / 6 * TAU; c.beginPath(); c.arc(cos(a) * .17, .34 + sin(a) * .17, .075, 0, TAU); c.fill(); }
  c.fillStyle = thread; for (let i = 0; i < 9; i++) { const a = PI * .62 + i / 8 * PI * 1.02; c.beginPath(); c.arc(cos(a) * .86 + .02, .12 + sin(a) * .98 * -1 + .1, .06, 0, TAU); c.fill(); }
  c.restore();
}
/** a flower rosette */
function rosette(c, x, y, r, n, thread, light) {
  const g = c.globalAlpha; c.save(); c.translate(x, y); c.strokeStyle = thread; c.fillStyle = thread; c.lineWidth = r * .1;
  for (let i = 0; i < n; i++) { c.save(); c.rotate(i / n * TAU); c.beginPath(); c.ellipse(0, -r * .62, r * .2, r * .36, 0, 0, TAU); c.globalAlpha = .4 * g; c.fill(); c.globalAlpha = g; c.stroke(); c.restore(); }
  c.fillStyle = light; c.beginPath(); c.arc(0, 0, r * .2, 0, TAU); c.fill(); c.beginPath(); c.arc(0, 0, r * .3, 0, TAU); c.stroke(); c.restore();
}
/** islimi: a winding stem with leaves and curls, from a to b */
function islimi(c, x0, y0, x1, y1, amp, waves, thread, light, w = 1.6) {
  const L = Math.hypot(x1 - x0, y1 - y0), n = waves * 14; c.save(); c.translate(x0, y0); c.rotate(Math.atan2(y1 - y0, x1 - x0)); c.lineCap = 'round';
  c.strokeStyle = thread; c.lineWidth = w; c.beginPath(); for (let i = 0; i <= n; i++) { const x = i / n * L, y = sin(i / n * waves * TAU) * amp; i ? c.lineTo(x, y) : c.moveTo(x, y); } c.stroke();
  for (let k = 0; k < waves * 2; k++) {
    const x = (k + .5) / (waves * 2) * L, s = k % 2 ? 1 : -1, h = amp * 1.05;
    c.beginPath(); for (let i = 0; i <= 12; i++) { const a = i / 12 * 4.4, r = h * .62 * (1 - i / 15); c.lineTo(x + sin(a) * r * .8, s * (h * .15 - cos(a) * r + r * .2) * -1); } c.stroke();
    c.fillStyle = light; c.beginPath(); c.arc(x, s * h * .28, w * 1.05, 0, TAU); c.fill();
    c.fillStyle = thread; for (const q of [-.24, .24]) { c.save(); c.translate(x + L / waves / 2 * (q * 2.1), -s * h * .72); c.rotate(q * 3 * s); c.beginPath(); c.ellipse(0, 0, w * 2.3, w * 1.05, 0, 0, TAU); c.fill(); c.restore(); }
  }
  c.restore();
}
function beads(c, x0, y0, x1, y1, step, r, color) { const L = Math.hypot(x1 - x0, y1 - y0), n = max(1, L / step | 0); c.fillStyle = color; for (let i = 0; i <= n; i++) { c.beginPath(); c.arc(mix(x0, x1, i / n), mix(y0, y1, i / n), r, 0, TAU); c.fill(); } }
/** abr (ikat): each thread is dyed a little out of line, so every edge is feathered */
function ikat(c, x, y, w, h, scale, seed) {
  const rnd = dice(seed), cols = ['#f4e4bd', '#b3182c', '#1b2f6e', '#e0a01e', '#14795a', '#2a1720'], P = 104 * scale, Q = 116 * scale; let drift = 0;
  for (let i = 0; i < w; i += 1.5) {
    const s = i / P, col = Math.floor(s), a = abs((s - col) * 2 - 1); drift = drift * .6 + (rnd() - .5) * 9 * scale; const odd = col % 2 ? Q / 2 : 0;
    c.fillStyle = cols[0]; c.fillRect(x + i, y, 1.8, h);
    for (let j = -1; j < h / Q + 1; j++) {
      const m = y + j * Q + odd + drift, d = (k, color, lo = 0) => { if (a > k || a < lo) return; const half = (k - a) * Q * .56 + (rnd() - .5) * 5 * scale; c.fillStyle = color; const t = max(y, m - half), b = min(y + h, m + half); if (b > t) c.fillRect(x + i, t, 1.8, b - t); };
      d(.92, cols[1]); d(.74, cols[3]); d(.6, cols[2]); d(.4, cols[0]); d(.24, cols[4]); d(.1, cols[1]);
    }
    if (a > .955) { c.fillStyle = cols[5]; c.fillRect(x + i, y, 1.8, h); }
  }
}
const canvasOf = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; };
let weaveTile;
function weave(c, r, alpha) { // fine twill, only felt, hardly seen
  if (!weaveTile) { weaveTile = canvasOf(6, 6); const w = weaveTile.getContext('2d'); w.fillStyle = '#808080'; w.fillRect(0, 0, 6, 6); for (let y = 0; y < 6; y++) for (let x = 0; x < 6; x++) { const k = (x + y) % 3; w.fillStyle = k === 0 ? '#3c3c3c' : k === 1 ? '#c8c8c8' : '#8c8c8c'; w.fillRect(x, y, 1, 1); } }
  c.globalAlpha = alpha; c.fillStyle = c.createPattern(weaveTile, 'repeat'); c.fillRect(...r); c.globalAlpha = 1;
}
const box = (c, r, color) => { c.fillStyle = color; c.fillRect(...r); };
function inside(c, r, fn) { c.save(); c.beginPath(); c.rect(...r); c.clip(); c.translate(r[0], r[1]); fn(r[2], r[3]); c.restore(); }

/** All embroidery. Called twice: with threads for the picture, with greys for the relief. */
function ornament(c, cfg, T, L) {
  const line = (x0, y0, x1, y1, w, col) => { c.strokeStyle = col; c.lineWidth = w; c.beginPath(); c.moveTo(x0, y0); c.lineTo(x1, y1); c.stroke(); };
  inside(c, R.skirt, (w, h) => { // a border down both front edges and round the hem
    const hem = h * .845;
    for (const s of [0, 1]) {
      c.save(); if (s) { c.translate(w, 0); c.scale(-1, 1); }
      line(74, 0, 74, hem - 24, 2.4, T); beads(c, 80, 4, 80, hem - 30, 7, 1.5, L);
      for (let i = 0; i < 4; i++) bodom(c, 50 + (i % 2) * 5, 26 + i * 53, 21, i % 2 ? .25 : -.2, i % 2 ? -1 : 1, T, L);
      for (let i = 0; i < 4; i++) rosette(c, 66 - (i % 2) * 34, 53 + i * 53, 7, 5, T, L);
      bodom(c, 66, hem - 22, 25, 1.15, 1, T, L);
      c.restore();
    }
    line(74, hem - 24, w - 74, hem - 24, 2.4, T); line(0, hem + 9, w, hem + 9, 2.6, T); beads(c, 84, hem - 30, w - 84, hem - 30, 7.4, 1.4, L);
    islimi(c, 96, hem - 8, w - 96, hem - 8, 9.5, 15, T, L, 1.9);
    for (let i = 0; i < 9; i++) rosette(c, 160 + i * 88, hem - 58, 8.5, 6, T, L);
  });
  if (cfg.coat !== 'ikat') inside(c, R.torso, (w, h) => { for (const s of [1, -1]) islimi(c, w / 2 + s * 15, 6, w / 2 + s * 15, 118, 6, 5, T, L, 1.5); beads(c, w / 2, 10, w / 2, 150, 17, 3.6, L); });
  inside(c, R.torso, (w, h) => { // along the shawl collar, and a medallion between the shoulders
    for (const s of [1, -1]) for (const [dx, y, r, a] of [[58, 178, 17, .1], [70, 142, 19, -.25], [88, 104, 20, .1], [112, 68, 19, -.35], [60, 200, 8, 0]]) bodom(c, w / 2 + s * dx, y, r, a * s, s, T, L);
    for (const s of [1, -1]) { for (const [dx, y] of [[92, 170], [106, 136], [130, 100]]) rosette(c, w / 2 + s * dx, y, 6.5, 5, T, L); }
    for (const x of [0, w]) { // the seam runs down the back: both halves
      rosette(c, x, 112, 25, 10, T, L); for (const s of [1, -1]) { bodom(c, x + s * 40, 112, 15, s * 1.5, s, T, L); } bodom(c, x - 7, 160, 12, PI, 1, T, L); bodom(c, x + 7, 160, 12, PI, -1, T, L);
      c.strokeStyle = T; c.lineWidth = 1.6; c.beginPath(); c.arc(x, 112, 31, 0, TAU); c.stroke();
    }
  });
  inside(c, R.sleeve, (w, h) => {
    const m = w / 2; bodom(c, m - 18, 62, 24, -.35, 1, T, L); bodom(c, m + 24, 74, 19, .45, -1, T, L); rosette(c, m, 104, 10, 7, T, L);
    line(0, h * .6, w, h * .6, 1.8, T); beads(c, 0, h * .6 - 5, w, h * .6 - 5, 7, 1.2, L);
    for (let i = 0; i < 6; i++) bodom(c, (i + .5) * w / 6, h * .755, 19, i % 2 ? PI + .25 : .2, i % 2 ? -1 : 1, T, L);
    line(0, h * .9, w, h * .9, 2.2, T);
  });
}
function hatPicture(c, cfg, T, L, base, relief) {
  const g = (a, b) => relief ? a : b;
  inside(c, R.hat, (w, h) => {
    if (cfg.hat === 'classic' || cfg.hat === 'crown') {
      for (let i = -1; i < 8; i++) { const x = (i + .5) * w / 8; bodom(c, x, h * .60, 25, i % 2 ? .22 : -.22, i % 2 ? -1 : 1, T, L); rosette(c, x + w / 16, h * .7, 8, 6, T, L); bodom(c, x + w / 16, h * .3, 18, PI + (i % 2 ? .1 : -.1), i % 2 ? 1 : -1, T, L); }
      for (const [y, lw] of [[h * .1, 3], [h * .17, 2], [h * .87, 3]]) { c.strokeStyle = T; c.lineWidth = lw; c.beginPath(); c.moveTo(0, y); c.lineTo(w, y); c.stroke(); } beads(c, 0, h * .135, w, h * .135, 16, 2.4, L);
    } else if (cfg.hat === 'doppi') { // four almonds on top, a row of little arches round the edge: Chust do'ppi
      const white = g('#d0d0d0', '#f5f0e6');
      for (let i = 0; i < 5; i++) { const x = i * w / 4; c.save(); c.translate(x, h * .3); c.scale(1.5, 1); bodom(c, 0, 0, 27, .3, 1, white, white); c.restore(); for (const s of [-1, 1]) rosette(c, x + s * 45, h * .42, 8, 6, white, white); }
      c.strokeStyle = white; c.lineWidth = 3; for (const y of [.545, .97]) { c.beginPath(); c.moveTo(0, h * y); c.lineTo(w, h * y); c.stroke(); }
      for (let i = 0; i < 16; i++) { const x = (i + .5) * w / 16; c.lineWidth = 2.6; c.beginPath(); c.arc(x, h * .9, 12, PI, 0); c.stroke(); c.beginPath(); c.arc(x, h * .9, 6, PI, 0); c.stroke(); c.fillStyle = white; c.beginPath(); c.arc(x, h * .71, 3.4, 0, TAU); c.fill(); for (const s of [-1, 1]) { c.beginPath(); c.ellipse(x + s * 6, h * .77, 2, 5, s * .5, 0, TAU); c.fill(); } }
    } else if (cfg.hat === 'knit') stitches(c, 0, 0, w, h, 11, 9, relief, (i, j) => { const k = j % 8; return k === 2 || k === 3 && i % 2 ? L : k === 5 && i % 4 < 2 ? T : base; });
  });
}
function stitches(c, x, y, w, h, sx, sy, relief, colorAt) {
  c.lineCap = 'round';
  for (let j = 0; j * sy < h + sy; j++) for (let i = 0; i * sx < w; i++) {
    const X = x + (i + .5) * sx, Y = y + j * sy, col = relief ? '#e4e4e4' : colorAt(i, j); c.strokeStyle = col; c.lineWidth = sx * .4;
    c.beginPath(); c.moveTo(X - sx * .3, Y - sy * .4); c.lineTo(X - sx * .06, Y + sy * .4); c.moveTo(X + sx * .3, Y - sy * .4); c.lineTo(X + sx * .06, Y + sy * .4); c.stroke();
  }
}
/** folds of the coat's skirt: one function for the shape, the shadows and the relief */
const folds = (a, v) => .62 * cos(9 * a + .8 * sin(2 * a) + .5) + .3 * cos(15 * a + 1.7 + v) + .12 * cos(23 * a);

function paint(cfg) {
  const cv = canvasOf(A, A), c = cv.getContext('2d'), [cloth, shadow, T, L, mitt] = COATS[cfg.coat], rnd = dice(7), white = cfg.coat === 'gold';
  c.fillStyle = '#fff'; c.fillRect(0, 0, A, A);
  const coat = (r, seed) => { if (cfg.coat === 'ikat') ikat(c, r[0], r[1], r[2], r[3], r === R.sleeve ? .8 : 1, seed); else { box(c, r, cloth);
    c.save(); c.beginPath(); c.rect(...r); c.clip(); c.globalAlpha = white ? .16 : .11; for (let y = 0, k = 0; y < r[3] + 40; y += 37, k++) for (let x = (k % 2) * 27; x < r[2] + 40; x += 54) rosette(c, r[0] + x, r[1] + y, 13, 8, shadow, shadow); c.restore(); } };
  coat(R.skirt, 3); coat(R.torso, 5); coat(R.sleeve, 9);
  inside(c, R.skirt, (w, h) => { // painted shadows in the folds, darker at the belt
    for (let x = 0; x < w; x += 2) { const f = folds(x / w * TAU, 0); c.globalAlpha = sat(-f) * .62; c.fillStyle = shadow; c.fillRect(x, 0, 2, h); c.globalAlpha = sat(f - .3) * .13; c.fillStyle = L; c.fillRect(x, 0, 2, h); }
    c.globalAlpha = 1; const g = c.createLinearGradient(0, 0, 0, h); g.addColorStop(0, shadow); g.addColorStop(.16, shadow + '00'); c.fillStyle = g; c.fillRect(0, 0, w, h);
  });
  inside(c, R.torso, (w, h) => { const m = w / 2; c.fillStyle = white ? '#e2d2ac' : cfg.coat === 'ikat' ? '#7c1c2c' : shadow; c.beginPath(); c.moveTo(m, 200); c.lineTo(m - 30, 110); c.lineTo(m - 73, 61); c.lineTo(m - 148, 33); c.lineTo(m - 148, 0); c.lineTo(m + 148, 0); c.lineTo(m + 148, 33); c.lineTo(m + 73, 61); c.lineTo(m + 30, 110); c.fill(); });
  if (cfg.coat !== 'ikat') ornament(c, cfg, T, L);
  else { c.fillStyle = T; for (const [r, y] of [[R.skirt, .87], [R.skirt, .82], [R.sleeve, .88], [R.sleeve, .8]]) c.fillRect(r[0], r[1] + r[3] * y, r[2], 4); }
  // hat
  const hatBase = cfg.hat === 'doppi' ? '#17161c' : cfg.hat === 'knit' ? cfg.coat === 'ikat' ? '#9c1c30' : cloth : cfg.coat === 'ikat' ? '#9c1c30' : cloth;
  box(c, R.hat, hatBase); hatPicture(c, cfg, cfg.coat === 'gold' && cfg.hat === 'knit' ? '#b8862c' : T, cfg.hat === 'knit' ? (white ? '#b03030' : '#fff4e0') : L, hatBase, false);
  if (cfg.hat === 'doppi') weave(c, R.hat, .1);
  // face: white, the skin's colour comes from the shape; here only blush, lips, lines
  inside(c, R.face, (w, h) => {
    const px = w / .4, py = h / .46, X = x => w / 2 + x * px, Y = y => h / 2 - y * py;
    const dab = (x, y, rx, ry, col, a) => { c.save(); c.translate(X(x), Y(y)); c.scale(rx * px, ry * py); const g = c.createRadialGradient(0, 0, 0, 0, 0, 1); g.addColorStop(0, col); g.addColorStop(.45, col + 'aa'); g.addColorStop(1, col + '00'); c.globalAlpha = a; c.fillStyle = g; c.fillRect(-1, -1, 2, 2); c.restore(); };
    const girl = cfg.kind === 'qiz';
    for (const s of [1, -1]) { dab(s * .088, -.032, .06, .05, '#e2492f', girl ? .4 : .6); dab(s * .062, .02, .05, .04, '#a5522f', .26); dab(s * .15, 0, .04, .09, '#c0664a', .3); }
    dab(0, -.026, girl ? .03 : .045, girl ? .024 : .036, '#dc3a28', girl ? .34 : .74); dab(0, .1, .12, .05, '#c9785a', .22);
    c.strokeStyle = '#8e3a22'; c.lineCap = 'round';
    const curve = (a, lw, ...q) => { c.globalAlpha = a; c.lineWidth = lw; for (const s of [1, -1]) { c.beginPath(); c.moveTo(X(s * q[0]), Y(q[1])); c.quadraticCurveTo(X(s * q[2]), Y(q[3]), X(s * q[4]), Y(q[5])); c.stroke(); } };
    if (!girl) { curve(.3, 2.2, .036, -.016, .062, -.035, .066, -.075); curve(.3, 1.6, .098, .032, .114, .036, .124, .048); curve(.3, 1.6, .1, .024, .117, .022, .13, .026); curve(.26, 1.5, .04, -.004, .065, -.014, .088, -.002); }
    // mouth: a smile
    c.globalAlpha = 1; const m = -.081; c.fillStyle = girl ? '#c4202c' : '#c2584a'; c.beginPath(); c.moveTo(X(-.036), Y(m + .006)); c.quadraticCurveTo(X(-.012), Y(m + .012), X(0), Y(m + .005)); c.quadraticCurveTo(X(.012), Y(m + .012), X(.036), Y(m + .006)); c.quadraticCurveTo(X(0), Y(m - .026), X(-.036), Y(m + .006)); c.fill();
    c.strokeStyle = '#5c1418'; c.lineWidth = 2; c.beginPath(); c.moveTo(X(-.042), Y(m + .009)); c.quadraticCurveTo(X(0), Y(m - .011), X(.042), Y(m + .009)); c.stroke(); dab(0, m - .012, .014, .005, '#ffffff', .5);
    c.globalAlpha = 1;
  });
  // cotton wool
  box(c, R.fur, '#f1f1f1'); inside(c, R.fur, (w, h) => { for (let i = 0; i < 1500; i++) { const x = rnd() * w, y = rnd() * h, a = rnd() * TAU, l = 4 + rnd() * 9, d = rnd(); c.strokeStyle = d < .4 ? '#ffffff' : d < .75 ? '#dcdcdf' : '#c3c3ca'; c.globalAlpha = .55; c.lineWidth = .8 + rnd() * 1.3; c.beginPath(); c.moveTo(x, y); c.quadraticCurveTo(x + cos(a) * l, y + sin(a) * l, x + cos(a + 1) * l, y + sin(a + 1) * l); c.stroke(); } c.globalAlpha = 1; });
  // strands
  inside(c, R.plait, (w, h) => plaits(c, w, h, '#ffffff', '#d2d2d6', '#6c6c74'));
  box(c, R.hair, '#dedede'); inside(c, R.hair, (w, h) => strands(c, w, h, rnd, ['#ffffff', '#ffffff', '#c6c6cb', '#a4a4ac', '#8a8a94']));
  // mittens: knitted, with a white star pattern on the back of the hand
  box(c, R.knit, mitt); inside(c, R.knit, (w, h) => stitches(c, 0, 0, w, h, 9, 8, false, (i, j) => { const x = i - 14, y = j - 9, q = abs(x) + abs(y); return j < 3 ? '#fff6ea' : (q < 7 && (x === y || x === -y || abs(x) < .6 || q === 6 || q < 2)) ? '#fff6ea' : mitt; }));
  box(c, R.leather, '#5a3b28'); inside(c, R.leather, (w, h) => { for (let i = 0; i < 260; i++) { c.globalAlpha = .16; c.strokeStyle = rnd() < .5 ? '#2c1a10' : '#8d6546'; c.lineWidth = 1 + rnd() * 2; const x = rnd() * w, y = rnd() * h; c.beginPath(); c.moveTo(x, y); c.lineTo(x + rnd() * 16 - 8, y + rnd() * 8 - 4); c.stroke(); } c.globalAlpha = 1; });
  box(c, R.wool, '#574c48'); weave(c, R.wool, .1);
  box(c, R.sack, '#9a1f24'); inside(c, R.sack, (w, h) => { c.fillStyle = '#7c4a1e'; c.fillRect(0, 0, w, h); for (let i = 0; i < 26; i++) { c.globalAlpha = .18; c.fillStyle = i % 2 ? '#3f230c' : '#c08a4a'; c.fillRect(0, i * 6, w, 3); c.fillRect(i * 10, 0, 4, h); } c.globalAlpha = 1; for (let i = 0; i < 4; i++) { bodom(c, (i + .5) * w / 4, h * .55, 22, i % 2 ? .3 : -.3, i % 2 ? -1 : 1, '#b3202a', '#f5dfb0'); } c.fillStyle = '#b3202a'; c.fillRect(0, h * .84, w, 6); c.fillRect(0, h * .2, w, 5); });
  box(c, R.scarf, cfg.coat === 'emerald' || cfg.coat === 'gold' ? '#b3202a' : '#1d7a58'); inside(c, R.scarf, (w, h) => { const b = cfg.coat === 'emerald' || cfg.coat === 'gold' ? '#b3202a' : '#1d7a58'; stitches(c, 0, 0, w, h, 8, 7, false, (i, j) => i % 10 < 2 ? '#fff4e0' : i % 10 === 5 ? '#f0b040' : b); });
  // eye
  inside(c, R.eye, (w, h) => {
    const g = c.createRadialGradient(w / 2, h / 2, 10, w / 2, h / 2, w / 2); g.addColorStop(0, '#ffffff'); g.addColorStop(.6, '#fbf6f0'); g.addColorStop(1, '#d9a596'); c.fillStyle = g; c.fillRect(0, 0, w, h);
    const col = new THREE.Color(colorOf('eyes', cfg.eyes)), css = k => '#' + col.clone().multiplyScalar(k).getHexString(), r = w * .235;
    const i = c.createRadialGradient(w / 2, h * .54, r * .2, w / 2, h / 2, r); i.addColorStop(0, css(1.7)); i.addColorStop(.55, css(1)); i.addColorStop(.86, css(.6)); i.addColorStop(1, '#140d0c'); c.fillStyle = i; c.beginPath(); c.arc(w / 2, h / 2, r, 0, TAU); c.fill();
    for (let k = 0; k < 40; k++) { const a = k / 40 * TAU; c.strokeStyle = k % 2 ? css(2.1) : css(.45); c.globalAlpha = .4; c.lineWidth = 1.4; c.beginPath(); c.moveTo(w / 2 + cos(a) * r * .45, h / 2 + sin(a) * r * .45); c.lineTo(w / 2 + cos(a) * r * .88, h / 2 + sin(a) * r * .88); c.stroke(); } c.globalAlpha = 1;
    c.fillStyle = '#0b0708'; c.beginPath(); c.arc(w / 2, h / 2, r * .5, 0, TAU); c.fill();
    c.fillStyle = '#fff'; c.beginPath(); c.arc(w / 2 - r * .36, h / 2 - r * .42, r * .27, 0, TAU); c.fill(); c.globalAlpha = .7; c.beginPath(); c.arc(w / 2 + r * .4, h / 2 + r * .42, r * .13, 0, TAU); c.fill(); c.globalAlpha = 1;
  });
  inside(c, R.letter, (w, h) => { c.fillStyle = '#f6ead0'; c.fillRect(0, 0, w, h); c.strokeStyle = '#c9a878'; c.lineWidth = 3; c.beginPath(); c.moveTo(0, 0); c.lineTo(w / 2, h * .56); c.lineTo(w, 0); c.stroke(); for (let i = 0; i < 12; i++) { c.fillStyle = i % 2 ? '#c0202a' : '#23509c'; c.fillRect(i * w / 12, 0, w / 14, 6); c.fillRect(i * w / 12, h - 6, w / 14, 6); } c.fillStyle = '#b9141e'; c.beginPath(); c.arc(w / 2, h * .54, 15, 0, TAU); c.fill(); c.fillStyle = '#e8606a'; c.beginPath(); c.arc(w / 2 - 3, h * .54 - 4, 7, 0, TAU); c.fill(); });
  inside(c, R.gold, (w, h) => { const g = c.createRadialGradient(w * .4, h * .35, 4, w / 2, h / 2, w * .6); g.addColorStop(0, '#ffe9a8'); g.addColorStop(.4, '#e5ae45'); g.addColorStop(1, '#94601a'); c.fillStyle = g; c.fillRect(0, 0, w, h); rosette(c, w / 2, h / 2, w * .34, 8, '#8a5716', '#fff0b8'); });
  inside(c, R.cap, (w, h) => { c.fillStyle = hatBase; c.fillRect(0, 0, w, h); const t = cfg.coat === 'gold' ? '#b8862c' : T; for (let i = 0; i < 8; i++) bodom(c, (i + .5) * w / 8, h * .5, 20, i % 2 ? .4 : -.4, i % 2 ? -1 : 1, t, L); beads(c, 0, 6, w, 6, 9, 3, '#fffdf5'); beads(c, 0, h - 6, w, h - 6, 9, 3, '#fffdf5'); });
  for (const r of [R.skirt, R.torso, R.sleeve]) weave(c, r, .07);
  return cv;
}
/** Crossing locks of a plait, lying: light = middle of a lock, dark = the gaps */
function plaits(c, w, h, light, mid, dark) {
  c.fillStyle = dark; c.fillRect(0, 0, w, h); const n = 5, d = w / n;
  for (let i = -1; i <= n * 2 + 1; i++) { const up = i % 2 ? 1 : -1; c.save(); c.translate((i + .5) * d / 2, h * (.5 + up * .2)); c.rotate(up * -.62); c.beginPath(); c.ellipse(0, 0, d * .74, h * .27, 0, 0, TAU); c.fillStyle = mid; c.fill(); c.lineWidth = 2; c.strokeStyle = dark; c.stroke(); c.clip();
    for (let k = -3; k <= 3; k++) { c.strokeStyle = k % 2 ? light : mid; c.globalAlpha = .75; c.lineWidth = h * .045; c.beginPath(); c.ellipse(0, k * h * .02, d * .8, abs(k) * h * .075 + .5, 0, k < 0 ? PI : 0, k < 0 ? TAU : PI); c.stroke(); } c.restore(); }
}
function strands(c, w, h, rnd, cols) { for (let i = 0; i < 420; i++) { const x = rnd() * (w + 20) - 10, a = rnd() * 6, k = 3 + rnd() * 5; c.globalAlpha = .5; c.strokeStyle = cols[rnd() * cols.length | 0]; c.lineWidth = .8 + rnd() * 2.2; c.beginPath(); for (let j = 0; j <= 10; j++) c.lineTo(x + sin(a + j * .5) * k, j / 10 * h); c.stroke(); } c.globalAlpha = 1; }

/** The relief: heights painted grey, turned into a normal map once per kind of coat and hat. */
function relief(cfg) {
  const cv = canvasOf(A, A), c = cv.getContext('2d', { willReadFrequently: true }), rnd = dice(11);
  c.fillStyle = '#808080'; c.fillRect(0, 0, A, A);
  inside(c, R.skirt, (w, h) => { for (let x = 0; x < w; x++) { const a = x / w * TAU, f = .5 * cos(31 * a + 1.1) + .5 * cos(18 * a + 2), g = 128 + f * 34 | 0; c.fillStyle = `rgb(${g},${g},${g})`; c.fillRect(x, 0, 1, h); } });
  if (cfg.coat !== 'ikat') ornament(c, cfg, '#e6e6e6', '#ffffff');
  for (const r of [R.skirt, R.torso, R.sleeve]) weave(c, r, .22);
  if (cfg.hat === 'classic' || cfg.hat === 'crown') weave(c, R.hat, .22);
  if (cfg.hat === 'knit') box(c, R.hat, '#303030');
  hatPicture(c, cfg, '#e6e6e6', '#ffffff', '#000', true);
  inside(c, R.fur, (w, h) => { for (let i = 0; i < 1300; i++) { const x = rnd() * w, y = rnd() * h, a = rnd() * TAU, l = 4 + rnd() * 8, g = 60 + rnd() * 195 | 0; c.strokeStyle = `rgb(${g},${g},${g})`; c.globalAlpha = .5; c.lineWidth = 1 + rnd() * 2; c.beginPath(); c.moveTo(x, y); c.quadraticCurveTo(x + cos(a) * l, y + sin(a) * l, x + cos(a + 1) * l, y + sin(a + 1) * l); c.stroke(); } c.globalAlpha = 1; });
  inside(c, R.hair, (w, h) => strands(c, w, h, dice(7), ['#ffffff', '#e0e0e0', '#707070', '#404040', '#101010']));
  inside(c, R.plait, (w, h) => plaits(c, w, h, '#f0f0f0', '#b0b0b0', '#181818'));
  box(c, R.knit, '#303030'); inside(c, R.knit, (w, h) => stitches(c, 0, 0, w, h, 9, 8, true));
  box(c, R.scarf, '#303030'); inside(c, R.scarf, (w, h) => stitches(c, 0, 0, w, h, 8, 7, true));
  for (const r of [R.wool, R.sack]) weave(c, r, .6);
  const src = c.getImageData(0, 0, A, A), s = src.data, H = new Uint8Array(A * A); for (let i = 0; i < H.length; i++) H[i] = s[i * 4];
  for (let y = 0, i = 0; y < A; y++) for (let x = 0; x < A; x++, i++) {
    const dx = H[y * A + (x < A - 1 ? x + 1 : x)] - H[y * A + (x ? x - 1 : 0)], dy = H[(y ? y - 1 : 0) * A + x] - H[(y < A - 1 ? y + 1 : y) * A + x], k = 1 / sqrt(dx * dx + dy * dy + 9216), o = i * 4;
    s[o] = 128 - dx * k * 127; s[o + 1] = 128 - dy * k * 127; s[o + 2] = 128 + 96 * k * 127; s[o + 3] = 255;
  }
  c.putImageData(src, 0, 0); return cv;
}
const store = new Map(); // key -> { tex, users }: avatars that look alike share their pictures
function borrow(key, make, srgb) {
  let e = store.get(key);
  if (!e) { const tex = new THREE.CanvasTexture(make()); tex.colorSpace = srgb ? THREE.SRGBColorSpace : THREE.NoColorSpace; tex.anisotropy = 4; store.set(key, e = { tex, users: 0 }); }
  e.users++; return { tex: e.tex, back() { if (--e.users <= 0) { e.tex.dispose(); store.delete(key); } } };
}

// ---------------------------------------------------------------- shapes
const linear = hex => { const c = new THREE.Color(hex); return [c.r, c.g, c.b]; };
const WHITE = [1, 1, 1];
/** One mesh in the making: position, normal, uv, colour (tint x shade), up to 4 bones. */
class Skin {
  constructor(occluders) { this.p = []; this.n = []; this.uv = []; this.c = []; this.si = []; this.sw = []; this.i = []; this.occ = occluders; }
  get count() { return this.p.length / 3; }
  shade(x, y, z, nx, ny, nz) { // soft shadows of the big parts on each other: a few balls are enough
    let k = 1;
    for (const o of this.occ) { const dx = o[0] - x, dy = o[1] - y, dz = o[2] - z, d2 = dx * dx + dy * dy + dz * dz, d = sqrt(d2) || 1e-5, f = (dx * nx + dy * ny + dz * nz) / d; if (f > 0) k *= 1 - o[4] * f * min(1, o[3] * o[3] / d2); }
    return max(.16, k * (1 - .32 * max(0, -ny) * (1 - sat(y / .8))));
  }
  bones(list) { list.sort((a, b) => b[1] - a[1]); let s = 0; for (let i = 0; i < 4; i++) s += list[i] ? list[i][1] : 0; for (let i = 0; i < 4; i++) { const e = list[i]; this.si.push(e ? e[0] : 0); this.sw.push(e ? e[1] / s : 0); } }
  /** A soft sheet: f(u, v) -> [x, y, z]. u goes round, v along. */
  sheet(nu, nv, f, o) {
    const W = nu + 1, N = W * (nv + 1), P = new Float64Array(N * 3), M = new Float64Array(N * 3), first = this.count, tint = o.tint || WHITE;
    for (let j = 0, k = 0; j <= nv; j++) for (let i = 0; i <= nu; i++, k += 3) { const q = f(i / nu, j / nv); P[k] = q[0]; P[k + 1] = q[1]; P[k + 2] = q[2]; }
    const tri = (a, b, c) => { a *= 3; b *= 3; c *= 3; const ux = P[b] - P[a], uy = P[b + 1] - P[a + 1], uz = P[b + 2] - P[a + 2], vx = P[c] - P[a], vy = P[c + 1] - P[a + 1], vz = P[c + 2] - P[a + 2], x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx; for (const e of [a, b, c]) { M[e] += x; M[e + 1] += y; M[e + 2] += z; } };
    for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) { const a = j * W + i, b = a + W; tri(a, b, a + 1); tri(a + 1, b, b + 1); }
    if (o.wrap !== false) for (let j = 0; j <= nv; j++) { const a = j * W * 3, b = (j * W + nu) * 3; for (let e = 0; e < 3; e++) M[a + e] = M[b + e] = M[a + e] + M[b + e]; }
    if (o.ring) for (let i = 0; i <= nu; i++) { const a = i * 3, b = (nv * W + i) * 3; for (let e = 0; e < 3; e++) M[a + e] = M[b + e] = M[a + e] + M[b + e]; }
    for (const j of [0, nv]) { // a row that closes to a point
      const a = j * W * 3, m = (j * W + (nu >> 1)) * 3; if (Math.hypot(P[a] - P[m], P[a + 1] - P[m + 1], P[a + 2] - P[m + 2]) > 1e-5) continue;
      let x = 0, y = 0, z = 0; for (let i = 0; i <= nu; i++) { x += M[a + i * 3]; y += M[a + i * 3 + 1]; z += M[a + i * 3 + 2]; } for (let i = 0; i <= nu; i++) { M[a + i * 3] = x; M[a + i * 3 + 1] = y; M[a + i * 3 + 2] = z; }
    }
    let side = o.out || 0;
    if (!side) { for (let j = 0; j <= nv; j++) { let x = 0, y = 0, z = 0; for (let i = 0; i < W; i++) { const k = (j * W + i) * 3; x += P[k]; y += P[k + 1]; z += P[k + 2]; } x /= W; y /= W; z /= W; for (let i = 0; i < W; i++) { const k = (j * W + i) * 3; side += M[k] * (P[k] - x) + M[k + 1] * (P[k + 1] - y) + M[k + 2] * (P[k + 2] - z); } } side = side < 0 ? -1 : 1; }
    const r = o.reg || R.plain, inset = r[2] > 300 ? 2 : 8, rep = o.rep || 1, repV = o.repV || 1, saw = x => { x = abs(x) % 2; return x > 1 ? 2 - x : x; };
    for (let j = 0, k = 0; j <= nv; j++) for (let i = 0; i <= nu; i++, k += 3) {
      const u = i / nu, v = j / nv, l = (Math.hypot(M[k], M[k + 1], M[k + 2]) || 1) * side, x = M[k] / l, y = M[k + 1] / l, z = M[k + 2] / l;
      this.p.push(P[k], P[k + 1], P[k + 2]); this.n.push(x, y, z);
      const t = o.uv ? o.uv(u, v, P[k], P[k + 1], P[k + 2]) : [saw(u * rep), saw(v * repV)];
      this.uv.push((r[0] + inset + sat(t[0]) * (r[2] - inset * 2)) / A, 1 - (r[1] + inset + sat(t[1]) * (r[3] - inset * 2)) / A);
      const s = (o.ao === false ? 1 : pow(this.shade(P[k] + x * .01, P[k + 1] + y * .01, P[k + 2] + z * .01, x, y, z), o.soft || 1)) * (o.dark ? o.dark(u, v) : 1), q = typeof tint === 'function' ? tint(u, v) : tint;
      this.c.push(q[0] * s, q[1] * s, q[2] * s, 1); this.bones(o.on(P[k], P[k + 1], P[k + 2], u, v));
    }
    for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) {
      const a = first + j * W + i, b = a + W, same = (p, q) => abs(P[(p - first) * 3] - P[(q - first) * 3]) + abs(P[(p - first) * 3 + 1] - P[(q - first) * 3 + 1]) + abs(P[(p - first) * 3 + 2] - P[(q - first) * 3 + 2]) < 1e-6;
      if (!same(a, a + 1)) side > 0 ? this.i.push(a, b, a + 1) : this.i.push(a, a + 1, b);
      if (!same(b, b + 1)) side > 0 ? this.i.push(a + 1, b, b + 1) : this.i.push(a + 1, b + 1, b);
    }
    if (o.tufts) this.tufts(first, W, nv + 1, o.tufts, r);
    return this;
  }
  /** Little tapered locks standing out of a sheet: wool that is soft at the edge, without any see-through layers. */
  tufts(first, W, H, t, r) {
    const rnd = dice(first + 5), g = t.dir || [0, -1, 0];
    for (let k = 0; k < t.n; k++) {
      const i = rnd() * (W - 1) | 0, j = rnd() * (H - 1) | 0, a = first + j * W + i, b = a + 1, c = a + W, u = rnd(), v = rnd() * (1 - u), at = (A, e) => A[a * 3 + e] * (1 - u - v) + A[b * 3 + e] * u + A[c * 3 + e] * v;
      const n = unit([at(this.n, 0), at(this.n, 1), at(this.n, 2)]), p = [at(this.p, 0) - n[0] * .004, at(this.p, 1) - n[1] * .004, at(this.p, 2) - n[2] * .004], w = t.w * (.6 + rnd() * .8), l = t.len * (.6 + rnd() * .8);
      const s = unit(cross(n, [rnd() - .5, rnd() - .5, rnd() - .5])), lean = [g[0] * t.lean + (rnd() - .5) * .9, g[1] * t.lean + (rnd() - .5) * .9, g[2] * t.lean + (rnd() - .5) * .9], d = unit([n[0] * .8 + lean[0], n[1] * .8 + lean[1], n[2] * .8 + lean[2]]), m = this.count;
      const x = rnd() * .8 + .1, y = rnd() * .8 + .1, uv = (dx, dy) => this.uv.push((r[0] + (x + dx) * r[2]) / A, 1 - (r[1] + (y + dy) * r[3]) / A);
      for (const [q, h, sh] of [[-1, 0, .93], [1, 0, .93], [0, 1, 1.06]]) {
        this.p.push(p[0] + s[0] * w * q + d[0] * l * h, p[1] + s[1] * w * q + d[1] * l * h, p[2] + s[2] * w * q + d[2] * l * h); this.n.push(...unit([n[0] + d[0] * .25 * h, n[1] + d[1] * .25 * h, n[2] + d[2] * .25 * h])); uv(q * .03, h * .06);
        for (let e = 0; e < 3; e++) this.c.push(this.c[a * 4 + e] * sh); this.c.push(0); for (let e = 0; e < 4; e++) { this.si.push(this.si[a * 4 + e]); this.sw.push(this.sw[a * 4 + e]); }
      }
      const f = cross([this.p[(m + 1) * 3] - this.p[m * 3], this.p[(m + 1) * 3 + 1] - this.p[m * 3 + 1], this.p[(m + 1) * 3 + 2] - this.p[m * 3 + 2]], d); f[0] * n[0] + f[1] * n[1] + f[2] * n[2] > 0 ? this.i.push(m, m + 1, m + 2) : this.i.push(m, m + 2, m + 1);
    }
  }
  /** A soft rope or limb along a line: at(v) -> middle, size(v, a) -> [half width, half thickness], up = where "thickness" looks */
  rope(nu, nv, at, size, up, o) {
    return this.sheet(nu, nv, (u, v) => {
      const e = .004, a = at(max(0, v - e)), b = at(min(1, v + e)), t = unit([b[0] - a[0], b[1] - a[1], b[2] - a[2]]), h = typeof up === 'function' ? up(v) : up, s = unit(cross(h, t)), n = cross(t, s), q = u * TAU, z = size(v, q), m = at(v), x = cos(q) * z[0], y = sin(q) * z[1];
      return [m[0] + s[0] * x + n[0] * y, m[1] + s[1] * x + n[1] * y, m[2] + s[2] * x + n[2] * y];
    }, o);
  }
  ball(nu, nv, c, r, o) { return this.sheet(nu, nv, (u, v) => { const a = u * TAU, b = v * PI, k = o.lump ? 1 + o.lump * sin(a * 3 + b * 4) * sin(b) : 1; return [c[0] + sin(a) * sin(b) * r[0] * k, c[1] + cos(b) * r[1] * k, c[2] + cos(a) * sin(b) * r[2] * k]; }, o); }
  build(skeleton, material) {
    const g = new THREE.BufferGeometry(), a = (n, d, s, T = Float32Array) => g.setAttribute(n, new THREE.BufferAttribute(new T(d), s));
    a('position', this.p, 3); a('normal', this.n, 3); a('uv', this.uv, 2); a('color', this.c, 4); a('skinIndex', this.si, 4, Uint8Array); a('skinWeight', this.sw, 4); g.setIndex(new THREE.BufferAttribute(new Uint16Array(this.i), 1));
    const m = new THREE.SkinnedMesh(g, material); m.boundingSphere = new THREE.Sphere(new THREE.Vector3(0, .95, 0), 1.7); m.boundingBox = new THREE.Box3(new THREE.Vector3(-1, -.2, -1), new THREE.Vector3(1, 2.4, 1)); g.boundingSphere = m.boundingSphere; g.boundingBox = m.boundingBox;
    m.raycast = () => {}; m.bind(skeleton, new THREE.Matrix4()); return m;
  }
}

/** Grows the whole figure. Returns [soft, shiny]. */
function grow(cfg) {
  const girl = cfg.kind === 'qiz', beard = girl ? '' : cfg.beard, slim = girl ? .86 : 1, [cloth, shadow, thread, , , furHex] = COATS[cfg.coat];
  const fur = linear(furHex), hair = linear(colorOf('hair', cfg.hair)), skin = linear(colorOf('skin', cfg.skin)), hairDark = hair.map(x => x * .55), lash = linear(cfg.hair === 'white' || cfg.hair === 'silver' ? '#6a4636' : '#2a1812');
  const occ = [[0, 1.1, 0, .23, .75], [0, .72, 0, .3, .7], [0, 1.52, 0, .16, .6], [0, 1.66, .02, .2, .55], [.33, 1.13, 0, .09, .5], [-.33, 1.13, 0, .09, .5], [.46, .97, 0, .09, .4], [-.46, .97, 0, .09, .4], [0, 1.33, -.02, .23, .45], [0, .36, 0, .33, .4]];
  if (beard === 'long' || beard === 'braid') occ.push([0, 1.26, .2, .1, .5]);
  const S = new Skin(occ), G = new Skin(occ.slice(0, 4));
  const on = b => { const e = B[b]; return () => [[e, 1]]; };

  // --- who hangs on what
  const body = (x, y) => { const a = smooth(.9, 1.0, y), b = smooth(1.02, 1.18, y); return [[B.hips, 1 - a], [B.spine, a * (1 - b)], [B.chest, a * b]]; };
  const tail = (angle, v) => { // the coat's skirt between its six bones
    const w = smooth(0, .3, v), l = [[B.hips, 1 - w + 1e-4]], s = SKIRT_AT.map((a, i) => { let d = abs(((angle - a) % TAU + TAU * 1.5) % TAU - PI); return [B['skirt' + i], w * pow(max(0, cos(min(PI / 2, d * .95))), 2.2)]; }); const t = s.reduce((q, e) => q + e[1], 0) || 1; for (const e of s) { e[1] *= w / t; if (e[1] > .01) l.push(e); } return l;
  };
  const sleeve = s => l => { const L = s > 0 ? 'L' : 'R', a = smooth(-.03, .085, l), b = smooth(UPPER - .055, UPPER + .055, l); return [[B.chest, 1 - a], [B['arm' + L], a * (1 - b)], [B['fore' + L], a * b]]; };

  // --- the coat above the belt
  const rings = [[.905, .246, .22, .008], [.945, .256, .232, .014], [.99, .283, .258, .022], [1.07, .29, .264, .022], [1.15, .283, .246, .01], [1.23, .262, .216, -.002], [1.295, .222, .178, -.008], [1.345, .15, .138, -.008], [1.385, .1, .1, -.004]];
  if (girl) for (const r of rings) { const k = r[0] < .97 ? .84 : r[0] < 1.1 ? .87 : r[0] < 1.2 ? .93 : .93; r[1] *= k; r[2] *= r[0] > 1.05 && r[0] < 1.2 ? .93 : k * .98; r[3] -= .006; }
  const torsoAt = (a, y, grow = 0) => { const fold = .007 * sin(a * 11 + 1) * bell(y - .97, .05) + .005 * sin(a * 5 + y * 26) * bell(y - 1.05, .1), x = row(rings, y, 1) + fold + grow, z = row(rings, y, 2) + fold + grow; return [sin(a) * x, y, cos(a) * z + row(rings, y, 3)]; };
  S.sheet(26, 9, (u, v) => torsoAt((u - .5) * TAU, mix(.905, 1.385, v)), { reg: R.torso, uv: (u, v) => [u, 1 - v], on: body, dark: (u, v) => 1 - .45 * bell(v - .06, .07) });

  // --- and below it: open in front, with folds
  const hemY = girl ? .29 : .355, top = .935, wide = girl ? .93 : 1;
  const skirtR = v => .245 * slim + .062 * smooth(0, .42, v) + .118 * wide * v, gap = v => .02 + .2 * smooth(.1, 1, v);
  const skirtAt = (a, v, grow = 0) => { const k = .007 + .036 * smooth(0, .6, v) * (girl ? .8 : 1), r = skirtR(v) + folds(a, v) * k + grow; return [sin(a) * r, mix(top, hemY, v) + .012 * v * sin(a * 3 + .6), cos(a) * r * .885 + .012 - .012 * v]; };
  S.sheet(50, 7, (u, v) => skirtAt(mix(gap(v), TAU - gap(v), u), v), { wrap: false, reg: R.skirt, uv: (u, v) => [mix(gap(v), TAU - gap(v), u) / TAU, v], on: (x, y, z, u, v) => tail(u * TAU, v), dark: (u, v) => (1 - .5 * bell(v, .1)) * (1 - .2 * sat(-folds(u * TAU, v)) * smooth(0, .3, v)) });
  S.sheet(6, 3, (u, v) => { const a = mix(-.62, .62, u), r = skirtR(v * .96) - .03 - .03 * smooth(0, .4, v); return [sin(a) * r, mix(.92, hemY + .015, v), cos(a) * r * .885 + .012]; }, { wrap: false, tint: linear(shadow), on: (x, y, z, u, v) => { return tail(mix(-.62, .62, u), v); }, dark: () => .8 });
  S.sheet(16, 2, (u, v) => { const a = u * TAU, r = [skirtR(.62) - .035, .15, 0][v * 2 + .5 | 0]; return [sin(a) * r, .565 + .03 * (1 - v), cos(a) * r * .885 + .008]; }, { reg: R.skirt, uv: (u, v) => [u, .3], tint: linear(shadow), out: -1, ao: false, dark: () => .3, on: (x, y, z, u, v) => tail(u * TAU, v < .3 ? .62 : 0) }); // the coat is closed inside: hanging from a branch he is seen from below
  const ringLump = (a, u, k = .07) => 1 + k * (sin(a * 3 + u * TAU * 4) * .6 + sin(a * 2 - u * TAU * 7 + 1) * .6);
  const wool = (n, len, w, dir, lean = .5) => len ? { n, len, w, dir, lean } : null, lump = (a, b, k = .07) => 1 + k * (sin(a * 3 + b * 41) * .6 + sin(a * 2 - b * 67 + 1) * .6);
  // hem, front edges, shawl collar
  S.sheet(40, 6, (u, v) => { const a = mix(gap(1) - .03, TAU - gap(1) + .03, u), q = v * TAU, k = .053 * lump(q, u * 6) * smooth(0, .015, min(u, 1 - u) + .006), m = skirtAt(a, 1), r = .012 + cos(q) * k; return [m[0] + sin(a) * r, m[1] - .004 + sin(q) * k * 1.18, m[2] + cos(a) * r]; }, { wrap: false, ring: true, soft: .5, reg: R.fur, rep: 10, repV: 2, tint: fur, on: (x, y, z, u) => tail(u * TAU, 1), tufts: wool(260) });
  for (const s of [1, -1]) S.rope(6, 10, v => skirtAt(s * gap(v), v, .014), (v, a) => [.036 * lump(a, v * 2) * mix(.75, 1.05, v), .025], v => [s * sin(gap(v)), 0, 1], { soft: .7, reg: R.fur, repV: 5, rep: 2, tint: fur, on: (x, y, z, u, v) => tail(s * gap(v), v), tufts: wool(50) });
  { // the collar: from the belt up over the chest, behind the neck and down again
    // walked evenly round the neck
    const pts = []; for (let i = 0; i <= 200; i++) pts.push(collarPoint(i / 200, torsoAt)); const len = [0]; for (let i = 1; i <= 200; i++) len.push(len[i - 1] + Math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1], pts[i][2] - pts[i - 1][2]));
    const even = v => { const d = v * len[200]; let i = 1; while (i < 200 && len[i] < d) i++; const t = (d - len[i - 1]) / (len[i] - len[i - 1] || 1), a = pts[i - 1], b = pts[i]; return [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)]; };
    const girth = v => { const t = 1 - abs(v * 2 - 1); return [mix(.034, girl ? .072 : .082, smooth(.12, .8, t)), mix(.03, .062, smooth(.1, .75, t))]; };
    S.rope(8, 28, even, (v, a) => { const g = girth(v), k = lump(a, v * 5, .06); return [g[0] * k, g[1] * k]; }, v => { const p = even(v); return [p[0] * 1.1, .25 + smooth(.5, 1, 1 - abs(v * 2 - 1)) * .16, p[2] * 1.1 + .02]; }, { soft: .7, reg: R.fur, repV: 14, rep: 2, tint: fur, on: body, tufts: wool(190) });
  }
  // --- arms
  for (const s of [1, -1]) {
    const L = s > 0 ? 'L' : 'R', d = [ARM_DIR[0] * s, ARM_DIR[1], 0], o0 = [SHOULDER[0] * s * (girl ? .93 : 1), SHOULDER[1], SHOULDER[2]], total = UPPER + FORE, th = girl ? .86 : 1, sk = sleeve(s);
    const at = v => { const l = mix(-.085, total, v), p = along(o0, d, l); p[1] += .018 * bell(l + .03, .08); return [mix(p[0], WRIST[0] * s, smooth(.3, 1, v)), p[1], p[2]]; };
    S.rope(11, 9, at, (v, a) => { const r = row([[0, .07], [.12, .1], [.3, .102], [.55, .097], [.8, .092], [1, .088]], v, 1) * th, w = .0055 * sin(v * 34 + a * 2) * bell(v - .6, .2) + .004 * sin(v * 50 - a) * bell(v - .92, .12); return [r + w, r * 1.05 + w]; }, [0, 0, -s], { reg: R.sleeve, uv: (u, v) => [s > 0 ? u : 1 - u, v], on: (x, y, z, u, v) => sk(mix(-.085, total, v)), dark: (u, v) => 1 - .3 * bell(v - .97, .06) });
    S.sheet(12, 6, (u, v) => { const a = u * TAU, q = v * TAU, k = .042 * ringLump(q, u), r = .078 * th + .02 + cos(q) * k, m = along([WRIST[0] * s, WRIST[1], 0], d, -.012 + sin(q) * k * 1.1), x = [d[1], -d[0], 0]; return [m[0] + x[0] * cos(a) * r, m[1] + x[1] * cos(a) * r, m[2] + sin(a) * r]; }, { ring: true, soft: .5, reg: R.fur, rep: 4, repV: 2, tint: fur, on: on('fore' + L), tufts: wool(60) });
    // mitten: palm looks inwards, thumb forward
    const w0 = along([WRIST[0] * s, WRIST[1], 0], d, -.03), hand = on('hand' + L);
    S.rope(8, 7, v => { const p = along(w0, d, v * .215); p[2] += .006 * v; return p; }, v => { const k = row([[0, .5], [.2, .62], [.45, 1], [.7, .98], [.88, .74], [1, .0]], v, 1); return [.041 * k * th, .06 * k * th]; }, [0, 0, 1], { reg: R.knit, uv: (u, v) => { const t = (u + .25) % 1; return [.5 + (t < .5 ? t - .25 : .75 - t) * 1.9, v]; }, on: hand });
    S.rope(6, 4, v => { const p = along(w0, d, .085 + v * .075); p[2] += .03 + .062 * sat(v * 1.2); return p; }, v => { const k = row([[0, .9], [.4, 1], [.75, .85], [1, 0]], v, 1) * .027 * th; return [k, k]; }, [s, 0, 0], { reg: R.knit, uv: (u, v) => [.05 + u * .2, .5 + v * .4], on: hand });
  }
  // --- legs and felt boots
  for (const s of [1, -1]) {
    const L = s > 0 ? 'L' : 'R', x0 = HIP[0] * s, leg = (x, y) => { const a = smooth(.47, .37, y), b = smooth(.17, .1, y); return [[B['thigh' + L], 1 - a], [B['shin' + L], a * (1 - b)], [B['foot' + L], a * b]]; };
    S.rope(7, 3, v => [x0, mix(.68, .2, v), 0], v => [mix(.076, .064, v), mix(.078, .066, v)], [0, 0, 1], { reg: R.wool, on: leg, dark: () => .8 });
    const boot = [[0, .0, .0, .055], [.006, .074, .122, .052], [.03, .08, .14, .052], [.075, .078, .133, .046], [.115, .07, .1, .022], [.15, .066, .078, .004], [.21, .069, .073, 0], [.27, .073, .076, 0]];
    S.sheet(11, 8, (u, v) => { const a = u * TAU, y = v < .1 ? 0 : mix(0, .27, (v - .1) / .9), q = v < .1 ? 0 : 1, yy = max(y, .0), rx = q ? row(boot, max(.006, yy), 1) : 0, rz = q ? row(boot, max(.006, yy), 2) : 0, z = row(boot, max(.006, yy), 3), k = cos(a) > 0 ? 1 : .93; return [x0 + sin(a) * rx * (1 + .05 * cos(a)), yy, z + cos(a) * rz * k]; }, { reg: R.leather, rep: 2, on: leg, tint: girl ? linear('#ffffff') : WHITE, dark: (u, v) => v < .16 ? .55 : 1 });
    S.sheet(9, 4, (u, v) => { const a = u * TAU, q = v * TAU, k = .031 * ringLump(q, u), r = .08 + cos(q) * k; return [x0 + sin(a) * r, .262 + sin(q) * k * 1.2, cos(a) * r]; }, { ring: true, soft: .5, reg: R.fur, rep: 3, repV: 2, tint: fur.map(x => x * .86), on: on('shin' + L), tufts: wool(24) });
  }
  // --- belt and buckle
  S.sheet(26, 4, (u, v) => { const a = u * TAU, y = [.898, .9, .934, .968, .97][v * 4 + .5 | 0], g = [.0, .021, .026, .021, .0][v * 4 + .5 | 0], x = .256 * slim + g, z = .232 * slim + g; return [sin(a) * x, y, cos(a) * z + .012]; }, { reg: R.leather, rep: 6, on: body, tint: cfg.coat === 'gold' ? linear('#e8c8a8') : WHITE });
  { const z = .232 * slim + .066; const disc = (rx, ry, d, tint, reg) => G.sheet(14, 5, (u, v) => { const a = u * TAU, k = [1, 1, .8, .74, 0][v * 5 - .01 | 0] ?? 0, h = [0, .012, .02, .013, .016][v * 5 - .01 | 0] ?? .016; return [sin(a) * rx * k, .934 + cos(a) * ry * k, z + d + h - .02 * (sin(a) * k) * (sin(a) * k)]; }, { reg, uv: (u, v, x, y) => [.5 + x / rx * .48, .5 - (y - .934) / ry * .48], tint, on: body, out: 1, ao: false }); disc(.066, .06, 0, WHITE, R.gold); }

  // --- head
  const faceAt = (x, y) => { // how far a feature stands out, at a point of the front of the face (measured from its middle)
    const ax = abs(x), g = girl;
    let d = (g ? .034 : .043) * bell(x, g ? .021 : .029) * bell(y + .024, .026) + (g ? .012 : .02) * bell(x, .019) * smooth(-.03, -.01, y) * smooth(.07, .02, y);
    d += (g ? .006 : .013) * bell(ax - (g ? .019 : .027), .014) * bell(y + .032, .014) - .024 * bell(ax - .0605, .034) * bell(y - .026, .027) + (g ? .014 : .021) * bell(ax - .084, .042) * bell(y + .03, .034);
    d += (g ? .002 : .009) * bell(ax - .05, .045) * bell(y - .066, .016) + (g ? .007 : .004) * bell(x, .032) * bell(y + .08, .013) - .006 * bell(ax - .043, .014) * bell(y + .075, .014) + .016 * bell(x, .045) * bell(y + .125, .03);
    return d;
  };
  const headR = girl ? [.143, .17, .158] : [.15, .186, .16];
  S.sheet(22, 20, (u, v) => { const s = u * 2 - 1, a = 2.05 * (.52 * s + .48 * s * s * s), t = v * 2 - 1, e = 1.15 * (.72 * t + .28 * t * t * t), x = headR[0] * cos(e) * sin(a), y = headR[1] * sin(e) * (e < 0 ? .97 : 1), z = headR[2] * cos(e) * cos(a), d = z > 0 ? faceAt(x, y) * smooth(0, .06, z) : 0; return [FACE[0] + x * (1 + d * .6), FACE[1] + y, FACE[2] + z + d]; },
    { wrap: false, reg: R.face, uv: (u, v, x, y) => [.5 + (x - FACE[0]) / .4, .5 - (y - FACE[1]) / .46], tint: skin, on: on('head') });
  for (const s of [1, -1]) {
    const L = s > 0 ? 'L' : 'R', e = [EYE[0] * s, EYE[1], EYE[2]], ball = (a, b, r) => [e[0] + sin(b) * cos(a) * r, e[1] + sin(a) * r, e[2] + cos(b) * cos(a) * r];
    G.sheet(12, 6, (u, v) => { const a = u * TAU, b = v * 1.45; return [e[0] + sin(a) * sin(b) * EYE_R, e[1] + cos(a) * sin(b) * EYE_R, e[2] + cos(b) * EYE_R]; }, { reg: R.eye, uv: (u, v) => { const a = u * TAU, r = sin(v * 1.45) * .5; return [.5 + sin(a) * r, .5 - cos(a) * r]; }, on: on('eye' + L), ao: false, dark: (u, v) => .86 + .14 * (1 - v) });
    // lids: the upper one turns down to blink. The last row is the line of lashes.
    const lidR = EYE_R + .0045, lid = (from, to, bone, edge) => S.sheet(8, 5, (u, v) => { const b = mix(-1.42, 1.42, u), a = mix(from, to, v > .9 ? 1 : v * 1.19) - (from > to ? .19 * b * b * v : -.05 * b * b * v), r = lidR + (v > .9 && from > to ? .003 : 0) - .0008 * v; return ball(a, b, r); }, { wrap: false, reg: R.plain, on: on(bone), out: s > 0 ? -1 : -1, ao: false, tint: (u, v) => v > .95 && from > to ? lash : skin.map((x, i) => x * [1, .9, .84][i]) });
    lid(1.75, girl ? .7 : .7, 'lid' + L, true); lid(-1.6, girl ? -.5 : -.4, 'head', true);
    if (girl) S.sheet(8, 1, (u, v) => { const b = mix(-.9, 1.25, u) * s, a = .72 - .19 * b * b; return ball(a + v * .1 * u, b * (1 + v * .06), lidR + .002 + v * .012 * (.2 + u * u)); }, { wrap: false, tint: lash, on: on('lid' + L), ao: false, out: 1 });
    // brow
    const bk = girl ? .36 : 1, brow = v => { const x = mix(.026, .108, v), y = girl ? .09 + .009 * sin(v * PI * .9) - .024 * v : .08 + .015 * sin(v * PI * .8) - .022 * v; return [s * x, FACE[1] + y, FACE[2] + headR[2] * sqrt(max(0, 1 - pow(x / headR[0], 2) - pow(y / headR[1], 2))) + .008 * bk]; };
    S.rope(6, 7, brow, v => { const k = pow(sin(PI * mix(.14, .97, v)), .7) * bk; return [.0155 * k, .014 * k]; }, [0, 0, 1], { reg: R.hair, uv: (u, v) => [u, v], tint: girl ? hairDark : hair.map(x => x * 1.15), on: on('brow' + L), ao: false, tufts: girl ? null : wool(14, .02, .006, [s, -.1, .1], 2.2) });
    // ear
    S.ball(7, 5, [s * (headR[0] + .004), FACE[1] + .004, -.012], [.017, .038, .026], { reg: R.plain, tint: skin.map((x, i) => x * [1, .86, .8][i]), on: on('head') });
  }
  // --- hair: to the collar, with strands. The hat covers its top; under a do'ppi it is seen.
  const hairBottom = a => { const d = abs(((a + PI) % TAU + TAU) % TAU - PI), k = smooth(.98, 1.32, d); return mix(1.592, girl ? 1.36 : beard === 'curly' ? 1.4 : 1.35, k); };
  S.sheet(32, 8, (u, v) => {
    const a = u * TAU, d = abs(((a + PI) % TAU + TAU) % TAU - PI), y0 = hairBottom(a), y = v < .4 ? 1.692 - .088 * pow(v / .4, 1.8) : mix(1.604, y0, (v - .4) / .6), t = sat((y - 1.51) / .182), cap = sqrt(max(0, 1 - t * t)), wave = .006 * sin(a * 13 + sin(y * 22) * 1.4) * smooth(.25, .6, v), flare = smooth(1.5, 1.35, y) * .028 * smooth(1.2, 2, d);
    const r = (y > 1.51 ? cap : 1), hug = .03 * smooth(.62, 1, v) * smooth(1.62, 1.3, d), x = (headR[0] + .017 + wave + flare - hug) * r, z = (headR[2] + .022 * smooth(1.3, 1.7, d) + wave + flare - hug) * r; if (v === 0) return [0, 1.694, -.004]; return [sin(a) * x, y, cos(a) * z - .002 + (d < 1.1 ? .008 * r : 0)];
  }, { reg: R.hair, rep: 4, uv: null, on: (x, y, z) => { const k = smooth(1.42, 1.34, y) * .5; return [[B.head, 1 - k], [B.chest, k]]; }, tint: hair, dark: (u, v) => 1 - .25 * smooth(.75, 1, v) });

  // --- beard, moustache
  if (!girl) {
    const curl = beard === 'curly', hairOn = (x, y, z) => { const a = smooth(1.4, 1.27, y), b = smooth(1.22, 1.06, y); return [[B.head, 1 - a], [B.beardA, a * (1 - b)], [B.beardB, a * b]]; };
    const whisker = { reg: R.hair, tint: hair, on: hairOn };
    if (beard !== 'stache') {
      const tip = curl ? 1.265 : beard === 'braid' ? 1.2 : .985, T = curl ? [[1.55, .1, .07, .02], [1.45, .166, .125, .032], [1.4, .172, .142, .045], [1.35, .15, .13, .058], [1.3, .1, .092, .072], [1.265, .0, .0, .085]]
        : beard === 'braid' ? [[1.55, .1, .07, .02], [1.45, .165, .12, .03], [1.38, .165, .13, .055], [1.31, .132, .11, .1], [1.25, .085, .075, .15], [1.2, .04, .045, .185]]
          : [[1.55, .1, .07, .02], [1.45, .166, .12, .03], [1.38, .176, .128, .058], [1.3, .168, .115, .115], [1.2, .148, .092, .178], [1.1, .112, .07, .222], [1.03, .064, .046, .24], [.985, .0, .0, .243]];
      S.sheet(32, 10, (u, v) => { // hangs from ear to ear, lower round the mouth
        const a = (u - .5) * TAU, d = abs(a), y0 = mix(1.408, 1.545, smooth(.42, 1.25, d)), y = mix(y0, tip, pow(v, .92)), sway = .5 * sin(y * 30) + .35 * sin(y * 51 + a * 2), k = smooth(0, .2, v) * smooth(1, .9, v);
        const ridge = curl ? .011 * (sin(a * 9 + sin(y * 60) * 1.5) * sin(y * 105 + a * 3)) : .0105 * sin(a * 11 + sway * 2.2) + .005 * sin(a * 23 + sway * 3 + 1), rx = row(T, y, 1), rz = row(T, y, 2), up = smooth(.12, 0, v) * -.006;
        return [sin(a) * (rx + ridge * k + up) + (curl ? 0 : .012 * sin(y * 19) * smooth(1.3, 1.0, y)), y + (v === 1 ? 0 : .01 * k * cos(a * 11 + sway)), row(T, y, 3) + cos(a) * (rz + ridge * k + up) + (v < .25 && d < .8 ? .012 * (1 - v * 4) : 0)];
      }, { ...whisker, rep: 8, dark: (u, v) => 1 - .3 * sat(-sin((u - .5) * TAU * 11 + 1)) * smooth(.1, .5, v), tufts: curl ? wool(150, .034, .012, [0, -.4, .3], .8) : wool(50, .05, .009, [0, -1, .1], 2.6) });
      if (beard === 'long') for (const [x, y, z, l, r, w] of [[.0, 1.12, .285, .2, .03, .3], [.055, 1.13, .268, .17, .028, -.5], [-.058, 1.14, .268, .185, .028, .6], [.1, 1.2, .225, .17, .025, .4], [-.102, 1.2, .225, .16, .025, -.4], [.03, 1.27, .262, .22, .026, .8], [-.034, 1.26, .26, .2, .026, -.8]])
        S.rope(5, 6, v => [x * (1 - v * .45) + .014 * sin(v * 6 + w * 5) * v, y - v * l, z - .012 + .034 * sin(v * PI * .8) - .03 * v * v], v => { const k = pow(sin(PI * mix(.02, 1, v)), .75) * r; return [k, k * .72]; }, [0, 0, 1], { ...whisker, soft: .5 });
      if (beard === 'braid') { S.rope(8, 18, v => [.004 * sin(v * 22), 1.235 - v * .27, .198 + .04 * sin(v * 2.2)], (v, a) => { const k = (.052 - .016 * v) * (.95 + .2 * abs(sin(v * 5 * PI + (cos(a) > 0 ? 0 : 1.57)))) * smooth(1.03, .93, v); return [k, k * .85]; }, [0, 0, 1], { ...whisker, reg: R.plait, uv: (u, v) => [v, u === 1 ? 0 : u < .5 ? u * 2 : 2 - u * 2] });
        G.rope(10, 4, v => [0, 1.0 - v * .034, .236], v => { const k = .042 + .006 * sin(v * PI); return [k, k * .9]; }, [0, 0, 1], { reg: R.gold, on: hairOn });
        S.rope(6, 4, v => [0, .975 - v * .07, .236 + .006 * v], v => { const k = .03 * sin(PI * mix(.25, 1, v)); return [k, k]; }, [0, 0, 1], whisker); }
    }
    for (const s of [1, -1]) for (const [k, dy, dz, w] of [[1, 0, 0, 1], [.72, -.012, -.004, .8]]) S.rope(6, 8, v => { const x = .004 + v * .118 * k, y = -.056 + dy + .012 * sin(v * 3.4) - .045 * v * v + .03 * smooth(.75, 1, v) * k; return [s * x, FACE[1] + y, .186 + dz - .055 * v * v * 1.25]; }, (v, a) => { const q = pow(sin(PI * mix(.16, 1, v)), .62) * w * (1 + .07 * sin(a * 4 + v * 5)); return [.0265 * q, .022 * q]; }, [0, 0, 1], { reg: R.hair, on: on('head'), tint: hair.map(x => x * 1.22), ao: false, dark: (u, v) => .9 + .14 * smooth(0, .3, v), tufts: k === 1 ? wool(12, .024, .006, [s, -.6, .1], 2.4) : null });
  } else for (const s of [1, -1]) { // two braids over the shoulders, with ribbons
    const L = s > 0 ? 'L' : 'R', T = [[0, .135, 1.42, -.03], [.14, .172, 1.36, .055], [.28, .172, 1.29, .165], [.55, .165, 1.12, .25], [.8, .155, .95, .262], [1, .15, .84, .27]], at = v => [s * row(T, v, 1), row(T, v, 2), row(T, v, 3)], hang = (x, y) => { const a = smooth(1.36, 1.26, y), b = smooth(1.16, 1.04, y); return [[B.head, (1 - a) * .6], [B.chest, (1 - a) * .4], [B['braid' + L], a * (1 - b)], [B['braid' + L + '2'], a * b]]; };
    S.rope(7, 24, at, (v, a) => { const k = (.043 - .011 * v) * (.88 + .2 * abs(sin(v * 10 * PI + (cos(a) > 0 ? 0 : PI / 2)))) * smooth(1.04, .96, v) * smooth(-.03, .06, v); return [k * 1.06, k * .8]; }, [0, .2, 1], { reg: R.plait, uv: (u, v) => { const q = u * 2 % 1, k = v * 2; return [k > 1 ? 2 - k : k, u === 1 ? 0 : u < .5 ? q : 1 - q]; }, tint: hair, on: hang });
    const e = at(.93); S.ball(8, 5, e, [.036, .022, .034], { reg: R.plain, tint: linear('#c4182a'), on: hang }); for (const q of [1, -1]) S.ball(7, 5, [e[0] + q * .042, e[1] + .006, e[2] + .016], [.036, .024, .012], { reg: R.plain, tint: linear('#d42030'), on: hang });
    S.rope(6, 4, v => [e[0], e[1] - .02 - v * .075, e[2]], v => { const k = .026 * sin(PI * mix(.3, 1, v)); return [k, k]; }, [0, 0, 1], { reg: R.hair, tint: hair, on: hang });
  }

  // --- hats
  const hatOn = (x, y) => { const k = smooth(1.66, 1.8, y); return [[B.head, 1 - k], [B.hat, k]]; }, head = on('head');
  const tilt = (y, z) => y + (z) * .09; // every hat sits a little back
  const band = (y, rx, rz, w, h, tint, n, reg = R.fur, o = {}) => S.sheet(24, 6, (u, v) => { const a = u * TAU, q = v * TAU, k = ringLump(q, u, reg === R.fur ? .06 : 0), x = sin(a) * (rx + cos(q) * w * k), z = cos(a) * (rz + cos(q) * w * k); return [x, tilt(y + sin(q) * h * k, z), z]; }, { ring: true, soft: .5, reg, rep: 8, repV: 2, tint, on: head, tufts: n ? wool(n) : null, ...o });
  if (cfg.hat === 'classic') {
    const T = [[0, .178, 1.625], [.3, .189, 1.69], [.56, .166, 1.758], [.8, .105, 1.807], [1, 0, 1.828]];
    S.sheet(22, 7, (u, v) => { const a = u * TAU, r = row(T, v, 1) * (1 + .018 * sin(a * 4 + 1) * bell(v - .5, .3)), z = cos(a) * r * 1.03; return [sin(a) * r, tilt(row(T, v, 2), z), z - .006 * v]; }, { reg: R.hat, uv: (u, v) => [u, 1 - v], on: hatOn, dark: (u, v) => 1 - .4 * bell(v - .06, .1) });
    band(1.622, .168, .176, .044, .054, fur, 120);
  } else if (cfg.hat === 'fur') { // cho'girma, the shaggy sheepskin hat of Khorezm
    const T = [[0, .15, 1.572], [.08, .19, 1.565], [.3, .214, 1.63], [.6, .212, 1.73], [.84, .15, 1.795], [1, 0, 1.805]], c = cfg.hair === 'black' || cfg.hair === 'brown' ? linear('#efe6d6') : linear('#4a3328');
    S.sheet(32, 8, (u, v) => { const a = u * TAU, r = row(T, v, 1) * (1 + .035 * sin(a * 7 + v * 9) * sin(v * 14 + a)), z = cos(a) * r; return [sin(a) * r, tilt(row(T, v, 2), z), z]; }, { reg: R.fur, rep: 8, repV: 4, tint: c, on: head, tufts: wool(260, .034, .013, [0, -.9, 0], 1.3) });
  } else if (cfg.hat === 'doppi') { // four corners, stands up a little
    const T = [[0, .163, 1.6], [.1, .172, 1.603], [.45, .168, 1.7], [.52, .16, 1.714], [1, 0, 1.752]];
    S.sheet(32, 9, (u, v) => { const a = u * TAU, q = abs(sin(a * 2)), four = 1 + .055 * (q - .35) * smooth(.1, .45, v), r = row(T, v, 1) * four, ridge = .014 * pow(q, 6) * smooth(.45, .7, v) * smooth(1, .8, v), z = cos(a) * r * 1.03; return [sin(a) * r, tilt(row(T, v, 2) + ridge, z), z]; }, { reg: R.hat, uv: (u, v) => [u, 1 - (v < .5 ? v * .92 : .46 + (v - .5) * 1.08)], on: head });
  } else if (cfg.hat === 'knit') {
    const T = [[0, .176, 1.6], [.3, .19, 1.68], [.58, .17, 1.75], [.8, .11, 1.79], [1, 0, 1.804]];
    S.sheet(26, 8, (u, v) => { const a = u * TAU, r = row(T, v, 1) * (1 + .012 * cos(a * 13)), z = cos(a) * r * 1.03; return [sin(a) * r, tilt(row(T, v, 2), z), z - .01 * v]; }, { reg: R.hat, uv: (u, v) => [u * .98, 1 - v], on: hatOn });
    S.sheet(40, 4, (u, v) => { const a = u * TAU, q = v * TAU, k = 1 + .16 * cos(a * 20), x = (.172 + cos(q) * .026 * k), z = cos(a) * (x + .008); return [sin(a) * x, tilt(1.618 + sin(q) * .044, z), z]; }, { ring: true, reg: R.hat, uv: (u, v) => [u * .98, .42 + .06 * sin(v * TAU)], on: head, dark: (u) => .82 + .18 * cos(u * TAU * 20) });
    S.ball(12, 8, [0, 1.842, -.014], [.058, .055, .058], { reg: R.fur, rep: 3, repV: 2, tint: fur, on: on('hat'), tufts: wool(170, .034, .012, [0, 0, 0], 0) });
  } else { // the crown: a pointed arch of cloth with gold, pearls and stones, over a soft cap
    const T = [[0, .172, 1.6], [.4, .176, 1.68], [.75, .11, 1.735], [1, 0, 1.75]];
    S.sheet(22, 6, (u, v) => { const a = u * TAU, r = row(T, v, 1), z = cos(a) * r * 1.02; return [sin(a) * r, tilt(row(T, v, 2), z) - .005, z]; }, { reg: R.hat, uv: (u, v) => [u, 1 - v], on: head });
    const height = a => .05 + .17 * pow(cos(min(1, abs(a) / 1.75) * PI / 2), 1.15) + .02 * bell(a, .16), plate = (a, h, d) => { const lean = h * .14, r = .181 + lean * .5 + d; return [sin(a) * r * 1.0, 1.6 + h + cos(a) * .017, cos(a) * r * 1.04]; };
    S.sheet(24, 3, (u, v) => plate(mix(-1.75, 1.75, u), v * height(mix(-1.75, 1.75, u)), .006 + .004 * sin(v * PI)), { wrap: false, reg: R.cap, uv: (u, v) => [u, 1 - v], on: head, ao: false });
    S.sheet(24, 1, (u, v) => plate(mix(-1.75, 1.75, u), v * height(mix(-1.75, 1.75, u)), -.008), { wrap: false, reg: R.plain, tint: linear(cloth).map(x => x * .6), on: head, out: 1 });
    G.rope(5, 24, v => { const a = mix(-1.75, 1.75, v); return plate(a, height(a), 0); }, () => [.0105, .0105], [0, 1, .01], { reg: R.gold, repV: 4, on: head, ao: false });
    for (let i = 0; i < 9; i++) { const a = (i - 4) * .33, p = plate(a, height(a) * .5, .013), big = i === 4 ? 1.7 : 1; G.ball(6, 4, p, [.0125 * big, .016 * big, .011], { reg: R.plain, tint: linear(['#c8102e', '#1666c8', '#0f9d58'][abs(i - 4) % 3]), on: head, ao: false }); }
    for (let i = 0; i < 15; i++) { const a = (i - 7) * .235, p = plate(a, height(a) + .014, .002); G.ball(5, 3, p, [.0115, .0115, .0115], { reg: R.plain, tint: linear('#fff8ec'), on: head, ao: false }); }
    band(1.603, .171, .18, .026, .03, fur, 60);
  }

  // --- one thing more
  if (cfg.extra === 'glasses') {
    const gold = { reg: R.gold, on: head, ao: false }, z = .182, rim = { ...gold, ring: true };
    for (const s of [1, -1]) { G.sheet(20, 5, (u, v) => { const a = u * TAU, q = v * TAU, r = .047 + cos(q) * .0048; return [s * .0625 + sin(a) * r, 1.508 + cos(a) * r * .95, z - .1 * abs(sin(a) * r * s + .0) * (sin(a) * s > 0 ? .55 : -.02) + sin(q) * .0048]; }, rim); G.rope(5, 5, v => [s * mix(.108, .163, smooth(0, .4, v)), 1.514 + .004 * v, mix(z - .012, -.01, v)], () => [.0042, .0042], [0, 1, 0], gold); }
    G.rope(5, 5, v => [mix(-.017, .017, v), 1.512 + .009 * sin(v * PI), z + .006 * sin(v * PI)], () => [.0045, .0045], [0, 1, .1], gold);
  } else if (cfg.extra === 'scarf') {
    const at = v => { const a = v * TAU, k = 1 + .02 * sin(a * 3); return [sin(a) * .2 * k * (girl ? .92 : 1), 1.352 + .012 * sin(a * 2) - .03 * cos(a), cos(a) * .185 * k + .012]; }, ch = (x, y) => [[B.chest, 1]];
    S.rope(8, 30, at, (v, a) => { const k = 1 + .05 * sin(a * 3 + v * 31); return [.058 * k, .046 * k]; }, v => { const p = at(v); return [p[0], .06, p[2]]; }, { reg: R.scarf, uv: (u, v) => [1 - abs((v * 5) % 2 - 1), 1 - abs(u * 2 - 1)], on: ch });
    S.sheet(12, 9, (u, v) => { const q = u * TAU, y = mix(1.35, .985, v), a = -.62 + .06 * v, p = torsoAt(a, max(.99, y), .055 + .035 * smooth(.35, 0, v)), w = .05 + .008 * v; return [p[0] + cos(q) * w * cos(a), y, p[2] + sin(q) * .015 - cos(q) * w * sin(a)]; }, { reg: R.scarf, uv: (u, v) => [v, 1 - abs(u * 2 - 1)], on: (x, y) => y < 1.05 ? [[B.chest, .6], [B.spine, .4]] : [[B.chest, 1]] });
    for (let i = 0; i < 6; i++) { const p = torsoAt(-.68 + i * .04 - .02, .99, .055); S.rope(4, 2, v => [p[0] + .001, .988 - v * .05, p[2]], v => [.007 * (1 - v * .4), .007 * (1 - v * .4)], [0, 0, 1], { reg: R.plain, tint: linear(cfg.coat === 'emerald' || cfg.coat === 'gold' ? '#fff4e0' : '#f0b040'), on: ch }); }
  } else if (cfg.extra === 'sack') {
    const s0 = on('sack'), T = [[0, 0], [.04, .1], [.2, .175], [.45, .195], [.7, .15], [.84, .065], [.9, .055], [1, .085]];
    S.rope(14, 11, v => [-.02 - .1 * smooth(.55, 1, v), mix(.83, 1.42, v), -.345 + .06 * smooth(.6, .95, v)], (v, a) => { const r = row(T, v, 1), f = 1 + .05 * sin(a * 7 + 2) * smooth(.5, .85, v) + .04 * sin(a * 3 + v * 7); return [r * f, r * (sin(a) > 0 ? .5 : .8) * f]; } /* it lies on his back: flat on that side */, [0, 0, 1], { reg: R.sack, uv: (u, v) => [1 - abs(u * 2 - 1), 1 - v], on: s0 });
    G.rope(6, 14, v => { const a = v * TAU; return [-.12 + sin(a) * .066, 1.342, -.287 + cos(a) * .056]; }, () => [.013, .013], [0, 1, 0], { reg: R.gold, on: s0 });
    const strap = [[0, -.12, 1.345, -.25], [.25, -.17, 1.425, -.13], [.45, -.185, 1.375, .06], [.65, -.125, 1.22, .262], [.85, .03, 1.06, .318], [1, .15, .96, .262]]; S.rope(5, 14, v => [row(strap, v, 1), row(strap, v, 2), row(strap, v, 3)], () => [.024, .01], v => { const x = row(strap, v, 1), z = row(strap, v, 3); return [x * .6, .5 * smooth(.6, .2, v), z + .02]; }, { reg: R.leather, repV: 4, tint: linear('#ffe0b0'), on: (x, y) => body(x, y) });
  } else if (cfg.extra === 'star') {
    const p = torsoAt(.7, 1.11, .012), n = unit([sin(.7), .02, cos(.7)]), sx = unit(cross([0, 1, 0], n)), sy = cross(n, sx);
    G.sheet(10, 3, (u, v) => { const k = u * 10 + .5 | 0, a = k / 10 * TAU, r = (v > .9 ? 0 : k % 2 ? .024 : .056), h = v < .1 ? -.004 : v < .5 ? .004 : .02, x = sin(a) * r, y = cos(a) * r; return [p[0] + sx[0] * x + sy[0] * y + n[0] * h, p[1] + sx[1] * x + sy[1] * y + n[1] * h, p[2] + sx[2] * x + sy[2] * y + n[2] * h]; }, { reg: R.plain, tint: (u) => linear((u * 10 + .5 | 0) % 2 ? '#d08a1e' : '#ffd763'), on: body, out: 1, ao: false });
    G.ball(8, 5, along(p, n, .018), [.013, .013, .013], { reg: R.plain, tint: linear('#d01c2c'), on: body, ao: false });
  }
  // the letter he may hold: it has no size until its bone grows
  { const p = BONES[B.prop][2]; for (const [d, flip] of [[.004, 1], [-.004, -1]]) S.sheet(4, 2, (u, v) => [p[0] + (u - .5) * .27 * flip, p[1] + (.5 - v) * .185, p[2] + d + .01 * sin(u * PI) * flip], { wrap: false, reg: R.letter, on: on('prop'), out: 1, ao: false }); }
  return [S, G];
}
/** The line of the shawl collar: v 0..1 from the belt, up his left side, round the neck, down his right side. */
function collarPoint(v, torsoAt) {
  const s = v < .5 ? 1 : -1, t = (v < .5 ? v : 1 - v) * 2; // 0 belt .. 1 middle of the back
  const a = row([[0, .06], [.3, .3], [.52, .72], [.68, 1.45], [.84, 2.35], [1, PI]], t, 1), y = row([[0, .945], [.3, 1.13], [.52, 1.245], [.68, 1.308], [.84, 1.318], [1, 1.315]], t, 1), p = torsoAt(a, y, .016 + .014 * smooth(.5, .8, t) + .03 * bell(a - 1.5, .55));
  return [s * p[0], p[1] + .012 * smooth(.6, 1, t) + .012 * bell(a - 1.5, .6), p[2]];
}

// ---------------------------------------------------------------- how he moves
// A pose is a list of numbers. Every state writes a whole pose, the poses are mixed by weight, and hands and feet are reached for (two-bone reach), so any mix stays a possible one.
let _n = 0; const ch = () => _n++, ch3 = () => (_n += 3) - 3;
const HIPS = ch3(), HR = ch3(), SR = ch3(), CR = ch3(), NR = ch3(), LH = ch3(), RH = ch3(), LE = ch3(), RE = ch3(), LW = ch3(), RW = ch3(), LF = ch3(), RF = ch3(), LFP = ch(), RFP = ch(), LFY = ch(), RFY = ch(), BROW = ch(), LID = ch(), FREE = ch(), PROP = ch(), SPREAD = ch(), HOP = ch(), SPLAY = ch(), LG = ch3(), LN = ch3(), RG = ch3(), RN = ch3(), N = _n; // the last four: a mitten that holds on: where the fingers point, where the palm looks (0 = a loose hand)
const set3 = (p, i, x, y, z) => { p[i] = x; p[i + 1] = y; p[i + 2] = z; };
const FOOT_X = .115, STAND = new Float32Array(N);
set3(STAND, LH, .415, .868, .075); set3(STAND, RH, -.415, .868, .075); set3(STAND, LE, .5, -.2, -1); set3(STAND, RE, -.5, -.2, -1); set3(STAND, LW, 0, 0, -.12); set3(STAND, RW, 0, 0, .12);
set3(STAND, LF, FOOT_X, ANKLE, 0); set3(STAND, RF, -FOOT_X, ANKLE, 0); STAND[LFY] = .24; STAND[RFY] = -.24;

/** Steps: the foot on the floor goes back exactly as fast as he goes forward, so it never slides. */
const stepLength = v => .46 + .24 * sat(v / 8);
function pace(v) { const s = stepLength(v), f = 6.2 * v / (v + 5.2) + .15; return min(f, .58 * v / s + .02) || .3; }
const footOut = [0, 0, 0], roll = a => (a > 0 ? .16 : -.06) * (1 - cos(a)) + ANKLE * sin(a); // the ankle goes over the toe (or the heel) that stands still
function stepping(phase, v) { // -> z, y, pitch of one foot
  const s = stepLength(v), f = pace(v), duty = min(.6, s * f / max(.2, v)), ph = phase - Math.floor(phase), front = s * .44, fast = sat(v / 12);
  if (ph < duty) { const q = ph / duty, z = front - s * q, heel = smooth(.45, 1, q) * mix(.55, .8, fast), toe = -.22 * (1 - smooth(0, .22, q)), a = heel + toe; footOut[0] = z + roll(a); footOut[2] = a; footOut[1] = ANKLE * cos(a) + (a > 0 ? .16 : -.06) * sin(a); }
  else { const q = (ph - duty) / (1 - duty), e = q * q * (3 - 2 * q), end = mix(.55, .8, fast), back = ANKLE * cos(end) + .16 * sin(end), up = mix(.07, .24, fast); footOut[0] = mix(front - s + roll(end), front + roll(-.22), mix(q, e, .7)); footOut[1] = mix(back, ANKLE * cos(-.22) - .06 * sin(-.22), smooth(0, .8, q)) + up * pow(sin(PI * min(1, q * 1.02)), 1.1); footOut[2] = q < .35 ? mix(end, 1.15 * mix(.6, 1, fast), smooth(0, .35, q)) : mix(1.15 * mix(.6, 1, fast), -.22, smooth(.35, .95, q)); }
  return footOut;
}

const WRITE = { // (pose, me)
  idle(p, m) {
    const t = m.time, br = sin(t * 1.9), sway = sin(t * .62) * .013;
    p[HIPS] = sway; p[HIPS + 1] = -.006 + .004 * br; p[HR + 2] = -sway * 1.6; p[SR] = .02 + .012 * br; p[CR] = -.02 - .02 * br; p[CR + 2] = sway * 2; p[CR + 1] = m.lookY * .16;
    p[NR] = m.lookX * .7; p[NR + 1] = m.lookY * .7; p[NR + 2] = -m.lookY * .1; p[LH + 1] += .008 * br; p[RH + 1] += .008 * br; p[LH + 2] += .014 * sin(t * .8); p[RH + 2] += .014 * sin(t * .8 + 2); p[SPREAD] = .01 * br;
  },
  run(p, m) {
    const v = max(.4, m.pace), a = m.phase * TAU, fast = sat(v / 14), s = sin(a), c2 = cos(a * 2 + .5);
    let f = stepping(m.phase, v); set3(p, LF, mix(FOOT_X, .085, fast), f[1], f[0]); p[LFP] = f[2]; f = stepping(m.phase + .5, v); set3(p, RF, -mix(FOOT_X, .085, fast), f[1], f[0]); p[RFP] = f[2]; p[LFY] = .12; p[RFY] = -.12;
    p[HIPS + 1] = -.045 - .035 * fast + (.018 + .035 * fast) * c2; p[HIPS] = .012 * cos(a) * (1 - fast * .6); p[HIPS + 2] = .02 * fast;
    p[HR] = .06 + .2 * fast; p[HR + 1] = -.12 * s * (1 + fast); p[HR + 2] = .035 * cos(a); p[SR] = .04 + .06 * fast; p[CR] = .02 + .05 * fast; p[CR + 1] = .24 * s * (.7 + fast * .5); p[CR + 2] = -.03 * cos(a);
    p[NR] = -.08 - .22 * fast + .03 * c2; p[NR + 1] = -.1 * s;
    const sw = .15 + .13 * fast; // the left arm goes with the right leg
    const l = -cos(a + .2), r = -l; set3(p, LH, .4 - .05 * l * fast, .9 + .12 * fast + .07 * fast * l, .1 + sw * l + .06 * fast); set3(p, RH, -.4 + .05 * r * fast, .9 + .12 * fast + .07 * fast * r, .1 + sw * r + .06 * fast);
    p[LW] = -.25 * fast; p[RW] = -.25 * fast; p[BROW] = .3 * fast; set3(p, LE, .75, .1, -1); set3(p, RE, -.75, .1, -1);
  },
  jump(p, m) {
    const q = smooth(0, .22, m.since); p[HR] = -.02; p[SR] = -.05; p[CR] = -.1; p[NR] = -.24; set3(p, LH, .47, mix(1.0, 1.33, q), .16); set3(p, RH, -.47, mix(1.0, 1.36, q), .16); set3(p, LE, .5, -.6, -.8); set3(p, RE, -.5, -.6, -.8);
    set3(p, LF, .12, mix(.12, .4, q), .15 * q); p[LFP] = .35 * q; set3(p, RF, -.11, mix(.12, .2, q), -.15 * q); p[RFP] = .95 * q; p[BROW] = .8; p[LW + 2] = .3; p[RW + 2] = -.3;
  },
  fall(p, m) {
    const t = m.time * 9; p[HR] = .05; p[SR] = .08; p[CR] = .02; p[NR] = .18; set3(p, LH, .5, 1.46 + .04 * sin(t), .06 + .05 * cos(t)); set3(p, RH, -.5, 1.46 + .04 * cos(t), .06 + .05 * sin(t)); set3(p, LE, .3, -1, -.4); set3(p, RE, -.3, -1, -.4); p[LW + 2] = .45; p[RW + 2] = -.45;
    set3(p, LF, .15, .2 + .035 * sin(t * .8), .07 + .06 * cos(t * .8)); set3(p, RF, -.15, .2 - .035 * sin(t * .8), -.03 - .06 * cos(t * .8)); p[LFP] = .5; p[RFP] = .65; p[BROW] = 1; p[LID] = -.12; p[SPREAD] = .2;
  },
  hang(p, m) { // the mittens lie over the branch or on the edge; along it they take turns, and the one that holds stays where it is
    const w = m.swing, t = m.time, h = m.hold, go = m.going, d = m.dir; p[FREE] = 1;
    for (let i = 0; i < 2; i++) {
      const s = i ? -1 : 1, H = i ? RH : LH, ph = m.along + i * .5, q = ph - Math.floor(ph), rest = q < .6, x = go * .17 * (rest ? 1 - q / .3 : -1 + 2 * smooth(.6, 1, q)), up = rest ? 0 : go * .1 * sin(PI * (q - .6) / .4), a = x * d;
      set3(p, H, s * m.wide + a * (1 - m.under), h.y - h.up - h.ny * up, h.z - h.on - h.nz * up + a * m.under); set3(p, i ? RG : LG, -s * .1, h.dy, h.dz); set3(p, i ? RN : LN, -s * m.bar * m.under, h.ny, h.nz); set3(p, i ? RE : LE, s, -.6, -.5);
    }
    p[HIPS + 1] = .03; p[HR] = -.06 - w * .5; p[HR + 2] = .03 * sin(t * 1.3) + .07 * go * sin(m.along * TAU); p[HIPS + 2] = -.02 + w * .1; p[CR] = -.06; p[NR] = -.3; p[NR + 1] = mix(m.lookY * .3 + .3 * sin(t * .5), d * .5 * (1 - m.under), go);
    set3(p, LF, .09 + .012 * sin(t * 1.3), .155, -.02 + w * .5 + .05 * sin(t * 2.1)); set3(p, RF, -.09 + .012 * sin(t * 1.3), .125, -.02 + w * .5 - .05 * sin(t * 2.1)); p[LFP] = .65; p[RFP] = .75; p[BROW] = .5;
  },
  climb(p, m) {
    const q = sat(m.since / .36), up = smooth(0, .7, q), mid = sin(PI * q), end = smooth(.72, 1, q); p[FREE] = 1 - end;
    set3(p, LH, mix(mix(.235, .33, up), .415, end), mix(mix(m.hold.y - m.hold.up, .72, up), .868, end), mix(mix(m.hold.z - m.hold.on, .24, up), .075, end)); set3(p, RH, -p[LH], p[LH + 1], p[LH + 2]); set3(p, LE, 1, .3 * up, -.5); set3(p, RE, -1, .3 * up, -.5); const on = 1 - smooth(.6, .85, q); for (let i = 0; i < 2; i++) { set3(p, i ? RG : LG, 0, .25 * on * (1 - up), on); set3(p, i ? RN : LN, 0, -on, .25 * on * (1 - up)); } // the palms stay on the edge
    p[HIPS + 1] = -.2 * smooth(.3, .62, q) * (1 - end); p[HR] = .36 * mid; p[SR] = .18 * mid; p[CR] = .1 * mid; p[NR] = -.4 * mid;
    const kL = smooth(.2, .5, q) * (1 - smooth(.62, .85, q)), kR = smooth(.42, .7, q) * (1 - smooth(.78, 1, q)); set3(p, LF, .13, ANKLE + .34 * kL, .17 * kL); set3(p, RF, -.13, ANKLE + .26 * kR, .12 * kR - .1 * (1 - up)); p[LFP] = .3 * kL; p[RFP] = .5 * (1 - up) + .3 * kR; p[BROW] = -.5 * mid; p[LID] = .25 * mid;
    if (m.wall > .003) { WALLED.set(STAND); overHand(WALLED, m); for (let i = 0; i < N; i++) p[i] += (WALLED[i] - p[i]) * m.wall; }
  },
  cling(p, m) { // on a toy that swings (toys.js). Its middle is before him at (0, h.y, h.z)
    const h = m.toy, r = h.r, fast = sat(Math.hypot(h.kick, h.side) / 9), fore = max(-1, min(1, h.kick / 8)), aside = max(-1, min(1, h.side / 6)), br = .008 * sin(m.time * 2.1); p[FREE] = 1; p[BROW] = .45 + .6 * fast; p[LID] = -.08 * fast; p[SPREAD] = .04 + .1 * fast;
    if (h.type === 2) { // he stands on top, a little in his knees, both mittens on the thread
      const y = max(.66, min(1.26, h.knot - .14)), low = 1.26 - y, f = h.z; set3(p, LH, .1, y + .06, f - .06); set3(p, RH, -.1, y - .12, f - .06); set3(p, LG, -.9, .35, .15); set3(p, RG, .9, .35, .15); set3(p, LN, 0, 0, 1); set3(p, RN, 0, 0, 1); set3(p, LE, 1, -.5, -.4); set3(p, RE, -1, -.5, -.4);
      for (let i = 0; i < 2; i++) { const s = i ? -1 : 1, F = i ? RF : LF; set3(p, F, s * h.fx[i], h.fy[i], h.fz[i]); p[i ? RFP : LFP] = h.ft[i]; p[i ? RFY : LFY] = .35 * s; } // see stand()
      p[HIPS + 1] = -.1 - .34 * low - .04 * fast + br; p[HIPS + 2] = -.05 - .12 * low - .05 * fore; p[HIPS] = -.05 * aside; p[HR] = .16 + .3 * low + .1 * fore; p[HR + 2] = .1 * aside; p[SR] = .1; p[CR] = .06; p[NR] = -.24 - .2 * low; p[NR + 1] = m.lookY * .5 + .3 * aside; return;
    }
    const thin = h.type === 1, back = -.05 * fore; // his legs come a little late
    for (let i = 0; i < 2; i++) {
      const s = i ? -1 : 1, a = h.a[i], q = h.q[i], up = h.up[i], n = 1 / (r + .05), S = sin(a), C = cos(a); set3(p, i ? RH : LH, s * q * S, h.y + up, h.z - q * C); if (thin) { set3(p, i ? RN : LN, -s * h.s[i], h.m[i], h.c[i]); set3(p, i ? RG : LG, s * h.c[i], .15, h.s[i]); } else { set3(p, i ? RN : LN, -s * q * S * n, -up * n, q * C * n); set3(p, i ? RG : LG, s * C, .55, S); } set3(p, i ? RE : LE, s, thin ? -.8 : -.5, -.45);
      const F = i ? RF : LF, P = i ? RFP : LFP, Y = i ? RFY : LFY, R = r + .09; // boots: on the glass, one on either side of the shaft, drawn up where it is short, see clasp()
      if (thin) { const tuck = sat((h.fy[i] - .34) / .3); set3(p, F, s * h.fx[i], h.fy[i] + br, h.fz[i]); p[P] = .5 - .25 * tuck; p[Y] = h.ft[i] * s; p[SPLAY] += .3 + .2 * tuck; }
      else { const big = sat((r - .9) / 1.1), x = mix(min(.36, r * .42), .25, big), y = mix(-.52, -.93, big) - .03 * s - .05 * fore, Q = R + .04 * big, z = h.z - sqrt(max(.05, Q * Q - x * x - y * y)); set3(p, F, s * x, h.y + y + br, z); p[P] = mix(.5, .25, big); p[Y] = .5 * s; p[SPLAY] += mix(.27, .1, big); } // round a small one, down along a big one
    }
    p[HIPS + 1] = br - .02 - (thin ? 0 : .04 * sat((r - .9) / 1.1)); p[HIPS + 2] = .03 + back; p[HIPS] = -.03 * aside; p[HR] = -.02 - .16 * fore * thin; p[HR + 2] = .09 * aside; p[SR] = .07; p[CR] = .05; p[NR] = -.12 - .1 * fore; p[NR + 1] = (thin ? .25 : .42) * h.look + m.lookY * .25; p[NR + 2] = -.1 * h.look;
  },
  frozen(p, m) { set3(p, LH, .47, .905, .01); set3(p, RH, -.47, .905, .01); p[LW + 2] = 0; p[RW + 2] = 0; p[LFY] = .1; p[RFY] = -.1; p[BROW] = .35; p[LID] = -.1; },
};
// Hand over hand up a wall that stands right before his chest (at WALL_Z, see feel()): m.grip counts the holds (one hand and the other foot at a time) and runs backwards on the way down.
// m.wide: half the distance of his hands, m.bend: 1 / radius of a round thing, m.soft: cloth, m.rope: thin enough for a fist. The palms lie on the surface, the fingers point up; in cloth they dig in, round a wire they close.
const WALLED = new Float32Array(N), WALL_Z = .41;
function overHand(p, m) {
  const a = m.grip * TAU, c = cos(a), s = sin(a), rest = .012 * sin(m.time * 1.9), foot = min(.17, m.wide * .75 + .02), deep = .035 * m.soft; p[FREE] = 1;
  for (let i = 0; i < 2; i++) {
    const k = i ? -1 : 1, off = max(0, -s * k), x = m.wide * mix(1, .35, m.rope) + .05 * off, e = min(.85, x * m.bend), back = m.bend ? (1 - sqrt(1 - e * e)) / m.bend : 0, w = 1 - .75 * off, n = sqrt(1 - e * e); // off: this hand is on its way to the next hold; back: the round thing gives way to the side
    set3(p, i ? RG : LG, k * mix(.1, -.9, m.rope) * w, mix(1, .4, m.rope) * w, (.55 * m.soft + .25 * m.rope) * w); set3(p, i ? RN : LN, -e * k * w, 0, n * w); set3(p, i ? RH : LH, k * x, 1.37 + (.3 - .06 * m.rope) * c * k, WALL_Z - .05 + back + deep - .11 * off); set3(p, i ? RE : LE, k, -.55, -.45);
    set3(p, i ? RF : LF, k * foot, .27 - .17 * c * k, .2 + deep + m.toes + (m.bend ? .5 * foot * foot * m.bend : 0) - .1 * max(0, s * k)); p[i ? RFP : LFP] = .12 + .5 * max(0, s * k); p[i ? RFY : LFY] = .35 * k * (1 - m.rope);
  }
  p[HIPS] = .035 * c; p[HIPS + 1] = -.03 + .02 * abs(s) + rest; p[HIPS + 2] = -.05; p[HR] = .1; p[HR + 2] = -.06 * c; p[SR] = .06; p[CR] = -.03; p[CR + 1] = -.16 * c; p[CR + 2] = .1 * c; p[NR] = -.42; p[NR + 1] = .12 * c + m.lookY * .35; p[NR + 2] = -.05 * c; p[BROW] = .45;
}
/** Where a mitten lies while he hangs, in the plane before him (y, z from his feet): over a branch, on an edge with the fingers on top, or against something over his head. up, on: so far the whole figure goes up and forward for it, for his arms are short. */
const HANG = 1.9, ARM_LONG = 1.12;
function holdOn(m) {
  const h = m.hold, r = m.top, f = m.edge ? 1.45 : .95, side = m.side; let y, z;
  if (m.under > .5) { const b = m.bar; y = HANG - .06 + .06 * b; z = .05 * (1 - b); h.dy = b; h.dz = 1 - b; h.ny = 1 - b; h.nz = 0; } // under a board: flat hands; under a bar (a wire): the palms on both sides of it
  else if (m.edge) { y = HANG + r; z = side + .05; h.dy = .1; h.dz = .995; h.ny = -.995; h.nz = .1; }
  else { y = HANG + r * cos(f); z = side - r * sin(f); h.dy = sin(f); h.dz = cos(f); h.ny = -cos(f); h.nz = sin(f); }
  h.y = y - h.dy * .11 - h.ny * .045; h.z = z - h.dz * .11 - h.nz * .045; h.on = m.under > .5 ? 0 : m.edge ? .1 : 0; const l = (UPPER + FORE) * ARM_LONG * .97, d = min(l * .9, h.z - h.on); h.up = h.y - sqrt(l * l - d * d) - 1.335;
}
/** How far round a toy his arms come. H: hold of toys.js, t: the toy */
function embrace(h, H, t) {
  h.of = t; h.at = H.h1; h.type = H.type; h.r = H.r; h.z = H.ahead; h.y = H.mid; h.knot = -H.high; h.low = H.low; h.near = 0; const l = (UPPER + FORE) * ARM_LONG * .95, R = H.r + .05; if (H.type === 1) return clasp(h, t, l); if (H.type === 2) return stand(h, t);
  for (let i = 0; i < 2; i++) { const up = H.type ? i ? .16 : .36 : min(.27, R * .3), q = H.type ? R : sqrt(R * R - up * up); let a = 2.3; for (; a > .12; a -= .04) { const x = q * sin(a) - SHOULDER[0], y = h.y + up - SHOULDER[1], z = h.z - q * cos(a) - SHOULDER[2] - .03; if (x * x + y * y + z * z < l * l) break; } h.a[i] = a; h.up[i] = up; h.q[i] = q; }
}
/** What is no ball he holds by its drawn outline (girth() of toys.js), looked up once when he takes hold: so near that his coat lies on it (h.near: in the picture only), the palms on it, a boot on either side. */
const FRONT = [.85, .3, 1.05, .31, 1.25, .28, 1.45, .27, 1.65, .27]; // height, and how far he stands out there
function clasp(h, t, l) {
  const c = cos(h.at), n = sin(h.at), thick = (y, x = 0, z = -1) => { if (!t.girth) return h.r; const a = Math.atan2(x * c + z * n, z * c - x * n); return max(t.girth(h.knot - y + .05, a), t.girth(h.knot - y - .05, a)); };
  let d = .2, wide = 0, end = .3; for (let k = 0; k < 10; k += 2) d = max(d, thick(FRONT[k]) + FRONT[k + 1] - .03); h.near = h.z - d; h.z = d; for (let y = 1; y < 1.5; y += .1) wide = max(wide, thick(y, 1, 0)); while (end < .62 && thick(end) < .1) end += .04; // end: its lower end over his feet
  for (let i = 0; i < 2; i++) {
    const s = i ? -1 : 1; let up = i ? .16 : .36; while (up > -.1 && thick(h.y + up, s, 0) < .8 * wide) up -= .04; // not over its shoulder
    let y = h.y + up, a = 2.3, q = 0, r = 0; const m = max(-1, min(1, (thick(y + .1, s, 0) - thick(y - .1, s, 0)) * 5)), off = .07 * sqrt(1 + m * m);
    for (; a > .12; a -= .04) { r = max(thick(y, s * sin(a), -cos(a)), t.flat < .5 ? thick(y, s * sin(a + .5), -cos(a + .5)) : 0); q = r + off; const X = q * sin(a) - SHOULDER[0], Y = y - SHOULDER[1], Z = h.z - q * cos(a) - SHOULDER[2] - .03; if (X * X + Y * Y + Z * Z < l * l) break; }
    const b = a + Math.asin(max(0, min(.9, (q * q + .0196 - (r + .03) ** 2) / (.28 * q)))); h.a[i] = a; h.up[i] = up; h.q[i] = q; h.s[i] = sin(b); h.c[i] = cos(b); h.m[i] = m; // the fingers bend in to it
    y = max(i ? .34 : .44, end + (i ? .04 : .12)); let turn = 0; for (a = 1.35; a > .1; a -= .05) { turn = min(.8, PI / 2 - a); q = thick(y - .04, s * sin(a), -cos(a)) + .085 + .15 * max(0, cos(turn + a)); const X = q * sin(a) - HIP[0], Y = y - .7, Z = h.z - q * cos(a); if (X * X + Y * Y + Z * Z < .36) break; }
    h.fx[i] = q * sin(a); h.fy[i] = y; h.fz[i] = h.z - q * cos(a); h.ft[i] = turn;
  }
}
/** On top of a ball: beside its cap; on a big one he has one boot up on it. */
function stand(h, t) {
  const r = h.r, f = h.z; let top = 0, rim = 0; if (t.girth) for (let d = h.knot - .6; d < h.knot + .1; d += .03) { const g = t.girth(d); if (g > .3) { top ||= d; rim = max(rim, g); } }
  for (let i = 0; i < 2; i++) { const on = !i && rim > .52, x = on ? .1 : top ? .24 : .17, z = on ? f - .24 : top ? max(-.2, f - rim - .2) + (i ? 0 : .06) : i ? -.06 : .1, up = sqrt(max(.01, r * r - x * x - (z - f) * (z - f))); h.fx[i] = x; h.fy[i] = ANKLE + (on ? min(.4, h.knot - top) + .03 : up - sqrt(max(.01, r * r - f * f))); h.fz[i] = z; h.ft[i] = on ? 0 : -Math.atan2(f - z, up); }
}
const LENGTH = { wave: 2.3, hide: 2.7, find: 3, cheer: 2.6, hush: 2.6 };
const hopping = (t, from, every, n) => { const q = (t - from) / every, k = q - Math.floor(q); return q < 0 || q >= n ? 0 : 4 * k * (1 - k); };
const crouching = (t, from, every, n) => { const q = (t - from) / every, k = q - Math.floor(q), d = min(k, 1 - k); return q < -.18 || q >= n + .25 ? 0 : bell(q < 0 ? q : q > n ? q - n : d, .13); };
const EMOTE = {
  wave(p, m, t) {
    const up = smooth(0, .3, t) * (1 - smooth(1.95, 2.3, t)), w = sin(t * 13) * up; set3(p, RH, mix(-.415, -.46, up) - .07 * w, mix(.868, 1.56, up), mix(.075, .14, up)); set3(p, RE, -.8, -1, -.3); p[RW + 2] = mix(.12, -.35 - w * .45, up); p[RW] = -.2 * up;
    set3(p, LH, mix(.415, .33, up), mix(.868, .98, up), mix(.075, .08, up)); set3(p, LE, 1, 0, -.6); p[HIPS] = .025 * up; p[HR + 2] = -.05 * up; p[CR + 2] = .1 * up + w * .02; p[NR + 2] = .13 * up; p[NR] = -.08 * up; p[BROW] = .9 * up; p[LID] = .12 * up; p[HIPS + 1] = .012 * abs(sin(t * 6.5)) * up;
  },
  hide(p, m, t) {
    const d = smooth(0, .45, t) * (1 - smooth(2.2, 2.65, t)), look = smooth(.35, .55, t) * (1 - smooth(.8, .95, t)) - smooth(.75, .95, t) * (1 - smooth(1.12, 1.3, t)), put = smooth(1.05, 1.5, t), pat = sat((t - 1.5) * 4) * (1 - smooth(2.05, 2.2, t)) * abs(sin((t - 1.5) * 9));
    p[HIPS + 1] = -.315 * d; p[HIPS + 2] = -.03 * d; p[HR] = .1 * d; p[SR] = (.12 + .16 * put) * d; p[CR] = (.08 + .2 * put) * d; p[NR] = (.12 + .1 * put) * d; p[NR + 1] = look * .75 * d;
    set3(p, LF, .13, ANKLE, .2 * d); p[LFP] = 0; set3(p, RF, -.12, mix(ANKLE, .15, d), -.27 * d); p[RFP] = 1.15 * d; p[RFY] = -.1; // one knee on the floor
    p[FREE] = d; const hy = mix(.86, .3, put) + .06 * pat, hz = mix(.32, .47, put); set3(p, LH, mix(.415, .13, d), mix(.868, hy, d), mix(.075, hz, d)); set3(p, RH, mix(-.415, -.13, d), mix(.868, hy, d), mix(.075, hz, d)); set3(p, LE, .9, .1, -.5); set3(p, RE, -.9, .1, -.5); p[LW] = -.5 * d; p[RW] = -.5 * d; p[LW + 2] = -.5 * d; p[RW + 2] = .5 * d;
    p[PROP] = smooth(.1, .3, t) * (1 - smooth(1.42, 1.56, t)); p[BROW] = .6 * d; p[LID] = .12 * d;
  },
  find(p, m, t) {
    const up = smooth(.05, .4, t) * (1 - smooth(2.6, 2.95, t)), h = hopping(t, .62, .42, 4) * .3, c = crouching(t, .62, .42, 4), w = sin(t * 15) * up; p[HOP] = h; p[HIPS + 1] = -.11 * c;
    set3(p, RH, mix(-.415, -.25, up) + .03 * w, mix(.868, 1.72, up), mix(.075, .16, up)); set3(p, RE, -1, -.4, -.4); p[RW] = -.25 * up; p[RW + 2] = mix(.12, -.5, up) + .12 * w; set3(p, LH, mix(.415, .47, up), mix(.868, 1.42 - .1 * c, up), mix(.075, .12, up)); set3(p, LE, .6, -.8, -.4); p[LW + 2] = .35 * up + .2 * w;
    const k = h / .3; p[LF + 1] = ANKLE + .1 * k; p[RF + 1] = ANKLE + .15 * k; p[RF + 2] = -.12 * k; p[LFP] = .5 * k; p[RFP] = .9 * k; p[CR] = -.08 * up + .1 * c; p[NR] = -.26 * up; p[NR + 1] = -.16 * up; p[NR + 2] = .08 * w; p[BROW] = 1.1 * up; p[LID] = .2 * up; p[PROP] = smooth(.1, .4, t) * (1 - smooth(2.7, 2.95, t)); p[SPREAD] = .12 * k;
  },
  cheer(p, m, t) {
    const up = smooth(0, .25, t) * (1 - smooth(2.2, 2.55, t)), h = hopping(t, .3, .46, 4) * .2, c = crouching(t, .3, .46, 4), s = sin(t * PI * 2 / .92) * up; p[HOP] = h; p[HIPS + 1] = -.09 * c; p[HIPS] = .02 * s; p[CR + 2] = -.12 * s; p[NR + 2] = .1 * s;
    set3(p, LH, mix(.415, .36, up), mix(.868, 1.68 - .16 * c, up), mix(.075, .1, up)); set3(p, RH, mix(-.415, -.36, up), mix(.868, 1.68 - .16 * c, up), mix(.075, .1, up)); set3(p, LE, 1, -.5, -.3); set3(p, RE, -1, -.5, -.3); p[LW + 2] = .25 * up; p[RW + 2] = -.25 * up;
    const k = h / .2; p[LF + 1] = ANKLE + .08 * k; p[RF + 1] = ANKLE + .08 * k; p[LF] = .115 + .05 * k; p[RF] = -.115 - .05 * k; p[LFP] = .6 * k; p[RFP] = .6 * k; p[NR] = -.14 * up; p[BROW] = 1 * up; p[LID] = .22 * up; p[SPREAD] = .1 * k;
  },
};
EMOTE.hush = (p, m, t) => { // a mitten at his lips, a look to both sides: "nobody knows but us"
  const up = smooth(0, .32, t) * (1 - smooth(2.2, 2.55, t)), side = smooth(.5, .7, t) * (1 - smooth(1.05, 1.2, t)) - smooth(1.1, 1.3, t) * (1 - smooth(1.65, 1.85, t)), tap = .012 * sin(t * 11) * smooth(.3, .5, t) * (1 - smooth(.9, 1.1, t));
  set3(p, RH, mix(-.415, -.045, up), mix(.868, 1.28 + tap, up), mix(.075, .31, up)); set3(p, RE, -.45, -1, 0); p[RW] = up; p[RW + 1] = 1.5 * up; p[RW + 2] = mix(.12, -.2, up); set3(p, LH, mix(.415, .33, up), mix(.868, .97, up), mix(.075, .09, up)); set3(p, LE, 1, 0, -.6);
  p[HR] = .03 * up; p[SR] = .05 * up; p[CR] = .05 * up; p[NR] = .06 * up; p[NR + 1] = side * .42; p[NR + 2] = .07 * up; p[HIPS + 1] = -.03 * up; p[BROW] = .9 * up; p[LID] = .16 * up;
};
const STATES = ['idle', 'run', 'jump', 'fall', 'hang', 'climb', 'cling', 'frozen'], QUICK = { idle: 11, run: 13, jump: 22, fall: 8, hang: 16, climb: 30, cling: 15, frozen: 26 };

const FREE_HANDS = { idle: true, run: true, jump: true, fall: true, frozen: true }, PATS = .75, ON_BACK = new THREE.Quaternion().setFromEuler(new THREE.Euler(-.1, PI, .16, 'YXZ')); // for the letter in his hand: hold()

// shared helpers for the bones: nothing here is made anew during play
const V = () => new THREE.Vector3(), Q = () => new THREE.Quaternion(), AX = new THREE.Vector3(1, 0, 0), AY = new THREE.Vector3(0, 1, 0), AZ = new THREE.Vector3(0, 0, 1);
const PALM = new THREE.Vector3(-ARM_DIR[0], ARM_DIR[1], 0).multiplyScalar(.13).add(new THREE.Vector3(0, .03, .05)), _m = new THREE.Matrix4(), _x = V(), _y = V(), _z = V(), _d = V(), _b = V(), _j = V(), _t = V(), _q = Q(), _q2 = Q(), _e = new THREE.Euler();
const euler = (q, x, y, z) => q.setFromEuler(_e.set(x, y, z, 'YXZ'));
/** the turn from a frame (direction, side) to another */
function frame(q, dir, normal) { _y.crossVectors(normal, dir); return q.setFromRotationMatrix(_m.makeBasis(dir, _y, normal)); }
class Limb {
  constructor(upper, lower, l1, l2, dir, pole) { this.a = upper; this.b = lower; this.l1 = l1; this.l2 = l2; const d = new THREE.Vector3(...dir).normalize(), n = V().crossVectors(d, new THREE.Vector3(...pole)).normalize(); this.rest = frame(Q(), d, n).invert(); this.joint = V(); this.end = V(); this.q2 = Q(); this.q1 = Q(); this.n = V(); }
  reach(parentQ, from, to, pole, long = 1) {
    const l1 = this.l1 * long, l2 = this.l2 * long; _d.subVectors(to, from); const L = min(max(_d.length(), abs(l1 - l2) + .02), (l1 + l2) * .9995); _d.normalize();
    const al = (l1 * l1 + L * L - l2 * l2) / (2 * L), h = sqrt(max(0, l1 * l1 - al * al));
    _b.copy(pole).addScaledVector(_d, -pole.dot(_d)).normalize(); this.n.crossVectors(_d, _b).normalize(); this.end.copy(from).addScaledVector(_d, L); this.joint.copy(from).addScaledVector(_d, al).addScaledVector(_b, h);
    _j.subVectors(this.joint, from).normalize(); frame(this.q1, _j, this.n).multiply(this.rest); _j.subVectors(this.end, this.joint).normalize(); frame(this.q2, _j, this.n).multiply(this.rest);
    this.a.quaternion.copy(parentQ).invert().multiply(this.q1); this.b.quaternion.copy(this.q1).invert().multiply(this.q2);
  }
}

// His shadow: dark and small under the boots, and a longer soft one away from the lamp over the table (the light with the big shadows comes from x 52, y 68, z -60). One picture of SHADE[0] x SHADE[1] u (red: the dark spot, green: the long part, which comes and goes by itself), he stands at SHADE[2].
const SHADE = [2.3, 1.3, .58], AWAY = [-.655, .756];
let blobMap; const blobTexture = () => {
  if (blobMap) return blobMap; const c = canvasOf(64, 64), x = c.getContext('2d'); x.fillRect(0, 0, 64, 64); x.globalCompositeOperation = 'lighter'; x.scale(64 / SHADE[0], 64 / SHADE[1]);
  const spot = (color, at, long, wide, ...stops) => { x.save(); x.translate(at, SHADE[1] / 2); x.scale(long, wide); const g = x.createRadialGradient(0, 0, 0, 0, 0, 1); stops.forEach((a, i) => g.addColorStop(i / (stops.length - 1), `rgba(${color},${a})`)); x.fillStyle = g; x.fillRect(-1, -1, 2, 2); x.restore(); };
  spot('0,255,0', 1.18, 1.1, .56, .42, .37, .25, .1, 0); spot('255,0,0', SHADE[2], .56, .56, .8, .78, .58, .22, 0); return blobMap = new THREE.CanvasTexture(c);
};

const regionTest = r => `(p.x > ${r[0]}. && p.x < ${r[0] + r[2]}. && p.y > ${r[1]}. && p.y < ${r[1] + r[3]}.)`;
/** Wool and hair end in little threads: where the surface turns away from the eye it is cut by fine noise, so no edge of the shape is seen as a straight line. */
const WOOL_EDGE = `float woolHash(vec2 p) { p = fract(p * vec2(.1031, .1030)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 7.13); }
float woolNoise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(woolHash(i), woolHash(i + vec2(1., 0.)), f.x), mix(woolHash(i + vec2(0., 1.)), woolHash(i + 1.), f.x), f.y); }
float woolEdge(vec2 uv, vec3 n, vec3 eye, bool inner, bool sheet) {
  vec2 p = vec2(uv.x, 1. - uv.y) * ${A}.; bool fur = ${regionTest(R.fur)}, hair = ${regionTest(R.hair)}; if (!sheet || !(fur || hair)) return 1.;
  vec2 g = fwidth(p); float d = dot(n, eye); if (inner) return fur ? 0. : smoothstep(.42, .5, abs(d)); float far = smoothstep(1.5, 6., max(g.x, g.y)), k = fur ? mix(woolNoise(p * .22) * .45 + woolNoise(p * .5) * .55, .4, far) : mix(woolNoise(p * vec2(.5, .06)), .3, far);
  float cut = (fur ? .44 : .28) * k; return smoothstep(cut - .05, cut + .05, d);
}`;
function softMaterial(uniforms, room) {
  const m = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: .92, metalness: 0, side: THREE.DoubleSide, alphaToCoverage: true }); m.normalScale.set(.85, .85); if (room) patchMaterial(m, { high: true }); const before = m.onBeforeCompile;
  m.onBeforeCompile = (s, renderer) => { // cloth and wool catch the light at the edge; the inside of the coat is dark; a little light of his own so that he is always found
    before.call(m, s, renderer); s.uniforms.uOwn = uniforms.own;
    s.fragmentShader = s.fragmentShader.replace('#include <common>', `#include <common>
uniform float uOwn;
${WOOL_EDGE}`).replace('#include <color_fragment>', '#include <color_fragment>\nbool inner = !gl_FrontFacing && vColor.a > .5; if (inner) diffuseColor.rgb *= .3;\ndiffuseColor.a = woolEdge(vMapUv, normalize(vNormal), normalize(vViewPosition), inner, vColor.a > .5); if (diffuseColor.a < .03) discard;')
      .replace('#include <normal_fragment_begin>', THREE.ShaderChunk.normal_fragment_begin.replace('gl_FrontFacing ? 1.0 : - 1.0', 'inner ? - 1.0 : 1.0'))
      .replace('#include <opaque_fragment>', 'float fuzz = pow(1. - saturate(dot(normalize(vViewPosition), normal)), 2.6);\noutgoingLight += (reflectedLight.directDiffuse * .55 + reflectedLight.indirectDiffuse * .8) * fuzz + diffuseColor.rgb * uOwn;\n#include <opaque_fragment>');
  };
  m.customProgramCacheKey = () => 'avatar-soft' + !!room; return m;
}

export function createAvatar(config, { room = true } = {}) { // room: false = without the room's light (portraits)
  const group = new THREE.Group(), root = new THREE.Group(), own = { value: .035 }, soft = softMaterial({ own }, room), shiny = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: .24, metalness: .08 }); if (room) patchMaterial(shiny, { high: true });
  group.name = 'avatar'; group.add(root);
  const bones = BONES.map(([name, , at]) => { const b = new THREE.Bone(); b.name = name; b.userData.at = at; return b; });
  BONES.forEach(([, parent, at], i) => { const b = bones[i]; if (parent === -1) { b.position.set(...at); root.add(b); } else { const o = BONES[B[parent]][2]; b.position.set(at[0] - o[0], at[1] - o[1], at[2] - o[2]); bones[B[parent]].add(b); } });
  root.updateMatrixWorld(true); const skeleton = new THREE.Skeleton(bones), bone = n => bones[B[n]];
  const blob = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ map: blobTexture(), color: '#1c0d05', transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 }));
  blob.rotation.x = -PI / 2; blob.renderOrder = 1; /* its place: shade() */ const tailOf = { value: 1 }; blob.material.onBeforeCompile = m => { m.uniforms.uTail = tailOf; m.fragmentShader = m.fragmentShader.replace('#include <common>', '#include <common>\nuniform float uTail;').replace('#include <map_fragment>', 'vec4 spot = texture2D(map, vMapUv); diffuseColor.a *= 1. - (1. - spot.r) * (1. - spot.g * uTail);'); }; blob.material.customProgramCacheKey = () => 'blob'; blob.name = 'blob'; blob.raycast = () => {}; group.add(blob); group.userData.blob = blob; group.userData.own = own;

  let cfg = null, meshes = [], loans = [], shapeKey = '';
  function setConfig(c) {
    c = cleanAvatar(c); if (cfg && AVATAR_PARTS.every(p => p.key === 'x' || cfg[p.key] === c[p.key])) return; cfg = c;
    const old = loans, plain = c.hat === 'fur' ? 'classic' : c.hat; // the woolly hat needs no picture of its own
    const pic = borrow(`p|${c.kind}|${c.coat}|${plain}|${c.eyes}`, () => paint(c), true), rel = borrow(`r|${c.coat === 'ikat'}|${plain}`, () => relief(c), false); loans = [pic, rel]; old.forEach(l => l.back());
    soft.map = shiny.map = pic.tex; soft.normalMap = soft.userData.normal = rel.tex; soft.needsUpdate = true; shiny.needsUpdate = true;
    const key = AVATAR_PARTS.map(p => p.key === 'eyes' ? '' : c[p.key]).join(); if (key === shapeKey) return; shapeKey = key;
    // the skins are bound to the skeleton at rest, wherever he is standing now
    for (const m of meshes) { root.remove(m); m.geometry.dispose(); }
    meshes = grow(c).map((s, i) => { const m = s.build(skeleton, i ? shiny : soft); m.name = i ? 'shiny' : 'soft'; m.receiveShadow = true; root.add(m); return m; });
    group.userData.triangles = meshes.reduce((n, m) => n + m.geometry.index.count / 3, 0);
  }
  // Skeleton inverses were taken at rest once, so a new shape can be bound at any time.
  setConfig(config);

  const me = { time: Math.random() * 20, since: 0, phase: 0, pace: 0, lookX: 0, lookY: 0, swing: 0, wall: 0, grip: 0, wide: .235, bend: 0, soft: 0, rope: 0, toes: 0, top: .5, side: .75, edge: false, under: 0, bar: 0, along: 0, going: 0, dir: 1, hold: { y: 1.8, z: .22, dy: 1, dz: 0, ny: 0, nz: 1, up: 0, on: 0 }, toy: { type: 0, r: 1, y: 1.08, z: 1.3, knot: 1, low: 0, kick: 0, side: 0, look: 1, a: [1, 1], q: [1, 1], up: [.2, .2], of: null, at: 0, near: 0, push: 0, s: [1, 1], c: [0, 0], m: [0, 0], fx: [.1, .1], fy: [.3, .3], fz: [.2, .2], ft: [.3, .3] } }, weight = { idle: 1 }, pose = new Float32Array(N), one = new Float32Array(N), sum = new Float32Array(N);
  for (const s of STATES) weight[s] = s === 'idle' ? 1 : 0;
  let state = 'idle', asked = 0, first = true, emote = '', emoteT = 0, emoteW = 0, landT = 9, landK = 0, airT = 0, blink = 2, blinkT = 9, wobble = 9, lookT = 1, wantX = 0, wantY = 0, eyeX = 0, eyeY = 0;
  let walled = false, slide = 0, speed = 0, accel = 0, yaw = 0, turn = 0, py = 0, vy = 0, lastX = 0, lastZ = 0, swingV = 0, beardX = 0, beardV = 0, beardZ = 0, beardZV = 0, bump = 0, bumpV = 0;
  const grip = { obj: null, on: false, eye: null, reach: null, w: 0, side: 0, left: false, wait: 0, give: 0, stow: 0, pats: 9, k: 1, lean: 0, free: [0, 0], fresh: true }, gEye = V(), gAt = V(), gN = V(), gU = V(), gX = V(), gO = V(), gR = V(), gP = V(), gQ = Q(); const tilt = Q(), upright = Q(), MIDDLE = .85; let onToy = 0; // tilt: how he leans on a toy; onToy: 1 he turns about his boots, 0 about his middle; see hold()
  const touch3 = { wait: 0, sole: 0, lie: 0, lieTo: 0, soleTo: 0, push: 0, pushTo: 0, toesTo: 0, topTo: 0, barTo: 0, lean: 0, up: 0, hung: false, vx: 0, vz: 0 }, floor = { y: 0, on: null, tail: 1, fade: 1 }, PALMS = [1, -1].map(k => frame(Q(), _x.set(ARM_DIR[0] * k, ARM_DIR[1], 0), _z.set(ARM_DIR[1] * k, -ARM_DIR[0], 0)).invert()), sO = V(), sD = V(), sN = V(), sX = V(), sQ = Q(); holdOn(me); // see feel(), shade()
  const pH = V(), qH = Q(), qS = Q(), qC = Q(), qc = Q(), pS = V(), pC = V(), from = V(), to = V(), pole = V(), qi = Q(), free = V();
  const arms = [new Limb(bone('armL'), bone('foreL'), UPPER, FORE, ARM_DIR, [.25, 0, -1]), new Limb(bone('armR'), bone('foreR'), UPPER, FORE, [-ARM_DIR[0], ARM_DIR[1], 0], [-.25, 0, -1])];
  const legs = [new Limb(bone('thighL'), bone('shinL'), THIGH, SHIN, [0, -1, 0], [0, 0, 1]), new Limb(bone('thighR'), bone('shinR'), THIGH, SHIN, [0, -1, 0], [0, 0, 1])];
  const hands = [bone('handL'), bone('handR')], feet = [bone('footL'), bone('footR')], armBones = [bone('armL'), bone('armR')], skirts = SKIRT_AT.map((a, i) => bone('skirt' + i)), skirtA = new Float32Array(6), axes = SKIRT_AT.map(a => new THREE.Vector3(-cos(a), 0, sin(a)).normalize());
  const b = {}; for (const [n] of BONES) b[n] = bone(n); const rest = n => BONES[B[n]][2], CHEST = new THREE.Vector3(...rest('chest')), S2C = V().subVectors(CHEST, V().fromArray(rest('spine'))), H2S = V().fromArray(rest('spine')).sub(V().fromArray(rest('hips')));

  // 'scale': hand over hand; 'climb': pulls himself up over an edge.
  function setState(s, v) {
    const wall = s === 'scale'; if (s === 'scale') s = 'climb'; if (wall !== walled) { walled = wall; if (s === state) me.since = 0; else if (wall) me.wall = 1; }
    asked = Number.isFinite(v) ? max(0, v) : -1; if (s === 'land') { if (state === 'jump' || state === 'fall') touch(); s = asked > .5 ? 'run' : 'idle'; } if (!WRITE[s]) s = 'idle'; if (s === state) return;
    if ((state === 'jump' || state === 'fall') && (s === 'idle' || s === 'run' || s === 'frozen')) touch(); if (s === 'frozen') { wobble = 0; } if (s === 'hang') swingV += 2.2; if (s === 'cling') bumpV += 2.4; if (s === 'jump' && state !== 'fall') bumpV += 2;
    if (s !== 'idle' && s !== 'run' && s !== 'frozen') emote = ''; if (s === 'jump' || s === 'fall') { if (state !== 'jump' && state !== 'fall') airT = 0; } if (s === 'climb') touch3.hung = state === 'hang'; else if (s === 'hang') touch3.hung = true; state = s; me.since = 0;
  }
  function touch() { landT = 0; landK = min(1, .45 + airT * .7); }

  // ---- what he touches ----
  /** The hard shapes are a little thicker or thinner than what is drawn, and a wall may lean: so in the picture he is moved to where his boots, his chest and his mittens touch it. The hard shape is asked in
      every frame, the drawn one (around.see, a ray against the meshes) ten times a second. Only the picture moves: the player, the camera and the letters know nothing of it. */
  function feel(dt, around) {
    const f = touch3, g = group.position, body = around?.body, S = around?.solids, k = 1 - exp(-dt * 10), sx = sin(yaw), cz = cos(yaw), look = !!around?.see && (f.wait -= dt) < 0; if (look) f.wait = .1;
    f.lean += (((walled || me.wall > .02) && body?.lean || 0) - f.lean) * (1 - exp(-dt * 30)); const on = walled ? body?.wallOn : null;
    if (on) { // against a wall
      const c = cos(f.lean), n = sin(f.lean), rowY = g.y + 1.3; let r = 0, half = 9; if (on.kind === 1) half = r = on.r; else if (on.kind === 3) half = r = max(.1, on.r0 + on.lean * (min(on.cy + on.hy, max(on.cy - on.hy, rowY)) - on.cy + on.hy)); else if (on.kind === 0) half = abs(cz * on.m[0] - sx * on.m[2]) * on.hx + abs(cz * on.m[6] - sx * on.m[8]) * on.hz;
      me.wide += (min(body.grip >= .23 || !body.grip ? .25 : body.grip, max(.07, half * .8)) - me.wide) * k; me.bend += ((r ? 1 / r : 0) - me.bend) * k; me.soft += ((on.surface === 'Cloth' ? 1 : 0) - me.soft) * k; me.rope += (smooth(.6, .3, half) - me.rope) * k;
      sD.set(sx * c, -n, cz * c);
      if (look || !around.see) { const d = gap(on, around, 1.12, look); if (d >= 0) f.pushTo = max(-.15, min(1.1, d - WALL_Z)); if (on.thin < 9 && S) f.pushTo = min(f.pushTo, beside(on, S, sx, cz)); const low = gap(on, around, .3, look); f.toesTo = low < 0 ? 0 : max(-.12, min(.2, low - WALL_Z - f.pushTo)); }
    } else { f.pushTo = f.toesTo = 0; if (!me.wall) { me.wide = .235; me.bend = me.soft = me.rope = 0; } }
    f.push += (f.pushTo - f.push) * k; me.toes += (f.toesTo - me.toes) * k;
    const h = state === 'hang' ? body?.hold : null; // on a branch or an edge
    if (h?.shape) {
      const fresh = me.since <= dt, round = h.shape.kind === 1 || h.shape.kind === 2, q = fresh ? 1 : k; me.edge = !round; me.side = h.side || (round ? .75 : .45); me.under += ((h.under ? 1 : 0) - me.under) * (fresh ? 1 : 1 - exp(-dt * 16)); if (look && h.under) { const a = around.see(sO.set(g.x + sx * .03, g.y + 1.1, g.z + cz * .03), sD.set(0, 1, 0), 1.1); f.barTo = a && a.distance < .72 ? 1 : 0; } me.bar += (f.barTo - me.bar) * k; const top = round ? h.shape.r : 0; if (fresh || !around.see) f.topTo = top;
      if (look) { sO.set(g.x + sx * me.side, g.y + HANG + top + .5, g.z + cz * me.side); if (!round) { sO.x += sx * .12; sO.z += cz * .12; } const a = around.see(sO, sD.set(0, -1, 0), 1.2), y = a ? top + .5 - a.distance : top; f.topTo = abs(y - top) < .38 ? y : top; } me.top += (f.topTo - me.top) * q; holdOn(me);
      const v = me.under > .5 ? f.vz : f.vx, go = sat(abs(v) / 1.4); me.going += (go - me.going) * k; if (abs(v) > .2) me.dir = v < 0 ? -1 : 1; me.along += abs(v) * dt / .57; if (me.along > 1000) me.along %= 1;
    } else if (!h) { me.going = 0; if (state !== 'climb') { me.edge = false; me.top = .5; me.side = .75; me.under = 0; holdOn(me); } }
    { const H = state === 'cling' ? body?.toys?.hold : null, h = me.toy; if (H) { tilt.fromArray(H.tilt); onToy = 1; const t = body.toys.held; if (t && (h.of !== t || h.type !== H.type || h.at !== H.h1 || h.knot !== -H.high)) embrace(h, H, t); const u = 1 - exp(-dt * 9); h.push += (h.near - h.push) * u; h.kick += (H.kick - h.kick) * u; h.side += (H.side - h.side) * u; h.look += ((h.side < -.8 ? -1 : h.side > .8 ? 1 : h.look < 0 ? -1 : 1) - h.look) * (1 - exp(-dt * 3.5)); } else { onToy = 0; h.push -= h.push * (1 - exp(-dt * 8)); tilt.slerp(upright, 1 - exp(-dt * 8)); } }
    f.up += ((state === 'hang' ? 1 : state === 'climb' && f.hung && !walled ? 1 - smooth(0, .16, me.since) : 0) - f.up) * (1 - exp(-dt * 26));
    const stands = state === 'idle' || state === 'run' || state === 'frozen'; // on his feet
    if (!stands || !around?.see) f.soleTo = 0; else if (look) { const a = around.see(sO.set(g.x, g.y + .9, g.z), sD.set(0, -1, 0), 1.4), y = a ? .9 - a.distance : 0; f.soleTo = abs(y) < .34 ? y : 0; } f.sole += (f.soleTo - f.sole) * (1 - exp(-dt * 12));
    if (stands) f.lieTo = f.soleTo; else if (look && !walled && floor.on) { const a = around.see(sO.set(g.x, g.y + .9, g.z), sD.set(0, -1, 0), 9), y = a ? g.y + .9 - a.distance - floor.y : 0; f.lieTo = abs(y) < .34 ? y : 0; } f.lie += (f.lieTo - f.lie) * (1 - exp(-dt * 12)); // in the air his shadow, too, lies on what is drawn
  }
  /** From his middle, y up along his body, to the wall before him: the drawn one, or else the hard shape. -1: nothing there. */
  function gap(on, { solids, see }, y, look) {
    const g = group.position, c = cos(touch3.lean), n = sin(touch3.lean); sO.set(g.x + sin(yaw) * n * y, g.y + c * y, g.z + cos(yaw) * n * y); const d = solids ? solids.rayOne(on, sO.x, sO.y, sO.z, sD.x, sD.y, sD.z, 2.4, 0) : -1, h = look ? see(sO, sD, 2.4) : null; return h && (d < 0 || h.distance < d + 1.05) ? h.distance : d;
  }
  /** Near the side edge of a curtain: how far he may be moved toward it, no further than until his chest touches it. There the look ahead goes past the edge, to a deeper fold or the wall, and he was drawn behind the cloth, hidden. */
  const sheet = new Map(); // a curtain as it is drawn: thin; the hard one has its thickness behind it
  function beside(on, S, sx, cz) {
    const g = group.position, m = on.m, e = S.rim(on, (g.x - on.cx) * m[0] + (g.z - on.cz) * m[2], g.y + .9 - on.cy); if (e > 2.4) return 9; if (!sheet.has(on)) sheet.set(on, Object.assign(Object.create(on), { thin: .05 }));
    const cloth = sheet.get(on), r = max(.34 + .06 * sat(-e / .3), .06 - e), /* always wide enough to reach the edge he holds from beside it */ at = p => S.contact(cloth, g.x + sx * p, g.y + .3, g.z + cz * p, r, 1.3) > 0; let p = 0; while (p < 1.1 && !at(p + .05)) p += .05; return p + max(0, e - 1.2) * .9;
  }
  const slope = s => (2 * s.hy - s.cup[1]) / max(.01, s.r1 - s.cup[0]); // how steeply the inside of a dish rises from its flat middle to the rim
  /** The one dark spot: on the floor under him, wider and paler the higher he jumps; on a branch along the branch; on a wall behind his chest. */
  function shade(dt, around) {
    const g = group.position, m = blob.material, S = around?.solids, f = floor, wall = me.wall > .5; let long = 1, wide = 1, dark = 1; f.on = null; f.y = g.y;
    if (wall) { // the wall is at WALL_Z of his own space, wherever that leans
      const w = min(1.75, me.bend ? 1.5 / me.bend : 9); sN.set(0, 0, -1).applyQuaternion(root.quaternion); sX.set(0, -1, 0).applyQuaternion(root.quaternion); blob.position.set(0, .95, WALL_Z - .06).applyQuaternion(root.quaternion).add(root.position); long = 1.15; wide = w / SHADE[1]; tailOf.value = 1; dark = .8 * sat(me.wall * 2 - 1);
    } else {
      let h = 0, tail = 1; sN.set(0, 1, 0); sX.set(AWAY[0], 0, AWAY[1]);
      if (S) { let best = 9; const x = g.x, y = g.y + .55, z = g.z; S.near(x, y - 9, z, x, y, z); for (let i = 0; i < S.count; i++) { const s = S.list[i], q = s.cup ? Math.hypot(x - s.cx, z - s.cz) : 9, d = s.cup && q < s.r1 ? y - s.cy + s.hy - s.cup[1] - max(0, q - s.cup[0]) * slope(s) : S.rayOne(s, x, y, z, 0, -1, 0, best, 0); if (d >= 0 && d <= best) { best = d; f.on = s; } } /* a dish is hollow */ if (f.on) { f.y = y - best; h = max(0, best - .55); } else h = 9; }
      const s = f.on; sO.set(g.x, f.y, g.z);
      if (s) {
        if (s.kind === 1 && s.round) { // a branch: along it, no wider than it is
          const q = s.len || 1; sX.set((s.bx - s.ax) / q, (s.by - s.ay) / q, (s.bz - s.az) / q); if (sX.x * AWAY[0] + sX.z * AWAY[1] < 0) sX.negate(); sN.set(0, 1, 0).addScaledVector(sX, -sX.y).normalize(); wide = min(1, s.r * 1.7 / SHADE[1]); long = .85; const t = max(0, min(q, (g.x - s.ax) * (s.bx - s.ax) / q + (f.y - s.r - s.ay) * (s.by - s.ay) / q + (g.z - s.az) * (s.bz - s.az) / q)) / q; sO.set(s.ax + (s.bx - s.ax) * t, s.ay + (s.by - s.ay) * t, s.az + (s.bz - s.az) * t).addScaledVector(sN, s.r);
        } else if (s.kind === 0 && !s.upright) { let j = 0; for (let i = 3; i < 9; i += 3) if (abs(s.m[i + 1]) > abs(s.m[j + 1])) j = i; sN.set(s.m[j], s.m[j + 1], s.m[j + 2]); if (sN.y < 0) sN.negate(); }
        else if (s.kind === 2) { sN.set(g.x - s.cx, f.y - s.cy, g.z - s.cz).normalize(); wide = min(1, s.r * 1.5 / SHADE[1]); long = min(1, s.r / 1.2); }
        else if (s.cup && Math.hypot(g.x - s.cx, g.z - s.cz) < s.r1) { const q = Math.hypot(g.x - s.cx, g.z - s.cz); if (q > s.cup[0]) sN.set((s.cx - g.x) / q * slope(s), 1, (s.cz - g.z) / q * slope(s)).normalize(); }
        else if (s.kind === 3 && f.y < s.cy + s.hy - .02) sN.set(g.x - s.cx, 0, g.z - s.cz).normalize().setY(-s.lean).normalize();
        if (wide === 1 && S.floorAt(g.x + AWAY[0] * 1.15, g.z + AWAY[1] * 1.15, f.y + .3, f.y - .3) === -Infinity) tail = 0; // the long part would hang over the edge of the table
        if (sN.y < .9999) sX.addScaledVector(sN, -sX.dot(sN)).normalize();
      }
      f.tail += (tail - f.tail) * (dt ? 1 - exp(-dt * 12) : 1); const k = sat(h / 4), big = 1 + .6 * k; long *= big; wide *= f.on?.round ? 1 : big; tailOf.value = f.tail * (1 - sat(h / 1.5)); dark = (1 - .65 * k) * (1 - smooth(5, 8.5, h)) * (1 - sat(me.wall * 2));
      sO.addScaledVector(sN, .035 + touch3.lie); _q.copy(group.quaternion).invert(); blob.position.copy(sO).sub(g).applyQuaternion(_q); sN.applyQuaternion(_q); sX.applyQuaternion(_q);
    }
    blob.position.addScaledVector(sX, (SHADE[0] / 2 - SHADE[2]) * long); blob.scale.set(SHADE[0] * long, SHADE[1] * wide, 1); blob.quaternion.setFromRotationMatrix(_m.makeBasis(sX, _y.crossVectors(sN, sX), sN)); m.opacity = dark; m.visible = dark > .01;
  }

  /** around = { solids: the hard shapes, see: world.raycast or null, body: the player when the figure is shown where he is, or something like him }; without it he stands on nothing and holds the air. */
  function update(dt, around = null) {
    dt = min(.05, max(0, dt || 0)); const t = me.time += dt; me.since += dt; landT += dt; wobble += dt; airT += dt;
    // what the body feels: speed, braking, turning, falling
    const g = group.position; if (first) { py = g.y; lastX = g.x; lastZ = g.z; first = false; yaw = heading(); }
    if (dt > 0) {
      const moved = Math.hypot(g.x - lastX, g.z - lastZ) / dt, want = asked >= 0 ? asked : moved < 60 ? moved : 0, was = speed; speed += (want - speed) * (1 - exp(-dt * 16)); accel += ((speed - was) / dt - accel) * (1 - exp(-dt * 9));
      slide += ((moved < 60 ? moved : 0) - slide) * (1 - exp(-dt * 14)); { const f = touch3, q = moved < 60 ? 1 / dt : 0, x = (g.x - lastX) * q, z = (g.z - lastZ) * q, c = cos(yaw), n = sin(yaw), k = 1 - exp(-dt * 14); f.vx += (x * c - z * n - f.vx) * k; f.vz += (x * n + z * c - f.vz) * k; } let dy = (g.y - py) / dt; if (abs(dy) > 60) dy = 0; vy += (dy - vy) * (1 - exp(-dt * 14)); const h = heading(); let dh = h - yaw; dh -= Math.round(dh / TAU) * TAU; yaw = h; turn += ((abs(dh) > 1.5 ? 0 : dh / dt) - turn) * (1 - exp(-dt * 8)); py = g.y; lastX = g.x; lastZ = g.z;
    }
    const running = state === 'run' && speed > .15; me.pace = speed; if (running || weight.run > .02) me.phase += dt * pace(max(.4, speed)); if (me.phase > 1000) me.phase -= 1000;
    if (walled || me.wall) { me.wall += ((walled ? 1 : 0) - me.wall) * (1 - exp(-dt * 20)); if (!walled && (me.wall < .004 || !weight.climb)) me.wall = 0; const v = min(6, Math.hypot(vy, slide)); me.grip += dt * (vy < -.3 ? -1 : 1) * v / (1.05 + .15 * v); if (abs(me.grip) > 1000) me.grip %= 1; }
    feel(dt, around);
    // looking around: the eyes go first, the head follows
    lookT -= dt; if (lookT < 0) { lookT = 1.1 + Math.random() * 2.6; const far = Math.random() < .65; wantY = far ? (Math.random() - .5) * 1.7 : 0; wantX = far ? (Math.random() - .62) * .5 : 0; if (Math.random() < .4) blink = 0; }
    if (state === 'frozen') { wantX = wantY = 0; } const ek = 1 - exp(-dt * 5), hk = 1 - exp(-dt * 3.2); me.lookX += (wantX - me.lookX) * hk; me.lookY += (wantY - me.lookY) * hk; eyeX += (wantX - me.lookX - eyeX) * ek * 3; eyeY += (wantY - me.lookY - eyeY) * ek * 3;
    blink -= dt; if (blink < 0 && state !== 'frozen') { blink = 1.6 + Math.random() * 3.4; blinkT = 0; } blinkT += dt;
    swingV += (-me.swing * 32 - swingV * 1.5) * dt; me.swing += swingV * dt;

    // mix the states
    let all = 0; for (const s of STATES) { const goal = s === 'run' ? (state === 'run' ? sat(speed / 1.1) : 0) : s === 'idle' ? (state === 'idle' ? 1 : state === 'run' ? 1 - sat(speed / 1.1) : 0) : state === s ? 1 : 0; weight[s] += (goal - weight[s]) * (1 - exp(-dt * QUICK[state])); if (weight[s] < .004 && goal === 0) weight[s] = 0; all += weight[s]; }
    sum.fill(0); for (const s of STATES) { const w = weight[s] / (all || 1); if (!w) continue; one.set(STAND); WRITE[s](one, me); for (let i = 0; i < N; i++) sum[i] += one[i] * w; }
    if (emote) { emoteT += dt; if (emoteT > LENGTH[emote] || state === 'run' && speed > 1.5) emote = ''; } emoteW += ((emote ? 1 : 0) - emoteW) * (1 - exp(-dt * 14));
    if (emoteW > .004 && api._last) { one.set(STAND); EMOTE[api._last](one, me, min(emoteT, LENGTH[api._last])); for (let i = 0; i < N; i++) sum[i] += (one[i] - sum[i]) * emoteW; }
    const p = sum; pose.set(p);

    // landing: he sinks into his knees and comes up again
    const l = landT < .5 ? landK * smooth(0, .055, landT) * (1 - smooth(.09, .36, landT)) * (1 - .45 * weight.run) : 0;
    if (l > 0) { p[HIPS + 1] -= .2 * l; p[SR] += .3 * l; p[CR] += .12 * l; p[NR] -= .22 * l; p[LH] += .1 * l; p[RH] -= .1 * l; p[LH + 1] += .16 * l; p[RH + 1] += .16 * l; p[LF] += .03 * l; p[RF] -= .03 * l; p[SPREAD] += .16 * l; }
    // leaning: into the turn, forward when he starts, back when he brakes
    const ground = weight.run + weight.idle * .5, bank = max(-.34, min(.34, turn * speed * .0052)) * ground, push = max(-.3, min(.22, accel * .0062)) * ground;
    p[HR + 2] -= bank; p[HIPS] += bank * .3; p[HR] += push; p[HIPS + 2] += push * .25; p[NR + 2] += bank * .5; p[NR + 1] += max(-.4, min(.4, turn * .07)) * ground; if (push < 0) { p[HIPS + 1] += push * .25; p[LH + 2] -= push * .5; p[RH + 2] -= push * .5; }

    if (grip.obj || grip.w) carry(p, dt);

    // the whole toy: squash and the wobble of something that was just put down
    const wob = weight.frozen > .01 ? weight.frozen * (.085 * exp(-wobble * 2.3) * sin(wobble * 15) + .004 * sin(t * 1.7)) : 0; root.rotation.set(wob * .5 + touch3.lean, 0, wob); const sq = l * .08 - (weight.jump > .1 ? max(0, min(.05, vy * .004)) * weight.jump : 0); root.scale.set(1 + sq * .6, 1 - sq, 1 + sq * .6); { const f = touch3, h = me.hold; root.position.set(0, p[HOP] + f.sole - sin(f.lean) * f.push + h.up * f.up, cos(f.lean) * f.push + h.on * f.up + me.toy.push); }
    if (tilt.w < .99999) { root.quaternion.premultiply(tilt); root.position.applyQuaternion(tilt); if (!onToy) root.position.add(gO.set(0, MIDDLE, 0)).sub(gR.copy(gO).applyQuaternion(tilt)); }

    // body
    pH.set(p[HIPS], rest('hips')[1] + p[HIPS + 1], p[HIPS + 2]); euler(qH, p[HR], p[HR + 1], p[HR + 2]); b.hips.position.copy(pH); b.hips.quaternion.copy(qH);
    euler(b.spine.quaternion, p[SR], p[SR + 1], p[SR + 2]); qS.copy(qH).multiply(b.spine.quaternion); pS.copy(H2S).applyQuaternion(qH).add(pH); euler(b.chest.quaternion, p[CR], p[CR + 1], p[CR + 2]); qC.copy(qS).multiply(b.chest.quaternion); pC.copy(S2C).applyQuaternion(qS).add(pS);
    euler(b.head.quaternion, p[NR], p[NR + 1], p[NR + 2]);
    // hands
    const long = 1 + (ARM_LONG - 1) * (weight.hang + weight.climb + weight.cling) / (all || 1);
    for (let i = 0; i < 2; i++) {
      const s = i ? -1 : 1, H = i ? RH : LH, E = i ? RE : LE, W = i ? RW : LW; to.set(p[H], p[H + 1], p[H + 2]); free.copy(to); to.sub(CHEST).applyQuaternion(qC).add(pC); to.lerp(free, max(sat(p[FREE]), grip.free[i]));
      const lift = smooth(1.25, 1.75, p[H + 1]) * .055; from.set(SHOULDER[0] * s, SHOULDER[1] + lift, SHOULDER[2]).sub(CHEST).applyQuaternion(qC).add(pC); armBones[i].position.set((SHOULDER[0] - lift * .5) * s, SHOULDER[1] + lift - CHEST.y, SHOULDER[2]);
      pole.set(p[E], p[E + 1], p[E + 2]).applyQuaternion(qC); arms[i].reach(qC, from, to, pole, long); armBones[i].scale.setScalar(long); hands[i].scale.setScalar(1 / long); euler(hands[i].quaternion, p[W], p[W + 1], p[W + 2]);
      const G = i ? RG : LG, M = i ? RN : LN; gX.set(p[M], p[M + 1], p[M + 2]); const holds = min(1, gX.length()); if (holds > .02) { gX.normalize(); gU.set(p[G], p[G + 1], p[G + 2]); gU.addScaledVector(gX, -gU.dot(gX)).normalize(); hands[i].quaternion.slerp(_q.copy(arms[i].q2).invert().multiply(frame(_q2, gU, gX)).multiply(PALMS[i]), holds); } // the palm on what he holds
    }
    if (grip.obj) carried(dt);
    // feet
    for (let i = 0; i < 2; i++) {
      const s = i ? -1 : 1, F = i ? RF : LF; from.set(HIP[0] * s, HIP[1] - rest('hips')[1], 0).applyQuaternion(qH).add(pH); to.set(p[F], p[F + 1], p[F + 2]); pole.set((.16 + 1.3 * p[SPLAY]) * s + sin(p[i ? RFY : LFY]) * .5, 0, 1 - .9 * p[SPLAY]).applyQuaternion(qH); legs[i].reach(qH, from, to, pole);
      euler(_q, p[i ? RFP : LFP], p[i ? RFY : LFY], 0); feet[i].quaternion.copy(legs[i].q2).invert().multiply(_q);
    }
    // the coat gives way to the knees and swings
    const toyW = weight.cling / (all || 1) || 0; if (toyW > .01) gP.set(0, -1, 0).applyQuaternion(qi.copy(tilt).multiply(qH).invert()); // on a toy it hangs straight down whatever way he leans, lies on the glass, and comes a little late
    qi.copy(qH).invert(); const flare = p[SPREAD] + max(0, min(.4, -vy * .022)) + abs(turn) * .012, ks = 1 - exp(-dt * 48), kb = 1 - exp(-dt * 9), thick = .13 * toyW, beside = .5 - .3 * toyW; // (on a toy his knees are drawn up under it)
    for (let k = 0; k < 6; k++) {
      const a = SKIRT_AT[k], sx = sin(a), cz = cos(a); let need = -.11 * sat(speed / 9) * weight.run * (abs(a) > 2 ? 0 : 1);
      for (let i = 0; i < 2; i++) for (let j = 0; j < 4; j++) {
        const L = legs[i]; to.copy(L.joint).lerp(L.end, j * .27).sub(pH).applyQuaternion(qi); const h = .9 - (to.y + .86); if (h < .1 || h > .64) continue; const side = abs(to.x * cz - to.z * sx); if (side > .3) continue;
        const r = (.245 + .062 * smooth(0, .25, h) + .19 * h) * (1 - .115 * abs(cz)), out = Math.atan2(to.x * sx + to.z * cz + (j ? .075 : .12) + thick - r, h) * (1 - beside * smooth(.14, .3, side)) / max(.45, smooth(0, .3, h / .58)); if (out > need) need = out;
      }
      const flow = running ? .035 * sin(me.phase * TAU * 2 + k) - (abs(a) > 2 ? -.1 : 0) * sat(speed / 14) : 0; let goal = min(1.25, need + flare + flow); if (toyW > .01) { const h = me.toy, lim = h.type ? .8 : abs(a) < 1 ? .02 : .5, late = -.3 * (sx * max(-1, min(1, h.side / 6)) + cz * max(-1, min(1, h.kick / 8))), own = max(-.2, min(.6, Math.atan2(gP.x * sx + gP.z * cz, max(.3, -gP.y)))) + late; goal += (max(min(need, 1.1), min(lim, own)) - goal) * toyW; } skirtA[k] += (goal - skirtA[k]) * (goal > skirtA[k] ? ks + (kb - ks) * toyW : kb); skirts[k].quaternion.setFromAxisAngle(axes[k], skirtA[k]);
    }
    // things that hang follow late
    const pitch = p[HR] + p[SR] + p[CR], goalB = max(-.9, min(.04, -(pitch + p[NR]) * .75 + max(-.5, min(0, vy * .03)) - max(-.3, min(.25, accel * .004)))); beardV += ((goalB - beardX) * 190 - beardV * 15) * dt; beardX += beardV * dt; if (beardX > .05) { beardX = .05; beardV = 0; }
    const goalZ = max(-.35, min(.35, bank * .8 - p[NR + 2] * .6 + p[NR + 1] * 0)); beardZV += ((goalZ - beardZ) * 120 - beardZV * 11) * dt; beardZ += beardZV * dt; const head = p[NR + 1];
    euler(b.beardA.quaternion, beardX * .55, -head * .45, beardZ * .5); euler(b.beardB.quaternion, beardX * .5, -head * .2, beardZ * .6);
    const br = max(-1.1, min(.02, -(pitch) * .8 + (beardX - goalB) + max(-.7, min(0, vy * .04)))); euler(b.braidL.quaternion, br * .6, 0, beardZ + .04); euler(b.braidL2.quaternion, br * .45, 0, beardZ); euler(b.braidR.quaternion, br * .6, 0, beardZ - .04); euler(b.braidR2.quaternion, br * .45, 0, beardZ);
    bumpV += ((-vy * .012 - bump) * 210 - bumpV * 12) * dt; bump += bumpV * dt; bump = max(-.25, min(.25, bump)); const busy = sat((weight.hang + weight.climb + weight.cling) * 1.5); euler(b.sack.quaternion, max(-.12, bump * mix(.35, .12, busy)) + (running ? .05 * sin(me.phase * TAU * 2) * sat(speed / 9) : 0) - pitch * .1 * (1 - busy), 0, beardZ * .4 - (.12 * weight.hang + .75 * weight.climb) / (all || 1) /* pulling himself up: it swings to his side, not before his head */); euler(b.hat.quaternion, -bump * .5 + beardX * .06, 0, beardZ * .5);
    // face
    const bl = blinkT < .17 ? sin(sat(blinkT / .17) * PI) : 0, lid = max(-.12, max(bl * 1.12, p[LID] + me.lookX * .3 + (1 - bl) * .02)); euler(b.lidL.quaternion, lid, 0, 0); euler(b.lidR.quaternion, lid, 0, 0); const ex = max(-.2, min(.22, eyeX)), ey = max(-.32, min(.32, eyeY)); euler(b.eyeL.quaternion, ex, ey, 0); euler(b.eyeR.quaternion, ex, ey, 0);
    const hB = rest('head'); b.browL.position.y = rest('browL')[1] - hB[1] + p[BROW] * .009 - bl * .003; b.browR.position.y = b.browL.position.y; b.browL.rotation.z = p[BROW] * .1; b.browR.rotation.z = -p[BROW] * .1; const pr = max(.0001, p[PROP]); b.prop.scale.set(pr, pr, pr);
    if (pr > .001) { const both = sat(p[FREE]); qi.copy(arms[1].q2).multiply(hands[1].quaternion).invert(); to.copy(PALM).applyQuaternion(_q.copy(qi).invert()).add(arms[1].end); from.copy(arms[0].end).add(arms[1].end).multiplyScalar(.5); from.z += .085; from.y += .03; to.lerp(from, both).sub(arms[1].end).applyQuaternion(qi); b.prop.position.copy(to); euler(_q, mix(-.12, -.95, both), 0, mix(p[RW + 2] * .3, 0, both)); b.prop.quaternion.copy(qi).multiply(_q); }
    shade(dt, around);
  }

  // ---- the letter in his hand ----
  // One thing at a time, held out to the side on which the camera can see it, its face always turned to `eye`. With `reach` he stretches toward that point (kneels for low
  // ones, stands on his toes for high ones). Hanging and climbing need both hands: then it is on his back. Any walk, jump or fall goes on under it; only the arm is his own.
  /** hold(thing, { eye, reach }): thing = an Object3D with userData.size = [width, height] in u, its face along +z; eye, reach = live Vector3 of the world. hold(null) puts it away into his coat.
      hold(null, { reach }) = it has just left his hand, the arm stays stretched; hold(null, { reach, pat: true }) = he pats the place twice and the arm goes down. */
  function hold(thing, { eye = grip.eye, reach = null, pat = false } = {}) {
    if (thing && thing !== grip.obj) { grip.obj?.removeFromParent(); if (!grip.on) grip.fresh = true; grip.obj = thing; root.add(thing); }
    if (!thing && reach) { grip.obj?.removeFromParent(); grip.obj = null; } if (pat) grip.pats = 0;
    grip.on = !!thing || !!reach && !pat; grip.eye = eye; if (thing || reach) grip.reach = reach;
  }
  function carry(p, dt) {
    const g = grip, t = me.time, on = g.on || g.pats < PATS, a = me.phase * TAU, fast = sat(speed / 14) * weight.run; g.pats += dt; g.w += ((on ? 1 : 0) - g.w) * (1 - exp(-dt * (on ? 9 : 14))); g.free[0] = g.free[1] = 0;
    if (!on && g.w < .03) { g.w = g.give = 0; g.reach = null; g.obj?.removeFromParent(); g.obj = null; return; }
    let all = 0, busy = 0; for (const s of STATES) { all += weight[s]; if (!FREE_HANDS[s]) busy += weight[s]; } busy /= all || 1; // hang, climb: both hands
    _q.copy(group.quaternion).invert(); if (g.eye) gEye.copy(g.eye).sub(group.position).applyQuaternion(_q); else gEye.set(0, 2, -5); const cx = gEye.x / (Math.hypot(gEye.x, gEye.z) || 1), r = g.reach;
    if (r) gAt.copy(r).sub(group.position).applyQuaternion(_q); // (on the way back the last place still counts)
    // which hand: the right one, unless the camera stands on his left; near the middle he does not change his mind. While he holds on: the one nearer to the place
    if (r && busy > .5 ? (g.left ? gAt.x < -.1 : gAt.x > .1) : r ? (g.left ? cx < -.12 : cx > .12) : Math.hypot(gEye.x, gEye.z) < 1.9 ? (g.left ? cx > .2 : cx < -.2) /* the lens is right at his shoulder: in the far hand, or the letter would fill the picture */ : (g.left ? cx < .2 : cx > .5)) g.wait += dt; else g.wait = 0; if (g.wait > .12 || g.fresh && g.wait) { g.left = !g.left; g.wait = 0; }
    g.side = g.fresh ? +g.left : g.side + (g.left - g.side) * (1 - exp(-dt * 9)); g.give += ((r ? 1 : 0) - g.give) * (1 - exp(-dt * 7)); g.stow += ((r ? 0 : sat(busy * 1.6)) - g.stow) * (g.fresh ? 1 : 1 - exp(-dt * 12));
    const give = g.give * g.w, air = weight.jump + weight.fall; let low = 0;
    if (give > .01) {
      const y = gAt.y, d = Math.hypot(gAt.x, gAt.z), still = give * (1 - busy); low = smooth(.95, .2, y) * still; const high = smooth(1.5, 2.3, y) * still, q = .5 * high;
      p[HIPS + 1] += .05 * high - .3 * low; p[HIPS + 2] -= .04 * low; p[HR] += .1 * low - .05 * high; p[SR] += .2 * low - .06 * high; p[CR] += .14 * low - .07 * high; p[LFY] = mix(p[LFY], .1, low); p[RFY] = mix(p[RFY], -.1, low);
      p[LF + 2] += .2 * low; p[RF + 1] += .03 * low; p[RF + 2] -= .27 * low; p[RFP] += 1.15 * low; if (q) { p[LFP] += q; p[RFP] += q; p[LF + 1] += ANKLE * cos(q) + .16 * sin(q) - ANKLE; p[RF + 1] += ANKLE * cos(q) + .16 * sin(q) - ANKLE; p[LF + 2] += roll(q); p[RF + 2] += roll(q); }
      p[NR] = mix(p[NR], max(-.6, min(.42, -Math.atan2(y - 1.5 + .3 * low, max(d, .5)))) + .12 * high, give); p[NR + 1] = mix(p[NR + 1], max(-.7, min(.7, Math.atan2(gAt.x, max(gAt.z, .01)))), give); p[BROW] = mix(p[BROW], .6, give);
    }
    for (let i = 0; i < 2; i++) {
      const s = i ? -1 : 1, H = i ? RH : LH, E = i ? RE : LE, W = i ? RW : LW, k = g.w * (i ? 1 - g.side : g.side) * (1 - g.stow); if (k < .003) continue;
      gP.set(s * .6, 1.23 + .018 * sin(t * 1.9) + .1 * air + .04 * fast * cos(a * 2 + .5), .13 + .1 * fast + .03 * air);
      if (give > .003) { gN.set(s * SHOULDER[0], SHOULDER[1] + p[HIPS + 1], .22 * low); gU.copy(gAt).sub(gN); const d = gU.length() || 1, pat = g.pats < PATS ? .1 * abs(sin(g.pats / PATS * TAU)) : 0; gP.lerp(gN.addScaledVector(gU, min(.43, max(.17, d - (g.obj ? .78 : .3)) + pat) / d), g.give); g.free[i] = g.give * k; }
      p[H] = mix(p[H], gP.x, k); p[H + 1] = mix(p[H + 1], gP.y, k); p[H + 2] = mix(p[H + 2], gP.z, k); p[E] = mix(p[E], s * .45, k); p[E + 1] = mix(p[E + 1], -1, k); p[E + 2] = mix(p[E + 2], -.4, k); p[W] *= 1 - k; p[W + 1] *= 1 - k; p[W + 2] = mix(p[W + 2], s * .25 * (1 - g.give), k); for (let j = i ? RG : LG, e = j + 6; j < e; j++) p[j] *= 1 - k;
    }
  }
  function carried(dt) { // after the arms: the thing itself, by its lower corner in the mitten
    const g = grip, o = g.obj, size = o.userData.size, w = size[0], h = size[1], t = me.time, side = g.side, k0 = g.fresh ? 1 : 1 - exp(-dt * 16), fast = sat(speed / 14) * weight.run; gP.set(0, 0, 0);
    for (let i = 0; i < 2; i++) { gX.copy(PALM); if (!i) gX.x = -gX.x; gX.applyQuaternion(_q.copy(arms[i].q2).multiply(hands[i].quaternion)).add(arms[i].end); gP.addScaledVector(gX, i ? 1 - side : side); } gP.z += .34 * sin(PI * side); // from one hand to the other in front of him
    gN.copy(gEye).sub(gP).normalize(); gN.y = max(-.5, min(.5, gN.y)); gN.normalize(); gU.set(0, 1, 0).addScaledVector(gN, -gN.y).normalize(); gX.crossVectors(gU, gN);
    gO.set(gP.x, 0, gP.z - .1 * side).normalize(); if (g.give > .01) gO.lerp(gR.copy(gAt).sub(gP).normalize(), g.give).normalize(); // it stands off from his body, or points to the place
    const ax = gO.dot(gX), up = gO.dot(gU) * g.give, k = max(-1, min(1, ax / .35)), lean = max(-.75, min(.75, Math.atan2(up, abs(ax) + .15))) * k + .05 * sin(t * 1.7) + .1 * fast * sin(me.phase * TAU * 2);
    g.k += (k - g.k) * k0; g.lean += (lean - g.lean) * k0; const c = cos(g.lean), n = sin(g.lean); gO.copy(gX).multiplyScalar(c).addScaledVector(gU, n); gU.multiplyScalar(c).addScaledVector(gX, -n); gX.copy(gO);
    gP.addScaledVector(gX, g.k * (w / 2 - .09)).addScaledVector(gU, (h / 2 - .1) * (1 - .5 * g.give)); gQ.setFromRotationMatrix(_m.makeBasis(gX, gU, gN));
    if (g.stow > .001) { gO.set(.02, 1.09, cfg.extra === 'sack' ? -.555 : -.37).sub(CHEST).applyQuaternion(qC).add(pC); gP.lerp(gO, g.stow); gQ.slerp(_q.copy(qC).multiply(ON_BACK), g.stow); }
    o.position.copy(gP); if (g.fresh) o.quaternion.copy(gQ); else o.quaternion.slerp(gQ, 1 - exp(-dt * 20)); o.scale.setScalar(max(.01, smooth(0, .85, g.w)) * (o.userData.scale || 1)); g.fresh = false;
  }
  function heading() { const q = group.quaternion; return Math.atan2(2 * (q.w * q.y + q.x * q.z), 1 - 2 * (q.x * q.x + q.y * q.y)); }

  const api = {
    group, height: 1.8, setConfig, setState, update, _last: '',
    /** plays one gesture; returns how long it takes in seconds */
    emote(name) { if (!EMOTE[name]) return 0; emote = api._last = name; emoteT = 0; return LENGTH[name]; },
    hold, /** what is in his hand now, or null */ get holding() { return grip.on ? grip.obj : null; },
    get config() { return { ...cfg }; }, get state() { return state; },
    dispose() { group.removeFromParent(); for (const m of meshes) m.geometry.dispose(); loans.forEach(l => l.back()); loans = []; meshes = []; soft.dispose(); shiny.dispose(); soft.map = soft.normalMap = soft.userData.normal = shiny.map = null; /* the room keeps a list of its materials: leave no pictures in it */ blob.geometry.dispose(); blob.material.dispose(); skeleton.dispose(); },
    /** for tests: where the soles are, in his own space; what he feels */
    _feet: () => legs.map(l => l.end), _pose: pose, _touch: touch3, _me: me,
  };
  update(0); return api;
}

// ---------------------------------------------------------------- portraits for lists
let studio = null, studioTimer = 0, queue = Promise.resolve(); const portraits = new Map();
/** A head-and-shoulders picture as a data URL. One small renderer for all; it goes away again when nobody asks for a while. */
export function avatarThumb(config, size = 128) {
  const c = cleanAvatar(config); size = max(32, min(512, size | 0)); return studied(c, JSON.stringify(c) + size, size, a => { for (let i = 0; i < 4; i++) a.update(.05); }, .32, 1.47, 2.95, 1.43);
}
/** The same small studio: he has thrown up his mittens for joy, down to the belt, without a background. For the picture of a letter (card.js). */
export function avatarJoy(config, size = 640) { const c = cleanAvatar(config); return studied(c, 'joy' + JSON.stringify(c) + size, size, a => { a.emote('cheer'); for (let i = 0; i < 52; i++) a.update(1 / 60); }, .06, 1.42, 4.15, 1.44); }
/** And with a mitten at his lips: "nobody knows but us". For the invitation to say what one could not say aloud. */
export function avatarHush(config, size = 640, frames = 60, turn = .1) { const c = cleanAvatar(config); return studied(c, 'hush' + JSON.stringify(c) + [size, frames, turn], size, a => { a.emote('hush'); for (let i = 0; i < frames; i++) a.update(1 / 60); }, turn, 1.42, 3.7, 1.36); }
function studied(c, key, size, move, turn, eye, far, at) {
  if (portraits.has(key)) return portraits.get(key);
  const job = queue.then(() => new Promise(r => setTimeout(r, 0))).then(() => {
    if (!studio) { const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true }), scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(20, 1, .1, 20); renderer.setPixelRatio(1); renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.05;
      const k = new THREE.DirectionalLight('#ffe2b8', 3.4), r = new THREE.DirectionalLight('#8fb4ff', 1.5); k.position.set(1.6, 2.6, 2.4); r.position.set(-2.4, 1.4, -1.6); scene.add(k, r, new THREE.HemisphereLight('#fff0dc', '#6a4a3a', 1.5)); studio = { renderer, scene, camera }; }
    const { renderer, scene, camera } = studio, a = createAvatar(c, { room: false }); renderer.setSize(size, size, false); a.group.rotation.y = turn; a.group.userData.blob.visible = false; scene.add(a.group); move(a); camera.position.set(0, eye, far); camera.lookAt(0, at, 0); renderer.render(scene, camera);
    let url = renderer.domElement.toDataURL('image/webp', .9); if (!url.startsWith('data:image/webp')) url = renderer.domElement.toDataURL('image/png'); a.dispose();
    clearTimeout(studioTimer); studioTimer = setTimeout(() => { if (studio) { studio.renderer.dispose(); studio.renderer.forceContextLoss(); studio = null; } }, 4000); return url;
  });
  queue = job.catch(() => {}); portraits.set(key, job); job.catch(() => portraits.delete(key)); if (portraits.size > 80) portraits.delete(portraits.keys().next().value); return job;
}
