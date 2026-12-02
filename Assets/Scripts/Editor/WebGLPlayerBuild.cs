using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Build WebGL de clase: menú + volcán (texturas Web en baja) + trailer. Unity Play corta en 1 GB.
/// Switch Platform recarga el dominio; el build sigue solo si hay flag.
/// </summary>
[InitializeOnLoad]
public static class WebGLPlayerBuild
{
    const string ContinueSessionKey = "WebGLPlayerBuild.ContinueBuild";
    const string ContinueFlagName = "continue-build.flag";
    const long UnityPlayLimitBytes = 1L * 1024 * 1024 * 1024;

    static readonly string[] ClassScenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/Volcan.unity",
        "Assets/Scenes/SampleScene.unity",
        "Assets/Scenes/PlayerSandbox.unity",
        "Assets/Scenes/Level_Arena.unity",
        "Assets/Scenes/BossSandbox.unity",
    };

    static readonly StringBuilder BuildLog = new StringBuilder();

    static WebGLPlayerBuild()
    {
        if (!SessionState.GetBool(ContinueSessionKey, false) && !File.Exists(ContinueFlagPath()))
            return;

        EditorApplication.update -= TickContinue;
        EditorApplication.update += TickContinue;
    }

    /// <summary>
    /// delayCall se pierde si Unity sigue compilando tras el Switch. El update sí sobrevive.
    /// </summary>
    static void TickContinue()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            return;

        EditorApplication.update -= TickContinue;
        SessionState.SetBool(ContinueSessionKey, false);
        ContinueAfterDomainReload();
    }

    [MenuItem("Build/WebGL clase Unity Play")]
    public static void BuildFromMenu()
    {
        Queue();
    }

    /// <summary>Encola el switch + build en el siguiente tick (no bloquea MCP).</summary>
    public static void Queue()
    {
        Directory.CreateDirectory(OutputFolder());
        Directory.CreateDirectory(EvidenceFolder());
        WriteStatus("queued");
        EditorApplication.update -= StartQueued;
        EditorApplication.update += StartQueued;
    }

    static void StartQueued()
    {
        EditorApplication.update -= StartQueued;
        StartOrSwitch();
    }

    public static string OutputFolder()
    {
        const string folderName = "LaMaldicionDelAngelWeb";
        if (Directory.Exists(@"D:\"))
            return Path.Combine(@"D:\", folderName);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), folderName);
    }

    public static string StatusPath()
    {
        return Path.Combine(OutputFolder(), "build-status.txt");
    }

    public static string EvidenceFolder()
    {
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Docs", "WebGLEvidence");
    }

    static string ContinueFlagPath()
    {
        return Path.Combine(EvidenceFolder(), ContinueFlagName);
    }

    static void StartOrSwitch()
    {
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
        BuildLog.Clear();

        try
        {
            EditorSceneManager.SaveOpenScenes();
            ApplyWebSettings();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                Directory.CreateDirectory(EvidenceFolder());
                File.WriteAllText(ContinueFlagPath(), DateTime.Now.ToString("o"));
                SessionState.SetBool(ContinueSessionKey, true);
                WriteStatus("switching-webgl");
                WriteEvidence(
                    "switch-platform",
                    "Cambiando plataforma a WebGL. Unity recarga el dominio; el build sigue solo.",
                    failed: false);

                var switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                    BuildTargetGroup.WebGL,
                    BuildTarget.WebGL);
                if (!switched)
                {
                    SessionState.SetBool(ContinueSessionKey, false);
                    TryDelete(ContinueFlagPath());
                    Fail("SwitchActiveBuildTarget devolvió false. ¿Está instalado Web Build Support?");
                }

                return;
            }

            RunBuildOnly();
        }
        catch (Exception ex)
        {
            Fail("Excepción al preparar WebGL:\n" + ex);
        }
    }

    static void ContinueAfterDomainReload()
    {
        TryDelete(ContinueFlagPath());
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            Fail(
                "Tras recargar el dominio la plataforma activa es " +
                EditorUserBuildSettings.activeBuildTarget +
                ", no WebGL.");
            return;
        }

        WriteStatus("switched-webgl");
        WriteEvidence("switch-ok", "Plataforma activa: WebGL. Empieza el BuildPlayer.", failed: false);
        RunBuildOnly();
    }

    static void RunBuildOnly()
    {
        try
        {
            ApplyWebSettings();
            var volcanoTextures = WebGLVolcanoQuality.Apply();
            Debug.Log("WebGLPlayerBuild: override WebGL en " + volcanoTextures + " texturas del volcán.");
            Directory.CreateDirectory(OutputFolder());
            ClearOutputFolder();

            var options = new BuildPlayerOptions
            {
                scenes = ClassScenes,
                locationPathName = OutputFolder(),
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };

            WriteStatus("building");
            var started = DateTime.UtcNow;
            var report = BuildPipeline.BuildPlayer(options);
            var seconds = (DateTime.UtcNow - started).TotalSeconds;
            var summary = report.summary;
            var sizeOnDisk = FolderBytes(OutputFolder());
            var reportText = BuildReportText(summary, seconds, sizeOnDisk);

            if (summary.result != BuildResult.Succeeded)
            {
                Fail(
                    "BuildPlayer falló: " + summary.result + "\n" +
                    "Errores: " + summary.totalErrors + "  Warnings: " + summary.totalWarnings + "\n" +
                    reportText);
                return;
            }

            WriteEvidence("build-ok", reportText, failed: false);

            if (sizeOnDisk > UnityPlayLimitBytes)
            {
                Fail(
                    "El build compiló, pero pesa " + FormatBytes(sizeOnDisk) +
                    ". Unity Play rechaza archivos de más de 1.0 GB.\n" + reportText);
                return;
            }

            WriteStatus(
                "ok " + OutputFolder() + " " + seconds.ToString("0") + "s " + sizeOnDisk);
            Debug.Log(
                "WebGL de clase listo: " + OutputFolder() +
                " (" + seconds.ToString("0") + " s, " + FormatBytes(sizeOnDisk) + ")");
        }
        catch (Exception ex)
        {
            Fail("Excepción durante BuildPlayer:\n" + ex);
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
        }
    }

    /// <summary>
    /// Gzip + fallback para Unity Play, heap más alto, sin GPU Resident Drawer.
    /// </summary>
    public static void ApplyWebSettings()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.initialMemorySize = 768;
        PlayerSettings.WebGL.maximumMemorySize = 2048;
        PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
        PlayerSettings.WebGL.geometricMemoryGrowthStep = 0.2f;
        PlayerSettings.WebGL.memoryGeometricGrowthCap = 96;
        PlayerSettings.WebGL.threadsSupport = false;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        EditorUserBuildSettings.development = false;
        DisableGpuResidentDrawer("Assets/Settings/PC_RPAsset.asset");
        TrySetDiskSizeOptimization();
        AssetDatabase.SaveAssets();
    }

    static void DisableGpuResidentDrawer(string assetPath)
    {
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (urp == null)
        {
            Debug.LogWarning("WebGLPlayerBuild: no está " + assetPath);
            return;
        }

        var so = new SerializedObject(urp);
        var mode = so.FindProperty("m_GPUResidentDrawerMode");
        if (mode == null)
            return;

        if (mode.intValue == 0)
            return;

        mode.intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
        Debug.Log("WebGLPlayerBuild: GPU Resident Drawer apagado en " + assetPath);
    }

    static void TrySetDiskSizeOptimization()
    {
        try
        {
            var userSettings = Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions");
            var codeOpt = userSettings?.GetProperty("codeOptimization", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (codeOpt == null || !codeOpt.CanWrite)
                return;

            var enumType = codeOpt.PropertyType;
            var diskSize = Enum.Parse(enumType, "DiskSize");
            codeOpt.SetValue(null, diskSize);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("WebGLPlayerBuild: no se pudo fijar Code Optimization Disk Size: " + ex.Message);
        }
    }

    static void ClearOutputFolder()
    {
        var folder = OutputFolder();
        if (!Directory.Exists(folder))
            return;

        foreach (var file in Directory.GetFiles(folder))
        {
            if (string.Equals(Path.GetFileName(file), "build-status.txt", StringComparison.OrdinalIgnoreCase))
                continue;
            File.Delete(file);
        }

        foreach (var dir in Directory.GetDirectories(folder))
            Directory.Delete(dir, true);
    }

    static void Fail(string message)
    {
        Application.logMessageReceived -= OnLog;
        WriteStatus("fail " + OneLine(message));
        WriteEvidence("error", message, failed: true);
        Debug.LogError("WebGLPlayerBuild: " + message);
        CaptureEditorScreenshot("error");
    }

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        BuildLog.Append('[').Append(type).Append("] ").Append(condition).AppendLine();
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            BuildLog.Append(stackTrace).AppendLine();
    }

    static void WriteEvidence(string slug, string body, bool failed)
    {
        var dir = EvidenceFolder();
        Directory.CreateDirectory(dir);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var name = stamp + "_" + slug + ".txt";
        var text = new StringBuilder();
        text.AppendLine(failed ? "FAILED" : "OK");
        text.AppendLine("time=" + DateTime.Now.ToString("o"));
        text.AppendLine("target=" + EditorUserBuildSettings.activeBuildTarget);
        text.AppendLine("unity=" + Application.unityVersion);
        text.AppendLine("output=" + OutputFolder());
        text.AppendLine();
        text.AppendLine(body);
        text.AppendLine();
        text.AppendLine("--- editor log ---");
        text.Append(BuildLog);
        File.WriteAllText(Path.Combine(dir, name), text.ToString());
        File.WriteAllText(Path.Combine(dir, "latest.txt"), text.ToString());
        if (failed)
            File.WriteAllText(Path.Combine(dir, "FAILED.txt"), text.ToString());
    }

    static void CaptureEditorScreenshot(string slug)
    {
        var dir = EvidenceFolder();
        Directory.CreateDirectory(dir);
        var png = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + slug + ".png");
        var script = Path.Combine(dir, "capture-screen.ps1");
        File.WriteAllText(script, ScreenshotScript(png));
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = System.Diagnostics.Process.Start(start);
            process?.WaitForExit(15000);
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(dir, slug + "_screenshot_fail.txt"), ex.ToString());
        }
    }

    static string ScreenshotScript(string pngPath)
    {
        return string.Join(Environment.NewLine, new[]
        {
            "Add-Type -AssemblyName System.Windows.Forms",
            "Add-Type -AssemblyName System.Drawing",
            "$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds",
            "$bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height",
            "$g = [System.Drawing.Graphics]::FromImage($bmp)",
            "$g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)",
            "$bmp.Save('" + pngPath.Replace("'", "''") + "', [System.Drawing.Imaging.ImageFormat]::Png)",
            "$g.Dispose()",
            "$bmp.Dispose()",
        });
    }

    static string BuildReportText(BuildSummary summary, double seconds, long sizeOnDisk)
    {
        return
            "result=" + summary.result + "\n" +
            "seconds=" + seconds.ToString("0") + "\n" +
            "errors=" + summary.totalErrors + "\n" +
            "warnings=" + summary.totalWarnings + "\n" +
            "reportTotalSize=" + summary.totalSize + " (" + FormatBytes((long)summary.totalSize) + ")\n" +
            "sizeOnDisk=" + sizeOnDisk + " (" + FormatBytes(sizeOnDisk) + ")\n" +
            "unityPlayLimit=1073741824 (1.0 GB)\n" +
            "overUnityPlayLimit=" + (sizeOnDisk > UnityPlayLimitBytes) + "\n" +
            "output=" + OutputFolder() + "\n" +
            "scenes=\n  " + string.Join("\n  ", ClassScenes);
    }

    static long FolderBytes(string folder)
    {
        if (!Directory.Exists(folder))
            return 0;
        long total = 0;
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFileName(file), "build-status.txt", StringComparison.OrdinalIgnoreCase))
                continue;
            total += new FileInfo(file).Length;
        }

        return total;
    }

    static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
            return bytes + " B";
        if (bytes < 1024L * 1024)
            return (bytes / 1024f).ToString("0.0") + " KB";
        if (bytes < 1024L * 1024 * 1024)
            return (bytes / (1024f * 1024f)).ToString("0.0") + " MB";
        return (bytes / (1024f * 1024f * 1024f)).ToString("0.00") + " GB";
    }

    static void WriteStatus(string text)
    {
        Directory.CreateDirectory(OutputFolder());
        File.WriteAllText(StatusPath(), DateTime.Now.ToString("HH:mm:ss") + " " + text);
        Directory.CreateDirectory(EvidenceFolder());
        File.WriteAllText(Path.Combine(EvidenceFolder(), "status.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + text);
    }

    static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // El flag es un semáforo; si no se borra, el próximo reload lo vuelve a intentar.
        }
    }

    static string OneLine(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var cut = text.Replace("\r", " ").Replace("\n", " ");
        return cut.Length <= 180 ? cut : cut.Substring(0, 180);
    }
}
