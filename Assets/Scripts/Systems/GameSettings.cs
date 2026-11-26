using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Resolución, pantalla completa, overlay de hitboxes, velocidad de debug y overrides de teclas. Persistidos en PlayerPrefs.
/// </summary>
public static class GameSettings
{
    const string WidthKey = "settings.display.width";
    const string HeightKey = "settings.display.height";
    const string FullscreenKey = "settings.display.fullscreen";
    const string BindingsKey = "settings.input.bindings";
    const string HitboxDebugKey = "settings.debug.hitboxes";
    const string TimeScaleKey = "settings.debug.timescale";
    const float MinDebugTimeScale = 0.25f;
    const float MaxDebugTimeScale = 1f;
    const float DebugTimeScaleStep = 0.25f;

    /// <summary>Ancho guardado, o el actual si aún no hay prefs.</summary>
    public static int SavedWidth => PlayerPrefs.GetInt(WidthKey, Screen.width);

    /// <summary>Alto guardado, o el actual si aún no hay prefs.</summary>
    public static int SavedHeight => PlayerPrefs.GetInt(HeightKey, Screen.height);

    /// <summary>True si se pidió pantalla completa.</summary>
    public static bool SavedFullscreen => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;

    /// <summary>True si el overlay de hitboxes está encendido.</summary>
    public static bool HitboxDebugEnabled { get; private set; }

    /// <summary>Velocidad de juego de debug (0.25–1). No se aplica mientras el menú está abierto.</summary>
    public static float DebugTimeScale { get; private set; } = MaxDebugTimeScale;

    /// <summary>Se dispara al cambiar <see cref="HitboxDebugEnabled"/>.</summary>
    public static event Action<bool> HitboxDebugChanged;

    /// <summary>
    /// Restaura bindings, overlay de debug, velocidad de juego y la resolución guardada al entrar en Play.
    /// </summary>
    public static void ApplyOnStartup()
    {
        LoadBindingOverrides();
        HitboxDebugEnabled = PlayerPrefs.GetInt(HitboxDebugKey, 0) != 0;
        DebugTimeScale = SnapDebugTimeScale(PlayerPrefs.GetFloat(TimeScaleKey, MaxDebugTimeScale));
        ApplyGameplayTimeScale();
        if (!PlayerPrefs.HasKey(WidthKey) || !PlayerPrefs.HasKey(HeightKey))
            return;

        ApplyDisplay(SavedWidth, SavedHeight, SavedFullscreen);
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
    /// </summary>
    public static void ApplyDisplay(int width, int height, bool fullscreen)
    {
        width = Mathf.Max(640, width);
        height = Mathf.Max(480, height);
        var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.SetResolution(width, height, mode);
        SaveDisplay(width, height, fullscreen);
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
}
