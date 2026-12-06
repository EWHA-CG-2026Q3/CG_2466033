using System.Collections.Generic;
using UnityEngine;

// [중간→기말] ① 반복문 메시: 대나무 군락
// 중간 장면은 곧은 줄기 1개 + 큰 잎이었음 → 실제 대나무처럼 한 포기에서 여러 줄기가 바깥으로 휘며 자라는 군락으로 다시 씀
//  - 줄기마다 높이·굵기·기울기가 다르고 위로 갈수록 가늘어짐, 마디마다 살짝 볼록(반복문으로 반지름 계산)
//  - 윗부분 마디에서 잔가지가 나오고, 잔가지 끝에 길쭉한 잎(15~25cm)이 부채꼴로 달림
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_BambooMesh : MonoBehaviour
{
    public float height = 6f;
    public float radius = 0.05f;
    public int segments = 8;
    public int sections = 30;
    [Range(1, 14)] public int culmCount = 7;
    public float nodeSpacing = 0.42f;

    public Material stemMaterial;
    public Material leafMaterial;

    System.Random rng;
    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    void OnEnable()
    {
        BuildBamboo();
    }

    [ContextMenu("Rebuild Bamboo")]
    public void BuildBamboo()
    {
        if (segments < 3 || sections < 2 || height <= 0f || radius <= 0f) return;

        Transform old = transform.Find("GeneratedBamboo");
        if (old != null)
        {
            old.gameObject.SetActive(false);
            DestroyImmediate(old.gameObject);
        }

        Vector3 wp = transform.position;
        rng = new System.Random(Mathf.RoundToInt(wp.x * 91.7f) * 7919 + Mathf.RoundToInt(wp.z * 53.3f) * 6151 + culmCount);

        var culms = new MD();
        var twigs = new MD();
        var leaves = new MD();

        for (int c = 0; c < culmCount; c++)
        {
            float a = R(0f, Mathf.PI * 2f);
            float d = (c == 0) ? 0f : R(0.08f, 0.35f);
            Vector3 basePos = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            Vector3 lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(0.04f, 0.16f);
            float h = height * R(0.65f, 1.05f);
            float r = radius * R(0.75f, 1.15f) * Mathf.Lerp(0.9f, 1.1f, h / height);
            BuildCulm(culms, twigs, leaves, basePos, lean, h, r);
        }

        GetComponent<MeshFilter>().sharedMesh = culms.ToMesh("BambooCulms");
        if (stemMaterial != null) GetComponent<MeshRenderer>().sharedMaterial = stemMaterial;

        GameObject root = new GameObject("GeneratedBamboo");
        root.transform.SetParent(transform, false);
        root.hideFlags = HideFlags.DontSave;
        MakeObject(root.transform, "BambooTwigs", twigs, stemMaterial);
        MakeObject(root.transform, "BambooLeaves", leaves, leafMaterial);
    }

    // 줄기의 중심선: 위로 갈수록 바깥(lean)으로 휘어짐
    Vector3 Center(Vector3 basePos, Vector3 lean, float h, float u)
    {
        return basePos + Vector3.up * (h * u) + lean * (h * u * u);
    }

    void BuildCulm(MD culms, MD twigs, MD leaves, Vector3 basePos, Vector3 lean, float h, float r)
    {
        int rings = sections;
        int start = culms.v.Count;
        for (int j = 0; j <= rings; j++)
        {
            float u = j / (float)rings;
            float y = h * u;
            // 마디 근처에서 반지름이 살짝 커짐: 마디 간격으로 나눈 나머지로 계산
            float ph = (y % nodeSpacing) / nodeSpacing;
            float node = Mathf.Exp(-Mathf.Pow((ph - 0.02f) * 14f, 2f)) + Mathf.Exp(-Mathf.Pow((ph - 1.02f) * 14f, 2f));
            float rr = r * Mathf.Lerp(1f, 0.45f, u * u) * (1f + 0.08f * node);
            Vector3 c = Center(basePos, lean, h, u);
            for (int i = 0; i <= segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                culms.v.Add(c + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr));
                culms.uv.Add(new Vector2(i / (float)segments, u));
            }
        }
        int row = segments + 1;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < segments; i++)
            {
                int a = start + j * row + i, b = a + row;
                culms.t.Add(a); culms.t.Add(b); culms.t.Add(a + 1);
                culms.t.Add(a + 1); culms.t.Add(b); culms.t.Add(b + 1);
            }

        // 윗부분 마디마다 잔가지 1~2개
        int nodes = Mathf.FloorToInt(h / nodeSpacing);
        for (int n = 1; n < nodes; n++)
        {
            float y = n * nodeSpacing;
            float u = y / h;
            if (u < 0.42f) continue;
            int branchCount = R(0f, 1f) < 0.45f ? 2 : 1;
            for (int b = 0; b < branchCount; b++)
            {
                float az = R(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Vector3 s0 = Center(basePos, lean, h, u);
                float len = Mathf.Lerp(0.9f, 0.35f, (u - 0.42f) / 0.58f) * R(0.7f, 1.1f);
                Vector3 s1 = s0 + dir * len + Vector3.up * len * R(0.25f, 0.6f);
                AddTwig(twigs, s0, s1, r * 0.22f);

                // 잔가지를 따라 잎 다발
                int leafCount = Mathf.RoundToInt(R(5f, 9f));
                for (int k = 0; k < leafCount; k++)
                {
                    float t = Mathf.Lerp(0.45f, 1f, k / (float)Mathf.Max(1, leafCount - 1));
                    Vector3 lp = Vector3.Lerp(s0, s1, t);
                    float spread = R(-70f, 70f);
                    Vector3 ld = Quaternion.AngleAxis(spread, Vector3.up) * dir;
                    ld = (ld + Vector3.down * R(0.1f, 0.6f)).normalized;
                    AddLeaf(leaves, lp, ld, R(0.16f, 0.26f), R(0.022f, 0.032f));
                }
            }
        }
    }

    void AddTwig(MD md, Vector3 a, Vector3 b, float r)
    {
        Vector3 t = (b - a).normalized;
        Vector3 b1 = Vector3.Cross(t, Vector3.up);
        if (b1.sqrMagnitude < 1e-4f) b1 = Vector3.right;
        b1.Normalize();
        Vector3 b2 = Vector3.Cross(t, b1);
        int s = md.v.Count;
        for (int e = 0; e < 2; e++)
            for (int k = 0; k <= 4; k++)
            {
                float ang = k * Mathf.PI * 0.5f;
                float rr = e == 0 ? r : r * 0.4f;
                md.v.Add((e == 0 ? a : b) + (b1 * Mathf.Cos(ang) + b2 * Mathf.Sin(ang)) * rr);
                md.uv.Add(new Vector2(k / 4f, e));
            }
        for (int k = 0; k < 4; k++)
        {
            int i0 = s + k, i1 = i0 + 5;
            md.t.Add(i0); md.t.Add(i0 + 1); md.t.Add(i1);
            md.t.Add(i0 + 1); md.t.Add(i1 + 1); md.t.Add(i1);
        }
    }

    // 창 모양 잎: 주맥을 따라 4칸, 양쪽 가장자리, 끝으로 갈수록 처짐
    void AddLeaf(MD md, Vector3 p, Vector3 dir, float len, float wid)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
        side.Normalize();
        int steps = 4;
        int s0 = md.v.Count;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float w = wid * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) * (1f - 0.15f * u);
            Vector3 c = p + dir * (len * u) + Vector3.down * (len * 0.35f * u * u);
            md.v.Add(c - side * w); md.uv.Add(new Vector2(u, 0f));
            md.v.Add(c + Vector3.up * wid * 0.25f); md.uv.Add(new Vector2(u, 0.5f));
            md.v.Add(c + side * w); md.uv.Add(new Vector2(u, 1f));
        }
        for (int i = 0; i < steps; i++)
        {
            int a = s0 + i * 3, b = a + 3;
            md.t.Add(a); md.t.Add(b); md.t.Add(a + 1);
            md.t.Add(a + 1); md.t.Add(b); md.t.Add(b + 1);
            md.t.Add(a + 1); md.t.Add(b + 1); md.t.Add(a + 2);
            md.t.Add(a + 2); md.t.Add(b + 1); md.t.Add(b + 2);
        }
    }

    void MakeObject(Transform parent, string name, MD md, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = md.ToMesh(name);
        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
    }

    class MD
    {
        public List<Vector3> v = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int> t = new List<int>();
        public Mesh ToMesh(string name)
        {
            var m = new Mesh();
            m.name = name;
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
