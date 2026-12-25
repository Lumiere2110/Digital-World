using System;
using System.Collections.Generic;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static DigitalWorld.Game.UiKit;

namespace DigitalWorld.Game
{
    /// <summary>試合中の表示。画面を開くもの（持ち物・市場など）は Windows.cs。</summary>
    public sealed partial class Ui : MonoBehaviour
    {
        private GameManager game; private VisualElement root, tags, hud, modal, title, fxLayer, toasts, feed, prompt, statusRow, slots, teamRow, siteRow, respawn, tint, hit, guide, bannerBox; private Radar radar;
        private VisualElement hp, stamina, channel, cross; private Label resume, hpText, money, order, rule, ruleWhy, clock, note, weapon, ammo, promptKey, promptText, channelText, respawnText, respawnLost, big, bigSub; private float bigT, hitT; private string slotKey = "", statusKey = "", feedKey = "";
        private readonly List<(VisualElement root, VisualElement bar)> teamBars = new List<(VisualElement, VisualElement)>(); private readonly List<Label> siteChips = new List<Label>(); private readonly List<VisualElement> glitch = new List<VisualElement>();
        private readonly List<(Label l, Vector3 p, float t)> dmg = new List<(Label, Vector3, float)>(); private readonly List<(VisualElement e, Label l, VisualElement bar)> names = new List<(VisualElement, Label, VisualElement)>(); private readonly List<Label> marks = new List<Label>(); private int nameN, markN;
        private Match M => game.Match; private Fighter Me => game.Me; private Team Mine => M.Teams[Me.Team]; public bool ModalOpen => modal.childCount > 0;
        private readonly bool[] done = new bool[5]; private string lost = "", killer = "";

        public void Init(GameManager g)
        {
            game = g; var doc = gameObject.AddComponent<UIDocument>(); doc.panelSettings = Resources.Load<PanelSettings>("DW_Panel"); root = doc.rootVisualElement; root.styleSheets.Add(Resources.Load<StyleSheet>("DW_Style")); root.Cls("root"); root.pickingMode = PickingMode.Ignore; root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(Art.Font));
            VisualElement Layer() { var l = Box(root, "layer"); l.pickingMode = PickingMode.Ignore; return l; }
            fxLayer = Layer(); tags = Layer(); hud = Layer(); title = Layer(); modal = Layer(); var top = Layer(); BuildHud(); toasts = Box(top); At(toasts, null, null, 18, 96); toasts.style.alignItems = Align.FlexEnd; toasts.pickingMode = PickingMode.Ignore; Text(top, "Digital-World", "badge").pickingMode = PickingMode.Ignore;
        }
        private static void Show(VisualElement e, bool on) { var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (e.style.display != d) e.style.display = d; }
        private static void At(VisualElement e, float? left, float? bottom, float? right = null, float? top = null) { e.style.position = Position.Absolute; if (left.HasValue) e.style.left = left.Value; if (right.HasValue) e.style.right = right.Value; if (bottom.HasValue) e.style.bottom = bottom.Value; if (top.HasValue) e.style.top = top.Value; }
        private static VisualElement Meter(VisualElement p, Color c, string cls = "meter") { var m = Box(p, cls); var b = Box(m); b.style.backgroundColor = c; return b; }
        private static void Fill(VisualElement b, float v) => b.style.width = Length.Percent(Mathf.Clamp01(v) * 100);
        private static VisualElement Middle(VisualElement p, float bottom, bool fromTop = false) { var e = Box(p); e.style.position = Position.Absolute; e.style.left = 0; e.style.right = 0; if (fromTop) e.style.top = bottom; else e.style.bottom = bottom; e.style.alignItems = Align.Center; e.pickingMode = PickingMode.Ignore; return e; }

