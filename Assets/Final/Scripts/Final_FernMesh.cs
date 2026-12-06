using UnityEngine;
using System.Collections.Generic;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_FernMesh : MonoBehaviour
{
    [Header("Fern Shape")]
    [Range(5, 40)] public int frondCount = 30;
    public float plantHeight = 1.6f;
    public float frondLength = 2.0f;
    public float frondWidth = 0.45f;
    public float stemRadius = 0.018f;

    [Header("Materials")]
    public Material stemMaterial;
    public Material leafMaterial;

    void OnEnable()
    {
        BuildFern();
    }

    // 모든 잎자루/잎을 한 메시로 모음 (중간 장면은 잎마다 오브젝트였음 → 수천 개 오브젝트)
    List<Vector3> sv, lv; List<int> st, lt; List<Vector2> luv; List<Color> lc;

    [ContextMenu("Rebuild Fern")]
    void BuildFern()
    {
        if (plantHeight <= 0f || frondLength <= 0f || frondWidth <= 0f || stemRadius <= 0f) return;

        Transform old = transform.Find("GeneratedFern");
        if (old != null) { old.gameObject.SetActive(false); DestroyImmediate(old.gameObject); }

        GameObject root = new GameObject("GeneratedFern");
        root.transform.SetParent(transform, false);
        root.hideFlags = HideFlags.DontSave;

        sv = new List<Vector3>(); st = new List<int>();
        lv = new List<Vector3>(); lt = new List<int>(); luv = new List<Vector2>(); lc = new List<Color>();

        Vector3 wp = transform.position;
        var rng = new System.Random(Mathf.RoundToInt(wp.x * 57f) * 9973 + Mathf.RoundToInt(wp.z * 83f));
        int count = Mathf.Clamp(frondCount, 5, 30);
        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float variation = 0.75f + 0.35f * (float)rng.NextDouble();
            // 가운데 잎은 서고, 바깥 잎은 눕는 로제트
            float lift = (i % 3 == 0) ? 1.0f : (i % 3 == 1) ? 0.75f : 0.5f;
            CreateFrond(direction, frondLength * variation, frondWidth, plantHeight * lift, (float)rng.NextDouble());
        }

        CreateMeshObject(root.transform, "FernStems", sv, st, stemMaterial);
        var go = new GameObject("FernFronds");
        go.transform.SetParent(root.transform, false);
        var m = new Mesh { name = "FernFronds" };
        m.SetVertices(lv); m.SetUVs(0, luv); m.SetColors(lc); m.SetTriangles(lt, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        if (leafMaterial != null) mr.sharedMaterial = leafMaterial;
    }

    Vector3 FrondCenter(Vector3 direction, float length, float height, float u)
    {
        Vector3 p = direction * (length * u);
        // 처음에는 위로 올라갔다가 끝으로 갈수록 처짐
        p.y = height * Mathf.Sin(u * Mathf.PI * 0.75f) - 0.65f * length * 0.5f * u * u;
        return p;
    }

    void CreateFrond(Vector3 direction, float length, float width, float height, float rand)
    {
        int segments = 14;
        Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;

        // 1. 잎자루 아래쪽(잎이 없는 부분)만 가는 튜브로
        int sides = 4, row = sides + 1;
        int s0 = sv.Count;
        for (int j = 0; j <= 3; j++)
        {
            float u = j / 3f * 0.14f;
            Vector3 c = FrondCenter(direction, length, height, u);
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                sv.Add(c + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * stemRadius);
            }
        }
        for (int j = 0; j < 3; j++)
            for (int k = 0; k < sides; k++)
            {
                int a = s0 + j * row + k, b = a + row;
                st.Add(a); st.Add(b); st.Add(a + 1); st.Add(a + 1); st.Add(b); st.Add(b + 1);
            }

        // 2. 잎: 주맥을 따라 세 줄(왼쪽 가장자리-주맥-오른쪽 가장자리) 띠, 실제 고사리 잎 사진(알파)을 UV로 입힘
        //    u = 잎자루→잎끝, v = 왼→오른. 양옆은 살짝 아래로 처져 V자 단면
        Color tint = Color.Lerp(new Color(0.85f, 0.95f, 0.8f, 1f), new Color(1f, 1f, 0.85f, 1f), rand);
        int l0 = lv.Count;
        for (int j = 0; j <= segments; j++)
        {
            float u = j / (float)segments;
            Vector3 c = FrondCenter(direction, length, height, u);
            Vector3 c2 = FrondCenter(direction, length, height, Mathf.Min(1f, u + 0.02f));
            Vector3 t = (c2 - c).normalized;
            Vector3 up = Vector3.Cross(t, side).normalized;
            if (up.y < 0f) up = -up;
            float w = width * 0.5f;
            float droop = w * 0.35f;
            lv.Add(c - side * w - up * droop); luv.Add(new Vector2(u, 0f)); lc.Add(tint);
            lv.Add(c + up * 0.01f); luv.Add(new Vector2(u, 0.5f)); lc.Add(tint);
            lv.Add(c + side * w - up * droop); luv.Add(new Vector2(u, 1f)); lc.Add(tint);
        }
        for (int j = 0; j < segments; j++)
        {
            int a = l0 + j * 3, b = a + 3;
            lt.Add(a); lt.Add(b); lt.Add(a + 1); lt.Add(a + 1); lt.Add(b); lt.Add(b + 1);
            lt.Add(a + 1); lt.Add(b + 1); lt.Add(a + 2); lt.Add(a + 2); lt.Add(b + 1); lt.Add(b + 2);
        }
    }

    void CreateMeshObject(
        Transform parent,
        string objectName,
        List<Vector3> vertices,
        List<int> triangles,
        Material material,
        List<Color> colors = null)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(parent, false);

        MeshFilter filter = obj.AddComponent<MeshFilter>();
        MeshRenderer renderer = obj.AddComponent<MeshRenderer>();

        Mesh mesh = new Mesh();
        mesh.name = objectName;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);

        if (colors != null && colors.Count == vertices.Count)
            mesh.SetColors(colors);

        Final_PlantMeshUtil.Finish(mesh);
        mesh.RecalculateBounds();

        filter.sharedMesh = mesh;

        if (material != null)
            renderer.sharedMaterial = material;
    }
}