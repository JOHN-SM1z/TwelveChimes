// Rooms and letters. With a server: /api/ on the same origin. Without one (the page alone): everything in this browser's localStorage,
// under the same rules, so the game can be tried by itself; there a second visitor on the same device is ?as=guest.
//
// Beyond the first contract: newLink(room), forgetMe(), cleanRoom(room), and the writer may take his own letter back until it is found (deleteLetter).
//
// me      { id, name, avatar|null, roomId|null /* my room of the present theme */, rooms, lang /* 'uz' | 'ru' | 'en', '' not chosen yet */, telegram, canWrite /* the bot may write to him */, replyWaits /* ms: when the newest answer to a letter of his was written that the bot may not bring him; 0: none */ }
//         rooms: all of mine, one for each theme, newest first: [{ id, theme:'yangi-yil-2027', title, made /* ms */, hidden /* letters not found yet, as of the last answer */ }]
// room    { id, title, note, theme, owner:{name, avatar}, mine, hidden, canLeave, full, onlyTelegram, guests:[{id,name,avatar,at}], nameless:{letters, at}|null, letters:[...] }
//         guests: for the owner everybody who left a letter; for others only the writers of found open letters, with at:null and an id good in this room only
//         nameless: how many letters without a name there are (for guests: found open ones); whose they are, or whether of one person, nobody is told
// letter  { id, pos, normal, color, from:{id,name,avatar}, at /* ms */, opened, open, mine /* I wrote it */, anon } + { sign, text } when it may be read, + reply { text, at } when the owner of the room has answered: only for him and for the writer
//         anon: nobody but the writer is told who wrote it: from is { id:null, name:'', avatar:null }. from.account { name, username } only for the owner of the room, of somebody from Telegram who chose to write with his name
// news    { type:'letter' (a new letter in my room) | 'opened' (my letter was found) | 'reply' (it was answered) | 'taken' (a guest took his own back out of my room), roomId, letterId, at, anon, from:{id,name,avatar} }, one per call of onNews' callback
// Errors  Error with .code; what the player reads about it: errors in lang/*.js
import { tg } from './tg.js';

export class ApiError extends Error {
  constructor(code, retry = 0) { super(code); this.name = 'ApiError'; this.code = code; this.retry = retry; }
}
const fail = (code, retry) => { throw new ApiError(code, retry); };
const sleep = ms => new Promise(r => setTimeout(r, ms));

// ------------------------------------------------------------ this browser
const memory = new Map();                                             // when storage is forbidden the game still works until the page is closed
const store = {
  get(k) { try { return localStorage.getItem(k) ?? memory.get(k) ?? null; } catch { return memory.get(k) ?? null; } },
  set(k, v) { memory.set(k, v); try { localStorage.setItem(k, v); } catch (e) { if (e?.name === 'QuotaExceededError' && v.length > 1000) fail('storage'); } },
};
const query = new URLSearchParams(location.search);
const asked = /^\w{1,16}$/.test(query.get('as') || '') ? '.' + query.get('as') : '', HOME = /^(localhost|127\.0\.0\.1|\[::1\])$/.test(location.hostname);
const as = () => api.mode === 'server' && !HOME ? '' : asked;          // ?as=guest: another person on this device, only for trying the game; on the real server it would make a blocked guest somebody new
const token = n => { const a = crypto.getRandomValues(new Uint8Array(n)); return btoa(String.fromCharCode(...a)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, ''); };
function secret() { const k = 'xona.secret' + as(); let s = store.get(k); if (!/^[\w-]{43}$/.test(s || '')) store.set(k, s = token(32)); return s; }       // 256 random bits: who has it is this guest

// ------------------------------------------------------------ the server
const written = () => { try { const h = JSON.parse(document.querySelector('meta[name=hello]')?.content || 'null'); return h?.app === 'yangi-yil-xonasi' ? h : null; } catch { return null; } };       // our server has already said hello inside the page itself
let hello = null, me = null, since = null, ahead = null, aheadRoom = null, floor = Infinity; // floor: the news number of the room that was asked for ahead

