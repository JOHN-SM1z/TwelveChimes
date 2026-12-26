# Momiq: Yangi yil xonasi (web and Telegram)

The New Year room of Twelve Chimes as a light 3D game for phones: it runs in a browser and is made to open inside Telegram as a Mini App.
You make your own Qorbobo or Qorqiz, get your own room, share its link, and a guest hides a letter anywhere in it. You are told about it, search the room (warm / cold) and read it.
Shapes, textures and light are converted from the Unity project in this repository (`../TwelveChimes`). The Unity game itself is not changed by anything here.

## Try it
- Only the game, no server (letters stay in this browser): `python3 -m http.server 8123 --bind 127.0.0.1 --directory xona-3d/web`, then open http://localhost:8123
- With rooms, letters and news: `python3 xona-3d/server/server.py`, then open http://127.0.0.1:8124
- Python 3.9 or newer is enough. There is no build step; three.js 0.180.0 comes from a CDN, so the page needs the internet.
- Putting it online and connecting the bot: [server/README.md](server/README.md) (in Uzbek). The bot's token belongs only in `server/.env`, which git ignores.

## Folders
- `web/`: the game (`js`, `css`, `data`, `tex`), its own test pages in `web/test`
- `server/`: rooms, letters, news, the Telegram bot, and `test_server.py`
- `tools/`: make the 3D files from the Unity project (Python with numpy and Pillow)
- [DESIGN.md](DESIGN.md): how everything works and fits together

## State, December 26, 2026
Works on one Mac in Chrome, tested by scripts: walking, climbing every object in the room and the tree to its top, catching toys that swing, branches that bend, free look, hiding and finding letters with owner and guest on the real server. The whole path through the bot was tested only with a made-up Telegram.
Not tested: a real phone, Safari, Telegram itself, many real players. Not online anywhere; the `Dockerfile` (server and bot in one container, database on a volume at `/data`) has not been built yet.
Known: tapping the jump button at random on the way up the tree makes him fall more often than before the toys could be caught.
Next: a real phone, then online. Rooms for other holidays: the server is ready for them (`THEME`), their decorations are not made.
`web/test/naive.glb` (a raw export used by three old test pages) is left out because of its size.
