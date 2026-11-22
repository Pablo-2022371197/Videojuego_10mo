using System;
using UnityEngine;

/// <summary>
/// Cargas de cura: recoger la esfera suma cargas; R gasta una (40 HP) si falta vida.
/// Bloquea locomoción <see cref="lockDuration"/> segundos y muestra partículas verde azulado.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(PlayerInputReader))]
public sealed class PlayerHealUse : MonoBehaviour
{
    static readonly Color ParticleColor = new Color(0.18f, 0.91f, 0.765f, 1f);

    [SerializeField, Min(1)] int healAmount = 40;
    [SerializeField, Min(0.05f)] float lockDuration = 0.5f;

    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] Health health;
    [SerializeField] PlayerAttack playerAttack;
    [SerializeField] PlayerDodge playerDodge;
    [SerializeField] PlayerHitReact playerHitReact;
    [SerializeField] Rigidbody body;

    int _charges;
    float _lockRemaining;
    ParticleSystem _particles;

    /// <summary>Cargas disponibles para R.</summary>
    public int Charges => _charges;

    /// <summary>True durante el lock de 0.5 s tras usar una carga.</summary>
    public bool IsMovementLocked => _lockRemaining > 0f;

    /// <summary>Mismo umbral: también bloquea giro en Y.</summary>
    public bool IsRotationLocked => _lockRemaining > 0f;

    /// <summary>Se dispara al cambiar el número de cargas (HUD).</summary>
    public event Action ChargesChanged;

    /// <summary>
    /// Cachea referencias y crea el sistema de partículas.
    /// </summary>
    void Awake()
    {
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();
        if (health == null)
            health = GetComponent<Health>();
        if (playerAttack == null)
            playerAttack = GetComponent<PlayerAttack>();
        if (playerDodge == null)
            playerDodge = GetComponent<PlayerDodge>();
        if (playerHitReact == null)
            playerHitReact = GetComponent<PlayerHitReact>();
        if (body == null)
            body = GetComponent<Rigidbody>();

        _particles = CreateHealParticles();
    }

    /// <summary>
    /// Suma cargas al recoger la esfera (no cura).
    /// </summary>
    public void AddCharges(int amount)
    {
        if (amount <= 0)
            return;

        _charges += amount;
        ChargesChanged?.Invoke();
    }

    /// <summary>
    /// Intenta gastar una carga con R.
    /// </summary>
    void Update()
    {
        if (_lockRemaining > 0f)
        {
            _lockRemaining -= Time.deltaTime;
            if (_lockRemaining < 0f)
                _lockRemaining = 0f;
        }

        if (inputReader == null || !inputReader.HealPressedThisFrame)
            return;

        TryUseCharge();
    }

    void TryUseCharge()
    {
        if (health == null || !health.IsAlive)
            return;

        if (health.Current >= health.MaxHealth)
            return;

        if (_charges <= 0)
            return;

        if (IsMovementLocked)
            return;

        if (playerAttack != null && playerAttack.IsMovementLocked)
            return;

        if (playerDodge != null && playerDodge.IsActive)
            return;

        if (playerHitReact != null && playerHitReact.IsMovementLocked)
            return;

        _charges--;
        ChargesChanged?.Invoke();
        health.Heal(healAmount);
        _lockRemaining = lockDuration;

        if (body != null)
        {
            var velocity = body.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            body.linearVelocity = velocity;
        }

        PlayParticles();
    }

    void PlayParticles()
    {
        if (_particles == null)
            _particles = CreateHealParticles();
        if (_particles == null)
            return;

        _particles.Clear(true);
        _particles.Play(true);
        _particles.Emit(28);
    }

    ParticleSystem CreateHealParticles()
    {
        var go = new GameObject("HealParticles");
        go.transform.SetParent(transform, false);

        var lossy = transform.lossyScale;
        var invX = Mathf.Abs(lossy.x) > 0.0001f ? 1f / lossy.x : 1f;
        var invY = Mathf.Abs(lossy.y) > 0.0001f ? 1f / lossy.y : 1f;
        var invZ = Mathf.Abs(lossy.z) > 0.0001f ? 1f / lossy.z : 1f;
        go.transform.localScale = new Vector3(invX, invY, invZ);
        go.transform.localPosition = new Vector3(0f, 1f * invY, 0f);

        var particles = go.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.duration = lockDuration;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 0.55f;
        main.startSpeed = 1.6f;
        main.startSize = 0.22f;
        main.startColor = ParticleColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 64;
        main.gravityModifier = -0.35f;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;

        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(ParticleColor, 0f),
                new GradientColorKey(ParticleColor, 1f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f),
            });
        colorOverLifetime.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GetSphereMesh();
        renderer.sharedMaterial = RuntimeUnlit.Create(ParticleColor, transparent: true);

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
    }

    static Mesh GetSphereMesh()
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.SetActive(false);
        var mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
        UnityEngine.Object.Destroy(sphere);
        return mesh;
    }
}
