#!/usr/bin/env python3
"""The Telegram bot: tells room owners about new letters and answers /start. Python 3.9+, standard library only.

  python3 server/bot.py      (runs beside server.py on the same computer; both use the same database file)

Needs BOT_TOKEN; BOT_USERNAME, BOT_APP and APP_URL make the buttons, ADMIN_IDS and PANEL_URL the one to the owner's panel (panel.py). The token is never printed: every error is reduced to its kind.
"""
import concurrent.futures, hashlib, http.client, json, os, random, re, signal, sqlite3, sys, threading, time
from urllib.parse import urljoin, urlsplit

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from server import Config, Write, open_db, open_or_stop, ID, PICTURE, back_again, day_of, keep_account, new_person, picture_kind, visit, LANGS, REPLY_DAYS

PER_SECOND = 25        # Telegram allows about 30 messages a second in all
MAX_WAIT, MAX_TRIES = 600, 150     # Telegram or our own line may be away for hours: again every ten minutes, for about a day
NO_KEY = 'Telegram does not know this BOT_TOKEN: check server/.env'

class Failed(Exception):
    """status: HTTP status (0 = no answer), wait: seconds Telegram asks for"""
    def __init__(self, status, wait=0, about=''): super().__init__(f'status {status}'); self.status, self.wait, self.about = status, wait, about

def whole(r, most, seconds):
    """What is in an answer: at most so many bytes, within so many seconds however slowly it drips in. Less than was announced is an error, not a picture."""
    end, want, parts, n = time.monotonic() + seconds, r.length, [], 0; stop = most if want is None else min(most, want)
    while n < stop:
        if time.monotonic() > end: raise TimeoutError
        part = r.read1(min(65536, stop - n))
        if not part: break
        parts.append(part); n += len(part)
    if want is not None and n < stop: raise http.client.IncompleteRead(b'')
    if want is not None and n == want: r.close()                                # the line itself stays open for the next question
    return b''.join(parts)

class Telegram:
    """Calls Bot API methods over kept-open connections, one per thread."""
    def __init__(self, base, token): u = urlsplit(base); self.tls, self.host, self.prefix, self.token, self.local = u.scheme == 'https', u.netloc, u.path, token, threading.local()
    def _ask(self, verb, path, body, headers, timeout, most):
        for attempt in (0, 1):
            c = getattr(self.local, 'c', None); fresh = c is None
            try:
                if fresh: c = self.local.c = (http.client.HTTPSConnection if self.tls else http.client.HTTPConnection)(self.host, timeout=timeout)
                if c.sock: c.sock.settimeout(timeout)
                else: c.timeout = timeout
                c.request(verb, self.prefix + path, body, headers); r = c.getresponse(); status, data = r.status, whole(r, most, timeout)
                if not r.isclosed(): self.drop()                               # longer than anything we want: the rest is not waited for
                return status, data
            except (http.client.RemoteDisconnected, BrokenPipeError, ConnectionResetError):
                self.drop()
                if fresh or attempt: raise Failed(0) from None                 # an old connection may simply have been closed: once more
            except (OSError, http.client.HTTPException): self.drop(); raise Failed(0) from None
    def call(self, method, params, timeout=15): return self.upload(method, json.dumps(params).encode(), 'application/json', timeout)
    def upload(self, method, body, kind, timeout=15):
        status, data = self._ask('POST', f'/bot{self.token}/{method}', body, {'Content-Type': kind}, timeout, 4 << 20)
        try: out = json.loads(data)
        except ValueError: out = {}
        if status == 200 and out.get('ok'): return out.get('result')
        raise Failed(status if status != 200 else 500, (out.get('parameters') or {}).get('retry_after', 0), str(out.get('description', ''))[:200])
    def file(self, path, timeout=10):
        """The file itself, None when there is none (any more)."""
        if not re.fullmatch(r'[\w-]+(/[\w-]+)*(\.\w+)?', path or '', re.A): return None
        status, data = self._ask('GET', f'/file/bot{self.token}/{path}', None, {}, timeout, PICTURE + 1)
        if status == 429 or status >= 500: raise Failed(status)
        return data if status == 200 else None
    def drop(self):
        c = getattr(self.local, 'c', None); self.local.c = None
        if c: c.close()

