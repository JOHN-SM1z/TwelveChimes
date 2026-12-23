using System.Collections.Generic;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// The twelve memory ornaments (Phase 4 item 7 built 1968, Phase 7 the others). Each hangs on a dead-end side branch,
    /// level with the next branch but on the other side of the spiral. Only 1992 stands in Grandma's cabinet (Phase 8). Called from Build in Stage1GreyboxBuilder.cs.
    /// The lines are placeholders, only written when an asset is new: change them in Settings/Dialogue.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const float MemoryBranchTurn = -20f;    // the side branch's angle past the branch it is reached from (degrees)
        private const float MemoryBranchLength = 9f;
        private const float MemoryDistance = 5.5f;      // along the side branch from the trunk
        private const float MemorySide = 0.5f, MemoryUp = 0.8f; // clipped to the side, so he can walk past
        private const float MemoryWidth = 0.8f, MemoryLength = 1.3f;

        private struct MemoryPlace
        {
            public int year, fromBranch;
            public bool afterKosmonavt; // dark until he has told his secret
            public bool inCabinet; // no side branch: it stands among the albums, on the detour that starts at fromBranch
            public string title;
            public (string who, string text)[] lines;
        }

        // Up the tree they go from the first years to today. Only 1979 and 1980 are higher up: Kosmonavt tells his secret about
        // that winter under Branch_36, and neither memory may give it away. None above Branch_41: at midnight nobody has time for memories.
        private static readonly MemoryPlace[] Memories =
        {
            new MemoryPlace { year = 1972, fromBranch = 3, title = "The clock that ticks", lines = new[]
            {
                ("Zulfiya", "A new one for the tree: a little glass clock. It really ticks!"),
                ("Zulfiya", "He says every house needs someone who worries about the time."),
                ("Zulfiya", "At midnight we laughed until the neighbours knocked."),
                ("Zulfiya", "Then the neighbours came in, too."),
            } },
            new MemoryPlace { year = 1968, fromBranch = 9, title = "The first New Year in this flat", lines = new[]
            {
                ("Zulfiya", "My own flat, at last. The walls still smell of paint."),
                ("Zulfiya", "The tree is small, and there is one box of ornaments for it."),
                ("Zulfiya", "A glass pine cone. And you, a little cotton Qorbobo."),
                ("Zulfiya", "You go at the bottom, Momiq. So you never fall."),
                ("Zulfiya", "Look after us from down there, will you?"),
            } },
            new MemoryPlace { year = 1986, fromBranch = 12, title = "Someone new", lines = new[]
            {
                ("Zulfiya", "Rustam is three weeks old, and louder than the television."),
                ("Zulfiya", "He only sleeps under the tree. So we all sit on the floor, very quietly."),
                ("Zulfiya", "He holds you by the beard, Momiq. He won't let go."),
                ("Zulfiya", "Happy New Year, my little one. The whole tree is looking at you."),
            } },
            new MemoryPlace { year = 1992, fromBranch = DetourFromBranch, inCabinet = true, title = "New country, old tree", lines = new[]
            {
                ("Zulfiya", "The first New Year in a new country. The same flat, the same tree."),
                ("Zulfiya", "The shops are half empty, so everyone brought one thing. The table is full."),
                ("Rustam", "Does Qorbobo need a new passport, too?"),
                ("Zulfiya", "He is made of our own cotton, my dear. He needs no passport."),
            } },
            new MemoryPlace { year = 1997, fromBranch = 18, title = "The red ball", lines = new[]
            {
                ("Rustam", "It wasn't me! The red ball jumped."),
                ("Zulfiya", "Ornaments don't jump, Rustam."),
                ("Rustam", "Then who moved the clock to the other side? I saw it!"),
                ("Zulfiya", "Eat your mandarin. And don't stare at the tree so much tonight."),
            } },
            new MemoryPlace { year = 2000, fromBranch = 20, title = "The new century", lines = new[]
            {
                ("Zulfiya", "The television says all the computers will stop at midnight."),
                ("Rustam", "We don't have a computer."),
                ("Zulfiya", "Twelve o'clock. The lamp is on, the fridge hums. All is well."),
                ("Zulfiya", "Only the little clock on the tree stopped. At five to twelve. It must have been nervous."),
            } },
            new MemoryPlace { year = 2008, fromBranch = 25, title = "Upside down", lines = new[]
            {
                ("Nodira", "I hung it upside down, didn't I? In front of your whole family."),
                ("Rustam", "Nobody noticed."),
                ("Zulfiya", "Everybody noticed. And she laughed first. I like her."),
                ("Zulfiya", "There will be one more plate on this table. I can feel it."),
            } },
            new MemoryPlace { year = 2018, fromBranch = 29, title = "Laylo's first tree", lines = new[]
            {
                ("Nodira", "Don't let her put him in her mouth! He is fifty years old!"),
                ("Zulfiya", "Let her. He survived her father."),
                ("Zulfiya", "She is telling him something. She can't even talk yet."),
                ("Zulfiya", "And he listens. I know that look."),
            } },
            new MemoryPlace { year = 2021, fromBranch = 32, title = "Ten to twelve", lines = new[]
            {
                ("Laylo", "Mama, who is that man?"),
                ("Nodira", "That's Papa, my sweet. He only forgot to shave."),
                ("Rustam", "Two buses and a truck. The boss gave me three days."),
                ("Zulfiya", "His father stood in that door just like this. With snow on his shoulders."),
            } },
            new MemoryPlace { year = 2025, fromBranch = 35, title = "Higher, Papa!", lines = new[]
            {
                ("Laylo", "Higher, Papa! I can nearly reach the star!"),
                ("Rustam", "Next year you'll do it without me."),
                ("Laylo", "No! Next year you lift me again. Promise."),
                ("Rustam", "I promise."),
                ("Zulfiya", "I looked at the tree. We both heard it."),
            } },
            new MemoryPlace { year = 1979, fromBranch = 37, afterKosmonavt = true, title = "The third winter", lines = new[]
            {
                ("Zulfiya", "Three winters now. The north keeps him, and his letters come late."),
                ("Zulfiya", "I know it's silly to ask a star. I asked it anyway."),
                ("Zulfiya", "In the morning the cosmonaut lay on the carpet, his helmet cracked."),
                ("Zulfiya", "And there was silver paint on the star. So high up. How?"),
            } },
            new MemoryPlace { year = 1980, fromBranch = 40, afterKosmonavt = true, title = "Everyone at the table", lines = new[]
            {
                ("Zulfiya", "Everyone is at the table tonight. Everyone!"),
                ("Zulfiya", "He keeps his fur hat by the door. \"Just in case,\" he says. I hid it."),
                ("Zulfiya", "The cosmonaut's helmet is still cracked. I like it that way."),
                ("Zulfiya", "He asks why I say good night to the tree now."),
            } },
        };

        // Before the camera, the people and everything else that looks at branches.
        private static List<(Vector3 dir, float y, float length)> BuildMemoryBranches(Transform tree,
            List<(Vector3 dir, float y, float length)> branches, BranchTuning branchTuning, Dictionary<string, Material> mats)
        {
            var side = new List<(Vector3 dir, float y, float length)>();
            foreach (MemoryPlace place in Memories)
            {
                if (place.inCabinet) { side.Add(default); continue; } // keeps the list in step with Memories
                var from = branches[place.fromBranch];
                float angle = Mathf.Atan2(from.dir.z, from.dir.x) * Mathf.Rad2Deg + MemoryBranchTurn;
                side.Add(MakeBranch("MemoryBranch_" + place.year, tree, angle, from.y + BranchStep, MemoryBranchLength, true, branchTuning, mats));
            }
            return side;
        }

        private static void BuildMemories(Transform tree, List<(Vector3 dir, float y, float length)> side, MemoryTuning tuning,
            MemoryCardUI card, MomiqController momiq, TalkingOrnament kosmonavt, Material clipMat)
        {
            var glass = Mat("GB_Memory", new Color(0.62f, 0.42f, 0.18f));
            glass.SetFloat("_Smoothness", 0.8f);
            glass.EnableKeyword("_EMISSION"); // MemoryOrnament sets the strength
            glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            for (int i = 0; i < Memories.Length; i++)
            {
                Vector3 sideways = Vector3.Cross(Vector3.up, side[i].dir).normalized;
                bool inCabinet = Memories[i].inCabinet;
                BuildMemory(Memories[i], inCabinet ? GameObject.Find("Cabinet_Shelf_1").transform : tree.Find("MemoryBranch_" + Memories[i].year),
                    inCabinet ? AlbumMemorySpot : BranchTop(side[i], MemoryDistance) + sideways * MemorySide,
                    inCabinet ? Vector3.right : side[i].dir, tuning, card, momiq, kosmonavt, glass, clipMat);
            }
        }

        // An old glass ornament on a clip. (All the same shape until the art is made.)
        private static void BuildMemory(MemoryPlace place, Transform standsOn, Vector3 clipPoint, Vector3 facing, MemoryTuning tuning,
            MemoryCardUI card, MomiqController momiq, TalkingOrnament kosmonavt, Material glass, Material clipMat)
        {
            var story = LoadOrCreate<MemoryStory>($"{SettingsDir}/Dialogue/Memory{place.year}.asset", asset =>
            {
                asset.saveId = "memory_" + place.year;
                asset.year = place.year;
                asset.title = place.title;
                asset.lines = System.Array.ConvertAll(place.lines, l => MemoryLine(l.who, l.text));
            });
            // Follows the place on the tree, so it is written every time.
            string hint = place.inCabinet
                ? "Not found yet. It isn't on the tree: at " + HourAt(place.fromBranch) + " a tinsel leads to Grandma's glass cabinet."
                : "Not found yet. It hangs where the evening is at " + HourAt(place.fromBranch) + "." + (place.afterKosmonavt ? " First listen to Kosmonavt." : "");
            if (story.hint != hint) { story.hint = hint; EditorUtility.SetDirty(story); }

            var root = new GameObject("Memory_" + place.year) { layer = LayerIgnoreRaycast };
            root.transform.position = clipPoint;
            var cone = Prim(PrimitiveType.Capsule, "Glass", root.transform, clipPoint + Vector3.up * MemoryUp, Quaternion.identity,
                new Vector3(MemoryWidth, MemoryLength / 2f, MemoryWidth), LayerIgnoreRaycast, glass);
            var clip = Prim(PrimitiveType.Cube, "Clip", root.transform, clipPoint, Quaternion.LookRotation(facing),
                new Vector3(0.25f, 0.4f, 0.4f), LayerIgnoreRaycast, clipMat);
            Object.DestroyImmediate(cone.GetComponent<Collider>());
            Object.DestroyImmediate(clip.GetComponent<Collider>());

            var memory = root.AddComponent<MemoryOrnament>();
            SetRef(memory, "tuning", tuning);
            SetRef(memory, "story", story);
            SetRef(memory, "card", card);
            SetRef(memory, "body", cone.GetComponent<Renderer>());
            SetRef(memory, "branch", standsOn);
            SetRef(memory, "momiq", momiq);
            if (place.afterKosmonavt) SetRef(memory, "toldFirst", kosmonavt);
        }

        private static StoryDialogue.Line MemoryLine(string who, string text)
        {
            (Color color, float pitch) = who switch
            {
                "Rustam" => (new Color(0.65f, 0.75f, 0.95f), 0.9f),
                "Nodira" => (MomNameColor, 1.25f),
                "Laylo" => (new Color(1f, 0.65f, 0.8f), 1.7f),
                _ => (new Color(0.8f, 0.72f, 0.95f), 1.4f), // Zulfiya
            };
            return new StoryDialogue.Line { speaker = who, color = color, pitch = pitch, text = text };
        }

        private static string HourAt(int branch) =>
            branch >= TopFirstBranch ? "11 PM" : branch >= LightsFirstBranch ? "10 PM" : branch >= GlassBeltFirstBranch ? "9 PM" : "8 PM";
    }
}
