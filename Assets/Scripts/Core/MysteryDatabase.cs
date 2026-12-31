using System;

namespace Fishing.Core
{
    public enum MysteryKind { Boot, Bottle, Chest, Ore }

    /// <summary>水底奇遇盲盒：没有鱼类剧烈拉力，匀速拉出水面即可收获惊喜或彩蛋。</summary>
    public sealed class MysteryCatch
    {
        public MysteryKind Kind;
        public string Id;
        public string Name;
        public Rarity Rarity;
        public string Subtitle;
        public string Story;
        public int Coins;
        public string BonusBaitId;
        public int BonusBaitCount;
        public OreInstance Ore;
    }

    public static class MysteryDatabase
    {
        static readonly string[] BottleStories =
        {
            "泛黄纸条：“老钓客留——幽谷岩洞的暗河深处，午夜最容易遇上通体发亮的龙鳗。”",
            "卷起的便笺：“把凿到的水晶挂在鱼竿上，总觉得今天运气好了不少。”",
            "褪色墨迹：“如果你捞到了这个瓶子，说明这片水域今天心情不错。赠你几枚鳞币讨个彩头！”",
            "折成小船的信纸：“湖畔木屋的床铺很暖和，夜深了别硬熬，睡一觉起来岩洞里又会长出新矿。”",
            "手绘地图残页：“天窗照进溶洞的那一刻，水面下的荧光洞鳟会比平时更活跃。”",
            "潦草字迹：“上周在这儿甩掉一只皮靴，谁要是钓上来了麻烦帮我扔回岸上……”",
        };

        /// <summary>按当前钓场和鱼竿挂坠幸运值判定是否触发水底奇遇；未触发返回 null。</summary>
        public static MysteryCatch TryRoll(Random rng, FishingMethod method, string habitat, float luckBonus)
        {
            float baseChance = habitat == "cave" ? 0.23f : 0.17f;
            if (rng.NextDouble() > baseChance + luckBonus * 0.5f) return null;

            double r = rng.NextDouble();
            // 岩洞更容易捞到原矿和宝箱，湖畔更容易捞到漂流瓶和搞笑旧皮靴。
            double oreCut = habitat == "cave" ? 0.54 : 0.34;
            double chestCut = oreCut + (habitat == "cave" ? 0.22 : 0.18);
            double bottleCut = chestCut + (habitat == "cave" ? 0.14 : 0.28);

            if (r < oreCut)
            {
                OreInstance ore = OreDatabase.Roll(rng, false, luckBonus);
                OreSpecies sp = ore.Species;
                string tag = $"{ore.FormName} · {ore.DisplayGrade}级";
                return new MysteryCatch
                {
                    Kind = MysteryKind.Ore,
                    Id = ore.SpeciesId,
                    Name = sp != null ? sp.Name : "神秘原矿",
                    Rarity = (Rarity)ore.Rarity,
                    Subtitle = $"{ore.Carats:F1} 克拉 · {tag}",
                    Story = sp != null ? sp.Description : "沉在水底的天然原矿，可 360° 检视或挂在鱼竿上。",
                    Ore = ore,
                };
            }

            if (r < chestCut)
            {
                bool rare = rng.NextDouble() < 0.28 + luckBonus;
                int coins = rare ? rng.Next(260, 480) : rng.Next(120, 240);
                string baitId = PickBonusBait(rng, method, rare);
                int baitCount = rng.Next(3, 7);
                GearItem bait = GearDatabase.Find(GearDatabase.Baits, baitId);
                return new MysteryCatch
                {
                    Kind = MysteryKind.Chest,
                    Id = "mystery_chest",
                    Name = rare ? "沉底秘银宝箱" : "沉底木铁宝箱",
                    Rarity = rare ? Rarity.Gold : Rarity.Purple,
                    Subtitle = "水底奇遇 · 盲盒宝藏",
                    Story = bait != null
                        ? $"撬开锈迹斑斑的铜锁，里面躺着 {coins} 鳞币与 {baitCount} 份「{bait.Name}」！"
                        : $"撬开锈迹斑斑的铜锁，里面装满了闪亮的鳞币！",
                    Coins = coins,
                    BonusBaitId = baitId,
                    BonusBaitCount = baitCount,
                };
            }

            if (r < bottleCut)
            {
                int coins = rng.Next(35, 115);
                string story = BottleStories[rng.Next(BottleStories.Length)];
                return new MysteryCatch
                {
                    Kind = MysteryKind.Bottle,
                    Id = "mystery_bottle",
                    Name = "发光漂流瓶",
                    Rarity = coins > 85 ? Rarity.Blue : Rarity.Green,
                    Subtitle = "水底奇遇 · 神秘漂流信",
                    Story = story,
                    Coins = coins,
                };
            }

            return new MysteryCatch
            {
                Kind = MysteryKind.Boot,
                Id = "mystery_boot",
                Name = "泡发的旧皮靴",
                Rarity = Rarity.White,
                Subtitle = "水底奇遇 · 搞笑彩蛋",
                Story = "一只泡得发胀的旧皮靴，鞋底还卡着半片水草……倒出里面的泥沙，居然滚出一枚鳞币！",
                Coins = 1,
            };
        }

        static string PickBonusBait(Random rng, FishingMethod method, bool rare)
        {
            if (method == FishingMethod.Float)
                return rare ? "dough_purple" : "dough_blue";
            return rare ? (rng.NextDouble() < 0.5 ? "lure_hunt" : "lure_deep") : "lure_soft";
        }
    }
}
