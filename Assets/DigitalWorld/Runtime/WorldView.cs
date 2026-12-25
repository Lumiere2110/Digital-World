using System.Collections.Generic;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;

namespace DigitalWorld.Game
{
    /// <summary>試合の状態を読んで描く。ルールには一切手を出さない。</summary>
    public sealed class WorldView
    {
        private readonly Match m; public readonly Transform Root; private readonly Fx fx; public Fx Fx => fx;
        public readonly Dictionary<Fighter, FighterView> Fighters = new Dictionary<Fighter, FighterView>();
        private readonly Dictionary<Packet, PacketView> packets = new Dictionary<Packet, PacketView>(); private readonly Dictionary<Structure, StructureView> structures = new Dictionary<Structure, StructureView>();
        private readonly Dictionary<object, GameObject> things = new Dictionary<object, GameObject>(); private readonly Dictionary<Shot, GameObject> shots = new Dictionary<Shot, GameObject>(); private readonly Dictionary<Element, Stack<GameObject>> pool = new Dictionary<Element, Stack<GameObject>>();
        private readonly List<SiteView> sites = new List<SiteView>(); private readonly List<(Router r, Material holo, Material glow)> routers = new List<(Router, Material, Material)>(); private readonly List<(Slot s, GameObject g)> pads = new List<(Slot, GameObject)>();
        private readonly HashSet<object> live = new HashSet<object>(); private readonly List<object> dead = new List<object>();
        public Fighter Me; public bool HideMe;

        public WorldView(Match match)
        {
            m = match; Root = new GameObject("World").transform; PacketView.Clear(); fx = new Fx(Root); MapView.Build(m, Root); foreach (var s in m.Sites) sites.Add(new SiteView(m, s, Root));
            foreach (var r in m.Map.Routers)
            {
                var k = new MeshKit(); var h = Art.NewHolo(Color.white, 0.2f); var g = Art.NewGlow(Color.white, 2); var alongX = Mathf.Abs(r.Pos.X) < 1; var side = alongX ? Vector3.right : Vector3.forward;
                k.Box(h, r.Pos.U() + Vector3.up * 2.7f, alongX ? new Vector3(7.8f, 5.2f, 0.04f) : new Vector3(0.04f, 5.2f, 7.8f), 0); k.Box(g, r.Pos.U() + Vector3.up * 5.5f, alongX ? new Vector3(8, 0.25f, 0.4f) : new Vector3(0.4f, 0.25f, 8), 0.06f);
                foreach (var s in new[] { -1f, 0, 1f }) { var c = r.Pos.U() + side * s * 2.3f + Vector3.up * 2.7f; k.Tube(g, new[] { c - Vector3.up * 0.5f - side * 0.35f, c, c + Vector3.up * 0.5f - side * 0.35f }, 0.05f); }
                k.Build(Root, "RouterGate", false); routers.Add((r, h, g));
            }
            foreach (var t in m.Teams) foreach (var s in t.Slots) { var k = new MeshKit(); k.Cyl(Art.Lit(Art.Hex(0xA9B6D2)), Vector3.zero, 1.6f, 0.1f, -1, 6); k.Ring(Art.Glow(Look.Team(t.Index), 1.4f), Vector3.up * 0.11f, 1.3f, 0.05f, 6, 0.4f); if (t.Index == m.Set.Seat && m.Set.Human) { k.Box(Art.Glow(Color.white, 1.2f), Vector3.up * 0.5f, new Vector3(0.7f, 0.14f, 0.14f), 0.02f); k.Box(Art.Glow(Color.white, 1.2f), Vector3.up * 0.5f, new Vector3(0.14f, 0.7f, 0.14f), 0.02f); } var g = k.Build(Root, "Pad"); g.transform.position = s.Pos.U(); pads.Add((s, g)); }
        }

