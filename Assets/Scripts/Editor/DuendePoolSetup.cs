#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Crea DuendeCombatConfig, cablea el prefab (80 HP, daño 15) y el pool en Volcán.
/// Menú: Tools → Enemies → Setup Duende Pool In Volcan.
/// </summary>
public static class DuendePoolSetup
{
    const string PrefabPath = "Assets/Prefabs/Enemies/Duende.prefab";
    const string ConfigPath = "Assets/Data/DuendeCombatConfig.asset";
    const string VolcanPath = "Assets/Scenes/Volcan.unity";
    const string PoolName = "DuendePool";
    static readonly string[] PathNames =
    {
        "DuendePath_1", "DuendePath_2", "DuendePath_3", "DuendePath_4", "DuendePath_5"
    };

    [MenuItem("Tools/Enemies/Setup Duende Pool In Volcan")]
    public static void SetupFromMenu() => Setup();

    /// <summary>
    /// Pensado también para -executeMethod.
    /// </summary>
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("DuendePoolSetup: skip while Play Mode is active.");
            return;
        }

        var config = EnsureConfig();
        UpgradeDevilMaterialsToUrp();
        WirePrefab(config);
        WireVolcanScene();
        AssetDatabase.SaveAssets();
        Debug.Log("DuendePoolSetup: prefab cableado, pool de 5 en Volcán, materiales URP.");
    }

    /// <summary>
    /// El pack Demons usa Standard (Built-in). En URP se pinta magenta.
    /// </summary>
    static void UpgradeDevilMaterialsToUrp()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogError("DuendePoolSetup: no está el shader URP/Lit.");
            return;
        }

        var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/SimpleAssets/Demons/Devil/Material" });
        for (var i = 0; i < guids.Length; i++)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            UpgradeStandardToUrpLit(mat, lit);
        }
    }

    static void UpgradeStandardToUrpLit(Material mat, Shader lit)
    {
        if (mat == null || lit == null)
            return;
        if (mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline"))
            return;

        Texture main = null;
        Texture bump = null;
        Texture metallic = null;
        Texture occl = null;
        Texture emit = null;
        var color = Color.white;
        var emission = Color.black;
        var smoothness = 0.35f;
        if (mat.HasProperty("_MainTex"))
            main = mat.GetTexture("_MainTex");
        if (main == null)
            main = mat.mainTexture;
        if (mat.HasProperty("_BumpMap"))
            bump = mat.GetTexture("_BumpMap");
        if (mat.HasProperty("_MetallicGlossMap"))
            metallic = mat.GetTexture("_MetallicGlossMap");
        if (mat.HasProperty("_OcclusionMap"))
            occl = mat.GetTexture("_OcclusionMap");
        if (mat.HasProperty("_EmissionMap"))
            emit = mat.GetTexture("_EmissionMap");
        if (mat.HasProperty("_Color"))
            color = mat.GetColor("_Color");
        if (mat.HasProperty("_EmissionColor"))
            emission = mat.GetColor("_EmissionColor");
        if (mat.HasProperty("_GlossMapScale"))
            smoothness = mat.GetFloat("_GlossMapScale");
        else if (mat.HasProperty("_Glossiness"))
            smoothness = mat.GetFloat("_Glossiness");

        mat.shader = lit;
        if (main != null && mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", main);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        if (bump != null && mat.HasProperty("_BumpMap"))
            mat.SetTexture("_BumpMap", bump);
        if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
            mat.SetTexture("_MetallicGlossMap", metallic);
        if (occl != null && mat.HasProperty("_OcclusionMap"))
            mat.SetTexture("_OcclusionMap", occl);
        if (emit != null && mat.HasProperty("_EmissionMap"))
            mat.SetTexture("_EmissionMap", emit);
        if (mat.HasProperty("_EmissionColor"))
            mat.SetColor("_EmissionColor", emission);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (bump != null)
            mat.EnableKeyword("_NORMALMAP");
        if (metallic != null)
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        if (emit != null || emission.maxColorComponent > 0.01f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.AnyEmissive;
        }

        EditorUtility.SetDirty(mat);
    }

    static DuendeCombatConfig EnsureConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<DuendeCombatConfig>(ConfigPath);
        if (config != null)
            return config;

        config = ScriptableObject.CreateInstance<DuendeCombatConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        return config;
    }

    static void WirePrefab(DuendeCombatConfig config)
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var health = root.GetComponent<Health>();
            if (health != null)
            {
                var so = new SerializedObject(health);
                so.FindProperty("maxHealth").intValue = 80;
                so.FindProperty("destroyOnDeath").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var attack = root.GetComponent<DuendeAttack>();
            if (attack == null)
                attack = root.AddComponent<DuendeAttack>();

            var attackSo = new SerializedObject(attack);
            attackSo.FindProperty("combatConfig").objectReferenceValue = config;
            var animator = root.GetComponentInChildren<Animator>(true);
            attackSo.FindProperty("animator").objectReferenceValue = animator;
            attackSo.FindProperty("motor").objectReferenceValue = root.GetComponent<DuendeMotor>();
            attackSo.FindProperty("health").objectReferenceValue = health;
            attackSo.ApplyModifiedPropertiesWithoutUndo();

            if (animator != null)
            {
                var animSo = new SerializedObject(animator);
                animSo.FindProperty("m_ApplyRootMotion").boolValue = false;
                animSo.ApplyModifiedPropertiesWithoutUndo();
            }

            var agent = root.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                var agentSo = new SerializedObject(agent);
                agentSo.FindProperty("m_Enabled").boolValue = false;
                agentSo.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void WireVolcanScene()
    {
        var scene = EditorSceneManager.OpenScene(VolcanPath, OpenSceneMode.Single);
        var poses = new Pose[PathNames.Length];
        var found = new bool[PathNames.Length];

        var motors = Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < motors.Length; i++)
        {
            if (motors[i] == null)
                continue;
            var index = IndexOfPath(motors[i].name);
            if (index < 0)
                continue;
            poses[index] = new Pose(motors[i].transform.position, motors[i].transform.rotation);
            found[index] = true;
            Object.DestroyImmediate(motors[i].gameObject);
        }

        var prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var prefab = prefabGo != null ? prefabGo.GetComponent<DuendeMotor>() : null;
        var poolGo = GameObject.Find(PoolName);
        if (poolGo == null)
            poolGo = new GameObject(PoolName);

        var spawnRefs = new Transform[PathNames.Length];
        for (var i = 0; i < PathNames.Length; i++)
        {
            var point = poolGo.transform.Find(PathNames[i]);
            if (point == null)
            {
                var go = new GameObject(PathNames[i]);
                go.transform.SetParent(poolGo.transform, false);
                point = go.transform;
            }

            if (found[i])
                point.SetPositionAndRotation(poses[i].position, poses[i].rotation);
            spawnRefs[i] = point;
        }

        var pool = poolGo.GetComponent<DuendePool>();
        if (pool == null)
            pool = poolGo.AddComponent<DuendePool>();

        var poolSo = new SerializedObject(pool);
        poolSo.FindProperty("prefab").objectReferenceValue = prefab;
        var pointsProp = poolSo.FindProperty("spawnPoints");
        pointsProp.arraySize = spawnRefs.Length;
        for (var i = 0; i < spawnRefs.Length; i++)
            pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnRefs[i];
        var prefabHealth = prefab != null ? prefab.GetComponent<Health>() : null;
        if (prefabHealth != null)
            poolSo.FindProperty("spawnHealth").intValue = prefabHealth.MaxHealth;
        poolSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static int IndexOfPath(string objectName)
    {
        for (var i = 0; i < PathNames.Length; i++)
        {
            if (objectName == PathNames[i])
                return i;
        }

        return -1;
    }
}
#endif
