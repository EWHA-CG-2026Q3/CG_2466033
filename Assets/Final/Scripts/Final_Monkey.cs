using System.Collections.Generic;
using UnityEngine;

// [기말] 변환: 관절 계층(엉덩이→척추→가슴→어깨→팔꿈치→손목) 회전으로 자세·애니메이션
[ExecuteAlways]
public class Final_Monkey : MonoBehaviour
{
    public enum Pose { Sit, Crouch, Stand, Ride }

    public Pose pose = Pose.Sit;
    public float size = 1f;
    public Material furMaterial;
    public bool animate = true;
    public int seed = 1;
    [Range(0f, 1f)] public float excitement = 0.5f;

    Transform hips, spine, chest, neck, head;
    Transform[] shoulder = new Transform[2], elbow = new Transform[2], wrist = new Transform[2];
    Transform[] thigh = new Transform[2], knee = new Transform[2], ankle = new Transform[2];
    Vector3[] baseRot;
    Transform[] joints;
    float hipsY;

    static readonly Color Fur = new Color(1f, 1f, 1f, 1f);
        static readonly Color Skin = new Color(1f, 1f, 1f, 0f);
    static readonly Color Eye = new Color(0.12f, 0.1f, 0.08f, 0f);

    void OnEnable() { Build(); }

    void OnValidate()
    {
        if (isActiveAndEnabled && hips != null) ApplyPose(0f);
    }

    [ContextMenu("Rebuild Monkey")]
    public void Build()
    {
        Transform old = transform.Find("GeneratedMonkey");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedMonkey");
        }

        Transform root = new GameObject("GeneratedMonkey").transform;
        root.gameObject.hideFlags = HideFlags.DontSave;
        root.SetParent(transform, false);
        root.localScale = Vector3.one * size;

        hips = Joint("Hips", root, new Vector3(0f, 0.6f, 0f));
        Part(hips, "Pelvis", Ellipsoid(new Vector3(0f, 0.0f, -0.02f), new Vector3(0.15f, 0.12f, 0.13f), Fur));

        spine = Joint("Spine", hips, new Vector3(0f, 0.04f, 0f));
        Part(spine, "Torso", Torso());

        chest = Joint("Chest", spine, new Vector3(0f, 0.34f, 0f));
        Part(chest, "ShoulderHump", Combine(new List<Mesh>
        {
            Ellipsoid(new Vector3(0f, 0.02f, -0.02f), new Vector3(0.22f, 0.13f, 0.15f), Fur),
            Ellipsoid(new Vector3(0f, 0.09f, 0.0f), new Vector3(0.12f, 0.09f, 0.12f), Fur),
        }, "MonkeyHump"));
        neck = Joint("Neck", chest, new Vector3(0f, 0.1f, 0.1f));
        head = Joint("Head", neck, new Vector3(0f, 0.03f, 0.07f));
        BuildHead(head);

        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? -1f : 1f;
            shoulder[s] = Joint(s == 0 ? "ShoulderL" : "ShoulderR", chest, new Vector3(x * 0.18f, 0.0f, 0f));
            Part(shoulder[s], "UpperArm", Limb(0.46f, 0.075f, 0.058f, 0.012f, Fur, false));
            elbow[s] = Joint("Elbow", shoulder[s], new Vector3(0f, -0.46f, 0f));
            Part(elbow[s], "Forearm", Limb(0.44f, 0.058f, 0.044f, 0.01f, Fur, false));
            wrist[s] = Joint("Wrist", elbow[s], new Vector3(0f, -0.44f, 0f));
            Part(wrist[s], "Hand", Hand(x));

