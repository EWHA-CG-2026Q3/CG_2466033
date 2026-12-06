using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;

// [기말] ProBuilder 메시: Extrude 3회 + 정점 이동
public static class Final_BuildMineCart
{
    [MenuItem("Final/Build Mine Cart (ProBuilder)")]
    public static GameObject Build()
    {
        var old = GameObject.Find("MineCart_ProBuilder");
        if (old != null) Object.DestroyImmediate(old);

        const float width = 1.15f, length = 2.0f, height = 0.4f, lift = 0.42f;
        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(width, height, length));
        pb.gameObject.name = "MineCart_ProBuilder";

        Vector3[] p = pb.positions.ToArray();
        for (int i = 0; i < p.Length; i++) p[i] += Vector3.up * (lift + height * 0.5f);
        pb.positions = p;

        Face top = FindFace(pb, Vector3.up);
        Face bottom = FindFace(pb, Vector3.down);

        pb.Extrude(new[] { top }, ExtrudeMethod.FaceNormal, 0.55f);
        ScaleFace(pb, top, new Vector3(1.22f, 1f, 1.12f));

        pb.Extrude(new[] { top }, ExtrudeMethod.FaceNormal, 0f);
        ScaleFace(pb, top, new Vector3((width * 1.22f - 0.12f) / (width * 1.22f), 1f, (length * 1.12f - 0.12f) / (length * 1.12f)));

        pb.Extrude(new[] { top }, ExtrudeMethod.FaceNormal, -0.8f);
        ScaleFace(pb, top, new Vector3(0.9f, 1f, 0.94f));

        pb.Extrude(new[] { bottom }, ExtrudeMethod.FaceNormal, 0.08f);
        ScaleFace(pb, bottom, new Vector3(0.82f, 1f, 0.9f));

        DentCorner(pb, new Vector3(1f, 1f, 1f), new Vector3(-0.03f, -0.07f, -0.02f));

        foreach (var f in pb.faces)
        {
            var uv = f.uv;
            uv.scale = Vector2.one * 0.8f;
            f.uv = uv;
        }

        pb.ToMesh();
        pb.Refresh();

        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Final/Materials/Mat_Final_RustCart.mat");
        if (mat != null) pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Undo.RegisterCreatedObjectUndo(pb.gameObject, "Build Mine Cart");
        return pb.gameObject;
    }

    static Face FindFace(ProBuilderMesh pb, Vector3 dir)
    {
        Face best = null; float bestDot = -2f;
        foreach (var f in pb.faces)
        {
            float d = Vector3.Dot(UnityEngine.ProBuilder.Math.Normal(pb, f), dir);
            if (d > bestDot) { bestDot = d; best = f; }
        }
        return best;
    }

    static void ScaleFace(ProBuilderMesh pb, Face face, Vector3 scale)
    {
        List<int> idx = pb.GetCoincidentVertices(face.distinctIndexes);
        Vector3[] p = pb.positions.ToArray();
        Vector3 c = Vector3.zero;
        foreach (int i in face.distinctIndexes) c += p[i];
        c /= face.distinctIndexes.Count;
        foreach (int i in idx)
        {
            Vector3 d = p[i] - c;
            p[i] = c + Vector3.Scale(d, scale);
        }
        pb.positions = p;
    }

    static void DentCorner(ProBuilderMesh pb, Vector3 corner, Vector3 offset)
    {
        Vector3[] p = pb.positions.ToArray();
        int best = 0; float bestScore = float.MinValue;
        for (int i = 0; i < p.Length; i++)
        {
            float s = Vector3.Dot(p[i], corner);
            if (s > bestScore) { bestScore = s; best = i; }
        }
        foreach (int i in pb.GetCoincidentVertices(new[] { best })) p[i] += offset;
        pb.positions = p;
    }
}
