using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    public sealed partial class Match
    {
        // ───────── 設備 ─────────
        private void StepStructures()
        {
            for (var i = 0; i < Structures.Count; i++)
            {
                var s = Structures[i]; if (!s.Alive) continue;
                Down(ref s.Off); Down(ref s.Cool); Down(ref s.Hurt); Down(ref s.HackLock); if (s.Hijack > 0) { Down(ref s.Hijack); if (s.Hijack <= 0) s.HijackBy = -1; }
                if (s.Off > 0) continue;
                switch (s.Kind)
                {
                    case StructKind.Tower:
                        if (s.Cool > 0) break; if (Rules.Calm) { s.Target = null; break; }
                        var range = 25 + 2f * s.Level; Fighter best = null; var bd = range;
                        foreach (var f in Fighters) { if (!f.Alive || f.Team == s.Side || f.Safe > 0) continue; var d = Vec.Dist(f.Pos, s.Pos); if (d < bd && World.Sees(s.Top + new Vector3(0, 1, 0), f.Chest, -9) | Shows(s, f)) { bd = d; best = f; } }
                        s.Target = best; if (best == null) { s.Cool = 0.25f; break; }
                        s.Cool = 0.75f; var from = s.Top + new Vector3(0, 1.2f, 0); var lead = best.Chest + best.Vel * ((best.Chest - from).Length() / TowerShot.Speed) * 0.7f; var dir = Spread((lead - from).Norm(), 1.6f);
                        Shots.Add(new Shot { Id = ids++, Team = s.Side, Tower = s, Pos = from + dir * 1.5f, Prev = from, Vel = dir * TowerShot.Speed, Life = 0.7f, Damage = (8 + 3 * s.Level) * (s.Side >= 0 && Owned(s.Side, SiteKind.Defense) != null ? 1.3f : 1), Def = TowerShot });
                        Say(Ev.Shoot, from, null, null, s.Side, "tower", s); break;
                    case StructKind.Watch:
                        if ((Frame + s.Id) % 30 == 0) foreach (var f in Fighters) if (f.Alive && f.Team != s.Team && !Wears(f, "proxy") && Vec.Dist(f.Pos, Teams[s.Team].Base) < 40 + 15 * s.Level) f.Seen[s.Team] = Math.Max(f.Seen[s.Team], 1.2f); break;
                    case StructKind.Repair:
                        if ((Frame + s.Id) % 30 != 0) break; var b = Teams[s.Team].Base;
                        foreach (var o in Structures) if (o.Alive && o.Team == s.Team && o.Site == null && o.Hurt <= 0) o.Hp = Math.Min(o.MaxHp, o.Hp + 4f * s.Level);
                        foreach (var f in Fighters) if (f.Alive && f.Team == s.Team && Vec.Dist(f.Pos, b) < 34) f.Hp = Math.Min(f.MaxHp, f.Hp + 2.5f * s.Level); break;
                    case StructKind.Jammer:
                        if ((Frame + s.Id) % 20 == 0) foreach (var f in Fighters) if (f.Alive && f.Team != s.Team && !Protected(f) && Vec.Dist(f.Pos, Teams[s.Team].Base) < 22 + 6 * s.Level) f.Jam = Math.Max(f.Jam, 0.8f); break;
                    case StructKind.Barracks:
                        if ((s.Timer -= Dt) > 0) break; s.Timer = 22;
                        if (Fighters.Count(f => f.Guard && f.Alive && f.Team == s.Team && Vec.Dist(f.Home, Teams[s.Team].Base) < 30) < s.Level + 1) AddGuard(s.Team, s.Pos + (Teams[s.Team].Base - s.Pos).Norm() * 3, "防衛CPU", 80 + 25 * s.Level); break;
                }
            }
            Structures.RemoveAll(s => { if (s.Alive || s.Kind == StructKind.Gate || s.Kind == StructKind.Core || s.Site != null) return false; World.Remove(s.Body); return true; });
        }
        /// <summary>塔は自分の壁越しでも、上から見下ろせる距離なら撃てる。</summary>
        private bool Shows(Structure s, Fighter f) { World.Ray(f.Chest, s.Top + new Vector3(0, 1.2f, 0), s.Side, out var t); return t > 0.9f; }

        private Fighter AddGuard(int team, Vector3 p, string name, float hp, bool boss = false)
        {
            var f = new Fighter { Id = ids++, Team = team, Name = name, Guard = true, Boss = boss, Hp = hp, MaxHp = hp, Home = p }; f.Brain = new Brain(this, f, 9);
            if (boss) { f.Gun = new Stack("ddos"); f.Melee = new Stack("glitch"); f.Ammo = f.Gun.Def.Mag; }
            Place(f, p); f.Safe = 0; Fighters.Add(f); return f;
        }

        // ───────── 中立サーバー ─────────
        private void SetupSite(Site s)
        {
            if (s.Kind == SiteKind.Defense || s.Kind == SiteKind.Center) Garrison(s);
            if (s.Kind == SiteKind.Defense) { var side = new Vector3(s.Face.Z, 0, s.Face.X); foreach (var k in new[] { -1f, 1f }) { var t = AddStructure(StructKind.Tower, -1, s.Pos + side * k * 13 - s.Face * 6, 1.3f, 5.5f, 450); t.Site = s; t.Level = 2; s.Towers.Add(t); } }
        }
        private void Garrison(Site s)
        {
            var side = new Vector3(s.Face.Z, 0, s.Face.X); s.Guards.RemoveAll(g => !g.Alive);
            if (s.Kind == SiteKind.Center) { s.Guards.Add(AddGuard(s.Owner, s.Pos + s.Face * 9, "中央の守護者", 420, true)); foreach (var k in new[] { -1f, 1f }) s.Guards.Add(AddGuard(s.Owner, s.Pos + side * k * 11, "守護者", 130)); }
            else foreach (var k in new[] { -1f, 1f }) s.Guards.Add(AddGuard(s.Owner, s.Pos + side * k * 5, "守護者", 130));
        }

        /// <summary>円を確保できる条件（中央だけは、ほかに2か所の占領が必要）。</summary>
        public bool CanHold(Site s, int team, out string why)
        {
            why = null; if (s.Lock > 0) { why = "再占領できるまで " + Math.Ceiling(s.Lock) + "秒"; return false; }
            if (s.Kind == SiteKind.Center && Sites.Count(o => o.Owner == team && o != s) < 2) { why = "先に、ほかのサーバーを2か所占領する"; return false; }
            if (s.Guards.Any(g => g.Alive && g.Team != team)) { why = "守護者を倒す"; return false; }
            return true;
        }

        private void StepSites()
        {
            foreach (var s in Sites)
            {
                Down(ref s.Lock);
                foreach (var r in s.Relays) if (r.Time > 0 && (r.Time -= Dt) <= 0) r.Team = -1;
                if (s.Kind == SiteKind.Resource || s.Kind == SiteKind.Defense || s.Kind == SiteKind.Center) Hold(s);
                if (s.Owner >= 0) Benefit(s);
            }
        }
        private void Hold(Site s)
        {
            int team = -1; var clash = false; var n = 0;
            foreach (var f in Fighters) if (f.Alive && !f.Guard && Vec.Dist(f.Pos, s.Pos) < s.Radius) { if (team == -1 || team == f.Team) { team = f.Team; n++; } else clash = true; }
            s.Contested = clash; if (clash) return;
            if (team < 0 || team == s.Owner || !CanHold(s, team, out _)) { s.Cap = Math.Max(0, s.Cap - Dt * 0.6f); if (s.Cap <= 0) s.CapTeam = -1; return; }
            if (s.CapTeam != team) { s.Cap -= Dt * 2; if (s.Cap <= 0) { s.Cap = 0; s.CapTeam = team; } return; }
            s.Cap += Dt * (Rules.FastCapture ? 4 : 1) * (1 + 0.35f * Math.Min(2, n - 1)); if (s.Cap < s.Need) return;
            foreach (var f in Fighters) if (f.Alive && !f.Guard && f.Team == team && Vec.Dist(f.Pos, s.Pos) < s.Radius) f.Captures++;
            SetOwner(s, team);
        }
        public void SetOwner(Site s, int team)
        {
            var old = s.Owner; s.Owner = team; s.Cap = 0; s.CapTeam = -1; s.Lock = team >= 0 ? 20 : 0; s.Timer = 0; foreach (var r in s.Relays) { r.Team = -1; r.Time = 0; }
            if (s.Kind == SiteKind.Defense || s.Kind == SiteKind.Center) { foreach (var g in Fighters) if (s.Guards.Contains(g) && g.Alive) g.Hp = 0; foreach (var g in s.Guards) if (g.Alive && g.Hp <= 0) { g.Alive = false; g.Respawn = 0; } s.Guards.Clear(); Garrison(s); }
            foreach (var t in s.Towers) { t.Team = team; t.Hp = t.MaxHp; t.Off = 0; }
            if (team >= 0) { Teams[team].Money += 40; Say(Ev.Capture, s.Pos, null, null, team, s.Name, s, old); }
        }
        private void Benefit(Site s)
        {
            var t = Teams[s.Owner]; var rate = Owned(t.Index, SiteKind.Center) != null ? 1.5f : 1; var before = s.Timer; s.Timer += Dt; bool Every(float sec) => (int)(before / sec) != (int)(s.Timer / sec);
            if (s.Kind == SiteKind.Resource) { t.Money += 1.6f * rate * Dt; if (Every(12)) t.Chest.Add(Items.Shard, 2); if (Every(45)) t.Chest.Add(Items.Crystal); }
            if ((s.Kind == SiteKind.Info && Every(12)) || (s.Kind == SiteKind.Center && Every(20))) { Reveal(t.Index, 5); Say(Ev.Info, s.Pos, null, null, t.Index, "敵の位置を取得した"); }
        }
        private void Reveal(int team, float time) { foreach (var f in Fighters) if (f.Alive && !f.Guard && f.Team != team && !Wears(f, "proxy")) f.Seen[team] = Math.Max(f.Seen[team], time); }

        // ───────── パケット君 ─────────
        private float trainTime;
        public void SpawnTrain(bool spread = false)
        {
            var from = 0; for (var k = 0; k < 9; k++) { from = Rnd.Next(13); if (from != 0 && (from < 1 || from > 4)) break; }
            var kind = Kind(); var dest = Dest(from); var n = kind == PacketKind.Normal ? 3 + Rnd.Next(3) : 1 + Rnd.Next(2); var route = Map.Route(from, dest); if (route.Count < 2) return; var lane = Rand(-1.3f, 1.3f); var skip = spread ? Rand(0, 26) : 0;
            for (var i = 0; i < n; i++)
            {
                var p = new Packet { Id = ids++, Kind = i == 0 ? kind : Rnd.Next(4) == 0 ? Kind() : PacketKind.Normal, Route = route, Dest = dest, Lane = lane, Pos = Map.Nodes[from], Prev = Map.Nodes[from] };
                p.Speed = kind == PacketKind.Heavy ? 1.8f : kind == PacketKind.Fast ? 5.4f : 2.8f; p.Age = skip / p.Speed - i * 2.1f / p.Speed; Load(p); Packets.Add(p); if (p.Age > 0) for (var t = p.Age; t > 0; t -= 0.1f) Walk(p, 0.1f);
            }
        }
        private PacketKind Kind() { var r = Rnd.Next(100); return r < 46 ? PacketKind.Normal : r < 56 ? PacketKind.Weapon : r < 66 ? PacketKind.Info : r < 76 ? PacketKind.Cipher : r < 85 ? PacketKind.Fake : r < 92 ? PacketKind.Heavy : PacketKind.Fast; }
        private int Dest(int from)
        {
            foreach (var t in Teams) if (t.Alive && Owned(t.Index, SiteKind.Comm) != null && Rnd.Next(100) < 35) return Layout.GateNode(t.Index, Rnd.Next(2));
            for (var i = 0; i < 20; i++)
            {
                var d = Rnd.Next(2) == 0 ? Layout.GateNode(Rnd.Next(Teams.Count), Rnd.Next(2)) : new[] { 0, 5, 6, 7, 8, 9, 10, 11, 12 }[Rnd.Next(9)];
                if (d != from && (d < 13 || Teams[(d - 13) / 2].Alive)) return d;
            }
            return from == 0 ? 5 : 0;
        }
        private void Load(Packet p)
        {
            void Put(string id, int n = 1) => p.Items.Add(new Stack(id, n));
            string Any(params string[] s) => s[Rnd.Next(s.Length)];
            switch (p.Kind)
            {
                case PacketKind.Weapon: Put(Any(Items.All.Where(i => (i.Weapon || i.Kind == ItemKind.Armor) && i.Craftable && !i.Special).Select(i => i.Id).ToArray())); break;
                case PacketKind.Info: p.Money = 20 + Rnd.Next(20); break;
                case PacketKind.Cipher: p.Money = 40 + Rnd.Next(40); Put(Items.Crystal, 1 + Rnd.Next(2)); Put(Any("backup", "scanner", "decoy", "malware")); break;
                case PacketKind.Heavy: p.Money = 30 + Rnd.Next(30); Put(Items.Shard, 6 + Rnd.Next(5)); if (Rnd.Next(2) == 0) Put(Items.Crystal); break;
                case PacketKind.Fast: p.Money = 70 + Rnd.Next(60); break;
                case PacketKind.Fake: p.Trap = Rnd.Next(2) == 0 ? "phishing" : "malware"; Put(Items.Shard); break;
                default: p.Money = 12 + Rnd.Next(24); Put(Items.Shard, 1 + Rnd.Next(3)); if (Rnd.Next(4) == 0) Put(Any("patch", "patch", "antivirus", "boost", "mine", "phishing", "jammer")); break;
            }
        }
        private void StepPackets()
        {
            if ((trainTime -= Dt) <= 0) { trainTime = 1.7f; if (Packets.Count < 42) SpawnTrain(); }
            foreach (var r in Map.Routers) if (r.Time > 0 && (r.Time -= Dt) <= 0) r.Team = -1;
            foreach (var p in Packets) { p.Prev = p.Pos; p.PrevYaw = p.Yaw; p.Age += Dt; if (p.Age > 0) Walk(p, Dt); if (p.Opened) p.Gone += Dt; }
            Packets.RemoveAll(p => p.Leg >= p.Route.Count - 1 || p.Gone > 14);
        }
        private void Walk(Packet p, float dt)
        {
            if (p.Leg >= p.Route.Count - 1) return;
            Vector3 a = Map.Nodes[p.Route[p.Leg]], b = Map.Nodes[p.Route[p.Leg + 1]]; var dir = (b - a).Norm(); var goal = b + Vector3.Cross(Vector3.UnitY, dir) * p.Lane; var v = (goal - p.Pos).Flat(); var l = v.Length(); var step = p.Speed * dt;
            if (l > step) { p.Pos += v / l * step; p.Yaw = v.Yaw(); return; }
            p.Pos = goal; p.Leg++; var node = p.Route[p.Leg];
            if (node >= 1 && node <= 4 && Map.Routers[node - 1].Team >= 0 && p.Routed != Map.Routers[node - 1].Team)
            {
                // ハッキングされたルーター：行き先を書きかえて、道順を計算し直す
                var t = Map.Routers[node - 1].Team; p.Routed = t; var best = Enumerable.Range(0, 2).Select(i => Map.Route(node, Layout.GateNode(t, i))).OrderBy(r => r.Zip(r.Skip(1), (x, y) => Vec.Dist(Map.Nodes[x], Map.Nodes[y])).Sum()).First();
                p.Route = best; p.Leg = 0; p.Dest = best[best.Count - 1]; return;
            }
            if (p.Leg == p.Route.Count - 1 && node >= 13) { var t = Teams.ElementAtOrDefault((node - 13) / 2); if (t != null && t.Alive) { var pay = (p.Opened ? 2 : 9) * (Owned(t.Index, SiteKind.Center) != null ? 1.5f : 1); t.Money += pay; Say(Ev.Deliver, p.Pos, null, null, t.Index, null, p, pay); } }
        }

        private void Open(Fighter f, Packet p)
        {
            p.Opened = true; var t = TeamOf(f); Say(Ev.Open, p.Pos, f, null, -1, null, p);
            if (p.Trap != null && p.TrapTeam != f.Team)
            {
                if (p.Trap == "phishing")
                {
                    var loss = Math.Min(80, t.Money * 0.3f); t.Money -= loss; if (p.TrapTeam >= 0) { Teams[p.TrapTeam].Money += loss + 40; f.Seen[p.TrapTeam] = 12; Say(Ev.Info, p.Pos, null, null, p.TrapTeam, "フィッシング成功：資金 +" + (int)(loss + 40)); }
                    Say(Ev.Trap, f.Pos, f, null, -1, "フィッシングだった！ 資金 −" + (int)loss);
                }
                else { if (!Protected(f)) { f.Infect = 7; f.Corrupt = 25; f.InfectBy = p.TrapTeam >= 0 ? Teams[p.TrapTeam].Members.FirstOrDefault() : null; } if (p.TrapTeam >= 0) Say(Ev.Info, p.Pos, null, null, p.TrapTeam, "マルウェアが開かれた"); Say(Ev.Trap, f.Pos, f, null, -1, Protected(f) ? "マルウェアを防いだ" : "マルウェアだった！ 感染・データ破損"); }
                return;
            }
            t.Money += p.Money; var got = new List<string>(); if (p.Money > 0) got.Add("資金 +" + p.Money);
            foreach (var s in p.Items) { var left = f.Bag.Add(s.Id, s.Count, s.Plus); if (left < s.Count) got.Add(new Stack(s.Id, s.Count - left).Label); if (left > 0) { var box = new DropBox { Id = ids++, Pos = p.Pos.Flat(), From = "パケット君" }; box.Items.Add(new Stack(s.Id, left, s.Plus)); Boxes.Add(box); } }
            if (p.Kind == PacketKind.Info) { Reveal(f.Team, 10); got.Add("敵の位置情報"); }
            Say(Ev.Pickup, p.Pos, f, null, -1, string.Join("・", got));
        }

        // ───────── 近くのものを操作する ─────────
        public Target Find(Fighter f)
        {
            if (!f.Alive || f.Guard) return null; var t = TeamOf(f); Target best = null; var bd = 99f; var ahead = f.Cmd.Aim - f.Eye;
            void Try(TargetKind k, object o, Vector3 p, float reach, float time, Func<string> text, int index = 0)
            {
                var d = Vec.Dist(p, f.Pos); if (d > reach) return; var side = Vector3.Dot((p - f.Pos).Flat().Norm(), ahead.Flat().Norm()); var m = d / reach - side * 0.35f; if (m >= bd) return;
                bd = m; best = new Target { Kind = k, Ref = o, Time = time, Text = text(), Index = index };
            }
            foreach (var b in Boxes) Try(TargetKind.Box, b, b.Pos, 2.6f, 0.35f, () => b.From + "の持ち物を回収");
            foreach (var p in Packets) if (p.Age > 0 && !p.Opened && !(p.Trap != null && p.TrapTeam == f.Team)) Try(TargetKind.Packet, p, p.Pos, 3.2f, p.Kind == PacketKind.Cipher ? 2.2f : 0.35f, () => p.Label + (p.Known[f.Team] ? p.Trap != null ? "【罠】" : "【安全】" : "") + "から受け取る");
            foreach (var r in Map.Routers) { var side = new Vector3(r.Pos.Z, 0, r.Pos.X).Norm() * 5; if (r.Team != f.Team && f.Jam <= 0) { Try(TargetKind.Router, r, r.Pos + side, 3.2f, 3, () => "ルーターをハッキング（配送先を自分の拠点へ）"); Try(TargetKind.Router, r, r.Pos - side, 3.2f, 3, () => "ルーターをハッキング（配送先を自分の拠点へ）"); } }
            foreach (var s in Sites)
            {
                if (Vec.Dist(s.Pos, f.Pos) > 30) continue;
                if (s.Kind == SiteKind.Market) { if (s.Owner != f.Team && s.Lock <= 0 && f.Jam <= 0) Try(TargetKind.Market, s, s.Terminal, 3.2f, 5, () => "管理端末をハッキング"); Try(TargetKind.Shop, s, s.Pos, 4, 0, () => "市場で買う" + (s.Owner == f.Team ? "（2割引）" : s.Owner >= 0 ? "（5割増し）" : "")); }
                if (s.Owner != f.Team && s.Lock <= 0 && f.Jam <= 0) foreach (var r in s.Relays) if (r.Team != f.Team) Try(TargetKind.Relay, r, r.Pos, 3, 1.5f, () => "中継器" + r.Number + "を起動" + (s.Kind == SiteKind.Comm ? "（1→2→3の順）" : ""));
                if (s.Kind == SiteKind.Comm && s.Owner == f.Team) Try(TargetKind.Portal, s, s.Terminal, 3.4f, 0.8f, () => "拠点へ転送");
            }
            if (Layout.InsideBase(f.Team, f.Pos, 3))
            {
                Try(TargetKind.Chest, t, t.ChestPos, 3, 0, () => "チェストを開く"); Try(TargetKind.Bench, t, t.BenchPos, 3.2f, 0, () => "武器製作台を使う");
                if (Owned(f.Team, SiteKind.Comm) != null) Try(TargetKind.Portal, t, t.PortalPos, 3, 0.8f, () => "通信サーバーへ転送");
                foreach (var s in t.Slots) if (s.Built == null) Try(TargetKind.Slot, s, s.Pos, 3, 0, () => "設備を設置"); else if (s.Built.Hp >= s.Built.MaxHp) Try(TargetKind.Slot, s, s.Pos, 3.6f, 0, () => Structure.Name(s.Built.Kind) + " Lv" + s.Built.Level + " を強化");
            }
            foreach (var o in Teams) if (o != t && o.Alive && o.LootLock <= 0 && f.Jam <= 0 && o.Chest.Slots.Count > 0) Try(TargetKind.Loot, o, o.ChestPos, 3, 5, () => o.Name + "のチェストをハッキング");
            foreach (var s in Structures)
            {
                var d = Reach(s, f.Pos); if (d > 3) continue; var at = f.Pos + (s.Pos - f.Pos).Flat().Norm() * Math.Max(0.5f, d);
                if (s.Side == f.Team) { if (s.Team == f.Team && s.Site == null && s.Hp < s.MaxHp - 1) Try(TargetKind.Mend, s, at, 3.4f, s.Alive ? 0.8f : 4, () => s.Alive ? Structure.Name(s.Kind) + "を修理（資金8）" : "ファイアウォールを再建（資金150）"); else if (s.Team == f.Team && s.Kind == StructKind.Gate && s.Level < 3) Try(TargetKind.Slot, s, at, 3.4f, 0, () => "ファイアウォール Lv" + s.Level + " を強化"); }
                else if (s.Alive && s.Kind != StructKind.Core && s.HackLock <= 0 && s.Off <= 0 && f.Jam <= 0) Try(TargetKind.Hack, s, at, 3.4f, 4, () => Structure.Name(s.Kind) + (s.Kind == StructKind.Tower ? "を乗っ取る" : "を停止させる"));
            }
            return best;
        }

        private void Interact(Fighter f, bool hold, bool inspect)
        {
            if (f.Guard) return;
            if (!hold && !inspect) { f.Channel = null; f.ChannelTime = 0; f.Rest = 0; return; }
            if (f.Rest > 0) return;                        // 1回終えたら、いったん離すまで次へ進まない
            var t = Find(f);
            if (inspect && !hold) { if (t == null || t.Kind != TargetKind.Packet) t = Packets.Where(p => p.Age > 0 && !p.Opened && Vec.Dist(p.Pos, f.Pos) < 4).OrderBy(p => Vec.Dist(p.Pos, f.Pos)).Select(p => new Target { Kind = TargetKind.Packet, Ref = p }).FirstOrDefault(); if (t != null) { t.Time = 1.5f; t.Text = "調べている…"; } }
            if (t == null) { f.Channel = null; f.ChannelTime = 0; return; }
            if (!t.Same(f.Channel) || f.Inspecting != (inspect && !hold)) { f.ChannelTime = 0; f.Inspecting = inspect && !hold; } f.Channel = t;
            if ((f.ChannelTime += Dt) < t.Time) return;
            f.ChannelTime = 0; f.Rest = t.Kind == TargetKind.Mend ? 0 : 1; f.Channel = null; if (f.Inspecting) Inspect(f, (Packet)t.Ref); else Finish(f, t);
        }
        private void Inspect(Fighter f, Packet p)
        {
            p.Known[f.Team] = true; if (p.Trap == null) { Say(Ev.Known, p.Pos, f, null, -1, "安全なパケット君", p); return; }
            p.Trap = null; p.TrapTeam = -1; p.Money += 25; Say(Ev.Known, p.Pos, f, null, -1, "罠を見抜いて取り除いた", p, 1);
        }
        private void Finish(Fighter f, Target t)
        {
            var team = TeamOf(f);
            switch (t.Kind)
            {
                case TargetKind.Packet: Open(f, (Packet)t.Ref); break;
                case TargetKind.Box:
                    var box = (DropBox)t.Ref; var got = box.Items.Select(i => i.Label).ToList(); foreach (var s in box.Items.ToList()) { var left = f.Bag.Add(s.Id, s.Count, s.Plus); if (left == 0) box.Items.Remove(s); else s.Count = left; }
                    if (box.Items.Count > 0 && f.Human) Say(Ev.Deny, f.Pos, f, null, -1, "持ち物がいっぱい"); Say(Ev.Pickup, box.Pos, f, null, -1, string.Join("・", got)); break;
                case TargetKind.Relay:
                    var r = (Relay)t.Ref; var site = r.Site;
                    if (site.Kind == SiteKind.Comm && site.Relays.Any(o => o.Number < r.Number && o.Team != f.Team)) { foreach (var o in site.Relays) if (o.Team == f.Team) { o.Team = -1; o.Time = 0; } Say(Ev.Deny, f.Pos, f, null, -1, "順番が違う：1からやり直し"); break; }
                    r.Team = f.Team; r.Time = 30; Say(Ev.Hacked, r.Pos, f, null, -1, "中継器" + r.Number); if (site.Relays.All(o => o.Team == f.Team)) { f.Captures++; SetOwner(site, f.Team); } break;
                case TargetKind.Market: f.Captures++; SetOwner((Site)t.Ref, f.Team); break;
                case TargetKind.Router: var ro = (Router)t.Ref; ro.Team = f.Team; ro.Time = 45; Say(Ev.Routed, ro.Pos, f, null, -1, "ルーターの配送先を書きかえた（45秒）"); break;
                case TargetKind.Portal: var to = t.Ref is Team ? Owned(f.Team, SiteKind.Comm) : null; Say(Ev.Portal, f.Pos, f); var q = to != null ? to.Pos + to.Face * 2 : team.SpawnPos; f.Pos = f.Prev = q; f.Vel = Vector3.Zero; Say(Ev.Portal, q, f); f.Brain?.Reset(); break;
                case TargetKind.Hack:
                    var st = (Structure)t.Ref; st.HackLock = 45; if (st.Kind == StructKind.Tower) { st.Hijack = 15; st.HijackBy = f.Team; st.Cool = 0.5f; } else st.Off = st.Kind == StructKind.Gate ? 12 : 20;
                    Say(Ev.Hacked, st.Top, f, null, -1, Structure.Name(st.Kind), st); if (st.Team >= 0) Say(Ev.Info, st.Pos, null, null, st.Team, Structure.Name(st.Kind) + "がハッキングされた"); break;
                case TargetKind.Loot: var vic = (Team)t.Ref; vic.LootLock = 30; if (vic.Chest.Slots.Count > 0) { var s = vic.Chest.Slots[Rnd.Next(vic.Chest.Slots.Count)]; var label = s.Label; if (vic.Chest.MoveTo(f.Bag, s)) Say(Ev.Pickup, f.Pos, f, null, -1, label + "を奪った"); Say(Ev.Info, vic.ChestPos, null, null, vic.Index, "チェストから奪われた：" + label); } break;
                case TargetKind.Mend:
                    var m = (Structure)t.Ref; var cost = m.Alive ? 8 : 150; if (team.Money < cost) { Deny(f, "資金が足りない"); f.Rest = 1; break; }
                    team.Money -= cost; if (m.Alive) m.Hp = Math.Min(m.MaxHp, m.Hp + 70); else { m.Hp = m.MaxHp * 0.6f; Say(Ev.Built, m.Pos, f, null, -1, "ファイアウォール", m); } Say(Ev.Heal, m.Top, f); break;
                default: Say(Ev.Ui, f.Pos, f, null, -1, null, t); break;          // チェスト・製作台・市場・設備は画面を開く
            }
        }

        // ───────── 製作・売買・設置（画面と CPU の両方が使う）。成功なら null、失敗なら理由 ─────────
        public int Stock(Fighter f, string id) => f.Bag.Count(id) + TeamOf(f).Chest.Count(id);
        public bool CanPay(Fighter f, float money, int shards, int crystals) => (Rules.Free && f.Human) || (TeamOf(f).Money >= money && Stock(f, Items.Shard) >= shards && Stock(f, Items.Crystal) >= crystals);
        private bool Pay(Fighter f, float money, int shards, int crystals)
        {
            if (Rules.Free && f.Human) return true;
            var t = TeamOf(f); if (!CanPay(f, money, shards, crystals)) return false; t.Money -= money;
            void Take(string id, int n) { n -= f.Bag.Remove(id, n); if (n > 0) t.Chest.Remove(id, n); } Take(Items.Shard, shards); Take(Items.Crystal, crystals); return true;
        }
        public string Craft(Fighter f, string id)
        {
            var d = Items.Get(id); if (d == null || !d.Craftable) return "作れない"; if (!Give(f, id, true)) return "持ち物がいっぱい"; if (!Pay(f, d.Money, d.Shards, d.Crystals)) return "資金か素材が足りない"; Give(f, id); Say(Ev.Built, f.Pos, f, null, -1, d.Name); return null;
        }
        public int Price(int team, string id, Site market) => (int)Math.Ceiling(Items.Get(id).Price * (market.Owner == team ? 0.8 : market.Owner >= 0 ? 1.5 : 1));
        public string Buy(Fighter f, string id, Site market)
        {
            var d = Items.Get(id); if (d.Price <= 0) return "売っていない"; if (d.Special && market.Owner != f.Team) return "市場を占領すると買える"; if (!Give(f, id, true)) return "持ち物がいっぱい";
            if (!Pay(f, Price(f.Team, id, market), 0, 0)) return "資金が足りない"; Give(f, id); Say(Ev.Pickup, f.Pos, f, null, -1, d.Name + "を買った"); return null;
        }
        private bool Give(Fighter f, string id, bool test = false)
        {
            var d = Items.Get(id); if (test) return f.Bag.Slots.Count < f.Bag.Size || f.Bag.Slots.Any(s => s.Id == id && s.Count < d.Stack); f.Bag.Add(id); var got = f.Bag.Slots.Last(s => s.Id == id); if (!f.Human && (d.Weapon || d.Kind == ItemKind.Armor)) Equip(f, got); return true;
        }
        public bool Equip(Fighter f, Stack s)
        {
            if (!f.Bag.Slots.Contains(s)) return false; var k = s.Def.Kind; if (k != ItemKind.Melee && k != ItemKind.Gun && k != ItemKind.Armor) return false; f.Bag.Slots.Remove(s); Stack old;
            if (k == ItemKind.Melee) { old = f.Melee; f.Melee = s; f.Strike = 0; } else if (k == ItemKind.Gun) { old = f.Gun; f.Gun = s; f.Ammo = s.Def.Mag; f.Reloading = 0; f.Cool = 0.4f; } else { old = f.Armor; f.Armor = s; }
            if (old != null) f.Bag.Slots.Add(old); return true;
        }
        public static (int money, int shards, int crystals) UpgradeCost(Stack s) => (60 + 50 * s.Plus, 4 + 3 * s.Plus, s.Plus);
        public string Upgrade(Fighter f, Stack s)
        {
            if (s == null || !s.Def.Weapon) return "武器だけ強化できる"; if (s.Plus >= 3) return "これ以上は強化できない"; var c = UpgradeCost(s); if (!Pay(f, c.money, c.shards, c.crystals)) return "資金か素材が足りない"; s.Plus++; Say(Ev.Built, f.Pos, f, null, -1, s.Label); return null;
        }
        public static (int money, int shards, int crystals) BuildCost(StructKind k, int level)
        {
            int m = k == StructKind.Tower ? 120 : k == StructKind.Watch ? 90 : k == StructKind.Repair ? 130 : k == StructKind.Jammer ? 140 : k == StructKind.Barracks ? 150 : 160, s = k == StructKind.Watch ? 5 : 7; return (m + (level - 1) * 90, s + (level - 1) * 5, level - 1);
        }
        private Structure Build(Team t, Slot s, StructKind k)
        {
            var hp = k == StructKind.Tower ? 520 : 380; var b = AddStructure(k, t.Index, s.Pos, k == StructKind.Barracks ? 1.7f : 1.25f, k == StructKind.Tower ? 5.5f : k == StructKind.Watch ? 6 : 3, hp); b.Slot = s.Index; s.Built = b; b.Timer = 2; return b;
        }
        public string Build(Fighter f, Slot s, StructKind k)
        {
            var t = TeamOf(f); if (s.Built != null) return "すでに設備がある"; var c = BuildCost(k, 1); if (!Pay(f, c.money, c.shards, c.crystals)) return "資金か素材が足りない"; var b = Build(t, s, k); Say(Ev.Built, b.Pos, f, null, -1, Structure.Name(k), b); return null;
        }
        public string Improve(Fighter f, Structure s)
        {
            if (!s.Alive) return "壊れている"; if (s.Level >= 3) return "最大レベル"; var c = BuildCost(s.Kind, s.Level + 1); if (!Pay(f, c.money, c.shards, c.crystals)) return "資金か素材が足りない";
            s.Level++; var add = s.MaxHp * 0.45f; s.MaxHp += add; s.Hp += add; Say(Ev.Built, s.Pos, f, null, -1, Structure.Name(s.Kind) + " Lv" + s.Level, s); return null;
        }
    }
}
