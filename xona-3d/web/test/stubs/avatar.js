// Stand-in for avatar.js: the real list of choices, a pawn instead of a toy.
import * as THREE from 'three'; import * as real from '../../js/avatar.js';
export const { AVATAR_PARTS, defaultAvatar, randomAvatar, cleanAvatar } = real;
export function createAvatar(c) { const group = new THREE.Group(), m = new THREE.MeshStandardMaterial({ color: '#c21a22' }); const b = new THREE.Mesh(new THREE.CapsuleGeometry(.36, 1.08, 6, 16), m); b.position.y = .9; const n = new THREE.Mesh(new THREE.SphereGeometry(.12), new THREE.MeshStandardMaterial({ color: '#f7d3ba' })); n.position.set(0, 1.4, .34); group.add(b, n);
  const o = { group, height: 1.8, setConfig(c) { const x = AVATAR_PARTS[1].options.find(q => q.id === c.coat); if (x) m.color.set(x.color); }, setState() {}, emote() {}, update() {}, dispose() {} }; o.setConfig(c); return o; }
