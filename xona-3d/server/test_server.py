#!/usr/bin/env python3
"""Tests of the server and the bot with a temporary database, free ports and a made-up Telegram. Nothing leaves this computer.

  python3 server/test_server.py            all tests
  python3 server/test_server.py --load     1000 waiting browsers + writing guests for half a minute: memory and delays
"""
import math, asyncio, base64, collections, concurrent.futures, contextlib, gzip, hashlib, hmac, http.client, http.server, io, json, os, re, shutil, signal, socket, sqlite3, subprocess, sys, tempfile, threading, time, unittest
from urllib.parse import urlencode

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import panel, server, bot

TOKEN = '100200300:made-up-token-for-tests-only'
def secret(name): return base64.urlsafe_b64encode(hashlib.sha256(b'test ' + name.encode()).digest()).decode().rstrip('=')
def init_data(uid, name='Ali', token=TOKEN, age=0, **more):
    f = {'query_id': 'AAE', 'user': json.dumps({'id': uid, 'first_name': name, **more}), 'auth_date': str(int(time.time() - age)), 'signature': 'abc_-'}
    key = hmac.new(b'WebAppData', token.encode(), hashlib.sha256).digest()
    f['hash'] = hmac.new(key, '\n'.join(f'{k}={v}' for k, v in sorted(f.items())).encode(), hashlib.sha256).hexdigest(); return urlencode(f)

class Running:
    """The real server in a thread of its own."""
    def __init__(self, **env):
        self.dir = tempfile.TemporaryDirectory(prefix='xona-test-'); web = os.path.join(self.dir.name, 'web'); os.makedirs(os.path.join(web, 'data')); os.makedirs(os.path.join(web, 'test'))
        for name, data in {'index.html': b'<!doctype html><title>x</title>' + b'<p>salom</p>' * 100, 'data/a.glb': b'glTF' + b'\0' * 5000, 'data/m.json': b'{"a":1}', 'a.js': b'export const a = 1;\n' * 100, 'p.webp': b'RIFF' + os.urandom(900),
                           's.mp3': bytes(range(256)) * 8, '.hidden.json': b'{}', 'server.py': b'secret', 'test/t.html': b'test', '../outside.json': b'{"secret":1}'}.items():
            with open(os.path.join(web, name), 'wb') as f: f.write(data)
        os.symlink(os.path.join(self.dir.name, 'outside.json'), os.path.join(web, 'link.json'))
        self.config = server.Config({'PORT': '0', 'DB_PATH': os.path.join(self.dir.name, 'data', 'rooms.db'), 'WEB_DIR': web, 'BOT_TOKEN': TOKEN, 'BOT_USERNAME': 'xona_test_bot', 'JOIN_SECONDS': '0', 'PACE_SECONDS': '0', 'IP_RATE': '0', 'IP_ROOM_LETTERS_HOUR': '0', 'ROOM_LETTERS_HOUR': '0', 'IP_PEOPLE_HOUR': '0', **env})
        self.config.port = int(env.get('PORT', '0')); self.config.user_rate, self.config.user_burst = 1000., 1000.; self.err = io.StringIO()
    def __enter__(self):
        ready = threading.Event(); self.loop = asyncio.new_event_loop()
        async def go(): self.app = server.App(self.config); await self.app.start(); self.port = self.app.port; ready.set()
        def run(): asyncio.set_event_loop(self.loop); self.loop.create_task(go()); self.loop.run_forever()
        self.thread = threading.Thread(target=run, daemon=True); self.thread.start(); assert ready.wait(10); return self
    def __exit__(self, *_):
        asyncio.run_coroutine_threadsafe(self.app.stop(), self.loop).result(10); self.loop.call_soon_threadsafe(self.loop.stop); self.thread.join(5); self.loop.close(); self.dir.cleanup()
    def raw(self, method, path, body=None, headers=None):
        c = http.client.HTTPConnection('127.0.0.1', self.port, timeout=30); c.request(method, path, body, headers or {}); r = c.getresponse(); d = r.read(); c.close(); return r.status, dict((k.lower(), v) for k, v in r.getheaders()), d
    def api(self, who, method, path, body=None, ip='10.0.0.1'):
        h = {'X-Guest': secret(who)} if isinstance(who, str) else {'Authorization': 'tma ' + who['tg']} if who else {}; h['X-Forwarded-For'] = ip      # counts only with TRUST_PROXY=1
        s, _, d = self.raw(method, '/api/' + path, None if body is None else json.dumps(body).encode(), h); return s, json.loads(d)
    def person(self, who, name=None, room=False):
        s, me = self.api(who, 'POST', 'me', {'name': name or who, 'avatar': {'kind': 'bobo', 'coat': '#c22222', 'n': 2}}); assert s == 200, me
        if room: s, r = self.api(who, 'POST', 'rooms', {'title': 'Xona', 'note': 'Salom'}); assert s == 200, r; return r['id']
        return me
    def leave(self, who, room, text='Salom!', ip='10.0.0.1', **more): return self.api(who, 'POST', f'rooms/{room}/letters', {'pos': [10, 5, -20], 'normal': [0, 2, 0], 'color': 'qizil', 'sign': 'D.', 'text': text, 'open': False, **more}, ip)
    def sql(self, q, *a): return self.app.store.db.execute(q, a).fetchall()
def admin_day(d): return time.strftime('%Y-%m-%d', time.gmtime(d * 86400))
def tg(uid, name='Ali', **more): return {'tg': init_data(uid, name, **more)}

