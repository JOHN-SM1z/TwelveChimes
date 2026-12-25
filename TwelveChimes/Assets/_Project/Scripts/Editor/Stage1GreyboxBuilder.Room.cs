using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace TwelveChimes.EditorTools
{
    // Phase 9, the room: parquet, carpets, wallpaper, Grandma's cabinet, wrapped gifts, the armchair and the laid New Year
    // table. The grey boxes stay where they are and keep their colliders (they are what Momiq climbs and what blocks
    // people's sight); only their pictures are switched off and nicer shapes of the same size are put over them.
    public static partial class Stage1GreyboxBuilder
    {
        private static readonly Color CarpetRed = new Color(0.40f, 0.045f, 0.05f), CarpetDark = new Color(0.20f, 0.025f, 0.03f),
            CarpetNavy = new Color(0.035f, 0.045f, 0.11f), CarpetCream = new Color(0.80f, 0.69f, 0.52f), CarpetOrange = new Color(0.62f, 0.25f, 0.09f);
        // The carpet under the tree: 2.3 x 3 m. Laylo's garland button and the gifts stand on it.
        private static readonly Vector3 RugAt = new Vector3(15f, 0f, -25f);
        private static readonly Vector2 RugSize = new Vector2(140f, 180f);

        private static void DressRoom()
        {
            Transform room = GameObject.Find("Room").transform;
            var root = new GameObject("RoomLook").transform;
            root.SetParent(room, false);
            Material walnut = WoodMaterial("RM_Walnut", new Color(0.62f, 0.38f, 0.24f), 0.5f), oak = WoodMaterial("RM_Oak", new Color(0.95f, 0.68f, 0.42f), 0.42f);
            Material brass = Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f);
            DressFloor(root);
            DressWalls(root);
            DressCabinet(root, walnut, brass);
            DressWallCarpet(root);
            DressTinsel();
            DressGifts(root, brass);
            DressArmchair(root, walnut);
            DressTable(root, walnut, oak, brass);
            DressTvAndKitchen(root, walnut, brass);
        }

        // ---------------- Floor and carpet ----------------

        private static void DressFloor(Transform root)
        {
            Material parquet = Textured("RM_Parquet", new Color(0.86f, 0.8f, 0.76f), 0.5f, TextureLab.Paint("Parquet", 1024, 1024, (u, v) =>
            {
                Parquet(u, v, out float id, out bool lying, out float edge);
                float grain = lying ? TextureLab.Rough(u, v, 6, 110, 5, 3) : TextureLab.Rough(v, u, 6, 110, 9, 3);
                Color c = Color.Lerp(new Color(0.36f, 0.215f, 0.115f), new Color(0.62f, 0.42f, 0.24f), Mathf.Clamp01(id * 0.75f + grain * 0.35f));
                c *= 0.82f + 0.3f * grain;
                return Opaque(Color.Lerp(new Color(0.09f, 0.05f, 0.03f), c, TextureLab.Step(0f, 0.05f, edge)));
            }), TextureLab.Bumps("Parquet_Bumps", 1024, 1024, 1.6f, (u, v) =>
            {
                Parquet(u, v, out float id, out bool lying, out float edge);
                float grain = lying ? TextureLab.Rough(u, v, 6, 110, 5, 3) : TextureLab.Rough(v, u, 6, 110, 9, 3);
                return TextureLab.Step(0f, 0.09f, edge) * 0.8f + grain * 0.12f + id * 0.08f;
            }), 0.7f);
            var floor = new MeshLab();
            // Laid diagonally, as in most flats: one texture is 84 u (1.4 m) of floor.
            void Lay(float x0, float x1, float z0, float z1)
            {
                Vector2 Uv(float x, float z) => new Vector2(x + z, z - x) * (0.7071f / 84f);
                int a = floor.Add(new Vector3(x0, 0f, z0), Vector3.up, Uv(x0, z0)), b = floor.Add(new Vector3(x0, 0f, z1), Vector3.up, Uv(x0, z1));
                int c = floor.Add(new Vector3(x1, 0f, z1), Vector3.up, Uv(x1, z1)), d = floor.Add(new Vector3(x1, 0f, z0), Vector3.up, Uv(x1, z0));
                floor.Triangle(a, b, c);
                floor.Triangle(a, c, d);
            }
            Lay(-150f, 150f, -180f, 180f);
            Lay(150f, 270f, 30f, 190f);
            Look("Floor", root, floor, false, parquet);
            Hide("Floor", "KitchenFloor");

            // The carpet: a Bukhara one, dark red with rows of octagons. Its pile is a small texture repeated over the big one.
            Material rug = Textured("RM_Rug", Color.white, 0.06f, TextureLab.Paint("Rug", 1024, 1316, (u, v) => Gilam(u * RugSize.x, v * RugSize.y, RugSize, 20f, 15f, 14f)), null, 0f);
            Pile(rug, new Vector2(RugSize.x, RugSize.y) / 3f);
            var cloth = new MeshLab().At(RugAt);
            cloth.Sheet(20, 24, (u, v) => new Vector3((u - 0.5f) * RugSize.x, 0.035f, (v - 0.5f) * RugSize.y), Vector2.one);
            var fringe = new MeshLab().At(RugAt);
            var random = new System.Random(12);
            for (int end = -1; end <= 1; end += 2)
                for (float x = -RugSize.x / 2f + 0.4f; x < RugSize.x / 2f; x += 0.75f)
                {
                    float lean = ((float)random.NextDouble() - 0.5f) * 0.9f, length = 2.6f + (float)random.NextDouble() * 0.9f, z = end * RugSize.y / 2f;
                    fringe.Tube(new[] { new Vector3(x, 0.08f, z - end * 0.2f), new Vector3(x + lean * 0.4f, 0.12f, z + end * length * 0.5f), new Vector3(x + lean, 0.06f, z + end * length) }, new[] { 0.16f, 0.12f, 0.05f }, 4, false);
                }
            Look("Rug", root, cloth, false, rug);
            Made(GameObject.Find("Floor").transform, SurfaceKind.Cloth, new Rect(new Vector2(RugAt.x, RugAt.z) - RugSize / 2f, RugSize)); // soft steps, but only on the carpet
            Look("RugFringe", root, fringe, false, Finish("RM_Fringe", CarpetCream, 0.05f));
        }

        // Blocks of 7 x 42 cm in a herringbone. edge: distance to the block's nearest edge, in block widths.
        private static void Parquet(float u, float v, out float id, out bool lying, out float edge)
        {
            const int n = 6, period = 2 * n;
            float x = u * period, y = v * period;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y), k = ((cx - cy) % period + period) % period;
            lying = k < n;
            float along = lying ? x - (cx - k) : y - (cy - (period - 1 - k)), across = lying ? y - cy : x - cx;
            int first = lying ? cx - k : cy - (period - 1 - k);
            first = (first % period + period) % period;
            id = TextureLab.Random(lying ? first : cx % period + 40, lying ? cy % period : first + 40, 3);
            edge = Mathf.Min(Mathf.Min(across, 1f - across), Mathf.Min(along, n - along));
        }

        // One point of a Bukhara carpet, in units from its corner: dark and light bands, a border of small diamonds, and
        // rows of octagons ("gul") with little crosses between them.
        private static Color Gilam(float x, float y, Vector2 size, float cellW, float cellH, float border)
        {
            float edge = Mathf.Min(Mathf.Min(x, size.x - x), Mathf.Min(y, size.y - y)), t = edge / border;
            Color c;
            if (t < 0.1f) c = CarpetDark;
            else if (t < 0.16f) c = CarpetCream;
            else if (t < 0.3f) c = Mathf.Repeat((x + y) / (border * 0.12f), 1f) < 0.5f ? CarpetNavy : CarpetRed;
            else if (t < 0.35f) c = CarpetCream;
            else if (t < 0.82f)
            {
                // The main border: diamonds in a row, along whichever side is near.
                bool side = Mathf.Min(x, size.x - x) < Mathf.Min(y, size.y - y);
                float length = side ? size.y : size.x, step = length / Mathf.Round(length / (border * 0.6f)), a = Mathf.Repeat((side ? y : x) / step, 1f) - 0.5f, b = (t - 0.585f) / 0.47f;
                float d = Mathf.Abs(a) + Mathf.Abs(b);
                c = d < 0.13f ? CarpetCream : d < 0.25f ? CarpetOrange : d < 0.36f ? CarpetNavy : d < 0.42f ? CarpetCream : CarpetDark;
            }
            else if (t < 0.87f) c = CarpetCream;
            else if (t < 0.97f) c = CarpetNavy;
            else
            {
                Vector2 field = size - Vector2.one * border * 2f;
                float w = field.x / Mathf.Round(field.x / cellW), h = field.y / Mathf.Round(field.y / cellH), px = (x - border) / w, py = (y - border) / h;
                float gx = Mathf.Repeat(px, 1f) - 0.5f, gy = Mathf.Repeat(py, 1f) - 0.5f;
                float gul = Mathf.Max(Mathf.Max(Mathf.Abs(gx) * 1.08f, Mathf.Abs(gy) * 1.2f), (Mathf.Abs(gx) + Mathf.Abs(gy)) * 0.8f);
                float kx = Mathf.Repeat(px + 0.5f, 1f) - 0.5f, ky = Mathf.Repeat(py + 0.5f, 1f) - 0.5f, small = Mathf.Abs(kx) + Mathf.Abs(ky);
                bool quarter = gx * gy > 0f;
                c = CarpetRed;
                if (gul < 0.44f) c = CarpetNavy;
                if (gul < 0.41f) c = quarter ? CarpetCream * 0.92f : CarpetOrange;
                if (gul < 0.31f) c = quarter ? CarpetOrange : CarpetCream * 0.92f;
                if (gul < 0.31f && Mathf.Abs(Mathf.Abs(gx) - Mathf.Abs(gy)) < 0.035f) c = CarpetNavy;
                if (gul < 0.17f) c = CarpetNavy;
                if (gul < 0.14f) c = CarpetRed;
                if (gul < 0.06f) c = CarpetCream;
                if (small < 0.17f) c = CarpetNavy;
                if (small < 0.13f) c = CarpetCream;
                if (small < 0.08f) c = CarpetRed;
            }
            // Wool is never one colour: it changes a little from thread row to thread row.
            float wool = TextureLab.Rough(x / size.x, y / size.y, 4, 60, 17, 3);
            return Opaque(c * (0.78f + 0.36f * wool));
        }

        // Threads for a carpet, repeated many times over the pattern.
        private static void Pile(Material mat, Vector2 repeat)
        {
            float Knots(float u, float v)
            {
                float row = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 12f)), knot = Mathf.Abs(Mathf.Sin((u + (Mathf.Repeat(v * 12f, 2f) < 1f ? 0f : 1f / 24f)) * Mathf.PI * 12f));
                return row * 0.45f + knot * 0.35f + TextureLab.Rough(u, v, 24, 24, 8, 2) * 0.3f;
            }
            mat.SetTexture("_DetailAlbedoMap", TextureLab.Paint("Pile", 128, 128, (u, v) => { float h = 0.28f + 0.4f * Knots(u, v); return new Color(h, h, h, 1f); }));
            mat.SetTexture("_DetailNormalMap", TextureLab.Bumps("Pile_Bumps", 128, 128, 2.5f, Knots));
            mat.SetTextureScale("_DetailAlbedoMap", repeat);
            mat.SetFloat("_DetailAlbedoMapScale", 1f);
            mat.SetFloat("_DetailNormalMapScale", 0.8f);
            mat.EnableKeyword("_DETAIL_MULX2");
        }

        // ---------------- Walls ----------------

        private static void DressWalls(Transform root)
        {
            float Pattern(float u, float v)
            {
                // Two broad stripes; on every second one a flower wreath, half a step higher each time.
                float s = u * 4f, x = Mathf.Repeat(s, 1f) - 0.5f;
                int stripe = Mathf.FloorToInt(s);
                float y = Mathf.Repeat(v * 3f + (stripe % 4 == 1 ? 0.5f : 0f), 1f) - 0.5f;
                if (stripe % 2 == 0) return 0f;
                y *= 1.33f;
                float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x), petals = 0.13f + 0.05f * Mathf.Cos(a * 6f), leaves = 0.33f + 0.05f * Mathf.Cos(a * 14f) + 0.05f * Mathf.Abs(Mathf.Cos(a * 2f));
                float flower = TextureLab.Step(0.025f, 0f, r - petals) * TextureLab.Step(0.03f, 0.05f, r), wreath = TextureLab.Step(0.03f, 0f, Mathf.Abs(r - leaves) - 0.03f);
                float stem = TextureLab.Step(0.02f, 0f, Mathf.Abs(x - 0.06f * Mathf.Sin(y * 9f)) - 0.008f) * (r > 0.4f ? 1f : 0f);
                return Mathf.Clamp01(flower + wreath + stem);
            }
            Material wall = Finish("RM_Wallpaper", new Color(0.72f, 0.68f, 0.55f), 0.16f);
            wall.SetTexture("_BaseMap", TextureLab.Paint("Wallpaper", 512, 512, (u, v) =>
            {
                float p = Pattern(u, v), silk = 0.94f + 0.06f * TextureLab.Rough(u, v, 90, 8, 2, 2);
                bool broad = Mathf.FloorToInt(u * 4f) % 2 == 0;
                float line = TextureLab.Step(0.03f, 0.015f, Mathf.Min(Mathf.Repeat(u * 4f, 1f), 1f - Mathf.Repeat(u * 4f, 1f)));
                Color c = broad ? new Color(0.86f, 0.84f, 0.8f) : new Color(0.98f, 0.96f, 0.92f);
                c = Color.Lerp(c, new Color(0.78f, 0.66f, 0.44f), Mathf.Max(p * 0.75f, line * 0.6f));
                return Opaque(c * silk);
            }));
            wall.SetTexture("_BumpMap", TextureLab.Bumps("Wallpaper_Bumps", 512, 512, 1.2f, (u, v) => Pattern(u, v) * 0.6f + TextureLab.Rough(u, v, 90, 60, 2, 2) * 0.25f));
            wall.EnableKeyword("_NORMALMAP");

            // The grey-box walls stretch a texture over their whole length: draw them anew.
            var faces = new MeshLab();
            float min = DoorZ - DoorWidth / 2f, max = DoorZ + DoorWidth / 2f, back = WallX + WallThickness;
            void East(float x, Vector3 right, float z0, float z1, float y0) => faces.Quad(new Vector3(x, (y0 + WallHeight) / 2f, (z0 + z1) / 2f), right, Vector3.up, z1 - z0, WallHeight - y0);
            foreach (var (x, right) in new[] { (WallX, Vector3.back), (back, Vector3.forward) })
            {
                East(x, right, RoomMinZ, min, 0f);
                East(x, right, max, RoomMaxZ, 0f);
                East(x, right, min, max, DoorHeight);
            }
            faces.Quad(new Vector3((WallX + back) / 2f, DoorHeight / 2f, min), Vector3.left, Vector3.up, WallThickness, DoorHeight);
            faces.Quad(new Vector3((WallX + back) / 2f, DoorHeight / 2f, max), Vector3.right, Vector3.up, WallThickness, DoorHeight);
            faces.Quad(new Vector3((WallX + back) / 2f, DoorHeight, DoorZ), Vector3.right, Vector3.back, WallThickness, DoorWidth);
            faces.Quad(new Vector3(DetourWallX, WallHeight / 2f, (DetourWallMinZ + DetourWallMaxZ) / 2f), Vector3.forward, Vector3.up, DetourWallMaxZ - DetourWallMinZ, WallHeight);
            GameObject drawn = Look("WallFaces", root, faces, false, wall);
            drawn.GetComponent<Renderer>().renderingLayerMask = LitByRoom;
            Hide("EastWall_South", "EastWall_North", "KitchenDoor_Top", "WestWall");
        }

        // ---------------- Grandma's cabinet ----------------

        private static void DressCabinet(Transform root, Material wood, Material brass)
        {
            Transform cabinet = GameObject.Find("GlassCabinet").transform;
            var body = new MeshLab { UvSize = 46f };
            var metal = new MeshLab();
            foreach (Transform part in cabinet)
            {
                if (part.GetComponent<MeshFilter>() == null) continue;
                bool shelf = part.name.StartsWith("Cabinet_Shelf"), upright = part.name.StartsWith("Cabinet_Side");
                if (!part.name.StartsWith("Cabinet_") || shelf) continue;
                Planks(body, part.position, part.localScale, 0.35f, upright ? Vector3.up : Vector3.forward);
                part.GetComponent<Renderer>().enabled = false;
            }
            // Doors with a raised frame, a plinth and a moulding on top. They stand out less than a unit.
            void Doors(float x, float y0, float y1, int count)
            {
                float step = (CabinetMaxZ - CabinetMinZ) / count, h = y1 - y0;
                for (int i = 0; i < count; i++)
                {
                    float z = CabinetMinZ + (i + 0.5f) * step, w = step - 1.2f;
                    Planks(body, new Vector3(x + 0.2f, (y0 + y1) / 2f, z), new Vector3(0.5f, h, w), 0.2f, Vector3.up);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Planks(body, new Vector3(x + 0.5f, (y0 + y1) / 2f, z + s * (w / 2f - 2f)), new Vector3(0.7f, h, 4f), 0.3f, Vector3.up);
                        Planks(body, new Vector3(x + 0.5f, (y0 + y1) / 2f + s * (h / 2f - 2f), z), new Vector3(0.7f, 4f, w - 8f), 0.3f, Vector3.forward);
                    }
                    Planks(body, new Vector3(x + 0.45f, (y0 + y1) / 2f, z), new Vector3(0.6f, h - 13f, w - 13f), 0.5f, Vector3.up);
                    float knob = z + (i % 2 == 0 ? 1f : -1f) * (w / 2f - 2f);
                    metal.At(new Vector3(x + 0.8f, (y0 + y1) / 2f, knob), Quaternion.Euler(0f, 0f, -90f));
                    metal.Lathe(new[] { new Vector2(0.9f, 0f), new Vector2(0.45f, 0.3f), new Vector2(0.4f, 0.8f), new Vector2(0.95f, 1.2f), new Vector2(0.9f, 1.7f), new Vector2(0f, 1.95f) }, 14);
                }
            }
            Doors(CabinetFrontX, 5f, CounterTop - 1.5f, 4);
            Doors(DetourWallX + GlassDepth, TopCupboardBottom + 1f, CabinetTop - 1f, 4);
            Planks(body, new Vector3(DetourWallX + GlassDepth / 2f + 0.6f, CabinetTop + 1.2f, (CabinetMinZ + CabinetMaxZ) / 2f), new Vector3(GlassDepth + 2.4f, 2.4f, CabinetMaxZ - CabinetMinZ + 2.4f), 0.9f, Vector3.forward);
            // The back of the glass part: light wood would hide nothing, so it is the same walnut, lying.
            Planks(body, new Vector3(DetourWallX + 0.15f, (CounterTop + TopCupboardBottom) / 2f, (CabinetMinZ + CabinetMaxZ) / 2f), new Vector3(0.3f, TopCupboardBottom - CounterTop, CabinetMaxZ - CabinetMinZ - 4f), 0f, Vector3.up);
            Look("CabinetWood", root, body, true, wood);

            // Glass shelves: green at the edge, as real ones are.
            Material pane = ClearGlass("RM_ShelfGlass", new Color(0.5f, 0.72f, 0.66f, 0.2f), 0.35f, 0.9f);
            var glass = new MeshLab();
            var edges = new MeshLab();
            foreach (float top in GlassShelfTops)
            {
                float z0 = CabinetMinZ + CabinetSideThickness, z1 = CabinetMaxZ - CabinetSideThickness, front = DetourWallX + GlassDepth;
                glass.Box(new Vector3(DetourWallX + GlassDepth / 2f, top - ShelfThickness / 2f, 0.5f * (z0 + z1)), new Vector3(GlassDepth, ShelfThickness, z1 - z0));
                edges.Box(new Vector3(front - 0.05f, top - ShelfThickness / 2f, 0.5f * (z0 + z1)), new Vector3(0.2f, ShelfThickness, z1 - z0), 0.05f);
                foreach (float z in new[] { z0 + 0.6f, z1 - 0.6f })
                    foreach (float x in new[] { front - 3f, DetourWallX + 3f }) { metal.At(new Vector3(x, top - ShelfThickness - 0.35f, z)); metal.Ball(Vector3.zero, new Vector3(0.5f, 0.35f, 0.7f), 8); }
            }
            Look("ShelfGlass", root, glass, false, pane);
            Look("ShelfEdges", root, edges, false, Finish("RM_GlassEdge", new Color(0.1f, 0.24f, 0.2f), 0.94f));
            Look("CabinetBrass", root, metal, false, brass);
            foreach (Transform part in cabinet) if (part.name.StartsWith("Cabinet_Shelf")) part.GetComponent<Renderer>().enabled = false;

            DressBooks(root, cabinet, brass);

            // The good tea set and Grandma's crystal on the upper shelves, where Momiq never comes.
            Material china = China();
            float mid = DetourWallX + GlassDepth / 2f;
            Mesh pot = TeapotMesh(), piala = PialaMesh(), plate = PlateMesh(), crystal = GlassMesh();
            AddDish(root, "Teapot", pot, china, new Vector3(mid, GlassShelfTops[1], -28f), 200f, 1f);
            for (int i = 0; i < 6; i++) AddDish(root, "Piala", piala, china, new Vector3(mid + (i % 2 == 0 ? 3f : -3f), GlassShelfTops[1], -17f + i * 4.4f), i * 50f, 1f);
            for (int i = 0; i < 3; i++)
            {
                GameObject shown = AddDish(root, "ShownPlate", plate, china, new Vector3(DetourWallX + 3.4f, GlassShelfTops[1] + 5.3f, 13f + i * 11.2f), 0f, 0.78f);
                shown.transform.rotation = Quaternion.Euler(0f, 0f, -78f);
            }
            Material cut = CutCrystal();
            for (int i = 0; i < 9; i++) AddDish(root, "ShownCrystal", crystal, cut, new Vector3(mid + (i % 3 - 1) * 3.4f, GlassShelfTops[2], -38f + i * 8.6f), i * 40f, i % 4 == 1 ? 1.9f : 1.25f);
        }

        // Books: two covers, a round spine with gold bands, and pages in between.
        private static void DressBooks(Transform root, Transform cabinet, Material gold)
        {
            var covers = new Dictionary<Material, MeshLab>();
            var pages = new MeshLab { UvSize = 6f };
            var bands = new MeshLab();
            float Linen(float u, float v) => (Mathf.Abs(Mathf.Sin(u * Mathf.PI * 40f)) + Mathf.Abs(Mathf.Sin(v * Mathf.PI * 40f))) * 0.3f + TextureLab.Rough(u, v, 16, 16, 6) * 0.4f;
            Texture2D linen = TextureLab.Bumps("Linen_Bumps", 256, 256, 1.5f, Linen);
            foreach (Transform book in cabinet)
            {
                bool lying = book.name.StartsWith("Book_");
                if (!lying && !book.name.StartsWith("Album_")) continue;
                var look = book.GetComponent<Renderer>();
                Material cover = look.sharedMaterial;
                cover.SetFloat("_Smoothness", 0.32f);
                cover.SetTexture("_BumpMap", linen);
                cover.EnableKeyword("_NORMALMAP");
                if (!covers.TryGetValue(cover, out MeshLab c)) covers[cover] = c = new MeshLab { UvSize = 8f };
                look.enabled = false;

                // Its own directions: the spine looks into the room (+X); thick = through the pages.
                Vector3 thick = lying ? Vector3.up : Vector3.forward, tall = lying ? Vector3.forward : Vector3.up, s = book.localScale;
                float t = Vector3.Dot(s, thick), h = Vector3.Dot(s, tall), d = s.x, board = Mathf.Min(0.28f, t * 0.17f);
                Vector3 Size(float x, float along, float through) => new Vector3(x, 0f, 0f) + tall * along + thick * through;
                foreach (int side in new[] { -1, 1 }) c.Box(book.position + thick * (side * (t - board) / 2f), Size(d, h, board), 0.06f);
                float r = t / 2f;
                c.Tube(new[] { book.position + Vector3.right * (d / 2f - r * 0.45f) - tall * h / 2f, book.position + Vector3.right * (d / 2f - r * 0.45f) + tall * h / 2f }, new[] { r * 0.98f, r * 0.98f }, 14);
                foreach (float at in new[] { -0.36f, -0.3f, 0.3f, 0.36f })
                {
                    Vector3 p = book.position + Vector3.right * (d / 2f - r * 0.45f) + tall * h * at;
                    bands.Tube(new[] { p - tall * 0.12f, p + tall * 0.12f }, new[] { r * 1.01f, r * 1.01f }, 14, false);
                }
                pages.Box(book.position + Vector3.left * 0.1f, Size(d - 0.5f, h - 0.6f, t - 2f * board), 0f);
            }
            foreach (var pair in covers) Look("Covers_" + pair.Key.name, root, pair.Value, true, pair.Key);
            Look("Pages", root, pages, false, Textured("RM_Pages", new Color(0.93f, 0.86f, 0.7f), 0.1f, TextureLab.Paint("Pages", 128, 128, (u, v) =>
            {
                float sheet = 0.72f + 0.28f * Mathf.Min(TextureLab.Rough(u, v, 64, 2, 3, 1), TextureLab.Rough(u, v, 2, 64, 4, 1)) * 2f;
                return Opaque(Color.white * Mathf.Min(1f, sheet));
            }), null, 0f));
            Look("BookGold", root, bands, false, gold);
        }

        // ---------------- The wall carpet ----------------

        private static void DressWallCarpet(Transform root)
        {
            Transform carpet = GameObject.Find("WallCarpet").transform;
            foreach (Renderer r in carpet.GetComponentsInChildren<Renderer>())
                if (!r.name.StartsWith("Carpet_Row")) r.enabled = false;
            float z0 = CarpetMinZ, z1 = EndShelfMinZ - 0.4f;
            var size = new Vector2(z1 - z0, CarpetTopY - CarpetBottom);
            Material wool = Textured("RM_WallCarpet", Color.white, 0.06f, TextureLab.Paint("WallCarpet", 768, 916, (u, v) => Gilam(u * size.x, v * size.y, size, 12f, 9f, 7f)), null, 0f);
            Pile(wool, size / 2.4f);
            var cloth = new MeshLab();
            // It hangs from a rail, so it isn't quite flat. At the rows it stays behind them.
            cloth.Sheet(40, 40, (u, v) => new Vector3(DetourWallX + CarpetThickness + 0.12f * Mathf.Sin(u * 17f) * (1f - v) + 0.06f * Mathf.Sin(u * 41f + v * 5f), Mathf.Lerp(CarpetBottom, CarpetTopY, v), Mathf.Lerp(z0, z1, u)), Vector2.one);
            var fringe = new MeshLab();
            var random = new System.Random(5);
            for (float z = z0 + 0.3f; z < z1; z += 0.55f)
            {
                float lean = ((float)random.NextDouble() - 0.5f) * 0.6f, x = DetourWallX + CarpetThickness;
                fringe.Tube(new[] { new Vector3(x, CarpetBottom + 0.1f, z), new Vector3(x + 0.1f, CarpetBottom - 1.3f, z + lean * 0.4f), new Vector3(x + 0.05f, CarpetBottom - 2.6f, z + lean) }, new[] { 0.13f, 0.1f, 0.04f }, 4, false);
            }
            Look("WallCarpetCloth", root, cloth, false, wool);
            Look("WallCarpetFringe", root, fringe, false, Finish("RM_Fringe", CarpetCream, 0.05f));

            // The rows he climbs: thick twisted cords.
            float Twist(float u, float v) { float a = Mathf.Abs(Mathf.Sin((u * 2f + v * 6f) * Mathf.PI)); return Mathf.Sqrt(a) * 0.8f + TextureLab.Rough(u, v, 24, 24, 3) * 0.2f; }
            Material cord = Textured("RM_Cord", new Color(0.92f, 0.84f, 0.7f), 0.08f, TextureLab.Paint("Cord", 256, 256, (u, v) =>
                Opaque(Color.Lerp(new Color(0.42f, 0.3f, 0.2f), Mathf.FloorToInt(u * 2f + v * 6f) % 4 == 0 ? new Color(0.62f, 0.12f, 0.1f) : Color.white, TextureLab.Step(0.1f, 0.6f, Twist(u, v))))), TextureLab.Bumps("Cord_Bumps", 256, 256, 4f, Twist), 1f);
            var rows = new MeshLab { UvSize = 6f };
            foreach (Renderer r in carpet.GetComponentsInChildren<Renderer>())
            {
                if (!r.name.StartsWith("Carpet_Row")) continue;
                r.enabled = false;
                Bounds b = r.bounds;
                int n = Mathf.CeilToInt(b.size.z / 1.2f);
                rows.Tube(Enumerable.Range(0, n + 1).Select(i => new Vector3(b.center.x, b.center.y, Mathf.Lerp(b.min.z + 0.1f, b.max.z - 0.1f, i / (float)n))).ToArray(),
                    Enumerable.Range(0, n + 1).Select(i => i == 0 || i == n ? RowRadius * 0.6f : RowRadius * 0.99f).ToArray(), 16);
            }
            Look("WallCarpetRows", root, rows, true, cord);
        }

        // ---------------- Laylo's tinsel ----------------

        // Each piece of the strand gets a tuft of foil strips: long to the sides and below, short on top, so his feet stay in view.
        private static void DressTinsel()
        {
            Material foil = TreeMaterial("RM_TinselFoil", new Color(0.86f, 0.88f, 0.93f), 0.78f, 0.95f, 0.1f, true);
            foreach (TinselStrand strand in Object.FindObjectsByType<TinselStrand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform first = strand.GetComponentInChildren<CapsuleCollider>().transform;
                Vector3 s = first.localScale;
                Vector3 top = Quaternion.Inverse(first.rotation) * Vector3.up;
                Mesh tuft = TuftMesh("Tuft_" + strand.name, s, strand.name.Length, new Vector3(top.x, 0f, top.z).normalized);
                int k = 0;
                foreach (CapsuleCollider piece in strand.GetComponentsInChildren<CapsuleCollider>())
                {
                    piece.GetComponent<Renderer>().enabled = false; // its cord is in the tuft, so both dissolve together in front of the camera
                    var go = new GameObject("Foil") { layer = LayerIgnoreRaycast };
                    go.transform.SetParent(piece.transform, false);
                    // Every second one is turned round, so nobody sees that they are all the same. The top stays on top.
                    go.transform.localRotation = k++ % 2 == 0 ? Quaternion.identity : Quaternion.AngleAxis(180f, new Vector3(top.x, 0f, top.z));
                    go.AddComponent<MeshFilter>().sharedMesh = tuft;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = foil;
                    r.renderingLayerMask = LitByKey | LitByRoom;
                }
            }
        }

        private static Mesh TuftMesh(string name, Vector3 pieceScale, int seed, Vector3 top)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            const int TuftStrips = 1250, Lying = 680;
            var lab = new MeshLab();
            float half = pieceScale.y - pieceScale.x / 2f, radius = pieceScale.x / 2f; // of the piece, in world units
            for (int i = 0; i < TuftStrips; i++)
            {
                // The first ones lie flat on top, so the cord never shows where he walks.
                bool lies = i < Lying;
                float a = lies ? Mathf.Atan2(top.z, top.x) + R(-1.5f, 1.5f) : R(0f, Mathf.PI * 2f), y = R(-half, half), shine = R(0.55f, 1.15f);
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), along = Vector3.up * R(-0.8f, 0.8f), bend = Vector3.Cross(outward, Vector3.up) * R(-0.5f, 0.5f);
                float length = R(0.5f, 1.05f) * Mathf.Lerp(1f, 0.28f, Mathf.Clamp01(Vector3.Dot(outward, top) * 1.4f)), wide = R(0.035f, 0.06f);
                Vector3 p0 = outward * radius * 0.85f + Vector3.up * y, p1 = p0 + (outward + along * 0.6f + bend * 0.5f) * length * 0.55f, p2 = p0 + (outward * 0.8f + along * 1.1f + bend) * length;
                if (lies)
                {
                    float way = R(0.35f, 0.75f) * (i % 2 == 0 ? 1f : -1f);
                    Vector3 round = Vector3.Cross(outward, Vector3.up) * R(-0.35f, 0.35f);
                    p0 = outward * radius * 0.8f + Vector3.up * y;
                    p1 = p0 + outward * R(0.1f, 0.24f) + Vector3.up * way * 0.5f + round * 0.5f;
                    p2 = p0 + outward * R(0.06f, 0.34f) + Vector3.up * way + round;
                    wide *= 2f;
                }
                Vector3 across = Vector3.Cross(p2 - p0, outward + along * 0.1f).normalized;
                if (across.sqrMagnitude < 0.5f) across = Vector3.up;
                across = (across + outward * R(-0.6f, 0.6f)).normalized * wide;
                Vector3 n = Vector3.Cross(across, p2 - p0).normalized;
                void Put(Vector3 p, float loose, float w, out int left, out int right)
                {
                    lab.Tint = new Color(shine, shine, shine, loose);
                    left = lab.Add(Scaled(p - across * w), Vector3.Scale(n, pieceScale), Vector2.zero);
                    right = lab.Add(Scaled(p + across * w), Vector3.Scale(n, pieceScale), Vector2.one);
                }
                Vector3 Scaled(Vector3 p) => new Vector3(p.x / pieceScale.x, p.y / pieceScale.y, p.z / pieceScale.z);
                Put(p0, 0f, 1f, out int a0, out int b0);
                Put(p1, 0.35f, 1f, out int a1, out int b1);
                Put(p2, 0.8f, 0.3f, out int a2, out int b2);
                lab.Triangle(a0, a1, b0); lab.Triangle(b0, a1, b1); lab.Triangle(a1, a2, b1); lab.Triangle(b1, a2, b2);
            }
            // The cord inside: a thin silver thread. It shows wherever the foil in front of Momiq dissolves.
            lab.Tint = new Color(0.6f, 0.6f, 0.64f, 0f);
            int from = lab.Points.Count;
            lab.Tube(new[] { Vector3.down * (half + radius * 0.6f), Vector3.up * (half + radius * 0.6f) }, new[] { radius * 0.09f, radius * 0.09f }, 8, false);
            for (int i = from; i < lab.Points.Count; i++)
            {
                Vector3 p = lab.Points[i];
                lab.Points[i] = new Vector3(p.x / pieceScale.x, p.y / pieceScale.y, p.z / pieceScale.z);
                lab.Normals[i] = Vector3.Scale(lab.Normals[i], pieceScale).normalized;
            }
            return lab.Fill(MeshAsset(name), true);
        }

        // ---------------- Gifts ----------------

        private static void DressGifts(Transform root, Material gold)
        {
            float Star(float x, float y, int points, float inner)
            {
                float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                return r - Mathf.Lerp(inner, 1f, Mathf.Pow(Mathf.Abs(Mathf.Cos(a * points / 2f)), 3f)) * 0.36f;
            }
            Color Scattered(float u, float v, int count, int points, float inner, Color paper, Color print)
            {
                float x = u * count, y = v * count;
                if (Mathf.FloorToInt(y) % 2 == 1) x += 0.5f;
                float d = Star(Mathf.Repeat(x, 1f) - 0.5f, Mathf.Repeat(y, 1f) - 0.5f, points, inner), fibre = 0.93f + 0.1f * TextureLab.Rough(u, v, 30, 30, 5, 2);
                return Opaque(Color.Lerp(print, paper, TextureLab.Step(-0.01f, 0.015f, d)) * fibre);
            }
            Material red = Textured("RM_PaperRed", Color.white, 0.55f, TextureLab.Paint("PaperRed", 512, 512, (u, v) => Scattered(u, v, 4, 6, 0.22f, new Color(0.6f, 0.05f, 0.05f), new Color(0.95f, 0.9f, 0.82f))), null, 0f);
            Material blue = Textured("RM_PaperBlue", Color.white, 0.6f, TextureLab.Paint("PaperBlue", 512, 512, (u, v) =>
            {
                float stripe = Mathf.Repeat((u + v) * 4f, 1f);
                Color c = Scattered(u, v, 6, 5, 0.4f, new Color(0.05f, 0.11f, 0.34f), new Color(0.85f, 0.88f, 0.95f));
                return stripe < 0.12f || stripe > 0.17f && stripe < 0.2f ? new Color(0.75f, 0.78f, 0.85f) : c;
            }), null, 0f);
            Material green = Textured("RM_PaperGold", Color.white, 0.5f, TextureLab.Paint("PaperGold", 512, 512, (u, v) =>
            {
                float x = Mathf.Repeat(u * 5f, 1f), y = Mathf.Repeat(v * 5f, 1f), line = Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y));
                Color c = Scattered(u, v, 5, 8, 0.5f, new Color(0.66f, 0.45f, 0.13f), new Color(0.93f, 0.8f, 0.48f));
                return line < 0.03f ? new Color(0.45f, 0.08f, 0.06f) : c;
            }), null, 0f);
            Material silk = Finish("RM_RibbonGold", new Color(0.9f, 0.66f, 0.22f), 0.68f, 0.55f), silver = Finish("RM_RibbonSilver", new Color(0.86f, 0.88f, 0.94f), 0.7f, 0.6f), crimson = Finish("RM_RibbonRed", new Color(0.62f, 0.05f, 0.05f), 0.62f, 0.15f);
            foreach (var (name, paper, ribbon, repeat) in new[] { ("Gift_Small", red, silk, 5f), ("Gift_Medium", blue, silver, 6f), ("Gift_Large", green, crimson, 6f) })
            {
                GameObject gift = GameObject.Find(name);
                gift.GetComponent<Renderer>().enabled = false;
                Vector3 s = gift.transform.localScale, h = s / 2f;
                float w = s.x * 0.15f, lift = 0.03f;
                var box = new MeshLab { UvSize = repeat }.At(gift.transform.position);
                box.Box(Vector3.zero, s, 0.1f);
                // Folded ends of the paper: a shallow triangle on two sides.
                Look(name + "_Paper", root, box, true, paper);

                var band = new MeshLab().At(gift.transform.position);
                band.Box(Vector3.zero, new Vector3(w, s.y + lift * 2f, s.z + lift * 2f), 0.02f);
                band.Box(Vector3.zero, new Vector3(s.x + lift * 2f, s.y + lift * 2f, w), 0.02f);
                // The bow hangs over the edge that looks at the player at the start, out of the way of his feet.
                band.At(gift.transform.position + new Vector3(0f, h.y - w * 1.1f, -h.z - 0.12f), Quaternion.Euler(-90f, 0f, 0f));
                for (int i = 0; i < 6; i++)
                {
                    float turn = i * Mathf.PI / 3f + 0.3f, size = w * (i % 2 == 0 ? 2.1f : 1.6f);
                    Vector3 dir = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), across = Vector3.Cross(Vector3.up, dir);
                    band.Sheet(12, 2, (u, v) =>
                    {
                        float a = u * Mathf.PI * 2f, r = size * 0.5f;
                        return dir * (r - Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r * 0.62f + r * 0.55f + 0.05f) + across * (v - 0.5f) * w * (0.55f + 0.45f * Mathf.Sin(a / 2f));
                    }, Vector2.one, true);
                }
                band.Ball(new Vector3(0f, w * 0.5f, 0f), new Vector3(w * 0.4f, w * 0.32f, w * 0.4f), 10);
                foreach (int side in new[] { -1, 1 })
                    band.Sheet(2, 8, (u, v) => new Vector3(side * v * w * 1.3f + (u - 0.5f) * w * 0.8f, 0.06f + 0.12f * Mathf.Sin(v * 7f), -v * w * 2.8f), Vector2.one, true);
                Look(name + "_Ribbon", root, band, true, ribbon);
            }
        }

        // ---------------- The armchair ----------------

        private static void DressArmchair(Transform root, Material wood)
        {
            float Weave(float u, float v) => Mathf.Abs(Mathf.Sin(u * Mathf.PI * 32f)) * 0.3f + Mathf.Abs(Mathf.Sin(v * Mathf.PI * 32f)) * 0.3f + TextureLab.Rough(u, v, 20, 20, 9) * 0.35f;
            Material cloth = Textured("RM_Upholstery", Color.white, 0.12f, TextureLab.Paint("Upholstery", 512, 512, (u, v) =>
            {
                Color c = new Color(0.36f, 0.09f, 0.08f);
                for (int k = 0; k < 2; k++)
                {
                    float x = Mathf.Repeat(u * 2f + k * 0.5f, 1f) - 0.5f, y = Mathf.Repeat(v * 2f + k * 0.5f, 1f) - 0.5f, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                    float petal = 0.17f + 0.05f * Mathf.Cos(a * 5f + k), leaf = 0.27f + 0.09f * Mathf.Cos(a * 4f);
                    if (r < leaf) c = new Color(0.22f, 0.2f, 0.08f);
                    if (r < petal) c = Color.Lerp(new Color(0.75f, 0.5f, 0.22f), new Color(0.6f, 0.22f, 0.12f), r / petal);
                    if (r < 0.05f) c = new Color(0.85f, 0.72f, 0.4f);
                }
                return Opaque(c * (0.7f + 0.55f * Weave(u, v)));
            }), TextureLab.Bumps("Upholstery_Bumps", 512, 512, 1.6f, Weave), 0.8f);
            var soft = new MeshLab { UvSize = 26f };
            foreach (string part in new[] { "Seat", "Back", "Arm_L", "Arm_R" })
            {
                Transform t = GameObject.Find("Armchair").transform.Find(part);
                t.GetComponent<Renderer>().enabled = false;
                if (part == "Seat")
                {
                    Cushion(soft, t.position + Vector3.down * 3.5f, new Vector3(t.localScale.x - 1f, 11f, t.localScale.z), 0.22f);
                    Cushion(soft, t.position + new Vector3(0f, 6.5f, 1f), new Vector3(38f, 11f, 42f), 0.35f);
                }
                else Cushion(soft, t.position + (part == "Back" ? Vector3.zero : Vector3.down * 4f), t.localScale + (part == "Back" ? new Vector3(0f, 0f, 3f) : new Vector3(1f, 8f, 0f)), part == "Back" ? 0.32f : 0.4f);
            }
            Look("ArmchairCloth", root, soft, true, cloth);
            var feet = new MeshLab();
            foreach (float x in new[] { -21f, 21f }) foreach (float z in new[] { -133f, -171f })
            {
                feet.At(new Vector3(x, 0f, z));
                feet.Lathe(new[] { new Vector2(1.3f, 0f), new Vector2(1.6f, 1.2f), new Vector2(2.4f, 5f), new Vector2(2.6f, 8f) }, 12);
            }
            Look("ArmchairFeet", root, feet, true, wood);
            // A crocheted cover over the back, as every grandmother has.
            Material lace = Textured("RM_Lace", new Color(0.95f, 0.92f, 0.85f), 0.08f, TextureLab.Paint("Lace", 256, 256, (u, v) =>
            {
                float x = Mathf.Repeat(u * 6f, 1f) - 0.5f, y = Mathf.Repeat(v * 6f, 1f) - 0.5f, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                bool thread = Mathf.Abs(r - 0.42f) < 0.07f || Mathf.Abs(r - 0.2f) < 0.05f || r < 0.42f && Mathf.Abs(Mathf.Sin(a * 4f)) < 0.3f || r > 0.5f || Mathf.Min(u, 1f - u) < 0.03f || Mathf.Min(v, 1f - v) < 0.03f;
                return new Color(1f, 1f, 1f, thread ? 1f : 0f);
            }), null, 0f);
            lace.SetFloat("_AlphaClip", 1f);
            lace.SetFloat("_Cutoff", 0.4f);
            lace.EnableKeyword("_ALPHATEST_ON");
            lace.renderQueue = (int)RenderQueue.AlphaTest;
            var cover = new MeshLab();
            cover.Sheet(12, 24, (u, v) =>
            {
                // From behind, over the top edge (78 u), and down in front.
                float x = Mathf.Lerp(16f, -16f, u), s = Mathf.Lerp(-14f, 20f, v), round = 6.2f;
                float a = Mathf.Clamp(s / round, -Mathf.PI / 2f, Mathf.PI / 2f), rest = Mathf.Max(0f, Mathf.Abs(s) - round * Mathf.PI / 2f);
                return new Vector3(x, 72.6f + Mathf.Cos(a) * round - rest, -172f + Mathf.Sin(a) * round);
            }, new Vector2(1f, 1f), true);
            Look("ArmchairLace", root, cover, false, lace);
        }

        // A box with soft, round sides. hard: 0.2 = almost a box, 1 = an egg.
        private static void Cushion(MeshLab lab, Vector3 centre, Vector3 size, float hard, int sides = 32)
        {
            float P(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
            int rings = sides / 2, first = lab.Points.Count;
            lab.Place = Matrix4x4.identity;
            Vector3 r = size / 2f;
            for (int i = 0; i <= rings; i++)
            for (int s = 0; s <= sides; s++)
            {
                float b = i / (float)rings * Mathf.PI - Mathf.PI / 2f, a = s * Mathf.PI * 2f / sides;
                float cb = Mathf.Max(0f, Mathf.Cos(b));
                var p = new Vector3(P(cb, hard) * P(Mathf.Cos(a), hard), P(Mathf.Sin(b), hard), P(cb, hard) * P(Mathf.Sin(a), hard));
                var n = new Vector3(P(cb, 2f - hard) * P(Mathf.Cos(a), 2f - hard) / r.x, P(Mathf.Sin(b), 2f - hard) / r.y, P(cb, 2f - hard) * P(Mathf.Sin(a), 2f - hard) / r.z);
                Vector3 at = centre + Vector3.Scale(p, r), m = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                Vector2 uv = m.y >= m.x && m.y >= m.z ? new Vector2(at.x, at.z) : m.x >= m.z ? new Vector2(at.z, at.y) : new Vector2(at.x, at.y);
                lab.Add(at, n, uv / lab.UvSize);
            }
            for (int i = 0; i < rings; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + i * (sides + 1) + s, b = a + sides + 1;
                lab.Triangle(a, b, a + 1);
                lab.Triangle(a + 1, b, b + 1);
            }
        }

        // ---------------- The New Year table ----------------

        private static void DressTable(Transform root, Material walnut, Material oak, Material brass)
        {
            Transform table = GameObject.Find("DiningTable").transform;
            foreach (Renderer r in table.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var wood = new MeshLab { UvSize = 40f };
            foreach (Transform leg in table)
                if (leg.name.StartsWith("Leg"))
                {
                    wood.At(new Vector3(leg.position.x, 0f, leg.position.z));
                    wood.Lathe(new[] { new Vector2(1.2f, 0f), new Vector2(1.5f, 2f), new Vector2(1.2f, 5f), new Vector2(2f, 24f), new Vector2(1.5f, 30f), new Vector2(2.2f, 32f), new Vector2(2.2f, 41f) }, 14);
                }
            wood.Place = Matrix4x4.identity;
            Planks(wood, TableCenter + Vector3.up * 42.8f, new Vector3(TableSize.x - 1f, 3.6f, TableSize.z - 1f), 0.5f, Vector3.right);
            BuildChair(wood, GameObject.Find("GuestChair").transform);
            Look("TableWood", root, wood, true, walnut);

            // The cloth: white, with a red suzani border, hanging down in folds.
            Material linen = Textured("RM_Tablecloth", new Color(0.93f, 0.92f, 0.9f), 0.12f, TextureLab.Paint("Tablecloth", 512, 256, (u, v) =>
            {
                Color c = Color.white;
                float y = (v - 0.3f) / 0.22f, x = Mathf.Repeat(u * 4f, 1f) - 0.5f, r = Mathf.Sqrt(x * x * 1.6f + y * y * 0.16f), a = Mathf.Atan2(y * 0.4f, x);
                if (Mathf.Abs(v - 0.05f) < 0.018f || Mathf.Abs(v - 0.56f) < 0.012f) c = new Color(0.62f, 0.05f, 0.06f);
                if (r < 0.3f + 0.035f * Mathf.Cos(a * 12f)) c = new Color(0.62f, 0.05f, 0.06f);
                if (r < 0.2f) c = Color.white;
                if (r < 0.16f + 0.03f * Mathf.Cos(a * 8f)) c = new Color(0.1f, 0.13f, 0.32f);
                if (r < 0.07f) c = new Color(0.85f, 0.6f, 0.2f);
                float between = Mathf.Abs(Mathf.Abs(x) - 0.5f) * 2.2f + Mathf.Abs(y) * 0.5f;
                if (between < 0.18f) c = new Color(0.16f, 0.34f, 0.16f);
                return Opaque(c * (0.95f + 0.05f * TextureLab.Rough(u, v, 60, 40, 2, 2)));
            }), null, 0f);
            var cloth = new MeshLab().At(TableCenter);
            float hx = TableSize.x / 2f + 0.5f, hz = TableSize.z / 2f + 0.5f, corner = 3.5f, top = TableSize.y + 0.12f, hang = 17f;
            float straightX = 2f * (hx - corner), straightZ = 2f * (hz - corner), arc = corner * Mathf.PI / 2f, around = 2f * (straightX + straightZ) + 4f * arc;
            // Once round the edge, counter-clockwise: where it is, and which way is out.
            (Vector3 at, Vector3 way) Edge(float s)
            {
                s = Mathf.Repeat(s, around);
                Vector3[] way = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
                for (int side = 0; side < 4; side++)
                {
                    float straight = side % 2 == 0 ? straightZ : straightX;
                    Vector3 o = way[side], next = way[(side + 1) % 4], mid = side % 2 == 0 ? o * hx : o * hz;
                    if (s < straight) return (mid + next * (s - straight / 2f), o);
                    s -= straight;
                    if (s < arc)
                    {
                        float a = s / corner;
                        Vector3 centre = mid - o * corner + next * (straight / 2f), dir = o * Mathf.Cos(a) + next * Mathf.Sin(a);
                        return (centre + dir * corner, dir);
                    }
                    s -= arc;
                }
                return (Vector3.zero, Vector3.right);
            }
            cloth.Sheet(260, 7, (u, v) =>
            {
                var (at, way) = Edge(u * around);
                float down = (1f - v) * hang, fold = Mathf.Sin(u * around * 0.62f) * 0.9f + Mathf.Sin(u * around * 0.27f + 1f) * 0.8f;
                return at + Vector3.up * (top - down) + way * (0.15f + (fold + 1.2f) * Mathf.Pow(1f - v, 1.3f) * 0.75f);
            }, new Vector2(12f, 1f), true);
            var plain = new MeshLab().At(TableCenter + Vector3.up * top);
            int hub = plain.Add(Vector3.zero, Vector3.up, new Vector2(0f, 0.8f)), ring = plain.Points.Count;
            for (int i = 0; i <= 80; i++) { Vector3 p = Edge(i / 80f * around).at; plain.Add(p, Vector3.up, new Vector2(p.x / 60f, 0.8f + 0.1f * Mathf.Sin(p.z))); }
            for (int i = 0; i < 80; i++) plain.Triangle(hub, ring + i + 1, ring + i);
            Look("Tablecloth", root, cloth, true, linen);
            Look("TableclothTop", root, plain, true, linen);

            // What stands on it.
            Material china = China(), glass = CutCrystal();
            Mesh plate = PlateMesh(), piala = PialaMesh(), bowl = BowlMesh(), glassMesh = GlassMesh();
            Vector3 On(float x, float z) => TableCenter + new Vector3(x, top, z);
            foreach (var (x, z) in new[] { (37f, 0f), (20f, -20f), (-8f, -20f), (-32f, -19f), (20f, 20f), (-8f, 20f), (-32f, 19f) })
            {
                AddDish(root, "Plate", plate, china, On(x, z), x * 7f, 1f);
                float side = Mathf.Abs(z) < 1f ? 0f : Mathf.Sign(z);
                AddDish(root, "TableGlass", glassMesh, glass, On(x - (side == 0f ? 8f : 6f), z == 0f ? 8f : z - side * 7.5f), 0f, 1.15f);
                AddDish(root, "Piala", piala, china, On(x + (side == 0f ? -8f : 7f), z == 0f ? -8f : z - side * 6.5f), x, 1f);
            }
            AddDish(root, "Teapot", TeapotMesh(), china, On(6f, 9f), 40f, 1f);

            // Salads: olivier and grated beet, tangerines, grapes, bread and a bottle for midnight.
            Material salad = Finish("RM_Olivier", new Color(0.82f, 0.74f, 0.5f), 0.35f), beet = Finish("RM_Beet", new Color(0.38f, 0.03f, 0.1f), 0.45f), peel = Finish("RM_Tangerine", new Color(0.93f, 0.36f, 0.03f), 0.42f), grape = Finish("RM_Grape", new Color(0.17f, 0.04f, 0.15f), 0.75f), leaf = Finish("RM_Leaf", new Color(0.07f, 0.2f, 0.05f), 0.35f);
            var random = new System.Random(31);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            foreach (var (x, z, food, name) in new[] { (-18f, 2f, salad, "Olivier"), (24f, 1f, beet, "Beet") })
            {
                AddDish(root, "Bowl", bowl, china, On(x, z), x, 1f);
                var heap = new MeshLab();
                for (int i = 0; i < 90; i++)
                {
                    float a = R(0f, 6.28f), r = Mathf.Sqrt(R(0f, 1f)) * 5.6f;
                    heap.At(On(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r) + Vector3.up * (3.6f + 2.2f * (1f - r * r / 33f)), Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f)));
                    heap.Box(Vector3.zero, Vector3.one * R(0.8f, 1.3f), 0.2f);
                }
                heap.At(On(x, z) + Vector3.up * 3.4f);
                heap.Ball(Vector3.zero, new Vector3(6f, 2.4f, 6f), 16);
                Look(name, root, heap, false, food);
            }
            var fruit = new MeshLab { UvSize = 4f };
            var stalks = new MeshLab();
            foreach (var (x, z, y) in new[] { (-0.5f, -4f, 0f), (3.6f, -4.6f, 0f), (1.4f, -7.6f, 0f), (1.5f, -5.4f, 3.1f), (-16f, 16f, 0f), (29f, 14f, 0f), (10f, -8f, 0f) })
            {
                Vector3 at = On(x, z) + Vector3.up * (1.75f + y);
                fruit.At(at, Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)));
                fruit.Lathe(Enumerable.Range(0, 11).Select(i => { float b = i / 10f * Mathf.PI - Mathf.PI / 2f; return new Vector2(Mathf.Max(0f, Mathf.Cos(b)) * 2.1f, Mathf.Sin(b) * 1.75f - (i == 10 ? 0.22f : 0f)); }).ToArray(), 18, true, 0.012f, 9);
                stalks.Place = fruit.Place;
                stalks.Ball(new Vector3(0f, 1.6f, 0f), new Vector3(0.35f, 0.16f, 0.35f), 6);
            }
            Material zest = peel;
            zest.SetTexture("_BumpMap", TextureLab.Bumps("Zest_Bumps", 128, 128, 2f, (u, v) => TextureLab.Step(0f, 0.5f, TextureLab.Cells(u, v, 14, 14, 6, out _))));
            zest.EnableKeyword("_NORMALMAP");
            Look("Tangerines", root, fruit, true, zest);
            Look("Stalks", root, stalks, false, leaf);
            var grapes = new MeshLab();
            for (int i = 0; i < 46; i++)
            {
                float t = i / 45f, a = R(0f, 6.28f), r = Mathf.Lerp(3.2f, 0.4f, t) * Mathf.Sqrt(R(0.2f, 1f));
                grapes.At(On(-30f + Mathf.Cos(a) * r + t * 7f, 1f + Mathf.Sin(a) * r) + Vector3.up * (0.9f + R(0f, 1f) * Mathf.Lerp(3f, 0.6f, t)));
                grapes.Ball(Vector3.zero, new Vector3(0.85f, 0.95f, 0.85f), 10);
            }
            Look("Grapes", root, grapes, false, grape);

            // Non: round bread with a stamped middle, two on top of each other.
            Material crust = Textured("RM_Bread", Color.white, 0.38f, TextureLab.Paint("Bread", 256, 128, (u, v) =>
            {
                float middle = 1f - Mathf.InverseLerp(0.45f, 1f, v), hole = TextureLab.Step(0.09f, 0.05f, Mathf.Sqrt(Mathf.Pow(Mathf.Repeat(u * 12f, 1f) - 0.5f, 2f) + Mathf.Pow(Mathf.Repeat(v * 14f, 1f) - 0.5f, 2f)) - 0.1f) * (v > 0.78f ? 1f : 0f);
                Color c = Color.Lerp(new Color(0.78f, 0.5f, 0.22f), new Color(0.55f, 0.26f, 0.08f), TextureLab.Rough(u, v, 6, 5, 12) * 0.9f * (0.5f + middle * 0.7f));
                if (TextureLab.Random(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 40f), 2) > 0.93f && v > 0.72f) c = new Color(0.9f, 0.82f, 0.62f); // sesame
                return Opaque(Color.Lerp(c, new Color(0.3f, 0.16f, 0.06f), hole));
            }), null, 0f);
            var bread = new MeshLab();
            var loaf = new[] { new Vector2(0f, 0f), new Vector2(6f, 0f), new Vector2(7.6f, 0.9f), new Vector2(7.8f, 1.9f), new Vector2(7f, 2.9f), new Vector2(5.6f, 3.1f), new Vector2(4.4f, 2.4f), new Vector2(3.4f, 1.5f), new Vector2(0f, 1.3f) };
            bread.UvSize = Enumerable.Range(1, loaf.Length - 1).Sum(i => Vector2.Distance(loaf[i], loaf[i - 1]));
            foreach (var (x, y, z, tilt) in new[] { (-4f, 0f, 4f, 0f), (-6f, 2.4f, 5.5f, 7f) }) { bread.At(On(x, z) + Vector3.up * y, Quaternion.Euler(tilt, x * 30f, tilt * 0.5f)); bread.Lathe(loaf, 30, true, 0.012f, 7); }
            Look("Bread", root, bread, true, crust);

            var bottle = new MeshLab().At(On(13f, 4f));
            bottle.Lathe(new[] { new Vector2(0f, 0f), new Vector2(2.6f, 0f), new Vector2(2.75f, 0.6f), new Vector2(2.75f, 9f), new Vector2(2.4f, 11f), new Vector2(1.2f, 14f), new Vector2(0.95f, 16f), new Vector2(0.95f, 16.5f) }, 24);
            Look("Bottle", root, bottle, true, Finish("RM_BottleGlass", new Color(0.02f, 0.07f, 0.03f), 0.93f));
            var foil = new MeshLab().At(On(13f, 4f));
            foil.Lathe(new[] { new Vector2(1.62f, 13f), new Vector2(1.05f, 15.8f), new Vector2(1.15f, 16.4f), new Vector2(1.3f, 17.6f), new Vector2(1.1f, 18.6f), new Vector2(0f, 18.9f) }, 20, true, 0.02f, 9);
            foil.Lathe(new[] { new Vector2(2.78f, 3f), new Vector2(2.78f, 8f) }, 24);
            Look("BottleFoil", root, foil, false, silkGold());

            // Plates and a picture on the wall behind.
            foreach (var (x, y, size) in new[] { (-122f, 112f, 1.25f), (-104f, 122f, 0.95f), (-122f, 90f, 0.95f) })
            {
                GameObject shown = AddDish(root, "WallPlate", plate, china, new Vector3(x, y, RoomMaxZ - 1.2f), 0f, size);
                shown.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            Material silkGold() => Finish("RM_RibbonGold", new Color(0.9f, 0.66f, 0.22f), 0.68f, 0.55f);
            HangPicture(root, "Registan", new Vector3(-150f, 100f, 105f), Quaternion.LookRotation(Vector3.left), new Vector2(46f, 32f), oak, "Picture_Registan", (u, v) =>
            {
                // A print of three blue domes and two minarets at dusk.
                Color sky = Color.Lerp(new Color(0.85f, 0.6f, 0.38f), new Color(0.2f, 0.3f, 0.5f), v), c = sky;
                bool tower = (Mathf.Abs(u - 0.14f) < 0.022f + 0.008f * (0.7f - v) || Mathf.Abs(u - 0.86f) < 0.022f + 0.008f * (0.7f - v)) && v < 0.74f;
                foreach (var (x, w) in new[] { (0.3f, 0.085f), (0.5f, 0.11f), (0.7f, 0.085f) })
                {
                    float dx = (u - x) / w, baseY = 0.42f + w * 0.6f;
                    if (Mathf.Abs(dx) < 0.85f && v < baseY && v > 0.3f) c = new Color(0.55f, 0.42f, 0.27f);
                    if (v >= baseY && Mathf.Abs(dx) < Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((v - baseY) / (w * 2.1f), 1.7f)))) c = Color.Lerp(new Color(0.06f, 0.36f, 0.42f), new Color(0.2f, 0.6f, 0.62f), 0.5f + 0.5f * Mathf.Sin(dx * 14f));
                }
                if (v < 0.42f && u > 0.18f && u < 0.82f)
                {
                    c = new Color(0.62f, 0.47f, 0.3f);
                    float ax = Mathf.Repeat((u - 0.18f) / 0.128f, 1f) - 0.5f;
                    if (Mathf.Abs(ax) < 0.32f && v < 0.3f + 0.06f * (1f - Mathf.Abs(ax) * 3f)) c = new Color(0.1f, 0.14f, 0.24f);
                    if (v > 0.38f) c = new Color(0.1f, 0.3f, 0.42f);
                }
                if (tower) c = Mathf.Repeat(v * 14f, 1f) < 0.3f ? new Color(0.1f, 0.35f, 0.45f) : new Color(0.66f, 0.5f, 0.32f);
                if (v < 0.12f) c = Color.Lerp(new Color(0.3f, 0.24f, 0.2f), new Color(0.5f, 0.38f, 0.28f), v / 0.12f);
                return Opaque(c * (0.9f + 0.15f * TextureLab.Rough(u, v, 30, 20, 7)));
            });
        }

        // A wooden chair where the grey one stands: seat 26 u wide at 27 u, the back on the side away from the table.
        private static void BuildChair(MeshLab wood, Transform chair)
        {
            foreach (Renderer r in chair.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Vector3 seat = chair.Find("Seat").position;
            seat.y = 0f;
            Planks(wood, seat + Vector3.up * 25.6f, new Vector3(26f, 2.8f, 26f), 0.8f, Vector3.right);
            foreach (int z in new[] { -1, 1 })
            {
                Planks(wood, seat + new Vector3(-11f, 12.2f, z * 11f), new Vector3(2.4f, 24.4f, 2.4f), 0.5f, Vector3.up);
                Planks(wood, seat + new Vector3(12f, 35f, z * 11f), new Vector3(2.4f, 70f, 2.4f), 0.5f, Vector3.up);
                Planks(wood, seat + new Vector3(0.5f, 10f, z * 11f), new Vector3(21f, 1.6f, 1.6f), 0.4f, Vector3.right);
            }
            Planks(wood, seat + new Vector3(12f, 66f, 0f), new Vector3(2f, 7f, 21f), 0.8f, Vector3.forward);
            Planks(wood, seat + new Vector3(12f, 36f, 0f), new Vector3(1.6f, 3f, 21f), 0.5f, Vector3.forward);
            for (int i = -1; i <= 1; i++) Planks(wood, seat + new Vector3(12f, 50f, i * 5.4f), new Vector3(1f, 26f, 2.8f), 0.3f, Vector3.up);
        }

        // ---------------- TV corner and kitchen ----------------

        private static void DressTvAndKitchen(Transform root, Material walnut, Material brass)
        {
            Transform stand = GameObject.Find("TvCabinet").transform;
            stand.GetComponent<Renderer>().enabled = false;
            var wood = new MeshLab { UvSize = 46f };
            Vector3 p = stand.position, s = stand.localScale;
            Planks(wood, p + Vector3.up * 1.5f, new Vector3(s.x, s.y - 3f, s.z), 0.5f, Vector3.forward);
            var knobs = new MeshLab();
            for (int i = 0; i < 3; i++)
            {
                float z = p.z + (i - 1) * s.z / 3f;
                Planks(wood, new Vector3(p.x - s.x / 2f - 0.2f, p.y + 1f, z), new Vector3(0.7f, s.y - 7f, s.z / 3f - 2f), 0.3f, Vector3.forward);
                knobs.At(new Vector3(p.x - s.x / 2f - 0.5f, p.y + 1f, z), Quaternion.Euler(0f, 0f, 90f));
                knobs.Lathe(new[] { new Vector2(0.9f, 0f), new Vector2(0.4f, 0.7f), new Vector2(1f, 1.2f), new Vector2(0f, 1.9f) }, 12);
            }
            foreach (float dx in new[] { -7f, 7f }) foreach (float dz in new[] { -s.z / 2f + 5f, s.z / 2f - 5f }) Planks(wood, new Vector3(p.x + dx, 1.5f, p.z + dz), new Vector3(3f, 3f, 3f), 0.3f, Vector3.up);
            // The TV's foot.
            var foot = new MeshLab();
            foot.Box(new Vector3(TvCentre.x, 29f, TvCentre.z), new Vector3(12f, 1.4f, 34f), 0.5f);
            foot.Box(new Vector3(TvCentre.x, 32.5f, TvCentre.z), new Vector3(3f, 8f, 12f), 0.5f);
            Look("TvFoot", root, foot, false, Finish("GB_TvFrame", new Color(0.05f, 0.05f, 0.06f), 0.6f));
            Look("TvStand", root, wood, true, walnut);
            Look("TvKnobs", root, knobs, false, brass);

            // What one sees of the kitchen through the door: an old fridge and a cupboard.
            var white = new MeshLab();
            white.Box(new Vector3(258f, 48f, 176f), new Vector3(26f, 92f, 26f), 2.5f);
            white.Box(new Vector3(244.6f, 34f, 176f), new Vector3(1.6f, 58f, 25f), 0.7f);
            white.Box(new Vector3(244.6f, 79f, 176f), new Vector3(1.6f, 27f, 25f), 0.7f);
            white.Box(new Vector3(262f, 24f, 142f), new Vector3(20f, 48f, 38f), 0.8f);
            white.Box(new Vector3(265f, 100f, 142f), new Vector3(14f, 34f, 38f), 0.8f);
            Look("KitchenThings", root, white, false, Finish("RM_Enamel", new Color(0.86f, 0.86f, 0.82f), 0.7f));
            var steel = new MeshLab();
            foreach (float y in new[] { 52f, 70f }) steel.Box(new Vector3(243f, y, 166f), new Vector3(1.2f, 9f, 1.4f), 0.4f);
            steel.Box(new Vector3(262f, 48.8f, 142f), new Vector3(21f, 1.6f, 39f), 0.4f);
            Look("KitchenSteel", root, steel, false, Finish("RM_Steel", new Color(0.7f, 0.71f, 0.73f), 0.7f, 1f));
        }

        // ---------------- Dishes ----------------

        // "Pakhta", the blue tea set with white cotton that every Uzbek family knows. Across: once round; up: from the middle to the rim.
        private static Material China() => Textured("RM_Pakhta", Color.white, 0.88f, TextureLab.Paint("Pakhta", 1024, 256, (u, v) =>
        {
            Color blue = new Color(0.02f, 0.06f, 0.3f), white = new Color(0.95f, 0.95f, 0.93f), gold = new Color(0.8f, 0.58f, 0.22f);
            if (v > 0.965f || Mathf.Abs(v - 0.36f) < 0.008f) return gold;
            if (v < 0.36f) return white;
            float x = (Mathf.Repeat(u * 6f, 1f) - 0.5f) * 2f, y = (v - 0.66f) / 0.3f, r = Mathf.Sqrt(x * x + y * y);
            // A cotton boll: four round lobes with a gold outline, on a stalk.
            float boll = 9f;
            foreach (var (bx, by) in new[] { (-0.24f, 0.12f), (0.24f, 0.12f), (0f, 0.42f), (0f, -0.12f) }) boll = Mathf.Min(boll, Mathf.Sqrt((x - bx) * (x - bx) * 1.1f + (y - by) * (y - by)) - 0.27f);
            if (boll < 0f) return boll > -0.03f || Mathf.Abs(x) < 0.018f && y < 0.3f ? gold : white;
            if (boll < 0.05f) return blue;
            if (Mathf.Abs(x) < 0.03f && y < -0.3f && y > -0.75f) return gold;
            if (Mathf.Abs(Mathf.Abs(x) - 0.3f - y * 0.2f) < 0.1f * (1f - Mathf.Abs(y + 0.5f) * 3f)) return gold;
            return r > 1.12f && r < 1.18f ? gold : blue;
        }), null, 0f);

        private static Mesh Turned(string name, Vector2[] outline, int sides)
        {
            var lab = new MeshLab { UvSize = Enumerable.Range(1, outline.Length - 1).Sum(i => Vector2.Distance(outline[i], outline[i - 1])) };
            return lab.Lathe(outline, sides).Fill(MeshAsset(name));
        }

        // The pattern is on the inside of a plate and the outside of a cup, so their outlines run that way.
        private static Mesh PlateMesh()
        {
            var lab = new MeshLab();
            Vector2[] up = { new Vector2(0f, 0.45f), new Vector2(3.6f, 0.45f), new Vector2(4.6f, 0.75f), new Vector2(6.4f, 1.35f), new Vector2(6.9f, 1.6f) }, down = { new Vector2(6.9f, 1.6f), new Vector2(6.8f, 1.4f), new Vector2(4.4f, 0.4f), new Vector2(3.6f, 0f), new Vector2(0f, 0f) };
            // Seen from above: from the rim to the middle would turn the pattern round, so the texture runs backwards.
            lab.UvSize = Enumerable.Range(1, up.Length - 1).Sum(i => Vector2.Distance(up[i], up[i - 1]));
            int first = lab.Points.Count;
            lab.Lathe(up.Reverse().ToArray(), 36);
            for (int i = first; i < lab.Points.Count; i++) lab.Uvs[i] = new Vector2(lab.Uvs[i].x, 1f - lab.Uvs[i].y);
            first = lab.Points.Count;
            lab.Lathe(down.Reverse().ToArray(), 36);
            for (int i = first; i < lab.Points.Count; i++) lab.Uvs[i] = new Vector2(0.5f, 0.1f);
            return lab.Fill(MeshAsset("Plate"));
        }

        private static Mesh Cup(string name, Vector2[] outside, float thick, int sides)
        {
            var lab = new MeshLab { UvSize = Enumerable.Range(1, outside.Length - 1).Sum(i => Vector2.Distance(outside[i], outside[i - 1])) };
            lab.Lathe(outside, sides);
            int first = lab.Points.Count;
            Vector2[] inside = outside.Skip(2).Reverse().Select(p => new Vector2(Mathf.Max(0f, p.x - thick), p.y)).Append(new Vector2(0f, outside[2].y + thick)).ToArray();
            lab.Lathe(inside, sides);
            for (int i = first; i < lab.Points.Count; i++) lab.Uvs[i] = new Vector2(0.5f, 0.1f); // white inside
            return lab.Fill(MeshAsset(name));
        }

        private static Mesh PialaMesh() => Cup("Piala", new[] { new Vector2(0f, 0f), new Vector2(1.3f, 0f), new Vector2(1.35f, 0.5f), new Vector2(2f, 1.1f), new Vector2(2.7f, 2.2f), new Vector2(3f, 3.4f) }, 0.12f, 26);
        private static Mesh BowlMesh() => Cup("Bowl", new[] { new Vector2(0f, 0f), new Vector2(3.4f, 0f), new Vector2(3.5f, 0.8f), new Vector2(5.4f, 1.8f), new Vector2(6.8f, 3.6f), new Vector2(7.2f, 5.6f) }, 0.22f, 34);

        private static Mesh TeapotMesh()
        {
            Vector2[] body = { new Vector2(0f, 0f), new Vector2(2.6f, 0f), new Vector2(2.7f, 0.5f), new Vector2(4.3f, 2f), new Vector2(4.9f, 4.2f), new Vector2(4.3f, 6.5f), new Vector2(2.6f, 8f), new Vector2(2.2f, 8.4f) };
            var lab = new MeshLab { UvSize = Enumerable.Range(1, body.Length - 1).Sum(i => Vector2.Distance(body[i], body[i - 1])) };
            lab.Lathe(body, 32);
            int first = lab.Points.Count;
            lab.Lathe(new[] { new Vector2(2.5f, 8.3f), new Vector2(2.3f, 8.9f), new Vector2(1f, 9.5f), new Vector2(0.45f, 9.8f), new Vector2(0.75f, 10.4f), new Vector2(0f, 10.9f) }, 24);
            lab.Tube(new[] { new Vector3(4.2f, 3f, 0f), new Vector3(6.3f, 4.2f, 0f), new Vector3(7.2f, 6.4f, 0f), new Vector3(8.4f, 8f, 0f) }, new[] { 1.1f, 0.8f, 0.5f, 0.42f }, 14);
            lab.Tube(Enumerable.Range(0, 11).Select(i => { float a = Mathf.Lerp(-1.25f, 1.25f, i / 10f); return new Vector3(-3.9f - Mathf.Cos(a) * 3.2f, 4.6f + Mathf.Sin(a) * 2.7f, 0f); }).ToArray(), Enumerable.Repeat(0.42f, 11).ToArray(), 10);
            for (int i = first; i < lab.Points.Count; i++) lab.Uvs[i] = new Vector2(0.083f, 0.72f); // the plain blue between two bolls... and white where it shines
            return lab.Fill(MeshAsset("Teapot"));
        }

        private static GameObject AddDish(Transform root, string name, Mesh mesh, Material mat, Vector3 at, float turn, float size)
        {
            GameObject dish = AddPart(root, name, mesh, mat, at, Quaternion.Euler(0f, turn, 0f), size);
            var r = dish.GetComponent<Renderer>();
            r.renderingLayerMask = LitByKey | LitByRoom;
            r.shadowCastingMode = mat.renderQueue >= (int)RenderQueue.Transparent ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return dish;
        }

        // ---------------- Helpers ----------------

        // at: the middle of the picture on the wall; its forward looks into the wall.
        private static void HangPicture(Transform root, string name, Vector3 at, Quaternion into, Vector2 size, Material frame, string texture, System.Func<float, float, Color> paint)
        {
            Vector3 right = into * Vector3.right, front = into * Vector3.back;
            var print = new MeshLab();
            Vector3 c = at + front * 0.8f, r = right * size.x / 2f, u = Vector3.up * size.y / 2f;
            int a = print.Add(c - r - u, front, Vector2.zero), b = print.Add(c - r + u, front, Vector2.up), d = print.Add(c + r + u, front, Vector2.one), e = print.Add(c + r - u, front, Vector2.right);
            print.Triangle(a, b, d);
            print.Triangle(a, d, e);
            Look("Print_" + name, root, print, false, Textured("RM_" + texture, Color.white, 0.5f, TextureLab.Paint(texture, 384, 268, paint), null, 0f)).GetComponent<Renderer>().renderingLayerMask = LitByRoom;
            var wood = new MeshLab { UvSize = 30f };
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 side = new Vector3(Mathf.Abs(front.x) * 2f + Mathf.Abs(right.x) * 3f, size.y + 6f, Mathf.Abs(front.z) * 2f + Mathf.Abs(right.z) * 3f), across = new Vector3(Mathf.Abs(front.x) * 2f + Mathf.Abs(right.x) * size.x, 3f, Mathf.Abs(front.z) * 2f + Mathf.Abs(right.z) * size.x);
                Planks(wood, at + front + right * (s * (size.x / 2f + 1.5f)), side, 0.6f, Vector3.up);
                Planks(wood, at + front + Vector3.up * (s * (size.y / 2f + 1.5f)), across, 0.6f, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z)));
            }
            Look("Frame_" + name, root, wood, false, frame).GetComponent<Renderer>().renderingLayerMask = LitByRoom;
        }

        // A bevelled board. The grain runs along one of its sides, and every board has its own piece of the texture.
        private static void Planks(MeshLab lab, Vector3 centre, Vector3 size, float bevel, Vector3 grain)
        {
            lab.Place = Matrix4x4.identity;
            int first = lab.Points.Count;
            lab.Box(centre, size, bevel);
            var shift = new Vector2(TextureLab.Random(Mathf.RoundToInt(centre.x * 7f), Mathf.RoundToInt(centre.z * 7f), 1), TextureLab.Random(Mathf.RoundToInt(centre.y * 7f), Mathf.RoundToInt(centre.z * 5f), 2));
            for (int i = first; i < lab.Points.Count; i++)
            {
                Vector3 n = lab.Normals[i], p = lab.Points[i], m = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                Vector3 face = m.x >= m.y && m.x >= m.z ? Vector3.right : m.y >= m.z ? Vector3.up : Vector3.forward;
                Vector3 along = Mathf.Abs(Vector3.Dot(face, grain)) > 0.5f ? (face == Vector3.right ? Vector3.forward : Vector3.right) : grain, across = Vector3.Cross(face, along);
                lab.Uvs[i] = new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, across)) / lab.UvSize + shift;
            }
        }

        private static Material WoodMaterial(string name, Color color, float smoothness)
        {
            float Rings(float u, float v)
            {
                float wave = TextureLab.Rough(u, v, 2, 5, 44, 3), ring = Mathf.Repeat(v * 7f + wave * 3.2f, 1f);
                ring = ring < 0.88f ? Mathf.Pow(ring / 0.88f, 2.2f) : 1f - Mathf.SmoothStep(0f, 1f, (ring - 0.88f) / 0.12f); // no hard steps from one ring to the next
                return ring * 0.6f + TextureLab.Rough(u, v, 5, 120, 12, 3) * 0.5f;
            }
            // Seen from Momiq's height a board fills the screen: fine pores on top of the big rings, many times smaller.
            float Pores(float u, float v) => Mathf.Clamp01(TextureLab.Rough(u, v, 7, 110, 21, 3) * 0.75f + TextureLab.Step(0.6f, 0.74f, TextureLab.Rough(u, v, 18, 230, 33, 2)) * 0.45f);
            Material mat = Textured(name, color, smoothness, TextureLab.Paint("Wood", 1024, 1024, (u, v) =>
                Opaque(Color.Lerp(new Color(0.78f, 0.64f, 0.5f), new Color(0.36f, 0.24f, 0.17f), Mathf.Clamp01(Rings(u, v))))), TextureLab.Bumps("Wood_Bumps", 1024, 1024, 1.2f, (u, v) => 1f - Rings(u, v)), 0.5f);
            // Around 0.735 the picture below stays as it is (URP doubles it, in linear light).
            mat.SetTexture("_DetailAlbedoMap", TextureLab.Paint("WoodPores", 512, 512, (u, v) => { float g = Mathf.Lerp(0.86f, 0.5f, Pores(u, v)); return new Color(g, g, g, 1f); }));
            mat.SetTexture("_DetailNormalMap", TextureLab.Bumps("WoodPores_Bumps", 512, 512, 1.1f, (u, v) => 1f - Pores(u, v)));
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(7f, 9f));
            mat.SetFloat("_DetailAlbedoMapScale", 1f);
            mat.SetFloat("_DetailNormalMapScale", 0.5f);
            mat.EnableKeyword("_DETAIL_MULX2");
            return mat;
        }

        private static Material Textured(string name, Color color, float smoothness, Texture2D picture, Texture2D bumps, float bump)
        {
            Material mat = Finish(name, color, smoothness);
            mat.SetTexture("_BaseMap", picture);
            if (bumps == null) return mat;
            mat.SetTexture("_BumpMap", bumps);
            mat.SetFloat("_BumpScale", bump);
            mat.EnableKeyword("_NORMALMAP");
            return mat;
        }

        private static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);

        private static GameObject Look(string name, Transform root, MeshLab shape, bool shadows, Material mat)
        {
            var go = new GameObject(name) { layer = LayerIgnoreRaycast };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = shape.Fill(MeshAsset("Look_" + name));
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.renderingLayerMask = LitByKey | LitByRoom;
            return go;
        }

        private static void Hide(params string[] names)
        {
            foreach (string name in names) GameObject.Find(name).GetComponent<Renderer>().enabled = false;
        }
    }
}
