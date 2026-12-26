using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Headless entry point: Unity -batchmode -executeMethod BuildAndroidApk.Build -quit
//
// Every build gets its own version (2026-12-25): the last number of bundleVersion and Android's version
// code go up by one before it is made (AppVersion.Next), and are saved in ProjectSettings. A build that
// fails puts both back, so no number is used up on an APK nobody has.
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

        string version = PlayerSettings.bundleVersion;
        int code = PlayerSettings.Android.bundleVersionCode;
        SetVersion(AppVersion.Next(version), code + 1);
        BuildSummary summary;
        bool built = false;
        try
        {
            summary = BuildPipeline.BuildPlayer(options).summary;
            built = summary.result == BuildResult.Succeeded;
        }
        finally
        {
            if (!built)
                SetVersion(version, code);
        }
        Debug.Log($"[BuildAndroidApk] {summary.result} {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode}) -> {summary.outputPath} ({summary.totalSize} bytes, {summary.totalErrors} errors)");
        return summary;
    }

    private static void SetVersion(string version, int code)
    {
        PlayerSettings.bundleVersion = version;
        PlayerSettings.Android.bundleVersionCode = code;
        AssetDatabase.SaveAssets();
    }
}
