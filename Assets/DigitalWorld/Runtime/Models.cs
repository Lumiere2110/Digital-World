using System.Collections.Generic;
using DigitalWorld.Core;
using UnityEngine;

namespace DigitalWorld.Game
{
    public static class Look
    {
        public static readonly Color[] Teams = { Art.Hex(0x35D6FF), Art.Hex(0xFF4FA0), Art.Hex(0xFFB52E), Art.Hex(0x5CF08A) };
        public static readonly Color Neutral = Art.Hex(0xC9D4F0);
        public static Color Team(int t) => t < 0 || t > 3 ? Neutral : Teams[t];
        public static Vector3 U(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public static System.Numerics.Vector3 N(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        public static Color Item(ItemDef d)
        {
            switch (d.Element) { case Element.Infect: return Art.Hex(0x8CFF4A); case Element.Glitch: return Art.Hex(0xC15CFF); case Element.Overload: return Art.Hex(0xFF7A3D); case Element.Track: return Art.Hex(0xFFE04A); case Element.Intrude: return Art.Hex(0xFF4A5C); case Element.Cipher: return Art.Hex(0x4AFFE0); default: return Art.Hex(0xBFE4FF); }
        }
        public static Transform Pivot(Transform parent, string name, Vector3 p) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = p; return t; }
    }

