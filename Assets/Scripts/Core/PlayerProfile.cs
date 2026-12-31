using System;
using System.Collections.Generic;

namespace Fishing.Core
{
    [Serializable]
    public sealed class AlbumEntry
    {
        public string SpeciesId;
        public int Count;
        public int BestRarity;
        public float MinKg, MaxKg;
        public float MinCm, MaxCm;
    }

    [Serializable]
    public sealed class BaitStack
    {
        public string BaitId;
        public int Count;
    }

    /// <summary>鱼篓里的一条鱼。</summary>
    [Serializable]
    public sealed class CaughtFish
    {
        public string SpeciesId;
        public int Rarity;
        public float WeightKg;
        public float LengthCm;
        public int Price;

        public static CaughtFish From(FishInstance fish) => new CaughtFish
        {
            SpeciesId = fish.Species.Id, Rarity = (int)fish.Rarity,
            WeightKg = fish.WeightKg, LengthCm = fish.LengthCm, Price = fish.Price,
        };
    }

    public struct CatchReport
    {
        public bool NewSpecies;
        public bool WeightRecord;
        /// <summary>这条鱼能卖多少鳞币。</summary>
        public int Value;
        public int Experience;
        public int LevelsGained;
        /// <summary>等级已达到考核上限，需要先完成考核。</summary>
        public bool CertificationBlocked;
    }

    /// <summary>玩家进度。只含可序列化字段，便于用 JsonUtility 存档。</summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public const int MaxLevel = 50;

        public int Level = 1;
        public int Experience;
        public int Coins = 200;
        public int TotalCaught;
        /// <summary>当前所在钓场："lake"（秋韵湖畔）或 "cave"（幽谷岩洞）。</summary>
        public string CurrentMap = "lake";

        public string RodId = "rod_float";
        public string LineId = "line_white";
        public string ReelId = "reel_basic";
        public string BaitId = "dough_white";

        public List<string> OwnedGear = new List<string> { "rod_float", "line_white", "reel_basic" };
        public List<BaitStack> Baits = new List<BaitStack> { new BaitStack { BaitId = "dough_blue", Count = 10 } };
        public List<AlbumEntry> Album = new List<AlbumEntry>();
        /// <summary>鱼篓：钓到还没卖的鱼，按钓获顺序排列。</summary>
        public List<CaughtFish> Basket = new List<CaughtFish>();
        /// <summary>矿石收藏：岩壁凿出或水底打捞获得的原矿，可检视、挂在鱼竿上或卖出。</summary>
        public List<OreInstance> Ores = new List<OreInstance>();
        /// <summary>当前挂在鱼竿上的矿石唯一编号，为空表示未挂装。</summary>
        public string EquippedOreUid = "";
        /// <summary>累计触发水底奇遇次数。</summary>
        public int MysteryCount;

        public Rod Rod => GearDatabase.Find(GearDatabase.Rods, RodId);
        public Line Line => GearDatabase.Find(GearDatabase.Lines, LineId);
        public Reel Reel => GearDatabase.Find(GearDatabase.Reels, ReelId);
        public Bait Bait => GearDatabase.Find(GearDatabase.Baits, BaitId);
        public OreInstance EquippedOre => string.IsNullOrEmpty(EquippedOreUid) ? null : Ores?.Find(o => o.Uid == EquippedOreUid);
        public float OreLuckBonus => EquippedOre?.LuckBonus ?? 0f;

        public static int ExperienceFor(int level) => 40 + 12 * level;

        /// <summary>当前考核进度允许的等级上限。</summary>
        public int LevelCap
        {
            get
            {
                if (TotalCaught < 10) return 10;
                if (BestKg("mullet") < 1.5f || BestKg("zander") < 2.5f) return 20;
                if (BestKg("culter") <= 0f || BestKg("bichir") <= 0f) return 30;
                if (BestKg("clarias") <= 0f || BestKg("grouper") <= 0f || BestKg("shark") <= 0f) return 40;
                return MaxLevel;
            }
        }

        public string CertificationHint
        {
            get
            {
                switch (LevelCap)
                {
                    case 10: return "考核：累计钓上 10 条鱼";
                    case 20: return "考核：钓上 1.5 公斤以上的鲻鱼和 2.5 公斤以上的梭鲈";
                    case 30: return "考核：钓上翘嘴鱼和恩氏多鳍鱼";
                    case 40: return "考核：钓上北非胡子鲶、苔纹石斑鱼和幼鲨";
                    default: return "已通过全部考核";
                }
            }
        }

        public AlbumEntry Entry(string speciesId) => Album.Find(e => e.SpeciesId == speciesId);

        float BestKg(string speciesId) => Entry(speciesId)?.MaxKg ?? 0f;

        /// <summary>登记一条鱼并放进鱼篓。图鉴和考核只看钓获，之后卖掉不受影响。</summary>
        public CatchReport Register(FishInstance fish)
        {
            var report = new CatchReport { Value = fish.Price, Experience = fish.Experience };

            var entry = Entry(fish.Species.Id);
            if (entry == null)
            {
                entry = new AlbumEntry
                {
                    SpeciesId = fish.Species.Id,
                    MinKg = fish.WeightKg, MaxKg = fish.WeightKg,
                    MinCm = fish.LengthCm, MaxCm = fish.LengthCm,
                };
                Album.Add(entry);
                report.NewSpecies = true;
            }
            else
            {
                report.WeightRecord = fish.WeightKg > entry.MaxKg;
                entry.MinKg = Math.Min(entry.MinKg, fish.WeightKg);
                entry.MaxKg = Math.Max(entry.MaxKg, fish.WeightKg);
                entry.MinCm = Math.Min(entry.MinCm, fish.LengthCm);
                entry.MaxCm = Math.Max(entry.MaxCm, fish.LengthCm);
            }
            entry.Count++;
            entry.BestRarity = Math.Max(entry.BestRarity, (int)fish.Rarity);

            TotalCaught++;
            Basket.Add(CaughtFish.From(fish));
            report.LevelsGained = AddExperience(report.Experience);
            report.CertificationBlocked = Level < MaxLevel && Level >= LevelCap;
            return report;
        }

