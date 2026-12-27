// Thumbs, mouse, keys and gamepad -> one simple input, read once per picture.
//   lower left corner: a joystick that never leaves its place, only its knob moves   everywhere else: drag = look around, two fingers = zoom   big button: jump
//   eye button (V, Alt, right stick of a gamepad): free look. Hold and drag = as long as it is held; a short tap = it stays on (lit) until the next tap, a new push of the stick or a jump.
//   W A S D walk, the arrow keys turn the camera. `free.on` says whether camera.free() is wanted; during it `look` comes faster, and a thumb at the edge of the picture goes on turning.
// look.x > 0 = turn right, look.y > 0 = look up (radians since the last read). zoom > 0 = come closer (camera distance *= exp(-zoom)).
// Everything here is in game pixels (screen.js): when the picture lies turned on the phone, the thumbs are turned with it.
import { screen } from './screen.js';
import { T } from './texts.js';
const RADIUS = 52, REACH = 118, DEAD = .14, TAP_TIME = 260, TAP_WAY = 11;
const UPDOWN = .75, FREE = { half: Math.PI, updown: .6, start: 7, tap: 400, zone: 30, ramp: 22, x: 3.4, y: 1.6 }; // up / down is a little slower than sideways; free look: half of the picture's short side = half a turn, px before it follows, a tap at most (ms), the edge (px) and how fast it turns there (rad/s)
const ARROW = { x: 120 * Math.PI / 180, y: 75 * Math.PI / 180, soft: .12 };   // rad/s, seconds to start and to stop
const KEYS = { KeyW: 'up', ArrowUp: 'lookUp', KeyS: 'down', ArrowDown: 'lookDown', KeyA: 'left', ArrowLeft: 'lookLeft', KeyD: 'right', ArrowRight: 'lookRight', KeyV: 'eye', AltLeft: 'eye', AltRight: 'eye', ShiftLeft: 'slow', ShiftRight: 'slow', Space: 'jump' };
const at = { x: 0, y: 0 };
const to = (v, goal, most) => v < goal ? Math.min(goal, v + most) : Math.max(goal, v - most), part = v => v < 0 ? 0 : v > 1 ? 1 : v;
const beyond = (p, size, way) => way > 0 ? part((p - size + FREE.zone) / FREE.ramp) : way < 0 ? -part((FREE.zone - p) / FREE.ramp) : 0; // how far a thumb that goes that way is in the edge
const typing = e => { const t = e.target; return !!t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName || '')); };
const el = (name, parent, tag = 'div') => { const e = document.createElement(tag); e.className = name; parent.appendChild(e); return e; };

