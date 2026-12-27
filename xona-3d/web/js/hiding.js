// The picture for "Shu yerga yashiramizmi?": where he stands with the letter in his hand, and from where one looks at him and the place together.
// Pure geometry, asked once per question (a few hundred rays, about a millisecond): app.js moves nobody until the player says yes.
import * as THREE from 'three';
import { solidsOf } from './player.js';

const NONE = { boxes: [] }, TALL = 2.15, UP_REACH = 4.4, V = () => new THREE.Vector3(), clamp = (x, a, b) => Math.min(b, Math.max(a, x));
const RINGS = [1.35, 1.15, 1.6, .95, 1.95], SIDES = 20, ROUND = 24, HEIGHTS = [.3, .16, .48, .04, .7, .95, 1.15], ROOMY = [1, 1.3, .8, .64];
const c = V(), d = V(), e = V(), dir = V(), right = V(), up = V(), look = V(), way = V(), way2 = V();

/** Does the bow of a present hide what the eye sees `far` away in this direction? A letter beside it would be half behind it too. */
export const behindBow = (world, eye, dir, far) => solidsOf(world.bows ?? NONE).ray(eye.x, eye.y, eye.z, dir.x, dir.y, dir.z, far, .2) < far;
/** Is this place hidden behind him or behind the letter in his hand, or right under his feet? */
export function inTheWay(eye, place, feet, thing) {
  if (covers(eye, place, feet) < .5 || (Math.hypot(place.x - feet.x, place.z - feet.z) < .55 && place.y > feet.y - .5 && place.y < feet.y + TALL)) return true; if (!thing) return false;
  c.setFromMatrixPosition(thing.matrixWorld).sub(eye); d.copy(place).sub(eye); const l = d.length() || 1, t = c.dot(d) / l; return t < l && c.addScaledVector(d, -t / l).length() < .42;
}
/** Does a letter lie on the thing here (three of its corners touch, or its middle and both ends of one of its middle lines, as on a pole or a branch), and can anybody come to it: he from where he is, or from a floor or a seat near by? pos, normal: arrays, copied from the ray before */
const CORNERS = [[.4, .27], [-.4, .27], [.4, -.27], [-.4, -.27], [.4, 0], [-.4, 0], [0, .27], [0, -.27], [.22, 0], [-.22, 0], [0, .22], [0, -.22]];
export function lies(world, player, pos, normal) {
  const n = look.fromArray(normal).normalize(), p = way.fromArray(pos); if (Math.abs(n.y) > .8) up.set(0, 0, -1); else up.set(0, 1, 0); up.addScaledVector(n, -n.dot(up)).normalize(); right.crossVectors(up, n); // the letter as letters.js lays it down
  const far = Math.hypot(p.x - player.pos.x, p.y - player.pos.y - 1.2, p.z - player.pos.z); /* from afar he can choose a place above the reach of whoever stands below it */ if (far > 4.6) { let near = false; const s = player.solids; for (let i = 0; i < 20 && !near; i++) { const a = i * .628, r = i < 10 ? 1.35 : 2.3, x = p.x + Math.sin(a) * r, z = p.z + Math.cos(a) * r, y = s.floorAt(x, z, p.y + .55, p.y - (far > 14 ? 12 : 45)); near = y > -Infinity && (Math.abs(n.y) > .8 || Math.sin(a) * n.x + Math.cos(a) * n.z > 0) && s.free(x, y + .02, z); } if (!near && !climbs(s, p, n)) return false; }
  let on = 0, set = 0; dir.copy(n).negate(); const rests = i => { d.copy(p).addScaledVector(n, .6).addScaledVector(right, CORNERS[i][0]).addScaledVector(up, CORNERS[i][1]); return !!world.raycast(d, dir, .92); };
  for (let i = 0; i < 4; i++) if (rests(i)) { on++; set |= 1 << i; } if (on > 2) return true; if (on === 2 && set !== 6 && set !== 9) return false; /* one side of it hangs over an edge */ return rests(8) && rests(9) && rests(10) && rests(11) && ((rests(4) && rests(5)) || (rests(6) && rests(7)));
}
/** Is the thing behind this place one that he can climb? */
function climbs(solids, p, n) { solids.near(p.x - .5, p.y - .5, p.z - .5, p.x + .5, p.y + .5, p.z + .5); for (let i = 0; i < solids.count; i++) { const q = solids.list[i]; if (q.scale && solids.rayOne(q, p.x + n.x * .6, p.y + n.y * .6, p.z + n.z * .6, -n.x, -n.y, -n.z, 1.1, .1) >= 0) return true; } return false; }
/** The shortest distance between the line eye -> place and his upright axis, when he is the nearer of the two; otherwise Infinity. */
export function covers(eye, place, feet, tall = TALL) {
  const dx = place.x - eye.x, dy = place.y - eye.y, dz = place.z - eye.z, flat = dx * dx + dz * dz; let best = Infinity;
  const t = flat > 1e-6 ? ((feet.x - eye.x) * dx + (feet.z - eye.z) * dz) / flat : 0; if (t <= .02 || t >= .97) return best;
  const y = eye.y + dy * t, off = Math.hypot(eye.x + dx * t - feet.x, eye.z + dz * t - feet.z), over = y > feet.y + tall ? y - feet.y - tall : y < feet.y ? feet.y - y : 0; return Math.hypot(off, over);
}

