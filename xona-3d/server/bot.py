#!/usr/bin/env python3
"""The Telegram bot: tells room owners about new letters and answers /start. Python 3.9+, standard library only.

  python3 server/bot.py      (runs beside server.py on the same computer; both use the same database file)

Needs BOT_TOKEN; BOT_USERNAME, BOT_APP and APP_URL make the buttons, ADMIN_IDS and PANEL_URL the one to the owner's panel (panel.py). The token is never printed: every error is reduced to its kind.
"""
import concurrent.futures, http.client, json, os, random, re, signal, sqlite3, sys, threading, time
from urllib.parse import urlsplit

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from server import Config, Write, open_db, open_or_stop, ID, back_again, keep_account, new_person, visit

PER_SECOND = 25        # Telegram allows about 30 messages a second in all
MAX_WAIT, MAX_TRIES = 600, 150     # Telegram or our own line may be away for hours: again every ten minutes, for about a day
NO_KEY = 'Telegram does not know this BOT_TOKEN: check server/.env'

class Failed(Exception):
    """status: HTTP status (0 = no answer), wait: seconds Telegram asks for"""
    def __init__(self, status, wait=0, about=''): super().__init__(f'status {status}'); self.status, self.wait, self.about = status, wait, about

class Telegram:
    """Calls Bot API methods over kept-open connections, one per thread."""
    def __init__(self, base, token): u = urlsplit(base); self.tls, self.host, self.prefix, self.token, self.local = u.scheme == 'https', u.netloc, u.path, token, threading.local()
    def call(self, method, params, timeout=15):
        body = json.dumps(params).encode()
        for attempt in (0, 1):
            c = getattr(self.local, 'c', None); fresh = c is None
            try:
                if fresh: c = self.local.c = (http.client.HTTPSConnection if self.tls else http.client.HTTPConnection)(self.host, timeout=timeout)
                if c.sock: c.sock.settimeout(timeout)
                else: c.timeout = timeout
                c.request('POST', f'{self.prefix}/bot{self.token}/{method}', body, {'Content-Type': 'application/json'}); r = c.getresponse(); status, data = r.status, r.read(4 << 20)
                break
            except (http.client.RemoteDisconnected, BrokenPipeError, ConnectionResetError):
                self.drop()
                if fresh or attempt: raise Failed(0) from None                 # an old connection may simply have been closed: once more
            except (OSError, http.client.HTTPException): self.drop(); raise Failed(0) from None
        try: out = json.loads(data)
        except ValueError: out = {}
        if status == 200 and out.get('ok'): return out.get('result')
        raise Failed(status if status != 200 else 500, (out.get('parameters') or {}).get('retry_after', 0), str(out.get('description', ''))[:200])
    def drop(self):
        c = getattr(self.local, 'c', None); self.local.c = None
        if c: c.close()

# ---------------------------------------------------------------- words

def harmless(name):
    """A guest's name as plain words: nothing that Telegram would turn into a link or a mention."""
    name = re.sub(r'[@/:\\#]+', ' ', name); name = re.sub(r'[.\u2024\u3002\uff0e\uff61](?!\s|$)', ' ', name)
    return re.sub(r'\s+', ' ', name).strip()[:24] or 'Bir mehmon'

def letter_text(letters):
    """letters: (writer's id, his name or None when Telegram does not know him), one per letter; (None, None) for one without a name.
    What strangers call themselves is not pushed into anybody's Telegram."""
    if len(letters) > 1: return f'{len(letters)} ta xat yashirildi. Topasizmi?'
    (writer, name), = letters; who = 'Kimdir' if writer is None else harmless(name or ''); return f'{who} xat yashirdi. Topasizmi?'

def which_room(title, theme):
    """For an owner of several rooms. Their titles are often the same, the holiday never is."""
    holiday = theme.replace('-', ' ').capitalize(); return f'\n\nXona: {title} ({holiday})' if title else f'\n\nXona: {holiday}'

START, START_GUEST = 'O‘yinni oching.\nDo‘stlaringizni xonangizga chaqiring.', 'Do‘stingiz xonasiga kiring.\nXat yashiring.'