class Rules(unittest.TestCase):
    @classmethod
    def setUpClass(cls): cls.s = Running(); cls.s.__enter__()
    @classmethod
    def tearDownClass(cls): cls.s.__exit__()

    def test_me_and_room(self):
        s = self.s; st, me = s.api('egasi1', 'GET', 'me'); self.assertEqual((st, me['name'], me['avatar'], me['roomId'], me['telegram']), (200, '', None, None, False))
        self.assertIsNone(s.app.store.db.execute('SELECT 1 FROM users WHERE id=?', (me['id'],)).fetchone())        # a visit leaves nothing behind
        room = s.person('egasi1', room=True); st, again = s.api('egasi1', 'GET', 'me'); self.assertEqual((again['id'], again['roomId'], again['avatar']['kind']), (me['id'], room, 'bobo'))
        self.assertGreaterEqual(len(room), 22); self.assertRegex('r_' + room, r'^[A-Za-z0-9_-]{1,64}$')
        st, r = s.api('egasi1', 'POST', 'rooms', {'title': 'Yangi', 'note': 'x'}); self.assertEqual((r['id'], r['title'], r['mine'], r['theme']), (room, 'Yangi', True, 'yangi-yil-2027'))       # one room each
        self.assertEqual(s.api(None, 'GET', 'me'), (401, {'error': 'who'})); self.assertEqual(s.api('egasi1', 'GET', 'rooms/AAAAAAAAAAAAAAAAAAAAAA')[0], 404)

    def test_who_reads_what(self):
        s = self.s; room = s.person('egasi2', room=True); s.person('mehmon2'); s.person('begona2'); path = f'rooms/{room}'
        st, l = s.leave('mehmon2', room, 'Maxfiy gap'); self.assertEqual((st, l['text'], l['mine'], l['normal']), (200, 'Maxfiy gap', True, [0, 1, 0]))
        st, o = s.leave('mehmon2', room, 'Ochiq gap', open=True)
        seen = s.api('egasi2', 'GET', path)[1]; self.assertEqual((seen['hidden'], len(seen['letters']), seen['guests'][0]['name']), (2, 2, 'mehmon2')); self.assertNotIn('gap', json.dumps(seen)); self.assertNotIn('sign', seen['letters'][0]); self.assertEqual(seen['letters'][0]['pos'], [10, 5, -20])
        other = s.api('begona2', 'GET', path)[1]; self.assertEqual((other['hidden'], other['letters'], other['mine']), (2, [], False)); self.assertNotIn('"id"', json.dumps(other['owner']))
        self.assertEqual(s.api('begona2', 'POST', f"{path}/letters/{l['id']}/open"), (404, {'error': 'no_letter'})); self.assertEqual(s.api('begona2', 'POST', f"{path}/letters/{o['id']}/open")[0], 404)
        self.assertEqual({x['text'] for x in s.api('mehmon2', 'GET', path)[1]['letters']}, {'Maxfiy gap', 'Ochiq gap'})      # the writer keeps his own
        self.assertEqual(s.api('mehmon2', 'POST', f"{path}/letters/{l['id']}/open")[1]['opened'], False)                     # reading his own does not "find" it
        for x in (l, o): st, got = s.api('egasi2', 'POST', f"{path}/letters/{x['id']}/open"); self.assertEqual((got['text'], got['opened'], got['sign']), (x['text'], True, 'D.'))
        other = s.api('begona2', 'GET', path)[1]; self.assertEqual([x['text'] for x in other['letters']], ['Ochiq gap']); self.assertEqual(other['hidden'], 0)
        self.assertEqual(s.api('begona2', 'DELETE', f"{path}/letters/{o['id']}"), (403, {'error': 'not_owner'})); self.assertEqual(s.api('mehmon2', 'DELETE', f"{path}/letters/{l['id']}")[0], 403)
        room2 = s.person('egasi2b', room=True); self.assertEqual(s.api('egasi2b', 'POST', f"rooms/{room2}/letters/{l['id']}/open")[0], 404); self.assertEqual(s.api('egasi2b', 'DELETE', f"rooms/{room2}/letters/{l['id']}")[0], 404)       # a stranger's letter through one's own room
        self.assertEqual(s.api('egasi2', 'DELETE', f"{path}/letters/{o['id']}")[0], 200); self.assertEqual(s.api('begona2', 'GET', path)[1]['letters'], [])

    def test_limits(self):
        s = self.s; room = s.person('egasi3', room=True); s.person('mehmon3')
        for text, code in (('x' * 301, 'text_long'), ('', 'text_empty'), (' \u200b\u2800\n', 'text_empty'), (5, 'bad_request'), ('x' * 9000, None)):
            st, e = s.leave('mehmon3', room, text); self.assertIn(st, (400, 413)); self.assertEqual(e['error'], code or 'too_big')
        self.assertEqual(s.leave('mehmon3', room, 'Bir' * 100)[0], 200); self.assertEqual(s.leave('mehmon3', room, sign='x' * 25)[1]['error'], 'sign_long')
        self.assertEqual(s.api('mehmon3', 'POST', 'me', {'name': 'x' * 25})[1]['error'], 'name_long'); self.assertEqual(s.api('mehmon3', 'POST', 'me', {'name': ' '})[1]['error'], 'name_empty'); self.assertEqual(s.api('egasi3', 'POST', 'rooms', {'note': 'x' * 61})[1]['error'], 'note_long')
        for pos in ([1, 2], [1, 2, 9999], [1, -50, 1], ['1', 2, 3], [], '', False, [True, 1, 1], {'x': 1}): self.assertEqual(s.leave('mehmon3', room, pos=pos)[1].get('error'), 'bad_place', pos)
        for word in ('NaN', 'Infinity', '-Infinity', '1e999', '9' * 400):
            st, _, d = s.raw('POST', f'/api/rooms/{room}/letters', ('{"text":"a","normal":[0,1,0],"pos":[1,1,%s]}' % word).encode(), {'X-Guest': secret('mehmon3')}); self.assertEqual((st, json.loads(d)['error']), (400, 'bad_place'), word)
        self.assertEqual(s.leave('mehmon3', room, normal=[0, 0, 0])[1]['error'], 'bad_place')
        for avatar in ({'a': {'b': 1}}, {'<b>': '1'}, {'a': '<script>'}, {str(i): 1 for i in range(30)}, [1]): self.assertEqual(s.api('mehmon3', 'POST', 'me', {'name': 'M', 'avatar': avatar})[1].get('error'), 'bad_avatar')
        for _ in range(9): self.assertEqual(s.leave('mehmon3', room)[0], 200)
        self.assertEqual(s.leave('mehmon3', room), (409, {'error': 'guest_full'}))
        for i in range(2): r = s.person(f'egasi3{i}', room=True); got = [s.leave('mehmon3', r) for _ in range(10)]
        self.assertEqual(got[-1][1]['error'], 'guest_full' if got[-1][0] == 409 else 'too_many_letters'); r = s.person('egasi3z', room=True); st, e = s.leave('mehmon3', r); self.assertEqual((st, e['error']), (429, 'too_many_letters'))       # 20 an hour in all rooms
        with server.Write(s.app.store.db) as db: db.executemany("INSERT INTO letters SELECT ?||'000000',?,writer,?,pos,normal,color,sign,text,open,1,NULL,0,0,0 FROM letters LIMIT 1", [(f'f{i}', r, f'c{i}aaaa') for i in range(200)])
        s.person('mehmon3b'); self.assertEqual(s.leave('mehmon3b', r), (409, {'error': 'room_full'})); full = lambda who: s.api(who, 'GET', f'rooms/{r}')[1]['full']; self.assertEqual((full('mehmon3b'), full('egasi3z')), (True, True))      # he reads it before he writes, and the owner hears of it
        with server.Write(s.app.store.db) as db: db.execute('UPDATE letters SET opened=2 WHERE room=? AND id IN (SELECT id FROM letters WHERE room=? LIMIT 5)', (r, r))
        self.assertEqual(full('mehmon3b'), False); self.assertEqual(s.leave('mehmon3b', r)[0], 200)                    # what is found makes place for new ones
        with server.Write(s.app.store.db) as db: db.execute('UPDATE letters SET opened=2 WHERE room=?', (r,)); db.executemany("INSERT INTO letters SELECT ?||'000000',?,writer,?,pos,normal,color,sign,text,open,1,2,0,0,0 FROM letters LIMIT 1", [(f'g{i}', r, f'd{i}aaaa') for i in range(200)])
        self.assertEqual((full('mehmon3b'), s.leave('mehmon3b', r)), (True, (409, {'error': 'room_full'})))               # but not without end: every one of them is drawn

    def test_text_is_cleaned(self):
        s = self.s; room = s.person('egasi4', room=True); st, l = s.leave('mehmon4', room, 'a\u202eb\x00c\x1b[31m\r\n\r\n\r\n\r\nd\ud800e\u2066f\u200b', sign='  A\n\tB\u202e ')
        self.assertEqual((l['text'], l['sign']), ('abc[31m\n\ndef', 'A B')); st, l = s.leave('mehmon4', room, 'z' + '\u0335' * 200); self.assertLessEqual(len(l['text']), 4)
        family = 'o\u2018zbek \U0001F468\u200d\U0001F469\u200d\U0001F467 \u0416\u0451'; self.assertEqual(s.leave('mehmon4', room, family)[1]['text'], family)
        evil = "'); DROP TABLE letters;-- <script>alert(1)</script>"; self.assertEqual(s.leave('mehmon4', room, evil)[1]['text'], evil); self.assertEqual(s.api('mehmon4', 'GET', f'rooms/{room}')[1]['hidden'], 4)

    def test_blocking(self):
        s = self.s; room = s.person('egasi5', room=True); guest = s.person('yomon5')['id']; s.leave('yomon5', room); s.person('begona5')
        self.assertEqual(s.api('begona5', 'POST', f'rooms/{room}/block', {'guestId': guest})[0], 403); self.assertEqual(s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': 'nobody-here'}), (200, {'ok': True})); self.assertEqual(s.sql('SELECT COUNT(*) FROM blocks')[0][0], 0)       # whether there is such a guest is not said
        self.assertEqual(s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': guest}), (200, {'ok': True}))
        self.assertEqual(s.leave('yomon5', room), (403, {'error': 'blocked'})); self.assertEqual(s.api('yomon5', 'GET', f'rooms/{room}'), (403, {'error': 'blocked'}))
        r = s.api('egasi5', 'GET', f'rooms/{room}')[1]; self.assertEqual((r['guests'], len(r['letters'])), ([], 1)); s.api('egasi5', 'POST', f'rooms/{room}/unblock', {'guestId': guest}); self.assertEqual(s.leave('yomon5', room)[0], 200)
        s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': guest, 'removeLetters': True}); self.assertEqual(s.api('egasi5', 'GET', f'rooms/{room}')[1]['letters'], [])

    def test_backup(self):
        s = self.s; room = s.person('egasi7', room=True); s.leave('mehmon7', room); folder = os.path.join(s.dir.name, 'copy')
        for _ in range(2): path = server.backup(s.config, folder)
        with contextlib.closing(sqlite3.connect(path)) as d: self.assertEqual(d.execute('SELECT COUNT(*) FROM letters WHERE room=?', (room,)).fetchone()[0], 1)
        self.assertEqual((len(os.listdir(folder)), os.stat(path).st_mode & 0o777), (1, 0o600))

    def test_the_game_hides_it(self):
        """Without a place the letter lies in one of the places of spots.json: not beside another one, sent twice it stays where it is, and the owner cannot see who has chosen."""
        s = self.s; room = s.person('egasi7', room=True); spots = server.SPOTS[NEW_YEAR]; self.assertGreaterEqual(len(spots), 60)
        for x in spots: self.assertEqual((server.clean_vector(x[:3], server.ROOM_MIN, server.ROOM_MAX), len(x)), (x[:3], 6)); self.assertAlmostEqual(math.hypot(*x[3:]), 1, 2)
        put = lambda who, **more: s.api(who, 'POST', f'rooms/{room}/letters', {'text': 'Salom', **more}, '10.0.7.%d' % (sum(map(ord, who)) % 250))
        st, a = put('m70', cid='abcdef7654321', anon=True); self.assertEqual(st, 200, a); self.assertIn(a['pos'] + a['normal'], spots); b = put('m70', cid='abcdef7654321', anon=True)[1]; self.assertEqual((b['id'], b['pos'], b['again']), (a['id'], a['pos'], True))
        self.assertEqual(put('m70', pos=None)[0], 200); places = []
        for k in range(1, 12): st, l = put(f'm7{k}'); self.assertEqual(st, 200, l); places.append(l['pos'])
        self.assertGreater(min(math.dist(x, y) for i, x in enumerate(places) for y in places[:i]), 1); self.assertEqual(len({tuple(x) for x in places}), 11)
        seen = s.api('egasi7', 'GET', f'rooms/{room}')[1]['letters']; own = s.leave('m79', room)[1]['id']; other = [l for l in s.api('egasi7', 'GET', f'rooms/{room}')[1]['letters'] if l['id'] == own][0]; self.assertEqual({frozenset(l) for l in seen}, {frozenset(other)})
        self.assertEqual(put('m70', text='')[1]['error'], 'text_empty')
    def test_a_name_after_a_letter_without_one(self):
        """A browser that first wrote without a name and then with it: the owner reads the name at once, as of anybody new, and nothing about the first letter."""
        s = self.s; room = s.person('egasi21', room=True); before = s.api('egasi21', 'GET', 'me')[1]['news']
        one = s.leave('mehmon21', room, 'birinchi', anon=True, sign='')[1]; made = s.sql("SELECT made FROM users WHERE id=(SELECT writer FROM letters WHERE id=?)", one['id'])[0][0]; time.sleep(.02)
        self.assertEqual(s.api('mehmon21', 'GET', 'me')[1]['name'], ''); two = s.leave('mehmon21', room, 'ikkinchi', anon=False, sign='Aziz')[1]; self.assertEqual(s.api('mehmon21', 'GET', 'me')[1]['name'], 'Aziz')
        news = s.api('egasi21', 'GET', f'news?since={before}&wait=0')[1]['events']; self.assertEqual([(x['letterId'], x['from'].get('name')) for x in news if x['type'] == 'letter'], [(one['id'], ''), (two['id'], 'Aziz')])
        self.assertGreater(s.sql("SELECT made FROM users WHERE name='Aziz'")[0][0], made)      # the day of the letter without a name stands nowhere
        r = s.api('egasi21', 'GET', f'rooms/{room}')[1]; self.assertEqual([g['name'] for g in r['guests']], ['Aziz']); s.api('egasi21', 'POST', f"rooms/{room}/letters/{one['id']}/open"); r = s.api('egasi21', 'GET', f'rooms/{room}')[1]; self.assertNotIn('Aziz', json.dumps([l for l in r['letters'] if l['id'] == one['id']], ensure_ascii=False))
    def test_a_place_of_its_own(self):
        """No two letters in one place while another is free, however full the room is."""
        s = self.s; spots = server.SPOTS['yangi-yil-2027']; room = s.person('egasi22', room=True); r = s.app.store.db.execute('SELECT * FROM rooms WHERE id=?', (room,)).fetchone(); taken = []
        class Full:
            def execute(self, *a): return [{'pos': json.dumps(p)} for p in taken]
        class Store: db = Full()
        for _ in range(len(spots)): taken.append(server.Store._place(Store(), r)[0])
        self.assertEqual(len({tuple(p) for p in taken}), len(spots)); self.assertIn(server.Store._place(Store(), r)[0], [x[:3] for x in spots])      # and then it goes on

    def test_no_places_in_an_unknown_room(self):
        with Running() as s:
            s.config.theme = NAVROZ; room = s.person('egasi8', room=True); self.assertEqual(s.api('m8', 'POST', f'rooms/{room}/letters', {'text': 'Salom'})[1]['error'], 'bad_place'); self.assertEqual(s.leave('m8', room)[0], 200)

    def test_same_letter_twice(self):
        s = self.s; room = s.person('egasi6', room=True); a = s.leave('mehmon6', room, cid='abcdef123456')[1]; b = s.leave('mehmon6', room, cid='abcdef123456')[1]; self.assertEqual(a['id'], b['id']); self.assertEqual(s.api('egasi6', 'GET', f'rooms/{room}')[1]['hidden'], 1)

    def test_telegram_login(self):
        s = self.s; tg = lambda *a, **k: {'tg': init_data(*a, **k)}
        st, me = s.api(tg(501, 'Zuhra', allows_write_to_pm=True), 'GET', 'me'); self.assertEqual((st, me['name'], me['telegram'], me['canWrite']), (200, 'Zuhra', True, True)); self.assertNotIn('501', me['id']); self.assertEqual(s.api(tg(501), 'GET', 'me')[1]['id'], me['id'])
        good = init_data(502)
        for bad in (init_data(502, token='1:other'), good.replace('502', '503'), good[:-1] + ('0' if good[-1] != '0' else '1'), good + '&x=1', good + '&hash=00', re.sub('&hash=.*', '', good), 'x', '%ff=%ff&hash=' + 'a' * 64, ''): self.assertEqual(s.api({'tg': bad}, 'GET', 'me'), (401, {'error': 'telegram_bad'}), bad[-30:])
        self.assertEqual(s.api(tg(502, age=90000), 'GET', 'me')[1]['error'], 'telegram_old'); self.assertEqual(s.api(tg(502, age=-9000), 'GET', 'me')[1]['error'], 'telegram_old'); self.assertEqual(s.api(tg(-5), 'GET', 'me')[1]['error'], 'telegram_bad'); self.assertEqual(s.api(tg('7'), 'GET', 'me')[1]['error'], 'telegram_bad')
        with self.assertRaises(server.ApiError) as e: server.check_init_data(good, '', 86400)
        self.assertEqual(e.exception.code, 'telegram_off'); self.assertEqual(s.api('brauzer7', 'POST', 'me/write', {'allowed': True})[0], 400)

    def test_news(self):
        s = self.s; room = s.person('egasi8', room=True); since = s.api('egasi8', 'GET', 'me')[1]['news']; got = {}
        t = threading.Thread(target=lambda: got.update(a=s.api('egasi8', 'GET', f'news?since={since}'), at=time.time())); t.start(); time.sleep(.3); l = s.leave('mehmon8', room)[1]; sent = time.time(); t.join(5)
        e = got['a'][1]['events']; self.assertEqual([(x['type'], x['roomId'], x['letterId']) for x in e], [('letter', room, l['id'])]); self.assertLess(got['at'] - sent, .5); self.assertNotIn('Salom', json.dumps(e))
        self.assertEqual(s.api('begona8', 'GET', f'news?since={since}&wait=0')[1]['events'], []); self.assertEqual(s.api('egasi8', 'GET', f"news?since={got['a'][1]['since']}&wait=0")[1]['events'], [])
        before = s.api('mehmon8', 'GET', 'me')[1]['news']; s.api('egasi8', 'POST', f"rooms/{room}/letters/{l['id']}/open"); s.api('egasi8', 'POST', f"rooms/{room}/letters/{l['id']}/open")
        self.assertEqual([x['type'] for x in s.api('mehmon8', 'GET', f'news?since={before}&wait=0')[1]['events']], ['opened'])
        two = s.leave('mehmon8', room, cid='raqam8bbbb')[1]; before = s.api('egasi8', 'GET', 'me')[1]['news']; s.api('mehmon8', 'DELETE', f"rooms/{room}/letters/{two['id']}")      # taken back: the owner's open page counts one less
        self.assertEqual([(x['type'], x['letterId']) for x in s.api('egasi8', 'GET', f'news?since={before}&wait=0')[1]['events']], [('taken', two['id'])])
        c = socket.create_connection(('127.0.0.1', s.port)); c.sendall(f"GET /api/news?since=999999 HTTP/1.1\r\nHost: x\r\nX-Guest: {secret('ketgan8')}\r\n\r\n".encode()); time.sleep(.3); n = len(s.app.waiting); c.close(); time.sleep(.3); self.assertEqual((n, len(s.app.waiting)), (1, 0))        # who leaves is forgotten at once

    def test_broken_requests(self):
        s = self.s; h = {'X-Guest': secret('buzuq9')}
        for body in (b'{', b'[]', b'"x"', b'\xff\xfe', b'', b'[' * 8000): self.assertEqual((lambda r: (r[0], json.loads(r[2])['error']))(s.raw('POST', '/api/me', body, h)), (400, 'bad_json'), body[:5])
        self.assertEqual(s.raw('POST', '/api/me', b'x' * 9000, h)[0], 413); self.assertEqual(s.raw('PUT', '/api/me', b'{}', h)[0], 405); self.assertEqual(s.raw('GET', '/api/nothing', None, h)[0], 404); self.assertEqual(s.raw('GET', '/api/me', None, {'X-Guest': 'short'})[0], 401)
        def raw(data):
            with contextlib.closing(socket.create_connection(('127.0.0.1', s.port), 5)) as c: c.sendall(data); c.settimeout(5); return c.recv(400)[:12]
        self.assertEqual(raw(b'hello\r\n\r\n'), b'HTTP/1.1 400'); self.assertEqual(raw(b'GET / HTTP/1.1\r\nA: ' + b'x' * 40000 + b'\r\n\r\n'), b'HTTP/1.1 431')
        self.assertEqual(raw(b'POST /api/me HTTP/1.1\r\nTransfer-Encoding: chunked\r\nContent-Length: 4\r\n\r\n'), b'HTTP/1.1 411'); self.assertEqual(raw(b'POST /api/me HTTP/1.1\r\nContent-Length: 1\r\nContent-Length: 2\r\n\r\n'), b'HTTP/1.1 400'); self.assertEqual(raw(b'POST /api/me HTTP/1.1\r\nContent-Length: -1\r\n\r\n'), b'HTTP/1.1 400')

    def test_files(self):
        s = self.s
        for path, kind in (('/', 'text/html; charset=utf-8'), ('/index.html?room=abc', 'text/html; charset=utf-8'), ('/a.js', 'text/javascript; charset=utf-8'), ('/data/a.glb', 'model/gltf-binary'), ('/p.webp', 'image/webp'), ('/data/m.json', 'application/json')):
            st, h, d = s.raw('GET', path); self.assertEqual((st, h['content-type'], h['x-content-type-options']), (200, kind, 'nosniff'), path); self.assertNotIn('content-encoding', h)
        for path in ('/../outside.json', '/..%2foutside.json', '/%2e%2e/outside.json', '/data/../../outside.json', '/data/%2e%2e%2f%2e%2e%2foutside.json', '//etc/passwd', '/..\\outside.json', '/link.json', '/.hidden.json', '/server.py', '/data/', '/data', '/none.js', '/a.js%00.html', '/%ff'):
            c = http.client.HTTPConnection('127.0.0.1', s.port, timeout=5); c.putrequest('GET', path, skip_host=False); c.endheaders(); r = c.getresponse(); d = r.read(); c.close(); self.assertEqual(r.status, 404, path); self.assertNotIn(b'secret', d)
        st, h, d = s.raw('GET', '/a.js', None, {'Accept-Encoding': 'gzip, br'}); self.assertEqual((h['content-encoding'], gzip.decompress(d)[:6]), ('gzip', b'export')); self.assertLess(len(d), 200); st, h2, d = s.raw('GET', '/a.js', None, {'If-None-Match': h['etag']}); self.assertEqual((st, d), (304, b''))
        st, h, d = s.raw('GET', '/p.webp', None, {'Accept-Encoding': 'gzip'}); self.assertNotIn('content-encoding', h); st, h, d = s.raw('HEAD', '/p.webp'); self.assertEqual((st, h['content-length'], d), (200, '904', b''))
        st, h, d = s.raw('GET', '/s.mp3', None, {'Range': 'bytes=10-19'}); self.assertEqual((st, d, h['content-range']), (206, bytes(range(10, 20)), 'bytes 10-19/2048')); self.assertEqual(s.raw('POST', '/a.js', b'')[0], 405)
        self.assertEqual(s.raw('GET', '/test/t.html')[0], 200); self.assertIn('frame-ancestors', s.raw('GET', '/')[1]['content-security-policy'])

    def test_many_at_once(self):
        """60 guests write into one room together: nothing lost, nothing double, no error."""
        s = self.s; room = s.person('egasi10', room=True)
        with concurrent.futures.ThreadPoolExecutor(30) as p: got = list(p.map(lambda i: s.leave(f'olomon{i % 60}', room, f'xat {i}'), range(180)))
        self.assertEqual({x[0] for x in got}, {200}); r = s.api('egasi10', 'GET', f'rooms/{room}')[1]; self.assertEqual((r['hidden'], len({l['id'] for l in r['letters']}), len(r['guests'])), (180, 180, 60))
        with concurrent.futures.ThreadPoolExecutor(12) as p: got = list(p.map(lambda i: s.leave('tez10', room), range(12)))
        self.assertEqual(sorted(x[0] for x in got).count(200), 10)                 # the limit holds in a race
        with concurrent.futures.ThreadPoolExecutor(8) as p: rooms = {x[1]['id'] for x in p.map(lambda i: s.api('ikki10', 'POST', 'rooms', {'title': 'x'}), range(8))}
        self.assertEqual(len(rooms), 1)

class Modes(unittest.TestCase):
    def test_files_that_stay_on_the_phone(self):
        """The real server names the page's files by the version of the whole folder; under that name a file may be kept for ever, under any other name it is asked for again."""
        page = b'<!doctype html><meta name="hello" content=""><meta property="og:image" content="icons/share.jpg"><link rel="x-preload" href="data/a.glb"><link rel="icon" href="/icons/app.webp"><a href="https://t.me/js/x">x</a><script>let a = 1;</script><script type="module" src="js/app.js"></script>' + b'<p>salom</p>' * 100
        seen = set()
        for word in (b'1', b'2'):
            with Running() as s:
                web = s.config.web; os.makedirs(os.path.join(web, 'js'), exist_ok=True)
                with open(os.path.join(web, 'index.html'), 'wb') as f: f.write(page)
                with open(os.path.join(web, 'js', 'app.js'), 'wb') as f: f.write(b'export const word = ' + word + b';' * 900)
                files = server.Files(web, False, 'https://oyin.example/', '', {'app': 'x', 'bot': 'a"b'}); v = files.version; seen.add(v); self.assertRegex(v, '^[0-9a-f]{10}$'); self.assertEqual(server.Files(web, False).version, v); self.assertEqual(server.Files(web, True).version, '')
                d = files.get('/')[4]
                for part in (b'<link rel="x-preload" href="/v/%s/data/a.glb">', b'<link rel="icon" href="/v/%s/icons/app.webp">', b'src="/v/%s/js/app.js"'): self.assertIn(part % v.encode(), d)
                self.assertIn(b'<a href="https://t.me/js/x">', d); self.assertIn(b'"https://oyin.example/icons/share.jpg"', d); self.assertIn(b'<meta name="hello" content="{&quot;app&quot;: &quot;x&quot;, &quot;bot&quot;: &quot;a\\&quot;b&quot;}">', d); self.assertIn(b'<script>let a = 1;</script>', d)
        self.assertEqual(len(seen), 2)                                           # one byte of one file is another version
        with Running(TRUST_PROXY='1') as s:
            v = s.app.files.version; st, h, d = s.raw('GET', f'/v/{v}/a.js'); self.assertEqual((st, h['cache-control']), (200, 'public, max-age=31536000, immutable')); self.assertEqual(d, s.raw('GET', '/a.js')[2])
            for path in ('/a.js', '/v/0123456789/a.js'): st, h, x = s.raw('GET', path); self.assertEqual((st, h['cache-control'], x), (200, 'no-cache', d), path)      # a page opened before this version
            self.assertEqual(s.raw('GET', '/')[1]['cache-control'], 'no-cache')
            with open(os.path.join(s.config.web, 'a.js'), 'ab') as f: f.write(b'\n// changed while the server runs')
            st, h, x = s.raw('GET', f'/v/{v}/a.js'); self.assertEqual((st, h['cache-control'], x), (200, 'no-cache', d + b'\n// changed while the server runs'))      # it is not what this version's name promises
            for path in (f'/v/{v}/', f'/v/{v}/index.html', f'/v/{v}/../server.py', f'/v/{v}/%2e%2e/outside.json', f'/v/{v}/test/t.html', f'/v/{v}/none.js', f'/v/{v}', '/v/x/a.js', f'/v/{v}/v/{v}/a.js', f'/v/{v}/t/abcdef'): self.assertEqual(s.raw('GET', path)[0], 404, path)
    def test_smaller_packing(self):
        """A brotli packing is taken only when it is of exactly these bytes and the browser can open it."""
        old = server.SMALL
        with tempfile.TemporaryDirectory() as box, Running() as s:
            try:
                server.SMALL = box; plain = s.raw('GET', '/a.js')[2]; name = os.path.join(box, hashlib.sha256(plain).hexdigest()[:20] + '.br'); s.app.files.cache.clear()
                with open(name, 'wb') as f: f.write(b'packed')
                for takes, want in (('gzip, deflate, br, zstd', 'br'), ('br;q=1.0, gzip', 'br'), ('gzip, br;q=0', 'gzip'), ('gzip', 'gzip'), ('brx', None), ('', None)):
                    st, h, d = s.raw('GET', '/a.js', None, {'Accept-Encoding': takes}); self.assertEqual((st, h.get('content-encoding'), h['vary']), (200, want, 'Accept-Encoding'), takes); self.assertEqual(d if want == 'br' else gzip.decompress(d) if want else d, b'packed' if want == 'br' else plain)
                with open(os.path.join(s.config.web, 'a.js'), 'wb') as f: f.write(plain + b'\n//')      # the file has changed: the old packing is not of these bytes
                st, h, d = s.raw('GET', '/a.js', None, {'Accept-Encoding': 'gzip, br'}); self.assertEqual((h['content-encoding'], gzip.decompress(d)), ('gzip', plain + b'\n//'))
            finally: server.SMALL = old
    def test_picture_beside_a_link(self):
        """A chat gets the whole address of the picture; the page and its fingerprinted scripts stay as they are otherwise."""
        page = b'<!doctype html><meta property="og:image" content="icons/share.jpg"><script>let a = 1;</script>' + b'<p>salom</p>' * 100
        for url, want in (('https://oyin.example/', b'"https://oyin.example/icons/share.jpg"'), ('https://oyin.example/a/?x=1&y="', b'"https://oyin.example/a/icons/share.jpg"'), ('', b'"icons/share.jpg"'), ('http://oyin.example/', b'"icons/share.jpg"')):
            with Running(APP_URL=url) as s:
                with open(os.path.join(s.config.web, 'index.html'), 'wb') as f: f.write(page)
                st, h, d = s.raw('GET', '/?room=abc'); self.assertEqual((st, d), (200, page.replace(b'"icons/share.jpg"', want)), url); self.assertEqual(s.raw('GET', '/', None, {'If-None-Match': h['etag']})[0], 304)
                self.assertIn(base64.b64encode(hashlib.sha256(b'let a = 1;').digest()).decode(), h['content-security-policy']); self.assertEqual(gzip.decompress(s.raw('GET', '/', None, {'Accept-Encoding': 'gzip'})[2]), d)
    def test_link_of_a_story(self):
        """/t/<room> is one page for every room; it knows the bot from the first moment, and says nothing about the room."""
        page = b'<!doctype html><meta name="bot" content=""><script>let a = 1;</script>' + b'<p>salom</p>' * 100
        for env, want in (({}, b'"xona_test_bot"'), ({'BOT_APP': 'oyin'}, b'"xona_test_bot/oyin"'), ({'BOT_TOKEN': ''}, b'""')):
            with Running(**env) as s:
                with open(os.path.join(s.config.web, 't.html'), 'wb') as f: f.write(page)
                full = page.replace(b'content=""', b'content=' + want); room = s.person('egasi', room=True)
                for path in ('/t', '/t/', '/t/' + room, f'/t/{room}/', f'/t/{room}?l=ru&fbclid=x', '/t/yo-q-xona', '/t.html'): st, h, d = s.raw('GET', path); self.assertEqual((st, d, h['content-type']), (200, full, 'text/html; charset=utf-8'), path)
                self.assertIn(base64.b64encode(hashlib.sha256(b'let a = 1;').digest()).decode(), h['content-security-policy'])
                for path in ('/t/abc', '/t/a%22b%22c%22d', '/t/../t/' + room + '/x', '/tt/' + room, '/t/' + 'a' * 61): self.assertEqual(s.raw('GET', path)[0], 404, path)
                self.assertEqual(s.raw('POST', '/t/' + room, b'x')[0], 405)
    def test_what_a_chat_shows_of_the_link(self):
        """Beside a copied link stand the words of its own language: chats do not run the page's script. Taken from the real web/t.html."""
        with open(os.path.join(HERE, '..', 'web', 't.html'), 'rb') as f: real = f.read()
        with Running(APP_URL='https://oyin.example/') as s:
            with open(os.path.join(s.config.web, 't.html'), 'wb') as f: f.write(real)
            room = s.person('egasi', room=True); get = lambda q: s.raw('GET', f'/t/{room}{q}'); seen = {}
            for q, lang, title, say in (('', 'uz', 'Yangi yil xonasi', 'Xatga yozib'), ('?l=ru', 'ru', 'Новогодняя комната', 'Напишите письмо'), ('?l=en&fbclid=x', 'en', 'New Year room', 'Write it in a letter'), ('?l=de', 'uz', 'Yangi yil xonasi', 'Xatga yozib'), ('?xl=ru', 'uz', 'Yangi yil xonasi', 'Xatga yozib')):
                st, h, d = get(q); d = d.decode(); head = d[:d.index('<style')] if '<style' in d else d[:3000]; self.assertEqual(st, 200)
                for x in (f'<html lang="{lang}">', f'<title>Momiq · {title}</title>', f'og:title" content="Momiq · {title}"', f'og:description" content="{say}', 'content="https://oyin.example/icons/share.jpg"'): self.assertIn(x, head, q)
                seen[lang] = h['etag'], h['content-security-policy']
            self.assertEqual((len({e for e, _ in seen.values()}), len({c for _, c in seen.values()})), (3, 1)); self.assertEqual(s.raw('GET', f'/t/{room}?l=ru', None, {'If-None-Match': seen['ru'][0]})[0], 304); self.assertEqual(s.raw('GET', f'/t/{room}', None, {'If-None-Match': seen['ru'][0]})[0], 200)
    def test_without_token(self):
        with Running(BOT_TOKEN='') as s:
            h = json.loads(s.raw('GET', '/api/hello')[2]); self.assertEqual((h['app'], h['bot'], h['telegram']), ('yangi-yil-xonasi', None, False)); self.assertEqual(s.api({'tg': init_data(1)}, 'GET', 'me'), (401, {'error': 'telegram_off'})); room = s.person('a', room=True); self.assertEqual(s.leave('b', room)[0], 200)
    def test_too_fast(self):
        with Running(IP_RATE='1') as s:
            got = [s.raw('GET', '/api/me', None, {'X-Guest': secret('tez')}) for _ in range(15)]; self.assertEqual([g[0] for g in got].count(200), 10); self.assertGreaterEqual(int(got[-1][1]['retry-after']), 1); self.assertEqual(s.raw('GET', '/')[0], 200)
        with Running() as s: s.app.by_user = server.Buckets(1, 5); self.assertEqual([s.api('tez', 'GET', 'me')[0] for _ in range(8)], [200] * 5 + [429] * 3); self.assertEqual(s.api('sekin', 'GET', 'me')[0], 200)
    def test_behind_proxy(self):
        with Running(TRUST_PROXY='1', IP_RATE='1') as s:
            ask = lambda ip: s.raw('GET', '/api/me', None, {'X-Guest': secret('men'), 'X-Forwarded-For': '9.9.9.9, ' + ip})[0]; self.assertEqual([ask('1.1.1.1') for _ in range(12)].count(200), 10); self.assertEqual(ask('2.2.2.2'), 200)
            self.assertEqual(s.raw('GET', '/test/t.html')[0], 404); self.assertIn('max-age', s.raw('GET', '/s.mp3')[1]['cache-control'])
            for f in ('/', '/a.js', '/data/m.json', '/data/a.glb', '/p.webp'): self.assertEqual(s.raw('GET', f)[1]['cache-control'], 'no-cache', f)       # new code never meets old models or pictures
    def test_program(self):
        """The real program: starts, answers, says nothing private, stops on SIGTERM; the database file is only for its owner and holds no secret."""
        with tempfile.TemporaryDirectory() as d:
            with contextlib.closing(socket.socket()) as x: x.bind(('127.0.0.1', 0)); port = x.getsockname()[1]
            p = subprocess.Popen([sys.executable, os.path.join(HERE, 'server.py')], env={**os.environ, 'PORT': str(port), 'DB_PATH': d + '/data/r.db', 'BOT_TOKEN': TOKEN, 'LOG': '1', 'THEME': 'navroz-2028'}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            try:
                first = p.stdout.readline(); self.assertIn(str(port).encode(), first); self.assertIn(b'theme: navroz-2028\n', first); s = Running(); s.port = port; room = s.person('Xolida', room=True); s.leave('Vali', room, 'juda maxfiy'); db = d + '/data/r.db'; self.assertEqual(os.stat(db).st_mode & 0o777, 0o600)
            finally: p.send_signal(signal.SIGTERM); out = first + p.stdout.read(); code = p.wait(10); p.stdout.close()
            self.assertEqual(code, 0, out)
            for word in ('maxfiy', 'Xolida', 'Vali', room, TOKEN, secret('Vali')): self.assertNotIn(word.encode(), out)
            self.assertNotIn(secret('Vali').encode(), open(db, 'rb').read()); s.dir.cleanup()

OLD_SCHEMA = server.SCHEMA.replace('PRIMARY KEY(room, guest, anon)', 'PRIMARY KEY(room, guest)').replace(server.ROOMS, """(id TEXT PRIMARY KEY, owner TEXT NOT NULL UNIQUE REFERENCES users(id), title TEXT NOT NULL, note TEXT NOT NULL, theme TEXT NOT NULL, made INTEGER NOT NULL,
  only_tg INTEGER NOT NULL DEFAULT 0, linked INTEGER NOT NULL DEFAULT 0, seen INTEGER NOT NULL DEFAULT 0) WITHOUT ROWID""")          # word for word as it was while everybody had one room
for _new in (", tg_name TEXT NOT NULL DEFAULT '', tg_username TEXT NOT NULL DEFAULT '', tg_photo TEXT NOT NULL DEFAULT '', lang TEXT NOT NULL DEFAULT ''", ' anon INTEGER NOT NULL DEFAULT 0, account INTEGER NOT NULL DEFAULT 0,', ' anon INTEGER NOT NULL DEFAULT 0, PRIMARY KEY', ', anon INTEGER NOT NULL DEFAULT 0);'):       # and before letters without a name
    assert _new in OLD_SCHEMA; OLD_SCHEMA = OLD_SCHEMA.replace(_new, ' PRIMARY KEY' if 'PRIMARY' in _new else ');' if _new.endswith(');') else '')
OLD_SCHEMA = re.sub('CREATE TABLE IF NOT EXISTS faces.*\n', '', OLD_SCHEMA); assert 'faces' not in OLD_SCHEMA
NEW_YEAR, NAVROZ = 'yangi-yil-2027', 'navroz-2027'

class Themes(unittest.TestCase):
    """One room a person for each holiday."""
    def two(self, s, who='egasi'):
        """His room of the holiday before and the one of now."""
        s.config.theme = NEW_YEAR; a = s.person(who, 'Ega', room=True); time.sleep(.002); s.config.theme = NAVROZ; return a, s.api(who, 'POST', 'rooms', {'title': 'Bahor', 'note': 'Salom'})[1]['id']
    def test_setting(self):
        self.assertEqual((server.THEME, server.Config({}).theme, server.Config({'THEME': ''}).theme, server.Config({'THEME': '8-mart-2028'}).theme), (NEW_YEAR, NEW_YEAR, NEW_YEAR, '8-mart-2028'))
        for bad in ('yangi-yil', '2027', '-2027', 'Navroz-2027', 'navro‘z-2027', 'yangi yil-2027', 'a--b-2027', 'navroz-1027', 'navroz-20２7', 'navroz-2027\nx', 'x' * 30 + '-2027'):
            with self.assertRaisesRegex(SystemExit, 'THEME looks wrong'): server.Config({'THEME': bad})
    def test_a_room_for_each(self):
        with Running() as s:
            room = s.person('egasi', room=True); me = s.api('egasi', 'GET', 'me')[1]; self.assertEqual((me['roomId'], [(r['id'], r['theme'], r['title'], r['hidden']) for r in me['rooms']]), (room, [(room, NEW_YEAR, 'Xona', 0)])); self.assertLess(abs(me['rooms'][0]['made'] / 1000 - time.time()), 5)
            s.leave('dost', room); s.config.theme = NAVROZ; me = s.api('egasi', 'GET', 'me')[1]; self.assertEqual((me['roomId'], [r['id'] for r in me['rooms']]), (None, [room])); time.sleep(.002)
            st, new = s.api('egasi', 'POST', 'rooms', {'title': 'Bahor'}); self.assertEqual((st, new['theme'], new['id'] != room, new['letters']), (200, NAVROZ, True, [])); self.assertEqual(s.api('egasi', 'POST', 'rooms', {'title': 'Bahor!'})[1]['id'], new['id'])
            for me in (s.api('egasi', 'GET', 'me')[1], s.api('egasi', 'POST', 'me', {'name': 'Ega'})[1]): self.assertEqual((me['roomId'], [(r['id'], r['theme'], r['title'], r['hidden']) for r in me['rooms']]), (new['id'], [(new['id'], NAVROZ, 'Bahor!', 0), (room, NEW_YEAR, 'Xona', 1)]))       # newest first
            for who, mine in (('egasi', True), ('dost', False)):                                              # a link leads to its room whatever the holiday is now
                for i, theme in ((room, NEW_YEAR), (new['id'], NAVROZ)): r = s.api(who, 'GET', f'rooms/{i}')[1]; self.assertEqual((r['id'], r['theme'], r['mine']), (i, theme, mine))
            l = s.api('egasi', 'GET', f'rooms/{room}')[1]['letters'][0]['id']; self.assertEqual(s.api('egasi', 'POST', f'rooms/{room}/letters/{l}/open')[0], 200); self.assertEqual([r['hidden'] for r in s.api('egasi', 'GET', 'me')[1]['rooms']], [0, 0]); self.assertEqual(s.leave('dost', room)[0], 200)
            self.assertEqual((s.api('dost', 'GET', 'me')[1]['rooms'], s.api('begona', 'GET', 'me')[1]['rooms']), ([], []))
            with self.assertRaises(sqlite3.IntegrityError): s.sql("INSERT INTO rooms SELECT 'ikkinchi', owner, title, note, theme, made, 0, 0, 0 FROM rooms WHERE id=?", room)
    def test_change_an_earlier_room(self):
        with Running() as s:
            old, new = self.two(s); st, r = s.api('egasi', 'POST', 'rooms', {'title': 'Qish', 'note': 'n', 'onlyTelegram': True, 'theme': NEW_YEAR}); self.assertEqual((st, r['id'], r['title'], r['onlyTelegram']), (200, old, 'Qish', True))
            r = s.api('egasi', 'GET', f'rooms/{new}')[1]; self.assertEqual((r['title'], r['onlyTelegram']), ('Bahor', False)); self.assertEqual((s.leave('dost', old)[1].get('error'), s.leave('dost', new)[0]), ('only_telegram', 200))
            moved = s.api('egasi', 'POST', f'rooms/{old}/newlink')[1]; self.assertEqual((moved['theme'], moved['title']), (NEW_YEAR, 'Qish')); me = s.api('egasi', 'GET', 'me')[1]; self.assertEqual((me['roomId'], [r['id'] for r in me['rooms']]), (new, [new, moved['id']]))
            for theme, want in (('navroz-2031', (404, {'error': 'no_room'})), (None, (400, {'error': 'bad_request'})), (7, (400, {'error': 'bad_request'})), ('\ud800', (400, {'error': 'bad_request'})), ('x' * 99, (400, {'error': 'bad_request'}))): self.assertEqual(s.api('egasi', 'POST', 'rooms', {'title': 'x', 'theme': theme}), want, ascii(theme))       # nobody opens rooms for holidays he has invented
            self.assertEqual(s.api('begona', 'POST', 'rooms', {'theme': NEW_YEAR})[0], 404); self.assertEqual(s.sql('SELECT COUNT(*) FROM rooms')[0][0], 2)
    def test_rules_for_each_room(self):
        """What fills, blocks or cleans one room leaves the other one alone; what counts for a person counts in both."""
        with Running() as s:
            old, new = self.two(s); self.assertEqual([s.leave('dost', old)[0] for _ in range(11)], [200] * 10 + [409]); self.assertEqual([s.leave('dost', new)[0] for _ in range(10)], [200] * 10); self.assertEqual([s.leave('dost', r)[1]['error'] for r in (old, new)], ['guest_full', 'guest_full'])
            other = s.person('boshqa', room=True); self.assertEqual(s.leave('dost', other), (429, {'error': 'too_many_letters', 'retry': 600}))
            bad = s.person('yomon')['id']; s.leave('yomon', old); s.leave('yomon', new); s.api('egasi', 'POST', f'rooms/{old}/block', {'guestId': bad, 'removeLetters': True}); self.assertEqual((s.leave('yomon', old)[0], s.leave('yomon', new)[0]), (403, 200))
            self.assertEqual(s.api('egasi', 'POST', f'rooms/{old}/clean')[1]['removed'], 10); self.assertEqual([r['hidden'] for r in s.api('egasi', 'GET', 'me')[1]['rooms']], [12, 0])
            since = s.api('egasi', 'GET', 'me')[1]['news']; T = tg(61, 'Dono'); [s.leave(T, r) for r in (old, new)]; self.assertEqual([x['roomId'] for x in s.api('egasi', 'GET', f'news?since={since}&wait=0')[1]['events']], [old, new])
    def test_forget_all_rooms(self):
        with Running() as s:
            who = tg(62, 'Ega', allows_write_to_pm=True); rooms = self.two(s, who); other = s.person('dost', room=True); s.leave(who, other, 'meniki'); bad = s.person('yomon')['id']
            for r in rooms: s.leave('dost', r); s.api(who, 'POST', f'rooms/{r}/block', {'guestId': bad})
            self.assertEqual(s.api(who, 'DELETE', 'me'), (200, {'ok': True})); self.assertEqual([s.api('dost', 'GET', f'rooms/{r}')[0] for r in rooms], [404, 404]); self.assertEqual([s.sql(f'SELECT COUNT(*) FROM {t}')[0][0] for t in ('rooms', 'letters', 'blocks', 'outbox', 'news')], [1, 0, 0, 0, 0]); me = s.api(who, 'GET', 'me')[1]; self.assertEqual((me['roomId'], me['rooms']), (None, []))
    def test_old_rooms_are_cleaned_one_by_one(self):
        with Running() as s:
            a, b = (self.two(s, w) for w in ('birinchi', 'ikkinchi')); s.leave('dost', a[0]); s.sql('UPDATE users SET avatar=NULL'); s.sql('UPDATE rooms SET made=made-?', 31 * 86400000); s.sql('UPDATE users SET made=made-?', 31 * 86400000); s.app.store.tidy()
            self.assertEqual({x[0] for x in s.sql('SELECT id FROM rooms')}, {a[0]}); me = s.api('birinchi', 'GET', 'me')[1]; self.assertEqual((me['name'], me['roomId'], [r['id'] for r in me['rooms']]), ('Ega', None, [a[0]])); self.assertEqual(s.sql("SELECT COUNT(*) FROM users WHERE name='Ega'")[0][0], 2)       # the rooms go, whoever has told his name stays

class Moving(unittest.TestCase):
    """A database of the version in which everybody had one room."""
    TABLES = 'users', 'rooms', 'letters', 'blocks', 'news', 'outbox', 'sqlite_sequence'
    def setUp(self):
        folder = tempfile.TemporaryDirectory(); self.addCleanup(folder.cleanup); self.d = folder.name
        with contextlib.closing(sqlite3.connect(self.d + '/old.db')) as db:                                     # in one plain file, as the nightly copies are
            db.executescript(OLD_SCHEMA); u, r, t = 'uega%04d', 'ROOM%018d', 1790000000000
            db.executemany('INSERT INTO users VALUES(?,?,?,?,?,?,?)', [(u % i, None if i % 3 else b'%032d' % i, 900 + i if i % 3 else None, f'Ega {i}', '{"kind":"bobo"}' if i % 2 else None, i % 2, t + i) for i in range(40)])
            db.executemany('INSERT INTO rooms VALUES(?,?,?,?,?,?,?,?,?)', [(r % i, u % i, f'Xona {i}', 'Salom', 'yangi-yil', t + i, i % 2, t * (i % 5 == 0), t + 9 * i) for i in range(30)])
            db.executemany('INSERT INTO letters VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)', [(f'xat{i:05}', r % (i % 30), u % (i % 37), f'cid{i:05}', '[1,2,3]', '[0,1,0]', '"qizil"', 'D.', f'matn {i}', i % 2, t + i, t + i if i % 3 else None, i % 2) for i in range(400)])
            db.executemany('INSERT INTO blocks VALUES(?,?,?)', [(r % i, u % (i + 1), t) for i in range(9)]); db.executemany('INSERT INTO news(user,type,room,letter,who,at) VALUES(?,?,?,?,?,?)', [(u % i, 'letter', r % i, f'xat{i:05}', u % (i + 1), t) for i in range(9)]); db.execute('DELETE FROM news WHERE n=9')
            db.executemany('INSERT INTO outbox(room,owner,due,state,at) VALUES(?,?,?,?,?)', [(r % i, u % i, 4e9, ('new', 'sent', 'sending')[i % 3], t) for i in range(9)]); db.commit()
        self.old = self.all('old.db'); self.new = {**self.old, 'rooms': [tuple(NEW_YEAR if x == 'yangi-yil' else x for x in r) for r in self.old['rooms']], **{t: [x + more for x in self.old[t]] for t, more in (('users', ('', '', '', '')), ('letters', (0, 0)), ('blocks', (0,)), ('news', (0,)))}}; self.assertNotEqual(self.old, self.new)
    def all(self, name):
        with contextlib.closing(sqlite3.connect(f'{self.d}/{name}')) as db: return {t: sorted(db.execute(f'SELECT * FROM {t}'), key=repr) for t in self.TABLES}
    def copy(self, name): shutil.copy(self.d + '/old.db', f'{self.d}/{name}'); return f'{self.d}/{name}'
    def test_nothing_is_lost(self):
        path = self.copy('r.db'); schema = lambda db: [(x['name'], [tuple(c) for c in db.execute(f"PRAGMA table_info('{x['name']}')")], x['sql'] if x['name'].startswith(('letters_', 'news_', 'outbox_')) else '') for x in db.execute('SELECT name, sql FROM sqlite_master ORDER BY name')]
        with contextlib.closing(server.open_db(self.d + '/fresh.db')) as db: want = schema(db)
        for _ in range(3):
            with contextlib.closing(server.open_db(path)) as db:
                self.assertEqual(schema(db), want); self.assertEqual((db.execute('PRAGMA foreign_key_check').fetchall(), db.execute('PRAGMA integrity_check').fetchone()[0], db.execute('PRAGMA foreign_keys').fetchone()[0]), ([], 'ok', 1))
                with self.assertRaises(sqlite3.IntegrityError): db.execute('DELETE FROM rooms WHERE id=?', ('ROOM%018d' % 1,))       # the letters hold on to the new table
            self.assertEqual(self.all('r.db'), self.new)
        with contextlib.closing(server.Store(server.Config({'DB_PATH': path, 'THEME': NAVROZ})).db) as db: self.assertEqual({r[0] for r in db.execute('SELECT DISTINCT theme FROM rooms')}, {NEW_YEAR})       # also when the next holiday has come before the move
    def test_stopped_at_any_moment(self):
        """Killed before the 1st, 2nd, ... statement: either nothing has happened or everything, and the next start brings it to its end."""
        with open(self.d + '/killed.py', 'w') as f: f.write('import os, sqlite3, sys\nsys.dont_write_bytecode = True; sys.path.insert(0, sys.argv[1]); import server; real = sqlite3.connect; left = int(sys.argv[3])\nclass Dies(sqlite3.Connection):\n    def execute(self, *a):\n        global left; left -= 1\n        if left < 0: os.kill(os.getpid(), 9)\n        return super().execute(*a)\nserver.sqlite3.connect = lambda *a, **k: real(*a, factory=Dies, **k); server.open_db(sys.argv[2])\n')
        done, n = False, 0
        while not done:
            path = self.copy('k.db'); done = subprocess.run([sys.executable, self.d + '/killed.py', HERE, path, str(n)], timeout=20).returncode == 0; n += 1; got = self.all('k.db'); self.assertIn(got, (self.old, self.new), n); server.open_db(path).close(); self.assertEqual(self.all('k.db'), self.new)
            for x in ('-wal', '-shm'):
                if os.path.exists(path + x): os.remove(path + x)
        self.assertGreater(n, 12)
    def test_both_programs_at_once(self):
        """As after "systemctl start xona xona-bot" on a copy put back: server and bot meet at the old database, and neither gives up."""
        env = {**os.environ, 'BOT_TOKEN': TOKEN, 'TELEGRAM_API': 'http://127.0.0.1:9', 'PORT': '0'}
        for i in range(3):
            path = self.copy(f'b{i}.db'); both = [subprocess.Popen([sys.executable, os.path.join(HERE, n)], env={**env, 'DB_PATH': path}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT) for n in ('server.py', 'bot.py')]
            try: first = [p.stdout.readline() for p in both]; self.assertIn(b'http://', first[0]); self.assertIn(b'bot runs', first[1])
            finally:
                for p in both: p.send_signal(signal.SIGTERM)
                for p in both: p.communicate(timeout=30)
            got = self.all(f'b{i}.db'); self.assertEqual({t: got[t] for t in ('users', 'rooms', 'blocks', 'news')}, {t: self.new[t] for t in ('users', 'rooms', 'blocks', 'news')}); self.assertEqual(len(got['letters']), 400)
    def test_waits_for_the_other_one(self):
        """The change to WAL is the one step for which SQLite does not always wait by itself."""
        path = self.copy('w.db')
        with contextlib.closing(sqlite3.connect(path, isolation_level=None, check_same_thread=False)) as other:
            other.execute('BEGIN IMMEDIATE'); threading.Timer(.5, lambda: other.execute('COMMIT')).start(); t = time.time(); server.open_db(path).close(); self.assertGreater(time.time() - t, .3)
        self.assertEqual(self.all('w.db'), self.new)
    def test_held_by_another_program(self):
        """A sqlite3 window left open on a copy put back: however it holds the file, the start says so after some seconds instead of hanging, and has changed nothing."""
        held = []; starts = []
        try:
            for i, how in enumerate(('BEGIN; SELECT * FROM rooms', 'BEGIN EXCLUSIVE', 'BEGIN IMMEDIATE')):
                path = self.copy(f'h{i}.db'); held.append(sqlite3.connect(path, isolation_level=None)); held[i].executescript(how); starts.append(subprocess.Popen([sys.executable, os.path.join(HERE, 'server.py')], env={**os.environ, 'PORT': '0', 'BOT_TOKEN': '', 'DB_PATH': path}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT))
            for p in starts: out = p.communicate(timeout=15)[0]; self.assertEqual(p.returncode, 1, out); self.assertRegex(out, rb'^cannot open the database .*h\d\.db: database is locked\n$')
        finally:
            for p in starts: p.kill(); p.wait(); p.stdout.close()
            for db in held: db.close()
        for i in range(3): self.assertEqual(self.all(f'h{i}.db'), self.old)
    def test_copy_from_before(self):
        config = server.Config({'DB_PATH': self.copy('r.db')}); path = server.backup(config, self.d + '/copy'); self.assertEqual(self.all(os.path.relpath(path, self.d)), self.old); server.open_db(path).close(); self.assertEqual(self.all(os.path.relpath(path, self.d)), self.new)       # copied by the new program before its first start, then put back

JS = shutil.which('node') or next(filter(os.path.exists, ['/System/Library/Frameworks/JavaScriptCore.framework/Versions/Current/Helpers/jsc']), None)
class LocalMode(unittest.TestCase):
    """web/js/api.js without a server, in whatever runs JavaScript on this computer (node, or what every Mac has)."""
    BROWSER = """const put = (k, value) => Object.defineProperty(globalThis, k, { value, configurable: true, writable: true }), box = new Map();
put('window', globalThis); put('location', { search: '', hash: '', protocol: 'file:', hostname: '', origin: 'null', pathname: '/' }); put('localStorage', { getItem: k => box.get(k) ?? null, setItem: (k, v) => { box.set(k, v); }, removeItem: k => { box.delete(k); } });
put('URLSearchParams', class { get() { return null; } }); if (!globalThis.crypto) put('crypto', { getRandomValues: a => a.map(() => Math.random() * 256) }); if (!globalThis.btoa) put('btoa', s => [...s].map(c => 'abcdefghijklmnopqrstuvwxyzABCDEF'[c.charCodeAt(0) % 32]).join('') + 'x'.repeat(s.length === 32 ? 11 : 6));
const code = p => p.then(() => 'fine', e => e.code), copy = x => JSON.parse(JSON.stringify(x)), out = {}, letter = { pos: [1, 2, 3], normal: [0, 1, 0], color: 'qizil', sign: 'E', text: 'Salom' };
"""
    def run_js(self, code):
        with tempfile.TemporaryDirectory() as d:
            for n in ('api.js', 'again.js'): shutil.copy(os.path.join(HERE, '..', 'web', 'js', 'api.js'), f'{d}/{n}')       # the second one = the page loaded anew
            for n, text in (('tg.js', "export const tg = { startParam: '' };"), ('package.json', '{"type":"module"}'), ('main.js', self.BROWSER + code + '\n(globalThis.print || console.log)(JSON.stringify(out));\n')):
                with open(f'{d}/{n}', 'w', encoding='utf-8') as f: f.write(text)
            p = subprocess.run([JS] + ['-m'] * JS.endswith('jsc') + ['main.js'], cwd=d, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=30); self.assertEqual(p.returncode, 0, p.stdout); return json.loads(p.stdout)
    def shape(self, x):
        if isinstance(x, dict): return {k: self.shape(v) for k, v in x.items()}
        return [self.shape(x[0])] if isinstance(x, list) and x else type(x).__name__.replace('float', 'int')
    @unittest.skipUnless(JS, 'nothing here runs JavaScript')
    def test_same_answers(self):
        got = self.run_js("""const { api } = await import('./api.js'); out.nobody = copy(await api.init()); await api.saveAvatar('Ega', { kind: 'bobo', coat: '#c22222', n: 2 }); const first = await api.createRoom({ title: 'Xona', note: 'Salom' }); await api.leaveLetter(first.id, letter); out.first = [first.theme, first.id === api.me.roomId, copy(api.me.rooms)];
const d = JSON.parse(box.get('xona.local')), r = d.rooms[first.id]; out.kept = Object.keys(r).sort(); delete r.theme; delete r.made; d.rooms['navroz-xonasi'] = { ...r, title: 'Bahor', theme: 'navroz-2026', made: 5 }; box.set('xona.local', JSON.stringify(d));       // as an earlier page kept it, and a room of another holiday
const { api: again } = await import('./again.js'); out.me = copy(await again.init()); out.room = await again.getRoom(first.id); out.other = await again.getRoom('navroz-xonasi'); out.same = out.me.roomId === first.id;
out.renamed = [(await again.createRoom({ title: 'Yangi', note: '' })).id === first.id, (await again.createRoom({ title: 'Bahor!', note: '', theme: 'navroz-2026' })).id, await code(again.createRoom({ theme: 'navroz-2031' }))];
const moved = await again.newLink('navroz-xonasi'), stays = again.me.roomId === first.id, mine = await again.newLink(first.id); out.moved = [moved.theme, stays && again.me.roomId === mine.id, again.me.rooms.map(r => [r.id === moved.id || r.id === mine.id, r.theme, r.title, r.hidden])]; out.asked = JSON.stringify(again.me) === JSON.stringify(await again.saveAvatar('Ega', null));
const L = await again.leaveLetter(mine.id, letter), code2 = f => code(again.replyLetter(mine.id, L.id, f)); out.reply = [await code2('x')]; { const d = JSON.parse(box.get('xona.local')), x = d.letters.find(l => l.id === L.id); out.reply.push(await (async () => { x.opened = 5; x.by = 'umehmon'; d.users.umehmon = { name: 'Lola', avatar: null }; box.set('xona.local', JSON.stringify(d)); return code2(''); })(), copy(await again.replyLetter(mine.id, L.id, ' Rahmat ')).reply.text, await code2('Rahmat'), await code2('Boshqa'), (await again.getRoom(mine.id)).letters.find(l => l.id === L.id).reply.text); }
await again.forgetMe(); out.left = Object.keys(JSON.parse(box.get('xona.local')).rooms);""")
        with Running(BOT_TOKEN='') as s:
            nobody = s.api('egasi', 'GET', 'me')[1]; s.config.theme = 'navroz-2026'; s.person('egasi', 'Ega', room=True); s.config.theme = NEW_YEAR; time.sleep(.002); room = s.api('egasi', 'POST', 'rooms', {'title': 'Xona', 'note': 'Salom'})[1]['id']; s.leave('egasi', room); me = s.api('egasi', 'GET', 'me')[1]
            for x in (nobody, me): del x['news']                                                              # api.js keeps that for itself
            self.assertEqual(self.shape(got['nobody']), self.shape(nobody)); self.assertEqual(self.shape(got['me']), self.shape(me)); self.assertEqual(self.shape(got['room']), self.shape(s.api('egasi', 'GET', f'rooms/{room}')[1]))
        self.assertEqual((got['first'][0], got['first'][1], [(r['theme'], r['title'], r['hidden']) for r in got['first'][2]], got['kept']), (NEW_YEAR, True, [(NEW_YEAR, 'Xona', 0)], ['made', 'note', 'owner', 'theme', 'title']))
        self.assertTrue(got['same']); self.assertEqual((sorted((r['theme'], r['title'], r['hidden']) for r in got['me']['rooms']), got['room']['theme'], got['other']['theme'], got['other']['mine']), ([('navroz-2026', 'Bahor', 0), (NEW_YEAR, 'Xona', 1)], NEW_YEAR, 'navroz-2026', True))
        self.assertEqual(got['renamed'], [True, 'navroz-xonasi', 'no_room']); self.assertEqual(got['moved'], ['navroz-2026', True, [[True, 'navroz-2026', 'Bahor!', 0], [True, NEW_YEAR, 'Yangi', 1]]]); self.assertTrue(got['asked']); self.assertEqual(got['left'], []); self.assertEqual(got['reply'], ['bad_request', 'text_empty', 'Rahmat', 'fine', 'replied', 'Rahmat'])

class Nameless(unittest.TestCase):
    """Letters without a name: nothing the owner or another guest can ask for tells whose they are. Letters with a name show the writer's Telegram account to the owner."""
    NOBODY = {'id': None, 'name': '', 'avatar': None}
    def setUp(self):
        self.s = Running(TELEGRAM_API='http://127.0.0.1:9'); self.s.__enter__(); self.addCleanup(self.s.__exit__); s = self.s; self.owner = tg(1, 'Ega', allows_write_to_pm=True); self.room = s.person(self.owner, 'Ega', room=True); self.path = 'rooms/' + self.room
        self.ali = tg(2, 'Aliyor', last_name='Valiyev', username='aliyor_v'); self.id = s.person(self.ali, 'Alibek')['id']; s.api(self.ali, 'POST', 'me', {'name': 'Alibek', 'avatar': {'kind': 'bobo', 'coat': '#12ab9f'}}); self.since = s.api(self.owner, 'GET', 'me')[1]['news']
    def hide(self, who=None, **more): st, l = self.s.leave(who or self.ali, self.room, **more); self.assertEqual(st, 200, l); return l
    def all_seen(self, who):
        """Everything this person can get out of the server about the room."""
        s = self.s; room = s.api(who, 'GET', self.path)[1]; out = [room, s.api(who, 'GET', f'news?since={self.since}&wait=0')[1], s.api(who, 'GET', 'me')[1]]
        return out + [s.api(who, 'POST', f"{self.path}/letters/{l['id']}/open")[1] for l in room['letters']] + [s.api(who, 'GET', self.path)[1]]
    def told(self):
        b = bot.Bot(self.s.config, print); jobs = b.due(); b.pool.shutdown(); b.db.close(); return [bot.letter_text(letters) for _, _, letters in jobs]
    def silent(self, seen):
        text = json.dumps(seen); [self.assertNotIn(x, text) for x in ('Alibek', 'Aliyor', 'Valiyev', 'aliyor_v', self.id, '12ab9f')]
    def test_nobody_learns(self):
        l = self.hide(anon=True, sign='Alibek', open=True); self.assertEqual((l['anon'], l['mine'], l['sign'], l['from']['id']), (True, True, '', self.id))        # he himself sees that it is his
        self.assertEqual(self.told(), ['Kimdir xat yashirdi. Topasizmi?'])
        seen = self.all_seen(self.owner); self.silent(seen); self.assertEqual(seen[0]['guests'], []); self.assertEqual((seen[0]['nameless']['letters'], seen[0]['nameless']['at']), (1, l['at'])); e = seen[1]['events'][0]; self.assertEqual((e['type'], e['anon'], e['from']), ('letter', True, self.NOBODY))
        o = seen[3]; self.assertEqual((o['anon'], o['from'], o['sign'], o['text'], o['mine'], o['opened']), (True, self.NOBODY, '', 'Salom!', False, True))
        self.s.person('begona', 'Begona'); other = self.all_seen('begona'); self.silent(other); self.assertEqual((other[0]['letters'][0]['from'], other[0]['guests'], other[0]['nameless']), (self.NOBODY, [], {'letters': 1, 'at': None}))
        back = self.s.api(self.ali, 'GET', self.path)[1]['letters'][0]; self.assertEqual((back['mine'], back['anon'], back['from']['name']), (True, True, 'Alibek'))
    def test_beside_his_named_letter(self):
        """The same person hides one with his name and two without: nothing joins them, not the message, the guest book, the times or the numbers."""
        named = self.hide(anon=False, sign='Alibek'); time.sleep(.005); hidden = [self.hide(anon=True)['id'] for _ in range(2)]
        text, = self.told(); self.assertEqual(text, '3 ta xat yashirildi. Topasizmi?')
        room = self.s.api(self.owner, 'GET', self.path)[1]; g, = room['guests']; self.assertEqual((g['id'], g['at'], room['nameless']['letters']), (self.id, named['at'], 2)); self.silent([l for l in room['letters'] if l['anon']]); self.assertEqual({l['id'] for l in room['letters'] if l['anon']}, set(hidden))
        self.silent([e for e in self.s.api(self.owner, 'GET', f'news?since={self.since}&wait=0')[1]['events'] if e['letterId'] in hidden])
    def test_taken_back(self):
        l = self.hide(anon=True); self.assertEqual(self.s.api(self.ali, 'DELETE', f"{self.path}/letters/{l['id']}")[0], 200); seen = self.all_seen(self.owner); self.silent(seen); self.assertEqual([(e['type'], e['from']) for e in seen[1]['events']], [('taken', self.NOBODY)]); self.assertIsNone(seen[0]['nameless']); self.assertEqual(self.told(), [])
    def test_blocking_without_a_name(self):
        """The owner blocks the unknown writer: he cannot come again, and what is known of him by name stays as it was. The other way round just so."""
        s = self.s; named = self.hide(anon=False)['id']; a, b = (self.hide(anon=True)['id'] for _ in range(2)); before = s.api(self.owner, 'GET', self.path)[1]
        self.assertEqual(s.api(self.owner, 'POST', self.path + '/block', {'letterId': 'nosuchletter'})[0], 404); self.assertEqual(s.api(self.ali, 'POST', self.path + '/block', {'letterId': a})[0], 403)
        self.assertEqual(s.api(self.owner, 'POST', self.path + '/block', {'letterId': a, 'removeLetters': True}), (200, {'ok': True})); r = s.api(self.owner, 'GET', self.path)[1]
        self.assertEqual(([l['id'] for l in r['letters']], r['guests'], r['nameless']), ([named], before['guests'], None)); self.silent(b); self.assertEqual(s.leave(self.ali, self.room, anon=False)[0], 403); self.assertEqual(s.api(self.ali, 'GET', self.path)[0], 403)
        s.api(self.owner, 'POST', self.path + '/block', {'guestId': self.id, 'removeLetters': True}); r = s.api(self.owner, 'GET', self.path)[1]; self.assertEqual((r['letters'], r['guests']), ([], []))
    def test_blocked_by_name_first(self):
        s = self.s; named = self.hide(anon=False)['id']; a = self.hide(anon=True)['id']; s.api(self.owner, 'POST', self.path + '/block', {'guestId': self.id, 'removeLetters': True}); r = s.api(self.owner, 'GET', self.path)[1]
        self.assertEqual(([l['id'] for l in r['letters']], r['guests'], r['nameless']['letters'], r['hidden']), ([a], [], 1, 1)); self.assertEqual(s.api(self.owner, 'POST', self.path + '/block', {'letterId': a})[1], {'ok': True}); self.assertEqual(s.api(self.owner, 'GET', self.path)[1]['guests'], [])
    def others(self, *more):
        """Three guests; everybody has a letter with his name in the room. -> {id: who}"""
        out = {self.id: self.ali}
        for i, n in enumerate(('Botir', 'Gani') + more): who = tg(20 + i, n); out[self.s.person(who, n)['id']] = who
        for who in out.values(): self.hide(who, anon=False); time.sleep(.002)
        return out
    def test_lifting_tells_nothing(self):
        """Everybody blocked by name, then the block lifted by the letter without a name: it would leave exactly its writer in the guest book."""
        s = self.s; all = self.others(); a = self.hide(anon=True)['id']; do = lambda what, **b: s.api(self.owner, 'POST', f'{self.path}/{what}', b); book = lambda: {g['id'] for g in s.api(self.owner, 'GET', self.path)[1]['guests']}
        for g in all: do('block', guestId=g)
        self.assertEqual(book(), set()); self.assertEqual(do('unblock', letterId=a)[0], 400); self.assertEqual(book(), set())
        for g in all: do('unblock', guestId=g)
        self.assertEqual(book(), set(all)); do('block', letterId=a); self.assertEqual(book(), set(all))
        for g in all: self.assertEqual(do('unblock', guestId=g), (200, {'ok': True}))                      # by name nothing of the other block is lifted, and nothing is said of it
        self.assertEqual([s.api(w, 'GET', self.path)[0] for w in all.values()], [403, 200, 200])
        for g in all: do('block', guestId=g); do('unblock', guestId=g)
        self.assertEqual((s.api(self.ali, 'GET', self.path)[0], book()), (403, set(all)))
    def test_numbers_tell_nothing(self):
        """The number of the last news is the same for everybody. Finding a letter moves it on by one, whether its writer is blocked or not; the blocked one is told nothing."""
        s = self.s; all = self.others(); a = self.hide(anon=True)['id']; s.api(self.owner, 'POST', self.path + '/block', {'letterId': a}); steps = []; before = {g: s.api(w, 'GET', 'me')[1]['news'] for g, w in all.items()}
        for l in s.api(self.owner, 'GET', self.path)[1]['letters']: n = s.api(self.owner, 'GET', 'me')[1]['news']; s.api(self.owner, 'POST', f"{self.path}/letters/{l['id']}/open"); steps.append(s.api(self.owner, 'GET', 'me')[1]['news'] - n)
        self.assertEqual(steps, [1] * 4); self.assertEqual([len(s.api(w, 'GET', f'news?since={before[g]}&wait=0')[1]['events']) for g, w in all.items()], [0, 1, 1]); self.assertEqual(s.api(self.owner, 'GET', f'news?since={max(before.values())}&wait=0')[1]['events'], [])
    def test_waiting_message_tells_nothing(self):
        """Telegram did not answer, and meanwhile a writer without a name was blocked: his letter with a name is still told of, or the message would say who he is."""
        for how in ('refused', 'killed'):
            s = self.s; s.app.store.db.execute('DELETE FROM letters'); s.app.store.db.execute('DELETE FROM blocks'); s.app.store.db.execute('DELETE FROM outbox'); all = self.others(); a = self.hide(anon=True)['id']; b = bot.Bot(s.config, lambda *a: None); jobs = b.due(); self.assertEqual(len(jobs[0][2]), 4)
            s.api(self.owner, 'POST', self.path + '/block', {'letterId': a, 'removeLetters': True})
            if how == 'refused': b.send(jobs[0]); b.db.execute("UPDATE outbox SET due=0 WHERE state='new'"); b.pause = 0
            b.pool.shutdown(); b.db.close(); text, = self.told(); self.assertEqual(text, '3 ta xat yashirildi. Topasizmi?')
    def test_cleaning_tells_nothing(self):
        """A single letter without a name stays, whoever wrote it. A flood of them goes."""
        s = self.s; self.hide(anon=True); self.hide('brauzer', anon=True); self.hide('brauzer', anon=False, sign='Lola'); clean = lambda: s.api(self.owner, 'POST', self.path + '/clean')[1]['removed']; self.assertEqual((clean(), clean(), s.api(self.owner, 'GET', self.path)[1]['hidden']), (1, 0, 2))
        for i in range(9): self.hide(f'toshqin{i}', anon=True)
        self.assertEqual((clean(), s.api(self.owner, 'GET', self.path)[1]['hidden']), (10, 1))
    def test_sent_twice(self):
        """The answer was lost and he sends once more, with a name now: it stays the one letter, as it arrived first, and he is told."""
        l = self.hide(anon=True, cid='takroriy2'); self.assertNotIn('again', l); m = self.hide(anon=False, cid='takroriy2', text='Boshqacha'); self.assertEqual((m['id'], m['anon'], m['text'], m['again'], m['sign']), (l['id'], True, 'Salom!', True, '')); self.assertEqual(self.s.api(self.owner, 'GET', self.path)[1]['hidden'], 1)
    def test_account_is_shown(self):
        """With his name: the owner gets the account that Telegram has signed, not what somebody wrote about himself; other guests and the writer's friends do not."""
        s = self.s; l = self.hide(anon=False, open=True); want = {'name': 'Aliyor Valiyev', 'username': 'aliyor_v'}; self.assertEqual(self.told(), ['Alibek xat yashirdi. Topasizmi?'])
        room = s.api(self.owner, 'GET', self.path)[1]; self.assertEqual((room['letters'][0]['from']['account'], room['guests'][0]['account'], room['letters'][0]['anon']), (want, want, False)); self.assertEqual(s.api(self.owner, 'POST', f"{self.path}/letters/{l['id']}/open")[1]['from']['account'], want)
        s.person('begona', 'Begona'); text = json.dumps(self.all_seen('begona')); self.assertIn('Alibek', text); [self.assertNotIn(x, text) for x in ('Aliyor', 'aliyor_v', self.id, 'account')]
        now = tg(2, 'Aliyor', username='yangi_nom'); s.api(now, 'GET', 'me'); self.assertEqual(s.api(self.owner, 'GET', self.path)[1]['letters'][0]['from']['account'], {'name': 'Aliyor', 'username': 'yangi_nom'})
        s.api(tg(2, '\u2800', username='<b>'), 'GET', 'me'); self.assertNotIn('account', s.api(self.owner, 'GET', self.path)[1]['letters'][0]['from'])
    def test_account_only_when_he_was_told(self):
        """A page of before said nothing about accounts, and who writes without a name leaves none; nothing is kept of them either."""
        s = self.s; self.hide(); self.hide(anon=True); r = s.api(self.owner, 'GET', self.path)[1]; self.assertNotIn('account', json.dumps(r)); self.assertEqual(tuple(s.sql('SELECT tg_name, tg_username FROM users WHERE tg=2')[0]), ('', ''))
        self.hide(anon=False); r = s.api(self.owner, 'GET', self.path)[1]; self.assertEqual(['account' in l['from'] for l in r['letters']], [False, False, True]); self.assertIn('account', r['guests'][0]); s.api(self.ali, 'DELETE', 'me'); self.assertEqual(s.sql('SELECT COUNT(*) FROM users WHERE tg=2')[0][0], 0)
        self.hide('brauzer', anon=False, sign='Lola'); self.assertNotIn('account', json.dumps(s.api(self.owner, 'GET', self.path)[1]))
    def test_forms(self):
        s = self.s; [self.assertEqual(s.leave(self.ali, self.room, anon=x), (400, {'error': 'bad_request'})) for x in (1, 'true', [], {})]; own = s.leave(self.owner, self.room, anon=True)[1]; self.assertEqual((own['anon'], own['from']['name']), (False, 'Ega'))       # in his own room everybody knows him
        cid = 'takroriy1'; a = self.hide(anon=True, cid=cid); self.assertEqual(self.hide(anon=True, cid=cid)['id'], a['id']); self.hide('yangi', anon=True); self.assertEqual(s.sql("SELECT name FROM users WHERE tg IS NULL")[0][0], '')

class Strangers(unittest.TestCase):
    """What somebody with only the link, or a bad day, can do. Every test here failed before its rule existed."""
    def test_flood(self):
        with Running(TRUST_PROXY='1', IP_ROOM_LETTERS_HOUR='5', ROOM_LETTERS_HOUR='8') as s:
            room, other = s.person('egasi', room=True), s.person('boshqa', room=True); post = lambda i, ip, r=room: s.leave(f'yangi{i}', r, ip=ip)          # a new secret for every letter
            self.assertEqual([post(i, '10.0.5.5')[0] for i in range(7)], [200] * 5 + [429] * 2); self.assertEqual(post(8, '10.0.5.5')[1]['error'], 'room_busy'); self.assertEqual(post(9, '10.0.5.5', other)[0], 200)
            self.assertEqual([post(i, f'10.0.6.{i}')[0] for i in range(10, 15)], [200] * 3 + [429] * 2); st, e = post(16, '10.0.7.7'); self.assertEqual((st, e['error']), (429, 'room_busy')); self.assertGreater(e['retry'], 0)
            self.assertEqual(s.leave(tg(41, 'Dono'), room, ip='10.0.5.5')[0], 200); self.assertEqual(s.leave('egasi', room)[0], 200)                           # friends known through Telegram and the owner still can
            self.assertEqual(len(s.api('egasi', 'GET', f'rooms/{room}')[1]['letters']), 10)
        c = server.Config({}); self.assertTrue(0 < c.ip_room_hour < c.room_hour < c.max_letters_room and 0 < c.ip_people_hour <= 1000 and 0 < c.max_open_ip < c.max_connections / 4)          # and they are on by default
    def test_taking_back_does_not_reset_the_hour(self):
        with Running() as s:
            room = s.person('egasi', room=True); got = []
            for i in range(22):
                st, l = s.leave('qaytar', room); got.append(st)
                if st == 200: self.assertEqual(s.api('qaytar', 'DELETE', f"rooms/{room}/letters/{l['id']}")[0], 200)
            self.assertEqual(got, [200] * 20 + [429] * 2)
    def test_only_from_telegram(self):
        with Running() as s:
            room = s.person('egasi', room=True); path = f'rooms/{room}'; T = tg(42, 'Dono'); a = s.leave('brauzer', room)[1]; b = s.leave('brauzer', room)[1]; s.leave(T, room); s.leave('egasi', room); s.api('egasi', 'POST', f"{path}/letters/{b['id']}/open")
            self.assertEqual(s.api('brauzer', 'GET', path)[1]['canLeave'], True); r = s.api('egasi', 'POST', 'rooms', {'title': 'x', 'onlyTelegram': True})[1]; self.assertEqual((r['id'], r['onlyTelegram'], r['canLeave']), (room, True, True))
            self.assertEqual(s.leave('brauzer2', room), (403, {'error': 'only_telegram'})); self.assertEqual(s.sql('SELECT COUNT(*) FROM users WHERE secret IS NOT NULL')[0][0], 2); self.assertEqual(s.api('brauzer2', 'GET', path)[1]['canLeave'], False)
            self.assertEqual(s.api('egasi', 'POST', 'rooms', {'title': 'y'})[1]['onlyTelegram'], True)                                                       # an ordinary change of the title keeps it
            self.assertEqual((s.leave(T, room)[0], s.api(T, 'GET', path)[1]['canLeave'], s.leave('egasi', room)[0]), (200, True, 200))
            self.assertEqual(s.api('brauzer', 'POST', path + '/clean')[0], 403); self.assertEqual(s.api('egasi', 'POST', path + '/clean'), (200, {'ok': True, 'removed': 1})); left = [x['id'] for x in s.api('egasi', 'GET', path)[1]['letters']]; self.assertEqual((len(left), a['id'] in left, b['id'] in left), (5, False, True))
            self.assertEqual(s.api('egasi', 'POST', 'rooms', {'onlyTelegram': 'x'})[0], 400); s.api('egasi', 'POST', 'rooms', {'onlyTelegram': False}); self.assertEqual(s.leave('brauzer2', room)[0], 200)
        with Running(BOT_TOKEN='') as s: s.person('egasi', room=True); self.assertEqual(s.api('egasi', 'POST', 'rooms', {'onlyTelegram': True}), (400, {'error': 'telegram_off'}))
    def test_blocked_learns_nothing(self):
        with Running() as s:
            room = s.person('egasi', room=True); path = f'rooms/{room}'; bad = s.person('yomon')['id']; s.person('dost'); one, two = (s.leave('yomon', room, cid=f'raqam{i}aaaa')[1] for i in range(2)); f = s.leave('dost', room, 'ochiq gap', open=True)[1]; s.api('egasi', 'POST', f"{path}/letters/{f['id']}/open")
            since = s.api('yomon', 'GET', 'me')[1]['news']; s.api('egasi', 'POST', path + '/block', {'guestId': bad})
            for l in (one, two, f): self.assertEqual(s.api('yomon', 'POST', f"{path}/letters/{l['id']}/open"), (404, {'error': 'no_letter'}))
            self.assertEqual(s.leave('yomon', room, cid='raqam0aaaa'), (403, {'error': 'blocked'})); self.assertEqual(s.api('yomon', 'DELETE', f"{path}/letters/{one['id']}"), (403, {'error': 'not_owner'}))
            self.assertEqual(s.api('egasi', 'POST', f"{path}/letters/{one['id']}/open")[0], 200); self.assertEqual(s.api('yomon', 'GET', f'news?since={since}&wait=0')[1]['events'], [])
            s.api('egasi', 'POST', path + '/block', {'guestId': bad, 'removeLetters': True}); self.assertEqual(s.sql('SELECT COUNT(*) FROM news WHERE letter IN (?,?)', one['id'], two['id'])[0][0], 0)
    def test_writer_takes_back(self):
        with Running() as s:
            room = s.person('egasi', room=True); path = f'rooms/{room}'; a, b = (s.leave('dost', room)[1] for _ in range(2)); s.api('egasi', 'POST', f"{path}/letters/{b['id']}/open")
            self.assertEqual(s.api('begona', 'DELETE', f"{path}/letters/{a['id']}"), (403, {'error': 'not_owner'})); self.assertEqual(s.api('dost', 'DELETE', f"{path}/letters/{b['id']}"), (403, {'error': 'not_owner'}))       # what was found belongs to the owner
            self.assertEqual(s.api('dost', 'DELETE', f"{path}/letters/{a['id']}"), (200, {'ok': True})); self.assertEqual(s.api('egasi', 'POST', f"{path}/letters/{a['id']}/open")[0], 404); self.assertEqual(s.api('egasi', 'GET', 'news?since=0&wait=0')[1]['events'][0]['letterId'], b['id'])
    def test_new_link(self):
        with Running() as s:
            room = s.person('egasi', room=True); bad = s.person('yomon')['id']; s.leave('yomon', room); s.api('egasi', 'POST', f'rooms/{room}/block', {'guestId': bad}); a = s.leave('dost', room, 'eski')[1]
            self.assertEqual(s.api('dost', 'POST', f'rooms/{room}/newlink')[0], 403); st, r = s.api('egasi', 'POST', f'rooms/{room}/newlink'); new = r['id']; self.assertEqual((st, new != room, len(new) >= 22, len(r['letters']), r['title']), (200, True, True, 2, 'Xona'))
            self.assertEqual(s.api('dost', 'GET', f'rooms/{room}'), (404, {'error': 'no_room'})); self.assertEqual(s.leave('dost', room)[0], 404); self.assertEqual(s.api('egasi', 'GET', 'me')[1]['roomId'], new); self.assertEqual(s.leave('yomon', new)[0], 403)
            self.assertEqual({x['roomId'] for x in s.api('egasi', 'GET', 'news?since=0&wait=0')[1]['events']}, {new}); b = s.leave('mehmon', new)[1]; [s.api('egasi', 'POST', f"rooms/{new}/letters/{x['id']}/open") for x in (a, b)]
            self.assertEqual([x['roomId'] for x in s.api('dost', 'GET', 'news?since=0&wait=0')[1]['events']], ['']); self.assertEqual([x['roomId'] for x in s.api('mehmon', 'GET', 'news?since=0&wait=0')[1]['events']], [new])       # a finder's news does not carry the new link to those who had the old one
            self.assertEqual(s.sql('PRAGMA foreign_key_check'), [])
    def test_forget_me(self):
        with Running() as s:
            room = s.person('egasi', room=True); s.leave('dost', room); other = s.person('dost', room=True); s.leave('egasi', other, 'meniki'); s.leave('uchinchi', other); T = tg(43, 'Yomon'); bad = s.person(T, 'Yomon')['id']; s.api('dost', 'POST', f'rooms/{other}/block', {'guestId': bad})
            self.assertEqual(s.api('egasi', 'DELETE', 'me'), (200, {'ok': True})); self.assertEqual(s.api('dost', 'GET', f'rooms/{room}')[0], 404); me = s.api('egasi', 'GET', 'me')[1]; self.assertEqual((me['name'], me['avatar'], me['roomId']), ('', None, None))
            self.assertEqual([x['from']['name'] for x in s.api('dost', 'GET', f'rooms/{other}')[1]['letters']], ['D.']); self.assertEqual(s.sql("SELECT COUNT(*) FROM users WHERE name='egasi'")[0][0] + s.sql('SELECT COUNT(*) FROM letters WHERE room=?', room)[0][0], 0); self.assertEqual(s.sql('PRAGMA foreign_key_check'), [])
            self.assertEqual(s.api(T, 'DELETE', 'me')[0], 200); self.assertEqual(s.api(T, 'GET', 'me')[1]['name'], ''); self.assertEqual(s.leave(T, other), (403, {'error': 'blocked'}))                              # no way round a block
    def test_guest_book_for_strangers(self):
        with Running() as s:
            rooms = [s.person(f'egasi{i}', room=True) for i in range(2)]; T = tg(44, 'Madina'); real = s.person(T, 'Madina')['id']; ids = []
            for i, room in enumerate(rooms):
                s.leave(T, room, 'maxfiy'); path = f'rooms/{room}'; self.assertEqual(s.api('begona', 'GET', path)[1]['guests'], []); l = s.leave(T, room, 'hammaga', open=True)[1]; self.assertEqual(s.api('begona', 'GET', path)[1]['guests'], [])
                s.api(f'egasi{i}', 'POST', f"{path}/letters/{l['id']}/open"); r = s.api('begona', 'GET', path)[1]; self.assertEqual([(g['name'], g['at']) for g in r['guests']], [('Madina', None)]); again = s.api('begona', 'POST', f"{path}/letters/{l['id']}/open")[1]; ids += [r['guests'][0]['id'], r['letters'][0]['from']['id'], again['from']['id']]
                o = s.api(f'egasi{i}', 'GET', path)[1]; self.assertEqual((o['guests'][0]['id'], o['guests'][0]['at'] > 0, o['letters'][0]['from']['id']), (real, True, real)); self.assertEqual({x['from']['id'] for x in s.api(T, 'GET', path)[1]['letters']}, {real})
            self.assertNotIn(real, ids); self.assertEqual((len(set(ids[:3])), len(set(ids))), (1, 2))                 # one id inside a room, another one in the next
    def test_new_people_and_old_ones(self):
        with Running(TRUST_PROXY='1', IP_PEOPLE_HOUR='3') as s:
            new = lambda n, ip='10.0.8.8': s.api(n, 'POST', 'me', {'name': 'x'}, ip)[0]; self.assertEqual([new(f'n{i}') for i in range(5)], [200] * 3 + [429] * 2); self.assertEqual(s.api('n9', 'POST', 'rooms', {}, '10.0.8.8')[0], 429); self.assertEqual((new('n0'), new('n4', '10.0.8.9'), new(tg(45))), (200, 200, 200))
            big = {('k%02d' % i) + 'x' * 21: 'a' * 32 for i in range(24)}; self.assertEqual(s.api('n0', 'POST', 'me', {'name': 'x', 'avatar': big}, '10.0.8.8'), (400, {'error': 'bad_avatar'}))
        with Running() as s:
            for n in ('ketgan', 'yozgan', 'yangi', 'bezatgan'): s.person(n)
            full, empty, dressed = s.person('xonali', room=True), s.api('bosh', 'POST', 'rooms', {})[1]['id'], s.api('bezatgan', 'POST', 'rooms', {})[1]['id']; s.leave('yozgan', full); s.person(tg(46), 'Tg'); self.assertIn('', {x[0] for x in s.sql('SELECT name FROM users')}); s.sql("UPDATE users SET made=made-? WHERE name<>'yangi'", 15 * 86400000); s.sql('UPDATE rooms SET made=made-?', 31 * 86400000)
            s.app.store.tidy(); self.assertEqual({x[0] for x in s.sql('SELECT name FROM users')}, {'ketgan', 'yozgan', 'yangi', 'bezatgan', 'xonali', 'Tg'}); self.assertEqual({x[0] for x in s.sql('SELECT id FROM rooms')}, {full, dressed})
    def test_deleted_is_gone(self):
        with Running() as s:
            room = s.person('egasi', room=True); l = s.leave('dost', room, 'OCHIRILADIGAN-SIR')[1]; s.api('egasi', 'DELETE', f"rooms/{room}/letters/{l['id']}"); s.app.store.tidy()
            for x in ('', '-wal'): self.assertNotIn(b'OCHIRILADIGAN', open(s.config.db + x, 'rb').read())
    def test_names_that_show_nothing(self):
        with Running() as s:
            for n in ('\u034f', '\ufe00', '\U000e0100', '\u17b4', '\u3164', '\u2800', '\u200d', '...', '\u0301', '\u2065'): self.assertEqual(s.api('nomsiz', 'POST', 'me', {'name': n}), (400, {'error': 'name_empty'}), ascii(n))
            for n in ('Ali', '7', 'Ўғил', '\U0001F385', '\U0001F469\U0001F3FD\u200d\U0001F4BB', '\U0001F3F3\ufe0f\u200d\U0001F308', '\u2764\ufe0f', '\U0001FAE0', 'A.B.'): self.assertEqual(s.api('nomli', 'POST', 'me', {'name': n})[1].get('name'), n, ascii(n))
            self.assertEqual(s.api(tg(47, '\u3164'), 'GET', 'me')[1]['name'], ''); room = s.person('egasi', room=True); marks = lambda t: sum(c in '\u0310\u0312\u0313' for c in s.leave('minora', room, t)[1]['text'])
            self.assertEqual((marks('z' + '\u0310\u0312\u0313\u200d' * 70), marks('\U0001F385' + '\u0310\u0312\u0313\u200d' * 70)), (3, 3)); self.assertEqual(s.leave('minora', room, 'a\u200db')[1]['text'], 'ab')
    def test_addresses(self):
        a = server.App(server.Config({'TRUST_PROXY': '1'}))
        def of(ip): r = server.Request(); r.headers = {'x-forwarded-for': ip}; return a.caller(r, None)
        self.assertEqual(len({of(f'2001:db8::{i:x}:1:2:3') for i in range(1, 9)}), 1); self.assertEqual(of('2001:db8:0:0:9::1'), of('2001:db8::5:0:0:7')); self.assertNotEqual(of('2001:db8:1:2::1'), of('2001:db8:1:3::1')); self.assertEqual(of('::ffff:10.1.2.3'), of('10.1.2.3')); self.assertEqual(of('x' * 60), of('nonsense'))
        for t in (a.thread, a.disk): t.shutdown()
    def test_one_address_cannot_hold_everything(self):
        def line(s, ip, body=b'{', path='/api/me', n=8000): c = socket.create_connection(('127.0.0.1', s.port), 5); c.sendall(f"POST {path} HTTP/1.1\r\nHost: x\r\nX-Forwarded-For: {ip}\r\nX-Guest: {secret('sekin')}\r\nContent-Length: {n}\r\n\r\n".encode() + body); return c
        def answer(c, t=3):
            c.settimeout(t)
            try: return c.recv(300)[9:12]
            except socket.timeout: return 'waits'
        with Running(TRUST_PROXY='1', MAX_OPEN_IP='3') as s:
            s.config.body_seconds = 1.5; slow = [line(s, '10.0.5.1') for _ in range(3)]; time.sleep(.2); more = line(s, '10.0.5.1'); self.assertEqual(answer(more), b'429'); self.assertEqual(s.api('halol', 'GET', 'me', ip='10.0.5.2')[0], 200)          # the fourth is refused, others are not
            self.assertEqual([answer(c) for c in slow], [b''] * 3); self.assertEqual(s.api('halol', 'GET', 'me', ip='10.0.5.1')[0], 200); time.sleep(.1); self.assertEqual(s.app.busy, {}); [c.close() for c in slow + [more]]               # soon cut off, and forgotten
        with Running(TRUST_PROXY='1', MAX_API_IP='2') as s:                                                                                                  # questions of one address that are being answered; waiting for news does not count
            s.config.body_seconds = 1.5; slow = [line(s, '10.0.6.1') for _ in range(2)]; time.sleep(.2); st, h, d = s.raw('GET', '/api/me', None, {'X-Guest': secret('a'), 'X-Forwarded-For': '10.0.6.1'}); self.assertEqual((st, json.loads(d)), (429, {'error': 'too_fast', 'retry': 3}))
            self.assertEqual([s.raw('GET', x, None, {'X-Guest': secret('a'), 'X-Forwarded-For': '10.0.6.1'})[0] for x in ('/', '/api/hello', '/api/news?wait=0')], [200, 200, 200]); self.assertEqual(s.api('halol', 'GET', 'me', ip='10.0.6.2')[0], 200)
            self.assertEqual([answer(c) for c in slow], [b''] * 2); self.assertEqual(s.api('halol', 'GET', 'me', ip='10.0.6.1')[0], 200); time.sleep(.1); self.assertEqual(s.app.busy, {}); [c.close() for c in slow]
        with Running(TRUST_PROXY='1', IP_RATE='0.1') as s:                                                                                                   # the limit comes before the body
            self.assertEqual([s.raw('POST', '/api/me', b'{}', {'X-Forwarded-For': '10.0.5.3'})[0] for _ in range(2)], [401, 429]); c = line(s, '10.0.5.3'); self.assertEqual(answer(c), b'429'); c.close()
    def test_files_and_hello_limits(self):
        with Running(IP_RATE='1') as s:
            self.assertEqual({s.raw('GET', '/api/me', None, {'X-Guest': secret('a')})[0] for _ in range(15)}, {200, 429}); self.assertEqual({s.raw('GET', '/api/hello')[0] for _ in range(20)}, {200})         # refused hello would send the page into its trial mode
            got = [s.raw('GET', '/') for _ in range(300)]; self.assertEqual((got[0][0], got[-1][0]), (200, 429)); self.assertIn('retry-after', got[-1][1])
            for _ in range(5): st, h, d = s.raw('GET', '/', None, {'Accept': 'text/html,*/*'})
            self.assertEqual((st, 'refresh' in h), (429, False)); self.assertIn('text/html', h['content-type']); self.assertIn('Hozir juda gavjum'.encode(), d); self.assertIn(b'location.reload(), %d000)' % int(h['retry-after']), d); self.assertNotIn('content-security-policy', h)      # a person sees words, and the page comes by itself, also with a # in its address
    def test_page_runs_only_its_own_scripts(self):
        with Running() as s:
            code = '{"imports":{}}', 'var a = 1;\n// o‘zim'
            with open(os.path.join(s.config.web, 'index.html'), 'wb') as f: f.write(f'<!doctype html><script type="importmap">{code[0]}</script><script src="a.js"></script><script>{code[1]}</script>'.encode())
            csp = {k: v for k, _, v in (x.strip().partition(' ') for x in s.raw('GET', '/')[1]['content-security-policy'].split(';'))}; self.assertNotIn("'unsafe-inline'", csp['script-src'])
            for c in code: self.assertIn("'sha256-" + base64.b64encode(hashlib.sha256(c.encode()).digest()).decode() + "'", csp['script-src'])
            self.assertEqual(csp['script-src'].count('sha256-'), 2); cdn = [x for x in csp['script-src'].split() if 'jsdelivr' in x]; self.assertEqual(cdn, ['https://cdn.jsdelivr.net/npm/three@0.180.0/'])
    def test_key_in_authorization(self):
        with Running() as s:
            me = s.person('kalit')['id']; get = lambda **h: s.raw('GET', '/api/me', None, h); st, _, d = get(Authorization='guest ' + secret('kalit')); self.assertEqual((st, json.loads(d)['id']), (200, me)); self.assertEqual(get(Authorization='guest x')[0], 401)
    def test_old_database(self):
        """A database of the first version gets the new columns, and keeps everything."""
        with tempfile.TemporaryDirectory() as d:
            with contextlib.closing(sqlite3.connect(d + '/r.db')) as db: db.executescript(re.sub(r',\s*only_tg.*?seen INTEGER NOT NULL DEFAULT 0', '', OLD_SCHEMA) + "INSERT INTO users(id,name,made) VALUES('uaaaaaa','Ega',1); INSERT INTO rooms VALUES('ROOMAA','uaaaaaa','T','N','yangi-yil',1);"); self.assertEqual(len(db.execute('PRAGMA table_info(rooms)').fetchall()), 6)
            for _ in range(2):
                with contextlib.closing(server.open_db(d + '/r.db')) as db: r = db.execute('SELECT * FROM rooms').fetchone(); self.assertEqual((r['title'], r['only_tg'], r['linked'], r['seen'], r['theme']), ('T', 0, 0, 0, 'yangi-yil-2027'))

class Makers(unittest.TestCase):
    """Bad days of the people who run it."""
    def run_it(self, db, *args, name='server.py'):
        with contextlib.closing(socket.socket()) as x: x.bind(('127.0.0.1', 0)); port = x.getsockname()[1]
        p = subprocess.run([sys.executable, os.path.join(HERE, name), *args], env={**os.environ, 'PORT': str(port), 'DB_PATH': db, 'BOT_TOKEN': TOKEN, 'TELEGRAM_API': 'http://127.0.0.1:9'}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=20); return p.returncode, p.stdout.decode()
    def test_copy_while_everything_is_stopped(self):
        with tempfile.TemporaryDirectory() as d:
            with contextlib.closing(server.open_db(d + '/r.db')) as db: db.execute("INSERT INTO users(id,name,made) VALUES('uaaaaaa','Ega',1)"); db.execute('PRAGMA wal_checkpoint(TRUNCATE)')
            for x in ('-wal', '-shm'):                                                                     # so it is on Linux after a clean stop
                if os.path.exists(d + '/r.db' + x): os.remove(d + '/r.db' + x)
            code, out = self.run_it(d + '/r.db', '--backup', d + '/copy'); self.assertEqual(code, 0, out)
            with contextlib.closing(sqlite3.connect(out.strip())) as db: self.assertEqual(db.execute('SELECT name FROM users').fetchall(), [('Ega',)])
            self.assertNotEqual(self.run_it(d + '/none.db', '--backup', d + '/copy')[0], 0); self.assertFalse(os.path.exists(d + '/none.db'))
    @unittest.skipIf(os.geteuid() == 0, 'root may read everything')
    def test_database_with_wrong_rights(self):
        with tempfile.TemporaryDirectory() as d:
            os.mkdir(d + '/closed', 0o500); server.open_db(d + '/r.db').close(); os.chmod(d + '/r.db', 0)              # as after "sudo cp" of the nightly copy
            for name in ('server.py', 'bot.py'):
                for db in (d + '/closed/data/r.db', d + '/r.db'): code, out = self.run_it(db, name=name); self.assertEqual(code, 1); self.assertIn('cannot open the database ' + db, out); self.assertNotIn('Traceback', out); self.assertNotIn('listen', out)
    def test_full_disk(self):
        with Running() as s, contextlib.redirect_stderr(io.StringIO()) as err:
            room = s.person('egasi', room=True); s.sql('PRAGMA max_page_count=%d' % (s.sql('PRAGMA page_count')[0][0] + 2)); got = [s.leave(f'd{i}', room, 'x' * 300) for i in range(40)]
            self.assertEqual(got[-1], (503, {'error': 'busy'})); self.assertIn('database or disk is full', err.getvalue()); self.assertNotIn('rollback', err.getvalue()); s.sql('PRAGMA max_page_count=100000'); self.assertEqual(s.leave('d99', room)[0], 200)       # room again: it goes on by itself

def parts(raw, kind):
    """What a form with a file says: {field: its words, or the bytes of the file}"""
    out = {}
    for x in raw.split(b'--' + kind.split('boundary=')[1].encode())[1:-1]: head, _, body = x[2:-2].partition(b'\r\n\r\n'); out[re.search(rb'name="(\w+)"', head)[1].decode()] = body if b'filename' in head else body.decode()
    return out

class FakeTelegram(http.server.ThreadingHTTPServer):
    daemon_threads = True
    def __init__(self):
        fake = self; self.sent, self.answers, self.updates, self.times, self.other = [], [], [], [], []; self.refuse, self.chats, self.photos, self.slow = {}, {}, {}, 0
        class H(http.server.BaseHTTPRequestHandler):
            protocol_version = 'HTTP/1.1'
            def do_GET(self):
                fake.other.append(('file', self.path)); data = fake.photos.get(self.path.rpartition('/')[2]) if self.path.startswith(f'/file/bot{TOKEN}/photos/') else None; status = 200 if data else 404
                if 'file' in fake.refuse: status, data = fake.refuse['file'], b'{}'
                cut = (data or b'').endswith(b'CUT'); self.send_response(status); self.send_header('Content-Length', str(len(data or b'') + 5000 * cut)); self.end_headers(); self.close_connection = cut
                with contextlib.suppress(OSError):
                    if (data or b'').endswith(b'DRIP'): [(self.wfile.write(bytes([x])), self.wfile.flush(), time.sleep(.1)) for x in data]
                    else: self.wfile.write(data or b'')
            def do_POST(self):
                raw = self.rfile.read(int(self.headers['Content-Length'])); b = json.loads(raw) if 'json' in self.headers['Content-Type'] else parts(raw, self.headers['Content-Type']); token, method = self.path.split('/')[1:]; status, out = 200, {'ok': True, 'result': {}}
                if token != 'bot' + TOKEN: status, out = 401, {'ok': False}
                elif method == 'getUpdates':
                    fake.updates = [u for u in fake.updates if u['update_id'] >= b['offset']]; out['result'] = fake.updates
                    if not fake.updates: time.sleep(.05)
                elif method == 'sendMessage':
                    fake.times.append(time.monotonic()); status, extra = fake.answers.pop(0) if fake.answers else (200, {})
                    if status == 200: fake.sent.append(b)
                    else: out = {'ok': False, 'error_code': status, 'description': extra.get('about', ''), 'parameters': extra}
                elif method in fake.refuse: status, extra = fake.refuse[method]; out = {'ok': False, 'error_code': status, 'description': extra.get('about', ''), 'parameters': extra}
                elif method == 'getChat':
                    fake.other.append((method, b)); out['result'] = fake.chats.get(b['chat_id'])
                    if not out['result']: status, out = 400, {'ok': False, 'description': 'Bad Request: chat not found'}
                elif method == 'getUserProfilePhotos':
                    fake.other.append((method, b)); n = str(b['user_id']); out['result'] = {'total_count': int(n in fake.photos), 'photos': [[{'file_id': f'{w}:{n}', 'width': w, 'height': w} for w in (640, 160, 320)]] if n in fake.photos else []}
                    if n not in fake.photos and not any(c == b['user_id'] for c in fake.chats): status, out = 400, {'ok': False, 'description': 'Bad Request: user not found'}
                elif method == 'sendPhoto': time.sleep(fake.slow); fake.other.append((method, b)); out['result'] = {'message_id': 5, 'photo': [{'file_id': 'small', 'width': 90, 'height': 160}, {'file_id': f'P{len(fake.other)}', 'width': 720, 'height': 1280}, {'file_id': 'middle', 'width': 320, 'height': 569}]}
                elif method == 'savePreparedInlineMessage': fake.other.append((method, b)); out['result'] = {'id': f'ready{len(fake.other)}', 'expiration_date': 1}
                elif method == 'getFile': fake.other.append((method, b)); out['result'] = {'file_path': 'photos/' + b['file_id'].split(':')[1]}
                else: fake.other.append((method, b))
                d = json.dumps(out).encode(); self.send_response(status); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
            def log_message(self, *a): pass
        super().__init__(('127.0.0.1', 0), H); self.url = f'http://127.0.0.1:{self.server_address[1]}'; threading.Thread(target=self.serve_forever, daemon=True).start()

class Pictures(unittest.TestCase):
    """The picture of a letter: into a chat or a channel, into his own chat, onto his phone. Only for the two people of the letter, once it is found."""
    JPEG = b'\xff\xd8\xff\xe0' + bytes(range(256)) * 1200 + b'\xff\xd9'             # about as large as the real ones
    def setUp(self):
        self.tg = FakeTelegram(); self.s = s = Running(TELEGRAM_API=self.tg.url); s.__enter__(); self.owner, self.guest, self.other = tg(1, 'Ega'), tg(2, 'Malika', username='malika_uz'), tg(3, 'Begona'); self.room = s.person(self.owner, 'Ega', room=True)
        for p, name in ((self.guest, 'Malika'), (self.other, 'Begona')): s.person(p, name)
        self.l = s.leave(self.guest, self.room, 'Sirli gap', anon=False)[1]['id']; self.err, sys.stderr = sys.stderr, io.StringIO()
    def tearDown(self): sys.stderr = self.err; self.s.__exit__(); self.tg.shutdown(); self.tg.server_close()
    def find(self, letter=None): self.assertEqual(self.s.api(self.owner, 'POST', f'rooms/{self.room}/letters/{letter or self.l}/open')[0], 200)
    def send(self, who, kind='post', letter=None, data=None, room=None):
        st, _, d = self.s.raw('POST', f'/api/rooms/{room or self.room}/letters/{letter or self.l}/card/{kind}', self.JPEG if data is None else data, {'Content-Type': 'image/jpeg', **({'X-Guest': secret(who)} if isinstance(who, str) else {'Authorization': 'tma ' + who['tg']} if who else {})}); return st, json.loads(d)
    def said(self, method): return [b for m, b in self.tg.other if m == method]

    def test_into_a_channel(self):
        self.assertEqual(self.send(self.owner), (404, {'error': 'no_letter'})); self.assertEqual(self.send(self.guest)[0], 404); self.assertEqual(self.tg.other, [])      # not found yet: he would give away what is hidden
        self.find(); st, got = self.send(self.owner); self.assertEqual((st, got['sent'], set(got)), (200, True, {'sent', 'id'})); photo, = self.said('sendPhoto'); ready, = self.said('savePreparedInlineMessage'); self.assertTrue(got['id'].startswith('ready'))
        self.assertEqual((photo['chat_id'], photo['photo'], photo['disable_notification']), ('1', self.JPEG, 'true')); r = ready['result']; self.assertEqual((ready['user_id'], r['type'], r['photo_file_id'], ready['allow_channel_chats']), (1, 'photo', 'P1', True))        # the largest one
        button = {'inline_keyboard': [[{'text': 'Xat yashirish', 'url': f'https://t.me/xona_test_bot?startapp=r_{self.room}'}]]}; self.assertEqual((json.loads(photo['reply_markup']), r['reply_markup'], r['caption']), (button, button, photo['caption'])); self.assertIn('Xonamdan xat topdim', r['caption'])
        for x in ('Sirli', 'Malika', 'malika_uz', self.l): self.assertNotIn(x, json.dumps(ready) + photo['caption'] + photo['reply_markup'])
        self.send(self.owner); self.assertEqual((len(self.said('sendPhoto')), len(self.said('savePreparedInlineMessage'))), (1, 2))       # pressed again: his chat does not fill up
    def test_the_channel_goes_along(self):
        """The game's own channel stands under every picture that goes into a chat, whoever sends it; without one nothing changes (test_into_a_channel)."""
        c = self.s.app.c; self.addCleanup(setattr, c, 'channel', c.channel); self.find(); c.channel = 'momiq_games'; hello = self.s.api(None, 'GET', 'hello')[1]; self.assertEqual(hello['channel'], 'momiq_games')
        for n, (who, lang, first, second) in enumerate(((self.owner, 'uz', 'Xat yashirish', 'Momiq kanali'), (self.owner, 'ru', 'Спрятать письмо', 'Канал Momiq'), (self.guest, 'en', None, 'Momiq channel'))):
            self.s.api(who, 'POST', 'me/lang', {'lang': lang}); self.assertEqual(self.send(who)[0], 200); r = self.said('savePreparedInlineMessage')[n]['result']; rows = r['reply_markup']['inline_keyboard']
            self.assertEqual(rows[1:], [[{'text': second, 'url': 'https://t.me/momiq_games'}]]); self.assertEqual(json.loads(self.said('sendPhoto')[n]['reply_markup']), r['reply_markup']); self.assertIn('t.me/xona_test_bot', rows[0][0]['url'])
            if first: self.assertEqual(rows[0][0]['text'], first)
        self.send(self.owner, 'story'); self.assertNotIn('momiq_games', self.said('sendPhoto')[-1]['caption'])          # the one for Instagram: a second link there would only be in the way
    def test_how_the_channel_is_written(self):
        for raw, name in (('', ''), ('momiq_games', 'momiq_games'), ('@momiq_games', 'momiq_games'), (' https://t.me/momiq_games/ ', 'momiq_games'), ('t.me/momiq_games', 'momiq_games')): self.assertEqual(server.Config({'CHANNEL': raw}).channel, name)
        self.assertIsNone(self.s.api(None, 'GET', 'hello')[1]['channel'])
        for bad in ('https://t.me/+AbCdEfGh', 'momiq games', 'https://example.com/x', '1abc', 'abc', '<b>momiq'):
            with self.assertRaisesRegex(SystemExit, 'CHANNEL looks wrong'): server.Config({'CHANNEL': bad})
    def test_whoever_wrote_it(self):
        self.find(); self.s.api(self.guest, 'POST', 'me/lang', {'lang': 'ru'}); st, got = self.send(self.guest); photo, = self.said('sendPhoto'); self.assertEqual((st, photo['chat_id']), (200, '2')); self.assertIn('Моё письмо нашли', photo['caption'])
        self.assertNotIn(self.room, json.dumps(got) + photo['caption'] + photo['reply_markup']); self.assertIn('https://t.me/xona_test_bot"', photo['reply_markup'])         # another person's room is not advertised by him, and he has none yet
        own = self.s.api(self.guest, 'POST', 'rooms', {'title': 'x', 'note': 'y'})[1]['id']; self.send(self.guest, data=self.JPEG[:-2] + b'x\xff\xd9'); self.assertIn('r_' + own, self.said('sendPhoto')[-1]['reply_markup'])
    def test_nobody_else(self):
        secret_one = self.s.leave(self.other, self.room, 'Anonim gap', anon=True)[1]['id']; self.find(); self.find(secret_one)
        for who, letter in ((self.other, None), (self.guest, secret_one)):
            for kind in ('post', 'story', 'file'): self.assertEqual(self.send(who, kind, letter), (404, {'error': 'no_letter'}))
        self.assertEqual(self.send('mehmon'), (403, {'error': 'only_telegram'})); self.assertEqual(self.send(None)[0], 401); self.assertEqual(self.send(self.owner, room='A' * 22)[0], 404); self.assertEqual(self.send(self.owner, kind='other')[0], 413); self.assertEqual(self.tg.other, [])
        self.assertEqual(self.send(self.owner, letter=secret_one)[0], 200); all_ = json.dumps([{k: v for k, v in b.items() if k != 'photo'} for _, b in self.tg.other]); [self.assertNotIn(x, all_) for x in ('Begona', 'Anonim gap', secret_one)]
        self.assertEqual(self.send(self.other, letter=secret_one), (404, {'error': 'no_letter'}))                # his own, but without a name: showing it would tell whose it was
        self.s.api(self.owner, 'POST', f'rooms/{self.room}/block', {'letterId': self.l}); self.assertEqual(self.send(self.guest)[0], 404)
    def test_the_way_into_his_room(self):
        """The invitation: a picture without a letter, for a story. Only the owner of the room sends it out, and nothing of anybody's letter goes along."""
        def go(who, kind='file', room=None, data=None):
            st, _, d = self.s.raw('POST', f'/api/rooms/{room or self.room}/card/{kind}', data or self.JPEG, {'Content-Type': 'image/jpeg', **({'X-Guest': secret(who)} if isinstance(who, str) else {'Authorization': 'tma ' + who['tg']} if who else {})}); return st, json.loads(d or b'{}')
        st, got = go(self.owner); self.assertEqual(st, 200); self.assertRegex(got['url'], r'^/card/[A-Za-z0-9_-]{32}\.jpg$'); self.assertEqual(self.s.raw('GET', got['url'])[2], self.JPEG); self.assertEqual(self.tg.other, [])      # nobody needs to have found anything
        st, got = go(self.owner, 'story'); photo, = self.said('sendPhoto'); self.assertEqual((st, got, photo['chat_id'], photo['photo']), (200, {'sent': True}, '1', self.JPEG)); self.assertIn(self.room, photo['caption']); [self.assertNotIn(x, photo['caption']) for x in ('Sirli', 'Malika', self.l)]
        for who in (self.guest, self.other): self.assertEqual(go(who), (403, {'error': 'not_owner'}))
        self.assertEqual(go('mehmon'), (403, {'error': 'only_telegram'})); self.assertEqual(go(None)[0], 401); self.assertEqual(go(self.owner, room='A' * 22)[0], 404); self.assertEqual(go(self.owner, 'post')[0], 413); self.assertEqual(go(self.owner, data=b'<html>')[0], 400)
        self.assertEqual(len(self.tg.other), 1)
    def test_only_pictures(self):
        self.find()
        for data in (b'', b'<html>', b'\x89PNG\r\n\x1a\n' + b'0' * 500, self.JPEG[:-2], b'{"a":1}'): self.assertEqual(self.send(self.owner, data=data), (400, {'error': 'bad_request'}))
        with contextlib.suppress(OSError): self.assertEqual(self.send(self.owner, data=self.JPEG * 4)[0], 413)
        self.assertEqual(self.s.raw('POST', '/api/me', self.JPEG, {'Authorization': 'tma ' + self.owner['tg']})[0], 413)      # nowhere else is anything large taken
        self.assertEqual(self.tg.other, []); got = [self.send(self.owner, 'file')[0] for _ in range(33)]; self.assertEqual((got[:29], got[-1]), ([200] * 29, 429))
    def test_for_his_phone(self):
        self.find(); st, got = self.send(self.owner, 'file'); self.assertEqual(st, 200); self.assertRegex(got['url'], r'^/card/[A-Za-z0-9_-]{32}\.jpg$')
        for verb, body in (('HEAD', b''), ('GET', self.JPEG), ('GET', self.JPEG)): st, h, d = self.s.raw(verb, got['url']); self.assertEqual((st, d, h['content-type'], h['content-length'], h['access-control-allow-origin'], h['x-content-type-options']), (200, body, 'image/jpeg', str(len(self.JPEG)), 'https://web.telegram.org', 'nosniff')); self.assertIn('attachment', h['content-disposition']); self.assertIn('no-store', h['cache-control'])
        for bad in (got['url'][:-5] + 'x.jpg', '/card/', '/card/../server.py', got['url'] + '/'): self.assertEqual(self.s.raw('GET', bad)[0], 404)
        self.assertEqual(self.s.raw('POST', got['url'], b'x')[0], 404); c = self.s.app.cards; c.files = {k: (v[0], time.monotonic() - 1, v[2]) for k, v in c.files.items()}; self.assertEqual(self.s.raw('GET', got['url'])[0], 404); self.assertEqual(self.tg.other, [])
    def test_into_his_own_chat(self):
        self.find(); self.s.api(self.owner, 'POST', 'me/lang', {'lang': 'en'}); self.assertEqual(self.send(self.owner, 'story'), (200, {'sent': True})); photo, = self.said('sendPhoto'); self.assertEqual(photo['chat_id'], '1'); self.assertIn('startapp=r_' + self.room, photo['caption']); self.assertIn('Instagram', photo['caption']); self.assertNotIn('reply_markup', photo); c = self.s.app.cards; self.addCleanup(setattr, self.s.config, 'app_url', self.s.config.app_url); self.s.config.app_url = 'https://oyin.example/'; self.assertEqual([c.door('abc123', 'uz'), c.door('abc123', 'ru'), c.door(None, 'en'), c.door('', 'uz')], ['https://oyin.example/t/abc123', 'https://oyin.example/t/abc123?l=ru', 'https://oyin.example/t?l=en', 'https://oyin.example/t']); self.assertEqual(self.said('savePreparedInlineMessage'), [])
    def test_when_telegram_refuses(self):
        self.find(); self.tg.refuse['savePreparedInlineMessage'] = 400, {}; self.assertEqual(self.send(self.owner), (200, {'sent': True, 'id': None})); self.assertIn('not prepared', sys.stderr.getvalue())      # it lies in his chat all the same
        for status, extra, want in ((403, {}, (409, 'no_chat')), (400, {'about': 'Bad Request: chat not found'}, (409, 'no_chat')), (400, {'about': 'Bad Request: IMAGE_PROCESS_FAILED'}, (502, 'telegram')), (429, {'retry_after': 7}, (429, 'too_fast')), (500, {}, (502, 'telegram'))):
            self.tg.refuse['sendPhoto'] = status, extra; st, got = self.send(self.owner, data=self.JPEG[:-2] + bytes([status % 250]) + b'\xff\xd9'); self.assertEqual((st, got['error']), want)
        self.assertNotIn(TOKEN, sys.stderr.getvalue()); self.assertIn('IMAGE_PROCESS_FAILED', sys.stderr.getvalue())        # a real fault can be read in the log, and nobody is sent to press Start in vain
    def test_strangers_take_no_places(self):
        self.find(); lines = []; head = lambda key, n: f'POST /api/rooms/{self.room}/letters/{self.l}/card/post HTTP/1.1\r\nHost: x\r\n{key}Content-Type: image/jpeg\r\nContent-Length: {n}\r\n\r\n'.encode()
        try:
            for key in [''] * 15 + ['X-Guest: ' + secret('mehmon') + '\r\n'] * 5 + ['Authorization: tma ' + self.other['tg'] + '\r\n'] * 15 + ['Authorization: tma ' + self.guest['tg'] + '\r\n'] * 2:
                c = socket.create_connection(('127.0.0.1', self.s.port), 5); c.sendall(head(key, 1 << 20)); lines.append(c)          # large pictures are announced and never come
            time.sleep(.3); self.assertEqual(self.s.app.large, {2: 2}); self.assertEqual(self.send(self.owner)[0], 200); self.assertEqual(self.send(self.guest), (503, {'error': 'busy', 'retry': 5}))        # only his own two are in his way
        finally: [c.close() for c in lines]
        until = time.time() + 5
        while self.s.app.large and time.time() < until: time.sleep(.05)      # a busy computer notices a closed line later
        self.assertEqual(self.s.app.large, {}); self.assertEqual(self.send(self.guest)[0], 200)
    def test_pressed_twice(self):
        self.find(); self.tg.slow = .4; got = []; T = [threading.Thread(target=lambda: got.append(self.send(self.owner))) for _ in range(2)]; [t.start() for t in T]; [t.join() for t in T]; self.assertEqual([g[0] for g in got], [200, 200]); self.assertEqual(len(self.said('sendPhoto')), 1)
        self.tg.slow = 0; self.room = self.s.api(self.owner, 'POST', f'rooms/{self.room}/newlink')[1]['id']; self.assertEqual(self.send(self.owner)[0], 200); photo = self.said('sendPhoto'); self.assertEqual(len(photo), 2); self.assertIn('r_' + self.room, photo[1]['reply_markup'])       # the copy in his chat must not lead to the old link
    def test_nothing_stays(self):
        self.find(); a = self.send(self.owner, 'file')[1]['url']; b = self.send(self.guest, 'file')[1]['url']; c = self.s.app.cards; self.send(self.owner); self.assertEqual(self.s.api(self.owner, 'DELETE', 'me')[0], 200)
        self.assertEqual((self.s.raw('GET', a)[0], self.s.raw('GET', b)[0], len(c.files), len(c.sent)), (404, 200, 1, 0)); c.files = {k: (v[0], time.monotonic() - 1, v[2]) for k, v in c.files.items()}; c.tidy(); self.assertEqual(c.files, {})

class Languages(unittest.TestCase):
    """Everybody in his own language: asked once, by the bot or by the game, and then remembered by both."""
    def setUp(self): self.tg = FakeTelegram(); self.s = Running(TELEGRAM_API=self.tg.url, NOTIFY_DELAY='0', QUIET_HOURS=''); self.s.__enter__(); self.log = []; self.bot = bot.Bot(self.s.config, self.log.append)
    def tearDown(self): self.bot.pool.shutdown(); self.bot.db.close(); self.s.__exit__(); self.tg.shutdown(); self.tg.server_close()
    def write(self, text, uid=7): self.bot.update({'update_id': 1, 'message': {'chat': {'id': uid, 'type': 'private'}, 'from': {'id': uid, 'first_name': 'X'}, 'text': text}})
    def press(self, data, uid=7, chat=None): self.tg.other.clear(); self.bot.update({'update_id': 2, 'callback_query': {'id': 'q1', 'from': {'id': uid, 'first_name': 'X'}, 'data': data, 'message': {'message_id': 77, 'chat': {'id': chat or uid, 'type': 'private'}}}}); return self.tg.other
    def lang(self, who): return self.s.api(who, 'GET', 'me')[1]['lang']
    def rows(self, m): return [[b['text'] for b in row] for row in m['reply_markup']['inline_keyboard']]
    def test_asked_by_the_bot(self):
        room = 'A' * 22; self.write('/start r_' + room); m = self.tg.sent[-1]; self.assertEqual((m['text'], self.rows(m)), (bot.ASK, [['O‘zbekcha'], ['Русский'], ['English']])); data = [r[0]['callback_data'] for r in m['reply_markup']['inline_keyboard']]
        (how, e), (end, _) = self.press(data[1]); self.assertEqual((how, end, e['message_id'], e['text'], self.rows(e)), ('editMessageText', 'answerCallbackQuery', 77, bot.WORDS['ru']['visit'], [['Войти в комнату']])); self.assertIn('startapp=r_' + room, json.dumps(e)); self.assertEqual(self.lang(tg(7, 'X')), 'ru')       # the game does not ask again
        self.write('/start'); self.assertEqual((self.tg.sent[-1]['text'], self.rows(self.tg.sent[-1])), (bot.WORDS['ru']['start'], [['Открыть игру']]))
        for text in ('/til', '/lang', '/language@momiq'): self.write(text); self.assertEqual(self.tg.sent[-1]['text'], bot.ASK)
        self.press('l:en'); self.write('/start'); self.assertEqual(self.tg.sent[-1]['text'], bot.WORDS['en']['start']); n = len(self.tg.sent)
        for bad in ('l:xx', 'l:', 'l:uz:', "l:uz:a'b", 'x'): self.assertEqual(self.press(bad), [])
        self.assertEqual(self.press('l:uz', 7, 8), []); self.assertEqual((len(self.tg.sent), self.lang(tg(7, 'X'))), (n, 'en'))
        self.tg.refuse['editMessageText'] = (400, {}); self.press('l:uz'); self.assertEqual((self.tg.sent[-1]['text'], self.tg.other), (bot.WORDS['uz']['start'], [('answerCallbackQuery', {'callback_query_id': 'q1'})]))      # a question too old to be changed
        self.write('/start r_' + 'B' * 60); self.assertEqual(self.lang(tg(7, 'X')), 'uz'); self.assertTrue(all(len(b['callback_data'].encode()) <= 64 for r in self.bot.which_lang(1, 'B' * 60)['reply_markup']['inline_keyboard'] for b in r))
    def test_asked_by_the_game(self):
        ali = tg(9, 'Ali'); self.assertEqual(self.lang(ali), ''); self.assertEqual(self.s.api(ali, 'POST', 'me/lang', {'lang': 'en'})[1]['lang'], 'en'); self.write('/start', 9); self.assertEqual(self.tg.sent[-1]['text'], bot.WORDS['en']['start'])       # the bot does not ask again
        for bad in ('de', '', None, 5, ['uz'], {'a': 1}): self.assertEqual(self.s.api(ali, 'POST', 'me/lang', {'lang': bad})[0], 400, bad)
        self.assertEqual(self.lang(ali), 'en'); self.assertEqual(self.s.api(ali, 'POST', 'me', {'name': 'Ali', 'avatar': {'kind': 'bobo'}, 'lang': 'zz'})[1]['lang'], 'en'); self.assertEqual(self.s.api(ali, 'POST', 'me', {'name': 'Ali', 'avatar': {'kind': 'bobo'}, 'lang': 'ru'})[1]['lang'], 'en')      # a page still open in the old language does not undo a newer choice
        n = self.s.sql('SELECT count(*) FROM users')[0][0]; self.assertEqual(self.s.api('nomsiz', 'POST', 'me/lang', {'lang': 'ru'})[1]['lang'], ''); self.assertEqual(self.s.sql('SELECT count(*) FROM users')[0][0], n)       # of a browser without a name nothing is kept
        self.assertEqual(self.s.api('nomsiz', 'POST', 'me', {'name': 'Nomli', 'avatar': {'kind': 'qiz'}, 'lang': 'ru'})[1]['lang'], 'ru'); self.assertEqual(self.s.api('nomsiz', 'POST', 'me/lang', {'lang': 'uz'})[1]['lang'], 'uz')
        room = self.s.person(ali, 'Ali', room=True); self.assertNotIn('"lang"', json.dumps(self.s.api('nomsiz', 'GET', f'rooms/{room}')[1])); self.s.api(ali, 'DELETE', 'me'); self.assertEqual(self.lang(ali), '')       # nobody else is told; it goes with everything else
    def test_messages(self):
        boss, ali = tg(11, 'Malika', allows_write_to_pm=True), tg(12, 'Alibek', allows_write_to_pm=True); room = self.s.person(boss, 'Malika', room=True); self.s.person(ali, 'Alibek')
        said = {}
        for l in ('uz', 'ru', 'en'):
            for who in (boss, ali): self.assertEqual(self.s.api(who, 'POST', 'me/lang', {'lang': l})[0], 200)
            for i, how in enumerate(({}, {'anon': True}, None)):
                if how is None: self.assertEqual([self.s.leave(x, room, l)[0] for x in ('Lola', 'Olim')], [200, 200])
                else: last = self.s.leave(ali, room, f'{l}{i}', **how)[1]['id']
                self.bot.db.execute('UPDATE outbox SET due=0'); [self.bot.send(j) for j in self.bot.due()]; said[l, i] = self.tg.sent[-1]
                self.bot.db.execute('UPDATE letters SET opened=1')
            self.s.api(boss, 'POST', f'rooms/{room}/letters/{last}/reply', {'text': 'Javob'}); self.bot.db.execute('UPDATE replies SET due=0'); [self.bot.send_reply(p) for p in self.bot.replies()]; said[l, 'reply'] = self.tg.sent[-1]
        self.assertEqual({l: [said[l, i]['text'] for i in range(3)] for l in ('uz', 'ru', 'en')}, {'uz': ['Alibek xat yashirdi. Topasizmi?', 'Kimdir xat yashirdi. Topasizmi?', '2 ta xat yashirildi. Topasizmi?'],
            'ru': ['Для вас спрятали письмо. Найдёте?\nОт кого: Alibek', 'Для вас спрятали анонимное письмо. Найдёте?', 'Для вас спрятали письма: 2. Найдёте?'], 'en': ['Alibek hid a letter for you. Can you find it?', 'Someone hid a letter for you. Can you find it?', 'Friends hid 2 letters for you. Can you find them?']})
        self.assertEqual([self.rows(said[l, 0]) for l in ('uz', 'ru', 'en')], [[['Xonamga kirish']], [['В мою комнату']], [['Go to my room']]]); self.assertEqual([self.rows(said[l, 'reply']) for l in ('uz', 'ru', 'en')], [[['Xonaga kirish']], [['Войти в комнату']], [['Enter the room']]])
        self.assertEqual([said[l, 'reply']['text'].replace('\n', '|') for l in ('uz', 'ru', 'en')], ['Mana bu xatingizga javob keldi:|uz1||Malika javob yozdi:|Javob', 'Вам ответили на это письмо:|ru1||Malika отвечает:|Javob', 'You have a reply to this letter:|en1||Malika replied:|Javob'])
        for l in ('uz', 'ru', 'en'): m = said[l, 'reply']; e = m['entities'][0]; self.assertEqual(m['text'].encode('utf-16-le')[e['offset'] * 2:(e['offset'] + e['length']) * 2].decode('utf-16-le'), l + '1')
        self.assertEqual([bot.which_room('yangi-yil-2027', l) for l in ('uz', 'ru', 'en', '')], ['\n\nXona: Yangi yil 2027', '\n\nКомната: Новый год 2027', '\n\nRoom: New Year 2027', '\n\nXona: Yangi yil 2027']); self.assertEqual(bot.harmless('', 'ru'), 'Гость')
        self.assertEqual({tuple(sorted(w)) for w in ({k for k in W if k != 'secret'} for W in bot.WORDS.values())}, {tuple(sorted(bot.WORDS['uz']))}); self.assertEqual(self.log, [])

class OwnersPanel(unittest.TestCase):
    """The panel's own site, the two buttons that lead to it, and that nobody but those in ADMIN_IDS gets anything."""
    BOSS, URL = 5005, 'https://panel.example/'
    def setUp(self):
        self.tg = FakeTelegram(); self.s = Running(TELEGRAM_API=self.tg.url, ADMIN_IDS=f'{self.BOSS}, 6006', PANEL_URL=self.URL, TRUST_PROXY='1'); self.s.__enter__(); self.s.config.panel_port = 0; self.bot = bot.Bot(self.s.config, lambda *a: None); self.today = server.day_of(self.s.config)
        self.site = panel.Site(self.s.config); threading.Thread(target=self.site.serve_forever, args=(.05,), daemon=True).start(); self.n = 0
    def tearDown(self): self.site.shutdown(); self.site.server_close(); self.bot.pool.shutdown(); self.bot.db.close(); self.s.__exit__(); self.tg.shutdown(); self.tg.server_close()
    def raw(self, path, headers=None, method='GET', ip=None):
        self.n += 1; c = http.client.HTTPConnection('127.0.0.1', self.site.server_address[1], timeout=20); c.request(method, path, headers={'X-Forwarded-For': ip or f'10.1.{self.n // 200}.{self.n % 200}', **(headers or {})}); r = c.getresponse(); d = r.read(); c.close(); return r.status, dict((k.lower(), v) for k, v in r.getheaders()), d
    def ask(self, path, login=None, **more): st, _, d = self.raw('/api/' + path, {'Authorization': 'tma ' + (init_data(self.BOSS, 'Ega', **more) if login is None else login)}); return st, json.loads(d)
    def get(self, path): st, d = self.ask(path); self.assertEqual(st, 200, d); return d
    def write(self, text, uid=BOSS, kind='private', **more): self.bot.update({'update_id': 1, 'message': {'chat': {'id': uid if kind == 'private' else -7, 'type': kind}, 'from': {'id': uid, 'first_name': 'Ega', **more}, 'text': text}})
    def press(self, data, uid=BOSS, kind='private'): self.tg.other.clear(); self.bot.update({'update_id': 2, 'callback_query': {'id': 'q1', 'from': {'id': uid, 'first_name': 'X'}, 'data': data, 'message': {'message_id': 77, 'chat': {'id': uid, 'type': kind}}}})
    def come(self, uid, name, day=0, **more):
        who = tg(uid, name, **more); self.assertEqual(self.s.api(who, 'GET', 'me')[0], 200)
        if day: self.bot.db.execute('UPDATE visits SET day=day-? WHERE user=(SELECT id FROM users WHERE tg=?)', (day, uid)); self.bot.db.execute('UPDATE users SET made=made-? WHERE tg=?', (day * 86400000, uid))
        return who
    def places(self):
        """Free places, once the last caller's thread has ended."""
        end = time.time() + 5
        while self.site.room._value < 24 and time.time() < end: time.sleep(.02)
        return self.site.room._value
    def table(self):
        """The customers' table (outside the public code: without it nothing is compared)."""
        csv = os.path.join(HERE, '..', '..', 'server-momiq', 'mijozlar.py')
        if not os.path.exists(csv): return ''
        p = subprocess.run([sys.executable, '-B', csv], env={**os.environ, 'DB_PATH': self.s.config.db}, capture_output=True); self.assertEqual(p.returncode, 0, p.stderr); return p.stdout.decode()
    def yesterday(self):
        """Everything so far happened a day ago."""
        for q in ('visits SET day=day-1', 'users SET made=made-86400000', 'rooms SET made=made-86400000', 'letters SET at=at-86400000'): self.bot.db.execute('UPDATE ' + q)

    def test_two_buttons(self):
        rows = lambda: [[b['text'] for b in row] for row in self.tg.sent[-1]['reply_markup']['inline_keyboard']]
        self.write('/start'); self.assertEqual((self.tg.sent[-1]['text'], rows()), (bot.ASK, [['O‘zbekcha'], ['Русский'], ['English']])); self.press('l:uz'); self.press('l:uz', 999)      # the first time: which language
        self.write('/start'); self.assertEqual(rows(), [['O‘yinga kirish'], ['Admin panel']]); self.assertEqual(self.tg.sent[-1]['reply_markup']['inline_keyboard'][1][0]['web_app'], {'url': self.URL}); self.assertIn('startapp', json.dumps(self.tg.sent[-1])); self.assertEqual(self.tg.sent[-1]['text'], bot.WORDS['uz']['start'])
        self.write('/start r_AAAAAAAAAAAA'); self.assertEqual(rows(), [['Xonaga kirish'], ['Admin panel']]); self.assertEqual(self.tg.sent[-1]['text'], bot.WORDS['uz']['visit'])
        self.write('/admin'); self.assertEqual(rows(), [['Admin panel']]); self.press('a:now'); self.assertEqual(rows(), [['Admin panel']]); self.assertEqual(self.tg.other, [('answerCallbackQuery', {'callback_query_id': 'q1'})])      # a button of the old panel in the chat
        self.write('/start', 999); self.assertEqual(rows(), [['O‘yinni ochish']]); n = len(self.tg.sent)
        for text in ('/admin', '/admin x', '/stat', 'admin'): self.write(text, 999)
        self.write('/admin', self.BOSS, 'group'); self.press('a:now', 999); self.press('a:now', self.BOSS, 'group'); self.assertEqual((len(self.tg.sent), self.tg.other), (n, []))
        self.s.config.panel_url = ''; self.write('/start'); self.assertEqual(rows(), [['O‘yinni ochish']]); self.write('/admin'); self.press('a:now'); self.assertEqual([m['text'] for m in self.tg.sent[n + 1:]], ['Admin panel hali ulanmagan.'] * 2); self.assertEqual(len(self.tg.other), 1); self.bot.menu(); self.write('/admin', 999); self.assertEqual((len(self.tg.sent), len(self.tg.other)), (n + 3, 1))      # no address yet: the owner is told, and the old button does not keep turning
    def test_nobody_else(self):
        for path in ('summary', 'people', 'rooms', 'faces?of=5005', f'people?day={self.today - 1}'):
            self.assertEqual([self.ask(path, login)[0] for login in ('', 'x', init_data(self.BOSS, token='1:other'), init_data(self.BOSS, age=13 * 3600), init_data(self.BOSS) + '&user=%7B%22id%22%3A5005%7D')], [401] * 5); self.assertEqual(self.ask(path, init_data(999)), (403, {'error': 'not_admin'})); self.assertEqual(self.ask(path)[0], 200)
        self.assertEqual(self.raw('/api/summary')[0], 401); self.assertEqual(self.raw('/api/summary?tgWebAppData=' + init_data(self.BOSS))[0], 401); self.assertEqual(self.raw('/api/summary', {'X-Guest': secret('x')})[0], 401); self.assertEqual(self.ask('nothing')[0], 404); self.s.config.admins = frozenset(); self.assertEqual(self.ask('summary')[0], 403)
    def test_only_its_own_files(self):
        for path in ('/', '/panel.js', '/panel.css'): st, h, d = self.raw(path); self.assertEqual(st, 200); self.assertIn("default-src 'none'", h['content-security-policy']); self.assertEqual((h['cache-control'], h['x-content-type-options'], h['x-robots-tag'].split(',')[0]), ('no-store', 'nosniff', 'noindex'))
        for path in ('/index.html', '/../server/server.py', '/%2e%2e/server/.env', '//../panel.js', '/server.py', '/data/rooms.db', '/api', '/api/hello'): self.assertIn(self.raw(path)[0], (401, 404), path)
        self.assertEqual(self.raw('/', method='POST')[0], 501); self.assertEqual(self.raw('/', method='HEAD')[2], b'')
        for path in ('/admin', '/panel', '/panel.js', '/api/summary', '/api/people', '/api/faces?of=5005'): self.assertEqual(self.s.raw('GET', path, headers={'Authorization': 'tma ' + init_data(self.BOSS)})[0], 404, path)       # the game knows nothing of it
    def test_flood_of_questions(self): self.assertEqual({self.raw('/api/summary', ip='10.9.9.9')[0] for _ in range(80)}, {401, 429}); self.assertEqual(self.ask('summary')[0], 200)
    def test_reads_only(self):
        """Nothing can be changed through it, and somebody else writing does not stop it."""
        self.come(11, 'Lola'); other = sqlite3.connect(self.s.config.db, isolation_level=None); other.execute('BEGIN IMMEDIATE')
        try: self.assertEqual(self.get('summary')['day']['came'], 1)
        finally: other.execute('ROLLBACK'); other.close()
        seen = {}; one = panel.Panel.summary
        def spy(p):
            try: p.db.execute('DELETE FROM users')
            except sqlite3.OperationalError as e: seen['no'] = str(e)
            return one(p)
        panel.Panel.summary = spy
        try: self.get('summary')
        finally: panel.Panel.summary = one
        self.assertIn('readonly', seen['no'])
    def test_setting(self):
        self.assertEqual(server.Config({}).admins, frozenset()); self.assertEqual(server.Config({'ADMIN_IDS': ' 5645, 77788 '}).admins, {5645, 77788}); self.assertEqual((server.Config({}).panel_url, server.Config({}).panel_port), ('', 8001))
        for bad in ({'PANEL_URL': 'http://x.example/'}, {'PANEL_URL': 'https://x.example/a?b'}, {'PANEL_URL': 'javascript:x'}, {'PANEL_URL': 'https://x.example/#a'}, {'PANEL_URL': self.URL, 'PANEL_PORT': '80x'}, {'PANEL_URL': self.URL, 'PANEL_PORT': '-1'}, {'PANEL_URL': self.URL, 'PANEL_PORT': '0'}, {'PANEL_URL': self.URL, 'PANEL_PORT': '99999'}, {'PANEL_URL': self.URL, 'PORT': '8001'}): c = server.Config(bad); self.assertEqual(c.panel_url, ''); self.assertIn('looks wrong', c.panel_fault)      # the game goes on without the panel
        self.assertEqual((server.Config({'PANEL_URL': self.URL}).panel_url, server.Config({'PANEL_URL': self.URL}).panel_fault), (self.URL, ''))
    def test_counting(self):
        """Once a day, however often he comes; from the browser too, though nothing else is kept of a mere visit; Start in the bot counts as well."""
        for _ in range(3): self.come(11, 'Lola', username='lola_11')
        self.s.api('brauzer', 'GET', 'me'); self.write('/start', 12, first_name='Anvar'); self.write('/start', 12, first_name='Anvar'); self.come(12, 'Anvar'); self.come(13, 'Kecha', 1)
        self.assertEqual(sorted(r[0] for r in self.s.sql('SELECT day FROM visits')), [self.today - 1] + [self.today] * 3); self.assertEqual(self.s.sql('SELECT COUNT(*) FROM users')[0][0], 3); self.assertEqual(self.s.sql('SELECT can_write FROM users WHERE tg=12')[0][0], 1)
        s = self.get('summary'); self.assertEqual((s['day'], s['week'], s['month']), ({'came': 3, 'new': 2, 'letters': 0}, *[{'came': 4, 'new': 3, 'letters': 0}] * 2)); self.assertEqual({k: s['all'][k] for k in ('people', 'telegram', 'browser', 'canWrite', 'rooms')}, {'people': 3, 'telegram': 3, 'browser': 0, 'canWrite': 1, 'rooms': 0}); self.assertEqual((s['all']['nameless'], self.get('people')['nameless'], self.get(f'people?day={self.today}')['nameless'], self.get(f'people?day={self.today - 1}')['nameless']), (1, 1, 1, 0))
        self.assertEqual([d['day'] for d in s['days']], list(range(self.today - 29, self.today + 1))); self.assertEqual([(d['came'], d['new']) for d in s['days'][-3:]], [(None, None), (1, 1), (3, 2)]); self.assertEqual({r[1] for r in self.s.sql("SELECT cid, name FROM pragma_table_info('visits')")}, {'day', 'user'})       # no hour
    def test_the_picture_and_the_sums_agree(self):
        """The days counted all at once are the same as each day counted alone."""
        for i in range(40): self.come(200 + i, f'Odam{i}', i % 9)
        boss = self.come(300, 'Ega'); room = self.s.person(boss, 'Ega', room=True); [self.s.leave(tg(200 + i, f'Odam{i}'), room, anon=i % 2 == 0) for i in range(8)]; [self.s.sql('UPDATE letters SET at=at-? WHERE writer=(SELECT id FROM users WHERE tg=?)', i * 86400000, 200 + i) for i in range(8)]
        s = self.get('summary'); db = sqlite3.connect(self.s.config.db); db.row_factory = sqlite3.Row; p = panel.Panel(db, self.s.config)
        try: self.assertEqual([{k: d[k] for k in ('came', 'new', 'letters')} for d in s['days'] if d['day'] >= s['first']], [p.between(d, d) for d in range(s['first'], self.today + 1)]); self.assertEqual(sum(d['letters'] for d in s['days']), 8); self.assertEqual((s['month']['letters'], s['all']['letters'], s['day']['letters']), (8, 8, 1)); self.assertEqual(s['month']['new'], sum(d['new'] or 0 for d in s['days']))
        finally: db.close()
    def test_letters_and_rooms(self):
        boss = self.come(21, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.s.leave(self.come(22, 'Aziza'), room, 'sirli gap'); self.s.leave(self.come(23, 'Yashirin'), room, 'boshqa sir', anon=True); self.s.leave(boss, room, 'o‘zimga'); self.yesterday(); self.come(21, 'Ega')
        s, a, d = self.get('summary'), self.get('people'), (self.get(f'people?day={self.today - 1}'), self.get('rooms')); self.assertEqual({k: s['all'][k] for k in ('letters', 'found', 'rooms')}, {'letters': 2, 'found': 0, 'rooms': 1}); every = json.dumps((s, a, d), ensure_ascii=False).lower().replace('yashirin', '')
        for word in ('sir', 'gap', 'anon', 'o‘zimga', room.lower(), '"tg"', 'secret', 'avatar'): self.assertNotIn(word, every)
        A, Y = ({k: v for k, v in next(p for p in a['people'] if p['name'] == n).items() if k not in ('name', 'real', 'id')} for n in ('Aziza', 'Yashirin')); self.assertEqual(A, Y)      # by name or not: nothing in the list tells them apart
    def test_people(self):
        """Whoever comes stands in the list at once, with everything that is known of him."""
        self.come(33, 'Kechagi', 1); self.write('/start', 31, first_name='Botir', last_name='Aliyev', username='botir_a'); self.come(32, 'ali <b>x</b> t.me/x @kanal'); self.s.person('mehmon', 'Mehmon', room=True); self.s.api('mehmon', 'GET', 'me'); self.s.api('sayyoh', 'GET', 'me'); t = self.today
        d = self.get(f'people?day={t}'); self.assertEqual((d['came'], d['nameless'], d['found'], d['more']), (4, 1, 3, False)); self.assertEqual([p['name'][:5] for p in d['people']], ['ali <', 'Botir', 'Mehmo'])
        self.assertEqual(d['people'][1], {'name': 'Botir', 'real': 'Botir Aliyev', 'username': 'botir_a', 'id': 31, 'admin': False, 'face': None, 'first': t, 'last': t, 'days': 1, 'rooms': []}); self.assertEqual((d['people'][2]['id'], d['people'][2]['rooms']), (None, [{'theme': 'yangi-yil-2027', 'made': t, 'letters': 0, 'found': 0}]))
        self.assertEqual([p['name'] for p in self.get(f'people?day={t - 1}')['people']], ['Kechagi']); a = self.get('people'); self.assertEqual((a['found'], a['today'], a['came'], a['nameless'], a['people'][-1]['name'], a['people'][-1]['last'], a['people'][-1]['first']), (4, t, None, 1, 'Kechagi', t - 1, t - 1)); self.assertIn(d['people'][1], a['people'])
        self.assertEqual([[p['name'] for p in self.get('people?find=' + q)['people']] for q in ('BOTIR', '%40botir_A', 'aliyev', '31', 'ID%2031', 'id:31', '3', '%25', 'yoq')], [['Botir']] * 6 + [[], [], []]); self.assertEqual(self.get(f'people?day={t}&find=mehm')['found'], 1)
        for odd in ('day=-1', 'day=x', 'page=-1', "find=' OR 1=1 --", 'day=9999999', 'page=99999', 'find=' + 'a' * 5000, 'find=%00'): self.assertEqual(self.ask('people?' + odd.replace(' ', '%20'))[0], 200, odd)
        self.assertEqual(self.get(f'people?day={t + 5}')['people'], []); self.write('/start', 35, first_name='', username='ismsiz_35'); self.assertEqual([(p['name'], p['username'], p['id']) for p in self.get('people?find=35')['people']], [('', 'ismsiz_35', 35)])       # whom Telegram gives no name is there too
        if self.table(): self.assertEqual(len(self.table().splitlines()), 6); self.assertIn('Botir,Botir Aliyev,botir_a,31,Telegram,' + admin_day(t), self.table())
    def test_any_apostrophe(self): self.come(35, 'Ulugʻbek O‘ktamov'); self.assertEqual([self.get('people?find=' + q)['found'] for q in ("ulug'bek", 'O%60ktam', 'g%E2%80%99bek', 'gbek')], [1, 1, 1, 0])
    def test_cyrillic_is_found(self): self.come(34, 'Лола'); self.assertEqual(self.get('people?find=%D0%BB%D0%9E%D0%9B')['found'], 1)
    def test_what_changes_is_seen_at_once(self):
        """Another name, another @username, a room, leave to write, a letter found: the panel and the table tell how it is now."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.come(71, 'Doimiy', username='eski_nom'); self.yesterday(); one = lambda: next(p for p in self.get('people')['people'] if p['id'] == 71); self.assertEqual((one()['username'], one()['last'], one()['days'], one()['rooms']), ('eski_nom', self.today - 1, 1, []))
        who = tg(71, 'Doimiy', username='yangi_nom', allows_write_to_pm=True); self.s.api(who, 'GET', 'me'); mine = self.s.person(who, 'Boshqa', room=True); l = self.s.leave(boss, mine, 'top')[1]['id']; self.s.api(who, 'POST', f'rooms/{mine}/letters/{l}/open'); self.assertEqual((one()['name'], one()['username'], one()['first'], one()['last'], one()['days'], one()['rooms']), ('Boshqa', 'yangi_nom', self.today - 1, self.today, 2, [{'theme': 'yangi-yil-2027', 'made': self.today, 'letters': 1, 'found': 1}]))
        s = self.get('summary'); self.assertEqual({k: s['all'][k] for k in ('people', 'canWrite', 'rooms', 'letters', 'found')}, {'people': 2, 'canWrite': 1, 'rooms': 2, 'letters': 1, 'found': 1}); self.assertEqual(s['day'], {'came': 2, 'new': 0, 'letters': 1}); t = self.table()
        if t: self.assertIn('Boshqa,Doimiy,yangi_nom,71,Telegram,' + admin_day(self.today - 1) + ',' + admin_day(self.today) + ',2,yangi-yil-2027,1,1,0,', t); self.s.leave(who, mine, 'o‘zimga'); self.assertEqual(self.table(), t)
        self.s.api(who, 'DELETE', 'me'); self.assertEqual([p['name'] for p in self.get('people')['people']], ['Ega']); self.assertNotIn('Boshqa', self.table())
    def test_no_hour_and_no_order(self):
        """What is left between the owner and whoever writes to him without a name: neither the hour nor the order in which they came, and nothing about the letter."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True)
        for i, n in enumerate(('Vali', 'Anvar', 'Sevara', 'Botir')): self.s.leave(self.come(80 + i, n), room, 'sirli gap', anon=n == 'Sevara')
        d = self.get(f'people?day={self.today}'); self.assertEqual([p['name'] for p in d['people']], ['Anvar', 'Botir', 'Ega', 'Sevara', 'Vali']); self.assertEqual([p['name'] for p in self.get('people')['people']], ['Anvar', 'Botir', 'Ega', 'Sevara', 'Vali']); self.assertEqual({len(str(v)) > 9 for p in d['people'] for k, v in p.items() if k in ('first', 'last')}, {False}); self.assertEqual({tuple(sorted(p)) for p in d['people']}, {('admin', 'days', 'face', 'first', 'id', 'last', 'name', 'real', 'rooms', 'username')}); [self.s.person(tg(80 + i, n), n, room=True) for i, n in enumerate(('Vali', 'Anvar', 'Sevara', 'Botir'))]; self.assertEqual([x['who']['name'] for x in self.get('rooms')['rooms']], ['Anvar', 'Botir', 'Ega', 'Sevara', 'Vali']); t = self.table()
        if t: self.assertEqual([x.split(',')[0].lstrip('\ufeff') for x in t.splitlines()[1:]], ['Anvar', 'Botir', 'Ega', 'Sevara', 'Vali']); self.assertNotIn('sirli', t)
    def test_leave_to_write_is_not_told_of_anybody(self):
        """The one who has just hidden a letter without a name, or got an answer to it, is asked by Telegram whether the bot may write to him: what the panel and the table tell about each person stays as it was."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); who = [self.come(80 + i, n) for i, n in enumerate(('Vali', 'Anvar', 'Sevara'))]; everything = lambda: (self.get('people'), self.get(f'people?day={self.today}'), self.get('people?kind=write'), self.table()); l = self.s.leave(who[2], room, 'sirli', anon=True)[1]['id']; was = everything()
        self.s.api(who[2], 'POST', 'me/write', {'allowed': True}); self.assertEqual(self.get('summary')['all']['canWrite'], 1); self.assertEqual(everything(), was)
    def test_telegram_is_asked_for_old_accounts(self):
        """People from before names and @usernames were kept: asked once at the start, and nobody's present data is overwritten."""
        for uid in (91, 92, 93, 94, 95): self.come(uid, f'Eski{uid}', username=f'nom_{uid}')
        self.s.sql("UPDATE users SET tg_name='', tg_username='' WHERE tg<>94"); self.s.sql('UPDATE users SET made=0 WHERE tg=95')      # 95: blocked, and has deleted himself
        self.tg.chats = {91: {'id': 91, 'type': 'private', 'first_name': 'Aziza', 'last_name': 'Karimova', 'username': 'aziza_k'}, 92: {'id': 92, 'type': 'private', 'first_name': 'Ism'}, 95: {'id': 95, 'first_name': 'Yo‘q', 'username': 'yoq_95'}}
        self.assertEqual(self.bot.accounts(), (2, None)); asked = lambda: sorted(b['chat_id'] for m, b in self.tg.other if m == 'getChat'); self.assertEqual(asked(), [91, 92, 93]); self.assertEqual([tuple(x) for x in self.s.sql('SELECT tg, name, tg_name, tg_username FROM users ORDER BY tg')], [(91, 'Eski91', 'Aziza Karimova', 'aziza_k'), (92, 'Eski92', 'Ism', ''), (93, 'Eski93', '', ''), (94, 'Eski94', 'Eski94', 'nom_94'), (95, 'Eski95', '', '')])
        self.tg.other.clear(); self.assertEqual((self.bot.accounts(), asked()), ((0, None), [])); self.s.sql("UPDATE users SET tg_name='', tg_username='' WHERE tg<95"); self.bot.asked.clear()      # once each
        self.tg.refuse = {'getChat': (429, {'retry_after': 90})}; self.assertEqual((self.bot.accounts(), self.bot.pause), ((0, 90), 0)); self.tg.refuse = {'getChat': (500, {})}; self.assertEqual(self.bot.accounts(), (0, 60)); self.tg.refuse = {'getChat': (403, {})}; self.assertEqual(self.bot.accounts(), (0, None)); self.bot.asked.clear()
        self.tg.refuse = {'getChat': (429, {})}; waits = []; self.bot.stop.wait = lambda s: time.sleep(s) if s < 60 else (waits.append(s), self.tg.refuse.clear() if len(waits) > 2 else None); self.bot.remember(); self.assertEqual(waits, [60, 120, 240]); self.assertEqual(asked(), [91, 92, 93, 94]); self.assertEqual(self.s.sql('SELECT tg_username FROM users WHERE tg=91')[0][0], 'aziza_k')      # again until it has worked
        self.bot.asked.clear(); self.tg.other.clear(); self.s.config.admins = frozenset(); self.assertEqual((self.bot.accounts(), self.tg.other), ((0, None), []))       # without a panel nobody is asked for
    JPEG = b'\xff\xd8\xff\xe0' + b'rasm' * 300
    def face(self, uid): return self.get(f'faces?of={uid}')['faces'].get(str(uid))
    def test_pictures(self):
        """The bot fetches them, the panel shows them; never the address with the bot's key, nor the hour, and nobody else gets them."""
        self.tg.photos = {'31': self.JPEG, '32': b'<svg onload=alert(1)>', '34': b'\xff\xd8\xff' + b'x' * server.PICTURE}; self.write('/start', 31, first_name='Botir'); [self.come(u, f'Odam{u}') for u in (32, 33, 34)]; self.s.person('mehmon', 'Mehmon'); self.assertEqual(self.bot.faces(), 0)
        got = {p['id']: p['face'] for p in self.get('people')['people']}; self.assertEqual({k for k, v in got.items() if v}, {31}); self.assertRegex(got[31], '^[0-9a-f]{12}$'); self.assertEqual(self.face(31), 'data:image/jpeg;base64,' + base64.b64encode(self.JPEG).decode()); self.assertEqual(self.get('faces?of=31,32,33,34,x,,99999999999999999999')['faces'].keys(), {'31'}); self.assertEqual([self.get('faces' + q)['faces'] for q in ('', '?of=', "?of=31'--", '?of=-31')], [{}] * 4)
        self.assertTrue(all(b['file_id'].startswith('160:') for m, b in self.tg.other if m == 'getFile')); every = json.dumps([self.get(x) for x in ('people', 'rooms', 'summary', 'faces?of=31,32')]); [self.assertNotIn(x, every) for x in (TOKEN, 'photos/', 'file_id', 'due')]
        self.assertEqual([tuple(x) for x in self.s.sql('SELECT due, data IS NULL FROM faces ORDER BY due')], [(self.today + 1, 1)] * 3 + [(self.today + 7, 0)]); n = len(self.tg.other); self.bot.faces(); self.assertEqual(len(self.tg.other), n)      # once, and only the day is written down
        self.tg.photos = {'31': self.JPEG + b'2'}; self.s.sql('UPDATE faces SET due=0'); self.bot.faces(); self.assertNotEqual(self.get('people?find=31')['people'][0]['face'], got[31]); self.tg.photos = {}; self.tg.chats = {31: {}}; self.s.sql('UPDATE faces SET due=0'); self.bot.faces(); self.assertIsNone(self.face(31)); self.assertIsNone(self.get('people?find=31')['people'][0]['face'])       # a new one, then he hides it
        self.tg.photos = {'33': self.JPEG}; self.write('/start', 33, first_name='Odam33'); self.bot.faces(); self.assertTrue(self.face(33))       # has spoken to the bot now: not only tomorrow
    def test_pictures_from_the_page(self):
        """Whoever comes by a friend's link has never spoken to the bot: his picture comes by the address that Telegram has signed."""
        asked = []; old = bot.web_picture; bot.web_picture = lambda url: asked.append(url) or self.JPEG; U = 'https://t.me/i/userpic/320/abc_-1.svg'
        try:
            self.come(41, 'Lola', photo_url=U); self.come(42, 'Anvar', photo_url='https://evil.example/x.jpg'); self.come(43, 'Olim'); self.assertEqual(self.bot.faces(), 0); self.assertEqual(asked, [U]); self.assertTrue(self.face(41)); self.assertIsNone(self.face(42))
            self.come(41, 'Lola', photo_url=U + '2'); due = lambda: self.s.sql('SELECT due FROM faces WHERE user=(SELECT id FROM users WHERE tg=41)')[0][0]; self.assertEqual(due(), self.today + 1); self.come(43, 'Olim', photo_url=U); self.bot.faces(); self.assertEqual(asked, [U, U]); self.assertTrue(self.face(43))      # another picture: looked at tomorrow; the first one ever: at once
            self.come(41, 'Lola'); self.assertEqual(self.s.sql('SELECT tg_photo FROM users WHERE tg=41')[0][0], ''); self.write('/start', 43, first_name='Olim'); self.assertEqual(self.s.sql('SELECT tg_photo FROM users WHERE tg=43')[0][0], U)       # hidden; the bot's word says nothing about it
            self.assertNotIn('userpic', json.dumps([self.get('people'), self.get('rooms'), self.s.api(tg(41, 'Lola', photo_url=U), 'GET', 'me')[1]]))
            self.s.config.admins = frozenset(); self.come(44, 'Yangi', photo_url=U); self.assertEqual(self.s.sql('SELECT tg_photo FROM users WHERE tg=44')[0][0], ''); self.tg.other.clear(); self.bot.faces(); self.assertEqual(self.tg.other, [])       # without a panel nothing is kept
        finally: bot.web_picture = old
    def test_only_telegram_is_asked_for_a_picture(self):
        went = []; plan = {}
        class Line:
            def __init__(s, host, timeout=0): s.host = host
            def request(s, verb, path, headers=None): went.append(s.host + path); s.path = path
            def getresponse(s):
                status, there, data = plan[s.host + s.path]
                class R: pass
                r = R(); r.status, r.length = status, None; left = io.BytesIO(data); r.getheader = lambda k: there; r.read1 = left.read; r.close = lambda: None; return r
            def close(s): pass
        old = bot.http.client.HTTPSConnection; bot.http.client.HTTPSConnection = Line
        try:
            plan = {'t.me/a': (302, 'https://cdn4.telesco.pe/file/b?x=1', b''), 'cdn4.telesco.pe/file/b?x=1': (200, None, self.JPEG), 't.me/in': (302, 'http://127.0.0.1:8000/api/hello', b''), 't.me/out': (302, 'https://telesco.pe.evil.example/', b''), 't.me/port': (302, 'https://t.me:8443/a', b''), 't.me/odd': (302, 'https://t.me:x/', b''), 't.me/round': (302, '/round', b''), 't.me/broken': (302, 'https://[oops', b''), 't.me/no': (404, None, b'GIF')}
            self.assertEqual(bot.web_picture('https://t.me/a'), self.JPEG); self.assertEqual([bot.web_picture('https://t.me/' + x) for x in ('in', 'out', 'port', 'odd', 'round', 'no', 'broken')], [None] * 7); self.assertEqual({w.partition('/')[0] for w in went}, {'t.me', 'cdn4.telesco.pe'}); self.assertEqual(went.count('t.me/round'), 4)
            plan = {'t.me/busy': (503, None, b'')}
            with self.assertRaises(bot.Failed): bot.web_picture('https://t.me/busy')
        finally: bot.http.client.HTTPSConnection = old
        self.assertEqual([server.photo_of({'photo_url': u}) for u in ('http://t.me/x', 'https://t.me.evil.example/x', 'https://t.me@evil.example/', 'https://t.me/a b', 'https://t.me/' + 'a' * 500, 7, None)], [''] * 7); self.assertEqual([self.bot.tg.file(x) for x in ('../getMe', '/etc/passwd', 'a?b', '', None, 'a/../b')], [None] * 6)
    def test_trouble_with_one_picture(self):
        """Neither one person nor a silent Telegram keeps the others waiting for ever; the old picture stays."""
        [self.come(50 + i, f'Odam{i}') for i in range(5)]; good = {str(50 + i): self.JPEG for i in range(5)}; n = lambda: self.s.sql('SELECT COUNT(*) FROM faces WHERE data IS NOT NULL AND due=?', self.today + 7)[0][0]; every = lambda: {r[0]: r[1] for r in self.s.sql('SELECT u.tg, f.data FROM users u LEFT JOIN faces f ON f.user=u.id')}
        def again(): self.bot.late = {k: (c, 0, since) for k, (c, _, since) in self.bot.late.items()}      # the wait is over
        old = self.bot.tg.file; self.bot.tg.file = lambda path: old(path, .6)
        for bad in (self.JPEG + b'CUT', self.JPEG[:30] + b'DRIP'):
            self.tg.photos = {**good, '52': bad}; self.bot.late.clear(); self.s.sql('DELETE FROM faces'); t = time.time()
            for i in range(5): self.s.sql('UPDATE faces SET due=0'); self.assertEqual(self.bot.faces(), 0); self.assertEqual((n(), every()[52]), (4, None)); again()      # half a picture is none, and one that never ends does not hold up the rest
            self.assertLess(time.time() - t, 15); self.assertEqual(self.s.sql('SELECT due FROM faces WHERE data IS NULL')[0][0], self.today + 1); self.assertEqual(self.bot.late, {})       # five times: tomorrow
        self.tg.photos = good; self.s.sql('UPDATE faces SET due=0'); self.assertEqual(self.bot.faces(), 0); self.assertEqual(n(), 5)
        self.s.sql('UPDATE faces SET due=0'); self.tg.refuse = {'file': 500}; self.assertEqual(self.bot.faces(), 60); self.assertEqual((len(self.bot.behind), len(self.bot.late)), (3, 3))
        for i in range(12): self.bot.faces(); again()
        self.assertEqual((n(), len(self.bot.behind), None in every().values(), self.s.sql('SELECT MAX(due) FROM faces')[0][0]), (0, 5, False, 0))      # all of Telegram: nobody is put off, and the old pictures stay
        self.tg.refuse = {'getUserProfilePhotos': (429, {'retry_after': 90})}; self.assertEqual((self.bot.faces(), self.bot.pause), (90, 0)); self.tg.refuse = {}; self.assertEqual(self.bot.faces(), 0); self.assertEqual((n(), self.bot.behind), (5, set()))
        self.come(70, 'Yangi'); self.tg.photos = {**good, '70': self.JPEG}; self.tg.refuse = {'file': 500}
        for i in range(8): self.assertEqual(self.bot.faces(), 0); again()
        self.assertEqual(self.s.sql('SELECT COALESCE(MAX(due), 0) FROM faces f JOIN users u ON u.id=f.user WHERE u.tg=70')[0][0], 0); self.tg.refuse = {}; self.bot.faces(); self.assertTrue(every()[70])      # alone, it may be Telegram as well as him: he is not put off
        self.s.sql('UPDATE faces SET due=0'); self.tg.photos = {**good, '70': self.JPEG, **{str(i): self.JPEG + b'CUT' for i in (50, 51, 52)}}
        for i in range(4): self.bot.faces(); again()
        self.assertEqual(self.s.sql('SELECT COUNT(*) FROM faces f JOIN users u ON u.id=f.user WHERE u.tg IN (53, 54, 70) AND due=?', self.today + 7)[0][0], 3)      # three with whom it never works do not shut out the others
        self.tg.photos = {**good, '70': self.JPEG}; self.bot.late.clear(); self.s.sql('UPDATE faces SET due=0'); self.tg.refuse = {'getFile': (400, {})}; self.bot.faces(); self.assertEqual([k for k, v in every().items() if v is None], []); self.tg.refuse = {}      # he has a picture and it is not given out just now: the old one stays
        self.bot.late.clear()
        def odd(*_): raise KeyError('x')
        self.s.sql('UPDATE faces SET due=0'); self.bot.picture = odd; log = []; self.bot.log = log.append; self.assertEqual(self.bot.faces(), 60); self.assertEqual(log, ['faces: KeyError'])
    def test_name_of_one_person_gives_no_answer(self):
        """Somebody of whom Telegram tells nothing for hours does not keep the names of the others away."""
        for i in range(8): self.come(40 + i, 'Mehmon'); self.tg.chats[40 + i] = {'id': 40 + i, 'first_name': f'Odam{i}'}
        self.s.sql("UPDATE users SET tg_name='', tg_username=''"); old = self.bot.aside; dead = {42, 43, 44, 45}
        def aside(method, body):
            if body.get('chat_id') in dead: raise bot.Failed(0)
            return old(method, body)
        self.bot.aside = aside
        for i in range(4): self.assertEqual(self.bot.accounts()[1], 60)
        self.assertEqual(self.s.sql("SELECT COUNT(*) FROM users WHERE tg_name<>''")[0][0], 4); dead.clear(); self.assertEqual(self.bot.accounts(), (4, None))
    def test_comes_while_pictures_are_fetched(self):
        """What he brings with him meanwhile (his first picture, another one, Start in the bot) is not overlooked."""
        U = 'https://t.me/i/x.jpg'; asked = []; self.come(61, 'Lola')
        def meanwhile(_, url): asked.append(url); self.come(61, 'Lola', photo_url=U); return self.JPEG if url else None
        self.bot.picture = meanwhile; self.assertEqual(self.bot.faces(), 0); self.assertIsNone(self.face(61)); self.assertEqual(self.bot.faces(), 0); self.assertEqual(asked, ['', U]); self.assertTrue(self.face(61))
        self.come(62, 'Anvar'); self.bot.picture = lambda *a: self.write('/start', 62, first_name='Anvar'); self.bot.faces(); self.bot.picture = lambda *a: self.JPEG; self.bot.faces(); self.assertTrue(self.face(62))
    def test_pictures_do_not_tell_who_came_first(self):
        for i, n in enumerate(('Vali', 'Anvar', 'Sevara', 'Botir', 'Umid', 'Olim')): self.come(80 + i, n)
        came = [r[0] for r in self.s.sql('SELECT tg FROM users ORDER BY tg')]; order = []; self.bot.picture = lambda t, _: order.append(t); self.bot.faces(); self.assertEqual(sorted(order), came); self.assertEqual(order, [r[0] for r in self.s.sql('SELECT tg FROM users ORDER BY id')])       # by the id, which is drawn by lot
        self.come(90, 'Kecha', 1); self.come(91, 'Bugun'); order.clear(); self.bot.faces(); self.assertEqual(order, [91, 90])       # today's people first
    def test_picture_goes_with_him(self):
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); who = self.come(51, 'Lola', photo_url='https://t.me/i/x.jpg'); l = self.s.leave(who, room, 'x', anon=True)[1]; self.come(52, 'Anvar'); self.tg.photos = {'51': self.JPEG, '52': self.JPEG}; self.bot.faces(); self.s.api(boss, 'POST', f'rooms/{room}/block', {'letterId': l['id']})
        old = self.bot.picture; self.bot.picture = lambda *a: self.s.api(tg(52, 'Anvar'), 'DELETE', 'me') and self.JPEG; self.s.sql("UPDATE faces SET due=0 WHERE user=(SELECT id FROM users WHERE tg=52)"); self.bot.faces(); self.bot.picture = old; self.s.api(who, 'DELETE', 'me')      # 52 goes while his picture is on its way
        self.assertEqual(self.s.sql('SELECT COUNT(*) FROM faces')[0][0], 1); self.assertEqual([self.face(x) for x in (51, 52)], [None] * 2); self.assertEqual(self.s.sql('SELECT tg_photo FROM users WHERE tg=51')[0][0], ''); [self.come(u, 'Yana', photo_url='https://t.me/i/y.jpg') for u in (53, 54)]; self.tg.photos = {'53': self.JPEG, '54': self.JPEG}; self.bot.faces(); self.assertEqual(self.s.sql('SELECT COUNT(*) FROM faces')[0][0], 3); db = sqlite3.connect(self.s.config.db); self.addCleanup(db.close); db.execute('DELETE FROM users WHERE tg=53'); db.execute('UPDATE users SET made=0 WHERE tg=54'); db.commit(); self.assertEqual(self.s.sql('SELECT COUNT(*) FROM faces')[0][0], 1); self.assertEqual(self.s.sql('SELECT tg_photo FROM users WHERE tg=54')[0][0], '')       # as an earlier version does it, which knows nothing of pictures
    def test_filters_and_rooms(self):
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.yesterday(); self.write('/start', 61, first_name='Botir', username='botir_a'); self.s.person('mehmon', 'Mehmon', room=True); self.s.api('mehmon', 'GET', 'me'); self.s.api('nomsiz', 'POST', 'rooms', {'title': 'Sirli nom', 'note': 'eslatma'}); self.s.leave(tg(61, 'Botir'), room, 'gap')
        names = lambda q: sorted(p['name'] for p in self.get('people?' + q)['people']); self.assertEqual([names('kind=' + k) for k in ('new', 'room', 'telegram', 'browser', '', 'write', 'x', "1'%20OR%201")], [['Botir', 'Mehmon'], ['Ega', 'Mehmon'], ['Botir', 'Ega'], ['Mehmon'], *[['Botir', 'Ega', 'Mehmon']] * 4]); self.assertEqual(names('kind=telegram&find=bot'), ['Botir']); self.assertEqual(self.get('people?kind=browser')['found'], 1); self.assertEqual({p['name']: p['admin'] for p in self.get('people')['people']}, {'Ega': True, 'Botir': False, 'Mehmon': False})
        d = self.get('rooms'); self.assertEqual((d['found'], d['more'], [(r['who']['name'], r['made'], r['letters'], r['found']) for r in d['rooms']]), (3, False, [('', self.today, 0, 0), ('Mehmon', self.today, 0, 0), ('Ega', self.today - 1, 1, 0)])); self.assertEqual([d['rooms'][0]['who'][k] for k in ('first', 'last', 'days')], [None] * 3); self.assertEqual(d['rooms'][2]['who'], self.get('people?find=5005')['people'][0]); self.assertEqual([len(self.get('rooms?find=' + q)['rooms']) for q in ('ega', '5005', 'yoq')], [1, 1, 0]); [self.assertNotIn(x, json.dumps(d)) for x in ('Sirli', 'eslatma', 'gap', room)]
    def test_the_helping_table_goes(self):
        """The version before this one held old names back in a table of its own: it goes, and nothing else."""
        self.come(71, 'Doimiy'); before = self.s.sql('SELECT * FROM users'); self.s.sql('CREATE TABLE shown(user TEXT PRIMARY KEY, day INTEGER NOT NULL)'); server.open_db(self.s.config.db).close(); self.assertEqual(self.s.sql("SELECT name FROM sqlite_master WHERE name='shown'"), []); self.assertEqual([tuple(x) for x in self.s.sql('SELECT * FROM users')], [tuple(x) for x in before])
    def test_taking_a_letter_away_tells_nothing(self):
        """The owner deletes an anonymous letter of long ago: nobody may vanish from the panel with it."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); [self.s.person(n, n) for n in ('Sevara', 'Rustam')]; l = self.s.leave('Sevara', room, 'x', anon=True)[1]; self.s.leave('Rustam', room, 'y'); [self.yesterday() for _ in range(20)]
        def everybody(): d = self.get('people'); [x.update(letters=0) for p in d['people'] for x in p['rooms']]; return d
        before = everybody(); self.assertEqual(before['found'], 3); self.assertEqual(self.s.api(boss, 'DELETE', f"rooms/{room}/letters/{l['id']}")[0], 200); self.s.app.store.tidy(); self.assertEqual(everybody(), before)
    def test_blocked_and_gone(self):
        """Blocked for an anonymous letter, he deletes himself and comes back: nothing tells him from somebody else who did the same."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); B, C = self.come(71, 'Bahor'), self.come(72, 'Charos'); l = self.s.leave(B, room, 'x', anon=True)[1]; self.s.leave(C, room, 'y', anon=True); [self.yesterday() for _ in range(3)]
        self.assertEqual(self.s.api(boss, 'POST', f'rooms/{room}/block', {'letterId': l['id']})[0], 200); [self.assertEqual(self.s.api(w, 'DELETE', 'me')[0], 200) for w in (B, C)]; self.assertEqual([p['name'] for p in self.get('people')['people']], ['Ega']); t = self.table(); [self.assertNotIn(x, t) for x in ('71', '72', 'Bahor')]; self.bot.allow(71, 0); self.bot.allow(71, 1); self.assertEqual(self.get('summary')['all']['canWrite'], 0)
        for w, n in ((B, 'Bahor'), (C, 'Charos')): self.come(int(n == 'Charos') + 71, n); self.s.person(w, n)
        self.assertEqual(self.s.leave(B, room, 'yana', anon=True)[0], 403); self.yesterday(); d = self.get(f'people?day={self.today - 1}')['people']; self.assertEqual([(p['name'], p['first']) for p in d], [('Bahor', self.today - 1), ('Charos', self.today - 1)]); t = self.table().splitlines(); self.assertTrue(not t or len({','.join(x.split(',')[4:]) for x in t if x[:5] in ('Bahor', 'Charo')}) == 1, t)
    def test_name_given_later(self):
        """A line made by an anonymous letter of a nameless browser guest: when he tells his name later, that day does not stand beside it."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.s.api('Xurshid', 'GET', 'me'); self.s.leave('Xurshid', room, 'x', anon=True); self.s.api('Yoqub', 'GET', 'me'); [self.yesterday() for _ in range(4)]; [self.s.person(n, n) for n in ('Xurshid', 'Yoqub')]
        for d in (self.today - 4, self.today): self.assertEqual({p['name']: p['first'] for p in self.get(f'people?day={d}')['people'] if p['name'] != 'Ega'}, {'Xurshid': self.today, 'Yoqub': self.today})
    def test_a_place_is_given_back(self):
        """When no thread can be started the caller is dropped, not the place."""
        old = http.server.ThreadingHTTPServer.process_request
        def no(*_): raise RuntimeError("can't start new thread")
        http.server.ThreadingHTTPServer.process_request = no
        try:
            for _ in range(30):
                with self.assertRaises((OSError, http.client.HTTPException)): self.raw('/')
        finally: http.server.ThreadingHTTPServer.process_request = old
        self.assertEqual((self.raw('/')[0], self.places()), (200, 24))
    def test_letter_after_midnight(self):
        """He opened the page before midnight and writes after it: he is counted on the day of the letter."""
        boss = self.come(self.BOSS, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.come(71, 'Zarina'); self.yesterday(); self.assertEqual(self.get('summary')['day']['came'], 0); self.s.leave(tg(71, 'Zarina'), room, 'x', anon=True); s = self.get('summary'); self.assertEqual((s['day']['came'], s['day']['letters']), (1, 1))
    def test_endless_questions(self):
        """Neither much nor slowly sent questions hold the panel: at most 32 KB and so many seconds in all."""
        address = ('127.0.0.1', self.site.server_address[1]); old = panel.Handler.timeout; panel.Handler.timeout = 1.5
        try:
            with socket.create_connection(address, timeout=10) as k:
                with contextlib.suppress(OSError): k.sendall(b'GET / HTTP/1.0\r\n' + b''.join(b'X-%d: %s\r\n' % (i, b'a' * 9000) for i in range(9)) + b'\r\n')
                got = b''
                with contextlib.suppress(OSError): got = k.recv(4000)
                self.assertNotIn(b'200', got[:20])
            with socket.create_connection(address, timeout=10) as k:
                t = time.time(); k.sendall(b'GET / HTTP/1.0\r\nX-A: ')
                with contextlib.suppress(OSError):
                    while time.time() - t < 8: k.sendall(b'a'); time.sleep(.3)
                self.assertLess(time.time() - t, 5)
        finally: panel.Handler.timeout = old
        self.assertEqual(self.raw('/')[0], 200); self.assertEqual(self.places(), 24)
    def test_old_database_begins_with_what_is_known(self):
        """People and letters from before the counting: they were there on those days."""
        who = self.come(81, 'Eski'); room = self.s.person(who, 'Eski', room=True); l = self.s.leave(self.come(82, 'Dost'), room)[1]; db = self.bot.db; day = 86400000
        db.execute('DELETE FROM visits'); db.execute('PRAGMA user_version=0'); db.execute('UPDATE users SET made=made-?', (5 * day,)); db.execute('UPDATE letters SET at=at-?', (3 * day,)); [server.Store._begin_counting(self.s.app.store) for _ in range(2)]
        self.assertEqual([tuple(x) for x in db.execute('SELECT day, COUNT(*) FROM visits GROUP BY day ORDER BY day')], [(self.today - 5, 2), (self.today - 3, 1)]); s = self.get('summary'); self.assertEqual((s['first'], s['whole']), (self.today - 5, self.today)); self.assertEqual([d['came'] for d in s['days'][-7:]], [None, 2, 0, 1, 0, 0, 0])
    def test_counting_never_shuts_the_door(self):
        """Somebody else holds the database: who is known comes in all the same, and nobody waits long."""
        who = self.come(91, 'Lola'); room = self.s.person(who, 'Lola', room=True); self.s.person('mehmon', 'Mehmon'); self.bot.db.execute('DELETE FROM visits'); self.bot.db.execute('UPDATE rooms SET seen=0'); other = sqlite3.connect(self.s.config.db, isolation_level=None); other.execute('BEGIN IMMEDIATE'); t = time.time()
        try: self.assertEqual([self.s.api(*x)[0] for x in ((who, 'GET', 'me'), ('mehmon', 'GET', 'me'), (who, 'GET', f'rooms/{room}'), ('mehmon', 'GET', f'rooms/{room}'))], [200] * 4); self.assertLess(time.time() - t, 3)
        finally: other.execute('ROLLBACK'); other.close()
    def test_panel_never_stops_the_others(self):
        self.tg.refuse = {'setMyCommands': (429, {'retry_after': 30})}; self.bot.menu(); self.tg.answers = [(429, {'retry_after': 30})]
        with contextlib.suppress(bot.Failed): self.press('a:now')
        self.assertEqual(self.bot.pause, 0); self.assertEqual(self.tg.other[-1][0], 'answerCallbackQuery')
    def test_long_lists(self):
        for i in range(107): self.come(100 + i, f'Odam{i:03}')
        self.yesterday(); y = self.today - 1; pages = [self.get(f'people?day={y}&page={i}') for i in range(4)]; self.assertEqual([(len(p['people']), p['more'], p['came']) for p in pages], [(50, True, 107), (100, True, 107), (107, False, 107), (107, False, 107)]); self.assertEqual([p['name'] for p in pages[2]['people']], [f'Odam{i:03}' for i in range(107)])
        self.assertEqual(len(self.get('people')['people']), 50); self.come(170, 'Odam070'); self.come(999, 'Yangi'); two = [p['name'] for p in self.get('people?page=1')['people']]; self.assertEqual((two[:2], len(two), len(set(two))), (['Odam070', 'Yangi'], 100, 100))      # somebody comes between two pages: nobody twice, nobody lost
    def test_account_is_kept_for_the_panel_only(self):
        self.come(41, 'Lola', username='lola'); self.assertEqual(self.s.sql('SELECT tg_username FROM users WHERE tg=41')[0][0], 'lola'); self.come(41, 'Lola', username='yangi_lola'); self.assertEqual(self.s.sql('SELECT tg_username FROM users WHERE tg=41')[0][0], 'yangi_lola')
        self.s.config.admins = frozenset(); self.come(42, 'Anvar', username='anvar'); self.assertEqual(self.s.sql('SELECT tg_username FROM users WHERE tg=42')[0][0], '')
        self.s.config.admins = frozenset({1}); boss = tg(43, 'Ega'); room = self.s.person(boss, 'Ega', room=True); self.s.leave(self.come(41, 'Lola', username='lola'), room, 'eski sahifadan'); self.s.leave(self.come(44, 'Sirli', username='sirli_44'), room, 'x', anon=True)
        seen = json.dumps(self.s.api(boss, 'GET', f'rooms/{room}')[1]); self.assertNotIn('lola"', seen.replace('"Lola"', '')); self.assertNotIn('irli', seen)       # the panel's list changes nothing for the owners of rooms
    def test_forget(self):
        who = self.come(51, 'Lola', username='lola'); self.yesterday(); self.assertEqual(self.get('people')['found'], 1); self.s.api(who, 'DELETE', 'me'); self.assertEqual(self.s.sql('SELECT COUNT(*) FROM visits')[0][0], 0); self.assertEqual(self.get('people')['people'], [])
    def test_flood(self):
        self.s.app.store.visitors = server.Buckets(3 / 3600, 3); [self.s.api(f'soxta{i}', 'GET', 'me') for i in range(9)]; self.assertEqual(self.s.sql('SELECT COUNT(*) FROM visits')[0][0], 3); self.come(61, 'Haqiqiy'); self.assertEqual(self.s.sql('SELECT COUNT(*) FROM visits')[0][0], 4)
    def test_menu(self): self.bot.menu(); self.assertEqual({(m, b['scope']['chat_id'], b['commands'][0]['description']) for m, b in self.tg.other}, {('setMyCommands', 5005, 'Admin panel'), ('setMyCommands', 6006, 'Admin panel')})
    def test_three_programs_together(self):
        """both.py starts the panel only when somebody may open it, and stops everything."""
        def run(env):
            with socket.socket() as x, socket.socket() as y: x.bind(('127.0.0.1', 0)); y.bind(('127.0.0.1', 0)); a, b = x.getsockname()[1], y.getsockname()[1]
            with tempfile.TemporaryDirectory() as d:
                p = subprocess.Popen([sys.executable, '-B', os.path.join(HERE, 'both.py')], env={'PATH': os.environ['PATH'], 'PORT': str(a), 'PANEL_PORT': str(b), 'DB_PATH': d + '/x/rooms.db', 'TELEGRAM_API': self.tg.url, 'BOT_TOKEN': TOKEN, **env}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                try:
                    end = time.time() + (15 if 'PANEL_URL' in env else 3)
                    while time.time() < end:
                        try: c = http.client.HTTPConnection('127.0.0.1', b, timeout=5); c.request('GET', '/api/summary', headers={'Authorization': 'tma ' + init_data(self.BOSS)}); return c.getresponse().status
                        except OSError: time.sleep(.2)
                finally: p.send_signal(signal.SIGTERM); out = p.communicate(timeout=20)[0].decode(); self.assertNotIn('Traceback', out)
        self.assertEqual(run({'ADMIN_IDS': str(self.BOSS), 'PANEL_URL': self.URL}), 200); self.assertIsNone(run({'ADMIN_IDS': str(self.BOSS)}))

class Answers(unittest.TestCase):
    """The owner answers a letter he has found: its writer gets it from the bot and reads it in the game, nobody else learns anything."""
    def setUp(self):
        self.tg = FakeTelegram(); self.s = s = Running(TELEGRAM_API=self.tg.url); s.__enter__(); self.log = []; self.bot = bot.Bot(s.config, self.log.append); self.boss = tg(700, 'Malika', allows_write_to_pm=True); self.room = s.person(self.boss, 'Malika', room=True); self.path = 'rooms/' + self.room
        self.ali = tg(701, 'Aliyor', username='aliyor_v', allows_write_to_pm=True); self.id = s.person(self.ali, 'Alibek')['id']
    def tearDown(self): self.bot.pool.shutdown(); self.bot.db.close(); self.s.__exit__(); self.tg.shutdown(); self.tg.server_close()
    def found(self, who=None, text='Yangi yil muborak!', **more):
        st, l = self.s.leave(who or self.ali, self.room, text, **more); self.assertEqual(st, 200, l); self.assertEqual(self.s.api(self.boss, 'POST', f"{self.path}/letters/{l['id']}/open")[0], 200); return l['id']
    def reply(self, letter, text='Rahmat!', who=None): return self.s.api(who or self.boss, 'POST', f'{self.path}/letters/{letter}/reply', {'text': text})
    def round(self): jobs = self.bot.replies(); [self.bot.send_reply(p) for p in jobs]; return len(jobs)
    def row(self, letter): return dict(self.bot.db.execute('SELECT * FROM replies WHERE letter=?', (letter,)).fetchone())
    def soon(self): self.bot.db.execute("UPDATE replies SET due=0 WHERE state='new'"); self.bot.pause = 0
    def quoted(self, m): e, = m['entities']; self.assertEqual(e['type'], 'blockquote'); b = m['text'].encode('utf-16-le'); return b[e['offset'] * 2:(e['offset'] + e['length']) * 2].decode('utf-16-le')

    def test_reaches_the_writer(self):
        words = 'Yangi yil \U0001F384 muborak!'; l = self.found(text=words); st, r = self.reply(l, 'Rahmat \U0001F60A,\nsenga ham!'); self.assertEqual((st, r['reply']['text']), (200, 'Rahmat \U0001F60A,\nsenga ham!')); self.assertEqual(self.round(), 1); m, = self.tg.sent
        self.assertEqual((m['chat_id'], m['text']), (701, f'Mana bu xatingizga javob keldi:\n{words}\n\nMalika javob yozdi:\nRahmat \U0001F60A,\nsenga ham!')); self.assertEqual(self.quoted(m), words)
        self.assertEqual(m['reply_markup']['inline_keyboard'][0][0]['url'], f'https://t.me/xona_test_bot?startapp=r_{self.room}'); self.assertEqual((self.round(), self.row(l)['state']), (0, 'sent'))
        for who in (self.boss, self.ali): self.assertEqual(self.s.api(who, 'GET', self.path)[1]['letters'][0]['reply'], r['reply']); self.assertEqual(self.s.api(who, 'POST', f'{self.path}/letters/{l}/open')[1]['reply'], r['reply'])
    def test_news(self):
        l = self.found(); since = self.s.api(self.ali, 'GET', 'me')[1]['news']; self.reply(l); e, = self.s.api(self.ali, 'GET', f'news?since={since}&wait=0')[1]['events']
        self.assertEqual((e['type'], e['roomId'], e['letterId'], e['from']['name'], e['anon']), ('reply', self.room, l, 'Malika', False)); self.assertNotIn('Rahmat', json.dumps(e)); self.reply(l); self.assertEqual(self.s.api(self.ali, 'GET', f"news?since={self.s.api(self.ali, 'GET', 'me')[1]['news']}&wait=0")[1]['events'], [])
    def test_rules(self):
        s = self.s; l = self.found(); s.person('begona', 'Begona'); hidden = s.leave(self.ali, self.room)[1]['id']; own = s.api(self.boss, 'POST', f'{self.path}/letters', {'pos': [1, 1, 1], 'normal': [0, 1, 0], 'text': 'o‘zimga'})[1]['id']; s.api(self.boss, 'POST', f'{self.path}/letters/{own}/open')
        self.assertEqual([self.reply(l, who=x) for x in ('begona', self.ali)], [(403, {'error': 'not_owner'})] * 2); self.assertEqual([self.reply(x)[1]['error'] for x in (hidden, own, 'yoqbundayxat')], ['bad_request', 'bad_request', 'no_letter'])
        self.assertEqual([self.reply(l, x)[1]['error'] for x in ('', ' \u200b\n', 'x' * 301, 5)], ['text_empty', 'text_empty', 'text_long', 'bad_request']); self.assertEqual(self.bot.db.execute('SELECT COUNT(*) FROM replies').fetchone()[0], 0)
        st, a = self.reply(l, 'Bir'); self.assertEqual(st, 200); self.assertEqual(self.reply(l, ' Bir '), (200, a)); self.assertEqual(self.reply(l, 'Ikki'), (409, {'error': 'replied'})); self.assertEqual(self.round(), 1); self.assertEqual(self.reply(l, 'Bir'), (200, a)); self.assertEqual(self.round(), 0)
        two = s.person('ikkinchi', room=True); self.assertEqual(s.api('ikkinchi', 'POST', f'rooms/{two}/letters/{l}/reply', {'text': 'x'})[0], 404)       # a stranger's letter through one's own room
    def test_only_between_the_two(self):
        """An open letter is read by everybody, the answer to it is not."""
        l = self.found(open=True); self.reply(l, 'Faqat senga'); self.s.person('begona', 'Begona')
        for d in (self.s.api('begona', 'GET', self.path), self.s.api('begona', 'POST', f'{self.path}/letters/{l}/open'), self.s.api('begona', 'GET', 'news?since=0&wait=0')): self.assertEqual(d[0], 200); self.assertNotIn('Faqat', json.dumps(d)); self.assertNotIn('reply', json.dumps(d))
    def test_way_back(self):
        """A found letter with a name leads the owner to its writer's room, and nobody else, and nobody anywhere else."""
        s = self.s; seen = lambda who=None: {l['id']: l.get('home') for l in s.api(who or self.boss, 'GET', self.path)[1]['letters']}; op = lambda l, who=None: s.api(who or self.boss, 'POST', f'{self.path}/letters/{l}/open')[1]
        l = self.found(open=True); self.assertEqual((op(l).get('home'), seen()), (None, {l: None}))      # he has no room yet
        home = s.api(self.ali, 'POST', 'rooms', {})[1]['id']; old = lambda: self.bot.db.execute('UPDATE rooms SET made=made-86400000 WHERE owner=?', (self.id,))
        self.assertEqual((op(l).get('home'), seen()), (None, {l: None})); old()      # a room made just now would tell that he is here just now
        self.assertEqual((op(l)['home'], seen()), (home, {l: home})); s.person('begona', 'Begona')
        for who in (self.ali, 'begona'): self.assertNotIn(home, json.dumps([seen(who), op(l, who), s.api(who, 'GET', self.path)[1]]))
        new = s.leave(self.ali, self.room)[1]['id']; self.assertNotIn('home', [x for x in s.api(self.boss, 'GET', self.path)[1]['letters'] if x['id'] == new][0]); self.assertEqual(op(new)['home'], home)      # first he has to find it
        own = s.api(self.boss, 'POST', f'{self.path}/letters', {'pos': [1, 1, 1], 'normal': [0, 1, 0], 'text': 'o‘zimga'})[1]['id']; self.assertNotIn('home', op(own))
        self.assertEqual(s.api(self.boss, 'GET', f'rooms/{home}')[0], 200); self.assertEqual(s.leave(self.boss, home, 'Senga ham!')[0], 200)
        moved = s.api(self.ali, 'POST', f'rooms/{home}/newlink')[1]['id']; self.assertNotIn(moved, json.dumps([seen(), op(l)])); time.sleep(.01); late = self.found(); self.assertEqual(seen(), {l: None, new: None, own: None, late: moved})      # the new link only for a letter from after it
        for block in ({'guestId': s.api(self.boss, 'GET', 'me')[1]['id']}, {'letterId': s.leave(self.boss, moved, anon=True)[1]['id']}):
            self.assertEqual(s.api(self.ali, 'POST', f'rooms/{moved}/block', block)[0], 200); self.assertEqual((seen()[late], op(late).get('home')), (None, None)); self.bot.db.execute('DELETE FROM blocks'); self.assertEqual(seen()[late], moved)
        s.api(self.ali, 'POST', 'rooms', {'onlyTelegram': True}); self.assertEqual(seen()[late], moved); self.bot.db.execute('UPDATE users SET tg=NULL WHERE tg=700'); self.assertEqual(self.s.app.store._homes({'id': self.room, 'owner': s.sql('SELECT owner FROM rooms WHERE id=?', self.room)[0][0]}, s.sql('SELECT owner FROM rooms WHERE id=?', self.room)[0][0]), {}); self.bot.db.execute("UPDATE users SET tg=700 WHERE name='Malika'")      # for guests from Telegram only: no way for somebody without it
    def test_a_room_made_between_two_letters(self):
        """His room is younger than the finding of his first letter: today none of his letters shows it, the later one neither. Side by side they would tell when he made it."""
        s = self.s; seen = lambda: {l['id']: l.get('home') for l in s.api(self.boss, 'GET', self.path)[1]['letters']}; a = self.found(); time.sleep(.01)
        home = s.api(self.ali, 'POST', 'rooms', {})[1]['id']; time.sleep(.01); b = self.found(); self.assertEqual(seen(), {a: None, b: None}); self.assertNotIn('home', s.api(self.boss, 'POST', f'{self.path}/letters/{b}/open')[1])
        self.bot.db.execute('UPDATE rooms SET made=made-86400000 WHERE owner=?', (self.id,)); self.assertEqual(seen(), {a: home, b: home})
    def test_no_way_back_into_the_next_room(self):
        """Whom he has blocked in one of his rooms, or for whom he changed its link, is not led into his room of the next holiday."""
        s = self.s; seen = lambda: [l.get('home') for l in s.api(self.boss, 'GET', self.path)[1]['letters']]; me = s.api(self.boss, 'GET', 'me')[1]['id']; home = s.api(self.ali, 'POST', 'rooms', {})[1]['id']; self.found(); self.assertEqual(seen(), [home]); was = s.config.theme
        for shut in (lambda: s.api(self.ali, 'POST', f'rooms/{home}/block', {'guestId': me}), lambda: self.bot.db.execute('DELETE FROM blocks') and s.api(self.ali, 'POST', f'rooms/{home}/newlink')):
            shut(); s.config.theme = 'navroz-2027'
            try: s.api(self.ali, 'POST', 'rooms', {}); self.bot.db.execute("UPDATE rooms SET made=made-86400000 WHERE theme='navroz-2027'"); self.assertEqual(seen(), [None]); self.bot.db.execute("DELETE FROM blocks"); again = seen()
            finally: s.config.theme = was
            self.bot.db.execute("DELETE FROM rooms WHERE theme='navroz-2027'")
            if shut.__code__.co_consts and 'guestId' in str(shut.__code__.co_consts): self.assertNotEqual(again, [None])      # it was the block and nothing else
    def test_no_way_back_from_nameless(self):
        """Of a letter without a name nothing says whether its writer has a room, or that there would be a way."""
        s = self.s; home = s.api(self.ali, 'POST', 'rooms', {})[1]['id']; self.bot.db.execute('UPDATE rooms SET made=made-86400000 WHERE id=?', (home,)); no = tg(703, 'Xonasiz'); s.person(no, 'Xonasiz'); a, b = self.found(anon=True), self.found(no, anon=True); all_ = s.api(self.boss, 'GET', self.path)[1]; self.assertNotIn(home, json.dumps(all_)); keys = [sorted(x) for x in all_['letters']]
        self.assertEqual(keys[0], keys[1]); self.assertNotIn('home', keys[0]); x, y = (s.api(self.boss, 'POST', f'{self.path}/letters/{i}/open')[1] for i in (a, b)); self.assertEqual(sorted(x), sorted(y)); self.assertNotIn(home, json.dumps(x))
        c = self.found(); self.assertEqual({l['id']: l.get('home') for l in s.api(self.boss, 'GET', self.path)[1]['letters']}, {a: None, b: None, c: home})      # one with his name says nothing about the one without
    def test_nameless_stays_nameless(self):
        """What the owner is answered and all he can ask for afterwards is the same, whoever wrote: from Telegram with the bot allowed or not, from a browser, blocked since."""
        s = self.s; no = tg(702, 'Botir', allows_write_to_pm=False); s.person(no, 'Botir'); s.person('brauzer', 'Zafar'); out = []
        for who in (self.ali, no, 'brauzer', self.ali):
            l = self.found(who, anon=True); last = len(out) == 3
            if last: s.api(self.boss, 'POST', f'{self.path}/block', {'letterId': l})
            n = s.api(self.boss, 'GET', 'me')[1]['news']; st, r = self.reply(l); r['reply'].pop('at'); self.round(); seen = s.api(self.boss, 'GET', self.path)[1]; text = json.dumps([r, seen, s.api(self.boss, 'GET', f'news?since={n}&wait=0')])
            for x in ('Alibek', 'Aliyor', 'aliyor_v', self.id, 'Botir', 'Zafar'): self.assertNotIn(x, text)
            self.assertNotRegex(text, r'\b70[12]\b')      # (a time may contain these digits)
            out.append((st, r, s.api(self.boss, 'GET', 'me')[1]['news'] - n, s.api(self.boss, 'GET', 'me')[1]['replyWaits']))      # the owner's own
        self.assertEqual(out, [(200, {'reply': {'text': 'Rahmat!'}}, 1, 0)] * 4); self.assertEqual([m['chat_id'] for m in self.tg.sent], [701, 701])
    def test_waits_for_leave(self):
        no = tg(702, 'Botir', allows_write_to_pm=False); self.s.person(no, 'Botir'); waits = lambda: self.s.api(no, 'GET', 'me')[1]['replyWaits']; self.assertEqual(waits(), 0); l = self.found(no); at = self.reply(l)[1]['reply']['at']; self.assertEqual(self.round(), 0); self.assertEqual(waits(), at)
        self.s.api(no, 'POST', 'me/write', {'allowed': True}); self.assertEqual(waits(), 0); self.assertEqual((self.round(), self.tg.sent[0]['chat_id']), (1, 702))
        self.tg.answers = [(403, {})]; b = self.found(no); at = self.reply(b)[1]['reply']['at']; self.round(); self.assertEqual((self.row(b)['state'], self.s.api(tg(702), 'GET', 'me')[1]['canWrite'], waits()), ('new', False, at)); self.assertEqual(self.round(), 0)
        self.bot.db.execute('UPDATE replies SET at=at-15*86400000'); self.s.api(no, 'POST', 'me/write', {'allowed': True}); self.assertEqual((self.round(), len(self.tg.sent)), (0, 1))       # too old to come out of the blue
    def test_trouble(self):
        l = self.found(); self.reply(l); self.tg.answers = [(429, {'retry_after': 7}), (500, {})]; self.round(); r = self.row(l); self.assertEqual((r['state'], r['tries']), ('new', 0)); self.assertGreater(self.bot.pause - time.monotonic(), 6); self.assertEqual(self.round(), 0)
        self.soon(); self.round(); r = self.row(l); self.assertEqual((r['state'], r['tries']), ('new', 1)); self.assertGreater(r['due'], time.time() + 3); self.bot.db.execute("UPDATE replies SET state='sending', due=0"); self.bot.pause = 0
        again = bot.Bot(self.s.config, self.log.append); self.assertEqual(self.row(l)['state'], 'new'); again.pool.shutdown(); again.db.close(); self.assertEqual((self.round(), len(self.tg.sent)), (1, 1))       # stopped in the middle: not lost
    def test_database_held_at_that_moment(self):
        """Something else holds the database just when the outcome should be written: it is written a little later, and the answer goes neither twice nor never."""
        self.bot.db.execute('PRAGMA busy_timeout=50'); other = sqlite3.connect(self.s.config.db, isolation_level=None, check_same_thread=False); ask = self.bot.tg.call
        def held(*a, **k):
            other.execute('BEGIN IMMEDIATE'); threading.Timer(1.4, lambda: other.execute('COMMIT')).start(); return ask(*a, **k)
        for answers, state, sent in ([], 'sent', 1), ([(500, {})], 'new', 1): l = self.found(); self.reply(l); self.tg.answers = answers; self.bot.tg.call = held; self.round(); self.bot.tg.call = ask; self.assertEqual((self.row(l)['state'], len(self.tg.sent)), (state, sent))
        other.close()
    def test_goes_with_its_letter(self):
        a, b = self.found(), self.found(); self.reply(a); self.reply(b); jobs = self.bot.replies(); self.assertEqual(self.s.api(self.boss, 'DELETE', f'{self.path}/letters/{a}')[0], 200); [self.bot.send_reply(p) for p in jobs]; self.assertEqual(len(self.tg.sent), 1)       # deleted while it was on its way
        self.assertEqual(self.s.api(self.ali, 'DELETE', 'me')[0], 200); self.assertEqual(self.bot.db.execute('SELECT COUNT(*) FROM replies').fetchone()[0], 0)
    def test_new_link_is_not_told(self):
        l = self.found(); time.sleep(.005); new = self.s.api(self.boss, 'POST', f'{self.path}/newlink')[1]['id']; self.path = 'rooms/' + new; since = self.s.api(self.ali, 'GET', 'me')[1]['news']; self.assertEqual(self.reply(l)[0], 200); self.round(); self.assertNotIn(new, json.dumps(self.tg.sent)); self.assertNotIn(new, json.dumps(self.s.api(self.ali, 'GET', f'news?since={since}&wait=0')))
    def test_words_of_strangers(self):
        """Nothing in them can be tapped as an address; a browser's owner, whom Telegram does not know, is not named."""
        text, _ = bot.reply_text('https://evil.uz/x ' * 20, 'evil.uz', 't.me/spam, evil。com, 10.30 da, A. Navoiy'); self.assertNotRegex(text, r'://|\w[.。][^\W\d_]{2}'); self.assertIn('10.30 da, A. Navoiy', text); self.assertIn('\u2026\n\n', text); self.assertLess(len(text), 4096)
        room = self.s.person('brauzer', 'Reklama', room=True); l = self.s.leave(self.ali, room)[1]['id']; self.path = 'rooms/' + room; self.s.api('brauzer', 'POST', f'{self.path}/letters/{l}/open'); self.assertEqual(self.reply(l, who='brauzer')[0], 200); self.round(); self.assertIn('Xona egasi javob yozdi:', self.tg.sent[0]['text']); self.assertNotIn('Reklama', self.tg.sent[0]['text'])
    def test_while_the_bot_runs(self):
        t = threading.Thread(target=self.bot.run); t.start(); l = self.found(); self.reply(l); end = time.time() + 8
        while not any('javob keldi' in m['text'] for m in self.tg.sent) and time.time() < end: time.sleep(.02)
        self.bot.stop.set(); t.join(30); self.assertEqual(len([m for m in self.tg.sent if 'javob keldi' in m['text']]), 1)

class Notifications(unittest.TestCase):
    def setUp(self):
        self.tg = FakeTelegram(); self.s = Running(TELEGRAM_API=self.tg.url); self.s.__enter__(); self.log = []; self.bot = bot.Bot(self.s.config, self.log.append); self.running = None
    def tearDown(self):
        self.bot.stop.set()
        if self.running: self.running.join(30)
        self.bot.pool.shutdown(); self.bot.db.close(); self.s.__exit__(); self.tg.shutdown(); self.tg.server_close()
    def owner(self, uid=700, may=True): who = {'tg': init_data(uid, f'Ega{uid}', allows_write_to_pm=may)}; self.s.person(who, f'Ega{uid}'); return who, self.s.api(who, 'POST', 'rooms', {'title': '', 'note': ''})[1]['id']
    def round(self):
        jobs = self.bot.due()
        for j in jobs: self.bot.send(j)
        return len(jobs)
    def soon(self): self.bot.db.execute("UPDATE outbox SET due=0 WHERE state='new'"); self.bot.pause = 0
    def start(self): self.running = threading.Thread(target=self.bot.run); self.running.start()
    def wait(self, f, t=8):
        end = time.time() + t
        while not f() and time.time() < end: time.sleep(.02)
        self.assertTrue(f())

    def test_letters_joined_into_one(self):
        _, room = self.owner(); Lola, Anvar = tg(31), tg(32); self.s.person(Lola, 'Lola'); self.s.person(Anvar, 'A @kanal t.me/x'); self.s.leave(Lola, room, 'sir'); self.assertEqual(self.round(), 1)
        m = self.tg.sent[0]; self.assertEqual(m['chat_id'], 700); self.assertEqual(m['text'], 'Lola xat yashirdi. Topasizmi?'); self.assertEqual(m['reply_markup']['inline_keyboard'][0][0]['url'], f'https://t.me/xona_test_bot?startapp=r_{room}')
        for who in (Lola, Lola, Anvar): self.s.leave(who, room)
        self.assertEqual(self.round(), 1); self.assertEqual(len(self.tg.sent), 2); self.assertEqual(self.tg.sent[1]['text'], '3 ta xat yashirildi. Topasizmi?'); self.assertEqual(self.round(), 0); self.s.leave(Anvar, room); self.round(); self.assertEqual(self.tg.sent[2]['text'], 'A kanal t me x xat yashirdi. Topasizmi?')
    def test_window_of_a_minute(self):
        self.s.config.join_seconds = 60; _, room = self.owner(); self.s.leave('Lola', room); self.assertEqual(self.round(), 0); due = self.bot.db.execute('SELECT due FROM outbox').fetchone()[0]; self.assertAlmostEqual(due - time.time(), 60, delta=2); self.s.leave('Lola', room); self.assertEqual(self.bot.db.execute('SELECT COUNT(*), MAX(due) FROM outbox').fetchone()[:], (1, due))
    def test_only_when_wanted(self):
        who, room = self.owner(may=False); self.s.leave('Lola', room); self.assertEqual(self.round(), 0); self.s.api(who, 'POST', 'me/write', {'allowed': True}); l = self.s.leave('Lola', room)[1]
        self.s.api(who, 'POST', f"rooms/{room}/letters/{l['id']}/open"); [self.s.api(who, 'DELETE', f"rooms/{room}/letters/{x['id']}") for x in self.s.api(who, 'GET', f'rooms/{room}')[1]['letters']]; self.assertEqual(self.round(), 0); self.assertEqual(self.tg.sent, [])
        self.s.api(who, 'POST', f'rooms/{room}/letters', {'pos': [1, 1, 1], 'normal': [0, 1, 0], 'text': 'o‘zimga'}); self.assertEqual(self.round(), 0)
    def test_retry(self):
        _, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(429, {'retry_after': 7}), (500, {}), (502, {})]
        self.assertEqual(self.round(), 1); o = self.bot.db.execute('SELECT * FROM outbox').fetchone(); self.assertEqual((o['state'], o['tries']), ('new', 0)); self.assertGreater(o['due'] - time.time(), 6); self.assertGreater(self.bot.pause - time.monotonic(), 6); self.assertEqual(self.round(), 0)
        for tries in (1, 2): self.soon(); self.round(); o = self.bot.db.execute('SELECT * FROM outbox').fetchone(); self.assertEqual((o['state'], o['tries']), ('new', tries)); self.assertGreater(o['due'], time.time() + 3)
        self.s.leave('Lola', room); self.soon(); self.round(); self.assertEqual(len(self.tg.sent), 1); self.assertIn('2 ta xat', self.tg.sent[0]['text']); self.soon(); self.assertEqual(self.round(), 0)
    def test_stop_on_403(self):
        who, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(403, {})]; self.round(); self.assertEqual(self.bot.db.execute('SELECT state FROM outbox').fetchone()[0], 'refused'); self.s.leave('Lola', room); self.soon(); self.assertEqual(self.round(), 0); self.assertEqual(len(self.tg.times), 1)
        self.assertFalse(self.s.api({'tg': init_data(700)}, 'GET', 'me')[1]['canWrite'])
    def test_giving_up_and_dead_line(self):
        _, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(500, {})] * 20
        for _ in range(20): self.soon(); self.round()
        o = self.bot.db.execute('SELECT * FROM outbox').fetchone(); self.assertEqual((o['state'], o['tries']), ('new', 20)); self.assertLess(o['due'] - time.time(), 721)       # an evening without a line is no reason to give up
        self.bot.db.execute('UPDATE outbox SET tries=149'); self.tg.answers = [(500, {})]; self.soon(); self.round(); self.assertEqual(self.bot.db.execute('SELECT state FROM outbox').fetchone()[0], 'failed'); self.s.leave('Lola', room); self.soon(); self.round(); self.assertIn('2 ta xat', self.tg.sent[-1]['text'])       # the next message counts what was given up
        self.bot.tg.host = '127.0.0.1:9'; self.bot.tg.drop(); self.tg.answers = []; self.s.leave('Lola', room); self.round(); self.assertEqual(self.bot.db.execute("SELECT tries FROM outbox WHERE state='new'").fetchone()[0], 1)
    def test_speed_and_start(self):
        """60 rooms get a message: all once, at most 25 a second; /start is answered in between."""
        rooms = [self.owner(1000 + i)[1] for i in range(60)]
        for i, r in enumerate(rooms): self.assertEqual(self.s.leave(f'g{i % 20}', r)[0], 200)
        self.tg.updates = [{'update_id': 5, 'message': {'chat': {'id': 1000, 'type': 'private'}, 'text': '/start r_' + rooms[0]}}, {'update_id': 6, 'message': {'chat': {'id': -5, 'type': 'group'}, 'text': '/start'}}, {'update_id': 7, 'my_chat_member': {'chat': {'id': 1001, 'type': 'private'}, 'new_chat_member': {'status': 'kicked'}}}, {'update_id': 8, 'message': None}]
        self.start(); self.wait(lambda: len(self.tg.sent) >= 60, 15); time.sleep(.5); t = self.tg.times
        self.assertGreater(min((b - a for a, b in zip(sorted(t), sorted(t)[25:])), default=9), .9); chats = [m['chat_id'] for m in self.tg.sent if 'yashirdi' in m['text']]; self.assertEqual(len(chats), len(set(chats))); self.assertGreaterEqual(len(chats), 59)
        hello = [m for m in self.tg.sent if m['text'] == bot.ASK]; self.assertEqual([m['chat_id'] for m in hello], [1000]); self.assertIn('l:ru:' + rooms[0], json.dumps(hello)); self.assertEqual(self.bot.db.execute('SELECT can_write FROM users WHERE tg=1001').fetchone()[0], 0)
    def test_bad_token_and_buttons(self):
        self.bot.tg.token = 'wrong'; self.start(); self.running.join(5); self.assertFalse(self.running.is_alive()); self.assertNotIn('wrong', ' '.join(self.log)); c = self.bot.c
        c.app_url = 'https://xona.example/'; self.assertEqual(self.bot.button('x', 'ROOM12')['inline_keyboard'][0][0]['web_app']['url'], 'https://xona.example/?room=ROOM12'); c.bot_app = 'xona'; self.assertEqual(self.bot.button('x', 'ROOM12')['inline_keyboard'][0][0]['url'], 'https://t.me/xona_test_bot/xona?startapp=r_ROOM12')
        c.bot_app = c.bot_username = ''; c.app_url = 'http://localhost/'; self.assertIsNone(self.bot.button('x'))

    def rows(self, q, *a): return [tuple(x) for x in self.bot.db.execute(q, a)]
    def test_strangers_words_stay_out(self):
        """What a browser guest calls himself never comes into Telegram; people known through Telegram are named."""
        _, room = self.owner()
        for i in range(3): self.s.person(f'b{i}', 'Hamma sendan kuladi'); self.s.leave(f'b{i}', room, sign='Hamma sendan kuladi')
        self.round(); self.s.leave('b0', room, sign='Hamma'); self.round(); T = tg(51, 'Dono'); self.s.person(T, 'Dono'); self.s.leave(T, room); self.round()
        self.assertEqual([m['text'].split(' xat ')[0] for m in self.tg.sent], ['3 ta', 'Bir mehmon', 'Dono'])
        self.assertEqual([bot.harmless(x) for x in ('हिन्दी.com', 'evil\u200d.com', 'a。com', 'evil.example/x', 'A. Navoiy', 'Ali.')], ['हिन्दी com', 'evil\u200d com', 'a com', 'evil example x', 'A. Navoiy', 'Ali.'])
    def test_pace(self):
        """At once; then a minute between two messages while the owner does not come, from the fifth on ten; at once again when he was there; after thirty in a day every hour."""
        self.assertEqual((server.Config({}).join_seconds, server.Config({}).pace_seconds, server.Config({}).messages_day), (3, 60, 30)); self.s.config.pace_seconds = 60; who, room = self.owner(); n = 0
        def wait():
            nonlocal n; n += 1; self.s.leave(tg(6000 + n), room); left = self.bot.db.execute("SELECT due FROM outbox WHERE state='new'").fetchone()[0] - time.time(); self.soon(); self.assertEqual(self.round(), 1); return round(left / 60)
        came = lambda: (self.s.sql('UPDATE rooms SET seen=0'), self.s.sql("UPDATE outbox SET due=due-1 WHERE state='sent'"), self.s.api(who, 'GET', f'rooms/{room}'))
        self.assertEqual([wait() for _ in range(7)], [0, 1, 1, 1, 1, 10, 10]); came(); self.assertEqual([wait() for _ in range(2)], [0, 1])
        while n < 30: came(); wait()
        came(); self.assertEqual(wait(), 60)
    def test_several_rooms(self):
        """Every message is about one room, says which, and its button leads there. Who has one room reads what he always read."""
        who, old = self.owner(); self.s.leave('Lola', old); self.round(); self.assertNotIn('Xona:', self.tg.sent[0]['text']); self.s.config.theme = NAVROZ; new = self.s.api(who, 'POST', 'rooms', {'title': 'Bahor', 'note': ''})[1]['id']; self.assertNotEqual(old, new)
        self.s.leave('Lola', new); [self.s.leave('Vali', old) for _ in range(2)]; self.assertEqual(self.round(), 2); got = {m['reply_markup']['inline_keyboard'][0][0]['url'].split('startapp=r_')[1]: m['text'] for m in self.tg.sent[1:]}; self.assertEqual(set(got), {old, new})
        self.assertIn('Bir mehmon xat yashirdi', got[new]); self.assertTrue(got[new].endswith('\n\nXona: Navroz 2027')); self.assertIn('2 ta xat', got[old]); self.assertTrue(got[old].endswith('\n\nXona: Yangi yil 2027'), got[old])
    def test_pace_for_several_rooms(self):
        """So many a day is for the owner, not for each of his rooms; a minute and ten are for the room he does not come to."""
        self.s.config.pace_seconds = 60; self.s.config.messages_day = 10; who, old = self.owner(); self.s.config.theme = NAVROZ; new = self.s.api(who, 'POST', 'rooms', {'title': '', 'note': ''})[1]['id']; n = 0
        def wait(room, come=False):
            nonlocal n; n += 1; self.s.leave(tg(7000 + n), room); left = self.bot.db.execute("SELECT due FROM outbox WHERE state='new'").fetchone()[0] - time.time(); self.soon(); self.assertEqual(self.round(), 1)
            if come: self.s.sql('UPDATE rooms SET seen=0'); self.s.sql("UPDATE outbox SET due=due-1 WHERE state='sent'"); self.s.api(who, 'GET', f'rooms/{room}')
            return round(left / 60)
        self.assertEqual([wait(old), wait(new), wait(old), wait(new, True), wait(new)], [0, 0, 1, 1, 0]); self.assertEqual(wait(old), 1)
        self.s.sql('UPDATE rooms SET seen=?', server.ms() + 9999999); self.assertEqual([wait(r) for r in (old, new, old, new)], [0] * 4); self.assertEqual([wait(old), wait(new)], [60, 60])
        def both(*rooms):
            nonlocal n
            for r in rooms: n += 1; self.s.leave(tg(7000 + n), r)
            return [round((self.s.sql("SELECT due FROM outbox WHERE state='new' AND room=?", r)[0][0] - time.time()) / 60) for r in (old, new)]
        self.assertEqual(both(old, new), [60, 120]); self.assertEqual(both(new, old), [60, 120])                 # letters come to both at once: the messages stand in one line, and more letters do not push them back
        self.s.sql("UPDATE outbox SET due=0 WHERE state='new' AND room=?", old); self.assertEqual(self.round(), 1); self.assertEqual(both(old), [180, 120])       # the rooms take turns
        self.soon(); self.assertEqual(self.round(), 2); self.s.sql("UPDATE outbox SET due=due-86400 WHERE n NOT IN (SELECT n FROM outbox ORDER BY n DESC LIMIT 9)"); self.assertEqual(both(old, new), [0, 60])      # one place left in the ten: only one of them gets it
    def test_night_is_silent(self):
        _, room = self.owner(); hour = time.gmtime(time.time() + self.bot.c.utc_offset * 3600).tm_hour; seen = []
        for quiet in ((hour, (hour + 1) % 24), ((hour + 1) % 24, (hour + 2) % 24), (0, 0)): self.bot.c.quiet = quiet; self.s.leave('Lola', room); self.round(); seen.append(self.tg.sent[-1].get('disable_notification', False))
        self.assertEqual(seen, [True, False, False]); self.assertEqual((server.Config({}).quiet, server.Config({'QUIET_HOURS': '0'}).quiet), ((2, 8), (0, 0)))
    def test_changed_key(self):
        """After /revoke nothing is lost: the bot stops, and the message goes out with the new key."""
        _, room = self.owner(); self.s.leave('Lola', room); self.bot.tg.token = 'old'; self.round(); self.assertTrue(self.bot.stop.is_set()); self.assertIn('BOT_TOKEN', self.log[0]); self.assertEqual(self.rows('SELECT state, tries FROM outbox') + self.rows('SELECT told FROM letters'), [('new', 0), (0,)])
        self.bot.stop.clear(); self.bot.tg.token = TOKEN; self.soon(); self.round(); self.assertEqual(len(self.tg.sent), 1)
    def test_our_own_mistake(self):
        """A refused button is not the owner's doing: he keeps his setting and gets the message later. The log says why, without the room's address."""
        _, room = self.owner(); self.s.leave('Lola', room); about = f"Bad Request: inline keyboard button URL 'https://x/?room={room}' is invalid"; self.tg.answers = [(400, {'about': about})]; self.round()
        self.assertEqual(self.rows('SELECT can_write FROM users WHERE tg=700') + self.rows('SELECT state FROM outbox'), [(1,), ('new',)]); self.assertIn('inline keyboard button URL', self.log[0]); self.assertNotIn(room, self.log[0]); self.soon(); self.round(); self.assertEqual(len(self.tg.sent), 1)
        self.s.leave('Lola', room); self.tg.answers = [(400, {'about': 'Bad Request: chat not found'})]; self.soon(); self.round(); self.assertEqual(self.rows('SELECT can_write FROM users WHERE tg=700'), [(0,)])
    def test_killed_while_sending(self):
        """What was being sent goes with the newer letters, once, also after the next start."""
        _, room = self.owner(); self.s.leave('Lola', room); self.bot.due(); self.s.leave('Vali', room); more = [bot.Bot(self.s.config, self.log.append)]
        try:
            for b in more: [b.send(j) for j in b.due()]; len(more) < 2 and more.append(bot.Bot(self.s.config, self.log.append))
            self.assertEqual(len(self.tg.sent), 1); self.assertIn('2 ta xat', self.tg.sent[0]['text']); self.assertEqual(self.rows("SELECT COUNT(*) FROM outbox WHERE state IN ('new','sending')"), [(0,)])
        finally: [(b.pool.shutdown(), b.db.close()) for b in more]
    def test_killed_after_joining(self):
        """An earlier letter, waiting because Telegram failed, and a new one: killed while both are on their way, the next start tells of both."""
        _, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(500, {})]; self.round(); time.sleep(.005); self.s.leave('Vali', room); self.soon(); self.assertEqual(len(self.bot.due()[0][2]), 2); b = bot.Bot(self.s.config, self.log.append)
        try: [b.send(j) for j in b.due()]; self.assertEqual(len(self.tg.sent), 1); self.assertIn('2 ta xat', self.tg.sent[0]['text'])
        finally: b.pool.shutdown(); b.db.close()
    def test_second_copy_touches_nothing(self):
        _, room = self.owner(); self.s.leave('Lola', room); self.bot.due(); lock = bot.only_one(self.s.config.db)
        p = subprocess.run([sys.executable, os.path.join(HERE, 'bot.py')], env={**os.environ, 'BOT_TOKEN': TOKEN, 'DB_PATH': self.s.config.db, 'TELEGRAM_API': self.tg.url}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=20); lock.close(); self.assertIn(b'already running', p.stdout); self.assertEqual(self.rows('SELECT state FROM outbox'), [('sending',)])
    def test_start_waits_for_telegram(self):
        self.tg.answers = [(429, {'retry_after': 1})]; self.tg.updates = [{'update_id': 5, 'message': {'chat': {'id': 1000, 'type': 'private'}, 'text': '/start'}}]; self.start(); self.wait(lambda: self.tg.sent, 5); self.assertEqual((len(self.tg.sent), self.log), (1, [])); self.assertGreater(self.tg.times[1] - self.tg.times[0], .9); self.assertGreater(self.bot.pause, 0)
    def test_blocked_between_two_tries(self):
        who, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(500, {})]; jobs = self.bot.due(); self.s.api(who, 'POST', f'rooms/{room}/block', {'guestId': self.s.api('Lola', 'GET', 'me')[1]['id']}); self.bot.send(jobs[0]); self.soon(); self.round(); self.assertEqual(self.tg.sent, [])