/** credentials: there are no cookies here; but with 'omit' a browser opens a second connection for these questions, almost a second from Tashkent. */
async function ask(path, { method = 'GET', body, limit = 12000, signal, file } = {}) {
  if (method !== 'GET' && path.startsWith('rooms')) ahead = null; // what was asked for before is no longer true
  const stop = new AbortController(), t = setTimeout(() => stop.abort(), limit), end = () => stop.abort(); signal?.addEventListener('abort', end);
  const headers = hello?.telegram && tg.inside && tg.initData && !as() ?       // a server without the bot's key knows everybody by the browser's secret
    { Authorization: 'tma ' + tg.initData } : { Authorization: 'guest ' + secret() };             // web servers keep this header out of their logs
  if (body || file) headers['Content-Type'] = file ? file.type : 'application/json';
  try {
    const r = await fetch('/api/' + path, { method, headers, body: file || body && JSON.stringify(body), signal: stop.signal, cache: 'no-store', credentials: 'same-origin' });
    const out = await r.json().catch(() => null);
    if (r.ok && out) return out;
    throw new ApiError(out?.error || (r.status === 429 ? 'too_fast' : r.status >= 502 && r.status <= 504 ? 'busy' : 'server'), out?.retry || 0);
  } catch (e) { throw e instanceof ApiError ? e : new ApiError('offline'); } finally { clearTimeout(t); signal?.removeEventListener('abort', end); }
}
/** Once more after a lost line. Only for requests that may safely arrive twice (reading, saving, opening, a letter with its own number). */
async function sure(path, options) {
  for (let i = 0; ; i++) try { return await ask(path, options); } catch (e) { if (i >= 2 || !(e.code === 'offline' || e.code === 'busy' || e.code === 'too_fast' && e.retry <= 5)) throw e; await sleep(Math.max(e.retry * 1000, 600 * 3 ** i)); } // too_fast: many people share the address of a mobile operator, he himself did nothing

}

const fullOf = all => all.length >= 400 || all.filter(l => !l.opened).length >= 200;
/** true: our server; false: certainly none; throws 'offline' when nobody answers although there should be one. */
async function find() {
  if (!/^https?:$/.test(location.protocol)) return false; if (hello = written()) { store.set('xona.server', '1'); return true; }
  const linked = api.linkedRoom(), known = store.get('xona.server') === '1' || !!linked && !load().rooms[linked];       // somebody's link means there is a server: never tell a guest that the room does not exist only because the line was bad
  let busy = 0;
  for (const limit of [1500, 6000]) {
    const stop = new AbortController(); let late = false; const t = setTimeout(() => { late = true; stop.abort(); }, limit);
    try {
      const r = await fetch('/api/hello', { signal: stop.signal, cache: 'no-store', credentials: 'same-origin' }), h = r.ok && /json/.test(r.headers.get('content-type') || '') ? await r.json() : null;
      if (h?.app === 'yangi-yil-xonasi') { hello = h; store.set('xona.server', '1'); return true; }
      if (r.status === 429) { busy = Math.min(5, +r.headers.get('retry-after') || 2); await sleep(busy * 1000); continue; }
      if (r.ok || r.status === 404 || r.status === 501) return store.get('xona.server') === '1' ? fail('server') : false;        // somebody answered and it is not our server
    } catch { if (!late && !known) return false; } finally { clearTimeout(t); }
    // no answer in time: a slow phone line, not a missing server. Falling into the local mode here would show an owner an empty room
    if (!late) await sleep(700);
  }
  return fail(busy ? 'busy' : 'offline', busy);
}
const keep = m => { if (since === null) since = Math.min(m.news, floor); const { news, ...rest } = m; rest.roomId ||= me?.roomId ?? null; /* a late answer does not take back a room made meanwhile */ store.set('xona.room', rest.roomId || ''); return me = rest; };
/** What is remembered of my rooms goes along when one is made, renamed or gets a new number; its theme stays. */
function noted(r) {
  if (!me) return r; const { id, theme, title, hidden } = r, all = me.rooms ||= [], x = all.find(x => x.theme === theme); if (!x || x.id === me.roomId) store.set('xona.room', me.roomId = id);       // a new one is always of the present theme
  if (x) Object.assign(x, { id, title, hidden }); else all.unshift({ id, theme, title, made: Date.now(), hidden }); return r;
}

