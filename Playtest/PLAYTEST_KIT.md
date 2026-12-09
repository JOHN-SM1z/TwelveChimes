# Twelve Chimes — Phase 1 playtest kit (gate: Jan 31, 2027)

The question this answers: **is freeze-climbing fun for people who have never seen the game?**
The gate rule (from `SPEC_ADDENDUM.md` C8):

> **Pass** if at least **4 of 5** testers rate "Was freezing fun?" **4 or 5**,
> **and** at least **3 of 5** worked out on their own that **"clicks stop = freeze"**.
> If it fails, fix the core grey box before making any art.

What you need: this file, the printed `CONTROLS_CARD.md`, the playtest build, a timer, and a pen
or a notes app. About **30 minutes per tester** (5 setup, 15 play, 10 questions).

---

## 1. Before the first session

1. **Pick 5 testers** who have **never seen or heard about** the game. **At least 2** should be
   people who rarely play video games. Avoid people who will be polite instead of honest; tell
   them "you can't hurt my feelings, problems are what I'm looking for".
2. **Book them** between now and **Jan 31, 2027**. Several short sessions beat one long day:
   if tester 1 hits a bug that blocks everything, you can fix it before tester 2.
3. **Use the builds that are already made**, both in `TwelveChimes/Builds/Playtest_2026-12-08/`:
   - Mac: `Mac/Twelve Chimes.app`
   - Windows: `Playtest_2026-12-08_Windows.zip` (the same game; see "Windows build" at the bottom)

   Both are the Phase 1 game, version 0.1.0. **Don't make a new playtest build from Unity:** the
   project now contains Phase 2 (Mom, the clock, Kosmonavt...), so a new build would test the
   wrong game. If a Phase 1 fix is ever needed, ask Claude to rebuild from the Phase 1 commit
   `ee1bff4`.
4. **Play the build yourself once**, start to star, before any tester. Then delete your own log
   (step 6 below shows where logs are) so it doesn't get mixed up with testers' logs.
5. **Decide the input:** keyboard and mouse for everyone, unless a tester asks for a gamepad.
   Write down which they used.
6. **Room:** quiet, **sound on, at a clear volume** (Grandma's knitting clicks are the key signal).
   Headphones are fine. You sit **behind and to the side**, where you can see the screen but are
   not in their eyeline.

## 2. Running one session

### Setup (before they sit down)
1. Quit the game if it is open (**⌘Q**). **Each tester gets a fresh launch:** a new log file
   starts every time the game opens.
2. Put the controls card next to the keyboard.
3. Have the notes sheet (section 3) ready with the tester's number, date and input type.

### What to say (read it out, word for word)
> "Thanks for helping. This is a very early version of a game I'm making, made of plain grey
> shapes. I'm testing the game, not you. There are no wrong ways to play.
> Here are the controls. Please think out loud as you play: say what you're trying to do, what
> you notice, what confuses you. I won't answer questions or help while you play, because I
> need to see what happens without me. I'll stop you after 15 minutes. Ready?"

Then: **double-click Twelve Chimes.app**, click once in the window, and **start a 15-minute timer**.

### While they play: the rules
- **Do not help. Do not explain Grandma, the clicks, or freezing.** If they ask, say
  *"What do you think?"* or *"Try whatever you'd try at home."*
- **Do not react** (no sighs, laughs or "ooh" when they nearly get it).
- **Write down what they say**, especially anything about sound, clicks, Grandma or being seen.
  Their exact words are gold.
- **Stuck rule:** if they are stuck on the *same spot* for **3 minutes** and clearly frustrated,
  you may rescue them: press **F1**, then **F2** (jumps to the next checkpoint), then **F1** again
  to hide the panel. The log records this, so note it too.
- At 15 minutes say *"Thanks, that's time"*, even mid-jump. If they reached the star earlier,
  note the time and stop there.

### After they play: the questions (ask in this order, write the answers)
1. **"On a scale of 1 to 5, was freezing fun?"** (1 = not at all, 5 = a lot) — *then* "Why?"
2. **"How did you know Grandma was about to look?"** Don't hint. If they say "I didn't", that's
   the answer.
3. **"What was the most annoying thing?"**
4. **"Would you play two hours of this?"** (yes / maybe / no) — "What would make it a yes?"
5. *(optional)* "Was anything confusing about the controls?"
6. *(optional)* "If you told a friend about this game, what would you say?"

### Save the log (2 minutes)
1. In the game, press **F1**, then **F5**: Finder opens the log folder
   (`~/Library/Application Support/DefaultCompany/TwelveChimes/Playtests/`).
2. The newest two files are this tester's: `play_<date>_<time>.csv` and `..._summary.txt`.
3. Make a folder `Playtest/Results/Tester_1/` (2, 3...) next to this file and **copy both files in**.
4. Quit the game (**⌘Q**). The summary file is complete once the game is closed.

## 3. Notes sheet (one per tester)

```
Tester #: ___   Date: ________   Input: keyboard+mouse / gamepad   Plays games: often / rarely

TIME   WHAT HAPPENED / WHAT THEY SAID
____   __________________________________________________________
____   __________________________________________________________
____   __________________________________________________________
____   __________________________________________________________

Key moments (write the time, or "never"):
  First caught by Grandma ........................ ____
  First freeze when the clicks stopped ........... ____
  Said something about the clicks / sound ........ ____   Words: __________________
  Reached the gold gift (checkpoint 1) ........... ____
  Reached halfway (checkpoint 2) ................. ____
  Reached the star ............................... ____
  Used the stuck rule (F2)? ....... no / yes at ____

Q1 freezing fun (1-5): ___   Why: _____________________________________
Q2 how did you know she'd look: ___________________________________________
Q3 most annoying: _________________________________________________________
Q4 two hours? yes / maybe / no   What would make it yes: ___________________
Found the tell on their own? (decide using the rule in section 4): YES / NO
```

## 4. Scoring

**"Found the tell on their own" = YES** only if **both**:
- their answer to Q2 mentions the **clicking / sound stopping** (or the knitting stopping), and
- you did **not** hint at it (including the stuck rule: if you used F2 *before* they found it,
  mark NO unless Q2 is still clearly about the clicks).

The log backs this up. In `..._summary.txt`, look at **"Freezes in the warning (clicks
stopped, before she looked)"**. Several of those, especially in the second half of the session,
mean they were reacting to the sound and not to seeing her turn. A tester who says "the sound"
but has 0 warning freezes probably guessed afterwards. Note it, but go with what they said.

