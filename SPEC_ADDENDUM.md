# Twelve Chimes — Spec Analysis & Addendum
Written Dec 8, 2026. Inputs: `Twelve Chimes - Game Design and Tech Spec.pdf` (Dec 7, 2026),
`CLAUDE.md`, `START_HERE.md`, and the state of `~/ARCHA`.

This file does three things:
1. **Part A** says what is in the folder today and where the PDF and CLAUDE.md disagree.
2. **Part B** fixes the problems that would break Phase 1 if nobody changed them.
3. **Part C** adds the details the spec leaves open: exact numbers, rules and checklists.

Items marked **[DECISION]** are John's call. Items marked **[VERIFY]** are facts I could not confirm.

---

## PART A — What exists today

### A1. The folder
| Item | Status |
|---|---|
| `CLAUDE.md` | Present. A good brief for Phase 1. |
| `START_HERE.md` | Present. Install and first-prompt steps. |
| Unity project `~/ARCHA/TwelveChimes` | **Not created yet** |
| Unity Hub / Unity 6.3 | **Not installed** on this Mac |
| Version control | **None.** The folder is not a git repo and Git LFS is not installed. |
| Spec PDF | Only in `~/Downloads`. Copy it to `~/ARCHA/Docs/` so it lives with the project. |

So Phase 1 has not started, and nothing needs fixing in code. That makes this the cheapest
time to fix the spec.

### A2. Where the PDF and CLAUDE.md disagree
| Topic | PDF says | CLAUDE.md says | Effect |
|---|---|---|---|
| Team | 2 people × 15 h/week, 12 months | John alone, new to Unity | **Biggest risk.** Roughly half the hours, plus learning time. See C10. |
| Platforms | Windows first, then Steam Deck, Mac/Linux "if time" | Windows/Mac | John works on a Mac, so Mac is the natural test build. Windows still has to be tested on a real PC before launch. |
| Version control | Unity Version Control | UVCS **or** git | **[DECISION]** See C9. |
| Scene setup | Shared Room scene + one scene per stage, for 2 people | One scene `Stage1_UnderTree` | Fine for Phase 1. Split scenes later. |
| Checkpoints | "back at the last checkpoint" | "last touched wins" | "Last touched" can send you backwards. See B4. |
| Learning time | Risk table: "add 2–3 months for learning" | Gate is Jan 31, 2027 | The roadmap never added those months. The gate is 7.5 weeks away. See C10. |

---

## PART B — Problems to fix before coding (Phase 1 blockers)

### B1. Watcher range is wrong for the 60× scale ⚠️
CLAUDE.md gives the watcher a **25 u** range and a "close" bonus under **8 u**. At 60× scale:
- 25 u = **42 cm** in real life, and 8 u = **13 cm**.
- Grandma's armchair is about 2.5 m from the tree, which is **~150 u**. Her seated eyes are
  about 1.15 m up, which is **~69 u**.

With a 25 u range, Grandma could never see the tree, and the core loop could not be tested.

**Fix (WatcherTuning defaults):**
| Field | Old | New | Real-world |
|---|---|---|---|
| viewDistance | 25 | **260** | ~4.3 m |
| closeDistance (×1.5 rate) | 8 | **60** | ~1 m (when someone leans in) |
| farDistance (×0.75 rate) | — | **180** | ~3 m |
| fovDegrees | 110 | 110 | (unchanged) |
| coneEdgeDegrees (×0.5 rate) | "edge" | **outer 15° on each side** | |

### B2. Branch spacing vs. jump height ⚠️
Jump physics from CLAUDE.md (gravity −25, jump 2.2):
- Take-off speed √(2·25·2.2) ≈ **10.5 u/s**, about 0.42 s to the top of the jump, about **0.84 s** in the air.
- Distance on flat ground: run ≈ **5.5 u**, walk ≈ **3.4 u**.
- Reach: hands at ~1.4 u plus 2.2 jump plus grab cast. He can grab a branch whose underside
  is at most **~4.0 u** above the surface he jumped from.

