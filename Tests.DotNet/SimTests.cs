using System; using System.Linq; using System.Diagnostics; using DigitalWorld.Core; using NUnit.Framework;
[assembly: Parallelizable(ParallelScope.All)] [assembly: LevelOfParallelism(6)]
public class SimTests
{
    /// <summary>CPU だけの試合を通しで回し、壊れないことと、決着の様子を確かめる。</summary>
    [Test] public void FullMatch([Values(2, 3, 4)] int teams, [Values(1, 2, 3, 4)] int seed) => Run(teams, 5, seed);
    [TestCase(2, 1, 1)] [TestCase(4, 1, 2)] [TestCase(2, 3, 3)] public void SmallMatch(int teams, int size, int seed) => Run(teams, size, seed);

    private static void Run(int teams, int size, int seed)
    {
        var sw = Stopwatch.StartNew(); var m = new Match(new MatchSettings { Teams = teams, Size = size, Seed = seed, Human = false });
        var n = new int[64]; float inside = 0;
        while (!m.Over)
        {
            if (sw.ElapsedMilliseconds > 40000) Assert.Fail("遅すぎる：" + m.Time);
            m.Tick(); foreach (var e in m.Events) n[(int)e.Kind]++; m.Events.Clear();
            foreach (var f in m.Fighters)
            {
                if (!float.IsFinite(f.Pos.X) || !float.IsFinite(f.Hp) || Math.Abs(f.Pos.X) > 126 || Math.Abs(f.Pos.Z) > 126 || f.Pos.Y < -0.1f) Assert.Fail(f.Name + " " + f.Pos);
                if (f.Alive && !f.Guard) foreach (var t in m.Teams) if (t.Index != f.Team && t.Alive && Layout.InsideBase(t.Index, f.Pos)) inside += Match.Dt;
            }
        }
        int N(Ev e) => n[(int)e];
        TestContext.Out.WriteLine($"{teams}x{size}#{seed} 勝者 {m.Winner} {m.Time / 60:0.0}分 {m.Reason.Substring(0, 5)} 占領{N(Ev.Capture)} 受取{N(Ev.Open)} 罠{N(Ev.Trap)} 見抜{N(Ev.Known)} 破壊{N(Ev.Broken)} 侵入{inside:0}秒 {sw.ElapsedMilliseconds}ms | "
            + string.Join(" / ", m.Teams.Select(t => $"{t.Name} core{100 * t.Core.Hp / t.Core.MaxHp:0}% 撃{t.Kills} 資{t.Money:0} 設{t.Slots.Count(s => s.Built != null)} 銃{t.Members.Count(f => f.Gun.Id != "pistol")} 防{t.Members.Count(f => f.Armor != null)}")));
        Assert.That(N(Ev.Capture), Is.GreaterThan(3));
    }
}