export class Controls {
  constructor(root) {
    this.root = root; this.input = { x: 0, y: 0, jump: false, jumpHeld: false }; this.look = { x: 0, y: 0 }; this.zoom = 0; this.onTap = null;
    this.enabled = true; this.visible = true; this.dragging = false; this.lefty = false;
    this.fingers = new Map(); this.keys = new Set(); this.stick = null; this.sx = this.sy = 0; this.jumped = false; this.jumpFinger = null; this.keyJump = false;
    this.lx = this.ly = this.lz = 0; this.px = this.py = 0; this.pinch = 0; this.then = 0; this.pad = false; this.padJump = false;
    this.free = { on: false }; this.lit = false; this.eyeFinger = null; this.eyeShown = true; this.eyeKeys = 0; this.keyAt = this.keyWay = 0; this.pushed = false; this.ax = this.ay = 0; this.padEye = false;

    const layer = this.layer = el('ctl', root); layer.setAttribute('aria-hidden', 'false');
    this.ring = el('ctl-stick', layer); this.knob = el('ctl-knob', this.ring); el('ctl-ticks', this.ring);
    this.button = el('ctl-jump', layer, 'button'); this.button.type = 'button'; this.button.tabIndex = -1; 
    this.button.innerHTML = '<svg viewBox="0 0 48 48" aria-hidden="true"><path d="M24 7.5c4.6 5.2 9 9.3 13.6 12.7-3.4.8-5.7.9-8.6.5.2 5 .9 9.3 2.3 13.3-4.7-1.7-9.9-1.7-14.6 0 1.4-4 2.1-8.3 2.3-13.3-2.9.4-5.2.3-8.6-.5C15 16.8 19.4 12.7 24 7.5z"/><path d="M13.5 40c6.8-2.5 14.2-2.5 21 0" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round"/></svg><span></span>';
    this.eye = el('ctl-eye', layer, 'button'); this.eye.type = 'button'; this.eye.tabIndex = -1; this.eye.setAttribute('aria-pressed', 'false');
    this.eye.innerHTML = '<svg viewBox="0 0 48 48" aria-hidden="true"><path fill-rule="evenodd" d="M24 14.6c7 0 12.4 3.6 16 9.4-3.6 5.8-9 9.4-16 9.4S11.6 29.8 8 24c3.6-5.8 9-9.4 16-9.4zm0 3.3a6.1 6.1 0 1 0 0 12.2 6.1 6.1 0 0 0 0-12.2zm0 3a3.1 3.1 0 1 1 0 6.2 3.1 3.1 0 0 1 0-6.2z"/><path d="M8.5 14.5C16 5.5 30.5 4.8 38.5 12M39.5 33.5C32 42.5 17.5 43.2 9.5 36" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round"/><path d="M42.3 5.8l-.9 9.7-8.8-4.1zM5.7 42.2l.9-9.7 8.8 4.1z"/></svg><span></span>';
    this.how = el('ctl-how', layer); this.how.setAttribute('role', 'status'); this.how.hidden = true;

    this.words();
    const quiet = { passive: false }, stop = e => { if (e.cancelable) e.preventDefault(); };
    layer.addEventListener('pointerdown', e => this.down(e)); layer.addEventListener('pointermove', e => this.move(e));
    for (const k of ['pointerup', 'pointercancel', 'lostpointercapture']) layer.addEventListener(k, e => this.up(e, k));
    for (const k of ['touchstart', 'touchmove', 'touchend', 'contextmenu', 'selectstart', 'dragstart', 'gesturestart', 'gesturechange', 'dblclick']) layer.addEventListener(k, stop, quiet); // no scroll, zoom, menu, magnifier, swipe-to-close
    layer.addEventListener('wheel', e => { stop(e); if (this.enabled) this.lz -= Math.max(-60, Math.min(60, e.deltaY * (e.deltaMode ? 16 : 1))) * (e.ctrlKey ? .012 : .0022); }, quiet);
    this.eye.addEventListener('mousedown', stop); // the keys stay with the page
    this.onKey = e => {
      const k = KEYS[e.code]; if (!k) return; const on = e.type === 'keydown';
      if (on && (!this.enabled || typing(e) || e.ctrlKey || e.metaKey || e.altKey && k !== 'eye' && !this.eyeKeys)) return; // with Alt held for the free look the other keys go on
      if (k === 'eye') return this.eyeKey(e, on, stop);
      if (on && k === 'jump' && e.target && e.target.tagName === 'BUTTON' && !layer.contains(e.target)) return; // Space presses the focused menu button
      if (on) { stop(e); if (k === 'jump' && !e.repeat) this.jumped = true; this.keys.add(e.code); } else this.keys.delete(e.code);
    };
    addEventListener('keydown', this.onKey); addEventListener('keyup', this.onKey);
    this.onAway = () => this.reset(); addEventListener('blur', this.onAway); addEventListener('pagehide', this.onAway);
    this.onHide = () => { if (document.hidden) this.reset(); }; document.addEventListener('visibilitychange', this.onHide);
    this.onFocus = e => { if (typing(e)) this.reset(); }; document.addEventListener('focusin', this.onFocus); // a letter is being written
    this.onPad = () => { this.pad = true; }; addEventListener('gamepadconnected', this.onPad);
    this.stopSize = screen.onChange(() => { this.reset(); this.measure(); }); this.measure(); // fingers of the old picture count no more
    if (matchMedia('(hover: hover) and (pointer: fine)').matches && !navigator.maxTouchPoints) layer.classList.add('mouse'); // a computer: keys instead of thumbs
  }
  /** The ball goes up and down by itself, together with the hand that shows it. -> where it stands; null on a computer, where there is none */
  show(on) { this.ring.classList.toggle('show', !!on); if (this.layer.classList.contains('mouse')) return null; const m = new DOMMatrixReadOnly(getComputedStyle(this.ring).transform); return { x: m.m41, y: m.m42 }; }
  measure() { this.width = screen.width; this.height = screen.height; const short = Math.min(this.width, this.height); this.sense = 3 / Math.max(340, Math.min(short, 620)); this.freeSense = FREE.half * 2 / Math.max(320, Math.min(short, 700)); } // a thumb's way across half a phone = about 85 degrees

  // ---------------- fingers

