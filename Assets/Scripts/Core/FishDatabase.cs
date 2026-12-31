using System;
using System.Collections.Generic;

namespace Fishing.Core
{
    /// <summary>白、绿、蓝、紫、金、红六档品质。</summary>
    public enum Rarity { White, Green, Blue, Purple, Gold, Red }

    public enum FishingMethod { Float, Lure }

    public sealed class FishSpecies
    {
        public string Id;
        public string Name;
        public FishingMethod Method;
        public int MinLevel;
        public float MinKg, MaxKg;
        public float MinCm, MaxCm;
        public Rarity MinRarity, MaxRarity;
        /// <summary>出现权重，越大越常见。</summary>
        public float Commonness;
        public int PricePerKg;
        /// <summary>同等体重下的拉力系数。</summary>
        public float Power;
        /// <summary>基础体力，单位约为秒。</summary>
        public float Stamina;
        /// <summary>0 温和，1 凶猛；影响冲刺频率和变向速度。</summary>
        public float Aggression;
        /// <summary>每次冲刺结束后跃出水面的概率。</summary>
        public float JumpChance;
        /// <summary>夜间出现权重倍率。</summary>
        public float NightFactor = 1f;
        /// <summary>所属钓场："lake"（秋韵湖畔）或 "cave"（幽谷岩洞）。</summary>
        public string Habitat = "lake";
    }

    /// <summary>一条具体的鱼。</summary>
    public sealed class FishInstance
    {
        public FishSpecies Species;
        public Rarity Rarity;
        public float WeightKg;
        public float LengthCm;

        /// <summary>满体力时的基础拉力（公斤力）。</summary>
        public float PullKg => Species.Power * (float)Math.Pow(WeightKg, 0.75);

        public int Price
        {
            get
            {
                float rarityFactor = 1f + 0.6f * (int)Rarity;
                return Math.Max(1, (int)Math.Round(Species.PricePerKg * WeightKg * rarityFactor));
            }
        }

        public int Experience => (int)Math.Round(12 + 10 * (int)Rarity + 6 * Math.Sqrt(WeightKg));
    }

