// Third-person camera: follows softly, never inside furniture or walls, looks up the tree near the trunk (the game's LookUp.cs:
// it goes down only to just above the ground and tilts up instead, so that he stays in the picture).
// yaw: where it looks (forward = sin yaw, 0, cos yaw), the same number player.update wants. pitch > 0 = from above.
// The middle of the picture always points where `pitch` says: when the lens cannot go lower (floor, table top) it stays there and only tilts up; he slides out at the lower edge.
// Free look (the eye button), see free(): the camera turns round him, `forward` stays. player.update gets `forward`, never `yaw`.
import { solidsOf } from './player.js';

export const VIEW = {
  near: 5, far: 14, start: 6.6, portrait: 1.22, fovLow: 50, fovWide: 55, fovTall: 72, // distance limits; on a narrow screen that much further back; field of view of a phone on its side, 16:10, a narrow window
  eye: 1.75, pitch: .3, top: 1.22, up: 1.42, lowest: -.6, above: .87, ahead: .075, // the point it looks at above his feet; usual pitch; steepest view down; steepest view up; lowest orbit, where nothing is below; over the ground (a little more than `soft`, or the floor would push it closer); this much upwards, so that he stands under the middle and the way ahead is in sight
  swing: .3, swingCalm: .1, swingRate: 4,                                      // on a toy: it goes along with so much of the swing (less motion wanted: less), so quickly (1/s)
  bob: .85, bobRate: 1.6,                                                     // so much of a branch's dip under him the lens leaves out at first; it comes after at this rate (1/s)
  foot: .5, sinkRate: 20, sinkBack: 4,                                         // on a toy and after leaping off it: his chest is never lower in the picture than this (1: its lower edge), or the lens sinks after him; so quickly, and up again (1/s)
  fat: .32, thin: .12, soft: .85, tree: 11, rest: 1.3, follow: 1.15,                        // room round the lens; it starts to come closer this early; near the trunk; pause after a drag (s); how fast it swings behind him
  treeLower: .2, climbLower: .35, seeUp: -.45, seeDown: .85,                     // so much lower near the trunk and on a long climb; while he walks, a view further up or down than this comes slowly back
  round: 2, turnBack: 5, turnToy: 3.5, turnFree: 2.4,                                                       // while he climbs something wide the view goes this far round him (radians), further it comes back so fast: behind the trunk it would lose him; on a toy between presents, the lens squeezed: behind him, where it is free, so fast
  wider: 9, back: .35, hide: .62,                                                // free look: wider by so many degrees; seconds back behind him; closer to him than this (u) the avatar is not drawn
  tight: 3.2, tightest: 1.3, shoulder: .6, chest: .5, open: 7, slip: .95,       // his back to a wall, so much room or less behind him: over his shoulder (u to the side, u lower, degrees wider), then slowly round to where there is room (rad/s)
  enough: 2.6, poor: 1.6, duck: 1.35, flee: 5,                                  // under an edge, in a corner: so much room is enough, with less he is as good as lost: the lens goes lower (at most so far, radians) or round him (rad/s), whatever the thumb has set
};
const PI = Math.PI, clamp = (v, a, b) => v < a ? a : v > b ? b : v, ease = (rate, dt) => 1 - Math.exp(-rate * dt), smooth = v => { v = clamp(v, 0, 1); return v * v * (3 - 2 * v); };
const turn = a => { a %= 2 * PI; return a > PI ? a - 2 * PI : a < -PI ? a + 2 * PI : a; };

