using System.Collections.Generic;
using UnityEngine;

// 기말 장면의 지형: 정글 바닥 + 북쪽 절벽(폭포·동굴·철길 터널) + 폭포 웅덩이에서 흘러나가는 강
// 모든 형태를 코드로 계산함
//  - Height(x, z): 잔물결 + 바깥 언덕 + 절벽 위 고원 + 강/웅덩이/고원 개울 파기 + 철길·정자 평탄화
//  - 절벽 면: 절벽선을 따라 세운 격자를 바위 노이즈(층리·능선·아래 너덜)로 밀어냄, 동굴/터널 자리는 구멍
//  - 동굴·터널 안쪽: 아치 단면 튜브(안쪽 면), 정점 알파로 깊을수록 어둡게(셰이더에서 앰비언트에 곱함)
//  - 물: 지면보다 수면이 높은 칸만 모아 강+웅덩이+개울을 한 메시로, UV2에 흐름 방향을 넣어 셰이더가 흐르게 함
[ExecuteAlways]
public class Final_Landscape : MonoBehaviour
{
    [Header("Ground")]
    public float size = 150f;
    public float cellSize = 0.6f;
    public float hillStart = 34f;

    [Header("Cliff")]
    public float cliffHeight = 11f;
    public float cliffMinX = -44f;
    public float cliffMaxX = 22f;
    public float cliffCell = 0.3f;

    [Header("Cave (behind waterfall)")]
    public float caveX = -6f;
    public float caveFloorY = 0.15f;
    public float caveWidth = 3.2f;
    public float caveHeight = 3.4f;
    public float caveDepth = 8f;

    [Header("Railway Tunnel")]
    public float tunnelX = 5.6f;
    public float tunnelWidth = 4.6f;
    public float tunnelHeight = 4.8f;
    public float tunnelDepth = 14f;

    [Header("Water")]
    public Vector2 poolCenter = new Vector2(-6f, 15.6f);
    public float poolRadius = 4.6f;
    public float poolLevel = -0.3f;
    public Vector2[] riverPoints =
    {
        new Vector2(-6f, 15.6f), new Vector2(-9.5f, 12.5f), new Vector2(-13.5f, 7.5f),
        new Vector2(-14f, 1f), new Vector2(-12.5f, -5f), new Vector2(-15.5f, -11f),
        new Vector2(-22f, -15.5f), new Vector2(-32f, -18f), new Vector2(-48f, -20f), new Vector2(-75f, -22f)
    };
    public float riverWidth = 3.4f;
    public float riverDepth = 1.1f;
    public float riverEndLevel = -0.9f;
    public float streamWidth = 2.2f;

    [Header("Flatten")]
    public Transform railway;
    public Transform pavilion;
    public Vector2 pavilionHalf = new Vector2(3.6f, 3.6f);

    [Header("Materials")]
    public Material terrainMaterial;
    public Material waterMaterial;

    public static Final_Landscape Instance;

    List<Vector2> riverPoly = new List<Vector2>();
    List<Vector2> streamPoly = new List<Vector2>();
    Final_Railway rail;

    void OnEnable()
    {
        Instance = this;
        Build();
    }

