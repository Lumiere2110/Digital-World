using System;
using System.Collections.Generic;
using System.Numerics;

namespace DigitalWorld.Core
{
    /// <summary>1歩ぶんの操作。人間も CPU もこれだけで動く。</summary>
    public sealed class Command
    {
        public Vector3 Move;                 // 世界座標の向き（長さ0〜1）
        public Vector3 Aim = new Vector3(0, 1, 1);   // 狙っている場所
        public bool Run, Jump, Dodge, Attack, Alt, Reload, Interact, Inspect;
        public int Weapon = -1;              // 0＝近接、1＝銃
        public string Use;                   // 使うアイテム
        public void Clear() { Move = Vector3.Zero; Run = Jump = Dodge = Attack = Alt = Reload = Interact = Inspect = false; Weapon = -1; Use = null; }
    }

    public enum Order { Free, Attack, Defend, Capture, Collect }
    public enum DropRule { Half, All, Keep }

    public sealed class Fighter
    {
        public int Id, Team, Owner; public string Name; public bool Human, Guard, Boss;      // Owner＝オンラインの参加者番号（0＝CPU か1人用）
        public int Ack; public Vector3 NetPos, NetVel; public float NetYaw, NetAge;           // 通信の受け手が使う
        public Vector3 Pos, Prev, Vel, Home; public float Yaw, PrevYaw, Pitch; public bool Grounded = true;
        public float Hp = 100, MaxHp = 100, Stamina = 100, Respawn; public bool Alive = true;
        public readonly Command Cmd = new Command();
        // 装備
        public Stack Melee = new Stack("sword"), Gun = new Stack("pistol"), Armor; public int Active = 1;
        public readonly Bag Bag = new Bag(12); public int Ammo = 12;
        public float Cool, Reloading, Swing, Strike, DodgeT, DodgeCool, Hurt, UseCool; public Vector3 DodgeDir; public int Combo;
        // 状態（残り秒）
        public float Infect, Glitch, Load, Jam, Corrupt, Boost, Immune, Safe, NoArmor, Combat; public bool Backup; public Fighter InfectBy;
        public readonly float[] Seen = new float[4];      // チームごとに、位置が見えている残り時間
        // 操作の途中
        public Target Channel; public float ChannelTime; public bool Inspecting;
        public int Kills, Deaths, Streak, Captures; public float Damage; public Fighter LastHit;
        public Brain Brain; public float Rest;
        public Vector3 Eye => Pos + new Vector3(0, 1.25f, 0); public Vector3 Chest => Pos + new Vector3(0, 0.95f, 0);
        public Stack Hand => Active == 0 ? Melee : Gun;
        public bool Guarding, Aiming;
        public bool Bounty => Streak >= 4;
        public float Slow => 1 - 0.5f * Load;
    }

    public enum StructKind { Core, Gate, Tower, Watch, Repair, Jammer, Barracks }
    public sealed class Structure
    {
        public StructKind Kind; public int Team, Level = 1, Slot = -1, Id; public Vector3 Pos; public float Hp, MaxHp, Radius, Height, Yaw;
        public float Off, Hijack, Cool, Hurt, Timer, HackLock; public int HijackBy = -1; public Solid Body; public Site Site; public Fighter Target;
        public bool Alive => Hp > 0;
        public int Side => Hijack > 0 ? HijackBy : Team;
        public Vector3 Top => Pos + new Vector3(0, Height * 0.85f, 0);
        public static string Name(StructKind k)
        {
            switch (k) { case StructKind.Core: return "拠点サーバー"; case StructKind.Gate: return "ファイアウォール"; case StructKind.Tower: return "防衛タワー"; case StructKind.Watch: return "監視システム"; case StructKind.Repair: return "修復装置"; case StructKind.Jammer: return "通信遮断装置"; default: return "防衛CPU"; }
        }
        public static string About(StructKind k)
        {
            switch (k)
            {
                case StructKind.Gate: return "敵の侵入を防ぐ門。強化すると耐久が上がる。"; case StructKind.Tower: return "近づいた敵を自動で攻撃する。"; case StructKind.Watch: return "広い範囲の敵を見つけ、レーダーに映す。";
                case StructKind.Repair: return "拠点サーバー・設備・味方を少しずつ直す。"; case StructKind.Jammer: return "拠点に入った敵を妨害し、特殊効果とハッキングを封じる。"; case StructKind.Barracks: return "拠点を守るCPUを配置する。倒されても補充される。"; default: return "壊されるとチームは敗北する。";
            }
        }
    }

