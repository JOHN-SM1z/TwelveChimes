// How the picture lies in the window. The game is ALWAYS a wide picture; everybody else works in game pixels (x to the right, y down,
// 0,0 = upper left corner of #stage) and never asks the window itself. `screen.lie`:
//   wide     the window is wider than tall: the stage is the window
//   turned   a phone held upright: the stage lies a quarter turn clockwise, so it is right when the phone is turned to the left
//   upright  the same phone while somebody writes: the phone's keyboard does not turn with our picture (see upright())
//   small    a mouse and a tall window: a 4:3 picture in the middle, a sentence in the dark below it
// On #stage: data-lie, class "keys" (the phone's keyboard is open), --h (height that is left above the keyboard), --safe-top/right/bottom/left.

const html = document.documentElement, SIDES = ['top', 'right', 'bottom', 'left'], KEYS = 110; // a keyboard is at least this high
export const touch = matchMedia('(pointer: coarse)').matches || (navigator.maxTouchPoints > 1 && /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent));
const LEAST = 560, SMALL = 3 / 4;                      // narrower pictures are laid out this wide and made smaller; a mouse and a tall window: height of the picture by its width
const LIES = { top: 'right', right: 'bottom', bottom: 'left', left: 'top' }; // turned: the game's top is the phone's right side ...
const isField = e => !!e && !e.readOnly && (e.isContentEditable || e.tagName === 'TEXTAREA' || (e.tagName === 'INPUT' && !/^(button|submit|checkbox|radio|range)$/.test(e.type)));

const PRESS = 'button, a, label, input, textarea, [role=button]', LEFT = 'xona.window'; // who left the whole screen on purpose with a mouse is not asked again, also after a reload; but when the game is opened anew
try { if (performance.getEntriesByType('navigation')[0]?.type !== 'reload') sessionStorage.removeItem(LEFT); } catch { /* no storage */ } // Telegram on the web closes the game while it is full: that is no wish
/** The whole screen in a browser. tg.js puts Telegram's own way in its place (screen.useFull). Everything may be refused: then nothing happens. iPhones let no page do it. */
const browserFull = {
  get can() { return !!(html.requestFullscreen || html.webkitRequestFullscreen) && (document.fullscreenEnabled ?? document.webkitFullscreenEnabled) !== false; },
  get on() { return !!(document.fullscreenElement || document.webkitFullscreenElement); },
  enter() { try { const p = html.requestFullscreen ? html.requestFullscreen({ navigationUI: 'hide' }) : html.webkitRequestFullscreen(); p?.then?.(lock, () => {}); } catch { /* not allowed here */ } },
  leave() { try { (document.exitFullscreen ? document.exitFullscreen() : document.webkitExitFullscreen())?.catch?.(() => {}); } catch { /* it was not on */ } },
};
let standing = !!document.getElementById('boot'), stage = null, probe = null, tall = false, lastW = 0, fullH = 0, hold = 0, writing = false, ox = 0, oy = 0, was = '', timers = [];
const listeners = new Set(), telegram = { device: null, content: null }, edges = { top: 0, right: 0, bottom: 0, left: 0 };

