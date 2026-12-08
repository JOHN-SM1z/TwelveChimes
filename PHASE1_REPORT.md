# Phase 1 grey box: report and how to play it

Status on Dec 8, 2026: **all 10 Phase 1 items are built.** The scene builds itself in one
click, compiles with zero errors, and the main mechanics were tested in Play mode with simulated
key presses (details below). It has **not** been played by a human with a real keyboard or
gamepad yet. That is the next step.

This file replaces `PHASE1_STEP1_SETUP.md`. You no longer build anything by hand.

---

## 1. Open and play (about 2 minutes)

1. Open **Unity Hub**, then click **TwelveChimes**.
2. In the **Project** window, open `Assets/_Project/Scenes/` and double-click **Stage1_UnderTree**.
3. Click the **Game** tab, then press **Play** (▶ at the top).
4. Click once inside the Game view. The mouse cursor locks so the mouse turns the camera.
5. Press **Esc** to get the cursor back. Press **Play** again to stop.

If the scene is ever broken or missing, use the menu **Tools → Twelve Chimes → Build Stage 1 Grey Box**.
It rebuilds the whole scene from scratch. Your tuning numbers are kept, but hand changes to the
scene are lost.

## 2. Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | W A S D | left stick |
| Look | mouse | right stick |
| Run | hold Left Ctrl | click left stick |
| Jump | Space | A / Cross |
| Grab / let go | E or right mouse button | RT |
| Freeze | hold Left Shift | LT |
| Debug numbers | F1 | |

## 3. What you should see (test checklist)

1. **Start:** a white capsule (Momiq, red nose = front) on the floor. The tree and three gift
   boxes are ahead. Grandma (purple) sits in her armchair far behind you.
2. **Grandma's loop:** you hear fast clicking (her knitting). **When the clicks stop**, she is
   about to look. Then she looks at the tree for 2–5 seconds, and the clicks start again.
3. **Eye icon (top centre):** closed while she is calm. It opens and fills while she notices you,
   turns yellow and pulses when suspicious, and turns red when you are caught.
4. **Freeze:** hold Left Shift when the clicks stop. Momiq darkens slightly and pulses. While
   frozen, her eye bar goes **down**.
5. **Caught:** keep walking while she looks. The bar fills, the screen fades to black, a message
   says she saw you, and Momiq is back at the last checkpoint.
   *Standing still without freezing also slowly fills the bar (30%). Only Freeze is truly safe.*
6. **Climb the gifts:** jump onto the small red box, then the blue one, then the gold one.
   A **"Checkpoint"** message appears on the gold box.
7. **First branch:** stand on the gold box under the green branch and press **E** (or jump and
   hold E). Momiq hangs. A **grip ring** appears and empties. A / D slide along the branch.
   W or Space climbs on top.
8. **Grip:** hang until the ring empties. It turns orange and pulses when low, then Momiq drops.
   He cannot grab again until he has stood on something for about a second (grip back to 20).
9. **Up the tree:** each branch is a bit higher and a little further round the trunk. Walk to
   the **trunk end** of the branch you stand on, face the next one, jump and hold E.
10. **Second checkpoint** is on Branch_09, the 10th branch (halfway up). **The star** (yellow ball) is on the last
    branch at about 68 u. Touching it shows "You touched the star!".
11. **F1** shows Momiq's state, grip, height, checkpoint, Grandma's suspicion and phase, and FPS.

## 4. What was tested, and how

Tested by me in Play mode, driving the game with simulated key presses:

