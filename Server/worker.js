// Cloudflare Workers 用の入口。1つの Durable Object に全員をつなぐ（無料枠で動く大きさ）。
import { Lobby, MAX_BYTES } from './lobby.js';

export class Hub {
  constructor() { this.lobby = new Lobby(); this.timer = null; }
  async fetch(request) {
    if (request.headers.get('Upgrade') !== 'websocket') return new Response('DIGITAL WORLD server');
    const [client, server] = Object.values(new WebSocketPair()); server.accept(); server.binaryType = 'arraybuffer';
    const c = this.lobby.connect(d => server.send(d), () => server.close(1000)); if (!c) return new Response(null, { status: 101, webSocket: client });
    this.timer ??= setInterval(() => { this.lobby.tick(); if (this.lobby.clients.size === 0) { clearInterval(this.timer); this.timer = null; } }, 500);
    server.addEventListener('message', e => { if (typeof e.data === 'string') this.lobby.message(c, e.data); else if (e.data.byteLength <= MAX_BYTES) this.lobby.message(c, new Uint8Array(e.data)); });
    const end = () => { this.lobby.close(c); try { server.close(1000); } catch { /* もう閉じている */ } }; server.addEventListener('close', end); server.addEventListener('error', end);
    return new Response(null, { status: 101, webSocket: client });
  }
}
export default { fetch(request, env) { return env.HUB.get(env.HUB.idFromName('main')).fetch(request); } };
