using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class Final_JungleProps : MonoBehaviour
{
    [System.Serializable]
    public struct MonkeySpot
    {
        public Vector3 position;
        public float yaw;
        public Final_Monkey.Pose pose;
        public float size;
        public Final_Monkey.Motion motion;
        public float runRadius;
        public float runPhase;
    }

    [System.Serializable]
    public struct PileSpot
    {
        public Vector3 position;
        public int bunches;
        public float radius;
    }

    public Material furMaterial;
    public Material bananaMaterial;
    public MonkeySpot[] monkeys;
    public PileSpot[] piles;

    void OnEnable() { BuildProps(); }

    [ContextMenu("Build Props")]
    public void BuildProps()
    {
        ClearProps();

        Transform root = new GameObject("GeneratedProps").transform;
        root.gameObject.hideFlags = HideFlags.DontSave;
        root.SetParent(transform, false);
        Physics.SyncTransforms();

        if (monkeys != null)
            for (int i = 0; i < monkeys.Length; i++)
            {
                MonkeySpot s = monkeys[i];
                var g = new GameObject("Monkey_" + i);
                g.hideFlags = HideFlags.DontSave;
                g.transform.SetParent(root, true);
                g.transform.position = Ground(s.position);
                g.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
                var m = g.AddComponent<Final_Monkey>();
                m.furMaterial = furMaterial;
                m.pose = s.pose;
                m.size = s.size > 0f ? s.size : 1f;
                m.seed = i + 1;
                m.motion = s.motion;
                if (s.motion != Final_Monkey.Motion.None) m.excitement = 0.85f;
                if (s.motion == Final_Monkey.Motion.Run)
                {
                    m.runCenter = s.position;
                    m.runRadius = s.runRadius > 0f ? s.runRadius : 1f;
                    m.runPhase = s.runPhase;
                }
                m.Build();
            }

        if (piles != null && bananaMaterial != null)
            for (int p = 0; p < piles.Length; p++)
            {
                var rng = new System.Random(500 + p);
                System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);
                PileSpot s = piles[p];
                for (int b = 0; b < s.bunches; b++)
                {
                    float a = R(0f, 6.28f), d = Mathf.Sqrt(R(0f, 1f)) * s.radius;
                    Vector3 pos = Ground(s.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d));
                    float stack = (1f - d / Mathf.Max(0.01f, s.radius)) * 0.35f;
                    var g = new GameObject("Bananas");
                    g.hideFlags = HideFlags.DontSave;
                    g.transform.SetParent(root, true);
                    g.transform.position = pos + Vector3.up * (0.12f + stack * R(0.3f, 1f));
                    g.transform.rotation = Quaternion.Euler(R(75f, 105f), R(0f, 360f), R(-15f, 15f));
                    g.AddComponent<MeshFilter>().sharedMesh = Final_BananaBunch.Get(100 + p * 13 + b % 7);
                    g.AddComponent<MeshRenderer>().sharedMaterial = bananaMaterial;
                }
            }
    }

    Vector3 Ground(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out hit, 6f)) return hit.point;
        return p;
    }

    [ContextMenu("Clear Props")]
    public void ClearProps()
    {
        Transform old = transform.Find("GeneratedProps");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedProps");
        }
    }
}
