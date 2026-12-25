using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    public sealed class MatchSettings
    {
        public int Teams = 2, Size = 5, Seed = 1, Difficulty = 1; public float Minutes = 15; public bool Human = true; public int Seat; public string PlayerName = "あなた";
        /// <summary>オンライン対戦の参加者。null なら1人用（Human と Seat を使う）。空いた席は CPU が埋める。</summary>
        public List<NetPlayer> Players; public int You;
    }
    public sealed class NetPlayer { public int Id, Team, Seat; public string Name; }

    /// <summary>練習とチュートリアルで、試合中に変えられるルール。既定値はふつうの試合。</summary>
    public sealed class Rules
    {
        public bool Still;          // CPU が動かない
        public bool Calm;           // 設備が攻撃しない
        public bool God;            // 人間はダメージを受けない
        public bool Ammo;           // 人間の弾が減らない
        public bool Free;           // 人間の製作・設備・買い物が無料
        public bool NoLimit;        // 時間切れにならない
        public bool CoreSafe;       // 拠点サーバーが壊れない
        public bool FastCapture;    // 占領が4倍速い
        public int Drop = -1;       // 倒されたときの DropRule（-1＝ふつう）
        public float Respawn = -1;  // 復活までの秒（-1＝ふつう）
    }

    /// <summary>1試合ぶんの状態と規則。Tick を毎秒60回呼ぶ。描画・音・キー入力のことは知らない。</summary>
    public sealed partial class Match
    {
        public const float Dt = 1f / 60, R = 0.45f;
        public static readonly string[] TeamNames = { "シアン", "マゼンタ", "アンバー", "グリーン" };
        private static readonly string[] Names = { "ピコ", "ナノ", "テラ", "ギガ", "ルート", "ノード", "ビット", "エコー", "プロキシ", "ソケット", "カーネル", "スレッド", "クエリ", "バイト", "ハッシュ", "トークン", "キャッシュ", "シェル", "パス", "ポート" };

        public readonly MatchSettings Set; public readonly Rules Rules = new Rules(); public readonly Layout Map; public readonly World World; public readonly Nav Nav; public readonly Random Rnd;
        public readonly List<Team> Teams = new List<Team>(); public readonly List<Fighter> Fighters = new List<Fighter>(); public readonly List<Structure> Structures = new List<Structure>();
        public readonly List<Packet> Packets = new List<Packet>(); public readonly List<DropBox> Boxes = new List<DropBox>(); public readonly List<Mine> Mines = new List<Mine>(); public readonly List<Decoy> Decoys = new List<Decoy>(); public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<GameEvent> Events = new List<GameEvent>();      // 描画側が読んで空にする
        public List<Site> Sites => Map.Sites;
        public float Time; public int Frame; public bool Over; public int Winner = -1; public string Reason = "";
        public Fighter Player; private int ids = 1;
        public float Limit => Set.Minutes * 60;

        public Match(MatchSettings set)
        {
            Set = set; Rnd = new Random(set.Seed * 7919 + 13); Map = new Layout(set.Seed); World = Map.World;
            for (var t = 0; t < set.Teams; t++) AddTeam(t);
            foreach (var s in Sites) SetupSite(s);
            foreach (var s in Map.Spawns) { }
            Nav = new Nav(World);
            var names = Names.OrderBy(_ => Rnd.Next()).ToList(); var n = 0;
            foreach (var t in Teams) for (var i = 0; i < set.Size; i++)
                {
                    var guest = set.Players?.Find(p => p.Team == t.Index && p.Seat == i); var human = set.Players != null ? guest != null : set.Human && t.Index == set.Seat && i == 0;
                    var f = new Fighter { Id = ids++, Team = t.Index, Human = human, Name = guest != null ? guest.Name : human ? set.PlayerName : names[n++ % names.Count], Owner = guest?.Id ?? 0 };
                    f.Bag.Add("patch", 2); f.Bag.Add(human ? "scanner" : "antivirus"); f.Brain = human ? null : new Brain(this, f, i);
                    Fighters.Add(f); t.Members.Add(f); Place(f, SpawnAt(t, i)); if (guest != null ? guest.Id == set.You : human) Player = f;
                }
            for (var i = 0; i < 9; i++) SpawnTrain(true);
        }

        public float Rand(float a = 0, float b = 1) => a + (b - a) * (float)Rnd.NextDouble();
        public void Say(Ev k, Vector3 pos, Fighter who = null, Fighter other = null, int team = -1, string text = null, object o = null, float value = 0) => Events.Add(new GameEvent { Kind = k, Pos = pos, Who = who, Other = other, Team = who != null && team < 0 ? who.Team : team, Text = text, Ref = o, Value = value });

        private void AddTeam(int i)
        {
            Vector3 P(float u, float v) => Layout.InBase(i, u, v);
            var t = new Team { Index = i, Name = TeamNames[i], Base = P(0, 0), ChestPos = P(-17, 4), BenchPos = P(4, -17), PortalPos = P(-17, 13), SpawnPos = P(3, 3) }; Teams.Add(t);
            t.Core = AddStructure(StructKind.Core, i, P(-9, -9), 5.5f, 15, 3000);
            for (var g = 0; g < 2; g++) t.Gates.Add(AddStructure(StructKind.Gate, i, g == 0 ? P(22, 0) : P(0, 22), 4, 5.4f, 900, g == 0));
            World.Box(t.ChestPos.X, t.ChestPos.Z, 1.6f, 1.6f, 1.2f, "chest"); World.Box(t.BenchPos.X, t.BenchPos.Z, 2.6f, 1.6f, 1.1f, "bench");
            var at = new[] { P(15, 8), P(8, 15), P(15, -8), P(-8, 15), P(13, -17), P(-1, -4) + (P(12, 12) - P(-1, -4)) };
            for (var s = 0; s < at.Length; s++) t.Slots.Add(new Slot { Index = s, Pos = at[s] });
            Build(t, t.Slots[0], StructKind.Tower);
            if (Squeezed(t)) { t.Money += 300; Build(t, t.Slots[1], StructKind.Tower); Build(t, t.Slots[2], StructKind.Repair); Build(t, t.Slots[3], StructKind.Barracks); }
        }

        private Structure AddStructure(StructKind k, int team, Vector3 pos, float r, float h, float hp, bool alongZ = false)
        {
            var s = new Structure { Id = ids++, Kind = k, Team = team, Pos = pos, Radius = r, Height = h, Hp = hp, MaxHp = hp };
            s.Body = World.Add(k == StructKind.Gate ? new Solid { C = pos, Hx = alongZ ? 0.7f : 4, Hz = alongZ ? 4 : 0.7f, Top = h + 1, Owner = s } : new Solid { C = pos, Hx = r, Top = h, Round = true, Owner = s });
            s.Yaw = alongZ ? (float)Math.PI / 2 : 0; Structures.Add(s); return s;
        }

        private Vector3 SpawnAt(Team t, int i) => t.SpawnPos + Vec.Dir(i * 1.26f) * 2.4f;
        private void Place(Fighter f, Vector3 p) { f.Pos = f.Prev = p; f.Vel = Vector3.Zero; f.Yaw = f.PrevYaw = (-p).Flat().Yaw(); f.Safe = 3; f.Cmd.Aim = p + Vec.Dir(f.Yaw) * 10 + new Vector3(0, 1, 0); }
        public bool Foe(int a, int b) => a != b;
        public Team TeamOf(Fighter f) => f.Team >= 0 ? Teams[f.Team] : null;
        public static bool Wears(Fighter f, string id) => f.Armor != null && f.NoArmor <= 0 && f.Armor.Id == id;
        public Site Owned(int team, SiteKind k) => team < 0 ? null : Sites.FirstOrDefault(s => s.Kind == k && s.Owner == team);

        // ───────── 1歩 ─────────
        public void Tick()
        {
            if (Over) return;
            Time += Dt; Frame++;
            for (var i = 0; i < Fighters.Count; i++) { var f = Fighters[i]; f.Prev = f.Pos; f.PrevYaw = f.Yaw; if (f.Alive) { if (f.Brain != null) { if (Rules.Still) f.Cmd.Clear(); else f.Brain.Think(); } if (f.Owner > 0) f.Ack++; Step(f); } else if (!f.Guard) Dead(f); }
            Fighters.RemoveAll(f => f.Guard && !f.Alive && (f.Respawn -= Dt) < 0);
            StepShots(); StepStructures(); StepSites(); StepPackets(); StepThings();
            foreach (var t in Teams) if (t.Alive) StepTeam(t);
            Judge();
        }

        private void Dead(Fighter f)
        {
            if (f.Team < 0 || !Teams[f.Team].Alive) return;
            if ((f.Respawn -= Dt) > 0) return;
            f.Alive = true; f.Hp = f.MaxHp; f.Stamina = 100; f.Infect = f.Glitch = f.Load = f.Jam = f.Corrupt = f.Boost = f.NoArmor = f.Reloading = f.Cool = f.Strike = 0; f.Immune = 0; f.Vel = Vector3.Zero; f.LastHit = null;
            Array.Clear(f.Seen, 0, 4); f.Ammo = f.Gun.Def.Mag;
            Place(f, SpawnAt(Teams[f.Team], f.Id % 5)); f.Brain?.Reset(); Say(Ev.Respawn, f.Pos, f);
        }

        private static void Down(ref float v) { if (v > 0) v = Math.Max(0, v - Dt); }

        /// <summary>時間で減るもの。通信の受け手側でも同じように進める。</summary>
        private void Timers(Fighter f)
        {
            Down(ref f.Cool); Down(ref f.DodgeCool); Down(ref f.Hurt); Down(ref f.UseCool); Down(ref f.Glitch); Down(ref f.Jam); Down(ref f.Corrupt); Down(ref f.Boost); Down(ref f.Immune); Down(ref f.Safe); Down(ref f.NoArmor); Down(ref f.Combat); Down(ref f.Swing);
            f.Load = Math.Max(0, f.Load - 0.16f * Dt); for (var i = 0; i < 4; i++) Down(ref f.Seen[i]);
        }

        private void Step(Fighter f)
        {
            Timers(f);
            if (f.Infect > 0)
            {
                Down(ref f.Infect); Harm(f, 5 * Dt, f.InfectBy, null, true); if (!f.Alive) return;
                if (Frame % 60 == f.Id % 60 && f.Infect > 1.2f) foreach (var o in Fighters) if (o != f && o.Alive && o.Team == f.Team && o.Infect <= 0 && Vec.Dist(o.Pos, f.Pos) < 3.5f && !Protected(o)) { o.Infect = f.Infect - 1; o.InfectBy = f.InfectBy; Say(Ev.Info, o.Pos, o, null, -1, "感染がうつった"); }
            }
            if (f.Combat <= 0 && f.Hp < f.MaxHp) f.Hp = Math.Min(f.MaxHp, f.Hp + 4 * Dt);
            Motion(f); var c = f.Cmd;
            if (f.Reloading > 0 && (f.Reloading -= Dt * (f.Boost > 0 ? 1.25f : 1)) <= 0) { f.Reloading = 0; f.Ammo = f.Gun.Def.Mag; }
            if (c.Reload) Reload(f);
            if (f.Strike > 0 && (f.Strike -= Dt) <= 0) Strike(f);
            if (c.Attack && !f.Guarding && f.DodgeT <= 0) Attack(f);
            if (c.Use != null) Use(f, c.Use);
            Interact(f, c.Interact, c.Inspect);
            c.Jump = c.Dodge = c.Reload = false; c.Weapon = -1; c.Use = null;      // 押した瞬間だけの操作
        }

        /// <summary>持ちかえ・構え・移動・向き。オンラインでは、自分の分を手元でも先に動かす。</summary>
        private void Motion(Fighter f)
        {
            var c = f.Cmd;
            if (c.Weapon >= 0 && c.Weapon != f.Active) { f.Active = c.Weapon; f.Reloading = 0; f.Cool = Math.Max(f.Cool, 0.22f); f.Strike = 0; }
            var melee = f.Active == 0; f.Guarding = melee && c.Alt && f.Stamina > 2 && f.DodgeT <= 0 && f.Strike <= 0; f.Aiming = !melee && c.Alt;

            // 移動
            var move = c.Move.Flat(); var len = move.Length(); if (len > 1) { move /= len; len = 1; }
            var run = c.Run && len > 0.1f && f.Stamina > 1 && !f.Guarding && !f.Aiming; var speed = (run ? 10f : 6.6f) * (f.Boost > 0 ? 1.3f : 1) * f.Slow * (f.Guarding ? 0.5f : f.Aiming ? 0.6f : 1);
            if (f.Guard) speed *= 0.8f;
            if (run) f.Stamina -= 8 * Dt; else if (!f.Guarding) f.Stamina = Math.Min(100, f.Stamina + 24 * Dt);
            if (c.Dodge && f.DodgeCool <= 0 && f.Stamina >= 22 && f.DodgeT <= 0) { f.DodgeT = 0.34f; f.DodgeCool = 0.85f; f.Stamina -= 22; f.DodgeDir = len > 0.1f ? move.Norm() : Vec.Dir(f.Yaw); f.Strike = 0; Say(Ev.Dodge, f.Pos, f); }
            Vector3 want; if (f.DodgeT > 0) { f.DodgeT -= Dt; want = f.DodgeDir * 17; f.Vel.X = want.X; f.Vel.Z = want.Z; }
            else { want = move * speed; var d = want - f.Vel.Flat(); var max = (f.Grounded ? 75 : 28) * Dt; if (d.Length() > max) d = d.Norm() * max; f.Vel += d; }
            if (c.Jump && f.Grounded && f.DodgeT <= 0) { f.Vel.Y = 8.3f; f.Grounded = false; Say(Ev.Jump, f.Pos, f); }
            f.Vel.Y -= 21 * Dt;
            var p = f.Pos + f.Vel * Dt; p = World.Push(p, R, f.Team);
            foreach (var o in Fighters) if (o != f && o.Alive && Math.Abs(o.Pos.X - p.X) < 0.8f && Math.Abs(o.Pos.Z - p.Z) < 0.8f && Math.Abs(o.Pos.Y - p.Y) < 1.5f) { var d = (p - o.Pos).Flat(); var l = d.Length(); if (l < 0.8f) p += (l < 0.01f ? Vec.Dir(f.Id) : d / l) * (0.8f - l) * 0.35f; }
            var g = World.Ground(p, R, f.Team);
            if (p.Y <= g && f.Vel.Y <= 0) { p.Y = g; f.Vel.Y = 0; f.Grounded = true; } else f.Grounded = p.Y - g < 0.02f;
            f.Pos = p;

            // 向き：戦っているときは狙う方向、ふだんは進む方向
            var aim = c.Aim - f.Eye; f.Pitch = (float)Math.Atan2(aim.Y, aim.Flat().Length());
            var face = c.Attack || c.Alt || f.Swing > 0 || f.Strike > 0 || (!melee && f.Cool > 0) ? aim.Flat() : f.DodgeT > 0 ? f.DodgeDir : f.Vel.Flat();
            if (face.LengthSquared() > 0.2f) { var to = face.Yaw(); var d = (to - f.Yaw + 9.42477796f) % 6.28318531f - 3.14159265f; f.Yaw += Vec.Clamp(d, -16 * Dt, 16 * Dt); }
        }

        private void StepTeam(Team t)
        {
            var rate = Owned(t.Index, SiteKind.Center) != null ? 1.5f : 1; t.Money += (Squeezed(t) ? 4.5f : 1.4f) * rate * Dt; Down(ref t.LootLock);
            if (Owned(t.Index, SiteKind.Center) != null && t.Core.Hurt <= 0) t.Core.Hp = Math.Min(t.Core.MaxHp, t.Core.Hp + 5 * Dt);
        }

        /// <summary>試合の4割をすぎると回線が不安定になり、設備が壊れやすくなっていく（最後は3.5倍。チームが多いほど強い）。</summary>
        public float Decay => 1 + (2.5f + 2.5f * (Teams.Count - 2)) * Vec.Clamp((Time / Limit - 0.4f) / 0.6f, 0, 1);

        /// <summary>3チーム戦で、両隣を敵にはさまれる位置のチーム。初期設備と収入で補う。</summary>
        public bool Squeezed(Team t) => Set.Teams == 3 && t.Index == 1;

        private void Judge()
        {
            foreach (var t in Teams)
                if (t.Alive && !t.Core.Alive)
                {
                    t.Alive = false; t.OutAt = Time; Say(Ev.Out, t.Core.Pos, null, null, t.Index, t.Name + "チームの拠点サーバーが破壊された");
                    foreach (var f in Fighters) if (f.Team == t.Index && f.Alive) { f.Alive = false; f.Hp = 0; f.Respawn = 1e9f; Say(Ev.Boom, f.Pos, null, null, t.Index, null, null, 1); }
                    foreach (var s in Structures) if (s.Team == t.Index && s.Site == null && s.Alive) { s.Hp = 0; Say(Ev.Broken, s.Pos, null, null, t.Index, null, s); }
                    foreach (var s in t.Slots) s.Built = null; foreach (var s in Sites) if (s.Owner == t.Index) SetOwner(s, -1);
                }
            var live = Teams.Where(t => t.Alive).ToList();
            if (live.Count <= 1 && Teams.Count > 1) { End(live.Count == 1 ? live[0].Index : -1, live.Count == 1 ? "敵の拠点サーバーをすべて破壊した" : "同時に拠点が破壊された"); return; }
            if (Time < Limit || Rules.NoLimit) return;
            var rank = live.OrderByDescending(t => Math.Round(t.Core.Hp / t.Core.MaxHp, 2)).ThenByDescending(t => Sites.Count(s => s.Owner == t.Index)).ThenByDescending(t => t.Kills).ToList();
            End(rank[0].Index, "時間切れ：拠点の残り耐久・占領数・撃破数で判定");
        }
        private void End(int winner, string why) { Over = true; Winner = winner; Reason = why; Say(Ev.End, Vector3.Zero, null, null, winner, why); }
    }
}