const remote = {
  async init() { return keep(await sure('me')); },
  /** lang: the language he plays in. The server keeps nothing of a browser without a name, so it goes along with that. */
  async saveAvatar(name, avatar, lang) { return keep(await sure('me', { method: 'POST', body: { name, avatar, lang } })); },
  async setLang(lang) { return keep(await sure('me/lang', { method: 'POST', body: { lang } })); },
  /** onlyTelegram: true / false changes the switch, left out it stays as it is. theme: which of my rooms is changed, left out the present one (made when there is none). */
  async createRoom({ title = '', note = '', onlyTelegram, theme } = {}) { return noted(await sure('rooms', { method: 'POST', body: { title, note, onlyTelegram, theme } })); },
  async newLink(room) { return noted(await ask(`rooms/${room}/newlink`, { method: 'POST' })); },
  cleanRoom: room => sure(`rooms/${room}/clean`, { method: 'POST' }),
  async forgetMe() { await sure('me', { method: 'DELETE' }); return forgotten(); },
  /** The first time it has perhaps been asked for already, beside "who am I". It may be a moment older than that answer: news count from the older of the two (since). */
  async getRoom(id) { const a = ahead; if (a?.id === id && performance.now() - a.at < 15000) { ahead = null; const r = await a.room; if (!(r instanceof ApiError)) return r; if (/^(no_room|blocked)$/.test(r.code)) throw r; } return ID.test(id) ? sure('rooms/' + id) : fail('no_room'); },
  /** cid: the letter's own number. Sent twice with the same one it is one letter, as it arrived first (then with again: true). */
  /** Without a place (pos) the server hides it. */
  leaveLetter: (room, l) => sure(`rooms/${room}/letters`, { method: 'POST', body: { ...l, pos: plain(l.pos), normal: plain(l.normal), cid: l.cid || token(12) } }),
  openLetter: (room, letter) => sure(`rooms/${room}/letters/${letter}/open`, { method: 'POST' }),
  /** The owner's answer to a letter he has found, one for each. -> { reply }. The same words may arrive twice. */
  replyLetter: (room, letter, text) => sure(`rooms/${room}/letters/${letter}/reply`, { method: 'POST', body: { text } }),
  deleteLetter: (room, letter) => ask(`rooms/${room}/letters/${letter}`, { method: 'DELETE' }),
  blockGuest: (room, who, { removeLetters = false } = {}) => sure(`rooms/${room}/block`, { method: 'POST', body: { ...(who.letterId ? { letterId: who.letterId } : { guestId: who }), removeLetters } }),
  /** Long polling: one waiting request, none while the page is hidden (unless he allowed this page to show notifications); short questions every 20 s when some proxy keeps cutting the line. */
  listen(tell) {
    let on = true, stop = null, wakeUp = null, bad = 0, cut = 0;
    const asleep = () => document.hidden && !(window.Notification?.permission === 'granted');
    const seen = () => { if (asleep()) stop?.abort(); else wakeUp?.(); };
    document.addEventListener('visibilitychange', seen); addEventListener('online', seen);
    const pause = ms => new Promise(r => { const t = setTimeout(r, ms); wakeUp = () => { clearTimeout(t); r(); }; });
    (async () => {
      await aheadRoom; // since is known only then
      while (on) {
        if (asleep()) { await pause(3600000); continue; }
        const long = cut < 3, began = performance.now(); stop = new AbortController();
        try {
          const r = await ask(`news?since=${since ?? ''}${long ? '' : '&wait=0'}`, { limit: 40000, signal: stop.signal });
          if (!on) return;
          since = r.since; bad = 0; if (long) cut = 0; for (const e of r.events) tell(e);
          if (!long) await pause(20000);
        } catch (e) {
          if (!on) return;
          if (stop.signal.aborted) continue;                          // hidden meanwhile
          if (/^(who|telegram_)/.test(e.code)) return;                // nothing to hope for
          if (long && performance.now() - began > 4000) cut++; bad++;
          await pause(Math.max((e.retry || 0) * 1000, Math.min(60000, 1000 * 2 ** bad)) * (.7 + .6 * Math.random()));
        }
      }
    })();
    return () => { on = false; stop?.abort(); wakeUp?.(); document.removeEventListener('visibilitychange', seen); removeEventListener('online', seen); };
  },
};

