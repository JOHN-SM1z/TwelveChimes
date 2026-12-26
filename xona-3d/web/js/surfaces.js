// What things are made of, seen from his height: knots, stitches, threads, the grain of a board, paper, paint. He is 1.8 u tall and stands on them.
// Nothing is downloaded: small tiles are worked out once at the start (about 15 ms), and `near` in materials.json says which stuff a material is.
// The big pictures give the pattern: one pixel is one knot (yarn) or one stitch (cloth), drawn with an exact edge at every distance (an edge is always one pixel of the screen wide).
import * as THREE from 'three';

// ---------------- Tiles: r, g = slope, b = height round .5, a = soft clouds. All repeat without a seam, and from afar they fade to nothing by themselves (mipmaps). ----------------

const mod = (a, n) => (a % n + n) % n, clamp = (x, a = 0, b = 1) => x < a ? a : x > b ? b : x, soft = (a, b, x) => { x = clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); };
const hash = (x, y, s) => { let h = Math.imul(x, 374761393) + Math.imul(y, 668265263) + Math.imul(s, 1274126177) | 0; h = Math.imul(h ^ h >>> 13, 1274126177); return ((h ^ h >>> 16) & 0xffffff) / 16777215; };
function hills(u, v, px, py, s) { const x = u * px, y = v * py, i = Math.floor(x), j = Math.floor(y); let f = x - i, g = y - j; f *= f * (3 - 2 * f); g *= g * (3 - 2 * g); const i0 = mod(i, px), i1 = mod(i + 1, px), j0 = mod(j, py), j1 = mod(j + 1, py), a = hash(i0, j0, s), c = hash(i0, j1, s); return (a + (hash(i1, j0, s) - a) * f) * (1 - g) + (c + (hash(i1, j1, s) - c) * f) * g; }
const rough = (u, v, px, py, s, n = 3) => { let sum = 0, all = 0; for (let i = 0, w = 1; i < n; i++, w /= 2) { sum += w * hills(u, v, px << i, py << i, s + i * 17); all += w; } return sum / all; };
const dome = d => d < 1 ? Math.sqrt(1 - d) : 0;

