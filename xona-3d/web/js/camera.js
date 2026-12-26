// Third-person camera: follows softly, never inside furniture or walls, looks up the tree near the trunk (the game's LookUp.cs:
// it goes down only to just above the ground and tilts up instead, so that he stays in the picture).
// yaw: where it looks (forward = sin yaw, 0, cos yaw), the same number player.update wants. pitch > 0 = from above.
// The middle of the picture always points where `pitch` says: when the lens cannot go lower (floor, table top) it stays there and only tilts up; he slides out at the lower edge.
// Free look (the eye button), see free(): the camera turns round him, `forward` stays. player.update gets `forward`, never `yaw`.
import { solidsOf } from './player.js';

export const VIEW = {
  near: 5, far: 14, start: 6.6, portrait: 1.22, fovLow: 50, fovWide: 55, fovTall: 72, // distance limits; on a narrow screen that much further back; field of view of a phone on its side, 16:10, a narrow window
  eye: 1.75, pitch: .3, top: 1.22, up: 1.42, lowest: -.6, above: .87, ahead: .075, // the point it looks at above his feet; usual pitch; steepest view down; steepest view up; lowest orbit, where nothing is below; over the ground (a little more than `soft`, or the floor would push it closer); this much upwards, so that he stands under the middle and the way ahead is in sight
  fat: .32, thin: .12, soft: .85, tree: 11, rest: 1.3, follow: 1.15,                        // room round the lens; it starts to come closer this early; near the trunk; pause after a drag (s); how fast it swings behind him
  treeLower: .2, climbLower: .35, seeUp: -.45, seeDown: .85,                     // so much lower near the trunk and on a long climb; while he walks, a view further up or down than this comes slowly back
  round: 2, turnBack: 5,                                                       // while he climbs something wide the view goes this far round him (radians), further it comes back so fast: behind the trunk it would lose him
  wider: 9, back: .35, hide: 1,                                                 // free look: wider by so many degrees; seconds back behind him; closer to him than this (u) the avatar is not drawn
};
const PI = Math.PI, clamp = (v, a, b) => v < a ? a : v > b ? b : v, ease = (rate, dt) => 1 - Math.exp(-rate * dt), smooth = v => { v = clamp(v, 0, 1); return v * v * (3 - 2 * v); };
const turn = a => { a %= 2 * PI; return a > PI ? a - 2 * PI : a < -PI ? a + 2 * PI : a; };

