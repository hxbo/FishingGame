using System.Collections.Generic;

namespace Fishing.Core
{
    public abstract class GearItem
    {
        public string Id;
        public string Name;
        public int UnlockLevel;
        public int Price;
    }

    public sealed class Rod : GearItem
    {
        public FishingMethod Method;
        /// <summary>能钓起的最大重量。</summary>
        public float MaxFishKg;
        /// <summary>满蓄力抛投距离（米）。</summary>
        public float CastDistance;
        /// <summary>控鱼能力，越高越容易消耗鱼的体力。</summary>
        public float Control;
        /// <summary>竿身柔韧度，供弯曲表现使用。</summary>
        public float Flex;
    }

    public sealed class Line : GearItem
    {
        /// <summary>断线拉力（公斤力）。</summary>
        public float StrengthKg;
    }

    public sealed class Reel : GearItem
    {
        /// <summary>空载收线速度（米/秒）。</summary>
        public float Speed;
        /// <summary>刹车能力 0–1，越高越能缓冲张力峰值。</summary>
        public float Drag;
    }

    public sealed class Bait : GearItem
    {
        public FishingMethod Method;
        public Rarity Tier;
        /// <summary>咬钩速度倍率。</summary>
        public float Attraction;
    }

    public static class GearDatabase
    {
        public static readonly IReadOnlyList<Rod> Rods = new List<Rod>
        {
            new Rod { Id = "rod_float", Name = "入门台钓竿", UnlockLevel = 1, Price = 0, Method = FishingMethod.Float, MaxFishKg = 8f, CastDistance = 16f, Control = 1f, Flex = 1f },
            new Rod { Id = "rod_glass", Name = "玻璃钢路亚竿", UnlockLevel = 10, Price = 1500, Method = FishingMethod.Lure, MaxFishKg = 12f, CastDistance = 30f, Control = 1.05f, Flex = 0.9f },
            new Rod { Id = "rod_metal", Name = "金属路亚竿", UnlockLevel = 20, Price = 6000, Method = FishingMethod.Lure, MaxFishKg = 25f, CastDistance = 38f, Control = 1.25f, Flex = 0.65f },
            new Rod { Id = "rod_carbon", Name = "高碳路亚竿", UnlockLevel = 31, Price = 18000, Method = FishingMethod.Lure, MaxFishKg = 60f, CastDistance = 48f, Control = 1.5f, Flex = 0.75f },
        };

        public static readonly IReadOnlyList<Line> Lines = new List<Line>
        {
            new Line { Id = "line_white", Name = "尼龙线", UnlockLevel = 1, Price = 0, StrengthKg = 5f },
            new Line { Id = "line_green", Name = "绿色加强线", UnlockLevel = 8, Price = 900, StrengthKg = 9f },
            new Line { Id = "line_blue", Name = "蓝色碳素线", UnlockLevel = 16, Price = 2800, StrengthKg = 14f },
            new Line { Id = "line_purple", Name = "紫色编织线", UnlockLevel = 25, Price = 7000, StrengthKg = 22f },
            new Line { Id = "line_gold", Name = "金色大力马线", UnlockLevel = 33, Price = 16000, StrengthKg = 28f },
        };

        public static readonly IReadOnlyList<Reel> Reels = new List<Reel>
        {
            new Reel { Id = "reel_basic", Name = "基础渔轮", UnlockLevel = 1, Price = 0, Speed = 2.4f, Drag = 0.2f },
            new Reel { Id = "reel_spin", Name = "纺车轮", UnlockLevel = 10, Price = 1200, Speed = 3.1f, Drag = 0.35f },
            new Reel { Id = "reel_fast", Name = "高速纺车轮", UnlockLevel = 20, Price = 5000, Speed = 4.2f, Drag = 0.45f },
            new Reel { Id = "reel_brake", Name = "磐石纺车轮", UnlockLevel = 31, Price = 15000, Speed = 3.9f, Drag = 0.7f },
        };

        public static readonly IReadOnlyList<Bait> Baits = new List<Bait>
        {
            new Bait { Id = "dough_white", Name = "普通面饵", UnlockLevel = 1, Price = 0, Method = FishingMethod.Float, Tier = Rarity.White, Attraction = 1f },
            new Bait { Id = "dough_blue", Name = "蒜香面饵", UnlockLevel = 5, Price = 25, Method = FishingMethod.Float, Tier = Rarity.Blue, Attraction = 1.2f },
            new Bait { Id = "dough_purple", Name = "桂花酒糟饵", UnlockLevel = 18, Price = 90, Method = FishingMethod.Float, Tier = Rarity.Purple, Attraction = 1.35f },
            new Bait { Id = "lure_spoon", Name = "亮片", UnlockLevel = 10, Price = 0, Method = FishingMethod.Lure, Tier = Rarity.Green, Attraction = 1f },
            new Bait { Id = "lure_soft", Name = "柳叶软虫", UnlockLevel = 20, Price = 80, Method = FishingMethod.Lure, Tier = Rarity.Blue, Attraction = 1.2f },
            new Bait { Id = "lure_deep", Name = "沉溪铅头饵", UnlockLevel = 28, Price = 180, Method = FishingMethod.Lure, Tier = Rarity.Purple, Attraction = 1.25f },
            new Bait { Id = "lure_hunt", Name = "逐浪米诺", UnlockLevel = 36, Price = 420, Method = FishingMethod.Lure, Tier = Rarity.Gold, Attraction = 1.4f },
        };

        public static T Find<T>(IReadOnlyList<T> items, string id) where T : GearItem
        {
            foreach (var item in items)
                if (item.Id == id) return item;
            return null;
        }
    }
}
