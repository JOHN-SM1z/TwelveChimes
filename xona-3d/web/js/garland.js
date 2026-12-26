// The garland: every bulb of the tree in one draw call, every glow (bulbs, star, lamps) in a second one, and one real light that stays near the player.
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

const NEAR_MAX = 160, NEAR = 58;   // so many real bulbs at most, and only this near: farther away the glow with its bright middle looks the same

export function createGarland(bulbs, lamps = []) {
  const n = bulbs.length, group = new THREE.Group(); group.name = 'Garland';
  const levels = { value: new THREE.Vector4(1, 1, 1, 1) }, gain = { value: 1 };        // string A, string B, lamps, star

  const shown = Math.min(n, NEAR_MAX);
  // The glass: a pointed drop on a dark socket (vertex colour r = 1: glass, 0: socket).
  const outline = [[0, -.95], [.42, -.95], [.45, -.42], [.5, -.4], [.86, .05], [1, .5], [.88, .98], [.52, 1.5], [.16, 1.86], [0, 1.95]].map(([x, y]) => new THREE.Vector2(x, y));
  const glass = new THREE.LatheGeometry(outline, 7), kind = new Float32Array(glass.attributes.position.count);
  for (let i = 0; i < kind.length; i++) kind[i] = glass.attributes.position.getY(i) > -.41 ? 1 : 0;
  glass.setAttribute('aGlass', new THREE.BufferAttribute(kind, 1));
  const mesh = new THREE.InstancedMesh(glass, new THREE.ShaderMaterial({ uniforms: { uLevels: levels, uGain: gain }, side: THREE.FrontSide,
    vertexShader: `attribute float aGlass, aString; attribute vec3 aColor; uniform vec4 uLevels; varying vec3 vN, vV, vC; varying float vL, vG;
      void main() { vL = aString < .5 ? uLevels.x : uLevels.y; vG = aGlass; vC = aColor;
        vec4 v = viewMatrix * modelMatrix * instanceMatrix * vec4(position * (1. + .22 * vL * aGlass), 1.); vV = -v.xyz; vN = mat3(viewMatrix) * mat3(instanceMatrix) * normal; gl_Position = projectionMatrix * v; }`,
    fragmentShader: `uniform float uGain; varying vec3 vN, vV, vC; varying float vL, vG;
      void main() { vec3 n = normalize(vN), v = normalize(vV); float f = clamp(dot(n, v), 0., 1.); vec3 h = normalize(v + vec3(.35, .75, .2)); float shine = pow(max(dot(n, h), 0.), 60.);
        vec3 white = vec3(1., .80, .50), lit = mix(vC * vec3(.85, .5, .42), mix(vC, white, .3) * 2.5, f * f) * (.035 + 1.2 * vL * vL);
        vec3 c = mix(vec3(.012, .010, .008) * (1. + 2. * f) + vC * .08 * vL, lit + vC * .02, step(.5, vG)) * uGain + vec3(1., .86, .7) * shine * .7;
        gl_FragColor = vec4(c, 1.);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }` }), shown);
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), up = new THREE.Vector3(0, 1, 0), dir = new THREE.Vector3(), at = new THREE.Vector3(), size = new THREE.Vector3();
  const total = n + lamps.length, pos = new Float32Array(total * 4), col = new Float32Array(total * 3), str = new Float32Array(total), bcol = new Float32Array(n * 3), mats = new Float32Array(n * 16);
  bulbs.forEach((b, i) => {
    dir.set(...(b.up ?? [Math.sin(i * 12.9) * .35, 1, Math.cos(i * 78.2) * .35])).normalize(); q.setFromUnitVectors(up, dir);
    m.compose(at.set(...b.p), q, size.setScalar(b.r * .8)); m.toArray(mats, i * 16);
    b.color.toArray(bcol, i * 3); b.color.toArray(col, i * 3); str[i] = b.s; pos.set([b.p[0], b.p[1] + b.r * .35, b.p[2], b.r * 3.6], i * 4);
  });
  lamps.forEach((l, k) => { const i = n + k; pos.set([...l.p, l.r], i * 4); lin(l.color).multiplyScalar(l.gain ?? 1).toArray(col, i * 3); str[i] = l.level; });
  const nearColor = new THREE.InstancedBufferAttribute(new Float32Array(shown * 3), 3), nearString = new THREE.InstancedBufferAttribute(new Float32Array(shown), 1);
  glass.setAttribute('aColor', nearColor); glass.setAttribute('aString', nearString); mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
  const seenFrom = new THREE.Vector3(1e9, 0, 0);
  function pick(eye) { // which bulbs are near enough to be real ones; only worked out again after the camera has moved 3 units
    if (eye.distanceToSquared(seenFrom) < 9) return; seenFrom.copy(eye); let k = 0; const to = mesh.instanceMatrix.array;
    for (let i = 0, j = 0; i < n && k < shown; i++, j += 4) {
      const x = pos[j] - eye.x, y = pos[j + 1] - eye.y, z = pos[j + 2] - eye.z; if (x * x + y * y + z * z > NEAR * NEAR) continue;
      for (let a = 0; a < 16; a++) to[k * 16 + a] = mats[i * 16 + a]; nearColor.array[k * 3] = bcol[i * 3]; nearColor.array[k * 3 + 1] = bcol[i * 3 + 1]; nearColor.array[k * 3 + 2] = bcol[i * 3 + 2]; nearString.array[k++] = str[i];
    }
    mesh.count = k; mesh.instanceMatrix.needsUpdate = nearColor.needsUpdate = nearString.needsUpdate = true;
  }
  mesh.name = 'Bulbs'; mesh.frustumCulled = false; mesh.userData.noRay = true; if (n) group.add(mesh);

  // The glow around each light: a soft disc that always faces the camera and never gets smaller than a few pixels, so the tree sparkles from afar too.
  const wide = { value: 1 }, quad = new THREE.InstancedBufferGeometry(); quad.setAttribute('position', new THREE.BufferAttribute(new Float32Array([-1, -1, 0, 1, -1, 0, 1, 1, 0, -1, 1, 0]), 3)); quad.setIndex([0, 1, 2, 0, 2, 3]);
  quad.setAttribute('aAt', new THREE.InstancedBufferAttribute(pos, 4)); quad.setAttribute('aColor', new THREE.InstancedBufferAttribute(col, 3)); quad.setAttribute('aString', new THREE.InstancedBufferAttribute(str, 1));
  quad.instanceCount = total;
  const glow = new THREE.Mesh(quad, new THREE.ShaderMaterial({ uniforms: { uLevels: levels, uGain: gain, uWide: wide }, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    vertexShader: `attribute vec4 aAt; attribute vec3 aColor; attribute float aString; uniform vec4 uLevels; uniform float uWide; varying vec2 vP; varying vec3 vC;
      void main() { float l = aString < .5 ? uLevels.x : aString < 1.5 ? uLevels.y : aString < 2.5 ? uLevels.z : uLevels.w; vP = position.xy;
        vec4 v = viewMatrix * vec4(aAt.xyz, 1.); float d = -v.z, r = aAt.w * uWide * (1. + max(d - 20., 0.) * (aString < 1.5 ? .0035 : .002));
        v.xyz += normalize(-v.xyz) * min(aAt.w * .5, d * .3); v.xy += position.xy * r; gl_Position = projectionMatrix * v; if (l < .01) gl_Position = vec4(2., 2., 2., 1.);
        vC = aColor * l * l * smoothstep(.4, 2.5, d); }`,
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
      levels.value.x = swing.a; levels.value.y = swing.b; if (n) pick(camera.position);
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
