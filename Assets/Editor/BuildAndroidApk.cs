using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Headless entry point: Unity -batchmode -executeMethod BuildAndroidApk.Build -quit
public static class BuildAndroidApk
{
    const string OutputPath = "Builds/Android/CricketVR.apk";

    public static void Build()
    {
        BuildSummary summary = RunBuild();
        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    [MenuItem("Tools/CricketVR/Build Quest APK")]
    public static void BuildInEditor()
    {
        RunBuild();
    }

    private static BuildSummary RunBuild()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        // Ensure Meta Quest has Android INTERNET permission and allows local LAN ws:// relay connections.
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
        Debug.Log($"[BuildAndroidApk] {summary.result} -> {summary.outputPath} ({summary.totalSize} bytes, {summary.totalErrors} errors)");
        return summary;
    }
}
