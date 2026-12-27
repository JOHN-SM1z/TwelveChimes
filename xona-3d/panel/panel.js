// The owner's panel. Telegram's sign-in (behind the # of the address) goes to the server with every question; without it there is nothing to see here.
// Whatever people call themselves is written as text only, never as HTML.
const $ = id => document.getElementById(id), MONTHS = 'yanvar fevral mart aprel may iyun iyul avgust sentabr oktabr noyabr dekabr'.split(' '), SHORT = 'yan fev mar apr may iyn iyl avg sen okt noy dek'.split(' ');
const signed = new URLSearchParams(location.hash.slice(1)), LOGIN = signed.getAll('tgWebAppData').length === 1 ? signed.get('tgWebAppData') : '';
const el = (tag, props = {}, ...kids) => { const e = document.createElement(tag); for (const [k, v] of Object.entries(props)) k in e ? e[k] = v : e.setAttribute(k, v); e.append(...kids.filter(k => k != null && k !== '')); return e; };
const date = (day, short) => { const d = new Date(day * 864e5); return `${d.getUTCDate()}-${(short ? SHORT : MONTHS)[d.getUTCMonth()]}`; };
const num = n => String(n).replace(/\B(?=(\d{3})+$)/g, '\u00a0');
let S = null, chosen = null;                                                // the numbers, and the day the owner has tapped himself

// ---------------------------------------------------------------- Telegram around us: its colours, and the few words it needs to hear
function say(event, data = {}) {
  try {
    if (window.TelegramWebviewProxy) window.TelegramWebviewProxy.postEvent(event, JSON.stringify(data));
    else if (window.external && 'notify' in window.external) window.external.notify(JSON.stringify({ eventType: event, eventData: data }));
    else if (window.parent !== window) window.parent.postMessage(JSON.stringify({ eventType: event, eventData: data }), 'https://web.telegram.org');
  } catch { /* an old Telegram */ }
}
const inside = !!(window.TelegramWebviewProxy || (window.external && 'notify' in window.external) || window.parent !== window);
function dress(theme) {
  const bg = /^#[0-9a-f]{6}$/i.test(theme?.bg_color || '') ? theme.bg_color : null, light = bg && [1, 3, 5].reduce((s, i, n) => s + parseInt(bg.slice(i, i + 2), 16) * [.3, .59, .11][n], 0);
  const dark = bg ? light < 128 : matchMedia('(prefers-color-scheme: dark)').matches; document.documentElement.classList.toggle('dark', dark);
  const page = dark ? '#101214' : '#f4f4f2'; say('web_app_set_header_color', { color: page }); say('web_app_set_background_color', { color: page });
}
let theme = null; try { theme = JSON.parse(signed.get('tgWebAppThemeParams')); } catch { /* none */ }
say('web_app_ready'); say('web_app_expand'); dress(theme);
const heard = (type, data) => { if (type === 'theme_changed') dress(data?.theme_params); };
addEventListener('message', e => { if (e.origin !== 'https://web.telegram.org') return; try { const m = JSON.parse(e.data); heard(m.eventType, m.eventData); } catch { /* not for us */ } });
window.Telegram = { WebView: { receiveEvent: heard } }; window.TelegramGameProxy = { receiveEvent: heard }; window.TelegramGameProxy_receiveEvent = heard;      // the names under which its different apps call the page

// ---------------------------------------------------------------- questions to the server
const TROUBLE = { telegram_old: 'Panel ancha oldin ochilgan.\nUni yoping va botdan qaytadan oching.', telegram_bad: 'Panel faqat Telegram botdan ochiladi.', not_admin: 'Bu panel siz uchun ochiq emas.', too_fast: 'Biroz kutib, qaytadan urinib ko‘ring.', line: 'Internetga ulanib bo‘lmadi.\nQaytadan urinib ko‘ring.' };
async function ask(path) {
  let r; const stop = new AbortController(), t = setTimeout(() => stop.abort(), 15000);
  try { r = await fetch('api/' + path, { headers: { Authorization: 'tma ' + LOGIN }, cache: 'no-store', credentials: 'omit', signal: stop.signal }); if (r.ok) return await r.json(); } catch { throw new Error(TROUBLE.line); } finally { clearTimeout(t); }
  const { error } = await r.json().catch(() => ({})); throw new Error(TROUBLE[error] || 'Hozir javob kelmadi.\nQaytadan urinib ko‘ring.');
}
const notice = text => { $('notice').textContent = text; };

