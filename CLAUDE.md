# Twelve Chimes — Project Brief for Claude Code

## Who you are working with
- Two people take turns on this repository, each with his own Claude Code (since Dec 2026):
  - John (GitHub JOHN-SM1z): developer and repo owner, NON-technical, new to Unity and C#.
  - Abduraim (GitHub rahmonkulov): the game's idea, design and character. He codes too,
    on the same `main`, whenever John is not working.
- The person talking to you is the one working now; call him by his name.
- Always give exact, numbered Unity Editor steps (which menu, which button, which field, which value).
- One feature at a time. After each feature: tell him how to test it in Play mode and what he should see.
- If he pastes an error, find the root cause; never hide errors or disable code to "make it work".

## Taking turns (both Claudes follow these rules)
1. Only one person works at a time. Before starting, he tells the other one in their chat
   ("I'm working now") and says when he stops ("done, pushed").
2. Before any work: pull `main` (GitHub Desktop: Fetch origin, then Pull origin), so you start
   from the newest code. If there are local changes nobody committed, ask before touching them.
3. Commit after every working feature and push right away, so the other person always starts
   from the latest code. Never leave work unpushed at the end of a turn.
4. Mark progress in the plan lists below with the name and date, for example
   "Item 8 done Dec 14, 2026 [Abduraim]", so the next person's Claude knows what changed.
5. Stage1GreyboxBuilder.cs sets up the whole level. Put a new feature's setup in its own Editor
   file and call it with one line from the builder.
6. Never edit Stage1_UnderTree.unity by hand: the builder overwrites it. After pulling, run
   Tools > Twelve Chimes > Build Stage 1 Grey Box, and Tools > Twelve Chimes > Check Branch Reach
   if the level changed.

## The game (short)
3D stealth-climbing game. Momiq, a tiny cotton Qorbobo ornament (1968), must climb the family
New Year tree in a Tashkent flat and touch the star on the 12th chime. He can only move when
no human looks. Freeze = safe, but freezing while HANGING drains grip.
Single-player, PC (Windows/Mac) on Steam first. Full spec: Twelve_Chimes_Spec.pdf (if present).
Spec fixes and exact tuning numbers: SPEC_ADDENDUM.md (read it; it overrides the PDF where they differ).

## Tech stack (fixed)
- Unity 6.3 LTS (6000.3.x), Universal Render Pipeline (URP), C#
- New Input System package (keyboard + mouse + gamepad)
- Cinemachine 3 for camera
- Unity Version Control (or git) — commit after every working feature
- Target: 60 FPS at 1080p on GTX 1060 class

## Project location
- Unity project folder: ~/ARCHA/TwelveChimes (created via Unity Hub, template "Universal 3D")
- All our files go under: Assets/_Project/
  - Art/  Audio/  Prefabs/  Scenes/  Scripts/  Settings/  UI/
  - Scripts/ subfolders: Player/  Watchers/  Core/  UI/  Debug/
- Namespace for all scripts: TwelveChimes (sub: TwelveChimes.Player, .Watchers, .Core, .UI)

## World scale rules (important)
- NEVER build at real 3 cm scale. Room is scaled 60x.
- Momiq = 1.8 units tall (CharacterController height 1.8, radius 0.4).
- Tree ≈ 150 units tall (120 until Phase 5). Branches = capsule colliders along their spine.
- Layers: Climbable (layer 8), Watcher (9), Momiq (10), Obstacle (11).
- Tags: "Branch", "Bauble", "Checkpoint", "Goal" (the star).

## PHASE 1 — Grey-box prototype (DONE Dec 8, 2026; playtest build in TwelveChimes/Builds/)
Goal: is freeze-climbing fun? 5 players test by Jan 31, 2027.
Build ONLY these, in this order:

1. Scripts/Player/MomiqController.cs
   - Unity CharacterController + simple state machine:
     Grounded, Airborne, Hanging, Climbing.
   - Frozen is a FLAG (isFrozen) on top of Grounded, Hanging or Airborne, not its own state,
     so "frozen while hanging" needs no extra state. While frozen: no input movement,
     gravity and grip still apply. Freeze in the air is allowed (he drops like an ornament).
     Freeze is not possible during Climbing (the short climb-up move).
   - Walk 4 u/s, run 6.5 u/s, jump height 2.2, gravity -25.
   - Grab: two SphereCasts on Climbable layer, radius 0.35: forward from hand height (1.4 u),
     distance 0.8, AND upward from head (1.7 u), distance 0.6 (for branches overhead).
     Use the closest hit; ignore FLAT surfaces whose normal faces down at Momiq (dot(normal, up) < -0.5).
     Round branches are exempt (held by their spine; the up cast always hits their underside).
   - Hanging: holds position; can shimmy left/right 1.5 u/s and climb up onto top of branch.
   - Freeze: HOLD Freeze button. No movement while frozen. Visual hint (small tint/scale pulse).
2. Scripts/Player/GripSystem.cs
   - Grip 0–100. Hanging drains 8/s; hanging + frozen drains 12/s.
   - Standing on Branch/Bauble refills 25/s.
   - At 0: release, fall to branch below. Grabbing is blocked until grip >= 20 again
     (stops a fall-grab-fall loop). If nothing is below within 40 u (downward raycast),
     respawn at the checkpoint instead. Event OnGripChanged(float) for UI.
3. Scripts/Player/MomiqInput.cs + Settings/MomiqControls.inputactions
   - Move (WASD / left stick), Look (mouse / right stick), Run (Left Ctrl hold / left stick click),
     Jump (Space / South),
     Grab (E or hold RMB / RT), Freeze (Left Shift hold / LT), Pause (Esc / Start).
4. Scripts/Watchers/Watcher.cs  (Grandma first)
   - Every 0.1 s: in range (260 u, ~4.3 m real) + inside 110° cone + raycast from eyes not blocked
     (Obstacle/Climbable layers block). Distances are at 60x scale: Grandma's chair is ~150 u
     from the trunk, her seated eyes ~69 u high.
   - If visible AND Momiq moving: suspicion += rate (base 35/s, x1.5 when close <60 u,
     x0.75 beyond 180 u, x0.5 in the outer 15° of the cone).
   - If visible AND Momiq still but NOT frozen: 30% of that rate (awake ornaments fidget,
     so only Freeze is truly safe). "Moving" = horizontal speed > 0.2 u/s or any
     jump/grab/climb/shimmy this tick.
   - Frozen or hidden: suspicion -= 20/s.
   - At 100: "caught" -> CheckpointManager respawns Momiq.
   - Gizmos draw cone in Scene view (green=calm, yellow=suspicious, red=caught).
5. Scripts/Watchers/GrandmaBehaviour.cs
   - Loop: Knitting (looks down, 4–9 s random, plays click loop) -> Glance warning
     (clicks stop, 0.6 s) -> Looking at tree (2–5 s) -> back to Knitting.
   - This "tell" is the core learning moment: sound stops = freeze now.
6. Scripts/Core/CheckpointManager.cs + Checkpoint.cs (trigger volumes; each has an `order` int,
   the HIGHEST order touched wins, so falling past an old checkpoint never sends Momiq back).