        public void Update(float alpha, float dt)
        {
            foreach (var f in m.Fighters) { if (!Fighters.TryGetValue(f, out var v)) Fighters[f] = v = new FighterView(f, Root); v.Update(alpha, dt, HideMe && f == Me); if (f.Alive) States(f, v, dt); }
            dead.Clear(); foreach (var f in Fighters.Keys) if (f.Guard && !m.Fighters.Contains(f)) dead.Add(f); foreach (Fighter f in dead) { Fighters[f].Destroy(); Fighters.Remove(f); }
            live.Clear(); foreach (var p in m.Packets) { live.Add(p); if (!packets.TryGetValue(p, out var v)) packets[p] = v = new PacketView(p, Root); v.Update(alpha); } dead.Clear(); foreach (var p in packets.Keys) if (!live.Contains(p)) dead.Add(p); foreach (Packet p in dead) { Object.Destroy(packets[p].Root); packets.Remove(p); }
            live.Clear(); foreach (var s in m.Structures) { live.Add(s); if (!structures.TryGetValue(s, out var v)) structures[s] = v = new StructureView(s, Root); v.Update(dt); } dead.Clear(); foreach (var s in structures.Keys) if (!live.Contains(s)) dead.Add(s); foreach (Structure s in dead) { Object.Destroy(structures[s].Root); structures.Remove(s); }
            foreach (var s in sites) s.Update(dt); foreach (var (s, g) in pads) { var on = s.Built == null && m.Teams.First(t => t.Slots.Contains(s)).Alive; if (g.activeSelf != on) g.SetActive(on); }
            foreach (var (r, h, g) in routers) { var c = r.Team >= 0 ? Look.Team(r.Team) : Art.Hex(0x7FE9FF); g.SetColor("_BaseColor", Art.Bright(c, 1.8f)); c.a = 0.10f + 0.05f * Mathf.Sin(Time.time * 3); h.SetColor("_BaseColor", c); }
            Things(); Shots(alpha); fx.Update(dt);
        }

        private void States(Fighter f, FighterView v, float dt)
        {
            void Puff(float rate, Color c, float size) { if (Random.value < rate * dt) fx.Spark(v.Pos + Vector3.up * Random.Range(0.3f, 1.6f) + Random.insideUnitSphere * 0.4f, Vector3.up * 1.2f, c, size, 0.7f); }
            if (f.Infect > 0) Puff(16, Art.Hex(0x8CFF4A), 0.22f); if (f.Load > 0.15f) Puff(22 * f.Load, Art.Hex(0xFF7A3D), 0.2f); if (f.Glitch > 0) Puff(18, Art.Hex(0xC15CFF), 0.2f); if (f.Jam > 0) Puff(12, Art.Hex(0xFFE45C), 0.17f); if (f.Corrupt > 0) Puff(10, Art.Hex(0xFF3B5C), 0.2f); if (f.Boost > 0) Puff(16, Art.Hex(0x5BE8FF), 0.18f); if (f.Bounty) Puff(8, Art.Hex(0xFFD23D), 0.24f); if (f.DodgeT > 0) Puff(60, Look.Team(f.Team), 0.3f);
        }

        private void Things()
        {
            live.Clear();
            GameObject Put(object key, Vector3 p, System.Func<GameObject> make) { live.Add(key); if (!things.TryGetValue(key, out var g)) { things[key] = g = make(); g.transform.position = p; } return g; }
            foreach (var b in m.Boxes) { var g = Put(b, b.Pos.U(), DropModel); g.transform.rotation = Quaternion.Euler(0, Time.time * 40, 0); }
            foreach (var s in m.Map.Spawns) if (s.Item != null) { var id = s.Item.Id; var g = Put(s.Item, s.Pos.U() + Vector3.up * 0.9f, () => ItemModel(Root, s.Item.Def)); g.transform.rotation = Quaternion.Euler(0, Time.time * 60, 0); g.transform.position = s.Pos.U() + Vector3.up * (0.9f + Mathf.Sin(Time.time * 2) * 0.1f); }
            foreach (var x in m.Mines) { var g = Put(x, x.Pos.U(), () => { var k = new MeshKit(); k.Cyl(Art.Lit(Art.Hex(0x3A4870)), Vector3.zero, 0.45f, 0.1f, 0.3f, 10); k.Ball(Art.Glow(Look.Team(x.Team), 2), Vector3.up * 0.1f, 0.1f, 1, 10); return k.Build(Root, "Mine"); }); g.SetActive(Me == null || x.Team == Me.Team || x.Known[Me.Team] || (g.transform.position - Me.Pos.U()).sqrMagnitude < 20); }
            foreach (var d in m.Decoys) Put(d, d.Pos.U(), () => { var k = new MeshKit(); k.Cyl(Art.Lit(Art.Hex(0x3A4870)), Vector3.zero, 0.25f, 0.7f, 0.12f, 10); k.Ring(Art.Glow(Look.Team(d.Team), 2), Vector3.up * 0.75f, 0.3f, 0.03f, 20); return k.Build(Root, "Decoy"); });
            dead.Clear(); foreach (var o in things.Keys) if (!live.Contains(o)) dead.Add(o); foreach (var o in dead) { Object.Destroy(things[o]); things.Remove(o); }
        }
        private GameObject DropModel()
        {
            var k = new MeshKit(); Material a = Art.Lit(Art.Hex(0x2C3866), 0, 0.7f, 0.4f), g = Art.Glow(Art.Hex(0xFFD85A), 2.2f); k.Box(a, Vector3.up * 0.4f, new Vector3(0.9f, 0.7f, 0.7f), 0.08f); k.Box(g, Vector3.up * 0.55f, new Vector3(0.93f, 0.06f, 0.73f), 0.01f); foreach (var s in new[] { -1f, 1f }) k.Box(g, new Vector3(s * 0.3f, 0.4f, 0), new Vector3(0.05f, 0.72f, 0.73f), 0.01f); k.Cyl(Art.Holo(Art.Hex(0xFFD85A), 0.16f), Vector3.up * 0.8f, 0.24f, 6, 0.1f, 14); return k.Build(Root, "Drop", false);
        }
        public static GameObject ItemModel(Transform root, ItemDef d)
        {
            if (d.Weapon) return WeaponModels.Build(root, d.Id, 1.2f); var k = new MeshKit(); Color c = Art.Hex(d.Id == Items.Shard ? 0x6FE4FF : d.Id == Items.Crystal ? 0xE08BFF : d.Id == "patch" ? 0x7CFF9A : d.Id == "antivirus" ? 0xB4FF5C : d.Id == "boost" ? 0xFFB03D : d.Id == "jammer" ? 0xFFE45C : 0xFF6B8A);
            if (d.Kind == ItemKind.Material) for (var i = 0; i < 3; i++) { k.At(new Vector3((i - 1) * 0.18f, -0.1f + i % 2 * 0.1f, 0), Quaternion.Euler(0, i * 40, (i - 1) * -18)); k.Lathe(Art.Lit(c, 0.7f, 0.95f), Vector3.zero, 6, new Vector2(0, -0.3f), new Vector2(0.14f, 0), new Vector2(0, 0.4f)); }
            else { k.Cyl(Art.Lit(Art.Hex(0xF1F5FF), 0, 0.6f), Vector3.down * 0.28f, 0.2f, 0.56f, -1, 16); k.Ring(Art.Glow(c, 2), Vector3.zero, 0.2f, 0.05f, 24); k.Ball(Art.Glow(c, 2), Vector3.up * 0.32f, 0.12f, 1, 12); }
            k.M = Matrix4x4.identity; return k.Build(root, "Item");
        }

