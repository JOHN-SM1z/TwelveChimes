#!/usr/bin/env python3
"""Rooms and hidden letters: the small server of the game. Python 3.9+, standard library only.

  python3 server/server.py                   -> http://127.0.0.1:8124  (web/ and /api/)
  python3 server/server.py --backup FOLDER   -> a safe copy of the database while the server runs, one file per weekday

One process, one asyncio loop: a waiting browser costs a few KB, not a thread. All SQLite work runs in ONE worker thread, so every
request is one short transaction and the loop never waits for the disk. Settings: environment or server/.env (see .env.example).
Nothing about letters, names, secrets or room ids is ever written to the log.
"""
import asyncio, base64, collections, concurrent.futures, gzip, hashlib, hmac, html, ipaddress, json, math, os, random, re, secrets, signal, socket, sqlite3, stat, sys, time, unicodedata
from email.utils import formatdate
from urllib.parse import parse_qsl, quote, unquote_to_bytes, urljoin

HERE = os.path.dirname(os.path.abspath(__file__))
APP = 'yangi-yil-xonasi'          # /api/hello says this, so that api.js knows it talks to the right server
VERSION = 1
THEME = 'yangi-yil-2027'          # the holiday whose rooms are made now, always with its year; THEME in the settings wins. Everybody may have one room for each

# ---------------------------------------------------------------- settings

def read_env_file(path):
    out = {}
    try:
        with open(path, encoding='utf-8') as f:
            for line in f:
                line = line.strip()
                if not line or line.startswith('#') or '=' not in line: continue
                k, v = line.split('=', 1); v = v.strip()
                if len(v) > 1 and v[0] == v[-1] and v[0] in '"\'': v = v[1:-1]
                out[k.strip()] = v
    except FileNotFoundError: pass
    return out

class Config:
    """Everything that can be set. The environment wins over server/.env."""
    def __init__(self, env=None):
        if env is None: env = {**read_env_file(os.path.join(HERE, '.env')), **os.environ}
        g = lambda k, d='': (env.get(k) or d).strip()
        self.host = g('HOST', '127.0.0.1'); self.port = int(g('PORT', '8124'))
        self.web = os.path.realpath(g('WEB_DIR', os.path.join(HERE, '..', 'web')))
        self.db = g('DB_PATH', os.path.join(HERE, 'data', 'rooms.db'))
        self.bot_token = g('BOT_TOKEN')
        self.bot_username = g('BOT_USERNAME').lstrip('@')
        self.bot_app = g('BOT_APP')                       # short name of the Mini App from /newapp; empty = the bot's main app
        self.channel = re.sub(r'^(https?://)?t\.me/|^@', '', g('CHANNEL')).rstrip('/')      # the game's own channel: its name goes along with everything that is shared in Telegram; empty = nothing is added
        self.app_url = g('APP_URL')
        self.theme = g('THEME', THEME)                    # "my room" is my room of this theme; the rooms of the others stay and are found by their links
        self.telegram_api = g('TELEGRAM_API', 'https://api.telegram.org').rstrip('/')
        self.trust_proxy = g('TRUST_PROXY') == '1'        # behind nginx/caddy: take the caller's address from X-Forwarded-For
        self.initdata_max_age = int(g('INITDATA_MAX_AGE', '86400'))
        self.log = g('LOG') == '1'
        self.admins = frozenset(int(x) for x in re.findall(r'\d{3,16}', g('ADMIN_IDS')))      # Telegram ids of those who get the panel (panel.py)
        self.panel_url, port = g('PANEL_URL'), g('PANEL_PORT', '8001'); self.panel_port = int(port) if re.fullmatch(r'[1-9][0-9]{0,4}', port) and int(port) < 65536 else 0      # the panel's own web address, for the button in the bot
        self.panel_fault = 'PANEL_URL looks wrong: https:// and a name, nothing more' if self.panel_url and not re.fullmatch(r'https://[A-Za-z0-9.-]+(:\d+)?/?', self.panel_url) else 'PANEL_PORT looks wrong: a number from 1 to 65535, and not that of the game' if self.panel_port in (0, self.port) else ''
        if self.panel_fault: self.panel_url = ''                            # the game and the bot go on without the panel; panel.py says what is wrong
        # limits (the numbers of the game's rules)
        self.max_text, self.max_sign, self.max_name, self.max_note, self.max_title = 300, 24, 24, 60, 40
        self.max_letters_room, self.max_letters_all, self.max_letters_guest, self.max_letters_hour = 200, 400, 10, 20      # room: still to be found; all: with those found already (each of them is drawn)
        self.max_body, self.max_head, self.max_card = 8192, 32768, 1 << 20      # max_card: the picture of a letter (cards.py), the only large thing anybody sends
        self.ip_rate = float(g('IP_RATE', '40')); self.ip_burst = self.ip_rate * 10      # many phones share one address behind a mobile operator
        self.user_rate, self.user_burst = 4.0, 60.0
        self.ip_letters_hour = float(g('IP_LETTERS_HOUR', '400'))
        # a browser's secret is free to invent, so guests who are not known through Telegram are also counted by address and by room (0 = no limit)
        self.ip_room_hour, self.room_hour, self.ip_people_hour = float(g('IP_ROOM_LETTERS_HOUR', '30')), float(g('ROOM_LETTERS_HOUR', '60')), float(g('IP_PEOPLE_HOUR', '300'))
        self.max_connections, self.max_open_ip = int(g('MAX_CONNECTIONS', '5000')), int(g('MAX_OPEN_IP', '1200'))       # one address may never fill the whole server
        self.max_api_ip = int(g('MAX_API_IP', '100'))       # of these, questions that are being answered; one who only waits for news costs nothing, a full room read slowly holds half a megabyte
        self.body_seconds = 8.
        self.poll_seconds = float(g('POLL_SECONDS', '25'))
        self.join_seconds = float(g('JOIN_SECONDS', '3'))   # the owner hears of a letter after so long: at once, but two letters hidden together are one message
        self.pace_seconds = float(g('PACE_SECONDS', '60'))  # the least time between two messages about one room to an owner who does not come to see
        self.messages_day = 30                              # after so many Telegram messages to one owner in 24 hours the bot becomes slow
        self.utc_offset = float(g('UTC_OFFSET', '5')); q = re.fullmatch(r'(\d{1,2})-(\d{1,2})', g('QUIET_HOURS', '2-8')); self.quiet = (int(q.group(1)) % 24, int(q.group(2)) % 24) if q else (0, 0)       # then the bot writes without a sound
        if self.bot_username and not re.fullmatch(r'[A-Za-z0-9_]{3,40}', self.bot_username): raise SystemExit('BOT_USERNAME looks wrong')
        if self.bot_app and not re.fullmatch(r'[A-Za-z0-9_]{1,40}', self.bot_app): raise SystemExit('BOT_APP looks wrong')
        if self.channel and not re.fullmatch(r'[A-Za-z][A-Za-z0-9_]{3,31}', self.channel): raise SystemExit('CHANNEL looks wrong: the name of a public channel, like momiq_games')
        if not re.fullmatch(r'(?!.{33})([a-z0-9]+-)+20[0-9]{2}', self.theme): raise SystemExit(f'THEME looks wrong: small letters and the year, like {THEME}')

# The room with its hall behind the east wall, web coordinates, a little margin (window niche, tops of things)
ROOM_MIN, ROOM_MAX = (-160., -3., -196.), (276., 176., 194.)
with open(os.path.join(HERE, 'spots.json'), encoding='utf8') as f: SPOTS = json.load(f)       # by theme: [x, y, z, and the side it lies on]; a new room needs its own

class ApiError(Exception):
    def __init__(self, status, code, **extra): super().__init__(code); self.status, self.code, self.extra = status, code, extra

# ---------------------------------------------------------------- checking what people send

_never = set(map(chr, [0x061C, 0x200E, 0x200F, *range(0x202A, 0x202F), *range(0x2066, 0x206A), 0x034F, 0x17B4, 0x17B5, *range(0x180B, 0x1810), *range(0xFE00, 0xFE0E), *range(0xE0100, 0xE01F0)]))      # direction tricks and marks nobody can see
_blank = set('\u115f\u1160\u2800\u3164\uffa0')                            # letters and signs that look like nothing
def _kind(ch): return 'So' if '\U0001f000' <= ch <= '\U0001faff' else unicodedata.category(ch)       # emoji newer than this Python too
def clean_text(value, limit, code, lines=False, name=False):
    """Plain text without control characters, direction tricks, invisible fillers and towers of accents. Too long is an error, not a cut.
    What shows nothing becomes ''. A name needs a letter, a digit or an emoji."""
    if value is None: value = ''
    if not isinstance(value, str): raise ApiError(400, 'bad_request')
    if len(value) > limit * 8: raise ApiError(400, code)
    value = unicodedata.normalize('NFC', value.replace('\r\n', '\n').replace('\r', '\n').replace('\u2028', '\n').replace('\u2029', '\n'))
    out, marks, base = [], 0, ''
    for i, ch in enumerate(value):
        if ch == '\n' or ch == '\t': ch = '\n' if ch == '\n' and lines else ' '
        cat = _kind(ch)
        if ch == '\u200d':                                                    # joins emoji, and is nothing anywhere else
            if base == 'So' and _kind(value[i + 1:i + 2] or ' ') == 'So': out.append(ch)
            continue
        if ch in _never or (cat == 'Cc' and ch != '\n') or cat in ('Cs', 'Co', 'Cf'): continue
        if cat in ('Mn', 'Me'):
            marks += 1
            if marks > 3: continue
        else: marks, base = 0, cat
        out.append(ch)
    value = ''.join(out)
    value = re.sub(r'\n{3,}', '\n\n', value) if lines else re.sub(r'\s+', ' ', value)
    value = value.strip()
    if not any(ch not in _blank and _kind(ch)[0] in ('LNS' if name else 'LNSP') for ch in value): value = ''
    if len(value) > limit: raise ApiError(400, code)
    return value

def clean_vector(v, low=None, high=None):
    if not isinstance(v, (list, tuple)) or len(v) != 3: raise ApiError(400, 'bad_place')
    out = []
    for i, x in enumerate(v):
        if isinstance(x, bool) or not isinstance(x, (int, float)) or not -1e6 < x < 1e6: raise ApiError(400, 'bad_place')      # also refuses NaN
        if low and not low[i] <= x <= high[i]: raise ApiError(400, 'bad_place')
        out.append(round(float(x), 3) + 0.0)
    return out

def clean_normal(v):
    v = clean_vector(v); n = math.sqrt(sum(x * x for x in v))
    if n < 1e-3: raise ApiError(400, 'bad_place')
    return [round(x / n, 4) + 0.0 for x in v]

_id_like = re.compile(r'[#A-Za-z0-9_.\-]{0,32}')
def clean_avatar(a):
    """A small flat JSON of ids; the page checks the meaning (cleanAvatar), here only the form counts."""
    if a is None: return None
    if not isinstance(a, dict) or len(a) > 24: raise ApiError(400, 'bad_avatar')
    for k, v in a.items():
        if not re.fullmatch(r'[A-Za-z0-9_]{1,24}', k): raise ApiError(400, 'bad_avatar')
        if isinstance(v, str): ok = _id_like.fullmatch(v)
        elif isinstance(v, bool): ok = True
        else: ok = isinstance(v, (int, float)) and -1e6 < v < 1e6
        if not ok: raise ApiError(400, 'bad_avatar')
    a = json.dumps(a, separators=(',', ':'), sort_keys=True)
    if len(a) > 400: raise ApiError(400, 'bad_avatar')                        # the game's own is about 130
    return a

def clean_color(c):
    if isinstance(c, int) and not isinstance(c, bool) and 0 <= c < 1000 or c is None or isinstance(c, str) and _id_like.fullmatch(c): return json.dumps(c)       # an id, '#rrggbb' or a number
    raise ApiError(400, 'bad_request')

