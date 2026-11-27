#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cachea URP y SSAO al entrar en Play y los restaura al salir para no ensuciar PC_RPAsset.
/// </summary>
[InitializeOnLoad]
static class GraphicsQualityEditorRestore
{
    static GraphicsPipelineSnapshot _snapshot;
    static bool _hasSnapshot;

    static GraphicsQualityEditorRestore()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
        {
            _hasSnapshot = GraphicsQualityApplier.TryCapturePipeline(out _snapshot);
            return;
        }

        if (change != PlayModeStateChange.ExitingPlayMode || !_hasSnapshot)
            return;

        GraphicsQualityApplier.RestorePipeline(_snapshot);
        _hasSnapshot = false;
        _snapshot = default;
    }
}
#endif
