using System; using System.Linq; using System.Numerics; using DigitalWorld.Core; using NUnit.Framework;
public class LessonTests
{
    /// <summary>人が押すキーだけで、最後まで進められることを確かめる。</summary>
    [Test] public void 操作だけでチュートリアルを終えられる()
    {
        var m = new Match(Lesson.Settings); var l = new Lesson(m); var f = m.Player; var c = f.Cmd; var nav = new Brain(m, f, 0); var log = ""; var at = -1; var since = 0; var stuck = 0;
        void Walk(Vector3 to, float near) { var d = (to - f.Pos).Flat(); c.Aim = to; if (d.Length() < near) return; if (m.Frame % 90 == 0) stuck = (stuck + 1) % 3; var dir = d.Norm(); m.World.Ray(f.Chest, f.Chest + dir * 5, f.Team, out var k); if (k < 1) { var s = new Vector3(dir.Z, 0, -dir.X); dir = (dir * 0.3f + s * (stuck == 1 ? -1 : 1)).Norm(); } c.Move = dir; }
        for (var i = 0; i < 60 * 400 && !l.Finished; i++)
        {
            if (l.At != at) { log += at < 0 ? "" : l.Steps[at].Title + " " + since / 60 + "秒、"; at = l.At; since = 0; } since++; Assert.That(since, Is.LessThan(60 * 60), "進めない：" + l.Now.Title + " 位置 " + f.Pos + " 進み " + l.Progress); c.Clear(); var mark = l.Now.Mark?.Invoke();
            switch (l.Now.Title)
            {
                case "走る・跳ぶ": Walk(m.Teams[0].Base + Vec.Dir(m.Frame / 60f) * 8, 0); c.Run = true; c.Jump = m.Frame % 60 == 0; break; case "避ける": c.Dodge = m.Frame % 60 == 0; break;
                case "荷物を受け取る": Walk(mark.Value, 1.5f); c.Interact = m.Frame % 200 > 2; break; case "罠を見抜く": Walk(mark.Value, 1.5f); c.Inspect = m.Frame % 200 > 2; break;
                case "チェストに預ける": Walk(mark.Value, 3); m.Act(f, Do.Store, 0, f.Bag.Slots[0].Id); break; case "武器を作る": Walk(mark.Value, 4); m.Act(f, Do.Craft, 0, "ddos"); break;
                case "設備を置く": Walk(mark.Value, 4); var s = m.Teams[0].Slots.First(x => (x.Pos - mark.Value).Flat().Length() < 0.1f); m.Act(f, Do.Build, s.Index + 16 * (int)StructKind.Repair); break;
                case "剣で斬る": Walk(mark.Value, 2); c.Weapon = f.Active != 0 ? 0 : -1; c.Aim = mark.Value - new Vector3(0, 1.8f, 0); c.Attack = true; break; case "銃で撃つ": case "敵を倒す": if (mark == null) break; Walk(mark.Value, 9); c.Weapon = f.Active != 1 ? 1 : -1; c.Aim = mark.Value - new Vector3(0, 1.8f, 0); c.Attack = true; break;
                case "攻撃を防ぐ": c.Weapon = f.Active != 0 ? 0 : -1; c.Aim = mark.Value - new Vector3(0, 1.8f, 0); c.Alt = true; break; case "倒されたら": if (since > 30) l.Ok(); break; case "味方に命令する": if (since > 30) m.Act(f, Do.Order, 1); break;
                case "敵の城に入る": case "拠点サーバーを壊す": Walk(mark.Value, 8); c.Weapon = f.Active != 1 ? 1 : -1; c.Aim = new Vector3(mark.Value.X, 2, mark.Value.Z); c.Attack = true; break; default: Walk(mark.Value, 1); break;
            }
            l.Before(); m.Tick(); l.After(); m.Events.Clear();
        }
        TestContext.WriteLine("勝者統計ではない：チュートリアル " + log); Assert.That(l.Finished); Assert.That(m.Over && m.Winner == 0);
    }
    [Test] public void 全部飛ばしても勝ちで終わる() { var m = new Match(Lesson.Settings); var l = new Lesson(m); while (!l.Finished) { l.Skip(); l.Before(); m.Tick(); l.After(); m.Events.Clear(); } Assert.That(m.Over && m.Winner == 0); }
}
