using System.Collections.Generic;
using UnityEngine;

namespace DigitalWorld.Game
{
    /// <summary>効果音と曲。波形をその場で合成する（音声ファイルは使わない）。</summary>
    public static class Sfx
    {
        private static AudioSource source, music; private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); private static readonly Dictionary<string, float> last = new Dictionary<string, float>();
        public static float Volume = 0.7f; public static Vector3 Ear;
        public static void Init(GameObject host) { source = host.AddComponent<AudioSource>(); music = host.AddComponent<AudioSource>(); music.loop = true; music.clip = Ambient(); music.Play(); SetVolume(Volume); }
        public static void SetVolume(float v) { Volume = v; if (source != null) { source.volume = v; music.volume = v * 0.28f; } }
        public static void At(string name, Vector3 pos, float gain = 1) { var d = Vector3.Distance(pos, Ear); if (d < 48) Play(name, gain * Mathf.Pow(1 - d / 48, 1.6f)); }
        public static void Play(string name, float gain = 1)
        {
            if (source == null || gain < 0.02f) return; if (last.TryGetValue(name, out var t) && Time.unscaledTime - t < 0.035f) return; last[name] = Time.unscaledTime;
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Make(name); source.PlayOneShot(c, gain);
        }
        private static AudioClip Make(string n)
        {
            switch (n)
            {
                case "pistol": return Wave(n, 0.16f, 0.3f, t => 900 - t * 4200, 0.35f); case "ddos": return Wave(n, 0.08f, 0.2f, t => 620 - t * 3000, 0.5f); case "track": return Wave(n, 0.2f, 0.26f, t => 1400 - t * 5000, 0.15f);
                case "cipher": return Wave(n, 0.42f, 0.42f, t => 520 - t * 1000, 0.5f); case "exploit": return Wave(n, 0.4f, 0.4f, t => 240 - t * 380, 0.55f); case "tower": return Wave(n, 0.14f, 0.24f, t => 480 - t * 1900, 0.2f);
                case "swing": return Wave(n, 0.16f, 0.24f, t => 260 + t * 900, 0.85f); case "hit": return Wave(n, 0.1f, 0.3f, t => 320 - t * 1500, 0.5f); case "hurt": return Wave(n, 0.2f, 0.34f, t => 190 - t * 500, 0.35f); case "block": return Wave(n, 0.18f, 0.28f, t => 1250 - t * 900, 0.2f);
                case "boom": return Wave(n, 0.75f, 0.55f, t => 110 - t * 90, 0.75f); case "break": return Wave(n, 1.3f, 0.6f, t => 90 - t * 40, 0.8f); case "dodge": return Wave(n, 0.2f, 0.18f, t => 500 - t * 1500, 0.8f); case "jump": return Wave(n, 0.16f, 0.16f, t => 330 + t * 1500, 0);
                case "reload": return Notes(n, 0.09f, 520, 700); case "click": return Notes(n, 0.05f, 900); case "open": return Notes(n, 0.06f, 660, 880); case "close": return Notes(n, 0.06f, 700, 520); case "get": return Notes(n, 0.06f, 988, 1319, 1568); case "heal": return Notes(n, 0.07f, 659, 880, 1109);
                case "build": return Notes(n, 0.08f, 392, 523, 784); case "hack": return Notes(n, 0.05f, 1175, 880, 1175, 1480); case "trap": return Notes(n, 0.11f, 466, 330, 233); case "deny": return Notes(n, 0.08f, 300, 240); case "kill": return Notes(n, 0.07f, 784, 1175, 1568); case "capture": return Notes(n, 0.11f, 523, 659, 784, 1047);
                case "lost": return Notes(n, 0.15f, 392, 330, 262); case "portal": return Wave(n, 0.6f, 0.26f, t => 300 + t * 1600, 0.15f); case "win": return Notes(n, 0.14f, 523, 659, 784, 1047, 784, 1047, 1319, 1568); case "lose": return Notes(n, 0.22f, 440, 392, 330, 262); case "scan": return Wave(n, 0.7f, 0.2f, t => 500 + t * 1300, 0.1f); default: return Notes(n, 0.05f, 800);
            }
        }
        private const int Rate = 44100;
        private static AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }
        private static AudioClip Wave(string n, float len, float vol, System.Func<float, float> freq, float noise)
        {
            var d = new float[(int)(len * Rate)]; float ph = 0, low = 0; var rnd = new System.Random(n.GetHashCode());
            for (var i = 0; i < d.Length; i++) { var t = i / (float)Rate; ph += Mathf.Max(30, freq(t)) / Rate * Mathf.PI * 2; var e = Mathf.Min(1, t * 400) * Mathf.Pow(1 - t / len, 2.2f); low += ((float)rnd.NextDouble() * 2 - 1 - low) * 0.35f; d[i] = (Mathf.Sin(ph) * (1 - noise) + (Mathf.Sin(ph * 2) > 0 ? 0.25f : -0.25f) * (1 - noise) + low * 1.6f * noise) * e * vol; }
            return Clip(n, d);
        }
        private static AudioClip Notes(string n, float step, params float[] f)
        {
            var d = new float[(int)((step * f.Length + 0.35f) * Rate)];
            for (var j = 0; j < f.Length; j++) for (var i = 0; i < (int)(0.35f * Rate); i++) { var t = i / (float)Rate; var at = (int)(j * step * Rate) + i; if (at < d.Length) d[at] += (Mathf.Sin(t * f[j] * Mathf.PI * 2) + 0.25f * Mathf.Sin(t * f[j] * Mathf.PI * 4)) * Mathf.Exp(-t * 13) * Mathf.Min(1, t * 300) * 0.16f; }
            return Clip(n, d);
        }
        /// <summary>4つの和音と、軽い打音でできた、くり返しの曲。</summary>
        private static AudioClip Ambient()
        {
            const int rate = 22050; const float beat = 0.5f; var chords = new[] { new[] { 110f, 220f, 261.6f, 329.6f, 440f }, new[] { 87.3f, 174.6f, 261.6f, 349.2f, 440f }, new[] { 130.8f, 261.6f, 329.6f, 392f, 523.3f }, new[] { 98f, 196f, 293.7f, 392f, 493.9f } };
            const float bar = beat * 8; var d = new float[(int)(rate * bar * 4)]; var rnd = new System.Random(4);
            for (var c = 0; c < 4; c++) for (var i = 0; i < (int)(rate * (bar + 1)); i++)
                {
                    var t = i / (float)rate; var env = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01(bar + 1 - t); float s = 0; for (var n = 1; n < 5; n++) s += Mathf.Sin(t * chords[c][n] * Mathf.PI * 2 + Mathf.Sin(t * 0.9f + n) * 0.5f) * 0.13f; s *= env;
                    if (t < bar) { var b = t % beat; s += Mathf.Sin(b * chords[c][0] * Mathf.PI * 2) * Mathf.Exp(-b * 5) * 0.5f; var h = t % (beat / 2); var note = chords[c][1 + (int)(t / (beat / 2)) * 3 % 4] * 2; s += Mathf.Sin(h * note * Mathf.PI * 2) * Mathf.Exp(-h * 11) * Mathf.Min(1, h * 300) * 0.22f; if ((int)(t / beat) % 2 == 1) s += ((float)rnd.NextDouble() - 0.5f) * Mathf.Exp(-b * 38) * 0.35f; }
                    d[((int)(c * bar * rate) + i) % d.Length] += s * 0.42f;
                }
            var clip = AudioClip.Create("ambient", d.Length, 1, rate, false); clip.SetData(d, 0); return clip;
        }
    }
}
