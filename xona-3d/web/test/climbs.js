// The climbing tests, shared by player.html (?auto=1&only=objects,wander,past,outline) and a plain JavaScript shell. Everything is played with the real player and the real camera by a careless thumb.
// ROUTES, from the carpet to the top of every object: [name, start, legs [x, z, height or question], seconds, way down (x, z)]
export const ROUTES = [
  ['cabinet: shelf in front', [-50, 0, 5], [[-64, 5, 44]], 40],
  ['cabinet: top, by its front edge', [-50, 0, -36], [[-64, -36, 44], [-72, -39, 134.4]], 90],
  ['cabinet: side shelf 52', [-50, 0, 66], [[-74, 62, p => p.grounded && p.z < 66 && p.x < -66], [-74, 46, 52]], 60],
  ['cabinet: books', [-50, 0, 5], [[-64, 20, 44], [-63.5, 47, 51.9], [-73, 40, p => p.grounded && p.x < -68], [-84, 34, 63.8]], 70],
  ['wall carpet', [-50, 0, 66], [[-74, 62, p => p.grounded && p.z < 66 && p.x < -66], [-74, 46, 52], [-74, 40, 63], [-88, 62, 96]], 120],
  ['armchair: seat', [0, 0, 110], [[0, 130, 24]], 30],
  ['armchair: arm', [22, 0, 110], [[22, 138, 39.8]], 30],
  ['armchair: arm from its side', [40, 0, 136], [[21, 136, 40]], 30],
  ['armchair: back', [0, 0, 110], [[0, 130, 24], [0, 168, 78]], 60],
  ['armchair: back from behind', [-40, 0, 178.4], [[0, 178.4, p => Math.abs(p.x) < 15], [0, 172, 78]], 60],
  ['cat on the arm', [22, 0, 110], [[22, 130, 37.2], [22, 140, 50.2]], 50],
  ['cat from the side of the chair', [40, 0, 150], [[21, 150, 50.2]], 50],
  ['lamp', [60, 0, 140], [[44, 164, 98.9]], 70],
  ['lamp from behind', [44, 0, 178], [[44, 164, 98.9]], 70],
  ['curtain left to the rail', [-54, 0, -153], [[-54, -169, 160]], 70, [0, -152]],
  ['curtain right to the rail', [78, 0, -145], [[78, -167, 160]], 70],
  ['radiator by its pipe', [57, 0, -155], [[57, -172, p => p.y > 27], [40, -172, 34.5, p => p.wnx > -.8 ? [-1, 0] : [0, 1]]], 60],
  ['sill by the pipe', [57, 0, -155], [[57, -172, 42.5]], 60],
  ['sill by the curtain', [-46, 0, -145], [[-46, -167, p => p.y > 44], [-30, -168, 42.5]], 60, [0, -148]],
  ['window frame', [-46, 0, -145], [[-46, -167, p => p.y > 44], [-30, -168, 42.5], [-6.7, -168, p => Math.abs(p.x + 6.7) < 1.5], [-6.7, -180, 133.5]], 110, [0, -148]],
  ['TV board', [115, 0, 80], [[131, 80, 28]], 30],
  ['TV', [115, 0, 80], [[131, 80, 28], [148, 80, 88]], 60],
  ['chair: seat', [-18, 0, -91], [[-25, -109, 27]], 40],
  ['chair: back', [-18, 0, -91], [[-25, -109, 27], [4, -120, 69.5]], 90],
  ['table by its leg', [-34, 0, -80], [[-34, -97, 45.1]], 40],
  ['table by the presents', [-10, 0, -60], [[-22, -112, 27], [-40, -120, 45.1]], 60],
  ['table: bottle', [-34, 0, -80], [[-34, -97, 45.1], [-62, -117, p => p.x < -56 && p.x > -68 && p.z > -118.5], [-62, -124, 63.9]], 80],
  ['table: teapot', [-34, 0, -80], [[-34, -97, 45.1], [-72, -118, p => p.x < -66], [-69, -129, 55.9]], 80],
  ['table: salad', [-34, 0, -80], [[-34, -97, 45.1], [-51, -121, 50.6]], 70],
  ['table: other salad', [-34, 0, -80], [[-34, -97, 45.1], [-88, -108, p => p.x < -82], [-93, -122, 50.6]], 80],
  ['table: bread', [-34, 0, -80], [[-34, -97, 45.1], [-79, -110, p => p.x < -72], [-80, -124.6, 49.2]], 80],
  ['table: goblet', [-34, 0, -80], [[-34, -97, 45.1], [-61, -107.5, 51.2]], 70],
  ['table: cup', [-34, 0, -80], [[-34, -97, 45.1], [-48, -106.5, 47.8]], 70],
  ['table: plate', [-34, 0, -80], [[-34, -97, 45.1], [-55, -100, p => Math.hypot(p.x + 55, p.z + 100) < 3 && p.grounded]], 60],
  ['table: tangerines', [-34, 0, -80], [[-34, -97, 45.1], [-73.5, -114.6, 48.6]], 70],
  ['table: grapes', [-34, 0, -80], [[-34, -97, 45.1], [-104, -108, p => p.x < -98], [-103.5, -121.4, 48.6]], 80],
  ['skirting board', [100, 0, 165], [[100, 184, 6]], 20],
  ['door frame', [130, 0, -133.5], [[152, -133.5, 132.4]], 60],
  ['kitchen: fridge', [225, 0, -176], [[250, -176, 94]], 50],
  ['kitchen: lower cupboard', [235, 0, -142], [[262, -142, 49.5]], 40],
  ['kitchen: upper cupboard', [225, 0, -176], [[250, -176, 94], [256, -166, p => p.z > -170 && p.x > 250], [266, -158, 117]], 80],
  ['present: the big old one', [30, 0, -8.5], [[13, -8.5, 10.4]], 20, [22, 16]],
  ['present on the switch', [-17, 0, 30], [[-17, 17, 2.3]], 20],
  ['tree to the top', [14, 0, 10], [[0, 0, 149.9]], 130],
  ['star', [14, 0, 10], [[0, 0, 149.9], [0, 0, 153.5]], 150],
];