    // ── 노이즈 ───────────────────────────────────────────
    static float Fbm(float x, float z, int oct = 4)
    {
        float sum = 0f, amp = 0.5f, f = 1f;
        for (int i = 0; i < oct; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * f + 31.7f * i, z * f + 17.3f * i);
            f *= 2.03f; amp *= 0.5f;
        }
        return sum / 0.9375f;
    }

    static float Ridged(float x, float z)
    {
        float sum = 0f, amp = 0.5f, f = 1f;
        for (int i = 0; i < 4; i++)
        {
            float n = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + 5.1f * i, z * f + 9.7f * i) * 2f - 1f);
            sum += amp * n * n;
            f *= 2.1f; amp *= 0.5f;
        }
        return sum;
    }

    static float S01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    // 절벽선: x에 따라 앞뒤로 굽이침
    public float CliffZ(float x)
    {
        return 20.5f + 1.8f * Mathf.Sin(x * 0.11f + 0.5f) + 0.8f * Mathf.Sin(x * 0.31f);
    }

    float CliffExtent(float x)
    {
        return 1f - S01((x - (cliffMaxX - 6f)) / 12f);
    }

    // ── 강 중심선 (Catmull-Rom) ─────────────────────────
    void BuildPolylines()
    {
        riverPoly.Clear();
        for (int i = 0; i < riverPoints.Length - 1; i++)
        {
            Vector2 p0 = riverPoints[Mathf.Max(0, i - 1)];
            Vector2 p1 = riverPoints[i];
            Vector2 p2 = riverPoints[i + 1];
            Vector2 p3 = riverPoints[Mathf.Min(riverPoints.Length - 1, i + 2)];
            int steps = Mathf.CeilToInt(Vector2.Distance(p1, p2) / 0.5f);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                float t2 = t * t, t3 = t2 * t;
                riverPoly.Add(0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }
        riverPoly.Add(riverPoints[riverPoints.Length - 1]);

        // 고원 위 개울: 폭포 입구에서 북쪽으로 구불구불
        streamPoly.Clear();
        float lipZ = CliffZ(caveX);
        for (int i = 0; i <= 90; i++)
        {
            float z = lipZ - 0.5f + i * 0.5f;
            float x = caveX + 2.2f * Mathf.Sin((z - lipZ) * 0.12f) + 1.2f * Mathf.Sin((z - lipZ) * 0.31f);
            streamPoly.Add(new Vector2(x, z));
        }
    }

    // 폴리라인까지의 거리와 그 지점의 진행 비율(0~1), 흐름 방향
    static float Closest(List<Vector2> poly, Vector2 p, out float along, out Vector2 dir)
    {
        float best = float.MaxValue; along = 0f; dir = Vector2.right;
        float total = 0f, bestLen = 0f;
        var lens = new float[poly.Count];
        for (int i = 1; i < poly.Count; i++) { total += Vector2.Distance(poly[i - 1], poly[i]); lens[i] = total; }
        for (int i = 0; i < poly.Count - 1; i++)
        {
            Vector2 a = poly[i], b = poly[i + 1];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            float d = (a + ab * t - p).sqrMagnitude;
            if (d < best) { best = d; bestLen = lens[i] + ab.magnitude * t; dir = ab.normalized; }
        }
        along = total > 0f ? bestLen / total : 0f;
        return Mathf.Sqrt(best);
    }

    // 빠른 버전: 미리 계산한 누적 길이 사용
    float[] riverLens, streamLens;
    float riverTotal, streamTotal;
    void CacheLengths()
    {
        riverLens = Cum(riverPoly, out riverTotal);
        streamLens = Cum(streamPoly, out streamTotal);
    }
    static float[] Cum(List<Vector2> poly, out float total)
    {
        var l = new float[poly.Count]; total = 0f;
        for (int i = 1; i < poly.Count; i++) { total += Vector2.Distance(poly[i - 1], poly[i]); l[i] = total; }
        return l;
    }
    static float ClosestFast(List<Vector2> poly, float[] lens, float total, Vector2 p, out float along, out Vector2 dir)
    {
        float best = float.MaxValue; float bestLen = 0f; dir = Vector2.right;
        for (int i = 0; i < poly.Count - 1; i++)
        {
            Vector2 a = poly[i], b = poly[i + 1];
            // 대충 거리로 먼저 거름
            if (Mathf.Abs(a.x - p.x) > 12f && Mathf.Abs(b.x - p.x) > 12f) continue;
            if (Mathf.Abs(a.y - p.y) > 12f && Mathf.Abs(b.y - p.y) > 12f) continue;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            float d = (a + ab * t - p).sqrMagnitude;
            if (d < best) { best = d; bestLen = lens[i] + ab.magnitude * t; dir = ab.normalized; }
        }
        along = total > 0f ? bestLen / total : 0f;
        return best == float.MaxValue ? 999f : Mathf.Sqrt(best);
    }

    public float RiverLevel(float along) { return Mathf.Lerp(poolLevel - 0.05f, riverEndLevel, along); }
    float StreamLevel() { return cliffHeight - 0.45f; }

    // 철길 중심 x (월드)
    bool RailCenter(float z, out float cx)
    {
        cx = 0f;
        if (railway == null) return false;
        if (rail == null) rail = railway.GetComponent<Final_Railway>();
        if (rail == null) return false;
        Vector3 local = railway.InverseTransformPoint(new Vector3(0f, 0f, z));
        float half = rail.length * 0.5f;
        if (local.z < -half - 2f || local.z > half + 2f) return false;
        float t = Mathf.InverseLerp(-half, half, local.z);
        float u = Mathf.Clamp01(Mathf.InverseLerp(rail.curveStart, rail.curveEnd, t));
        float off = rail.curveAmount * u * u * (3f - 2f * u);
        cx = railway.TransformPoint(new Vector3(off, 0f, local.z)).x;
        return true;
    }

    // ── 높이 함수 ───────────────────────────────────────
    public float Height(float x, float z) { Color c; return Height(x, z, out c); }

    public float Height(float x, float z, out Color vc)
    {
        vc = new Color(0f, 0f, 0f, 1f);
        float h = (Fbm(x * 0.05f, z * 0.05f) - 0.5f) * 0.7f + (Fbm(x * 0.25f, z * 0.25f, 2) - 0.5f) * 0.12f;

        // 바깥 언덕
        float r = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z * 0.9f));
        h += S01((r - hillStart) / 26f) * (4f + 7f * Fbm(x * 0.03f + 7f, z * 0.03f));

        // 철길·정자 주변 평탄화 (흙길)
        float flat = 0f;
        float cx;
        if (RailCenter(z, out cx))
        {
            float d = Mathf.Abs(x - cx);
            flat = Mathf.Max(flat, 1f - S01((d - 2.2f) / 2.5f));
            vc.r = Mathf.Max(vc.r, (1f - S01((d - 1.3f) / 1.4f)) * 0.9f);
        }
        if (pavilion != null)
        {
            Vector3 pp = pavilion.position;
            float dx = Mathf.Abs(x - pp.x) - pavilionHalf.x;
            float dz = Mathf.Abs(z - pp.z) - pavilionHalf.y;
            float d = Mathf.Max(dx, dz);
            flat = Mathf.Max(flat, 1f - S01(d / 3f));
            vc.r = Mathf.Max(vc.r, (1f - S01((d + 0.8f) / 1.5f)) * 0.75f);
            // 정자 입구에서 철길로 가는 오솔길
            float pz = z - (pp.z - 0.5f);
            if (x > pp.x && x < pp.x + 11f)
                vc.r = Mathf.Max(vc.r, (1f - S01((Mathf.Abs(pz + Mathf.Sin(x * 0.6f) * 0.4f) - 0.5f) / 0.8f)) * 0.7f);
        }
        h = Mathf.Lerp(h, -0.08f, flat);

        // 고원(절벽 위)
        float zc = CliffZ(x);
        float ext = CliffExtent(x) * S01((x - cliffMinX + 25f) / 10f + 1f);
        float face = S01((z - (zc - 0.6f)) / 2.4f) * ext;
        float plateau = cliffHeight - 0.25f + (Fbm(x * 0.08f, z * 0.08f) - 0.5f) * 0.4f + S01((z - zc - 10f) / 25f) * 4f;
        if (face > 0f) h = Mathf.Lerp(h, Mathf.Max(h, plateau), face);

        Vector2 p = new Vector2(x, z);
        float along; Vector2 dir;

        // 고원 위 개울
        if (z > zc - 1f && streamPoly.Count > 0)
        {
            float ds = ClosestFast(streamPoly, streamLens, streamTotal, p, out along, out dir);
            float lvl = StreamLevel();
            float target = lvl - 0.5f + 0.5f * S01(ds / (streamWidth * 0.5f)) + Mathf.Max(0f, ds - streamWidth * 0.5f) * 0.7f;
            if (target < h) { h = Mathf.Lerp(h, target, ext); }
            vc.g = Mathf.Max(vc.g, 1f - S01((ds - streamWidth * 0.5f) / 1.5f));
        }

        // 폭포 웅덩이
        float dp = Vector2.Distance(p, poolCenter);
        {
            float target = poolLevel - 1.5f * (1f - S01(dp / poolRadius)) + 0.1f + Mathf.Max(0f, dp - poolRadius) * 0.45f;
            h = Mathf.Min(h, target);
            vc.g = Mathf.Max(vc.g, 1f - S01((dp - poolRadius) / 3.5f));
            vc.b = Mathf.Max(vc.b, (1f - S01((dp - poolRadius - 1f) / 5f)) * 0.8f);
        }

        // 강
        if (riverPoly.Count > 0)
        {
            float d = ClosestFast(riverPoly, riverLens, riverTotal, p, out along, out dir);
            float half = riverWidth * 0.5f * (1f + 0.15f * Mathf.Sin(along * 40f));
            float lvl = RiverLevel(along);
            float target = lvl - riverDepth + riverDepth * S01(d / half) + 0.08f + Mathf.Max(0f, d - half) * 0.5f;
            h = Mathf.Min(h, target);
            vc.g = Mathf.Max(vc.g, 1f - S01((d - half) / 2.2f));
            vc.r = Mathf.Max(vc.r, (1f - S01((d - half - 0.3f) / 1.2f)) * 0.6f);
        }

        // 절벽 아래쪽은 젖은 이끼
        float dc = zc - z;
        if (dc > -1f && dc < 6f) vc.b = Mathf.Max(vc.b, (1f - S01(dc / 6f)) * 0.5f * ext);

        return h;
    }

    // ── 생성 ─────────────────────────────────────────────
    [ContextMenu("Build Landscape")]
    public void Build()
    {
        Instance = this;
        BuildPolylines();
        CacheLengths();
        rail = railway != null ? railway.GetComponent<Final_Railway>() : null;

        Transform old = transform.Find("Generated");
        if (old != null) { old.gameObject.SetActive(false); DestroyImmediate(old.gameObject); }
        var root = new GameObject("Generated").transform;
        root.SetParent(transform, false);
        root.gameObject.hideFlags = HideFlags.DontSave;

        var ground = MakeObj(root, "Ground", BuildGround(), terrainMaterial, true);
        MakeObj(root, "CliffFace", BuildCliff(), terrainMaterial, true);
        MakeObj(root, "CaveInterior", BuildTube(caveX, caveFloorY, caveWidth, caveHeight, caveDepth, true), terrainMaterial, true);
        MakeObj(root, "TunnelInterior", BuildTube(tunnelX, -0.1f, tunnelWidth, tunnelHeight, tunnelDepth, false), terrainMaterial, true);
        var water = MakeObj(root, "Water", BuildWater(), waterMaterial, false);
        water.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    GameObject MakeObj(Transform parent, string name, Mesh mesh, Material mat, bool collider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    Mesh BuildGround()
    {
        int n = Mathf.CeilToInt(size / cellSize);
        int row = n + 1;
        var v = new Vector3[row * row];
        var col = new Color[row * row];
        float half = size * 0.5f;
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = -half + i * cellSize, z = -half + j * cellSize;
                Color c;
                float y = Height(x, z, out c);
                v[j * row + i] = new Vector3(x, y, z);
                col[j * row + i] = c;
            }
        var t = new int[n * n * 6];
        int k = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * row + i, b = a + row;
                t[k++] = a; t[k++] = b; t[k++] = a + 1;
                t[k++] = a + 1; t[k++] = b; t[k++] = b + 1;
            }
        var m = new Mesh { name = "Final_Ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v; m.colors = col; m.triangles = t;
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // 절벽 면에서 바깥으로 밀어내는 양
    float CliffPush(float x, float y)
    {
        float strata = 0.22f * Mathf.Sin(y * 1.3f + Fbm(x * 0.08f, y * 0.05f) * 9f) * Fbm(x * 0.05f, y * 0.2f + 3f) * 1.6f;
        float ridge = 1.1f * Ridged(x * 0.18f, y * 0.12f);
        float detail = 0.25f * (Fbm(x * 0.9f, y * 0.9f) - 0.5f);
        float talus = Mathf.Max(0f, 1.2f - y) * 0.7f;
        float overhang = S01((y - (cliffHeight - 2.2f)) / 1.5f) * 0.6f;
        return strata + ridge + detail + talus + overhang;
    }

    public Vector3 CliffPoint(float x, float y)
    {
        float zc = CliffZ(x);
        float dz = (CliffZ(x + 0.05f) - CliffZ(x - 0.05f)) / 0.1f;
        Vector3 outward = new Vector3(dz, 0f, -1f).normalized;    // 절벽에서 남쪽(장면 쪽)
        Vector3 basePos = new Vector3(x, y, zc - 0.25f);
        return basePos + outward * CliffPush(x, y);
    }

    bool InArch(float x, float y, float cx, float floorY, float w, float h)
    {
        float dx = Mathf.Abs(x - cx);
        if (dx > w * 0.5f || y < floorY - 2f) return false;
        float springY = floorY + h - w * 0.5f;
        if (y <= springY) return true;
        float ry = (y - springY) / (w * 0.5f);
        float rx = dx / (w * 0.5f);
        return rx * rx + ry * ry <= 1f;
    }

    Mesh BuildCliff()
    {
        int cols = Mathf.CeilToInt((cliffMaxX - cliffMinX) / cliffCell);
        float y0 = -1.8f, y1 = cliffHeight + 0.2f;
        int rows = Mathf.CeilToInt((y1 - y0) / cliffCell);
        int lipRows = 4;                   // 위쪽 가장자리를 고원 쪽으로 눕힘
        int R = rows + lipRows;
        int stride = cols + 1;
        var v = new Vector3[(R + 1) * stride];
        var c = new Color[v.Length];
        for (int j = 0; j <= R; j++)
            for (int i = 0; i <= cols; i++)
            {
                float x = cliffMinX + i * cliffCell;
                Vector3 p;
                if (j <= rows)
                {
                    float y = y0 + j * cliffCell;
                    p = CliffPoint(x, y);
                    float ext = CliffExtent(x);
                    p.y = Mathf.Lerp(Height(x, p.z - 2f), y, ext);
                }
                else
                {
                    Vector3 top = CliffPoint(x, y1);
                    float k = (j - rows) / (float)lipRows;
                    float z = Mathf.Lerp(top.z, CliffZ(x) + 2.6f, k);
                    p = new Vector3(x, Mathf.Lerp(top.y, Height(x, z) + 0.05f, k * k), z);
                    p.y = Mathf.Max(p.y, Height(x, z) + 0.03f);
                }
                int idx = j * stride + i;
                v[idx] = p;
                float wetNear = 1f - S01((Mathf.Abs(x - caveX) - 2f) / 5f);
                c[idx] = new Color(0f, wetNear * (1f - S01((p.y - 2f) / 9f)) * 0.9f, wetNear * 0.4f, 1f);
            }
        var t = new List<int>();
        for (int j = 0; j < R; j++)
            for (int i = 0; i < cols; i++)
            {
                float x = cliffMinX + (i + 0.5f) * cliffCell;
                float y = y0 + (j + 0.5f) * cliffCell;
                if (j < rows && (InArch(x, y, caveX, caveFloorY, caveWidth, caveHeight) ||
                                 InArch(x, y, tunnelX, -0.1f, tunnelWidth, tunnelHeight))) continue;
                int a = j * stride + i, b = a + stride;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        var m = new Mesh { name = "Final_Cliff", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v; m.colors = c; m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // 아치 단면 튜브(안쪽 면): 입구에서 깊이 방향(절벽 안쪽)으로
    Mesh BuildTube(float cx, float floorY, float w, float h, float depth, bool cave)
    {
        int around = 28, along = Mathf.CeilToInt(depth / 0.4f);
        var v = new List<Vector3>();
        var c = new List<Color>();
        var t = new List<int>();
        float zc = CliffZ(cx);
        // 입구 앞면 위치(절벽 면이 가장 앞으로 나온 정도)를 고려해 조금 앞에서 시작
        float startZ = Mathf.Min(CliffPoint(cx - w * 0.5f, floorY + h * 0.5f).z, CliffPoint(cx + w * 0.5f, floorY + h * 0.5f).z) - 0.15f;
        for (int j = 0; j <= along; j++)
        {
            float s = j / (float)along;
            float z = startZ + depth * s;
            float shrink = cave ? Mathf.Lerp(1f, 0.55f, S01((s - 0.55f) / 0.45f)) : 1f;
            float ww = w * shrink, hh = h * (cave ? Mathf.Lerp(1f, 0.7f, S01((s - 0.5f) / 0.5f)) : 1f);
            float bend = cave ? Mathf.Sin(s * 2.2f) * 0.8f : 0f;
            for (int i = 0; i <= around; i++)
            {
                // 둘레를 바닥(평평)과 벽·천장(반원+수직)으로 나눔
                float u = i / (float)around;
                Vector2 q = ArchOutline(u, ww, hh);
                float noise = cave ? (Fbm((q.x + cx) * 0.7f, z * 0.7f + q.y) - 0.5f) * 0.5f : (Fbm(q.x * 0.5f, z * 0.5f) - 0.5f) * 0.12f;
                Vector2 dirOut = q - new Vector2(0f, hh * 0.45f);
                if (q.y < 0.01f) dirOut = Vector2.down;
                Vector2 qq = q + dirOut.normalized * Mathf.Max(0f, noise) * (q.y < 0.01f ? 0.15f : 1f);
                v.Add(new Vector3(cx + qq.x + bend, floorY + qq.y, z));
                // 정점 알파: 깊을수록 어두움(앰비언트 차단), 바닥은 흙
                float dark = Mathf.Lerp(1f, cave ? 0.06f : 0.1f, S01(s * 1.4f));
                c.Add(new Color(q.y < 0.05f ? 0.9f : 0.05f, cave ? 0.45f : 0.1f, 0f, dark));
            }
        }
        int stride = around + 1;
        for (int j = 0; j < along; j++)
            for (int i = 0; i < around; i++)
            {
                int a = j * stride + i, b = a + stride;
                // 안쪽 면이 보이도록 감는 순서를 뒤집음
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        // 막다른 끝 벽
        int center = v.Count;
        float endZ = startZ + depth;
        v.Add(new Vector3(cx + (cave ? Mathf.Sin(2.2f) * 0.8f : 0f), floorY + h * 0.3f, endZ + 0.3f));
        c.Add(new Color(0.1f, 0.3f, 0.2f, cave ? 0.05f : 0.08f));
        int last = along * stride;
        for (int i = 0; i < around; i++) { t.Add(last + i); t.Add(center); t.Add(last + i + 1); }

        var m = new Mesh { name = cave ? "Final_Cave" : "Final_Tunnel" };
        m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // u(0~1)를 아치 단면 둘레의 점으로: 바닥(왼→오) → 오른벽 → 반원 천장 → 왼벽
    Vector2 ArchOutline(float u, float w, float h)
    {
        float r = w * 0.5f;
        float wall = h - r;
        float floorLen = w, arcLen = Mathf.PI * r;
        float total = floorLen + 2f * wall + arcLen;
        float d = u * total;
        if (d < floorLen) return new Vector2(-r + d, 0f);
        d -= floorLen;
        if (d < wall) return new Vector2(r, d);
        d -= wall;
        if (d < arcLen) { float a = d / r; return new Vector2(r * Mathf.Cos(a), wall + r * Mathf.Sin(a)); }
        d -= arcLen;
        return new Vector2(-r, wall - Mathf.Min(d, wall));
    }

    // 물: 수면이 지면보다 높은 칸만 모음. UV0 = 월드 xz, UV2 = 흐름 방향*속도, 정점색 R = 거품(폭포 근처)
    Mesh BuildWater()
    {
        float cs = 0.5f;
        float half = size * 0.5f;
        int n = Mathf.CeilToInt(size / cs);
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var flow = new List<Vector2>();
        var col = new List<Color>();
        var t = new List<int>();
        var map = new Dictionary<long, int>();

        System.Func<int, int, int> vert = (i, j) =>
        {
            long key = ((long)i << 32) | (uint)j;
            int idx;
            if (map.TryGetValue(key, out idx)) return idx;
            float x = -half + i * cs, z = -half + j * cs;
            float level; Vector2 f; float foam;
            WaterAt(x, z, out level, out f, out foam);
            idx = v.Count;
            v.Add(new Vector3(x, level, z));
            uv.Add(new Vector2(x, z));
            flow.Add(f);
            col.Add(new Color(foam, 0f, 0f, 1f));
            map[key] = idx;
            return idx;
        };

        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = -half + (i + 0.5f) * cs, z = -half + (j + 0.5f) * cs;
                float level; Vector2 f; float foam;
                if (!WaterAt(x, z, out level, out f, out foam)) continue;
                // 네 모서리 중 하나라도 물속이면 칸을 넣음(물가가 지면 아래로 숨음)
                bool wet = false;
                for (int k = 0; k < 4 && !wet; k++)
                {
                    float xx = -half + (i + (k & 1)) * cs, zz = -half + (j + (k >> 1)) * cs;
                    if (Height(xx, zz) < level + 0.02f) wet = true;
                }
                if (!wet) continue;
                int a = vert(i, j), b = vert(i + 1, j), c = vert(i, j + 1), d = vert(i + 1, j + 1);
                float ymin = Mathf.Min(Mathf.Min(v[a].y, v[b].y), Mathf.Min(v[c].y, v[d].y));
                float ymax = Mathf.Max(Mathf.Max(v[a].y, v[b].y), Mathf.Max(v[c].y, v[d].y));
                if (ymax - ymin > 0.4f) continue;           // 웅덩이와 고원 개울 사이를 잇는 수직 면 방지
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(b); t.Add(c); t.Add(d);
            }
        var m = new Mesh { name = "Final_Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, flow); m.SetColors(col); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // (x,z)에서의 수면 높이, 흐름, 거품. 물이 있을 수 있는 곳이면 true
    public bool WaterAt(float x, float z, out float level, out Vector2 flow, out float foam)
    {
        Vector2 p = new Vector2(x, z);
        level = 0f; flow = Vector2.zero; foam = 0f;
        float along; Vector2 dir;

        float zc = CliffZ(x);
        if (z > zc + 1.2f && streamPoly.Count > 0)
        {
            float ds = ClosestFast(streamPoly, streamLens, streamTotal, p, out along, out dir);
            if (ds < streamWidth * 0.5f + 1.2f)
            {
                level = StreamLevel();
                flow = -dir * 1.2f;                         // 개울은 폭포 입구(남쪽)로 흐름
                foam = S01(1f - (z - zc) / 3f) * 0.6f;
                return true;
            }
            return false;
        }

        float dp = Vector2.Distance(p, poolCenter);
        float dr = ClosestFast(riverPoly, riverLens, riverTotal, p, out along, out dir);
        bool inPool = dp < poolRadius + 1.5f;
        bool inRiver = dr < riverWidth * 0.5f * 1.2f + 1.2f;
        if (!inPool && !inRiver) return false;

        float riverLvl = RiverLevel(along);
        if (inPool && (!inRiver || dp < poolRadius))
        {
            level = poolLevel;
            // 웅덩이: 폭포 아래에서 사방으로 퍼지다가 강 입구 쪽으로 모임
            Vector2 fall = new Vector2(caveX, zc - 1.8f);
            Vector2 away = (p - fall).normalized;
            Vector2 toRiver = (riverPoly[Mathf.Min(14, riverPoly.Count - 1)] - p).normalized;
            float k = S01(Vector2.Distance(p, fall) / poolRadius);
            flow = Vector2.Lerp(away * 1.4f, toRiver * 0.6f, k);
            foam = 1f - S01((Vector2.Distance(p, fall) - 0.5f) / 3.2f);
            if (inRiver) level = Mathf.Min(level, Mathf.Lerp(poolLevel, riverLvl, S01((dp - poolRadius * 0.6f) / (poolRadius * 0.4f))));
        }
        else
        {
            level = riverLvl;
            float speed = Mathf.Lerp(1.6f, 1.0f, along);
            flow = dir * speed;
            foam = (1f - S01(along * 12f)) * 0.4f;
        }
        return true;
    }

    // ── 식물 배치용 질의 ─────────────────────────────────
    public void EnsureReady()
    {
        Instance = this;
        if (riverPoly.Count == 0) { BuildPolylines(); CacheLengths(); }
        if (rail == null && railway != null) rail = railway.GetComponent<Final_Railway>();
    }

    // 물가에서 margin(m) 안쪽이면 true (강·웅덩이·고원 개울)
    public bool NearWater(float x, float z, float margin)
    {
        EnsureReady();
        Vector2 p = new Vector2(x, z);
        if (Vector2.Distance(p, poolCenter) < poolRadius + margin) return true;
        float along; Vector2 dir;
        if (ClosestFast(riverPoly, riverLens, riverTotal, p, out along, out dir) < riverWidth * 0.6f + margin) return true;
        if (z > CliffZ(x) && ClosestFast(streamPoly, streamLens, streamTotal, p, out along, out dir) < streamWidth * 0.5f + margin) return true;
        return false;
    }

    // 경사(높이 변화율). 절벽 면이나 강둑처럼 가파르면 큼
    public float Slope(float x, float z)
    {
        float e = 0.5f;
        float dx = Height(x + e, z) - Height(x - e, z);
        float dz = Height(x, z + e) - Height(x, z - e);
        return Mathf.Sqrt(dx * dx + dz * dz) / (2f * e);
    }

    // 절벽 바로 앞(벽에 붙은 띠)인지
    public bool NearCliffFace(float x, float z, float margin)
    {
        if (x < cliffMinX || x > cliffMaxX) return false;
        float zc = CliffZ(x);
        return z > zc - 1.8f - margin && z < zc + 3.2f;
    }
}
