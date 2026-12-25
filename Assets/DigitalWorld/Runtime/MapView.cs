using System.Collections.Generic;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;

namespace DigitalWorld.Game
{
    /// <summary>動かない景色：地面、回線（道）、城、施設の建物、障害物。配置は Layout から読む。</summary>
    public static class MapView
    {
        private static Material Stone => Art.Lit(Art.Hex(0xE9EDF7), 0, 0.35f, 0.02f);
        private static Material StoneDark => Art.Lit(Art.Hex(0xA9B6D2), 0, 0.35f, 0.02f);
        private static Material Steel => Art.Lit(Art.Hex(0x3A4870), 0, 0.65f, 0.45f);
        private static Material Navy => Art.Lit(Art.Hex(0x1E2848), 0, 0.7f, 0.35f);
        private static Material Gold => Art.Lit(Art.Hex(0xF2C35A), 0.08f, 0.75f, 0.6f);
        public static Color SiteColor(SiteKind k) => Art.Hex(k == SiteKind.Resource ? 0x8FE36A : k == SiteKind.Market ? 0xFF9A4A : k == SiteKind.Info ? 0x5BB8FF : k == SiteKind.Defense ? 0xFF6B6B : k == SiteKind.Comm ? 0xB48CFF : 0xFFDC5A);

        public static void Build(Match m, Transform root)
        {
            Ground(root); Roads(m.Map, root); var rnd = new System.Random(m.Set.Seed);
            var k = new MeshKit(); var n = 0;
            foreach (var s in m.World.Solids)
            {
                if (s.Owner != null) continue; var c = s.C.U(); float w = s.Hx * 2, d = (s.Round ? s.Hx : s.Hz) * 2, h = s.Top; var hue = Art.Hex(new[] { 0x59E0FF, 0xFFC95C, 0x9BF07A, 0xD59BFF }[rnd.Next(4)]);
                switch (s.Look)
                {
                    case "wall":      // 折れた城壁
                        k.Box(Stone, c + Vector3.up * h / 2, new Vector3(w, h, d), 0.14f); k.Box(StoneDark, c + Vector3.up * 0.25f, new Vector3(w + 0.25f, 0.5f, d + 0.25f), 0.08f);
                        var along = w > d; var len = along ? w : d; for (var i = 0; i < (int)(len / 1.5f); i++) k.Box(Stone, c + (along ? Vector3.right : Vector3.forward) * (-len / 2 + 0.75f + i * 1.5f) + Vector3.up * (h + 0.2f), new Vector3(along ? 0.8f : w * 0.9f, 0.45f, along ? d * 0.9f : 0.8f), 0.08f);
                        k.Box(Art.Glow(hue, 1.6f), c + Vector3.up * h * 0.62f, new Vector3(w + 0.03f, 0.07f, d + 0.03f), 0.01f); break;
                    case "crate":     // データの箱
                        k.Box(Art.Lit(Art.Hex(0x7F92C4), 0, 0.55f, 0.25f), c + Vector3.up * h / 2, new Vector3(w, h, d), 0.1f); k.Box(Navy, c + Vector3.up * (h - 0.09f), new Vector3(w * 0.8f, 0.2f, d * 0.8f), 0.04f);
                        foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) k.Box(Gold, c + new Vector3(sx * w * 0.47f, h / 2, sz * d * 0.47f), new Vector3(0.18f, h + 0.04f, 0.18f), 0.04f); k.Box(Art.Glow(hue, 1.6f), c + Vector3.up * (h * 0.35f), new Vector3(w + 0.02f, 0.05f, d + 0.02f), 0.01f); break;
                    case "block":     // 記録装置の柱
                        k.Box(Steel, c + Vector3.up * h / 2, new Vector3(w, h, d), 0.16f); for (var y = 0.8f; y < h - 0.5f; y += 0.8f) k.Box(Navy, c + Vector3.up * y, new Vector3(w + 0.03f, 0.42f, d + 0.03f), 0.03f);
                        for (var y = 0.8f; y < h - 0.5f; y += 0.8f) for (var i = 0; i < 3; i++) k.Box(rnd.Next(3) == 0 ? Art.Glow(Art.Hex(0xFFC95C), 1.8f) : Art.Glow(hue, 1.8f), c + new Vector3((i - 1) * w * 0.24f, y, 0), new Vector3(w * 0.1f, 0.09f, d + 0.06f), 0.01f); k.Box(Stone, c + Vector3.up * (h + 0.05f), new Vector3(w + 0.2f, 0.25f, d + 0.2f), 0.08f); break;
                    case "tower":     // 石の見張り台
                        k.Cyl(Stone, c, s.Hx, h, s.Hx * 0.94f); k.Ring(StoneDark, c + Vector3.up * (h - 0.35f), s.Hx * 0.98f, 0.14f, 24); k.Ring(Art.Glow(hue, 1.8f), c + Vector3.up * h * 0.6f, s.Hx * 0.98f, 0.05f, 24); k.Cyl(StoneDark, c, s.Hx + 0.12f, 0.45f); break;
                    case "mine":      // 資源の結晶
                        k.Cyl(StoneDark, c, s.Hx + 0.25f, 0.7f); for (var i = 0; i < 7; i++) { var a = i * 0.9f; var tall = i == 0 ? h : h * (0.35f + 0.07f * (i * 3 % 5)); var rr = i == 0 ? 0 : 1.75f; k.At(c + new Vector3(Mathf.Cos(a) * rr, 0.3f, Mathf.Sin(a) * rr), Quaternion.Euler(Mathf.Sin(a) * rr * 7, i * 31, -Mathf.Cos(a) * rr * 7)); var r0 = i == 0 ? 1.25f : 0.7f; k.Lathe(Art.Lit(i % 2 == 0 ? Art.Hex(0x7BE8A8) : Art.Hex(0x59CFE8), 0.45f, 0.92f, 0.1f), Vector3.zero, 6, new Vector2(r0 * 0.75f, 0), new Vector2(r0, tall * 0.7f), new Vector2(0, tall)); } k.M = Matrix4x4.identity; break;
                    case "router": Router(k, c, h); break;
                }
                if (++n % 40 == 0) k.Build(root, "Blocks");
            }
            k.Build(root, "Blocks");
            for (var i = 0; i < 4; i++) Castle(root, i, i < m.Teams.Count ? m.Teams[i] : null);
            foreach (var s in m.Sites) Building(root, s); Border(root, rnd);
        }

