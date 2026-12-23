using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// A straight line Momiq can hang from: the spine of a branch (CapsuleCollider) or the
    /// top edge of a box (BoxCollider, e.g. a gift). Stored in the collider's local space,
    /// so a branch that bends or a bauble that swings carries Momiq with it.
    /// </summary>
    public class GrabHold
    {
        private const float StandLift = 0.02f; // tiny gap so the CharacterController starts above, not inside, the surface
        private const int WallLayers = 1 << 11; // Obstacle: walls, the trunk
        private const float BodyRadius = 0.35f, BodyHeight = 1.8f; // a little slimmer than he is, so touching a wall is fine

        public Collider Collider { get; private set; }
        /// <summary>Set when the hold swings (a bauble): input pumps it instead of shimmying.</summary>
        public ISwingHold Swing { get; private set; }

        /// <summary>Thickness of a round hold (a branch, a cap), from its middle to its surface. 0 for the edge of a box.</summary>
        public float Radius { get; private set; }

        private Vector3 localA, localB, localOutward;
        private float sideOffset;  // centre-to-hold distance sideways while hanging
        private float topLift;     // hold point → standing feet, vertical part
        private float climbInset;  // hold point → standing feet, inward part

        public bool IsValid => Collider != null && Collider.enabled && Collider.gameObject.activeInHierarchy;

        private Transform T => Collider.transform;
        public Vector3 A => T.TransformPoint(localA);
        public Vector3 B => T.TransformPoint(localB);
        public float Length => Vector3.Distance(A, B);
        public Vector3 Direction => (B - A).normalized;

        public Vector3 Outward
        {
            get
            {
                Vector3 o = Vector3.ProjectOnPlane(T.TransformDirection(localOutward), Vector3.up);
                return o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.forward;
            }
        }

        public Vector3 PointAt(float t) => Vector3.Lerp(A, B, Mathf.Clamp01(t));

        public float ClosestT(Vector3 worldPoint)
        {
            Vector3 a = A, ab = B - a;
            float lenSq = ab.sqrMagnitude;
            return lenSq < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(worldPoint - a, ab) / lenSq);
        }

        public Vector3 HangFeetPosition(float t, MomiqTuning tuning) =>
            PointAt(t) + Outward * sideOffset - Vector3.up * tuning.hangDrop;

        public Vector3 StandFeetPosition(float t) =>
            PointAt(t) + Vector3.up * topLift - Outward * climbInset;

        /// <summary>
        /// A single point to hang from (no shimmying), <paramref name="sideOffset"/> out toward
        /// <paramref name="worldOutward"/>. For objects with their own hold rules (IHoldProvider).
        /// </summary>
        public static GrabHold FromPoint(Collider col, Vector3 worldPoint, Vector3 worldOutward, float sideOffset, float radius, ISwingHold swing)
        {
            Transform tr = col.transform;
            Vector3 local = tr.InverseTransformPoint(worldPoint);
            return new GrabHold
            {
                Collider = col,
                Swing = swing,
                Radius = radius,
                localA = local,
                localB = local,
                localOutward = tr.InverseTransformDirection(Vector3.ProjectOnPlane(worldOutward, Vector3.up).normalized),
                sideOffset = sideOffset,
                topLift = StandLift,
                climbInset = 0f
            };
        }

        /// <summary>Builds a hold from whatever the grab check hit. Returns false for shapes Momiq can't hang from.</summary>
        public static bool TryCreate(Collider col, Vector3 hitPoint, Vector3 momiqCenter, MomiqTuning tuning, out GrabHold hold)
        {
            hold = null;
            var provider = col.GetComponentInParent<IHoldProvider>();
            if (provider != null) return provider.TryCreateHold(col, momiqCenter, tuning, out hold);
            switch (col)
            {
                case CapsuleCollider cap: return TryCreateFromCapsule(cap, momiqCenter, tuning, out hold);
                case BoxCollider box: return TryCreateFromBox(box, hitPoint, tuning, out hold);
                default: return false; // branches, boxes, and IHoldProvider objects only
            }
        }

        private static bool TryCreateFromCapsule(CapsuleCollider cap, Vector3 momiqCenter, MomiqTuning tuning, out GrabHold hold)
        {
            hold = null;
            Transform tr = cap.transform;
            Vector3 s = tr.lossyScale;
            Vector3 localAxis = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
            float axisScale = Mathf.Abs(cap.direction == 0 ? s.x : cap.direction == 1 ? s.y : s.z);
            float radiusScale = cap.direction == 0 ? Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))
                              : cap.direction == 1 ? Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z))
                              : Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
            float worldRadius = cap.radius * radiusScale;

            Vector3 center = tr.TransformPoint(cap.center);
            Vector3 axis = tr.TransformDirection(localAxis).normalized;

            // Hanging from the trunk would let Momiq "shimmy" straight up it.
            if (Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > tuning.maxGrabbableSlope) return false;

            float half = cap.height * axisScale * 0.5f - worldRadius - tuning.holdEndMargin;
            if (half <= 0.05f) return false;

            Vector3 a = center - axis * half;
            Vector3 b = center + axis * half;

            // Hang on the side of the branch Momiq is on.
            Vector3 closest = Vector3.Lerp(a, b, Mathf.Clamp01(Vector3.Dot(momiqCenter - a, b - a) / (b - a).sqrMagnitude));
            Vector3 outward = Vector3.ProjectOnPlane(momiqCenter - closest, axis);
            outward = Vector3.ProjectOnPlane(outward, Vector3.up);
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.Cross(axis, Vector3.up);
            outward.Normalize();
            // A row of the wall carpet is so close to the wall that behind it he would hang inside the wall, where
            // nobody sees him. Then he takes the other side. (Beside the trunk both sides are the same: nothing changes.)
            float sideOffset = worldRadius + tuning.hangSideGap;
            if (InWall(closest + outward * sideOffset, tuning) && !InWall(closest - outward * sideOffset, tuning)) outward = -outward;

            hold = new GrabHold
            {
                Collider = cap,
                Radius = worldRadius,
                localA = tr.InverseTransformPoint(a),
                localB = tr.InverseTransformPoint(b),
                localOutward = tr.InverseTransformDirection(outward),
                sideOffset = sideOffset,
                topLift = worldRadius + StandLift,
                climbInset = 0f
            };
            return true;
        }

        // Would his body be in a wall if he hung with his hands level with this point, right below it?
        private static bool InWall(Vector3 besideHold, MomiqTuning tuning)
        {
            Vector3 feet = besideHold - Vector3.up * tuning.hangDrop;
            return Physics.CheckCapsule(feet + Vector3.up * BodyRadius, feet + Vector3.up * (BodyHeight - BodyRadius), BodyRadius,
                WallLayers, QueryTriggerInteraction.Ignore);
        }

        private static bool TryCreateFromBox(BoxCollider box, Vector3 hitPoint, MomiqTuning tuning, out GrabHold hold)
        {
            hold = null;
            Transform tr = box.transform;
            if (Vector3.Dot(tr.up, Vector3.up) < 0.9f) return false; // only upright boxes have a clear "top edge"

            Vector3 c = box.center, e = box.size * 0.5f;
            float top = c.y + e.y;
            // Four top edges: (start, end, outward normal) in local space.
            var edges = new (Vector3 a, Vector3 b, Vector3 n)[]
            {
                (new Vector3(c.x - e.x, top, c.z + e.z), new Vector3(c.x + e.x, top, c.z + e.z), Vector3.forward),
                (new Vector3(c.x - e.x, top, c.z - e.z), new Vector3(c.x + e.x, top, c.z - e.z), Vector3.back),
                (new Vector3(c.x + e.x, top, c.z - e.z), new Vector3(c.x + e.x, top, c.z + e.z), Vector3.right),
                (new Vector3(c.x - e.x, top, c.z - e.z), new Vector3(c.x - e.x, top, c.z + e.z), Vector3.left),
            };

            float best = float.MaxValue;
            int bestIndex = -1;
            for (int i = 0; i < edges.Length; i++)
            {
                Vector3 wa = tr.TransformPoint(edges[i].a), wb = tr.TransformPoint(edges[i].b);
                Vector3 ab = wb - wa;
                float t = Mathf.Clamp01(Vector3.Dot(hitPoint - wa, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = (hitPoint - (wa + ab * t)).sqrMagnitude;
                if (d < best) { best = d; bestIndex = i; }
            }

            Vector3 worldA = tr.TransformPoint(edges[bestIndex].a);
            Vector3 worldB = tr.TransformPoint(edges[bestIndex].b);
            Vector3 dir = worldB - worldA;
            float length = dir.magnitude - 2f * tuning.holdEndMargin;
            if (length <= 0.1f) return false;
            dir.Normalize();
            worldA += dir * tuning.holdEndMargin;
            worldB -= dir * tuning.holdEndMargin;

            hold = new GrabHold
            {
                Collider = box,
                localA = tr.InverseTransformPoint(worldA),
                localB = tr.InverseTransformPoint(worldB),
                localOutward = edges[bestIndex].n,
                sideOffset = tuning.ledgeSideOffset,
                topLift = StandLift,
                climbInset = tuning.ledgeClimbInset
            };
            return true;
        }
    }
}
