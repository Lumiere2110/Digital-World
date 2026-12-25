using System;
using System.Linq;
using DigitalWorld.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DigitalWorld.Game
{
    public enum Mode { Title, Play, Result }
    public enum Kind { Offline, Online, Tutorial, Practice }

    /// <summary>全体のまとめ役：試合を毎秒60回進め、キー入力を Command に変え、カメラを動かす。</summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        public Mode Mode { get; private set; } public Kind Kind { get; private set; } public Online Online { get; private set; } public Lesson Lesson { get; private set; } public bool PracticeStill = true;
        public Match Match { get; private set; }
        public WorldView View { get; private set; }
        public Ui Ui { get; private set; }
        public Camera Camera { get; private set; }
        public Fighter Me => Match?.Player;
        public MatchSettings Setup = new MatchSettings { Teams = 2, Size = 5, Difficulty = 1, Minutes = 15 };
        public float Yaw, Pitch = 8, Sensitivity = 1, Alpha; public bool Paused, Auto, NoGrab;           // Auto＝動作確認用に、キー入力を読まない
        private float acc, dist = 5.1f, fov = 62, shoulder = 0.75f; private bool wantLock; private Vector3 pivot; private int seed; private bool ended;

        private void Awake()
        {
            I = this; var args = Environment.GetCommandLineArgs(); var shot = Array.IndexOf(args, "-dw-autoshot"); Auto = shot >= 0; seed = Auto ? 3 : UnityEngine.Random.Range(1, 99999);
            Setup.Teams = PlayerPrefs.GetInt("teams", 2); Setup.Size = PlayerPrefs.GetInt("size", 5); Setup.Difficulty = PlayerPrefs.GetInt("difficulty", 1); Setup.Minutes = PlayerPrefs.GetInt("minutes", 15); Setup.Seat = Mathf.Min(PlayerPrefs.GetInt("seat", 0), Setup.Teams - 1); Sensitivity = PlayerPrefs.GetFloat("sensitivity", 1); Sfx.Volume = PlayerPrefs.GetFloat("volume", 0.7f);
            if (Auto) { Setup = new MatchSettings { Teams = 4, Size = 5, Difficulty = 1, Minutes = 15 }; Sensitivity = 1; }
            Scenery(); Sfx.Init(gameObject); Online = new Online(this); Application.quitting += Online.Close; Ui = new GameObject("UI").AddComponent<Ui>(); Ui.Init(this); GoTitle(); if (Auto) { if (Array.IndexOf(args, "-dw-net") >= 0) gameObject.AddComponent<ModeShot>().Folder = args[shot + 1]; else gameObject.AddComponent<AutoShot>().Folder = args[shot + 1]; }
        }
        private void Scenery()
        {
            var cam = new GameObject("Camera") { tag = "MainCamera" }; Camera = cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>(); Camera.fieldOfView = 62; Camera.farClipPlane = 600; Camera.nearClipPlane = 0.12f; Camera.allowHDR = true;
            var data = cam.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.FastApproximateAntialiasing; var v = new GameObject("Volume").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = Resources.Load<VolumeProfile>("DW_Volume");
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Art.Hex(0xFFEBC8); sun.intensity = 1.55f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.68f; sun.transform.rotation = Quaternion.Euler(42, -34, 0);
            RenderSettings.skybox = Resources.Load<Material>("Materials/Sky"); RenderSettings.sun = sun; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = Art.Hex(0x93B8DC); RenderSettings.ambientEquatorColor = Art.Hex(0x9FB4C4); RenderSettings.ambientGroundColor = Art.Hex(0x62808A);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = Art.Hex(0xBFE3E4); RenderSettings.fogDensity = 0.0024f; DynamicGI.UpdateEnvironment();
        }

        // ───────── 場面の切りかえ ─────────
        private void Load(MatchSettings set) { Lesson = null; ended = false; View?.Destroy(); Match = new Match(set); View = new WorldView(Match) { Me = Match.Player }; acc = 0; Paused = false; }
        public void GoTitle() { if (Kind == Kind.Online && Mode == Mode.Play) Online.Close(); Online.EndMatch(); Mode = Mode.Title; Kind = Kind.Offline; Backdrop(); Lock(false); Ui.ShowTitle(); }
        /// <summary>タイトルの後ろで流す、CPU同士の試合。</summary>
        private void Backdrop() => Load(new MatchSettings { Teams = 4, Size = 5, Seed = seed++, Human = false });
        /// <summary>画面からの操作。オンラインでは、試合を進めている人へ送る（結果は出来事として届く）。</summary>
        public string Act(Do what, int n = 0, string id = null) { if (!Match.Remote) return Match.Act(Me, what, n, id); Online.Act(what, n, id); return null; }
        public void StartOnline(MatchSettings set, bool remote) { Kind = Kind.Online; Mode = Mode.Play; Load(set); Match.Remote = remote; Begin(); }
        private void Begin() { Yaw = Me.Yaw * Mathf.Rad2Deg; Pitch = 6; pivot = Me.Pos.U() + Vector3.up * 1.7f; Lock(true); Ui.StartMatch(); }
        public void LookAt(System.Numerics.Vector3 p) { var d = p.U() - Me.Pos.U(); d.y = 0; if (d.sqrMagnitude > 0.1f) Yaw = Quaternion.LookRotation(d).eulerAngles.y; Me.Yaw = Me.PrevYaw = Yaw * Mathf.Deg2Rad; Pitch = 4; Snap(); }
        public void StartMatch(Kind kind = Kind.Offline)
        {
            Kind = kind; if (kind == Kind.Tutorial) { Mode = Mode.Play; Load(Lesson.Settings); Lesson = new Lesson(Match); Begin(); Lesson.Next = Ui.NextLesson; Ui.NextLesson(); return; }
            if (!Auto) { PlayerPrefs.SetInt("teams", Setup.Teams); PlayerPrefs.SetInt("size", Setup.Size); PlayerPrefs.SetInt("difficulty", Setup.Difficulty); PlayerPrefs.SetInt("minutes", (int)Setup.Minutes); PlayerPrefs.SetInt("seat", Setup.Seat); PlayerPrefs.Save(); }
            Setup.Seat = Mathf.Clamp(Setup.Seat, 0, Setup.Teams - 1); Setup.Seed = Auto ? 3 : seed++; Mode = Mode.Play; Load(new MatchSettings { Teams = Setup.Teams, Size = Setup.Size, Seed = Setup.Seed, Difficulty = Setup.Difficulty, Minutes = Setup.Minutes, Seat = Setup.Seat, Human = true, PlayerName = "あなた" });
            if (kind == Kind.Practice) Match.Rules.Still = PracticeStill; Begin();
        }
        public void SaveSettings() { Sfx.SetVolume(Sfx.Volume); if (Auto) return; PlayerPrefs.SetFloat("sensitivity", Sensitivity); PlayerPrefs.SetFloat("volume", Sfx.Volume); PlayerPrefs.Save(); }
        public static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int DW_IsPointerLocked();
        public static bool MouseLocked => DW_IsPointerLocked() == 1;
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void DW_Copy(string s);
        public static void Copy(string s) => DW_Copy(s);
#else
        public static bool MouseLocked => Cursor.lockState == CursorLockMode.Locked;
        public static void Copy(string s) => GUIUtility.systemCopyBuffer = s;
#endif
        /// <summary>ブラウザで、クリックするまでマウスを固定できない状態。</summary>
        public bool NeedClick => Web && wantLock && !MouseLocked; private float lockedFor;
        // ブラウザで固定が外れたあとは、いったん None に戻さないと固定し直されない
        public void Lock(bool on) { wantLock = on; if (Auto || NoGrab) return; if (on && !MouseLocked) Cursor.lockState = CursorLockMode.None; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        // ───────── 毎フレーム ─────────
        private void Update()
        {
            Application.runInBackground = Auto || Online.Busy;      // オンラインのあいだは、別の窓を開いても止めない
            Online.Pump(); var dt = Mathf.Min(Time.deltaTime, 0.1f); if (Mode == Mode.Play) Controls(dt);
            if (!Paused && !ended)
            {
                if (!Match.Over) { acc += dt; var n = 0; while (acc >= Match.Dt && n++ < 8) { acc -= Match.Dt; Step(); } if (acc > Match.Dt) acc = 0; Alpha = acc / Match.Dt; } if (Mode == Mode.Play) Online.Output();
                foreach (var e in Match.Events) { View.Play(e); if (Mode == Mode.Play) Ui.On(e); } Match.Events.Clear();
                if (Match.Over) { ended = true; if (Mode == Mode.Play) { Mode = Mode.Result; Lock(false); Ui.ShowResult(); } else if (Mode == Mode.Title) Backdrop(); }
            }
            View.HideMe = Mode == Mode.Play && dist < 1.1f; View.Update(Alpha, Paused ? 0 : dt);
            if (Mode == Mode.Play) Follow(dt); else Orbit();
            Sfx.Ear = Mode == Mode.Play ? pivot : Camera.transform.position; Ui.Tick(dt);
        }
        private void Step()
        {
            if (Match.Remote) { Online.Input(); Match.Follow(); return; } if (Online.Playing) Match.Idle(); Lesson?.Before(); Match.Tick(); if (Lesson == null) return; Lesson.After(); if (Lesson.Moved) { Lesson.Moved = false; Yaw = Me.Yaw * Mathf.Rad2Deg; Pitch = 0; Snap(); }
        }
        private void Orbit() { var a = Time.unscaledTime * 0.035f + 0.6f; Camera.fieldOfView = 55; Camera.transform.position = new Vector3(Mathf.Cos(a) * 74, 33, Mathf.Sin(a) * 74); Camera.transform.LookAt(new Vector3(0, 7, 0)); Camera.transform.Rotate(0, -13, 0, Space.World); }

        private void Controls(float dt)
        {
            var me = Me; var c = me.Cmd; var kb = Keyboard.current; var mouse = Mouse.current; if (Auto || kb == null || mouse == null) { Aim(c); return; }
            // ブラウザは Esc をマウスの解放に使い、ゲームにはキーが届かない。しばらく固定されていたマウスが外れたら Esc とみなす
            if (NeedClick && lockedFor > 0.3f && !Ui.ModalOpen) Ui.OpenPause(); lockedFor = MouseLocked ? lockedFor + Time.unscaledDeltaTime : 0;
            if (kb.escapeKey.wasPressedThisFrame) { if (Ui.ModalOpen) Ui.CloseModal(); else Ui.OpenPause(); }
            else if (kb.tabKey.wasPressedThisFrame || (Ui.ModalOpen && kb.eKey.wasPressedThisFrame && !Paused)) { if (Ui.ModalOpen && !Paused) { Ui.CloseModal(); me.Rest = 1; } else if (!Paused) Ui.OpenBag(); }
            else if (Kind == Kind.Practice && kb.pKey.wasPressedThisFrame) { if (Ui.ModalOpen) Ui.CloseModal(); else Ui.OpenRules(); } else if (Kind == Kind.Practice && kb.oKey.wasPressedThisFrame && !Ui.ModalOpen) Ui.ToggleStill();
            else if (Lesson != null && !Ui.ModalOpen && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Lesson.Ok();
            else if (kb.mKey.wasPressedThisFrame && !Paused) { if (Ui.ModalOpen) Ui.CloseModal(); else Ui.OpenMap(); }
            var free = !Ui.ModalOpen; if (wantLock != free) Lock(free); if (free && !NoGrab && !MouseLocked && mouse.leftButton.wasPressedThisFrame) { Lock(true); return; }
            if (!free) { var keep = c.Aim; c.Clear(); c.Aim = keep; return; }
            var d = mouse.delta.ReadValue(); var k = Sensitivity * (me.Aiming ? 0.55f / me.Gun.Def.Zoom * 1.25f : 1); Yaw += d.x * 0.09f * k; Pitch = Mathf.Clamp(Pitch - d.y * 0.075f * k, -55, 65);
            Yaw += ((kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0)) * 110 * dt; Pitch = Mathf.Clamp(Pitch - ((kb.upArrowKey.isPressed ? 1 : 0) - (kb.downArrowKey.isPressed ? 1 : 0)) * 70 * dt, -55, 65);
            var move = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), 0, (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)); c.Move = (Quaternion.Euler(0, Yaw, 0) * Vector3.ClampMagnitude(move, 1)).N(); c.Run = kb.leftShiftKey.isPressed; c.Attack = mouse.leftButton.isPressed; c.Alt = mouse.rightButton.isPressed; c.Interact = kb.eKey.isPressed; c.Inspect = kb.fKey.isPressed;
            if (kb.spaceKey.wasPressedThisFrame) c.Jump = true; if (!Web && kb.leftCtrlKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) c.Dodge = true; if (kb.rKey.wasPressedThisFrame) c.Reload = true;
            if (kb.digit1Key.wasPressedThisFrame) c.Weapon = 0; if (kb.digit2Key.wasPressedThisFrame) c.Weapon = 1; if (kb.qKey.wasPressedThisFrame || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.1f && me.Cool <= 0) c.Weapon = 1 - me.Active;
            for (var i = 0; i < 7; i++) if (kb[Key.Digit3 + i].wasPressedThisFrame) { var q = Ui.Quick(me); if (i < q.Count) c.Use = q[i]; } if (kb.tKey.wasPressedThisFrame) Ui.NextOrder(); Aim(c);
        }
        /// <summary>画面の中央が指している場所を、狙う点にする。</summary>
        public void Aim(Command c)
        {
            if (Auto) return; var t = Camera.transform; Vector3 a = t.position + t.forward * Mathf.Max(0.6f, dist * 0.9f), b = a + t.forward * 160; Match.World.Ray(a.N(), b.N(), Me.Team, out var k);
            foreach (var f in Match.Fighters) if (f.Alive && f.Team != Me.Team) { var n = Match.Near(a.N(), b.N(), f.Pos + new System.Numerics.Vector3(0, 0.9f, 0), 0.6f, 0.95f); if (n < k) k = n; } c.Aim = Vector3.Lerp(a, b, Mathf.Max(k, 0.01f)).N();
        }
        public void Follow(float dt)
        {
            var me = Me; var aim = me.Alive && me.Aiming; var p = Vector3.Lerp(me.Prev.U(), me.Pos.U(), Alpha) + Vector3.up * 1.7f; pivot = (p - pivot).sqrMagnitude > 400 ? p : Vector3.Lerp(pivot, p, 1 - Mathf.Exp(-24 * dt));
            var rot = Quaternion.Euler(Pitch, Yaw, 0); shoulder = Mathf.Lerp(shoulder, me.Active == 1 ? 1.1f : 0.85f, dt * 8); var side = rot * Vector3.right * shoulder; Match.World.Ray(pivot.N(), (pivot + side * 1.35f).N(), me.Team, out var s); var from = pivot + side * Mathf.Min(1, s * 0.8f);
            var want = !me.Alive ? 7 : aim ? 2.6f : 5.1f; var back = rot * Vector3.back; Match.World.Ray(from.N(), (from + back * (want + 0.35f)).N(), me.Team, out var k); var room = Mathf.Max(0.3f, k * (want + 0.35f) - 0.35f); dist = room < dist ? Mathf.Lerp(dist, room, 1 - Mathf.Exp(-40 * dt)) : Mathf.Lerp(dist, room, dt * 7); if (dist > room + 0.3f && k < 1) dist = room;
            var shake = UnityEngine.Random.insideUnitSphere * View.Fx.Shake; var pos = from + back * dist; pos.y = Mathf.Max(0.25f, pos.y); Camera.transform.SetPositionAndRotation(pos + shake * 0.35f, rot * Quaternion.Euler(shake.x * 1.5f, shake.y * 1.5f, 0));
            fov = Mathf.Lerp(fov, aim ? 62 / me.Gun.Def.Zoom : me.Boost > 0 ? 68 : 62, dt * 11); Camera.fieldOfView = fov;
            // カメラと自分のあいだに入った人は、視界をふさがないように消す
            foreach (var v in View.Fighters.Values) if (v.F != me && v.F.Alive) { var c = v.Pos + Vector3.up; var u = Vector3.Dot(c - pos, -back); if (u > -0.5f && u < dist && (pos - back * u - c).sqrMagnitude < 0.8f) v.Root.SetActive(false); }
        }
        public void Snap() { pivot = Me.Pos.U() + Vector3.up * 1.7f; dist = 5.1f; Follow(0.0001f); }
    }
}
