using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// 회사 이름을 바꾸면(1.0.24: DefaultCompany → LUI) 저장 폴더와 설정이 있던 자리도 바뀐다.
/// 새 자리에서 처음 켤 때 옛 자리의 저장, 편집기 자료, 설정을 한 번만 복사해 온다. 옛것은 지우지 않는다.
/// 다른 어떤 코드보다 먼저 돈다 (설정을 읽는 것은 BeforeSceneLoad부터다).
/// </summary>
public static class OldHome
{
    private const string OldCompany = "DefaultCompany";
    private const string FilesDone = "moved-from-old.txt";   // 새 폴더에 남기는 표시: 끝난 판의 저장이 옛 폴더에서 되살아나지 않게
    private const string PrefsDone = "moved.prefs";

#if UNITY_STANDALONE || UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Boot()
    {
        if (Application.companyName == OldCompany) return;
        string home = Application.persistentDataPath;
        try { MoveFiles(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(home)), OldCompany, Path.GetFileName(home)), home); }
        catch (Exception e) { Debug.LogWarning("옛 저장을 옮기지 못했습니다: " + e.Message); }
        try { MovePrefs(); }
        catch (Exception e) { Debug.LogWarning("옛 설정을 옮기지 못했습니다: " + e.Message); }
    }
#endif

    /// <summary>옛 폴더의 저장과 편집기 자료를 새 폴더로 복사한다. 새 폴더에 이미 있는 것은 덮지 않는다. 복사한 수를 돌려준다</summary>
    public static int MoveFiles(string from, string to)
    {
        string mark = Path.Combine(to, FilesDone);
        if (File.Exists(mark)) return 0;
        int moved = 0;
        if (Directory.Exists(from))
        {
            foreach (string pattern in new[] { "*.json", "*.json" + SafeFile.Backup })
                foreach (string file in Directory.GetFiles(from, pattern))
                    if (CopyNew(file, Path.Combine(to, Path.GetFileName(file)))) moved++;
            string images = Path.Combine(from, "CustomImages");
            if (Directory.Exists(images))
                foreach (string file in Directory.GetFiles(images))
                    if (CopyNew(file, Path.Combine(to, "CustomImages", Path.GetFileName(file)))) moved++;
        }
        Directory.CreateDirectory(to);
        File.WriteAllText(mark, $"{DateTime.Now:yyyy-MM-dd HH:mm} {OldCompany} {moved}");
        return moved;
    }

    private static bool CopyNew(string from, string to)
    {
        if (File.Exists(to)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to);
        return true;
    }

    // ─────────────────────────── 설정 (PlayerPrefs) ───────────────────────────

    /// <summary>윈도우의 PlayerPrefs는 레지스트리의 회사 이름 아래에 있다: 옛 자리를 통째로 새 자리에 복사한다</summary>
    private static void MovePrefs()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (PlayerPrefs.HasKey(PrefsDone)) return;
        string root = Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\";
        CopyKey(root + OldCompany + @"\" + Application.productName, root + Application.companyName + @"\" + Application.productName);
        PlayerPrefs.SetInt(PrefsDone, 1);
        PlayerPrefs.Save();
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));
    private const int Read = 0x20019, All = 0xF003F;   // RegCopyTree는 받는 쪽에 모든 권한을 바란다 (쓰기 권한만으로는 오류 5)

    private static void CopyKey(string from, string to)
    {
        IntPtr source, target;
        if (RegOpenKeyExW(CurrentUser, from, 0, Read, out source) != 0) return;   // 옛 설정이 없다: 처음 하는 사람
        try
        {
            int error = RegCreateKeyExW(CurrentUser, to, 0, null, 0, All, IntPtr.Zero, out target, IntPtr.Zero);
            if (error == 0)
            {
                error = RegCopyTreeW(source, null, target);
                RegCloseKey(target);
            }
            if (error != 0) throw new IOException("레지스트리 오류 " + error);
        }
        finally { RegCloseKey(source); }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegOpenKeyExW(IntPtr key, string path, int options, int access, out IntPtr result);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegCreateKeyExW(IntPtr key, string path, int reserved, string type, int options, int access, IntPtr security, out IntPtr result, IntPtr disposition);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegCopyTreeW(IntPtr source, string path, IntPtr target);
    [DllImport("advapi32.dll")]
    private static extern int RegCloseKey(IntPtr key);
#endif
}
