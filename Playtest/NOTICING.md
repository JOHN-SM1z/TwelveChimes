# How fast the family notices Momiq

Changed on December 25, 2026, because a player said: the family notices immediately.

**These numbers are arithmetic, not a playtest.** `python3 Playtest/measure_noticing.py` reads the real tuning files and copies the rules of the scripts. Momiq moves in full view the whole time, which is the worst case. The new version has not been compiled or played in Unity yet.

## Why it felt immediate

1. **The warning was shorter than one move.** Clicks, steps or voices stopped 0.6 s before the look (Laylo's giggle 0.4 s). Pulling himself onto a branch takes 0.6 s, and he can't freeze in the middle of it. Noticing a silence and pressing a key often takes about a second.
2. **The look began at full speed.** Suspicion rose from the first tenth of a second.
3. **Nothing on the screen warned.** The eye opened only when suspicion was already rising, and the people are usually behind the camera.
4. **Grandma noticed during her own warning.** While her head was still going up or down, her wide view already reached the floor and the gifts.
5. **After a catch the same person was often still looking,** and the second of grace began while the screen was black.
6. **Close up Laylo was almost twice as fast as an adult** (100 against 52 points per second), and while she runs she mostly looks from close up.

## What is different now

- Every warning is **1 second** long. After a crash or a ringing glass it is 0.7 s (it was 0.35 s).
- Every look **starts softly**: 0.5 s until an adult looks properly, 0.3 s for Laylo.
- **The eye icon opens and grows with the warning** and stays open while the person looks. The warning can be seen as well as heard, also by players who can't hear it.
- Nobody notices anything before the look begins, Grandma included. Her head now lifts three times as far as a hint.
- After a catch, a look that is still going on no longer counts, and the grace is 2 s. After the pause menu it is 1 s, at most once in 10 s: otherwise pressing Esc again and again would hide him.
- The same counts for a look that is already going on when Laylo's wish at 7 PM ends: its warning came while the player couldn't act.
- At 11 PM the eye also opens for a warning while the tree still shakes, and whoever is still looking when the shaking stops starts softly again. Before, a stomp could swallow the whole warning.
- Close up Laylo is now about 1.2 times as fast as an adult (64 against 52 points per second; her own multiplier went from 2.5 to 1.6). The guest, the dancers and Laylo look a little longer, so ignoring them is still dangerous.
- The assists are unchanged (suspicion × 0.6 and × 0.3).

## Before and after

Seconds from the start of the warning until he is caught, if he never freezes:

| Who | Distance (u) | Warning | Caught, normal light | Caught, next to a lit bulb | Assist "Slower" | Assist "Very slow" |
|---|---|---|---|---|---|---|
| Grandma | 146 | 0.6 → 1.0 | 3.9 → 4.6 | 2.8 → 3.5 | 5.8 → 6.5 | 10.6 → 11.2 |
| Mom, walking | 120 | 0.6 → 1.0 | 4.0 → 4.6 | 2.9 → 3.5 | 5.9 → 6.5 | 10.7 → 11.2 |
| The guest | 121 | 0.6 → 1.0 | 3.9 → 4.6 | 2.8 → 3.5 | 5.8 → 6.5 | 10.6 → 11.2 |
| Laylo, running | 59 | 0.4 → 1.0 | 1.5 → 3.0 | 1.1 → 2.5 | 2.3 → 4.2 | 4.2 → 6.8 |
| Mom or guest, dancing | 112 | 0.6 → 1.0 | 3.9 → 4.6 | 2.8 → 3.5 | 5.8 → 6.5 | 10.6 → 11.2 |
| Laylo, dancing | 99 | 0.6 → 1.0 | 3.6 → 4.1 | 2.6 → 3.2 | 5.3 → 5.8 | 9.4 → 10.0 |
| Crash, Grandma stares | 146 | 0.35 → 0.7 | 3.6 → 4.3 | 2.5 → 3.2 | 5.6 → 6.2 | 10.3 → 11.0 |
| Crash, Laylo stares | 59 | 0.35 → 0.7 | 1.4 → 2.7 | 1.1 → 2.1 | 2.2 → 4.0 | 4.1 → 6.6 |

By distance, seconds from the start of the look (60 u are one metre in the room):

| | 40–45 u | 70 u | 100 u | 150 u | 170–200 u |
|---|---|---|---|---|---|
| An adult | 2.2 → 2.5 | | 3.4 → 3.6 | 3.3 → 3.6 | 4.3 → 4.5 |
| Laylo | 1.1 → 2.0 | 1.1 → 2.0 | 2.9 → 3.1 | | 3.8 → 4.0 |

**A player who reacts** (0.35 to 0.7 s after noticing the tell, plus 0.1 to 0.5 s to hear that a rhythm has stopped, sometimes in the middle of a move; these reaction times are an assumption): the share of looks that leave the meter at zero.

| Grandma | Mom | Guest | Laylo | Mom or guest, dancing | Laylo, dancing | Crash, Grandma | Crash, Laylo |
|---|---|---|---|---|---|---|---|
| 0 → 88 % | 0 → 57 % | 34 → 100 % | 10 → 100 % | 50 → 100 % | 66 → 100 % | 2 → 88 % | 2 → 90 % |

**Freezing still matters.** A player who never freezes and stays in view is caught in this share of single looks:

| | Grandma | Mom | Guest | Laylo | Mom or guest, dancing | Laylo, dancing |
|---|---|---|---|---|---|---|
| Normal light | 62 → 44 % | 41 → 31 % | 0 → 0 % | 0 → 0 % | 0 → 0 % | 0 → 0 % |
| Next to a lit bulb | 100 → 83 % | 100 → 99 % | 50 → 67 % | 50 → 37 % | 32 → 48 % | 47 → 84 % |

## Still to check in the game

- That it feels fair to a person, above all on the first look at 7 PM.
- That the bigger eye does not cover its neighbour or anything else.
- At 11 PM: a shout right after a stomp opens the eye at once.
- That the longer warning (1 s instead of 0.6 s) doesn't make Grandma's evening boring.

To change it: `Settings/WatcherTuning` (Focus Time) and the warning times in `GrandmaTuning`, `MomTuning`, `GuestTuning`, `KidTuning`, `DanceTuning`, `StartleTuning` (a crash), `DetourTuning` (Glass Look Delay: the ringing glass) and `CatChaseTuning` (Shout Warning: Mom's shout at 11:55 PM).
