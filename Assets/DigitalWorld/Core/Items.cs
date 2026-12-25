using System;
using System.Collections.Generic;
using System.Linq;

namespace DigitalWorld.Core
{
    public enum ItemKind { Melee, Gun, Armor, Use, Trap, Material }
    /// <summary>攻撃の属性。物理のほかは、当てた相手に固有の効果を残す。</summary>
    public enum Element { Physical, Infect, Glitch, Overload, Track, Intrude, Cipher }

    public sealed class ItemDef
    {
        public string Id, Name, About;
        public ItemKind Kind;
        public Element Element;
        public float Damage, Rate = 1, Range, Speed, Spread, Reload, Splash, Vs = 1, Zoom = 1.25f;   // Rate＝毎秒の攻撃回数、Vs＝設備への倍率
        public int Mag, Stack = 1, Pellets = 1;
        public int Money, Shards, Crystals;      // 製作費
        public int Price;                        // 市場の値段（0＝売っていない）
        public bool Special;                     // 市場を占領したチームだけが買える
        public float Reduce;                     // 防具の軽減率
        public bool Weapon => Kind == ItemKind.Melee || Kind == ItemKind.Gun;
        public bool Craftable => Money > 0;
    }

    public static class Items
    {
        public const string Shard = "shard", Crystal = "crystal";
        public static readonly ItemDef[] All =
        {
            // 近接
            new ItemDef { Id = "sword", Name = "パケットソード", Kind = ItemKind.Melee, Damage = 24, Rate = 2.1f, Range = 3.1f, About = "はじめから持っている剣。素直で扱いやすい。" },
            new ItemDef { Id = "split", Name = "パケット分割剣", Kind = ItemKind.Melee, Damage = 20, Rate = 1.8f, Range = 3.2f, Pellets = 3, Speed = 34, Money = 110, Shards = 6, Price = 240, About = "振ると斬撃が3つのパケットに分かれて飛ぶ。" },
            new ItemDef { Id = "virus", Name = "ウイルスブレード", Kind = ItemKind.Melee, Element = Element.Infect, Damage = 20, Rate = 2.2f, Range = 3.1f, Money = 130, Shards = 8, Price = 280, About = "斬った相手を感染させる。感染は、近くの仲間にもうつる。" },
            new ItemDef { Id = "glitch", Name = "グリッチソード", Kind = ItemKind.Melee, Element = Element.Glitch, Damage = 27, Rate = 1.9f, Range = 3.3f, Money = 150, Shards = 8, Crystals = 1, Price = 340, About = "相手の画面を乱し、狙いをぶれさせる。" },
            new ItemDef { Id = "breaker", Name = "バックドアハンマー", Kind = ItemKind.Melee, Element = Element.Intrude, Damage = 36, Rate = 1.1f, Range = 3.4f, Vs = 2.6f, Money = 160, Shards = 10, Crystals = 1, Price = 380, Special = true, About = "重い一撃。設備に大きなダメージを与え、相手の防具を一時的に無効にする。" },
            // 銃
            new ItemDef { Id = "pistol", Name = "ビットピストル", Kind = ItemKind.Gun, Damage = 12, Rate = 4.5f, Range = 60, Speed = 95, Spread = 0.8f, Mag = 12, Reload = 1.1f, About = "はじめから持っている銃。" },
            new ItemDef { Id = "ddos", Name = "DDoSライフル", Kind = ItemKind.Gun, Element = Element.Overload, Damage = 6.5f, Rate = 11, Range = 55, Speed = 90, Spread = 2.2f, Mag = 45, Reload = 1.9f, Money = 140, Shards = 8, Price = 290, About = "大量の弾を送りつける。当て続けると相手が過負荷になり、動きも攻撃も遅くなる。" },
            new ItemDef { Id = "track", Name = "トラッキングガン", Kind = ItemKind.Gun, Element = Element.Track, Damage = 19, Rate = 3.4f, Range = 75, Speed = 120, Spread = 0.5f, Mag = 14, Reload = 1.4f, Money = 130, Shards = 8, Price = 270, About = "当てた相手に目印をつけ、8秒間、味方全員に位置を知らせる。" },
            new ItemDef { Id = "cipher", Name = "暗号弾ライフル", Kind = ItemKind.Gun, Element = Element.Cipher, Damage = 46, Rate = 1.05f, Range = 110, Speed = 170, Spread = 0.1f, Mag = 5, Reload = 2.2f, Zoom = 2.6f, Money = 180, Shards = 10, Crystals = 1, Price = 400, About = "中身を検査できない弾。防具もファイアウォールも素通りする。" },
            new ItemDef { Id = "exploit", Name = "エクスプロイトランチャー", Kind = ItemKind.Gun, Element = Element.Intrude, Damage = 42, Rate = 0.8f, Range = 70, Speed = 38, Spread = 0.6f, Splash = 4.2f, Vs = 2.4f, Mag = 3, Reload = 2.6f, Money = 220, Shards = 12, Crystals = 2, Price = 480, Special = true, About = "弱点を突く爆発弾。設備の破壊に向く。" },
            // 防具
            new ItemDef { Id = "armor", Name = "ファイアウォールアーマー", Kind = ItemKind.Armor, Reduce = 0.25f, Money = 120, Shards = 8, Price = 260, About = "受けるダメージを25％減らす。" },
            new ItemDef { Id = "vaccine", Name = "ワクチンスーツ", Kind = ItemKind.Armor, Reduce = 0.1f, Money = 110, Shards = 6, Price = 240, About = "ダメージを10％減らし、感染・グリッチ・過負荷・データ破損を防ぐ。" },
            new ItemDef { Id = "vault", Name = "暗号化ストレージ", Kind = ItemKind.Armor, Reduce = 0.08f, Money = 150, Shards = 6, Crystals = 1, Price = 330, About = "倒されても持ち物を落とさない。" },
            new ItemDef { Id = "proxy", Name = "プロキシマント", Kind = ItemKind.Armor, Reduce = 0.08f, Money = 130, Shards = 6, Crystals = 1, Price = 300, Special = true, About = "敵の監視システム・情報サーバーに映らない。" },
            // 消耗品
            new ItemDef { Id = "patch", Name = "修復パッチ", Kind = ItemKind.Use, Stack = 5, Money = 20, Shards = 1, Price = 40, About = "HPを55回復する。" },
            new ItemDef { Id = "antivirus", Name = "アンチウイルス", Kind = ItemKind.Use, Stack = 5, Money = 25, Shards = 1, Price = 45, About = "状態異常をすべて消し、12秒間防ぐ。" },
            new ItemDef { Id = "boost", Name = "オーバークロック", Kind = ItemKind.Use, Stack = 5, Money = 30, Shards = 2, Price = 55, About = "10秒間、移動と攻撃が速くなる。" },
            new ItemDef { Id = "backup", Name = "データバックアップ", Kind = ItemKind.Use, Stack = 3, Money = 50, Shards = 2, Price = 90, About = "次に倒されたとき、持ち物を落とさない。" },
            new ItemDef { Id = "scanner", Name = "パケットスキャナ", Kind = ItemKind.Use, Stack = 3, Money = 30, Shards = 2, Price = 60, About = "周囲45mの敵と罠を見つけ、味方に知らせる。" },
            new ItemDef { Id = "jammer", Name = "ジャマーグレネード", Kind = ItemKind.Use, Stack = 3, Money = 40, Shards = 2, Price = 75, About = "投げた場所の敵を妨害する。レーダー・武器の特殊効果・ハッキングが7秒間使えない。" },
            new ItemDef { Id = "decoy", Name = "偽情報ビーコン", Kind = ItemKind.Use, Stack = 3, Money = 40, Shards = 2, Price = 75, Special = true, About = "敵のレーダーに、いないはずの部隊を40秒間映す。" },
            // 罠
            new ItemDef { Id = "phishing", Name = "フィッシングメール", Kind = ItemKind.Trap, Stack = 3, Money = 40, Shards = 2, Price = 80, About = "パケット君に仕込む。開いた敵チームの資金を奪い、位置もばらす。" },
            new ItemDef { Id = "malware", Name = "マルウェア", Kind = ItemKind.Trap, Stack = 3, Money = 45, Shards = 3, Price = 90, About = "パケット君に仕込む。開いた敵は感染し、データ破損で全部落とす状態になる。" },
            new ItemDef { Id = "mine", Name = "トラップデータ", Kind = ItemKind.Trap, Stack = 3, Money = 35, Shards = 2, Price = 70, About = "足もとに仕掛ける。踏んだ敵にダメージとグリッチ。" },
            // 素材
            new ItemDef { Id = Shard, Name = "データ片", Kind = ItemKind.Material, Stack = 99, Price = 14, About = "製作と設備に使う素材。" },
            new ItemDef { Id = Crystal, Name = "コア結晶", Kind = ItemKind.Material, Stack = 20, Price = 70, About = "強力な装備と設備に使う、貴重な素材。" },
        };
        private static readonly Dictionary<string, ItemDef> map = All.ToDictionary(i => i.Id);
        public static ItemDef Get(string id) => id != null && map.TryGetValue(id, out var d) ? d : null;
    }

