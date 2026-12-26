#!/usr/bin/env python3
"""Tests of the server and the bot with a temporary database, free ports and a made-up Telegram. Nothing leaves this computer.

  python3 server/test_server.py            all tests
  python3 server/test_server.py --load     1000 waiting browsers + writing guests for half a minute: memory and delays
"""
import asyncio, base64, collections, concurrent.futures, contextlib, gzip, hashlib, hmac, http.client, http.server, io, json, os, re, shutil, signal, socket, sqlite3, subprocess, sys, tempfile, threading, time, unittest
from urllib.parse import urlencode

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import server, bot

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
        self.config = server.Config({'PORT': '0', 'DB_PATH': os.path.join(self.dir.name, 'data', 'rooms.db'), 'WEB_DIR': web, 'BOT_TOKEN': TOKEN, 'BOT_USERNAME': 'xona_test_bot', 'JOIN_SECONDS': '0', 'IP_RATE': '0', 'IP_ROOM_LETTERS_HOUR': '0', 'ROOM_LETTERS_HOUR': '0', 'IP_PEOPLE_HOUR': '0', **env})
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
        for pos in ([1, 2], [1, 2, 9999], [1, -50, 1], ['1', 2, 3], None, [True, 1, 1], {'x': 1}): self.assertEqual(s.leave('mehmon3', room, pos=pos)[1].get('error'), 'bad_place', pos)
        for word in ('NaN', 'Infinity', '-Infinity', '1e999', '9' * 400):
            st, _, d = s.raw('POST', f'/api/rooms/{room}/letters', ('{"text":"a","normal":[0,1,0],"pos":[1,1,%s]}' % word).encode(), {'X-Guest': secret('mehmon3')}); self.assertEqual((st, json.loads(d)['error']), (400, 'bad_place'), word)
        self.assertEqual(s.leave('mehmon3', room, normal=[0, 0, 0])[1]['error'], 'bad_place')
        for avatar in ({'a': {'b': 1}}, {'<b>': '1'}, {'a': '<script>'}, {str(i): 1 for i in range(30)}, [1]): self.assertEqual(s.api('mehmon3', 'POST', 'me', {'name': 'M', 'avatar': avatar})[1].get('error'), 'bad_avatar')
        for _ in range(9): self.assertEqual(s.leave('mehmon3', room)[0], 200)
        self.assertEqual(s.leave('mehmon3', room), (409, {'error': 'guest_full'}))
        for i in range(2): r = s.person(f'egasi3{i}', room=True); got = [s.leave('mehmon3', r) for _ in range(10)]
        self.assertEqual(got[-1][1]['error'], 'guest_full' if got[-1][0] == 409 else 'too_many_letters'); r = s.person('egasi3z', room=True); st, e = s.leave('mehmon3', r); self.assertEqual((st, e['error']), (429, 'too_many_letters'))       # 20 an hour in all rooms
        with server.Write(s.app.store.db) as db: db.executemany("INSERT INTO letters SELECT ?||'000000',?,writer,?,pos,normal,color,sign,text,open,1,NULL,0 FROM letters LIMIT 1", [(f'f{i}', r, f'c{i}aaaa') for i in range(200)])
        s.person('mehmon3b'); self.assertEqual(s.leave('mehmon3b', r), (409, {'error': 'room_full'}))

    def test_text_is_cleaned(self):
        s = self.s; room = s.person('egasi4', room=True); st, l = s.leave('mehmon4', room, 'a\u202eb\x00c\x1b[31m\r\n\r\n\r\n\r\nd\ud800e\u2066f\u200b', sign='  A\n\tB\u202e ')
        self.assertEqual((l['text'], l['sign']), ('abc[31m\n\ndef', 'A B')); st, l = s.leave('mehmon4', room, 'z' + '\u0335' * 200); self.assertLessEqual(len(l['text']), 4)
        family = 'o\u2018zbek \U0001F468\u200d\U0001F469\u200d\U0001F467 \u0416\u0451'; self.assertEqual(s.leave('mehmon4', room, family)[1]['text'], family)
        evil = "'); DROP TABLE letters;-- <script>alert(1)</script>"; self.assertEqual(s.leave('mehmon4', room, evil)[1]['text'], evil); self.assertEqual(s.api('mehmon4', 'GET', f'rooms/{room}')[1]['hidden'], 4)

    def test_blocking(self):
        s = self.s; room = s.person('egasi5', room=True); guest = s.person('yomon5')['id']; s.leave('yomon5', room); s.person('begona5')
        self.assertEqual(s.api('begona5', 'POST', f'rooms/{room}/block', {'guestId': guest})[0], 403); self.assertEqual(s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': 'nobody-here'})[0], 404)
        self.assertEqual(s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': guest}), (200, {'ok': True}))
        self.assertEqual(s.leave('yomon5', room), (403, {'error': 'blocked'})); self.assertEqual(s.api('yomon5', 'GET', f'rooms/{room}'), (403, {'error': 'blocked'}))
        r = s.api('egasi5', 'GET', f'rooms/{room}')[1]; self.assertEqual((r['guests'], len(r['letters'])), ([], 1)); s.api('egasi5', 'POST', f'rooms/{room}/unblock', {'guestId': guest}); self.assertEqual(s.leave('yomon5', room)[0], 200)
        s.api('egasi5', 'POST', f'rooms/{room}/block', {'guestId': guest, 'removeLetters': True}); self.assertEqual(s.api('egasi5', 'GET', f'rooms/{room}')[1]['letters'], [])

    def test_backup(self):
        s = self.s; room = s.person('egasi7', room=True); s.leave('mehmon7', room); folder = os.path.join(s.dir.name, 'copy')
        for _ in range(2): path = server.backup(s.config, folder)
        with contextlib.closing(sqlite3.connect(path)) as d: self.assertEqual(d.execute('SELECT COUNT(*) FROM letters WHERE room=?', (room,)).fetchone()[0], 1)
        self.assertEqual((len(os.listdir(folder)), os.stat(path).st_mode & 0o777), (1, 0o600))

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

OLD_SCHEMA = server.SCHEMA.replace(server.ROOMS, """(id TEXT PRIMARY KEY, owner TEXT NOT NULL UNIQUE REFERENCES users(id), title TEXT NOT NULL, note TEXT NOT NULL, theme TEXT NOT NULL, made INTEGER NOT NULL,
  only_tg INTEGER NOT NULL DEFAULT 0, linked INTEGER NOT NULL DEFAULT 0, seen INTEGER NOT NULL DEFAULT 0) WITHOUT ROWID""")          # word for word as it was while everybody had one room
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
            self.assertEqual({x[0] for x in s.sql('SELECT id FROM rooms')}, {a[0]}); me = s.api('birinchi', 'GET', 'me')[1]; self.assertEqual((me['name'], me['roomId'], [r['id'] for r in me['rooms']]), ('Ega', None, [a[0]])); self.assertEqual(s.sql("SELECT COUNT(*) FROM users WHERE name='Ega'")[0][0], 1)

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
        self.old = self.all('old.db'); self.new = {**self.old, 'rooms': [tuple(NEW_YEAR if x == 'yangi-yil' else x for x in r) for r in self.old['rooms']]}; self.assertNotEqual(self.old, self.new)
    def all(self, name):
        with contextlib.closing(sqlite3.connect(f'{self.d}/{name}')) as db: return {t: sorted(db.execute(f'SELECT * FROM {t}'), key=repr) for t in self.TABLES}
    def copy(self, name): shutil.copy(self.d + '/old.db', f'{self.d}/{name}'); return f'{self.d}/{name}'
    def test_nothing_is_lost(self):
        path = self.copy('r.db'); schema = lambda db: [(x['name'], (x['sql'] or '').replace('"rooms"', 'rooms')) for x in db.execute('SELECT name, sql FROM sqlite_master ORDER BY name')]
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
await again.forgetMe(); out.left = Object.keys(JSON.parse(box.get('xona.local')).rooms);""")
        with Running(BOT_TOKEN='') as s:
            nobody = s.api('egasi', 'GET', 'me')[1]; s.config.theme = 'navroz-2026'; s.person('egasi', 'Ega', room=True); s.config.theme = NEW_YEAR; time.sleep(.002); room = s.api('egasi', 'POST', 'rooms', {'title': 'Xona', 'note': 'Salom'})[1]['id']; s.leave('egasi', room); me = s.api('egasi', 'GET', 'me')[1]
            for x in (nobody, me): del x['news']                                                              # api.js keeps that for itself
            self.assertEqual(self.shape(got['nobody']), self.shape(nobody)); self.assertEqual(self.shape(got['me']), self.shape(me)); self.assertEqual(self.shape(got['room']), self.shape(s.api('egasi', 'GET', f'rooms/{room}')[1]))
        self.assertEqual((got['first'][0], got['first'][1], [(r['theme'], r['title'], r['hidden']) for r in got['first'][2]], got['kept']), (NEW_YEAR, True, [(NEW_YEAR, 'Xona', 0)], ['made', 'note', 'owner', 'theme', 'title']))
        self.assertTrue(got['same']); self.assertEqual((sorted((r['theme'], r['title'], r['hidden']) for r in got['me']['rooms']), got['room']['theme'], got['other']['theme'], got['other']['mine']), ([('navroz-2026', 'Bahor', 0), (NEW_YEAR, 'Xona', 1)], NEW_YEAR, 'navroz-2026', True))
        self.assertEqual(got['renamed'], [True, 'navroz-xonasi', 'no_room']); self.assertEqual(got['moved'], ['navroz-2026', True, [[True, 'navroz-2026', 'Bahor!', 0], [True, NEW_YEAR, 'Yangi', 1]]]); self.assertTrue(got['asked']); self.assertEqual(got['left'], [])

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
            full, empty, dressed = s.person('xonali', room=True), s.api('bosh', 'POST', 'rooms', {})[1]['id'], s.api('bezatgan', 'POST', 'rooms', {})[1]['id']; s.leave('yozgan', full); s.person(tg(46), 'Tg'); s.sql("UPDATE users SET made=made-? WHERE name<>'yangi'", 15 * 86400000); s.sql('UPDATE rooms SET made=made-?', 31 * 86400000)
            s.app.store.tidy(); self.assertEqual({x[0] for x in s.sql('SELECT name FROM users')}, {'yozgan', 'yangi', 'bezatgan', 'xonali', 'Tg'}); self.assertEqual({x[0] for x in s.sql('SELECT id FROM rooms')}, {full, dressed})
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
        with Running(TRUST_PROXY='1', IP_RATE='0.1') as s:                                                                                                   # the limit comes before the body
            self.assertEqual([s.raw('POST', '/api/me', b'{}', {'X-Forwarded-For': '10.0.5.3'})[0] for _ in range(2)], [401, 429]); c = line(s, '10.0.5.3'); self.assertEqual(answer(c), b'429'); c.close()
    def test_files_and_hello_limits(self):
        with Running(IP_RATE='1') as s:
            self.assertEqual({s.raw('GET', '/api/me', None, {'X-Guest': secret('a')})[0] for _ in range(15)}, {200, 429}); self.assertEqual({s.raw('GET', '/api/hello')[0] for _ in range(20)}, {200})         # refused hello would send the page into its trial mode
            got = [s.raw('GET', '/') for _ in range(300)]; self.assertEqual((got[0][0], got[-1][0]), (200, 429)); self.assertIn('retry-after', got[-1][1])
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

class FakeTelegram(http.server.ThreadingHTTPServer):
    daemon_threads = True
    def __init__(self):
        fake = self; self.sent, self.answers, self.updates, self.times = [], [], [], []
        class H(http.server.BaseHTTPRequestHandler):
            protocol_version = 'HTTP/1.1'
            def do_POST(self):
                b = json.loads(self.rfile.read(int(self.headers['Content-Length']))); token, method = self.path.split('/')[1:]; status, out = 200, {'ok': True, 'result': {}}
                if token != 'bot' + TOKEN: status, out = 401, {'ok': False}
                elif method == 'getUpdates':
                    fake.updates = [u for u in fake.updates if u['update_id'] >= b['offset']]; out['result'] = fake.updates
                    if not fake.updates: time.sleep(.05)
                elif method == 'sendMessage':
                    fake.times.append(time.monotonic()); status, extra = fake.answers.pop(0) if fake.answers else (200, {})
                    if status == 200: fake.sent.append(b)
                    else: out = {'ok': False, 'error_code': status, 'description': extra.get('about', ''), 'parameters': extra}
                d = json.dumps(out).encode(); self.send_response(status); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
            def log_message(self, *a): pass
        super().__init__(('127.0.0.1', 0), H); self.url = f'http://127.0.0.1:{self.server_address[1]}'; threading.Thread(target=self.serve_forever, daemon=True).start()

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
        m = self.tg.sent[0]; self.assertEqual(m['chat_id'], 700); self.assertIn('Lola', m['text']); self.assertIn('Sizga yangi xat yashirildi', m['text']); self.assertNotIn('sir', m['text'].split('Lola')[0]); self.assertEqual(m['reply_markup']['inline_keyboard'][0][0]['url'], f'https://t.me/xona_test_bot?startapp=r_{room}')
        for who in (Lola, Lola, Anvar): self.s.leave(who, room)
        self.assertEqual(self.round(), 1); self.assertEqual(len(self.tg.sent), 2); self.assertIn('3 ta yangi xat', self.tg.sent[1]['text']); self.assertIn('Lola va A kanal t me x', self.tg.sent[1]['text']); self.assertNotIn('@', self.tg.sent[1]['text']); self.assertNotIn('t.me', self.tg.sent[1]['text']); self.assertEqual(self.round(), 0)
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
        self.s.leave('Lola', room); self.soon(); self.round(); self.assertEqual(len(self.tg.sent), 1); self.assertIn('2 ta yangi xat', self.tg.sent[0]['text']); self.soon(); self.assertEqual(self.round(), 0)
    def test_stop_on_403(self):
        who, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(403, {})]; self.round(); self.assertEqual(self.bot.db.execute('SELECT state FROM outbox').fetchone()[0], 'refused'); self.s.leave('Lola', room); self.soon(); self.assertEqual(self.round(), 0); self.assertEqual(len(self.tg.times), 1)
        self.assertFalse(self.s.api({'tg': init_data(700)}, 'GET', 'me')[1]['canWrite'])
    def test_giving_up_and_dead_line(self):
        _, room = self.owner(); self.s.leave('Lola', room); self.tg.answers = [(500, {})] * 20
        for _ in range(20): self.soon(); self.round()
        o = self.bot.db.execute('SELECT * FROM outbox').fetchone(); self.assertEqual((o['state'], o['tries']), ('new', 20)); self.assertLess(o['due'] - time.time(), 721)       # an evening without a line is no reason to give up
        self.bot.db.execute('UPDATE outbox SET tries=149'); self.tg.answers = [(500, {})]; self.soon(); self.round(); self.assertEqual(self.bot.db.execute('SELECT state FROM outbox').fetchone()[0], 'failed'); self.s.leave('Lola', room); self.soon(); self.round(); self.assertIn('2 ta yangi xat', self.tg.sent[-1]['text'])       # the next message counts what was given up
        self.bot.tg.host = '127.0.0.1:9'; self.bot.tg.drop(); self.tg.answers = []; self.s.leave('Lola', room); self.round(); self.assertEqual(self.bot.db.execute("SELECT tries FROM outbox WHERE state='new'").fetchone()[0], 1)
    def test_speed_and_start(self):
        """60 rooms get a message: all once, at most 25 a second; /start is answered in between."""
        rooms = [self.owner(1000 + i)[1] for i in range(60)]
        for i, r in enumerate(rooms): self.assertEqual(self.s.leave(f'g{i % 20}', r)[0], 200)
        self.tg.updates = [{'update_id': 5, 'message': {'chat': {'id': 1000, 'type': 'private'}, 'text': '/start r_' + rooms[0]}}, {'update_id': 6, 'message': {'chat': {'id': -5, 'type': 'group'}, 'text': '/start'}}, {'update_id': 7, 'my_chat_member': {'chat': {'id': 1001, 'type': 'private'}, 'new_chat_member': {'status': 'kicked'}}}, {'update_id': 8, 'message': None}]
        self.start(); self.wait(lambda: len(self.tg.sent) >= 60, 15); time.sleep(.5); t = self.tg.times
        self.assertGreater(min((b - a for a, b in zip(sorted(t), sorted(t)[25:])), default=9), .9); chats = [m['chat_id'] for m in self.tg.sent if 'yashirildi' in m['text']]; self.assertEqual(len(chats), len(set(chats))); self.assertGreaterEqual(len(chats), 59)
        hello = [m for m in self.tg.sent if 'Assalomu' in m['text']]; self.assertEqual([m['chat_id'] for m in hello], [1000]); self.assertIn('startapp=r_' + rooms[0], json.dumps(hello)); self.assertEqual(self.bot.db.execute('SELECT can_write FROM users WHERE tg=1001').fetchone()[0], 0)
    def test_bad_token_and_buttons(self):
        self.bot.tg.token = 'wrong'; self.start(); self.running.join(5); self.assertFalse(self.running.is_alive()); self.assertNotIn('wrong', ' '.join(self.log)); c = self.bot.c
        c.app_url = 'https://xona.example/'; self.assertEqual(self.bot.button('x', 'ROOM12')['inline_keyboard'][0][0]['web_app']['url'], 'https://xona.example/?room=ROOM12'); c.bot_app = 'xona'; self.assertEqual(self.bot.button('x', 'ROOM12')['inline_keyboard'][0][0]['url'], 'https://t.me/xona_test_bot/xona?startapp=r_ROOM12')
        c.bot_app = c.bot_username = ''; c.app_url = 'http://localhost/'; self.assertIsNone(self.bot.button('x'))

    def rows(self, q, *a): return [tuple(x) for x in self.bot.db.execute(q, a)]
    def test_strangers_words_stay_out(self):
        """What a browser guest calls himself never comes into Telegram; people known through Telegram are named."""
        _, room = self.owner()
        for i in range(3): self.s.person(f'b{i}', 'Hamma sendan kuladi'); self.s.leave(f'b{i}', room, sign='Hamma sendan kuladi')
        self.round(); self.s.leave('b0', room, sign='Hamma'); self.round(); T = tg(51, 'Dono'); self.s.person(T, 'Dono'); self.s.leave(T, room); self.s.leave('b1', room); self.round()
        text = [m['text'].split('\n\n')[1] for m in self.tg.sent]; self.assertNotIn('Hamma sendan', ' '.join(text)); self.assertTrue(text[0].startswith('3 mehmon xonangizga'), text); self.assertTrue(text[1].startswith('Bir mehmon xonangizga'), text); self.assertTrue(text[2].startswith('Dono va yana 1 kishi xonangizga'), text)
        self.assertEqual([bot.harmless(x) for x in ('हिन्दी.com', 'evil\u200d.com', 'a。com', 'evil.example/x', 'A. Navoiy', 'Ali.')], ['हिन्दी com', 'evil\u200d com', 'a com', 'evil example x', 'A. Navoiy', 'Ali.'])
    def test_pace(self):
        """After a minute; then ten minutes and an hour while the owner does not come; at once again when he was there; after ten in a day every four hours."""
        self.s.config.join_seconds = 60; who, room = self.owner(); n = 0
        def wait():
            nonlocal n; n += 1; self.s.leave(tg(6000 + n), room); left = self.bot.db.execute("SELECT due FROM outbox WHERE state='new'").fetchone()[0] - time.time(); self.soon(); self.assertEqual(self.round(), 1); return round(left / 60)
        came = lambda: (self.s.sql('UPDATE rooms SET seen=0'), self.s.sql("UPDATE outbox SET due=due-1 WHERE state='sent'"), self.s.api(who, 'GET', f'rooms/{room}'))
        self.assertEqual([wait() for _ in range(4)], [1, 10, 60, 60]); came(); self.assertEqual([wait() for _ in range(2)], [1, 10])
        while n < 10: came(); wait()
        came(); self.assertEqual(wait(), 240)
    def test_several_rooms(self):
        """Every message is about one room, says which, and its button leads there. Who has one room reads what he always read."""
        who, old = self.owner(); self.s.leave('Lola', old); self.round(); self.assertNotIn('Xona:', self.tg.sent[0]['text']); self.s.config.theme = NAVROZ; new = self.s.api(who, 'POST', 'rooms', {'title': 'Bahor', 'note': ''})[1]['id']; self.assertNotEqual(old, new)
        self.s.leave('Lola', new); [self.s.leave('Vali', old) for _ in range(2)]; self.assertEqual(self.round(), 2); got = {m['reply_markup']['inline_keyboard'][0][0]['url'].split('r_')[1]: m['text'] for m in self.tg.sent[1:]}; self.assertEqual(set(got), {old, new})
        self.assertIn('Sizga yangi xat', got[new]); self.assertTrue(got[new].endswith('\n\nXona: Bahor (Navroz 2027)')); self.assertIn('2 ta yangi xat', got[old]); self.assertTrue(got[old].endswith('\n\nXona: Yangi yil 2027'), got[old])
    def test_pace_for_several_rooms(self):
        """Ten a day is for the owner, not for each of his rooms; ten minutes and an hour are for the room he does not come to."""
        self.s.config.join_seconds = 60; who, old = self.owner(); self.s.config.theme = NAVROZ; new = self.s.api(who, 'POST', 'rooms', {'title': '', 'note': ''})[1]['id']; n = 0
        def wait(room, come=False):
            nonlocal n; n += 1; self.s.leave(tg(7000 + n), room); left = self.bot.db.execute("SELECT due FROM outbox WHERE state='new'").fetchone()[0] - time.time(); self.soon(); self.assertEqual(self.round(), 1)
            if come: self.s.sql('UPDATE rooms SET seen=0'); self.s.sql("UPDATE outbox SET due=due-1 WHERE state='sent'"); self.s.api(who, 'GET', f'rooms/{room}')
            return round(left / 60)
        self.assertEqual([wait(old), wait(new), wait(old), wait(new, True), wait(new)], [1, 1, 10, 10, 1]); self.assertEqual(wait(old), 60)
        self.s.sql('UPDATE rooms SET seen=?', server.ms() + 9999999); self.assertEqual([wait(r) for r in (old, new, old, new)], [1] * 4); self.assertEqual([wait(old), wait(new)], [240, 240])
        def both(*rooms):
            nonlocal n
            for r in rooms: n += 1; self.s.leave(tg(7000 + n), r)
            return [round((self.s.sql("SELECT due FROM outbox WHERE state='new' AND room=?", r)[0][0] - time.time()) / 60) for r in (old, new)]
        self.assertEqual(both(old, new), [240, 480]); self.assertEqual(both(new, old), [240, 480])                 # letters come to both at once: the messages stand in one line, and more letters do not push them back
        self.s.sql("UPDATE outbox SET due=0 WHERE state='new' AND room=?", old); self.assertEqual(self.round(), 1); self.assertEqual(both(old), [720, 480])       # the rooms take turns
        self.soon(); self.assertEqual(self.round(), 2); self.s.sql("UPDATE outbox SET due=due-86400 WHERE n NOT IN (SELECT n FROM outbox ORDER BY n DESC LIMIT 9)"); self.assertEqual(both(old, new), [1, 241])      # one place left in the ten: only one of them gets it
    def test_night_is_silent(self):
        _, room = self.owner(); hour = time.gmtime(time.time() + self.bot.c.utc_offset * 3600).tm_hour; seen = []
        for quiet in ((hour, (hour + 1) % 24), ((hour + 1) % 24, (hour + 2) % 24), (0, 0)): self.bot.c.quiet = quiet; self.s.leave('Lola', room); self.round(); seen.append(self.tg.sent[-1].get('disable_notification', False))
        self.assertEqual(seen, [True, False, False]); self.assertEqual((server.Config({}).quiet, server.Config({'QUIET_HOURS': '0'}).quiet), ((22, 8), (0, 0)))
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
            self.assertEqual(len(self.tg.sent), 1); self.assertIn('2 ta yangi xat', self.tg.sent[0]['text']); self.assertEqual(self.rows("SELECT COUNT(*) FROM outbox WHERE state IN ('new','sending')"), [(0,)])
        finally: [(b.pool.shutdown(), b.db.close()) for b in more]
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
