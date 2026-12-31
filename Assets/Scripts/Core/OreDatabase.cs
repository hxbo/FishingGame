using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishing.Core
{
    public enum OreShapeStyle { Cluster, Prism, Cubic, Octahedron, Tabular, Geode }

    /// <summary>真实地质矿物生长形态（每种矿石仅按自身真实晶体习性生成，无虚构变异形态）。</summary>
    public enum OreNaturalForm
    {
        Cluster = 0,     // 自然晶簇
        Prism = 1,       // 单柱原晶
        Cubic = 2,       // 立方原晶
        Octahedron = 3,  // 八面原晶
        Tabular = 4,     // 层裂片晶
        Geode = 5,       // 晶洞原石
    }

    /// <summary>矿石品种定义：品质档位与鱼类完全一致（白、绿、蓝、紫、金、红）。</summary>
    public sealed class OreSpecies
    {
        public string Id;
        public string Name;
        public string Description;
        public Rarity MinRarity, MaxRarity;
        public float MinCarat, MaxCarat;
        public int PricePerCarat;
        public Color PrimaryColor;
        public Color AccentColor;
        public float EmissionStrength;
        public OreShapeStyle Shape;
        /// <summary>该矿种在自然界真实存在的晶形集合。</summary>
        public OreNaturalForm[] AllowedForms;
        public float CaveWeight;
        public float FishWeight;
    }

    /// <summary>玩家拥有的一颗具体矿石实例，支持序列化存档、真实天然晶形、评级、360° 检视和鱼竿挂坠。</summary>
    [Serializable]
    public sealed class OreInstance
    {
        public string Uid;
        public string SpeciesId;
        public int Rarity;
        public float Carats;
        public int Price;
        public string Source;
        public int Seed;

        /// <summary>矿石评级：S / A / B / C（红色品质默认 S，其余品质随机，精湛采矿手法可晋升评级）。</summary>
        public string Grade;
        /// <summary>天然形态编号（对应 OreNaturalForm 0~5）。</summary>
        public int NaturalForm;

        public OreSpecies Species => OreDatabase.Find(SpeciesId);

        /// <summary>兼容旧存档：红色品质恒为 S，其余缺省时按种子稳定映射到 C/B/A/S。</summary>
        public string DisplayGrade
        {
            get
            {
                if (Rarity >= (int)Core.Rarity.Red) return "S";
                if (!string.IsNullOrEmpty(Grade)) return Grade;
                int h = Math.Abs(Seed) % 100;
                return h < 12 ? "S" : h < 38 ? "A" : h < 72 ? "B" : "C";
            }
        }

        /// <summary>返回符合该矿种真实晶体习性的形态（自动将旧存档中的旧形态平滑映射至真实形态）。</summary>
        public OreNaturalForm EffectiveForm => OreDatabase.ResolveForm(Species, NaturalForm, Seed);

        public string FormName
        {
            get
            {
                switch (EffectiveForm)
                {
                    case OreNaturalForm.Prism: return "单柱原晶";
                    case OreNaturalForm.Cubic: return "立方原晶";
                    case OreNaturalForm.Octahedron: return "八面原晶";
                    case OreNaturalForm.Tabular: return "层裂片晶";
                    case OreNaturalForm.Geode: return "晶洞原石";
                    default: return "自然晶簇";
                }
            }
        }

        /// <summary>挂在鱼竿上提供的趣味幸运加成（品质 + 评级）。</summary>
        public float LuckBonus
        {
            get
            {
                float bonus = 0.02f * (Mathf.Clamp(Rarity, 0, 5) + 1);
                if (DisplayGrade == "S") bonus += 0.02f;
                else if (DisplayGrade == "A") bonus += 0.01f;
                return bonus;
            }
        }

        public void RecalculatePrice()
        {
            OreSpecies sp = Species;
            int perCarat = sp != null ? sp.PricePerCarat : 10;
            if (Rarity >= (int)Core.Rarity.Red) Grade = "S";
            float rarityFactor = 1f + 0.55f * Mathf.Clamp(Rarity, 0, 5);
            float gradeFactor = OreDatabase.GradePriceFactor(DisplayGrade);
            Price = Math.Max(5, (int)Math.Round(perCarat * Carats * rarityFactor * gradeFactor));
        }
    }

    public static class OreDatabase
    {
        public static readonly IReadOnlyList<OreSpecies> All = new List<OreSpecies>
        {
            new OreSpecies
            {
                Id = "ore_quartz", Name = "白脉石英",
                Description = "溶洞岩缝间最常见的清透晶簇，切面干净剔透。",
                MinRarity = Rarity.White, MaxRarity = Rarity.Blue,
                MinCarat = 4f, MaxCarat = 26f, PricePerCarat = 6,
                PrimaryColor = new Color(0.86f, 0.91f, 0.95f),
                AccentColor = new Color(0.98f, 0.99f, 1.00f),
                EmissionStrength = 0.25f, Shape = OreShapeStyle.Cluster,
                AllowedForms = new[] { OreNaturalForm.Cluster, OreNaturalForm.Prism },
                CaveWeight = 12f, FishWeight = 10f,
            },
            new OreSpecies
            {
                Id = "ore_malachite", Name = "孔雀翠石",
                Description = "层纹如湖水的翠绿晶洞原矿，剖面玉髓环纹温润。",
                MinRarity = Rarity.Green, MaxRarity = Rarity.Purple,
                MinCarat = 5f, MaxCarat = 32f, PricePerCarat = 11,
                PrimaryColor = new Color(0.14f, 0.66f, 0.44f),
                AccentColor = new Color(0.36f, 0.92f, 0.68f),
                EmissionStrength = 0.45f, Shape = OreShapeStyle.Geode,
                AllowedForms = new[] { OreNaturalForm.Geode },
                CaveWeight = 9f, FishWeight = 9f,
            },
            new OreSpecies
            {
                Id = "ore_aquamarine", Name = "海蓝莹石",
                Description = "如凝固暗河水波般的冰蓝六棱柱晶，在光下流转微芒。",
                MinRarity = Rarity.Blue, MaxRarity = Rarity.Gold,
                MinCarat = 3.5f, MaxCarat = 24f, PricePerCarat = 19,
                PrimaryColor = new Color(0.20f, 0.72f, 0.96f),
                AccentColor = new Color(0.65f, 0.95f, 1.00f),
                EmissionStrength = 0.85f, Shape = OreShapeStyle.Prism,
                AllowedForms = new[] { OreNaturalForm.Prism, OreNaturalForm.Cluster },
                CaveWeight = 6.5f, FishWeight = 7.5f,
            },
            new OreSpecies
            {
                Id = "ore_amethyst", Name = "幽谷紫晶",
                Description = "仅在溶洞灵脉深处缓缓生长的紫罗兰晶簇与晶洞，自带幽光。",
                MinRarity = Rarity.Purple, MaxRarity = Rarity.Gold,
                MinCarat = 3f, MaxCarat = 22f, PricePerCarat = 28,
                PrimaryColor = new Color(0.58f, 0.28f, 0.92f),
                AccentColor = new Color(0.86f, 0.66f, 1.00f),
                EmissionStrength = 1.15f, Shape = OreShapeStyle.Cluster,
                AllowedForms = new[] { OreNaturalForm.Cluster, OreNaturalForm.Geode },
                CaveWeight = 4.2f, FishWeight = 3.8f,
            },
            new OreSpecies
            {
                Id = "ore_pyrite", Name = "秘金星矿",
                Description = "天然立方棱角锋利的灿金黄铁矿，嵌生于暗色页岩母岩。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 2.5f, MaxCarat = 18f, PricePerCarat = 46,
                PrimaryColor = new Color(0.95f, 0.72f, 0.18f),
                AccentColor = new Color(1.00f, 0.92f, 0.56f),
                EmissionStrength = 1.35f, Shape = OreShapeStyle.Cubic,
                AllowedForms = new[] { OreNaturalForm.Cubic },
                CaveWeight = 2.0f, FishWeight = 1.8f,
            },
            new OreSpecies
            {
                Id = "ore_bloodamber", Name = "赤髓晶核",
                Description = "极罕见的暗河赤红八面宝晶，晶心宛若封存着一缕地心余烬。",
                MinRarity = Rarity.Purple, MaxRarity = Rarity.Red,
                MinCarat = 2f, MaxCarat = 16f, PricePerCarat = 68,
                PrimaryColor = new Color(0.92f, 0.18f, 0.22f),
                AccentColor = new Color(1.00f, 0.54f, 0.36f),
                EmissionStrength = 1.65f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron },
                CaveWeight = 1.1f, FishWeight = 0.9f,
            },
            // ---- 新增 6 种矿石品类 ----
            new OreSpecies
            {
                Id = "ore_rosequartz", Name = "芙蓉粉晶",
                Description = "温柔淡粉半透六棱晶簇，迎光流转柔和蔷薇微晕。",
                MinRarity = Rarity.White, MaxRarity = Rarity.Blue,
                MinCarat = 4f, MaxCarat = 28f, PricePerCarat = 8,
                PrimaryColor = new Color(0.95f, 0.62f, 0.74f),
                AccentColor = new Color(1.00f, 0.86f, 0.92f),
                EmissionStrength = 0.42f, Shape = OreShapeStyle.Cluster,
                AllowedForms = new[] { OreNaturalForm.Cluster, OreNaturalForm.Prism },
                CaveWeight = 10f, FishWeight = 9f,
            },
            new OreSpecies
            {
                Id = "ore_amber", Name = "古松琥珀",
                Description = "温润蜂蜜色化石树脂原矿，解理面泛着温暖琥珀光晕。",
                MinRarity = Rarity.Green, MaxRarity = Rarity.Purple,
                MinCarat = 3.5f, MaxCarat = 26f, PricePerCarat = 14,
                PrimaryColor = new Color(0.90f, 0.48f, 0.12f),
                AccentColor = new Color(1.00f, 0.80f, 0.34f),
                EmissionStrength = 0.72f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron },
                CaveWeight = 7.5f, FishWeight = 8.5f,
            },
            new OreSpecies
            {
                Id = "ore_obsidian", Name = "曜黑曜石",
                Description = "漆黑如镜的火山玻璃片刃，贝壳状层裂折射幽冷靛青寒光。",
                MinRarity = Rarity.Green, MaxRarity = Rarity.Purple,
                MinCarat = 5f, MaxCarat = 34f, PricePerCarat = 16,
                PrimaryColor = new Color(0.14f, 0.16f, 0.24f),
                AccentColor = new Color(0.44f, 0.56f, 0.86f),
                EmissionStrength = 0.60f, Shape = OreShapeStyle.Tabular,
                AllowedForms = new[] { OreNaturalForm.Tabular },
                CaveWeight = 7.0f, FishWeight = 6.0f,
            },
            new OreSpecies
            {
                Id = "ore_lapis", Name = "青金星石",
                Description = "深邃群青伴生细密黄铁矿金点，嵌于母岩之中沉稳厚重。",
                MinRarity = Rarity.Blue, MaxRarity = Rarity.Gold,
                MinCarat = 3f, MaxCarat = 24f, PricePerCarat = 24,
                PrimaryColor = new Color(0.14f, 0.30f, 0.84f),
                AccentColor = new Color(0.96f, 0.82f, 0.36f),
                EmissionStrength = 1.00f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron, OreNaturalForm.Cubic },
                CaveWeight = 5.2f, FishWeight = 5.0f,
            },
            new OreSpecies
            {
                Id = "ore_emerald", Name = "祖母绿髓",
                Description = "浓艳剔透的深翠六棱宝柱，被誉为幽谷暗河的绿心之眼。",
                MinRarity = Rarity.Purple, MaxRarity = Rarity.Red,
                MinCarat = 2f, MaxCarat = 18f, PricePerCarat = 54,
                PrimaryColor = new Color(0.08f, 0.76f, 0.36f),
                AccentColor = new Color(0.56f, 1.00f, 0.72f),
                EmissionStrength = 1.48f, Shape = OreShapeStyle.Prism,
                AllowedForms = new[] { OreNaturalForm.Prism, OreNaturalForm.Cluster },
                CaveWeight = 1.7f, FishWeight = 1.5f,
            },
            new OreSpecies
            {
                Id = "ore_opal", Name = "极光蛋白石",
                Description = "罕见乳白幻彩晶洞矿核，随视角流转青紫霞光，堪称镇篓奇珍。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 1.8f, MaxCarat = 15f, PricePerCarat = 76,
                PrimaryColor = new Color(0.76f, 0.88f, 0.96f),
                AccentColor = new Color(0.98f, 0.66f, 0.92f),
                EmissionStrength = 1.58f, Shape = OreShapeStyle.Geode,
                AllowedForms = new[] { OreNaturalForm.Geode },
                CaveWeight = 1.0f, FishWeight = 0.8f,
            },
            // ---- 新增 8 种高级珍稀矿石（紫/金/红高阶档位，严格真实地质习性）----
            new OreSpecies
            {
                Id = "ore_tourmaline", Name = "西瓜碧玺",
                Description = "天然色带分明的珍稀电气石柱晶，外翠内红如切开瓜瓤。",
                MinRarity = Rarity.Purple, MaxRarity = Rarity.Gold,
                MinCarat = 2.5f, MaxCarat = 18f, PricePerCarat = 38,
                PrimaryColor = new Color(0.14f, 0.72f, 0.44f),
                AccentColor = new Color(0.94f, 0.30f, 0.54f),
                EmissionStrength = 1.18f, Shape = OreShapeStyle.Prism,
                AllowedForms = new[] { OreNaturalForm.Prism, OreNaturalForm.Cluster },
                CaveWeight = 2.6f, FishWeight = 2.2f,
            },
            new OreSpecies
            {
                Id = "ore_tanzanite", Name = "坦桑幽蓝",
                Description = "仅产于深层热液裂隙的黝帘石柱晶，泛着深邃丝绒靛紫幽芒。",
                MinRarity = Rarity.Purple, MaxRarity = Rarity.Red,
                MinCarat = 2.0f, MaxCarat = 15f, PricePerCarat = 58,
                PrimaryColor = new Color(0.28f, 0.24f, 0.90f),
                AccentColor = new Color(0.72f, 0.42f, 0.98f),
                EmissionStrength = 1.42f, Shape = OreShapeStyle.Prism,
                AllowedForms = new[] { OreNaturalForm.Prism, OreNaturalForm.Cluster },
                CaveWeight = 1.6f, FishWeight = 1.3f,
            },
            new OreSpecies
            {
                Id = "ore_sapphire", Name = "矢车菊蓝宝",
                Description = "饱和沉静的皇家刚玉蓝宝石原晶，切面折射清澈天鹅绒蓝光。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 1.8f, MaxCarat = 14f, PricePerCarat = 72,
                PrimaryColor = new Color(0.10f, 0.34f, 0.94f),
                AccentColor = new Color(0.48f, 0.74f, 1.00f),
                EmissionStrength = 1.50f, Shape = OreShapeStyle.Prism,
                AllowedForms = new[] { OreNaturalForm.Prism, OreNaturalForm.Cluster },
                CaveWeight = 1.4f, FishWeight = 1.1f,
            },
            new OreSpecies
            {
                Id = "ore_rhodochrosite", Name = "印加菱锰矿",
                Description = "通透樱桃红的天然菱面立方原晶，被矿物藏家誉为“印加玫瑰”。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 2.2f, MaxCarat = 16f, PricePerCarat = 80,
                PrimaryColor = new Color(0.94f, 0.20f, 0.38f),
                AccentColor = new Color(1.00f, 0.62f, 0.72f),
                EmissionStrength = 1.52f, Shape = OreShapeStyle.Cubic,
                AllowedForms = new[] { OreNaturalForm.Cubic, OreNaturalForm.Octahedron },
                CaveWeight = 1.2f, FishWeight = 1.0f,
            },
            new OreSpecies
            {
                Id = "ore_wulfenite", Name = "彩钼铅晶",
                Description = "炽烈橘红的薄刃板状原晶，直立嵌生于暗褐铁质母岩，极其脆美难采。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 2.0f, MaxCarat = 15f, PricePerCarat = 86,
                PrimaryColor = new Color(0.96f, 0.38f, 0.08f),
                AccentColor = new Color(1.00f, 0.80f, 0.24f),
                EmissionStrength = 1.55f, Shape = OreShapeStyle.Tabular,
                AllowedForms = new[] { OreNaturalForm.Tabular },
                CaveWeight = 1.1f, FishWeight = 0.9f,
            },
            new OreSpecies
            {
                Id = "ore_alexandrite", Name = "亚历山大变石",
                Description = "传说中“白昼祖母绿、夜幕红宝石”的稀有金绿宝晶，棱缘隐现玫紫变彩。",
                MinRarity = Rarity.Gold, MaxRarity = Rarity.Red,
                MinCarat = 1.5f, MaxCarat = 12f, PricePerCarat = 96,
                PrimaryColor = new Color(0.06f, 0.64f, 0.56f),
                AccentColor = new Color(0.86f, 0.22f, 0.62f),
                EmissionStrength = 1.62f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron, OreNaturalForm.Tabular },
                CaveWeight = 0.95f, FishWeight = 0.75f,
            },
            new OreSpecies
            {
                Id = "ore_ruby", Name = "鸽血红宝",
                Description = "产自浅灰大理岩母脉的顶级刚玉红宝石，炽红晶心如凝固焰火，必为 S 级。",
                MinRarity = Rarity.Red, MaxRarity = Rarity.Red,
                MinCarat = 1.4f, MaxCarat = 11f, PricePerCarat = 115,
                PrimaryColor = new Color(0.84f, 0.06f, 0.16f),
                AccentColor = new Color(1.00f, 0.36f, 0.42f),
                EmissionStrength = 1.72f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron, OreNaturalForm.Prism },
                CaveWeight = 0.70f, FishWeight = 0.55f,
            },
            new OreSpecies
            {
                Id = "ore_diamond", Name = "幽谷金刚石",
                Description = "嵌生于幽暗金伯利岩中的天然八面金刚石原晶，火彩冷冽锐利，举世罕见。",
                MinRarity = Rarity.Red, MaxRarity = Rarity.Red,
                MinCarat = 1.0f, MaxCarat = 8.5f, PricePerCarat = 148,
                PrimaryColor = new Color(0.76f, 0.90f, 1.00f),
                AccentColor = new Color(1.00f, 1.00f, 1.00f),
                EmissionStrength = 1.75f, Shape = OreShapeStyle.Octahedron,
                AllowedForms = new[] { OreNaturalForm.Octahedron },
                CaveWeight = 0.52f, FishWeight = 0.40f,
            },
        };

        public static OreSpecies Find(string id)
        {
            foreach (var s in All)
                if (s.Id == id) return s;
            return null;
        }

        public static OreNaturalForm ResolveForm(OreSpecies sp, int rawForm, int seed)
        {
            if (sp != null && sp.AllowedForms != null && sp.AllowedForms.Length > 0)
            {
                if (rawForm >= 0 && rawForm <= 5)
                {
                    var f = (OreNaturalForm)rawForm;
                    foreach (var allowed in sp.AllowedForms)
                        if (allowed == f) return f;
                }
                return sp.AllowedForms[Math.Abs(seed) % sp.AllowedForms.Length];
            }
            return DefaultForm(sp);
        }

        public static OreNaturalForm DefaultForm(OreSpecies sp)
        {
            if (sp == null) return OreNaturalForm.Cluster;
            switch (sp.Shape)
            {
                case OreShapeStyle.Prism: return OreNaturalForm.Prism;
                case OreShapeStyle.Cubic: return OreNaturalForm.Cubic;
                case OreShapeStyle.Octahedron: return OreNaturalForm.Octahedron;
                case OreShapeStyle.Tabular: return OreNaturalForm.Tabular;
                case OreShapeStyle.Geode: return OreNaturalForm.Geode;
                default: return OreNaturalForm.Cluster;
            }
        }

        public static string PromoteGrade(string grade)
        {
            switch (grade)
            {
                case "C": return "B";
                case "B": return "A";
                default: return "S";
            }
        }

        public static float GradePriceFactor(string grade)
        {
            switch (grade)
            {
                case "S": return 1.35f;
                case "A": return 1.15f;
                case "B": return 1.00f;
                default: return 0.85f;
            }
        }

        /// <summary>矿石评级抽取：红色品质默认 S，其余品质随机抽取 C/B/A/S。</summary>
        public static string RollGrade(System.Random rng, int rarity, float luckBonus = 0f)
        {
            if (rarity >= (int)Rarity.Red) return "S";
            double r = rng.NextDouble();
            double sChance = Mathf.Clamp(0.13f + luckBonus * 0.45f, 0.13f, 0.24f);
            double aChance = 0.26;
            double bChance = 0.34;
            if (r < sChance) return "S";
            if (r < sChance + aChance) return "A";
            if (r < sChance + aChance + bChance) return "B";
            return "C";
        }

        /// <summary>抽取一颗随机矿石（严格按该矿种真实天然晶体习性生成，无虚构变异形态）。</summary>
        public static OreInstance Roll(System.Random rng, bool fromCaveWall, float luckBonus = 0f)
        {
            float total = 0f;
            foreach (var s in All)
            {
                float w = fromCaveWall ? s.CaveWeight : s.FishWeight;
                if ((int)s.MinRarity >= (int)Rarity.Purple) w *= 1f + luckBonus * 3.5f;
                total += w;
            }
            float pick = (float)rng.NextDouble() * total;
            OreSpecies chosen = All[0];
            foreach (var s in All)
            {
                float w = fromCaveWall ? s.CaveWeight : s.FishWeight;
                if ((int)s.MinRarity >= (int)Rarity.Purple) w *= 1f + luckBonus * 3.5f;
                if (pick <= w) { chosen = s; break; }
                pick -= w;
            }

            // 品质按指数衰减抽取，与鱼类稀有度体验保持一致。
            int minR = (int)chosen.MinRarity;
            int maxR = (int)chosen.MaxRarity;
            int rarity = minR;
            double roll = rng.NextDouble();
            double stepChance = Mathf.Clamp(0.42f + luckBonus * 1.4f, 0.3f, 0.72f);
            while (rarity < maxR && roll < stepChance)
            {
                rarity++;
                roll = rng.NextDouble();
                stepChance *= 0.62;
            }

            float sizeRoll = Mathf.Pow((float)rng.NextDouble(), 1.35f);
            float carats = Mathf.Lerp(chosen.MinCarat, chosen.MaxCarat, sizeRoll);
            carats = (float)Math.Round(carats, 1);

            // 严格从该矿种的真实地质习性中抽取（首选主习性概率更高）
            OreNaturalForm chosenForm = DefaultForm(chosen);
            if (chosen.AllowedForms != null && chosen.AllowedForms.Length > 1)
                chosenForm = rng.NextDouble() < 0.68 ? chosen.AllowedForms[0] : chosen.AllowedForms[rng.Next(1, chosen.AllowedForms.Length)];
            else if (chosen.AllowedForms != null && chosen.AllowedForms.Length == 1)
                chosenForm = chosen.AllowedForms[0];

            string grade = RollGrade(rng, rarity, luckBonus);

            var ore = new OreInstance
            {
                Uid = Guid.NewGuid().ToString("N").Substring(0, 12),
                SpeciesId = chosen.Id,
                Rarity = rarity,
                Carats = carats,
                Source = fromCaveWall ? "岩壁开采" : "水底打捞",
                Seed = rng.Next(1, 99999),
                Grade = grade,
                NaturalForm = (int)chosenForm,
            };
            ore.RecalculatePrice();
            return ore;
        }
    }
}
