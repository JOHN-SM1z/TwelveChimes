// The room itself: renderer, light of the evening, materials, the ray for aiming, quality levels.
// The light is the game's own (RoomLightTuning, Stage1GreyboxBuilder.Light): lamp light with one shadow, light on the walls, a floor lamp, a cold window, haze,
// and the same picture curve (neutral curve, exposure +0.1, contrast 9, saturation 6, vignette 0.27). Unity's light numbers count here times pi.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { createGarland, readBulbs, standInBulbs } from './garland.js';
import { createDust, updateSnow, windowMaterial } from './snow.js';
import { screen } from './screen.js';
import { dress, fringes, fewer } from './surfaces.js';

const ROOT = new URL('../', import.meta.url), PI = Math.PI;
const srgb = (r, g, b) => new THREE.Color().setRGB(r, g, b, THREE.SRGBColorSpace), linear = (r, g, b) => new THREE.Color(r, g, b);
const LEVELS = ['low', 'mid', 'high'];
const QUALITY = {
  low: { ratio: 1, shadow: 1024, soft: false, normals: false, cheap: true, aniso: 1, vignette: false, dust: false },
  mid: { ratio: 1.5, shadow: 2048, soft: true, normals: true, cheap: false, aniso: 4, vignette: true, dust: true },
  high: { ratio: 2, shadow: 2048, soft: true, normals: true, cheap: false, aniso: 4, vignette: true, dust: true },
};

// Light, haze and glow of the two evenings. sky/ground: light from everywhere; key: ceiling lamp; fill: its light on walls and furniture; tree: what the garland gives.
const MOODS = {
  evening: { sky: srgb(.40, .36, .32), ground: srgb(.24, .18, .13), hemi: PI * 1.1, keyColor: linear(1, .68, .43), key: 1.6 * PI, fillColor: linear(1, .617, .381), fill: 13000 * PI, window: 900 * PI, lamp: 2300 * PI,
    tree: 9 * PI, haze: srgb(.16, .11, .08), shades: 1, garland: .8, star: .55, gain: .62, plain: 1, lampGlow: .8, exposure: 1.0718, dust: 1 },
  night: { sky: srgb(.115, .12, .185), ground: srgb(.09, .072, .066), hemi: PI * 1.65, keyColor: linear(1, .807, .645), key: .26 * PI, fillColor: linear(1, .72, .5), fill: 850 * PI, window: 2600 * PI, lamp: 420 * PI,
    tree: 20 * PI, haze: srgb(.035, .035, .055), shades: .035, garland: 1, star: 1, gain: .85, plain: 2.2, lampGlow: .1, exposure: 1.55, dust: .5 },
};

// ---------------- The picture curve and a cheaper soft shadow, for every material of the page ----------------

THREE.ShaderChunk.tonemapping_pars_fragment = THREE.ShaderChunk.tonemapping_pars_fragment.replace('vec3 CustomToneMapping( vec3 color ) { return color; }', `
  vec3 xonaCurve( vec3 x ) { return ( x * ( .2 * x + .0696 ) + .00544 ) / ( x * ( .2 * x + .29 ) + .0816 ) - .0666667; }
  vec3 CustomToneMapping( vec3 color ) {
    color = .18 * pow( max( color * toneMappingExposure, vec3( 1e-5 ) ) / .18, vec3( 1.09 ) );
    color = max( mix( vec3( dot( color, vec3( .2126, .7152, .0722 ) ) ), color, 1.06 ), 0. );
    return clamp( xonaCurve( color * 1.31338 ) * 1.31338, 0., 1. );
  }`);
{ // PCF_SOFT: 9 looks at the map with smooth weights; PCF: 4 looks (three.js takes 17 to 25)
  const chunk = THREE.ShaderChunk.shadowmap_pars_fragment, a = chunk.indexOf('#if defined( SHADOWMAP_TYPE_PCF )'), b = chunk.indexOf('#elif defined( SHADOWMAP_TYPE_VSM )');
  if (a > 0 && b > a) THREE.ShaderChunk.shadowmap_pars_fragment = chunk.slice(0, a) + `#if defined( SHADOWMAP_TYPE_PCF )
      vec2 px = 1. / shadowMapSize, st = shadowCoord.xy * shadowMapSize - .5, f = fract( st ), uv = ( floor( st ) + .5 ) * px;
      shadow = mix( mix( texture2DCompare( shadowMap, uv, shadowCoord.z ), texture2DCompare( shadowMap, uv + vec2( px.x, 0. ), shadowCoord.z ), f.x ),
        mix( texture2DCompare( shadowMap, uv + vec2( 0., px.y ), shadowCoord.z ), texture2DCompare( shadowMap, uv + px, shadowCoord.z ), f.x ), f.y );
    #elif defined( SHADOWMAP_TYPE_PCF_SOFT ) && defined( XONA_WIDE )   // 16 looks: on the white table cloth the steps of the map would show
      vec2 px = 1. / shadowMapSize, st = shadowCoord.xy * shadowMapSize - .5, f = fract( st ), g = 1. - f, uv = ( floor( st ) + .5 ) * px;
      vec4 wx = vec4( g.x * g.x * g.x, 4. - 6. * f.x * f.x + 3. * f.x * f.x * f.x, 4. - 6. * g.x * g.x + 3. * g.x * g.x * g.x, f.x * f.x * f.x ) / 6., wy = vec4( g.y * g.y * g.y, 4. - 6. * f.y * f.y + 3. * f.y * f.y * f.y, 4. - 6. * g.y * g.y + 3. * g.y * g.y * g.y, f.y * f.y * f.y ) / 6.;
      #define LOOK( X, Y ) texture2DCompare( shadowMap, uv + vec2( X, Y ) * px, shadowCoord.z )
      #define ROW( Y ) dot( wx, vec4( LOOK( -1., Y ), LOOK( 0., Y ), LOOK( 1., Y ), LOOK( 2., Y ) ) )
      shadow = dot( wy, vec4( ROW( -1. ), ROW( 0. ), ROW( 1. ), ROW( 2. ) ) );
    #elif defined( SHADOWMAP_TYPE_PCF_SOFT )
      vec2 px = 1. / shadowMapSize, st = shadowCoord.xy * shadowMapSize, f = fract( st ), uv = ( floor( st ) + .5 ) * px;
      vec3 wx = vec3( .5 * ( 1. - f.x ) * ( 1. - f.x ), .5 + f.x - f.x * f.x, .5 * f.x * f.x ), wy = vec3( .5 * ( 1. - f.y ) * ( 1. - f.y ), .5 + f.y - f.y * f.y, .5 * f.y * f.y );
      #define LOOK( X, Y ) texture2DCompare( shadowMap, uv + vec2( X, Y ) * px, shadowCoord.z )
      shadow = dot( wy, vec3( dot( wx, vec3( LOOK( -1., -1. ), LOOK( 0., -1. ), LOOK( 1., -1. ) ) ), dot( wx, vec3( LOOK( -1., 0. ), LOOK( 0., 0. ), LOOK( 1., 0. ) ) ), dot( wx, vec3( LOOK( -1., 1. ), LOOK( 0., 1. ), LOOK( 1., 1. ) ) ) ) );
    ` + chunk.slice(b);
}

