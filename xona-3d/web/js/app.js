// The glue: one small state machine that connects the room, the player, the letters, the server and the signs.
//   loading -> maker (once) -> ready (own room made) -> room <-> menu | letter
//                          \-> guest (somebody's room) -> room -> aim -> write -> confirm -> sent
// Every module is loaded by itself; the room and the server are needed, everything else may be missing.
import * as THREE from 'three';
import { T, lang, speak, speaks, guess, isName, noteOf, tabName } from './texts.js';
import { createUI, COLORS } from './ui.js';
import { screen, touch } from './screen.js';

const query = new URLSearchParams(location.search), stubs = query.get('stub');
const load = name => stubs === '1' || stubs?.split(',').includes(name) ? import(`../test/stubs/${name}.js`) : import(`./${name}.js`);
const mem = { get(k, d = null) { try { return JSON.parse(localStorage.getItem('xona.' + k)) ?? d; } catch { return d; } }, set(k, v) { try { localStorage.setItem('xona.' + k, JSON.stringify(v)); } catch { /* no storage: this visit only */ } } };
const tab = { get(k) { try { return JSON.parse(sessionStorage.getItem('xona.' + k)); } catch { return null; } }, set(k, v) { try { if (v) sessionStorage.setItem('xona.' + k, JSON.stringify(v)); else sessionStorage.removeItem('xona.' + k); } catch { /* no storage */ } } }; // what is half written, until this page is closed: it outlives a reload
const REACH = 4, AIM = 14, HIDE = 34 /* so far away he may touch a place for his letter: he is carried there */, STAGE_YAW = 2.6 /* behind him: the armchair and the fir */, CLOSE_UP = 40 /* field of view for portraits */;
const settings = { quality: touch ? 'mid' : 'high', camSpeed: 1, ...mem.get('settings', {}) };
const saveSettings = () => mem.set('settings', settings);
const V = () => new THREE.Vector3();

const S = { mode: 'loading', me: null, room: null, owner: false, t: 0, draft: null, near: null, act: null, welcome: null, stand: null, held: null, reach: null, face: null }; // stand: where the figure is shown in the question "here?" (the player himself stays); held: colour of the letter in his hand; reach: the point he stretches to; face: he turns to this yaw
let ui, api, tg, world, letters, player, camera, controls, people = null, avatarMod = null, avatar = null, host = null, tellAim = null;
let Toys, withoutToys, picture, facing, cling, inTheWay, behindBow, lies; // toys.js and hiding.js: they come with the room, the first page does not wait for them
let last = 0, drawn = 0, tick = 0, tooNear = false; const around = { solids: null, see: null, body: null }, still = { solids: null, see: null, body: null }; // what the figures touch (avatar.js, feel()): he himself; anybody who only stands there
const cine = { on: false, pos: V(), at: V(), from: V(), fromAt: V(), t: 1, long: .9, shift: 0, shiftX: 0, nowUp: 0, nowLeft: 0, fov: 0, fromFov: 0 }, stage = { pos: V(), yaw: 0, turn: 0, spin: true };
const v = V(), v2 = V(), chest = V(), ray = new THREE.Raycaster(), ndc = new THREE.Vector2(), v2d = { x: 0, y: 0 };

// ---------------------------------------------------------------- small things
const plainly = e => { if (e?.code) return T.errors[e.code] || T.failed; console.error(e); return T.failed; }; // a friendly sentence for everything api.js knows
const say = (e, s, o) => ui.say(typeof e === 'string' ? e : plainly(e), s, o);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const thumbs = new Map();
function portrait(box, p) {
  if (p?.id === 'momiq') { const i = new Image(); i.alt = ''; i.src = 'icons/app.webp'; box.append(i); return; }
  box.textContent = p?.anon ? '?' : (p?.name || '?').trim().slice(0, 1).toUpperCase(); if (!avatarMod?.avatarThumb || !p?.avatar) return;
  const a = avatarMod.cleanAvatar(p.avatar), key = JSON.stringify(a); if (!thumbs.has(key)) thumbs.set(key, Promise.resolve().then(() => avatarMod.avatarThumb(a, 128)));
  thumbs.get(key).then(x => { let e = x; if (typeof x === 'string') { e = new Image(); e.alt = ''; e.src = x; } else if (x instanceof HTMLCanvasElement) { e = document.createElement('canvas'); e.width = x.width; e.height = x.height; e.getContext('2d').drawImage(x, 0, 0); } if (e instanceof Node) box.replaceChildren(e); }).catch(() => {});
}
/** Whom a letter names. One without a name says who wrote it only to the writer himself. */
const person = l => l.anon && !l.mine ? { id: null, name: T.anon, avatar: null, anon: true } : { id: l.from?.id, name: l.from?.name || l.sign || T.someone, avatar: l.from?.avatar || null, account: l.from?.account || null };
const unopened = () => S.room.letters.filter(l => !l.opened);
const free = () => S.mode === 'room' && !ui.open;

function mode(name) {
  S.mode = name; const walk = name === 'room' || name === 'aim'; controls?.setEnabled(walk); controls?.setVisible(walk); controls?.setEye?.(name === 'room'); ui.set('hidden', name !== 'room'); if (S.room) ui.hudVisible(name === 'room');
  tg?.back(ui.hasBack ? ui.back : null); if (walk && document.activeElement?.tagName === 'BUTTON' && !document.activeElement.closest('.screen')) document.activeElement.blur(); // or the space key would press it again
  keepDraft(); tooNear = false; if (avatar) avatar.group.visible = true; /* read() and guestArrives() hide him */ if (name === 'room') follow();
  if (name !== 'confirm' && name !== 'write') S.stand = null; if (name !== 'sent') S.face = null;
}
const drafts = new Map(tab.get('drafts') || []); // the letter he has begun in each room; a reload does not lose it
{ const { room, ...d } = tab.get('draft') || {}; if (room) { drafts.set(room, d); tab.set('draft', null); } } // as pages before 28 December kept it
const keepDraft = () => { if (S.room) { const { text, sign, color, open, anon, cid, first } = S.draft || {}; if (text?.trim()) drafts.set(S.room.id, { text, sign, color, open, anon, cid, first }); else { drafts.delete(S.room.id); if (mem.get('kept')?.room === S.room.id) mem.set('kept', null); } tab.set('drafts', drafts.size ? [...drafts] : null); } const begun = [...answers].filter(([, d]) => d.text.trim()); tab.set('answers', begun.length ? begun : null); };
/** Moves the picture up or left without bending it, so that the avatar stands beside the signs. `soft`: it glides there (glide() below). */
function lens(up, left, soft) { cine.shift = up; cine.shiftX = left; if (soft) return; cine.nowUp = up; cine.nowLeft = left; shift(); }
function shift() { const c = world.camera, w = screen.width, h = screen.height, up = cine.nowUp, left = cine.nowLeft; if (up || left) c.setViewOffset(w, h, Math.round(left * w), Math.round(up * h), w, h); else if (c.view) c.clearViewOffset(); }
const gliding = () => cine.nowUp !== cine.shift || cine.nowLeft !== cine.shiftX;
function glide(dt) { const k = 1 - Math.exp(-dt * 13), to = (a, b) => (Math.abs(b - a) < .002 ? b : a + (b - a) * k); cine.nowUp = to(cine.nowUp, cine.shift); cine.nowLeft = to(cine.nowLeft, cine.shiftX); shift(); }
/** The camera goes behind him again. */
function follow() { const cut = cine.on; cine.on = false; lens(0, 0, !cut); camera.fit?.(); }
function look(pos, at, { long = .9, up = 0, left = 0, fov = 0 } = {}) {
  camera.fit?.(); const usual = world.camera.fov; cine.fromFov = cine.on && cine.fov ? cine.fov : usual; cine.fov = fov || usual;
  cine.from.copy(world.camera.position); world.camera.getWorldDirection(cine.fromAt).multiplyScalar(at.distanceTo(pos)).add(cine.from); cine.pos.copy(pos); cine.at.copy(at); cine.long = long; cine.t = cine.on || long ? 0 : 1; cine.on = true; lens(up, left); }

