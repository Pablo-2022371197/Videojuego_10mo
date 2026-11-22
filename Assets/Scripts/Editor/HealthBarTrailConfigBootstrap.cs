#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// Carga <see cref="HealthBarTrailConfig"/> desde Data al abrir el editor y al entrar en Play.
/// </summary>
[InitializeOnLoad]
public static class HealthBarTrailConfigBootstrap
{
    /// <summary>
    /// Se suscribe al cambio de Play y carga el asset una vez.
    /// </summary>
    static HealthBarTrailConfigBootstrap()
    {
        Load();
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    /// <summary>
    /// Vuelve a registrar el asset al entrar en Play o en Edit.
    /// </summary>
    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode
            || change == PlayModeStateChange.EnteredEditMode)
            Load();
    }

    /// <summary>
    /// Lee el .asset de Data y lo registra para el runtime.
    /// </summary>
    static void Load()
    {
        var config = AssetDatabase.LoadAssetAtPath<HealthBarTrailConfig>(HealthBarTrailConfig.DefaultAssetPath);
        HealthBarTrailConfig.Register(config);
    }
}
#endif
