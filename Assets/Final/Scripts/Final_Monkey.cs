using System.Collections.Generic;
using UnityEngine;

// [중간] ④ 변환: 관절 계층(엉덩이→척추→가슴→어깨→팔꿈치→손목) 회전으로 자세·애니메이션
[ExecuteAlways]
public class Final_Monkey : MonoBehaviour
{
    public enum Pose { Sit, Crouch, Stand, Ride }
    public enum Motion { None, Hop, Run }

    public Pose pose = Pose.Sit;
    public float size = 1f;
    public Material furMaterial;
    public bool animate = true;
    public int seed = 1;
    [Range(0f, 1f)] public float excitement = 0.5f;
    public Motion motion = Motion.None;
    public Vector3 runCenter;
    public float runRadius = 1f;
    public float runSpeed = 2f;
    public float runPhase;

    Transform hips, spine, chest, neck, head;
    Transform[] shoulder = new Transform[2], elbow = new Transform[2], wrist = new Transform[2];
    Transform[] thigh = new Transform[2], knee = new Transform[2], ankle = new Transform[2];
    Vector3[] baseRot;
    Transform[] joints;
    float hipsY;
    Transform rootT;
    float runAngle, gait;

    static readonly Color Fur = new Color(1f, 1f, 1f, 1f);
    static readonly Color Skin = new Color(0.11f, 0.08f, 0.055f, 0f);
    static readonly Color Mask = new Color(0.075f, 0.058f, 0.04f, 0f);
    static readonly Color EyeWhite = new Color(0.86f, 0.85f, 0.8f, 0f);
    static readonly Color Cream = new Color(0.8f, 0.72f, 0.58f, 0f);
    static readonly Color Pupil = new Color(0.008f, 0.007f, 0.006f, 0f);
    static readonly Color MouthRed = new Color(0.3f, 0.04f, 0.035f, 0f);
    static readonly Color Tongue = new Color(0.7f, 0.2f, 0.2f, 0f);

    Mesh faceMesh;
    Vector2[] face2D;
    Color[] faceCols;
    int faceFront;
    int shownLevel = -1;
    const int OpenLevels = 24;
    static Color[][] paintCache;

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
        rootT = root;
        runAngle = 0f; gait = seed * 0.9f;
        if (motion == Motion.Run) PlaceOnCircle();

        hips = Joint("Hips", root, new Vector3(0f, 0.6f, 0f));
        Part(hips, "Pelvis", Ellipsoid(new Vector3(0f, 0.01f, -0.01f), new Vector3(0.17f, 0.14f, 0.15f), Fur));

        spine = Joint("Spine", hips, new Vector3(0f, 0.04f, 0f));
        Part(spine, "Torso", Torso());

        chest = Joint("Chest", spine, new Vector3(0f, 0.34f, 0f));
        Part(chest, "ShoulderHump", Combine(new List<Mesh>
        {
            Ellipsoid(new Vector3(0f, 0.04f, -0.02f), new Vector3(0.24f, 0.15f, 0.16f), Fur),
            Ellipsoid(new Vector3(0f, 0.11f, -0.02f), new Vector3(0.15f, 0.1f, 0.13f), Fur),
        }, "MonkeyHump"));
        neck = Joint("Neck", chest, new Vector3(0f, 0.06f, 0.1f));
        head = Joint("Head", neck, new Vector3(0f, 0.0f, 0.04f));
        BuildHead(head);

        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? -1f : 1f;
            shoulder[s] = Joint(s == 0 ? "ShoulderL" : "ShoulderR", chest, new Vector3(x * 0.19f, 0.04f, 0f));
            Part(shoulder[s], "UpperArm", Limb(0.46f, 0.088f, 0.062f, 0.014f, Fur, false));
            elbow[s] = Joint("Elbow", shoulder[s], new Vector3(0f, -0.46f, 0f));
            Part(elbow[s], "Forearm", Limb(0.44f, 0.062f, 0.046f, 0.01f, Fur, false));
            wrist[s] = Joint("Wrist", elbow[s], new Vector3(0f, -0.44f, 0f));
            Part(wrist[s], "Hand", Hand(x));

