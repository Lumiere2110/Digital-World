// 手元で確認するためのサーバー：node Server/local.js [ポート]。このPCの中からだけつながる。外部のパッケージは使わない。
import http from 'node:http'; import crypto from 'node:crypto'; import { Lobby, MAX_BYTES } from './lobby.js';
const lobby = new Lobby(), port = Number(process.argv[2]) || 8787, lag = Number(process.env.LAG) || 0;      // LAG＝片道の遅れ（ミリ秒）
const later = f => (lag ? setTimeout(f, lag) : f());
http.createServer((q, s) => { s.end(JSON.stringify({ clients: lobby.clients.size, rooms: [...lobby.rooms].map(r => ({ code: r.code, state: r.state, random: r.random, teams: r.teams, size: r.size, players: r.players.length, host: r.host })) })); }).on('upgrade', (q, k) => {
  k.setNoDelay(true); k.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + crypto.createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n');
  const frame = (op, b) => { const h = b.length < 126 ? Buffer.from([128 | op, b.length]) : b.length < 65536 ? Buffer.from([128 | op, 126, b.length >> 8, b.length & 255]) : (() => { const x = Buffer.alloc(10); x[0] = 128 | op; x[1] = 127; x.writeBigUInt64BE(BigInt(b.length), 2); return x; })(); if (!k.destroyed) k.write(Buffer.concat([h, b])); };
  const c = lobby.connect(d => { const b = Buffer.from(d); later(() => frame(typeof d === 'string' ? 1 : 2, b)); }, () => later(() => { frame(8, Buffer.from([3, 232])); k.end(); })); if (!c) return;
  let buf = Buffer.alloc(0), parts = [], kind = 0;
  k.on('data', d => {
    buf = Buffer.concat([buf, d]);
    while (buf.length >= 2) {
      let n = buf[1] & 127, at = 2; if (n === 126) { if (buf.length < 4) return; n = buf.readUInt16BE(2); at = 4; } else if (n === 127) { if (buf.length < 10) return; n = Number(buf.readBigUInt64BE(2)); at = 10; } if (n > MAX_BYTES) { k.destroy(); return; }
      const masked = buf[1] & 128; if (buf.length < at + (masked ? 4 : 0) + n) return; const op = buf[0] & 15, fin = buf[0] & 128, mask = masked ? buf.subarray(at, at + 4) : null; if (masked) at += 4; const body = Buffer.from(buf.subarray(at, at + n)); if (mask) for (let i = 0; i < n; i++) body[i] ^= mask[i & 3]; buf = buf.subarray(at + n);
      if (op === 8) { frame(8, body); k.end(); return; } if (op === 9) { frame(10, body); continue; } if (op === 10) continue; if (op) kind = op; parts.push(body); if (!fin) continue; const all = Buffer.concat(parts), text = kind === 1; parts = []; later(() => lobby.message(c, text ? all.toString() : new Uint8Array(all)));
    }
  });
  k.on('close', () => lobby.close(c)); k.on('error', () => lobby.close(c));
}).listen(port, '127.0.0.1', () => console.log('ws://localhost:' + port + (lag ? '（片道の遅れ ' + lag + 'ms）' : '')));
setInterval(() => lobby.tick(), 500);