// ---------------------------------------------------------------- start
/** What index.html only names (rel="x-..."): what his figure needs, or everything for the room. Asked for all at once, but after the first page, which would otherwise wait behind it on a slow line. */
function fetchAhead(...what) { for (const e of document.querySelectorAll('link[rel^=x-]')) if (what.includes(e.dataset.for)) { const l = e.cloneNode(); l.rel = e.rel.slice(2); e.remove(); document.head.append(l); } }
async function boot() {
  const kept = mem.get('lang'), own = [query.get('l'), ...navigator.languages || [navigator.language]]; speak(speaks(kept) ? kept : guess(own));
  ui = createUI(document.getElementById('ui'), { portrait, plainly, haptic: k => tg?.haptic(k === 'tap' ? 'light' : k) }); window.__game = game;
  let p = 0, over = false, quiet = false, straight = true /* nobody is asked to turn his phone before it is known that the room comes next: a guest's first page is an upright one */, wish = null, loads = null; const step = x => { p = Math.max(p, x); if (!over && !quiet) ui.loading(p, straight); }; step(.02);
  try {
    [{ tg }, { api }] = await Promise.all([load('tg'), load('api')]); tg.ready(); screen.fullOnTap(); if (!speaks(kept) && tg.user?.lang) { speak(guess([query.get('l'), tg.user.lang, ...own])); ui.spoken(); step(p); }
    fetchAhead('him'); if (!linked()) { fetchAhead('room'); straight = false; step(p); }
    const knows = api.init().then(me => { S.me = me; }), things = () => fetchAhead('room') || (loads ||= Promise.all([
      knows, load('world').then(m => m.createWorld(document.getElementById('view'), { quality: settings.quality, onProgress: x => step(.05 + x * .8) })),
      load('player'), load('controls').catch(warn), load('camera'), load('avatar').catch(warn), load('letters'), import('./toys.js'), import('./hiding.js'),
    ]));
    // Somebody who follows a link has come to write: that is his first page, before the room is loaded (it would make a slow phone stumble while he types), and nothing is asked before it.
    let dead = null; const guest = linked() ? await knows.then(visit).then(r => r && !r.mine ? r : null).catch(e => { dead = e; return null; }) : null;
    if (dead) { if (S.me) await language(false); throw dead; } // a link that leads nowhere, or no line: said at once, before anything is loaded or asked
    if (!guest || api.mode !== 'server') { straight = false; step(p); }
    if (guest) {
      come(guest); await language(false); step(p);
      if (api.mode === 'server') { quiet = true; ui.bare(); load('avatar').then(m => { avatarMod = m; }).catch(warn).then(() => { if (short() && !navigator.connection?.saveData) setTimeout(fetchAhead, 1500, 'room'); }); /* while he writes */ wish = await new Promise(done => { ways = { ready: () => { things().catch(() => {}); }, walk: () => done(() => enter(guest, false, toRoom)), self: () => done(() => enter(guest, false, () => startHide())), mine: (room, first) => done(() => enter(room, first)) }; mode('guest'); short() ? writeHere() : notHere(); }); ways = inside; ui.hide(); quiet = straight = false; step(p); }
    }
    const spoke = guest ? null : knows.then(() => language()).then(() => { step(p); if (!S.me.avatar || !S.me.name) ui.story(T.storyOwner); }); spoke?.catch(() => {}); // one is asked while the room is loading
    const got = await things();
    ({ Toys, withoutToys } = got[7]); ({ picture, facing, cling, inTheWay, behindBow, lies } = got[8]);
    world = got[1]; const [, , { Player }, control, { FollowCamera }] = got; avatarMod = got[5]; world.resize();
    letters = got[6].createLetters(world); world.scene.add(letters.group);
    const hangs = world.tree?.group?.userData.toys, hard = hangs ? withoutToys(world.colliders, hangs.rows) : world.colliders; // the toys swing (toys.js): nothing hard stands in their place any more
    player = new Player(hard); around.solids = still.solids = player.solids; player.limbs = world.tree?.group?.userData.hang?.give?.(player.solids) ?? null; /* the branches give way under him (limbs.js) */ if (hangs) { world.toys = player.toys = new Toys(hangs.rows, player.solids, { limbs: player.limbs || undefined, calm: matchMedia('(prefers-reduced-motion: reduce)').matches, there: hangs.there }); player.toys.onClink = (strong, t) => { if (t === player.toy) tg.haptic(strong > .5 ? 'medium' : 'light'); }; }
    player.onEvent = k => { if (k === 'catch' && player.toy && S.mode === 'room' && !mem.get('toy')) { mem.set('toy', 1); ui.say(touch ? T.hintToy : T.hintToyKeys, 5, { next: true }); } };
    camera = new FollowCamera(world.camera, hard); screen.onChange(resized); resized(); const start = startPlace(); player.teleport(v.fromArray(start.pos), start.yaw || 0); camera.behind(player);
    if (control) { controls = new control.Controls(document.getElementById('controls')); controls.onTap = tapped; controls.setEnabled(false); controls.setVisible(false); }
    if (avatarMod) { avatar = avatarMod.createAvatar(avatarMod.cleanAvatar(S.me.avatar || avatarMod.defaultAvatar())); world.scene.add(avatar.group); }
    step(.9);
    Promise.all([load('people'), load('world')]).then(([m, w]) => m.createPeople({ loadGltf: w.loadGltf, makeMaterials: w.makeMaterials })).then(x => { people = x; world.scene.add(x.group); }).catch(warn); // the cat may come a little later
    listen(); await spoke; await (wish ? wish() : arrive()); step(1);
    requestAnimationFrame(t => { last = t; frame(t); }); setTimeout(() => ui.loaded(() => { screen.begin(); if (screen.turned) ui.turnMe(); }), 250); const waits = S.me.replyWaits; if (waits > mem.get('waits', 0)) setTimeout(() => { if (!tg.canAsk) return; mem.set('waits', waits); say(T.replyWaits, 6); mayWrite(); }, 1800); // once for each new answer
  } catch (e) { over = true; console.error(e); failed(e); }
}
/** Which language? What he last said on this device, or (another device, the bot) what the server knows; otherwise he is asked, once. */
async function language(ask = true) { // ask: false = a guest: his Telegram's language, and the others stand on the page itself
  const here = !S.me.telegram || mem.get('langOf', S.me.id) === S.me.id ? mem.get('lang') : null /* another account of the same telephone */, there = S.me.lang, l = speaks(here) && here !== mem.get('langTold') ? here : speaks(there) ? there : speaks(here) ? here : null;
  if (l) return speakTo(l); if (!ask) return ui.spoken(); await speakTo(await ui.tongue()); tg.haptic('select');
}
/** From now on in this language: every word of the page, here at the next visit, and what the bot writes to him. */
function speakTo(l) {
  speak(l); mem.set('lang', l); mem.set('langOf', S.me.id); ui.spoken(); controls?.words?.(); tellLang();
}
let telling = false;
/** The server hears of it too: one request after the other, so his last word counts. Not arrived: told at the next visit. */
async function tellLang() {
  if (telling) return; telling = true;
  try { while (S.me.lang !== lang) { const l = lang, me = await api.setLang(l); S.me.lang = me.lang; if (me.lang !== l) break; } if (S.me.lang === lang) mem.set('langTold', lang); } catch { /* next time */ } telling = false;
}
const warn = e => { console.warn('missing module:', e?.message || e); return null; };
function failed(e) {
  const room = e?.code === 'no_room' || e?.code === 'blocked', buttons = [[T.retry, () => location.reload()]];
  if (room) buttons.unshift([T.ownRoomInstead, () => { forgetLink(); location.href = address(); }]);
  ui.error(e?.code === 'no_room' && (S.me || api?.me)?.roomId ? T.linkGone : e?.code ? plainly(e) : /webgl|context/i.test(e?.message || '') ? T.error3d : T.errorNet, buttons);
}
/** This page without the other room in its address. */
const address = () => { const q = new URLSearchParams(location.search); q.delete('room'); const s = q.toString(); return location.pathname + (s ? '?' + s : ''); };
const linked = () => { const id = api.linkedRoom ? api.linkedRoom() : (tg.startParam || '').replace(/^r_/, '') || query.get('room'); return !query.get('room') && id && id === left() ? null : id; };
/** Telegram's own start link stays with the page at every reload; one that leads nowhere any more is left behind for this visit. */
const left = () => { try { return sessionStorage.getItem('xona.left'); } catch { return null; } };
function forgetLink() { try { sessionStorage.setItem('xona.left', linked() || left() || ''); } catch { /* no storage */ } }
/** The page from the beginning, for my own room. */
function startAnew() { S.mode = 'gone'; forgetLink(); history.replaceState(null, '', address()); location.reload(); }

/** The room of the link, if it is not my own: asked for once, as early as possible (the story names its owner). */
let visited = null; const visit = () => visited ||= (id => id && id !== S.me.roomId ? api.getRoom(id) : Promise.resolve(null))(linked());
/** Where does this person belong now? */
async function arrive() {
  const other = await visit(); if (other && !other.mine) return enter(other);
  return S.me.avatar && S.me.name ? ownRoom() : makeAvatar({ done: ownRoom });
}
async function ownRoom() {
  history.replaceState(history.state, '', address());
  if (S.me.roomId) return enter(await api.getRoom(S.me.roomId));
  S.room = await api.createRoom({ title: T.roomTitle(S.me.name), note: T.noteDefault }); S.me.roomId = S.room.id; S.owner = true; enter(S.room, true); // he plays it once himself, then he calls the others
}
const localNote = () => api.mode === 'local' ? T.localNote : null;

// ---------------------------------------------------------------- avatar maker
const byWord = re => world.places?.find(p => re.test(p.id + ' ' + p.name.toLowerCase()));
const startPlace = () => byWord(/archa|tree/) || world.places?.[0] || { pos: [6, .2, -16], yaw: 0 };
/** The avatar on a gift, the camera close before him, the room behind. */
function onStage() {
  const g = byWord(/sovg|gift/) || startPlace(); stage.pos.fromArray(g.pos); stage.yaw = game.stageYaw ?? STAGE_YAW; player.teleport(stage.pos, stage.yaw); stage.pos.copy(player.pos); stage.turn = stage.age = 0; stage.spin = true;
}
/** Puts the camera before a figure so that it fills exactly the part of the screen the signs leave free. */
function portraitOf(pos, yaw, tall, long = 0, rise = .28) {
  const r = ui.room(), f = 2 * Math.tan(CLOSE_UP * Math.PI / 360), d = Math.max(tall / (r.bottom - r.top) / f, tall * .62 / (r.right - r.left) / f / (screen.width / screen.height), 2.4); shown = [pos, yaw, tall, 0, rise];
  v2.copy(pos); v2.y += tall * .45; v.set(Math.sin(yaw) * d, d * rise, Math.cos(yaw) * d).add(v2); look(v, v2, { long, up: .5 - (r.top + r.bottom) / 2, left: .5 - (r.left + r.right) / 2, fov: CLOSE_UP });
}
let shown = null;
function makeAvatar({ done, edit }) {
  mode('maker'); onStage(); const begun = !edit && tab.get('maker') || {}, note = x => { if (!edit) tab.set('maker', Object.assign(begun, x)); }; let config = avatarMod ? avatarMod.cleanAvatar(S.me.avatar || begun.avatar || avatarMod.randomAvatar()) : { kind: 'bobo' }; avatar?.setConfig(config);
  const set = c => { config = avatarMod ? avatarMod.cleanAvatar(c) : c; note({ avatar: config }); avatar?.setConfig(config); stage.spin = false; stage.back = 1; return config; };
  ui.maker({
    parts: (avatarMod?.AVATAR_PARTS || []).map(p => { const [name, of] = T.parts[p.key] || [p.key, {}]; return { ...p, name, options: p.options.map(o => ({ ...o, name: of[o.id] || o.id })) }; }), name: S.me.name || begun.name || tg.user?.name || '', avatar: config, title: edit ? T.makerEdit : T.makerTitle, doneText: edit ? T.save : T.done,
    onChange: set, onName: name => note({ name }), onRandom: () => { tg.haptic('select'); avatar?.emote('wave'); /* a jump would take his hat out of the picture */ return set(avatarMod ? avatarMod.randomAvatar() : config); }, back: edit ? () => { avatar?.setConfig(avatarMod.cleanAvatar(S.me.avatar)); done(false); } : null,
    onDone: async (name, a) => { itIsMe(await api.saveAvatar(name, a, lang)); tab.set('maker', null); tg.haptic('success'); avatar?.emote('wave'); await done(true); },
  });
  portraitOf(stage.pos, stage.yaw, 2.05, edit ? .9 : 0); tg.back(ui.hasBack ? ui.back : null);
}
function editMe() {
  const back = { pos: player.pos.toArray(), yaw: player.yaw };
  makeAvatar({ edit: true, done: async saved => {
    if (saved && S.owner) { S.room.owner = { ...S.room.owner, name: S.me.name, avatar: S.me.avatar }; ui.set('title', roomName()); }
    player.teleport(v.fromArray(back.pos), back.yaw); camera.behind(player); toRoom();
  } });
}