        private static void Ground(Transform root)
        {
            const int n = 512; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { anisoLevel = 8 }; var px = new Color[n * n]; Color a = Art.Hex(0x9CCBB4), b = Art.Hex(0x86B9AC), line = Art.Hex(0xC9EFE0), dot = Art.Hex(0xF4FFF0);
            // 1枚＝20m。10mごとの升目と、細い回路の線
            for (var y = 0; y < n; y++) for (var x = 0; x < n; x++)
                {
                    var c = Color.Lerp(a, b, Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * ((x / 256 + y / 256) % 2 == 0 ? 0.6f : 1)); int gx = x % 256, gy = y % 256;
                    if (gx < 3 || gy < 3) c = Color.Lerp(c, line, 0.7f); else if (gx % 64 == 0 || gy % 64 == 0) c = Color.Lerp(c, line, 0.18f);
                    if ((gx == 32 && gy > 32 && gy < 128) || (gy == 128 && gx >= 32 && gx < 160) || (gx == 160 && gy >= 128 && gy < 224)) c = Color.Lerp(c, line, 0.6f); if ((new Vector2(gx - 32, gy - 32).sqrMagnitude < 10) || (new Vector2(gx - 160, gy - 224).sqrMagnitude < 10)) c = Color.Lerp(c, dot, 0.6f); px[y * n + x] = c;
                }
            t.SetPixels(px); t.Apply(); var mat = new Material(Art.Lit(Color.white, 0, 0.3f, 0)); mat.SetTexture("_BaseMap", t); mat.SetTextureScale("_BaseMap", Vector2.one * 0.8f);   // Face の UV は 16m で 1
            var k = new MeshKit(); for (var x = -3; x < 3; x++) for (var z = -3; z < 3; z++) k.Face(mat, Vector3.up, new Vector3(x * 42, 0, z * 42), new Vector3(x * 42, 0, z * 42 + 42), new Vector3(x * 42 + 42, 0, z * 42 + 42), new Vector3(x * 42 + 42, 0, z * 42)); k.Build(root, "Ground", false);
        }

