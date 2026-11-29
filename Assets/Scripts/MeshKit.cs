using System.Collections.Generic;
using UnityEngine;

namespace Cove
{
    /// Procedural meshes: a rounded toy block, a quad, a thin ring, a subdivided plane.
    public static class MeshKit
    {
        static Mesh block, quad, ring, sphere, cube, plane, cylinder;

        public static Mesh Block => block ? block : block = MakeRoundedCube(4, 0.12f);
        public static Mesh Quad => quad ? quad : quad = MakeQuad();
        public static Mesh Ring => ring ? ring : ring = MakeTorus(0.5f, 0.06f, 40, 8);
        public static Mesh Sphere => sphere ? sphere : sphere = Builtin(PrimitiveType.Sphere);
        public static Mesh Cube => cube ? cube : cube = Builtin(PrimitiveType.Cube);
        public static Mesh Cylinder => cylinder ? cylinder : cylinder = Builtin(PrimitiveType.Cylinder);
        public static Mesh Plane => plane ? plane : plane = MakePlane(160, 120f);

        static Mesh Builtin(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return m;
        }

        public static GameObject Obj(string name, Transform parent, Mesh mesh, Material mat, Vector3 lpos, Vector3 lscale, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos;
            go.transform.localScale = lscale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            return go;
        }

        /// Unit cube (-0.5..0.5) with rounded edges of radius r, n quads per face edge.
        static Mesh MakeRoundedCube(int n, float r)
        {
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            float h = 0.5f, inner = 0.5f - r;
            foreach (var f in fn)
            {
                Vector3 a = new Vector3(f.y, f.z, f.x), b = Vector3.Cross(f, a);
                int start = v.Count;
                for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    // put more vertices near the edges so the bevel is smooth
                    float s = Edge(i / (float)n), t = Edge(j / (float)n);
                    var p = f * h + a * (s - 0.5f) + b * (t - 0.5f);
                    var c = new Vector3(Mathf.Clamp(p.x, -inner, inner), Mathf.Clamp(p.y, -inner, inner), Mathf.Clamp(p.z, -inner, inner));
                    var d = p - c;
                    var nn = d.sqrMagnitude > 1e-8f ? d.normalized : f;
                    v.Add(c + nn * r); nr.Add(nn); uv.Add(new Vector2(s, t));
                }
                for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int q0 = start + i * (n + 1) + j, q1 = q0 + 1, q2 = q0 + n + 1, q3 = q2 + 1;
                    tri.Add(q0); tri.Add(q1); tri.Add(q2);
                    tri.Add(q2); tri.Add(q1); tri.Add(q3);
                }
            }
            var m = new Mesh { name = "ToyBlock" };
            m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            // make sure faces point outwards
            var tris = m.triangles; var verts = m.vertices; bool flip = false;
            { var p0 = verts[tris[0]]; var p1 = verts[tris[1]]; var p2 = verts[tris[2]]; if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2)) < 0) flip = true; }
            if (flip) { for (int i = 0; i < tris.Length; i += 3) { int k = tris[i]; tris[i] = tris[i + 1]; tris[i + 1] = k; } m.triangles = tris; }
            return m;
        }

        static float Edge(float x)
        {
            // 0..1 with extra density near both ends
            if (x <= 0f) return 0f; if (x >= 1f) return 1f;
            if (x < 0.25f) return x / 0.25f * 0.12f;
            if (x > 0.75f) return 0.88f + (x - 0.75f) / 0.25f * 0.12f;
            return 0.12f + (x - 0.25f) / 0.5f * 0.76f;
        }

        static Mesh MakeQuad()
        {
            var m = new Mesh { name = "Quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh MakePlane(int n, float size)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var nr = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                // denser near the middle
                float a = i / (float)n * 2f - 1f, b = j / (float)n * 2f - 1f;
                a = Mathf.Sign(a) * a * a; b = Mathf.Sign(b) * b * b;
                v.Add(new Vector3(a * size * 0.5f, 0, b * size * 0.5f)); uv.Add(new Vector2(i / (float)n, j / (float)n)); nr.Add(Vector3.up);
            }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                int q0 = i * (n + 1) + j, q1 = q0 + 1, q2 = q0 + n + 1, q3 = q2 + 1;
                tri.Add(q0); tri.Add(q1); tri.Add(q2); tri.Add(q2); tri.Add(q1); tri.Add(q3);
            }
            var m = new Mesh { name = "SeaPlane", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(nr); m.SetTriangles(tri, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(size, 4f, size));
            return m;
        }

        static Mesh MakeTorus(float R, float r, int seg, int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= sides; j++)
                {
                    float b = j / (float)sides * Mathf.PI * 2f;
                    var nn = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + nn * r); n.Add(nn); uv.Add(new Vector2(i / (float)seg, j / (float)sides));
                }
            }
            int w = sides + 1;
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a0 = i * w + j, a1 = (i + 1) * w + j, a2 = a0 + 1, a3 = a1 + 1;
                tri.Add(a0); tri.Add(a1); tri.Add(a2);
                tri.Add(a1); tri.Add(a3); tri.Add(a2);
            }
            var m = new Mesh { name = "Ring" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// Merges unit cubes at the given centres (scale s) into one mesh.
        public static Mesh Merge(List<Vector3> centres, float s, string name)
        {
            var src = Cube;
            var sv = src.vertices; var sn = src.normals; var st = src.triangles;
            var v = new List<Vector3>(centres.Count * sv.Length); var n = new List<Vector3>(); var tri = new List<int>();
            foreach (var c in centres)
            {
                int b = v.Count;
                for (int i = 0; i < sv.Length; i++) { v.Add(c + sv[i] * s); n.Add(sn[i]); }
                for (int i = 0; i < st.Length; i++) tri.Add(b + st[i]);
            }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
