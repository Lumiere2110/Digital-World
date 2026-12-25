# 中継サーバー

オンライン対戦の、マッチング・部屋・データの受け渡しをする。本体は `lobby.js` で、外部のパッケージは使わない。

| ファイル | 役割 |
|---|---|
| `lobby.js` | 部屋とマッチングの本体 |
| `worker.js`・`wrangler.toml` | Cloudflare Workers（Durable Objects）で動かす入口 |
| `local.js` | 手元で動かす入口。`node local.js 8787`（`LAG=80` で片道80ミリ秒の遅れをつけられる） |

テスト：`node --test`

## 公開の手順
Cloudflare のアカウント（無料プランでよい）が必要。

1. このフォルダで `npx wrangler login` を実行し、ブラウザで許可する。
2. `npx wrangler deploy` を実行する。`https://digital-world.（自分の名前）.workers.dev` のようなアドレスが表示される。
3. `Assets/DigitalWorld/Resources/DW_Server.txt` に、`https` を `wss` に変えたアドレスを1行で書く。
4. ゲームをビルドして公開する。空のままなら、ゲームには「サーバーの準備中」と表示される。

## 無料プランの上限
Durable Objects の無料枠は、1日10万リクエスト・13,000 GB秒（受信メッセージは20件で1リクエスト）。4人が遊ぶ試合で、合計およそ1日9時間分（計算上の値で、実測ではない）。超えた日は、つながらなくなることがある。

## 手元で試す
- Windows 版：`DigitalWorld.exe -dw-server ws://127.0.0.1:8787`
- ブラウザ版：アドレスの最後に `?server=8787` を付ける。このPCの中のサーバーにだけつながる。
