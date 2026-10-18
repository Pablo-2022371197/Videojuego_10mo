#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Cablea Main Camera como orbital de tercera persona siguiendo al Arcángel.
/// Menú: Tools → Camera → Setup Third Person In Open Scene.
/// </summary>
public static class ThirdPersonCameraSceneSetup
{
    const string InputActionsPath = "Assets/Input/InputSystem_Actions.inputactions";
    const string CameraConfigPath = "Assets/Data/ThirdPersonCameraConfig.asset";

    /// <summary>
    /// Entrada del menú: llama a <see cref="SetupScene"/>.
    /// </summary>
    [MenuItem("Tools/Camera/Setup Third Person In Open Scene")]
    public static void SetupFromMenu() => SetupScene();

    /// <summary>
    /// Añade CameraInputReader y ThirdPersonFollowCamera a Main Camera y asigna target/config/input.
    /// </summary>
    public static void SetupScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("ThirdPersonCameraSceneSetup: skip while Play Mode is active.");
            return;
        }

        EnsureCameraConfig();

        var cameraGo = GameObject.Find("Main Camera");
        if (cameraGo == null)
        {
            Debug.LogWarning("ThirdPersonCameraSceneSetup: Main Camera not found.");
            return;
        }

        var player = GameObject.Find("Archangel");
        var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        var cameraConfig = AssetDatabase.LoadAssetAtPath<ThirdPersonCameraConfig>(CameraConfigPath);

        var inputReader = cameraGo.GetComponent<CameraInputReader>();
        if (inputReader == null)
            inputReader = cameraGo.AddComponent<CameraInputReader>();

        var follow = cameraGo.GetComponent<ThirdPersonFollowCamera>();
        if (follow == null)
            follow = cameraGo.AddComponent<ThirdPersonFollowCamera>();

        var inputSo = new SerializedObject(inputReader);
        inputSo.FindProperty("inputActions").objectReferenceValue = inputAsset;
        inputSo.ApplyModifiedPropertiesWithoutUndo();

        var followSo = new SerializedObject(follow);
        followSo.FindProperty("followTarget").objectReferenceValue = player != null ? player.transform : null;
        followSo.FindProperty("config").objectReferenceValue = cameraConfig;
        followSo.FindProperty("inputReader").objectReferenceValue = inputReader;
        followSo.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(cameraGo);
        if (cameraGo.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(cameraGo.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("Third-person follow camera wired on Main Camera.");
    }

    /// <summary>
    /// Crea Assets/Data/ThirdPersonCameraConfig.asset si no existe.
    /// </summary>
    static void EnsureCameraConfig()
    {
        var existing = AssetDatabase.LoadAssetAtPath<ThirdPersonCameraConfig>(CameraConfigPath);
        if (existing != null)
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");

        var config = ScriptableObject.CreateInstance<ThirdPersonCameraConfig>();
        AssetDatabase.CreateAsset(config, CameraConfigPath);
        AssetDatabase.SaveAssets();
    }
}
#endif
