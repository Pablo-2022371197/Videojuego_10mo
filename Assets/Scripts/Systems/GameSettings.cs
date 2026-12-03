using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Preset de calidad gráfica del menú. Personalizado no se elige: aparece al tocar avanzadas.
/// </summary>
public enum GraphicsQualityPreset
{
    /// <summary>Mínimos del menú: escala 60 %. Sombras y far clip no bajan.</summary>
    Low = 0,

    /// <summary>Defaults actuales del proyecto (PC_RPAsset + PlayerCamera).</summary>
    Normal = 1,

    /// <summary>El usuario cambió una palanca avanzada.</summary>
    Custom = 2,
}

/// <summary>
/// Estado de gráficos que se persiste y se aplica al URP y a las cámaras.
/// </summary>
public struct GraphicsSettingsState
{
    /// <summary>Preset mostrado en el dropdown.</summary>
    public GraphicsQualityPreset Preset;

    /// <summary>Escala de render URP (0.6–1).</summary>
    public float RenderScale;

    /// <summary>Distancia de sombras bloqueada a 50 m delante de la cámara.</summary>
    public float ShadowDistance;

    /// <summary>Cascadas de sombra (1–4). No está en el menú; va con el último Normal/Baja.</summary>
    public int ShadowCascadeCount;

    /// <summary>Soft shadows del URP. No está en el menú.</summary>
    public bool SoftShadows;

    /// <summary>0 = Off, 1 = FXAA, 2 = SMAA.</summary>
    public int AntiAliasing;

    /// <summary>Far clip bloqueado al mapa completo. No es configurable.</summary>
    public float FarClip;

    /// <summary>Sombras de luces adicionales.</summary>
    public bool AdditionalLightShadows;

    /// <summary>SSAO con intensidad &gt; 0. La feature del renderer se deja activa.</summary>
    public bool Ssao;

    /// <summary>Resolución del mapa de sombras de la luz principal (1024, 4096 u 8192).</summary>
    public int MainLightShadowmapResolution;
}

/// <summary>
/// Resolución, pantalla completa, volúmenes, gráficos, overlay de hitboxes, velocidad de debug y overrides de teclas. Persistidos en PlayerPrefs.
/// </summary>
public static class GameSettings
{
    const string WidthKey = "settings.display.width";
    const string HeightKey = "settings.display.height";
    const string FullscreenKey = "settings.display.fullscreen";
    const string BindingsKey = "settings.input.bindings";
    const string HitboxDebugKey = "settings.debug.hitboxes";
    const string TimeScaleKey = "settings.debug.timescale";
    const string GraphicsPresetKey = "settings.graphics.preset";
    const string GraphicsRenderScaleKey = "settings.graphics.renderScale";
    const string GraphicsShadowDistanceKey = "settings.graphics.shadowDistance";
    const string GraphicsCascadeKey = "settings.graphics.shadowCascadeCount";
    const string GraphicsSoftShadowsKey = "settings.graphics.softShadows";
    const string GraphicsAntiAliasingKey = "settings.graphics.antiAliasing";
    const string GraphicsFarClipKey = "settings.graphics.farClip";
    const string GraphicsExtraShadowsKey = "settings.graphics.additionalLightShadows";
    const string GraphicsSsaoKey = "settings.graphics.ssao";
    const string GraphicsMainLightShadowResKey = "settings.graphics.mainLightShadowResolution";
    const string GraphicsBudgetKey = "settings.graphics.frameBudget";
    const int GraphicsBudgetVersion = 6;
    const float NormalRenderScale = 1f;
    const string MasterVolumeKey = "settings.audio.master";
    const string MusicVolumeKey = "settings.audio.music";
    const string SfxVolumeKey = "settings.audio.sfx";

    /// <summary>Parámetro expuesto del grupo Master.</summary>
    public const string MixerMasterParam = "MasterVol";

    /// <summary>Parámetro expuesto del grupo Music.</summary>
    public const string MixerMusicParam = "MusicVol";

    /// <summary>Parámetro expuesto del grupo SFX.</summary>
    public const string MixerSfxParam = "SFXVol";

    /// <summary>Parámetro expuesto del grupo UI. Sigue el slider de sonidos.</summary>
    public const string MixerUiParam = "UIVol";

    const float MixerSilenceDb = -80f;

