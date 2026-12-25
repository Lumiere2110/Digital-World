// Cloudflare の部品をまねて、入口（worker.js）が正しくつながるかを確かめる。
import test from 'node:test'; import assert from 'node:assert/strict'; import worker, { Hub } from './worker.js';
class Sock extends EventTarget { constructor() { super(); this.sent = []; } accept() {} send(d) { this.sent.push(d); } close() { this.closed = true; } from(data) { this.dispatchEvent(Object.assign(new Event('message'), { data })); } }
test('入口が全員を同じ部屋係につなぎ、15秒で試合が始まる', async t => {
  t.mock.timers.enable({ apis: ['setInterval', 'Date'] }); const pairs = [], hub = new Hub(); globalThis.WebSocketPair = class { constructor() { this[0] = {}; this[1] = new Sock(); pairs.push(this[1]); } }; globalThis.Response = class { constructor(b, o = {}) { this.body = b; this.status = o.status ?? 200; this.webSocket = o.webSocket; } };
  const env = { HUB: { idFromName: n => n, get: n => { assert.equal(n, 'main'); return hub; } } }, ask = up => worker.fetch({ headers: new Map(up ? [['Upgrade', 'websocket']] : []) }, env); assert.equal((await ask(false)).status, 200); for (let i = 0; i < 2; i++) { const r = await ask(true); assert.equal(r.status, 101); assert.ok(r.webSocket); }
  hub.lobby.random = () => 0.5; for (const p of pairs) { p.from('{"t":"hello","v":1,"n":3}'); p.from('{"t":"random"}'); } t.mock.timers.tick(15500); const start = p => p.sent.filter(d => typeof d === 'string').map(JSON.parse).find(m => m.t === 'start'); assert.equal(start(pairs[0]).seed, start(pairs[1]).seed);
  pairs[0].from(new Uint8Array([1, 7]).buffer); assert.deepEqual([...pairs[1].sent.at(-1)], [1, 7]); pairs[0].dispatchEvent(new Event('close')); assert.equal(JSON.parse(pairs[1].sent.at(-1)).t, 'host'); pairs[1].dispatchEvent(new Event('close')); t.mock.timers.tick(500); assert.equal(hub.timer, null);
});