/**
 * world: raycast (what is seen), bows (what is seen as well, but no place for a letter: boxes); solids: the hard shapes; place, normal: Vector3; player: { pos, yaw }; eye: where the camera is now (the picture should be recognised);
 * fov (degrees), aspect, free: { top, bottom } = the part of the height without signs (0..1); others: feet of other figures.
 * -> { stand: Vector3 | null (null: he stays where he is), hold: null | what he holds on to there, hand over hand, for cling() and avatar.update(), yaw, from, at: Vector3, up: how far the picture moves up, seen: he is in it }
 */
export function picture({ world, solids, place, normal, player, eye, fov, aspect, free, others = [] }) {
  const n = normal, half = Math.tan(fov * Math.PI / 360), tall = free.bottom - free.top, front = place.clone().addScaledVector(n, .16), base = player.pos; let best = null, tight = false; // tight: a narrow corner, less air round the lens will do
  way.copy(eye).sub(place).setY(0).normalize();
  const across = e.set(n.z, 0, -n.x).lengthSq() > .1 ? e.normalize().clone() : new THREE.Vector3(1, 0, 0), flat = n.y > .75, high = new THREE.Vector3().crossVectors(n, across), edges = [[.36, .2], [-.36, .2], [.36, -.2], [-.36, -.2], [0, .55], [0, -.55], [.6, 0], [-.6, 0]].map(([x, y]) => front.clone().addScaledVector(across, x).addScaledVector(high, y)); // the corners of the letter, and the ring round it
  const bows = solidsOf(world.bows ?? NONE), clear = (a, b, slack = .1) => { d.copy(b).sub(a); const l = d.length(); return l < .05 || !world.raycast(a, d.divideScalar(l), Math.max(.01, l - slack)) && bows.ray(b.x, b.y, b.z, -d.x, -d.y, -d.z, l) >= l; };

  /** The best view of one arrangement: his feet, the place. */
  function view(feet, near, bonus, hold = null) {
    const hx = place.x - feet.x, hz = place.z - feet.z, h = Math.hypot(hx, hz) || 1, head = c.copy(feet).setY(feet.y + 1.45).clone(), him = [[0, 1.85], [.28, 1.5], [-.28, 1.5], [0, .8]].map(([s, y]) => new THREE.Vector3(feet.x + hz / h * s, feet.y + y, feet.z - hx / h * s)), arm = place.clone().addScaledVector(n, .28).sub(e.set(feet.x, feet.y + 1.3, feet.z)), hand = arm.clone().setLength(Math.min(arm.length() - .05, .85)).add(e), held = near ? [[0, 0], [.24, .12], [-.24, .12], [.24, -.12], [-.24, -.12]].map(([s, y]) => new THREE.Vector3(hand.x + hz / h * s, hand.y + y, hand.z - hx / h * s)) : [], target = V(), kx = half * aspect * .86, ky = half * tall;
    for (let i = 0; i < ROUND; i++) for (const el of HEIGHTS) {
      if (!near && el > .48) continue; // from high above he would be a dot on the floor
      const a = i / ROUND * Math.PI * 2, k = Math.cos(el); dir.set(Math.sin(a) * k, Math.sin(el), Math.cos(a) * k); const face = dir.dot(n); if (face < .12) continue;
      // what must be in the picture: his feet, his hat, the place with some room round it. How far away is the nearest point from which all of it is seen, and what lies in its middle?
      look.copy(dir).negate(); right.crossVectors(look, e.set(0, 1, 0)).normalize(); up.crossVectors(right, look); let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
      const add = (x, y, z, r) => { d.set(x - place.x, y - place.y, z - place.z); const u = d.dot(right), w = d.dot(up), q = d.dot(dir); x0 = Math.min(x0, u - r - q * kx); x1 = Math.max(x1, u + r + q * kx); y0 = Math.min(y0, w - r - q * ky); y1 = Math.max(y1, w + r + q * ky); };
      add(place.x, place.y, place.z, near ? .7 : .8); add(feet.x, feet.y, feet.z, .12); add(feet.x, feet.y + TALL, feet.z, .15); for (const s of [.55, -.55]) add(feet.x + right.x * s, feet.y + 1, feet.z + right.z * s, .1);
      const fit = Math.max((y1 - y0) / (2 * ky), (x1 - x0) / (2 * kx), near ? 3.6 : 4.6) * (flat && near ? 1.3 : 1); target.copy(place).addScaledVector(right, (x0 + x1) / 2).addScaledVector(up, (y0 + y1) / 2);
      for (const roomy of ROOMY) {
        const want = fit * roomy * 1.06; if (want > 24 || (roomy < .8 && !(near && tight))) continue; // on a floor, a table or a seat: a little further back and lower, so that the room behind tells where it is
        c.copy(target).addScaledVector(dir, want);
        const start = e.copy(front).addScaledVector(n, tight ? 0 : .3), free = way2.copy(c).sub(start), l = free.length(); free.divideScalar(l); if ((!tight && solids.ray(start.x, start.y, start.z, free.x, free.y, free.z, l + .3, .3) < l) || world.raycast(start, free, l + (tight ? .15 : .35)) || bows.ray(start.x, start.y, start.z, free.x, free.y, free.z, l + .3, .15) < l + .3) continue; // nothing between, and some air round the lens
        if (solids.floorAt(c.x, c.z, c.y + .3, c.y - .35) > -Infinity) continue;
        const off = covers(c, place, feet); if (off < (tight ? .5 : .72) || !clear(c, front)) continue;
        let part = 0, ring = 0, hid = 0; for (let k = 0; k < 8; k++) if (clear(c, edges[k])) { if (k < 4) part++; else ring++; } if (part < 2 && !tight) continue; const seen = clear(c, head, .3); if (!seen && near) continue; if (others.some(o => covers(c, place, o) < .7 || covers(c, head, o) < .5 || Math.hypot(c.x - o.x, c.z - o.z) < 1.2)) continue;
        if (seen) for (const q of him) if (!clear(c, q, .3)) hid++; for (const q of held) if (!clear(c, q, .12)) hid += .7; // a bow or the edge of a present before his hat, his face, his coat, the letter in his hand
        const along = (dir.x * hx + dir.z * hz) / h; // 0 = from the side, > 0 = over the place into his face, < 0 = over his shoulder
        const score = bonus - (4 - part) * .7 - (4 - ring) * .2 - hid * .7 + Math.min(face, flat ? .46 : .75) * 1.5 - Math.abs(along - .2) * 1.1 + (dir.x * way.x + dir.z * way.z) * .3 - Math.abs(el - .26) * (near ? .7 : .55) - Math.abs(roomy - 1) * 1.6 + (seen ? 1 : 0) + Math.min(off, 1.4) * .3 - (near ? 0 : c.distanceTo(place) * .12);
        if (!best || score > best.score) best = { score, stand: near ? feet.clone() : null, hold, seen, from: c.clone(), at: target.clone() };
        break;
      }
    }
  }

  /** Beside the place, on the thing it is on: the letter in one hand, the other one holds. */
  function holds() {
    const l = Math.hypot(n.x, n.z) || 1, nx = n.x / l, nz = n.z / l, all = []; let on = null, near = 2.4; c.copy(place).addScaledVector(n, 1.5); solids.near(place.x - 1.2, place.y - .3, place.z - 1.2, place.x + 1.2, place.y + .3, place.z + 1.2);
    for (let i = 0; i < solids.count; i++) { const q = solids.list[i], t = q.scale ? solids.rayOne(q, c.x, c.y, c.z, -n.x, -n.y, -n.z, near, .1) : -1; if (t >= 0) { near = t; on = q; } } if (!on) return all; // what is it? Only a thing he can climb
    for (const side of [1, -1, .8, -.8, 1.15, -1.15]) for (const drop of [1.2, 1, 1.45]) {
      let x = place.x + nz * side + nx * .5, y = place.y - drop, z = place.z - nx * side + nz * .5, wx = nx, wz = nz, ok = false;
      for (let i = 0; i < 3; i++) { ok = solids.contact(on, x, y + .05, z, .9, 1.75) > 0 && Math.abs(solids.ny) < .6; if (!ok) break; const h = Math.hypot(solids.nx, solids.nz), far = .9 - solids.depth; wx = solids.nx / h; wz = solids.nz / h; x += wx * (.41 - far) / h; z += wz * (.41 - far) / h; } // his chest an arm's bend away from it, see player.js
      if (!ok || wx * nx + wz * nz < .5 || !solids.free(x, y, z) || solids.floorAt(x, z, y + .5, y - .3) !== -Infinity || !bows.free(x, y, z) || player.behind?.(on, x, y, z) || others.some(o => Math.hypot(o.x - x, o.z - z) < 1.1 && Math.abs(o.y - y) < 2)) continue; e.set(x, y + 1.3, z); if (!clear(e, front)) continue;
      const edge = solids.floorAt(x - wx * .9, z - wz * .9, y + 2.9, y + .2) !== -Infinity; // so near the top he would pull himself up at once
      all.push({ pos: V().set(x, y, z), yaw: Math.atan2(-wx, -wz), score: -Math.abs(Math.abs(side) - 1) - Math.abs(drop - 1.2) * .5 - edge * .6, state: 'scale', wallOn: on, wnx: wx, wnz: wz, lean: Math.asin(clamp(solids.ny, -.6, .6)), grip: 0, hold: null }); if (!edge) break;
    }
    return all;
  }

  // Beside the place, near enough to touch it: on the same height, kneeling, or with a stretched arm. Never far above or below where he is now.
  const spots = [];
  for (const r of RINGS) for (let i = 0; i < SIDES; i++) {
    const a = i / SIDES * Math.PI * 2, x = place.x + Math.sin(a) * r, z = place.z + Math.cos(a) * r; if (n.y < .75 && (Math.sin(a) * n.x + Math.cos(a) * n.z) * r < .75 * Math.hypot(n.x, n.z) && n.y > -.6) continue; // before a wall, not in it
    const y = solids.floorAt(x, z, place.y + .55, place.y - UP_REACH); if (y === -Infinity || y - base.y > 3.3 || base.y - y > 4.5 || !solids.free(x, y + .02, z)) continue; if (others.some(o => Math.hypot(o.x - x, o.z - z) < 1.1 && Math.abs(o.y - y) < 2)) continue;
    e.set(x, y + 1.2, z); if (!clear(e, front)) continue; const up = place.y - y;
    spots.push({ feet: V().set(x, y, z), score: -Math.abs(r - 1.35) * .8 - (up > 1.7 ? (up - 1.7) * .5 : 0) - (up < .4 ? .15 : 0) - Math.hypot(base.x - x, base.z - z) * .03 - Math.abs(base.y - y) * .08 - (bows.free(x, y, z) ? 0 : 1) });
  }
  spots.sort((a, b) => b.score - a.score); const tried = [];
  if (n.y < .6 && n.y > -.5 && !spots.some(s => place.y - s.feet.y < 3)) for (const h of holds()) view(h.pos, true, 1.7 + h.score, h); // too high to reach from the ground: he hangs beside it on the same thing, for he can climb there
  if (!best) for (const s of spots) { if (tried.length >= 9) break; if (tried.some(t => t.distanceToSquared(s.feet) < .3)) continue; tried.push(s.feet); view(s.feet, true, 1.5 + s.score); }
  if (!best) view(base, false, 0);                                      // too high or too far: he stays where he is and stretches toward it, small below
  if (!best) { tight = true; for (const f of tried) { view(f, true, 0); if (best) break; } if (!best) view(base, false, 0); }
  if (!best) { // not even that: the place alone, from where the view on it is longest
    let most = 0; for (let i = 0; i < ROUND; i++) for (const el of [.3, .05, .6, .95, 1.3, -.3, -.7]) {
      const a = i / ROUND * Math.PI * 2; dir.set(Math.sin(a) * Math.cos(el), Math.sin(el), Math.cos(a) * Math.cos(el)); const face = dir.dot(n); if (face < .1) continue;
      const long = Math.min(5, world.raycast(front, dir, 5.4)?.distance - .35 || 5); let good = long * (.6 + .4 * Math.min(1, face * 1.6)); const from = c.copy(front).addScaledVector(dir, Math.max(.6, long)).clone(), chest = up.copy(base).setY(base.y + 1.2), apart = look.copy(chest).sub(from).angleTo(right.copy(place).sub(from)); /* and if one can, him as well */ const seen = apart < half * aspect * .9 && look.length() > 1.6 && covers(from, place, base) > .5 && clear(from, chest, .5); if (seen) good += 4; if (good > most) { most = good; best = { stand: null, seen, from, at: seen ? place.clone().lerp(chest, .45) : place.clone() }; }
    }
    best ||= { stand: null, seen: false, from: place.clone().addScaledVector(n, 2), at: place.clone() };
  }
  if (best.hold) return { stand: best.stand, hold: best.hold, seen: true, yaw: best.hold.yaw, from: best.from, at: best.at, up: .5 - (free.top + free.bottom) / 2 };
  const feet = best.stand || base, yaw = Math.atan2(place.x - feet.x, place.z - feet.z), side = Math.atan2(best.from.x - feet.x, best.from.z - feet.z) - yaw, turn = Math.atan2(Math.sin(side), Math.cos(side));
  return { stand: best.stand, hold: null, seen: best.seen, yaw: yaw + clamp(turn, -.38, .38), from: best.from, at: best.at, up: .5 - (free.top + free.bottom) / 2 };
}