export const screen = {
  width: innerWidth, height: innerHeight, free: innerHeight, turned: false, scale: 1, lie: 'wide', touch, insets: { top: 0, right: 0, bottom: 0, left: 0 },

  /** A point of the window (clientX, clientY) -> game pixels. */
  toGame(x, y, out = {}) { if (screen.turned) { const gx = (y - oy) / screen.scale; out.y = (ox - x) / screen.scale; out.x = gx; } else { out.x = (x - ox) / screen.scale; out.y = (y - oy) / screen.scale; } return out; },
  toGameDelta(dx, dy, out = {}) { const s = screen.scale; if (screen.turned) { out.x = dy / s; out.y = -dx / s; } else { out.x = dx / s; out.y = dy / s; } return out; },
  /** The way back, for tests: game pixels -> window. */
  toWindow(x, y, out = {}) { const s = screen.scale; if (screen.turned) { out.x = ox - y * s; out.y = oy + x * s; } else { out.x = ox + x * s; out.y = oy + y * s; } return out; },
  /** Where an element lies, in game pixels. */
  rect(el) {
    const r = el.getBoundingClientRect(), a = screen.toGame(r.left, r.top), b = screen.toGame(r.right, r.bottom), left = Math.min(a.x, b.x), top = Math.min(a.y, b.y), right = Math.max(a.x, b.x), bottom = Math.max(a.y, b.y);
    return { left, top, right, bottom, width: right - left, height: bottom - top };
  },
  /** f(screen) once per change, after the page is laid out, never inside the frame loop. -> stop() */
  onChange(f) { listeners.add(f); return () => listeners.delete(f); },
  /** A text field is in use: on a phone held upright the stage stands upright too. */
  upright(on) { on = !!on; if (on === writing) return; writing = on; if (!on && isField(document.activeElement)) document.activeElement.blur(); measure(); },
  get writing() { return writing; },
  /** Until the game begins the page stands upright on a phone held upright: the first thing one sees is to be read, not to be turned. */
  begin() { if (!standing) return; standing = false; was = ''; measure(); },
  get begun() { return !standing; },
  /** Telegram's own numbers for the free edges (window pixels): the phone's and those of its buttons. */
  setEdges(device, content) { telegram.device = device || null; telegram.content = content || null; measure(); },
  /** The whole screen: { can, on, enter(), leave() }. A browser wants enter() straight from a tap or a key. */
  full: browserFull,
  useFull(way) { screen.full = way; screen.fullChanged(); },
  /** Somebody else (Telegram) says that it is on, off or impossible: everybody looks again. */
  fullChanged() { was = ''; soon(); noteFull(); },
  toggleFull() { calm = performance.now() + 1500; screen.full.on ? screen.full.leave() : screen.full.can && screen.full.enter(); }, // the same tap must not turn it back
  /** Left on purpose with a mouse, in this tab: it is not taken again without a word from him. */
  get wantsWindow() { try { return !touch && !!sessionStorage.getItem(LEFT); } catch { return false; } },
  /**
   * Asks for the whole screen with a tap, because no browser gives it sooner. A phone asks again when it was lost: its own back gesture and
   * its sheets take it away. The button's own work comes first: a phone allows one thing for each tap, and sharing must not lose it. So a
   * button is heard after its click, and the pages that share a picture a little later (.s-card) or ask for permissions (.s-settings) never ask; nor do the first pages except by "Start", because they are read upright.
   */
  fullOnTap() {
    const down = new Set(), never = '[data-field], .tongues, .s-card, .s-settings';
    const ask = () => { const f = screen.full; if (f.on || !f.can || down.size || performance.now() < Math.max(calm, unsure) || writing || isField(document.activeElement) || screen.wantsWindow || navigator.userActivation?.isActive === false) return; f.enter(); }; // the picture is laid out anew then: not under a finger that still holds the stick
    addEventListener('pointerdown', e => { if (e.isPrimary) down.clear(); down.add(e.pointerId); }, true); addEventListener('pointercancel', e => down.delete(e.pointerId), true);
    addEventListener('pointerup', e => { down.delete(e.pointerId); if (!standing && e.button <= 0 && (e.target.closest?.('#controls') || !e.target.closest?.(PRESS + ', ' + never))) ask(); }, true);
    addEventListener('click', e => { if (e.target.closest?.(PRESS) && !isField(e.target) && !e.target.closest(never)) setTimeout(ask, 0); }, true);
  },
  /** A browser took the whole screen away, not the game: -> true if that was a step back in the game (set by tg.js). */
  onLost: null,
  measure,
  /** Does the phone itself lie on its side? The window alone does not tell: Telegram may open the page in a low one. */
  phoneWide() { const o = window.screen.orientation?.type; return o ? o.startsWith('landscape') : 'orientation' in window ? Math.abs(window.orientation) === 90 : window.screen.width > window.screen.height; },
};
let wasFull = false, calm = 0, awayAt = -1e9, unsure = 0; // unsure: a mouse, just lost: no click takes it back before it is known why
let gone = false; const went = () => { gone = true; awayAt = performance.now(); }, came = () => { if (gone) awayAt = performance.now(); gone = false; }; // another app or window came or went; the page's own first focus is neither
document.addEventListener('visibilitychange', () => document.hidden ? went() : came()); addEventListener('blur', went); addEventListener('focus', came);
const remember = window_ => { if (!touch) try { window_ ? sessionStorage.setItem(LEFT, '1') : sessionStorage.removeItem(LEFT); } catch { /* no storage */ } };
/** On: forget. Off by the game's own menu or key: he wants a window. Off otherwise: a step back, another page in front of this one, the end of the game, or his wish, if he is still here a moment later. */
function noteFull() {
  const on = screen.full.on; if (on === wasFull) return; wasFull = on; if (on) return remember(false); if (performance.now() < calm) return remember(true);
  if (!touch) unsure = performance.now() + 700;
  const at = performance.now(), own = screen.full === browserFull, over = () => screen.full.on || document.hidden || (own && (!document.hasFocus() || awayAt > at - 1500)); // a phone may tell of it only when he is back from the other app
  setTimeout(() => { if (over() || (own && screen.onLost?.())) return; setTimeout(() => { if (!over()) remember(true); }, 450); }, 150);
}
function lock() { if (touch) try { window.screen.orientation.lock('landscape').catch(() => {}); } catch { /* iPhones cannot */ } }

