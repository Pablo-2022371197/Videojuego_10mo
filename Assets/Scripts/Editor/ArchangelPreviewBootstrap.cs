#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Punto de entrada para batchmode / CI: abre SampleScene, reconstruye el controller y cablea el preview.
/// </summary>
public static class ArchangelPreviewBootstrap
{
    /// <summary>
    /// Abre SampleScene, regenera Archangel_Preview.controller y asigna Animator + hotkeys.
    /// </summary>
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        ArchangelPreviewControllerBuilder.Rebuild();
        ArchangelPreviewSceneSetup.WireScene();
    }
}
#endif
