// Everything the player reads and taps. Knows nothing about 3D or the server: app.js passes data and callbacks.
// Safety: words of other people reach the page only through h(), which uses textContent. No innerHTML anywhere.
import { T, when, LANGS, ASK, lang, isName } from './texts.js';
import { screen } from './screen.js';

export const COLORS = ['#a3262a', '#2e6b45', '#2f4f8a', '#c8963a', '#c4707f', '#e9dcc2']; // same order as T.colors
const SVG = 'http://www.w3.org/2000/svg';

/** h('button.main', { onclick, 'aria-label': '…' }, 'words', child, …) */
export function h(tag, props, ...kids) {
  const [name, ...cls] = tag.split('.'), e = document.createElement(name || 'div');
  if (cls.length) e.className = cls.join(' ');
  if (name === 'button') e.type = 'button';
  for (const k in props) {
    const v = props[k]; if (v == null || v === false) continue;
    if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
    else if (k === 'style') for (const s in v) e.style.setProperty(s, v[s]);
    else if (k in e && k !== 'list' && typeof v !== 'string') e[k] = v; else e.setAttribute(k, v === true ? '' : v);
  }
  for (const c of kids.flat(4)) if (c != null && c !== false) e.append(c.nodeType ? c : document.createTextNode(String(c)));
  return e;
}
export function icon(id) {
  const s = document.createElementNS(SVG, 'svg'), u = document.createElementNS(SVG, 'use');
  u.setAttribute('href', '#i-' + id); s.setAttribute('class', 'ic'); s.setAttribute('aria-hidden', 'true'); s.append(u); return s;
}
const main = (text, onclick, more) => h('button.btn.main', { onclick, ...more }, h('i.star'), h('span', null, text));
const round = (id, label, onclick, more) => h('button.round', { onclick, 'aria-label': label, ...more }, icon(id));
const quiet = (text, onclick, more) => h('button.btn.quiet', { onclick, ...more }, h('span', null, text));
/** One line of the game's menu: a small star and a band of light when it is touched. */
const row = (text, onclick, side, more) => h('button.row', { onclick, ...more }, h('i.star'), h('span.words', null, text), side != null && h('span.side', null, side));
/** Long names: the letters get smaller, and a word may only break before "-ning" (see --len in app.css). */
const fit = (e, text) => { const t = String(text ?? '').replace(/(\S{8,})ning(?=\s|$)/gu, '$1\u00ADning'); e.textContent = t; e.style.setProperty('--len', Math.max(8, ...t.split(/[\s\u00AD]+/).map(w => [...w].length + 1))); return e; };
/** A person's name: one long word gets smaller letters instead of a break in its middle; an endless one may break once, with a hyphen. */
const named = text => fit(h('b'), String(text ?? '').replace(/\S{19,}/gu, w => { const a = [...w], m = a.length + 1 >> 1; return a.slice(0, m).join('') + '\u00AD' + a.slice(m).join(''); }));
const divider = () => h('i.divider', { 'aria-hidden': 'true' });

