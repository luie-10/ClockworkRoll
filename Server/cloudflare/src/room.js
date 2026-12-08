// CLOCKWORK ROLL — 멀티 방 (Durable Object, WebSocket Hibernation, SQLite 저장)
// 서버는 게임 규칙을 모른다: 입력 메시지에 순번(seq)을 붙여 모두에게 같은 순서로 중계만 한다 (lockstep).
// 방 하나 = Durable Object 하나 (idFromName(방 코드)). 상태는 SQLite에 두어 잠들었다 깨어나도 그대로다.
//
// 내부 경로 (index.js 가 넘겨 준다)
//   POST /init {mode}  → 201 새 방 / 409 이미 있는 방
//   GET  /info         → {mode, count, max, started} / 404
//   GET  /ws           → WebSocket 업그레이드 / 404
//
// WebSocket (JSON 텍스트)
//   C→S {"t":"hello","id","name"}      S→C {"t":"welcome","seat","mode","host","members":[...],"started"}
//                                       (시작된 방에 재접속하면 이어서 {"t":"replay","log":[...]} )
//                                       거절: {"t":"error","code":"full"|"started"} 뒤 닫음
//   C→S {"t":"ready","ready":bool}     S→* {"t":"members","host","members":[...]}
//   C→S {"t":"start","payload":{}}     S→* {"t":"start","seq","seed","payload"}       (방장만, 한 번)
//   C→S {"t":"msg","payload":{}}       S→* {"t":"msg","seq","from":seat,"payload"}   (보낸 사람 포함)
//   C→S {"t":"ping"}                   S→C {"t":"pong"}

export const MODES = { duel: 2, adventure: 3 };
const IDLE_MS = 2 * 3600 * 1000;       // 아무도 없이 이만큼 지나면 방을 지운다
const MAX_MSG_BYTES = 32 * 1024;       // 이보다 큰 메시지는 무시
const REPLAY_CHUNK = 512 * 1024;       // replay 한 통의 대략적인 최대 크기 (넘으면 여러 통으로 나눔)
const MAX_NAME = 16;

const enc = new TextEncoder();
const cleanId = (id) => (typeof id === "string" && /^[A-Za-z0-9_.:-]{1,64}$/.test(id) ? id : null);
function cleanName(name) {
  if (typeof name !== "string") return null;
  const n = name.replace(/[\u0000-\u001f\u007f<>]/g, "").trim().slice(0, MAX_NAME);
  return n.length > 0 ? n : null;
}
const json = (status, body) =>
  new Response(body == null ? null : JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store" },
  });

export class Room {
  constructor(ctx, env) {
    this.ctx = ctx;
    this.env = env;
    this.sql = ctx.storage.sql; // 표는 /init 때 만든다 — 없는 코드를 물어봐도 저장소가 생기지 않게
    this.s = undefined; // 방 상태 캐시 — undefined: 아직 안 읽음, null: 방 없음
  }

  tables() {
    this.sql.exec(`CREATE TABLE IF NOT EXISTS room (k INTEGER PRIMARY KEY CHECK (k = 1), state TEXT NOT NULL)`);
    this.sql.exec(`CREATE TABLE IF NOT EXISTS log (seq INTEGER PRIMARY KEY, body TEXT NOT NULL)`);
  }

  // ─────────────────────────── 상태 ───────────────────────────
  // { code, mode, max, started, host, seq, seed, members: [{id, name, seat, ready}] }

  get state() {
    if (this.s === undefined) {
      const made = this.sql.exec("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'room'").toArray().length > 0;
      const row = made ? this.sql.exec("SELECT state FROM room WHERE k = 1").toArray()[0] : null;
      this.s = row ? JSON.parse(row.state) : null;
    }
    return this.s;
  }
  save() {
    this.sql.exec("INSERT INTO room (k, state) VALUES (1, ?) ON CONFLICT(k) DO UPDATE SET state = excluded.state", JSON.stringify(this.s));
  }

