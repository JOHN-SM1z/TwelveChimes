// Stand-in for world.js: the raw room without textures. Only for developing the flow.
import * as THREE from 'three'; import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
export const loadGltf = url => new GLTFLoader().loadAsync(url);
export async function makeMaterials() { const m = new THREE.MeshStandardMaterial({ color: '#998877' }); return { get: () => m, applyTo() {} }; }
export async function createWorld(canvas, { quality = 'mid', onProgress = () => {} }) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true }), scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(60, 1, .1, 900), root = new THREE.Group(), ray = new THREE.Raycaster(); renderer.toneMapping = THREE.ACESFilmicToneMapping;
  scene.add(new THREE.HemisphereLight('#ffe8cc', '#40302a', 1.4), root); const l = new THREE.PointLight('#ffd9a0', 30000, 0); l.position.set(10, 140, 0); scene.add(l); onProgress(.2);
  const cols = await (await fetch(new URL('../naive.json', import.meta.url))).json(), g = await loadGltf(new URL('../naive.glb', import.meta.url).href); onProgress(.8);
  g.scene.traverse(o => { if (o.isMesh) { const m = cols[o.material.name] || [.5, .4, .3]; o.material = new THREE.MeshStandardMaterial({ color: new THREE.Color().setRGB(m[0], m[1], m[2], 'srgb'), roughness: .7 }); } }); root.add(g.scene);
  const colliders = await (await fetch(new URL('../../data/colliders.json', import.meta.url))).json(); onProgress(1);
  const places = [{ id: 'archa', name: 'Archa tagi', pos: [6, .1, -16], yaw: 0 }, { id: 'sovga', name: 'Katta sovg‘a', pos: [13, 9, -8.5], yaw: 0 }];
  return { scene, camera, renderer, colliders, places, quality, root, setQuality(q) { this.quality = q; }, setMood() {}, update() {}, render() { renderer.render(scene, camera); }, resize() { renderer.setSize(innerWidth, innerHeight, false); camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix(); },
    stats: () => ({ calls: renderer.info.render.calls, triangles: renderer.info.render.triangles, fps: 0 }),
    raycast(o, d, max) { ray.set(o, d); ray.far = max; const h = ray.intersectObject(root, true)[0]; return h ? { point: h.point, normal: h.face.normal.clone().transformDirection(h.object.matrixWorld), distance: h.distance } : null; } };
}