HOSTS = re.compile(r't\.me|([a-z0-9-]+\.)*(telesco\.pe|telegram-cdn\.org|cdn-telegram\.org|telegram\.org)')
def web_picture(url, timeout=8):
    """A picture by the address that Telegram has signed; only from Telegram's own hosts, wherever it leads on to. None: there is none."""
    for _ in range(4):
        try: u = urlsplit(url); port = u.port
        except ValueError: return None
        if u.scheme != 'https' or port not in (None, 443) or not HOSTS.fullmatch(u.hostname or ''): return None
        c = http.client.HTTPSConnection(u.hostname, timeout=timeout)
        try: c.request('GET', (u.path or '/') + ('?' + u.query if u.query else ''), headers={'User-Agent': 'Mozilla/5.0'}); r = c.getresponse(); status, there = r.status, r.getheader('Location'); data = whole(r, PICTURE + 1, timeout) if status == 200 else None
        except (OSError, ValueError, http.client.HTTPException): raise Failed(599) from None
        finally: c.close()
        if status == 429 or status >= 500: raise Failed(599)
        if status not in (301, 302, 303, 307, 308) or not there: return data
        try: url = urljoin(url, there)
        except ValueError: return None

# ---------------------------------------------------------------- words

# Russian: whether a name is a man's or a woman's nobody knows, so nothing is said that would need it ("спрятал" or "спрятала").
WORDS = {
    'uz': {'guest': 'Bir mehmon', 'someone': 'Kimdir', 'letter': '{} xat yashirdi. Topasizmi?', 'letters': '{} ta xat yashirildi. Topasizmi?', 'room': 'Xona: {}', 'answer': 'Mana bu xatingizga javob keldi:', 'answers': '{} javob yozdi:', 'owner': 'Xona egasi',
           'start': 'Do‘stlaringiz xonangizga xat yashiradi.\nSiz qidirib topasiz.', 'visit': 'Do‘stingiz xonasida xat kutyapti.\nUnga aytolmagan gapingizni yozib, yashirib keting.', 'mine': 'Xonamga kirish', 'enter': 'Xonaga kirish', 'open': 'O‘yinni ochish', 'play': 'O‘yinga kirish'},
    'ru': {'guest': 'Гость', 'someone': None, 'letter': 'Для вас спрятали письмо. Найдёте?\nОт кого: {}', 'secret': 'Для вас спрятали анонимное письмо. Найдёте?', 'letters': 'Для вас спрятали письма: {}. Найдёте?', 'room': 'Комната: {}', 'answer': 'Вам ответили на это письмо:', 'answers': '{} отвечает:', 'owner': 'Хозяин комнаты',
           'start': 'Друзья прячут письма в вашей комнате,\nа вы их находите.', 'visit': 'Друг ждёт вашего письма.\nНапишите то, что не решались сказать, и спрячьте в комнате.', 'mine': 'В мою комнату', 'enter': 'Войти в комнату', 'open': 'Открыть игру', 'play': 'Войти в игру'},
    'en': {'guest': 'A guest', 'someone': 'Someone', 'letter': '{} hid a letter for you. Can you find it?', 'letters': 'Friends hid {} letters for you. Can you find them?', 'room': 'Room: {}', 'answer': 'You have a reply to this letter:', 'answers': '{} replied:', 'owner': 'The owner of the room',
           'start': 'Friends hide letters in your room.\nYou find them.', 'visit': 'Your friend is waiting for a letter.\nWrite what you never dared to say and hide it in their room.', 'mine': 'Go to my room', 'enter': 'Enter the room', 'open': 'Open the game', 'play': 'Enter the game'},
}
HOLIDAYS = {'ru': {'yangi-yil': 'Новый год'}, 'en': {'yangi-yil': 'New Year'}}      # by theme (server.py, THEME) without its year; in Uzbek a theme is called what it is called
ASK, NAMES = 'Tilni tanlang\nВыберите язык\nChoose your language', {'uz': 'O‘zbekcha', 'ru': 'Русский', 'en': 'English'}

def words(lang): return WORDS.get(lang) or WORDS['uz']       # who has not chosen yet

def harmless(name, lang='uz'):
    """A guest's name as plain words: nothing that Telegram would turn into a link or a mention."""
    name = re.sub(r'[@/:\\#]+', ' ', name); name = re.sub(r'[.\u2024\u3002\uff0e\uff61](?!\s|$)', ' ', name)
    return re.sub(r'\s+', ' ', name).strip()[:24] or words(lang)['guest']

