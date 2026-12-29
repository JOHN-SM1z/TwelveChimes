// The owner's panel. Telegram's sign-in (behind the # of the address) goes to the server with every question; without it there is nothing to see here.
// Whatever people call themselves is written as text only, never as HTML.
const $ = id => document.getElementById(id), MONTHS = 'yanvar fevral mart aprel may iyun iyul avgust sentabr oktabr noyabr dekabr'.split(' '), SHORT = 'yan fev mar apr may iyn iyl avg sen okt noy dek'.split(' ');
const signed = new URLSearchParams(location.hash.slice(1)), LOGIN = signed.getAll('tgWebAppData').length === 1 ? signed.get('tgWebAppData') : '';
const real = kids => kids.flat(9).filter(k => k != null && k !== '' && k !== false), fill = (box, ...kids) => box.replaceChildren(...real(kids));
const el = (tag, props = {}, ...kids) => { const e = document.createElement(tag); for (const [k, v] of Object.entries(props)) k in e ? e[k] = v : e.setAttribute(k, v); e.append(...real(kids)); return e; };
const date = (day, short) => { const d = new Date(day * 864e5); return `${d.getUTCDate()}-${(short ? SHORT : MONTHS)[d.getUTCMonth()]}${S && S.today - day > 300 ? ' ' + d.getUTCFullYear() : ''}`; };
const num = n => String(n).replace(/\B(?=(\d{3})+$)/g, '\u00a0');
let S = null, chosen = null;                                                // the numbers, and the day the owner has tapped himself

// ---------------------------------------------------------------- Telegram around us: the few words it needs to hear, and its Back button
function say(event, data = {}) {
  try {
    if (window.TelegramWebviewProxy) window.TelegramWebviewProxy.postEvent(event, JSON.stringify(data));
    else if (window.external && 'notify' in window.external) window.external.notify(JSON.stringify({ eventType: event, eventData: data }));
    else if (window.parent !== window) window.parent.postMessage(JSON.stringify({ eventType: event, eventData: data }), 'https://web.telegram.org');
  } catch { /* an old Telegram */ }
}
const inside = !!(window.TelegramWebviewProxy || (window.external && 'notify' in window.external) || window.parent !== window);
say('web_app_ready'); say('web_app_expand'); say('web_app_setup_swipe_behavior', { allow_vertical_swipe: false }); for (const part of ['header', 'background']) say(`web_app_set_${part}_color`, { color: '#f5f4fb' });
const heard = type => { if (type === 'back_button_pressed') $('sheet').close(); };
addEventListener('message', e => { if (e.origin !== 'https://web.telegram.org') return; try { heard(JSON.parse(e.data).eventType); } catch { /* not for us */ } });
window.Telegram = { WebView: { receiveEvent: heard } }; window.TelegramGameProxy = { receiveEvent: heard }; window.TelegramGameProxy_receiveEvent = heard;      // the names under which its different apps call the page

// ---------------------------------------------------------------- questions to the server
const TROUBLE = { telegram_old: 'Panel ancha oldin ochilgan.\nUni yoping va botdan qaytadan oching.', telegram_bad: 'Panel faqat Telegram botdan ochiladi.', not_admin: 'Bu panel siz uchun ochiq emas.', too_fast: 'Biroz kutib, qaytadan urinib ko‘ring.', line: 'Internetga ulanib bo‘lmadi.\nQaytadan urinib ko‘ring.' };
async function ask(path) {
  let r; const stop = new AbortController(), t = setTimeout(() => stop.abort(), 15000);
  try { r = await fetch('api/' + path, { headers: { Authorization: 'tma ' + LOGIN }, cache: 'no-store', credentials: 'omit', signal: stop.signal }); if (r.ok) return await r.json(); } catch { throw new Error(TROUBLE.line); } finally { clearTimeout(t); }
  const { error } = await r.json().catch(() => ({})); throw new Error(TROUBLE[error] || 'Hozir javob kelmadi.\nQaytadan urinib ko‘ring.');
}
const notice = text => { $('notice').textContent = text; };

