using System;
using System.Text;
using Fishing.Core;
using UnityEditor;
using UnityEngine;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 核心玩法的规则检查和平衡模拟。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Fishing.EditorTools.CoreSimulation.RunBatch
    /// </summary>
    public static class CoreSimulation
    {
        const float Dt = 1f / 60f;
        const float FightTimeout = 240f;
        const int FightsPerSetup = 1000;

        struct Setup
        {
            public string Label, Rod, Line, Reel, Bait;
            public int Level;
            /// <summary>故意让鱼线配不上鱼竿。</summary>
            public bool Mismatched;
        }

        static readonly Setup[] Setups =
        {
            new Setup { Label = "1级 台钓 普通饵", Level = 1, Rod = "rod_float", Line = "line_white", Reel = "reel_basic", Bait = "dough_white" },
            new Setup { Label = "8级 台钓 强化饵", Level = 8, Rod = "rod_float", Line = "line_green", Reel = "reel_basic", Bait = "dough_blue" },
            new Setup { Label = "10级 玻璃钢路亚", Level = 10, Rod = "rod_glass", Line = "line_green", Reel = "reel_spin", Bait = "lure_spoon" },
            new Setup { Label = "20级 金属路亚", Level = 20, Rod = "rod_metal", Line = "line_blue", Reel = "reel_fast", Bait = "lure_soft" },
            new Setup { Label = "36级 高碳路亚", Level = 36, Rod = "rod_carbon", Line = "line_gold", Reel = "reel_brake", Bait = "lure_hunt" },
            new Setup { Label = "36级 高级竿配低级线", Level = 36, Mismatched = true, Rod = "rod_carbon", Line = "line_white", Reel = "reel_basic", Bait = "lure_hunt" },
        };

        [MenuItem("Fishing/运行核心模拟")]
        public static void RunFromMenu() => Run();

        public static void RunBatch()
        {
            try
            {
                EditorApplication.Exit(Run() ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static bool Run()
        {
            var report = new StringBuilder("[CoreSimulation]\n");
            int failures = 0;

            void Check(bool ok, string label)
            {
                if (!ok) failures++;
                report.AppendLine((ok ? "PASS " : "FAIL ") + label);
            }

            CheckBites(Check);
            CheckRolls(Check);
            CheckProfile(Check);

            report.AppendLine("-- 搏鱼模拟：上岸 / 断线 / 脱钩 / 超时，平均秒数");
            foreach (var setup in Setups)
            {
                report.AppendLine(setup.Label);
                report.AppendLine("  熟练 " + SimulateFights(setup, SkilledInput, 0.25f, Check, out float skilled));
                report.AppendLine("  普通 " + SimulateFights(setup, CasualInput, 0.4f, Check, out float casual));
                report.AppendLine("  死拉 " + SimulateFights(setup, HoldInput, 0.25f, Check, out float hold));
                if (setup.Mismatched)
                {
                    Check(hold < 0.2f, setup.Label + "：死拉几乎必断");
                    continue;
                }
                Check(skilled >= 0.9f, setup.Label + "：熟练玩家能稳定上鱼");
                Check(casual >= 0.8f, setup.Label + "：普通玩家不会太受挫");
                // 新手阶段的小鱼允许死拉，之后必须会放线。
                if (setup.Level >= 8) Check(hold <= 0.75f, setup.Label + "：死拉不能稳赢");
            }

            report.AppendLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL " + failures);
            if (failures == 0) Debug.Log(report.ToString());
            else Debug.LogError(report.ToString());
            return failures == 0;
        }

        static void CheckBites(Action<bool, string> check)
        {
            var rng = new System.Random(1);
            var fish = new FishInstance { Species = FishDatabase.Find("carp"), Rarity = Rarity.Blue, WeightKg = 3f, LengthCm = 50f };
            var dough = GearDatabase.Find(GearDatabase.Baits, "dough_white");
            var spoon = GearDatabase.Find(GearDatabase.Baits, "lure_spoon");

            var early = new BiteModel(rng, fish, dough);
            check(early.Strike() == StrikeResult.Nothing, "没有鱼时提竿无效果");
            StepUntil(early, BitePhase.Nibbling, _ => 0f);
            check(early.Strike() == StrikeResult.TooEarly && early.Phase == BitePhase.Missed, "试探时提竿会惊跑鱼");

            var onTime = new BiteModel(rng, fish, dough);
            check(StepUntil(onTime, BitePhase.Biting, _ => 0f) && onTime.Strike() == StrikeResult.Hooked, "沉漂时提竿中鱼");

            var late = new BiteModel(rng, fish, dough);
            check(StepUntil(late, BitePhase.Missed, _ => 0f), "错过时机会脱钩");

            var idle = new BiteModel(rng, fish, spoon);
            check(!StepUntil(idle, BitePhase.Biting, _ => 0f), "路亚不收线不会咬钩");

            var rhythm = new BiteModel(rng, fish, spoon);
            check(StepUntil(rhythm, BitePhase.Biting, t => t % 2f < 1f ? 1f : 0.1f), "路亚有节奏收线会咬钩");
        }

        static bool StepUntil(BiteModel bite, BitePhase target, Func<float, float> reel)
        {
            for (float t = 0f; t < 60f; t += Dt)
            {
                if (bite.Phase == target) return true;
                bite.Step(Dt, reel(t));
            }
            return bite.Phase == target;
        }

        static void CheckRolls(Action<bool, string> check)
        {
            var rng = new System.Random(2);
            bool valid = true;
            foreach (var setup in Setups)
            {
                var rod = GearDatabase.Find(GearDatabase.Rods, setup.Rod);
                var bait = GearDatabase.Find(GearDatabase.Baits, setup.Bait);
                for (int i = 0; i < 5000; i++)
                {
                    var fish = FishDatabase.Roll(rng, rod, bait, setup.Level, i % 2 == 0);
                    valid &= fish != null
                        && fish.Species.Method == rod.Method
                        && fish.Species.MinLevel <= setup.Level
                        && fish.WeightKg >= fish.Species.MinKg
                        && fish.WeightKg <= Math.Min(fish.Species.MaxKg, rod.MaxFishKg) + 0.001f
                        && fish.Rarity >= fish.Species.MinRarity && fish.Rarity <= fish.Species.MaxRarity
                        && fish.LengthCm > 0f && fish.Price > 0;
                }
            }
            check(valid, "抽到的鱼都符合鱼竿、等级、重量和品质限制");
        }

        static void CheckProfile(Action<bool, string> check)
        {
            var profile = new PlayerProfile();
            check(!profile.Buy(GearDatabase.Find(GearDatabase.Rods, "rod_glass")), "等级不足不能购买鱼竿");

            for (int i = 0; i < 10; i++) profile.ConsumeBait();
            check(profile.BaitCount(GearDatabase.Find(GearDatabase.Baits, "dough_blue")) == 10, "免费饵不消耗付费饵库存");

            var tilapia = FishDatabase.Find("tilapia");
            for (int i = 0; i < 500; i++)
                profile.Register(new FishInstance { Species = tilapia, Rarity = Rarity.Blue, WeightKg = 2f, LengthCm = 40f });
            check(profile.Level == 20, "未完成 20 级考核时停在 20 级，实际 " + profile.Level);

            check(profile.Coins == 200 && profile.Basket.Count == 500, "钓到的鱼先进鱼篓，不自动卖出");

            string json = JsonUtility.ToJson(profile);
            var loaded = JsonUtility.FromJson<PlayerProfile>(json);
            check(loaded.Level == profile.Level && loaded.Coins == profile.Coins
                && loaded.OwnedGear.Count == profile.OwnedGear.Count
                && loaded.Baits.Count == profile.Baits.Count
                && loaded.Basket.Count == profile.Basket.Count && loaded.BasketValue == profile.BasketValue
                && loaded.Entry("tilapia")?.Count == 500, "存档读回后进度一致");

            int value = profile.BasketValue, one = profile.Basket[0].Price;
            check(profile.Sell(0) == one && profile.Coins == 200 + one && profile.Basket.Count == 499, "可以单独卖出一条鱼");
            check(profile.Sell(499) == 0 && profile.Basket.Count == 499, "卖出不存在的鱼没有效果");
            check(profile.SellAll() == value - one && profile.Coins == 200 + value && profile.Basket.Count == 0, "全部卖出后金额正确");
            check(profile.Entry("tilapia")?.Count == 500 && profile.TotalCaught == 500, "卖鱼不影响图鉴和考核");

            var old = JsonUtility.FromJson<PlayerProfile>("{\"Level\":3,\"Coins\":50}");
            check(old.Basket != null && old.Basket.Count == 0 && old.Level == 3, "没有鱼篓的旧存档可以读取");
        }

        static string SimulateFights(Setup setup, Func<FightModel, FightInput> player, float reaction,
            Action<bool, string> check, out float landedRate)
        {
            var rng = new System.Random(3);
            var rod = GearDatabase.Find(GearDatabase.Rods, setup.Rod);
            var line = GearDatabase.Find(GearDatabase.Lines, setup.Line);
            var reel = GearDatabase.Find(GearDatabase.Reels, setup.Reel);
            var bait = GearDatabase.Find(GearDatabase.Baits, setup.Bait);

            int landed = 0, snapped = 0, lost = 0, timeout = 0;
            float seconds = 0f;
            bool finite = true;

            for (int i = 0; i < FightsPerSetup; i++)
            {
                var fish = FishDatabase.Roll(rng, rod, bait, setup.Level, false);
                var fight = new FightModel(rng, fish, rod, line, reel, rod.CastDistance * 0.7f);
                float t = 0f, nextDecision = 0f;
                var input = new FightInput();
                while (fight.Outcome == FightOutcome.Ongoing && t < FightTimeout)
                {
                    // 每隔一段反应时间才重新判断一次，期间保持原来的操作。
                    if (t >= nextDecision)
                    {
                        input = player(fight);
                        nextDecision = t + reaction;
                    }
                    fight.Step(Dt, input);
                    t += Dt;
                }
                finite &= !float.IsNaN(fight.Tension) && !float.IsInfinity(fight.Tension)
                    && fight.Stamina >= 0f && fight.Stamina <= 1f;
                seconds += t;
                switch (fight.Outcome)
                {
                    case FightOutcome.Landed: landed++; break;
                    case FightOutcome.LineSnapped: snapped++; break;
                    case FightOutcome.HookLost: lost++; break;
                    default: timeout++; break;
                }
            }

            if (!finite) check(false, setup.Label + " 出现无效数值");
            landedRate = landed / (float)FightsPerSetup;
            const float percent = 100f / FightsPerSetup;
            return $"{landed * percent:F1}% / {snapped * percent:F1}% / {lost * percent:F1}% / {timeout * percent:F1}%，{seconds / FightsPerSetup:F1} 秒";
        }

        /// <summary>模拟会看张力、会反向控竿的玩家。</summary>
        static FightInput SkilledInput(FightModel fight)
        {
            bool danger = fight.Tension >= 0.9f || (fight.Phase == FightPhase.Jump && fight.Zone == TensionZone.Red);
            return new FightInput
            {
                Reel = fight.Tension < 0.72f ? 1f : 0f,
                GiveLine = danger,
                RodSide = -Math.Sign(fight.FishSide),
            };
        }

        /// <summary>只在张力变红时放线，不控竿。</summary>
        static FightInput CasualInput(FightModel fight)
        {
            bool red = fight.Zone == TensionZone.Red;
            return new FightInput { Reel = red ? 0f : 1f, GiveLine = red };
        }

        /// <summary>从头到尾按住收线。</summary>
        static FightInput HoldInput(FightModel fight) => new FightInput { Reel = 1f };
    }
}
