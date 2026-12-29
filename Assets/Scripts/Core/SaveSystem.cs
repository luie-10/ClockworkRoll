using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>덱의 태엽판 한 장 (에셋은 이름으로 다시 찾는다)</summary>
[Serializable]
public class SavedCard
{
    public string card;         // 에셋 이름 (흡수한 태엽판은 원본의 카드 이름)
    public bool absorbed;
    public int corruption;
    public string sourceName;
}

/// <summary>
/// 이어하기용 저장 내용 — '어디까지 왔는가'와 '무엇을 들고 있는가'.
/// 전투 한복판은 저장하지 않는다: 이어하면 그 전투를 시작하기 전 지점(챕터의 첫 장면 / 갈래길 지도)으로 돌아간다.
/// </summary>
[Serializable]
public class SaveData
{
    public int version = SaveSystem.Version;
    public string story;                // 어느 이야기의 저장인가 (다른 이야기면 무시)
    public string savedAt;

    public int chapterIndex;
    public string chapterTitle;         // 시작 화면에 보여 줄 이름
    public bool cleared;                // true = 이 챕터의 싸움은 이겼다 (보상까지 받았고, 마무리 대사부터 이어진다)
    public int bossLosses;              // 이 챕터의 큰 싸움에서 진 횟수 (질 때마다 조금 쉬워진다)

    public bool onRoute;                // true = 갈래길 지도 위
    public int routeSeed;               // 같은 지도를 다시 만드는 씨앗
    public List<int> routePath = new List<int>();   // 지나온 칸 (층 * 100 + 열)

    public int hp, maxHp, maxKi;
    public List<string> items = new List<string>();
    public List<SavedCard> deck = new List<SavedCard>();
    public RunStats.Data stats = new RunStats.Data();
    public List<string> seenEvents = new List<string>();   // 이번 판에서 본 이벤트 (제목)
}

[Serializable]
public class SavedConstraint
{
    public string id;           // EndlessConstraint.id
    public int stacks;
}

/// <summary>무한 모드의 저장. 스토리 저장과 다른 파일이라 서로 건드리지 않는다</summary>
[Serializable]
public class EndlessSave : SaveData
{
    public string runKey;               // 이 도전을 가리키는 이름 (랭킹 표가 늦게 와도 제 저장을 찾아간다)
    public string character;
    public int loop;
    public List<SavedConstraint> constraints = new List<SavedConstraint>();   // 고른 순서
    public string pendingBoss, lastBoss;                                      // 무대 에셋 이름
    public bool choosing;               // true = 회차를 넘기고 제약을 고르는 중
    public List<string> offer = new List<string>();                           // 그때 나온 제약들
    public string rankRunId, rankNonce;
}

public enum SaveSlot { Story, Endless }

/// <summary>None = 저장이 없다, Ready = 읽었다, Unreadable = 파일은 있는데 쓸 수 없다 (망가졌거나 다른 버전)</summary>
public enum SaveState { None, Ready, Unreadable }

/// <summary>
/// 저장 파일 읽고 쓰기 (Application.persistentDataPath의 save.json · endless.json).
/// 저장 시점은 GameManager가 정한다: 챕터가 시작될 때, 챕터의 싸움을 이겼을 때, 갈래길 지도에서 칸 하나를 마칠 때마다.
/// 끝까지 깨거나 무한 모드에서 쓰러지면 지운다. 스토리에서 쓰러지면 남겨서 다시 도전할 수 있게 한다. 새로 시작할 때는 지우지 않고 save.prev.json으로 치워 둔다.
/// </summary>
public static class SaveSystem
{
    public const int Version = 1;

    /// <summary>파일 이름 앞에 붙는 말 (시험용 씬이 플레이어의 저장을 건드리지 않게)</summary>
    public static string Prefix = "";

    /// <summary>마지막 저장이 디스크에 닿았는가 (화면이 '저장되었다'고 거짓말하지 않게)</summary>
    public static bool LastWriteOk { get; private set; } = true;

    private static string PathOf(SaveSlot slot)
    {
        return Path.Combine(SafeFile.Root, Prefix + (slot == SaveSlot.Endless ? "endless.json" : "save.json"));
    }

    /// <summary>story 이야기의 저장이 있으면 읽어 온다 (없거나 못 읽으면 null)</summary>
    public static SaveData Load(string story) { return Load(story, out _); }

    public static SaveData Load(string story, out SaveState state) { return Read<SaveData>(SaveSlot.Story, story, out state); }

    public static EndlessSave LoadEndless(string story, out SaveState state) { return Read<EndlessSave>(SaveSlot.Endless, story, out state); }

    /// <summary>원본을 먼저, 못 쓰면 예비를 읽는다</summary>
    private static T Read<T>(SaveSlot slot, string story, out SaveState state) where T : SaveData
    {
        string path = PathOf(slot);
        state = SaveState.None;
        foreach (string p in new[] { path, path + SafeFile.Backup })
        {
            if (!File.Exists(p)) continue;
            T data = Parse<T>(p, story);
            if (data != null) { state = SaveState.Ready; return data; }
            state = SaveState.Unreadable;
        }
        return null;
    }

