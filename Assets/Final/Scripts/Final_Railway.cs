using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class Final_Railway : MonoBehaviour
{
    public float length = 28f;
    public float railSpacing = 1.0f;
    public float sleeperSpacing = 0.7f;

    [Header("Curve")]
    public float curveAmount = 3f;
    public float curveStart = 0.25f;
    public float curveEnd = 0.75f;
    public int railSegments = 80;

    [Header("Materials")]
    public Material railMaterial;
    public Material sleeperMaterial;
    public Material ballastMaterial;

    void OnEnable() { BuildRailway(); }

    public Vector3 CenterPoint(float z)
    {
        float t = Mathf.InverseLerp(-length * 0.5f, length * 0.5f, z);
        float u = Mathf.Clamp01(Mathf.InverseLerp(curveStart, curveEnd, t));
        return new Vector3(curveAmount * (u * u * (3f - 2f * u)), 0f, z);
    }

    public Vector3 Tangent(float z)
    {
        const float step = 0.05f;
        return (CenterPoint(z + step) - CenterPoint(z - step)).normalized;
    }

    public float RailTop { get { return 0.10f + 0.14f; } }

    [ContextMenu("Build Railway")]
    public void BuildRailway()
    {
        ClearRailway();

        GameObject root = new GameObject("GeneratedRailway");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);

        MakeObject(root.transform, "Rails", BuildRails(), railMaterial);
        MakeObject(root.transform, "Sleepers", BuildSleepers(), sleeperMaterial);
        MakeObject(root.transform, "Ballast", BuildBallast(), ballastMaterial);
    }

    static readonly Vector2[] RailProfile =
    {
        new Vector2(-0.055f, 0f), new Vector2(0.055f, 0f), new Vector2(0.055f, 0.012f),
        new Vector2(0.010f, 0.030f), new Vector2(0.010f, 0.100f), new Vector2(0.030f, 0.108f),
        new Vector2(0.030f, 0.140f), new Vector2(-0.030f, 0.140f), new Vector2(-0.030f, 0.108f),
        new Vector2(-0.010f, 0.100f), new Vector2(-0.010f, 0.030f), new Vector2(-0.055f, 0.012f),
    };

    Mesh BuildRails()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        int segs = Mathf.Max(2, railSegments);
        int n = RailProfile.Length;
        float baseY = 0.10f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int e = 0; e < n; e++)
            {
                Vector2 a = RailProfile[e], b = RailProfile[(e + 1) % n];
                float edgeLen = (b - a).magnitude;
                int s0 = v.Count;
                float dist = 0f;
                for (int i = 0; i <= segs; i++)
                {
                    float z = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)segs);
                    Vector3 c = CenterPoint(z);
                    Vector3 tan = Tangent(z);
                    Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                    if (i > 0) dist += (c - CenterPoint(Mathf.Lerp(-length * 0.5f, length * 0.5f, (i - 1) / (float)segs))).magnitude;
                    Vector3 o = c + right * (side * railSpacing * 0.5f);
                    v.Add(o + right * a.x + Vector3.up * (baseY + a.y)); uv.Add(new Vector2(0f, dist));
                    v.Add(o + right * b.x + Vector3.up * (baseY + b.y)); uv.Add(new Vector2(edgeLen * 6f, dist));
                }
                for (int i = 0; i < segs; i++)
                {
                    int p = s0 + i * 2, q = p + 2;
                    t.Add(p); t.Add(q); t.Add(p + 1);
                    t.Add(p + 1); t.Add(q); t.Add(q + 1);
                }
            }
        }
        return Finish("Rails", v, uv, t);
    }

    Mesh BuildSleepers()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        var rng = new System.Random(77);
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        int count = Mathf.FloorToInt(length / sleeperSpacing);
        for (int i = 0; i <= count; i++)
        {
            float z = -length * 0.5f + i * sleeperSpacing + R(-0.04f, 0.04f);
            Vector3 c = CenterPoint(z);
            Quaternion rot = Quaternion.LookRotation(Tangent(z)) * Quaternion.Euler(R(-1f, 1f), R(-3f, 3f), R(-1.5f, 1.5f));
            Vector3 size = new Vector3(railSpacing + 0.55f + R(-0.05f, 0.05f), 0.11f, 0.2f + R(-0.02f, 0.02f));
            Vector3 center = c + Vector3.up * (0.045f + R(-0.012f, 0.008f));
            Vector2 uvOffset = new Vector2(R(0f, 1f), R(0f, 1f));
            AddBox(v, uv, t, center, rot, size, uvOffset);
        }
        return Finish("Sleepers", v, uv, t);
    }

    void AddBox(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 c, Quaternion rot, Vector3 s, Vector2 off)
    {
        Vector3 h = s * 0.5f;
        Vector3[] n = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        foreach (var nn in n)
        {
            Vector3 a1 = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 a2 = Vector3.Cross(nn, a1);
            float e1 = Vector3.Scale(a1, h).magnitude, e2 = Vector3.Scale(a2, h).magnitude;
            float en = Vector3.Scale(nn, h).magnitude;
            int s0 = v.Count;
            for (int k = 0; k < 4; k++)
            {
                float sx = (k == 0 || k == 3) ? -1f : 1f;
                float sy = (k < 2) ? -1f : 1f;
                Vector3 p = nn * en + a1 * (sx * e1) + a2 * (sy * e2);
                v.Add(c + rot * p);
                uv.Add(new Vector2((sx * e1 + e1) * 0.6f + off.x, (sy * e2 + e2) * 0.6f + off.y));
            }
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
            t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3);
        }
    }

    Mesh BuildBallast()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        int segs = Mathf.Max(2, railSegments);
        float top = railSpacing * 0.5f + 0.5f, bottom = top + 0.45f;
        Vector2[] prof = { new Vector2(-bottom, -0.12f), new Vector2(-top, 0.03f), new Vector2(top, 0.03f), new Vector2(bottom, -0.12f) };
        float[] ucoord = { 0f, 0.5f, 0.5f + top * 2f, 1f + top * 2f };
        for (int i = 0; i <= segs; i++)
        {
            float z = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)segs);
            Vector3 c = CenterPoint(z);
            Vector3 tan = Tangent(z);
            Vector3 right = new Vector3(tan.z, 0f, -tan.x);
            for (int k = 0; k < prof.Length; k++)
            {
                v.Add(c + right * prof[k].x + Vector3.up * prof[k].y);
                uv.Add(new Vector2(ucoord[k] * 2.2f, z * 2.2f));
            }
        }
        int w = prof.Length;
        for (int i = 0; i < segs; i++)
            for (int k = 0; k < w - 1; k++)
            {
                int a = i * w + k, b = a + w;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        return Finish("Ballast", v, uv, t);
    }

    Mesh Finish(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    void MakeObject(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        if (mat != null) r.sharedMaterial = mat;
    }

    [ContextMenu("Clear Railway")]
    public void ClearRailway()
    {
        Transform old = transform.Find("GeneratedRailway");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedRailway");
        }
    }
}
