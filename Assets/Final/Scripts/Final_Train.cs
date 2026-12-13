using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;

// [중간] ④ 변환: Matrix4x4(철길 행렬 × 위치·회전 TRS × 흔들림)로 광차 배치 + 차체→바퀴 2단계 계층 회전
[ExecuteAlways]
public class Final_Train : MonoBehaviour
{
    public Final_Railway railway;
    public GameObject cartTemplate;
    [Range(1, 8)] public int carCount = 4;
    public float carGap = 2.7f;
    public float speed = 1.6f;
    public float editDistance = 50f;
    public float wheelRadius = 0.18f;
    [Range(0, 16)] public int bunchesPerCar = 9;
    public bool riders = true;
    public float bodyHeight = 0.6f;
    public Transform parkedCart;
    [Range(0, 24)] public int parkedBunches = 16;
    public Material parkedBananaMaterial;
    public Transform labelAnchor;

    public Material wheelMaterial;
    public Material frameMaterial;
    public Material bananaMaterial;
    public Material furMaterial;

    class Car
    {
        public Transform root;
        public Transform[] wheels;
        public float phase;
    }

    readonly List<Car> cars = new List<Car>();
    float[] table;
    float[] tableZ;
    float trackLength;
    float distance;

    void OnEnable() { Build(); }

    [ContextMenu("Rebuild Train")]
    public void Build()
    {
        Transform old = transform.Find("GeneratedTrain");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedTrain");
        }
        cars.Clear();
        if (railway == null || cartTemplate == null) return;

        BuildTable();

        Transform root = new GameObject("GeneratedTrain").transform;
        root.gameObject.hideFlags = HideFlags.DontSave;
        root.SetParent(transform, false);

