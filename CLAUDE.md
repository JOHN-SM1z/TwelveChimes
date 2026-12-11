# Twelve Chimes — Project Brief for Claude Code

## Who you are working with
- John, solo developer, NON-technical, new to Unity and C#.
- He builds the whole game alone.
- Always give exact, numbered Unity Editor steps (which menu, which button, which field, which value).
- One feature at a time. After each feature: tell him how to test it in Play mode and what he should see.
- If he pastes an error, find the root cause; never hide errors or disable code to "make it work".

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
- Tree ≈ 120 units tall. Branches = capsule colliders along their spine.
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

## Code rules
- Small focused MonoBehaviours, [SerializeField] private fields with [Tooltip], no magic numbers.
- Tunable numbers in ScriptableObjects (Settings/MomiqTuning.asset, WatcherTuning.asset)
  so John can tweak feel without code.
- No unnecessary packages. Comment the "why", not the "what".
- After writing scripts, list: files created, which GameObject each goes on,
  and every Inspector field to set.
