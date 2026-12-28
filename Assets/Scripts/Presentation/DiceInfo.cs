using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>주사위/태엽판을 짧은 글자로 표시하는 공용 도우미 (머리 위 상태창, 정보창에서 사용)</summary>
public static class DiceInfo
{
    public static string Glyph(DiceDetail d)
    {
        switch (d)
        {
            case DiceDetail.Slash:  return "절";
            case DiceDetail.Thrust: return "천";
            case DiceDetail.Blunt:  return "충";
            case DiceDetail.Guard:  return "가";
            case DiceDetail.Evade:  return "회";
            default:                return "?";
        }
    }

    public static string Name(DiceDetail d)
    {
        switch (d)
        {
            case DiceDetail.Slash:  return "절단";
            case DiceDetail.Thrust: return "천공";
            case DiceDetail.Blunt:  return "충격";
            case DiceDetail.Guard:  return "가드";
            case DiceDetail.Evade:  return "회피";
            default:                return d.ToString();
        }
    }

    /// <summary>주사위 종류 색 (맞물림 주사위 표시와 같은 색)</summary>
    public static string ColorHex(DiceDetail d)
    {
        switch (d)
        {
            case DiceDetail.Slash:  return "#ff6152";
            case DiceDetail.Thrust: return "#ff9e40";
            case DiceDetail.Blunt:  return "#ffdb52";
            case DiceDetail.Guard:  return "#61a3ff";
            case DiceDetail.Evade:  return "#66eb94";
            default:                return "#ffffff";
        }
    }

    /// <summary>시계판에서 차지하는 칸 — "3칸" 또는 "즉발"</summary>
    public static string LengthLabel(CardData card)
    {
        return card != null && card.instant ? "<color=#ffe08a>즉발</color>" : $"{TimedAction.LengthOf(card)}칸";
    }

    /// <summary>즉발 효과 한 줄씩 ("◆ 태엽판 2장 뽑기")</summary>
    public static string InstantLines(CardData card, string indent = "")
    {
        if (card == null || !card.instant || card.instantEffects == null) return "";
        StringBuilder sb = new StringBuilder();
        foreach (DiceEffect fx in card.instantEffects)
        {
            if (fx == null) continue;
            string text = fx.Describe();
            int close = text.IndexOf(']');
            if (text.StartsWith("[") && close > 0) text = text.Substring(close + 1).Trim();   // [사용시] 같은 시점 말머리는 떼어 낸다
            if (fx.effect == DiceEffectType.RecoverKi) text = $"기력\u00A0+{fx.amount}";   // 즉발의 기력은 다음 라운드가 아니라 바로 찬다
            if (sb.Length > 0) sb.Append('\n');
            sb.Append($"{indent}<color=#ffe08a>◆</color> {text}");
        }
        return sb.ToString();
    }