// ---------------------------------------------------------------- all in all
const tile = (title, n) => el('div', { className: 'tile' }, el('p', {}, title), el('strong', {}, num(n.came)), el('p', {}, `yangi: ${num(n.new)}`), el('p', {}, `xat: ${num(n.letters)}`));
const line = (name, value, small) => el('div', {}, el('dt', {}, name), el('dd', {}, num(value), small ? el('small', {}, small) : null));
function plot() {
  const days = S.days, top = Math.max(...days.map(d => d.came || 0), 1), step = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000, 50000, 100000].find(s => top / s <= 3) || top, high = Math.ceil(top / step) * step;
  const box = el('div', { className: 'plot' }); for (let v = 0; v <= high; v += step) { const r = el('div', { className: 'rule' }, el('span', {}, num(v))); r.style.top = `${100 - v / high * 100}%`; box.append(r); }
  const bars = el('div', { className: 'bars', role: 'group', 'aria-label': 'Kunlar bo‘yicha kirganlar' }), said = el('div', { className: 'said' });
  const text = el('div', { 'aria-live': 'polite' }), who = el('button', { type: 'button', className: 'open' }); let at = 0;
  const arrow = (sign, name, by) => el('button', { type: 'button', className: 'step', 'aria-label': name, onclick: () => pick(at + by) }, sign), back = arrow('‹', 'Oldingi kun', -1), on = arrow('›', 'Keyingi kun', 1);
  const choose = i => {
    at = i; const d = days[i], today = d.day === S.today; [...bars.children].forEach((b, n) => b.setAttribute('aria-pressed', n === i)); back.disabled = !i; on.disabled = i === days.length - 1;
    text.replaceChildren(el('b', {}, `${date(d.day)}${today ? ', bugun' : ''}: ${d.came == null ? 'sanalmagan' : num(d.came) + ' kishi'}`), el('small', {}, d.new == null ? `xat: ${num(d.letters)}` : `yangi: ${num(d.new)}, xat: ${num(d.letters)}`));
    who.disabled = !d.came; who.textContent = 'Kimlar kirdi'; who.onclick = () => { $('day').value = d.day; $('find').value = ''; show('people'); people(); };
  };
  const pick = i => { if (days[i]) { chosen = days[i].day; choose(i); } }; said.append(back, text, on);
  days.forEach((d, i) => {
    const bar = el('i'); bar.style.height = d.came ? `max(3px, ${d.came / high * 100}%)` : '0';
    const b = el('button', { type: 'button', title: `${date(d.day)}: ${d.came ?? '–'}`, onclick: () => pick(i) }, bar, i % 7 === 1 ? el('span', { className: i === days.length - 8 ? 'near' : '' }, date(d.day, true)) : null);
    b.setAttribute('aria-label', `${date(d.day)}: ${d.came == null ? 'sanalmagan' : d.came + ' kishi'}`); bars.append(b);
  });
  const mine = days.findIndex(d => d.day === chosen); box.append(bars); choose(mine < 0 ? days.length - 1 : mine); return el('div', { className: 'card' }, box, said, who);
}
function table() {
  const rows = [...S.days].reverse().filter(d => d.came != null || d.letters);
  return el('details', { open: !!document.querySelector('#all details')?.open }, el('summary', {}, 'Jadval ko‘rinishida'), el('table', {}, el('thead', {}, el('tr', {}, ...['Kun', 'Kirdi', 'Yangi', 'Xat'].map(t => el('th', { scope: 'col' }, t)))),
    el('tbody', {}, ...rows.map(d => el('tr', {}, el('td', {}, date(d.day)), ...[d.came, d.new, d.letters].map(n => el('td', {}, n == null ? '–' : num(n))))))));
}
function summary() {
  const { all, bot } = S, partly = S.first < S.whole && S.days[0].day < S.whole;
  $('all').replaceChildren(el('div', { className: 'tiles' }, tile('Bugun kirdi', S.day), tile('7 kunda', S.week), tile('30 kunda', S.month)),
    el('h2', {}, 'Kunlar bo‘yicha kirganlar'), plot(), table(),
    el('h2', {}, 'Hammasi'), el('dl', {}, line('Odamlar', all.people, `Telegram: ${num(all.telegram)}, brauzer: ${num(all.browser)}`), all.nameless ? line('Ismini aytmagan mehmonlar', all.nameless, 'brauzerdan') : null, line('Bot yoza oladi', all.canWrite), line('Xonalar', all.rooms), line('Xatlar', all.letters, `topilgani: ${num(all.found)}`)),
    el('h2', {}, 'Bot xabarlari, 7 kun'), el('dl', {}, line('Yetib bordi', bot.sent), bot.waiting ? line('Navbatda', bot.waiting) : null, line('Yetib bormadi', bot.lost)),
    el('p', { className: 'note' }, `Bir odam bir kunda bir marta sanaladi. ${partly ? `Hamma kirishlar ${date(S.whole)}dan beri sanaladi, undan oldin faqat yangi kelganlar va xat yozganlar bor. ` : ''}Soat ${S.clock} holati.`));
}

