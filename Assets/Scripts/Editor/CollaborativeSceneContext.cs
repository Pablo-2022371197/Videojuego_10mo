#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Al abrir PlayerSandbox o BossSandbox, carga el mapa y la luz en aditivo.
/// Level_Arena se abre sola: el de mapa no ve jugador ni jefes.
/// </summary>
[InitializeOnLoad]
static class CollaborativeSceneContext
{
    const string PlayerScenePath = "Assets/Scenes/PlayerSandbox.unity";
    const string LevelScenePath = "Assets/Scenes/Level_Arena.unity";
    const string BossScenePath = "Assets/Scenes/BossSandbox.unity";
    const string BootstrapPath = "Assets/Scenes/SampleScene.unity";

    static bool _suppressAutoLoad;

    static CollaborativeSceneContext()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    /// <summary>Evita bucles cuando un menú Tools ya abre las escenas a mano.</summary>
    public static void BeginExternalOpen() => _suppressAutoLoad = true;

    /// <summary>Reactiva la carga automática al terminar un menú Tools.</summary>
    public static void EndExternalOpen() => _suppressAutoLoad = false;

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (_suppressAutoLoad || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (scene.path != PlayerScenePath && scene.path != BossScenePath)
            return;

        _suppressAutoLoad = true;
        try
        {
            EnsureAdditive(LevelScenePath);
            EnsureAdditive(BootstrapPath);
            if (scene.IsValid())
                EditorSceneManager.SetActiveScene(scene);
        }
        finally
        {
            _suppressAutoLoad = false;
        }
    }

    static void EnsureAdditive(string path)
    {
        var existing = EditorSceneManager.GetSceneByPath(path);
        if (existing.IsValid() && existing.isLoaded)
            return;

        EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }
}
#endif