// ---------------------------------------------------------------- pictures: asked for only when they come near the screen, a few at a time, each once
const PAIRS = [['#e2463f', '#f4c653'], ['#2fa77a', '#a6e3c4'], ['#7c5cff', '#e0a3ff'], ['#ff8a3d', '#ffd36b'], ['#3aa0ff', '#9be0ff'], ['#d9467a', '#ffb0c8']];
const FACES = new Map(), near = new Set(); let painting = false;            // FACES: picture's name -> the picture, '' when there is none after all
const put = box => { const src = FACES.get(box.dataset.face); if (src && !box.querySelector('img')) box.append(el('img', { src, alt: '', onerror: e => e.target.remove() })); };
async function paint() {
  if (painting) return; painting = true; let tries = 0;
  while (near.size) {
    await new Promise(r => setTimeout(r, 200));                             // several come near at once: they go in one question, and the owner's own questions are never too many
    for (const b of near) if (!b.isConnected || FACES.has(b.dataset.face)) { near.delete(b); put(b); }
    const some = [...new Set([...near].reverse().map(b => b.dataset.face))].slice(0, 16); if (!some.length) break;
    try { const { faces } = await ask('faces?of=' + some.map(f => f.split('.')[0]).join(',')); tries = 0; for (const f of some) FACES.set(f, faces[f.split('.')[0]] || ''); }
    catch { if (++tries > 3) break; await new Promise(r => setTimeout(r, 2500 * tries)); }
  }
  painting = false;
}
const watch = new IntersectionObserver(seen => { for (const e of seen) if (e.isIntersecting) { watch.unobserve(e.target); near.add(e.target); } if (near.size) paint(); }, { rootMargin: '500px' });
const title = p => p.name || p.real || (p.username ? '@' + p.username : p.id ? 'Ismsiz' : 'Ismini aytmagan mehmon');
function face(p, size = '') {
  const name = title(p).replace(/^@/, ''), [a, b] = PAIRS[Math.abs(p.id || [...name].reduce((s, c) => s + c.codePointAt(0), 0)) % PAIRS.length];
  const box = el('span', { className: 'face ' + size, 'aria-hidden': 'true' }, ([...name.trim()][0] || '?').toUpperCase()); box.style.setProperty('--a', a); box.style.setProperty('--b', b);
  if (p.face && p.id) { box.dataset.face = `${p.id}.${p.face}`; if (FACES.has(box.dataset.face)) put(box); else watch.observe(box); }
  return box;
}

