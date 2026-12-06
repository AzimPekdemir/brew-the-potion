using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Menü: Brew The Potion > Build Mac / Build Windows
// Ergebnis landet in Builds/ (wird nicht ins Git hochgeladen).
public static class BrewBuild
{
    const string Scene = "Assets/Scenes/SampleScene.unity";
    static string ResultFile => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "brew_build_result.txt");

    [MenuItem("Brew The Potion/Build Mac")]
    public static void BuildMac()
    {
        PrepareSettings();
#if UNITY_EDITOR_OSX
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
#endif
        string path = "Builds/Mac/Brew The Potion.app";
        Build(BuildTarget.StandaloneOSX, path);
    }

    [MenuItem("Brew The Potion/Build Windows")]
    public static void BuildWindows()
    {
        PrepareSettings();
        Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Brew The Potion.exe");
    }

    static void PrepareSettings()
    {
        PlayerSettings.productName = "Brew The Potion";
        PlayerSettings.companyName = "Canary Games";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        // macOS fragt mit diesem Text nach dem Mikrofon (gilt auch für macOS, nicht nur iOS)
        PlayerSettings.iOS.microphoneUsageDescription = "Brew The Potion nutzt das Mikrofon für den Sprachchat mit deinen Mitspielern.";
    }

    static BuildResult Build(BuildTarget target, string path)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
        {
            WriteResult(target + ": FEHLT - Build-Modul nicht installiert");
            Debug.LogError("Brew The Potion: Build-Modul für " + target + " ist nicht installiert (Unity Hub > Installs > Add modules).");
            return BuildResult.Failed;
        }

        var options = new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = path,
            target = target,
            options = BuildOptions.None
        };
        WriteResult(target + ": LAEUFT " + DateTime.Now.ToString("HH:mm:ss"));
        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        WriteResult($"{target}: {s.result} | Fehler {s.totalErrors} | {s.totalSize / (1024 * 1024)} MB | {s.totalTime.TotalSeconds:0}s | {path}");
        Debug.Log($"Brew The Potion: Build {target} {s.result}");
        return s.result;
    }

    static void WriteResult(string line)
    {
        try { File.AppendAllText(ResultFile, line + "\n"); } catch { }
    }
}
