#!/usr/bin/env python3
"""The owner's panel: a small site of its own, apart from the game. Python 3.9+, standard library only.

  python3 server/panel.py      (runs beside server.py on the same computer, with a port and a web address of its own)

It opens from the button "Admin panel" that bot.py shows to those in ADMIN_IDS. Telegram signs who has opened the page; every answer asks again whether that
person is in ADMIN_IDS. The page itself (panel/) holds no numbers. The database is opened for reading only. Nothing about people is written to the log.
"""
import gzip, http.server, io, json, os, re, signal, sqlite3, sys, threading, time
from urllib.parse import parse_qs, quote

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from server import ApiError, Buckets, Config, check_init_data
from admin import Panel

PAGES = {'/': ('index.html', 'text/html; charset=utf-8'), '/panel.js': ('panel.js', 'text/javascript; charset=utf-8'), '/panel.css': ('panel.css', 'text/css; charset=utf-8')}      # nothing else is ever read from the disk
HOURS = 12                                                                  # so long one opening of the panel lasts
HEAD = {'X-Content-Type-Options': 'nosniff', 'Referrer-Policy': 'no-referrer', 'X-Robots-Tag': 'noindex, nofollow', 'Cache-Control': 'no-store', 'Permissions-Policy': 'camera=(), microphone=(), geolocation=(), payment=()',
        'Content-Security-Policy': "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src data:; base-uri 'none'; form-action 'none'; frame-ancestors https://web.telegram.org https://*.telegram.org"}

class Question(io.RawIOBase):
    """What a caller sends: at most so many bytes and seconds in all, however slowly they drip in."""
    def __init__(self, sock, size, seconds): self.sock, self.left, self.end = sock, size, time.monotonic() + seconds
    def readable(self): return True
    def readinto(self, b):
        if self.left <= 0: raise ConnectionError('too long')
        self.sock.settimeout(max(.001, self.end - time.monotonic())); n = self.sock.recv_into(memoryview(b)[:self.left]); self.left -= n; return n

class Handler(http.server.BaseHTTPRequestHandler):
    server_version, sys_version, timeout = 'panel', '', 10                    # HTTP/1.0: one question, one connection; Caddy stands in front
    def log_message(self, *_): pass
    def setup(self): super().setup(); self.rfile.close(); self.rfile = io.BufferedReader(Question(self.connection, 32768, self.timeout))
    def send(self, status, data, kind='application/json; charset=utf-8', **more):
        self.connection.settimeout(self.timeout); self.send_response(status); squeeze = len(data) > 1400 and 'gzip' in self.headers.get('Accept-Encoding', '')
        if squeeze: data = gzip.compress(data, 5, mtime=0)
        for k, v in {**HEAD, 'Content-Type': kind, 'Content-Length': str(len(data)), 'Vary': 'Accept-Encoding', **({'Content-Encoding': 'gzip'} if squeeze else {}), **more}.items(): self.send_header(k, v)
        self.end_headers()
        if self.command != 'HEAD': self.wfile.write(data)
    def caller(self): return (self.headers.get('X-Forwarded-For', '').split(',')[-1].strip()[:64] if self.server.c.trust_proxy else '') or self.client_address[0]
    def do_GET(self):
        s = self.server; path, _, query = self.path.partition('?')
        with s.lock: wait = s.speed.take(self.caller())
        if wait: return self.send(429, b'{"error":"too_fast"}', **{'Retry-After': str(wait)})
        if path in PAGES: return self.send(200, s.pages[path], PAGES[path][1])
        try: out = self.answer(path, query) if path.startswith('/api/') else None; status = 200 if out is not None else 404; out = {'error': 'nothing_here'} if out is None else out
        except ApiError as e: status, out = e.status, {'error': e.code}
        except sqlite3.OperationalError as e: status, out = 503, {'error': 'busy'}; print('panel, database:', e, file=sys.stderr, flush=True)
        except Exception as e: status, out = 500, {'error': 'server'}; print('panel:', type(e).__name__, file=sys.stderr, flush=True)
        self.send(status, json.dumps(out, ensure_ascii=False, separators=(',', ':')).encode('utf-8', 'replace'))
    do_HEAD = do_GET
    def answer(self, path, query):
        c = self.server.c; kind, _, raw = self.headers.get('Authorization', '').partition(' ')
        user = check_init_data(raw if kind == 'tma' else '', c.bot_token, HOURS * 3600)
        if user['id'] not in c.admins: raise ApiError(403, 'not_admin')
        q = {k: v[-1] for k, v in parse_qs(query, max_num_fields=8).items()}
        number = lambda k, most: int(q[k]) if re.fullmatch(r'[0-9]{1,6}', q.get(k, '')) and int(q[k]) <= most else None
        ask = {'/api/summary': lambda p: p.summary(), '/api/people': lambda p: p.people(number('day', 99999), q.get('find', ''), number('page', 1999) or 0, q.get('kind', '')),
               '/api/rooms': lambda p: p.rooms(q.get('find', ''), number('page', 1999) or 0), '/api/faces': lambda p: p.faces(q.get('of', ''))}.get(path)
        if not ask: return None
        db = sqlite3.connect(f'file:{quote(os.path.abspath(c.db))}?mode=ro', uri=True, timeout=5, isolation_level=None)
        try: db.row_factory = sqlite3.Row; db.execute('BEGIN'); return ask(Panel(db, c))      # one moment for all numbers of an answer
        finally: db.close()

class Site(http.server.ThreadingHTTPServer):
    daemon_threads, request_queue_size = True, 64
    def __init__(self, config, folder=None):
        folder = folder or os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'panel'); self.c, self.lock, self.speed, self.room = config, threading.Lock(), Buckets(5., 60), threading.BoundedSemaphore(24)
        self.pages = {p: open(os.path.join(folder, name), 'rb').read() for p, (name, _) in PAGES.items()}; super().__init__((config.host, config.panel_port), Handler)
    def process_request(self, request, address):
        """At most so many at once: the panel must never take the game's place."""
        if not self.room.acquire(blocking=False): return self.shutdown_request(request)
        try: super().process_request(request, address)
        except BaseException: self.room.release(); raise                       # no thread could be started: the place is given back
    def process_request_thread(self, request, address):
        try: super().process_request_thread(request, address)
        finally: self.room.release()
    def handle_error(self, *_): pass                                          # a caller who hung up

if __name__ == '__main__':
    c = Config()
    if c.panel_fault: raise SystemExit(c.panel_fault)
    if not (c.bot_token and c.admins): raise SystemExit('BOT_TOKEN or ADMIN_IDS is empty: nobody could open the panel')
    site = Site(c); print(f'panel runs on port {site.server_address[1]}', flush=True)
    for s in (signal.SIGINT, signal.SIGTERM): signal.signal(s, lambda *_: threading.Thread(target=site.shutdown).start())
    site.serve_forever()
