using UnityEngine;

/// <summary>
/// Carga en el player lo que el editor inyectaba con AssetDatabase:
/// mixer, tips y música de combate.
/// </summary>
public static class RuntimeContent
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var library = SfxLibrary.LoadDefault();
        LoadingTips.LoadDefault();
        if (library != null)
        {
            library.PreloadCombatMusic();
            HurtMusic.AssignClip(library.CombatMusic, library.MusicGroup, library.Mixer);
        }
    }
}
