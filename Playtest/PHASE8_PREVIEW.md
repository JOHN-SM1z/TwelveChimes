# Twelve Chimes Phase 8 test build · 0.8.0

**The room detour at 8 PM is built, but nobody has played it by hand yet.** Momiq can walk out along Laylo's tinsel to Grandma's glass cabinet, climb the books, cross the wall carpet and come back to the tree on a second tinsel. Everything except Momiq is still grey box.

This is a test build for John and Abduraim, not a preview to share. The January 31, 2027 playtest still uses the Phase 1 build and its [playtest kit](PLAYTEST_KIT.md).

## The build (December 23, 2026)

- On John's Mac: `TwelveChimes/Builds/Phase8_2026-12-23/Mac/Twelve Chimes.app` (123 MB)
- There is no Windows build and no ZIP yet: the disk had only 1.7 GB left, and one decision is still open (see below).
- To build again: **Tools → Twelve Chimes → Build Phase 8 Preview → Mac** or **Windows**.

## How to try the detour

On the MacBook, hold **fn** while pressing an F key.

1. Start the game and choose **New evening**. Press **Jump** to skip Laylo's wish.
2. Press **F1** for the debug text. Then press **F2**, waiting for the picture each time, until the text says `Checkpoint: CP3_Branch09`. The clock shows 8:00 PM.
3. Climb three branches up to Branch_12. A thick white tinsel is tied to it.
4. Walk out along the tinsel to the cabinet. Freeze when Grandma's clicks stop.
5. Go between the crystal glasses, up the five books and onto the open shelf at the side.
6. Jump from there onto the first white row of the red carpet, then row by row to the higher shelf.
7. The second tinsel leads back to the tree, to Branch_16.

A memory (1992) glows between the photo albums on the glass shelf, up the books and to the other side.

## Decisions for you

1. **Is the detour fun?** If yes, Branch_13 to 15 go, as planned, and it becomes the only way up. Set `DetourIsTheOnlyWay` to `true` in `Stage1GreyboxBuilder.Detour.cs` and rebuild. This was already tried: all level checks pass, and scripted trips and the jump to Branch_17 work.
2. **Is the carpet too safe?** With suspicion at half speed (0.5, the number in the plan) nobody can catch Momiq there, even if he never freezes. By calculation, 0.7 would let Grandma's longest looks catch him. It is **Carpet Suspicion** in `Settings/DetourTuning`.

## How it was tested

All of this was done by scripts with a virtual gamepad in the Unity Editor.

- **Level checks:** all 47 jumps, every step of the detour and all twelve memories can be reached. Every garland branch has a cool and a dark place.
- **The whole way round:** about 74 s walking and 49 s running with nobody watching.
- **With everyone watching:** freezing on every warning, he finished 6 trips and was never caught. Three more runs stopped early because of mistakes in the test script, also without a catch. Never freezing, he was caught within 10 s, 3 of 3 times.
- **Who sees him:** at 8 PM somebody sees him 31–48% of the time, everywhere on the detour (40% on Branch_12). At 9 PM it is 33–60%.
- **Crystal glasses:** ringing one and moving on, he was caught in 6 of 12 tries within 3.5 s, and suspicion reached 87 to 99 in the other six. At the back of the counter the books hide him from Grandma: 0 of 3.
- **The whole evening** by skipping from checkpoint to checkpoint, starting on the carpet: no errors.
- **Laylo under the tinsels:** 60 s at 9 PM and 75 s at 10 PM, her head never touched one. She presses the garland's button as before.
- **The finished Mac app,** with Momiq standing still: about a minute each at 8 PM, 9 PM and 11:30 PM, no errors in the log. The 8 PM and 11:30 PM runs used a build from just before Laylo learned to duck. At 11:30 PM it ran at 59 FPS on average, slowest 1% 56, on an Apple M1 at 1920 × 1080: the same as before the detour.

## Known

- **Laylo ducks under both tinsels** from 9 PM on, because they cross her loop round the tree. If she stops right under one, she glances from down there.
- After slipping off the tinsel he can only catch it in about the first 0.15 s, the same as on every branch.

## Not verified

- **Whether it is fun,** and whether a player finds the way without help.
- **The detour in the finished app,** and the speed while walking on it.
- **All sounds by ear,** above all the ring of the glasses.
- **Windows,** a real gamepad and a GTX 1060-class PC.
