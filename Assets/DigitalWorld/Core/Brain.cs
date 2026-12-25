using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    /// <summary>CPU の頭。人間と同じ Command を書きこむだけで、特別な力は持たない。</summary>
    public sealed class Brain
    {
        private readonly Match m; private readonly Fighter f; private readonly int seat, taste; private readonly Command c;
        private List<Vector3> path = new List<Vector3>(); private Vector3 goal, last; private float repath, stuck, think, strafe = 1, strafeT, react, seenT, hold, avoidT, shopT, unstick; private Fighter foe; private Vector3 foeAt; private Packet packet; private Site site; private Structure wall;
        public Order Job = Order.Free; private float Skill => f.Guard ? 0.5f : m.Set.Difficulty == 0 ? 0.15f : m.Set.Difficulty == 1 ? 0.5f : 0.9f;
        public Brain(Match m, Fighter f, int seat) { this.m = m; this.f = f; this.seat = seat; c = f.Cmd; think = seat * 0.05f; taste = (seat + m.Set.Seed) % 4; }
        public void Reset() { path.Clear(); foe = null; packet = null; repath = 0; wall = null; }
        public void Alarm(Fighter by) { if (by != null && by.Alive && by.Team != f.Team && (foe == null || !foe.Alive)) { foe = by; foeAt = by.Pos; react = 0.15f; seenT = 0; } if (m.Rnd.NextDouble() < 0.1 + 0.25 * Skill && f.DodgeCool <= 0 && !f.Guard) c.Dodge = true; }

        public void Think()
        {
            const float dt = Match.Dt; think -= dt; strafeT -= dt; react -= dt; seenT += dt; repath -= dt; avoidT -= dt; unstick -= dt;
            if (think <= 0) { think = 0.2f; Look(); }
            c.Move = Vector3.Zero; c.Run = c.Attack = c.Alt = c.Interact = c.Inspect = false;
            Heal();
            if (f.Guard) { GuardAct(); return; }
            var team = m.Teams[f.Team];
            if (foe != null && Fight()) return;
            if (Shop(team) || Market(team)) return;
            switch (Job) { case Order.Attack: Assault(team); break; case Order.Defend: Defend(team); break; case Order.Capture: Capture(); break; default: Collect(); break; }
        }

        // ───────── 見る ─────────
        private void Look()
        {
            if (!f.Guard) Assign();
            Fighter best = null; var bs = 1e9f; var sight = f.Guard ? 24 : 34;
            foreach (var o in m.Fighters)
            {
                if (!o.Alive || o.Team == f.Team || (o.Guard && o.Team < 0 && Job != Order.Capture && Vec.Dist(o.Pos, f.Pos) > 14)) continue; var d = Vec.Dist(o.Pos, f.Pos); if (d > sight) continue; if (f.Guard && Vec.Dist(o.Pos, f.Home) > 26) continue;
                if (!m.World.Sees(f.Eye, o.Eye, f.Team)) continue; if (!o.Guard && f.Team >= 0) o.Seen[f.Team] = Math.Max(o.Seen[f.Team], 0.8f);
                var s = d + (o == foe ? -5 : 0) + o.Hp * 0.05f; if (s < bs) { bs = s; best = o; }
            }
            if (best != null) { if (best != foe) react = 0.45f - 0.35f * Skill; foe = best; foeAt = best.Pos; seenT = 0; } else if (foe != null && (!foe.Alive || seenT > 2.5f)) foe = null;
        }

        private void Heal()
        {
            if (f.UseCool > 0) return;
            if (f.Hp < f.MaxHp * 0.5f && f.Bag.Count("patch") > 0) c.Use = "patch"; else if ((f.Infect > 2 || f.Corrupt > 5 || f.Load > 0.7f) && f.Bag.Count("antivirus") > 0) c.Use = "antivirus";
            else if (foe != null && f.Bag.Count("boost") > 0 && f.Boost <= 0) c.Use = "boost";
            else if (foe != null && f.Bag.Count("jammer") > 0 && Vec.Dist(foe.Pos, f.Pos) > 9 && Vec.Dist(foe.Pos, f.Pos) < 22) c.Use = "jammer";
            else if (!f.Backup && f.Bag.Count("backup") > 0 && Job == Order.Attack) c.Use = "backup";
            else if (f.Bag.Count("decoy") > 0 && Job == Order.Attack && path.Count < 3) c.Use = "decoy";
        }

        // ───────── 戦う ─────────
        private bool Fight()
        {
            var d = Vec.Dist(foe.Pos, f.Pos); var sees = seenT < 0.3f; var gun = f.Gun.Def; var dir = (foeAt - f.Pos).Flat().Norm();
            if (!sees) { if (Job == Order.Attack || Job == Order.Collect || f.Guard && seenT > 1.5f) { return false; } Go(foeAt, true); return true; }
            // 目的が近いときは、戦いながら進む
            var pushing = !f.Guard && Job == Order.Attack && (d > 18 || (d > 9 && Layout.InsideBase(Math.Max(0, m.Teams[f.Team].Target), f.Pos, 4))); if (pushing) return false;
            if (strafeT <= 0) { strafeT = m.Rand(0.5f, 1.5f); strafe = m.Rnd.Next(3) - 1; }
            var melee = d < (f.Melee.Id == "sword" ? 3.4f : 6.5f) || (f.Active == 0 && d < 7.5f); var want = melee ? 0 : 1; if (f.Active != want) c.Weapon = want;
            var side = Vector3.Cross(Vector3.UnitY, dir); var keep = melee ? 1.8f : gun.Id == "cipher" ? 24 : 13; var near = d > keep + 2 ? 1 : d < keep - 3 && !melee ? -0.8f : 0;
            var hurt = f.Hp < f.MaxHp * 0.25f && !f.Guard && !foe.Guard; if (hurt && d < 20) near = -1;
            c.Move = Avoid((dir * near + side * strafe * 0.8f).Norm()); c.Run = hurt || (melee && d > 4 && f.Stamina > 40);
            var err = (1.7f - 1.4f * Skill) * (f.Glitch > 0 ? 3 : 1); var fly = melee ? 0 : (foe.Chest - f.Eye).Length() / gun.Speed; var phase = m.Time * 1.9f + f.Id;
            c.Aim = foe.Chest + foe.Vel.Flat() * fly * (0.4f + 0.6f * Skill) + new Vector3((float)Math.Sin(phase), (float)Math.Sin(phase * 1.3f) * 0.6f, (float)Math.Cos(phase * 0.8f)) * err * Vec.Clamp(d / 14, 0.3f, 1.6f);
            if (react > 0) return true;
            if (melee) { if (d < f.Melee.Def.Range + 0.3f || (f.Melee.Id == "split" && d < 7)) c.Attack = true; else if (foe.Swing > 0 && d < 4.5f && Skill > 0.3f) c.Alt = true; }
            else { c.Attack = true; c.Alt = d > 18; if (f.Reloading > 0 && d < 9) c.Move = Avoid(-dir + side * strafe); }
            return true;
        }

        // ───────── 目的を決める ─────────
        private void Assign()
        {
            var t = m.Teams[f.Team]; if (seat == 0 || t.Members.First(x => x.Brain != null) == f) Direct(t);
            if (t.Order != Order.Free) { Job = seat == 1 && t.Order == Order.Attack ? Order.Defend : t.Order; if (Threat(t) != null && seat <= 2) Job = Order.Defend; return; }
            if (Threat(t) != null && (seat % 2 == 0 || Vec.Dist(f.Pos, t.Base) < 45)) { Job = Order.Defend; return; }
            var wave = m.Time > 90 && (m.Time + ((t.Index + m.Set.Seed) % m.Teams.Count) * 100f / m.Teams.Count) % 100 < 58 || m.Time > m.Limit * 0.75f;
            Job = seat == 1 ? (m.Time < 60 ? Order.Collect : m.Time % 60 < 30 ? Order.Defend : Order.Collect) : wave ? Order.Attack : seat % 2 == 0 ? Order.Capture : m.Time < 90 ? Order.Collect : Order.Capture;
        }
        private Vector3? Threat(Team t)
        {
            foreach (var o in m.Fighters) if (o.Alive && !o.Guard && o.Team != t.Index && Layout.InsideBase(t.Index, o.Pos, 10) && (o.Seen[t.Index] > 0 || Layout.InsideBase(t.Index, o.Pos))) return o.Pos;
            foreach (var g in t.Gates) if (g.Alive && g.Hurt > 5) return g.Pos; if (t.Core.Hurt > 5) return t.Core.Pos;
            foreach (var d in m.Decoys) if (d.Team != t.Index && Vec.Dist(d.Pos, t.Base) < 60) return d.Pos; return null;
        }
        /// <summary>チームの方針：攻める相手を選び、資金があれば設備を増やす。</summary>
        private void Direct(Team t)
        {
            if (t.Target < 0 || !m.Teams[t.Target].Alive || (int)(m.Time / 95) != (int)((m.Time - 0.2f) / 95))
            {
                var foes = m.Teams.Where(o => o != t && o.Alive).ToList(); if (foes.Count == 0) return;
                // 弱った相手を狙う。ただし、ほかのチームがもう攻めている相手は避けて、1チームに集中しないようにする
                t.Target = foes.OrderBy(o => o.Core.Hp / o.Core.MaxHp * 40 + (m.Squeezed(o) ? 32 : 0) + m.Teams.Count(x => x != t && x.Alive && x.Target == o.Index) * 45 + m.Rand(0, 45)).First().Index;
            }
            if (m.Time < t.ShareTime || t.Money < 260) return; t.ShareTime = m.Time + 12; var at = t.Members.FirstOrDefault(x => x.Alive && !x.Human && Layout.InsideBase(t.Index, x.Pos)); if (at == null) return;
            var plan = new[] { StructKind.Tower, StructKind.Repair, StructKind.Barracks, StructKind.Tower, StructKind.Watch, StructKind.Jammer }; var empty = t.Slots.FirstOrDefault(s => s.Built == null);
            if (empty != null) { var k = plan.FirstOrDefault(p => t.Slots.Count(s => s.Built?.Kind == p) < plan.Count(q => q == p)); m.Build(at, empty, k); }
            else { var low = t.Slots.Select(s => s.Built).Concat(t.Gates).Where(s => s.Alive && s.Level < 3).OrderBy(s => s.Level).FirstOrDefault(); if (low != null) m.Improve(at, low); }
        }

        /// <summary>拠点にいるとき、よい装備を作って余りをチェストへしまう。</summary>
        private bool Shop(Team t)
        {
            if (m.Time < shopT) return false; var inside = Vec.Dist(f.Pos, t.SpawnPos) < 14; var loaded = f.Bag.Slots.Count >= 9 || f.Bag.Count(Items.Shard) >= 12;
            if (!inside && !loaded) return false; if (!inside) { if (Job == Order.Attack || Job == Order.Defend) return false; Go(t.SpawnPos); return true; }
            shopT = m.Time + 14;
            // 拾った装備のほうがよければ替える
            foreach (var s in f.Bag.Slots.ToList()) { var k = s.Def.Kind; var now = k == ItemKind.Melee ? f.Melee : k == ItemKind.Gun ? f.Gun : k == ItemKind.Armor ? f.Armor : s; if (s != now && (now == null || Worth(s) > Worth(now))) m.Equip(f, s); }
            for (var n = 0; n < 3; n++) Outfit(t);
            foreach (var s in f.Bag.Slots.ToList()) if (s.Def.Kind == ItemKind.Material || s.Def.Weapon || s.Def.Kind == ItemKind.Armor) f.Bag.MoveTo(t.Chest, s);
            return false;
        }
        private static readonly string[] melee = { "split", "virus", "glitch", "breaker" }, guns = { "ddos", "track", "cipher", "exploit" }, armor = { "armor", "vaccine", "armor", "vault" };
        private void Outfit(Team t)
        {
            var i = taste;
            if (f.Gun.Id == "pistol") m.Craft(f, guns[i]); else if (f.Armor == null) m.Craft(f, armor[i]); else if (f.Melee.Id == "sword") m.Craft(f, melee[(i + 1) % 4]); else if (t.Money > 350) m.Upgrade(f, f.Gun.Plus <= f.Melee.Plus ? f.Gun : f.Melee);
            if (f.Bag.Count("patch") < 2 && m.Teams[f.Team].Money > 60) m.Craft(f, "patch"); if (f.Bag.Count("antivirus") < 1 && t.Money > 160) m.Craft(f, "antivirus");
        }
        /// <summary>資金が余っていて装備が足りなければ、市場まで買いに行く。</summary>
        private bool Market(Team t)
        {
            var needs = f.Gun.Id == "pistol" || f.Melee.Id == "sword" || f.Armor == null; if (t.Money < 420 || !needs || Job == Order.Attack || Job == Order.Defend) return false;
            var s = m.Sites.First(x => x.Kind == SiteKind.Market); var d = Vec.Dist(s.Pos, f.Pos); if (d > 85) return false; if (d > 3.5f) { Go(s.Pos, true); return true; }
            var i = taste; string Pick(string[] a, int k) => Items.Get(a[k]).Special && s.Owner != f.Team ? a[0] : a[k];
            if (f.Gun.Id == "pistol") m.Buy(f, Pick(guns, i), s); if (f.Armor == null) m.Buy(f, armor[i], s); if (f.Melee.Id == "sword") m.Buy(f, Pick(melee, (i + 1) % 4), s);
            for (var n = 0; n < 8 && t.Money > 500; n++) m.Buy(f, Items.Shard, s); return false;
        }
        private static float Worth(Stack s) => (s.Def.Craftable ? s.Def.Money : 0) + s.Plus * 60;

        private void Collect()
        {
            if (packet == null || packet.Opened || packet.Leg >= packet.Route.Count - 1 || !m.Packets.Contains(packet) || (packet.Known[f.Team] && packet.Trap != null))
            {
                packet = null; var bd = 1e9f;
                foreach (var p in m.Packets)
                {
                    if (p.Age < 0 || p.Opened || (p.Trap != null && (p.Known[f.Team] || p.TrapTeam == f.Team)) || p.Pos.Length() < 14) continue;
                    var d = Vec.Dist(p.Pos, f.Pos) + (p.Kind == PacketKind.Normal ? 12 : 0) + (p.Kind == PacketKind.Info ? 10 : 0); if (m.Danger(p.Pos)) d += 40; foreach (var o in m.Teams[f.Team].Members) if (o != f && o.Brain?.packet == p) d += 60; if (d < bd) { bd = d; packet = p; }
                }
                hold = 0;
            }
            var box = m.Boxes.OrderBy(b => Vec.Dist(b.Pos, f.Pos)).FirstOrDefault(); if (box != null && Vec.Dist(box.Pos, f.Pos) < 22 && f.Bag.Slots.Count < 11) { Go(box.Pos); if (Vec.Dist(box.Pos, f.Pos) < 2.2f) { c.Aim = box.Pos; c.Interact = true; } return; }
            if (packet == null) { Capture(); return; }
            var dist = Vec.Dist(packet.Pos, f.Pos);
            // 罠を持っていれば、敵の拠点へ向かうパケット君に仕込む
            var trap = f.Bag.Count("phishing") > 0 ? "phishing" : f.Bag.Count("malware") > 0 ? "malware" : null; if (trap != null && dist < 3 && f.UseCool <= 0 && packet.Trap == null && !(packet.Dest >= 13 && (packet.Dest - 13) / 2 == f.Team)) { c.Use = trap; packet = null; return; }
            if (dist > 2.4f) { var ahead = packet.Pos + Vec.Dir(packet.Yaw) * packet.Speed * Math.Min(3, dist / 9); if (dist < 12 && m.World.Sees(f.Eye, packet.Pos + new Vector3(0, 1, 0), f.Team)) Steer(ahead, dist > 5); else Go(ahead, true); }
            else
            {
                c.Aim = packet.Pos; c.Move = Vec.Dir(packet.Yaw) * packet.Speed / 6.6f; hold += Match.Dt;
                // 名前が怪しいと気づけるかは腕前しだい
                var wary = packet.Trap != null && (packet.Id * 37 + f.Id * 11) % 100 < 20 + 65 * Skill; if (wary && !packet.Known[f.Team]) { if (f.Rest <= 0 || hold > 0.1f) c.Inspect = hold % 2 > 0.05f; } else c.Interact = hold % 3 > 0.05f;
                if (hold > 8) packet = null;
            }
        }

        private void Capture()
        {
            if (site == null || site.Owner == f.Team || repath < -4 || site.Lock > 6)
            {
                site = null; var bd = 1e9f; repath = 0;
                foreach (var s in m.Sites)
                {
                    if (s.Owner == f.Team || s.Lock > 6) continue; if (s.Kind == SiteKind.Center && m.Sites.Count(o => o.Owner == f.Team) < 2) continue;
                    var d = Vec.Dist(s.Pos, f.Pos) + (s.Kind == SiteKind.Center ? 25 : 0) - (s.Kind == SiteKind.Resource ? 12 : 0) + (s.Owner >= 0 ? 8 : 0); foreach (var o in m.Teams[f.Team].Members) if (o != f && o.Brain?.site == s) d += s.Kind == SiteKind.Center || s.Kind == SiteKind.Defense ? -10 : 45; if (d < bd) { bd = d; site = s; }
                }
                if (site == null) { if (packet == null && m.Packets.Count > 0) { Job = Order.Collect; } Go(m.Teams[f.Team].Base); return; }
            }
            var relay = site.Relays.Where(r => r.Team != f.Team).OrderBy(r => site.Kind == SiteKind.Comm ? r.Number * 1000 : Vec.Dist(r.Pos, f.Pos)).FirstOrDefault();
            if (site.Kind == SiteKind.Market) Work(site.Terminal, 2.2f); else if (relay != null) Work(relay.Pos, 2);
            else
            {
                var guard = site.Guards.FirstOrDefault(g => g.Alive && g.Team != f.Team); if (guard != null && Vec.Dist(f.Pos, guard.Pos) < 40) { Go(guard.Pos, true); return; }
                var ring = site.Pos + Vec.Dir(f.Id * 2.1f) * (site.Radius - (site.Kind == SiteKind.Center ? 4 : 5)); if (Vec.Dist(ring, f.Pos) > 2) Go(ring); else repath = Math.Max(repath, -3);
            }
        }
        private void Work(Vector3 p, float reach) { if (Vec.Dist(p, f.Pos) > reach) { Go(p, true); return; } c.Aim = p + new Vector3(0, 1, 0); hold += Match.Dt; c.Interact = hold % 7 > 0.05f; repath = Math.Max(repath, -1); }

        private void Defend(Team t)
        {
            var at = Threat(t); if (at.HasValue) { Go(at.Value, true); return; }
            var hurt = t.Gates.Concat(t.Slots.Where(s => s.Built != null).Select(s => s.Built)).FirstOrDefault(s => s.Hurt <= 0 && s.Hp < s.MaxHp * 0.7f); if (hurt != null && t.Money > 170) { if (Match.Reach(hurt, f.Pos) > 2) Go(hurt.Pos + (t.Base - hurt.Pos).Norm() * (hurt.Radius * 0.3f + 2)); else { c.Aim = hurt.Pos + new Vector3(0, 1, 0); hold += Match.Dt; c.Interact = hold % 5 > 0.05f; } return; }
            var post = t.Gates[(int)(m.Time / 20 + seat) % 2].Pos; var p = post + (t.Base - post).Norm() * 6; if (Vec.Dist(p, f.Pos) > 2.5f) Go(p); else c.Aim = post + new Vector3(0, 1, 0);
        }

        private void Assault(Team t)
        {
            if (t.Target < 0) { Collect(); return; } var e = m.Teams[t.Target]; if (!e.Alive) return; var pos = f.Pos;
            // 近い設備から壊す：門 → 塔 → 拠点サーバー
            wall = null; var bd = 1e9f;
            foreach (var s in m.Structures) { if (!s.Alive || s.Side != e.Index || s.Site != null) continue; if (s.Kind == StructKind.Gate && s.Off > 0) continue; var d = Match.Reach(s, pos); var lim = s.Kind == StructKind.Core ? 24 : s.Kind == StructKind.Tower ? 15 : s.Kind == StructKind.Gate ? 14 : 7; if (d > lim || !Layout.InsideBase(e.Index, pos) && s.Kind != StructKind.Gate && s.Kind != StructKind.Tower) continue; if (!Clear(s)) continue; var v = d - (s.Kind == StructKind.Core ? 14 : 0); if (v < bd) { bd = v; wall = s; } }
            if (wall != null)
            {
                var d = Match.Reach(wall, pos); var close = f.Melee.Def.Damage * f.Melee.Def.Rate * f.Melee.Def.Vs > f.Gun.Def.Damage * f.Gun.Def.Rate * f.Gun.Def.Vs * 0.8f && wall.Kind != StructKind.Tower; if (f.Active != (close ? 0 : 1)) c.Weapon = close ? 0 : 1; var dir = (wall.Pos - pos).Flat().Norm();
                if (d > (close ? 1.8f : 9)) c.Move = Avoid(dir); else if (!close) c.Move = Avoid(Vector3.Cross(Vector3.UnitY, dir) * (float)Math.Sin(m.Time + f.Id) * 0.7f);
                c.Aim = wall.Pos + new Vector3(0, wall.Kind == StructKind.Tower ? 3 : 1.4f, 0); if (!close || d < 2.6f) c.Attack = true; return;
            }
            // 仲間がそろうまで、敵の門の手前で待つ
            var gate = e.Gates.OrderBy(g => Vec.Dist(g.Pos, t.Base)).First(); var outside = gate.Pos + (gate.Pos - e.Base).Norm() * 24; if (!Layout.InsideBase(e.Index, pos, 6) && Vec.Dist(pos, outside) < 12) { var mates = t.Members.Count(o => o.Alive && Vec.Dist(o.Pos, pos) < 22); if (mates < Math.Min(3, m.Set.Size - 1) && (avoidT > 0 || avoidT < -18)) { if (avoidT < -18) avoidT = 9; c.Aim = gate.Pos; return; } }
            Go(e.Core.Pos + (e.Base - e.Core.Pos).Norm() * 8);
        }
        private bool Clear(Structure s) { var hit = m.World.Ray(f.Eye, s.Pos + new Vector3(0, s.Kind == StructKind.Tower ? 3 : 1.4f, 0), f.Team, out var t); return hit == null ? t > 0.95f : hit.Owner == s; }

        private void GuardAct()
        {
            if (foe != null && Vec.Dist(f.Pos, f.Home) < 24 && Fight()) return; foe = null;
            if (Vec.Dist(f.Pos, f.Home) > 3) Go(f.Home); else { var p = f.Home + Vec.Dir(m.Time * 0.3f + f.Id) * 6; c.Aim = p + new Vector3(0, 1, 0); if (f.Hp < f.MaxHp) f.Hp += 6 * Match.Dt; }
        }

        // ───────── 歩く ─────────
        private void Go(Vector3 to, bool run = false)
        {
            if (Vec.Dist(to, goal) > 5 || (path.Count == 0 && Vec.Dist(to, f.Pos) > 2.5f && repath <= 0) || repath < -3) { path = m.Nav.Find(f.Pos, to); goal = to; repath = 1 + m.Rand(0, 0.5f); }
            while (path.Count > 0 && Vec.Dist(path[0], f.Pos) < (path.Count > 1 ? 1.6f : 1)) path.RemoveAt(0);
            var next = path.Count > 0 ? path[0] : to; if (Vec.Dist(next, f.Pos) < 0.6f) return;
            // 敵の門が道をふさいでいたら壊す
            foreach (var s in m.Structures) if (s.Kind == StructKind.Gate && s.Alive && s.Team != f.Team && s.Off <= 0 && Match.Reach(s, f.Pos) < 3 && Vector3.Dot((s.Pos - f.Pos).Flat().Norm(), (next - f.Pos).Flat().Norm()) > 0.2f) { c.Aim = s.Pos + new Vector3(0, 1.4f, 0); if (f.Active != 0) c.Weapon = 0; c.Attack = true; if (Match.Reach(s, f.Pos) > 1.6f) c.Move = (s.Pos - f.Pos).Flat().Norm(); return; }
            Steer(next, run || Vec.Dist(f.Pos, to) > 14);
        }
        private void Steer(Vector3 p, bool run)
        {
            var d = (p - f.Pos).Flat().Norm(); c.Move = unstick > 0 ? Vec.Turn(d, strafe >= 0 ? 1.3f : -1.3f) : Avoid(d); c.Run = run && f.Stamina > 25; c.Aim = f.Eye + d * 10;
            stuck += Match.Dt; if (stuck < 0.7f) return; stuck = 0; if (Vec.Dist(last, f.Pos) < 0.7f) { c.Jump = true; path.Clear(); repath = 0; unstick = 0.6f; strafe = m.Rnd.Next(2) * 2 - 1; } last = f.Pos;
        }
        /// <summary>すぐ前が壁なら、開いている向きへ曲げる。</summary>
        private Vector3 Avoid(Vector3 d)
        {
            if (d.LengthSquared() < 0.01f) return d; var a = f.Pos + new Vector3(0, 0.8f, 0);
            foreach (var k in new[] { 0f, 0.5f, -0.5f, 1f, -1f, 1.6f, -1.6f }) { var v = Vec.Turn(d, k * (strafe < 0 ? -1 : 1)); m.World.Ray(a, a + v * 1.8f, f.Team, out var t); if (t >= 0.999f) return v; }
            return d;
        }
    }
}
