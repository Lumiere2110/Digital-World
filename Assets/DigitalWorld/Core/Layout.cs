using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DigitalWorld.Core
{
    /// <summary>マップの配置。拠点は四隅、資源は拠点の前、4つの施設は辺の中央、中央サーバーはまん中。</summary>
    public sealed class Layout
    {
        public const float BaseAt = 95, BaseHalf = 22, SiteAt = 88, ResourceAt = 48, RouterAt = 40;
        public static readonly Vector2[] Corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        public readonly World World = new World();
        public readonly List<Vector3> Nodes = new List<Vector3>(); public readonly List<(int a, int b)> Links = new List<(int, int)>();
        public readonly List<Site> Sites = new List<Site>(); public readonly List<Router> Routers = new List<Router>(); public readonly List<Spawn> Spawns = new List<Spawn>();
        private readonly List<List<(int to, float len)>> next = new List<List<(int, float)>>();

        /// <summary>拠点の中の座標（u,v は門の方向が正）を世界の座標にする。</summary>
        public static Vector3 InBase(int corner, float u, float v) { var c = Corners[corner]; return new Vector3(c.X * (BaseAt - u), 0, c.Y * (BaseAt - v)); }
        public static int GateNode(int corner, int i) => 13 + corner * 2 + i;
        public static bool InsideBase(int corner, Vector3 p, float pad = 0) { var c = Corners[corner]; return Math.Abs(p.X - c.X * BaseAt) < BaseHalf + pad && Math.Abs(p.Z - c.Y * BaseAt) < BaseHalf + pad; }

        public Layout(int seed)
        {
            var dirs = new[] { new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(-1, 0, 0), new Vector3(0, 0, -1) };
            Nodes.Add(Vector3.Zero); foreach (var d in dirs) Nodes.Add(d * RouterAt); foreach (var d in dirs) Nodes.Add(d * SiteAt);
            foreach (var c in Corners) Nodes.Add(new Vector3(c.X, 0, c.Y) * ResourceAt);
            for (var c = 0; c < 4; c++) { Nodes.Add(InBase(c, BaseHalf + 5, 0)); Nodes.Add(InBase(c, 0, BaseHalf + 5)); }
            for (var i = 0; i < 4; i++)
            {
                Links.Add((0, 1 + i)); Links.Add((1 + i, 5 + i));
                Routers.Add(new Router { Index = i, Pos = dirs[i] * RouterAt });
                foreach (var s in new[] { -5f, 5f }) World.Pole(dirs[i].X * RouterAt + dirs[i].Z * s, dirs[i].Z * RouterAt + dirs[i].X * s, 1.1f, 6, "router");
            }
            for (var c = 0; c < 4; c++)
            {
                for (var i = 0; i < 4; i++) if (Vec.Dist(Nodes[9 + c], Nodes[1 + i]) < 60) Links.Add((9 + c, 1 + i));
                for (var g = 0; g < 2; g++) { Links.Add((9 + c, GateNode(c, g))); for (var i = 0; i < 4; i++) if (Vec.Dist(Nodes[GateNode(c, g)], Nodes[5 + i]) < 80) Links.Add((GateNode(c, g), 5 + i)); }
            }
            for (var i = 0; i < Nodes.Count; i++) next.Add(new List<(int, float)>());
            foreach (var (a, b) in Links) { var l = Vec.Dist(Nodes[a], Nodes[b]); next[a].Add((b, l)); next[b].Add((a, l)); }

            Site Add(SiteKind k, int node, Vector3 outward, float back)
            {
                var s = new Site { Kind = k, Index = Sites.Count, Pos = Nodes[node], Face = -outward, Name = Site.Title(k), Terminal = Nodes[node] + outward * back }; Sites.Add(s); return s;
            }
            var center = Add(SiteKind.Center, 0, new Vector3(0, 0, 1), 7.5f); World.Pole(0, 0, 6, 26, "center");
            var kinds = new[] { SiteKind.Info, SiteKind.Comm, SiteKind.Defense, SiteKind.Market };       // 東・北・西・南。試合ごとに回して、近い施設の有利不利をならす
            kinds = Enumerable.Range(0, 4).Select(i => kinds[(i + (seed & 3)) % 4]).ToArray();
            for (var i = 0; i < 4; i++)
            {
                var d = dirs[i]; var s = Add(kinds[i], 5 + i, d, 7.2f); var at = s.Pos + d * 14; var wide = Math.Abs(d.X) < 0.5f;
                World.Box(at.X, at.Z, wide ? 20 : 11, wide ? 11 : 20, 11, "site"); World.Pole(s.Terminal.X, s.Terminal.Z, 0.6f, 1.5f, "terminal");
                if (kinds[i] == SiteKind.Info || kinds[i] == SiteKind.Comm)
                    for (var r = 0; r < 3; r++) { var side = new Vector3(d.Z, 0, d.X); var p = s.Pos + (r == 0 ? side * 19 : r == 1 ? -d * 17 : -side * 19); s.Relays.Add(new Relay { Site = s, Number = r + 1, Pos = p }); World.Pole(p.X, p.Z, 0.7f, 2.4f, "relay"); }
            }
            for (var c = 0; c < 4; c++) { var o = new Vector3(Corners[c].X, 0, Corners[c].Y).Norm(); Add(SiteKind.Resource, 9 + c, o, 6.5f); var p = Nodes[9 + c] + o * 12; World.Pole(p.X, p.Z, 3, 9, "mine"); }

            for (var c = 0; c < 4; c++) BuildWalls(c);

            // 4回対称の障害物：どの拠点から見ても条件が同じ
            var rnd = new Random(seed); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            var spots = new[] { new Vector3(25, 0, 62), new Vector3(20, 0, 22) };
            foreach (var p in spots) for (var q = 0; q < 4; q++) Spawns.Add(new Spawn { Pos = Quarter(p, q), Time = 3 });
            var placed = new List<(Vector3 p, float r)>();
            for (var tries = 0; tries < 900 && placed.Count < 44; tries++)
            {
                var kind = placed.Count % 4; float w = kind == 0 ? R(5, 9) : kind == 1 ? R(2.2f, 4) : R(2, 3.4f), d = kind == 0 ? R(1.6f, 3) : w, h = kind == 0 ? R(2.6f, 4) : kind == 1 ? 1.15f : kind == 2 ? R(4, 8) : 1.2f;
                if (rnd.Next(2) == 0) (w, d) = (d, w);
                var p = new Vector3(R(2, 120), 0, R(2, 120)); var r = Math.Max(w, d) * 0.6f;
                if (!Free(p, r) || placed.Any(o => Vec.Dist(o.p, p) < o.r + r + 2.6f)) continue;
                placed.Add((p, r));
                for (var q = 0; q < 4; q++)
                {
                    var a = Quarter(p, q); var turned = q % 2 == 1;
                    if (kind == 2 && placed.Count % 8 < 4) World.Pole(a.X, a.Z, w / 2, h, "tower"); else World.Box(a.X, a.Z, turned ? d : w, turned ? w : d, h, kind == 0 ? "wall" : h < 2 ? "crate" : "block");
                    if (kind == 3) World.Box(a.X, a.Z, (turned ? d : w) * 0.5f, (turned ? w : d) * 0.5f, 2.4f, "crate");   // 2段の箱（登れる）
                }
            }
        }
        public static Vector3 Quarter(Vector3 p, int q) { for (; q > 0; q--) p = new Vector3(p.Z, p.Y, -p.X); return p; }

        private bool Free(Vector3 p, float r)
        {
            for (var c = 0; c < 4; c++) if (InsideBase(c, p, r + 9)) return false;
            foreach (var s in Sites) if (Vec.Dist(s.Pos, p) < (s.Kind == SiteKind.Center ? 19 : 22) + r) return false;
            foreach (var s in Spawns) if (Vec.Dist(s.Pos, p) < 4 + r) return false;
            foreach (var (a, b) in Links) if (Seg(p, Nodes[a], Nodes[b]) < r + 4.2f) return false;
            return p.X < 122 - r && p.Z < 122 - r;
        }
        public static float Seg(Vector3 p, Vector3 a, Vector3 b) { var d = b - a; var t = Vec.Clamp(Vector3.Dot(p - a, d) / d.LengthSquared(), 0, 1); return Vec.Dist(p, a + d * t); }

        private void BuildWalls(int c)
        {
            void Wall(float u, float v, float lu, float lv) { var p = InBase(c, u, v); World.Box(p.X, p.Z, lu, lv, 6, "castle"); }
            const float h = BaseHalf;
            Wall(-h, 0, 2, h * 2 + 2); Wall(0, -h, h * 2 + 2, 2);
            Wall(h, 13, 2, 18); Wall(h, -13, 2, 18); Wall(13, h, 18, 2); Wall(-13, h, 18, 2);
            foreach (var u in new[] { -h, h }) foreach (var v in new[] { -h, h }) { var p = InBase(c, u, v); World.Pole(p.X, p.Z, 2.8f, 9.5f, "turret"); }
        }

        /// <summary>通信経路の最短の道順（ダイクストラ法）。</summary>
        public List<int> Route(int from, int to)
        {
            var n = Nodes.Count; var dist = Enumerable.Repeat(float.MaxValue, n).ToArray(); var prev = new int[n]; var done = new bool[n]; dist[from] = 0; prev[from] = -1;
            for (var k = 0; k < n; k++)
            {
                var i = -1; for (var j = 0; j < n; j++) if (!done[j] && (i < 0 || dist[j] < dist[i])) i = j;
                if (dist[i] == float.MaxValue || i == to) break; done[i] = true;
                foreach (var (j, l) in next[i]) if (dist[i] + l < dist[j]) { dist[j] = dist[i] + l; prev[j] = i; }
            }
            var r = new List<int>(); if (dist[to] == float.MaxValue) return r; for (var i = to; i >= 0; i = prev[i]) r.Add(i); r.Reverse(); return r;
        }
    }
}