def check_init_data(raw, token, max_age, now=None):
    """Telegram's own rule: secret = HMAC('WebAppData', bot token), hash = HMAC(secret, all fields but hash, sorted, one per line).
    Returns the user (dict) or raises ApiError."""
    if not token: raise ApiError(401, 'telegram_off')
    if not raw or len(raw) > 8192: raise ApiError(401, 'telegram_bad')
    try: pairs = parse_qsl(raw, keep_blank_values=True, strict_parsing=True, max_num_fields=40)
    except ValueError: raise ApiError(401, 'telegram_bad')
    fields = dict(pairs)
    if len(fields) != len(pairs): raise ApiError(401, 'telegram_bad')
    given = fields.pop('hash', '')
    if not re.fullmatch(r'[0-9a-f]{64}', given): raise ApiError(401, 'telegram_bad')
    text = '\n'.join(f'{k}={v}' for k, v in sorted(fields.items()))
    key = hmac.new(b'WebAppData', token.encode(), hashlib.sha256).digest()
    if not hmac.compare_digest(hmac.new(key, text.encode('utf-8', 'surrogatepass'), hashlib.sha256).hexdigest(), given): raise ApiError(401, 'telegram_bad')
    now = time.time() if now is None else now
    if not re.fullmatch(r'\d{1,12}', fields.get('auth_date', '')): raise ApiError(401, 'telegram_bad')
    age = now - int(fields['auth_date'])
    if age > max_age or age < -300: raise ApiError(401, 'telegram_old')
    try:
        user = json.loads(fields.get('user', '')); uid = user['id']
        if isinstance(uid, bool) or not isinstance(uid, int) or not 0 < uid < 1 << 53 or user.get('is_bot'): raise ValueError
    except (ValueError, KeyError, TypeError, AttributeError): raise ApiError(401, 'telegram_bad')
    return user

def official(t):
    """(name, username) of somebody as Telegram has signed them: unlike the name in the game nobody can make them up."""
    try: name = clean_text(' '.join(str(t.get(k) or '') for k in ('first_name', 'last_name'))[:200], 200, 'name_long', name=True)[:64].strip()
    except ApiError: name = ''
    username = t.get('username'); return name, username if isinstance(username, str) and re.fullmatch(r'[A-Za-z0-9_]{3,32}', username) else ''

def photo_of(t):
    """The address of his profile picture as Telegram has signed it, '' when he shows none."""
    u = t.get('photo_url'); return u if isinstance(u, str) and re.fullmatch(r'https://t\.me/[!-~]{1,400}', u) else ''
PICTURE = 300 << 10                                                         # no profile picture is larger
def picture_kind(data):
    """By what the file itself begins with, whatever its name or sender say. Nothing else is kept or shown."""
    return 'jpeg' if data[:3] == b'\xff\xd8\xff' else 'png' if data[:8] == b'\x89PNG\r\n\x1a\n' else 'webp' if data[:4] == b'RIFF' and data[8:12] == b'WEBP' else None

# ---------------------------------------------------------------- database (used by bot.py too)

ROOMS = """(id TEXT PRIMARY KEY, owner TEXT NOT NULL REFERENCES users(id), title TEXT NOT NULL, note TEXT NOT NULL, theme TEXT NOT NULL, made INTEGER NOT NULL,
  only_tg INTEGER NOT NULL DEFAULT 0, linked INTEGER NOT NULL DEFAULT 0, seen INTEGER NOT NULL DEFAULT 0, UNIQUE(owner, theme)) WITHOUT ROWID"""
BLOCKS = "(room TEXT NOT NULL, guest TEXT NOT NULL, at INTEGER NOT NULL, anon INTEGER NOT NULL DEFAULT 0, PRIMARY KEY(room, guest, anon)) WITHOUT ROWID"      # by name and for a letter without a name are two different things: what is done to the one must not show in the other
SCHEMA = f"""
CREATE TABLE IF NOT EXISTS users(id TEXT PRIMARY KEY, secret BLOB UNIQUE, tg INTEGER UNIQUE, name TEXT NOT NULL DEFAULT '', avatar TEXT,
  can_write INTEGER NOT NULL DEFAULT 0, made INTEGER NOT NULL, tg_name TEXT NOT NULL DEFAULT '', tg_username TEXT NOT NULL DEFAULT '', tg_photo TEXT NOT NULL DEFAULT '', lang TEXT NOT NULL DEFAULT '') WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS faces(user TEXT PRIMARY KEY, due INTEGER NOT NULL DEFAULT 0, mark TEXT NOT NULL DEFAULT '', data BLOB);
CREATE TABLE IF NOT EXISTS rooms{ROOMS};
CREATE TABLE IF NOT EXISTS letters(id TEXT PRIMARY KEY, room TEXT NOT NULL REFERENCES rooms(id), writer TEXT NOT NULL REFERENCES users(id), cid TEXT NOT NULL,
  pos TEXT NOT NULL, normal TEXT NOT NULL, color TEXT NOT NULL, sign TEXT NOT NULL, text TEXT NOT NULL, open INTEGER NOT NULL, at INTEGER NOT NULL, opened INTEGER, told INTEGER NOT NULL DEFAULT 0, anon INTEGER NOT NULL DEFAULT 0, account INTEGER NOT NULL DEFAULT 0,
  UNIQUE(room, writer, cid)) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS letters_writer ON letters(writer, at);
CREATE TABLE IF NOT EXISTS blocks{BLOCKS};
CREATE TABLE IF NOT EXISTS news(n INTEGER PRIMARY KEY AUTOINCREMENT, user TEXT NOT NULL, type TEXT NOT NULL, room TEXT NOT NULL, letter TEXT NOT NULL, who TEXT NOT NULL, at INTEGER NOT NULL, anon INTEGER NOT NULL DEFAULT 0);
CREATE INDEX IF NOT EXISTS news_user ON news(user, n);
CREATE TABLE IF NOT EXISTS visits(day INTEGER NOT NULL, user TEXT NOT NULL, PRIMARY KEY(day, user)) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS visits_user ON visits(user, day);
CREATE TABLE IF NOT EXISTS outbox(n INTEGER PRIMARY KEY AUTOINCREMENT, room TEXT NOT NULL, owner TEXT NOT NULL, due REAL NOT NULL, tries INTEGER NOT NULL DEFAULT 0, state TEXT NOT NULL DEFAULT 'new', at INTEGER NOT NULL);
CREATE UNIQUE INDEX IF NOT EXISTS outbox_one ON outbox(room) WHERE state='new';
CREATE INDEX IF NOT EXISTS outbox_due ON outbox(state, due);
CREATE TABLE IF NOT EXISTS replies(letter TEXT PRIMARY KEY, text TEXT NOT NULL, at INTEGER NOT NULL, due REAL NOT NULL, tries INTEGER NOT NULL DEFAULT 0, state TEXT NOT NULL DEFAULT 'new') WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS replies_due ON replies(state, due);
"""

def open_db(path):
    folder = os.path.dirname(os.path.abspath(path)); os.makedirs(folder, mode=0o700, exist_ok=True)
    if not os.path.exists(path): os.close(os.open(path, os.O_CREAT | os.O_RDWR, 0o600))       # letters are private: only this user may read the file
    db = sqlite3.connect(path, timeout=5, isolation_level=None, check_same_thread=False); db.row_factory = sqlite3.Row
    end = time.monotonic() + 5
    while True:                                                               # server and bot start together on a restored copy or a new file: in this one step SQLite itself waits (timeout) or gives up at once, it depends on the lock. So 5 s in all, not so many tries
        try: db.execute('PRAGMA journal_mode=WAL'); break
        except sqlite3.OperationalError as e:
            if 'locked' not in str(e) or time.monotonic() > end: raise
            time.sleep(.1)
    db.execute('PRAGMA synchronous=NORMAL'); db.execute('PRAGMA foreign_keys=OFF'); db.execute('PRAGMA cache_size=-8000')
    db.execute('PRAGMA secure_delete=ON'); db.executescript(SCHEMA)
    with Write(db):                                                           # a database of an earlier version: everything or nothing, and whoever comes second finds it done
        for table, names, kind in (('rooms', ('only_tg', 'linked', 'seen'), 'INTEGER NOT NULL DEFAULT 0'),        # guests from Telegram only; when the present link was made; when the owner was last there
                                   ('letters', ('anon', 'account'), 'INTEGER NOT NULL DEFAULT 0'),                 # nobody is told who wrote it; the writer was told that his Telegram account is shown with it
                                   ('blocks', ('anon',), 'INTEGER NOT NULL DEFAULT 0'), ('news', ('anon',), 'INTEGER NOT NULL DEFAULT 0'),      # blocked for a letter without a name: the owner does not know whom
                                   ('users', ('tg_name', 'tg_username', 'tg_photo', 'lang'), "TEXT NOT NULL DEFAULT ''")):     # his account as Telegram itself told it, kept from his first letter with a name on; where his picture is; the language he has chosen ('': not asked yet)
            have = {c['name'] for c in db.execute(f'PRAGMA table_info({table})')}
            for name in names:
                if name not in have: db.execute(f'ALTER TABLE {table} ADD COLUMN {name} {kind}')
        if db.execute("SELECT 1 FROM pragma_index_list('rooms') i WHERE i.\"unique\" AND (SELECT group_concat(name) FROM pragma_index_info(i.name))='owner'").fetchall():      # one room a person. SQLite cannot drop such a rule, only write the table anew (with foreign_keys off, or the letters would stand in the way)
            columns = 'id, owner, title, note, theme, made, only_tg, linked, seen'; db.execute(f'CREATE TABLE rooms_new{ROOMS}'); db.execute(f'INSERT INTO rooms_new({columns}) SELECT {columns} FROM rooms')
            db.execute('DROP TABLE rooms'); db.execute('ALTER TABLE rooms_new RENAME TO rooms')
        if not db.execute("SELECT pk FROM pragma_table_info('blocks') WHERE name='anon'").fetchone()[0]:
            db.execute(f'CREATE TABLE blocks_new{BLOCKS}'); db.execute('INSERT INTO blocks_new(room, guest, at, anon) SELECT room, guest, at, anon FROM blocks'); db.execute('DROP TABLE blocks'); db.execute('ALTER TABLE blocks_new RENAME TO blocks')
        db.execute('CREATE TRIGGER IF NOT EXISTS face_goes AFTER DELETE ON users BEGIN DELETE FROM faces WHERE user=old.id; END')       # his picture goes with him, also under an earlier version that knows nothing of pictures
        db.execute("CREATE TRIGGER IF NOT EXISTS face_goes_too AFTER UPDATE OF made ON users WHEN new.made=0 BEGIN DELETE FROM faces WHERE user=old.id; UPDATE users SET tg_photo='' WHERE id=old.id; END")
        db.execute('CREATE TRIGGER IF NOT EXISTS reply_goes AFTER DELETE ON letters BEGIN DELETE FROM replies WHERE letter=old.id; END')       # an answer lives as long as its letter, whoever deletes that and in whatever way
        db.execute('DROP TABLE IF EXISTS shown')                              # for a day it held old names back from the owner's panel
        db.execute("UPDATE OR IGNORE rooms SET theme='yangi-yil-2027' WHERE theme='yangi-yil'")       # before themes had a year. Not THEME: that one will change
    db.execute('PRAGMA foreign_keys=ON'); return db
def open_or_stop(make, path):
    """For the two programs: a database that cannot be opened is said in plain words (and is not taken for a busy port)."""
    try: return make()
    except (OSError, sqlite3.Error) as e: raise SystemExit(f'cannot open the database {path}: {getattr(e, "strerror", None) or e}')

class Write:
    """with Write(db): one transaction that takes the write lock at once (so two processes never deadlock)."""
    def __init__(self, db): self.db = db
    def __enter__(self): self.db.execute('BEGIN IMMEDIATE'); return self.db
    def __exit__(self, kind, *_):
        try:
            if kind is None: self.db.execute('COMMIT')
        finally:
            if self.db.in_transaction: self.db.execute('ROLLBACK')            # a full disk may already have ended it; the first error is the one to report

