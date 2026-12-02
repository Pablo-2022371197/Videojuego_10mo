using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Pool;

/// <summary>
/// One-shots al mixer. No usa PlayClipAtPoint: cada voz sale de un emitter del pool.
/// </summary>
[DefaultExecutionOrder(-800)]
public sealed class CombatSfx : MonoBehaviour
{
    const int DefaultCapacity = 16;
    const int MaxPool = 32;
    const float CombatPitchJitter = 0.05f;
    const float ThunderNearMeters = 40f;
    const float ThunderFarMeters = 1200f;
    const float ThunderSpeedOfSound = 340f;
    const float ThunderMaxDelay = 2f;
    const float ThunderFarVolume = 0.7f;
    const float ThunderFarPitch = 0.86f;
    const float ThunderMaxPan = 0.85f;
    const int ThunderPriority = 32;
    const float PlayerWhooshSemitones = -1f;
    const float BossWhooshSemitones = -3f;
    const float BossWhooshBass = 0.82f;
    const float CombatReverbFloor = 0.12f;
    const float ThunderFarReverbStart = 0.45f;
    const float UiClickVolume = 0.4f;
    const float BossVoiceReverb = 0.72f;

    static CombatSfx _instance;

    SfxLibrary _library;
    ObjectPool<SfxEmitter> _pool;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        Ensure();
    }

    public static CombatSfx Ensure()
    {
        if (_instance != null)
            return _instance;

        var go = new GameObject("CombatSfx");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CombatSfx>();
        return _instance;
    }

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        _library = SfxLibrary.LoadDefault();
        if (_library != null)
        {
            _library.PreloadThunder();
            _library.PreloadCombatMusic();
        }
        GameSettings.ApplyAudio();
        _pool = new ObjectPool<SfxEmitter>(CreateEmitter, OnGet, OnRelease, OnDestroyEmitter, true, DefaultCapacity, MaxPool);
    }

    SfxEmitter CreateEmitter()
    {
        var go = new GameObject("SfxEmitter");
        go.transform.SetParent(transform, false);
        go.AddComponent<AudioSource>();
        var emitter = go.AddComponent<SfxEmitter>();
        emitter.Bind(this);
        go.SetActive(false);
        return emitter;
    }

    static void OnGet(SfxEmitter emitter)
    {
        emitter.gameObject.SetActive(true);
    }

    static void OnRelease(SfxEmitter emitter)
    {
        emitter.Source.Stop();
        emitter.ResetFx();
        emitter.gameObject.SetActive(false);
    }

    static void OnDestroyEmitter(SfxEmitter emitter)
    {
        if (emitter != null)
            Destroy(emitter.gameObject);
    }

    public void Return(SfxEmitter emitter)
    {
        if (emitter == null || !emitter.Live)
            return;
        emitter.Live = false;
        _pool.Release(emitter);
    }

    public static void PlayUiHover()
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.UiHover : null, sfx.UiGroup, Vector3.zero, 0f, 0f, 0.55f);
    }

    public static void PlayUiClick()
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.UiClick : null, sfx.UiGroup, Vector3.zero, 0f, 0f, UiClickVolume);
    }

    public static void PlayLockOn(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.LockOn : null, sfx.SfxGroup, position, 0.35f, CombatPitchJitter, 0.85f);
    }

    public static void PlaySwordWhoosh(Vector3 position)
    {
        var sfx = Ensure();
        var pitch = Mathf.Pow(2f, PlayerWhooshSemitones / 12f);
        sfx.Play(sfx._library != null ? sfx._library.SwordWhoosh : null, sfx.SfxGroup, position, 0.65f, CombatPitchJitter, 0.9f, pitch);
    }

    public static void PlaySwordWall(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.SwordWall : null, sfx.SfxGroup, position, 0.8f, CombatPitchJitter, 1f);
    }

    public static void PlaySwordFlesh(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.SwordFlesh : null, sfx.SfxGroup, position, 0.8f, CombatPitchJitter, 1f);
    }

    public static void PlayPlayerHurt(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.PlayerHurt : null, sfx.SfxGroup, position, 0.4f, CombatPitchJitter, 1f);
    }

    public static void PlayDodge(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.Dodge : null, sfx.SfxGroup, position, 0.55f, CombatPitchJitter, 0.9f);
    }

    public static void PlayHealUse(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.HealUse : null, sfx.SfxGroup, position, 0.35f, CombatPitchJitter, 0.9f);
    }

    public static void PlayHealPickup(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.HealPickup : null, sfx.SfxGroup, position, 0.45f, CombatPitchJitter, 0.85f);
    }

    public static void PlayPlayerDeath(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.PlayerDeath : null, sfx.SfxGroup, position, 0.3f, CombatPitchJitter, 1f);
    }

    public static void PlayDuendeDeath(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.DuendeDeath : null, sfx.SfxGroup, position, 0.75f, CombatPitchJitter, 0.95f);
    }

    public static void PlayDuendeHurt(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.DuendeHurt : null, sfx.SfxGroup, position, 0.55f, CombatPitchJitter, 0.9f);
    }

    public static void PlayDuendeWhoosh(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.DuendeWhoosh : null, sfx.SfxGroup, position, 0.6f, CombatPitchJitter, 0.85f);
    }

    public static void PlayBossAggro(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.BossAggro : null, sfx.SfxGroup, position, 0.45f, CombatPitchJitter, 1f, 1f, 0f, BossVoiceReverb, cavern: true);
    }

    public static void PlayBossWhoosh(Vector3 position)
    {
        var sfx = Ensure();
        var pitch = Mathf.Pow(2f, BossWhooshSemitones / 12f);
        var clip = sfx._library != null && sfx._library.BossWhoosh != null
            ? sfx._library.BossWhoosh
            : sfx._library != null ? sfx._library.SwordWhoosh : null;
        sfx.Play(clip, sfx.SfxGroup, position, 0.55f, CombatPitchJitter, 1f, pitch, BossWhooshBass);
    }

    public static void PlayBossSlam(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.BossSlam : null, sfx.SfxGroup, position, 0.7f, CombatPitchJitter, 1f);
    }

    public static void PlayBossHurt(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.BossHurt : null, sfx.SfxGroup, position, 0.5f, CombatPitchJitter, 1f, 1f, 0f, BossVoiceReverb, cavern: true);
    }

    public static void PlayBossDeath(Vector3 position)
    {
        var sfx = Ensure();
        sfx.Play(sfx._library != null ? sfx._library.BossDeath : null, sfx.SfxGroup, position, 0.4f, CombatPitchJitter, 1f, 1f, 0f, BossVoiceReverb, cavern: true);
    }

    /// <summary>
    /// Trueno en el jugador: 2D con paneo, volumen, pitch, reverb y retraso según la distancia al impacto.
    /// </summary>
    public static void PlayThunder(Vector3 strikePosition)
    {
        var sfx = Ensure();
        sfx.StartCoroutine(sfx.PlayThunderDelayed(strikePosition));
    }

    IEnumerator PlayThunderDelayed(Vector3 strikePosition)
    {
        var listener = ResolveListener();
        var listenerPos = listener != null ? listener.position : strikePosition;
        var distance = Vector3.Distance(listenerPos, strikePosition);
        var delay = distance <= ThunderNearMeters
            ? 0f
            : Mathf.Min(distance / ThunderSpeedOfSound, ThunderMaxDelay);
        if (delay > 0.02f)
            yield return new WaitForSecondsRealtime(delay);

        var clip = _library != null ? _library.PickThunder(true) : null;
        if (clip == null)
            yield break;

        listener = ResolveListener();
        listenerPos = listener != null ? listener.position : Vector3.zero;
        var t = Mathf.InverseLerp(ThunderNearMeters, ThunderFarMeters, distance);
        var pan = listener != null ? PanFromListener(listener, strikePosition) : 0f;
        var volume = Mathf.Lerp(1f, ThunderFarVolume, t);
        var pitch = Mathf.Lerp(1f, ThunderFarPitch, t) + Random.Range(-CombatPitchJitter, CombatPitchJitter);
        var far = Mathf.InverseLerp(ThunderFarReverbStart, 1f, t);
        var reverb = Mathf.Max(far, HurtMusic.LiveHurtIntensity);
        var emitter = _pool.Get();
        emitter.PlayThunder(clip, SfxGroup, listenerPos, pan, pitch, volume, reverb, ThunderPriority);
    }

    static Transform ResolveListener()
    {
        var camera = Camera.main;
        if (camera != null)
            return camera.transform;
        var player = FindFirstObjectByType<PlayerMotor>();
        return player != null ? player.transform : null;
    }

    static float PanFromListener(Transform listener, Vector3 strikePosition)
    {
        var local = listener.InverseTransformPoint(strikePosition);
        var pan = local.x / (Mathf.Abs(local.x) + Mathf.Abs(local.z) + 0.01f);
        return Mathf.Clamp(pan, -ThunderMaxPan, ThunderMaxPan);
    }

    AudioMixerGroup SfxGroup => _library != null ? _library.SfxGroup : null;
    AudioMixerGroup UiGroup => _library != null ? _library.UiGroup : null;

    void Play(AudioClip clip, AudioMixerGroup group, Vector3 position, float spatialBlend, float pitchJitter, float volume, float basePitch = 1f, float bass = 0f, float reverbOverride = -1f, bool cavern = false)
    {
        if (clip == null)
            return;

        var reverb = reverbOverride >= 0f
            ? reverbOverride
            : group == UiGroup ? 0f : Mathf.Max(CombatReverbFloor, HurtMusic.LiveHurtIntensity);
        var emitter = _pool.Get();
        emitter.Play(clip, group, position, spatialBlend, pitchJitter, volume, basePitch, bass, reverb, cavern);
    }
}
