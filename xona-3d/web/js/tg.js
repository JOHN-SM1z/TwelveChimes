// Telegram, if the page was opened by it; harmless everywhere else.
// What Telegram puts into the address (#tgWebAppData=...) is read at once, so `inside`, `startParam`, `user` and `initData` are ready
// before Telegram's own script has come. That script is only loaded inside Telegram, by ready(), and may fail: the game goes on without it.
//
// Beyond the contract: tg.initData (for the server), tg.onInsets(cb), tg.lang. tg.insets are the free edges of the game's picture (screen.js).
import { screen } from './screen.js';

const SCRIPT = 'https://telegram.org/js/telegram-web-app.js', LIMIT = 3000;

function launch() {
  const read = s => new URLSearchParams(s.replace(/^[#?]/, ''));
  const hash = read(location.hash), query = read(location.search), kept = {};
  // Only Telegram itself may say who this is. In an ordinary browser, or with a second login smuggled into the address, a link could otherwise
  // sign somebody in as its maker, who would then read every letter hidden in "her" room. So: a real Telegram around us, the login behind the #, exactly once.
  const bridge = !!(window.TelegramWebviewProxy || (window.external && 'notify' in window.external) || window.parent !== window);
  try { Object.assign(kept, JSON.parse(sessionStorage.getItem('__telegram__initParams') || '{}')); } catch { /* no storage */ }     // Telegram's script keeps it for a reload
  const whole = bridge && hash.getAll('tgWebAppData').length < 2;
  // Its script reads the address too, but may come after the game has tidied it: so its own note is written now, just as it would.
  if (whole && hash.has('tgWebAppVersion')) try { sessionStorage.setItem('__telegram__initParams', JSON.stringify({ ...kept, ...Object.fromEntries(hash) })); } catch { /* no storage */ }
  const get = k => (whole ? hash.get(k) ?? kept[k] : null) ?? '';
  const data = get('tgWebAppData'), version = get('tgWebAppVersion'), platform = get('tgWebAppPlatform'), init = new URLSearchParams(data);
  let user = null;
  try { const u = JSON.parse(init.get('user') || 'null'); if (u && u.id) user = { id: u.id, name: String(u.first_name || '').slice(0, 24), full: [u.first_name, u.last_name].filter(Boolean).join(' ').slice(0, 64), username: u.username || '', lang: u.language_code || '' }; } catch { /* broken data: the server would refuse it too */ }
  return { data, version, platform, user, start: get('tgWebAppStartParam') || query.get('tgWebAppStartParam') || init.get('start_param') || '', bridge };
}
const L = launch();
const inside = L.bridge && !!(L.data || (L.version && L.platform)) && L.platform !== 'unknown';

let W = null, loading = null, backTo = null, backAt = 0, lists = 0, listAt = -1e9; // lists: the phone's own lists of apps that lie over the page, and when the last one went
const has = v => !!W && W.isVersionAtLeast?.(v);
const attempt = f => { try { return f(); } catch (e) { return undefined; } };         // an old Telegram without some method must never stop the game

/** The few words Telegram needs to hear when its script could not be loaded (otherwise it shows its loading picture for ever). */
function say(event, data = {}) {
  attempt(() => {
    if (window.TelegramWebviewProxy) window.TelegramWebviewProxy.postEvent(event, JSON.stringify(data));
    else if (window.external && 'notify' in window.external) window.external.notify(JSON.stringify({ eventType: event, eventData: data }));
    else if (window.parent !== window) window.parent.postMessage(JSON.stringify({ eventType: event, eventData: data }), 'https://web.telegram.org');
  });
}
/** late(): it came after all, but later than anybody waits. */
function load(late) {
  if (window.Telegram?.WebApp) return Promise.resolve(true);
  attempt(() => sessionStorage.removeItem('__telegram__isFullscreen'));      // its script believes what the last visit in this tab left there
  return new Promise(done => {
    let over = false; const s = document.createElement('script'), t = setTimeout(() => { over = true; done(false); }, LIMIT);
    s.src = SCRIPT; s.async = true; s.onload = () => { clearTimeout(t); const came = !!window.Telegram?.WebApp; if (over && came) late(); done(came); }; s.onerror = () => { clearTimeout(t); done(false); };
    document.head.append(s);
  });
}

// ------------------------------------------------------------ free edges of the screen, full screen
// screen.js knows how the picture lies and turns these numbers with it; it also writes the --safe-... variables on #stage.
const insetCallbacks = new Set(), PHONE = () => /^(android|android_x|ios)$/.test(W?.platform || L.platform);
function measure() { screen.setEdges(W?.safeAreaInset, W?.contentSafeAreaInset); }              // the phone's edges + Telegram's own buttons in full screen
let edges = '';
screen.onChange(s => { const now = Object.values(s.insets).join(); if (now !== edges) { edges = now; for (const f of insetCallbacks) attempt(() => f(s.insets)); } hold(); });
/** Telegram can only hold what is there, not choose: so only once the phone itself lies wide (a small window can be wider than tall on an upright phone). */
function hold() {
  if (!has('8.0') || !PHONE()) return;
  if (screen.lie === 'wide') { if (screen.phoneWide() && !W.isOrientationLocked) attempt(() => W.lockOrientation()); } else if (W.isOrientationLocked) attempt(() => W.unlockOrientation()); // held upright by mistake: let it turn
}

/** The whole screen inside Telegram (8.0+): phones, tablets, computers and the web version. Older ones only open the page as high as they can. */
let refused = false;
const full = {
  get can() { return has('8.0') && !refused; }, get on() { return !!W?.isFullscreen; },
  enter() { attempt(() => W.requestFullscreen()); }, leave() { attempt(() => W.exitFullscreen()); },
};
if (inside) screen.useFull(full);      // never the browser's own way in here: an old Telegram opens that like a video
/** Telegram's script is here: takes the whole screen, stays wide once the phone is turned, no closing by a swipe down. */
function take() {
  W = window.Telegram.WebApp;
  attempt(() => W.ready()); attempt(() => W.expand());
  if (has('6.1')) { attempt(() => W.setHeaderColor('#0b080e')); attempt(() => W.setBackgroundColor('#0b080e')); }
  if (has('7.7')) attempt(() => W.disableVerticalSwipes());
  if (has('8.0')) {
    for (const e of ['safeAreaChanged', 'contentSafeAreaChanged']) attempt(() => W.onEvent(e, measure));
    attempt(() => W.onEvent('fullscreenChanged', () => { measure(); screen.fullChanged(); }));
    attempt(() => W.onEvent('fullscreenFailed', e => { if (e?.error === 'UNSUPPORTED') refused = true; measure(); screen.fullChanged(); }));
    if (PHONE()) attempt(() => W.onEvent('activated', () => { if (full.can && !full.on) full.enter(); }));     // opened again from Telegram's own strip
  }
  if (full.can && !screen.wantsWindow && !/^web/.test(W.platform)) full.enter();      // the web version is a browser: it waits for a tap (screen.fullOnTap)
  screen.fullChanged();
  attempt(() => W.onEvent('viewportChanged', measure)); measure(); hold();
  if (backTo) tg.back(backTo);
  return true;
}

// ------------------------------------------------------------ small helpers
const BUZZ = { light: 8, soft: 8, medium: 14, rigid: 14, heavy: 24, select: 5, success: [12, 60, 18], warning: [20, 60, 20], error: [30, 50, 30] };
async function copy(text) {
  try { await navigator.clipboard.writeText(text); return true; } catch { /* no permission, or a page without https */ }
  const t = document.createElement('textarea'); t.value = text; t.readOnly = true; t.style.cssText = 'position:fixed;left:-99px;top:0;opacity:0;font-size:16px'; document.body.append(t); t.select(); t.setSelectionRange(0, text.length);
  const ok = !!attempt(() => document.execCommand('copy')); t.remove(); return ok;
}
const goBack = () => { const f = backTo; if (f) f(); };
let step = !inside && history.state?.xona === 1, page = location.href;
if (!inside) addEventListener('popstate', () => { if (!step) return; step = false; if (location.href !== page) history.replaceState(null, '', page); if (!backTo) return history.back(); goBack(); if (backTo) tg.back(backTo); }); // nothing to go back to in the room: then he leaves, as everywhere

// In full screen a browser keeps the first back gesture (phones) and the first Esc (computers) for itself and only leaves full screen. If a page of the game is open, he meant that one.
if (!inside) screen.onLost = () => { if (lists || performance.now() - listAt < 1000) return true; /* the phone's list took it, not he: the page under it stays */ if (performance.now() - backAt < 600) return true; /* this browser gave the Esc to the page too: the step is done */ if (!backTo || screen.writing) return false; goBack(); return true; };

/** navigator.share, and the page knows that the list is open. (A second tap is refused at once while the first list still stands: so they are counted.) */
async function handOver(what) { lists++; try { return await navigator.share(what); } finally { lists--; listAt = performance.now(); } }

export const tg = {
  inside,
  startParam: /^[\w-]{1,64}$/.test(L.start) ? L.start : '',
  user: L.user,
  initData: L.data,
  lang: L.user?.lang || '',
  insets: screen.insets,

  /** Call once at the start. Inside Telegram: loads its script (3 s at most; if it comes later, the rest is done then) and takes the whole screen. Never fails. */
  ready() {
    return loading ||= (async () => {
      if (!inside) return false;
      if (await load(take)) return take();
      say('web_app_ready'); say('web_app_expand'); return false;
    })();
  },

  /** kind: light | medium | heavy | soft | rigid | select | success | warning | error */
  haptic(kind = 'light') {
    if (W) { if (has('6.1')) attempt(() => { const h = W.HapticFeedback; kind === 'select' ? h.selectionChanged() : /^(success|warning|error)$/.test(kind) ? h.notificationOccurred(kind) : h.impactOccurred(kind); }); }
    else if (!inside && navigator.userActivation?.hasBeenActive) attempt(() => navigator.vibrate?.(BUZZ[kind] || 8));
  },

  /** Shares a link. Resolves to 'telegram' | 'shared' | 'copied' | 'cancelled' | 'failed' (then show the link to copy by hand). Call it straight from a tap. */
  async share(url, text = '') {
    const chat = 'https://t.me/share/url?url=' + encodeURIComponent(url) + (text ? '&text=' + encodeURIComponent(text) : '');
    if (W && has('6.1') && attempt(() => { W.openTelegramLink(chat); return true; })) return 'telegram';
    if (navigator.share && matchMedia('(pointer: coarse)').matches) {
      try { await handOver({ title: document.title, text, url }); return 'shared'; } catch (e) { if (e?.name === 'AbortError') return 'cancelled'; }
    }
    return await copy(text ? text + '\n' + url : url) ? 'copied' : 'failed';
  },
  copy,
  /** Can the phone itself hand a picture to another app (its own sheet with Instagram and the others)? */
  canPass: file => matchMedia('(pointer: coarse)').matches && !!attempt(() => navigator.canShare({ files: [file] })),
  /** Resolves to true | 'cancelled' | false (not possible after all). Straight from a tap. */
  async pass(file) { try { await handOver({ files: [file] }); return true; } catch (e) { return e?.name === 'AbortError' ? 'cancelled' : false; } },
  /** Android's Telegram gives a page no way to hand a picture to another app; Chrome does. false when it cannot be asked. The page may stay here if there is no Chrome, and nobody says so. */
  get canLeave() { return /^android/.test(L.platform) && has('7.6') && !!W.openLink; },
  leave: url => attempt(() => { W.openLink(url, { try_browser: 'chrome' }); return true; }) || false,
  /** Telegram saves a file from our server on the phone, when he agrees. */
  get canSave() { return has('8.0') && !!W.downloadFile; },
  save(url, name) { return new Promise(done => { if (!attempt(() => { W.downloadFile({ url, file_name: name }, ok => done(ok ? true : 'cancelled')); return true; })) done(false); }); },
  /** Telegram lets him choose a chat or a channel for a message the bot has prepared. true | 'cancelled' | false */
  get canSend() { return has('8.0') && !!W.shareMessage; },
  send(id) {
    return new Promise(done => {
      let why = ''; const failed = e => { why = e?.error || 'UNKNOWN'; }; attempt(() => W.onEvent('shareMessageFailed', failed));
      const end = ok => setTimeout(() => { attempt(() => W.offEvent('shareMessageFailed', failed)); done(ok ? true : !why || why === 'USER_DECLINED' ? 'cancelled' : false); }, 0); // the reason may come just after the answer
      if (!attempt(() => { W.shareMessage(id, end); return true; })) { why = 'REFUSED'; end(false); }
    });
  },
  /** Opens the chat with somebody: inside Telegram there, from a browser in a new tab. */
  chat(username) { const url = 'https://t.me/' + encodeURIComponent(username); if (!(W && has('6.1') && attempt(() => { W.openTelegramLink(url); return true; }))) window.open(url, '_blank', 'noopener'); },

  /** Telegram's back button: shown while there is a callback. In a browser its own one (or the phone's gesture) does the same: one step of history lies ready for it. */
  back(callback) {
    backTo = callback || null; backAt = performance.now(); if (!inside) { page = location.href; if (backTo && !step) attempt(() => { history.pushState({ xona: 1 }, ''); step = true; }); }
    const b = W && has('6.1') && W.BackButton; if (!b) return;
    attempt(() => { b.offClick(goBack); if (backTo) { b.onClick(goBack); b.show(); } else b.hide(); });
  },

  /** Can this Telegram ask him at all? */
  get canAsk() { return has('6.9'); },
  /** May the bot write to this person? Telegram asks him; api.js tells the server through tg.onWrite. */
  askToWrite() {
    if (!has('6.9')) return Promise.resolve(false);
    return new Promise(done => {
      const t = setTimeout(() => done(false), 120000), end = ok => { clearTimeout(t); ok = !!ok; if (ok) attempt(() => tg.onWrite?.(ok)); done(ok); };
      if (!attempt(() => { W.requestWriteAccess(end); return true; })) end(false);
    });
  },
  onWrite: null,

  onInsets(callback) { insetCallbacks.add(callback); return () => insetCallbacks.delete(callback); },
  close() { if (W) attempt(() => W.close()); else if (inside) say('web_app_close'); },
};
