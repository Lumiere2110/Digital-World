using System;
using System.Collections.Generic;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static DigitalWorld.Game.UiKit;

namespace DigitalWorld.Game
{
    /// <summary>開く画面：タイトル・遊び方・持ち物とチェスト・製作台・市場・設備・地図・メニュー・結果。</summary>
    public sealed partial class Ui
    {
        private Action redraw; private float scrollAt;
        public void CloseModal() { if (!ModalOpen) return; modal.Clear(); redraw = null; game.Paused = false; Sfx.Play("close", 0.6f); }
        private VisualElement Open(string titleText, float w = 1120, float h = 700)
        {
            modal.Clear(); var shade = Box(modal, "layer shade"); var m = Box(shade, "modal"); m.style.width = w; m.style.height = h; var r = Box(m, "row between"); r.style.flexShrink = 0; Text(r, titleText, "h1"); Btn(r, "閉じる", () => { if (game.Mode == Mode.Play) CloseModal(); else modal.Clear(); }, "mini"); return m;
        }
        private void Window(Action draw) { redraw = draw; draw(); }
        private void Did(string error, string ok = null) { if (error != null) { Toast(error, "bad"); Sfx.Play("deny"); } else if (ok != null) Toast(ok, "good"); redraw?.Invoke(); }
        public void OpenTarget(Target t)
        {
            switch (t.Kind) { case TargetKind.Chest: OpenBag(true); break; case TargetKind.Bench: OpenBench(); break; case TargetKind.Shop: OpenShop((Site)t.Ref); break; case TargetKind.Slot: if (t.Ref is Structure g) { Sfx.Play("open"); Window(() => DrawSlot(null, g)); } else OpenSlot((Slot)t.Ref); break; }
        }
        private string Purse() => "資金 " + (int)Mine.Money + "　データ片 " + M.Stock(Me, Items.Shard) + "　コア結晶 " + M.Stock(Me, Items.Crystal);
        private static string KindName(ItemDef d) => d.Kind == ItemKind.Melee ? "近接" : d.Kind == ItemKind.Gun ? "銃" : d.Kind == ItemKind.Armor ? "防具" : d.Kind == ItemKind.Use ? "消耗品" : d.Kind == ItemKind.Trap ? "罠" : "素材";
        private static string ElementName(Element e) => e == Element.Infect ? "感染" : e == Element.Glitch || e == Element.Overload ? "妨害" : e == Element.Intrude ? "侵入" : e == Element.Track ? "情報" : e == Element.Cipher ? "暗号" : "物理";
        private static string Stats(ItemDef d) => d.Weapon ? ElementName(d.Element) + "　威力 " + d.Damage + (d.Pellets > 1 ? "＋斬撃×" + d.Pellets : "") + "　毎秒 " + d.Rate + "回" + (d.Mag > 0 ? "　装弾 " + d.Mag : "") + (d.Vs > 1 ? "　設備に " + d.Vs + "倍" : "") : "";
        private static VisualElement Cell(VisualElement p, string name, string sub, Color c, Action click, bool pick = false) { var e = new Button { focusable = false }; e.RemoveFromClassList("unity-button"); e.style.borderLeftColor = c; e.Cls("item" + (pick ? " pick" : "")).In(p); e.style.borderLeftWidth = 4; e.style.borderLeftColor = c; e.style.alignItems = Align.FlexStart; e.style.color = Color.white; Text(e, name, "hudtext").style.fontSize = 14; Text(e, sub, "tiny dim"); e.clicked += () => { Sfx.Play("click"); click(); }; return e; }

