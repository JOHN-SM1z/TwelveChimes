# Twelve Chimes Phase 4 preview · 0.4.0

The preview covers 7 PM through the 10 PM stage "The lights" and ends at the placeholder star. The January 31, 2027 playtest gate still uses the original Phase 1 build and its [playtest kit](PLAYTEST_KIT.md).

## The builds (December 22, 2026)

*The finished apps were deleted on December 24, 2026 to free disk space. The current test version is 0.8.0.*

- Mac: `TwelveChimes/Builds/Phase4_2026-12-22/Mac/Twelve Chimes.app` (Intel and Apple silicon)
- Windows: `TwelveChimes/Builds/Phase4_2026-12-22/Phase4_2026-12-22_Windows.zip`. Extract the whole ZIP before opening `Twelve Chimes.exe`.

To build again: **Tools → Twelve Chimes → Build Phase 4 Preview → Mac** or **Windows** in Unity 6000.3.30f1. Saves from older previews still load.

## What works

- The taller tree (35 branches, top 111.8 u), checkpoints 6 and 7, and the 10 PM stage.
- The garland: lit and dark spots, hot bulbs that drain grip, and four modes (steady, blink, chase, fade).
- Laylo presses the garland's button every 12–20 s. After the phone call Laylo leaves and the lights change by themselves every 10 s.
- The phone call at checkpoint 7, and Yaltiroq's words after it.
- The first memory ornament (1968), on a side branch next to checkpoint 3.
- New in the playtest summary file: the frame rate for each hour, with the graphics card and screen size.

## How it was tested

- **Level checks:** all 34 branch jumps and the memory's side branch can be reached. Every 10 PM branch has a cool place and a dark place.
- **Scripted Play-mode runs for every feature:** suspicion in light and dark, heat, mode timing, button presses, the whole call and an interrupted one, the memory card read and skipped, reloading, and older saves. No errors.
- **The finished Mac app, started from saves at checkpoints 6 and 7:** the lights look right, the call played to the end and was saved, and the log shows no errors.
- **Speed on an Apple M1 at 1920 × 1080, 10 PM, everyone active:** 59 FPS on average, slowest 1% at 58 FPS (62 s; the window was minimized for part of it). While it was visible, the graphics chip needed about 9 ms of the 16.7 ms per frame. VSync is on, so 60 is the ceiling. In the Editor all scripts together took about 0.3 ms per frame.

## Not verified

- **Nobody has played Phase 4 by hand.** Every run used scripts, checkpoint jumps or prepared saves. Whether the lights, the heat and four people at once are fun or too much is open.
- **All sounds by ear:** hum, click, ringing, the voices' short sounds and the memory's chime are placeholders.
- **The Windows build has not been started.** It was built on the Mac without errors and the ZIP passed its integrity check.
- **Speed on a GTX 1060-class PC,** and speed while all bulbs are lit in Fade in the finished build.
- **Gamepad.**

## What to try by hand

1. Play one full climb from 7 PM. In the preview, **F1** then **F6** starts over (it deletes the saved progress).
2. At 10 PM, note: can you tell a hot bulb from a cold one? Is waiting in the dark fun? Is Laylo's giggle enough warning beside a lit bulb?
3. Listen to the whole call at checkpoint 7, then notice whether the lights feel too fast.
4. Find the 1968 ornament without help.
5. On the Windows PC: play at 1920 × 1080 for two minutes at 10 PM. While the game is still open, press **F1** then **F5** to open the log folder. Then quit and send the newest `play_…_summary.txt`; the frame rate lines are in it.

Also still open: John's Phase 2 and Phase 3 play notes, and the January gate with five new testers on the Phase 1 build.
