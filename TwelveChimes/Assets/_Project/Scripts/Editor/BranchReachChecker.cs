using System.Collections.Generic;
using System.Linq;
using System.Text;
using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Level-design check for the open scene: from the top of each branch, can Momiq jump and
    /// grab the next branch up? Where he can't, it tries the glass baubles: can he jump to a
    /// bauble's cap from that branch, then swing (pumping toward the next branch) and jump off
    /// to catch it? Uses the game's own grab rules (MomiqController.FindGrab) on
    /// the real colliders, at every point along the branch (lowered by how far the branch bends
    /// with him standing there, and skipping spots in needle tips), every facing and every height of a jump. Prints, per branch, how long the stretch is from which the next one is reachable.
    /// Also checks that every memory ornament's side branch can be reached from the climbing path, that the room detour
    /// (Phase 8) can be walked and jumped from end to end, and the garland's heat: a cool place on every branch, no checkpoint in the heat.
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
                .Where(c => c.CompareTag("Branch") && c.name.StartsWith("Branch_"))
                .OrderBy(c => c.bounds.center.y)
                .ToList();
            if (branches.Count < 2) return "Fewer than 2 objects tagged Branch in the open scene.";

            float jumpHeight = tuning.jumpHeight;
            needles = Object.FindObjectsByType<TwelveChimes.World.NeedleTip>(FindObjectsSortMode.None);
            var baubles = Object.FindObjectsByType<BaubleSwing>(FindObjectsSortMode.None).OrderBy(b => b.name).ToArray();
            var sb = new StringBuilder();
            int bad = 0;
            var detour = new StringBuilder();
            int badHops = DetourRoute(detour, tuning);
            for (int i = 0; i < branches.Count - 1; i++)
            {
                float stretch = ReachableStretch(branches[i], branches[i + 1], tuning, jumpHeight, out float from, out float to);
                if (stretch >= MinReachableStretch)
                {
                    sb.AppendLine($"OK   {branches[i].name} -> {branches[i + 1].name}: reachable along {stretch:0.0} u ({from:0.0}–{to:0.0} u from the trunk end)");
                    continue;
                }
                string route = null;
                foreach (var bauble in baubles)
                    if ((route = BaubleRoute(branches[i], bauble, branches[i + 1], tuning)) != null) break;
                if (route == null && badHops == 0 && DetourRoutes.Any(r => r[0] == branches[i].name && r[r.Length - 1] == branches[i + 1].name))
                    route = "the way is the room detour (below)";
                if (route != null)
                {
                    sb.AppendLine($"OK   {branches[i].name} -> {branches[i + 1].name}: no jump reaches it ({stretch:0.0} u), {route}");
                    continue;
                }
                bad++;
                sb.AppendLine($"FAIL {branches[i].name} -> {branches[i + 1].name}: reachable along only {stretch:0.0} u (need {MinReachableStretch} u), and no bauble route");
            }
            // The detours: a memory's side branch needs one main branch it can be reached from.
            sb.Append(detour);
            int badMemories = 0;
            foreach (var memory in Object.FindObjectsByType<MemoryOrnament>(FindObjectsSortMode.None))
            {
                var side = memory.Branch != null ? memory.Branch.GetComponent<CapsuleCollider>() : null;
                string way = null;
                if (side == null && memory.Branch != null && DetourRoutes.Any(r => r.Contains(memory.Branch.name)) && badHops == 0)
                    way = $"on the room detour ({memory.Branch.name})";
                if (side != null)
                    foreach (var b in branches)
                    {
                        float stretch = ReachableStretch(b, side, tuning, jumpHeight, out float from, out float to);
                        if (stretch < MinReachableStretch) continue;
                        way = $"reachable from {b.name} along {stretch:0.0} u ({from:0.0}–{to:0.0} u from the trunk end)";
                        break;
                    }
                if (way == null) badMemories++;
                sb.AppendLine(way != null ? $"OK   {memory.name}: {way}" : $"FAIL {memory.name}: its side branch can't be reached from any branch");
            }
            string heat = GarlandChecker.HeatReport(out int heatProblems);
            sb.Append(heat);
            // The report starts with "All" only when everything passed: BatchBuildAndCheck relies on it.
            if (bad == 0 && badHops > 0)
                sb.Insert(0, $"{badHops} step(s) of the room detour can't be reached. The {branches.Count - 1} branch-to-branch jumps are reachable.\n");
            else if (bad == 0 && badMemories > 0)
                sb.Insert(0, $"{badMemories} memory ornament(s) can't be reached. The {branches.Count - 1} branch-to-branch jumps are reachable.\n");
            else if (bad == 0 && heatProblems > 0)
                sb.Insert(0, $"{heatProblems} heat problem(s). The {branches.Count - 1} branch-to-branch jumps are reachable.\n");
            else sb.Insert(0, bad == 0
                ? $"All {branches.Count - 1} branch-to-branch steps are reachable (every way that isn't a jump is named below)" + (heat.Length > 0 ? ", and every garland branch has a cool place.\n" : ".\n")
                : $"{bad} of {branches.Count - 1} branch-to-branch jumps are too hard or impossible." + (heatProblems > 0 ? $" Also {heatProblems} heat problem(s).\n" : "\n"));
            return sb.ToString();
        }

        // ---------------- The room detour ----------------

        // The parts in the order he takes them; first and last are the end pieces of a strand. Every pair needs enough places on
        // the one from which he can walk, jump or grab his way to the other.
        private static readonly string[][] DetourRoutes =
        {
            new[]
            {
                "Branch_12", "Tinsel_ToCabinet/first", "Tinsel_ToCabinet/last", "Cabinet_Counter", "Book_1", "Book_2", "Book_3", "Book_4", "Book_5",
                "Cabinet_EndShelf_Low", "Carpet_Row_1", "Carpet_Row_2", "Carpet_Row_3", "Carpet_Row_4", "Cabinet_EndShelf_High",
                "Tinsel_ToTree/last", "Tinsel_ToTree/first", "Branch_16",
            },
            new[] { "Book_5", "Cabinet_Shelf_1" }, // to the 1992 memory
        };
        private const float HopSampleStep = 0.5f; // between standing places on a flat top (u)
        private const int MinHopPlaces = 3;

        private static int DetourRoute(StringBuilder sb, MomiqTuning tuning)
        {
            int badHops = 0;
            foreach (string[] route in DetourRoutes)
            {
                Collider from = null;
                foreach (string step in route)
                {
                    Collider to = DetourPart(step);
                    if (to == null) { sb.AppendLine($"FAIL detour: '{step}' is missing"); badHops++; from = null; continue; }
                    // The pieces of one strand lie end to end.
                    bool sameStrand = from != null && from.transform.parent == to.transform.parent && to.GetComponentInParent<TinselStrand>() != null;
                    if (from != null && !sameStrand)
                    {
                        Collider start = from;
                        int places = StandingPlaces(start).Count(feet => CanStand(feet, tuning, start) && !InNeedles(feet) && Hop(feet, start, to, tuning));
                        bool ok = places >= MinHopPlaces;
                        if (!ok) badHops++;
                        sb.AppendLine($"{(ok ? "OK  " : "FAIL")} detour {start.name} -> {to.name}: works from {places} places");
                    }
                    from = to;
                }
            }
            return badHops;
        }

        private static Collider DetourPart(string step)
        {
            int slash = step.IndexOf('/');
            var go = GameObject.Find(slash < 0 ? step : step.Substring(0, slash));
            if (go == null) return null;
            if (slash < 0) return go.GetComponent<Collider>();
            return go.transform.GetChild(step.EndsWith("first") ? 0 : go.transform.childCount - 1).GetComponent<Collider>();
        }

        // Points on top of a box (a grid) or along the top of a lying capsule.
        private static IEnumerable<Vector3> StandingPlaces(Collider c)
        {
            if (c is CapsuleCollider capsule)
            {
                Spine(capsule, out Vector3 a, out Vector3 b, out float topLift);
                float length = Vector3.Distance(a, b);
                for (float d = 0f; d <= length; d += SampleStep) yield return Vector3.Lerp(a, b, d / length) + Vector3.up * topLift;
                yield break;
            }
            const float edge = 0.4f; // Momiq's radius: his whole body on it
            Bounds top = c.bounds;
            for (float x = top.min.x + edge; x <= top.max.x - edge; x += HopSampleStep)
            for (float z = top.min.z + edge; z <= top.max.z - edge; z += HopSampleStep)
                yield return new Vector3(x, top.max.y + StandClearance, z);
        }

        // From here straight toward the nearest point of `to`, walking (if it is level or lower) or with a running jump:
        // does he end up standing on it, or catch its edge?
        private static bool Hop(Vector3 feet, Collider from, Collider to, MomiqTuning tuning)
        {
            Vector3 dir = Flat(to.ClosestPoint(feet) - feet);
            if (dir.magnitude > 8f) return false; // further than any jump, and it keeps the check quick
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.zero;
            foreach (bool jump in new[] { false, true })
            {
                Vector3 p = feet, v = dir * tuning.runSpeed + (jump ? Vector3.up * Mathf.Sqrt(2f * -tuning.gravity * tuning.jumpHeight) : Vector3.zero);
                for (int i = 0; i < 90; i++)
                {
                    v.y = MomiqController.Fall(v.y, tuning, SimStep);
                    Vector3 next = p + new Vector3(v.x, 0f, v.z) * SimStep;
                    if (!Blocked(next, null, null)) p = next;
                    float drop = -v.y * SimStep;
                    if (drop > 0f && Physics.SphereCast(p + Vector3.up * 0.45f, 0.35f, Vector3.down, out RaycastHit ground, 0.1f + StandClearance + drop,
                            tuning.climbableLayers | (1 << 11), QueryTriggerInteraction.Ignore))
                    {
                        if (ground.collider == to) return true;
                        if (ground.collider != from) break; // landed on something else
                        v.y = 0f;
                        if (jump && i > 0) break; // came down where he started
                    }
                    else if (drop < 0f && Blocked(p + Vector3.up * -drop, null, null)) v.y = 0f; // his head
                    else p.y -= drop;
                    if (jump && MomiqController.FindGrab(p, dir == Vector3.zero ? Vector3.forward : dir, CcCenter, tuning, out GrabHold hold, out float t)
                        && hold.Collider == to && !Blocked(hold.HangFeetPosition(t, tuning), to, null)) // not hanging inside the wall
                        return true;
                    if (p.y < feet.y - 3f) break;
                }
            }
            return false;
        }

        // ---------------- Bauble routes ----------------

        private const float SimStep = 1f / 60f;
        private const float MaxPumpSeconds = 8f;
        // Speed along the branch at take-off (a branch is too narrow to run sideways on):
        // standing, walking or running, toward the tip (+) or the trunk (-).
        private static readonly float[] JumpSpeeds = { 0f, 4f, -4f, 6.5f, -6.5f };
        private static readonly float[] PumpTurns = { 0f, -30f, 30f, -60f, 60f }; // degrees off "toward the target"

        /// <summary>Null if there is no route; otherwise a short description of it.</summary>
        private static string BaubleRoute(CapsuleCollider from, BaubleSwing bauble, CapsuleCollider to, MomiqTuning tuning)
        {
            bauble.ResetSwing();
            Physics.SyncTransforms();
            Collider cap = bauble.Cap;
            Vector3 capPoint = cap.transform.TransformPoint(((SphereCollider)cap).center);
            Spine(from, out Vector3 a, out Vector3 b, out float topLift);
            float length = Vector3.Distance(a, b);
            var bend = from.GetComponent<TwelveChimes.World.BranchBend>();
            float maxBend = bend != null && bend.Tuning != null ? bend.Tuning.maxBendDegrees : 0f;

            // 1) From the branch, jump at the cap and catch it. Where he hangs depends on the side
            //    he caught it from, so keep every way of catching it.
            var holds = new List<(GrabHold hold, float t)>();
            for (float d = 0f; d <= length; d += SampleStep)
            {
                Vector3 feet = Vector3.Lerp(a, b, d / length) + Vector3.up * topLift;
                feet.y -= d * Mathf.Sin(maxBend * (d / length) * Mathf.Deg2Rad);
                if (!CanStand(feet, tuning, from) || InNeedles(feet)) continue;
                foreach (float speed in JumpSpeeds)
                {
                    if (!JumpTo(feet, (b - a).normalized * speed, capPoint, from, cap, tuning, out GrabHold h, out float t)) continue;
                    holds.Add((h, t));
                    break;
                }
            }
            if (holds.Count == 0) return null;
            int grabSpots = holds.Count;
            float jumpUp = Mathf.Sqrt(2f * -tuning.gravity * tuning.jumpHeight);

            // 2) From a still bauble: if a plain jump off it already reaches, the swing isn't needed.
            foreach (var (h, t) in holds)
                if (Fly(h.HangFeetPosition(t, tuning), Vector3.up * jumpUp, to, cap, bauble, tuning))
                    return $"via {bauble.name}: catch its cap from {grabSpots * SampleStep:0.0} u of {from.name}, " +
                           "then jump straight off it (NOTE: no swing needed here)";

            // 3) Swinging: pump toward the next branch and jump off at some moment of the swing.
            var (hold, holdT) = holds[0];
            Vector3 restFeet = hold.HangFeetPosition(holdT, tuning);
            Vector3 toTarget = Flat(ClosestOnSpine(to, restFeet) - restFeet).normalized;
            string result = null;
            float bestPump = float.MaxValue;
            foreach (float turn in PumpTurns)
            {
                Vector3 pumpDir = Quaternion.AngleAxis(turn, Vector3.up) * toTarget;
                bauble.ResetSwing();
                Vector3 prev = hold.HangFeetPosition(holdT, tuning);
                for (int frame = 1; frame * SimStep <= MaxPumpSeconds; frame++)
                {
                    float time = frame * SimStep;
                    if (time >= bestPump) break;
                    bauble.Tick(new Vector2(pumpDir.x, pumpDir.z), SimStep);
                    Vector3 feet = hold.HangFeetPosition(holdT, tuning);
                    Vector3 v = (feet - prev) / SimStep;
                    prev = feet;
                    if (frame % 2 != 0) continue;
                    Vector3 launch = v + Vector3.up * jumpUp;
                    if (Fly(feet, launch, to, cap, bauble, tuning))
                    {
                        bestPump = time;
                        float gap = holds.Min(x => Flat(ClosestOnSpine(to, x.hold.HangFeetPosition(x.t, tuning)) - x.hold.HangFeetPosition(x.t, tuning)).magnitude);
                        result = $"via {bauble.name}: catch its cap from {grabSpots * SampleStep:0.0} u of {from.name}, " +
                                 $"swing {time:0.0} s toward {to.name}, then jump off (hanging still, it is {gap:0.0} u away: too far)";
                        break;
                    }
                }
            }
            bauble.ResetSwing();
            Physics.SyncTransforms();
            return result;
        }

        // A jump off the branch with a run-up along it, steering toward a point in the air with the
        // game's own air control (running); stops moving sideways when something solid is in the
        // way. True if the grab check catches `want`.
        private static bool JumpTo(Vector3 feet, Vector3 runUp, Vector3 point, Collider standingOn, Collider want,
            MomiqTuning tuning, out GrabHold hold, out float holdT)
        {
            hold = null;
            holdT = 0f;
            Vector3 v = runUp + Vector3.up * Mathf.Sqrt(2f * -tuning.gravity * tuning.jumpHeight);
            Vector3 start = feet;
            for (int i = 0; i < 120; i++)
            {
                Vector3 dir = Flat(point - feet);
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
                Vector3 h = MomiqController.Steer(Flat(v), dir, true, false, tuning, SimStep);
                v = new Vector3(h.x, MomiqController.Fall(v.y, tuning, SimStep), h.z);
                Vector3 next = feet + v * SimStep;
                if (Blocked(next, standingOn, want)) { v.x = v.z = 0f; next = feet + Vector3.up * v.y * SimStep; }
                if (Blocked(next, standingOn, want)) return false;
                feet = next;
                if (MomiqController.FindGrab(feet, dir, CcCenter, tuning, out GrabHold g, out float t) && g.Collider == want)
                {
                    hold = g;
                    holdT = t;
                    return true;
                }
                if (feet.y < start.y - 1f && v.y < 0f) return false;
            }
            return false;
        }

        // Flight after letting go of the bauble, steering toward the target branch as a player
        // would (with the game's own air rules). True if he catches it or lands on it.
        private static bool Fly(Vector3 feet, Vector3 launch, CapsuleCollider to, Collider cap, BaubleSwing bauble, MomiqTuning tuning)
        {
            Vector3 v = launch;
            float launchSpeed = Flat(launch).magnitude;
            float startY = feet.y;
            for (int i = 0; i < 150; i++)
            {
                Vector3 wish = Flat(ClosestOnSpine(to, feet) - feet);
                if (wish.sqrMagnitude > 1f) wish.Normalize();
                Vector3 h = MomiqController.LaunchedSteer(Flat(v), wish, launchSpeed, true, tuning, SimStep);
                v = new Vector3(h.x, MomiqController.Fall(v.y, tuning, SimStep), h.z);
                // Landing on top of the target branch counts too.
                if (v.y < 0f && Physics.Raycast(feet + Vector3.up * 0.05f, Vector3.down, out RaycastHit hit, -v.y * SimStep + 0.1f,
                        tuning.climbableLayers, QueryTriggerInteraction.Ignore) && hit.collider == to)
                    return true;
                Vector3 next = feet + v * SimStep;
                if (Blocked(next, null, to)) { v.x = v.z = 0f; next = feet + Vector3.up * v.y * SimStep; }
                if (Blocked(next, null, to)) return false; // landed on something else
                feet = next;
                Vector3 facing = wish.sqrMagnitude > 1e-4f ? wish.normalized : Flat(v).normalized;
                if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
                // The cap can't be re-grabbed for a moment after letting go, as in the game.
                Collider ignore = i * SimStep < tuning.grabCooldownAfterDrop ? cap : null;
                if (MomiqController.FindGrab(feet, facing, CcCenter, tuning, out GrabHold hold, out float t, ignore)
                    && hold.Collider == to && !InNeedles(hold.HangFeetPosition(t, tuning), hold.PointAt(t)))
                    return true;
                if (feet.y < startY - 8f) return false;
            }
            return false;
        }

        private static readonly Vector3 CcCenter = new Vector3(0f, 0.9f, 0f);

        // Would Momiq's body here be inside something solid (other than the listed colliders)?
        // Glass baubles never count: his body passes them by, as in the game.
        private static bool Blocked(Vector3 feet, Collider allowA, Collider allowB)
        {
            const float radius = 0.38f;
            var hits = Physics.OverlapCapsule(feet + Vector3.up * (radius + StandClearance), feet + Vector3.up * (1.8f - radius),
                radius, (1 << 8) | (1 << 11), QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == allowA || h == allowB) continue;
                if (h.GetComponentInParent<BaubleSwing>() != null) continue;
                return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static void Spine(CapsuleCollider c, out Vector3 a, out Vector3 b, out float topLift)
        {
            Transform t = c.transform;
            float half = c.height * t.lossyScale.y / 2f - c.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z);
            Vector3 center = t.TransformPoint(c.center);
            a = center - t.up * half;
            b = center + t.up * half;
            if (new Vector2(a.x, a.z).sqrMagnitude > new Vector2(b.x, b.z).sqrMagnitude) (a, b) = (b, a);
            topLift = c.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z) + StandClearance;
        }

        private static Vector3 ClosestOnSpine(CapsuleCollider c, Vector3 p)
        {
            Spine(c, out Vector3 a, out Vector3 b, out _);
            Vector3 ab = b - a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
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
