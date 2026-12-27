"""What the owner's panel knows: how many came, who came, all in all. Python 3.9+, standard library only. panel.py shows it on a site of its own.

It never tells what is in a letter, who wrote one without a name, or in whose room somebody was. The owner has a room too, so he must not find out by looking
here before and after an anonymous letter: of a visit only the day is kept, the people of a day stand by the alphabet, and of today there are two numbers, how
many came and how many letters. Everything else, also names that change and all other sums, stands as it was when yesterday ended.
"""
import time
from server import day_of

DAYS, PEOPLE = 30, 50                                                       # days in the picture, people on one page
FROM_LETTERS = 'FROM letters l JOIN rooms r ON r.id=l.room WHERE l.writer<>r.owner'      # what somebody hid for himself is not counted

class Panel:
    def __init__(self, db, config):
        self.db, self.c, self.shift = db, config, int(config.utc_offset * 3600); self.today = today = day_of(config); db.create_function('fold', 1, lambda s: (s or '').casefold())      # SQLite itself knows capitals only in English
        self.known = (f"(SELECT u.id, u.tg, COALESCE(s.can_write, u.can_write) can_write, {self.day('u.made')} first, COALESCE(s.name, u.name) name, COALESCE(s.tg_name, u.tg_name) tg_name, COALESCE(s.tg_username, u.tg_username) tg_username "
                      f"FROM users u LEFT JOIN shown s ON s.user=u.id AND s.day={today} WHERE {self.day('u.made')}<{today} AND COALESCE(s.name, u.name)<>'')")      # everybody with a name, as he was known when yesterday ended (see before_change() in server.py)
    def one(self, q, *a): return self.db.execute(q, a).fetchone()[0] or 0
    def day(self, column): return f'(({column} / 1000 + {self.shift}) / 86400)'
    def since(self):
        """(first day in the count, day from which everybody is counted: see server.py)"""
        whole = self.one('PRAGMA user_version') or self.today; return min(self.one('SELECT MIN(day) FROM visits') or whole, whole), whole

    def between(self, first, last):
        """Different people, those of them who are new, and letters of these days. New ones are told when the day is over."""
        return {'came': self.one('SELECT COUNT(DISTINCT user) FROM visits WHERE day BETWEEN ? AND ?', first, last),
                'new': None if last >= self.today else self.one(f'SELECT COUNT(*) FROM {self.known} u WHERE first BETWEEN ? AND ? AND EXISTS(SELECT 1 FROM visits v WHERE v.user=u.id AND v.day BETWEEN ? AND ?)', first, last, first, last),
                'letters': self.one(f"SELECT COUNT(*) {FROM_LETTERS} AND {self.day('l.at')} BETWEEN ? AND ?", first, last)}

    def summary(self):
        today, begin = self.today, self.today - DAYS + 1; first, whole = self.since(); count = lambda q: dict(self.db.execute(q, (begin, today)).fetchall())
        came = count('SELECT day, COUNT(*) FROM visits WHERE day BETWEEN ? AND ? GROUP BY day')
        new = count(f'SELECT first, COUNT(*) FROM {self.known} u WHERE first BETWEEN ? AND ? AND EXISTS(SELECT 1 FROM visits v WHERE v.user=u.id AND v.day=first) GROUP BY first')
        letters = count(f"SELECT {self.day('l.at')} d, COUNT(*) {FROM_LETTERS} AND d BETWEEN ? AND ? GROUP BY d"); state = dict(self.db.execute('SELECT state, COUNT(*) FROM outbox GROUP BY state').fetchall())
        people, tg = self.one(f'SELECT COUNT(*) FROM {self.known}'), self.one(f'SELECT COUNT(*) FROM {self.known} WHERE tg IS NOT NULL'); before = f"AND {self.day('l.at')}<{today}"
        return {'today': today, 'clock': time.strftime('%H:%M', time.gmtime(time.time() + self.shift)), 'first': first, 'whole': whole,
                'day': self.between(today, today), 'week': self.between(today - 7, today - 1), 'month': self.between(today - DAYS, today - 1),      # if today were in them, the three together would tell since when somebody has been away
                'days': [{'day': d, 'came': came.get(d, 0) if d >= first else None, 'new': new.get(d, 0) if first <= d < today else None, 'letters': letters.get(d, 0)} for d in range(begin, today + 1)],
                'all': {'people': people, 'telegram': tg, 'browser': people - tg, 'canWrite': self.one(f'SELECT COUNT(*) FROM {self.known} WHERE tg IS NOT NULL AND can_write=1'), 'rooms': self.one(f"SELECT COUNT(*) FROM rooms WHERE {self.day('made')}<{today}"),
                        'letters': self.one(f'SELECT COUNT(*) {FROM_LETTERS} {before}'), 'found': self.one(f'SELECT COUNT(*) {FROM_LETTERS} {before} AND {self.day("l.opened")}<{today}')},
                'bot': {'sent': state.get('sent', 0), 'waiting': state.get('new', 0) + state.get('sending', 0), 'lost': state.get('refused', 0) + state.get('failed', 0)}}      # tidy() keeps a week of them

    @staticmethod
    def person(u):
        """His name in the game, and what Telegram calls him."""
        return {'name': u['name'], 'real': u['tg_name'] if u['tg_name'] != u['name'] else '', 'username': u['tg_username'], 'telegram': u['tg'] is not None}

    def people(self, day=None, find='', page=0):
        """Of one day by the alphabet, or everybody up to yesterday, who came last first."""
        today = self.today; find = find.strip().lstrip('@').casefold()[:64]; args = []; match = ''
        if find: match = " AND (instr(fold(u.name), ?) OR instr(fold(u.tg_name), ?) OR instr(fold(u.tg_username), ?))"; args = [find] * 3
        if day is not None:
            came = self.one('SELECT COUNT(*) FROM visits WHERE day=?', day)
            if day >= today: return {'today': today, 'day': day, 'came': came if day == today else 0, 'later': day == today, 'nameless': 0, 'found': 0, 'people': [], 'more': False}
            named = f'FROM visits v JOIN {self.known} u ON u.id=v.user WHERE v.day=?'
            rows = self.db.execute(f"SELECT u.* {named}{match} ORDER BY fold(u.name), u.id LIMIT ? OFFSET ?", (day, *args, PEOPLE + 1, page * PEOPLE)).fetchall()
            return {'today': today, 'day': day, 'came': came, 'later': False, 'nameless': came - self.one('SELECT COUNT(*) ' + named, day), 'found': self.one(f'SELECT COUNT(*) {named}{match}', day, *args), 'people': [{**self.person(u), 'new': u['first'] == day} for u in rows[:PEOPLE]], 'more': len(rows) > PEOPLE}
        rows = self.db.execute(f"SELECT u.*, (SELECT MAX(day) FROM visits v WHERE v.user=u.id AND day<{today}) last, (SELECT COUNT(*) FROM visits v WHERE v.user=u.id AND day<{today}) days, EXISTS(SELECT 1 FROM rooms r WHERE r.owner=u.id AND {self.day('r.made')}<{today}) room "
                               f'FROM {self.known} u WHERE 1{match} ORDER BY last DESC, fold(u.name), u.id LIMIT ? OFFSET ?', (*args, PEOPLE + 1, page * PEOPLE)).fetchall()
        return {'today': today, 'day': None, 'found': self.one(f'SELECT COUNT(*) FROM {self.known} u WHERE 1{match}', *args),
                'people': [{**self.person(u), 'last': u['last'], 'days': u['days'], 'room': bool(u['room'])} for u in rows[:PEOPLE]], 'more': len(rows) > PEOPLE}
