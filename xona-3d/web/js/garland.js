// The garland: every bulb of the tree in one draw call (the few right before the camera, much finer, in another), every glow (bulbs, star, lamps) in one more, and one real light that stays near the player.
// Two strings, A and B, that fade softly in turns: 7 s from bright to dim and back, so never a flash.
import * as THREE from 'three';

const COLORS = [[1, .62, .2], [1, .13, .06], [.1, .75, .2], [.14, .32, 1]];   // the title picture's four strings (sRGB)
const lin = c => new THREE.Color().setRGB(c[0], c[1], c[2], THREE.SRGBColorSpace);

/** Bulbs until (or instead of) web/data/bulbs.json: along the outline of the fir. */
export function standInBulbs(n = 190) {
  let s = 7; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647, out = [];
  for (let i = 0; i < n; i++) {
    const y = 14 + 132 * Math.pow(i / n, 1.25), a = i * 2.39996, r = (38 * (1 - (y - 14) / 145) + 3) * (.72 + .28 * rnd());
    out.push({ pos: [Math.cos(a) * r, y - r * .08, Math.sin(a) * r], color: rnd() < .5 ? 0 : 1 + i % 3, string: i & 1 });
  }
  return out;
}

/** Understands [{pos|p:[x,y,z], color|c: 0..3 | '#rrggbb' | [r,g,b], string|s: 0|1|'A'|'B', r, dir|up}], also wrapped as {bulbs:[...]} and as plain [x,y,z,...] rows. */
export function readBulbs(json) {
  const list = Array.isArray(json) ? json : json?.bulbs ?? [];
  return list.map((b, i) => {
    if (Array.isArray(b)) b = { pos: b.slice(0, 3), string: b[3], color: b[4] };
    const c = b.color ?? b.c ?? 0, s = b.string ?? b.s ?? i & 1, p = b.pos ?? b.p ?? b.position;
    const color = typeof c === 'string' ? new THREE.Color(c) : Array.isArray(c) ? lin(c) : lin(COLORS[c % 4] ?? COLORS[0]);
    return p && isFinite(p[0]) ? { p, color, s: s === 'B' || s === 1 ? 1 : 0, r: b.r ?? b.radius ?? .5, up: b.up ?? b.dir ?? null } : null;
  }).filter(Boolean);
}

const NEAR_MAX = 160, NEAR = 58, FINE_MAX = 16, FINE = 10;   // so many real bulbs at most, and only this near: farther away the glow with its bright middle looks the same. FINE: glass, thread and wire to look at closely

/** One bulb: a pointed drop of glass on a ribbed socket of green plastic, a wire down into the twig. y -.95 .. 1.95, widest 1; aGlass 1: glass, 0: socket, -1: brass, -2 .. -3: wire (from the socket to the wood) */
function bulbShape(fine) {
  const drop = fine ? [[.37, -.42], [.56, -.24], [.80, .02], [.96, .32], [1, .60], [.92, .95], [.74, 1.25], [.49, 1.53], [.23, 1.77], [.09, 1.9], [0, 1.95]] : [[.42, -.42], [.84, .04], [1, .52], [.86, 1.02], [.40, 1.62], [0, 1.95]];
  const foot = fine ? [[0, -1.16], [.21, -1.15], [.28, -1.06], [.42, -1.03], [.48, -.95], [.48, -.61], [.41, -.55]] : [[0, -1.05], [.45, -1.0], [.47, -.56], [.42, -.42]], brass = [[.41, -.56], [.44, -.52], [.41, -.48], [.44, -.45], [.36, -.41]];
  const p = [], n = [], g = [], idx = [], lathe = (line, sides, kind, rib = 0) => { const first = p.length / 3, W = sides + 1; line.forEach(([r, y], j) => { const [r0, y0] = line[Math.max(0, j - 1)], [r1, y1] = line[Math.min(line.length - 1, j + 1)], l = Math.hypot(y1 - y0, r0 - r1); for (let k = 0; k <= sides; k++) { const a = k / sides * Math.PI * 2, q = r * (rib && r > .4 ? 1 - rib * (k & 1) : 1); p.push(Math.cos(a) * q, y, Math.sin(a) * q); n.push(Math.cos(a) * (y1 - y0) / l, (r0 - r1) / l, Math.sin(a) * (y1 - y0) / l); g.push(kind); if (j && k) { const v = first + j * W + k; idx.push(v - W - 1, v - 1, v - W, v - W, v - 1, v); } } }); };
  lathe(drop, fine ? 16 : 7, 1); lathe(foot, fine ? 18 : 7, 0, fine ? .13 : 0); if (fine) lathe(brass, 12, -1);
  const rows = fine ? 5 : 2, sides = fine ? 4 : 3, first = p.length / 3; for (let j = 0; j <= rows; j++) for (let k = 0; k <= sides; k++) { const a = k / sides * Math.PI * 2; p.push(Math.cos(a) * .085, 0, Math.sin(a) * .085); n.push(Math.cos(a), 0, Math.sin(a)); g.push(-2 - j / rows); if (j && k) { const v = first + j * (sides + 1) + k, w = sides + 1; idx.push(v - w - 1, v - w, v - 1, v - w, v, v - 1); } }
  const out = new THREE.BufferGeometry(); out.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); out.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3)); out.setAttribute('aGlass', new THREE.Float32BufferAttribute(g, 1)); out.setIndex(idx); return out;
}

