using UnityEngine;

/// <summary>
/// Un golpe del jefe: daño, rango, cooldown y ventana de hitbox de <b>ese</b> clip.
/// No reutiliza las ventanas de otro ataque ni las del Arcángel.
/// </summary>
[System.Serializable]
public sealed class BossAttackMove
{
    /// <summary>Daño por impacto de este golpe.</summary>
    [SerializeField, Min(1)] int damage = 32;

    /// <summary>Distancia horizontal (XZ) para poder elegir este golpe.</summary>
    [SerializeField, Min(0.5f)] float attackRange = 4f;

    /// <summary>Segundos de espera tras terminar este clip.</summary>
    [SerializeField, Min(0f)] float cooldownSeconds = 1f;

    /// <summary>
    /// Inicio de la ventana de daño en el clip (0 = primer frame, 1 = último).
    /// Afinar con F3 y velocidad x0.25.
    /// </summary>
    [SerializeField, Range(0f, 1f)] float hitboxStartNormalized = 0.25f;

    /// <summary>Fin de la ventana de daño en el clip (0–1).</summary>
    [SerializeField, Range(0f, 1f)] float hitboxEndNormalized = 0.65f;

    /// <summary>Daño por impacto de este golpe.</summary>
    public int Damage => damage;

    /// <summary>Distancia horizontal (XZ) para poder elegir este golpe.</summary>
    public float AttackRange => attackRange;

    /// <summary>Segundos de espera tras terminar este clip.</summary>
    public float CooldownSeconds => cooldownSeconds;

    /// <summary>Inicio de la ventana de daño (0–1 del clip).</summary>
    public float HitboxStartNormalized => hitboxStartNormalized;

    /// <summary>Fin de la ventana de daño (0–1 del clip).</summary>
    public float HitboxEndNormalized => hitboxEndNormalized;
}

/// <summary>
/// Ataques del jefe, cada uno con su clip y sus valores.
/// Crear: menú Assets → Create → Config → Boss Combat.
/// </summary>
[CreateAssetMenu(fileName = "BossCombatConfig", menuName = "Config/Boss Combat")]
public sealed class BossCombatConfig : ScriptableObject
{
    /// <summary>Cantidad de golpes cercanos cableados (01–03).</summary>
    public const int CloseAttackCount = 3;

    [Header("Close Attack 01")]
    [Tooltip("Clip: Armature_Attack Alternate_full. Valores de este golpe, no de los demás.")]
    [SerializeField] BossAttackMove closeAttack01 = new BossAttackMove();

    [Header("Close Attack 02")]
    [Tooltip("Clip: Armature_Attack Alternate 01_full. Afinar hitbox con F3; no copiar la ventana del 01.")]
    [SerializeField] BossAttackMove closeAttack02 = new BossAttackMove();

    [Header("Close Attack 03")]
    [Tooltip("Clip: Armature_Spell A Alternate_full. Afinar hitbox con F3; no copiar la ventana del 01.")]
    [SerializeField] BossAttackMove closeAttack03 = new BossAttackMove();

    /// <summary>Golpe cercano 01 (Attack Alternate_full).</summary>
    public BossAttackMove CloseAttack01 => closeAttack01;

    /// <summary>Golpe cercano 02 (Attack Alternate 01_full).</summary>
    public BossAttackMove CloseAttack02 => closeAttack02;

    /// <summary>Golpe cercano 03 (Spell A Alternate_full).</summary>
    public BossAttackMove CloseAttack03 => closeAttack03;

    /// <summary>
    /// Golpe cercano por índice (0 = 01, 1 = 02, 2 = 03), o null si no existe.
    /// </summary>
    public BossAttackMove GetCloseAttack(int index)
    {
        switch (index)
        {
            case 0: return closeAttack01;
            case 1: return closeAttack02;
            case 2: return closeAttack03;
            default: return null;
        }
    }
}
