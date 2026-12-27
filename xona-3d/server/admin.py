"""What the owner's panel knows: how many came, who came, all in all, as it is now. Python 3.9+, standard library only. panel.py shows it on a site of its own.

It never tells what is in a letter, who wrote one without a name, or in whose room somebody was. Of a visit only the day is kept, and the people of a day stand by
the alphabet, not in the order in which they came: beside an anonymous letter in the owner's own room that would tell too much. When few come he can still guess,
and the players are told so (seenBy in web/js/texts.js).
"""
import re, time
from server import day_of

DAYS, PEOPLE = 30, 50                                                       # days in the picture, people on one page
FROM_LETTERS = 'FROM letters l JOIN rooms r ON r.id=l.room WHERE l.writer<>r.owner'      # what somebody hid for himself is not counted

class Panel:
    def __init__(self, db, config):
        self.db, self.c, self.shift = db, config, int(config.utc_offset * 3600); self.today = today = day_of(config); db.create_function('fold', 1, lambda s: (s or '').casefold())      # SQLite itself knows capitals only in English
        self.known = (f"(SELECT u.id, u.tg, u.can_write, {self.day('u.made')} first, u.name, u.tg_name, u.tg_username FROM users u WHERE u.name<>'' OR (u.tg IS NOT NULL AND u.made>0))")      # a browser that has not told a name is only counted; a line without a day is of somebody blocked who has deleted himself
    def one(self, q, *a): return self.db.execute(q, a).fetchone()[0] or 0
    def day(self, column): return f'(({column} / 1000 + {self.shift}) / 86400)'
    def since(self):
        """(first day in the count, day from which everybody is counted: see server.py)"""
        whole = self.one('PRAGMA user_version') or self.today; return min(self.one('SELECT MIN(day) FROM visits') or whole, whole), whole

    def nameless(self, day=None):
        """Guests from a browser who have not told a name: they are counted, and nothing else is known of them."""
        return self.one(f"SELECT COUNT(DISTINCT user) FROM visits WHERE {'1' if day is None else f'day={int(day)}'} AND user NOT IN (SELECT id FROM {self.known})")

    def between(self, first, last):
        """Different people, those of them who are new, and letters of these days."""
        return {'came': self.one('SELECT COUNT(DISTINCT user) FROM visits WHERE day BETWEEN ? AND ?', first, last),
                'new': self.one(f'SELECT COUNT(*) FROM {self.known} u WHERE first BETWEEN ? AND ? AND EXISTS(SELECT 1 FROM visits v WHERE v.user=u.id AND v.day BETWEEN ? AND ?)', first, last, first, last),
                'letters': self.one(f"SELECT COUNT(*) {FROM_LETTERS} AND {self.day('l.at')} BETWEEN ? AND ?", first, last)}

    def summary(self):
        today, begin = self.today, self.today - DAYS + 1; first, whole = self.since(); count = lambda q: dict(self.db.execute(q, (begin, today)).fetchall())
        came = count('SELECT day, COUNT(*) FROM visits WHERE day BETWEEN ? AND ? GROUP BY day')
        new = count(f'SELECT first, COUNT(*) FROM {self.known} u WHERE first BETWEEN ? AND ? AND EXISTS(SELECT 1 FROM visits v WHERE v.user=u.id AND v.day=first) GROUP BY first')
        letters = count(f"SELECT {self.day('l.at')} d, COUNT(*) {FROM_LETTERS} AND d BETWEEN ? AND ? GROUP BY d"); state = dict(self.db.execute('SELECT state, COUNT(*) FROM outbox GROUP BY state').fetchall())
        people, tg = self.one(f'SELECT COUNT(*) FROM {self.known}'), self.one(f'SELECT COUNT(*) FROM {self.known} WHERE tg IS NOT NULL')
        return {'today': today, 'clock': time.strftime('%H:%M', time.gmtime(time.time() + self.shift)), 'first': first, 'whole': whole,
                'day': self.between(today, today), 'week': self.between(today - 6, today), 'month': self.between(begin, today),
                'days': [{'day': d, 'came': came.get(d, 0) if d >= first else None, 'new': new.get(d, 0) if d >= first else None, 'letters': letters.get(d, 0)} for d in range(begin, today + 1)],
                'all': {'people': people, 'telegram': tg, 'browser': people - tg, 'nameless': self.nameless(), 'canWrite': self.one(f'SELECT COUNT(*) FROM {self.known} WHERE tg IS NOT NULL AND can_write=1'), 'rooms': self.one('SELECT COUNT(*) FROM rooms'),
                        'letters': self.one(f'SELECT COUNT(*) {FROM_LETTERS}'), 'found': self.one(f'SELECT COUNT(*) {FROM_LETTERS} AND l.opened IS NOT NULL')},
                'bot': {'sent': state.get('sent', 0), 'waiting': state.get('new', 0) + state.get('sending', 0), 'lost': state.get('refused', 0) + state.get('failed', 0)}}      # tidy() keeps a week of them

    def people(self, day=None, find='', page=0):
        """Of one day by the alphabet, or everybody, who came last first. All pages up to this one, in one answer: people come while the owner reads, and then a page alone would begin at another place."""
        find = re.sub(r'^id[\s:]+(?=\d+$)', '', find.strip().lstrip('@').casefold()[:64]); most = PEOPLE * (page + 1); args = []; match = ''; came = None
        if find: match = " AND (instr(fold(u.name), ?) OR instr(fold(u.tg_name), ?) OR instr(fold(u.tg_username), ?) OR CAST(u.tg AS TEXT)=?)"; args = [find] * 4
        source = f'FROM {self.known} u WHERE 1'; order = 'last DESC, fold(u.name), u.id'
        if day is not None: source = f'FROM visits d JOIN {self.known} u ON u.id=d.user WHERE d.day={int(day)}'; order = 'fold(u.name), u.id'; came = self.one('SELECT COUNT(*) FROM visits WHERE day=?', day)
        rows = self.db.execute(f'SELECT u.*, (SELECT MAX(day) FROM visits v WHERE v.user=u.id) last, (SELECT COUNT(*) FROM visits v WHERE v.user=u.id) days, EXISTS(SELECT 1 FROM rooms r WHERE r.owner=u.id) room {source}{match} ORDER BY {order} LIMIT ?', (*args, most + 1)).fetchall()
        return {'today': self.today, 'day': day, 'came': came, 'nameless': self.nameless(day), 'found': self.one(f'SELECT COUNT(*) {source}{match}', *args), 'more': len(rows) > most,
                'people': [{'name': u['name'], 'real': u['tg_name'] if u['tg_name'] != u['name'] else '', 'username': u['tg_username'], 'id': u['tg'], 'first': u['first'], 'last': u['last'], 'days': u['days'], 'room': bool(u['room'])} for u in rows[:most]]}