  /** 지금 열려 있고 hello를 마친 소켓들 (except는 빼고) */
  joined(except) {
    const out = [];
    for (const ws of this.ctx.getWebSockets()) {
      if (ws === except || ws.readyState !== WebSocket.OPEN) continue;
      const a = ws.deserializeAttachment();
      if (a && a.id) out.push({ ws, a });
    }
    return out;
  }
  connectedIds(except) {
    return new Set(this.joined(except).map((j) => j.a.id));
  }

  memberList(except) {
    const on = this.connectedIds(except);
    return this.state.members
      .slice()
      .sort((x, y) => x.seat - y.seat)
      .map((m) => ({ id: m.id, name: m.name, seat: m.seat, ready: !!m.ready, connected: on.has(m.id) }));
  }

  /** 방장이 연결돼 있지 않으면 연결된 사람 중 seat가 가장 작은 사람에게 넘긴다 */
  fixHost(except) {
    const s = this.state, on = this.connectedIds(except);
    if (s.host && on.has(s.host) && s.members.some((m) => m.id === s.host)) return;
    const next = s.members.filter((m) => on.has(m.id)).sort((x, y) => x.seat - y.seat)[0];
    if (next) s.host = next.id;
    else if (!s.members.some((m) => m.id === s.host)) s.host = null;
  }

  broadcast(text, except) {
    for (const { ws } of this.joined(except)) {
      try { ws.send(text); } catch { /* 닫히는 중 */ }
    }
  }
  sendMembers(except) {
    this.broadcast(JSON.stringify({ t: "members", host: this.state.host, members: this.memberList(except) }), except);
  }

  // ─────────────────────────── HTTP ───────────────────────────

  async fetch(req) {
    const url = new URL(req.url);
    const s = this.state;

    if (url.pathname === "/init" && req.method === "POST") {
      if (s) return json(409, { error: "exists" });
      const b = await req.json().catch(() => null);
      const mode = b && b.mode;
      if (!MODES[mode]) return json(400, { error: "bad mode" });
      this.tables();
      this.s ={ code: String(b.code || ""), mode, max: MODES[mode], started: false, host: null, seq: 0, seed: 0, members: [] };
      this.save();
      await this.ctx.storage.setAlarm(Date.now() + IDLE_MS); // 아무도 안 들어와도 치운다
      return json(201, { code: this.s.code });
    }

    if (!s) return json(404, { error: "no such room" });

    if (url.pathname === "/info" && req.method === "GET") {
      return json(200, { mode: s.mode, count: this.connectedIds().size, max: s.max, started: s.started });
    }

    if (url.pathname === "/ws" && req.method === "GET") {
      if ((req.headers.get("Upgrade") || "").toLowerCase() !== "websocket") return json(426, { error: "expected websocket" });
      const pair = new WebSocketPair();
      this.ctx.acceptWebSocket(pair[1]);
      pair[1].serializeAttachment(null); // hello 전
      return new Response(null, { status: 101, webSocket: pair[0] });
    }

    return json(404, { error: "not found" });
  }

  // ─────────────────────────── WebSocket ───────────────────────────

  async webSocketMessage(ws, message) {
    if (typeof message !== "string") return;
    if (message.length > MAX_MSG_BYTES || (message.length * 3 > MAX_MSG_BYTES && enc.encode(message).length > MAX_MSG_BYTES)) return;
    let m;
    try { m = JSON.parse(message); } catch { return; }
    if (!m || typeof m !== "object") return;

    if (m.t === "ping") { ws.send('{"t":"pong"}'); return; }

    const s = this.state;
    if (!s) { this.reject(ws, "gone"); return; }

    const me = ws.deserializeAttachment();
    if (m.t === "hello") { if (!me) await this.hello(ws, m); return; }
    if (!me) return; // hello 전에는 ping만

    switch (m.t) {
      case "ready": {
        const member = s.members.find((x) => x.id === me.id);
        if (!member) return;
        member.ready = !!m.ready;
        this.save();
        this.sendMembers();
        return;
      }
      case "start": {
        if (s.started || s.host !== me.id) return;
        s.started = true;
        s.seed = crypto.getRandomValues(new Int32Array(1))[0]; // C# int 범위
        s.seq += 1;
        const out = JSON.stringify({ t: "start", seq: s.seq, seed: s.seed, payload: m.payload ?? {} });
        this.sql.exec("INSERT INTO log (seq, body) VALUES (?, ?)", s.seq, out);
        this.save();
        this.broadcast(out);
        return;
      }
      case "msg": {
        s.seq += 1;
        const out = JSON.stringify({ t: "msg", seq: s.seq, from: me.seat, payload: m.payload ?? {} });
        if (s.started) this.sql.exec("INSERT INTO log (seq, body) VALUES (?, ?)", s.seq, out);
        this.save();
        this.broadcast(out);
        return;
      }
    }
  }

