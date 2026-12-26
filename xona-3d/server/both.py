#!/usr/bin/env python3
"""The server and the bot in one container (Railway and places like it): starts both, starts one again when it falls, stops both together.
Settings come from the environment, as in .env.example. Without BOT_TOKEN only the server runs."""
import os, signal, subprocess, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); over = []
for s in (signal.SIGTERM, signal.SIGINT): signal.signal(s, lambda *_: over.append(1))
names = ['server.py'] + (['bot.py'] if os.environ.get('BOT_TOKEN', '').strip() else [])          # the server first: it makes the database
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