        // ───────── 持ち物とチェスト ─────────
        private Stack picked;
        public void OpenBag(bool chest = false) { if (!Me.Alive) return; Sfx.Play("open"); picked = null; Window(() => DrawBag(chest)); }
        private void DrawBag(bool chest)
        {
            var me = Me; var m = Open(chest ? "持ち物とチーム共有チェスト" : "持ち物"); Text(m, Purse(), "gold"); var body = Box(m, "row grow"); body.style.alignItems = Align.Stretch; var left = Box(body); left.style.width = 350; left.style.flexShrink = 0;
            Text(left, "装備中", "h2"); foreach (var (n, s) in new[] { ("近接", me.Melee), ("銃", me.Gun), ("防具", me.Armor) }) { var b = Box(left, "box"); Text(b, n, "tiny dim"); Text(b, s?.Label ?? "なし", "hudtext"); if (s != null) Text(b, s.Def.About, "small dim"); } var rl = Box(left, "box"); Text(rl, rule.text, "hudtext"); Text(rl, ruleWhy.text, "small dim"); Text(rl, "チェストに預けた物は、倒されても失わない。", "small dim");
            var right = Scroll(body); right.style.marginLeft = 18; Text(right, "持ち物 " + me.Bag.Slots.Count + "/" + me.Bag.Size + (chest ? "　（クリックで預ける）" : "　（クリックで選ぶ）"), "h2"); var g = Box(right, "wrap");
            foreach (var s in me.Bag.Slots.ToList()) Cell(g, s.Label, KindName(s.Def), Look.Item(s.Def), () => { if (chest) { Did(me.Bag.MoveTo(Mine.Chest, s) ? null : "チェストがいっぱい"); } else { picked = s; redraw(); } }, s == picked); if (me.Bag.Slots.Count == 0) Text(g, "何も持っていない", "dim");
            if (picked != null && me.Bag.Slots.Contains(picked)) { var d = picked.Def; var b = Box(right, "box"); b.style.marginTop = 8; Text(b, picked.Label, "big"); Text(b, Stats(d), "small accent"); Text(b, d.About, "gap"); var r = Box(b, "row gap"); var s = picked; if (d.Weapon || d.Kind == ItemKind.Armor) Btn(r, "装備する", () => { M.Equip(me, s); picked = null; Did(null, s.Label + "を装備した"); }, "primary"); else if (d.Kind != ItemKind.Material) Btn(r, "使う", () => { me.Cmd.Use = s.Id; CloseModal(); }, "primary");  }
            if (chest) { Text(right, "チェスト " + Mine.Chest.Slots.Count + "/" + Mine.Chest.Size + "　（クリックで取り出す）", "h2"); var c = Box(right, "wrap"); foreach (var s in Mine.Chest.Slots.ToList()) Cell(c, s.Label, KindName(s.Def), Look.Item(s.Def), () => Did(Mine.Chest.MoveTo(me.Bag, s) ? null : "持ち物がいっぱい")); if (Mine.Chest.Slots.Count == 0) Text(c, "空", "dim"); }
        }

