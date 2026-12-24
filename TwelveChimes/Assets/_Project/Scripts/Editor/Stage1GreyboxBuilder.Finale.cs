using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 6, the midnight finale (11:59 PM): the star on the tip of the tree, the TV, the twelve chimes and
    /// Mosh's last chase. Called from Build in Stage1GreyboxBuilder.cs.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const int MidnightOrder = 11; // the checkpoint of the finale

        // ---------------- The star ----------------

        // Out of reach for whoever stands on the last branch (148.2 u, his head is at 150), in reach with a jump toward the trunk.
        private const float StarHeight = 153f, StarTouchRadius = 1.6f;
        private const float StarRadius = 1.6f, StarInnerRadius = 0.68f, StarHalfThickness = 0.42f;

        private static GameObject BuildStar(Transform tree)
        {
            // Pressed glass with a light in it (StarGlow sets how strong), held by gilded wire.
            Material glass = TreeMaterial("RM_StarGlass", Color.white, 0.86f, 0.25f), wire = Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f);
            glass.SetFloat("_Tinted", 1f);
            glass.SetFloat("_Loose", 0f);
            glass.SetTexture("_BumpMap", TextureLab.Bumps("StarGlass", 256, 256, 5f, (u, v) =>
            {
                float Saw(float x) => Mathf.Abs(x - Mathf.Floor(x) - 0.5f) * 2f;
                return Mathf.Max(Saw((u + v) * 5f), Saw((u - v) * 5f)); // small diamonds
            }));
            glass.EnableKeyword("_NORMALMAP");
            var star = new GameObject("Star") { layer = LayerIgnoreRaycast, tag = "Goal" };
            star.transform.SetParent(tree, false);
            star.transform.position = new Vector3(0f, StarHeight, 0f);
            var touch = star.AddComponent<SphereCollider>();
            touch.isTrigger = true;
            touch.radius = StarTouchRadius;
            star.AddComponent<Goal>();

            var body = new GameObject("Body") { layer = LayerIgnoreRaycast }; // the part that glows and swells
            body.transform.SetParent(star.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = StarMesh();
            var shine = body.AddComponent<MeshRenderer>();
            shine.sharedMaterials = new[] { glass, wire };
            // Looks only: nothing to stand on or grab.
            float stemTop = StarHeight - StarRadius * 0.5f;
            var stem = Prim(PrimitiveType.Cylinder, "Stem", star.transform, new Vector3(0f, (TrunkHeight + stemTop) / 2f, 0f), Quaternion.identity,
                new Vector3(0.2f, (stemTop - TrunkHeight) / 2f, 0.2f), LayerIgnoreRaycast, Mat("GB_StarStem", new Color(0.24f, 0.17f, 0.12f)));
            Object.DestroyImmediate(stem.GetComponent<Collider>());
            var socket = new MeshLab();
            socket.Lathe(new[] { new Vector2(0.17f, 0f), new Vector2(0.24f, 0.04f), new Vector2(0.2f, 0.12f), new Vector2(0.15f, 0.5f), new Vector2(0.26f, 0.62f), new Vector2(0.22f, 0.7f), new Vector2(0.1f, 0.95f) }, 18);
            var holder = new GameObject("Socket") { layer = LayerIgnoreRaycast };
            holder.transform.SetParent(star.transform, false);
            holder.transform.position = new Vector3(0f, stemTop - 0.75f, 0f);
            holder.AddComponent<MeshFilter>().sharedMesh = socket.Fill(MeshAsset("StarSocket"));
            holder.AddComponent<MeshRenderer>().sharedMaterial = wire;

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(star.transform, false);
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            var starGlow = star.AddComponent<StarGlow>();
            SetRef(starGlow, "body", shine);
            SetRef(starGlow, "glow", glow);
            return star;
        }

        // A five-pointed star with a raised middle on both sides, like the ones on real tree tops: ten flat panes of glass on
        // each side, light in the middle and amber at the tips, with gilded wire along every edge.
        private static Mesh StarMesh()
        {
            Color heart = new Color(1f, 0.86f, 0.5f, 0f), dent = new Color(1f, 0.6f, 0.14f, 0f), tip = new Color(0.86f, 0.3f, 0.03f, 0f);
            var lab = new MeshLab();
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 10; i++)
                {
                    Vector3 middle = Vector3.forward * (StarHalfThickness * side), a = Corner(i), b = Corner(i + 1);
                    if (side > 0) (a, b) = (b, a);
                    Vector3 n = Vector3.Cross(a - middle, b - middle).normalized;
                    int Pane(Vector3 p, Color c) { lab.Tint = c; return lab.Add(p, n, new Vector2(p.x, p.y) * 0.8f); }
                    bool tipFirst = i % 2 == 0 == side < 0;
                    lab.Triangle(Pane(middle, heart), Pane(a, tipFirst ? tip : dent), Pane(b, tipFirst ? dent : tip));
                }
            lab.Tint = new Color(1f, 1f, 1f, 0f);
            lab.Part(1);
            var thin = new[] { 0.022f, 0.022f };
            for (int i = 0; i < 10; i++)
            {
                lab.Tube(new[] { Corner(i), Corner(i + 1) }, new[] { 0.045f, 0.045f }, 8);
                lab.Ball(Corner(i), Vector3.one * (i % 2 == 0 ? 0.07f : 0.045f), 8);
                for (int side = -1; side <= 1; side += 2) lab.Tube(new[] { Vector3.forward * (StarHalfThickness * side), Corner(i) }, thin, 6, false);
            }
            for (int side = -1; side <= 1; side += 2) lab.Ball(Vector3.forward * (StarHalfThickness * side), Vector3.one * 0.08f, 10);
            Mesh mesh = lab.Fill(MeshAsset("TreeStar"), true);
            mesh.RecalculateTangents();
            return mesh;

            // Tips and dents in turn, clockwise from the top.
            Vector3 Corner(int i)
            {
                float angle = i * Mathf.PI / 5f;
                return new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * (i % 2 == 0 ? StarRadius : StarInnerRadius);
            }
        }

        // At the same place as the 11:55 PM checkpoint. Nobody can walk into it: the finale itself reaches it
        // (and F2, and a loaded save), which moves the clock to 11:59 PM.
        private static Checkpoint BuildMidnightCheckpoint(Transform parent, Checkpoint samePlace)
        {
            Checkpoint cp = MakeCheckpoint("CP11_Midnight", parent, samePlace.transform.position, MidnightOrder);
            cp.GetComponent<BoxCollider>().enabled = false;
            return cp;
        }

        // ---------------- The TV ----------------

        // On the east wall, south of the kitchen door. Whoever watches it has the tree behind them, or (Grandma, from
        // her chair) far to the side.
        private static readonly Vector3 TvCentre = new Vector3(146f, 62f, -80f);
        private const float TvWidth = 88f, TvHeight = 52f, TvBorder = 3f, TvClock = 42f; // a big flat one: 1.5 m wide
        // Mom, Laylo (small, in front) and the guest.
        private static readonly Vector3[] TvSpots = { new Vector3(80f, 0f, -48f), new Vector3(96f, 0f, -80f), new Vector3(80f, 0f, -112f) };

        private static Television BuildTelevision(Transform room)
        {
            Material black = Mat("GB_TvFrame", new Color(0.05f, 0.05f, 0.06f));
            Material picture = Glowing("GB_TvScreen", new Color(0.08f, 0.10f, 0.14f));
            Material dial = Glowing("GB_TvClock", new Color(0.9f, 0.92f, 1f));
            dial.SetColor("_EmissionColor", new Color(0.32f, 0.35f, 0.42f)); // bright, but the hands must stay readable

            Prim(PrimitiveType.Cube, "TvCabinet", room, new Vector3(TvCentre.x - 6f, 14f, TvCentre.z), Quaternion.identity,
                new Vector3(20f, 28f, TvWidth + 16f), LayerObstacle, Mat("GB_Table", new Color(0.42f, 0.28f, 0.16f)));

            var root = new GameObject("Television") { layer = LayerIgnoreRaycast };
            root.transform.SetParent(room, false);
            // Its forward comes out of the screen, into the room.
            root.transform.SetPositionAndRotation(TvCentre, Quaternion.LookRotation(Vector3.left));
            Transform t = root.transform;
            GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 local, Quaternion turn, Vector3 size, Material mat)
            {
                var part = Prim(type, name, parent, parent.TransformPoint(local), parent.rotation * turn, size, LayerIgnoreRaycast, mat);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return part;
            }
            Part(PrimitiveType.Cube, "Frame", t, Vector3.zero, Quaternion.identity, new Vector3(TvWidth, TvHeight, 3f), black);
            var screen = Part(PrimitiveType.Cube, "Screen", t, new Vector3(0f, 0f, 1.5f), Quaternion.identity,
                new Vector3(TvWidth - 2f * TvBorder, TvHeight - 2f * TvBorder, 0.6f), picture);

            var clock = new GameObject("Clock").transform;
            clock.SetParent(t, false);
            clock.localPosition = new Vector3(0f, 0f, 2f);
            Part(PrimitiveType.Cylinder, "Dial", clock, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(TvClock, 0.3f, TvClock), dial);
            for (int hour = 0; hour < 12; hour++)
            {
                Quaternion turn = Quaternion.AngleAxis(hour * 30f, Vector3.forward);
                Part(PrimitiveType.Cube, $"Hour_{hour}", clock, turn * Vector3.up * (TvClock * 0.43f) + Vector3.forward * 0.4f, turn,
                    new Vector3(hour % 3 == 0 ? 1.8f : 0.9f, 3.4f, 0.3f), black);
            }
            Part(PrimitiveType.Cube, "HourHand", clock, new Vector3(0f, TvClock * 0.12f, 0.5f), Quaternion.identity, new Vector3(2.2f, TvClock * 0.26f, 0.3f), black);
            var minute = new GameObject("MinuteHand").transform;
            minute.SetParent(clock, false);
            Part(PrimitiveType.Cube, "Hand", minute, new Vector3(0f, TvClock * 0.18f, 0.8f), Quaternion.identity, new Vector3(1.3f, TvClock * 0.4f, 0.3f), black);

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(t, false);
            glow.transform.localPosition = new Vector3(0f, 0f, 45f); // well in front, or it burns out the picture itself
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            glow.range = 170f;

            var spots = new Object[TvSpots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = new GameObject($"WatchSpot_{i}").transform;
                spot.SetParent(t, false);
                spot.position = TvSpots[i];
                spots[i] = spot;
            }
            var tv = root.AddComponent<Television>();
            SetRef(tv, "screen", screen.GetComponent<Renderer>());
            SetRef(tv, "clock", clock.gameObject);
            SetRef(tv, "minuteHand", minute);
            SetRef(tv, "glow", glow);
            SetRefs(tv, "watchSpots", spots);
            return tv;
        }

        // ---------------- The twelve chimes ----------------

        private static void BuildFinale(MomiqController momiq, Checkpoint lastStop, Checkpoint midnight, GameObject star, Television tv,
            StoryCall storyCall, CatChase firstChase, GarlandButton button, GameObject dance, SubtitleUI subtitles, Transform trunk, Transform tree,
            Transform hudCanvas, Sprite white, Sprite disc)
        {
            var tuning = LoadOrCreate<FinaleTuning>(SettingsDir + "/FinaleTuning.asset");
            Color soat = new Color(1f, 0.88f, 0.55f), yaltiroq = new Color(1f, 0.72f, 0.8f), kosmonavt = new Color(0.65f, 0.8f, 1f);
            StoryDialogue.Line Says(string who, Color color, float pitch, string text, bool muffled = false) =>
                new StoryDialogue.Line { speaker = who, color = color, pitch = pitch, text = text, muffled = muffled };
            StoryDialogue.Line Nobody() => new StoryDialogue.Line { speaker = "", text = "" };

            var toTheTv = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/ToTheTv.asset", asset =>
            {
                asset.saveId = "to_the_tv";
                asset.lines = new[] { Says("Mom", MomNameColor, 1.25f, "It's starting! Everyone, come to the TV!", true) };
            });
            var counting = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/TwelveChimes.asset", asset =>
            {
                asset.saveId = "twelve_chimes";
                asset.lines = new[]
                {
                    Says("Soat", soat, 1.8f, "One! It's midnight! Climb, Mister Cotton!"),
                    Nobody(),
                    Says("Soat", soat, 1.8f, "Three! He's behind you! I mean... three!"),
                    Nobody(),
                    Says("Yaltiroq", yaltiroq, 1.55f, "Cotton man? You're still climbing?"),
                    Says("Yaltiroq", yaltiroq, 1.55f, "Then prove me wrong. Climb! CLIMB!"),
                    Nobody(),
                    Says("Soat", soat, 1.8f, "Seven! No, eight! Eight!"),
                    Says("Kosmonavt", kosmonavt, 1.1f, "Nine. Don't look down, comrade. I did."),
                    Nobody(),
                    Says("Soat", soat, 1.8f, "Eleven! Touch it on the next one!"),
                    Nobody(), // on the twelfth the message on the screen says what to do
                };
            });
            var miscounted = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/Miscounted.asset", asset =>
            {
                asset.saveId = "miscounted";
                asset.lines = new[] { Says("Soat", soat, 1.8f, "Wait, wait! I miscounted! It wasn't midnight yet!") };
            });

            var go = new GameObject("Finale");
            AudioSource Source()
            {
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                return source;
            }
            var finale = go.AddComponent<Finale>();
            SetRef(finale, "tuning", tuning);
            SetRef(finale, "momiq", momiq);
            SetRef(finale, "lastStop", lastStop);
            SetRef(finale, "midnight", midnight);
            SetRef(finale, "storyCall", storyCall);
            SetRef(finale, "chase", firstChase);
            SetRef(finale, "soat", tree.Find("Soat").GetComponent<TalkingOrnament>());
            SetRef(finale, "music", dance.GetComponent<DanceMusic>());
            SetRef(finale, "dancers", dance.GetComponent<DanceRing>());
            SetRef(finale, "grandma", GameObject.Find("Grandma").GetComponent<GrandmaBehaviour>());
            SetRef(finale, "television", tv);
            SetRef(finale, "garlandButton", button);
            SetRef(finale, "star", star.transform);
            SetRef(finale, "callToTv", toTheTv);
            SetRef(finale, "countingAlong", counting);
            SetRef(finale, "miscounted", miscounted);
            SetRef(finale, "subtitles", subtitles);
            SetRef(finale, "bell", Source());
            SetRef(finale, "voice", Source());
            SetRef(star.GetComponent<Goal>(), "finale", finale);
            SetRef(star.GetComponent<StarGlow>(), "finale", finale);
            BuildChimeMarks(finale, hudCanvas, disc);

            // ---- Mosh's last chase: from the first chime until the star is touched ----
            var catTuning = LoadOrCreate<CatChaseTuning>(SettingsDir + "/FinaleCatTuning.asset", t =>
            {
                t.startDelay = tuning.leadIn; // he comes on the first chime
                t.climbSpeed = 1.2f;
                t.slipAfterMiss = 5f;
                t.jumpEscapes = true;
            });
            CatChase last = AddChase(firstChase.GetComponent<CatBehaviour>(), catTuning, momiq, trunk, tree, midnight);
            BuildChaseMeter(last, hudCanvas, white, disc, AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_Cat.png"));
        }

        // Eleven dots and a star, where the watchers' eyes were: nobody is looking now.
        private const float ChimeMark = 26f, ChimeStar = 56f, ChimeGap = 48f;

        private static void BuildChimeMarks(Finale finale, Transform hudCanvas, Sprite disc)
        {
            Sprite starShape = MakeSprite("UI_Star", 128, 128, StarAlpha);
            var root = UiNode("Chimes", hudCanvas, new Vector2(ChimeGap * Finale.Chimes, 80f));
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -70f);
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var marks = new Object[Finale.Chimes];
            for (int i = 0; i < marks.Length; i++)
            {
                bool last = i == marks.Length - 1;
                Sprite shape = last ? starShape : disc;
                float size = last ? ChimeStar : ChimeMark;
                RectTransform back = MeterImage($"Chime_{i + 1}", root, new Vector2(size, size), shape, new Color(0f, 0f, 0f, 0.55f));
                back.anchoredPosition = new Vector2((i - (marks.Length - 1) / 2f) * ChimeGap + (last ? 8f : 0f), 0f);
                var fill = MeterImage("Fill", back, new Vector2(size - 4f, size - 4f), shape, Color.white).GetComponent<Image>();
                Object.DestroyImmediate(fill.GetComponent<Outline>());
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Radial360;
                fill.fillOrigin = (int)Image.Origin360.Top;
                fill.fillAmount = 0f;
                marks[i] = fill;
            }
            var ui = root.gameObject.AddComponent<ChimesUI>();
            SetRef(ui, "finale", finale);
            SetRefs(ui, "marks", marks);
        }

        // A five-pointed star, 128 pixels wide.
        private static float StarAlpha(float x, float y)
        {
            const float outer = 60f, inner = 25f;
            float angle = Mathf.Repeat(Mathf.Atan2(x, y), 2f * Mathf.PI / 5f); // from one tip to the next
            if (angle > Mathf.PI / 5f) angle = 2f * Mathf.PI / 5f - angle;     // both halves of a spike are the same
            Vector2 p = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Sqrt(x * x + y * y);
            Vector2 tip = new Vector2(outer, 0f), dent = new Vector2(Mathf.Cos(Mathf.PI / 5f), Mathf.Sin(Mathf.PI / 5f)) * inner;
            Vector2 edge = (dent - tip).normalized;
            return Edge((p.y - tip.y) * edge.x - (p.x - tip.x) * edge.y); // how far inside that edge
        }

        // ---------------- Helpers ----------------

        // A mesh made by the builder, saved as Art/Meshes/<name>.asset. The caller fills it in.
        private static Mesh MeshAsset(string name)
        {
            const string dir = Root + "/Art/Meshes";
            string path = $"{dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            System.IO.Directory.CreateDirectory(dir);
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Material Glowing(string name, Color color)
        {
            Material mat = Mat(name, color);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return mat;
        }

        private static void SetRefs(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(field);
            if (list == null) throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
