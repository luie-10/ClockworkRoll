using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 플레이를 누르면 언제나 게임 시작 씬(빌드 목록의 첫 씬, Assets/Scenes/0.unity)에서 시작한다.
/// 에디터에 씬이 안 열려 있거나(Untitled) 다른 씬이 열려 있어도 빈 화면이 나오지 않게.
/// 플레이가 끝나면 원래 열려 있던 씬으로 돌아온다 (Unity 기본 동작).
/// </summary>
[InitializeOnLoad]
public static class PlayFromBootScene
{
    static PlayFromBootScene()
    {
        EditorApplication.delayCall += Apply;
    }

    private static void Apply()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        string path = scenes.Length > 0 ? scenes[0].path : "Assets/Scenes/0.unity";
        SceneAsset boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        if (boot == null)
        {
            Debug.LogWarning($"[PlayFromBootScene] 시작 씬을 찾지 못했다: {path}");
            return;
        }
        EditorSceneManager.playModeStartScene = boot;
    }
}