// ------------------------------------------------------------ the same without a server
const ID = /^[\w-]{6,60}$/, DB = 'xona.local', THEME = 'yangi-yil-2027';       // as in server.py
const plain = v => Array.isArray(v) ? v.slice(0, 3) : v && typeof v === 'object' ? [v.x, v.y, v.z] : v;       // a THREE.Vector3 is welcome too
const load = () => {
  try { const d = JSON.parse(store.get(DB)); if (d?.users) { for (const r of Object.values(d.rooms)) { r.theme ??= 'yangi-yil-2027'; r.made ??= 0; /* kept here before there were themes */ } return d; } } catch { /* start anew */ }
  return { users: {}, rooms: {}, letters: [], blocks: [] };
};
const save = d => store.set(DB, JSON.stringify(d));
const tidy = (s, max, code, lines) => {
  s = String(s ?? '').normalize('NFC').replace(/\r\n?|[\u2028\u2029]/g, '\n').replace(/[\u0000-\u0008\u000b-\u001f\u007f-\u009f\u061c\u200b\u200e\u200f\u202a-\u202e\u2060-\u206f\ufeff]/g, '');
  s = (lines ? s.replace(/\t/g, ' ').replace(/\n{3,}/g, '\n\n') : s.replace(/\s+/g, ' ')).trim(); return [...s].length > max ? fail(code) : s;
};
const myId = () => 'u' + [...secret()].reduce((h, c) => (h * 33n ^ BigInt(c.charCodeAt(0))) & (1n << 80n) - 1n, 5381n).toString(16);
const person = (d, id) => ({ id, name: d.users[id]?.name || '', avatar: d.users[id]?.avatar || null });
const NOBODY = () => ({ id: null, name: '', avatar: null }), writer = (d, l, mine) => l.anon && !mine ? NOBODY() : person(d, l.by);
const view = (d, l, text, mine) => { const { id, pos, normal, color, at, open } = l; return { id, anon: !!l.anon, pos, normal, color, from: writer(d, l, mine), at, opened: !!l.opened, open, mine, ...(text ? { sign: l.sign, text: l.text } : {}), ...(l.reply && (mine || d.rooms[l.room]?.owner === myId()) ? { reply: l.reply } : {}) }; };
const room = (d, id) => d.rooms[id] || fail('no_room');
const roomsOf = (d, who) => Object.entries(d.rooms).filter(([, r]) => r.owner === who).map(([id, { theme, title, made }]) => ({ id, theme, title, made, hidden: d.letters.filter(l => l.room === id && !l.opened).length })).sort((a, b) => b.made - a.made);
/** Nothing of him stays in this browser either; what the game keeps about its rooms begins with "xona." too. */
function forgotten() { const mine = 'xona.secret' + as(), gone = k => k.startsWith('xona.') && k !== DB && k !== 'xona.server' && (k === mine || !k.startsWith('xona.secret')); for (const k of [...memory.keys()]) if (gone(k)) memory.delete(k); try { for (const k of Object.keys(localStorage)) if (gone(k)) localStorage.removeItem(k); } catch { /* no storage */ } me = null; since = null; return { ok: true }; }
const mineOnly = (d, id) => room(d, id).owner === myId() || fail('not_owner');

