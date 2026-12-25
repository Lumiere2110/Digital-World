using System; using System.Collections.Generic; using System.Linq; using System.Numerics; using DigitalWorld.Core; using NUnit.Framework;
/// <summary>ホストと参加者を遅れつきの通信でつなぎ、同じ試合に見えるかを確かめる。</summary>
public class NetTests
{
    private sealed class Peer { public Match M; public NetSync N; public Queue<(int at, int from, byte[] d)> In = new Queue<(int, int, byte[])>(); public int Id; public List<GameEvent> Got = new List<GameEvent>(); }
    private sealed class Room
    {
        public List<Peer> P = new List<Peer>(); public int Host = 1, T, Lag = 5; public long Bytes, Up; public Random R = new Random(4); public Action<Peer> Play = _ => { };
        public Peer H => P.First(p => p.Id == Host);
        public Room(int humans, int teams, int size, float minutes = 10)
        {
            for (var i = 1; i <= humans; i++) { var set = new MatchSettings { Teams = teams, Size = size, Seed = 11, Minutes = minutes, You = i, Players = Enumerable.Range(0, humans).Select(k => new NetPlayer { Id = k + 1, Team = k % teams, Seat = k / teams, Name = NetName.Of(k * 777) }).ToList() }; var m = new Match(set) { Remote = i != Host }; P.Add(new Peer { Id = i, M = m, N = new NetSync(m) }); }
            Send(H, true);
        }
        private int Late => T + Lag + R.Next(4);
        private void Send(Peer h, bool full) { h.N.Collect(h.M.Events); h.M.Events.Clear(); var d = h.N.Write(full); Bytes += d.Length; foreach (var p in P) if (p != h) p.In.Enqueue((Late, h.Id, d)); }
        public void Step()
        {
            T++;
            foreach (var p in P.ToList())
            {
                while (p.In.Count > 0 && p.In.Peek().at <= T) { var (_, from, d) = p.In.Dequeue(); if (p.Id == Host) p.N.Receive(from, d); else if (d[0] == NetSync.Snapshot && from == Host) p.N.Read(d); }
                Play(p);
                if (p.Id == Host) { p.M.Idle(); p.M.Tick(); if (T % NetSync.Every == 0) Send(p, false); }
                else { if (T % 4 == 0 || p.M.Player.Cmd.Jump || p.M.Player.Cmd.Dodge) { var d = NetSync.WriteInput(p.M.NetTick + 1, p.M.Player.Cmd); Up += d.Length; H.In.Enqueue((Late, p.Id, d)); } p.M.Follow(); p.Got.AddRange(p.M.Events); p.M.Events.Clear(); }
            }
        }
        public void Run(float sec) { for (var i = 0; i < sec * 60; i++) Step(); }
        public void Act(Peer p, Do w, int n = 0, string id = null) => H.In.Enqueue((T + Lag, p.Id, NetSync.WriteAction(w, n, id)));
        public void Quit(int id) { P.RemoveAll(p => p.Id == id); if (Host == id) { Host = P[0].Id; H.In.Clear(); H.M.TakeOver(); H.M.Leave(id); Send(H, true); } else H.M.Leave(id); }
    }
    private static void Same(Match a, Match b, float slack = 1.5f)
    {
        Assert.That(b.Fighters.Select(f => f.Id).OrderBy(i => i), Is.EqualTo(a.Fighters.Select(f => f.Id).OrderBy(i => i)), "人の顔ぶれ"); Assert.That(b.Structures.Select(f => f.Id).OrderBy(i => i), Is.EqualTo(a.Structures.Select(f => f.Id).OrderBy(i => i)), "設備の顔ぶれ");
        foreach (var f in a.Fighters) { var g = b.Fighters.Find(x => x.Id == f.Id); Assert.That(g.Alive, Is.EqualTo(f.Alive), f.Name); Assert.That(g.Bag.Slots.Select(s => s.Label), Is.EqualTo(f.Bag.Slots.Select(s => s.Label)), f.Name); Assert.That(g.Gun.Label, Is.EqualTo(f.Gun.Label)); if (f.Alive) Assert.That((g.Pos - f.Pos).Length(), Is.LessThan(slack), f.Name + " の位置 " + g.Pos + f.Pos); Assert.That(g.Hp, Is.EqualTo(f.Hp).Within(3)); }
        for (var i = 0; i < a.Teams.Count; i++) { Assert.That(b.Teams[i].Money, Is.EqualTo(a.Teams[i].Money).Within(3)); Assert.That(b.Teams[i].Core.Hp, Is.EqualTo(a.Teams[i].Core.Hp).Within(1)); Assert.That(b.Teams[i].Chest.Slots.Select(s => s.Label), Is.EqualTo(a.Teams[i].Chest.Slots.Select(s => s.Label))); Assert.That(b.Teams[i].Slots.Select(s => s.Built?.Id), Is.EqualTo(a.Teams[i].Slots.Select(s => s.Built?.Id))); }
        Assert.That(b.Sites.Select(s => s.Owner), Is.EqualTo(a.Sites.Select(s => s.Owner))); Assert.That(b.Boxes.Select(s => s.Id), Is.EquivalentTo(a.Boxes.Select(s => s.Id)));
    }
    /// <summary>試合を止めて、通信に残った分を届かせてから比べる。</summary>
    private static void Settle(Room r) { r.Play = p => p.M.Player.Cmd.Clear(); foreach (var f in r.H.M.Fighters) { f.Brain = null; f.Cmd.Clear(); f.Infect = 0; } r.H.M.Rules.Calm = true; r.Run(3); r.H.N.Collect(r.H.M.Events); r.H.M.Events.Clear(); var last = r.H.N.Write(false); foreach (var p in r.P) if (p != r.H) { while (p.In.Count > 0) p.N.Read(p.In.Dequeue().d); p.N.Read(last); } }

