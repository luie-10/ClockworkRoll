using System;

// 멀티 방 메시지 (서버 Server/cloudflare/src/room.js 머리말과 같은 모양). JsonUtility로 주고받는다.
// 서버는 규칙을 모른다 — payload는 그대로 중계하고, 순번(seq)만 붙여 모두에게 같은 순서로 뿌린다.

/// <summary>방 참가자 한 명</summary>
[Serializable]
public class NetMember
{
    public string id;
    public string name;
    public int seat;
    public bool ready;
    public bool connected;
}

/// <summary>대기실에서 고른 것 (시작할 때 방장이 모두의 것을 모아 start에 담는다)</summary>
[Serializable]
public class NetPick
{
    public int seat;
    public string name;
    public string character;   // CharacterData.characterName
    public string deck;        // 대전: 덱 JSON (편집기 덱 + 직접 만든 태엽판 정의) — 모험은 비움
}

/// <summary>계획 단계에 놓은 태엽판 하나 (손패 몇 번째 카드를 몇 시에 누구에게)</summary>
[Serializable]
public class NetCmd
{
    public int card;     // 손패 번호
    public int hour;     // 시각 (1~12, 시각을 고르지 않는 카드는 0)
    public int target;   // 노린 유닛 번호
    public int arg;      // 그 밖의 선택 (응수 등)
}

/// <summary>
/// start · msg에 실려 다니는 내용. 종류(kind)마다 쓰는 칸이 다르다 (안 쓰는 칸은 기본값).
///   pick    character, deck          — 대기실: 내가 고른 것
///   start   mode, picks              — 방장이 시작하며 (start 메시지의 payload)
///   commit  battle, round, node(자리), cmds, choice(지정한 적), text("auto" = 방장이 끊긴 자리 대신)
///   hash    battle, round, node, text — 라운드 시작 상태 요약 (어긋남 확인)
///   route   node                     — 방장이 고른 갈래길
///   reward  round, choice            — 보상 고르기 (-1 = 건너뛰기)
/// </summary>
[Serializable]
public class NetPayload
{
    public string kind;
    public int battle;   // 이 판에서 몇 번째 전투 (1부터)
    public int round;
    public string mode;
    public string character;
    public string deck;
    public NetPick[] picks;
    public NetCmd[] cmds;
    public int node;
    public int choice;
    public string text;
}

/// <summary>서버 ↔ 나 사이의 메시지 한 통 (t가 종류)</summary>
[Serializable]
public class NetMessage
{
    public string t;           // hello · welcome · members · ready · start · msg · error · ping · pong · replay
    public int seq;            // start · msg 순번 (방 안에서 1부터, 모두에게 같다)
    public int seed;           // start: 이 판의 난수 씨앗
    public int from;           // msg: 보낸 사람 자리
    public int seat;           // welcome: 내 자리
    public string mode;        // welcome: duel · adventure
    public string host;        // welcome · members: 방장 id
    public NetMember[] members;
    public bool started;
    public string code;        // error: full · started · bad_id · gone
    public bool ready;         // ready
    public string id;          // hello
    public string name;        // hello
    public NetPayload payload; // start · msg
}

/// <summary>재접속했을 때 시작 뒤의 모든 start · msg (따로 둔다 — NetMessage 안에 NetMessage[]를 두면 JsonUtility가 재귀로 본다)</summary>
[Serializable]
public class NetReplay
{
    public NetMessage[] log;
}

/// <summary>POST /api/room/create · GET /api/room/:code 응답</summary>
[Serializable]
public class NetRoomInfo
{
    public string code;
    public string mode;
    public int count;
    public int max;
    public bool started;
    public string error;
}

public static class NetModes
{
    public const string Duel = "duel";
    public const string Adventure = "adventure";

    public static string Label(string mode)
    {
        return mode == Duel ? "대전 (1:1)" : mode == Adventure ? "모험 (협동)" : mode;
    }

    public static int Max(string mode) { return mode == Duel ? 2 : 3; }
}
