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
    [SerializeField, Min(1)] int healAmount = 40;
    [SerializeField, Min(0.05f)] float lockDuration = 0.3f;

    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] Health health;
    [SerializeField] PlayerAttack playerAttack;
    [SerializeField] PlayerDodge playerDodge;
    [SerializeField] PlayerHitReact playerHitReact;
    [SerializeField] Rigidbody body;

    int _charges;
    float _lockRemaining;

    /// <summary>Cargas disponibles para R.</summary>
    public int Charges => _charges;

    /// <summary>True durante el lock de 0.5 s tras usar una carga.</summary>
    public bool IsMovementLocked => _lockRemaining > 0f;

    /// <summary>Mismo umbral: también bloquea giro en Y.</summary>
    public bool IsRotationLocked => _lockRemaining > 0f;

    /// <summary>Se dispara al cambiar el número de cargas (HUD).</summary>
    public event Action ChargesChanged;

    /// <summary>
    /// Cachea referencias del mismo GameObject.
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

        var rising = GetComponent<PlayerDeath>();
        if (rising != null && rising.IsRising)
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

        PlayHealParticles();
        CombatSfx.PlayHealUse(transform.position + Vector3.up);
    }

    /// <summary>
    /// Burst teal a la altura del pecho.
    /// </summary>
    void PlayHealParticles()
    {
        SoftParticleFactory.PlayHealUse(transform.position + Vector3.up);
    }
}
