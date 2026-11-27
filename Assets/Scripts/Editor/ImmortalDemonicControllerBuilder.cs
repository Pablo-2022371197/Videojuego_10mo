#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Genera ImmortalDemonic.controller: Idle / WalkBack / WalkForward y CloseAttack01/02/03 + FarAttack01.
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
    /// Borra y recrea el controller: locomoción en loop y ataques one-shot con vuelta a idle (0.15 s).
    /// </summary>
    public static AnimatorController Rebuild()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        var idleClip = PickClip(clips, preferWithout01: true, "Stand Work");
        var walkBack = PickClip(clips, preferWithout01: true, "Stand Alternate");
        var walkForward = PickClip(clips, preferWithout01: true, "walk", "Alternate");
        var close01 = PickClip(clips, preferWithout01: true, "attack", "Alternate_full");
        var close02 = PickClip(clips, preferWithout01: false, "attack", "Alternate 01");
        var close03 = PickClip(clips, preferWithout01: true, "Spell A Alternate");

        if (idleClip == null || walkBack == null || walkForward == null)
        {
            Debug.LogError(
                "ImmortalDemonicControllerBuilder: faltan clips de locomoción en " + GlbPath +
                " idle=" + ClipName(idleClip) +
                " WalkBack=" + ClipName(walkBack) +
                " WalkForward=" + ClipName(walkForward));
            return null;
        }

        if (close01 == null || close02 == null || close03 == null)
        {
            Debug.LogError(
                "ImmortalDemonicControllerBuilder: faltan clips de CloseAttack en " + GlbPath +
                " 01=" + ClipName(close01) +
                " 02=" + ClipName(close02) +
                " 03=" + ClipName(close03));
            return null;
        }

        SetLoop(idleClip, true);
        SetLoop(walkBack, true);
        SetLoop(walkForward, true);
        SetLoop(close01, false);
        SetLoop(close02, false);
        SetLoop(close03, false);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        else
            ClearStateMachine(controller.layers[0].stateMachine);

        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState(BossAttack.IdleStateName, new Vector3(200f, 0f, 0f));
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        var walkBackState = sm.AddState(BossMotor.WalkBackStateName, new Vector3(0f, 80f, 0f));
        walkBackState.motion = walkBack;

        var walkForwardState = sm.AddState(BossMotor.WalkForwardStateName, new Vector3(400f, 0f, 0f));
        walkForwardState.motion = walkForward;

        AddAttackState(sm, idleState, BossAttack.CloseAttack01StateName, close01, new Vector3(200f, 80f, 0f));
        AddAttackState(sm, idleState, BossAttack.CloseAttack02StateName, close02, new Vector3(200f, 160f, 0f));
        AddAttackState(sm, idleState, BossAttack.CloseAttack03StateName, close03, new Vector3(200f, 240f, 0f));
        AddAttackState(sm, idleState, BossAttack.FarAttack01StateName, close02, new Vector3(400f, 160f, 0f));

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log(
            "ImmortalDemonicControllerBuilder: " + ControllerPath +
            " idle='" + idleClip.name +
            "' WalkBack='" + walkBack.name +
            "' WalkForward='" + walkForward.name +
            "' CloseAttack01='" + close01.name +
            "' CloseAttack02='" + close02.name +
            "' CloseAttack03='" + close03.name +
            "' FarAttack01='" + close02.name + "'.");
        return controller;
    }

    /// <summary>
    /// Quita estados y transiciones Any para rellenar el controller sin cambiar el GUID.
    /// </summary>
    static void ClearStateMachine(AnimatorStateMachine stateMachine)
    {
        var any = stateMachine.anyStateTransitions;
        for (var i = any.Length - 1; i >= 0; i--)
            stateMachine.RemoveAnyStateTransition(any[i]);

        var states = stateMachine.states;
        for (var i = states.Length - 1; i >= 0; i--)
            stateMachine.RemoveState(states[i].state);

        stateMachine.defaultState = null;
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
    /// Nombre del clip o "null".
    /// </summary>
    static string ClipName(AnimationClip clip) => clip != null ? clip.name : "null";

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
