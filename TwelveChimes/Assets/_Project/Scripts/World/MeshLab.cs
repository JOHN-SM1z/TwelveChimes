using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Makes shapes from numbers: boxes, turned shapes (like on a lathe), bent tubes, curtains. Collects any number of them
    /// into one mesh, so a whole piece of furniture is drawn at once. Sizes are in units; a texture repeats once per
    /// <see cref="UvSize"/> units.
    /// </summary>
    public class MeshLab
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color> Colors = new List<Color>();
        private readonly List<List<int>> parts = new List<List<int>> { new List<int>() };
        private int part;

        /// <summary>Units per repeat of the texture.</summary>
        public float UvSize = 60f;
        /// <summary>Colour written into every new point (for shaders that use it).</summary>
        public Color Tint = Color.white;
        /// <summary>Everything new is placed by this.</summary>
        public Matrix4x4 Place = Matrix4x4.identity;

        /// <summary>What follows goes to material number <paramref name="index"/> of the renderer.</summary>
        public MeshLab Part(int index)
        {
            while (parts.Count <= index) parts.Add(new List<int>());
            part = index;
            return this;
        }

        public MeshLab At(Vector3 position) => At(position, Quaternion.identity);
        public MeshLab At(Vector3 position, Quaternion rotation) { Place = Matrix4x4.TRS(position, rotation, Vector3.one); return this; }

        public int Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            Points.Add(Place.MultiplyPoint3x4(p));
            n = Place.MultiplyVector(n).normalized;
            Normals.Add(n == Vector3.zero ? Vector3.up : n); // a shader can't light a point without a direction
            Uvs.Add(uv);
            Colors.Add(Tint);
            return Points.Count - 1;
        }

        public void Triangle(int a, int b, int c) { parts[part].Add(a); parts[part].Add(b); parts[part].Add(c); }

        /// <summary>A flat rectangle that faces along <c>right × up</c>.</summary>
        public MeshLab Quad(Vector3 centre, Vector3 right, Vector3 up, float width, float height)
        {
            Vector3 n = Vector3.Cross(up, right).normalized, r = right.normalized * width / 2f, u = up.normalized * height / 2f;
            float w = width / UvSize, h = height / UvSize;
            int a = Add(centre - r - u, n, new Vector2(0f, 0f)), b = Add(centre - r + u, n, new Vector2(0f, h));
            int c = Add(centre + r + u, n, new Vector2(w, h)), d = Add(centre + r - u, n, new Vector2(w, 0f));
            Triangle(a, b, c);
            Triangle(a, c, d);
            return this;
        }

        /// <summary>A box with its edges cut off by <paramref name="bevel"/>, so they catch the light.</summary>
        public MeshLab Box(Vector3 centre, Vector3 size, float bevel = 0f)
        {
            Vector3 h = size / 2f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 n = axes[axis] * sign, up = axis == 1 ? Vector3.forward : Vector3.up, right = Vector3.Cross(n, up);
                float w = Mathf.Abs(Vector3.Dot(right, size)) - 2f * bevel, t = Mathf.Abs(Vector3.Dot(up, size)) - 2f * bevel;
                Quad(centre + n * Mathf.Abs(Vector3.Dot(n, h)), right, up, w, t);
            }
            if (bevel <= 0f) return this;
            // The cut edges: along each axis, at the four corners of the other two.
            for (int axis = 0; axis < 3; axis++)
            for (int s1 = -1; s1 <= 1; s1 += 2)
            for (int s2 = -1; s2 <= 1; s2 += 2)
            {
                Vector3 along = axes[axis], n1 = axes[(axis + 1) % 3] * s1, n2 = axes[(axis + 2) % 3] * s2;
                float len = Mathf.Abs(Vector3.Dot(along, h)) - bevel;
                Vector3 e1 = n1 * Mathf.Abs(Vector3.Dot(n1, h)) + n2 * (Mathf.Abs(Vector3.Dot(n2, h)) - bevel);
                Vector3 e2 = n2 * Mathf.Abs(Vector3.Dot(n2, h)) + n1 * (Mathf.Abs(Vector3.Dot(n1, h)) - bevel);
                Vector3 n = (n1 + n2).normalized;
                float v = bevel / UvSize;
                int a = Add(centre + e1 - along * len, n, new Vector2(0f, 0f)), b = Add(centre + e1 + along * len, n, new Vector2(2f * len / UvSize, 0f));
                int c = Add(centre + e2 + along * len, n, new Vector2(2f * len / UvSize, v)), d = Add(centre + e2 - along * len, n, new Vector2(0f, v));
                if (Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]), Place.MultiplyVector(n)) > 0f) { Triangle(a, b, c); Triangle(a, c, d); }
                else { Triangle(a, c, b); Triangle(a, d, c); }
            }
            return this;
        }

        /// <summary>Turned round the Y axis: <paramref name="outline"/> = (distance from the axis, height), from bottom to top.</summary>
        public MeshLab Lathe(Vector2[] outline, int sides, bool smooth = true, float ripple = 0f, int ripples = 0)
        {
            float run = 0f;
            int first = Points.Count;
            var normals = new Vector2[outline.Length];
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 d = outline[Mathf.Min(i + 1, outline.Length - 1)] - outline[Mathf.Max(i - 1, 0)];
                normals[i] = new Vector2(d.y, -d.x).normalized;
            }
            for (int i = 0; i < outline.Length; i++)
            {
                if (i > 0) run += Vector2.Distance(outline[i], outline[i - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float r = outline[i].x * (1f + ripple * Mathf.Cos(a * ripples));
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Add(dir * r + Vector3.up * outline[i].y, dir * normals[i].x + Vector3.up * normals[i].y, new Vector2(s / (float)sides, run / UvSize));
                }
            }
            for (int i = 0; i < outline.Length - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + i * (sides + 1) + s, b = a + sides + 1;
                Triangle(a, b, a + 1);
                Triangle(a + 1, b, b + 1);
            }
            return this;
        }

        /// <summary>A round tube through these points, with a radius at each.</summary>
        public MeshLab Tube(IList<Vector3> path, IList<float> radii, int sides, bool caps = true)
        {
            int first = Points.Count;
            Vector3 side = Vector3.zero;
            float run = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0) side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                else { side = Vector3.ProjectOnPlane(side, along).normalized; run += Vector3.Distance(path[i], path[i - 1]); }
                Vector3 other = Vector3.Cross(along, side);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    Add(path[i] + n * radii[i], n, new Vector2(s / (float)sides, run / UvSize));
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + i * (sides + 1) + s, b = a + sides + 1;
                Triangle(a, a + 1, b);
                Triangle(a + 1, b + 1, b);
            }
            if (!caps) return this;
            for (int end = 0; end < 2; end++)
            {
                int ring = end == 0 ? 0 : path.Count - 1;
                Vector3 n = end == 0 ? (path[0] - path[1]).normalized : (path[ring] - path[ring - 1]).normalized;
                if (radii[ring] < 1e-4f) continue;
                int mid = Add(path[ring], n, new Vector2(0.5f, 0.5f)), start = Points.Count;
                for (int s = 0; s <= sides; s++)
                {
                    int from = first + ring * (sides + 1) + s;
                    float turn = s * Mathf.PI * 2f / sides, wide = radii[ring] / UvSize;
                    Points.Add(Points[from]);
                    Normals.Add(Place.MultiplyVector(n).normalized);
                    Uvs.Add(new Vector2(0.5f + Mathf.Cos(turn) * wide, 0.5f + Mathf.Sin(turn) * wide)); // the picture lies flat on the end
                    Colors.Add(Tint);
                }
                for (int s = 0; s < sides; s++) if (end == 0) Triangle(mid, start + s + 1, start + s); else Triangle(mid, start + s, start + s + 1);
            }
            return this;
        }

        /// <summary>An ellipsoid, or a part of one from the bottom (0) to the top (1).</summary>
        public MeshLab Ball(Vector3 centre, Vector3 radii, int sides, float from = 0f, float to = 1f)
        {
            int rings = Mathf.Max(3, sides / 2), first = Points.Count;
            for (int r = 0; r <= rings; r++)
            {
                float b = Mathf.Lerp(from, to, r / (float)rings) * Mathf.PI - Mathf.PI / 2f;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
                    Add(centre + Vector3.Scale(d, radii), new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z), new Vector2(s / (float)sides, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + r * (sides + 1) + s, b = a + sides + 1;
                Triangle(a, b, a + 1);
                Triangle(a + 1, b, b + 1);
            }
            return this;
        }

        /// <summary>A surface over a grid: <paramref name="at"/>(u, v) with u and v from 0 to 1. Normals come from the shape.</summary>
        public MeshLab Sheet(int columns, int rows, System.Func<float, float, Vector3> at, Vector2 uvRepeat, bool bothSides = false)
        {
            for (int face = 0; face < (bothSides ? 2 : 1); face++)
            {
                int first = Points.Count;
                const float e = 0.002f;
                for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    // Where a sheet runs out to a point it has no direction there: take it from a little further in.
                    float iu = Mathf.Clamp(u, 0.03f, 0.97f), iv = Mathf.Clamp(v, 0.03f, 0.97f);
                    Vector3 du = at(iu + e, iv) - at(iu - e, iv), dv = at(iu, iv + e) - at(iu, iv - e), n = Vector3.Cross(dv, du);
                    n = n.sqrMagnitude > 1e-16f ? n / n.magnitude : Vector3.up;
                    Add(at(u, v), face == 0 ? n : -n, new Vector2(u * uvRepeat.x, v * uvRepeat.y));
                }
                for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    int a = first + y * (columns + 1) + x, b = a + columns + 1;
                    if (face == 0) { Triangle(a, b, a + 1); Triangle(a + 1, b, b + 1); }
                    else { Triangle(a, a + 1, b); Triangle(a + 1, b + 1, b); }
                }
            }
            return this;
        }

        /// <summary>Writes everything into <paramref name="mesh"/>.</summary>
        public Mesh Fill(Mesh mesh, bool withColors = false)
        {
            mesh.Clear();
            mesh.indexFormat = Points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            if (withColors) mesh.SetColors(Colors);
            mesh.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