function readEdges() { // the phone's own edges (notch, home bar) and what Telegram says
  if (!document.body) return;
  if (!probe) { probe = document.createElement('div'); probe.style.cssText = 'position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px)'; document.body.append(probe); }
  const c = getComputedStyle(probe); for (const k of SIDES) edges[k] = Math.max(parseFloat(c.getPropertyValue('padding-' + k)) || 0, telegram.device?.[k] || 0) + (telegram.content?.[k] || 0);
}

function measure() {
  const w = innerWidth, h = innerHeight; if (!w || !h) return; stage ||= document.getElementById('stage'); readEdges();
  const vv = window.visualViewport, zoomed = vv && vv.scale > 1.05, seen = vv && !zoomed ? Math.min(h, vv.height) : h, field = isField(document.activeElement) || performance.now() < hold;
  // A keyboard changes only the height; a phone that is turned changes the width.
  if (!touch || w !== lastW || !field) { tall = h > w; fullH = h; } else { tall ||= h > w; if (h > fullH - KEYS) fullH = h; }
  if (!stage) tall = false; // a test page without a stage: the window as it is
  lastW = w; const keys = touch && field && fullH - seen > KEYS, lie = !tall ? 'wide' : !touch ? 'small' : writing || standing ? 'upright' : 'turned', turned = lie === 'turned';
  let gw = turned ? fullH : w, gh = turned ? w : lie === 'small' ? w * SMALL : fullH, s = 1;
  if (stage && lie !== 'upright' && gw < LEAST) { s = gw / LEAST; gh /= s; gw = LEAST; } gw = Math.round(gw); gh = Math.round(gh);
  const x = turned ? w : 0, y = (lie === 'small' ? Math.round((h - gh * s) / 2) : 0) + (vv && !zoomed && keys ? Math.round(vv.offsetTop) : 0), free = keys && !turned ? Math.round(seen / s) : gh; // iPhones move the page under the keyboard: go along
  const inset = {}; for (const k of SIDES) inset[k] = lie === 'small' ? 0 : Math.round(edges[turned ? LIES[k] : k] / s); if (keys) inset.bottom = 0;
  const now = [lie, gw, gh, s, x, y, free, ...SIDES.map(k => inset[k])].join(); if (now === was) return; was = now;
  ox = x; oy = y; Object.assign(screen, { width: gw, height: gh, free, turned, scale: s, lie }); Object.assign(screen.insets, inset);
  if (stage) {
    const st = stage.style; st.width = gw + 'px'; st.height = gh + 'px'; st.transform = turned ? `translate(${x}px,${y}px) rotate(90deg) scale(${s})` : x || y || s !== 1 ? `translate(${x}px,${y}px) scale(${s})` : 'none';
    st.setProperty('--h', free + 'px'); for (const k of SIDES) st.setProperty('--safe-' + k, inset[k] + 'px'); stage.dataset.lie = lie; stage.classList.toggle('keys', keys);
  }
  for (const f of [...listeners]) try { f(screen); } catch (e) { console.error(e); }
}
/** At once and again a little later: some phones tell the new size late, and a keyboard needs time to go. */
function soon() { measure(); for (const t of timers) clearTimeout(t); timers = [160, 700, 1300].map(ms => setTimeout(measure, ms)); }

for (const k of ['resize', 'orientationchange', 'pageshow']) addEventListener(k, soon);
for (const k of ['resize', 'scroll']) window.visualViewport?.addEventListener(k, measure);
for (const k of ['fullscreenchange', 'webkitfullscreenchange']) document.addEventListener(k, () => screen.fullChanged()); document.addEventListener('focusin', soon);
document.addEventListener('focusout', e => { if (touch && isField(e.target)) hold = performance.now() + 1200; soon(); });
measure();