            thigh[s] = Joint(s == 0 ? "ThighL" : "ThighR", hips, new Vector3(x * 0.1f, -0.03f, 0f));
            Part(thigh[s], "Thigh", Limb(0.24f, 0.1f, 0.068f, 0.014f, Fur, false));
            knee[s] = Joint("Knee", thigh[s], new Vector3(0f, -0.24f, 0f));
            Part(knee[s], "Shin", Limb(0.22f, 0.068f, 0.046f, 0.008f, Fur, false));
            ankle[s] = Joint("Ankle", knee[s], new Vector3(0f, -0.22f, 0f));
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
            Ellipsoid(new Vector3(0f, 0.05f, -0.03f), new Vector3(0.13f, 0.12f, 0.12f), Fur),
            Ellipsoid(new Vector3(0f, 0.0f, -0.01f), new Vector3(0.108f, 0.085f, 0.085f), Fur),
            Ellipsoid(new Vector3(-0.117f, 0.045f, 0.0f), new Vector3(0.012f, 0.026f, 0.016f), Skin),
            Ellipsoid(new Vector3(0.117f, 0.045f, 0.0f), new Vector3(0.012f, 0.026f, 0.016f), Skin),
        };
        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? -1f : 1f;
            Vector2 e = new Vector2(x * 0.053f, FaceCY + 0.056f);
            float z = FaceZ(e.x, e.y - FaceCY);
            parts.Add(Ellipsoid(new Vector3(e.x, e.y, z + 0.001f), new Vector3(0.026f, 0.026f, 0.007f), Mask));
            parts.Add(Ellipsoid(new Vector3(e.x, e.y, z + 0.002f), new Vector3(0.021f, 0.021f, 0.011f), EyeWhite));
            parts.Add(Ellipsoid(new Vector3(e.x - x * 0.002f, e.y - 0.001f, z + 0.0115f), new Vector3(0.0062f, 0.0068f, 0.003f), Pupil));
        }
        Part(h, "HeadMesh", Combine(parts, "MonkeyHead"));
        faceMesh = FaceMesh();
        Part(h, "FaceMesh", faceMesh);
    }

    const float FaceCY = 0.06f;
    static readonly Vector2[] FaceOutline =
    {
        new Vector2(0f, 0.1f), new Vector2(0.06f, 0.1f), new Vector2(0.098f, 0.09f), new Vector2(0.113f, 0.052f),
        new Vector2(0.106f, -0.004f), new Vector2(0.083f, -0.06f), new Vector2(0.047f, -0.1f), new Vector2(0f, -0.116f),
        new Vector2(-0.047f, -0.1f), new Vector2(-0.083f, -0.06f), new Vector2(-0.106f, -0.004f), new Vector2(-0.113f, 0.052f),
        new Vector2(-0.098f, 0.09f), new Vector2(-0.06f, 0.1f),
    };

    static float FaceZ(float x, float y)
    {
        float muzzle = 0.02f * Mathf.Exp(-(x * x / 0.0028f + (y + 0.035f) * (y + 0.035f) / 0.0035f));
        return 0.098f - 3.0f * x * x - 1.1f * y * y + muzzle;
    }

    static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
    }

    Mesh FaceMesh()
    {
        const int rings = 48, per = 12;
        int n = FaceOutline.Length;
        var rim = new List<Vector2>();
        for (int k = 0; k < n; k++)
            for (int q = 0; q < per; q++)
                rim.Add(CatmullRom(FaceOutline[(k + n - 1) % n], FaceOutline[k], FaceOutline[(k + 1) % n], FaceOutline[(k + 2) % n], q / (float)per));
        int cols = rim.Count + 1;
        Vector2 c0 = new Vector2(0f, -0.005f);

        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var p2 = new List<Vector2>();
        for (int i = 0; i <= rings; i++)
        {
            float s = i / (float)rings;
            for (int j = 0; j < cols; j++)
            {
                Vector2 q = c0 + (rim[j % rim.Count] - c0) * s;
                p2.Add(q);
                v.Add(new Vector3(q.x, FaceCY + q.y, FaceZ(q.x, q.y)));
                uv.Add(new Vector2(j / (float)rim.Count, s));
            }
        }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < cols - 1; j++)
            {
                int a = i * cols + j, b = a + cols;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        faceFront = v.Count;
        int baseRow = rings * cols;
        for (int r = 0; r < 2; r++)
            for (int j = 0; j < cols; j++)
            {
                Vector2 q = p2[baseRow + j];
                Vector2 qi = c0 + (q - c0) * (r == 0 ? 1f : 0.9f);
                p2.Add(new Vector2(99f, 99f));
                v.Add(new Vector3(qi.x, FaceCY + qi.y, FaceZ(q.x, q.y) - r * 0.065f));
                uv.Add(new Vector2(j / (float)rim.Count, 1f + r * 0.1f));
            }
        for (int j = 0; j < cols - 1; j++)
        {
            int a = faceFront + j, b = a + cols;
            t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
        }

        Vector3 n0 = Vector3.Cross(v[t[cols * 6 + 1]] - v[t[cols * 6]], v[t[cols * 6 + 2]] - v[t[cols * 6]]);
        if (n0.z < 0f)
            for (int k = 0; k < t.Count; k += 3) { int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp; }

        face2D = p2.ToArray();
        faceCols = new Color[face2D.Length];
        var m = new Mesh { name = "MonkeyFace", hideFlags = HideFlags.DontSave };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        shownLevel = -1;
        PaintFace(m, MouthOpen(0f));
        return m;
    }

    float MouthOpen(float time)
    {
        if (motion != Motion.None)
        {
            float c = time * (0.75f + excitement * 0.3f) + seed * 0.31f;
            c -= Mathf.Floor(c);
            return c < 0.5f ? 0.3f + 0.7f * Mathf.Abs(Mathf.Sin(Mathf.PI * c * 6f)) : 0.25f;
        }
        float baseOpen = Mathf.Lerp(0.15f, 0.85f, excitement);
        if (!Application.isPlaying || !animate) return baseOpen;
        float t = time * (1.1f + excitement) + seed * 2.3f;
        float shout = Mathf.Max(0f, Mathf.Sin(t)) * Mathf.Max(0f, Mathf.Sin(t * 0.37f + seed));
        return Mathf.Clamp01(baseOpen * 0.55f + shout * 0.6f);
    }

    static float Cover(float sd) { return Mathf.Clamp01(0.5f - sd / 0.0028f); }

    static Color FacePaint(Vector2 q, float open)
    {
        float x = q.x, y = q.y, ax = Mathf.Abs(x);
        float top = -0.004f, h = 0.008f + 0.082f * open, rx = 0.02f + 0.019f * open;
        float my = top - h * 0.5f;

        float k = Mathf.InverseLerp(0f, 0.088f, y);
        float hw = Mathf.Lerp(0.027f, 0.046f, k * k);
        float sdT = Mathf.Max(ax - hw, Mathf.Max(y - 0.088f, -0.006f - y));
        float lrx = rx + 0.012f, lry = h * 0.5f + 0.012f;
        float lx = x / lrx, ly = (y - my) / lry;
        float sdL = (Mathf.Sqrt(lx * lx + ly * ly) - 1f) * Mathf.Min(lrx, lry);
        Color c = Color.Lerp(Cream, Mask, Cover(Mathf.Min(sdT, sdL)));

        float nos = Cover(Mathf.Abs(ax - (0.004f + (0.04f - y) * 0.16f)) - 0.002f) * Cover(Mathf.Max(0.006f - y, y - 0.04f));
        c = Color.Lerp(c, Mask * 0.35f, nos);

        float ex = x / rx, ey = (y - my) / (h * 0.5f);
        float sdM = (Mathf.Sqrt(ex * ex + ey * ey) - 1f) * Mathf.Min(rx, h * 0.5f);
        Color inner = Color.Lerp(MouthRed * 0.35f, MouthRed, Mathf.Clamp01((top - y) / (h * 0.5f + 0.001f)));
        float bottom = top - h;
        float trx = rx * 0.66f, tr = h * 0.3f + 0.001f;
        float tx = x / trx, ty = (y - (bottom + h * 0.26f)) / tr;
        float tongue = Cover((Mathf.Sqrt(tx * tx + ty * ty) - 1f) * Mathf.Min(trx, tr)) * Mathf.Clamp01((open - 0.2f) * 5f);
        inner = Color.Lerp(inner, Tongue, tongue);
        return Color.Lerp(c, inner, Cover(sdM));
    }

    void PaintFace(Mesh m, float open)
    {
        if (m == null || face2D == null) return;
        int level = Mathf.RoundToInt(Mathf.Clamp01(open) * (OpenLevels - 1));
        if (level == shownLevel) return;
        shownLevel = level;
        if (paintCache == null || paintCache[0] != null && paintCache[0].Length != face2D.Length) paintCache = new Color[OpenLevels][];
        if (paintCache[level] == null)
        {
            var c = new Color[face2D.Length];
            float o = level / (float)(OpenLevels - 1);
            for (int i = 0; i < c.Length; i++) c[i] = i < faceFront ? FacePaint(face2D[i], o) : Fur;
            paintCache[level] = c;
        }
        m.colors = paintCache[level];
    }

    void PlaceOnCircle()
    {
        float a = runPhase + runAngle;
        Vector3 pos = runCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * runRadius;
        RaycastHit hit;
        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out hit, 8f)) pos.y = hit.point.y;
        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), Vector3.up);
    }

    Mesh Torso()
    {
        System.Func<float, float> r = u =>
            u < 0.3f ? Mathf.Lerp(0.16f, 0.165f, u / 0.3f)
            : u < 0.75f ? Mathf.Lerp(0.165f, 0.2f, Mathf.SmoothStep(0f, 1f, (u - 0.3f) / 0.45f))
            : Mathf.Lerp(0.2f, 0.06f, Mathf.Pow((u - 0.75f) / 0.25f, 1.5f));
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
        Pose basePose = motion == Motion.Hop ? Pose.Stand : motion == Motion.Run ? Pose.Crouch : pose;
        switch (basePose)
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
                p.hipsY = 0.32f;
                p.spine = new Vector3(62f, 0f, 0f); p.chest = new Vector3(18f, 0f, 0f);
                p.neck = new Vector3(-60f, 0f, 0f); p.head = new Vector3(-10f, 0f, 0f);
                p.thighL = new Vector3(-105f, 0f, -16f); p.kneeL = new Vector3(135f, 0f, 0f); p.ankleL = new Vector3(-30f, 0f, 0f);
                p.shoulderL = new Vector3(-70f, 0f, -4f); p.elbowL = new Vector3(-20f, 0f, 0f); p.wristL = new Vector3(25f, 0f, 0f);
                p.shoulderR = p.shoulderL; p.elbowR = p.elbowL; p.wristR = p.wristL;
                break;
            default:
                p.hipsY = 0.38f;
                p.spine = new Vector3(42f, 0f, 0f); p.chest = new Vector3(14f, 0f, 0f);
                p.neck = new Vector3(-48f, 0f, 0f); p.head = new Vector3(-8f, 0f, 0f);
                p.thighL = new Vector3(-48f, 0f, -16f); p.kneeL = new Vector3(78f, 0f, 0f); p.ankleL = new Vector3(-28f, 0f, 0f);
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

        Vector3 tL = Vector3.zero, tR = Vector3.zero, kL = Vector3.zero, kR = Vector3.zero;
        float lift = 0f;
        if (motion == Motion.Hop)
        {
            float c = time * (1.5f + excitement * 0.6f) + seed * 0.37f;
            c -= Mathf.Floor(c);
            float a = c / 0.6f;
            float air = c < 0.6f ? Mathf.Sin(Mathf.PI * a) : 0f;
            float squat = c >= 0.6f ? Mathf.Sin(Mathf.PI * (c - 0.6f) / 0.4f) : 0f;
            lift = c < 0.6f ? 4f * a * (1f - a) * 0.3f : 0f;
            p.hipsY -= squat * 0.1f;
            p.spine.x += squat * 12f - air * 12f;
            p.neck.x -= air * 10f;
            tL.x = tR.x = -squat * 32f - air * 20f;
            kL.x = kR.x = squat * 55f + air * 30f;
            p.ankleL.x -= squat * 22f;
            float flail = Mathf.Sin(time * 14f + seed);
            p.shoulderL += new Vector3(-125f * air - 25f * squat + flail * 18f * air, 0f, 20f * air);
            p.shoulderR += new Vector3(-125f * air - 25f * squat - flail * 18f * air, 0f, 20f * air);
            p.elbowL.x -= 35f * air; p.elbowR.x -= 35f * air;
        }
        else if (motion == Motion.Run)
        {
            float sn = Mathf.Sin(gait), sr = Mathf.Sin(gait + 0.5f);
            p.hipsY += 0.06f + Mathf.Abs(Mathf.Cos(gait)) * 0.05f;
            p.spine.x += Mathf.Sin(gait * 2f) * 5f - 14f;
            p.neck.x += 8f;
            p.shoulderL.x += 12f - sn * 28f; p.shoulderR.x += 12f - sr * 28f;
            p.elbowL.x -= Mathf.Max(0f, -sn) * 35f; p.elbowR.x -= Mathf.Max(0f, -sr) * 35f;
            tL.x = Mathf.Sin(gait + 0.2f) * 32f; tR.x = Mathf.Sin(gait + 0.6f) * 32f;
            kL.x = Mathf.Max(0f, -Mathf.Sin(gait + 0.2f)) * 40f; kR.x = Mathf.Max(0f, -Mathf.Sin(gait + 0.6f)) * 40f;
        }
        if (rootT != null) rootT.localPosition = new Vector3(0f, lift, 0f);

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
        else if (motion == Motion.None)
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
        thigh[0].localRotation = Quaternion.Euler(p.thighL + tL);
        thigh[1].localRotation = Quaternion.Euler(Mirror(p.thighL + tR));
        knee[0].localRotation = Quaternion.Euler(p.kneeL + kL);
        knee[1].localRotation = Quaternion.Euler(Mirror(p.kneeL + kR));
        ankle[0].localRotation = Quaternion.Euler(p.ankleL);
        ankle[1].localRotation = Quaternion.Euler(Mirror(p.ankleL));

        if (motion != Motion.None)
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1f : 1f;
                float raise = motion == Motion.Run ? Mathf.Max(0f, Mathf.Cos(gait + i * 0.5f)) * 0.14f : 0f;
                Plant(thigh[i], knee[i], ankle[i], 0.24f, 0.22f, 0.065f, 0.19f, transform.forward + transform.right * x * 0.3f);
                Plant(shoulder[i], elbow[i], wrist[i], 0.46f, 0.44f, 0.075f + raise, 0.21f, transform.right * x * 0.8f - transform.forward * 0.6f);
            }
    }

    // [중간] ④ 변환: 손·발이 땅에 닿으면 코사인 법칙으로 팔꿈치·무릎 각도를 구해 굽힘
    void Plant(Transform upper, Transform lower, Transform end, float a, float b, float minHeight, float tip, Vector3 bendDir)
    {
        float k = size * transform.lossyScale.y;
        float ground = GroundHeight(end.position);
        float low = ground + minHeight * k;
        a *= k; b *= k;

        if (end.position.y < low)
        {
            Vector3 s = upper.position, target = end.position;
            target.y = low;
            Vector3 d = target - s;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.995f);
            d.Normalize();
            float cos = Mathf.Clamp((a * a + dist * dist - b * b) / (2f * a * dist), -1f, 1f);
            Vector3 side = Vector3.ProjectOnPlane(bendDir, d).normalized;
            Vector3 joint = s + (d * cos + side * Mathf.Sqrt(1f - cos * cos)) * a;
            upper.rotation = Quaternion.FromToRotation(lower.position - s, joint - s) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, s + d * dist - lower.position) * lower.rotation;
        }

        bool hand = end == wrist[0] || end == wrist[1];
        Vector3 dir = hand ? -end.up : end.forward;
        float down = Mathf.Clamp((end.position.y - ground - 0.04f * k) / (tip * k), 0f, 1f);
        if (-dir.y <= down) return;
        Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up).normalized * 0.5f + transform.forward;
        Vector3 want = flat.normalized * Mathf.Sqrt(1f - down * down) + Vector3.down * down;
        end.rotation = Quaternion.FromToRotation(dir, want) * end.rotation;
    }

    float GroundHeight(Vector3 p)
    {
        RaycastHit hit;
        float y = transform.position.y;
        if (Physics.Raycast(new Vector3(p.x, y + 0.6f, p.z), Vector3.down, out hit, 1.2f) && Mathf.Abs(hit.point.y - y) < 0.2f) return hit.point.y;
        return y;
    }

    void Update()
    {
        if (!animate || hips == null) return;
        if (!Application.isPlaying) return;
        if (motion == Motion.Run)
        {
            runAngle += runSpeed / Mathf.Max(0.3f, runRadius) * Time.deltaTime;
            gait += Time.deltaTime * Mathf.PI * 2f * runSpeed / 0.9f;
            PlaceOnCircle();
        }
        ApplyPose(Time.time);
        PaintFace(faceMesh, MouthOpen(Time.time));
    }
}
