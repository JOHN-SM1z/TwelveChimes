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
  begin() { if (!standing) return; standing = false; measure(); },
  /** Telegram's own numbers for the free edges (window pixels): the phone's and those of its buttons. */
  setEdges(device, content) { telegram.device = device || null; telegram.content = content || null; measure(); },
  /** A phone's browser: the first tap makes the page full screen and turns it wide. Both may be refused, then nothing happens. */
  fullOnTap() {
    if (!touch || !html.requestFullscreen) return;
    const go = e => {
      if (writing || isField(e.target) || e.target.closest?.('[data-field]')) return; // not while the keyboard opens
      removeEventListener('pointerup', go, true); if (document.fullscreenElement) return void lock();
      try { html.requestFullscreen({ navigationUI: 'hide' })?.then(lock, () => {}); } catch { /* not allowed here */ }
    };
    addEventListener('pointerup', go, true);
  },
  measure,
  /** Does the phone itself lie on its side? The window alone does not tell: Telegram may open the page in a low one. */
  phoneWide() { const o = window.screen.orientation?.type; return o ? o.startsWith('landscape') : 'orientation' in window ? Math.abs(window.orientation) === 90 : window.screen.width > window.screen.height; },
};
function lock() { try { window.screen.orientation.lock('landscape').catch(() => {}); } catch { /* iPhones cannot */ } }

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
document.addEventListener('fullscreenchange', soon); document.addEventListener('focusin', soon);
document.addEventListener('focusout', e => { if (touch && isField(e.target)) hold = performance.now() + 1200; soon(); });
measure();