const STUFF = {
  // 8 x 8 knots of a carpet, every second row half a knot aside: two short ends of wool each, leaning a little, with their fibres
  knots: [128, 128, 1.5, (u, v) => { const y = v * 8, r = Math.floor(y), x = u * 8 - (r & 1) / 2, c = mod(Math.floor(x), 8), fx = x - Math.floor(x) - .5, fy = y - r - .5, k = hash(c, r, 3), lean = (k - .5) * .22;
    const end = s => dome(((fx - s * .235 + lean * (fy + .2)) / .275) ** 2 + ((fy + .04 * s) / .52) ** 2); return Math.max(end(-1), end(1) * .94) * (.8 + .3 * hash(c, r, 5)) * (.8 + .34 * hills(u, v, 80, 20, 7)); }],
  // 8 x 8 stitches of a woven cover: the weft lies over two warps, then under
  rep: [128, 128, 1.1, (u, v) => { const y = v * 8, r = Math.floor(y), x = u * 8 - (r & 1) / 2, c = mod(Math.floor(x), 8), fx = x - Math.floor(x) - .5, fy = y - r - .5; return dome((fx / .56) ** 2 * .8 + (fy / .5) ** 2) * (.85 + .25 * hash(c, r, 5)) * (.86 + .24 * hills(u, v, 24, 72, 7)); }],
  // linen: 24 x 24 threads, over and under
  linen: [128, 128, .75, (u, v) => { const x = u * 24, y = v * 24, i = Math.floor(x), j = Math.floor(y), fx = x - i - .5, fy = y - j - .5, over = (i + j) & 1, a = dome((fx / .5) ** 2) * (over ? 1 - fy * fy * 1.2 : .55), b = dome((fy / .5) ** 2) * (over ? .55 : 1 - fx * fx * 1.2);
    return Math.max(a * (.8 + .4 * hash(i, 0, 11)), b * (.8 + .4 * hash(0, j, 12))); }],
  // wood along u: long fibres, and pores as short dark dashes
  grain: [256, 256, .9, (u, v) => { const wave = v + .012 * Math.sin(u * Math.PI * 2 + 1) + .02 * hills(u, v, 2, 3, 4); return .8 - .34 * rough(u, wave, 4, 44, 21) - .5 * soft(.6, .72, rough(u, wave, 14, 100, 33, 2)); }],
  // one step of the wallpaper: the flower with its wreath and stem. b = how far inside the line a point lies (.5 = its edge), so the print is sharp however near he stands
  paper: [192, 256, .8, (u, v) => { const x = u - .5, y = (v - .5) * 1.33, r = Math.hypot(x, y), a = Math.atan2(y, x), petals = .143 + .05 * Math.cos(a * 6), leaves = .33 + .05 * Math.cos(a * 14) + .05 * Math.abs(Math.cos(a * 2));
    const flower = Math.min(petals - r, r - .04), wreath = (.044 - Math.abs(r - leaves)) * .8, stem = r > .4 ? .018 - Math.abs(x - .06 * Math.sin(y * 9)) : -1; return clamp(.5 + Math.max(flower, wreath, stem) * 5); }, true],
  // thick old oil paint: the skin of an orange, and long soft strokes of the brush along u
  paint: [128, 128, .5, (u, v) => .4 * rough(u, v, 12, 12, 41, 2) + .4 * rough(u, v, 2, 22, 42, 2) + .2 * hills(u, v, 5, 60, 43)],
};
const tiles = new Map();
function tile(name) {
  if (tiles.has(name)) return tiles.get(name);
  const [w, h, deep, at, field] = STUFF[name], z = new Float32Array(w * h), out = new Uint8Array(w * h * 4); let mean = 0;
  for (let j = 0, i = 0; j < h; j++) for (let k = 0; k < w; k++) mean += z[i++] = at((k + .5) / w, (j + .5) / h); mean /= w * h;
  for (let j = 0, i = 0; j < h; j++) for (let k = 0; k < w; k++, i++) {
    const dx = (z[j * w + (k + 1) % w] - z[j * w + (k + w - 1) % w]) * deep * w / 128, dy = (z[(j + 1) % h * w + k] - z[(j + h - 1) % h * w + k]) * deep * h / 128, l = 1 / Math.hypot(dx, dy, 1);
    out[i * 4] = Math.round(127.5 - dx * l * 127); out[i * 4 + 1] = Math.round(127.5 - dy * l * 127); out[i * 4 + 2] = Math.round(255 * clamp(field ? z[i] : .5 + (z[i] - mean) * .8)); out[i * 4 + 3] = Math.round(255 * clamp(rough((k + .5) / w, (j + .5) / h, 4, 4, 91, 4) * 1.5 - .25));
  }
  const t = new THREE.DataTexture(out, w, h, THREE.RGBAFormat); t.name = name; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearMipmapLinearFilter; t.generateMipmaps = true; t.anisotropy = 4; t.needsUpdate = true; tiles.set(name, t); return t;
}

// ---------------- The shader ----------------

