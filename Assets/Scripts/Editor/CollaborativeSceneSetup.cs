#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Extrae prefabs de jugador/enemigo y parte SampleScene en bootstrap + jugador + nivel.
/// Menú: Tools → Scenes → Extract Prefabs And Split SampleScene.
/// </summary>
public static class CollaborativeSceneSetup
{
    const string PlayerPrefabPath = "Assets/Prefabs/Player/Archangel.prefab";
    const string CameraPrefabPath = "Assets/Prefabs/Player/PlayerCamera.prefab";
    const string DummyPrefabPath = "Assets/Prefabs/Enemies/TargetDummy.prefab";
    const string BootstrapPath = "Assets/Scenes/SampleScene.unity";
    const string PlayerScenePath = "Assets/Scenes/PlayerSandbox.unity";
    const string LevelScenePath = "Assets/Scenes/Level_Arena.unity";
    const string BossScenePath = "Assets/Scenes/BossSandbox.unity";

    /// <summary>
    /// Extrae prefabs, crea escenas aditivas y deja SampleScene como bootstrap.
    /// </summary>
    [MenuItem("Tools/Scenes/Extract Prefabs And Split SampleScene")]
    public static void SetupFromMenu() => Setup();

    /// <summary>
    /// Abre bootstrap + jugador + nivel en modo aditivo para trabajar en el editor.
    /// </summary>
    [MenuItem("Tools/Scenes/Open Collaborative Workspace")]
    public static void OpenWorkspace()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("CollaborativeSceneSetup: skip while Play Mode is active.");
            return;
        }

        EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Single);
        EditorSceneManager.OpenScene(PlayerScenePath, OpenSceneMode.Additive);
        EditorSceneManager.OpenScene(LevelScenePath, OpenSceneMode.Additive);
        EditorSceneManager.OpenScene(BossScenePath, OpenSceneMode.Additive);
    }

    /// <summary>
    /// Jugador: su escena + mapa + luz (sin jefes).
    /// </summary>
    [MenuItem("Tools/Scenes/Open Player Workspace")]
    public static void OpenPlayerWorkspace()
    {
        OpenOwnedWorkspace(PlayerScenePath);
    }

    /// <summary>
    /// Jefes: su escena + mapa + luz (sin jugador).
    /// </summary>
    [MenuItem("Tools/Scenes/Open Boss Workspace")]
    public static void OpenBossWorkspace()
    {
        OpenOwnedWorkspace(BossScenePath);
    }

    /// <summary>
    /// Mapa: solo Level_Arena (sin jugador ni jefes).
    /// </summary>
    [MenuItem("Tools/Scenes/Open Map Workspace")]
    public static void OpenMapWorkspace()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorSceneManager.OpenScene(LevelScenePath, OpenSceneMode.Single);
    }

    /// <summary>
    /// Abre la escena del dueño y el contexto de mapa/luz en aditivo.
    /// </summary>
    static void OpenOwnedWorkspace(string ownerScenePath)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("CollaborativeSceneSetup: skip while Play Mode is active.");
            return;
        }

        CollaborativeSceneContext.BeginExternalOpen();
        EditorSceneManager.OpenScene(ownerScenePath, OpenSceneMode.Single);
        EditorSceneManager.OpenScene(LevelScenePath, OpenSceneMode.Additive);
        EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Additive);
        var owner = EditorSceneManager.GetSceneByPath(ownerScenePath);
        if (owner.IsValid())
            EditorSceneManager.SetActiveScene(owner);
        CollaborativeSceneContext.EndExternalOpen();
    }

    /// <summary>
    /// Flujo completo: prefabs, mover objetos, loader, Build Settings.
    /// </summary>
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("CollaborativeSceneSetup: skip while Play Mode is active.");
            return;
        }

        var bootstrap = EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Single);
        var archangel = GameObject.Find("Archangel");
        var camera = GameObject.Find("Main Camera");
        var dummy = GameObject.Find("TargetTest");
        var ground = GameObject.Find("GroundPlatform");
        var cube = GameObject.Find("Cube");
        var light = GameObject.Find("Directional Light");
        var volume = GameObject.Find("Global Volume");

        if (archangel == null || camera == null || dummy == null || ground == null || light == null)
        {
            Debug.LogError("CollaborativeSceneSetup: SampleScene does not have the expected root objects. Abort.");
            return;
        }

        ClearCrossSceneLockOn(archangel);
        EnsurePlayerPrefab(archangel, PlayerPrefabPath);
        EnsurePrefab(camera, CameraPrefabPath);
        EnsurePrefab(dummy, DummyPrefabPath);

        var playerScene = GetOrCreateScene(PlayerScenePath);
        var levelScene = GetOrCreateScene(LevelScenePath);

        EditorSceneManager.MoveGameObjectToScene(archangel, playerScene);
        EditorSceneManager.MoveGameObjectToScene(camera, playerScene);

        EditorSceneManager.MoveGameObjectToScene(dummy, levelScene);
        EditorSceneManager.MoveGameObjectToScene(ground, levelScene);
        if (cube != null)
            EditorSceneManager.MoveGameObjectToScene(cube, levelScene);

        EnsureSpawnPoint(levelScene, "Spawn_Player", SpawnPoint.Kind.Player, Vector3.zero, Quaternion.identity);
        EnsureSpawnPoint(levelScene, "Spawn_Boss", SpawnPoint.Kind.Boss, new Vector3(0f, 1f, 5f), Quaternion.identity);
        EnsureLoader(light, volume);

        EditorSceneManager.MarkSceneDirty(bootstrap);
        EditorSceneManager.MarkSceneDirty(playerScene);
        EditorSceneManager.MarkSceneDirty(levelScene);
        EditorSceneManager.SaveScene(playerScene, PlayerScenePath);
        EditorSceneManager.SaveScene(levelScene, LevelScenePath);
        EditorSceneManager.SaveScene(bootstrap, BootstrapPath);

        AssignBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Prefabs extracted. SampleScene is bootstrap; PlayerSandbox + Level_Arena load additively.");
    }

    /// <summary>
    /// Evita referencia de escena al dummy (vivirá en Level_Arena).
    /// </summary>
    static void ClearCrossSceneLockOn(GameObject archangel)
    {
        var lockOn = archangel.GetComponent<PlayerLockOn>();
        if (lockOn == null)
            return;

        var so = new SerializedObject(lockOn);
        so.FindProperty("lockOnTarget").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// El FBX ya es prefab: se desempaqueta la raíz y se guarda un prefab de gameplay (mallas siguen del FBX).
    /// </summary>
    static void EnsurePlayerPrefab(GameObject instance, string prefabPath)
    {
        var folder = System.IO.Path.GetDirectoryName(prefabPath)?.Replace("\\", "/");
        EnsureFolder(folder);

        if (PrefabUtility.IsPartOfNonAssetPrefabInstance(instance))
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(instance) ?? instance;
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            instance = root;
        }

        PrefabUtility.SaveAsPrefabAssetAndConnect(instance, prefabPath, InteractionMode.AutomatedAction);
    }

    /// <summary>
    /// Convierte el objeto en instancia del prefab indicado (crea el asset si falta).
    /// </summary>
    static void EnsurePrefab(GameObject instance, string prefabPath)
    {
        var folder = System.IO.Path.GetDirectoryName(prefabPath)?.Replace("\\", "/");
        EnsureFolder(folder);
        PrefabUtility.SaveAsPrefabAssetAndConnect(instance, prefabPath, InteractionMode.AutomatedAction);
    }

    /// <summary>
    /// Crea carpetas intermedias bajo Assets si no existen.
    /// </summary>
    static void EnsureFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            return;

        var parent = System.IO.Path.GetDirectoryName(folder)?.Replace("\\", "/");
        var name = System.IO.Path.GetFileName(folder);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    /// <summary>
    /// Abre o crea una escena vacía en modo aditivo.
    /// </summary>
    static Scene GetOrCreateScene(string path)
    {
        if (System.IO.File.Exists(path))
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        EditorSceneManager.SaveScene(scene, path);
        return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    /// <summary>
    /// Empty de spawn en la escena de nivel (no duplica si ya existe).
    /// </summary>
    static void EnsureSpawnPoint(Scene scene, string objectName, SpawnPoint.Kind kind, Vector3 position, Quaternion rotation)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
                return;
        }

        var go = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(position, rotation);
        var spawn = go.AddComponent<SpawnPoint>();
        var so = new SerializedObject(spawn);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Añade AdditiveSceneLoader al bootstrap (luz o volumen).
    /// </summary>
    static void EnsureLoader(GameObject light, GameObject volume)
    {
        var host = volume != null ? volume : light;
        if (host.GetComponent<AdditiveSceneLoader>() == null)
            host.AddComponent<AdditiveSceneLoader>();
    }

    /// <summary>
    /// Bootstrap primero; las aditivas deben estar en Build Settings.
    /// </summary>
    static void AssignBuildSettings()
    {
        var scenes = new[]
        {
            new EditorBuildSettingsScene(BootstrapPath, true),
            new EditorBuildSettingsScene(PlayerScenePath, true),
            new EditorBuildSettingsScene(LevelScenePath, true),
            new EditorBuildSettingsScene(BossScenePath, true)
        };
        EditorBuildSettings.scenes = scenes;
    }
}
#endif