        private static void Roads(Layout map, Transform root)
        {
            var k = new MeshKit(); Material road = Art.Lit(Art.Hex(0xF3F1E6), 0, 0.45f), glow = Art.Glow(Art.Hex(0x35D0E8), 1.5f), gold = Art.Glow(Art.Hex(0xFFC64A), 1.4f);
            void Strip(Material m, Vector3 a, Vector3 b, float off, float w, float y) { var d = (b - a).normalized; var r = new Vector3(d.z, 0, -d.x); a += r * off; b += r * off; a.y = b.y = y; k.Face(m, Vector3.up, a - r * w, b - r * w, b + r * w, a + r * w); }
            var i = 0;
            foreach (var (na, nb) in map.Links)
            {
                Vector3 a = map.Nodes[na].U(), b = map.Nodes[nb].U(); var d = (b - a).normalized; var y = 0.012f + i++ % 5 * 0.002f; if (na == 0) a += d * 13; Strip(road, a, b, 0, 2.6f, y); foreach (var s in new[] { -1f, 1f }) Strip(glow, a, b, s * 2.35f, 0.09f, y + 0.012f);
                for (var t = 4f; t < (b - a).magnitude - 3; t += 6) { var c = a + d * t; Strip(gold, c, c + d * 1.1f, 0, 0.07f, y + 0.012f); }
            }
            foreach (var p in map.Nodes) { var c = p.U(); k.Lathe(road, c + Vector3.up * 0.03f, 32, new Vector2(3.6f, 0), new Vector2(0, 0.001f)); k.Ring(glow, c + Vector3.up * 0.035f, 3.3f, 0.09f, 40, 0.25f); }
            k.Build(root, "Roads", false);
        }

        private static void Router(MeshKit k, Vector3 c, float h)
        {
            k.Cyl(Stone, c, 1.1f, h, 0.85f, 8); k.Cyl(StoneDark, c, 1.4f, 0.6f, -1, 8); k.Ring(Gold, c + Vector3.up * (h - 0.4f), 0.95f, 0.12f, 16); k.Lathe(Art.Lit(Art.Hex(0x5BD7F0), 0.7f, 0.95f), c + Vector3.up * (h + 0.35f), 6, new Vector2(0, 0), new Vector2(0.5f, 0.6f), new Vector2(0, 1.5f)); k.Ring(Art.Glow(Art.Hex(0x5BD7F0), 2), c + Vector3.up * h * 0.45f, 0.98f, 0.05f, 16);
        }

