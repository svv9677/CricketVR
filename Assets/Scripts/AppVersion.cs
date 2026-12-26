using UnityEngine;

/// <summary>
/// Which build this is (2026-12-25, roadmap J5: every test build was 0.20.4.1, so nobody could tell
/// from the headset which one was on it). BuildAndroidApk raises the version before each APK with Next;
/// the main menu shows it and the log says it at startup (`adb logcat -s Unity | grep Version`).
/// </summary>
public static class AppVersion
{
    /// The next test build's version: the last number up by one ("0.20.4.1" -> "0.20.4.2"). A version
    /// that does not end in a number gets one ("1.0-beta" -> "1.0-beta.1").
    public static string Next(string version)
    {
        version = (version ?? "").Trim();
        if (version.Length == 0)
            return "0.0.1";
        int dot = version.LastIndexOf('.');
        string last = version.Substring(dot + 1);
        foreach (char c in last)
            if (c < '0' || c > '9')
                return version + ".1";
        return int.TryParse(last, out int n) && n < int.MaxValue
            ? version.Substring(0, dot + 1) + (n + 1) : version + ".1";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Log() => Debug.Log($"[Version] {Application.productName} {Application.version}");
}