    [TestCase(2, 2, 5)] [TestCase(4, 4, 5)] [TestCase(3, 3, 1)] public void 何分遊んでも参加者の画面がホストと同じになる(int humans, int teams, int size)
    {
        var r = new Room(humans, teams, size); var rnd = new Random(1);
        r.Play = p => { var f = p.M.Player; var c = f.Cmd; if (r.T % 40 == p.Id) { var a = (float)rnd.NextDouble() * 6.28f; c.Move = Vec.Dir(a); c.Aim = f.Pos + Vec.Dir(a) * 20 + new Vector3(0, 1, 0); c.Run = rnd.Next(2) == 0; c.Attack = rnd.Next(3) == 0; c.Jump = rnd.Next(4) == 0; c.Dodge = rnd.Next(5) == 0; c.Interact = rnd.Next(3) == 0; } };
        r.Run(180); TestContext.WriteLine("勝者統計ではない：通信量 ホスト→1人 " + (r.Bytes / 180f / 1024).ToString("0.0") + "KB/秒、参加者→ホスト " + (r.Up / 180f / 1024 / Math.Max(1, humans - 1)).ToString("0.00") + "KB/秒"); Assert.That(r.Bytes / 180f, Is.LessThan(40000)); Settle(r); foreach (var p in r.P.Skip(1)) Same(r.H.M, p.M);
    }
    [Test] public void 自分の移動は遅れずに動きずれも小さい()
    {
        var r = new Room(2, 2, 1) { Lag = 8 }; var c = r.P[1]; r.Run(4); var from = c.M.Player.Pos; float worst = 0, jump = 0; var last = from; r.H.M.Rules.God = true;
        r.Play = p => { if (p == c) { var t = r.T / 50 % 4; p.M.Player.Cmd.Move = Vec.Dir(t * 1.5708f); p.M.Player.Cmd.Run = true; if (r.T % 130 == 0) p.M.Player.Cmd.Dodge = true; } }; r.Step(); r.Run(0.1f); Assert.That((c.M.Player.Pos - from).Length(), Is.GreaterThan(0.1f), "押したらすぐ動く");
        for (var i = 0; i < 900; i++) { last = c.M.Player.Pos; r.Step(); var d = (c.M.Player.Pos - last).Length(); if (d > 0.9f) TestContext.WriteLine("勝者統計ではない：" + i + " " + last + " → " + c.M.Player.Pos + " 生存 " + r.H.M.Fighters.Find(f => f.Owner == 2).Alive); jump = Math.Max(jump, d); }
        r.Play = p => p.M.Player.Cmd.Clear(); r.Run(2); worst = (c.M.Player.Pos - r.H.M.Fighters.Find(f => f.Owner == 2).Pos).Length(); TestContext.WriteLine("最後のずれ " + worst + " 1歩の最大 " + jump); Assert.That(worst, Is.LessThan(0.15f)); Assert.That(jump, Is.LessThan(0.9f), "急に飛ばない");
    }
    [Test] public void 参加者も撃って倒せて製作や設置ができる()
    {
        var r = new Room(2, 2, 1); var c = r.P[1]; var hm = r.H.M; var g = hm.Fighters.Find(f => f.Owner == 2); hm.Rules.Calm = true; var t = hm.Teams[g.Team]; t.Money = 900; t.Chest.Add(Items.Shard, 60); t.Chest.Add(Items.Crystal, 5); r.Run(1);
        void Move(Vector3 at) { g.Pos = g.Prev = at; g.Vel = Vector3.Zero; r.Run(1); Assert.That((c.M.Player.Pos - at).Length(), Is.LessThan(1.6f)); }
        Move(t.BenchPos + new Vector3(0, 0, 2.2f)); r.Act(c, Do.Craft, 0, "ddos"); r.Run(1); Assert.That(c.M.Player.Gun.Id, Is.EqualTo("ddos"), "作って装備"); Assert.That(c.Got.Any(e => e.Kind == Ev.Built && e.Who == c.M.Player)); r.Act(c, Do.Upgrade, 1); r.Run(1); Assert.That(c.M.Player.Gun.Plus, Is.EqualTo(1));
        r.Act(c, Do.Build, 1 + 16 * (int)StructKind.Watch); r.Run(1); Assert.That(c.Got.Any(e => e.Kind == Ev.Deny && e.Text == "離れすぎている"), "遠くからは設置できない"); Move(t.Slots[1].Pos + new Vector3(1.5f, 0, 1.5f)); r.Act(c, Do.Build, 1 + 16 * (int)StructKind.Watch); r.Run(1); Assert.That(c.M.Teams[g.Team].Slots[1].Built?.Kind, Is.EqualTo(StructKind.Watch));
        var foe = hm.Fighters.Find(f => f.Owner == 1); var spot = new Vector3(48, 0, -40); Move(spot); foe.Pos = foe.Prev = spot + new Vector3(7, 0, 0); foe.Safe = 0; var kills = 0; r.Play = p => { if (p == c) { p.M.Player.Cmd.Attack = true; p.M.Player.Cmd.Weapon = p.M.Player.Active == 1 ? -1 : 1; p.M.Player.Cmd.Aim = p.M.Fighters.Find(f => f.Owner == 1).Chest; } }; r.Run(6); kills = c.M.Player.Kills; Assert.That(kills, Is.GreaterThan(0), "撃って倒す"); Assert.That(c.Got.Any(e => e.Kind == Ev.Kill && e.Who == c.M.Player));
    }
    [Test] public void ホストが抜けてもほかの人が続きを進められる()
    {
        var r = new Room(3, 2, 3, 3); r.Run(40); var before = r.H.M; var time = before.Time; var money = r.P[1].M.Teams[0].Money; r.Quit(1); r.Run(20); Assert.That(r.Host, Is.EqualTo(2)); var h = r.H.M; Assert.That(h.Time, Is.EqualTo(time + 20).Within(1)); Assert.That(h.Teams[0].Money, Is.GreaterThan(money * 0.2f)); Assert.That(h.Fighters.Count(f => f.Human), Is.EqualTo(2)); Assert.That(h.Fighters.Where(f => !f.Human && f.Alive).All(f => f.Brain != null)); Assert.That(h.Fighters.Any(f => !f.Human && !f.Guard && f.Alive && f.Vel.Length() > 1), "CPU が動いている");
        r.Quit(2); r.Run(140); Assert.That(r.H.M.Over, "最後の1人でも決着する");
    }
    [Test] public void 参加者が抜けるとCPUが引き継ぐ() { var r = new Room(3, 3, 2); r.Run(5); r.Quit(3); r.Run(10); foreach (var p in r.P) { Assert.That(p.M.Fighters.Any(f => f.Owner == 3), Is.False); Assert.That(p.M.Fighters.Count(f => f.Human), Is.EqualTo(2)); } Assert.That(r.H.M.Fighters.Count(f => !f.Guard), Is.EqualTo(6)); }
    [Test] public void 決着が全員に届く() { var r = new Room(2, 2, 2); r.Run(3); r.H.M.Wreck(r.H.M.Teams[1].Core, 99999, r.H.M.Player); r.Run(2); Assert.That(r.P[1].M.Over); Assert.That(r.P[1].M.Winner, Is.Zero); Assert.That(r.P[1].Got.Any(e => e.Kind == Ev.Out)); }
    [Test] public void 壊れたデータを送られても止まらない() { var r = new Room(2, 2, 1); var rnd = new Random(2); for (var i = 0; i < 3000; i++) { var d = new byte[rnd.Next(0, 40)]; rnd.NextBytes(d); if (d.Length > 0) d[0] = (byte)(2 + rnd.Next(2)); r.H.N.Receive(2, d); if (i % 10 == 0) r.H.M.Tick(); } Assert.That(r.H.M.Fighters.All(f => !float.IsNaN(f.Pos.X))); }