def letter_text(letters, lang='uz'):
    """letters: (writer's id, his name or None when Telegram does not know him), one per letter; (None, None) for one without a name.
    What strangers call themselves is not pushed into anybody's Telegram."""
    W = words(lang)
    if len(letters) > 1: return W['letters'].format(len(letters))
    (writer, name), = letters; return W['secret'] if writer is None and 'secret' in W else W['letter'].format(W['someone'] if writer is None else harmless(name or '', lang))

def which_room(theme, lang='uz'):
    """For an owner of several rooms: all are called after him, the holiday tells them apart."""
    kind, _, year = theme.rpartition('-'); holiday = HOLIDAYS.get(lang, {}).get(kind); holiday = f'{holiday} {year}' if holiday else theme.replace('-', ' ').capitalize(); return '\n\n' + words(lang)['room'].format(holiday)

def unlinked(text):
    """What somebody wrote, as it is, only that no web address in it can be tapped in a message of the bot."""
    return re.sub(r'(?<=\w)[.\u2024\u3002\uff0e\uff61](?=[^\W\d_]{2})', '. ', text.replace('://', ': //'))

def reply_text(letter, owner, reply, lang='uz'):
    """An answer, with the letter it belongs to. owner: his name, None when Telegram does not know him. -> the text and what in it is a quotation (Telegram counts in UTF-16)"""
    W = words(lang); head = W['answer'] + '\n'; quoted = unlinked(letter if len(letter) <= 200 else letter[:199].rstrip() + '…'); size = lambda s: len(s.encode('utf-16-le')) // 2
    return f"{head}{quoted}\n\n{W['answers'].format(harmless(owner, lang) if owner else W['owner'])}\n{unlinked(reply)}", [{'type': 'blockquote', 'offset': size(head), 'length': size(quoted)}]