    /// <summary>story = null이면 어느 이야기의 것이든 받는다</summary>
    private static T Parse<T>(string path, string story) where T : SaveData
    {
        try
        {
            T data = JsonUtility.FromJson<T>(File.ReadAllText(path));
            string why = data == null ? "비어 있다"
                       : data.version != Version ? $"버전 {data.version}"
                       : story != null && data.story != story ? $"다른 이야기 [{data.story}]"
                       : data.deck == null || data.deck.Count == 0 || data.maxHp <= 0 ? "내용이 모자라다" : null;
            if (why == null) return data;
            Debug.LogWarning($"저장 파일을 쓸 수 없습니다 ({Path.GetFileName(path)}): {why}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"저장 파일을 읽지 못했습니다 ({Path.GetFileName(path)}): {e.Message}");
        }
        return null;
    }

    /// <summary>제 자리(스토리 / 무한 모드)에 쓴다. 디스크에 닿았으면 true</summary>
    public static bool Write(SaveData data)
    {
        data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        LastWriteOk = SafeFile.Write(PathOf(data is EndlessSave ? SaveSlot.Endless : SaveSlot.Story), JsonUtility.ToJson(data, true));
        return LastWriteOk;
    }

    /// <summary>끝난 판의 저장을 지운다. 예비까지 지워야 쓰러진 판이 예비에서 되살아나지 않는다</summary>
    public static void Delete(SaveSlot slot = SaveSlot.Story)
    {
        string path = PathOf(slot);
        foreach (string p in new[] { path, path + SafeFile.Backup, path + SafeFile.Temp })
        {
            try { if (File.Exists(p)) File.Delete(p); }
            catch (Exception e) { Debug.LogWarning("저장 파일을 지우지 못했습니다: " + e.Message); }
        }
    }

    /// <summary>새로 시작하기 전에: 남아 있는 저장을 덮어쓰지 않고 save.prev.json으로 치워 둔다 (한 번 전 것만 남는다)</summary>
    public static void Retire(SaveSlot slot = SaveSlot.Story)
    {
        string path = PathOf(slot), bak = path + SafeFile.Backup, prev = Path.ChangeExtension(path, ".prev.json");
        try
        {
            if (File.Exists(path) && File.Exists(bak) && Parse<SaveData>(path, null) == null && Parse<SaveData>(bak, null) != null)
                SafeFile.SetAside(path, ".broken");   // 원본은 망가졌고 예비가 멀쩡하다: 멀쩡한 쪽을 남긴다
            string keep = File.Exists(path) ? path : File.Exists(bak) ? bak : null;
            if (keep == null) return;
            if (File.Exists(prev)) File.Delete(prev);
            File.Move(keep, prev);
            if (File.Exists(bak)) File.Delete(bak);
        }
        catch (Exception e)
        {
            Debug.LogWarning("지난 저장을 치워 두지 못했습니다: " + e.Message);
        }
    }

    /// <summary>랭킹 서버의 답이 저장보다 늦게 왔을 때: 같은 도전의 저장에 표만 고쳐 넣는다</summary>
    public static void PatchRankTicket(string runKey, string runId, string nonce)
    {
        string path = PathOf(SaveSlot.Endless);
        if (string.IsNullOrEmpty(runKey) || !File.Exists(path)) return;
        EndlessSave s = Parse<EndlessSave>(path, null);
        if (s == null || s.runKey != runKey || (s.rankRunId == runId && s.rankNonce == nonce)) return;
        s.rankRunId = runId;
        s.rankNonce = nonce;
        SafeFile.Write(path, JsonUtility.ToJson(s, true));
    }
}

/// <summary>
/// 쓰다가 꺼져도 앞의 내용이 남는 파일 쓰기: 임시 파일에 다 쓴 뒤 바꿔 끼우고, 앞의 것은 .bak으로 남긴다.
/// 저장과 편집기 자료(CustomContent)가 같이 쓴다.
/// </summary>
public static class SafeFile
{
    public const string Backup = ".bak", Temp = ".tmp";

    /// <summary>
    /// 저장 폴더. 에디터에서 시험할 때는 SessionState "save.root"에 적은 폴더로 돌린다.
    /// 시험하다가 진짜 저장을 덮어쓴 일이 있어서 둔다 (에디터를 끄면 풀린다)
    /// </summary>
    public static string Root
    {
        get
        {
#if UNITY_EDITOR
            string test = UnityEditor.SessionState.GetString("save.root", "");
            if (!string.IsNullOrEmpty(test)) return test;
#elif DEVELOPMENT_BUILD
            string[] args = Environment.GetCommandLineArgs();   // 점검용 빌드: -saveroot 폴더 (AutoPlayBench)
            int i = Array.IndexOf(args, "-saveroot");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];
#endif
            return Application.persistentDataPath;
        }
    }

    public static bool Write(string path, string text)
    {
        string tmp = path + Temp, bak = path + Backup;
        try
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (FileStream f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(bytes, 0, bytes.Length);
                f.Flush(true);   // 바꿔 끼우기 전에 디스크까지 내려보낸다
            }

            if (!File.Exists(path)) { File.Move(tmp, path); return true; }
            try { File.Replace(tmp, path, bak, true); }
            catch (Exception e)
            {
                // 바꿔 끼우기를 못 하는 디스크도 있다: 예비를 먼저 남기고 옮긴다 (그 사이에 꺼져도 예비에서 읽힌다)
                Debug.LogWarning("파일을 바꿔 끼우지 못해 옮겨 씁니다: " + e.Message);
                if (File.Exists(path)) { File.Copy(path, bak, true); File.Delete(path); }
                File.Move(tmp, path);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"저장하지 못했습니다 ({Path.GetFileName(path)}): {e.Message}");
            return false;
        }
    }

    /// <summary>파일을 지우지 않고 이름만 바꿔 치워 둔다 (같은 이름이 있으면 뒤에 번호)</summary>
    public static bool SetAside(string path, string suffix)
    {
        try
        {
            string to = path + suffix;
            for (int i = 2; File.Exists(to); i++) to = path + suffix + i;
            File.Move(path, to);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"파일을 치워 두지 못했습니다 ({Path.GetFileName(path)}): {e.Message}");
            return false;
        }
    }
}
