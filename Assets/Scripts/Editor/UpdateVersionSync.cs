using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

/// <summary>빌드할 때 프로젝트 버전을 업데이트 기록의 맨 위 버전에 맞춘다 (버전을 적는 곳은 UpdateHistory 한 군데)</summary>
public class UpdateVersionSync : IPreprocessBuildWithReport
{
    public int callbackOrder { get { return 0; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (PlayerSettings.bundleVersion != UpdateHistory.Current) PlayerSettings.bundleVersion = UpdateHistory.Current;
    }
}