// ---------------------------------------------------------------- the numbers
const mark = sign => el('i', { 'aria-hidden': 'true' }, sign + ' ');
const tile = (value, name, to, more) => el(to ? 'button' : 'div', { className: 'tile', ...(to ? { type: 'button', onclick: to } : {}) }, el('b', {}, num(value)), el('span', {}, name), more && el('span', { className: 'small' }, more));
function summary() {
  const { all, bot, day, week, month } = S;
  const also = n => `yangi: ${num(n.new)}, xat: ${num(n.letters)}`;
  fill($('all'), el('h2', {}, mark('📊'), 'Statistika'), el('div', { className: 'tiles' },
    tile(all.people, 'Odamlar', () => go()), tile(day.came, 'Bugun kirdi', () => go({ day: S.today })), tile(day.new, 'Bugun yangi', () => go({ kind: 'new' })), tile(day.letters, 'Bugungi xatlar', () => show('days')),
    tile(week.came, '7 kunda kirdi', () => show('days'), also(week)), tile(month.came, '30 kunda kirdi', () => show('days'), also(month)), tile(all.letters, 'Xatlar', () => show('rooms')), tile(all.found, 'Topilgan xatlar', () => show('rooms')),
    tile(all.rooms, 'Xonalar', () => show('rooms')), tile(all.canWrite, 'Bot yoza oladi'), tile(all.telegram, 'Telegramdan', () => go({ kind: 'telegram' })), tile(all.browser, 'Brauzerdan', () => go({ kind: 'browser' })), all.nameless ? tile(all.nameless, 'Ismini aytmagan mehmonlar') : null),
    el('h2', {}, mark('💬'), 'Bot xabarlari, 7 kun'), el('div', { className: 'tiles' }, tile(bot.sent, 'Yetib bordi'), tile(bot.lost, 'Yetib bormadi'), bot.waiting ? tile(bot.waiting, 'Navbatda') : null),
    el('p', { className: 'note' }, `Soat ${S.clock} holati. Bir odam bir kunda bir marta sanaladi.`));
}
function plot() {
  const days = S.days, top = Math.max(...days.map(d => d.came || 0), 1), step = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000, 50000, 100000].find(s => top / s <= 3) || top, high = Math.ceil(top / step) * step;
  const box = el('div', { className: 'plot' }); for (let v = 0; v <= high; v += step) { const r = el('div', { className: 'rule' }, el('span', {}, num(v))); r.style.top = `${100 - v / high * 100}%`; box.append(r); }
  const bars = el('div', { className: 'bars', role: 'group', 'aria-label': 'Kunlar bo‘yicha kirganlar' }), said = el('div', { className: 'said' });
  const text = el('div', { 'aria-live': 'polite' }), who = el('button', { type: 'button', className: 'more' }); let at = 0;
  const arrow = (sign, name, by) => el('button', { type: 'button', className: 'step', 'aria-label': name, onclick: () => pick(at + by) }, sign), back = arrow('‹', 'Oldingi kun', -1), on = arrow('›', 'Keyingi kun', 1);
  const choose = i => {
    at = i; const d = days[i], today = d.day === S.today; [...bars.children].forEach((b, n) => b.setAttribute('aria-pressed', n === i)); back.disabled = !i; on.disabled = i === days.length - 1;
    text.replaceChildren(el('b', {}, `${date(d.day)}${today ? ', bugun' : ''}: ${d.came == null ? 'sanalmagan' : num(d.came) + ' kishi'}`), el('small', {}, d.new == null ? `xat: ${num(d.letters)}` : `yangi: ${num(d.new)}, xat: ${num(d.letters)}`));
    who.disabled = !d.came; who.textContent = 'Kimlar kirdi'; who.onclick = () => go({ day: d.day });
  };
  const pick = i => { if (days[i]) { chosen = days[i].day; choose(i); } }; said.append(back, text, on);
  days.forEach((d, i) => {
    const bar = el('i'); bar.style.height = d.came ? `max(3px, ${d.came / high * 100}%)` : '0';
    const b = el('button', { type: 'button', title: `${date(d.day)}: ${d.came ?? '–'}`, onclick: () => pick(i) }, bar, i % 7 === 1 ? el('span', { className: i === days.length - 8 ? 'near' : '' }, date(d.day, true)) : null);
    b.setAttribute('aria-label', `${date(d.day)}: ${d.came == null ? 'sanalmagan' : d.came + ' kishi'}`); bars.append(b);
  });
  const mine = days.findIndex(d => d.day === chosen); box.append(bars); choose(mine < 0 ? days.length - 1 : mine); return el('div', { className: 'card' }, box, said, who);
}
function dayPage() {
  const rows = [...S.days].reverse().filter(d => d.came != null || d.letters), partly = S.first < S.whole && S.days[0].day < S.whole;
  fill($('days'), el('h2', {}, mark('📅'), 'Kunlar bo‘yicha kirganlar'), plot(),
    el('h2', {}, mark('🗒️'), 'Jadval'), el('table', {}, el('thead', {}, el('tr', {}, ['Kun', 'Kirdi', 'Yangi', 'Xat'].map(t => el('th', { scope: 'col' }, t)))), el('tbody', {}, rows.map(d => el('tr', {}, el('td', {}, date(d.day)), [d.came, d.new, d.letters].map(n => el('td', {}, n == null ? '–' : num(n))))))),
    partly ? el('p', { className: 'note' }, `Hamma kirishlar ${date(S.whole)}dan beri sanaladi, undan oldin faqat yangi kelganlar va xat yozganlar bor.`) : null);
}

