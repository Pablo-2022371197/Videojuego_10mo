using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Baja solo el pack del volcán en WebGL (override de plataforma).
/// Standalone / Default no se tocan: el .exe sigue en alta.
/// </summary>
public static class WebGLVolcanoQuality
{
    const string WebTarget = "WebGL";
    const int ColorMax = 1024;
    const int HdrMax = 256;

    static readonly string[] Folders =
    {
        "Assets/BK/PureNature_Volcano",
        "Assets/Scenes/Volcan",
    };

    [MenuItem("Build/WebGL bajar calidad del volcán")]
    public static void ApplyFromMenu()
    {
        var n = Apply();
        Debug.Log("WebGLVolcanoQuality: " + n + " texturas con override WebGL.");
    }

    /// <summary>Devuelve cuántos .meta de textura se cambiaron.</summary>
    public static int Apply()
    {
        var paths = new List<string>();
        for (var i = 0; i < Folders.Length; i++)
        {
            if (!AssetDatabase.IsValidFolder(Folders[i]))
                continue;
            var guids = AssetDatabase.FindAssets("t:Texture", new[] { Folders[i] });
            for (var g = 0; g < guids.Length; g++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }
        }

        var changed = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            for (var i = 0; i < paths.Count; i++)
            {
                if (ApplyTo(paths[i]))
                    changed++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return changed;
    }

    static bool ApplyTo(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return false;

        var max = UsesHdrBudget(importer) ? HdrMax : ColorMax;
        var web = importer.GetPlatformTextureSettings(WebTarget);
        if (web.overridden && web.maxTextureSize == max && web.textureCompression == TextureImporterCompression.Compressed)
            return false;

        web.name = WebTarget;
        web.overridden = true;
        web.maxTextureSize = max;
        web.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
        web.format = TextureImporterFormat.Automatic;
        web.textureCompression = TextureImporterCompression.Compressed;
        web.compressionQuality = 50;
        web.crunchedCompression = false;
        importer.SetPlatformTextureSettings(web);
        EditorUtility.SetDirty(importer);
        AssetDatabase.WriteImportSettingsIfDirty(path);
        return true;
    }

    static bool UsesHdrBudget(TextureImporter importer)
    {
        if (importer.textureShape == TextureImporterShape.TextureCube)
            return true;

        var path = importer.assetPath;
        if (string.IsNullOrEmpty(path))
            return false;
        return path.EndsWith(".exr", System.StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".hdr", System.StringComparison.OrdinalIgnoreCase);
    }
}