/** The room of whoever wrote this letter with his name, for the owner who has found it (server.py, _homes). */
const homeOf = (d, l, owner) => { const id = owner === myId() && l.opened && !l.anon && l.by !== owner && Object.keys(d.rooms).find(r => d.rooms[r].owner === l.by && d.rooms[r].theme === THEME), h = d.rooms[id]; return id && l.at > (h.linked || 0) && (h.made < Math.min(...d.letters.filter(x => x.opened && !x.anon && x.by === l.by && d.rooms[x.room]?.owner === owner).map(x => x.opened)) || h.made < new Date().setHours(0, 0, 0, 0)) && ![' ' + owner, ' ' + owner + ' anon'].some(x => d.blocks.includes(id + x)) ? id : undefined; };

const local = {
  async init() { const d = load(), id = myId(), u = d.users[id], rooms = roomsOf(d, id); return me = { id, name: u?.name || '', avatar: u?.avatar || null, roomId: rooms.find(r => r.theme === THEME)?.id || null, rooms, lang: '', telegram: false, canWrite: false, replyWaits: 0 }; },
  async saveAvatar(name, avatar) { name = tidy(name, 24, 'name_long') || fail('name_empty'); const d = load(); d.users[myId()] = { name, avatar: avatar || d.users[myId()]?.avatar || null }; save(d); return local.init(); },
  async setLang() { return local.init(); }, // the page itself remembers it
  async createRoom({ title = '', note = '', theme = THEME } = {}) {
    title = tidy(title, 40, 'title_long'); note = tidy(note, 60, 'note_long');
    const d = load(), by = myId(), id = roomsOf(d, by).find(r => r.theme === theme)?.id || (theme === THEME ? token(16) : fail('no_room')); d.rooms[id] = { owner: by, theme, made: Date.now(), ...d.rooms[id], title, note }; save(d); return noted(await local.getRoom(id));
  },
  async getRoom(id) {
    const d = load(), r = room(d, id), who = myId(), mine = r.owner === who, all = d.letters.filter(l => l.room === id), blocked = g => d.blocks.includes(id + ' ' + g), guests = {}, nameless = [];
    if (blocked(who) || blocked(who + ' anon')) fail('blocked');
    for (const l of all) if (mine || (l.opened && l.open)) { if (l.anon) nameless.push(l.at); else if (l.by !== r.owner && !blocked(l.by)) guests[l.by] = mine ? l.at : null; }
    const { name, avatar } = person(d, r.owner);
    return { id, title: r.title, note: r.note, theme: r.theme, owner: { name, avatar }, mine, hidden: all.filter(l => !l.opened).length, full: fullOf(all), canLeave: true, onlyTelegram: false, news: 0,
      guests: Object.entries(guests).sort((a, b) => b[1] - a[1]).map(([g, at]) => ({ ...person(d, g), at })), nameless: nameless.length ? { letters: nameless.length, at: mine ? Math.max(...nameless) : null } : null,
      letters: all.filter(l => mine || l.by === who || (l.opened && l.open)).map(l => ({ ...view(d, l, !mine || l.opened || l.by === who, l.by === who), home: homeOf(d, l, r.owner) })) };
  },
  async leaveLetter(id, l) {
    const d = load(), r = room(d, id), by = myId(), text = tidy(l.text, 300, 'text_long', true) || fail('text_empty'), anon = l.anon === true && r.owner !== by, sign = l.anon === true ? '' : tidy(l.sign, 24, 'sign_long'), pos = plain(l.pos), normal = plain(l.normal) || [0, 1, 0];
    if (![pos, normal].every(v => Array.isArray(v) && v.length === 3 && v.every(Number.isFinite))) fail('bad_place');
    if (d.blocks.includes(id + ' ' + by) || d.blocks.includes(id + ' ' + by + ' anon')) fail('blocked');
    const all = d.letters.filter(x => x.room === id); if (fullOf(all)) fail('room_full'); if (by !== r.owner && all.filter(x => x.by === by).length >= 10) fail('guest_full');
    d.users[by] ||= { name: sign, avatar: null };
    const one = { id: token(9), room: id, by, pos, normal, color: l.color ?? null, sign: anon ? '' : sign || d.users[by].name, anon, text, open: l.open === true, at: Date.now(), opened: 0 }; d.letters.push(one); save(d); return view(d, one, true, true);
  },
  async openLetter(id, letter) {
    const d = load(), r = room(d, id), who = myId(), l = d.letters.find(x => x.id === letter && x.room === id);
    if (!l || !(r.owner === who || l.by === who || (l.open && l.opened))) fail('no_letter');
    if (r.owner === who && !l.opened) { l.opened = Date.now(); save(d); }
    return { ...view(d, l, true, l.by === who), home: homeOf(d, l, r.owner) };
  },
  async replyLetter(id, letter, text) {
    text = tidy(text, 300, 'text_long', true) || fail('text_empty'); const d = load(); mineOnly(d, id); const l = d.letters.find(x => x.id === letter && x.room === id) || fail('no_letter');
    if (!l.opened || l.by === myId()) fail('bad_request'); if (l.reply && l.reply.text !== text) fail('replied'); l.reply ||= { text, at: Date.now() }; save(d); return { reply: l.reply };
  },
  async newLink(id) { const d = load(); mineOnly(d, id); const to = token(16); d.rooms[to] = { ...d.rooms[id], linked: Date.now() }; delete d.rooms[id]; for (const l of d.letters) if (l.room === id) l.room = to; d.blocks = d.blocks.map(b => b.startsWith(id + ' ') ? to + b.slice(id.length) : b); save(d); return noted(await local.getRoom(to)); },
  async cleanRoom(id) { const d = load(); mineOnly(d, id); const n = d.letters.length; d.letters = d.letters.filter(l => l.room !== id || l.opened || l.by === d.rooms[id].owner); save(d); return { ok: true, removed: n - d.letters.length }; },
  async forgetMe() {
    const d = load(), who = myId(), mine = Object.keys(d.rooms).filter(r => d.rooms[r].owner === who); for (const r of mine) delete d.rooms[r]; delete d.users[who];
    d.letters = d.letters.filter(l => l.by !== who && !mine.includes(l.room)); d.blocks = d.blocks.filter(b => !mine.includes(b.split(' ')[0])); save(d); return forgotten();
  },
  async deleteLetter(id, letter) { const d = load(), l = d.letters.find(x => x.id === letter && x.room === id); if (!(l && l.by === myId() && !l.opened)) mineOnly(d, id); d.letters = d.letters.filter(l => l.id !== letter); save(d); return { ok: true }; },
  async blockGuest(id, who, { removeLetters = false } = {}) {
    const d = load(); mineOnly(d, id); const l = who.letterId ? d.letters.find(l => l.id === who.letterId && l.room === id) || fail('no_letter') : null, guest = l ? l.by : who, anon = !!l?.anon, key = id + ' ' + guest + (anon ? ' anon' : '');
    if (!d.blocks.includes(key)) d.blocks.push(key); if (removeLetters) d.letters = d.letters.filter(l => l.room !== id || l.by !== guest || !!l.anon !== anon); save(d); return { ok: true };
  },
  /** Another tab of this browser (?as=guest) changed something. */
  listen(tell) {
    const seen = d => new Map(d.letters.map(l => [l.id, l])); let old = seen(load());
    const look = e => {
      if (e.key !== DB) return;
      const d = load(), who = myId();
      for (const l of d.letters) {
        const owner = d.rooms[l.room]?.owner, base = { roomId: l.room, letterId: l.id };
        if (!old.has(l.id) && owner === who && l.by !== who) tell({ type: 'letter', ...base, at: l.at, anon: !!l.anon, from: writer(d, l) });
        if (l.by !== who || owner === who) continue;
        if (!old.get(l.id)?.opened && l.opened) tell({ type: 'opened', ...base, at: l.opened, anon: false, from: person(d, owner) });
        if (!old.get(l.id)?.reply && l.reply) tell({ type: 'reply', ...base, at: l.reply.at, anon: false, from: person(d, owner) });
      }
      old = seen(d);
    };
    addEventListener('storage', look); return () => removeEventListener('storage', look);
  },
};

