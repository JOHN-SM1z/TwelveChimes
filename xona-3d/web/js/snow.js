// The winter outside the window and the dust inside. Both are drawn by the graphics card alone: nothing is counted here per frame but the time.
import * as THREE from 'three';

const time = { value: 0 }, morning = { value: 0 }, near = { value: 1 };

/** The view through the living-room window (the game's own NightWindow shader): snow past a block of flats, lit windows, frost.
 *  It is worked out from where the camera looks through the glass, so flakes and houses shift against each other. */
export function windowMaterial() {
  const m = new THREE.ShaderMaterial({
    name: 'RM_NightWindow', uniforms: { uTime: time, uMorning: morning }, defines: { LAYERS: 3 }, side: THREE.DoubleSide,
    vertexShader: `varying vec3 vWorld; void main() { vec4 w = modelMatrix * vec4(position, 1.); vWorld = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }`,
    fragmentShader: `uniform float uTime, uMorning; varying vec3 vWorld;
      float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
      float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f);
        return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + 1.), f.x), f.y); }
      float flakes(vec2 p, float cell, float speed, float seed, float blur) {
        p.y += uTime * speed; p.x += sin(uTime * .35 + seed) * cell * .4 + sin(p.y / cell * .7 + seed) * cell * .25;
        vec2 id = floor(p / cell), at = vec2(hash(id + seed), hash(id * 1.7 + seed + 9.1)) * .7 + .15; float size = mix(.04, .1, hash(id + seed * 3.3));
        return (1. - smoothstep(size * .4, size + blur, length(p / cell - id - at))) * step(.35, hash(id * 2.3 + seed)); }
      void main() {
        const vec3 skyLow = vec3(.0078, .0065, .0125), skyHigh = vec3(.0009, .0014, .0035);
        vec3 ray = vWorld - cameraPosition; ray /= max(abs(ray.z), 1e-3);
        vec3 c = mix(skyLow, skyHigh, clamp(ray.y * .9 + .35, 0., 1.));
        vec2 h = vWorld.xy + ray.xy * 1500.; float roof = 560. + (h.x > 420. ? 170. : 0.);
        if (h.y < roof) {
          vec2 cell = vec2(150., 165.), id = floor(h / cell), at = fract(h / cell); float who = hash(id + 3.7);
          float pane = step(.24, at.x) * step(at.x, .76) * step(.3, at.y) * step(at.y, .82), bars = min(step(abs(at.x - .5), .018) + step(abs(at.y - .66), .014), 1.);
          vec3 lamp = who > .86 ? vec3(.10, .21, .79) * (.7 + .3 * noise(vec2(uTime * 3. + who * 50., who))) : mix(vec3(1., .34, .064), vec3(1., .64, .264), hash(id + 8.1));
          vec3 lit = lamp * step(.45, who) * (.55 + .45 * at.y) * (.75 + .25 * step(.36, abs(at.x - .5) * 2.));
          c = mix(vec3(.0024, .0022, .0029) * (.85 + .3 * hash(id)), vec3(.001, .0011, .0019) + lit * .9, pane * (1. - bars));
          c = mix(c, vec3(.0085, .009, .0153), step(.2, at.x) * step(at.x, .8) * step(.265, at.y) * step(at.y, .3));
          c = mix(c, vec3(.0116, .0116, .0194), smoothstep(roof - 26., roof - 18., h.y));
          c = mix(c, skyLow, .35);
        }
        vec2 p = vWorld.xy;
        float snow = flakes(p + ray.xy * 26., 13., 17., 1.3, .05) * .9 + flakes(p + ray.xy * 80., 19., 24., 5.1, .04) * .7;
        #if LAYERS > 2
          snow += flakes(p + ray.xy * 190., 30., 34., 9.7, .05) * .55;
        #endif
        #if LAYERS > 3
          snow += flakes(p + ray.xy * 420., 48., 48., 14.2, .06) * .4;
        #endif
        c += snow * vec3(.30, .30, .37);
        vec2 u = (p - vec2(12., 88.)) / vec2(112., 86.) + .5, q = vec2(fract(u.x * 3.), u.y);           // frost grows in from the edges of each pane
        float edge = min(min(q.x, 1. - q.x) * .45, min(q.y, 1. - q.y)), ice = noise(p * .55) * .5 + noise(p * 1.3 + 7.) * .3 + noise(p * 3.1 + 3.) * .2;
        c = mix(c, vec3(.032, .048, .10), (1. - smoothstep(0., .17, edge - ice * .1 + .03)) * .7 * (.55 + .45 * ice));
        gl_FragColor = vec4(c, 1.);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }` });
  m.userData.setQuality = q => { const n = { low: 2, mid: 3, high: 4 }[q]; if (m.defines.LAYERS !== n) { m.defines.LAYERS = n; m.needsUpdate = true; } };
  return m;
}

/** Specks of dust in the lamp light, right around the camera: they say how small everybody is. One draw call. */
export function createDust(count = 70) {
  const seed = new Float32Array(count * 3); for (let i = 0; i < seed.length; i++) seed[i] = Math.random();
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(seed, 3));
  const warm = new THREE.Color(1, .74, .45), size = { value: 800 };
  const m = new THREE.ShaderMaterial({ uniforms: { uTime: time, uColor: { value: warm }, uSize: size, uLevel: near }, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    vertexShader: `uniform float uTime, uSize; varying float vA;
      void main() { const vec3 box = vec3(18., 11., 18.);
        vec3 s = position, w = s * box + vec3(sin(uTime * .11 + s.y * 40.), uTime * (.02 + s.x * .06) + sin(uTime * .3 + s.z * 30.) * .1, cos(uTime * .09 + s.x * 50.)) * vec3(1.2, 1., 1.2);
        w = mod(w - cameraPosition, box) - box * .5; vec4 v = viewMatrix * vec4(w, 0.); v.w = 1.;
        vec3 e = abs(w) / (box * .5); vA = (1. - smoothstep(.6, 1., max(e.x, max(e.y, e.z)))) * smoothstep(.6, 2., -v.z) * (.5 + .5 * sin(uTime * (.4 + s.y) + s.z * 40.));
        gl_Position = projectionMatrix * v; gl_PointSize = clamp(uSize * (.02 + .035 * s.x) / max(-v.z, .5), 1., 7.); }`,
    fragmentShader: `uniform vec3 uColor; uniform float uLevel; varying float vA; void main() { float d = length(gl_PointCoord - .5) * 2.; gl_FragColor = vec4(uColor * (vA * uLevel * .30 * max(0., 1. - d * d)), 1.); }` });
  const points = new THREE.Points(g, m); points.frustumCulled = false; points.renderOrder = 30; points.name = 'Dust'; points.userData.noRay = true;
  return { points, resize(h) { size.value = h; } };
}

/** t: seconds. level: how strongly the dust shows (lamps on 1, night 0.4). */
export function updateSnow(t, level = 1) { time.value = t % 3600; near.value = level; }