            thigh[s] = Joint(s == 0 ? "ThighL" : "ThighR", hips, new Vector3(x * 0.09f, -0.03f, 0f));
            Part(thigh[s], "Thigh", Limb(0.3f, 0.09f, 0.062f, 0.012f, Fur, false));
            knee[s] = Joint("Knee", thigh[s], new Vector3(0f, -0.3f, 0f));
            Part(knee[s], "Shin", Limb(0.28f, 0.062f, 0.042f, 0.008f, Fur, false));
            ankle[s] = Joint("Ankle", knee[s], new Vector3(0f, -0.28f, 0f));
            Part(ankle[s], "Foot", Foot());
        }

        joints = new[] { hips, spine, chest, neck, head, shoulder[0], shoulder[1], elbow[0], elbow[1],
            wrist[0], wrist[1], thigh[0], thigh[1], knee[0], knee[1], ankle[0], ankle[1] };
        ApplyPose(0f);
    }

    Transform Joint(string name, Transform parent, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.gameObject.hideFlags = HideFlags.DontSave;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    void Part(Transform parent, string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        if (furMaterial != null) r.sharedMaterial = furMaterial;
    }

    void BuildHead(Transform h)
    {
        var parts = new List<Mesh>
        {
            Ellipsoid(new Vector3(0f, 0.07f, -0.01f), new Vector3(0.11f, 0.1f, 0.11f), Fur),
            Ellipsoid(new Vector3(0f, 0.045f, 0.06f), new Vector3(0.08f, 0.075f, 0.06f), Skin),
            Ellipsoid(new Vector3(0f, 0.0f, 0.115f), new Vector3(0.058f, 0.05f, 0.065f), Skin),
            Ellipsoid(new Vector3(0f, -0.035f, 0.11f), new Vector3(0.048f, 0.022f, 0.052f), Skin),
            Ellipsoid(new Vector3(0f, 0.1f, 0.07f), new Vector3(0.08f, 0.028f, 0.045f), Fur),
            Ellipsoid(new Vector3(-0.032f, 0.07f, 0.112f), Vector3.one * 0.012f, Eye),
            Ellipsoid(new Vector3(0.032f, 0.07f, 0.112f), Vector3.one * 0.012f, Eye),
            Ellipsoid(new Vector3(-0.105f, 0.06f, 0.0f), new Vector3(0.015f, 0.028f, 0.024f), Skin),
            Ellipsoid(new Vector3(0.105f, 0.06f, 0.0f), new Vector3(0.015f, 0.028f, 0.024f), Skin),
            Ellipsoid(new Vector3(0f, 0.03f, 0.02f), new Vector3(0.125f, 0.1f, 0.075f), Fur),
        };
        Part(h, "HeadMesh", Combine(parts, "MonkeyHead"));
    }

    Mesh Torso()
    {
        System.Func<float, float> r = u =>
            u < 0.3f ? Mathf.Lerp(0.14f, 0.13f, u / 0.3f)
            : u < 0.75f ? Mathf.Lerp(0.13f, 0.19f, Mathf.SmoothStep(0f, 1f, (u - 0.3f) / 0.45f))
            : Mathf.Lerp(0.19f, 0.06f, Mathf.Pow((u - 0.75f) / 0.25f, 1.5f));
        return Lathe(0.42f, r, 1.1f, 0.85f, 18, 14, Fur, true, 0.02f);
    }

    Mesh Limb(float len, float r0, float r1, float bulge, Color col, bool up)
    {
        float total = len + r0 + r1;
        System.Func<float, float> r = u =>
        {
            float d = u * total - r0;
            if (d < 0f) return r0 * Mathf.Sqrt(Mathf.Max(0f, 1f - (d / r0) * (d / r0)));
            if (d > len) { float e = (d - len) / r1; return r1 * Mathf.Sqrt(Mathf.Max(0f, 1f - e * e)); }
            float k = d / len;
            return Mathf.Lerp(r0, r1, k) + bulge * Mathf.Sin(Mathf.PI * k);
        };
        Mesh m = Lathe(total, r, 1f, 1f, 16, 10, col, up, 0f);
        Vector3[] v = m.vertices;
        float shift = up ? -r0 : r0;
        for (int i = 0; i < v.Length; i++) v[i].y += shift;
        m.vertices = v;
        m.RecalculateBounds();
        return m;
    }

    Mesh Hand(float side)
    {
        var parts = new List<Mesh>
        {
            Ellipsoid(new Vector3(0f, -0.065f, 0.005f), new Vector3(0.045f, 0.075f, 0.03f), Skin),
            Ellipsoid(new Vector3(0f, -0.16f, 0.015f), new Vector3(0.038f, 0.06f, 0.024f), Skin),
            Ellipsoid(new Vector3(side * 0.04f, -0.08f, 0.025f), new Vector3(0.015f, 0.035f, 0.015f), Skin),
        };
        return Combine(parts, "MonkeyHand");
    }

    Mesh Foot()
    {
        var parts = new List<Mesh>
        {
            Ellipsoid(new Vector3(0f, -0.025f, 0.05f), new Vector3(0.05f, 0.035f, 0.11f), Skin),
            Ellipsoid(new Vector3(0f, -0.035f, 0.14f), new Vector3(0.045f, 0.025f, 0.06f), Skin),
        };
        return Combine(parts, "MonkeyFoot");
    }

    Mesh Lathe(float len, System.Func<float, float> radius, float sx, float sz, int rings, int sides, Color col, bool up, float belly)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
        for (int j = 0; j <= rings; j++)
        {
            float u = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * j / rings);
            float y = (up ? 1f : -1f) * len * u;
            float r = radius(u);
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float z = Mathf.Sin(a) * r * sz;
                if (z > 0f) z += belly * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(a);
                v.Add(new Vector3(Mathf.Cos(a) * r * sx, y, z));
                uv.Add(new Vector2(k / (float)sides, u * len));
                c.Add(col);
            }
        }
        int row = sides + 1;
        for (int j = 0; j < rings; j++)
            for (int k = 0; k < sides; k++)
            {
                int a = j * row + k, b = a + row;
                if (up) { t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1); }
                else { t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b); }
            }
        return MakeMesh("Lathe", v, uv, c, t);
    }

    Mesh Ellipsoid(Vector3 center, Vector3 radii, Color col)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
        const int lat = 12, lon = 16;
        for (int i = 0; i <= lat; i++)
        {
            float th = Mathf.PI * i / lat;
            for (int j = 0; j <= lon; j++)
            {
                float ph = 2f * Mathf.PI * j / lon;
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                v.Add(center + Vector3.Scale(d, radii));
                uv.Add(new Vector2(j / (float)lon, i / (float)lat * radii.y * 3f));
                c.Add(col);
            }
        }
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * (lon + 1) + j, b = a + lon + 1;
                t.Add(a); t.Add(a + 1); t.Add(b);
                t.Add(a + 1); t.Add(b + 1); t.Add(b);
            }
        return MakeMesh("Ellipsoid", v, uv, c, t);
    }

    Mesh Combine(List<Mesh> parts, string name)
    {
        var ci = new CombineInstance[parts.Count];
        for (int i = 0; i < parts.Count; i++) { ci[i].mesh = parts[i]; ci[i].transform = Matrix4x4.identity; }
        var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        m.CombineMeshes(ci, true, true);
        foreach (var p in parts) DestroyImmediate(p);
        m.RecalculateTangents();
        return m;
    }

    Mesh MakeMesh(string name, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
    {
        var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    struct PoseData
    {
        public float hipsY;
        public Vector3 hips, spine, chest, neck, head, shoulderL, elbowL, wristL, thighL, kneeL, ankleL;
        public Vector3 shoulderR, elbowR, wristR;
    }

    PoseData GetPose()
    {
        var p = new PoseData();
        switch (pose)
        {
            case Pose.Sit:
            case Pose.Ride:
                p.hipsY = 0.12f;
                p.spine = new Vector3(32f, 0f, 0f); p.chest = new Vector3(22f, 0f, 0f);
                p.neck = new Vector3(-45f, 0f, 0f); p.head = new Vector3(0f, 0f, 0f);
                p.thighL = new Vector3(-62f, 0f, -14f); p.kneeL = new Vector3(135f, 0f, 0f); p.ankleL = new Vector3(-55f, 0f, 0f);
                p.shoulderL = new Vector3(-42f, 0f, 12f); p.elbowL = new Vector3(-55f, 0f, 0f); p.wristL = new Vector3(-10f, 0f, 0f);
                p.shoulderR = p.shoulderL; p.elbowR = p.elbowL; p.wristR = p.wristL;
                if (pose == Pose.Ride) { p.shoulderR = new Vector3(-165f, 0f, 18f); p.elbowR = new Vector3(-30f, 0f, 0f); p.head = new Vector3(-20f, 0f, 0f); }
                break;
            case Pose.Crouch:
                p.hipsY = 0.36f;
                p.spine = new Vector3(62f, 0f, 0f); p.chest = new Vector3(18f, 0f, 0f);
                p.neck = new Vector3(-60f, 0f, 0f); p.head = new Vector3(-10f, 0f, 0f);
                p.thighL = new Vector3(-105f, 0f, -16f); p.kneeL = new Vector3(135f, 0f, 0f); p.ankleL = new Vector3(-30f, 0f, 0f);
                p.shoulderL = new Vector3(-70f, 0f, -4f); p.elbowL = new Vector3(-20f, 0f, 0f); p.wristL = new Vector3(25f, 0f, 0f);
                p.shoulderR = p.shoulderL; p.elbowR = p.elbowL; p.wristR = p.wristL;
                break;
            default:
                p.hipsY = 0.47f;
                p.spine = new Vector3(42f, 0f, 0f); p.chest = new Vector3(14f, 0f, 0f);
                p.neck = new Vector3(-48f, 0f, 0f); p.head = new Vector3(-8f, 0f, 0f);
                p.thighL = new Vector3(-48f, 0f, -12f); p.kneeL = new Vector3(78f, 0f, 0f); p.ankleL = new Vector3(-28f, 0f, 0f);
                p.shoulderL = new Vector3(-28f, 0f, -10f); p.elbowL = new Vector3(-22f, 0f, 0f); p.wristL = new Vector3(15f, 0f, 0f);
                p.shoulderR = p.shoulderL; p.elbowR = p.elbowL; p.wristR = p.wristL;
                break;
        }
        return p;
    }

    static Vector3 Mirror(Vector3 e) { return new Vector3(e.x, -e.y, -e.z); }

    void ApplyPose(float time)
    {
        if (hips == null) return;
        PoseData p = GetPose();
        float ph = seed * 1.37f;
        float t = time + ph;
        float breathe = Mathf.Sin(t * 2.1f);
        float look = Mathf.Sin(t * 0.45f) * 28f + Mathf.Sin(t * 1.3f) * 6f;
        float nod = Mathf.Sin(t * 0.9f) * 5f;

        hips.localPosition = new Vector3(0f, p.hipsY + breathe * 0.004f, 0f);
        hips.localRotation = Quaternion.Euler(p.hips);
        spine.localRotation = Quaternion.Euler(p.spine + new Vector3(breathe * 1.5f, 0f, 0f));
        spine.localScale = new Vector3(1f + breathe * 0.012f, 1f, 1f + breathe * 0.02f);
        chest.localRotation = Quaternion.Euler(p.chest);
        neck.localRotation = Quaternion.Euler(p.neck + new Vector3(nod, look * 0.5f, 0f));
        head.localRotation = Quaternion.Euler(p.head + new Vector3(nod * 0.5f, look * 0.5f, Mathf.Sin(t * 0.7f) * 4f));

        Vector3 sL = p.shoulderL, eL = p.elbowL, sR = p.shoulderR, eR = p.elbowR;
        if (pose == Pose.Ride)
        {
            float wave = Mathf.Sin(t * (5f + excitement * 4f));
            sR += new Vector3(0f, 0f, wave * 18f * excitement);
            eR += new Vector3(wave * 25f, 0f, 0f);
            sL += new Vector3(Mathf.Sin(t * 1.7f) * 10f, 0f, 0f);
        }
        else if (pose == Pose.Crouch)
        {
            sL += new Vector3(Mathf.Sin(t * 1.4f) * 18f, 0f, 0f);
            sR += new Vector3(Mathf.Sin(t * 1.4f + 2.5f) * 18f, 0f, 0f);
            eL += new Vector3(Mathf.Max(0f, Mathf.Sin(t * 1.4f)) * -30f, 0f, 0f);
        }
        else
        {
            sL += new Vector3(Mathf.Sin(t * 0.8f) * 4f, 0f, 0f);
            sR += new Vector3(Mathf.Sin(t * 0.8f + 1f) * 4f, 0f, 0f);
        }

        shoulder[0].localRotation = Quaternion.Euler(sL);
        shoulder[1].localRotation = Quaternion.Euler(Mirror(sR));
        elbow[0].localRotation = Quaternion.Euler(eL);
        elbow[1].localRotation = Quaternion.Euler(Mirror(eR));
        wrist[0].localRotation = Quaternion.Euler(p.wristL);
        wrist[1].localRotation = Quaternion.Euler(Mirror(p.wristR));
        thigh[0].localRotation = Quaternion.Euler(p.thighL);
        thigh[1].localRotation = Quaternion.Euler(Mirror(p.thighL));
        knee[0].localRotation = Quaternion.Euler(p.kneeL);
        knee[1].localRotation = Quaternion.Euler(Mirror(p.kneeL));
        ankle[0].localRotation = Quaternion.Euler(p.ankleL);
        ankle[1].localRotation = Quaternion.Euler(Mirror(p.ankleL));
    }

    void Update()
    {
        if (!animate || hips == null) return;
        if (!Application.isPlaying) return;
        ApplyPose(Time.time);
    }
}
