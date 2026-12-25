using System.Linq;

namespace DigitalWorld.Core
{
    public enum Do { Store, Take, Equip, Craft, Upgrade, Buy, Build, Improve, Order }

    /// <summary>画面から行う操作。1人用では直接、オンラインでは試合を進めている人のところで実行する。</summary>
    public sealed partial class Match
    {
        /// <summary>成功なら null、失敗なら理由。n は枠や番号、id はアイテム（枠の中身が変わっていないかの確認にも使う）。</summary>
        public string Act(Fighter f, Do what, int n = 0, string id = null)
        {
            if (f == null || !f.Alive || f.Guard) return "いまはできない"; var t = TeamOf(f); const string far = "離れすぎている";
            Stack At(Bag b) => n >= 0 && n < b.Slots.Count && b.Slots[n].Id == id ? b.Slots[n] : null;
            switch (what)
            {
                case Do.Store: case Do.Take:
                    if (Vec.Dist(f.Pos, t.ChestPos) > 6) return far; Bag from = what == Do.Store ? f.Bag : t.Chest, to = what == Do.Store ? t.Chest : f.Bag; var s = At(from); if (s == null) return "もうない";
                    return from.MoveTo(to, s) ? null : what == Do.Store ? "チェストがいっぱい" : "持ち物がいっぱい";
                case Do.Equip: var e = At(f.Bag); if (e == null || !Equip(f, e)) return "装備できない"; Say(Ev.Known, f.Pos, f, null, -1, e.Label + "を装備した"); return null;
                case Do.Upgrade: return Vec.Dist(f.Pos, t.BenchPos) > 7 ? far : Upgrade(f, n == 0 ? f.Melee : f.Gun);
                case Do.Craft: if (Vec.Dist(f.Pos, t.BenchPos) > 7) return far; return Items.Get(id) == null ? "作れない" : Craft(f, id) ?? Wear(f, id);
                case Do.Buy: var m = Sites.ElementAtOrDefault(n); if (m == null || m.Kind != SiteKind.Market || Items.Get(id) == null) return "売っていない"; if (Vec.Dist(f.Pos, m.Pos) > 9) return far; return Buy(f, id, m) ?? Wear(f, id);
                case Do.Build:
                    var slot = t.Slots.ElementAtOrDefault(n % 16); var k = (StructKind)(n / 16); if (slot == null || k < StructKind.Tower || k > StructKind.Barracks) return "設置できない"; if (Vec.Dist(f.Pos, slot.Pos) > 8) return far; return Build(f, slot, k);
                case Do.Improve: var b = Structures.FirstOrDefault(x => x.Id == n && x.Team == f.Team && x.Site == null); if (b == null || b.Kind == StructKind.Core) return "強化できない"; if (Reach(b, f.Pos) > 8) return far; return Improve(f, b);
                default: if (n < 0 || n > 4) return "できない"; t.Order = (Order)n; return null;
            }
        }
        /// <summary>手に入れた装備は、いまの装備が初期のものならその場で身につける。</summary>
        private string Wear(Fighter f, string id)
        {
            var d = Items.Get(id); if (!d.Weapon && d.Kind != ItemKind.Armor) return null; var plain = d.Kind == ItemKind.Melee ? f.Melee.Id == "sword" : d.Kind == ItemKind.Gun ? f.Gun.Id == "pistol" : f.Armor == null; var s = f.Bag.Slots.LastOrDefault(x => x.Id == id);
            if (plain && s != null && Equip(f, s)) Say(Ev.Known, f.Pos, f, null, -1, d.Name + "を装備した"); return null;
        }

        /// <summary>抜けた人の体を CPU に任せる。</summary>
        public void Leave(int owner) { foreach (var f in Fighters) if (owner > 0 && f.Owner == owner) { f.Owner = 0; f.Human = false; f.Name += "（CPU）"; f.Cmd.Clear(); f.Brain = new Brain(this, f, Teams[f.Team].Members.IndexOf(f)); } }
    }
}