        private void Shots(float alpha)
        {
            live.Clear();
            foreach (var s in m.Shots)
            {
                live.Add(s); var e = s.Grenade ? Element.Intrude : s.Def.Element; if (!shots.TryGetValue(s, out var g)) { if (!pool.TryGetValue(e, out var st)) pool[e] = st = new Stack<GameObject>(); g = st.Count > 0 ? st.Pop() : ShotModel(s.Def); shots[s] = g; g.SetActive(true); }
                g.transform.position = Vector3.Lerp(s.Prev.U(), s.Pos.U(), alpha); if (s.Vel.LengthSquared() > 0.1f) g.transform.rotation = Quaternion.LookRotation(s.Vel.U()); var small = s.Def.Kind == ItemKind.Melee; g.transform.localScale = small ? new Vector3(5, 1.2f, 0.5f) : s.Grenade || s.Def.Splash > 0 ? new Vector3(4, 4, 0.5f) : Vector3.one; if (s.Def.Splash > 0) fx.Spark(g.transform.position, Random.insideUnitSphere, Art.Hex(0xFF8A4A), 0.4f, 0.5f);
            }
            dead.Clear(); foreach (var s in shots.Keys) if (!live.Contains(s)) dead.Add(s); foreach (Shot s in dead) { var g = shots[s]; shots.Remove(s); g.SetActive(false); pool[s.Grenade ? Element.Intrude : s.Def.Element].Push(g); }
        }
        private GameObject ShotModel(ItemDef d) { var k = new MeshKit(); k.Box(Art.Glow(Look.Item(d), 3.2f), Vector3.zero, new Vector3(0.07f, 0.07f, 1.1f), 0.02f); return k.Build(Root, "Shot", false); }