        Mesh wheelMesh = WheelMesh();
        Mesh bodyMesh = CopyCartMesh();
        var rng = new System.Random(31);
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        for (int i = 0; i < carCount; i++)
        {
            var car = new Car { phase = R(0f, 6.28f) };
            car.root = new GameObject("Car_" + i).transform;
            car.root.gameObject.hideFlags = HideFlags.DontSave;
            car.root.SetParent(root, false);

            var body = new GameObject("CartBody");
            body.hideFlags = HideFlags.DontSave;
            body.transform.SetParent(car.root, false);
            body.transform.localPosition = new Vector3(0f, bodyHeight, 0f);
            body.transform.localScale = cartTemplate.transform.localScale;
            body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            body.AddComponent<MeshRenderer>().sharedMaterial = cartTemplate.GetComponent<MeshRenderer>().sharedMaterial;

            car.wheels = Undercarriage(car.root, wheelMesh);
            Box(car.root, "Coupler", new Vector3(0f, 0.34f, -1.25f), new Vector3(0.08f, 0.07f, 0.55f), frameMaterial);
            LoadBananas(car.root, rng, bunchesPerCar, i * 17, bananaMaterial);

            if (riders && furMaterial != null && i > 0)
            {
                var m = new GameObject("Rider");
                m.hideFlags = HideFlags.DontSave;
                m.transform.SetParent(car.root, false);
                m.transform.localPosition = new Vector3(R(-0.15f, 0.15f), 1.1f, R(-0.5f, 0.3f));
                m.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 70f : -70f) + R(-20f, 20f), 0f);
                var mk = m.AddComponent<Final_Monkey>();
                mk.furMaterial = furMaterial;
                mk.pose = i % 3 == 2 ? Final_Monkey.Pose.Sit : Final_Monkey.Pose.Ride;
                mk.seed = 10 + i;
                mk.excitement = R(0.4f, 1f);
                mk.size = R(0.92f, 1.05f);
                mk.Build();
            }

            cars.Add(car);
        }

        BuildParked(wheelMesh);

        distance = editDistance;
        Place(distance, 0f);
    }

    // [기말] ProBuilder 메시: 직접 만든 광차 하나(세워 둔 것)의 모양을 열차 칸이 빌려 씀
    Mesh CopyCartMesh()
    {
        var pb = cartTemplate.GetComponent<ProBuilderMesh>();
        var mf = cartTemplate.GetComponent<MeshFilter>();
        if (pb != null && (mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)) { pb.ToMesh(); pb.Refresh(); }
        Mesh m = Instantiate(mf.sharedMesh);
        m.name = "CartBodyCopy";
        m.hideFlags = HideFlags.DontSave;
        return m;
    }

    Transform[] Undercarriage(Transform parent, Mesh wheelMesh)
    {
        Box(parent, "FrameL", new Vector3(-0.38f, 0.35f, 0f), new Vector3(0.08f, 0.1f, 2.1f), frameMaterial);
        Box(parent, "FrameR", new Vector3(0.38f, 0.35f, 0f), new Vector3(0.08f, 0.1f, 2.1f), frameMaterial);
        var wheels = new Transform[4];
        int w = 0;
        foreach (float z in new[] { -0.65f, 0.65f })
        {
            Transform axle = new GameObject("Axle").transform;
            axle.gameObject.hideFlags = HideFlags.DontSave;
            axle.SetParent(parent, false);
            axle.localPosition = new Vector3(0f, wheelRadius, z);
            Box(axle, "AxleBar", Vector3.zero, new Vector3(railway.railSpacing + 0.1f, 0.045f, 0.045f), frameMaterial);
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                var wheel = new GameObject("Wheel");
                wheel.hideFlags = HideFlags.DontSave;
                wheel.transform.SetParent(axle, false);
                wheel.transform.localPosition = new Vector3(x * railway.railSpacing, 0f, 0f);
                wheel.transform.localScale = new Vector3(x < 0 ? -1f : 1f, 1f, 1f);
                wheel.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                wheel.AddComponent<MeshRenderer>().sharedMaterial = wheelMaterial;
                wheels[w++] = wheel.transform;
            }
        }
        return wheels;
    }

    void LoadBananas(Transform parent, System.Random rng, int count, int meshSeed, Material material)
    {
        if (material == null) return;
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);
        for (int b = 0; b < count; b++)
        {
            var g = new GameObject("Bananas");
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetParent(parent, false);
            float heap = b / (float)Mathf.Max(1, count);
            float spread = 1f - heap * 0.45f;
            g.transform.localPosition = new Vector3(R(-0.28f, 0.28f) * spread, 0.85f + heap * 0.02f * count + R(0f, 0.06f), R(-0.66f, 0.66f) * spread);
            g.transform.localRotation = Quaternion.Euler(R(70f, 110f), R(0f, 360f), R(-20f, 20f));
            g.AddComponent<MeshFilter>().sharedMesh = Final_BananaBunch.Get(meshSeed + b % 6);
            g.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    void BuildParked(Mesh wheelMesh)
    {
        if (parkedCart == null) return;
        Transform old = parkedCart.Find("GeneratedParked");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = parkedCart.Find("GeneratedParked");
        }
        Transform root = new GameObject("GeneratedParked").transform;
        root.gameObject.hideFlags = HideFlags.DontSave;
        root.SetParent(parkedCart, false);

        Undercarriage(root, wheelMesh);
        LoadBananas(root, new System.Random(77), parkedBunches, 300, parkedBananaMaterial != null ? parkedBananaMaterial : bananaMaterial);

        float half = railway.railSpacing * 0.5f;
        Box(root, "SidingRailL", new Vector3(-half, -0.05f, 0f), new Vector3(0.06f, 0.1f, 3.1f), railway.railMaterial);
        Box(root, "SidingRailR", new Vector3(half, -0.05f, 0f), new Vector3(0.06f, 0.1f, 3.1f), railway.railMaterial);
        for (int i = 0; i < 5; i++)
        {
            var sl = Box(root, "SidingSleeper", new Vector3(0f, -0.15f, -1.4f + i * 0.7f), new Vector3(1.6f, 0.12f, 0.22f), railway.sleeperMaterial);
            sl.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(i * 2.7f) * 4f, 0f);
        }
        foreach (float x in new[] { -half, half })
        {
            var chock = Box(root, "Chock", new Vector3(x, 0.05f, -0.9f), new Vector3(0.14f, 0.1f, 0.16f), railway.sleeperMaterial);
            chock.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        }
    }

    GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.hideFlags = HideFlags.DontSave;
        if (Application.isPlaying) Destroy(g.GetComponent<Collider>()); else DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = material;
        return g;
    }

    Mesh WheelMesh()
    {
        float[] rad = { 0.06f, 0.06f, wheelRadius * 0.92f, wheelRadius, wheelRadius, wheelRadius + 0.03f, wheelRadius + 0.03f, 0.05f };
        float[] off = { 0.05f, 0.03f, 0.03f, 0.04f, -0.03f, -0.03f, -0.045f, -0.045f };
        const int sides = 20;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int r = 0; r < rad.Length - 1; r++)
        {
            int s0 = v.Count;
            for (int k = 0; k <= sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(off[r], c * rad[r], s * rad[r])); uv.Add(new Vector2(k / (float)sides, 0f));
                v.Add(new Vector3(off[r + 1], c * rad[r + 1], s * rad[r + 1])); uv.Add(new Vector2(k / (float)sides, 1f));
            }
            for (int k = 0; k < sides; k++)
            {
                int a = s0 + k * 2, b = a + 2;
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        }
        var m = new Mesh { name = "Wheel", hideFlags = HideFlags.DontSave };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    void BuildTable()
    {
        const int n = 600;
        table = new float[n + 1];
        tableZ = new float[n + 1];
        float half = railway.length * 0.5f;
        Vector3 prev = railway.CenterPoint(-half);
        for (int i = 0; i <= n; i++)
        {
            float z = Mathf.Lerp(-half, half, i / (float)n);
            Vector3 p = railway.CenterPoint(z);
            table[i] = i == 0 ? 0f : table[i - 1] + (p - prev).magnitude;
            tableZ[i] = z;
            prev = p;
        }
        trackLength = table[n];
    }

    float ZAt(float s)
    {
        int lo = 0, hi = table.Length - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (table[mid] < s) lo = mid; else hi = mid;
        }
        float k = Mathf.InverseLerp(table[lo], table[hi], s);
        return Mathf.Lerp(tableZ[lo], tableZ[hi], k);
    }

    void Place(float head, float time)
    {
        if (table == null) return;
        Matrix4x4 railToWorld = railway.transform.localToWorldMatrix;
        for (int i = 0; i < cars.Count; i++)
        {
            Car c = cars[i];
            float s = head - i * carGap;
            bool visible = s > 0.5f && s < trackLength - 0.5f;
            if (c.root.gameObject.activeSelf != visible) c.root.gameObject.SetActive(visible);
            if (!visible) continue;

            float z = ZAt(s);
            Vector3 pos = railway.CenterPoint(z) + Vector3.up * railway.RailTop;
            Quaternion rot = Quaternion.LookRotation(railway.Tangent(z));
            float roll = Mathf.Sin(time * 3.1f + c.phase) * 1.2f + Mathf.Sin(s * 2.3f) * 0.6f;
            float bump = Mathf.Abs(Mathf.Sin(s * Mathf.PI / railway.sleeperSpacing)) * 0.006f;

            Matrix4x4 local = Matrix4x4.TRS(pos + Vector3.up * bump, rot, Vector3.one);
            Matrix4x4 sway = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, roll));
            Matrix4x4 world = railToWorld * local * sway;

            c.root.position = world.MultiplyPoint3x4(Vector3.zero);
            c.root.rotation = world.rotation;

            float spin = s / wheelRadius * Mathf.Rad2Deg;
            foreach (var w in c.wheels) w.localRotation = Quaternion.Euler(spin, 0f, 0f);
            if (i == 0 && labelAnchor != null) labelAnchor.position = c.root.position;
        }
    }

    void Update()
    {
        if (!Application.isPlaying || table == null) return;
        distance += speed * Time.deltaTime;
        float loop = trackLength + carCount * carGap + 4f;
        if (distance > loop) distance -= loop;
        Place(distance, Time.time);
    }
}
