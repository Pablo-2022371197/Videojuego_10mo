using UnityEngine;

/// <summary>
/// Placa en el suelo frente al jefe (sandbox). Al pisarla arma el chase; mientras no se pise, el jefe no persigue.
/// No es hija del jefe: se queda en el mundo cuando él camina.
/// </summary>
[DisallowMultipleComponent]
public sealed class BossChasePad : MonoBehaviour
{
    static readonly Color PadColor = new Color(0.18f, 0.07f, 0.05f, 1f);

    [SerializeField] BossAttack boss;

    bool _consumed;

    /// <summary>
    /// Cachea el jefe, pinta el cubo y deja el collider como trigger alto.
    /// </summary>
    void Awake()
    {
        if (boss == null)
            boss = FindFirstObjectByType<BossAttack>();

        ApplyVisual();
        ConfigureTrigger();
    }

    /// <summary>
    /// Arma el chase si el que entra es el jugador.
    /// </summary>
    void OnTriggerEnter(Collider other)
    {
        TryArm(other);
    }

    /// <summary>
    /// Por si el jugador ya estaba dentro al activar el trigger.
    /// </summary>
    void OnTriggerStay(Collider other)
    {
        TryArm(other);
    }

    /// <summary>
    /// Latch de una vez: arma chase y apaga placa + collider.
    /// </summary>
    void TryArm(Collider other)
    {
        if (_consumed || other == null)
            return;

        if (other.GetComponentInParent<PlayerMotor>() == null)
            return;

        if (boss == null)
            boss = FindFirstObjectByType<BossAttack>();
        if (boss == null)
            return;

        _consumed = true;
        boss.ArmChase();
        DisablePad();
    }

    /// <summary>
    /// Color unlit volcánico, distinto del DamagePad rojo.
    /// </summary>
    void ApplyVisual()
    {
        var renderer = GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
            return;

        renderer.sharedMaterial = RuntimeUnlit.Create(PadColor, transparent: false);
    }

    /// <summary>
    /// Trigger de ~2 m de alto para que la cápsula del Arcángel lo pise.
    /// </summary>
    void ConfigureTrigger()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null)
            box = gameObject.AddComponent<BoxCollider>();

        box.isTrigger = true;

        var lossy = transform.lossyScale;
        var worldHeight = 2f;
        var localHeight = lossy.y > 0.0001f ? worldHeight / lossy.y : worldHeight;
        box.size = new Vector3(1f, localHeight, 1f);
        box.center = new Vector3(0f, localHeight * 0.5f, 0f);
    }

    /// <summary>
    /// Apaga malla y collider para que se note que el pad ya se usó.
    /// </summary>
    void DisablePad()
    {
        var renderer = GetComponent<MeshRenderer>();
        if (renderer != null)
            renderer.enabled = false;

        var box = GetComponent<BoxCollider>();
        if (box != null)
            box.enabled = false;
    }
}
