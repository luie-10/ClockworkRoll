using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 게임이 도는 동안 난 예외를 모아 둔다. 빌드에서는 저장 폴더의 error.log에 버전과 함께 적어,
/// 플레이어가 설정의 [기록 폴더 열기]로 찾아 보내 줄 수 있게 한다. (에디터에서는 파일을 남기지 않는다)
/// </summary>
public static class ErrorLog
{
    private const int MaxPerRun = 20;   // 매 프레임 나는 예외가 파일을 가득 채우지 않게
    private static int count;
    private static string lastMessage;

    /// <summary>이번 실행에서 난 예외 수</summary>
    public static int Count { get { return count; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Boot()
    {
        count = 0;
        lastMessage = null;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Exception) return;
        count++;
        if (Application.isEditor || count > MaxPerRun || message == lastMessage) return;
        lastMessage = message;
        try
        {
            string path = Path.Combine(Application.persistentDataPath, "error.log");
            // 오래된 기록이 끝없이 커지지 않게 512KB를 넘으면 새로 쓴다
            if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024) File.Delete(path);
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{Application.version}\n{message}\n{stack}\n");
        }
        catch { }   // 기록을 못 남긴다고 게임까지 멈추지는 않는다
    }

    /// <summary>기록(error.log · Player.log)이 있는 폴더를 연다</summary>
    public static void OpenFolder() { Application.OpenURL("file:///" + Application.persistentDataPath.Replace('\\', '/')); }
}
