using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 빌드할 때 Unity 클라우드 조직 이름을 프로젝트 설정에서 지운다.
/// 개인 계정의 조직 이름에는 이메일 앞부분이 그대로 들어가는데, 그냥 두면 게임 파일과 공개 저장소에 실린다.
/// 인터넷 멀티에는 cloudProjectId만 있으면 된다.
/// </summary>
public class HideOrganizationName : IPreprocessBuildWithReport
{
    public int callbackOrder { get { return 0; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        SerializedObject settings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        SerializedProperty org = settings.FindProperty("organizationId");
        if (org == null || string.IsNullOrEmpty(org.stringValue)) return;
        org.stringValue = "";
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        Debug.Log("[빌드] 조직 이름을 프로젝트 설정에서 지웠다");
    }
}