export class FollowCamera {
  constructor(camera, colliders) {
    this.camera = camera; this.solids = solidsOf(colliders); this.yaw = 0; this.pitch = VIEW.pitch; this.distance = VIEW.start; this.dist = VIEW.start; // dist: how far away it really is (furniture brings it closer)
    this.px = this.py = this.pz = 0; this.idle = 9; this.known = false; this.low = VIEW.lowest; this.lift = 0; this.sink = 0; this.tilt = 0; this.wait = 0; this.aspect = 0; this.most = .4; this.near = 0; this.dodge = 0; this.swing = 0; this.carried = this.bob = 0;
    this.roam = false; this.home = 0; this.keepYaw = this.keepPitch = this.offYaw = this.offPitch = 0; this.wide = 0; this.over = 0; this.mine = false; this.hang = 0; this.climb = 0; this.close = false; this.keep = false; /* app.js: he is aiming at a place, nothing turns by itself */ this.tight = 0; this.side = this.sideTo = 1; this.stuck = 0; this.duck = this.lost = this.away = this.high = this.highTo = this.slim = this.step = this.firm = 0; this.full = 1; this.blind = false; this.fit();
    camera.rotation.order = 'YXZ';
  }
  fit() { // the field of view for this screen
    const a = this.aspect = this.camera.aspect || 1, k = clamp((1.25 - a) / .75, 0, 1), low = clamp((a - 1.4) / .5, 0, 1); this.camera.fov = this.fov = VIEW.fovWide + (VIEW.fovTall - VIEW.fovWide) * k + (VIEW.fovLow - VIEW.fovWide) * low; this.wide = 0; this.camera.updateProjectionMatrix();
    this.back = 1 + (VIEW.portrait - 1) * k; this.most = this.camera.fov * PI / 360 - .19; // tilting further would lose him at the lower edge
  }

  /** No furniture within `r` of the point. */
  clear(x, y, z, r) { const s = this.solids; s.near(x - r, y - r, z - r, x + r, y + r, z + r); for (let i = 0; i < s.count; i++) if (s.list[i].solid && s.contact(s.list[i], x, y - r, z, r, 2 * r) > 0) return false; return true; }

  /** The smallest turn (radians, 0 = none) after which there is clearly more room behind the camera. */
  room(x, y, z, pitch, want, now) {
    const h = Math.cos(pitch), up = Math.sin(pitch); let best = now + .6, at = 0;
    for (let i = 1; i < 5; i++) for (let side = -1; side < 2; side += 2) {
      const a = this.yaw + i * side * .6, d = this.solids.ray(x, y, z, -Math.sin(a) * h, up, -Math.cos(a) * h, want, VIEW.fat) - i * .5 + (side * this.dodge > 0 ? .8 : 0); // near turns are better; no change of mind on the way
      if (d > best) { best = d; at = i * side * .6; }
    }
    return at;
  }

  /** He is as good as lost: looks for a view with room enough, from the point or from higher over his head (this.highTo), from below to above, all round him. -> the smallest turn; where there is none, the one with the most room. */
  way(p, x, y, z, pitch, want) {
    let best = VIEW.poor * .8, at = 0, high = 0; const need = Math.min(want, VIEW.enough), top = s => { const u = p.y + 1.1, d = this.solids.ray(x, u, z, 0, 1, 0, y + s - u, VIEW.thin); return d >= y + s - u - .01; };
    for (let up = 0; up < 3; up++) { if (up && !top(up * 1.3)) break; for (let i = 0; i < 15; i++) { const a = i < 11 ? (i + 1 >> 1) * (i & 1 ? 1 : -1) * (this.dodge < 0 ? -1 : 1) * .57 : turn((Math.round(this.yaw / PI * 2) + [0, 1, -1, 2][i - 11]) * PI / 2 - this.yaw); /* in a gap no wider than he is only along the walls */ for (let k = 0; k < 4; k++) {
      const q = clamp(pitch + (k < 3 ? (k & 1 ? -.45 : .45) * (k + 1 >> 1) : .9), -1.1, 1.1), h = Math.cos(q), e = -Math.sin(this.yaw + a) * h, f = -Math.cos(this.yaw + a) * h, v = Math.sin(q); let d = this.solids.ray(x, y + up * 1.3, z, e, v, f, want, VIEW.fat); if (d > best) d = Math.min(d, this.solids.ray(x, y + up * 1.3, z, e, v, f, want, .02)); // (he touches it: a fat ray starts inside and does not see it)
      if (d > best) { best = d; at = a; high = up * 1.3; } if (d >= need) { this.highTo = high; return a; } } } }
    this.highTo = high; return at;
  }

  /** How crowded it is, 0..1, with so much room behind him. */
  squeeze(room) { return smooth((VIEW.tight - room) / (VIEW.tight - VIEW.tightest)); }

  /** Free look on or off; call it every frame, before player.update. Off: it glides back to where it was behind him, the short way round. */
  free(on) {
    on = !!on; if (on === this.roam) return; this.roam = on;
    if (!on) { this.home = 1; this.offYaw = turn(this.yaw - this.keepYaw); this.offPitch = this.pitch - this.keepPitch; return; }
    if (!(this.home > 0)) { this.keepYaw = this.yaw; this.keepPitch = this.pitch; } this.home = 0; // pressed again on the way back: still the old direction
    this.pitch += Math.min(this.lift, Math.max(0, 1.25 - this.pitch)); this.over = this.lift * 1.9; this.lift = 0; // the same picture, but from now on nothing raises or turns it by itself
  }
  /** Where the stick's "forward" points: where the camera looks, or, during free look and the way back, where it looked before. */
  get forward() { return this.roam || this.home > 0 ? this.keepYaw : this.yaw; }

