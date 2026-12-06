using System.Collections.Generic;
using UnityEngine;

// [기말] 코드 메시: 석조 아치 (블록 수 Inspector 노출, 면마다 정점 분할, UV, Base/Normal/AO 맵, RecalculateNormals/Tangents)
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_StoneArch : MonoBehaviour
{
    [Range(5, 41)] public int archBlockCount = 15;
    [Range(1, 12)] public int pierBlockCount = 4;
    public float openingWidth = 4.6f;
    public float openingHeight = 4.8f;
    public float ringDepth = 0.55f;
    public float frontThickness = 0.35f;
    public float gap = 0.025f;
    public float jitter = 0.04f;
    public float uvScale = 0.9f;
    public int seed = 3;
    public Final_Landscape landscape;
    public float embed = 0.6f;

    System.Random rng;
    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    List<Vector3> v;
    List<Vector2> uv;
    List<int> tri;

    void OnEnable() { Build(); }
    void OnValidate() { if (isActiveAndEnabled) Build(); }

    [ContextMenu("Rebuild Arch")]
    public void Build()
    {
        rng = new System.Random(seed);
        v = new List<Vector3>(); uv = new List<Vector2>(); tri = new List<int>();
        if (landscape == null) landscape = FindAnyObjectByType<Final_Landscape>();
        if (landscape != null) landscape.EnsureReady();

        float r = openingWidth * 0.5f;
        float spring = Mathf.Max(0.2f, openingHeight - r);
        float rOut = r + ringDepth;

        int n = Mathf.Max(3, archBlockCount | 1);
        for (int i = 0; i < n; i++)
        {
            float a0 = Mathf.PI * (1f - i / (float)n);
            float a1 = Mathf.PI * (1f - (i + 1) / (float)n);
            bool key = i == n / 2;
            float outR = rOut + (key ? 0.12f : R(-0.03f, 0.05f));
            float inR = r - (key ? 0.06f : 0f);
            float ga = gap / r;
            Vector2 c = new Vector2(0f, spring);
            Vector2 i0 = c + Dir(a0 - ga) * inR, i1 = c + Dir(a1 + ga) * inR;
            Vector2 o0 = c + Dir(a0 - ga) * outR, o1 = c + Dir(a1 + ga) * outR;
            AddBlock(i0, i1, o1, o0, key ? 0.08f : R(-jitter, jitter));
        }

        for (int side = -1; side <= 1; side += 2)
        {
            float y = 0f;
            for (int k = 0; k < pierBlockCount; k++)
            {
                float h = spring / pierBlockCount;
                float y0 = y + (k == 0 ? 0f : gap * 0.5f);
                float y1 = y + h - gap * 0.5f;
                float wide = (k % 2 == 0) ? ringDepth + 0.18f : ringDepth;
                float xIn = side * r, xOut = side * (r + wide);
                Vector2 p0 = new Vector2(xIn, y0), p1 = new Vector2(xIn, y1), p2 = new Vector2(xOut, y1), p3 = new Vector2(xOut, y0);
                if (side > 0) AddBlock(p0, p1, p2, p3, R(-jitter, jitter));
                else AddBlock(p1, p0, p3, p2, R(-jitter, jitter));
                y += h;
            }
        }

        var mesh = new Mesh { name = "StoneArch", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    static Vector2 Dir(float a) { return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

    float BackZ(Vector2 p)
    {
        if (landscape == null) return frontThickness + embed;
        Vector3 w = transform.TransformPoint(new Vector3(p.x, p.y, 0f));
        Vector3 surf = landscape.CliffPoint(w.x, Mathf.Max(0f, w.y - landscape.transform.position.y));
        float local = transform.InverseTransformPoint(new Vector3(w.x, w.y, surf.z)).z;
        return Mathf.Max(frontThickness, local + embed);
    }

    void AddBlock(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float protrude)
    {
        float zf = -protrude;
        float bev = 0.035f;
        Vector2 center = (a + b + c + d) * 0.25f;
        Vector2[] q = { a, b, c, d };
        Vector2[] qi = new Vector2[4];
        for (int k = 0; k < 4; k++) qi[k] = q[k] + (center - q[k]).normalized * bev * 1.4f;

        float[] zb = new float[4];
        for (int k = 0; k < 4; k++) zb[k] = BackZ(q[k]);

        Vector2 off = new Vector2(R(0f, 1f), R(0f, 1f));
        blockCenter = new Vector3(center.x, center.y, (zf + (zb[0] + zb[1] + zb[2] + zb[3]) * 0.25f) * 0.5f);

        Vector3 F(Vector2 p, float z) { return new Vector3(p.x, p.y, z); }

        Quad(F(qi[0], zf), F(qi[1], zf), F(qi[2], zf), F(qi[3], zf), Vector3.back, off);
        for (int k = 0; k < 4; k++)
        {
            int m = (k + 1) % 4;
            Quad(F(q[k], zf + bev), F(q[m], zf + bev), F(qi[m], zf), F(qi[k], zf), Vector3.back, off);
            Quad(F(q[m], zf + bev), F(q[k], zf + bev), F(q[k], zb[k]), F(q[m], zb[m]), Vector3.zero, off);
        }
        Quad(F(q[3], zb[3]), F(q[2], zb[2]), F(q[1], zb[1]), F(q[0], zb[0]), Vector3.forward, off);
    }

    Vector3 blockCenter;

    void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 hint, Vector2 off)
    {
        Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
        if (Vector3.Dot(n, (p0 + p1 + p2 + p3) * 0.25f - blockCenter) < 0f)
        {
            Vector3 tmp = p1; p1 = p3; p3 = tmp;
            n = -n;
        }
        Vector3 t = (p1 - p0).normalized;
        Vector3 bt = Vector3.Cross(n, t);
        int s = v.Count;
        Vector3[] ps = { p0, p1, p2, p3 };
        foreach (var p in ps)
        {
            v.Add(p);
            Vector3 d = p - p0;
            uv.Add(new Vector2(Vector3.Dot(d, t), Vector3.Dot(d, bt)) * uvScale + off);
        }
        tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);
        tri.Add(s); tri.Add(s + 2); tri.Add(s + 3);
    }
}
