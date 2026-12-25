# DIGITAL WORLD

ネットワークの世界を舞台にした、3Dのチーム対戦・戦略アクションゲーム。サーバーは城、ファイアウォールは城門、回線は道。パケットの戦士になって、敵の城にある**拠点サーバー**を落とす。

![城](docs/images/castle.png)

| 戦闘 | 中立サーバー | 地図と命令 |
|---|---|---|
| ![戦闘](docs/images/shoot.png) | ![中央](docs/images/center.png) | ![地図](docs/images/map.png) |

## 遊び方
1. [ブラウザ版](https://lumiere2110.github.io/Digital-World/)を開く。または [Release](https://github.com/Lumiere2110/Digital-World/releases/latest) の zip を展開し、`DigitalWorld.exe` を起動する（Windows）。
2. チームの数（2〜4）、人数（1〜5）、CPUの強さ、制限時間、自分のチームを選んで「試合を始める」。
3. パケット君から資金と素材を集め、サーバーを占領し、装備と拠点を強くして、敵の拠点サーバーを壊す。

人間は1人で、ほかのメンバーはCPUが動かす。**オンライン対戦には対応していない。**

| 操作 | キー |
|---|---|
| 移動・ダッシュ・ジャンプ・回避 | WASD・Shift・Space・C（Windows版は Ctrl も） |
| 攻撃・防御／狙う | 左クリック・右クリック |
| 武器の持ちかえ・装填 | Q（1・2・ホイール）・R |
| 近くのものを使う・パケット君を調べる | E・F |
| アイテム | 3〜9 |
| 持ち物・地図・味方への命令・メニュー | Tab・M・T・Esc |

## 主な要素
- **武器10種**：分割して飛ぶ剣、感染・グリッチ・過負荷・追跡・侵入・暗号の効果。効果は、もとになったネットワークの仕組みに合わせてある。
- **中立サーバー6種・9か所**：施設ごとに占領の条件と効果が違う。奪い返すこともできる。
- **パケット君**：白いダンボールを運んで回線を歩く。中には罠もあり、差出人の名前が一文字だけ違う。ルーターをハッキングすると行き先が変わる。
- **拠点**：防衛タワー・監視・修復・通信遮断・防衛CPUを設置し、強化する。チェストはチームで共有。
- **ドロップのルール**：倒されたとき何を失うかが、画面の左下にいつも表示される。

決めたルールと数値は [docs/DESIGN.md](docs/DESIGN.md)、武器や施設の足し方は [docs/EXTENDING.md](docs/EXTENDING.md) にある。

## 開発
- Unity 6000.6.3f1（URP・Input System・UI Toolkit）。モデル・効果音・曲・画面はすべてコードで作っている。
- `Core` は Unity に依存しない C# で、試合のルールだけを持つ。`Runtime` はそれを描き、キー入力を渡す。

```
Assets/DigitalWorld/Core      ルール（試合・戦闘・施設・CPU・マップ）
Assets/DigitalWorld/Runtime   描画・操作・画面・音
Assets/DigitalWorld/Editor    描画設定とビルド
Tests.DotNet                  ルールのテストと、CPU同士の試合
tools/test.sh                 テスト（Unity 不要）
tools/play-check.sh           ビルドして自動で遊び、画面を保存する
tools/build-web.sh            ブラウザ版を作る（公開は publish-web.sh）
tools/pack-windows.sh         配布用の zip を作る
```

## 使っているもの
- フォント：Noto Sans JP（SIL Open Font License、`Assets/DigitalWorld/Resources/Fonts` に同梱）
