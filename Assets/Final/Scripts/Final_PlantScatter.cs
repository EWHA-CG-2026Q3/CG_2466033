using System.Collections.Generic;
using UnityEngine;

// 식물 자동 배치 (중간 장면 스크립트를 다시 씀)
// 중간 코멘트 반영
//  - C-928 식물끼리 파고듦 → 종 사이에도 적용되는 전역 최소 간격(격자 해시로 이웃만 검사)
//  - C-928 바닥이 비어 보임 → 낮은 풀 덤불·고사리를 큰 식물 사이에 채움
//  - C-870 비슷한 색이 뭉개짐 → 노이즈로 '군락 지대'를 나눠 같은 종끼리 모이게 함(바나나 숲, 대나무 숲 …)
// 지형(Final_Landscape)의 높이를 따라 심고, 물·절벽 면·철길·정자·오솔길은 피함
// 생성물은 장면 파일에 저장하지 않고(HideFlags.DontSave) 열 때마다 같은 seed로 다시 만듦
[ExecuteAlways]
public class Final_PlantScatter : MonoBehaviour
{
    [Header("Ground")]
    public Final_Landscape landscape;
    public float innerHalf = 34f;       // 촘촘히 심는 영역 (정사각형 반지름)
    public float outerHalf = 62f;       // 바깥 언덕까지

    [Header("Plant Originals")]
    public GameObject bamboo, banana, alocasia, monstera, palm, fern, grass;

    [Header("Plant Counts (inner)")]
    public int bambooCount = 34;
    public int bananaCount = 70;
    public int alocasiaCount = 70;
    public int monsteraCount = 60;
    public int palmCount = 26;
    public int fernCount = 260;
    public int grassCount = 650;

    [Header("Outer / Plateau")]
    public int outerTreeCount = 160;
    public int plateauCount = 90;

    [Header("Placement")]
    public int randomSeed = 1234;
    public float spacingScale = 0.75f;

    [Header("Keep Clear")]
    public Transform pavilion;
    public float pavilionHalfWidth = 3.4f;
    public Transform railway;
    public float railwayHalfWidth = 2.4f;
    public Transform[] exclusionCenters;
    public float[] exclusionRadii;

    System.Random rng;
    Dictionary<long, List<Vector4>> grid;     // xyz = 위치, w = 반지름
    const float Cell = 2f;
    Final_Railway rail;

    void OnEnable()
    {
        ScatterPlants();
    }

    float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    [ContextMenu("Scatter Plants")]
    public void ScatterPlants()
    {
        ClearPlants();
        if (landscape == null) landscape = FindAnyObjectByType<Final_Landscape>();
        if (landscape == null) return;
        landscape.EnsureReady();
        rail = railway != null ? railway.GetComponent<Final_Railway>() : null;

        GameObject root = new GameObject("GeneratedPlants");
        root.transform.SetParent(transform, false);
        root.hideFlags = HideFlags.DontSave;

        rng = new System.Random(randomSeed);
        grid = new Dictionary<long, List<Vector4>>();

        // 큰 것부터: 큰 식물이 자리를 먼저 잡고, 작은 식물이 사이를 채움
        Scatter(palm, palmCount, 0.9f, 1.3f, 1.8f, innerHalf, Zone.Palm, root.transform);
        Scatter(banana, bananaCount, 0.85f, 1.25f, 1.5f, innerHalf, Zone.Banana, root.transform);
        Scatter(bamboo, bambooCount, 0.8f, 1.2f, 1.3f, innerHalf, Zone.Bamboo, root.transform);
        Scatter(alocasia, alocasiaCount, 0.75f, 1.15f, 0.9f, innerHalf, Zone.Under, root.transform);
        Scatter(monstera, monsteraCount, 0.75f, 1.15f, 0.9f, innerHalf, Zone.Under, root.transform);
        Scatter(fern, fernCount, 0.6f, 1.1f, 0.55f, innerHalf, Zone.Any, root.transform);
        Scatter(grass, grassCount, 0.7f, 1.4f, 0.25f, innerHalf, Zone.Any, root.transform);

        // 바깥 언덕: 큰 나무 위주로 성기게 → 장면 경계가 숲으로 막혀 보이게
        GameObject[] big = { banana, palm, bamboo, banana };
        for (int i = 0; i < outerTreeCount; i++)
            Scatter(big[i % big.Length], 1, 0.9f, 1.4f, 2.2f, outerHalf, Zone.Outer, root.transform);

        // 절벽 위 고원
        GameObject[] top = { bamboo, banana, palm, alocasia, fern, fern };
        for (int i = 0; i < plateauCount; i++)
            Scatter(top[i % top.Length], 1, 0.8f, 1.2f, 1.2f, outerHalf, Zone.Plateau, root.transform);

        Debug.Log("[Final_PlantScatter] " + root.transform.childCount + " plants");
    }

    enum Zone { Any, Palm, Banana, Bamboo, Under, Outer, Plateau }

