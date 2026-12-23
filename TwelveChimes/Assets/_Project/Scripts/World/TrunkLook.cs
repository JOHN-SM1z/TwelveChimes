using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>The trunk's bark and the garland's cable winding up round it. Looks only: the trunk's collider stays a plain cylinder.</summary>
    [ExecuteAlways]
    public class TrunkLook : MonoBehaviour
    {
        [SerializeField] private MeshFilter bark, cable;
        [SerializeField] private float radius = 1.8f, height = 150f;
        [Tooltip("The cable stops at the last bulb.")]
        [SerializeField] private float cableTop = 131f;

        private const int Around = 44, TextureTimes = 3;
        private Mesh barkMesh, cableMesh;

        private void OnEnable() => Grow();

        private void OnDisable()
        {
            if (barkMesh != null) DestroyImmediate(barkMesh);
            if (cableMesh != null) DestroyImmediate(cableMesh);
        }

        private void Grow()
        {
            if (bark == null || cable == null) return;
            var wood = new MeshLab();
            float tile = radius * 2f * Mathf.PI / TextureTimes;
            int rings = Mathf.CeilToInt(height / 0.6f);
            float Out(float a, float y)
            {
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float rough = Mathf.PerlinNoise(c * 2.6f + 20f, y * 0.35f + s * 2.6f) + 0.5f * Mathf.PerlinNoise(c * 6f + 50f, y * 1.1f + s * 6f);
                return radius - 0.1f + rough * 0.14f + 0.9f * Mathf.Exp(-y * 0.9f); // a little wider where it meets the floor
            }
            for (int i = 0; i <= rings; i++)
            for (int k = 0; k <= Around; k++)
            {
                float y = height * i / rings, a = (k % Around) * Mathf.PI * 2f / Around;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                wood.Add(n * Out(a, y) + Vector3.up * y, n, new Vector2(k * TextureTimes / (float)Around, y / tile));
            }
            for (int i = 0; i < rings; i++)
            for (int k = 0; k < Around; k++)
            {
                int a = i * (Around + 1) + k, b = a + Around + 1;
                wood.Triangle(a, b, a + 1);
                wood.Triangle(a + 1, b, b + 1);
            }
            // The top is sawn off: rings of wood.
            wood.Part(1);
            int middle = wood.Add(Vector3.up * (height + 0.01f), Vector3.up, Vector2.one * 0.5f), rim = middle + 1;
            for (int k = 0; k <= Around; k++)
            {
                float a = (k % Around) * Mathf.PI * 2f / Around;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                wood.Add(n * Out(a, height) + Vector3.up * (height + 0.01f), Vector3.up, new Vector2(0.5f + n.x * 0.48f, 0.5f + n.z * 0.48f));
            }
            for (int k = 0; k < Around; k++) wood.Triangle(middle, rim + k + 1, rim + k);
            Show(bark, ref barkMesh, wood);

            var wire = new MeshLab();
            const float climb = 7.5f; // units up per turn
            int steps = Mathf.CeilToInt(cableTop / climb * 22f);
            var path = new Vector3[steps + 1];
            var thick = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float y = 0.4f + (cableTop - 0.4f) * i / steps, a = y / climb * Mathf.PI * 2f + 3.9f;
                path[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Out(a, y) + 0.06f) + Vector3.up * y;
                thick[i] = 0.07f;
            }
            wire.Tube(path, thick, 6, false);
            Show(cable, ref cableMesh, wire);
        }

        private static void Show(MeshFilter filter, ref Mesh mesh, MeshLab shape)
        {
            if (mesh == null) mesh = new Mesh { name = filter.name + " (grown)", hideFlags = HideFlags.HideAndDontSave };
            filter.sharedMesh = shape.Fill(mesh);
        }
    }
}