    public static class FishDatabase
    {
        public static readonly IReadOnlyList<FishSpecies> All = new List<FishSpecies>
        {
            // 台钓（秋韵湖畔）
            Make("tilapia", "罗非鱼", FishingMethod.Float, 1, 0.3f, 2.5f, 15, 45, Rarity.White, Rarity.Blue, 10f, 40, 0.9f, 7, 0.25f, 0.05f, 0.8f),
            Make("crucian", "鲫鱼", FishingMethod.Float, 1, 0.1f, 1.5f, 10, 38, Rarity.White, Rarity.Green, 12f, 45, 0.7f, 5, 0.15f, 0f, 1f),
            Make("grasscarp", "草鱼", FishingMethod.Float, 2, 1.0f, 12f, 36, 105, Rarity.White, Rarity.Blue, 8f, 44, 1.15f, 14, 0.4f, 0.08f, 1f),
            Make("carp", "鲤鱼", FishingMethod.Float, 3, 0.8f, 8f, 28, 85, Rarity.White, Rarity.Purple, 7f, 38, 1.1f, 12, 0.35f, 0.05f, 1f),
            Make("bream", "武昌鱼", FishingMethod.Float, 4, 0.3f, 3.2f, 18, 52, Rarity.White, Rarity.Purple, 7.5f, 58, 0.95f, 9, 0.3f, 0.05f, 1.1f),
            Make("bighead", "鳙鱼", FishingMethod.Float, 6, 1.5f, 8f, 40, 88, Rarity.Green, Rarity.Blue, 5f, 42, 0.9f, 13, 0.3f, 0.05f, 1f),
            Make("koi", "锦鲤", FishingMethod.Float, 10, 0.6f, 7.5f, 25, 78, Rarity.Blue, Rarity.Gold, 2.4f, 260, 1.15f, 13, 0.45f, 0.12f, 1.1f),
            Make("blackcarp", "青鱼", FishingMethod.Float, 12, 2f, 8f, 45, 90, Rarity.Green, Rarity.Purple, 3.5f, 55, 1.25f, 16, 0.5f, 0f, 1f),
            Make("rubyfish", "红宝石鱼", FishingMethod.Float, 18, 0.1f, 0.9f, 8, 26, Rarity.Purple, Rarity.Gold, 1.2f, 900, 1.3f, 8, 0.7f, 0.1f, 1.2f),
            Make("elephantnose", "象鼻鱼", FishingMethod.Float, 24, 0.2f, 1.4f, 14, 38, Rarity.Purple, Rarity.Gold, 0.9f, 850, 1.3f, 9, 0.6f, 0f, 2.5f),

            // 路亚（秋韵湖畔）
            Make("mullet", "鲻鱼", FishingMethod.Lure, 10, 0.4f, 5f, 24, 75, Rarity.Green, Rarity.Purple, 9f, 60, 1.1f, 9, 0.55f, 0.5f, 0.8f),
            Make("zander", "梭鲈", FishingMethod.Lure, 10, 0.6f, 9f, 32, 100, Rarity.Green, Rarity.Purple, 8f, 72, 1.1f, 11, 0.5f, 0.1f, 1.8f),
            Make("stripedbass", "条纹鲈", FishingMethod.Lure, 12, 1f, 14f, 36, 115, Rarity.Green, Rarity.Purple, 6f, 70, 1.3f, 13, 0.7f, 0.3f, 1f),
            Make("mandarinfish", "鳜鱼", FishingMethod.Lure, 14, 0.5f, 6.5f, 24, 68, Rarity.Green, Rarity.Purple, 5.5f, 118, 1.25f, 12, 0.62f, 0.18f, 1.5f),
            Make("rainbowtrout", "虹鳟", FishingMethod.Lure, 16, 0.6f, 9.0f, 28, 86, Rarity.Blue, Rarity.Gold, 4.8f, 125, 1.28f, 14, 0.75f, 0.60f, 0.9f),
            Make("culter", "翘嘴鱼", FishingMethod.Lure, 20, 0.8f, 10f, 38, 110, Rarity.Blue, Rarity.Purple, 6f, 95, 1.2f, 11, 0.8f, 0.55f, 1f),
            Make("bichir", "恩氏多鳍鱼", FishingMethod.Lure, 20, 0.5f, 5f, 28, 75, Rarity.Blue, Rarity.Purple, 4f, 170, 1.3f, 12, 0.45f, 0f, 2f),
            Make("sturgeon", "中华鲟", FishingMethod.Lure, 28, 6f, 48f, 85, 185, Rarity.Gold, Rarity.Red, 1.3f, 165, 1.35f, 25, 0.78f, 0.25f, 1.5f),
            Make("clarias", "北非胡子鲶", FishingMethod.Lure, 30, 3f, 40f, 60, 165, Rarity.Blue, Rarity.Gold, 3f, 80, 1.15f, 20, 0.55f, 0.05f, 2f),
            Make("grouper", "苔纹石斑鱼", FishingMethod.Lure, 31, 4f, 45f, 55, 150, Rarity.Purple, Rarity.Red, 1.6f, 140, 1.3f, 21, 0.6f, 0f, 1.4f),
            Make("shark", "幼鲨", FishingMethod.Lure, 35, 10f, 55f, 95, 190, Rarity.Gold, Rarity.Red, 0.8f, 170, 1.35f, 26, 0.95f, 0.35f, 1.3f),

            // ---- 幽谷岩洞专属鱼种 ----
            Make("blindfish", "洞穴盲鱼", FishingMethod.Float, 1, 0.12f, 1.2f, 11, 34, Rarity.White, Rarity.Blue, 11f, 65, 0.8f, 6, 0.25f, 0.05f, 1.1f, "cave"),
            Make("ghostfish", "琉璃冰鱼", FishingMethod.Float, 3, 0.08f, 0.9f, 10, 30, Rarity.White, Rarity.Purple, 8.5f, 135, 0.85f, 7, 0.35f, 0.15f, 1.4f, "cave"),
            Make("caveloach", "幽谷金线鲃", FishingMethod.Float, 6, 0.35f, 3.4f, 18, 54, Rarity.Green, Rarity.Purple, 7f, 145, 1.05f, 11, 0.45f, 0.1f, 1.3f, "cave"),
            Make("ambercarp", "琥珀洞鲤", FishingMethod.Float, 10, 0.8f, 9.5f, 28, 90, Rarity.Green, Rarity.Gold, 5.0f, 165, 1.18f, 15, 0.48f, 0.1f, 1.2f, "cave"),
            Make("crystalcat", "晶鳞岩鲶", FishingMethod.Float, 14, 1.2f, 12f, 38, 108, Rarity.Blue, Rarity.Gold, 3.6f, 195, 1.25f, 17, 0.6f, 0.05f, 1.8f, "cave"),
            Make("glowtrout", "萤光洞鳟", FishingMethod.Lure, 10, 0.8f, 8.5f, 32, 92, Rarity.Green, Rarity.Purple, 8.5f, 130, 1.2f, 13, 0.68f, 0.45f, 1.3f, "cave"),
            Make("jadeperch", "翡翠石鲈", FishingMethod.Lure, 14, 0.9f, 11f, 30, 96, Rarity.Blue, Rarity.Gold, 5.4f, 160, 1.28f, 16, 0.72f, 0.25f, 1.4f, "cave"),
            Make("abyssaleel", "暗河龙鳗", FishingMethod.Lure, 20, 3.0f, 38f, 70, 178, Rarity.Purple, Rarity.Red, 2.2f, 220, 1.35f, 24, 0.82f, 0.15f, 1.8f, "cave"),
            Make("phantomsalmon", "幽冥星鲑", FishingMethod.Lure, 26, 3.5f, 34f, 62, 162, Rarity.Purple, Rarity.Red, 1.6f, 245, 1.38f, 25, 0.88f, 0.42f, 2.0f, "cave"),
        };