    /// <summary>武器の形。剣は +Y、銃は +Z を向く。</summary>
    public static class WeaponModels
    {
        public static GameObject Build(Transform parent, string id, float scale = 1)
        {
            var d = Items.Get(id); var c = Look.Item(d); var k = new MeshKit(); Material metal = Art.Lit(Art.Hex(0xD5DEF2), 0.02f, 0.85f, 0.7f), dark = Art.Lit(Art.Hex(0x232B45), 0, 0.7f, 0.4f), glow = Art.Glow(c, 2.6f), body = Art.Lit(Art.Hex(0x5C6B96), 0, 0.6f, 0.4f);
            void B(Material m, float x, float y, float z, float w, float h, float l, float bevel = 0.015f) => k.Box(m, new Vector3(x, y, z), new Vector3(w, h, l), bevel);
            if (d.Kind == ItemKind.Melee)
            {
                k.Cyl(dark, new Vector3(0, -0.16f, 0), 0.032f, 0.32f, -1, 10); k.Ball(glow, new Vector3(0, -0.18f, 0), 0.045f, 1, 10);
                switch (id)
                {
                    case "split": B(metal, 0, 0.18f, 0, 0.1f, 0.05f, 0.34f); foreach (var s in new[] { -0.1f, 0, 0.1f }) { B(metal, 0, 0.62f, s, 0.03f, 0.8f, 0.07f); B(glow, 0, 0.62f, s + 0.035f, 0.034f, 0.76f, 0.014f, 0.004f); } break;
                    case "virus": B(dark, 0, 0.18f, 0, 0.09f, 0.06f, 0.3f); B(metal, 0, 0.66f, 0, 0.03f, 0.9f, 0.13f); for (var i = 0; i < 5; i++) { k.Ball(glow, new Vector3(0, 0.3f + i * 0.17f, 0.08f - (i % 2) * 0.16f), 0.045f, 1, 10); } B(glow, 0, 0.66f, 0, 0.036f, 0.86f, 0.02f, 0.004f); break;
                    case "glitch": B(dark, 0, 0.18f, 0, 0.09f, 0.06f, 0.28f); for (var i = 0; i < 6; i++) B(i % 2 == 0 ? glow : metal, 0, 0.29f + i * 0.17f, (i % 3 - 1) * 0.045f, 0.04f, 0.15f, 0.12f); break;
                    case "breaker": k.Cyl(dark, new Vector3(0, 0, 0), 0.036f, 1.0f, -1, 10); B(body, 0, 1.0f, 0, 0.3f, 0.3f, 0.56f, 0.05f); B(glow, 0, 1.0f, 0.29f, 0.22f, 0.22f, 0.03f); B(glow, 0, 1.0f, -0.29f, 0.22f, 0.22f, 0.03f); B(metal, 0, 1.0f, 0, 0.33f, 0.09f, 0.4f, 0.03f); break;
                    default: B(dark, 0, 0.18f, 0, 0.08f, 0.055f, 0.3f); B(metal, 0, 0.62f, 0, 0.032f, 0.84f, 0.12f); B(glow, 0, 0.62f, 0, 0.038f, 0.8f, 0.022f, 0.004f); k.Lathe(metal, new Vector3(0, 1.03f, 0), 4, new Vector2(0.055f, 0), new Vector2(0, 0.14f)); break;
                }
            }
            else
            {
                B(dark, 0, -0.1f, 0, 0.06f, 0.2f, 0.09f);
                switch (id)
                {
                    case "ddos": B(body, 0, 0.04f, 0.18f, 0.13f, 0.17f, 0.6f, 0.03f); for (var i = 0; i < 3; i++) { var a = i * 2.094f; k.At(new Vector3(Mathf.Cos(a) * 0.045f, 0.05f + Mathf.Sin(a) * 0.045f, 0.46f), Quaternion.Euler(90, 0, 0)); k.Cyl(metal, Vector3.zero, 0.026f, 0.36f, -1, 10); } k.M = Matrix4x4.identity; B(glow, 0, 0.135f, 0.15f, 0.05f, 0.03f, 0.4f); B(dark, 0, -0.1f, 0.24f, 0.1f, 0.2f, 0.14f); break;
                    case "track": B(body, 0, 0.04f, 0.2f, 0.09f, 0.13f, 0.7f, 0.03f); k.At(new Vector3(0, 0.05f, 0.5f), Quaternion.Euler(90, 0, 0)); k.Cyl(metal, Vector3.zero, 0.025f, 0.34f, -1, 12); k.At(new Vector3(0, 0.2f, 0.16f), Quaternion.Euler(-90, 0, 0)); k.Lathe(metal, Vector3.zero, 20, new Vector2(0, 0), new Vector2(0.08f, 0.02f), new Vector2(0.13f, 0.08f)); k.Ball(glow, new Vector3(0, 0.1f, 0), 0.03f, 1, 10); k.M = Matrix4x4.identity; break;
                    case "cipher": B(body, 0, 0.04f, 0.24f, 0.09f, 0.13f, 0.86f, 0.03f); B(metal, 0, 0.08f, 0.9f, 0.045f, 0.05f, 0.7f); B(metal, 0, 0, 0.9f, 0.045f, 0.03f, 0.6f); B(glow, 0, 0.042f, 0.86f, 0.02f, 0.025f, 0.56f, 0.004f); k.At(new Vector3(0, 0.17f, 0.02f), Quaternion.Euler(90, 0, 0)); k.Cyl(dark, Vector3.zero, 0.045f, 0.34f, -1, 14); k.M = Matrix4x4.identity; B(dark, 0, 0, -0.24f, 0.08f, 0.17f, 0.2f, 0.03f); break;
                    case "exploit": k.At(new Vector3(0, 0.08f, -0.24f), Quaternion.Euler(90, 0, 0)); k.Cyl(body, Vector3.zero, 0.12f, 1.0f, -1, 18); k.Ring(glow, new Vector3(0, 0.98f, 0), 0.12f, 0.022f, 24); k.Ring(metal, new Vector3(0, 0.5f, 0), 0.125f, 0.025f, 24); k.Ring(metal, new Vector3(0, 0.12f, 0), 0.125f, 0.025f, 24); k.Cyl(Art.Lit(Art.Hex(0x0A0E1C)), new Vector3(0, 0.99f, 0), 0.095f, 0.02f, -1, 18); k.M = Matrix4x4.identity; break;
                    default: B(body, 0, 0.04f, 0.12f, 0.08f, 0.12f, 0.4f, 0.025f); B(metal, 0, 0.07f, 0.35f, 0.05f, 0.05f, 0.12f); B(glow, 0, 0.105f, 0.1f, 0.03f, 0.02f, 0.26f, 0.004f); break;
                }
            }
            var g = k.Build(parent, "Weapon " + id); g.transform.localScale = Vector3.one * scale; return g;
        }
    }