export class FollowCamera {
  constructor(camera, colliders) {
    this.camera = camera; this.solids = solidsOf(colliders); this.yaw = 0; this.pitch = VIEW.pitch; this.distance = VIEW.start; this.dist = VIEW.start; // dist: how far away it really is (furniture brings it closer)
    this.px = this.py = this.pz = 0; this.idle = 9; this.known = false; this.low = VIEW.lowest; this.lift = 0; this.tilt = 0; this.wait = 0; this.aspect = 0; this.most = .4; this.near = 0; this.dodge = 0;
    this.roam = false; this.home = 0; this.keepYaw = this.keepPitch = this.offYaw = this.offPitch = 0; this.wide = 0; this.over = 0; this.mine = false; this.hang = 0; this.climb = 0; this.close = false; this.fit();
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
  behind(player) { this.near = this.atTree(player.pos); this.yaw = player.yaw; this.pitch = VIEW.pitch - VIEW.treeLower * this.near; this.known = false; this.idle = 9; this.lift = 0; this.wait = 0; this.dodge = 0; this.roam = this.mine = false; this.home = this.over = this.hang = this.climb = 0;
    const p = player.pos, want = this.distance * this.back, y = p.y + VIEW.eye, h = Math.cos(VIEW.pitch), now = this.solids.ray(p.x, y, p.z, -Math.sin(this.yaw) * h, Math.sin(VIEW.pitch), -Math.cos(this.yaw) * h, want, VIEW.fat);
    if (now < want * .45) this.yaw = turn(this.yaw + this.room(p.x, y, p.z, VIEW.pitch, want, now)); // his back is to a wall: from the side then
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
    const wide = this.wide + ((this.roam ? 1 : 0) - this.wide) * ease(9, dt); if (wide !== this.wide) { this.wide = wide < .002 && !this.roam ? 0 : wide; c.fov = this.fov + VIEW.wider * this.wide; c.updateProjectionMatrix(); }
    if (zoom) this.distance = clamp(this.distance * Math.exp(-zoom), VIEW.near, VIEW.far);

    // by itself, on the way only: a little lower near the trunk and on a long climb, where the way goes up; slowly behind him while he runs. What the player has set himself stays while he stands
    const trunk = Math.hypot(p.x, p.z), moving = clamp(player.speed / 5, 0, 1), holds = player.state === 'hang' || player.state === 'climb', wall = player.state === 'scale' || player.state === 'climb' && player.speed > 0 /* hand over hand, see player.js */, was = VIEW.treeLower * this.near + VIEW.climbLower * this.climb;
    this.hang = wall ? this.hang + dt : 0; const may = moving > .1 || !this.mine; if (moving > .1 || wall && may) this.near += (this.atTree(p) - this.near) * ease(2, dt); if (may) this.climb += ((this.hang > .6 ? 1 : 0) - this.climb) * ease(1.5, dt);
    const lower = VIEW.treeLower * this.near + VIEW.climbLower * this.climb - was; if (this.roam || this.home > 0) this.keepPitch -= lower; else if (this.idle > .4) this.pitch -= lower;
    if (this.idle > VIEW.rest) {
      const k = smooth((this.idle - VIEW.rest) / .8), d = turn(player.yaw - this.yaw); if (moving > .3) this.mine = false;
      if (!holds) this.yaw += Math.sin(d) * (Math.abs(d) > 2.2 ? .35 : 1) * VIEW.follow * moving * k * dt; else if (may && Math.abs(d) < .6) this.yaw += d * this.climb * k * dt;
      if (moving > .2) this.pitch += (clamp(this.pitch, Math.max(this.low - this.most, VIEW.seeUp), VIEW.seeDown) - this.pitch) * ease(.55, dt) * k; // the way ahead must be seen
      if (!this.mine) this.yaw += this.dodge * 1.3 * k * dt; // round the trunk when it is in the way
    }
    if (wall && !this.roam && !(this.home > 0) && (player.groundTag === 'Trunk' || player.groundTag === 'Gift' || player.surface === 'Cloth')) { const d = turn(player.yaw - this.yaw), far = Math.abs(d) - VIEW.round; if (far > 0) this.yaw += Math.sign(d) * Math.min(far, VIEW.turnBack * dt); }
    this.yaw = turn(this.yaw);

    // the point it turns round: close to his head, a little behind his jumps, always in free air
    const ex = p.x, ey = p.y + VIEW.eye, ez = p.z;
    if (!this.known) { this.px = ex; this.py = ey; this.pz = ez; } else { const k = ease(16, dt), off = Math.abs(ey - this.py), up = ease(6.5 + off * 3 + Math.max(0, off - 1.2) * 25, dt); this.px += (ex - this.px) * k; this.pz += (ez - this.pz) * k; this.py += (ey - this.py) * up; }
    let x = this.px, y = this.py + this.lift * 1.9 + this.over, z = this.pz; { // from his chest to that point nothing may be in between
      const dx = x - p.x, dy = y - p.y - 1.1, dz = z - p.z, d = Math.hypot(dx, dy, dz); if (d > .01) { const f = s.ray(p.x, p.y + 1.1, p.z, dx / d, dy / d, dz / d, d, VIEW.fat); if (f < d) { const k = Math.max(0, f - .02) / d; x = p.x + dx * k; y = p.y + 1.1 + dy * k; z = p.z + dz * k; } }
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
    this.lift += (crowded * .8 * clamp((this.pitch + .5) / .5, 0, 1) - this.lift) * (this.known ? ease(crowded * .8 > this.lift ? 4 : 1.6, dt) : 1);
    let dodge = 0; // which way round is there more room? Only used while the thumb is off the picture
    if (hit && hit.tag === 'Trunk' && trunk > 2.5) dodge = cy * p.x - sy * p.z > 0 ? -1 : 1;
    else if (crowded > .35 && this.idle > VIEW.rest) {
      const a = this.room(x, y, z, orbit, want, plain); if (a) dodge = Math.sign(a) * crowded;
    }
    this.dodge += (dodge - this.dodge) * ease(6, dt);
    const angle = Math.min(orbit + this.lift, Math.max(orbit, 1.25)); let hard = this.lift > .002 ? cast(angle, VIEW.fat) : plain;
    if (hard < 2.5) { // the corner of something right beside him: the view passes it closely, the lens itself keeps its room further back
      const h = Math.cos(angle), v = Math.sin(angle), t = cast(angle, VIEW.thin); for (let d = t < want ? t - .2 : t; d > hard + .3; d -= .3) if (this.clear(x - sy * h * d, y + v * d, z - cy * h * d, VIEW.fat)) { hard = d; break; }
      if (hard < 1.5 && !this.roam && this.pitch > -.4) for (let a = .3; angle + a < 1.3; a += .3) if (cast(angle + a, VIEW.thin) > 2.4) { this.lift += a * ease(10, dt); break; } // in a narrow gap: quickly up, where he can be seen
    }
    const soft = Math.min(hard, Math.max(cast(angle, VIEW.soft), hard * .6));
    if (!this.known) this.dist = soft;
    else if (soft < this.dist) { this.dist += (soft - this.dist) * ease(11, dt); this.wait = .22; }
    else if ((this.wait -= dt) <= 0) this.dist += (soft - this.dist) * ease(3, dt);
    if (this.dist > hard) this.dist = hard; if (this.dist < .25) this.dist = Math.min(.25, hard);

    const h = Math.cos(angle) * this.dist; c.position.set(x - sy * h, y + Math.sin(angle) * this.dist, z - cy * h);
    this.tilt = tilt; c.rotation.set(-(angle - tilt) + VIEW.ahead, this.yaw + PI, 0, 'YXZ'); this.known = true;
    this.over += ((this.roam ? clamp((3 - this.dist) / 2, 0, 1) * .6 : 0) - this.over) * ease(5, dt); // free look close to a wall: over his hat
    const o = c.position; this.close = Math.hypot(o.x - p.x, o.y - clamp(o.y, p.y + .4, p.y + 1.6), o.z - p.z) < VIEW.hide + (this.close ? .15 : 0);
  }
}
