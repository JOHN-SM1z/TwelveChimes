using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TwelveChimes.EditorTools
{
    // The tip of the tree, where the evening ends: cotton wool on top, young fir shoots all round, and one straight shoot up
    // to the star. Only pictures: Momiq stands on the same collider as before, and nothing hides him in the ending's shots.
    public static partial class Stage1GreyboxBuilder
    {
        private static void DressTop(Transform tree, Material bark, Material needles, Material foil, Material cotton)
        {
            var random = new System.Random(FoliageSeed + 53);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // Nothing may grow between him and the camera: beside the star, at the door, and the next morning.
            Vector3 him = GameObject.Find("TopSpot").transform.position;
            var keepFree = new List<(Vector3 at, float radius)> { (him + Vector3.up * 0.9f, 1.5f) };
            foreach (string shot in new[] { "Shot_Star", "Shot_Door", "Shot_Momiq" })
            {
                Vector3 eye = GameObject.Find(shot).transform.position;
                for (float t = 0f; t < 1f; t += 0.1f) keepFree.Add((Vector3.Lerp(eye, him + Vector3.up * 1.1f, t), 1.5f));
            }
            // And nothing in front of the family at the door.
            Vector3 door = GameObject.Find("Shot_Door").transform.position;
            foreach (var (who, height) in new[] { ("DadDoor", 90f), ("DadDoor", 45f), ("LayloDoor", 40f), ("MomDoor", 70f) })
                for (float t = 0f; t < 0.09f; t += 0.006f) keepFree.Add((Vector3.Lerp(door, GameObject.Find(who).transform.position + Vector3.up * height, t), 0.9f + t * 22f));
            var ways = Object.FindObjectsByType<BranchBend>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(b => (y: b.transform.position.y, angle: Mathf.Atan2(b.transform.position.z, b.transform.position.x) * Mathf.Rad2Deg)).ToList();

            var twigs = new List<TreeFoliage.Twig>();
            for (int n = 0; n < 64; n++)
            {
                float t = n / 63f, y = Mathf.Lerp(TrunkHeight - 7f, TrunkHeight - 0.35f, t), angle = n * 137.508f + R(-12f, 12f);
                if (ways.Any(w => y - w.y > -2f && y - w.y < 5f && Mathf.Abs(Mathf.DeltaAngle(w.angle, angle)) < 34f)) continue;
                Vector3 flat = Quaternion.AngleAxis(-angle, Vector3.up) * Vector3.right;
                float rise = Mathf.Lerp(0.15f, 0.55f, t) + R(-0.1f, 0.12f), length = Mathf.Lerp(4.4f, 2.6f, t) * R(0.8f, 1.1f);
                TreeFoliage.Twig twig = default;
                // Where a shoot would stand in the picture it lies lower, and only then it is left out.
                for (int tries = 0; tries < 4; tries++, rise -= 0.3f, length *= 0.85f)
                {
                    twig = new TreeFoliage.Twig
                    {
                        from = flat * (TrunkRadius - 0.15f) + Vector3.up * y, direction = (flat + Vector3.up * rise).normalized, length = length,
                        droop = R(0.04f, 0.12f), foil = R(0f, 1f) < 0.12f ? 2 : 0,
                    };
                    if (!TreeFoliage.Line(twig).Any(p => keepFree.Any(k => (p - k.at).sqrMagnitude < k.radius * k.radius))) { twigs.Add(twig); break; }
                }
            }
            // The shoot that carries the star.
            twigs.Add(new TreeFoliage.Twig { from = Vector3.up * (TrunkHeight - 0.1f), direction = new Vector3(0.02f, 1f, 0.01f).normalized, length = StarHeight - StarRadius * 0.5f - 0.7f - TrunkHeight, droop = 0f });
            var root = new GameObject("Top").transform;
            root.SetParent(tree, false);
            PlantTwigs(root, twigs, bark, needles, foil, false);

            // Cotton wool over the sawn wood, like snow that has stayed there: thin where he stands, thick at the rim.
            var snow = new MeshLab { Tint = new Color(1f, 1f, 1f, 0f) };
            float Lump(float x, float z, float often, float from) => Mathf.PerlinNoise(x * often + from, z * often + from);
            snow.Sheet(80, 26, (u, v) =>
            {
                float a = -u * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a), edge = TrunkRadius + 0.2f + 0.26f * Lump(c, s, 1.7f, 9f), hang = 0.35f + 0.75f * Lump(c, s, 2.3f, 40f);
                const float flatPart = 0.62f;
                if (v < flatPart)
                {
                    float r = edge * v / flatPart, soft = Mathf.InverseLerp(0.5f, 1f, v / flatPart);
                    return new Vector3(c * r, TrunkHeight + 0.05f + 0.07f * Lump(c * r, s * r, 1.9f, 20f) + 0.2f * soft * (0.4f + Lump(c, s, 3.1f, 60f)) * (1f - Mathf.Pow(soft, 6f) * 0.5f), s * r);
                }
                float down = (v - flatPart) / (1f - flatPart), wide = edge + 0.13f * Mathf.Sin(down * Mathf.PI) - 0.2f * down * down;
                return new Vector3(c * wide, TrunkHeight + 0.14f - down * hang, s * wide);
            }, new Vector2(1f, 1f));
            var cap = new GameObject("CottonCap") { layer = LayerIgnoreRaycast };
            cap.transform.SetParent(root, false);
            cap.AddComponent<MeshFilter>().sharedMesh = snow.Fill(MeshAsset("CottonCap"), true);
            cap.AddComponent<MeshRenderer>().sharedMaterial = cotton;
        }
    }
}
