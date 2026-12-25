using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DigitalWorld.Core;
using UnityEngine;

namespace DigitalWorld.Game
{
    /// <summary>オンライン対戦：サーバーとのやりとり、待合の状態、試合中の送受信。試合の同期そのものは Core/Net.cs。</summary>
    public sealed class Online
    {
        [Serializable] public sealed class Man { public int id, n, team, seat; }
        [Serializable] public sealed class Msg { public string t, code; public bool random; public int teams, size, difficulty, minutes, left, owner, you, seed, host, id; public int[] gone; public Man[] players; }
        private const int Version = 1;
        private readonly GameManager g; private Socket socket; private string first; private bool greeted; private NetSync sync; private int sentAt; private bool saidOver; private float opened;
        /// <summary>いまいる部屋（いなければ null）。</summary>
        public Msg Room { get; private set; } public float StartsAt { get; private set; } public string Error { get; private set; } public bool Random { get; private set; } public bool Playing => sync != null; public bool Busy => socket != null; public bool Host => Playing && !g.Match.Remote; public int Changed => sync?.Changed ?? 0; public int NameNumber { get; private set; }
        public bool Owner => Room != null && Room.owner == Room.you; public string MyName => NetName.Of(NameNumber);
        public static string Url { get; private set; }

        public Online(GameManager game)
        {
            g = game; NameNumber = PlayerPrefs.GetInt("netname", -1); if (NameNumber < 0 || g.Auto) Rename(); Url = (Resources.Load<TextAsset>("DW_Server")?.text ?? "").Trim(); var a = Environment.GetCommandLineArgs(); var i = Array.IndexOf(a, "-dw-server"); if (i >= 0 && i + 1 < a.Length) Url = a[i + 1];
            // 確認用：ブラウザ版は ?server=8787 のように、このPCの中のポートだけを指定できる（外部のサーバーへは誘導できない）
            var q = Application.absoluteURL ?? ""; var at = q.IndexOf("server=", StringComparison.Ordinal); if (GameManager.Web && at >= 0 && int.TryParse(new string(q.Substring(at + 7).TakeWhile(char.IsDigit).ToArray()), out var port) && port > 0 && port < 65536) Url = "ws://localhost:" + port;
        }
        public static bool Available => !string.IsNullOrEmpty(Url);
        public void Rename() { NameNumber = UnityEngine.Random.Range(0, 25600); if (!g.Auto) { PlayerPrefs.SetInt("netname", NameNumber); PlayerPrefs.Save(); } }

        // ───────── 待合 ─────────
        private void Say(string json) { if (socket == null || socket.State == Socket.Phase.Closed) { socket?.Close(); socket = new Socket(Url); greeted = false; first = json; opened = Time.realtimeSinceStartup; } else if (greeted) socket.Send(json); else first = json; }
        public void FindRandom() { Error = null; Random = true; Say("{\"t\":\"random\"}"); }
        public void Create() { Error = null; Random = false; Say("{\"t\":\"create\"}"); }
        public void Join(string code) { Error = null; Random = false; Say("{\"t\":\"join\",\"code\":\"" + new string(code.Where(char.IsDigit).ToArray()) + "\"}"); }
        public void Set(int teams, int size, int difficulty, int minutes) => Say("{\"t\":\"set\",\"teams\":" + teams + ",\"size\":" + size + ",\"difficulty\":" + difficulty + ",\"minutes\":" + minutes + "}");
        public void Team(int i) => Say("{\"t\":\"team\",\"team\":" + i + "}");
        public void Start() => Say("{\"t\":\"start\"}");
        public void Close() { socket?.Close(); socket = null; Room = null; sync = null; first = null; }
        /// <summary>結果画面から離れる。部屋にはいたまま。</summary>
        public void EndMatch() => sync = null;
        public void Forget() => Error = null;

        private static string Why(string code) => code switch { "noroom" => "その部屋IDの部屋は見つからない", "playing" => "その部屋は、もう試合を始めている", "roomfull" => "その部屋は満員", "teamfull" => "そのチームは満員", "many" => "人数がチームの枠より多い。設定を変えてください", "version" => "ゲームの版が古い。新しい版にしてください", "full" => "サーバーが混み合っている。少し待ってからもう一度", "misses" => "部屋IDを何度も間違えたので、接続を切った", "away" => "しばらく操作がなかったので、試合から外れた", "old" => "長い時間がたったので、部屋を閉じた", _ => "つながらなかった" };