        private void BuildHud()
        {
            // 左上：レーダーと資金
            radar = new Radar { Size = 196 }; hud.Add(radar); At(radar, 16, null, null, 14); var box = Box(hud, "panel"); At(box, 16, null, null, 218); box.style.width = 236; money = Text(box, "", "hudtext gold"); order = Text(box, "", "small dim");
            guide = Box(hud, "panel"); At(guide, 16, null, null, 300); guide.style.width = 290;
            // 上：時間・拠点・施設
            var top = Middle(hud, 10, true); teamRow = Box(top, "row"); siteRow = Box(top, "row"); siteRow.style.marginTop = 6; clock = new Label().Cls("panel big center"); clock.style.width = 96; clock.style.marginLeft = clock.style.marginRight = 3; note = Text(top, "", "panel small bad"); note.style.marginTop = 5;
            // 左下：HP・状態・ドロップルール
            var left = Box(hud); At(left, 16, 30); left.style.width = 330; var r = Box(left, "panel"); rule = Text(r, "", "hudtext"); ruleWhy = Text(r, "", "tiny dim"); r.style.marginBottom = 6; statusRow = Box(left, "wrap"); var h = Box(left, "panel"); hpText = Text(h, "", "hudtext"); hp = Meter(h, Art.Hex(0x5CF08A)); stamina = Meter(h, Art.Hex(0xFFE04A), "meter thin"); stamina.parent.style.marginTop = 4;
            // 右下：武器とアイテム
            var right = Box(hud); At(right, null, 30, 18); right.style.alignItems = Align.FlexEnd; var w = Box(right, "panel"); w.style.alignItems = Align.FlexEnd; w.style.marginBottom = 6; weapon = Text(w, "", "hudtext"); ammo = Text(w, "", "h1"); slots = Box(right, "row");
            keys = Text(hud, Keys, "tiny keys"); goalMark = Text(hud, "", "goalmark"); badge = Text(hud, "", "panel hudtext gold"); At(badge, 222, null, null, 62); At(keys, null, 4, 18);
            // 中央
            cross = Box(hud); At(cross, 0, 0, 0, 0); cross.style.alignItems = Align.Center; cross.style.justifyContent = Justify.Center; cross.Add(new Crosshair()); hit = Text(cross, "×", "big"); hit.style.position = Position.Absolute; hit.style.fontSize = 34; hit.style.opacity = 0;
            var mid = Middle(hud, 236); resume = Text(mid, "画面をクリックすると、マウスで操作できます", "panel hudtext gold"); prompt = Box(mid, "prompt"); promptKey = Text(prompt, "E", "key"); promptText = Text(prompt, ""); channel = Meter(mid, Art.Hex(0x6EE2FF)); channel.parent.style.width = 260; channel.parent.style.marginTop = 6; channelText = Text(mid, "", "small");
            var b = Middle(hud, 150, true); bannerBox = Box(b, "banner"); big = Text(bannerBox, "", "huge"); bigSub = Text(bannerBox, "", "h2 center"); bigSub.style.marginTop = 0; bigSub.style.marginBottom = 0;
            respawn = Middle(hud, 330); var rb = Box(respawn, "card"); rb.style.width = 520; rb.style.alignItems = Align.Center; respawnText = Text(rb, "", "h1 center"); respawnLost = Text(rb, "", "gap center");
            feed = Box(hud); At(feed, null, null, 18, 14); feed.style.alignItems = Align.FlexEnd;
            tint = Box(fxLayer, "layer"); tint.style.borderTopWidth = tint.style.borderBottomWidth = tint.style.borderLeftWidth = tint.style.borderRightWidth = 26; for (var i = 0; i < 9; i++) { var e = Box(fxLayer); e.style.position = Position.Absolute; glitch.Add(e); }
            foreach (var e in root.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore; toastsReady = true;
        }
        private bool toastsReady; private Label keys, badge; private const string Keys = "Q 持ちかえ　R 装填　C 回避　右クリック 防御／狙う　E 操作　F 調べる　T 命令　Tab 持ち物　M 地図　Esc メニュー";

        public void StartMatch()
        {
            CloseModal(); Show(title, false); Show(hud, true); Show(tags, true); teamRow.Clear(); teamBars.Clear(); siteRow.Clear(); siteChips.Clear(); feed.Clear(); toasts.Clear(); slotKey = statusKey = ""; Array.Clear(done, 0, done.Length); lost = killer = ""; foreach (var d in dmg) d.l.RemoveFromHierarchy(); dmg.Clear();
            for (var i = 0; i < M.Teams.Count; i++) { if (i == (M.Teams.Count + 1) / 2) teamRow.Add(clock); var t = M.Teams[i]; var b = Box(teamRow, "panel"); b.style.width = 158; b.style.marginLeft = b.style.marginRight = 3; var l = Text(b, t.Name + (t == Mine ? "（自分）" : ""), "small"); l.style.color = Color.Lerp(Look.Team(i), Color.white, 0.25f); l.style.unityFontStyleAndWeight = FontStyle.Bold; teamBars.Add((b, Meter(b, Look.Team(i), "meter thin"))); }
            foreach (var s in M.Sites) siteChips.Add(Text(siteRow, Short(s.Kind), "sitechip")); radar.M = M; radar.Game = game; modal.Clear(); guide.style.width = 290; var kind = game.Kind; keys.text = (kind == Kind.Practice ? "P ルールを変える　O CPUを止める／動かす　" : "") + Keys; badge.text = kind == Kind.Practice ? "練習" : kind == Kind.Online ? "オンライン" : ""; Show(badge, badge.text != ""); Show(goalMark, false); if (kind == Kind.Tutorial) { DrawLesson(); Banner("チュートリアル", Look.Team(Me.Team), "左の説明を見ながら、やってみよう"); return; } Guide(); Banner("敵の拠点サーバーを破壊せよ", Look.Team(Me.Team), Mine.Name + "チーム　出撃");
        }
        public static string Short(SiteKind k) => k == SiteKind.Resource ? "資源" : k == SiteKind.Market ? "市場" : k == SiteKind.Info ? "情報" : k == SiteKind.Defense ? "防衛" : k == SiteKind.Comm ? "通信" : "中央";
        private void Banner(string s, Color c, string sub = "") { big.text = s; big.style.color = Color.Lerp(c, Color.white, 0.3f); bigSub.text = sub; bigT = 2.8f; Show(bigSub, sub != ""); }
        private static readonly string[] Steps = { "パケット君に近づき、Eで荷物を受け取る", "拠点に戻り、チェストか武器製作台を使う", "色のついた円のサーバーを占領する", "装備を1つ強くする（製作・購入・強化）", "敵の城にある拠点サーバーを攻撃する" };
        private void Guide() { guide.Clear(); var n = done.Count(x => x); if (n == Steps.Length) { Show(guide, false); return; } Show(guide, true); Text(guide, "はじめの目標 " + n + "/" + Steps.Length, "small accent"); for (var i = 0; i < Steps.Length; i++) Text(guide, (done[i] ? "✓ " : "・") + Steps[i], done[i] ? "small good" : "small"); }
        private void Step(int i) { if (done[i] || game.Kind == Kind.Tutorial) return; done[i] = true; Sfx.Play("kill", 0.5f); Guide(); }

        public void Toast(string s, string cls = "") { if (!toastsReady) return; var t = Text(toasts, s, "toast " + cls); t.pickingMode = PickingMode.Ignore; while (toasts.childCount > 4) toasts.RemoveAt(0); t.schedule.Execute(() => t.style.opacity = 0).StartingIn(3200); t.schedule.Execute(() => t.RemoveFromHierarchy()).StartingIn(3700); }
        private void Feed(Fighter a, Fighter b, string how)
        {
            var r = Box(feed, "feed"); void N(Fighter f) { var l = Text(r, f == null ? "設備" : f.Name); l.style.color = f == null ? Look.Neutral : Color.Lerp(Look.Team(f.Team), Color.white, 0.2f); if (f != null && f.Human) l.style.unityFontStyleAndWeight = FontStyle.Bold; } N(a); Text(r, "　▶　", "dim"); N(b); if (how != null) Text(r, "　" + how, "gold"); r.pickingMode = PickingMode.Ignore; while (feed.childCount > 3) feed.RemoveAt(0); r.schedule.Execute(() => r.RemoveFromHierarchy()).StartingIn(6000);
        }

        /// <summary>試合の出来事を、お知らせにする。</summary>
        public void On(GameEvent e)
        {
            var mine = e.Who == Me; var team = e.Team == Me.Team;
            switch (e.Kind)
            {
                case Ev.Hit: if (mine && e.Other != Me) { Damage(e.Pos.U() + Vector3.up * 0.6f, e.Value, Color.white); hitT = 0.18f; } break;
                case Ev.Block: if (mine) Damage(e.Pos.U() + Vector3.up * 0.7f, 0, Art.Hex(0x6EE2FF), "防御"); break;
                case Ev.Spark: if (mine && e.Ref is Structure st) { Damage(e.Pos.U() + UnityEngine.Random.insideUnitSphere, e.Value, Art.Hex(0xFFC46A)); hitT = 0.18f; if (st.Kind == StructKind.Core) Step(4); } break;
                case Ev.Kill:
                    if (e.Other != null && !e.Other.Guard) Feed(e.Who, e.Other, e.Text); if (mine && e.Other != null) { Sfx.Play("kill"); Toast(e.Other.Name + "を倒した" + (e.Other.Guard ? "" : e.Text != null ? "　賞金 +90" : "　資金 +20"), "gold"); if (Me.Streak == 4) Banner("賞金首になった", Art.Hex(0xFFD23D), "4連続で撃破：倒されると全部落とす"); }
                    if (e.Other == Me) { killer = e.Who != null ? e.Who.Name : ""; var b = M.Boxes.LastOrDefault(x => x.From == Me.Name && x.Life > 89); lost = b == null ? "持ち物は失っていない" : "落とした物：" + string.Join("・", b.Items.Select(i => i.Label)); CloseModal(); } break;
                case Ev.Pickup: if (mine && !string.IsNullOrEmpty(e.Text)) { Toast(e.Text, "good"); if (e.Text.EndsWith("を買った")) Step(3); } break;
                case Ev.Open: if (mine) Step(0); break;
                case Ev.Trap: if (mine) { Banner(e.Text, Art.Hex(0xFF5C78)); } break; case Ev.Known: if (mine) Toast(e.Text, e.Value > 0 ? "gold" : "good"); break;
                case Ev.Capture: { var old = (int)e.Value; var s = (Site)e.Ref; var nm = M.Teams[e.Team].Name; if (team) { Banner(e.Text + "を占領", Look.Team(e.Team), Site.Gain(s.Kind)); if (Vec.Dist(Me.Pos, s.Pos) < 30) Step(2); } else if (old == Me.Team) { Banner(e.Text + "を奪われた", Look.Team(e.Team), nm + "チームが占領"); Sfx.Play("lost"); } else Toast(nm + "が" + e.Text + "を占領"); break; }
                case Ev.Broken: { var s = (Structure)e.Ref; if (s.Team == Me.Team && s.Kind != StructKind.Core) Toast("自分の" + Structure.Name(s.Kind) + "が壊された", "bad"); else if (mine && s.Kind != StructKind.Core) Toast(Structure.Name(s.Kind) + "を破壊　資金 +60", "gold"); break; }
                case Ev.Out: Banner(e.Text, Look.Team(e.Team), team ? "あなたのチームは敗北した" : "残り" + M.Teams.Count(t => t.Alive) + "チーム"); break;
                case Ev.Built: if (mine) { Toast(e.Text + (e.Ref is Structure ? "　設備の準備ができた" : "　完成"), "good"); if (!(e.Ref is Structure)) Step(3); } break; case Ev.Hacked: if (mine) Toast(e.Text + "のハッキングに成功", "good"); break; case Ev.Routed: if (mine) Toast(e.Text, "good"); break;
                case Ev.Info: if (mine || (e.Who == null && team)) Toast(e.Text); break; case Ev.Deny: if (mine) { Toast(e.Text, "bad"); Sfx.Play("deny"); } break; case Ev.Plant: if (mine) Toast(e.Text + "を仕掛けた", "good"); break;
                case Ev.Use: if (mine && e.Text == "scan") Toast("周囲45mを調べた"); break; case Ev.Deliver: if (team && Vec.Dist(e.Pos, Me.Pos) < 30) Toast("パケット君が拠点に到着　資金 +" + (int)e.Value, "gold"); break; case Ev.Ui: if (mine) { Step(1); OpenTarget((Target)e.Ref); } break;
            }
        }
        private void Damage(Vector3 p, float v, Color c, string s = null) { var l = Text(tags, s ?? Mathf.Max(1, Mathf.RoundToInt(v)).ToString(), "dmg"); l.style.color = c; l.pickingMode = PickingMode.Ignore; dmg.Add((l, p + UnityEngine.Random.insideUnitSphere * 0.3f, 0)); if (dmg.Count > 24) { dmg[0].l.RemoveFromHierarchy(); dmg.RemoveAt(0); } }

        private bool ToPanel(Vector3 world, out Vector2 p) { var cam = game.Camera; var s = cam.WorldToScreenPoint(world); p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(s.x, Screen.height - s.y)); return s.z > 0.3f && s.x > -60 && s.x < Screen.width + 60 && s.y > -40 && s.y < Screen.height + 40; }

