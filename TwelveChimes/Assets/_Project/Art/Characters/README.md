# Momiq's model and moves

The model and its ten moves come from Mixamo. They may be used in the game, but the raw files should not be passed on, and this
repository is public. So the `.fbx` and `.png` files are **not** here (see `.gitignore`). Everything else is: their
import settings (`.meta`), the material and the Animator Controller.

Without the files the game still runs, and Momiq is the grey capsule.

## Getting the files

1. Close Unity.
2. Ask John or Abduraim for the files and put them in `Assets/_Project/Art/Characters/Momiq/` with exactly these names:

| File | Mixamo name |
|---|---|
| `Momiq.fbx` | the character, "FBX for Unity", with skin |
| `texture_pbr_20250901.png` | his texture, which Unity took out of `Momiq.fbx` |
| `Momiq@Idle.fbx` | Breathing Idle |
| `Momiq@Walk.fbx` | Walking |
| `Momiq@Run.fbx` | Running |
| `Momiq@Jump.fbx` | Jump |
| `Momiq@BigJump.fbx` | Big Jump |
| `Momiq@Fall.fbx` | Falling |
| `Momiq@HangIdle.fbx` | Hanging Idle |
| `Momiq@ShimmyLeft.fbx` | Left Shimmy |
| `Momiq@ShimmyRight.fbx` | Right Shimmy |
| `Momiq@ClimbUp.fbx` | Freehang Climb |

3. Before opening Unity, run `git status`. If any `.meta` file in that folder shows as deleted (Unity removes them when it is
   opened without the files), bring them back with `git checkout -- TwelveChimes/Assets/_Project/Art/Characters`.
4. Open Unity.

Without the files, don't commit the scene, the prefab or deleted `.meta` files: that would unlink the model for everyone.

## Changing a move

- How the moves look (pace, blending, hands): `Settings/MomiqAnimationTuning.asset`.
- Which part of a clip is used: the `Moves` list in `Scripts/Editor/MomiqModelSetup.cs`. Raise `Version` there, then run
  **Tools > Twelve Chimes > Set Up Momiq's Model**.