        private static void Castle(Transform root, int corner, Team team)
        {
            var c = team == null ? Art.Hex(0x8A94AE) : Look.Team(corner); Material roof = Art.Lit(Color.Lerp(c, Art.Hex(0x1C2C6C), 0.28f), 0.05f, 0.5f), glow = Art.Glow(c, team == null ? 0.6f : 1.9f), cloth = Art.Lit(c, 0.2f, 0.3f); var k = new MeshKit(); Vector3 P(float u, float v) => Layout.InBase(corner, u, v).U(); const float H = Layout.BaseHalf;
            void Wall(float u, float v, float lu, float lv)
            {
                var p = P(u, v); var alongX = lu > lv; var len = Mathf.Max(lu, lv); var dir = alongX ? Vector3.right : Vector3.forward; k.Box(Stone, p + Vector3.up * 3, new Vector3(lu, 6, lv), 0.12f); k.Box(StoneDark, p + Vector3.up * 0.5f, new Vector3(lu + 0.4f, 1, lv + 0.4f), 0.12f); k.Box(StoneDark, p + Vector3.up * 5.4f, new Vector3(lu + 0.35f, 0.3f, lv + 0.35f), 0.06f); k.Box(glow, p + Vector3.up * 4.9f, new Vector3(lu + 0.06f, 0.1f, lv + 0.06f), 0.01f);
                for (var i = 0; i < (int)(len / 2); i++) { var q = p + dir * (-len / 2 + 1 + i * 2) + Vector3.up * 6.4f; foreach (var s in new[] { -1f, 1f }) k.Box(Stone, q + (alongX ? Vector3.forward : Vector3.right) * s * 0.75f, new Vector3(alongX ? 1.1f : 0.45f, 0.9f, alongX ? 0.45f : 1.1f), 0.07f); }
                for (var i = 0; i < (int)(len / 8); i++) { var q = p + dir * (-len / 2 + 5 + i * 8) + Vector3.up * 3.2f; foreach (var s in new[] { -1f, 1f }) { var o = (alongX ? Vector3.forward : Vector3.right) * s * 1.05f; k.Box(cloth, q + o, alongX ? new Vector3(1.5f, 2.6f, 0.06f) : new Vector3(0.06f, 2.6f, 1.5f), 0.02f); k.Box(glow, q + o * 1.03f, alongX ? new Vector3(0.5f, 0.5f, 0.06f) : new Vector3(0.06f, 0.5f, 0.5f), 0.02f); } }
            }
            Wall(-H, 0, 2, H * 2 + 2); Wall(0, -H, H * 2 + 2, 2); Wall(H, 13, 2, 18); Wall(H, -13, 2, 18); Wall(13, H, 18, 2); Wall(-13, H, 18, 2);
            foreach (var u in new[] { -H, H }) foreach (var v in new[] { -H, H })
                {
                    var p = P(u, v); k.Cyl(Stone, p, 2.8f, 8.6f, 2.6f); k.Cyl(StoneDark, p, 3.1f, 1); k.Cyl(StoneDark, p + Vector3.up * 8.3f, 2.8f, 1.2f, 3.2f); k.Lathe(roof, p + Vector3.up * 9.5f, 28, new Vector2(3.5f, 0), new Vector2(1.6f, 2.6f), new Vector2(0, 6)); k.Ring(glow, p + Vector3.up * 9.55f, 3.45f, 0.1f, 32); k.Cyl(Gold, p + Vector3.up * 15.2f, 0.08f, 2.2f, -1, 8); k.Ball(Gold, p + Vector3.up * 17.4f, 0.2f, 1, 10);
                    for (var i = 0; i < 6; i++) { var a = i * 1.047f; k.Box(Art.Glow(Art.Hex(0xFFE3A0), 1.5f), p + new Vector3(Mathf.Cos(a) * 2.66f, 5.6f, Mathf.Sin(a) * 2.66f), new Vector3(0.35f, 0.9f, 0.35f), 0.05f); }
                    var flag = new MeshKit(); flag.Box(cloth, new Vector3(0.95f, 0, 0), new Vector3(1.8f, 1.0f, 0.04f), 0.01f); var f = flag.Build(root, "Flag"); f.transform.position = p + Vector3.up * 16.7f; f.AddComponent<Wave>();
                }
            // 門の柱とアーチ（ファイアウォールの本体は WorldView が描く）
            for (var g = 0; g < 2; g++) { var p = g == 0 ? P(H, 0) : P(0, H); var side = g == 0 ? Vector3.forward : Vector3.right; foreach (var s in new[] { -1f, 1f }) k.Box(StoneDark, p + side * s * 4.5f + Vector3.up * 3.6f, new Vector3(g == 0 ? 2.8f : 1.2f, 7.2f, g == 0 ? 1.2f : 2.8f), 0.14f); k.Box(StoneDark, p + Vector3.up * 6.9f, new Vector3(g == 0 ? 2.8f : 10.2f, 1.4f, g == 0 ? 10.2f : 2.8f), 0.16f); k.Box(glow, p + Vector3.up * 6.9f, new Vector3(g == 0 ? 2.86f : 6, 0.16f, g == 0 ? 6 : 2.86f), 0.02f); k.Lathe(roof, p + Vector3.up * 7.6f, 4, new Vector2(2.6f, 0), new Vector2(0, 2.2f)); }
            // 中庭
            var yard = Art.Lit(Color.Lerp(Art.Hex(0xEDEBE0), c, 0.12f), 0, 0.4f); k.Box(yard, P(0, 0) - Vector3.up * 0.47f, new Vector3(H * 2 - 2, 1, H * 2 - 2), 0.01f); k.Ring(glow, P(3, 3) + Vector3.up * 0.04f, 4.2f, 0.1f, 40, 0.2f);
            if (team != null)
            {
                var p = team.ChestPos.U(); k.Box(Art.Lit(Art.Hex(0x8A5A34), 0, 0.4f), p + Vector3.up * 0.45f, new Vector3(1.7f, 0.9f, 1.2f), 0.08f); k.Box(Art.Lit(Art.Hex(0xA06A3C), 0, 0.4f), p + Vector3.up * 1.05f, new Vector3(1.76f, 0.4f, 1.26f), 0.16f); foreach (var s in new[] { -1f, 0, 1f }) k.Box(Gold, p + new Vector3(s * 0.72f, 0.62f, 0), new Vector3(0.14f, 1.26f, 1.32f), 0.03f); k.Box(glow, p + Vector3.up * 0.82f, new Vector3(1.8f, 0.06f, 1.34f), 0.01f);
                p = team.BenchPos.U(); k.Box(Steel, p + Vector3.up * 0.5f, new Vector3(2.4f, 1, 1.4f), 0.06f); k.Box(Art.Lit(Art.Hex(0xB98350), 0, 0.4f), p + Vector3.up * 1.05f, new Vector3(2.8f, 0.14f, 1.7f), 0.04f); k.Box(Navy, p + new Vector3(-0.7f, 1.3f, 0), new Vector3(0.5f, 0.35f, 0.4f), 0.05f); k.Box(Stone, p + new Vector3(-0.7f, 1.52f, 0), new Vector3(0.8f, 0.14f, 0.36f), 0.04f); k.Box(glow, p + new Vector3(0.6f, 1.14f, 0), new Vector3(0.9f, 0.03f, 0.8f), 0.01f); k.Cyl(Gold, p + new Vector3(0.1f, 1.12f, 0.5f), 0.06f, 0.5f, -1, 8);
                p = team.PortalPos.U(); k.Cyl(StoneDark, p, 2, 0.14f); k.Ring(Art.Glow(Art.Hex(0xB48CFF), 2), p + Vector3.up * 0.15f, 1.6f, 0.08f, 32, 0.4f);
            }
            k.Build(root, "Castle " + corner);
        }

