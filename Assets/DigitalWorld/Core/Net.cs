using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    /// <summary>
    /// オンライン対戦の同期。1人（ホスト）の端末が試合を進め、変わったものだけをほかの人へ送る。
    /// 受け手は同じ Match を持ち、届いた状態で上書きする。すべての状態を送るので、ホストが抜けたらだれでも続きを進められる。
    /// </summary>
    public sealed class NetSync
    {
        public const byte Snapshot = 1, Input = 2, Action = 3; public const int Every = 4;      // 何歩ごとに送るか（毎秒15回）
        private enum K : byte { End, Body, Fighter, Structure, Team, Site, Router, Spawn, Packet, Box, Mine, Decoy, Shot }
        private struct Mark { public uint Hash; public int Stamp; }
        private readonly Match m; private readonly Dictionary<(K, int), Mark> sent = new Dictionary<(K, int), Mark>(); private readonly List<GameEvent> events = new List<GameEvent>(); private int stamp;
        /// <summary>受け手側：持ち物・チェスト・設備が変わるたびに増える（開いている画面の描き直し用）。</summary>
        public int Changed { get; private set; }
        public bool Ready { get; private set; }
        public NetSync(Match match) { m = match; }
        /// <summary>送る側から受ける側に変わったとき、次に全体が届くまで差分を読まないようにする。</summary>
        public void Reset() => Ready = false;

        // ───────── 送る（ホスト） ─────────
        public void Collect(List<GameEvent> list) { foreach (var e in list) if (events.Count < 400) events.Add(e); }

        public byte[] Write(bool full)
        {
            var w = new Wire { Now = m.Time }; stamp++; if (full) sent.Clear(); byte tag = Snapshot; w.Byte(ref tag); w.Bool(full); Head(w);
            void Put(K k, int id, Action sync)
            {
                var at = w.At; var kind = (byte)k; w.Byte(ref kind); w.Int(id); w.Begin(); sync(); sent.TryGetValue((k, id), out var old); if (old.Stamp != 0 && old.Hash == w.Hash) w.At = at; sent[(k, id)] = new Mark { Hash = w.Hash, Stamp = stamp };
            }
            foreach (var s in m.Structures) Put(K.Structure, s.Id, () => Sync(w, s));
            foreach (var f in m.Fighters) { Put(K.Fighter, f.Id, () => Sync(w, f)); Put(K.Body, f.Id, () => Body(w, f)); }
            foreach (var t in m.Teams) Put(K.Team, t.Index, () => Sync(w, t)); foreach (var s in m.Sites) Put(K.Site, s.Index, () => Sync(w, s)); foreach (var r in m.Map.Routers) Put(K.Router, r.Index, () => { w.Int(ref r.Team); w.Timer(ref r.Time); });
            for (var i = 0; i < m.Map.Spawns.Count; i++) { var s = m.Map.Spawns[i]; Put(K.Spawn, i, () => { w.Item(ref s.Item); w.Soft(); w.Float(ref s.Time); }); }
            foreach (var p in m.Packets) Put(K.Packet, p.Id, () => Sync(w, p)); foreach (var b in m.Boxes) Put(K.Box, b.Id, () => Sync(w, b)); foreach (var x in m.Mines) Put(K.Mine, x.Id, () => Sync(w, x)); foreach (var d in m.Decoys) Put(K.Decoy, d.Id, () => Sync(w, d)); foreach (var s in m.Shots) Put(K.Shot, s.Id, () => Sync(w, s));
            byte end = 0; w.Byte(ref end);
            w.Int(events.Count); foreach (var e in events) Event(w, e); events.Clear();
            var gone = sent.Where(x => x.Value.Stamp != stamp).Select(x => x.Key).ToList(); w.Int(gone.Count); foreach (var g in gone) { var k = (byte)g.Item1; w.Byte(ref k); w.Int(g.Item2); sent.Remove(g); }
            return w.Bytes();
        }

        // ───────── 受け取る ─────────
        /// <summary>届いた状態で上書きする。出来事は m.Events に入る。quiet なら出来事を捨てる（たまった分をまとめて読むとき）。</summary>
        public void Read(byte[] data, bool quiet = false)
        {
            var w = new Wire(data, 1); var full = w.Bool(false); if (!full && !Ready) return; Head(w); var seen = full ? new HashSet<(K, int)>() : null;
            while (true)
            {
                byte kind = 0; w.Byte(ref kind); if (kind == 0) break; var k = (K)kind; var id = w.Int(0); seen?.Add((k, id));
                switch (k)
                {
                    case K.Structure: Sync(w, m.Structures.Find(s => s.Id == id) ?? m.NetStructure(id)); Changed++; break;
                    case K.Fighter: { var f = Who(id); if (f == null) m.Fighters.Add(f = new Fighter { Id = id }); if (f == m.Player) Changed++; Sync(w, f); break; }
                    case K.Body: Body(w, Who(id) ?? throw new FormatException("知らない人")); break;
                    case K.Team: Sync(w, m.Teams[id]); break; case K.Site: Sync(w, m.Sites[id]); break; case K.Router: w.Int(ref m.Map.Routers[id].Team); w.Timer(ref m.Map.Routers[id].Time); break;
                    case K.Spawn: w.Item(ref m.Map.Spawns[id].Item); w.Float(ref m.Map.Spawns[id].Time); break;
                    case K.Packet: Sync(w, Get(m.Packets, p => p.Id == id, () => new Packet { Id = id })); break; case K.Box: Sync(w, Get(m.Boxes, p => p.Id == id, () => new DropBox { Id = id })); break; case K.Mine: Sync(w, Get(m.Mines, p => p.Id == id, () => new Mine { Id = id })); break;
                    case K.Decoy: Sync(w, Get(m.Decoys, p => p.Id == id, () => new Decoy { Id = id })); break; case K.Shot: Sync(w, Get(m.Shots, p => p.Id == id, () => new Shot { Id = id })); break;
                    default: throw new FormatException("知らない種類の通信データ");
                }
            }
            var n = w.Int(0); for (var i = 0; i < n; i++) if (Event(w, out var e) && !quiet && !(e.Who != null && e.Who == m.Player && (e.Kind == Ev.Jump || e.Kind == Ev.Dodge))) m.Events.Add(e);      // 自分のジャンプと回避は手元で鳴らしてある
            n = w.Int(0); for (var i = 0; i < n; i++) { byte kind = 0; w.Byte(ref kind); Drop((K)kind, w.Int(0)); }
            if (full)
            {
                bool Lost(K k, int id) => !seen.Contains((k, id)); foreach (var s in m.Structures.Where(s => Lost(K.Structure, s.Id)).ToList()) Drop(K.Structure, s.Id);
                m.Fighters.RemoveAll(f => Lost(K.Fighter, f.Id)); m.Packets.RemoveAll(p => Lost(K.Packet, p.Id)); m.Boxes.RemoveAll(p => Lost(K.Box, p.Id)); m.Mines.RemoveAll(p => Lost(K.Mine, p.Id)); m.Decoys.RemoveAll(p => Lost(K.Decoy, p.Id)); m.Shots.RemoveAll(p => Lost(K.Shot, p.Id)); Ready = true;
            }
        }
        private static T Get<T>(List<T> l, Predicate<T> p, Func<T> make) where T : class { var o = l.Find(p); if (o == null) l.Add(o = make()); return o; }
        private void Drop(K k, int id)
        {
            switch (k)
            {
                case K.Structure: var s = m.Structures.Find(x => x.Id == id); if (s == null) break; m.Structures.Remove(s); m.World.Remove(s.Body); foreach (var t in m.Teams) foreach (var q in t.Slots) if (q.Built == s) q.Built = null; Changed++; break;
                case K.Fighter: m.Fighters.RemoveAll(f => f.Id == id && f.Guard); break; case K.Packet: m.Packets.RemoveAll(p => p.Id == id); break; case K.Box: m.Boxes.RemoveAll(p => p.Id == id); break; case K.Mine: m.Mines.RemoveAll(p => p.Id == id); break; case K.Decoy: m.Decoys.RemoveAll(p => p.Id == id); break; case K.Shot: m.Shots.RemoveAll(p => p.Id == id); break;
            }
        }
        private Fighter Who(int id) => id == 0 ? null : m.Fighters.Find(f => f.Id == id);
        private void Ref(Wire w, ref Fighter f) { var id = w.Int(f?.Id ?? 0); if (!w.Out) f = Who(id); }

        // ───────── 1件ずつの中身（書くのも読むのも同じ順番） ─────────
        private void Head(Wire w) { w.Float(ref m.Time); w.Now = m.Time; w.Int(ref m.Frame); m.NetHead(w); w.Bool(ref m.Over); w.Int(ref m.Winner); w.Text(ref m.Reason); }

        private void Body(Wire w, Fighter f)
        {
            if (w.Out) { w.Vec3(ref f.Pos); w.Vec3(ref f.Vel, 300); w.Angle(ref f.Yaw); w.Small(ref f.Pitch, 5000); if (f.Owner <= 0 || f == m.Player) w.Soft(); w.Int(ref f.Ack); return; }      // 参加者の分は、止まっていても答え合わせのために送る
            w.Vec3(ref f.NetPos); w.Vec3(ref f.NetVel, 300); w.Angle(ref f.NetYaw); var pitch = 0f; w.Small(ref pitch, 5000); w.Int(ref f.Ack); f.NetAge = 0; if (f == m.Player) m.Correct(f); else f.Pitch = pitch;
        }
        private void Sync(Wire w, Fighter f)
        {
            var me = !w.Out && f == m.Player; var fresh = !w.Out && (f.Name == null || !Ready); var was = f.Alive; int active = f.Active;
            w.Int(ref f.Team); w.Int(ref f.Owner); w.Text(ref f.Name); w.Bool(ref f.Human); w.Bool(ref f.Guard); w.Bool(ref f.Boss); w.Bool(ref f.Alive); w.Small(ref f.Hp, 50); w.Small(ref f.MaxHp, 50); w.Timer(ref f.Respawn);
            w.Item(ref f.Melee); w.Item(ref f.Gun); w.Item(ref f.Armor); w.Int(ref active); w.Int(ref f.Ammo); w.List(f.Bag.Slots); w.Int(ref f.Combo); w.Bool(ref f.Backup); w.Bool(ref f.Guarding); w.Bool(ref f.Aiming); w.Int(ref f.Kills); w.Int(ref f.Deaths); w.Int(ref f.Streak); w.Int(ref f.Captures);
            w.Timer(ref f.Reloading); w.Timer(ref f.Cool); w.Timer(ref f.Swing); w.Timer(ref f.Infect); w.Timer(ref f.Glitch); w.Timer(ref f.Jam); w.Timer(ref f.Corrupt); w.Timer(ref f.Boost); w.Timer(ref f.Immune); w.Timer(ref f.Safe); w.Timer(ref f.NoArmor); w.Timer(ref f.Hurt); for (var i = 0; i < 4; i++) w.Timer(ref f.Seen[i]);
            var load = (int)Math.Round(f.Load * 12); w.Int(load); if (!me) { w.Timer(ref f.DodgeT); w.Vec3(ref f.DodgeDir); } else { var x = 0f; var v = Vector3.Zero; w.Timer(ref x); w.Vec3(ref v); }
            w.Soft(); w.Float(ref f.Load); w.Float(ref f.Damage); w.Small(ref f.Combat, 100); w.Small(ref f.UseCool, 100); w.Vec3(ref f.Home); var st = f.Stamina; w.Small(ref st, 100); if (!w.Out && (!me || Math.Abs(st - f.Stamina) > 30)) f.Stamina = st; Ref(w, ref f.InfectBy); Ref(w, ref f.LastHit);
            var p = f.Pos; w.Vec3(ref p); if (w.Out) return;
            if (!me || m.SwapT <= 0) f.Active = active; if (fresh || (f.Alive && !was)) { f.Pos = f.Prev = f.NetPos = p; f.NetVel = Vector3.Zero; if (me) m.Respawned(f); }
        }
        private void Sync(Wire w, Structure s)
        {
            var kind = (byte)s.Kind; w.Byte(ref kind); s.Kind = (StructKind)kind; w.Int(ref s.Team); w.Int(ref s.Level); w.Int(ref s.Slot); w.Float(ref s.Hp); w.Float(ref s.MaxHp); w.Int(ref s.HijackBy); w.Timer(ref s.Off); w.Timer(ref s.Hijack); w.Timer(ref s.HackLock); w.Timer(ref s.Hurt); Ref(w, ref s.Target);
            w.Soft(); w.Float(ref s.Cool); w.Float(ref s.Timer); w.Vec3(ref s.Pos); w.Small(ref s.Radius, 200); w.Small(ref s.Height, 200); if (w.Out) return;
            if (s.Body == null) { s.Body = m.World.Add(new Solid { C = s.Pos, Hx = s.Radius, Top = s.Height, Round = true, Owner = s }); } if (s.Slot >= 0 && s.Team >= 0) m.Teams[s.Team].Slots[s.Slot].Built = s.Alive ? s : null;
        }
        private void Sync(Wire w, Team t)
        {
            var money = (int)t.Money; w.Int(money); w.Bool(ref t.Alive); w.List(t.Chest.Slots); var o = (byte)t.Order; w.Byte(ref o); t.Order = (Order)o; w.Int(ref t.Kills); w.Timer(ref t.LootLock); w.Int(ref t.Target); w.Soft(); w.Float(ref t.Money); w.Float(ref t.Dealt); w.Float(ref t.OutAt); w.Float(ref t.ShareTime);
            if (!w.Out && t == m.TeamOf(m.Player)) { var now = t.Chest.Slots.Aggregate(17, (h, s) => h * 31 + s.Id.Length * 7 + s.Id[0] + s.Count * 131 + s.Plus); if (now != chest) { chest = now; Changed++; } }
        }
        private int chest;
        private void Sync(Wire w, Site s)
        {
            w.Int(ref s.Owner); w.Int(ref s.CapTeam); w.Small(ref s.Cap, 20); w.Bool(ref s.Contested); w.Timer(ref s.Lock); foreach (var r in s.Relays) { w.Int(ref r.Team); w.Timer(ref r.Time); }
            var n = w.Int(s.Guards.Count); if (!w.Out) s.Guards.Clear(); for (var i = 0; i < n; i++) { var g = w.Out ? s.Guards[i] : null; Ref(w, ref g); if (!w.Out && g != null) s.Guards.Add(g); } w.Soft(); w.Float(ref s.Timer);
        }
        private static void Sync(Wire w, Packet p)
        {
            var k = (byte)p.Kind; w.Byte(ref k); p.Kind = (PacketKind)k; w.Bool(ref p.Opened); w.Text(ref p.Trap); w.Int(ref p.TrapTeam); for (var i = 0; i < 4; i++) w.Bool(ref p.Known[i]); w.Int(ref p.Money); w.Int(ref p.Leg); w.Int(ref p.Dest); w.Int(ref p.Routed);
            var n = w.Int(p.Route?.Count ?? 0); if (!w.Out) p.Route = new List<int>(); for (var i = 0; i < n; i++) { var v = w.Int(w.Out ? p.Route[i] : 0); if (!w.Out) p.Route.Add(v); }
            w.Soft(); w.List(p.Items); w.Float(ref p.Speed); w.Float(ref p.Age); w.Float(ref p.Gone); w.Small(ref p.Lane, 1000); var at = p.Pos; w.Vec3(ref at); if (w.Out) return; if ((at - p.Pos).Length() > 1.5f) p.Pos = p.Prev = at;
        }
        private static void Sync(Wire w, DropBox b) { w.List(b.Items); w.Text(ref b.From); w.Vec3(ref b.Pos); w.Soft(); w.Float(ref b.Life); }
        private static void Sync(Wire w, Mine x) { w.Int(ref x.Team); w.Vec3(ref x.Pos); for (var i = 0; i < 4; i++) w.Bool(ref x.Known[i]); w.Soft(); w.Float(ref x.Arm); }
        private static void Sync(Wire w, Decoy d) { w.Int(ref d.Team); w.Vec3(ref d.Pos); w.Soft(); w.Float(ref d.Time); w.Float(ref d.Seed); }
        private void Sync(Wire w, Shot s)
        {
            w.Int(ref s.Team); w.Soft(); w.Def(ref s.Def); Ref(w, ref s.By); w.Vec3(ref s.Pos); w.Vec3(ref s.Vel, 150); w.Float(ref s.Life); w.Small(ref s.Damage, 100); w.Bool(ref s.Grenade); w.Bool(ref s.Special); w.Int(ref s.Plus); if (!w.Out) { s.Prev = s.Pos; s.Def ??= Match.TowerShot; }
        }

        // ───────── 出来事 ─────────
        private static void Event(Wire w, GameEvent e)
        {
            var k = (byte)e.Kind; w.Byte(ref k); w.Vec3(ref e.Pos); w.Int(e.Who?.Id ?? 0); w.Int(e.Other?.Id ?? 0); w.Int(e.Team); w.Text(ref e.Text); w.Float(ref e.Value);
            if (e.Ref is Target t) { w.Int(4); w.Int((int)t.Kind); Link(w, t.Ref); } else Link(w, e.Ref);
        }
        private static void Link(Wire w, object o) { switch (o) { case Structure s: w.Int(1); w.Int(s.Id); break; case Site s: w.Int(2); w.Int(s.Index); break; case Packet p: w.Int(3); w.Int(p.Id); break; case Slot s: w.Int(5); w.Int(s.Index); break; case Team t: w.Int(6); w.Int(t.Index); break; default: w.Int(0); break; } }
        private object Link(Wire w, int kind, Fighter who)
        {
            if (kind == 0) return null; var id = w.Int(0); switch (kind) { case 1: return m.Structures.Find(s => s.Id == id); case 2: return m.Sites[id]; case 3: return m.Packets.Find(p => p.Id == id); case 5: return who == null ? null : m.TeamOf(who)?.Slots[id]; case 6: return m.Teams[id]; default: throw new FormatException("知らない出来事"); }
        }
        private bool Event(Wire w, out GameEvent e)
        {
            e = new GameEvent(); byte k = 0; w.Byte(ref k); e.Kind = (Ev)k; w.Vec3(ref e.Pos); e.Who = Who(w.Int(0)); e.Other = Who(w.Int(0)); e.Team = w.Int(0); w.Text(ref e.Text); w.Float(ref e.Value); var kind = w.Int(0); var need = kind != 0;
            if (kind == 4) { var t = new Target { Kind = (TargetKind)w.Int(0) }; t.Ref = Link(w, w.Int(0), e.Who); e.Ref = t; return t.Ref != null; }
            e.Ref = Link(w, kind, e.Who); return !need || e.Ref != null || (e.Kind != Ev.Broken && e.Kind != Ev.Capture);
        }

        // ───────── 操作（参加者 → ホスト） ─────────
        public static byte[] WriteInput(int tick, Command c)
        {
            var w = new Wire(); byte tag = Input; w.Byte(ref tag); w.Int(tick); w.Vec3(ref c.Move, 1000); w.Vec3(ref c.Aim, 100);
            var f = (c.Run ? 1 : 0) | (c.Jump ? 2 : 0) | (c.Dodge ? 4 : 0) | (c.Attack ? 8 : 0) | (c.Alt ? 16 : 0) | (c.Reload ? 32 : 0) | (c.Interact ? 64 : 0) | (c.Inspect ? 128 : 0); w.Int(f); w.Int(c.Weapon); var d = Items.Get(c.Use); w.Def(ref d); return w.Bytes();
        }
        public static byte[] WriteAction(Do what, int n, string id) { var w = new Wire(); byte tag = Action; w.Byte(ref tag); w.Int((int)what); w.Int(n); w.Text(ref id); return w.Bytes(); }

        /// <summary>参加者から届いたものを試合に入れる。壊れたデータは捨てる。</summary>
        public void Receive(int owner, byte[] data)
        {
            var f = m.Fighters.Find(x => x.Owner == owner); if (f == null || owner <= 0 || data.Length < 2) return;
            try
            {
                var w = new Wire(data, 1);
                if (data[0] == Input)
                {
                    var c = f.Cmd; var tick = w.Int(0); var move = Vector3.Zero; w.Vec3(ref move, 1000); w.Vec3(ref c.Aim, 100); var b = w.Int(0); var weapon = w.Int(0); ItemDef use = null; w.Def(ref use); c.Move = move; f.NetAge = 0;
                    c.Run = (b & 1) != 0; c.Attack = (b & 8) != 0; c.Alt = (b & 16) != 0; c.Interact = (b & 64) != 0; c.Inspect = (b & 128) != 0; if (weapon == 0 || weapon == 1) c.Weapon = weapon; if (use != null) c.Use = use.Id; c.Jump |= (b & 2) != 0; c.Dodge |= (b & 4) != 0; c.Reload |= (b & 32) != 0;
                    // 届く間隔のゆれで歩数を巻き戻さない。ずれが大きいときだけ合わせ直す
                    var gap = tick - 1 - f.Ack; if (Math.Abs(gap) > 6) f.Ack = tick - 1; else if (gap != 0 && tick % 5 == 0) f.Ack += Math.Sign(gap);
                }
                else if (data[0] == Action) { var what = w.Int(0); var n = w.Int(0); string id = null; w.Text(ref id); if (what < 0 || what > (int)Do.Order) return; var err = m.Act(f, (Do)what, n, id); if (err != null) m.Say(Ev.Deny, f.Pos, f, null, -1, err); }
            }
            catch (FormatException) { }
        }
    }

    public sealed partial class Match
    {
        /// <summary>ほかの人が試合を進めているあいだ true。Tick の代わりに Follow を呼ぶ。</summary>
        public bool Remote; public int NetTick; public float SwapT; private Vector3 shift, error; private readonly Vector3[] trail = new Vector3[256];

        internal void NetHead(Wire w) { w.Int(ref ids); w.Float(ref trainTime); }
        internal Structure NetStructure(int id) { var s = new Structure { Id = id, Hp = 1 }; Structures.Add(s); return s; }

        /// <summary>受け手の1歩。自分の移動だけを先に進め、ほかは届いた位置へなめらかに寄せる。勝敗やダメージは決めない。</summary>
        public void Follow()
        {
            if (Over) return; Time += Dt; Frame++; NetTick++; Down(ref SwapT);
            foreach (var f in Fighters)
            {
                f.Prev = f.Pos; f.PrevYaw = f.Yaw; if (!f.Alive) { Down(ref f.Respawn); continue; } Timers(f); Down(ref f.Infect); Down(ref f.Reloading);
                if (f == Player)
                {
                    if (f.Cmd.Weapon >= 0 && f.Cmd.Weapon != f.Active) SwapT = 0.5f; Motion(f); Peek(f); var step = error * 0.14f; error -= step; shift += step; f.Pos += step; trail[NetTick & 255] = f.Pos - shift; f.Cmd.Jump = f.Cmd.Dodge = f.Cmd.Reload = false; f.Cmd.Weapon = -1; f.Cmd.Use = null; continue;
                }
                if (f.DodgeT > 0) f.DodgeT = Math.Max(0, f.DodgeT - Dt); if ((f.NetAge += Dt) < 0.35f) f.NetPos += f.NetVel * Dt; f.Vel = f.NetVel; f.Grounded = Math.Abs(f.NetVel.Y) < 0.5f; f.Pos = (f.NetPos - f.Pos).Length() > 6 ? f.NetPos : Vector3.Lerp(f.Pos, f.NetPos, 0.24f); if ((f.Pos - f.Prev).Length() > 4) f.Prev = f.Pos;
                var d = (float)Math.IEEERemainder(f.NetYaw - f.Yaw, 6.283185307179586); f.Yaw += d * 0.28f;
            }
            foreach (var s in Structures) { Down(ref s.Off); Down(ref s.Hurt); Down(ref s.HackLock); if (s.Hijack > 0) { Down(ref s.Hijack); if (s.Hijack <= 0) s.HijackBy = -1; } }
            foreach (var s in Sites) { Down(ref s.Lock); foreach (var r in s.Relays) Down(ref r.Time); } foreach (var r in Map.Routers) Down(ref r.Time); foreach (var t in Teams) Down(ref t.LootLock);
            foreach (var p in Packets) { p.Prev = p.Pos; p.PrevYaw = p.Yaw; p.Age += Dt; if (p.Opened) p.Gone += Dt; if (p.Age > 0 && p.Route != null && p.Leg < p.Route.Count - 1) { Vector3 a = Map.Nodes[p.Route[p.Leg]], b = Map.Nodes[p.Route[p.Leg + 1]]; var v = (b + Vector3.Cross(Vector3.UnitY, (b - a).Norm()) * p.Lane - p.Pos).Flat(); var l = v.Length(); if (l > p.Speed * Dt) { p.Pos += v / l * p.Speed * Dt; p.Yaw = v.Yaw(); } } }
            foreach (var s in Shots) { s.Prev = s.Pos; if (s.Dead) continue; if (s.Grenade) s.Vel.Y -= 16 * Dt; var next = s.Pos + s.Vel * Dt; World.Ray(s.Pos, next, s.Team, out var t, s.Def.Element == Element.Cipher); s.Pos += (next - s.Pos) * t; if (t < 1 || (s.Life -= Dt) <= 0) s.Dead = true; }
            Shots.RemoveAll(s => s.Dead); foreach (var b in Boxes) b.Life -= Dt; foreach (var x in Mines) x.Arm -= Dt; foreach (var d in Decoys) d.Time -= Dt;
        }
        /// <summary>長押しの進みぐあいを手元で表示する。結果はホストが決める。</summary>
        private void Peek(Fighter f)
        {
            var c = f.Cmd; if (!c.Interact && !c.Inspect) { f.Channel = null; f.ChannelTime = 0; f.Rest = 0; return; } if (f.Rest > 0) return; var t = Find(f); var look = c.Inspect && !c.Interact;
            if (look) { if (t == null || t.Kind != TargetKind.Packet) t = Packets.Where(p => p.Age > 0 && !p.Opened && Vec.Dist(p.Pos, f.Pos) < 4).OrderBy(p => Vec.Dist(p.Pos, f.Pos)).Select(p => new Target { Kind = TargetKind.Packet, Ref = p }).FirstOrDefault(); if (t != null) t.Time = 1.5f; }
            if (t == null) { f.Channel = null; f.ChannelTime = 0; return; } if (!t.Same(f.Channel) || f.Inspecting != look) { f.ChannelTime = 0; f.Inspecting = look; } f.Channel = t; if ((f.ChannelTime += Dt) >= t.Time) { f.ChannelTime = 0; f.Rest = t.Kind == TargetKind.Mend ? 0 : 1; f.Channel = null; }
        }
        /// <summary>ホストが計算した自分の位置と、同じ歩数のときの手元の位置をくらべ、差を少しずつ直す。</summary>
        internal void Correct(Fighter f)
        {
            if (!f.Alive) { f.Pos = f.Prev = f.NetPos; return; } var age = NetTick - f.Ack; if (age < 0 || age > 200) { if (age > 200) return; age = 0; }
            error = f.NetPos - (trail[(NetTick - age) & 255] + shift); if (error.Length() > 4) { f.Pos += error; f.Prev = f.Pos; shift += error; error = Vector3.Zero; }
        }
        internal void Respawned(Fighter f) { shift = error = Vector3.Zero; for (var i = 0; i < trail.Length; i++) trail[i] = f.Pos; f.Vel = Vector3.Zero; f.Yaw = f.PrevYaw = (-f.Pos).Flat().Yaw(); }

        /// <summary>前のホストが抜けたので、ここから自分が試合を進める。</summary>
        public void TakeOver()
        {
            if (!Remote) return; Remote = false; shift = error = Vector3.Zero;
            foreach (var f in Fighters) { f.Channel = null; f.ChannelTime = 0; if (f != Player) { f.Pos = f.NetPos; f.Cmd.Clear(); } if (f.Human) f.Brain = null; else f.Brain = new Brain(this, f, f.Guard ? 9 : Teams[f.Team].Members.IndexOf(f)); }
        }
        /// <summary>自分が進めていた試合を、ほかの人に渡す。</summary>
        public void HandOver() { Remote = true; foreach (var f in Fighters) { f.NetPos = f.Pos; f.NetVel = f.Vel; f.NetYaw = f.Yaw; } if (Player != null) Respawned(Player); }

        /// <summary>通信がとぎれた参加者を、その場に立たせておく。ホストが毎歩呼ぶ。</summary>
        public void Idle() { foreach (var f in Fighters) if (f.Owner > 0 && f != Player && (f.NetAge += Dt) > 1.5f) f.Cmd.Clear(); }
    }

    /// <summary>オンラインでの呼び名。自由に書きこめないように、決まった言葉の組み合わせにする。</summary>
    public static class NetName
    {
        public static readonly string[] A = { "あかい", "あおい", "しろい", "はやい", "つよい", "しずかな", "ねむい", "まるい", "ちいさな", "おおきな", "げんきな", "かしこい", "のんびり", "ぴかぴか", "ふわふわ", "ひみつの" }, B = { "ルーター", "パケット", "サーバー", "スイッチ", "ケーブル", "モデム", "ゲート", "アンテナ", "キャッシュ", "クッキー", "ソケット", "ポート", "プロキシ", "クラウド", "ビット", "バイト" };
        public static string Of(int n) { n = Math.Abs(n % 25600); return A[n % 16] + B[n / 16 % 16] + n / 256; }
    }
}
