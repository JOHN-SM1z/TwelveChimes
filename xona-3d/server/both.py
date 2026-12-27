#!/usr/bin/env python3
"""The server, the bot and the owner's panel in one container: starts them, starts one again when it falls, stops them together.
Settings come from the environment, as in .env.example. Without BOT_TOKEN only the server runs; the panel needs ADMIN_IDS and PANEL_URL too."""
import os, signal, subprocess, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); over = []
for s in (signal.SIGTERM, signal.SIGINT): signal.signal(s, lambda *_: over.append(1))
has = lambda *names: all(os.environ.get(n, '').strip() for n in names)
names = ['server.py'] + ['bot.py'] * has('BOT_TOKEN') + ['panel.py'] * has('BOT_TOKEN', 'ADMIN_IDS', 'PANEL_URL')          # the server first: it makes the database
runs, due, wait = dict.fromkeys(names), dict.fromkeys(names, 0), dict.fromkeys(names, 1)
while not over:
    for n in names:
        p, now = runs[n], time.time()
        if p and p.poll() is None:
            if now - p.since > 60: wait[n] = 1
            continue
        if p: print(f'{n} ended with {p.returncode}, again in {wait[n]} s', flush=True); runs[n] = None; due[n] = now + wait[n]; wait[n] = min(wait[n] * 2, 60)
        if now >= due[n]: runs[n] = p = subprocess.Popen([sys.executable, '-B', os.path.join(HERE, n)]); p.since = now; time.sleep(1)
    time.sleep(.3)
left = [p for p in runs.values() if p and p.poll() is None]
for p in left: p.terminate()
for p in left:
    try: p.wait(8)
    except subprocess.TimeoutExpired: p.kill()
