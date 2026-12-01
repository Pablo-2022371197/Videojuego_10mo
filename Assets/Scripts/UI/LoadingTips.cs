using System;
using UnityEngine;

/// <summary>
/// Banco de tips de carga. Instancia: <c>Assets/Resources/LoadingTips.asset</c>.
/// </summary>
[CreateAssetMenu(fileName = "LoadingTips", menuName = "UI/Loading Tips")]
public sealed class LoadingTips : ScriptableObject
{
    public const string DefaultAssetPath = "Assets/Resources/LoadingTips.asset";
    public const string ResourcesName = "LoadingTips";

    static LoadingTips _cached;
    static int _lastIndex = -1;

    [Serializable]
    public struct Entry
    {
        public string title;
        [TextArea(3, 8)] public string body;
    }

    [SerializeField] Entry[] entries = Array.Empty<Entry>();

    public static LoadingTips LoadDefault()
    {
        if (_cached != null)
            return _cached;

        _cached = Resources.Load<LoadingTips>(ResourcesName);
        if (_cached != null)
            return _cached;

        var loaded = Resources.FindObjectsOfTypeAll<LoadingTips>();
        for (var i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null)
            {
                _cached = loaded[i];
                return _cached;
            }
        }

        return null;
    }

    public static void Register(LoadingTips tips)
    {
        _cached = tips;
    }

    public bool TryPick(out Entry entry)
    {
        entry = default;
        if (entries == null || entries.Length == 0)
            return false;

        var filled = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(entries[i].title) && !string.IsNullOrWhiteSpace(entries[i].body))
                filled++;
        }

        if (filled == 0)
            return false;

        var pick = UnityEngine.Random.Range(0, filled);
        if (filled > 1 && pick == _lastIndex)
            pick = (pick + 1) % filled;

        var seen = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(entries[i].title) || string.IsNullOrWhiteSpace(entries[i].body))
                continue;
            if (seen == pick)
            {
                _lastIndex = pick;
                entry = entries[i];
                return true;
            }

            seen++;
        }

        return false;
    }
}
