using System;
using System.Text;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace DigitalWorld.Game
{
    /// <summary>WebSocket。ブラウザ版はブラウザのもの、Windows 版は .NET のものを使う。毎フレーム Next で取り出す。</summary>
    public sealed class Socket
    {
        public enum Phase { Opening, Open, Closed }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void DW_WsOpen(string url); [DllImport("__Internal")] private static extern int DW_WsState(); [DllImport("__Internal")] private static extern int DW_WsNext(); [DllImport("__Internal")] private static extern void DW_WsTake(byte[] to); [DllImport("__Internal")] private static extern void DW_WsSend(byte[] d, int n, int text); [DllImport("__Internal")] private static extern void DW_WsClose();
        public Socket(string url) => DW_WsOpen(url);
        public Phase State { get { var s = DW_WsState(); return s == 0 ? Phase.Opening : s == 1 ? Phase.Open : Phase.Closed; } }
        public void Send(byte[] d, bool text = false) => DW_WsSend(d, d.Length, text ? 1 : 0);
        public bool Next(out byte[] data, out bool text) { var n = DW_WsNext(); data = null; text = false; if (n < 0) return false; text = (n & 1) == 1; data = new byte[Math.Max(1, n >> 1)]; DW_WsTake(data); return true; }
        public void Close() => DW_WsClose();
#else
        private readonly ClientWebSocket ws = new ClientWebSocket(); private readonly CancellationTokenSource stop = new CancellationTokenSource(); private readonly ConcurrentQueue<(byte[] d, bool text)> got = new ConcurrentQueue<(byte[], bool)>(); private readonly BlockingCollection<(byte[] d, bool text)> outbox = new BlockingCollection<(byte[], bool)>(); private volatile int state;
        public Socket(string url) { Task.Run(() => Run(url)); }
        public Phase State => (Phase)state;
        private async Task Run(string url)
        {
            try
            {
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token)) { limit.CancelAfter(10000); await ws.ConnectAsync(new Uri(url), limit.Token); } state = 1; _ = Task.Run(Pump); var buf = new byte[65536]; var all = new System.IO.MemoryStream();
                while (ws.State == WebSocketState.Open) { var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), stop.Token); if (r.MessageType == WebSocketMessageType.Close) break; all.Write(buf, 0, r.Count); if (!r.EndOfMessage) continue; got.Enqueue((all.ToArray(), r.MessageType == WebSocketMessageType.Text)); all.SetLength(0); }
            }
            catch (Exception) { /* つながらない・切れた：どちらも Closed として扱う */ }
            state = 2; outbox.CompleteAdding();
        }
        private async Task Pump() { try { foreach (var (d, text) in outbox.GetConsumingEnumerable(stop.Token)) await ws.SendAsync(new ArraySegment<byte>(d), text ? WebSocketMessageType.Text : WebSocketMessageType.Binary, true, stop.Token); } catch (Exception) { state = 2; } }
        public void Send(byte[] d, bool text = false) { if (state == 1 && !outbox.IsAddingCompleted) try { outbox.Add((d, text)); } catch (InvalidOperationException) { } }
        public bool Next(out byte[] data, out bool text) { var ok = got.TryDequeue(out var m); data = m.d; text = m.text; return ok; }
        public void Close() { state = 2; stop.Cancel(); ws.Abort(); }
#endif
        public void Send(string s) => Send(Encoding.UTF8.GetBytes(s), true);
    }
}
