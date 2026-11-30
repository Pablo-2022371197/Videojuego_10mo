using UnityEngine;

/// <summary>
/// Pickup de cura: brillo verde azulado. Al entrar el jugador suma cargas utilizables (R) y desaparece.
/// </summary>
[DisallowMultipleComponent]
public sealed class HealPickup : MonoBehaviour
{
    static readonly Color GlowColor = new Color(0.18f, 0.91f, 0.765f, 0.45f);

    [SerializeField, Min(1)] int chargesToAdd = 3;

    bool _consumed;

    /// <summary>
    /// Aplica material de brillo, luz y collider trigger.
    /// </summary>
    void Awake()
    {
        ApplyVisual();
        EnsureTrigger();
        EnsureLight();
    }

    /// <summary>
    /// Suma cargas al jugador y destruye el pickup.
    /// </summary>
    void OnTriggerEnter(Collider other)
    {
        TryConsume(other);
    }

    /// <summary>
    /// Por si el jugador ya estaba dentro al activar el trigger.
    /// </summary>
    void OnTriggerStay(Collider other)
    {
        TryConsume(other);
    }

    void TryConsume(Collider other)
    {
        if (_consumed || other == null)
            return;

        var motor = other.GetComponentInParent<PlayerMotor>();
        if (motor == null)
            return;

        var healUse = motor.GetComponent<PlayerHealUse>();
        if (healUse == null)
            return;

        _consumed = true;
        healUse.AddCharges(chargesToAdd);
        SoftParticleFactory.PlayHealPickup(transform.position);
        CombatSfx.PlayHealPickup(transform.position);
        Destroy(gameObject);
    }

    void ApplyVisual()
    {
        var renderer = GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
            return;

        renderer.sharedMaterial = RuntimeUnlit.Create(GlowColor, transparent: true);
    }

    void EnsureTrigger()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null)
            sphere = gameObject.AddComponent<SphereCollider>();

        sphere.isTrigger = true;
        sphere.radius = 0.75f;
    }

    void EnsureLight()
    {
        var light = GetComponent<Light>();
        if (light == null)
            light = GetComponentInChildren<Light>();
        if (light == null)
            light = gameObject.AddComponent<Light>();

        light.type = LightType.Point;
        light.color = new Color(0.18f, 0.91f, 0.765f, 1f);
        light.intensity = 4f;
        light.range = 4f;
        light.shadows = LightShadows.None;
    }
}