// ---------------------------------------------------------------- one person, on a sheet from below
const when = d => d === S.today ? 'bugun' : d === S.today - 1 ? 'kecha' : d ? date(d, true) : '–';
const HOLIDAYS = { 'yangi-yil': ['🎄', 'Yangi yil'], navroz: ['🌷', 'Navro‘z'], hayit: ['🌙', 'Hayit'], 'ramazon-hayiti': ['🌙', 'Ramazon hayiti'], 'qurbon-hayiti': ['🌙', 'Qurbon hayiti'], 'tugilgan-kun': ['🎂', 'Tug‘ilgan kun'] };      // a room's own word for it has only a-z
const known = r => { const [, name, year] = r.theme.match(/^(.*?)(?:-(\d{4}))?$/), words = name.replace(/-/g, ' '), [sign, title] = HOLIDAYS[name] || ['🏠', words.charAt(0).toUpperCase() + words.slice(1)]; return { sign, title: [title, year].filter(Boolean).join(' ') }; };
const holiday = r => known(r).title;
const letters = r => [el('span', {}, mark('✉️'), r.letters ? `${num(r.letters)} ta xat` : 'xat yo‘q'), r.letters ? el('span', {}, mark('👀'), `${num(r.found)} tasi topildi`) : null];
const info = (sign, name, value) => el('div', {}, el('dt', {}, mark(sign), name), el('dd', {}, value));
const under = p => [p.username && '@' + p.username, p.id ? 'ID ' + p.id : 'brauzerdan kirgan'].filter(Boolean).join(' · ');
function open(p) {
  const user = /^[A-Za-z0-9_]{3,32}$/.test(p.username) ? p.username : '', sheet = $('sheet');
  const id = p.id && el('button', { type: 'button', className: 'copy', title: 'Nusxa olish', onclick: async e => { try { await navigator.clipboard.writeText(p.id); id.textContent = 'Nusxa olindi'; setTimeout(() => { id.textContent = 'ID ' + p.id; }, 1200); } catch { getSelection().selectAllChildren(id); } } }, 'ID ' + p.id);
  fill(sheet, el('button', { type: 'button', className: 'grab', 'aria-label': 'Yopish', onclick: () => sheet.close() }),
    el('div', { className: 'head' }, face(p, 'big'), el('div', { className: 'info' }, el('h2', { id: 'who' }, el('bdi', {}, title(p))), el('span', { className: 'sub' }, user && '@' + user, user && id && ' · ', id || (user ? '' : 'Brauzerdan kirgan')))),
    el('div', { className: 'tags' }, el('span', { className: 'tag' + (p.id ? ' tg' : '') }, p.id ? '✈️ Telegram' : '🌐 Brauzer'), p.admin && el('span', { className: 'tag boss' }, '🛡️ Admin'), p.first === S.today && el('span', { className: 'tag new' }, '✨ Yangi')),
    el('dl', {}, p.real && p.name ? info('👤', 'Telegramdagi ismi', el('bdi', {}, p.real)) : null, info('📅', 'Birinchi kirgan', when(p.first)), info('👀', 'Oxirgi kirgan', when(p.last)), info('🗓️', 'Necha kun kirgan', p.days == null ? '–' : num(p.days))),
    user ? el('a', { className: 'write', href: 'https://t.me/' + user, target: '_blank', rel: 'noopener noreferrer', onclick: e => { if (inside) { e.preventDefault(); say('web_app_open_tg_link', { path_full: '/' + user }); } } }, mark('💬'), 'Telegramda yozish') : null,
    el('h3', {}, mark('🏠'), 'Xonalari', el('b', {}, num(p.rooms.length))),
    p.rooms.length ? el('ul', { className: 'list' }, p.rooms.map(r => el('li', { className: 'row' }, el('span', { className: 'sign', 'aria-hidden': 'true' }, known(r).sign), el('span', { className: 'info' }, el('span', { className: 'name' }, holiday(r)), el('span', { className: 'meta' }, letters(r), el('span', {}, mark('📅'), when(r.made))))))) : el('p', { className: 'note' }, 'Hali xona ochmagan.'));
  if (!sheet.open) { sheet.showModal(); document.documentElement.classList.add('held'); say('web_app_setup_back_button', { is_visible: true }); } sheet.scrollTop = 0;
}
$('sheet').onclose = () => { document.documentElement.classList.remove('held'); say('web_app_setup_back_button', { is_visible: false }); };
const beside = e => { const r = $('sheet').getBoundingClientRect(); return e.target === $('sheet') && (e.clientY < r.top || e.clientX < r.left || e.clientX > r.right); }; let began = false;
$('sheet').onpointerdown = e => { began = beside(e); }; $('sheet').onclick = e => { if (began && beside(e)) $('sheet').close(); };      // a tap beside it, not a name marked with the mouse

