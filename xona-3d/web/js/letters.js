// Hidden envelopes in the room: folded paper with a wax seal, stuck to a surface. One draw call each, one for all the glints together.
// Extra to the contract: reveal() and plant() return promises (the flight is over); nearest(pos, true) looks at opened ones; pick(ray) for taps.
import * as THREE from 'three';

const W = .92, H = .62, GLINT = 25, MAX = 220, HAND = .9; // HAND: the one he carries is a little smaller
const V = (x, y, z) => new THREE.Vector3(x, y, z), Z = V(0, 0, 1), UP = V(0, 1, 0);
const ease = x => x < .5 ? 4 * x * x * x : 1 - (2 - 2 * x) ** 3 / 2, out = x => 1 - (1 - x) ** 3, sat = x => Math.min(1, Math.max(0, x));
const hash = s => { let n = 7; for (const c of String(s)) n = (n * 31 + c.charCodeAt(0)) | 0; return ((n >>> 0) % 1000) / 1000; };

/** Collects flat triangles with colours. */
class Shape {
  constructor() { this.p = []; this.c = []; }
  tri(a, b, c, col, ...cols) { this.p.push(...a, ...b, ...c); for (const k of [col, cols[0] || col, cols[1] || col]) this.c.push(k.r, k.g, k.b); return this; }
  quad(a, b, c, d, col) { return this.tri(a, b, c, col).tri(a, c, d, col); }
  build() {
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(this.p, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(this.c, 3));
    g.computeVertexNormals(); g.computeBoundingSphere(); return g;
  }
}
const tone = (c, k) => c.clone().multiplyScalar(k);