const PARS = `
  varying vec3 vRoom; uniform sampler2D uTile; uniform vec4 uGrid, uStuff;   // uStuff: slope, shade, change from knot to knot, clouds
  vec2 xBump = vec2( 0. ); vec3 xT = vec3( 0. ), xB = vec3( 0. ); float xRough = 0.;
  float xHash( vec2 p ) { vec3 q = fract( vec3( p.xyx ) * .1031 ); q += dot( q, q.yzx + 33.33 ); return fract( ( q.x + q.y ) * q.z ); }
  vec2 xSlope( vec4 t ) { return ( t.rg * 255. - 127.5 ) / 127.; }
  vec2 xSharp( vec2 q, vec2 w ) { vec2 c = q - .5; return floor( c ) + .5 + clamp( ( fract( c ) - .5 ) / w + .5, 0., 1. ); }   // the middle of the pixel, and one pixel of the screen from one to the next
  void xAxes( vec2 uv ) { vec3 q0 = dFdx( - vViewPosition ), q1 = dFdy( - vViewPosition ), n = normalize( cross( q0, q1 ) ); vec2 s0 = dFdx( uv ), s1 = dFdy( uv ); vec3 a = cross( q1, n ), b = cross( n, q0 );
    xT = a * s0.x + b * s1.x; xB = a * s0.y + b * s1.y; float d = max( dot( xT, xT ), dot( xB, xB ) ); d = d > 0. ? inversesqrt( d ) : 0.; xT *= d; xB *= d; }
  vec2 xFlat() { vec3 n = abs( cross( dFdx( vRoom ), dFdy( vRoom ) ) ); bool x = n.x > n.y && n.x > n.z, y = ! x && n.y > n.z; vec3 t = x ? vec3( 0., 0., 1. ) : vec3( 1., 0., 0. ), b = y ? vec3( 0., 0., 1. ) : vec3( 0., 1., 0. );
    xT = ( viewMatrix * vec4( t, 0. ) ).xyz; xB = ( viewMatrix * vec4( b, 0. ) ).xyz; return x ? vRoom.zy : y ? vRoom.xz : vRoom.xy; }   // things without a picture: laid on from the side they look to
`;
const MAP = `
  #if defined( XONA_YARN ) && defined( USE_MAP )
  { // a knotted carpet, a woven cover
    vec2 q = vMapUv * uGrid.xy, w = clamp( fwidth( q ), 1e-4, 1. ), k = q; float close = 1. - smoothstep( .3, .9, max( w.x, w.y ) ); k.x -= .5 * mod( floor( q.y ), 2. ) * step( w.y, .9 );
    vec4 c = textureGrad( map, xSharp( k, w ) / uGrid.xy, dFdx( vMapUv ), dFdy( vMapUv ) ); float each = 1. + uStuff.z * ( xHash( floor( k ) ) - .5 ) * close;
    #ifdef XONA_NEAR
      vec4 t = texture2D( uTile, q / 8. ); each *= ( 1. + uStuff.y * ( t.b - .5 ) ) * ( 1. + uStuff.w * ( texture2D( uTile, vMapUv * uGrid.zw ).a - .5 ) ); xBump = xSlope( t ) * uStuff.x; xAxes( vMapUv );
    #else
      vec2 f = fract( k ) - .5; each *= 1. - close * .45 * smoothstep( .12, .5, dot( f, f ) );
    #endif
    diffuseColor.rgb *= c.rgb * each;
  }
  #elif defined( XONA_CLOTH ) && defined( USE_MAP )
  { // the table cloth: cross-stitch on linen. The picture holds one flower of the hanging side (136 rows of stitches) and above it one step of the border that runs round the top, 14 to 42 stitches from the edge
    vec2 mid = vRoom.xz - vec2( -75., -120. ), from = vec2( 45.5, 27.5 ) - abs( mid ), many = vec2( 192., 136. ), tx = dFdx( mid ), ty = dFdy( mid ), dx = dFdx( vMapUv ) * many, dy = dFdy( vMapUv ) * many, q = vMapUv * many, size = vec2( 48., 192. );
    bool top = vRoom.y > 45.1, side = from.x < from.y; float rim = min( from.x, from.y ) * 8.;
    if ( top ) { q = vec2( ( side ? mid.y : mid.x ) * 8. + 24., clamp( rim, 10., 50. ) + 130. ); dx = ( side ? tx.yx : tx ) * 8.; dy = ( side ? ty.yx : ty ) * 8.; }
    vec2 w = clamp( abs( dx ) + abs( dy ), 1e-4, 1. ); float close = 1. - smoothstep( .3, .9, max( w.x, w.y ) );
    vec4 c = textureGrad( map, xSharp( q, w ) / size, dx / size, dy / size ); float sewn = smoothstep( .02, .05, max( c.r, max( c.g, c.b ) ) - min( c.r, min( c.g, c.b ) ) ) * close;
    vec2 f = fract( q ) - .5; float a = ( f.x + f.y ) / .46, b = ( f.x - f.y ) / .46, up = max( 1. - b * b, 0. ), low = max( 1. - a * a, 0. ) * .8; bool over = up > low;
    float each = mix( 1., ( .5 + .62 * sqrt( max( up, low ) ) ) * ( .9 + .2 * xHash( floor( q ) + ( over ? .5 : 0. ) ) ), sewn );
    #ifdef XONA_NEAR
      vec4 t = texture2D( uTile, ( top ? mid * 8. : q ) / 8. ); float plain = 1. - sewn, satin = 0.;
      if ( top ) { // damask: two bands and rows of flowers, white in white
        float s = w.y * .5 + .1; satin = smoothstep( 0., s, rim - 54. ) * smoothstep( 0., s, 62. - rim ) + smoothstep( 0., s, rim - 65. ) * smoothstep( 0., s, 67. - rim );
        if ( rim > 74. ) { vec2 r = mid / 11.; r.x += .5 * mod( floor( r.y ), 2. ); r = fract( r ) - .5; vec2 k = vec2( .66, .323 ); vec4 d = textureGrad( map, r * k + vec2( .5, .2135 ), tx / 11. * k, ty / 11. * k );
          satin = smoothstep( .03, .06, max( d.r, max( d.g, d.b ) ) - min( d.r, min( d.g, d.b ) ) ) * step( max( abs( r.x ), abs( r.y ) ), .43 ); } }
      vec2 n = up + low > 0. ? sewn * .75 * ( over ? vec2( b, - b ) : vec2( a ) ) * .7 : vec2( 0. );
      each *= ( 1. + uStuff.y * ( t.b - .5 ) * plain * ( 1. - .7 * satin ) ) * ( 1. - .07 * plain + .1 * satin * plain ); xRough = -.3 * satin * plain; xBump = xSlope( t ) * uStuff.x * plain * ( 1. - .75 * satin );
      if ( top ) { // and the folds in which it lay ironed in the cabinet
        vec3 g = vec3( mid.x, abs( mid.x ) - 22.75, mid.y ) / .5, h = g * exp( - g * g ); xBump += vec2( h.x - h.y * sign( mid.x ), h.z ) * .3 + ( side ? vec2( - sign( mid.x ) * n.y, n.x ) : vec2( n.x, - sign( mid.y ) * n.y ) );
        each *= 1. - .05 * dot( exp( - g * g * 5. ), vec3( 1. ) ); xT = ( viewMatrix * vec4( 1., 0., 0., 0. ) ).xyz; xB = ( viewMatrix * vec4( 0., 0., 1., 0. ) ).xyz;
      } else { xBump += n; xAxes( vMapUv ); }
    #endif
    diffuseColor.rgb *= c.rgb * each;
  }
  #elif defined( XONA_BOARDS ) && defined( USE_MAP )
  { // herringbone: 12 board widths (7 u) in one picture, each board 6 long (tools/room_tex.py has the same rule)
    vec2 p = vMapUv * 12., c = floor( p ), w2 = fwidth( p ); float w = max( w2.x, w2.y ), close = 1. - smoothstep( .012, .04, w ), k = mod( c.x - c.y, 12. ); bool lying = k < 6.;
    vec2 at = lying ? vec2( p.x - c.x + k, p.y - c.y ) : vec2( p.y - c.y + 11. - k, p.x - c.x ), who = lying ? vec2( c.x - k, c.y ) : vec2( c.y - 11. + k, c.x + 77. ), rim = min( at, vec2( 6., 1. ) - at );
    float e = min( rim.x, rim.y ), id = xHash( mod( who, 48. ) + 3. ); vec2 aside = clamp( at, vec2( .075 ), vec2( 5.925, .925 ) ) - at; if ( ! lying ) aside = aside.yx;
    vec3 s = textureGrad( map, vMapUv + aside * close / 12., dFdx( vMapUv ), dFdy( vMapUv ) ).rgb;   // the picture's own soft gap is left out near by, a sharp one takes its place
    float gap = smoothstep( .0055 - w * .7, .0055 + w * .7, e ) * ( .6 + .4 * smoothstep( .0, .022, e ) );
    #ifdef XONA_NEAR
      vec2 g = at * vec2( 7. / 7.3, 7. / 3.1 ) + vec2( id * 7.3, fract( id * 57. ) ); vec4 t = texture2D( uTile, g ); float cloud = texture2D( uTile, at * vec2( .11, .85 ) + id * 3.7 ).a - .5;
      s *= 1. + uStuff.y * ( t.b - .5 ) + uStuff.w * cloud; vec2 n = xSlope( t ) * uStuff.x + ( vec2( id, fract( id * 31. ) ) - .5 ) * vec2( .006, .022 );
      float bevel = ( 1. - smoothstep( .006, .022, e ) ) * close * .5; if ( rim.x < rim.y ) n.x += at.x < 3. ? - bevel : bevel; else n.y += at.y < .5 ? - bevel : bevel;
      xBump = lying ? n : n.yx; xRough = .16 * cloud - .2 * ( t.b - .5 ) + ( 1. - gap ) * .4 * close; xAxes( vMapUv );
    #endif
    diffuseColor.rgb *= s * mix( 1., gap, close );
  }
  #elif defined( XONA_PAPER ) && defined( USE_MAP )
  { // wallpaper: four stripes in one picture (60 u), on every second one the flower, three times one above the other
    vec3 s = texture2D( map, vMapUv ).rgb;
    #ifdef XONA_NEAR
      vec2 p = vMapUv * vec2( 4., 3. ), dx = dFdx( p ), dy = dFdy( p ); float w = max( length( dx ), length( dy ) ), stripe = floor( p.x ), x = p.x - stripe, broad = 1. - mod( stripe, 2. ), close = 1. - smoothstep( .008, .035, w ); p.y += mod( stripe, 4. ) < 2. ? .5 : 0.;
      vec4 t = textureGrad( uTile, p, dx, dy ), v = texture2D( uTile, vMapUv * vec2( 23., 14. ) ); float in1 = ( t.b - .5 ) / 5., soft1 = max( w * .7, .0022 ), print = smoothstep( - soft1, soft1, in1 ) * ( 1. - broad ), rim = 1. - smoothstep( .0, .009 + w, abs( in1 - .006 ) ), line = 1. - smoothstep( .022 - w, .022 + w, min( x, 1. - x ) );
      vec3 c = mix( broad > .5 ? vec3( .711, .674, .604 ) : vec3( .955, .911, .828 ), vec3( .62, .47, .245 ), max( print, line * .8 ) ); c *= 1. - .22 * rim * ( 1. - broad ); c *= .97 + uStuff.w * ( v.a - .5 );
      s = mix( s, c, close ); xBump = ( xSlope( t ) * ( 1. - broad ) * .5 + vec2( line * ( x < .5 ? 1. : -1. ) * .12, 0. ) ) * close + ( texture2D( uTile, vMapUv * vec2( 61., 45. ) ).a - .5 ) * vec2( uStuff.x ); xRough = - .2 * max( print, line ) * close; xAxes( vMapUv );
    #endif
    diffuseColor.rgb *= s;
  }
  #elif defined( XONA_WOOD ) && defined( USE_MAP )
  { vec3 s = texture2D( map, vMapUv ).rgb;
    #ifdef XONA_NEAR
      vec4 t = texture2D( uTile, vMapUv * uGrid.xy ); float cloud = texture2D( uTile, vMapUv * uGrid.zw ).a - .5; s *= 1. + uStuff.y * ( t.b - .5 ) + uStuff.w * cloud; xBump = xSlope( t ) * uStuff.x; xRough = .14 * cloud - .25 * ( t.b - .5 ); xAxes( vMapUv );
    #endif
    diffuseColor.rgb *= s;
  }
  #elif defined( XONA_PAINT ) && defined( XONA_NEAR )
  { vec2 p = xFlat(); vec4 t = texture2D( uTile, p * uGrid.xy ); float cloud = texture2D( uTile, p * uGrid.zw ).a - .5;
    xBump = xSlope( t ) * uStuff.x; diffuseColor.rgb *= 1. + uStuff.y * ( t.b - .5 ) + uStuff.w * cloud; xRough = .12 * cloud; }
  #elif defined( XONA_DRAPE ) && defined( XONA_NEAR )
  { // velvet: fine ribs across, the nap brushed this way and that (its bright edge: velvet() in world.js). The same material is the ceiling: whitewash
    vec2 p = xFlat(); bool up = vRoom.y > 160.; if ( ! up ) { p = vec2( ( vRoom.x + vRoom.z ) * .15, vRoom.y ); }
    vec4 t = texture2D( uTile, p * uGrid.xy ); float cloud = texture2D( uTile, p * ( up ? vec2( .05 ) : uGrid.zw ) ).a - .5; xBump = xSlope( t ) * uStuff.x; diffuseColor.rgb *= 1. + uStuff.y * ( t.b - .5 ) + ( up ? .1 : uStuff.w ) * cloud; }
  #elif defined( USE_MAP )
    diffuseColor *= texture2D( map, vMapUv );
  #endif
`;
const KINDS = { yarn: 'XONA_YARN', cloth: 'XONA_CLOTH', boards: 'XONA_BOARDS', paper: 'XONA_PAPER', wood: 'XONA_WOOD', paint: 'XONA_PAINT', drape: 'XONA_DRAPE' };

