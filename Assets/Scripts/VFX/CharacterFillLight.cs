using UnityEngine;

/// <summary>
/// Point Light local del personaje. Compensa la escala del prefab para que
/// intensidad, rango y offset queden en metros reales.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public sealed class CharacterFillLight : MonoBehaviour
{
    const float HeightMeters = 2.55f;
    const float ForwardMeters = 0.35f;
    const float IntensityCandela = 6f;
    const float RangeMeters = 4f;

    static readonly Color Ivory = new Color(1f, 0.92f, 0.78f);

    Light _light;

    void Awake()
    {
        Apply();
        if (isActiveAndEnabled)
            CharacterTopLight.EnsureOn(transform.parent != null ? transform.parent : transform);
    }

    void OnEnable()
    {
        Apply();
        CharacterTopLight.EnsureOn(transform.parent != null ? transform.parent : transform);
    }

    void OnDisable()
    {
        if (_light == null)
            _light = GetComponent<Light>();
        if (_light != null)
            _light.enabled = false;
    }

    void OnValidate()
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
            var world = parent.position + parent.up * HeightMeters + parent.forward * ForwardMeters;
            transform.localPosition = parent.InverseTransformPoint(world);
        }

        if (_light == null)
            _light = GetComponent<Light>();
        if (_light == null)
            return;

        _light.type = LightType.Point;
        _light.lightmapBakeType = LightmapBakeType.Realtime;
        _light.intensity = IntensityCandela;
        _light.range = RangeMeters;
        _light.color = Ivory;
        _light.shadows = LightShadows.None;
        _light.bounceIntensity = 0f;
        _light.enabled = isActiveAndEnabled;
    }

    static bool AlmostZero(float value) => Mathf.Abs(value) < 0.0001f;
}
