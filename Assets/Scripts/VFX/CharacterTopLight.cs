using UnityEngine;

/// <summary>
/// Directional naranja desde arriba. Intensidad 0.4, independiente de la luz de environment.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public sealed class CharacterTopLight : MonoBehaviour
{
    const string ChildName = "TopLight";
    const float Intensity = 0.4f;
    static readonly Color Orange = new Color(1f, 0.54f, 0.3f);

    Light _light;

    public static void EnsureOn(Transform character)
    {
        if (character == null)
            return;
        if (character.Find(ChildName) != null)
            return;

        var go = new GameObject(ChildName);
        go.transform.SetParent(character, false);
        go.AddComponent<Light>();
        go.AddComponent<CharacterTopLight>();
    }

    void Awake()
    {
        Apply();
    }

    void OnEnable()
    {
        Apply();
    }

    void OnDisable()
    {
        if (_light == null)
            _light = GetComponent<Light>();
        if (_light != null)
            _light.enabled = false;
    }

    void LateUpdate()
    {
        Apply();
    }

    void Apply()
    {
        var parent = transform.parent;
        if (parent != null)
        {
            var s = parent.lossyScale;
            transform.localScale = new Vector3(
                AlmostZero(s.x) ? 1f : 1f / s.x,
                AlmostZero(s.y) ? 1f : 1f / s.y,
                AlmostZero(s.z) ? 1f : 1f / s.z);
            transform.position = parent.position + Vector3.up * 6f;
        }

        transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        if (_light == null)
            _light = GetComponent<Light>();
        if (_light == null)
            return;

        _light.type = LightType.Directional;
        _light.lightmapBakeType = LightmapBakeType.Realtime;
        _light.intensity = Intensity;
        _light.color = Orange;
        _light.shadows = LightShadows.None;
        _light.bounceIntensity = 0f;
        _light.enabled = isActiveAndEnabled;
    }

    static bool AlmostZero(float value) => Mathf.Abs(value) < 0.0001f;
}