/** Makes a material (already patched by world.js) into the stuff `near` of materials.json names: { kind, tile, grid, stuff }. Answers a function that puts the near layer on or off (quality 'low' keeps only the sharp pattern). */
export function dress(m, near, on) {
  const own = { uTile: { value: null }, uGrid: { value: new THREE.Vector4(...(near.grid ?? [1, 1, 1, 1])) }, uStuff: { value: new THREE.Vector4(...(near.stuff ?? [1, 1, 0, 0])) } }, before = m.onBeforeCompile;
  const show = yes => { if (yes) { own.uTile.value = tile(near.tile); m.defines.XONA_NEAR = ''; } else delete m.defines.XONA_NEAR; }; m.defines[KINDS[near.kind]] = ''; show(on);
  m.onBeforeCompile = (s, r) => {
    before(s, r); Object.assign(s.uniforms, own);
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vRoom;').replace('#include <project_vertex>', '#include <project_vertex>\nvec4 room_ = vec4( transformed, 1. );\n#ifdef USE_INSTANCING\nroom_ = instanceMatrix * room_;\n#endif\nvRoom = ( modelMatrix * room_ ).xyz;');
    s.fragmentShader = s.fragmentShader.replace('#include <map_pars_fragment>', '#include <map_pars_fragment>' + PARS).replace('#include <map_fragment>', MAP)
      .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor = clamp( roughnessFactor + xRough, .05, 1. );').replace('#include <normal_fragment_maps>', '#include <normal_fragment_maps>\nnormal = normalize( normal + xT * xBump.x + xB * xBump.y );');
  };
  m.customProgramCacheKey = () => 'xona-stuff'; return show;
}

