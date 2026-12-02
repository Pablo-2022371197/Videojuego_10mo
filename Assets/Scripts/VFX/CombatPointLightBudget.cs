using UnityEngine;

/// <summary>
/// Apaga point lights decorativas de lava lejos del jugador para bajar Forward+ sin tocar luces de gameplay.
/// </summary>
[DisallowMultipleComponent]
public sealed class CombatPointLightBudget : MonoBehaviour
{
    const float TickSeconds = 0.25f;
    const float DisableDistance = 42f;
    const float EnableDistance = 36f;
    const float LavaIntensityMin = 500f;
    const float LavaRangeMin = 60f;

    float _timer;
    Transform _player;

    public static void EnsureInScene()
    {
        if (FindFirstObjectByType<CombatPointLightBudget>(FindObjectsInactive.Include) != null)
            return;

        var go = new GameObject(nameof(CombatPointLightBudget));
        go.AddComponent<CombatPointLightBudget>();
    }

    void Update()
    {
        _timer += Time.unscaledDeltaTime;
        if (_timer < TickSeconds)
            return;

        _timer = 0f;
        RunBudget();
    }

    /// <summary>Un tick inmediato del presupuesto (p. ej. tests o tras spawn).</summary>
    public void RunBudgetNow()
    {
        RunBudget();
    }

    void RunBudget()
    {
        if (!TryResolvePlayer())
            return;

        var origin = _player.position;
        var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (var i = 0; i < lights.Length; i++)
        {
            var light = lights[i];
            if (light == null || light.type != LightType.Point)
                continue;
            if (!IsDecorativeLava(light))
                continue;

            var dist = Vector3.Distance(origin, light.transform.position);
            if (light.enabled)
            {
                if (dist > DisableDistance)
                    light.enabled = false;
            }
            else if (dist < EnableDistance)
            {
                light.enabled = true;
            }
        }
    }

    bool TryResolvePlayer()
    {
        if (_player != null)
            return true;

        var reader = FindFirstObjectByType<PlayerInputReader>(FindObjectsInactive.Exclude);
        if (reader != null)
        {
            _player = reader.transform;
            return true;
        }

        var arch = GameObject.Find("Archangel");
        if (arch != null)
        {
            _player = arch.transform;
            return true;
        }

        return false;
    }

    static bool IsDecorativeLava(Light light)
    {
        if (light.gameObject.GetComponentInParent<CharacterFillLight>(true) != null)
            return false;
        if (light.gameObject.GetComponentInParent<CharacterTopLight>(true) != null)
            return false;
        if (light.gameObject.GetComponentInParent<LightningStrikeLight>(true) != null)
            return false;

        return light.intensity >= LavaIntensityMin && light.range >= LavaRangeMin;
    }
}