class Bot:
    def __init__(self, config, log=print):
        self.c, self.log = config, log; self.tg = Telegram(config.telegram_api, config.bot_token); self.db = open_db(config.db); self.lock = threading.Lock()       # one connection, used by one thread at a time
        self.stop = threading.Event(); self.pause = 0; self.gate = 0; self.gate_lock = threading.Lock(); self.pool = concurrent.futures.ThreadPoolExecutor(8, 'send'); self.told = {}; self.asked = set()
        with self.lock, Write(self.db):                                      # stopped in the middle of sending last time: those letters are told again
            self.db.execute("UPDATE letters SET told=0 WHERE opened IS NULL AND EXISTS(SELECT 1 FROM outbox o WHERE o.state='sending' AND o.room=letters.room AND letters.at>=o.at AND letters.writer<>o.owner) AND NOT EXISTS(SELECT 1 FROM blocks b WHERE b.room=letters.room AND b.guest=letters.writer AND b.anon=letters.anon)")
            self.db.execute("UPDATE OR IGNORE outbox SET state='new' WHERE state='sending'"); self.db.execute("UPDATE outbox SET state='joined' WHERE state='sending'")       # newer letters already wait: those go with them

    def tell(self, text):
        """The same trouble is written down once a minute, not once for every owner."""
        now = time.monotonic()
        if now - self.told.get(text, -60) >= 60: self.told[text] = now; self.log(text)
    def quiet(self):
        """Is it night where the players live?"""
        a, b = self.c.quiet; h = time.gmtime(time.time() + self.c.utc_offset * 3600).tm_hour; return a <= h < b if a <= b else h >= a or h < b

    def button(self, text, room=None):
        """A named Mini App by its t.me link, otherwise the page itself as web_app, otherwise the bot's main app."""
        c = self.c; start = f'?startapp=r_{room}' if room else '?startapp'
        if c.bot_username and c.bot_app: b = {'url': f'https://t.me/{c.bot_username}/{c.bot_app}{start}'}
        elif c.app_url.startswith('https://'): b = {'web_app': {'url': c.app_url + (('&' if '?' in c.app_url else '?') + 'room=' + room if room else '')}}
        elif c.bot_username: b = {'url': f'https://t.me/{c.bot_username}{start}'}
        else: return None
        return {'inline_keyboard': [[{'text': text, **b}]]}
    def message(self, chat, text, markup, silent=False):
        out = {'chat_id': chat, 'text': text, 'link_preview_options': {'is_disabled': True}}
        if silent: out['disable_notification'] = True
        if markup: out['reply_markup'] = markup
        return out

    # -- letters -> messages
    def due(self, limit=PER_SECOND):
        """Takes the messages whose time has come. Letters opened, deleted or blocked meanwhile are not mentioned any more."""
        now = time.time(); jobs = []
        with self.lock:
            if not self.db.execute("SELECT 1 FROM outbox WHERE state='new' AND due<=? LIMIT 1", (now,)).fetchone(): return jobs
            with Write(self.db):
                for o in self.db.execute("SELECT o.*, u.tg, u.can_write FROM outbox o JOIN users u ON u.id=o.owner WHERE o.state='new' AND o.due<=? ORDER BY o.due LIMIT ?", (now, limit)).fetchall():
                    letters = self.db.execute('SELECT l.id, l.at, l.writer, l.anon, u.name, u.tg FROM letters l JOIN users u ON u.id=l.writer WHERE l.room=? AND l.told=0 AND l.opened IS NULL ORDER BY l.at', (o['room'],)).fetchall()
                    if not letters or not o['can_write'] or not o['tg']: self.db.execute("UPDATE outbox SET state='dropped' WHERE n=?", (o['n'],)); continue
                    self.db.execute("UPDATE outbox SET state='sending', at=MIN(at, ?) WHERE n=?", (letters[0]['at'], o['n'])); self.db.executemany('UPDATE letters SET told=1 WHERE id=?', [(l['id'],) for l in letters])
                    r = self.db.execute('SELECT title, theme, (SELECT COUNT(*) FROM rooms x WHERE x.owner=rooms.owner) n FROM rooms WHERE id=?', (o['room'],)).fetchone()
                    jobs.append((dict(o, which=which_room(r['title'], r['theme']) if r['n'] > 1 else ''), [l['id'] for l in letters], [(None, None) if l['anon'] else (l['writer'], l['name'] if l['tg'] else None) for l in letters]))
        return jobs
    def wait_turn(self):
        with self.gate_lock: at = self.gate = max(self.gate + 1 / PER_SECOND, time.monotonic(), self.pause)
        while not self.stop.is_set():
            left = max(at, self.pause) - time.monotonic()
            if left <= 0: return True
            self.stop.wait(min(left, 1))
        return False
    def send(self, job):
        o, ids, letters = job
        if not self.wait_turn(): return self.again(o, ids, 0, count=False)
        try: self.tg.call('sendMessage', self.message(o['tg'], letter_text(letters) + o['which'], self.button('Xonamga kirish', o['room']), self.quiet()))
        except Failed as e:
            if e.status == 429: self.pause = time.monotonic() + max(1, e.wait); return self.again(o, ids, max(1, e.wait) + random.random(), count=False)
            if e.status == 0 or e.status >= 500: return self.again(o, ids, min(MAX_WAIT, 5 * 2 ** o['tries']) * (.8 + .4 * random.random()))
            if e.status in (401, 404): self.again(o, ids, 0, count=False); self.tell(NO_KEY); self.stop.set(); return       # the key was changed: everything waits for the new one
            if e.status != 403 and not re.search('chat not found|user is deactivated|PEER_ID_INVALID', e.about, re.I):      # not his doing (our button, our text): he keeps his setting and gets the message once it is put right
                self.tell(f'message refused, status {e.status}: ' + re.sub(r"'[^']*'|\S*[/=]\S*", '...', e.about)); return self.again(o, ids, MAX_WAIT)       # without addresses: they hold the room's id
            with self.lock, Write(self.db):                                     # the person stopped the bot, or there is no such chat. Never knock again
                self.db.execute("UPDATE outbox SET state='refused' WHERE n=?", (o['n'],)); self.untold(ids)
                self.db.execute('UPDATE users SET can_write=0 WHERE id=?', (o['owner'],)); self.db.execute("UPDATE outbox SET state='dropped' WHERE owner=? AND state='new'", (o['owner'],))
            self.tell(f'message refused, status {e.status}'); return
        with self.lock, Write(self.db): self.db.execute("UPDATE outbox SET state='sent', due=? WHERE n=?", (time.time(), o['n']))      # server.py reckons the next one from here
    def untold(self, ids):
        """The next message counts them (but not those of somebody blocked meanwhile)."""
        self.db.executemany('UPDATE letters SET told=0 WHERE id=? AND opened IS NULL AND NOT EXISTS(SELECT 1 FROM blocks b WHERE b.room=letters.room AND b.guest=letters.writer AND b.anon=letters.anon)', [(i,) for i in ids])
    def again(self, o, ids, delay, count=True):
        tries = o['tries'] + count
        with self.lock, Write(self.db):
            self.untold(ids); due = time.time() + delay; now = self.db.execute('SELECT room FROM outbox WHERE n=?', (o['n'],)).fetchone()
            if not now: return                                                  # the room is gone meanwhile
            if tries >= MAX_TRIES: self.db.execute("UPDATE outbox SET state='failed', tries=? WHERE n=?", (tries, o['n'])); self.tell('message given up'); return
            if self.db.execute("SELECT 1 FROM outbox WHERE room=? AND state='new'", (now['room'],)).fetchone():                  # newer letters already wait: go with them
                self.db.execute("UPDATE outbox SET state='joined' WHERE n=?", (o['n'],)); self.db.execute("UPDATE outbox SET tries=MAX(tries,?), due=MAX(due,?) WHERE room=? AND state='new'", (tries, due, now['room']))
            else: self.db.execute("UPDATE outbox SET state='new', tries=?, due=? WHERE n=?", (tries, due, o['n']))
    def sender(self):
        while not self.stop.is_set():
            try:
                jobs = self.due() if time.monotonic() >= self.pause else []
                if jobs: list(self.pool.map(self.send, jobs))
                else: self.stop.wait(1)
            except Exception as e: self.log(f'sender: {type(e).__name__}'); self.stop.wait(5)

    # -- what people write to the bot
    def update(self, u):
        m = u.get('message') or {}; chat = m.get('chat') or {}; text = m.get('text') or ''
        if u.get('callback_query'): return self.pressed(u['callback_query'])
        if chat.get('type') == 'private' and re.match(r'/admin\b', text): return self.show_panel(chat, m.get('from') or {})
        if chat.get('type') == 'private' and text.startswith('/start'):
            self.came(m.get('from') or chat); payload = text[6:].strip(); room = payload[2:] if payload.startswith('r_') and ID.fullmatch(payload[2:]) else None
            panel = self.panel_button(m.get('from') or {}); game = self.button('Xonaga kirish' if room else 'O‘yinga kirish' if panel else 'O‘yinni ochish', room)
            rows = (game or {}).get('inline_keyboard', []) + panel; self.answer('sendMessage', self.message(chat['id'], START_GUEST if room else START, {'inline_keyboard': rows} if rows else None))
        k = u.get('my_chat_member')
        if k and (k.get('chat') or {}).get('type') == 'private': self.allow(k['chat'].get('id'), int((k.get('new_chat_member') or {}).get('status') == 'member'))
    def answer(self, method, params):
        for last in (False, True):
            if not self.wait_turn(): return
            try: return self.tg.call(method, params)
            except Failed as e:
                if e.status != 429 or last: raise
                self.pause = time.monotonic() + max(1, e.wait)                   # everybody waits as long as Telegram asks, then once more
    def aside(self, method, params):
        """For the panel: when Telegram finds it too much, only this is given up. The letters of the others do not wait for it."""
        if self.wait_turn(): return self.tg.call(method, params, 6)
    def came(self, t):
        """Somebody pressed Start: he is known from now on, and the bot may write to him. He gets his answer even when nothing can be written down."""
        if t.get('is_bot') or not isinstance(t.get('id'), int): return
        try:
            with self.lock, Write(self.db):
                his = lambda: self.db.execute('SELECT * FROM users WHERE tg=?', (t['id'],)).fetchone(); u = his()
                if not u: new_person(self.db, self.c, t); u = his()
                back_again(self.db, u); self.db.execute('UPDATE users SET can_write=1 WHERE id=?', (u['id'],)); keep_account(self.db, self.c, u, t); visit(self.db, self.c, u['id'])
        except sqlite3.OperationalError as e: self.tell(f'start not written down: {e}')

    # -- the way to the owner's panel, which is a site of its own (panel.py). Whoever is not in ADMIN_IDS gets no answer at all, as to any other word
    def panel_button(self, who): return [[{'text': 'Admin panel', 'web_app': {'url': self.c.panel_url}}]] if self.c.panel_url and who.get('id') in self.c.admins else []
    def show_panel(self, chat, who):
        if who.get('id') not in self.c.admins: return
        rows = self.panel_button(who); self.aside('sendMessage', self.message(chat['id'], 'Admin panel alohida ochiladi.' if rows else 'Admin panel hali ulanmagan.', {'inline_keyboard': rows} if rows else None))
    def pressed(self, k):
        """The buttons of the panel that used to be in the chat: they lead to the site now."""
        chat = (k.get('message') or {}).get('chat') or {}
        if (k.get('from') or {}).get('id') not in self.c.admins or chat.get('type') != 'private': return
        try: self.show_panel(chat, k['from'])
        finally: self.aside('answerCallbackQuery', {'callback_query_id': k.get('id')})      # or the button keeps turning
    def menu(self):
        """The command /admin in the list of commands, for the owners only. Before an owner has written to the bot Telegram does not know the chat: next time."""
        for a in self.c.admins if self.c.panel_url else ():
            try: self.aside('setMyCommands', {'commands': [{'command': 'admin', 'description': 'Admin panel'}], 'scope': {'type': 'chat', 'chat_id': a}})
            except Failed: pass
    def allow(self, tg, on):
        with self.lock, Write(self.db): self.db.execute('UPDATE users SET can_write=? WHERE tg=? AND made>0', (on, tg))
    def accounts(self, most=1000):
        """Of whoever came before names and @usernames were kept, Telegram is asked for them. Of somebody who has never spoken to the bot it tells nothing: his are written down when he comes.
        Gives (how many are known now, seconds until the rest should be asked, None when nobody is left)."""
        if not self.c.admins: return 0, None
        with self.lock: todo = self.db.execute("SELECT id, tg FROM users WHERE tg IS NOT NULL AND tg_name='' AND tg_username='' AND made>0 ORDER BY made DESC").fetchall()
        got = bad = 0; todo = [p for p in todo if p['id'] not in self.asked]
        for p in todo[:most]:
            try: t = self.aside('getChat', {'chat_id': p['tg']})
            except Failed as e:
                if e.status in (400, 403): self.asked.add(p['id']); bad = 0; continue      # it does not know him, or does not tell
                bad += 1
                if e.status < 500 or bad > 2: return got, max(60, e.wait)       # no line, too much, or trouble at Telegram: later
                continue
            if self.stop.is_set(): return got, None
            self.asked.add(p['id']); bad = 0
            if not isinstance(t, dict) or t.get('id') != p['tg']: continue
            with self.lock, Write(self.db):
                u = self.db.execute("SELECT * FROM users WHERE id=? AND tg=? AND tg_name='' AND tg_username='' AND made>0", (p['id'], p['tg'])).fetchone()      # he may have come, or taken himself away, meanwhile
                if u: keep_account(self.db, self.c, u, t); got += 1
        return got, None if all(p['id'] in self.asked for p in todo) else 60
    def remember(self):
        """Until everybody has been asked once. The letters never wait for it."""
        wait = 0
        while not self.stop.is_set():
            try: _, again = self.accounts()
            except Exception as e: self.log(f'accounts: {type(e).__name__}'); again = 60
            if again is None: return
            wait = min(MAX_WAIT, max(again, wait * 2)); self.stop.wait(wait)
    def listener(self):
        offset = 0; wait = 1; self.menu()
        while not self.stop.is_set():
            try:
                for u in self.tg.call('getUpdates', {'offset': offset, 'timeout': 25, 'allowed_updates': ['message', 'my_chat_member', 'callback_query']}, 40):
                    offset = max(offset, u.get('update_id', 0) + 1)
                    try: self.update(u)
                    except Failed as e: self.log(f'answer not sent, status {e.status}')
                    except Exception as e: self.log(f'update skipped: {type(e).__name__}')
                wait = 1
            except Failed as e:
                if e.status in (401, 404): self.tell(NO_KEY); self.stop.set(); return
                self.log(f'getUpdates: status {e.status}' + (' (another copy of the bot is running, or a webhook is set)' if e.status == 409 else '')); self.stop.wait(max(wait, e.wait)); wait = min(60, wait * 2)

    def run(self):
        """Blocks until stop is set."""
        threads = [threading.Thread(target=self.listener, name='listen', daemon=True), threading.Thread(target=self.sender, name='send', daemon=True), threading.Thread(target=self.remember, name='accounts', daemon=True)]
        for t in threads: t.start()
        while not self.stop.wait(1): pass
        threads[1].join(20); self.pool.shutdown(); return self

def only_one(path):
    """Two copies would send everything twice."""
    import fcntl
    os.makedirs(os.path.dirname(os.path.abspath(path)), mode=0o700, exist_ok=True); f = open(path + '.bot.lock', 'w')
    try: fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError: raise SystemExit('bot.py is already running')
    return f

if __name__ == '__main__':
    c = Config()
    if not c.bot_token: raise SystemExit('BOT_TOKEN is empty: the bot has nothing to do. See server/README.md')
    lock = open_or_stop(lambda: only_one(c.db), c.db); bot = open_or_stop(lambda: Bot(c, lambda *a: print(*a, flush=True)), c.db)      # the lock first: a second copy must not touch what the first is sending
    for s in (signal.SIGINT, signal.SIGTERM): signal.signal(s, lambda *_: bot.stop.set())
    print('bot runs' + (f', but without the panel: {c.panel_fault}' if c.panel_fault else ''), flush=True); bot.run()