    /// <summary>Escala de render de Baja / mínimo del slider.</summary>
    public const float GraphicsMinRenderScale = 0.6f;

    /// <summary>Escala de render de Normal / máximo del slider.</summary>
    public const float GraphicsMaxRenderScale = 1f;

    /// <summary>Sombras dinámicas solo en lo visible, 50 m al frente. No hay slider ni preset que lo cambie.</summary>
    public const float GraphicsLockedShadowDistance = 50f;

    /// <summary>Alias histórico; la distancia de sombras ya no es un rango.</summary>
    public const float GraphicsMinShadowDistance = GraphicsLockedShadowDistance;

    /// <summary>Alias histórico; la distancia de sombras ya no es un rango.</summary>
    public const float GraphicsMaxShadowDistance = GraphicsLockedShadowDistance;

    /// <summary>Alias histórico; Normal usa la distancia bloqueada.</summary>
    public const float GraphicsNormalShadowDistance = GraphicsLockedShadowDistance;

    /// <summary>Mapa de sombras de la luz principal en preset Normal (2 cascadas).</summary>
    public const int GraphicsNormalMainLightShadowResolution = 4096;

    /// <summary>Mapa de sombras en preset Baja (1 cascada).</summary>
    public const int GraphicsLowMainLightShadowResolution = 1024;

    /// <summary>Tier máximo del menú avanzado de calidad de sombras.</summary>
    public const int GraphicsMaxMainLightShadowResolution = 8192;

    /// <summary>Opciones del desplegable de sombras del sol, en orden Baja → Máxima.</summary>
    public static readonly int[] MainLightShadowResolutionTiers = { 1024, 4096, 8192 };

    /// <summary>
    /// Far clip del combate: rayos BK (~2,3 km) y cielo. Lejano suavizado con niebla.
    /// </summary>
    public const float GraphicsLockedFarClip = 3600f;

    /// <summary>Alias histórico; el far clip ya no es un rango.</summary>
    public const float GraphicsMinFarClip = GraphicsLockedFarClip;

    /// <summary>Alias histórico; el far clip ya no es un rango.</summary>
    public const float GraphicsMaxFarClip = GraphicsLockedFarClip;

    const float MinDebugTimeScale = 0.25f;
    const float MaxDebugTimeScale = 1f;
    const float DebugTimeScaleStep = 0.25f;

    /// <summary>Ancho guardado, o el actual si aún no hay prefs.</summary>
    public static int SavedWidth => PlayerPrefs.GetInt(WidthKey, Screen.width);

    /// <summary>Alto guardado, o el actual si aún no hay prefs.</summary>
    public static int SavedHeight => PlayerPrefs.GetInt(HeightKey, Screen.height);

    /// <summary>True si se pidió pantalla completa.</summary>
    public static bool SavedFullscreen => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;

    /// <summary>True si hay una resolución guardada por el menú.</summary>
    public static bool HasSavedDisplay => PlayerPrefs.HasKey(WidthKey) && PlayerPrefs.HasKey(HeightKey);