/** Player, Camera: the classes of js/player.js and js/camera.js; data: colliders.json with the presents' boxes in it. */
export function bench({ Player, solidsOf }, Camera, data) {
  const S = solidsOf(data), DT = 1 / 60, lens = () => ({ aspect: 844 / 390, fov: 50, rotation: { order: '', set() {} }, position: { set() {} }, updateProjectionMatrix() {} }), random = s => { const f = () => (s = (s * 16807) % 2147483647) / 2147483647; for (let i = 0; i < 6; i++) f(); return f; };
  const depth = p => { let v = 0, on = ''; S.near(p.x - .5, p.y, p.z - .5, p.x + .5, p.y + 1.8, p.z + .5); for (let i = 0; i < S.count; i++) { const q = S.contact(S.list[i], p.x, p.y + .03, p.z); if (q > v) { v = q; on = S.list[i].tag; } } return [v, on]; };
  const place = p => p.state + ':' + p.groundTag + ' ' + [p.x, p.y, p.z].map(v => v.toFixed(1)).join();
  const inside = (x, z) => x > -150.1 && x < 150.1 && z > -183.6 && z < 180.1 && !(x < -87.1 && z > -29.9) || x >= 149 && x <= 157 && z > -130.1 && z < -69.9 || x > 155.9 && x < 272.1 && z > -190.1 && z < -29.9;

  /** Aims at one leg after the other, up to 28 degrees wrong. Once he has hold of something the thumb stays as it was; 2 s without getting on: straight up; down: pulls back. mode 'jump': also jumps every 2 s or so, at random. */
  function route(o) {
    const rnd = random(7 + (o.seed || 0) * 7919), p = o.player || new Player(data), c = o.camera || new Camera(lens(), data); if (!o.player) { p.teleport({ x: o.at[0], y: o.at[1], z: o.at[2] }, Math.atan2(o.legs[0][0] - o.at[0], o.legs[0][1] - o.at[2])); c.behind(p); }
    let high = false, e = 0, next = 0, ka = 0, still = 0, lx = p.x, ly = p.y, lz = p.z, leg = 0, t = 0, deep = 0, on = '';
    for (; t < o.seconds; t += DT) {
      if (t >= next) { e = rnd() - .5; next = t + .5 + rnd() * 1.5; } if (Math.hypot(p.x - lx, p.y - ly, p.z - lz) > .25) { lx = p.x; ly = p.y; lz = p.z; still = 0; } else still += DT;
      const L = o.legs[leg]; let ix, iy; if (!p.mode) { const a = Math.atan2(L[0] - p.x, L[1] - p.z) - c.forward + e; ix = -Math.sin(a); iy = Math.cos(a); ka = Math.atan2(ix, iy); }
      else { if (p.mode === 3 && still > 2) ka = 0; if (o.down && p.mode === 3 && S.floorAt(p.x + p.wnx * 1.2, p.z + p.wnz * 1.2, p.y + .2, p.y - 4) === -Infinity) ka = Math.PI; ix = Math.sin(ka + e * .25); iy = Math.cos(ka + e * .25); const q = L[3] && p.mode === 3 && L[3](p); if (q) [ix, iy] = q; }
      const jump = o.mode === 'jump' && rnd() < DT * .5; p.update(DT, { x: ix, y: iy, jump, jumpHeld: jump }, c.forward); c.update(DT, p, null, 0); if (p.mode === 0 || p.mode === 3) { const d = depth(p); if (d[0] > deep) [deep, on] = d; }
      if (p.y > 4) high = true; if (high && leg && !o.down && p.grounded && p.y < 1) { leg = 0; high = false; continue; } // fell off: from the beginning, as anybody would
      if (typeof L[2] === 'function' ? L[2](p) : p.grounded && p.y >= L[2] - .15) { if (++leg === o.legs.length) return { ok: true, t, p, c, deep, on }; still = 0; }
    }
    return { ok: false, t, p, c, leg, deep, on, at: place(p) };
  }
  /** Up and down again, n tries with the stick alone and n with random jumps. */
  function objects(n = 10, only = '') {
    const r = { up: 0, of: 0, down: 0, deepest: 0, failed: [], seconds: {} };
    for (const [name, at, legs, seconds, way = [at[0], at[2]]] of ROUTES) if (name.includes(only)) for (const mode of ['stick', 'jump']) for (let i = 0; i < n; i++) {
      const u = route({ at, legs, seconds: seconds * 2, mode, seed: i + (mode === 'jump' ? 500 : 0) }); r.of++; r.deepest = Math.max(r.deepest, u.deep); if (!u.ok) { r.failed.push(`${name} ${mode} ${i} up, leg ${u.leg}: ${u.at}`); continue; } r.up++; if (mode === 'stick') r.seconds[name] = Math.round(Math.max(r.seconds[name] || 0, u.t));
      const d = route({ player: u.p, camera: u.c, legs: [[...way, p => p.grounded && (p.y < 1 || p.groundTag === 'Gift' && p.y < 12)]], seconds: 90, down: true, mode, seed: i + 900 }); r.deepest = Math.max(r.deepest, d.deep); if (d.ok) r.down++; else r.failed.push(`${name} ${mode} ${i} down: ${d.at}`);
    }
    r.deepest = +r.deepest.toFixed(3); return r;
  }
  /** Random walks and climbs from anywhere, also in the kitchen. Stuck = does not get 1.5 u away with eight directions, 2.5 s each, stick alone; hard = not with jumps either. */
  function wander(many = 200, seconds = 60, first = 0) {
    const r = { walks: many, seconds, out: [], stuck: [], hard: [], endedInside: [], deepest: 0, highest: {} };
    for (let run = first; run < first + many; run++) {
      const rnd = random(13 + run * 104729 % 2147480000), p = new Player(data), c = new Camera(lens(), data); p.onEvent = k => { if (k === 'fell') r.out.push(run + ' fell out ' + place(p)); }; let x, y, z, n = 0;
      do { if (run % 4 === 3) { x = 157 + rnd() * 114; z = -189 + rnd() * 158; } else { x = (rnd() - .5) * 298; z = (rnd() - .5) * 358; } y = S.floorAt(x, z, run % 2 ? 1 + rnd() * 140 : 3, -.5); } while ((!inside(x, z) || !(y > -.3) || !S.free(x, y + .02, z)) && n++ < 500); if (n >= 500) continue;
      p.teleport({ x, y, z }, rnd() * 6); c.behind(p); let ix = 0, iy = 1, next = 0, mx = p.x, my = p.y, mz = p.z, mt = 0, trial = -1, gone = false, tt = 0; const often = run % 3 ? 0 : DT / 2.5, bold = rnd() < .5;
      for (let t = 0, i = 0; t < seconds || trial >= 0; t += DT, i++) {
        let jump = false, yaw = c.forward; const far = Math.hypot(p.x - mx, p.y - my, p.z - mz);
        if (trial >= 0) { yaw = 0; const k = Math.floor(tt / 2.5); if (k >= 16) { r.hard.push(run + ' ' + place(p)); break; } const a = k * Math.PI / 4 + trial; ix = Math.sin(a); iy = Math.cos(a); jump = k >= 8 && rnd() < DT / .8; tt += DT; if (far > 1.5) { if (k >= 8) r.stuck.push(run + ' ' + [mx, my, mz].map(v => v.toFixed(1)).join()); trial = -1; mt = 0; mx = p.x; my = p.y; mz = p.z; } }
        else { if (t >= next) { const a = (rnd() - .5) * (rnd() < .25 ? 6.28 : 1.4); ix = Math.sin(a); iy = Math.cos(a); next = t + (bold ? 2 + rnd() * 6 : .5 + rnd() * 2); } jump = rnd() < often; if (far > .6) { mx = p.x; my = p.y; mz = p.z; mt = 0; } else if ((mt += DT) > 6) { trial = rnd(); tt = 0; } }
        p.update(DT, { x: ix, y: iy, jump, jumpHeld: jump }, yaw); c.update(DT, p, null, 0); if (p.grounded) r.highest[p.groundTag] = Math.max(r.highest[p.groundTag] || 0, +p.y.toFixed(1));
        if (!gone && (!inside(p.x, p.z) || p.y < -.6 || p.y > 163)) { gone = true; r.out.push(run + ' ' + place(p)); } if (i % 5 === 0 && (p.mode === 0 || p.mode === 3)) r.deepest = Math.max(r.deepest, depth(p)[0]);
      }
      for (let t = 0; t < 1.5; t += DT) p.update(DT); const [v, on] = p.mode === 0 || p.mode === 3 ? depth(p) : [0]; if (v > .06) r.endedInside.push(run + ' ' + v.toFixed(2) + ' ' + on + ' ' + place(p));
    }
    r.deepest = +r.deepest.toFixed(3); return r;
  }
  /** Walks by: 1) where the straight way from A to B is free (his width and .4 u beside it), the thumb up to 15 degrees wrong; 2) rubbing along every upright side, the thumb turned toward it by so many degrees. He must not take hold. */
  function past(many = 3000) {
    const rnd = random(5), r = { walks: 0, held: [], along: {} }; let n = 0;
    while (r.walks < many && n++ < many * 60) {
      const k = rnd() < .25, x = k ? 158 + rnd() * 112 : (rnd() - .5) * 296, z = k ? -188 + rnd() * 156 : (rnd() - .5) * 356, a = rnd() * 6.283, l = 15 + rnd() * 60, y = S.floorAt(x, z, 2, -.4); if (!(y > -.1 && y < .1)) continue; let ok = true; for (let q = 0; q < l && ok; q += .25) ok = S.free(x + Math.sin(a) * q, .05, z + Math.cos(a) * q, null, .8, 1.75); if (!ok) continue;
      r.walks++; const p = new Player(data), bx = x + Math.sin(a) * l, bz = z + Math.cos(a) * l, amount = rnd() < .3 ? .5 : 1; p.teleport({ x, y, z }, a); let e = 0, next = 0;
      for (let t = 0; t < 14 && Math.hypot(bx - p.x, bz - p.z) > 1; t += DT) { if (t > next) { e = (rnd() * 2 - 1) * .26; next = t + .2 + rnd() * .6; } p.update(DT, { x: 0, y: amount, jump: false }, Math.atan2(bx - p.x, bz - p.z) + e); if (p.mode) { r.held.push(place(p)); break; } }
    }
    for (const deg of [0, 15, 30, 45]) {
      let runs = 0; const held = {}; for (const g of S.all) if (g.kind === 0 && g.scale && g.upright && g.cy - g.hy < 1.5) for (let e = 0; e < 4; e++) for (const w of [1, -1]) {
        const l = e & 1 ? 6 : 0, k = 6 - l, o = e < 2 ? 1 : -1, out = (e & 1 ? g.hz : g.hx) + .5 + (g.fold ? g.most : 0), half = e & 1 ? g.hx : g.hz, nx = g.m[l] * o, nz = g.m[l + 2] * o, ux = g.m[k] * w, uz = g.m[k + 2] * w, x = g.cx + nx * out - ux * half, z = g.cz + nz * out - uz * half, y = S.floorAt(x, z, 1, -.4); if (!(y > -.1) || !S.free(x, y + .02, z)) continue;
        runs++; const p = new Player(data), a = deg / 57.3, yaw = Math.atan2(ux * Math.cos(a) - nx * Math.sin(a), uz * Math.cos(a) - nz * Math.sin(a)); p.teleport({ x, y, z }); for (let t = 0; t < 2 * half / 9 && t < 6; t += DT) { p.update(DT, { x: 0, y: 1, jump: false }, yaw); if (p.mode && (p.wallOn === g || p.hold.shape === g && p.mode !== 3)) { held[g.tag] = (held[g.tag] || 0) + 1; break; } }
      } r.along[deg] = { runs, held };
    }
    return r;
  }
  /** Rays through every wall of both rooms, every u at ten heights, and he himself pushes and jumps against it every 2 u; onBareWall: frames in which he holds on to wall, pane or floor (must be 0). */
  function outline() {
    const r = { rays: 0, holes: [], pushed: 0, out: [], onBareWall: 0 }, rnd = random(3); for (const room of [[[150, -180], [-150, -180], [-150, -30], [-87, -30], [-87, 180], [150, 180]], [[272, -190], [156, -190], [156, -30], [272, -30]]]) room.forEach((a, i) => {
      const b = room[(i + 1) % room.length], l = Math.hypot(b[0] - a[0], b[1] - a[1]), ux = (b[0] - a[0]) / l, uz = (b[1] - a[1]) / l; let nx = -uz, nz = ux; if (inside((a[0] + b[0]) / 2 + nx * 9, (a[1] + b[1]) / 2 + nz * 9) && !inside((a[0] + b[0]) / 2 - nx * 9, (a[1] + b[1]) / 2 - nz * 9)) { nx = -nx; nz = -nz; }
      for (let q = .5; q < l; q++) { const x = a[0] + ux * q - nx, z = a[1] + uz * q - nz; if (nz === 0 && z > -130 && z < -70 && (a[0] === 150 || a[0] === 156)) continue; /* the door */ for (const y of [.5, 1, 3, 10, 43, 45, 80, 131, 140, 163]) { r.rays++; if (S.ray(x, y, z, nx, 0, nz, 6, 0) > 5) r.holes.push([x, y, z].map(v => v.toFixed(0)).join()); }
        if (q % 2 > 1) continue; for (const y of [0, 6.05, 42.6, 133.6]) for (const off of [.45, 1.5, 4]) { const x = a[0] + ux * q - nx * off, z = a[1] + uz * q - nz * off, yaw = Math.atan2(nx, nz); if (!S.free(x, y + .02, z)) continue; r.pushed++; const p = new Player(data); p.teleport({ x, y, z }, yaw); for (let t = 0; t < 2.5; t += DT) { p.update(DT, { x: Math.sin(t * 5) * .5, y: 1, jump: t > .5 && rnd() < .02 }, yaw); if (p.mode && /Wall$|Glass|Floor/.test((p.mode === 3 ? p.wallOn : p.hold.shape).tag)) r.onBareWall++; if (!inside(p.x, p.z) || p.y < -1) { r.out.push(place(p)); break; } } } }
    }); return r;
  }
  return { route, objects, wander, past, outline, depth, place };
}
