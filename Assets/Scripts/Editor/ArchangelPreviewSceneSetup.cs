#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Enlaza el Animator y las teclas 0-9 del Arcángel al controller de preview.
/// Menú: Tools → Archangel → Wire Preview In Open Scene.
/// </summary>
public static class ArchangelPreviewSceneSetup
{
    const string ControllerPath = "Assets/personajes/protagonista/Archangel_Preview.controller";

    /// <summary>
    /// Entrada del menú: llama a <see cref="WireScene"/>.
    /// </summary>
    [MenuItem("Tools/Archangel/Wire Preview In Open Scene")]
    public static void WireFromMenu() => WireScene();

    /// <summary>
    /// Asigna Archangel_Preview.controller, apaga root motion y añade AnimationPreviewHotkeys.
    /// No corre en Play Mode.
    /// </summary>
    public static void WireScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("ArchangelPreviewSceneSetup: skip wiring while Play Mode is active.");
            return;
        }

        var archangel = GameObject.Find("Archangel");
        if (archangel == null)
        {
            Debug.LogWarning("ArchangelPreviewSceneSetup: No GameObject named 'Archangel' in the open scene.");
            return;
        }

        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogWarning("ArchangelPreviewSceneSetup: Missing controller. Run Rebuild Preview Controller first.");
            return;
        }

        var animator = archangel.GetComponent<Animator>();
        if (animator == null)
            animator = archangel.AddComponent<Animator>();

        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        if (archangel.GetComponent<AnimationPreviewHotkeys>() == null)
            archangel.AddComponent<AnimationPreviewHotkeys>();

        EditorUtility.SetDirty(archangel);
        if (archangel.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(archangel.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("Archangel preview Animator and hotkeys wired.");
    }
}
#endif
