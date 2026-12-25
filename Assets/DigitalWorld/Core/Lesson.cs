using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    /// <summary>チュートリアル。動かない敵のいる本物の試合の上で、1つずつやってみる。毎歩 Before → Tick → After の順に呼ぶ。</summary>
    public sealed class Lesson
    {
        public sealed class Step
        {
            public string Part, Title, Text, Keys; public bool Read;        // Read＝読んだら Enter で次へ
            public Action Enter; public Action<GameEvent> On; public Action Each; public Func<float> Done; public Func<Vector3?> Mark; public string MarkName = "ここ";
        }
        public static MatchSettings Settings => new MatchSettings { Teams = 2, Size = 2, Seed = 12, Difficulty = 0, Minutes = 60, Human = true };
        public readonly List<Step> Steps = new List<Step>(); public int At { get; private set; } = -1; public bool Finished => At >= Steps.Count; public Step Now => Finished || At < 0 ? null : Steps[At]; public float Progress { get; private set; }
        /// <summary>次の課題に移ったときに呼ばれる。</summary>
        public Action Next;
        private readonly Match m; private readonly Fighter me, foe; private readonly Team home, enemy; private float a, b; private int n; private Packet packet; private Vector3 last;

        public Lesson(Match match)
        {
            m = match; me = m.Player; home = m.TeamOf(me); enemy = m.Teams[1 - home.Index]; foe = enemy.Members[0]; foe.Brain = null; m.Rules.Still = m.Rules.Calm = m.Rules.NoLimit = true; foreach (var x in enemy.Members) Away(x);
            Vector3 H(float u, float v) => Layout.InBase(home.Index, u, v); var site = m.Sites.Where(s => s.Kind == SiteKind.Resource).OrderBy(s => Vec.Dist(s.Pos, home.Base)).First();
            Add("操作", "歩く", "黄色の印まで歩こう。マウスで、向きを変えられる。", "W A S D　移動　　マウス　視点", () => { }, () => 1 - (Vec.Dist(me.Pos, H(12, 12)) - 3) / 10, () => H(12, 12));
            Add("操作", "走る・跳ぶ", "走りながら跳んでみよう。走ると、HPの下の黄色いスタミナが減る。", "Shift　走る　　Space　ジャンプ", () => { a = b = 0; }, () => Math.Min(1, a) * 0.6f + b * 0.4f, null, e => { if (e.Kind == Ev.Jump) b = 1; }, () => { if (me.Cmd.Run && me.Vel.Flat().Length() > 6) a += Match.Dt; });
            Add("操作", "避ける", "動きたい向きを押しながら回避しよう。転がっている一瞬は、攻撃が当たらない。", "C　回避", () => n = 0, () => n / 2f, null, e => { if (e.Kind == Ev.Dodge) n++; });
            Add("目標", "守るもの", "城の奥にある大きな塔が「拠点サーバー」。自分のものを壊されたら負け、敵のものを壊せば勝ち。そばまで行って見ておこう。", null, () => { }, () => 1 - (Match.Reach(home.Core, me.Pos) - 4) / 12, () => home.Core.Pos + new Vector3(0, 9, 0)); Steps[^1].MarkName = "自分の拠点サーバー";
            Add("進め方", "荷物を受け取る", "白い箱を運ぶ「パケット君」から、資金・素材・武器がもらえる。試合中は、道の上をいつも歩いている。", "E を押し続ける　受け取る", () => { m.Money(home, 200); Bring(null); }, () => n, Pack, e => { if (e.Kind == Ev.Open) n = 1; });
            Add("進め方", "罠を見抜く", "名前が一文字だけおかしいパケット君は罠。受け取る前に調べると、安全に取り除ける。", "F を押し続ける　調べる", () => Bring("phishing"), () => n, Pack, e => { if (e.Kind == Ev.Known && e.Value > 0) n = 1; if (e.Kind == Ev.Open) Bring("phishing"); });
            Add("進め方", "チェストに預ける", "倒されると、持ち物の一部を落とす。チェストに入れた物は失わないので、拾った素材はこまめに預けよう。", "E　チェストを開く　　クリック　預ける", () => { if (me.Bag.Count(Items.Shard) < 8) me.Bag.Add(Items.Shard, 8); a = home.Chest.Slots.Sum(s => s.Count); }, () => home.Chest.Slots.Sum(s => s.Count) > a ? 1 : 0, () => home.ChestPos + new Vector3(0, 2, 0)); Steps[^1].MarkName = "チェスト";
            Add("進め方", "武器を作る", "資金と素材で装備を作る。敵の感染・妨害・設備破壊など、武器ごとに得意なことが違う。好きなものを1つ作ろう。", "E　武器製作台を開く　　「作る」をクリック", () => { m.Money(home, 500); Stock(Items.Shard, 30); Stock(Items.Crystal, 4); n = 0; }, () => n, () => home.BenchPos + new Vector3(0, 2, 0), e => { if (e.Kind == Ev.Built && !(e.Ref is Structure)) n = 1; }); Steps[^1].MarkName = "武器製作台";
            Add("進め方", "設備を置く", "城の六角形の台には、防衛タワーや修復装置を置ける。味方がいなくても城を守ってくれる。", "E　台を使う　　「設置」をクリック", () => { m.Money(home, 400); Stock(Items.Shard, 30); }, () => home.Slots.Count(s => s.Built != null) > 1 ? 1 : 0, () => home.Slots.Where(s => s.Built == null).OrderBy(s => Vec.Dist(s.Pos, me.Pos)).Select(s => (Vector3?)(s.Pos + new Vector3(0, 1.5f, 0))).FirstOrDefault()); Steps[^1].MarkName = "空いている台";
            Add("戦い方", "剣で斬る", "練習用の敵を出した。近づいて斬ろう。続けて振ると、連続攻撃になる。", "1　剣を持つ　　左クリック　攻撃", () => { n = 0; Foe(H(10, 0)); }, () => n / 3f, FoeAt, e => { if (e.Kind == Ev.Hit && e.Who == me && me.Active == 0) n++; }, () => Dummy(false));
            Add("戦い方", "銃で撃つ", "離れた敵には銃。右クリックで狙うと、ねらいが安定する。", "2　銃を持つ　　右クリック　狙う　　左クリック　撃つ　　R　装填", () => { n = 0; Foe(H(16, -6)); }, () => n / 5f, FoeAt, e => { if (e.Kind == Ev.Hit && e.Who == me && me.Active == 1) n++; }, () => Dummy(false));
            Add("戦い方", "攻撃を防ぐ", "敵が撃ってくる。剣を持って敵のほうを向き、防ごう。", "1　剣を持つ　　右クリックを押し続ける　防御", () => { n = 0; Foe(H(12, 0)); }, () => n / 3f, FoeAt, e => { if (e.Kind == Ev.Block && e.Who == me) n++; }, () => Dummy(true));
            Add("戦い方", "敵を倒す", "教わったことを使って、敵を倒そう。倒すと資金がもらえる。", "左クリック　攻撃　　C　回避　　3〜9　アイテム", () => { n = 0; Foe(H(12, 0)); a = 0; }, () => n > 0 ? 1 : 1 - foe.Hp / foe.MaxHp, FoeAt, e => { if (e.Kind == Ev.Kill && e.Other == foe) n = 1; }, () => { if (!foe.Alive) foe.Respawn = 99; });
            Read("戦い方", "倒されたら", "数秒で、自分の城に復活する。ふつうは素材の半分と持ち物の一部を落とし、敵に拾われる。\n中央の危険区域や、4連続で敵を倒した「賞金首」のときは、装備まで全部落とす。いま倒されたらどうなるかは、画面の左下にいつも出ている。");
            Add("進め方", "味方に命令する", "本番では、味方のCPUも一緒に戦う。命令を切りかえてみよう。「攻める」「守る」「占領する」などがある。", "T　命令を切りかえる　　M　地図を開く", () => { home.Order = Order.Free; }, () => home.Order != Order.Free ? 1 : 0, null);
            Add("進め方", "サーバーを占領する", "色のついた円に入って、しばらく立っていると占領できる。資源サーバーなら、資金と素材が増えつづける。自分のファイアウォールは、そのまま通り抜けられる。", null, () => { site.Owner = -1; site.Lock = 0; foreach (var g in site.Guards.ToList()) m.Fighters.Remove(g); site.Guards.Clear(); m.Rules.FastCapture = true; n = 0; }, () => site.Owner == home.Index ? 1 : 0.98f * site.Cap / site.Need, () =>
            {
                // 城の中にいるあいだは、通り抜けられる自分の門を指す
                var inside = Layout.InsideBase(home.Index, me.Pos, 1.5f); Now.MarkName = inside ? "ここから外へ" : "資源サーバー"; if (!inside) return site.Pos + new Vector3(0, 3, 0); var g = home.Gates.OrderBy(x => Vec.Dist(x.Pos, me.Pos) + Vec.Dist(x.Pos, site.Pos)).First().Pos; return g + (g - home.Base).Flat().Norm() * 4 + new Vector3(0, 2, 0);
            });
            Add("目標", "敵の城に入る", "敵の城の前まで来た。門の「ファイアウォール」は、敵を通さない。壊すか、ハッキングで止めて通ろう。", "左クリック　壊す　　E を押し続ける　ハッキング", () => { var g = enemy.Gates[0]; if (g.Alive) g.Hp = Math.Min(g.Hp, 260); Jump(Layout.InBase(enemy.Index, 31, 0), g.Pos); }, () => enemy.Gates.Any(g => !g.Alive || g.Off > 0) || Layout.InsideBase(enemy.Index, me.Pos, -3) ? 1 : 1 - enemy.Gates[0].Hp / 262, () => enemy.Gates[0].Pos + new Vector3(0, 4, 0)); Steps[^1].MarkName = "ファイアウォール";
            Add("目標", "拠点サーバーを壊す", "いよいよ最後。敵の拠点サーバーを壊せば勝ち！　本番では、敵や防衛タワーが守っている。", "左クリック　攻撃", () => { enemy.Core.Hp = Math.Min(enemy.Core.Hp, 500); }, () => m.Over ? 1 : 1 - Math.Max(0, enemy.Core.Hp) / 502, () => enemy.Core.Pos + new Vector3(0, 9, 0)); Steps[^1].MarkName = "敵の拠点サーバー";
            Go(0);
        }
        private void Add(string part, string title, string text, string keys, Action enter, Func<float> done, Func<Vector3?> mark, Action<GameEvent> on = null, Action each = null) => Steps.Add(new Step { Part = part, Title = title, Text = text, Keys = keys, Enter = enter, Done = done, Mark = mark, On = on, Each = each });
        private void Read(string part, string title, string text) => Steps.Add(new Step { Part = part, Title = title, Text = text, Keys = "Enter　次へ", Read = true, Enter = () => { }, Done = () => 0 });
        private void Stock(string id, int want) { var k = want - m.Stock(me, id); if (k > 0) home.Chest.Add(id, k); }
        private void Jump(Vector3 at, Vector3 look) { me.Pos = me.Prev = at; me.Vel = Vector3.Zero; me.Yaw = me.PrevYaw = (look - at).Flat().Yaw(); Moved = true; }
        /// <summary>場所を移したので、カメラの向きを合わせてほしい、という合図。</summary>
        public bool Moved;
        private static void Away(Fighter x) { x.Alive = false; x.Respawn = 99; }
        private Vector3? FoeAt() => foe.Alive ? foe.Pos + new Vector3(0, 2.7f, 0) : (Vector3?)null;
        private Vector3? Pack() => packet == null ? (Vector3?)null : packet.Pos + new Vector3(0, 2.6f, 0);
        private void Bring(string trap) { n = 0; if (packet != null && !packet.Opened) m.Packets.Remove(packet); var side = Vec.Dir(me.Yaw) * 5; var at = me.Pos.Flat() + side; if (!Free(at)) at = home.SpawnPos + Vec.Dir((home.SpawnPos - me.Pos).Flat().Yaw()) * 2; packet = m.PutPacket(at, trap); }
        private bool Free(Vector3 at) => Layout.InsideBase(home.Index, at, -4) && m.World.Sees(me.Chest, at + new Vector3(0, 1, 0), me.Team) && Vec.Dist(at, home.ChestPos) > 5 && Vec.Dist(at, home.BenchPos) > 5 && home.Slots.All(s => Vec.Dist(s.Pos, at) > 3.5f);
        private void Foe(Vector3 at) { foe.Alive = true; foe.Hp = foe.MaxHp; foe.Safe = 0; foe.Infect = foe.Glitch = foe.Load = 0; foe.Pos = foe.Prev = at; foe.Vel = Vector3.Zero; foe.Cmd.Clear(); foe.Cmd.Aim = me.Chest; last = at; a = 0; }
        /// <summary>倒れない練習相手。shoot なら1.2秒ごとに撃つ。</summary>
        private void Dummy(bool shoot)
        {
            if (!foe.Alive) Foe(last); foe.Hp = foe.MaxHp; foe.Infect = 0; foe.Cmd.Clear(); foe.Cmd.Aim = me.Chest; if (Vec.Dist(foe.Pos, last) > 2) { foe.Pos = foe.Prev = last; } if (!shoot) return;
            foe.Ammo = foe.Gun.Def.Mag; if (foe.Active != 1) foe.Cmd.Weapon = 1; if ((a += Match.Dt) > 1.2f) { a = 0; foe.Cmd.Attack = true; }
        }

        private void Go(int i) { At = i; Progress = 0; if (Finished) return; if (i > 0 && Steps[i - 1].Each != null && foe.Alive && Now.Each == null) Away(foe); n = 0; Now.Enter(); Next?.Invoke(); }
        public void Before() { if (Finished) return; if (me.Alive) { me.Hp = me.MaxHp; me.Safe = 0; } Now.Each?.Invoke(); foreach (var x in enemy.Members) if (!x.Alive) x.Respawn = 99; }
        public void After() { if (Finished) return; var s = Now; foreach (var e in m.Events.ToList()) if (e.Who == me || e.Other == foe) s.On?.Invoke(e); Progress = Vec.Clamp(s.Done(), 0, 1); if (Progress >= 0.999f) Go(At + 1); }
        /// <summary>読むだけの課題を次へ進める。</summary>
        public void Ok() { if (Now != null && Now.Read) Go(At + 1); }
        public void Skip() { if (Finished) return; if (At == Steps.Count - 1) m.Wreck(enemy.Core, 99999, me); Go(At + 1); }
    }

    public sealed partial class Match
    {
        internal void Money(Team t, float atLeast) => t.Money = Math.Max(t.Money, atLeast);
        /// <summary>その場に立っているパケット君を置く。trap があれば、名前のおかしい罠になる。</summary>
        public Packet PutPacket(Vector3 at, string trap = null)
        {
            var near = Enumerable.Range(0, Map.Nodes.Count).OrderBy(i => Vec.Dist(Map.Nodes[i], at)).First(); var p = new Packet { Id = ids++, Kind = PacketKind.Normal, Route = new List<int> { near, near == 0 ? 1 : 0 }, Dest = -1, Pos = at, Prev = at, Speed = 0.02f, Age = 1 };
            Load(p); p.Trap = trap; p.TrapTeam = -1; if (p.Money < 40) p.Money = 40; Packets.Add(p); return p;
        }
    }
}
