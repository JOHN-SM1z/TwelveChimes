using System.Collections.Generic;
using System.Linq;
using System.Text;
using TwelveChimes.Player;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Level-design check for the open scene: from the top of each branch, can Momiq jump and
    /// grab the next branch up? Uses the game's own grab rules (MomiqController.FindGrab) on
    /// the real colliders, at every point along the branch (lowered by how far the branch bends
    /// with him standing there, and skipping spots in needle tips), every facing and every height of a jump. Prints, per branch, how long the stretch is from which the next one is reachable.
    /// Menu: Tools > Twelve Chimes > Check Branch Reach.
    /// </summary>
    public static class BranchReachChecker
    {
        private const string TuningPath = "Assets/_Project/Settings/MomiqTuning.asset";
        private const float SampleStep = 0.25f;       // along the branch (u)
        private const float HeightStep = 0.1f;        // up the jump arc (u)
        private const int Facings = 24;               // directions tried at each point
        private const float MinReachableStretch = 1f; // shorter than this = too fiddly for players
        private const float StandClearance = 0.05f;

        [MenuItem("Tools/Twelve Chimes/Check Branch Reach")]
        private static void RunFromMenu()
        {
            string report = Run();
            Debug.Log(report);
            EditorUtility.DisplayDialog("Branch reach", report.Length > 1500 ? report.Substring(0, 1500) + "\n…(full report in Console)" : report, "OK");
        }

        /// <summary>
        /// For command-line / CI runs: rebuilds Stage 1, checks it, quits with code 1 on failure.
        /// Unity -batchmode -projectPath ... -executeMethod TwelveChimes.EditorTools.BranchReachChecker.BatchBuildAndCheck
        /// </summary>
        public static void BatchBuildAndCheck()
        {
            Debug.Log(Stage1GreyboxBuilder.Build(true));
            string report = Run();
            Debug.Log("BRANCH REACH REPORT\n" + report);
            EditorApplication.Exit(report.StartsWith("All ") ? 0 : 1);
        }

        /// <summary>Checks every branch pair in the open scene and returns a readable report.</summary>
        public static string Run()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<MomiqTuning>(TuningPath);
            if (tuning == null) return "Missing " + TuningPath;
            Physics.SyncTransforms();

            List<CapsuleCollider> branches = Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None)
                .Where(c => c.CompareTag("Branch"))
                .OrderBy(c => c.bounds.center.y)
                .ToList();
            if (branches.Count < 2) return "Fewer than 2 objects tagged Branch in the open scene.";

            float jumpHeight = tuning.jumpHeight;
            needles = Object.FindObjectsByType<TwelveChimes.World.NeedleTip>(FindObjectsSortMode.None);
            var sb = new StringBuilder();
            int bad = 0;
            for (int i = 0; i < branches.Count - 1; i++)
            {
                float stretch = ReachableStretch(branches[i], branches[i + 1], tuning, jumpHeight, out float from, out float to);
                bool ok = stretch >= MinReachableStretch;
                if (!ok) bad++;
                sb.AppendLine(ok
                    ? $"OK   {branches[i].name} -> {branches[i + 1].name}: reachable along {stretch:0.0} u ({from:0.0}–{to:0.0} u from the trunk end)"
                    : $"FAIL {branches[i].name} -> {branches[i + 1].name}: reachable along only {stretch:0.0} u (need {MinReachableStretch} u)");
            }
            sb.Insert(0, bad == 0
                ? $"All {branches.Count - 1} branch-to-branch jumps are reachable.\n"
                : $"{bad} of {branches.Count - 1} branch-to-branch jumps are too hard or impossible.\n");
            return sb.ToString();
        }

        private static float ReachableStretch(CapsuleCollider from, CapsuleCollider next, MomiqTuning tuning, float jumpHeight,
            out float firstOk, out float lastOk)
        {
            // The branch spine in world space, from the trunk end to the tip.
            Transform t = from.transform;
            float axisScale = t.lossyScale.y;
            float half = from.height * axisScale / 2f - from.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z);
            Vector3 c = t.TransformPoint(from.center);
            Vector3 a = c - t.up * half, b = c + t.up * half;
            if (new Vector2(a.x, a.z).sqrMagnitude > new Vector2(b.x, b.z).sqrMagnitude) (a, b) = (b, a);
            float topLift = from.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z) + StandClearance;
            float length = Vector3.Distance(a, b);
            // A bending branch sags under him, so jump from where his feet really are (Stage 2).
            var bend = from.GetComponent<TwelveChimes.World.BranchBend>();
            float maxBend = bend != null && bend.Tuning != null ? bend.Tuning.maxBendDegrees : 0f;

            firstOk = lastOk = -1f;
            int okSamples = 0;
            for (float d = 0f; d <= length; d += SampleStep)
            {
                Vector3 feet = Vector3.Lerp(a, b, d / length) + Vector3.up * topLift;
                feet.y -= d * Mathf.Sin(maxBend * (d / length) * Mathf.Deg2Rad);
                if (!CanStand(feet, tuning, from)) continue;
                if (InNeedles(feet)) continue; // a route that only works through needles doesn't count
                if (!CanReach(feet, next, tuning, jumpHeight)) continue;
                okSamples++;
                if (firstOk < 0f) firstOk = d;
                lastOk = d;
            }
            return okSamples * SampleStep;
        }

        private static TwelveChimes.World.NeedleTip[] needles = new TwelveChimes.World.NeedleTip[0];

        // Would standing or hanging here get him pricked by any branch's needle tips?
        private static bool InNeedles(Vector3 feet, Vector3? hands = null) =>
            needles.Any(n => n.Touches(feet, hands));

        // Momiq's standing capsule must not be inside the next branch or the trunk.
        private static bool CanStand(Vector3 feet, MomiqTuning tuning, Collider standingOn)
        {
            const float radius = 0.38f;
            int mask = tuning.climbableLayers | (1 << 11);
            var hits = Physics.OverlapCapsule(feet + Vector3.up * (radius + StandClearance), feet + Vector3.up * (1.8f - radius),
                radius, mask, QueryTriggerInteraction.Ignore);
            return hits.All(h => h == standingOn);
        }

        private static bool CanReach(Vector3 feet, Collider next, MomiqTuning tuning, float jumpHeight)
        {
            Vector3 ccCenter = new Vector3(0f, 0.9f, 0f);
            for (float h = 0f; h <= jumpHeight + 0.001f; h += HeightStep)
            for (int f = 0; f < Facings; f++)
            {
                float ang = f * Mathf.PI * 2f / Facings;
                var forward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                if (MomiqController.FindGrab(feet + Vector3.up * h, forward, ccCenter, tuning, out GrabHold hold, out float t)
                    && hold.Collider == next && !InNeedles(hold.HangFeetPosition(t, tuning), hold.PointAt(t)))
                    return true;
            }
            return false;
        }
    }
}
