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

    public void Play(AudioClip clip, AudioMixerGroup group, Vector3 position, float spatialBlend, float pitchJitter, float volume, float basePitch = 1f, float bass = 0f, float reverb = 0f, bool cavern = false)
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
        if (cavern)
            ApplyOpenAirReverb(reverb);
        else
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
        ApplyOpenAirReverb(reverbAmount);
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
        _reverb.room = Mathf.Lerp(-10000f, -1200f, amount);
        _reverb.roomHF = Mathf.Lerp(-10000f, -1800f, amount);
        _reverb.reverbLevel = Mathf.Lerp(-10000f, -900f, amount);
        _reverb.reverbDelay = Mathf.Lerp(0.02f, 0.04f, amount);
        _reverb.decayTime = Mathf.Lerp(0.4f, 0.9f, amount);
        _reverb.reflectionsLevel = Mathf.Lerp(-10000f, -2500f, amount);
        _reverb.hfReference = 4000f;
    }

    /// <summary>
    /// Eco de valle abierto: cola larga, pocas reflexiones cercanas. No suena a habitación.
    /// </summary>
    void ApplyOpenAirReverb(float amount)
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
        _reverb.room = Mathf.Lerp(-10000f, -200f, amount);
        _reverb.roomHF = Mathf.Lerp(-10000f, -2800f, amount);
        _reverb.reverbLevel = Mathf.Lerp(-10000f, -150f, amount);
        _reverb.reverbDelay = Mathf.Lerp(0.06f, 0.14f, amount);
        _reverb.decayTime = Mathf.Lerp(2.4f, 5f, amount);
        _reverb.reflectionsLevel = Mathf.Lerp(-10000f, -4500f, amount);
        _reverb.reflectionsDelay = Mathf.Lerp(0.05f, 0.12f, amount);
        _reverb.diffusion = Mathf.Lerp(40f, 70f, amount);
        _reverb.density = Mathf.Lerp(15f, 35f, amount);
        _reverb.hfReference = 2200f;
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