    public sealed class Stack
    {
        public string Id; public int Count = 1, Plus;      // Plus＝武器の強化
        public ItemDef Def => Items.Get(Id);
        public Stack(string id, int count = 1, int plus = 0) { Id = id; Count = count; Plus = plus; }
        public string Label => Def.Name + (Plus > 0 ? " +" + Plus : "") + (Count > 1 ? " ×" + Count : "");
    }

    /// <summary>枠の決まった入れもの。持ち物とチェストの両方に使う。</summary>
    public sealed class Bag
    {
        public readonly int Size; public readonly List<Stack> Slots = new List<Stack>();
        public Bag(int size) { Size = size; }
        public int Count(string id) => Slots.Where(s => s.Id == id).Sum(s => s.Count);

        /// <summary>入れられるだけ入れて、入らなかった数を返す。</summary>
        public int Add(string id, int count = 1, int plus = 0)
        {
            var max = Items.Get(id).Stack;
            foreach (var s in Slots) if (count > 0 && s.Id == id && s.Plus == plus && s.Count < max) { var n = Math.Min(count, max - s.Count); s.Count += n; count -= n; }
            while (count > 0 && Slots.Count < Size) { var n = Math.Min(count, max); Slots.Add(new Stack(id, n, plus)); count -= n; }
            return count;
        }
        public int Remove(string id, int count)
        {
            var left = count;
            for (var i = Slots.Count - 1; i >= 0 && left > 0; i--)
                if (Slots[i].Id == id) { var n = Math.Min(left, Slots[i].Count); Slots[i].Count -= n; left -= n; if (Slots[i].Count == 0) Slots.RemoveAt(i); }
            return count - left;
        }
        /// <summary>1枠をまるごと別の入れものへ移す。入りきらない分は残る。</summary>
        public bool MoveTo(Bag to, Stack s)
        {
            if (!Slots.Contains(s)) return false;
            var left = to.Add(s.Id, s.Count, s.Plus);
            if (left == s.Count) return false;
            if (left == 0) Slots.Remove(s); else s.Count = left;
            return true;
        }
    }
}