const PLAIN = 'float limb_(float k) { return 1.; } float grown_(vec2 k) { return 1.; } vec3 bent_(vec3 p, float k) { return vec3(0.); } vec3 swing_(vec2 k) { return vec3(0.); } vec3 gust_(vec3 p) { return vec3(0.); }';
/** tree: what the bulbs hang on, from tree.js: { uniforms, glsl (limb_ and grown_), on(x, y, z, up) -> [bough + 1, how far out, limb + 1, distance to the wood] }; without it they stay where they are */
export function createGarland(bulbs, lamps = [], tree = null) {
  const n = bulbs.length, group = new THREE.Group(); group.name = 'Garland';
  const levels = { value: new THREE.Vector4(1, 1, 1, 1) }, gain = { value: 1 }, him = { value: new THREE.Vector4(0, 0, 0, 0) };        // string A, string B, lamps, star; him: his chest, w = 1 when he is there

  const material = new THREE.ShaderMaterial({ uniforms: { uLevels: levels, uGain: gain, uHim: him, ...(tree ? { uLimbs: tree.uniforms.uLimbs, uGrown: tree.uniforms.uGrown, uMoves: tree.uniforms.uMoves, uStir: tree.uniforms.uStir, uGust: tree.uniforms.uGust } : {}) }, side: THREE.FrontSide,
    vertexShader: `attribute float aGlass; attribute vec3 aColor; attribute vec2 aString; attribute vec3 aHang; uniform vec4 uLevels, uHim; varying vec3 vN, vV, vC, vIn, vEyeIn; varying float vL, vG;
      ${tree?.glsl ?? PLAIN}
      void main() { vL = aString.x < .5 ? uLevels.x : uLevels.y; vG = aGlass; vC = aColor;
        vec3 at = instanceMatrix[3].xyz, to = at - cameraPosition; float d = length(to), big = length(instanceMatrix[0].xyz);
        // one lamp is one thing: right before the lens or before him it draws back into its socket, all of it at once; with its bough or branch it goes too. Near by it is as small as a real one beside him
        float k = smoothstep(1.7, 2.7, d) * min(limb_(aHang.z), grown_(aHang.xy)); if (uHim.w > .5) { vec3 w = uHim.xyz - cameraPosition; float far = length(w); w /= far; float along = dot(to, w); if (along > 0. && along < far - .7) { float hole = .45 + .75 * along / far; k *= smoothstep(hole, hole + .35, length(to - w * along)); } }
        vec3 p = position; float s = mix(.74, 1., smoothstep(9., 24., d));
        if (aGlass < -1.5) { float t = -2. - aGlass; p.y = mix(-1.1, -max(aString.y / big - .1, 1.3) / s, t); p.x += sin(t * 3.14) * .16; p.xz *= .7 / s; }   // the wire reaches the wood, wherever that is
        vIn = p; p *= s * k; if (aGlass > .5) p *= 1. + .07 * vL;
        vec4 v = viewMatrix * (modelMatrix * instanceMatrix * vec4(p, 1.) + vec4(bent_(at, aHang.z) + swing_(aHang.xy) + (aHang.x > .5 ? gust_(at) : vec3(0.)), 0.)); vV = -v.xyz; vN = mat3(viewMatrix) * mat3(instanceMatrix) * normal; vEyeIn = transpose(mat3(instanceMatrix)) * (cameraPosition - at) / (big * big * s); gl_Position = projectionMatrix * v; if (k < .03) gl_Position = vec4(2., 2., 2., 1.); }`,
    // Coloured glass with a glowing wire in it: bright where the line of sight comes near the wire, the colour deepest at the rim, where one looks through the most glass; switched off it is dark coloured glass with the room in it.
    fragmentShader: `uniform float uGain; varying vec3 vN, vV, vC, vIn, vEyeIn; varying float vL, vG;
      void main() { vec3 n = normalize(vN), v = normalize(vV); float f = clamp(dot(n, v), 0., 1.), rim = pow(1. - f, 3.); vec3 h = normalize(v + vec3(.35, .75, .2)), c; float shine = pow(max(dot(n, h), 0.), 90.);
        if (vG > .5) {
          vec3 look = normalize(vIn - vEyeIn), a = vIn - vec3(0., .12, 0.); float y = clamp(a.y - look.y * dot(a.xz, look.xz) / max(dot(look.xz, look.xz), .05), 0., .95); vec3 w = a - vec3(sin(y * 26.) * .07, y, cos(y * 26.) * .07); float off = length(w - look * dot(w, look)), l = vL * vL;
          vec3 white = mix(vec3(1., .82, .55), vC, .25), body = vC * (.55 + .45 * f);
          c = body * (.045 + 1.15 * l) * mix(1.25, .7, rim) + (white * exp(-off * off * 14.) * 1.5 + white * exp(-off * off * 190.) * 3.) * l + vC * exp(-off * off * 260.) * .12;   // the wire can be seen in the dark lamp too
          vec3 r = reflect(-v, n); c += (.05 + .75 * rim) * mix(vec3(.10, .065, .04), vec3(.62, .52, .42), smoothstep(-.1, .9, r.y)) * .55;
          c = c * uGain + vec3(1., .9, .78) * (shine * .9 + .35 * smoothstep(.93, .96, dot(n, normalize(v + vec3(-.55, .5, .1)))));   // the lamp, and the small square of a window
        } else if (vG > -.5) { float in_ = smoothstep(-.75, -.5, vIn.y); c = vec3(.016, .062, .032) * (.35 + .9 * max(n.y * .5 + .5, 0.) * f) + vC * vL * vL * .22 * in_ + vec3(.5, .5, .45) * shine * .25; }
        else if (vG > -1.5) c = vec3(.55, .33, .10) * (.12 + .5 * f * f) + vC * vL * vL * .5 + vec3(1., .85, .5) * shine;
        else c = vec3(.012, .05, .022) * (.4 + 1.2 * f) + vec3(.4) * shine * .12;
        gl_FragColor = vec4(c, 1.);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }` });
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), up = new THREE.Vector3(0, 1, 0), dir = new THREE.Vector3(), at = new THREE.Vector3(), size = new THREE.Vector3();
  const total = n + lamps.length, pos = new Float32Array(total * 4), col = new Float32Array(total * 3), str = new Float32Array(total), bcol = new Float32Array(n * 3), mats = new Float32Array(n * 16), hang = new Float32Array(n * 4);
  bulbs.forEach((b, i) => {
    dir.set(...(b.up ?? [Math.sin(i * 12.9) * .35, 1, Math.cos(i * 78.2) * .35])).normalize(); q.setFromUnitVectors(up, dir);
    m.compose(at.set(...b.p), q, size.setScalar(b.r * .8)); m.toArray(mats, i * 16); hang.set(tree ? tree.on(...b.p, dir) : [0, 0, 0, b.r * 1.4], i * 4);
    b.color.toArray(bcol, i * 3); b.color.toArray(col, i * 3); str[i] = b.s; pos.set([b.p[0], b.p[1] + b.r * .35, b.p[2], b.r * 3.6], i * 4);
  });
  lamps.forEach((l, k) => { const i = n + k; pos.set([...l.p, l.r], i * 4); lin(l.color).multiplyScalar(l.gain ?? 1).toArray(col, i * 3); str[i] = l.level; });
  const sets = [[Math.min(n, NEAR_MAX), false], [Math.min(n, FINE_MAX), true]].map(([most, fine]) => { const g = bulbShape(fine), mesh = new THREE.InstancedMesh(g, material, most), attr = (name, k) => { const a = new THREE.InstancedBufferAttribute(new Float32Array(most * k), k).setUsage(THREE.DynamicDrawUsage); g.setAttribute(name, a); return a; }; mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage); mesh.name = 'Bulbs'; mesh.frustumCulled = false; mesh.userData.noRay = true; mesh.count = 0; if (n) group.add(mesh); return { most, mesh, color: attr('aColor', 3), string: attr('aString', 2), hang: attr('aHang', 3), n: 0 }; });
  const mesh = sets[0].mesh, seenFrom = new THREE.Vector3(1e9, 0, 0);
  function pick(eye) { // which bulbs are near enough to be real ones; only worked out again after the camera has moved 2 units
    if (eye.distanceToSquared(seenFrom) < 4) return; seenFrom.copy(eye); sets[0].n = sets[1].n = 0;
    for (let i = 0, j = 0; i < n; i++, j += 4) {
      const x = pos[j] - eye.x, y = pos[j + 1] - eye.y, z = pos[j + 2] - eye.z, d = x * x + y * y + z * z; if (d > NEAR * NEAR) continue;
      const o = d < FINE * FINE && sets[1].n < sets[1].most ? sets[1] : sets[0], k = o.n; if (k >= o.most) continue; o.n++; const to = o.mesh.instanceMatrix.array;
      for (let a = 0; a < 16; a++) to[k * 16 + a] = mats[i * 16 + a]; for (let a = 0; a < 3; a++) { o.color.array[k * 3 + a] = bcol[i * 3 + a]; o.hang.array[k * 3 + a] = hang[j + a]; } o.string.array[k * 2] = str[i]; o.string.array[k * 2 + 1] = hang[j + 3];
    }
    for (const o of sets) { o.mesh.count = o.n; o.mesh.visible = o.n > 0; o.mesh.instanceMatrix.needsUpdate = o.color.needsUpdate = o.string.needsUpdate = o.hang.needsUpdate = true; }
  }

  // The glow around each light: a soft disc that always faces the camera and never gets smaller than a few pixels, so the tree sparkles from afar too.
  const wide = { value: 1 }, quad = new THREE.InstancedBufferGeometry(); quad.setAttribute('position', new THREE.BufferAttribute(new Float32Array([-1, -1, 0, 1, -1, 0, 1, 1, 0, -1, 1, 0]), 3)); quad.setIndex([0, 1, 2, 0, 2, 3]);
  quad.setAttribute('aAt', new THREE.InstancedBufferAttribute(pos, 4)); quad.setAttribute('aColor', new THREE.InstancedBufferAttribute(col, 3)); quad.setAttribute('aString', new THREE.InstancedBufferAttribute(str, 1));
  { const a = new Float32Array(total * 3); for (let i = 0; i < n; i++) for (let k = 0; k < 3; k++) a[i * 3 + k] = hang[i * 4 + k]; quad.setAttribute('aHang', new THREE.InstancedBufferAttribute(a, 3)); }
  quad.instanceCount = total;
  const glow = new THREE.Mesh(quad, new THREE.ShaderMaterial({ uniforms: { uLevels: levels, uGain: gain, uWide: wide, ...(tree ? { uLimbs: tree.uniforms.uLimbs, uGrown: tree.uniforms.uGrown, uMoves: tree.uniforms.uMoves, uStir: tree.uniforms.uStir, uGust: tree.uniforms.uGust } : {}) }, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    vertexShader: `attribute vec4 aAt; attribute vec3 aColor; attribute float aString; attribute vec3 aHang; uniform vec4 uLevels; uniform float uWide; varying vec2 vP; varying vec3 vC;
      ${tree?.glsl ?? PLAIN}
      void main() { float l = aString < .5 ? uLevels.x : aString < 1.5 ? uLevels.y : aString < 2.5 ? uLevels.z : uLevels.w; vP = position.xy;
        vec4 v = viewMatrix * vec4(aAt.xyz + bent_(aAt.xyz, aHang.z) + swing_(aHang.xy) + (aHang.x > .5 ? gust_(aAt.xyz) : vec3(0.)), 1.); float d = -v.z, r = aAt.w * uWide * (1. + max(d - 20., 0.) * (aString < 1.5 ? .0035 : .002));
        float star = aString > 2.5 ? 1. - smoothstep(9., 46., d) : 0.;   // the star: whoever stands beside it sees a small warm halo behind it, not a fog before everything; from afar it shines through the needles as it always did
        r *= 1. - .62 * star; v.xyz += normalize(-v.xyz) * mix(min(aAt.w * .5, d * .3), -1.7, min(star * 2., 1.)); v.xy += position.xy * r; gl_Position = projectionMatrix * v; if (l < .01) gl_Position = vec4(2., 2., 2., 1.);
        vC = aColor * l * l * smoothstep(.4, 2.5, d) * (aString > 1.5 && aString < 2.5 ? smoothstep(18., 60., d) : 1.) * mix(vec3(1.), vec3(.60, .33, .16), star); if (aString < 1.5) vC *= mix(min(limb_(aHang.z), grown_(aHang.xy)), 1., smoothstep(10., 16., d)); }`,
    fragmentShader: `uniform float uGain; varying vec2 vP; varying vec3 vC;
      void main() { float d = length(vP); if (d > 1.) discard; float g = exp(-d * d * 7.) * .17 + exp(-d * d * 42.) * .8; g *= 1. - d * d; vec3 c = vC * g * uGain; gl_FragColor = vec4(pow(c / (1. + c * .35), vec3(.62)), 1.); }` }));
  glow.name = 'Glow'; glow.frustumCulled = false; glow.renderOrder = 25; glow.userData.noRay = true; group.add(glow);

  // The real light near the player.
  const light = new THREE.PointLight(0xffffff, 0, 13, 2), want = new THREE.Vector3(), tint = new THREE.Color(), soft = new THREE.Color(1, .80, .62), sum = new THREE.Vector3(), eye = new THREE.Vector3();
  light.name = 'GarlandLight'; group.add(light);
  let power = 1, plain = 1, next = 0, strength = 0, first = true, wantPower = 0;
  const swing = { a: 1, b: 1 };

  return {
    group, light, mesh, glow, count: n, swing,
    average: [bulbs.filter(b => !b.s), bulbs.filter(b => b.s)].map(l => l.reduce((c, b) => c.add(b.color), new THREE.Color(0, 0, 0)).multiplyScalar(1 / Math.max(l.length, 1))),
    /** garland 0..1, lamps 0..1, star 0..1, gain of the glows, plain = the soft light that always finds the avatar. */
    setMood(o) { power = o.garland; plain = o.plain; levels.value.z = o.lamps; levels.value.w = o.star; gain.value = o.gain; },
    setQuality(q) { wide.value = q === 'low' ? .75 : 1; },        // smaller discs: less to paint twice
    update(dt, t, focus, camera) {
      const w = .5 + .5 * Math.cos(t * Math.PI * 2 / 7); swing.a = (.2 + .8 * w) * power; swing.b = (1 - .8 * w) * power;
      levels.value.x = swing.a; levels.value.y = swing.b; if (n) pick(camera.position); if (focus) him.value.set(focus.x, focus.y + .9, focus.z, 1); else him.value.w = 0;
      if (!focus) return;
      if ((next -= dt) <= 0) {
        next = .12; let total = 0, r = 0, g = 0, b = 0; sum.set(0, 0, 0);
        for (let i = 0, j = 0; i < n; i++, j += 4) {
          const x = pos[j] - focus.x, y = pos[j + 1] - focus.y - 1, z = pos[j + 2] - focus.z, d = x * x + y * y + z * z; if (d > 150) continue;
          const l = str[i] ? swing.b : swing.a, k = l * l * (1 - d / 150) / (1 + d * .12); total += k; r += k * bcol[i * 3]; g += k * bcol[i * 3 + 1]; b += k * bcol[i * 3 + 2]; sum.x += k * pos[j]; sum.y += k * pos[j + 1]; sum.z += k * pos[j + 2];
        }
        const share = Math.min(total, 1); eye.set(focus.x, focus.y + 1, focus.z); want.copy(camera.position).sub(eye).normalize().multiplyScalar(3).add(eye); want.y += 2.2;
        tint.copy(soft).multiplyScalar(plain); if (total > .02) { want.lerp(sum.multiplyScalar(1 / total), share * .7); want.y += .4 * share; tint.r += r / total * share * 1.6; tint.g += g / total * share * 1.6; tint.b += b / total * share * 1.6; }
        wantPower = Math.max(tint.r, tint.g, tint.b, 1e-3); tint.multiplyScalar(1 / wantPower);
      }
      const k = first ? 1 : 1 - Math.exp(-dt * 5); first = false; light.position.lerp(want, k); light.color.lerp(tint, k); strength += (wantPower - strength) * k; light.intensity = strength * 9;
    },
  };
}
