using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>명령줄(build.bat · build.sh)과 메뉴에서 쓰는 빌드. 실패하면 0이 아닌 값으로 끝난다.</summary>
public static class BuildScript
{
    [MenuItem("Tools/빌드/윈도우")]
    public static void BuildWindows() { Build(BuildTarget.StandaloneWindows64, "Builds/Windows/ClockworkRoll.exe"); }
    public static void BuildMac()     { Build(BuildTarget.StandaloneOSX, "Builds/Mac/ClockworkRoll.app"); }
    public static void BuildLinux()   { Build(BuildTarget.StandaloneLinux64, "Builds/Linux/ClockworkRoll.x86_64"); }
    public static void BuildWebGL()   { Build(BuildTarget.WebGL, "Builds/WebGL"); }

    private static void Build(BuildTarget target, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            options = BuildOptions.CompressWithLz4HC
        };
        BuildSummary result = BuildPipeline.BuildPlayer(options).summary;
        bool ok = result.result == BuildResult.Succeeded;
        Debug.Log($"[빌드] {target} {result.result}, {result.totalSize / 1048576} MB, 오류 {result.totalErrors}, {result.totalTime.TotalSeconds:0}초");
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
