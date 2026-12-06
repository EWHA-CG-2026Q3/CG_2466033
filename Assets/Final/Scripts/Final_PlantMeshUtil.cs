using System.Collections.Generic;
using UnityEngine;

// 식물 메시 후처리
// 중간 장면의 잎은 앞면 삼각형과 뒤집은 삼각형이 같은 정점을 같이 써서
// RecalculateNormals()에서 두 방향의 normal이 서로 상쇄되었음(조명이 평평하고 얼룩져 보인 원인).
// → 뒤집힌 중복 삼각형을 지우고 normal을 다시 계산, 양면은 셰이더(Cull Off)가 그림
// → UV가 없는 잎에는 잎자루→잎끝(u), 가장자리→가장자리(v) 좌표를 자동으로 만들어 셰이더의 잎맥/갈변 계산에 씀
public static class Final_PlantMeshUtil
{
    public static void Finish(Mesh mesh)
    {
        RemoveReversedDuplicates(mesh);
        mesh.RecalculateNormals();
        if (mesh.uv == null || mesh.uv.Length != mesh.vertexCount)
            AutoLeafUV(mesh);
        mesh.RecalculateBounds();
    }

    static void RemoveReversedDuplicates(Mesh mesh)
    {
        int[] tris = mesh.triangles;
        var seen = new HashSet<long>();
        var kept = new List<int>(tris.Length);
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            if (a == b || b == c || a == c) continue;
            int lo = Mathf.Min(a, Mathf.Min(b, c));
            int hi = Mathf.Max(a, Mathf.Max(b, c));
            int mid = a + b + c - lo - hi;
            long key = ((long)lo << 42) | ((long)mid << 21) | (long)hi;
            if (!seen.Add(key)) continue;
            kept.Add(a); kept.Add(b); kept.Add(c);
        }
        if (kept.Count != tris.Length)
            mesh.triangles = kept.ToArray();
    }

    static void AutoLeafUV(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;
        Vector3[] n = mesh.normals;
        int count = v.Length;
        if (count == 0) return;

        Vector3 origin = v[0];
        if (count >= 3) origin = (v[0] + v[1] + v[2]) / 3f;

        // 잎끝: 잎자루에서 가장 먼 정점
        Vector3 far = origin;
        float best = -1f;
        for (int i = 0; i < count; i++)
        {
            float d = (v[i] - origin).sqrMagnitude;
            if (d > best) { best = d; far = v[i]; }
        }
        Vector3 dir = (far - origin).normalized;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;

        Vector3 avgN = Vector3.zero;
        for (int i = 0; i < n.Length; i++) avgN += n[i];
        if (avgN.sqrMagnitude < 1e-6f) avgN = Vector3.up;
        Vector3 lateral = Vector3.Cross(avgN.normalized, dir);
        if (lateral.sqrMagnitude < 1e-6f) lateral = Vector3.Cross(Vector3.up, dir);
        if (lateral.sqrMagnitude < 1e-6f) lateral = Vector3.right;
        lateral.Normalize();

        float maxProj = 1e-4f, maxLat = 1e-4f;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = v[i] - origin;
            maxProj = Mathf.Max(maxProj, Vector3.Dot(p, dir));
            maxLat = Mathf.Max(maxLat, Mathf.Abs(Vector3.Dot(p, lateral)));
        }

        Vector2[] uv = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 p = v[i] - origin;
            float u = Mathf.Clamp01(Vector3.Dot(p, dir) / maxProj);
            float s = Vector3.Dot(p, lateral) / maxLat;
            uv[i] = new Vector2(u, Mathf.Clamp01(0.5f + 0.5f * s));
        }
        mesh.uv = uv;
    }
}
