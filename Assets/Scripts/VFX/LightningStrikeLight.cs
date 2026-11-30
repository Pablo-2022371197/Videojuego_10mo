using UnityEngine;

/// <summary>
/// Coloca la Point Light del rayo sobre la partícula activa y activa sombras duras a resolución baja.
/// El módulo Lights de partículas no proyecta sombras; esta luz real sí.
/// </summary>
[DisallowMultipleComponent]
public sealed class LightningStrikeLight : MonoBehaviour
{
    const float FadeOutSeconds = 0.3f;
    const float NewbornLifeEpsilon = 0.02f;

    ParticleSystem _system;
    Light _light;
    ParticleSystem.Particle[] _buffer;
    float _peakIntensity;
    float _prevBestLife;
    float _fadeT = FadeOutSeconds;
    bool _fading;

    void Awake()
    {
        _system = GetComponent<ParticleSystem>();
        _light = GetComponentInChildren<Light>(true);
        if (_light == null)
            return;

        _light.shadows = LightShadows.Hard;
        _light.shadowStrength = 1f;
        _peakIntensity = _light.intensity;
        _light.enabled = false;
        if (!_light.gameObject.activeSelf)
            _light.gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        if (_system == null || _light == null)
            return;

        var newborn = false;
        var position = _light.transform.position;
        var count = _system.particleCount;
        if (count > 0)
        {
            if (_buffer == null || _buffer.Length < count)
                _buffer = new ParticleSystem.Particle[count];

            var read = _system.GetParticles(_buffer);
            if (read > 0)
            {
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

                if (bestLife > _prevBestLife + NewbornLifeEpsilon)
                    newborn = true;
                _prevBestLife = bestLife;

                position = _buffer[best].position;
                var space = _system.main.simulationSpace;
                if (space == ParticleSystemSimulationSpace.Local)
                    position = _system.transform.TransformPoint(position);
                else if (space == ParticleSystemSimulationSpace.Custom && _system.main.customSimulationSpace != null)
                    position = _system.main.customSimulationSpace.TransformPoint(position);

                _light.transform.position = position;
            }
            else
            {
                _prevBestLife = 0f;
            }
        }
        else
        {
            _prevBestLife = 0f;
        }

        if (newborn)
        {
            _fadeT = 0f;
            _fading = true;
            _light.intensity = _peakIntensity;
            _light.enabled = true;
            CombatSfx.PlayThunder(position);
        }

        if (!_fading)
            return;

        _fadeT += Time.deltaTime;
        if (_fadeT >= FadeOutSeconds)
        {
            _light.enabled = false;
            _light.intensity = _peakIntensity;
            _fading = false;
            return;
        }

        var u = 1f - _fadeT / FadeOutSeconds;
        _light.intensity = _peakIntensity * u * u;
        _light.enabled = true;
        _light.shadows = IsVisibleAhead(_light.transform.position) ? LightShadows.Hard : LightShadows.None;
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