// ---------------------------------------------------------------- the two lists: people, rooms
const MORE = 'Yana ko‘rsatish', card = (p, line, meta) => el('li', {}, el('button', { type: 'button', className: 'row', onclick: () => open(p) }, face(p), el('span', { className: 'info' }, el('span', { className: 'name' }, el('bdi', {}, title(p)), p.name && p.real && [' ', el('bdi', { className: 'also' }, p.real)]), line && el('span', { className: 'sub' }, line), el('span', { className: 'meta' }, meta)), el('span', { className: 'open', 'aria-hidden': 'true' }, '›')));
const person = p => card(p, under(p), [p.first === (kin.day ?? S.today) && el('span', { className: 'tag new' }, '✨ yangi'), p.admin && el('span', { className: 'tag boss' }, '🛡️ admin'), el('span', {}, mark('👀'), when(p.last)), p.days > 1 && el('span', {}, mark('📅'), `${num(p.days)} kun`), p.rooms.length > 0 && el('span', {}, mark('🏠'), num(p.rooms.length))]);
const room = r => card(r.who, holiday(r), [letters(r), el('span', {}, mark('📅'), when(r.made))]);
let kin = { day: null, kind: '' };                                          // whom the list of people is about
const KINDS = [['', 'Hammasi'], ['today', '🔥 Bugun'], ['new', '✨ Yangi'], ['room', '🏠 Xonasi bor'], ['telegram', '✈️ Telegram'], ['browser', '🌐 Brauzer']];
function kinds() {
  const now = kin.day == null ? kin.kind : kin.day === S.today ? 'today' : null, other = now == null;
  const days = el('select', { className: other ? 'on' : '', 'aria-label': 'Boshqa kun', onchange: e => pick({ day: e.target.value ? +e.target.value : null }) }, el('option', { value: '' }, '📅 Boshqa kun'), Array.from({ length: Math.max(0, S.today - S.first) }, (_, i) => S.today - 1 - i).map(d => el('option', { value: d, selected: d === kin.day }, '📅 ' + (d === S.today - 1 ? 'Kecha' : date(d)))));
  const box = $('kinds'), held = box.contains(document.activeElement), chips = KINDS.map(([k, name]) => el('button', { type: 'button', 'aria-pressed': String(k === now), onclick: () => pick(k === 'today' ? { day: S.today } : { kind: k }) }, name)); chips.splice(2, 0, days); fill(box, chips);
  const at = box.querySelector('[aria-pressed=true], .on'); if (at) { box.scrollLeft = at.offsetLeft - box.offsetLeft - 16; if (held) at.focus({ preventScroll: true }); }
}
const pick = to => { kin = { day: null, kind: '', ...to }; kinds(); people.load(); };
const go = (to = {}) => { people.input.value = ''; show('people'); pick(to); };
function list(name, path, draw, said) {
  const box = $(name), $1 = q => box.querySelector(q), input = $1('input'), more = $1('.more'), fault = $1('.fault'), count = $1('.count'), wait = (on, text = MORE) => { busy = on; more.setAttribute('aria-disabled', on); more.textContent = text; }; let busy = false, turn = 0, page = 0, wanted = 0, listed = null, typing, tapped = false;
  const end = new IntersectionObserver(seen => { if (seen.some(e => e.isIntersecting) && !busy) load(true); }, { rootMargin: '900px' });      // the next people come before he reaches the end; the button is for a lost line
  async function load(further, same) {                                      // further: one page more; same: as many as there are now
    end.disconnect(); const asked = tapped, me = ++turn; tapped = false; const about = path() + '&find=' + encodeURIComponent(input.value.trim()); if (about !== listed) further = same = false; const next = wanted = further ? page + 1 : same ? wanted : 0; fault.textContent = ''; wait(true, further ? 'Yuklanyapti…' : MORE);
    if (about !== listed) { count.textContent = 'Yuklanyapti…'; $1('.list').classList.add('old'); }
    try {
      const r = await ask(about + '&page=' + next); if (me !== turn) return;
      if (r.today !== S.today) return void start();                         // midnight has passed
      page = next; listed = about; $1('.list').replaceChildren(...r[name].map(draw)); more.hidden = !r.more; if (r.more) end.observe(more); notice(''); count.textContent = input.value.trim() ? (r.found ? `Topildi: ${num(r.found)}` : 'Hech kim topilmadi.') : said(r);
    } catch (e) {
      if (me !== turn) return; wanted = page; if (further) { fault.textContent = e.message; if (asked) fault.scrollIntoView({ block: 'nearest' }); return; }      // said where he has just tapped; while he reads, the page stays where it is
      count.textContent = e.message; if (about !== listed) { listed = null; $1('.list').replaceChildren(); more.hidden = true; }      // not the old people under a new question
    } finally { if (me === turn) { wait(false); $1('.list').classList.remove('old'); } }
  }
  input.oninput = () => { clearTimeout(typing); typing = setTimeout(load, 250); }; more.onclick = () => { if (!busy) { tapped = true; load(true); } }; addEventListener('online', () => { if (fault.textContent && !more.hidden) end.observe(more); }); $1('form').onsubmit = e => { e.preventDefault(); clearTimeout(typing); input.blur(); load(); };
  return { load, input };
}
const guests = r => r.nameless ? `yana ${num(r.nameless)} mehmon brauzerdan, ismini aytmagan` : '';
const people = list('people', () => `people?kind=${kin.kind}${kin.day == null ? '' : '&day=' + kin.day}`, person, r => kin.day != null ? `${date(r.day)}: ${num(r.came)} kishi kirdi${r.nameless ? `, shundan ${num(r.nameless)} mehmon brauzerdan, ismini aytmagan` : ''}` : [`${num(r.found)} kishi`, kin.kind ? '' : guests(r)].filter(Boolean).join(', '));
const rooms = list('rooms', () => 'rooms?', room, r => r.found ? `${num(r.found)} ta xona` : 'Hali xona yo‘q.');