        public static FishSpecies Find(string id)
        {
            foreach (var species in All)
                if (species.Id == id) return species;
            return null;
        }

        /// <summary>按鱼竿、鱼饵、等级、昼夜和所在钓场抽取一条鱼；没有合适鱼种时返回 null。</summary>
        public static FishInstance Roll(Random rng, Rod rod, Bait bait, int level, bool night, string habitat = "lake")
        {
            var pool = new List<FishSpecies>();
            var weights = new List<float>();
            float total = 0f;
            foreach (var s in All)
            {
                if (s.Habitat != habitat) continue;
                if (s.Method != rod.Method || s.MinLevel > level || s.MinKg > rod.MaxFishKg) continue;
                // 高级饵让高品质鱼种更常出现。
                float w = s.Commonness * (1f + 0.45f * (int)s.MinRarity * (int)bait.Tier);
                if (night) w *= s.NightFactor;
                pool.Add(s);
                weights.Add(w);
                total += w;
            }
            if (pool.Count == 0) return null;

            float pick = (float)rng.NextDouble() * total;
            int index = 0;
            while (index < pool.Count - 1 && pick > weights[index])
            {
                pick -= weights[index];
                index++;
            }
            return Create(rng, pool[index], rod, bait);
        }

        static FishInstance Create(Random rng, FishSpecies s, Rod rod, Bait bait)
        {
            int min = (int)s.MinRarity, max = (int)s.MaxRarity;
            int rarity = min;
            float upgrade = 0.14f + 0.09f * (int)bait.Tier;
            while (rarity < max && rng.NextDouble() < upgrade) rarity++;

            // 品质越高个体越大，同时保留随机性。
            float quality = max == min ? 0.5f : (rarity - min) / (float)(max - min);
            float roll = (float)Math.Pow(rng.NextDouble(), 1.8);
            float size = Clamp01(quality * 0.55f + roll * 0.45f);

            float maxKg = Math.Min(s.MaxKg, rod.MaxFishKg);
            float kg = s.MinKg + (maxKg - s.MinKg) * size;

            // 体长与体重的立方根成正比，再加一点胖瘦差异。
            float t = (Cbrt(kg) - Cbrt(s.MinKg)) / (Cbrt(s.MaxKg) - Cbrt(s.MinKg));
            float cm = (s.MinCm + (s.MaxCm - s.MinCm) * Clamp01(t)) * (0.96f + 0.08f * (float)rng.NextDouble());

            return new FishInstance { Species = s, Rarity = (Rarity)rarity, WeightKg = kg, LengthCm = cm };
        }

        static float Cbrt(float v) => (float)Math.Pow(v, 1.0 / 3.0);
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        static FishSpecies Make(string id, string name, FishingMethod method, int level,
            float minKg, float maxKg, float minCm, float maxCm, Rarity minRarity, Rarity maxRarity,
            float commonness, int price, float power, float stamina, float aggression, float jump, float night, string habitat = "lake")
        {
            return new FishSpecies
            {
                Id = id, Name = name, Method = method, MinLevel = level,
                MinKg = minKg, MaxKg = maxKg, MinCm = minCm, MaxCm = maxCm,
                MinRarity = minRarity, MaxRarity = maxRarity, Commonness = commonness,
                PricePerKg = price, Power = power, Stamina = stamina,
                Aggression = aggression, JumpChance = jump, NightFactor = night, Habitat = habitat,
            };
        }
    }
}