// ---------------- Files ----------------

const files = new Map(); let report = null, best = 0;
function progress() { let have = 0, all = 0; for (const f of files.values()) { have += f.have; all += Math.max(f.all, f.have); } best = Math.max(best, all ? have / all * .92 : 0); report?.(best); }
const full = url => new URL(String(url).replace(/^(\.{0,2}\/)+/, ''), ROOT).href;

/** A phone's line drops for a moment now and then: a file that did not come is asked for three times more, over six seconds, before giving up. */
async function fetchBytes(url, guess = 40000) {
  for (let i = 0; ; i++) try { return await fetchOnce(url, guess); } catch (e) { if (i >= 3 || /: 4(?!29|08)\d\d$/.test(e.message)) throw e; await new Promise(r => setTimeout(r, 500 * 3 ** i)); }
}
async function fetchOnce(url, guess) {
  const f = { have: 0, all: guess }; files.set(url, f);
  const r = await fetch(full(url)); if (!r.ok) { files.delete(url); throw new Error(`${url}: ${r.status}`); }
  const size = +r.headers.get('content-length'); if (size && !r.headers.get('content-encoding')) f.all = size;
  if (!r.body?.getReader) { const b = await r.arrayBuffer(); f.have = f.all = b.byteLength; progress(); return b; }
  const reader = r.body.getReader(), parts = []; for (;;) { const { done, value } = await reader.read(); if (done) break; parts.push(value); f.have += value.length; progress(); }
  f.all = f.have; const out = new Uint8Array(f.have); let at = 0; for (const p of parts) { out.set(p, at); at += p.length; } return out.buffer;
}
const readJson = async (url, guess) => JSON.parse(new TextDecoder().decode(await fetchBytes(url, guess)));

/** A .glb file; its materials carry only names (see makeMaterials). */
export async function loadGltf(url) { return new GLTFLoader().parseAsync(await fetchBytes(url, 700000), ''); }

const images = new Map();
function image(path) {
  if (!images.has(path)) images.set(path, (async () => {
    const link = URL.createObjectURL(new Blob([await fetchBytes(path, 35000)], { type: /\.png$/.test(path) ? 'image/png' : /\.jpe?g$/.test(path) ? 'image/jpeg' : 'image/webp' }));
    const img = new Image(); img.src = link; try { await img.decode(); } finally { URL.revokeObjectURL(link); } return new THREE.Source(img);
  })());
  return images.get(path);
}
async function texture(path, colour, d) {
  const t = new THREE.Texture(); t.source = await image(path); t.name = path; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.colorSpace = colour ? THREE.SRGBColorSpace : THREE.NoColorSpace;
  t.anisotropy = QUALITY[state.quality].aniso; const repeat = !colour && d.normalRepeat ? d.normalRepeat : d.repeat; if (repeat) t.repeat.set(...repeat); if (d.offset) t.offset.set(...d.offset); t.needsUpdate = true; return t;
}

// ---------------- Materials ----------------

const state = { quality: 'mid' }, made = new Set(); let env = null;
// The game's extra lights, seen from the camera (view space), shared by all materials. They only colour surfaces (no highlights), so they cost next to nothing.
const shared = { uFillAt: { value: new THREE.Vector3() }, uFill: { value: new THREE.Color() }, uHighAt: { value: new THREE.Vector3() }, uWinAt: { value: new THREE.Vector3() }, uWin: { value: new THREE.Color() },
  uTreeA: { value: new THREE.Vector3() }, uTreeB: { value: new THREE.Vector3() }, uTree: { value: new THREE.Color() }, uHaze: { value: new THREE.Color() }, uDense: { value: .0019 } };
const PARS = `
  uniform vec3 uFillAt, uFill, uHighAt, uWinAt, uWin, uTreeA, uTreeB, uTree, uHaze; uniform float uDense;
  float xonaFar( float d2, float range ) { float k = d2 / ( range * range ); k = max( 1. - k * k, 0. ); return k * k / max( d2, 1. ); }
  #ifdef XONA_CHEAP
    void RE_Direct_Cheap( const in IncidentLight l, const in vec3 p, const in vec3 n, const in vec3 v, const in vec3 c, const in PhysicalMaterial m, inout ReflectedLight r ) {
      float d = saturate( dot( n, l.direction ) ); r.directDiffuse += d * l.color * BRDF_Lambert( m.diffuseColor );
      vec3 h = normalize( l.direction + v ); float a = 2. / max( m.roughness * m.roughness * m.roughness * m.roughness, .002 );
      r.directSpecular += d * l.color * m.specularColor * ( a + 2. ) * .04 * pow( saturate( dot( n, h ) ), a ); }
  #endif`;
const LIGHTS = `
  {
    vec3 P = geometryPosition, N = geometryNormal, sum = vec3( 0. ), l;
    #ifdef XONA_FILL
      l = uFillAt - P; float dF = dot( l, l ); sum += uFill * saturate( dot( N, l ) * inversesqrt( dF ) ) * xonaFar( dF, 420. );
    #endif
    #ifdef XONA_HIGH
      l = uHighAt - P; float dH = dot( l, l ), top = smoothstep( 138., 150., dot( P - viewMatrix[ 3 ].xyz, viewMatrix[ 1 ].xyz ) ); sum += uFill * ( 1. - .38 * top ) * ( .15 + .85 * saturate( dot( N, l ) * inversesqrt( dH ) ) ) * xonaFar( max( dH, 6400. ), 520. );   // never nearer than 80: he climbs up to it, and his red coat must stay red
    #endif
    #ifndef XONA_CHEAP
      l = uWinAt - P; float dW = dot( l, l ); sum += uWin * saturate( dot( N, l ) * inversesqrt( dW ) ) * xonaFar( dW, 190. );
    #endif
    vec3 AB = uTreeB - uTreeA; l = uTreeA + AB * saturate( dot( P - uTreeA, AB ) / dot( AB, AB ) ) - P; float dT = max( length( l ), .01 ), nT = dot( N, l ) / dT;
    #ifdef XONA_TREE
      sum += uTree * ( .55 + .45 * abs( nT ) ) * ( .016 + .022 * smoothstep( 2., 26., dT ) );   // among the bulbs themselves
    #else
      float o = max( dT, 16. );
      #ifdef XONA_HIGH
        o += 26. * top;   // above the last bulbs: their light comes from below and from far
      #endif
      sum += uTree * ( .12 + .88 * saturate( nT ) ) * 120. / ( o * ( o + 60. ) );
    #endif
    reflectedLight.directDiffuse += sum * BRDF_Lambert( material.diffuseColor );
    #ifndef XONA_GLASS   // the lamp is a direction here, not a small bulb: on a half shiny floor its reflection would be a white field
      reflectedLight.directSpecular *= mix( .2, 1., max( metalnessFactor, 1. - smoothstep( .2, .36, material.roughness ) ) );
    #endif
  }`;
