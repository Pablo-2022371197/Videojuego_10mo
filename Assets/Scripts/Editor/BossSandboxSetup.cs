#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Importa el GLB del jefe, crea un prefab estático al doble de altura del Arcángel
/// y lo coloca en BossSandbox sobre Spawn_Boss.
/// Menú: Tools → Boss → Place Immortal Demonic In Sandbox.
/// </summary>
public static class BossSandboxSetup
{
    const string GlbPath = "Assets/personajes/jefe/immortal_demonic_-_hots.glb";
    const string PrefabPath = "Assets/Prefabs/Enemies/ImmortalDemonic.prefab";
    const string ArchangelPrefabPath = "Assets/Prefabs/Player/Archangel.prefab";
    const string BossScenePath = "Assets/Scenes/BossSandbox.unity";
    const string LevelScenePath = "Assets/Scenes/Level_Arena.unity";
    const string BossObjectName = "ImmortalDemonic";
    const float HeightMultiplier = 2f;

    /// <summary>
    /// Entrada del menú.
    /// </summary>
    [MenuItem("Tools/Boss/Place Immortal Demonic In Sandbox")]
    public static void SetupFromMenu() => Setup();

    /// <summary>
    /// Crea o actualiza el prefab y la instancia en BossSandbox. Pensado también para -executeMethod.
    /// </summary>
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("BossSandboxSetup: skip while Play Mode is active.");
            return;
        }

        AssetDatabase.ImportAsset(GlbPath, ImportAssetOptions.ForceUpdate);
        var glb = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        if (glb == null)
        {
            Debug.LogError("BossSandboxSetup: no se pudo importar " + GlbPath + ". ¿Está instalado com.unity.cloud.gltfast?");
            return;
        }

        var archangelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArchangelPrefabPath);
        if (archangelPrefab == null)
        {
            Debug.LogError("BossSandboxSetup: falta " + ArchangelPrefabPath);
            return;
        }

        var tempRoot = new GameObject("BossSandboxSetup_Temp");
        try
        {
            var archangel = (GameObject)PrefabUtility.InstantiatePrefab(archangelPrefab, tempRoot.transform);
            var archangelHeight = MeasureHeight(archangel);
            if (archangelHeight < 0.01f)
            {
                Debug.LogError("BossSandboxSetup: no se pudo medir la altura del Arcángel.");
                return;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(glb, tempRoot.transform);
            StripPlayback(model);
            var modelHeight = MeasureHeight(model);
            if (modelHeight < 0.01f)
            {
                Debug.LogError("BossSandboxSetup: no se pudo medir la altura del GLB.");
                return;
            }

            var targetHeight = archangelHeight * HeightMultiplier;
            model.transform.localScale = Vector3.one * (targetHeight / modelHeight);

            var root = new GameObject(BossObjectName);
            model.transform.SetParent(root.transform, true);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            SitOnGround(root);

            DirectoryEnsure("Assets/Prefabs/Enemies");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            if (prefab == null)
            {
                Debug.LogError("BossSandboxSetup: no se pudo guardar " + PrefabPath);
                return;
            }

            PlaceInBossScene(prefab);
            BossFaceRecolor.Recolor();
            Debug.Log(
                "BossSandboxSetup: prefab en " + PrefabPath +
                ". Arcángel " + archangelHeight.ToString("0.00") + " m → jefe " +
                targetHeight.ToString("0.00") + " m (escala x" + (targetHeight / modelHeight).ToString("0.000") + ").");
        }
        finally
        {
            Object.DestroyImmediate(tempRoot);
        }
    }

    /// <summary>
    /// Instancia el prefab en BossSandbox. Si ya hay uno, conserva su pose.
    /// Si no, usa XZ de Spawn_Boss, pies en el suelo, mirando al jugador.
    /// </summary>
    static void PlaceInBossScene(GameObject prefab)
    {
        var spawnPosition = new Vector3(0f, 0f, 5f);
        var spawnRotation = Quaternion.Euler(0f, 180f, 0f);
        var keepExistingPose = false;

        var bossScene = EditorSceneManager.OpenScene(BossScenePath, OpenSceneMode.Additive);
        foreach (var existing in bossScene.GetRootGameObjects())
        {
            if (existing.name != BossObjectName)
                continue;

            spawnPosition = existing.transform.position;
            spawnRotation = existing.transform.rotation;
            keepExistingPose = true;
            Object.DestroyImmediate(existing);
            break;
        }

        if (!keepExistingPose)
        {
            var level = EditorSceneManager.OpenScene(LevelScenePath, OpenSceneMode.Additive);
            foreach (var root in level.GetRootGameObjects())
            {
                var spawn = root.GetComponent<SpawnPoint>();
                if (spawn == null)
                    spawn = root.GetComponentInChildren<SpawnPoint>();
                if (spawn != null && spawn.SpawnKind == SpawnPoint.Kind.Boss)
                {
                    var p = spawn.transform.position;
                    spawnPosition = new Vector3(p.x, 0f, p.z);
                    break;
                }
            }

            EditorSceneManager.CloseScene(level, true);
        }

        if (!bossScene.isLoaded)
            bossScene = EditorSceneManager.OpenScene(BossScenePath, OpenSceneMode.Single);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, bossScene);
        instance.name = BossObjectName;
        instance.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        if (!keepExistingPose)
            SitOnGround(instance);
        EditorSceneManager.MarkSceneDirty(bossScene);
        EditorSceneManager.SaveScene(bossScene);
    }

    /// <summary>
    /// Quita Animator/Animation para dejar el modelo en pose estática.
    /// </summary>
    static void StripPlayback(GameObject go)
    {
        foreach (var animator in go.GetComponentsInChildren<Animator>(true))
        {
            animator.runtimeAnimatorController = null;
            animator.enabled = false;
        }

        foreach (var animation in go.GetComponentsInChildren<Animation>(true))
            animation.enabled = false;
    }

    /// <summary>
    /// Altura world-space de todos los renderers.
    /// </summary>
    static float MeasureHeight(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return 0f;

        var bounds = renderers[0].bounds;
        for (var i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds.size.y;
    }

    /// <summary>
    /// Baja o sube el objeto para que el bound más bajo quede en y = 0.
    /// </summary>
    static void SitOnGround(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return;

        var bounds = renderers[0].bounds;
        for (var i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        var t = go.transform;
        t.position += new Vector3(0f, -bounds.min.y, 0f);
    }

    static void DirectoryEnsure(string assetFolder)
    {
        if (AssetDatabase.IsValidFolder(assetFolder))
            return;

        var parent = "Assets/Prefabs";
        if (!AssetDatabase.IsValidFolder(parent))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        AssetDatabase.CreateFolder(parent, "Enemies");
    }
}
#endif