  /** How near the trunk he is, 0..1: there the way goes up. */
  atTree(p) { return p.y < 146 ? smooth((VIEW.tree - Math.hypot(p.x, p.z)) / 6) : 0; }

  /** Behind him at once, for a new place. */
  behind(player) { this.near = this.atTree(player.pos); this.yaw = player.yaw; this.pitch = VIEW.pitch - VIEW.treeLower * this.near; this.known = false; this.idle = 9; this.lift = 0; this.wait = 0; this.dodge = 0; this.roam = this.mine = false; this.home = this.over = this.hang = this.climb = this.tight = this.stuck = this.duck = this.lost = this.away = this.high = this.highTo = this.slim = this.step = this.firm = 0; this.full = 1; this.blind = false;
    const p = player.pos, want = this.distance * this.back, y = p.y + VIEW.eye, h = Math.cos(VIEW.pitch), now = this.solids.ray(p.x, y, p.z, -Math.sin(this.yaw) * h, Math.sin(VIEW.pitch), -Math.cos(this.yaw) * h, want, VIEW.fat);
    if (now < want * .45) this.yaw = turn(this.yaw + this.room(p.x, y, p.z, VIEW.pitch, want, now)); // his back is to a wall: from the side then
    this.tight = this.squeeze(this.solids.ray(p.x, y, p.z, -Math.sin(this.yaw) * h, Math.sin(VIEW.pitch), -Math.cos(this.yaw) * h, want, VIEW.fat));
    this.update(1 / 60, player, null, 0);
  }

