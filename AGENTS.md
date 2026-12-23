# Twelve Chimes

This repository contains the existing Unity 6.3 LTS project in `TwelveChimes/`. Open it with the version pinned in `TwelveChimes/ProjectSettings/ProjectVersion.txt`. Game assets, scripts, settings, and the main scene live under `TwelveChimes/Assets/_Project/`.

## Resume work

- Read the current phase in `CLAUDE.md` for the approved scope and project conventions. Use `SPEC_ADDENDUM.md` for design corrections and the playtest criteria.
- Check `Playtest/PHASE7_PREVIEW.md` for the latest verification status (the reports for Phases 3 to 5 are older). It covers Phases 6 and 7, with a Mac and Windows preview. The hands-on climb, the first start on a Windows PC and the target-PC performance check are still open. Keep the separate Phase 1 playtest gate on its original build.
- Preserve existing local changes. Inspect Git status before editing and keep unrelated Unity asset, material, and project settings changes out of task commits.

## Unity checks

- Open `Assets/_Project/Scenes/Stage1_UnderTree.unity` for gameplay checks. Use **Tools → Twelve Chimes → Check Branch Reach** after changing branches or grab behavior.
- Never edit `Stage1_UnderTree.unity` by hand: the grey-box builder overwrites it. After pulling, run **Tools → Twelve Chimes → Build Stage 1 Grey Box**, and **Tools → Twelve Chimes → Check Branch Reach** if the level changed (rule 6 under "Taking turns" in `CLAUDE.md`).
- Record how each feature was verified and distinguish automated checks from hands-on and target-hardware checks.
