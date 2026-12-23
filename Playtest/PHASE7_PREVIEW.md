# Twelve Chimes Phase 7 preview · 0.7.1

**The whole evening can now be played, from the title to the ending.** This preview has Phase 6 (the midnight finale, Laylo's wish and the ending) and Phase 7 (menus, settings, help with the climb, changeable keys, twelve memories and the photo album). Everything except Momiq is still grey box, with placeholder sounds.

**New in 0.7.1:** it corrects the 11 problems a code review found in 0.7.0. The list is at the end of this page.

The January 31, 2027 playtest gate still uses the original Phase 1 build and its [playtest kit](PLAYTEST_KIT.md). Don't give this preview to those five testers: they must not know the game yet.

## The builds (December 23, 2026)

- **To play or to share:** [the releases page](https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.7.1) has both ZIPs and how to open them.
- On John's Mac: `TwelveChimes/Builds/Phase7_2026-12-23/`

To build again: **Tools → Twelve Chimes → Build Phase 7 Preview → Mac** or **Windows** in Unity 6000.3.30f1. Momiq's model files must be in the project first, or the build shows the capsule: see [the README](../TwelveChimes/Assets/_Project/Art/Characters/README.md). Saves from older previews still load.

## What works

- **Title and pause menu** with mouse, keyboard and gamepad. Pausing stops time and sound. Switching to another window pauses the game.
- **Settings:** volume, look speed, looking up and down reversed, subtitle size, full screen. They stay when a new evening starts.
- **Help with the climb:** people get suspicious more slowly, grip lasts longer, freeze by pressing once, and "Skip this climb".
- **Every key and button can be changed.** Hints on the screen show the key that is really set.
- **Laylo's wish** at 7 PM opens the evening.
- **11:59 PM:** everyone goes to the TV, twelve chimes, Mosh's last chase, and a star that only answers on the twelfth chime. Whoever misses it gets the chimes again.
- **The ending:** 12:07 AM, the next morning and a last card. Then the title comes back, and the memories you found stay.
- **Twelve memories** on side branches, and Grandma's photo album in both menus. The memories of 1979 and 1980 stay dark until Kosmonavt has told his secret.

## How it was tested

- **Level checks:** all 47 jumps between branches and all twelve side branches can be reached. Every garland branch has a cool and a dark place.
- **Scripted Play-mode runs in the Unity Editor** with a virtual keyboard, mouse and gamepad: every menu page, pausing in mid-air and during a scene, all settings and assists, changing and swapping keys, the album, all twelve memories by a real jump and grab, the wish, the chimes, a missed twelfth chime, and the ending.
- **The assists, measured:** suspicion rises by 9.7, 5.9 or 3.1 per second, and hanging costs 8.0, 5.3 or 2.6 grip per second.
- **Both cat chases, standing still:** at 11:30 PM the first hit comes after 22.4 s. At midnight there are 5 hits before the twelfth chime.
- **Nine of the 11 corrections** were checked through scripted Unity Editor tests. The other two were checked in macOS players, as described below. The last Editor runs left no errors in the Console.
- **The finished Mac app, started from its ZIP with a save at midnight:** the chimes began, Mosh climbed and hit Momiq four times, and the log shows no errors. Nobody played: Momiq only stood there.
- **Speed in that run,** on an Apple M1 in a 1920 × 1080 window in the background: 57 FPS on average, slowest 1% 56 FPS, over 48 seconds. The runs for preview 0.5.1 gave 59 and 56 at 11 PM. The ending's speed is not measured.

### Windows startup follow-up

The published 0.7.1 Windows ZIP extracted and launched on a fresh GitHub-hosted Windows runner. The player reached the scene, started Laylo's wish and logged gameplay after five seconds. See the [startup run](https://github.com/JOHN-SM1z/TwelveChimes/actions/runs/51315026038).

### Mac release follow-up

- The actual 0.7.1 Mac app opened normally. The **Full screen** row displayed **On** after entering fullscreen and **Off** after returning to windowed mode.
- In the released app, **New evening** played Laylo's wish and returned control at 7 PM. Keyboard walking, jumping, pausing and resuming worked. This was a short opening check.
- In a standalone Mac acceptance build from the same source, a test fixture opened the 1968 memory during gameplay. Minimizing the window fired the real macOS focus-loss callback. The memory finished in the background, then the pause menu opened with game time and audio paused. The fixture and its test data stayed outside the project checkout.

## Not verified

- **Nobody has played it from start to finish by hand.** Every run used scripts, prepared saves or skipped climbs.
- **Interactive Windows play.** The published ZIP started on a hosted Windows runner in headless mode. Rendering, physical input and target-PC performance still need a PC playtest.
- **A real gamepad.** All gamepad tests used a virtual one, including the PlayStation triggers.
- **All sounds by ear,** above all whether the warnings can be heard through the drum.
- **Speed on a GTX 1060-class PC.**
- **Phase 1 playtest gate.** Zero of five first-time sessions have been completed. Use the original build and the scoring table in the [playtest kit](PLAYTEST_KIT.md#4-scoring).

## Keys for testing

On the MacBook, hold **fn** while pressing an F key (fn+F1). On a normal Windows keyboard, press them alone.

First choose **Continue** or **New evening** on the title. The test keys do nothing while a menu is open or a scene plays.

- **F1** shows or hides the debug text. The other keys only work while it is shown.
- **F2** jumps to the next checkpoint. Wait until the picture is back before pressing it again.
- **F8** strikes the next chime, from 11:59 PM on.
- **F6** starts over and deletes the saved progress. Press **F1** again afterwards.
- **F5** opens the log folder.

After a jump, the skipped stories play first, and at 11:59 PM the chimes wait until they are over. To see the ending quickly, pause and choose **Skip this climb** until the star is touched.

## What to try by hand

1. Start a new evening and play as far as you can without the test keys. Write down where you got stuck and what you did not understand.
2. Midnight: do you understand that nobody is looking any more, and that you must wait for the twelfth chime?
3. Mosh's last chase: can you dodge his leaps at the top by jumping?
4. Look for memories on the way. Are the side branches easy to notice? Is a detour worth it?
5. Try **Settings → Help with the climb** once. Is "slower" too easy or still too hard?
6. On a Windows PC: does it start at all? Then try it with a gamepad.

For Abduraim: all lines of the wish, the ending and the memories are placeholders, and so are the names Rustam (Dad) and Zulfiya. They are in `TwelveChimes/Assets/_Project/Settings/Dialogue/`.

## What 0.7.1 corrects

1. Esc or B while a memory played again from the album worked on the menu behind it and could freeze the game.
2. Putting an action on B (Circle) threw the player out of the Keys page.
3. Changing L2 or R2 on a PlayStation gamepad could leave one trigger doing two things.
4. Switching Freeze from "hold" to "press once" could leave Momiq frozen.
5. The "Full screen" row showed the old value.
6. Leaving the window during a memory did not pause the game afterwards.
7. "Skip this climb" was missing at 11:59 PM while skipped stories were still being told.
8. In the cat chase, a deep fall left Mosh blocking the way up, hitting Momiq again and again.
9. The memory of 1979 could be opened before Kosmonavt told his secret.
10. Standing on that memory's side branch started the chase too early.
11. The memory of 1980 gave the secret away at 8 PM. It now hangs near the top.
