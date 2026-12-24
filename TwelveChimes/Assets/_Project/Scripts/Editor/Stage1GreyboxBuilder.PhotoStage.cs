using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.EditorTools
{
    // Phase 9, the memories' photographs: the stage. It borrows the finished room for one picture: hides what did not exist
    // yet, changes the light, puts people and things there, and afterwards gives everything back as it was.
    public static partial class Stage1GreyboxBuilder
    {
        // How somebody stands for a photograph. Where the face looks and what the hands touch are points in the room.
        private struct Pose
        {
            public PersonLook.Kind kind;
            public Material[] wear;
            public float tall;         // the head above the feet, standing
            public Vector3 at, looks;
            public float yaw, sit;     // sit: how far the head comes down on a chair (0 = stands)
            public Vector3? left, right;
            public float smile, sad, talk, shut;
        }

        private sealed partial class PhotoStage : System.IDisposable
        {
            public readonly Transform Root;
            private readonly List<System.Action> putBack = new List<System.Action>();
            private readonly List<Object> made = new List<Object>();
            private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), FarTreeId = Shader.PropertyToID("_FarTree"), OnlookersId = Shader.PropertyToID("_Onlookers"), MorningId = Shader.PropertyToID("_Morning");

            public PhotoStage()
            {
                var go = new GameObject("PhotoStage") { hideFlags = HideFlags.HideAndDontSave };
                Root = go.transform;
                made.Add(go);
                PersonLook.Forget(); // the same kind of person at another age is another figure
                // Tonight's people, the cat, the hand and Momiq himself, and the game's messages.
                Hide("Grandma", "Mom", "Guest", "Laylo", "Laylo_7PM", "Dad", "Mosh", "CatchHand", "Momiq", "MirrorView", "StoryScenes", "Main Camera", "GarlandButton", "PhotoCamera");
                Shader.SetGlobalFloat(FarTreeId, 1f); // from this far away the tree is a full fir
                Shader.SetGlobalVectorArray(OnlookersId, new Vector4[4]);
                putBack.Add(() => Shader.SetGlobalFloat(FarTreeId, 0f));
                foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    (Light l, bool on, float strength, float kelvin, Quaternion turn, float shade) was = (light, light.enabled, light.intensity, light.colorTemperature, light.transform.rotation, light.shadowStrength);
                    putBack.Add(() => { was.l.enabled = was.on; was.l.intensity = was.strength; was.l.colorTemperature = was.kelvin; was.l.transform.rotation = was.turn; was.l.shadowStrength = was.shade; });
                }
                (Color sky, Color side, Color ground, bool fog) air = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.fog);
                putBack.Add(() => { RenderSettings.ambientSkyColor = air.sky; RenderSettings.ambientEquatorColor = air.side; RenderSettings.ambientGroundColor = air.ground; RenderSettings.fog = air.fog; });
                RenderSettings.fog = false;
                var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                float shadows = pipeline.shadowDistance;
                pipeline.shadowDistance = 480f; // the game only needs them around Momiq
                putBack.Add(() => pipeline.shadowDistance = shadows);
            }

            public void Dispose()
            {
                for (int i = putBack.Count - 1; i >= 0; i--) putBack[i]();
                foreach (Object thing in made) if (thing != null) Object.DestroyImmediate(thing);
                PersonLook.Forget();
            }

            private static IEnumerable<Transform> Named(string path)
            {
                string[] steps = path.Split('/');
                foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    Transform up = t;
                    int i = steps.Length - 1;
                    while (i >= 0 && up != null && (steps[i].EndsWith("*") ? up.name.StartsWith(steps[i].TrimEnd('*')) : up.name == steps[i])) { up = up.parent; i--; }
                    if (i < 0) yield return t;
                }
            }

            /// <summary>Takes things out of the picture. "Name", "Parent/Name", and * at the end for "begins with".</summary>
            public void Hide(params string[] paths)
            {
                foreach (string path in paths)
                foreach (Transform t in Named(path).ToArray())
                {
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.forceRenderingOff) continue;
                        r.forceRenderingOff = true; // is never saved with the scene
                        Renderer back = r;
                        putBack.Add(() => { if (back != null) back.forceRenderingOff = false; });
                    }
                    foreach (Light l in t.GetComponentsInChildren<Light>(true)) l.enabled = false; // put back with all the others
                }
            }

            /// <summary>Moves and shrinks the tree with everything that hangs on it.</summary>
            public void Tree(Vector3 at, float scale)
            {
                foreach (string name in new[] { "Tree", "Star", "Bauble_*", "Candy_*", "Kosmonavt*", "Soat", "Yaltiroq", "Memory_*", "Garland" })
                foreach (Transform t in Named(name).Where(t => t.parent == null || t.parent.parent == null && t.parent.name != "Tree").ToArray())
                {
                    if (Mathf.Abs(t.position.x) > 40f || Mathf.Abs(t.position.z) > 40f) continue; // the memory in the cabinet
                    (Vector3 p, Vector3 s) was = (t.localPosition, t.localScale);
                    Transform moved = t;
                    putBack.Add(() => { moved.localPosition = was.p; moved.localScale = was.s; });
                    t.position = at + t.position * scale;
                    t.localScale *= scale;
                }
            }

            /// <summary>The room's own lamps: how bright they are, the window, and the light that comes from everywhere.</summary>
            public void Lamps(float lamp, float window, Color air, float shades = 1f, bool floorLamp = false, bool hall = false, bool day = false)
            {
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (l.transform.IsChildOf(Root)) continue;
                    switch (l.name)
                    {
                        case "Directional Light": l.intensity = 1.6f * lamp; l.enabled = lamp > 0f; break;
                        case "WallLight": case "PeopleLight": l.intensity = 13000f * lamp; l.enabled = lamp > 0f; break;
                        case "WindowLight": l.intensity = window; break;
                        case "FloorLampLight": l.enabled = floorLamp; break;
                        case "KitchenLight": l.enabled = hall; break;
                        default: l.enabled = false; break; // tonight's television, star and garland
                    }
                }
                RenderSettings.ambientSkyColor = air;
                RenderSettings.ambientEquatorColor = air * 0.85f;
                RenderSettings.ambientGroundColor = air * 0.6f;
                var block = new MaterialPropertyBlock();
                foreach (Transform t in Named("RoomShell/Shade_*").Concat(Named("RoomShell/FloorLampShade")).Concat(Named("RoomShell/WindowView")))
                {
                    var r = t.GetComponent<Renderer>();
                    block.Clear();
                    if (t.name == "WindowView") block.SetFloat(MorningId, day ? 1f : 0f);
                    else if (t.name == "FloorLampShade") { if (!floorLamp) block.SetColor(EmissionId, Color.black); }
                    else block.SetColor(EmissionId, new Color(1f, 0.8f, 0.55f) * 3.2f * shades * Mathf.Min(1f, lamp * 1.5f));
                    r.SetPropertyBlock(block);
                    putBack.Add(() => r.SetPropertyBlock(null));
                }
            }

            /// <summary>A light of the photograph's own. A cone when it aims at something, else a bulb.</summary>
            public Light Shine(Vector3 from, Vector3? aim, float strength, float kelvin, float range = 700f, float cone = 100f, bool shadows = true)
            {
                var light = new GameObject("PhotoLight") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
                light.transform.SetParent(Root, false);
                light.transform.position = from;
                light.type = aim.HasValue ? LightType.Spot : LightType.Point;
                if (aim.HasValue) light.transform.rotation = Quaternion.LookRotation(aim.Value - from);
                light.spotAngle = cone;
                light.innerSpotAngle = cone * 0.6f;
                light.useColorTemperature = true;
                light.colorTemperature = kelvin;
                light.intensity = strength;
                light.range = range;
                light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                light.shadowNearPlane = 4f;
                light.GetUniversalAdditionalLightData().renderingLayers = uint.MaxValue;
                return light;
            }

            // ---------------- People and things ----------------

            /// <summary>A material in another colour, only for this picture.</summary>
            public Material Dye(string name, Color color, Color? alsoShines = null)
            {
                var from = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");
                if (from == null) throw new System.Exception("No material " + name);
                var mat = new Material(from) { hideFlags = HideFlags.HideAndDontSave };
                mat.SetColor("_BaseColor", color);
                if (alsoShines.HasValue) { mat.EnableKeyword("_EMISSION"); mat.SetColor(EmissionId, alsoShines.Value); }
                made.Add(mat);
                return mat;
            }

            public Material Own(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");

            public Transform Put(string name, MeshLab shape, Vector3 at, Quaternion turn, float size, params Material[] materials)
            {
                var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(Root, false);
                go.transform.SetPositionAndRotation(at, turn);
                go.transform.localScale = Vector3.one * size;
                Mesh mesh = shape.Fill(new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave });
                made.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.renderingLayerMask = LitByKey | LitByRoom;
                return go.transform;
            }

            public Transform Person(Pose pose)
            {
                var go = new GameObject("Photo_" + pose.kind) { hideFlags = HideFlags.HideAndDontSave };
                go.SetActive(false);
                go.transform.SetParent(Root, false);
                go.transform.SetPositionAndRotation(pose.at, Quaternion.Euler(0f, pose.yaw, 0f));
                Transform Part(string name, Vector3 at, bool on = true)
                {
                    var part = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                    part.SetParent(go.transform, false);
                    part.position = at;
                    part.gameObject.SetActive(on);
                    return part;
                }
                Transform head = Part("Head", pose.at + Vector3.up * (pose.tall - pose.sit));
                head.rotation = Quaternion.LookRotation(pose.looks - head.position);
                Transform left = Part("HandL", pose.left ?? Vector3.zero, pose.left.HasValue), right = Part("HandR", pose.right ?? Vector3.zero, pose.right.HasValue);
                var look = go.AddComponent<PersonLook>();
                var so = new SerializedObject(look);
                so.FindProperty("kind").enumValueIndex = (int)pose.kind;
                so.FindProperty("headHeight").floatValue = pose.tall;
                so.FindProperty("sitDrop").floatValue = pose.kind == PersonLook.Kind.Grandma ? 0f : pose.sit;
                so.FindProperty("head").objectReferenceValue = head;
                so.FindProperty("leftClap").objectReferenceValue = left;
                so.FindProperty("rightClap").objectReferenceValue = right;
                Materials(so, pose.wear);
                so.ApplyModifiedPropertiesWithoutUndo();
                go.SetActive(true); // draws the figure and poses it
                foreach (var soft in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (soft.sharedMesh.blendShapeCount > FaceMoves.Sad)
                    {
                        soft.SetBlendShapeWeight(FaceMoves.Smile, pose.smile * 100f);
                        soft.SetBlendShapeWeight(FaceMoves.Sad, pose.sad * 100f);
                        soft.SetBlendShapeWeight(FaceMoves.Talk, pose.talk * 100f);
                        soft.SetBlendShapeWeight(FaceMoves.Shut, pose.shut * 100f);
                    }
                    Freeze(soft);
                }
                return go.transform;
            }

            // Soft figures are only bent between two pictures of the running game, so they are turned into stiff ones first.
            private void Freeze(SkinnedMeshRenderer soft)
            {
                var mesh = new Mesh { name = "Frozen", hideFlags = HideFlags.HideAndDontSave };
                soft.BakeMesh(mesh, true);
                made.Add(mesh);
                var go = new GameObject("Frozen") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(soft.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = soft.sharedMaterials;
                r.renderingLayerMask = soft.renderingLayerMask;
                soft.forceRenderingOff = true;
            }

            /// <summary>The little cotton man himself, larger than in the game, or nobody would find him in a photograph.</summary>
            public Transform Momiq(Vector3 feet, Quaternion turn, float tall)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(MomiqModelSetup.ModelPath);
                if (model == null) throw new System.Exception("Momiq's model is not in this project, so he can't be photographed.");
                var go = Object.Instantiate(model, Root);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Momiq/Momiq@HangIdle.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__"));
                AnimationClip still = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Momiq/Momiq@Idle.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__"));
                if (still != null || clip != null) (still != null ? still : clip).SampleAnimation(go, 0f);
                var soft = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var s in soft) { s.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MomiqModelSetup.MaterialPath); s.renderingLayerMask = LitByKey | LitByRoom; Freeze(s); }
                Bounds b = go.GetComponentsInChildren<MeshRenderer>()[0].bounds;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) b.Encapsulate(r.bounds);
                float size = tall / b.size.y;
                go.transform.localScale *= size;
                go.transform.SetPositionAndRotation(feet - turn * new Vector3(b.center.x, b.min.y, b.center.z) * size, turn);
                return go.transform;
            }
        }
    }
}
