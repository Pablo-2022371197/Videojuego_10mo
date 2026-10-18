#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Cablea lock-on: TargetTest, Archangel, cámara, Canvas retícula y asset de config.
/// Menú: Tools → Combat → Setup Lock-On In Open Scene.
/// </summary>
public static class LockOnSceneSetup
{
    const string LockOnConfigPath = "Assets/Data/LockOnConfig.asset";
    const string InputActionsPath = "Assets/Input/InputSystem_Actions.inputactions";

    /// <summary>
    /// Entrada del menú.
    /// </summary>
    [MenuItem("Tools/Combat/Setup Lock-On In Open Scene")]
    public static void SetupFromMenu() => SetupScene();

    /// <summary>
    /// Añade componentes y referencias en la escena abierta.
    /// </summary>
    public static void SetupScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("LockOnSceneSetup: skip while Play Mode is active.");
            return;
        }

        EnsureLockOnConfig();

        var player = GameObject.Find("Archangel");
        var targetRoot = GameObject.Find("TargetTest");
        if (targetRoot == null)
        {
            targetRoot = GameObject.Find("Capsule");
            if (targetRoot != null)
                targetRoot.name = "TargetTest";
        }

        var cameraGo = GameObject.Find("Main Camera");
        var lockConfig = AssetDatabase.LoadAssetAtPath<LockOnConfig>(LockOnConfigPath);
        var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

        if (player == null || targetRoot == null || cameraGo == null)
        {
            Debug.LogWarning("LockOnSceneSetup: need Archangel, TargetTest and Main Camera in scene.");
            return;
        }

        var lockTarget = targetRoot.GetComponent<LockOnTarget>();
        if (lockTarget == null)
            lockTarget = targetRoot.AddComponent<LockOnTarget>();

        var inputReader = player.GetComponent<PlayerInputReader>();
        if (inputReader == null)
            inputReader = player.AddComponent<PlayerInputReader>();

        var playerLockOn = player.GetComponent<PlayerLockOn>();
        if (playerLockOn == null)
            playerLockOn = player.AddComponent<PlayerLockOn>();

        var inputSo = new SerializedObject(inputReader);
        inputSo.FindProperty("inputActions").objectReferenceValue = inputAsset;
        inputSo.ApplyModifiedPropertiesWithoutUndo();

        var lockSo = new SerializedObject(playerLockOn);
        lockSo.FindProperty("config").objectReferenceValue = lockConfig;
        lockSo.FindProperty("lockOnTarget").objectReferenceValue = lockTarget;
        lockSo.FindProperty("inputReader").objectReferenceValue = inputReader;
        lockSo.FindProperty("playerPivot").objectReferenceValue = player.transform;
        lockSo.ApplyModifiedPropertiesWithoutUndo();

        var motor = player.GetComponent<PlayerMotor>();
        if (motor != null)
        {
            var motorSo = new SerializedObject(motor);
            motorSo.FindProperty("playerLockOn").objectReferenceValue = playerLockOn;
            motorSo.ApplyModifiedPropertiesWithoutUndo();
        }

        var follow = cameraGo.GetComponent<ThirdPersonFollowCamera>();
        if (follow != null)
        {
            var followSo = new SerializedObject(follow);
            followSo.FindProperty("playerLockOn").objectReferenceValue = playerLockOn;
            followSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EnsureReticleCanvas(playerLockOn, cameraGo.GetComponent<Camera>());

        EditorUtility.SetDirty(player);
        EditorUtility.SetDirty(targetRoot);
        EditorUtility.SetDirty(cameraGo);

        if (player.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("Lock-on wired (TargetTest, Archangel, camera, reticle UI).");
    }

    /// <summary>
    /// Crea Assets/Data/LockOnConfig.asset si no existe.
    /// </summary>
    static void EnsureLockOnConfig()
    {
        var existing = AssetDatabase.LoadAssetAtPath<LockOnConfig>(LockOnConfigPath);
        if (existing != null)
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");

        var config = ScriptableObject.CreateInstance<LockOnConfig>();
        AssetDatabase.CreateAsset(config, LockOnConfigPath);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Crea Canvas overlay con retícula si no existe.
    /// </summary>
    static void EnsureReticleCanvas(PlayerLockOn playerLockOn, Camera viewCamera)
    {
        var existing = GameObject.Find("LockOnCanvas");
        if (existing != null)
        {
            var view = existing.GetComponentInChildren<LockOnReticleView>();
            if (view != null)
                WireReticle(view, playerLockOn, viewCamera);
            return;
        }

        var canvasGo = new GameObject("LockOnCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        var reticleGo = new GameObject("LockOnReticle", typeof(RectTransform));
        reticleGo.transform.SetParent(canvasGo.transform, false);

        var rect = reticleGo.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(48f, 48f);

        var image = reticleGo.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = Color.white;

        var reticle = reticleGo.AddComponent<LockOnReticleView>();
        WireReticle(reticle, playerLockOn, viewCamera);

        Undo.RegisterCreatedObjectUndo(canvasGo, "Create LockOn Canvas");
    }

    /// <summary>
    /// Asigna referencias del componente retícula.
    /// </summary>
    static void WireReticle(LockOnReticleView reticle, PlayerLockOn playerLockOn, Camera viewCamera)
    {
        var so = new SerializedObject(reticle);
        so.FindProperty("playerLockOn").objectReferenceValue = playerLockOn;
        so.FindProperty("viewCamera").objectReferenceValue = viewCamera;
        so.FindProperty("reticleImage").objectReferenceValue = reticle.GetComponent<Image>();
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