let typed = null; // his greeting as he typed it, until the server has it
function ready(sent = false) {
  mode('ready'); if (!cine.on) onStage(); stage.spin = false; stage.back = 1; avatar?.emote('cheer');
  ui.ready({ sent, bot: willWrite(), note: typed ?? noteOf(S.room.note), saved: noteOf(S.room.note), local: !!localNote(), onNote: note => { typed = note; return api.createRoom({ title: S.room.title, note }).then(r => { S.room.note = r.note; if (typed === note) typed = null; }).catch(e => { say(e); return false; }); }, onShare: () => { share(() => ready(sent), () => { sent = true; }); tg.back(ui.back); }, onLook: () => enter(S.room, true) }); portraitOf(stage.pos, stage.yaw, 2.2, cine.on ? .8 : 0); tg.back(null);
}
/** The way into his room, for everybody he wants to call: an invitation for a story, a chat in Telegram, or the bare link for any other place. back: where he came from; done: called once it has gone somewhere. */
function share(back = toRoom, done, first = false) {
  const room = S.me.roomId, door = api.door(room, lang), o = waysOut(inviteCard, { send: (kind, file, signal) => api.sendCard(room, null, kind, file, signal).catch(moved), link: door, shown: door.replace(/^https?:\/\//, '') });
  const went = () => { done?.(); if (!refused) setTimeout(mayWrite, 1600); /* first he reads why */ }, gone = f => async () => { const out = await f(); if (out && !out.bad && !out.again) went(); return out; };
  o.show({ early: true, title: first ? T.mineTitle : T.invite, alt: T.inviteAlt, high: first, say: first ? T.mineText : T.readyText, back, home: first && T.enterOwn, tall: first, turn: () => { const was = hook(); turned = was + 1; mem.set('hook', hook()); return () => { turned = was; mem.set('hook', was); }; }, ways: [{ ...o.story, note: T.showText, run: gone(o.story.run) },
    { icon: 'plane', text: 'Telegram', hint: T.friendsHint, run: gone(async () => { tg.tell(api.link(room), T.hooks[hook()] + ' ' + T.inviteTell + (api.channel ? '\n\n' + T.ourChannel(api.channel) : '')); return { text: T.wait(willWrite()) }; }) },
    { icon: 'link', text: T.copyLink, hint: T.copyHint, run: gone(async () => { if (await tg.copy(door)) return { text: T.copied }; ui.link(door, () => share(back, done, first), async x => { const ok = await tg.copy(x); if (ok) went(); return ok; }); tg.back(ui.back); }) }] });
}
/** From a menu or the room: he steps aside. From the page of the new room (ready) everything stays as it is behind the picture. */
const shareFrom = (back, done) => paused(() => share(back, done))();

// ---------------------------------------------------------------- entering a room
/** This is the room now. */
function come(room) { S.room = room; S.owner = !!room.mine; S.near = S.act = null; walked = cold = 0; const kept = mem.get('kept'), begun = drafts.get(room.id) || (kept?.room === room.id ? kept.draft : null); /* kept: the room was full, he was told to come back */ S.draft = begun ? { ...begun, pos: [0, 0, 0], normal: [0, 1, 0] } : null; }
/** first: a new room of his own. then: what comes at once, instead of the page for guests. */
function enter(room, first = false, then = null) {
  come(room); const key = 'place.' + room.id, saved = mem.get(key), start = startPlace();
  if (S.owner) welcomeLetter(start); showLetters();
  const again = !first && saved?.pos?.length === 3 && !firstLetter(); /* the first letter hangs straight before the start */ if (!again || !player.resume(v.fromArray(saved.pos), saved.yaw || 0)) player.teleport(v.fromArray(start.pos), start.yaw || 0); camera.behind(player); placeHost(); avatar?.setConfig(avatarMod.cleanAvatar(S.me.avatar || given()));
  signsOf(); mem.set('visits', mem.get('visits', 0) + 1);
  if (then) return then(); if (!S.owner) return guestArrives();
  toRoom(); if (first) ui.say(T.yours, 4, { next: true }); if (S.room.full) setTimeout(() => { if (S.owner && S.mode === 'room') ui.say(T.myRoomFull, 9); }, 2500);
}
const roomName = () => T.roomTitle(S.room.owner.name);
function signsOf() { ui.hud({ title: roomName(), owner: S.owner, onMenu: menu, onLetters: lettersList, onPlaces: placesList, onAct: act, onHide: () => (wrote() ? goHome() : startHide()), onShare: () => shareFrom(toRoom) }); ui.set('count', hiddenCount()); }
/** Has he hidden a letter here already? Then the next step is his own room. */
const wrote = () => S.room.letters.some(l => l.mine);
/** An owner: the letters he has to find. A guest: those he can read here, his own and the open ones; how many others there are is not his to look for. */
const hiddenCount = () => S.owner ? unopened().length : S.room.letters.filter(l => l.mine || l.opened && l.open && l.text).length;
const cameByLetter = () => !S.owner && !!S.me.roomId && tab.get('via') === S.room.id;
function toRoom() { ui.hide(); mode('room'); if (!S.owner) ui.set('next', !wrote() ? 'hide' : S.me.roomId ? 'home' : 'own'); tg.back(cameByLetter() ? goHome : null); document.title = tabName(); }
const showLetters = () => letters.setLetters(S.room.letters.filter(l => !(l.local && l.opened)).map( // the first one, once read, is in the list only: open on its old place it would look like a new letter
  l => ({ id: l.id, pos: l.pos, normal: l.normal, color: l.color || COLORS[0], opened: l.opened || (!S.owner && !l.mine) })));

/** The first letter of every room: from the old toy on the tree. It lives only on this device and is not counted. */
function welcomeLetter(start) {
  const key = 'momiq.' + S.room.id; let m = mem.get(key); if (m?.gone) return;
  if (!m?.pos || !m.opened && m.v !== 2) { m = { opened: false, v: 2, at: m?.at || Date.now(), ...nearSpot(start) }; mem.set(key, m); }
  S.welcome = { id: 'momiq', local: true, key, color: '#c8963a', from: { id: 'momiq', name: T.momiq }, sign: T.momiq, text: T.welcome(S.me.name), open: false, ...m }; S.room.letters = [S.welcome, ...S.room.letters.filter(l => !l.local)];
}
/** A side of something 9..24 u from the start, straight before him if there is one. KNOWN: the answer for the place where every room begins; asking anew costs a slow phone a third of a second, because the first ray sorts the whole room. */
const KNOWN = { pos: [20, 0, 15], yaw: -2.214, is: () => ({ pos: [1.6251, 1.5, 1.2274], normal: [.74957, .19745, .63178] }) }; // measured with nearSpot itself, the same at every quality
function nearSpot(start) {
  if (start.yaw === KNOWN.yaw && start.pos.every((x, i) => x === KNOWN.pos[i])) return KNOWN.is();
  const from = v.fromArray(start.pos).add(v2.set(0, 1.5, 0)).clone(), d = V(); let best = null;
  for (const a of [0, 15, -15, 25, -25, 35, -35, 55, -55, 75, -75, 95, -95, 120, -120, 150, 180]) for (const y of [0, .06, -.05]) {
    const yaw = (start.yaw || 0) + a * Math.PI / 180, h = world.raycast(from, d.set(Math.sin(yaw), y, Math.cos(yaw)).normalize(), 24); if (!h || h.distance < 9) continue;
    const p = h.point, n = h.normal; if (Math.abs(n.y) < .3 && n.dot(d) < -.45 && p.y - start.pos[1] > .7 && p.y - start.pos[1] < 3.4) return { pos: p.toArray(), normal: n.toArray() }; best ||= { pos: p.toArray(), normal: n.toArray() };
  }
  return best || { pos: [start.pos[0] + 5, start.pos[1] + .05, start.pos[2] - 5], normal: [0, 1, 0] };
}
const inOwn = () => S.owner && S.room?.id === S.me.roomId;

// ---------------------------------------------------------------- the owner of the room, as a guest sees him
function placeHost() {
  if (host) { world.scene.remove(host.group); host.dispose(); host = null; } if (S.owner || !avatarMod) return;
  host = avatarMod.createAvatar(avatarMod.cleanAvatar(S.room.owner.avatar || avatarMod.defaultAvatar())); world.scene.add(host.group);
  const s = startPlace(), y = (s.yaw || 0) + .3; let d = 6.5; v.fromArray(s.pos).y += 1.2; v2.set(Math.sin(y), 0, Math.cos(y)); const h = world.raycast(v, v2, 9); if (h) d = Math.max(2.6, Math.min(d, h.distance - 1.2)); // never inside a gift
  host.group.position.fromArray(s.pos).addScaledVector(v2, d); v.copy(host.group.position).y += 3; const f = world.raycast(v, v2.set(0, -1, 0), 8); if (f) host.group.position.y = f.point.y;
  host.group.rotation.y = y + Math.PI; host.setState('idle', 0); host.next = S.t + .8;
}
function guestArrives() {
  if (short()) { ways = inside; mode('guest'); return writeHere(); } if (api.mode === 'server') { ways = inside; mode('guest'); return notHere(); }
  mode('guest'); v.fromArray(startPlace().pos); player.teleport(v, startPlace().yaw || 0); camera.behind(player);
  ui.guest({ title: S.room.owner.name, note: noteOf(S.room.note) || T.noteDefault, hint: S.room.canLeave !== false && T.guestHint, onHide: () => startHide(guestArrives), onWalk: toRoom }); if (host) { if (avatar) avatar.group.visible = false; portraitOf(host.group.position, host.group.rotation.y, 2.1, 0, .16); } tg.back(cameByLetter() ? goHome : null);
}

// ---------------------------------------------------------------- menus
const paused = f => (...a) => { ui.hush(); f(...a); mode('menu'); if (!cine.on) lens(0, screen.width < 640 ? -.44 : screen.width < screen.height * 1.5 ? -.41 : -.32, true); }; // he steps aside, out of the words
const menu = paused(() => {
  const m = T.menuItems, items = [[m.resume, toRoom]];
  if (S.owner) items.push([m.letters, lettersList, hiddenCount() || null], [m.guests, guestsList, S.room.guests.length || null], [m.share, () => shareFrom(menu)]);
  else items.push([m.hide, () => { toRoom(); startHide(); }], [m.letters, lettersList], [m.guests, guestsList, S.room.guests.length || null], [S.me.roomId ? m.home : m.make, goHome]);
  if (S.me.avatar && JSON.stringify(S.me.avatar) === JSON.stringify(mem.get('hero'))) items.push([T.dress, editMe]); /* the hero he was given: he may want another */ items.push([m.how, howTo], [m.settings, settingsList]); if (screen.full.can && (!screen.full.on || !screen.touch)) items.push([screen.full.on ? m.window : m.full, () => { screen.toggleFull(); toRoom(); }]); if (S.owner && api.mode === 'local') items.push([T.tryGuest, () => window.open(tryLink(), '_blank', 'noopener')]);
  ui.menu(roomName(), items, toRoom);
});
const tryLink = () => api.link(S.me.roomId) + '&as=guest' + (stubs ? '&stub=' + encodeURIComponent(stubs) : '');
let homing = null;
/** To his own room. The page he is on stays until that room is there. A new one shows its link first: it looks like the room he has just left, and without friends it stays empty. */
const goHome = () => { if (!named() && !S.me.roomId) return whoAreYou(goHome); homing ||= (async () => {
  const off = ui.wait(T.opening), first = !S.me.roomId;
  try {
    if (first) await settle(); const room = first ? await api.createRoom({ title: T.roomTitle(S.me.name), note: T.noteDefault }) : await api.getRoom(S.me.roomId); if (first && !S.me.lang) speakTo(lang); S.me.roomId = room.id; history.replaceState(history.state, '', address());
    if (!first) return ways.mine(room, false); come(room); ui.hush(); ui.teach('', ''); /* nothing of the other room stays over this page */ mode('guest'); tg.haptic('success'); share(() => ways.mine(S.room, true), null, true); tg.back(ui.back);
  } catch (e) { if (e?.code === 'no_room') return startAnew(); /* my link was changed on another device */ if (S.room && !ui.open) toRoom(); if (e?.code === 'name_empty') { S.me.name = ''; homing = null; whoAreYou(goHome); } /* the server sees no name in it */ say(e); } finally { off(); homing = null; }
})(); };

// ---------------------------------------------------------------- somebody from a link: write, send, done
/** The first page of a guest is the letter itself, and the server hides it (spots.json). Not where he may not write, and not without a server. */
const short = () => api.mode === 'server' && S.room.canLeave !== false;
/** Where these pages lead: into the room that is there already. While it is not, boot() has its own: they end its waiting. */
const inside = { ready() {}, walk: () => toRoom(), self: () => { toRoom(); startHide(); }, mine: (room, first) => { ui.hide(); enter(room, first); } }; let ways = inside;
const named = () => [S.me.name, tg.user?.name].find(isName) || '';
/** Nobody asks a guest to dress a hero: he gets one, always the same, until he dresses one himself. */
function given() { let a = mem.get('hero'); if (!a && avatarMod) mem.set('hero', a = { ...avatarMod.randomAvatar(), kind: 'bobo' }); return a; }
/** Others are going to see him: from now on the server knows his name and his hero. */
async function settle() { if (S.me.avatar && S.me.name && api.me?.name === S.me.name) return; /* a corrected name goes too */ avatarMod ||= await load('avatar').catch(warn); itIsMe(await api.saveAvatar(named(), S.me.avatar || given(), lang)); }
/** What the server says about me. On a bad line it may come late, after I have got a room or allowed the bot to write: those two stay. */
const itIsMe = me => { S.me = { ...S.me, ...me, roomId: me.roomId || S.me.roomId, canWrite: me.canWrite || S.me.canWrite }; };
const figureOf = async a => { avatarMod ||= await load('avatar'); return avatarMod.avatarHush(a || avatarMod.defaultAvatar(), 480); };
function writeHere(more = false) {
  const host = S.room.owner; if (!more && wrote() && !S.draft?.text?.trim()) return written(); if (noMore()) return noPlace();
  S.draft ||= { text: '', sign: named(), color: COLORS[Math.random() * COLORS.length | 0], open: false, pos: [0, 0, 0], normal: [0, 1, 0] };
  const back = more || wrote() ? () => written() : null, note = noteOf(S.room.note); // from one more letter he can go back to his way home
  ui.brief(S.draft, { host, note: !note || note === T.noteDefault ? T.noteBrief : note, onBack: back, name: named(), account: account(), via: cameByLetter(), figure: figureOf(host.avatar), onText: keepDraft, onSend: post, onStep: f => (wayBack = () => tg.back(f || back || homeward()))(), onLang: l => { speakTo(l); writeHere(more); }, onSelf: () => { if (S.draft.text.trim()) return ways.self(); S.draft = null; ways.walk(); } });
}
let wayBack = () => {}; // Telegram's back button on that page: out of the name field, to the page before, or home
/** Telegram's own back button on these pages: home, for him who came by a letter in his room. */
const homeward = () => cameByLetter() ? goHome : null;
/** The room is for Telegram's guests only, and he is in a browser: his first page is the way there. */
function notHere() { ui.telegram({ host: S.room.owner, link: inTelegram(), first: true }, () => ways.walk()); tg.back(world ? ui.back : homeward()); /* before the room is loaded, back leaves the page */ }
async function post(anon, name) {
  const d = S.draft, room = S.room.id; tg.back(null); /* while the letter is on its way nobody is taken elsewhere */ d.anon = anon; d.sign = anon ? '' : name; d.open = false; d.text = d.text.trim();
  const { l, changed } = await deliver(d).catch(e => { if (S.room.id !== room) return {}; if (isFull(e)) { noPlace(); return {}; } if (e?.code !== 'only_telegram') { wayBack(); throw e; } S.room.canLeave = false; notHere(); return {}; }); if (!l) return;
  if (S.room.id !== room) { drafts.delete(room); keepDraft(); return say(T.sentTitle); } // by the envelope at the top he has gone home meanwhile: it is no letter of this room
  if (!anon) S.me.name = name; /* not before it has gone: he may correct it, or send without it after all */ if (!S.me.lang) speakTo(lang); mine(l); keepDraft(); if (!anon) settle().catch(() => {}); tg.haptic('success'); written(l, changed); ways.ready(); if (!askedOnce) setTimeout(mayWrite, 1600); // the owner may answer him
}
/** No place for one more letter, in the room or of his: said before he writes, and the way to his own room stands under it. */
const noMore = () => !S.owner && (S.room.full || S.room.letters.filter(l => l.mine).length >= 10);
const isFull = e => !S.owner && (e?.code === 'room_full' || e?.code === 'guest_full') && (S.room.full = e.code === 'room_full', true);
function noPlace() {
  const text = S.draft?.text?.trim() || ''; if (text && S.room.full) { keepDraft(); mem.set('kept', { room: S.room.id, draft: drafts.get(S.room.id) }); } // what he has written stays on this device until there is place
  ui.hush(); mode('guest'); ui.written({ title: S.room.full ? T.roomFull : T.guestFull, text: S.room.full ? text ? T.fullKept : T.fullText : '', answer: text, figure: figureOf(S.room.owner.avatar), why: S.me.roomId ? '' : T.ownWhy, ownText: S.me.roomId ? T.menuItems.home : T.openOwn, onOwn: goHome, onWalk: () => ways.walk() }); tg.back(homeward());
}
/** How his letter in this room stands (just: he has sent it this moment), and the way to his own. */
function written(just = null, changed = false) {
  const l = just || S.room.letters.filter(x => x.mine).sort((a, b) => (b.reply?.at || 0) - (a.reply?.at || 0) || b.at - a.at)[0], host = S.room.owner.name;
  ui.written({ title: just ? T.sentTitle : l.reply ? T.newsReply(host) : l.opened ? T.newsOpened(host) : T.waitsTitle, text: changed ? T.sentBefore(!!l.anon, true) : l.opened ? '' : (l.anon ? T.sentAnon : T.sentText)(host, willWrite()), answer: l.reply?.text || '', figure: figureOf(S.room.owner.avatar),
    why: S.me.roomId ? '' : T.ownWhy, ownText: S.me.roomId ? T.menuItems.home : T.openOwn, onOwn: goHome, onAgain: noMore() ? null : () => writeHere(true), onWalk: () => ways.walk() }); tg.back(homeward());
}
/** A browser knows no name, and his friends will see it over his room. */
function whoAreYou(next) { const was = ui.open; ui.who({ text: T.whoText + (wrote() ? ' ' + T.whoNotSent : ''), doneText: T.openOwn, onDone: name => { S.me.name = name; next(); }, back: () => (was === 'written' || ways !== inside /* no room to go to yet */ ? wrote() ? written() : noPlace() : toRoom()) }); tg.back(ui.back); }
/** The three pictures once more; and the hand shows the walking again. */
const howTo = paused(() => ui.how(S.owner ? T.storyOwner : T.storyGuest(S.room.owner.name), () => { can.walk = 0; walked = 0; toRoom(); }));
const placesList = paused(() => learned('places') || ui.places((world.places || []).map(p => ({ ...p, name: T.placeNames[p.id] || p.name })), p => { toRoom(); jump(p); }, toRoom));
const guestsList = paused(() => ui.guests(S.room.guests, S.owner, menu, fill(() => guestsList()), S.room.nameless, tg.chat));
const fill = back => S.owner ? [T.share, () => shareFrom(back)] : [T.hide, () => { toRoom(); startHide(); }]; // the button of an empty list
const lettersList = paused(() => {
  const all = S.room.letters.slice().sort((a, b) => (b.at || 0) - (a.at || 0)).map(l => ({ l, who: person(l), at: l.at }));
  const found = S.owner ? all.filter(x => x.l.opened) : all.filter(x => x.l.opened && x.l.text && x.l.open), hidden = all.filter(x => !found.includes(x)); // a guest's own private letter is never among the open ones
  ui.letters({ found, hidden, guest: !S.owner, onRead: x => read(x.l, lettersList), act: fill(() => lettersList()), canBlock: x => canBlock(x.l),
    onDelete: async x => { const said = await removeLetter(x.l); lettersList(); say(said); }, onBlock: async x => { const said = await block(x.l); lettersList(); say(said); } }, menu);
});
const settingsList = paused(() => ui.settings({ quality: world.quality || settings.quality, camSpeed: settings.camSpeed, notify: tg.inside || !('Notification' in window) || api.mode === 'local' ? null : Notification.permission === 'granted' ? 'on' : Notification.permission === 'denied' ? 'no' : 'ask' }, {
  quality: x => { settings.quality = x; saveSettings(); world.setQuality(x); people?.setQuality?.(x); }, camSpeed: x => { settings.camSpeed = x; saveSettings(); }, lang: l => { if (l === lang) return; speakTo(l); if (inOwn()) welcomeLetter(startPlace()); signsOf(); settingsList(); },
  notify: async () => await Notification.requestPermission() === 'granted', edit: editMe,
  owner: S.owner && { onlyTelegram: api.telegram || S.room.onlyTelegram ? !!S.room.onlyTelegram : null, setOnlyTelegram, newLink, share: () => shareFrom(() => settingsList()), clean },
  known: api.mode !== 'local', hasRoom: !!S.me.roomId, forget: async () => { await api.forgetMe(); S.draft = null; drafts.clear(); mem.set('kept', null); startAnew(); await new Promise(() => {}); /* until the page is new */ },
}, menu));
function jump(p) { ui.veil(() => { player.teleport(v.fromArray(p.pos), p.yaw || 0); camera.behind(player); }); }

// ---------------------------------------------------------------- the owner's controls, and taking back one's own letter
/** Letters leave the list, the room and the counter. */
function without(which) {
  const gone = S.room.letters.filter(which); S.room.letters = S.room.letters.filter(l => !gone.includes(l)); for (const l of gone) letters.remove(l.id); S.room.hidden = Math.max(0, (S.room.hidden || 0) - gone.filter(l => !l.opened && !l.local).length);
  if (S.owner) S.room.guests = S.room.guests.filter(g => S.room.letters.some(l => !l.anon && l.from?.id === g.id)); const n = S.room.letters.filter(l => l.anon && (S.owner || (l.opened && l.open))); S.room.nameless = n.length ? { letters: n.length, at: S.owner ? Math.max(...n.map(l => l.at)) : null } : null; ui.set('count', hiddenCount());
}
const canBlock = l => S.owner && !l.local && !l.mine && (!!l.anon || !!l.from?.id);
/** Whoever wrote it, until it is found. */
const canTake = l => !!l.mine && !l.opened;
/** no_room in my own room: its link was changed on another device. The page begins anew with the present one (refresh). */
const moved = e => { if (e?.code === 'no_room' && inOwn()) refresh(); throw e; };
/** The owner deletes any letter, read or not; a guest takes his own back until it is found. -> what to say */
async function removeLetter(l) {
  if (l.local) mem.set(l.key, { gone: true });
  else try { await api.deleteLetter(S.room.id, l.id); } catch (e) { // gone already, or found a moment ago?
    if (e?.code !== 'no_letter' && e?.code !== 'not_owner') moved(e); const why = await refresh(), x = S.room.letters.find(x => x.id === l.id); if (x) return why && !x.opened ? plainly(why) : T.foundFirst; // the room may be closed to him: then nobody knows whether it was found
  }
  without(x => x.id === l.id); return S.owner && !canTake(l) ? T.deleted : T.takenBack;
}
/** The writer of a letter without a name is blocked by that letter: the server knows him, the owner does not learn who he was. Which other letters went with him only the server can say. */
async function block(l) {
  await api.blockGuest(S.room.id, l.anon ? { letterId: l.id } : l.from.id, { removeLetters: true }).catch(moved);
  if (l.anon) { without(x => x.id === l.id); await refresh(); return T.blockedAnon; } without(x => !x.anon && x.from?.id === l.from.id); return T.blocked(person(l).name);
}
async function setOnlyTelegram(on) { const r = await api.createRoom({ title: S.room.title, note: S.room.note, onlyTelegram: on }); return S.room.onlyTelegram = r.onlyTelegram; }
async function clean() { const { removed } = await api.cleanRoom(S.room.id).catch(moved); await refresh(); return T.cleaned(removed); }
/** The room gets a new number; whatever is remembered under the old one goes with it. */
async function newLink() {
  const old = S.room.id; let r = null;
  try { r = await api.newLink(old); } catch (e) { // the answer may have been lost on its way: asking for my room tells its present number
    if (/^(offline|busy|server)$/.test(e?.code)) r = await api.createRoom({ title: S.room.title, note: S.room.note }).catch(() => null); if (!r || r.id === old) moved(e);
  }
  for (const k of ['place.', 'momiq.']) { const x = mem.get(k + old); if (x) mem.set(k + r.id, x); try { localStorage.removeItem('xona.' + k + old); } catch { /* no storage */ } }
  if (linked() === old) forgetLink(); S.me.roomId = r.id; take(r); return T.newLinkDone;
}
/** Only guests from Telegram may hide letters here, and this one came with a browser: a kind word and the way in. */
const inTelegram = () => { const url = api.link(S.room.id); return /^https:\/\/t\.me\//.test(url) ? url : null; };
const telegramOnly = paused(() => { refresh().then(() => { if (S.room.canLeave && ui.open === 'telegram') { toRoom(); startHide(); } }); /* open for everybody again? */ ui.telegram({ host: S.room.owner, link: inTelegram() }, toRoom); });

// ---------------------------------------------------------------- finding and reading
async function act() { if (free() && S.act) { const l = S.room.letters.find(x => x.id === S.act.id); if (l) await openLetter(l); } }
async function openLetter(l) {
  if (!S.owner || l.opened) return read(l, toRoom); if (S.mode !== 'room') return;
  mode('letter'); ui.hush(); avatar?.emote('find'); tg.haptic('success');
  try {
    const [full] = await Promise.all([l.local ? l : api.openLetter(S.room.id, l.id), letters.reveal(l.id)]); Object.assign(l, { sign: full.sign, text: full.text, opened: true, reply: full.reply, home: full.home });
    const again = S.room.letters.find(x => x.id === l.id); if (again && again !== l) Object.assign(again, { sign: l.sign, text: l.text, opened: true, reply: l.reply, home: l.home }); // news came while it was opening, and the list was read anew
    if (l.local) mem.set(l.key, { pos: l.pos, normal: l.normal, at: l.at, opened: true }); else S.room.hidden = Math.max(0, (S.room.hidden || 1) - 1);
    ui.set('count', hiddenCount()); ui.newsLeft(unopened().filter(x => !x.local).length); if (l.local && !S.room.letters.some(x => !x.local)) return read(l, () => ready(), T.invite); /* now he has played it himself: now he calls the others */ read(l, gone => { showLetters(); toRoom(); if (gone !== true && !unopened().length) say(T.allFound); });
  } catch (e) { toRoom(); say(e); refresh(); }
}
function read(l, next, nextText = next === lettersList ? T.back : null) {
  const more = S.owner && unopened().length > 0; if (avatar) avatar.group.visible = false; // or his back stands behind the buttons
  ui.letter({ who: person(l), at: l.at, text: l.text || '', sign: l.anon ? '' : l.sign, anon: !!l.anon, answer: l.reply && { ...l.reply, sent: S.owner, by: S.owner ? T.replyTitle : T.replyOf(S.room.owner.name) } }, {
    onAccount: tg.chat, more, canManage: S.owner && !canTake(l) && nextText !== T.invite, canTake: canTake(l), onNext: next, nextText, onReply: canReply(l) ? () => reply(l, next) : null, onShow: canShow(l) ? () => showLetter(l, () => read(l, next, nextText)) : null, peek: () => sleep(600).then(() => { const c = cardOf(l); return c.story().then(() => c.url); }), /* first the letter unfolds */ onVisit: S.owner && l.home ? still => visitWriter(l, still) : null,
    onDelete: async () => { const said = await removeLetter(l); next(true); say(said); },
    onBlock: canBlock(l) ? async () => { const said = await block(l); next(true); say(said); } : null,
  }); S.mode = 'letter'; tg.back(next);
}
/** From a letter with a name to the room of whoever wrote it, there to hide one in return. The address goes along, so that a reload stays there. */
async function visitWriter(l, still) { // still(): he has not gone on meanwhile, on a slow line he may; then nothing happens
  try { const room = await api.getRoom(l.home); if (!still()) return; const q = new URLSearchParams(location.search); q.set('room', room.id); tg.haptic('success'); ui.hide(); tab.set('via', room.id); history.replaceState(history.state, '', location.pathname + '?' + q); enter(room); document.title = tabName(); }
  catch (e) { const shut = e?.code === 'no_room' || e?.code === 'blocked'; return { shut, text: shut ? T.visitShut : plainly(e) }; } // said beside the letter: sentences over the picture wait until it is closed
}
/** To show a letter to others: whoever has found it, and whoever wrote it once it is found (earlier he would give away what is hidden), but not without his name: showing it would tell. */
const canShow = l => !l.local && !!l.text && !!l.opened && (S.owner ? !l.mine : !!l.mine && !l.anon);
let lastCard = null; // the pictures made last, so that they are not made twice: { key, story, post(), url }
function cardFrom(key, make) { // make(kind): the picture as a blob
  if (lastCard?.key === key) return lastCard; if (lastCard?.url) URL.revokeObjectURL(lastCard.url);
  const draw = async kind => new File([await make(kind)], 'momiq.jpg', { type: 'image/jpeg' });
  const c = lastCard = { key, url: '', story: () => c.tall ||= draw('story').then(f => { c.url = URL.createObjectURL(f); if (lastCard !== c) sleep(6e4).then(() => URL.revokeObjectURL(c.url)); return f; }).catch(e => { c.tall = null; throw e; }), post: () => c.wide ||= draw('post').catch(e => { c.wide = null; throw e; }) }; return c; // what could not be drawn is drawn anew when it is asked for again
}
const letterOf = name => ([...name.trim()][0] || '').toUpperCase(), gameAt = () => api.bot ? 't.me/' + api.bot : location.host;
function cardOf(l) {
  const who = l.anon ? { name: T.anon, avatar: null } : person(l), d = new Date(l.at), two = n => String(n).padStart(2, '0'); // of a letter without a name nothing is said
  const words = { text: l.text, who: who.name, mark: l.anon ? '?' : letterOf(who.name), sub: `${two(d.getDate())}.${two(d.getMonth() + 1)}.${d.getFullYear()}`, sign: l.anon || !l.sign || l.sign.trim() === who.name.trim() ? '' : l.sign, title: S.owner ? T.cardFound : T.cardMine, call: T.cardCall, link: gameAt() };
  return cardFrom([l.id, lang, l.anon, JSON.stringify(S.me.avatar)].join(' '), async kind => { const [{ drawCard }, figure, face] = await Promise.all([import('./card.js'), avatarMod.avatarJoy(S.me.avatar).catch(() => null), who.avatar ? avatarMod.avatarThumb(who.avatar, 128).catch(() => null) : null]); return drawCard(kind, { ...words, figure, face }); });
}
/** The invitation asks one question: what they could never tell him to his face, or another one when he turns to it. */
let turned = null; /* also where nothing can be stored */ const hook = () => ((turned ?? mem.get('hook', 0)) >>> 0) % T.hooks.length, inviteCard = () => { const i = hook(); return cardFrom(['invite', i, S.me.name, lang, JSON.stringify(S.me.avatar)].join(' '), async () => {
  const [{ drawInvite }, figure] = await Promise.all([import('./invite.js'), (avatarMod ? Promise.resolve(avatarMod) : load('avatar')).then(m => (avatarMod = m).avatarHush(S.me.avatar, 1280)).catch(() => null)]); return drawInvite({ hook: T.hooks[i], text: T.inviteText, call: T.inviteCall, link: gameAt(), who: S.me.name, mark: letterOf(S.me.name), figure, lang, seed: i }); }); };
/** The ways of a picture out of here. Nothing leaves this device before he presses one of them, and then only to himself: where it is shown he decides in Telegram or Instagram.
    card(): the picture as it is now (cardFrom); send(kind, file): to our server; link: what he puts on the story; shown: the same to read, when it could not be copied. */
function waysOut(card, { send, link, shown }) {
  const own = tg.inside && api.mode === 'server', withLink = ok => ok ? T.linkCopied : T.addLink(shown), chat = [T.openBot, () => tg.chat(api.bot)], inChat = text => ({ text, button: chat }), within = (p, s) => Promise.race([p, sleep(s * 1000).then(() => 'late')]);
  let page = null; const left = () => !page?.isConnected || page.inert; // he has gone back meanwhile: no window opens over another page
  /** Android's Telegram does nothing, and says nothing, when it is asked more than ten seconds after the last touch. After a slow line the picture waits for one more tap. */
  const soon = (prepare, hand) => { let kept = null; const go = async since => { // since: the tap, when something else was waited for before
    const t = since || performance.now(), c = card(), x = kept && kept.c === c && t - kept.at < 6e5 ? await Promise.resolve(kept.x).catch(() => prepare()) : (kept?.stop?.abort(), await prepare()); kept = null; if (left()) return null; if (performance.now() - t > 7000) { kept = { x, c, at: performance.now() }; return { text: T.showReady, again: T.showNow }; } return hand(x); };
    go.ahead = () => { if (kept) { if (kept.c === card()) return; kept.stop?.abort(); /* another question: nobody wants the former picture any more, and it holds up the line */ kept = null; } const stop = new AbortController(), k = kept = { c: card(), at: performance.now(), x: null, stop }; k.x = prepare(stop.signal); k.x.catch(() => { if (kept === k) kept = null; }); }; return go; };
  /** The bot may not write to him yet: Telegram asks him, and it goes on. */
  const allowed = f => async () => { try { return await f(); } catch (e) { if (e?.code !== 'no_chat' || left()) throw e; if (tg.canAsk && await tg.askToWrite()) { S.me.canWrite = true; if (left()) return null; return await f(); } throw e; } };
  const told = f => async () => { try { return await f(); } catch (e) { if (e?.code === 'too_fast' && e.retry > 20) return { text: T.showLater(Math.ceil(e.retry / 60)), bad: true }; if (e?.code === 'no_chat') return { ...inChat(plainly(e)), bad: true }; throw e; } };
  const intoChat = async () => { if (left()) return null; await allowed(async () => send('story', await card().story()))(); return inChat(T.storyInChat); };
  let copied = null; // whether the link is in his clipboard: a promise, because nobody may wait for it before the picture is handed over
  const save = soon(async () => new URL((await send('file', await card().story())).url, location.origin).href, async url => { const how = await within(tg.save(url, 'momiq.jpg'), 90); return how === true ? { text: T.storySaved + ' ' + withLink(await copied) } : how ? null : intoChat(); });
  const toBot = [T.toBot, told(intoChat)], leave = soon(async signal => (await send('file', await card().story(), signal)).url.match(/([\w-]{32})\.jpg$/)[1], async id => tg.leave(new URL(`story.html#c=${id}&l=${lang}${S.me.roomId ? '&r=' + S.me.roomId : ''}`, location.href).href) ? { text: T.storyOpened, button: toBot } : save());
  const story = async () => {
    const at = performance.now(); copied = tg.copy(link).catch(() => false); const c = card(), f = await c.story(), waited = performance.now() - at; if (left()) return null; if (!(own && tg.canLeave) && tg.canPass(f)) { const how = await within(tg.pass(f), 60); if (how) return how === true ? { text: withLink(await copied) } : null; if (waited > 1000) return { text: T.showReady, again: T.showNow }; /* the tap was too old by then: the next one hands it over at once */ } // the link goes along: he puts it on the story himself. An old iPhone may never answer
    if (own) return tg.canLeave ? leave(at) : tg.canSave ? save() : intoChat(); const a = document.createElement('a'); a.href = c.url; a.download = 'momiq.jpg'; a.click(); return { text: T.storySaved + ' ' + withLink(await copied) };
  };
  const sheet = own && tg.canLeave || tg.canPass(new File([new Uint8Array(9)], 'momiq.jpg', { type: 'image/jpeg' })); // whether a list with Instagram will come
  return { own, soon, allowed, told, within, inChat, story: { icon: 'insta', text: 'Instagram story', hint: sheet ? T.storyHint : T.storyReady, run: told(story) }, show: ({ early, ...o }) => { page = ui.showCard({ picture: () => { const c = card(); return c.story().then(() => { if (early && own && tg.canLeave) setTimeout(() => { if (c === card() && !left() && !document.hidden) leave.ahead(); }, 400); return c.url; }); }, ...o }); } }; // early: his own invitation, which says nothing of anybody else, lies ready on our server before he presses: Instagram's page then opens at the tap, not after the upload
}
/** The picture of a letter, large, and its ways out. */
function showLetter(l, back) {
  const c = cardOf(l), room = S.room.id, send = (kind, file) => api.sendCard(room, l.id, kind, file).catch(moved), o = waysOut(() => c, { send, link: api.door(S.me.roomId, lang), shown: gameAt() });
  const post = o.soon(o.allowed(async () => send('post', await c.post())), async got => { const how = got.id && tg.canSend ? await o.within(tg.send(got.id), 90) : false; return how === true ? { text: S.me.roomId ? T.postSent : T.postSentBot } : o.inChat(T.postInChat); });
  o.show({ ways: [o.story, ...(o.own ? [{ icon: 'plane', text: T.toChannel, hint: T.channelHint, note: T.showSafe, run: o.told(post) }] : [])], back }); S.mode = 'letter'; tg.back(ui.back); if (o.own) c.story().then(c.post).catch(() => {});
}
const canReply = l => S.owner && !!l.opened && !l.local && !l.mine && !l.reply, answers = new Map(tab.get('answers') || []); // answers: { text } he has begun to write, by letter, until it has gone; it outlives a reload
function reply(l, next) {
  const d = answers.get(l.id) || { text: '' }, room = S.room.id, put = r => { for (const x of [l, ...S.room.letters]) if (x.id === l.id) x.reply = r; answers.delete(l.id); keepDraft(); }; answers.set(l.id, d);
  ui.reply({ who: person(l), text: l.text || '' }, d, { back: () => read(l, next), onSend: async () => {
    const got = await api.replyLetter(room, l.id, d.text.trim()).catch(async e => { if (e?.code === 'replied') { const r = (await api.getRoom(room)).letters.find(x => x.id === l.id)?.reply; if (r) put(r); } if (e?.code === 'no_room') { keepDraft(); return moved(e); } throw e; }); // answered on another device: he is told, and reads that one when he goes back
    put(got.reply); tg.haptic('success'); read(l, next);
  } }); S.mode = 'letter'; tg.back(ui.back);
}
/** So that the bot may tell him about new letters and answers. Telegram itself asks him; for the sake of answers once a visit. */
let askedOnce = false, refused = false; const mayWrite = () => { if (!tg.inside || S.me.canWrite) return; askedOnce = true; tg.askToWrite().then(ok => { if (ok) S.me.canWrite = true; else { refused = true; unsay(); } }); };
/** He has said no: a page that has just promised the bot's message says what is true now. */
function unsay() { const now = new Map([[T.wait(true), T.wait(false)], ...(S.room ? [T.sentText, T.sentAnon].map(f => [f(S.room.owner.name, true), f(S.room.owner.name, false)]) : [])]); for (const p of document.querySelectorAll('.screen p')) if (now.has(p.textContent)) p.textContent = now.get(p.textContent); }
const willWrite = () => tg.inside && api.mode !== 'local' && !!(S.me.canWrite || tg.canAsk && !refused); // only what is true is promised
async function refresh() { const { id } = S.room; try { const r = await api.getRoom(id); if (r.id !== S.room.id) return; take(r); } catch (e) { if (e?.code === 'no_room' && inOwn() && S.room.id === id) startAnew(); /* my link was changed on another device; anything else: next time */ return e; } }
function take(r) { for (const l of r.letters) l.reply ||= S.room.letters.find(x => x.id === l.id)?.reply; /* asked for before his answer had arrived */ S.room = r; if (inOwn()) welcomeLetter(startPlace()); showLetters(); ui.set('count', hiddenCount()); }

// ---------------------------------------------------------------- hiding a letter
/** First the words, then the place: as in life, and as in the pictures at the beginning. from: where "back" leads. */
function startHide(from = toRoom) {
  if (S.room.canLeave === false) return telegramOnly(); if (noMore()) { noPlace(); if (S.room.full) refresh().then(() => { if (!noMore() && ui.open === 'written') startHide(from); }); /* place again? */ return; } S.from = from;
  S.draft ||= { text: '', sign: S.me.name, color: COLORS[0], open: false, pos: [0, 0, 0], normal: [0, 1, 0] }; write();
}
function aim() { S.aimSince = performance.now(); S.draft.placed = false; S.reach = null; if (S.held) S.held = 'again'; letters.ghost(null); ui.hush(); mode('aim'); follow(); if (avatar) avatar.group.visible = true; tellAim = ui.aim({ onBack: () => write() }); tg.back(ui.back); }
/** The letter is in his hand exactly while he is hiding one, on paper of the chosen colour. Asked in every picture, does something only when that changes. */
function inHand() {
  if (!avatar?.hold) return; const color = S.draft && (S.mode === 'aim' || S.mode === 'write' || S.mode === 'confirm') ? S.draft.color : null;
  if (color) { if (S.held !== color) { S.held = color; avatar.hold(letters.inHand(color), { eye: world.camera.position, reach: S.reach }); } } else if (S.held && S.mode !== 'plant') { S.held = null; avatar.hold(null); }
}
// The place he touches; when nothing can lie there, a finger's breadth beside it (x, y in half pictures), rather below than above.
const BESIDE = [[0, 0], [0, -.1], [.07, 0], [-.07, 0], [0, .1], [.07, -.1], [-.07, -.1]], here = [0, 0, 0], there = [0, 0, 0]; let tooFar = false;
function aimAt(x, y) { // -> true when there is a surface within reach that neither he nor the letter in his hand nor the bow of a present hides
  ray.setFromCamera(ndc.set(x, y), world.camera); let h = world.raycast(ray.ray.origin, ray.ray.direction, HIDE + 14); const soft = world.tree?.group?.userData.hang?.castWood?.(ray.ray.origin, ray.ray.direction, h ? h.distance : HIDE + 14); h = soft ?? h; tooFar = !h || chest.copy(player.pos).setY(player.pos.y + .9).distanceTo(h.point) > (soft || h.rest ? AIM : HIDE); // the soft boughs too, the wood of them
  if (tooFar || inTheWay(ray.ray.origin, h.point, player.pos, avatar?.holding) || behindBow(world, ray.ray.origin, ray.ray.direction, h.distance)) return false; (h.rest ?? h.point).toArray(S.draft.pos); if (h.gone) { S.draft.pos[0] -= h.gone.x; S.draft.pos[1] -= h.gone.y; S.draft.pos[2] -= h.gone.z; } /* the place it has when its branch is at rest: that is what everybody gets */ (h.side ?? h.normal).toArray(S.draft.normal); return !!h.rest || !!soft || lies(world, player, h.point.toArray(here), h.normal.toArray(there)); // on a toy and among needles it hangs on the thing; everywhere else it must lie, and that is asked where the thing is NOW
}
/** What the owner of the room will see of somebody who writes with his name: his Telegram account goes along (as the server takes it from Telegram's own signature). */
const account = () => api.telegram && tg.inside && tg.user ? { name: tg.user.full, username: tg.user.username } : null;
function write() { const d = S.draft; mode('write'); if (!d.placed) follow(); ui.write(d, { choose: !S.owner, account: account(), via: cameByLetter(), onNext: () => (d.placed ? confirm() : aim()), back: () => { if (d.placed && d.text.trim()) return confirm(); letters.ghost(null); if (!d.text.trim()) S.draft = null; /* what he wrote waits for him */ S.from(); } }); tg.back(ui.back); }
function confirm() {
  player.toys?.quiet(player); /* (behind the sheet of paper) the picture shows the toy as it hangs at rest */
  const d = S.draft; d.text = d.text.trim(); d.placed = true; mode('confirm'); letters.ghost(d.pos, d.normal, d.color); ui.confirm({ onYes: send, onEdit: write, onPlace: aim, back: aim }); tg.back(ui.back); question();
}
/** The picture for the question: he beside the place, the letter in his stretched hand, both seen from the side (hiding.js). Only the figure moves; the player goes there when he says yes. */
function question() {
  const d = S.draft, H = screen.height, title = document.querySelector('.s-confirm h2'); if (!title) return; camera.fit?.(); const place = letters.now(d.pos, V()); S.reach = place.clone().addScaledVector(v2.fromArray(d.normal).normalize(), .28); // the letter stays before the place, not in it
  const p = picture({ world, solids: player.solids, place, normal: V().fromArray(d.normal).normalize(), player, eye: world.camera.position, fov: world.camera.fov, aspect: screen.width / H, free: { top: screen.insets.top / H + .02, bottom: (screen.rect(title).top - 8) / H }, others: host ? [host.group.position] : [] });
  S.stand = p.hold || (p.stand ? { pos: p.stand, yaw: p.yaw } : player.grounded ? { pos: player.pos, yaw: p.yaw } : null); S.held = 'again'; if (avatar) avatar.group.visible = p.seen; look(p.from, p.at, { up: p.up });
}
/** To the server. place: where he has hidden it himself; without it the game finds one. */
async function deliver(d, place) {
  const now = JSON.stringify([d.text, !!d.anon, !!d.open, d.color, place ? d.pos : 0]); if (!d.cid) { d.cid = [...crypto.getRandomValues(new Uint8Array(12))].map(b => b.toString(16).padStart(2, '0')).join(''); d.first = now; keepDraft(); } // its number stays with it: when the answer was lost and he sends once more, perhaps changed, it must not become two letters, one of them with his name
  const l = await api.leaveLetter(S.room.id, { cid: d.cid, ...place, color: d.color, sign: d.anon ? '' : d.sign.trim() || S.me.name, text: d.text, open: d.open, anon: S.owner ? undefined : !!d.anon }); return { l, changed: l.again && d.first !== now };
}
/** It is in the room now, and his. */
function mine(l) { S.draft = null; const i = S.room.letters.findIndex(x => x.id === l.id), x = { from: { id: S.me.id, name: S.me.name, avatar: S.me.avatar }, ...l, mine: true }; if (i < 0) { S.room.letters.push(x); S.room.hidden = (S.room.hidden || 0) + 1; } else { S.room.letters[i] = x; letters?.remove(l.id); } /* it had arrived before */ }
async function send() {
  const d = S.draft, { l, changed, full } = await deliver(d, { pos: d.pos, normal: d.normal }).catch(e => { if (isFull(e)) return { full: true }; if (e?.code !== 'only_telegram') throw e; return {}; }); // the owner has just closed the room for browsers
  if (full) { letters.ghost(null); follow(); return noPlace(); } if (!l) { S.room.canLeave = false; letters.ghost(null); follow(); return telegramOnly(); }
  if (!l.anon && !S.owner) settle().catch(() => {}); if (l.again) Object.assign(d, { pos: l.pos, normal: l.normal, color: l.color });
  const thing = avatar?.holding, stand = S.stand, place = letters.now(d.pos, V()); mine(l); ui.set('count', hiddenCount()); letters.ghost(null); ui.hide(); S.mode = 'plant'; tg.back(null); lens(0, 0, true); tg.haptic('success'); // the camera stays: one sees how the letter leaves his hand, how he pats the place, and then his face with a mitten at his lips
  if (stand) { if (stand.state) cling(player, stand); else player.teleport(stand.pos, stand.yaw); S.stand = null; } const home = player.yaw, flight = letters.plant({ id: l.id, pos: d.pos, normal: d.normal, color: d.color, opened: false }, thing || chest.copy(player.pos).setY(player.pos.y + 1.1)); avatar?.hold?.(null, { reach: place }); await flight;
  avatar?.hold?.(null, { reach: place, pat: true }); S.held = null; await new Promise(r => setTimeout(r, 820)); mode('sent'); const own = !!S.me.roomId, stay = () => { player.yaw = home; camera.behind(player); toRoom(); };
  ui.sent({ text: changed ? T.sentBefore(!!l.anon) : S.owner || api.mode === 'local' ? T.sentLocal : (l.anon ? T.sentAnon : T.sentText)(S.room.owner.name, willWrite()), note: localNote(), ownText: own ? T.menuItems.home : T.openOwn, onOwn: goHome, onAgain: () => { stay(); startHide(); }, onStay: stay }); tg.back(stay); faceMe(); if (!S.owner && !askedOnce) setTimeout(mayWrite, 1600); // the owner may answer him
}
/** He turns round to the player, the camera comes before his face. */
function faceMe() {
  if (!player.grounded) return lens(0, -.24, true); // he is holding on to something: both hands are needed, the picture stays
  const c = world.camera.position, f = facing(world, player.solids, player.pos, Math.atan2(c.x - player.pos.x, c.z - player.pos.z), 5); S.face = f.yaw; avatar?.emote('hush'); portraitOf(player.pos, f.yaw, 2.3, 1.1, .2);
  const d = cine.pos.distanceTo(cine.at); if (d > f.room) cine.pos.sub(cine.at).multiplyScalar(Math.max(f.room, 1.6) / d).add(cine.at);
}

function tapped(x, y, role) {
  if (role === 'stick' && S.mode === 'aim') return; // a tap on the ball itself is no place for a letter
  if (S.mode !== 'room' && S.mode !== 'aim') return; const nx = x / screen.width * 2 - 1, ny = 1 - y / screen.height * 2; // x, y: game pixels
  if (S.mode === 'aim') { if (performance.now() - S.aimSince < 400) return; /* the second half of a double tap on the button */ world.camera.updateMatrixWorld(); const ok = aimAt(nx, ny), far = tooFar; if (ok || !far && BESIDE.some(b => aimAt(nx + b[0], ny + b[1]))) { tg.haptic('select'); return confirm(); } tg.haptic('warning'); return tellAim(far ? T.aimFar : T.aimNot); } // the question shows the place at once; no touch stays without an answer
  if (!free()) return; ray.setFromCamera(ndc.set(nx, ny), world.camera); const id = letters.pick(ray.ray, AIM + 2, player.pos, role === 'beside' || role === 'stick' ? 1.6 : .75 /* such a touch has moved him a step meanwhile */), l = id && S.room.letters.find(q => q.id === id); if (l && (S.owner || l.text) && clear(l)) openLetter(l);
}
/** Nothing stands between the eyes and the letter. */
function clear(l) { const o = world.camera.position; letters.now(l.pos, v).addScaledVector(letters.nowSide(l.pos, l.normal, v2), .15); const d = v.distanceTo(o), h = world.raycast(o, v.sub(o).normalize(), d); return !h || h.distance > d - .6; }

// ---------------------------------------------------------------- news
/** "Qidirish": to my own room, where the new letter is. Somebody who is writing a letter here is asked first. */
function toNews() {
  document.title = tabName(); if (inOwn()) return toRoom(); const back = { write, aim, confirm }[S.mode]; if (!back || !S.draft?.text.trim()) return goHome();
  mode('menu'); ui.question({ title: T.leaveAsk, text: T.leaveText, no: T.leaveNo, yes: T.leaveYes, onNo: back, onYes: () => { S.draft = null; keepDraft(); letters.ghost(null); goHome(); } }); tg.back(ui.back);
}
function listen() {
  api.onNews(async e => {
    if (e.type === 'opened') { const l = !S.owner && S.room?.letters.find(x => x.id === e.letterId); if (l && !l.opened) { l.opened = true; S.room.hidden = Math.max(0, (S.room.hidden || 1) - 1); showLetters(); ui.set('count', hiddenCount()); } return void say(T.newsOpened(e.from?.name || T.someone), 0, { keep: true }); } // too late to take it back
    if (e.type === 'reply') { tg.haptic('success'); const here = !S.owner && S.room?.id === e.roomId && S.room, got = here && (await api.getRoom(here.id).catch(() => null))?.letters.find(x => x.id === e.letterId)?.reply, l = got && S.room.letters.find(x => x.id === e.letterId); if (l) l.reply = got; /* only this: a list that is open shows the same letters */ return void say(T.newsReply(e.from?.name || T.someone), 6, { keep: true }); }
    if (e.type === 'taken') return void (inOwn() && refresh());
    if (e.type && e.type !== 'letter') return;
    if (inOwn()) await refresh(); tg.haptic('success'); document.title = '★ ' + T.newsTitle;
    const from = () => e.anon ? T.anonLetter : e.from?.name ? T.newsFrom(e.from.name) : ''; ui.news(from, toNews); // the card may wait while he changes the language
    if (document.hidden && 'Notification' in window && Notification.permission === 'granted') try { const n = new Notification(T.newsTitle, { body: from(), icon: 'icons/app.webp', tag: 'letter' }); n.onclick = () => { focus(); n.close(); }; } catch { /* phones: only from a service worker */ }
  });
  const leave = () => { if (S.room && player && ['room', 'menu', 'letter'].includes(S.mode)) mem.set('place.' + S.room.id, { pos: (player.grounded ? player.pos : player.lastSafe).toArray().map(x => +x.toFixed(2)), yaw: +player.yaw.toFixed(2) }); };
  addEventListener('pagehide', () => { keepDraft(); leave(); }); document.addEventListener('visibilitychange', () => { if (document.hidden) { keepDraft(); leave(); } else last = performance.now(); }); setInterval(leave, 15000);
  addEventListener('keydown', e => { if (S.mode === 'aim' && e.code === 'Enter' && !e.repeat && !e.target.closest?.('button, input, textarea')) return tapped(screen.width / 2, screen.height * .4); if ((e.code === 'KeyE' || e.code === 'Enter') && !e.repeat && free() && S.act && e.target === document.body) act(); });
  addEventListener('keydown', e => { if (e.code === 'KeyF' && !e.repeat && !e.metaKey && !e.ctrlKey && !e.altKey && ['room', 'menu'].includes(S.mode) && !e.target.closest?.('input, textarea')) screen.toggleFull(); }); // never where somebody writes, also when the cursor is not in the field
  const c = document.getElementById('view'); let lost = 0; c.addEventListener('webglcontextlost', e => { e.preventDefault(); lost = setTimeout(() => ui.error(T.error3dLost, [[T.retry, () => location.reload()]], T.goneTitle), 4000); }); c.addEventListener('webglcontextrestored', () => clearTimeout(lost));
  let x = null; const across = e => screen.toGame(e.clientX, e.clientY, v2d).x; c.addEventListener('pointerdown', e => { if (S.mode === 'maker' || S.mode === 'ready') { x = across(e); stage.spin = false; stage.back = 0; c.setPointerCapture(e.pointerId); } }); c.addEventListener('pointermove', e => { if (x !== null) { const now = across(e); stage.turn += (now - x) * .011; x = now; } }); for (const k of ['pointerup', 'pointercancel']) c.addEventListener(k, () => { x = null; }); // turn the avatar with a finger
}

// ---------------------------------------------------------------- every frame
const LOOSE = new Set(['idle', 'run', 'land', 'jump', 'fall', 'frozen']), REST = { x: 0, y: 0, jump: false, jumpHeld: false }, turn = { x: 0, y: 0 }, STEPS = [60, 35, 18, 8, 0];
const heat = d => { let i = 0; while (d < STEPS[i] && i < 4) i++; return i; };
const warmth = d => { const i = heat(d), hi = i ? STEPS[i - 1] : 160, lo = STEPS[i]; return (i + Math.min(1, Math.max(0, (hi - d) / (hi - lo)))) / 5; };

function frame(now) {
  requestAnimationFrame(frame); if (document.hidden) return; if (screen.writing) { last = now; return; } // the writing sheet covers everything
  const calm = ui.told || S.mode === 'menu' || S.mode === 'write' || (S.mode === 'letter' && ui.open); if (calm && !gliding() && now - drawn < 48) return; drawn = now; // a covered room is drawn 20 times a second
  const dt = Math.min(.05, Math.max(.001, (now - last) / 1000)); last = now; S.t += dt; tick++;
  if (gliding()) glide(dt); around.see = still.see = world.rays?.done ? world.raycast : null; const walk = S.mode === 'room' || S.mode === 'aim', c = world.camera; let input = REST, zoom = 0; turn.x = turn.y = 0;
  if (controls) { controls.read(); if (walk) { input = controls.input; const k = [.6, 1, 1.6][settings.camSpeed] || 1; turn.x = controls.look.x * k; turn.y = controls.look.y * k; zoom = controls.zoom; } }
  if (S.mode === 'maker' || S.mode === 'ready') {
    if (stage.spin) stage.turn = Math.sin(stage.age = (stage.age || 0) + dt * .6) * -.28; else if (stage.back) stage.turn -= Math.atan2(Math.sin(stage.turn), Math.cos(stage.turn)) * Math.min(1, dt * 5);
    if (avatar) { avatar.group.position.copy(stage.pos); avatar.group.rotation.y = stage.yaw + stage.turn; avatar.setState('idle', 0); avatar.update(dt, still); }
  } else {
    camera.free?.(walk && !!controls?.free?.on); if (walk || (S.mode === 'write' && !player.grounded)) player.update(dt, input, camera.forward ?? camera.yaw); else player.toys?.run(dt, player); /* what swings goes on swinging */ // free look turns the camera, not his way
    people?.update(dt, S.t, player.pos);
    if (S.face !== null) { const a = S.face - player.yaw; player.yaw += Math.atan2(Math.sin(a), Math.cos(a)) * Math.min(1, dt * 8); } inHand();
    if (avatar) { const who = S.stand || player; avatar.group.position.copy(who.pos); avatar.group.rotation.y = who.yaw; avatar.setState(walk || S.mode === 'write' && !S.stand || !S.stand && !player.grounded && !LOOSE.has(player.state) ? player.state : S.stand?.state || 'idle', S.stand ? 0 : player.speed); around.body = S.stand ? S.stand.state ? S.stand : null : player; avatar.update(dt, around); } // who holds on to a branch goes on holding on
  }
  if (host) { v.copy(player.pos).sub(host.group.position); if (S.t > host.next && v.lengthSq() < 400) { host.emote('wave'); host.next = S.t + 6 + Math.random() * 5; } if (walk && v.lengthSq() > 1 && v.lengthSq() < 900) { const a = Math.atan2(v.x, v.z) - host.group.rotation.y; host.group.rotation.y += Math.atan2(Math.sin(a), Math.cos(a)) * Math.min(1, dt * 3); } host.update(dt, still); }
  if (cine.on) { cine.t = cine.long ? Math.min(1, cine.t + dt / cine.long) : 1; const k = cine.t * cine.t * (3 - 2 * cine.t); c.position.lerpVectors(cine.from, cine.pos, k); c.lookAt(v.lerpVectors(cine.fromAt, cine.at, k)); const fov = cine.fromFov + (cine.fov - cine.fromFov) * k; if (Math.abs(fov - c.fov) > .01) { c.fov = fov; c.updateProjectionMatrix(); } } else { camera.update(dt, player, turn, zoom); }
  const may = S.mode === 'room' || S.mode === 'menu', near = may && !cine.on && !!camera.close; if (near !== tooNear) { tooNear = near; if (avatar && may) avatar.group.visible = !near; } // the lens is right at his head: he is not drawn
  if (walk && (input.x || input.y)) { const way = player.speed * dt; walked += way; if (walked > 2.5) learned('walk'); if (/cling|climb|hang|scale/.test(player.state)) learned('climb'); if (S.mode === 'room' && heat(S.far) === 0) cold += dt; else cold = 0; } if (tick % 8 === 0) { signs(); lesson(); }
  const feet = S.stand ? S.stand.pos : player.pos; if (world.toys) world.tree.group.userData.toys.draw(world.toys, player.pos); letters.update(dt, S.t, feet); world.update(dt, S.t, feet); world.render();
}
/** The signs that depend on where he stands: ten times a second are enough. */
function signs() {
  if (S.mode !== 'room' || !S.room) return; chest.copy(player.pos).y += .9; const n = S.owner && !letters.flying ? letters.nearest(chest) : null, d = n ? n.distance : 0, id = n?.id; S.far = d;
  ui.set('temp', n ? heat(d) : -1); if (n) ui.set('near', Math.round(warmth(d) * 40) / 40);
  let a = null; if (n && (d < REACH || (d < AIM && inSight(id)))) a = { id, text: T.open }; else { const o = letters.nearest(chest, true); if (o && o.distance < 3) { const l = S.room.letters.find(x => x.id === o.id); if (l?.text) a = { id: o.id, text: T.read }; } }
  S.act = a; ui.set('act', a?.text || '');
}
// ---------------------------------------------------------------- what there is to do now: one line, sometimes a hand on the thing itself, until it is done
// Asked from the state ten times a second, never from a clock: a menu opened in between loses nothing. What he has learned stays on this device.
var walked = 0 /* since he came in */, cold = 0 /* seconds he has walked where it is cold */, can = mem.get('can') || (mem.get('visits', 0) > 2 ? { walk: 1 } : {}); // who has played before is not taught to walk
function learned(k) { if (!can[k]) { can[k] = 1; mem.set('can', can); } }
const firstLetter = () => S.owner && S.room.letters.find(l => l.local && !l.opened);
/** Where a point of the room is in the picture; null: outside it. */
function onGlass(p) { v.copy(p).project(world.camera); return v.z < 1 && Math.abs(v.x) < .94 && Math.abs(v.y) < .9 ? { x: (v.x + 1) / 2 * screen.width, y: (1 - v.y) / 2 * screen.height } : null; }
function lesson() {
  const [how, words, at] = S.mode === 'room' && !ui.open && !letters.flying ? toDo() : ['', '']; const stick = controls?.show(how === 'walk'); ui.teach(how === 'walk' && !stick ? '' : how, how === 'walk' && !stick ? T.walkKeys : words, how === 'walk' ? stick : at);
}
function toDo() { // -> [the hand: walk | tap | '', the line, where the hand taps]
  const l = firstLetter(), n = S.owner ? unopened().length : 0; letters.point(l ? l.id : null);
  if (l) { const seen = onGlass(letters.now(l.pos, v2)), far = v2.distanceTo(player.pos); if (seen && far < AIM + 1 && clear(l)) return ['tap', T.firstTap, seen]; return [can.walk ? '' : 'walk', far > 60 ? T.goal(1, T.momiq) : seen ? T.first : T.firstAway]; }
  if (!can.walk) return ['walk', T.walkHow];
  if (!n) return ['', can.climb || walked > 40 ? '' : T.climbHow];
  if (cold > 12 && !can.places) { const r = screen.rect(document.querySelector('.places')); return ['tap', T.placesHow, { x: (r.left + r.right) / 2, y: (r.top + r.bottom) / 2 }]; }
  const one = unopened()[0]; return walked < 30 ? ['', T.goal(n, one.anon ? '' : person(one).name)] : ['', ''];
}

/** A letter too high to reach: standing below and looking straight at it is enough. */
function inSight(id) { const l = S.room.letters.find(x => x.id === id); if (!l || l.pos[1] - player.pos.y < REACH || Math.hypot(l.pos[0] - player.pos.x, l.pos[2] - player.pos.z) > 7) return false; letters.now(l.pos, v).sub(world.camera.position).normalize(); return v.dot(world.camera.getWorldDirection(v2)) > .985 && clear(l); }

function resized() { if (screen.lie === 'upright') return; world.resize(); world.camera.aspect = screen.width / screen.height; camera.fit?.(); if (S.mode === 'confirm') question(); else if (cine.on && shown && ['maker', 'ready', 'guest', 'sent'].includes(S.mode)) portraitOf(...shown); else if (cine.shift || cine.shiftX) lens(cine.shift, cine.shiftX); }

/** For tests and the console. */
const game = window.__game = {
  get state() { return S; }, get world() { return world; }, get player() { return player; }, get letters() { return letters; }, get api() { return api; }, get camera() { return camera; }, get people() { return people; }, get ui() { return ui; }, get avatar() { return avatar; }, get host() { return host; }, settings, stageYaw: undefined,
  go(name) { const f = { room: toRoom, menu, letters: lettersList, guests: guestsList, places: placesList, settings: settingsList, how: howTo, maker: editMe, ready, share: () => shareFrom(toRoom), hide: () => startHide(), write, place: aim, confirm, home: goHome, open: () => { const l = unopened()[0]; return l && openLetter(l); }, read: () => { const l = S.room.letters.find(x => x.text); if (l) read(l, toRoom); }, news: () => ui.news(() => 'Zilola', toNews), guest: guestArrives }[name]; return f?.(); },
};
boot();
