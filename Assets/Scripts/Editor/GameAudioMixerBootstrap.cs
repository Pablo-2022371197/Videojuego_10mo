#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Crea el mixer (grupos Master / Music / SFX / Thunder / UI) y el asset SfxLibrary si faltan.
/// </summary>
[InitializeOnLoad]
public static class GameAudioMixerBootstrap
{
    public const string MixerPath = "Assets/Audio/GameAudioMixer.mixer";
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static readonly Assembly EditorAsm = typeof(Editor).Assembly;

    static GameAudioMixerBootstrap()
    {
        EditorApplication.delayCall += EnsureAssets;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode
            || change == PlayModeStateChange.EnteredEditMode)
            SfxLibrary.Register(AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibrary.DefaultAssetPath));
    }

    [MenuItem("Tools/Audio/Ensure Mixer And Sfx Library")]
    public static void EnsureAssetsMenu()
    {
        EnsureAssets();
    }

    public static void EnsureAssets()
    {
        EnsureFolders();
        EnsureMixer();
        EnsureMixerEffects();
        EnsureMusicUpdateMode();
        EnsureLibrary();
        SfxLibrary.Register(AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibrary.DefaultAssetPath));
        var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibrary.DefaultAssetPath);
        var music = AssetDatabase.LoadAssetAtPath<AudioClip>(HurtMusic.MusicAssetPath);
        if (library != null && music != null)
            HurtMusic.AssignClip(music, library.MusicGroup, library.Mixer);
        LoadingTips.Register(AssetDatabase.LoadAssetAtPath<LoadingTips>(LoadingTips.DefaultAssetPath));
    }

    static void EnsureFolders()
    {
        CreateFolder("Assets/Audio");
        CreateFolder("Assets/Audio/SFX");
        CreateFolder("Assets/Audio/SFX/Player");
        CreateFolder("Assets/Audio/SFX/Enemies");
        CreateFolder("Assets/Audio/SFX/UI");
        CreateFolder("Assets/Audio/SFX/Ambient");
        CreateFolder("Assets/Audio/Music");
        CreateFolder("Assets/Scripts/Audio");
    }

    static void CreateFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
            return;
        AssetDatabase.CreateFolder(parent, name);
    }

    static void EnsureMixer()
    {
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) != null)
            return;

        var tCtl = Type("UnityEditor.Audio.AudioMixerController");
        var tGroup = Type("UnityEditor.Audio.AudioMixerGroupController");
        var tPath = Type("UnityEditor.Audio.AudioGroupParameterPath");
        var ctl = Method(tCtl, "CreateMixerControllerAtPath").Invoke(null, new object[] { MixerPath });
        var master = Prop(tCtl, "masterGroup").GetValue(ctl);

        var created = new Dictionary<string, object> { { "Master", master } };
        foreach (var name in new[] { "Music", "SFX", "UI" })
        {
            var group = Method(tCtl, "CreateNewGroup").Invoke(ctl, new object[] { name, false });
            Method(tCtl, "AddChildToParent").Invoke(ctl, new object[] { group, master });
            created[name] = group;
        }

        var ctor = tPath.GetConstructors(All).First(c => c.GetParameters().Length == 2);
        var guidToName = new Dictionary<string, string>();
        foreach (var kv in created)
        {
            var guid = Method(tGroup, "GetGUIDForVolume").Invoke(kv.Value, null);
            Method(tCtl, "AddExposedParameter").Invoke(ctl, new object[] { ctor.Invoke(new object[] { kv.Value, guid }) });
            guidToName[guid.ToString()] = kv.Key + "Vol";
        }

        var pExposed = Prop(tCtl, "exposedParameters");
        var arr = (Array)pExposed.GetValue(ctl);
        var tEp = arr.GetType().GetElementType();
        var fName = tEp.GetField("name", All);
        var fGuid = tEp.GetField("guid", All);
        for (var i = 0; i < arr.Length; i++)
        {
            var boxed = arr.GetValue(i);
            var guid = fGuid.GetValue(boxed).ToString();
            if (guidToName.TryGetValue(guid, out var n))
            {
                fName.SetValue(boxed, n);
                arr.SetValue(boxed, i);
            }
        }

        pExposed.SetValue(ctl, arr);
        Method(tCtl, "OnChangedExposedParameter").Invoke(ctl, null);

        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MixerPath))
            EditorUtility.SetDirty(o);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
    }

    static void EnsureThunderGroup()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null)
            return;
        if (FindGroupExact(mixer, "Thunder") != null)
            return;

        var sfx = FindGroupExact(mixer, "SFX");
        if (sfx == null)
            return;

        var tCtl = Type("UnityEditor.Audio.AudioMixerController");
        var group = Method(tCtl, "CreateNewGroup").Invoke(mixer, new object[] { "Thunder", false });
        Method(tCtl, "AddChildToParent").Invoke(mixer, new object[] { group, sfx });
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MixerPath))
            EditorUtility.SetDirty(o);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
    }

    static void EnsureMixerEffects()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null)
            return;

        try
        {
            EnsureMixerEffects(mixer);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("GameAudioMixerBootstrap: mixer effects skipped. " + ex.Message);
        }
    }

    static void EnsureMixerEffects(AudioMixer mixer)
    {
        var tGroup = Type("UnityEditor.Audio.AudioMixerGroupController");
        var tFx = Type("UnityEditor.Audio.AudioMixerEffectController");
        var effectsProp = tGroup.GetProperty("effects", All) ?? tGroup.GetProperty("Effects", All);
        var nameProp = tFx.GetProperty("effectName", All) ?? tFx.GetProperty("EffectName", All);
        if (effectsProp == null || nameProp == null)
            return;

        var bypassProp = tFx.GetProperty("bypass", All) ?? tFx.GetProperty("Bypass", All);
        var bypassField = tFx.GetField("m_Bypass", All) ?? tFx.GetField("bypass", All);
        var groups = mixer.FindMatchingGroups(string.Empty);
        if (groups == null)
            return;

        var bypassed = false;
        for (var g = 0; g < groups.Length; g++)
        {
            var effects = effectsProp.GetValue(groups[g]) as Array;
            if (effects == null)
                continue;
            for (var i = 0; i < effects.Length; i++)
            {
                var fx = effects.GetValue(i);
                if (fx == null)
                    continue;
                var name = nameProp.GetValue(fx) as string;
                if (name != "SFX Reverb" && name != "Compressor" && name != "Pitch Shifter")
                    continue;
                if (bypassProp != null)
                    bypassProp.SetValue(fx, true);
                else if (bypassField != null)
                    bypassField.SetValue(fx, true);
                bypassed = true;
            }
        }

        if (!bypassed)
            return;

        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MixerPath))
            EditorUtility.SetDirty(o);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
    }

    struct EffectSpec
    {
        public readonly string Name;
        public readonly int Index;
        public readonly Dictionary<string, float> Parameters;

        public EffectSpec(string name, int index, Dictionary<string, float> parameters)
        {
            Name = name;
            Index = index;
            Parameters = parameters;
        }
    }

    static bool EnsureGroupEffects(
        AudioMixer mixer,
        Type tGroup,
        Type tFx,
        Type tSnap,
        PropertyInfo effectsProp,
        PropertyInfo nameProp,
        object snapshot,
        string groupName,
        params EffectSpec[] specs)
    {
        var group = FindGroupExact(mixer, groupName);
        if (group == null)
            return false;
        var inserted = false;
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var effect = FindEffect(effectsProp, nameProp, group, spec.Name);
            if (effect == null)
            {
                effect = CreateEffect(tFx, mixer, spec.Name);
                InsertEffectAt(effectsProp, tFx, group, effect, spec.Index);
                inserted = true;
            }

            if (effect == null || snapshot == null)
                continue;

            ApplyEffectParameters(mixer, tFx, tSnap, effect, snapshot, spec.Parameters);
        }

        return inserted;
    }

    static object ReadMember(object obj, params string[] names)
    {
        var type = obj.GetType();
        for (var i = 0; i < names.Length; i++)
        {
            var prop = type.GetProperty(names[i], All);
            if (prop != null)
            {
                var value = prop.GetValue(obj);
                if (value != null)
                    return value;
            }

            var field = type.GetField(names[i], All);
            if (field != null)
            {
                var value = field.GetValue(obj);
                if (value != null)
                    return value;
            }
        }

        return null;
    }

    static void InsertEffectAt(PropertyInfo effectsProp, Type tFx, object group, object effect, int index)
    {
        var current = effectsProp.GetValue(group) as Array;
        var count = current != null ? current.Length : 0;
        var clamped = Mathf.Clamp(index, 0, count);
        var next = Array.CreateInstance(tFx, count + 1);
        var di = 0;
        for (var i = 0; i < count; i++)
        {
            if (di == clamped)
            {
                next.SetValue(effect, di);
                di++;
            }

            next.SetValue(current.GetValue(i), di);
            di++;
        }

        if (di < next.Length)
            next.SetValue(effect, di);
        effectsProp.SetValue(group, next);
    }

    static object CreateEffect(Type tFx, AudioMixer mixer, string effectName)
    {
        var ctor = tFx.GetConstructor(All, null, new[] { typeof(string) }, null)
            ?? throw new MissingMethodException(tFx.FullName, ".ctor(string)");
        var effect = ctor.Invoke(new object[] { effectName });
        var asset = (UnityEngine.Object)effect;
        asset.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
        AssetDatabase.AddObjectToAsset(asset, mixer);
        tFx.GetMethod("PreallocateGUIDs", All)?.Invoke(effect, null);
        return effect;
    }

    static object FindEffect(PropertyInfo effectsProp, PropertyInfo nameProp, object group, string effectName)
    {
        var effects = effectsProp.GetValue(group) as Array;
        if (effects == null)
            return null;
        for (var i = 0; i < effects.Length; i++)
        {
            var fx = effects.GetValue(i);
            if (fx == null)
                continue;
            var name = nameProp.GetValue(fx) as string;
            if (string.Equals(name, effectName, StringComparison.Ordinal))
                return fx;
        }

        return null;
    }

    static void ApplyEffectParameters(
        AudioMixer mixer,
        Type tFx,
        Type tSnap,
        object effect,
        object snapshot,
        Dictionary<string, float> parameters)
    {
        var setNamed = tFx.GetMethod("SetValueForParameter", All)
            ?? tFx.GetMethod("SetValue", All);
        foreach (var kv in parameters)
        {
            if (TrySetNamed(setNamed, mixer, snapshot, effect, kv.Key, kv.Value))
                continue;
            TrySetByGuid(mixer, tFx, tSnap, effect, snapshot, kv.Key, kv.Value);
        }
    }

    static bool TrySetNamed(MethodInfo setNamed, AudioMixer mixer, object snapshot, object effect, string name, float value)
    {
        if (setNamed == null)
            return false;
        var args = setNamed.GetParameters();
        try
        {
            if (args.Length == 4)
            {
                setNamed.Invoke(effect, new object[] { mixer, snapshot, name, value });
                return true;
            }

            if (args.Length == 3)
            {
                setNamed.Invoke(effect, new object[] { snapshot, name, value });
                return true;
            }
        }
        catch (TargetInvocationException)
        {
            return false;
        }

        return false;
    }

    static void TrySetByGuid(
        AudioMixer mixer,
        Type tFx,
        Type tSnap,
        object effect,
        object snapshot,
        string parameterName,
        float value)
    {
        var guidMethod = tFx.GetMethod("GetGUIDForParameter", All)
            ?? tFx.GetMethod("GetGUIDForMixLevel", All);
        if (guidMethod == null)
            return;

        object guid;
        try
        {
            guid = guidMethod.GetParameters().Length == 1
                ? guidMethod.Invoke(effect, new object[] { parameterName })
                : guidMethod.Invoke(effect, null);
        }
        catch (TargetInvocationException)
        {
            return;
        }

        var setSnap = tSnap.GetMethod("SetValue", All);
        if (setSnap == null || guid == null)
            return;
        try
        {
            if (setSnap.GetParameters().Length == 2)
                setSnap.Invoke(snapshot, new object[] { guid, value });
        }
        catch (TargetInvocationException)
        {
        }
    }

    static void EnsureLibrary()
    {
        var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibrary.DefaultAssetPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SfxLibrary>();
            AssetDatabase.CreateAsset(library, SfxLibrary.DefaultAssetPath);
        }

        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        var so = new SerializedObject(library);
        if (mixer != null)
        {
            so.FindProperty("mixer").objectReferenceValue = mixer;
            AssignGroup(so, "sfxGroup", mixer, "SFX");
            AssignGroup(so, "thunderGroup", mixer, "Thunder");
            AssignGroup(so, "uiGroup", mixer, "UI");
            AssignGroup(so, "musicGroup", mixer, "Music");
            mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;
        }

        AssignClip(so, "swordWhoosh", "Assets/Audio/SFX/Player/sword_whoosh.wav");
        AssignClip(so, "swordWall", "Assets/Audio/SFX/Player/sword_wall.wav");
        AssignClip(so, "swordFlesh", "Assets/Audio/SFX/Player/sword_flesh.wav");
        AssignClip(so, "playerHurt", "Assets/Audio/SFX/Player/player_hurt.wav");
        AssignClip(so, "dodge", "Assets/Audio/SFX/Player/dodge.wav");
        AssignClip(so, "healUse", "Assets/Audio/SFX/Player/heal_use.wav");
        AssignClip(so, "healPickup", "Assets/Audio/SFX/Player/heal_pickup.wav");
        AssignClip(so, "playerDeath", "Assets/Audio/SFX/Player/player_death.wav");
        AssignClip(so, "thunderNear01", "Assets/Audio/SFX/Ambient/thunder_near_01.wav");
        AssignClip(so, "thunderNear02", "Assets/Audio/SFX/Ambient/thunder_near_02.wav");
        AssignClip(so, "thunderFar01", "Assets/Audio/SFX/Ambient/thunder_far_01.wav");
        AssignClip(so, "thunderFar02", "Assets/Audio/SFX/Ambient/thunder_far_02.wav");
        AssignClip(so, "duendeDeath", "Assets/Audio/SFX/Enemies/duende_death.wav");
        AssignClip(so, "duendeHurt", "Assets/Audio/SFX/Enemies/duende_hurt.wav");
        AssignClip(so, "duendeWhoosh", "Assets/Audio/SFX/Enemies/duende_whoosh.wav");
        AssignClip(so, "bossAggro", "Assets/Audio/SFX/Enemies/boss_aggro.wav");
        AssignClip(so, "bossWhoosh", "Assets/Audio/SFX/Enemies/boss_whoosh.wav");
        AssignClip(so, "bossSlam", "Assets/Audio/SFX/Enemies/boss_slam.wav");
        AssignClip(so, "bossHurt", "Assets/Audio/SFX/Enemies/boss_hurt.wav");
        AssignClip(so, "bossDeath", "Assets/Audio/SFX/Enemies/boss_death.wav");
        AssignClip(so, "uiHover", "Assets/Audio/SFX/UI/ui_hover.wav");
        AssignClip(so, "uiClick", "Assets/Audio/SFX/UI/ui_click.wav");
        AssignClip(so, "lockOn", "Assets/Audio/SFX/UI/lock_on.wav");
        AssignClip(so, "combatMusic", HurtMusic.MusicAssetPath);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
    }

    static void AssignClip(SerializedObject so, string field, string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
            return;
        so.FindProperty(field).objectReferenceValue = clip;
    }

    static void EnsureMusicUpdateMode()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null)
            return;
        mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;
        EditorUtility.SetDirty(mixer);
    }

    static void AssignGroup(SerializedObject so, string field, AudioMixer mixer, string groupName)
    {
        var group = FindGroupExact(mixer, groupName);
        if (group == null)
            return;
        so.FindProperty(field).objectReferenceValue = group;
    }

    static AudioMixerGroup FindGroupExact(AudioMixer mixer, string groupName)
    {
        var groups = mixer.FindMatchingGroups(groupName);
        if (groups == null || groups.Length == 0)
            return null;
        for (var i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null && groups[i].name == groupName)
                return groups[i];
        }

        return groups[0];
    }

    static bool ExposeThunderPitch(AudioMixer mixer)
    {
        try
        {
            var thunder = FindGroupExact(mixer, "Thunder");
            if (thunder == null)
                return false;

            var tCtl = Type("UnityEditor.Audio.AudioMixerController");
            if (HasExposedName(mixer, tCtl, "ThunderPitch"))
                return false;

            var tFx = Type("UnityEditor.Audio.AudioMixerEffectController");
            var tGroup = Type("UnityEditor.Audio.AudioMixerGroupController");
            var tPath = EditorAsm.GetType("UnityEditor.Audio.AudioEffectParameterPath");
            if (tPath == null)
                return false;

            var effectsProp = tGroup.GetProperty("effects", All) ?? tGroup.GetProperty("Effects", All);
            var nameProp = tFx.GetProperty("effectName", All) ?? tFx.GetProperty("EffectName", All);
            var effect = FindEffect(effectsProp, nameProp, thunder, "Pitch Shifter");
            if (effect == null)
                return false;

            var guidMethod = tFx.GetMethod("GetGUIDForParameter", All);
            if (guidMethod == null)
                return false;

            var guid = guidMethod.GetParameters().Length == 1
                ? guidMethod.Invoke(effect, new object[] { "Pitch" })
                : guidMethod.Invoke(effect, null);
            if (guid == null)
                return false;

            var ctor = tPath.GetConstructors(All).FirstOrDefault(c => c.GetParameters().Length == 3);
            if (ctor == null)
                return false;

            Method(tCtl, "AddExposedParameter").Invoke(mixer, new object[] { ctor.Invoke(new object[] { thunder, effect, guid }) });
            RenameExposed(mixer, tCtl, guid.ToString(), "ThunderPitch");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("GameAudioMixerBootstrap: ThunderPitch expose skipped. " + ex.Message);
            return false;
        }
    }

    static bool HasExposedName(object ctl, Type tCtl, string name)
    {
        var arr = (Array)Prop(tCtl, "exposedParameters").GetValue(ctl);
        if (arr == null)
            return false;
        var fName = arr.GetType().GetElementType().GetField("name", All);
        for (var i = 0; i < arr.Length; i++)
        {
            var boxed = arr.GetValue(i);
            if (string.Equals(fName.GetValue(boxed) as string, name, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    static void RenameExposed(object ctl, Type tCtl, string guid, string name)
    {
        var pExposed = Prop(tCtl, "exposedParameters");
        var arr = (Array)pExposed.GetValue(ctl);
        var tEp = arr.GetType().GetElementType();
        var fName = tEp.GetField("name", All);
        var fGuid = tEp.GetField("guid", All);
        for (var i = 0; i < arr.Length; i++)
        {
            var boxed = arr.GetValue(i);
            if (!string.Equals(fGuid.GetValue(boxed).ToString(), guid, StringComparison.OrdinalIgnoreCase))
                continue;
            fName.SetValue(boxed, name);
            arr.SetValue(boxed, i);
        }

        pExposed.SetValue(ctl, arr);
        Method(tCtl, "OnChangedExposedParameter").Invoke(ctl, null);
    }

    static Type Type(string name) =>
        EditorAsm.GetType(name) ?? throw new MissingMemberException(name);

    static MethodInfo Method(Type type, string name)
    {
        var method = type.GetMethods(All).FirstOrDefault(m => m.Name == name);
        return method ?? throw new MissingMethodException(type.FullName, name);
    }

    static PropertyInfo Prop(Type type, string name) =>
        type.GetProperty(name, All) ?? throw new MissingMemberException(type.FullName, name);
}
#endif
