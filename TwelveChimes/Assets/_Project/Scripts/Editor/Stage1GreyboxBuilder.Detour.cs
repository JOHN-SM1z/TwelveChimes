using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 8, the room detour at 8 PM: a wall west of the tree with Grandma's glass cabinet against it, Laylo's tinsel
    /// from Branch_12 to the cabinet's counter (item 1), crystal glasses in the way (item 2), and books up to the first glass
    /// shelf, where the 1992 memory stands among the photo albums (item 3), the wall carpet, and a second tinsel back to Branch_16 (item 4). Called from Build in Stage1GreyboxBuilder.cs, before the
    /// NavMesh bake: the wall (Obstacle) keeps people off it, the cabinet (Climbable) is left out of the bake like the gifts.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const int DetourFromBranch = 12, DetourToBranch = 16;
        /// <summary>
        /// The detour is the only way up from Branch_12 to Branch_16: Branch_13-15 are left out (John's decision, Dec 23, 2026).
        /// To bring them back, set this to false and rebuild.
        /// </summary>
        public static readonly bool DetourIsTheOnlyWay = true;
        private static bool LeftOutForDetour(int branch) => DetourIsTheOnlyWay && branch > DetourFromBranch && branch < DetourToBranch;
        // Where the tinsel is tied on, along Branch_12 from the trunk: before its needles.
        private const float DetourTieDistance = 5f;
        private const int DetourCheckpointOrder = 3;         // the last checkpoint before the detour (Branch_09)
        private const float DetourCheckpointDistance = 4f;   // from the trunk, along Branch_16
        // The tinsel's direction, in degrees from +X toward +Z like the branches. At this angle Momiq stays clear of
        // Branch_12's needles and of the 1986 memory branch above, also in the middle of a jump.
        private const float DetourStrandAngle = 187f;
        // The wall's east face, and how far it runs. Laylo's loop passes x = -45 and runs along z = 55, so both stay clear.
        private const float DetourWallX = -87f, DetourWallMinZ = -110f, DetourWallMaxZ = 30f;
        // The cabinet (a stenka, 2.2 m tall, 45 cm deep, 1.5 m wide) stands against the wall.
        private const float CabinetFrontX = -60f, CabinetMinZ = -50f, CabinetMaxZ = 40f, CabinetTop = 132f;
        private const float CounterTop = 44f;        // the closed lower cupboards; the tinsel ends on their top
        private const float GlassDepth = 20f;        // the glass part above is shallower, so a 7 u counter ledge stays in front
        private const float TopCupboardBottom = 106f;
        private static readonly float[] GlassShelfTops = { 52f, 70f, 88f };
        private const float ShelfThickness = 1f, CabinetSideThickness = 2f;

        private static GameObject BuildDetour(Transform room, Transform tree, (Vector3 dir, float y, float length) from,
            (Vector3 dir, float y, float length) back,
            Transform trunk, MomiqController momiq, Dictionary<string, Material> mats)
        {
            var tuning = LoadOrCreate<DetourTuning>(SettingsDir + "/DetourTuning.asset");
            Material wood = Mat("GB_Cabinet", new Color(0.36f, 0.20f, 0.12f));
            Material tinsel = Mat("GB_Tinsel", new Color(0.82f, 0.84f, 0.88f));

            var root = new GameObject("Detour").transform;
            root.SetParent(room, false);

            // ---- The wall behind the cabinet ----
            DetourBox("WestWall", root, DetourWallX - WallThickness, DetourWallX, 0f, WallHeight, DetourWallMinZ, DetourWallMaxZ,
                LayerObstacle, mats["Wall"]);

            // ---- Grandma's glass cabinet: closed cupboards below, glass shelves, closed cupboards on top ----
            var cabinet = new GameObject("GlassCabinet").transform;
            cabinet.SetParent(root, false);
            float glassFrontX = DetourWallX + GlassDepth;
            DetourBox("Cabinet_Counter", cabinet, DetourWallX, CabinetFrontX, 0f, CounterTop, CabinetMinZ, CabinetMaxZ, LayerClimbable, wood);
            DetourBox("Cabinet_TopCupboard", cabinet, DetourWallX, glassFrontX, TopCupboardBottom, CabinetTop, CabinetMinZ, CabinetMaxZ,
                LayerClimbable, wood);
            DetourBox("Cabinet_Side_S", cabinet, DetourWallX, glassFrontX, CounterTop, TopCupboardBottom,
                CabinetMinZ, CabinetMinZ + CabinetSideThickness, LayerClimbable, wood);
            DetourBox("Cabinet_Side_N", cabinet, DetourWallX, glassFrontX, CounterTop, TopCupboardBottom,
                CabinetMaxZ - CabinetSideThickness, CabinetMaxZ, LayerClimbable, wood);
            for (int i = 0; i < GlassShelfTops.Length; i++)
                DetourBox($"Cabinet_Shelf_{i + 1}", cabinet, DetourWallX, glassFrontX, GlassShelfTops[i] - ShelfThickness, GlassShelfTops[i],
                    CabinetMinZ + CabinetSideThickness, CabinetMaxZ - CabinetSideThickness, LayerClimbable, mats["Glass"]);

            // ---- Laylo's tinsel, from Branch_12 to the counter ----
            float r = tuning.strandRadius;
            // The strand's top meets the branch's top where it is tied on, and the counter's top at the other end.
            Vector3 tie = BranchTop(from, DetourTieDistance) + Vector3.down * r;
            float rad = DetourStrandAngle * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            Vector3 end = tie + heading * ((CabinetFrontX - tie.x) / heading.x) + heading * r; // one radius onto the counter
            end.y = CounterTop - r;
            Transform strandRoot = BuildStrand("Tinsel_ToCabinet", root, tree.Find($"Branch_{DetourFromBranch:00}"), tie, cabinet, end, tuning, momiq, tinsel);

            BuildCrystalGlasses(cabinet, tuning, momiq);
            BuildBooks(cabinet);

            // ---- The wall carpet, and a second tinsel back to the tree ----
            Transform carpet = BuildCarpet(root, cabinet, tuning, momiq, wood);
            Vector3 backTie = BranchTop(back, DetourTieDistance) + Vector3.down * r;
            var shelfEdge = new Vector3(EndShelfFrontX - r, EndShelfTops[1] - r, (EndShelfMinZ + CabinetMinZ) / 2f);
            Transform backRoot = BuildStrand("Tinsel_ToTree", root, tree.Find($"Branch_{DetourToBranch:00}"), backTie, cabinet, shelfEdge, tuning, momiq, tinsel);

            // ---- Falling off it, or down the tree through the gap: back to the last checkpoint ----
            var fall = root.gameObject.AddComponent<DetourFall>();
            SetRef(fall, "tuning", tuning);
            SetRefs(fall, "parts", new Object[] { strandRoot, cabinet, carpet, backRoot });
            SetRef(fall, "trunk", trunk);
            SetRef(fall, "momiq", momiq);
            if (!DetourIsTheOnlyWay) return root.gameObject;
            SetFloat(fall, "gapHeight", BranchTop(back, DetourTieDistance).y - tuning.fallReturnDrop);

            // ---- Where the branches stop: a message about the tinsel ----
            var hint = root.gameObject.AddComponent<BranchesEndHint>();
            SetRef(hint, "tuning", tuning);
            SetRefs(hint, "lastBranches", new Object[] { tree.Find($"Branch_{DetourFromBranch:00}"), tree.Find("MemoryBranch_1986") });
            SetRef(hint, "wayOn", strandRoot);
            SetRef(hint, "momiq", momiq);
            return root.gameObject;
        }

        // The whole detour is behind him: he never has to do it twice. It shares its Order with the checkpoint before (Part Way),
        // so the later ones keep their numbers. The second tinsel ends inside its box.
        private static void BuildDetourCheckpoint(Transform parent, (Vector3 dir, float y, float length) back)
        {
            if (!DetourIsTheOnlyWay) return;
            Checkpoint cp = MakeCheckpoint($"CP{DetourCheckpointOrder}b_Branch{DetourToBranch}", parent, BranchTop(back, DetourCheckpointDistance), DetourCheckpointOrder);
            SetInt(cp, "partWay", 1);
        }

        // Laylo ducks under both strands. After BuildDetour, because it needs them.
        private static void AddDucking(GameObject kid, KidTuning kidTuning)
        {
            var duck = kid.AddComponent<DuckUnderTinsel>();
            SetRef(duck, "tuning", kidTuning);
            SetRef(duck, "body", kid.transform.Find("Body"));
            SetRef(duck, "head", kid.transform.Find("Head"));
            var so = new SerializedObject(duck);
            var arr = so.FindProperty("strands");
            var strands = Object.FindObjectsByType<TinselStrand>(FindObjectsSortMode.None);
            arr.arraySize = strands.Length;
            for (int k = 0; k < strands.Length; k++) arr.GetArrayElementAtIndex(k).objectReferenceValue = strands[k];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // The end tied to a branch (from) rides the branch's bend; the other end is fixed to the cabinet.
        private static Transform BuildStrand(string name, Transform root, Transform branch, Vector3 from, Transform cabinet, Vector3 to,
            DetourTuning tuning, MomiqController momiq, Material tinsel)
        {
            var startAnchor = new GameObject("TinselTie").transform;
            startAnchor.SetParent(branch, false);
            startAnchor.position = from;
            var endAnchor = new GameObject("TinselEnd").transform;
            endAnchor.SetParent(cabinet, false);
            endAnchor.position = to;

            var strandRoot = new GameObject(name).transform;
            strandRoot.SetParent(root, false);
            int count = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(from, to) / tuning.segmentLength));
            var pieces = new Object[count];
            for (int i = 0; i < count; i++)
            {
                GameObject piece = Prim(PrimitiveType.Capsule, $"Tinsel_{i:00}", strandRoot, from, Quaternion.identity, Vector3.one,
                    LayerClimbable, tinsel);
                // Moved every frame while Momiq is on it: a moving collider should have a kinematic body.
                var body = piece.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                pieces[i] = piece.GetComponent<CapsuleCollider>();
            }
            var strand = strandRoot.gameObject.AddComponent<TinselStrand>();
            SetRef(strand, "tuning", tuning);
            SetRef(strand, "startAnchor", startAnchor);
            SetRef(strand, "endAnchor", endAnchor);
            SetRefs(strand, "pieces", pieces);
            SetRef(strand, "momiq", momiq);
            strand.PlaceAtRest();
            return strandRoot;
        }

        // ---------------- The wall carpet ----------------

        // Two open shelves on the cabinet's south side. The low one is level with the top book; the high one can only be
        // reached over the carpet, and the tinsel back to the tree starts at its front edge.
        private const float EndShelfMinZ = -57f, EndShelfFrontX = -61f;
        private static readonly float[] EndShelfTops = { 52f, 63.2f };
        // The carpet hangs beside them. Four thick woven rows are the way: three up toward its far side (2.8 u higher each
        // time, like the branches), the last one all the way back above them to the high shelf.
        private const float CarpetMinZ = -106f, CarpetBottom = 38f, CarpetTopY = 96f, CarpetThickness = 0.3f;
        private const float RowRadius = 0.5f, RowOut = 0.65f; // RowOut: from the wall to the row's middle, so he fits in front of it
        private static readonly (float nearZ, float farZ, float top)[] CarpetRows =
            { (-57.6f, -70f, 54.8f), (-72f, -84f, 57.6f), (-86f, -94f, 60.4f), (-57f, -84f, 63.2f) };

        private static Transform BuildCarpet(Transform root, Transform cabinet, DetourTuning tuning, MomiqController momiq, Material wood)
        {
            for (int i = 0; i < EndShelfTops.Length; i++)
                DetourBox(i == 0 ? "Cabinet_EndShelf_Low" : "Cabinet_EndShelf_High", cabinet, DetourWallX, EndShelfFrontX,
                    EndShelfTops[i] - ShelfThickness, EndShelfTops[i], EndShelfMinZ, CabinetMinZ, LayerClimbable, wood);

            var carpet = new GameObject("WallCarpet").transform;
            carpet.SetParent(root, false);
            Material red = Mat("GB_Carpet", new Color(0.45f, 0.06f, 0.08f)), white = Mat("GB_CarpetRow", new Color(0.90f, 0.84f, 0.74f));
            GameObject cloth = Flat("Cloth", CarpetMinZ, EndShelfMinZ - 0.4f, CarpetBottom, CarpetTopY, CarpetThickness, red);
            // A white border and three diamonds, so it reads as a carpet. Looks only.
            float nearZ = EndShelfMinZ - 0.4f;
            Flat("Border_Top", CarpetMinZ + 2f, nearZ - 2f, CarpetTopY - 3f, CarpetTopY - 2f, CarpetThickness + 0.05f, white);
            Flat("Border_Bottom", CarpetMinZ + 2f, nearZ - 2f, CarpetBottom + 2f, CarpetBottom + 3f, CarpetThickness + 0.05f, white);
            for (int i = 0; i < 3; i++)
            {
                float z = Mathf.Lerp(CarpetMinZ, nearZ, (i + 0.5f) / 3f);
                GameObject diamond = Flat($"Diamond_{i}", z - 4f, z + 4f, 74f, 82f, CarpetThickness + 0.05f, white);
                diamond.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            }

            for (int i = 0; i < CarpetRows.Length; i++)
            {
                var (rowNear, rowFar, top) = CarpetRows[i];
                Prim(PrimitiveType.Capsule, $"Carpet_Row_{i + 1}", carpet, new Vector3(DetourWallX + RowOut, top - RowRadius, (rowNear + rowFar) / 2f),
                    Quaternion.Euler(90f, 0f, 0f), new Vector3(RowRadius * 2f, (rowNear - rowFar) / 2f, RowRadius * 2f), LayerClimbable, white);
            }

            var camouflage = carpet.gameObject.AddComponent<WallCarpet>();
            SetRef(camouflage, "tuning", tuning);
            SetRef(camouflage, "cloth", cloth.GetComponent<Renderer>());
            SetRef(camouflage, "momiq", momiq);
            return carpet;

            GameObject Flat(string name, float z0, float z1, float y0, float y1, float thick, Material mat)
            {
                GameObject part = DetourBox(name, carpet, DetourWallX, DetourWallX + thick, y0, y1, z0, z1, LayerIgnoreRaycast, mat);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                return part;
            }
        }

        // ---------------- Crystal glasses ----------------

        // Small stemmed glasses, 9 cm tall. They stand in rows across the whole counter, south of where the tinsel ends
        // (z = -10): the way on. Every second row is shifted by half a gap, so nobody runs straight through.
        // Between two glasses 2.4 u are free, and Momiq is 0.8 u wide. Four more stand on the first shelf, before the memory.
        // Not closer to the books (z = -33.5): they hide the back of the counter from Grandma, and a ring there would cost nothing.
        private static readonly float[] GlassRowsZ = { -16f, -21f, -26f };
        private const float GlassSpacing = 5f, GlassFirstX = -62f, GlassLastX = -85.5f;
        private static readonly Vector2[] ShelfGlasses =
            { new Vector2(-69.5f, -30f), new Vector2(-74.5f, -30f), new Vector2(-72f, -25f), new Vector2(-77f, -25f) }; // x, z
        private const float GlassFootRadius = 1.3f, GlassHeight = 5.4f;

        private static void BuildCrystalGlasses(Transform cabinet, DetourTuning tuning, MomiqController momiq)
        {
            Material crystal = Crystal("GB_Crystal", new Color(0.80f, 0.92f, 1f, 0.45f));
            Mesh mesh = GlassMesh();
            var root = new GameObject("CrystalGlasses").transform;
            root.SetParent(cabinet, false);

            var voice = new GameObject("CrystalVoice").AddComponent<AudioSource>();
            voice.transform.SetParent(root, false);
            voice.playOnAwake = false;
            voice.spatialBlend = 0.3f; // like the candy's crash: heard everywhere

            int number = 0;
            for (int row = 0; row < GlassRowsZ.Length; row++)
                for (float x = GlassFirstX - (row % 2) * GlassSpacing / 2f; x >= GlassLastX; x -= GlassSpacing)
                    Stand(new Vector3(x, CounterTop, GlassRowsZ[row]));
            foreach (Vector2 spot in ShelfGlasses) Stand(new Vector3(spot.x, GlassShelfTops[0], spot.y));

            void Stand(Vector3 place)
            {
                // Not Climbable or Obstacle: he can't grab it, and people see him through it.
                var glass = new GameObject($"Crystal_{number++:00}") { layer = LayerIgnoreRaycast };
                glass.transform.SetParent(root, false);
                glass.transform.position = place;
                // The capsule starts one radius below the foot, so it is as wide as the foot from the bottom up.
                var solid = glass.AddComponent<CapsuleCollider>();
                solid.radius = GlassFootRadius;
                solid.height = GlassHeight + GlassFootRadius;
                solid.center = Vector3.up * (GlassHeight - GlassFootRadius) / 2f;

                var body = new GameObject("Body") { layer = LayerIgnoreRaycast };
                body.transform.SetParent(glass.transform, false);
                body.AddComponent<MeshFilter>().sharedMesh = mesh;
                var look = body.AddComponent<MeshRenderer>();
                look.sharedMaterial = crystal;
                look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var ring = glass.AddComponent<CrystalGlass>();
                SetRef(ring, "tuning", tuning);
                SetRef(ring, "body", body.transform);
                SetRef(ring, "voice", voice);
                SetRef(ring, "momiq", momiq);
            }
        }

        // ---------------- Books and photo albums ----------------

        // Big books lie on the ledge in front of the shelves like a flight of stairs, up to the first shelf: 8 u in five steps
        // of 1.6 u (he jumps 2.2 u). The top one is long enough to walk from it onto the shelf.
        private const int BookSteps = 5;
        private const float BookFirstZ = -33.5f, BookStepDepth = 2.6f, BookFrontX = -60.4f, BookBackX = -66.6f;
        // Photo albums stand along the back of the shelf, with a gap where the 1992 memory stands. It is level with the end
        // of the tinsel, so its glow is the first thing he sees up there.
        private const float AlbumBackX = -86.5f, AlbumDepth = 8f, AlbumStep = 4.6f, AlbumFirstZ = -46f, AlbumLastZ = 36f;
        private const float AlbumGapZ = -10f, AlbumGap = 7f;

        private static void BuildBooks(Transform cabinet)
        {
            Material[] covers =
            {
                Mat("GB_BookRed", new Color(0.50f, 0.13f, 0.12f)), Mat("GB_BookGreen", new Color(0.14f, 0.32f, 0.22f)),
                Mat("GB_BookBlue", new Color(0.15f, 0.22f, 0.42f)),
            };
            float step = (GlassShelfTops[0] - CounterTop) / BookSteps;
            for (int i = 0; i < BookSteps; i++)
                DetourBox($"Book_{i + 1}", cabinet, BookBackX, BookFrontX, CounterTop + i * step, CounterTop + (i + 1) * step,
                    CabinetMinZ, BookFirstZ - i * BookStepDepth, LayerClimbable, covers[i % covers.Length]);

            int n = 0;
            for (float z = AlbumFirstZ; z + AlbumStep <= AlbumLastZ; z += AlbumStep)
            {
                if (z + AlbumStep > AlbumGapZ - AlbumGap / 2f && z < AlbumGapZ + AlbumGap / 2f) continue;
                float height = 11f + n * 7 % 4; // 11 to 14 u: 18-23 cm, not all the same
                DetourBox($"Album_{n:00}", cabinet, AlbumBackX, AlbumBackX + AlbumDepth, GlassShelfTops[0], GlassShelfTops[0] + height,
                    z + 0.1f, z + AlbumStep - 0.1f, LayerClimbable, covers[n * 2 % covers.Length]);
                n++;
            }
        }

        /// <summary>Where the 1992 memory stands: on the first glass shelf, in the gap between the albums.</summary>
        private static Vector3 AlbumMemorySpot => new Vector3(AlbumBackX + AlbumDepth - 2f, GlassShelfTops[0], AlbumGapZ);

        // Turned on a lathe: the outline (radius, height) from the foot up the outside, over the rim and down inside.
        private static Mesh GlassMesh()
        {
            const int sides = 16;
            Vector2[] outline =
            {
                new Vector2(0f, 0f), new Vector2(GlassFootRadius, 0f), new Vector2(GlassFootRadius, 0.12f), new Vector2(0.25f, 0.4f),
                new Vector2(0.2f, 2.1f), new Vector2(0.85f, 2.7f), new Vector2(1.2f, 3.7f), new Vector2(1.1f, GlassHeight),
                new Vector2(1f, GlassHeight), new Vector2(1.08f, 3.7f), new Vector2(0.75f, 2.85f), new Vector2(0f, 2.6f),
            };
            var corners = new List<Vector3>();
            for (int s = 0; s < sides; s++)
                for (int i = 0; i + 1 < outline.Length; i++)
                {
                    Vector3 a = At(i, s), b = At(i + 1, s), c = At(i + 1, s + 1), d = At(i, s + 1);
                    corners.AddRange(new[] { a, b, c, a, c, d }); // its own corners per facet: cut crystal
                }
            var order = new int[corners.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Mesh mesh = MeshAsset("CrystalGlass");
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetTriangles(order, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;

            Vector3 At(int i, int side)
            {
                float angle = side * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(angle) * outline[i].x, outline[i].y, Mathf.Sin(angle) * outline[i].x);
            }
        }

        // See-through and shiny. The settings are the ones URP's own Inspector writes for Surface Type = Transparent.
        private static Material Crystal(string name, Color color)
        {
            Material mat = Mat(name, color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Smoothness", 0.95f);
            // Clear glass still shines: its highlights and reflections stay at full strength however thin the colour is.
            mat.SetFloat("_BlendModePreserveSpecular", 1f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        // A box between two corners (world units), parented under the given transform.
        private static GameObject DetourBox(string name, Transform parent, float x0, float x1, float y0, float y1, float z0, float z1,
            int layer, Material mat) =>
            Prim(PrimitiveType.Cube, name, parent, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), Quaternion.identity,
                new Vector3(x1 - x0, y1 - y0, z1 - z0), layer, mat);
    }
}