// ---------------------------------------------------------------- the four pages
const TABS = ['all', 'people', 'rooms', 'days'];
function show(name) { for (const t of TABS) { const on = t === name; $(t).hidden = !on; $('tab-' + t).setAttribute('aria-selected', on); $('tab-' + t).tabIndex = on ? 0 : -1; } scrollTo(0, 0); }
TABS.forEach((t, i) => { $('tab-' + t).onclick = () => { show(t); if (t === 'people') kinds(); }; $('tab-' + t).onkeydown = e => { const by = { ArrowRight: 1, ArrowLeft: -1 }[e.key]; if (by) { const o = TABS[(i + by + TABS.length) % TABS.length]; $('tab-' + o).click(); $('tab-' + o).focus(); } }; });
let asked = 0;
async function start(quiet) {
  asked = Date.now(); if (!LOGIN) return notice(TROUBLE.telegram_bad);
  $('again').classList.add('busy');
  try {
    S = await ask('summary'); const main = document.querySelector('main'), first = !main.classList.contains('shown');
    if (first) { main.classList.add('shown'); document.querySelector('nav').hidden = false; show('all'); }
    if (kin.day != null && kin.day > S.today) kin.day = S.today; summary(); dayPage(); kinds(); notice(''); await Promise.all([people.load(false, quiet === true), rooms.load(false, quiet === true)]);      // back from somebody's chat: a long list is as long as he left it
  } catch (e) { notice(e.message); } finally { $('again').classList.remove('busy'); }
}
$('again').onclick = () => start(true);
document.addEventListener('visibilitychange', () => { if (!document.hidden && S && Date.now() - asked > 60000) start(true); });      // back after a while: today's numbers
start();
