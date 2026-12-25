# Twelve Chimes Phase 10 previews and release checks

The latest public GitHub preview is [0.9.4](https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.9.4). For the January 31 first-time player sessions, use the original Phase 1 app and the [playtest kit](PLAYTEST_KIT.md).

## Start the current preview

Use **0.9.4** (December 25, 2026, commit `f49fda9`): download it from GitHub, or take it from `TwelveChimes/Builds/Phase10_0.9.4_2026-12-25/`. The Mac app is in `Mac/`. Extract `TwelveChimes-0.9.4-Windows.zip` and start `Twelve Chimes.exe` from the extracted folder.

**New since 0.9.3:** the glass bauble at 9 PM (a calmer camera, and a leap that works also when the key is let go early), glass, its gold cap, golden cones and candies that dissolve where they would hide Momiq, and a finer tinsel.

**Checked in the Editor by script:** with the cap's new look three leaps off the bauble (one of them with the final setting), pictures of Momiq on the final cap from six sides, and all level checks. The climb from Branch_22 to Branch_28 passed just before the last change, which only touched the look of the cap.

**Checked in the finished 0.9.4 Mac app** (Apple M1, 1920 × 1080 window, High, VSync, with Unity open beside it): `-benchmark 9 High` measured 11:30 PM with the dance and Mosh's chase: **59 FPS** on average, slowest 1% **56 FPS**. 9 PM: 58 on average, slowest 1% 56. No errors. The title starts and offers "Continue" for an existing save, which stayed byte for byte the same. The Windows package passed a check of all 179 files.

**Known in 0.9.4:** on a computer that starts the game for the first time, the picture stops several times for 0.1 to 0.4 s in the first seconds, and once more at the first message with two lines. From the second start on it doesn't.

**Newer than 0.9.4** (on `main`, not in the download): the game gets its graphics and letters ready while it loads. Measured on the M1 with copies that macOS had never seen: 9 PM went from 48 FPS with six stops in the first 17 seconds to 57 FPS with no stop after loading. The same at 10 PM and 11:30 PM (one stop of 0.12 s in the first moment at 10 PM), and in Medium and Low. The first loading takes about 3 s longer, later ones don't. The lists were recorded on a Mac, so on Windows only the letters get ready; the test log now writes down every stop over 0.1 s, which will show whether Windows needs a list, too.

**Checked on Windows:** the 0.9.4 download loads the level and runs the opening without errors on GitHub's Windows computer (Actions > "Windows preview startup", December 25). That computer has no graphics or sound, so nobody has seen or heard the Windows version yet.

**0.9.3** (December 25, commit `73b1d29`) is still on GitHub: Direct3D 11 as the only Windows graphics path, saves that survive a blocked file or a full disk, repeated autosaves, moving old saves, keys that can always be cancelled, the camera after a checkpoint, Mosh's new face, and a benchmark that starts with the stories already heard.

## Repeatable performance test

On a physical Windows PC, open PowerShell in the extracted **0.9.4** folder and run the following. Use a 1920 × 1080 display or select that resolution first.

```powershell
Start-Process -FilePath '.\Twelve Chimes.exe' -Wait -ArgumentList '-benchmark 6 High -screen-fullscreen 1 -screen-width 1920 -screen-height 1080 -logFile benchmark-10pm-high.log'
```

`6` starts at 10 PM. Use `3` for 8 PM and `9` for 11:30 PM. (In 0.9.2 and older, `9` ended before the dance and the chase began.) Presets are `Low`, `Medium`, and `High`. The run ends automatically after 45 seconds. Open the log and follow the `Results` path to the summary in its `Playtests` folder. Keep the summary and record the PC's CPU and GPU, actual resolution, and quality level. The mode uses its own data folder and ignores the keyboard, mouse and gamepad. Use a normal launch for the hands-on climb.

Run with a display and verify the summary reports 1920 × 1080. Unity's `-batchmode` produced 640 × 480 with no meaningful display pacing in the Mac test, so leave that flag out of performance runs.

## Earlier 0.9.0 preview

Find it in `TwelveChimes/Builds/Phase10_2026-12-24/`.

1. **Mac** — Open `Mac/Twelve Chimes.app`.
2. **Windows** — Extract `TwelveChimes-0.9.0-Windows.zip` into a new folder. Open `Twelve Chimes.exe` from that folder so it can load `UnityPlayer.dll` and `Twelve Chimes_Data` alongside it.