        private static void Building(Transform root, Site s)
        {
            var c = SiteColor(s.Kind); Material glow = Art.Glow(c, 1.8f), paint = Art.Lit(Color.Lerp(c, Color.white, 0.12f), 0.08f, 0.5f), glass = Art.Lit(Art.Hex(0x9FDcf5), 0.25f, 0.95f, 0.1f); var k = new MeshKit(); var face = s.Face.U(); var q = Quaternion.LookRotation(face);
            if (s.Kind == SiteKind.Center)
            {
                // 中央サーバー：光の塔
                k.Cyl(StoneDark, Vector3.zero, 7, 0.8f, -1, 40); k.Cyl(Stone, Vector3.up * 0.6f, 6, 7, 4.6f, 40); k.Ring(Gold, Vector3.up * 7.6f, 4.7f, 0.28f, 48); k.Cyl(Art.Lit(Art.Hex(0x24305C), 0, 0.85f, 0.4f), Vector3.up * 7.6f, 4.2f, 11, 2.9f, 40); k.Cyl(Stone, Vector3.up * 18.6f, 3.6f, 1.2f, 3.2f, 40); k.Lathe(Art.Lit(Art.Hex(0xFFE07A), 1.1f, 0.95f, 0.2f), Vector3.up * 20, 8, new Vector2(0, 0), new Vector2(1.7f, 2.4f), new Vector2(0, 6.5f));
                for (var i = 0; i < 12; i++) { var a = i * Mathf.PI / 6; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); k.Tube(glow, new[] { d * 5.95f + Vector3.up * 1.2f, d * 4.75f + Vector3.up * 7.2f }, 0.07f); k.Tube(Art.Glow(Art.Hex(i % 2 == 0 ? 0x5BE0FF : 0xFFDC5A), 1.8f), new[] { d * 4.2f + Vector3.up * 8.2f, d * 2.98f + Vector3.up * 18.2f }, 0.08f); }
                for (var i = 0; i < 8; i++) { var a = i * Mathf.PI / 4 + 0.39f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 6.6f; k.Box(Gold, p + Vector3.up * 0.9f, new Vector3(0.5f, 0.4f, 0.5f), 0.08f); }
                k.Build(root, "Center"); foreach (var (r, y, sp) in new[] { (6.4f, 12f, 22f), (5.4f, 15.5f, -34f) }) { var o = new MeshKit(); o.Ring(Gold, Vector3.zero, r, 0.16f, 56); for (var i = 0; i < 6; i++) { var a = i * 1.047f; o.Box(glow, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r, Vector3.one * 0.6f, 0.12f); } var g = o.Build(root, "Halo"); g.transform.position = Vector3.up * y; g.transform.rotation = Quaternion.Euler(9, 0, 0); g.AddComponent<Spin>().Speed = Vector3.up * sp; }
            }
            else if (s.Kind != SiteKind.Resource)
            {
                k.At(s.Pos.U() - face * 14, q);   // 正面が +Z。幅20 奥行11 高さ11
                k.Box(StoneDark, new Vector3(0, 0.5f, 0), new Vector3(20.3f, 1, 11.3f), 0.15f);
                if (s.Kind == SiteKind.Market)
                {
                    k.Box(Stone, new Vector3(0, 4, -0.4f), new Vector3(19.4f, 8, 10), 0.25f); k.Box(paint, new Vector3(0, 8.7f, -0.4f), new Vector3(20, 1.6f, 10.8f), 0.3f); k.Lathe(paint, new Vector3(0, 9.4f, 0), 4, new Vector2(6, 0), new Vector2(0, 3.4f));
                    for (var i = 0; i < 5; i++) { var x = -7.6f + i * 3.8f; k.Box(Navy, new Vector3(x, 2.3f, 4.62f), new Vector3(3, 2.9f, 0.1f), 0.04f); for (var j = 0; j < 4; j++) k.Box(j % 2 == 0 ? paint : Stone, new Vector3(x - 1.2f + j * 0.8f, 4.35f, 5.3f), new Vector3(0.8f, 0.18f, 1.5f), 0.05f); k.Box(Art.Lit(Art.Hex(0xB98350), 0, 0.4f), new Vector3(x, 1.1f, 5), new Vector3(3, 0.5f, 0.7f), 0.06f); k.Box(Art.Glow(Art.Hex(new[] { 0xFF6B8A, 0x5BE0FF, 0xFFDC5A, 0x8FE36A, 0xB48CFF }[i]), 1.7f), new Vector3(x, 2.4f, 4.7f), new Vector3(0.9f, 0.9f, 0.1f), 0.1f); }
                }
                else if (s.Kind == SiteKind.Info)
                {
                    // 図書館：柱と、本の並ぶ壁、天球儀
                    k.Box(Stone, new Vector3(0, 4.6f, -0.6f), new Vector3(18.6f, 8.6f, 9.4f), 0.2f); for (var i = 0; i < 7; i++) { var x = -8.7f + i * 2.9f; k.Cyl(Stone, new Vector3(x, 1, 4.8f), 0.5f, 7.6f, 0.42f, 18); k.Box(StoneDark, new Vector3(x, 8.7f, 4.8f), new Vector3(1.3f, 0.35f, 1.3f), 0.06f); }
                    for (var i = 0; i < 6; i++) for (var row = 0; row < 4; row++) for (var b = 0; b < 5; b++) k.Box(Art.Lit(Art.Hex(new[] { 0x4A86D8, 0xE0B04A, 0xC95A5A, 0x55A878, 0x8F6BC9 }[(i * 7 + row * 3 + b) % 5]), 0.12f), new Vector3(-7.25f + i * 2.9f + (b - 2) * 0.36f, 1.9f + row * 1.65f, 4.12f), new Vector3(0.3f, 1.1f + (b + row) % 3 * 0.12f, 0.22f), 0.03f);
                    k.Box(StoneDark, new Vector3(0, 9.4f, 0), new Vector3(20.2f, 1, 11.2f), 0.2f); k.Lathe(paint, new Vector3(0, 9.9f, 0), 36, MeshKit.Smooth(new Vector2(4.6f, 0), new Vector2(4.2f, 1.7f), new Vector2(2.6f, 3.3f), new Vector2(0, 4f)));
                }
                else if (s.Kind == SiteKind.Defense)
                {
                    k.Box(StoneDark, new Vector3(0, 4.5f, -0.4f), new Vector3(19, 9, 10), 0.3f); foreach (var x in new[] { -8.6f, 8.6f }) { k.Cyl(Stone, new Vector3(x, 0.8f, 3.6f), 1.7f, 11, 1.5f); k.Lathe(paint, new Vector3(x, 11.8f, 3.6f), 20, new Vector2(2.1f, 0), new Vector2(0, 3)); } for (var i = 0; i < 9; i++) k.Box(Stone, new Vector3(-6.4f + i * 1.6f, 9.5f, 4.2f), new Vector3(0.9f, 1.1f, 0.8f), 0.08f);
                    k.Box(Steel, new Vector3(0, 3.2f, 4.7f), new Vector3(5, 5, 0.3f), 0.1f); k.Lathe(glow, new Vector3(0, 6.9f, 4.7f), 6, new Vector2(1.1f, 0), new Vector2(0, 0.2f)); for (var i = 0; i < 4; i++) k.Box(glow, new Vector3(-1.8f + i * 1.2f, 3.2f, 4.88f), new Vector3(0.12f, 4.2f, 0.04f), 0.01f);
                }
                else
                {
                    k.Box(Stone, new Vector3(0, 3.6f, -0.4f), new Vector3(19, 7, 10), 0.3f); k.Box(glass, new Vector3(0, 4.3f, 4.66f), new Vector3(16, 3, 0.15f), 0.05f); for (var i = 0; i < 9; i++) k.Box(Stone, new Vector3(-8 + i * 2, 4.3f, 4.78f), new Vector3(0.2f, 3.1f, 0.15f), 0.03f); k.Box(paint, new Vector3(0, 7.4f, -0.4f), new Vector3(19.6f, 0.7f, 10.6f), 0.2f);
                    foreach (var x in new[] { -6.5f, 6.5f }) { k.Cyl(Steel, new Vector3(x, 7.5f, 0), 0.35f, 9, 0.12f, 10); for (var i = 0; i < 3; i++) k.Ring(glow, new Vector3(x, 10 + i * 2.2f, 0), 0.9f - i * 0.2f, 0.07f, 24); }
                }
                k.M = Matrix4x4.identity; k.Build(root, "Site " + s.Name);
                if (s.Kind == SiteKind.Comm) { var o = new MeshKit(); o.At(Vector3.zero, Quaternion.Euler(52, 0, 0)); o.Lathe(Stone, Vector3.zero, 36, new Vector2(0, 0), new Vector2(1.6f, 0.25f), new Vector2(3, 1.1f), new Vector2(3.05f, 1.2f), new Vector2(1.6f, 0.4f), new Vector2(0, 0.1f)); o.Cyl(Gold, Vector3.up * 0.2f, 0.08f, 2, -1, 8); o.Ball(glow, Vector3.up * 2.3f, 0.3f, 1, 14); o.M = Matrix4x4.identity; o.Cyl(Steel, Vector3.down * 2.4f, 0.8f, 2.4f, 0.3f, 14); var g = o.Build(root, "Dish"); g.transform.position = s.Pos.U() - face * 14 + Vector3.up * 10; g.AddComponent<Spin>().Speed = Vector3.up * 20; }
                if (s.Kind == SiteKind.Info) foreach (var (tilt, sp) in new[] { (20f, 26f), (70f, -34f) }) { var o = new MeshKit(); o.Ring(Gold, Vector3.zero, 2.6f, 0.1f, 40); o.Ball(glow, new Vector3(2.6f, 0, 0), 0.3f, 1, 12); var g = o.Build(root, "Orbit"); g.transform.position = s.Pos.U() - face * 14 + Vector3.up * 16.2f; g.transform.rotation = Quaternion.Euler(tilt, 0, 0); g.AddComponent<Spin>().Speed = Vector3.up * sp; }
            }
            var term = s.Terminal.U(); if (s.Kind != SiteKind.Center && s.Kind != SiteKind.Resource) { var t = new MeshKit(); t.At(term, q); t.Cyl(Steel, Vector3.zero, 0.55f, 0.9f, 0.4f, 16); t.At(term + Vector3.up * 1.1f, q * Quaternion.Euler(-32, 0, 0)); t.Box(Navy, Vector3.zero, new Vector3(1.2f, 0.1f, 0.8f), 0.04f); t.Box(glow, Vector3.up * 0.06f, new Vector3(1, 0.02f, 0.6f), 0.005f); t.M = Matrix4x4.identity; t.Build(root, "Terminal"); }
        }

        private static void Border(Transform root, System.Random rnd)
        {
            // まわりの崖と、遠くに浮かぶ島
            var k = new MeshKit(); for (var i = 0; i < 4; i++) { var q = Quaternion.Euler(0, i * 90, 0); k.Box(Stone, q * new Vector3(0, 0.6f, 126.2f), q.eulerAngles.y % 180 < 1 ? new Vector3(254, 1.6f, 2) : new Vector3(2, 1.6f, 254), 0.2f); k.Box(Art.Glow(Art.Hex(0x5BE0FF), 1.5f), q * new Vector3(0, 1.0f, 126.2f), i % 2 == 0 ? new Vector3(254, 0.1f, 2.06f) : new Vector3(2.06f, 0.1f, 254), 0.01f); k.Box(StoneDark, q * new Vector3(0, -10, 118), i % 2 == 0 ? new Vector3(254, 20, 18) : new Vector3(18, 20, 254), 0.5f); }
            Material grass = Art.Lit(Art.Hex(0x93C9A8), 0, 0.2f), rock = Art.Lit(Art.Hex(0x8893B4), 0, 0.2f);
            for (var i = 0; i < 22; i++)
            {
                var a = (i + (float)rnd.NextDouble() * 0.6f) / 22 * Mathf.PI * 2; var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (200 + rnd.Next(150)) + Vector3.up * (rnd.Next(70) - 18); var r = 10f + rnd.Next(18); k.Lathe(grass, c, 14, new Vector2(r * 1.02f, -1), new Vector2(r * 0.9f, 0.6f), new Vector2(0, 1.2f)); k.Lathe(rock, c, 9, new Vector2(0, -r * 1.3f), new Vector2(r * 0.45f, -r * 0.7f), new Vector2(r, -1));
                var h = 8f + rnd.Next(22); k.Cyl(Stone, c + Vector3.up, r * 0.24f, h, r * 0.2f, 14); k.Lathe(Art.Lit(Art.Hex(new[] { 0x4A7BD0, 0xD07A4A, 0x6A5AC0, 0x3FA88C }[i % 4])), c + Vector3.up * (h + 1), 14, new Vector2(r * 0.32f, 0), new Vector2(0, h * 0.45f)); k.Box(Art.Glow(Art.Hex(0x6FE4FF), 1.4f), c + Vector3.up * h * 0.7f, new Vector3(r * 0.46f, 0.5f, r * 0.46f), 0.1f);
            }
            k.Build(root, "Border", false);
        }
    }

    /// <summary>旗のはためき。</summary>
    public sealed class Wave : MonoBehaviour { private float s; private void Start() => s = transform.position.x + transform.position.z; private void Update() => transform.rotation = Quaternion.Euler(0, 35 + Mathf.Sin(Time.time * 1.4f + s) * 16, Mathf.Sin(Time.time * 3.1f + s) * 5); }
}
