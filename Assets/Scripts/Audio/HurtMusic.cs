using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Loop de combate al armar chase del jefe. Pitch oscila 1 semitono / 2 s y reverb según HP baja.
/// </summary>
[DefaultExecutionOrder(-700)]
public sealed class HurtMusic : MonoBehaviour
{
    public const string MusicAssetPath = "Assets/Audio/combat/The Argent Conclave.mp3";
    const float MaxSemitones = 1f;
    const float OscillationSeconds = 2f;
    const float FadeSeconds = 0.8f;
    const float ReverbFloor = 0.3f;

    static HurtMusic _instance;
    static AudioClip _pendingClip;
    static AudioMixerGroup _pendingGroup;
    static AudioMixer _pendingMixer;

    AudioSource _source;
    AudioReverbFilter _reverb;
    AudioMixer _mixer;
    Health _playerHealth;
    float _targetIntensity;
    float _currentIntensity;
    int _fadeFrame = -1;

    /// <summary>Intensidad de herida hacia la que se funde (0–1).</summary>
    public float TargetHurtIntensity => _targetIntensity;

    /// <summary>Intensidad de herida actual tras el fundido.</summary>
    public float CurrentHurtIntensity => _currentIntensity;

    /// <summary>Valor fundido 0–1 para SFX, sin crear instancias.</summary>
    public static float LiveHurtIntensity => _instance != null ? _instance._currentIntensity : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        Ensure();
    }

    public static HurtMusic Ensure()
    {
        if (_instance != null)
            return _instance;
        var go = new GameObject("HurtMusic");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<HurtMusic>();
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
        var library = SfxLibrary.LoadDefault();
        _mixer = library != null ? library.Mixer : null;
        if (_mixer != null)
            _mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;

        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = true;
        _source.spatialBlend = 0f;
        _source.priority = 0;
        _source.pitch = 1f;
        _reverb = gameObject.AddComponent<AudioReverbFilter>();
        _reverb.reverbPreset = AudioReverbPreset.Off;
        if (_pendingClip != null)
            _source.clip = _pendingClip;
        else if (library != null)
            _source.clip = library.CombatMusic;
        if (_source.clip != null && _source.clip.loadState != AudioDataLoadState.Loaded)
            _source.clip.LoadAudioData();
        if (_pendingGroup != null)
            _source.outputAudioMixerGroup = _pendingGroup;
        else if (library != null)
            _source.outputAudioMixerGroup = library.MusicGroup;
        if (_pendingMixer != null)
            _mixer = _pendingMixer;

        BossMotor.ChaseArmedChanged += OnChaseArmed;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDestroy()
    {
        BossMotor.ChaseArmedChanged -= OnChaseArmed;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindPlayer();
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnbindPlayer();
        BindPlayer();
        SyncCombatToScene();
        ApplyHurt();
    }

    void UnbindPlayer()
    {
        if (_playerHealth != null)
            _playerHealth.Changed -= ApplyHurt;
        _playerHealth = null;
    }

    void Start()
    {
        BindPlayer();
        SyncCombatToScene();
        ApplyHurt();
    }

    void BindPlayer()
    {
        HurtPresentation.EnsureFor(_playerHealth);
        if (_playerHealth != null)
            return;
        var player = FindFirstObjectByType<PlayerMotor>();
        if (player == null)
            return;
        _playerHealth = player.GetComponent<Health>();
        if (_playerHealth != null)
            _playerHealth.Changed += ApplyHurt;
        HurtPresentation.EnsureFor(_playerHealth);
    }

    void Update()
    {
        TickFade();
    }

    /// <summary>
    /// Avanza el fundido una vez por frame. La viñeta también lo llama por si este objeto no recibe Update.
    /// </summary>
    public static void TickFade()
    {
        if (_instance != null)
            _instance.TickFadeInstance();
    }

    void TickFadeInstance()
    {
        if (_fadeFrame == Time.frameCount)
            return;
        _fadeFrame = Time.frameCount;

        StepHurtFade(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza el fundido con un dt explícito (el Update usa unscaledDeltaTime).</summary>
    public void StepHurtFade(float dt)
    {
        if (_playerHealth == null)
            ApplyHurt();

        if (!Mathf.Approximately(_currentIntensity, _targetIntensity))
        {
            _currentIntensity = Mathf.MoveTowards(
                _currentIntensity,
                _targetIntensity,
                Mathf.Max(0f, dt) / FadeSeconds);
        }

        ApplyCurrent();
    }

    void OnChaseArmed()
    {
        PlayCombat();
    }

    public void PlayCombat()
    {
        if (_source == null || _source.isPlaying)
            return;
        if (_source.clip == null)
            return;
        _source.Play();
        ApplyHurt();
    }

    public void StopCombat()
    {
        if (_source != null)
            _source.Stop();
    }

    /// <summary>Vuelve a sonar el combate si el jefe ya está en chase.</summary>
    public static void ResumeAfterRematch()
    {
        var music = Ensure();
        music.BindPlayer();
        music.SyncCombatToScene();
    }

    /// <summary>Corta el loop de combate si sigue sonando (menú, replay, escena sin chase).</summary>
    public static void StopIfPlaying()
    {
        if (_instance != null)
            _instance.StopCombat();
    }

    void SyncCombatToScene()
    {
        var motor = FindFirstObjectByType<BossMotor>();
        if (motor != null && motor.ChaseArmed)
            PlayCombat();
        else
            StopCombat();
    }

    public void ApplyHurt()
    {
        BindPlayer();
        _targetIntensity = HurtIntensity(_playerHealth);
    }

    void ApplyCurrent()
    {
        if (_source != null)
        {
            var wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / OscillationSeconds));
            var semitones = -MaxSemitones * _currentIntensity * wave;
            _source.pitch = Mathf.Pow(2f, semitones / 12f);
        }
        ApplyReverb(_currentIntensity);
        HurtPresentation.SetIntensity(_currentIntensity);
    }

    void ApplyReverb(float intensity)
    {
        if (_reverb == null)
            return;

        var amount = Mathf.Max(ReverbFloor, intensity);
        _reverb.reverbPreset = AudioReverbPreset.User;
        _reverb.dryLevel = 0f;
        _reverb.room = Mathf.Lerp(-10000f, -250f, amount);
        _reverb.roomHF = Mathf.Lerp(-10000f, -600f, amount);
        _reverb.reverbLevel = Mathf.Lerp(-10000f, -50f, amount);
        _reverb.reverbDelay = Mathf.Lerp(0.03f, 0.08f, amount);
        _reverb.decayTime = Mathf.Lerp(1.1f, 2.6f, amount);
        _reverb.hfReference = 3500f;
    }

    public static float HurtIntensity(Health health)
    {
        if (health == null)
            return 0f;
        var n = health.Normalized;
        if (n > 0.5f)
            return 0f;
        if (n <= 0.1f)
            return 1f;
        return Mathf.InverseLerp(0.5f, 0.1f, n);
    }

    public static void AssignClip(AudioClip clip, AudioMixerGroup musicGroup, AudioMixer mixer)
    {
        _pendingClip = clip;
        _pendingGroup = musicGroup;
        _pendingMixer = mixer;
        if (_instance == null || _instance._source == null)
            return;
        _instance._source.clip = clip;
        if (musicGroup != null)
            _instance._source.outputAudioMixerGroup = musicGroup;
        if (mixer != null)
            _instance._mixer = mixer;
        if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();
    }
}
