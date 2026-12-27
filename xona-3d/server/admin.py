"""The owner's panel inside the bot: how many came, who came, all in all. Python 3.9+, standard library only.

Only the Telegram ids in ADMIN_IDS get it (bot.py asks before every answer). It never shows what is in a letter, who wrote one without a name, or in whose
room somebody was. The owner has a room too, so he must not find out by looking here before and after an anonymous letter: of a visit only the day is kept,
the people of a day stand by the alphabet, and today there are only numbers. Names come when the day is over.
"""
import html, re, time
from server import day_of

MONTHS = 'yanvar fevral mart aprel may iyun iyul avgust sentabr oktabr noyabr dekabr'.split(); SHORT = 'yan fev mar apr may iyn iyl avg sen okt noy dek'.split()
DAYS, PEOPLE = 14, 15                                                       # on one page
ASK = re.compile(r'a:(now|days|who|all)(?::(\d{1,6}))?(?::(\d{1,4}))?')      # days as their number since 1970: an old button still opens what is written on it
LATER = 'Bugun kirganlarning ismi ertaga chiqadi. Shu kunning o‘zida chiqsa, anonim xatni kim yozgani bilinib qolardi.'

def date(day, short=False): t = time.gmtime(day * 86400); return f'{t.tm_mday}-{(SHORT if short else MONTHS)[t.tm_mon - 1]}'
def button(text, data): return {'text': text, 'callback_data': data}
def bold(text): return f'<b>{text}</b>'
def plain(name): return html.escape(re.sub(r'[@/]+|(?<=\S)\.(?=\S)', ' ', name).strip())      # a name is only a name: nothing in it can become a link