export function createUI(root, { portrait, plainly, haptic = () => {} }) {
  const smooth = !matchMedia('(prefers-reduced-motion: reduce)').matches;
  const hudEl = h('div.hud'), subs = h('div.subs', { role: 'status', 'aria-live': 'polite' }), newsBox = h('div.news-box'), stage = h('div.screens');
  root.append(hudEl, stage, subs, newsBox); root.classList.toggle('mouse', !screen.touch);
  let open = null, onBack = null, before = null, pen = null; document.getElementById('boot')?.remove();
  const widen = h('div.widen'); let turnWords = null; document.getElementById('stage')?.after(widen); // in the dark under the picture, only while the window is taller than wide (app.css)
  const wider = () => { const { can, on } = screen.full; widen.replaceChildren(...on ? [] : !can ? [h('p', null, T.widen)] : screen.begun ? [main(T.menuItems.full, () => screen.toggleFull())] : []); }; // before the game its first pages have their own button, and that one opens the whole screen too
  wider(); screen.onChange(wider);

  /** A phone held upright: "turn me", until he turns it or touches something. It lies upright in the turned picture and takes no touches. */
  function turnMe() {
    const e = h('div.turn-me', { 'aria-hidden': 'true' }, h('div', null, h('i.phone'), turnWords = h('span', null, T.turnPhone))); root.append(e); setTimeout(() => e.classList.add('on'), 60);
    let stop = null; const gone = () => { stop?.(); stop = null; e.classList.remove('on'); setTimeout(() => e.remove(), 450); }; stop = screen.onChange(() => { if (!screen.turned) gone(); }); addEventListener('pointerdown', gone, { once: true, capture: true });
  }

  // ---- writing ----
  // The phone's keyboard follows the phone, not our turned picture, and on a phone lying on its side it leaves only a strip. So on phones a text
  // is a sign that looks like a field; a tap opens the writing sheet: the field, "Tayyor", nothing else. With a mouse it is a plain field.
  function field({ label, value = '', max, lines = 1, hint = '', look = 'plain', cls = '', words = 'sentences', onText }) {
    const tag = lines > 1 ? 'textarea' : 'input', more = { maxlength: max, placeholder: hint, 'aria-label': label, autocomplete: 'off', autocapitalize: words, spellcheck: 'false' };
    if (!screen.touch) {
      const e = h(tag + cls, { ...more, ...(lines > 1 ? { rows: lines } : { type: 'text' }) }); e.value = value; e.addEventListener('input', () => onText?.(e.value));
      if (lines === 1) e.addEventListener('keydown', k => { if (k.key === 'Enter') e.blur(); }); return { el: e, get value() { return e.value; }, ask: () => e.focus() };
    }
    const e = h('div.field' + cls, { role: 'button', tabindex: 0, 'data-field': '', onclick: () => write(), onkeydown: k => { if (k.key === 'Enter') write(); } });
    const paint = () => { e.textContent = value || hint; e.classList.toggle('empty', !value); e.setAttribute('aria-label', label + (value ? ': ' + value : '')); }; paint();
    const write = err => typing({ label, value, max, look, err, make: () => h(tag, { ...more, ...(lines > 1 ? {} : { type: 'text', enterkeyhint: 'done' }) }), onText: v => { value = v; paint(); onText?.(v); } });
    return { el: e, get value() { return value; }, ask: write };
  }
  function typing({ label, value, max, look, err = '', make, onText }) {
    pen?.(); const area = make(), left = h('small'), warn = h('p.err', { role: 'alert' }, err), under = open?.el; area.value = value;
    const count = () => { const n = max - [...area.value].length; left.textContent = max >= 60 && n <= 80 ? T.left(Math.max(0, n)) : ''; };
    const done = pen = () => { if (pen !== done) return; pen = null; clearTimeout(timer); onText(area.value); area.blur(); el.remove(); if (under) under.inert = false; screen.upright(!!open?.tall); };
    const el = h('div.typing', { role: 'dialog', 'aria-modal': 'true', 'aria-label': label }, h('div.desk', null, h('div.page.' + look, null, h('span.label', null, label), area), h('div.ready', null, warn, left, main(T.done, done))));
    let timer = 0; area.addEventListener('input', () => { warn.textContent = ''; count(); onText(area.value); }); area.addEventListener('keydown', e => { if (e.key === 'Enter' && area.tagName === 'INPUT') { e.preventDefault(); done(); } });
    area.addEventListener('blur', () => { timer = setTimeout(() => { if (document.activeElement !== area) done(); }, 350); }); area.addEventListener('focus', () => clearTimeout(timer)); // the keyboard's own "done"
    count(); stage.append(el); if (under) under.inert = true; screen.upright(true); area.focus({ preventScroll: true }); try { area.setSelectionRange(area.value.length, area.value.length); } catch { /* not for this kind */ }
  }

  // ---- one screen at a time ----
  /** tall: a page to be read and written on, upright on a phone held upright, as before the game begins. */
  function show(name, el, { back = null, label = '', focus = null, tall = false } = {}) {
    pen?.(); hide(true); before = document.activeElement;
    el.classList.add('screen', 's-' + name); el.setAttribute('role', 'dialog'); el.setAttribute('aria-modal', 'true'); if (label) el.setAttribute('aria-label', label);
    el.tabIndex = -1; stage.append(el); open = { name, el, tall }; screen.upright(tall); onBack = back; hudEl.inert = true; root.dataset.screen = name;
    tellNews(); (focus || el).focus({ preventScroll: true }); return el;
  }
  function hide(at_once) {
    pen?.(); if (!open) return; const { el } = open; open = null; onBack = null; hudEl.inert = false; delete root.dataset.screen; if (!at_once) tellNews();
    if (at_once || !smooth) el.remove(); else { el.inert = true; el.classList.add('leaving'); setTimeout(() => el.remove(), 260); }
    if (!at_once) screen.upright(false);
    if (before && before.isConnected) before.focus?.({ preventScroll: true });
  }
  const back = () => (pen ? pen() : onBack?.());
  addEventListener('keydown', e => { if (e.key === 'Escape' && (pen || onBack)) { e.preventDefault(); back(); } });
  root.addEventListener('click', e => { if (e.target.closest?.('button')) haptic('tap'); });
  // Two thumbs: while the left one holds the stick, browsers make no "click" out of the right one's tap. So the button is pressed here.
  let second = null, pressed = null, at = 0;
  root.addEventListener('pointerdown', e => { if (e.pointerType === 'touch' && !e.isPrimary) second = { id: e.pointerId, button: e.target.closest?.('button') }; }, true);
  root.addEventListener('pointerup', e => {
    if (second?.id !== e.pointerId) return; const b = second.button; second = null;
    if (b?.isConnected && !b.disabled && b.contains(document.elementFromPoint(e.clientX, e.clientY))) { pressed = b; at = performance.now(); b.click(); }
  }, true);
  root.addEventListener('click', e => { if (e.isTrusted && pressed && performance.now() - at < 500 && pressed.contains(e.target)) { e.stopImmediatePropagation(); e.preventDefault(); } }, true); // a browser that clicks all the same: once is enough

  const face = (p, size = 44) => { const b = h('span.face', { style: { '--s': size + 'px' }, 'aria-hidden': 'true' }); portrait(b, p); return b; };
  const head = (title, sub) => [fit(h('h2', null, title), title), divider(), sub && h('p.sub', null, sub)];

  // ---- loading and errors ----
  let load = null;
  function loading(p, straight) {
    if (!load) {
      load = { name: h('h1', null, T.game), bar: h('div.bigstar', { role: 'progressbar', 'aria-label': T.loadingLabel, 'aria-valuemin': 0, 'aria-valuemax': 100 }, h('i.empty'), h('i.fill')), go: null };
      load.el = h('div.loading', null, load.bar, load.name, divider(), screen.touch && h('div.tilt', null, h('i.phone'), turnWords = h('span', null, T.turnPhone))); root.append(load.el);
    }
    load.el.classList.toggle('straight', !!straight); load.el.style.setProperty('--p', p); load.bar.setAttribute('aria-valuenow', String(Math.round(p * 100)));
  }
  /** The first pages of a guest need no room: the picture of loading goes away until loading() is called again. */
  function bare() { load?.el.remove(); load = null; stage.inert = false; }
  /** Something that may take long on a slow line: the page stays where it is, and says so. -> off() */
  function wait(text) { const e = h('div.waiting', { role: 'status' }, h('p.plate', null, h('i.star'), text)); root.append(e); stage.inert = hudEl.inert = true; return () => { e.remove(); stage.inert = false; hudEl.inert = !!open; }; }
  /** The first question of all, asked on the loading page: the room goes on loading behind it. -> 'uz' | 'ru' | 'en' */
  const tongue = () => new Promise(done => {
    const box = h('div.tongues', { role: 'group', 'aria-label': ASK.join(' · ') }, LANGS.map(([l, name], i) => h('button.tongue', { lang: l, onclick: () => { box.remove(); load?.el.classList.remove('asks'); done(l); } }, h('small', null, ASK[i]), h('span', null, name))));
    load.el.classList.add('asks'); load.el.append(box); box.querySelector(`[lang=${lang}]`).focus({ preventScroll: true });
  });
  /** Another language: what is written once and stays. Everything else is written anew whenever it is shown. */
  function spoken() { wider(); if (turnWords) turnWords.textContent = T.turnPhone; if (load) { load.name.textContent = T.game; load.bar.setAttribute('aria-label', T.loadingLabel); } }
  /** What this is and what he will do here, in three pictures: once, in the time he waits anyway (and again from the menu). */
  const strip = words => h('div.strip', null, words.map((t, i) => h('figure', { style: { '--i': i } }, h('img', { src: `icons/story-${i + 1}.webp`, alt: '', fetchpriority: 'high' }), i === 1 && h('div.scale', { 'aria-hidden': 'true' }, h('i.star'), icon('letter')), h('figcaption', null, t))));
  function story(words) {
    if (!load || load.go) return; load.go = main(T.begin, null, { disabled: true }); load.go.classList.add('go'); load.el.classList.add('told'); load.el.prepend(strip(words)); load.el.append(load.go); stage.inert = true;
  }
  /** begin(): the game may be seen. After the story it waits for his tap. */
  function loaded(begin) {
    if (!load) return; const { el, go } = load, off = () => { load = null; stage.inert = false; begin(); el.classList.add('leaving'); setTimeout(() => el.remove(), smooth ? 700 : 0); };
    if (!go) return off(); go.disabled = false; go.addEventListener('click', off, { once: true }); go.focus({ preventScroll: true });
  }
  const how = (words, back) => show('how', h('div', null, strip(words), main(T.menuItems.resume, back)), { back, label: T.menuItems.how });
  function error(text, buttons, title = T.errorTitle) {
    if (load) { load.el.remove(); load = null; } stage.inert = false;
    show('error', h('div', null, h('div.panel', null, head(title), h('p.text', null, text), h('div.pair', null, buttons.map(([t, f], i) => i ? quiet(t, f) : main(t, f))))), { label: title });
  }

  // ---- words over the picture, like the game's subtitles ----
  const queue = []; let sayTimer = 0, now = null;
  function say(text, seconds = 0, { urgent = false, next = false, keep = false } = {}) { // keep: news, which no other page sweeps away
    if (now === text || queue.some(q => q[0] === text)) return;
    if (next) { queue.unshift([text, seconds || 1.6 + text.length * .055]); clearTimeout(sayTimer); return nextWord(); } // now, and the others after it
    if (urgent) { queue.length = 0; clearTimeout(sayTimer); now = null; }
    queue.push([text, seconds || 1.6 + text.length * .055, keep]); if (!now) nextWord();
  }
  function nextWord() {
    if (queue.length && (pen || /^(maker|write|aim|letter)$/.test(open?.name))) { now = queue[0][0]; subs.replaceChildren(); sayTimer = setTimeout(nextWord, 400); return; } // nobody would see it: it waits
    const q = queue.shift(); if (!q) { now = null; resting(); return; }
    now = q[0]; const p = h('p.sub-line.plate.italic', null, q[0]); subs.replaceChildren(p);
    sayTimer = setTimeout(() => { p.classList.add('leaving'); sayTimer = setTimeout(nextWord, 250); }, q[1] * 1000);
  }
  const hush = () => { const kept = queue.filter(q => q[2]); queue.splice(0, queue.length, ...kept); clearTimeout(sayTimer); now = null; resting(); if (kept.length) nextWord(); };

  // ---- the hand: it shows one thing on the thing itself, until that is done (app.js, toDo()). Its line stands where the subtitles are, whenever nothing else is said ----
  const hand = h('div.helper', { 'aria-hidden': 'true', 'data-how': '' }, h('i.touch'), icon('hand')); root.append(hand); let rest = '';
  const resting = () => subs.replaceChildren(...(rest ? [h('p.sub-line.plate.italic', null, rest)] : []));
  function teach(how, words, p) {
    if (p) { hand.style.setProperty('--x', p.x.toFixed(1) + 'px'); hand.style.setProperty('--y', p.y.toFixed(1) + 'px'); } if (hand.dataset.how !== how) hand.dataset.how = how;
    if (words !== rest) { rest = words; if (!now) resting(); }
  }

  // ---- the room's signs ----
  let H = null; const shown = {};
  function hud({ title, owner, onMenu, onLetters, onPlaces, onAct, onHide, onShare }) {
    for (const k in shown) delete shown[k];
    H = {
      hour: h('i.hand.hour'), minute: h('i.hand'), title: fit(h('span.title', null, title), title),
      n: h('span.n'), count: null, temp: null, act: null, places: null, hide: null,
    };
    H.count = h('button.count.plate', { onclick: onLetters }, icon('letter'), H.n);
    H.star = h('i.star'); H.word = h('span.word');
    H.temp = h('div.temp', { role: 'status', 'aria-label': T.tempLabel }, h('div.scale', { 'aria-hidden': 'true' }, H.star, icon('letter')), H.word);
    H.act = h('button.btn.main.act', { onclick: () => onAct() }, h('i.star'), h('span'));
    H.owner = owner; H.hide = h('button.btn.main.act.hide-letter', { onclick: () => (owner ? onShare : onHide)() }, icon('letter'), h('span', null, owner ? T.share : T.hide)); H.hide.hidden = owner; // the one next step: a guest hides, an owner searches (then the star is there) or invites
    H.places = h('button.places.plate', { onclick: onPlaces, 'aria-label': T.places }, icon('places'), h('span', null, T.places));
    hudEl.replaceChildren(
      h('div.top', null, h('div.left.plate', null, h('div.clock', { 'aria-hidden': 'true' }, H.hour, H.minute), H.title), h('div.mid.plate', null, H.temp),
        h('div.right', null, H.count, H.places, h('button.round.plate', { onclick: onMenu, 'aria-label': T.menu }, icon('menu')))),
      h('div.acts', null, H.act, H.hide));
    H.act.hidden = H.temp.hidden = true; clock(); hudEl.classList.add('on');
  }
  function clock() { if (!H) return; const d = new Date(), m = d.getMinutes(); H.minute.style.setProperty('--turn', m * 6 + 'deg'); H.hour.style.setProperty('--turn', (d.getHours() % 12) * 30 + m / 2 + 'deg'); }
  setInterval(clock, 20000);
  /** Called every frame; touches the page only when something changed. */
  function set(k, v) {
    if (!H || shown[k] === v) return; shown[k] = v;
    if (k === 'title') fit(H.title, v);
    else if (k === 'count') { H.count.hidden = !v; H.n.textContent = v; H.count.setAttribute('aria-label', H.owner ? T.hiddenCount(v) : `${T.lettersTitle}: ${v}`); }
    else if (k === 'temp') { H.temp.hidden = v < 0; if (H.owner) H.hide.hidden = v >= 0; if (v >= 0) { H.temp.dataset.t = v; H.word.textContent = T.temp[v]; } }
    else if (k === 'near') H.star.style.setProperty('--x', v);               // 0..1 in steps
    else if (k === 'next') H.hide.replaceChildren(icon(v === 'hide' ? 'letter' : 'home'), h('span', null, v === 'hide' ? T.hide : v === 'home' ? T.menuItems.home : T.openOwn)); // a guest: his letter, then his own room
    else if (k === 'act') { H.act.hidden = !v; if (v) H.act.lastChild.textContent = v; H.hide.classList.toggle('away', !!v); }
    else if (k === 'hidden') hudEl.classList.toggle('away', v);
  }

  // ---- lists and menus ----
  const sheet = (name, title, kids, { back } = {}) => {
    const again = open?.name === name && open.el.querySelector('.scroll')?.scrollTop, el = h('div', null, h('header.bar', null, round('back', T.back, back), fit(h('h2', null, title), title), divider()), h('div.scroll', null, kids));
    if (again !== false) el.style.animation = 'none'; show(name, el, { back, label: title }); if (again) el.lastChild.scrollTop = again; return el; // the same list once more, one letter shorter: it stays where it was
  };
  /** Just far enough. Not scrollIntoView: that would push the whole picture about. */
  const reveal = el => { const s = el.closest('.scroll'); if (!s) return; const a = screen.rect(el), b = screen.rect(s), d = a.bottom - b.bottom + 24; if (d > 0) s.scrollTop += Math.min(d, a.top - b.top); };
  /** A question in the place of a row. plain(note) brings the row back, with a word about what came of it. */
  function asking(box, q, yes, f, plain) {
    const since = performance.now(), no = quiet(T.no, () => { plain(); box.querySelector('button')?.focus({ preventScroll: true }); });
    const go = async () => { if (performance.now() - since < 400) return; /* the second tap of a double tap is no answer */ for (const b of box.querySelectorAll('button')) b.disabled = true; try { plain(await f()); } catch (x) { plain(h('p.err', { role: 'alert' }, plainly(x))); } reveal(box); };
    box.replaceChildren(h('div.question', null, h('p.ask.italic', { role: 'alert' }, q), h('div.pair', null, no, quiet(yes, go, { class: 'btn quiet danger' })))); no.focus({ preventScroll: true }); reveal(box);
  }
  function menu(title, items, back) {
    return show('menu', h('div', null, h('div.panel', null, h('div.clock.big', { 'aria-hidden': 'true' }, h('i.hand.hour', { style: { '--turn': '-32deg' } }), h('i.hand', { style: { '--turn': '-6deg' } })), fit(h('h1', null, title), title), divider(),
      h('div.rows', null, items.map(([text, f, side]) => row(text, f, side))))), { back, label: T.menu });
  }
  const places = (list, onPick, back) => sheet('places', T.placesTitle, h('div.rows', null, list.map(p => row(p.name, () => onPick(p)))), { back });

  function person(l, words, side, onclick) {
    return h(onclick ? 'button.person' : 'div.person', { onclick }, face(l.who), h('span.words', null, named(l.who.name), h('small', null, words)), side && h('span.side', null, side));
  }
  /** An empty list: what it is for, and the button that fills it. */
  const nothing = (text, act) => h('div.nothing', null, icon('letter'), h('p.text', null, text), act && main(...act));
  /** A letter that is still hidden: who and when, never where. The owner may delete it or block its writer unread; its writer (the owner in his own room too) may take it back. */
  function hiddenLetter(x, { guest, onRead, canBlock, onDelete, onBlock }) {
    const box = h('div.person'), { who } = x, own = guest || x.l.mine, ask = (...a) => asking(box, ...a, plain), words = (b, small) => h('span.words', null, h('b', null, b), h('small', null, small));
    const choose = () => { box.replaceChildren(h('div.pair', null, quiet(T.del, () => ask(who.anon ? T.delAnonAsk : T.delUnreadAsk(who.name), T.delYes, () => onDelete(x))), canBlock(x) && quiet(T.block, () => ask(who.anon ? T.blockAnonAsk : T.blockAsk(who.name), T.blockYes, () => onBlock(x)))), round('close', T.close, () => plain())); box.querySelector('button').focus({ preventScroll: true }); };
    function plain(note) {
      box.replaceChildren(...(own ? [h('button.mine', { onclick: () => onRead(x) }, icon('letter'), words(x.l.text || who.name, [when(x.at), x.l.anon && T.anonMark, x.l.reply ? T.hasReply : x.l.opened && T.isFound].filter(Boolean).join(' · '))), !x.l.opened && quiet(T.takeBack, () => ask(T.takeBackAsk, T.takeBackYes, () => onDelete(x)))]
        : [face(who), words(who.name, when(x.at)), round('more', `${T.more} ${who.name}`, choose)]).filter(Boolean), note || '');
    }
    plain(); return box;
  }
  function letters({ found, hidden, guest, onRead, act, ...on }, back) {
    const kids = h('div.cards'), add = (...x) => kids.append(...x.flat());
    if (found.length) add(h('h3', null, guest ? T.openLetters : T.found), found.map(l => person(l, when(l.at) + (guest && l.l.mine && l.l.anon ? ' · ' + T.anonMark : '') + (guest && l.l.reply ? ' · ' + T.hasReply : ''), T.read, () => onRead(l))));
    if (hidden.length) add(h('h3', null, guest ? T.mine : T.notFound), hidden.map(x => hiddenLetter(x, { guest, onRead, ...on })));
    return sheet('letters', T.lettersTitle, kids.children.length ? kids : nothing(guest ? T.openEmpty : T.lettersEmpty, act), { back });
  }
  /** nameless: { letters, at } of those who did not say who they are: one picture for all of them, for how many people they were is not known. */
  const guests = (list, mine, back, act, nameless, onAccount) => sheet('guests', T.guestsTitle, list.length || nameless ? h('div.album', null, [...list.map(g => h('figure', null, h('span.photo', null, face(g, 76)), h('figcaption', null, named(g.name), g.account && account(g.account, onAccount), h('small', null, when(g.at))))),
    nameless && h('figure', null, h('span.photo', null, face({ anon: true }, 76)), h('figcaption', null, named(T.anon), h('small', null, T.letterCount(nameless.letters))))].filter(Boolean)) : nothing(mine ? T.guestsEmpty : T.guestsEmptyGuest, act), { back });
  /** Somebody's Telegram account, as Telegram itself has told it: with a username a tap opens the chat, without one there is only the name. */
  const account = (a, onAccount) => a.username ? h('button.account', { onclick: () => onAccount(a.username), 'aria-label': T.accountOf(a.username) }, '@' + a.username) : h('span.account', null, T.inTelegram(a.name));

  function choice(label, options, value, onPick) {
    const group = h('div.options', { role: 'radiogroup', 'aria-label': label });
    const paint = v => [...group.children].forEach((b, i) => b.setAttribute('aria-checked', String(options[i][0] === v)));
    options.forEach(([v, text]) => group.append(h('button.opt', { role: 'radio', onclick: () => { paint(v); onPick(v); } }, h('i.star'), h('span', null, text)))); paint(value);
    return h('div.setting', null, h('h3', null, label), group);
  }
  /** On at once; back again with a word when it was not allowed. */
  function toggle(label, hint, value, onChange) {
    const err = h('p.err', { role: 'alert' }), show = v => b.setAttribute('aria-checked', String(value = v)), b = h('button.switch', { role: 'switch', onclick: async () => {
      if (b.disabled) return; const was = value; err.textContent = ''; b.disabled = true; show(!was); try { show(await onChange(!was)); } catch (x) { show(was); err.textContent = plainly(x); } b.disabled = false; } }, h('span.words', null, h('b', null, label), h('small', null, hint)), h('i.knob'));
    show(value); return h('div.setting', null, b, err);
  }
  /** A row for something that cannot be undone: it asks first, in its own place, and says there what came of it. f() -> words, or an element */
  function deed(text, hint, q, yes, f) {
    const box = h('div.deed'), plain = note => box.replaceChildren(h('button.row', { onclick: () => asking(box, q, yes, f, plain) }, h('i.star'), h('span.words', null, text, h('small', null, hint))), typeof note === 'string' ? h('p.done.italic', { role: 'status' }, note) : note || '');
    plain(); return box;
  }
  function settings(s, on, back) {
    const own = on.owner; const note = h('span.side', null, s.notify === 'on' ? T.notifyOn : s.notify === 'no' ? T.notifyNo : T.notifyAsk);
    return sheet('settings', T.settingsTitle, h('div.settings', null,
      choice(T.language, LANGS, lang, on.lang),
      choice(T.quality, Object.entries(T.qualities), s.quality, on.quality),
      choice(T.camSpeed, T.camSpeeds.map((t, i) => [i, t]), s.camSpeed, on.camSpeed),
      h('div.rows', null, s.notify && h('button.row', { onclick: async () => { note.textContent = (await on.notify()) ? T.notifyOn : T.notifyNo; } }, h('i.star'), h('span.words', null, T.notify), note), row(T.editMe, on.edit)),
      own && own.onlyTelegram !== null && toggle(T.onlyTelegram, T.onlyTelegramHint, own.onlyTelegram, own.setOnlyTelegram),
      on.known && h('p.seenby', null, T.seenBy),
      h('div.apart', null, h('h3', null, T.careful),
        own && deed(T.newLink, T.newLinkHint, T.newLinkAsk, T.newLinkYes, async () => { const said = await own.newLink(); return h('div.done', { role: 'status' }, h('p.italic', null, said), main(T.share, own.share)); }),
        own && deed(T.clean, T.cleanHint, T.cleanAsk, T.delYes, own.clean),
        deed(T.forget, T.forgetHint(on.hasRoom), T.forgetAsk(on.hasRoom), T.forgetYes, on.forget)),
    ), { back });
  }

  // ---- name and avatar ----
  function maker({ parts, name, avatar, title, doneText = T.done, onChange, onName, onRandom, onDone, back }) {
    let a = { ...avatar }, at = 0; const err = h('p.err', { role: 'alert' }), who = field({ label: T.name, value: name || '', max: 24, hint: T.namePlaceholder, words: 'words', onText: v => { err.textContent = ''; onName?.(v); } });
    const tabs = h('div.tabs', { role: 'tablist' }), opts = h('div.opts', { role: 'radiogroup' });
    const fits = p => !p.only || Object.keys(p.only).every(k => p.only[k] === a[k]);
    const paintTabs = () => [...tabs.children].forEach((b, i) => { b.hidden = !fits(parts[i]); b.setAttribute('aria-selected', String(i === at)); b.tabIndex = i === at ? 0 : -1; });
    function paintOpts() { const p = parts[at]; [...opts.children].forEach((b, i) => b.setAttribute('aria-checked', String(p.options[i].id === a[p.key]))); }
    function fill() {
      const p = parts[at]; if (!p) return; opts.setAttribute('aria-label', p.name);
      opts.replaceChildren(...p.options.map(o => h('button.' + (o.color ? 'dye' : 'opt'), { role: 'radio', 'aria-label': o.name, title: o.name, style: o.color ? { '--c': o.color } : null, onclick: () => { a = { ...a, [p.key]: o.id }; paintOpts(); paintTabs(); onChange(a, p.key); } },
        o.color ? null : [h('i.star'), h('span', null, o.name)])));
      paintOpts();
    }
    parts.forEach((p, i) => tabs.append(h('button.tab', { role: 'tab', onclick: () => { at = i; paintTabs(); fill(); } }, p.name)));
    paintTabs(); fill();
    const finish = async e => {
      const n = who.value.replace(/\s+/g, ' ').trim(); if (!n) { err.textContent = T.nameMissing; who.ask(T.nameMissing); return; }
      const b = e.currentTarget; b.disabled = true; try { await onDone(n, a); } catch (x) { err.textContent = plainly(x); } b.disabled = false;
    };
    const again = () => { a = onRandom(); if (parts[at] && !fits(parts[at])) at = 0; paintTabs(); fill(); }, name1 = title || T.makerTitle;
    const el = h('div', null, h('div.panel', null, h('header', null, back && round('back', T.cancel, back), fit(h('h2', null, name1), name1)), divider(), h('label.name', null, h('span', null, T.name), who.el), tabs, opts),
      parts.length > 0 && h('button.btn.quiet.dice', { onclick: again, 'aria-label': T.random }, icon('dice'), h('span', null, T.random)), h('div.corner', null, err, main(doneText, finish)));
    return show('maker', el, { back, label: title || T.makerTitle });
  }

  /** sent: the link is on its way, now he waits. bot: it will write to him. */
  function ready({ note, saved = note, local, sent, bot, onShare, onLook, onNote }) { // note: what he typed last; saved: what the server has
    let said = saved || '', later = 0; const words = field({ label: T.noteLabel, value: note || '', max: 60, lines: 2, hint: T.noteDefault, onText: v => { clearTimeout(later); later = setTimeout(() => save(v), 900); } }); 
    const save = v => { v = v.trim(); if (v === said) return; const was = said; said = v; Promise.resolve(onNote(v)).then(ok => { if (ok === false && said === v) said = was; }); /* refused: the next press sends it again */ }, leave = f => () => { clearTimeout(later); if (onNote) save(words.value); f(); };
    return show('ready', h('div', null, h('div.panel', null, head(sent ? T.waitTitle : T.readyTitle), h('p.text', null, sent ? T.wait(bot) : T.readyText), !sent && onNote && h('label.note', null, h('span', null, T.noteLabel), words.el),
      h('div.pair', null, sent ? main(T.stay, onLook) : main(T.share, leave(onShare)), sent ? quiet(T.share, onShare) : quiet(T.stay, leave(onLook))), local && h('p.tiny', null, T.localNote))), { back: leave(onLook), label: T.readyTitle });
  }
  function link(url, back, copy) {
    const i = h('textarea.link', { readOnly: true, rows: 2, 'aria-label': T.share }); i.value = url; i.addEventListener('focus', () => i.select());
    return sheet('link', T.share, [h('p.text', null, T.copyByHand), i, copy && main(T.copy, async () => { i.focus({ preventScroll: true }); i.select(); say(await copy(url) ? T.copied : T.copyFailed); })], { back });
  }

  // ---- somebody else's room ----
  function guest({ title, note, hint, onHide, onWalk }) {
    return show('guest', h('div', null, h('div.panel', null, head(title), h('p.italic.says', null, note), h('div.pair', null, main(T.hide, onHide), quiet(T.walk, onWalk)), hint && h('p.tiny', null, hint))), { back: onWalk, label: title });
  }

  // ---- paper ----
  const paper = (...kids) => h('div.paper', null, h('i.corners', { 'aria-hidden': 'true' }), ...kids);
  /** Somebody without Telegram in a room for Telegram's guests only. */
  function telegram({ host, link, first }, back) { // first: nothing is loaded yet, it is the first page of a guest
    return show('telegram', h('div', null, h('div.panel', null, head(T.telegramTitle), h('div.speech', null, face(host, 50), h('p.text', null, T.telegramText(host.name))), !link && h('p.text', null, T.telegramAsk),
      h('div.pair', null, link && main(T.openTelegram, () => window.open(link, '_blank', 'noopener')), (link ? quiet : main)(first ? T.walk : T.stay, back)))), { back, label: T.telegramTitle, tall: !!first });
  }
  /** answer: { by, text, at, sent }, what the owner of the room has answered (sent: he himself reads it). onReply: he may answer now. onVisit: to the room of whoever wrote it. */
  function letter({ who, at, text, sign, anon, answer }, { more, canManage, canTake, onNext, nextText, onReply, onVisit, onDelete, onBlock, onAccount, onShow, peek }) {
    const tile = onShow && showing(onShow, peek); // to show the letter to others: the first and largest button, with the picture itself on it
    const foot = h('div.beside'), next = () => (onReply || tile ? quiet : main)(nextText || (more ? T.keepSearching : T.backToRoom), onNext), plain = () => foot.replaceChildren(...[tile, onReply && (tile ? quiet : main)(T.reply, onReply), onVisit && quiet(T.visit, visit), canManage ? h('div.two', null, next(), h('button.round.plate', { onclick: manage, 'aria-label': T.more }, icon('more'))) : next(), canTake && quiet(T.takeBack, () => ask(T.takeBackAsk, T.takeBackYes, onDelete))].filter(Boolean));
    const visit = async e => { // it did not work: that stands in the button's place, and when it is worth another try the button comes back
      const b = e.currentTarget, still = () => !!open?.el.contains(b), wait = on => { b.disabled = on; b.lastChild.textContent = on ? T.visiting : T.visit; }; wait(true); const no = await onVisit(still); wait(false);
      if (no && still()) { const p = fit(h('p.ask.err', { role: 'alert' }), no.text); b.replaceWith(p); if (!no.shut) setTimeout(() => p.replaceWith(b), 4000); }
    };
    const manage = () => { foot.replaceChildren(quiet(T.del, () => ask(answer ? T.delBothAsk : T.delAsk, T.delYes, onDelete)), ...(onBlock ? [quiet(T.block, () => ask(who.anon ? T.blockAnonAsk : T.blockAsk(who.name), T.blockYes, onBlock))] : []), h('button.round.plate', { onclick: plain, 'aria-label': T.close }, icon('close'))); foot.children[0].focus({ preventScroll: true }); };
    const ask = (q, yes, f) => { const since = performance.now(); foot.replaceChildren(fit(h('p.ask.italic', { role: 'alert' }, q), q), quiet(T.no, plain), quiet(yes, async () => { if (performance.now() - since < 400) return; for (const b of foot.querySelectorAll('button')) b.disabled = true; try { await f(); } catch (x) { plain(); foot.prepend(h('p.err', { role: 'alert' }, plainly(x))); } }, { class: 'btn quiet danger' })); foot.querySelector('button').focus(); };
    plain();
    const title = who.anon ? T.anonLetter : T.from(who.name), words = h('div.words', { tabindex: 0 }, text, !anon && h('span.sign', null, sign || who.name), answer && h('span.answer', null, h('span.by', null, h('b', null, answer.by), h('small', null, answer.sent ? T.replyAt(when(answer.at)) : when(answer.at))), answer.text)); // white-space: pre-wrap keeps the lines; the name stands under the last one
    const more_ = () => words.classList.toggle('more', words.scrollHeight - words.clientHeight - words.scrollTop > 8); words.addEventListener('scroll', more_, { passive: true }); new ResizeObserver(more_).observe(words); // the lower edge fades while there is more to read
    return show('letter', h('div', null, paper(h('header', null, face(who, 38), h('p', null, h('b', null, title), who.account && account(who.account, onAccount), h('small', null, when(at) + (anon && !who.anon ? ' · ' + T.anonMark : '')))), words), foot), { back: onNext, label: title });
  }
  /** peek: a promise of the picture's address. Until it is there the tile shows only the background of it. */
  function showing(onclick, peek) {
    const since = performance.now(), img = h('img', { alt: '' }), b = h('button.show', { onclick: () => { if (performance.now() - since > 400) onclick(); } }, h('span.peek', null, img), h('span.btn.main', null, h('i.star'), h('span', null, T.show)));
    peek?.().then(src => { img.src = src; img.onload = () => b.classList.add('in'); }, () => {}); return b;
  }
  /** A picture, large, and where it may go: of a letter, or the invitation into his room. ways: [{ icon, text, hint, run }]; run() says what came of it: { text, button: [text, f], again } or nothing. Nothing goes out by itself. */
  function showCard({ picture, ways, back, turn, high, title = T.showTitle, alt = T.showAlt, say: words = T.showText, home: homeText = T.back, tall = false }) { // turn(): another picture, please; words: what stands below at first (high: under the title, he reads it before he chooses)
    const img = h('img', { alt }), frame = h('figure.whole', null, img), told = h('div.outcome', { role: 'status' }, h('p', null, words)), paint = () => { const me = ++painted; return picture().then(src => { if (me !== painted) return; img.src = src; img.onload = () => frame.classList.add('in'); }); }, first = () => paint().catch(e => { told.replaceChildren(h('p.err', null, plainly(e))); }); let painted = 0; first();
    if (turn) frame.append(h('button.btn.quiet.turn', { onclick: () => { const now = performance.now(); if (now - last < (pressed ? 300 : 600)) return; pressed ||= frame; last = now; plain(); const undo = turn(); paint().catch(e => { undo?.(); told.replaceChildren(h('p.err', null, plainly(e))); }); } }, icon('dice'), h('span', null, T.otherHook)));
    const home = h('button.btn.quiet.back', { onclick: back }, h('span', null, homeText || T.back)), feet = h('div.feet', null, home);
    let last = performance.now(), pressed = null; // the second half of a double tap chooses nothing, neither on the way in here nor on the same button
    const press = async (b, word, text, run, note = words) => { if (performance.now() - last < 600 && (!pressed || pressed === b)) return; pressed = b; last = performance.now(); // one at a time; what came of it stands below
      const all = [...el.querySelectorAll('.outs .btn:not(.back), .turn')]; for (const x of all) x.disabled = true; word.textContent = T.showMaking; told.replaceChildren(h('p', null, note)); let out; if (b.parentNode !== feet) feet.replaceChildren(home); try { out = await run(); } catch (x) { out = { text: plainly(x), bad: true }; }
      for (const x of all) x.disabled = false; if (!img.src) paint().catch(() => {}); word.textContent = out?.again || text; b.classList.toggle('once-more', !!out?.again); if (!out?.text || open?.el !== el) return;
      const more = out.button && quiet(out.button[0], () => press(more, more.lastChild, ...out.button)); told.replaceChildren(h(out.bad ? 'p.err' : 'p', null, out.text)); feet.replaceChildren(...[more, home].filter(Boolean));
    };
    const plain = () => { told.replaceChildren(h('p', null, words)); feet.replaceChildren(home); buttons.forEach((b, i) => { b.classList.remove('once-more'); b.querySelector('small').textContent = ways[i].hint; }); }; // another picture: nothing is ready yet
    const buttons = ways.map(w => { const word = h('small', null, w.hint), b = h('button.btn.main.way-out', { onclick: () => press(b, word, w.hint, w.run, w.note) }, icon(w.icon), h('span', null, h('b', null, w.text), word)); return b; });
    const el = h('div', null, frame, h(ways.length > 2 ? 'div.outs.many' : 'div.outs', null, fit(h('h2', null, title), title), high && told, ...buttons, !high && told, feet)); return show('card', el, { back, label: title, tall });
  }
  /** The owner answers a letter he has found. d.text: what he writes, kept by app.js until it has gone. While it is on its way everything waits. */
  function reply({ who, text }, d, { onSend, back }) {
    let busy = false; const err = h('p.err', { role: 'alert' }), left = h('small.left'), count = () => { const n = 300 - area.value.length; left.textContent = n <= 80 ? T.left(n) : ''; err.textContent = ''; }, leave = () => { if (!busy) back(); };
    const area = field({ label: T.replyTitle, value: d.text, max: 300, lines: 6, hint: T.replyPlaceholder, look: 'letter', cls: '.area', onText: v => { d.text = v; count(); } }), title = who.anon ? T.replyToAnon : T.replyTo(who.name);
    const wait = on => { busy = on; for (const b of el.querySelectorAll('button')) b.disabled = on; area.el.inert = on; send.lastChild.textContent = on ? T.sending : T.send; };
    const send = main(T.send, async () => { if (busy) return; if (!area.value.trim()) { err.textContent = T.replyMissing; area.ask(T.replyMissing); return; } err.textContent = ''; wait(true); try { await onSend(); } catch (x) { wait(false); err.textContent = plainly(x); } });
    const el = h('div', null, paper(h('header', null, face(who, 38), h('p', null, h('b', null, title), h('small.quote', null, text.replace(/\s+/g, ' ')))), area.el, h('div.under', null, who.anon && h('small.told', null, T.replyAnonTold), left)), h('div.beside', null, err, send, quiet(T.back, leave)));
    count(); show('write', el, { back: leave, label: title }); area.ask(''); return el; // he pressed "Javob yozish": the field opens at once
  }
  const envelopes = (value, onPick) => {
    const g = h('div.dyes', { role: 'radiogroup', 'aria-label': T.color }), paint = v => [...g.children].forEach((b, i) => b.setAttribute('aria-checked', String(COLORS[i] === v)));
    COLORS.forEach((c, i) => g.append(h('button.env', { role: 'radio', 'aria-label': T.colors[i], title: T.colors[i], style: { '--c': c }, onclick: () => { paint(c); onPick(c); } }, h('i')))); paint(value); return g;
  };
  /** choose: he says whether the owner shall know who wrote it, and reads beside it what exactly will be seen. Nothing is chosen for him. account: his own in Telegram, or null. */
  function write(d, { onNext, back, choose, account, via }) {
    const err = h('p.err', { role: 'alert' }), left = h('small.left'), count = () => { const n = 300 - area.value.length; left.textContent = n <= 80 ? T.left(n) : ''; err.textContent = ''; };
    const area = field({ label: T.writeTitle, value: d.text, max: 300, lines: 6, hint: choose ? T.writeHook : T.writePlaceholder, look: 'letter', cls: '.area', onText: v => { d.text = v; count(); } });
    const sign = field({ label: T.sign, value: d.sign, max: 24, words: 'words', onText: v => { d.sign = v; whole(); } }), whole = () => sign.el.style.setProperty('--len', Math.max(8, [...d.sign].length + 1)); whole(); // a long name in smaller letters, never cut
    const openBox = h('button.switch', { role: 'switch', 'aria-checked': String(!!d.open), onclick: () => { d.open = !d.open; openBox.setAttribute('aria-checked', String(d.open)); } }, h('span.words', null, h('b', null, T.everybody)), h('i.knob'));
    const signing = h('label.signing', null, h('span', null, T.sign), sign.el), told = h('small.told', { role: 'status' }), ways = choose && h('div.ways', { role: 'radiogroup', 'aria-label': T.whoAsk }), pick = [[false, T.byName], [true, T.anon]];
    const paintWay = () => { if (!choose) return; [...ways.children].forEach((b, i) => b.setAttribute('aria-checked', String(d.anon === pick[i][0]))); signing.hidden = d.anon !== false; told.textContent = d.anon === undefined ? T.whoAsk : d.anon ? T.anonTold(via) : T.nameTold(account); told.classList.remove('open'); };
    if (choose) { if (typeof d.anon !== 'boolean') d.anon = undefined; pick.forEach(([v, text]) => ways.append(h('button.way', { role: 'radio', onclick: () => { d.anon = v; err.textContent = ''; paintWay(); } }, h('i.star'), h('span', null, text)))); paintWay(); }
    const el = h('div', null, paper(area.el, h(choose ? 'div.under.asked' : 'div.under', null, ways, signing, choose ? h('div.last', null, told, left) : left)),
      h('div.beside', null, envelopes(d.color, c => { d.color = c; }), openBox, err, main(T.next, () => { if (!area.value.trim()) { err.textContent = T.textMissing; area.ask(T.textMissing); return; } if (choose && d.anon === undefined) { err.textContent = T.whoMissing; told.classList.add('open'); ways.children[0].focus({ preventScroll: true }); return; } onNext(); }), quiet(T.back, back)));
    count(); show('write', el, { back, label: T.writeTitle }); if (!d.text) area.ask(''); return el; // he pressed "Xat yashirish": the paper is ready to write on
  }
  // ---- somebody from a link: these pages are upright on a phone, like the link itself, and need no room ----
  const shape = figure => { const i = h('img.shape', { alt: '' }); figure?.then(src => { i.onload = () => i.classList.add('in'); i.src = src; }, () => {}); return i; };
  const choice2 = (id, title, sub, onclick) => h('button.btn.main.way-out', { onclick }, icon(id), h('span', null, h('b', null, title), h('small', null, sub)));
  /** The whole of it on one page: the question, the paper, and two ways to send. Which of them he presses says whether his name goes along; what the owner will see stands on the button.
      d.text: kept by app.js. name: '' in a browser, then he is asked for it when he wants to sign. figure: a promise of the owner's picture. */
  function brief(d, { host, note, name, account, via, figure, onText, onSend, onSelf, onLang, onBack, onStep }) {
    let busy = false, since = 0; /* the second half of a double tap on the button that was here before is no answer */ const err = h('p.err', { role: 'alert' }), left = h('small.left'), area = h('textarea', { maxlength: 300, rows: 4, placeholder: T.writeHook, 'aria-label': T.writeTitle, autocomplete: 'off', spellcheck: 'false' });
    const count = () => { const n = 300 - area.value.length; left.textContent = n <= 80 ? T.left(n) : ''; }; area.value = d.text; count(); area.addEventListener('input', () => { d.text = area.value; count(); err.textContent = ''; onText(); });
    const send = async (b, anon, who = name) => {
      if (busy || performance.now() - since < 350) return; if (!area.value.trim()) { err.textContent = T.textMissing; area.focus({ preventScroll: true }); return; } if (!anon && !who) return sign();
      busy = true; const all = [...el.querySelectorAll('button, textarea, input')], word = b.querySelector('small') || b.lastChild, was = word.textContent; for (const x of all) x.disabled = true; err.textContent = ''; word.textContent = T.sending; b.classList.add('once-more');
      try { await onSend(anon, who); } catch (x) { for (const y of all) y.disabled = false; word.textContent = was; b.classList.remove('once-more'); err.textContent = plainly(x); if (b.isConnected) b.focus({ preventScroll: true }); /* it was lost with the button */ } busy = false;
    };
    const both = () => { since = performance.now(); onStep(null); ways.replaceChildren(choice2('mask', T.sendAnon, T.sendAnonHint(host.name), e => send(e.currentTarget, true)), choice2('user', T.sendNamed, name ? T.sendNamedHint(account?.username ? `${name}, @${account.username}` : account?.name || name) : T.sendNamedAsk, e => send(e.currentTarget, false))); };
    const sign = () => { since = performance.now(); onStep(() => { delete d.typed; both(); }); const i = h('input', { type: 'text', maxlength: 24, placeholder: T.namePlaceholder, 'aria-label': T.name, autocomplete: 'off', autocapitalize: 'words', enterkeyhint: 'send' }), go = main(T.send, () => { if (performance.now() - since < 350) return; const who = i.value.trim(); if (!isName(who)) { err.textContent = T.nameMissing; i.focus({ preventScroll: true }); return; } send(go, false, who); });
      i.value = d.typed || ''; d.typed = i.value; i.addEventListener('input', () => { err.textContent = ''; d.typed = i.value; }); i.addEventListener('keydown', e => { if (e.key === 'Enter') go.click(); }); ways.replaceChildren(h('label.sign-here', null, h('span', null, T.name), i), h('div.pair', null, quiet(T.back, () => { if (performance.now() - since > 350) { delete d.typed; both(); } }), go)); i.focus({ preventScroll: true }); };
    const ways = h('div.ways2'), el = h('div', null, h('div.lang', { role: 'group', 'aria-label': ASK.join(' · ') }, LANGS.map(([l, words]) => h('button', { lang: l, 'aria-label': words, 'aria-pressed': String(l === lang), onclick: () => { if (l !== lang) onLang(l); } }, l.toUpperCase()))),
      h('div.asker', null, shape(figure), h('div.bubble', null, named(host.name), h('p', null, note))), h('div.paper', null, h('i.corners', { 'aria-hidden': 'true' }), area, left), h('div.send', null, err, ways, h('p.tiny', null, T.briefHow(host.name) + (via ? ' ' + T.guessTold : ''))), onBack ? h('div.pair', null, quiet(T.back, onBack), quiet(T.hideSelf, onSelf)) : quiet(T.hideSelf, onSelf));
    if (d.typed === undefined) both(); else sign(); /* the language was changed while he wrote his name */ return show('brief', el, { back: onBack || null, label: T.writeTitle, tall: true, focus: screen.touch ? null : area });
  }
  /** It is hidden. One large button leads on: to his own room. */
  function written({ title, text, answer, figure, why, ownText, onOwn, onAgain, onWalk }) {
    const words = h('p.words', null, answer), more = () => words.classList.toggle('more', words.scrollHeight - words.clientHeight - words.scrollTop > 8); if (answer) { words.addEventListener('scroll', more, { passive: true }); new ResizeObserver(more).observe(words); }
    const since = performance.now(), calm = f => () => { if (performance.now() - since > 500) f(); }; // the second half of a double tap on "send" chooses nothing here
    return show('written', h('div', null, shape(figure), fit(h('h2', null, title), title), text && h('p.text', null, text), answer && h('div.paper', null, h('i.corners', { 'aria-hidden': 'true' }), words),
      why && h('p.own', null, why), h('button.btn.main.go-own', { onclick: calm(onOwn) }, icon('home'), h('span', null, ownText)), h('div.pair', null, onAgain && quiet(T.anotherLetter, calm(onAgain)), quiet(T.walk, calm(onWalk)))), { label: title, tall: true });
  }
  /** Only in a browser: over his room his friends will read his name. */
  function who({ text, doneText, onDone, back }) {
    const err = h('p.err', { role: 'alert' }), i = h('input', { type: 'text', maxlength: 24, placeholder: T.namePlaceholder, 'aria-label': T.name, autocomplete: 'off', autocapitalize: 'words', enterkeyhint: 'done' }), go = main(doneText, () => { const v = i.value.trim(); if (isName(v)) return onDone(v); err.textContent = T.nameMissing; i.focus({ preventScroll: true }); });
    i.addEventListener('input', () => { err.textContent = ''; }); i.addEventListener('keydown', e => { if (e.key === 'Enter') go.click(); });
    return show('who', h('div', null, h('h2', null, T.name), h('p.text', null, text), h('label.sign-here', null, i), err, go, quiet(T.back, back)), { back, label: T.name, tall: true, focus: i });
  }
  /** Small signs at the bottom while the room stays visible and walkable (aiming, last question). */
  function bar(name, title, text, buttons, back) { return show(name, h('div', null, title && h('h2.plate', null, title), text && h('p.italic.plate.tip', null, text), h('div.pair', null, buttons)), { back, label: title || text }); }
  function aim({ onBack }) {
    const tip = h('p.italic.plate.tip', { role: 'status' }, T.aim); let timer = 0;
    show('aim', h('div', null, h('button.btn.quiet.leave', { onclick: onBack }, icon('back'), h('span', null, T.back)), tip), { back: onBack, label: T.hide });
    /** A touch that is no place: why, and what to do. Then the question again. */
    return why => { clearTimeout(timer); tip.textContent = why; tip.classList.remove('no'); void tip.offsetWidth; tip.classList.add('no'); timer = setTimeout(() => { tip.classList.remove('no'); tip.textContent = T.aim; }, 2600); };
  }
  /** A question of its own, over everything: the safe answer is the golden one. */
  const question = ({ title, text, yes, no, onYes, onNo }) => { const kept = asked, stay = () => { fresh ||= kept; onNo(); }; /* the news waits on */ return show('ask', h('div', null, h('div.panel', null, head(title), h('p.text', null, text), h('div.pair', null, main(no, stay), quiet(yes, onYes, { class: 'btn quiet danger' })))), { back: stay, label: title }); };
  /** While the letter is on its way everything waits: nobody goes back to a letter that has gone already, or sends it twice. */
  const confirm = ({ onYes, onEdit, onPlace, back }) => { let busy = false; const since = performance.now(); /* the second half of a double tap on the place is no answer */ const wait = (b, on) => { busy = on; for (const x of [...b.parentElement.children, dot]) x.disabled = on; b.lastChild.textContent = on ? T.sending : T.confirmYes; };
    return bar('confirm', T.confirmTitle, null, [quiet(T.editText, onEdit), quiet(T.otherPlace, onPlace), main(T.confirmYes, async e => { if (performance.now() - since < 500) return; const b = e.currentTarget; wait(b, true); try { await onYes(); } catch (x) { wait(b, false); say(plainly(x)); } dot.disabled = false; })], () => { if (!busy) back(); }); };
  function sent({ text, note, ownText, onOwn, onAgain, onStay }) {
    return show('sent', h('div', null, h('div.panel', null, head(T.sentTitle), h('p.text', null, text), h('div.pair', null, main(ownText, onOwn), quiet(T.another, onAgain), quiet(T.stay, onStay)), note && h('p.tiny', null, note))), { back: onStay, label: T.sentTitle });
  }

  /** A blink of darkness while he is carried to another place. */
  function veil(change) {
    const e = h('div.veil'); root.append(e); if (!smooth) { change(); e.remove(); return; }
    setTimeout(() => { change(); e.classList.add('leaving'); setTimeout(() => e.remove(), 320); }, 190);
  }
  // ---- a new letter ----
  // The card is shown in the free room only. While a screen is open it waits, and a small envelope with a number shines in the corner; a tap on it goes to the room.
  let fresh = null, asked = null, freshTimer = 0, card = null; const dot = h('button.news-dot.plate', { onclick: () => search() }, icon('letter'), h('b')); dot.hidden = true; root.append(dot);
  function news(from, onSearch) { fresh = { n: (fresh?.n || 0) + 1, from, onSearch }; card?.remove(); card = null; tellNews(); }
  function newsLeft(n) { if (!fresh) return; fresh.n = Math.min(fresh.n, n); if (fresh.n < 1) fresh = null; tellNews(); } // n: so many letters are hidden at home by now
  function search() { const f = asked = fresh; fresh = null; tellNews(); f?.onSearch(); asked = null; }
  function tellNews() {
    const here = !!fresh && !open && hudEl.classList.contains('on') && !hudEl.classList.contains('away'); root.classList.toggle('has-news', !!fresh);
    dot.hidden = !fresh || !open || /^(maker|write|ask|error)$/.test(open.name); if (fresh) { dot.lastChild.textContent = fresh.n; dot.setAttribute('aria-label', T.newsMany(fresh.n)); }
    if (here === !!card) return; clearTimeout(freshTimer);
    if (!here) { const c = card; card = null; if (fresh) c.remove(); else { c.classList.add('leaving'); setTimeout(() => c.remove(), 260); } return; }
    const done = () => { fresh = null; tellNews(); }, line = fresh.from(); hush();
    card = h('div.news.plate', { role: 'alert' }, icon('letter'), h('p', null, h('b', null, T.newsMany(fresh.n)), line && h('small', null, line)), h('button.btn.main', { onclick: search }, h('span', null, T.search)), h('button.round', { onclick: done, 'aria-label': T.close }, icon('close')));
    newsBox.replaceChildren(card); freshTimer = setTimeout(done, 14000);
  }

  /** The part of the picture the signs leave free, as fractions of it (read once when a screen opens). */
  function room() {
    const W = screen.width, H = screen.height, s = screen.insets, p = open?.el.querySelector('.panel'), dice = open?.name === 'maker' && open.el.querySelector('.dice'), left = p ? Math.min(W * .7, screen.rect(p).right - 10) : 0; let right = W - s.right, bottom = H - s.bottom;
    if (dice) { // the maker has buttons in both right corners: he stands beside them if there is width; if not, the dice moves up to the title and he stands above "Tayyor"
      const corner = open.el.querySelector('.corner'), done = corner.lastElementChild; if (dice.parentNode !== open.el) open.el.insertBefore(dice, corner);
      const beside = Math.min(screen.rect(dice).left, screen.rect(done).left) + 6, above = screen.rect(done).top + 2, tall = (l, r, b) => Math.min(b - s.top, (r - l) / .56);
      if (tall(left, beside, bottom) > tall(left, right, above) * .94) right = beside; else { bottom = above; open.el.querySelector('header').append(dice); }
    }
    return { left: left / W, right: right / W, top: s.top / H, bottom: bottom / H };
  }
  return { room, loading, bare, wait, brief, written, who, tongue, spoken, story, loaded, how, turnMe, teach, get told() { return !!load?.go; }, error, say, hush, hud, set, hudVisible: v => { hudEl.classList.toggle('on', v); tellNews(); }, menu, places, letters, guests, settings, maker, ready, link, guest, telegram, letter, showCard, reply, write, aim, confirm, question, sent, news, newsLeft, veil, hide, get open() { return open?.name || null; }, get writing() { return !!pen; }, back, get hasBack() { return !!onBack; } };
}
