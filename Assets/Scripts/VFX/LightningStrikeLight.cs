using UnityEngine;

/// <summary>
/// Coloca la Point Light del rayo sobre la partícula activa y activa sombras duras a resolución baja.
/// El módulo Lights de partículas no proyecta sombras; esta luz real sí.
/// </summary>
[DisallowMultipleComponent]
public sealed class LightningStrikeLight : MonoBehaviour
{
    ParticleSystem _system;
    Light _light;
    ParticleSystem.Particle[] _buffer;

    void Awake()
    {
        _system = GetComponent<ParticleSystem>();
        _light = GetComponentInChildren<Light>(true);
        if (_light == null)
            return;

        _light.shadows = LightShadows.Hard;
        _light.shadowStrength = 1f;
        _light.enabled = false;
        if (!_light.gameObject.activeSelf)
            _light.gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        if (_system == null || _light == null)
            return;

        var count = _system.particleCount;
        if (count <= 0)
        {
            _light.enabled = false;
            return;
        }

        if (_buffer == null || _buffer.Length < count)
            _buffer = new ParticleSystem.Particle[count];

        var read = _system.GetParticles(_buffer);
        if (read <= 0)
        {
            _light.enabled = false;
            return;
        }

        var best = 0;
        var bestLife = _buffer[0].remainingLifetime;
        for (var i = 1; i < read; i++)
        {
            if (_buffer[i].remainingLifetime > bestLife)
            {
                best = i;
                bestLife = _buffer[i].remainingLifetime;
            }
        }

        var position = _buffer[best].position;
        var space = _system.main.simulationSpace;
        if (space == ParticleSystemSimulationSpace.Local)
            position = _system.transform.TransformPoint(position);
        else if (space == ParticleSystemSimulationSpace.Custom && _system.main.customSimulationSpace != null)
            position = _system.main.customSimulationSpace.TransformPoint(position);

        _light.transform.position = position;
        _light.enabled = true;
        _light.shadows = IsVisibleAhead(position) ? LightShadows.Hard : LightShadows.None;
    }

    static bool IsVisibleAhead(Vector3 worldPosition)
    {
        var camera = Camera.main;
        if (camera == null)
            return false;

        var toLight = worldPosition - camera.transform.position;
        var ahead = Vector3.Dot(toLight, camera.transform.forward);
        if (ahead <= 0f || ahead > GameSettings.GraphicsLockedShadowDistance)
            return false;

        var viewport = camera.WorldToViewportPoint(worldPosition);
        return viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
    }
}