// These hang on the walls: the shadow light does not reach them (it comes from one side and would leave half of them black), only the light of the room does.
const WALLS = /^RM_(Wallpaper|Ceiling|WhitePaint|Curtain|Brass|LampShade|FloorLampShade)/;

/** Gives a standard material the room's own light and haze. flags: fill, high (people), tree, walls, glass (how strong the rim is). Whoever changes the shader too must call the onBeforeCompile that is there first, and add to customProgramCacheKey. */
export function patchMaterial(m, flags = {}) {
  const on = { XONA_FILL: flags.fill, XONA_HIGH: flags.high, XONA_TREE: flags.tree, XONA_WALLS: flags.walls, XONA_GLASS: flags.glass, XONA_CHEAP: QUALITY[state.quality].cheap && !flags.glass };
  m.defines = { ...m.defines }; for (const k in on) if (on[k]) m.defines[k] = k === 'XONA_GLASS' ? Number(flags.glass).toFixed(3) : '';
  m.onBeforeCompile = s => {
    Object.assign(s.uniforms, shared);
    s.fragmentShader = s.fragmentShader
      .replace('#include <lights_physical_pars_fragment>', '#include <lights_physical_pars_fragment>' + PARS)
      .replace('#include <lights_fragment_begin>', '#ifdef XONA_CHEAP\n#undef RE_Direct\n#define RE_Direct RE_Direct_Cheap\n#endif\n'
        + THREE.ShaderChunk.lights_fragment_begin.replace('#if ( NUM_DIR_LIGHTS > 0 ) && defined( RE_Direct )', '#if ( NUM_DIR_LIGHTS > 0 ) && defined( RE_Direct ) && ! defined( XONA_WALLS )') + LIGHTS)
      .replace('#include <lights_fragment_maps>', THREE.ShaderChunk.lights_fragment_maps.replace('iblIrradiance += getIBLIrradiance( geometryNormal );', ''))   // the light from everywhere comes from the hemisphere alone
      .replace('#include <opaque_fragment>', `
        #ifdef XONA_GLASS
          float edge = 1. - saturate( abs( dot( geometryNormal, geometryViewDir ) ) ), clear = saturate( opacity + float( XONA_GLASS ) * edge * edge * edge );
          outgoingLight = min( totalSpecular, vec3( 14. ) ) + diffuse * ( irradiance * .3 + .02 ) * clear; diffuseColor.a = clear;
        #endif
        #include <opaque_fragment>
        float haze = uDense * vViewPosition.z; haze = 1. - exp( - haze * haze );
        #ifdef XONA_GLASS
          gl_FragColor.rgb = mix( gl_FragColor.rgb, uHaze * gl_FragColor.a, haze );
        #else
          gl_FragColor.rgb = mix( gl_FragColor.rgb, uHaze, haze );
        #endif`)
      .replace('#include <fog_fragment>', '');                                                             // the haze is mixed in before the picture curve, as in the game
  };
  m.customProgramCacheKey = () => 'xona'; m.userData.flags = flags; made.add(m); return m;
}

/** One more change to a material that patchMaterial() has had (SHAPES: lamp cloth, velvet) */
function also(m, key, change) { const before = m.onBeforeCompile, k = m.customProgramCacheKey(); m.onBeforeCompile = (s, r) => { before.call(m, s, r); change(s); }; m.customProgramCacheKey = () => k + key; }
/** The cloth of the floor lamp: the colours of its points are light (1 = the bulb), and between its threads the light comes through. uv: once round, once up. */
const lampCloth = m => { m.roughness = .95; m.defines.USE_UV = ''; also(m, '-lamp', s => { s.fragmentShader = s.fragmentShader.replace('#include <emissivemap_fragment>', `
  { vec2 t = vUv * vec2( 640., 230. ), f = fwidth( t ), w = cos( 6.28318 * t ), k = fract( sin( floor( t ) * 12.9898 ) * 43758.5453 ) - .5;
    totalEmissiveRadiance *= 3.1 * vColor.rgb * ( 1. + ( .11 * ( w.x + w.y ) + .20 * ( k.x + k.y ) ) * ( 1. - smoothstep( .25, .8, max( f.x, f.y ) ) ) ); }`); }); };
/** Velvet: the pile catches light where one looks along the cloth. Only what is really coloured: the white ceiling has the same material. */
const velvet = m => also(m, '-velvet', s => { s.fragmentShader = s.fragmentShader.replace('#include <opaque_fragment>', `
  { float g = max( diffuseColor.r, max( diffuseColor.g, diffuseColor.b ) ), c = g > 0. ? 1. - min( diffuseColor.r, min( diffuseColor.g, diffuseColor.b ) ) / g : 0., e = 1. - saturate( abs( dot( normal, normalize( vViewPosition ) ) ) );
    outgoingLight *= mix( 1., .95 + 1.7 * e * e * e, smoothstep( .5, .85, c ) ); }
  #include <opaque_fragment>`); });

function build(name, d, source) {
  if (name === 'RM_NightWindow') { const w = windowMaterial(); w.userData.def = d; w.userData.setQuality(state.quality); made.add(w); return w; }
  const glass = d.kind === 'glass', leaf = d.kind === 'leaf', glow = d.kind === 'glow', tree = source === 'tree', people = source === 'people';
  const m = new THREE.MeshStandardMaterial({ name, color: d.color ?? '#ffffff', roughness: d.roughness ?? .7, metalness: d.metalness ?? 0, vertexColors: !!d.vertexColors, side: d.doubleSide || leaf ? THREE.DoubleSide : THREE.FrontSide });
  if (d.emissive) { m.emissive.set(d.emissive); m.emissiveIntensity = d.emissiveIntensity ?? 1; } else if (glow) { m.emissive.set(d.color ?? '#ffffff'); m.emissiveIntensity = d.emissiveIntensity ?? 1; }
  if (name === 'RM_LampShade') { m.emissive = srgb(1, .80, .56); m.emissiveIntensity = 1.35; } else if (name === 'RM_FloorLampShade') { m.emissive = srgb(1, .74, .50); m.emissiveIntensity = .8; m.color.setRGB(.010, .012, .018); }   // the light stands right beside the shade: with its own colour the cloth would burn out
  if (d.alphaTest) m.alphaTest = d.alphaTest; else if (leaf) m.alphaTest = .5;
  if (glass) Object.assign(m, { transparent: true, opacity: d.opacity ?? .06, depthWrite: false, side: THREE.DoubleSide, forceSinglePass: true, blending: THREE.CustomBlending, blendSrc: THREE.OneFactor, blendDst: THREE.OneMinusSrcAlphaFactor, metalness: 0, roughness: Math.min(m.roughness, .12) });
  else if ((d.opacity ?? 1) < 1) { m.transparent = true; m.opacity = d.opacity; m.depthWrite = false; }
  m.dithering = !leaf; m.userData.def = d; m.userData.glow = m.emissiveIntensity;
  patchMaterial(m, { glass: glass && (d.rim ?? .5), tree, high: people, walls: WALLS.test(name), fill: !tree && !people && !glass });
  if (d.near) { m.userData.near = dress(m, d.near, QUALITY[state.quality].normals); if (d.near.kind === 'cloth') m.defines.XONA_WIDE = ''; }   // knots, stitches, grain: surfaces.js
  if (name === 'RM_FloorLampShade') lampCloth(m); else if (name === 'RM_Curtain') velvet(m);
  if (glass || (!leaf && (m.roughness <= .6 || m.metalness > .3))) { m.userData.mirror = true; m.envMapIntensity = /Tinsel|Foil/.test(name) ? 2.4 : glass || m.metalness > .3 || m.roughness < .25 ? 1.15 : .5; if (env) m.envMap = env; }
  return m;
}