Phase 1 step 10 asks for "~20 branches spiralling up" a 120 u tree. That puts branches
**6 u apart**, and Momiq **cannot reach the next one**.

**Fix:** keep vertical gaps at **2.5–3.5 u** (4.0 at most, as a "hard" jump). With 20 branches
that is about **60 u** of tree. Build the **bottom half only** (0–60 u) at the correct scale.
Put a placeholder "goal star" at 60 u for the prototype. Stage 1 in the PDF is "Under the
tree" (floor to the gifts), so gift boxes 6–18 u tall make good first steps.

Rule of thumb for the whole game: **120 u ÷ 5 stages ≈ 24 u of height per stage, about 8–10 holds.**

### B3. A forward-only grab cast misses branches overhead ⚠️
The grab is a SphereCast *forward* from hand height. A horizontal branch above Momiq's head
is hit by an *upward* cast, not a forward one. Jumping up to a branch is the most common
move in the game.

**Fix:** two casts, both on the Climbable layer:
- Forward: from hand height (1.4 u), radius 0.35, distance 0.8 (as already written).
- Upward: from head (1.7 u), radius 0.35, distance **0.6**.
Use the closest hit. Grab only if the surface normal is not pointing down at Momiq
(dot(normal, up) > −0.5), so he does not "grab" the underside of a gift box lid.

### B4. "Last touched checkpoint wins" can send the player backwards
If Momiq falls past an older checkpoint, he would respawn lower down.

**Fix:** give each Checkpoint an `order` int. The **highest order touched** wins.

### B5. Standing still without freezing: what happens?
The spec only says suspicion rises "if visible and **moving**". If standing still is also
safe, the Freeze button only matters while hanging, and the core idea gets weaker.

**Fix (proposed rule):** ornaments that are awake fidget and breathe.
- Visible + **moving**: full rate (35/s base).
- Visible + **still but not frozen**: **30% rate** (about 10/s, so caught after ~10 s of staring).
- **Frozen** or hidden: decays at 20/s.

"Moving" = horizontal speed > 0.2 u/s, or any jump, grab, climb or shimmy this tick.
**[DECISION]** Without this rule the Freeze button means much less.

### B6. Grip-empty re-grab loophole
When grip hits 0, Momiq falls. Nothing stops him from grabbing the next branch at once with
0 grip, which would trap him in a fall-grab-fall loop.

**Fix:** after a grip-out fall, **grabbing is blocked until grip ≥ 20**. Standing on a
Branch or Bauble refills it in under 1 s. If nothing is below within 40 u (downward raycast),
respawn at the checkpoint instead. That is a safety net for gaps in level design.

---

## PART C — Added specifics

### C1. Character controller (MomiqTuning defaults)
| Group | Field | Value | Note |
|---|---|---|---|
| Body | height / radius | 1.8 / 0.4 | given |
| | skinWidth | 0.04 | ~10% of radius, as Unity recommends |
| | stepOffset | 0.3 | |
| | slopeLimit | 45° | |
| | handHeight | 1.4 | grab cast origin |
| Move | walkSpeed / runSpeed | 4 / 6.5 | given |
| | acceleration / deceleration | 20 / 26 u/s² (30 / 40 until Dec 23, 2026) | snappy but not instant |
| | airControl | 0.6 | fraction of ground control |
| | turnSpeed | 600 °/s (720 until Dec 23, 2026) | |
| Jump | jumpHeight / gravity | 2.2 / −25 | given |
| | fallGravityMultiplier | 1.4 | faster fall feels less floaty |
| | maxFallSpeed | 30 u/s | |
| | coyoteTime | 0.12 s | jump just after walking off an edge |
| | jumpBuffer | 0.12 s | jump pressed just before landing still counts |
| Hang | shimmySpeed | 1.5 | given |
| | climbUpDuration | 0.6 s (0.45 s until Dec 23, 2026) | "mantle" onto the top of the branch |
| | grabCooldownAfterDrop | 0.3 s | stops instant re-grab |
| Freeze | freezeEnterTime | 0.08 s | almost instant, but readable |
| | unfreezeDelay | 0.1 s | |
| | frozenTint / pulse | ×0.85 brightness, scale pulse 1.00↔0.98 at 1 Hz | the "visual hint" |