  down(e) {
    if (!this.enabled || e.button > 0 && e.pointerType === 'mouse' && e.button !== 2) return;
    if (e.pointerType === 'touch') this.layer.classList.remove('mouse');
    if (document.activeElement && document.activeElement !== document.body && !this.layer.contains(document.activeElement)) document.activeElement.blur();
    const { x, y } = screen.toGame(e.clientX, e.clientY, at), f = { id: e.pointerId, role: 'look', x, y, x0: x, y0: y, at: performance.now(), way: 0, type: e.pointerType, tx: x, ty: y, wx: 0, wy: 0 }; // tx, ty, wx, wy: which way it goes, see trail()
    if (e.isPrimary) for (const old of [...this.fingers.values()]) if (old.type === f.type && old.id !== f.id) this.up({ pointerId: old.id }, 'pointercancel'); // the first finger on the glass: whatever is still remembered was lost
    if (this.button.contains(e.target)) { f.role = 'jump'; this.jumpFinger = f.id; this.jumped = true; this.button.classList.add('on'); }
    else if (this.eye.contains(e.target)) { f.role = 'eye'; this.eyeFinger = f.id; this.showEye(); }
    else if (e.pointerType !== 'mouse' && !this.stick && this.onStick(x, y)) { f.role = 'stick'; this.stick = f; this.ring.classList.add('on'); this.nudge(x, y); }
    try { this.layer.setPointerCapture(e.pointerId); } catch { /* made by a test */ }
    this.fingers.set(f.id, f); this.pinch = this.spread(); this.dragging = this.count('look') > 0;
  }

  /** What the buttons are called, in the present language. */
  words() { this.button.setAttribute('aria-label', T.jump); this.button.lastChild.textContent = T.jump; this.eye.lastChild.textContent = this.lit ? T.eyeBack : T.eye; this.eye.setAttribute('aria-label', T.eyeLabel); this.how.textContent = T.eyeHow; }
  /** Is this thumb meant for the joystick? On it, a little beside it, or anywhere between it and the corner. Its place is the one in controls.css. */
  onStick(x, y) {
    const m = new DOMMatrixReadOnly(getComputedStyle(this.ring).transform); this.baseX = m.m41; this.baseY = m.m42;
    return Math.hypot(Math.max(0, x - this.baseX), Math.min(0, y - this.baseY)) < REACH;
  }

  move(e) {
    const f = this.fingers.get(e.pointerId); if (!f) return;
    if (e.pointerType === 'mouse' && !e.buttons) { this.up(e, 'pointerup'); return; } // the button was let go outside the window
    const { x, y } = screen.toGame(e.clientX, e.clientY, at), dx = x - f.x, dy = y - f.y; f.x = x; f.y = y; f.way = Math.max(f.way, Math.hypot(f.x - f.x0, f.y - f.y0));
    if (f.role === 'stick') return this.nudge(f.x, f.y);
    if (f.role === 'jump') { if (f.way > 18) { this.lx += dx * this.sense; this.ly -= dy * this.sense * UPDOWN; } return; } // the jumping thumb can look around too
    if (f.role === 'eye') { if (f.way > FREE.start) this.around(f, dx, dy); return; }
    if (this.count('look') > 1) { const s = this.spread(); if (s > 20 && this.pinch > 20) this.lz += Math.log(s / this.pinch) * 1.15; this.pinch = s; return; }
    if (this.free.on) return this.around(f, dx, dy);
    this.lx += dx * this.sense; this.ly -= dy * this.sense * UPDOWN;
  }
  /** Free look: quicker; and which way the thumb goes (it turned back when it came back 10 px). */
  around(f, dx, dy) {
    this.lx += dx * this.freeSense; this.ly -= dy * this.freeSense * FREE.updown;
    if (f.x > f.tx + 5) { f.tx = f.x - 5; f.wx = 1; } else if (f.x < f.tx - 5) { f.tx = f.x + 5; f.wx = -1; }
    if (f.y > f.ty + 5) { f.ty = f.y - 5; f.wy = 1; } else if (f.y < f.ty - 5) { f.ty = f.y + 5; f.wy = -1; }
  }

