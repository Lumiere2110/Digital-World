// マッチング・部屋・中継の本体。通信の種類（Node / Cloudflare）には依存しない。
// ゲームの中身は見ない。試合を進めるのは参加者の1人（ホスト）で、ここはデータを渡すだけ。
export const VERSION = 1, WAIT = 15000, SILENT = 4000, GONE = 30000, MAX_CLIENTS = 400, MAX_BYTES = 65536, RATE = 150, ROOM_LIFE = 3 * 3600e3;
const int = (v, lo, hi, d) => (Number.isInteger(v) && v >= lo && v <= hi ? v : d);

export class Lobby {
  constructor({ now = Date.now, random = Math.random } = {}) { this.now = now; this.random = random; this.clients = new Set(); this.rooms = new Set(); this.ids = 1; }
  rand(n) { return Math.floor(this.random() * n); }
  shuffle(a) { for (let i = a.length - 1; i > 0; i--) { const j = this.rand(i + 1); [a[i], a[j]] = [a[j], a[i]]; } return a; }

  /** 接続。send(文字列かバイト列) と close() を渡すと、受け口を返す。 */
  connect(send, close) {
    const c = { id: this.ids++, send, close, room: null, seen: this.now(), quota: RATE, at: this.now(), misses: 0, name: 0, team: -1 };
    if (this.clients.size >= MAX_CLIENTS) { this.tell(c, { t: 'error', code: 'full' }); close(); return null; }
    this.clients.add(c); return c;
  }
  tell(c, o) { try { c.send(JSON.stringify(o)); } catch { /* 切れた相手は close で片づく */ } }
  all(r, o) { for (const c of r.players) this.tell(c, o); }

  /** 1秒あたりの数を超えた分は捨てる。 */
  allow(c) { const t = this.now(); c.quota = Math.min(RATE * 2, c.quota + (t - c.at) / 1000 * RATE); c.at = t; if (c.quota < 1) return false; c.quota--; return true; }

  message(c, data) {
    if (!this.clients.has(c) || !this.allow(c)) return; c.seen = this.now();
    if (typeof data !== 'string') { this.relay(c, data); return; }
    if (data.length > 1000) return; let m; try { m = JSON.parse(data); } catch { return; } if (!m || typeof m !== 'object') return;
    const r = c.room;
    switch (m.t) {
      case 'hello': if (m.v !== VERSION) { this.tell(c, { t: 'error', code: 'version' }); return; } c.ok = true; c.name = int(m.n, 0, 25599, 0); break;
      case 'random': if (c.ok && !r) this.random_(c); break;
      case 'create': if (c.ok && !r) { const n = this.open(false, 2, 2); n.code = this.code(); this.join(c, n); } break;
      case 'join': if (c.ok && !r) this.enter(c, m.code); break;
      case 'set': if (r && !r.random && r.state === 'lobby' && r.players[0] === c) { r.teams = int(m.teams, 2, 4, r.teams); r.size = int(m.size, 1, 5, r.size); r.difficulty = int(m.difficulty, 0, 2, r.difficulty); r.minutes = int(m.minutes, 5, 30, r.minutes); this.fit(r); this.show(r); } break;
      case 'team': if (r && !r.random && r.state === 'lobby') { const t = int(m.team, 0, r.teams - 1, -1); if (t >= 0 && r.players.filter(p => p !== c && p.team === t).length < r.size) { c.team = t; this.show(r); } else this.tell(c, { t: 'note', code: 'teamfull' }); } break;
      case 'start': if (r && !r.random && r.state === 'lobby' && r.players[0] === c) { if (r.players.length > r.teams * r.size) this.tell(c, { t: 'note', code: 'many' }); else this.start(r); } break;
      case 'over': if (r && r.state === 'play' && r.host === c.id) { if (r.random) { for (const p of r.players) p.room = null; this.rooms.delete(r); } else { r.state = 'lobby'; this.fit(r); this.show(r); } } break;
      case 'leave': this.leave(c); break;
    }
  }