        // ───────── 製作台・市場 ─────────
        private void OpenBench() { Sfx.Play("open"); Window(DrawBench); }
        private void DrawBench()
        {
            var me = Me; var m = Open("武器製作台"); Text(m, Purse() + "　（チェストの素材も使える）", "gold"); var s = Scroll(m); Text(s, "装備中の武器を強化する（1段ごとに威力 +12％、最大 +3）", "h2"); var u = Box(s, "row");
            foreach (var w in new[] { me.Melee, me.Gun }) { var c = Match.UpgradeCost(w); var b = Box(u, "box"); b.style.width = 420; b.style.marginRight = 8; Text(b, w.Label, "hudtext"); Text(b, w.Plus >= 3 ? "最大まで強化した" : Cost(c.money, c.shards, c.crystals), "small dim"); if (w.Plus < 3) Btn(b, "強化する", () => Did(M.Upgrade(me, w)), "mini primary").SetEnabled(Can(c.money, c.shards, c.crystals)); }
            foreach (var k in new[] { ItemKind.Melee, ItemKind.Gun, ItemKind.Armor, ItemKind.Use, ItemKind.Trap }) { Text(s, KindName(Items.All.First(i => i.Kind == k)), "h2"); foreach (var d in Items.All.Where(i => i.Kind == k && i.Craftable)) Row(s, d, Cost(d.Money, d.Shards, d.Crystals), "作る", Can(d.Money, d.Shards, d.Crystals), () => Make(d, () => M.Craft(me, d.Id))); }
        }
        private bool Can(int money, int shards, int crystals) => Mine.Money >= money && M.Stock(Me, Items.Shard) >= shards && M.Stock(Me, Items.Crystal) >= crystals;
        private static string Cost(int m, int s, int c) => "資金 " + m + (s > 0 ? "　データ片 " + s : "") + (c > 0 ? "　結晶 " + c : "");
        private void Row(VisualElement p, ItemDef d, string cost, string verb, bool can, Action click) { var b = Box(p, "box row"); b.style.borderLeftWidth = 4; b.style.borderLeftColor = Look.Item(d); var t = Box(b, "grow"); t.style.flexBasis = 0; var r = Box(t, "row"); Text(r, d.Name, "hudtext"); if (d.Weapon) Text(r, "　" + Stats(d), "small accent"); Text(t, d.About, "small dim"); var c = Text(b, cost, "small gold"); c.style.width = 230; c.style.unityTextAlign = TextAnchor.MiddleRight; Btn(b, verb, click, "primary").SetEnabled(can); }
        /// <summary>手に入れた装備は、いまの装備が弱ければその場で身につける。</summary>
        private void Make(ItemDef d, Func<string> act)
        {
            var err = act(); if (err == null && (d.Weapon || d.Kind == ItemKind.Armor)) { var s = Me.Bag.Slots.LastOrDefault(x => x.Id == d.Id); var plain = d.Kind == ItemKind.Melee ? Me.Melee.Id == "sword" : d.Kind == ItemKind.Gun ? Me.Gun.Id == "pistol" : Me.Armor == null; if (s != null && plain) { M.Equip(Me, s); Toast(d.Name + "を装備した", "good"); } } Did(err);
        }
        private void OpenShop(Site s) { Sfx.Play("open"); Window(() => DrawShop(s)); }
        private void DrawShop(Site site)
        {
            var m = Open("市場サーバー"); Text(m, Purse() + (site.Owner == Me.Team ? "　占領中：2割引・特別な商品" : site.Owner >= 0 ? "　敵が占領中：5割増し" : "　占領すると2割引・特別な商品"), "gold"); var s = Scroll(m);
            foreach (var k in new[] { ItemKind.Material, ItemKind.Use, ItemKind.Trap, ItemKind.Melee, ItemKind.Gun, ItemKind.Armor }) { Text(s, KindName(Items.All.First(i => i.Kind == k)), "h2"); foreach (var d in Items.All.Where(i => i.Kind == k && i.Price > 0)) { var p = M.Price(Me.Team, d.Id, site); var locked = d.Special && site.Owner != Me.Team; Row(s, d, locked ? "市場の占領が必要" : "資金 " + p, "買う", !locked && Mine.Money >= p, () => Make(d, () => M.Buy(Me, d.Id, site))); } }
        }

        // ───────── 設備 ─────────
        private void OpenSlot(Slot s) { Sfx.Play("open"); Window(() => DrawSlot(s, null)); }
        private void DrawSlot(Slot slot, Structure gate)
        {
            var b = gate ?? slot.Built; var m = Open(b == null ? "設備を設置する" : Structure.Name(b.Kind) + " Lv" + b.Level, 860, 560); Text(m, Purse(), "gold"); var s = Scroll(m);
            void Row(StructKind k, string cost, string verb, bool can, Action click) { var r = Box(s, "box row"); var t = Box(r, "grow"); t.style.flexBasis = 0; Text(t, Structure.Name(k), "hudtext"); Text(t, Structure.About(k), "small dim"); var c = Text(r, cost, "small gold"); c.style.width = 230; c.style.unityTextAlign = TextAnchor.MiddleRight; Btn(r, verb, click, "primary").SetEnabled(can); }
            if (b == null) foreach (var k in new[] { StructKind.Tower, StructKind.Watch, StructKind.Repair, StructKind.Jammer, StructKind.Barracks }) { var c = Match.BuildCost(k, 1); Row(k, Cost(c.money, c.shards, c.crystals), "設置", Can(c.money, c.shards, c.crystals), () => { var e = M.Build(Me, slot, k); if (e == null) CloseModal(); else Did(e); }); }
            else if (b.Level >= 3) Text(s, "最大レベルに達している。", "gap"); else { var c = Match.BuildCost(b.Kind, b.Level + 1); Row(b.Kind, Cost(c.money, c.shards, c.crystals), "Lv" + (b.Level + 1) + "へ強化", Can(c.money, c.shards, c.crystals), () => Did(M.Improve(Me, b))); }
            Text(m, "敵に壊されても、同じ場所にまた設置できる。ファイアウォールは、門のそばで修理・再建できる。", "small dim");
        }

