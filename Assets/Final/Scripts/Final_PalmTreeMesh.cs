using System.Collections.Generic;
using UnityEngine;

// 코코넛 야자 (중간 장면의 삼각형 잎 야자를 다시 만듦)
//  - 줄기: 아래가 불룩하고 위로 가늘어지며 한쪽으로 휘는 원통 + 잎이 떨어진 자국(가로 마디)
//  - 잎(깃꼴잎): 잎줄기(rachis)를 2차 곡선으로 늘어뜨리고, 양쪽에 가늘고 긴 소엽을 수십 장씩 붙임
//    소엽은 3열 띠(가운데가 접힌 V자)로 만들어 빛을 받는 면이 갈라져 보이게 하고, 끝으로 갈수록 아래로 처짐
//  - 아래쪽 오래된 잎은 갈색으로 말라 늘어지고, 잎 사이에 코코넛 송이가 달림
// 개체마다 위치로 seed를 정해 모양이 다르지만, 열 때마다 같게 다시 만들어짐(DontSave)
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_PalmTreeMesh : MonoBehaviour
{
    [Header("Trunk")]
    public float trunkHeight = 6f;
    public float trunkRadius = 0.2f;
    public float trunkBend = 0.9f;

    [Header("Fronds")]
    [Range(6, 24)] public int leafCount = 15;
    public float leafLength = 4.2f;
    [Range(10, 50)] public int leafletsPerSide = 30;
    public float leafletLength = 0.85f;
    public float leafletWidth = 0.035f;
    [Range(0, 6)] public int deadFronds = 3;
    [Range(0, 12)] public int coconutCount = 7;

    [Header("Materials")]
    public Material trunkMaterial;
    public Material leafMaterial;
    public Material fruitMaterial;

    System.Random rng;
    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    void OnEnable() { BuildPalm(); }

    [ContextMenu("Rebuild Palm")]
    public void BuildPalm()
    {
        if (trunkHeight <= 0f || trunkRadius <= 0f || leafLength <= 0f) return;

        Transform old = transform.Find("GeneratedPalm");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedPalm");
        }

        Vector3 wp = transform.position;
        rng = new System.Random(Mathf.RoundToInt(wp.x * 97f) * 7919 + Mathf.RoundToInt(wp.z * 61f) + 17);
        bendDir = R(0f, Mathf.PI * 2f);

        var trunk = new MeshData();
        BuildTrunk(trunk);
        GetComponent<MeshFilter>().sharedMesh = trunk.ToMesh("PalmTrunk");
        if (trunkMaterial != null) GetComponent<MeshRenderer>().sharedMaterial = trunkMaterial;

        GameObject root = new GameObject("GeneratedPalm");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);

        var leaves = new MeshData();
        var rachis = new MeshData();
        var fruit = new MeshData();

        Vector3 crown = TrunkCenter(1f);
        Vector3 up = TrunkTangent(1f);

        // 잎: 황금각(137.5°)으로 돌려 나선형으로 배치, 아래 잎일수록 많이 처짐
        float golden = 2.39996f;
        float phase = R(0f, 6.28f);
        for (int i = 0; i < leafCount; i++)
        {
            float age = i / (float)(leafCount - 1);          // 0 = 가장 어린 잎(위), 1 = 오래된 잎(아래)
            float az = phase + i * golden;
            Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            float elev = Mathf.Lerp(1.1f, -0.15f, age) + R(-0.12f, 0.12f);   // 처음 뻗는 각도
            float len = leafLength * Mathf.Lerp(0.75f, 1.05f, Mathf.Sqrt(age)) * R(0.9f, 1.08f);
            Vector3 start = crown - up * (age * 0.35f) + dir * 0.08f;
            Color tint = Color.Lerp(new Color(0.85f, 1f, 0.7f, 1f), new Color(1f, 0.95f, 0.75f, 1f), age);
            Frond(leaves, rachis, start, dir, elev, len, 1f - age * 0.25f, tint, false);
        }

        // 마른 잎: 줄기에 붙어 아래로 늘어진 갈색 잎
        for (int i = 0; i < deadFronds; i++)
        {
            float az = R(0f, 6.28f);
            Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            Vector3 start = crown - up * R(0.35f, 0.6f) + dir * 0.1f;
            Frond(leaves, rachis, start, dir, R(-1.35f, -1.1f), leafLength * R(0.65f, 0.85f), 0.55f,
                new Color(0.75f, 0.45f, 0.18f, 1f), true);
        }

        // 코코넛 송이: 잎 아래 정수리 둘레에 모여 달림
        for (int i = 0; i < coconutCount; i++)
        {
            float az = R(0f, 6.28f);
            Vector3 c = crown - up * R(0.25f, 0.55f) +
                new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az)) * (trunkRadius * 0.8f + R(0.1f, 0.18f));
            float ripe = R(0f, 1f);
            Color col = ripe < 0.6f ? new Color(0.13f, 0.2f, 0.035f, 1f) : new Color(0.25f, 0.13f, 0.04f, 1f);
            Coconut(fruit, c, R(0.11f, 0.14f), col);
        }

        CreateMeshObject(root.transform, "PalmLeaflets", leaves, leafMaterial);
        CreateMeshObject(root.transform, "PalmRachis", rachis, trunkMaterial);
        if (fruit.v.Count > 0) CreateMeshObject(root.transform, "Coconuts", fruit, fruitMaterial != null ? fruitMaterial : trunkMaterial);
    }

    float bendDir;

    // 줄기 중심선: 아래는 거의 수직, 위로 갈수록 한쪽으로 휨 (2차 곡선)
    Vector3 TrunkCenter(float u)
    {
        Vector3 d = new Vector3(Mathf.Cos(bendDir), 0f, Mathf.Sin(bendDir));
        return d * (trunkBend * u * u) + Vector3.up * (trunkHeight * u) +
            new Vector3(0.08f * Mathf.Sin(u * 7f), 0f, 0.06f * Mathf.Sin(u * 5f + 1f));
    }

    Vector3 TrunkTangent(float u)
    {
        return (TrunkCenter(Mathf.Min(1f, u + 0.01f)) - TrunkCenter(Mathf.Max(0f, u - 0.01f))).normalized;
    }

    void BuildTrunk(MeshData m)
    {
        int rings = 64, sides = 14;
        int row = sides + 1;
        for (int j = 0; j <= rings; j++)
        {
            float u = j / (float)rings;
            Vector3 c = TrunkCenter(u);
            Vector3 t = TrunkTangent(u);
            Vector3 a = Vector3.Cross(t, Vector3.forward).normalized;
            Vector3 b = Vector3.Cross(t, a);

            // 밑동이 불룩(뿌리 쪽) → 위로 가늘어짐, 잎 떨어진 자국마다 살짝 볼록
            float baseFlare = 1f + 0.55f * Mathf.Exp(-u * 18f);
            float taper = Mathf.Lerp(1f, 0.72f, u);
            float scar = 0.04f * Mathf.Pow(Mathf.Abs(Mathf.Sin(u * trunkHeight * Mathf.PI / 0.16f)), 6f);
            float r = trunkRadius * (baseFlare * taper + scar);

            // 위쪽(잎 바로 아래)은 초록빛, 아래는 회갈색
            Color col = Color.Lerp(new Color(0.8f, 0.75f, 0.68f, 1f), new Color(0.62f, 0.66f, 0.45f, 1f),
                Mathf.Clamp01((u - 0.9f) * 10f));
            for (int k = 0; k <= sides; k++)
            {
                float ang = k * Mathf.PI * 2f / sides;
                Vector3 n = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
                m.v.Add(c + n * r);
                m.uv.Add(new Vector2(k / (float)sides, u * trunkHeight));
                m.c.Add(col);
            }
        }
        for (int j = 0; j < rings; j++)
            for (int k = 0; k < sides; k++)
            {
                int a = j * row + k, b = a + row;
                m.t.Add(a); m.t.Add(b); m.t.Add(a + 1);
                m.t.Add(a + 1); m.t.Add(b); m.t.Add(b + 1);
            }
    }

    // 잎줄기 위의 점: 시작 방향(elev)으로 뻗다가 무게 때문에 2차 곡선으로 처짐
    Vector3 RachisPoint(Vector3 start, Vector3 dir, float elev, float len, float sag, float u)
    {
        Vector3 d0 = (dir * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev)).normalized;
        Vector3 p = start + d0 * (len * u);
        p.y -= sag * len * 0.55f * u * u;
        return p;
    }

    void Frond(MeshData leaves, MeshData rachis, Vector3 start, Vector3 dir, float elev, float len,
        float vigor, Color tint, bool dead)
    {
        float sag = dead ? 0.15f : Mathf.Lerp(0.55f, 0.9f, Mathf.Clamp01(1f - elev));
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;

        // 잎줄기: 가는 4각 튜브 (밑동 두껍고 끝으로 가늘어짐)
        int segs = 16;
        int baseIdx = rachis.v.Count;
        for (int s = 0; s <= segs; s++)
        {
            float u = s / (float)segs;
            Vector3 p = RachisPoint(start, dir, elev, len, sag, u);
            Vector3 t = (RachisPoint(start, dir, elev, len, sag, Mathf.Min(1f, u + 0.02f)) -
                         RachisPoint(start, dir, elev, len, sag, Mathf.Max(0f, u - 0.02f))).normalized;
            Vector3 nUp = Vector3.Cross(t, side).normalized;
            float r = Mathf.Lerp(0.045f, 0.006f, u);
            Color col = dead ? new Color(0.7f, 0.5f, 0.3f, 1f) : new Color(0.75f, 0.8f, 0.5f, 1f);
            for (int k = 0; k < 4; k++)
            {
                float ang = k * Mathf.PI * 0.5f;
                rachis.v.Add(p + (side * Mathf.Cos(ang) + nUp * Mathf.Sin(ang)) * r);
                rachis.uv.Add(new Vector2(k / 4f, u * len));
                rachis.c.Add(col);
            }
        }
        for (int s = 0; s < segs; s++)
            for (int k = 0; k < 4; k++)
            {
                int a = baseIdx + s * 4 + k, b = baseIdx + s * 4 + (k + 1) % 4;
                rachis.t.Add(a); rachis.t.Add(a + 4); rachis.t.Add(b);
                rachis.t.Add(b); rachis.t.Add(a + 4); rachis.t.Add(b + 4);
            }

        // 소엽: 잎줄기 양쪽에 붙음. 가운데(잎줄기 중간)가 가장 길고 양 끝은 짧음
        int n = Mathf.Max(4, Mathf.RoundToInt(leafletsPerSide * (dead ? 0.7f : 1f)));
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            float sign = sideIndex == 0 ? -1f : 1f;
            for (int i = 0; i < n; i++)
            {
                if (!dead && R(0f, 1f) < 0.04f) continue;   // 가끔 찢겨 나간 소엽
                float u = 0.12f + (i + R(-0.3f, 0.3f)) / n * 0.86f;
                Vector3 p = RachisPoint(start, dir, elev, len, sag, u);
                Vector3 t = (RachisPoint(start, dir, elev, len, sag, Mathf.Min(1f, u + 0.02f)) - p).normalized;
                Vector3 nUp = Vector3.Cross(t, side * sign).normalized * sign;

                float profile = Mathf.Sin(Mathf.PI * Mathf.Clamp01((u - 0.05f) / 0.97f));
                float L = leafletLength * (0.3f + 0.7f * Mathf.Pow(profile, 0.7f)) * R(0.85f, 1.1f) * vigor;
                float W = leafletWidth * R(0.85f, 1.2f) * (0.6f + 0.4f * profile);

                // 소엽이 나오는 방향: 옆 + 앞쪽으로 기울고, 위로 살짝 들렸다가 끝이 처짐
                float fwd = 0.45f + 0.35f * u;
                float rise = dead ? -0.6f : R(0.1f, 0.35f) - u * 0.3f;
                Vector3 ld = (side * sign + t * fwd + nUp * rise).normalized;
                float droop = dead ? 0.9f : R(0.25f, 0.55f) + u * 0.35f;

                Color c = tint;
                float shade = R(0.88f, 1.08f);
                c = new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
                Leaflet(leaves, p, ld, nUp, L, W, droop, c, dead);
            }
        }
    }

    // 소엽 하나: 길이 방향 5단 × 3열 띠, 가운데 줄(주맥)이 아래로 접혀 V자 단면
    void Leaflet(MeshData m, Vector3 p0, Vector3 dir, Vector3 up, float L, float W, float droop, Color c, bool dead)
    {
        const int steps = 5;
        Vector3 across = Vector3.Cross(dir, up).normalized;
        Vector3 nrm = Vector3.Cross(across, dir).normalized;
        int s0 = m.v.Count;
        for (int k = 0; k <= steps; k++)
        {
            float u = k / (float)steps;
            Vector3 c0 = p0 + dir * (L * u) - Vector3.up * (droop * L * u * u);
            if (dead) c0 += across * (0.03f * Mathf.Sin(u * 9f));       // 마른 잎은 비틀림
            // 잎 너비: 밑동 좁고, 1/3 지점에서 넓고, 끝은 뾰족
            float w = W * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) * (1f - u * 0.15f);
            if (k == 0) w = W * 0.25f;
            if (dead) w *= 0.55f;                                       // 말라서 오그라듦
            float fold = w * 0.6f;
            m.v.Add(c0 - across * w + nrm * fold); m.uv.Add(new Vector2(u, 0f)); m.c.Add(c);
            m.v.Add(c0);                            m.uv.Add(new Vector2(u, 0.5f)); m.c.Add(c);
            m.v.Add(c0 + across * w + nrm * fold); m.uv.Add(new Vector2(u, 1f)); m.c.Add(c);
        }
        for (int k = 0; k < steps; k++)
        {
            int a = s0 + k * 3, b = a + 3;
            for (int col = 0; col < 2; col++)
            {
                m.t.Add(a + col); m.t.Add(b + col); m.t.Add(a + col + 1);
                m.t.Add(a + col + 1); m.t.Add(b + col); m.t.Add(b + col + 1);
            }
        }
    }

    // 코코넛: 약간 세모진 달걀형 구 (위도·경도 반복문)
    void Coconut(MeshData m, Vector3 c, float r, Color col)
    {
        int lat = 8, lon = 10;
        int s0 = m.v.Count;
        for (int i = 0; i <= lat; i++)
        {
            float th = Mathf.PI * i / lat;
            for (int j = 0; j <= lon; j++)
            {
                float ph = 2f * Mathf.PI * j / lon;
                float tri = 1f + 0.08f * Mathf.Cos(ph * 3f);            // 세 모서리
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * tri, Mathf.Cos(th) * 1.15f, Mathf.Sin(th) * Mathf.Sin(ph) * tri);
                m.v.Add(c + d * r);
                m.uv.Add(new Vector2(j / (float)lon, i / (float)lat));
                m.c.Add(col);
            }
        }
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = s0 + i * (lon + 1) + j, b = a + lon + 1;
                m.t.Add(a); m.t.Add(a + 1); m.t.Add(b);
                m.t.Add(a + 1); m.t.Add(b + 1); m.t.Add(b);
            }
    }

    void CreateMeshObject(Transform parent, string objectName, MeshData md, Material material)
    {
        GameObject obj = new GameObject(objectName);
        obj.hideFlags = HideFlags.DontSave;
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
            m.hideFlags = HideFlags.DontSave;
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