        /// <summary>鱼篓里所有鱼的总价。</summary>
        public int BasketValue
        {
            get
            {
                int sum = 0;
                foreach (CaughtFish fish in Basket) sum += fish.Price;
                return sum;
            }
        }

        /// <summary>卖掉鱼篓里的一条鱼，返回所得。</summary>
        public int Sell(int index)
        {
            if (index < 0 || index >= Basket.Count) return 0;
            int price = Basket[index].Price;
            Basket.RemoveAt(index);
            Coins += price;
            return price;
        }

        /// <summary>卖掉鱼篓里的全部鱼，返回所得。</summary>
        public int SellAll()
        {
            int sum = BasketValue;
            Basket.Clear();
            Coins += sum;
            return sum;
        }

        public void AddOre(OreInstance ore)
        {
            if (ore == null) return;
            if (Ores == null) Ores = new List<OreInstance>();
            Ores.Add(ore);
        }

        public bool EquipOre(string uid)
        {
            if (string.IsNullOrEmpty(uid))
            {
                EquippedOreUid = "";
                return true;
            }
            if (Ores == null || Ores.Find(o => o.Uid == uid) == null) return false;
            EquippedOreUid = uid;
            return true;
        }

        public int SellOre(string uid)
        {
            if (Ores == null) return 0;
            int idx = Ores.FindIndex(o => o.Uid == uid);
            if (idx < 0) return 0;
            int price = Ores[idx].Price;
            Ores.RemoveAt(idx);
            if (EquippedOreUid == uid) EquippedOreUid = "";
            Coins += price;
            return price;
        }

        public void GrantBonusBait(string baitId, int count)
        {
            if (string.IsNullOrEmpty(baitId) || count <= 0) return;
            var stack = Baits.Find(b => b.BaitId == baitId);
            if (stack == null) Baits.Add(new BaitStack { BaitId = baitId, Count = count });
            else stack.Count += count;
        }

        int AddExperience(int amount)
        {
            int before = Level;
            Experience += amount;
            while (Level < LevelCap && Experience >= ExperienceFor(Level))
            {
                Experience -= ExperienceFor(Level);
                Level++;
            }
            // 卡在考核或满级时，经验最多存满一级。
            if (Level >= LevelCap) Experience = Math.Min(Experience, ExperienceFor(Level));
            return Level - before;
        }

        /// <summary>免费的基础饵不限量。</summary>
        public int BaitCount(Bait bait)
        {
            if (bait.Price == 0) return int.MaxValue;
            return Baits.Find(b => b.BaitId == bait.Id)?.Count ?? 0;
        }

        /// <summary>消耗一份当前鱼饵；用完后自动换回同钓法的免费饵。</summary>
        public void ConsumeBait()
        {
            var bait = Bait;
            if (bait.Price == 0) return;
            var stack = Baits.Find(b => b.BaitId == bait.Id);
            if (stack != null && stack.Count > 0) stack.Count--;
            if (BaitCount(bait) == 0) BaitId = DefaultBait(bait.Method).Id;
        }

        public bool Owns(GearItem item) => item is Bait bait ? BaitCount(bait) > 0 : OwnedGear.Contains(item.Id);

        public bool Buy(GearItem item, int count = 1)
        {
            bool isBait = item is Bait;
            if (!isBait) count = 1;
            if (count < 1 || Level < item.UnlockLevel) return false;
            if (isBait ? item.Price == 0 : Owns(item)) return false;

            long cost = (long)item.Price * count;
            if (Coins < cost) return false;
            Coins -= (int)cost;

            if (!isBait)
            {
                OwnedGear.Add(item.Id);
                return true;
            }
            var stack = Baits.Find(b => b.BaitId == item.Id);
            if (stack == null) Baits.Add(new BaitStack { BaitId = item.Id, Count = count });
            else stack.Count += count;
            return true;
        }

        public bool Equip(GearItem item)
        {
            if (!Owns(item) || Level < item.UnlockLevel) return false;
            switch (item)
            {
                case Rod rod:
                    RodId = rod.Id;
                    // 台钓饵和路亚饵不能混用。
                    if (Bait.Method != rod.Method) BaitId = DefaultBait(rod.Method).Id;
                    return true;
                case Line line:
                    LineId = line.Id;
                    return true;
                case Reel reel:
                    ReelId = reel.Id;
                    return true;
                case Bait bait when bait.Method == Rod.Method:
                    BaitId = bait.Id;
                    return true;
                default:
                    return false;
            }
        }

        static Bait DefaultBait(FishingMethod method)
        {
            foreach (var bait in GearDatabase.Baits)
                if (bait.Method == method && bait.Price == 0) return bait;
            throw new InvalidOperationException("缺少免费鱼饵：" + method);
        }
    }
}