        // ───────── 地図 ─────────
        public void OpenMap()
        {
            Sfx.Play("open"); var m = Open("地図", 1120, 740); var r = Box(m, "row grow"); r.style.alignItems = Align.Stretch; r.style.marginTop = 8; var map = new Radar { Size = 610, Full = true, M = M, Game = game }; r.Add(map); map.schedule.Execute(map.MarkDirtyRepaint).Every(50);
            foreach (var s in M.Sites) { var q = map.Map(s.Pos); var l = Text(map, Short(s.Kind), "tag"); l.style.left = q.x; l.style.top = q.y - 30; l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); l.pickingMode = PickingMode.Ignore; } foreach (var t in M.Teams) { var q = map.Map(t.Base); var l = Text(map, t == Mine ? "自分の拠点" : t.Name, "tag"); l.style.left = q.x; l.style.top = q.y + 27; l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); l.pickingMode = PickingMode.Ignore; }
            var side = Scroll(r); side.style.marginLeft = 16; Text(side, "味方への命令", "h2"); var os = Box(side, "wrap"); foreach (Order o in Enum.GetValues(typeof(Order))) Btn(os, OrderName(o), () => { Mine.Order = o; OpenMap(); }, "mini" + (Mine.Order == o ? " on" : ""));
            Text(side, "中立サーバー", "h2"); foreach (var k in M.Sites.Select(s => s.Kind).Distinct()) { var b = Box(side, "box"); var own = M.Sites.Where(s => s.Kind == k && s.Owner >= 0).Select(s => M.Teams[s.Owner].Name).ToList(); Text(b, Site.Title(k) + (own.Count > 0 ? "　占領：" + string.Join("・", own) : ""), "hudtext"); Text(b, "占領：" + Site.How(k), "small"); Text(b, "効果：" + Site.Gain(k), "small good"); }
            Text(side, "白い点はパケット君、ひし形はルーター。敵は、見つけているあいだだけ映る。", "small dim");
        }

        // ───────── メニュー・設定・遊び方 ─────────
        public void OpenPause()
        {
            var m = Open("メニュー", 620, 520); game.Paused = true; Text(m, "試合は止まっている。", "dim"); Btn(m, "試合に戻る", CloseModal, "primary titlebtn"); Btn(m, "遊び方", () => HowTo(OpenPause), "titlebtn"); Settings(m); Btn(m, "試合をやめてタイトルへ", () => { modal.Clear(); game.GoTitle(); }, "danger titlebtn");
        }
        private void Settings(VisualElement p)
        {
            void Line(string n, float[] v, Func<float> get, Action<float> set, Func<float, string> name) { var r = Box(p, "row gap"); Text(r, n, "choice"); foreach (var x in v) { var y = x; Btn(r, name(x), () => { set(y); game.SaveSettings(); if (game.Mode == Mode.Play) OpenPause(); else OpenSettings(); }, "mini" + (Mathf.Abs(get() - x) < 0.01f ? " on" : "")); } }
            Line("音量", new[] { 0, 0.35f, 0.7f, 1 }, () => Sfx.Volume, v => Sfx.Volume = v, v => v == 0 ? "なし" : v < 0.5f ? "小" : v < 0.9f ? "中" : "大"); Line("マウスの速さ", new[] { 0.5f, 0.75f, 1, 1.4f, 2 }, () => game.Sensitivity, v => game.Sensitivity = v, v => "×" + v);
        }
        private void OpenSettings() { var m = Open("設定", 620, 300); Settings(m); }
        public void HowTo(Action back = null)
        {
            var m = Open("遊び方"); if (game.Mode == Mode.Play) game.Paused = true; if (back != null) Btn(m, "メニューに戻る", back, "mini"); var s = Scroll(m); void H(string t, params string[] l) { Text(s, t, "h2 accent"); foreach (var x in l) Text(s, "・" + x); }
            H("目的", "敵の城にある「拠点サーバー」を壊せば勝ち。自分の拠点サーバーが壊されたチームは敗北する。", "時間切れになったら、拠点の残り耐久・占領数・撃破数の順で決まる。試合の後半ほど、設備は壊れやすくなる。");
            H("操作", "WASD 移動　Shift ダッシュ　Space ジャンプ　" + (GameManager.Web ? "C" : "C か Ctrl") + " 回避　マウス 視点", "左クリック 攻撃　右クリック 剣なら防御、銃なら狙う　Q・ホイール・1・2 持ちかえ　R 装填", "E 近くのものを使う（長押しのものもある）　F パケット君を調べる　3〜9 アイテムを使う", "Tab 持ち物　M 地図と命令　T 味方への命令を切りかえる　Esc メニュー");
            H("パケット君", "白いダンボールを運ぶパケット君から、資金・素材・武器が手に入る。帯の色で中身の種類が分かる。", "名前が一文字だけ違うのは罠。F で調べると、安全に取り除ける。スキャナでも見分けられる。", "フィッシングメールとマルウェアは、自分でパケット君に仕込める。ルーターをハッキングすると、行き先を自分の拠点に変えられる。");
            H("中立サーバー", M.Sites.Select(x => x.Kind).Distinct().Select(k => Site.Title(k) + "：" + Site.How(k) + " → " + Site.Gain(k)).ToArray());
            H("拠点", "チェストに預けた物は、倒されても失わない。素材は製作と設備の両方に使う。", "六角形の台に、防衛タワー・監視・修復・通信遮断・防衛CPUを設置できる。", "ファイアウォールは味方だけを通す。敵のものは、壊すか、ハッキングで止めるか、暗号弾で撃ち抜く。");
            H("倒されたとき", "数秒で拠点に復活する。ふつうは、素材の半分と持ち物の一部を落とす。", "賞金首（4連続撃破）・データ破損・中央の危険区域では、装備も含めて全部落とす。", "データバックアップか暗号化ストレージがあれば、何も落とさない。いまのルールは、画面の左下にいつも出ている。");
            H("状態異常", "感染：体力が減り、仲間にもうつる　／　グリッチ：画面が乱れ、狙いがぶれる　／　過負荷：動きと攻撃が遅くなる", "妨害：レーダー・特殊効果・ハッキングが使えない　／　データ破損：倒されると全部落とす。アンチウイルスで治せる。");
        }

        // ───────── タイトル・結果 ─────────
        public void ShowTitle()
        {
            modal.Clear(); redraw = null; toasts.Clear(); Show(title, true); title.Clear(); var g = Box(title); At(g, 70, null, null, 90); g.pickingMode = PickingMode.Ignore; var n = Text(g, "DIGITAL WORLD", "gametitle"); n.Cls("shadowtext"); var sub = Text(g, "ネットワークの世界で、敵の城を落とせ", "big"); sub.Cls("shadowtext"); n.pickingMode = sub.pickingMode = PickingMode.Ignore;
            var c = Box(g, "card"); c.style.marginTop = 34; c.style.width = 660; c.style.paddingTop = c.style.paddingBottom = 20; c.style.paddingLeft = 24; var s = game.Setup;
            void Line(string t, IEnumerable<(string n, bool on, Action a)> o) { var r = Box(c, "row"); r.style.marginBottom = 7; Text(r, t, "choice"); foreach (var (nm, on, a) in o) Btn(r, nm, () => { a(); ShowTitle(); }, on ? "on" : ""); }
            Line("チームの数", new[] { 2, 3, 4 }.Select(x => (x + "チーム", s.Teams == x, (Action)(() => { s.Teams = x; s.Seat = Mathf.Min(s.Seat, x - 1); })))); Line("1チームの人数", new[] { 1, 2, 3, 4, 5 }.Select(x => (x + "人", s.Size == x, (Action)(() => s.Size = x)))); Line("CPUの強さ", new[] { "やさしい", "ふつう", "強い" }.Select((x, i) => (x, s.Difficulty == i, (Action)(() => s.Difficulty = i)))); Line("制限時間", new[] { 10, 15, 20 }.Select(x => (x + "分", (int)s.Minutes == x, (Action)(() => s.Minutes = x)))); Line("自分のチーム", Enumerable.Range(0, s.Teams).Select(i => (Match.TeamNames[i], s.Seat == i, (Action)(() => s.Seat = i))));
            var b = Box(c, "row gap"); Btn(b, "試合を始める", game.StartMatch, "primary titlebtn"); Btn(b, "遊び方", () => HowTo()); Btn(b, "設定", OpenSettings); if (Application.platform != RuntimePlatform.WebGLPlayer) Btn(b, "終了", Application.Quit); var i2 = Text(c, "あなたはパケットの戦士。味方と敵のほかのメンバーは、すべてCPUが動かす。", "small"); i2.style.marginTop = 10; i2.Cls("dim");
        }
        public void ShowResult()
        {
            var win = M.Winner == Me.Team; Sfx.Play(win ? "win" : "lose"); modal.Clear(); redraw = null; var shade = Box(modal, "layer shade"); var m = Box(shade, "modal"); m.style.height = 740; var t = Text(m, M.Winner < 0 ? "引き分け" : win ? "勝利！" : "敗北…", "huge"); t.style.color = M.Winner < 0 ? Color.white : Color.Lerp(Look.Team(M.Winner), Color.white, 0.25f); Text(m, (M.Winner >= 0 ? M.Teams[M.Winner].Name + "チームの勝ち　" : "") + M.Reason + "　（" + (int)M.Time / 60 + "分" + ((int)M.Time % 60).ToString("00") + "秒）", "center");
            var s = Scroll(m); s.style.marginTop = 10; foreach (var team in M.Teams) { var b = Box(s, "box"); b.style.borderLeftWidth = 5; b.style.borderLeftColor = Look.Team(team.Index); var h = Box(b, "row"); void C(VisualElement p, string x, float w, string cls = "small") { var l = Text(p, x, cls); l.style.width = w; } C(h, team.Name + (team == Mine ? "（自分）" : "") + "　拠点 " + Mathf.CeilToInt(100 * Mathf.Max(0, team.Core.Hp) / team.Core.MaxHp) + "％", 330, "hudtext"); foreach (var x in new[] { "撃破", "倒された", "占領", "与ダメージ" }) C(h, x, 120, "tiny dim"); foreach (var f in team.Members.OrderByDescending(f => f.Damage)) { var r = Box(b, "row"); C(r, f.Name, 330, f.Human ? "small gold" : "small"); C(r, f.Kills.ToString(), 120); C(r, f.Deaths.ToString(), 120); C(r, f.Captures.ToString(), 120); C(r, ((int)f.Damage).ToString(), 120); } }
            var q = Box(m, "row gap"); q.style.justifyContent = Justify.Center; q.style.flexShrink = 0; Btn(q, "同じ設定でもう一度", () => { modal.Clear(); game.StartMatch(); }, "primary"); Btn(q, "タイトルへ", () => { modal.Clear(); game.GoTitle(); });
        }
    }
}
