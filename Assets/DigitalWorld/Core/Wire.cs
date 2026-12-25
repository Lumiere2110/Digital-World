using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace DigitalWorld.Core
{
    /// <summary>通信用の読み書き。書くときも読むときも同じ関数を通すので、順番がずれない。</summary>
    public sealed class Wire
    {
        public readonly bool Out; private byte[] b; public int At; private readonly int end; public uint Hash; private bool soft; public float Now;
        private static readonly ItemDef[] defs = Items.All;
        public Wire() { Out = true; b = new byte[4096]; }
        public Wire(byte[] data, int from = 0) { b = data; At = from; end = data.Length; }
        public byte[] Bytes() { var r = new byte[At]; Array.Copy(b, r, At); return r; }
        public void Begin() { Hash = 2166136261; soft = false; }
        /// <summary>ここから先は「変わったかどうか」の判定に入れない（受け手が自分で計算できるもの）。</summary>
        public void Soft() => soft = true;

        private void Put(byte v) { if (At == b.Length) Array.Resize(ref b, b.Length * 2); b[At++] = v; if (!soft) Hash = (Hash ^ v) * 16777619; }
        private byte Get() { if (At >= end) throw new FormatException("通信データが途中で切れている"); return b[At++]; }
        public void Byte(ref byte v) { if (Out) Put(v); else v = Get(); }
        public void Bool(ref bool v) { if (Out) Put(v ? (byte)1 : (byte)0); else v = Get() != 0; }
        public void Int(ref int v)
        {
            if (Out) { var u = (uint)((v << 1) ^ (v >> 31)); while (u >= 128) { Put((byte)(u | 128)); u >>= 7; } Put((byte)u); return; }
            uint r = 0; for (var s = 0; s < 35; s += 7) { var x = Get(); r |= (uint)(x & 127) << s; if (x < 128) break; } v = (int)(r >> 1) ^ -(int)(r & 1);
        }
        public int Int(int v) { Int(ref v); return v; }
        public bool Bool(bool v) { Bool(ref v); return v; }
        /// <summary>1/scale きざみの2バイト。</summary>
        public void Small(ref float v, float scale)
        {
            if (Out) { var i = (int)Math.Round(Vec.Clamp(v * scale, -32767, 32767)); Put((byte)i); Put((byte)(i >> 8)); } else { int lo = Get(), hi = Get(); v = (short)(lo | hi << 8) / scale; }
        }
        public void Vec3(ref Vector3 v, float scale = 200) { float x = v.X, y = v.Y, z = v.Z; Small(ref x, scale); Small(ref y, scale); Small(ref z, scale); if (!Out) v = new Vector3(x, y, z); }
        public void Angle(ref float v) { var a = v; if (Out) a = (float)Math.IEEERemainder(a, 6.283185307179586); Small(ref a, 5000); if (!Out) v = a; }
        public void Float(ref float v) { if (Out) { var i = BitConverter.ToInt32(BitConverter.GetBytes(v), 0); for (var k = 0; k < 4; k++) Put((byte)(i >> k * 8)); } else { v = BitConverter.ToSingle(b, Need(4)); } }
        private int Need(int n) { if (At + n > end) throw new FormatException("通信データが途中で切れている"); At += n; return At - n; }
        /// <summary>時間とともに減る残り秒。終わる時刻が変わったときだけ「変わった」とみなす。</summary>
        public void Timer(ref float v)
        {
            if (Out) { var keep = soft; if (!soft) { var stop = v > 0 ? (int)Math.Round((v + Now) * 3) : 0; Hash = (Hash ^ (uint)stop) * 16777619; } soft = true; Small(ref v, 100); soft = keep; } else Small(ref v, 100);
        }
        public void Text(ref string v)
        {
            if (Out) { var t = v == null ? null : Encoding.UTF8.GetBytes(v); var n = Math.Min(t?.Length ?? -1, 600); Int(ref n); for (var i = 0; i < n; i++) Put(t[i]); return; }
            var c = Int(0); if (c < 0) { v = null; return; } if (c > 600) throw new FormatException("文字が長すぎる"); v = Encoding.UTF8.GetString(b, Need(c), c);
        }
        public void Def(ref ItemDef d) { if (Out) Put((byte)(d == null ? 255 : d.Id == "tower" ? 254 : Array.IndexOf(defs, d))); else { var i = Get(); d = i == 254 ? Match.TowerShot : i < defs.Length ? defs[i] : null; } }
        public void Item(ref Stack s)
        {
            var d = s?.Def; Def(ref d); if (d == null) { if (!Out) s = null; return; } int n = s?.Count ?? 0, p = s?.Plus ?? 0; Int(ref n); Int(ref p); if (Out) return;
            if (s != null && s.Id == d.Id) { s.Count = n; s.Plus = p; } else s = new Stack(d.Id, n, p);
        }
        public void List(List<Stack> l) { var n = Int(l.Count); if (!Out) { if (n < 0 || n > 200) throw new FormatException("数がおかしい"); while (l.Count > n) l.RemoveAt(l.Count - 1); while (l.Count < n) l.Add(null); } for (var i = 0; i < n; i++) { var s = l[i]; Item(ref s); if (!Out) l[i] = s; } if (!Out) l.RemoveAll(s => s == null); }
    }
}
