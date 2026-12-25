using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TwelveChimes.EditorTools
{
    // Phase 9, the tree: bark, needles, cotton wool, more twigs on the sides without a way, glass ornaments, foil, and real
    // shapes for the ornaments that talk or fall. Only pictures: every collider stays the one the other files have built.
    public static partial class Stage1GreyboxBuilder
    {
        private const float FoliageBottom = 9.5f, FoliagePiece = 15f; // one mesh per 15 u of trunk, so the parts out of view cost nothing
        private const int FoliageSeed = 1968;

        private static void DressTree(Transform tree)
        {
            Material bark = BarkMaterial("RM_Bark", 1f), branchBark = BranchBark(bark), twig = TreeMaterial("RM_Twig", new Color(0.24f, 0.17f, 0.12f), 0.15f);
            Material needles = NeedleMaterial("RM_Needles", 0.42f, 0.75f), cotton = TreeMaterial("RM_Cotton", new Color(1f, 1f, 1f), 0.05f, 0f, 0.6f, true);
            cotton.SetColor("_EmissionColor", new Color(0.05f, 0.05f, 0.055f)); // cotton wool is never really dark
            Material foil = TreeMaterial("RM_Foil", new Color(0.92f, 0.93f, 0.96f), 0.86f, 1f, 0f, true);
            Mesh burst = PrickleMesh();
            Material prickles = TreeMaterial("RM_Prickles", Color.white, 0.5f, 0f, 0.3f, true);
            prickles.SetFloat("_Loose", 0.15f);

            int seed = 1;
            foreach (BranchBend branch in Object.FindObjectsByType<BranchBend>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(b => b.transform.position.y).ThenBy(b => b.name))
                DressBranch(branch.transform, seed++, branchBark, needles, cotton, burst, prickles);
            DressTrunk(tree, bark);
            GrowFoliage(tree, twig, needles, foil);
            DressBulbs();
            DressTop(tree, twig, needles, foil, cotton);
            DressSpecialOrnaments();
        }

        private static void DressBranch(Transform branch, int seed, Material bark, Material needles, Material cotton, Mesh burst, Material prickles)
        {
            float length = branch.lossyScale.y * 2f;
            branch.GetComponent<Renderer>().enabled = false;
            Transform Child(string name, params Material[] mats)
            {
                var go = new GameObject(name) { layer = LayerIgnoreRaycast };
                go.transform.SetParent(branch, false);
                go.transform.localScale = new Vector3(1f / branch.lossyScale.x, 1f / branch.lossyScale.y, 1f / branch.lossyScale.z);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return go.transform;
            }
            Transform wood = Child("Bark", bark), green = Child("Needles_Look", needles, cotton);
            wood.gameObject.SetActive(false);
            var look = wood.gameObject.AddComponent<BranchLook>();
            SetRef(look, "wood", wood.GetComponent<MeshFilter>());
            SetRef(look, "green", green.GetComponent<MeshFilter>());
            SetFloat(look, "length", length);
            SetInt(look, "seed", seed);
            var tip = branch.GetComponent<NeedleTip>();
            if (tip == null) SetFloat(look, "prickly", 0.4f);
            wood.gameObject.SetActive(true); // grows now

            Transform marker = branch.Find("Needles");
            if (marker == null) return;
            marker.GetComponent<MeshFilter>().sharedMesh = burst;
            marker.GetComponent<Renderer>().sharedMaterial = prickles;
            marker.gameObject.layer = LayerIgnoreRaycast;
        }

        // The end that hurts: long stiff needles in every direction, red like the bud they grow from. In the shape of the
        // capsule it replaces (2 high, 1 wide), because NeedleTip fits it to the zone that really pricks.
        private static Mesh PrickleMesh()
        {
            var lab = new MeshLab();
            var random = new System.Random(7);
            Color root = new Color(0.2f, 0.03f, 0.025f, 1f), tip = new Color(1f, 0.2f, 0.12f, 1f);
            for (int i = 0; i < 330; i++)
            {
                float y = -0.75f + 1.5f * (i + 0.5f) / 330f, a = i * 2.39996f;
                var out2 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float forward = Mathf.Lerp(0.15f, 1.3f, Mathf.InverseLerp(-0.75f, 0.75f, y)) + (float)random.NextDouble() * 0.25f;
                Vector3 direction = (out2 + Vector3.up * forward).normalized, from = Vector3.up * y * 0.8f + out2 * 0.05f;
                float size = 0.5f + 0.2f * (float)random.NextDouble();
                Vector3 side = Vector3.Cross(direction, out2 + Vector3.up * 0.01f).normalized * 0.042f;
                lab.Tint = root;
                int p = lab.Add(from - side, out2, Vector2.zero), q = lab.Add(from + side, out2, Vector2.zero);
                lab.Tint = tip;
                int t = lab.Add(from + direction * size, out2, Vector2.zero);
                lab.Triangle(p, q, t);
            }
            lab.Tint = new Color(0.32f, 0.09f, 0.05f, 1f);
            lab.Ball(Vector3.zero, new Vector3(0.09f, 0.95f, 0.09f), 14);
            return lab.Fill(MeshAsset("Prickles"), true);
        }

        private static void DressTrunk(Transform tree, Material bark)
        {
            Transform trunk = tree.Find("Trunk");
            trunk.GetComponent<Renderer>().enabled = false;
            var sawn = Mat("RM_SawnWood", new Color(0.95f, 0.95f, 0.95f));
            sawn.SetFloat("_Smoothness", 0.2f);
            sawn.SetTexture("_BaseMap", TextureLab.Paint("SawnWood", 256, 256, (u, v) =>
            {
                float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y) + (TextureLab.Hills(u, v, 4, 4, 3) - 0.5f) * 0.05f;
                float ring = Mathf.Pow(Mathf.Abs(Mathf.Sin(r * 78f)), 3f), crack = TextureLab.Step(0.012f, 0f, Mathf.Abs(Mathf.Atan2(y, x) - 0.9f) * r) * 0.5f;
                return Color.Lerp(new Color(0.72f, 0.54f, 0.33f), new Color(0.5f, 0.33f, 0.18f), ring * 0.8f) * (1f - crack) * (0.9f + 0.2f * TextureLab.Rough(u, v, 24, 24, 8));
            }));
            var look = new GameObject("TrunkLook") { layer = LayerIgnoreRaycast };
            look.transform.SetParent(tree, false);
            look.SetActive(false);
            GameObject Part(string name, params Material[] mats)
            {
                var go = new GameObject(name) { layer = LayerIgnoreRaycast };
                go.transform.SetParent(look.transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return go;
            }
            var grow = look.AddComponent<TrunkLook>();
            SetRef(grow, "bark", Part("Bark", bark, sawn).GetComponent<MeshFilter>());
            SetRef(grow, "cable", Part("GarlandCable", Finish("RM_Cable", new Color(0.03f, 0.1f, 0.05f), 0.5f)).GetComponent<MeshFilter>());
            SetFloat(grow, "radius", TrunkRadius);
            SetFloat(grow, "height", TrunkHeight);
            look.SetActive(true);

            // A heap of cotton wool round the foot of the tree, where every family here puts it.
            var snow = new MeshLab { Tint = new Color(1f, 1f, 1f, 0f) };
            snow.Sheet(72, 16, (u, v) =>
            {
                float a = -u * Mathf.PI * 2f, edge = 5.2f + 1.6f * Mathf.PerlinNoise(Mathf.Cos(a) * 1.3f + 5f, Mathf.Sin(a) * 1.3f + 5f), r = Mathf.Lerp(1.7f, edge, v);
                float lumps = Mathf.PerlinNoise(Mathf.Cos(a) * r * 0.9f + 30f, Mathf.Sin(a) * r * 0.9f + 30f);
                float y = (1f - v) * (1f - v) * 1.2f + lumps * 0.75f * Mathf.Sqrt(Mathf.Clamp01((1f - v) * 3f)) - 0.02f;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }, new Vector2(1f, 1f)); // one side: cotton wool is drawn from both, and two would fight
            var heap = new GameObject("CottonHeap") { layer = LayerIgnoreRaycast };
            heap.transform.SetParent(tree, false);
            heap.AddComponent<MeshFilter>().sharedMesh = snow.Fill(MeshAsset("CottonHeap"), true);
            heap.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/RM_Cotton.mat");
        }

        // ---------------- More tree ----------------

        private static void GrowFoliage(Transform tree, Material bark, Material needles, Material foil)
        {
            var random = new System.Random(FoliageSeed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // What the twigs must stay clear of: Momiq's ways, and everything he should see from afar.
            var ways = Object.FindObjectsByType<BranchBend>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(b => (y: b.transform.position.y, angle: Mathf.Atan2(b.transform.position.z, b.transform.position.x) * Mathf.Rad2Deg)).ToList();
            List<(Vector3 at, float radius)> keepFree = new List<(Vector3 at, float radius)>(), tinsel = new List<(Vector3 at, float radius)>();
            foreach (var strand in Object.FindObjectsByType<TinselStrand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (Collider piece in strand.GetComponentsInChildren<Collider>(true)) tinsel.Add((piece.transform.position + Vector3.up, 4.5f));
            keepFree.AddRange(tinsel);
            foreach (var swing in Object.FindObjectsByType<BaubleSwing>(FindObjectsInactive.Include, FindObjectsSortMode.None)) keepFree.Add((swing.transform.position + Vector3.down * 4.5f, 8f));
            foreach (var talker in Object.FindObjectsByType<TalkingOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None)) keepFree.Add((talker.transform.position, 3f));
            foreach (var candy in Object.FindObjectsByType<CandyOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None)) keepFree.Add((candy.transform.position, 3f));
            foreach (var memory in Object.FindObjectsByType<MemoryOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None)) keepFree.Add((memory.transform.position, 3f));
            keepFree.Add((new Vector3(14f, 10f, 2f), 12f)); // over the gifts
            // The view from the top of the tree to the door, when Dad comes home.
            Transform doorShot = GameObject.Find("Shot_Door").transform, layloDoor = GameObject.Find("LayloDoor").transform, dadDoor = GameObject.Find("DadDoor").transform;
            foreach (Vector3 seen in new[] { layloDoor.position + Vector3.up * 30f, dadDoor.position + Vector3.up * 70f })
                for (float t = 0.02f; t < 0.3f; t += 0.02f) keepFree.Add((Vector3.Lerp(doorShot.position, seen, t), 1.2f + t * 34f));

            var twigs = new List<TreeFoliage.Twig>();
            int tried = 0;
            for (float y = FoliageBottom; y < TrunkHeight - 1.2f; y += R(0.42f, 0.62f))
            {
                float angle = tried++ * 137.508f + R(-14f, 14f); // how real twigs share the light
                if (ways.Any(w => y - w.y > -2f && y - w.y < 5f && Mathf.Abs(Mathf.DeltaAngle(w.angle, angle)) < 40f)) continue;
                Vector3 flat = Quaternion.AngleAxis(-angle, Vector3.up) * Vector3.right;
                float up = y / TrunkHeight;
                var twig = new TreeFoliage.Twig
                {
                    from = flat * (TrunkRadius - 0.15f) + Vector3.up * y,
                    direction = (flat + Vector3.up * R(-0.05f, 0.22f + up * 0.35f)).normalized,
                    length = Mathf.Lerp(14f, 3.2f, Mathf.Pow(up, 0.8f)) * R(0.68f, 1.05f),
                    droop = R(0.16f, 0.3f) * (1.1f - 0.6f * up),
                    foil = R(0f, 1f) < 0.34f ? Mathf.RoundToInt(R(2f, 6f)) : 0,
                };
                if (TreeFoliage.Line(twig).Any(p => keepFree.Any(k => (p - k.at).sqrMagnitude < k.radius * k.radius))) continue;
                twigs.Add(twig);
            }

            var root = new GameObject("Foliage").transform;
            root.SetParent(tree, false);
            PlantTwigs(root, twigs, bark, needles, foil, false);
            HangOrnaments(root, twigs, random, false);
            GrowFarBoughs(tree, tinsel);
        }

        // The full fir that is only seen from across the room (World/FarTree): boughs up to 38 u long, short at the top.
        private static List<TreeFoliage.Twig> farBoughs; // the title hangs its bulbs on them
        private static void GrowFarBoughs(Transform tree, List<(Vector3 at, float radius)> tinsel)
        {
            var random = new System.Random(FoliageSeed + 11);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Material Far(Material mat) { mat.SetFloat("_Far", 1f); return mat; }
            Material bark = Far(TreeMaterial("RM_BoughWood", new Color(0.2f, 0.14f, 0.1f), 0.1f));
            Material needles = Far(NeedleMaterial("RM_BoughNeedles", 0.3f, 0.6f));
            Material foil = Far(TreeMaterial("RM_BoughFoil", new Color(0.92f, 0.93f, 0.96f), 0.86f, 1f, 0f, true));
            const float lowest = 22f, highest = 148.5f, longest = 38f, shortest = 6f;
            var twigs = new List<TreeFoliage.Twig>();
            float y = lowest;
            for (int n = 0; y < highest; n++)
            {
                float up = Mathf.InverseLerp(lowest, highest, y), angle = n * 137.508f + R(-12f, 12f);
                Vector3 flat = Quaternion.AngleAxis(-angle, Vector3.up) * Vector3.right;
                var twig = new TreeFoliage.Twig
                {
                    from = flat * (TrunkRadius - 0.3f) + Vector3.up * y,
                    direction = (flat + Vector3.up * (Mathf.Lerp(0.02f, 0.75f, up * up * up) + R(-0.05f, 0.08f))).normalized,
                    length = Mathf.Lerp(longest, shortest, Mathf.Pow(up, 0.85f)) * R(0.84f, 1.04f),
                    droop = Mathf.Lerp(0.22f, 0.08f, up) * R(0.8f, 1.2f),
                    foil = R(0f, 1f) < 0.3f ? 3 : 0,
                };
                y += Mathf.Lerp(1.3f, 0.42f, up);
                // The star and whoever stands beside it are seen from the whole room: up there the boughs lie flatter.
                for (int tries = 0; tries < 6 && TreeFoliage.Line(twig).Max(p => p.y) > TrunkHeight - 0.4f; tries++) twig.direction = (twig.direction + Vector3.down * 0.2f).normalized;
                if (!TreeFoliage.Line(twig).Any(p => tinsel.Any(k => (p - k.at).sqrMagnitude < 36f))) twigs.Add(twig); // the tinsels stay in view
            }
            var root = new GameObject("FarBoughs").transform;
            root.SetParent(tree, false);
            PlantTwigs(root, twigs, bark, needles, foil, true);
            farBoughs = twigs;
            HangOrnaments(root, twigs, random, true);
            root.gameObject.AddComponent<FarTree>();
        }

        // One mesh per piece of trunk.
        private static void PlantTwigs(Transform root, List<TreeFoliage.Twig> twigs, Material bark, Material needles, Material foil, bool far)
        {
            foreach (var piece in twigs.GroupBy(t => Mathf.FloorToInt(t.from.y / FoliagePiece)))
            {
                var go = new GameObject($"{root.name}_{piece.Key:00}") { layer = LayerIgnoreRaycast };
                go.transform.SetParent(root, false);
                go.SetActive(false);
                MeshFilter Part(string name, params Material[] mats)
                {
                    var part = new GameObject(name) { layer = LayerIgnoreRaycast };
                    part.transform.SetParent(go.transform, false);
                    var shown = part.AddComponent<MeshRenderer>();
                    shown.sharedMaterials = mats;
                    if (far) shown.shadowCastingMode = ShadowCastingMode.Off; // they come and go; their shadows must not
                    return part.AddComponent<MeshFilter>();
                }
                var look = go.AddComponent<TreeFoliage>();
                SetRef(look, "wood", Part("Twigs", bark));
                SetRef(look, "green", Part("Needles", needles, foil));
                SetInt(look, "seed", FoliageSeed + piece.Key);
                var so = new SerializedObject(look);
                if (far)
                {
                    so.FindProperty("needles").floatValue = 5f; // nobody comes near enough to see single needles
                    so.FindProperty("needleSize").vector2Value = new Vector2(2.3f, 0.3f);
                    so.FindProperty("sideGap").vector2Value = new Vector2(0.8f, 1.35f);
                    so.FindProperty("inside").floatValue = 0.3f;
                }
                SerializedProperty list = so.FindProperty("twigs");
                list.arraySize = piece.Count();
                int i = 0;
                foreach (TreeFoliage.Twig t in piece)
                {
                    SerializedProperty e = list.GetArrayElementAtIndex(i++);
                    e.FindPropertyRelative("from").vector3Value = t.from;
                    e.FindPropertyRelative("direction").vector3Value = t.direction;
                    e.FindPropertyRelative("length").floatValue = t.length;
                    e.FindPropertyRelative("droop").floatValue = t.droop;
                    e.FindPropertyRelative("foil").intValue = t.foil;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                go.SetActive(true);
            }
        }

        // Old glass: balls, icicles, cones and "searchlights" (balls with a hollow that shines), all from the same box since 1960.
        private static void HangOrnaments(Transform root, List<TreeFoliage.Twig> twigs, System.Random random, bool far)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Color[] colors = { new Color(0.72f, 0.05f, 0.07f), new Color(0.9f, 0.62f, 0.2f), new Color(0.08f, 0.2f, 0.62f), new Color(0.06f, 0.42f, 0.2f), new Color(0.82f, 0.84f, 0.88f), new Color(0.45f, 0.12f, 0.5f) };
            string kind = far ? "RM_BoughGlass" : "RM_Glass";
            Material[] glass = colors.Select((c, i) => TreeMaterial($"{kind}_{i}", c, 0.93f, 0.85f)).ToArray();
            Material cap = TreeMaterial(kind + "Cap", new Color(0.85f, 0.68f, 0.36f), 0.7f, 1f);
            if (far) foreach (Material mat in glass.Append(cap)) mat.SetFloat("_Far", 1f);
            Mesh[] shapes = { OrnamentMesh("Ball"), OrnamentMesh("Searchlight"), OrnamentMesh("Icicle"), OrnamentMesh("Cone") };
            int n = 0;
            foreach (TreeFoliage.Twig twig in twigs)
            {
                if (twig.length < 3.6f || R(0f, 1f) > (far ? 0.62f : 0.5f)) continue;
                Vector3[] line = TreeFoliage.Line(twig);
                Vector3 at = Vector3.Lerp(line[TreeFoliage.Steps - (far ? 3 : 2)], line[TreeFoliage.Steps - 1], R(0f, 1f));
                int shape = R(0f, 1f) < 0.52f ? 0 : R(0f, 1f) < 0.45f ? 1 : R(0f, 1f) < 0.55f ? 2 : 3;
                var go = new GameObject($"Ornament_{n++:00}") { layer = LayerIgnoreRaycast };
                go.transform.SetParent(root, false);
                go.transform.position = at;
                Vector3 outward = Vector3.ProjectOnPlane(at, Vector3.up);
                go.transform.rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(0f, R(-40f, 40f), 0f);
                go.transform.localScale = Vector3.one * Mathf.Min(far ? R(1.5f, 2.3f) : R(0.8f, 1.35f), twig.length * 0.2f);
                go.AddComponent<MeshFilter>().sharedMesh = shapes[shape];
                var shown = go.AddComponent<MeshRenderer>();
                shown.sharedMaterials = new[] { glass[random.Next(glass.Length)], cap, glass[4] };
                if (far) shown.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // Hangs from (0,0,0); a ball is about 1 in radius. Materials: glass, cap, silver.
        private static Mesh OrnamentMesh(string kind)
        {
            var lab = new MeshLab { UvSize = 1f };
            const float drop = 0.45f; // thread
            lab.Part(1).Tube(new[] { Vector3.zero, Vector3.down * drop }, new[] { 0.02f, 0.02f }, 4, false);
            lab.At(Vector3.down * drop).Lathe(new[] { new Vector2(0.23f, -0.24f), new Vector2(0.22f, -0.06f), new Vector2(0.16f, 0f), new Vector2(0f, 0.01f) }, 14, true, 0.05f, 7);
            lab.Part(0);
            if (kind == "Icicle")
                lab.At(Vector3.down * (drop + 0.15f)).Lathe(Enumerable.Range(0, 26).Select(i =>
                {
                    float t = i / 25f; // from the point up
                    return new Vector2(Mathf.Lerp(0.02f, 0.36f, Mathf.Pow(t, 0.8f)) * (1f + 0.13f * Mathf.Sin(t * 46f)) * (t > 0.96f ? 0.6f : 1f), -3.6f * (1f - t));
                }).ToArray(), 18);
            else if (kind == "Cone")
            {
                lab.At(Vector3.down * (drop + 0.15f)).Lathe(Enumerable.Range(0, 22).Select(i => { float t = i / 21f; return new Vector2(0.72f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.02f, 0.93f, Mathf.Pow(t, 0.75f))), 0.8f) * 0.85f, -2.1f * (1f - t)); }).ToArray(), 20);
                for (int row = 0; row < 8; row++)
                for (int k = 0; k < 9; k++)
                {
                    float t = (row + 0.8f) / 8.6f, a = (k + (row % 2) * 0.5f) * 40f, r = 0.72f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.02f, 0.93f, Mathf.Pow(t, 0.75f))), 0.8f) * 0.85f;
                    lab.At(Vector3.down * (drop + 0.15f + 2.1f * (1f - t)) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r * 0.95f, Quaternion.Euler(-20f, a, 0f)).Ball(Vector3.zero, new Vector3(0.24f, 0.2f, 0.12f), 8);
                }
            }
            else
            {
                lab.At(Vector3.down * (drop + 1.12f));
                lab.Ball(Vector3.zero, Vector3.one, 34);
                if (kind == "Searchlight")
                {
                    // The hollow: silver rings that go in toward the middle, in front (z+).
                    lab.Part(2).At(Vector3.down * (drop + 1.12f) + Vector3.forward * 0.62f, Quaternion.Euler(90f, 0f, 0f));
                    lab.Lathe(new[] { new Vector2(0f, 0.02f), new Vector2(0.18f, 0.06f), new Vector2(0.2f, 0.12f), new Vector2(0.38f, 0.17f), new Vector2(0.4f, 0.23f), new Vector2(0.58f, 0.27f), new Vector2(0.62f, 0.33f), new Vector2(0.78f, 0.12f) }.Select(p => p + Vector2.up * 0.04f).Reverse().ToArray(), 24, true, 0.02f, 12);
                }
            }
            lab.Part(2);
            return lab.Fill(MeshAsset("Ornament_" + kind), true);
        }

        // ---------------- Ornaments with a part in the game ----------------

        private static void DressBulbs()
        {
            var bulb = new MeshLab();
            bulb.Lathe(new[] { new Vector2(0.24f, -0.52f), new Vector2(0.36f, -0.36f), new Vector2(0.49f, -0.08f), new Vector2(0.5f, 0.08f), new Vector2(0.43f, 0.32f), new Vector2(0.27f, 0.62f), new Vector2(0.1f, 0.86f), new Vector2(0f, 0.92f) }, 20);
            Mesh glass = bulb.Fill(MeshAsset("BulbGlass"));
            var socket = new MeshLab();
            socket.Lathe(new[] { new Vector2(0.12f, -0.62f), new Vector2(0.2f, -0.58f), new Vector2(0.21f, -0.3f), new Vector2(0.15f, -0.26f) }, 12);
            Mesh foot = socket.Fill(MeshAsset("BulbSocket"));
            Material plastic = Finish("RM_Cable", new Color(0.03f, 0.1f, 0.05f), 0.5f), lit = TreeMaterial("RM_BulbGlass", new Color(0.30f, 0.24f, 0.18f), 0.88f);
            lit.SetFloat("_Core", 1f);
            lit.SetFloat("_Loose", 0f); // it moves with its branch only
            lit.SetFloat("_Stays", 1f); // it is hot: the player must always see it
            foreach (GarlandBulb lamp in Object.FindObjectsByType<GarlandBulb>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform ball = lamp.transform.Find("Glass"), wire = lamp.transform.Find("Wire");
                ball.rotation = wire.rotation; // it stands on its wire
                ball.GetComponent<MeshFilter>().sharedMesh = glass;
                ball.GetComponent<Renderer>().sharedMaterial = lit;
                wire.GetComponent<Renderer>().sharedMaterial = plastic;
                var holder = new GameObject("Socket") { layer = LayerIgnoreRaycast };
                holder.transform.SetParent(lamp.transform, false);
                holder.transform.SetPositionAndRotation(ball.position, wire.rotation);
                holder.AddComponent<MeshFilter>().sharedMesh = foot;
                holder.AddComponent<MeshRenderer>().sharedMaterial = plastic;
            }
        }

        private static void DressSpecialOrnaments()
        {
            Material gold = Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f);

            // The big ball he swings on: silvered glass that shows the whole room.
            Finish("GB_Glass", new Color(0.62f, 0.78f, 0.92f), 0.96f, 0.9f);
            // The ball itself is the same glass in the tree's shader, and its cap the same brass, so that they can dissolve.
            Material glass = Still(TreeMaterial("RM_BaubleGlass", new Color(0.62f, 0.78f, 0.92f), 0.96f, 0.9f)), capGold = Still(TreeMaterial("RM_BaubleCap", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f));
            capGold.SetFloat("_Wood", 1f); // only where it really covers him: what he holds on to stays
            var crown = new MeshLab();
            crown.Lathe(new[] { new Vector2(0.62f, -0.62f), new Vector2(0.6f, -0.1f), new Vector2(0.5f, 0.12f), new Vector2(0.2f, 0.22f), new Vector2(0f, 0.23f) }, 24, true, 0.04f, 12);
            crown.Tube(Enumerable.Range(0, 17).Select(i => { float a = i / 16f * Mathf.PI * 2f; return new Vector3(Mathf.Cos(a) * 0.2f, 0.42f + Mathf.Sin(a) * 0.24f, 0f); }).ToArray(), Enumerable.Repeat(0.05f, 17).ToArray(), 8, false);
            Mesh crownMesh = crown.Fill(MeshAsset("BaubleCrown"));
            foreach (BaubleSwing swing in Object.FindObjectsByType<BaubleSwing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform cap = swing.transform.Find("Swing/Cap");
                cap.GetComponent<MeshFilter>().sharedMesh = crownMesh;
                cap.GetComponent<Renderer>().sharedMaterial = capGold;
                swing.transform.Find("Swing/Ball").GetComponent<Renderer>().sharedMaterial = glass;
            }

            // Yaltiroq: shiny new plastic, with a painted belt.
            GameObject yaltiroq = GameObject.Find("Yaltiroq");
            Transform ball = yaltiroq.transform.Find("Ball");
            Material plastic = ball.GetComponent<Renderer>().sharedMaterial;
            plastic.SetFloat("_Smoothness", 0.94f);
            plastic.SetFloat("_Metallic", 0.35f);
            plastic.SetTexture("_BaseMap", TextureLab.Paint("YaltiroqPaint", 512, 256, (u, v) =>
            {
                float x = Mathf.Repeat(u * 10f, 1f) - 0.5f, y = (v - 0.5f) * 9f, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float flake = r < 0.42f && Mathf.Abs(Mathf.Sin(a * 3f)) * r < 0.045f + 0.05f * Mathf.Abs(Mathf.Sin(r * 22f)) * TextureLab.Step(0.06f, 0.2f, r) ? 1f : 0f;
                float belt = Mathf.Abs(Mathf.Abs(v - 0.5f) - 0.075f) < 0.007f ? 1f : 0f;
                return flake + belt > 0f ? new Color(0.97f, 0.95f, 0.98f) : new Color(0.86f, 0.09f, 0.3f);
            }));
            plastic.SetColor("_BaseColor", Color.white);
            AddPart(yaltiroq.transform, "Cap", OrnamentCap(), gold, ball.position + Vector3.up * ball.lossyScale.x * 0.47f, Quaternion.identity, ball.lossyScale.x * 0.5f);

            foreach (Transform cosmonaut in Object.FindObjectsByType<TalkingOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.transform).Where(t => t.name.StartsWith("Kosmonavt")))
                DressKosmonavt(cosmonaut, gold);
            DressSoat(GameObject.Find("Soat").transform, gold);
            DressCandies();
            DressMemories();
        }

        private static Mesh OrnamentCap()
        {
            var cap = new MeshLab();
            cap.Lathe(new[] { new Vector2(0.3f, -0.12f), new Vector2(0.28f, 0.12f), new Vector2(0.2f, 0.2f), new Vector2(0f, 0.22f) }, 16, true, 0.05f, 8);
            cap.Tube(Enumerable.Range(0, 13).Select(i => { float a = i / 12f * Mathf.PI * 2f; return new Vector3(Mathf.Cos(a) * 0.1f, 0.3f + Mathf.Sin(a) * 0.12f, 0f); }).ToArray(), Enumerable.Repeat(0.025f, 13).ToArray(), 6, false);
            return cap.Fill(MeshAsset("OrnamentCap"));
        }

        // A blown-glass cosmonaut from 1962: silver-white suit, red helmet, dark visor, painted belt. As tall as before (1.4 u).
        private static void DressKosmonavt(Transform root, Material gold)
        {
            foreach (string old in new[] { "Body", "Helmet" }) root.Find(old).GetComponent<Renderer>().enabled = false;
            var lab = new MeshLab { UvSize = 1f };
            lab.Part(0); // suit
            lab.Lathe(new[] { new Vector2(0f, -0.38f), new Vector2(0.2f, -0.36f), new Vector2(0.255f, -0.24f), new Vector2(0.235f, -0.12f), new Vector2(0.25f, -0.02f), new Vector2(0.27f, 0.08f), new Vector2(0.2f, 0.17f), new Vector2(0f, 0.2f) }, 24);
            for (int side = -1; side <= 1; side += 2)
            {
                lab.Tube(new[] { new Vector3(side * 0.12f, -0.3f, 0f), new Vector3(side * 0.13f, -0.45f, 0.02f), new Vector3(side * 0.135f, -0.6f, 0f) }, new[] { 0.115f, 0.105f, 0.1f }, 12);
                lab.Tube(new[] { new Vector3(side * 0.22f, 0.1f, 0f), new Vector3(side * 0.34f, 0f, 0.05f), new Vector3(side * 0.31f, -0.13f, 0.17f) }, new[] { 0.085f, 0.08f, 0.07f }, 12);
            }
            lab.Box(new Vector3(0f, 0.02f, -0.24f), new Vector3(0.32f, 0.34f, 0.14f), 0.04f);
            lab.Part(1); // red: helmet, belt, boots, gloves
            lab.Ball(new Vector3(0f, 0.38f, 0f), new Vector3(0.29f, 0.29f, 0.29f), 28);
            lab.Lathe(new[] { new Vector2(0.245f, -0.17f), new Vector2(0.262f, -0.16f), new Vector2(0.262f, -0.1f), new Vector2(0.24f, -0.09f) }, 24);
            for (int side = -1; side <= 1; side += 2)
            {
                lab.Ball(new Vector3(side * 0.135f, -0.63f, 0.035f), new Vector3(0.115f, 0.075f, 0.16f), 14);
                lab.Ball(new Vector3(side * 0.3f, -0.16f, 0.2f), new Vector3(0.075f, 0.075f, 0.075f), 12);
            }
            lab.Part(2); // his face, in the opening
            lab.Ball(new Vector3(0f, 0.375f, 0.085f), new Vector3(0.215f, 0.185f, 0.225f), 24);
            lab.Part(3); // gold: rim of the visor, collar, cap
            lab.At(new Vector3(0f, 0.375f, 0.17f), Quaternion.Euler(90f, 0f, 0f)).Tube(Enumerable.Range(0, 25).Select(i => { float a = i / 24f * Mathf.PI * 2f; return new Vector3(Mathf.Cos(a) * 0.215f, 0f, Mathf.Sin(a) * 0.185f); }).ToArray(), Enumerable.Repeat(0.022f, 25).ToArray(), 8, false);
            lab.At(Vector3.zero).Lathe(new[] { new Vector2(0.19f, 0.12f), new Vector2(0.225f, 0.14f), new Vector2(0.225f, 0.18f), new Vector2(0.17f, 0.2f) }, 20);
            lab.At(new Vector3(0f, 0.67f, 0f)).Lathe(new[] { new Vector2(0.09f, -0.05f), new Vector2(0.085f, 0.03f), new Vector2(0f, 0.06f) }, 14);
            lab.Part(4); // the crack in the helmet: he fell once (his 1979 secret)
            Vector3 On(float side, float up) => new Vector3(0f, 0.38f, 0f) + Quaternion.Euler(-up, side, 0f) * Vector3.forward * 0.291f;
            void Crack(params Vector3[] line) => lab.At(Vector3.zero).Tube(line, Enumerable.Range(0, line.Length).Select(i => 0.0085f * (1f - 0.6f * i / line.Length)).ToArray(), 5);
            Crack(On(14f, 47f), On(24f, 53f), On(27f, 62f), On(44f, 63f), On(52f, 72f), On(80f, 70f));
            Crack(On(27f, 62f), On(18f, 70f), On(2f, 71f));
            Crack(On(44f, 63f), On(56f, 57f), On(60f, 48f));
            var figure = new GameObject("Figure") { layer = LayerIgnoreRaycast };
            figure.transform.SetParent(root, false);
            Vector3 outward = Vector3.ProjectOnPlane(root.position, Vector3.up);
            figure.transform.rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(0f, 25f, 0f);
            figure.AddComponent<MeshFilter>().sharedMesh = lab.Fill(MeshAsset("Kosmonavt"));
            figure.AddComponent<MeshRenderer>().sharedMaterials = new[] { Finish("GB_Kosmonavt", new Color(0.82f, 0.84f, 0.9f), 0.86f, 0.35f), Finish("GB_KosmonavtHelmet", new Color(0.75f, 0.07f, 0.05f), 0.88f, 0.25f),
                Finish("RM_OrnamentSkin", new Color(0.87f, 0.6f, 0.46f), 0.8f), gold, Finish("RM_Crack", new Color(0.06f, 0.03f, 0.03f), 0.2f) };
        }

        private static void DressSoat(Transform soat, Material gold)
        {
            Transform rim = soat.Find("Rim");
            rim.GetComponent<Renderer>().sharedMaterial = gold;
            float r = SoatDiameter / 2f;
            var lab = new MeshLab();
            void Ring(float radius, float y, float thick) => lab.Tube(Enumerable.Range(0, 37).Select(i => { float a = i / 36f * Mathf.PI * 2f; return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius); }).ToArray(), Enumerable.Repeat(thick, 37).ToArray(), 8, false);
            for (int side = -1; side <= 1; side += 2) Ring(r * 0.97f, side * SoatThickness * 0.55f, r * 0.08f);
            for (int k = 0; k < 12; k++) // marks for the hours, on both faces
            for (int side = -1; side <= 1; side += 2)
                lab.At(Quaternion.Euler(0f, k * 30f, 0f) * new Vector3(0f, side * (SoatThickness / 2f + SoatFaceSpacing * 1.6f), r * 0.74f), Quaternion.Euler(0f, k * 30f, 0f)).Box(Vector3.zero, new Vector3(r * 0.05f, SoatFaceSpacing, r * 0.1f));
            var trim = AddPart(soat, "Trim", lab.Fill(MeshAsset("SoatTrim")), gold, rim.position, rim.rotation, 1f);
            trim.name = "Trim";
            // Two little bells on top, like the alarm clock he wishes he was.
            var bells = new MeshLab();
            for (int side = -1; side <= 1; side += 2)
                bells.At(new Vector3(side * r * 0.5f, r * 0.98f, 0f), Quaternion.Euler(0f, 0f, -side * 28f)).Ball(Vector3.zero, new Vector3(r * 0.3f, r * 0.26f, r * 0.3f), 18, 0.5f, 1f);
            bells.At(new Vector3(0f, r * 1.02f, 0f)).Ball(Vector3.zero, Vector3.one * r * 0.1f, 10);
            Vector3 front = rim.up;
            AddPart(soat, "Bells", bells.Fill(MeshAsset("SoatBells")), gold, rim.position, Quaternion.LookRotation(front), 1f);
        }

        private static void DressCandies()
        {
            var body = new MeshLab();
            body.Lathe(Enumerable.Range(0, 15).Select(i => { float t = i / 14f; return new Vector2(0.52f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.06f, 0.94f, t)), 0.45f), Mathf.Lerp(-0.86f, 0.86f, t)); }).ToArray(), 22);
            Mesh bodyMesh = body.Fill(MeshAsset("CandyBody"));
            var fan = new MeshLab();
            Vector2[] flare = { new Vector2(0.14f, -0.5f), new Vector2(0.12f, -0.3f), new Vector2(0.34f, 0.12f), new Vector2(0.62f, 0.45f) };
            fan.Lathe(flare, 36, true, 0.2f, 9);
            fan.Lathe(flare.Reverse().ToArray(), 36, true, 0.2f, 9);
            Mesh fanMesh = fan.Fill(MeshAsset("CandyTwist"));
            // In the tree's shader, so that a candy in front of Momiq dissolves like the needles do.
            var paper = Still(TreeMaterial("RM_CandyPaper", Color.white, 0.78f, 0.1f));
            paper.SetTexture("_BaseMap", TextureLab.Paint("CandyPaper", 256, 256, (u, v) =>
            {
                float stripe = Mathf.Repeat(u * 5f + v * 2f, 1f);
                return stripe < 0.5f ? new Color(0.8f, 0.05f, 0.1f) : stripe < 0.56f || stripe > 0.94f ? new Color(0.9f, 0.65f, 0.15f) : new Color(0.95f, 0.92f, 0.85f);
            }));
            var foil = Still(TreeMaterial("RM_CandyFoil", new Color(0.95f, 0.72f, 0.28f), 0.8f, 0.85f));
            foreach (CandyOrnament candy in Object.FindObjectsByType<CandyOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (MeshFilter part in candy.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (part.name == "Body") { part.sharedMesh = bodyMesh; part.GetComponent<Renderer>().sharedMaterial = paper; }
                    if (!part.name.StartsWith("Twist")) continue;
                    part.sharedMesh = fanMesh;
                    part.GetComponent<Renderer>().sharedMaterial = foil;
                    part.transform.localRotation = part.name == "TwistBottom" ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity;
                    part.transform.localScale *= 1.25f;
                }
        }

        // A memory is a pine cone of amber glass. In the capsule's shape (2 high, 1 wide), so its size stays the same.
        private static void DressMemories()
        {
            var lab = new MeshLab();
            float Wide(float t) => 0.44f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 0.97f, Mathf.Pow(t, 1.25f))), 0.75f);
            lab.Lathe(Enumerable.Range(0, 14).Select(i => new Vector2(Wide(i / 13f) * 0.72f, Mathf.Lerp(-0.95f, 0.95f, i / 13f))).ToArray(), 16);
            for (int i = 0; i < 130; i++)
            {
                float t = (i + 0.5f) / 130f, a = i * 137.508f, r = Wide(t);
                Quaternion turn = Quaternion.Euler(0f, a, 0f);
                lab.At(turn * Vector3.forward * r * 0.8f + Vector3.up * Mathf.Lerp(-0.9f, 0.86f, t), turn * Quaternion.Euler(-32f, 0f, 0f)).Ball(Vector3.zero, new Vector3(0.14f, 0.035f, 0.17f) * Mathf.Lerp(1.1f, 0.55f, t), 8);
            }
            Mesh cone = lab.Fill(MeshAsset("PineCone"));
            Material amber = Still(TreeMaterial("RM_MemoryCone", new Color(0.62f, 0.42f, 0.18f), 0.8f)); // it dissolves in front of Momiq, too
            foreach (MemoryOrnament memory in Object.FindObjectsByType<MemoryOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                memory.transform.Find("Glass").GetComponent<MeshFilter>().sharedMesh = cone;
                memory.transform.Find("Glass").GetComponent<Renderer>().sharedMaterial = amber;
            }
        }

        private static GameObject AddPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion rotation, float size)
        {
            var go = new GameObject(name) { layer = LayerIgnoreRaycast };
            go.transform.SetPositionAndRotation(at, rotation);
            go.transform.localScale = Vector3.one * size;
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ---------------- Materials ----------------

        private static Material TreeMaterial(string name, Color color, float smoothness, float metallic = 0f, float through = 0f, bool bothSides = false)
        {
            Material mat = ShaderMaterial(name, "TwelveChimes/TreeLit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Through", through);
            mat.SetFloat("_Cull", bothSides ? (float)CullMode.Off : (float)CullMode.Back);
            return mat;
        }

        // For things that move as a whole, not in the draught like needles.
        private static Material Still(Material mat)
        {
            mat.SetFloat("_Loose", 0f);
            return mat;
        }

        private static Material NeedleMaterial(string name, float smoothness, float through)
        {
            Material mat = TreeMaterial(name, Color.white, smoothness, 0f, through, true);
            mat.SetFloat("_Keep", 0.5f);
            return mat;
        }

        // The same bark for the branches he climbs, but it dissolves where it would hide him: the camera flies through the
        // branches (Deoccluder: Ignore Tag) instead of being pushed into his back on every climb.
        private static Material BranchBark(Material bark)
        {
            Material mat = TreeMaterial("RM_BranchBark", Color.white, bark.GetFloat("_Smoothness"));
            foreach (string map in new[] { "_BaseMap", "_BumpMap" }) mat.SetTexture(map, bark.GetTexture(map));
            mat.SetFloat("_BumpScale", bark.GetFloat("_BumpScale"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Wood", 1f);
            mat.SetFloat("_Loose", 0f); // it moves with its branch only
            return mat;
        }

        private static Material BarkMaterial(string name, float bump)
        {
            float Height(float u, float v)
            {
                // Long flakes that lie over each other, with ragged edges, and fine grain along the wood.
                float warp = (TextureLab.Rough(u, v, 6, 3, 21, 4) - 0.5f) * 0.2f;
                float plates = TextureLab.Cells(u + warp, v + warp * 1.4f, 9, 3, 4, out float lift), small = TextureLab.Cells(u - warp, v + warp, 21, 8, 31, out float lift2);
                float grain = TextureLab.Rough(u + warp * 0.3f, v, 40, 5, 77, 3);
                return TextureLab.Step(0f, 0.42f, plates) * (0.3f + 0.25f * lift) + TextureLab.Step(0f, 0.5f, small) * 0.16f * (0.5f + lift2) + grain * 0.32f;
            }
            Material mat = Mat(name, Color.white);
            mat.SetFloat("_Smoothness", 0.16f);
            mat.SetTexture("_BaseMap", TextureLab.Paint("Bark", 512, 512, (u, v) =>
            {
                float h = Height(u, v), moss = TextureLab.Step(0.58f, 0.8f, TextureLab.Rough(u, v, 4, 4, 90));
                Color wood = Color.Lerp(new Color(0.34f, 0.23f, 0.17f), new Color(0.5f, 0.41f, 0.34f), TextureLab.Rough(u, v, 5, 3, 55));
                Color c = Color.Lerp(new Color(0.13f, 0.08f, 0.055f), wood, TextureLab.Step(0.08f, 0.6f, h));
                return Color.Lerp(c, new Color(0.34f, 0.37f, 0.27f) * (0.5f + h * 0.6f), moss * 0.45f);
            }));
            mat.SetTexture("_BumpMap", TextureLab.Bumps("Bark_Bumps", 512, 512, 4f, Height));
            mat.SetFloat("_BumpScale", bump);
            mat.EnableKeyword("_NORMALMAP");
            return mat;
        }
    }
}