/** He holds on there, hand over hand, as if he had climbed up himself. stand: what picture() gave as `hold`. Without a hold (something has moved) he drops to whatever is below, as usual. */
export function cling(player, { pos, yaw, wnx, wnz }) {
  player.teleport(pos, yaw); player.x = player.ox = pos.x; player.y = player.oy = pos.y; player.z = player.oz = pos.z; player.grounded = false; player.nx0 = 1e9; player.look(); player.wnx = wnx; player.wnz = wnz; player.startWall(true); player.pos.copy(pos); player.name();
}

/** Where the camera can stand before his face: the free direction nearest to `yaw`. -> { yaw, room: how far away it may be, up to `far` } */
export function facing(world, solids, feet, yaw, far) {
  const best = { yaw, room: 0 }, bows = solidsOf(world.bows ?? NONE), long = (a, side, y) => { d.set(feet.x + Math.cos(a) * side, feet.y + y, feet.z - Math.sin(a) * side); return Math.min(world.raycast(d, dir, far + .3)?.distance - .3 || far, bows.ray(d.x, d.y, d.z, dir.x, dir.y, dir.z, far, .1)); }; c.copy(feet).y += 1.2;
  for (let i = 0; i < 16; i++) {
    const a = yaw + (i % 2 ? 1 : -1) * Math.ceil(i / 2) * .39; dir.set(Math.sin(a), .28, Math.cos(a)).normalize(); const l = Math.min(solids.ray(c.x, c.y, c.z, dir.x, dir.y, dir.z, far, .3), long(a, 0, 1.2), long(a, .3, 1.5), long(a, -.3, 1.5), long(a, 0, 1.9), long(a, 0, .6)); // nothing before his face, his hat, his coat
    if (l > best.room + .3) { best.room = l; best.yaw = a; } if (l >= far * .98) break;
  }
  return best;
}
