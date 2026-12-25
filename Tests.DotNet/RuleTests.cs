using System; using System.Linq; using System.Numerics; using System.Threading.Tasks; using DigitalWorld.Core; using NUnit.Framework;
public class RuleTests
{
    /// <summary>CPU のいない静かな試合。人間役は f（チーム0）と e（チーム1）。</summary>
    private static Match Quiet(out Fighter f, out Fighter e, int teams = 2)
    {
        var m = new Match(new MatchSettings { Teams = teams, Size = 1, Human = false }); foreach (var x in m.Fighters) x.Brain = null; m.Fighters.RemoveAll(x => x.Guard); foreach (var s in m.Sites) s.Guards.Clear();
        f = m.Teams[0].Members[0]; e = m.Teams[1].Members[0]; f.Safe = e.Safe = 0; return m;
    }
    private static void Put(Fighter f, Vector3 p) { f.Pos = f.Prev = p; f.Vel = Vector3.Zero; }
    private static void Run(Match m, float sec) { for (var i = 0; i < sec * 60; i++) m.Tick(); }
    private static void Slay(Match m, Fighter f, Fighter by) { f.Safe = 0; m.Harm(f, 9999, by, null); }
    private static readonly Vector3 Field = new Vector3(-48, 0, -40);

    [Test] public void 通常死亡は一部だけ落とし装備は残る()
    {
        var m = Quiet(out var f, out var e); f.Bag.Slots.Clear(); f.Bag.Add(Items.Shard, 20); f.Gun = new Stack("ddos"); Put(f, Field); Slay(m, f, e);
        Assert.That(f.Bag.Count(Items.Shard), Is.EqualTo(10)); Assert.That(m.Boxes.Single().Items.Single().Count, Is.EqualTo(10)); Assert.That(f.Gun.Id, Is.EqualTo("ddos"));
    }
    [Test] public void データ破損は全部落とす()
    {
        var m = Quiet(out var f, out var e); f.Gun = new Stack("ddos"); f.Corrupt = 9; Put(f, Field); Assert.That(m.Rule(f, out _), Is.EqualTo(DropRule.All)); Slay(m, f, e);
        Assert.That(f.Bag.Slots, Is.Empty); Assert.That(f.Gun.Id, Is.EqualTo("pistol")); Assert.That(m.Boxes.Single().Items.Any(s => s.Id == "ddos"));
    }
    [Test] public void 中央は危険区域で賞金首も全部落とす() { var m = Quiet(out var f, out _); Put(f, new Vector3(12, 0, 0)); Assert.That(m.Rule(f, out _), Is.EqualTo(DropRule.All)); Put(f, Field); f.Streak = 4; Assert.That(m.Rule(f, out _), Is.EqualTo(DropRule.All)); }
    [Test] public void バックアップは全保持で一度きり() { var m = Quiet(out var f, out var e); f.Bag.Add("backup"); Assert.That(m.Use(f, "backup")); f.Corrupt = 9; var n = f.Bag.Slots.Count; Put(f, Field); Slay(m, f, e); Assert.That(f.Bag.Slots.Count, Is.EqualTo(n)); Assert.That(m.Boxes, Is.Empty); Assert.That(f.Backup, Is.False); }
    [Test] public void 数秒後に拠点で復活する() { var m = Quiet(out var f, out var e); Put(f, Field); Slay(m, f, e); Run(m, 4.5f); Assert.That(f.Alive, Is.False); Run(m, 1); Assert.That(f.Alive); Assert.That(Layout.InsideBase(0, f.Pos)); }
    [Test] public void チェストの中身は死んでも残り味方と共有できる() { var m = Quiet(out var f, out var e); f.Bag.Add(Items.Crystal, 3); var t = m.Teams[0]; f.Bag.MoveTo(t.Chest, f.Bag.Slots.First(s => s.Id == Items.Crystal)); Slay(m, f, e); Assert.That(t.Chest.Count(Items.Crystal), Is.EqualTo(3)); Assert.That(m.Stock(f, Items.Crystal), Is.EqualTo(3)); }
    [Test] public void 製作は資金と素材を使う() { var m = Quiet(out var f, out _); var t = m.Teams[0]; t.Money = 500; Assert.That(m.Craft(f, "ddos"), Is.Not.Null); t.Chest.Add(Items.Shard, 5); f.Bag.Add(Items.Shard, 3); Assert.That(m.Craft(f, "ddos"), Is.Null); Assert.That(t.Money, Is.EqualTo(360)); Assert.That(m.Stock(f, Items.Shard), Is.Zero); }

