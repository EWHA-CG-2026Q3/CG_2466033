using System.Collections.Generic;
using UnityEngine;

// [중간→기말] ① 반복문 메시: 바나나 나무
// 중간 장면의 바나나 나무(얇은 잎 9장)를 레퍼런스(극장판 정글 장면)에 맞게 다시 씀
//  - 위로 갈수록 가늘어지는 헛줄기(위가 벌어지는 잎집 포함)
//  - 잎: 주맥 곡선을 따라 양쪽 잎몸을 만들고, 가장자리에서 주맥 쪽으로 찢어진 틈(V자)을 반복문으로 냄
//        오래된 아래 잎일수록 더 처지고 더 많이 찢어지고 누렇게(정점 색)
//  - 송이: 꽃대가 밖으로 나왔다가 아래로 처지고, 손(hand)마다 바나나가 위로 휘어 오름, 끝에 자주색 꽃봉오리
//  - 같은 나무라도 위치(seed)에 따라 잎 방향·처짐·찢어짐·송이 유무가 달라짐
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_BananaTreeMesh : MonoBehaviour
{
    [Header("Banana Plant")]
    public float height = 4.5f;
    public float radius = 0.2f;
    [Range(5, 16)] public int leafCount = 12;
    public float leafLength = 2.4f;
    public float leafWidth = 0.55f;
    [Range(0f, 1f)] public float bunchChance = 0.65f;
    [Range(8, 40)] public int leafSteps = 26;

    [Header("Materials")]
    public Material stemMaterial;
    public Material leafMaterial;
    public Material fruitMaterial;

    System.Random rng;

    void OnEnable()
    {
        BuildBanana();
    }

    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    [ContextMenu("Rebuild Banana")]
    public void BuildBanana()
    {
        if (height <= 0f || radius <= 0f || leafLength <= 0f || leafWidth <= 0f) return;

        Transform old = transform.Find("GeneratedBanana");
        if (old != null)
        {
            old.gameObject.SetActive(false);
            DestroyImmediate(old.gameObject);
        }

        MeshFilter filter = GetComponent<MeshFilter>();
        Mesh previous = filter.sharedMesh;
        if (previous != null && previous.name == "BananaTrunk")
        {
            filter.sharedMesh = null;
            DestroyImmediate(previous);
        }

        Vector3 p = transform.position;
        int seed = Mathf.RoundToInt(p.x * 73.1f) * 7919 + Mathf.RoundToInt(p.z * 37.7f) * 104729 + leafCount;
        rng = new System.Random(seed);

        CreateTrunk();

        GameObject root = new GameObject("GeneratedBanana");
        root.transform.SetParent(transform, false);
        root.hideFlags = HideFlags.DontSave;

        var leaf = new MeshData();
        var stalk = new MeshData();

        int count = Mathf.Clamp(leafCount, 5, 16);
        Vector3 crown = new Vector3(0.06f, height, 0f);

        for (int i = 0; i < count; i++)
        {
            float age = 1f - i / (float)(count - 1);        // 1 = 가장 오래된(아래) 잎
            float az = (i * 137.5f + R(-15f, 15f)) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));

            Vector3 baseP = crown + Vector3.up * Mathf.Lerp(0.1f, -0.35f, age) + dir * radius * 0.4f;
            float elev = Mathf.Lerp(72f, 28f, age) + R(-6f, 6f);
            Vector3 petDir = (dir * Mathf.Cos(elev * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elev * Mathf.Deg2Rad)).normalized;
            float petLen = R(0.35f, 0.55f);
            Vector3 bladeStart = baseP + petDir * petLen;

            AddTube(stalk, baseP, bladeStart, radius * 0.22f, radius * 0.1f, 6, new Color(0.9f, 0.95f, 0.85f, 1f));

            float len = leafLength * Mathf.Lerp(0.85f, 1.05f, age) * R(0.9f, 1.1f);
            float wid = leafWidth * R(0.9f, 1.1f);
            float droop = Mathf.Lerp(0.15f, 0.75f, age) + R(-0.05f, 0.1f);
            int tears = Mathf.RoundToInt(Mathf.Lerp(0f, 6f, age * age) + R(0f, 2.5f));
            Color tint = Color.Lerp(Color.white, new Color(0.95f, 0.86f, 0.62f, 1f), age * age * 0.8f);
            if (i == 0 && R(0f, 1f) < 0.6f) tint = new Color(0.78f, 0.62f, 0.36f, 1f);   // 마른 잎 한 장

            AddLeaf(leaf, bladeStart, dir, elev, len, wid, droop, tears, tint);
        }

        if (R(0f, 1f) < bunchChance)
        {
            var fruit = new MeshData();
            float az = R(0f, Mathf.PI * 2f);
            AddBunch(fruit, stalk, crown + Vector3.down * 0.2f, new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az)));
            CreateMeshObject(root.transform, "BananaBunch", fruit, fruitMaterial != null ? fruitMaterial : stemMaterial);
        }

        CreateMeshObject(root.transform, "BananaLeaves", leaf, leafMaterial);
        CreateMeshObject(root.transform, "BananaPetioles", stalk, stemMaterial);
    }

    // ── 헛줄기: 아래가 두껍고 위로 갈수록 가늘다가 꼭대기에서 살짝 벌어짐 ──
    void CreateTrunk()
    {
        int sides = 14;
        int rings = 24;
        var md = new MeshData();
        float lean = R(-0.12f, 0.12f);

        for (int j = 0; j <= rings; j++)
        {
            float u = j / (float)rings;
            float y = height * u;
            float r = radius * (Mathf.Lerp(1.45f, 0.75f, Mathf.Pow(u, 0.7f)) + 0.35f * Mathf.Pow(Mathf.Max(0f, u - 0.9f) * 10f, 2f) * 0.25f);
            Vector3 c = new Vector3(lean * u * u + 0.06f * u, y, lean * 0.5f * u * u);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                // 잎집이 겹친 굴곡
                float ridge = 1f + 0.04f * Mathf.Sin(a * 3f + u * 9f) + 0.02f * Mathf.Sin(a * 7f);
                md.v.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * ridge);
                md.uv.Add(new Vector2(i / (float)sides, u));
                md.c.Add(Color.Lerp(new Color(0.85f, 0.8f, 0.65f, 1f), Color.white, Mathf.Clamp01(u * 3f)));
            }
        }
        int row = sides + 1;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < sides; i++)
            {
                int a = j * row + i, b = a + row;
                md.t.Add(a); md.t.Add(b); md.t.Add(a + 1);
                md.t.Add(a + 1); md.t.Add(b); md.t.Add(b + 1);
            }

        Mesh mesh = md.ToMesh("BananaTrunk");
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (stemMaterial != null) GetComponent<MeshRenderer>().sharedMaterial = stemMaterial;
    }

    // ── 잎 한 장 ─────────────────────────────────────────
    Vector3 Midrib(Vector3 start, Vector3 dir, float elev, float len, float droop, float s)
    {
        float e = elev * Mathf.Deg2Rad;
        Vector3 p = start + dir * (len * s * Mathf.Cos(e)) + Vector3.up * (len * s * Mathf.Sin(e));
        p += Vector3.down * (droop * len * s * s);
        return p;
    }

    void AddLeaf(MeshData md, Vector3 start, Vector3 dir, float elev, float len, float wid, float droop, int tears, Color tint)
    {
        int steps = Mathf.Max(8, leafSteps);
        const int K = 3;                                   // 주맥 → 가장자리 칸 수
        Vector3 lateral = Vector3.Cross(Vector3.up, dir).normalized;
        float twist = R(-0.25f, 0.25f);

        for (int side = -1; side <= 1; side += 2)
        {
            // 찢어진 위치(잎끝 쪽에 더 많이)
            var cuts = new List<int>();
            for (int k = 0; k < tears; k++)
            {
                int c = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(R(0.04f, 1f)) * steps), 2, steps - 2);
                if (!cuts.Contains(c)) cuts.Add(c);
            }
            cuts.Sort();
            cuts.Add(steps);

            int j0 = 0;
            foreach (int j1 in cuts)
            {
                float pieceDroop = R(0.15f, 0.55f);        // 조각마다 가장자리가 처진 정도가 다름 → 틈이 벌어짐
                int startIndex = md.v.Count;
                for (int j = j0; j <= j1; j++)
                {
                    for (int k = 0; k <= K; k++)
                    {
                        float t = k / (float)K;
                        float s = j / (float)steps;
                        float gap = 0.35f / steps;
                        if (j == j0 && j0 > 0) s += gap * t;
                        if (j == j1 && j1 < steps) s -= gap * t;

                        Vector3 c = Midrib(start, dir, elev, len, droop, s);
                        Vector3 c2 = Midrib(start, dir, elev, len, droop, Mathf.Min(1f, s + 0.01f));
                        Vector3 tangent = (c2 - c).normalized;
                        if (tangent.sqrMagnitude < 1e-6f) tangent = dir;
                        Vector3 lat = Quaternion.AngleAxis(twist * s * 40f, tangent) * lateral;
                        Vector3 up = Vector3.Cross(tangent, lat).normalized;
                        if (up.y < 0f) up = -up;

                        // 폭: 잎자루 쪽은 좁고 끝은 둥글게
                        float w = wid * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(s), 0.75f))), 0.45f);
                        w *= Mathf.Clamp01(s * 12f);
                        // 단면: 주맥 근처는 V자로 올라가고, 가장자리는 처짐
                        float lift = w * (0.22f * t - (0.35f + pieceDroop) * t * t * Mathf.Lerp(0.6f, 1.2f, s));

                        md.v.Add(c + lat * (side * w * t) + up * lift);
                        md.uv.Add(new Vector2(s, 0.5f + 0.5f * side * t));
                        md.c.Add(tint);
                    }
                }
                int rows = j1 - j0;
                for (int j = 0; j < rows; j++)
                    for (int k = 0; k < K; k++)
                    {
                        int a = startIndex + j * (K + 1) + k;
                        int b = a + (K + 1);
                        if (side > 0) { md.t.Add(a); md.t.Add(b); md.t.Add(a + 1); md.t.Add(a + 1); md.t.Add(b); md.t.Add(b + 1); }
                        else { md.t.Add(a); md.t.Add(a + 1); md.t.Add(b); md.t.Add(a + 1); md.t.Add(b + 1); md.t.Add(b); }
                    }
                j0 = j1;
            }
        }
    }

    // ── 바나나 송이 ───────────────────────────────────────
    void AddBunch(MeshData fruit, MeshData stalk, Vector3 start, Vector3 dir)
    {
        // 꽃대: 밖으로 나와 아래로 처지는 곡선 (2차 베지어)
        Vector3 p0 = start;
        Vector3 p1 = start + dir * 0.75f + Vector3.up * 0.15f;
        Vector3 p2 = start + dir * 0.6f + Vector3.down * 1.5f;
        int n = 16;
        Vector3 prev = p0;
        var pts = new List<Vector3>();
        for (int i = 0; i <= n; i++)
        {
            float s = i / (float)n;
            Vector3 q = (1 - s) * (1 - s) * p0 + 2 * (1 - s) * s * p1 + s * s * p2;
            pts.Add(q);
            if (i > 0) AddTube(stalk, prev, q, 0.045f, 0.04f, 6, new Color(0.8f, 0.82f, 0.6f, 1f));
            prev = q;
        }

        Color green = new Color(0.55f, 0.72f, 0.22f, 1f);
        int hands = Mathf.RoundToInt(R(6f, 9f));
        for (int h = 0; h < hands; h++)
        {
            float s = Mathf.Lerp(0.36f, 0.66f, h / (float)Mathf.Max(1, hands - 1));
            int idx = Mathf.Clamp(Mathf.RoundToInt(s * n), 1, n - 1);
            Vector3 c = pts[idx];
            Vector3 axis = (pts[idx + 1] - pts[idx - 1]).normalized;        // 꽃대 방향(아래쪽)
            Vector3 side0 = Vector3.Cross(axis, Vector3.forward).normalized;
            if (side0.sqrMagnitude < 0.01f) side0 = Vector3.right;
            float scale = Mathf.Lerp(1f, 0.82f, h / (float)hands);
            int fingers = Mathf.RoundToInt(R(14f, 18f));
            for (int f = 0; f < fingers; f++)
            {
                float a = (f / (float)fingers) * 300f + h * 31f + R(-6f, 6f);
                Vector3 outDir = Quaternion.AngleAxis(a, axis) * side0;
                float tier = (f % 2 == 0) ? 0f : 0.035f;
                Vector3 basePos = c + outDir * (0.08f + tier) - axis * tier;
                Color col = Color.Lerp(green, new Color(0.7f, 0.75f, 0.25f, 1f), R(0f, 0.35f));
                AddFinger(fruit, basePos, outDir, -axis, 0.22f * scale * R(0.92f, 1.08f), 0.026f * scale, col);
            }
        }

        // 꽃봉오리 (자주색, 끝이 뾰족한 타원)
        Vector3 bud = pts[n];
        Vector3 down = (pts[n] - pts[n - 1]).normalized;
        AddSpindle(fruit, bud - down * 0.05f, down, 0.32f, 0.085f, 10, new Color(0.38f, 0.12f, 0.16f, 1f));
    }

    // 바나나 한 개: 꽃대에서 바깥으로 나왔다가 위(up)로 휘는 오각형 단면 튜브
    void AddFinger(MeshData md, Vector3 basePos, Vector3 outDir, Vector3 up, float len, float rad, Color col)
    {
        const int rings = 8, sides = 5;
        int start = md.v.Count;
        Vector3 prevC = basePos;
        for (int i = 0; i <= rings; i++)
        {
            float s = i / (float)rings;
            Vector3 c = basePos + outDir * (len * 0.45f * Mathf.Sin(s * 1.4f)) + up * (len * (s * 0.95f - 0.1f * Mathf.Sin(s * 3.1f)));
            Vector3 t = (i == 0) ? outDir : (c - prevC).normalized;
            Vector3 b1 = Vector3.Cross(t, Vector3.up);
            if (b1.sqrMagnitude < 1e-4f) b1 = Vector3.Cross(t, Vector3.right);
            b1.Normalize();
            Vector3 b2 = Vector3.Cross(t, b1);
            float r = rad * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 1f, s))), 0.5f) + rad * 0.15f;
            if (i == 0) r = rad * 0.45f;
            Color cc = col;
            if (s > 0.9f || s < 0.08f) cc = Color.Lerp(col, new Color(0.25f, 0.2f, 0.1f, 1f), 0.7f);   // 끝은 갈색
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                md.v.Add(c + (b1 * Mathf.Cos(a) + b2 * Mathf.Sin(a)) * r);
                md.uv.Add(new Vector2(k / (float)sides, s));
                md.c.Add(cc);
            }
            prevC = c;
        }
        int row = sides + 1;
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < sides; k++)
            {
                int a = start + i * row + k, b = a + row;
                md.t.Add(a); md.t.Add(a + 1); md.t.Add(b);
                md.t.Add(a + 1); md.t.Add(b + 1); md.t.Add(b);
            }
    }

    void AddSpindle(MeshData md, Vector3 basePos, Vector3 axis, float len, float rad, int sides, Color col)
    {
        const int rings = 10;
        int start = md.v.Count;
        Vector3 b1 = Vector3.Cross(axis, Vector3.right);
        if (b1.sqrMagnitude < 1e-4f) b1 = Vector3.Cross(axis, Vector3.forward);
        b1.Normalize();
        Vector3 b2 = Vector3.Cross(axis, b1);
        for (int i = 0; i <= rings; i++)
        {
            float s = i / (float)rings;
            float r = rad * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, s)) * (1f - 0.3f * s);
            Vector3 c = basePos + axis * len * s;
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                md.v.Add(c + (b1 * Mathf.Cos(a) + b2 * Mathf.Sin(a)) * r * (1f + 0.06f * Mathf.Sin(a * 4f)));
                md.uv.Add(new Vector2(k / (float)sides, s));
                md.c.Add(col);
            }
        }
        int row = sides + 1;
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < sides; k++)
            {
                int a = start + i * row + k, b = a + row;
                md.t.Add(a); md.t.Add(a + 1); md.t.Add(b);
                md.t.Add(a + 1); md.t.Add(b + 1); md.t.Add(b);
            }
    }

    void AddTube(MeshData md, Vector3 a, Vector3 b, float r0, float r1, int sides, Color col)
    {
        Vector3 t = (b - a).normalized;
        Vector3 b1 = Vector3.Cross(t, Vector3.up);
        if (b1.sqrMagnitude < 1e-4f) b1 = Vector3.Cross(t, Vector3.right);
        b1.Normalize();
        Vector3 b2 = Vector3.Cross(t, b1);
        int start = md.v.Count;
        for (int e = 0; e < 2; e++)
        {
            Vector3 c = e == 0 ? a : b;
            float r = e == 0 ? r0 : r1;
            for (int k = 0; k <= sides; k++)
            {
                float ang = k * Mathf.PI * 2f / sides;
                md.v.Add(c + (b1 * Mathf.Cos(ang) + b2 * Mathf.Sin(ang)) * r);
                md.uv.Add(new Vector2(k / (float)sides, e));
                md.c.Add(col);
            }
        }
        int row = sides + 1;
        for (int k = 0; k < sides; k++)
        {
            int i0 = start + k, i1 = i0 + row;
            md.t.Add(i0); md.t.Add(i0 + 1); md.t.Add(i1);
            md.t.Add(i0 + 1); md.t.Add(i1 + 1); md.t.Add(i1);
        }
    }

    void CreateMeshObject(Transform parent, string objectName, MeshData md, Material material)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<MeshFilter>().sharedMesh = md.ToMesh(objectName);
        var r = obj.AddComponent<MeshRenderer>();
        if (material != null) r.sharedMaterial = material;
    }

    class MeshData
    {
        public List<Vector3> v = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<Color> c = new List<Color>();
        public List<int> t = new List<int>();

        public Mesh ToMesh(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
