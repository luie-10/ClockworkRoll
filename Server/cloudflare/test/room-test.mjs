// 방(Room) 기능 확인 — `npx wrangler dev` 를 띄운 뒤:  node test/room-test.mjs [주소]
// 기본 주소 http://127.0.0.1:8787 . Node 22 이상 (내장 WebSocket).

const BASE = (process.argv[2] || process.env.ROOM_BASE || "http://127.0.0.1:8787").replace(/\/$/, "");
const WS_BASE = BASE.replace(/^http/, "ws");
const run = Date.now().toString(36);

let passed = 0;
function ok(cond, what) {
  if (!cond) throw new Error("실패: " + what);
  passed++;
  console.log("  ✓ " + what);
}
const eq = (a, b) => JSON.stringify(a) === JSON.stringify(b);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** 받은 메시지를 모두 쌓아 두고 조건에 맞는 것을 기다리는 클라이언트 */
class Client {
  constructor(code, id, name) {
    this.id = id;
    this.name = name;
    this.got = [];
    this.waiters = [];
    this.closed = false;
    this.ws = new WebSocket(`${WS_BASE}/api/room/${code}/ws`);
    this.ws.addEventListener("message", (e) => {
      const m = JSON.parse(e.data);
      this.got.push(m);
      this.waiters = this.waiters.filter((w) => !w(m));
    });
    this.ws.addEventListener("close", () => { this.closed = true; this.waiters.forEach((w) => w(null)); });
    this.opened = new Promise((res, rej) => {
      this.ws.addEventListener("open", res, { once: true });
      this.ws.addEventListener("error", () => rej(new Error("연결 실패")), { once: true });
    });
  }
  send(o) { this.ws.send(typeof o === "string" ? o : JSON.stringify(o)); }
  async hello() { await this.opened; this.send({ t: "hello", id: this.id, name: this.name }); return this.wait((m) => m.t === "welcome" || m.t === "error"); }
  /** 지금까지 받은 것 중 from 번째 이후에서 찾고, 없으면 올 때까지 기다린다 */
  wait(pred, ms = 3000, from = 0) {
    const have = this.got.slice(from).find(pred);
    if (have) return Promise.resolve(have);
    return new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error(`${this.name}: 기다리다 시간 초과`)), ms);
      this.waiters.push((m) => {
        if (m === null) { clearTimeout(t); rej(new Error(`${this.name}: 연결이 닫힘`)); return true; }
        if (pred(m)) { clearTimeout(t); res(m); return true; }
        return false;
      });
    });
  }
  waitClosed(ms = 3000) {
    if (this.closed) return Promise.resolve();
    return new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error(`${this.name}: 닫히지 않음`)), ms);
      this.ws.addEventListener("close", () => { clearTimeout(t); res(); }, { once: true });
    });
  }
  seqLog() { return this.got.filter((m) => m.t === "start" || m.t === "msg"); }
  close() { this.ws.close(1000); return this.waitClosed(); }
}

async function api(method, path, body) {
  const r = await fetch(BASE + path, { method, headers: { "Content-Type": "application/json" }, body: body && JSON.stringify(body) });
  return { status: r.status, body: await r.json().catch(() => null) };
}