        /// <summary>毎フレームの最初に呼ぶ：届いたものを順番に処理する。</summary>
        public void Pump()
        {
            if (socket == null) return; if (!greeted && socket.State == Socket.Phase.Open) { greeted = true; socket.Send("{\"t\":\"hello\",\"v\":" + Version + ",\"n\":" + NameNumber + "}"); if (first != null) socket.Send(first); first = null; }
            var list = new List<(byte[] d, bool text)>(); while (list.Count < 6000 && socket.Next(out var d, out var text)) list.Add((d, text)); var was = Room;
            for (var i = 0; i < list.Count && socket != null; i++) if (list[i].text) Text(JsonUtility.FromJson<Msg>(Encoding.UTF8.GetString(list[i].d))); else Data(list[i].d, list.Count - i > 30);
            if (socket != null && (socket.State == Socket.Phase.Closed || (!greeted && Time.realtimeSinceStartup - opened > 12))) Lost(Error ?? (greeted ? "サーバーとの接続が切れた" : "サーバーにつながらなかった。少し待ってからもう一度"));
        }
        private void Lost(string why)
        {
            var playing = Playing; Close(); Error = why; if (!playing || g.Match.Over) { g.Ui.NetChanged(); return; }
            // 試合の途中で切れたら、残りをCPUにして、手元で最後まで続けられるようにする
            foreach (var f in g.Match.Fighters.Where(f => f.Owner > 0 && f != g.Me).ToList()) g.Match.Leave(f.Owner); g.Match.TakeOver(); g.Ui.Toast(why + "。ここからはCPUと続ける", "bad");
        }
        private void Text(Msg m)
        {
            switch (m.t)
            {
                case "room": Room = m; Error = null; Random = m.random; StartsAt = Time.realtimeSinceStartup + m.left / 1000f; g.Ui.NetChanged(); break;
                case "note": Error = Why(m.code); if (Room == null) { socket?.Close(); socket = null; } g.Ui.NetChanged(); break;
                case "error": Lost(Why(m.code)); break;
                case "start": Begin(m); break;
                case "full": if (Host) Snapshot(true); break;
                case "host":
                    if (!Playing) break; var M = g.Match; foreach (var id in m.gone ?? new int[0]) { var f = M.Fighters.Find(x => x.Owner == id); if (f != null) g.Ui.Toast(f.Name + "が抜けた。CPUが引き継ぐ"); }
                    if (m.id == me) { var take = M.Remote; M.TakeOver(); foreach (var id in m.gone ?? new int[0]) M.Leave(id); if (take) Snapshot(true); } else if (!M.Remote) { M.HandOver(); sync.Reset(); }
                    break;
            }
        }
        private int me;
        private void Begin(Msg m)
        {
            me = m.you; if (Room != null && m.random) Room = null; var mine = m.players.First(p => p.id == m.you);
            g.StartOnline(new MatchSettings { Teams = m.teams, Size = m.size, Seed = m.seed, Difficulty = m.difficulty, Minutes = m.minutes, Seat = mine.team, You = m.you, Players = m.players.Select(p => new NetPlayer { Id = p.id, Team = p.team, Seat = p.seat, Name = NetName.Of(p.n) }).ToList() }, m.host != m.you);
            sync = new NetSync(g.Match); sentAt = 0; saidOver = false; if (Host) Snapshot(true);
        }
        private void Data(byte[] d, bool quiet)
        {
            if (!Playing || d.Length < 2) return;
            try { if (Host) { if (d.Length > 5) { var from = d[0] << 24 | d[1] << 16 | d[2] << 8 | d[3]; var body = new byte[d.Length - 4]; Array.Copy(d, 4, body, 0, body.Length); sync.Receive(from, body); } } else if (d[0] == NetSync.Snapshot) sync.Read(d, quiet); }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is IndexOutOfRangeException) { Debug.LogWarning("通信データを読めない: " + e.Message); }
        }

        // ───────── 試合中 ─────────
        private void Snapshot(bool full) { sync.Collect(g.Match.Events); socket?.Send(sync.Write(full)); sentAt = g.Match.Frame; }
        /// <summary>1歩進める直前（受け手）：操作を送る。</summary>
        public void Input() { var c = g.Me.Cmd; var t = g.Match.NetTick + 1; if (t % NetSync.Every == 0 || c.Jump || c.Dodge || c.Reload || c.Weapon >= 0 || c.Use != null) socket?.Send(NetSync.WriteInput(t, c)); }
        public void Act(Do what, int n, string id) => socket?.Send(NetSync.WriteAction(what, n, id));
        /// <summary>進めたあと（ホスト）：変わったものを送る。</summary>
        public void Output()
        {
            if (!Host || socket == null) return; if (g.Match.Over) { if (!saidOver) { saidOver = true; Snapshot(false); socket.Send("{\"t\":\"over\"}"); } return; }
            if (g.Match.Frame - sentAt >= NetSync.Every) Snapshot(false); else sync.Collect(g.Match.Events);
        }
    }
}
