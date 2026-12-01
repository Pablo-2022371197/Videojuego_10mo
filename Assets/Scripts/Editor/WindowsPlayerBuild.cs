using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Ejecutable de Windows para probar el juego fuera del editor.
/// Solo menú y volcán. No es el paquete de la tienda.
/// </summary>
public static class WindowsPlayerBuild
{
    [MenuItem("Build/Ejecutable de prueba")]
    public static void BuildFromMenu()
    {
        Run();
    }

    public static void BuildBatch()
    {
        var code = Run();
        EditorApplication.Exit(code);
    }

    static int Run()
    {
        var folder = @"D:\LaMaldicionDelAngel";
        Directory.CreateDirectory(folder);
        var exe = Path.Combine(folder, "proyecto_10mo.exe");

        var options = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Volcan.unity",
            },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Build de prueba falló: " + report.summary.result);
            return 1;
        }

        Debug.Log("Ejecutable listo: " + exe);
        return 0;
    }
}
