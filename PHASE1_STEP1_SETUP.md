# Phase 1 — Step 1 & 3: Set up Momiq and test him

Scripts are already in the project and compile with **zero errors**:

| File | What it does | Goes on |
|---|---|---|
| `Settings/MomiqControls.inputactions` | All controls (keyboard, mouse, gamepad) | (asset, used by MomiqInput) |
| `Scripts/Player/MomiqTuning.cs` | Every feel number, editable in the Inspector | (asset you create in Part B) |
| `Scripts/Player/MomiqInput.cs` | Reads the controls | **Momiq** |
| `Scripts/Player/MomiqController.cs` | Walk, run, jump, grab, hang, shimmy, climb, freeze | **Momiq** |
| `Scripts/Player/GrabHold.cs` | The branches and box edges Momiq hangs from | (used by the controller, not added to anything) |
| `Scripts/Player/MomiqFreezeVisual.cs` | Darkens Momiq and pulses him while frozen | **Momiq** |

All paths below start with `Assets/_Project/`. Take your time. If anything looks different from what is written, stop and tell me what you see.

---

## Part A — Open the project (once)

1. Open **Unity Hub**.
2. Click **Projects** on the left, then the arrow next to **Add**, then **Add project from disk**.
3. Choose the folder **ARCHA → TwelveChimes** and click **Open**.
4. Click **TwelveChimes** in the list. Unity opens. The first time takes a minute or two.
5. If a window titled **Unity Editor Software Terms** appears, read it and click **Accept and Continue** if you agree.

## Part B — Layers, tags and the tuning asset (once)

**Layers**
1. Top menu: **Edit → Project Settings…** On the left, click **Tags and Layers**.
2. Open **Layers**. Type these names into the empty boxes:
   - **User Layer 8**: `Climbable`
   - **User Layer 9**: `Watcher`
   - **User Layer 10**: `Momiq`
   - **User Layer 11**: `Obstacle`

**Tags**
3. Open **Tags** and click **+** four times, adding: `Branch`, `Bauble`, `Checkpoint`, `Goal`.
4. Close the Project Settings window.

**Tuning asset**
5. In the **Project** window (bottom), open the folder `Assets/_Project/Settings`.
6. Right-click in the empty space → **Create → Twelve Chimes → Momiq Tuning**. Name it `MomiqTuning` and press Enter.
7. Click it. In the **Inspector** (right), check that **Climbable Layers** says `Climbable`. If it says `Nothing` or something else, click it and tick only **Climbable**.

## Part C — A small test scene

1. **File → New Scene**. Choose **Basic (URP)** and click **Create**.
2. **File → Save As…** Go to `Assets/_Project/Scenes`, name it `Test_Momiq`, and click **Save**.

**Floor**
3. **GameObject → 3D Object → Plane**. Rename it `Floor`. (Select it, press **Enter** on Mac, type, press Enter.)
4. In the Inspector set **Position** 0, 0, 0 and **Scale** 10, 1, 10.
5. At the top of the Inspector, set **Layer** to `Obstacle`. If Unity asks about children, click **No, this object only**.

**Low branch** (you can grab it while standing under it)

6. **GameObject → 3D Object → Capsule**. Rename it `Branch_Low`.
7. Set **Position** 0, 2.6, 4. **Rotation** 0, 0, 90. **Scale** 1, 4, 1.
8. Set **Layer** to `Climbable` and **Tag** to `Branch`.

**High branch** (you reach it by jumping from the top of the low branch)

9. Right-click `Branch_Low` in the Hierarchy → **Duplicate**. Rename the copy `Branch_High`.
10. Set its **Position** to 0, 5.6, 5.5. Keep the rotation and scale.

**Gift box** (tests grabbing the edge of a box)

11. **GameObject → 3D Object → Cube**. Rename it `Gift`.
12. Set **Position** -6, 1.25, 4 and **Scale** 3, 2.5, 3.
13. Set **Layer** to `Climbable`.

## Part D — Build Momiq

**Material**
1. In the Project window, open `Assets/_Project/Art`. Right-click → **Create → Material**. Name it `M_Momiq`.
2. Select it. In the Inspector, click the white box next to **Base Map** and pick a bright red.

**The Momiq object**
3. **GameObject → Create Empty**. Rename it `Momiq`.
4. Set **Position** 0, 0.1, 0. Set **Layer** to `Momiq` and choose **Yes, change children** if asked.
5. In the Inspector, click **Add Component**, type `Character Controller` and press Enter. Set:
   - **Slope Limit** 45
   - **Step Offset** 0.3
   - **Skin Width** 0.04
   - **Min Move Distance** 0
   - **Center** 0, 0.9, 0
   - **Radius** 0.4
   - **Height** 1.8

