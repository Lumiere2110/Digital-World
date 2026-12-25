using System;
using System.Collections.Generic;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static DigitalWorld.Game.UiKit;

namespace DigitalWorld.Game
{
    /// <summary>タイトルのメニュー・オンラインの待合・練習のルール変更・チュートリアルの表示。</summary>
    public sealed partial class Ui
    {
        // ───────── タイトル ─────────
        public enum Page { Top, Offline, Online, Private, Search, Lobby, Training, Practice }
        public Page At_ { get; private set; } private Label wait; private string code = "";
        public void ShowTitle(Page page = Page.Top)
        {
            At_ = page; modal.Clear(); redraw = null; toasts.Clear(); wait = null; Show(title, true); title.Clear(); var g = Box(title); At(g, 70, null, null, 78); g.pickingMode = PickingMode.Ignore; var n = Text(g, "DIGITAL WORLD", "gametitle"); n.Cls("shadowtext"); var sub = Text(g, "ネットワークの世界で、敵の城を落とせ", "big"); sub.Cls("shadowtext"); n.pickingMode = sub.pickingMode = PickingMode.Ignore;
            var c = Box(g, page == Page.Top ? "menu" : "card menu"); c.style.marginTop = page == Page.Top ? 26 : 22; if (page != Page.Top) { c.style.width = 680; c.style.paddingTop = c.style.paddingBottom = 18; c.style.paddingLeft = c.style.paddingRight = 24; }
            void Head(string t, string about) { Text(c, t, "h1"); if (about != null) { var l = Text(c, about, "dim"); l.style.marginTop = 4; l.style.marginBottom = 10; } }
            void Big(string t, string about, Action a, bool on = true, string cls = "") { var b = Btn(c, "", a, "menubtn " + cls); Text(b, t, "menuname").pickingMode = PickingMode.Ignore; if (about != null) Text(b, about, "menuabout").pickingMode = PickingMode.Ignore; b.SetEnabled(on); }
            void Back(Page to, Action before = null) { var b = Btn(c, "戻る", () => { before?.Invoke(); game.Online.Forget(); ShowTitle(to); }, "backbtn"); b.style.marginTop = 12; }
            void Fail() { if (!string.IsNullOrEmpty(game.Online.Error)) { var e = Text(c, game.Online.Error, "bad"); e.style.marginTop = 8; } }
            switch (page)
            {
                case Page.Top:
                    Big("オフラインでプレイ", "CPUと対戦する。チームの数や人数を選べる", () => ShowTitle(Page.Offline), true, "primary"); Big("オンラインでプレイ", "ほかのプレイヤーと対戦する", () => ShowTitle(Page.Online)); Big("トレーニング", "チュートリアルと練習", () => ShowTitle(Page.Training)); Big("遊び方", null, () => HowTo()); Big("設定", null, OpenSettings); if (!GameManager.Web) Big("終了", null, Application.Quit); break;
                case Page.Offline: Head("オフラインでプレイ", null); SetupLines(c); Btn(c, "試合を始める", () => game.StartMatch(), "primary titlebtn"); Back(Page.Top); break;
                case Page.Practice: Head("練習", "実際の試合と同じ形で始まる。試合中に P キーを押すと、いつでもルールを変えられる。"); SetupLines(c); Choice(c, "始めたとき", new[] { ("CPUを動かさない", game.PracticeStill, (Action)(() => game.PracticeStill = true)), ("CPUも動く", !game.PracticeStill, () => game.PracticeStill = false) }, () => ShowTitle(page)); Btn(c, "練習を始める", () => game.StartMatch(Kind.Practice), "primary titlebtn"); Back(Page.Training); break;
                case Page.Training: Head("トレーニング", null); Big("チュートリアル", "遊びながら、操作・進め方・戦い方・目標を覚える", () => game.StartMatch(Kind.Tutorial), true, "primary"); Big("練習", "試合の途中でルールを変えたり、CPUを止めたりできる", () => ShowTitle(Page.Practice)); Back(Page.Top); break;
                case Page.Online:
                    Head("オンラインでプレイ", null); var ok = Online.Available; var r = Box(c, "row"); r.style.marginBottom = 8; Text(r, "あなたの名前　", "dim"); Text(r, game.Online.MyName, "hudtext"); Btn(r, "変える", () => { game.Online.Rename(); ShowTitle(page); }, "mini").style.marginLeft = 12;
                    Big("ランダムマッチ", "世界中のプレイヤーと対戦する。15秒で始まり、足りない人数はCPUが入る", Matchmake, ok, "primary"); Big("プライベートマッチ", "部屋IDを知っている人と対戦する", () => ShowTitle(Page.Private), ok); if (!ok) Text(c, "オンライン対戦は、サーバーの準備中。もうしばらくお待ちください。", "gold").style.marginTop = 8; Fail(); Back(Page.Top); break;
                case Page.Private: Head("プライベートマッチ", null); Big("部屋を作る", "部屋IDが表示される。遊びたい人に伝えよう", () => { game.Online.Create(); ShowTitle(Page.Lobby); }, true, "primary"); Big("部屋を検索", "教えてもらった部屋IDを入力して入る", () => { code = ""; ShowTitle(Page.Search); }); Fail(); Back(Page.Online); break;
                case Page.Search:
                    Head("部屋を検索", "6けたの部屋IDを入力してください。"); var q = Box(c, "row"); var f = Input(q, code, "codeinput"); f.maxLength = 6; void Enter() { code = new string(f.value.Where(char.IsDigit).ToArray()); if (code.Length != 6) { Toast("部屋IDは6けたの数字", "bad"); Sfx.Play("deny"); return; } game.Online.Join(code); ShowTitle(Page.Lobby); }
                    f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Enter(); }, TrickleDown.TrickleDown); Btn(q, "入る", Enter, "primary titlebtn").style.width = 130; f.schedule.Execute(() => f.Focus()).StartingIn(60); Fail(); Back(Page.Private); break;
                case Page.Lobby: Lobby(c, Head); break;
            }
        }
        private void Matchmake() { game.Online.FindRandom(); ShowTitle(Page.Lobby); }
        private void Choice(VisualElement p, string t, IEnumerable<(string n, bool on, Action a)> o, Action after, bool can = true) { var r = Box(p, "row"); r.style.marginBottom = 7; Text(r, t, "choice"); foreach (var (nm, on, a) in o) Btn(r, nm, () => { a(); after(); }, on ? "on" : "").SetEnabled(can || on); }
        private void SetupLines(VisualElement c)
        {
            var s = game.Setup; void Line(string t, IEnumerable<(string n, bool on, Action a)> o) => Choice(c, t, o, () => ShowTitle(At_));
            Line("チームの数", new[] { 2, 3, 4 }.Select(x => (x + "チーム", s.Teams == x, (Action)(() => { s.Teams = x; s.Seat = Mathf.Min(s.Seat, x - 1); })))); Line("1チームの人数", new[] { 1, 2, 3, 4, 5 }.Select(x => (x + "人", s.Size == x, (Action)(() => s.Size = x)))); Line("CPUの強さ", Levels.Select((x, i) => (x, s.Difficulty == i, (Action)(() => s.Difficulty = i)))); Line("制限時間", new[] { 10, 15, 20 }.Select(x => (x + "分", (int)s.Minutes == x, (Action)(() => s.Minutes = x)))); Line("自分のチーム", Enumerable.Range(0, s.Teams).Select(i => (Match.TeamNames[i], s.Seat == i, (Action)(() => s.Seat = i))));
        }
        private static readonly string[] Levels = { "やさしい", "ふつう", "強い" };

        // ───────── 待合 ─────────
        private void Lobby(VisualElement c, Action<string, string> head)
        {
            var o = game.Online; var r = o.Room; void Leave() { var back = o.Random ? Page.Online : Page.Private; o.Close(); ShowTitle(back); }
            if (r == null) { head(o.Random ? "ランダムマッチ" : "プライベートマッチ", "サーバーにつないでいる…"); Btn(c, "やめる", Leave, "backbtn"); return; }
            if (r.random)
            {
                head("対戦相手を探している…", null); wait = Text(c, "", "huge"); wait.style.unityTextAlign = TextAnchor.MiddleLeft; Text(c, "集まった人 " + r.players.Length + " / " + r.teams * r.size + "　（" + r.teams + "チーム・1チーム" + r.size + "人・" + r.minutes + "分）", "big").style.marginTop = 6; Text(c, "時間になったら始まる。足りない人数は、CPU（ふつう）が入る。色は始まるときに決まる。", "dim").style.marginTop = 6; var w = Box(c, "wrap"); w.style.marginTop = 8; foreach (var p in r.players) Text(w, NetName.Of(p.n) + (p.id == r.you ? "（自分）" : ""), "chip"); Btn(c, "やめる", Leave, "backbtn").style.marginTop = 12; return;
            }
            var own = o.Owner; var top = Box(c, "row between"); var id = Box(top, "row"); Text(id, "部屋ID　", "h2"); Text(id, r.code.Substring(0, 3) + " " + r.code.Substring(3), "roomcode"); Btn(top, "コピー", () => { GameManager.Copy(r.code); Toast("部屋IDをコピーした", "good"); }, "mini"); Text(c, own ? "このIDを、遊びたい人に伝えてください。" : "部屋主が始めるのを待っている。", "dim");
            void Send(int t, int s, int d, int m) => o.Set(t, s, d, m); void L(string t, IEnumerable<(string, bool, Action)> x) => Choice(c, t, x, () => { }, own); Box(c).style.height = 10;
            L("チームの数", new[] { 2, 3, 4 }.Select(x => (x + "チーム", r.teams == x, (Action)(() => Send(x, r.size, r.difficulty, r.minutes))))); L("1チームの人数", new[] { 1, 2, 3, 4, 5 }.Select(x => (x + "人", r.size == x, (Action)(() => Send(r.teams, x, r.difficulty, r.minutes))))); L("CPUの強さ", Levels.Select((x, i) => (x, r.difficulty == i, (Action)(() => Send(r.teams, r.size, i, r.minutes))))); L("制限時間", new[] { 10, 15, 20 }.Select(x => (x + "分", r.minutes == x, (Action)(() => Send(r.teams, r.size, r.difficulty, x)))));
            var ts = Box(c, "row"); ts.style.alignItems = Align.Stretch; var mine = r.players.First(p => p.id == r.you).team; for (var i = 0; i < r.teams; i++) { var k = i; var b = Box(ts, "box grow"); b.style.flexBasis = 0; b.style.marginRight = 6; b.style.borderTopWidth = 4; b.style.borderTopColor = Look.Team(i); var men = r.players.Where(p => p.team == k).ToList(); Text(b, Match.TeamNames[i] + "　" + men.Count + "/" + r.size, "hudtext"); foreach (var p in men) Text(b, NetName.Of(p.n) + (p.id == r.you ? "（自分）" : p.id == r.owner ? "（部屋主）" : ""), p.id == r.you ? "small gold" : "small"); if (mine != i && men.Count < r.size) Btn(b, "ここに入る", () => o.Team(k), "mini"); }
            Text(c, "空いている枠には、CPUが入る。", "small dim"); if (!string.IsNullOrEmpty(o.Error)) Text(c, o.Error, "bad"); var q = Box(c, "row gap"); if (own) Btn(q, "試合を始める", o.Start, "primary titlebtn"); Btn(q, "部屋を出る", Leave, "backbtn");
        }
        /// <summary>待合の状態が変わった。</summary>
        public void NetChanged()
        {
            if (game.Mode != Mode.Title || (At_ != Page.Lobby && !(At_ == Page.Search && game.Online.Room != null))) return; var o = game.Online; if (o.Room != null || o.Busy) { ShowTitle(Page.Lobby); return; } ShowTitle(o.Random ? Page.Online : code != "" ? Page.Search : Page.Private);
        }
        private void TitleTick() { if (wait != null) { var left = Mathf.CeilToInt(game.Online.StartsAt - Time.realtimeSinceStartup); wait.text = left > 0 ? "あと " + left + "秒" : "まもなく始まる"; } }

        // ───────── 練習：試合中のルール変更 ─────────
        public void OpenRules()
        {
            Sfx.Play("open"); game.Paused = true; Window(DrawRules);
        }
        private void DrawRules()
        {
            var m = Open("ルールを変える（練習）", 1000, 740); Text(m, "開いているあいだ、試合は止まる。閉じるとすぐに反映される。", "dim"); var s = Scroll(m); s.style.marginTop = 8; var R = M.Rules; void L(string t, params (string, bool, Action)[] o) => Choice(s, t, o, () => redraw?.Invoke()); void OnOff(string t, bool v, Action<bool> set, string on = "オン", string off = "オフ") => L(t, (on, v, () => set(true)), (off, !v, () => set(false)));
            Text(s, "CPU", "h2 accent"); OnOff("CPUの動き", !R.Still, v => R.Still = !v, "動く", "動かない"); L("CPUの強さ", Levels.Select((x, i) => (x, M.Set.Difficulty == i, (Action)(() => M.Set.Difficulty = i))).ToArray()); OnOff("防衛タワー", !R.Calm, v => R.Calm = !v, "撃つ", "撃たない");
            Text(s, "自分", "h2 accent"); OnOff("ダメージ", !R.God, v => R.God = !v, "受ける", "受けない"); OnOff("弾", !R.Ammo, v => R.Ammo = !v, "減る", "減らない"); OnOff("製作・買い物・設置", !R.Free, v => R.Free = !v, "資金と素材を使う", "無料"); L("倒されたとき", new[] { ("ふつう", -1), ("一部を落とす", (int)DropRule.Half), ("全部落とす", (int)DropRule.All), ("落とさない", (int)DropRule.Keep) }.Select(x => (x.Item1, R.Drop == x.Item2, (Action)(() => R.Drop = x.Item2))).ToArray()); L("復活までの時間", new[] { ("ふつう", -1f), ("1秒", 1f), ("15秒", 15f) }.Select(x => (x.Item1, R.Respawn == x.Item2, (Action)(() => R.Respawn = x.Item2))).ToArray());
            Text(s, "試合", "h2 accent"); OnOff("時間切れ", !R.NoLimit, v => R.NoLimit = !v, "あり", "なし"); L("残り時間", ("5分のばす", false, () => M.Set.Minutes += 5), ("残り1分にする", false, () => M.Set.Minutes = M.Time / 60 + 1)); OnOff("拠点サーバー", !R.CoreSafe, v => R.CoreSafe = !v, "壊れる", "壊れない"); OnOff("占領の速さ", R.FastCapture, v => R.FastCapture = v, "4倍", "ふつう");
            Text(s, "すぐに行う", "h2 accent"); var w = Box(s, "wrap"); void B(string t, Action a, bool close = false) => Btn(w, t, () => { a(); if (close) CloseModal(); else redraw?.Invoke(); }); var me = Me;
            B("資金 +1000", () => { Mine.Money += 1000; Toast("資金 +1000", "gold"); }); B("素材をチェストに入れる", () => { Mine.Chest.Add(Items.Shard, 30); Mine.Chest.Add(Items.Crystal, 6); Toast("データ片 +30　結晶 +6", "gold"); }); B("体力と状態異常を治す", () => { me.Hp = me.MaxHp; me.Infect = me.Glitch = me.Jam = me.Corrupt = me.Load = me.NoArmor = 0; me.Stamina = 100; Toast("治した", "good"); });
            var alive = me.Alive; if (alive) { B("敵を1人、目の前に呼ぶ", Call, true); B("自分の城へ移動", () => Warp(Mine.SpawnPos, Mine.Core.Pos), true); B("市場へ移動", () => { var x = M.Sites.First(k => k.Kind == SiteKind.Market); Warp(x.Pos + x.Face * 4, x.Pos); }, true); B("中央へ移動", () => Warp(new System.Numerics.Vector3(-30, 0, -34), default), true); foreach (var t in M.Teams.Where(t => t != Mine && t.Alive)) { var e = t; B(e.Name + "の城の前へ移動", () => Warp(Layout.InBase(e.Index, 34, 3), e.Gates[0].Pos), true); } }
        }
        private void Warp(System.Numerics.Vector3 at, System.Numerics.Vector3 look) { Me.Pos = Me.Prev = at; Me.Vel = default; game.LookAt(look); }
        private void Call()
        {
            var f = M.Fighters.Where(x => !x.Guard && x.Team != Me.Team && M.Teams[x.Team].Alive).OrderBy(x => x.Alive ? 0 : 1).ThenBy(x => Vec.Dist(x.Pos, Me.Pos)).FirstOrDefault(); if (f == null) return; var d = Quaternion.Euler(0, game.Yaw, 0) * Vector3.forward; var to = (Me.Pos.U() + d * 6).N(); M.World.Ray(Me.Chest, to + new System.Numerics.Vector3(0, 1, 0), Me.Team, out var k); to = Me.Pos + (to - Me.Pos) * Mathf.Max(0.2f, k * 0.85f);
            f.Alive = true; f.Hp = f.MaxHp; f.Safe = 0; f.Pos = f.Prev = to; f.Vel = default; f.Yaw = f.PrevYaw = (game.Yaw + 180) * Mathf.Deg2Rad; f.Cmd.Clear(); Toast(f.Name + "を呼んだ", "good");
        }
        public void ToggleStill() { M.Rules.Still = !M.Rules.Still; Sfx.Play("open"); Toast(M.Rules.Still ? "CPUを止めた" : "CPUが動きだした", "gold"); }

        // ───────── チュートリアル ─────────
        private Label lessonText; private VisualElement lessonBar;
        private void DrawLesson()
        {
            guide.Clear(); var l = game.Lesson; var s = l?.Now; lessonText = null; lessonBar = null; Show(guide, s != null); if (s == null) return; guide.style.width = 380; var r = Box(guide, "row between"); Text(r, s.Part, "small accent"); Text(r, (l.At + 1) + " / " + l.Steps.Count, "small dim"); Text(guide, s.Title, "big"); var t = Text(guide, s.Text, "lesson"); t.style.whiteSpace = WhiteSpace.Normal; if (s.Keys != null) { var k = Text(guide, s.Keys, "lessonkeys"); k.style.whiteSpace = WhiteSpace.Normal; }
            if (!s.Read) { lessonBar = Meter(guide, Art.Hex(0x78FFB0), "meter thin"); lessonBar.parent.style.marginTop = 8; } foreach (var e in guide.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
        }
        public void NextLesson() { if (hud == null) return; if (game.Lesson.At > 0) { Sfx.Play("kill", 0.6f); Toast("できた！", "good"); } CloseModal(); DrawLesson(); }
        private void LessonTick()
        {
            var s = game.Lesson?.Now; if (s == null) { Show(goalMark, false); return; } if (lessonBar != null) Fill(lessonBar, game.Lesson.Progress); var p = s.Mark?.Invoke(); Show(goalMark, p.HasValue); if (!p.HasValue) return;
            // 印は、画面の外にあるときも端に出しておく
            var w = p.Value.U(); var cam = game.Camera; var v = cam.WorldToViewportPoint(w); if (v.z < 0) { v.x = v.x < 0.5f ? 1 : 0; v.y = 0.4f; } var size = root.layout.size; var x = Mathf.Clamp(v.x, 0.33f, 0.88f) * size.x; var y = Mathf.Clamp(1 - v.y, 0.17f, 0.72f) * size.y; goalMark.style.left = x; goalMark.style.top = y; goalMark.text = (v.x < 0.05f ? "◀ " : v.x > 0.95f ? "▶ " : "▼ ") + s.MarkName + "　" + (int)Vec.Dist(p.Value, Me.Pos) + "m";
        }
        private Label goalMark;
        private void ShowLessonEnd()
        {
            var m = ResultFrame("チュートリアル完了！", 430); var s = Box(m, "box"); s.style.marginTop = 16; Text(s, "これで試合の流れは全部。", "big"); foreach (var x in new[] { "パケット君とサーバーの占領で、資金と素材を集める", "チェストに預けて守り、武器と設備を強くする", "味方に命令しながら、敵の城の拠点サーバーを壊す" }) Text(s, "・" + x).style.marginTop = 6; var t = Text(m, "次は、「練習」でCPUを止めて試すか、「オフラインでプレイ」のCPU「やさしい」がおすすめ。", "gap"); t.style.whiteSpace = WhiteSpace.Normal;
            var q = Box(m, "row gap"); q.style.justifyContent = Justify.Center; q.style.marginTop = 20; Btn(q, "練習へ", () => { game.GoTitle(); ShowTitle(Page.Practice); }, "primary"); Btn(q, "オフラインでプレイへ", () => { game.GoTitle(); ShowTitle(Page.Offline); }); Btn(q, "タイトルへ", () => game.GoTitle());
        }
        private VisualElement ResultFrame(string name, float h) { Sfx.Play("win"); modal.Clear(); redraw = null; var shade = Box(modal, "layer shade"); var m = Box(shade, "modal"); m.style.width = 760; m.style.height = h; Text(m, name, "huge"); return m; }
    }
}