class Bot:
    def __init__(self, config, log=print):
        self.c, self.log = config, log; self.tg = Telegram(config.telegram_api, config.bot_token); self.db = open_db(config.db); self.lock = threading.Lock()       # one connection, used by one thread at a time
        self.stop = threading.Event(); self.pause = 0; self.gate = 0; self.gate_lock = threading.Lock(); self.pool = concurrent.futures.ThreadPoolExecutor(8, 'send'); self.told = {}; self.asked = set(); self.late, self.behind, self.worked, self.slow = {}, set(), -1., set()
        with self.lock, Write(self.db):                                      # stopped in the middle of sending last time: those letters are told again
            self.db.execute("UPDATE letters SET told=0 WHERE opened IS NULL AND EXISTS(SELECT 1 FROM outbox o WHERE o.state='sending' AND o.room=letters.room AND letters.at>=o.at AND letters.writer<>o.owner) AND NOT EXISTS(SELECT 1 FROM blocks b WHERE b.room=letters.room AND b.guest=letters.writer AND b.anon=letters.anon)")
            self.db.execute("UPDATE OR IGNORE outbox SET state='new' WHERE state='sending'"); self.db.execute("UPDATE outbox SET state='joined' WHERE state='sending'")       # newer letters already wait: those go with them
            self.db.execute("UPDATE replies SET state='new' WHERE state='sending'")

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
                for o in self.db.execute("SELECT o.*, u.tg, u.can_write, u.lang FROM outbox o JOIN users u ON u.id=o.owner WHERE o.state='new' AND o.due<=? ORDER BY o.due LIMIT ?", (now, limit)).fetchall():
                    letters = self.db.execute('SELECT l.id, l.at, l.writer, l.anon, u.name, u.tg FROM letters l JOIN users u ON u.id=l.writer WHERE l.room=? AND l.told=0 AND l.opened IS NULL ORDER BY l.at', (o['room'],)).fetchall()
                    if not letters or not o['can_write'] or not o['tg']: self.db.execute("UPDATE outbox SET state='dropped' WHERE n=?", (o['n'],)); continue
                    self.db.execute("UPDATE outbox SET state='sending', at=MIN(at, ?) WHERE n=?", (letters[0]['at'], o['n'])); self.db.executemany('UPDATE letters SET told=1 WHERE id=?', [(l['id'],) for l in letters])
                    r = self.db.execute('SELECT theme, (SELECT COUNT(*) FROM rooms x WHERE x.owner=rooms.owner) n FROM rooms WHERE id=?', (o['room'],)).fetchone()
                    jobs.append((dict(o, which=which_room(r['theme'], o['lang']) if r['n'] > 1 else ''), [l['id'] for l in letters], [(None, None) if l['anon'] else (l['writer'], l['name'] if l['tg'] else None) for l in letters]))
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
        def refused(): self.db.execute("UPDATE outbox SET state='refused' WHERE n=?", (o['n'],)); self.untold(ids)
        self.push(o['owner'], o['tries'], lambda: self.message(o['tg'], letter_text(letters, o['lang']) + o['which'], self.button(words(o['lang'])['mine'], o['room']), self.quiet()), lambda delay, count=True: self.again(o, ids, delay, count), refused,
                  lambda: self.db.execute("UPDATE outbox SET state='sent', due=? WHERE n=?", (time.time(), o['n'])))      # server.py reckons the next one from here
    def note(self, f):
        """Writes down what came of a message. When something else holds the database it is tried again: otherwise the message would wait for the bot's next start, or go twice."""
        for left in range(9, -1, -1):
            try:
                with self.lock, Write(self.db): return f()
            except sqlite3.OperationalError:
                if not left or self.stop.wait(1): raise
    def push(self, user, tries, make, again, refused, sent):
        """Sends what make() gives (None: not wanted any more). Then again(delay, count), or inside Write refused() or sent()."""
        if not self.wait_turn(): return again(0, count=False)
        params = make()
        if not params: return
        try: self.tg.call('sendMessage', params)
        except Failed as e:
            if e.status == 429: self.pause = time.monotonic() + max(1, e.wait); return again(max(1, e.wait) + random.random(), count=False)
            if e.status == 0 or e.status >= 500: return again(min(MAX_WAIT, 5 * 2 ** tries) * (.8 + .4 * random.random()))
            if e.status in (401, 404): again(0, count=False); self.tell(NO_KEY); self.stop.set(); return       # the key was changed: everything waits for the new one
            if e.status != 403 and not re.search('chat not found|user is deactivated|PEER_ID_INVALID', e.about, re.I):      # not his doing (our button, our text): he keeps his setting and gets the message once it is put right
                self.tell(f'message refused, status {e.status}: ' + re.sub(r"'[^']*'|\S*[/=]\S*", '...', e.about)); return again(MAX_WAIT)       # without addresses: they hold the room's id
            def gone():                                                         # the person stopped the bot, or there is no such chat. Never knock again
                refused(); self.db.execute('UPDATE users SET can_write=0 WHERE id=?', (user,)); self.db.execute("UPDATE outbox SET state='dropped' WHERE owner=? AND state='new'", (user,))
            self.note(gone); self.tell(f'message refused, status {e.status}'); return
        self.note(sent)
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
    # -- answers -> messages
    def replies(self, limit=PER_SECOND):
        """Takes the answers whose time has come. Who has not allowed the bot to write to him gets his as soon as he does, within REPLY_DAYS. He is not blocked from an answer: the owner has written it to him, and nobody learns of a silence."""
        now = time.time(); ripe = (now, int((now - REPLY_DAYS * 86400) * 1000), limit)
        which = "FROM replies p JOIN letters l ON l.id=p.letter JOIN users w ON w.id=l.writer JOIN rooms r ON r.id=l.room JOIN users o ON o.id=r.owner WHERE p.state='new' AND p.due<=? AND p.at>? AND w.can_write=1 AND w.tg IS NOT NULL ORDER BY p.due LIMIT ?"
        with self.lock:
            if not self.db.execute('SELECT 1 ' + which, ripe).fetchone(): return []
            with Write(self.db):
                jobs = [dict(p) for p in self.db.execute('SELECT p.letter, p.text, p.tries, l.text words, l.writer, w.tg, w.lang, CASE WHEN o.tg IS NULL THEN NULL ELSE o.name END owner ' + which, ripe)]
                self.db.executemany("UPDATE replies SET state='sending' WHERE letter=?", [(p['letter'],) for p in jobs])
        return jobs
    def send_reply(self, p):
        def make():
            with self.lock: l = self.db.execute('SELECT l.room, l.at>r.linked AND NOT EXISTS(SELECT 1 FROM blocks b WHERE b.room=l.room AND b.guest=l.writer) may FROM letters l JOIN rooms r ON r.id=l.room JOIN replies p ON p.letter=l.id WHERE l.id=?', (p['letter'],)).fetchone()
            if not l: return None                                               # deleted meanwhile, with its letter
            W = words(p['lang']); text, marks = reply_text(p['words'], p['owner'], p['text'], p['lang']); return {**self.message(p['tg'], text, self.button(W['enter'], l['room']) if l['may'] else self.button(W['open']), self.quiet()), 'entities': marks}      # who wrote before the link was changed does not learn the new one
        state = lambda state, tries, due: self.db.execute('UPDATE replies SET state=?, tries=?, due=? WHERE letter=?', (state, tries, due, p['letter']))
        def again(delay, count=True):
            tries = p['tries'] + count
            self.note(lambda: state('failed' if tries >= MAX_TRIES else 'new', tries, time.time() + delay))
            if tries >= MAX_TRIES: self.tell('message given up')
        self.push(p['writer'], p['tries'], make, again, lambda: state('new', p['tries'], time.time()), lambda: state('sent', p['tries'], time.time()))      # refused: it waits until he lets the bot write again
    def sender(self):
        while not self.stop.is_set():
            try:
                some = False
                for take, send in (self.due, self.send), (self.replies, self.send_reply):       # one after the other: what one has taken is sent before the other is asked
                    jobs = take() if time.monotonic() >= self.pause else []
                    if jobs: some = True; list(self.pool.map(send, jobs))
                if not some: self.stop.wait(1)
            except Exception as e: self.log(f'sender: {type(e).__name__}'); self.stop.wait(5)

    # -- what people write to the bot
    def update(self, u):
        m = u.get('message') or {}; chat = m.get('chat') or {}; text = m.get('text') or ''
        if u.get('callback_query'): return self.pressed(u['callback_query'])
        if chat.get('type') == 'private' and re.match(r'/admin\b', text): return self.show_panel(chat, m.get('from') or {})
        if chat.get('type') == 'private' and text.startswith('/start'):
            who = m.get('from') or chat; payload = text[6:].strip(); room = payload[2:] if payload.startswith('r_') and ID.fullmatch(payload[2:]) else None
            lang = self.came(who); self.answer('sendMessage', self.message(chat['id'], *self.welcome(who, lang, room)) if lang else self.which_lang(chat['id'], room))
        elif chat.get('type') == 'private' and re.match(r'/(til|lang|language)\b', text): self.answer('sendMessage', self.which_lang(chat['id']))
        k = u.get('my_chat_member')
        if k and (k.get('chat') or {}).get('type') == 'private': self.allow(k['chat'].get('id'), int((k.get('new_chat_member') or {}).get('status') == 'member'))
    def welcome(self, who, lang, room=None):
        """What Start says, in his language: the words and the buttons under them."""
        W = words(lang); panel = self.panel_button(who); game = self.button(W['enter' if room else 'play' if panel else 'open'], room); rows = (game or {}).get('inline_keyboard', []) + panel
        return W['visit' if room else 'start'], {'inline_keyboard': rows} if rows else None
    def which_lang(self, chat, room=None):
        """The question in all three languages. Into whose room he was going stays in the buttons."""
        return self.message(chat, ASK, {'inline_keyboard': [[{'text': NAMES[l], 'callback_data': f'l:{l}' + (f':{room}' if room and len(room) < 60 else '')}] for l in LANGS]})      # Telegram takes 64 bytes at most; ours have 22 letters
    def chosen(self, k, chat, lang, room):
        """He has pressed a language: the question turns into the welcome."""
        try:
            self.came(k['from'], lang); text, markup = self.welcome(k['from'], lang, room); there = (k.get('message') or {}).get('message_id')
            try: self.answer('editMessageText', {**self.message(chat, text, markup), 'message_id': there})
            except Failed as e:
                if e.status != 400: raise
                if 'not modified' not in e.about: self.answer('sendMessage', self.message(chat, text, markup))      # the question is too old to be changed, or gone
        finally: self.answer('answerCallbackQuery', {'callback_query_id': k.get('id')})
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
    def came(self, t, lang=None):
        """Somebody pressed Start, or a language: he is known from now on, and the bot may write to him. He gets his answer even when nothing can be written down. -> his language, '' when he has not chosen"""
        if t.get('is_bot') or not isinstance(t.get('id'), int): return lang or ''
        try:
            with self.lock, Write(self.db):
                his = lambda: self.db.execute('SELECT * FROM users WHERE tg=?', (t['id'],)).fetchone(); u = his()
                if not u: new_person(self.db, self.c, t); u = his()
                back_again(self.db, u); self.db.execute('UPDATE users SET can_write=1 WHERE id=?', (u['id'],)); keep_account(self.db, self.c, u, t); visit(self.db, self.c, u['id'])
                self.db.execute('UPDATE faces SET due=0 WHERE user=? AND data IS NULL', (u['id'],))      # now Telegram may show us his picture
                if lang: self.db.execute('UPDATE users SET lang=? WHERE id=?', (lang, u['id']))
                return lang or his()['lang']
        except sqlite3.OperationalError as e: self.tell(f'start not written down: {e}'); return lang or ''

    # -- the way to the owner's panel, which is a site of its own (panel.py). Whoever is not in ADMIN_IDS gets no answer at all, as to any other word
    def panel_button(self, who): return [[{'text': 'Admin panel', 'web_app': {'url': self.c.panel_url}}]] if self.c.panel_url and who.get('id') in self.c.admins else []
    def show_panel(self, chat, who):
        if who.get('id') not in self.c.admins: return
        rows = self.panel_button(who); self.aside('sendMessage', self.message(chat['id'], 'Admin panel alohida ochiladi.' if rows else 'Admin panel hali ulanmagan.', {'inline_keyboard': rows} if rows else None))
    def pressed(self, k):
        """A language; or a button of the panel that used to be in the chat: it leads to the site now."""
        chat = (k.get('message') or {}).get('chat') or {}; m = re.fullmatch(r'l:(uz|ru|en)(?::([\w-]{6,60}))?', k.get('data') or '')
        if m and chat.get('type') == 'private' and (k.get('from') or {}).get('id') == chat.get('id'): return self.chosen(k, chat['id'], *m.groups())
        if (k.get('from') or {}).get('id') not in self.c.admins or chat.get('type') != 'private': return
        try: self.show_panel(chat, k['from'])
        finally: self.aside('answerCallbackQuery', {'callback_query_id': k.get('id')})      # or the button keeps turning
    def menu(self):
        """The command /admin in the list of commands, for the owners only. Before an owner has written to the bot Telegram does not know the chat: next time."""
        for a in self.c.admins if self.c.panel_url else ():
            try: self.aside('setMyCommands', {'commands': [{'command': 'admin', 'description': 'Admin panel'}, {'command': 'til', 'description': 'Tilni o‘zgartirish'}], 'scope': {'type': 'chat', 'chat_id': a}})
            except Failed: pass
    def allow(self, tg, on):
        with self.lock, Write(self.db): self.db.execute('UPDATE users SET can_write=? WHERE tg=? AND made>0', (on, tg))
    def accounts(self, most=1000):
        """Of whoever came before names and @usernames were kept, Telegram is asked for them. Of somebody who has never spoken to the bot it tells nothing: his are written down when he comes.
        Gives (how many are known now, seconds until the rest should be asked, None when nobody is left)."""
        if not self.c.admins: return 0, None
        with self.lock: todo = self.db.execute("SELECT id, tg FROM users WHERE tg IS NOT NULL AND tg_name='' AND tg_username='' AND made>0 ORDER BY id").fetchall()
        got = bad = 0; todo = sorted((p for p in todo if p['id'] not in self.asked), key=lambda p: p['id'] in self.slow)       # with whom it did not work, last
        for p in todo[:most]:
            try: t = self.aside('getChat', {'chat_id': p['tg']})
            except Failed as e:
                if e.status in (400, 403): self.asked.add(p['id']); bad = 0; continue      # it does not know him, or does not tell
                bad += 1; self.slow.add(p['id'])
                if 0 < e.status < 500 or bad > 2: return got, max(60, e.wait)   # too much, no line, or trouble at Telegram: later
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
    def picture(self, tg, url):
        """His present profile picture, small; None when he has none or does not show it. First the way of the bot, which knows only who has spoken to it, then the address from the game's page."""
        def told(ask):
            try: return ask()
            except Failed as e:
                if e.status not in (400, 403): raise
        sizes = (((told(lambda: self.aside('getUserProfilePhotos', {'user_id': tg, 'limit': 1})) or {}).get('photos')) or [[]])[0]; data = None
        if sizes: best = min(sizes, key=lambda s: (s.get('width', 0) < 160, abs(s.get('width', 0) - 160))); f = told(lambda: self.aside('getFile', {'file_id': best.get('file_id')})) or {}; data = self.tg.file(f.get('file_path'))
        if not data and url: data = web_picture(url)
        if not data and sizes: raise Failed(500)                                # he has one and it was not given: the old one stays, later again
        return data if data and len(data) <= PICTURE and picture_kind(data) else None
    def faces(self, most=200):
        """For the panel: whoever is new gets his picture at once, everybody's is looked at again after a week, a missing one after a day. Only the day is written down, and within a day
        it does not go by who came first: the panel shows each picture as soon as it is there. With one person it may not work: the others do not wait for him, he is tried again a little later,
        after five times tomorrow, if it has worked with somebody else since. Three in a row: it is not them. Gives the seconds to wait then, otherwise 0."""
        if not self.c.admins: return 0
        today = day_of(self.c); failed = []
        def later():
            for i in failed:
                n, _, since = self.late.get(i, (0, 0, time.monotonic())); n += 1; self.late[i] = (n, time.monotonic() + 60 * 2 ** min(n, 4), since)
                if n >= 5 and self.worked > since:
                    del self.late[i]
                    with self.lock, Write(self.db): self.keep_face(i, today + 1)
            failed.clear()
        with self.lock: todo = self.db.execute('SELECT u.id, u.tg FROM users u LEFT JOIN faces f ON f.user=u.id WHERE u.tg IS NOT NULL AND u.made>0 AND COALESCE(f.due, 0)<=? ORDER BY f.user IS NOT NULL, (u.made / 1000 + ?) / 86400 DESC, u.id LIMIT ?', (today, int(self.c.utc_offset * 3600), most)).fetchall()
        for p in sorted(todo, key=lambda p: p['id'] in self.behind):
            if self.late.get(p['id'], (0, 0))[1] > time.monotonic(): continue
            now = lambda: self.db.execute('SELECT tg_photo, can_write FROM users WHERE id=? AND tg=? AND made>0', (p['id'], p['tg'])).fetchone()
            with self.lock: him = now()
            if not him: continue
            try: data = self.picture(p['tg'], him['tg_photo'])
            except Exception as e:
                if isinstance(e, Failed) and e.status in (401, 404, 429): return max(60, e.wait)       # too much, or another key
                if not isinstance(e, Failed): self.tell(f'faces: {type(e).__name__}')
                failed.append(p['id'])
                if len(failed) > 2: self.behind.update(failed); later(); return 60       # next time the others come first
                continue
            if self.stop.is_set(): return 0
            self.worked = time.monotonic(); later(); self.late.pop(p['id'], None); self.behind.discard(p['id'])
            with self.lock, Write(self.db):
                if now() == him: self.keep_face(p['id'], today + (7 if data else 1), data, True)       # otherwise he has gone, or come with something new meanwhile: next time
        later(); return 0
    def keep_face(self, user, due, data=None, known=False):
        """known: this is his picture now, or he has none. Otherwise only the day of the next try changes. Call inside Write."""
        mark = hashlib.sha256(data).hexdigest()[:12] if data else ''
        if self.db.execute('SELECT 1 FROM users WHERE id=? AND made>0', (user,)).fetchone(): self.db.execute('INSERT INTO faces(user, due, mark, data) VALUES(?,?,?,?) ON CONFLICT(user) DO UPDATE SET due=excluded.due' + ', mark=excluded.mark, data=excluded.data' * known, (user, due, mark, data))
    def painter(self):
        wait = 0
        while not self.stop.is_set():
            try: again = self.faces()
            except Exception as e: self.log(f'faces: {type(e).__name__}'); again = 60
            wait = min(MAX_WAIT, max(again, wait * 2)) if again else 0; self.stop.wait(wait or 15)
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
        threads = [threading.Thread(target=self.listener, name='listen', daemon=True), threading.Thread(target=self.sender, name='send', daemon=True), threading.Thread(target=self.remember, name='accounts', daemon=True), threading.Thread(target=self.painter, name='faces', daemon=True)]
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
