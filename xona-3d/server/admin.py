"""What the owner's panel knows: how many came, who came, all in all, as it is now. Python 3.9+, standard library only. panel.py shows it on a site of its own.

It never tells what is in a letter, who wrote one without a name, or in whose room somebody was. Of a visit only the day is kept, and the people of a day stand by
the alphabet, not in the order in which they came: beside an anonymous letter in the owner's own room that would tell too much. When few come he can still guess
from them and from the number of letters in each room who wrote to whom, and the players are told so (seenBy in web/js/texts.js).
"""
import base64, re, time
from server import day_of, picture_kind

DAYS, PEOPLE, FACES = 30, 50, 16                                            # days in the picture, people on one page, pictures in one answer
FROM_LETTERS = 'FROM letters l JOIN rooms r ON r.id=l.room WHERE l.writer<>r.owner'      # what somebody hid for himself is not counted

SIGNS = str.maketrans(dict.fromkeys('ʻʼ‘’`´', "'"))                            # o‘ and g‘ are written with any of them
def fold(s): return (s or '').casefold().translate(SIGNS)

class Panel:
    def __init__(self, db, config):
        self.db, self.c, self.shift = db, config, int(config.utc_offset * 3600); self.today = today = day_of(config); db.create_function('fold', 1, fold)      # SQLite itself knows capitals only in English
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

    MORE = "(SELECT MAX(day) FROM visits v WHERE v.user=u.id) last, (SELECT COUNT(*) FROM visits v WHERE v.user=u.id) days, (SELECT f.mark FROM faces f WHERE f.user=u.id AND f.data IS NOT NULL) face"
    ROOM = "SELECT r.id, r.owner, r.theme, {day} made, (SELECT COUNT(*) FROM letters l WHERE l.room=r.id AND l.writer<>r.owner) letters, (SELECT COUNT(*) FROM letters l WHERE l.room=r.id AND l.writer<>r.owner AND l.opened IS NOT NULL) found FROM rooms r"
    @staticmethod
    def looking(find): return re.sub(r'^id[\s:]+(?=\d+$)', '', fold(find.strip().lstrip('@'))[:64])
    MATCH = " AND (instr(fold(u.name), ?) OR instr(fold(u.tg_name), ?) OR instr(fold(u.tg_username), ?) OR CAST(u.tg AS TEXT)=?)"
    @staticmethod
    def room(r): return {'theme': r['theme'], 'made': r['made'], 'letters': r['letters'], 'found': r['found']}
    def persons(self, rows):
        """Everything the owner is told of these people. face: a name for the present picture (faces gives it), it changes when the picture does."""
        ids = [u['id'] for u in rows]; rooms = {}
        for i in range(0, len(ids), 500):
            some = ids[i:i + 500]
            for r in self.db.execute(f"{self.ROOM.format(day=self.day('r.made'))} WHERE r.owner IN ({','.join('?' * len(some))}) ORDER BY 4 DESC, r.theme", some): rooms.setdefault(r['owner'], []).append(self.room(r))
        return [{'name': u['name'], 'real': u['tg_name'] if u['tg_name'] != u['name'] else '', 'username': u['tg_username'], 'id': u['tg'], 'admin': u['tg'] in self.c.admins, 'face': u['face'],       # not whether the bot may write to him: that changes when he has hidden a letter or got an answer, and would tell whose a letter without a name was
                 'first': u['first'], 'last': u['last'], 'days': u['days'], 'rooms': rooms.get(u['id'], [])} for u in rows]

    KINDS = {'new': 'u.first={today}', 'room': 'EXISTS(SELECT 1 FROM rooms r WHERE r.owner=u.id)', 'telegram': 'u.tg IS NOT NULL', 'browser': 'u.tg IS NULL'}
    def people(self, day=None, find='', page=0, kind=''):
        """Of one day by the alphabet, or everybody, who came last first. All pages up to this one, in one answer: people come while the owner reads, and then a page alone would begin at another place."""
        find = self.looking(find); most = PEOPLE * (page + 1); args = [find] * 4 if find else []; match = self.MATCH if find else ''; came = None
        if kind in self.KINDS: match += f' AND {self.KINDS[kind].format(today=self.today)}'
        source = f'FROM {self.known} u WHERE 1'; order = 'last DESC, fold(u.name), u.id'
        if day is not None: source = f'FROM visits d JOIN {self.known} u ON u.id=d.user WHERE d.day={int(day)}'; order = 'fold(u.name), u.id'; came = self.one('SELECT COUNT(*) FROM visits WHERE day=?', day)
        rows = self.db.execute(f'SELECT u.*, {self.MORE} {source}{match} ORDER BY {order} LIMIT ?', (*args, most + 1)).fetchall()
        return {'today': self.today, 'day': day, 'came': came, 'nameless': self.nameless(day), 'found': self.one(f'SELECT COUNT(*) {source}{match}', *args), 'more': len(rows) > most, 'people': self.persons(rows[:most])}

    def rooms(self, find='', page=0):
        """Every room with its owner and how many letters there are, the newest day first; within a day by the alphabet. Not what the owner calls it, nor who was there."""
        find = self.looking(find); most = PEOPLE * (page + 1); args = [find] * 4 if find else []; match = self.MATCH if find else ''; people = f"(SELECT u.id, u.tg, u.can_write, {self.day('u.made')} first, u.name, u.tg_name, u.tg_username FROM users u)"
        rows = self.db.execute(f"SELECT r.* FROM ({self.ROOM.format(day=self.day('r.made'))}) r JOIN {people} u ON u.id=r.owner WHERE 1{match} ORDER BY r.made DESC, fold(u.name), r.id LIMIT ?", (*args, most + 1)).fetchall(); owners = list(dict.fromkeys(r['owner'] for r in rows[:most])); who = {}
        for i in range(0, len(owners), 500):
            some = self.db.execute(f"SELECT u.*, {self.MORE} FROM {people} u WHERE u.id IN ({','.join('?' * len(owners[i:i + 500]))})", owners[i:i + 500]).fetchall(); who.update(zip([u['id'] for u in some], self.persons(some)))
        for w in who.values():
            if not w['id'] and not w['name']: w.update(first=None, last=None, days=None)      # a guest without a name is only counted: his first day may be that of a letter without a name
        return {'today': self.today, 'found': self.one(f'SELECT COUNT(*) FROM rooms r JOIN {people} u ON u.id=r.owner WHERE 1{match}', *args), 'more': len(rows) > most, 'rooms': [{**self.room(r), 'who': who[r['owner']]} for r in rows[:most]]}

    def faces(self, of):
        """The pictures of these Telegram ids, ready for the page. Somebody without one is not in the answer."""
        ids = [int(x) for x in of.split(',')[:FACES] if re.fullmatch(r'[0-9]{1,16}', x)]
        rows = self.db.execute(f"SELECT u.tg, f.data FROM faces f JOIN users u ON u.id=f.user WHERE u.made>0 AND f.data IS NOT NULL AND u.tg IN ({','.join('?' * len(ids))})", ids).fetchall()
        return {'faces': {str(r['tg']): f"data:image/{picture_kind(r['data'])};base64,{base64.b64encode(r['data']).decode()}" for r in rows if picture_kind(r['data'])}}
