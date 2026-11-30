using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Un AudioSource del pool. CombatSfx lo recicla al terminar el clip.
/// </summary>
[DisallowMultipleComponent]
public sealed class SfxEmitter : MonoBehaviour
{
    const float RecycleSlack = 0.25f;
    const float RecycleFallback = 0.05f;

    public AudioSource Source { get; private set; }
    public int PlayId { get; private set; }
    public bool Live { get; internal set; }

    CombatSfx _owner;
    AudioReverbFilter _reverb;
    AudioLowPassFilter _lowPass;
    float _startedAt;
    float _clipLength;
    bool _heardPlay;

    void Awake()
    {
        Source = GetComponent<AudioSource>();
        if (Source == null)
            Source = gameObject.AddComponent<AudioSource>();
        Source.playOnAwake = false;
        Source.loop = false;
        Source.dopplerLevel = 0f;
        _reverb = GetComponent<AudioReverbFilter>();
        if (_reverb == null)
            _reverb = gameObject.AddComponent<AudioReverbFilter>();
        _reverb.reverbPreset = AudioReverbPreset.Off;
        _lowPass = GetComponent<AudioLowPassFilter>();
        if (_lowPass == null)
            _lowPass = gameObject.AddComponent<AudioLowPassFilter>();
        _lowPass.enabled = false;
    }

    public void Bind(CombatSfx owner)
    {
        _owner = owner;
    }

    public void Play(AudioClip clip, AudioMixerGroup group, Vector3 position, float spatialBlend, float pitchJitter, float volume, float basePitch = 1f, float bass = 0f, float reverb = 0f)
    {
        Live = true;
        PlayId++;
        ResetFx();
        transform.position = position;
        Source.clip = clip;
        Source.outputAudioMixerGroup = group;
        Source.spatialBlend = spatialBlend;
        Source.rolloffMode = AudioRolloffMode.Logarithmic;
        Source.minDistance = 2f;
        Source.maxDistance = 50f;
        Source.priority = spatialBlend > 0.5f ? 160 : 80;
        Source.volume = volume;
        Source.pitch = basePitch + Random.Range(-pitchJitter, pitchJitter);
        ApplyBass(bass);
        ApplyReverb(reverb);
        BeginPlay(clip);
    }

    /// <summary>
    /// Trueno 2D en el listener: paneo, pitch y reverb ya resueltos. Sin rolloff 3D.
    /// </summary>
    public void PlayThunder(AudioClip clip, AudioMixerGroup group, Vector3 listenerPosition, float pan, float pitch, float volume, float reverbAmount, int priority = 32)
    {
        Live = true;
        PlayId++;
        ResetFx();
        transform.position = listenerPosition;
        Source.clip = clip;
        Source.outputAudioMixerGroup = group;
        Source.spatialBlend = 0f;
        Source.panStereo = pan;
        Source.priority = priority;
        Source.volume = volume;
        Source.pitch = pitch;
        ApplyReverb(reverbAmount);
        BeginPlay(clip);
    }

    public void ResetFx()
    {
        if (Source != null)
            Source.panStereo = 0f;
        if (_reverb != null)
            _reverb.reverbPreset = AudioReverbPreset.Off;
        if (_lowPass != null)
            _lowPass.enabled = false;
    }

    void ApplyBass(float amount)
    {
        if (_lowPass == null)
            return;
        if (amount <= 0.001f)
        {
            _lowPass.enabled = false;
            return;
        }

        _lowPass.enabled = true;
        _lowPass.cutoffFrequency = Mathf.Lerp(5000f, 280f, amount);
        _lowPass.lowpassResonanceQ = Mathf.Lerp(1f, 3.4f, amount);
    }

    void BeginPlay(AudioClip clip)
    {
        _clipLength = clip != null ? clip.length : 0f;
        _heardPlay = false;
        _startedAt = Time.unscaledTime;
        Source.Play();
        if (Source.isPlaying)
            _heardPlay = true;
    }

    void ApplyReverb(float amount)
    {
        if (_reverb == null)
            return;
        if (amount <= 0.001f)
        {
            _reverb.reverbPreset = AudioReverbPreset.Off;
            return;
        }

        _reverb.reverbPreset = AudioReverbPreset.User;
        _reverb.dryLevel = 0f;
        _reverb.room = Mathf.Lerp(-10000f, -250f, amount);
        _reverb.roomHF = Mathf.Lerp(-10000f, -600f, amount);
        _reverb.reverbLevel = Mathf.Lerp(-10000f, -50f, amount);
        _reverb.reverbDelay = Mathf.Lerp(0.03f, 0.08f, amount);
        _reverb.decayTime = Mathf.Lerp(0.8f, 2.4f, amount);
        _reverb.hfReference = 3500f;
    }

    void Update()
    {
        if (!Live)
            return;
        if (Source.isPlaying)
        {
            _heardPlay = true;
            return;
        }

        var elapsed = Time.unscaledTime - _startedAt;
        if (!_heardPlay)
        {
            var wait = _clipLength > 0f ? _clipLength + RecycleSlack : RecycleFallback;
            if (elapsed <= wait)
                return;
        }

        _owner?.Return(this);
    }
}
