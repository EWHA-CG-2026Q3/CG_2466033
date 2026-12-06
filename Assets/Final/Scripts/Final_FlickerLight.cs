using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(Light))]
public class Final_FlickerLight : MonoBehaviour
{
    public float baseIntensity = 2f;
    [Range(0f, 1f)] public float flicker = 0.35f;
    public float speed = 7f;
    public float wander = 0.03f;
    public Renderer glow;
    public Color glowColor = new Color(4f, 1.8f, 0.6f, 1f);

    Light lt;
    Vector3 home;
    float seed;
    MaterialPropertyBlock mpb;

    void OnEnable()
    {
        lt = GetComponent<Light>();
        home = transform.localPosition;
        seed = Random.value * 100f;
        lt.intensity = baseIntensity;
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        float t = Time.time * speed + seed;
        float n = Mathf.PerlinNoise(t, seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, seed + 3f) * 0.3f;
        float k = 1f - flicker + flicker * 2f * n;
        lt.intensity = baseIntensity * k;
        transform.localPosition = home + new Vector3(Mathf.PerlinNoise(t * 0.5f, 1f) - 0.5f, Mathf.PerlinNoise(t * 0.5f, 2f) - 0.5f, Mathf.PerlinNoise(t * 0.5f, 3f) - 0.5f) * wander;
        if (glow != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            glow.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", glowColor * k);
            glow.SetPropertyBlock(mpb);
        }
    }
}