// ---------------------------------------------------------------- who
let turn = 0, page = 0, listed = ''; const MORE = 'Yana ko‘rsatish';               // listed: whom the list on the screen is about
const when = d => d === S.today ? 'bugun' : d === S.today - 1 ? 'kecha' : d ? date(d, true) : '';
function person(p, day) {
  const user = /^[A-Za-z0-9_]{3,32}$/.test(p.username) ? el('a', { href: `https://t.me/${p.username}`, target: '_blank', rel: 'noopener noreferrer', onclick: e => { if (inside) { e.preventDefault(); say('web_app_open_tg_link', { path_full: '/' + p.username }); } } }, '@' + p.username) : null;
  const under = (...what) => { const some = what.filter(Boolean); return some.length ? el('small', {}, ...some.flatMap((x, i) => i ? [', ', x] : [x])) : null; }, fresh = p.first === (day || S.today);
  return el('li', {}, el('div', {}, el('b', {}, el('bdi', {}, p.name || p.real || 'Ismsiz')), under(user, p.name && p.real && el('bdi', {}, p.real)), under(p.id ? `ID ${p.id}` : 'brauzerdan', p.room && 'xonasi bor')),
    el('div', { className: 'when' }, day ? (fresh ? 'yangi' : '') : when(p.last), day ? null : el('small', {}, p.days > 1 ? `${p.days} kun kirgan` : fresh ? 'yangi' : '')));
}
async function people(more, same) {                                          // more: one page further; same: as many as there are now
  const me = ++turn, day = $('day').value, find = $('find').value.trim(), about = `${day} ${find}`; if (about !== listed) more = same = false; const next = more ? page + 1 : same ? page : 0; $('fault').textContent = ''; $('more').disabled = true; $('more').textContent = more ? 'Yuklanyapti…' : MORE;
  try {
    const r = await ask(`people?page=${next}&find=${encodeURIComponent(find)}${day ? '&day=' + day : ''}`); if (me !== turn) return;
    if (r.today !== S.today) return void load();                              // midnight has passed
    page = next; listed = about;
    const rows = r.people.map(p => person(p, r.day)); $('list').replaceChildren(...rows); $('more').hidden = !r.more; notice('');
    $('count').textContent = find ? (r.found ? `Topildi: ${num(r.found)}` : 'Hech kim topilmadi.') : day ? `${date(+day)}: ${num(r.came)} kishi kirdi${r.nameless ? `, shundan ${num(r.nameless)} mehmon brauzerdan, ismini aytmagan` : ''}`
      : `${num(r.found)} kishi${r.nameless ? `, yana ${num(r.nameless)} mehmon brauzerdan, ismini aytmagan` : ''}`;
  } catch (e) { if (me === turn) more ? $('fault').textContent = e.message : notice(e.message); }      // said where he has just tapped
  finally { if (me === turn) { $('more').disabled = false; $('more').textContent = MORE; } }
}
function dayList() {
  const now = $('day').value; $('day').replaceChildren(el('option', { value: '' }, 'Hamma kunlar'), ...Array.from({ length: S.today - S.first + 1 }, (_, i) => S.today - i).map(d => el('option', { value: d }, d === S.today ? 'Bugun' : d === S.today - 1 ? 'Kecha' : date(d))));
  $('day').value = now; if ($('day').selectedIndex < 0) $('day').value = '';
}

// ---------------------------------------------------------------- the two pages
const TABS = ['all', 'people'];
function show(name) { for (const t of TABS) { const on = t === name; $(t).hidden = !on; $('tab-' + t).setAttribute('aria-selected', on); $('tab-' + t).tabIndex = on ? 0 : -1; } scrollTo(0, 0); }
TABS.forEach((t, i) => { $('tab-' + t).onclick = () => show(t); $('tab-' + t).onkeydown = e => { if (e.key === 'ArrowRight' || e.key === 'ArrowLeft') { const o = TABS[1 - i]; show(o); $('tab-' + o).focus(); } }; });
let asked = 0;
async function load(quiet) {
  asked = Date.now(); if (!LOGIN) return notice(TROUBLE.telegram_bad);
  $('again').classList.add('busy');
  try {
    S = await ask('summary'); const first = !document.querySelector('main').classList.contains('shown');
    if (first) { document.querySelector('main').classList.add('shown'); document.querySelector('nav').hidden = false; show('all'); }
    summary(); dayList(); notice(''); await people(false, quiet === true);      // back from somebody's chat: a long list is as long as he left it
  } catch (e) { notice(e.message); } finally { $('again').classList.remove('busy'); }
}
let typing; $('find').oninput = () => { clearTimeout(typing); typing = setTimeout(people, 250); }; $('day').onchange = () => people(); $('more').onclick = () => people(true);
document.querySelector('form').onsubmit = e => { e.preventDefault(); $('find').blur(); people(); }; $('again').onclick = () => load();
document.addEventListener('visibilitychange', () => { if (!document.hidden && S && Date.now() - asked > 60000) load(true); });      // back after a while: today's numbers
load();