### Results table (fill in after all 5)

| Tester | Gamer? | Q1 fun (1–5) | Found tell? | Caught | Grip falls | Time to CP1 | Reached | Q4 two hours? |
|---|---|---|---|---|---|---|---|---|
| 1 | | | | | | | | |
| 2 | | | | | | | | |
| 3 | | | | | | | | |
| 4 | | | | | | | | |
| 5 | | | | | | | | |

*Caught, Grip falls, Time to CP1 and Reached come from each tester's summary file
(Caught by Grandma · Grip ran out · Time to checkpoint 1 · Best checkpoint / star).*

**Gate:** Q1 ≥ 4 for **__ / 5** (need 4) · found the tell **__ / 5** (need 3) → **PASS / FAIL**

## 5. What the numbers tell you (to decide fixes)

| You see | It probably means | Try first (no code: edit the tuning assets) |
|---|---|---|
| Caught many times, never froze in the warning | The tell is too subtle | `GrandmaTuning` → **Glance Warning** 0.6 → 1.0 s; louder clicks (**Click Volume**) |
| Freezes in the warning but still caught | Too punishing | `WatcherTuning` → **Base Rate** 35 → 25, or **Still Unfrozen Multiplier** 0.3 → 0.15 |
| Never caught, bored | Too easy | `GrandmaTuning` → shorter **Knit Min/Max** (4–9 s → 3–6 s) |
| Many "Grip ran out" | Grip too short | `MomiqTuning` → **Grip Drain Hanging** 8 → 6 |
| Long time to checkpoint 1 | Gifts/first branch confusing | Watch your notes: where did they try to go? |
| "Annoying": camera | Camera too close/far, too fast | `Momiq Camera` → Orbital Follow **Radius** 7; Input Axis Controller gain |

Change **one thing at a time between testers**, and write down what you changed and before which
tester. Otherwise you can't tell what helped.

## 6. Debug keys (for you, not testers)

Press **F1** to show the debug panel. **The other keys only work while the panel is visible**,
so testers can't trigger them by accident.

| Key | Does | Logged as |
|---|---|---|
| F1 | Show / hide the numbers panel | — |
| F2 | Jump to the next checkpoint | `debug,skip_to_next_checkpoint` |
| F3 | Grandma blind on/off (no suspicion) | `debug,grandma_blind_on/off` |
| F4 | Half speed on/off | `debug,time_scale_…` |
| F5 | Open the log folder | — |

## 7. Builds on other machines

- **Another Mac:** zip the app first (right-click **Twelve Chimes.app → Compress**). On their Mac,
  unzip, then **right-click → Open → Open** the first time. The build isn't signed, so macOS
  warns about it once. If macOS says it's "damaged", open Terminal and run
  `xattr -cr ~/Downloads/"Twelve Chimes.app"` (adjust the path), then open it again.
  Logs on their Mac are in the same folder as above.
- **Windows build:** ready as `Builds/Playtest_2026-12-08/Playtest_2026-12-08_Windows.zip`
  (37 MB; built Dec 10, 2026 from the same Phase 1 commit as the Mac build). Copy the zip to the
  PC, right-click → **Extract All**, open the `Windows` folder, double-click **Twelve Chimes.exe**.
  The build isn't signed, so the first time Windows may show "Windows protected your PC": click
  **More info → Run anyway**. Keep all the files together; the .exe doesn't work on its own.
  **Test it on a real PC before a tester uses it** (nobody has run it on Windows yet). Windows logs:
  `%USERPROFILE%\AppData\LocalLow\DefaultCompany\TwelveChimes\Playtests\`.

## 8. The log file, column by column

`play_<date>_<time>.csv` has one row per event (open it in Numbers, Excel or Google Sheets):

| Column | Meaning |
|---|---|
| time_s | Seconds since the game started |
| event | `session_start`, `sample` (every 5 s), `caught`, `respawned`, `grip_empty`, `fell_off`, `checkpoint`, `goal`, `hang_start`, `freeze_start`, `freeze_end`, `debug`, `session_end` |
| detail | e.g. which checkpoint, which branch, how long a freeze lasted, or for `freeze_start` **when** it happened: `in_warning` · `just_after_look` · `late_in_look` · `while_knitting` |
| x, y, z | Where Momiq was (y = height; the star is at about 68) |
| state | Grounded / Airborne / Hanging / Climbing, plus `+frozen` |
| grip | 0–100 |
| suspicion | Grandma's suspicion 0–100 |
| grandma_phase | Knitting / GlanceWarning / Looking / Returning |

Tip: filter `event = sample` and chart `y` over `time_s` to see where a tester got stuck.
