using System;
using Fishing.Core;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>
    /// 真实地质矿物标本风格的纯程序化 3D 网格生成器（独立硬棱切面法线 + 顶点色母岩/水晶双质感通道）：
    /// - 顶点色 Alpha=0 表示清透折光晶体，Alpha=1 表示哑光粗糙伴生母岩/晶洞玄武岩壳，Alpha=0.35~0.55 表示乳白晶根/玛瑙边层。
    /// - 仅保留 6 种真实地质矿物习性（严格按矿种匹配，去除不切实际的变异与夸张造型）：
    ///   自然晶簇（母岩六棱晶簇）、单柱原晶（阶梯柱状晶）、立方原晶（黄铁矿/青金石穿插立方晶）、
    ///   八面原晶（红宝/琥珀/青金石八面宝晶）、层裂片晶（黑曜石贝壳状层裂刃）、晶洞原石（玄武岩玛瑙剖面晶洞）。
    /// </summary>
    public static class OreVisual
    {
        /// <summary>按单颗矿石实例生成专属真实地质形态 3D 网格。</summary>
        public static Mesh BuildOreMesh(OreInstance ore, float scale = 1f, bool withMatrixBase = false)
        {
            if (ore == null) return BuildOreMesh(OreDatabase.All[0], 1337, scale, withMatrixBase);
            OreSpecies sp = ore.Species ?? OreDatabase.All[0];
            return BuildNaturalMesh(sp, ore.EffectiveForm, ore.Seed, scale);
        }

        /// <summary>按矿石品种默认真实形态生成（供 IconBaker 图标烘焙等使用）。</summary>
        public static Mesh BuildOreMesh(OreSpecies species, int seed, float scale = 1f, bool withMatrixBase = false)
        {
            if (species == null) species = OreDatabase.All[0];
            return BuildNaturalMesh(species, OreDatabase.DefaultForm(species), seed, scale);
        }

        static Mesh BuildNaturalMesh(OreSpecies species, OreNaturalForm form, int seed, float scale)
        {
            var rng = new System.Random(seed == 0 ? 1337 : seed);
            var b = new MeshBuilder(true);

            Color body = species.PrimaryColor;
            Color tip = species.AccentColor;
            // 浅色石英与金刚石加入冷银烟蓝/钢蓝基底，保持晶面锐利层次；深色矿物带自然乳白晶根
            Color milkyRoot = species.Id == "ore_diamond"
                ? new Color(0.42f, 0.56f, 0.72f)
                : body.grayscale > 0.78f
                    ? new Color(0.56f, 0.62f, 0.70f)
                    : Color.Lerp(body * 0.72f, new Color(0.84f, 0.85f, 0.88f), 0.34f);
            Color deepBody = species.Id == "ore_diamond" ? new Color(0.46f, 0.62f, 0.78f) : body * 0.58f;
            // 按真实地质伴生母岩区分色调：鸽血红宝嵌于浅灰风化大理岩，金刚石嵌于深蓝灰金伯利岩，彩钼铅矿嵌于暗褐铁矿岩
            Color hostRock = species.Id == "ore_ruby"
                ? new Color(0.52f, 0.51f, 0.50f)
                : species.Id == "ore_diamond"
                    ? new Color(0.18f, 0.20f, 0.25f)
                    : species.Id == "ore_wulfenite"
                        ? new Color(0.32f, 0.22f, 0.17f)
                        : Color.Lerp(new Color(0.26f, 0.25f, 0.24f), deepBody, 0.14f);

            switch (form)
            {
                case OreNaturalForm.Cluster: // 自然晶簇：真实碎裂母岩底座 + 乳白晶根 + 非对称凿顶六棱晶簇 + 基底细晶芽
                {
                    AddHostMatrix(b, seed + 11, scale, 1.08f, 0.56f, hostRock);

                    // 主晶（微斜自然生长，凿状斜切六棱顶，带细微生长阶梯）
                    Vector3 mainDir = new Vector3(Range(rng, -0.16f, 0.16f), 1f, Range(rng, -0.14f, 0.14f)).normalized;
                    AddQuartzPrism(b, new Vector3(Range(rng, -0.012f, 0.012f), -0.008f, 0f) * scale,
                        mainDir, 0.215f * scale, 0.039f * scale, rng, milkyRoot, body, tip, true);

                    // 3 根高低不一的次级伴生晶柱
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.08f + Range(rng, -0.35f, 0.35f);
                        float tilt = Range(rng, 0.26f, 0.56f);
                        Vector3 dir = new Vector3(Mathf.Cos(a) * tilt, 0.94f, Mathf.Sin(a) * tilt).normalized;
                        Vector3 root = new Vector3(Mathf.Cos(a) * Range(rng, 0.022f, 0.044f), Range(rng, -0.012f, 0.002f), Mathf.Sin(a) * Range(rng, 0.022f, 0.044f)) * scale;
                        AddQuartzPrism(b, root, dir, Range(rng, 0.115f, 0.168f) * scale, Range(rng, 0.022f, 0.031f) * scale,
                            rng, milkyRoot, body, Color.Lerp(body, tip, Range(rng, 0.65f, 1f)), i == 0);
                    }

                    // 14 颗沿着母岩斜坡密生的小晶芽（形成逼真的晶簇底群）
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * 2.39996f + Range(rng, -0.22f, 0.22f);
                        float dist = Range(rng, 0.028f, 0.072f);
                        float tilt = Range(rng, 0.35f, 0.92f);
                        Vector3 dir = new Vector3(Mathf.Cos(a) * tilt, Range(rng, 0.45f, 0.95f), Mathf.Sin(a) * tilt).normalized;
                        Vector3 root = new Vector3(Mathf.Cos(a) * dist, Range(rng, -0.016f, 0.004f), Mathf.Sin(a) * dist) * scale;
                        AddQuartzPrism(b, root, dir, Range(rng, 0.038f, 0.088f) * scale, Range(rng, 0.009f, 0.017f) * scale,
                            rng, milkyRoot, body, tip, false);
                    }
                    break;
                }

                case OreNaturalForm.Prism: // 单柱原晶：真实阶梯六棱主柱 + 紧凑伴生副晶 + 厚实石基
                {
                    AddHostMatrix(b, seed + 37, scale, 0.86f, 0.56f, hostRock);

                    Vector3 mainDir = new Vector3(Range(rng, -0.07f, 0.07f), 1f, Range(rng, -0.07f, 0.07f)).normalized;
                    AddQuartzPrism(b, new Vector3(0f, -0.008f, 0f) * scale, mainDir, 0.255f * scale, 0.043f * scale, rng, milkyRoot, body, tip, true);

                    // 紧密贴合主柱平行生长的 6 根错落次晶肩（真实大教堂柱晶结构）
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.05f + Range(rng, -0.18f, 0.18f);
                        float hRatio = Mathf.Lerp(0.36f, 0.78f, (i % 3) / 2f) * Range(rng, 0.90f, 1.06f);
                        Vector3 off = new Vector3(Mathf.Cos(a) * 0.028f, -0.008f, Mathf.Sin(a) * 0.028f) * scale;
                        Vector3 parallel = (mainDir + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.045f).normalized;
                        AddQuartzPrism(b, off, parallel, 0.235f * hRatio * scale, Range(rng, 0.017f, 0.025f) * scale, rng, milkyRoot, body, tip, false);
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 2.39996f;
                        Vector3 d = new Vector3(Mathf.Cos(a) * 0.55f, 0.84f, Mathf.Sin(a) * 0.55f).normalized;
                        AddQuartzPrism(b, new Vector3(Mathf.Cos(a) * 0.042f, -0.010f, Mathf.Sin(a) * 0.042f) * scale,
                            d, Range(rng, 0.038f, 0.072f) * scale, 0.011f * scale, rng, milkyRoot, body, tip, false);
                    }
                    break;
                }

                case OreNaturalForm.Cubic: // 立方原晶：真实母岩嵌生锐利倒角穿插立方体群（黄铁矿 / 青金石）
                {
                    AddHostMatrix(b, seed + 61, scale, 1.08f, 0.68f, hostRock);

                    Quaternion qMain = Quaternion.Euler(Range(rng, 18f, 36f), Range(rng, 15f, 65f), Range(rng, -22f, 22f));
                    AddChamferedCube(b, new Vector3(-0.008f, 0.052f, 0.005f) * scale, qMain, 0.118f * scale, deepBody, body, tip);

                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.28f + Range(rng, -0.2f, 0.2f);
                        Vector3 off = new Vector3(Mathf.Cos(a) * Range(rng, 0.042f, 0.068f),
                            Range(rng, 0.012f, 0.068f), Mathf.Sin(a) * Range(rng, 0.042f, 0.068f)) * scale;
                        Quaternion rot = Quaternion.Euler(Range(rng, -45f, 45f), a * Mathf.Rad2Deg + Range(rng, -25f, 25f), Range(rng, -45f, 45f));
                        Color cubeBody = (species.Id == "ore_lapis" && i == 2)
                            ? new Color(0.92f, 0.76f, 0.28f) // 青金石天然伴生黄铁矿金粒
                            : Color.Lerp(body, tip, Range(rng, 0.12f, 0.35f));
                        AddChamferedCube(b, off, rot, Range(rng, 0.046f, 0.078f) * scale, deepBody, cubeBody, tip);
                    }
                    break;
                }

                case OreNaturalForm.Octahedron: // 八面原晶：真实母岩嵌生锐利八面体宝晶（尖晶石/红宝/原石琥珀/青金石）
                {
                    AddHostMatrix(b, seed + 71, scale, 1.08f, 0.68f, hostRock);

                    Quaternion qMain = Quaternion.Euler(Range(rng, -16f, 16f), Range(rng, 12f, 78f), Range(rng, -16f, 16f));
                    AddSharpOctahedron(b, new Vector3(0f, 0.056f, 0f) * scale, qMain, 0.098f * scale, deepBody, body, tip);

                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.08f + Range(rng, -0.22f, 0.22f);
                        Vector3 off = new Vector3(Mathf.Cos(a) * Range(rng, 0.042f, 0.068f),
                            Range(rng, 0.006f, 0.056f), Mathf.Sin(a) * Range(rng, 0.042f, 0.068f)) * scale;
                        Quaternion rot = Quaternion.Euler(Range(rng, -44f, 44f), a * Mathf.Rad2Deg, Range(rng, -44f, 44f));
                        if (species.Id == "ore_lapis" && (i == 1 || i == 4))
                        {
                            // 青金石母岩表面嵌生的细小天然黄铁矿立方金斑
                            AddChamferedCube(b, off, rot, Range(rng, 0.024f, 0.036f) * scale,
                                new Color(0.62f, 0.45f, 0.10f), new Color(0.95f, 0.76f, 0.22f), new Color(1f, 0.94f, 0.62f));
                        }
                        else
                        {
                            AddSharpOctahedron(b, off, rot, Range(rng, 0.040f, 0.066f) * scale, deepBody,
                                Color.Lerp(body, tip, Range(rng, 0.10f, 0.36f)), tip);
                        }
                    }
                    break;
                }

                case OreNaturalForm.Tabular: // 层裂片晶：真实黑曜石/重晶石层裂晶刃群（嵌在母岩上）
                {
                    AddHostMatrix(b, seed + 89, scale, 1.0f, 0.56f, hostRock);

                    // 交错层叠的 11 片薄锐菱形板晶（含主刃、侧翼刃与底层细片）
                    for (int i = 0; i < 11; i++)
                    {
                        bool mainBlade = i < 4;
                        float a = i * 1.15f + Range(rng, -0.28f, 0.28f);
                        float h = (mainBlade ? Range(rng, 0.14f, 0.21f) : Range(rng, 0.07f, 0.135f)) * scale;
                        float w = (mainBlade ? Range(rng, 0.072f, 0.110f) : Range(rng, 0.042f, 0.072f)) * scale;
                        float thick = Range(rng, 0.010f, 0.017f) * scale;
                        Vector3 off = new Vector3(Mathf.Cos(a) * Range(rng, 0.008f, 0.044f),
                            Range(rng, -0.010f, 0.014f), Mathf.Sin(a) * Range(rng, 0.008f, 0.044f)) * scale;
                        Quaternion rot = Quaternion.Euler(Range(rng, -36f, 36f), a * Mathf.Rad2Deg, Range(rng, -32f, 32f));
                        AddBeveledPlate(b, off, rot, w, h, thick, deepBody, Color.Lerp(body, tip, (i % 4) * 0.18f), tip);
                    }
                    break;
                }

                case OreNaturalForm.Geode: // 真实剖面晶洞原石：不规则卵石玄武岩壳（哑光）+ 三层玛瑙彩纹边 + 72 颗密簇内腔晶牙
                {
                    AddRealisticGeode(b, rng, scale, hostRock, milkyRoot, body, tip);
                    break;
                }
            }

            return b.ToMesh("Ore_" + species.Id + "_" + form);
        }

        /// <summary>按矿石实例生成长在岩壁上的矿脉网格（保留真实天然形态特征）。</summary>
        public static Mesh BuildVeinMesh(OreInstance ore)
        {
            if (ore == null) return BuildVeinMesh(OreDatabase.All[0], 1337);
            OreSpecies sp = ore.Species ?? OreDatabase.All[0];
            var rng = new System.Random(ore.Seed ^ 0x2F6B);
            var b = new MeshBuilder(true);

            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.399f + Range(rng, -0.3f, 0.3f);
                var across = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float away = Range(rng, 0.045f, 0.135f);
                float length = Range(rng, 0.080f, 0.145f) * (1.25f - away * 3.4f);
                Color c = Color.Lerp(sp.PrimaryColor, sp.AccentColor, Range(rng, 0f, 0.72f)) * Range(rng, 0.8f, 1.05f);
                b.AddCrystal(across * away - Vector3.up * 0.03f, (Vector3.up + across * (away * 4.5f)).normalized, length, length * Range(rng, 0.15f, 0.21f),
                    Range(rng, 0f, 50f), sp.PrimaryColor * 0.42f, c);
            }
            Mesh druse = b.ToMesh("Vein Druse"), main = BuildOreMesh(ore, 1.32f, false);
            var mesh = new Mesh { name = "Vein_" + sp.Id };
            mesh.CombineMeshes(new[]
            {
                new CombineInstance { mesh = main, transform = Matrix4x4.Translate(new Vector3(0f, 0.05f, 0f)) },
                new CombineInstance { mesh = druse, transform = Matrix4x4.identity },
            });
            Discard(main);
            Discard(druse);
            return mesh;
        }

        /// <summary>兼容旧签名的岩壁矿脉网格生成。</summary>
        public static Mesh BuildVeinMesh(OreSpecies species, int seed)
        {
            var temp = new OreInstance
            {
                SpeciesId = species != null ? species.Id : OreDatabase.All[0].Id,
                Seed = seed,
                NaturalForm = (int)OreDatabase.DefaultForm(species),
            };
            return BuildVeinMesh(temp);
        }

        /// <summary>内部辉光强度：稀有的更亮，高色度保持克制真实。</summary>
        public static float Glow(OreInstance ore)
        {
            OreSpecies sp = ore?.Species;
            if (sp == null) return 0.6f;
            float rare = Mathf.Clamp01((sp.EmissionStrength * (0.75f + 0.25f * ore.Rarity) - 0.2f) / 3f);
            return Mathf.Lerp(0.50f, 1.22f, rare) * Mathf.Lerp(1.20f, 0.55f, sp.PrimaryColor.grayscale);
        }

        static void Discard(Mesh mesh)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
            else UnityEngine.Object.DestroyImmediate(mesh);
        }

        // ---- 博物馆级真实矿物几何基元 ----

        /// <summary>粗糙裂面哑光母岩基座（Alpha = 1.0，在 CaveCrystal 着色器中呈真实哑光粗糙石面，无虚假水晶反光）。</summary>
        static void AddHostMatrix(MeshBuilder b, int seed, float scale, float widthScale, float heightScale, Color rockCol)
        {
            var rng = new System.Random(seed ^ 0x3A91);
            // 用 6 块重叠的不规则斜裂岩块拼出厚实自然碎裂的母岩块体，彻底包住晶柱根部
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.25f + Range(rng, -0.25f, 0.25f);
                float dist = k < 2 ? 0.008f * k : Range(rng, 0.024f, 0.056f) * widthScale;
                float cy = k == 0 ? -0.042f : k == 1 ? -0.024f : -0.038f + Range(rng, -0.012f, 0.012f);
                Vector3 center = new Vector3(Mathf.Cos(a) * dist, cy * heightScale, Mathf.Sin(a) * dist) * scale;
                float r = (k == 0 ? 0.094f : k == 1 ? 0.072f : Range(rng, 0.050f, 0.074f)) * scale;
                Color c = rockCol * Range(rng, 0.76f, 1.18f);
                AddFacetedRockChunk(b, center, new Vector3(r * widthScale, r * heightScale, r * widthScale), seed + k * 31, c, 1f);
            }
        }

        /// <summary>生成不规则多面碎裂石块（独立切面法线 + 自定义岩性 alpha）。</summary>
        static void AddFacetedRockChunk(MeshBuilder b, Vector3 center, Vector3 radii, int seed, Color col, float rockAlpha)
        {
            const int segs = 7;
            const int rings = 4;
            var pts = new Vector3[rings + 1, segs];
            for (int r = 0; r <= rings; r++)
            {
                float phi = r * Mathf.PI / rings;
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int s = 0; s < segs; s++)
                {
                    float th = s * Mathf.PI * 2f / segs;
                    Vector3 unit = new Vector3(Mathf.Cos(th) * sp, cp, Mathf.Sin(th) * sp);
                    float n = Mathf.PerlinNoise(unit.x * 2.1f + seed * 0.37f, unit.z * 2.1f + unit.y * 1.9f + 13.7f);
                    float crag = 0.72f + 0.52f * n;
                    // 底部稍平便于标本稳立
                    float flatBot = unit.y < -0.4f ? 0.72f : 1f;
                    pts[r, s] = center + new Vector3(unit.x * radii.x * crag, unit.y * radii.y * crag * flatBot, unit.z * radii.z * crag);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    float shade = 0.80f + 0.32f * (((r + s) % 3) * 0.5f);
                    Color fc = col * shade;
                    if (r == 0)
                        AddFlatTriA(b, pts[1, s], pts[1, sn], pts[0, 0], fc, fc, fc, rockAlpha, rockAlpha, rockAlpha);
                    else if (r == rings - 1)
                        AddFlatTriA(b, pts[r, sn], pts[r, s], pts[rings, 0], fc, fc, fc, rockAlpha, rockAlpha, rockAlpha);
                    else
                        AddFlatQuadA(b, pts[r + 1, s], pts[r + 1, sn], pts[r, sn], pts[r, s], fc, fc, fc, fc, rockAlpha, rockAlpha, rockAlpha, rockAlpha);
                }
            }
        }

        /// <summary>
        /// 真实晶体学六棱水晶柱：
        /// - 宽窄交替的真实六方晶系横截面（可选扁平度 flatten 用于日本双晶/螺旋扭晶）
        /// - 经典菱面体斜切凿状晶顶（3 宽 r 面 + 3 窄 z 面交汇于一条短自然凿脊，告别“铅笔尖”感！）
        /// - 根部乳白半透过渡（Alpha 0.38 → 0.0）+ 中段微细生长条纹折面
        /// </summary>
        static void AddQuartzPrism(MeshBuilder b, Vector3 root, Vector3 dir, float length, float radius,
            System.Random rng, Color milkyRoot, Color bodyCol, Color tipCol, bool stepped, float flatten = 1f)
        {
            const int sides = 6;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            float shoulderBase = length * Range(rng, 0.72f, 0.80f);

            var radii = new float[sides];
            var shoulderY = new float[sides];
            for (int i = 0; i < sides; i++)
            {
                // 三大面与三小面交替，真实还原石英/紫晶/绿柱石的六方生长习性
                float alt = (i % 2 == 0) ? 1.12f : 0.86f;
                radii[i] = radius * alt * Range(rng, 0.92f, 1.08f);
                shoulderY[i] = shoulderBase + ((i % 2 == 0) ? 0.055f : -0.045f) * length;
            }

            // 真实水晶顶端的短凿脊（严格沿 +Z/-Z 对齐 0..2 与 3..5 面，保证严格凸面无扭曲！）
            float ridgeHalf = radius * Range(rng, 0.14f, 0.30f) * flatten;
            Vector3 ridgeOff = new Vector3(0f, 0f, ridgeHalf);
            Vector3 apexA = root + rot * (new Vector3(0f, length, 0f) + ridgeOff);
            Vector3 apexB = root + rot * (new Vector3(0f, length * Range(rng, 0.96f, 0.995f), 0f) - ridgeOff);
            Vector3 bottom = root + rot * new Vector3(0f, -length * 0.02f, 0f);

            float midH = length * Range(rng, 0.42f, 0.56f);

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = next * Mathf.PI * 2f / sides;
                Vector3 u0 = new Vector3(Mathf.Cos(a0) * radii[i], 0f, Mathf.Sin(a0) * radii[i] * flatten);
                Vector3 u1 = new Vector3(Mathf.Cos(a1) * radii[next], 0f, Mathf.Sin(a1) * radii[next] * flatten);

                Vector3 b0 = root + rot * u0;
                Vector3 b1 = root + rot * u1;
                Vector3 m0 = root + rot * (u0 * 0.97f + Vector3.up * midH);
                Vector3 m1 = root + rot * (u1 * 0.97f + Vector3.up * midH);
                Vector3 t0 = root + rot * (u0 * 0.90f + Vector3.up * shoulderY[i]);
                Vector3 t1 = root + rot * (u1 * 0.90f + Vector3.up * shoulderY[next]);

                float shade = 0.80f + 0.28f * ((i % 2 == 0) ? 1f : 0.34f);
                Color cRoot = milkyRoot * shade;
                Color cMid = Color.Lerp(milkyRoot, bodyCol, 0.78f) * shade;
                Color cTop = Color.Lerp(bodyCol, tipCol, 0.65f) * (shade * 1.04f);
                Color cTip = tipCol * (0.94f + 0.08f * (i % 2));

                if (stepped)
                {
                    // 按顶点共享缩进系数，保证阶梯生长纹完全水密无缝！
                    float inset0 = (i % 3 == 0) ? 0.925f : 0.965f;
                    float inset1 = (next % 3 == 0) ? 0.925f : 0.965f;
                    Vector3 s0 = root + rot * (u0 * inset0 + Vector3.up * (midH + length * 0.025f));
                    Vector3 s1 = root + rot * (u1 * inset1 + Vector3.up * (midH + length * 0.025f));
                    AddFlatQuadA(b, b0, b1, m1, m0, cRoot, cRoot, cMid, cMid, 0.38f, 0.38f, 0.08f, 0.08f);
                    AddFlatQuadA(b, m0, m1, s1, s0, cMid * 1.04f, cMid * 1.04f, cTop * 0.96f, cTop * 0.96f, 0.08f, 0.08f, 0.02f, 0.02f);
                    AddFlatQuadA(b, s0, s1, t1, t0, cMid, cMid, cTop, cTop, 0.02f, 0.02f, 0f, 0f);
                }
                else
                {
                    AddFlatQuadA(b, b0, b1, m1, m0, cRoot, cRoot, cMid, cMid, 0.36f, 0.36f, 0.06f, 0.06f);
                    AddFlatQuadA(b, m0, m1, t1, t0, cMid, cMid, cTop, cTop, 0.06f, 0.06f, 0f, 0f);
                }

                // 凿状顶面：前 3 面汇向 apexA，后 3 面汇向 apexB，两侧斜接凿脊形成逼真自然晶尖！
                Vector3 tip0 = (i < 3) ? apexA : apexB;
                Vector3 tip1 = (next < 3) ? apexA : apexB;
                if (tip0 == tip1)
                {
                    AddFlatTriA(b, t0, t1, tip0, cTop, cTop, cTip, 0f, 0f, 0f);
                }
                else
                {
                    AddFlatQuadA(b, t0, t1, tip1, tip0, cTop, cTop, cTip, cTip, 0f, 0f, 0f, 0f);
                }
                AddFlatTriA(b, b1, b0, bottom, cRoot, cRoot, milkyRoot * 0.7f, 0.42f, 0.42f, 0.55f);
            }
        }

        /// <summary>刀削般锋利的真实倒角立方晶（模拟西班牙黄铁矿/萤石天然立方体，带细微棱边倒角反光）。</summary>
        static void AddChamferedCube(MeshBuilder b, Vector3 center, Quaternion rot, float size, Color deepCol, Color bodyCol, Color tipCol)
        {
            float h = size * 0.5f;
            float c = h * 0.84f; // 16% 棱边细倒角，让立方体边缘闪出锐利金属高光！

            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            Vector3[] ups = { Vector3.forward, Vector3.back, Vector3.up, Vector3.up, Vector3.up, Vector3.up };

            // 6 个主晶面 + 12 条倒角棱面 + 8 个三角切角
            var faceVerts = new Vector3[6, 4];
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = normals[f];
                Vector3 u = ups[f];
                Vector3 r = Vector3.Cross(u, n).normalized; // 左手系顺时针：(n*h - r*c - u*c) -> ...
                float shade = 0.82f + 0.24f * (f % 3) * 0.5f;
                Color fc = Color.Lerp(bodyCol, tipCol, f == 0 ? 0.55f : 0.22f) * shade;

                Vector3 p0 = center + rot * (n * h - r * c - u * c);
                Vector3 p1 = center + rot * (n * h - r * c + u * c);
                Vector3 p2 = center + rot * (n * h + r * c + u * c);
                Vector3 p3 = center + rot * (n * h + r * c - u * c);
                faceVerts[f, 0] = p0; faceVerts[f, 1] = p1; faceVerts[f, 2] = p2; faceVerts[f, 3] = p3;
                // 绕 n 朝外的顺时针顶点序
                AddFlatQuadA(b, p0, p1, p2, p3, fc, fc, fc, fc, 0f, 0f, 0f, 0f);
            }

            // 8 个角点：连接相邻 3 面的倒角，再用棱面封闭，形成完全水密的 26 面切角立方晶！
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 vx = center + rot * new Vector3(sx * h, sy * c, sz * c);
                Vector3 vy = center + rot * new Vector3(sx * c, sy * h, sz * c);
                Vector3 vz = center + rot * new Vector3(sx * c, sy * c, sz * h);
                Color cc = tipCol * (sy > 0 ? 1.04f : 0.82f);
                if (sx * sy * sz < 0) AddFlatTriA(b, vx, vy, vz, cc, cc, cc, 0f, 0f, 0f);
                else AddFlatTriA(b, vx, vz, vy, cc, cc, cc, 0f, 0f, 0f);
            }

            // 12 条倒角棱面（沿 X, Y, Z 三组各 4 条）
            Color edgeCol = Color.Lerp(bodyCol, tipCol, 0.72f);
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 a0 = center + rot * new Vector3(-c, sy * h, sz * c);
                Vector3 a1 = center + rot * new Vector3(c, sy * h, sz * c);
                Vector3 b0 = center + rot * new Vector3(-c, sy * c, sz * h);
                Vector3 b1 = center + rot * new Vector3(c, sy * c, sz * h);
                if (sy * sz > 0) AddFlatQuadA(b, a0, a1, b1, b0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
                else AddFlatQuadA(b, b0, b1, a1, a0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 a0 = center + rot * new Vector3(sx * h, -c, sz * c);
                Vector3 a1 = center + rot * new Vector3(sx * h, c, sz * c);
                Vector3 b0 = center + rot * new Vector3(sx * c, -c, sz * h);
                Vector3 b1 = center + rot * new Vector3(sx * c, c, sz * h);
                if (sx * sz < 0) AddFlatQuadA(b, a0, a1, b1, b0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
                else AddFlatQuadA(b, b0, b1, a1, a0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector3 a0 = center + rot * new Vector3(sx * h, sy * c, -c);
                Vector3 a1 = center + rot * new Vector3(sx * h, sy * c, c);
                Vector3 b0 = center + rot * new Vector3(sx * c, sy * h, -c);
                Vector3 b1 = center + rot * new Vector3(sx * c, sy * h, c);
                if (sx * sy > 0) AddFlatQuadA(b, a0, a1, b1, b0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
                else AddFlatQuadA(b, b0, b1, a1, a0, edgeCol, edgeCol, edgeCol, edgeCol, 0f, 0f, 0f, 0f);
            }
        }

        /// <summary>锋利精准的真实八面体单晶（用于红宝/尖晶石/琥珀原矿，8 个纯平锐利三角晶面）。</summary>
        static void AddSharpOctahedron(MeshBuilder b, Vector3 center, Quaternion rot, float radius, Color lowCol, Color midCol, Color highCol)
        {
            Vector3 top = center + rot * new Vector3(0f, radius * 1.15f, 0f);
            Vector3 bot = center - rot * new Vector3(0f, radius * 1.05f, 0f);
            Vector3[] eq = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                float r = radius * (i % 2 == 0 ? 1.04f : 0.94f);
                eq[i] = center + rot * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                float shade = 0.84f + 0.24f * (i % 2);
                Color cm = midCol * shade;
                AddFlatTriA(b, eq[i], eq[next], top, cm, cm, highCol, 0f, 0f, 0f);
                AddFlatTriA(b, eq[next], eq[i], bot, cm * 0.88f, cm * 0.88f, lowCol, 0f, 0f, 0f);
            }
        }

        /// <summary>锋利倒角六角板状晶刃（重晶石/镜铁矿/黑曜石裂刃）。</summary>
        static void AddBeveledPlate(MeshBuilder b, Vector3 root, Quaternion rot, float width, float height, float thick,
            Color baseCol, Color bodyCol, Color tipCol)
        {
            float hw = width * 0.5f;
            float ht = thick * 0.5f;
            Vector3[] rim =
            {
                new Vector3(-hw * 0.56f, 0f, 0f),
                new Vector3(hw * 0.56f, 0f, 0f),
                new Vector3(hw, height * 0.42f, 0f),
                new Vector3(hw * 0.58f, height * 0.84f, 0f),
                new Vector3(0f, height, 0f),
                new Vector3(-hw * 0.58f, height * 0.84f, 0f),
                new Vector3(-hw, height * 0.42f, 0f),
            };
            Vector3 centerFront = root + rot * new Vector3(0f, height * 0.48f, ht);
            Vector3 centerBack = root + rot * new Vector3(0f, height * 0.48f, -ht);

            for (int i = 0; i < rim.Length; i++)
            {
                int next = (i + 1) % rim.Length;
                Vector3 e0 = root + rot * rim[i];
                Vector3 e1 = root + rot * rim[next];
                Vector3 f0 = root + rot * (rim[i] * 0.72f + new Vector3(0f, height * 0.14f, ht));
                Vector3 f1 = root + rot * (rim[next] * 0.72f + new Vector3(0f, height * 0.14f, ht));
                Vector3 k0 = root + rot * (rim[i] * 0.72f + new Vector3(0f, height * 0.14f, -ht));
                Vector3 k1 = root + rot * (rim[next] * 0.72f + new Vector3(0f, height * 0.14f, -ht));

                float t0 = Mathf.Clamp01(rim[i].y / height);
                float t1 = Mathf.Clamp01(rim[next].y / height);
                Color ce0 = Color.Lerp(baseCol, tipCol, t0);
                Color ce1 = Color.Lerp(baseCol, tipCol, t1);
                Color cf = Color.Lerp(bodyCol, tipCol, 0.40f) * (0.88f + 0.16f * (i % 2));

                AddFlatTriA(b, f1, f0, centerFront, cf, cf, bodyCol, 0f, 0f, 0f);
                AddFlatQuadA(b, e1, e0, f0, f1, ce1, ce0, cf, cf, 0f, 0f, 0f, 0f);
                AddFlatTriA(b, k0, k1, centerBack, cf * 0.86f, cf * 0.86f, bodyCol * 0.86f, 0f, 0f, 0f);
                AddFlatQuadA(b, k1, k0, e0, e1, cf * 0.86f, cf * 0.86f, ce0, ce1, 0f, 0f, 0f, 0f);
            }
        }

        /// <summary>
        /// 真实地质剖面晶洞原石（博物馆级标本）：
        /// - 高细节不规则卵状粗糙哑光玄武岩外壳（Alpha=1.0）
        /// - 起伏参差的自然劈裂剖口 + 三层同心玉髓/玛瑙彩纹边层（Alpha=0.88 → 0.50 → 0.14）
        /// - 深凹腔体四壁直至唇缘密生 72 颗细密闪耀微晶牙，呈现真实巴西/乌拉圭晶洞的璀璨结晶腔！
        /// </summary>
        static void AddRealisticGeode(MeshBuilder b, System.Random rng, float scale, Color hostRock, Color milkyRoot, Color body, Color tip)
        {
            const int segs = 20;
            const int rings = 7;
            // 不规则卵形比例（高略大于宽，真实天然晶洞轮廓）
            Vector3 eggOuter = new Vector3(0.118f, 0.145f, 0.110f) * scale;
            Vector3 eggInner = new Vector3(0.088f, 0.112f, 0.082f) * scale;

            Color rindDark = Color.Lerp(hostRock * 0.78f, new Color(0.24f, 0.21f, 0.18f), 0.35f);
            Color rindLight = Color.Lerp(hostRock, new Color(0.45f, 0.41f, 0.35f), 0.50f);
            Color agateBand1 = Color.Lerp(new Color(0.86f, 0.85f, 0.82f), body, 0.14f);
            Color agateBand2 = Color.Lerp(body * 0.72f, new Color(0.70f, 0.78f, 0.82f), 0.38f);
            Color agateInner = Color.Lerp(body, tip, 0.55f);
            Color cavityBed = body * 0.36f;

            // 略朝前上方（-Z/+Y）斜切剖开，观感自然大气
            Quaternion tilt = Quaternion.Euler(-66f, Range(rng, -12f, 12f), Range(rng, -7f, 7f));
            float seedF = Range(rng, 1f, 50f);

            float RimPhiAt(float angle) =>
                Mathf.PI * (0.43f + 0.062f * Mathf.Sin(angle * 2f + 0.7f) + 0.032f * Mathf.Cos(angle * 3f - 0.5f));

            var outer = new Vector3[rings + 1, segs];
            var bandA = new Vector3[segs];
            var bandB = new Vector3[segs];
            var inner = new Vector3[rings + 1, segs];

            for (int s = 0; s < segs; s++)
            {
                float a = s * Mathf.PI * 2f / segs;
                float rimPhi = RimPhiAt(a);
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    float phi = Mathf.Lerp(Mathf.PI, rimPhi, t);
                    float sinP = Mathf.Sin(phi), cosP = Mathf.Cos(phi);
                    float wob = 0.85f + 0.28f * Mathf.PerlinNoise(Mathf.Cos(a) * 2.0f + seedF, Mathf.Sin(a) * 2.0f + t * 2.3f);
                    Vector3 unit = new Vector3(Mathf.Cos(a) * sinP, cosP, Mathf.Sin(a) * sinP);
                    outer[r, s] = tilt * new Vector3(unit.x * eggOuter.x * wob, unit.y * eggOuter.y * wob, unit.z * eggOuter.z * wob);
                    inner[r, s] = tilt * new Vector3(unit.x * eggInner.x * wob, unit.y * eggInner.y * wob + 0.008f * scale, unit.z * eggInner.z * wob);
                }
                bandA[s] = Vector3.Lerp(outer[rings, s], inner[rings, s], 0.36f);
                bandB[s] = Vector3.Lerp(outer[rings, s], inner[rings, s], 0.72f);
            }

            // 哑光粗糙玄武岩外壳（Alpha=1.0）+ 深色晶床内腔壁（Alpha=0.28）
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    float nShade = 0.80f + 0.30f * (((r + s) % 3) * 0.5f);
                    Color co = Color.Lerp(rindDark, rindLight, r / (float)rings) * nShade;
                    AddFlatQuadA(b, outer[r, s], outer[r, sn], outer[r + 1, sn], outer[r + 1, s], co, co, co, co, 1f, 1f, 1f, 1f);

                    Color ci = Color.Lerp(cavityBed, body * 0.58f, r / (float)rings);
                    AddFlatQuadA(b, inner[r, sn], inner[r, s], inner[r + 1, s], inner[r + 1, sn], ci, ci, ci, ci, 0.28f, 0.28f, 0.22f, 0.22f);
                }
            }

            // 三层同心玉髓玛瑙剖面彩纹边层（玄武岩壳 → 乳白石英圈 → 蓝灰/主色玛瑙环 → 晶簇内壁）
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                AddFlatQuadA(b, outer[rings, s], outer[rings, sn], bandA[sn], bandA[s],
                    rindLight, rindLight, agateBand1, agateBand1, 0.92f, 0.92f, 0.52f, 0.52f);
                AddFlatQuadA(b, bandA[s], bandA[sn], bandB[sn], bandB[s],
                    agateBand1, agateBand1, agateBand2, agateBand2, 0.52f, 0.52f, 0.36f, 0.36f);
                AddFlatQuadA(b, bandB[s], bandB[sn], inner[rings, sn], inner[rings, s],
                    agateBand2, agateBand2, agateInner, agateInner, 0.36f, 0.36f, 0.10f, 0.10f);
            }

            // 紧贴凹腔内壁直至剖口边缘密生的 72 颗多尺度闪耀微晶牙（按剖口波浪曲线自动填满上壁！）
            const int teeth = 72;
            for (int i = 0; i < teeth; i++)
            {
                float a = i * 2.39996f + Range(rng, -0.14f, 0.14f);
                float u = Mathf.Sqrt((i + 0.5f) / teeth);
                float rimPhi = RimPhiAt(a);
                float phi = Mathf.Lerp(Mathf.PI * 0.95f, rimPhi + 0.06f, u);
                float sinP = Mathf.Sin(phi), cosP = Mathf.Cos(phi);
                float wob = 0.85f + 0.28f * Mathf.PerlinNoise(Mathf.Cos(a) * 2.0f + seedF, Mathf.Sin(a) * 2.0f + u * 2.3f);
                Vector3 unit = new Vector3(Mathf.Cos(a) * sinP, cosP, Mathf.Sin(a) * sinP);
                Vector3 localPos = new Vector3(unit.x * eggInner.x * wob * 0.96f, unit.y * eggInner.y * wob * 0.96f + 0.008f * scale, unit.z * eggInner.z * wob * 0.96f);
                // 晶芽向洞腔中心略微参差生长
                Vector3 jitter = new Vector3(Range(rng, -0.012f, 0.012f), Range(rng, -0.010f, 0.014f), Range(rng, -0.012f, 0.012f)) * scale;
                Vector3 localDir = (new Vector3(0f, 0.012f * scale, 0f) + jitter - localPos).normalized;
                Vector3 pos = tilt * localPos;
                Vector3 dir = (tilt * localDir).normalized;

                float nearLip = Mathf.InverseLerp(0.65f, 1.0f, u);
                float len = Range(rng, 0.020f, 0.044f) * scale * Mathf.Lerp(1.16f, 0.62f, nearLip);
                float rad = Range(rng, 0.0065f, 0.0135f) * scale * Mathf.Lerp(1.10f, 0.70f, nearLip);
                Color toothBody = Color.Lerp(body * 0.72f, body, Range(rng, 0.25f, 1f));
                Color toothTip = Color.Lerp(body, tip, Range(rng, 0.55f, 1f));
                AddQuartzPrism(b, pos, dir, len, rad, rng, milkyRoot, toothBody, toothTip, false);
            }
        }

        /// <summary>水底搞笑彩蛋：泡发的旧皮靴 3D 模型。</summary>
        public static Mesh BuildBootMesh(float scale = 1f)
        {
            var b = new MeshBuilder(true);
            var leather = new Color(0.32f, 0.20f, 0.12f);
            var darkLeather = new Color(0.20f, 0.12f, 0.08f);
            var sole = new Color(0.11f, 0.10f, 0.09f);
            var moss = new Color(0.18f, 0.36f, 0.20f);

            b.AddColoredTube(new Vector3(0f, -0.02f, -0.02f) * scale, new Vector3(0.01f, 0.22f, -0.03f) * scale,
                0.062f * scale, 0.072f * scale, 10, darkLeather, leather, 0f, 0f);
            AddColoredBox(b, new Vector3(0f, -0.04f, 0.055f) * scale, new Vector3(0.115f, 0.085f, 0.19f) * scale, Quaternion.identity, leather);
            AddColoredBox(b, new Vector3(0f, -0.045f, 0.145f) * scale, new Vector3(0.105f, 0.068f, 0.07f) * scale, Quaternion.Euler(10f, 0f, 0f), darkLeather);
            AddColoredBox(b, new Vector3(0f, -0.088f, 0.055f) * scale, new Vector3(0.122f, 0.022f, 0.23f) * scale, Quaternion.identity, sole);
            AddColoredBox(b, new Vector3(0f, -0.102f, -0.035f) * scale, new Vector3(0.11f, 0.026f, 0.075f) * scale, Quaternion.identity, sole);
            AddColoredBox(b, new Vector3(0.055f, -0.06f, 0.09f) * scale, new Vector3(0.03f, 0.05f, 0.08f) * scale, Quaternion.Euler(15f, 20f, -25f), moss);
            return b.ToMesh("Mystery_Boot");
        }

        /// <summary>水底奇遇：发光漂流瓶 3D 模型。</summary>
        public static Mesh BuildBottleMesh(float scale = 1f)
        {
            var b = new MeshBuilder(true);
            var glass = new Color(0.28f, 0.78f, 0.72f);
            var glowGlass = new Color(0.55f, 0.96f, 0.88f);
            var cork = new Color(0.64f, 0.45f, 0.26f);
            var paper = new Color(0.95f, 0.88f, 0.65f);

            b.AddColoredTube(new Vector3(0f, -0.12f, 0f) * scale, new Vector3(0f, 0.05f, 0f) * scale,
                0.062f * scale, 0.060f * scale, 12, glass, glowGlass, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0.05f, 0f) * scale, new Vector3(0f, 0.11f, 0f) * scale,
                0.060f * scale, 0.024f * scale, 12, glowGlass, glass, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0.11f, 0f) * scale, new Vector3(0f, 0.165f, 0f) * scale,
                0.024f * scale, 0.026f * scale, 10, glass, glowGlass, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0.155f, 0f) * scale, new Vector3(0f, 0.195f, 0f) * scale,
                0.020f * scale, 0.023f * scale, 8, cork, cork * 1.15f, 0f, 0f);
            b.AddColoredTube(new Vector3(0.01f, -0.08f, 0f) * scale, new Vector3(-0.01f, 0.02f, 0f) * scale,
                0.022f * scale, 0.022f * scale, 8, paper, paper, 0f, 0f);
            return b.ToMesh("Mystery_Bottle");
        }

        /// <summary>水底奇遇：沉底木铁宝箱 3D 模型。</summary>
        public static Mesh BuildChestMesh(float scale = 1f)
        {
            var b = new MeshBuilder(true);
            var wood = new Color(0.42f, 0.25f, 0.13f);
            var darkWood = new Color(0.30f, 0.17f, 0.09f);
            var gold = new Color(0.92f, 0.72f, 0.24f);
            var iron = new Color(0.32f, 0.34f, 0.37f);

            AddColoredBox(b, new Vector3(0f, -0.04f, 0f) * scale, new Vector3(0.24f, 0.13f, 0.16f) * scale, Quaternion.identity, wood);
            AddColoredBox(b, new Vector3(0f, 0.045f, 0f) * scale, new Vector3(0.245f, 0.065f, 0.165f) * scale, Quaternion.identity, darkWood);
            AddColoredBox(b, new Vector3(0f, 0.085f, 0f) * scale, new Vector3(0.235f, 0.032f, 0.12f) * scale, Quaternion.identity, wood);
            for (int side = -1; side <= 1; side += 2)
                AddColoredBox(b, new Vector3(side * 0.095f, 0.01f, 0f) * scale, new Vector3(0.022f, 0.20f, 0.175f) * scale, Quaternion.identity, iron);
            AddColoredBox(b, new Vector3(0f, 0.02f, 0.086f) * scale, new Vector3(0.044f, 0.056f, 0.018f) * scale, Quaternion.identity, gold);
            return b.ToMesh("Mystery_Chest");
        }

        /// <summary>重凿（宽刃破壳石凿）3D 模型：厚实橡木握柄 + 锻铁冲击护箍 + 宽刃破岩凿头。</summary>
        public static Mesh BuildHeavyChiselMesh()
        {
            var b = new MeshBuilder(true);
            var handle = new Color(0.46f, 0.28f, 0.14f);
            var collar = new Color(0.32f, 0.34f, 0.37f);
            var steel = new Color(0.62f, 0.66f, 0.72f);
            var edge = new Color(0.92f, 0.94f, 0.98f);

            b.AddColoredTube(new Vector3(0f, 0f, -0.15f), new Vector3(0f, 0f, 0.01f), 0.022f, 0.019f, 10, handle * 0.82f, handle, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0f, 0.01f), new Vector3(0f, 0f, 0.045f), 0.025f, 0.023f, 10, collar, collar * 1.15f, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0f, 0.045f), new Vector3(0f, 0f, 0.155f), 0.013f, 0.012f, 8, steel * 0.85f, steel, 0f, 0f);
            AddColoredBox(b, new Vector3(0f, 0f, 0.188f), new Vector3(0.042f, 0.011f, 0.068f), Quaternion.identity, steel);
            AddColoredBox(b, new Vector3(0f, 0f, 0.222f), new Vector3(0.044f, 0.005f, 0.016f), Quaternion.identity, edge);
            return b.ToMesh("Mining_HeavyChisel");
        }

        /// <summary>细凿（尖头精雕凿）3D 模型：纤细胡桃木柄 + 黄铜细箍 + 针尖精雕钢锥。</summary>
        public static Mesh BuildChiselMesh()
        {
            var b = new MeshBuilder(true);
            var handle = new Color(0.58f, 0.36f, 0.20f);
            var ferrule = new Color(0.84f, 0.68f, 0.30f);
            var steel = new Color(0.72f, 0.77f, 0.82f);
            var edge = new Color(0.96f, 0.98f, 1.00f);

            b.AddColoredTube(new Vector3(0f, 0f, -0.14f), new Vector3(0f, 0f, 0.02f), 0.014f, 0.012f, 10, handle * 0.85f, handle, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, 0.045f), 0.013f, 0.011f, 10, ferrule, ferrule * 1.12f, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0f, 0.045f), new Vector3(0f, 0f, 0.165f), 0.0068f, 0.0052f, 8, steel * 0.85f, steel, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, 0f, 0.165f), new Vector3(0f, 0f, 0.218f), 0.0052f, 0.0012f, 8, steel, edge, 0f, 0f);
            return b.ToMesh("Mining_FineChisel");
        }

        /// <summary>岩壁矿脉上的 3D 解理弱点标记网格（贴合岩面的发光裂隙环与交叉晶缝）。</summary>
        public static Mesh BuildWeakSpotMesh()
        {
            var b = new MeshBuilder(true);
            Color gold = new Color(1.0f, 0.86f, 0.34f);
            Color bright = new Color(1.0f, 0.97f, 0.76f);

            // 精致八角晶隙环（位于 XY 平面，Z 轴为岩面法线朝外）
            const int segs = 16;
            const float r = 0.068f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0.008f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0.008f);
                b.AddColoredTube(p0, p1, 0.0055f, 0.0055f, 5, gold, gold, 0f, 0f);
            }
            // 中心解理裂纹十字丝
            b.AddColoredTube(new Vector3(-0.045f, 0f, 0.012f), new Vector3(0.045f, 0f, 0.012f), 0.0045f, 0.0045f, 5, gold, bright, 0f, 0f);
            b.AddColoredTube(new Vector3(0f, -0.045f, 0.012f), new Vector3(0f, 0.045f, 0.012f), 0.0045f, 0.0045f, 5, gold, bright, 0f, 0f);
            AddSharpOctahedron(b, new Vector3(0f, 0f, 0.016f), Quaternion.identity, 0.016f, gold, bright, Color.white);
            return b.ToMesh("Mining_WeakSpot");
        }

        static void AddFlatTriA(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, Color c0, Color c1, Color c2, float a0, float a1, float a2)
        {
            int idx = b.Vertices.Count;
            b.Vertices.Add(p0); b.Uvs.Add(Vector2.zero); b.AddColor(c0, a0);
            b.Vertices.Add(p1); b.Uvs.Add(Vector2.right); b.AddColor(c1, a1);
            b.Vertices.Add(p2); b.Uvs.Add(Vector2.up); b.AddColor(c2, a2);
            b.AddTriangle(idx, idx + 2, idx + 1);
        }

        static void AddFlatQuadA(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Color c0, Color c1, Color c2, Color c3, float a0, float a1, float a2, float a3)
        {
            int idx = b.Vertices.Count;
            b.Vertices.Add(p0); b.Uvs.Add(Vector2.zero); b.AddColor(c0, a0);
            b.Vertices.Add(p1); b.Uvs.Add(Vector2.right); b.AddColor(c1, a1);
            b.Vertices.Add(p2); b.Uvs.Add(Vector2.one); b.AddColor(c2, a2);
            b.Vertices.Add(p3); b.Uvs.Add(Vector2.up); b.AddColor(c3, a3);
            b.AddTriangle(idx, idx + 2, idx + 1);
            b.AddTriangle(idx, idx + 3, idx + 2);
        }

        static void AddColoredBox(MeshBuilder b, Vector3 center, Vector3 size, Quaternion rot, Color col)
        {
            int start = b.Vertices.Count;
            b.AddBox(center, size, rot);
            for (int i = start; i < b.Vertices.Count; i++) b.AddColor(col, 0f);
        }

        static float Range(System.Random rng, float min, float max) => min + (max - min) * (float)rng.NextDouble();
    }
}