    // 노이즈로 나눈 군락 지대: 바나나 숲 / 대나무 숲 / 야자 / 그늘 식물
    float ZoneWeight(Zone z, float x, float y)
    {
        float n1 = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 7.7f);
        float n2 = Mathf.PerlinNoise(x * 0.06f + 11.3f, y * 0.06f + 1.9f);
        switch (z)
        {
            case Zone.Banana: return Mathf.Clamp01((n1 - 0.35f) * 3f);
            case Zone.Bamboo: return Mathf.Clamp01((0.5f - n1) * 3f) * Mathf.Clamp01((n2 - 0.3f) * 3f);
            case Zone.Palm: return Mathf.Clamp01((0.55f - n2) * 2.5f);
            case Zone.Under: return 0.4f + 0.6f * n2;
            default: return 1f;
        }
    }

    void Scatter(GameObject original, int count, float minScale, float maxScale,
        float radius, float half, Zone zone, Transform parent)
    {
        if (original == null) return;
        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                float x = Range(-half, half);
                float z = Range(-half, half);

                if (zone == Zone.Outer && Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < innerHalf - 2f) continue;
                if (zone == Zone.Plateau)
                {
                    if (z < landscape.CliffZ(x) + 3.5f || x > landscape.cliffMaxX - 8f) continue;
                }
                else if (zone != Zone.Outer && z > landscape.CliffZ(x) - 1.5f) continue;

                if (Range(0f, 1f) > ZoneWeight(zone, x, z)) continue;
                if (Excluded(x, z, radius)) continue;

                float scale = Range(minScale, maxScale);
                float r = radius * scale * spacingScale;
                if (TooClose(x, z, r)) continue;

                float y = landscape.Height(x, z);
                Place(original, new Vector3(x, y - 0.05f, z), scale, parent);
                AddToGrid(x, z, r);
                break;
            }
        }
    }

    void Place(GameObject original, Vector3 pos, float scale, Transform parent)
    {
        GameObject plant = Instantiate(original);
        plant.name = original.name + "_Auto";
        plant.hideFlags = HideFlags.DontSave;
        plant.transform.SetParent(parent, true);
        plant.transform.position = pos;
        plant.transform.rotation = Quaternion.Euler(Range(-3f, 3f), Range(0f, 360f), Range(-3f, 3f));
        plant.transform.localScale = original.transform.localScale * scale;
        plant.SetActive(true);
    }

    long Key(int cx, int cz) { return ((long)cx << 32) ^ (uint)cz; }

    bool TooClose(float x, float z, float r)
    {
        int cx = Mathf.FloorToInt(x / Cell), cz = Mathf.FloorToInt(z / Cell);
        int reach = Mathf.CeilToInt((r + 2.5f) / Cell);
        for (int i = -reach; i <= reach; i++)
            for (int j = -reach; j <= reach; j++)
            {
                List<Vector4> list;
                if (!grid.TryGetValue(Key(cx + i, cz + j), out list)) continue;
                foreach (var o in list)
                {
                    float dx = o.x - x, dz = o.z - z;
                    float min = r + o.w;
                    if (dx * dx + dz * dz < min * min) return true;
                }
            }
        return false;
    }

    void AddToGrid(float x, float z, float r)
    {
        long k = Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
        List<Vector4> list;
        if (!grid.TryGetValue(k, out list)) { list = new List<Vector4>(); grid[k] = list; }
        list.Add(new Vector4(x, 0f, z, r));
    }

    bool Excluded(float x, float z, float radius)
    {
        float clear = Mathf.Min(radius, 1.2f);

        if (landscape.NearWater(x, z, 0.4f + clear * 0.5f)) return true;
        if (landscape.NearCliffFace(x, z, 0.3f)) return true;
        if (landscape.Slope(x, z) > 0.75f) return true;

        if (pavilion != null)
        {
            Vector3 c = pavilion.position;
            if (Mathf.Abs(x - c.x) < pavilionHalfWidth + clear && Mathf.Abs(z - c.z) < pavilionHalfWidth + clear) return true;
            // 정자 앞 오솔길(동쪽, 철길 방향)
            if (x > c.x && x < c.x + 11f && Mathf.Abs(z - (c.z - 0.5f)) < 1.3f + clear * 0.5f) return true;
            // 정자 입구 계단(남쪽)
            if (Mathf.Abs(x - (c.x + 0.6f)) < 1.6f && z < c.z && z > c.z - 9f) return true;
        }

        if (railway != null && rail != null)
        {
            Vector3 p = railway.InverseTransformPoint(new Vector3(x, 0f, z));
            float halfLength = rail.length * 0.5f;
            if (Mathf.Abs(p.z) <= halfLength + 1f)
            {
                float t = Mathf.InverseLerp(-halfLength, halfLength, p.z);
                float u = Mathf.Clamp01(Mathf.InverseLerp(rail.curveStart, rail.curveEnd, t));
                float centerX = rail.curveAmount * u * u * (3f - 2f * u);
                if (Mathf.Abs(p.x - centerX) < railwayHalfWidth + clear) return true;
            }
        }

        if (exclusionCenters != null && exclusionRadii != null)
        {
            int n = Mathf.Min(exclusionCenters.Length, exclusionRadii.Length);
            for (int i = 0; i < n; i++)
            {
                if (exclusionCenters[i] == null) continue;
                Vector3 c = exclusionCenters[i].position;
                float dx = x - c.x, dz = z - c.z;
                if (dx * dx + dz * dz < exclusionRadii[i] * exclusionRadii[i]) return true;
            }
        }
        return false;
    }

    [ContextMenu("Clear Generated Plants")]
    public void ClearPlants()
    {
        Transform old = transform.Find("GeneratedPlants");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedPlants");
        }
    }
}