    [Test] public void 練習のルール変更が効く()
    {
        var m = new Match(new MatchSettings { Teams = 2, Size = 2, Seed = 5 }); var f = m.Player; m.Rules.Still = true; m.Rules.Calm = true; for (var i = 0; i < 60; i++) m.Tick(); var at = m.Fighters.Where(x => x.Brain != null).ToDictionary(x => x, x => x.Pos); for (var i = 0; i < 300; i++) m.Tick(); Assert.That(at.All(x => (x.Key.Pos - x.Value).Length() < 0.05f), "CPU が動かない"); m.Rules.Still = false; for (var i = 0; i < 300; i++) m.Tick(); Assert.That(at.Any(x => (x.Key.Pos - x.Value).Length() > 3), "また動きだす");
        var e = m.Teams[1].Members[0]; f.Safe = 0; m.Rules.God = true; m.Harm(f, 50, e, null); Assert.That(f.Hp, Is.EqualTo(100)); m.Rules.God = false; m.Rules.Drop = (int)DropRule.Keep; Assert.That(m.Rule(f, out _), Is.EqualTo(DropRule.Keep)); m.Rules.Free = true; m.Teams[0].Money = 0; Assert.That(m.Craft(f, "cipher"), Is.Null); m.Rules.CoreSafe = true; m.Wreck(m.Teams[1].Core, 99999, f); Assert.That(m.Teams[1].Core.Alive); m.Rules.NoLimit = true; m.Time = m.Limit + 5; m.Tick(); Assert.That(m.Over, Is.False); m.Rules.NoLimit = false; m.Tick(); Assert.That(m.Over);
    }
}