const libraries = new Map();
/** The materials of a .json file (see DESIGN.md). get(name) always answers; applyTo(root) puts them on a loaded .glb by name. */
export function makeMaterials(url) {
  const id = full(url); if (libraries.has(id)) return libraries.get(id);
  const job = (async () => {
    const defs = await readJson(url, 6000), source = /materials\.(\w+)\.json/.exec(id)?.[1] ?? 'room', all = new Map(), wait = [];
    for (const [name, d] of Object.entries(defs)) {
      const m = build(name, d, source); all.set(name, m); if (m.isShaderMaterial) continue;
      if (d.map) wait.push(texture(d.map, true, d).then(t => { m.map = t; if (m.emissiveIntensity && d.kind === 'glow') m.emissiveMap = t; }).catch(e => console.warn('texture', d.map, e.message)));
      if (d.normalMap) wait.push(texture(d.normalMap, false, d).then(t => { m.userData.normal = t; m.normalScale.setScalar(d.normalScale ?? 1); if (QUALITY[state.quality].normals) m.normalMap = t; }).catch(e => console.warn('texture', d.normalMap, e.message)));
    }
    await Promise.all(wait);
    const get = name => { if (!all.has(name)) { console.warn('no material', name); all.set(name, build(name, { color: /^VC_/.test(name) ? '#ffffff' : '#b9a58c', vertexColors: /^VC_/.test(name) }, source)); } return all.get(name); };
    const plain = new Map();   // the same material for shapes without vertex colours (they would be black)
    const bare = m => { if (!plain.has(m)) { const b = build(m.name, { ...m.userData.def, vertexColors: false }, source); b.map = m.map; b.emissiveMap = m.emissiveMap; b.userData.normal = m.userData.normal; b.normalMap = m.normalMap; b.normalScale.copy(m.normalScale); plain.set(m, b); } return plain.get(m); };
    const lib = { get, names: () => [...all.keys()], applyTo(root) {
      root.traverse(o => {
        if (!o.isMesh) return; const old = o.material; if (made.has(old)) return;
        let m = get(old.name); if (m.vertexColors && !o.geometry.attributes.color) m = bare(m);
        const d = m.userData.def ?? {}, clear = d.kind === 'glass'; o.material = m;
        o.castShadow = d.castShadow ?? !(clear || WALLS.test(old.name) || m.isShaderMaterial || d.kind === 'glow'); o.receiveShadow = d.receiveShadow ?? !clear;
        if (clear) o.renderOrder = 10;
      });
      return root;
    } };
    return lib;
  })();
  libraries.set(id, job); return job;
}

// ---------------- One ray against everything that is seen ----------------