        /// <summary>出来事を、光と音にする。</summary>
        public void Play(GameEvent e)
        {
            var p = e.Pos.U(); var c = Look.Team(e.Team);
            switch (e.Kind)
            {
                case Ev.Swing: Sfx.At("swing", p, 0.7f); break;
                case Ev.Shoot: var id = e.Text ?? "pistol"; Sfx.At(id, p, e.Who != null && e.Who == Me ? 0.7f : 0.55f); if (e.Who != null && Fighters.TryGetValue(e.Who, out var v)) { var d = v.Muzzle.up * 0.6f; for (var i = 0; i < 3; i++) fx.Spark(v.Muzzle.position + v.Muzzle.forward * 0.55f, Random.insideUnitSphere * 1.5f, Look.Item(Items.Get(id) ?? e.Who.Gun.Def), 0.26f, 0.12f); } break;
                case Ev.Hit: Sfx.At(e.Other == Me ? "hurt" : "hit", p, 0.8f); fx.Burst(p, Items.Get(e.Text) != null ? Look.Item(Items.Get(e.Text)) : Color.white, 7, 4, 0.2f); break;
                case Ev.Block: Sfx.At("block", p); fx.Burst(p, Look.Team(e.Team), 8, 5, 0.18f); break;
                case Ev.Spark: if (e.Ref != null) { if (Random.value < 0.5f) Sfx.At("hit", p, 0.5f); fx.Burst(p, Art.Hex(0xFFC46A), 4, 5, 0.22f); } else fx.Burst(p, Color.white, 3, 3, 0.12f); break;
                case Ev.Boom: Sfx.At("boom", p, 0.8f); fx.Boom(p, e.Text == "jammer" ? Art.Hex(0xFFE45C) : Art.Hex(0xFF8A4A), e.Value); break;
                case Ev.Kill: Sfx.At("boom", p, 0.35f); fx.Burst(p, e.Other != null ? Look.Team(e.Other.Team) : c, 26, 7, 0.32f); break;
                case Ev.Broken: Sfx.At("break", p); fx.Boom(p + Vector3.up * 2, c, 7); fx.Burst(p + Vector3.up * 2, Art.Hex(0xE9EDF7), 30, 9, 0.4f); break;
                case Ev.Out: Sfx.Play("break"); for (var i = 0; i < 6; i++) fx.Boom(p + Vector3.up * i * 3 + Random.insideUnitSphere * 5, c, 9); break;
                case Ev.Pickup: Sfx.At("get", p, 0.7f); fx.Burst(p + Vector3.up, Art.Hex(0xFFE07A), 8, 3, 0.2f); break; case Ev.Open: Sfx.At("open", p, 0.6f); fx.Burst(p + Vector3.up, Art.Hex(0xE8CFA0), 10, 3, 0.25f); break;
                case Ev.Trap: Sfx.At("trap", p); fx.Burst(p + Vector3.up, Art.Hex(0xFF3B5C), 22, 5, 0.3f); break; case Ev.Capture: Sfx.At("capture", p, 0.8f); fx.Pillar(p, c); break;
                case Ev.Hacked: case Ev.Routed: Sfx.At("hack", p, 0.8f); fx.Burst(p + Vector3.up, c, 18, 4, 0.25f); break; case Ev.Built: Sfx.At("build", p, 0.7f); fx.Burst(p + Vector3.up, c, 14, 4, 0.25f); break;
                case Ev.Respawn: Sfx.At("portal", p, 0.5f); fx.Pillar(p, c, 0.35f); break; case Ev.Portal: Sfx.At("portal", p); fx.Pillar(p, Art.Hex(0xB48CFF), 0.5f); break; case Ev.Heal: Sfx.At("heal", p, 0.7f); fx.Burst(p + Vector3.up, Art.Hex(0x7CFF9A), 12, 2.5f, 0.24f); break;
                case Ev.Use: Sfx.At(e.Text == "scan" ? "scan" : "heal", p, 0.7f); if (e.Text == "scan") fx.Ring(p + Vector3.up * 0.3f, c, 45); else fx.Burst(p + Vector3.up, c, 14, 3, 0.24f); break; case Ev.Known: Sfx.At(e.Value > 0 ? "kill" : "open", p, 0.7f); fx.Burst(p + Vector3.up, Art.Hex(e.Value > 0 ? 0xFF6B8A : 0x7CFF9A), 12, 3, 0.2f); break;
                case Ev.Plant: Sfx.At("build", p, 0.5f); break; case Ev.Dodge: Sfx.At("dodge", p, 0.6f); break; case Ev.Jump: Sfx.At("jump", p, 0.4f); break; case Ev.Reload: if (e.Who == Me) Sfx.Play("reload", 0.6f); break; case Ev.Deliver: Sfx.At("get", p, 0.3f); break;
            }
        }
        public void Destroy() { fx.Destroy(); Object.Destroy(Root.gameObject); }
    }