ID = re.compile(r'[A-Za-z0-9_-]{6,60}')
LANGS = 'uz', 'ru', 'en'          # the game and the bot speak these. Whoever has not chosen is asked: by the bot after /start, by the game when it opens, whichever comes first
REPLY_DAYS = 14                   # so long an answer waits for its reader to let the bot write to him; in the game it stays as long as the letter
def lang_of(body): return body.get('lang') if body.get('lang') in LANGS else None
def new_id(n=16): return secrets.token_urlsafe(n)       # 16 bytes = 128 bits, 22 characters of A-Z a-z 0-9 _ -
def ms(): return int(time.time() * 1000)
def day_of(c, t=None): return int((time.time() if t is None else t) + c.utc_offset * 3600) // 86400       # the players' own day
def visit(db, c, user):
    """Somebody was here today. Not at what hour: beside an anonymous letter that would tell whose it is. Call inside Write."""
    db.execute('INSERT OR IGNORE INTO visits(day, user) VALUES(?,?)', (day_of(c), user))
def back_again(db, u):
    """Of somebody blocked who deleted himself an empty line was kept (forget). When he comes back he is new like everybody else. Call inside Write."""
    if not u['made']: db.execute('UPDATE users SET made=? WHERE id=?', (ms(), u['id']))
def new_person(db, c, t, name='', can_write=False):
    """The row of somebody whom Telegram has told us. Call inside Write."""
    try: name = name or clean_text(str(t.get('first_name') or '')[:c.max_name], c.max_name, 'name_long', name=True)
    except ApiError: pass
    db.execute('INSERT INTO users(id,tg,name,can_write,made) VALUES(?,?,?,?,?)', ('t' + new_id(12), t['id'], name, int(can_write), ms()))
def keep_account(db, c, u, t, photo=None):
    """What is shown with his letters and in the owner's panel stays true. Without a panel nothing is added of whom nothing is kept. photo: from the game's page only, the bot is not told of it.
    faces: the pictures themselves, for the panel; bot.py fetches them from the day 'due' on. Call inside Write."""
    if c.admins and photo is not None and photo != u['tg_photo']:
        db.execute('UPDATE users SET tg_photo=? WHERE id=?', (photo, u['id'])); db.execute('UPDATE faces SET due=CASE WHEN data IS NULL THEN 0 ELSE MIN(due, ?) END WHERE user=?', (day_of(c) + 1, u['id']))
    if (c.admins or u['tg_name'] or u['tg_username']) and (u['tg_name'], u['tg_username']) != official(t): db.execute('UPDATE users SET tg_name=?, tg_username=? WHERE id=?', (*official(t), u['id']))