**State rules (the five states, written out):**
- **Grounded**: walk, run, jump. Grab pressed near a branch → Hanging.
- **Airborne**: air control at 60%. Grab held while passing a branch → Hanging (auto-catch).
  Freeze in the air is **allowed**: no air control, he drops like an ornament (fits the lore).
- **Hanging**: hold position. A/D shimmy along the branch axis. W or Jump → Climbing.
  S or Grab again → drop. Shimmy stops 0.5 u before the branch tip.
- **Climbing**: a short scripted move (0.6 s; 0.45 s until Dec 23, 2026) onto the top of the branch, then Grounded.
  Input is locked and the climb counts as "moving".
- **Frozen**: not a separate place. It is a *flag* on Grounded, Hanging or Airborne. While
  frozen there is no input movement, and gravity and grip still apply. Code it as
  `isFrozen` on top of the base state. Otherwise "frozen while hanging" needs its own
  sixth state.

### C2. Grip (GripSystem defaults)
| Field | Value | Result |
|---|---|---|
| max | 100 | |
| drainHanging | 8/s | 12.5 s of hanging from full |
| drainHangingFrozen | 12/s | 8.3 s. A 5 s glance from Grandma costs 60 grip. |
| refillStanding | 25/s | 4 s to refill fully. Applies on Branch, Bauble **and the floor**. |
| climbUpCost | 5 | stops endless hang-climb-hang without resting |
| lowWarning | 30 | wire-creak sound and ring flashes. Not shown by colour alone. |
| regrabMinimum | 20 | see B6 |

Event: `OnGripChanged(float normalized01)`. Send 0–1, not 0–100, so the UI does not need
to know the max.

### C3. Vision (Watcher) details
- **Check every 0.1 s**, with a random start offset per watcher so they do not all raycast on the same frame.
- **Three raycasts** (head, chest, feet). Visibility = fraction of rays that reach Momiq (0, ⅓, ⅔, 1).
  The rate is multiplied by that fraction, so being half behind a branch half-protects you.
- Layer mask for the ray: Obstacle + Climbable + Momiq. If the first thing hit is Momiq, that ray counts as visible.
- **Rate formula:** `rate = base(35) × distanceMult × edgeMult × visibility × stillnessMult × focus × lightMult`
  - focus (since Dec 25, 2026): grows from 0 to 1 over the first 0.5 s of every look (Laylo 0.3 s). Nobody spots a tiny ornament in the first instant.
  - distanceMult: 1.5 under 60 u, 1.0 up to 180 u, 0.75 beyond.
  - edgeMult: 0.5 in the outer 15° of the cone, otherwise 1.0.
  - stillnessMult: 1.0 moving, 0.3 still and unfrozen (B5).
  - lightMult: **1.0 in Phase 1**. Stage 4 garland work changes it later.
- **Decay:** 20/s, starting **0.5 s** after he stops being seen. That short pause gives a
  "did she notice?" beat. Tunable, can be set to 0.
- **Caught (100):** input off, 0.4 s fade, respawn at checkpoint, **all** watchers' suspicion reset to 0,
  grip reset to 100, 2 s grace period during which suspicion cannot rise (it starts while the picture is black). A look that is
  still going on at that moment doesn't count any more. Raise `GameEvents.OnCaught(watcher)`.
- **Eye icon UI:** closed eye while the person is busy. It opens and grows when the warning begins and stays open during the look
  (since Dec 25, 2026). Open grey eye up to 50, open yellow eye at 50–99 with a pulse,
  red at 100. Shape and pulse change too, not only colour (accessibility rule in the PDF).

