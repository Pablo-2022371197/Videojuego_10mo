#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// El botón Play abre la pantalla de inicio, aunque la escena abierta sea el volcán.
/// </summary>
[InitializeOnLoad]
static class PlayFromMainMenu
{
    const string ScenePath = "Assets/Scenes/MainMenu.unity";

    static PlayFromMainMenu()
    {
        EditorApplication.delayCall += Assign;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
            Assign();
    }

    static void Assign()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (scene != null)
            EditorSceneManager.playModeStartScene = scene;
    }
}
#endif