// ------------------------------------------------------------ what the game uses
let how = null, started = null;
const callbacks = new Set(); let stopNews = null;
const go = name => async (...a) => { await api.init(); return how[name](...a); };

export const api = {
  mode: 'local',
  /** Finds out where the rooms live and who I am. Safe to call again (a failed start is tried anew). */
  init() {
    return started ||= (async () => {
      const server = await find(); how = server ? remote : local; api.mode = server ? 'server' : 'local';
      tg.onWrite = ok => { if (server && me?.telegram) ask('me/write', { method: 'POST', body: { allowed: ok } }).then(keep).catch(() => {}); };
      // The server is far away and every question takes a third of a second: the room he will want, of the link or his own of last time, is asked for together with who he is. Reading a room changes nothing.
      const id = server && (api.linkedRoom() || store.get('xona.room')); if (ID.test(id || '')) { ahead = { id, at: performance.now(), room: ask('rooms/' + id).then(r => { floor = r.news; if (since !== null && floor < since) since = floor; return r; }).catch(e => e) }; aheadRoom = ahead.room; }
      return how.init();
    })().catch(e => { started = null; throw e; });
  },
  get me() { return me; },
  /** Does the server know people from Telegram? Without its bot nobody could hide a letter in a room for Telegram's guests only. */
  get telegram() { return !!hello?.telegram; },
  saveAvatar: go('saveAvatar'), setLang: go('setLang'), createRoom: go('createRoom'), getRoom: go('getRoom'), leaveLetter: go('leaveLetter'), openLetter: go('openLetter'), replyLetter: go('replyLetter'), deleteLetter: go('deleteLetter'), blockGuest: go('blockGuest'), newLink: go('newLink'), cleanRoom: go('cleanRoom'),
  /** Everything of mine goes away, on the server and here; afterwards the page has to be loaded anew. */
  async forgetMe() { await api.init(); const done = await how.forgetMe(); if (stopNews) { stopNews(); stopNews = null; } return done; }, // when it failed, news go on arriving

  /** callback(news) for everything new from now on; returns a function that ends it. */
  onNews(callback) {
    const f = e => callback(e); callbacks.add(f);
    if (callbacks.size === 1) api.init().then(() => { if (callbacks.size && !stopNews) stopNews = how.listen(e => { for (const c of [...callbacks]) try { c(e); } catch (x) { console.error(x); } }); }).catch(() => {});
    return () => { callbacks.delete(f); if (!callbacks.size && stopNews) { stopNews(); stopNews = null; } };
  },

  /** The picture of a letter on its way out (server/cards.py). kind: 'post' for a chat or a channel, 'story' into his own chat with the bot, 'file' for his phone. Without a letter: the invitation into his own room (only 'story' and 'file'). Not twice by itself: it is large, and he sees when it has failed. */
  sendCard: (room, letter, kind, file, signal) => ask(`rooms/${room}${letter ? '/letters/' + letter : ''}/card/${kind}`, { method: 'POST', file, signal, limit: 45000 }),
  get bot() { return hello?.bot || null; },
  /** The game's own channel in Telegram, without @; null when it has none. */
  get channel() { return hello?.channel || null; },
  /** The address to share. */
  link(id) {
    if (hello?.bot) return `https://t.me/${hello.bot}/${hello.botApp || ''}?startapp=r_${id}`.replace(/\/\?/, '?');
    return location.origin + location.pathname + '?room=' + id;
  },
  /** The same for the "Link" sticker of a story: our own page (web/t.html), which opens Telegram out of Instagram's browser. Without a room it leads to the game. */
  door(id, lang) { return hello?.bot ? location.origin + '/t' + (id ? '/' + id : '') + (lang === 'uz' ? '' : '?l=' + lang) : id ? api.link(id) : location.origin; },
  /** The room in the address this page was opened with: ?room=<id> or Telegram's startapp=r_<id>; null if none. */
  linkedRoom() {
    const id = query.get('room') || (tg.startParam.startsWith('r_') ? tg.startParam.slice(2) : ''); return ID.test(id) ? id : null;
  },
};