# ---------------------------------------------------------------- 1000 waiting browsers

async def load(n=1000, seconds=30, each=20):
    """n owners wait for news behind a proxy, from 50 addresses, with the real limits; every second `each` new guests open the page, look at a room and hide a letter."""
    with tempfile.TemporaryDirectory() as d:
        with contextlib.closing(socket.socket()) as x: x.bind(('127.0.0.1', 0)); port = x.getsockname()[1]
        p = subprocess.Popen([sys.executable, os.path.join(HERE, 'server.py')], env={**os.environ, 'PORT': str(port), 'DB_PATH': d + '/r.db', 'TRUST_PROXY': '1', 'BOT_TOKEN': ''}, stdout=subprocess.PIPE)
        rss = lambda: int(subprocess.check_output(['ps', '-o', 'rss=', '-p', str(p.pid)])) / 1024; cpu = lambda: subprocess.check_output(['ps', '-o', 'cputime=', '-p', str(p.pid)]).decode().strip()
        try:
            p.stdout.readline(); empty = rss()
            async def ask(line, who, body=b'', io=None):
                r, w = io or await asyncio.open_connection('127.0.0.1', port); w.write(f'{line} HTTP/1.1\r\nHost: x\r\nX-Guest: {secret(who)}\r\nX-Forwarded-For: 10.1.{int(who[1:]) % 50}.1\r\nContent-Length: {len(body)}\r\n\r\n'.encode() + body)
                head = await r.readuntil(b'\r\n\r\n'); size = int(re.search(rb'Content-Length: (\d+)', head).group(1)); out = await r.readexactly(size); return int(head[9:12]), json.loads(out) if b'json' in head else None, (r, w)
            rooms, lines = [], []
            async def owner(i):
                s, _, io = await ask('POST /api/me', f'o{i}', b'{"name":"Ega"}'); s, out, io = await ask('POST /api/rooms', f'o{i}', b'{"title":"x"}', io); rooms.append((i, out['id'])); lines.append((i, io))
            t = time.perf_counter()
            for k in range(0, n, 100): await asyncio.gather(*(owner(i) for i in range(k, min(n, k + 100))))
            made = time.perf_counter() - t; opened = rss(); rooms = dict(rooms); arrived = {}
            async def wait(i, io):
                since = 0
                while True:
                    s, out, _ = await ask(f'GET /api/news?since={since}', f'o{i}', io=io); since = out['since']
                    for e in out['events']: arrived[e['letterId']] = time.perf_counter()
            tasks = [asyncio.create_task(wait(i, io)) for i, io in lines]; await asyncio.sleep(2); waiting = rss(); sent, took, seen, bad = {}, [], [], 0
            async def write(k):
                nonlocal bad
                b = json.dumps({'pos': [k % 100, 5, 5], 'normal': [0, 1, 0], 'text': 'x' * 200, 'sign': 'M'}).encode(); room = rooms[k * 7 % n]; a = time.perf_counter(); s1, _, io = await ask('GET /', f'g{k}'); s2, _, io = await ask(f'GET /api/rooms/{room}', f'g{k}', io=io); seen.append(time.perf_counter() - a)
                a = time.perf_counter(); s, out, io = await ask(f'POST /api/rooms/{room}/letters', f'g{k}', b, io); took.append(time.perf_counter() - a); io[1].close()
                if s == s1 == s2 == 200: sent[out['id']] = a
                else: bad += 1
            t = time.perf_counter(); writes = seconds * each
            for k in range(0, writes, each): await asyncio.gather(*(write(i) for i in range(k, k + each))); await asyncio.sleep(max(0, t + (k / each + 1) - time.perf_counter()))
            wrote = time.perf_counter() - t; await asyncio.sleep(1); seen.sort(); delay = sorted(arrived[i] - a for i, a in sent.items() if i in arrived); took.sort(); at = lambda v, q: v[min(len(v) - 1, int(len(v) * q))] * 1000; idle = cpu(); await asyncio.sleep(5); peak = rss()
            for x in tasks: x.cancel()
            await asyncio.gather(*tasks, return_exceptions=True)
            print(f'{n} owners registered with rooms in {made:.1f} s ({2 * n / made:.0f} requests/s)\nmemory: empty {empty:.0f} MB, {n} connections {opened:.0f} MB, {n} waiting {waiting:.0f} MB, after the writes {peak:.0f} MB ({(waiting - empty) * 1024 / n:.0f} KB per waiting browser)\n'
                  f'{writes} new guests in {wrote:.0f} s, {each} at the same moment, errors {bad}\npage + room: p50 {at(seen, .5):.1f} ms, p95 {at(seen, .95):.1f} ms, max {seen[-1] * 1000:.1f} ms\nletter: answer p50 {at(took, .5):.1f} ms, p95 {at(took, .95):.1f} ms, max {took[-1] * 1000:.1f} ms\nnews reached {len(delay)}/{len(sent)} waiting owners: p50 {at(delay, .5):.1f} ms, p95 {at(delay, .95):.1f} ms, max {delay[-1] * 1000:.1f} ms\nserver cpu time in all: {idle}')
        finally: p.terminate(); p.wait(10); p.stdout.close()

if __name__ == '__main__':
    if '--load' in sys.argv: asyncio.run(load())
    else: unittest.main(warnings="ignore")
