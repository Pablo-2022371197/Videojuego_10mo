using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Preview de animaciones con teclas 0-9 (teclado y numérico).
/// El idle <c>archangel_stand</c> va en bucle por el Animator Controller.
/// Los golpes con click los maneja <see cref="PlayerAttack"/> (no este script).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class AnimationPreviewHotkeys : MonoBehaviour
{
    const string IdleStateName = "archangel_stand";
    const float CrossFadeDuration = 0.15f;

    [SerializeField] Animator animator;
    [SerializeField] Health health;

    [Tooltip("Nombres de estado para las teclas 0-9 (clips que no son idle).")]
    [SerializeField]
    string[] stateNamesByKey =
    {
        "archangel_lobbyStand00",
        "archangel_lobbyStand01",
        "archangel_lobbyIntro",
        "archangel_attack00",
        "archangel_attack01",
        "archangel_actveSkill",
        "archangel_actveSkill_return",
        "archangel_hit",
        "archangel_die",
        "archangel_stun",
    };

    static readonly Key[] DigitKeys =
    {
        Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
        Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9,
    };

    static readonly Key[] NumpadKeys =
    {
        Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4,
        Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9,
    };

    /// <summary>
    /// Cachea el Animator si no está asignado en el Inspector.
    /// </summary>
    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (health == null)
            health = GetComponent<Health>();
    }

    /// <summary>
    /// Recuerda en consola cómo usar el preview (hace falta foco en la Game view).
    /// </summary>
    void Start()
    {
        Debug.Log("Animation preview: click the Game view, then press 0-9. Idle (stand) loops automatically.");
    }

    /// <summary>
    /// Cada frame: lee 0-9 y, si un clip one-shot terminó, vuelve a idle.
    /// </summary>
    void Update()
    {
        if (animator == null || stateNamesByKey == null)
            return;

        if (health != null && !health.IsAlive)
            return;

        if (GamePause.IsPaused)
            return;

        HandleHotkeys();
        ReturnToIdleIfClipFinished();
    }

    /// <summary>
    /// Si se pulsó 0-9, hace CrossFade al clip de esa tecla.
    /// </summary>
    void HandleHotkeys()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        for (var i = 0; i < stateNamesByKey.Length && i < DigitKeys.Length; i++)
        {
            if (!WasPressed(keyboard, DigitKeys[i]) && !WasPressed(keyboard, NumpadKeys[i]))
                continue;

            var stateName = stateNamesByKey[i];
            if (string.IsNullOrEmpty(stateName))
                continue;

            animator.CrossFadeInFixedTime(stateName, CrossFadeDuration, 0);
            return;
        }
    }

    /// <summary>
    /// Cuando un clip one-shot acaba, vuelve a idle. No toca los golpes (los gestiona PlayerAttack).
    /// </summary>
    void ReturnToIdleIfClipFinished()
    {
        if (animator.IsInTransition(0))
            return;

        var info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.IsName(IdleStateName))
        {
            if (!info.loop && info.normalizedTime >= 1f)
                animator.CrossFadeInFixedTime(IdleStateName, CrossFadeDuration, 0);
            return;
        }

        if (info.IsName("archangel_attack00") || info.IsName("archangel_attack01")
            || info.IsName("archangel_hit") || info.IsName("archangel_die"))
            return;

        if (info.normalizedTime < 1f)
            return;

        animator.CrossFadeInFixedTime(IdleStateName, CrossFadeDuration, 0);
    }

    /// <summary>
    /// True si esa tecla se acaba de pulsar este frame (Input System).
    /// </summary>
    static bool WasPressed(Keyboard keyboard, Key key)
    {
        var control = keyboard[key];
        return control != null && control.wasPressedThisFrame;
    }
}
