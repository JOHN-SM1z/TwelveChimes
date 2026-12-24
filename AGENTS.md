# Twelve Chimes

This repository contains the existing Unity 6.3 LTS project in `TwelveChimes/`. Open it with the version pinned in `TwelveChimes/ProjectSettings/ProjectVersion.txt`. Game assets, scripts, settings, and the main scene live under `TwelveChimes/Assets/_Project/`.

## Resume work

- Read the current phase in `CLAUDE.md` for the approved scope and project conventions. Use `SPEC_ADDENDUM.md` for design corrections and the playtest criteria.
- Check `WHATS_LEFT.md` and Phase 9 in `CLAUDE.md` for the latest status. `Playtest/PHASE8_PREVIEW.md` is the report of the newest playable app (0.8.0, Mac and Windows); it has nothing from Phase 9 yet. The hands-on climb, the first start on a Windows PC and the target-PC performance check are still open. Keep the separate Phase 1 playtest gate on its original build.
- `STEAM_RELEASE.md` is the release guide: account, tax, store page, dates, costs, and who does what.
- Preserve existing local changes. Inspect Git status before editing and keep unrelated Unity asset, material, and project settings changes out of task commits.

## Unity checks

- Open `Assets/_Project/Scenes/Stage1_UnderTree.unity` for gameplay checks. Use **Tools → Twelve Chimes → Check Branch Reach** after changing branches or grab behavior.
- Never edit `Stage1_UnderTree.unity` by hand: the grey-box builder overwrites it. After pulling, run **Tools → Twelve Chimes → Build Stage 1 Grey Box**, and **Tools → Twelve Chimes → Check Branch Reach** if the level changed (rule 6 under "Taking turns" in `CLAUDE.md`).
- Record how each feature was verified and distinguish automated checks from hands-on and target-hardware checks.