    /// <summary>設備の見た目。城・ファイアウォール・タワーなど。</summary>
    public sealed class StructureView
    {
        public readonly Structure S; public readonly GameObject Root; private readonly Material glow, holo; private Transform turn; private GameObject rubble, live; private int level; private float flash;
        public StructureView(Structure s, Transform parent)
        {
            S = s; Root = new GameObject(s.Kind.ToString()); Root.transform.SetParent(parent, false); Root.transform.position = s.Pos.U(); if (s.Kind == StructKind.Gate) Root.transform.rotation = Quaternion.Euler(0, s.Yaw * Mathf.Rad2Deg, 0); glow = Art.NewGlow(Look.Team(s.Team), 2); holo = Art.NewHolo(Look.Team(s.Team), 0.3f); Make();
        }
        private void Make()
        {
            if (live != null) Object.Destroy(live); level = S.Level; live = new GameObject("Live"); live.transform.SetParent(Root.transform, false); turn = null; var c = Look.Team(S.Team); Material stone = Art.Lit(Art.Hex(0xE9EDF7), 0, 0.35f, 0.02f), dark = Art.Lit(Art.Hex(0xA9B6D2), 0, 0.35f), steel = Art.Lit(Art.Hex(0x3A4870), 0, 0.65f, 0.45f), navy = Art.Lit(Art.Hex(0x1E2848), 0, 0.8f, 0.3f), roof = Art.Lit(Color.Lerp(c, Art.Hex(0x1C2C6C), 0.28f), 0.05f, 0.5f), gold = Art.Lit(Art.Hex(0xF2C35A), 0.08f, 0.75f, 0.6f); var k = new MeshKit();
            Transform Head(float y) { turn = Look.Pivot(live.transform, "Head", Vector3.up * y); return turn; }
            switch (S.Kind)
            {
                case StructKind.Core:   // 拠点サーバー：城の天守
                    k.Cyl(dark, Vector3.zero, 5.5f, 1.2f, -1, 8); k.Cyl(stone, Vector3.up, 4.9f, 8.4f, 4.3f, 8); k.Cyl(dark, Vector3.up * 9.2f, 4.5f, 0.9f, 5.1f, 8); k.Lathe(roof, Vector3.up * 10, 8, new Vector2(5.4f, 0), new Vector2(3, 2.4f)); k.Cyl(stone, Vector3.up * 11.6f, 2.9f, 4, 2.6f, 8); k.Lathe(roof, Vector3.up * 15.4f, 8, new Vector2(3.6f, 0), new Vector2(1.4f, 3), new Vector2(0, 7)); k.Cyl(gold, Vector3.up * 22, 0.1f, 2, -1, 8);
                    for (var i = 0; i < 8; i++) { k.At(Vector3.zero, Quaternion.Euler(0, i * 45, 0)); k.Box(navy, new Vector3(0, 4.9f, 4.25f), new Vector3(2.5f, 6, 0.6f), 0.1f); for (var j = 0; j < 6; j++) { k.Box(steel, new Vector3(0, 2.6f + j * 0.95f, 4.5f), new Vector3(2.1f, 0.62f, 0.2f), 0.04f); k.Box(glow, new Vector3(-0.6f + (i + j) % 3 * 0.35f, 2.6f + j * 0.95f, 4.62f), new Vector3(0.7f, 0.13f, 0.04f), 0.01f); } k.Box(Art.Glow(Art.Hex(0xFFE3A0), 1.6f), new Vector3(0, 13.6f, 2.55f), new Vector3(0.6f, 1.5f, 0.2f), 0.06f); }
                    k.M = Matrix4x4.identity; k.Ring(glow, Vector3.up * 1.4f, 5.2f, 0.14f, 48); k.Ring(glow, Vector3.up * 10.1f, 5.4f, 0.14f, 8); k.Build(live.transform, "Core"); Head(20); k.Ring(glow, Vector3.zero, 3.2f, 0.12f, 44); for (var i = 0; i < 4; i++) { var a = i * 1.571f; k.Box(gold, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.2f, Vector3.one * 0.45f, 0.08f); } k.Build(turn, "Halo"); break;
                case StructKind.Gate:   // ファイアウォール：炎の色の格子
                    k.Box(holo, Vector3.up * 3, new Vector3(8, 6, 0.1f), 0); for (var i = 0; i <= 8; i++) k.Box(glow, new Vector3(-4 + i, 3, 0), new Vector3(0.07f, 6, 0.07f), 0.01f); for (var i = 0; i <= 6; i++) k.Box(glow, new Vector3(0, i * 0.98f + 0.05f, 0), new Vector3(8, 0.07f, 0.07f), 0.01f);
                    k.Lathe(gold, new Vector3(0, 3, 0), 6, new Vector2(0, -0.2f), new Vector2(0.95f, 0), new Vector2(0, 0.2f)); foreach (var z in new[] { -1f, 1f }) { k.At(new Vector3(0, 3, z * 0.12f), Quaternion.Euler(z * 90, 0, 0)); k.Lathe(gold, Vector3.zero, 6, new Vector2(1, 0), new Vector2(0.8f, 0.12f), new Vector2(0, 0.14f)); } k.M = Matrix4x4.identity; k.Build(live.transform, "Fire", false); break;
                case StructKind.Tower:
                    k.Cyl(dark, Vector3.zero, 1.4f, 0.5f, -1, 8); k.Cyl(stone, Vector3.up * 0.4f, 1.1f, 4.2f, 0.85f, 8); k.Cyl(dark, Vector3.up * 4.4f, 1, 0.7f, 1.45f, 8); for (var i = 0; i < level; i++) k.Ring(glow, Vector3.up * (1.2f + i * 1.0f), 1.08f - i * 0.05f, 0.08f, 24); k.Build(live.transform, "Base");
                    Head(5.5f); k.Box(steel, Vector3.up * 0.3f, new Vector3(1.1f, 0.8f, 1.2f), 0.14f); foreach (var x in new[] { -0.3f, 0.3f }) { k.At(new Vector3(x, 0.35f, 0.5f), Quaternion.Euler(90, 0, 0)); k.Cyl(navy, Vector3.zero, 0.13f, 1.3f, -1, 12); k.Ring(glow, Vector3.up * 1.26f, 0.13f, 0.035f, 16); } k.M = Matrix4x4.identity; k.Ball(glow, new Vector3(0, 0.8f, 0), 0.2f, 1, 14); k.Build(turn, "Gun"); break;
                case StructKind.Watch:
                    k.Cyl(dark, Vector3.zero, 1.3f, 0.4f, -1, 8); k.Cyl(steel, Vector3.up * 0.3f, 0.5f, 4.4f, 0.25f, 12); for (var i = 0; i < level; i++) k.Ring(glow, Vector3.up * (1.2f + i), 0.55f, 0.07f, 20); k.Build(live.transform, "Base"); Head(5); k.Ball(stone, Vector3.zero, 0.75f, 1, 24); k.Ball(navy, new Vector3(0, 0, 0.4f), 0.5f, 1, 20); k.Ball(glow, new Vector3(0, 0, 0.72f), 0.24f, 1, 16); k.Ring(gold, Vector3.zero, 0.95f, 0.05f, 32); k.Build(turn, "Eye"); break;
                case StructKind.Repair:
                    k.Cyl(dark, Vector3.zero, 1.3f, 0.4f, -1, 8); k.Cyl(stone, Vector3.up * 0.3f, 0.9f, 1.1f, 0.7f, 8); for (var i = 0; i < level; i++) k.Ring(glow, Vector3.up * (0.5f + i * 0.35f), 0.95f - i * 0.05f, 0.06f, 24); k.Build(live.transform, "Base"); Head(2.4f); var heal = Art.Glow(Art.Hex(0x7CFF9A), 2); k.Box(heal, Vector3.zero, new Vector3(1.1f, 0.34f, 0.34f), 0.06f); k.Box(heal, Vector3.zero, new Vector3(0.34f, 1.1f, 0.34f), 0.06f); k.Ring(gold, Vector3.zero, 0.95f, 0.05f, 32); k.Build(turn, "Cross"); break;
                case StructKind.Jammer:
                    k.Cyl(dark, Vector3.zero, 1.3f, 0.4f, -1, 8); k.Cyl(navy, Vector3.up * 0.3f, 0.6f, 1.7f, 0.3f, 12); for (var i = 0; i < level; i++) k.Ring(glow, Vector3.up * (0.6f + i * 0.4f), 0.62f - i * 0.07f, 0.06f, 20); k.Build(live.transform, "Base"); Head(2.6f); for (var i = 0; i < 3; i++) { k.At(Vector3.zero, Quaternion.Euler(0, 0, i * 60)); k.Ring(i == 0 ? glow : gold, Vector3.zero, 0.9f, 0.05f, 32); } k.M = Matrix4x4.identity; k.Ball(Art.Glow(Art.Hex(0xFFE45C), 2), Vector3.zero, 0.35f, 1, 16); k.Build(turn, "Coil"); break;
                default:
                    k.Cyl(dark, Vector3.zero, 1.75f, 0.3f, -1, 8); k.Box(stone, Vector3.up * 1.3f, new Vector3(2.4f, 2.2f, 2.2f), 0.14f); k.Lathe(roof, Vector3.up * 2.4f, 4, new Vector2(2.1f, 0), new Vector2(0, 1.3f)); k.Box(navy, new Vector3(0, 1, 1.12f), new Vector3(1, 1.6f, 0.1f), 0.04f); k.Box(glow, new Vector3(0, 1, 1.18f), new Vector3(0.7f, 0.08f, 0.05f), 0.01f); for (var i = 0; i < level; i++) k.Ball(glow, new Vector3(-0.6f + i * 0.6f, 2.25f, 1.12f), 0.13f, 1, 10); k.Build(live.transform, "Base"); break;
            }
        }
        public void Update(float dt)
        {
            if (S.Level != level) Make(); if (S.Kind == StructKind.Gate) Root.SetActive(true);
            if (live.activeSelf != S.Alive) { live.SetActive(S.Alive); if (!S.Alive && S.Kind != StructKind.Gate && rubble == null) { var k = new MeshKit(); var rnd = new System.Random(S.Id); for (var i = 0; i < 12; i++) { var a = i * 0.52f; var r = S.Radius * (0.2f + (float)rnd.NextDouble() * 0.7f); k.At(new Vector3(Mathf.Cos(a) * r, 0.3f, Mathf.Sin(a) * r), Quaternion.Euler(rnd.Next(60), rnd.Next(360), rnd.Next(60))); k.Box(Art.Lit(Art.Hex(0x8E99B8)), Vector3.zero, Vector3.one * (0.5f + (float)rnd.NextDouble() * S.Radius * 0.32f), 0.1f); } k.M = Matrix4x4.identity; rubble = k.Build(Root.transform, "Rubble"); } if (rubble != null) rubble.SetActive(!S.Alive); }
            if (!S.Alive) return; var off = S.Off > 0; var c = off ? Art.Hex(0x59617A) : S.Hurt > 7.85f ? Color.white : Look.Team(S.Side); glow.SetColor("_BaseColor", Art.Bright(c, off ? 0.7f : 1.8f + Mathf.Sin(Time.time * 2 + S.Id) * 0.25f));
            if (S.Kind == StructKind.Gate) { var a = off ? 0.03f : 0.16f + 0.05f * Mathf.Sin(Time.time * 4); c.a = a; holo.SetColor("_BaseColor", c); }
            if (turn != null && !off) { if (S.Kind == StructKind.Tower && S.Target != null && S.Target.Alive) { var d = S.Target.Chest.U() - turn.position; turn.rotation = Quaternion.Slerp(turn.rotation, Quaternion.LookRotation(d), dt * 9); } else turn.Rotate(0, dt * (S.Kind == StructKind.Core ? 25 : 45), 0, Space.World); }
        }
    }

