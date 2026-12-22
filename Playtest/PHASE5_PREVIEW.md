# Twelve Chimes Phase 5 preview · 0.5.0

The preview covers 7 PM through the 11 PM stage "The top" and ends at 11:55 PM with the placeholder star. The twelve chimes and the ending are not built yet. The January 31, 2027 playtest gate still uses the original Phase 1 build and its [playtest kit](PLAYTEST_KIT.md).

## The builds (December 22, 2026)

- Mac: `TwelveChimes/Builds/Phase5_2026-12-22/Mac/Twelve Chimes.app` (Intel and Apple silicon)
- Windows: `TwelveChimes/Builds/Phase5_2026-12-22/Phase5_2026-12-22_Windows.zip`. Extract the whole ZIP before opening `Twelve Chimes.exe`.

To build again: **Tools → Twelve Chimes → Build Phase 5 Preview → Mac** or **Windows** in Unity 6000.3.30f1. Saves from older previews still load.

## What works

- The taller tree (42 branches, top 131.4 u) with checkpoints 8 (11:00 PM), 9 (11:30 PM) and 10 (11:55 PM).
- The song: three claps, then a stomp every 5 s. While the tree shakes for 1.2 s, nobody notices Momiq moving. Hanging through a stomp costs 15 grip.
- Mom, Laylo and the guest dance in a ring. A shout comes 0.6 s before one of them looks. Grandma claps, and looks when the claps stop.
- Kosmonavt's 1979 story under Branch_36.
- Mosh climbs up after Momiq from checkpoint 9. A meter on the right shows how close he is. Knocking down the candy on Branch_39 sends him away for 15 s.
- At checkpoint 10 Mom shouts "Mosh, get down!", everyone looks for 3 s, and he jumps off. If he is still on the floor with the candy at that moment, there is no shout and nobody looks.
- Soat, the clock ornament, talks at checkpoint 10 once everything else is quiet.
- Touching the star now says that the preview ends there.

## How it was tested

- **Level checks:** all 41 branch jumps and the memory's side branch can be reached. Every garland branch has a cool place in every light mode, and a dark place while one of the two strings is lit (Steady and Blink). In Fade all bulbs brighten together, so for about 3 of every 6 seconds there is no dark place.
- **Scripted Play-mode runs in the Unity Editor for every feature:** the stomps with Grandma staring, the ring, all looks and shouts, the whole chase with and without the candy, swats and catches in the middle, Mom's shout, Kosmonavt and Soat heard out, interrupted and reloaded. The last runs left no errors in the Console.
- **The finished Mac app, started from saves at checkpoints 9 and 10:** Mosh climbed and swatted Momiq, Soat's lines played to the end and were saved, and the logs show no errors. Nobody pressed any keys in these runs: Momiq only stood there.
- **Speed of the finished app on an Apple M1 at 1920 × 1080**, while Momiq stood still (VSync is on, so 60 is the ceiling):

| Hour | What was going on | Average | Slowest 1% | Length | Window visible |
|---|---|---|---|---|---|
| 11:30 PM | everyone dancing, Mosh climbing, 2 swats | 59 FPS | 56 FPS | 55 s | 36 s |
| 11:55 PM | everyone dancing, Soat talking | 59 FPS | 56 FPS | 35 s | 18 s |

While the window was visible, the graphics chip needed 8.7 ms of the 16.7 ms per frame on average, and more than 11.5 ms in one frame out of ten. Four earlier runs (27 to 70 s, without a record of how long the window was visible, or with it mostly hidden) gave 58–59 FPS on average and 56–58 FPS for the slowest 1%.

## Not verified

- **Nobody has played Phases 2 to 5 from start to finish by hand.** Every run used scripts, checkpoint jumps or prepared saves. Whether moving on the stomps is fun, and whether light, heat, dancers and a cat together are too much, is open.
- **In the finished app:** climbing, freezing, the candy, Mom's shout, Kosmonavt's 1979 story and the start of the dance. These were tested only in the Unity Editor. The speed while Momiq climbs and the camera moves is also not measured.
- **All sounds by ear:** the drum, claps, shouts, claws, growl and voices are placeholders. Whether the warnings can be heard through the drum is the most important one.
- **The Windows build has not been started.** It was built on the Mac without errors and the ZIP passed its integrity check.
- **Speed on a GTX 1060-class PC.**
- **Gamepad.**
- **Soat can hide Momiq** when the camera is tilted steeply down and turned one way. Turning it a little clears the view.

## Keys for testing

On the MacBook, hold **fn** while pressing an F key (fn+F1). On a normal Windows keyboard, press them alone.

- **F1** shows or hides the debug text. The other keys only work while it is shown.
- **F2** jumps to the next checkpoint. Wait until the picture is back before pressing it again.
- **F6** starts over and deletes the saved progress. It also hides the debug text, so press **F1** again afterwards.
- **F5** opens the log folder.

After a jump, the skipped stories play first: the phone call with Yaltiroq's words (about 30 s), and from checkpoint 9 on also Kosmonavt's story (another 27 s). The drum and the dancers start only after the call. Mosh (at checkpoint 9) and Soat (at checkpoint 10) come about a minute after the jump. Stand still until then: if you climb on from checkpoint 9 earlier, Mosh starts at once.

If you jump straight to checkpoint 10, Mosh does not come and Mom does not shout. You only meet Soat.

## What to try by hand

1. Open the preview. Press **F1**, then **F6** to start over, and play one full climb from 7 PM.
2. At 11 PM, note: can you hear the stomp coming? Is climbing on the stomp fun, or do you just wait?
3. During the chase: do you notice the cat meter? Is Mosh too fast or too slow?
4. At 11:55 PM freeze when Mom shouts, then stay and listen to Soat.
5. Do the end of the chase a second time, now with the candy on Branch_39 (or without it, if you already used it). The chase is over once you reach checkpoint 10, so press **F1**, **F6**, **F1**, then **F2** nine times to get back to checkpoint 9. Stand still for about a minute until Mosh climbs. If he is still busy with the candy when you reach checkpoint 10, Mom does not shout. That is intended.
6. On the Windows PC, first set the screen to 1920 × 1080 (**Settings → System → Display → Display resolution**), because the game uses the screen's own resolution. Start the game, press **F1**, then **F2** eight times to reach 11 PM. Wait until they dance (about a minute) and play for two minutes. While the game is still open, press **F5** to open the log folder. Then quit with Alt+F4 and send the newest `play_…_summary.txt`. Don't start the game again before that, because every start makes a new, empty summary.

Also still open: John's play notes for Phases 2 to 4, and the January gate with five new testers on the Phase 1 build.
