/// <summary>
/// 실행 중에 정해지는 이름 뒤에 알맞은 조사를 붙인다.
///   Josa.Eul("이안") → "이안을",  Josa.Ro("초연") → "초연으로",  Josa.I("시간의 날") → "시간의 날이"
/// 한글로 끝나지 않으면 끝의 기호와 괄호를 건너뛰고, 그래도 모르면 받침이 없는 것으로 본다.
/// </summary>
public static class Josa
{
    public static string Eul(string w)  { return w + (Batchim(w) > 0 ? "을" : "를"); }
    public static string I(string w)    { return w + (Batchim(w) > 0 ? "이" : "가"); }
    public static string Eun(string w)  { return w + (Batchim(w) > 0 ? "은" : "는"); }
    public static string Wa(string w)   { return w + (Batchim(w) > 0 ? "과" : "와"); }
    public static string Ira(string w)  { return w + (Batchim(w) > 0 ? "이라" : "라"); }
    /// <summary>ㄹ 받침은 '로'</summary>
    public static string Ro(string w)   { int b = Batchim(w); return w + (b > 0 && b != 8 ? "으로" : "로"); }

    /// <summary>마지막 글자의 받침 번호 (0 = 없음, 8 = ㄹ). 숫자는 읽는 소리를 따른다</summary>
    private static int Batchim(string w)
    {
        if (string.IsNullOrEmpty(w)) return 0;
        for (int i = w.Length - 1; i >= 0; i--)
        {
            char c = w[i];
            if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28;
            if (c >= '0' && c <= '9') return "013678".IndexOf(c) < 0 ? 0 : (c == '1' || c == '7' || c == '8' ? 8 : 1);
            if (char.IsLetter(c)) return 0;
        }
        return 0;
    }
}
