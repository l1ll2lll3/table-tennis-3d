using System.Collections.Generic;
using UnityEngine;

/// <summary>Smooth meshes made from rings stacked along y.</summary>
static class Shapes
{
    /// <summary>rings: height, half width, half depth, and how far the ring is moved forward.</summary>
    public static Mesh Loft(string name, int around, params Vector4[] rings)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        foreach (var r in rings)
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2 / around;
                v.Add(new Vector3(Mathf.Cos(a) * r.y, r.x, Mathf.Sin(a) * r.z + r.w));
            }
        for (int n = 0; n + 1 < rings.Length; n++)
            for (int i = 0; i < around; i++)
            {
                int a = n * around + i, b = n * around + (i + 1) % around, c = a + around, d = b + around;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        foreach (int end in new[] { 0, rings.Length - 1 })
        {
            int mid = v.Count;
            v.Add(new Vector3(0, rings[end].x, rings[end].w));
            for (int i = 0; i < around; i++)
            {
                int a = end * around + i, b = end * around + (i + 1) % around;
                t.AddRange(end == 0 ? new[] { mid, a, b } : new[] { mid, b, a });
            }
        }
        var m = new Mesh { name = name };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A limb with round ends. bulge: how much thicker it is a third of the way.</summary>
    public static Mesh Limb(string name, float length, float from, float to, float bulge = 0)
    {
        var rings = new List<Vector4>();
        for (int i = 0; i <= 5; i++) { float a = i / 5f * Mathf.PI / 2; rings.Add(new Vector4(-Mathf.Cos(a) * from, Mathf.Sin(a) * from + 1e-4f, Mathf.Sin(a) * from + 1e-4f, 0)); }
        for (int i = 1; i < 10; i++)
        {
            float s = i / 10f, r = Mathf.Lerp(from, to, s) + bulge * Mathf.Exp(-Mathf.Pow((s - .33f) / .2f, 2));
            rings.Add(new Vector4(s * length, r, r, -bulge * .6f * Mathf.Exp(-Mathf.Pow((s - .33f) / .2f, 2))));
        }
        for (int i = 0; i <= 5; i++) { float a = i / 5f * Mathf.PI / 2; rings.Add(new Vector4(length + Mathf.Sin(a) * to, Mathf.Cos(a) * to + 1e-4f, Mathf.Cos(a) * to + 1e-4f, 0)); }
        return Loft(name, 20, rings.ToArray());
    }

    public static Mesh Egg(string name, float x, float y, float z, float from = -1, float to = 1)
    {
        var rings = new List<Vector4>();
        for (int i = 0; i <= 16; i++)
        {
            float h = Mathf.Sin(Mathf.Lerp(Mathf.Asin(from), Mathf.Asin(to), i / 16f)), r = Mathf.Sqrt(Mathf.Max(1e-5f, 1 - h * h));
            rings.Add(new Vector4(h * y, r * x, r * z, 0));
        }
        return Loft(name, 24, rings.ToArray());
    }
}
