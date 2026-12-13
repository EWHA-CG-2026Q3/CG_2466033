using System.Collections.Generic;
using UnityEngine;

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

    public float CliffZ(float x)
    {
        return 20.5f + 1.8f * Mathf.Sin(x * 0.11f + 0.5f) + 0.8f * Mathf.Sin(x * 0.31f);
    }

    float CliffExtent(float x)
    {
        return 1f - S01((x - (cliffMaxX - 6f)) / 20f);
    }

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

        streamPoly.Clear();
        float lipZ = CliffZ(caveX);
        for (int i = 0; i <= 90; i++)
        {
            float z = lipZ - 0.5f + i * 0.5f;
            float x = caveX + 2.2f * Mathf.Sin((z - lipZ) * 0.12f) + 1.2f * Mathf.Sin((z - lipZ) * 0.31f);
            streamPoly.Add(new Vector2(x, z));
        }
    }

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

    public float Height(float x, float z) { Color c; return Height(x, z, out c); }

    public float Height(float x, float z, out Color vc)
    {
        vc = new Color(0f, 0f, 0f, 1f);
        float h = (Fbm(x * 0.05f, z * 0.05f) - 0.5f) * 0.7f + (Fbm(x * 0.25f, z * 0.25f, 2) - 0.5f) * 0.12f;

        float r = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z * 0.9f));
        h += S01((r - hillStart) / 26f) * (4f + 7f * Fbm(x * 0.03f + 7f, z * 0.03f));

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
            float pz = z - (pp.z - 0.5f);
            if (x > pp.x && x < pp.x + 11f)
                vc.r = Mathf.Max(vc.r, (1f - S01((Mathf.Abs(pz + Mathf.Sin(x * 0.6f) * 0.4f) - 0.5f) / 0.8f)) * 0.7f);
        }
        h = Mathf.Lerp(h, -0.08f, flat);

        float zc = CliffZ(x);
        float back = S01((z - zc - 2f) / 12f);
        float edge = x - back * Fbm(x * 0.06f + 3f, z * 0.06f + 9f) * 9f;
        float ext = 1f - S01((edge - (cliffMaxX - 6f)) / (20f + 8f * back));
        float face = S01((z - (zc - 0.6f)) / 2.4f) * ext;
        float plateau = cliffHeight + (Fbm(x * 0.08f, z * 0.08f) - 0.5f) * 0.4f + back * Fbm(x * 0.07f + 5f, z * 0.07f) * 2.2f + S01((z - zc - 10f) / 25f) * 4f;
        if (face > 0f) h = Mathf.Lerp(h, Mathf.Max(h, plateau), face);

        Vector2 p = new Vector2(x, z);
        float along; Vector2 dir;

        if (z > zc - 1f && streamPoly.Count > 0)
        {
            float ds = ClosestFast(streamPoly, streamLens, streamTotal, p, out along, out dir);
            float lvl = StreamLevel();
            float target = lvl - 0.5f + 0.5f * S01(ds / (streamWidth * 0.5f)) + Mathf.Max(0f, ds - streamWidth * 0.5f) * 0.7f;
            if (target < h) { h = Mathf.Lerp(h, target, ext); }
            vc.g = Mathf.Max(vc.g, 1f - S01((ds - streamWidth * 0.5f) / 1.5f));
        }

        float dp = Vector2.Distance(p, poolCenter);
        {
            float target = poolLevel - 1.5f * (1f - S01(dp / poolRadius)) + 0.1f + Mathf.Max(0f, dp - poolRadius) * 0.45f;
            h = Mathf.Min(h, target + face * 40f);
            vc.g = Mathf.Max(vc.g, 1f - S01((dp - poolRadius) / 3.5f));
            vc.b = Mathf.Max(vc.b, (1f - S01((dp - poolRadius - 1f) / 5f)) * 0.8f);
        }

        if (riverPoly.Count > 0)
        {
            float d = ClosestFast(riverPoly, riverLens, riverTotal, p, out along, out dir);
            float half = riverWidth * 0.5f * (1f + 0.15f * Mathf.Sin(along * 40f));
            float lvl = RiverLevel(along);
            float target = lvl - riverDepth + riverDepth * S01(d / half) + 0.08f + Mathf.Max(0f, d - half) * 0.5f;
            h = Mathf.Min(h, target + face * 40f);
            vc.g = Mathf.Max(vc.g, 1f - S01((d - half) / 2.2f));
            vc.r = Mathf.Max(vc.r, (1f - S01((d - half - 0.3f) / 1.2f)) * 0.6f);
        }

        float dc = zc - z;
        if (dc > -1f && dc < 6f) vc.b = Mathf.Max(vc.b, (1f - S01(dc / 6f)) * 0.5f * ext);

        return h;
    }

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

    bool InsideBore(float x, float z, float low, float high)
    {
        float zc = CliffZ(x);
        if (high > caveFloorY - 0.02f && Mathf.Abs(x - caveX) < caveWidth * 0.5f + 0.6f && z > zc - 0.9f && z < zc + caveDepth + 1f && low < caveFloorY + caveHeight + 0.3f) return true;
        if (Mathf.Abs(x - tunnelX) < tunnelWidth * 0.5f + 0.6f && z > zc - 0.9f && z < zc + tunnelDepth + 1f && low < tunnelHeight + 0.3f) return true;
        return false;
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
        var t = new List<int>(n * n * 6);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * row + i, b = a + row;
                Vector3 c = (v[a] + v[b + 1]) * 0.5f;
                float low = Mathf.Min(Mathf.Min(v[a].y, v[a + 1].y), Mathf.Min(v[b].y, v[b + 1].y));
                float high = Mathf.Max(Mathf.Max(v[a].y, v[a + 1].y), Mathf.Max(v[b].y, v[b + 1].y));
                if (InsideBore(c.x, c.z, low, high)) continue;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        var m = new Mesh { name = "Final_Ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v; m.colors = col; m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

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
        Vector3 outward = new Vector3(dz, 0f, -1f).normalized;
        Vector3 basePos = new Vector3(x, y, zc - 0.25f);
        return basePos + outward * CliffPush(x, y) * Mathf.Lerp(0.2f, 1f, CliffExtent(x));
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

    float FallBackZ(float y)
    {
        float lip = CliffZ(caveX);
        float upper = Mathf.Lerp(lip - 1.55f, lip + 0.25f, Mathf.InverseLerp(7.5f, 10.2f, y));
        return Mathf.Lerp(lip - 2.3f, upper, Mathf.InverseLerp(5f, 7.5f, y));
    }

    Mesh BuildCliff()
    {
        int cols = Mathf.CeilToInt((cliffMaxX + 14.5f - cliffMinX) / cliffCell);
        float y0 = -1.8f, y1 = cliffHeight + 0.2f;
        int rows = Mathf.CeilToInt((y1 - y0) / cliffCell);
        int lipRows = 4;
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
                    top.y = Mathf.Lerp(Height(x, top.z - 2f), y1, CliffExtent(x));
                    float k = (j - rows) / (float)lipRows;
                    float z = Mathf.Lerp(top.z, CliffZ(x) + 2.6f, k);
                    p = new Vector3(x, Mathf.Lerp(top.y, Height(x, z) + 0.05f, k * k), z);
                    p.y = j == R ? Height(x, z) - 0.25f : Mathf.Max(p.y, Height(x, z) + 0.03f);
                }
                float notch = 1f - S01((Mathf.Abs(x - caveX) - streamWidth * 0.5f) / 1.1f);
                p.y = Mathf.Min(p.y, Mathf.Lerp(p.y, StreamLevel() - 0.3f, notch));
                if (p.y > 5f) p.z = Mathf.Max(p.z, Mathf.Lerp(p.z, FallBackZ(p.y), notch));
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
        var n = m.normals;
        for (int k = 0; k < n.Length; k++)
            if (n[k].sqrMagnitude < 0.5f) n[k] = new Vector3(0f, 0.7071f, -0.7071f);
        m.normals = n;
        return m;
    }

    Mesh BuildTube(float cx, float floorY, float w, float h, float depth, bool cave)
    {
        int around = 28, along = Mathf.CeilToInt(depth / 0.4f);
        var v = new List<Vector3>();
        var c = new List<Color>();
        var t = new List<int>();
        float zc = CliffZ(cx);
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
                float u = i / (float)around;
                Vector2 q = ArchOutline(u, ww, hh);
                float noise = cave ? (Fbm((q.x + cx) * 0.7f, z * 0.7f + q.y) - 0.5f) * 0.5f : (Fbm(q.x * 0.5f, z * 0.5f) - 0.5f) * 0.12f;
                Vector2 dirOut = q - new Vector2(0f, hh * 0.45f);
                if (q.y < 0.01f) dirOut = Vector2.down;
                Vector2 qq = q + dirOut.normalized * Mathf.Max(0f, noise) * (q.y < 0.01f ? 0.15f : 1f);
                v.Add(new Vector3(cx + qq.x + bend, floorY + qq.y, z));
                float dark = Mathf.Lerp(1f, cave ? 0.06f : 0.1f, S01(s * 1.4f));
                c.Add(new Color(q.y < 0.05f ? 0.9f : 0.05f, cave ? 0.45f : 0.1f, 0f, dark));
            }
        }
        int stride = around + 1;
        for (int j = 0; j < along; j++)
            for (int i = 0; i < around; i++)
            {
                int a = j * stride + i, b = a + stride;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        if (cave)
        {
            int sill = v.Count;
            for (int k = 0; k <= 8; k++)
            {
                float x = cx + Mathf.Lerp(-0.5f, 0.5f, k / 8f) * (w + 1.2f);
                v.Add(new Vector3(x, floorY + 0.01f, startZ + 0.05f)); c.Add(new Color(0.1f, 0.8f, 0.6f, 1f));
                v.Add(new Vector3(x, floorY - 1.6f, startZ - 0.25f)); c.Add(new Color(0.1f, 0.8f, 0.8f, 1f));
            }
            for (int k = 0; k < 8; k++)
            {
                int a = sill + k * 2;
                t.Add(a); t.Add(a + 2); t.Add(a + 1);
                t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
            }
        }
        int center = v.Count;
        float endZ = startZ + depth;
        v.Add(new Vector3(cx + (cave ? Mathf.Sin(2.2f) * 0.8f : 0f), floorY + h * 0.3f, endZ + 0.3f));
        c.Add(new Color(0.9f, 0.3f, 0f, cave ? 0.05f : 0.08f));
        int last = along * stride;
        for (int i = 0; i < around; i++) { t.Add(last + i); t.Add(center); t.Add(last + i + 1); }

        var m = new Mesh { name = cave ? "Final_Cave" : "Final_Tunnel" };
        m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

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
                if (ymax - ymin > 0.4f) continue;
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(b); t.Add(c); t.Add(d);
            }
        var m = new Mesh { name = "Final_Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, flow); m.SetColors(col); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    public bool WaterAt(float x, float z, out float level, out Vector2 flow, out float foam)
    {
        Vector2 p = new Vector2(x, z);
        level = 0f; flow = Vector2.zero; foam = 0f;
        float along; Vector2 dir;

        float zc = CliffZ(x);
        if (z > zc + 0.7f && streamPoly.Count > 0)
        {
            float ds = ClosestFast(streamPoly, streamLens, streamTotal, p, out along, out dir);
            if (ds < streamWidth * 0.5f + Mathf.Lerp(0.1f, 1.2f, S01((z - zc - 1.2f) / 1.5f)))
            {
                level = StreamLevel();
                flow = -dir * 1.2f;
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

    public void EnsureReady()
    {
        Instance = this;
        if (riverPoly.Count == 0) { BuildPolylines(); CacheLengths(); }
        if (rail == null && railway != null) rail = railway.GetComponent<Final_Railway>();
    }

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

    public float Slope(float x, float z)
    {
        float e = 0.5f;
        float dx = Height(x + e, z) - Height(x - e, z);
        float dz = Height(x, z + e) - Height(x, z - e);
        return Mathf.Sqrt(dx * dx + dz * dz) / (2f * e);
    }

    public bool NearCliffFace(float x, float z, float margin)
    {
        if (x < cliffMinX || x > cliffMaxX) return false;
        float zc = CliffZ(x);
        return z > zc - 1.8f - margin && z < zc + 3.2f;
    }
}