7. Scripts/Core/GameEvents.cs (simple static C# events: OnCaught, OnCheckpoint, OnGripEmpty).
8. Scripts/UI/GripRingUI.cs + SuspicionUI.cs (simple Canvas: ring around Momiq, eye icon per watcher).
9. Scripts/Debug/DebugOverlay.cs (F1: shows state, grip, suspicion numbers).
10. Scenes/Stage1_UnderTree.unity grey box: floor, armchair + Grandma capsule,
    tree = cylinder trunk (120 u tall) + ~20 capsule branches (radius 0.5) spiralling up with
    VERTICAL GAPS OF 2.5–3.5 u (4.0 max; Momiq's jump + reach is ~4 u). That builds only the
    bottom ~60 u of the tree, which is enough for Phase 1. 2 checkpoints, placeholder star at
    the top of the built section (~60 u).

Stop after Phase 1 and report: what works, what was tested, what is not verified.
Do NOT start art, story, cat, lights, saves, Steam, localization in Phase 1.

## PHASE 2 — Stage 2 "Lower branches" mechanics, still grey box (DONE Dec 9, 2026; preview build in TwelveChimes/Builds/Phase2_2026-12-09/)
John chose to start Phase 2 before the Jan 31 playtest. The playtest still runs on the
Phase 1 build; if it fails the gate (SPEC_ADDENDUM C8), fixing the core comes first.
Still NO art, lights, Steam or localization: art waits for the gate result.
The current tree (bottom ~60 u) holds Stage 1 (floor to gifts) and Stage 2 (lower branches).
Build ONLY these, in this order, one at a time:

1. Scripts/World/BranchBend.cs + Settings/BranchTuning.asset (namespace TwelveChimes.World)
   - A branch tilts down by Momiq's weight × his distance from the trunk (standing or hanging),
     max 4° at the tip, and springs back (damped spring). No physics simulation.
   - Pivot at the trunk end; kinematic Rigidbody so moving colliders stay cheap.
   - Re-run Check Branch Reach after changing the bend numbers.
2. Needle-tip damage zones (addendum C11): a trigger at each branch tip; touching it costs
   30 grip and a small knock-back. Nothing else (no health).
3. Scripts/Watchers/MomBehaviour.cs: Mom walks back and forth between the kitchen door and the
   table (AI Navigation package, NavMesh), glances at the tree on some passes. Her tell is
   footsteps getting louder. Reuses Watcher.cs.
4. Scripts/Core/StageClock.cs: 7 PM → 8 PM when Momiq reaches the first branch checkpoint;
   Stage 2 switches Mom on. Simple HUD clock text.
5. Scripts/Core/SaveSystem.cs: JSON autosave (persistentDataPath) of stage + best checkpoint,
   loaded on start. Steam Cloud later.
6. Kosmonavt, the first talking ornament: trigger zone + subtitle lines (SubtitleUI) with a
   short sound blip, no voice acting.
7. Mosh the cat, first pass: sleeps on the armchair during Stage 2 and wakes at the end of it
   (placeholder capsule, no chase yet; full cat AI is Phase 3).

After each item: tell John how to test it in Play mode and what he should see, then commit.

## PHASE 3 — Stage 3 "Glass belt" (9 PM) and the real cat, still grey box (APPROVED Dec 10, 2026)
STATUS: approved by John on Dec 10, 2026. Later that day John chose to build Phase 3 now,
before the Jan 31 gate (SPEC_ADDENDUM C8), as he did with Phase 2. The playtest still runs on the
Phase 1 build; if it fails the gate, fixing the Phase 1 core comes first.
Progress: item 0 partly done (Claude's own scripted check: Kosmonavt subtitle fix, Mom's looks
2.5–4 s; John's own Phase 2 notes still to come). Item 1 done Dec 10, 2026. Item 2 done Dec 10, 2026:
one glass bauble (on a side branch "BaubleHanger") bridges a deliberate 6.2 u gap from Branch_22 to
Branch_23, the one planned exception to the gap rule; Check Branch Reach proves it needs a swing.
Item 3 done Dec 10, 2026: hold Q / LB next to a glass bauble for a round reflection (top right) of the
room behind Momiq. BaubleTuning "Mirror Enabled" switches it off if plan A cuts it.
Item 4 done Dec 10, 2026: at 9 PM the doorbell rings and one guest (GuestBehaviour + GuestTuning) walks in
and sits at the table's tree end; tell = table chatter goes quiet 0.6 s before she looks. The other guests'
kitchen voices are not built yet. Mom from 9 PM: kitchen breaks 2–4 s, carries a dish, and on her 2nd table
visit reads a phone message for 6 s, head down (the story beat; no smile or text shown yet in grey box).
Item 5 done Dec 10, 2026: Laylo (KidBehaviour + KidTuning, own KidWatcherTuning: close 80 u, x2.5) runs a
loop round the tree and the table at 150 u/s from 9 PM; tell = running feet louder near the tree, then a
giggle 0.4 s before a 0.5–1 s glance from ~45–55 u. StageClock stages can now switch on several people.
Item 6 done Dec 10, 2026: Mosh (CatBehaviour + CatTuning) wakes at 9 PM and wanders 9 spots (armrest, floor,
the big gift); hears a moving Momiq within 60 u, sees him even FROZEN within 40 u (trunk/furniture block sight);
curious -> stalking (crouched, tail flicks) -> 0.6 s wiggle -> pounce, reaching up to 30 u (Branch_00-05).
A hit swats Momiq across the branch (MomiqController.Swat, GameEvents.OnCatSwat) to fall to the branch below.
Out of reach he loses interest after 3 s and ignores a high Momiq for 8 s. No colliders on Mosh; he walks through the gifts.
Item 7 done Dec 10, 2026: 3 candy ornaments (CandyOrnament + CandyTuning; Branch_02, Branch_05, Branch_21) pulse
when Momiq is in reach; Grab while standing (not frozen) knocks one down. Its crash (GameEvents.OnLoudNoise) sends
Mosh running to play with it for 6 s, and StartleReaction (+ StartleTuning) makes every person stop and stare at the
tree 0.35 s later for 2.5 s (Watcher.Startled). Knocked candies are not saved yet (back after a reload).
Item 8 done: Yaltiroq hangs under Branch_24, two branches above the takeoff for the bauble gap.
Walking past the middle of the branch starts his subtitles and blip. SaveSystem v2 records completed
dialogue for both ornaments and loads v1 checkpoints with an empty dialogue history. A respawn during
dialogue still lets the player hear it on a later visit.
Phase 3 preview 0.3.0 is available. See [the preview report](Playtest/PHASE3_PREVIEW.md) for the build commands, verified interactions and remaining play and performance checks.
Still NO art, lights, Steam, menus or localization. The launch-scope choice (SPEC_ADDENDUM C10,
plan A or B) is due after the gate; items marked [DECISION] depend on it.
From the PDF: 9 PM, guests arrive; new mechanic = swinging baubles (+ mirror view);
watching = family, guests, running kids; story beat = Mom's secret phone message.
Build ONLY these, in this order, one at a time:

0. First, Phase 2 feedback: John plays Builds/Phase2_2026-12-09 and lists what felt wrong
   (Mom's tell, Kosmonavt's length, needle tips, bending). Fix those before item 1.
1. Extend the tree for Stage 3 (builder): branches from the current top (~66 u) up to ~90 u,
   same gap rules (2.5–3.5 u, 4.0 max), needle tips on all, Check Branch Reach passes.
   New checkpoint at the start of the section (starts 9 PM) + one in the middle. StageClock gets
   "Glass belt", hour 21. The placeholder star moves to the new top. Mosh then wakes at 9 PM
   (CatTuning Wake At Stage 2, Wake On Goal off).
2. Scripts/World/BaubleSwing.cs + Settings/BaubleTuning.asset: big glass baubles (radius 2 u)
   hang on 2–4 u strings between branches. Grab the cap to hang; the bauble swings as a damped
   pendulum (no physics simulation), max 35°. Shimmy keys pump the swing, Jump lets go and keeps
   the swing's speed, so a swing reaches gaps a jump cannot. Hanging on a bauble drains grip like a
   branch. Baubles block human sight (cover). Check Branch Reach learns bauble routes.
3. Mirror view [DECISION: plan A cuts it]: holding a button while next to a glass bauble shows a
   small reflected view of the room behind Momiq (render texture, low resolution, only while held).
4. Guests: the doorbell at 9 PM, 1 guest walks in and sits at the table (NavMesh, reuses Watcher.cs).
   Plan A: only 1 guest is seen, the others are voices from the kitchen. Tell: the table chatter
   goes quiet 0.6 s before the guest turns to look at the tree (like Grandma's clicks).
   Mom's 9 PM routine: carries dishes more often, and once stops at the table to read her phone
   and smile (the story beat; a safe window, she looks down).
5. Running kid (Laylo or a guest's child): runs loops around the tree and the table, fast
   (~150 u/s), eyes at ~69 u, short glances (0.5–1 s) from close range. Tell: running feet get
   closer, then a giggle 0.4 s before a glance. Own WatcherTuning asset (closer = faster suspicion).
6. Mosh, real cat AI (Scripts/Watchers/CatBehaviour.cs grows into a state machine):
   Awake -> Wandering (floor, gifts, armchair) -> Curious (heard Momiq move nearby) -> Stalking
   (crouched, slow) -> Pounce. Unlike humans he sees a FROZEN Momiq within ~40 u. A pounce swats
   Momiq off his branch (a fall to the branch below, not a catch). In Phase 3 he reaches only up to
   ~30 u from the floor; climbing the tree is the Stage 5 chase. Tell: tail flicks, then a wiggle
   before the pounce.
7. Candy distraction: candy ornaments Momiq can knock down (Grab next to one). Mosh runs to where
   it lands, but the noise makes every human in the room look at the tree at once.
8. Yaltiroq, the second talking ornament (a shiny new plastic ball who thinks the star legend is a
   fairy tale), hanging in the glass belt. Reuses TalkingOrnament. SaveSystem v2 also remembers
   which ornaments were heard, so they don't repeat after a reload.

After each item: tell John how to test it in Play mode and what he should see, then commit.
At the end of Phase 3: profile with 5 watchers (target 60 FPS at 1080p on GTX 1060 class),
make a Phase 3 preview build (Tools > Twelve Chimes > Build ... Preview), and report what works,
what was tested, and what is not verified.
Not in Phase 3: memory ornaments, the 10 PM lights, menus and assist options, story scenes,
the cat chase up the tree, splitting the scene into Room + per-stage scenes.

## PHASE 4 — Stage 4 "The lights" (10 PM), still grey box (APPROVED Dec 22, 2026)
STATUS: approved by John on Dec 22, 2026.
Progress: item 0 is open (John's Phase 3 play notes; he chose to build item 1 before them, fix his notes before item 2).
Item 1 done Dec 22, 2026: Branch_28-34 (7 u long, top 111.8 u), CP6 on Branch_28 starts 10 PM, CP7 on Branch_31, star on
Branch_34. Sight measured from each person's looking spot: on average 96% (Grandma), 100% (Mom), 90% (guest) and 70% (Laylo)
of Momiq's body is in view on the new branches, so there is almost no cover up here: the dark has to do that job.
Item 2 done Dec 22, 2026: the garland (Garland, GarlandBulb, GarlandTuning), Steady mode, switched on by the StageClock at 10 PM;
the lamp, the soft light and the sky dim. Two numbers differ from the first plan, because branches are only 2.8 u apart and a 4 u glow
left no dark spot anywhere: glow is 2 u, and there are 2 bulbs per branch (14 in all), one near the trunk and one far out on opposite
strings, swapped on every next branch. About half of each branch is dark whichever string is lit (Tools > Twelve Chimes > Check Garland
Light). Measured: suspicion 45-46/s lit, 15-17/s dark, 0 frozen.
Item 3 done Dec 22, 2026: heat. Within 1.2 u of a hot bulb grip falls 20/s and never refills (1.5 u left under 1 u of cool branch and put
both checkpoints in the heat). Measured: 5 s from full to 0 standing, 32/s hanging frozen. At 0 he hops along the branch to its cool middle
(GameEvents.OnHeatHop, "Too hot!" message) and can't grab until grip is 20 again. The grip ring trembles in the heat. Check Branch Reach now
also tests heat with every bulb hot at once: 1.7 u of each branch stay cool, no checkpoint is in heat. Rerun it after changing Heat Radius.
Item 4 done Dec 22, 2026: the four modes (GarlandMode in Garland.cs, numbers in GarlandTuning, F7 steps through them while F1 is open).
Share of time a spot is dark: steady and blink 46%, chase 78%, fade 49% (all dark, then all lit). No bulb can switch twice within 0.5 s
(built into Garland.SafeTarget, not a tuning number), even when F7 is hammered. 10 PM starts in Steady; nothing changes the mode by itself
until item 5, which should call Garland.NextMode.
Item 5 done Dec 22, 2026: the button box (GarlandButton) stands on the floor 24 u from the trunk, away from the gifts. From 10 PM Laylo breaks off
her loop so that the click comes every 12-20 s (KidTuning): feet stop, 0.6 s later the click, blackout 0.6 s (GarlandTuning), next mode
(Steady > Blink > Chase > Fade). The blackout counts from the last bulb to go out: one that had just lit stays on up to 0.5 s (flash
safety). She doesn't glance for 2 s after a click; her next glance usually comes about 6 s after it, one lap later. For item 6: when
Laylo leaves, call Garland.SwitchMode every 10 s (GarlandButton.Press adds the click).
Item 6 done Dec 22, 2026: the phone call (StoryCall + StoryCallTuning; lines in Settings/Dialogue/PhoneCall and YaltiroqLegend, a new
StoryDialogue asset type with a speaker per line). 2 s after checkpoint 7 the phone rings until Mom answers at the table (a look already begun
is finished first; no new look starts), head down for the ~16 s call. Then Laylo runs to the kitchen (1.7 s) and her Watcher switches off, the
garland goes automatic (GarlandButton.Automatic, every 10 s, GarlandTuning Auto Switch Gap), and Yaltiroq calls up. A respawn restarts the part he was hearing.
The two parts are saved separately in SaveSystem's heardOrnaments list (still v2), so item 7 can add v3 for memory ornaments.
Item 7 done Dec 22, 2026: the 1968 memory (MemoryOrnament, MemoryCardUI, MemoryTuning; story in Settings/Dialogue/Memory1968, asset type MemoryStory).
A glowing pine cone on a dead-end side branch "MemoryBranch_1968", reached from Branch_09 (checkpoint 3) near the trunk. Touching it pauses the game
(time and sound) for ~18 s; Jump skips after 1 s; nobody's suspicion rises for 1 s afterwards. It counts as found when the card closes.
SaveSystem is v3 (foundMemories); v1 and v2 saves still load. Check Branch Reach also tests that each memory's side branch can be reached.
Phase 4 preview 0.4.0 made Dec 22, 2026 (Mac and Windows). See [the preview report](Playtest/PHASE4_PREVIEW.md) for what was tested and what is not verified.
Measured on an M1 at 1080p, 10 PM, everyone active: 59 FPS on average, slowest 1% 58. The playtest summary file now lists the frame rate per hour (FrameRateLog).
Still open in Phase 4: John's play notes (item 0) and the GTX 1060 check. Phase 5 is approved, see below.
The Jan 31 playtest still runs on the Phase 1 build; if it fails the gate (SPEC_ADDENDUM C8), fixing
the Phase 1 core comes first. Still NO final art, Steam, menus or localization.

### What the spec PDF asks for at 10 PM
- New mechanic: lit bulbs burn and expose you, dark ones hide you. A kid keeps changing the light mode.
- Garland modes: steady, blink, chase, fade.
- Watching: everyone.
- Story: Momiq overhears a call. Dad's flight is cancelled because of snow. Laylo cries in the kitchen,
  and Yaltiroq says the legend is a lie. Momiq keeps climbing.

### The idea in one line
Until now Momiq asks "is anyone looking?". At 10 PM he also asks "is this a good place to stop?",
because a frozen Momiq next to a hot bulb slowly loses his grip.

### The rules (starting numbers, all in Settings/GarlandTuning.asset)

| Rule | Number | Why |
|---|---|---|
| Glow: Momiq within 2 u of a lit bulb | suspicion x1.5 | caught in about 1.9 s at mid-range, instead of 2.9 s |
| Dark: no lit bulb within 2 u | suspicion x0.5 | about 5.7 s, so the dark is worth waiting for |
| Heat: within 1.2 u of a lit bulb | grip falls 20/s, no refill | 5 s from full grip: just enough for the longest look (5 s) |
| Hanging and frozen in the heat | 20 + 12 = 32/s | about 3 s: a bad place to be caught out |
| Grip reaches 0 while standing in the heat | small hop away from the bulb | the same knock-back as the needle tips |
| Warm-up after a bulb lights | 0.4 s before it is hot | time to react |

- Freeze stays completely safe from people, even in full light. The light only punishes moving.
- Glow and dark count only in the Stage 4 section. Stages 1–3 keep their balance.
- There is still no health. Heat costs grip and nothing else.
- Hot must not be shown by colour alone: a lit bulb also swells slightly and hums.
- Flash safety: no bulb switches more than 2 times per second, in any mode.

### Build ONLY these, in this order, one at a time

0. **Phase 3 feedback first.** John plays one full climb of Builds/Phase3_2026-12-11 and lists what felt
   wrong (swing release, mirror, Laylo, the cat). Fix those before item 1. The GTX 1060 check on the
   Windows build can happen in parallel.

1. **Extend the tree (builder).** 7 branches, Branch_28 to Branch_34, from the current top (~92 u) to
   ~112 u. Same gap rule (2.8 u). These branches are at least 7 u long: the current formula would shrink
   them to about 4 u, too short for a hot spot and a cool spot on the same branch. Needle tips on all.
   New checkpoints: order 6 on Branch_28 (starts 10 PM) and order 7 on Branch_31. StageClock gets
   "The lights", hour 22. The star moves to the new top. Check Branch Reach must pass.
   *Test:* F2 to checkpoint 6. The clock shows 10:00 PM and you can climb to the star.

2. **The garland.** Scripts/World/Garland.cs, GarlandBulb.cs, GarlandTuning.cs + Settings/GarlandTuning.asset.
   2 bulbs per branch (14 in all), on two strings, A and B, that alternate. Bulbs follow their branch when
   it bends. They have no colliders, so they never block sight or climbing. At 10 PM the ceiling lamp goes
   off (the main light dims), so the garland is what lights the tree. Real lights only on the 6 bulbs
   nearest to Momiq, no shadows; the others only look bright. Steady mode only: A lit, B dark.
   Watcher.cs multiplies by the light at Momiq; F1 shows LIT / DARK.
   *Test:* suspicion climbs about three times faster beside a lit bulb than in the dark.

3. **Heat.** GripSystem gets a heat drain. The grip ring trembles in the heat.
   Every branch keeps at least 1 u that no bulb can ever heat, and no checkpoint sits in heat. Check Branch
   Reach learns to test both, so a rebuild cannot create an impossible branch.
   *Test:* freeze beside a lit bulb: grip falls from full to 0 in 5 s, then Momiq hops away.
   Freeze beside a dark one: grip refills.

4. **The four modes.**
   - Steady: A lit, B dark.
   - Blink: A and B swap every 2.5 s.
   - Chase: a lit group of 3 bulbs runs up the garland, one step every 0.8 s.
   - Fade: all bulbs brighten and dim together over 6 s, hot only in the bright half.

   *Test:* a cheat key (Editor and preview builds) steps through the modes. Each needs a different rhythm.

5. **Laylo and the button.** The garland's button box sits on the floor by the tree. Every 12–20 s Laylo
   breaks off her loop, runs to it and presses it. Tell: her feet stop, then a loud click, and the whole
   garland goes dark for 0.6 s before the new mode starts. That blackout is a short gift: everything is
   dark and cool. She still glances at the tree as she does now.
   *Test:* hear the click, see the blackout, then a new mode.

6. **The phone call.** Scripts/Core/StoryCall.cs, started by checkpoint 7. Mom's phone rings and she
   answers at the table, head down (she is not watching). Dad's muffled lines are subtitles only. The
   flight is cancelled. Laylo runs to the kitchen and stays there. Then Yaltiroq calls up from Branch_24
   that the legend is a lie. Being caught interrupts the call, as with the ornaments. SaveSystem remembers
   that it was heard, and after a reload Laylo is still in the kitchen.
   With nobody at the button the garland switches to automatic: a new mode every 10 s, same click and
   blackout. So the end of the stage has one watcher fewer but faster lights.
   *Test:* reach checkpoint 7 and hear the whole call. Laylo leaves and the lights start changing by themselves.

7. **The first memory ornament (1968).** One ornament on a small detour. Touching it shows a grey
   card with the year and subtitles for about 20 s, while the game pauses. SaveSystem v3 remembers the ones
   found. One only, to prove the system before writing the others.

After each item: tell John how to test it in Play mode and what he should see, then commit.
At the end: profile at 10 PM with everyone active and all bulbs lit (target 60 FPS at 1080p on GTX 1060
class), make a Phase 4 preview build (0.4.0), and report what works, what was tested, and what is not verified.

**Not in Phase 4:** the 11 PM stage, dancing, the cat chase up the tree, Soat (the clock ornament; he fits the
countdown at 11 PM), the finale, final art and lighting, real sounds, menus, assist options, Steam,
localization, splitting the scene. Also not included: the fall-memory replay and character customization.

### Decided by John, Dec 22, 2026
1. Laylo presses the garland's button until the phone call; after it the lights change by themselves. No guest's child.
2. One memory ornament (1968) is in Phase 4, as the last item, and is the first thing to drop if time runs short.
3. The trunk grows from 120 u to 150 u (a 2.5 m tree in a 2.67 m room) before Phase 5. After Phase 4 only ~8 u of the
   120 u trunk would be left for the 11 PM stage and the finale. Phase 4 itself fits the current trunk.

### Risks
- **Too much at once.** Four people, heat and changing lights may be tiring. Item 2 can be judged alone: if light
  and dark are not fun in steady mode, stop there and retune before adding the modes.
- **Laylo in the light.** Close up she would catch a moving, lit Momiq in about 0.7 s (1.0 s now). Her 0.4 s giggle is
  the only warning, so the x1.5 may need to be lower for her.
- **Seeing from below.** At 92–112 u people look steeply up, and branches may hide Momiq from them. Item 1 measures
  how often each person can really see him.
- **The Jan 31 gate still comes first.** It tests the Phase 1 build. If freezing is not fun, fixing that beats Phase 4.

## PHASE 5 — Stage 5 "The top" (11 PM), still grey box (APPROVED Dec 22, 2026)

STATUS: approved by John on Dec 22, 2026.
Progress: item 0 is open (John's Phase 4 play notes; he chose to build items 1-7 before them).
Item 1 done Dec 22, 2026: trunk 150 u, Branch_35-41 (7 u long, top 131.4 u), CP8 on Branch_35 (11:00 PM), CP9 on Branch_37 (11:30 PM),
CP10 on Branch_41 (11:55 PM), star on Branch_41. The three times are three StageClock stages (stage index 4, 5, 6), so test for "11 PM or
later" with >= 4. The garland now has 28 bulbs; in Chase a new lit group follows every 14 bulbs (GarlandTuning Chase Repeat), which keeps
10 PM exactly as it was. Sight measured from each person's looking spot: Grandma sees 88% of Momiq's body on the new branches, Mom 55%, the guest
61%: the trunk hides Branch_35-36 from the guest and Branch_37-38 from Mom. From the planned dance floor it is 80%. The fastest scripted climb is
about 1.6 s per branch. For item 3: a fast player can reach 11 PM while Mom is still on the phone, so the dance must wait for the call to end.
Item 2 done Dec 22, 2026: the song (DanceMusic, the beat) and the tree shake (TreeShake), numbers in Settings/DanceTuning, both on the object
"Dance", which the StageClock switches on at 11 PM. The song waits until the phone call and Yaltiroq's words are over (StoryCall.Finished),
then 2 s. Branches tremble a little more with each clap; after the stomp they bounce for as long as the 1.2 s cover lasts, and the eye icons
close. In the shake a moving Momiq's suspicion neither rises nor falls; frozen, it falls as always. Measured with Grandma staring nonstop: six
jumps on six stomps, no suspicion added, 0.8 s from the stomp to frozen on the next branch. The automatic garland switches on every 2nd stomp
(GarlandButton.SwitchOnBeat). Dancers use DanceMusic.Clapped, Stomped and TimeToStomp.
Item 3 done Dec 22, 2026: the dancers (Dancer on Mom, Laylo and the guest; DanceRing on "Dance"; numbers in DanceTuning, Grandma's claps in
GrandmaTuning). When the song starts the guest gets up, Mom fetches Laylo, and they form the ring about 7 s later; until then there is only the drum.
Claps and stomps belong to the dancers: a stomp only comes after all three claps, and none come while a crash has them staring. From the shout to the
end of the look the ring stands still and the looker keeps one arm up; the shouts differ in pitch (guest low, Mom middle, Laylo high and double). The
drum is quieter during every warning and look. Grandma claps twice per beat and watches the dancers, so from 11 PM she only sees during her look.
People's routines end through IRoutine.TryStop (a look is finished first). A save with the call heard loads straight into the dance. Measured over
170 s: someone looks 51% of the time, 37% without the shake's cover; from the ring Mom and the guest see 82% of Momiq, Laylo 70%; nobody gets
within Laylo's 80 u close range. For items 5 and 6: GameEvents.RaiseLoudNoise already stops the dance for about 3.5 s and can cost one stomp.
Item 4 done Dec 22, 2026: Kosmonavt's secret (object "Kosmonavt_1979" under Branch_36, lines in Settings/Dialogue/Kosmonavt1979, about 26 s, save ID
kosmonavt_1979). He is already switched on at 10 PM (and the one on Branch_00 off), because at 11 PM Momiq stands right below and would see him pop in.
TalkingOrnament got three optional fields: wait for the phone call, tell again after a catch wherever Momiq is, and "moved from". The zone covers
all of Branch_36 and checkpoint 9. For item 5: a fast player can still be listening when the chase starts at checkpoint 9.
Item 5 done Dec 22, 2026: the chase (CatChase on Mosh, numbers in Settings/CatChaseTuning; CatBehaviour lends him out in the state Climbing and gets
him back with JumpDown). He starts 1 s after checkpoint 9, but waits while Kosmonavt still has something to tell (also during the phone call) unless
Momiq climbs on. He climbs on the side the spiral leaves free, 60 degrees round from Momiq's branch, so he never clips a branch or blocks the camera.
The normal camera never shows him, so there is a meter on the right edge (ChaseUI): a cat's face climbing to a white dot, a mark where he leaps, and it
shakes in the wiggle. Claws get louder as he gets closer; a growl comes with the wiggle. A swat throws Momiq in an arc onto the next branch down (a
fixed push sent him down several). Measured: standing still, swatted 22-23 s after Mosh starts climbing, again 17 s later; one branch per stomp keeps
him 16-18 u behind, with no suspicion while everyone watches. Climbing on in the wiggle makes him miss; a stomp in the wiggle makes him cling and start
over.
Item 6 done Dec 22, 2026: getting rid of Mosh, all in CatChase (numbers under "Getting rid of him" in CatChaseTuning). Any crash during the chase sends him
down to play for 15 s, then he runs up again to 16 u below Momiq. Candy_03 hangs on Branch_39: in reach from 3.7 u out, needles from 4.6 u, and the far
bulb heats that spot, so step out on a stomp, knock it, step back to the middle and freeze (measured: 1.2 s, nobody suspicious). A catch starts the
chase over and hangs this candy up again. All candies now hang on the side away from the branch below (Candy_02 also further out), because Grab knocks a
candy before it climbs, and from the branch below it was knocked by accident. At checkpoint 10, 0.5 s later, Mom shouts "Mosh, get down!"
(Settings/Dialogue/MoshGetDown, GameEvents.OnEveryoneLooks), 0.8 s after that everyone looks for 3 s, and he jumps off. Moving then: caught in about 2 s.
If he is still busy with the candy at checkpoint 10, there is no shout.
Item 7 done Dec 22, 2026: Soat (object "Soat", lines in Settings/Dialogue/Soat, about 17 s, save ID soat), a small two-sided clock on a trunk twig above
Branch_41, hands at five to twelve. He hangs there all evening and talks once, from checkpoint 10. TalkingOrnament has a new optional field Wait For Chase: he
stays quiet until CatChase.Finished (checkpoint 10 reached, Mosh off the tree, nobody staring, Kosmonavt has told everything), and also until the phone call
is over, because the subtitle line has no queue. Measured: first words about 6 s after checkpoint 10. A catch makes him start again; once heard he is silent.
He has no colliders and the camera doesn't avoid him: with the camera tilted steeply down and turned one way he can still cover Momiq. The star's message now says that
the preview ends here, because Momiq usually touches the star before Soat says it only listens on the last chime. For the finale: remove that message.
Phase 5 preview 0.5.0 made Dec 22, 2026 (Mac and Windows). See [the preview report](Playtest/PHASE5_PREVIEW.md) for what was tested and what is not verified.
Measured in the finished app on an M1 at 1080p with Momiq standing still: 59 FPS on average, slowest 1% 56, at 11:30 PM (everyone dancing, Mosh climbing) and at 11:55 PM.
After jumping ahead with F2 the skipped stories play first, so Mosh and Soat only come about a minute later.
Still open in Phase 5: John's play notes (item 0) and the GTX 1060 check. The midnight finale (the twelve chimes, touching the star, the ending) has no approved plan yet.
Momiq's model, Dec 22, 2026 (John sent the files, so he is the one piece of real art before the gate; everything else stays grey box, and the Phase 1
playtest build is unchanged): MomiqAnimator + MomiqHands (added to the model when the game starts), numbers in Settings/MomiqAnimationTuning, import settings
in MomiqModelSetup. It only shows what MomiqController does and never moves him, so speeds, reach and who sees him are the same. All clips play in place
(Apply Root Motion off). Freeze stops the pose, also mid-stride or in the air. The Jump clip starts after its crouch; Big Jump (a somersault) plays only when he
leaps off a glass bauble; the climb uses the pull-up and the standing up from Freehang Climb, because the game's climb takes 0.45 s. His arms are 0.5 u long, so while hanging
he is drawn 0.2 u higher, and on a bauble he is drawn leaning over the glass, up to about 0.7 u from where the game has him.
The raw Mixamo files (.fbx, .png) are git-ignored, because the repo is public. They must be in Art/Characters/Momiq BEFORE Unity opens the project; without
them he is the grey capsule, and the scene, prefab and .meta files must not be committed. See Art/Characters/README.md. The Scene view always shows the capsule: the model appears in Play mode.
Speed is the same as in preview 0.5.0: 59 FPS on average, slowest 1% 56, at 11:30 PM on the M1 at 1080p (Momiq standing still).
Preview 0.5.1 made Dec 23, 2026 (Mac and Windows) is the first build with him. See [the preview report](Playtest/PHASE5_PREVIEW.md).
The Jan 31 playtest still runs on the Phase 1 build; if it fails the gate (SPEC_ADDENDUM C8), fixing the
Phase 1 core comes first. Still NO final art, Steam, menus or localization.

### What the spec PDF asks for at 11 PM
- Everything at once.
- Dancing shakes the tree.
- The cat chases Momiq.
- Watching: everyone, and the cat.
- Story: Kosmonavt confesses that he made this climb once, in 1979, for young Zulfiya's wish.

### The idea in one line
The family dances, and every big stomp shakes the whole tree. While it shakes, every ornament moves, so nobody
notices Momiq. **Freeze until the stomp, then climb with it.** Later Mosh climbs up from below, so waiting is no
longer safe either.

The PDF only says that dancing shakes the tree. John approved using the shake as cover too (decision 1 below).

### The rules (starting numbers, in new Settings assets)

| Rule | Number | Why |
|---|---|---|
| The song | a stomp every 5 s | slow enough to plan the next jump |
| Warning | 3 claps in the 1.9 s before the stomp | heard, and also seen: the dancers raise their arms |
| Tree shakes | 1.2 s | about one jump onto the next branch |
| Moving during the shake | people's suspicion does not rise | everything on the tree is moving |
| Hanging when the stomp hits | -15 grip | a full grip lasts 9-10 s instead of 12.5 s |
| Standing when the stomp hits | nothing, the branch only bounces | standing stays the safe choice |
| Garland changes mode | on every 2nd stomp (10 s, as now) | one rhythm to learn instead of two |
| Mosh climbs | 0.6 u/s, but he clings on while the tree shakes | on average 0.46 u/s |
| Mosh starts | 16 u below checkpoint 9 | standing still there, Momiq is hit after about 22 s |
| Mosh swats | when Momiq is within 6 u above him | same 0.6 s wiggle warning as now |
| After a swat | Momiq falls one branch, Mosh slips 10 u | one mistake is not the end |

- Freeze stays completely safe from people. It does not stop Mosh.
- Someone is looking about 47% of the time. With the shake as cover, moving is risky about 36% of the time.
- A swat is still a fall, not a catch. Only people send Momiq back to a checkpoint.
- The chase allows about 46 s for 4 branches. One branch per stomp takes 20 s, so there is room for mistakes.
  This is arithmetic only: the saved play logs hold no long climb by hand, so it needs tuning after John plays.

### Build ONLY these, in this order, one at a time

0. **Phase 4 feedback first.** John plays one full climb of preview 0.4.0 and lists what felt wrong. Fix those
   before item 1. The GTX 1060 check on the Windows build can happen in parallel.

1. **Extend the tree (builder).** The trunk grows from 120 to 150 u (already decided). 7 branches, Branch_35 to
   Branch_41, from ~112 u to ~131 u: same 2.8 u gap, 7 u long, needle tips, garland bulbs. New checkpoints:
   order 8 on Branch_35 (11:00 PM, "The top"), order 9 on Branch_37 (11:30 PM), order 10 on Branch_41 (11:55 PM).
   The star moves to Branch_41 for now. That leaves room for 6 more branches (to ~148 u) for the midnight finale.
   Measure how well each person sees the new branches. All level checks must pass.
   *Test:* F2 to checkpoint 8. The clock shows 11:00 PM and you can climb to the star.

2. **The song and the shake.** Scripts/World/DanceMusic.cs (the beat) and TreeShake.cs, + Settings/DanceTuning.asset.
   A placeholder drum starts at 11 PM: 3 claps, then the stomp. Branches bounce, hanging costs grip, and people's
   suspicion holds still during the shake. The garland follows the beat. Nobody dances yet.
   *Test:* move only on the stomps while Grandma looks: no suspicion. Hang through one: grip drops by 15.

3. **The dancers.** Scripts/Watchers/Dancer.cs. At 11 PM Mom puts down her phone, fetches Laylo from the kitchen, and
   they dance with the guest in a ring on the free floor east of the tree (65-115 u from the trunk). Every 4-8 s
   one of them turns to the tree for 1.5-2.5 s. Tell: a shout ("Hey!") 0.6 s before. Grandma stays in the armchair and
   claps with the song instead of knitting; when her claps stop, she looks.
   *Test:* you can tell from the sound alone who is about to look.

4. **Kosmonavt's secret.** He now hangs under Branch_36: Grandma hung him there at 11 PM (about 1.9 m up, within her
   reach). He tells Momiq about 1979: Zulfiya's wish, her husband coming home, the fall, the cracked helmet. About 25 s of
   subtitles, saved once heard, interrupted by a catch like the others. Mosh does not start until checkpoint 9.
   *Test:* reach Branch_36 and hear all of it. After a reload it does not repeat.

5. **The chase.** Mosh gets a tree-climbing mode. When Momiq reaches checkpoint 9, claws scratch up the trunk and
   Mosh appears 16 u below, then follows the numbers above. A catch by a person puts both back at the start of
   the chase.
   *Test:* stand still at checkpoint 9: he reaches you after about 22 s. Climb on the stomps: you stay ahead.

6. **Getting rid of Mosh.** One candy on Branch_39: knocking it down sends Mosh after it for 15 s, but everyone looks at
   the tree, as in Phase 3. The chase ends at checkpoint 10: Mom shouts "Mosh, get down!", everyone looks for 3 s, and
   he jumps off. The last test of the stage is to freeze at the right moment.
   *Test:* finish the chase once with the candy and once without.

7. **Soat, the clock ornament.** He hangs by checkpoint 10 and has been stuck at five minutes to midnight for
   years. At 11:55 PM he is right at last. Short, funny lines that lead into the finale. First thing to drop if
   time runs short.
   *Test:* reach checkpoint 10. The clock shows 11:55 PM and Soat talks.

After each item: tell John how to test it in Play mode and what he should see, then commit.
At the end: profile at 11 PM with everyone dancing and Mosh climbing (target 60 FPS at 1080p on GTX 1060 class), make
a Phase 5 preview build (0.5.0), and report what works, what was tested, and what is not verified.

**Not in Phase 5:** the twelve chimes, touching the star, the ending, more memory ornaments, a second swing gap,
new guests, real music and dance animation, final art, menus, assist options, Steam, localization.

### Decided by John, Dec 22, 2026
1. The shake is danger and cover: hanging costs grip, but moving is not noticed while the tree shakes.
2. Mom, the guest and Laylo dance. No new guests.
3. Grandma hangs Kosmonavt near the top at 11 PM. It hints that she remembers 1979 and sets up her last line,
   "Just like 1979."

### Risks
- **Too much at once.** Light, heat, people, stomps and a cat. Items 2 and 3 can be judged alone: if moving on the stomps
  is not fun, stop there and retune before adding the chase.
- **Hearing the tells through the music.** Claps, shouts and claws compete with the drum. The music must get quieter
  before a look, and every tell also needs something to see.
- **Mosh is huge.** He is 26 u long and the branches are 2.8 u apart. He may block the camera or look odd on the
  trunk. Item 5 checks this first, before tuning.
- **The shake may feel bad.** Only the branches move, never the camera, so nobody gets motion sick.
- **Nobody has tested the climb by hand.** Phase 5 would stand on three untested phases. That is why item 0 matters.

## PHASE 6 — The midnight finale (11:59 PM), still grey box (STARTED Dec 23, 2026 [John])

STATUS: on Dec 23, 2026 John asked Claude to build what is left and to move on to the next item without asking.
So the choices below were made by Claude from the spec; John or Abduraim can change any of them.
The Jan 31 playtest still runs on the Phase 1 build; if it fails the gate (SPEC_ADDENDUM C8), fixing the
Phase 1 core comes first. Still NO final art, Steam or localization.
Progress:
Item 1 done Dec 23, 2026 [John]: Branch_42-47 (7 u long, top 148.2 u, needle tips, no bulbs), checkpoint 11 "CP11_Midnight" at the same place as checkpoint 10 (its box is off:
only the finale, F2 or a save reaches it), StageClock stage "Twelve chimes" 11:59 PM (stage index 7). The star is a mesh (Art/Meshes/TreeStar) at 153 u: out of reach standing on
Branch_47, in reach with one jump. All 47 jumps are reachable. The setup of this phase is in Stage1GreyboxBuilder.Finale.cs (the builder class is now partial).
Item 2 done Dec 23, 2026 [John]: the TV (World/Television) on the east wall at (146, 62, -80). The conductor is Core/Finale + Settings/FinaleTuning: it starts 1 s after Soat has
finished, or when Momiq climbs on above Branch_41 (Soat is then quiet). The song stops, the garland stays in Steady, Mom calls, the dancers walk to the TV, Grandma turns her head
from her chair. From then on Watcher.EveryoneAtTheTv is true: nobody sees anything, crashes startle nobody, and the eye icons are gone.
Item 3 done Dec 23, 2026 [John]: the chimes (placeholder bell), ChimesUI (11 dots and a star, each fills up until it strikes), StarGlow (brighter with every chime), the
ornaments counting along (Settings/Dialogue/TwelveChimes: one line per chime, empty = silence). Goal only answers in the 4.5 s after the 12th; earlier it says "Not yet". Missed:
Soat takes the blame and the chimes start again from checkpoint 11. F8 strikes the next chime (while F1 is open).
Item 4 done Dec 23, 2026 [John]: a second CatChase on Mosh with Settings/FinaleCatTuning. It has no Ends At, so only the star ends it. New in CatChaseTuning: Slip After Miss and Jump
Escapes (0 and off for 11:30 PM, which plays exactly as before: swatted after 22.4 s standing still). Measured: standing still he is swatted about every 9 s, one branch each time, 5 times before
the last chime. A fast climber reaches the top in 5 s, then has to dodge three leaps by jumping before the star listens.

Item 5 done Dec 23, 2026 [John]: the ending (Core/Ending; places and cameras are empty objects under "StoryScenes", lines in Settings/Dialogue/EndingDoor and EndingMorning). Touching the star on
the 12th chime: "Happy New Year!", then 12:07 AM seen over Momiq's shoulder from the top (doorbell, hall light, Dad, Laylo runs to him), then the next morning (garland and TV off, daylight, guest gone), Grandma's
"Just like 1979." and a last card with the memories found. Jump goes on to the next line (not in the first second). SaveSystem is v4: at the last card the evening is over, found memories stay, and
finishedEvenings counts up; quitting earlier shows the ending's evening again. Dad's name (Rustam) and all lines are placeholders for Abduraim to change.
Item 6 done Dec 23, 2026 [John]: Laylo's wish (Core/OpeningWish, Settings/Dialogue/LayloWish), only on a new evening, about 20 s, 4 s when skipped with Jump. She is her own object "Laylo_7PM"
(StoryActor: walks and looks, no Watcher). Nobody's suspicion rises meanwhile. After it the HUD says what to do. Both scenes share Core/Cutscene (MomiqInput.Blocked, camera at a marker, StoryScreenUI).
Cheat keys do nothing during a scene. The setup of items 5 and 6 is in Stage1GreyboxBuilder.Story.cs.
Fixed after a code review, Dec 23, 2026 [John]: Mosh never goes lower than 40 u (with Momiq on the floor he went through it and swatted him from below), Soat is quiet for good once
the finale has begun, and after skipping ahead with F2 the last chase and a loaded save both wait for the finale. The first chase is unchanged (swatted after 22.5 s standing still).
There is no separate preview 0.6.0: preview 0.7.0 has Phases 6 and 7 together.

### What the spec PDF asks for at 11:59 PM
- The twelve chimes begin and every human turns to the TV. Nobody watches the tree: the only free minute of the game.
- Only the cat is behind him (the final boss). Momiq touches the star on the twelfth chime.
- At the chimes the music stops and only the chimes ring.
- Ending: at 12:07 AM the doorbell rings, Dad found another way home. In the joy nobody looks at the tree. Next morning
  Laylo finds Momiq at the very top, and nobody can explain it. Grandma smiles: "Just like 1979."
  The game never says whether the wish brought Dad home.

### The idea in one line
All evening the danger was being seen. Now nobody looks, and freezing no longer helps: only the clock and the cat count.

### The rules (starting numbers, all in Settings assets)

| Rule | Number | Why |
|---|---|---|
| Lead-in: the song stops, everyone goes to the TV | 6 s | time to understand what changed |
| Chimes | 12, one every 4.5 s | about a minute in all (SPEC_ADDENDUM C11) |
| The star listens | for 4.5 s from the 12th chime | long enough for one more try at the jump |
| Touching it earlier | nothing happens, a short message | arriving first is not enough, he has to hold out |
| Mosh comes back | on the first chime, 16 u below | the same start as at 11:30 PM |
| Mosh climbs | 1.2 u/s (0.6 at 11:30 PM) | first leap after about 37 s if Momiq climbs at a normal pace |
| Each chime | Mosh clings on for 1 s | the same lesson as the stomps |
| A leap misses | if Momiq is in the air | on the last branch there is no higher branch to escape to |
| After a miss / a hit | Mosh slips 5 u / 10 u | 2-3 leaps at the top before the 12th chime |
| The 12th chime is missed | the chimes start again from checkpoint 11 | no game over, as everywhere |

### Build ONLY these, in this order, one at a time

1. **The last branches.** Branch_42 to Branch_47 (top 148.2 u), same rules, but no garland bulbs: up here only the cat
   matters. The star moves to the very tip of the tree. Checkpoint 11 is at the same place as checkpoint 10. All level checks must pass.
2. **Everyone turns to the TV.** A TV on the east wall. When Soat has finished (or Momiq climbs on), it is 11:59 PM: the song
   stops, Mom calls, everybody goes to the TV and nobody looks at the tree any more.
3. **The twelve chimes.** Bell, a row of 12 dots with the star at the end, a star that shines brighter with each chime,
   Soat counting along, Yaltiroq changing his mind. The star only answers on the 12th.
4. **Mosh's last chase**, with the numbers above.
5. **The ending.** 12:07 AM, the doorbell, Dad; the next morning, Laylo, Grandma's last line. Then a new evening can start.
6. **Laylo's wish at 7 PM.** The opening from the spec: she whispers to Momiq under the tree that she wants Dad home.
   Without it the ending has nothing to answer.

After each item: test, note it here, commit. At the end: preview 0.6.0 with a report.

**Not in Phase 6:** final art and animation, real music and voices, the other memory ornaments, menus, assist options.

### Choices made by Claude (easy to change)
1. Missing the 12th chime starts the chimes again. In the story Soat miscounted: "It wasn't midnight yet!"
2. The ending is shown in the room with the grey-box people and subtitles, not only as text.
3. Grandpa is not mentioned beyond what Kosmonavt already tells (open question in SPEC_ADDENDUM C11).
4. The TV shows a plain clock face. What Uzbek TV really shows at midnight is still to be checked with the family.

## PHASE 7 — Menus, assist options and the twelve memories, still grey box (STARTED Dec 23, 2026 [John])

STATUS: on Dec 23, 2026 John asked Claude to keep building the full project and to move on without asking. The choices below were made by
Claude from the spec; John or Abduraim can change any of them. The Jan 31 playtest still runs on the Phase 1 build; if it fails the gate
(SPEC_ADDENDUM C8), fixing the Phase 1 core comes first. Still NO final art, Steam or localization.
Progress:
Items 1-6 done Dec 23, 2026 [John]. The menu is one script (UI/MenuUI, rows in UI/MenuRow, setup in Stage1GreyboxBuilder.Menu.cs) on its own canvas "Menu": every page is a list made from one row template,
so a new choice is one line of code. The game now starts with the title, also in the Editor: press Continue or New evening. While a menu is open time and sound stand still, MomiqInput.InMenu is true and
the camera holds still (Player/LookSettings on "Momiq Camera"). After the ending's last card the title comes back. Losing the window's focus pauses the finished app.
Item 2: Core/GameSettings (settings.json next to the save; call Apply after changing something). Subtitle size goes to every Text with SubtitleSize.
Item 3: numbers in Settings/MenuTuning. Measured: suspicion 9.7 / 5.9 / 3.1 per s, hanging grip 8.0 / 5.3 / 2.6 per s, a needle prick 30 / 20 / 10. "Skip this climb" goes to the next checkpoint (skipped stories
still play first, as with F2); once the chimes run it goes to the star and the ending. The playtest summary lists the assists used.
Item 4: Player/KeyBindings. Changed keys lie over MomiqControls (never written into the asset); a key that is already used swaps places. Walking with the gamepad stick, looking and Esc / Start can't be changed.
Hints on the screen come from KeyBindings.Hint, so never write a key name into a text.
Item 5: Stage1GreyboxBuilder.Memories.cs has one table with year, branch, title and lines. From Branch_03 1972, 09 1968, 12 1986, 18 1997, 20 2000, 25 2008, 29 2018, 32 2021, 35 2025, 37 1979, 40 1980 (1992 has stood in Grandma's cabinet since Phase 8).
1979 and 1980 stay dark until Kosmonavt has told his secret (MemoryOrnament, field Told First). Check Branch Reach
tests all twelve. The lines are placeholders for Abduraim (the family's names, the years and the feeling are what matters); the assets in Settings/Dialogue/Memory<year> are only written when they are new.
Item 6: the album is a menu page; a found memory plays again on the same card.
Fixed after a code review, Dec 23, 2026 [John], all 11 findings: Esc or B while a memory plays again from the album no longer works on the menu behind it; a new key counts only once it is let go (B used to leave the
page), and PlayStation triggers swap places like all others; changing Freeze from "hold" to "press once" no longer freezes Momiq; the "Full screen" row follows the real window; leaving the window during a memory pauses the game
when the memory ends; "Skip this climb" is also there at 11:59 PM while skipped stories are still being told, and then goes to the star without them; memory 1980 moved from Branch_06 to Branch_40, because it gave Kosmonavt's
secret away; standing on 1979's side branch no longer starts the chase. In the chase, if Momiq falls so far that Mosh has no room below him (under 53 u), Mosh lets go of the tree (ChasePhase.Lost) and runs up again once Momiq
is high enough: he used to guard the trunk there and swat him for ever. Both chases measured again standing still: first hit after 22.4 s at 11:30 PM, 5 hits before the last chime at midnight, as before.
Previews: 0.7.0 and the corrected 0.7.1 are on https://github.com/JOHN-SM1z/TwelveChimes/releases for anybody to play (not for the Jan 31 testers). See [the preview report](Playtest/PHASE7_PREVIEW.md).
For tests: the finished app started with -testrun shows no title and keeps running behind other windows.
Camera follow-up, Dec 23, 2026 [John]: Soat has a dedicated volume for Cinemachine so the clock face cannot hide Momiq when the camera turns steeply down near checkpoint 10. The volume excludes gameplay contacts and uses its own layer, and Soat's dialogue trigger is unchanged. The orbit check dropped from 51 blocked samples to zero. This change is in source after preview 0.7.1.
Animation follow-up [John]: the walk blend follows actual travel after collision. Momiq's feet pin to the ground in the middle of each step, and his mittens take turns pinning to the branch during a shimmy. The installed model's walk and both shimmy directions passed the motion check in Play Mode. The animator still leaves movement and grip rules to the controller.
Audio follow-up [John]: each StoryDialogue line now has an optional Recording slot. The opening, ending, phone call, memories and finale use recordings at original pitch and keep subtitles up for the length of the line. Blank recording slots retain the preview sounds. Mom's chase call can play a single recorded line while keeping its existing warning timing. The memory playback check passed for fallback sound, recording duration and skipping.

### What the spec PDF asks for
- Assist options: slower suspicion, more grip and a skip-this-climb button keep the story open to every player.
- Full gamepad support and remappable keys. Accessibility: subtitles, remapping, assist options, warnings that don't rely on colour alone.
- Twelve memory ornaments, one for each chime, from 1968 to today, about 20 s each. Finding all twelve fills Grandma's photo album in the menu.

### Build ONLY these, in this order, one at a time

1. **Title and pause menu.** Title over a still picture of the tree: Continue (with the hour), New evening, Settings, Album, Quit. Esc / Start pauses
   the game (time and sound): Resume, Settings, Album, Skip this climb, New evening, Quit. Works with mouse, keyboard and gamepad alike.
   A new evening keeps the found memories. *Test:* press Play: the title. Esc in the middle of a jump: everything stands still, and Resume goes on.
2. **Settings,** kept in their own file (settings.json), so a new evening never touches them: volume, look speed, look up/down reversed, subtitle size, full screen.
3. **Assist options.** Suspicion: normal, slower (60%), very slow (30%). Grip loss: normal, less (66%), much less (33%). Freeze: hold or press once.
   Skip this climb: on to the next checkpoint; from 11:59 PM it goes straight to the star and the ending. The playtest log notes which assists were on.
4. **Keys.** Every key and gamepad button can be changed, and set back. Hints on the screen name the key that is really set.
5. **The other eleven memories:** 1972, 1979, 1980, 1986, 1992, 1997, 2000, 2008, 2018, 2021, 2025 (years from SPEC_ADDENDUM C11). Same system as 1968: a dead-end side
   branch each, spread over 7 PM to 11 PM, none in the finale. The 1979 one hangs above Kosmonavt's secret, so it doesn't give it away. All level checks must pass.
6. **Grandma's photo album** in both menus: twelve pages. Found ones can be seen again; the others show only the hour in which they hang.

After each item: test, note it here, commit. At the end: preview 0.7.0 with a report.

### Choices made by Claude (easy to change)
1. The assists change numbers only, never the story, and nobody is told off for using them.
2. The stories follow the family line in SPEC_ADDENDUM C11. Whether Grandpa is still alive stays open: no memory says so.
3. All menu pages are one simple list. The look (paper, photos, handwriting) waits for the art.

## PHASE 8 — The room detour (8 PM), still grey box (APPROVED Dec 23, 2026 [Abduraim])

STATUS: approved by Abduraim on Dec 23, 2026. Abduraim's Claude builds it. That Claude can't run Unity, so Abduraim pulls, rebuilds
(rule 6) and plays each item before the next one starts. The Jan 31 playtest still runs on the Phase 1 build; if it fails the gate
(SPEC_ADDENDUM C8), fixing the Phase 1 core comes first. Still NO final art, Steam or localization.
Progress: item 1 written Dec 23, 2026 [Abduraim], built and checked in Unity by script Dec 23, 2026 [John], not yet played by hand: the wall, the
cabinet (counter at 44 u, glass shelves at 52, 70 and 88 u, top cupboards from 106 to 132 u) and one strand of 10 pieces, about 55 u.
New: Scripts/World/TinselStrand.cs, DetourFall.cs, DetourTuning.cs, Settings/DetourTuning.asset, materials GB_Cabinet and GB_Tinsel,
setup in Stage1GreyboxBuilder.Detour.cs. Their .meta files were written by hand, so both computers share the same GUIDs.
Measured in the Editor with a scripted gamepad: the crossing takes 15.4 s walking and 9.6 s running and he never leaves the strand; it sags 1.5 u at most.
Never freezing, Grandma caught him in 3 of 4 crossings; freezing on her warning, he got across 5 of 5 times (about 20-24 s, highest suspicion 5). Falling
off in the middle or off the counter leads back to checkpoint 3; near the tree it is an ordinary fall. All level checks pass.
Fixed: climbing up from hanging in the middle threw him off, because the strand sprang up through him once it lost his weight. Now it carries him during
the climb too (MomiqController.ClimbCollider), and every climb aims at where the top is now. 16 of 16 climbs on the strand and 26 of 26 on branches work.
Good to know: after slipping off he can only catch the strand in about the first 0.15 s, the same as on every branch (0.2 s is too late). While hanging he
can't shimmy past the end of a piece (about 4.5 u). Still open: is the long walk fun? Somebody has to play it.
Item 2 done Dec 23, 2026 [John] (John asked Claude to move on without waiting; checked by script, not yet played by hand): 15 crystal glasses
(World/CrystalGlass, numbers under "Crystal glasses" in DetourTuning, mesh Art/Meshes/CrystalGlass, material GB_Crystal) in three shifted rows across the
counter, z -20 to -30, south of the tinsel's end: the way on for item 3. 2.4 u are free between two glasses. A bumped one rocks and rings, and 0.35 s
later everyone looks for 2.5 s (GameEvents.OnEveryoneLooks: Mosh doesn't come and a dance goes on). It rings once per touch. Measured: weaving through takes 5.8 s
walking and 3.7 s running without a ring; nobody gets through in a straight line, not even jumping; freezing after a ring: no suspicion; moving on: caught in 2-3.5 s.
Fixed on the way: a startled Grandma looked up but noticed nothing while she was knitting (0% of the stare), also for falling candies. Watcher now checks what
people see in LateUpdate, after StartleReaction has turned the head. So every crash is now as dangerous as it was meant to be.
Item 3 done Dec 23, 2026 [John] (Branch_13-15 were removed later that day, see below; checked by script, not yet played by hand): five lying books (1.6 u per step) lead from the
counter to the first glass shelf (52 u). Photo albums stand along its back, with a gap at the tinsel's height (z = -10) where memory 1992 glows; four
more crystal glasses stand on the way to it. Check Branch Reach now also tests the detour hop by hop (DetourSteps in BranchReachChecker: add new parts there).
Measured: up the books 4.9 s walking, 3.6 s running; from there to the memory 10 s without a ring. Fixed: slipping off the shelf onto the counter (8 u)
counted as falling off; now a fall that ends on another part of the detour doesn't.
Item 4 done Dec 23, 2026 [John] (checked by script and a code review, not yet played by hand): two open shelves on the cabinet's south side (52 u and 63.2 u) and the wall
carpet beside them (World/WallCarpet, numbers under "Wall carpet" in DetourTuning, materials GB_Carpet and GB_CarpetRow). Four thick rows: three up toward its far side, the
fourth back above them to the high shelf. From there a second tinsel (Tinsel_ToTree, about 80 u) leads to Branch_16, so the detour is a full way round. Suspicion x0.5 in front of the carpet.
Grandma still looks at the tree, but if Momiq is more than 30 degrees beside it she turns toward him until he is (GrandmaTuning Look Aside); on the tree nothing changes.
Measured: the whole way from Branch_12 to Branch_16 takes 74 s walking and 49 s running with nobody watching. Freezing on every warning he got round 5 of 6 times uncaught in 77-125 s
(the sixth time only the test script got stuck); never freezing he was caught within 6-9 s, 3 of 3 times. But on the carpet alone x0.5 means that nobody can catch him: he crosses it without
freezing (6 of 6, highest suspicion 67). By calculation 0.7 would let Grandma's longest looks catch him. Abduraim's number, so it is still 0.5: decide after playing.
Fixed after the review: grabbing a row from the wall side hung him inside the wall, unseen by everybody (GrabHold now takes the free side; no hold on the tree changes).
Item 5 done Dec 23, 2026 [John] (by script, not yet played by hand).
Somebody sees Momiq 31-48% of the time everywhere on the detour at 8 PM (40% on Branch_12) and 33-60% at 9 PM; no spot is unseen. The three rows of glasses moved to z -16, -21 and -26,
because the books hid the back of the counter from Grandma. After a ring, moving on: caught in 6 of 12 tries within 3.5 s (87-99 suspicion in the others); at the far back still never.
From 9 PM Laylo ducks under both tinsels, because they cross her loop round the tree and the garland's button stands under the second one (Watchers/DuckUnderTinsel, numbers under
"Ducking" in KidTuning). Only her body and head get lower; her route, speed and glances are the same. Measured: her head never touches a tinsel at 9 or 10 PM (before: every time she passed).
Test build 0.8.0 made Dec 23, 2026 (Mac and Windows), after the detour became the only way. It is public: https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.8.0 (not for the Jan 31 testers). The Windows build starts
without errors in GitHub's startup check (Actions > "Windows preview startup", run it after every release), but nobody has seen it on a screen. See [the report](Playtest/PHASE8_PREVIEW.md) for how to try the detour, what was tested and what is not verified.
The detour is the only way up since Dec 23, 2026 [John] (his decision, before anybody has played it by hand): Branch_13-15 are left out, the other branches keep their numbers. To bring
them back, set DetourIsTheOnlyWay to false in Stage1GreyboxBuilder.Detour.cs and rebuild (tried: all level checks pass both ways). The checkpoint, the gap rule and the message below then switch off too.
1. Checkpoint "CP3b_Branch16" at the end of the detour, so it never has to be done twice. It has Order 3 like CP3_Branch09 and Part Way 1 (Checkpoint.IsBeyond), so no other checkpoint, hour, story or
old save changes its number. The save tells the two apart by name. For another checkpoint in between: same Order, higher Part Way.
2. Falling down the tree past the gap (below 52.5 u, from above it) counts as falling off, at every hour: back to the last checkpoint (DetourFall, field Gap Height). Without it one missed jump from
Branch_31 meant the gifts, 12 branches and the whole detour again. So Momiq can no longer drop down on purpose for a missed memory; he can walk back over Tinsel_ToTree. During the chimes such a fall starts them again.
Slipping off the tinsels near the tree also sends him back now, unless a branch is below.
3. On Branch_12 (or the dead end above it) a message says once that the tinsel leads across the room (World/BranchesEndHint).
Fixed after a review: Mosh's chases had empty entries for the missing branches (an error every frame while Momiq was between about 53 and 61 u), and on the trunk Mosh could hit Momiq at the carpet, 80 u away. Now
he lets go of the tree when Momiq is more than 16 u from the trunk (CatChaseTuning Tree Radius) and comes back when he is on the tree again. The 11:30 PM chase is unchanged (first hit after 23.3 s standing still).
For test scripts: MomiqController.Teleport from high up to below the gap looks like a fall and sends him back.

### The idea in one line
At 8 PM Momiq leaves the tree: out along Laylo's tinsel to Grandma's glass cabinet and wall carpet, up them, and back to the tree
higher up. Like Only Up, it is a long, exposed way with a long fall, but every new object also has a stealth twist.
Why 8 PM: the longest and plainest stretch (Branch_00-19, all alike), only Grandma and Mom watch, and no phone call, heat, dance or cat.

### Where
A new wall west of the tree (east face at x = -87, from z = -110 to 30) with the glass cabinet (a stenka, 27 u deep, front at
x = -60, from z = -50 to 40) and, in item 4, the wall carpet. Laylo's loop (nearest at x = -45, and along z = 55) stays clear.
The wall is on the Obstacle layer, so the NavMesh bake keeps people off it; the cabinet is Climbable (its edges can be grabbed)
and, like the gifts, left out of the bake. No chandelier: the tree stands where it would hang, 12 u under the ceiling.

### The route (the only way from Branch_12 to Branch_16; Branch_13-15 are removed in item 3)
1. Laylo's tinsel: a thick strand tied onto Branch_12, 5 u out from the trunk (before the needles), runs about 55 u west to the
   cabinet's counter (top at 44 u). Its direction (187 degrees) keeps Momiq clear of Branch_12's needles and of the 1986 memory
   branch above, also mid-jump. Walk it like a branch; it sags under him (most in the middle) and sways sideways while he moves.
   Hold Grab while falling to catch it. Falling off it away from the tree counts as falling off: back to the last checkpoint.
2. The cabinet: glass shelves with crystal glasses. Bump one and it rings: everyone looks (item 2). Stacked books and photo albums
   lead up to the first glass shelf; the 1992 memory moves among the albums (item 3).
3. The carpet beside the cabinet: thick woven rows to climb (2.8 u apart). On it people notice Momiq at half speed, because
   Qorbobo is red and white like the carpet (item 4).
4. A second strand from the top of the carpet back to Branch_16 (item 4).

### The rules (starting numbers, in Settings/DetourTuning.asset)

| Rule | Number | Why |
|---|---|---|
| Strand | about 55 u, about 14 s walking, radius 0.8 | Grandma looks at least once per crossing: freeze on it |
| Sag | 0.8 u hanging free, up to 1.5 u more under Momiq, most in the middle | the middle is the scary part |
| Sideways sway | up to 0.4 u at the middle while he runs, less walking, none standing | felt, but it never throws him off |
| Falling off the detour | 6 u below where he left it; nearer than 16 u to the trunk only if no branch is below | back to the last checkpoint instead of climbing from the gifts again |
| Crystal glass | rings, everyone looks for 2.5 s | the candy rule |
| On the carpet | suspicion x0.5 | camouflage |
| Height gained | 11.2 u (Branch_12 to Branch_16) | the same as the branches it replaces |

### Build ONLY these, in this order, one at a time

1. **The wall, the cabinet and the first strand.** Setup in Stage1GreyboxBuilder.Detour.cs (rule 5). Scripts/World/TinselStrand.cs
   (moves the strand's capsule pieces), DetourFall.cs (falling off) and DetourTuning.cs. Branch_13-15 stay for now, so the strand is a
   dead end to try. *Test:* F2 to checkpoint 3, climb to Branch_12, walk out onto the tinsel to the cabinet and back.
   Then judge: is walking a long, swaying strand fun? If not, retune before item 2.
2. **The crystal glasses that ring.**
3. **The shelf climb.** Branch_13-15 removed; memory 1992 moves to the albums; Check Branch Reach learns the route.
4. **The carpet, its camouflage rule, and the strand back to Branch_16.**
5. **Checks:** who sees Momiq on the detour, Laylo's loop, all level checks, a test build.

After each item: Abduraim tests it in Play mode, then commit. **Not in Phase 8:** the chandelier, a second detour, final art.

### Decided by Abduraim, Dec 23, 2026
1. The room detour first; the wilder tree (tinsel ropes, icicles, paper chain, balloon) can come later.
2. The detour is the only way up from Branch_12 to Branch_16.
3. At 8 PM.

### Risks
- **No Unity for this Claude.** Expect a few rounds of errors per item.
- **Long walks can be boring.** The strand's length is a number; shorten it if the crossing drags.
- **Two people at once (rule 1).** The detour lives in its own files and one line in the builder.
- **Removing Branch_13-15** moves memory 1992 and changes what Check Branch Reach tests.

## PHASE 9 — Movement that works, then realism (STARTED Dec 23, 2026 [John])

STATUS: on Dec 23, 2026 John asked: the jump doesn't get Momiq up, check everything that is left, and "make everything much more realistic".
This is newer than "no final art before the Jan 31 gate" in the phases above: **better movement, look and sound are now allowed in the current game**.
The Phase 1 playtest build stays exactly as it is, and the gate (SPEC_ADDENDUM C8) still decides about the game's core. Not yet talked over with Abduraim,
who owns the design and the character.
Progress:
Item 1, getting up, done Dec 23, 2026 [John] (checked by script with real key presses, not yet played by hand). Why it failed: every step in the game is higher (2.8-3.5 u) than
a jump (2.2 u), so the Grab key was always needed, but nothing on the screen said so. John's log of 0.7.1 shows a jump at the start and no grab. Also, jumping toward a branch with A, S or D never worked
even with Grab held (S let go, A and D slid along), the camera at the start looked past the gifts, and the swing on the glass bauble worked only in about 0.15 s of each swing.
1. After a jump of his own Momiq catches a hold by himself (MomiqController.TryCatch, "Catch After Jump" in MomiqTuning). Still pushing the same way he climbs up, whichever key that is.
After a fall, a drop, a needle or a swat he doesn't: then only holding Grab saves him. Grab still lets go and knocks candies. Freezing in the air still blocks catching.
2. Jump on the bauble means "leap at the right moment": he swings on by himself and leaps when the flight would get him up (Player/SwingLeap, "Leap Wait"). A still bauble is still too far, so the swing is needed. He also reaches further for its cap.
3. One hint line at the bottom (UI/ControlHintsUI, setup in Stage1GreyboxBuilder.Hints.cs) says what is needed until the player has done it once: jumping, freezing, hanging, the way over the tinsel, the bauble. It names the keys that are really set.
Playtest/CONTROLS_CARD.md is for the Phase 1 build and stays as it is.
Measured with only W A S D, the mouse and Space: 1,130 of 1,131 jumps in nine careless ways got up (before: 2 of 15); the bauble 20 of 20 at any moment of the swing (before: 2 of 25). One climb from the floor to Branch_12 (32 s), the whole detour (nobody watching), from
Branch_16 to the star, and midnight up to the ending: no jump had to be repeated. All level checks pass. The 11:30 PM chase: first hit after 23.9 s standing still. Midnight: jumping away from every leap works (7 leaps, no hit).

Item 2, Momiq's weight and his sounds, done Dec 23, 2026 [John] (by script and film strips, not yet played by hand):
1. Slower to start, stop and turn (MomiqTuning: acceleration 20, deceleration 26, turn speed 600; top speeds and jump are unchanged). He pulls himself to a hold in 0.06-0.2 s instead of being there at once
(MomiqController.Reaching, "Reach ..." in MomiqTuning), and the climb-up takes 0.6 s (0.45 before).
2. Player/MomiqWeight, picture only: leans into speeding up, braking and turns, his knees give on landing, his legs swing when he catches a branch. At the end of a climb he crouches on the branch instead of floating above it.
3. Player/MomiqSounds + Settings/MomiqSoundTuning: steps, jumps, landings and hands sound different on wood, branches, cardboard, tinsel and cloth (World/Surface says what a thing is made of); his wire creaks when his grip runs low.
Core/SoundLab makes sounds from numbers; real recordings go into the "Recordings" list. The setup of Phase 9's look and sound is Stage1GreyboxBuilder.Realism.cs: it runs last and must never move or resize what the rules use.
Measured: 297 of 297 careless jumps, 11 of 11 leaps off the bauble, floor to Branch_12 (16 jumps), the detour, Branch_22 to 28 and 35 to 41 without a repeated jump; 11:30 PM first hit after 23.9 s; midnight won with 0 hits.
For test scripts: from 9 PM Mosh swats Momiq on Branch_00-05, so test jumps there in a fresh session at 7 PM.

Item 3, light and lens, done Dec 23, 2026 [John] (pictures and scripts, not yet played by hand): a closed room with a ceiling, a ceiling lamp, a floor lamp beside Grandma, and a window with snow and lit houses.
World/RoomLight + Settings/RoomLightTuning (evening, 10 PM and morning) own all light that isn't a bulb; Garland tells it when it gets dark. World/LensFocus blurs what is far behind Momiq. The look (glow, colours, edges)
is Settings/RoomLook. Setup: Stage1GreyboxBuilder.Light.cs. From 10 PM a soft light shines on Momiq only, so the player always finds him; it changes nothing about who sees him.
To get a new default from the code, delete the .asset and rebuild. Glass reflects the room because "Realtime Reflection Probes" is on in the PC quality level.
Item 4, the tree, done Dec 23, 2026 [John] (pictures and scripts, not yet played by hand): bark, needles, cotton wool, side twigs with glass ornaments on the sides nobody climbs, real bulbs, and new shapes for the
talking ornaments, the candies and the memories (pine cones). Setup: Stage1GreyboxBuilder.Tree.cs. BranchLook, TrunkLook and TreeFoliage grow their shapes when the scene opens (HideAndDontSave), so no big files are saved.
The red tuft at a branch's end is the needle tip. Whatever is between the camera and Momiq dissolves (shader TreeLit). All colliders, distances and rules are the old ones.
Editor/TextureLab paints the textures once into Art/Textures; delete a .png and rebuild to paint it again. World/MeshLab makes shapes from numbers.
Measured with the new tree: floor to Branch_12, 108 of 108 careless jumps, the detour, 28 to 34 and 35 to 41 without a repeated jump; 11:30 PM first hit after 23.9 s; midnight won. About 10 ms per frame at 1080p on the M1 without vsync.
Item 5, the room, done Dec 23, 2026 [John] (pictures and scripts, not yet played by hand): herringbone parquet, a Bukhara rug, patterned wallpaper, the walnut cabinet with china ("pakhta") and books, the wall carpet with rope rows,
foil on the tinsel, wrapped gifts with bows, Grandma's armchair, a laid table, wall plates and a picture. Setup: Stage1GreyboxBuilder.Room.cs. The grey boxes are still there with their colliders, only their pictures are off, so the rules are the old ones.
World/Surface can count for a part of the floor only (the rug: soft steps). Measured in the new room: floor to Branch_12, 108 of 108 careless jumps and the whole detour (58 s) without a repeated jump.
Item 6, the people and Mosh, done Dec 24, 2026 [John] (pictures, films and scripts, not yet played by hand): Grandma, Mom, the guest, Laylo and Dad are real figures with faces, hair, hands and clothes (ikat dresses, a cardigan, a coat).
They walk with their legs, knit, clap, carry, sit and dance hand in hand. Mosh is a grey cat with stripes, four walking legs, a tail and eyes that blink; he sits, sleeps curled up, leaps and climbs the trunk with his paws on the bark.
Setup: Stage1GreyboxBuilder.People.cs. World/PersonLook and CatLook only draw: they read where the rules have the body, the head and the arms (the plain shapes are still there, unseen), so who sees Momiq when is the same.
FigureLab makes one soft skin over bones from numbers. PeopleReady draws everybody while the scene loads, so nobody's entrance stops the game. A material name counts for the whole project: the people's white cloth is RM_WhiteCloth, because RM_Cotton is the cotton wool on the tree.
The hint line no longer sends a player who skipped ahead to the first gift, and at 11 PM it says that Grandma's clapping stopped, not her clicking.
Measured with the people in the room: floor to Branch_12 (13 jumps, 26 s), 36 of 36 careless jumps in each way tried, the detour (58 s), 28 to 34 and 35 to 41 without a repeated jump. The bauble: walking he catches its cap from 2.8 to 4.5 u out on Branch_22 (8 of 8), running from everywhere (11 of 11).
Still open: the frame rate with the people (the Mac was on its last battery, so the numbers were useless).
Item 7, sounds and music, done Dec 24, 2026 [John] (measured by script, not yet listened to by a person): the room hums, wind and snow brush the window, the tree creaks when Momiq moves on it (World/RoomSound).
World/MusicBox plays a slow waltz that gets fuller with every hour. It steps back while Momiq is frozen and while Grandma is about to look or looks, because her warning is a silence. From 11 PM there is only the dance; in the ending it comes back.
Numbers: Settings/RoomSoundTuning. Setup: Stage1GreyboxBuilder.Sound.cs. All of it is made from numbers (Core/SoundLab), no recordings.
Measured at 7 PM: her needles peak at 0.35, the tune at 0.08, and at her warning the tune drops to a quarter.
Item 8, the hand, done Dec 24, 2026 [John] (films and scripts, not yet played by hand): whoever notices Momiq picks him up with a giant hand and the same hand puts him back at the checkpoint, as the spec says. He goes stiff meanwhile.
World/CatchHand draws and moves the hand, CheckpointManager asks for it, MomiqController.Caught and Carry hold him still. It comes from the side of the screen with more room. Being caught takes 0.44 s longer than before; nothing else in the rules changed.
Falling off and a missed last chime still only fade to black. Setup: Stage1GreyboxBuilder.Hand.cs.
Under a branch it pulls him out sideways instead of lifting him through the wood (filmed under Branch_11 and Branch_17: he stays in view and lands at the checkpoint).
Measured with the people, the sounds and the hand in the game: 11:30 PM first hit after 23.9 s standing still, as before; midnight won, three leaps dodged; no new errors.
For test scripts: the console keeps only 2000 messages, so its count never grows past that. Compare the message number instead (console get --since <number>). Never compile while a test plays.

Item 9, the fir from afar and the ending's pictures, done Dec 24, 2026 [John] (pictures, films and scripts, not yet played by hand):
1. The tree looked like a pole from across the room, because the climbing side has to stay open. World/FarTree shows long boughs with ornaments ("FarBoughs") only while the camera is more than 44 u from the trunk and hides
them under 35 u, so up close everything is as open as before. They are pictures only: no colliders, nobody's sight changes, and there is a hole toward every person who may look, so the player always sees who is watching.
2. The ending: after the star is touched we see Momiq beside it from the front, the star faces the camera, the ceiling lamp is on again when Dad comes in, nothing hides Laylo and Dad at the door, and in the morning Dad wears a jumper instead of his snowy coat.
3. A code review of all of Phase 9 (three readers, one checker) found 13 mistakes, all fixed: the music now also steps back for the guest's warning (hers is a silence too); the hint line says "press" when Freeze is set to press once, names changed keys at once, no longer
flickers with a gamepad that is only plugged in, and doesn't send a player from checkpoint 1 back to the first gift; a Jump pressed before a freeze no longer makes him climb when Freeze is let go; caught in the middle of a climb he is stiff in the hand;
Grandma lowers her hands at midnight, puts her knitting in her lap while she claps and stops it while a crash has her staring; Mosh stands still in the pause menu; people are no longer in the picture that glass reflects.
Measured in the Editor on the M1 at 2560x1440 (78% more pixels than 1080p), without vsync: 72 FPS on the floor at 7 PM, 62 at the cabinet with the full tree in view, 59 at 11:30 PM with everyone dancing (slowest 1%: 35 ms, partly the Editor itself). The people and the boughs cost nothing that can be measured. A finished app and a GTX 1060 are still to be measured.
For test scripts: at the end of the second tinsel walk on toward Branch_16, not toward the trunk, or he steps off its side.

Item 10, moving faces, done Dec 24, 2026 [John] (pictures and scripts, not yet played by hand): the family talks, blinks, smiles and looks sad. World/PersonLook draws each face in four more expressions
(blend shapes, same points in the same order), World/FaceMoves decides from what somebody is doing anyway, numbers in Settings/FaceTuning. SubtitleUI.Speaks(name) tells who is talking, so a new line in the
subtitles moves the right mouth by itself (the name must be the one in the subtitles). No rule changed, but the guest's silence can now be seen too: her mouth is shut 0.03 s after her warning begins.
Measured at 9 PM at 2560x1440 in the Editor: 73 FPS; all the people together cost 0.7 ms.
Laylo giggles with her whole face, Mom smiles at her phone message at 9 PM (the story beat) and is sad during the call, the dancers smile, and from midnight on everybody does.

Item 11, the twelve family photographs, done Dec 24, 2026 [John] (pictures and scripts, not yet played by hand): every memory now shows a photograph instead of a grey card, and the album in the menu shows small prints of the ones
that were found. Black and white with a wavy edge until 1980, faded colours until 1997, prints with an orange date in 2000 and 2008, phone pictures from 2018. Momiq is in every one of them. 2021 is taken from the same place in the tree as 1980.
They are taken in our own room with our own figures: Editor/PhotoLab is the camera and the film, Stage1GreyboxBuilder.PhotoStage.cs lends the room (hides things, changes lamps and tree, and puts everything back), .PhotoThings.cs has the
props, .Photos.cs the twelve scenes. The pictures are saved in Art/Photographs and the builder only takes missing ones, so a rebuild changes nothing. World/PersonLook.Past.cs has the family's younger looks; nobody in the game uses them.
To take them all again: Tools > Twelve Chimes > Take the Family Photographs. This needs Momiq's model files and the open Stage 1 scene; without them nothing is taken and a message says why. To use a painted picture: put it into the Picture slot of Settings/Dialogue/Memory<year>;
the builder never replaces a picture that is there. The memories' lines are unchanged. Dad now also has snow on his shoulders when he comes in at 12:07 AM.
Fixed after a code review (3 findings): the card gets smaller on very wide screens instead of being cut off at the top, no photograph is taken in another scene, and a missing one no longer stops the builder on a computer without Momiq's model.

The test apps of Phase 2 to 5 were deleted on Dec 24, 2026 (John's decision, his disk was full). Where a plan above says "play Builds/Phase2..." or "Phase3...", play the current version in the Editor or 0.8.0 instead.
The Phase 1 playtest app, 0.7.1 and 0.8.0 are still in TwelveChimes/Builds.

What is left in the whole project, checked against the scene and the code: see WHATS_LEFT.md (update it when something in it changes).

### The realism plan, in the order the player will notice it
Everything is made by code in the Editor (shapes, textures, sounds), so nothing is downloaded or bought and both computers build the same. One piece at a time, each tested and committed.
The rules of the game (who sees what, grip, distances, colliders) stay the same. 60 FPS at 1080p stays the target.
2. **Momiq's weight and sounds:** done, see above.
3. **Light and lens:** a closed room at night with a warm lamp, a window with snow, shadows, blur in the distance, glow around lights.
4. **The tree:** needles, bark, glass baubles that reflect, a garland that lights them.
5. **The room:** parquet, wallpaper, the carpet's pattern, wrapped gifts, a laid table.
6. **People and Mosh:** done, see above.
7. **Sound and music:** done, see above.
8. **The hand** that picks Momiq up when he is caught: done, see above.

## PHASE 10 — Ready for Steam (STARTED Dec 24, 2026 [John])

STATUS: on Dec 24, 2026 John asked Claude to finish everything that is left, to make it look and play like a game for Steam, and to show how a release works.
The release guide is [STEAM_RELEASE.md](STEAM_RELEASE.md). The Jan 31 playtest still runs on the Phase 1 build, unchanged.
Progress (everything here was checked by script and in pictures, nobody has played it by hand yet):
1. Played by script with real key presses: floor to Branch_12, the detour, 4 to 28 with the bauble, 28 to 34, 35 to 41, midnight and the ending. With a simulated gamepad: floor to Branch_08, and 4 to 28 with the bauble,
nobody caught him. Not yet with a gamepad: the detour, 10 PM, 11 PM, midnight, the menus.
2. The camera no longer jumps close to Momiq whenever a branch comes between them (the Deoccluder ignores the tag "Branch"; the wood between dissolves instead, shader TreeLit). At the wall carpet it still comes as close as 0.7-1.9 u.
3. The title is a picture of the dark room with the whole tree lit (World/TitleScene, setup in Stage1GreyboxBuilder.Title.cs). Time stands still behind the menu, so everything there runs on unscaled time. The music box plays.
4. Menus, album, clock, eyes, hints, subtitles and story cards have their own letters and drawn shapes. All of it is set in Stage1GreyboxBuilder.Signs.cs: letters, colours, plates. The letters are Lora (Art/Fonts, SIL Open Font License,
free for games; it has Russian and Uzbek letters). TextPlate keeps the dark plate as big as the words. To draw a shape again, delete its .png in Art/UI and rebuild.
5. Dec 24, 2026 [John]: branches end in real fir tips and the star leans toward whoever looks up (seen from the floor, the room and the cabinet); the camera tilts up when Momiq is close to the trunk (Player/LookUp); clear glass (shader ClearGlass), full tinsel, finer
wood; the talking ornaments have faces that move while they speak (World/OrnamentFace); the garland has a real switch box; the HUD is off while a menu is open.
6. Sounds of the memories, Dec 24, 2026 [John]: World/MemorySounds makes a quiet sound for under each photograph and a single one in its story (the neighbours knock, the red ball bounces), beside the game on another thread. Recordings go into the memory's
slots "Ambience" and "Moment". Levels measured; nobody has listened to them yet.
7. Languages, Dec 24, 2026 [John]: English, Uzbek and Russian. The game itself speaks English everywhere (story assets, code, logs, saves, names of menu rows); Core/Words looks a text up at the moment it is written on the screen, and the English text is the key. So:
write a new text in English, show it with Words.Get or Words.Format, add a row to Assets/StreamingAssets/Languages/texts.csv, and run Tools > Twelve Chimes > Check Translations (missing, unused, wrong {0}, too long). **Correcting an English sentence means correcting it in the
table too**, or its translations are lost. The first start follows the computer's language; the first row in Settings changes it. Uzbek uses U+02BB and U+02BC (oʻ, gʻ, maʼno). The family corrects translations in the table, see LANGUAGES.md. Not needed: Codex's branch and stash (their
menu texts were read and reused; both are still there). All menu pages, hints, messages, subtitles and cards were measured and seen in pictures in both languages, but no native reader has checked a line. The logo stays "Twelve Chimes" in every language.
8. The tree's top and the ending, Dec 24, 2026 [John]: the star is pressed glass in gilded wire on a socket, the sawn trunk has cotton wool and young shoots round it (Stage1GreyboxBuilder.Top.cs, pictures only), bulbs look like lit glass, needles keep their green
in warm light (TreeLit: _Keep, _Core, _Tinted). At 12:07 AM Momiq and the family are both in view; in the morning the star is shown twice as big from across the room (Ending, Star From Afar). A soft light on Momiq also in the evening (RoomLightTuning, Momiq = 3).
Saved evenings at 10 PM and 11:30 PM continue correctly from the title (people, cat and song are where they belong). For test scripts: a person at the Mac can move Momiq, because the Editor also gets their keys. Switch the real devices off during a test
(InputSystem.DisableDevice) and on again afterwards.
9. New faces, Dec 24, 2026 [John]: World/PersonLook.Face.cs draws round eyes with iris and lids, a nose and cheeks that grow out of the skull, soft lips, ears, and laugh lines for the older ones (materials RM_Face, RM_FaceOld, RM_FaceYoung and RM_Iris are chosen
by the skin, in the builder's Materials()). The same five expressions as before. Drawing everybody at the start takes 1.1 s on the M1. All twelve photographs were taken again with them. Pictures only, no rule changed.
10. The opening, Dec 24, 2026 [John]: Laylo kneels with folded hands and leans toward Momiq (StoryActor: Lean, Folded Hands), the kitchen door is behind her, and every line has its own camera (OpeningWish, Shot Of Line): her face, Momiq's face, the star. Her
lines and the length are unchanged. In story scenes the star keeps its true size; only here it leans toward the viewer (StarGlow.FromBelow). Mom, the aunt and everybody else frown less when seen from above.
11. Played by script with a simulated gamepad, Dec 24, 2026 [John]: Branch_09 to 12, the whole detour (66 s, nobody watching), 28 to 34, 35 to 41, and midnight up to the ending (three leaps dodged, no hit). No jump had to be repeated.
12. Ready for a shop, Dec 24, 2026 [John]:
a) Core/TestTools: the F1 overlay, cheat keys, playtest log and -testrun only work in the Editor and in test builds (PlaytestBuilder passes TC_TEST_TOOLS). Tools > Twelve Chimes > Build Steam > Check / Mac / Windows (Editor/SteamBuild) makes the version without them and refuses, with
the reason, while something is missing: studio name, bundle identifier, icon, translations, Momiq's files, uncommitted changes, disk space.
b) Settings > Picture (Core/PictureSettings, picture.json, belongs to one computer): quality, full screen, picture size (goes back by itself after 12 s), sharpness, VSync, frame limit, blur, grain, brightness. The first start chooses the quality from the graphics memory. In the Editor
only blur, grain and brightness do something. Three quality levels High / Medium / Low, written by Stage1GreyboxBuilder.Quality.cs at every build: change High (Assets/Settings/PC_RPAsset), never the copies in Settings/Quality.
c) Credits on the title (Core/CreditsText; the names still have to be approved by both), app icon (Tools > Twelve Chimes > Draw the App Icon, Art/UI/AppIcon.png), errors.txt next to the save with the first 20 errors of a finished game (Core/ErrorLog, nothing is ever sent).
d) Core/Achievements: eight, noticed and kept in the save (SaveSystem v5, also counts "caught this evening"); Steam plugs in with Achievements.Service. Names and texts for the shop are Abduraim's to decide, the IDs must not change after the release.
e) The save folder carries the company's name. When it is no longer "DefaultCompany", Core/OldSaves copies the old save and settings once. All small files are written through Core/SafeFile. Version is 0.9.0, the window can be resized (starts at 1280x720), only one copy of the game runs at a time.
13. Balance of all sounds, Dec 24, 2026 [John] (measured from recordings of the whole mix, nobody has listened to it yet): Core/MixLimiter sits next to the AudioListener: +2.5 dB for everything, and loud moments are held at -1.5 dB, so nothing crackles.
The garland's hum was louder than Grandma's needles and never stopped, so it hid her silence: hum 0.12 (was 0.25), needles 1.0 (0.8), the table's chatter 0.45 (0.6). Measured at 11:30 PM: -18.9 LUFS, peak -0.7 dB (before: +0.8 dB), 5 dB quieter in her warning than while she claps.
For test scripts: the Editor's Mute Audio button also silences AudioRenderer recordings. Lift it only while recording and set it back.
14. Fixed after a code review of points 9 to 12 (three readers, one checker, 13 findings, all fixed), Dec 24, 2026 [John]: a hot bulb no longer dissolves when it is between the camera and Momiq (TreeLit: _Stays); old saves get the achievements they had
already earned; one skipped climb no longer costs the later achievements; an evening with cheat keys earns none (save field cheatedThisEvening); a build leaves no changed picture settings behind (Editor/KeptSettings) and a failed one no half-finished folder;
photographs and signs stay sharp on the quality level Low; the Windows check on GitHub also works after the studio's name has changed.
Checked again after all this: 11:30 PM first hit after 23.9 s standing still.
15. Dec 24, 2026 [John]: found photos fit narrow windows, and the subtitle plate tracks new line breaks while resizing. Verified in Unity, including simulated album navigation, three languages, and a large subtitle over white. The local 0.9.0 Windows ZIP was repaired and verified as an archive. See [Phase 10 preview](Playtest/PHASE10_PREVIEW.md) for the evidence and the remaining Windows and human checks.
16. Dec 24, 2026 [John]: preview builds now preserve the project version even when packaging with a different version, and restore materials after Unity flushes pending changes. Tested sequential Mac and Windows 0.9.1 builds, a final project save, and a standalone Mac launch. The first 1080p Mac sample averaged 50 FPS at 10 PM.
17. Dec 24, 2026 [John]: the 0.9.2 test build accepts `-benchmark <checkpoint order> <quality>`. It starts from a temporary profile, ignores input and stops after 45 seconds. The Mac player passed at 1080p from 10 PM, and saved game data stayed unchanged. High averaged 55 FPS and Low 58 FPS. The Windows ZIP passed CRC checks. The command and the remaining hardware checks are in the [Phase 10 report](Playtest/PHASE10_PREVIEW.md#repeatable-performance-test).
18. Dec 24, 2026 [John]: Steam preflight checks unsaved Unity assets and open scenes without saving them. In Unity 6000.3.30f1 it reported an unsaved change to GB_Glass, retained the edit in memory, and left every material file untouched.
19. Dec 24, 2026 [John]: captured six gameplay screenshots and a title reference in Unity. Exported app, shortcut and Mac icons for Steam. The [capture list](Store/SCREENSHOTS.md) records the sources and remaining artwork.
20. Dec 24, 2026 [John]: restoring a checkpoint clears stale jump, contact, grab-lockout and swat state. The gameplay camera resets its damping at the new spot. Tested the swat and checkpoint restore in Play Mode. In the floor-to-10 PM camera test, the largest sampled distance fell from 17.1 to 7.04 units. The Branch Reach check passed all 44 branch transitions and all 12 memories.
21. Dec 24, 2026 [John]: the existing Mac 0.9.2 preview also completed stationary 1080p High benchmarks at 8 PM (59 FPS average, 56 slowest 1%) and 11:30 PM (55 average, 30 slowest 1%). Both runs left the ordinary profile unchanged. (The 11:30 PM run ended before the dance and the chase began, so it says nothing about the heaviest scene; see point 22.)
Still to check: performance through the full evening, a full evening played by a person, and the Windows 1080p hardware target.
Dec 24, 2026 [John]: legacy profile migration now imports a missing save and missing settings independently, leaves existing files in place, and records completion. In Unity 6000.3.30f1 it passed fresh, partial, cloud-save, split-folder, interrupted, and reset cases using temporary profiles.
Dec 24, 2026 [John]: controller Menu and keyboard Escape now leave a rebind without changing the selected control. Malformed saved bindings fall back to the defaults. A Unity Play Mode check exercised cancellation, release handling, and a successful new binding saved to a temporary profile and loaded again. The localized prompts passed Check Translations.
Dec 24, 2026 [John]: autosave retries a failed write using unscaled time, including while the game is paused, and makes a final attempt when the game quits. In Unity Play Mode a blocked save folder caused a write to fail. Once the folder became available, the same pending progress was saved without another in-game event.
Dec 24, 2026 [John]: the Windows player targets Direct3D 11. Its release-mode build succeeded without warnings. Unity's automatic Windows settings included Direct3D 12 and produced 18 unsupported ray-tracing shader warnings on the Mac build host. A physical Windows run is still required.
22. Dec 25, 2026 [John]: a code review of the work since 0.9.0 found 20 points, all handled (20 confirmed by a second reader, 2 not). In the game: a save that another program holds for a moment is read again for up to a second, and one that can't be read is never written over before there is a copy (save.json.bad);
if the finished evening can't be saved, the last card says so, tries again every 2 s, and Jump goes on without saving; Start also cancels changing a keyboard key, and an unplugged gamepad gives the menu back; an evening with cheat keys earns nothing afterwards either (only saves older than v5 are looked through);
the memory card and two-line messages fit narrow windows; after a respawn the camera forgets how low it was allowed at the old place; `-benchmark 8` and higher start with the stories already heard, so 11:30 PM measures the dance and the chase. All tested by script in Play Mode with files of their own.
Dec 25, 2026 [John]: Mosh's face is drawn finely now (World/CatLook.Face.cs): round eyes with a painted iris and slit (Art/Textures/CatIris.png, delete it and rebuild to paint it again), dark rims, lids that really close, a nose with nostrils, a curved mouth, four round toes on each paw. Pictures only, no rule changed.
Dec 25, 2026 [John]: a second code review (two readers, one checker, 13 findings, all fixed). A save that another program holds for longer than a second no longer turns into an empty evening: the title says so, keeps trying (SaveSystem.Held), and "Continue" appears by itself; if a new evening
was begun meanwhile, memories, finished evenings and achievements come along. SafeFile never writes over a file it could not read before there is a copy, and copies never replace each other (.bad, .2.bad). Tested in Play Mode with held, freed and broken files. Mosh's mouth lies on the muzzle also from the side, and
his lids sink into the fur at the corners (seen from eight sides, eyes open and shut).
Dec 25, 2026 [John]: Store/ has five new screenshots (07 to 11) and drafts of all capsules and library pictures, made from one frame of the game; the list is Store/SCREENSHOTS.md. Achievements are NOT connected to Steam yet: the library and the app ID are missing.
Dec 25, 2026 [John]: version 0.9.3 (Mac and Windows, commit 73b1d29) is public: https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.9.3. The finished Mac app at 11:30 PM with the dance and the chase: 58 FPS on average, slowest 1% 56 (M1, 1920x1080 window, High, VSync).
23. Dec 25, 2026 [John]: the glass bauble at 9 PM, after version 0.9.3. a) The camera no longer jumps into the glass while Momiq swings and the player looks aside: the ball has the tag "Branch", so the Deoccluder ignores it (before: as near as
0.4 u in five of seven directions; now 5 u or more in six, once 3.4 u, and Momiq is in view from all sides). b) The leap off it: the forecast (Player/SwingLeap) counted a grab earlier than the game does, so he sometimes leapt too early and fell. Now both use
MomiqController.FindCatch, the forecast takes steps as long as the computer's frames, and he waits up to 7 s for the right moment (Leap Wait, was 4). Measured at 20, 30 and 60 pictures per second, aiming up to 20 degrees to either side: 23 of 24 leaps get up
(before: 20 of 24); the one left aims 20 degrees wrong. Branch_22 to 28 in 15 s, 5 jumps, none repeated. All level checks pass. Checked by script, not yet played by hand. In the public version since 0.9.4.
c) After a code review (4 findings, all confirmed and fixed): letting go of the movement key after Jump made him miss the branch every time (0 of 7), because in the air he looked and reached where he had faced on the cap. Now he keeps turning and reaching
where he leapt to (leapToward): 11 of 12 caught Branch_23 and one the side branch BaubleHanger beside it, at the same height; one more key press and he is up. The cap has the tag "Branch" as well (the camera still jumped because of it), and the ball
has its own material RM_BaubleGlass with the tree's shader, so the glass dissolves where it would hide Momiq (pictures from nine places, also from below). The cord inside the tinsel is a thin silver thread instead of a dark tube: it showed wherever the foil in front of Momiq dissolved.
d) The golden cones of the memories and the candies hid Momiq completely when they hung between him and the camera (seen on Branch_37 at 11:30 PM). They have the tree's shader now (RM_MemoryCone, RM_CandyPaper, RM_CandyFoil) and dissolve in front of him like the needles.
For things that hang near the way: use TreeMaterial, not Finish. Still(...) keeps them from swaying in the draught.
e) The bauble's gold cap did the same from the far side (found by the code review before 0.9.4). It is RM_BaubleCap now, with "Wood" switched on: only what really covers him dissolves, and the cap he holds on to stays solid.
24. Dec 25, 2026 [John]: a trailer draft of 44 seconds, filmed in the game by script: Store/Trailer, the scenes and words are listed in Store/SCREENSHOTS.md. Its words are suggestions for Abduraim. It is not uploaded anywhere. The Windows version of 0.9.3 passed the startup check on GitHub.
25. Dec 25, 2026 [John]: version 0.9.4 (Mac and Windows, commit f49fda9) is public: https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.9.4. The finished Mac app at 11:30 PM: 59 FPS on average, slowest 1% 56; at 9 PM 58 and 56. The Windows version passed the startup check on GitHub. A code review (two readers, one checker) of
everything since 0.9.3 found one point, the gold cap above. The very first run of a brand-new app lost 2 to 3 s at 9 PM, see point 26.
26. Dec 25, 2026 [John], after 0.9.4: the first start on a new computer. The graphics card prepared every new thing in the middle of the game (six stops of 0.1-0.4 s), and the first text with a line break made macOS search all its fonts (0.34 s in Font.CacheFontForText,
because a line break is in no font). World/GraphicsReady does both while the scene loads: +3 s at the first start, 0.03 s later. Its lists (Settings/Graphics, one per computer type and quality) are made by Editor/GraphicsRecorder, menu Tools > Twelve Chimes > Graphics:
build the recorder (a development version, never give it to anybody; start it without network, because it opens a port and macOS asks), run it with "-benchmark 5 High -seconds 15 -trace <folder>" at several hours and in all three qualities, then collect. Do it again after changing shaders, many
materials or picture settings; old lists do no harm. There are lists for Mac only: Windows needs a PC. Measured with fresh copies: 48 to 57 FPS at 9 PM, no stop after loading in 4 of 5 new starts, in one a stop of 0.12 s. The test log writes "stop" for every picture over 0.1 s. "-seconds" sets the length of a benchmark.
To imitate a new computer: copy the app, change CFBundleIdentifier in its Info.plist, sign it again (codesign -s -). To name a slow moment: start the recorder with -profiler-enable -profiler-log-file and read it in the Profiler.
The disk of John's Mac is nearly full: check it before every rebuild and never build a finished app with less than 2 GB free. Most of the missing space is memory that the Mac parks on the disk: closing Unity freed 2.6 GB, and opening an empty scene before a build another 1 GB.
27. Dec 25, 2026 [on the branch release/itch]: noticing was too fast (a player: "the family notices immediately"). Why, what changed and the numbers before and after: Playtest/NOTICING.md. In short: every warning lasts 1 s (0.7 s after a crash or a ringing glass), a look starts softly
(WatcherTuning: Focus Time), the eye icon opens and grows with the warning (Watcher.Warns), Grandma notices nothing before the look itself, a look that is still going on after a catch doesn't count (Watcher.ResetSuspicion), 1 s of peace after the pause menu (at most once in 10 s), a warning also shows while the tree shakes at 11 PM, and a look during the shake starts softly again after it, and Laylo is 1.6 instead of 2.5 times as fast close up.
The guest, the dancers and Laylo look a little longer in return. The look speed in the settings goes down to 20% (was 40%). The numbers were changed in the Settings assets and in the code defaults alike. Playtest/measure_noticing.py measures it without Unity.
Written on a computer without Unity: NOT compiled and NOT played yet; two code reviews by reading only. First thing to do in Unity: open the project, read the Console, build the grey box, Check Branch Reach, Check Translations, then play 7 PM and 10 PM.
28. Dec 25, 2026 [on the branch release/itch]: a free version for itch.io is prepared, nothing is online. Editor/ItchBuild (Tools > Twelve Chimes > Build itch.io > Check / Mac / Windows) makes 0.9.5 without test tools and shares its checks with SteamBuild (MissingInProject, Make). It uses the names
"Twelve Chimes" / "Twelve Chimes" and io.itch.twelvechimes only while it builds; Core/OldSaves brings those saves into a later Steam version. Then `bash Store/itch/pack.sh 0.9.5` makes and checks both archives (tried on a made-up build). The page, field by field, and what has to happen first: Store/itch/ITCH_PAGE.md.
Not compiled and not built yet: Unity and Momiq's model files are missing on that computer.

## Code rules
- Small focused MonoBehaviours, [SerializeField] private fields with [Tooltip], no magic numbers.
- Tunable numbers in ScriptableObjects (Settings/MomiqTuning.asset, WatcherTuning.asset)
  so John can tweak feel without code.
- No unnecessary packages. Comment the "why", not the "what".
- After writing scripts, list: files created, which GameObject each goes on,
  and every Inspector field to set.
