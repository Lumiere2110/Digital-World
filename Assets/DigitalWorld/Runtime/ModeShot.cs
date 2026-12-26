using System;
using System.Collections;
using System.IO;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;

namespace DigitalWorld.Game
{
    /// <summary>自動確認その2：-dw-autoshot フォルダ -dw-net 役。役は train（トレーニング）・host・guest（部屋の対戦）・random（ランダムマッチ）。</summary>
    public sealed class ModeShot : MonoBehaviour
    {
        public string Folder; private readonly System.Text.StringBuilder log = new System.Text.StringBuilder(); private bool failed; private string role; private GameManager G => GameManager.I; private Match M => G.Match; private Fighter Me => G.Me; private Online O => G.Online;
        private void Check(bool ok, string what) { log.AppendLine((ok ? "OK  " : "NG  ") + what); failed |= !ok; }
        private IEnumerator Shot(string n, float wait = 0.4f) { yield return new WaitForSecondsRealtime(wait); yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(Folder, role + "-" + n + ".png"), t.EncodeToPNG()); Destroy(t); }
        private static IEnumerator Until(Func<bool> f, float max) { var t = Time.realtimeSinceStartup + max; while (!f() && Time.realtimeSinceStartup < t) yield return null; }
        private static IEnumerator Sec(float s) { yield return new WaitForSecondsRealtime(s); }
        private string File_(string n) => Path.Combine(Folder, n);
        private void End() { log.Insert(0, failed ? "NG\n" : "ALL OK\n"); File.WriteAllText(File_(role + ".txt"), log.ToString()); Application.Quit(failed ? 1 : 0); }
        private void OnEnable() { Application.logMessageReceived += Log; }
        private void Log(string s, string trace, LogType t) { if (t == LogType.Exception || t == LogType.Error) { failed = true; log.AppendLine("NG  " + s + "\n" + trace); } }

        private IEnumerator Start()
        {
            Application.runInBackground = true; AudioListener.volume = 0; Directory.CreateDirectory(Folder); var a = Environment.GetCommandLineArgs(); role = a[Array.IndexOf(a, "-dw-net") + 1]; yield return Sec(1.5f);
            if (role == "train") yield return Train(); else if (role == "host") yield return Host(); else if (role == "guest") yield return Guest(); else yield return Random(); End();
        }

