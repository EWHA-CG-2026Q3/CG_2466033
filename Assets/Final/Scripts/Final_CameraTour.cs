using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

// [기말] 곡선 경로 카메라: Spline 위치 + 구간마다 바라볼 대상을 부드럽게 넘겨 가며 요구 항목을 차례로 보여 줌
public class Final_CameraTour : MonoBehaviour
{
    [System.Serializable]
    public struct Stop
    {
        public Transform target;
        [Range(0f, 1f)] public float at;
    }

    public SplineContainer path;
    public float duration = 80f;
    public Stop[] stops;
    public bool playOnStart = true;
    public Key toggleKey = Key.C;
    public float easeInOut = 0.15f;

    float t;
    bool playing;
    Quaternion look;

    void Start()
    {
        playing = playOnStart && path != null;
        t = 0f;
        if (playing) Apply(true);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame) { playing = !playing; if (playing && t >= 1f) t = 0f; }
        if (!playing || path == null) return;
        t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(1f, duration));
        Apply(false);
        if (t >= 1f) playing = false;
    }

    float Ease(float x)
    {
        float e = Mathf.Clamp(easeInOut, 0.001f, 0.49f);
        if (x < e) return x * x / (2f * e * (1f - e));
        if (x > 1f - e) { float y = 1f - x; return 1f - y * y / (2f * e * (1f - e)); }
        return (x - e * 0.5f) / (1f - e);
    }

    Vector3 LookPoint(float u)
    {
        if (stops == null || stops.Length == 0) return (Vector3)path.EvaluatePosition(Mathf.Min(1f, u + 0.02f));
        int i = 0;
        while (i < stops.Length - 1 && stops[i + 1].at <= u) i++;
        if (i >= stops.Length - 1 || u <= stops[0].at) return stops[Mathf.Clamp(i, 0, stops.Length - 1)].target.position;
        float k = Mathf.InverseLerp(stops[i].at, stops[i + 1].at, u);
        k = k * k * (3f - 2f * k);
        return Vector3.Lerp(stops[i].target.position, stops[i + 1].target.position, k);
    }

    void Apply(bool snap)
    {
        float u = Ease(t);
        Vector3 pos = path.EvaluatePosition(u);
        transform.position = pos;
        Quaternion want = Quaternion.LookRotation(LookPoint(u) - pos, Vector3.up);
        look = snap ? want : Quaternion.Slerp(look, want, 1f - Mathf.Exp(-Time.deltaTime * 3f));
        transform.rotation = look;
    }
}
