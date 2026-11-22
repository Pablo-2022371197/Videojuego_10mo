#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Genera Archangel_Preview.controller: idle en bucle + un estado por clip 0-9 que vuelve a idle.
/// Menú: Tools → Archangel → Rebuild Preview Controller.
/// </summary>
public static class ArchangelPreviewControllerBuilder
{
    const string FbxPath =
        "Assets/personajes/protagonista/source/archangel high/archangel high/Archangel (merge).fbx";

    const string ControllerPath = "Assets/personajes/protagonista/Archangel_Preview.controller";

    const string IdleName = "archangel_stand";
    const string DieName = "archangel_die";

    static readonly string[] HotkeyStates =
    {
        "archangel_lobbyStand00",
        "archangel_lobbyStand01",
        "archangel_lobbyIntro",
        "archangel_attack00",
        "archangel_attack01",
        "archangel_actveSkill",
        "archangel_actveSkill_return",
        "archangel_hit",
        "archangel_die",
        "archangel_stun",
    };

    /// <summary>
    /// Entrada del menú: llama a <see cref="Rebuild"/>.
    /// </summary>
    [MenuItem("Tools/Archangel/Rebuild Preview Controller")]
    public static void RebuildFromMenu() => Rebuild();

    /// <summary>
    /// Al cargar el editor, crea el controller si aún no existe.
    /// </summary>
    [InitializeOnLoadMethod]
    static void EnsureControllerOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null)
                Rebuild();
        };
    }

    /// <summary>
    /// Borra y recrea el controller: idle en loop y transiciones de salida (0.15 s) desde cada clip one-shot excepto die.
    /// </summary>
    public static void Rebuild()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToDictionary(c => c.name, c => c);

        if (!clips.TryGetValue(IdleName, out var idleClip))
        {
            Debug.LogError($"Missing idle clip '{IdleName}' on {FbxPath}");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;

        var idleSettings = AnimationUtility.GetAnimationClipSettings(idleClip);
        idleSettings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(idleClip, idleSettings);
        EditorUtility.SetDirty(idleClip);

        var idleState = sm.AddState(IdleName);
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        foreach (var stateName in HotkeyStates)
        {
            if (!clips.TryGetValue(stateName, out var clip))
            {
                Debug.LogWarning($"Missing clip '{stateName}' on {FbxPath}");
                continue;
            }

            var state = sm.AddState(stateName);
            state.motion = clip;

            // Die se queda en el último frame; el resto vuelve a idle.
            if (stateName == DieName)
                continue;

            var back = state.AddTransition(idleState);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.15f;
            back.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"Rebuilt {ControllerPath}");
    }
}
#endif