    [Test] public void ファイアウォールは味方だけ通し暗号弾は素通りする()
    {
        var m = Quiet(out var f, out var e); var g = m.Teams[0].Gates[0]; Vector3 a = g.Pos + new Vector3(4, 1, 0), b = g.Pos + new Vector3(-4, 1, 0);
        m.World.Ray(a, b, 0, out var own); m.World.Ray(a, b, 1, out var foe); m.World.Ray(a, b, 1, out var cipher, true); Assert.That(own, Is.EqualTo(1)); Assert.That(foe, Is.LessThan(1)); Assert.That(cipher, Is.EqualTo(1));
        Put(e, g.Pos + new Vector3(4, 0, 0)); for (var i = 0; i < 180; i++) { e.Cmd.Move = new Vector3(-1, 0, 0); m.Tick(); } Assert.That(e.Pos.X, Is.GreaterThan(g.Pos.X));
        g.Off = 5; e.Hp = 100; for (var i = 0; i < 120; i++) { e.Cmd.Move = new Vector3(-1, 0, 0); m.Tick(); } Assert.That(e.Pos.X, Is.LessThan(g.Pos.X));
    }
    [Test] public void 防御と回避が効く()
    {
        var m = Quiet(out var f, out var e); Put(f, Field); Put(e, Field + new Vector3(0, 0, 2)); f.Active = 0; f.Yaw = 0; f.Guarding = true; m.Harm(f, 40, e, Items.Get("sword")); Assert.That(f.Hp, Is.EqualTo(90).Within(0.1)); f.Guarding = false; f.DodgeT = 0.3f; m.Harm(f, 40, e, Items.Get("sword")); Assert.That(f.Hp, Is.EqualTo(90).Within(0.1));
    }
    [Test] public void 武器の属性ごとに効果が違う()
    {
        var m = Quiet(out var f, out var e); Fighter Hit(string id) { e.Hp = 100; e.Infect = e.Glitch = e.Load = 0; m.Harm(e, 5, f, Items.Get(id)); return e; }
        Assert.That(Hit("virus").Infect, Is.GreaterThan(0)); Assert.That(Hit("glitch").Glitch, Is.GreaterThan(0)); Assert.That(Hit("ddos").Slow, Is.LessThan(1)); Assert.That(Hit("track").Seen[0], Is.GreaterThan(0)); e.Armor = new Stack("armor"); m.Harm(e, 5, f, Items.Get("breaker")); Assert.That(e.NoArmor, Is.GreaterThan(0));
        e.Armor = new Stack("vaccine"); e.NoArmor = 0; Assert.That(Hit("virus").Infect, Is.Zero); e.Armor = null; f.Jam = 5; Assert.That(Hit("glitch").Glitch, Is.Zero, "妨害中は特殊効果が出ない");
    }
    [Test] public void フィッシングは資金を奪い調べれば防げる()
    {
        var m = Quiet(out var f, out var e); m.Packets.Clear(); Packet New() { var p = new Packet { Id = 5, Pos = Field, Age = 1, Route = m.Map.Route(9, 0), Trap = "phishing", TrapTeam = 0, Money = 10 }; m.Packets.Add(p); return p; }
        Put(e, Field); m.Teams[1].Money = 200; var before = m.Teams[0].Money; New(); e.Cmd.Aim = Field; e.Cmd.Interact = true; Run(m, 0.5f); Assert.That(m.Teams[1].Money, Is.LessThan(160)); Assert.That(m.Teams[0].Money, Is.GreaterThan(before + 60));
        m.Packets.Clear(); e.Cmd.Interact = false; Run(m, 0.1f); Put(e, Field); var p2 = New(); Assert.That(p2.Label, Is.Not.EqualTo("パケット君")); e.Cmd.Inspect = true; Run(m, 1.6f); Assert.That(p2.Trap, Is.Null); Assert.That(p2.Label, Is.EqualTo("パケット君")); Assert.That(p2.Opened, Is.False);
    }
    [Test] public void ルーターのハッキングで配送先が変わる()
    {
        var m = Quiet(out _, out _); m.Packets.Clear(); m.Map.Routers[0].Team = 1; m.Map.Routers[0].Time = 99; var p = new Packet { Id = 1, Pos = m.Map.Nodes[0], Age = 1, Speed = 9, Route = m.Map.Route(0, 5), Dest = 5 }; m.Packets.Add(p); Run(m, 6); Assert.That((p.Dest - 13) / 2, Is.EqualTo(1));
    }
    [Test] public void 通信サーバーは順番どおりでないとやり直し()
    {
        var m = Quiet(out var f, out _); var s = m.Sites.First(x => x.Kind == SiteKind.Comm); m.Packets.Clear();
        void Do(int n) { m.Packets.Clear(); f.Cmd.Interact = false; Run(m, 0.05f); var p = s.Relays[n - 1].Pos; Put(f, p + new Vector3(1.6f, 0, 0)); f.Cmd.Aim = p; f.Cmd.Interact = true; for (var i = 0; i < 95; i++) { m.Packets.Clear(); m.Tick(); } }
        Do(1); Do(3); Assert.That(s.Relays.All(r => r.Team == -1)); Do(1); Do(2); Do(3); Assert.That(s.Owner, Is.Zero);
    }
    [Test] public void 中央は二か所占領してから()
    {
        var m = Quiet(out var f, out _); var s = m.Sites[0]; Put(f, new Vector3(10, 0, 0)); Run(m, 17); Assert.That(s.Owner, Is.EqualTo(-1)); m.SetOwner(m.Sites[5], 0); m.SetOwner(m.Sites[6], 0); foreach (var g in m.Fighters.Where(x => x.Guard)) g.Hp = 0; Run(m, 17); Assert.That(s.Owner, Is.Zero);
    }
    [Test] public void 占領直後は取り返せないが後で奪える()
    {
        var m = Quiet(out _, out var e); var s = m.Sites.First(x => x.Kind == SiteKind.Resource && Vec.Dist(x.Pos, m.Teams[1].Base) > 90); m.SetOwner(s, 0); Put(e, s.Pos); Run(m, 12); Assert.That(s.Owner, Is.Zero); Run(m, 25); Assert.That(s.Owner, Is.EqualTo(1));
    }
    [Test] public void ファイアウォールは強化できる() { var m = Quiet(out var f, out _); var g = m.Teams[0].Gates[0]; Put(f, g.Pos + new Vector3(-2.2f, 0, 0)); f.Cmd.Aim = g.Pos; Assert.That(m.Find(f)?.Kind, Is.EqualTo(TargetKind.Slot)); m.Teams[0].Money = 999; m.Teams[0].Chest.Add(Items.Shard, 50); m.Teams[0].Chest.Add(Items.Crystal, 5); var hp = g.MaxHp; Assert.That(m.Improve(f, g), Is.Null); Assert.That(g.MaxHp, Is.GreaterThan(hp)); }
    [Test] public void タワーは乗っ取れる() { var m = Quiet(out var f, out var e); var t = m.Teams[0].Slots[0].Built; m.Teams[0].Members[0].Pos = Field; Put(e, t.Pos + new Vector3(2, 0, 0)); e.Cmd.Aim = t.Pos; e.Cmd.Interact = true; for (var i = 0; i < 250; i++) { e.Safe = 1; m.Tick(); } Assert.That(t.Side, Is.EqualTo(1)); Run(m, 16); Assert.That(t.Side, Is.Zero); }
    [Test] public void 拠点サーバーの破壊で決着する() { var m = Quiet(out var f, out _); m.Wreck(m.Teams[1].Core, 99999, f); m.Tick(); Assert.That(m.Over); Assert.That(m.Winner, Is.Zero); }
    [Test] public void 三チームでは最後の一つになるまで続く() { var m = Quiet(out var f, out _, 3); m.Wreck(m.Teams[1].Core, 99999, f); m.Tick(); Assert.That(m.Over, Is.False); Assert.That(m.Teams[1].Alive, Is.False); m.Wreck(m.Teams[2].Core, 99999, f); m.Tick(); Assert.That(m.Winner, Is.Zero); }
    [Test] public void 同時破壊は引き分け() { var m = Quiet(out var f, out var e); m.Wreck(m.Teams[1].Core, 99999, f); m.Wreck(m.Teams[0].Core, 99999, e); m.Tick(); Assert.That(m.Over); Assert.That(m.Winner, Is.EqualTo(-1)); }
    [Test] public void 経路はどの拠点からもつながる() { var l = new Layout(3); for (var a = 0; a < l.Nodes.Count; a++) for (var b = 0; b < l.Nodes.Count; b++) if (a != b) Assert.That(l.Route(a, b).Count, Is.GreaterThan(1)); }
    [Test] public void 歩いてすべての場所へ行ける([Range(1, 6)] int seed)
    {
        var m = new Match(new MatchSettings { Teams = 4, Size = 1, Seed = seed, Human = false }); foreach (var t in m.Teams) { foreach (var s in m.Sites) Assert.That(m.Nav.Find(t.SpawnPos, s.Pos + s.Face * 8), Is.Not.Empty, s.Name); foreach (var s in m.Map.Spawns) Assert.That(m.Nav.Find(t.SpawnPos, s.Pos), Is.Not.Empty); foreach (var s in t.Slots) Assert.That(m.Nav.Find(t.SpawnPos, s.Pos), Is.Not.Empty); }
    }
    /// <summary>多くの試合の統計：決着のつき方と、席による偏り。</summary>
    [TestCase(2, 30)] [TestCase(3, 45)] [TestCase(4, 16)] public void Balance(int teams, int games)
    {
        var win = new int[5]; int ko = 0; float time = 0; var gate = new object();
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { var m = new Match(new MatchSettings { Teams = teams, Seed = 100 + i, Human = false }); while (!m.Over) { m.Tick(); m.Events.Clear(); } lock (gate) { win[m.Winner + 1]++; if (m.Time < m.Limit) ko++; time += m.Time / 60; } });
        TestContext.Out.WriteLine($"勝者統計 {teams}チーム {games}試合：破壊で決着{ko} 平均{time / games:0.0}分 引分{win[0]} 勝数 {string.Join("/", win.Skip(1).Take(teams))}");
        Assert.That(ko, Is.GreaterThan(games / 3)); Assert.That(win.Skip(1).Take(teams).Max(), Is.LessThan(games * (teams == 2 ? 0.75f : 0.65f)));
    }
}
