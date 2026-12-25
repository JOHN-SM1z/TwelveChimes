# What is left · December 25, 2026

Checked against the project itself (scene, code, assets), the spec PDF, `SPEC_ADDENDUM.md` and the test reports. The game can be finished from the first jump to the ending, with the keyboard alone or with a gamepad alone (both played by a script, not by a person).

**On the branch `release/itch` (December 25), not in any app yet:** the family notices Momiq less suddenly ([what and why, with numbers](Playtest/NOTICING.md)), and everything for a free release on itch.io is prepared ([the page and the steps](Store/itch/ITCH_PAGE.md)). It was written on a computer without Unity and without Momiq's model files. **It has not been compiled, checked in Unity or played.**

The newest version is **0.9.4 for Mac and Windows** (December 25), public on [GitHub](https://github.com/JOHN-SM1z/TwelveChimes/releases/tag/v0.9.4). It still has the cheat keys and the old, fast noticing. In the finished Mac app the heaviest moment, 11:30 PM with the dance and Mosh's chase, runs at 59 FPS on John's M1 (slowest 1%: 56). See [the Phase 10 preview and verification report](Playtest/PHASE10_PREVIEW.md) for the build locations, archive checks, Mac player measurements, and the command for a repeatable Windows benchmark. The hands-on, physical Windows, and original Phase 1 playtests are still open.

## 1. Missing, or only a stand-in

| What | Now |
|---|---|
| **Sounds** | All 50 sound slots are empty. The game makes its own simple sounds, balanced by measurement: nothing crackles, and nothing covers Grandma's warning (December 24). New, December 23 and 24: Momiq's steps, jumps, landings and hands, the room's hum, the wind at the window, the creaking tree. |
| **Voices** | 103 lines of text to record, none recorded. |
| **Music** | A simple music box waltz that grows with every hour (new, December 24), and the drum for the dance. Planned: a real theme with music box, doira and strings. |
| **Pictures and shapes** | Light, window, tree, room, the family and Mosh look real now (new, December 23 and 24), and the tree is a full fir from across the room. Mosh got a finely drawn face on December 25. All of it is made by code, not by an artist. |
| **People and Mosh** | They walk, sit, knit, clap and dance, and they have new faces with real eyes that talk, blink, smile and look sad (new, December 24). The talking ornaments have faces that move, too. |
| **Memory pictures** | Each of the twelve memories has a family photograph now (new, December 24), taken in the game's own room and aged by code. An artist can replace any of them. Each one has its own quiet sound, made by code (new, December 24). |
| **Languages** | The whole game can be played in English, Uzbek and Russian (new, December 24): Settings, first row. All Uzbek and Russian texts are drafts: somebody in the family has to read them. How to correct them: `LANGUAGES.md`. |
| **Length** | Planned: 2 to 3 hours. A script climbs the whole tree in about 4 minutes, plus the stories. A first-time player may need 30 to 60 minutes (a guess). |
| **Guests** | 1 of 3 (planned that way until the launch plan is chosen). |
| **Story scenes** | The wish, the phone call and the ending. Planned: about 8. |
| **Menus and signs** | New look on December 24: a title picture with the lit tree, own letters, a small clock, readable eyes and subtitles. New pages: Picture (quality, size, brightness and more) and Credits. |
| **Steam** | The whole way to a release is written down in `STEAM_RELEASE.md`. Ready: icon, credits, picture settings, a version without cheat keys, eleven screenshots, drafts of all capsules and library pictures, the icon exports, a 44-second trailer draft ([Store](Store/SCREENSHOTS.md)) and the page's texts ([drafts](Store/STORE_PAGE.md)). Still open: the studio name, the Steam account, the family's word on the trailer, the store page review, and the code that tells Steam about the eight achievements (it needs the app ID). |
| **Texts** | All lines, names and years are drafts for Abduraim. |

## 2. Built, but never played by hand

- The new noticing and the eye that opens with every warning (December 25, branch `release/itch`): not even in Unity yet
- The glass bauble and the mirror (9 PM), Laylo and the guest. Better since 0.9.4: a calmer camera, a leap that no longer misses when the key is let go early, and glass, cones and candies that turn see-through in front of Momiq. Newer than 0.9.4: no more short stops when the game runs on a Mac for the first time
- Lights and heat (10 PM), the dance and both cat chases (11 PM)
- The room detour at 8 PM, which every player must take
- The twelve chimes and the ending
- Menus, changed keys, assist options, the twelve memories and the album
- The new opening, in which Laylo kneels and whispers her wish, and the new faces (December 24)
- The hand that picks Momiq up, the music box, the new pictures of the ending and the twelve photographs (December 24)
- The calmer camera, the new title and menus (December 24). A scripted checkpoint restore confirmed the camera stays on Momiq as it resets at the destination.
- The new catching, the hint line and Momiq's new weight (December 23)

Scripts say that all of it works. They can't say whether it is fun.

## 3. Only people can do this

1. **Play the evening once** and write down what feels wrong (John, then Abduraim).
2. **The playtest until January 31:** five people who don't know the game, with the Phase 1 build and `Playtest/PLAYTEST_KIT.md`.
3. **Try it on a Windows PC** with a screen and sound, if possible with a GTX 1060, and with a real gamepad.
4. **Record** Grandma's knitting needles and the family's voices.
5. **Ask the family** what Uzbek TV shows at midnight, check the lines, names and years, and read the Uzbek and Russian texts (`LANGUAGES.md`).
6. **Say** how the studio is called, and whether both names on the Credits page are written correctly.
7. **Decide:** launch on November 16, 2027 with less (it can join the Winter Sale; December 2 can't), or in 2028 with everything · is Grandpa alive · is the wall carpet too safe.
8. **itch.io:** both agree, whose account, and the last clicks (`Store/itch/ITCH_PAGE.md`).
9. **Steam:** account and fee ($100), tax form, store page. Every step and date is in `STEAM_RELEASE.md`.

## 4. What holds up a release on itch.io

| | Holds it up? |
|---|---|
| Unity and Momiq's model files on the computer that builds; the checks in Unity | **Yes.** Without them there is no 0.9.5 |
| John and Abduraim agree, and whose account | **Yes** |
| One person plays it from the title to the ending | **Yes.** Nobody ever has |
| Started once on a real Windows PC | **Yes** for the Windows archive. The Mac archive can go first |
| New screenshots from 0.9.5 | **Yes.** Three of the old ones are no longer true |
| Where Momiq's 3D model comes from | **Yes.** It must be allowed, and it belongs into the credits |
| Voices, real music, a real gamepad | No, if the page says so (it does) |
| Uzbek and Russian read by the family | No, if the page calls them drafts (it does) |
| Studio name, Steam account, achievements on Steam | No |
| The playtest with five people until January 31 | No. But a public release shows the game to people before it is known whether freezing is fun |