  up(e, kind) {
    const f = this.fingers.get(e.pointerId); if (!f) return; this.fingers.delete(f.id);
    if (f.role === 'stick') { this.stick = null; this.sx = this.sy = 0; this.ring.classList.remove('on', 'full'); this.knob.style.transform = ''; }
    if (f.role === 'jump') { this.jumpFinger = null; this.button.classList.remove('on'); }
    if (f.role === 'eye') { this.eyeFinger = null; if (kind === 'pointerup' && this.enabled && f.way < TAP_WAY && performance.now() - f.at < FREE.tap) this.lit = !this.lit; this.showEye(); }
    this.pinch = this.spread(); this.dragging = this.count('look') > 0;
    if (kind === 'pointerup' && this.enabled && (f.role === 'look' || f.role === 'stick') && f.way < TAP_WAY && performance.now() - f.at < TAP_TIME && this.onTap) { const { x, y } = screen.toGame(e.clientX, e.clientY, at); this.onTap(x, y, f.role === 'stick' && Math.hypot(f.x0 - this.baseX, f.y0 - this.baseY) > RADIUS + 10 ? 'beside' : f.role); /* beside the ring that is drawn it is a tap on the room */ }
  }
  count(role) { let n = 0; for (const f of this.fingers.values()) if (f.role === role) n++; return n; }
  spread() { let a = null; for (const f of this.fingers.values()) if (f.role === 'look') { if (a) return Math.hypot(f.x - a.x, f.y - a.y); a = f; } return 0; }

  // The knob follows the thumb as far as the ring; the ring itself stays where it is, however far the thumb goes.
  nudge(x, y) {
    const dx = x - this.baseX, dy = y - this.baseY, d = Math.hypot(dx, dy);
    const m = Math.min(1, d / RADIUS), k = d ? (m < DEAD ? 0 : (m - DEAD) / (1 - DEAD)) / d : 0; this.sx = dx * k; this.sy = -dy * k;
    const show = d > RADIUS ? RADIUS / d : 1; this.knob.style.transform = `translate(${dx * show}px,${dy * show}px)`; this.ring.classList.toggle('full', m >= .98);
  }

  // ---------------- the eye: free look

  eyeKey(e, on, stop) { // V is the eye button (tap or hold), Alt only holds
    if (!on) { if (!this.keys.delete(e.code)) return; stop(e); this.eyeKeys--; if (e.code === 'KeyV' && performance.now() - this.keyAt < FREE.tap && this.keyWay < .05) this.lit = !this.lit; return this.showEye(); }
    if (!this.eyeShown) return; stop(e); if (e.repeat || this.keys.has(e.code)) return; this.keys.add(e.code); this.eyeKeys++; this.keyAt = performance.now(); this.keyWay = 0; this.showEye();
  }
  showEye() {
    const lit = this.lit, was = this.free.on; this.free.on = this.enabled && this.eyeShown && (lit || this.eyeFinger !== null || this.eyeKeys > 0);
    if (was && !this.free.on) this.lx = this.ly = this.px = this.py = 0; // the rest of that turn is not for the way back
    this.eye.classList.toggle('on', this.free.on); this.eye.classList.toggle('lit', lit); this.how.hidden = !lit; if (this.wasLit === lit) return; this.wasLit = lit; this.eye.setAttribute('aria-pressed', String(lit)); this.eye.lastChild.textContent = lit ? T.eyeBack : T.eye;
  }
  /** Is there an eye button here? While a place for a letter is chosen there is none. */
  setEye(on) { on = !!on; if (on === this.eyeShown) return; this.eyeShown = on; this.layer.classList.toggle('noeye', !on); if (!on) this.shut(); }
  /** Free look ends at once. */
  shut() { this.lit = false; this.eyeFinger = null; this.eyeKeys = 0; for (const c of ['KeyV', 'AltLeft', 'AltRight']) this.keys.delete(c); for (const f of this.fingers.values()) if (f.role === 'eye') f.role = 'none'; this.showEye(); }

  // ---------------- once per picture

