# Yangi yil xonasi: the 3D game Twelve Chimes, for phones, in Telegram and the browser

The owner's wish, in short: *the existing game itself, its own 3D graphics, adapted to phones with joysticks, as light as possible; not a simple 2D page.*
The pivot: you make your own Qorbobo **avatar** -> you get your own **room** (the game's New Year room) -> you share its **link** ->
a friend comes in as a tiny Qorbobo, walks and climbs through the room, and **hides a letter anywhere** -> you get a **notification** ->
you come back and **search the 3D room** (warm / cold) until you find and read it.
Players speak Uzbek: every text on the screen is Uzbek (Latin; write o‘ and g‘ with U+2018, tutuq belgisi ’ U+2019). Code and comments: English, short.

## Hard rules
- The Unity game in `../TwelveChimes` is READ-ONLY. Never write there, no git commands there. Its art belongs to its makers: use only what is needed.
- No downloads to this Mac, no installs. Tools here: python3 (3.9, numpy, PIL incl. WebP), Google Chrome. No node, no npm.
- three.js 0.180.0 comes from the CDN by import map (copy it from web/test/naive.html): `three`, `three/addons/`. No other libraries. Plain ES modules, no build step.
- No personal data, names of real people, e-mail addresses, tokens or keys in any file. Nothing is published.
- Own only YOUR files (table below). Need something from another module? Use the contract. If a contract must change, say so in your report.
- Temporary files go to the scratch folder named in your task, not here. Own test pages: `web/test/<module>.html`.

## Tools you have
- `tools/unity.py`: reads the game's scene, shapes, materials; already converted to web coordinates. READ ITS DOCSTRINGS FIRST.
- `tools/glb.py`: writes .glb (quantised, instancing, skins, morphs). Materials there carry only names.
- `tools/shot.py URL OUT.png [--size 390x844] [--seconds 6] [--js CODE] [--touch]`: a picture of a page in an invisible Chrome with WebGL. Look at your pictures with the Read tool. Use it a lot.
  The page may set `window.__report = {...}`; it is printed.
- A server runs at http://localhost:8123 and serves `web/`. Do not start another on that port, do not stop it.
- `web/test/naive.html?p=x,y,z&t=x,y,z`: the raw room without textures, to orient yourself (camera at p looking at t).
- Reference pictures of the real game: `../TwelveChimes/Store/Screenshots/*.jpg`, `../TwelveChimes/Store/Reference/title-screen.jpg`. This is the look to reach.
- The game's code: `../TwelveChimes/TwelveChimes/Assets/_Project/Scripts` (World = shapes grown by code, Editor = how the room was built, Player = movement). `_Project/Settings/*.asset` = numbers.

## World
- Coordinates: three.js, right-handed, y up, 1 unit = the game's unit. web = (x, y, -z) of Unity. Yaw 0 looks along +z; forward = (sin yaw, 0, cos yaw).
- The avatar is 1.8 units tall and 0.4 in radius: a toy on the floor of a real room. Trunk of the fir: x = z = 0, 150 high. Room: floor 300 x 360 around 0,0, ceiling 162 or so.
  Cabinet west (x about -75), the armchair at (0, 0, 152), Mosh the cat asleep on its arm, floor lamp (38, 86, 152), window at (12, 88, -186), dining table around (-75, 45, -106), TV at (146, 62, 80), gifts at about (13, 0, -8.5), (14, 0, -1), (14, 0, 6).
- First tree branch: 13.2 up; the branches go round the trunk like stairs, 2.8 apart, without a gap up to 148; star at 153. Five of the 62 are our own, where the original has none (49.6, 52.4, 55.2, 76.9, 78.95): `NEW_BRANCHES` in tools/room_colliders.py. After a change there run room_colliders.py, then tree.py (it grows their wood and needles and moves the boughs out of the way).

## Budget (a cheap Android phone inside Telegram's WebView)
- Everything together at most 2.5 MB over the network (three.js not counted), aim lower. At most ~110 draw calls and ~250k triangles in the worst view, ~150k typical.
- No post-processing. No real-time shadows of the whole room: ONE shadow map drawn once. At most 1 shadow light + 2 point lights + hemisphere.
- No garbage every frame (reuse vectors). No layout reads in the frame loop.
- Quality levels: 'low' | 'mid' | 'high' (see world.js); the game starts at 'mid' on phones and steps down by itself when frames are slow.

## Files and owners
| Owner | Files |
|---|---|
| room | tools/room.py, tools/simplify.py -> web/data/room.glb, web/data/materials.json, web/data/colliders.json, web/data/places.json, web/tex/*.webp |
| tree | tools/tree.py -> web/data/tree.glb (+ web/tex/tree_*.webp), web/js/tree.js, web/js/trim.js (cotton, sawn top, star, young shoots, near tinsel: grown when the tree loads, not in tree.glb) |
| people | tools/people.py -> web/data/people.glb, web/js/people.js |
| world | web/js/world.js, web/js/garland.js, web/js/snow.js |
| presents | tools/gifts.py -> web/data/gifts.json, web/tex/gifts_shade.webp; web/js/gifts.js, web/test/gifts.html |
| avatar | web/js/avatar.js |
| player | web/js/player.js, web/js/controls.js, web/js/camera.js, web/css/controls.css |
| what swings | web/js/toys.js, web/js/limbs.js, web/test/swing.js, web/test/swing.html |
| server | server/*, web/js/api.js, web/js/tg.js |
| flow | web/index.html, web/js/app.js, web/js/ui.js, web/js/letters.js, web/js/hiding.js, web/js/texts.js, web/css/app.css, web/icons/* |

## Data contracts
**materials.json**: `{ "<name>": {"kind":"std"|"glass"|"leaf"|"glow", "color":"#rrggbb" (sRGB), "map":"tex/x.webp"?, "normalMap":"tex/y.webp"?, "normalScale":1, "repeat":[sx,sy]?, "offset":[ox,oy]?,
  "roughness":0..1, "metalness":0..1, "emissive":"#rrggbb"?, "emissiveIntensity":1?, "opacity":1?, "alphaTest":0.5?, "doubleSide":bool?, "vertexColors":bool?, "castShadow":bool?, "receiveShadow":bool?} }`
  UVs in the .glb files are Unity's (origin bottom left): textures are loaded with flipY = true. The tree and people owners write their own `web/data/materials.tree.json`, `web/data/materials.people.json` in the same form.
  Plain-coloured things are merged into a few vertex-colour materials (`VC_Matte`, `VC_Satin`, `VC_Gloss`, `VC_Metal`); vertex colours are stored LINEAR.
**room.glb / tree.glb / people.glb**: nodes; a node's `extras.group` may be 'near' (only drawn within `extras.range` units of the camera; default always).
**colliders.json**: `{"boxes":[{"c":[x,y,z],"h":[hx,hy,hz],"q":[x,y,z,w],"tag":"","surface":""}], "capsules":[{"a":[..],"b":[..],"r":0.5,"tag":"Branch"}], "spheres":[{"c":[..],"r":1,"tag":""}], "cones":[{"c":[x,y,z],"h":half,"r":[below,above],"tag":"","surface":"","cup":[radius,height of its floor],"open":1}]}` static, active ones only, in web coordinates. A cone stands upright (legs, dishes, glasses, lamp). A box may have `fold: {n, a[], b[], d[], t}`: cloth, its front (+z) hangs in folds; the depth is read from the rows and columns of d; t: a thin sheet with the same folds on its back (curtains).
  The room owner writes boxes (floor, walls, furniture, gifts, shelves, books) and every other static collider of the scene INCLUDING the tree's branches and trunk and the tinsel strands. All of it is made by tools/room_colliders.py from the shapes that are seen; seen and hard agree within about .3 u where he can touch them.
  Where furniture looks solid but has no collider (dining table top and chairs, TV, armchair cushions, window sill) add boxes that fit what is seen, so the avatar can stand there and never walks through furniture.
**places.json**: `[{"id":"archa","name":"Archa tagi","pos":[x,y,z],"yaw":0}]` six to eight good spots to jump to (under the tree, on the big gift, cabinet shelf, armchair arm, table, window sill, tree top, TV), feet position, checked against the colliders.
**gifts.json**: the presents that are not in room.glb, see PRESENTS. `gifts: [[x,y,z (middle), hx,hy,hz (half sizes), yaw, tilt (degrees), paper 0..7, ribbon 0..4, band 0..3, bow 0..5, shade]]`; `ways: { south|east|north|west|pile|table: [[x,z,top]...] }` = the steps, for tests; `floors`, `soft`, `under` = the soft shadows. Their boxes are NOT in colliders.json: world.js adds them. `giftBows(data)` in gifts.js gives the bows as rough boxes too (`world.bows`): nobody bumps into them and no letter sticks to them (`noRay`), but they hide what is behind them, so hiding.js asks them for the question, for his face afterwards and for the mark.

## JavaScript contracts (exact names)
```js
// world.js
export async function createWorld(canvas, { quality, onProgress }) // onProgress(0..1)
// -> { scene, camera, renderer, colliders, places, quality, setQuality(q), update(dt, t, focus /*Vector3*/), render(), resize(),
//      raycast(origin, dir, maxDist) -> { point:Vector3, normal:Vector3, distance } | null   // against what is SEEN (room+tree), not the avatar
//      stats() -> { calls, triangles, fps } , root /*Group with the static world*/ , setMood('evening'|'night') }
// tree.js
export async function createTree({ loadGltf, makeMaterials, quality }) // -> { group, update(dt, t, cameraPos), setQuality(q) }
// gifts.js
export async function createGifts({ makeMaterials, patchMaterial, quality }) // -> { group, boxes /* world.js puts them into colliders.boxes before anybody sees colliders */, data, setQuality(q) }
export function giftBoxes(data) // gifts.json -> the same boxes ({ c, h, q, tag:'Gift', surface:'Card' }), for tests without a picture
// people.js
export async function createPeople({ loadGltf, makeMaterials }) // -> { group, update(dt, t, playerPos) }: Mosh the cat; opens one eye when somebody comes near
// world.js also exports: loadGltf(url) -> Promise<gltf>, makeMaterials(urlOfJson) -> Promise<{ get(name) -> THREE.Material, applyTo(root) }>
// avatar.js
export const AVATAR_PARTS   // [{ key:'kind', name:'Kim', options:[{ id:'bobo', name:'Qorbobo', color? }, ...] }, ...] everything the maker screen offers
export function defaultAvatar(); export function randomAvatar(); export function cleanAvatar(any) // always a valid config (small JSON of ids)
export function createAvatar(config) // -> { group (feet at 0,0,0; looks along +z), setConfig(c), setState(state, speed), emote('wave'|'hide'|'find'|'cheer'|'hush'), update(dt), dispose(), height:1.8,
//      hold(thing|null, { eye, reach, pat }), holding /* the thing in his hand | null */ }   see THE LETTER IN HIS HAND
// states: 'idle' 'run' 'jump' 'fall' 'land' 'hang' 'climb' (pulls himself up over an edge) 'scale' (hand over hand up a wall) 'frozen'
// player.js
export class Player { constructor(colliders); pos; vel; yaw; state; grounded; speed; teleport(pos, yaw); update(dt, input, cameraYaw); lastSafe }  // input: { x:-1..1, y:-1..1 (forward), jump:bool (pressed since last frame), jumpHeld }
// controls.js
export class Controls { constructor(rootElement); input /*as above*/; look:{x,y} /*radians since last read*/; zoom; read() /*fills them, once per frame*/; setEnabled(b); setVisible(b); onTap /*(x,y)=>void, a short tap that was no drag*/ }
// camera.js
export class FollowCamera { constructor(camera, colliders); yaw; pitch; distance; update(dt, player, look, zoom); behind(player) }
// limbs.js (branches and boughs give way), toys.js (what hangs on a thread swings): see THINGS THAT SWING
export class Limbs { constructor(solids, branches, stems); step(h); load(k, out, weight, x, z); push(k, out, x, y, z); at(k, out, into, lee); bunch(x, y, z, least, into); calm }   // made by tree.group.userData.hang.give(player.solids) -> player.limbs
export class Toys { constructor(rows, solids, { limbs, calm, there }); live; held; get(no); is(toy); stir(k); step(h, player); run(dt, player); quiet(player); cast(...); onClink /*(strong, toy)=>void*/ }   // player.toys = world.toys; rows = tree.group.userData.toys.rows; withoutToys(colliders, rows): the room without them as hard things
// letters.js
export function createLetters(world) // -> { group, setLetters([{id,pos,normal,color,opened}]), ghost(pos|null, normal, color), nearest(pos) -> {id, distance}|null, update(dt,t,playerPos), reveal(id), remove(id),
//      inHand(color) -> the one envelope for avatar.hold (always the same Object3D, new paper), plant(letter, from) -> Promise /* from: that Object3D (starts exactly where it is) or a Vector3 */ }
// hiding.js (pure geometry, no state)
export function picture({ world, solids, place, normal, player, eye, fov, aspect, free:{top,bottom}, others }) // -> { stand:Vector3|null, seen, yaw, from, at, up }: the picture of the question
export function inTheWay(eye, place, feet, thing); export function covers(eye, place, feet, tall); export function facing(world, solids, feet, yaw, far) // -> { yaw, room }
// api.js (server if there is one, otherwise everything in localStorage so that the page always works alone)
export const api // { mode:'server'|'local', init() -> me, saveAvatar(name, avatar), createRoom({title, note, onlyTelegram?, theme?}) , getRoom(id), leaveLetter(roomId, { pos, normal, color, sign, text, open }), openLetter(roomId, letterId), deleteLetter(roomId, letterId), blockGuest(roomId, guestId, { removeLetters }), onNews(callback) -> stop, link(roomId),
//   newLink(roomId) -> room with a NEW id, cleanRoom(roomId) -> { removed }, forgetMe(), telegram:bool /* the server has a bot */ }   see OWNER'S CONTROLS
// me: { id, name, avatar|null, roomId|null, rooms:[{ id, theme, title, made, hidden }], telegram:bool }   see A ROOM FOR EVERY HOLIDAY
// room: { id, title, note, theme:'yangi-yil-2027', owner:{name, avatar}, mine:bool, hidden:n, canLeave:bool, onlyTelegram:bool, guests:[{id,name,avatar,at}], letters:[...] }
//   canLeave: this visitor may hide a letter here (false for a browser guest in a room with onlyTelegram)
//   guests for the OWNER: everybody who left a letter. For anybody else: only the writers of found open letters, with at:null and an id that is good in this room only
//   letters for the OWNER: all, without the text until opened: { id, pos, normal, color, from, at, opened, open } (openLetter returns { ...letter, sign, text })
//   letters for a GUEST: only letters already found by the owner that were marked open to everybody, with text, and the guest's own letters
//   every letter has mine:bool (I wrote it); the owner's own letters come with their text
// news: { type:'letter'|'opened'|'taken', roomId, letterId, at, from }; 'taken' = a guest took a letter back out of my room: app.js asks for the room again and says nothing; 'opened' has roomId '' when the letter was written before the link was changed (the writer is not told the new one): look the letter up by letterId
// tg.js
export const tg // { inside:bool, startParam, user, ready(), haptic(kind), share(url, text), back(callback|null), askToWrite() -> Promise<bool>, insets:{top,bottom,left,right}, close() }  safe outside Telegram
```
Frame order in app.js: controls.read -> player.update -> people.update -> avatar.setState/update -> camera.update -> letters.update -> world.update -> world.render.

## The game, in rules
- Movement: much faster than the original, for phones: walk 7, run 15 u/s (joystick amount), jump about 3.4 u high, catches edges and branches by itself after a jump (reach like the game's: up to 2.8 above the feet) and climbs up while the stick is pushed. No grip, no health, no game over.
  Falling is harmless. Falling out of the world: back to lastSafe. In the tree a fall of more than 4.5 u steers him to a branch or, when he pushes toward the trunk, back to it: he holds on again.
- Climbing hand over hand (player.js, mode WALL, state 'scale'): the trunk (2 u/s, past the branches about 2.2 in all), and EVERY thing in both rooms (5 u/s, curtains 7): cabinet and its shelves, armchair, cat, lamp, curtains from both sides, radiator and pipe, window frame, door frame, skirting, wall carpet, plates, television and its board, table, dishes, chair, fridge, presents, star. Only the bare walls, the ceiling, the floor and the panes are not (`scale` 0 in FEEL). He leans with the surface (`lean`), goes round a small thing that is in his way (`sidestep`), over a rim (`reachOver`), up on the outer side of a rim or neighbour (`clear`), under a lamp shade along its wires to the rim, from the curtain onto its rail, from the cabinet's shelf edge on. It begins when he pushes against it for .25 s within 35 degrees, or at once in the air; wedged between two presents after .5 s. Running past or round a thing does not begin it: a cloth is judged as a whole, not by the fold he touches; the skirting board needs .6 s. Stick up = up, back = down, to the side = round it, no stick = he stays there, jump = to a branch near by; without one in reach he does not let go, he gives himself a pull up (stick up) or jumps off the wall (stick down or none). At the top he pulls himself up. Under a table top `under()` looks on all four sides of the leg, along the leg's own axes, for the cloth or the edge, and he goes round to it.
  The same push goes on meaning "up" until the thumb turns, wherever the camera is by now, and on the trunk over every branch on the way (`upX`, `upY`): a thumb held up brings him from the carpet to the tip in 65 to 71 s, and tapping "Sakrash" meanwhile only makes it quicker: a jump does not end the push (tapping used to throw him off the trunk every time). From branch to branch by jumping it takes 35 to 65 s. The camera follows by the state and `speed` (5 = as quick as it goes there, also on the slow trunk).
- The way up is seen: snow lies on the branches he can climb and on no others, near the trunk they are bare, and a small warm light (`showNext` in tree.js) stands on the next one up while he is in the tree; on the floor, up to 30 u away, it stands on the trunk itself at 3.6 u, on his side. The second hint at the start says it too. The cotton round the foot is thin (at most .35 u, `growFoot` in trim.js): he walks over it, and it does not dissolve.
- What hangs in the tree goes as ONE thing when it stands before the lens or between the lens and him: bulbs, balls, toys, shoots, cones and strips of tinsel shrink or draw back (`keepThing`, `limb_`, `grown_` in tree.js; TOYS, BALL, TINSEL in trim.js), never as dots. The star with its brass pole turns to pale glass as a whole (`Tree_StarGhost`), like a branch, and does not stop the lens (player.js: its box is not `solid`). The cap of cotton never goes. The room's own 'Tinsel' is the far shape; within 12.5 u of the lens 'TinselNear' (thin twisted foil) takes its place tuft by tuft (`setTinsel`).
- **Wedged** (`trapped()`, `squeeze()` in player.js): who pushes for .8 s and gets nowhere, on the floor between presents or on a wall under something, is lifted onto the nearest free top of an upright present in his direction (at most 6.5 u up, 2.6 u aside, never more than 1 u through something else over him, such as the chair). Without this a gap between two presents could hold him for ever.
- Nobody watches: Grandma was taken out (the user's decision, Dec 26). There is no danger, no being caught and nothing to switch off. The armchair is empty, Mosh the cat sleeps on its arm.
- Hiding: button "Xat yashirish" -> he WRITES first (max 300 characters, colour, "Boshqalar ham o‘qisin" off by default, with his name or anonymous) -> he holds the letter, walks and taps a place (up to `HIDE` 34 u away; there is no wandering ring and no "here" button) -> confirm (he stands beside the place and reaches toward it) -> the letter goes from his hand to the place, he pats it and puts a mitten to his lips. A tap that hits no place says why. See THE LETTER IN HIS HAND, THE FIRST VISIT.
- Finding: temperature from the distance to the nearest unopened letter: Sovuq > 60, Salqin 60-35, Iliq 35-18, Issiq 18-8, Juda issiq < 8. Within 4 u of it a button "Ochish". An envelope is about 0.9 u wide, stuck to the surface, with a soft glint visible within 25 u only.
- "Joylar": jump to one of the places at once, so nobody has to walk for minutes.

## PRESENTS (the user's wish, Dec 26: very many presents under the fir, and one can climb by them to the tree and to the table)
- One source: `tools/gifts.py` (one seed, always the same heap, about 10 s) -> gifts.json -> gifts.js draws them AND gives their boxes to world.colliders. Never move a present by hand in the json. After a change of furniture in colliders.json run it again: it stops when something hangs, sticks in something else or stands in a way.
- 94 round the trunk and 38 at the table, besides the three old ones of room.glb. Big boxes, stacks, flat ones that lean, slim ones between big ones, long rolls, hat boxes, small ones on top.
- Ways up, steps of at most 3.05 u, tops at least 3.2 u wide, each step touches the next. To the lowest branches (13.2 and 16): **south** from the start place over the small old present, **east** from the carpet, **north** from the window side, **west** from the cabinet side along the back. **pile** (left of the start) ends on a present at 10.8. To the table: nine steps at the chair's south side, its seat (27), five more on the seat, the cloth (45.1). All of them work with jumping and catching alone.
- Kept free (free_room in gifts.py): a ring of 6 u round the trunk, the way from the start to the trunk, the start and its camera, the host, the garland's button and its cable, the room above the big old present (avatar maker), the old toy. Everything stays within 36 u of the trunk; every walk on the floor is at least 4.8 u wide.
- Leaning ones (tilt) cannot be caught by the edge: never put one on a way. Bows are not solid and no letter sticks to them (`noRay`): where he stands or climbs their loops lie down flat (attribute `aBow` = way from the paper, uniform `uBowHim`, gifts.js `yielding`) and rise again behind him.
- Cost: 3 draw calls, 15,500 triangles (low: 7,100, no bevels), one picture of 2048 x 1024 with 8 papers painted at start (low: 1024 x 512): the room's three papers, the red one once more in green, and four drawn by gifts.js. Files: 34 KB together, 16 KB packed.
- `web/test/gifts.html`: a careless player (pushes up to 30 degrees beside, jumps when he comes to a stop) on every way, back down, dropped over the whole heap to find traps, width of the walks. `?only=ways,down,traps,floor&tries=10&error=30&trace=south`.

## THINGS THAT SWING (the user's wish, Dec 26: "when he jumps from the top of a present onto a toy he must cling to it, and it swings in the direction he jumped"; branches sink under him, needles hold)
Two modules without three.js, so that they run in a plain JavaScript shell. `player.limbs` and `player.toys` may both be missing (web/test/player.html): then everything is hard, as it was.
- **Order in one step** (1/120 s, in player.js `update`): `limbs.step`, `ride()` (he goes with the branch under him; not in mode SWING), his own `step`, `toys.step`, `toys.put` (he goes with the toy). While player.update does not run (a menu, a letter) app.js calls `toys.run` and the boughs wait. Then the picture: `userData.toys.draw(toys, his place)` before `world.update`.
- **Number of a bough** `k`: > 0 a hard branch (row of `branches` + 1, also `Shape.limb`), < 0 a soft one: -(stem + 1), 0 nothing. `out`: u along a hard one, 0..1 along a soft one. `hang.where(x, y, z)` gives both for a place at rest.
### toys.js
- 160 of glass and wood, the 8 big ones, the pine cones: a heavy point on a thread (`long` from knot to middle), turning about it. Asleep they cost nothing. They wake when he touches them, when their bough moves more than `shaken`, or by `stir(k)`; at most about 12 awake; alone they hang still again after 5 to 11 s. Drawn: asleep in the tree's own meshes, awake with their own matrix there (`aHang.x` < 0), the big ones by uniforms: only TWO of those at once can be seen swinging, one he holds always (three awake at once: .07 % of the time when played on purpose round them).
- **He takes hold** (mode 4 SWING, state 'cling'): in a jump or fall when it is in his way, on foot only by pushing against it for `FEEL.toyWait` .25 s, against a thin shaft `toyThin` .17 s (it slips aside sooner). Running past never does. On the way through the air player.js `aimed()` picks: a branch before a toy, a toy before green. Leaping from a branch or the trunk, a toy that hangs more than 1 u below him never beats a branch, and a higher branch gives way to a toy only when he has stood for `FEEL.toyAim` .5 s and it hangs within 10 u: otherwise whoever hammers the button on the way to the star is drawn off to the toys outside and falls (simulated, 5 and 7 taps a second from the top of the heap: 36 of 64 arrived within 4 minutes, with this rule 125 of 128). The branch he meant turns out too high: `lateToy()`, from the top of the jump the toy in his way will do. Not those that are drawn only from afar (`far`, there() is false): he cannot see them when he is near.
- **The first swing** (`leap()`, TUNE.leap .52 rad): jumped onto, a toy goes out at least so far HIS way, also a heavy ball met slowly or from below; what stands in its way still stops it. This is the best moment of the game: from the presents, to and fro in 3 s 18 / 50 / 93 degrees (least, middle, most of 126 jumps; before `leap`, `bounceHim` and the small `rub` 9 / 27 / 88).
- **Then**: the stick pumps with the swing, the button jumps off with it (`fling`), the thumb up under a branch brings him onto it (`toyUp`), against something hard it bounces: `bounceHim` .8 with him, `bounce` .45 alone. A ball that lies on a present rolls over it (`lift`, `rub`).
- **Past the toy he leaves** (`past`, `skirt()`, `outside()`, `beside()`): with the thumb pushed he goes over or round every toy he lets go of, never through it, and with the button alone he pushes himself off away from it and looks for the next one the way he leaves (`goX, goZ`), not the way he faces.
- **A second tap does not let go** (FEEL `toyFirm, toyTwice, toyHurry`): for .4 s after he has taken hold the button does nothing, and for 1.2 s when that tap comes within .75 s of the one before, because an excited child taps twice.
- **A new kind of toy needs a `line`** (in SHAPES, or in its row): pairs [so far below the knot, so thick it is drawn there], unscaled, from the cap to its end; his hands, boots and coat go by it (`girth()`), and without one he holds it as if it were a pine cone.
- **Touched in passing** (`brush()`, `gives` .55): glass is heavy, it takes just over half of his speed, 23 degrees in the middle; pushed straight or deeper than .1 u it takes all, or he would run through it.
- **Never inside anything**: a turn that goes into something hard is taken back. When its BOUGH carries it there, `aside()` tilts it out. `grab()` refuses where his body would be more than .06 u in something. A thin one that leans on the wrong side of a branch for 2 s goes home through it.
- To tune: `heavy`, `light` (how slow with him, how quick alone), `take`, `most`, `leap`, `gives`; each has its reason beside it in TUNE. `calm` .5 = prefers-reduced-motion.
### limbs.js
- The 62 hard branches tilt about the trunk like stiff springs, the soft boughs bend, most at the tip. `load()` is a pull and is said again in EVERY step for as long as it is there, `push()` one knock, `at()` how far a place on it is moved now: the shapes he stands on, the shaders, toys, letters and the mark all ask the same `at()`.
- On the tip: 3.7 degrees while he stands. Landing from 3 u: a dip of 5 to 6 degrees for .2 to .3 s, never more than `BEND.most` (6.6). He stays on it and the lens takes the dip late (VIEW.bob).
- **Green to hold** (player.js `tryGreen`, `inGreen`): falling, with no branch in reach, he takes a thick bough, hangs, goes hand over hand, pulls himself up. Last of all catches.
- The wind of his passing (`wake...`) moves green near him, not the toy he hangs on (`body(..., swings)`).
### The lens on a toy (camera.js)
It goes along with .3 of the swing. A ball never stands between him and the lens (`round`, `turnToy`). Between presents (toy 45) something pressed the lens to 2 u: closer than 3.4 u it now turns behind him, at `turnFree`, when a ray says that it is free there, and looks at his middle instead of over his head.
### Tests
`web/test/swing.html?only=first,chain,leave,pass,wander,menu,dip,climbs` (all of it within 20 s; `&many=1000` minutes, `&tries=10`), the same `swing.js` runs in a shell. What must stay: `leave` (off every toy, to 12 sides) errors empty, rise under 3.4, deep under .2; `wander` out, nan, stuck empty, deepOn under .05; `pass` held 0; `first` missed at most 1 or 2; `climbs` slower and failed empty, so every object is climbed as fast as with everything hard.
- Careless climbs to the star must START where a player starts: on top of the presents, or somewhere free on the carpet. From (14, 0, 13), the place of the oldest tests, he stands among the presents now, five of eight kinds never got away from there, with and without toys: the test, not the player. From the top of the heap (9, 10.4, -7) all eight kinds arrive, 20 of 20.

## THE LETTER IN HIS HAND (the user's wish, Dec 26: while hiding, the letter is seen in his hand)
- **avatar.hold(thing, { eye, reach })**: `thing` = an Object3D with `userData.size = [w, h]` in u and `userData.scale`, its face along +z. `eye` (the camera) and `reach` (the place) are live world Vector3: change them, do not send new ones. He holds it out at about (0.6, 1.23, 0.13) on the camera's side (the right hand unless the camera is on his left; it changes hands in front of him) and its face always turns to `eye`. Both hands busy (every state that is not in `FREE_HANDS`: hang, climb, anything new) -> it lies on his back, further out over a sack. With `reach` he turns his head there and stretches that arm, kneels for low places, stands on his toes for high ones.
  `hold(null)` puts it away. `hold(null, { reach })`: it has just left his hand, the arm stays stretched. `hold(null, { reach, pat:true })`: two pats (0.75 s), then the arm goes down. Nothing is allocated per frame.
- **app.js**: `inHand()` in the frame loop is the only caller while hiding: modes aim, write, confirm with a draft -> in the hand, on paper `S.draft.color`; every other mode -> away. So no path can leave it in his hand. The one in his hand has a thin light edge (`rim` in letters.js), or a red envelope would be lost before the red carpet and the armchair.
- **One mark**: the ring in the room (letters.js). It shows the place of the question and, for an owner, the first letter (`letters.point`). A tap looks at the place touched, then at six spots beside it (`BESIDE`); places behind him, behind the letter or under his feet are not offered (`inTheWay`), also not to a tap. Nor is a place where a letter would hang in the air or that nobody can come to (`lies()` in hiding.js, app.js `aimAt`): at least three corners must touch (.32 u), or, on a pole or a branch, its middle and both ends of one middle line; and farther than 4.6 u from him there must be a floor before it (at most 45 u below) or a thing one climbs. A tap on a bad place looks at the nearest good one round the finger. On a toy and on the wood among the needles a letter need not lie flat, it hangs on the thing (`aimAt` says yes at once to a hit with a `rest`, a toy that is awake, and to one of `castWood`); everywhere else it must (`lies`).
- **The question** (`question()` + hiding.js): first a free standing spot beside the place (at most 3.3 u higher or 4.5 u lower than he is, the place at most 4.4 u above his feet), then a camera from which place, hat and feet are all above the words, he at least 0.72 u beside the line of sight. No spot: he stays where he is, small, reaching. Bows count as things in the way (`world.bows`): 8 points round the place, his hat, face and coat and the letter in his hand cost points when something hides them. Nothing at all: the place alone, seen from where he is in the picture too if there is such a point. Only the figure moves (`S.stand`); the player goes there after "Ha", so "Boshqa joy" gives back exactly the old position, also on the trunk.
- **After "Ha"** the camera stays: flight, pats, then `faceMe()`: he turns round, `emote('hush')`, his face beside the panel. While he hangs or climbs he keeps holding on and the picture stays.
- Cancel keeps a draft that has text (it waits until the next "Xat yashirish"); an empty one is dropped. `keepDraft()` in app.js also keeps it in sessionStorage (`xona.drafts`, one for each room), so neither a reload nor a walk to another room loses it; it is gone when the letter is sent or the tab closed. The avatar maker does the same (`xona.maker`: name and look).
- While the letter is on its way ("Yuborilmoqda…") all three buttons, the back button and the news wait: no second letter, no way back to one that has gone.
- In a browser the browser's own Back (or the phone's gesture) does what the arrow does: tg.js `back()` keeps one step of history ready while there is a way back; in the free room Back leaves the page as usual.
- Rays (`Rays` in world.js) know the star as it is for him who stands before it, not turned and enlarged as it is seen from afar: letters stick to what he sees.

## FROM A LETTER TO ITS WRITER'S ROOM (the user's wish, Dec 28)
- A letter with a name has one more button, "Unga xat yashirish": `visitWriter()` in app.js enters the writer's room (the page of a guest, with the way home in the menu), the address goes along (`?room=`). Every time he reads it, in the room or from the list.
- The room comes from the server with the letter (`home`, `_homes` in server.py; `homeOf` in api.js), to the owner of the room only, once the letter is found. Of a letter without a name nothing is said, also not that there is nothing to say: no field, no greyed button, no hint.
- No `home`, so no button: the writer has no room of the present theme, he has blocked the reader or changed a link after that letter (in any of his rooms), his room is for Telegram only and the reader is not from there. Which of them it is nobody is told.
- **A room made after the first of his letters was found shows from the next day on**, with all his letters together. A button that appears this very minute, beside an anonymous letter that has just come, or stands beside only the later of two letters, would tell whose that is. Known and accepted: when he opens a closed way again (guests from anywhere, somebody unblocked) it shows at once; that he is here now the guest book tells too, by a changed name or figure.
- While the way is looked up only that button waits and says so ("Kirilyapti…"); whoever goes on meanwhile stays where he is (`still()` in ui.js). When it does not work the reason stands in the button's place.
- The back button (Telegram's, or the browser's step) leads from there to his own room, as he came: `cameByLetter()` in app.js.
- Whoever comes this way and chooses "Anonim" reads that the owner may guess him (`anonTold(via)`): perhaps nobody else knows this room.
- Letters from before Dec 28 lead there too, on purpose, although their writers had not read the sentence yet.
- Whoever writes with his name reads before it that the owner can hide a letter in his room (`nameTold`).

## OWNER'S CONTROLS
Routes of server.py behind them: `POST rooms/<id>/newlink`, `POST rooms/<id>/clean`, `DELETE me`, `DELETE rooms/<id>/letters/<id>`, `POST rooms/<id>/block {guestId, removeLetters}`, `POST rooms {title, note, onlyTelegram}`. The local mode keeps the same rules in localStorage.
- **Letters** (list): a hidden letter shows who and when, never where. "..." -> "O‘chirish" / "Bloklash", unread too; each asks first, in the place of the row. Blocking always takes all letters of that guest along (list, room, counter, guest book).
- **Taking back**: whoever wrote a letter takes it back until it is found, from the list or from the letter itself, the owner in his own room too. Found meanwhile: the server says not_owner, the page looks again, says so, and the button is gone.
- **Settings**, owner: "Faqat Telegramdan mehmonlar" (only when `api.telegram`, or when it is still on), then apart at the end "Yangi havola", "Brauzer mehmonlarining topilmagan xatlarini o‘chirish"; everybody: "Hammasini o‘chirish". Each asks in its own place and says there what came of it.
- **New link**: the room gets a new id. `newLink()` in app.js moves what this device keeps under the old one (`place.<id>`, `momiq.<id>`), S.me.roomId and S.room. If the answer is lost, `createRoom` tells the present id. Another device of the owner still has the old id: its next action gets no_room and the page starts anew with the present room (`moved`, `refresh`).
- **Only Telegram**: `canLeave` false -> `telegramOnly()` instead of the hiding mode, with "Telegramda oching" when `api.link` is a t.me address. It asks the server again at once, so a room that was opened meanwhile lets him in. A letter he was writing is kept.
- **Everything goes** (`forgetMe`): server and this browser (`xona.*` of this person), then `startAnew()`: the page loads without the link and begins at the avatar maker. If it fails, nothing is lost and news go on.

## A ROOM FOR EVERY HOLIDAY (the user's wish, Dec 26: one bot and one brand for the whole year. So far only the data; players see no difference)
- A **theme** is a holiday with its year: 'yangi-yil-2027', later 'navroz-2028'. The server has ONE present theme (`THEME` in server.py, `THEME=` in .env wins; api.js has its own for the local mode). One person has at most one room for each theme (`UNIQUE(owner, theme)`).
- "My room" (`me.roomId`, `createRoom` without `theme`) is my room of the present theme, null when there is none yet. A link, a letter, a block, a button of the bot name a room by its id, whatever its theme. `me.rooms`: all of mine, newest first, `hidden` = letters not found yet, as of the last answer.
- `createRoom({ ..., theme })` changes my room of that theme; it never makes one for another than the present theme (no_room).
- Limits of a room, blocks and "only Telegram" belong to one room. Letters an hour and the bot's ten messages a day belong to the person. "Hammasini o‘chirish" takes all his rooms. Who has several rooms reads in the bot's message which one it is about.
- An old database is moved in `open_db` (server.py), by server or bot, whoever comes first.
- **Before THEME is changed for the first time** app.js must learn that a room can be mine without being `S.me.roomId`: `inOwn`, `share`, `tryLink`, `newLink`, `toNews` and every `createRoom` that changes the room he is in (`theme: S.room.theme`). The words (texts.js, `START` in bot.py), title and room are New Year's too.

## FREE LOOK (Dec 26: the eye button; walking and looking are two things)
In one sentence: free look differs from normal looking only in that his walking direction does not change.
- **Contract**: `controls.free.on` (true while the eye is held or lit), `controls.lit`, `controls.setEye(on)` (app.js `mode()` shows the eye only in mode 'room', so it is off in menus, lists, aim, writing); `camera.free(on)`, `camera.forward` (the direction "forward" of the stick; equals `yaw` in normal play), `camera.close` (lens less than 1 u from him: app.js hides him in 'room' and 'menu'; other modes decide themselves). Frame order: controls.read -> camera.free(controls.free.on) -> player.update(dt, input, camera.forward) -> ... -> camera.update.
- **The eye** (`.ctl-eye`, "Qarash"): 64 px (60 on low pictures), above the jump button; left of it when the picture is at most 700 px wide, because "Ochish" stands above the jump there; lower right corner with a mouse. HOLD and drag = look, let go = back. Short TAP (under 400 ms, under 11 px) = stays on: gold, "Qaytish", a line for 5 s; ends with a second tap, a NEW push of the stick or a jump. While it is lit the left half stays the stick and the right half looks. Who already walks when he taps walks straight on.
- **Turning**: half of the short side = 180 degrees; at the edge of the picture (30 px, counted from the direction of the drag) the held thumb goes on turning, so one hold has no end to either side. Up and down 60 % of that. Field of view +9 degrees, softly. Nothing turns by itself meanwhile. Way back .35 s, the short way round; what is left of the smoothed thumb is dropped, or his way would be bent.
- **Computer**: hold V or Alt (V also as a tap), arrows or mouse turn; gamepad: press the right stick. Ends with menu, letter, places, aim, blur, a turned phone, a lost pointer.
- **Normal looking**: W A S D walk, Shift slowly; arrows turn the camera, 120 degrees/s sideways and 75 up and down (times the camera speed of the settings), soft over .12 s; they work in aim too. "Forward" is always where the camera looks: W + right arrow = a curve. Sideways as fast as before; up and down 75 % of sideways, so half the picture height is about 60 degrees.
- **Up and down**: `pitch` from -1.42 to 1.22 = view from 86 degrees up to 66 down, everywhere. The lens goes as low as .87 u over the ground (`above`; less, and the floor pushes it close to him), below that it only tilts and he slides out at the lower edge. Do not put a stop at the horizon again.
- **Something close behind the lens** (`hard < 2.5` in camera.js): the thick ray (`fat`) would throw the lens into his neck at every corner of a present, so a thin one looks past the corner and `clear()` keeps the lens' own room; still under 1.5 and not looking freely: quickly up, where he can be seen. While he goes hand over hand up trunk, present or cloth the view stays within 2 rad of his back (`round`), or the trunk would stand between. In a long fall the view keeps up with him: he stays in the picture.
- **What the player set stays** (`mine`) while he stands or hangs still. By itself, only on the way: a little lower near the trunk and on a long climb (.4 s after the last look), slowly behind him and slowly out of an extreme view, above 30 or below 44 degrees (1.3 s after it; from the ceiling to 34 degrees in 6 s).
- Known: from inside the fir a look straight up shows needles; the lens does not push through them.
- First visit: after the walking lines one line about the eye, once (`mem` key 'eye').

## LANDSCAPE (the user's decision, Dec 25: "on the phone it is played horizontally, not vertically"). Overrides everything above that says portrait.
The game is ALWAYS a wide picture. One module, `web/js/screen.js`, is the only place that knows how the picture lies in the window; nobody else reads innerWidth / innerHeight / clientX / clientY for the game.
- `#stage` (in index.html, around canvas, controls and ui) has `position:fixed; container-type:size; transform-origin:0 0`. Three cases:
  1. Window wider than tall: the stage is the window.
  2. Touch phone held upright (rotation lock on, or not turned yet): the stage is turned a quarter clockwise, `width = innerHeight, height = innerWidth`, so the picture is right when the phone is turned to the left (its top points left). Then: game x = clientY, game y = innerWidth - clientX. Game top = phone right, game right = phone bottom, game bottom = phone left, game left = phone top (safe areas follow the same rule).
  3. Mouse and a window taller than wide: a 4:3 picture in the middle, dark around it, and below it the sentence "Oynani kengaytiring: xona kattaroq ko‘rinadi." (`.widen`).
  Any picture narrower than 560 px is laid out at 560 and made smaller by scale. The airy layout of app.css (computer, tablet) begins at 900 x 560, everything smaller has the compact one.