    /// <summary>中立サーバーの、占領で変わる部分。</summary>
    public sealed class SiteView
    {
        private readonly Match m; private readonly Site s; private readonly Material glow, holo, fill; private readonly Transform disc; private readonly List<(Relay r, Material g)> relays = new List<(Relay, Material)>();
        public SiteView(Match match, Site site, Transform root)
        {
            m = match; s = site; glow = Art.NewGlow(Look.Neutral, 1.8f); holo = Art.NewHolo(Look.Neutral, 0.2f); fill = Art.NewHolo(Look.Neutral, 0.3f); var p = s.Pos.U(); var k = new MeshKit(); var ring = s.Kind == SiteKind.Market || s.Kind == SiteKind.Info || s.Kind == SiteKind.Comm ? 5 : s.Radius;
            k.Ring(glow, p + Vector3.up * 0.06f, ring, 0.14f, 64, 0.35f); k.Lathe(holo, p, 64, new Vector2(ring, 0), new Vector2(ring, 1.1f)); k.Build(root, "Ring", false); k.Lathe(fill, Vector3.zero, 48, new Vector2(1, 0), new Vector2(0, 0.001f)); disc = k.Build(root, "Fill", false).transform; disc.position = p + Vector3.up * 0.075f;
            foreach (var r in s.Relays) { var g = Art.NewGlow(Look.Neutral, 1.8f); var rp = r.Pos.U(); k.Cyl(Art.Lit(Art.Hex(0xE9EDF7)), rp, 0.7f, 0.5f, -1, 8); k.Cyl(Art.Lit(Art.Hex(0x3A4870), 0, 0.65f, 0.45f), rp + Vector3.up * 0.4f, 0.4f, 1.6f, 0.25f, 12); k.Ring(g, rp + Vector3.up * 1.1f, 0.5f, 0.07f, 24); k.Ball(g, rp + Vector3.up * 2.3f, 0.34f, 1, 18); k.Build(root, "Relay"); relays.Add((r, g)); }
        }
        public void Update(float dt)
        {
            var c = Look.Team(s.Owner); glow.SetColor("_BaseColor", Art.Bright(c, 1.8f)); c.a = s.Contested ? 0.22f + 0.12f * Mathf.Sin(Time.time * 12) : 0.16f; holo.SetColor("_BaseColor", c); var k = s.Cap / s.Need; disc.gameObject.SetActive(k > 0.01f); disc.localScale = new Vector3(k * s.Radius, 1, k * s.Radius); var f = Look.Team(s.CapTeam); f.a = 0.38f; fill.SetColor("_BaseColor", f);
            foreach (var (r, g) in relays) { var on = r.Team >= 0 ? r.Team : s.Owner; g.SetColor("_BaseColor", Art.Bright(Look.Team(on), r.Team >= 0 ? 3 : 1.4f)); }
        }
    }

