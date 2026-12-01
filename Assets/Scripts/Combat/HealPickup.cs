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
    /// Collider trigger y física primero; visual y luz después (Awake no debe fallar antes del trigger).
    /// </summary>
    void Awake()
    {
        EnsureTrigger();
        EnsurePickupRigidbody();
        ApplyVisual();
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
        var position = transform.position;
        try
        {
            healUse.AddCharges(chargesToAdd);
            SoftParticleFactory.PlayHealPickup(position);
            CombatSfx.PlayHealPickup(position);
        }
        finally
        {
            Destroy(gameObject);
        }
    }

    void ApplyVisual()
    {
        var renderer = GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
            return;

        var material = RuntimeUnlit.Create(GlowColor, transparent: true);
        if (material != null)
            renderer.sharedMaterial = material;
    }

    void EnsureTrigger()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null)
            sphere = gameObject.AddComponent<SphereCollider>();

        sphere.isTrigger = true;
        sphere.radius = 0.75f;
    }

    void EnsurePickupRigidbody()
    {
        var body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;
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