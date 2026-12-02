using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Combate del Immortal Demonic: close attacks siempre; FarAttack01 solo con chase.
/// CloseAttack02 y FarAttack01 inclinan el visual; CloseAttack03 y FarAttack01 mueven la raíz.
/// El yaw y el walk los lleva <see cref="BossMotor"/>; ambos se congelan al iniciar un golpe.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class BossAttack : MonoBehaviour
{
    /// <summary>Estado de idle en el Animator Controller.</summary>
    public const string IdleStateName = "Idle";

    /// <summary>Estado CloseAttack01 (Attack Alternate_full).</summary>
    public const string CloseAttack01StateName = "CloseAttack01";

    /// <summary>Estado CloseAttack02 (Attack Alternate 01_full).</summary>
    public const string CloseAttack02StateName = "CloseAttack02";

    /// <summary>Estado CloseAttack03 (Spell A Alternate_full).</summary>
    public const string CloseAttack03StateName = "CloseAttack03";

    /// <summary>Estado FarAttack01 (mismo clip que CloseAttack02, arco 5 m / −35°).</summary>
    public const string FarAttack01StateName = "FarAttack01";

    /// <summary>Nombres de estado de los tres golpes cercanos, en el mismo orden que <see cref="BossCombatConfig"/>.</summary>
    public static readonly string[] CloseAttackStateNames =
    {
        CloseAttack01StateName,
        CloseAttack02StateName,
        CloseAttack03StateName,
    };

    const float CrossFadeDuration = 0.15f;
    const float CloseAttack02LeanDegrees = 35f;
    const float HitRecoilMeters = 0.22f;
    const float HitRecoilSeconds = 0.18f;
    const float FarAttackRiseMeters = 5f;
    const float FarAttackDivePitchDegrees = 35f;
    static readonly float FarAttackMaxTravel =
        FarAttackRiseMeters / Mathf.Tan(FarAttackDivePitchDegrees * Mathf.Deg2Rad);
    const float SlamRiseMeters = 4f;
    const float CloseAttack03AnimLeadNormalized = 0.20f;
    const float HitboxRadiusScale = 2f;

    [SerializeField] BossCombatConfig combatConfig;
    [SerializeField] Animator animator;
    [SerializeField] Health health;
    [SerializeField] BossMotor motor;

    readonly List<SwordHitbox> _hitboxes = new List<SwordHitbox>(2);
    readonly SwordHitbox.SwingHitToken _swingToken = new SwordHitbox.SwingHitToken();
    readonly int[] _candidateBuffer = new int[BossCombatConfig.CloseAttackCount];
    PlayerMotor _player;
    BossAttackMove _currentMove;
    string _currentStateName;
    int _swingId;
    int _lastMoveIndex = -1;
    float _cooldownUntil;
    bool _attacking;
    bool _farAttacking;
    string _loggedAnimationKey;
    Transform _leanTarget;
    Quaternion _leanRestLocal = Quaternion.identity;
    Vector3 _leanRestLocalPos;
    float _leanAngle;
    float _leanFadeOutFrom;
    bool _leanFadingOut;
    float _hitRecoil;
    Vector3 _arcStart;
    Vector3 _arcLand;
    float _arcRestY;
    bool _slamShakePlayed;
    bool _hitboxWasActive;
    ThirdPersonFollowCamera _shakeCamera;

    /// <summary>
    /// Cachea Animator/Health/Motor, crea hitboxes en los huesos de arma y deja idle.
    /// </summary>
    void Start()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (health == null)
            health = GetComponent<Health>();
        if (motor == null)
            motor = GetComponent<BossMotor>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _leanTarget = animator.transform;
            _leanRestLocal = _leanTarget.localRotation;
            _leanRestLocalPos = _leanTarget.localPosition;
            if (animator.runtimeAnimatorController != null)
            {
                animator.Play(IdleStateName, 0, 0f);
                LogPlayingAnimationIfChanged();
            }
        }

        var initial = combatConfig != null ? combatConfig.GetCloseAttack(0) : null;
        var damage = initial != null ? initial.Damage : 32;
        var created = SwordHitbox.EnsureOnWeaponBones(transform, transform, damage);
        for (var i = 0; i < created.Length; i++)
            _hitboxes.Add(created[i]);

        SetAllHitboxes(false);
        if (health != null)
        {
            health.Died += HandleDied;
            health.Damaged += HandleDamaged;
        }
    }

    /// <summary>
    /// Latch permanente: el jefe empieza a seguir al jugador (locomoción + FarAttack01).
    /// </summary>
    public void ArmChase()
    {
        if (motor == null)
            motor = GetComponent<BossMotor>();
        if (motor != null)
            motor.ArmChase();
    }

    /// <summary>
    /// Quita las suscripciones de vida.
    /// </summary>
    void OnDestroy()
    {
        if (health != null)
        {
            health.Died -= HandleDied;
            health.Damaged -= HandleDamaged;
        }
    }

    /// <summary>
    /// Close en rango; FarAttack01 si hay chase y el jugador está a 4–10 m.
    /// </summary>
    void Update()
    {
        if (GamePause.IsPaused)
            return;

        if (health != null && !health.IsAlive)
        {
            SetAllHitboxes(false);
            return;
        }

        if (animator == null)
            return;

        LogPlayingAnimationIfChanged();

        if (_attacking)
        {
            UpdateHitboxWindow();
            UpdateRootArc();
            var clipFinished = TryGetActiveAttackState(out var attackState) && AttackClockNormalized(attackState) >= 1f;
            if (clipFinished || !IsAttackActive())
                FinishAttack();

            return;
        }

        if (Time.time < _cooldownUntil)
            return;

        if (TryStartCloseAttack())
            return;

        TryStartFarAttack();
    }

    /// <summary>
    /// CloseAttack02 / FarAttack01: inclinación hasta HitboxEndNormalized y fade-out.
    /// Fuera de eso, la inclinación de WalkForward (20°) que pide el motor.
    /// </summary>
    void LateUpdate()
    {
        if (_leanTarget == null)
            return;

        if (!GamePause.IsPaused)
        {
            UpdateAttackLeanAngle();
            var recoilSpeed = HitRecoilSeconds > 0.0001f ? 1f / HitRecoilSeconds : 1f;
            _hitRecoil = Mathf.MoveTowards(_hitRecoil, 0f, recoilSpeed * Time.deltaTime);
        }

        ApplyVisualPose();
    }

    /// <summary>
    /// Termina el golpe: cooldown, hitboxes off y el motor recupera yaw y XZ.
    /// </summary>
    void FinishAttack()
    {
        var cooldown = _currentMove != null ? _currentMove.CooldownSeconds : 1f;
        _attacking = false;
        _farAttacking = false;
        _currentMove = null;
        _currentStateName = null;
        _slamShakePlayed = false;
        SetAllHitboxes(false);
        SetHitboxRadiusScale(1f);
        _cooldownUntil = Time.time + cooldown;
        if (motor != null)
            motor.EndAttackHold();
    }

    /// <summary>
    /// Sube la inclinación de CloseAttack02 / FarAttack01; si no, camina hacia la de walk.
    /// </summary>
    void UpdateAttackLeanAngle()
    {
        var recoverSpeed = CloseAttack02LeanDegrees / CrossFadeDuration;
        var walkLean = motor != null ? motor.DesiredWalkLeanDegrees : 0f;
        if (!_attacking || !IsForwardLeanAttack())
        {
            _leanFadingOut = false;
            _leanAngle = Mathf.MoveTowards(_leanAngle, walkLean, recoverSpeed * Time.deltaTime);
            return;
        }

        if (!TryGetActiveAttackState(out var stateInfo) || _currentMove == null)
        {
            _leanAngle = Mathf.MoveTowards(_leanAngle, CloseAttack02LeanDegrees, recoverSpeed * Time.deltaTime);
            return;
        }

        var endNorm = _currentMove.HitboxEndNormalized;
        var norm = Mathf.Clamp01(stateInfo.normalizedTime);
        if (norm < endNorm)
        {
            _leanFadingOut = false;
            _leanAngle = Mathf.MoveTowards(_leanAngle, CloseAttack02LeanDegrees, recoverSpeed * Time.deltaTime);
            return;
        }

        if (!_leanFadingOut)
        {
            _leanFadingOut = true;
            _leanFadeOutFrom = _leanAngle;
        }

        var span = Mathf.Max(0.0001f, 1f - endNorm);
        var t = Mathf.Clamp01((norm - endNorm) / span);
        var inv = 1f - t;
        var eased = 1f - inv * inv * inv;
        _leanAngle = Mathf.Lerp(_leanFadeOutFrom, 0f, eased);
    }

    /// <summary>
    /// True si el golpe actual usa la inclinación de 35° (CloseAttack02 o FarAttack01).
    /// </summary>
    bool IsForwardLeanAttack()
    {
        return _currentStateName == CloseAttack02StateName || _currentStateName == FarAttack01StateName;
    }

    /// <summary>
    /// Escribe en consola el estado y el clip cuando cambia lo que reproduce el Animator.
    /// </summary>
    void LogPlayingAnimationIfChanged()
    {
        if (animator.runtimeAnimatorController == null)
            return;

        var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        var stateName = NameOfState(stateInfo);
        var clipName = CurrentClipName(animator.GetCurrentAnimatorClipInfo(0));
        var key = stateName + "|" + clipName;
        if (key == _loggedAnimationKey)
            return;

        _loggedAnimationKey = key;
        Debug.Log("ImmortalDemonic: " + stateName + " — " + clipName, animator);
    }

    /// <summary>
    /// Nombre de estado de locomoción o ataque, o Unknown.
    /// </summary>
    static string NameOfState(AnimatorStateInfo stateInfo)
    {
        if (stateInfo.IsName(IdleStateName))
            return IdleStateName;
        if (stateInfo.IsName(BossMotor.WalkBackStateName))
            return BossMotor.WalkBackStateName;
        if (stateInfo.IsName(BossMotor.WalkForwardStateName))
            return BossMotor.WalkForwardStateName;
        if (stateInfo.IsName(FarAttack01StateName))
            return FarAttack01StateName;

        for (var i = 0; i < CloseAttackStateNames.Length; i++)
        {
            if (stateInfo.IsName(CloseAttackStateNames[i]))
                return CloseAttackStateNames[i];
        }

        return "Unknown";
    }

    /// <summary>
    /// Nombre del clip en el slot 0, o sin clip.
    /// </summary>
    static string CurrentClipName(AnimatorClipInfo[] clips)
    {
        if (clips == null || clips.Length == 0 || clips[0].clip == null)
            return "sin clip";
        return clips[0].clip.name;
    }

    /// <summary>
    /// Elige un CloseAttack en rango, aplica su daño y hace CrossFade a su estado.
    /// </summary>
    bool TryStartCloseAttack()
    {
        if (!TrySelectCloseAttack(out var index, out var move))
            return false;

        BeginAttack(CloseAttackStateNames[index], move);
        _lastMoveIndex = index;
        if (_currentStateName == CloseAttack03StateName)
            BeginSlamArc();
        return true;
    }

    /// <summary>
    /// FarAttack01 si hay chase y el jugador está fuera de close y dentro de 10 m.
    /// </summary>
    void TryStartFarAttack()
    {
        if (motor == null || !motor.ChaseArmed || combatConfig == null)
            return;

        var move = combatConfig.FarAttack01;
        if (move == null)
            return;

        CachePlayer();
        if (_player == null)
            return;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        var distSq = toPlayer.sqrMagnitude;
        var minRange = combatConfig.MaxCloseAttackRange;
        var maxRange = move.AttackRange;
        if (distSq <= minRange * minRange || distSq > maxRange * maxRange)
            return;

        BeginAttack(FarAttack01StateName, move);
        _farAttacking = true;
        BeginFarAttackArc();
    }

    /// <summary>
    /// Congela yaw y locomoción, configura hitboxes y CrossFadea al estado del golpe.
    /// </summary>
    void BeginAttack(string stateName, BossAttackMove move)
    {
        _attacking = true;
        _farAttacking = false;
        _currentMove = move;
        _currentStateName = stateName;
        _leanFadingOut = false;
        _slamShakePlayed = false;
        _swingId++;
        _swingToken.Reset();
        _hitboxWasActive = false;

        if (motor != null)
            motor.BeginAttackHold();

        var damage = move.Damage;
        var radiusScale = HitboxRadiusScale;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] == null)
                continue;
            _hitboxes[i].Configure(transform, damage, true);
            _hitboxes[i].BeginSwing(_swingId, _swingToken);
            _hitboxes[i].SetRadiusScale(radiusScale);
            _hitboxes[i].SetHitboxActive(false);
        }

        var clipStart = stateName == CloseAttack03StateName ? CloseAttack03AnimLeadNormalized : 0f;
        animator.CrossFadeInFixedTime(_currentStateName, CrossFadeDuration, 0, clipStart);
    }

    /// <summary>
    /// Captura origen, aterrizaje (recortado al jugador) y yaw para FarAttack01.
    /// </summary>
    void BeginFarAttackArc()
    {
        _arcStart = transform.position;
        if (motor != null)
        {
            motor.RefreshRestY();
            _arcRestY = motor.RestY;
        }
        else
            _arcRestY = transform.position.y;
        _arcStart.y = _arcRestY;

        Vector3 dir;
        float playerDist;
        if (motor != null && motor.TryGetFlatToPlayer(out var flat, out playerDist))
        {
            dir = flat * (1f / playerDist);
            motor.SnapYawToDirection(dir);
        }
        else
        {
            dir = FlattenForward();
            playerDist = 1f;
            CachePlayer();
            if (_player != null)
            {
                flat = _player.transform.position - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f)
                {
                    playerDist = flat.magnitude;
                    dir = flat * (1f / playerDist);
                }
            }

            motor?.SnapYawToDirection(dir);
        }

        var travel = Mathf.Min(playerDist, FarAttackMaxTravel);
        _arcLand = _arcStart + dir * travel;
        _arcLand.y = motor != null ? motor.SampleGroundY(_arcLand) : _arcRestY;
    }

    /// <summary>
    /// Captura origen para el slam vertical de CloseAttack03.
    /// </summary>
    void BeginSlamArc()
    {
        if (motor != null)
            motor.RefreshRestY();
        _arcRestY = motor != null ? motor.RestY : transform.position.y;
        _arcStart = transform.position;
        _arcStart.y = _arcRestY;
        _arcLand = _arcStart;
    }

    /// <summary>
    /// Mueve la raíz en FarAttack01 o CloseAttack03 según el tiempo normalizado.
    /// </summary>
    void UpdateRootArc()
    {
        if (motor == null || _currentMove == null)
            return;

        if (!TryGetActiveAttackState(out var stateInfo))
            return;

        var norm = AttackClockNormalized(stateInfo);
        if (_farAttacking)
            ApplyFarAttackArc(norm);
        else if (_currentStateName == CloseAttack03StateName)
            ApplySlamArc(norm);
    }

    /// <summary>
    /// Sube 5 m, se queda en el pico el hang del config y bucea a −35° para aterrizar en HitboxStartNormalized.
    /// </summary>
    void ApplyFarAttackArc(float norm)
    {
        var startNorm = _currentMove.HitboxStartNormalized;
        var riseStartCfg = combatConfig != null ? combatConfig.FarAttack01AirRiseStartNormalized : 0f;
        var hang = combatConfig != null ? combatConfig.FarAttack01AirHangNormalized : 0f;
        ResolveAirArcTimes(startNorm, riseStartCfg, hang, 0.35f, out var riseStart, out var riseEnd, out var hangEnd);
        var peakY = _arcRestY + FarAttackRiseMeters;
        var peak = _arcStart;
        peak.y = peakY;

        if (norm >= startNorm)
        {
            motor.SetRootPosition(_arcLand);
            if (!_slamShakePlayed)
            {
                _slamShakePlayed = true;
                CombatSfx.PlayBossSlam(transform.position);
            }
            return;
        }

        if (norm < riseStart)
        {
            motor.SetRootPosition(_arcStart);
            return;
        }

        if (norm < riseEnd)
        {
            var span = Mathf.Max(0.0001f, riseEnd - riseStart);
            var t = EaseInOut(Mathf.Clamp01((norm - riseStart) / span));
            var p = _arcStart;
            p.y = Mathf.Lerp(_arcRestY, peakY, t);
            motor.SetRootPosition(p);
            return;
        }

        if (norm < hangEnd)
        {
            motor.SetRootPosition(peak);
            return;
        }

        var diveSpan = Mathf.Max(0.0001f, startNorm - hangEnd);
        var diveT = Mathf.Clamp01((norm - hangEnd) / diveSpan);
        diveT *= diveT;
        motor.SetRootPosition(Vector3.Lerp(peak, _arcLand, diveT));
    }

    /// <summary>
    /// Sube 4 m, se queda en el pico el hang del config y cae rápido; el impacto coincide con HitboxStartNormalized.
    /// </summary>
    void ApplySlamArc(float norm)
    {
        var startNorm = _currentMove.HitboxStartNormalized;
        var riseStartCfg = combatConfig != null ? combatConfig.CloseAttack03AirRiseStartNormalized : 0f;
        var hang = combatConfig != null ? combatConfig.CloseAttack03AirHangNormalized : 0f;
        ResolveAirArcTimes(startNorm, riseStartCfg, hang, 0.4f, out var riseStart, out var riseEnd, out var hangEnd);
        var peakY = _arcRestY + SlamRiseMeters;
        var p = _arcStart;

        if (norm >= startNorm)
        {
            p.y = _arcRestY;
            motor.SetRootPosition(p);
            PlaySlamShakeOnce();
            return;
        }

        if (norm < riseStart)
        {
            p.y = _arcRestY;
        }
        else if (norm < riseEnd)
        {
            var span = Mathf.Max(0.0001f, riseEnd - riseStart);
            var t = EaseInOut(Mathf.Clamp01((norm - riseStart) / span));
            p.y = Mathf.Lerp(_arcRestY, peakY, t);
        }
        else if (norm < hangEnd)
        {
            p.y = peakY;
        }
        else
        {
            var span = Mathf.Max(0.0001f, startNorm - hangEnd);
            var t = Mathf.Clamp01((norm - hangEnd) / span);
            t *= t;
            p.y = Mathf.Lerp(peakY, _arcRestY, t);
        }

        motor.SetRootPosition(p);
    }

    /// <summary>
    /// Reparte suelo, subida, hang y descenso para aterrizar en HitboxStart.
    /// El despegue y una subida visible tienen prioridad; el hang se recorta si no cabe.
    /// </summary>
    static void ResolveAirArcTimes(
        float hitboxStartNormalized,
        float riseStartNormalized,
        float hangNormalized,
        float riseFraction,
        out float riseStart,
        out float riseEnd,
        out float hangEnd)
    {
        const float minRise = 0.12f;
        const float minDive = 0.05f;
        var impact = Mathf.Clamp01(hitboxStartNormalized);
        var maxRiseStart = Mathf.Max(0f, impact - minRise - minDive);
        riseStart = Mathf.Clamp(riseStartNormalized, 0f, maxRiseStart);
        var hangRoom = Mathf.Max(0f, impact - riseStart - minRise - minDive);
        var hang = Mathf.Clamp(hangNormalized, 0f, hangRoom);
        var window = Mathf.Max(minRise + minDive, impact - riseStart - hang);
        var riseSpan = Mathf.Clamp(window * riseFraction, minRise, window - minDive);
        riseEnd = riseStart + riseSpan;
        hangEnd = riseEnd + hang;
        if (hangEnd > impact - minDive)
            hangEnd = Mathf.Max(riseEnd, impact - minDive);
    }

    /// <summary>
    /// Arranque y frenado suaves (smoothstep). El ease-out anterior cubría casi toda la altura al inicio.
    /// </summary>
    static float EaseInOut(float t)
    {
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// Shake leve de cámara al aterrizar CloseAttack03, una vez por golpe.
    /// </summary>
    void PlaySlamShakeOnce()
    {
        if (_slamShakePlayed)
            return;

        _slamShakePlayed = true;
        CombatSfx.PlayBossSlam(transform.position);
        if (_shakeCamera == null)
            _shakeCamera = FindFirstObjectByType<ThirdPersonFollowCamera>();
        var cam = _shakeCamera;
        if (cam == null)
            return;

        var amplitude = combatConfig != null ? combatConfig.CloseAttack03ShakeAmplitude : 0.28f;
        var duration = combatConfig != null ? combatConfig.CloseAttack03ShakeDuration : 0.4f;
        var frequency = combatConfig != null ? combatConfig.CloseAttack03ShakeFrequency : 14f;
        cam.AddShake(amplitude, duration, frequency);
    }

    /// <summary>
    /// Forward horizontal del jefe, o Vector3.forward si está mirando arriba.
    /// </summary>
    Vector3 FlattenForward()
    {
        var facing = transform.forward;
        facing.y = 0f;
        return facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector3.forward;
    }

    /// <summary>
    /// Enciende las espadas solo dentro de la ventana normalizada del golpe actual.
    /// </summary>
    void UpdateHitboxWindow()
    {
        if (!TryGetActiveAttackState(out var stateInfo) || _currentMove == null)
        {
            SetAllHitboxes(false);
            return;
        }

        var startNorm = _currentMove.HitboxStartNormalized;
        var endNorm = _currentMove.HitboxEndNormalized;
        if (endNorm < startNorm)
            endNorm = startNorm;

        var norm = AttackClockNormalized(stateInfo);
        var active = norm >= startNorm && norm <= endNorm;
        SetAllHitboxes(active);
    }

    /// <summary>
    /// True si el Animator está en el golpe actual o transicionando hacia él.
    /// </summary>
    bool IsAttackActive()
    {
        if (string.IsNullOrEmpty(_currentStateName))
            return false;

        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.IsName(_currentStateName))
                return true;
        }

        return animator.GetCurrentAnimatorStateInfo(0).IsName(_currentStateName);
    }

    /// <summary>
    /// StateInfo del golpe actual o del que está entrando.
    /// </summary>
    bool TryGetActiveAttackState(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;
        if (string.IsNullOrEmpty(_currentStateName))
            return false;

        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.IsName(_currentStateName))
            {
                stateInfo = next;
                return true;
            }
        }

        var current = animator.GetCurrentAnimatorStateInfo(0);
        if (!current.IsName(_currentStateName))
            return false;

        stateInfo = current;
        return true;
    }

    /// <summary>
    /// Elige un CloseAttack cuyo rango cubra al jugador; evita repetir el último si hay otro.
    /// </summary>
    bool TrySelectCloseAttack(out int index, out BossAttackMove move)
    {
        index = 0;
        move = null;
        CachePlayer();
        if (_player == null || combatConfig == null)
            return false;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        var distSq = toPlayer.sqrMagnitude;

        var count = FillCandidates(distSq, skipLast: true);
        if (count == 0)
            count = FillCandidates(distSq, skipLast: false);
        if (count == 0)
            return false;

        index = _candidateBuffer[Random.Range(0, count)];
        move = combatConfig.GetCloseAttack(index);
        return move != null;
    }

    /// <summary>
    /// Llena el buffer con índices de golpes cuyo rango alcanza al jugador.
    /// </summary>
    int FillCandidates(float distanceSq, bool skipLast)
    {
        var count = 0;
        for (var i = 0; i < BossCombatConfig.CloseAttackCount; i++)
        {
            if (skipLast && i == _lastMoveIndex)
                continue;

            var candidate = combatConfig.GetCloseAttack(i);
            if (candidate == null)
                continue;

            var range = candidate.AttackRange;
            if (distanceSq <= range * range)
                _candidateBuffer[count++] = i;
        }

        return count;
    }

    /// <summary>
    /// Busca al Arcángel si aún no está cacheado.
    /// </summary>
    void CachePlayer()
    {
        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
    }

    /// <summary>
    /// Revancha: vida al máximo, sin quedarse a media zancada en el aire.
    /// </summary>
    public void RecoverForRematch()
    {
        if (health != null)
            health.SetCurrent(health.MaxHealth);

        _attacking = false;
        _farAttacking = false;
        _currentMove = null;
        _currentStateName = null;
        _leanAngle = 0f;
        _leanFadingOut = false;
        _hitRecoil = 0f;
        _slamShakePlayed = false;
        _cooldownUntil = 0f;
        ResetVisualPose();
        SetAllHitboxes(false);
        SetHitboxRadiusScale(1f);
        if (motor != null)
            motor.EndAttackHold();
        if (animator != null)
            animator.CrossFadeInFixedTime(IdleStateName, CrossFadeDuration, 0, 0f);
    }

    /// <summary>
    /// Apaga hitboxes al morir y suelta el motor.
    /// </summary>
    void HandleDied()
    {
        _attacking = false;
        _farAttacking = false;
        _currentMove = null;
        _currentStateName = null;
        _leanAngle = 0f;
        _leanFadingOut = false;
        _hitRecoil = 0f;
        _slamShakePlayed = false;
        ResetVisualPose();
        SetAllHitboxes(false);
        SetHitboxRadiusScale(1f);
        CombatSfx.PlayBossDeath(transform.position);
        if (motor != null)
            motor.EndAttackHold();
        DemoCompleteView.NotifyBossDefeated();
    }

    /// <summary>
    /// Recoil de transform al recibir daño, como el golpe que mueve el cuerpo del Arcángel.
    /// </summary>
    void HandleDamaged()
    {
        _hitRecoil = 1f;
        CombatSfx.PlayBossHurt(transform.position);
    }

    /// <summary>
    /// Inclinación de ataque o walk más recoil de golpe, sin tumbar la cápsula de la raíz.
    /// </summary>
    void ApplyVisualPose()
    {
        if (_leanAngle <= 0.0001f)
            _leanTarget.localRotation = _leanRestLocal;
        else
        {
            var facing = transform.forward;
            facing.y = 0f;
            var axis = facing.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, facing.normalized) : Vector3.zero;
            if (axis.sqrMagnitude < 0.0001f)
                _leanTarget.localRotation = _leanRestLocal;
            else
            {
                var parentRotation = _leanTarget.parent != null ? _leanTarget.parent.rotation : Quaternion.identity;
                var restWorld = parentRotation * _leanRestLocal;
                _leanTarget.rotation = Quaternion.AngleAxis(_leanAngle, axis.normalized) * restWorld;
            }
        }

        var restWorldPos = _leanTarget.parent != null
            ? _leanTarget.parent.TransformPoint(_leanRestLocalPos)
            : _leanRestLocalPos;
        if (_hitRecoil <= 0.0001f)
        {
            _leanTarget.localPosition = _leanRestLocalPos;
            return;
        }

        var away = transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
            away = Vector3.back;
        _leanTarget.position = restWorldPos - away.normalized * (HitRecoilMeters * _hitRecoil);
    }

    /// <summary>
    /// Devuelve rotación y posición visual al reposo.
    /// </summary>
    void ResetVisualPose()
    {
        if (_leanTarget == null)
            return;
        _leanTarget.localRotation = _leanRestLocal;
        _leanTarget.localPosition = _leanRestLocalPos;
    }

    /// <summary>
    /// Reloj 0–1 del golpe. CloseAttack03 arranca el clip un 20% adelante y remapea el resto.
    /// </summary>
    float AttackClockNormalized(AnimatorStateInfo stateInfo)
    {
        var raw = stateInfo.normalizedTime;
        if (_currentStateName != CloseAttack03StateName)
            return Mathf.Clamp01(raw);

        var lead = CloseAttack03AnimLeadNormalized;
        var span = 1f - lead;
        if (span < 0.0001f)
            return Mathf.Clamp01(raw);

        return Mathf.Clamp01((raw - lead) / span);
    }

    /// <summary>
    /// Radio de las cápsulas de espada. CloseAttack03 usa 1.5; el resto, 1.
    /// </summary>
    void SetHitboxRadiusScale(float scale)
    {
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] != null)
                _hitboxes[i].SetRadiusScale(scale);
        }
    }

    /// <summary>
    /// Activa o desactiva todas las hitboxes de espada.
    /// </summary>
    void SetAllHitboxes(bool active)
    {
        if (active && !_hitboxWasActive)
            CombatSfx.PlayBossWhoosh(transform.position);

        _hitboxWasActive = active;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] != null)
                _hitboxes[i].SetHitboxActive(active);
        }
    }
}
