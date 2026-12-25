using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TwelveChimes.DebugTools
{
    /// <summary>
    /// Start option of the test builds: -trace &lt;folder&gt; writes down every combination of shader and graphics state the game
    /// draws with, into one file per run. GraphicsReady prepares them while the scene loads. With -benchmark the camera also takes
    /// a tour of the whole room, because an hour is recorded without anybody playing.
    /// </summary>
    public static class GraphicsTrace
    {
#if TC_TEST_TOOLS && !UNITY_EDITOR
        private static GraphicsStateCollection trace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Begin()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-trace");
            if (flag < 0 || flag + 1 >= args.Length) return;
            string folder = args[flag + 1];
            trace = new GraphicsStateCollection();
            if (!trace.BeginTrace()) { Debug.LogError("Graphics trace: not possible here."); return; }
            if (args.Contains("-benchmark"))
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => new GameObject("GraphicsTour").AddComponent<Tour>();
            Application.quitting += () =>
            {
                trace.EndTrace();
                trace.runtimePlatform = Application.platform;
                trace.graphicsDeviceType = SystemInfo.graphicsDeviceType;
                trace.qualityLevelName = QualitySettings.names[QualitySettings.GetQualityLevel()];
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, $"{trace.qualityLevelName}_{DateTime.Now:HHmmss}.graphicsstate");
                bool saved = trace.SaveToFile(file);
                Debug.Log($"Graphics trace: {trace.variantCount} variants, {trace.totalGraphicsStateCount} states, saved {saved}: {file}");
            };
        }

        private class Tour : MonoBehaviour
        {
            private static readonly Vector3[] Places =
            {
                new Vector3(0f, 12f, -60f), new Vector3(60f, 40f, 0f), new Vector3(-45f, 60f, 10f), new Vector3(10f, 78f, -22f), new Vector3(-14f, 100f, 14f),
                new Vector3(12f, 125f, 12f), new Vector3(10f, 150f, -12f), new Vector3(100f, 90f, -60f), new Vector3(100f, 30f, 70f), new Vector3(0f, 80f, 90f),
            };

            private readonly HashSet<string> known = new HashSet<string>();
            private int states;

            // What came new, and when: this is where a computer without the lists stops for a moment.
            private void LateUpdate()
            {
                if (trace.totalGraphicsStateCount == states) return;
                string news = $"Graphics news at {Time.timeSinceLevelLoad:0.0} s: {trace.totalGraphicsStateCount - states} states";
                states = trace.totalGraphicsStateCount;
                var variants = new List<GraphicsStateCollection.ShaderVariant>();
                trace.GetVariants(variants);
                foreach (GraphicsStateCollection.ShaderVariant v in variants)
                {
                    string name = $"{(v.shader != null ? v.shader.name : "?")} {trace.GetGraphicsStateCountForVariant(v)} [{string.Join(" ", v.keywords.Select(k => k.name))}]";
                    if (known.Add(name)) news += " | " + name;
                }
                UnityEngine.Debug.Log(news);
            }

            // Everything that is hidden now and may show up later, drawn once: one example per material and kind of mesh.
            private static void ShowHidden(Transform eye)
            {
                var seen = new HashSet<string>();
                foreach (MeshRenderer hidden in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (hidden.enabled && hidden.gameObject.activeInHierarchy) continue;
                    Mesh mesh = hidden.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (mesh == null || hidden.sharedMaterial == null) continue;
                    if (!seen.Add(string.Join(",", hidden.sharedMaterials.Select(m => m != null ? m.name : "")) + string.Join(",", mesh.GetVertexAttributes().Select(a => a.ToString())))) continue;
                    var copy = new GameObject(hidden.name) { layer = hidden.gameObject.layer };
                    copy.transform.SetPositionAndRotation(eye.position + eye.forward * 20f, eye.rotation);
                    copy.transform.localScale = Vector3.one * (3f / Mathf.Max(0.1f, mesh.bounds.size.magnitude));
                    copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var shown = copy.AddComponent<MeshRenderer>();
                    shown.sharedMaterials = hidden.sharedMaterials;
                    shown.shadowCastingMode = hidden.shadowCastingMode;
                }
                UnityEngine.Debug.Log($"Graphics tour: {seen.Count} hidden kinds shown.");
            }

            private IEnumerator Start()
            {
                yield return new WaitForSecondsRealtime(4f); // the hour as the player meets it
                Camera eye = Camera.main;
                foreach (CinemachineBrain brain in FindObjectsByType<CinemachineBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)) brain.enabled = false;
                // Whoever and whatever only shows up for a moment: the hand, the visitors, the view in the glass.
                Transform[] hands = FindObjectsByType<CatchHand>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(h => h.transform).ToArray();
                foreach (Component actor in FindObjectsByType<PersonLook>(FindObjectsInactive.Include, FindObjectsSortMode.None)) actor.gameObject.SetActive(true);
                foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.targetTexture != null)) other.enabled = true;
                foreach (Vector3 place in Places)
                    for (int pitch = -40; pitch <= 40; pitch += 40)
                        for (int yaw = 0; yaw < 360; yaw += 60)
                        {
                            eye.transform.SetPositionAndRotation(place, Quaternion.Euler(pitch, yaw, 0f));
                            foreach (Transform hand in hands)
                            {
                                foreach (Renderer part in hand.GetComponentsInChildren<Renderer>(true)) part.enabled = true;
                                hand.position = place + eye.transform.forward * 25f;
                            }
                            yield return null;
                            yield return null;
                        }
                ShowHidden(eye.transform);
                for (int i = 0; i < 10; i++) yield return null;
                UnityEngine.Debug.Log("Graphics tour done.");
            }
        }
#endif
    }
}