**Sanity check:** in full view, moving, at mid-range he is caught after ~2.9 s.
Close up ~1.9 s, at the cone edge ~5.7 s, plus about 0.25 s for the soft start of the look. Grandma's "glance warning" was 0.6 s, which was
too short: pulling himself up takes 0.6 s and can't be interrupted. All warnings are 1 s now, 0.7 s after a crash.
Measured before and after: `Playtest/NOTICING.md`.

### C4. Grandma behaviour
| Phase | Duration | Head / cone | Sound |
|---|---|---|---|
| Knitting | 4–9 s random | looking down at her lap (cone points to the floor in front of the chair) | needle click loop, ~3 clicks/s |
| Glance warning | 1 s | head starts to lift; she notices nothing yet | **clicks stop** |
| Looking at tree | 2–5 s | cone aimed at a point on the tree near Momiq's height ± 10 u | silence, a soft sigh at the start |
| Back to knitting | 0.4 s | head lowers | clicks restart |

- Tunable "no two long looks in a row" rule: after a look longer than 4 s, the next knitting phase lasts at least 6 s.
- Sound: **record real knitting needles** (Grandma's own if possible). It is free, and nobody else owns it.
  If you download a sound, use only CC0 files.
- Phase 1 cone: rotate an empty "Head" transform. Gizmo colours: green, yellow, red.

### C5. Grey-box scene: `Stage1_UnderTree` (fixed numbers)
| Object | Size (u) | Real size | Layer / Tag |
|---|---|---|---|
| Floor | 300 × 360 plane | 5 × 6 m room | Obstacle (+ refills grip) |
| Trunk | cylinder Ø 3.6, height 120 | 6 cm trunk | Obstacle (blocks sight; too steep to grab anyway) |
| Branches | capsule radius **0.5**, length 8–14, 20 pcs, spiral every **~15°** (13–17°), vertical gap 2.5–3.5 | | Climbable / "Branch" |
| Gift boxes | 3 cubes: tops at 3.5, 7, 10.5 u (a stair up to the first branch at 13.2) | 6–18 cm gifts | Climbable |
| Armchair + Grandma | capsule 25 × 100 seated, eyes at 69 u, 150 u from trunk | | Watcher |
| Checkpoints | 2 trigger boxes 4 × 3 × 4 (order 1 at ~20 u, order 2 at ~40 u) | | "Checkpoint" |
| Goal star | sphere Ø 3 at the top of the built section (~60 u) | | trigger |
| Camera | Cinemachine 3: CinemachineCamera + Orbital Follow (radius 7, target offset y 1.2) + Rotation Composer + Deoccluder (ignore Momiq layer) | | |
| Main camera clip | near 0.05, far 1500 | | |

**Why ~15° and not 35° (changed Dec 8, 2026 after play-testing):** Momiq can grab a branch at most ~1.65 u to the side (0.8 cast + 0.35 sphere + 0.5 branch radius). Standing at distance R from the trunk centre, the next branch is about R·sin(turn) to the side. At 35° that is only reachable within ~2.9 u of the trunk centre, and the trunk itself (radius 1.8) covers most of that. At 15° it is reachable out to ~6 u. `Tools > Twelve Chimes > Check Branch Reach` measures this on the real colliders.

Branch radius 0.5 is thicker than reality (~0.3 u). That is on purpose, so Momiq (radius 0.4)
can walk along it. If his feet jitter on the round top, add a thin invisible box (1.0 wide, 0.1 tall)
on top of each branch to walk on.

**Layers** (Edit → Project Settings → Tags and Layers): 8 Climbable, 9 Watcher, 10 Momiq, 11 Obstacle.
**Tags:** Branch, Bauble, Checkpoint, plus **Goal**.

### C6. Controls (final mapping)
| Action | Keyboard / mouse | Gamepad | Type |
|---|---|---|---|
| Move | WASD | Left stick | Value Vector2 |
| Look | Mouse delta | Right stick | Value Vector2 |
| Run | Left Ctrl (hold) | Left stick click | Button |
| Jump | Space | South (A / ✕) | Button |
| Grab | E or RMB | Right trigger | Button: press grabs, press again drops |
| Freeze | Left Shift (hold) | Left trigger (hold) | Button (hold) |
| Pause | Esc | Start | Button |
| Debug overlay | F1 | — | editor/dev builds only |

CLAUDE.md does not list a **Run** button. I added one because walk 4 and run 6.5 need a way to switch.
**[DECISION]** The other option is "run when the stick is pushed past 70%".
Toggle-freeze for accessibility comes later (assist options).

### C7. Debug helpers (small, but they make the Jan playtests much faster)
- F1 overlay: state, frozen flag, grip, each watcher's suspicion, FPS.
- F2: teleport to the next checkpoint. F3: god mode (no suspicion). F4: timescale 0.5×/1×.
- **Playtest log** (optional, ~40 lines): write each Caught, GripEmpty, Checkpoint and Goal event,
  with a timestamp, to a CSV in `Application.persistentDataPath`. After each tester you get
  hard numbers instead of guesses.
  **[DECISION]** Not in the CLAUDE.md Phase 1 list. Needs your OK to add.

### C8. Jan 31 playtest protocol
- **Builds:** a Mac build (yours) and a Windows build (Unity "Windows Build Support (Mono)" can build it from your Mac).
  Test the Windows build on any PC before handing it out.
- **Testers:** 5 people who have **not** seen the game. At least 2 should not play games often.
- **Session:** a card with the controls only. Do not explain Grandma's knitting. Watch for 15 minutes without helping, and take notes.
- **Measure:** catches per tester, grip falls, time to reach checkpoint 1, and **did they work out "clicks stop = freeze" on their own?**
- **Ask after:**
  1. Was freezing fun? (1–5)
  2. How did you know Grandma was about to look?
  3. What was most annoying?
  4. Would you play two hours of this?
- **Gate passes if:** at least 4 of 5 give question 1 a 4 or higher, **and** at least 3 of 5 found the knitting tell on their own.
  If not, fix the core before any art (as the PDF says).

### C9. Version control
Git is easier for a beginner on Mac with **GitHub Desktop** (free, a visual app). Set it up like this:
- Unity's standard `.gitignore`. Ignore `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build*/`.
- **Git LFS** for `.fbx .png .psd .wav .mp3 .blend`. Not needed in Phase 1, but set it up early.
- Unity: Edit → Project Settings → Editor → Asset Serialization = **Force Text** (the default), and Version Control mode = **Visible Meta Files**.
- Commit after every working feature (CLAUDE.md rule), with messages like `Phase1: grip drains while hanging`.

UVCS (the PDF's choice) is built into Unity Hub and works fine too. **[DECISION]** Pick one and do not switch.

### C10. Solo schedule reality check
The PDF plan is 2 × 15 h × 52 weeks ≈ **1,560 hours**. Alone at 15 h/week you have **~780 hours**,
minus the 2–3 months of learning the PDF itself warns about.

**Phase 1 week plan (Dec 8 → Jan 31):**
| Week | Dates | Goal |
|---|---|---|
| 1 | Dec 8–14 | Install Unity, create project, git, folders, input actions, walk and jump with the camera |
| 2 | Dec 15–21 | Grab (both casts), hang, shimmy, climb-up. GripSystem. |
| 3 | Dec 22–28 | Freeze flag and visual. Grey-box scene. Checkpoints and respawn. |
| 4 | Dec 29–Jan 4 | **Buffer.** It is New Year. |
| 5 | Jan 5–11 | Watcher and GrandmaBehaviour with the click sound |
| 6 | Jan 12–18 | Grip ring, eye icons, debug overlay. Tune by playing it yourself. |
| 7 | Jan 19–25 | Mac and Windows builds, 1–2 friendly testers, fixes |
| 8 | Jan 26–31 | 5 fresh testers, protocol C8 |

**For launch, choose one [DECISION]:**
- **A. Keep Dec 2, 2027 and cut scope:** 1 guest instead of 3 (others heard, not seen).
  Cut mirror view. 6 memory ornaments with painted stills (12 later as a free update).
  4 story scenes made from stills and subtitles instead of 8 in-engine scenes. Steam Deck after launch.
  Commission music (the $0–200 line).
- **B. Keep full scope and launch early Dec 2028.** The PDF already names this as the fallback.

Decide this after the Jan 31 gate, once you know your real speed.

### C11. Story consistency (suggestions, not canon)
The PDF dates mostly line up. These fill the gaps:
- **Family line:** Zulfiya (b. ~1948, bought the ornaments at about 20 in 1968) → her husband worked
  three winters "in the north" (fits the **BAM railway** build, 1974–84, which drew workers from all over
  the USSR) → he comes home in 1980 → their son **Rustam** (b. ~1986) → wife **Nodira** → **Laylo** (b. 2018, age 8).
  The echo: Grandpa was away then, his son is away now.
- **Is Grandpa alive?** The spec is silent. If he has passed away, it explains why Grandma "knows more than
  she says" and why she smiles at "Just like 1979". **[DECISION]**
- **12 memory years** (one per chime): 1968, 1972, 1979, 1980, 1986, 1992 (first New Year after independence),
  1997, 2000, 2008, 2018, 2021, 2025 (last New Year with Dad home).
- **Finale timing:** the PDF says both "one free minute" and "the climb lasts twelve chimes".
  Make the finale **60 s**, with chimes every ~4.5 s after a ~6 s lead-in.
- **[VERIFY] The midnight broadcast:** Tashkent is UTC+5 and Moscow is UTC+3, so the Kremlin
  chimes air at 2 AM Tashkent time. Ask family what Uzbek TV shows at local midnight (the president's address,
  then which clock?). The Tashkent Chimes clock tower is a likely, very local image.
- **Needle-tip "damage zones":** the game has no health. Proposal: touching a tip costs 30 grip and a small knock back.
  Nothing else.

### C12. Business and launch details the PDF leaves out
- **Apple Developer Program, $99/year.** Needed to sign and notarize a Mac build for Steam.
  Not in the PDF budget. Skip it if Mac launches later.
- **Steam, tax and store rules were checked on Dec 24, 2026: see [STEAM_RELEASE.md](STEAM_RELEASE.md). It replaces the three points below where they differ (21 days, not 30; US tax 0% by treaty).**
- **Steam timing rules [VERIFY current rules]:** release no earlier than 30 days after paying the $100 fee,
  and the store page should be "Coming Soon" for at least 2 weeks before release (aim for months, to collect wishlists).
  The Apr 30, 2027 page date is good.
- **Taxes [VERIFY]:** Steam's tax interview asks for a W-8BEN. Check IRS Publication 901 for whether the
  old US–USSR treaty still covers Uzbekistan. If it does not, Steam withholds 30% of US sales.
  A local accountant should confirm. You will also need a bank account that can receive USD via SWIFT.
- **Fonts:** use **Noto Sans** (free, OFL licence) as a TextMeshPro asset. It covers Latin, Cyrillic, ʻ **U+02BB** (oʻ, gʻ)
  **and** ʼ **U+02BC** (the Uzbek glottal-stop mark, as in *maʼno*). The PDF only mentions U+02BB, but Uzbek Latin uses both.
- **Windows IL2CPP** builds need a Windows machine. From a Mac, build Windows with **Mono**, which is fine for launch.

---

## Summary of changes to CLAUDE.md
All items below were applied to CLAUDE.md on Dec 8, 2026.
1. Watcher range 25 → **260**, close 8 → **60**, add far 180 (B1).
2. Grey-box tree: 20 branches at **2.5–3.5 u** gaps, building the bottom ~60 u only (B2).
3. Grab: add an **upward** cast (B3).
4. Checkpoints: **highest order wins** (B4).
5. Suspicion while still and unfrozen: **30% rate** (B5).
6. Grip-out: no re-grab until grip ≥ 20, plus a safety-net respawn (B6).
7. Frozen is a **flag**, not a state (C1). Add a **Run** input (C6). Add tag **Goal** (C5).
