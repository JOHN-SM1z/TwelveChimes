using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // Phase 9, the memories' photographs: the things in them that the room of today doesn't have. All stand on y = 0 of their
    // own place unless something else is said, and look along +z.
    public static partial class Stage1GreyboxBuilder
    {
        private sealed partial class PhotoStage
        {
            private static readonly Quaternion Up = Quaternion.identity;

            /// <summary>A second one of something that stands in the room or hangs on the tree, without its scripts.</summary>
            public Transform Copy(string path, Vector3 at, Quaternion turn, float size)
            {
                Transform from = Named(path).First();
                var root = new GameObject("Copy_" + from.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                root.SetParent(Root, false);
                foreach (MeshRenderer r in from.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.enabled || !r.TryGetComponent(out MeshFilter shape)) continue;
                    var part = new GameObject(r.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                    part.SetParent(root, false);
                    Matrix4x4 there = Matrix4x4.TRS(from.position, from.rotation, Vector3.one).inverse * r.transform.localToWorldMatrix; // as large as it really is
                    part.localPosition = there.GetPosition();
                    part.localRotation = there.rotation;
                    part.localScale = there.lossyScale;
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
                    var copy = part.gameObject.AddComponent<MeshRenderer>();
                    copy.sharedMaterials = r.sharedMaterials;
                    copy.renderingLayerMask = LitByKey | LitByRoom;
                }
                root.SetPositionAndRotation(at, turn);
                root.localScale = Vector3.one * size;
                return root;
            }

            private static Mesh Shape(string name) => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/_Project/Art/Meshes/{name}.asset");

            private Transform PutMesh(string name, Vector3 at, Quaternion turn, float size, params Material[] materials)
            {
                Transform t = Put(name, new MeshLab().Box(Vector3.zero, Vector3.one * 0.01f), at, turn, size, materials);
                t.GetComponent<MeshFilter>().sharedMesh = Shape(name);
                return t;
            }

            public Transform Ball(Vector3 middle, float radius, Material glass, bool cap = true)
            {
                Transform t = Put("Ball", new MeshLab().Ball(Vector3.zero, Vector3.one, 40), middle, Up, radius, glass);
                if (cap) PutMesh("OrnamentCap", middle + Vector3.up * radius * 0.96f, Up, radius * 0.85f, Own("RM_Brass"));
                return t;
            }

            public Transform Star(Vector3 at, Quaternion turn, float size) => PutMesh("TreeStar", at, turn, size, Own("RM_StarGlass"), Own("RM_Brass"));

            // The glass pine cone, 1.9 long in its own size.
            public Transform Cone(Vector3 at, Quaternion turn, float size) => PutMesh("PineCone", at, turn, size, Dye("GB_Memory", new Color(0.62f, 0.42f, 0.18f), Color.black));

            public Transform Cosmonaut(Vector3 at, Quaternion turn, float tall) =>
                PutMesh("Kosmonavt", at, turn, tall / 1.4f, Own("GB_Kosmonavt"), Own("GB_KosmonavtHelmet"), Own("RM_Visor"), Own("RM_Brass"));

            /// <summary>An open cardboard box with cotton wool and glass balls in it.</summary>
            public void OrnamentBox(Vector3 at, float yaw, float size, int balls)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                var card = new MeshLab();
                card.Box(new Vector3(0f, 0.4f, 0f), new Vector3(28f, 0.8f, 19f));
                foreach (int s in new[] { -1, 1 })
                {
                    card.At(Vector3.zero).Box(new Vector3(s * 13.7f, 5.5f, 0f), new Vector3(0.7f, 11f, 19f));
                    card.Box(new Vector3(0f, 5.5f, s * 9.2f), new Vector3(28f, 11f, 0.7f));
                    card.At(new Vector3(s * 14f, 11f, 0f), Quaternion.Euler(0f, 0f, s * -38f)).Box(new Vector3(s * 4f, 0f, 0f), new Vector3(8f, 0.5f, 19f)); // the lid, folded back
                    card.At(new Vector3(0f, 11f, s * 9.4f), Quaternion.Euler(s * 55f, 0f, 0f)).Box(new Vector3(0f, 0f, s * 4f), new Vector3(27f, 0.5f, 8f));
                }
                card.Place = Matrix4x4.identity;
                Put("Box", card, at, turn, size, Dye("RM_SawnWood", new Color(0.62f, 0.46f, 0.3f)));
                var wool = new MeshLab();
                for (int i = 0; i < 40; i++) wool.Ball(new Vector3(TextureLab.Random(i, 1, 5) * 24f - 12f, 6.5f + TextureLab.Random(i, 2, 5) * 2f, TextureLab.Random(i, 3, 5) * 15f - 7.5f), new Vector3(3.6f, 2f, 3.2f), 10);
                Put("Wool", wool, at, turn, size, Own("RM_Cotton"));
                for (int i = 0; i < balls; i++)
                    Ball(at + turn * new Vector3(-9f + 6f * (i % 4) + TextureLab.Random(i, 7, 5) * 2f, 10f, -4.5f + 8f * (i / 4) + TextureLab.Random(i, 8, 5) * 2f) * size, 2.7f * size, Own("RM_Glass_" + i % 6));
            }

            /// <summary>A sheet of paper with lines of writing, folded once. Lies flat; turn it to hold it up.</summary>
            public void Letter(Vector3 at, Quaternion turn, float size)
            {
                var sheet = new MeshLab();
                sheet.Sheet(8, 10, (u, v) => new Vector3((u - 0.5f) * 12f, Mathf.Abs(v - 0.5f) * 1.8f, (v - 0.5f) * 16f), Vector2.one, true);
                Put("Letter", sheet, at, turn, size, Dye("RM_WhiteCloth", new Color(0.93f, 0.9f, 0.8f)));
                var ink = new MeshLab();
                for (int i = 0; i < 9; i++)
                {
                    float v = 0.88f - i * 0.085f, wide = i == 8 ? 0.35f : 0.68f + 0.14f * TextureLab.Random(i, 3, 9), y = Mathf.Abs(v - 0.5f) * 1.8f + 0.08f;
                    ink.Box(new Vector3((wide - 0.84f) * 6f, y, (v - 0.5f) * 16f), new Vector3(wide * 12f, 0.02f, 0.28f));
                }
                Put("Ink", ink, at, turn, size, Dye("RM_DarkWool", new Color(0.1f, 0.12f, 0.3f)));
            }

            public void HatOnly(Vector3 at, Quaternion turn, float size)
            {
                var random = new System.Random(4);
                var hat = new MeshLab();
                PersonLook.FurHat(hat, 7.6f, (a, b) => Mathf.Lerp(a, b, (float)random.NextDouble()));
                Material fur = Dye("RM_FurWhite", new Color(0.16f, 0.1f, 0.07f)), white = Own("RM_WhiteCloth");
                Put("FurHat", hat, at, turn, size, fur, fur, fur, fur, fur, white, fur, fur, fur); // its bottom is 2 u above "at"
            }

            /// <summary>A few weeks old and wrapped up. "At" is the middle of the back, the head points along +z of its turn, the face up.</summary>
            public void Baby(Vector3 at, Quaternion turn, float size, Material blanket, bool awake = false)
            {
                var wrap = new MeshLab { UvSize = 14f };
                wrap.Sheet(40, 26, (u, v) =>
                {
                    float a = u * Mathf.PI * 2f, z = Mathf.Lerp(-15f, 10.5f, v), wide = Mathf.Lerp(3.2f, 6.4f, Mathf.Sqrt(Mathf.Clamp01(v * 1.6f))) * (1f - 0.28f * Mathf.Pow(v, 6f));
                    float fold = 1f + 0.05f * Mathf.Sin(a * 3f + z * 0.55f);
                    return new Vector3(Mathf.Cos(a) * wide * fold, Mathf.Max(0.2f, 4.6f + Mathf.Sin(a) * wide * 0.78f * fold), z);
                }, new Vector2(2f, 2f), true);
                wrap.Ball(new Vector3(0f, 3.4f, -14.6f), new Vector3(3.3f, 2.6f, 2.4f), 16);
                // The corner of the blanket around the head.
                wrap.Sheet(26, 12, (u, v) => { float a = Mathf.Lerp(-0.25f, 1.25f, u) * Mathf.PI, r = Mathf.Lerp(5.9f, 5f, v); return new Vector3(Mathf.Cos(a) * r, 5f - Mathf.Cos((v - 0.2f) * 1.6f) * 1.2f + (Mathf.Sin(a) < 0f ? 1f : 0f), 13f + Mathf.Sin(a) * r * 1.05f + (v - 0.5f) * 1.2f); }, Vector2.one, true);
                wrap.Ball(new Vector3(0f, 2.6f, 13.6f), new Vector3(6f, 2.4f, 6f), 24);
                Put("Blanket", wrap, at, turn, size, blanket);
                Put("BabySkin", new MeshLab().Ball(new Vector3(0f, 6.6f, 13.4f), new Vector3(4.1f, 3.9f, 4.5f), 28).Ball(new Vector3(0f, 10.5f, 12.8f), new Vector3(0.75f, 0.7f, 0.7f), 12)
                    .Ball(new Vector3(-1.9f, 9.3f, 11.5f), new Vector3(1.5f, 1f, 1.4f), 12).Ball(new Vector3(1.9f, 9.3f, 11.5f), new Vector3(1.5f, 1f, 1.4f), 12), at, turn, size, Own("RM_SkinYoung"));
                var dark = new MeshLab();
                foreach (int s in new[] { -1, 1 })
                    if (awake) dark.Ball(new Vector3(s * 1.6f, 9.95f, 14f), new Vector3(0.62f, 0.5f, 0.75f), 14);
                    else dark.Tube(new[] { new Vector3(s * 0.8f, 10.05f, 14.1f), new Vector3(s * 1.6f, 10f, 13.7f), new Vector3(s * 2.4f, 9.55f, 14.1f) }, new[] { 0.1f, 0.17f, 0.1f }, 8);
                Put("BabyLashes", dark, at, turn, size, Own("RM_Pupil"));
                Put("BabyLips", new MeshLab().Ball(new Vector3(0f, 10.15f, 11f), new Vector3(0.85f, 0.35f, 0.3f), 12), at, turn, size, Own("RM_Lips"));
                var hair = new MeshLab();
                hair.Ball(new Vector3(0f, 6.7f, 14.1f), new Vector3(4.2f, 3.75f, 4.35f), 26);
                Put("BabyHair", hair, at, turn, size, Own("RM_HairBlack"));
            }

            public void Tangerine(Vector3 at, float radius)
            {
                Put("Tangerine", new MeshLab().Ball(Vector3.up * 0.86f, new Vector3(1f, 0.86f, 1f), 20), at, Up, radius, Own("RM_Tangerine"));
                Put("Leaf", new MeshLab().Ball(new Vector3(0.45f, 1.78f, 0f), new Vector3(0.6f, 0.08f, 0.28f), 10), at, Up, radius, Own("RM_Leaf"));
            }

            /// <summary>A wooden chair, its back toward -z.</summary>
            public void Chair(Vector3 at, float yaw, Color wood)
            {
                var lab = new MeshLab { UvSize = 46f };
                Planks(lab, new Vector3(0f, 25.6f, 0f), new Vector3(26f, 2.8f, 26f), 0.8f, Vector3.right);
                foreach (int x in new[] { -1, 1 })
                {
                    Planks(lab, new Vector3(x * 11f, 12.2f, 11f), new Vector3(2.4f, 24.4f, 2.4f), 0.5f, Vector3.up);
                    Planks(lab, new Vector3(x * 11f, 33f, -12f), new Vector3(2.4f, 66f, 2.4f), 0.5f, Vector3.up);
                    Planks(lab, new Vector3(x * 11f, 10f, -0.5f), new Vector3(1.6f, 1.6f, 21f), 0.4f, Vector3.forward);
                }
                Planks(lab, new Vector3(0f, 62f, -12f), new Vector3(21f, 7f, 2f), 0.8f, Vector3.right);
                Planks(lab, new Vector3(0f, 40f, -12f), new Vector3(21f, 3f, 1.6f), 0.5f, Vector3.right);
                for (int i = -1; i <= 1; i++) Planks(lab, new Vector3(i * 5.4f, 50f, -12f), new Vector3(2.8f, 22f, 1f), 0.3f, Vector3.up);
                Put("Chair", lab, at, Quaternion.Euler(0f, yaw, 0f), 1f, Dye("RM_Walnut", wood));
            }

            /// <summary>A wooden box on four thin legs with a small round screen: the first television of the house.</summary>
            public void OldTelevision(Vector3 at, float yaw, float size, bool antenna = true, float light = 420f)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                var wood = new MeshLab { UvSize = 46f };
                Planks(wood, new Vector3(0f, 44f, 0f), new Vector3(44f, 34f, 24f), 1.6f, Vector3.right);
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                    wood.Tube(new[] { new Vector3(x * 17f, 28f, z * 8f), new Vector3(x * 20f, 0f, z * 10f) }, new[] { 1.3f, 0.7f }, 10);
                Put("TvBox", wood, at, turn, size, Own("RM_Walnut"));
                var front = new MeshLab();
                front.Box(new Vector3(-5f, 45f, 12f), new Vector3(31f, 27f, 1.2f), 0.5f);
                foreach (float y in new[] { 53f, 45f }) front.At(new Vector3(16.5f, y, 12.4f), Quaternion.Euler(90f, 0f, 0f)).Lathe(new[] { new Vector2(2.3f, 0f), new Vector2(2f, 1.8f), new Vector2(0f, 1.8f) }, 18);
                front.At(Vector3.zero);
                for (int i = 0; i < 6; i++) front.Box(new Vector3(16.5f, 38f - i * 1.4f, 12.2f), new Vector3(6f, 0.6f, 0.6f));
                if (antenna) foreach (int s in new[] { -1, 1 }) front.Tube(new[] { new Vector3(0f, 61f, -4f), new Vector3(s * 15f, 84f, -6f) }, new[] { 0.45f, 0.25f }, 8);
                if (antenna) front.Ball(new Vector3(0f, 61.5f, -4f), new Vector3(3f, 1.4f, 3f), 14);
                Put("TvFront", front, at, turn, size, Own("GB_TvFrame"));
                var glass = new MeshLab();
                glass.Sheet(20, 16, (u, v) =>
                {
                    float x = u * 2f - 1f, y = v * 2f - 1f, round = 1f - 0.07f * (x * x * y * y * 1.6f + 0.3f * (x * x + y * y));
                    return new Vector3(-5f + x * 14f * round, 45f + y * 12f * round, 12.8f + 1.5f * (1f - x * x) * (1f - y * y));
                }, Vector2.one, true);
                Put("TvGlass", glass, at, turn, size, Dye("GB_TvFrame", new Color(0.2f, 0.22f, 0.26f), new Color(0.75f, 0.85f, 1f) * 1.3f));
                Shine(at + turn * new Vector3(-5f, 45f, 26f) * size, null, light, 9000f, 130f, 100f, false);
            }

            /// <summary>A small green booklet, held up.</summary>
            public void Passport(Vector3 at, Quaternion turn, float size)
            {
                Put("Passport", new MeshLab().Box(Vector3.zero, new Vector3(5f, 7f, 0.6f), 0.15f), at, turn, size, Dye("RM_Leather", new Color(0.04f, 0.2f, 0.12f)));
                Put("PassportGold", new MeshLab().Ball(new Vector3(0f, 0.8f, 0.32f), new Vector3(1.3f, 1.3f, 0.06f), 24).Box(new Vector3(0f, -1.8f, 0.32f), new Vector3(3f, 0.45f, 0.08f)), at, turn, size, Own("RM_Brass"));
            }

            public void Thread(Vector3 from, Vector3 to) =>
                Put("Thread", new MeshLab().Tube(new[] { from, to }, new[] { 0.12f, 0.12f }, 6), Vector3.zero, Up, 1f, Own("RM_Cord"));

            public void Suitcase(Vector3 at, float yaw, Color leather)
            {
                var box = new MeshLab();
                box.Box(new Vector3(0f, 11f, 0f), new Vector3(32f, 20f, 9f), 1.8f);
                Put("Suitcase", box, at, Quaternion.Euler(0f, yaw, 0f), 1f, Dye("RM_Leather", leather));
                var trim = new MeshLab();
                foreach (int x in new[] { -1, 1 }) foreach (float y in new[] { 2.6f, 19.4f }) trim.Box(new Vector3(x * 14f, y, 0f), new Vector3(5f, 3.4f, 9.6f), 0.6f);
                trim.Tube(new[] { new Vector3(-4f, 21f, 0f), new Vector3(-3.2f, 24f, 0f), new Vector3(3.2f, 24f, 0f), new Vector3(4f, 21f, 0f) }, new[] { 0.7f, 0.7f, 0.7f, 0.7f }, 8);
                Put("SuitcaseTrim", trim, at, Quaternion.Euler(0f, yaw, 0f), 1f, Own("RM_DarkWool"));
            }

            /// <summary>Quilts and pillows to sit on, on the floor.</summary>
            public void Quilt(Vector3 at, float yaw, Vector2 size, Material cloth)
            {
                var lab = new MeshLab { UvSize = 40f };
                lab.Sheet(40, 30, (u, v) =>
                {
                    float x = u * 2f - 1f, z = v * 2f - 1f, edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))) * 9f);
                    return new Vector3(x * size.x / 2f, 0.1f + 2.8f * Mathf.Sqrt(edge) + 0.35f * Mathf.Sin(u * 38f) * Mathf.Sin(v * 26f) * edge, z * size.y / 2f);
                }, new Vector2(size.x, size.y) / 40f, true);
                Put("Quilt", lab, at, Quaternion.Euler(0f, yaw, 0f), 1f, cloth);
            }
        }
    }
}