        private IEnumerator Train()
        {
            foreach (Ui.Page p in Enum.GetValues(typeof(Ui.Page))) if (p != Ui.Page.Lobby) { G.Ui.ShowTitle(p); yield return Shot("title-" + p, 0.25f); }
            G.StartMatch(Kind.Tutorial); var L = G.Lesson; Check(L != null && L.At == 0, "チュートリアルが始まる"); yield return Shot("lesson-00", 3.2f);
            while (!L.Finished && L.At < L.Steps.Count - 1) { var at = L.At; L.Skip(); yield return Shot("lesson-" + (at + 1).ToString("00"), at > 8 && at < 14 || at > 14 ? 0.9f : 0.35f); }
            L.Skip(); yield return Until(() => G.Mode == Mode.Result, 3); Check(G.Mode == Mode.Result, "最後の課題で完了の画面になる"); yield return Shot("lesson-end"); G.GoTitle(); yield return null;
            G.Setup.Teams = 3; G.Setup.Size = 4; G.PracticeStill = true; G.StartMatch(Kind.Practice); yield return Sec(3.5f); var pos = M.Fighters.Where(f => f != Me).Select(f => f.Pos).ToList(); yield return Sec(1); Check(M.Fighters.Where(f => f != Me).Select((f, i) => (f.Pos - pos[i]).Length()).Max() < 0.05f, "練習：CPUが動かない"); yield return Shot("practice");
            G.Ui.OpenRules(); yield return Shot("rules"); Check(G.Paused, "ルール変更中は止まる"); G.Ui.CloseModal(); G.Ui.ToggleStill(); yield return Sec(2); Check(M.Fighters.Where(f => f != Me).Count(f => f.Vel.Length() > 1) > 3, "練習：CPUが動きだす"); G.Ui.OpenPause(); yield return Shot("pause"); G.Ui.CloseModal(); G.GoTitle();
        }
        private IEnumerator Host()
        {
            O.Create(); G.Ui.ShowTitle(Ui.Page.Lobby); yield return Until(() => O.Room != null, 8); Check(O.Room?.code?.Length == 6, "部屋IDが出る"); if (O.Room == null) { End(); yield break; } File.WriteAllText(File_("code.txt"), O.Room.code); yield return Until(() => O.Room.players.Length == 2, 30); Check(O.Room.players.Length == 2, "相手が部屋に入る"); O.Set(3, 2, 1, 10); yield return Until(() => O.Room.teams == 3, 3); yield return Shot("lobby");
            O.Start(); yield return Until(() => O.Playing, 5); Check(O.Host && Me != null, "部屋主が試合を進める"); if (Me == null) yield break; yield return Sec(3); var p = Me.Pos; Me.Cmd.Move = new System.Numerics.Vector3(0.7f, 0, 0.7f); yield return Sec(1); Me.Cmd.Move = default; Check((Me.Pos - p).Length() > 3, "動ける"); var g = M.Fighters.Find(f => f.Human && f != Me); var q = g.Pos; yield return Until(() => (g.Pos - q).Length() > 3, 12); Check((g.Pos - q).Length() > 3, "相手の操作が届く"); yield return Shot("play"); M.Teams[g.Team].Money += 500; yield return Until(() => File.Exists(File_("guest-done")), 30); Check(File.Exists(File_("guest-done")), "相手の確認が終わる");
        }
        private IEnumerator Guest()
        {
            yield return Until(() => File.Exists(File_("code.txt")), 30); yield return Sec(0.3f); O.Join("111111"); G.Ui.ShowTitle(Ui.Page.Lobby); yield return Until(() => O.Error != null, 6); Check(O.Error != null && G.Ui.At_ == Ui.Page.Private || G.Ui.At_ == Ui.Page.Search, "ない部屋IDは断られる：" + O.Error); yield return Shot("noroom");
            O.Join(File.ReadAllText(File_("code.txt"))); G.Ui.ShowTitle(Ui.Page.Lobby); yield return Until(() => O.Playing, 30); Check(O.Playing && M.Remote, "部屋に入って試合が始まる"); if (!O.Playing) yield break; yield return Sec(3.5f); var h = M.Fighters.Find(f => f.Human && f != Me); Check(h != null && M.Fighters.Count(f => f.Human) == 2, "人は2人");
            var p = Me.Pos; var hp = h.Pos; Me.Cmd.Move = new System.Numerics.Vector3(-0.7f, 0, 0.7f); yield return Sec(0.15f); Check((Me.Pos - p).Length() > 0.2f, "押したらすぐ動く"); yield return Sec(1.6f); Me.Cmd.Move = default; yield return Sec(0.6f); Check((Me.Pos - p).Length() > 3, "動ける"); Check(M.Fighters.Where(f => !f.Human && !f.Guard && f.Alive).Count(f => f.Vel.Length() > 1) > 0, "CPUが動いて見える"); yield return Shot("play");
            var order = M.Teams[Me.Team].Order; G.Ui.NextOrder(); G.Act(Do.Order, 1); yield return Sec(1); Check(M.Teams[Me.Team].Order == Order.Attack, "画面からの操作が届く"); var t = M.Time; var frames = Time.frameCount; var began = Time.realtimeSinceStartup; yield return Sec(3); log.AppendLine("平均 fps " + ((Time.frameCount - frames) / (Time.realtimeSinceStartup - began)).ToString("0")); G.Ui.OpenPause(); var t2 = M.Time; yield return Shot("pause", 1); Check(!G.Paused && M.Time > t2 + 0.5f, "メニューを開いても試合は進む"); G.Ui.CloseModal();
            File.WriteAllText(File_("guest-done"), ""); yield return Until(() => !M.Remote, 15); Check(!M.Remote && O.Host, "部屋主が抜けたら引き継ぐ"); t = M.Time; yield return Sec(2); Check(M.Time > t + 1.5f && M.Fighters.Count(f => f.Human) == 1, "試合が続き、抜けた人はCPUになる"); yield return Shot("takeover");
            foreach (var e in M.Teams.Where(x => x.Index != Me.Team).ToList()) M.Wreck(e.Core, 99999, Me); yield return Until(() => G.Mode == Mode.Result, 3); Check(G.Mode == Mode.Result && M.Winner == Me.Team, "決着する"); yield return Shot("result"); yield return Until(() => O.Room != null, 3); G.GoTitle(); G.Ui.ShowTitle(Ui.Page.Lobby); yield return Shot("back"); Check(O.Room != null && O.Room.players.Length == 1 && O.Owner, "部屋に戻れる"); O.Close();
        }
        private IEnumerator Random()
        {
            var t = Time.realtimeSinceStartup; O.FindRandom(); G.Ui.ShowTitle(Ui.Page.Lobby); yield return Shot("wait-" + System.Diagnostics.Process.GetCurrentProcess().Id, 2); yield return Until(() => O.Playing, 20); role += System.Diagnostics.Process.GetCurrentProcess().Id; Check(O.Playing, "ランダムマッチが始まる " + (Time.realtimeSinceStartup - t).ToString("0.0") + "秒"); if (!O.Playing) yield break;
            log.AppendLine("勝負の形 " + M.Set.Teams + "チーム×" + M.Set.Size + "人、自分は" + M.Teams[Me.Team].Name + "、人 " + M.Fighters.Count(f => f.Human)); Check(M.Set.Minutes == 10 && M.Set.Difficulty == 1, "10分・ふつう"); Check(M.Fighters.Count(f => !f.Guard) == M.Set.Teams * M.Set.Size, "足りない人数はCPU"); yield return Shot("play", 4); O.Close();
        }
    }
}
