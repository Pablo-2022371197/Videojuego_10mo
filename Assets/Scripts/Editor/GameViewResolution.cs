#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// En el Editor, <see cref="Screen.SetResolution"/> no cambia el Game view.
/// Este hook selecciona (o crea) un tamaño fijo para que Play Mode sí se vea.
/// </summary>
[InitializeOnLoad]
public static class GameViewResolution
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

    static readonly Assembly EditorAsm = typeof(UnityEditor.Editor).Assembly;

    static GameViewResolution()
    {
        GameSettings.DisplayApplied -= Apply;
        GameSettings.DisplayApplied += Apply;
    }

    /// <summary>
    /// Pone el Game view en width×height (resolución fija) y maximiza si se pidió pantalla completa.
    /// </summary>
    public static void Apply(int width, int height, bool fullscreen)
    {
        TryApply(width, height, fullscreen);
    }

    /// <summary>
    /// Igual que Apply, pero devuelve un diagnóstico.
    /// </summary>
    public static string TryApply(int width, int height, bool fullscreen)
    {
        try
        {
            var gameViewType = EditorAsm.GetType("UnityEditor.GameView");
            if (gameViewType == null)
                return "missing GameView type";

            var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
            if (gameView == null)
                return "missing GameView window";

            var index = FindOrAddSize(width, height);
            if (index < 0)
                return "size not found " + width + "x" + height;

            var callback = gameViewType.GetMethod("SizeSelectionCallback", All);
            if (callback != null)
                callback.Invoke(gameView, new object[] { index, null });
            else
            {
                var selected = gameViewType.GetProperty("selectedSizeIndex", All);
                if (selected != null && selected.CanWrite)
                    selected.SetValue(gameView, index, null);
            }

            gameView.maximized = fullscreen;
            gameView.Repaint();
            return "ok index=" + index + " " + Describe(gameViewType, gameView);
        }
        catch (Exception exception)
        {
            return "error " + exception.GetType().Name + ": " + exception.Message;
        }
    }

    static int FindOrAddSize(int width, int height)
    {
        var sizesType = EditorAsm.GetType("UnityEditor.GameViewSizes");
        var groupTypeEnum = EditorAsm.GetType("UnityEditor.GameViewSizeGroupType");
        var sizeType = EditorAsm.GetType("UnityEditor.GameViewSize");
        var sizeKindType = EditorAsm.GetType("UnityEditor.GameViewSizeType");
        if (sizesType == null || groupTypeEnum == null || sizeType == null || sizeKindType == null)
            return -1;

        var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var instance = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static);
        var sizes = instance != null ? instance.GetValue(null, null) : null;
        if (sizes == null)
            return -1;

        var currentGroupType = sizesType.GetProperty("currentGroupType", All);
        var groupType = currentGroupType != null
            ? currentGroupType.GetValue(sizes, null)
            : Enum.Parse(groupTypeEnum, "Standalone");

        var getGroup = sizesType.GetMethod("GetGroup", All);
        var group = getGroup != null ? getGroup.Invoke(sizes, new[] { groupType }) : null;
        if (group == null)
            return -1;

        var groupCls = group.GetType();
        var getCount = groupCls.GetMethod("GetTotalCount", All) ?? groupCls.GetMethod("GetCount", All);
        var getSize = groupCls.GetMethod("GetGameViewSize", All);
        if (getCount == null || getSize == null)
            return -1;

        var widthProp = sizeType.GetProperty("width", All);
        var heightProp = sizeType.GetProperty("height", All);
        var count = (int)getCount.Invoke(group, null);
        for (var i = 0; i < count; i++)
        {
            var existing = getSize.Invoke(group, new object[] { i });
            if (existing == null || widthProp == null || heightProp == null)
                continue;
            if ((int)widthProp.GetValue(existing, null) == width
                && (int)heightProp.GetValue(existing, null) == height)
                return i;
        }

        object created = null;
        var ctors = sizeType.GetConstructors(All);
        for (var c = 0; c < ctors.Length; c++)
        {
            var ps = ctors[c].GetParameters();
            if (ps.Length == 4
                && ps[0].ParameterType == sizeKindType
                && ps[1].ParameterType == typeof(int)
                && ps[2].ParameterType == typeof(int)
                && ps[3].ParameterType == typeof(string))
            {
                created = ctors[c].Invoke(new object[]
                {
                    Enum.Parse(sizeKindType, "FixedResolution"),
                    width,
                    height,
                    width + "x" + height
                });
                break;
            }
        }

        if (created == null)
            return -1;

        var add = groupCls.GetMethod("AddCustomSize", All);
        if (add == null)
            return -1;

        add.Invoke(group, new[] { created });
        return (int)getCount.Invoke(group, null) - 1;
    }

    static string Describe(Type gameViewType, EditorWindow gameView)
    {
        var selected = gameViewType.GetProperty("selectedSizeIndex", All);
        var target = gameViewType.GetProperty("targetSize", All);
        var current = gameViewType.GetProperty("currentGameViewSize", All);
        var selectedValue = selected != null ? selected.GetValue(gameView, null) : "n/a";
        var targetValue = target != null ? target.GetValue(gameView, null) : "n/a";
        var currentValue = current != null ? current.GetValue(gameView, null) : "n/a";
        return "selected=" + selectedValue + " target=" + targetValue + " current=" + currentValue;
    }
}
#endif