function seal(s, x, y, z, r) { // wax: an uneven rim, a dish and the game's star pressed into it
  const n = 18, wax = new THREE.Color('#8e1b1d'), rim = i => r * (1 + .07 * Math.sin(i * 2.1) + .05 * Math.sin(i * 3.7 + 1)), at = (i, k, h) => { i %= n; const a = i / n * Math.PI * 2; return [x + Math.cos(a) * rim(i) * k, y + Math.sin(a) * rim(i) * k, z + h]; };
  for (let i = 0; i < n; i++) {
    s.quad(at(i, 1, 0), at(i + 1, 1, 0), at(i + 1, .88, .03), at(i, .88, .03), tone(wax, .8));
    s.quad(at(i, .88, .03), at(i + 1, .88, .03), at(i + 1, .7, .018), at(i, .7, .018), tone(wax, 1.25));
    s.tri(at(i, .7, .018), at(i + 1, .7, .018), [x, y, z + .018], wax);
  }
  const gold = new THREE.Color('#e2ae4d'), star = i => { const a = Math.PI / 2 + i * Math.PI / 5, q = r * (i % 2 ? .24 : .58); return [x + Math.cos(a) * q, y + Math.sin(a) * q, z + .02]; };
  for (let i = 0; i < 10; i++) s.tri(star(i), star((i + 1) % 10), [x, y, z + .036], i % 2 ? gold : tone(gold, .72));
}
function body(s, col) {
  const w = W / 2, h = H / 2, z = .022, a = [-w, -h, 0], b = [w, -h, 0], c = [w, h, 0], d = [-w, h, 0], m = [0, -.03, z + .008], A = [-w, -h, z], B = [w, -h, z], C = [w, h, z], D = [-w, h, z];
  const dark = tone(col, .5), edge = tone(col, .72);
  s.quad(b, a, d, c, tone(col, .85)); s.quad(a, b, B, A, edge).quad(b, c, C, B, edge).quad(c, d, D, C, edge).quad(d, a, A, D, edge);     // back and sides
  s.tri(D, m, C, tone(col, .42));                                                                                                     // the inside, seen when it is open
  s.tri(A, m, D, tone(col, .86)).tri(B, C, m, tone(col, .8));                                                                          // side folds
  const f = [0, .035, z + .02], e = [0, .058, z + .012]; s.tri(A, B, f, tone(col, 1.02)); s.quad(A, f, e, [-w, -h + .022, z + .004], dark).quad(f, B, [w, -h + .022, z + .004], e, dark); // bottom fold with its shadow
}
/** A light edge round the one in his hand: a red envelope before a red carpet must be seen as well. */
function rim(s) {
  const w = W / 2, h = H / 2, k = .036, z = .011, c = new THREE.Color('#fbeecb'), a = [[-w, -h, z], [w, -h, z], [w, h, z], [-w, h, z]], b = [[-w - k, -h - k, z], [w + k, -h - k, z], [w + k, h + k, z], [-w - k, h + k, z]];
  for (let i = 0; i < 4; i++) { const j = (i + 1) % 4; s.quad(b[i], b[j], a[j], a[i], c); }
}
/** The flap hangs from the top edge at y = 0. */
function flap(s, col, withSeal) {
  const w = W / 2, tip = [0, -.4, .02], g = new THREE.Color('#d9a445'), z = .004, k = .035;
  s.tri([-w, 0, 0], tip, [w, 0, 0], tone(col, 1.14));
  s.quad([-w, 0, 0], [-w + k * 1.7, 0, z], [0, -.4 + k * 1.25, .02 + z], tip, g).quad(tip, [0, -.4 + k * 1.25, .02 + z], [w - k * 1.7, 0, z], [w, 0, 0], g); // gold edge
  s.quad([-w, -.012, -.012], [0, -.43, .004], [0, -.4, .012], [-w, 0, -.004], tone(col, .36)).quad([w, -.012, -.012], [w, 0, -.004], [0, -.4, .012], [0, -.43, .004], tone(col, .36));   // shadow under it
  if (withSeal) seal(s, 0, -.355, .024, .108);
}
function sheet(s, y) { // the letter itself, with a few written lines
  const w = W * .44, c = new THREE.Color('#f1e4c8'), i = new THREE.Color('#8a6748'), a = y, b = y - .5, z = .012;
  s.quad([-w, b, z], [w, b, z], [w, a, z], [-w, a, z], c).quad([w, b, z - .002], [-w, b, z - .002], [-w, a, z - .002], [w, a, z - .002], tone(c, .85));
  for (let n = 0; n < 4; n++) { const Y = a - .07 - n * .062, r = w * (n === 3 ? .2 : .8 - (n % 2) * .12); s.quad([-w * .82, Y, z + .002], [r, Y, z + .002], [r, Y + .012, z + .002], [-w * .82, Y + .012, z + .002], i); }
}
const top = (g, y = H / 2, turn = 0) => { g.rotateX(turn); g.translate(0, y, turn ? .012 : .02); return g; };
function join(...list) {
  const g = new THREE.BufferGeometry(); for (const k of ['position', 'normal', 'color']) { const a = []; for (const x of list) for (const v of x.attributes[k].array) a.push(v); g.setAttribute(k, new THREE.Float32BufferAttribute(a, 3)); } // (once per colour)
  list.forEach(x => x.dispose()); g.computeBoundingSphere(); return g;
}
function ringPicture() { // a thin gold ring with four ticks, like the game's round signs
  const c = document.createElement('canvas'), x = c.getContext('2d'); c.width = c.height = 128;
  for (const [color, wide, glow, blur] of [['rgba(46,18,4,.62)', 10, 'rgba(46,18,4,.6)', 5], ['#ffd175', 5, '#ffd175', 4]]) { // a dark rim under it: it must be seen on the white tablecloth too
    x.strokeStyle = color; x.lineWidth = wide; x.shadowColor = glow; x.shadowBlur = blur; x.beginPath(); x.arc(64, 64, 50, 0, 7); x.stroke();
    for (let i = 0; i < 4; i++) { x.beginPath(); x.moveTo(64 + Math.cos(i * Math.PI / 2) * 38, 64 + Math.sin(i * Math.PI / 2) * 38); x.lineTo(64 + Math.cos(i * Math.PI / 2) * 50, 64 + Math.sin(i * Math.PI / 2) * 50); x.stroke(); }
  } const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
const make = f => { const s = new Shape(); f(s); return s.build(); };

export function createLetters(world) {
  const group = new THREE.Group(); group.name = 'letters';
  const paper = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: .62, side: THREE.DoubleSide }), glass = new THREE.MeshBasicMaterial({ color: '#ffc861', transparent: true, fog: false }), bright = paper.clone();
  // A little of its own colour as light, so that nobody searches a black letter in a black corner; more while it is in front of the eyes.
  const glow = (m, k) => { m.onBeforeCompile = s => { s.fragmentShader = s.fragmentShader.replace('#include <emissivemap_fragment>', `#include <emissivemap_fragment>\ntotalEmissiveRadiance += vColor.rgb * ${k.toFixed(3)};`); }; m.customProgramCacheKey = () => 'letter' + k; };
  glow(paper, .035); glow(bright, .16);
  const kinds = new Map(), list = new Map(), flights = [], q = new THREE.Quaternion(), q2 = new THREE.Quaternion(), v = V(0, 0, 0), v2 = V(0, 0, 0), view = V(0, 0, 0), v3 = V(0, 0, 0), leap = V(0, 0, 0), v4 = V(0, 0, 0), best = { id: null, distance: 0 };

  function kind(color) { // shared shapes of one colour, made when first needed
    let key = /^#[0-9a-f]{6}$/i.test(color) ? color.toLowerCase() : '#a3262a';
    if (!kinds.has(key) && kinds.size >= 12) key = kinds.keys().next().value; // somebody sends odd colours: no endless shapes
    if (!kinds.has(key)) {
      const c = new THREE.Color(key), k = {}, lazy = (n, f) => Object.defineProperty(k, n, { configurable: true, get() { const g = f(); Object.defineProperty(k, n, { value: g }); return g; } });
      lazy('closed', () => join(make(s => body(s, c)), top(make(s => flap(s, c, true)))));
      lazy('held', () => join(make(s => body(s, c)), top(make(s => flap(s, c, true))), make(rim)));
      lazy('opened', () => join(make(s => body(s, c)), top(make(s => flap(s, c, false)), H / 2, -3.22), make(s => sheet(s, .52))));
      lazy('body', () => make(s => body(s, c))); lazy('flap', () => make(s => flap(s, c, true))); lazy('sheet', () => make(s => sheet(s, .25)));
      kinds.set(key, k);
    }
    return kinds.get(key);
  }

  /** Flat on the surface, a little crooked, one edge lifted: like tucked there by hand. */
  const right = V(0, 0, 0), basis = new THREE.Matrix4(); // (nothing is made anew here: while he looks for a place this happens in every picture)
  function place(o, pos, normal, r) {
    const n = v.fromArray(normal); if (n.lengthSq() < 1e-6) n.set(0, 1, 0); n.normalize();
    const flat = Math.abs(n.y) > .8; if (flat) v2.set(Math.sin(r * 6.28), 0, Math.cos(r * 6.28)); else v2.copy(UP); v2.addScaledVector(n, -n.dot(v2)).normalize();
    o.quaternion.setFromRotationMatrix(basis.makeBasis(right.crossVectors(v2, n), v2, n)).multiply(q.setFromAxisAngle(Z, flat ? 0 : (r - .5) * .7)).multiply(q.setFromAxisAngle(V(1, 0, 0), flat ? .16 : -.1));
    o.position.fromArray(pos).addScaledVector(n, flat ? .06 : .04);
  }

  // ---- on something that moves (limbs.js, by way of tree.js): the letter goes with it. Its own numbers are always the place it has when all is at rest
  const D = { x: 0, y: 0, z: 0 }; let tree; const hang = () => tree ??= world.scene?.getObjectByName('Tree')?.userData.hang ?? null;
  /** Where a place (at rest: x y z) is just now -> into */
  function now(pos, into) { const on = toyAt(pos[0], pos[1], pos[2]); if (on?.awake) return world.toys.now(on, pos[0], pos[1], pos[2], into); into.fromArray(pos); const h = hang(); if (h?.shift) { const w = on ?? h.where(pos[0], pos[1], pos[2]); if (w.k) { h.shift(w.k, w.out, D, w.lee); into.x += D.x; into.y += D.y; into.z += D.z; } } return into; }
  function ride(o) { if (swing(o) || !o.k) return; tree.shift(o.k, o.out, D, o.toy?.lee); if (D.x === 0 && D.y === 0 && D.z === 0 && !o.off) return; o.off = D.x !== 0 || D.y !== 0 || D.z !== 0; o.mesh.position.set(o.rest.x + D.x, o.rest.y + D.y, o.rest.z + D.z); }

  // ---- on a toy (toys.js): the letter swings with it; its numbers stay those of the toy at rest
  const P_ = [0, 0, 0], N_ = [0, 0, 0], swung = new THREE.Quaternion(), toyAt = (x, y, z) => world.toys?.of(x, y, z) ?? null;
  /** The letter's mesh goes where its toy is now. false: it is on none that swings by itself; one that hangs still goes with its bough: ride(). */
  function swing(o) { const t = o.toy; if (!t || !t.awake && !o.swung) return false; o.swung = t.awake; world.toys.now(t, o.rest.x, o.rest.y, o.rest.z, o.mesh.position); o.mesh.quaternion.copy(swung.fromArray(t.q)).multiply(o.turn); world.toys.now(t, o.side.x, o.side.y, o.side.z, o.normal, true); return t.awake; }
  /** and a direction there */
  function nowSide(pos, side, into) { const t = toyAt(pos[0], pos[1], pos[2]); return t ? world.toys.now(t, side[0], side[1], side[2], into, true) : into.fromArray(side); }

  // ---- glints: one cloud of points ----
  const pic = document.createElement('canvas'); pic.width = pic.height = 64; { // a small star of light
    const x = pic.getContext('2d'), g = x.createRadialGradient(32, 32, 0, 32, 32, 30); g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(.16, 'rgba(255,240,205,.55)'); g.addColorStop(.5, 'rgba(255,214,130,.12)'); g.addColorStop(1, 'rgba(255,200,110,0)');
    x.fillStyle = g; x.fillRect(0, 0, 64, 64); x.fillStyle = '#fff'; x.beginPath(); for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4, R = i % 2 ? 3 : 31; x.lineTo(32 + Math.sin(a) * R, 32 + Math.cos(a) * R); } x.fill();
  }
  const gg = new THREE.BufferGeometry(), gp = new Float32Array(MAX * 3), gc = new Float32Array(MAX * 3); gg.setAttribute('position', new THREE.BufferAttribute(gp, 3)); gg.setAttribute('color', new THREE.BufferAttribute(gc, 3)); gg.setDrawRange(0, 0);
  const tex = new THREE.CanvasTexture(pic); tex.colorSpace = THREE.SRGBColorSpace;
  const glints = new THREE.Points(gg, new THREE.PointsMaterial({ size: 1.15, map: tex, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, fog: false })); glints.frustumCulled = false; glints.renderOrder = 5; group.add(glints);

  // ---- the one in his hand while he looks for a place, and the one mark at that place: a ring round a faint golden shape (no paper, no seal), so that nobody sees two letters ----
  let hand = null;
  /** The envelope he holds (avatar.hold): always the same one, its paper follows the colour. */
  function inHand(color) { if (!hand) { hand = new THREE.Mesh(undefined, bright); hand.name = 'letter in his hand'; hand.userData.scale = HAND; hand.userData.size = [W * HAND, H * HAND]; } hand.geometry = kind(color).held; return hand; }
  const ghostMesh = new THREE.Mesh(undefined, glass); ghostMesh.visible = false; ghostMesh.renderOrder = 4; group.add(ghostMesh);
  const halo = new THREE.Sprite(new THREE.SpriteMaterial({ map: ringPicture(), transparent: true, depthTest: false, depthWrite: false, fog: false })); halo.renderOrder = 6; halo.visible = false; group.add(halo); // finds the eye even when the envelope is small and far
  function ghost(pos, normal, color) {
    const was = ghostMesh.visible; ghostMesh.visible = halo.visible = !!pos; if (hang()?.rests) { const at = pos && (pos.toArray ? pos.toArray() : pos), w = at ? toyAt(...at) ?? tree.where(...at) : null; /* a toy knows its own bough; where() would not find it while it swings */ tree.rests('ghost', w ? w.k : 0, w ? w.out : 0); } if (!pos) return; v3.copy(ghostMesh.position);
    ghostMesh.geometry = kind(color).closed; { const P = pos.toArray ? pos.toArray() : pos, N = normal.toArray ? normal.toArray() : normal; place(ghostMesh, now(P, v4).toArray(P_), nowSide(P, N, v4).toArray(N_), .5); } if (!was) leap.set(0, 0, 0); else if (v3.sub(ghostMesh.position).lengthSq() > 1.4) leap.add(v3); // after a leap to another thing the ring glides there: update()
  }

  // ---- on a curtain: what is drawn there may have been changed since the letter was hidden. So it is laid on the cloth as it is now, once the drawn shapes can be asked; its own numbers stay
  const sewn = [], curtains = (world.colliders?.boxes ?? []).filter(b => b.tag === 'Curtain');
  function lay(o) { v.copy(o.rest).addScaledVector(o.side, .6); const h = world.raycast(v, v2.copy(o.side).negate(), 1.4), d = h ? .6 - h.distance + .04 : 0; if (Math.abs(d) < .02) return; o.rest.addScaledVector(o.side, d); if (!o.shine) o.mesh.position.copy(o.rest); /* also under one that is just being opened: its open sheet stays there */ }

  const add = l => {
    const m = new THREE.Mesh(l.opened ? kind(l.color).opened : kind(l.color).closed, paper), r = hash(l.id); place(m, l.pos, l.normal, r); m.receiveShadow = true; group.add(m);
    const o = { id: l.id, color: l.color, opened: !!l.opened, mesh: m, phase: r * 9, normal: V(...l.normal).normalize(), busy: false, rest: m.position.clone(), turn: m.quaternion.clone(), side: V(...l.normal).normalize(), toy: toyAt(...l.pos), swung: true, k: 0, out: 0, off: false }; swing(o); if (hang()?.where) { const w = o.toy ?? tree.where(...l.pos); o.k = w.k; o.out = w.out; tree.rests?.(l.id, o.k, o.out); ride(o); } if (curtains.some(b => Math.abs(l.pos[0] - b.c[0]) < b.h[0] + .5 && Math.abs(l.pos[1] - b.c[1]) < b.h[1] && Math.abs(l.pos[2] - b.c[2]) < b.h[2] + 1.2) && (Math.abs(l.normal[1]) < .5 || l.pos[1] < 6)) sewn.push(o); list.set(l.id, o); return o;
  };
  function drop(id) { const o = list.get(id); if (o) { tree?.rests?.(id, 0, 0); group.remove(o.mesh); list.delete(id); } }
  function setLetters(all) {
    const keep = new Set(all.map(l => l.id)); for (const id of [...list.keys()]) if (!keep.has(id)) drop(id);
    for (const l of all) { const o = list.get(l.id); if (!o) add(l); else if (o.opened !== !!l.opened && !o.busy) { o.opened = !!l.opened; o.mesh.geometry = o.opened ? kind(o.color).opened : kind(o.color).closed; } }
  }
  function nearest(pos, opened = false) {
    let d = Infinity, id = null; for (const o of list.values()) if (o.opened === opened && !o.busy) { const x = o.mesh.position.distanceToSquared(pos); if (x < d) { d = x; id = o.id; } }
    if (id === null) return null; best.id = id; best.distance = Math.sqrt(d); return best;
  }
  /** The letter a tap means: close to the line of sight. */
  function pick(ray, reach, from, d = .75) {
    let id = null; for (const o of list.values()) { if (o.busy || o.mesh.position.distanceTo(from) > reach) continue; const x = ray.distanceToPoint(o.mesh.position); if (x < d) { d = x; id = o.id; } } return id;
  }

  // ---- flights ----
  /** The envelope leaves its place, comes to the eyes, the seal breaks, the sheet slides out. */
  function reveal(id) {
    const o = list.get(id); if (!o) return Promise.resolve();
    const k = kind(o.color), g = new THREE.Group(), b = new THREE.Mesh(k.body, bright), f = new THREE.Mesh(k.flap, bright), s = new THREE.Mesh(k.sheet, bright); f.position.set(0, H / 2, .02); g.add(b, s, f);
    g.position.copy(o.mesh.position); g.quaternion.copy(o.mesh.quaternion); o.busy = true; o.mesh.visible = false; group.add(g);
    return new Promise(done => flights.push({ t: 0, long: 1.9, g, p: g.position.clone(), q: g.quaternion.clone(), step(x) {
      const cam = world.camera, half = Math.tan(cam.fov * Math.PI / 360), wide = 2 * .8 * half * Math.min(1, cam.aspect), size = Math.min(wide * .7 / W, .5), t = ease(sat(x / .85));
      cam.getWorldDirection(view); v.copy(cam.position).addScaledVector(view, .8).addScaledVector(v2.setFromMatrixColumn(cam.matrixWorld, 1), -.06); g.position.lerpVectors(this.p, v, t).addScaledVector(UP, Math.sin(t * Math.PI) * .5 * (1 - t));
      q.copy(cam.quaternion).multiply(q2.setFromAxisAngle(UP, (1 - t) * Math.PI * 2)); g.quaternion.slerpQuaternions(this.q, q, sat(t * 1.6)); g.scale.setScalar(1 + (size - 1) * t);
      const a = out(sat((x - .95) / .4)); f.rotation.x = -a * 3.3; f.position.z = .02 - a * .02; s.position.set(0, out(sat((x - 1.25) / .5)) * .34, a > .5 ? .003 : .002); s.visible = a > .1;
      if (x > 1.72 && !this.told) { this.told = true; done(); }
    }, end() { group.remove(g); o.busy = false; o.opened = true; o.mesh.geometry = k.opened; o.mesh.visible = true; } }));
  }
  /** From his hand to its hiding place. `from`: the thing he holds (it starts exactly there, turned the same way) or a point. It stops before the place and is then pushed in. */
  function plant(l, from) {
    drop(l.id); const o = add(l), m = o.mesh, to = m.position.clone(), turn = m.quaternion.clone(), a = V(0, 0, 0), qa = turn.clone(), size = V(.3, .3, .3); o.busy = o.shine = true;
    if (from.isObject3D) { from.updateWorldMatrix(true, false); from.matrixWorld.decompose(a, qa, size); } else a.copy(from);
    const before = to.clone().addScaledVector(o.normal, .42), far = a.distanceTo(before), fly = Math.min(1.25, .45 + far * .07), high = Math.min(1.3, .12 + far * .1), s0 = size.x; m.position.copy(a); m.quaternion.copy(qa); m.scale.setScalar(s0);
    return new Promise(done => flights.push({ t: 0, long: fly + .34, step(x) { if (o.toy) { o.swung = true; const p0 = v3.copy(m.position), q0 = q2.copy(m.quaternion); swing(o); to.copy(m.position); turn.copy(m.quaternion); before.copy(to).addScaledVector(o.normal, .42); m.position.copy(p0); m.quaternion.copy(q0); } const t = ease(sat(x / fly)), k = ease(sat((x - fly + .06) / .34)); m.position.lerpVectors(a, before, t).addScaledVector(UP, Math.sin(t * Math.PI) * high).lerp(to, k); m.quaternion.slerpQuaternions(qa, turn, sat(t * 1.15)); m.scale.setScalar(s0 + (1 - s0) * t); }, end() { m.position.copy(to); m.quaternion.copy(turn); m.scale.setScalar(1); o.busy = o.shine = false; done(); } }));
  }

  let pointed = null; const point = id => { pointed = id; }; // the ring round one letter he has not opened, seen from afar
  function update(dt, t, playerPos) {
    if (sewn.length && world.rays?.done) for (const o of sewn.splice(0)) lay(o);
    for (let i = flights.length - 1; i >= 0; i--) { const f = flights[i]; f.t += dt; f.step(f.t); if (f.t >= f.long) { flights.splice(i, 1); f.end(); } }
    if (ghostMesh.visible) { const w = .5 + .5 * Math.sin(t * 4); glass.opacity = .2 + .16 * w; halo.position.copy(ghostMesh.position).add(leap.multiplyScalar(Math.exp(-dt * 17))); const far = halo.position.distanceTo(world.camera.position); halo.scale.setScalar(Math.max(Math.min(1.4, Math.max(1.05, far * .27)), far * .105) * (1 + .08 * w)); halo.material.opacity = 1 - .22 * w; }
    else { const o = pointed ? list.get(pointed) : null, w = .5 + .5 * Math.sin(t * 4); halo.visible = !!o && !o.busy && !o.opened; if (halo.visible) { halo.position.copy(o.mesh.position); halo.scale.setScalar(Math.max(1.5, o.mesh.position.distanceTo(world.camera.position) * .085) * (1 + .1 * w)); halo.material.opacity = 1 - .3 * w; } }
    let n = 0;
    for (const o of list.values()) {
      if (!o.busy) ride(o);
      if (o.opened || (o.busy && !o.shine) || n >= MAX) continue; const d = o.mesh.position.distanceTo(playerPos); if (d > GLINT) continue;
      const tw = o.shine ? 1 : Math.max(0, Math.sin(t * 1.9 + o.phase)), b = sat((GLINT - d) / 9) * (.16 + .84 * tw * tw * tw * tw), i = n++ * 3, p = o.mesh.position;
      gp[i] = p.x + o.normal.x * .2; gp[i + 1] = p.y + o.normal.y * .2; gp[i + 2] = p.z + o.normal.z * .2; gc[i] = b; gc[i + 1] = b * .86; gc[i + 2] = b * .58;
    }
    gg.setDrawRange(0, n); glints.visible = n > 0; if (n) gg.attributes.position.needsUpdate = gg.attributes.color.needsUpdate = true;
  }
  return { group, setLetters, ghost, point, inHand, now, nowSide, nearest, pick, update, reveal, plant, remove: drop, has: id => list.has(id), get flying() { return flights.length > 0; } };
}