class Rays {
  /** Collects the triangles of a group and sorts them into a tree of boxes, in small slices (step) or at once when a ray is asked before that. */
  constructor(root) { this.root = root; this.done = false; this.job = null; this.time = 0; this.hits = Array.from({ length: 8 }, () => ({ point: new THREE.Vector3(), normal: new THREE.Vector3(), distance: 0 })); this.turn = 0; this.stack = new Int32Array(128); }
  step(ms = 3) { if (this.done) return true; const a = performance.now(); this.job ??= this.work(); let r; do r = this.job.next(); while (!r.done && performance.now() - a < ms); this.time += performance.now() - a; return this.done = !!r.done; }
  *work() {
    const list = []; this.root.updateMatrixWorld(true);
    this.root.traverse(o => { if (o.isMesh && !o.isSkinnedMesh && !o.userData.noRay && !['glass', 'leaf'].includes(o.material.userData?.def?.kind) && !o.material.transparent) list.push(o); });
    let nv = 0, nt = 0; for (const o of list) { const g = o.geometry, k = o.isInstancedMesh ? o.count : 1; nv += g.attributes.position.count * k; nt += (g.index ? g.index.count : g.attributes.position.count) / 3 * k; }
    const v = this.v = new Float32Array(nv * 3), f = this.f = new Uint32Array(nt * 3), m = new THREE.Matrix4(), im = new THREE.Matrix4(); let iv = 0, it = 0;
    for (const o of list) {
      const g = o.geometry, p = g.attributes.position, a = p.isInterleavedBufferAttribute ? p.data.array : p.array, w = p.isInterleavedBufferAttribute ? p.data.stride : p.itemSize, off = p.isInterleavedBufferAttribute ? p.offset : 0;
      const s = !p.normalized ? 1 : a instanceof Int16Array ? 1 / 32767 : a instanceof Int8Array ? 1 / 127 : 1 / 65535, idx = g.index?.array, count = idx ? idx.length : p.count;
      for (let k = 0; k < (o.isInstancedMesh ? o.count : 1); k++) {
        if (o.name === 'Star') m.makeTranslation(0, 153, 0); /* it turns to whoever looks from afar (tree.js): letters stick to it as it is for him who stands before it */ else m.copy(o.matrixWorld); if (o.isInstancedMesh) { o.getMatrixAt(k, im); m.multiply(im); }
        const e = m.elements, base = iv / 3;
        for (let i = 0, j = off; i < p.count; i++, j += w) { const x = a[j] * s, y = a[j + 1] * s, z = a[j + 2] * s; v[iv++] = e[0] * x + e[4] * y + e[8] * z + e[12]; v[iv++] = e[1] * x + e[5] * y + e[9] * z + e[13]; v[iv++] = e[2] * x + e[6] * y + e[10] * z + e[14]; }
        for (let i = 0; i < count; i++) f[it++] = base + (idx ? idx[i] : i);
        if ((k & 31) === 31) yield;
      }
      yield;
    }
    // Boxes: halved again and again along the longest side, where 12 trial cuts say it costs least.
    const n = nt, order = this.order = new Uint32Array(n), c = new Float32Array(n * 3), tb = new Float32Array(n * 6);
    for (let i = 0; i < n; i++) { order[i] = i; const p = f[i * 3] * 3, q = f[i * 3 + 1] * 3, r = f[i * 3 + 2] * 3; for (let k = 0; k < 3; k++) { const x = v[p + k], y = v[q + k], z = v[r + k], lo = Math.min(x, y, z), hi = Math.max(x, y, z); tb[i * 6 + k] = lo; tb[i * 6 + 3 + k] = hi; c[i * 3 + k] = (lo + hi) / 2; } if ((i & 32767) === 32767) yield; }
    const box = this.box = new Float32Array(Math.max(n, 1) * 12), node = this.node = new Int32Array(Math.max(n, 1) * 4); let used = 1, seen = 0; node[0] = 0; node[1] = n; const todo = [0];
    const B = 12, bc = new Int32Array(B), bb = new Float32Array(B * 6), area = (x0, y0, z0, x1, y1, z1) => { const x = x1 - x0, y = y1 - y0, z = z1 - z0; return x < 0 ? 0 : x * y + y * z + z * x; }, right = new Float32Array(B);
    while (todo.length) {
      const i = todo.pop(), from = node[i * 2], count = node[i * 2 + 1], o = i * 6; let x0 = Infinity, y0 = Infinity, z0 = Infinity, x1 = -Infinity, y1 = -Infinity, z1 = -Infinity, a0 = Infinity, a1 = -Infinity, b0 = Infinity, b1 = -Infinity, c0 = Infinity, c1 = -Infinity;
      for (let k = from; k < from + count; k++) { const t = order[k], u = t * 6, w = t * 3; if (tb[u] < x0) x0 = tb[u]; if (tb[u + 1] < y0) y0 = tb[u + 1]; if (tb[u + 2] < z0) z0 = tb[u + 2]; if (tb[u + 3] > x1) x1 = tb[u + 3]; if (tb[u + 4] > y1) y1 = tb[u + 4]; if (tb[u + 5] > z1) z1 = tb[u + 5];
        const p = c[w], q = c[w + 1], r = c[w + 2]; if (p < a0) a0 = p; if (p > a1) a1 = p; if (q < b0) b0 = q; if (q > b1) b1 = q; if (r < c0) c0 = r; if (r > c1) c1 = r; }
      box[o] = x0; box[o + 1] = y0; box[o + 2] = z0; box[o + 3] = x1; box[o + 4] = y1; box[o + 5] = z1; seen += count; if (seen > 20000) { seen = 0; yield; }
      const dx = a1 - a0, dy = b1 - b0, dz = c1 - c0, ax = dx > dy ? (dx > dz ? 0 : 2) : dy > dz ? 1 : 2, lo = [a0, b0, c0][ax], wide = [dx, dy, dz][ax]; if (count <= 4 || wide < 1e-5) { node[i * 2 + 1] = -count; continue; }
      bc.fill(0); for (let b = 0; b < B; b++) { bb[b * 6] = bb[b * 6 + 1] = bb[b * 6 + 2] = Infinity; bb[b * 6 + 3] = bb[b * 6 + 4] = bb[b * 6 + 5] = -Infinity; }
      const scale = B * .9999 / wide;
      for (let k = from; k < from + count; k++) { const t = order[k], b = (c[t * 3 + ax] - lo) * scale | 0, u = t * 6, w = b * 6; bc[b]++; for (let q = 0; q < 3; q++) { if (tb[u + q] < bb[w + q]) bb[w + q] = tb[u + q]; if (tb[u + 3 + q] > bb[w + 3 + q]) bb[w + 3 + q] = tb[u + 3 + q]; } }
      let l0 = Infinity, l1 = Infinity, l2 = Infinity, h0 = -Infinity, h1 = -Infinity, h2 = -Infinity, m2 = 0;
      for (let b = B - 1; b > 0; b--) { const w = b * 6; l0 = Math.min(l0, bb[w]); l1 = Math.min(l1, bb[w + 1]); l2 = Math.min(l2, bb[w + 2]); h0 = Math.max(h0, bb[w + 3]); h1 = Math.max(h1, bb[w + 4]); h2 = Math.max(h2, bb[w + 5]); m2 += bc[b]; right[b] = m2 ? area(l0, l1, l2, h0, h1, h2) * m2 : Infinity; }
      l0 = l1 = l2 = Infinity; h0 = h1 = h2 = -Infinity; m2 = 0; let bestCut = -1, bestCost = Infinity;
      for (let b = 0; b < B - 1; b++) { const w = b * 6; l0 = Math.min(l0, bb[w]); l1 = Math.min(l1, bb[w + 1]); l2 = Math.min(l2, bb[w + 2]); h0 = Math.max(h0, bb[w + 3]); h1 = Math.max(h1, bb[w + 4]); h2 = Math.max(h2, bb[w + 5]); m2 += bc[b]; if (!m2) continue; const cost = area(l0, l1, l2, h0, h1, h2) * m2 + right[b + 1]; if (cost < bestCost) { bestCost = cost; bestCut = b; } }
      if (bestCut < 0) { node[i * 2 + 1] = -count; continue; }
      let p = from, q = from + count - 1; while (p <= q) { const t = order[p]; if (((c[t * 3 + ax] - lo) * scale | 0) <= bestCut) p++; else { order[p] = order[q]; order[q--] = t; } }
      const left = used; used += 2; node[left * 2] = from; node[left * 2 + 1] = p - from; node[left * 2 + 2] = p; node[left * 2 + 3] = from + count - p; node[i * 2] = left; node[i * 2 + 1] = 0; todo.push(left, left + 1);
    }
    this.triangles = n; this.nodes = used;
  }
  cast(origin, dir, max = 1000) {
    if (!this.done) while (!this.step(1e9)); if (!this.triangles) return null;
    const len = Math.hypot(dir.x, dir.y, dir.z) || 1, dx = dir.x / len, dy = dir.y / len, dz = dir.z / len, ox = origin.x, oy = origin.y, oz = origin.z, ix = 1 / (dx || 1e-12), iy = 1 / (dy || 1e-12), iz = 1 / (dz || 1e-12);
    const { box, node, order, v, f, stack } = this; let best = max, hit = -1, sp = 0; stack[sp++] = 0;
    const enter = i => { const o = i * 6, a = (box[o] - ox) * ix, b = (box[o + 3] - ox) * ix, c = (box[o + 1] - oy) * iy, d = (box[o + 4] - oy) * iy, e = (box[o + 2] - oz) * iz, g = (box[o + 5] - oz) * iz;
      const t0 = Math.max(Math.min(a, b), Math.min(c, d), Math.min(e, g), 0), t1 = Math.min(Math.max(a, b), Math.max(c, d), Math.max(e, g)); return t1 >= t0 && t0 < best ? t0 : Infinity; };
    while (sp) {
      const i = stack[--sp]; if (enter(i) === Infinity) continue; const count = node[i * 2 + 1];
      if (count >= 0) { const l = node[i * 2], a = enter(l), b = enter(l + 1); if (a < b) { if (b < Infinity) stack[sp++] = l + 1; stack[sp++] = l; } else { if (a < Infinity) stack[sp++] = l; if (b < Infinity) stack[sp++] = l + 1; } continue; }
      for (let k = node[i * 2], end = k - count; k < end; k++) {
        const t = order[k] * 3, a = f[t] * 3, b = f[t + 1] * 3, c = f[t + 2] * 3, ax = v[a], ay = v[a + 1], az = v[a + 2], e1x = v[b] - ax, e1y = v[b + 1] - ay, e1z = v[b + 2] - az, e2x = v[c] - ax, e2y = v[c + 1] - ay, e2z = v[c + 2] - az;
        const px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x, det = e1x * px + e1y * py + e1z * pz; if (det > -1e-12 && det < 1e-12) continue;
        const inv = 1 / det, sx = ox - ax, sy = oy - ay, sz = oz - az, u = (sx * px + sy * py + sz * pz) * inv; if (u < -1e-6 || u > 1.000001) continue;
        const qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x, w = (dx * qx + dy * qy + dz * qz) * inv; if (w < -1e-6 || u + w > 1.000001) continue;
        const d = (e2x * qx + e2y * qy + e2z * qz) * inv; if (d > 1e-4 && d < best) { best = d; hit = t; }
      }
    }
    if (hit < 0) return null;
    const r = this.hits[this.turn = (this.turn + 1) & 7], a = f[hit] * 3, b = f[hit + 1] * 3, c = f[hit + 2] * 3, e1x = v[b] - v[a], e1y = v[b + 1] - v[a + 1], e1z = v[b + 2] - v[a + 2], e2x = v[c] - v[a], e2y = v[c + 1] - v[a + 1], e2z = v[c + 2] - v[a + 2];
    r.normal.set(e1y * e2z - e1z * e2y, e1z * e2x - e1x * e2z, e1x * e2y - e1y * e2x).normalize(); if (r.normal.x * dx + r.normal.y * dy + r.normal.z * dz > 0) r.normal.negate();
    r.point.set(ox + dx * best, oy + dy * best, oz + dz * best); r.distance = best; return r;
  }
}

