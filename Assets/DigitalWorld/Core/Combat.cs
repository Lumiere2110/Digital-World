using System;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    public sealed partial class Match
    {
        private static bool Protected(Fighter f) => f.Immune > 0 || Wears(f, "vaccine") || f.Safe > 0;
        private void Reload(Fighter f) { if (f.Reloading <= 0 && f.Active == 1 && f.Ammo < f.Gun.Def.Mag) { f.Reloading = f.Gun.Def.Reload; Say(Ev.Reload, f.Pos, f); } }

        private void Attack(Fighter f)
        {
            if (f.Cool > 0 || f.Reloading > 0 || f.Strike > 0) return;
            var w = f.Hand; var d = w.Def; var pace = d.Rate * (f.Boost > 0 ? 1.3f : 1) * f.Slow; f.Safe = 0;
            if (f.Active == 0) { f.Cool = 1 / pace; f.Strike = 0.13f; f.Swing = 0.34f; f.Combo++; Say(Ev.Swing, f.Chest, f); return; }
            if (f.Ammo <= 0) { Reload(f); return; }
            if (!(Rules.Ammo && f.Human)) f.Ammo--; f.Cool = 1 / pace;
            var from = f.Eye + Vec.Dir(f.Yaw) * 0.5f; var dir = (f.Cmd.Aim - from).Norm(); if (Vector3.Dot(dir, (f.Cmd.Aim - f.Eye).Norm()) < 0.3f) dir = (f.Cmd.Aim - f.Eye).Norm();
            // 壁に銃口がめり込んでいるときは、体の中心から撃つ
            if (!World.Sees(f.Eye, from, f.Team)) from = f.Eye;
            Fire(f, w, from, Spread(dir, d.Spread * (f.Aiming ? 0.4f : 1) + (f.Glitch > 0 ? 4 : 0)), d.Damage);
            Say(Ev.Shoot, from, f, null, -1, d.Id);
            if (f.Ammo == 0) Reload(f);
        }
        private Vector3 Spread(Vector3 d, float deg)
        {
            var a = Rand(0, 6.283f); var k = (float)Math.Tan(deg * Math.PI / 180) * (float)Math.Sqrt(Rnd.NextDouble()); var right = Vector3.Cross(Vector3.UnitY, d).Norm(); var up = Vector3.Cross(d, right);
            return (d + right * k * (float)Math.Cos(a) + up * k * (float)Math.Sin(a)).Norm();
        }
        private void Fire(Fighter f, Stack w, Vector3 from, Vector3 dir, float damage) =>
            Shots.Add(new Shot { Id = ids++, Team = f.Team, By = f, Pos = from, Prev = from, Vel = dir * w.Def.Speed, Life = (w.Def.Kind == ItemKind.Melee ? 14 : w.Def.Range) / w.Def.Speed, Damage = damage * (1 + 0.12f * w.Plus), Def = w.Def, Special = f.Jam <= 0, Plus = w.Plus });

        /// <summary>剣の当たり判定：正面の扇形。</summary>
        private void Strike(Fighter f)
        {
            var w = f.Melee; var d = w.Def; var dir = Vec.Dir(f.Yaw); var hit = false; var damage = d.Damage * (1 + 0.12f * w.Plus);
            foreach (var o in Fighters)
            {
                if (!o.Alive || o.Team == f.Team || Math.Abs(o.Pos.Y - f.Pos.Y) > 2) continue; var v = (o.Pos - f.Pos).Flat(); var l = v.Length();
                if (l > d.Range + 0.4f || (l > 0.9f && Vector3.Dot(v / l, dir) < 0.35f) || !World.Sees(f.Eye, o.Eye, f.Team)) continue;
                Harm(o, damage, f, d); hit = true;
            }
            foreach (var s in Structures) if (s.Alive && s.Side != f.Team && Reach(s, f.Pos) < d.Range - 0.4f && Vector3.Dot((s.Pos - f.Pos).Flat().Norm(), dir) > (s.Kind == StructKind.Gate ? -0.2f : 0.2f)) { Wreck(s, damage * d.Vs, f); hit = true; }
            if (d.Pellets > 1) for (var i = 0; i < d.Pellets; i++) Fire(f, w, f.Chest + dir * 0.6f, Vec.Turn(new Vector3(dir.X, (float)Math.Tan(Vec.Clamp(f.Pitch, -0.4f, 0.6f)), dir.Z).Norm(), (i - (d.Pellets - 1) / 2f) * 0.2f), d.Damage * 0.55f);
            if (hit) f.Combat = 6;
        }
        /// <summary>設備の表面までの距離。</summary>
        public static float Reach(Structure s, Vector3 p)
        {
            if (s.Body == null || s.Body.Round) return Vec.Dist(s.Pos, p) - s.Radius;
            float x = Math.Max(0, Math.Abs(p.X - s.Pos.X) - s.Body.Hx), z = Math.Max(0, Math.Abs(p.Z - s.Pos.Z) - s.Body.Hz); return (float)Math.Sqrt(x * x + z * z);
        }

        /// <summary>人へのダメージ。def は武器（感染などの継続ダメージでは null）。</summary>
        public void Harm(Fighter f, float amount, Fighter by, ItemDef def, bool silent = false, bool special = true)
        {
            if (Rules.God && f.Human) return;
            if (!f.Alive || (f.Safe > 0 && !silent) || (f.DodgeT > 0.05f && !silent)) return;
            if (by != null && by.Jam > 0) special = false;
            var element = def?.Element ?? Element.Physical;
            if (f.Guarding && by != null && !silent && Vector3.Dot((by.Pos - f.Pos).Flat().Norm(), Vec.Dir(f.Yaw)) > 0.3f)
            {
                f.Stamina = Math.Max(0, f.Stamina - amount * 0.7f); amount *= 0.25f; special = false; Say(Ev.Block, f.Chest, f, by);
            }
            if (f.Armor != null && f.NoArmor <= 0 && element != Element.Cipher) amount *= 1 - f.Armor.Def.Reduce;
            f.Hp -= amount; if (by != null) { by.Damage += amount; f.LastHit = by; }
            if (!silent) { f.Hurt = 0.35f; f.Combat = 6; if (by != null) by.Combat = 6; if (f.Channel != null && f.Channel.Kind != TargetKind.Packet) f.ChannelTime = 0; Say(Ev.Hit, f.Chest, by, f, -1, def?.Id, null, amount); f.Brain?.Alarm(by); }
            if (special && f.Hp > 0) Afflict(f, element, by);
            if (f.Hp <= 0) Kill(f, by ?? f.LastHit);
        }

        private void Afflict(Fighter f, Element e, Fighter by)
        {
            if (e == Element.Track) { if (by != null && by.Team >= 0) f.Seen[by.Team] = 8; return; }
            if (e == Element.Intrude) { f.NoArmor = 5; return; }
            if (Protected(f)) return;
            if (e == Element.Infect) { f.Infect = 5; f.InfectBy = by; } else if (e == Element.Glitch) f.Glitch = 3.5f; else if (e == Element.Overload) f.Load = Math.Min(1, f.Load + 0.085f);
        }

        public void Wreck(Structure s, float amount, Fighter by)
        {
            if (!s.Alive || (by != null && s.Side == by.Team) || (Rules.CoreSafe && s.Kind == StructKind.Core)) return;
            amount *= Decay; s.Hp -= amount; s.Hurt = 8; if (by != null) { by.Damage += amount * 0.5f; if (s.Kind == StructKind.Core && by.Team >= 0) Teams[by.Team].Dealt += amount; }
            Say(Ev.Spark, s.Top, by, null, s.Team, null, s, amount);
            if (s.Alive) return;
            s.Hp = 0; Say(Ev.Broken, s.Pos, by, null, s.Team, null, s); if (by != null && by.Team >= 0 && s.Kind != StructKind.Core) Teams[by.Team].Money += 60;
            if (s.Team >= 0 && s.Slot >= 0) Teams[s.Team].Slots[s.Slot].Built = null;
        }

        private void Kill(Fighter f, Fighter by)
        {
            f.Alive = false; f.Hp = 0; f.Deaths++; f.Channel = null; f.ChannelTime = 0; if (by != null && by.Team == f.Team) by = null;
            if (f.Guard) { f.Respawn = 0.5f; if (by != null && by.Team >= 0) Teams[by.Team].Money += f.Boss ? 80 : 25; Say(Ev.Kill, f.Chest, by, f); return; }
            f.Respawn = Rules.Respawn >= 0 ? Rules.Respawn : Math.Min(10, 5 + Time / 150);
            if (by != null && by.Team >= 0) { by.Kills++; by.Streak++; var t = Teams[by.Team]; t.Kills++; t.Money += f.Bounty ? 90 : 20; }
            Say(Ev.Kill, f.Chest, by, f, -1, f.Bounty ? "賞金首" : null);
            Drop(f); f.Streak = 0;
        }

        // ───────── 倒されたときの持ち物 ─────────
        public bool Danger(Vector3 p) => p.Flat().Length() < 22;
        public DropRule Rule(Fighter f, out string why)
        {
            if (Rules.Drop >= 0) { why = "練習のルール"; return (DropRule)Rules.Drop; }
            if (f.Backup) { why = "データバックアップ"; return DropRule.Keep; }
            if (f.Armor != null && f.Armor.Id == "vault") { why = "暗号化ストレージ"; return DropRule.Keep; }
            if (f.Corrupt > 0) { why = "データ破損"; return DropRule.All; }
            if (f.Bounty) { why = "賞金首"; return DropRule.All; }
            if (Danger(f.Pos)) { why = "危険区域"; return DropRule.All; }
            why = "通常"; return DropRule.Half;
        }
        private void Drop(Fighter f)
        {
            var rule = Rule(f, out _); f.Backup = false; if (rule == DropRule.Keep) return;
            var box = new DropBox { Id = ids++, Pos = f.Pos.Flat(), From = f.Name };
            if (rule == DropRule.All)
            {
                box.Items.AddRange(f.Bag.Slots); f.Bag.Slots.Clear();
                if (f.Melee.Id != "sword") { box.Items.Add(f.Melee); f.Melee = new Stack("sword"); } if (f.Gun.Id != "pistol") { box.Items.Add(f.Gun); f.Gun = new Stack("pistol"); } if (f.Armor != null) { box.Items.Add(f.Armor); f.Armor = null; }
            }
            else
                foreach (var s in f.Bag.Slots.ToList())
                {
                    if (s.Def.Kind == ItemKind.Material) { var n = (s.Count + 1) / 2; box.Items.Add(new Stack(s.Id, n)); f.Bag.Remove(s.Id, n); }
                    else if (Rnd.Next(2) == 0) { box.Items.Add(s); f.Bag.Slots.Remove(s); }
                }
            if (box.Items.Count > 0) Boxes.Add(box);
        }

        // ───────── 弾 ─────────
        private void StepShots()
        {
            foreach (var s in Shots)
            {
                s.Prev = s.Pos; if (s.Grenade) s.Vel.Y -= 16 * Dt; var next = s.Pos + s.Vel * Dt; var cipher = s.Def.Element == Element.Cipher;
                var solid = World.Ray(s.Pos, next, s.Team, out var t, cipher); Fighter who = null;
                if (!s.Grenade) foreach (var f in Fighters)
                    {
                        if (!f.Alive || f.Team == s.Team || f.DodgeT > 0.05f) continue; var k = Near(s.Pos, next, f.Pos + new Vector3(0, 0.9f, 0), 0.62f, 0.95f);
                        if (k < t) { t = k; who = f; }
                    }
                s.Pos += (next - s.Pos) * t; s.Life -= Dt;
                if (t < 1 || s.Life <= 0)
                {
                    s.Dead = true;
                    if (s.Grenade) Burst(s);
                    else if (s.Def.Splash > 0) { if (t < 1) Explode(s, solid?.Owner); }
                    else if (who != null) Harm(who, s.Damage, s.By, s.Def, false, s.Special);
                    else if (solid?.Owner != null) { if (solid.Owner.Side != s.Team) Wreck(solid.Owner, s.Damage * s.Def.Vs, s.By); }
                    else if (t < 1) Say(Ev.Spark, s.Pos, null, null, s.Team);
                }
            }
            Shots.RemoveAll(s => s.Dead);
        }
        /// <summary>線分が、縦に長い楕円体に当たる割合。</summary>
        public static float Near(Vector3 a, Vector3 b, Vector3 c, float r, float h)
        {
            var k = new Vector3(1 / r, 1 / h, 1 / r); var o = (a - c) * k; var d = (b - a) * k; float A = Vector3.Dot(d, d), B = Vector3.Dot(o, d), K = Vector3.Dot(o, o) - 1;
            if (K <= 0) return 0; if (A < 1e-9f) return 2; var q = B * B - A * K; if (q < 0) return 2; var t = (-B - (float)Math.Sqrt(q)) / A; return t >= 0 && t <= 1 ? t : 2;
        }
        private void Explode(Shot s, Structure direct)
        {
            Say(Ev.Boom, s.Pos, s.By, null, s.Team, null, null, s.Def.Splash);
            foreach (var f in Fighters.ToList()) { if (!f.Alive || f.Team == s.Team) continue; var d = (f.Chest - s.Pos).Length(); if (d < s.Def.Splash && World.Sees(s.Pos - s.Vel.Norm() * 0.3f, f.Chest, s.Team)) Harm(f, s.Damage * (1 - 0.5f * d / s.Def.Splash), s.By, s.Def, false, s.Special); }
            foreach (var x in Structures.ToList()) if (x.Alive && x.Side != s.Team && (x == direct || Reach(x, s.Pos) < s.Def.Splash * 0.6f)) Wreck(x, s.Damage * s.Def.Vs * (x == direct ? 1 : 0.5f), s.By);
        }
        private void Burst(Shot s)
        {
            Say(Ev.Boom, s.Pos, s.By, null, s.Team, "jammer", null, 7);
            foreach (var f in Fighters) if (f.Alive && f.Team != s.Team && (f.Pos - s.Pos).Length() < 7.5f && !Protected(f)) { f.Jam = 7; f.Channel = null; Say(Ev.Info, f.Pos, f, null, -1, "通信を妨害された"); f.Brain?.Alarm(s.By); }
            foreach (var x in Structures) if (x.Alive && x.Side != s.Team && x.Kind != StructKind.Core && x.Kind != StructKind.Gate && Reach(x, s.Pos) < 7) x.Off = Math.Max(x.Off, 6);
        }
        /// <summary>設備が撃つ弾。</summary>
        public static readonly ItemDef TowerShot = new ItemDef { Id = "tower", Name = "防衛タワー", Kind = ItemKind.Gun, Speed = 70, Range = 45 };

        // ───────── アイテムを使う ─────────
        public bool Use(Fighter f, string id)
        {
            if (!f.Alive || f.UseCool > 0 || f.Bag.Count(id) == 0) return false; var d = Items.Get(id); var team = TeamOf(f);
            switch (id)
            {
                case "patch": if (f.Hp >= f.MaxHp) return Deny(f, "HPは満タン"); f.Hp = Math.Min(f.MaxHp, f.Hp + 55); Say(Ev.Heal, f.Pos, f); break;
                case "antivirus": f.Infect = f.Glitch = f.Load = f.Jam = f.Corrupt = 0; f.Immune = 12; Say(Ev.Heal, f.Pos, f); break;
                case "boost": f.Boost = 10; Say(Ev.Use, f.Pos, f); break;
                case "backup": if (f.Backup) return Deny(f, "すでに有効"); f.Backup = true; Say(Ev.Use, f.Pos, f); break;
                case "scanner":
                    foreach (var o in Fighters) if (o.Alive && o.Team != f.Team && Vec.Dist(o.Pos, f.Pos) < 45) o.Seen[f.Team] = Math.Max(o.Seen[f.Team], 8);
                    foreach (var p in Packets) if (Vec.Dist(p.Pos, f.Pos) < 45) p.Known[f.Team] = true; foreach (var m in Mines) if (Vec.Dist(m.Pos, f.Pos) < 45) m.Known[f.Team] = true;
                    Say(Ev.Use, f.Pos, f, null, -1, "scan"); break;
                case "jammer": { var v = (f.Cmd.Aim - f.Eye).Norm() * 19 + new Vector3(0, 4.5f, 0); Shots.Add(new Shot { Id = ids++, Team = f.Team, By = f, Pos = f.Eye, Prev = f.Eye, Vel = v, Life = 2.5f, Def = d, Grenade = true }); Say(Ev.Swing, f.Chest, f); break; }
                case "decoy": Decoys.Add(new Decoy { Id = ids++, Team = f.Team, Pos = f.Pos, Seed = Rand(0, 9) }); Say(Ev.Use, f.Pos, f); break;
                case "mine": Mines.Add(new Mine { Id = ids++, Team = f.Team, Pos = f.Pos.Flat() }); Say(Ev.Plant, f.Pos, f, null, -1, d.Name); break;
                case "phishing": case "malware":
                    var pk = Packets.Where(p => p.Age > 0 && !p.Opened && p.Trap == null && Vec.Dist(p.Pos, f.Pos) < 4).OrderBy(p => Vec.Dist(p.Pos, f.Pos)).FirstOrDefault(); if (pk == null) return Deny(f, "近くのパケット君に仕込む");
                    pk.Trap = id; pk.TrapTeam = f.Team; pk.Known[f.Team] = true; Say(Ev.Plant, pk.Pos, f, null, -1, d.Name, pk); break;
                default: return false;
            }
            f.Bag.Remove(id, 1); f.UseCool = 0.6f; return true;
        }
        private bool Deny(Fighter f, string why) { if (f.Human) Say(Ev.Deny, f.Pos, f, null, -1, why); f.UseCool = 0.3f; return false; }

        private void StepThings()
        {
            foreach (var b in Boxes) b.Life -= Dt; Boxes.RemoveAll(b => b.Life <= 0 || b.Items.Count == 0);
            foreach (var d in Decoys) d.Time -= Dt; Decoys.RemoveAll(d => d.Time <= 0);
            Mine boom = null;
            foreach (var m in Mines)
            {
                if ((m.Arm -= Dt) > 0) continue;
                foreach (var f in Fighters) if (f.Alive && f.Team != m.Team && f.Pos.Y < 0.6f && Vec.Dist(f.Pos, m.Pos) < 1.7f) { boom = m; break; }
                if (boom != null) break;
            }
            if (boom != null)
            {
                Mines.Remove(boom); Say(Ev.Boom, boom.Pos, null, null, boom.Team, null, null, 3.5f); var owner = Teams[boom.Team].Members.FirstOrDefault();
                foreach (var f in Fighters.ToList()) if (f.Alive && f.Team != boom.Team && Vec.Dist(f.Pos, boom.Pos) < 3.5f) { if (!Protected(f)) f.Glitch = 4; if (f.Team >= 0) Say(Ev.Trap, f.Pos, f, null, -1, "トラップデータを踏んだ"); Harm(f, 40, owner, null); }
            }
            foreach (var s in Map.Spawns)
            {
                if (s.Item == null) { if ((s.Time -= Dt) <= 0) { var r = Rnd.Next(10); s.Item = r < 4 ? new Stack(Items.Shard, 3) : r < 5 ? new Stack(Items.Crystal) : new Stack(new[] { "patch", "patch", "antivirus", "boost", "jammer" }[r - 5]); } continue; }
                foreach (var f in Fighters) if (f.Alive && !f.Guard && Vec.Dist(f.Pos, s.Pos) < 1.5f) { var left = f.Bag.Add(s.Item.Id, s.Item.Count); if (left == s.Item.Count) continue; Say(Ev.Pickup, s.Pos, f, null, -1, s.Item.Label); s.Item = null; s.Time = 40; break; }
            }
        }
    }
}
