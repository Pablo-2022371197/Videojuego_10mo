#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Crea el suelo caminable y cablea Rigidbody + movimiento del Arcángel.
/// Menú: Tools → Player → Setup Movement In Open Scene.
/// </summary>
public static class PlayerMovementSceneSetup
{
    const string InputActionsPath = "Assets/Input/InputSystem_Actions.inputactions";
    const string MovementConfigPath = "Assets/Data/PlayerDefaultMovement.asset";
    const string GroundName = "GroundPlatform";

    /// <summary>
    /// Entrada del menú: llama a <see cref="SetupScene"/>.
    /// </summary>
    [MenuItem("Tools/Player/Setup Movement In Open Scene")]
    public static void SetupFromMenu() => SetupScene();

    /// <summary>
    /// Crea config y plataforma si faltan, y asigna física + scripts de movimiento al Arcángel.
    /// </summary>
    public static void SetupScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("PlayerMovementSceneSetup: skip while Play Mode is active.");
            return;
        }

        EnsureMovementConfig();
        EnsureGroundPlatform();

        var archangel = GameObject.Find("Archangel");
        if (archangel == null)
        {
            Debug.LogWarning("PlayerMovementSceneSetup: No GameObject named 'Archangel' in the open scene.");
            return;
        }

        WirePlayerPhysics(archangel);
        WirePlayerMovement(archangel);

        EditorUtility.SetDirty(archangel);
        if (archangel.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(archangel.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("Ground platform and player movement wired (WASD / left stick).");
    }

    /// <summary>
    /// Crea Assets/Data/PlayerDefaultMovement.asset si no existe.
    /// </summary>
    static void EnsureMovementConfig()
    {
        var existing = AssetDatabase.LoadAssetAtPath<MovementConfig>(MovementConfigPath);
        if (existing != null)
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");

        var config = ScriptableObject.CreateInstance<MovementConfig>();
        AssetDatabase.CreateAsset(config, MovementConfigPath);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Crea o recoloca GroundPlatform (cubo 24×1×24, superficie en Y=0) con collider estático.
    /// </summary>
    static void EnsureGroundPlatform()
    {
        var ground = GameObject.Find(GroundName);
        if (ground == null)
        {
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = GroundName;
        }

        ground.transform.SetPositionAndRotation(new Vector3(0f, -0.5f, 0f), Quaternion.identity);
        ground.transform.localScale = new Vector3(24f, 1f, 24f);
        GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);

        var renderer = ground.GetComponent<MeshRenderer>();
        if (renderer != null && renderer.sharedMaterial != null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                var mat = new Material(shader) { color = new Color(0.35f, 0.38f, 0.42f) };
                renderer.sharedMaterial = mat;
            }
        }

        var collider = ground.GetComponent<Collider>();
        if (collider != null)
            collider.isTrigger = false;
    }

    /// <summary>
    /// Añade Rigidbody (gravedad, rotación X/Z bloqueada) y CapsuleCollider ~2 m de alto.
    /// </summary>
    static void WirePlayerPhysics(GameObject archangel)
    {
        var scale = archangel.transform.localScale.x;
        if (scale < 0.0001f)
            scale = 1f;

        var rb = archangel.GetComponent<Rigidbody>();
        if (rb == null)
            rb = archangel.AddComponent<Rigidbody>();

        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        var capsule = archangel.GetComponent<CapsuleCollider>();
        if (capsule == null)
            capsule = archangel.AddComponent<CapsuleCollider>();

        const float worldHeight = 2f;
        const float worldRadius = 0.35f;
        const float worldCenterY = 1f;

        capsule.height = worldHeight / scale;
        capsule.radius = worldRadius / scale;
        capsule.center = new Vector3(0f, worldCenterY / scale, 0f);
        capsule.direction = 1;
    }

    /// <summary>
    /// Añade PlayerInputReader y PlayerMotor y les asigna el asset de input y MovementConfig.
    /// </summary>
    static void WirePlayerMovement(GameObject archangel)
    {
        var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        var config = AssetDatabase.LoadAssetAtPath<MovementConfig>(MovementConfigPath);

        var inputReader = archangel.GetComponent<PlayerInputReader>();
        if (inputReader == null)
            inputReader = archangel.AddComponent<PlayerInputReader>();

        var motor = archangel.GetComponent<PlayerMotor>();
        if (motor == null)
            motor = archangel.AddComponent<PlayerMotor>();

        var inputSo = new SerializedObject(inputReader);
        inputSo.FindProperty("inputActions").objectReferenceValue = inputAsset;
        inputSo.ApplyModifiedPropertiesWithoutUndo();

        var motorSo = new SerializedObject(motor);
        motorSo.FindProperty("config").objectReferenceValue = config;
        motorSo.FindProperty("inputReader").objectReferenceValue = inputReader;
        motorSo.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