    /// <summary>한 줄 요약 (색 글자): "참1~4 타1~4" — 효과가 붙은 칸에는 *</summary>
    public static string Summary(CardData card)
    {
        if (card != null && card.instant) return "<color=#ffe08a>◆ 즉발</color>";
        if (card == null || card.diceList == null) return "";
        StringBuilder sb = new StringBuilder();
        foreach (DiceData die in card.diceList)
        {
            if (die == null) continue;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append($"<color={ColorHex(die.diceDetail)}>{Glyph(die.diceDetail)}</color>{die.minRoll}~{die.maxRoll}");
            if (die.effects != null && die.effects.Count > 0) sb.Append("<color=#ff5577>*</color>");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 여러 줄 상세: 주사위마다 종류/범위 + 효과 문구.
    /// indent = 소제목 아래 목록처럼 들여 쓸 때 (정보창). 카드 면처럼 제목과 왼쪽 선을 맞출 때는 ""
    /// </summary>
    public static string Detail(CardData card, string indent = "  ")
    {
        if (card != null && card.instant) return InstantLines(card, indent);
        if (card == null || card.diceList == null) return "";
        StringBuilder sb = new StringBuilder();
        foreach (DiceData die in card.diceList)
        {
            if (die == null) continue;
            sb.Append($"{indent}<color={ColorHex(die.diceDetail)}>{Name(die.diceDetail)}</color> {die.minRoll}~{die.maxRoll}");
            if (die.effects != null)
            {
                foreach (DiceEffect fx in die.effects)
                {
                    if (fx != null) sb.Append($"  <color=#ff8fa6>{fx.Describe()}</color>");
                }
            }
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    // ─────────────────────────── 상태이상 ───────────────────────────

    public static string StatusName(StatusType t)
    {
        switch (t)
        {
            case StatusType.Strength:  return "탄력";
            case StatusType.Endurance: return "견고";
            case StatusType.Feeble:    return "풀림";
            case StatusType.Fragile:   return "균열";
            case StatusType.Paralysis: return "정지";
            case StatusType.Plating:   return "철갑";
            default:                   return t.ToString();
        }
    }

    /// <summary>이로운 상태 = 금색, 해로운 상태 = 보라색</summary>
    public static string StatusColorHex(StatusType t)
    {
        if (t == StatusType.Plating) return "#9fc4e0";   // 쇠 색
        return t == StatusType.Strength || t == StatusType.Endurance ? "#ffcc59" : "#bf8cff";
    }

    /// <summary>
    /// 유닛의 상태이상 한 줄 (색 글자): "녹 2 (+1)  탄력 1  정지 2 (+1)". 없으면 빈 문자열.
    /// (+n)은 다음 턴에 들어올 수치.
    /// </summary>
    public static string StatusLine(Unit u)
    {
        StringBuilder sb = new StringBuilder();
        foreach (StatusEntry e in StatusEntries(u))
        {
            if (sb.Length > 0) sb.Append("  ");
            // 지금 0이고 다음 턴에만 들어오는 건 "탄력 0 (+1)"이 아니라 "탄력 (다음 턴 +1)"
            sb.Append(e.now > 0 ? $"<color={e.hex}>{e.name} {e.now}" : $"<color={e.hex}>{e.name}");
            if (e.next > 0) sb.Append(e.now > 0 ? $" (+{e.next})" : $" (다음 턴 +{e.next})");
            sb.Append("</color>");
        }
        return sb.ToString();
    }

    /// <summary>상태이상 하나 (이름표 아이콘 · 정보창 글자 공용)</summary>
    public struct StatusEntry
    {
        public StatusIcons.Kind kind;
        public string name, hex;
        public int now, next;   // next = 다음 턴에 들어올 수치
    }

    /// <summary>걸려 있는 상태이상 목록 (녹 → 과열 → 탄력 · 견고 · 풀림 · 균열 · 정지 · 철갑 순)</summary>
    public static List<StatusEntry> StatusEntries(Unit u)
    {
        List<StatusEntry> list = new List<StatusEntry>();
        if (u == null) return list;
        if (u.Rust > 0 || u.PendingRust > 0)
            list.Add(new StatusEntry { kind = StatusIcons.Kind.Rust, name = "녹", hex = "#d98040", now = u.Rust, next = u.PendingRust });
        if (u.Burn > 0)
            list.Add(new StatusEntry { kind = StatusIcons.Kind.Burn, name = "과열", hex = "#ff8033", now = u.Burn });
        if (u.Curse > 0)
            list.Add(new StatusEntry { kind = StatusIcons.Kind.Curse, name = "저주", hex = "#f08fb0", now = u.Curse });

        foreach (StatusType t in (StatusType[])System.Enum.GetValues(typeof(StatusType)))
        {
            int now = u.GetStatus(t), next = u.GetPendingStatus(t);
            if (now > 0 || next > 0)
                list.Add(new StatusEntry { kind = StatusIcons.FromStatus(t), name = StatusName(t), hex = StatusColorHex(t), now = now, next = next });
        }
        return list;
    }

    // ─────────────────────────── 용어 설명 ───────────────────────────

    /// <summary>효과 종류별 용어 설명 (태엽판 정보창 아래 "용어" 칸). 설명이 필요 없는 효과는 null.</summary>
    public static string Keyword(DiceEffectType type)
    {
        switch (type)
        {
            case DiceEffectType.Rust:           return "<color=#d98040>녹</color>: 칸의 최댓값 -n, 칸을 쓸 때마다 1씩 벗겨짐";
            case DiceEffectType.Strength:       return "<color=#ffcc59>탄력</color>: 이번 라운드 동안 공격 칸 위력 +n";
            case DiceEffectType.Endurance:      return "<color=#ffcc59>견고</color>: 이번 라운드 동안 수비 칸 위력 +n";
            case DiceEffectType.Feeble:         return "<color=#bf8cff>풀림</color>: 이번 라운드 동안 공격 칸 위력 -n";
            case DiceEffectType.Fragile:        return "<color=#bf8cff>균열</color>: 이번 라운드 동안 공격에 맞을 때 피해 +n";
            case DiceEffectType.Paralysis:      return "<color=#bf8cff>정지</color>: 칸 n개가 최솟값이 됨";
            case DiceEffectType.DestroyNextDie: return "<color=#bf8cff>파괴</color>: 이번 라운드에 상대의 다음 칸 하나가 사라짐";
            case DiceEffectType.Overwind:       return "<color=#ff6b6b>과감기</color>: 체력 n을 태워 이 태엽판의 모든 칸 위력 +n (체력은 1 아래로 내려가지 않음)";
            case DiceEffectType.Resonance:      return "<color=#ffd159>울림</color>: 공격이 적중하면 다른 모든 적에게도 피해 n (범위 공격)";
            case DiceEffectType.Corrode:        return "<color=#d98040>부식</color>: 적중하면 상대의 녹(다음 턴 녹 포함) x n 만큼 추가 피해";
            case DiceEffectType.Plating:        return "<color=#9fc4e0>철갑</color>: 이번 라운드 동안 공격에 맞을 때마다 받는 피해 -n";
            case DiceEffectType.OnTheHour:      return "<color=#ffd98a>정각</color>: 3·6·9·12시에 놓이면 이 칸 위력 +n";
            case DiceEffectType.Lifesteal:      return "<color=#7ddc8c>흡혈</color>: 적중하면 준 피해만큼 체력 회복 (최대 n)";
            case DiceEffectType.Execute:        return "<color=#ffd98a>마무리</color>: 상대의 체력이 절반 이하이면 이 칸 위력 +n";
            case DiceEffectType.LastStand:      return "<color=#ff6b6b>배수진</color>: 내 체력이 절반 이하이면 이 칸 위력 +n";
            case DiceEffectType.Combo:          return "<color=#ffd98a>연쇄</color>: 이번 라운드에 먼저 굴린 내 칸 하나마다 위력 +1 (최대 n). 늦은 시각에 놓을수록 세다";
            case DiceEffectType.Unopposed:      return "<color=#ffd98a>빈틈</color>: 맞서는 상대 칸이 없는 시각에 놓이면 이 칸 위력 +n";
            case DiceEffectType.Dawn:           return "<color=#ffd98a>아침</color>: 시계판 1~6시(아침)에 놓이면 이 칸 위력 +n";
            case DiceEffectType.Dusk:           return "<color=#8fa8ff>밤</color>: 시계판 7~12시(밤)에 놓이면 이 칸 위력 +n";
            case DiceEffectType.Burn:           return "<color=#ff8033>과열</color>: 라운드가 시작될 때마다 그만큼 피해를 입고 절반으로 식는다 (철갑으로 못 막는다)";
            case DiceEffectType.Gamble:         return "<color=#ffb347>도박</color>: 굴릴 때 반반 확률로 이 칸 위력 +n 또는 -n";
            case DiceEffectType.Jackpot:        return "<color=#ffb347>대박</color>: 굴린 눈이 이 칸의 최댓값이면 위력 +n";
            case DiceEffectType.DoubleOrNothing:return "<color=#ffb347>모 아니면 도</color>: 굴릴 때 반반 확률로 눈이 두 배가 되거나 0이 된다";
            case DiceEffectType.CoinFlip:       return "<color=#ffb347>동전 던지기</color>: 앞면이면 상대에게 피해 n, 뒷면이면 자신에게 피해 n의 절반 (체력 1은 남는다)";
            case DiceEffectType.Roulette:       return "<color=#ffb347>룰렛</color>: 여섯 칸 중 하나가 걸린다: 다음 라운드 기력 +1, 태엽판 n장 뽑기, 탄력 n, 체력 2n 회복 / 자신에게 녹 n, 정지 1";
            case DiceEffectType.AllIn:          return "<color=#ffb347>올인</color>: 쓸 때 남은 기력을 모두 태워, 기력 1당 이 태엽판의 모든 칸 위력 +n";
            case DiceEffectType.Damage:         return "<color=#ff7a6b>피해</color>: 지정한 적에게 곧바로 피해 n (균열 · 철갑 적용)";
            case DiceEffectType.DamageAll:      return "<color=#ff7a6b>광역 피해</color>: 모든 적에게 곧바로 피해 n";
            case DiceEffectType.Water:          return "<color=#7fc8f0>물</color>: 수유만의 자원 (최대 6, 전투 동안 남는다). 쓰지 않은 기력이 라운드 끝에 물로 고이고, 기력이 모자라면 물로 대신 낸다";
            case DiceEffectType.Torrent:        return "<color=#7fc8f0>물살</color>: 쓸 때 고인 물을 n까지 쏟아, 물 1당 이 태엽판의 모든 칸 위력 +1";
            case DiceEffectType.Tide:           return "<color=#7fc8f0>밀물</color>: 굴릴 때 고인 물 2당 이 칸 위력 +1 (최대 +n). 물은 줄지 않는다";
            case DiceEffectType.Shot:           return "<color=#ffb066>발사</color>: 굴릴 때 탄 1발을 쓰고 위력 +n. 탄창의 마지막 한 발이면 두 배, 탄이 없으면 그대로 굴린다";
            case DiceEffectType.Reload:         return "<color=#ffb066>장전</color>: 탄 +n (최대 6발). 빈 탄창으로 라운드를 맞으면 저절로 가득 찬다";
            case DiceEffectType.Barrage:        return "<color=#ffb066>난사</color>: 남은 탄을 모두 쏴서 한 발에 피해 n";
            case DiceEffectType.Empty:          return "<color=#ffb066>빈 총</color>: 탄이 한 발도 없으면 이 칸 위력 +n";
            case DiceEffectType.Curse:          return "<color=#f08fb0>저주</color>: 사라지지 않고 쌓인다. 저주 5마다 모든 칸 위력 -1 (최대 -3). 저주받은 채 쓰러지면 다른 적에게 옮겨 간다";
            case DiceEffectType.CurseAll:       return "<color=#f08fb0>저주</color>: 사라지지 않고 쌓인다. 저주 5마다 모든 칸 위력 -1 (최대 -3). 저주받은 채 쓰러지면 다른 적에게 옮겨 간다";
            case DiceEffectType.Grudge:         return "<color=#f08fb0>원념</color>: 상대의 저주 3마다 이 칸 위력 +1 (최대 +n)";
            case DiceEffectType.Exorcise:       return "<color=#f08fb0>살풀이</color>: 상대의 저주를 모두 거두고, 거둔 저주 x n 만큼 피해";
            case DiceEffectType.Ring:           return "<color=#f08fb0>방울</color>: 무령의 방울이 n개 울린다. 저주를 걸 때도 하나씩 울리고, 일곱이 다 울리면 신내림";
            case DiceEffectType.Trance:         return "<color=#f08fb0>신내림</color>: 신내림 중이면 이 칸 위력 +n. 신내림은 한 라운드 동안 무령의 모든 칸 위력 +1, 거는 저주 +2";
            default:                            return null;
        }
    }

    /// <summary>효과의 짧은 이름 ("녹", "탄력") — 키워드로 찾을 때 쓴다. 용어 설명이 있으면 그 이름 그대로</summary>
    public static string EffectName(DiceEffectType type)
    {
        switch (type)
        {
            case DiceEffectType.RecoverKi:    return "기력 회복";
            case DiceEffectType.MaxKi:        return "최대 기력";
            case DiceEffectType.DrawCard:     return "뽑기";
            case DiceEffectType.Heal:         return "체력 회복";
            case DiceEffectType.PowerNextDie: return "다음 칸 강화";
            case DiceEffectType.Tension:      return "장력";
        }
        string k = Keyword(type);
        int from = k != null ? k.IndexOf('>') : -1, to = from >= 0 ? k.IndexOf('<', from) : -1;
        return to > from ? k.Substring(from + 1, to - from - 1) : type.ToString();
    }

    /// <summary>태엽판 자체에 붙은 키워드 (소멸 · 선천). 없으면 빈 문자열. 예: "소멸 · 선천"</summary>
    public static string CardKeywords(CardData card)
    {
        if (card == null) return "";
        if (card.exhaust && card.innate) return "소멸 · 선천";
        return card.exhaust ? "소멸" : card.innate ? "선천" : "";
    }

    /// <summary>태엽판에 쓰인 효과들의 용어 설명을 중복 없이 모은다 (없으면 빈 문자열).</summary>
    public static string Keywords(CardData card)
    {
        if (card == null || card.diceList == null) return "";
        HashSet<DiceEffectType> seen = new HashSet<DiceEffectType>();
        StringBuilder sb = new StringBuilder();
        if (card.requireTension > 0)
            sb.Append("<color=#ff9a4d>장력</color>: 적이 스킬을 쓸 때마다 차오르는 게이지(0~3단계). 이 단계 이상이어야 낼 수 있다");
        if (card.instant)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append("<color=#ffe08a>즉발</color>: 시계판에 놓지 않고, 손패에서 누르는 즉시 기력을 내고 효과가 발동한다");
            if (card.instantEffects != null)
                foreach (DiceEffect fx in card.instantEffects)
                {
                    if (fx == null || !seen.Add(fx.effect)) continue;
                    string k = Keyword(fx.effect);
                    if (k == null) continue;
                    sb.Append('\n');
                    sb.Append(k);
                }
        }
        foreach (DiceData die in card.diceList)
        {
            if (die == null || die.effects == null) continue;
            foreach (DiceEffect fx in die.effects)
            {
                if (fx == null || !seen.Add(fx.effect)) continue;
                string k = Keyword(fx.effect);
                if (k == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(k);
            }
        }
        return sb.ToString();
    }

    /// <summary>등급 이름 / 색</summary>
    /// <summary>
    /// 태엽판 자체에 붙는 용어 한 줄씩 (등급 · 흡수 · 뒤틀림). 정보창의 [용어]에 효과 용어보다 먼저 붙는다.
    /// 같은 개념은 한 단어로: 태엽판(카드) · 칸(주사위) · 맞물림(주사위 대결)
    /// </summary>
    public static string BaseTerms(CardData card, bool absorbed)
    {
        if (card == null) return "";
        StringBuilder sb = new StringBuilder();
        string rar = "#" + ColorUtility.ToHtmlStringRGB(RarityColor(card.rarity));
        switch (card.rarity)
        {
            case CardRarity.Precision:
                sb.Append($"<color={rar}>정밀</color>: 시계판에서 놓을 시각을 직접 고를 수 있다 · 쓸 때 컷인"); break;
            case CardRarity.Masterwork:
                sb.Append($"<color={rar}>걸작</color>: 정밀처럼 시각을 고를 수 있고, 맞물림에서 더 크게 터진다"); break;
            case CardRarity.Forbidden:
                sb.Append($"<color={rar}>금단</color>: 가장 강한 등급 · 시각을 고를 수 있다"); break;
        }
        if (absorbed)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append("<color=#c08cff>흡수</color>: 쓰러뜨린 적에게서 삼킨 태엽판\n<color=#c08cff>뒤틀림</color>: 흡수한 태엽판을 쓸 때 부작용이 날 확률 (높을수록 자주)");
        }
        return sb.ToString();
    }

    public static string RarityName(CardRarity r)
    {
        switch (r)
        {
            case CardRarity.Scrap:      return "고철";
            case CardRarity.Handmade:   return "수제";
            case CardRarity.Precision:  return "정밀";
            case CardRarity.Masterwork: return "걸작";
            case CardRarity.Forbidden:  return "금단";
            default:               return r.ToString();
        }
    }

    public static Color RarityColor(CardRarity r)
    {
        switch (r)
        {
            case CardRarity.Scrap:      return new Color(0.66f, 0.58f, 0.52f);   // 고철: 녹 낀 회갈색
            case CardRarity.Handmade:   return new Color(0.86f, 0.56f, 0.34f);   // 수제: 구리
            case CardRarity.Precision:  return new Color(0.40f, 0.82f, 0.76f);   // 정밀: 푸르게 담금질한 쇠
            case CardRarity.Masterwork: return new Color(1.00f, 0.80f, 0.30f);   // 걸작: 금
            case CardRarity.Forbidden:  return new Color(0.92f, 0.30f, 0.34f);   // 금단: 달군 쇠의 붉은빛
            default:               return Color.white;
        }
    }
}