- `screen` = { width, height, turned, scale, toGame(clientX, clientY, out) -> {x, y}, toGameDelta(dx, dy, out), rect(el) -> {left, top, right, bottom, width, height} in game pixels, insets, onChange(f), upright(on) }. Changes come once per change, after layout, never inside the frame loop.
- CSS: no vw / vh / dvh and no @media on width, height or orientation inside the stage: container units (cqw, cqh) and @container instead.
- Writing (name, letter): the phone's keyboard always follows the phone, not our turned picture. So while a text field is in use in case 2, `screen.upright(true)` turns the stage back upright and a narrow writing sheet is shown; afterwards it turns wide again. In case 1 the keyboard leaves only about 150-190 px of height: the field and its button stand side by side and stay visible.
- Full screen: Telegram requestFullscreen (8.0+); lockOrientation only once the PHONE really is wide (it locks what is there, it can't choose): Telegram may open the page low and wide in an upright phone, so tg.js asks `screen.phoneWide()` too, not only `screen.lie`, and unlocks when the picture is not wide any more. Browser: on the first tap, on touch phones only, requestFullscreen + screen.orientation.lock('landscape'), both allowed to fail in silence.
- The first page (language, the three pictures) stands upright on a phone held upright (`screen.begin()` turns it when the game starts), with the hint "Telefonni yonboshlating" over its button. In the game the same hint stays until he turns the phone or touches anything. It blocks nothing.
- News ("Sizga yangi xat yashirildi"): the card is shown only in the free room. While a screen is open, or while aiming, a small envelope with a number (`.news-dot`) waits in the upper right corner, not in the avatar maker, on the writing screen or over a question. "Qidirish" goes through `toNews()` in app.js: a guest who has written something is asked first (`ui.question`, screen name 'ask'), and "Xatga qaytish" keeps both his text and the news.
- Short messages (`ui.say`) wait in a queue while somebody types, aims, writes, reads or is in the avatar maker; over the other screens they are shown at the bottom, beside the panel where the avatar stands there.
- Sizes to test: 844x390, 667x375, 568x320, 932x430, 1280x800, and upright 390x844, 360x640, 430x932; mouse 420x800.

## WHAT THE LENS SEES (second round, Dec 26: "he must never be gone, the tree must stay beautiful round him")
- **He is as good as lost** when the lens has less than `VIEW.poor` (1.6 u) of room (camera.js, VIEW `enough, poor, duck, flee`). Under an edge, a shelf, a lamp shade it goes lower first (`duck`, at most 1.35 rad). Is that not enough for a moment (`lost`), it goes round him to the nearest free side (`way()`, at most 5 rad/s, `away`), also when the thumb has set the view; if need be the point it looks at rises over his head (`highTo`). It does not go back behind him while there is no room (`firm`). A view swiped upward comes back while he walks, or he would leave the picture below. In narrow corners (behind the fridge) he may still be out of sight for up to about a second.
- A lamp shade is a thin wall for the lens (`open` cones, `Solids.shade` in player.js): inside it, the lens stays inside.
- **Wood of the boughs is thin** (`Crown.shoot`, `Crown.bough`: radius .055 + L * .0038 at the root), thinner still within 14 u of the lens (`farBark`), and never lit whiter than its bark: the figure's own light hangs between the boughs. Thick wood there looked like bare logs.
- **Ornaments of the boughs have their own rule** (`bear`, `passes` in tree.js): one hangs where its bough would reach, whether the green gives way or not; only those really between the lens and him, or on the lens, go. A big toy knows its body (`aHang` in trim.js, TOYS): it goes when it stands before his chest or his face.
- The branch he hangs from never turns to glass (`held` in `weigh()`); the star's rod does when it is right before his face. The glow of a bulb goes with its bulb.
- **The star and the top** as hard shapes (tools/room_colliders.py): the rod, seven boxes along the points, the sawn top flat to its rim (cone 'Trunk', 148.9 .. 150). He stands on the points and the tip, not beside them. The place 'uchi' is (.85, 150.04, -.85), yaw .771: there neither rod nor star stands before him.
- room.glb: tools/room.py + room_shapes.py give the same file byte for byte (fixed seeds, 14 s). tree.glb does not: tools/tree.py reads the tinsel out of colliders.json, which has more of it now, and would grow another crown. Do not rebuild it by the way.
- 'low' leaves out: far wood beyond 36 u, one loose end of three in the fringes (`fewer` in surfaces.js), and what was left out before.

## THREE LANGUAGES (the user's wish, Dec 27: Uzbek, Russian, English; asked at the first entry)
- `web/js/lang/uz.js, ru.js, en.js`: the same keys with the same arguments. `texts.js`: `T` is one live object, `speak(l)` fills it; never copy a word out of `T` before it is shown. A text that is not in these files, in `WORDS` of server/bot.py or in the boot page does not exist.
- Russian and English never need the gender of a name; names stand in the nominative. No long dash anywhere.
- Asked once, on the loading page (`ui.tongue`), while the room loads behind it. His choice: `xona.lang` on the device (with `langOf`: whose), `users.lang` on the server for the bot and other devices; the last choice wins, also one made in the bot (/til). Nobody else is told which language somebody uses.
- A room is called after its owner in the language of whoever looks at it (`T.roomTitle`); the usual greeting likewise (`noteOf`). The title in the database is only kept for older pages.
- The owner's panel stays Uzbek.

## THE FIRST VISIT (a player wrote, Dec 27: "it is hard to understand"; the user: a newcomer must understand)
- **What this is**: three pictures (`ui.story`, icons/story-1..3.webp) in the time he waits anyway, once, for somebody without a name or a figure; words for an owner and for a guest. Again from the menu: "Qanday o‘ynaladi?". A room for another holiday needs its own three.
- **What to do now** is asked from the state (`toDo()` in app.js), never from a clock: one line and at most one hand, on the thing itself: the joystick until he has walked, the first letter until it is open, "Joylar" once after 12 cold seconds. What he can do is kept in `xona.can`; who has more than two visits is not taught to walk.
- **An owner plays it once himself**: straight into the room, Momiq's letter hangs before him with a ring; then "Endi do‘stlaringizni chaqiring", then "Endi kutamiz!". Only what is true is promised (`willWrite()`).
- **A guest** sees one gold button on every page: write, hide, done; his figure is ready, "Kiyintirish" opens the wardrobe.
- 28 Dec: the lower bar of the window frame (y 42.5..47.5) was drawn but not solid: he walked into it and was gone. Now it is solid, the outer uprights are as wide as drawn, the rail has solid knobs. Whoever changes hard shapes: people come back to the place where they closed the page, so `player.resume()` puts them at the nearest free place (or at the start), never up through the ceiling as `teleport()` would.
- 28 Dec: the back of the dining chair was one solid board for him, though it is drawn as three upright slats between two rails; now the openings are open and he goes through. The whole room was searched for hard places with nothing drawn there: this was the only one.
- 28 Dec: hanging on a cloth (curtain, table cloth) he trembled: pulled in by a distance measured at his belt, pushed out by one measured along his whole body, both along the side of a fold. Now on a cloth he moves only straight in and out of the cloth as a whole (`sideOf`, `seat` in player.js), sideways means along the whole cloth over its folds, and with the stick let go he keeps the first free place exactly (`restX/Y/Z`). Where the nearest bit of cloth faces another way than a step before, the cloth as a whole counts, or he would stand still for ever at the narrow tie.
