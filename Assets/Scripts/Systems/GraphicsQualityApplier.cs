using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Escribe el estado de gráficos sobre el URP activo y las cámaras de juego.
/// No cambia Quality Level; un solo pipeline.
/// </summary>
public static class GraphicsQualityApplier
{
    /// <summary>
    /// Aplica escala, AA y SSAO. Far clip y distancia de sombras quedan fijos.
    /// </summary>
    public static void Apply(GraphicsSettingsState state)
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null)
        {
            Debug.LogWarning("GraphicsQualityApplier: no hay UniversalRenderPipelineAsset activo.");
            return;
        }

        urp.renderScale = state.RenderScale;
        urp.shadowDistance = GameSettings.GraphicsLockedShadowDistance;
        urp.shadowCascadeCount = Mathf.Clamp(state.ShadowCascadeCount, 1, 4);
        SetInternalPipelineBool(urp, "supportsAdditionalLightShadows", state.AdditionalLightShadows);
        SetInternalPipelineBool(urp, "supportsSoftShadows", state.SoftShadows);
        ApplySsao(urp, state.Ssao);
        ApplyCameras(state);
    }

    /// <summary>
    /// True si alguna feature SSAO del renderer activo está encendida.
    /// </summary>
    public static bool IsSsaoEnabled()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null)
            return false;

        var list = urp.rendererDataList;
        for (var i = 0; i < list.Length; i++)
        {
            var data = list[i];
            if (data == null || data.rendererFeatures == null)
                continue;

            var features = data.rendererFeatures;
            for (var f = 0; f < features.Count; f++)
            {
                var feature = features[f];
                if (feature != null && IsSsaoFeature(feature) && feature.isActive)
                    return true;
            }
        }

        return false;
    }

    static void ApplyCameras(GraphicsSettingsState state)
    {
        var cameras = Camera.allCameras;
        for (var i = 0; i < cameras.Length; i++)
        {
            var camera = cameras[i];
            if (camera == null || camera.cameraType != CameraType.Game)
                continue;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var extra))
                continue;

            camera.farClipPlane = GameSettings.GraphicsLockedFarClip;
            extra.antialiasing = ToAntialiasingMode(state.AntiAliasing);
            extra.antialiasingQuality = AntialiasingQuality.Medium;
        }
    }

    static void ApplySsao(UniversalRenderPipelineAsset urp, bool enabled)
    {
        var list = urp.rendererDataList;
        for (var i = 0; i < list.Length; i++)
        {
            var data = list[i];
            if (data == null)
                continue;

            var features = data.rendererFeatures;
            if (features == null)
                continue;

            var dirty = false;
            for (var f = 0; f < features.Count; f++)
            {
                var feature = features[f];
                if (feature == null || !IsSsaoFeature(feature))
                    continue;
                if (feature.isActive == enabled)
                    continue;
                feature.SetActive(enabled);
                dirty = true;
            }

            if (dirty)
                data.SetDirty();
        }
    }

    static bool IsSsaoFeature(ScriptableRendererFeature feature)
    {
        var typeName = feature.GetType().Name;
        if (typeName.IndexOf("AmbientOcclusion", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return feature.name.IndexOf("ScreenSpaceAmbientOcclusion", System.StringComparison.OrdinalIgnoreCase) >= 0
            || feature.name.IndexOf("SSAO", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static AntialiasingMode ToAntialiasingMode(int antiAliasing)
    {
        switch (antiAliasing)
        {
            case 1:
                return AntialiasingMode.FastApproximateAntialiasing;
            case 2:
                return AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            default:
                return AntialiasingMode.None;
        }
    }

    static void SetInternalPipelineBool(UniversalRenderPipelineAsset urp, string propertyName, bool value)
    {
        var property = typeof(UniversalRenderPipelineAsset).GetProperty(
            propertyName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property == null)
            return;

        var setter = property.GetSetMethod(true);
        if (setter == null)
            return;

        setter.Invoke(urp, new object[] { value });
    }

    /// <summary>
    /// Snapshot del URP y SSAO para restaurar al salir de Play en el Editor.
    /// </summary>
    public static bool TryCapturePipeline(out GraphicsPipelineSnapshot snapshot)
    {
        snapshot = default;
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null)
            return false;

        snapshot.Urp = urp;
        snapshot.RenderScale = urp.renderScale;
        snapshot.ShadowDistance = urp.shadowDistance;
        snapshot.ShadowCascadeCount = urp.shadowCascadeCount;
        snapshot.AdditionalLightShadows = urp.supportsAdditionalLightShadows;
        snapshot.SoftShadows = urp.supportsSoftShadows;
        snapshot.SsaoFeatures = new List<ScriptableRendererFeature>();
        snapshot.SsaoActive = new List<bool>();

        var list = urp.rendererDataList;
        for (var i = 0; i < list.Length; i++)
        {
            var data = list[i];
            if (data == null || data.rendererFeatures == null)
                continue;
            for (var f = 0; f < data.rendererFeatures.Count; f++)
            {
                var feature = data.rendererFeatures[f];
                if (feature == null || !IsSsaoFeature(feature))
                    continue;
                snapshot.SsaoFeatures.Add(feature);
                snapshot.SsaoActive.Add(feature.isActive);
            }
        }

        return true;
    }

    /// <summary>
    /// Restaura el snapshot capturado en el Editor.
    /// </summary>
    public static void RestorePipeline(GraphicsPipelineSnapshot snapshot)
    {
        if (snapshot.Urp == null)
            return;

        snapshot.Urp.renderScale = snapshot.RenderScale;
        snapshot.Urp.shadowDistance = snapshot.ShadowDistance;
        snapshot.Urp.shadowCascadeCount = snapshot.ShadowCascadeCount;
        SetInternalPipelineBool(snapshot.Urp, "supportsAdditionalLightShadows", snapshot.AdditionalLightShadows);
        SetInternalPipelineBool(snapshot.Urp, "supportsSoftShadows", snapshot.SoftShadows);

        if (snapshot.SsaoFeatures == null)
            return;

        for (var i = 0; i < snapshot.SsaoFeatures.Count; i++)
        {
            var feature = snapshot.SsaoFeatures[i];
            if (feature == null)
                continue;
            var active = i < snapshot.SsaoActive.Count && snapshot.SsaoActive[i];
            feature.SetActive(active);
        }
    }
}

/// <summary>
/// Valores originales del URP/SSAO para no ensuciar el asset al salir de Play.
/// </summary>
public struct GraphicsPipelineSnapshot
{
    /// <summary>Asset URP activo al cachear.</summary>
    public UniversalRenderPipelineAsset Urp;

    /// <summary>renderScale original.</summary>
    public float RenderScale;

    /// <summary>shadowDistance original.</summary>
    public float ShadowDistance;

    /// <summary>Cascadas originales.</summary>
    public int ShadowCascadeCount;

    /// <summary>Sombras de luces extra originales.</summary>
    public bool AdditionalLightShadows;

    /// <summary>Soft shadows originales.</summary>
    public bool SoftShadows;

    /// <summary>Features SSAO encontradas.</summary>
    public List<ScriptableRendererFeature> SsaoFeatures;

    /// <summary>isActive de cada feature SSAO, en el mismo orden.</summary>
    public List<bool> SsaoActive;
}
