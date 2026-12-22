using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Import settings for Momiq's model and his moves (Art/Characters/Momiq), his material and his Animator Controller.
    /// Menu: Tools > Twelve Chimes > Set Up Momiq's Model. The scene builder runs it too. Safe to run again.
    /// The FBX files come from Mixamo and are not in the public repository: without them Momiq stays the grey capsule.
    /// </summary>
    public static class MomiqModelSetup
    {
        private const string Dir = "Assets/_Project/Art/Characters/Momiq";
        public const string ModelPath = Dir + "/Momiq.fbx";
        // The scene, the prefab and the Animator Controller find the files by the IDs in their .meta files. Unity deletes
        // those .meta files when it opens the project without the model, and then makes up new IDs.
        private const string ModelGuid = "ff8b7f1bf54f74fbdade018fb9a1afef";
        public const string ControllerPath = Dir + "/Momiq.controller";
        public const string MaterialPath = Dir + "/Momiq.mat";
        private const float Tall = 1.8f;                  // as tall as his CharacterController
        private const float SomersaultPace = 1.5f;        // the somersault is over in 1 s, about as long as the leap
        private const int TextureSize = 2048;             // the file holds a much larger picture than a 1.8 u figure needs

        // Written into each file's import settings. Raise it after changing anything below, so the files are set up again.
        private const string Version = "momiq-3";

        /// <summary>What happens to a clip's own up-and-down movement.</summary>
        private enum Height
        {
            Keep,     // as recorded: steps, and his body bobbing under his hands
            FromFeet, // his feet stay on the ground all the time
            Game,     // left out, because the game lifts him: his hips stay at one height
        }

        /// <summary>One move: the state's name, the file it comes from, and the part of it the game uses
        /// (seconds, 0 = to the end) and how much higher to draw him (u; puts his hips where they are when he stands).</summary>
        private readonly struct Move
        {
            public readonly string name, file;
            public readonly bool loop;
            public readonly Height height;
            public readonly float from, to, raise;
            public Move(string name, string file, bool loop, Height height, float from = 0f, float to = 0f, float raise = 0f)
            { this.name = name; this.file = file; this.loop = loop; this.height = height; this.from = from; this.to = to; this.raise = raise; }
        }

        private static readonly Move[] Moves =
        {
            new Move("Idle", "Idle", true, Height.Keep),
            new Move("Walk", "Walk", true, Height.Keep),
            new Move("Run", "Run", true, Height.Keep),
            new Move("Fall", "Fall", true, Height.Game, raise: -0.44f),
            new Move("HangIdle", "HangIdle", true, Height.Keep),
            new Move("ShimmyLeft", "ShimmyLeft", true, Height.Keep),
            new Move("ShimmyRight", "ShimmyRight", true, Height.Keep),
            // Without the crouch before the jump: the game leaves the ground the moment Space is pressed.
            new Move("Jump", "Jump", false, Height.Game, 0.68f, 1.12f, 0.1f),
            // The leap and the somersault, without the run-up and the steps after it.
            new Move("BigJump", "BigJump", false, Height.Game, 0.45f, 1.95f, 0f),
            // The clip takes 3.9 s and the game's climb 0.45 s, so only the pull-up and the standing up.
            new Move("ClimbUp", "ClimbUp", false, Height.Game, 0.2f, 1.1f),
            new Move("ClimbStand", "ClimbUp", false, Height.FromFeet, 3.2f, 3.85f),
        };

        [MenuItem("Tools/Twelve Chimes/Set Up Momiq's Model")]
        private static void RunFromMenu() => EditorUtility.DisplayDialog("Momiq's model", Run(), "OK");

        /// <summary>True when the model and every move are in the project.</summary>
        public static bool FilesPresent => File.Exists(ModelPath) && Moves.All(m => File.Exists(MovePath(m)));

        /// <summary>True when the scene, the prefab and the Animator Controller can still find the files.</summary>
        public static bool FilesLinked => AssetDatabase.AssetPathToGUID(ModelPath) == ModelGuid;

        private static string MovePath(Move m) => $"{Dir}/Momiq@{m.file}.fbx";

        public static string Run()
        {
            if (!FilesPresent)
                return "The Mixamo files are not in " + Dir + ". Momiq stays the grey capsule.";
            if (!FilesLinked)
                return "Momiq's files have lost their links, because Unity was open before they were put in. Close Unity, run "
                    + "'git checkout -- TwelveChimes/Assets/_Project/Art/Characters' in the ARCHA folder, and open Unity again.";
            SetUpMaterial();
            Avatar avatar = SetUpModel();
            foreach (IGrouping<string, Move> file in Moves.GroupBy(MovePath)) SetUpFile(file.Key, file, avatar);
            BuildController();
            return $"Momiq's model is ready: {Tall} u tall, {Moves.Length} moves.";
        }

        private static Avatar SetUpModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (importer.userData == Version) return LoadAvatar();
            // Size first, as a plain model: Unity stores the skeleton's bone lengths when it becomes a humanoid,
            // and would keep the old ones if the size changed afterwards.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false; // this file only holds one still frame
            importer.importBlendShapes = importer.importCameras = importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Calculate; // the file has none
            importer.SaveAndReimport();
            float height = MeasureHeight();
            if (Mathf.Abs(height - Tall) > 0.001f)
            {
                importer.globalScale *= Tall / height;
                importer.SaveAndReimport();
            }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = new HumanDescription { upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f };
            importer.autoGenerateAvatarMappingIfUnspecified = true;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (Material inside in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(inside), material);
            importer.userData = Version;
            importer.SaveAndReimport();
            return LoadAvatar();
        }

        // Every time, not only for a new version: the picture is not in the repository either, so it may have to come out of the FBX again.
        private static void SetUpMaterial()
        {
            string Picture() => Directory.GetFiles(Dir, "*.png").FirstOrDefault();
            if (Picture() == null)
            {
                ((ModelImporter)AssetImporter.GetAtPath(ModelPath)).ExtractTextures(Dir);
                AssetDatabase.Refresh();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetFloat("_Smoothness", 0.15f); // cotton and felt, not plastic
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            if (Picture() == null) { Debug.LogError("Momiq.fbx holds no picture, so he has no colours."); return; }
            string path = Picture().Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.maxTextureSize != TextureSize) { importer.maxTextureSize = TextureSize; importer.SaveAndReimport(); }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (material.GetTexture("_BaseMap") == texture) return;
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }

        private static Avatar LoadAvatar() => AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();

        // From his soles to the top of his hat, as he is drawn (the renderer's own bounds are only a rough box).
        private static float MeasureHeight()
        {
            GameObject copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            var skin = copy.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 v in mesh.vertices)
            {
                float y = skin.transform.TransformPoint(v).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(copy);
            return high - low;
        }

        private static void SetUpFile(string path, IEnumerable<Move> moves, Avatar avatar)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.userData == Version) return;
            importer.globalScale = ((ModelImporter)AssetImporter.GetAtPath(ModelPath)).globalScale;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = importer.importCameras = importer.importLights = false;
            float rate = importer.importedTakeInfos[0].sampleRate;
            importer.clipAnimations = moves.Select(m =>
            {
                ModelImporterClipAnimation clip = importer.defaultClipAnimations[0];
                clip.name = m.name;
                if (m.from > 0f) clip.firstFrame = Mathf.Round(m.from * rate);
                if (m.to > 0f) clip.lastFrame = Mathf.Round(m.to * rate);
                clip.loopTime = clip.loopPose = m.loop;
                // The game moves Momiq, so every clip plays in place: what the clip itself travels is stored as
                // "root motion", and his Animator ignores that. Turning stays in the pose.
                clip.lockRootPositionXZ = false;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = m.height == Height.Keep || m.height == Height.FromFeet;
                clip.heightFromFeet = m.height == Height.FromFeet;
                clip.keepOriginalPositionY = !clip.heightFromFeet;
                clip.heightOffset = -m.raise; // Unity counts this one downwards
                return clip;
            }).ToArray();
            importer.userData = Version;
            importer.SaveAndReimport();
        }

        private static AnimationClip Clip(string name)
        {
            Move move = Moves.First(m => m.name == name);
            return AssetDatabase.LoadAllAssetsAtPath(MovePath(move)).OfType<AnimationClip>().First(c => c.name == name);
        }

        // Only fills in clips that lost their link, so running the setup again doesn't change the file.
        private static void RepairController(AnimatorController c)
        {
            foreach (AnimatorState state in c.layers[0].stateMachine.states.Select(s => s.state))
            {
                if (state.motion is BlendTree tree)
                {
                    ChildMotion[] steps = tree.children;
                    string[] names = { "Idle", "Walk", "Run" };
                    if (steps.Length != names.Length || steps.All(s => s.motion != null)) continue;
                    for (int i = 0; i < steps.Length; i++) steps[i].motion = Clip(names[i]);
                    tree.children = steps;
                }
                else if (state.motion == null) state.motion = Clip(state.name);
                else continue;
                EditorUtility.SetDirty(c);
            }
            AssetDatabase.SaveAssets();
        }

        // Plain states without arrows between them: MomiqAnimator decides which one plays and how long it blends.
        private static void BuildController()
        {
            var old = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (old != null) { RepairController(old); return; }
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (string p in new[] { "Speed", "Pace", "ShimmyPace", "ClimbTime", "StandTime" })
                c.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = p.EndsWith("Pace") ? 1f : 0f });
            AnimatorControllerLayer[] layers = c.layers;
            layers[0].iKPass = true; // for MomiqHands
            c.layers = layers;

            var tuning = AssetDatabase.LoadAssetAtPath<Player.MomiqTuning>("Assets/_Project/Settings/MomiqTuning.asset");
            AnimatorState move = c.CreateBlendTreeInController("Move", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Walk"), tuning.walkSpeed);
            tree.AddChild(Clip("Run"), tuning.runSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "Pace";

            AnimatorStateMachine machine = c.layers[0].stateMachine;
            foreach (Move m in Moves.Where(m => m.name != "Idle" && m.name != "Walk" && m.name != "Run"))
            {
                AnimatorState state = machine.AddState(m.name);
                state.motion = Clip(m.name);
                if (m.name.StartsWith("Shimmy")) { state.speedParameterActive = true; state.speedParameter = "ShimmyPace"; }
                if (m.name.StartsWith("Climb")) { state.timeParameterActive = true; state.timeParameter = m.name == "ClimbUp" ? "ClimbTime" : "StandTime"; }
                if (m.name == "BigJump") state.speed = SomersaultPace;
            }
            machine.defaultState = move;
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
        }
    }
}