// ---------------- The rug's edge and both fringes. Grown here (4 ms) because 9000 points would be 100 KB of download. ----------------

/** Adds to the big rug a rolled, overcast rim (.17 high, half a unit wide) and, at the short ends, the warp threads tied in bundles, each with a knot and three loose ends; the carpet on the wall gets the same fringe.
 *  All of it lies along the cream line of the carpet's own picture: the same wool, the same draw call. The flat sheet ends .25 inside, under the rim (tools/room.py). */
/** quality 'low' draws a fringe with fewer loose ends */
export const fewer = (root, q) => root.traverse(o => { if (o.userData.plain) o.geometry.setDrawRange(0, q === 'low' ? o.userData.plain : Infinity); });
export function fringes(root) {
  const of = {}; root.updateWorldMatrix(true, true); root.traverse(o => { if (o.isMesh) of[o.material.name] ??= o; }); const v = new THREE.Vector3(), nm = new THREE.Matrix3();
  const grow = (mesh, add) => {
    if (!mesh) return; const g = mesh.geometry, a = g.attributes, pos = [], nrm = [], uv = [], col = [], idx = Array.from(g.index.array), more = []; nm.getNormalMatrix(mesh.matrixWorld);
    for (let i = 0; i < a.position.count; i++) { v.fromBufferAttribute(a.position, i).applyMatrix4(mesh.matrixWorld); pos.push(v.x, v.y, v.z); v.fromBufferAttribute(a.normal, i).applyMatrix3(nm).normalize(); nrm.push(v.x, v.y, v.z); uv.push(a.uv.getX(i), a.uv.getY(i)); col.push(a.color.getX(i), a.color.getY(i), a.color.getZ(i)); }
    const many = mesh.material.map?.repeat ?? { x: 1, y: 1 };   // the uv of the file are divided by a whole number (tools/room.py, wide)
    add({ point: (p, n, s, t, shade) => { pos.push(...p); nrm.push(...n); uv.push(s / many.x, t / many.y); col.push(shade ** .95, shade ** 1.05, shade ** 1.2); return pos.length / 3 - 1; },
      face: (i, j, k, up, fine) => { const to = fine ? more : idx; const e = (m, x) => pos[m * 3 + x] - pos[i * 3 + x], n = [e(j, 1) * e(k, 2) - e(j, 2) * e(k, 1), e(j, 2) * e(k, 0) - e(j, 0) * e(k, 2), e(j, 0) * e(k, 1) - e(j, 1) * e(k, 0)]; if (n[0] * up[0] + n[1] * up[1] + n[2] * up[2] < 0) to.push(i, k, j); else to.push(i, j, k); } });
    const out = new THREE.BufferGeometry(); out.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); out.setAttribute('normal', new THREE.Float32BufferAttribute(nrm, 3)); out.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); out.setAttribute('color', new THREE.Float32BufferAttribute(col, 3)); out.setIndex([...idx, ...more]); mesh.userData.plain = idx.length;   // quality 'low' draws only the plain part
    mesh.geometry = out; g.dispose(); mesh.applyMatrix4(mesh.matrixWorld.clone().invert()); mesh.updateMatrixWorld(true);
  };
  // from start along the edge; out: where the fringe hangs; up: toward who looks. wool(across, along) -> its place in the picture, along: 0..far
  const tassels = (to, start, along, out, up, length, pitch, reach, high, wool, far, seed) => {
    let turn = 0; const r = (a, b) => a + (b - a) * hash(turn++, seed, 77), n = Math.round(length / pitch), at = (s, d, h) => start.map((x, i) => x + along[i] * s + out[i] * d + up[i] * h * high);
    const strand = (line, wide, shade, fine) => { let run = r(0, far), last = [];
      line.forEach((p, i) => { const a = line[Math.max(i - 1, 0)], b = line[Math.min(i + 1, line.length - 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]), x = (b[1] - a[1]) / l, y = (a[0] - b[0]) / l; if (i) run += Math.hypot(p[0] - a[0], p[1] - a[1]); const c = at(...p);
        const now = [-1, 1].map(e => { const side = [0, 1, 2].map(k => (along[k] * x + out[k] * y) * e); return to.point(c.map((q, k) => q + side[k] * wide[i]), side.map((q, k) => up[k] * .62 + q * .78), ...wool(e, run + e * .13), shade[i]); });   // askew: the yarn is twisted
       
        if (i) { to.face(last[0], last[1], now[0], up, fine); to.face(last[1], now[1], now[0], up, fine); } last = now; }); };
    for (let i = 0; i < n; i++) {
      const c = (i + .5 + r(-.09, .09)) * length / n, half = length / n / 2, kd = r(.6, .78), ks = c + r(-.1, .1), lean = r(-.13, .13), l = reach * r(.86, 1.04) - kd, first = Math.floor(r(0, 3));
      for (const e of [-1, 1]) strand([[c + e * half * .62, -.04, .1], [ks + e * .06, kd, .12]], [.17, .12], [.62, .7]);
      for (let q = 0; q < 3; q++) { // the loose ends lie beside and over each other, each with its own slow bend
        const e = (q + first) % 3 - 1, a = lean + e * r(.02, .1), bow = r(-.12, .12), h = .05 + .03 * q, k = r(.85, 1), m = l * r(.9, 1.02);
        strand([[ks + e * .1, kd + .06, .1], [ks + e * .19 + a * m * .5 + bow, kd + m * .55, h + .03], [ks + e * .17 + a * m - bow, kd + m, h - .03]], [.11, .15, .07], [.6, k, .7 * k], q === 1); }
      const run = r(0, far), t0 = r(0, 1), top = to.point(at(ks, kd, .27), up, ...wool(0, run), 1), ring = [0, 1, 2, 3, 4, 5].map(j => { const b = t0 + j * Math.PI / 3, x = Math.cos(b), y = Math.sin(b); return to.point(at(ks + .2 * x, kd + .17 * y, .06), up.map((q, k) => q * .45 + (along[k] * x + out[k] * y) * .9), ...wool(x, run + .15 * y), .62); });
      ring.forEach((q, j) => to.face(top, q, ring[(j + 1) % 6], up));
    }
  };
  grow(of.RM_Rug, to => {
    const X0 = -55, X1 = 85, Z0 = -65, Z1 = 115, W = X1 - X0, H = Z1 - Z0, R = .5, path = [], full = [];
    for (const [cx, cz, from] of [[X1 - R, Z1 - R, 0], [X0 + R, Z1 - R, 1], [X0 + R, Z0 + R, 2], [X1 - R, Z0 + R, 3]]) for (let k = 0; k < 4; k++) { const a = (from + k / 3) * Math.PI / 2, x = Math.cos(a), z = Math.sin(a); path.push([cx + R * x, cz + R * z, x, z]); }
    path.forEach((p, i) => { const q = path[(i + 1) % path.length], n = Math.max(Math.floor(Math.hypot(q[0] - p[0], q[1] - p[1]) / 18), 1); for (let k = 0; k < n; k++) full.push(p.map((x, j) => x + (q[j] - x) * k / n)); });
    const shape = [[.56, .034, 0, 1, .56, .6], [.42, .115, -.6, .8, .43, .85], [.23, .17, 0, 1, .26, 1], [.06, .1, .8, .6, .1, .8], [0, -.01, 1, .1, 0, .45]], ring = full.map(([x, z, nx, nz]) => shape.map(([inset, y, o, u, t, k]) => to.point([x - nx * inset, y, z - nz * inset], [nx * o, u, nz * o], (x - nx * t - X0) / W, (Z1 - z + nz * t) / H, k)));
    ring.forEach((a, i) => { const b = ring[(i + 1) % ring.length], up = [full[i][2] * .5, 1, full[i][3] * .5]; for (let j = 0; j < 4; j++) { to.face(a[j], b[j], a[j + 1], up); to.face(a[j + 1], b[j], b[j + 1], up); } });
    const wool = (e, run) => [(1.82 + e * .125) / W, (6 + run) / H];   // the middle of the cream line, two knots wide
    tassels(to, [X0 + .2, 0, Z1], [1, 0, 0], [0, 0, 1], [0, 1, 0], W - .4, 1.3, 3.45, 1, wool, 160, 7); tassels(to, [X0 + .2, 0, Z0], [1, 0, 0], [0, 0, -1], [0, 1, 0], W - .4, 1.3, 3.45, 1, wool, 160, 8);
  });
  grow(of.RM_WallCarpet, to => tassels(to, [-86.72, 38.12, 57.5], [0, 0, 1], [0, -1, 0], [1, 0, 0], 48.4, 1.15, 2.75, .7, (e, run) => [(.91 + e * .11) / 48.6, (3 + run) / 58], 46, 9));
}
