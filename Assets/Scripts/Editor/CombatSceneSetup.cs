#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cablea vida del dummy, combate del jugador y barra de HP.
/// Menú: Tools → Combat → Setup Health And Sword In Open Scene.
/// </summary>
public static class CombatSceneSetup
{
    const string CombatConfigPath = "Assets/Data/CombatConfig.asset";

    /// <summary>
    /// Entrada del menú.
    /// </summary>
    [MenuItem("Tools/Combat/Setup Health And Sword In Open Scene")]
    public static void SetupFromMenu() => SetupScene();

    /// <summary>
    /// Añade Health a TargetTest y referencias de combate en Archangel.
    /// </summary>
    public static void SetupScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("CombatSceneSetup: skip while Play Mode is active.");
            return;
        }

        EnsureCombatConfig();

        var player = GameObject.Find("Archangel");
        var targetRoot = GameObject.Find("TargetTest");
        if (player == null || targetRoot == null)
        {
            Debug.LogWarning("CombatSceneSetup: need Archangel and TargetTest in scene.");
            return;
        }

        var health = targetRoot.GetComponent<Health>();
        if (health == null)
            health = targetRoot.AddComponent<Health>();

        var combatConfig = AssetDatabase.LoadAssetAtPath<CombatConfig>(CombatConfigPath);
        var attack = player.GetComponent<PlayerAttack>();
        if (attack == null)
            attack = player.AddComponent<PlayerAttack>();

        var attackSo = new SerializedObject(attack);
        attackSo.FindProperty("combatConfig").objectReferenceValue = combatConfig;
        attackSo.ApplyModifiedPropertiesWithoutUndo();

        var lockOn = player.GetComponent<PlayerLockOn>();
        var camera = Camera.main;
        if (lockOn != null && camera != null)
        {
            LockOnSceneSetup.SetupScene();
            EnsureHealthBar(lockOn, health, camera);
        }

        EditorUtility.SetDirty(player);
        EditorUtility.SetDirty(targetRoot);

        if (player.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("Combat wired (Health on TargetTest, CombatConfig on PlayerAttack, health bar UI).");
    }

    static void EnsureCombatConfig()
    {
        if (AssetDatabase.LoadAssetAtPath<CombatConfig>(CombatConfigPath) != null)
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");

        var config = ScriptableObject.CreateInstance<CombatConfig>();
        AssetDatabase.CreateAsset(config, CombatConfigPath);
        AssetDatabase.SaveAssets();
    }

    static void EnsureHealthBar(PlayerLockOn lockOn, Health health, Camera viewCamera)
    {
        var canvasGo = GameObject.Find("LockOnCanvas");
        if (canvasGo == null)
            return;

        var existing = canvasGo.GetComponentInChildren<EnemyHealthBarView>();
        if (existing != null)
        {
            var so = new SerializedObject(existing);
            so.FindProperty("playerLockOn").objectReferenceValue = lockOn;
            so.FindProperty("targetHealth").objectReferenceValue = health;
            so.ApplyModifiedPropertiesWithoutUndo();
            return;
        }

        var barRoot = new GameObject("EnemyHealthBar", typeof(RectTransform));
        barRoot.transform.SetParent(canvasGo.transform, false);

        var rootRect = barRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 1f);
        rootRect.anchorMax = new Vector2(0.5f, 1f);
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = new Vector2(0f, -24f);
        rootRect.sizeDelta = new Vector2(320f, 16f);

        var group = barRoot.AddComponent<CanvasGroup>();

        var bgGo = new GameObject("Background", typeof(RectTransform));
        bgGo.transform.SetParent(barRoot.transform, false);
        var bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImage = bgGo.AddComponent<Image>();
        bgImage.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        bgImage.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        bgImage.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(barRoot.transform, false);
        var fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fillRect.anchorMin = Vector2.zero;
        fillRect.pivot = new Vector2(0f, 0.5f);

        var fill = fillGo.AddComponent<Image>();
        fill.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        fill.color = new Color(0.85f, 0.1f, 0.1f, 1f);
        fill.raycastTarget = false;

        var trailConfig = HealthBarTrailConfig.LoadDefault();
        var trailColor = trailConfig != null
            ? trailConfig.TrailColor
            : new Color(0.92f, 0.92f, 0.95f, 1f);
        var trailRect = HealthBarTrail.EnsureChild(
            barRoot.transform,
            EnemyHealthBarView.GetOrCreateBarSprite(),
            trailColor);

        var view = barRoot.AddComponent<EnemyHealthBarView>();
        var viewSo = new SerializedObject(view);
        viewSo.FindProperty("playerLockOn").objectReferenceValue = lockOn;
        viewSo.FindProperty("targetHealth").objectReferenceValue = health;
        viewSo.FindProperty("fillRect").objectReferenceValue = fillRect;
        viewSo.FindProperty("trailRect").objectReferenceValue = trailRect;
        viewSo.FindProperty("canvasGroup").objectReferenceValue = group;
        viewSo.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