The original Windows ZIP was incomplete. The replacement was packaged from the existing Windows build and passed a CRC check of all 179 entries. It includes the English, Uzbek, and Russian text table. Windows startup, rendering, sound, and performance still need a physical PC check for 0.9.0.

## Unity verification after 0.9.0

- Rebuilt `Stage1_UnderTree` in Unity 6000.3.30f1. All 44 branch transitions passed, including the room detour and the bauble. All twelve memories and the cool sections of the garland route passed the reach check.
- The translation checker found all 306 entries (the table has 309 since December 25) for each of Uzbek and Russian and zero marked as reviewed by a person.
- At 591 × 411 the album previously clipped the 1992 and 2025 photos. In Play Mode all twelve found photos and Back fit at 1920 × 1080, 960 × 720, 2560 × 1080 and 720 × 960 in all three languages. Simulated D-pad and A selected and opened a photo. The title and menu still need hands-on controller testing.
- Large subtitles over a white test background reflowed when resized from 1920 × 1080 to 720 × 960 and back. The plate tracked the wrapped lines, then faded out with the text. The album and subtitle fixes are newer than the local 0.9.0 preview.
- Rebuilt the 0.9.1 preview for Mac and Windows. After both builds and after saving the project again, the tracked Unity assets and settings matched their state before the build. The project version remained 0.9.0.
- Launched the Mac 0.9.1 player on Apple M1 at 1920 × 1080, restored the 10 PM checkpoint, and recorded 22 seconds of frame timings. The average was **50 FPS** and the slowest 1% was **30 FPS** in the first sample. The Mac was charging at 7% battery. The run reported no managed exception and its save file matched the one from before the run. This is a short, stationary Mac sample.
- The 0.9.2 Mac player completed two isolated 45-second runs at checkpoint 6 (10 PM) on an Apple M1 at 1920 × 1080 with VSync. **High** averaged 55 FPS with a slowest 1% of 44 FPS. **Low** averaged 58 FPS with a slowest 1% of 56 FPS. Both runs exited normally and left the ordinary player files byte-for-byte unchanged. Two more isolated 45-second **High** runs used the same 0.9.2 Mac player, Apple M1, 1920 × 1080 and VSync. At 8 PM the average was **59 FPS** and the slowest 1% **56 FPS**. At 11:30 PM the average was **55 FPS** and the slowest 1% **30 FPS**. Both exited normally and left the ordinary profile files byte-for-byte unchanged. The 11:30 PM run ended while Kosmonavt was still telling his secret, so neither the dance nor the chase was in it: it isn't the heaviest scene. (Measured on December 24 with 0.9.0 and the stories already heard, everyone dancing and Mosh climbing, the same Mac at 1080p: 59 FPS on average, slowest 1% 56 with VSync; without a limit 69 FPS on High and 82 on Medium.) Don't use these numbers for the Steam page. These are stationary checkpoint samples. An actual climb and the physical Windows PC are still needed to establish minimum specs.

- Verified Steam preflight in an isolated copy with Unity 6000.3.30f1. A clean baseline reported the missing release identity. A deliberate unsaved edit to `GB_Glass.mat` was reported and stayed in memory. All material files remained byte-for-byte unchanged.

- In Unity 6000.3.30f1 Play Mode, a checkpoint restore cleared a buffered jump, the previous ground contact, and the swat and grab lockout. In a floor-to-10 PM restore, ten camera samples over roughly 0.7 seconds kept Momiq in frame. The maximum sampled camera distance fell from 17.1 to 7.04 Unity units after resetting camera damping on restore. The rebuilt stage passed all 44 branch transitions and all 12 memory checks. These changes are newer than the packaged 0.9.2 preview.

## Still open

- One full hands-on evening, with movement, camera, stealth cues, lighting, menus, sound, and the ending checked. Repeat on Windows with real keyboard, mouse and controller.
- Windows performance at 1920 × 1080 on the target PC. Record the CPU, GPU, quality level, and timing in the 8 PM detour and 11:30 PM chase. Use this evidence to set the minimum specs on Steam.
- Five first-time players on the original Phase 1 app. Record the results separately.
- Studio name, stable bundle identifier, asset rights, credits, and language review. The build from **Tools → Twelve Chimes → Build Steam → Windows** requires final project identity settings. See the [Steam release guide](../STEAM_RELEASE.md) and [store copy](../Store/STORE_PAGE.md).
