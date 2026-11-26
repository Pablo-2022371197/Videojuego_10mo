#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Genera ImmortalDemonic.controller: idle (walk Alternate) en bucle y ataque one-shot que vuelve a idle.
/// Menú: Tools → Boss → Rebuild Animator Controller.
/// </summary>
public static class ImmortalDemonicControllerBuilder
{
    public const string GlbPath = "Assets/personajes/jefe/immortal_demonic_-_hots.glb";
    public const string ControllerPath = "Assets/personajes/jefe/ImmortalDemonic.controller";

    /// <summary>
    /// Entrada del menú: llama a <see cref="Rebuild"/>.
    /// </summary>
    [MenuItem("Tools/Boss/Rebuild Animator Controller")]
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
    /// Borra y recrea el controller: Idle en loop y Attack one-shot con vuelta a idle (0.15 s).
    /// </summary>
    public static AnimatorController Rebuild()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        var idleClip = PickClip(clips, preferWithout01: true, "walk", "Alternate");
        var attackClip = PickClip(clips, preferWithout01: true, "attack", "Alternate_full");

        if (idleClip == null)
        {
            Debug.LogError("ImmortalDemonicControllerBuilder: no hay clip idle (walk + Alternate) en " + GlbPath);
            return null;
        }

        if (attackClip == null)
        {
            Debug.LogError("ImmortalDemonicControllerBuilder: no hay clip attack Alternate_full en " + GlbPath);
            return null;
        }

        var idleSettings = AnimationUtility.GetAnimationClipSettings(idleClip);
        idleSettings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(idleClip, idleSettings);
        EditorUtility.SetDirty(idleClip);

        var attackSettings = AnimationUtility.GetAnimationClipSettings(attackClip);
        attackSettings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(attackClip, attackSettings);
        EditorUtility.SetDirty(attackClip);

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState(BossAttack.IdleStateName);
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        var attackState = sm.AddState(BossAttack.AttackStateName);
        attackState.motion = attackClip;
        attackState.speed = 0.8f;

        var back = attackState.AddTransition(idleState);
        back.hasExitTime = true;
        back.exitTime = 1f;
        back.duration = 0.15f;
        back.hasFixedDuration = true;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log(
            "ImmortalDemonicControllerBuilder: " + ControllerPath +
            " idle='" + idleClip.name + "' attack='" + attackClip.name + "'.");
        return controller;
    }

    /// <summary>
    /// Elige el clip cuyos tokens aparecen en el nombre. Prefiere el que no contiene "01".
    /// </summary>
    static AnimationClip PickClip(AnimationClip[] clips, bool preferWithout01, params string[] tokens)
    {
        AnimationClip preferred = null;
        AnimationClip fallback = null;
        for (var i = 0; i < clips.Length; i++)
        {
            var clip = clips[i];
            var name = clip.name;
            var match = true;
            for (var t = 0; t < tokens.Length; t++)
            {
                if (name.IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) < 0)
                {
                    match = false;
                    break;
                }
            }

            if (!match)
                continue;

            fallback ??= clip;
            if (preferWithout01 && name.IndexOf("01", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            preferred = clip;
        }

        return preferred != null ? preferred : fallback;
    }
}
#endif