    /// <summary>火花・爆発・光の柱。粒は1つの ParticleSystem にまとめる。</summary>
    public sealed class Fx
    {
        private readonly ParticleSystem ps; private readonly Transform root; private sealed class Wave { public GameObject G; public Material M; public float T, Life, Size, Alpha; public int Kind; public Color C; } private readonly List<Wave> waves = new List<Wave>(); private static Mesh ball, tube, ring; private static Texture2D dot;
        public float Shake;
        public Fx(Transform parent)
        {
            root = parent; var g = new GameObject("Sparks"); g.transform.SetParent(parent, false); ps = g.AddComponent<ParticleSystem>(); ps.Stop(); var main = ps.main; main.maxParticles = 1800; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.gravityModifier = 0.25f; var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false; var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            if (dot == null) { dot = new Texture2D(32, 32, TextureFormat.RGBA32, false); for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++) { var d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f; dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 1.4f))); } dot.Apply(); }
            var m = new Material(Resources.Load<Material>("Materials/Spark")); m.SetTexture("_BaseMap", dot); var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; ps.Play();
        }
        public void Spark(Vector3 p, Vector3 v, Color c, float size, float life) { c.a = 1; ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startColor = c, startSize = size, startLifetime = life }, 1); }
        public void Burst(Vector3 p, Color c, int n, float speed, float size) { for (var i = 0; i < n; i++) Spark(p, Random.insideUnitSphere * speed, Color.Lerp(c, Color.white, Random.value * 0.4f), size * Random.Range(0.6f, 1.3f), Random.Range(0.25f, 0.6f)); }
        private static Mesh Take(ref Mesh cache, System.Action<MeshKit, Material> make) { if (cache != null) return cache; var k = new MeshKit(); make(k, Art.Holo(Color.white, 0.5f)); var g = k.Build(null, "tmp", false); cache = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); return cache; }
        private void Add(int kind, Vector3 p, Color c, float size, float life, float alpha)
        {
            var mesh = kind == 0 ? Take(ref ball, (k, m) => k.Ball(m, Vector3.zero, 1, 1, 24)) : kind == 1 ? Take(ref tube, (k, m) => k.Lathe(m, Vector3.zero, 32, new Vector2(1, 0), new Vector2(1, 1))) : Take(ref ring, (k, m) => k.Lathe(m, Vector3.zero, 72, new Vector2(1, 0), new Vector2(0.96f, 0.02f), new Vector2(0.9f, 0))); var g = new GameObject("Wave"); g.transform.SetParent(root, false); g.transform.position = p; g.transform.localScale = Vector3.one * 0.01f; g.AddComponent<MeshFilter>().sharedMesh = mesh; var mat = Art.NewHolo(c, alpha); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; waves.Add(new Wave { G = g, M = mat, Life = life, Size = size, Alpha = alpha, Kind = kind, C = c });
        }
        public void Boom(Vector3 p, Color c, float r) { Add(0, p, c, r, 0.4f, 0.4f); Add(0, p, Color.white, r * 0.55f, 0.22f, 0.5f); Burst(p, c, 26, r * 2.6f, 0.5f); Shake = Mathf.Max(Shake, Mathf.Clamp01(1.2f - Vector3.Distance(p, Sfx.Ear) / 25) * 0.35f); }
        public void Ring(Vector3 p, Color c, float r) => Add(2, p, c, r, 1.1f, 0.6f);
        public void Pillar(Vector3 p, Color c, float k = 1) { Add(1, p, c, 3.2f * k, 1.5f, 0.35f); Burst(p + Vector3.up, c, (int)(30 * k), 6, 0.3f); }
        public void Update(float dt)
        {
            Shake = Mathf.Max(0, Shake - dt * 0.9f);
            for (var i = waves.Count - 1; i >= 0; i--) { var w = waves[i]; w.T += dt; var t = w.T / w.Life; if (t >= 1) { Object.Destroy(w.G); Object.Destroy(w.M); waves.RemoveAt(i); continue; } var e = 1 - (1 - t) * (1 - t); w.G.transform.localScale = w.Kind == 1 ? new Vector3(w.Size * (1 - t * 0.7f), 30 * e, w.Size * (1 - t * 0.7f)) : Vector3.one * Mathf.Max(0.01f, w.Size * e); var c = w.C; c.a = w.Alpha * (1 - t); w.M.SetColor("_BaseColor", c); }
        }
        public void Destroy() { foreach (var w in waves) Object.Destroy(w.M); waves.Clear(); }
    }
}
