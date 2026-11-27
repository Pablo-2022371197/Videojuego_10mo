#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Genera ImmortalDemonic.controller: idle (walk Alternate) y CloseAttack01/02/03 one-shot de vuelta a idle.
/// Menú: Tools → Boss → Rebuild Animator Controller.
/// </summary>
public static class ImmortalDemonicControllerBuilder
{
    public const string GlbPath = "Assets/personajes/jefe/immortal_demonic_-_hots.glb";
    public const string ControllerPath = "Assets/personajes/jefe/ImmortalDemonic.controller";
    const float AttackStateSpeed = 0.8f;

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
    /// Borra y recrea el controller: Idle en loop y tres CloseAttack one-shot con vuelta a idle (0.15 s).
    /// </summary>
    public static AnimatorController Rebuild()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        var idleClip = PickClip(clips, preferWithout01: true, "walk", "Alternate");
        var close01 = PickClip(clips, preferWithout01: true, "attack", "Alternate_full");
        var close02 = PickClip(clips, preferWithout01: false, "attack", "Alternate 01");
        var close03 = PickClip(clips, preferWithout01: true, "Spell A Alternate");

        if (idleClip == null)
        {
            Debug.LogError("ImmortalDemonicControllerBuilder: no hay clip idle (walk + Alternate) en " + GlbPath);
            return null;
        }

        if (close01 == null || close02 == null || close03 == null)
        {
            Debug.LogError(
                "ImmortalDemonicControllerBuilder: faltan clips de CloseAttack en " + GlbPath +
                " 01=" + (close01 != null ? close01.name : "null") +
                " 02=" + (close02 != null ? close02.name : "null") +
                " 03=" + (close03 != null ? close03.name : "null"));
            return null;
        }

        SetLoop(idleClip, true);
        SetLoop(close01, false);
        SetLoop(close02, false);
        SetLoop(close03, false);

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState(BossAttack.IdleStateName, new Vector3(200f, 0f, 0f));
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AddAttackState(sm, idleState, BossAttack.CloseAttack01StateName, close01, new Vector3(200f, 80f, 0f));
        AddAttackState(sm, idleState, BossAttack.CloseAttack02StateName, close02, new Vector3(200f, 160f, 0f));
        AddAttackState(sm, idleState, BossAttack.CloseAttack03StateName, close03, new Vector3(200f, 240f, 0f));

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log(
            "ImmortalDemonicControllerBuilder: " + ControllerPath +
            " idle='" + idleClip.name +
            "' CloseAttack01='" + close01.name +
            "' CloseAttack02='" + close02.name +
            "' CloseAttack03='" + close03.name + "'.");
        return controller;
    }

    /// <summary>
    /// Estado one-shot a 0.8× que vuelve a idle al terminar el clip.
    /// </summary>
    static void AddAttackState(
        AnimatorStateMachine stateMachine,
        AnimatorState idleState,
        string stateName,
        AnimationClip clip,
        Vector3 position)
    {
        var state = stateMachine.AddState(stateName, position);
        state.motion = clip;
        state.speed = AttackStateSpeed;

        var back = state.AddTransition(idleState);
        back.hasExitTime = true;
        back.exitTime = 1f;
        back.duration = 0.15f;
        back.hasFixedDuration = true;
    }

    /// <summary>
    /// Marca el clip como loop o one-shot.
    /// </summary>
    static void SetLoop(AnimationClip clip, bool loop)
    {
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
    }

    /// <summary>
    /// Elige el clip cuyos tokens aparecen en el nombre. Prefiere el que no contiene "01" si se pide.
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
