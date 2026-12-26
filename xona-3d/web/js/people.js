// Mosh the cat, asleep on the arm of the chair. Shapes and pictures come from tools/people.py; the way he moves is the game's own
// (CatLook.Move), only what can never be seen to move is left out.
import * as THREE from 'three';

const clamp = (x, a, b) => x < a ? a : x > b ? b : x, smooth = t => (t = clamp(t, 0, 1), t * t * (3 - 2 * t)), toward = (a, b, d) => a < b ? Math.min(b, a + d) : Math.max(b, a - d);

export async function createPeople({ loadGltf, makeMaterials, seed = Math.random() }) {
  const [gltf, materials] = await Promise.all([loadGltf('data/people.glb'), makeMaterials('data/materials.people.json')]);
  const group = new THREE.Group(); group.name = 'People'; group.add(gltf.scene); materials.applyTo(gltf.scene); gltf.scene.updateMatrixWorld(true);
  const node = n => gltf.scene.getObjectByName(n), c = n => node('C_' + n);
  { // Sizes that never change: nothing has to be measured at runtime.
    const skin = node('MoshSkin'), r = 24, p = new THREE.Vector3(22, 46, 151).applyMatrix4(skin.matrixWorld.clone().invert());
    skin.traverse(o => { if (o.isSkinnedMesh) { o.boundingSphere = new THREE.Sphere(p.clone(), r); o.boundingBox = new THREE.Box3(p.clone().addScalar(-r), p.clone().addScalar(r)); } });
  }
  const cat = { middle: c('middle'), head: c('head'), ear: [c('earL'), c('earR')], tail: [c('tail0'), c('tail1'), c('tail2')], lid: [c('lidL'), c('lidR')], eye: [c('eyeL'), c('eyeR')] };
  const at = new THREE.Vector3(), E = new THREE.Euler();
  let s = seed * 97 % 1; const rnd = (a, b) => (s = (s * 16807.17 + 0.137) % 1, a + (b - a) * s);
  let earAt = 3, earT = 9, earSide = 0, flick = 6, flickT = 9, peek = 0, peekSide = 1, peekUntil = 0, peekNext = 0;

  /** He sleeps: breath, an ear, the tip of the tail. Whoever comes very near is looked at with one eye. him: where the player stands */
  function update(dt, t, him) {
    dt = Math.min(dt, 0.1); const br = 1 + 0.05 * Math.sin(t * 0.3 * Math.PI * 2) * 1.5; cat.middle.scale.set(br, br, 1);
    cat.head.position.y = 44.5 + 0.12 * Math.sin(t * 0.3 * Math.PI * 2 - 0.6);
    if (t > earAt) { earAt = t + rnd(3, 9); earT = 0; earSide = rnd(0, 1) < 0.5 ? 0 : 1; } if (earT < 0.7) earT += dt;
    for (let i = 0; i < 2; i++) { const w = i === earSide && earT < 0.7 ? Math.sin(earT / 0.7 * Math.PI * 3) * (1 - earT / 0.7) : 0; cat.ear[i].rotation.set(w * 0.16, w * 0.34, w * (i ? -0.2 : 0.2)); }
    if (t > flick) { flick = t + rnd(4, 10); flickT = 0; } if (flickT < 1.6) flickT += dt; const fl = flickT < 1.6 ? Math.sin(flickT / 1.6 * Math.PI) * Math.sin(flickT * 6) : 0;
    for (let i = 0; i < 3; i++) cat.tail[i].rotation.set(0, (fl * 0.13 + Math.sin(t * 0.9 - i * 0.8) * 0.025) * (i + 1), 0);
    const near = him ? Math.hypot(him.x - 22, him.y - 45, him.z - 143) : 1e9;
    if (near < 25 && t > peekNext) { if (!peekUntil) { peekUntil = t + rnd(2, 3.5); peekSide = him.x > 22 ? 0 : 1; } } if (peekUntil && t > peekUntil) { peekUntil = 0; peekNext = t + rnd(5, 11); }
    peek = toward(peek, peekUntil ? 1 : 0, dt * 3.2);
    for (let i = 0; i < 2; i++) {
      const open = i === peekSide ? smooth(peek) : 0, sc = 1 - 0.24 * open; cat.lid[i].rotation.x = open * 1.1; cat.lid[i].scale.set(sc, sc, sc); // up and into the head, behind the eyeball
      if (open > 0 && him) { at.set(him.x, him.y + 1, him.z); cat.eye[i].parent.worldToLocal(at).sub(cat.eye[i].position); cat.eye[i].quaternion.setFromEuler(E.set(clamp(Math.atan2(at.y, -at.z), -0.25, 0.2), clamp(-Math.atan2(at.x, -at.z), -0.3, 0.3), 0)); }
    }
  }
  update(0, 0, null);
  return { group, update, get peek() { return peek; } };
}