    /// <summary>Volumen lineal 0–1 del bus Master.</summary>
    public static float MasterVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));

    /// <summary>Volumen lineal 0–1 de música.</summary>
    public static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));

    /// <summary>Volumen lineal 0–1 de SFX y UI.</summary>
    public static float SfxVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));

    /// <summary>Se dispara tras guardar y pedir un cambio de resolución (el Editor engancha el Game view).</summary>
    public static event Action<int, int, bool> DisplayApplied;

    /// <summary>True si el overlay de hitboxes está encendido.</summary>
    public static bool HitboxDebugEnabled { get; private set; }

    /// <summary>Velocidad de juego de debug (0.25–1). No se aplica mientras el menú está abierto.</summary>
    public static float DebugTimeScale { get; private set; } = MaxDebugTimeScale;

    /// <summary>Se dispara al cambiar <see cref="HitboxDebugEnabled"/>.</summary>
    public static event Action<bool> HitboxDebugChanged;

    static bool _sceneGraphicsHooked;

    /// <summary>
    /// Restaura bindings, overlay de debug, velocidad, resolución y gráficos al entrar en Play.
    /// </summary>
    public static void ApplyOnStartup()
    {
        LoadBindingOverrides();
        HitboxDebugEnabled = PlayerPrefs.GetInt(HitboxDebugKey, 0) != 0;
        DebugTimeScale = SnapDebugTimeScale(PlayerPrefs.GetFloat(TimeScaleKey, MaxDebugTimeScale));
        ApplyGameplayTimeScale();
        if (HasSavedDisplay)
            ApplyDisplay(SavedWidth, SavedHeight, SavedFullscreen);

        ApplyAudio();
        ApplyFramePace();
        MigrateFrameBudget();
        ApplyGraphics();
        if (!_sceneGraphicsHooked)
        {
            _sceneGraphicsHooked = true;
            SceneManager.sceneLoaded += (_, __) => ApplyGraphics();
        }
    }

    /// <summary>
    /// Enciende o apaga el overlay de hitboxes y lo guarda.
    /// </summary>
    public static void SetHitboxDebugEnabled(bool enabled)
    {
        if (HitboxDebugEnabled == enabled)
            return;

        HitboxDebugEnabled = enabled;
        PlayerPrefs.SetInt(HitboxDebugKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
        HitboxDebugChanged?.Invoke(enabled);
    }

    /// <summary>
    /// Fija la velocidad de debug (pasos de 0.25) y la aplica si el juego no está pausado.
    /// </summary>
    public static void SetDebugTimeScale(float scale)
    {
        scale = SnapDebugTimeScale(scale);
        if (Mathf.Approximately(DebugTimeScale, scale))
            return;

        DebugTimeScale = scale;
        PlayerPrefs.SetFloat(TimeScaleKey, scale);
        PlayerPrefs.Save();
        ApplyGameplayTimeScale();
    }

    /// <summary>
    /// Pone <see cref="Time.timeScale"/> a la velocidad de debug, salvo si el menú de pausa está abierto.
    /// </summary>
    public static void ApplyGameplayTimeScale()
    {
        if (GamePause.IsPaused)
            return;

        Time.timeScale = DebugTimeScale;
    }

    /// <summary>
    /// Ajusta al paso 0.25 y al rango 0.25–1.
    /// </summary>
    public static float SnapDebugTimeScale(float scale)
    {
        var stepped = Mathf.Round(scale / DebugTimeScaleStep) * DebugTimeScaleStep;
        return Mathf.Clamp(stepped, MinDebugTimeScale, MaxDebugTimeScale);
    }

    /// <summary>
    /// Resoluciones únicas (ancho×alto), de menor a mayor.
    /// </summary>
    public static Vector2Int[] GetUniqueResolutions()
    {
        var source = Screen.resolutions;
        var seen = new HashSet<int>();
        var list = new List<Vector2Int>();

        if (source != null)
        {
            for (var i = 0; i < source.Length; i++)
            {
                var width = source[i].width;
                var height = source[i].height;
                if (width < 640 || height < 480)
                    continue;

                var key = (width << 16) ^ height;
                if (!seen.Add(key))
                    continue;

                list.Add(new Vector2Int(width, height));
            }
        }

        var current = new Vector2Int(Screen.width, Screen.height);
        var currentKey = (current.x << 16) ^ current.y;
        if (seen.Add(currentKey) && current.x > 0 && current.y > 0)
            list.Add(current);

        list.Sort((a, b) =>
        {
            var widthCompare = a.x.CompareTo(b.x);
            return widthCompare != 0 ? widthCompare : a.y.CompareTo(b.y);
        });
        return list.ToArray();
    }

    /// <summary>
    /// Cambia el modo de pantalla y lo guarda.
    /// En el navegador el canvas lo manda la página: solo pantalla completa, sin forzar resolución.
    /// </summary>
    public static void ApplyDisplay(int width, int height, bool fullscreen)
    {
        width = Mathf.Max(640, width);
        height = Mathf.Max(480, height);
#if UNITY_WEBGL && !UNITY_EDITOR
        Screen.fullScreen = fullscreen;
        SaveDisplay(width, height, fullscreen);
        DisplayApplied?.Invoke(width, height, fullscreen);
        return;
#else
        var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.SetResolution(width, height, mode);
        SaveDisplay(width, height, fullscreen);
        DisplayApplied?.Invoke(width, height, fullscreen);
#endif
    }

    /// <summary>
    /// Volumen general (Master) 0–1. 0 silencia todo el mixer.
    /// </summary>
    public static void SetMasterVolume(float linear)
    {
        SetVolume(MasterVolumeKey, MixerMasterParam, linear);
    }

    /// <summary>
    /// Volumen de música 0–1.
    /// </summary>
    public static void SetMusicVolume(float linear)
    {
        SetVolume(MusicVolumeKey, MixerMusicParam, linear);
    }

    /// <summary>
    /// Volumen de sonidos (SFX + UI) 0–1.
    /// </summary>
    public static void SetSfxVolume(float linear)
    {
        linear = Mathf.Clamp01(linear);
        PlayerPrefs.SetFloat(SfxVolumeKey, linear);
        PlayerPrefs.Save();
        ApplyMixerParam(MixerSfxParam, linear);
        ApplyMixerParam(MixerUiParam, linear);
    }

    /// <summary>
    /// Escribe los volúmenes guardados en el mixer.
    /// </summary>
    public static void ApplyAudio()
    {
        ApplyMixerParam(MixerMasterParam, MasterVolume);
        ApplyMixerParam(MixerMusicParam, MusicVolume);
        ApplyMixerParam(MixerSfxParam, SfxVolume);
        ApplyMixerParam(MixerUiParam, SfxVolume);
    }

    static void SetVolume(string key, string param, float linear)
    {
        linear = Mathf.Clamp01(linear);
        PlayerPrefs.SetFloat(key, linear);
        PlayerPrefs.Save();
        ApplyMixerParam(param, linear);
    }

    static void ApplyMixerParam(string param, float linear)
    {
        var mixer = ResolveMixer();
        if (mixer == null)
            return;

        mixer.SetFloat(param, LinearToDecibels(linear));
    }

    static AudioMixer ResolveMixer()
    {
        var library = SfxLibrary.LoadDefault();
        return library != null ? library.Mixer : null;
    }

    /// <summary>
    /// 0 → -80 dB, 1 → 0 dB.
    /// </summary>
    public static float LinearToDecibels(float linear)
    {
        if (linear <= 0.0001f)
            return MixerSilenceDb;
        return Mathf.Log10(linear) * 20f;
    }

    /// <summary>
    /// Escribe ancho, alto y fullscreen en PlayerPrefs.
    /// </summary>
    public static void SaveDisplay(int width, int height, bool fullscreen)
    {
        PlayerPrefs.SetInt(WidthKey, width);
        PlayerPrefs.SetInt(HeightKey, height);
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Guarda los overrides del asset project-wide.
    /// </summary>
    public static void SaveBindingOverrides()
    {
        var asset = InputSystem.actions;
        if (asset == null)
            return;

        PlayerPrefs.SetString(BindingsKey, asset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Restaura overrides guardados. No hace nada si no hay JSON.
    /// </summary>
    public static void LoadBindingOverrides()
    {
        var asset = InputSystem.actions;
        if (asset == null || !PlayerPrefs.HasKey(BindingsKey))
            return;

        var json = PlayerPrefs.GetString(BindingsKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            return;

        try
        {
            asset.LoadBindingOverridesFromJson(json);
        }
        catch (Exception)
        {
            PlayerPrefs.DeleteKey(BindingsKey);
        }
    }

    /// <summary>
    /// Quita todos los overrides y borra la preferencia.
    /// </summary>
    public static void ResetBindingOverrides()
    {
        var asset = InputSystem.actions;
        asset?.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(BindingsKey);
        PlayerPrefs.Save();
    }

    /// <summary>Tope de 60 fps en PC. En WebGL Unity no lee el refresh: se deja -1.</summary>
    public static void ApplyFramePace()
    {
        QualitySettings.vSyncCount = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        Application.targetFrameRate = -1;
#else
        Application.targetFrameRate = 60;
#endif
        QualitySettings.lodBias = 1f;
        QualitySettings.streamingMipmapsActive = false;
    }

    /// <summary>
    /// La primera vez pasa el preset guardado al presupuesto de 60 fps.
    /// Baja se queda como está. v2: Normal pasa a escala 100 %. v3: far clip 3600 m.
    /// v4: SSAO/SMAA en Normal, extra shadows off, 1 cascada + soft Low.
    /// v5: Normal con 2 cascadas y sombras duras (más nitidez, menos artefactos en personaje).
    /// v6: resolución del mapa de sombras del sol en PlayerPrefs (1024 / 4096 / 8192).
    /// </summary>
    static void MigrateFrameBudget()
    {
        var version = PlayerPrefs.GetInt(GraphicsBudgetKey, 0);
        if (version >= GraphicsBudgetVersion)
            return;

        if (version < 1)
        {
            var preset = PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
            if (preset != (int)GraphicsQualityPreset.Low)
            {
                PlayerPrefs.SetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
                PlayerPrefs.SetFloat(GraphicsRenderScaleKey, NormalRenderScale);
                PlayerPrefs.SetInt(GraphicsCascadeKey, 2);
                PlayerPrefs.SetInt(GraphicsSsaoKey, 0);
                PlayerPrefs.SetInt(GraphicsAntiAliasingKey, 1);
            }
        }

        if (version < 2
            && PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal)
                == (int)GraphicsQualityPreset.Normal)
        {
            PlayerPrefs.SetFloat(GraphicsRenderScaleKey, NormalRenderScale);
        }

        if (version < 3)
            PlayerPrefs.SetFloat(GraphicsFarClipKey, GraphicsLockedFarClip);

        if (version < 4)
        {
            PlayerPrefs.SetInt(GraphicsExtraShadowsKey, 0);
            var preset = (GraphicsQualityPreset)PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
            if (preset != GraphicsQualityPreset.Low)
            {
                PlayerPrefs.SetInt(GraphicsSsaoKey, 1);
                PlayerPrefs.SetInt(GraphicsAntiAliasingKey, 2);
                PlayerPrefs.SetInt(GraphicsCascadeKey, 1);
                PlayerPrefs.SetInt(GraphicsSoftShadowsKey, 1);
            }
            else
            {
                PlayerPrefs.SetInt(GraphicsSsaoKey, 0);
                PlayerPrefs.SetInt(GraphicsAntiAliasingKey, 0);
                PlayerPrefs.SetInt(GraphicsCascadeKey, 1);
                PlayerPrefs.SetInt(GraphicsSoftShadowsKey, 0);
            }
        }

        if (version < 5)
        {
            var preset = (GraphicsQualityPreset)PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
            if (preset != GraphicsQualityPreset.Low)
            {
                PlayerPrefs.SetInt(GraphicsCascadeKey, 2);
                PlayerPrefs.SetInt(GraphicsSoftShadowsKey, 0);
            }
        }

        if (version < 6 && !PlayerPrefs.HasKey(GraphicsMainLightShadowResKey))
        {
            var preset = (GraphicsQualityPreset)PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
            var cascades = PlayerPrefs.GetInt(GraphicsCascadeKey, preset == GraphicsQualityPreset.Low ? 1 : 2);
            var resolution = preset == GraphicsQualityPreset.Low || cascades < 2
                ? GraphicsLowMainLightShadowResolution
                : GraphicsNormalMainLightShadowResolution;
            PlayerPrefs.SetInt(GraphicsMainLightShadowResKey, resolution);
        }

        PlayerPrefs.SetInt(GraphicsBudgetKey, GraphicsBudgetVersion);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Lee gráficos de PlayerPrefs, o Normal si aún no hay claves.
    /// </summary>
    public static GraphicsSettingsState LoadGraphics()
    {
        var defaults = GetPresetState(GraphicsQualityPreset.Normal);
        var preset = (GraphicsQualityPreset)PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsQualityPreset.Normal);
        if (preset != GraphicsQualityPreset.Low
            && preset != GraphicsQualityPreset.Normal
            && preset != GraphicsQualityPreset.Custom)
            preset = GraphicsQualityPreset.Normal;

        return new GraphicsSettingsState
        {
            Preset = preset,
            RenderScale = Mathf.Clamp(
                PlayerPrefs.GetFloat(GraphicsRenderScaleKey, defaults.RenderScale),
                GraphicsMinRenderScale,
                GraphicsMaxRenderScale),
            ShadowDistance = GraphicsLockedShadowDistance,
            ShadowCascadeCount = Mathf.Clamp(PlayerPrefs.GetInt(GraphicsCascadeKey, defaults.ShadowCascadeCount), 1, 4),
            SoftShadows = PlayerPrefs.GetInt(GraphicsSoftShadowsKey, defaults.SoftShadows ? 1 : 0) != 0,
            AntiAliasing = Mathf.Clamp(PlayerPrefs.GetInt(GraphicsAntiAliasingKey, defaults.AntiAliasing), 0, 2),
            FarClip = GraphicsLockedFarClip,
            AdditionalLightShadows = PlayerPrefs.GetInt(GraphicsExtraShadowsKey, defaults.AdditionalLightShadows ? 1 : 0) != 0,
            Ssao = PlayerPrefs.GetInt(GraphicsSsaoKey, defaults.Ssao ? 1 : 0) != 0,
            MainLightShadowmapResolution = PlayerPrefs.GetInt(
                GraphicsMainLightShadowResKey,
                defaults.MainLightShadowmapResolution),
        };
    }

    /// <summary>
    /// Escribe el estado en PlayerPrefs.
    /// </summary>
    public static void SaveGraphics(GraphicsSettingsState state)
    {
        state = SanitizeGraphics(state);
        PlayerPrefs.SetInt(GraphicsPresetKey, (int)state.Preset);
        PlayerPrefs.SetFloat(GraphicsRenderScaleKey, state.RenderScale);
        PlayerPrefs.SetFloat(GraphicsShadowDistanceKey, state.ShadowDistance);
        PlayerPrefs.SetInt(GraphicsCascadeKey, state.ShadowCascadeCount);
        PlayerPrefs.SetInt(GraphicsSoftShadowsKey, state.SoftShadows ? 1 : 0);
        PlayerPrefs.SetInt(GraphicsAntiAliasingKey, state.AntiAliasing);
        PlayerPrefs.SetFloat(GraphicsFarClipKey, state.FarClip);
        PlayerPrefs.SetInt(GraphicsExtraShadowsKey, state.AdditionalLightShadows ? 1 : 0);
        PlayerPrefs.SetInt(GraphicsSsaoKey, state.Ssao ? 1 : 0);
        PlayerPrefs.SetInt(GraphicsMainLightShadowResKey, state.MainLightShadowmapResolution);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Guarda y aplica el estado al URP y a las cámaras.
    /// Cubre el mundo si SSAO cambia de encendido a apagado o al revés.
    /// </summary>
    public static void ApplyGraphics(GraphicsSettingsState state)
    {
        state = SanitizeGraphics(state);
        SaveGraphics(state);
        CoverSsaoIfToggled(state.Ssao);
        GraphicsQualityApplier.Apply(state);
    }

    /// <summary>
    /// Aplica el estado guardado (o Normal) al pipeline.
    /// Cubre el mundo al arrancar o cargar escena si SSAO queda on o se está apagando.
    /// </summary>
    public static void ApplyGraphics()
    {
        var state = LoadGraphics();
        CoverSsaoOnSceneApply(state.Ssao);
        GraphicsQualityApplier.Apply(state);
    }

    static void CoverSsaoIfToggled(bool willBeOn)
    {
        if (willBeOn != GraphicsQualityApplier.IsSsaoEnabled())
            SsaoWarmupOverlay.CoverWorld();
    }

    static void CoverSsaoOnSceneApply(bool willBeOn)
    {
        var wasOn = GraphicsQualityApplier.IsSsaoEnabled();
        if (willBeOn || wasOn)
            SsaoWarmupOverlay.CoverWorld();
    }

    /// <summary>
    /// Valores de fábrica de Normal o los mínimos de Baja. Custom no tiene tabla propia.
    /// </summary>
    public static GraphicsSettingsState GetPresetState(GraphicsQualityPreset preset)
    {
        if (preset == GraphicsQualityPreset.Low)
        {
            return new GraphicsSettingsState
            {
                Preset = GraphicsQualityPreset.Low,
                RenderScale = GraphicsMinRenderScale,
                ShadowDistance = GraphicsLockedShadowDistance,
                ShadowCascadeCount = 1,
                SoftShadows = false,
                AntiAliasing = 0,
                FarClip = GraphicsLockedFarClip,
                AdditionalLightShadows = false,
                Ssao = false,
                MainLightShadowmapResolution = GraphicsLowMainLightShadowResolution,
            };
        }

        return new GraphicsSettingsState
        {
            Preset = GraphicsQualityPreset.Normal,
            RenderScale = NormalRenderScale,
            ShadowDistance = GraphicsLockedShadowDistance,
            ShadowCascadeCount = 2,
            SoftShadows = false,
            AntiAliasing = 2,
            FarClip = GraphicsLockedFarClip,
            AdditionalLightShadows = false,
            Ssao = true,
            MainLightShadowmapResolution = GraphicsNormalMainLightShadowResolution,
        };
    }

    /// <summary>Índice 0 = Baja, 1 = Media, 2 = Máxima.</summary>
    public static int ShadowResolutionTierIndex(int resolution)
    {
        resolution = SanitizeMainLightShadowResolution(resolution);
        for (var i = 0; i < MainLightShadowResolutionTiers.Length; i++)
        {
            if (MainLightShadowResolutionTiers[i] == resolution)
                return i;
        }

        return 1;
    }

    /// <summary>Resolución del tier del desplegable (0–2).</summary>
    public static int ShadowResolutionFromTierIndex(int index)
    {
        index = Mathf.Clamp(index, 0, MainLightShadowResolutionTiers.Length - 1);
        return MainLightShadowResolutionTiers[index];
    }

    /// <summary>Ajusta al tier permitido más cercano.</summary>
    public static int SanitizeMainLightShadowResolution(int value)
    {
        var best = MainLightShadowResolutionTiers[0];
        var bestDist = int.MaxValue;
        for (var i = 0; i < MainLightShadowResolutionTiers.Length; i++)
        {
            var tier = MainLightShadowResolutionTiers[i];
            var dist = Mathf.Abs(tier - value);
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = tier;
        }

        return best;
    }

    /// <summary>
    /// True si las palancas del menú coinciden con Baja o Normal (ignora cascadas y soft).
    /// </summary>
    public static bool MatchesNamedPreset(GraphicsSettingsState state, GraphicsQualityPreset preset)
    {
        if (preset != GraphicsQualityPreset.Low && preset != GraphicsQualityPreset.Normal)
            return false;

        var expected = GetPresetState(preset);
        return Approximately(state.RenderScale, expected.RenderScale)
            && state.AntiAliasing == expected.AntiAliasing
            && state.AdditionalLightShadows == expected.AdditionalLightShadows
            && state.Ssao == expected.Ssao
            && state.MainLightShadowmapResolution == expected.MainLightShadowmapResolution;
    }

    /// <summary>
    /// Si las palancas coinciden con un preset nombrado, lo etiqueta; si no, Personalizado.
    /// Conserva cascadas y soft del estado (último Normal/Baja).
    /// </summary>
    public static GraphicsSettingsState ResolvePresetLabel(GraphicsSettingsState state)
    {
        if (MatchesNamedPreset(state, GraphicsQualityPreset.Low))
        {
            var low = GetPresetState(GraphicsQualityPreset.Low);
            state.Preset = GraphicsQualityPreset.Low;
            state.ShadowCascadeCount = low.ShadowCascadeCount;
            state.SoftShadows = low.SoftShadows;
            state.MainLightShadowmapResolution = low.MainLightShadowmapResolution;
            return state;
        }

        if (MatchesNamedPreset(state, GraphicsQualityPreset.Normal))
        {
            var normal = GetPresetState(GraphicsQualityPreset.Normal);
            state.Preset = GraphicsQualityPreset.Normal;
            state.ShadowCascadeCount = normal.ShadowCascadeCount;
            state.SoftShadows = normal.SoftShadows;
            state.MainLightShadowmapResolution = normal.MainLightShadowmapResolution;
            return state;
        }

        state.Preset = GraphicsQualityPreset.Custom;
        return state;
    }

    static GraphicsSettingsState SanitizeGraphics(GraphicsSettingsState state)
    {
        state.RenderScale = Mathf.Clamp(state.RenderScale, GraphicsMinRenderScale, GraphicsMaxRenderScale);
        state.ShadowDistance = GraphicsLockedShadowDistance;
        state.ShadowCascadeCount = Mathf.Clamp(state.ShadowCascadeCount, 1, 4);
        state.AntiAliasing = Mathf.Clamp(state.AntiAliasing, 0, 2);
        state.FarClip = GraphicsLockedFarClip;
        state.MainLightShadowmapResolution = SanitizeMainLightShadowResolution(state.MainLightShadowmapResolution);
        return state;
    }

    static bool Approximately(float a, float b)
    {
        return Mathf.Abs(a - b) <= 0.011f;
    }
}
