using UnityEngine;

// [중간] ④ 변환: 액자 흔들림(Pivot) → 무리 회전(Swarm) → 반딧불 한 마리의 날갯짓(Fly) 3단계 계층
public class Final_OrbitLight : MonoBehaviour
{
    public int lightCount = 12;
    public float width = 1.2f;
    public float height = 1.5f;
    public float orbitSpeed = 9f;
    public float dotSize = 0.1f;
    public Material glowMaterial;
    [Range(0, 6)] public int pointLights = 3;
    public Color glowColor = new Color(0.75f, 1f, 0.3f);

    class Fly
    {
        public Transform body;
        public Renderer renderer;
        public Light light;
        public float angle, radius, depth, speed, seed;
    }

    Transform swarm;
    Fly[] flies;
    MaterialPropertyBlock block;

    void Start()
    {
        swarm = new GameObject("FireflySwarm").transform;
        swarm.SetParent(transform, false);
        block = new MaterialPropertyBlock();
        flies = new Fly[lightCount];
        var rng = new System.Random(7);
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        for (int i = 0; i < lightCount; i++)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Firefly_" + i;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(swarm, false);
            var f = new Fly
            {
                body = g.transform,
                renderer = g.GetComponent<Renderer>(),
                angle = (i + R(-0.35f, 0.35f)) * Mathf.PI * 2f / lightCount,
                radius = R(0.85f, 1.35f),
                depth = R(0.05f, 0.45f),
                speed = R(0.5f, 1.1f),
                seed = R(0f, 50f)
            };
            f.renderer.sharedMaterial = glowMaterial;
            f.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (i < pointLights)
            {
                f.light = g.AddComponent<Light>();
                f.light.type = LightType.Point;
                f.light.range = 1.4f;
                f.light.color = glowColor;
                f.light.shadows = LightShadows.None;
            }
            flies[i] = f;
        }
    }

    static float Wander(float t, float seed) { return Mathf.PerlinNoise(t, seed) * 2f - 1f; }

    void Update()
    {
        if (swarm == null) return;
        float time = Time.time;
        swarm.localRotation = Quaternion.Euler(0f, 0f, time * orbitSpeed);
        Camera cam = Camera.main;

        foreach (Fly f in flies)
        {
            float t = time * f.speed;
            Vector3 ring = new Vector3(Mathf.Cos(f.angle) * width, Mathf.Sin(f.angle) * height, 0f) * f.radius;
            Vector3 drift = new Vector3(Wander(t, f.seed), Wander(t, f.seed + 9f), Wander(t * 0.7f, f.seed + 17f)) * 0.22f;
            f.body.localPosition = ring + drift + Vector3.forward * f.depth;
            if (cam != null) f.body.rotation = cam.transform.rotation;

            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2.6f + f.seed), 1.6f);
            float glow = 0.25f + pulse;
            f.body.localScale = Vector3.one * dotSize * (0.7f + 0.5f * pulse);
            block.SetColor("_BaseColor", glowColor * (glow * 4f));
            f.renderer.SetPropertyBlock(block);
            if (f.light != null) f.light.intensity = glow * 0.35f;
        }
    }
}