// ---------------- The world ----------------

/** The tree without its own code: standing still, everything shown. Only when tree.js can't be used. */
async function plainTree() { const [g, m] = await Promise.all([loadGltf('data/tree.glb'), makeMaterials('data/materials.tree.json')]); m.applyTo(g.scene); return { group: g.scene }; }

/** See DESIGN.md. More than the contract: mood, garland, rays (for tests), onQuality (a function called when it steps down by itself). raycast's answers are reused after 8 more rays: copy what you keep. */
export async function createWorld(canvas, { quality = 'mid', onProgress, mood = 'evening' } = {}) {
  state.quality = LEVELS.includes(quality) ? quality : 'mid'; report = onProgress ?? null; best = 0; const clock = performance.now(), took = {};
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance', stencil: false });
  renderer.toneMapping = THREE.CustomToneMapping; renderer.setClearColor(srgb(.02, .017, .02), 1); renderer.info.autoReset = false;
  renderer.shadowMap.enabled = true; renderer.shadowMap.autoUpdate = false; renderer.shadowMap.type = QUALITY[state.quality].soft ? THREE.PCFSoftShadowMap : THREE.PCFShadowMap;
  const scene = new THREE.Scene(), root = new THREE.Group(), camera = new THREE.PerspectiveCamera(60, 1, .15, 700); scene.name = 'Scene'; root.name = 'World'; scene.add(root); camera.position.set(20, 3.5, 24); camera.lookAt(8, 6, -4);

  const failed = what => e => { console.warn(`world: ${what} is missing:`, e?.message ?? e); return null; };
  const [mats, room, colliders, places, tree, bulbs, gifts] = await Promise.all([
    makeMaterials('data/materials.json'), loadGltf('data/room.glb'), readJson('data/colliders.json', 60000), /* without these three there is no room: the page says so and offers to try again */ readJson('data/places.json', 1000).catch(failed('places.json')),
    import('./tree.js').then(m => m.createTree({ loadGltf, makeMaterials, quality: state.quality })).catch(e => { failed('tree.js')(e); return plainTree().catch(failed('tree.glb')); }), readJson('data/bulbs.json', 6000).catch(failed('bulbs.json')),
    import('./gifts.js').then(m => m.createGifts({ makeMaterials, patchMaterial, quality: state.quality })).catch(failed('gifts.js'))]);
  took.load = performance.now() - clock;
  if (room) { mats?.applyTo(room.scene); fringes(room.scene); fewer(room.scene, state.quality); root.add(room.scene); }
  if (tree?.group) root.add(tree.group);
  { const far = room?.scene.getObjectByName('Tinsel'); if (far?.isInstancedMesh) tree?.group?.userData.setTinsel?.(far); }   // strips of real foil where he stands on them
  if (gifts) { room?.scene.traverse(o => { if (o.isMesh && o.material.name === 'VC_Ribbon') gifts.oldBows(o, (colliders?.boxes ?? []).filter(b => b.tag === 'Gift')); }); root.add(gifts.group); colliders?.boxes.push(...gifts.boxes); }           // the heap of presents: what is drawn is also what he stands on

  // Lights. Only three real ones; the light on the walls, the window and the tree's own glow are worked out inside the materials.
  const hemi = new THREE.HemisphereLight(), key = new THREE.DirectionalLight(), lamp = new THREE.PointLight(linear(1, .356, .085), 0, 150, 2);
  key.position.set(52, 146, -60); key.target.position.set(0, 78, 0); lamp.position.set(38, 86, 152); lamp.name = 'FloorLamp'; scene.add(hemi, key, key.target, lamp);
  { // The shadow light sees exactly the room, so its map is used well.
    const dir = key.position.clone().sub(key.target.position).normalize(), side = new THREE.Vector3(0, 1, 0).cross(dir).normalize(), up = dir.clone().cross(side), lo = new THREE.Vector3(1e9, 1e9, 1e9), hi = new THREE.Vector3(-1e9, -1e9, -1e9);
    for (const x of [-96, 150]) for (const y of [0, 150]) for (const z of [-172, 172]) { const p = new THREE.Vector3(x, y, z), q = new THREE.Vector3(p.dot(side), p.dot(up), p.dot(dir)); lo.min(q); hi.max(q); }
    // The top corners on the lamp's side and the floor's far corners need no shadow: cut them off.
    const mid = lo.clone().add(hi).multiplyScalar(.5), s = key.shadow.camera, w = (hi.x - lo.x) / 2 * .93, h = (hi.y - lo.y) / 2 * .9; key.target.position.copy(side).multiplyScalar(mid.x).addScaledVector(up, mid.y).addScaledVector(dir, mid.z); key.position.copy(key.target.position).addScaledVector(dir, 300);
    s.left = -w; s.right = w; s.bottom = -h; s.top = h; s.near = 300 - (hi.z - mid.z) - 10; s.far = 300 + (mid.z - lo.z) + 10; s.updateProjectionMatrix();
  }
  key.castShadow = true; key.shadow.intensity = .92; key.shadow.bias = -.0006; key.shadow.normalBias = .12; key.shadow.mapSize.setScalar(QUALITY[state.quality].shadow);

  const list = bulbs ? readBulbs(bulbs) : [], shades = Array.from({ length: 5 }, (_, i) => { const a = (i * 72 + 14) * PI / 180; return { p: [52 + Math.sin(a) * 19, 139.6, -60 - Math.cos(a) * 19], r: 19, color: [1, .74, .45], level: 2, gain: .5 }; });
  const garland = createGarland(list.length ? list : standInBulbs(), [...shades, { p: [44, 87, 164], r: 40, color: [1, .66, .34], level: 2, gain: .42 }, { p: [0, 153, 0], r: 13, color: [1, .72, .25], level: 3, gain: 1 }], tree?.group?.userData.hang);
  scene.add(garland.group);
  const dust = createDust(); scene.add(dust.points);
  const edge = new THREE.Mesh(new THREE.BufferGeometry().setAttribute('position', new THREE.BufferAttribute(new Float32Array([-1, -1, 0, 3, -1, 0, -1, 3, 0]), 3)), new THREE.ShaderMaterial({ depthTest: false, depthWrite: false, transparent: true, blending: THREE.CustomBlending, blendSrc: THREE.ZeroFactor, blendDst: THREE.SrcColorFactor,
    vertexShader: 'varying vec2 vP; void main() { vP = position.xy * .405; gl_Position = vec4(position.xy, 0., 1.); }', fragmentShader: 'varying vec2 vP; void main() { float v = max(1. - dot(vP, vP), 0.); gl_FragColor = vec4(vec3(pow(v, 1.25)), 1.); }' }));
  edge.frustumCulled = false; edge.renderOrder = 1000; edge.name = 'Vignette'; edge.userData.noRay = true; scene.add(edge);   // darker toward the corners, as through a lens

  // Nothing in the room moves: no matrices to work out per frame. What is only drawn from near by gets its middle and its range.
  const near = [];
  root.updateMatrixWorld(true); room?.scene.traverse(o => { o.matrixAutoUpdate = false; o.matrixWorldAutoUpdate = false; });
  room?.scene.traverse(o => { if (o.userData.group !== 'near') return; const b = new THREE.Box3().setFromObject(o), s = b.getBoundingSphere(new THREE.Sphere()); near.push({ o, c: s.center, r: s.radius, range: o.userData.range ?? 60 }); });
  const pickNear = () => { for (const n of near) { const d = n.c.distanceTo(camera.position) - n.r; n.o.visible = d < n.range + (n.o.visible ? 3 : 0); } };

  // ---- Moods. Everything fades over about a second and a half; what glass mirrors is taken again when the light stands still.
  const now = {}, copy = (a, b) => { for (const k in b) if (b[k].isColor) (a[k] ??= new THREE.Color()).copy(b[k]); else a[k] = b[k]; }; copy(now, MOODS.evening);
  let moodName = MOODS[mood] ? mood : 'evening', fading = 0; copy(now, MOODS[moodName]); const shadeList = [];
  for (const m of made) if (/LampShade/.test(m.name)) shadeList.push(m);
  const world2view = (out, x, y, z) => out.value.set(x, y, z).applyMatrix4(camera.matrixWorldInverse), fillColor = new THREE.Color();
  function show() {
    hemi.color.copy(now.sky); hemi.groundColor.copy(now.ground); hemi.intensity = now.hemi; key.color.copy(now.keyColor); key.intensity = now.key; lamp.intensity = now.lamp;
    shared.uFill.value.copy(now.fillColor).multiplyScalar(now.fill); shared.uWin.value.setRGB(.672, .753, 1).multiplyScalar(now.window); shared.uHaze.value.copy(now.haze); renderer.toneMappingExposure = now.exposure;
    for (const m of shadeList) m.emissiveIntensity = m.userData.glow * (/Floor/.test(m.name) ? Math.max(now.shades, .12) : now.shades);
    garland.setMood({ garland: now.garland, lamps: now.lampGlow, star: now.star, gain: now.gain, plain: now.plain });
  }
  function setMood(name) { if (!MOODS[name] || name === moodName) return; moodName = name; fading = 1.6; world.mood = name; }

  // ---- What glass and metal mirror: the room itself, seen once from its middle (with simple materials, so nothing has to be prepared twice).
  const pmrem = new THREE.PMREMGenerator(renderer); let envTarget = null; const plainOf = new Map();
  function takeReflections() {
    const swapped = [], hidden = []; const t = performance.now();
    scene.traverse(o => {
      if (o.isPoints || o === edge || o.name === 'Glow' || o.name === 'Bulbs' || (o.isMesh && ['glass', 'leaf'].includes(o.material.userData?.def?.kind)) || o.isSkinnedMesh || o.geometry?.isInstancedBufferGeometry) { if (o.visible) { hidden.push(o); o.visible = false; } return; }
      if (!o.isMesh || !o.material.isMeshStandardMaterial) return; const m = o.material; swapped.push([o, m]);
      if (!plainOf.has(m)) plainOf.set(m, new THREE.MeshLambertMaterial({ color: m.color, map: m.map, vertexColors: m.vertexColors, alphaTest: m.alphaTest, side: m.side })); const p = plainOf.get(m); p.emissive.copy(m.emissive); p.emissiveIntensity = m.emissiveIntensity; o.material = p;
    });
    const h = hemi.intensity, shadow = renderer.shadowMap.enabled; hemi.intensity = h + now.fill / 26000; key.castShadow = false;
    const target = pmrem.fromScene(scene, 0, 6, 500, { size: 128, position: new THREE.Vector3(20, 78, 20) });
    hemi.intensity = h; key.castShadow = true; renderer.shadowMap.enabled = shadow; for (const [o, m] of swapped) o.material = m; for (const o of hidden) o.visible = true;
    env = target.texture; for (const m of made) if (m.userData.mirror) m.envMap = env; envTarget?.dispose(); envTarget = target; took.mirror = performance.now() - t;
  }

  // ---- Quality.
  const rays = new Rays(root); let width = 1, height = 1, dirty = true, lost = false, fps = 60, slow = { sum: 0, n: 0, last: 0, before: 0, back: false, locked: false }, calls = 0, triangles = 0;
  function setQuality(q, byItself = false) {
    if (!LEVELS.includes(q) || q === state.quality) return; const was = QUALITY[state.quality], is = QUALITY[q]; state.quality = world.quality = q;
    if (was.shadow !== is.shadow) { key.shadow.mapSize.setScalar(is.shadow); key.shadow.map?.dispose(); key.shadow.map = null; }
    renderer.shadowMap.type = is.soft ? THREE.PCFSoftShadowMap : THREE.PCFShadowMap; renderer.shadowMap.needsUpdate = true;
    for (const m of made) {
      if (m.userData.setQuality) { m.userData.setQuality(q); continue; } if (!m.userData.flags) continue;
      m.normalMap = is.normals ? m.userData.normal ?? null : null; if (is.cheap && !m.userData.flags.glass) m.defines.XONA_CHEAP = ''; else delete m.defines.XONA_CHEAP; m.userData.near?.(is.normals); m.needsUpdate = true;
      for (const t of [m.map, m.normalMap]) if (t && t.anisotropy !== is.aniso) { t.anisotropy = is.aniso; t.needsUpdate = true; }
    }
    edge.visible = is.vignette; dust.points.visible = is.dust; fewer(root, q); garland.setQuality(q); tree?.setQuality?.(q); gifts?.setQuality(q); dirty = true; if (!byItself) slow.locked = false; slow.sum = slow.n = 0; world.onQuality?.(q);
  }
  function resize() { if (screen.lie !== 'upright') dirty = true; } // while somebody writes on an upright phone the room is not seen
  function fit() { // only when something changed: never a layout read inside the frame loop
    dirty = false; width = canvas.clientWidth || screen.width; height = canvas.clientHeight || screen.height; renderer.setPixelRatio(Math.min(devicePixelRatio || 1, QUALITY[state.quality].ratio)); renderer.setSize(width, height, false);
    camera.aspect = width / height; camera.updateProjectionMatrix(); dust.resize(renderer.domElement.height * .9);
  }
  screen.onChange(resize); if (globalThis.ResizeObserver) new ResizeObserver(resize).observe(canvas);
  canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); lost = true; });
  canvas.addEventListener('webglcontextrestored', () => { lost = false; key.shadow.map = null; envTarget = null; renderer.shadowMap.needsUpdate = true; dirty = true; fading = .01; });

  function watchSpeed() { // steps down when frames take longer than 24 ms for 3 s; when that does not help (a phone that saves power shows 30 pictures whatever we do) it goes back up, once
    const t = performance.now(), d = t - slow.last; slow.last = t; if (d > 250 || d <= 0) return; fps += (1000 / d - fps) * .05; if (world.autoQuality === false || slow.locked) return;
    slow.sum += d; slow.n++; if (slow.sum < 3000) return; const mean = slow.sum / slow.n; slow.sum = slow.n = 0;
    if (slow.before && !slow.back && mean > slow.before * .9) { slow.back = slow.locked = true; setQuality(LEVELS[LEVELS.indexOf(state.quality) + 1], true); return; }
    slow.before = 0; if (mean > 24 && state.quality !== 'low') { slow.before = mean; setQuality(LEVELS[LEVELS.indexOf(state.quality) - 1], true); }
  }

  let age = 0, tick = 0; const told = tree?.group?.userData;                             // the needles and the long boughs follow the same two strings
  const plainRay = (o, d, max) => rays.cast(o, d, max), limbRay = tree?.group?.userData.hang?.cast ? (o, d, max) => tree.group.userData.hang.cast(plainRay, o, d, max) : plainRay;
  const world = {
    scene, camera, renderer, root, colliders: colliders ?? { boxes: [], capsules: [], spheres: [] }, places: places ?? [], bows: { boxes: gifts?.bows ?? [] }, quality: state.quality, mood: moodName, garland, rays, took, tree, onQuality: null, autoQuality: true,
    setQuality, resize, setMood, toys: null /* toys.js, given by app.js */, raycast: (o, d, max) => world.toys ? world.toys.cast(limbRay, o, d, max, plainRay) : limbRay(o, d, max), stats: () => ({ calls, triangles, fps: Math.round(fps) }),
    redrawShadow() { renderer.shadowMap.needsUpdate = true; },
    update(dt, t, focus) {
      if (fading > 0) { const to = MOODS[moodName], k = Math.min(1, dt * 2.6 / Math.max(fading, .2)); for (const n in to) if (to[n].isColor) now[n].lerp(to[n], k); else now[n] += (to[n] - now[n]) * k; fading -= dt; if (fading <= 0) { copy(now, to); show(); if (!lost) takeReflections(); } else show(); }
      camera.updateMatrixWorld(); garland.update(dt, t, focus, camera); updateSnow(t, now.dust); if (told) { told.setLit?.(garland.swing.a, garland.swing.b); told.setFocus?.(focus ?? null); told.starLevel = now.star; } if (focus) gifts?.meet(focus); tree?.update?.(dt, t, camera.position); if ((tick++ & 7) === 0) pickNear();
      const a = garland.average, s = shared.uTree.value; s.setRGB(1, .397, .095).lerp(fillColor.copy(a[0]).multiplyScalar(garland.swing.a).add(a[1]), .22).multiplyScalar(now.tree * (.5 + .25 * (garland.swing.a + garland.swing.b)));
      world2view(shared.uFillAt, 26, 84, -6); world2view(shared.uHighAt, 10, 172, 0); world2view(shared.uWinAt, 12, 84, -154); world2view(shared.uTreeA, 0, 18, 0); world2view(shared.uTreeB, 0, 142, 0);
      if ((age += dt) > 1.2 && !rays.done) rays.step(3);
    },
    render() { if (document.hidden || lost) return; if (dirty) fit(); renderer.info.reset(); renderer.render(scene, camera); calls = renderer.info.render.calls; triangles = renderer.info.render.triangles; watchSpeed(); },
  };

  // ---- The first picture is drawn behind the loading screen: shaders, textures and the shadow are ready when the game begins.
  show(); fit(); edge.visible = QUALITY[state.quality].vignette; dust.points.visible = QUALITY[state.quality].dust; onProgress?.(.94); await new Promise(r => setTimeout(r));
  world.update(0, 0, camera.position); takeReflections(); onProgress?.(.97); await new Promise(r => setTimeout(r));
  for (const n of near) n.o.visible = true; renderer.shadowMap.needsUpdate = true; const t = performance.now();
  try { await Promise.race([renderer.compileAsync(scene, camera), new Promise(r => setTimeout(r, 6000))]); } catch (e) { console.warn('world: compile', e.message); }
  renderer.info.reset(); renderer.render(scene, camera); took.first = performance.now() - t; pickNear(); took.all = performance.now() - clock; report = null; onProgress?.(1);
  return world;
}