    /// <summary>プレイヤーと CPU の体。四角い頭の「パケット」。動きはすべて計算で作る。</summary>
    public sealed class FighterView
    {
        public readonly Fighter F; public readonly GameObject Root; private readonly Transform body, head, armL, armR, legL, legR, hold, cape; private readonly GameObject shield, bubble; private readonly Material shieldMat, bubbleMat, slashMat, seal; private readonly GameObject slash; private GameObject weapon, backpack; private string weaponId, armorId = "?"; private float phase, lean, aimT; private bool alive = true;
        public Vector3 Pos; public Transform Muzzle => hold;
        public FighterView(Fighter f, Transform parent)
        {
            F = f; var c = f.Team < 0 ? Art.Hex(0xE8604A) : Look.Team(f.Team); Root = new GameObject("Fighter " + f.Name); Root.transform.SetParent(parent, false); var size = f.Boss ? 1.75f : 1; Root.transform.localScale = Vector3.one * size;
            Material white = Art.Lit(f.Guard ? Art.Hex(0x6B7596) : Art.Hex(0xF1F5FF), 0.03f, 0.7f, 0.05f), paint = Art.Lit(c, 0.3f, 0.6f), dark = Art.Lit(Art.Hex(0x222A46), 0, 0.6f, 0.3f), glow = Art.Glow(c, 2.6f), black = Art.Lit(Art.Hex(0x080C1A), 0, 0.95f, 0.1f); var k = new MeshKit();
            body = Look.Pivot(Root.transform, "Body", new Vector3(0, 0.82f, 0));
            k.Box(white, new Vector3(0, 0.02f, 0), new Vector3(0.56f, 0.56f, 0.38f), 0.12f); k.Box(paint, new Vector3(0, -0.2f, 0), new Vector3(0.59f, 0.1f, 0.41f), 0.04f); k.Box(dark, new Vector3(0, -0.29f, 0), new Vector3(0.44f, 0.12f, 0.32f), 0.05f);
            // 胸の封筒マーク（パケットのしるし）
            k.Box(paint, new Vector3(0, 0.07f, 0.185f), new Vector3(0.27f, 0.19f, 0.03f), 0.012f); k.Tube(glow, new[] { new Vector3(-0.115f, 0.145f, 0.205f), new Vector3(0, 0.055f, 0.205f), new Vector3(0.115f, 0.145f, 0.205f) }, 0.011f);
            foreach (var s in new[] { -1f, 1f }) k.Box(paint, new Vector3(s * 0.33f, 0.22f, 0), new Vector3(0.2f, 0.15f, 0.3f), 0.06f); k.Build(body, "Torso");
            head = Look.Pivot(body, "Head", new Vector3(0, 0.33f, 0)); k.Box(white, new Vector3(0, 0.25f, 0), new Vector3(0.58f, 0.48f, 0.5f), 0.13f); k.Box(black, new Vector3(0, 0.25f, 0.235f), new Vector3(0.46f, 0.27f, 0.06f), 0.028f); foreach (var s in new[] { -1f, 1f }) { k.Box(glow, new Vector3(s * 0.105f, 0.26f, 0.27f), new Vector3(0.07f, 0.13f, 0.012f), 0.005f); k.Box(paint, new Vector3(s * 0.3f, 0.25f, 0), new Vector3(0.07f, 0.2f, 0.2f), 0.03f); }
            k.Box(paint, new Vector3(0, 0.485f, 0), new Vector3(0.14f, 0.05f, 0.36f), 0.02f); if (f.Boss) for (var i = -2; i <= 2; i++) k.Lathe(Art.Lit(Art.Hex(0xFFD23D), 0.5f, 0.8f, 0.6f), new Vector3(i * 0.11f, 0.5f, 0.1f), 8, new Vector2(0.05f, 0), new Vector2(0, i % 2 == 0 ? 0.24f : 0.15f)); k.Build(head, "Skull");
            Transform Limb(Transform p, string n, Vector3 at, float len, float w, Material hand) { var t = Look.Pivot(p, n, at); k.Box(dark, new Vector3(0, -len * 0.45f, 0), new Vector3(w, len, w), 0.04f); k.Box(hand, new Vector3(0, -len * 0.95f, n[0] == 'l' ? 0.04f : 0), new Vector3(w * 1.35f, w * 1.1f, n[0] == 'l' ? w * 2 : w * 1.35f), 0.05f); k.Build(t, "Mesh"); return t; }
            armL = Limb(body, "armL", new Vector3(-0.36f, 0.19f, 0), 0.4f, 0.12f, white); armR = Limb(body, "armR", new Vector3(0.36f, 0.19f, 0), 0.4f, 0.12f, white); legL = Limb(Root.transform, "legL", new Vector3(-0.15f, 0.5f, 0), 0.42f, 0.15f, paint); legR = Limb(Root.transform, "legR", new Vector3(0.15f, 0.5f, 0), 0.42f, 0.15f, paint);
            hold = Look.Pivot(armR, "Hold", new Vector3(0, -0.4f, 0)); hold.localRotation = Quaternion.Euler(90, 0, 0);
            cape = Look.Pivot(body, "Cape", new Vector3(0, 0.24f, -0.2f)); k.Box(paint, new Vector3(0, -0.24f, -0.02f), new Vector3(0.42f, 0.5f, 0.03f), 0.012f); k.Box(glow, new Vector3(0, -0.48f, -0.02f), new Vector3(0.42f, 0.03f, 0.036f), 0.01f); k.Build(cape, "Cloth");
            shieldMat = Art.NewHolo(c, 0.35f); k.Lathe(shieldMat, Vector3.zero, 6, new Vector2(0, 0.06f), new Vector2(0.62f, 0)); k.Ring(glow, Vector3.zero, 0.62f, 0.016f, 6); shield = k.Build(body, "Shield", false); shield.transform.localPosition = new Vector3(0, 0.1f, 0.68f); shield.transform.localRotation = Quaternion.Euler(90, 0, 0);
            bubbleMat = Art.NewHolo(Color.white, 0.13f); k.Ball(bubbleMat, Vector3.zero, 1.05f, 1, 24); bubble = k.Build(Root.transform, "Bubble", false); bubble.transform.localPosition = new Vector3(0, 0.85f, 0);
            slashMat = Art.NewHolo(c, 0.7f); slash = Arc(slashMat); slash.transform.SetParent(Root.transform, false); slash.transform.localPosition = new Vector3(0, 0.95f, 0); shield.SetActive(false); slash.SetActive(false);
        }
        private static GameObject Arc(Material m)
        {
            var v = new List<Vector3>(); var t = new List<int>(); const int n = 18; for (var i = 0; i <= n; i++) { var a = Mathf.Lerp(-70, 70, i / (float)n) * Mathf.Deg2Rad; var w = Mathf.Sin(i / (float)n * Mathf.PI); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); v.Add(d * 2.9f); v.Add(d * (2.9f - 1.0f * w)); }
            for (var i = 0; i < n; i++) { var o = i * 2; t.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 }); } var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject("Slash"); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
        public void Update(float alpha, float dt, bool hide)
        {
            if (F.Alive != alive) { alive = F.Alive; } Root.SetActive(F.Alive && !hide); Pos = Vector3.Lerp(F.Prev.U(), F.Pos.U(), alpha); if (!F.Alive) return; var root = Root.transform; root.position = Pos; root.rotation = Quaternion.Euler(0, Mathf.LerpAngle(F.PrevYaw * Mathf.Rad2Deg, F.Yaw * Mathf.Rad2Deg, alpha), 0);
            if (F.Hand.Id != weaponId) { if (weapon != null) Object.Destroy(weapon); weaponId = F.Hand.Id; weapon = WeaponModels.Build(hold, weaponId); }
            if ((F.Armor?.Id ?? "") != armorId) { armorId = F.Armor?.Id ?? ""; if (backpack != null) Object.Destroy(backpack); if (armorId != "") backpack = Armor(armorId); }
            var local = root.InverseTransformDirection(F.Vel.U()); var speed = new Vector2(local.x, local.z).magnitude; phase += dt * speed * 1.55f; var air = !F.Grounded; var sw = Mathf.Sin(phase) * Mathf.Clamp01(speed / 6) * 42; var fwd = local.z < -1 ? -1 : 1;
            legL.localRotation = Quaternion.Euler(air ? -35 : -sw * fwd, 0, 0); legR.localRotation = Quaternion.Euler(air ? 20 : sw * fwd, 0, 0); lean = Mathf.Lerp(lean, Mathf.Clamp(local.z * 1.4f, -10, 14), dt * 9);
            var spin = F.DodgeT > 0 ? (1 - F.DodgeT / 0.34f) * 360 : 0; body.localPosition = new Vector3(0, 0.82f + Mathf.Abs(Mathf.Cos(phase)) * 0.05f * Mathf.Clamp01(speed / 6) + Mathf.Sin(Time.time * 2 + F.Id) * 0.008f - (spin > 0 ? 0.2f : 0), 0); body.localRotation = Quaternion.Euler(lean + spin, 0, Mathf.Clamp(-local.x * 1.2f, -9, 9));
            var pitch = F.Pitch * Mathf.Rad2Deg; head.localRotation = Quaternion.Euler(Mathf.Clamp(-pitch * 0.6f - lean, -35, 35), 0, 0); cape.localRotation = Quaternion.Slerp(cape.localRotation, Quaternion.Euler(Mathf.Clamp(6 + speed * 5, 6, 68) + Mathf.Sin(phase * 1.3f) * 4, 0, 0), dt * 7);
            var gun = F.Active == 1; aimT = Mathf.MoveTowards(aimT, gun && (F.Combat > 0 || F.Aiming || F.Cool > 0 || F.Cmd.Attack) ? 1 : 0, dt * 7); var rest = Quaternion.Euler(sw * 0.8f - 12, 0, 4);
            if (gun) { armR.localRotation = Quaternion.Slerp(rest, Quaternion.Euler(-90 - pitch - lean + (F.Reloading > 0 ? 40 : 0) - Mathf.Clamp01(F.Cool * 6 - 0.4f) * 5, -8, 0), aimT); armL.localRotation = Quaternion.Slerp(Quaternion.Euler(-sw * 0.8f - 8, 0, -4), Quaternion.Euler(-82 - pitch - lean, 42, 0), aimT); }
            else if (F.Swing > 0) { var t = 1 - F.Swing / 0.34f; var e = t < 0.3f ? Mathf.Lerp(0, -0.25f, t / 0.3f) : Mathf.Lerp(-0.25f, 1, 1 - Mathf.Pow(1 - (t - 0.3f) / 0.7f, 3)); var s = F.Combo % 2 == 0 ? 1 : -1; armR.localRotation = Quaternion.Euler(-95 + e * 28, s * (75 - e * 150), 0); armL.localRotation = Quaternion.Euler(-40, -30, 0); body.localRotation *= Quaternion.Euler(0, s * (24 - e * 48), 0); }
            else { armR.localRotation = F.Guarding ? Quaternion.Euler(-70, -50, 0) : rest; armL.localRotation = F.Guarding ? Quaternion.Euler(-80, 40, 0) : Quaternion.Euler(-sw * 0.8f - 8, 0, -4); }
            shield.SetActive(F.Guarding); bubble.SetActive(F.Safe > 0 || F.Hurt > 0.27f); if (bubble.activeSelf) { var c = F.Safe > 0 ? Color.white : Art.Hex(0xFF5C5C); c.a = F.Safe > 0 ? (F == GameManager.I.Me ? 0.04f : 0.1f) : 0.22f; bubbleMat.SetColor("_BaseColor", c); }
            var sl = F.Active == 0 && F.Swing > 0.03f && F.Swing < 0.24f; slash.SetActive(sl); if (sl) { var a = F.Swing / 0.24f; var c = Look.Item(F.Melee.Def); c.a = a * 0.75f; slashMat.SetColor("_BaseColor", c); slash.transform.localRotation = Quaternion.Euler(F.Combo % 2 == 0 ? -10 : 10, (F.Combo % 2 == 0 ? 1 : -1) * (a - 0.5f) * 80, F.Combo % 2 == 0 ? 14 : -14); }
        }
        private GameObject Armor(string id)
        {
            var k = new MeshKit(); var c = Art.Hex(id == "armor" ? 0xFF8A3D : id == "vaccine" ? 0x7CFFB0 : id == "vault" ? 0xFFE04A : 0x9A7BFF); Material m = Art.Lit(Color.Lerp(c, Color.white, 0.25f), 0.12f, 0.75f, 0.35f), g = Art.Glow(c, 2.4f), d = Art.Lit(Art.Hex(0x2A3354), 0, 0.7f, 0.4f);
            if (id == "armor") { k.Box(m, new Vector3(0, 0.1f, 0.03f), new Vector3(0.62f, 0.34f, 0.44f), 0.09f); foreach (var s in new[] { -1f, 1f }) k.Box(m, new Vector3(s * 0.38f, 0.28f, 0), new Vector3(0.24f, 0.18f, 0.36f), 0.07f); k.Box(g, new Vector3(0, 0.1f, 0.255f), new Vector3(0.3f, 0.03f, 0.02f), 0.005f); }
            else if (id == "vaccine") { foreach (var s in new[] { -1f, 1f }) { k.Cyl(m, new Vector3(s * 0.12f, -0.12f, -0.3f), 0.085f, 0.4f, -1, 14); k.Ball(g, new Vector3(s * 0.12f, 0.3f, -0.3f), 0.07f, 1, 12); } }
            else if (id == "vault") { k.Box(m, new Vector3(0, 0.03f, -0.32f), new Vector3(0.42f, 0.42f, 0.22f), 0.05f); k.Ring(g, new Vector3(0, 0.26f, -0.32f), 0.1f, 0.022f, 20); k.Box(d, new Vector3(0, 0.03f, -0.44f), new Vector3(0.14f, 0.16f, 0.02f), 0.01f); }
            else { k.Lathe(m, new Vector3(0, 0.05f, 0), 20, new Vector2(0.46f, -0.05f), new Vector2(0.36f, 0.2f), new Vector2(0.22f, 0.28f)); k.Ring(g, new Vector3(0, 0, 0), 0.47f, 0.014f, 28); }
            return k.Build(body, "Armor");
        }
        public void Destroy() { Object.Destroy(Root); }
    }

    /// <summary>白いダンボールを運ぶパケット君。</summary>
    public sealed class PacketView
    {
        private static readonly Dictionary<PacketKind, GameObject> prefabs = new Dictionary<PacketKind, GameObject>();
        public readonly Packet P; public readonly GameObject Root; private readonly Transform body, box; public Vector3 Pos;
        public static void Clear() => prefabs.Clear();
        public static Color Band(PacketKind k) => Art.Hex(k == PacketKind.Weapon ? 0xFF5C5C : k == PacketKind.Info ? 0x4AA8FF : k == PacketKind.Cipher ? 0x3DE8C8 : k == PacketKind.Heavy ? 0x9A6BFF : k == PacketKind.Fast ? 0xFFD23D : 0xD9A86B);
        public PacketView(Packet p, Transform parent)
        {
            P = p; var kind = p.Kind == PacketKind.Fake ? PacketKind.Normal : p.Kind; if (!prefabs.TryGetValue(kind, out var pre) || pre == null) prefabs[kind] = pre = Make(kind, parent); Root = Object.Instantiate(pre, parent); Root.SetActive(true); Root.name = "Packet"; body = Root.transform.GetChild(0); box = body.GetChild(1);
        }
        private static GameObject Make(PacketKind kind, Transform parent)
        {
            var g = new GameObject("PacketPrefab"); g.transform.SetParent(parent, false); g.SetActive(false); var b = Look.Pivot(g.transform, "Body", Vector3.zero); var k = new MeshKit(); Material white = Art.Lit(Art.Hex(0xFCFDFF), 0.1f, 0.4f), eye = Art.Lit(Art.Hex(0x1A2038), 0, 0.9f), cheek = Art.Lit(Art.Hex(0xFFA8B8), 0.2f), card = Art.Lit(Art.Hex(0xF4F1EA), 0.05f, 0.15f), band = Art.Lit(Band(kind), 0.35f, 0.4f), edge = Art.Lit(Art.Hex(0xCFC8B8), 0, 0.1f);
            k.Lathe(white, Vector3.zero, 24, MeshKit.Smooth(new Vector2(0, 0.08f), new Vector2(0.24f, 0.12f), new Vector2(0.31f, 0.32f), new Vector2(0.28f, 0.56f), new Vector2(0.16f, 0.72f), new Vector2(0, 0.76f)));
            foreach (var s in new[] { -1f, 1f }) { k.Ball(eye, new Vector3(s * 0.095f, 0.5f, 0.262f), 0.036f, 1.35f, 10); k.Ball(cheek, new Vector3(s * 0.17f, 0.42f, 0.245f), 0.03f, 0.6f, 8); k.Ball(white, new Vector3(s * 0.13f, 0.06f, 0.05f), 0.1f, 0.65f, 12); k.At(new Vector3(s * 0.27f, 0.52f, 0), Quaternion.Euler(0, 0, -s * 24)); k.Cyl(white, Vector3.zero, 0.055f, 0.34f, 0.05f, 10); k.M = Matrix4x4.identity; }
            k.Build(b, "Mesh"); var w = kind == PacketKind.Heavy ? 1.0f : kind == PacketKind.Fast ? 0.46f : 0.66f; var h = w * 0.74f;
            k.Box(card, new Vector3(0, h / 2, 0), new Vector3(w, h, w * 0.86f), 0.025f); k.Box(band, new Vector3(0, h / 2, 0), new Vector3(w * 0.2f, h + 0.012f, w * 0.86f + 0.012f), 0.01f); k.Box(edge, new Vector3(0, h * 0.86f, 0), new Vector3(w + 0.01f, 0.02f, w * 0.86f + 0.01f), 0.004f); k.Box(band, new Vector3(w * 0.3f, h * 0.35f, w * 0.43f), new Vector3(w * 0.22f, h * 0.25f, 0.014f), 0.004f);
            var bx = k.Build(b, "Box"); bx.transform.localPosition = new Vector3(0, 0.8f, 0.02f); return g;
        }
        public void Update(float alpha)
        {
            Root.SetActive(P.Age > 0); Pos = Vector3.Lerp(P.Prev.U(), P.Pos.U(), alpha); Root.transform.SetPositionAndRotation(Pos, Quaternion.Slerp(Root.transform.rotation, Quaternion.Euler(0, P.Yaw * Mathf.Rad2Deg, 0), 0.15f)); var t = Time.time * P.Speed * 2.6f + P.Id;
            body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(t)) * 0.09f, 0); body.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t) * 6); box.gameObject.SetActive(!P.Opened); if (P.Gone > 13) Root.transform.localScale = Vector3.one * Mathf.Max(0.01f, 14 - P.Gone);
        }
    }
}
