using UnityEngine;

[ExecuteAlways]
public class Final_Particles : MonoBehaviour
{
    public enum Kind { Fireflies, Mist, Flame }

    public Kind kind = Kind.Fireflies;
    public Vector3 area = new Vector3(10f, 2f, 10f);
    public Material material;
    public int maxLights = 6;

    void OnEnable() { Build(); }

    [ContextMenu("Rebuild Particles")]
    public void Build()
    {
        Transform old = transform.Find("GeneratedParticles");
        while (old != null)
        {
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            old = transform.Find("GeneratedParticles");
        }

        var go = new GameObject("GeneratedParticles");
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var main = ps.main;
        var em = ps.emission;
        var sh = ps.shape;
        var col = ps.colorOverLifetime;
        var noise = ps.noise;
        var size = ps.sizeOverLifetime;
        var vel = ps.velocityOverLifetime;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        main.loop = true;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = area;
        col.enabled = true;
        noise.enabled = true;

        if (kind == Kind.Fireflies)
        {
            r.maxParticleSize = 0.012f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0.05f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new Color(2.4f, 3f, 0.8f, 1f);
            main.maxParticles = 160;
            em.rateOverTime = 18f;
            noise.strength = 0.6f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f; noise.octaveCount = 2;
            col.color = Pulse();
            var lights = ps.lights;
            var lgo = new GameObject("FireflyLight");
            lgo.hideFlags = HideFlags.DontSave;
            lgo.transform.SetParent(go.transform, false);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point; lt.range = 1.6f; lt.intensity = 0.8f; lt.color = new Color(0.8f, 1f, 0.35f); lt.shadows = LightShadows.None;
            lgo.SetActive(false);
            lights.enabled = true; lights.light = lt; lights.ratio = 0.06f; lights.maxLights = maxLights; lights.useParticleColor = false; lights.intensityMultiplier = 1f;
        }
        else if (kind == Kind.Mist)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.22f);
            main.maxParticles = 220;
            em.rateOverTime = 45f;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            noise.strength = 0.35f; noise.frequency = 0.4f;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            col.color = Fade();
        }
        else
        {
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startColor = new Color(2.2f, 0.9f, 0.25f, 0.6f);
            main.maxParticles = 80;
            em.rateOverTime = 70f;
            sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.04f; sh.rotation = new Vector3(-90f, 0f, 0f);
            noise.strength = 0.15f; noise.frequency = 2f;
            size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            col.color = Fade();
        }
        ps.Play();
    }

    static ParticleSystem.MinMaxGradient Pulse()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.1f, 0.35f),
                    new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.2f, 0.75f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static ParticleSystem.MinMaxGradient Fade()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        return g;
    }
}
