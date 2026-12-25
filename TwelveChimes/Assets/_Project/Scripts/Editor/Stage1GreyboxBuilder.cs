using System.Collections.Generic;
using System.IO;
using System.Linq;
using TwelveChimes.Core;
using TwelveChimes.DebugTools;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Builds the whole Phase 1 grey box in one click: layers, tags, tuning assets, UI sprites,
    /// the Stage1_UnderTree scene (room, tree, gifts, Grandma, Momiq, camera, HUD, checkpoints,
    /// star) and the Momiq prefab. Re-running it rebuilds the scene from scratch, so hand edits
    /// to the scene are lost; tuning assets are kept (only created if missing).
    /// Menu: Tools > Twelve Chimes > Build Stage 1 Grey Box.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/Stage1_UnderTree.unity";
        private const string SettingsDir = Root + "/Settings";
        private const string MaterialsDir = Root + "/Art/Materials";
        private const string UiArtDir = Root + "/Art/UI";
        private const string PrefabPath = Root + "/Prefabs/Momiq.prefab";
        private const string ControlsPath = SettingsDir + "/MomiqControls.inputactions";

        private const int LayerClimbable = 8, LayerWatcher = 9, LayerMomiq = 10, LayerObstacle = 11;
        private const int LayerCameraOccluder = 12;
        private const int LayerIgnoreRaycast = 2, LayerUI = 5;
        private static readonly (int index, string name)[] Layers =
        {
            (LayerClimbable, "Climbable"), (LayerWatcher, "Watcher"), (LayerMomiq, "Momiq"), (LayerObstacle, "Obstacle"),
            (LayerCameraOccluder, "Camera Occluder"),
        };
        private static readonly string[] Tags = { "Branch", "Bauble", "Checkpoint", "Goal" };

        // ---- Grey-box layout (world units, room at 60x scale) ----
        private const float TrunkRadius = 1.8f, TrunkHeight = 150f; // a 2.5 m tree in a 2.67 m room
        // Branch_00..19 (top 66.4 u) hold Stages 1-2; Branch_20..27 (top 92.2 u) are Stage 3,
        // the "Glass belt" at 9 PM. Branch_28..34 (top 111.8 u) are Stage 4, "The lights" at 10 PM.
        // Branch_35..41 (top 131.4 u) are Stage 5, "The top" at 11 PM. Branch_42..47 (top 148.2 u) are the
        // midnight finale: no garland up there, only the cat and the clock. The star is the tip of the tree.
        private const int BranchCount = 48;
        private const int GlassBeltFirstBranch = 20, GlassBeltMidBranch = 22;
        private const int LightsFirstBranch = 28, LightsMidBranch = 31;
        private const int TopFirstBranch = 35, TopChaseBranch = 37, TopLastBranch = 41;
        // A real tree narrows here (the shrink formula gives 4-5.6 u), but a branch with garland bulbs needs room
        // for a spot in a hot bulb's reach and a cool one next to it.
        private const float LightsMinBranchLength = 7f;
        // Garland bulbs: one near the trunk, one far out, on opposite strings, swapped on every other
        // branch. So one half of a branch is lit and the other dark, and the halves alternate on the
        // way up. Check Garland Light tests that each branch keeps a dark place.
        // The far one is not farther out because the needle tip pushes Momiq back from about 4.3 u.
        private static readonly float[] BulbDistances = { 0.9f, 4.2f }; // along the branch from the trunk
        private const float BulbSide = 0.9f, BulbUp = 1.2f, BulbDiameter = 0.7f;
        private const float LightsFirstCheckpoint = 3.1f, LightsMidCheckpoint = 1.9f; // both in the dark half in Steady mode
        private const float TopCheckpoint = 1.9f; // the same dark half: every branch with a Stage 5 checkpoint has an odd number, like Branch_31
        // The glass-belt gap. Branch_23 sits 6.2 u above Branch_22 (no jump reaches that) and far
        // round the trunk. A side branch (BaubleHanger, not on the climbing path) reaches out over
        // the gap, and the glass bauble hanging from it is the only way up: catch its cap from
        // Branch_22, swing toward Branch_23, let go on the way up. From a still bauble Branch_23 is
        // too far, so the swing is needed (Check Branch Reach proves both).
        private const int BaubleGapBranch = 23;
        private const float BaubleGapExtraHeight = 3.4f;
        private const float BaubleGapTurn = 88f;      // Branch_23's angle past Branch_22 (degrees)
        private const float BaubleHangerTurn = 16f;   // the hanger's angle past Branch_22: over the gap
        private const float BaubleHangerLength = 8.5f;
        private const float BaubleDistance = 7.5f;    // along the hanger from the trunk
        private const float BaubleStringLength = 3.7f;
        private const float BaubleCapRadius = 0.6f, BaubleRadius = 2f;
        private const float BranchRadius = 0.5f;
        private const float FirstBranchHeight = 13.2f, BranchStep = 2.8f;   // vertical gap 2.8 (spec: 2.5–3.5)
        private const float FirstBranchAngle = 33f;                          // degrees from +X toward +Z
        // Spiral turn per branch. Kept small (~15°) so each branch overlaps the one below
        // sideways: at 35° the next branch is out of reach everywhere except right at the
        // trunk. Run Tools > Twelve Chimes > Check Branch Reach after changing these.
        private static readonly float[] AngleSteps = { 14f, 16f, 15f, 17f, 13f };
        private const float FirstBranchLength = 14f, BranchLengthShrink = 0.3f;
        private const float LookUpMost = -27f;
        private static readonly Vector3 MomiqStart = new Vector3(20f, 0f, -15f);

        [MenuItem("Tools/Twelve Chimes/Build Stage 1 Grey Box")]
        private static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Stage 1 Grey Box",
                    "Stage1_UnderTree already exists. Rebuild it from scratch? Changes you made in that scene will be lost (tuning assets are kept).",
                    "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        /// <summary>Builds everything. Returns a one-line summary. Safe to call from scripts.</summary>
        public static string Build(bool overwrite)
        {
            if (File.Exists(ScenePath) && !overwrite) return "Scene exists; pass overwrite=true to rebuild.";
            if (EditorApplication.isPlaying) return "Stop Play mode first.";

            EnsureFolders();
            EnsureLayersAndTags();
            // Open the new scene FIRST: switching scenes unloads assets that nothing in the
            // open scene uses, which would turn references loaded earlier into "missing".
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var momiqTuning = LoadOrCreate<MomiqTuning>(SettingsDir + "/MomiqTuning.asset");
            var watcherTuning = LoadOrCreate<WatcherTuning>(SettingsDir + "/WatcherTuning.asset");
            var grandmaTuning = LoadOrCreate<GrandmaTuning>(SettingsDir + "/GrandmaTuning.asset");
            var catTuning = LoadOrCreate<CatTuning>(SettingsDir + "/CatTuning.asset");
            var catChaseTuning = LoadOrCreate<CatChaseTuning>(SettingsDir + "/CatChaseTuning.asset");
            var momTuning = LoadOrCreate<MomTuning>(SettingsDir + "/MomTuning.asset");
            var guestTuning = LoadOrCreate<GuestTuning>(SettingsDir + "/GuestTuning.asset");
            var kidTuning = LoadOrCreate<KidTuning>(SettingsDir + "/KidTuning.asset");
            // Laylo's own sight: shorter reach, but much faster from close up (she glances from right by the tree).
            var kidWatcherTuning = LoadOrCreate<WatcherTuning>(SettingsDir + "/KidWatcherTuning.asset", t =>
            {
                t.viewDistance = KidViewDistance;
                t.baseRate = KidBaseRate;
                t.closeDistance = KidCloseDistance;
                t.closeMultiplier = KidCloseMultiplier;
                t.farDistance = KidFarDistance;
                t.focusTime = KidFocusTime;
            });
            var branchTuning = LoadOrCreate<BranchTuning>(SettingsDir + "/BranchTuning.asset");
            var baubleTuning = LoadOrCreate<BaubleTuning>(SettingsDir + "/BaubleTuning.asset");
            var candyTuning = LoadOrCreate<CandyTuning>(SettingsDir + "/CandyTuning.asset");
            var garlandTuning = LoadOrCreate<GarlandTuning>(SettingsDir + "/GarlandTuning.asset");
            var danceTuning = LoadOrCreate<DanceTuning>(SettingsDir + "/DanceTuning.asset");
            var storyCallTuning = LoadOrCreate<StoryCallTuning>(SettingsDir + "/StoryCallTuning.asset");
            var memoryTuning = LoadOrCreate<MemoryTuning>(SettingsDir + "/MemoryTuning.asset");
            var startleTuning = LoadOrCreate<StartleTuning>(SettingsDir + "/StartleTuning.asset");
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            if (controls == null) return "Missing " + ControlsPath;

            var mats = new Dictionary<string, Material>
            {
                ["Floor"] = Mat("GB_Floor", new Color(0.36f, 0.25f, 0.16f)),
                ["Trunk"] = Mat("GB_Trunk", new Color(0.32f, 0.24f, 0.16f)),
                ["Branch"] = Mat("GB_Branch", new Color(0.22f, 0.48f, 0.27f)),
                ["GiftA"] = Mat("GB_GiftRed", new Color(0.75f, 0.18f, 0.16f)),
                ["GiftB"] = Mat("GB_GiftBlue", new Color(0.18f, 0.32f, 0.72f)),
                ["GiftC"] = Mat("GB_GiftGold", new Color(0.85f, 0.68f, 0.20f)),
                ["Chair"] = Mat("GB_Chair", new Color(0.45f, 0.20f, 0.18f)),
                ["Grandma"] = Mat("GB_Grandma", new Color(0.50f, 0.42f, 0.62f)),
                ["Momiq"] = Mat("GB_Momiq", new Color(0.96f, 0.95f, 0.90f)),
                ["Nose"] = Mat("GB_MomiqNose", new Color(0.85f, 0.25f, 0.20f)),
                ["Star"] = Mat("GB_Star", new Color(1f, 0.85f, 0.2f)),
                ["Needles"] = Mat("GB_NeedleTip", new Color(0.85f, 0.15f, 0.12f)),
                ["Wall"] = Mat("GB_Wall", new Color(0.80f, 0.76f, 0.68f)),
                ["Table"] = Mat("GB_Table", new Color(0.42f, 0.28f, 0.16f)),
                ["Mom"] = Mat("GB_Mom", new Color(0.25f, 0.55f, 0.60f)),
                ["Guest"] = Mat("GB_Guest", new Color(0.80f, 0.45f, 0.25f)),
                ["Kid"] = Mat("GB_Kid", new Color(0.90f, 0.45f, 0.65f)),
                ["Kosmonavt"] = Mat("GB_Kosmonavt", new Color(0.80f, 0.82f, 0.88f)),
                ["Helmet"] = Mat("GB_KosmonavtHelmet", new Color(0.85f, 0.12f, 0.10f)),
                ["Cat"] = Mat("GB_Cat", new Color(0.55f, 0.55f, 0.58f)),
                ["Glass"] = Mat("GB_Glass", new Color(0.55f, 0.80f, 0.95f)),
                ["Candy"] = Mat("GB_Candy", new Color(0.92f, 0.30f, 0.45f)),
                ["Wrapper"] = Mat("GB_CandyWrapper", new Color(0.95f, 0.85f, 0.40f)),
                ["Cap"] = Mat("GB_BaubleCap", new Color(0.80f, 0.70f, 0.35f)),
                ["Bulb"] = Mat("GB_GarlandBulb", new Color(0.30f, 0.24f, 0.18f)),
            };
            // The bulbs glow through this material, each with its own strength (GarlandBulb sets it).
            mats["Bulb"].EnableKeyword("_EMISSION");
            mats["Bulb"].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            Sprite ring = MakeSprite("UI_Ring", 128, 128, RingAlpha);
            Sprite eyeOpen = Drawn("UI_WatchOpen", 256, 128, BigEyeOpen), eyeClosed = Drawn("UI_WatchClosed", 256, 128, BigEyeClosed);
            Sprite white = MakeSprite("UI_White", 8, 8, (x, y) => 1f);

            // ---- Light ----
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ---- Room ----
            var room = new GameObject("Room").transform;
            Prim(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.5f, 0f), Quaternion.identity,
                new Vector3(300f, 1f, 360f), LayerObstacle, mats["Floor"]);

            // ---- Tree ----
            var tree = new GameObject("Tree").transform;
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, TrunkHeight / 2f, 0f), Quaternion.identity,
                new Vector3(TrunkRadius * 2f, TrunkHeight / 2f, TrunkRadius * 2f), LayerObstacle, mats["Trunk"]);

            var branches = new List<(Vector3 dir, float y, float length)>();
            float angle = FirstBranchAngle, gapStartAngle = 0f;
            for (int i = 0; i < BranchCount; i++)
            {
                if (i > 0) angle += AngleSteps[(i - 1) % AngleSteps.Length];
                if (i == BaubleGapBranch - 1) gapStartAngle = angle;
                if (i == BaubleGapBranch) angle = gapStartAngle + BaubleGapTurn;
                float y = FirstBranchHeight + i * BranchStep + (i >= BaubleGapBranch ? BaubleGapExtraHeight : 0f);
                float length = FirstBranchLength - i * BranchLengthShrink;
                if (i >= LightsFirstBranch) length = Mathf.Max(length, LightsMinBranchLength);
                // Not on the first branch: its tip hangs right over the gold gift, the only way
                // up, so the first climb of the game would go through needles.
                branches.Add(MakeBranch($"Branch_{i:00}", tree, angle, y, length, i > 0, branchTuning, mats));
                if (LeftOutForDetour(i)) Object.DestroyImmediate(tree.Find($"Branch_{i:00}").gameObject); // its numbers stay: the spiral goes on from it
            }
            // Level with Branch_24 (the next one up after the gap), so it is out of reach from the bauble.
            float hangerY = branches[BaubleGapBranch].y + BranchStep;
            var hanger = MakeBranch("BaubleHanger", tree, gapStartAngle + BaubleHangerTurn, hangerY, BaubleHangerLength,
                true, branchTuning, mats);

            var memoryBranches = BuildMemoryBranches(tree, branches, branchTuning, mats); // Stage1GreyboxBuilder.Memories.cs

            // ---- Gifts: the stairs from the floor up to the first branch (tops at 3.5, 7, 10.5) ----
            var gifts = new GameObject("Gifts").transform;
            Prim(PrimitiveType.Cube, "Gift_Small", gifts, new Vector3(14f, 1.75f, -6f), Quaternion.identity,
                new Vector3(5f, 3.5f, 5f), LayerClimbable, mats["GiftA"]);
            Prim(PrimitiveType.Cube, "Gift_Medium", gifts, new Vector3(14f, 3.5f, 1f), Quaternion.identity,
                new Vector3(6f, 7f, 6f), LayerClimbable, mats["GiftB"]);
            var largeGift = Prim(PrimitiveType.Cube, "Gift_Large", gifts, new Vector3(13f, 5.25f, 8.5f), Quaternion.identity,
                new Vector3(6f, 10.5f, 6f), LayerClimbable, mats["GiftC"]);

            // ---- Checkpoints ----
            var cps = new GameObject("Checkpoints").transform;
            var startCp = MakeCheckpoint("CP0_Start", cps, MomiqStart, 0);
            MakeCheckpoint("CP1_LargeGift", cps, largeGift.transform.position + Vector3.up * 5.25f, 1);
            // First branch: reaching it starts Stage 2 (8 PM). Halfway between where he climbs on
            // (over the gold gift) and where he can jump to Branch_01, so every route crosses it.
            MakeCheckpoint("CP2_Branch00", cps, BranchTop(branches[0], 8f), 2);
            const int cp3Branch = 9;
            MakeCheckpoint("CP3_Branch09", cps, BranchTop(branches[cp3Branch], 5f), 3);
            BuildDetourCheckpoint(cps, branches[DetourToBranch]); // Phase 8: the end of the detour (Stage1GreyboxBuilder.Detour.cs)
            // Glass belt: reaching its first branch starts Stage 3 (9 PM); one more halfway up.
            MakeCheckpoint($"CP4_Branch{GlassBeltFirstBranch}", cps, BranchTop(branches[GlassBeltFirstBranch], 4f), 4);
            // Right before the bauble gap, near the trunk, so a missed swing is retried from here.
            MakeCheckpoint($"CP5_Branch{GlassBeltMidBranch}", cps, BranchTop(branches[GlassBeltMidBranch], 1.5f), 5);
            // The lights: its first branch starts Stage 4 (10 PM); one more halfway up.
            MakeCheckpoint($"CP6_Branch{LightsFirstBranch}", cps, BranchTop(branches[LightsFirstBranch], LightsFirstCheckpoint), 6);
            MakeCheckpoint($"CP7_Branch{LightsMidBranch}", cps, BranchTop(branches[LightsMidBranch], LightsMidCheckpoint), 7);
            // The top: its first branch starts Stage 5 (11 PM); the second one is where Mosh's chase will
            // start; the last one ends the stage. The midnight finale starts there too (its checkpoint is in the
            // same place, see Stage1GreyboxBuilder.Finale.cs).
            MakeCheckpoint($"CP8_Branch{TopFirstBranch}", cps, BranchTop(branches[TopFirstBranch], TopCheckpoint), 8);
            Checkpoint chaseCp = MakeCheckpoint($"CP9_Branch{TopChaseBranch}", cps, BranchTop(branches[TopChaseBranch], TopCheckpoint), 9);
            Checkpoint topCp = MakeCheckpoint($"CP10_Branch{TopLastBranch}", cps, BranchTop(branches[TopLastBranch], TopCheckpoint), 10);
            Checkpoint midnightCp = BuildMidnightCheckpoint(cps, topCp);

            // ---- The garland (from 10 PM, on the Stage 4 and 5 branches) ----
            GameObject garland = BuildGarland(tree, branches, garlandTuning, momiqTuning.hangDrop, light, mats["Bulb"], mats["Trunk"]);
            garland.SetActive(false); // the StageClock switches it on at 10 PM

            // ---- Glass bauble: the way from Branch_22 up to Branch_23 ----
            BuildBauble("Bauble_00", tree.Find("BaubleHanger"), hanger, baubleTuning,
                mats["Glass"], mats["Cap"], mats["Trunk"]);

            // ---- The star, on the tip of the tree ----
            GameObject star = BuildStar(tree);

            // ---- Momiq ----
            GameObject momiqGo = BuildMomiq(momiqTuning, controls, mats["Momiq"], mats["Nose"]);
            var momiq = momiqGo.GetComponent<MomiqController>();
            var grip = momiqGo.GetComponent<GripSystem>();

            // ---- Grandma ----
            BuildGrandma(watcherTuning, grandmaTuning, momiq, trunk.transform, mats["Chair"], mats["Grandma"]);

            // ---- Mosh the cat, asleep on the armchair's right arm until 9 PM (Stage 3) ----
            CatBehaviour mosh = BuildMosh(catTuning, momiq, trunk.transform, mats["Cat"], mats["Nose"]);

            // ---- Kitchen door, table and Mom (Stage 2 watcher) ----
            BuildKitchenAndTable(room, mats["Floor"], mats["Wall"], mats["Table"]);
            GameObject mom = BuildMom(watcherTuning, momTuning, momiq, trunk.transform, mats["Mom"], mats["Momiq"], mats["Trunk"]);
            Television tv = BuildTelevision(room); // before the bake: people walk round its cabinet
            BuildDetour(room, tree, branches[DetourFromBranch], branches[DetourToBranch], trunk.transform, momiq, mats); // Phase 8: wall, glass cabinet, carpet, Laylo's tinsel (Stage1GreyboxBuilder.Detour.cs)
            BakeRoomNavMesh(room.gameObject);
            mom.SetActive(false); // the StageClock switches her on at 8 PM
            GameObject guest = BuildGuest(watcherTuning, guestTuning, momiq, trunk.transform, mats["Guest"], mats["Chair"]);
            guest.SetActive(false); // the StageClock switches her on at 9 PM: the doorbell rings
            // After the NavMesh bake on purpose: the box must not cut a hole into Laylo's floor.
            GarlandButton garlandButton = BuildGarlandButton(garlandTuning, mats["Trunk"], mats["Star"], mats["GiftA"]);
            GameObject kid = BuildKid(kidWatcherTuning, kidTuning, momiq, trunk.transform, mats["Kid"]);
            SetRef(kid.GetComponent<KidBehaviour>(), "garlandButton", garlandButton);
            AddDucking(kid, kidTuning); // Phase 8: her tinsels cross her loop (Stage1GreyboxBuilder.Detour.cs)
            kid.SetActive(false);   // 9 PM too: the guests' arrival sets Laylo running
            // A loud crash at the tree (a knocked-down candy) makes every one of them stare at it.
            foreach (GameObject person in new[] { GameObject.Find("Grandma"), mom, guest, kid })
                AddStartle(person, startleTuning);

            // ---- Candy ornaments: Grab next to one knocks it down. Mosh runs to it; everyone looks. ----
            var candies = new GameObject("Candies").transform;
            candies.SetParent(tree, false);
            CandyOrnament chaseCandy = null; // the last one hangs inside Mosh's chase
            for (int i = 0; i < CandySpots.Length; i++)
                chaseCandy = BuildCandy($"Candy_{i:00}", candies, branches[CandySpots[i].branch], CandySpots[i].fromTrunk, candyTuning,
                    momiq, mats["Candy"], mats["Wrapper"], mats["Trunk"]);

            // ---- Camera ----
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            camGo.transform.position = MomiqStart + new Vector3(0f, 3f, -7f);
            SetRef(momiq, "cameraTransform", camGo.transform);

            var vcamGo = new GameObject("Momiq Camera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = momiqGo.transform;
            // It looks at his chest. The Deoccluder also keeps the line to this point free: with his feet instead, every floor
            // was "in the way" and pushed the camera up and close to him.
            var chest = new GameObject("CameraLooksHere").transform;
            chest.SetParent(momiqGo.transform, false);
            chest.localPosition = Vector3.up * 1.2f;
            vcam.Target.CustomLookAtTarget = true;
            vcam.Target.LookAtTarget = chest;
            var orbital = vcamGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = 7f;
            orbital.VerticalAxis.Range = new Vector2(LookUpMost, 45f); // below -10 LookUp tilts the camera instead of lowering it
            // The game starts looking at the red gift, so "forward" leads to the climb and not past it.
            Vector3 toFirstGift = gifts.GetChild(0).position - MomiqStart;
            orbital.HorizontalAxis.Value = Mathf.Atan2(toFirstGift.x, toFirstGift.z) * Mathf.Rad2Deg;
            vcamGo.AddComponent<CinemachineRotationComposer>();
            vcamGo.AddComponent<CinemachineInputAxisController>(); // its Reset adds the default mouse/right-stick look bindings
            vcamGo.AddComponent<LookSettings>();
            var lookUp = vcamGo.AddComponent<LookUp>(); // before the Deoccluder, which must see the place the camera really gets
            // Pull the camera in front of the trunk and furniture so Momiq stays visible. Branches dissolve instead (TreeLit):
            // they are so close together that the camera would rush into his back on every climb.
            var deoccluder = vcamGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = (1 << LayerClimbable) | (1 << LayerObstacle) | (1 << LayerCameraOccluder);
            deoccluder.IgnoreTag = "Branch";
            deoccluder.AvoidObstacles.Enabled = true;
            deoccluder.AvoidObstacles.CameraRadius = 0.2f;
            SetInt(lookUp, "ground", (1 << LayerClimbable) | (1 << LayerObstacle));

            // ---- HUD ----
            CanvasGroup fade = BuildHud(momiq, grip, ring, eyeOpen, eyeClosed, white, out Text clockText, out SubtitleUI subtitles);

            BuildControlHints(fade.transform.parent, momiq, tree); // Stage1GreyboxBuilder.Hints.cs

            // ---- Mirror view (Stage 3): hold Q / LB next to a glass bauble ----
            Sprite disc = MakeSprite("UI_Disc", 128, 128, (x, y) => Edge(62f - Mathf.Sqrt(x * x + y * y)));
            BuildMirror(momiq, momiqGo.GetComponent<MomiqInput>(), fade.transform.parent, baubleTuning, disc, mats["Glass"].GetColor("_BaseColor"));
            fade.transform.SetAsLastSibling(); // the respawn fade stays on top of everything

            // ---- The memory ornaments and their card, over everything else ----
            MemoryCardUI card = BuildMemoryCard(fade.transform.parent, momiqGo.GetComponent<MomiqInput>());

            // ---- Kosmonavt, the first talking ornament (Stage 2, under the first branch) ----
            BuildKosmonavt(tree.Find("Branch_00"), branches[0], subtitles, mats["Kosmonavt"], mats["Helmet"]);

            BuildYaltiroq(tree.Find("Branch_24"), subtitles, mats["Cap"]);

            StoryCall storyCall = BuildStoryCall(storyCallTuning, subtitles, mom.GetComponent<MomBehaviour>(), kid.GetComponent<KidBehaviour>(), garlandButton);

            // ---- Kosmonavt again, near the top: his 1979 secret (Stage 5) ----
            GameObject kosmonavtHigh = BuildKosmonavtSecret(tree.Find($"Branch_{KosmonavtHighBranch}"), branches[KosmonavtHighBranch], subtitles, storyCall,
                GameObject.Find("Kosmonavt"), mats["Kosmonavt"], mats["Helmet"]);
            // Switched on already at 10 PM: at 11 PM Momiq stands right under Branch_36 and would see him pop in.
            kosmonavtHigh.SetActive(false);
            BuildMemories(tree, memoryBranches, memoryTuning, card, momiq, kosmonavtHigh.GetComponent<TalkingOrnament>(), mats["Cap"]);

            // ---- The song and the tree shake (Stage 5) ----
            GameObject dance = BuildDance(danceTuning, storyCall, garlandButton, momiq);
            BuildDancers(dance, danceTuning, storyCall, momiq, trunk.transform, GameObject.Find("Grandma"), mom, kid, guest,
                mats["Grandma"], mats["Mom"], mats["Kid"], mats["Guest"]);
            dance.SetActive(false); // the StageClock switches it on at 11 PM

            // ---- Mosh's chase up the tree, from the 11:30 PM checkpoint to the last one (Stage 5). Mom is a dancer by now. ----
            CatChase chase = BuildChase(mosh, catChaseTuning, momiq, trunk.transform, tree, chaseCp, topCp, kosmonavtHigh.GetComponent<TalkingOrnament>(),
                chaseCandy, mom.GetComponent<Dancer>(), subtitles);
            BuildChaseMeter(chase, fade.transform.parent, white, disc, MakeSprite("UI_Cat", 96, 96, CatFaceAlpha));
            // ---- Soat, the clock ornament, by the 11:55 PM checkpoint. He has hung there all evening. ----
            BuildSoat(tree, branches[TopLastBranch], subtitles, storyCall, chase, mats["Cap"], mats["Trunk"]);

            // ---- The midnight finale: the TV, the twelve chimes, Mosh's last chase (Stage1GreyboxBuilder.Finale.cs) ----
            BuildFinale(momiq, topCp, midnightCp, star, tv, storyCall, chase, garlandButton, dance, subtitles, trunk.transform, tree, fade.transform.parent, white, disc);
            // ---- The story scenes: Laylo's wish at 7 PM and the ending (Stage1GreyboxBuilder.Story.cs) ----
            BuildStoryScenes(momiq, camGo.GetComponent<CinemachineBrain>(), subtitles, fade.transform.parent, tree, tv, GameObject.Find("Grandma"), mom, kid, guest, mats["Kid"]);
            fade.transform.SetAsLastSibling();
            card.transform.SetAsLastSibling(); // the memory card stays over everything
            // ---- Title and pause menu, on a canvas of their own (Stage1GreyboxBuilder.Menu.cs) ----
            BuildMenu(momiqGo.GetComponent<MomiqInput>(), fade.GetComponentInParent<Canvas>(), card, memoryTuning);

            // ---- Systems ----
            var systems = new GameObject("Systems");
            var manager = systems.AddComponent<CheckpointManager>();
            SetRef(manager, "momiq", momiq);
            SetRef(manager, "grip", grip);
            SetRef(manager, "startCheckpoint", startCp);
            SetRef(manager, "fadeOverlay", fade);
            var overlay = systems.AddComponent<DebugOverlay>();
            SetRef(overlay, "momiq", momiq);
            SetRef(overlay, "grip", grip);
            var cheats = systems.AddComponent<DebugCheats>();
            SetRef(cheats, "overlay", overlay);
            systems.AddComponent<SaveSystem>();
            SetRef(systems.AddComponent<Achievements>(), "afterTheRoom", Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None).FirstOrDefault(c => c.PartWay > 0));
            var clock = systems.AddComponent<StageClock>();
            SetRef(clock, "clockText", clockText);
            SetRef(clock, "clockFace", clockText.transform.parent.GetComponentInChildren<ClockFaceUI>(true));
            SetStages(clock, ("Under the tree", 19, 0, 0, new GameObject[0]), ("Lower branches", 20, 0, 2, new[] { mom }),
                ("Glass belt", 21, 0, 4, new[] { guest, kid }), ("The lights", 22, 0, 6, new[] { garland, kosmonavtHigh }),
                // Stage 5 has three clock steps: at the top the time itself becomes the pressure.
                ("The top", 23, 0, 8, new[] { dance }), ("Half an hour left", 23, 30, 9, new GameObject[0]),
                ("Five minutes left", 23, 55, 10, new GameObject[0]), ("Twelve chimes", 23, 59, MidnightOrder, new GameObject[0]));
            var logger = systems.AddComponent<PlaytestLogger>();
            SetRef(logger, "momiq", momiq);
            SetRef(logger, "grip", grip);

            // ---- Phase 9: how it all looks and sounds. Never moves or resizes anything that counts in the game. ----
            BuildRealism(momiqGo, camGo); // Stage1GreyboxBuilder.Realism.cs

            // ---- Save ----
            PrefabUtility.SaveAsPrefabAssetAndConnect(momiqGo, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();
            HangPhotos(); // Stage1GreyboxBuilder.Photos.cs. After saving, because a missing photograph borrows the room for a moment.
            return $"Built {ScenePath}: {Enumerable.Range(0, BranchCount).Count(i => !LeftOutForDetour(i))} branches (top at {branches[BranchCount - 1].y:0.0} u), 3 gifts, {cps.childCount} checkpoints, star, {CandySpots.Length} candies, {(TopLastBranch - LightsFirstBranch + 1) * BulbDistances.Length} garland bulbs + button, phone call, song + tree shake + 3 dancers, {Memories.Length} memories, Grandma, Mom, Guest, Laylo, Kosmonavt (twice: 8 PM and his 1979 secret), Yaltiroq, Soat, Mosh + his chase, TV + the twelve chimes + his last chase, the wish + the ending with Dad, Momiq.";
        }

        // ================= Scene pieces =================

        private static GameObject BuildMomiq(MomiqTuning tuning, InputActionAsset controls, Material body, Material nose)
        {
            var go = new GameObject("Momiq") { layer = LayerMomiq };
            go.transform.position = MomiqStart;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, 1f)); // face the gifts

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            // 0, not Unity's default 0.001: at very high frame rates (vsync off) each frame's
            // small fall is under 0.001, Unity skips it, and Momiq never counts as grounded.
            cc.minMoveDistance = 0f;

            var visual = new GameObject("Visual") { layer = LayerMomiq }.transform;
            visual.SetParent(go.transform, false);
            // The grey capsule is what you see in the Scene view, and in the game when the model's files are missing.
            var standIn = new GameObject("StandIn") { layer = LayerMomiq }.transform;
            standIn.SetParent(visual, false);
            var bodyGo = Prim(PrimitiveType.Capsule, "Body", standIn, Vector3.zero, Quaternion.identity, new Vector3(0.8f, 0.9f, 0.8f), LayerMomiq, body);
            bodyGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Object.DestroyImmediate(bodyGo.GetComponent<Collider>());
            var noseGo = Prim(PrimitiveType.Cube, "Nose", standIn, Vector3.zero, Quaternion.identity, new Vector3(0.2f, 0.2f, 0.3f), LayerMomiq, nose);
            noseGo.transform.localPosition = new Vector3(0f, 1.4f, 0.4f);
            Object.DestroyImmediate(noseGo.GetComponent<Collider>());

            var input = go.AddComponent<MomiqInput>();
            SetRef(input, "controls", controls);
            var controller = go.AddComponent<MomiqController>();
            SetRef(controller, "tuning", tuning);
            var freeze = go.AddComponent<MomiqFreezeVisual>();
            SetRef(freeze, "controller", controller);
            SetRef(freeze, "tuning", tuning);
            SetRef(freeze, "visualRoot", visual);
            var so = new SerializedObject(freeze);
            var list = so.FindProperty("renderers");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = bodyGo.GetComponent<Renderer>();
            list.GetArrayElementAtIndex(1).objectReferenceValue = noseGo.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            var grip = go.AddComponent<GripSystem>();
            SetRef(grip, "tuning", tuning);

            var animator = go.AddComponent<MomiqAnimator>();
            SetRef(animator, "controller", controller);
            SetRef(animator, "tuning", tuning);
            SetRef(animator, "animationTuning", LoadOrCreate<MomiqAnimationTuning>(SettingsDir + "/MomiqAnimationTuning.asset"));
            SetRef(animator, "freezeVisual", freeze);
            SetRef(animator, "visualRoot", visual);
            SetRef(animator, "standIn", standIn.gameObject);
            string model = MomiqModelSetup.Run();
            if (MomiqModelSetup.FilesPresent && MomiqModelSetup.FilesLinked)
            {
                SetRef(animator, "modelPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MomiqModelSetup.ModelPath));
                SetRef(animator, "moves", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MomiqModelSetup.ControllerPath));
            }
            else Debug.LogWarning(model + " This scene was built with the grey capsule. Don't commit it: see Art/Characters/README.md.");
            return go;
        }

        private static void BuildGrandma(WatcherTuning watcherTuning, GrandmaTuning grandmaTuning, MomiqController momiq,
            Transform trunk, Material chairMat, Material bodyMat)
        {
            // Armchair ~150 u from the trunk, facing the tree (+Z).
            var chair = new GameObject("Armchair").transform;
            Prim(PrimitiveType.Cube, "Seat", chair, new Vector3(0f, 12f, -152f), Quaternion.identity, new Vector3(50f, 24f, 45f), LayerObstacle, chairMat);
            Prim(PrimitiveType.Cube, "Back", chair, new Vector3(0f, 45f, -172f), Quaternion.identity, new Vector3(50f, 66f, 8f), LayerObstacle, chairMat);
            Prim(PrimitiveType.Cube, "Arm_L", chair, new Vector3(-22f, 32f, -152f), Quaternion.identity, new Vector3(6f, 16f, 45f), LayerObstacle, chairMat);
            Prim(PrimitiveType.Cube, "Arm_R", chair, new Vector3(22f, 32f, -152f), Quaternion.identity, new Vector3(6f, 16f, 45f), LayerObstacle, chairMat);

            var grandma = new GameObject("Grandma") { layer = LayerWatcher };
            grandma.transform.position = new Vector3(0f, 24f, -150f);
            Prim(PrimitiveType.Capsule, "Body", grandma.transform, new Vector3(0f, 46f, -152f), Quaternion.identity,
                new Vector3(22f, 22f, 18f), LayerWatcher, bodyMat);

            // Head pivots; Eyes is its child so it turns with her gaze. Seated eye height ~69 u.
            var head = new GameObject("Head") { layer = LayerWatcher }.transform;
            head.SetParent(grandma.transform, false);
            head.position = new Vector3(0f, 72f, -146f);
            var headMesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, head.position, Quaternion.identity, Vector3.one * 16f, LayerWatcher, bodyMat);
            Object.DestroyImmediate(headMesh.GetComponent<Collider>());
            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0f, -3f, 6f);

            // Lap target almost straight below the eyes (gaze ~88° down), so her 110° knitting cone
            // stays off the start area, the gifts and the tree. At ~80° its top edge reached
            // Momiq's start point, so he could be seen while the needles were still clicking.
            var lap = new GameObject("LapTarget").transform;
            lap.SetParent(grandma.transform, false);
            lap.position = new Vector3(0f, 30f, -145f);

            var audio = head.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var watcher = grandma.AddComponent<Watcher>();
            SetRef(watcher, "tuning", watcherTuning);
            SetRef(watcher, "eyes", eyes);
            SetRef(watcher, "target", momiq);
            var behaviour = grandma.AddComponent<GrandmaBehaviour>();
            SetRef(behaviour, "tuning", grandmaTuning);
            SetRef(behaviour, "head", head);
            SetRef(behaviour, "lapTarget", lap);
            SetRef(behaviour, "treeTarget", trunk);
            SetRef(behaviour, "momiq", momiq);
            SetRef(behaviour, "clickSource", audio);
        }

        // Room layout for Mom (60x scale, the tree at the origin, Grandma's chair to the south):
        // the kitchen is east, through a door in the east wall; the dining table is north-west.
        // Her walk passes ~85 u north of the trunk, so the tree hides Momiq from one of the
        // two women at a time.
        private const float WallX = 150f, WallThickness = 6f, WallHeight = 160f;
        private const float DoorZ = 100f, DoorWidth = 60f, DoorHeight = 126f;
        private static readonly Vector3 KitchenSpot = new Vector3(220f, 0f, 60f); // hidden from the tree by the wall
        private static readonly Vector3 TableCenter = new Vector3(-75f, 0f, 120f);
        private static readonly Vector3 TableSize = new Vector3(90f, 45f, 54f);    // 1.5 × 0.75 × 0.9 m
        private const float MomRadius = 15f, MomHeight = 99f, MomEyeHeight = 91f;   // 1.65 m tall

        private static void BuildKitchenAndTable(Transform room, Material floorMat, Material wallMat, Material tableMat)
        {
            float doorMin = DoorZ - DoorWidth / 2f, doorMax = DoorZ + DoorWidth / 2f;
            const float roomMinZ = -180f, roomMaxZ = 180f;
            float wx = WallX + WallThickness / 2f;
            Prim(PrimitiveType.Cube, "EastWall_South", room, new Vector3(wx, WallHeight / 2f, (roomMinZ + doorMin) / 2f), Quaternion.identity,
                new Vector3(WallThickness, WallHeight, doorMin - roomMinZ), LayerObstacle, wallMat);
            Prim(PrimitiveType.Cube, "EastWall_North", room, new Vector3(wx, WallHeight / 2f, (doorMax + roomMaxZ) / 2f), Quaternion.identity,
                new Vector3(WallThickness, WallHeight, roomMaxZ - doorMax), LayerObstacle, wallMat);
            Prim(PrimitiveType.Cube, "KitchenDoor_Top", room, new Vector3(wx, (DoorHeight + WallHeight) / 2f, DoorZ), Quaternion.identity,
                new Vector3(WallThickness, WallHeight - DoorHeight, DoorWidth), LayerObstacle, wallMat);
            Prim(PrimitiveType.Cube, "KitchenFloor", room, new Vector3(WallX + 60f, -0.5f, 110f), Quaternion.identity,
                new Vector3(120f, 1f, 160f), LayerObstacle, floorMat);

            var table = new GameObject("DiningTable").transform;
            table.SetParent(room, false);
            Prim(PrimitiveType.Cube, "Top", table, TableCenter + Vector3.up * (TableSize.y - 2f), Quaternion.identity,
                new Vector3(TableSize.x, 4f, TableSize.z), LayerObstacle, tableMat);
            for (int i = 0; i < 4; i++)
            {
                float lx = (i % 2 == 0 ? -1f : 1f) * (TableSize.x / 2f - 4f), lz = (i < 2 ? -1f : 1f) * (TableSize.z / 2f - 4f);
                Prim(PrimitiveType.Cube, $"Leg_{i}", table, TableCenter + new Vector3(lx, (TableSize.y - 4f) / 2f, lz), Quaternion.identity,
                    new Vector3(4f, TableSize.y - 4f, 4f), LayerObstacle, tableMat);
            }
        }

        private static GameObject BuildMom(WatcherTuning watcherTuning, MomTuning momTuning, MomiqController momiq, Transform trunk, Material bodyMat,
            Material dishMat, Material phoneMat)
        {
            var points = new GameObject("MomPoints").transform;
            var kitchen = new GameObject("KitchenSpot").transform;
            kitchen.SetParent(points, false);
            kitchen.position = KitchenSpot;
            var tableSpot = new GameObject("TableSpot").transform;     // her side of the table, facing it
            tableSpot.SetParent(points, false);
            tableSpot.position = TableCenter + new Vector3(0f, 0f, -(TableSize.z / 2f + MomRadius));
            var tableLook = new GameObject("TableLookTarget").transform;
            tableLook.SetParent(points, false);
            tableLook.position = TableCenter + new Vector3(0f, TableSize.y, -TableSize.z / 4f);

            var mom = new GameObject("Mom") { layer = LayerWatcher };
            mom.transform.SetPositionAndRotation(KitchenSpot, Quaternion.LookRotation(Vector3.right)); // facing away from the room
            // No colliders: nothing needs to bump into her, and she must not block anyone's sight.
            var body = Prim(PrimitiveType.Capsule, "Body", mom.transform, KitchenSpot + Vector3.up * 42f, mom.transform.rotation,
                new Vector3(MomRadius * 2f, 40f, MomRadius * 1.5f), LayerWatcher, bodyMat);
            Object.DestroyImmediate(body.GetComponent<Collider>());

            var head = new GameObject("Head") { layer = LayerWatcher }.transform;
            head.SetParent(mom.transform, false);
            head.localPosition = new Vector3(0f, MomEyeHeight - 1f, 0f);
            var headMesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, head.position, mom.transform.rotation, Vector3.one * 16f, LayerWatcher, bodyMat);
            Object.DestroyImmediate(headMesh.GetComponent<Collider>());
            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0f, 1f, 7f);

            var agent = mom.AddComponent<NavMeshAgent>();
            agent.radius = MomRadius;
            agent.height = MomHeight;
            agent.speed = momTuning.walkSpeed;
            agent.angularSpeed = 540f;
            agent.acceleration = 400f;      // she starts and stops like a person, not a car
            agent.stoppingDistance = 2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // she is the only walker

            var audio = mom.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f; // volume is set from her distance to the tree, so the tell is the same wherever the camera is

            var watcher = mom.AddComponent<Watcher>();
            SetString(watcher, "displayName", "Mom");
            SetRef(watcher, "tuning", watcherTuning);
            SetRef(watcher, "eyes", eyes);
            SetRef(watcher, "target", momiq);
            var behaviour = mom.AddComponent<MomBehaviour>();
            SetRef(behaviour, "tuning", momTuning);
            SetRef(behaviour, "head", head);
            SetRef(behaviour, "kitchenSpot", kitchen);
            SetRef(behaviour, "tableSpot", tableSpot);
            SetRef(behaviour, "tableLookTarget", tableLook);
            SetRef(behaviour, "treeTarget", trunk);
            SetRef(behaviour, "momiq", momiq);
            SetRef(behaviour, "stepSource", audio);

            // Props, off until used: a dish held out in front (9 PM), a phone held below her face.
            var dish = Prim(PrimitiveType.Cylinder, "Dish", mom.transform, mom.transform.TransformPoint(new Vector3(0f, 58f, 16f)),
                mom.transform.rotation, new Vector3(18f, 0.6f, 18f), LayerWatcher, dishMat);
            Object.DestroyImmediate(dish.GetComponent<Collider>());
            dish.SetActive(false);
            var phone = Prim(PrimitiveType.Cube, "Phone", mom.transform, mom.transform.TransformPoint(new Vector3(0f, 66f, 14f)),
                mom.transform.rotation * Quaternion.Euler(-40f, 0f, 0f), new Vector3(4f, 8f, 0.8f), LayerWatcher, phoneMat);
            Object.DestroyImmediate(phone.GetComponent<Collider>());
            phone.SetActive(false);
            SetRef(behaviour, "dish", dish);
            SetRef(behaviour, "phone", phone);
            return mom;
        }

        // Laylo (8) runs a loop: once round the tree (radius 45 u, clear of the gifts and the
        // lowest branch tips), then round the dining table's far end and back. Flat points (x, z).
        private static readonly Vector2[] KidLoop =
        {
            new Vector2(45f, 0f), new Vector2(32f, -32f), new Vector2(0f, -45f), new Vector2(-32f, -32f),
            new Vector2(-45f, 0f), new Vector2(-32f, 32f), new Vector2(-10f, 55f),   // round the tree
            new Vector2(-138f, 55f), new Vector2(-138f, 172f), new Vector2(15f, 172f), // round the table
            new Vector2(50f, 100f),                                                    // back to the tree
        };
        private static readonly Vector3 KidKitchenSpot = new Vector3(245f, 0f, 45f); // behind the wall, out of Mom's way
        private const float KidRadius = 8f, KidHeight = 75f, KidEyeHeight = 69f;     // ~1.25 m tall, eyes ~1.15 m
        private const float KidViewDistance = 200f, KidBaseRate = 40f, KidCloseDistance = 80f, KidCloseMultiplier = 1.6f, KidFarDistance = 160f, KidFocusTime = 0.3f;

        private static GameObject BuildKid(WatcherTuning watcherTuning, KidTuning kidTuning, MomiqController momiq, Transform trunk, Material bodyMat)
        {
            var points = new GameObject("KidLoop").transform;
            var loop = new Transform[KidLoop.Length];
            for (int i = 0; i < KidLoop.Length; i++)
            {
                loop[i] = new GameObject($"Point_{i:00}").transform;
                loop[i].SetParent(points, false);
                loop[i].position = new Vector3(KidLoop[i].x, 0f, KidLoop[i].y);
            }

            var kitchen = new GameObject("KitchenSpot").transform; // where she hides after the phone call
            kitchen.SetParent(points, false);
            kitchen.position = KidKitchenSpot;

            Vector3 start = loop[0].position;
            var kid = new GameObject("Laylo") { layer = LayerWatcher };
            kid.transform.SetPositionAndRotation(start, Quaternion.LookRotation(loop[1].position - start));
            var body = Prim(PrimitiveType.Capsule, "Body", kid.transform, start + Vector3.up * 32f, kid.transform.rotation,
                new Vector3(KidRadius * 2.4f, 30f, KidRadius * 2f), LayerWatcher, bodyMat);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var head = new GameObject("Head") { layer = LayerWatcher }.transform;
            head.SetParent(kid.transform, false);
            head.localPosition = new Vector3(0f, KidEyeHeight - 1f, 0f);
            var headMesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, head.position, kid.transform.rotation, Vector3.one * 14f, LayerWatcher, bodyMat);
            Object.DestroyImmediate(headMesh.GetComponent<Collider>());
            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0f, 1f, 6f);

            var agent = kid.AddComponent<NavMeshAgent>();
            agent.radius = KidRadius;
            agent.height = KidHeight;
            agent.speed = kidTuning.runSpeed;
            agent.angularSpeed = 1080f;
            agent.acceleration = 500f;      // stops from full speed in ~0.3 s: the skid during the giggle
            agent.stoppingDistance = 0f;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

            var audio = kid.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f; // volume comes from her distance to the tree, wherever the camera is

            var watcher = kid.AddComponent<Watcher>();
            SetString(watcher, "displayName", "Laylo");
            SetRef(watcher, "tuning", watcherTuning);
            SetRef(watcher, "eyes", eyes);
            SetRef(watcher, "target", momiq);
            var behaviour = kid.AddComponent<KidBehaviour>();
            SetRef(behaviour, "tuning", kidTuning);
            SetRef(behaviour, "kitchenSpot", kitchen);
            SetRef(behaviour, "head", head);
            SetRef(behaviour, "treeTarget", trunk);
            SetRef(behaviour, "momiq", momiq);
            SetRef(behaviour, "voiceSource", audio);
            var so = new SerializedObject(behaviour);
            var arr = so.FindProperty("loop");
            arr.arraySize = loop.Length;
            for (int i = 0; i < loop.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = loop[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return kid;
        }

        // The 9 PM guest comes in from the hall (behind the kitchen door) and sits at the table's
        // end nearest the tree. To look at the tree she turns her head ~95°: a clear, readable turn.
        private static readonly Vector3 GuestHallSpot = new Vector3(240f, 0f, 150f);
        private const float GuestSeatGap = 16f, GuestSeatHeight = 27f;

        private static GameObject BuildGuest(WatcherTuning watcherTuning, GuestTuning guestTuning, MomiqController momiq, Transform trunk,
            Material bodyMat, Material chairMat)
        {
            var points = new GameObject("GuestPoints").transform;
            var seat = new GameObject("SeatSpot").transform;
            seat.SetParent(points, false);
            seat.position = TableCenter + new Vector3(TableSize.x / 2f + GuestSeatGap, 0f, 0f);
            var chatLook = new GameObject("ChatLookTarget").transform; // the far end of the table, at a seated face's height
            chatLook.SetParent(points, false);
            chatLook.position = TableCenter + new Vector3(-TableSize.x / 2f - 10f, MomEyeHeight - guestTuning.sitDrop, 0f);

            // Chair: looks only. No collider, so it stays out of the NavMesh and nobody's sight.
            var chair = new GameObject("GuestChair").transform;
            chair.SetParent(points, false);
            var chairSeat = Prim(PrimitiveType.Cube, "Seat", chair, seat.position + Vector3.up * (GuestSeatHeight - 2f), Quaternion.identity,
                new Vector3(26f, 4f, 26f), 0, chairMat);
            Object.DestroyImmediate(chairSeat.GetComponent<Collider>());
            var chairBack = Prim(PrimitiveType.Cube, "Back", chair, seat.position + new Vector3(13f, GuestSeatHeight + 20f, 0f), Quaternion.identity,
                new Vector3(4f, 44f, 26f), 0, chairMat);
            Object.DestroyImmediate(chairBack.GetComponent<Collider>());

            var guest = new GameObject("Guest") { layer = LayerWatcher };
            guest.transform.SetPositionAndRotation(GuestHallSpot, Quaternion.LookRotation(Vector3.left)); // facing the kitchen door
            var body = Prim(PrimitiveType.Capsule, "Body", guest.transform, GuestHallSpot + Vector3.up * 42f, guest.transform.rotation,
                new Vector3(MomRadius * 2f, 40f, MomRadius * 1.5f), LayerWatcher, bodyMat);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var head = new GameObject("Head") { layer = LayerWatcher }.transform;
            head.SetParent(guest.transform, false);
            head.localPosition = new Vector3(0f, MomEyeHeight - 1f, 0f);
            var headMesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, head.position, guest.transform.rotation, Vector3.one * 16f, LayerWatcher, bodyMat);
            Object.DestroyImmediate(headMesh.GetComponent<Collider>());
            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0f, 1f, 7f);

            var agent = guest.AddComponent<NavMeshAgent>();
            agent.radius = MomRadius;
            agent.height = MomHeight;
            agent.speed = guestTuning.walkSpeed;
            agent.angularSpeed = 540f;
            agent.acceleration = 400f;
            agent.stoppingDistance = 2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // she and Mom may brush past each other

            // Same for the bell and the chatter: not 3D, so the tell sounds the same wherever the camera is.
            var chatter = guest.AddComponent<AudioSource>();
            chatter.playOnAwake = false;
            chatter.loop = true;
            chatter.spatialBlend = 0f;
            var bell = guest.AddComponent<AudioSource>();
            bell.playOnAwake = false;
            bell.spatialBlend = 0f;

            var watcher = guest.AddComponent<Watcher>();
            SetString(watcher, "displayName", "Guest");
            SetRef(watcher, "tuning", watcherTuning);
            SetRef(watcher, "eyes", eyes);
            SetRef(watcher, "target", momiq);
            var behaviour = guest.AddComponent<GuestBehaviour>();
            SetRef(behaviour, "tuning", guestTuning);
            SetRef(behaviour, "head", head);
            SetRef(behaviour, "body", body.transform);
            SetRef(behaviour, "seatSpot", seat);
            SetRef(behaviour, "chatLookTarget", chatLook);
            SetRef(behaviour, "treeTarget", trunk);
            SetRef(behaviour, "momiq", momiq);
            SetRef(behaviour, "chatterSource", chatter);
            SetRef(behaviour, "bellSource", bell);
            return guest;
        }

        // Walkable floor for Mom: everything on the Obstacle layer (floors, walls, furniture, trunk),
        // baked for the Humanoid agent type. Branches and gifts are left out on purpose.
        // Saved next to the scene, like the NavMesh Surface's own Bake button does.
        private static void BakeRoomNavMesh(GameObject room)
        {
            var surface = room.AddComponent<NavMeshSurface>();
            surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;
            surface.collectObjects = CollectObjects.All;
            surface.layerMask = 1 << LayerObstacle;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.5f;       // the room is huge at 60x; finer voxels only slow the bake
            Physics.SyncTransforms();
            surface.BuildNavMesh();

            string folder = Path.ChangeExtension(ScenePath, null);
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(ScenePath), Path.GetFileName(folder));
            string assetPath = folder + "/NavMesh-Room.asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        }

        private static CanvasGroup BuildHud(MomiqController momiq, GripSystem grip, Sprite ring, Sprite eyeOpen, Sprite eyeClosed, Sprite white,
            out Text clockText, out SubtitleUI subtitles)
        {
            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Font font = Letter();

            // Grip ring (follows Momiq on screen).
            var ringRt = UiNode("GripRing", canvasGo.transform, new Vector2(80f, 80f));
            ringRt.anchorMin = ringRt.anchorMax = Vector2.zero;
            var ringGroup = ringRt.gameObject.AddComponent<CanvasGroup>();
            ringGroup.alpha = 0f;
            ringGroup.blocksRaycasts = false;
            var back = UiNode("Back", ringRt, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(back.rectTransform);
            back.sprite = ring;
            back.color = new Color(0f, 0f, 0f, 0.45f);
            back.raycastTarget = false;
            var fill = UiNode("Fill", ringRt, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(fill.rectTransform);
            fill.sprite = ring;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.raycastTarget = false;
            var ringUi = ringRt.gameObject.AddComponent<GripRingUI>();
            SetRef(ringUi, "grip", grip);
            SetRef(ringUi, "momiq", momiq);
            SetRef(ringUi, "fill", fill);
            SetRef(ringUi, "group", ringGroup);

            // Suspicion eyes, top centre.
            var bar = UiNode("SuspicionBar", canvasGo.transform, new Vector2(900f, 134f));
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -8f);
            var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 0f;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            // The plate is the icon itself, so the eye on it can be read in front of a lamp or the snow.
            RectTransform template = Picture("EyeTemplate", bar, new Vector2(186f, 134f), PlateSprite(), new Color(Night.r, Night.g, Night.b, 0.6f)).rectTransform;
            Image eyeImg = Picture("Eye", template, new Vector2(116f, 58f), eyeClosed, Color.white);
            eyeImg.rectTransform.anchoredPosition = new Vector2(0f, 21f);
            Picture("Track", template, new Vector2(104f, 5f), white, new Color(1f, 1f, 1f, 0.16f)).rectTransform.anchoredPosition = new Vector2(0f, -14f);
            var meter = UiNode("Fill", template, new Vector2(104f, 5f)).gameObject.AddComponent<Image>();
            meter.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            meter.sprite = white;
            meter.type = Image.Type.Filled;
            meter.fillMethod = Image.FillMethod.Horizontal;
            meter.fillAmount = 0f;
            meter.raycastTarget = false;
            var label = UiNode("Label", template, new Vector2(200f, 30f)).gameObject.AddComponent<Text>();
            label.rectTransform.anchoredPosition = new Vector2(0f, -35f);
            label.font = font;
            label.fontSize = 23;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Cream;
            label.raycastTarget = false;
            Shade(label);
            var suspicion = bar.gameObject.AddComponent<SuspicionUI>();
            SetRef(suspicion, "iconTemplate", template);
            SetRef(suspicion, "eyeOpen", eyeOpen);
            SetRef(suspicion, "eyeClosed", eyeClosed);

            // Evening clock, top left.
            Image face = Picture("ClockFace", canvasGo.transform, new Vector2(74f, 74f), ClockSprite(), Gold);
            Pin(face.rectTransform, new Vector2(0f, 1f), new Vector2(42f, -30f));
            RectTransform Hand(string name, Vector2 size) => Picture(name, face.transform, size, HandSprite(), Gold).rectTransform;
            RectTransform hours = Hand("Hours", new Vector2(8f, 46f)), minutes = Hand("Minutes", new Vector2(6f, 64f));
            var hands = face.gameObject.AddComponent<ClockFaceUI>();
            SetRef(hands, "hourHand", hours);
            SetRef(hands, "minuteHand", minutes);
            clockText = UiNode("Clock", canvasGo.transform, new Vector2(230f, 70f)).gameObject.AddComponent<Text>();
            clockText.rectTransform.anchorMin = clockText.rectTransform.anchorMax = clockText.rectTransform.pivot = new Vector2(0f, 1f);
            clockText.rectTransform.anchoredPosition = new Vector2(132f, -32f);
            clockText.font = font;
            clockText.fontSize = 44;
            clockText.alignment = TextAnchor.MiddleLeft;
            clockText.horizontalOverflow = HorizontalWrapMode.Overflow;
            clockText.color = Cream;
            clockText.raycastTarget = false;
            Shade(clockText);
            Image clockPlate = Picture("ClockPlate", canvasGo.transform, new Vector2(390f, 134f), PlateSprite(), new Color(Night.r, Night.g, Night.b, 0.6f));
            Pin(clockPlate.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f));
            clockPlate.transform.SetSiblingIndex(face.transform.GetSiblingIndex());

            // Subtitles (talking ornaments), just above the message line.
            var sub = UiNode("Subtitle", canvasGo.transform, new Vector2(1500f, 110f)).gameObject.AddComponent<Text>();
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            sub.rectTransform.pivot = new Vector2(0.5f, 0f); // big subtitles grow upward, away from the message line
            sub.rectTransform.anchoredPosition = new Vector2(0f, 214f);
            sub.font = font;
            sub.fontSize = 36;
            sub.alignment = TextAnchor.LowerCenter;
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            sub.verticalOverflow = VerticalWrapMode.Overflow;
            sub.color = Cream;
            sub.raycastTarget = false;
            Shade(sub, 0.85f);
            PutPlate(sub, 0.7f);
            sub.gameObject.AddComponent<SubtitleSize>();
            subtitles = sub.gameObject.AddComponent<SubtitleUI>();

            // Message line, bottom centre.
            var msg = UiNode("Message", canvasGo.transform, new Vector2(1400f, 80f)).gameObject.AddComponent<Text>();
            msg.rectTransform.anchorMin = msg.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            msg.rectTransform.anchoredPosition = new Vector2(0f, 151f);
            msg.font = Letter(Letters.Italic);
            msg.fontSize = 40;
            msg.alignment = TextAnchor.MiddleCenter;
            msg.verticalOverflow = VerticalWrapMode.Overflow; // two lines in a narrow window
            msg.color = Cream;
            msg.raycastTarget = false;
            Shade(msg, 0.85f);
            PutPlate(msg, 0.7f);
            var hud = msg.gameObject.AddComponent<HudMessageUI>();
            SetRef(hud, "text", msg);

            // Black fade for respawns (drawn last = on top).
            var fadeImg = UiNode("Fade", canvasGo.transform, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(fadeImg.rectTransform);
            fadeImg.color = Color.black;
            fadeImg.raycastTarget = false;
            var fade = fadeImg.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            return fade;
        }

        private static Checkpoint MakeCheckpoint(string name, Transform parent, Vector3 floorPoint, int order)
        {
            var go = new GameObject(name) { layer = LayerIgnoreRaycast, tag = "Checkpoint" };
            go.transform.SetParent(parent, false);
            go.transform.position = floorPoint;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(4f, 3f, 4f);
            box.center = new Vector3(0f, 1.5f, 0f);
            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(go.transform, false);
            spawn.localPosition = new Vector3(0f, 0.05f, 0f);
            var cp = go.AddComponent<Checkpoint>();
            SetInt(cp, "order", order);
            SetRef(cp, "spawnPoint", spawn);
            return cp;
        }

        /// <summary>Point on top of a branch, <paramref name="distanceFromTrunk"/> out along it.</summary>
        private static Vector3 BranchTop((Vector3 dir, float y, float length) b, float distanceFromTrunk) =>
            new Vector3(0f, b.y + BranchRadius, 0f) + b.dir * (TrunkRadius + distanceFromTrunk);

        // ================= Helpers =================

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 position, Quaternion rotation,
            Vector3 scale, int layer, Material mat, string tag = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            if (tag != null) go.tag = tag;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static RectTransform UiNode(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerUI };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Fills StageClock.stages: (title, hour, minute, first checkpoint order, who to switch on).
        private static void SetStages(StageClock clock, params (string title, int hour, int minute, int fromOrder, GameObject[] switchOn)[] list)
        {
            var so = new SerializedObject(clock);
            var arr = so.FindProperty("stages");
            arr.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("title").stringValue = list[i].title;
                e.FindPropertyRelative("hour").intValue = list[i].hour;
                e.FindPropertyRelative("minute").intValue = list[i].minute;
                e.FindPropertyRelative("fromCheckpointOrder").intValue = list[i].fromOrder;
                var on = e.FindPropertyRelative("switchOn");
                on.arraySize = list[i].switchOn.Length;
                for (int j = 0; j < list[i].switchOn.Length; j++) on.GetArrayElementAtIndex(j).objectReferenceValue = list[i].switchOn[j];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // A cat is ~45 cm long; at 60x that is ~27 u, so he lies along the 45 u armrest and spills over its sides.
        private static readonly Vector3 MoshSleepCenter = new Vector3(22f, 45.5f, -151f); // on Arm_R (top at y 40)
        private const float MoshLength = 26f, MoshWidth = 14f, MoshHeight = 11f, MoshHead = 10f, MoshTailHalf = 7f;
        // Mosh's wander spots (feet positions) and where he can go from each. 0 = asleep on the
        // armrest. The big gift (top 10.5 u) is his step toward the lowest branches.
        private static readonly (string name, Vector3 feet, int[] next)[] MoshSpots =
        {
            ("Armrest", new Vector3(22f, 40f, -151f), new[] { 1 }),
            ("ArmFrontEdge", new Vector3(22f, 40f, -133f), new[] { 0, 2 }),  // hops down from the front of the arm
            ("ChairFront", new Vector3(22f, 0f, -95f), new[] { 1, 3, 8 }),
            ("FloorSE", new Vector3(34f, 0f, -30f), new[] { 2, 4 }),
            ("FloorE", new Vector3(36f, 0f, 6f), new[] { 3, 5, 6 }),
            ("BigGift", new Vector3(13f, 10.5f, 8.5f), new[] { 4 }),  // only from the east: Branch_00 is over the north side
            ("FloorN", new Vector3(12f, 0f, 34f), new[] { 4, 7 }),
            ("FloorW", new Vector3(-32f, 0f, 8f), new[] { 6, 8 }),
            ("FloorSW", new Vector3(-28f, 0f, -40f), new[] { 7, 2 }),
        };

        private static CatBehaviour BuildMosh(CatTuning tuning, MomiqController momiq, Transform trunk, Material catMat, Material noseMat)
        {
            var root = new GameObject("Mosh").transform;

            // Body: an unscaled pivot pointing nose-first toward the tree (+Z), so it can tilt up to sit.
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.position = MoshSleepCenter;
            var mesh = Prim(PrimitiveType.Capsule, "BodyMesh", body, MoshSleepCenter, Quaternion.Euler(90f, 0f, 0f),
                new Vector3(MoshWidth, MoshLength / 2f, MoshHeight), 0, catMat);
            // Tail: a pivot at its base (its local up = the tail's direction), the mesh above it.
            // Asleep it curls round to his side.
            var tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(body, false);
            tailPivot.localPosition = new Vector3(0f, 1f, -MoshLength / 2f + 2f);
            tailPivot.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var tail = Prim(PrimitiveType.Capsule, "Tail", tailPivot, Vector3.zero, Quaternion.identity, new Vector3(3f, MoshTailHalf, 3f), 0, catMat);
            tail.transform.localPosition = new Vector3(0f, MoshTailHalf, 0f);
            tail.transform.localRotation = Quaternion.identity;

            // Head (ears and nose show which way he looks). Asleep: low, tucked at the front.
            Vector3 headSleep = MoshSleepCenter + new Vector3(2f, -1f, MoshLength / 2f - 2f);
            var head = Prim(PrimitiveType.Sphere, "Head", root, headSleep, Quaternion.Euler(0f, -40f, 0f),
                Vector3.one * MoshHead, 0, catMat).transform;
            var earL = Prim(PrimitiveType.Cube, "Ear_L", head, Vector3.zero, Quaternion.identity, new Vector3(0.3f, 0.4f, 0.12f), 0, catMat);
            var earR = Prim(PrimitiveType.Cube, "Ear_R", head, Vector3.zero, Quaternion.identity, new Vector3(0.3f, 0.4f, 0.12f), 0, catMat);
            var nose = Prim(PrimitiveType.Sphere, "Nose", head, Vector3.zero, Quaternion.identity, Vector3.one * 0.18f, 0, noseMat);
            earL.transform.localPosition = new Vector3(-0.25f, 0.45f, 0f);
            earL.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            earR.transform.localPosition = new Vector3(0.25f, 0.45f, 0f);
            earR.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
            nose.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            // No colliders: he must not block anyone's sight, and his pounce is checked by distance.
            foreach (var go in new[] { mesh, tail, head.gameObject, earL, earR, nose }) Object.DestroyImmediate(go.GetComponent<Collider>());

            // Where he wanders. Each pair he moves between is a clear straight walk or hop.
            var spotsRoot = new GameObject("CatSpots").transform;
            spotsRoot.SetParent(root, false);
            var spotTransforms = new Transform[MoshSpots.Length];
            for (int i = 0; i < MoshSpots.Length; i++)
            {
                spotTransforms[i] = new GameObject($"Spot_{i}_{MoshSpots[i].name}").transform;
                spotTransforms[i].SetParent(spotsRoot, false);
                spotTransforms[i].position = MoshSpots[i].feet;
            }

            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f; // heard clearly from up the tree: his sounds are cues

            var cat = root.gameObject.AddComponent<CatBehaviour>();
            SetRef(cat, "tuning", tuning);
            SetRef(cat, "body", body);
            SetRef(cat, "head", head);
            SetRef(cat, "tail", tailPivot);
            SetRef(cat, "treeTarget", trunk);
            SetRef(cat, "momiq", momiq);
            SetRef(cat, "voice", audio);
            var so = new SerializedObject(cat);
            var arr = so.FindProperty("spots");
            arr.arraySize = MoshSpots.Length;
            for (int i = 0; i < MoshSpots.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("point").objectReferenceValue = spotTransforms[i];
                var next = e.FindPropertyRelative("next");
                next.arraySize = MoshSpots[i].next.Length;
                for (int j = 0; j < MoshSpots[i].next.Length; j++) next.GetArrayElementAtIndex(j).intValue = MoshSpots[i].next[j];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return cat;
        }

        private static readonly Color MomNameColor = new Color(0.65f, 0.85f, 0.7f); // in subtitles

        // What both chases need: the one at 11:30 PM and the last one at midnight.
        private static CatChase AddChase(CatBehaviour mosh, CatChaseTuning tuning, MomiqController momiq, Transform trunk, Transform tree, Checkpoint startsAt)
        {
            var chase = mosh.gameObject.AddComponent<CatChase>();
            SetRef(chase, "tuning", tuning);
            SetRef(chase, "momiq", momiq);
            SetRef(chase, "trunk", trunk);
            SetRef(chase, "startsAt", startsAt);
            SetRef(chase, "voice", mosh.GetComponent<AudioSource>());
            // Only the branches that exist, lowest first: the chase counts on the order, not on the numbers.
            SetRefs(chase, "branches", Enumerable.Range(0, BranchCount).Where(i => !LeftOutForDetour(i))
                .Select(i => (Object)tree.Find($"Branch_{i:00}")).ToArray());
            return chase;
        }

        private static CatChase BuildChase(CatBehaviour mosh, CatChaseTuning tuning, MomiqController momiq, Transform trunk, Transform tree,
            Checkpoint startsAt, Checkpoint endsAt, TalkingOrnament storyFirst, CandyOrnament candy, Dancer mom, SubtitleUI subtitles)
        {
            CatChase chase = AddChase(mosh, tuning, momiq, trunk, tree, startsAt);
            SetRef(chase, "endsAt", endsAt);
            SetRef(chase, "storyFirst", storyFirst);
            SetRef(chase, "candy", candy);
            SetRef(chase, "mom", mom);
            SetRef(chase, "subtitles", subtitles);
            SetRef(chase, "scolding", LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/MoshGetDown.asset", asset =>
            {
                asset.saveId = "mosh_get_down";
                asset.lines = new[] { new StoryDialogue.Line { speaker = "Mom", color = MomNameColor, text = "Mosh, get down!" } };
            }));
            return chase;
        }

        // Right edge, below the mirror picture: a line with Momiq (white dot) on top and Mosh's face climbing it.
        private static void BuildChaseMeter(CatChase chase, Transform hudCanvas, Sprite white, Sprite disc, Sprite catFace)
        {
            var root = UiNode("ChaseMeter", hudCanvas, new Vector2(120f, 300f));
            root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
            root.anchoredPosition = new Vector2(-100f, -40f);
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            RectTransform line = MeterImage("Line", root, new Vector2(6f, 260f), white, new Color(1f, 1f, 1f, 0.45f));
            RectTransform mark = MeterImage("LeapMark", line, new Vector2(44f, 5f), white, Color.white);
            RectTransform momiqDot = MeterImage("Momiq", line, new Vector2(26f, 26f), disc, Color.white);
            RectTransform face = MeterImage("Mosh", line, new Vector2(62f, 62f), catFace, Color.white);
            // Hung from the top of the line, so "x units below Momiq" is simply a distance down.
            foreach (RectTransform rt in new[] { mark, momiqDot, face }) rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            var ui = root.gameObject.AddComponent<ChaseUI>();
            SetRef(ui, "chase", chase);
            SetRef(ui, "line", line);
            SetRef(ui, "face", face.GetComponent<Image>());
            SetRef(ui, "leapMark", mark);
        }

        private static RectTransform MeterImage(string name, Transform parent, Vector2 size, Sprite sprite, Color color)
        {
            var image = UiNode(name, parent, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.gameObject.AddComponent<Outline>();
            return image.rectTransform;
        }

        // A round face, two pointed ears, two holes for eyes.
        private static float CatFaceAlpha(float x, float y)
        {
            float head = 32f - Mathf.Sqrt(x * x + (y + 10f) * (y + 10f));
            float ear = Mathf.Min(44f - y, Mathf.Min(y, 14f - (y - 6f) * 0.36f - Mathf.Abs(Mathf.Abs(x) - 19f)));
            float ax = Mathf.Abs(x) - 12f;
            float eye = 6f - Mathf.Sqrt(ax * ax + (y + 6f) * (y + 6f));
            return Mathf.Min(Edge(Mathf.Max(head, ear)), 1f - Edge(eye));
        }

        // Candy ornaments: which branch, and how far out along it. Two low ones, where Mosh hunts
        // (to send him off), one in the glass belt. Each hangs beside its branch on a short thread.
        // The last one is for his chase up the tree. It hangs near the tip: Grab is also the climbing button,
        // so on the way up, close to the trunk, it must be out of reach.
        private static readonly (int branch, float fromTrunk)[] CandySpots = { (2, 6f), (5, 5f), (21, 5.4f), (39, 5.2f) };
        // Sideways from the branch's middle line, on the side away from the branch below: standing there to climb on,
        // Momiq would knock the candy down instead of grabbing the branch.
        private const float CandySide = -1.2f;
        private const float CandyTwigUp = 0.3f;        // the thread hangs from a twig this far above the branch's middle line
        private const float CandyThread = 0.3f;
        private const float CandyLength = 1.6f, CandyWidth = 0.9f, CandyTwist = 0.45f;

        private static CandyOrnament BuildCandy(string name, Transform parent, (Vector3 dir, float y, float length) b, float fromTrunk,
            CandyTuning tuning, MomiqController momiq, Material candyMat, Material wrapMat, Material threadMat)
        {
            Vector3 side = Vector3.Cross(Vector3.up, b.dir).normalized;
            Vector3 twig = BranchTop(b, fromTrunk) - Vector3.up * BranchRadius + Vector3.up * CandyTwigUp + side * CandySide;
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = twig;

            var thread = Prim(PrimitiveType.Cylinder, "Thread", root, twig - Vector3.up * (CandyThread / 2f), Quaternion.identity,
                new Vector3(0.05f, CandyThread / 2f, 0.05f), LayerIgnoreRaycast, threadMat);
            // A wrapped sweet hanging from one twisted end: body plus a wrapper twist at each end.
            var candy = new GameObject("Candy").transform;
            candy.SetParent(root, false);
            candy.position = twig - Vector3.up * (CandyThread + CandyLength / 2f);
            var body = Prim(PrimitiveType.Capsule, "Body", candy, candy.position, Quaternion.identity,
                new Vector3(CandyWidth, CandyLength / 2f, CandyWidth), LayerIgnoreRaycast, candyMat);
            var top = Prim(PrimitiveType.Cube, "TwistTop", candy, candy.position + Vector3.up * (CandyLength / 2f),
                Quaternion.Euler(0f, 45f, 0f), Vector3.one * CandyTwist, LayerIgnoreRaycast, wrapMat);
            var bottom = Prim(PrimitiveType.Cube, "TwistBottom", candy, candy.position - Vector3.up * (CandyLength / 2f),
                Quaternion.Euler(0f, 45f, 0f), Vector3.one * CandyTwist, LayerIgnoreRaycast, wrapMat);
            // No colliders: knocking is by distance, and it must not block anyone's sight or Momiq's way.
            foreach (var go in new[] { thread, body, top, bottom }) Object.DestroyImmediate(go.GetComponent<Collider>());

            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0.3f; // mostly heard everywhere: the crash is the event of the moment

            var ornament = root.gameObject.AddComponent<CandyOrnament>();
            SetRef(ornament, "tuning", tuning);
            SetRef(ornament, "candy", candy);
            SetRef(ornament, "thread", thread);
            SetRef(ornament, "voice", audio);
            SetRef(ornament, "momiq", momiq);
            return ornament;
        }

        // The garland's button box: on the floor beside the tree, away from the gifts and Momiq's start,
        // next to the round-the-tree part of Laylo's loop. ~10 cm in real life.
        private static readonly Vector3 ButtonDirection = new Vector3(-1f, 0f, -1f).normalized;
        private const float ButtonDistance = 24f, ButtonStandDistance = 38f; // from the trunk's middle

        private static GarlandButton BuildGarlandButton(GarlandTuning tuning, Material boxMat, Material capMat, Material cableMat)
        {
            Vector3 spot = ButtonDirection * ButtonDistance;
            Quaternion facing = Quaternion.LookRotation(ButtonDirection);
            var root = new GameObject("GarlandButton");
            root.transform.SetPositionAndRotation(spot, facing);
            Prim(PrimitiveType.Cube, "Box", root.transform, spot + Vector3.up * 1.25f, facing, new Vector3(6f, 2.5f, 6f), LayerObstacle, boxMat);
            var cap = Prim(PrimitiveType.Cylinder, "Cap", root.transform, spot + Vector3.up * 2.9f, facing, new Vector3(3f, 0.6f, 3f), LayerIgnoreRaycast, capMat);
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            // The cable to the tree: looks only.
            float cableLength = ButtonDistance - TrunkRadius;
            var cable = Prim(PrimitiveType.Cylinder, "Cable", root.transform, ButtonDirection * (TrunkRadius + cableLength / 2f) + Vector3.up * 0.15f,
                Quaternion.FromToRotation(Vector3.up, ButtonDirection), new Vector3(0.3f, cableLength / 2f, 0.3f), LayerIgnoreRaycast, cableMat);
            Object.DestroyImmediate(cable.GetComponent<Collider>());
            var stand = new GameObject("StandSpot").transform;
            stand.SetParent(root.transform, false);
            stand.position = ButtonDirection * ButtonStandDistance;

            var click = root.AddComponent<AudioSource>();
            click.playOnAwake = false;
            click.spatialBlend = 0f;
            var button = root.AddComponent<GarlandButton>();
            SetRef(button, "tuning", tuning);
            SetRef(button, "standSpot", stand);
            SetRef(button, "cap", cap.transform);
            SetRef(button, "clickSource", click);
            return button;
        }

        private static GameObject BuildGarland(Transform tree, List<(Vector3 dir, float y, float length)> branches,
            GarlandTuning tuning, float hangDrop, Light roomLamp, Material bulbMat, Material wireMat)
        {
            var bulbs = new List<GarlandBulb>();
            for (int i = LightsFirstBranch; i <= TopLastBranch; i++)
            {
                var (dir, y, length) = branches[i];
                Transform branch = tree.Find($"Branch_{i:00}");
                // The side the spiral turns toward: farthest from the branch below, so this branch's
                // bulbs shine as little as possible on someone standing down there.
                Vector3 side = Vector3.Cross(dir, Vector3.up);
                for (int k = 0; k < BulbDistances.Length; k++)
                {
                    Vector3 onBranch = dir * (TrunkRadius + BulbDistances[k]) + Vector3.up * y;
                    Vector3 position = onBranch + side * BulbSide + Vector3.up * BulbUp;

                    // A child of the branch, so it bends with it. Undo the branch's stretched scale
                    // here, so everything below this object keeps its normal shape.
                    var root = new GameObject($"Bulb_{i:00}_{(k == 0 ? "Near" : "Far")}") { layer = LayerIgnoreRaycast };
                    root.transform.SetParent(branch, false);
                    root.transform.SetPositionAndRotation(position, branch.rotation);
                    Vector3 s = branch.localScale;
                    root.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

                    var glass = Prim(PrimitiveType.Sphere, "Glass", root.transform, position, branch.rotation,
                        Vector3.one * BulbDiameter, LayerIgnoreRaycast, bulbMat);
                    var renderer = glass.GetComponent<Renderer>();
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Vector3 toBulb = position - onBranch;
                    var stem = Prim(PrimitiveType.Cylinder, "Wire", root.transform, onBranch + toBulb / 2f,
                        Quaternion.FromToRotation(Vector3.up, toBulb), new Vector3(0.08f, toBulb.magnitude / 2f, 0.08f), LayerIgnoreRaycast, wireMat);
                    // Looks only: nothing to stand on, grab or hide behind.
                    Object.DestroyImmediate(glass.GetComponent<Collider>());
                    Object.DestroyImmediate(stem.GetComponent<Collider>());

                    var lamp = new GameObject("Light").AddComponent<Light>();
                    lamp.transform.SetParent(root.transform, false);
                    lamp.type = LightType.Point;
                    lamp.shadows = LightShadows.None;
                    lamp.enabled = false;

                    var bulb = root.AddComponent<GarlandBulb>();
                    SetInt(bulb, "stringIndex", (i + k) % 2);
                    SetRef(bulb, "glass", renderer);
                    SetRef(bulb, "pointLight", lamp);
                    bulbs.Add(bulb);
                }
            }

            var go = new GameObject("Garland");
            var hum = go.AddComponent<AudioSource>();
            hum.playOnAwake = false;
            hum.spatialBlend = 0f;
            var garland = go.AddComponent<Garland>();
            SetRef(garland, "tuning", tuning);
            SetRef(garland, "roomLamp", roomLamp);
            SetRef(garland, "humSource", hum);
            var so = new SerializedObject(garland);
            var list = so.FindProperty("bulbs");
            list.arraySize = bulbs.Count;
            for (int i = 0; i < bulbs.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = bulbs[i];
            // Above Momiq's feet on the last branch below, under his feet when he hangs from the first one.
            so.FindProperty("sectionBottom").floatValue = (branches[LightsFirstBranch - 1].y + BranchRadius
                + branches[LightsFirstBranch].y - hangDrop) / 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        private static void AddStartle(GameObject person, StartleTuning tuning)
        {
            Transform head = null;
            foreach (Transform t in person.GetComponentsInChildren<Transform>(true)) if (t.name == "Head") { head = t; break; }
            var startle = person.AddComponent<StartleReaction>();
            SetRef(startle, "tuning", tuning);
            SetRef(startle, "head", head);
        }

        // Placeholder lines until the story is written. Only filled in when the asset is new or
        // empty, so rewritten lines survive a rebuild.
        private static readonly string[] KosmonavtLines =
        {
            "Psst! Down here, little cotton one. Don't be scared. I'm only glass.",
            "Eight o'clock. Now the mother walks: kitchen, table, kitchen.",
            "Listen to her slippers. Louder means closer. When they stop, she looks. Freeze!",
            "These branches sag under you. And mind the tips: the needles bite.",
            "I've hung here since 1968. Go on, comrade. The star won't touch itself.",
        };

        private static (Vector3 dir, float y, float length) MakeBranch(string name, Transform tree, float angleDeg, float y,
            float length, bool withNeedles, BranchTuning branchTuning, Dictionary<string, Material> mats)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            Vector3 center = new Vector3(0f, y, 0f) + dir * (TrunkRadius + length / 2f);
            var branch = Prim(PrimitiveType.Capsule, name, tree, center, Quaternion.FromToRotation(Vector3.up, dir),
                new Vector3(BranchRadius * 2f, length / 2f, BranchRadius * 2f), LayerClimbable, mats["Branch"], "Branch");
            // Bends under Momiq (Stage 2). Kinematic body: a collider that moves should have one.
            var body = branch.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            SetRef(branch.AddComponent<BranchBend>(), "tuning", branchTuning);
            if (!withNeedles) return (dir, y, length);
            // Sharp tips at the end (costs grip, pushes back). The red ball only marks them;
            // it is a child, so it bends with the branch, and has no collider.
            var needles = branch.AddComponent<NeedleTip>();
            var needleMark = Prim(PrimitiveType.Capsule, "Needles", branch.transform, center, Quaternion.identity,
                Vector3.one, 0, mats["Needles"]);
            Object.DestroyImmediate(needleMark.GetComponent<Collider>());
            SetRef(needles, "tuning", branchTuning);
            SetRef(needles, "marker", needleMark.transform);
            needles.FitMarker();
            return (dir, y, length);
        }

        private const float MirrorPanelSize = 300f, MirrorFrameWidth = 8f;

        // The mirror camera (renders only while shown) and its round HUD picture, top right.
        private static void BuildMirror(MomiqController momiq, MomiqInput input, Transform hudCanvas, BaubleTuning tuning,
            Sprite disc, Color frameColor)
        {
            var go = new GameObject("MirrorView");
            var camGo = new GameObject("MirrorCamera");
            camGo.transform.SetParent(go.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            cam.cullingMask = ~(1 << LayerUI);
            // A small, short-lived picture: no shadows or post effects needed.
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderShadows = false;
            urp.renderPostProcessing = false;

            var panel = UiNode("Mirror", hudCanvas, new Vector2(MirrorPanelSize, MirrorPanelSize));
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-40f, -30f);
            var frame = UiNode("Frame", panel, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(frame.rectTransform);
            frame.sprite = disc;
            frame.color = frameColor;
            frame.raycastTarget = false;
            var glass = UiNode("Glass", panel, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(glass.rectTransform);
            glass.rectTransform.offsetMin = Vector2.one * MirrorFrameWidth;
            glass.rectTransform.offsetMax = -Vector2.one * MirrorFrameWidth;
            glass.sprite = disc;
            glass.raycastTarget = false;
            glass.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var view = UiNode("View", glass.transform, Vector2.zero).gameObject.AddComponent<RawImage>();
            Stretch(view.rectTransform);
            view.raycastTarget = false;

            var mirror = go.AddComponent<MirrorView>();
            SetRef(mirror, "tuning", tuning);
            SetRef(mirror, "momiq", momiq);
            SetRef(mirror, "input", input);
            SetRef(mirror, "mirrorCamera", cam);
            SetRef(mirror, "panel", panel.gameObject);
            SetRef(mirror, "view", view);
        }

        // A glass bauble on a string under a branch: pivot (BaubleSwing) > Swing > String, Cap, Ball.
        private static void BuildBauble(string name, Transform branch, (Vector3 dir, float y, float length) b, BaubleTuning tuning,
            Material glassMat, Material capMat, Material stringMat)
        {
            Vector3 pivot = BranchTop(b, BaubleDistance) - Vector3.up * (BranchRadius * 2f);
            Vector3 capCenter = pivot - Vector3.up * (BaubleStringLength + BaubleCapRadius * 0.5f);
            Vector3 ballCenter = capCenter - Vector3.up * (BaubleCapRadius * 0.5f + BaubleRadius);

            var root = new GameObject(name) { tag = "Bauble" };
            root.transform.position = pivot;
            var swing = new GameObject("Swing") { tag = "Bauble" }.transform;
            swing.SetParent(root.transform, false);
            // It moves every frame: a kinematic body keeps its colliders cheap to move.
            var rb = swing.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var str = Prim(PrimitiveType.Cylinder, "String", swing, pivot - Vector3.up * (BaubleStringLength / 2f), Quaternion.identity,
                new Vector3(0.06f, BaubleStringLength / 2f, 0.06f), LayerIgnoreRaycast, stringMat);
            Object.DestroyImmediate(str.GetComponent<Collider>());

            // The cap is what Momiq grabs (Climbable). Its grab sphere is a bit bigger than it looks.
            // Cap and ball have the branches' tag, because the camera ignores that one (Deoccluder: Ignore Tag): otherwise it
            // jumps into the glass while Momiq swings. Like a branch, the glass dissolves where it would hide him.
            var cap = Prim(PrimitiveType.Sphere, "Cap", swing, capCenter, Quaternion.identity,
                new Vector3(1f, 0.8f, 1f), LayerClimbable, capMat, "Branch");
            var capCol = cap.GetComponent<SphereCollider>();
            capCol.radius = BaubleCapRadius;

            // The glass (Obstacle): solid, and humans can't see through it, so it is cover.
            var ball = Prim(PrimitiveType.Sphere, "Ball", swing, ballCenter, Quaternion.identity,
                Vector3.one * (BaubleRadius * 2f), LayerObstacle, glassMat, "Branch");

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0.6f;

            var bauble = root.AddComponent<BaubleSwing>();
            SetRef(bauble, "tuning", tuning);
            SetRef(bauble, "swing", swing);
            SetRef(bauble, "cap", capCol);
            SetRef(bauble, "ball", ball.GetComponent<SphereCollider>());
            SetRef(bauble, "hangFrom", branch);
            SetRef(bauble, "clinkSource", audio);
        }

        private const float KosmonavtDistance = 5.5f; // along the first branch, between the trunk and CP2
        private const float StringLength = 1.2f;
        private const float KosmonavtHeight = 1.4f, KosmonavtWidth = 0.8f;
        private const float KosmonavtZoneRadius = 3.5f;

        private static void BuildKosmonavt(Transform branch, (Vector3 dir, float y, float length) b, SubtitleUI subtitles,
            Material bodyMat, Material helmetMat)
        {
            const string dialogueDir = SettingsDir + "/Dialogue";
            if (!AssetDatabase.IsValidFolder(dialogueDir)) AssetDatabase.CreateFolder(SettingsDir, "Dialogue");
            var dialogue = LoadOrCreate<OrnamentDialogue>(dialogueDir + "/Kosmonavt.asset");
            if (dialogue.lines == null || dialogue.lines.Length == 0)
            {
                dialogue.saveId = "kosmonavt";
                dialogue.speaker = "Kosmonavt";
                dialogue.speakerColor = new Color(0.65f, 0.80f, 1f);
                dialogue.blipPitch = 1.25f;
                dialogue.lines = KosmonavtLines;
                EditorUtility.SetDirty(dialogue);
            }

            Vector3 top = BranchTop(b, KosmonavtDistance);
            GameObject root = MakeKosmonavt("Kosmonavt", top, StringLength, bodyMat, helmetMat);
            AddOrnamentDialogue(root, branch, top, KosmonavtZoneRadius, dialogue, subtitles);
        }

        // 11 PM: Grandma has hung him near the top (Branch_36 is ~1.95 m up, about as high as she can reach).
        private const int KosmonavtHighBranch = 36;
        private const float KosmonavtHighDistance = 5.2f, KosmonavtHighString = 0.5f; // clear of the needles, and of the branch below
        // The zone covers all of Branch_36 and checkpoint 9 above it, but not someone standing on Branch_35.
        private const float SecretZoneDistance = 3.2f, SecretZoneUp = 0.7f, SecretZoneRadius = 2.6f;

        private static GameObject BuildKosmonavtSecret(Transform branch, (Vector3 dir, float y, float length) b, SubtitleUI subtitles,
            StoryCall storyCall, GameObject lowKosmonavt, Material bodyMat, Material helmetMat)
        {
            var dialogue = LoadOrCreate<OrnamentDialogue>(SettingsDir + "/Dialogue/Kosmonavt1979.asset", asset =>
            {
                asset.saveId = "kosmonavt_1979";
                asset.speaker = "Kosmonavt";
                asset.speakerColor = new Color(0.65f, 0.80f, 1f);
                asset.blipPitch = 1.1f; // a little lower than at 8 PM: this time he is serious
                asset.startDelay = 1f;
                asset.lines = new[]
                {
                    "You made it, comrade! Zulfiya hung me up here tonight. With her own hands.",
                    "All my space stories? Invented. But in 1979 I really climbed this tree.",
                    "Her husband had worked three winters in the north. She wished him home.",
                    "I touched the star on the twelfth chime. Then I fell. That's how my helmet cracked.",
                    "In January he knocked on that door. Was it the star, or just a train? I never knew.",
                    "But I saw her face. So climb, little cotton one. Climb!",
                };
            });
            GameObject root = MakeKosmonavt("Kosmonavt_1979", BranchTop(b, KosmonavtHighDistance), KosmonavtHighString, bodyMat, helmetMat);
            AddOrnamentDialogue(root, branch, BranchTop(b, SecretZoneDistance) + Vector3.up * SecretZoneUp, SecretZoneRadius, dialogue, subtitles);
            var talker = root.GetComponent<TalkingOrnament>();
            SetRef(talker, "waitForCall", storyCall);
            SetRef(talker, "movedFrom", lowKosmonavt);
            var so = new SerializedObject(talker);
            so.FindProperty("tellsAgainWhenCaught").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        // A twig of the trunk on the side Momiq climbs up on: in view from the checkpoint, and out of the way of Mosh's
        // lane and of the next branch the finale will need, which are both on the other side.
        private const float SoatTurn = 55f, SoatTwigLength = 0.8f, SoatTwigUp = 3.3f; // degrees round the trunk, u out, u above the branch
        private const float SoatString = 0.4f, SoatDiameter = 0.9f, SoatThickness = 0.2f;
        private const float SoatFaceSpacing = 0.02f; // offset between the rim, face and hands
        private const float SoatZoneRadius = 2.4f; // the branch from the trunk to the star
        private const float FiveToTwelveHour = 357.5f, FiveToTwelveMinute = 330f; // the hands, degrees clockwise from the top

        private static void BuildSoat(Transform tree, (Vector3 dir, float y, float length) b, SubtitleUI subtitles, StoryCall storyCall,
            CatChase chase, Material rimMat, Material twigMat)
        {
            var dialogue = LoadOrCreate<OrnamentDialogue>(SettingsDir + "/Dialogue/Soat.asset", asset =>
            {
                asset.saveId = "soat";
                asset.speaker = "Soat";
                asset.speakerColor = new Color(1f, 0.88f, 0.55f);
                asset.blipPitch = 1.8f; // small, quick and nervous
                asset.startDelay = 1f;
                asset.lines = new[]
                {
                    "Five to twelve! Mister Cotton, I'm right! I'm finally right!",
                    "My hands stopped years ago. I wasn't broken. I was just early.",
                    "I count when I'm nervous. One star. Two hands. Three... no, still two.",
                    "At midnight the TV clock strikes twelve. The star listens on the last chime!",
                };
            });

            Vector3 outward = Quaternion.AngleAxis(SoatTurn, Vector3.up) * b.dir;
            Vector3 trunkPoint = new Vector3(0f, b.y + BranchRadius + SoatTwigUp, 0f) + outward * TrunkRadius;
            Vector3 twigEnd = trunkPoint + outward * SoatTwigLength;
            Vector3 center = twigEnd - Vector3.up * (SoatString + SoatDiameter / 2f);
            // Flat to the branch, so whoever stands on it is seen next to his face, not his edge.
            Vector3 front = Vector3.Cross(Vector3.up, b.dir).normalized;

            var root = new GameObject("Soat") { layer = LayerIgnoreRaycast };
            root.transform.SetParent(tree, false);
            root.transform.position = center;
            var parts = new List<GameObject>
            {
                Prim(PrimitiveType.Cylinder, "Twig", root.transform, (trunkPoint + twigEnd) / 2f, Quaternion.FromToRotation(Vector3.up, outward),
                    new Vector3(0.16f, SoatTwigLength / 2f + 0.1f, 0.16f), LayerIgnoreRaycast, twigMat),
                Prim(PrimitiveType.Cylinder, "String", root.transform, twigEnd - Vector3.up * (SoatString / 2f), Quaternion.identity,
                    new Vector3(0.05f, SoatString / 2f, 0.05f), LayerIgnoreRaycast, rimMat),
                Prim(PrimitiveType.Cylinder, "Rim", root.transform, center, Quaternion.FromToRotation(Vector3.up, front),
                    new Vector3(SoatDiameter, SoatThickness / 2f, SoatDiameter), LayerIgnoreRaycast, rimMat),
            };
            Material faceMat = Mat("GB_SoatFace", new Color(0.95f, 0.93f, 0.85f)), handMat = Mat("GB_SoatHands", new Color(0.08f, 0.08f, 0.1f));
            parts.AddRange(ClockFace("Front", root.transform, center, front, faceMat, handMat));
            parts.AddRange(ClockFace("Back", root.transform, center, -front, faceMat, handMat));
            // Looks only: nothing to stand on, grab or hide behind.
            foreach (GameObject part in parts) Object.DestroyImmediate(part.GetComponent<Collider>());
            AddSoatCameraOccluder(root.transform.Find("Rim"));

            AddOrnamentDialogue(root, null, BranchTop(b, TopCheckpoint), SoatZoneRadius, dialogue, subtitles);
            var talker = root.GetComponent<TalkingOrnament>();
            SetRef(talker, "waitForCall", storyCall);
            SetRef(talker, "waitForChase", chase);
            var so = new SerializedObject(talker);
            so.FindProperty("tellsAgainWhenCaught").boolValue = true; // the respawn puts Momiq back inside the zone, where nothing "enters" it
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSoatCameraOccluder(Transform rim)
        {
            var occluder = new GameObject("Camera Occluder") { layer = LayerCameraOccluder };
            occluder.transform.SetParent(rim, false);
            var bounds = occluder.AddComponent<BoxCollider>();
            // Include the raised hands on both sides. Cinemachine casts against this volume,
            // while the collision override keeps it out of gameplay contacts.
            bounds.size = new Vector3(1f, 1f + (5f * SoatFaceSpacing / SoatThickness), 1f);
            bounds.excludeLayers = ~0;
        }

        // One side of Soat: a pale face, a mark at twelve, and his two hands at five to twelve as seen from "outward".
        private static IEnumerable<GameObject> ClockFace(string name, Transform root, Vector3 center, Vector3 outward, Material faceMat, Material handMat)
        {
            const float faceSize = 0.86f; // face width as a share of the rim
            const float layer = SoatFaceSpacing;
            Vector3 surface = center + outward * (SoatThickness / 2f);
            yield return Prim(PrimitiveType.Cylinder, name + "Face", root, surface, Quaternion.FromToRotation(Vector3.up, outward),
                new Vector3(SoatDiameter * faceSize, layer, SoatDiameter * faceSize), LayerIgnoreRaycast, faceMat);
            yield return Mark("Twelve", 0f, 0.36f, 0.44f, 0.1f);
            yield return Mark("HourHand", FiveToTwelveHour, 0f, 0.22f, 0.09f);
            yield return Mark("MinuteHand", FiveToTwelveMinute, 0f, 0.36f, 0.06f);

            // A bar from one distance to another along a direction on the dial (distances and width in rim diameters).
            GameObject Mark(string part, float clockwise, float from, float to, float width)
            {
                Vector3 along = Quaternion.AngleAxis(clockwise, outward) * Vector3.up;
                return Prim(PrimitiveType.Cube, name + part, root, surface + outward * (layer * 2f) + along * ((from + to) / 2f * SoatDiameter),
                    Quaternion.LookRotation(outward, along), new Vector3(width * SoatDiameter, (to - from) * SoatDiameter, layer * 2f), LayerIgnoreRaycast, handMat);
            }
        }

        // Hangs on a string from the underside of a branch. "top" = the point on top of the branch above him.
        private static GameObject MakeKosmonavt(string name, Vector3 top, float stringLength, Material bodyMat, Material helmetMat)
        {
            Vector3 underside = top - Vector3.up * (BranchRadius * 2f);
            Vector3 center = underside - Vector3.up * (stringLength + KosmonavtHeight / 2f);

            var root = new GameObject(name) { layer = LayerIgnoreRaycast };
            root.transform.position = center;
            var body = Prim(PrimitiveType.Capsule, "Body", root.transform, center, Quaternion.identity,
                new Vector3(KosmonavtWidth, KosmonavtHeight / 2f, KosmonavtWidth), LayerIgnoreRaycast, bodyMat);
            var helmet = Prim(PrimitiveType.Sphere, "Helmet", root.transform, center + Vector3.up * (KosmonavtHeight / 2f - 0.15f),
                Quaternion.identity, Vector3.one * (KosmonavtWidth * 0.9f), LayerIgnoreRaycast, helmetMat);
            var str = Prim(PrimitiveType.Cylinder, "String", root.transform, underside - Vector3.up * (stringLength / 2f),
                Quaternion.identity, new Vector3(0.05f, stringLength / 2f, 0.05f), LayerIgnoreRaycast, bodyMat);
            // Looks only: nothing to stand on, grab or hide behind.
            foreach (var go in new[] { body, helmet, str }) Object.DestroyImmediate(go.GetComponent<Collider>());
            return root;
        }

        private static MemoryCardUI BuildMemoryCard(Transform canvas, MomiqInput input)
        {
            Font font = Letter();
            var root = UiNode("MemoryCard", canvas, Vector2.zero);
            Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            Image Panel(string name, Transform parent, Vector2 size, Color color)
            {
                var image = UiNode(name, parent, size).gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                return image;
            }
            Text Line(string name, Transform parent, Vector2 size, float y, int fontSize, Color color)
            {
                var text = UiNode(name, parent, size).gameObject.AddComponent<Text>();
                text.rectTransform.anchoredPosition = new Vector2(0f, y);
                text.font = font;
                text.fontSize = fontSize;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = color;
                text.raycastTarget = false;
                return text;
            }

            var dim = Panel("Dim", root, Vector2.zero, new Color(0.03f, 0.02f, 0.017f, 1f)); // hides the paused game: its clock and subtitles would shine through
            Stretch(dim.rectTransform);
            RectTransform content = UiNode("Content", root, Vector2.zero);
            // A page of Grandma's album: the photograph lies on the left, a little crooked, and beside it stands what she wrote.
            const float pageWidth = 1420f, pageHeight = 730f, beside = 380f, crooked = 0.8f;
            var card = Panel("Card", content, new Vector2(pageWidth, pageHeight), PhotoLab.Page);
            card.rectTransform.anchoredPosition = new Vector2(0f, 125f);
            var picture = Panel("Picture", card.transform, new Vector2(PhotoLab.Width, PhotoLab.Height), Color.white);
            picture.rectTransform.anchoredPosition = new Vector2(-(beside + 30f) / 2f, 0f);
            picture.rectTransform.localRotation = Quaternion.Euler(0f, 0f, crooked);
            picture.enabled = false;
            float right = (pageWidth - beside) / 2f - 20f;
            var year = Line("Year", card.transform, new Vector2(beside, 180f), 70f, 118, new Color(0.92f, 0.87f, 0.76f));
            year.verticalOverflow = VerticalWrapMode.Overflow; // a line that is a hair too high for its box would vanish completely
            var title = Line("Title", card.transform, new Vector2(beside - 30f, 200f), -92f, 38, new Color(0.85f, 0.8f, 0.7f));
            title.font = Letter(Letters.Italic);
            title.alignment = TextAnchor.UpperCenter;
            foreach (Text t in new[] { year, title }) t.rectTransform.anchoredPosition += new Vector2(right, 0f);
            var line = Line("Line", content, new Vector2(1500f, 110f), -315f, 38, Color.white);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Overflow;
            line.gameObject.AddComponent<SubtitleSize>();
            var hint = Line("SkipHint", content, new Vector2(900f, 50f), -440f, 26, new Color(0.7f, 0.7f, 0.7f));

            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var ui = root.gameObject.AddComponent<MemoryCardUI>();
            SetRef(ui, "input", input);
            SetRef(ui, "yearText", year);
            SetRef(ui, "titleText", title);
            SetRef(ui, "lineText", line);
            SetRef(ui, "hintText", hint);
            SetRef(ui, "picture", picture);
            SetRef(ui, "content", content);
            SetRef(ui, "voice", audio);
            return ui;
        }

        // The 10 PM phone call. The lines are placeholders: they are only written when the asset is new,
        // so rewritten lines survive a rebuild.
        private static StoryCall BuildStoryCall(StoryCallTuning tuning, SubtitleUI subtitles, MomBehaviour mom, KidBehaviour kid, GarlandButton button)
        {
            Color momColor = MomNameColor, dadColor = new Color(0.65f, 0.75f, 0.95f);
            Color kidColor = new Color(1f, 0.65f, 0.8f), yaltiroqColor = new Color(1f, 0.72f, 0.8f);
            StoryDialogue.Line Says(string who, Color color, float pitch, string text, bool muffled = true) =>
                new StoryDialogue.Line { speaker = who, color = color, pitch = pitch, text = text, muffled = muffled };

            var call = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/PhoneCall.asset", asset =>
            {
                asset.saveId = "phone_call";
                asset.lines = new[]
                {
                    Says("Mom", momColor, 1.25f, "Rustam? Are you at the airport?"),
                    Says("Dad (phone)", dadColor, 0.7f, "Nodira... they cancelled the flight. There's too much snow."),
                    Says("Mom", momColor, 1.25f, "Cancelled? But Laylo has been waiting all day."),
                    Says("Dad (phone)", dadColor, 0.7f, "I know. I'm still at the airport. Tell her I'm sorry."),
                    Says("Laylo", kidColor, 1.7f, "Papa isn't coming?"),
                };
            });
            var legend = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/YaltiroqLegend.asset", asset =>
            {
                asset.saveId = "yaltiroq_legend";
                asset.lines = new[]
                {
                    Says("Yaltiroq", yaltiroqColor, 1.55f, "Hey! You up there! Did you hear that?", false),
                    Says("Yaltiroq", yaltiroqColor, 1.55f, "He isn't coming. The star, the wish... it's a lie, cotton man.", false),
                    Says("Yaltiroq", yaltiroqColor, 1.55f, "Come down before you fall.", false),
                };
            });

            var go = new GameObject("PhoneCall");
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var story = go.AddComponent<StoryCall>();
            SetRef(story, "tuning", tuning);
            SetRef(story, "call", call);
            SetRef(story, "legend", legend);
            SetRef(story, "subtitles", subtitles);
            SetRef(story, "mom", mom);
            SetRef(story, "kid", kid);
            SetRef(story, "garlandButton", button);
            SetRef(story, "voiceSource", audio);
            return story;
        }

        private static GameObject BuildDance(DanceTuning tuning, StoryCall storyCall, GarlandButton button, MomiqController momiq)
        {
            var go = new GameObject("Dance");
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var music = go.AddComponent<DanceMusic>();
            SetRef(music, "tuning", tuning);
            SetRef(music, "storyCall", storyCall);
            SetRef(music, "garlandButton", button);
            SetRef(music, "source", audio);
            var shake = go.AddComponent<TreeShake>();
            SetRef(shake, "tuning", tuning);
            SetRef(shake, "music", music);
            SetRef(shake, "momiq", momiq);
            return go;
        }

        // The dance floor: the free floor east of the tree, 67-117 u from the trunk. The ring's outer edge
        // leaves the dancers' own width to the east wall.
        private static readonly Vector3 DanceFloor = new Vector3(90f, 0f, -20f);
        private const float MomShoulder = 76f, MomArm = 36f, KidShoulder = 56f, KidArm = 25f;
        private const float MomShout = 330f, GuestShout = 215f, KidShout = 560f; // Hz: far apart, so the ear knows who

        private static void BuildDancers(GameObject dance, DanceTuning tuning, StoryCall storyCall, MomiqController momiq, Transform trunk,
            GameObject grandma, GameObject mom, GameObject kid, GameObject guest, Material grandmaMat, Material momMat, Material kidMat, Material guestMat)
        {
            var music = dance.GetComponent<DanceMusic>();
            var centre = new GameObject("DanceFloor").transform;
            centre.SetParent(dance.transform, false);
            centre.position = DanceFloor;
            var fetch = new GameObject("FetchLayloSpot").transform;
            fetch.SetParent(dance.transform, false);
            fetch.position = KitchenSpot; // where Mom always waits: an arm's length from Laylo

            Dancer Make(GameObject person, float shoulder, float width, float arm, float pitch, bool twice, Material mat)
            {
                var dancer = person.AddComponent<Dancer>();
                var voice = person.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                SetRef(dancer, "tuning", tuning);
                SetRef(dancer, "music", music);
                SetRef(dancer, "head", person.transform.Find("Head"));
                SetRef(dancer, "leftArm", MakeArm("ArmL", person.transform, new Vector3(-width, shoulder, 0f), arm, mat));
                SetRef(dancer, "rightArm", MakeArm("ArmR", person.transform, new Vector3(width, shoulder, 0f), arm, mat));
                SetRef(dancer, "treeTarget", trunk);
                SetRef(dancer, "momiq", momiq);
                SetRef(dancer, "voiceSource", voice);
                var so = new SerializedObject(dancer);
                so.FindProperty("shoutPitch").floatValue = pitch;
                so.FindProperty("shoutTwice").boolValue = twice;
                so.ApplyModifiedPropertiesWithoutUndo();
                return dancer;
            }

            var ring = dance.AddComponent<DanceRing>();
            SetRef(ring, "tuning", tuning);
            SetRef(ring, "music", music);
            SetRef(ring, "storyCall", storyCall);
            SetRef(ring, "mom", Make(mom, MomShoulder, MomRadius, MomArm, MomShout, false, momMat));
            SetRef(ring, "laylo", Make(kid, KidShoulder, KidRadius * 1.2f, KidArm, KidShout, true, kidMat));
            SetRef(ring, "guest", Make(guest, MomShoulder, MomRadius, MomArm, GuestShout, false, guestMat));
            SetRef(ring, "centre", centre);
            SetRef(ring, "fetchSpot", fetch);
            SetRef(music, "ring", ring);

            // Grandma stays in her chair and claps along: two hands in front of her chest.
            const float hand = 8f;
            Transform Hand(string name, float side)
            {
                var go = Prim(PrimitiveType.Sphere, name, grandma.transform, new Vector3(side * hand / 2f, 54f, -134f), Quaternion.identity,
                    Vector3.one * hand, LayerWatcher, grandmaMat);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.SetActive(false);
                return go.transform;
            }
            var behaviour = grandma.GetComponent<GrandmaBehaviour>();
            SetRef(behaviour, "dance", music);
            SetRef(behaviour, "danceTarget", centre);
            SetRef(behaviour, "leftHand", Hand("HandL", -1f));
            SetRef(behaviour, "rightHand", Hand("HandR", 1f));
        }

        // An arm that hangs down from its shoulder point; the Dancer turns that point. Off until the dance.
        private static Transform MakeArm(string name, Transform person, Vector3 shoulder, float length, Material mat)
        {
            const float thickness = 7f;
            var pivot = new GameObject(name) { layer = LayerWatcher }.transform;
            pivot.SetParent(person, false);
            pivot.localPosition = shoulder;
            var mesh = Prim(PrimitiveType.Capsule, "Mesh", pivot, pivot.TransformPoint(Vector3.down * length / 2f), person.rotation,
                new Vector3(thickness, length / 2f, thickness), LayerWatcher, mat);
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            pivot.gameObject.SetActive(false);
            return pivot;
        }

        private static void BuildYaltiroq(Transform branch, SubtitleUI subtitles, Material capMat)
        {
            var dialogue = LoadOrCreate<OrnamentDialogue>(SettingsDir + "/Dialogue/Yaltiroq.asset", asset =>
            {
                asset.saveId = "yaltiroq";
                asset.speaker = "Yaltiroq";
                asset.speakerColor = new Color(1f, 0.72f, 0.8f);
                asset.blipPitch = 1.55f;
                asset.startDelay = 0.5f;
                asset.lines = new[]
                {
                    "You really think the star grants wishes?",
                    "I came out of the box this morning. They tell that fairy tale to every new ornament.",
                    "Still, I'd love to know what the room looks like from up there.",
                };
            });
            var plastic = Mat("GB_Yaltiroq", new Color(0.88f, 0.12f, 0.32f));
            plastic.SetFloat("_Smoothness", 0.86f);

            const float diameter = 1.4f, zoneRadius = 3f;
            // Hang from the middle of Branch_24, clear of its needle tip and the swing gap below.
            Vector3 underside = branch.position - Vector3.up * BranchRadius;
            Vector3 center = underside - Vector3.up * (StringLength + diameter / 2f);
            var root = new GameObject("Yaltiroq") { layer = LayerIgnoreRaycast };
            root.transform.position = center;
            var ball = Prim(PrimitiveType.Sphere, "Ball", root.transform, center, Quaternion.identity,
                Vector3.one * diameter, LayerIgnoreRaycast, plastic);
            var str = Prim(PrimitiveType.Cylinder, "String", root.transform, underside - Vector3.up * (StringLength / 2f),
                Quaternion.identity, new Vector3(0.05f, StringLength / 2f, 0.05f), LayerIgnoreRaycast, capMat);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            Object.DestroyImmediate(str.GetComponent<Collider>());

            AddOrnamentDialogue(root, branch, branch.position + Vector3.up * BranchRadius, zoneRadius, dialogue, subtitles);
        }

        private static void AddOrnamentDialogue(GameObject root, Transform branch, Vector3 top, float radius,
            OrnamentDialogue dialogue, SubtitleUI subtitles)
        {
            // The zone sits on top of the branch, where Momiq walks, not around the ornament below it.
            var zone = root.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = radius;
            zone.center = top + Vector3.up * 0.9f - root.transform.position;
            var rb = root.AddComponent<Rigidbody>(); // it moves with the bending branch
            rb.isKinematic = true;
            rb.useGravity = false;

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var talker = root.AddComponent<TalkingOrnament>();
            SetRef(talker, "dialogue", dialogue);
            SetRef(talker, "subtitles", subtitles);
            SetRef(talker, "blipSource", audio);
            SetRef(talker, "hangFrom", branch);
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolders()
        {
            foreach (var dir in new[] { Root + "/Scenes", SettingsDir, Root + "/Art", MaterialsDir, UiArtDir, Root + "/Prefabs" })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));
            }
        }

        private static void EnsureLayersAndTags()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            foreach (var (index, name) in Layers)
            {
                var p = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = name;
                else if (p.stringValue != name)
                    Debug.LogWarning($"Layer {index} is '{p.stringValue}', expected '{name}'. Left unchanged; fix it in Tags and Layers.");
            }
            var tags = tagManager.FindProperty("tags");
            foreach (string tag in Tags)
            {
                bool found = false;
                for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) found = true;
                if (found) continue;
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        // init sets the starting numbers of a NEW asset only; an existing one keeps John's tweaks.
        private static T LoadOrCreate<T>(string path, System.Action<T> init = null) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material Mat(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite MakeSprite(string name, int width, int height, System.Func<float, float, float> alpha)
        {
            string path = $"{UiArtDir}/{name}.png";
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Coordinates centred on the image, in pixels.
                float a = Mathf.Clamp01(alpha(x + 0.5f - width / 2f, y + 0.5f - height / 2f));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Signed-distance style shapes; "edge" turns a distance into soft 1-pixel antialiasing.
        private static float Edge(float distanceInside) => Mathf.Clamp01(distanceInside + 0.5f);

        private static float RingAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Min(Edge(62f - r), Edge(r - 46f));
        }

        private static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
