# Twelve Chimes Phase 5 preview · 0.5.1

**New in 0.5.1:** Momiq is no longer a grey capsule. He is the Qorbobo character, with his own moves. The level, the people, the cat and all rules are the same as in 0.5.0. Everything except Momiq is still grey box.

The preview covers 7 PM through the 11 PM stage "The top" and ends at 11:55 PM with the placeholder star. The twelve chimes and the ending are not built yet. The January 31, 2027 playtest gate still uses the original Phase 1 build and its [playtest kit](PLAYTEST_KIT.md).

## The builds (December 23, 2026)

*The finished apps of 0.5.0 and 0.5.1 were deleted on December 24, 2026 to free disk space. The current test version is 0.8.0.*

- Mac: `TwelveChimes/Builds/Phase5_2026-12-23/Mac/Twelve Chimes.app` (Intel and Apple silicon)
- Windows: `TwelveChimes/Builds/Phase5_2026-12-23/Phase5_2026-12-23_Windows.zip`. Extract the whole ZIP before opening `Twelve Chimes.exe`.

Preview 0.5.0, with the capsule, is still in `TwelveChimes/Builds/Phase5_2026-12-22/`, so the two can be compared.

To build again: **Tools → Twelve Chimes → Build Phase 5 Preview → Mac** or **Windows** in Unity 6000.3.30f1. Momiq's model files must be in the project first, or the build shows the capsule: see [the README](../TwelveChimes/Assets/_Project/Art/Characters/README.md). Saves from older previews still load.

## What works

- Momiq stands, walks, runs, jumps, falls, hangs, shimmies left and right, and climbs up. His hands hold the branch, a gift's edge or a bauble's cap. Freeze stops him in whatever pose he is in. Leaping off a glass bauble makes him turn a somersault.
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
- **Momiq's moves, in scripted Play-mode runs in the Unity Editor (0.5.1):** every move, freezing on the ground, in mid-stride, in the air and while hanging, grip running out while frozen, quick grabs and drops, swats, being sent back to a checkpoint from a swinging bauble, ten branches climbed in a row, and the chase up to checkpoint 10. No errors in the Console.
- **Scripted Play-mode runs in the Unity Editor for every Phase 5 feature (made for 0.5.0):** the stomps with Grandma staring, the ring, all looks and shouts, the whole chase with and without the candy, swats and catches in the middle, Mom's shout, Kosmonavt and Soat heard out, interrupted and reloaded. The last runs left no errors in the Console.
- **The finished Mac app, started from saves at checkpoints 9 and 10:** the new Momiq was there, Mosh climbed and swatted him, Soat's lines played to the end and were saved, and the logs show no errors. Nobody played in these runs: Momiq only stood there, fell when Mosh hit him, and landed. In three of the four runs the game counted one freeze, so a press of the Shift key reached it.
- **Speed of the finished app on an Apple M1 at 1920 × 1080**, while Momiq stood still (VSync is on, so 60 is the ceiling):

| Hour | What was going on | Average | Slowest 1% | Length | Window visible |
|---|---|---|---|---|---|
| 11:30 PM | everyone dancing, Mosh climbing, 2 swats | 59 FPS | 56 FPS | 45 s | 41 s |
| 11:55 PM | everyone dancing, Soat talking | 59 FPS | 56 FPS | 17 s | 10 s |

These are the same averages as in 0.5.0, so the character costs no speed that these runs could measure. While the window was visible, the graphics chip needed about 8.5 ms of the 16.7 ms per frame on average, and more than 11.3 ms in one frame out of ten. Two more runs: at 11:30 PM with the window mostly hidden, also 59 and 56 FPS; at 11:55 PM, while windows were being switched, 58 FPS on average and 48 FPS for the slowest 1%.

## Not verified

- **Nobody has played Phases 2 to 5 from start to finish by hand.** Every run used scripts, checkpoint jumps or prepared saves. Whether moving on the stomps is fun, and whether light, heat, dancers and a cat together are too much, is open.
- **How the new Momiq feels to play.** Two flaws are known: his feet slide a little when he walks, and his hands slide along the branch when he shimmies. How he looks in the bauble's mirror view is not checked.
- **In the finished app:** walking, jumping, hanging, climbing, freezing, the candy, Mom's shout, Kosmonavt's 1979 story and the start of the dance. These were tested only in the Unity Editor. The speed while Momiq climbs and the camera moves is also not measured.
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

1. Open the preview. Press **F1**, then **F6** to start over, and play one full climb from 7 PM. Watch Momiq on the way: does anything look wrong when he grabs, shimmies, climbs up or freezes?
2. At 11 PM, note: can you hear the stomp coming? Is climbing on the stomp fun, or do you just wait?
3. During the chase: do you notice the cat meter? Is Mosh too fast or too slow?
4. At 11:55 PM freeze when Mom shouts, then stay and listen to Soat.
5. Do the end of the chase a second time, now with the candy on Branch_39 (or without it, if you already used it). The chase is over once you reach checkpoint 10, so press **F1**, **F6**, **F1**, then **F2** nine times to get back to checkpoint 9. Stand still for about a minute until Mosh climbs. If he is still busy with the candy when you reach checkpoint 10, Mom does not shout. That is intended.
6. On the Windows PC, first set the screen to 1920 × 1080 (**Settings → System → Display → Display resolution**), because the game uses the screen's own resolution. Start the game, press **F1**, then **F2** eight times to reach 11 PM. Wait until they dance (about a minute) and play for two minutes. While the game is still open, press **F5** to open the log folder. Then quit with Alt+F4 and send the newest `play_…_summary.txt`. Don't start the game again before that, because every start makes a new, empty summary.

Also still open: John's play notes for Phases 2 to 4, and the January gate with five new testers on the Phase 1 build.
