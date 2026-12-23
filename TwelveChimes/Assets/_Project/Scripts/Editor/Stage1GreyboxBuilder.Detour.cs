using System.Collections.Generic;
using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 8, the room detour at 8 PM (item 1): a wall west of the tree with Grandma's glass cabinet against it, and
    /// Laylo's tinsel from Branch_12 to the cabinet's counter. Called from Build in Stage1GreyboxBuilder.cs, before the
    /// NavMesh bake: the wall (Obstacle) keeps people off it, the cabinet (Climbable) is left out of the bake like the gifts.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const int DetourFromBranch = 12;
        // Where the tinsel is tied on, along Branch_12 from the trunk: before its needles.
        private const float DetourTieDistance = 5f;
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
            Transform branch = tree.Find($"Branch_{DetourFromBranch:00}");
            float r = tuning.strandRadius;
            // The strand's top meets the branch's top where it is tied on, and the counter's top at the other end.
            Vector3 tie = BranchTop(from, DetourTieDistance) + Vector3.down * r;
            float rad = DetourStrandAngle * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            Vector3 end = tie + heading * ((CabinetFrontX - tie.x) / heading.x) + heading * r; // one radius onto the counter
            end.y = CounterTop - r;

            var startAnchor = new GameObject("TinselTie").transform;
            startAnchor.SetParent(branch, false);
            startAnchor.position = tie; // a child of the branch: the tied end rides the branch's bend
            var endAnchor = new GameObject("TinselEnd").transform;
            endAnchor.SetParent(cabinet, false);
            endAnchor.position = end;

            var strandRoot = new GameObject("Tinsel_ToCabinet").transform;
            strandRoot.SetParent(root, false);
            int count = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(tie, end) / tuning.segmentLength));
            var pieces = new Object[count];
            for (int i = 0; i < count; i++)
            {
                GameObject piece = Prim(PrimitiveType.Capsule, $"Tinsel_{i:00}", strandRoot, tie, Quaternion.identity, Vector3.one,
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

            // ---- Falling off it, away from the tree: back to the last checkpoint ----
            var fall = root.gameObject.AddComponent<DetourFall>();
            SetRef(fall, "tuning", tuning);
            SetRefs(fall, "parts", new Object[] { strandRoot, cabinet });
            SetRef(fall, "trunk", trunk);
            SetRef(fall, "momiq", momiq);
            return root.gameObject;
        }

        // A box between two corners (world units), parented under the given transform.
        private static GameObject DetourBox(string name, Transform parent, float x0, float x1, float y0, float y1, float z0, float z1,
            int layer, Material mat) =>
            Prim(PrimitiveType.Cube, name, parent, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), Quaternion.identity,
                new Vector3(x1 - x0, y1 - y0, z1 - z0), layer, mat);
    }
}
