#!/usr/bin/env python3
"""Takes a picture of a page (WebGL works) in a private, invisible Chrome with its own empty profile.

  python3 tools/shot.py URL OUT.png [--size 390x844] [--seconds 6] [--js "code to run first"] [--touch]
Prints the page's console messages and whatever the page puts into window.__report (as JSON).
Uses only Chrome's own debugging port and the standard library. The profile is deleted afterwards."""
import argparse, base64, json, os, shutil, socket, struct, subprocess, sys, tempfile, time, urllib.request

class Socket:
    """Just enough of a WebSocket client for one local connection."""
    def __init__(self, url):
        host, path = url[5:].split('/', 1); name, port = host.split(':')
        self.s = socket.create_connection((name, int(port)), 60)
        key = base64.b64encode(os.urandom(16)).decode()
        self.s.sendall(f'GET /{path} HTTP/1.1\r\nHost: {host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n'.encode())
        head = b''
        while b'\r\n\r\n' not in head: head += self.s.recv(1)
        self.n = 0; self.events = []
    def read(self, k):
        b = b''
        while len(b) < k:
            c = self.s.recv(k - len(b))
            if not c: raise EOFError
            b += c
        return b
    def frame(self):
        whole = b''
        while True:
            a, b = self.read(2); n = b & 127
            if n == 126: n = struct.unpack('>H', self.read(2))[0]
            elif n == 127: n = struct.unpack('>Q', self.read(8))[0]
            whole += self.read(n)
            if a & 128: return json.loads(whole) if (a & 15) in (0, 1) else None
    def send(self, text):
        d = text.encode(); m = os.urandom(4); n = len(d)
        h = b'\x81' + (bytes([128 | n]) if n < 126 else bytes([254]) + struct.pack('>H', n) if n < 65536 else bytes([255]) + struct.pack('>Q', n))
        self.s.sendall(h + m + bytes(c ^ m[i & 3] for i, c in enumerate(d)))
    def call(self, method, **params):
        self.n += 1; me = self.n
        self.send(json.dumps({'id': me, 'method': method, 'params': params}))
        while True:
            f = self.frame()
            if f is None: continue
            if f.get('id') == me:
                if 'error' in f: raise RuntimeError(f"{method}: {f['error']}")
                return f['result']
            self.events.append(f)

def main():
    p = argparse.ArgumentParser(); p.add_argument('url'); p.add_argument('out')
    p.add_argument('--size', default='390x844'); p.add_argument('--seconds', type=float, default=6)
    p.add_argument('--scale', type=float, default=1); p.add_argument('--js', default=''); p.add_argument('--after', type=float, default=1.5, help='seconds between --js and the picture')
    p.add_argument('--touch', action='store_true'); a = p.parse_args()
    w, h = map(int, a.size.split('x')); profile = tempfile.mkdtemp(prefix='xona-shot-')
    chrome = subprocess.Popen(['/Applications/Google Chrome.app/Contents/MacOS/Google Chrome', '--headless=new', f'--user-data-dir={profile}', '--no-first-run', '--no-default-browser-check',
        '--disable-extensions', '--disable-sync', '--mute-audio', '--use-angle=metal', '--remote-debugging-port=0', f'--window-size={w},{h}', 'about:blank'], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        port_file = os.path.join(profile, 'DevToolsActivePort'); t = time.time()
        while not os.path.exists(port_file) or not open(port_file).read().strip():
            if time.time() - t > 20: sys.exit('Chrome did not start')
            time.sleep(.05)
        port = open(port_file).read().split()[0]
        pages = json.load(urllib.request.urlopen(f'http://127.0.0.1:{port}/json'))
        c = Socket(next(x for x in pages if x['type'] == 'page')['webSocketDebuggerUrl'])
        c.call('Page.enable'); c.call('Runtime.enable'); c.call('Log.enable')
        c.call('Emulation.setDeviceMetricsOverride', width=w, height=h, deviceScaleFactor=a.scale, mobile=a.touch)
        if a.touch: c.call('Emulation.setTouchEmulationEnabled', enabled=True, maxTouchPoints=5)
        c.call('Page.navigate', url=a.url); time.sleep(a.seconds)
        def run(code):
            r = c.call('Runtime.evaluate', expression=code, awaitPromise=True, returnByValue=True)
            return ('ERROR ' + r['exceptionDetails'].get('exception', {}).get('description', '?')) if 'exceptionDetails' in r else r['result'].get('value')
        if a.js: print('js:', json.dumps(run(a.js), ensure_ascii=False)); time.sleep(a.after)
        open(a.out, 'wb').write(base64.b64decode(c.call('Page.captureScreenshot', format='png')['data']))
        report = run('JSON.stringify(window.__report??null)')
        for e in c.events:
            if e['method'] == 'Runtime.consoleAPICalled': print(e['params']['type'] + ':', ' '.join(str(x.get('value', x.get('description', ''))) for x in e['params']['args'])[:600])
            if e['method'] == 'Runtime.exceptionThrown': print('EXCEPTION:', e['params']['exceptionDetails'].get('exception', {}).get('description', '')[:800])
            if e['method'] == 'Log.entryAdded' and e['params']['entry']['level'] in ('error', 'warning'): print('log:', e['params']['entry']['text'][:300], e['params']['entry'].get('url', ''))
        print('report:', report); print('picture:', a.out)
    finally:
        chrome.terminate()
        try: chrome.wait(5)
        except subprocess.TimeoutExpired: chrome.kill(); chrome.wait()
        shutil.rmtree(profile, ignore_errors=True)
main()
