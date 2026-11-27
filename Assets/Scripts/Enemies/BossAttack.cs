using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Jefe estático: idle (walk Alternate) en el sitio y un golpe cercano si el jugador está en rango.
/// Elige CloseAttack01/02/03 según distancia; no se desplaza ni gira.
/// CloseAttack02 inclina el modelo y vuelve a 0 con fade-out al HitboxEndNormalized.
/// Al recibir daño, recoil corto del transform visual (análogo a archangel_hit).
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

    [SerializeField] BossCombatConfig combatConfig;
    [SerializeField] Animator animator;
    [SerializeField] Health health;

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
    string _loggedAnimationKey;
    Transform _leanTarget;
    Quaternion _leanRestLocal = Quaternion.identity;
    Vector3 _leanRestLocalPos;
    float _leanAngle;
    float _leanFadeOutFrom;
    bool _leanFadingOut;
    float _hitRecoil;

    /// <summary>
    /// Cachea Animator/Health, crea hitboxes en los huesos de arma y deja idle.
    /// </summary>
    void Start()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (health == null)
            health = GetComponent<Health>();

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
    /// Cerca + cooldown listo → un CloseAttack. Si no hay jugador en rango, se queda en idle.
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
            var clipFinished = TryGetActiveAttackState(out var attackState) && attackState.normalizedTime >= 1f;
            if (clipFinished || !IsAttackActive())
            {
                var cooldown = _currentMove != null ? _currentMove.CooldownSeconds : 1f;
                _attacking = false;
                _currentMove = null;
                _currentStateName = null;
                SetAllHitboxes(false);
                _cooldownUntil = Time.time + cooldown;
            }

            return;
        }

        if (Time.time < _cooldownUntil)
            return;

        TryStartCloseAttack();
    }

    /// <summary>
    /// CloseAttack02: mantiene la inclinación hasta HitboxEndNormalized y luego hace fade-out al clip.
    /// </summary>
    void LateUpdate()
    {
        if (_leanTarget == null)
            return;

        if (!GamePause.IsPaused)
        {
            UpdateCloseAttack02LeanAngle();
            var recoilSpeed = HitRecoilSeconds > 0.0001f ? 1f / HitRecoilSeconds : 1f;
            _hitRecoil = Mathf.MoveTowards(_hitRecoil, 0f, recoilSpeed * Time.deltaTime);
        }

        ApplyVisualPose();
    }

    /// <summary>
    /// Sube la inclinación al empezar CloseAttack02; al llegar a HitboxEndNormalized baja a 0 con ease-out.
    /// </summary>
    void UpdateCloseAttack02LeanAngle()
    {
        var recoverSpeed = CloseAttack02LeanDegrees / CrossFadeDuration;
        if (!_attacking || _currentStateName != CloseAttack02StateName)
        {
            _leanFadingOut = false;
            _leanAngle = Mathf.MoveTowards(_leanAngle, 0f, recoverSpeed * Time.deltaTime);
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
    /// Nombre de estado Idle / CloseAttack01–03, o Unknown.
    /// </summary>
    static string NameOfState(AnimatorStateInfo stateInfo)
    {
        if (stateInfo.IsName(IdleStateName))
            return IdleStateName;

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
    void TryStartCloseAttack()
    {
        if (!TrySelectCloseAttack(out var index, out var move))
            return;

        _attacking = true;
        _currentMove = move;
        _currentStateName = CloseAttackStateNames[index];
        _lastMoveIndex = index;
        _leanFadingOut = false;
        _swingId++;
        _swingToken.HasHit = false;

        var damage = move.Damage;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] == null)
                continue;
            _hitboxes[i].Configure(transform, damage, true);
            _hitboxes[i].BeginSwing(_swingId, _swingToken);
            _hitboxes[i].SetHitboxActive(false);
        }

        animator.CrossFadeInFixedTime(_currentStateName, CrossFadeDuration, 0, 0f);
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

        var active = stateInfo.normalizedTime >= startNorm && stateInfo.normalizedTime <= endNorm;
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
        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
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
    /// Apaga hitboxes al morir.
    /// </summary>
    void HandleDied()
    {
        _attacking = false;
        _currentMove = null;
        _currentStateName = null;
        _leanAngle = 0f;
        _leanFadingOut = false;
        _hitRecoil = 0f;
        ResetVisualPose();
        SetAllHitboxes(false);
    }

    /// <summary>
    /// Recoil de transform al recibir daño, como el golpe que mueve el cuerpo del Arcángel.
    /// </summary>
    void HandleDamaged()
    {
        _hitRecoil = 1f;
    }

    /// <summary>
    /// Inclinación de CloseAttack02 más recoil de golpe, sin tumbar la cápsula de la raíz.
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
    /// Activa o desactiva todas las hitboxes de espada.
    /// </summary>
    void SetAllHitboxes(bool active)
    {
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] != null)
                _hitboxes[i].SetHitboxActive(active);
        }
    }
}