**Body**
6. Right-click `Momiq` in the Hierarchy → **3D Object → Capsule**. Rename the new child `Visual`.
7. Set the child's **Position** 0, 0.9, 0 and **Scale** 0.8, 0.9, 0.8.
8. In its Inspector, find **Capsule Collider**, click its **⋮** menu → **Remove Component**.
   This is important: Momiq must not collide with his own body.
9. Drag `M_Momiq` from the Project window onto `Visual` in the Hierarchy.

**Nose** (so you can see which way he faces)

10. Right-click `Visual` → **3D Object → Cube**. Rename it `Nose`.
11. Set **Position** 0, 0.3, 0.5 and **Scale** 0.3, 0.15, 0.3. Remove its **Box Collider** the same way as step 8.

**Scripts** (select `Momiq` again)

12. **Add Component** → `Momiq Input`. Drag `Settings/MomiqControls` into its **Controls** box.
13. **Add Component** → `Momiq Controller`. Drag `Settings/MomiqTuning` into **Tuning**. Leave **Camera Transform** empty.
14. **Add Component** → `Momiq Freeze Visual`. Fill in:
    - **Controller**: drag `Momiq` (from the Hierarchy) into it.
    - **Tuning**: drag `MomiqTuning` into it.
    - **Visual Root**: drag `Visual` into it.
    - **Renderers**: click **+** twice, then drag `Visual` into the first box and `Nose` into the second.

## Part E — Camera

1. **GameObject → Cinemachine → Targeted Cameras → FreeLook Camera**.
2. With the new **FreeLook Camera** selected, drag `Momiq` into **Tracking Target** (top of the CinemachineCamera component).
3. In **Orbital Follow**, set **Orbit Style** to `Sphere` and **Radius** to `7`.
4. **File → Save** (Cmd+S).

---

## Part F — Test in Play mode

Press **▶ Play** (top centre). Click once inside the Game view so the mouse is captured. **Esc** frees the mouse.

| # | Do this | You should see |
|---|---|---|
| 1 | Hold **W A S D** | Momiq walks and turns to face where he goes. The camera follows. |
| 2 | Hold **Left Ctrl** while walking | He runs, clearly faster. |
| 3 | Move the mouse | The camera orbits around Momiq. W always means "away from the camera". |
| 4 | Press **Space** | He jumps about his own height and lands softly. |
| 5 | Walk off the edge of the gift box (after climbing it) and press Space just after | The jump still works (coyote time). |
| 6 | Stand under **Branch_Low** and press **E** | He snaps to hanging under the branch, facing it. |
| 7 | While hanging, hold **A** / **D** | He shimmies along the branch slowly and stops before the end. |
| 8 | While hanging, press **W** or **Space** | He pulls himself up and stands on top of the branch. |
| 9 | Hang again, then press **S** or **E** | He lets go and drops. |
| 10 | On top of Branch_Low, face Branch_High, jump while **holding E** | He catches Branch_High in the air. |
| 11 | Walk into the **Gift** box and press E | He hangs on its top edge. W climbs onto it. |
| 12 | Hold **Left Shift** while walking | He stops dead, turns darker and pulses slowly. No key moves him. |
| 13 | Hold **Left Shift** while hanging | He stays still on the branch, dark and pulsing. A/D/W/S do nothing. |
| 14 | Jump, then hold **Left Shift** in mid-air | He falls straight down like a dropped ornament, with no steering. |
| 15 | Let go of Shift | He returns to normal colour and can move again. |
| 16 | Plug in a gamepad (optional) | Left stick moves, right stick looks, **A** jumps, **RT** grabs, **LT** freezes. |

**Seeing the grab checks:** stop Play, select `Momiq`, and look in the Scene view. Two cyan circles show where his hands reach: one forward, one upward. While hanging, a pink line shows the branch he holds.

**Tuning feel:** select `Settings/MomiqTuning` and change numbers, even during Play mode. Changes made during Play mode stay after you stop, because it is an asset. Try Walk Speed, Jump Height, Shimmy Speed.

## If something goes wrong

- **Red error in the Console** (Window → General → Console): copy the whole first red line and paste it to me.
- **"Controls field is empty"** or **"Tuning field is empty"** in the Console: redo Part D step 12 or 13.
- **E does nothing under a branch**: check that the branch's Layer is `Climbable` and that MomiqTuning's Climbable Layers says `Climbable`.
- **Momiq falls through the floor**: check that the Floor still has its Mesh Collider, and that Momiq's position starts above 0.

When everything in Part F works, tell me. I'll save it in git and start Step 2 (GripSystem).