    public enum SiteKind { Resource, Market, Info, Defense, Comm, Center }
    public sealed class Site
    {
        public SiteKind Kind; public string Name; public Vector3 Pos, Face, Terminal; public int Index, Owner = -1, CapTeam = -1; public float Cap, Lock, Timer; public bool Contested;
        public readonly List<Relay> Relays = new List<Relay>(); public readonly List<Fighter> Guards = new List<Fighter>(); public readonly List<Structure> Towers = new List<Structure>();
        public float Radius => Kind == SiteKind.Center ? 15 : 9;
        public float Need => Kind == SiteKind.Center ? 15 : 8;
        public static string Title(SiteKind k)
        {
            switch (k) { case SiteKind.Resource: return "資源サーバー"; case SiteKind.Market: return "市場サーバー"; case SiteKind.Info: return "情報サーバー"; case SiteKind.Defense: return "防衛サーバー"; case SiteKind.Comm: return "通信サーバー"; default: return "中央サーバー"; }
        }
        public static string How(SiteKind k)
        {
            switch (k)
            {
                case SiteKind.Resource: return "円の中に8秒とどまる"; case SiteKind.Market: return "管理端末をハッキングする"; case SiteKind.Info: return "3つの中継器を30秒以内に起動する"; case SiteKind.Defense: return "守護者を倒し、円の中に8秒とどまる";
                case SiteKind.Comm: return "3つの中継器を1→2→3の順に起動する"; default: return "ほかに2か所を占領し、守護者を倒して、円の中に15秒とどまる";
            }
        }
        public static string Gain(SiteKind k)
        {
            switch (k)
            {
                case SiteKind.Resource: return "資金と素材が定期的に入る"; case SiteKind.Market: return "特別な商品と2割引"; case SiteKind.Info: return "敵の位置が定期的に分かる"; case SiteKind.Defense: return "迎撃塔が味方になり、拠点のタワーも強くなる";
                case SiteKind.Comm: return "拠点との転送と、パケット君の誘導"; default: return "収入1.5倍・敵の位置・拠点の自動修復";
            }
        }
    }
    public sealed class Relay { public Site Site; public int Number, Team = -1; public Vector3 Pos; public float Time; }

    public sealed class Router { public int Index, Team = -1; public Vector3 Pos; public float Time; }

    public enum PacketKind { Normal, Weapon, Info, Cipher, Fake, Heavy, Fast }
    public sealed class Packet
    {
        public int Id; public PacketKind Kind; public Vector3 Pos, Prev; public float Yaw, PrevYaw, Speed, Age; public bool Opened;
        public List<int> Route; public int Leg, Dest; public float Lane;
        public int Money; public readonly List<Stack> Items = new List<Stack>();
        public string Trap; public int TrapTeam = -1; public readonly bool[] Known = new bool[4];    // 罠と見抜いたチーム
        public float Gone; public int Routed = -1;
        /// <summary>罠が入っていると、差出人の名前が一文字だけ違う。</summary>
        public string Label
        {
            get
            {
                string head = Kind == PacketKind.Weapon ? "武器" : Kind == PacketKind.Info ? "情報" : Kind == PacketKind.Cipher ? "暗号化" : Kind == PacketKind.Heavy ? "重量" : Kind == PacketKind.Fast ? "高速" : "";
                return head + (Trap != null ? new[] { "パケツト君", "バケット君", "パケット若" }[Id % 3] : "パケット君");
            }
        }
    }

    public sealed class DropBox { public int Id; public Vector3 Pos; public float Life = 90; public string From; public readonly List<Stack> Items = new List<Stack>(); }
    public sealed class Spawn { public Vector3 Pos; public Stack Item; public float Time; }
    public sealed class Mine { public int Id, Team; public Vector3 Pos; public float Arm = 1.5f; public readonly bool[] Known = new bool[4]; }
    public sealed class Decoy { public int Id, Team; public Vector3 Pos; public float Time = 40; public float Seed; }
    public sealed class Shot
    {
        public int Id, Team; public Fighter By; public Structure Tower; public Vector3 Pos, Prev, Vel; public float Life, Damage; public ItemDef Def; public bool Grenade, Dead, Special = true; public int Plus;
    }

    public enum TargetKind { Packet, Box, Relay, Market, Shop, Chest, Bench, Slot, Portal, Hack, Loot, Router, Mend }
    public sealed class Target
    {
        public TargetKind Kind; public object Ref; public float Time; public string Text; public int Index;
        public bool Same(Target o) => o != null && o.Kind == Kind && ReferenceEquals(o.Ref, Ref) && o.Index == Index;
    }

    public sealed class Slot { public int Index; public Vector3 Pos; public Structure Built; }
    public sealed class Team
    {
        public int Index; public string Name; public Vector3 Base; public bool Alive = true; public float Money = 250, Income, Dealt;
        public readonly Bag Chest = new Bag(30); public Structure Core; public readonly List<Structure> Gates = new List<Structure>(); public readonly List<Slot> Slots = new List<Slot>();
        public Vector3 ChestPos, BenchPos, PortalPos, SpawnPos; public Order Order = Order.Free; public int Target = -1; public float Wave, ShareTime;
        public readonly List<Fighter> Members = new List<Fighter>(); public int Kills; public float OutAt, LootLock; public bool Out => !Alive;
    }

    public enum Ev { Swing, Shoot, Hit, Block, Hurt, Kill, Boom, Spark, Pickup, Open, Trap, Capture, Lost, Built, Broken, Hacked, Out, End, Respawn, Use, Portal, Ui, Info, Deny, Reload, Jump, Dodge, Heal, Deliver, Plant, Routed, Known }
    /// <summary>見た目・音・お知らせのための出来事。ルールには影響しない。</summary>
    public struct GameEvent { public Ev Kind; public Vector3 Pos; public Fighter Who, Other; public int Team; public string Text; public object Ref; public float Value; }
}
