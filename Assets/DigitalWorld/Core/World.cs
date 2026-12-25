using System;
using System.Collections.Generic;
using System.Numerics;

namespace DigitalWorld.Core
{
    public static class Vec
    {
        public static Vector3 Flat(this Vector3 v) => new Vector3(v.X, 0, v.Z);
        public static Vector3 Norm(this Vector3 v) { var l = v.Length(); return l < 1e-5f ? Vector3.Zero : v / l; }
        public static float Dist(Vector3 a, Vector3 b) { float x = a.X - b.X, z = a.Z - b.Z; return (float)Math.Sqrt(x * x + z * z); }
        public static Vector3 Dir(float yaw) => new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
        public static float Yaw(this Vector3 v) => (float)Math.Atan2(v.X, v.Z);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Toward(float v, float to, float d) => Math.Abs(to - v) <= d ? to : v + Math.Sign(to - v) * d;
        public static Vector3 Turn(Vector3 v, float rad) { float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad); return new Vector3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c); }
    }

    /// <summary>軸にそろった箱か、円柱。底は地面、上面には乗れる。</summary>
    public sealed class Solid
    {
        public Vector3 C; public float Hx, Hz, Top; public bool Round; public string Look = "";
        public Structure Owner;      // 設備が壊れたら消える。ファイアウォールは味方だけ通す
        public bool Blocks(int team) => Owner == null || (Owner.Alive && !(Owner.Kind == StructKind.Gate && (Owner.Team == team || Owner.Off > 0)));
        public bool Contains(float x, float z, float r) => Round ? Sq(x - C.X) + Sq(z - C.Z) < Sq(Hx + r) : Math.Abs(x - C.X) < Hx + r && Math.Abs(z - C.Z) < Hz + r;
        private static float Sq(float v) => v * v;

        /// <summary>線分が当たる割合（0〜1）。当たらなければ 2。</summary>
        public float Ray(Vector3 a, Vector3 d)
        {
            if (Round)
            {
                float ox = a.X - C.X, oz = a.Z - C.Z, A = d.X * d.X + d.Z * d.Z, B = ox * d.X + oz * d.Z, K = ox * ox + oz * oz - Hx * Hx;
                if (K <= 0) return a.Y < Top ? 0 : 2;
                if (A < 1e-9f) return 2;
                var q = B * B - A * K; if (q < 0) return 2;
                var t = (-B - (float)Math.Sqrt(q)) / A;
                return t >= 0 && t <= 1 && a.Y + d.Y * t < Top ? t : 2;
            }
            float lo = 0, hi = 1;
            if (!Slab(a.X - C.X, d.X, -Hx, Hx, ref lo, ref hi) || !Slab(a.Z - C.Z, d.Z, -Hz, Hz, ref lo, ref hi) || !Slab(a.Y, d.Y, -1, Top, ref lo, ref hi)) return 2;
            return lo;
        }
        private static bool Slab(float o, float d, float a, float b, ref float lo, ref float hi)
        {
            if (Math.Abs(d) < 1e-7f) return o > a && o < b;
            float t0 = (a - o) / d, t1 = (b - o) / d; if (t0 > t1) (t0, t1) = (t1, t0);
            lo = Math.Max(lo, t0); hi = Math.Min(hi, t1); return lo <= hi;
        }
    }

    /// <summary>地面と障害物。移動の当たり判定・視線・道さがし。</summary>
    public sealed class World
    {
        public const float Half = 125, Cell = 10, Step = 0.55f;
        private const int N = 26;
        public readonly List<Solid> Solids = new List<Solid>();
        private readonly List<Solid>[] grid = new List<Solid>[N * N];
        private static int G(float v) => (int)Vec.Clamp((v + N * Cell / 2) / Cell, 0, N - 1);

        public Solid Add(Solid s)
        {
            Solids.Add(s);
            var hz = s.Round ? s.Hx : s.Hz;
            for (var x = G(s.C.X - s.Hx - 1); x <= G(s.C.X + s.Hx + 1); x++) for (var z = G(s.C.Z - hz - 1); z <= G(s.C.Z + hz + 1); z++) (grid[x + z * N] ?? (grid[x + z * N] = new List<Solid>())).Add(s);
            return s;
        }
        public Solid Box(float x, float z, float w, float d, float top, string look = "") => Add(new Solid { C = new Vector3(x, 0, z), Hx = w / 2, Hz = d / 2, Top = top, Look = look });
        public Solid Pole(float x, float z, float r, float top, string look = "") => Add(new Solid { C = new Vector3(x, 0, z), Hx = r, Top = top, Round = true, Look = look });
        public void Remove(Solid s) { Solids.Remove(s); foreach (var g in grid) g?.Remove(s); }

        /// <summary>足もとの高さ。step より高い段は床とみなさない。</summary>
        public float Ground(Vector3 p, float r, int team)
        {
            float best = 0; var g = grid[G(p.X) + G(p.Z) * N]; if (g == null) return 0;
            foreach (var s in g) if (s.Top > best && s.Top <= p.Y + Step && s.Contains(p.X, p.Z, r * 0.6f) && s.Blocks(team)) best = s.Top;
            return best;
        }

        /// <summary>障害物から押し出す。</summary>
        public Vector3 Push(Vector3 p, float r, int team)
        {
            for (var pass = 0; pass < 2; pass++)
            {
                var g = grid[G(p.X) + G(p.Z) * N]; if (g == null) break;
                foreach (var s in g)
                {
                    if (p.Y + Step >= s.Top || !s.Contains(p.X, p.Z, r) || !s.Blocks(team)) continue;
                    float dx = p.X - s.C.X, dz = p.Z - s.C.Z;
                    if (s.Round) { var l = (float)Math.Sqrt(dx * dx + dz * dz); if (l < 0.01f) { dx = 1; l = 1; } p.X = s.C.X + dx / l * (s.Hx + r); p.Z = s.C.Z + dz / l * (s.Hx + r); }
                    else
                    {
                        float px = s.Hx + r - Math.Abs(dx), pz = s.Hz + r - Math.Abs(dz);
                        if (px < pz) p.X = s.C.X + (dx < 0 ? -1 : 1) * (s.Hx + r); else p.Z = s.C.Z + (dz < 0 ? -1 : 1) * (s.Hz + r);
                    }
                }
            }
            p.X = Vec.Clamp(p.X, -Half + r, Half - r); p.Z = Vec.Clamp(p.Z, -Half + r, Half - r);
            return p;
        }

        /// <summary>線分が最初にぶつかる障害物。t は割合（当たらなければ 1）。cipher はファイアウォールを通る。</summary>
        public Solid Ray(Vector3 a, Vector3 b, int team, out float t, bool cipher = false)
        {
            var d = b - a; t = 1; Solid hit = null; stamp++;
            int x0 = G(Math.Min(a.X, b.X)), x1 = G(Math.Max(a.X, b.X)), z0 = G(Math.Min(a.Z, b.Z)), z1 = G(Math.Max(a.Z, b.Z));
            for (var x = x0; x <= x1; x++) for (var z = z0; z <= z1; z++)
                {
                    var g = grid[x + z * N]; if (g == null) continue;
                    if (x1 - x0 + z1 - z0 > 2 && !Near(a, d, x, z)) continue;
                    foreach (var s in g)
                    {
                        if (!s.Blocks(team) || (cipher && s.Owner != null && s.Owner.Kind == StructKind.Gate)) continue;
                        var k = s.Ray(a, d); if (k < t) { t = k; hit = s; }
                    }
                }
            if (d.Y < 0 && a.Y > 0) { var k = -a.Y / d.Y; if (k < t) { t = k; hit = null; } }
            return hit;
        }
        private int stamp;
        private static bool Near(Vector3 a, Vector3 d, int gx, int gz)
        {
            float cx = (gx + 0.5f) * Cell - N * Cell / 2 - a.X, cz = (gz + 0.5f) * Cell - N * Cell / 2 - a.Z, l = d.X * d.X + d.Z * d.Z;
            var k = l < 1e-6f ? 0 : Vec.Clamp((cx * d.X + cz * d.Z) / l, 0, 1); float x = cx - d.X * k, z = cz - d.Z * k;
            return x * x + z * z < Cell * Cell * 0.55f;
        }
        public bool Sees(Vector3 a, Vector3 b, int team) { Ray(a, b, team, out var t); return t >= 0.999f; }
    }

    /// <summary>2mのます目での道さがし（A*）。壁と障害物をよける。敵のファイアウォールは「壊して通る道」として重く数える。</summary>
    public sealed class Nav
    {
        public const float Size = 2; private const int N = 126;
        private readonly byte[] block = new byte[N * N];      // 1＝壁、2＝門、3＝壁ぎわ
        private readonly float[] cost = new float[N * N]; private readonly int[] from = new int[N * N], mark = new int[N * N];
        private readonly List<(float f, int i)> heap = new List<(float, int)>(); private int stamp;
        private static int I(float v) => (int)Vec.Clamp((v + N * Size / 2) / Size, 0, N - 1);
        private static Vector3 At(int i) => new Vector3((i % N + 0.5f) * Size - N * Size / 2, 0, (i / N + 0.5f) * Size - N * Size / 2);

        public Nav(World w)
        {
            for (var i = 0; i < N * N; i++)
            {
                var p = At(i);
                if (Math.Abs(p.X) > World.Half - 1 || Math.Abs(p.Z) > World.Half - 1) { block[i] = 1; continue; }
                foreach (var s in w.Solids)
                {
                    if (s.Top <= World.Step) continue;
                    if (s.Owner != null && s.Owner.Kind == StructKind.Gate) { if (s.Contains(p.X, p.Z, 0.9f) && block[i] != 1) block[i] = 2; }
                    else if (s.Contains(p.X, p.Z, 0.6f)) { block[i] = 1; break; }
                    else if (s.Contains(p.X, p.Z, 1.5f) && block[i] == 0) block[i] = 3;
                }
            }
        }

        public bool Open(Vector3 p) => block[I(p.X) + I(p.Z) * N] != 1;

        /// <summary>道の角の一覧（終点を含む）。行けなければ空。</summary>
        public List<Vector3> Find(Vector3 a, Vector3 b, bool avoidGates = false)
        {
            var path = new List<Vector3>(); int s = Free(a), e = Free(b); if (s < 0 || e < 0) return path;
            stamp++; heap.Clear(); cost[s] = 0; from[s] = -1; mark[s] = stamp; Push(0, s);
            int ex = e % N, ez = e / N; var found = false;
            while (heap.Count > 0)
            {
                var (f, i) = Pop(); if (i == e) { found = true; break; }
                int x = i % N, z = i / N; if (f > cost[i] + H(x, z, ex, ez) + 0.01f) continue;
                for (var dx = -1; dx <= 1; dx++) for (var dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue; int nx = x + dx, nz = z + dz; if (nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                        var j = nx + nz * N; if (block[j] == 1 || (dx != 0 && dz != 0 && (block[x + nz * N] == 1 || block[nx + z * N] == 1))) continue;
                        var c = cost[i] + (dx != 0 && dz != 0 ? 1.414f : 1) + (block[j] == 3 ? 0.6f : block[j] == 2 ? avoidGates ? 200 : 4 : 0);
                        if (mark[j] == stamp && c >= cost[j]) continue;
                        mark[j] = stamp; cost[j] = c; from[j] = i; Push(c + H(nx, nz, ex, ez), j);
                    }
            }
            if (!found) return path;
            var cells = new List<int>(); for (var i = e; i >= 0; i = from[i]) cells.Add(i); cells.Reverse();
            // まっすぐ見通せる区間をまとめる
            var at = 0; path.Add(At(cells[0]));
            while (at < cells.Count - 1) { var k = Math.Min(cells.Count - 1, at + 12); while (k > at + 1 && !Line(cells[at], cells[k])) k--; at = k; path.Add(At(cells[k])); }
            path[path.Count - 1] = Open(b) ? new Vector3(b.X, 0, b.Z) : path[path.Count - 1];
            path.RemoveAt(0); if (path.Count == 0) path.Add(b);
            return path;
        }
        private static float H(int x, int z, int ex, int ez) { int a = Math.Abs(x - ex), b = Math.Abs(z - ez); return a > b ? a + b * 0.414f : b + a * 0.414f; }
        private int Free(Vector3 p)
        {
            int x = I(p.X), z = I(p.Z); if (block[x + z * N] != 1) return x + z * N;
            for (var r = 1; r < 8; r++)
            {
                int best = -1; float bd = 1e9f;
                for (var dx = -r; dx <= r; dx++) for (var dz = -r; dz <= r; dz++) { int a = x + dx, b = z + dz; if (a < 0 || b < 0 || a >= N || b >= N || block[a + b * N] == 1) continue; var d = Vec.Dist(At(a + b * N), p); if (d < bd) { bd = d; best = a + b * N; } }
                if (best >= 0) return best;
            }
            return -1;
        }
        private bool Line(int a, int b)
        {
            int x0 = a % N, z0 = a / N, x1 = b % N, z1 = b / N, n = Math.Max(Math.Abs(x1 - x0), Math.Abs(z1 - z0)) * 2;
            for (var i = 1; i < n; i++)
            {
                float x = x0 + (x1 - x0) * (float)i / n, z = z0 + (z1 - z0) * (float)i / n;
                if (block[(int)Math.Floor(x + 0.5f) + (int)Math.Floor(z + 0.5f) * N] != 0) return false;
                if (block[(int)Math.Floor(x + 0.2f) + (int)Math.Floor(z + 0.2f) * N] == 1 || block[(int)Math.Ceiling(x - 0.2f) + (int)Math.Ceiling(z - 0.2f) * N] == 1) return false;
            }
            return true;
        }
        private void Push(float f, int i)
        {
            heap.Add((f, i)); var k = heap.Count - 1;
            while (k > 0) { var p = (k - 1) / 2; if (heap[p].f <= heap[k].f) break; (heap[p], heap[k]) = (heap[k], heap[p]); k = p; }
        }
        private (float f, int i) Pop()
        {
            var r = heap[0]; var last = heap.Count - 1; heap[0] = heap[last]; heap.RemoveAt(last); var k = 0;
            while (true) { int l = k * 2 + 1, m = k; if (l < last && heap[l].f < heap[m].f) m = l; if (l + 1 < last && heap[l + 1].f < heap[m].f) m = l + 1; if (m == k) break; (heap[m], heap[k]) = (heap[k], heap[m]); k = m; }
            return r;
        }
    }
}