  read() {
    const now = performance.now(), dt = Math.min(.1, (now - this.then) / 1000 || .016), i = this.input; this.then = now;
    let x = this.sx, y = this.sy, held = this.jumpFinger !== null, tx = 0, ty = 0;
    if (this.keys.size) {
      let kx = 0, ky = 0, slow = false; for (const c of this.keys) { const k = KEYS[c]; if (k === 'up') ky++; else if (k === 'down') ky--; else if (k === 'left') kx--; else if (k === 'right') kx++; else if (k === 'slow') slow = true; else if (k === 'jump') held = true; else if (k === 'lookRight') tx++; else if (k === 'lookLeft') tx--; else if (k === 'lookUp') ty++; else if (k === 'lookDown') ty--; }
      const d = Math.hypot(kx, ky); if (d) { const m = slow ? .5 : 1; x = kx / d * m; y = ky / d * m; }
    }
    if (this.pad && this.enabled) held = this.readPad(dt, held, i) || held;
    if (this.pad && (this.gx || this.gy)) { x = this.gx; y = this.gy; }
    this.ax = to(this.ax, tx * ARROW.x, ARROW.x / ARROW.soft * dt); this.ay = to(this.ay, ty * ARROW.y, ARROW.y / ARROW.soft * dt); this.lx += this.ax * dt; this.ly += this.ay * dt;
    if (this.free.on) this.freeLook(dt, x !== 0 || y !== 0); else this.pushed = x !== 0 || y !== 0;
    i.x = x; i.y = y; i.jump = this.jumped; i.jumpHeld = held; this.jumped = false;
    // light smoothing: a jerky touch screen gives a steady turn, 50 ms later everything has arrived
    const k = 1 - Math.exp(-dt * 45); this.px += this.lx; this.py += this.ly; this.lx = this.ly = 0;
    this.look.x = this.px * k; this.look.y = this.py * k; this.px -= this.look.x; this.py -= this.look.y; if (Math.abs(this.px) + Math.abs(this.py) < 1e-5) this.px = this.py = 0;
    this.zoom = this.lz * k; this.lz -= this.zoom; if (Math.abs(this.lz) < 1e-5) this.lz = 0;
    if (!this.enabled) { i.x = i.y = 0; i.jump = i.jumpHeld = false; this.look.x = this.look.y = this.zoom = 0; }
    return i;
  }
  freeLook(dt, push) {
    if (this.lit && (push && !this.pushed || this.jumped)) { this.lit = false; this.showEye(); } this.pushed = push; // a push that was there before the tap goes on: he walks straight ahead while the player looks around
    if (this.fingers.size) for (const f of this.fingers.values()) if ((f.role === 'eye' || f.role === 'look') && f.way > TAP_WAY) { this.lx += beyond(f.x, this.width, f.wx) * FREE.x * dt; this.ly -= beyond(f.y, this.height, f.wy) * FREE.y * dt; }
    this.keyWay += Math.abs(this.lx) + Math.abs(this.ly);
  }
  readPad(dt, held) {
    this.gx = this.gy = 0; const pads = navigator.getGamepads ? navigator.getGamepads() : []; let p = null; for (const g of pads) if (g && g.connected) { p = g; break; } if (!p) return false;
    const a = p.axes, m = Math.hypot(a[0], a[1]); if (m > .2) { const k = Math.min(1, (m - .2) / .75) / m; this.gx = a[0] * k; this.gy = -a[1] * k; }
    const lx = a[2] || 0, ly = a[3] || 0; if (Math.hypot(lx, ly) > .18) { this.lx += lx * Math.abs(lx) * 3 * dt; this.ly -= ly * Math.abs(ly) * 2 * dt; }
    const b = p.buttons, jump = !!(b[0] && b[0].pressed); if (jump && !this.padJump) this.jumped = true; this.padJump = jump;
    const eye = !!(b[11] && b[11].pressed); if (eye && !this.padEye && this.eyeShown) { this.lit = !this.lit; this.showEye(); } this.padEye = eye;
    if (b[6] && b[6].value > .1) this.lz -= b[6].value * dt; if (b[7] && b[7].value > .1) this.lz += b[7].value * dt;
    return jump;
  }

  // ---------------- on, off, everything let go

  reset() {
    for (const f of this.fingers.values()) { try { this.layer.releasePointerCapture(f.id); } catch { /* already gone */ } }
    this.fingers.clear(); this.keys.clear(); this.stick = null; this.sx = this.sy = this.lx = this.ly = this.lz = this.px = this.py = 0; this.jumped = false; this.jumpFinger = null; this.dragging = false; this.pinch = 0; this.ax = this.ay = 0; this.pushed = false; this.shut();
    this.ring.classList.remove('on', 'full'); this.knob.style.transform = ''; this.button.classList.remove('on');
  }
  setEnabled(on) { on = !!on; if (on === this.enabled) return; this.enabled = on; this.reset(); this.layer.classList.toggle('off', !on); if (on) this.measure(); }
  setVisible(on) { on = !!on; if (on === this.visible) return; this.visible = on; this.layer.classList.toggle('gone', !on); if (!on) this.reset(); }
  dispose() {
    this.reset(); this.layer.remove(); removeEventListener('keydown', this.onKey); removeEventListener('keyup', this.onKey); removeEventListener('blur', this.onAway); removeEventListener('pagehide', this.onAway);
    document.removeEventListener('visibilitychange', this.onHide); document.removeEventListener('focusin', this.onFocus); removeEventListener('gamepadconnected', this.onPad); this.stopSize();
  }
}
