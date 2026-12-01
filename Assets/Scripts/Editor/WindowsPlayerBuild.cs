using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ejecutable de Windows para probar el juego fuera del editor.
/// Solo menú y volcán. No es el paquete de la tienda.
/// </summary>
public static class WindowsPlayerBuild
{
    public const string ExeName = "proyecto_10mo.exe";

    [MenuItem("Build/Ejecutable de prueba")]
    public static void BuildFromMenu()
    {
        Run();
    }

    /// <summary>Encola el build en el siguiente tick del editor (no bloquea MCP).</summary>
    public static void Queue()
    {
        Directory.CreateDirectory(OutputFolder());
        WriteStatus("queued");
        EditorApplication.update -= StartQueued;
        EditorApplication.update += StartQueued;
    }

    static void StartQueued()
    {
        EditorApplication.update -= StartQueued;
        Run();
    }

    public static void BuildBatch()
    {
        var code = Run();
        EditorApplication.Exit(code);
    }

    /// <summary>Carpeta del exe: D:\ si existe, si no el perfil del usuario.</summary>
    public static string OutputFolder()
    {
        const string folderName = "LaMaldicionDelAngel";
        if (Directory.Exists(@"D:\"))
            return Path.Combine(@"D:\", folderName);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), folderName);
    }

    public static string StatusPath()
    {
        return Path.Combine(OutputFolder(), "build-status.txt");
    }

    public static int Run()
    {
        EditorSceneManager.SaveOpenScenes();

        var folder = OutputFolder();
        Directory.CreateDirectory(folder);
        var exe = Path.Combine(folder, ExeName);
        WriteStatus("started");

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

        var started = DateTime.UtcNow;
        var report = BuildPipeline.BuildPlayer(options);
        var seconds = (DateTime.UtcNow - started).TotalSeconds;
        if (report.summary.result != BuildResult.Succeeded)
        {
            WriteStatus("fail " + report.summary.result + " " + seconds.ToString("0") + "s");
            Debug.LogError("Build de prueba falló: " + report.summary.result + " en " + seconds.ToString("0") + " s");
            return 1;
        }

        WriteStatus("ok " + exe + " " + seconds.ToString("0") + "s " + report.summary.totalSize);
        Debug.Log("Ejecutable listo: " + exe + " (" + seconds.ToString("0") + " s, " + report.summary.totalSize + " bytes)");
        return 0;
    }

    static void WriteStatus(string text)
    {
        Directory.CreateDirectory(OutputFolder());
        File.WriteAllText(StatusPath(), DateTime.Now.ToString("HH:mm:ss") + " " + text);
    }
}