class Panel:
    def __init__(self, db, config): self.db, self.c, self.shift = db, config, int(config.utc_offset * 3600)
    def one(self, q, *a): return self.db.execute(q, a).fetchone()[0] or 0
    def day(self, column): return f'(({column} / 1000 + {self.shift}) / 86400)'
    def since(self):
        """(first day in the count, day from which everybody is counted: see server.py)"""
        whole = self.one('PRAGMA user_version') or day_of(self.c); return min(self.one('SELECT MIN(day) FROM visits') or whole, whole), whole

    def page(self, data):
        """(text as HTML, rows of buttons) for what a button of the panel carries, or None when it carries nothing of ours."""
        m = ASK.fullmatch(data or '')
        if not m: return None
        a, b = int(m.group(2) or 0), int(m.group(3) or 0); return {'now': self.now, 'days': lambda: self.days(a), 'who': lambda: self.who(a, b), 'all': lambda: self.all(a)}[m.group(1)]()

    def between(self, first, last):
        """Different people, those of them who are new, and letters of these days."""
        return (self.one('SELECT COUNT(DISTINCT user) FROM visits WHERE day BETWEEN ? AND ?', first, last), self.one(f"SELECT COUNT(*) FROM users u WHERE name<>'' AND {self.day('made')} BETWEEN ? AND ? AND EXISTS(SELECT 1 FROM visits v WHERE v.user=u.id AND v.day BETWEEN ? AND ?)", first, last, first, last),
                self.one(f"SELECT COUNT(*) FROM letters l JOIN rooms r ON r.id=l.room WHERE l.writer<>r.owner AND {self.day('l.at')} BETWEEN ? AND ?", first, last))

    def now(self):
        today = day_of(self.c); first, whole = self.since(); clock = time.strftime('%H:%M', time.gmtime(time.time() + self.shift)); out = [bold('Momiq: boshqaruv paneli'), f'{date(today)}, soat {clock}']
        for title, begin in (('Bugun', today), ('So‘nggi 7 kun', today - 6)):
            came, new, letters = self.between(begin, today); out += ['', bold(title), f'Kirdi: {came} kishi', f'Shundan yangi: {new}', f'Yashirilgan xatlar: {letters}']
        people, tg, write = self.one("SELECT COUNT(*) FROM users WHERE name<>''"), self.one("SELECT COUNT(*) FROM users WHERE name<>'' AND tg IS NOT NULL"), self.one('SELECT COUNT(*) FROM users WHERE tg IS NOT NULL AND can_write=1')
        letters = 'FROM letters l JOIN rooms r ON r.id=l.room WHERE l.writer<>r.owner'; state = lambda *s: self.one(f"SELECT COUNT(*) FROM outbox WHERE state IN ({','.join('?' * len(s))})", *s)
        out += ['', bold('Hammasi'), f'Odamlar: {people} (Telegram: {tg}, brauzer: {people - tg})', f'Bot yoza oladi: {write} kishiga', f'Xonalar: {self.one("SELECT COUNT(*) FROM rooms")}',
                f'Xatlar: {self.one("SELECT COUNT(*) " + letters)}, topilgani: {self.one("SELECT COUNT(*) " + letters + " AND l.opened IS NOT NULL")}']
        waits, lost = state('new', 'sending'), state('refused', 'failed'); out += ['', bold('Bot xabarlari, 7 kun'), f'Yetib bordi: {state("sent")}' + (f', navbatda: {waits}' if waits else '') + (f', yetib bormadi: {lost}' if lost else '')]
        if first < whole and today - 6 < whole: out += ['', f'<i>Hamma kirishlar {date(whole)}dan beri sanaladi. Undan oldingi kunlarda faqat yangi kelganlar va xat yozganlar bor.</i>']
        return '\n'.join(out), [[button('Kunlar bo‘yicha', 'a:days:0'), button('Kimlar kirdi', 'a:who:0:0')], [button('Yangilash', 'a:now')]]

    def days(self, last):
        """Two weeks up to the day `last` (0: today)."""
        today = day_of(self.c); last = min(last or today, today); first, whole = self.since(); begin = last - DAYS + 1; rows = ['kun     kirdi  yangi   xat']
        for d in range(last, begin - 1, -1): came, new, letters = self.between(d, d); rows.append(f'{date(d, True):<7}{came if d >= first else "-":>6}{new if d >= first else "-":>7}{letters:>6}')
        text = f'{bold("Kunlar bo‘yicha")}\n{date(begin)} – {date(last)}\n\n<pre>{chr(10).join(rows)}</pre>\nKirdi: o‘yinni yoki botni ochganlar. Bir odam bir kunda bir marta sanaladi.' + (f'\n{date(whole)}gacha faqat yangi kelganlar va xat yozganlar sanalgan.' if begin < whole and first < whole else '')
        turn = ([button('‹ Oldinroq', f'a:days:{begin - 1}')] if begin > first else []) + ([button('Keyinroq ›', f'a:days:{min(today, last + DAYS)}')] if last < today else [])
        return text, ([turn] if turn else []) + [[button('Kimlar kirdi', 'a:who:0:0'), button('Umumiy', 'a:now')]]

    @staticmethod
    def person(u):
        """His name in the game, and what Telegram calls him."""
        name, real = plain(u['name']) or 'Ismsiz', plain(u['tg_name'])
        if u['tg'] is None: return f'{name} (brauzer)'
        more = [x for x in (real if real != name else '', '@' + u['tg_username'] if u['tg_username'] else '') if x]
        return (name if u['tg_username'] else f'<a href="tg://user?id={u["tg"]}">{name}</a>') + (f' ({", ".join(more)})' if more else '')      # without a username the name opens his account, where Telegram allows it

    def who(self, d, page):
        """The people of one day (0: the last one with names). Today only how many."""
        today = day_of(self.c); came = lambda d: self.one('SELECT COUNT(*) FROM visits WHERE day=?', d); d = min(d, today) if d else today - 1 if came(today - 1) else today; n = came(d); first, whole = self.since(); which = {today: 'bugun, ', today - 1: 'kecha, '}.get(d, '')
        out = [bold('Kimlar kirdi'), f'{which}{date(d)}: {n} kishi', '']; rows = []
        if d == today: out.append(LATER if n else 'Bugun hali hech kim kirmadi.')
        else:
            named = "FROM visits v JOIN users u ON u.id=v.user WHERE v.day=? AND u.name<>''"; known = self.one('SELECT COUNT(*) ' + named, d)
            rows = self.db.execute(f"SELECT u.*, {self.day('u.made')} first {named} ORDER BY u.name COLLATE NOCASE, u.id LIMIT ? OFFSET ?", (d, PEOPLE + 1, page * PEOPLE)).fetchall()
            out += [f'{page * PEOPLE + i}. {self.person(u)}{", yangi" if u["first"] == d else ""}' for i, u in enumerate(rows[:PEOPLE], 1)]
            if n > known and len(rows) <= PEOPLE: out.append(f'{"Yana " if known else ""}{n - known} kishi kirib, ismini yozmagan.')
            if not n: out.append('Bu kuni hech kim kirmagan.' if d >= whole else 'Bu kuni kirganlar sanalmagan.')
        turn = ([button(f'‹ {date(d - 1)}', f'a:who:{d - 1}:0')] if d > first else []) + ([button(f'{date(d + 1)} ›', f'a:who:{d + 1}:0')] if d < today else [])
        return '\n'.join(out), [r for r in (self.pages(f'a:who:{d}', page, len(rows)), turn, [button('Hamma odamlar', 'a:all:0'), button('Umumiy', 'a:now')]) if r]

    def all(self, page):
        """Everybody up to yesterday, who came last first."""
        today = day_of(self.c); old = f"u.name<>'' AND {self.day('u.made')}<{today}"; n, new = self.one(f'SELECT COUNT(*) FROM users u WHERE {old}'), self.one(f"SELECT COUNT(*) FROM users u WHERE u.name<>'' AND NOT ({old})")
        rows = self.db.execute(f'SELECT u.*, (SELECT MAX(day) FROM visits v WHERE v.user=u.id AND day<{today}) last, (SELECT COUNT(*) FROM visits v WHERE v.user=u.id AND day<{today}) days, EXISTS(SELECT 1 FROM rooms r WHERE r.owner=u.id) room FROM users u WHERE {old} ORDER BY last DESC, u.name COLLATE NOCASE, u.id LIMIT ? OFFSET ?', (PEOPLE + 1, page * PEOPLE)).fetchall()
        when = lambda d: 'kecha kirgan' if d == today - 1 else f'oxirgi kirgani {date(d)}' if d else 'kirgani sanalmagan'
        out = [bold('Hamma odamlar'), f'{n} kishi, kechagi kungacha', ''] + [f'{page * PEOPLE + i}. {self.person(u)}: {when(u["last"])}' + (f', jami {u["days"]} kun' if u['days'] > 1 else '') + (', xonasi bor' if u['room'] else '') for i, u in enumerate(rows[:PEOPLE], 1)]
        if new: out += ([''] if n else []) + [f'Bugun yana {new} kishi qo‘shildi, ularning ismi ertaga chiqadi.']
        return '\n'.join(out), [r for r in (self.pages('a:all', page, len(rows)), [button('Kun bo‘yicha', 'a:who:0:0'), button('Umumiy', 'a:now')]) if r]

    @staticmethod
    def pages(data, page, n): return ([button('‹ Oldingi 15 ta', f'{data}:{page - 1}')] if page else []) + ([button('Keyingi 15 ta ›', f'{data}:{page + 1}')] if n > PEOPLE else [])