async function main() {
  console.log(`방 테스트 → ${BASE}`);

  // ── 방 만들기 · 정보
  ok((await api("POST", "/api/room/create", { mode: "chess" })).status === 400, "없는 모드는 400");
  const created = await api("POST", "/api/room/create", { mode: "duel" });
  const code = created.body && created.body.code;
  ok(created.status === 200 && /^[A-HJKMNP-Z2-9]{4}$/.test(code), `방 생성 → 코드 ${code}`);
  let info = await api("GET", `/api/room/${code}`);
  ok(info.status === 200 && eq(info.body, { mode: "duel", count: 0, max: 2, started: false }), "방 정보 {duel, 0/2, 시작 전}");
  ok((await api("GET", `/api/room/${code.toLowerCase()}`)).status === 200, "소문자 코드도 같은 방");
  const missing = code === "ZZZZ" ? "YYYY" : "ZZZZ";
  ok((await api("GET", `/api/room/${missing}`)).status === 404, "없는 방은 404");
  const adv = await api("POST", "/api/room/create", { mode: "adventure" });
  ok(adv.status === 200 && (await api("GET", `/api/room/${adv.body.code}`)).body.max === 3, "모험 방 정원 3");

  // ── 접속
  const A = new Client(code, `A-${run}`, "앨리스");
  const B = new Client(code, `B-${run}`, "밥");
  const wA = await A.hello();
  ok(wA.t === "welcome" && wA.seat === 0 && wA.host === A.id && wA.mode === "duel" && wA.started === false, "A 입장: seat 0, 방장");
  const wB = await B.hello();
  ok(wB.t === "welcome" && wB.seat === 1 && wB.host === A.id && wB.members.length === 2, "B 입장: seat 1, 명단 2명");
  const memA = await A.wait((m) => m.t === "members" && m.members.length === 2);
  ok(memA.members.every((m) => m.connected) && memA.members[1].name === "밥", "A가 갱신된 명단을 받음");
  info = await api("GET", `/api/room/${code}`);
  ok(info.body.count === 2, "방 정보 count 2");

  const C = new Client(code, `C-${run}`, "캐럴");
  const eC = await C.hello();
  ok(eC.t === "error" && eC.code === "full", "세 번째 사람 → error full");
  await C.waitClosed();
  ok(C.closed, "거절된 연결은 닫힘");

  // ── ping · 크기 제한
  A.send({ t: "ping" });
  await A.wait((m) => m.t === "pong");
  ok(true, "ping → pong");
  const before = A.got.length;
  A.send({ t: "msg", payload: { big: "x".repeat(40 * 1024) } });
  A.send({ t: "ping" });
  await A.wait((m) => m.t === "pong", 3000, before);
  ok(!A.got.slice(before).some((m) => m.t === "msg"), "32KB 넘는 메시지는 무시");

  // ── ready
  A.send({ t: "ready", ready: true });
  B.send({ t: "ready", ready: true });
  const allReady = (m) => m.t === "members" && m.members.length === 2 && m.members.every((x) => x.ready);
  await A.wait(allReady);
  await B.wait(allReady);
  ok(true, "둘 다 ready → 명단에 반영");

  // ── start: 방장만
  B.send({ t: "start", payload: { who: "B" } });
  await sleep(300);
  ok(!A.got.some((m) => m.t === "start"), "방장 아닌 B의 start는 무시");
  A.send({ t: "start", payload: { deck: "clock", n: 3 } });
  const sA = await A.wait((m) => m.t === "start");
  const sB = await B.wait((m) => m.t === "start");
  ok(Number.isInteger(sA.seed) && sA.seed >= -2147483648 && sA.seed <= 2147483647, `seed 32비트 정수 (${sA.seed})`);
  ok(eq(sA, sB) && sA.payload.deck === "clock", "둘이 받은 start(seq·seed·payload)가 같음");
  info = await api("GET", `/api/room/${code}`);
  ok(info.body.started === true, "방 정보 started");
  A.send({ t: "start", payload: {} });

  // ── msg: 둘이 마구 보내도 같은 순서
  for (let i = 0; i < 10; i++) {
    A.send({ t: "msg", payload: { k: "a", i } });
    B.send({ t: "msg", payload: { k: "b", i } });
  }
  const last = (c) => c.wait(() => c.seqLog().filter((m) => m.t === "msg").length >= 20, 5000);
  await last(A);
  await last(B);
  const logA = A.seqLog(), logB = B.seqLog();
  ok(eq(logA, logB), "A와 B가 본 start+msg 순서가 완전히 같음");
  ok(logA.every((m, i) => i === 0 || m.seq === logA[i - 1].seq + 1), "seq가 1씩 늘어남");
  ok(logA.filter((m) => m.t === "start").length === 1, "두 번째 start는 무시");
  ok(logA.filter((m) => m.from === 0).length === 10 && logA.filter((m) => m.from === 1).length === 10, "from = 보낸 사람 seat");

  // ── 시작된 방에 새 사람
  const D = new Client(code, `D-${run}`, "데이브");
  const eD = await D.hello();
  ok(eD.t === "error" && eD.code === "started", "시작된 방에 새 사람 → error started");

  // ── B가 끊고, 그동안 A가 보내고, B가 재접속 → replay
  await B.close();
  const memGone = await A.wait((m) => m.t === "members" && m.members.some((x) => x.id === B.id && !x.connected));
  ok(memGone.host === A.id, "B가 나가면 A에게 명단(B connected:false)");
  A.send({ t: "msg", payload: { k: "while-away" } });
  await A.wait((m) => m.t === "msg" && m.payload.k === "while-away");
  const B2 = new Client(code, B.id, "밥2");
  const wB2 = await B2.hello();
  ok(wB2.t === "welcome" && wB2.seat === 1 && wB2.started === true, "B 재접속: 같은 seat 1");
  const rep = await B2.wait((m) => m.t === "replay");
  ok(eq(rep.log, A.seqLog()), `replay = 시작 뒤 모든 메시지 (${rep.log.length}개, 자리 비운 사이 것 포함)`);
  const memBack = await A.wait((m) => m.t === "members" && m.members.find((x) => x.id === B.id)?.connected && m.members.find((x) => x.id === B.id).name === "밥2");
  ok(!!memBack, "재접속하면 명단에 다시 connected");
  B2.send({ t: "msg", payload: { k: "back" } });
  const back = await A.wait((m) => m.t === "msg" && m.payload.k === "back");
  ok(back.from === 1 && back.seq === rep.log[rep.log.length - 1].seq + 1, "재접속 뒤 메시지도 순번이 이어짐");

  // ── 방장 넘기기
  await A.close();
  const hostB = await B2.wait((m) => m.t === "members" && m.host === B.id);
  ok(!!hostB, "방장 A가 나가면 연결된 B가 방장");

  // ── 시작 전 방: 끊긴 사람 자리는 새 사람에게
  const lobby = (await api("POST", "/api/room/create", { mode: "duel" })).body.code;
  const L1 = new Client(lobby, `L1-${run}`, "하나"), L2 = new Client(lobby, `L2-${run}`, "둘");
  await L1.hello(); await L2.hello();
  await L2.close();
  const L3 = new Client(lobby, `L3-${run}`, "셋");
  const wL3 = await L3.hello();
  ok(wL3.t === "welcome" && wL3.seat === 1 && wL3.members.length === 2, "시작 전에는 끊긴 사람 자리를 새 사람이 받음");

  for (const c of [B2, L1, L3]) await c.close();
  console.log(`\n통과 ${passed}개`);
}

main().then(
  () => process.exit(0),
  (e) => { console.error("\n" + e.message); process.exit(1); },
);
