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

    /// <summary>
    /// Alta con los valores de este golpe (FarAttack01 no comparte los del close).
    /// </summary>
    public BossAttackMove()
    {
    }

    /// <summary>
    /// Alta con daño, rango, cooldown y ventana ya rellenos.
    /// </summary>
    public BossAttackMove(int damage, float attackRange, float cooldownSeconds, float hitboxStartNormalized, float hitboxEndNormalized)
    {
        this.damage = damage;
        this.attackRange = attackRange;
        this.cooldownSeconds = cooldownSeconds;
        this.hitboxStartNormalized = hitboxStartNormalized;
        this.hitboxEndNormalized = hitboxEndNormalized;
    }
}

/// <summary>
/// Ataques y locomoción del jefe. Cada golpe tiene su clip y sus valores.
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

    [Tooltip("Cuándo despega (0–1 del clip). Más alto = más tiempo en el suelo. Si no cabe junto al hang antes de Hitbox Start, se recorta el hang.")]
    [SerializeField, Range(0f, 1f)] float closeAttack03AirRiseStartNormalized = 0f;

    [Tooltip("Tiempo en el pico (0–1 del clip) antes de bajar. Se recorta si el despegue tarda y no cabe antes de Hitbox Start.")]
    [SerializeField, Range(0f, 1f)] float closeAttack03AirHangNormalized = 0f;

    [Tooltip("Desplazamiento de cámara al aterrizar, en metros. 0.1 casi no se ve; 0.25–0.4 se siente.")]
    [SerializeField, Range(0f, 0.8f)] float closeAttack03ShakeAmplitude = 0.28f;

    [Tooltip("Segundos que dura la sacudida.")]
    [SerializeField, Range(0.05f, 1.2f)] float closeAttack03ShakeDuration = 0.4f;

    [Tooltip("Oscilaciones por segundo. Más bajo = temblor más legible.")]
    [SerializeField, Range(4f, 40f)] float closeAttack03ShakeFrequency = 14f;

    [Header("Far Attack 01")]
    [Tooltip("Clip: Armature_Attack Alternate 01_full. Solo con chase, fuera de close y dentro de 10 m.")]
    [SerializeField] BossAttackMove farAttack01 = new BossAttackMove(32, 10f, 1f, 0.45f, 0.65f);

    [Tooltip("Cuándo despega (0–1 del clip). Más alto = más tiempo en el suelo. Si no cabe junto al hang antes de Hitbox Start, se recorta el hang.")]
    [SerializeField, Range(0f, 1f)] float farAttack01AirRiseStartNormalized = 0f;

    [Tooltip("Tiempo en el pico (0–1 del clip) antes de bucear. Se recorta si el despegue tarda y no cabe antes de Hitbox Start.")]
    [SerializeField, Range(0f, 1f)] float farAttack01AirHangNormalized = 0f;

    [Header("Locomotion")]
    [Tooltip("Distancia XZ a la que deja de acercarse o alejarse (banda de hold).")]
    [SerializeField, Min(0.5f)] float holdDistance = 3.2f;

    [Tooltip("Por encima de esto camina hacia el jugador (histéresis respecto a hold).")]
    [SerializeField, Min(0.5f)] float approachBeyond = 3.6f;

    [Tooltip("Por debajo de esto retrocede mirando al jugador.")]
    [SerializeField, Min(0.5f)] float retreatBelow = 2.2f;

    [Tooltip("Velocidad XZ al avanzar.")]
    [SerializeField, Min(0.1f)] float walkSpeed = 2.8f;

    [Tooltip("Velocidad XZ al retroceder.")]
    [SerializeField, Min(0.1f)] float retreatSpeed = 2f;

    [Tooltip("Giro hacia el jugador, grados por segundo.")]
    [SerializeField, Min(1f)] float yawDegreesPerSecond = 180f;

    /// <summary>Golpe cercano 01 (Attack Alternate_full).</summary>
    public BossAttackMove CloseAttack01 => closeAttack01;

    /// <summary>Golpe cercano 02 (Attack Alternate 01_full).</summary>
    public BossAttackMove CloseAttack02 => closeAttack02;

    /// <summary>Golpe cercano 03 (Spell A Alternate_full).</summary>
    public BossAttackMove CloseAttack03 => closeAttack03;

    /// <summary>Instante del clip en que CloseAttack03 empieza a elevarse.</summary>
    public float CloseAttack03AirRiseStartNormalized => closeAttack03AirRiseStartNormalized;

    /// <summary>Tiempo en el pico de CloseAttack03, en fracción del clip, antes de bajar.</summary>
    public float CloseAttack03AirHangNormalized => closeAttack03AirHangNormalized;

    /// <summary>Amplitud de la sacudida de cámara al slam, en metros.</summary>
    public float CloseAttack03ShakeAmplitude => closeAttack03ShakeAmplitude;

    /// <summary>Duración de la sacudida de cámara, en segundos.</summary>
    public float CloseAttack03ShakeDuration => closeAttack03ShakeDuration;

    /// <summary>Frecuencia de la sacudida, en hertz.</summary>
    public float CloseAttack03ShakeFrequency => closeAttack03ShakeFrequency;

    /// <summary>Golpe lejano 01 (mismo clip que CloseAttack02; arco scripted).</summary>
    public BossAttackMove FarAttack01 => farAttack01;

    /// <summary>Instante del clip en que FarAttack01 empieza a elevarse.</summary>
    public float FarAttack01AirRiseStartNormalized => farAttack01AirRiseStartNormalized;

    /// <summary>Tiempo en el pico de FarAttack01, en fracción del clip, antes de bucear.</summary>
    public float FarAttack01AirHangNormalized => farAttack01AirHangNormalized;

    /// <summary>Distancia XZ de hold (idle) tras acercarse o alejarse.</summary>
    public float HoldDistance => holdDistance;

    /// <summary>Empieza a avanzar si el jugador está más lejos.</summary>
    public float ApproachBeyond => approachBeyond;

    /// <summary>Empieza a retroceder si el jugador está más cerca.</summary>
    public float RetreatBelow => retreatBelow;

    /// <summary>Velocidad al caminar hacia el jugador.</summary>
    public float WalkSpeed => walkSpeed;

    /// <summary>Velocidad al alejarse del jugador.</summary>
    public float RetreatSpeed => retreatSpeed;

    /// <summary>Velocidad de yaw hacia el jugador.</summary>
    public float YawDegreesPerSecond => yawDegreesPerSecond;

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

    /// <summary>
    /// El mayor rango XZ de los CloseAttack (umbral para poder elegir FarAttack01).
    /// </summary>
    public float MaxCloseAttackRange
    {
        get
        {
            var max = 0f;
            for (var i = 0; i < CloseAttackCount; i++)
            {
                var move = GetCloseAttack(i);
                if (move == null)
                    continue;
                if (move.AttackRange > max)
                    max = move.AttackRange;
            }

            return max;
        }
    }
}
