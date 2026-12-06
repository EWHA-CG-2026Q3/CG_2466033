using System.Collections.Generic;
using UnityEngine;

public static class Final_BananaBunch
{
    static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>();

    public static Mesh Get(int seed)
    {
        Mesh m;
        if (cache.TryGetValue(seed, out m) && m != null) return m;
        m = Build(seed);
        cache[seed] = m;
        return m;
    }

    public static Mesh Build(int seed)
    {
        var rng = new System.Random(seed * 7349 + 11);
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var t = new List<int>();
        float green = R(0f, 1f);
        Color baseCol = Color.Lerp(new Color(0.16f, 0.32f, 0.05f, 1f), new Color(0.32f, 0.42f, 0.08f, 1f), green);

        int hands = Mathf.RoundToInt(R(6f, 8f));
        float stalkLen = 0.1f + hands * 0.06f;
        Tube(v, c, uv, t, Vector3.down * (stalkLen * 0.5f + 0.02f), Vector3.up, stalkLen + 0.12f, 0.025f, 0.02f, 6,
            new Color(0.22f, 0.3f, 0.1f, 1f), 0f);

        float az = R(0f, 6.28f);
        for (int h = 0; h < hands; h++)
        {
            float y = -stalkLen * 0.5f + (h + 0.5f) / hands * stalkLen;
            az += 2.3f;
            int fingers = Mathf.RoundToInt(R(12f, 16f));
            float span = R(1.6f, 2.1f);
            float scale = Mathf.Lerp(1.05f, 0.82f, h / (float)hands);
            for (int f = 0; f < fingers; f++)
            {
                float row = f % 2;
                float a = az + (f / (float)(fingers - 1) - 0.5f) * span;
                Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 basePos = new Vector3(0f, y, 0f) + outDir * (0.03f + row * 0.012f);
                Color fc = baseCol * R(0.9f, 1.1f); fc.a = 1f;
                Finger(v, c, uv, t, basePos, outDir, 0.18f * scale * R(0.92f, 1.06f), 0.019f * scale, fc, R);
            }
        }

        var mesh = new Mesh { name = "BananaBunch_" + seed, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    static void Finger(List<Vector3> v, List<Color> c, List<Vector2> uv, List<int> t,
        Vector3 p0, Vector3 outDir, float len, float r, Color col, System.Func<float, float, float> R)
    {
        Vector3 p1 = p0 + outDir * (len * 0.55f) + Vector3.down * (len * 0.05f);
        Vector3 p2 = p0 + outDir * (len * 0.75f) + Vector3.up * (len * 0.55f);
        const int steps = 7, sides = 5;
        int s0 = v.Count;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector3 pos = (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
            Vector3 tan = (2 * (1 - u) * (p1 - p0) + 2 * u * (p2 - p1)).normalized;
            Vector3 a = Vector3.Cross(tan, Vector3.up).normalized;
            if (a.sqrMagnitude < 0.01f) a = Vector3.right;
            Vector3 b = Vector3.Cross(tan, a);
            float rad = r * (u < 0.12f ? Mathf.Lerp(0.45f, 1f, u / 0.12f) : u > 0.88f ? Mathf.Lerp(1f, 0.35f, (u - 0.88f) / 0.12f) : 1f);
            Color cc = u > 0.93f ? new Color(0.08f, 0.07f, 0.04f, 1f) : u < 0.08f ? new Color(0.25f, 0.3f, 0.12f, 1f) : col;
            for (int k = 0; k < sides; k++)
            {
                float ang = k * Mathf.PI * 2f / sides;
                v.Add(pos + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * rad);
                c.Add(cc);
                uv.Add(new Vector2(k / (float)sides, u));
            }
        }
        for (int i = 0; i < steps; i++)
            for (int k = 0; k < sides; k++)
            {
                int a0 = s0 + i * sides + k, a1 = s0 + i * sides + (k + 1) % sides;
                t.Add(a0); t.Add(a1); t.Add(a0 + sides);
                t.Add(a1); t.Add(a1 + sides); t.Add(a0 + sides);
            }
        int tip = v.Count; v.Add(p2 + (p2 - p1).normalized * r * 0.3f); c.Add(new Color(0.08f, 0.07f, 0.04f, 1f)); uv.Add(new Vector2(0.5f, 1f));
        int last = s0 + steps * sides;
        for (int k = 0; k < sides; k++) { t.Add(last + k); t.Add(last + (k + 1) % sides); t.Add(tip); }
    }

    static void Tube(List<Vector3> v, List<Color> c, List<Vector2> uv, List<int> t,
        Vector3 start, Vector3 dir, float len, float r0, float r1, int sides, Color col, float bend)
    {
        Vector3 a = Vector3.Cross(dir, Vector3.forward).normalized;
        if (a.sqrMagnitude < 0.01f) a = Vector3.right;
        Vector3 b = Vector3.Cross(dir, a);
        int s0 = v.Count;
        const int steps = 4;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector3 pos = start + dir * (len * u);
            float rad = Mathf.Lerp(r0, r1, u);
            for (int k = 0; k < sides; k++)
            {
                float ang = k * Mathf.PI * 2f / sides;
                v.Add(pos + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * rad);
                c.Add(col); uv.Add(new Vector2(k / (float)sides, u));
            }
        }
        for (int i = 0; i < steps; i++)
            for (int k = 0; k < sides; k++)
            {
                int a0 = s0 + i * sides + k, a1 = s0 + i * sides + (k + 1) % sides;
                t.Add(a0); t.Add(a0 + sides); t.Add(a1);
                t.Add(a1); t.Add(a0 + sides); t.Add(a1 + sides);
            }
    }
}