        // ───────── 毎フレーム ─────────
        public void Tick(float dt)
        {
            if (game.Mode == Mode.Title) TitleTick(); WindowTick(); if (game.Mode != Mode.Play) { Show(hud, false); Show(tags, false); Show(fxLayer, false); return; }
            // 画面を開いているあいだ、お知らせは最新の1件だけを下に出す
            for (var i = 0; i < toasts.childCount; i++) Show(toasts[i], !ModalOpen || i == toasts.childCount - 1); toasts.style.top = ModalOpen ? StyleKeyword.Auto : 126; toasts.style.bottom = ModalOpen ? 10 : StyleKeyword.Auto;
            Show(hud, !Paused && !ModalOpen); Show(tags, !ModalOpen); Show(fxLayer, true); var me = Me; if (me == null) return;
            // 上段
            var rest = Mathf.Max(0, M.Limit - M.Time); clock.text = (int)rest / 60 + ":" + ((int)rest % 60).ToString("00"); clock.style.color = rest < 60 ? Art.Hex(0xFF8490) : Color.white; for (var i = 0; i < teamBars.Count; i++) { var t = M.Teams[i]; Fill(teamBars[i].bar, t.Core.Hp / t.Core.MaxHp); teamBars[i].root.style.opacity = t.Alive ? 1 : 0.4f; }
            for (var i = 0; i < siteChips.Count; i++) { var s = M.Sites[i]; Color c = Look.Team(s.Owner); siteChips[i].style.borderTopColor = siteChips[i].style.borderBottomColor = siteChips[i].style.borderLeftColor = siteChips[i].style.borderRightColor = c; var bg = s.Owner < 0 ? Art.Hex(0x0C1630) : c * 0.45f; bg.a = 0.85f; siteChips[i].style.backgroundColor = bg; siteChips[i].style.opacity = s.Cap > 0 || s.Contested ? 0.55f + 0.45f * Mathf.Sin(Time.time * 9) : 1; }
            var core = Mine.Core; note.text = core.Hurt > 5 ? "拠点サーバーが攻撃されている！" : M.Decay > 1.05f ? "回線が不安定：設備へのダメージ " + M.Decay.ToString("0.0") + "倍" : ""; Show(note, note.text != "");
            // 自分
            hpText.text = "HP " + Mathf.CeilToInt(me.Hp) + " / " + (int)me.MaxHp + (me.Armor != null ? "　" + me.Armor.Label : ""); Fill(hp, me.Hp / me.MaxHp); hp.style.backgroundColor = Color.Lerp(Art.Hex(0xFF4A5C), Art.Hex(0x5CF08A), me.Hp / me.MaxHp * 1.4f - 0.2f); Fill(stamina, me.Stamina / 100);
            var dr = M.Rule(me, out var why); rule.text = "倒されたら：" + (dr == DropRule.Half ? "一部を落とす" : dr == DropRule.All ? "全部落とす" : "何も落とさない"); rule.style.color = dr == DropRule.All ? Art.Hex(0xFF8490) : dr == DropRule.Keep ? Art.Hex(0x78FFB0) : Color.white; ruleWhy.text = dr == DropRule.Half ? "通常：素材の半分と、持ち物の一部。装備は残る" : dr == DropRule.All ? why + "：持ち物と装備をすべて落とす" : why + "が守っている";
            Status(me); weapon.text = me.Hand.Label; ammo.text = me.Active == 0 ? "近接" : me.Reloading > 0 ? "装填中" : me.Ammo + " / " + me.Gun.Def.Mag; Slots(me);
            money.text = "資金 " + (int)Mine.Money; order.text = "データ片 " + M.Stock(me, Items.Shard) + "　結晶 " + M.Stock(me, Items.Crystal) + "\n味方への命令：" + OrderName(Mine.Order); radar.MarkDirtyRepaint();
            // 中央
            Show(resume, game.NeedClick); Show(cross, me.Alive && !ModalOpen); hitT -= dt; hit.style.opacity = hitT > 0 ? 1 : 0; Prompt(me); bigT -= dt; bannerBox.style.opacity = me.Alive ? Mathf.Clamp01(bigT * 2) : 0;
            Show(respawn, !me.Alive); if (!me.Alive) { respawnText.text = Mine.Alive ? "復活まで " + Mathf.CeilToInt(Mathf.Max(0, me.Respawn)) + "秒" : "チーム敗北：観戦中（Escでメニュー）"; respawnLost.text = (killer != "" ? killer + "に倒された\n" : "") + lost; }
            Tint(me); Tags(me, dt); LessonTick();
            if (game.Kind == Kind.Practice) badge.text = "練習" + (M.Rules.Still ? "　CPU停止中" : "") + (M.Rules.God ? "　無敵" : "") + (M.Rules.Free ? "　製作無料" : ""); if (M.Rules.NoLimit) clock.text = "∞";
        }
        private bool Paused => game.Paused;
        private void Prompt(Fighter me)
        {
            var t = ModalOpen ? null : M.Find(me); var ch = me.Channel; var busy = ch != null && me.ChannelTime > 0 && ch.Time > 0.1f; Show(prompt, me.Alive && (t != null || busy)); if (t != null) promptText.text = t.Text + (t.Kind == TargetKind.Packet && !((Packet)t.Ref).Known[me.Team] ? "　／　F 調べる" : ""); promptKey.text = "E";
            Show(channel.parent, busy); Show(channelText, busy); if (busy) { Fill(channel, me.ChannelTime / ch.Time); channelText.text = me.Inspecting ? "調べている…" : ch.Time > 1 ? "押し続ける" : ""; }
            // 近くの施設の占領条件
            if (t == null && !busy && me.Alive && !ModalOpen) { var s = M.Sites.FirstOrDefault(x => Vec.Dist(x.Pos, me.Pos) < x.Radius + 4 && x.Owner != me.Team); if (s != null) { var ok = M.CanHold(s, me.Team, out var why); Show(prompt, true); promptKey.text = "占領"; promptText.text = s.Contested ? "敵と争っている" : ok || why.StartsWith("守護") && s.Kind != SiteKind.Center ? Site.How(s.Kind) + (s.Cap > 0 ? "　" + (int)(s.Cap / s.Need * 100) + "％" : "") : why; } }
        }
        private void Status(Fighter f)
        {
            var l = new List<(string s, int c)>(); void A(float t, string s, int c) { if (t > 0) l.Add((s + " " + Mathf.CeilToInt(t), c)); } A(f.Infect, "感染", 0x8CFF4A); A(f.Glitch, "グリッチ", 0xD08CFF); if (f.Load > 0.08f) l.Add(("過負荷 " + (int)(f.Load * 100) + "％", 0xFF9A5C)); A(f.Jam, "妨害", 0xFFE45C); A(f.Corrupt, "データ破損", 0xFF6B80); A(f.NoArmor, "防具無効", 0xFF6B80); A(f.Seen.Where((x, i) => i != f.Team).Max(), "位置を知られている", 0xFFE45C); A(f.Boost, "オーバークロック", 0x5BE8FF); A(f.Immune, "保護中", 0x7CFF9A); A(f.Safe, "復活直後の無敵", 0xFFFFFF); if (f.Backup) l.Add(("バックアップ", 0x78FFB0)); if (f.Bounty) l.Add(("賞金首", 0xFFD23D));
            var k = string.Join("|", l); if (k == statusKey) return; statusKey = k; statusRow.Clear(); foreach (var (s, c) in l) { var e = Text(statusRow, s, "chip"); e.style.backgroundColor = new Color(0.05f, 0.09f, 0.2f, 0.85f); e.style.color = Art.Hex(c); e.pickingMode = PickingMode.Ignore; }
        }
        /// <summary>数字キー 3〜9 で使えるアイテム。</summary>
        public List<string> Quick(Fighter f) => Items.All.Where(d => (d.Kind == ItemKind.Use || d.Kind == ItemKind.Trap) && f.Bag.Count(d.Id) > 0).Select(d => d.Id).Take(7).ToList();
        private void Slots(Fighter f) { var q = Quick(f); var k = string.Join(",", q.Select(i => i + f.Bag.Count(i))); if (k == slotKey) return; slotKey = k; slots.Clear(); for (var i = 0; i < q.Count; i++) { var s = Box(slots, "slot"); var r = Box(s, "row between"); Text(r, (i + 3).ToString(), "accent"); Text(r, "×" + f.Bag.Count(q[i])); Text(s, Items.Get(q[i]).Name); foreach (var e in s.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore; } }
        public static string OrderName(Order o) => o == Order.Attack ? "敵拠点を攻める" : o == Order.Defend ? "拠点を守る" : o == Order.Capture ? "施設を占領する" : o == Order.Collect ? "パケット君を集める" : "おまかせ";
        public void NextOrder() { var next = (Order)(((int)Mine.Order + 1) % 5); game.Act(Do.Order, (int)next); Mine.Order = next; Sfx.Play("open"); Toast("命令：" + OrderName(Mine.Order), "gold"); }

        private void Tint(Fighter f)
        {
            Color c = Color.clear; if (f.Alive) { if (f.Hurt > 0) { c = Art.Hex(0xFF3048); c.a = f.Hurt * 1.4f; } else if (f.Infect > 0) { c = Art.Hex(0x7CFF3C); c.a = 0.22f; } else if (f.Load > 0.2f) { c = Art.Hex(0xFF7A3D); c.a = f.Load * 0.4f; } else if (f.Jam > 0) { c = Art.Hex(0xFFE45C); c.a = 0.2f; } else if (f.Hp < 30) { c = Art.Hex(0xFF3048); c.a = 0.16f + 0.1f * Mathf.Sin(Time.time * 6); } }
            tint.style.borderTopColor = tint.style.borderBottomColor = tint.style.borderLeftColor = tint.style.borderRightColor = c; var on = f.Alive && f.Glitch > 0; for (var i = 0; i < glitch.Count; i++) { Show(glitch[i], on); if (!on || Time.frameCount % 4 != i % 4) continue; var g = glitch[i].style; g.left = Length.Percent(UnityEngine.Random.Range(-10, 80)); g.top = Length.Percent(UnityEngine.Random.Range(0, 100)); g.width = Length.Percent(UnityEngine.Random.Range(8, 45)); g.height = UnityEngine.Random.Range(3, 26); var k = Art.Hex(new[] { 0xC15CFF, 0x35D6FF, 0xFF4FA0, 0xFFFFFF }[UnityEngine.Random.Range(0, 4)]); k.a = UnityEngine.Random.Range(0.12f, 0.4f); g.backgroundColor = k; }
        }

        private void Mark(Vector3 p, string s, Color c, float range = 999) { if (!ToPanel(p, out var q)) return; if (markN == marks.Count) { var n = Text(tags, "", "tag"); n.pickingMode = PickingMode.Ignore; marks.Add(n); } var l = marks[markN++]; Show(l, true); l.text = s; l.style.color = c; l.style.left = q.x; l.style.top = q.y; l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); }
        private void Tags(Fighter me, float dt)
        {
            nameN = markN = 0; var cam = game.Camera.transform.position;
            foreach (var v in game.View.Fighters.Values)
            {
                var f = v.F; if (f == me || !f.Alive || !v.Root.activeSelf) continue; var d = Vector3.Distance(cam, v.Pos); var ally = f.Team == me.Team; var seen = !ally && f.Seen[me.Team] > 0 && me.Jam <= 0; if (d > (ally ? 60 : seen ? 110 : 45) || (!ally && !seen && !M.World.Sees(cam.N(), f.Chest, me.Team)) || !ToPanel(v.Pos + Vector3.up * (f.Boss ? 3.4f : 2.15f), out var p)) continue;
                if (nameN == names.Count) { var e = Box(tags, "name"); var l = Text(e, ""); var b = Meter(e, Color.white, "meter thin"); b.parent.style.width = 66; b.parent.style.height = 5; foreach (var x in e.Query<VisualElement>().ToList()) x.pickingMode = PickingMode.Ignore; names.Add((e, l, b)); }
                var t = names[nameN++]; Show(t.e, true); t.e.style.left = p.x - 60; t.e.style.top = p.y - 26; t.l.text = f.Name + (f.Bounty ? "【賞金首】" : "") + (seen && d > 45 ? " " + (int)d + "m" : ""); t.l.style.color = Color.Lerp(Look.Team(f.Team), Color.white, 0.25f); t.bar.style.backgroundColor = f.Team < 0 ? Art.Hex(0xFF9A7A) : Look.Team(f.Team); Fill(t.bar, f.Hp / f.MaxHp);
            }
            for (var i = nameN; i < names.Count; i++) Show(names[i].e, false);
            foreach (var p in M.Packets) if (p.Age > 0 && !p.Opened && Vec.Dist(p.Pos, me.Pos) < 13) Mark(p.Pos.U() + Vector3.up * 1.95f, p.Label + (p.Known[me.Team] ? p.Trap != null ? " 罠" : " 安全" : ""), p.Known[me.Team] ? p.Trap != null ? Art.Hex(0xFF8490) : Art.Hex(0x78FFB0) : Color.white);
            var here = Mine; if (Layout.InsideBase(me.Team, me.Pos, 6)) { Mark(here.ChestPos.U() + Vector3.up * 2.1f, "チェスト", Color.white); Mark(here.BenchPos.U() + Vector3.up * 2.3f, "武器製作台", Color.white); Mark(here.PortalPos.U() + Vector3.up * 1.4f, "転送門", Color.white); }
            foreach (var s in M.Sites) { var d = Vec.Dist(s.Pos, me.Pos); if (d < 75) Mark(s.Pos.U() + (s.Kind == SiteKind.Center ? s.Face.U() * 8 : Vector3.zero) + Vector3.up * 6.5f, s.Name + (s.Owner >= 0 ? "　" + M.Teams[s.Owner].Name : ""), Color.Lerp(Look.Team(s.Owner), Color.white, 0.35f)); if (d < 32) foreach (var r in s.Relays) Mark(r.Pos.U() + Vector3.up * 3.2f, "中継器" + r.Number + (r.Team >= 0 && s.Owner != r.Team ? " " + Mathf.CeilToInt(r.Time) : ""), r.Team >= 0 ? Look.Team(r.Team) : Color.white); }
            foreach (var r in M.Map.Routers) if (Vec.Dist(r.Pos, me.Pos) < 45) Mark(r.Pos.U() + Vector3.up * 6.6f, "ルーター" + (r.Team >= 0 ? "　" + M.Teams[r.Team].Name + "へ配送中" : ""), Color.white);
            foreach (var b in M.Boxes) { var d = Vec.Dist(b.Pos, me.Pos); if (d < 30 || b.From == me.Name) Mark(b.Pos.U() + Vector3.up * 1.6f, b.From + "の持ち物" + (d > 30 ? " " + (int)d + "m" : ""), Art.Hex(0xFFD85A)); }
            foreach (var s in M.Structures) if (s.Alive && s.Hurt > 0 && Vec.Dist(s.Pos, me.Pos) < 45) Mark(s.Top.U() + Vector3.up * 1.5f, Structure.Name(s.Kind) + " " + Mathf.CeilToInt(100 * s.Hp / s.MaxHp) + "％", Color.Lerp(Look.Team(s.Side), Color.white, 0.3f));
            if (Mine.Alive && Mine.Core.Hurt > 5 && Vec.Dist(Mine.Base, me.Pos) > 45) Mark(Mine.Core.Pos.U() + Vector3.up * 18, "拠点が攻撃されている " + (int)Vec.Dist(Mine.Base, me.Pos) + "m", Art.Hex(0xFF8490));
            foreach (var t in M.Teams) if (t != Mine && t.Alive && Vec.Dist(t.Base, me.Pos) > 45) Mark(t.Core.Pos.U() + Vector3.up * 24, t.Name + "の拠点 " + (int)Vec.Dist(t.Base, me.Pos) + "m", Color.Lerp(Look.Team(t.Index), Color.white, 0.3f)); if (Mine.Alive && Mine.Core.Hurt <= 5 && Vec.Dist(Mine.Base, me.Pos) > 45) Mark(Mine.Core.Pos.U() + Vector3.up * 24, "自分の拠点 " + (int)Vec.Dist(Mine.Base, me.Pos) + "m", Color.white);
            for (var i = markN; i < marks.Count; i++) Show(marks[i], false);
            for (var i = dmg.Count - 1; i >= 0; i--) { var (l, p, t) = dmg[i]; t += dt; if (t > 0.8f) { l.RemoveFromHierarchy(); dmg.RemoveAt(i); continue; } dmg[i] = (l, p, t); var on = ToPanel(p + Vector3.up * t * 1.5f, out var q); Show(l, on); l.style.left = q.x; l.style.top = q.y; l.style.opacity = Mathf.Clamp01((0.8f - t) * 3); }
        }
    }

    /// <summary>照準。銃は、狙いのぶれに合わせて開く。</summary>
    public sealed class Crosshair : VisualElement
    {
        public Crosshair() { style.width = 80; style.height = 80; generateVisualContent += Draw; schedule.Execute(MarkDirtyRepaint).Every(33); }
        private static void Draw(MeshGenerationContext c)
        {
            var me = GameManager.I?.Me; if (me == null) return; var p = c.painter2D; var m = new Vector2(40, 40); var gun = me.Active == 1; var gap = gun ? 6 + me.Gun.Def.Spread * (me.Aiming ? 1 : 3) + (me.Glitch > 0 ? 12 : 0) + Mathf.Clamp01(me.Cool * 5) * 4 : 0;
            foreach (var (col, w) in new[] { (new Color(0.05f, 0.08f, 0.2f, 0.7f), 4f), (Color.white, 2f) }) { p.strokeColor = col; p.lineWidth = w; if (gun) foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }) { p.BeginPath(); p.MoveTo(m + d * gap); p.LineTo(m + d * (gap + 8)); p.Stroke(); } p.BeginPath(); p.Arc(m, gun ? 1 : 5, 0, 360); p.Stroke(); }
        }
    }

    /// <summary>レーダーと全体地図。敵は、見つけているあいだだけ映る。</summary>
    public sealed class Radar : VisualElement
    {
        public Match M; public GameManager Game; public bool Full; private float size; public float Size { set { size = value; style.width = style.height = value; } get => size; }
        public Radar() { generateVisualContent += Draw; pickingMode = PickingMode.Ignore; }
        public Vector2 Map(System.Numerics.Vector3 w) => new Vector2(size / 2 + w.X / 128 * size / 2, size / 2 - w.Z / 128 * size / 2);
        private void Draw(MeshGenerationContext c)
        {
            if (M == null || M.Player == null) return; var me = M.Player; var p = c.painter2D; var mid = Vector2.one * size / 2; const float range = 62; var yaw = Game.Yaw * Mathf.Deg2Rad; float cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw); var k = size / 2 / range;
            Vector2 P(System.Numerics.Vector3 w) { if (Full) return Map(w); float x = w.X - me.Pos.X, z = w.Z - me.Pos.Z; return mid + new Vector2(x * cs - z * sn, -(x * sn + z * cs)) * k; }
            bool In(Vector2 q) => Full || (q - mid).magnitude < size / 2 - 6; Vector2 Clip(Vector2 q) { if (Full) return q; var d = q - mid; var r = size / 2 - 8; return d.magnitude > r ? mid + d.normalized * r : q; }
            void Dot(Vector2 q, float r, Color col) { p.fillColor = col; p.BeginPath(); p.Arc(q, r, 0, 360); p.Fill(); } void Circle(Vector2 q, float r, Color col, float w) { p.strokeColor = col; p.lineWidth = w; p.BeginPath(); p.Arc(q, r, 0, 360); p.Stroke(); }
            void Poly(Color col, params Vector2[] v) { p.fillColor = col; p.BeginPath(); p.MoveTo(v[0]); for (var i = 1; i < v.Length; i++) p.LineTo(v[i]); p.ClosePath(); p.Fill(); }
            var bg = Art.Hex(0x0E1C3C); bg.a = 0.82f; if (Full) Poly(bg, Vector2.zero, new Vector2(size, 0), Vector2.one * size, new Vector2(0, size)); else Dot(mid, size / 2, bg);
            // 回線
            p.strokeColor = new Color(0.45f, 0.8f, 0.95f, 0.35f); p.lineWidth = Full ? 4 : 3; foreach (var (a, b) in M.Map.Links) { Vector2 u = P(M.Map.Nodes[a]), v = P(M.Map.Nodes[b]); if (!Full) { var any = false; Vector2 s = u, e = u; for (var i = 0; i <= 24; i++) { var q = Vector2.Lerp(u, v, i / 24f); if (!In(q)) continue; if (!any) s = q; e = q; any = true; } if (!any) continue; u = s; v = e; } p.BeginPath(); p.MoveTo(u); p.LineTo(v); p.Stroke(); }
            foreach (var t in M.Teams) { var q = P(t.Base); var col = Look.Team(t.Index); if (!t.Alive) col *= 0.4f; col.a = 0.9f; if (Full) { var h = Layout.BaseHalf / 128 * size / 2; p.strokeColor = col; p.lineWidth = 4; p.BeginPath(); p.MoveTo(q + new Vector2(-h, -h)); p.LineTo(q + new Vector2(h, -h)); p.LineTo(q + new Vector2(h, h)); p.LineTo(q + new Vector2(-h, h)); p.ClosePath(); p.Stroke(); } q = Clip(q); var s2 = Full ? 11 : 7; Poly(col, q + new Vector2(-s2, s2), q + new Vector2(-s2, -s2), q + new Vector2(-s2 / 2, -s2 / 3), q + new Vector2(0, -s2 * 1.3f), q + new Vector2(s2 / 2, -s2 / 3), q + new Vector2(s2, -s2), q + new Vector2(s2, s2)); }
            foreach (var s in M.Sites) { var q = P(s.Pos); if (!In(q)) continue; var col = Look.Team(s.Owner); Circle(q, s.Radius * (Full ? size / 256 : k), col, Full ? 3 : 2); var f = col; f.a = 0.25f; Dot(q, s.Radius * (Full ? size / 256 : k), f); }
            foreach (var r in M.Map.Routers) { var q = P(r.Pos); if (In(q)) Poly(r.Team >= 0 ? Look.Team(r.Team) : Art.Hex(0x7FE9FF), q + new Vector2(0, -5), q + new Vector2(5, 0), q + new Vector2(0, 5), q + new Vector2(-5, 0)); }
            foreach (var x in M.Packets) if (x.Age > 0 && !x.Opened) { var q = P(x.Pos); if (In(q)) Dot(q, 2, new Color(1, 1, 1, 0.65f)); } foreach (var b in M.Boxes) { var q = P(b.Pos); if (In(q)) Poly(Art.Hex(0xFFD85A), q + new Vector2(-3, -3), q + new Vector2(3, -3), q + new Vector2(3, 3), q + new Vector2(-3, 3)); }
            void Enemy(System.Numerics.Vector3 w, int team) { var q = P(w); if (In(q)) { Dot(q, Full ? 7 : 5.5f, new Color(0, 0, 0, 0.5f)); Dot(q, Full ? 5.5f : 4.2f, Look.Team(team)); } }
            if (me.Jam > 0) { for (var i = 0; i < 40; i++) Dot(mid + UnityEngine.Random.insideUnitCircle * size * 0.46f, UnityEngine.Random.Range(1f, 5f), new Color(1, 0.9f, 0.4f, 0.5f)); }
            else { foreach (var f in M.Fighters) if (f.Alive && f.Team != me.Team && f.Seen[me.Team] > 0) Enemy(f.Pos, f.Team); foreach (var d in M.Decoys) if (d.Team != me.Team) for (var i = 0; i < 4; i++) { var a = d.Seed + i * 1.7f; Enemy(d.Pos + new System.Numerics.Vector3(Mathf.Cos(a + M.Time * 0.3f) * (4 + i * 2), 0, Mathf.Sin(a * 1.3f + M.Time * 0.25f) * (4 + i * 2)), d.Team); } }
            void Arrow(Fighter f, Color col, float s) { var q = P(f.Pos); if (!In(q)) return; var a = f == me && !Full ? 0 : f.Yaw - (Full ? 0 : yaw); if (f == me && Full) a = yaw; var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); var r = new Vector2(-d.y, d.x); Poly(new Color(0.03f, 0.06f, 0.15f, 0.8f), q + d * (s + 4), q - d * (s * 0.8f + 2) + r * (s * 0.8f + 3), q - d * (s * 0.8f + 2) - r * (s * 0.8f + 3)); Poly(col, q + d * s, q - d * s * 0.8f + r * s * 0.7f, q - d * s * 0.8f - r * s * 0.7f); }
            foreach (var f in M.Teams[me.Team].Members) if (f != me && f.Alive) Arrow(f, Look.Team(me.Team), Full ? 8 : 6); Arrow(me, Color.white, Full ? 11 : 8); if (!Full) Circle(mid, size / 2 - 1, new Color(0.55f, 0.85f, 1, 0.7f), 2);
        }
    }
}