  update(dt, player, look, zoom) {
    const c = this.camera, s = this.solids, p = player.pos; if (!(dt > 0)) dt = .001; if (dt > .1) dt = .1;
    if (c.aspect !== this.aspect) this.fit();
    const jump = Math.hypot(p.x - this.px, p.y + VIEW.eye - this.py, p.z - this.pz) > 14; if (jump) this.known = false;

    // the thumb
    const lx = look ? look.x : 0, ly = look ? look.y : 0, back = this.home > 0;
    if (lx || ly) { if (Math.abs(lx) + Math.abs(ly) > .0004) { this.idle = 0; this.mine = true; } if (back) { this.keepYaw -= lx; this.keepPitch -= ly; } else { this.yaw -= lx; this.pitch -= ly; } } else this.idle += dt;
    if (back) { this.home = Math.max(0, this.home - dt / VIEW.back); const k = smooth(this.home); this.yaw = this.keepYaw + this.offYaw * k; this.pitch = this.keepPitch + this.offPitch * k; }
    if (back || this.roam) this.idle = 0;
    const wide = this.wide + ((this.roam ? 1 : 0) - this.wide) * ease(9, dt); if (wide !== this.wide) this.wide = wide < .002 && !this.roam ? 0 : wide; const fov = this.fov + VIEW.wider * this.wide + VIEW.open * this.tight; if (Math.abs(fov - c.fov) > .01) { c.fov = fov; c.updateProjectionMatrix(); }
    if (zoom) this.distance = clamp(this.distance * Math.exp(-zoom), VIEW.near, VIEW.far);

    // by itself, on the way only: a little lower near the trunk and on a long climb, where the way goes up; slowly behind him while he runs. What the player has set himself stays while he stands
    const trunk = Math.hypot(p.x, p.z), moving = clamp(player.speed / 5, 0, 1), holds = player.state === 'hang' || player.state === 'climb', wall = player.state === 'scale' || player.state === 'climb' && player.speed > 0 /* hand over hand, see player.js */, was = VIEW.treeLower * this.near + VIEW.climbLower * this.climb;
    this.hang = wall ? this.hang + dt : 0; const may = moving > .1 || !this.mine; if (moving > .1 || wall && may) this.near += (this.atTree(p) - this.near) * ease(2, dt); if (may) this.climb += ((this.hang > .6 ? 1 : 0) - this.climb) * ease(1.5, dt);
    const lower = VIEW.treeLower * this.near + VIEW.climbLower * this.climb - was; if (this.roam || this.home > 0) this.keepPitch -= lower; else if (this.idle > .4) this.pitch -= lower;
    if (this.idle > VIEW.rest) {
      const k = smooth((this.idle - VIEW.rest) / .8), d = turn(player.yaw - this.yaw); if (moving > .3) this.mine = false;
      if (this.firm > 0) { this.firm -= dt; if (!(this.firm > 0) && s.ray(this.px, this.py, this.pz, -Math.sin(player.yaw) * .955, .296, -Math.cos(player.yaw) * .955, 3, VIEW.fat) < VIEW.enough) this.firm = 1; } // it has just got away from there: not behind him again as long as there is no room
      else if (!holds) this.yaw += Math.sin(d) * (Math.abs(d) > 2.2 ? .35 : 1) * VIEW.follow * moving * k * dt; else if (may && Math.abs(d) < .6) this.yaw += d * this.climb * k * dt;
      if (moving > .2 || player.state === 'cling' && player.amount > .3) this.pitch += (clamp(this.pitch, Math.max(this.low - this.most, VIEW.seeUp), VIEW.seeDown) - this.pitch) * ease(.55, dt) * k; // the way ahead must be seen
      if (!this.mine && !(this.firm > 0)) this.yaw += this.dodge * 1.3 * k * dt; // round the trunk when it is in the way
    }
    if (!this.roam && !(this.home > 0) && !this.keep && (moving > .2 || wall && player.speed > .3) && this.idle > .35) { const least = this.low - this.most + .08; if (this.pitch < least) this.pitch += (least - this.pitch) * ease(3.2, dt) * smooth((this.idle - .35) / .4); } // looking so far up that he is below the picture: only while he stands
    if (this.stuck > .5 && !(this.firm > 0) && !this.keep && this.idle > .45 && (this.mine || this.idle <= VIEW.rest)) this.yaw += Math.sign(this.dodge) * Math.min(1, Math.abs(this.dodge) * 2) * VIEW.slip * smooth((this.stuck - .5) * 1.5) * (this.dist < .9 ? 1.7 : 1) * dt; // nothing to see there: also a view he has set himself gives way
    if (wall && !this.roam && !(this.home > 0) && (player.groundTag === 'Trunk' || player.groundTag === 'Gift' || player.surface === 'Cloth')) { const d = turn(player.yaw - this.yaw), far = Math.abs(d) - VIEW.round; if (far > 0) this.yaw += Math.sign(d) * Math.min(far, VIEW.turnBack * dt); }
    if (this.away) { const v = Math.sign(this.away) * Math.min(Math.abs(this.away), Math.min(VIEW.flee, 1 + Math.abs(this.away) * 6) * dt); this.yaw += v; this.away = Math.abs(this.away - v) < .01 ? 0 : this.away - v; }
    if (player.state === 'cling' && !this.roam && !(this.home > 0)) { const d = turn(player.yaw - this.yaw), r = player.toys.hold.type === 0 ? VIEW.round : player.toys.hold.r > .7 ? 1.5 : PI, b = Math.cos(.4), k = this.dist < 3.4 && this.idle > .45 && s.ray(p.x, p.y + VIEW.eye, p.z, -Math.sin(player.yaw) * b, Math.sin(.4), -Math.cos(player.yaw) * b, 6, VIEW.fat) > 4.5 ? smooth((3.4 - this.dist) / 1.2) : 0; // a ball would stand between him and the lens; or a present presses the lens against him
      const far = Math.abs(d) - r + (r - 1.2) * k; if (far > 0) this.yaw += Math.sign(d) * Math.min(far, (k > 0 ? VIEW.turnFree : VIEW.turnToy) * dt); }
    this.yaw = turn(this.yaw);

    // the point it turns round: close to his head, a little behind his jumps, always in free air
    let ex = p.x, ey = p.y + VIEW.eye, ez = p.z; const T = player.state === 'cling' ? player.toys : null; this.swing += ((T ? 1 : 0) - this.swing) * ease(T ? 9 : 2.5, dt);
    if (T) { const H = T.hold, q0 = T.calm ? VIEW.swingCalm : VIEW.swing, q = q0 + (.9 - q0) * smooth((3.6 - this.dist) / 2) /* close to him he would swing out of the picture */; ex = H.mx + (ex - H.mx) * q; ey = H.my + VIEW.eye - (H.type === 2 ? 0 : Math.min(.8, .4 * H.r)) + (p.y - H.my) * q; ez = H.mz + (ez - H.mz) * q; } // the middle of the swing
    { const q = player.carried || 0, d = q - this.carried; this.carried = q; this.bob = (this.bob - (Math.abs(d) < 1 ? d : 0)) * Math.exp(-VIEW.bobRate * dt); if (Math.abs(this.bob) < .002) this.bob = 0; ey += this.bob * VIEW.bob; } // a branch dips and trembles under him: the lens follows it late
    if (this.known && this.swing > .02) { const off = Math.max(0, Math.hypot(ex - this.px, ey - this.py, ez - this.pz) - .7) * 9, k = ease(16 + (VIEW.swingRate - 16) * this.swing + off, dt); this.px += (ex - this.px) * k; this.pz += (ez - this.pz) * k; this.py += (ey - this.py) * ease(6.5 + (VIEW.swingRate - 6.5) * this.swing + off, dt); } // (far off, after a leap, it comes quickly)
    else if (!this.known) { this.px = ex; this.py = ey; this.pz = ez; } else { const k = ease(16, dt), off = Math.abs(ey - this.py), up = ease(6.5 + off * 3 + Math.max(0, off - 1.2) * 25, dt); this.px += (ex - this.px) * k; this.pz += (ez - this.pz) * k; this.py += (ey - this.py) * up; }
    const low = this.swing * smooth((3.6 - this.dist) / 1.8); // close to him on a toy, or he leaves the picture below
    let x = this.px, y = this.py + this.lift * 1.9 * (1 - low) - .2 * low + this.over + this.high, z = this.pz; { const t = this.tight; if (t > .001) { this.full += (((this.slim -= dt) > 0 || this.firm > 0 ? 0 : 1) - this.full) * ease(8, dt); this.step += (Math.min(VIEW.shoulder, .62 * this.dist * c.aspect * Math.tan(c.fov * PI / 360)) - this.step) * (this.known ? ease(8, dt) : 1); const k = t * this.side * this.step * this.full; x -= Math.cos(this.yaw) * k; z += Math.sin(this.yaw) * k; y -= VIEW.chest * t * this.full; } // from his chest to that point nothing may be in between
      const pull = () => { const dx = x - p.x, dy = y - p.y - 1.1, dz = z - p.z, d = Math.hypot(dx, dy, dz); if (!(d > .01)) return 1; const f = s.ray(p.x, p.y + 1.1, p.z, dx / d, dy / d, dz / d, d, VIEW.fat); if (f < d) { const k = Math.max(0, f - .02) / d; x = p.x + dx * k; y = p.y + 1.1 + dy * k; z = p.z + dz * k; } return f / d; };
      if (pull() < .6 && this.tight > .001) this.slim = .5;
      if (this.tight > .001 && !this.clear(x, y, z, .2)) { this.full = 0; this.slim = Math.max(this.slim, .3); x = this.px; y = this.py + this.lift * 1.9 * (1 - low) - .2 * low + this.high; z = this.pz; pull(); } // he touches it himself: then no step to the side
    }

    // how low may it go here?
    const want = this.distance * this.back, sy = Math.sin(this.yaw), cy = Math.cos(this.yaw), reach = Math.min(want, this.known ? this.dist + 1 : want);
    let free = VIEW.lowest; for (let i = 1; i < 6; i++) { const r = reach * (i < 5 ? i * .2 : .98), ground = s.floorAt(x - sy * r, z - cy * r, y, y - want, true); if (ground !== -Infinity) free = Math.max(free, Math.asin(clamp((ground + VIEW.above - y) / r, -1, .7))); } // also over the edge of the table he stands on
    this.low = this.known ? this.low + (free - this.low) * ease(8, dt) : free;
    this.pitch = clamp(this.pitch, -VIEW.up, VIEW.top);
    const orbit = Math.max(this.pitch, this.low), tilt = Math.max(0, this.low - this.pitch);

    // furniture in the way: first a look at the plain direction, then from higher up when there is little room
    const cast = (pitch, fat) => { const h = Math.cos(pitch); return s.ray(x, y, z, -sy * h, Math.sin(pitch), -cy * h, want, fat); };
    const plain = cast(orbit, VIEW.fat), hit = s.hit, crowded = clamp((want * .5 - plain) / (want * .5), 0, 1) * (this.roam || hit && hit.tag === 'Trunk' && plain > 2.5 ? 0 : 1);
    const wallAt = this.tight > .001 ? s.ray(this.px, this.py, this.pz, -sy * Math.cos(orbit), Math.sin(orbit), -cy * Math.cos(orbit), want, VIEW.fat) : plain, squeezed = (this.roam ? plain > want * .5 : crowded === 0) && this.tight < .03 ? 0 : this.squeeze(this.known ? Math.min(wallAt, Math.max(2.3, this.dist * 1.3)) : wallAt); // asked from the usual point, not from his shoulder: that would swing to and fro
    if (squeezed > .02) { const beside = v => s.ray(p.x, p.y + 1.2, p.z, -cy * v, 0, sy * v, 1.3, VIEW.fat), t = this.sideTo; // over which shoulder? Where there is room, and where it is going to turn
      if (this.tight < .05) { const a = this.room(this.px, this.py, this.pz, orbit, want, wallAt); this.side = this.sideTo = Math.sign(a) || (beside(1) >= beside(-1) ? 1 : -1); } else { const here = beside(t); if (here < 1 && beside(-t) > here + .25) this.sideTo = -t; } }
    this.side += (this.sideTo - this.side) * ease(5, dt);
    this.tight += (squeezed - this.tight) * (this.known ? ease(squeezed > this.tight ? 7 : 2.5, dt) : 1); if (this.tight < .002) this.tight = 0; this.stuck = this.roam || this.home > 0 || this.tight < .04 || this.stuck <= .5 && wallAt > 1.7 ? 0 : Math.min(2, this.stuck + (wallAt < .9 ? 2.5 : 1) * dt);
    const rise = crowded > 0 && (squeezed < .05 || cast(Math.min(1.2, orbit + .8), VIEW.fat) * Math.cos(Math.min(1.2, orbit + .8)) > wallAt * Math.cos(orbit) * 1.35) ? crowded * .8 : 0; // from higher up only where that helps: over a present, not at a wall
    this.lift += (rise * clamp((this.pitch + .5) / .5, 0, 1) - this.lift) * (this.known ? ease(rise > this.lift ? 4 : 1.6, dt) : 1);
    let dodge = 0; // which way round is there more room? Only used while the thumb is off the picture
    if (hit && hit.tag === 'Trunk' && trunk > 2.5) dodge = cy * p.x - sy * p.z > 0 ? -1 : 1;
    else if (crowded > .35 && this.idle > VIEW.rest || this.stuck > .4) {
      const now = this.stuck > .4 ? Math.min(plain, this.dist * 1.3) : plain, a = this.room(x, y, z, orbit, want, now); if (a) dodge = Math.sign(a) * (this.stuck > .4 ? Math.max(crowded, this.tight) : crowded);
    }
    this.dodge += (dodge - this.dodge) * ease(6, dt);
    let angle = Math.min(orbit + this.lift, Math.max(orbit, 1.25)), down = 0; // under an edge, close over his head: not up against it, but a little down, before the lens touches it
    if (!this.roam) { const need = Math.min(want, VIEW.enough), roof = s.ray(x, y, z, 0, 1, 0, 1.2, VIEW.fat) < 1.2, room = q => cast(q, VIEW.fat) >= need && (!roof || cast(q + .14, VIEW.fat) >= need);
      if ((roof || this.duck > .01 || cast(angle, VIEW.fat) < VIEW.poor) && !room(angle)) { for (let a = .15; a <= VIEW.duck + angle - orbit /* the thumb's angle counts, not the lift */ && angle - a > -1.2; a += .15) if (room(angle - a)) { down = a; break; } } }
    this.duck += (down - this.duck) * (this.known ? ease(down > this.duck ? 14 : 2.5, dt) : 1); if (this.duck < .002) this.duck = 0; angle -= this.duck; let hard = this.lift > .002 || this.duck ? cast(angle, VIEW.fat) : plain;
    if (hard < 2.5) { // the corner of something right beside him: the view passes it closely, the lens itself keeps its room further back
      const h = Math.cos(angle), v = Math.sin(angle), t = cast(angle, VIEW.thin); for (let d = t < want ? t - .2 : t; d > hard + .3; d -= .3) if (this.clear(x - sy * h * d, y + v * d, z - cy * h * d, VIEW.fat)) { hard = d; break; }
      if (hard < .7 && !this.roam && this.pitch > -.4) for (let a = .3; angle + a < 1.3; a += .3) if (cast(angle + a, VIEW.thin) > 2.4) { this.lift += a * ease(10, dt); break; } // in a narrow gap: quickly up, where he can be seen
    }
    this.lost = this.roam || this.home > 0 || this.keep ? 0 : hard < VIEW.poor || this.blind ? this.lost + dt : Math.max(0, this.lost - 2 * dt); if (this.lost > (this.idle > .1 ? .12 : .3) && !this.away) { this.away = this.way(p, this.px, this.py, this.pz, angle, want); this.lost = 0; if (this.away) this.firm = 1.5; } // round him or over him, quickly, to where he can be seen
    if (this.highTo && !this.away && s.ray(this.px, this.py, this.pz, -sy * Math.cos(angle), Math.sin(angle), -cy * Math.cos(angle), want, VIEW.fat) > VIEW.enough + .4) this.highTo = 0; this.high += (this.highTo - this.high) * ease(this.highTo ? 9 : 2, dt); if (this.high < .002) this.high = 0;
    const soft = Math.min(hard, Math.max(cast(angle, VIEW.soft), hard * (.6 + .3 * clamp((3.4 - hard) / 1.2, 0, 1)))); // where there is little room, none of it is given away
    const was_ = this.dist; if (!this.known) this.dist = soft;
    else if (soft < this.dist) { this.dist += (soft - this.dist) * ease(11, dt); this.wait = .22; }
    else if ((this.wait -= dt) <= 0 || this.dist < VIEW.poor) this.dist += (soft - this.dist) * ease(this.dist < VIEW.poor ? 8 : 3, dt);
    if (this.dist > hard) this.dist = hard; if (this.dist < .25) this.dist = Math.min(.25, hard);
    for (let i = 0, a = Math.cos(angle), b = Math.sin(angle); i < 5 && this.dist > .7 && !this.clear(x - sy * a * this.dist, y + b * this.dist, z - cy * a * this.dist, .16); i++) this.dist -= .2; // the rim of a plate, a fold of the curtain: rays that start beside it do not see it

    const h = Math.cos(angle) * this.dist; c.position.set(x - sy * h, y + Math.sin(angle) * this.dist, z - cy * h);
    { const o = c.position, a = angle - VIEW.ahead, u = Math.cos(a), v = Math.sin(a), far = (p.x - o.x) * sy + (p.z - o.z) * cy, up = p.y + 1.2 - o.y, q = VIEW.foot * Math.tan(c.fov * PI / 360), d = far * u - up * v, w = this.swing > .02 && d > .2 ? clamp((-q * d - far * v - up * u) / Math.max(.3, u - q * v), 0, 3) : 0; // he falls faster than the point it looks at, or something presses the lens close to him: he stays in the picture (a view up that the player has set himself, tilt, stays too)
      if (!this.known) this.sink = 0; this.sink += (w - this.sink) * (w > this.sink ? was_ - this.dist > .3 ? Math.max(smooth(this.dist - 1), ease(VIEW.sinkRate, dt)) /* at once, but not so near him */ : ease(VIEW.sinkRate, dt) : ease(VIEW.sinkBack, dt)); if (this.sink > .002) o.y -= this.sink = s.ray(o.x, o.y, o.z, 0, -1, 0, this.sink, .2); }
    this.tilt = tilt; c.rotation.set(-(angle - tilt) + VIEW.ahead, this.yaw + PI, 0, 'YXZ'); this.known = true;
    this.over += ((this.roam ? clamp((3 - this.dist) / 2, 0, 1) * .6 * (1 - this.tight) : 0) - this.over) * ease(5, dt); // free look close to a wall: over his hat
    { const dx = c.position.x - p.x, dy = c.position.y - p.y - 1.3, dz = c.position.z - p.z, d = Math.hypot(dx, dy, dz) - .2; this.blind = d > .3 && s.ray(p.x, p.y + 1.3, p.z, dx / (d + .2), dy / (d + .2), dz / (d + .2), d) < d && s.hit.tag !== 'Trunk'; if (this.blind) this.slim = .5; } // something is between the lens and him after all
    const o = c.position; this.close = Math.hypot(o.x - p.x, o.y - clamp(o.y, p.y + .4, p.y + 1.6), o.z - p.z) < VIEW.hide + (this.close ? .15 : 0);
  }
}
