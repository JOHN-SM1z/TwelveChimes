using System.Collections.Generic;
using System.Linq;
using TwelveChimes.UI;
using TwelveChimes.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TwelveChimes.EditorTools
{
    // Phase 10: the picture behind the title. Everything in it is switched off while the game is played (World/TitleScene).
    public static partial class Stage1GreyboxBuilder
    {
        // From the corner behind the armchair, as low as Momiq: the whole fir, the snow behind it, and room for the menu on the left.
        private static readonly Vector3 TitleEye = new Vector3(112f, 1.5f, -160f), TitleLook = new Vector3(-55f, 54.5f, -29f), TitleMomiq = new Vector3(108.3f, 0f, -153.6f);

        private static void BuildTitle(GameObject camera)
        {
            var root = new GameObject("TitleScene");
            Transform Mark(string name, Vector3 at, Vector3 toward, int layer = 0)
            {
                var mark = new GameObject(name) { layer = layer }.transform;
                mark.SetParent(root.transform, false);
                mark.SetPositionAndRotation(at, Quaternion.LookRotation(toward - at));
                return mark;
            }

            var lights = new GameObject("Lights");
            lights.transform.SetParent(root.transform, false);
            Color[] colors = { new Color(1f, 0.62f, 0.2f), new Color(1f, 0.13f, 0.06f), new Color(0.1f, 0.75f, 0.2f), new Color(0.14f, 0.32f, 1f) };
            Renderer[] strings = HangTitleBulbs(lights.transform, colors.Length);
            // What the bulbs throw on the needles, the cabinet and the curtains. They are too small and too many to be real lights.
            for (int i = 0; i < 6; i++)
            {
                float y = 24f + i * 21f, out_ = Mathf.Lerp(40f, 12f, i / 5f);
                Vector3 side = Quaternion.AngleAxis(i * 137.5f + 40f, Vector3.up) * Vector3.forward * out_;
                Lamp($"Glow_{i}", lights.transform, side + Vector3.up * y, 2700f, 850f, 95f, LitByKey | LitByRoom | RoomLight.HighLight);
            }
            // The tree's light on his face and shoulders, and a little of the window's from behind, so his coat stays red.
            Vector3 toTree = (Vector3.ProjectOnPlane(-TitleMomiq, Vector3.up)).normalized, side_ = Vector3.Cross(Vector3.up, toTree);
            Lamp("OnMomiq_Tree", lights.transform, TitleMomiq + toTree * 3.4f + side_ * 1.6f + Vector3.up * 3.6f, 2700f, 34f, 14f, RoomLight.OnlyMomiq);
            Lamp("OnMomiq_Back", lights.transform, TitleMomiq - toTree * 3f - side_ * 3f + Vector3.up * 2.6f, 5600f, 8f, 12f, RoomLight.OnlyMomiq);

            // The room's own light is too weak here to throw his shadow: a soft dark spot under him and toward the camera.
            var shadow = new GameObject("Shadow") { layer = LayerIgnoreRaycast }.AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(lights.transform, false);
            shadow.transform.SetPositionAndRotation(TitleMomiq - toTree * 0.35f + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.down, toTree));
            shadow.transform.localScale = new Vector3(1.15f, 1.75f, 1f);
            shadow.sprite = PlateSprite();
            shadow.color = new Color(0f, 0f, 0f, 0.8f);

            var scene = root.AddComponent<TitleScene>();
            SetRef(scene, "cameraBrain", camera.GetComponent<CinemachineBrain>());
            SetRef(scene, "shot", Mark("Shot_Title", TitleEye, TitleLook));
            SetRef(scene, "lights", lights);
            SetRefs(scene, "strings", strings);
            var so = new SerializedObject(scene);
            SerializedProperty list = so.FindProperty("colors");
            list.arraySize = colors.Length;
            for (int i = 0; i < colors.Length; i++) list.GetArrayElementAtIndex(i).colorValue = colors[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            SetRef(scene, "star", Object.FindAnyObjectByType<StarGlow>());
            SetRef(scene, "momiqSpot", Mark("Momiq", TitleMomiq, TitleMomiq + toTree, LayerMomiq));
            if (MomiqModelSetup.FilesPresent && MomiqModelSetup.FilesLinked)
            {
                SetRef(scene, "modelPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MomiqModelSetup.ModelPath));
                SetRef(scene, "moves", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MomiqModelSetup.ControllerPath));
            }
            lights.SetActive(false);
            SetRef(Object.FindAnyObjectByType<MenuUI>(), "titleScene", scene);
        }

        // Bulbs along the boughs of the full fir (World/FarTree), one mesh for each string.
        private static Renderer[] HangTitleBulbs(Transform root, int count)
        {
            var random = new System.Random(FoliageSeed + 29);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var labs = Enumerable.Range(0, count).Select(_ => new MeshLab()).ToArray();
            int n = 0;
            foreach (TreeFoliage.Twig twig in farBoughs)
            {
                Vector3[] line = TreeFoliage.Line(twig);
                for (float t = R(0.3f, 0.5f); t < 0.98f; t += R(5f, 7.5f) / twig.length)
                {
                    float step = t * (line.Length - 1);
                    int i = Mathf.Min((int)step, line.Length - 2);
                    // Half of them warm, the rest in turns.
                    labs[R(0f, 1f) < 0.5f ? 0 : 1 + n++ % (count - 1)].At(Vector3.Lerp(line[i], line[i + 1], step - i) + Vector3.up * 0.5f).Ball(Vector3.zero, new Vector3(0.5f, 0.72f, 0.5f), 7);
                }
            }
            Material glass = Glowing("RM_TitleBulb", new Color(0.2f, 0.18f, 0.16f));
            return labs.Select((lab, i) =>
            {
                var go = new GameObject($"String_{i}") { layer = LayerWatcher }; // not in the picture that glass reflects: the shelves got hard green and blue bands
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = lab.Fill(MeshAsset($"TitleBulbs_{i}"));
                var shown = go.AddComponent<MeshRenderer>();
                shown.sharedMaterial = glass;
                shown.shadowCastingMode = ShadowCastingMode.Off;
                return (Renderer)shown;
            }).ToArray();
        }
    }
}
