# Twelve Chimes Phase 3 preview · 0.3.0

The preview covers 7 PM through the 9 PM Glass belt and ends at the placeholder star. The January 31, 2027 playtest gate still uses the original Phase 1 build and its [playtest kit](PLAYTEST_KIT.md).

## Build

Open the existing `TwelveChimes` project in Unity 6000.3.30f1. Choose **Tools → Twelve Chimes → Build Phase 3 Preview → Mac** or **Windows**. The output goes to `TwelveChimes/Builds/Phase3_<date>/`. The preview uses the usual save location and can load v1 checkpoint saves. On Windows, extract the entire ZIP before opening `Twelve Chimes.exe`.

## Verification

- Unity's branch reach checker passed all 27 transitions on the saved scene. The Branch_22 → Branch_23 gap needs the bauble swing. A straight jump and a release without pumping both fall short.
- An isolated Play Mode run advanced the clock from 7 PM to 9 PM, activated all four human watchers, and woke Mosh. Knocking down the upper candy drew Mosh and startled all four humans. A scripted pounce reached Momiq and swatted him.
- The mirror opened and closed when its input state changed near the bauble. A separate Metal check confirmed that its 256 × 256 render texture contained an image. The physical Q and left-bumper input still needs a hands-on pass.
- Yaltiroq started when Momiq entered the trigger. A respawn interrupted the conversation, revisiting restarted it, and completing it persisted across reload. The earlier save migration check also restored a v1 checkpoint.
- Touching the star fired the goal event. The playtest summary now reports the star's actual center height (93.9 units in this scene).
- Both release builds succeeded. The Mac app passed signature verification and contains Intel and Apple silicon slices. The Windows x64 build was packaged as a ZIP and passed an archive integrity check.

## Still to verify

- Play a full climb with keyboard and gamepad, including the bauble release timing, mirror image, warning sounds, and an unassisted cat hunt. The automated run used checkpoint jumps and staged interactions.
- Run the Windows preview on a GTX 1060-class PC at 1920 × 1080 with Grandma, Mom, Guest, Laylo, and Mosh active. Check frame times at 9 PM during the candy distraction, pounce and mirror view. The target is 60 FPS (16.7 ms per frame).
- Collect the outstanding Phase 2 play feedback. The grey-box still uses placeholder sounds and poses. The off-screen kitchen voices and Mom's visible phone reaction remain open.
