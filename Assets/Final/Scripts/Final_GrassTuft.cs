using System.Collections.Generic;
using UnityEngine;

// 낮은 풀 덤불 (중간 코멘트 C-928 "큰 식물 사이 바닥이 비어 보임" 반영)
// 반복문으로 가는 풀잎 여러 장을 사방으로 휘어지게 만들어 한 메시로 합침
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_GrassTuft : MonoBehaviour
{
    [Range(4, 60)] public int bladeCount = 26;
    public float bladeHeight = 0.55f;
    public float bladeWidth = 0.025f;
    public float spread = 0.25f;
    public Material material;

    void OnEnable() { Build(); }

    [ContextMenu("Rebuild Tuft")]
    public void Build()
    {
        Vector3 wp = transform.position;
        var rng = new System.Random(Mathf.RoundToInt(wp.x * 131f) * 31337 + Mathf.RoundToInt(wp.z * 71f));
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        const int steps = 4;
        for (int i = 0; i < bladeCount; i++)
        {
            float az = R(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            Vector3 basePos = dir * R(0f, spread);
            float h = bladeHeight * R(0.55f, 1.15f);
            float lean = R(0.15f, 0.7f);
            float w = bladeWidth * R(0.7f, 1.3f);
            int s0 = v.Count;
            for (int k = 0; k <= steps; k++)
            {
                float u = k / (float)steps;
                // 위로 갈수록 바깥으로 휘고 처짐 (2차 곡선)
                Vector3 c = basePos + Vector3.up * (h * u) + dir * (h * lean * u * u);
                c.y -= h * lean * 0.35f * u * u * u;
                float ww = w * (1f - u * 0.9f);
                v.Add(c - side * ww); uv.Add(new Vector2(u, 0f));
                v.Add(c + side * ww); uv.Add(new Vector2(u, 1f));
            }
            for (int k = 0; k < steps; k++)
            {
                int a = s0 + k * 2;
                t.Add(a); t.Add(a + 2); t.Add(a + 1);
                t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
            }
        }
        var mesh = new Mesh { name = "GrassTuft" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (material != null) GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
