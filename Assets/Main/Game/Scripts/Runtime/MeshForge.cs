using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Runtime
{
    public enum Finish
    {
        Matte = 0,
        Metal = 1,
        Glow = 2
    }

    /// <summary>
    /// Builds faceted low-poly models in code. All shapes go into one mesh with at most three
    /// submeshes, so a whole station costs a couple of draw calls.
    /// </summary>
    public sealed class MeshForge
    {
        private static readonly Vector3[] Ring = new Vector3[64];

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int>[] _triangles = { new List<int>(), new List<int>(), new List<int>() };

        private Vector2 _uv;
        private int _finish;

        /// <summary>Local space of the shapes that follow.</summary>
        public Matrix4x4 Matrix = Matrix4x4.identity;

        public MeshForge Paint(Color color, Finish finish = Finish.Matte)
        {
            _uv = Palette.Uv(color);
            _finish = (int)finish;
            return this;
        }

        public MeshForge At(Vector3 position, float yaw = 0f)
        {
            Matrix = Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            return this;
        }

        public MeshForge At(Vector3 position, Quaternion rotation)
        {
            Matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
            return this;
        }

        // ----- faces -----

        /// <summary>One flat triangle, turned so that it faces away from <paramref name="inside"/>.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            a = Matrix.MultiplyPoint3x4(a);
            b = Matrix.MultiplyPoint3x4(b);
            c = Matrix.MultiplyPoint3x4(c);
            inside = Matrix.MultiplyPoint3x4(inside);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            n.Normalize();

            var tris = _triangles[_finish];
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            for (int k = 0; k < 3; k++)
            {
                _normals.Add(n);
                _uvs.Add(_uv);
                tris.Add(i + k);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Tri(a, b, c, inside);
            Tri(a, c, d, inside);
        }

        // ----- solids -----

        public MeshForge Box(Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            Vector3 x = q * new Vector3(size.x * 0.5f, 0f, 0f);
            Vector3 y = q * new Vector3(0f, size.y * 0.5f, 0f);
            Vector3 z = q * new Vector3(0f, 0f, size.z * 0.5f);
            Face(center, x, y, z); Face(center, -x, y, z);
            Face(center, y, x, z); Face(center, -y, x, z);
            Face(center, z, x, y); Face(center, -z, x, y);
            return this;
        }

        private void Face(Vector3 center, Vector3 n, Vector3 u, Vector3 v) =>
            Quad(center + n - u - v, center + n + u - v, center + n + u + v, center + n - u + v, center);

        /// <summary>Box with chamfered edges, which catch the light.</summary>
        public MeshForge Bevel(Vector3 center, Vector3 size, float bevel, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            Vector3 P(float x, float y, float z) => center + q * new Vector3(x, y, z);

            for (int s = -1; s <= 1; s += 2)
            {
                Quad(P(s * h.x, b - h.y, b - h.z), P(s * h.x, h.y - b, b - h.z), P(s * h.x, h.y - b, h.z - b), P(s * h.x, b - h.y, h.z - b), center);
                Quad(P(b - h.x, s * h.y, b - h.z), P(h.x - b, s * h.y, b - h.z), P(h.x - b, s * h.y, h.z - b), P(b - h.x, s * h.y, h.z - b), center);
                Quad(P(b - h.x, b - h.y, s * h.z), P(h.x - b, b - h.y, s * h.z), P(h.x - b, h.y - b, s * h.z), P(b - h.x, h.y - b, s * h.z), center);
                for (int t = -1; t <= 1; t += 2)
                {
                    Quad(P(b - h.x, s * h.y, t * (h.z - b)), P(h.x - b, s * h.y, t * (h.z - b)), P(h.x - b, s * (h.y - b), t * h.z), P(b - h.x, s * (h.y - b), t * h.z), center);
                    Quad(P(s * h.x, b - h.y, t * (h.z - b)), P(s * h.x, h.y - b, t * (h.z - b)), P(s * (h.x - b), h.y - b, t * h.z), P(s * (h.x - b), b - h.y, t * h.z), center);
                    Quad(P(s * h.x, t * (h.y - b), b - h.z), P(s * h.x, t * (h.y - b), h.z - b), P(s * (h.x - b), t * h.y, h.z - b), P(s * (h.x - b), t * h.y, b - h.z), center);
                    for (int u = -1; u <= 1; u += 2)
                        Tri(P(s * h.x, t * (h.y - b), u * (h.z - b)), P(s * (h.x - b), t * h.y, u * (h.z - b)), P(s * (h.x - b), t * (h.y - b), u * h.z), center);
                }
            }
            return this;
        }

        /// <summary>Cylinder, cone or funnel between two points.</summary>
        public MeshForge Tube(Vector3 from, Vector3 to, float r0, float r1, int sides = 10, bool caps = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            for (int i = 0; i <= sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                Ring[i] = u * Mathf.Cos(a) + v * Mathf.Sin(a);
            }

            Vector3 mid = (from + to) * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = from + Ring[i] * r0, b0 = from + Ring[i + 1] * r0;
                Vector3 a1 = to + Ring[i] * r1, b1 = to + Ring[i + 1] * r1;
                // The axis point keeps sharp funnels facing outwards.
                Quad(a0, b0, b1, a1, mid);
                if (!caps) continue;
                if (r0 > 0f) Tri(from, a0, b0, mid);
                if (r1 > 0f) Tri(to, a1, b1, mid);
            }
            return this;
        }

        public MeshForge Post(Vector3 foot, float height, float radius, int sides = 6) => Tube(foot, foot + Vector3.up * height, radius, radius, sides);

        /// <summary>Gable roof: a prism with its ridge along local z.</summary>
        public MeshForge Gable(Vector3 baseCenter, float width, float height, float length, float thickness = 0f)
        {
            float w = width * 0.5f, l = length * 0.5f;
            Vector3 a = baseCenter + new Vector3(-w, 0f, -l), b = baseCenter + new Vector3(w, 0f, -l), c = baseCenter + new Vector3(0f, height, -l);
            Vector3 d = baseCenter + new Vector3(-w, 0f, l), e = baseCenter + new Vector3(w, 0f, l), f = baseCenter + new Vector3(0f, height, l);
            Vector3 inside = baseCenter + Vector3.up * (height * 0.35f);
            Tri(a, b, c, inside);
            Tri(d, e, f, inside);
            Quad(a, c, f, d, inside);
            Quad(b, c, f, e, inside);
            Quad(a, b, e, d, inside);
            return this;
        }

        /// <summary>Lumpy ball: rocks, bushes, heaps.</summary>
        public MeshForge Blob(Vector3 center, Vector3 radius, float rough, int seed, int rings = 4, int sides = 7)
        {
            Vector3 P(int ring, int side)
            {
                float t = (float)ring / rings;
                float a = (side % sides) * Mathf.PI * 2f / sides + ring * 0.4f;
                float phi = t * Mathf.PI;
                bool pole = ring == 0 || ring == rings;
                float k = 1f + rough * (Hash(seed, ring, pole ? 0 : side % sides) - 0.5f) * 2f;
                return center + Vector3.Scale(radius, new Vector3(Mathf.Sin(phi) * Mathf.Cos(a), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(a))) * k;
            }

            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                    Quad(P(r, s), P(r, s + 1), P(r + 1, s + 1), P(r + 1, s), center);
            return this;
        }

        public static float Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + c * 2147483647 + 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        // ----- output -----

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);

            int used = 0;
            foreach (var t in _triangles) if (t.Count > 0) used++;
            mesh.subMeshCount = used;
            int sub = 0;
            foreach (var t in _triangles) if (t.Count > 0) mesh.SetTriangles(t, sub++);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Turns everything forged so far into an object and starts over.</summary>
        public Transform Build(string name, Transform parent, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnedMesh));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = ToMesh(name);

            var kit = VisualKit.Instance;
            var materials = new List<Material>(3);
            if (_triangles[0].Count > 0) materials.Add(kit.matte);
            if (_triangles[1].Count > 0) materials.Add(kit.metal);
            if (_triangles[2].Count > 0) materials.Add(kit.glow);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials.ToArray();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            Palette.Flush();
            Clear();
            return go.transform;
        }

        public void Clear()
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            foreach (var t in _triangles) t.Clear();
            Matrix = Matrix4x4.identity;
        }
    }
}
