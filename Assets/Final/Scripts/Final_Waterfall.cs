using System.Collections.Generic;
using UnityEngine;

// [기말] ⑥ 곡면 메시: 두 3차 Bézier 곡선(왼쪽·오른쪽 물줄기 가장자리) 사이를 Loft한 곡면, 제어점이 시간에 따라 흔들림
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_Waterfall : MonoBehaviour
{
    public Vector3 p0 = new Vector3(0f, 10.55f, 2.3f);
    public Vector3 p1 = new Vector3(0f, 10.65f, 0f);
    public Vector3 p2 = new Vector3(0f, 6f, -1.4f);
    public Vector3 p3 = new Vector3(0f, -0.35f, -1.6f);
    public float topWidth = 2.0f;
    public float bottomWidth = 2.9f;
    public float bulge = 0.18f;
    [Range(4, 40)] public int across = 14;
    [Range(8, 120)] public int along = 48;
    public float wobble = 0.12f;
    public float wobbleSpeed = 1.3f;

    Mesh mesh;
    Vector3[] verts;

    void OnEnable() { Build(0f); }
    void OnValidate() { if (isActiveAndEnabled) Build(0f); }

    void Update()
    {
        if (Application.isPlaying) Build(Time.time);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    public void Build(float time)
    {
        int nx = across + 1, ny = along + 1;
        bool fresh = mesh == null || verts == null || verts.Length != nx * ny;
        if (fresh)
        {
            mesh = new Mesh { name = "Waterfall", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            verts = new Vector3[nx * ny];
        }

        Vector3 side = Vector3.right;
        float w1 = Mathf.Sin(time * wobbleSpeed) * wobble;
        float w2 = Mathf.Sin(time * wobbleSpeed * 1.37f + 1.3f) * wobble;
        float w3 = Mathf.Sin(time * wobbleSpeed * 0.71f + 2.1f) * wobble;

        Vector3 l0 = p0 - side * topWidth * 0.5f, r0 = p0 + side * topWidth * 0.5f;
        Vector3 l1 = p1 - side * topWidth * 0.52f + new Vector3(w1, 0f, w2), r1 = p1 + side * topWidth * 0.52f + new Vector3(w2, 0f, w1);
        Vector3 l2 = p2 - side * bottomWidth * 0.45f + new Vector3(-w3, 0f, w1 * 2f), r2 = p2 + side * bottomWidth * 0.45f + new Vector3(w3, 0f, w2 * 2f);
        Vector3 l3 = p3 - side * bottomWidth * 0.5f, r3 = p3 + side * bottomWidth * 0.5f;

        for (int j = 0; j < ny; j++)
        {
            float t = j / (float)along;
            Vector3 L = Bezier(l0, l1, l2, l3, t);
            Vector3 R = Bezier(r0, r1, r2, r3, t);
            Vector3 tan = (Bezier(l0, l1, l2, l3, Mathf.Min(1f, t + 0.01f)) - Bezier(l0, l1, l2, l3, Mathf.Max(0f, t - 0.01f))).normalized;
            Vector3 n = Vector3.Cross(side, tan).normalized;
            for (int i = 0; i < nx; i++)
            {
                float s = i / (float)across;
                float ripple = Mathf.Sin(s * 9f + t * 14f - time * 6f) * 0.02f * t;
                verts[j * nx + i] = Vector3.Lerp(L, R, s) + n * (Mathf.Sin(Mathf.PI * s) * bulge + ripple);
            }
        }

        mesh.vertices = verts;
        if (fresh)
        {
            var uv = new Vector2[nx * ny];
            var col = new Color[nx * ny];
            var tri = new List<int>();
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float s = i / (float)across, t = j / (float)along;
                    uv[j * nx + i] = new Vector2(s, t);
                    float edge = Mathf.Clamp01(Mathf.Min(s, 1f - s) * 7f);
                    float top = Mathf.Clamp01(t * 25f);
                    float foam = Mathf.Clamp01((t - 0.82f) * 6f) + Mathf.Clamp01((0.12f - t) * 8f);
                    col[j * nx + i] = new Color(1f, foam, 0f, edge * top);
                }
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = j * nx + i, b = a + nx;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            mesh.uv = uv;
            mesh.colors = col;
            mesh.SetTriangles(tri, 0);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
