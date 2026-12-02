using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Clips del núcleo de combate y UI. Instancia: <c>Assets/Resources/SfxLibrary.asset</c>.
/// </summary>
[CreateAssetMenu(fileName = "SfxLibrary", menuName = "Audio/SFX Library")]
public sealed class SfxLibrary : ScriptableObject
{
    public const string DefaultAssetPath = "Assets/Resources/SfxLibrary.asset";
    public const string ResourcesName = "SfxLibrary";

    static SfxLibrary _cached;

    [Header("Mixer")]
    [SerializeField] AudioMixer mixer;
    [SerializeField] AudioMixerGroup sfxGroup;
    [SerializeField] AudioMixerGroup thunderGroup;
    [SerializeField] AudioMixerGroup uiGroup;
    [SerializeField] AudioMixerGroup musicGroup;

    [Header("Player")]
    [SerializeField] AudioClip swordWhoosh;
    [SerializeField] AudioClip swordWall;
    [SerializeField] AudioClip swordFlesh;
    [SerializeField] AudioClip playerHurt;
    [SerializeField] AudioClip dodge;
    [SerializeField] AudioClip healUse;
    [SerializeField] AudioClip healPickup;
    [SerializeField] AudioClip playerDeath;

    [Header("Ambient")]
    [SerializeField] AudioClip thunderNear01;
    [SerializeField] AudioClip thunderNear02;
    [SerializeField] AudioClip thunderFar01;
    [SerializeField] AudioClip thunderFar02;

    [Header("Enemies")]
    [SerializeField] AudioClip duendeDeath;
    [SerializeField] AudioClip duendeHurt;
    [SerializeField] AudioClip duendeWhoosh;
    [SerializeField] AudioClip bossAggro;
    [SerializeField] AudioClip bossWhoosh;
    [SerializeField] AudioClip bossSlam;
    [SerializeField] AudioClip bossHurt;
    [SerializeField] AudioClip bossDeath;

    [Header("UI")]
    [SerializeField] AudioClip uiHover;
    [SerializeField] AudioClip uiClick;
    [SerializeField] AudioClip lockOn;

    [Header("Music")]
    [SerializeField] AudioClip combatMusic;

    public AudioMixer Mixer => mixer;
    public AudioMixerGroup SfxGroup => sfxGroup;
    public AudioMixerGroup ThunderGroup => thunderGroup != null ? thunderGroup : sfxGroup;
    public AudioMixerGroup UiGroup => uiGroup;
    public AudioMixerGroup MusicGroup => musicGroup;

    public AudioClip SwordWhoosh => swordWhoosh;
    public AudioClip SwordWall => swordWall;
    public AudioClip SwordFlesh => swordFlesh;
    public AudioClip PlayerHurt => playerHurt;
    public AudioClip Dodge => dodge;
    public AudioClip HealUse => healUse;
    public AudioClip HealPickup => healPickup;
    public AudioClip PlayerDeath => playerDeath;
    public AudioClip DuendeDeath => duendeDeath;
    public AudioClip DuendeHurt => duendeHurt;
    public AudioClip DuendeWhoosh => duendeWhoosh;
    public AudioClip BossAggro => bossAggro;
    public AudioClip BossWhoosh => bossWhoosh;
    public AudioClip BossSlam => bossSlam;
    public AudioClip BossHurt => bossHurt;
    public AudioClip BossDeath => bossDeath;
    public AudioClip UiHover => uiHover;
    public AudioClip UiClick => uiClick;
    public AudioClip LockOn => lockOn;
    public AudioClip CombatMusic => combatMusic;

    /// <summary>
    /// Trueno cercano o lejano al azar.
    /// </summary>
    public AudioClip PickThunder(bool near)
    {
        if (near)
            return Random.value < 0.5f ? thunderNear01 : thunderNear02;
        return Random.value < 0.5f ? thunderFar01 : thunderFar02;
    }

    /// <summary>
    /// DecompressOnLoad de los clips de trueno para que el primer Play no llegue con el buffer vacío.
    /// </summary>
    public void PreloadThunder()
    {
        LoadClip(thunderNear01);
        LoadClip(thunderNear02);
        LoadClip(thunderFar01);
        LoadClip(thunderFar02);
    }

    /// <summary>
    /// Decodifica el loop de combate antes del primer <see cref="HurtMusic.PlayCombat"/>.
    /// </summary>
    public void PreloadCombatMusic()
    {
        LoadClip(combatMusic);
    }

    static void LoadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();
    }

    public static SfxLibrary LoadDefault()
    {
        if (_cached != null)
            return _cached;

        _cached = Resources.Load<SfxLibrary>(ResourcesName);
        if (_cached != null)
            return _cached;

        var loaded = Resources.FindObjectsOfTypeAll<SfxLibrary>();
        for (var i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null)
            {
                _cached = loaded[i];
                return _cached;
            }
        }

        return null;
    }

    public static void Register(SfxLibrary library)
    {
        _cached = library;
    }
}