  async hello(ws, m) {
    const s = this.state;
    const id = cleanId(m.id);
    if (!id) { this.reject(ws, "bad_id"); return; }
    const name = cleanName(m.name);

    let member = s.members.find((x) => x.id === id);
    if (member) {
      // 재접속 — 같은 seat. 같은 id로 열려 있던 옛 소켓은 닫는다
      if (name) member.name = name;
      for (const { ws: old, a } of this.joined(ws)) {
        if (a.id !== id) continue;
        old.serializeAttachment(null);
        try { old.close(4000, "replaced"); } catch { /* 이미 닫힘 */ }
      }
    } else {
      if (s.started) { this.reject(ws, "started"); return; }
      if (s.members.length >= s.max) {
        // 시작 전이면 연결이 끊긴 사람의 자리를 내준다
        const on = this.connectedIds(ws);
        const gone = s.members.filter((x) => !on.has(x.id)).sort((x, y) => y.seat - x.seat)[0];
        if (!gone) { this.reject(ws, "full"); return; }
        s.members = s.members.filter((x) => x !== gone);
      }
      let seat = 0;
      while (s.members.some((x) => x.seat === seat)) seat++;
      member = { id, name: name || `P${seat + 1}`, seat, ready: false };
      s.members.push(member);
    }

    ws.serializeAttachment({ id, seat: member.seat });
    this.fixHost();
    this.save();

    ws.send(JSON.stringify({ t: "welcome", seat: member.seat, mode: s.mode, host: s.host, members: this.memberList(), started: s.started }));
    if (s.started) this.sendReplay(ws);
    this.sendMembers();
    await this.ctx.storage.deleteAlarm();
  }

  /** 시작 뒤 뿌린 모든 메시지 — 아주 길면 여러 통으로 나눠 보낸다 (각 통 안의 seq 순서대로 처리하면 된다) */
  sendReplay(ws) {
    let parts = [], size = 0;
    const flush = () => {
      ws.send(`{"t":"replay","log":[${parts.join(",")}]}`);
      parts = [];
      size = 0;
    };
    for (const row of this.sql.exec("SELECT body FROM log ORDER BY seq")) {
      if (size > 0 && size + row.body.length > REPLAY_CHUNK) flush();
      parts.push(row.body);
      size += row.body.length + 1;
    }
    if (parts.length > 0 || size === 0) flush();
  }

  reject(ws, code) {
    try {
      ws.send(JSON.stringify({ t: "error", code }));
      ws.close(4001, code);
    } catch { /* 이미 닫힘 */ }
  }

  async webSocketClose(ws, code) {
    try { ws.close(code === 1005 || code === 1006 || code === 1015 ? 1000 : code, "bye"); } catch { /* 이미 닫힘 */ }
    await this.left(ws);
  }
  async webSocketError(ws) {
    await this.left(ws);
  }

  async left(ws) {
    const s = this.state;
    if (!s) return;
    const a = ws.deserializeAttachment();
    if (a && a.id) {
      this.fixHost(ws);
      this.save();
      this.sendMembers(ws);
    }
    if (this.joined(ws).length === 0) await this.ctx.storage.setAlarm(Date.now() + IDLE_MS);
  }

  async alarm() {
    if (this.joined().length > 0) return; // 누가 있으면 둔다 — 다 나가면 다시 건다
    await this.ctx.storage.deleteAll();
    this.s = null;
  }
}
