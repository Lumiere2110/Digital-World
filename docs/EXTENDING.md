# 足し方

どれも、ルールは `Core`、見た目は `Runtime` に分かれている。`Core` を変えたら `bash tools/test.sh` を実行する。CPU同士の試合の統計（決着のつき方・勝ちの偏り）も出る。

| 足すもの | 場所 |
|---|---|
| 武器・防具・消耗品 | `Core/Items.cs` の `Items.All` に1行。製作台と市場には自動で並ぶ。武器の形は `Runtime/Models.cs` の `WeaponModels.Build`、発射音は `Sfx.Make` |
| 攻撃の属性 | `Element` に追加し、当たったときの効果を `Core/Combat.cs` の `Afflict` に、色を `Look.Item` に書く |
| 消耗品の効果 | `Core/Combat.cs` の `Use` |
| 拠点の設備 | `StructKind` に追加し、名前と説明を `Structure`、動きを `StepStructures`、費用を `BuildCost`、形を `StructureView.Make`、選択肢を `Ui.DrawSlot` に書く |
| 中立サーバー | `SiteKind` と `Site`（条件・効果の文）、配置を `Core/Layout.cs`、占領の処理を `Core/Field.cs`、建物を `MapView.Building` に書く |
| パケット君の種類 | `PacketKind`、出現率 `Kind()`、中身 `Load()`、帯の色 `PacketView.Band` |
| CPUの行動 | `Core/Brain.cs`。人間と同じ `Command` を書くだけにして、状態を直接変えない |
| 練習で変えられるルール | `Match.cs` の `Rules` に項目を足して効かせ、`Runtime/Menu.cs` の `DrawRules` にボタンを足す |
| チュートリアルの課題 | `Core/Lesson.cs` に `Add(…)` を1つ足す。`LessonTests` にも、その課題の進め方を足す |
| 試合の状態（新しい変数） | `Core/Net.cs` の `Sync` に1行足す。書き忘れると、オンラインのほかの人に伝わらない。通信の形が変わるので、`Online.Version` と `Server/lobby.js` の `VERSION` を1つ上げる |
| 画面からの操作 | `Core/Acts.cs` の `Do` と `Match.Act` に足し、画面からは `game.Act` で呼ぶ |