| Test | Result |
|---|---|
| Scene starts with no errors; Momiq lands on the floor | ✅ |
| Grandma cycles Knitting → warning → Looking → Knitting | ✅ |
| Walking while she knits: she sees nothing (visibility 0%) | ✅ |
| Walking while she looks: suspicion rises (~26 per s at that distance) | ✅ |
| Holding Freeze while she looks: suspicion falls (21 → 5 in 1 s) | ✅ |
| Grab the first branch from the gold gift (E) | ✅ (after a fix, see below) |
| Grip drains 8/s hanging, 12/s hanging + frozen | ✅ (16.4 in 2 s, 12.4 in 1 s) |
| Shimmy A / D along the branch at 1.5 u/s | ✅ |
| Climb up onto the branch; grip refills at 25/s standing | ✅ |
| Grip runs out → drop, grabbing blocked, lands on the gift, refills, grabbing allowed again | ✅ |
| Caught → fade, back to the best checkpoint, grip 100, suspicion 0 | ✅ |
| Gold gift checkpoint registers | ✅ |
| Every branch can be reached from the one below (automatic check, all 19 pairs) | ✅ |

### Problems found and fixed during testing

1. **Tuning links saved empty.** The scene builder loaded the settings assets before creating
   the new scene, and creating the scene unloaded them. Fixed by creating the scene first.
2. **Couldn't grab a branch overhead.** The rule "ignore surfaces facing down" also rejected the
   underside of a round branch, which is exactly what you hit when reaching up. That rule now
   applies only to flat surfaces (box bottoms). `CLAUDE.md` was updated to match.
3. **Branches were out of reach.** My addendum said to turn each branch ~35° round the trunk.
   That only checked height, not sideways distance: at 35° the next branch is reachable only
   right against the trunk. Changed to ~15° (13–17°). `SPEC_ADDENDUM.md` C5 explains why.
   The new menu item **Tools → Twelve Chimes → Check Branch Reach** measures this on the real
   colliders whenever you move branches.

### Not verified yet

- **Real hands on real controls.** Camera feel, jump timing, how hard the branch-to-branch
  jumps feel, and whether the clicks are loud enough were not judged by a person.
- **Gamepad.** The bindings are set up, but no gamepad was connected.
- **The full climb to the star in one go**, and the "fell with nothing below → respawn" safety net.
- **Camera near branches.** A Deoccluder pulls the camera in front of branches, but it wasn't watched in play.
- **Performance** on a GTX 1060 class PC (only a Mac was used).

## 5. Where things are

| What | Where | On which object |
|---|---|---|
| Feel numbers (speeds, jump, grip) | `Settings/MomiqTuning` | asset: click it, edit in Inspector |
| Grandma's sight and suspicion numbers | `Settings/WatcherTuning` | asset |
| Grandma's timing (knit / warning / look) | `Settings/GrandmaTuning` | asset |
| Controls | `Settings/MomiqControls` | asset |
| `MomiqInput`, `MomiqController`, `MomiqFreezeVisual`, `GripSystem` | `Scripts/Player/` | **Momiq** |
| `Watcher`, `GrandmaBehaviour` | `Scripts/Watchers/` | **Grandma** |
| `Checkpoint` | `Scripts/Core/` | **CP0_Start**, **CP1_LargeGift**, **CP2_Branch09** |
| `Goal` | `Scripts/Core/` | **Star** |
| `CheckpointManager`, `DebugOverlay` | `Scripts/Core/`, `Scripts/Debug/` | **Systems** |
| `GameEvents` | `Scripts/Core/` | nothing (static events) |
| `GripRingUI`, `SuspicionUI`, `HudMessageUI` | `Scripts/UI/` | **HUD → GripRing**, **HUD → SuspicionBar**, **HUD → Message** |
| Scene builder, branch reach check | `Scripts/Editor/` | nothing (menu items under **Tools → Twelve Chimes**) |

All Inspector fields are filled in by the builder. To tweak feel, change numbers in the three
tuning assets. **Changes made in Play mode are kept for assets**, so note what you changed.

## 6. Next: the January playtest gate

Per `CLAUDE.md` and the spec, Phase 2 (art, story, cat, lights, saves) starts **only after
5 new players have tried this grey box by Jan 31, 2027 and enjoyed the freeze-climb.**
The playtest protocol is in `SPEC_ADDENDUM.md` (C8).
