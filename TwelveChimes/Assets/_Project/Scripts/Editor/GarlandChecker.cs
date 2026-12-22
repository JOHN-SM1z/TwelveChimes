using System.Linq;
using System.Text;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Level-design check for the 10 PM garland: how much of each branch is dark while string A is
    /// lit, and while string B is lit? Counts only where he can stand (not in the needle tip). A branch with no dark part would leave Momiq nowhere to hide.
    /// Menu: Tools > Twelve Chimes > Check Garland Light.
    /// </summary>
    public static class GarlandChecker
    {
        private const float SampleStep = 0.1f;   // along the branch (u)
        private const float TrunkMargin = 0.4f;  // Momiq's own radius
        private const float BranchRadius = 0.5f, BodyHeight = 1.8f;
        private const float MinDarkStretch = 1.4f; // shorter than this is too small to stop on (Momiq is 0.8 wide)

        [MenuItem("Tools/Twelve Chimes/Check Garland Light")]
        private static void RunFromMenu()
        {
            string report = Run();
            Debug.Log(report);
            EditorUtility.DisplayDialog("Garland light", report, "OK");
        }

        /// <summary>Checks the garland in the open scene and returns a readable report.</summary>
        public static string Run()
        {
            var garland = Object.FindAnyObjectByType<Garland>(FindObjectsInactive.Include);
            if (garland == null) return "No Garland in the open scene.";
            float glow = garland.Tuning.glowRadius;
            var branches = Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None)
                .Where(c => c.CompareTag("Branch") && c.name.StartsWith("Branch_") && c.transform.position.y > garland.SectionBottom)
                .OrderBy(c => c.transform.position.y).ToList();

            var sb = new StringBuilder();
            int bad = 0;
            foreach (var branch in branches)
            {
                string line = branch.name + ":";
                bool ok = true;
                for (int s = 0; s < 2; s++)
                {
                    DarkPart(branch.transform, garland, s, glow, out float share, out float longest);
                    ok &= longest >= MinDarkStretch;
                    line += $"  string {(s == 0 ? "A" : "B")} lit: {share * 100f:0}% dark, longest dark stretch {longest:0.0} u";
                }
                if (!ok) bad++;
                sb.AppendLine((ok ? "OK   " : "FAIL ") + line);
            }
            sb.Insert(0, bad == 0 ? $"All {branches.Count} garland branches have a dark place to stop.\n"
                : $"{bad} of {branches.Count} garland branches have no dark stretch of {MinDarkStretch} u.\n");
            return sb.ToString();
        }

        private const float MinCoolStretch = 1f; // the plan's rule: every branch keeps this much no bulb can ever heat

        /// <summary>
        /// Heat check, used by Check Branch Reach. All bulbs count as hot at once, so it holds for every
        /// light mode: each branch keeps a cool stretch, and no checkpoint is in the heat.
        /// </summary>
        public static string HeatReport(out int problems)
        {
            problems = 0;
            var garland = Object.FindAnyObjectByType<Garland>(FindObjectsInactive.Include);
            if (garland == null) return "";
            float heat = garland.Tuning.heatRadius;
            var sb = new StringBuilder();
            foreach (Transform branch in garland.Bulbs.Select(b => b.Branch).Distinct())
            {
                Vector3 root = branch.position - branch.up * branch.lossyScale.y;
                var needles = branch.GetComponent<NeedleTip>();
                float run = 0f, best = 0f;
                for (float d = TrunkMargin; d <= branch.lossyScale.y * 2f; d += FineStep)
                {
                    Vector3 feet = root + branch.up * d + Vector3.up * BranchRadius;
                    if (needles != null && needles.Touches(feet, null)) break;
                    run = InHeat(garland, feet, heat) ? 0f : run + FineStep;
                    best = Mathf.Max(best, run);
                }
                bool ok = best >= MinCoolStretch;
                if (!ok) problems++;
                sb.AppendLine($"{(ok ? "OK  " : "FAIL")} {branch.name}: {best:0.0} u stay cool whatever is lit (need {MinCoolStretch} u)");
            }
            foreach (var cp in Object.FindObjectsByType<TwelveChimes.Core.Checkpoint>(FindObjectsSortMode.None).OrderBy(c => c.Order))
            {
                if (!InHeat(garland, cp.SpawnPoint.position, heat)) continue;
                problems++;
                sb.AppendLine($"FAIL {cp.name}: Momiq would respawn in the heat of a bulb");
            }
            return sb.ToString();
        }

        private const float FineStep = 0.05f;

        private static bool InHeat(Garland garland, Vector3 feet, float heat) =>
            garland.Bulbs.Any(b => GarlandBulb.DistanceToBody(b.Position, feet, BodyHeight) <= heat);

        private static void DarkPart(Transform branch, Garland garland, int litString, float glow, out float share, out float longest)
        {
            float length = branch.lossyScale.y * 2f; // Unity's capsule is 2 units tall
            Vector3 root = branch.position - branch.up * (length / 2f);
            var needles = branch.GetComponent<NeedleTip>();
            int dark = 0, all = 0, run = 0, best = 0;
            for (float d = TrunkMargin; d <= length; d += SampleStep)
            {
                Vector3 feet = root + branch.up * d + Vector3.up * BranchRadius;
                if (needles != null && needles.Touches(feet, null)) break;
                bool lit = garland.Bulbs.Any(b => b.StringIndex == litString
                    && GarlandBulb.DistanceToBody(b.Position, feet, BodyHeight) <= glow);
                all++;
                if (lit) { run = 0; continue; }
                dark++;
                run++;
                best = Mathf.Max(best, run);
            }
            share = all > 0 ? dark / (float)all : 0f;
            longest = best * SampleStep;
        }
    }
}