  // ───── 部屋 ─────
  open(random, teams, size) { const r = { random, teams, size, difficulty: 1, minutes: 10, players: [], state: 'lobby', born: this.now(), code: null, host: 0, quiet: new Set() }; this.rooms.add(r); return r; }
  code() { for (;;) { const c = String(100000 + this.rand(900000)); if (![...this.rooms].some(r => r.code === c)) return c; } }
  enter(c, code) {
    const r = [...this.rooms].find(x => x.code && x.code === String(code)); const no = code2 => this.tell(c, { t: 'note', code: code2 });
    if (!r) { if (++c.misses >= 12) { this.tell(c, { t: 'error', code: 'misses' }); this.close(c); c.close(); } else no('noroom'); return; }        // 部屋IDの総当たりを防ぐ
    if (r.state !== 'lobby') return no('playing'); if (r.players.length >= r.teams * r.size) return no('roomfull'); this.join(c, r);
  }
  join(c, r) { c.room = r; c.team = -1; r.players.push(c); this.fit(r); this.show(r); }
  /** 設定が変わったあと、入りきらないチームの人を空いているチームへ移す。 */
  fit(r) { const n = Array(r.teams).fill(0); for (const p of r.players) { if (p.team < 0 || p.team >= r.teams || n[p.team] >= r.size) p.team = -1; else n[p.team]++; } for (const p of r.players) if (p.team < 0) { const t = n.indexOf(Math.min(...n)); if (n[t] < r.size) { p.team = t; n[t]++; } } }
  show(r) {
    const left = r.random ? Math.max(0, r.born + WAIT - this.now()) : 0;
    for (const p of r.players) this.tell(p, { t: 'room', random: r.random, code: r.code, teams: r.teams, size: r.size, difficulty: r.difficulty, minutes: r.minutes, left, owner: r.players[0].id, you: p.id, players: r.players.map(q => ({ id: q.id, n: q.name, team: r.random ? -1 : q.team })) });
  }
  random_(c) {
    let r = [...this.rooms].find(x => x.random && x.state === 'lobby' && x.players.length < x.teams * x.size); if (!r) r = this.open(true, 2 + this.rand(3), 1 + this.rand(5));
    this.join(c, r); if (r.players.length >= r.teams * r.size) this.start(r);
  }

  // ───── 試合 ─────
  start(r) {
    r.state = 'play'; r.quiet.clear(); const t = this.now(); for (const p of r.players) p.seen = t;
    if (r.random) { const order = this.shuffle([...Array(r.teams).keys()]); this.shuffle([...r.players]).forEach((p, i) => { p.team = order[i % r.teams]; }); } else this.fit(r);     // 人が偏らないように配る
    const n = Array(r.teams).fill(0), players = r.players.map(p => ({ id: p.id, n: p.name, team: p.team, seat: n[p.team]++ })); r.host = r.players[0].id; const seed = 1 + this.rand(99999);
    for (const p of r.players) this.tell(p, { t: 'start', random: r.random, code: r.code, teams: r.teams, size: r.size, difficulty: r.difficulty, minutes: r.minutes, seed, host: r.host, you: p.id, players });
  }
  /** 種類は先頭の1バイト：1＝状態（ホストだけ）、2＝操作、3＝画面からの操作（ホスト以外だけ）。 */
  relay(c, data) {
    const r = c.room; if (!r || r.state !== 'play' || data.length < 2 || data.length > MAX_BYTES) return; if (r.quiet.delete(c.id) && r.host !== c.id) { const h = r.players.find(p => p.id === r.host); if (h) this.tell(h, { t: 'full' }); }      // 戻ってきた人のために、全体を送り直してもらう
    if (data[0] === 1) { if (r.host !== c.id) return; for (const p of r.players) if (p !== c && !r.quiet.has(p.id)) try { p.send(data); } catch { /* 同上 */ } }
    else if ((data[0] === 2 || data[0] === 3) && r.host !== c.id && data.length < 400) { const h = r.players.find(p => p.id === r.host); if (!h) return; const out = new Uint8Array(data.length + 4); new DataView(out.buffer).setUint32(0, c.id); out.set(data, 4); try { h.send(out); } catch { /* 同上 */ } }
  }
  leave(c) {
    const r = c.room; if (!r) return; c.room = null; r.players = r.players.filter(p => p !== c); r.quiet.delete(c.id); if (r.players.length === 0) { this.rooms.delete(r); return; }
    if (r.state === 'lobby') { this.show(r); return; } if (r.host === c.id) r.host = this.pick(r).id; this.all(r, { t: 'host', id: r.host, gone: [c.id] });
  }
  pick(r) { return r.players.reduce((a, b) => (b.seen > a.seen ? b : a)); }
  close(c) { this.leave(c); this.clients.delete(c); }

  /** 0.5秒ごとに呼ぶ。締め切りと、黙ったホストの交代。 */
  tick() {
    const t = this.now();
    for (const r of [...this.rooms]) {
      if (r.state === 'lobby') { if (r.random && t - r.born >= WAIT) this.start(r); else if (!r.random && t - r.born > ROOM_LIFE) { for (const p of [...r.players]) { this.tell(p, { t: 'error', code: 'old' }); p.close(); this.close(p); } } continue; }
      const h = r.players.find(p => p.id === r.host); if (h && t - h.seen > SILENT) { const n = this.pick(r); if (n !== h && t - n.seen < 1500) { r.host = n.id; r.quiet.add(h.id); for (const p of r.players) if (p !== h) this.tell(p, { t: 'host', id: n.id, gone: [] }); this.tell(h, { t: 'host', id: n.id, gone: [] }); } }
      for (const p of [...r.players]) if (r.players.length > 1 && p.id !== r.host && t - p.seen > GONE) { this.tell(p, { t: 'error', code: 'away' }); p.close(); this.close(p); }
    }
  }
}