class Store:
    """All rules about who may see and do what. Every method runs in the one database thread."""
    def __init__(self, config):
        self.c = c = config; self.db = open_db(c.db); self._begin_counting(); hour = lambda n: Buckets(n / 3600, n)
        self.buckets = self.new_people, self.ip_room, self.whole_room, self.writer, self.visitors, self.answers = hour(c.ip_people_hour), hour(c.ip_room_hour), hour(c.room_hour), hour(c.max_letters_hour), hour(c.ip_people_hour), hour(60)
    def _begin_counting(self):
        """Once, over a database from before the visits were counted: who came to stay and who left a letter was there on that day. From the day in user_version on everybody is counted."""
        if self.db.execute('PRAGMA user_version').fetchone()[0]: return
        with Write(self.db):
            for at in ("SELECT made at, id user FROM users WHERE name<>''", 'SELECT at, writer user FROM letters'): self.db.execute(f'INSERT OR IGNORE INTO visits(day, user) SELECT (at / 1000 + {int(self.c.utc_offset * 3600)}) / 86400, user FROM ({at})')
            self.db.execute(f'PRAGMA user_version={day_of(self.c)}')
    def _aside(self, do):
        """Counting never decides whether somebody gets in: with a full disk or a held database the game goes on without it, and does not wait long."""
        try:
            self.db.execute('PRAGMA busy_timeout=300')
            with Write(self.db): do()
        except sqlite3.OperationalError: pass
        finally: self.db.execute('PRAGMA busy_timeout=5000')
    @staticmethod
    def _slow(wait, code):
        if wait: raise ApiError(429, code, retry=wait)

    # -- people. auth = ('guest', hash of the browser's secret, address) or ('tg', Telegram's user, address)
    def find(self, auth):
        if auth[0] == 'tg': return self.db.execute('SELECT * FROM users WHERE tg=?', (auth[1]['id'],)).fetchone()
        return self.db.execute('SELECT * FROM users WHERE secret=?', (auth[1],)).fetchone()
    @staticmethod
    def guest_id(digest): return 'u' + hashlib.sha256(b'public id' + digest).hexdigest()[:20]       # says nothing about the secret
    def need(self, auth, name=''):
        """The user's row, made on the first real action (a mere visit in the browser leaves only a number in the count of the day). Call inside Write."""
        u = self.find(auth)
        if u: back_again(self.db, u); return u
        if auth[0] == 'tg': new_person(self.db, self.c, auth[1], name, auth[1].get('allows_write_to_pm') is True)
        else:
            self._slow(self.new_people.take(auth[2]), 'too_fast')              # otherwise one computer fills the disk with people
            self.db.execute('INSERT INTO users(id,secret,name,made) VALUES(?,?,?,?)', (self.guest_id(auth[1]), auth[1], name, ms()))
        return self.find(auth)

    def me(self, auth):
        u = self.find(auth)
        if auth[0] == 'tg' and (u is None or not u['made'] or (auth[1].get('allows_write_to_pm') is True and not u['can_write'])):
            with Write(self.db):
                u = self.need(auth)
                if auth[1].get('allows_write_to_pm') is True: self.db.execute('UPDATE users SET can_write=1 WHERE id=?', (u['id'],))
            u = self.find(auth)
        uid = u['id'] if u else self.guest_id(auth[1])
        if not self.db.execute('SELECT 1 FROM visits WHERE day=? AND user=?', (day_of(self.c), uid)).fetchone() and (auth[0] == 'tg' or not self.visitors.take(auth[2])):      # once a day; one computer with invented secrets does not fill the count
            self._aside(lambda: visit(self.db, self.c, uid))
        if auth[0] == 'tg' and ((u['tg_name'], u['tg_username']) != official(auth[1]) or (self.c.admins and u['tg_photo'] != photo_of(auth[1]))):
            self._aside(lambda: keep_account(self.db, self.c, u, auth[1], photo_of(auth[1])))
        last = self.db.execute('SELECT seq FROM sqlite_sequence WHERE name=?', ('news',)).fetchone(); news = last[0] if last else 0
        if u is None: return {'id': self.guest_id(auth[1]), 'name': '', 'avatar': None, 'roomId': None, 'rooms': [], 'lang': '', 'telegram': False, 'canWrite': False, 'replyWaits': 0, 'news': news}
        rooms = [dict(r) for r in self.db.execute('SELECT id, theme, title, made, (SELECT COUNT(*) FROM letters l WHERE l.room=rooms.id AND l.opened IS NULL) hidden FROM rooms WHERE owner=? ORDER BY made DESC, id', (u['id'],))]
        return {'id': u['id'], 'name': u['name'], 'avatar': json.loads(u['avatar']) if u['avatar'] else None, 'roomId': next((r['id'] for r in rooms if r['theme'] == self.c.theme), None), 'rooms': rooms,
                'lang': u['lang'], 'telegram': u['tg'] is not None, 'canWrite': bool(u['can_write']), 'replyWaits': 0 if u['tg'] is None or u['can_write'] else self.db.execute("SELECT MAX(p.at) FROM letters l JOIN replies p ON p.letter=l.id WHERE l.writer=? AND p.state='new' AND p.at>?", (u['id'], ms() - REPLY_DAYS * 86400000)).fetchone()[0] or 0, 'news': news}

    def save_me(self, auth, body):
        name = clean_text(body.get('name'), self.c.max_name, 'name_long', name=True); avatar = clean_avatar(body.get('avatar'))
        if not name: raise ApiError(400, 'name_empty')
        with Write(self.db):
            u = self.need(auth, name); self.db.execute("UPDATE users SET name=?, avatar=COALESCE(?, avatar), lang=CASE lang WHEN '' THEN COALESCE(?, '') ELSE lang END WHERE id=?", (name, avatar, lang_of(body), u['id']))
            if not u['name'] and u['tg'] is None: self.db.execute('UPDATE users SET made=? WHERE id=?', (ms(), u['id']))      # known from now on: his line was made by his first letter, and that day must not show beside his name
        return self.me(auth)

    def set_lang(self, auth, body):
        """The language he has chosen, for the bot's messages and his other devices. Of a browser that has not told a name nothing is kept."""
        lang = lang_of(body); u = self.find(auth)
        if not lang: raise ApiError(400, 'bad_request')
        if u or auth[0] == 'tg':
            with Write(self.db): self.db.execute('UPDATE users SET lang=? WHERE id=?', (lang, self.need(auth)['id']))
        return self.me(auth)

    def can_write(self, auth, body):
        if auth[0] != 'tg': raise ApiError(400, 'bad_request')
        with Write(self.db): self.db.execute('UPDATE users SET can_write=? WHERE id=?', (int(body.get('allowed') is True), self.need(auth)['id']))
        return self.me(auth)

    def forget(self, auth):
        """The person, all his rooms with everything in them and the letters he wrote are gone. Somebody blocked in a room stays blocked: of him an empty line with his number is kept."""
        u = self.find(auth)
        if u:
            me = {'u': u['id']}; rooms = 'SELECT id FROM rooms WHERE owner=:u'; letters = f'SELECT id FROM letters WHERE writer=:u OR room IN ({rooms})'
            with Write(self.db):
                for s in (f'DELETE FROM news WHERE user=:u OR who=:u OR letter IN ({letters})', 'DELETE FROM outbox WHERE owner=:u', f'DELETE FROM blocks WHERE room IN ({rooms})', f'DELETE FROM letters WHERE writer=:u OR room IN ({rooms})', 'DELETE FROM rooms WHERE owner=:u', 'DELETE FROM visits WHERE user=:u'): self.db.execute(s, me)
                if self.db.execute('SELECT 1 FROM blocks WHERE guest=:u', me).fetchone(): self.db.execute("UPDATE users SET name='', avatar=NULL, can_write=0, tg_name='', tg_username='', lang='', made=0 WHERE id=:u", me)
                else: self.db.execute('DELETE FROM users WHERE id=:u', me)
        return {'ok': True}

    # -- rooms
    def create_room(self, auth, body):
        """One room per person and theme: asking again changes its title and note, and onlyTelegram when it is given. theme: which of his rooms (without it the present one); a new one is made for the present theme only."""
        title = clean_text(body.get('title'), self.c.max_title, 'title_long'); note = clean_text(body.get('note'), self.c.max_note, 'note_long'); only = body.get('onlyTelegram'); theme = body.get('theme', self.c.theme)
        if only is not None and not isinstance(only, bool) or not isinstance(theme, str) or not _id_like.fullmatch(theme): raise ApiError(400, 'bad_request')
        if only and not self.c.bot_token: raise ApiError(400, 'telegram_off')       # then nobody at all could write
        with Write(self.db):
            u = self.need(auth); r = self.db.execute('SELECT id FROM rooms WHERE owner=? AND theme=?', (u['id'], theme)).fetchone()
            if r: room = r['id']; self.db.execute('UPDATE rooms SET title=?, note=?, only_tg=COALESCE(?, only_tg) WHERE id=?', (title, note, only, room))
            elif theme != self.c.theme: raise ApiError(404, 'no_room')
            else: room = new_id(); self.db.execute('INSERT INTO rooms(id,owner,title,note,theme,made,only_tg) VALUES(?,?,?,?,?,?,?)', (room, u['id'], title, note, theme, ms(), int(only or 0)))
        return self.room(auth, room)

    def new_link(self, auth, room):
        """The room moves to a new address with everything in it; the old link leads nowhere. Who knew only the old one is not told the new one (see open_letter)."""
        r = self._owner_only(auth, room); new = new_id()
        with Write(self.db):
            self.db.execute('PRAGMA defer_foreign_keys=ON'); self.db.execute('UPDATE rooms SET id=?, linked=? WHERE id=?', (new, ms(), room))
            for table in ('letters', 'blocks', 'outbox'): self.db.execute(f'UPDATE {table} SET room=? WHERE room=?', (new, room))
            self.db.execute('UPDATE news SET room=? WHERE room=? AND user=?', (new, room, r['owner']))
        return self.room(auth, new)

    def clean(self, auth, room):
        """After a flood: every letter not found yet from guests without Telegram goes away at once. Those without a name only when they are a flood themselves: the going of a single one would tell where its writer came from."""
        r = self._owner_only(auth, room); which = 'SELECT l.id FROM letters l JOIN users u ON u.id=l.writer WHERE l.room=? AND l.writer<>? AND l.opened IS NULL AND u.tg IS NULL'
        if self.db.execute(f'SELECT COUNT(*) FROM ({which} AND l.anon=1)', (room, r['owner'])).fetchone()[0] < 10: which += ' AND l.anon=0'
        with Write(self.db):
            self.db.execute(f'DELETE FROM news WHERE letter IN ({which})', (room, r['owner'])); n = self.db.execute(f'DELETE FROM letters WHERE id IN ({which})', (room, r['owner'])).rowcount
        return {'ok': True, 'removed': n}

    def _room(self, room):
        r = self.db.execute('SELECT * FROM rooms WHERE id=?', (room,)).fetchone()
        if not r: raise ApiError(404, 'no_room')
        return r
    @staticmethod
    def _person(u, room=None):
        """room: for the eyes of other guests, an id that is good in this room only, so that nobody can be followed from room to room."""
        return {'id': 'g' + hashlib.sha256(f"{room} {u['id']}".encode()).hexdigest()[:20] if room else u['id'], 'name': u['name'], 'avatar': json.loads(u['avatar']) if u['avatar'] else None}
    def _blocked(self, room, uid): return uid is not None and self.db.execute('SELECT 1 FROM blocks WHERE room=? AND guest=?', (room, uid)).fetchone() is not None

    def _writer(self, l, w, eyes, room=None):
        """Whom a letter names. eyes: 'owner', 'writer' or 'guest'. A letter without a name says nothing of its writer to anybody but himself: no id either, or his other letters would betray him.
        The account is for the owner only: other guests could follow a stranger with it."""
        if l['anon'] and eyes != 'writer': return {'id': None, 'name': '', 'avatar': None}
        p = self._person(w, room if eyes == 'guest' else None)
        if eyes == 'owner' and l['account'] and (w['tg_name'] or w['tg_username']): p['account'] = {'name': w['tg_name'], 'username': w['tg_username']}
        return p
    @staticmethod
    def _letter(l, person, text, mine, reply=None, home=None):
        out = {'id': l['id'], 'anon': bool(l['anon']), 'pos': json.loads(l['pos']), 'normal': json.loads(l['normal']), 'color': json.loads(l['color']), 'from': person, 'at': l['at'], 'opened': l['opened'] is not None, 'open': bool(l['open']), 'mine': mine}
        if text: out['sign'] = l['sign']; out['text'] = l['text']
        if reply: out['reply'] = {'text': reply['text'], 'at': reply['at']}
        if home: out['home'] = home
        return out
    def _reply(self, letter): return self.db.execute('SELECT * FROM replies WHERE letter=?', (letter,)).fetchone()
    def _homes(self, r, uid, letter=None):
        """The way back: which letters of this room lead its owner to the present room of whoever wrote them, {letter: room}. Only letters that are found and carry a name; of one without a name nothing is said, also not that there is nothing to say.
        A letter from before its writer changed the link of a room leads nowhere: the new link is not told to those who may have been the reason (as in new_link). Nor does one of somebody who has blocked him, in whichever of his rooms.
        A room made after the first of his letters was found shows only from the next day on, with all of them together: a way that appears this very minute, beside an anonymous letter that has just come, would tell whose that is (as in visit)."""
        if uid != r['owner']: return {}
        return dict(map(tuple, self.db.execute('SELECT l.id, h.id FROM letters l JOIN rooms h ON h.owner=l.writer AND h.theme=? WHERE l.room=?' + (' AND l.id=?' if letter else '') + ' AND l.anon=0 AND l.opened IS NOT NULL AND l.writer<>? AND (h.made<(SELECT MIN(o.opened) FROM letters o JOIN rooms y ON y.id=o.room WHERE o.writer=l.writer AND o.anon=0 AND y.owner=?) OR h.made<?) AND (h.only_tg=0 OR EXISTS(SELECT 1 FROM users WHERE id=? AND tg IS NOT NULL)) AND NOT EXISTS(SELECT 1 FROM rooms x WHERE x.owner=l.writer AND (x.linked>=l.at OR EXISTS(SELECT 1 FROM blocks b WHERE b.room=x.id AND b.guest=?)))', (self.c.theme, r['id'], *([letter] if letter else []), uid, uid, int((day_of(self.c) * 24 - self.c.utc_offset) * 3600000), uid, uid)).fetchall()))

    def room(self, auth, room):
        r = self._room(room); u = self.find(auth); uid = u['id'] if u else None; mine = uid == r['owner']; now = ms(); last = self.db.execute('SELECT seq FROM sqlite_sequence WHERE name=?', ('news',)).fetchone()      # read before the letters: what comes later is news
        if mine and now - r['seen'] > 60000:
            self._aside(lambda: self.db.execute('UPDATE rooms SET seen=? WHERE id=?', (now, room)))       # the bot's next message comes quickly again
        writers = {w['id']: w for w in self.db.execute('SELECT * FROM users WHERE id IN (SELECT writer FROM letters WHERE room=?)', (room,))}
        owner = self.db.execute('SELECT id, name, avatar FROM users WHERE id=?', (r['owner'],)).fetchone()
        blocked = {b['guest']: b['anon'] for b in self.db.execute('SELECT guest, MIN(anon) anon FROM blocks WHERE room=? GROUP BY guest', (room,))}
        if uid in blocked: raise ApiError(403, 'blocked')
        letters, hidden, guests, nameless = [], 0, {}, []; answers = {p['letter']: p for p in self.db.execute('SELECT * FROM replies WHERE letter IN (SELECT id FROM letters WHERE room=?)', (room,))}; homes = self._homes(r, uid)
        for l in self.db.execute('SELECT * FROM letters WHERE room=? ORDER BY at, id', (room,)):
            w = l['writer']; found = l['opened'] is not None; hidden += not found; person = self._writer(l, writers[w], 'writer' if w == uid else 'owner' if mine else 'guest', room)
            if mine or (found and l['open']):                                 # that somebody left a private letter is the owner's business only
                if l['anon']: nameless.append(l['at'])                         # counted by letters: how many people they are nobody is told
                elif w != r['owner'] and blocked.get(w, 1): was = guests.get(w); guests[w] = {**(was if was and 'account' in was else person), 'at': l['at'] if mine else None}      # somebody blocked for a letter without a name stays in the book: his leaving it would tell whose it was
            if mine or w == uid or (found and l['open']): letters.append(self._letter(l, person, not mine or found or w == uid, w == uid, answers.get(l['id']) if mine or w == uid else None, homes.get(l['id'])))      # the answer is between the two of them, also to a letter that everybody may read
        o = self._person(owner); total = self.db.execute('SELECT COUNT(*) FROM letters WHERE room=?', (room,)).fetchone()[0]
        return {'id': r['id'], 'title': r['title'], 'note': r['note'], 'theme': r['theme'], 'owner': {'name': o['name'], 'avatar': o['avatar']}, 'mine': mine, 'hidden': hidden, 'full': self._full(hidden, total),
                'canLeave': mine or not (r['only_tg'] and auth[0] == 'guest'), 'onlyTelegram': bool(r['only_tg']),
                'guests': sorted(guests.values(), key=lambda g: -(g['at'] or 0))[:60], 'nameless': {'letters': len(nameless), 'at': max(nameless) if mine else None} if nameless else None, 'letters': letters, 'news': last[0] if last else 0}

    def _full(self, hidden, all_): return hidden >= self.c.max_letters_room or all_ >= self.c.max_letters_all

    # -- letters
    def leave(self, auth, room, body):
        c = self.c
        any_place = body.get('pos') is None                                       # he has only written: the game hides it for him
        if not any_place: pos = clean_vector(body.get('pos'), ROOM_MIN, ROOM_MAX); normal = clean_normal(body.get('normal') or [0, 1, 0])
        color = clean_color(body.get('color'))
        text = clean_text(body.get('text'), c.max_text, 'text_long', lines=True); sign = clean_text(body.get('sign'), c.max_sign, 'sign_long'); anon = body.get('anon')       # True: without a name. False: with it, and he has read that his Telegram account goes along. Left out: a page of before, which knew nothing of accounts
        if not text: raise ApiError(400, 'text_empty')
        if anon is not None and not isinstance(anon, bool): raise ApiError(400, 'bad_request')
        if anon: sign = ''
        cid = body.get('cid')
        if cid is None: cid = new_id(9)
        if not isinstance(cid, str) or not ID.fullmatch(cid): raise ApiError(400, 'bad_request')
        now = ms(); wake = []
        with Write(self.db):
            r = self._room(room); u = self.find(auth); q = lambda s, *a: self.db.execute(s, a).fetchone(); browser = auth[0] == 'guest'
            if r['only_tg'] and browser and not (u and u['id'] == r['owner']): raise ApiError(403, 'only_telegram')
            u = u or self.need(auth, clean_text(sign, c.max_sign, 'sign_long', name=True)); uid = u['id']
            if self._blocked(room, uid): raise ApiError(403, 'blocked')
            again = q('SELECT * FROM letters WHERE room=? AND writer=? AND cid=?', room, uid, cid)      # the same letter sent twice over a bad line
            if again: return {**self._letter(again, self._writer(again, u, 'writer'), True, True), 'again': True}, wake      # as it arrived the first time, even if he has changed it since: the page tells him
            if self._full(*q('SELECT COUNT(*) - COUNT(opened), COUNT(*) FROM letters WHERE room=?', room)): raise ApiError(409, 'room_full')
            if uid != r['owner'] and q('SELECT COUNT(*) FROM letters WHERE room=? AND writer=?', room, uid)[0] >= c.max_letters_guest: raise ApiError(409, 'guest_full')
            if q('SELECT COUNT(*) FROM letters WHERE writer=? AND at>?', uid, now - 3600000)[0] >= c.max_letters_hour: raise ApiError(429, 'too_many_letters', retry=600)
            own = uid == r['owner']
            if browser and not own: self._slow(self.ip_room.take((room, auth[2])) or self.whole_room.take(room), 'room_busy')       # a new secret is a new person, the address stays
            self._slow(self.writer.take(auth[1] if browser else auth[1]['id']), 'too_many_letters')      # also when he takes letters back and writes again
            if any_place: pos, normal = self._place(r)
            if not anon and not u['name'] and not own:                        # his line was made by a letter without a name: the first one that bears it tells it at once, as of anybody else, or its owner would see that he had been here before. (made: as in save_me)
                name = clean_text(sign, c.max_sign, 'sign_long', name=True)
                if name: self.db.execute("UPDATE users SET name=?, made=CASE WHEN tg IS NULL THEN ? ELSE made END WHERE id=? AND name=''", (name, now, uid)); u = self.find(auth)
            lid = new_id(12); anon = bool(anon) and not own; account = body.get('anon') is False and not own and not browser and any(official(auth[1]))      # in his own room everybody knows him
            if account and (u['tg_name'], u['tg_username']) != official(auth[1]): self.db.execute('UPDATE users SET tg_name=?, tg_username=? WHERE id=?', (*official(auth[1]), uid))
            self.db.execute('INSERT INTO letters(id,room,writer,cid,pos,normal,color,sign,text,open,at,told,anon,account) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?)',
                            (lid, room, uid, cid, json.dumps(pos), json.dumps(normal), color, '' if anon else sign or u['name'], text, int(body.get('open') is True), now, int(own), int(anon), int(account)))
            visit(self.db, c, uid)                                            # he may have opened the page before midnight: he belongs to the day of his letter
            if not own:
                self.db.execute('INSERT INTO news(user,type,room,letter,who,at,anon) VALUES(?,?,?,?,?,?,?)', (r['owner'], 'letter', room, lid, uid, now, int(anon))); wake.append(r['owner'])
                if q('SELECT tg FROM users WHERE id=? AND tg IS NOT NULL AND can_write=1', r['owner']):
                    self.db.execute("INSERT INTO outbox(room,owner,due,at) VALUES(?,?,?,?) ON CONFLICT(room) WHERE state='new' DO UPDATE SET due=MIN(outbox.due, excluded.due) WHERE outbox.tries=0", (room, r['owner'], self._due(r, now / 1000), now))
            l = q('SELECT * FROM letters WHERE id=?', lid)
        return self._letter(l, self._writer(l, u, 'writer'), True, True), wake

    def _place(self, r):
        """A hiding place the writer leaves to the game: one of those in spots.json, each of them walked to and looked at, and not beside another letter as long as there is room."""
        spots = SPOTS.get(r['theme'])
        if not spots: raise ApiError(400, 'bad_place')
        taken = [json.loads(l['pos']) for l in self.db.execute('SELECT pos FROM letters WHERE room=?', (r['id'],))]
        spots = [s for s in spots if all(math.dist(s[:3], t) > 1 for t in taken)] or spots       # never two in one place while others are free
        free = sorted(random.sample(spots, len(spots)), key=lambda s: -min((math.dist(s[:3], t) for t in taken), default=0))
        s = random.choice(free[:max(1, len(free) // 3)] if taken else free); return s[:3], s[3:]

    def _due(self, r, now):
        """When the bot may write about a new letter: at once (join_seconds). While the owner does not come to see, a minute after the last message about this room, and from the fifth on ten minutes; after messages_day in a day, about all his rooms and with those that already wait, only every hour."""
        c = self.c; every = self.db.execute("SELECT room, due FROM outbox WHERE owner=? AND (state IN ('sent','sending') OR state='new' AND room<>?) AND due>? ORDER BY due DESC", (r['owner'], r['id'], now - 86400)).fetchall(); sent = [x['due'] for x in every if x['room'] == r['id']]
        due = now + c.join_seconds; unseen = sum(x * 1000 > r['seen'] for x in sent)
        if unseen: due = max(due, sent[0] + c.pace_seconds * (1 if unseen < 5 else 10))
        if len(every) >= c.messages_day: due = max(due, every[0]['due'] + c.pace_seconds * 60)
        return due

    def _one(self, room, letter):
        l = self.db.execute('SELECT * FROM letters WHERE id=? AND room=?', (letter, room)).fetchone()
        if not l: raise ApiError(404, 'no_letter')
        return l

    def open_letter(self, auth, room, letter):
        """The owner finds a letter. Others may read it here too when they are allowed to see it anyway; for them everything else does not exist, and for a blocked guest nothing does."""
        r = self._room(room); u = self.find(auth); uid = u['id'] if u else None; l = self._one(room, letter); wake = []
        if self._blocked(room, uid): raise ApiError(404, 'no_letter')
        if uid == r['owner']:
            if l['opened'] is None:
                with Write(self.db):
                    n = self.db.execute('UPDATE letters SET opened=?, told=1 WHERE id=? AND opened IS NULL', (ms(), letter)).rowcount
                    if n and l['writer'] != uid:                                # who wrote before the link was changed does not learn the new one. For somebody blocked an empty line: everybody sees the number of the last news, and a missing one would tell the owner whose letter this was
                        shut = self._blocked(room, l['writer']); self.db.execute('INSERT INTO news(user,type,room,letter,who,at) VALUES(?,?,?,?,?,?)', ('' if shut else l['writer'], 'opened', room if l['at'] > r['linked'] and not shut else '', '' if shut else letter, uid, ms())); wake += [] if shut else [l['writer']]
                l = self._one(room, letter)
        elif not (l['writer'] == uid or (l['open'] and l['opened'] is not None)): raise ApiError(404, 'no_letter')
        w = self.db.execute('SELECT * FROM users WHERE id=?', (l['writer'],)).fetchone()
        return self._letter(l, self._writer(l, w, 'writer' if uid == w['id'] else 'owner' if uid == r['owner'] else 'guest', room), True, l['writer'] == uid, self._reply(letter) if uid in (l['writer'], r['owner']) else None, self._homes(r, uid, letter).get(letter)), wake

    def reply(self, auth, room, letter, body):
        """The owner answers a letter he has found, once. Only its writer reads it: in the game, and from the bot when it may write to him (bot.py). Whether it may is not said, to nobody: of a letter without a name it would tell something about its writer."""
        text = clean_text(body.get('text'), self.c.max_text, 'text_long', lines=True)
        if not text: raise ApiError(400, 'text_empty')
        r = self._owner_only(auth, room); wake = []; now = ms()
        with Write(self.db):
            l = self._one(room, letter); was = self._reply(letter)
            if l['opened'] is None or l['writer'] == r['owner']: raise ApiError(400, 'bad_request')
            if was and was['text'] != text: raise ApiError(409, 'replied')      # the same one once more: the answer to him was lost on its way
            if not was:
                self._slow(self.answers.take(r['owner']), 'too_fast'); self.db.execute('INSERT INTO replies(letter,text,at,due) VALUES(?,?,?,?)', (letter, text, now, now / 1000))
                shut = self._blocked(room, l['writer']); self.db.execute('INSERT INTO news(user,type,room,letter,who,at) VALUES(?,?,?,?,?,?)', ('' if shut else l['writer'], 'reply', room if l['at'] > r['linked'] and not shut else '', '' if shut else letter, r['owner'], now)); wake += [] if shut else [l['writer']]      # as in open_letter
            was = self._reply(letter)
        return {'reply': {'text': was['text'], 'at': was['at']}}, wake

    def card(self, auth, room, letter):
        """May he show the picture of this letter? The owner of the room when he has found it, whoever wrote it when it has been found, but not when he left out his name: showing it would tell. For everybody else it does not exist.
        letter None: the invitation into the room, which only its owner sends out.
        -> his number at Telegram, his language, his own room of this holiday (for the button; None when he has none), and whether he wrote it"""
        if letter is None: r = self._owner_only(auth, room); return {'tg': auth[1]['id'], 'lang': self.find(auth)['lang'], 'room': r['id'], 'mine': False}
        r = self._room(room); u = self.find(auth); l = self._one(room, letter)
        if not u or l['opened'] is None or u['id'] not in (r['owner'], None if l['anon'] else l['writer']) or self._blocked(room, u['id']): raise ApiError(404, 'no_letter')
        home = self.db.execute('SELECT id FROM rooms WHERE owner=? AND theme=?', (u['id'], self.c.theme)).fetchone(); return {'tg': auth[1]['id'], 'lang': u['lang'], 'room': home['id'] if home else None, 'mine': u['id'] != r['owner']}

    def _owner_only(self, auth, room):
        r = self._room(room); u = self.find(auth)
        if not u or u['id'] != r['owner']: raise ApiError(403, 'not_owner')
        return r

    def delete_letter(self, auth, room, letter):
        """The owner deletes any letter in his room; the writer may take his own back until it is found."""
        r = self._room(room); u = self.find(auth); uid = u['id'] if u else None
        with Write(self.db):
            if uid != r['owner'] and (uid is None or self._blocked(room, uid) or not self.db.execute('SELECT 1 FROM letters WHERE id=? AND room=? AND writer=? AND opened IS NULL', (letter, room, uid)).fetchone()): raise ApiError(403, 'not_owner')
            l = self._one(room, letter); self.db.execute('DELETE FROM letters WHERE id=? AND room=?', (letter, room)); self.db.execute('DELETE FROM news WHERE letter=?', (letter,))
            if uid != r['owner']: self.db.execute('INSERT INTO news(user,type,room,letter,who,at,anon) VALUES(?,?,?,?,?,?,?)', (r['owner'], 'taken', room, letter, uid, ms(), l['anon']))          # his open page counts one letter less
        return {'ok': True}, [r['owner']] if uid != r['owner'] else []

    def block(self, auth, room, body, on=True):
        """By guestId, or by letterId for a letter without a name: whom it hits the owner does not learn. So only letters of the same kind go with him, and of the other kind nothing is said or changed. Lifting goes by name only, and whether there is such a guest at all is not said either."""
        r = self._owner_only(auth, room); guest, letter, anon = body.get('guestId'), body.get('letterId'), 0
        if letter is not None:
            if not on or not isinstance(letter, str) or not ID.fullmatch(letter): raise ApiError(400, 'bad_request')
            l = self._one(room, letter); guest, anon = l['writer'], l['anon']
        if not isinstance(guest, str) or not ID.fullmatch(guest) or guest == r['owner']: raise ApiError(400, 'bad_request')
        with Write(self.db):
            if not self.db.execute('SELECT 1 FROM users WHERE id=?', (guest,)).fetchone(): pass
            elif not on: self.db.execute('DELETE FROM blocks WHERE room=? AND guest=? AND anon=0', (room, guest))
            else:
                his = (room, guest, anon)
                self.db.execute('INSERT INTO blocks(room,guest,at,anon) VALUES(?,?,?,?) ON CONFLICT DO NOTHING', (room, guest, ms(), anon))
                self.db.execute('UPDATE letters SET told=1 WHERE room=? AND writer=? AND anon=?', his)       # no message about them any more
                self.db.execute('DELETE FROM news WHERE room=? AND user=?', (room, guest))                    # nothing more about this room for him
                if body.get('removeLetters') is True: self.db.execute('DELETE FROM news WHERE letter IN (SELECT id FROM letters WHERE room=? AND writer=? AND anon=?)', his); self.db.execute('DELETE FROM letters WHERE room=? AND writer=? AND anon=?', his)
        return {'ok': True}

    # -- news for the page
    def news(self, auth, since):
        u = self.find(auth); last = self.db.execute('SELECT seq FROM sqlite_sequence WHERE name=?', ('news',)).fetchone(); last = last[0] if last else 0
        if u is None or since is None: return [], last
        rows = self.db.execute('SELECT n.*, u.id uid, u.name, u.avatar FROM news n JOIN users u ON u.id=n.who WHERE n.user=? AND n.n>? ORDER BY n.n LIMIT 50', (u['id'], since)).fetchall()
        return [{'type': x['type'], 'roomId': x['room'], 'letterId': x['letter'], 'at': x['at'], 'anon': bool(x['anon']), 'from': {'id': None, 'name': '', 'avatar': None} if x['anon'] else {'id': x['uid'], 'name': x['name'], 'avatar': json.loads(x['avatar']) if x['avatar'] else None}} for x in rows], rows[-1]['n'] if len(rows) == 50 else last
    def user_id(self, auth):
        u = self.find(auth); return u['id'] if u else (self.guest_id(auth[1]) if auth[0] == 'guest' else None)
    def tidy(self):
        """Every hour: old news, and what browsers left behind that nobody will miss (guests without a name and a letter after 14 days, rooms without a letter and an avatar after 30). Whoever has told his name stays: if that hung on his letters, the owner could take an anonymous letter away and see who vanishes from the panel."""
        for b in self.buckets: b.tidy()
        days = lambda n: (ms() - n * 86400000,)
        with Write(self.db):
            self.db.execute('DELETE FROM news WHERE at<?', days(7)); self.db.execute("DELETE FROM outbox WHERE state NOT IN ('new','sending') AND at<?", days(7))
            self.db.execute('DELETE FROM rooms WHERE made<? AND NOT EXISTS(SELECT 1 FROM letters l WHERE l.room=rooms.id) AND EXISTS(SELECT 1 FROM users u WHERE u.id=rooms.owner AND u.tg IS NULL AND u.avatar IS NULL)', days(30))
            self.db.execute("DELETE FROM users WHERE made<? AND tg IS NULL AND name='' AND NOT EXISTS(SELECT 1 FROM rooms r WHERE r.owner=users.id) AND NOT EXISTS(SELECT 1 FROM letters l WHERE l.writer=users.id)", days(14))
            self.db.execute('DELETE FROM blocks WHERE room NOT IN (SELECT id FROM rooms)')
        self.db.execute('PRAGMA wal_checkpoint(TRUNCATE)').fetchall()           # deleted letters leave the side file too

# ---------------------------------------------------------------- limits

class Buckets:
    """Token buckets: `rate` a second, `burst` at once. Kept in memory: one process."""
    def __init__(self, rate, burst): self.rate, self.burst, self.b = rate, max(burst, 1), {}
    def take(self, key):
        """0 if allowed, otherwise the seconds to wait."""
        if self.rate <= 0: return 0
        now = time.monotonic(); left, at = self.b.get(key, (self.burst, now)); left = min(self.burst, left + (now - at) * self.rate)
        if left < 1: self.b[key] = (left, now); return max(1, math.ceil((1 - left) / self.rate))
        self.b[key] = (left - 1, now)
        if len(self.b) > 50000: self.tidy()
        return 0
    def tidy(self):
        now = time.monotonic(); self.b = {k: v for k, v in self.b.items() if v[0] + (now - v[1]) * self.rate < self.burst}
        if len(self.b) > 200000: self.b.clear()

# ---------------------------------------------------------------- files of the page

TYPES = {'.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json',
         '.glb': 'model/gltf-binary', '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.woff': 'font/woff', '.woff2': 'font/woff2',
         '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg', '.m4a': 'audio/mp4', '.wav': 'audio/wav', '.txt': 'text/plain; charset=utf-8', '.webmanifest': 'application/manifest+json'}
PACK = {'.html', '.js', '.mjs', '.css', '.json', '.glb', '.svg', '.txt', '.webmanifest', '.wav'}
KEEP = {'.woff', '.woff2', '.mp3', '.ogg', '.m4a', '.wav'}             # kept for a day. Everything else is always asked again (304 when unchanged): new code never meets old models, colliders or pictures
# The server is far from the players (a question takes a third of a second), so on the real one the pages name their files as /v/<version>/js/app.js: the version is the
# fingerprint of the whole web folder, a file under it never changes, and a phone keeps it and never asks again. Modules, models and pictures are named beside each other, so all of them follow.
OWN = re.compile(rb'(\b(?:href|src)=")/?(?=(?:js|css|fonts|tex|data|icons)/)')
SMALL = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'br')          # <fingerprint>.br: the same bytes packed better than gzip can, made before a version is sent out (tools/pack.mjs). Without them everything works

class Files:
    def __init__(self, root, dev, address='', bot='', hello=None):
        self.root, self.dev, self.cache, self.size, self.address, self.bot, self.hello = os.path.realpath(root), dev, {}, 0, address, bot, hello; self.prints = set(); self.version = '' if dev else self.fingerprint()
    def fingerprint(self):
        """Of everything a page can ask for, names and bytes. Read once: the files of a running version do not change. If one does all the same, it is not in prints, and nobody keeps it under this version's name."""
        h = hashlib.sha256()
        for folder, inner, names in os.walk(self.root):
            inner[:] = sorted(x for x in inner if not x.startswith('.') and not (folder == self.root and x.lower() == 'test'))
            for name in sorted(names):
                if name.startswith('.') or os.path.splitext(name)[1].lower() not in TYPES: continue
                full = os.path.join(folder, name)
                try:
                    with open(full, 'rb') as f: data = f.read()
                except OSError: continue
                h.update(b'%s\0%d\0' % (os.path.relpath(full, self.root).encode('utf-8', 'surrogateescape'), len(data))); h.update(data); self.prints.add(hashlib.sha256(data).hexdigest()[:20])
        return h.hexdigest()[:10]
    def path(self, target):
        """The real file for a URL path, or None. Only known kinds of files, nothing hidden, nothing outside web/ (links included)."""
        try: p = unquote_to_bytes(target).decode('utf-8')
        except UnicodeDecodeError: return None
        if '\0' in p or '\\' in p: return None
        parts = [x for x in p.split('/') if x]
        if any(x.startswith('.') for x in parts): return None
        if not self.dev and parts and parts[0].lower() == 'test': return None
        if p.endswith('/'): parts.append('index.html')
        full = os.path.realpath(os.path.join(self.root, *parts))
        if not full.startswith(self.root + os.sep) or os.path.splitext(full)[1].lower() not in TYPES: return None
        return full
    def said(self, data, lang):
        """The link's page (t.html) in the language its link asks for: a chat shows the words beside a link without running the page's script. They are taken from that script."""
        words = {m[1]: (m[2], html.escape(m[3].decode()).encode()) for m in re.finditer(rb"\n\s*(uz|ru|en): \{ page: '([^']*)', title: '[^']*', say: '([^']*)'", data)}
        if lang.encode() not in words or b'uz' not in words: return data
        (page, say), (new_page, new_say) = words[b'uz'], words[lang.encode()]
        return data.replace(b'<html lang="uz">', b'<html lang="%s">' % lang.encode(), 1).replace('Momiq · '.encode() + page, 'Momiq · '.encode() + new_page).replace(b'content="' + say, b'content="' + new_say)
    def get(self, target, lang=None):
        """(type, extension, etag, date, plain bytes, gzip bytes or None, brotli bytes or None, headers of a page); runs in a worker thread, cached until the file changes."""
        full = self.path(target)
        if not full: return None
        try: s = os.stat(full)
        except OSError: return None
        if not stat.S_ISREG(s.st_mode): return None
        hit = self.cache.get((full, lang)); mark = (s.st_mtime_ns, s.st_size)
        if hit and hit[0] == mark: return hit[1]
        with open(full, 'rb') as f: data = f.read()
        ext = os.path.splitext(full)[1].lower(); packed = small = None
        if lang: data = self.said(data, lang)
        if ext == '.html' and self.address:                                # chats want the whole address of the picture beside a link
            data = re.sub(rb'(<meta property="og:image" content=")([^"]*)', lambda m: m[1] + html.escape(urljoin(self.address, m[2].decode())).encode(), data)
        if ext == '.html' and self.bot: data = data.replace(b'<meta name="bot" content="">', b'<meta name="bot" content="%s">' % self.bot.encode())      # t.html must know it at once
        if ext == '.html' and self.hello: data = data.replace(b'<meta name="hello" content="">', b'<meta name="hello" content="%s">' % html.escape(json.dumps(self.hello)).encode())      # the answer of /api/hello: one question less
        if ext == '.html' and self.version: data = OWN.sub(lambda m: m[1] + b'/v/%s/' % self.version.encode(), data)
        if ext in PACK and len(data) > 400:
            packed = gzip.compress(data, 6 if self.dev else 9, mtime=0)
            if len(packed) > len(data) * .95: packed = None
        tag = hashlib.sha256(data).hexdigest()[:20]
        if packed:
            try:
                with open(os.path.join(SMALL, tag + '.br'), 'rb') as f: small = f.read()
            except OSError: pass
        out = (TYPES[ext], ext, '"' + tag + '"', formatdate(s.st_mtime, usegmt=True), data, packed, small, page_headers(data) if ext == '.html' else '')
        if len(data) < 16 << 20:
            if len(self.cache) > 600: self.cache.clear()
            self.cache[full, lang] = (mark, out)
        return out

# ---------------------------------------------------------------- HTTP

REASON = {200: 'OK', 204: 'No Content', 206: 'Partial Content', 304: 'Not Modified', 400: 'Bad Request', 401: 'Unauthorized', 403: 'Forbidden', 404: 'Not Found', 405: 'Method Not Allowed', 408: 'Request Timeout', 409: 'Conflict',
          411: 'Length Required', 413: 'Content Too Large', 416: 'Range Not Satisfiable', 429: 'Too Many Requests', 431: 'Headers Too Large', 500: 'Internal Server Error', 501: 'Not Implemented', 503: 'Service Unavailable'}
CDN = 'https://cdn.jsdelivr.net/npm/three@0.180.0/'                           # as in index.html; anybody can publish on the rest of the CDN
def page_headers(data):
    """Only the scripts written in the page itself may run inside it (by their fingerprint). Telegram shows the page in a frame on the web; nobody else may."""
    own = [code.replace(b'\r\n', b'\n') for attributes, code in re.findall(rb'<script\b([^>]*)>(.*?)</script\s*>', data, re.S | re.I) if not re.search(rb'\bsrc\s*=', attributes, re.I)]
    prints = ''.join(" 'sha256-%s'" % base64.b64encode(hashlib.sha256(code).digest()).decode() for code in dict.fromkeys(own))
    return (f"Content-Security-Policy: default-src 'self' {CDN} data: blob:; script-src 'self'{prints} 'wasm-unsafe-eval' {CDN} https://telegram.org/js/ blob:; "
            "style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self' https://web.telegram.org https://*.telegram.org\r\n"
            "Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=()\r\n")
BUSY = '''<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Momiq</title><body bgcolor="#0b080e" text="#f3e6cf"><center><br><br><br><h2>Momiq</h2>
<p>Hozir juda gavjum. Sahifa o‘zi ochiladi.<p>Сейчас очень много гостей. Страница откроется сама.<p>It is very busy right now. This page opens by itself.</center><script>setTimeout(() => location.reload(), WAIT)</script>'''.encode()      # not the header Refresh: with a # in the address, as in Telegram, it only jumps inside the page
COMMON = 'X-Content-Type-Options: nosniff\r\nReferrer-Policy: same-origin\r\n'

class Request:
    __slots__ = 'method path query headers body ip'.split()

class Connection(asyncio.StreamReaderProtocol):
    """A stream connection that also tells a waiting long poll when the browser has gone."""
    waiter = None
    def _gone(self):
        if self.waiter and not self.waiter.done(): self.waiter.set_result(False)
    def eof_received(self): self._gone(); return super().eof_received()
    def connection_lost(self, exc): self._gone(); super().connection_lost(exc)

CARD = r'/api/rooms/([\w-]{6,60})(?:/letters/([\w-]{6,60})/card/(post|story|file)|/card/(story|file))'      # of a letter, or the invitation into the room

class App:
    def __init__(self, config):
        self.c = config; self.dev = config.host in ('127.0.0.1', 'localhost', '::1') and not config.trust_proxy
        self.files = Files(config.web, self.dev, config.app_url if config.app_url.startswith('https://') else '', config.bot_username and config.bot_token and config.bot_username + ('/' + config.bot_app if config.bot_app else ''), self.greeting()); self.store = None
        self.thread = concurrent.futures.ThreadPoolExecutor(1, 'db'); self.disk = concurrent.futures.ThreadPoolExecutor(2, 'files')
        self.by_ip = Buckets(config.ip_rate, config.ip_burst); self.by_user = Buckets(config.user_rate, config.user_burst); self.letters_ip = Buckets(config.ip_letters_hour / 3600, config.ip_letters_hour)
        self.by_file = Buckets(config.ip_rate * 20, config.ip_burst * 20)        # a visit asks for about 70 files, and a refused one breaks the page: far more than many honest phones behind one address need
        self.by_card = Buckets(60 / 3600, 30); self.card_thread = concurrent.futures.ThreadPoolExecutor(10, 'cards'); self.cards = None; self.large = {}      # pictures of letters: see cards.py. large: how many of them each person is sending just now
        self.busy = {}                                                           # requests being answered now, by address
        self.waiting = {}; self.open = 0; self.server = None; self.tasks = set(); self.stopping = False
        self.routes = [(m, re.compile(p), f) for m, p, f in (
            ('GET', r'/api/hello', self.hello), ('GET', r'/api/me', self.me), ('POST', r'/api/me', self.save_me), ('DELETE', r'/api/me', self.forget), ('POST', r'/api/me/write', self.can_write), ('POST', r'/api/me/lang', self.set_lang), ('GET', r'/api/news', self.news),
            ('POST', r'/api/rooms', self.create_room), ('GET', r'/api/rooms/([\w-]{6,60})', self.room), ('POST', r'/api/rooms/([\w-]{6,60})/letters', self.leave),
            ('POST', r'/api/rooms/([\w-]{6,60})/letters/([\w-]{6,60})/open', self.open_letter), ('DELETE', r'/api/rooms/([\w-]{6,60})/letters/([\w-]{6,60})', self.delete_letter), ('POST', r'/api/rooms/([\w-]{6,60})/letters/([\w-]{6,60})/reply', self.reply), ('POST', CARD, self.card),
            ('POST', r'/api/rooms/([\w-]{6,60})/block', self.block), ('POST', r'/api/rooms/([\w-]{6,60})/unblock', self.unblock),
            ('POST', r'/api/rooms/([\w-]{6,60})/newlink', self.new_link), ('POST', r'/api/rooms/([\w-]{6,60})/clean', self.clean))]

    # -- life
    async def start(self):
        loop = asyncio.get_running_loop(); self.store = await loop.run_in_executor(self.thread, open_or_stop, lambda: Store(self.c), self.c.db)
        def connection():
            reader = asyncio.StreamReader(limit=self.c.max_head, loop=loop); return Connection(reader, self.serve, loop=loop)
        self.server = await loop.create_server(connection, self.c.host, self.c.port, backlog=1024, reuse_address=True)
        self.port = self.server.sockets[0].getsockname()[1]; self.keeper = loop.create_task(self.tidy()); return self
    async def tidy(self):
        while True:
            await asyncio.sleep(3600)
            for b in (self.by_ip, self.by_file, self.by_user, self.letters_ip, self.by_card): b.tidy()
            try: await self.db(self.store.tidy)
            except Exception as e: print('tidy failed:', type(e).__name__, file=sys.stderr)
    async def stop(self):
        self.stopping = True; self.server.close(); self.keeper.cancel()
        for waiters in list(self.waiting.values()):
            for w in waiters:
                if not w.done(): w.set_result(True)
        await asyncio.sleep(.05)
        for t in list(self.tasks): t.cancel()
        await asyncio.gather(*self.tasks, return_exceptions=True)
        await asyncio.get_running_loop().run_in_executor(self.thread, self.store.db.close); self.thread.shutdown(); self.disk.shutdown(); self.card_thread.shutdown(wait=False)
    def db(self, f, *a): return asyncio.get_running_loop().run_in_executor(self.thread, f, *a)

    # -- one connection, many requests
    async def serve(self, reader, writer):
        task = asyncio.current_task(); self.tasks.add(task); self.open += 1; first = True
        try:
            if self.open > self.c.max_connections: await self.send(writer, 503, b'', keep=False); return
            sock = writer.get_extra_info('socket')
            if sock is not None and sock.family in (socket.AF_INET, socket.AF_INET6): sock.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            while not self.stopping:
                try: head = await asyncio.wait_for(reader.readuntil(b'\r\n\r\n'), 15 if first else 75)
                except asyncio.LimitOverrunError: await self.send(writer, 431, b'', keep=False); return
                except (asyncio.TimeoutError, asyncio.IncompleteReadError): return
                first = False
                if not await self.one(head, reader, writer): return
        except (ConnectionError, asyncio.TimeoutError, asyncio.CancelledError, OSError): pass
        finally:
            self.open -= 1; self.tasks.discard(task)
            try: writer.close()
            except Exception: pass

    async def one(self, head, reader, writer):
        """Reads and answers one request; returns whether the connection stays open."""
        r = Request()
        try:
            lines = head.decode('latin-1').split('\r\n'); m = re.fullmatch(r'([A-Z]{3,7}) (/[^\s\x00-\x20]*) HTTP/1\.([01])', lines[0])
            if not m: raise ApiError(400, 'bad_request')
            r.method, target, minor = m.groups(); r.path, _, r.query = target.partition('?'); r.headers = {}
            for line in lines[1:]:
                if not line: continue
                k, colon, v = line.partition(':'); k = k.lower()
                if not colon or not re.fullmatch(r"[!#$%&'*+.^_`|~0-9a-z-]+", k) or (k in r.headers and k in ('content-length', 'host', 'authorization', 'x-guest')): raise ApiError(400, 'bad_request')
                r.headers[k] = r.headers[k] + ',' + v.strip() if k in r.headers else v.strip()
            keep = minor == '1' and r.headers.get('connection', '').lower() != 'close'
            if 'transfer-encoding' in r.headers: raise ApiError(411, 'bad_request')
            n = r.headers.get('content-length', '0')
            if not re.fullmatch(r'\d{1,9}', n): raise ApiError(400, 'bad_request')
            n = int(n)
        except ApiError as e: await self.send(writer, e.status, json.dumps({'error': e.code}).encode(), 'application/json', keep=False); return False
        # who asks is known now: his limits come before his body, and what he keeps open is counted
        r.ip = self.caller(r, writer); here = self.busy.get(r.ip, 0); api = r.path.startswith('/api/'); asks = r.ip + ' asks' if api and r.path not in ('/api/news', '/api/hello') else None
        wait = 20 if here >= self.c.max_open_ip > 0 else 3 if asks and self.busy.get(asks, 0) >= self.c.max_api_ip > 0 else (self.by_ip if api and r.path != '/api/hello' else self.by_file).take(r.ip)      # hello is a constant: refusing it would send the page into its trial mode
        if wait:
            if n:
                try: await asyncio.wait_for(reader.readexactly(min(n, self.c.max_body)), 1)      # mostly here already; otherwise the browser may see a broken line instead of the answer
                except (asyncio.TimeoutError, asyncio.IncompleteReadError): pass
            page = not api and 'text/html' in r.headers.get('accept', '')      # somebody who opens the game sees words, and the page comes by itself
            keep = keep and not n; await self.send(writer, 429, BUSY.replace(b'WAIT', b'%d' % (wait * 1000)) if page else json.dumps({'error': 'too_fast', 'retry': wait}).encode(), 'text/html; charset=utf-8' if page else 'application/json', f'Retry-After: {wait}\r\nCache-Control: no-store\r\n', keep, r.method == 'HEAD'); return keep
        held = [r.ip, asks] if asks else [r.ip]
        for k in held: self.busy[k] = self.busy.get(k, 0) + 1
        try: return await self.answer(r, n, keep, reader, writer)
        finally:
            for k in held:
                self.busy[k] -= 1
                if not self.busy[k]: del self.busy[k]

    async def answer(self, r, n, keep, reader, writer):
        t = time.perf_counter(); route = '-'
        no = ApiError(413, 'too_big'); hit = r.method == 'POST' and self.c.max_body < n <= self.c.max_card and re.fullmatch(CARD, r.path)
        if hit:                                                                 # the picture of a letter. Whether he may show it is asked before he takes a place: otherwise a few strangers could hold them all
            try:
                who = (await self.db(self.store.card, self.telegram_only(r), hit.group(1), hit.group(2)))['tg']
                if self.large.get(who, 0) >= 2 or sum(self.large.values()) >= 30: raise ApiError(503, 'busy', retry=5)
            except ApiError as e: no = e
            except sqlite3.OperationalError: no = ApiError(503, 'busy')
            else:
                self.large[who] = self.large.get(who, 0) + 1
                try: return await self.answer_whole(r, n, keep, reader, writer, t, route, 60)
                finally:
                    self.large[who] -= 1
                    if not self.large[who]: del self.large[who]
        if n > self.c.max_body:
            left = n if n <= 1 << 20 else 0                                   # swallow it, otherwise the browser sees a broken line instead of the answer
            while left > 0:
                got = len(await asyncio.wait_for(reader.read(min(left, 65536)), self.c.body_seconds)); left -= got
                if not got: break
            await self.send(writer, no.status, json.dumps({'error': no.code, **no.extra}).encode(), 'application/json', keep=False); return False
        return await self.answer_whole(r, n, keep, reader, writer, t, route, self.c.body_seconds)
    async def large_body(self, reader, n, seconds):
        """However slow his line is he has so many seconds, but not ten of them without a single byte."""
        end = time.monotonic() + seconds; parts = []
        while n:
            part = await asyncio.wait_for(reader.read(min(n, 65536)), max(.1, min(10, end - time.monotonic())))
            if not part: raise asyncio.IncompleteReadError(b'', n)
            parts.append(part); n -= len(part)
        return b''.join(parts)
    async def answer_whole(self, r, n, keep, reader, writer, t, route, seconds):
        try: r.body = await (self.large_body(reader, n, seconds) if n > self.c.max_body else asyncio.wait_for(reader.readexactly(n), seconds)) if n else b''
        except asyncio.IncompleteReadError: return False
        if r.path.startswith('/api/'):
            status, out, extra = 200, None, ''
            try:
                found = False
                for method, pattern, f in self.routes:
                    hit = pattern.fullmatch(r.path)
                    if not hit: continue
                    found = True
                    if method == r.method: route = f.__name__; out = await f(r, writer, *hit.groups()); break
                else: raise ApiError(405 if found else 404, 'bad_request')
            except ApiError as e:
                status = e.status; out = {'error': e.code, **e.extra}
                if 'retry' in e.extra: extra = f"Retry-After: {e.extra['retry']}\r\n"
            except sqlite3.OperationalError as e: status, out = 503, {'error': 'busy'}; print('database:', e, file=sys.stderr)       # SQLite's own words: "database or disk is full", "database is locked"
            except (ConnectionError, asyncio.CancelledError): raise
            except Exception as e:                                        # the kind and the place, never the content
                tb = e.__traceback__
                while tb.tb_next: tb = tb.tb_next
                status, out = 500, {'error': 'server'}; print(f'error in {route}: {type(e).__name__} line {tb.tb_lineno}', file=sys.stderr)
            data = json.dumps(out, ensure_ascii=False, separators=(',', ':')).encode('utf-8', 'replace'); out = None      # let go of it: a slow line may take a minute
            if len(data) > 1400 and 'gzip' in r.headers.get('accept-encoding', ''): data = gzip.compress(data, 5, mtime=0); extra += 'Content-Encoding: gzip\r\n'
            await self.send(writer, status, data, 'application/json; charset=utf-8', extra + 'Cache-Control: no-store\r\nVary: Accept-Encoding\r\n', keep)
        elif r.path.startswith('/card/'): status = await self.picture(r, writer, keep); route = 'picture'
        else: status = await self.static(r, writer, keep); route = 'file'
        if self.c.log: print(f'{r.method} {route} {status} {(time.perf_counter() - t) * 1000:.1f} ms', flush=True)
        return keep and not self.stopping

    def caller(self, r, writer):
        if self.c.trust_proxy and r.headers.get('x-forwarded-for'): ip = r.headers['x-forwarded-for'].split(',')[-1].strip()[:64]       # the last one was written by our own proxy
        else: ip = (writer.get_extra_info('peername') or ('?',))[0]
        try: a = ipaddress.ip_address(ip.split('%')[0])
        except ValueError: return '?'
        return str(a) if a.version == 4 else str(a.ipv4_mapped) if a.ipv4_mapped else '%x::/64' % (int(a) >> 64)        # IPv6: one home has a whole /64

    async def send(self, writer, status, body, kind='text/plain; charset=utf-8', extra='', keep=True, bodyless=False):
        writer.write((f'HTTP/1.1 {status} {REASON.get(status, "")}\r\n' + (f'Content-Type: {kind}\r\n' if status not in (204, 304) else '') + (f'Content-Length: {len(body)}\r\n' if status not in (204, 304) else '') +
                      COMMON + extra + ('' if keep else 'Connection: close\r\n') + '\r\n').encode('latin-1'))
        if not bodyless:
            view = memoryview(body)
            for i in range(0, len(body), 65536): writer.write(view[i:i + 65536]); await asyncio.wait_for(writer.drain(), 60)
        else: await asyncio.wait_for(writer.drain(), 60)

    async def static(self, r, writer, keep):
        if r.method not in ('GET', 'HEAD'): await self.send(writer, 405, b'', extra='Allow: GET, HEAD\r\n', keep=keep); return 405
        m = re.fullmatch(r'/v/([0-9a-f]{10})(/.+)', r.path); path, fresh = (m[2], m[1] == self.files.version) if m else (r.path, False)      # a page opened before the present version gets the present file, but must not keep it under the old name
        door = re.fullmatch(r'/t(/[\w-]{6,60})?/?', path); lang = re.search(r'(?:^|&)l=(ru|en)(?:&|$)', r.query or '') if door else None
        f = await asyncio.get_running_loop().run_in_executor(self.disk, self.files.get, '/t.html' if door else path, lang and lang[1])      # /t/<room>: the link of a story
        if m and f and f[1] == '.html': f = None                                 # a page has one address
        if not f: await self.send(writer, 404, 'Bunday sahifa yo‘q · Такой страницы нет · No such page'.encode(), keep=keep, bodyless=r.method == 'HEAD'); return 404
        kind, ext, tag, date, data, packed, small, page = f
        cache = 'public, max-age=31536000, immutable' if fresh and tag.strip('"') in self.files.prints else 'public, max-age=86400, stale-while-revalidate=604800' if ext in KEEP and not self.dev else 'no-cache'
        extra = f'Cache-Control: {cache}\r\nETag: {tag}\r\nLast-Modified: {date}\r\n' + ('Vary: Accept-Encoding\r\n' if packed else '') + page
        if tag in r.headers.get('if-none-match', ''): await self.send(writer, 304, b'', extra=extra, keep=keep, bodyless=True); return 304
        status = 200; m = re.fullmatch(r'bytes=(\d{0,12})-(\d{0,12})', r.headers.get('range', ''))
        if m and (m.group(1) or m.group(2)) and not packed:                                              # Safari asks for sound in pieces
            n = len(data); a = int(m.group(1)) if m.group(1) else max(0, n - int(m.group(2))); b = min(n - 1, int(m.group(2)) if m.group(1) and m.group(2) else n - 1)
            if a > b: await self.send(writer, 416, b'', extra=f'Content-Range: bytes */{n}\r\n', keep=keep); return 416
            data = data[a:b + 1]; status = 206; extra += f'Content-Range: bytes {a}-{b}/{n}\r\n'
        else:
            takes = {x.split(';')[0].strip() for x in r.headers.get('accept-encoding', '').lower().split(',') if not re.search(r';\s*q=0(\.0*)?\s*$', x)}
            if small and 'br' in takes: data = small; extra += 'Content-Encoding: br\r\n'
            elif packed and 'gzip' in takes: data = packed; extra += 'Content-Encoding: gzip\r\n'
        if ext in ('.mp3', '.ogg', '.m4a', '.wav'): extra += 'Accept-Ranges: bytes\r\n'
        await self.send(writer, status, data, kind, extra, keep, r.method == 'HEAD'); return status

    # -- the API
    def who(self, r):
        h = r.headers.get('authorization', '')
        if h[:4].strip() == 'tma': u = check_init_data(h[4:], self.c.bot_token, self.c.initdata_max_age); auth = ('tg', u, r.ip); key = 't%d' % u['id']
        else:
            s = h[6:] if h[:6] == 'guest ' else r.headers.get('x-guest', '')                          # Authorization is the better place: web servers leave it out of their logs
            if not re.fullmatch(r'[A-Za-z0-9_-]{43}', s): raise ApiError(401, 'who')                    # 256 random bits
            d = hashlib.sha256(s.encode()).digest(); auth = ('guest', d, r.ip); key = d
        wait = self.by_user.take(key)
        if wait: raise ApiError(429, 'too_fast', retry=wait)
        return auth
    @staticmethod
    def body(r):
        try: b = json.loads(r.body.decode('utf-8'))
        except (ValueError, RecursionError): raise ApiError(400, 'bad_json')
        if not isinstance(b, dict): raise ApiError(400, 'bad_json')
        return b

    async def hello(self, r, w): return self.greeting()
    def greeting(self): return {'app': APP, 'v': VERSION, 'bot': self.c.bot_username if self.c.bot_token and self.c.bot_username else None, 'botApp': self.c.bot_app or None, 'channel': self.c.channel or None, 'telegram': bool(self.c.bot_token)}
    async def me(self, r, w): return await self.db(self.store.me, self.who(r))
    async def save_me(self, r, w): return await self.db(self.store.save_me, self.who(r), self.body(r))
    async def forget(self, r, w):
        auth = self.who(r); out = await self.db(self.store.forget, auth)
        if self.cards and auth[0] == 'tg': self.cards.forget(auth[1]['id'])
        return out
    async def set_lang(self, r, w): return await self.db(self.store.set_lang, self.who(r), self.body(r))
    async def can_write(self, r, w): return await self.db(self.store.can_write, self.who(r), self.body(r))
    async def create_room(self, r, w): return await self.db(self.store.create_room, self.who(r), self.body(r))
    async def room(self, r, w, room): return await self.db(self.store.room, self.who(r), room)
    async def delete_letter(self, r, w, room, letter): out, wake = await self.db(self.store.delete_letter, self.who(r), room, letter); self.wake(wake); return out
    async def block(self, r, w, room): return await self.db(self.store.block, self.who(r), room, self.body(r))
    async def unblock(self, r, w, room): return await self.db(self.store.block, self.who(r), room, self.body(r), False)
    async def new_link(self, r, w, room): return await self.db(self.store.new_link, self.who(r), room)
    async def clean(self, r, w, room): return await self.db(self.store.clean, self.who(r), room)
    async def leave(self, r, w, room):
        auth, body = self.who(r), self.body(r); wait = auth[0] == 'guest' and self.letters_ip.take(r.ip)
        if wait: raise ApiError(429, 'too_fast', retry=wait)
        letter, wake = await self.db(self.store.leave, auth, room, body); self.wake(wake); return letter
    async def open_letter(self, r, w, room, letter): out, wake = await self.db(self.store.open_letter, self.who(r), room, letter); self.wake(wake); return out
    async def reply(self, r, w, room, letter): out, wake = await self.db(self.store.reply, self.who(r), room, letter, self.body(r)); self.wake(wake); return out

    def telegram_only(self, r):
        auth = self.who(r)
        if auth[0] != 'tg': raise ApiError(403, 'only_telegram')
        return auth
    async def card(self, r, w, room, letter, kind, plain=None):
        """The picture of a letter, or (plain: its kind) the invitation into the room, drawn by the page: post = for a chat or a channel, story = into his own chat, file = for his phone."""
        auth = self.telegram_only(r)
        if picture_kind(r.body) != 'jpeg' or r.body[-2:] != b'\xff\xd9': raise ApiError(400, 'bad_request')
        kind = kind or plain; who = await self.db(self.store.card, auth, room, letter); wait = self.by_card.take(who['tg'])
        if wait: raise ApiError(429, 'too_fast', retry=wait)
        from bot import Failed; loop = asyncio.get_running_loop()
        if not self.cards: import cards; self.cards = cards.Cards(self.c)
        if kind == 'file': loop.call_later(self.cards.KEEP + 1, self.cards.tidy); return self.cards.keep(who['tg'], r.body)
        began = time.monotonic()
        def in_time(f, *a):
            if time.monotonic() - began > 40: raise Failed(0)                     # the page has given up by now (api.js, sendCard)
            return f(*a)
        try: out = await loop.run_in_executor(self.card_thread, in_time, *((self.cards.post, who['tg'], who['lang'], who['room'], who['mine'], r.body) if kind == 'post' else (self.cards.story, who['tg'], who['lang'], who['room'], r.body)))
        except Failed as e:
            if e.status == 403 or e.status == 400 and re.search(r'chat not found|(PEER|USER)_ID_INVALID|deactivated|initiate', e.about, re.I): raise ApiError(409, 'no_chat')      # he has never pressed Start, or has blocked the bot
            print(f'card: Telegram answered {e.status}', e.about[:120], file=sys.stderr); raise ApiError(429, 'too_fast', retry=e.wait) if e.wait else ApiError(502, 'telegram')
        why = out.pop('why', None)
        if why is not None: print('card: not prepared:', why, file=sys.stderr)      # Telegram's own words, for instance that something is switched off at BotFather
        return out
    async def picture(self, r, writer, keep):
        """A picture for the phone of whoever has just drawn it. Telegram's app fetches it, not the page: so the address is all it needs."""
        m = re.fullmatch(r'/card/([\w-]{32})\.jpg', r.path); data = self.cards.get(m.group(1)) if m and self.cards else None; bare = r.method == 'HEAD'
        if r.method not in ('GET', 'HEAD') or not data: await self.send(writer, 404, b'', keep=keep, bodyless=bare); return 404
        await self.send(writer, 200, data, 'image/jpeg', 'Content-Disposition: attachment; filename="momiq.jpg"\r\nAccess-Control-Allow-Origin: https://web.telegram.org\r\nCache-Control: private, no-store\r\nX-Robots-Tag: noindex\r\n', keep, bare); return 200

    def wake(self, users):
        for u in users:
            for f in self.waiting.get(u, ()):
                if not f.done(): f.set_result(True)
    async def news(self, r, w):
        """Long poll: answers at once when there is something after `since`, otherwise when something happens or after ~25 s (wait=0: at once)."""
        auth = self.who(r); q = dict(parse_qsl(r.query)); since = q.get('since', '')
        since = int(since) if re.fullmatch(r'\d{1,15}', since) else None
        user = await self.db(self.store.user_id, auth); fut = asyncio.get_running_loop().create_future()
        mine = self.waiting.setdefault(user, []); mine.append(fut); proto = w.transport.get_protocol(); proto.waiter = fut      # wait first, then look: nothing slips through
        while len(mine) > 4: mine.pop(0).cancel() if mine[0].done() else mine.pop(0).set_result(True)       # a person with many tabs
        try:
            events, last = await self.db(self.store.news, auth, since)
            if not events and since is not None and q.get('wait') != '0' and not self.stopping and user:
                try: await asyncio.wait_for(fut, self.c.poll_seconds + random.random() * 4)
                except asyncio.TimeoutError: pass
                else:
                    if fut.result() is False: raise ConnectionError
                    events, last = await self.db(self.store.news, auth, since)
        finally:
            proto.waiter = None
            if fut in mine: mine.remove(fut)
            if not mine and self.waiting.get(user) is mine: del self.waiting[user]
        return {'since': last, 'events': events}

def backup(config, folder):
    os.makedirs(folder, mode=0o700, exist_ok=True); path = os.path.join(folder, time.strftime('rooms-%u.db')); part = path + '.part'
    if os.path.exists(part): os.remove(part)
    os.close(os.open(part, os.O_CREAT | os.O_RDWR, 0o600)); a = sqlite3.connect(f'file:{quote(os.path.abspath(config.db))}?mode=rw', uri=True, timeout=20); b = sqlite3.connect(part)
    a.backup(b); b.execute('PRAGMA journal_mode=DELETE')                    # one plain file, no -wal beside it
    ok = b.execute('PRAGMA integrity_check').fetchone()[0]; a.close(); b.close()
    if ok != 'ok': raise SystemExit('the copy is damaged: ' + part)
    for x in ('-wal', '-shm'):                                                # Apple's SQLite leaves these behind
        if os.path.exists(part + x): os.remove(part + x)
    os.replace(part, path); return path

async def main():
    c = Config(); app = App(c); loop = asyncio.get_running_loop(); done = asyncio.Event()
    for s in (signal.SIGINT, signal.SIGTERM): loop.add_signal_handler(s, done.set)
    try: import resource; soft, hard = resource.getrlimit(resource.RLIMIT_NOFILE); want = c.max_connections + 200; soft < want and resource.setrlimit(resource.RLIMIT_NOFILE, (want if hard == resource.RLIM_INFINITY else min(want, hard), hard))
    except (ImportError, ValueError, OSError): pass
    try: await app.start()
    except OSError as e: raise SystemExit(f'cannot listen on {c.host}:{c.port}: {e.strerror}')
    print(f'http://{c.host}:{app.port}/   Telegram: {"on" if c.bot_token else "off (no BOT_TOKEN)"}   theme: {c.theme}', flush=True)
    await done.wait(); await app.stop()

if __name__ == '__main__':
    if sys.argv[1:2] == ['--backup'] and len(sys.argv) == 3: print(backup(Config(), sys.argv[2]))
    else: asyncio.run(main()); sys.stdout.flush(); sys.stderr.flush(); os._exit(0)                      # everything is closed; a thread that still waits for Telegram must not hold up a restart
